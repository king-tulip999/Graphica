import bpy, sys, json, math, os, re, traceback
from mathutils import Matrix, Vector, Quaternion

ARGS = sys.argv[sys.argv.index('--') + 1:]
JOB = json.load(open(ARGS[0], encoding='utf-8'))
STATUS = JOB['status']
GLASS_CURVE = 3.0


def status(text):
    with open(STATUS, 'w', encoding='utf-8') as f:
        f.write(text)


LAST = {'text': ''}


def on_stats(text, *rest):
    text = str(text)
    sample = re.search(r'Sample (\d+)/(\d+)', text)
    left = re.search(r'Remaining:\s*([\d:.]+)', text)
    if 'Denois' in text:
        now = 'denoising'
    elif sample:
        now = 'rendering %s %s %s' % (sample.group(1), sample.group(2), left.group(1) if left else '')
    else:
        return
    if now != LAST['text']:
        LAST['text'] = now
        status(now.strip())


def gpu(scene):
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for kind in ('OPTIX', 'CUDA', 'HIP', 'ONEAPI', 'METAL'):
        try:
            prefs.compute_device_type = kind
            prefs.get_devices()
            if any(d.type == kind for d in prefs.devices):
                for d in prefs.devices:
                    d.use = d.type == kind
                scene.cycles.device = 'GPU'
                return kind
        except TypeError:
            pass
    scene.cycles.device = 'CPU'
    return 'CPU'


def matrix(values):
    return Matrix([values[i::4] for i in range(4)])


def principled(mat):
    if not mat or not mat.use_nodes:
        return None
    return next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)


def shine_maps(path, skip):
    import struct
    with open(path, 'rb') as f:
        data = f.read()
    if len(data) < 20 or data[:4] != b'glTF':
        return
    size = struct.unpack_from('<I', data, 12)[0]
    gltf = json.loads(data[20:20 + size])
    blob = data[20 + size + 8:]
    folder = os.path.dirname(os.path.abspath(ARGS[0]))
    loaded, uses = {}, []
    for mat in gltf.get('materials', []):
        regs = (mat.get('extras') or {}).get('sourcePixelShaderTextureRegisters') or {}
        shine = regs.get('2') or {}
        texture = shine.get('texture')
        if not regs.get('0') or not isinstance(texture, int) or shine.get('width') != shine.get('height') or (shine.get('width') or 0) < 64:
            continue
        if mat.get('name') in skip:
            continue
        if texture not in loaded:
            try:
                view = gltf['bufferViews'][gltf['images'][gltf['textures'][texture]['source']]['bufferView']]
                start = view.get('byteOffset', 0)
                file = os.path.join(folder, 'shine%d.png' % texture)
                with open(file, 'wb') as out:
                    out.write(blob[start:start + view['byteLength']])
                image = bpy.data.images.load(file)
                image.colorspace_settings.name = 'Non-Color'
                loaded[texture] = image
            except (KeyError, IndexError, RuntimeError):
                loaded[texture] = None
        if loaded[texture] is not None:
            uses.append((mat.get('name'), loaded[texture]))
    import numpy as np
    def lit(image):
        px = np.empty(image.size[0] * image.size[1] * 4, np.float32)
        image.pixels.foreach_get(px)
        return bool((px[0::4] > 2.5 / 255.0).any())
    if not any(lit(image) for image in {id(i): i for _, i in uses}.values()):
        return
    for name, image in uses:
        mat = bpy.data.materials.get(name)
        node = principled(mat)
        if node is None:
            continue
        nt = mat.node_tree
        base = node.inputs['Base Color'].links
        tex = nt.nodes.new('ShaderNodeTexImage')
        tex.image = image
        if base and base[0].from_node.type == 'TEX_IMAGE' and base[0].from_node.inputs['Vector'].links:
            nt.links.new(base[0].from_node.inputs['Vector'].links[0].from_socket, tex.inputs['Vector'])
        split = nt.nodes.new('ShaderNodeSeparateColor')
        nt.links.new(tex.outputs['Color'], split.inputs['Color'])
        nt.links.new(split.outputs[0], node.inputs['Metallic'])
        nt.links.new(split.outputs[1], node.inputs['Roughness'])


def part_glass(objects, glass):
    names = ['graphica_m%d' % n for n in sorted(glass)]
    for o in objects:
        if o.type != 'MESH':
            continue
        rank = {i: names.index(s.material.name) + 1 for i, s in enumerate(o.material_slots) if s.material and s.material.name in names}
        if not rank:
            continue
        import numpy as np
        mesh = o.data
        scale = max(o.matrix_world.to_scale())
        step = 0.0004 / scale if scale > 0 else 0.0004
        count = len(mesh.vertices)
        co = np.empty(count * 3, np.float32)
        normal = np.empty(count * 3, np.float32)
        mesh.vertices.foreach_get('co', co)
        mesh.vertex_normals.foreach_get('vector', normal)
        slot = np.empty(len(mesh.polygons), np.int32)
        mesh.polygons.foreach_get('material_index', slot)
        loops = np.empty(len(mesh.loops), np.int32)
        mesh.loops.foreach_get('vertex_index', loops)
        sizes = np.empty(len(mesh.polygons), np.int32)
        mesh.polygons.foreach_get('loop_total', sizes)
        lookup = np.zeros(max(len(o.material_slots), 1), np.float32)
        for i, k in rank.items():
            lookup[i] = k
        lift = np.zeros(count, np.float32)
        starts = np.empty(len(mesh.polygons), np.int32)
        mesh.polygons.foreach_get('loop_start', starts)
        within = np.arange(int(sizes.sum())) - np.repeat(np.cumsum(sizes) - sizes, sizes)
        np.maximum.at(lift, loops[np.repeat(starts, sizes) + within], np.repeat(lookup[slot], sizes))
        co = co.reshape(-1, 3) + normal.reshape(-1, 3) * (lift * step)[:, None]
        mesh.vertices.foreach_set('co', co.ravel())
        mesh.update()


def lift_layers(objects, layers):
    if not layers:
        return
    for o in objects:
        if o.type != 'MESH':
            continue
        slots = {i for i, s in enumerate(o.material_slots) if s.material and s.material.name in {'graphica_m%d' % n for n in layers}}
        if not slots:
            continue
        mesh = o.data
        scale = max(o.matrix_world.to_scale())
        step = 0.0015 / scale if scale > 0 else 0.0015
        moved = set()
        for poly in mesh.polygons:
            if poly.material_index not in slots:
                continue
            for vi in poly.vertices:
                if vi in moved:
                    continue
                moved.add(vi)
                v = mesh.vertices[vi]
                v.co = v.co + v.normal * step
        mesh.update()


def see_through(mat, node, original, below, clip=False):
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    out = next((n for n in nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output), None)
    if out is None or not out.inputs['Surface'].links:
        return
    solid = out.inputs['Surface'].links[0].from_socket
    alpha = original.outputs['Alpha']

    def math(op, a, b):
        m = nodes.new('ShaderNodeMath')
        m.operation = op
        if isinstance(a, float):
            m.inputs[0].default_value = a
        else:
            links.new(a, m.inputs[0])
        if isinstance(b, float):
            m.inputs[1].default_value = b
        else:
            links.new(b, m.inputs[1])
        return m.outputs[0]

    def mix(fac, a, b):
        m = nodes.new('ShaderNodeMixShader')
        if isinstance(fac, float):
            m.inputs[0].default_value = fac
        else:
            links.new(fac, m.inputs[0])
        links.new(a, m.inputs[1])
        links.new(b, m.inputs[2])
        return m.outputs[0]

    clear = nodes.new('ShaderNodeBsdfTransparent').outputs[0]
    if clip:
        links.new(mix(math('LESS_THAN', alpha, 0.5), solid, clear), out.inputs['Surface'])
        return
    diffuse = nodes.new('ShaderNodeBsdfDiffuse')
    links.new(original.outputs['Color'], diffuse.inputs['Color'])
    glossy = nodes.new('ShaderNodeBsdfGlossy')
    glossy.inputs['Roughness'].default_value = 0.03
    fresnel = nodes.new('ShaderNodeFresnel')
    fresnel.inputs['IOR'].default_value = 1.5
    tinted = mix(math('POWER', alpha, GLASS_CURVE), nodes.new('ShaderNodeBsdfTransparent').outputs[0], diffuse.outputs[0])
    back = nodes.new('ShaderNodeNewGeometry').outputs['Backfacing']
    links.new(fresnel.outputs[0], glossy.inputs['Color'])
    shine = nodes.new('ShaderNodeAddShader')
    links.new(tinted, shine.inputs[0])
    links.new(glossy.outputs[0], shine.inputs[1])
    pane = shine.outputs[0]
    pane = mix(math('LESS_THAN', alpha, 0.02), pane, clear)
    pane = mix(back, pane, clear)
    pane = mix(nodes.new('ShaderNodeLightPath').outputs['Is Camera Ray'], nodes.new('ShaderNodeBsdfTransparent').outputs[0], pane)
    links.new(mix(math('LESS_THAN', alpha, below), solid, pane), out.inputs['Surface'])


def setting(node, name, prop, value):
    if name and name in node.inputs:
        try:
            node.inputs[name].default_value = value
            return True
        except (TypeError, ValueError, AttributeError):
            pass
    if prop and hasattr(node, prop):
        try:
            setattr(node, prop, value)
            return True
        except (TypeError, ValueError, AttributeError):
            pass
    return False


def glare(tree, kinds):
    node = tree.nodes.new('CompositorNodeGlare')
    for menu, enum in kinds:
        if setting(node, 'Type', 'glare_type', menu if 'Type' in node.inputs else enum):
            break
    setting(node, 'Quality', 'quality', 'High' if 'Quality' in node.inputs else 'HIGH')
    return node


def node_math(tree, op, a, b, clamp=False):
    try:
        m = tree.nodes.new('CompositorNodeMath')
    except RuntimeError:
        m = tree.nodes.new('ShaderNodeMath')
    m.operation = op
    m.use_clamp = clamp
    for i, v in enumerate((a, b)):
        if isinstance(v, float):
            m.inputs[i].default_value = v
        else:
            tree.links.new(v, m.inputs[i])
    return m.outputs[0]


def node_rgba(tree, channels):
    node = tree.nodes.new('CompositorNodeCombineColor')
    for name, value in zip(('Red', 'Green', 'Blue', 'Alpha'), channels):
        if isinstance(value, float):
            node.inputs[name].default_value = value
        else:
            tree.links.new(value, node.inputs[name])
    return node.outputs['Image']


def node_split(tree, image):
    node = tree.nodes.new('CompositorNodeSeparateColor')
    tree.links.new(image, node.inputs['Image'])
    return [node.outputs[name] for name in ('Red', 'Green', 'Blue', 'Alpha')]


def node_defocus(tree, image, size, top):
    node = tree.nodes.new('CompositorNodeDefocus')
    if not setting(node, None, 'use_zbuffer', False) or 'Z' not in node.inputs:
        raise RuntimeError('defocus')
    setting(node, None, 'z_scale', 1.0)
    setting(node, None, 'blur_max', top)
    setting(node, None, 'bokeh', 'CIRCLE')
    setting(node, None, 'use_preview', False)
    tree.links.new(image, node.inputs['Image'])
    tree.links.new(size, node.inputs['Z'])
    return node.outputs['Image']


def noise_mix(tree, layers):
    image = layers.outputs['Image']
    keep = float(JOB.get('noise', 0) or 0)
    if keep <= 0 or keep >= 1 or 'Noisy Image' not in layers.outputs:
        return image
    try:
        clean, rough = node_split(tree, image), node_split(tree, layers.outputs['Noisy Image'])
        return node_rgba(tree, [node_math(tree, 'ADD', node_math(tree, 'MULTIPLY', c, 1.0 - keep), node_math(tree, 'MULTIPLY', r, keep)) for c, r in zip(clean[:3], rough[:3])] + [clean[3]])
    except (RuntimeError, KeyError, TypeError, ValueError, AttributeError):
        return image


def focus_blur(tree, layers, image, depth_layers=None):
    try:
        return focus_blur_nodes(tree, layers, image, depth_layers)
    except (RuntimeError, KeyError, TypeError, ValueError, AttributeError):
        return image


def focus_blur_nodes(tree, layers, image, depth_layers=None):
    focus = JOB.get('focus')
    blur = float(focus.get('blur', 0)) if focus else 0.0
    if blur <= 0 or 'Depth' not in layers.outputs:
        return image
    at, spread = float(focus['at']), float(focus['range'])
    far = at + spread
    near = max(at - spread, float(focus.get('near', 0.0)) * 4.0)
    depth = (depth_layers or layers).outputs['Depth']
    beyond = node_math(tree, 'MAXIMUM', node_math(tree, 'SUBTRACT', 1.0, node_math(tree, 'DIVIDE', far, depth)), 0.0)
    before = node_math(tree, 'MAXIMUM', node_math(tree, 'SUBTRACT', node_math(tree, 'DIVIDE', near, depth), 1.0), 0.0)
    amount = node_math(tree, 'ADD', beyond, before)
    size = node_math(tree, 'MULTIPLY', node_math(tree, 'SUBTRACT', 1.0, node_math(tree, 'EXPONENT', node_math(tree, 'MULTIPLY', amount, -4.0), 0.0)), 1.3 * blur)
    weight = node_math(tree, 'SUBTRACT', size, 0.5, clamp=True)
    sharp = node_split(tree, image)
    top = 1.3 * blur + 1.0
    spread_rgb = node_split(tree, node_defocus(tree, node_rgba(tree, [node_math(tree, 'MULTIPLY', c, weight) for c in sharp[:3]] + [1.0]), size, top))
    spread_w = node_split(tree, node_defocus(tree, node_rgba(tree, [weight, weight, weight, 1.0]), size, top))[0]
    norm = node_math(tree, 'MAXIMUM', spread_w, 0.0001)
    keep = node_math(tree, 'SUBTRACT', 1.0, weight)
    mixed = [node_math(tree, 'ADD', node_math(tree, 'MULTIPLY', c, keep), node_math(tree, 'MULTIPLY', node_math(tree, 'DIVIDE', b, norm), weight)) for c, b in zip(sharp[:3], spread_rgb[:3])]
    return node_rgba(tree, mixed + [sharp[3]])


def haze_objects(scene):
    found = []
    for ob in scene.objects:
        if ob.type != 'MESH' or ob.hide_render:
            continue
        for mat in ob.data.materials:
            out = next((n for n in mat.node_tree.nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output), None) if mat and mat.use_nodes else None
            if out and out.inputs['Volume'].links and not out.inputs['Surface'].links:
                found.append(ob)
                break
    return found


def clear_depth(scene, tree):
    haze = haze_objects(scene)
    if not haze:
        return None
    group = bpy.data.collections.new('Graphica haze')
    scene.collection.children.link(group)
    for ob in haze:
        for owner in list(ob.users_collection):
            owner.objects.unlink(ob)
        group.objects.link(ob)
    layer = scene.view_layers.new('Graphica depth')
    layer.use_pass_z = True
    layer.samples = 4
    setting(layer, None, 'pass_alpha_threshold', 0.0)
    layer.layer_collection.children[group.name].exclude = True
    node = tree.nodes.new('CompositorNodeRLayers')
    node.layer = layer.name
    return node


def glow(scene):
    scene.render.use_compositing = True
    for layer in scene.view_layers:
        layer.use_pass_z = True
        setting(layer, None, 'pass_alpha_threshold', 0.0)
    if hasattr(scene, 'compositing_node_group'):
        tree = bpy.data.node_groups.new('Graphica glow', 'CompositorNodeTree')
        tree.interface.new_socket('Image', in_out='OUTPUT', socket_type='NodeSocketColor')
        sink = tree.nodes.new('NodeGroupOutput').inputs[0]
        scene.compositing_node_group = tree
    else:
        scene.use_nodes = True
        tree = scene.node_tree
        tree.nodes.clear()
        sink = tree.nodes.new('CompositorNodeComposite').inputs['Image']
    layers = tree.nodes.new('CompositorNodeRLayers')
    image = noise_mix(tree, layers)
    if JOB.get('scene') in ('studio', 'space'):
        tree.links.new(image, sink)
        return

    bloom = glare(tree, (('Bloom', 'BLOOM'), ('Fog Glow', 'FOG_GLOW')))
    setting(bloom, 'Threshold', 'threshold', 0.8)
    setting(bloom, 'Smoothness', None, 0.5)
    setting(bloom, 'Strength', None, 0.35)
    setting(bloom, 'Size', None, 0.75)
    setting(bloom, None, 'size', 9)
    setting(bloom, None, 'mix', -0.6)

    streaks = glare(tree, (('Streaks', 'STREAKS'),))
    setting(streaks, 'Threshold', 'threshold', 1.2)
    setting(streaks, 'Smoothness', None, 0.5)
    setting(streaks, 'Strength', None, 0.18)
    setting(streaks, 'Tint', None, (0.7, 0.82, 1.0, 1.0))
    setting(streaks, 'Streaks', 'streaks', 2)
    setting(streaks, 'Streaks Angle', 'angle_offset', 0.0)
    setting(streaks, 'Iterations', 'iterations', 4)
    setting(streaks, 'Fade', 'fade', 0.95)
    setting(streaks, 'Color Modulation', 'color_modulation', 0.0)
    setting(streaks, None, 'mix', -0.8)

    tree.links.new(focus_blur(tree, layers, image, clear_depth(scene, tree)), bloom.inputs['Image'])
    tree.links.new(bloom.outputs['Image'], streaks.inputs['Image'])
    tree.links.new(streaks.outputs['Image'], sink)


def film(raw, path):
    import numpy as np
    import time
    if JOB.get('scene') == 'space':
        import shutil
        shutil.copyfile(raw, path)
        return
    image = bpy.data.images.load(raw)
    image.colorspace_settings.name = 'Non-Color'
    for _ in range(40):
        if image.size[0] and image.size[1]:
            break
        time.sleep(0.25)
        image.reload()
    w, h = image.size
    if not w or not h:
        import shutil
        shutil.copyfile(raw, path)
        return
    px = np.empty(w * h * 4, np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)

    def smooth(a, b, x):
        t = np.clip((x - a) / (b - a), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)

    c = np.clip(px[..., :3], 0.0, 1.0)
    lum = c @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    c = c + (c * c * (3.0 - 2.0 * c) - c) * 0.45
    cool, warm = np.array([0.9, 0.98, 1.06], np.float32), np.array([1.05, 1.0, 0.94], np.float32)
    tone = cool + (warm - cool) * smooth(0.15, 0.75, lum)[..., None]
    c = c * (1.0 + (tone - 1.0) * 0.25)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    qx, qy = ((x + 0.5) / w - 0.5) * (w / h), (y + 0.5) / h - 0.5
    c = c * (1.0 - 0.18 * smooth(0.35, 1.15, np.sqrt(qx * qx + qy * qy)))[..., None]
    c = c + (np.random.default_rng(7).random((h, w, 1), np.float32) - 0.5) * 0.015
    px[..., :3] = np.clip(c, 0.0, 1.0)
    image.pixels.foreach_set(px.ravel())
    image.filepath_raw = path
    image.file_format = 'PNG'
    image.save()


def wheel_mask(index, masks, name='wheelmask'):
    data = masks.get(str(index))
    if not data:
        return None
    import base64
    path = os.path.join(os.path.dirname(os.path.abspath(ARGS[0])), '%s%d.png' % (name, int(index)))
    with open(path, 'wb') as f:
        f.write(base64.b64decode(data))
    image = bpy.data.images.load(path)
    image.colorspace_settings.name = 'Non-Color'
    return image


def socket(node, identifier):
    return next(s for s in list(node.inputs) + list(node.outputs) if s.identifier == identifier)


def apply_room_finish(mat, look, vertical):
    b = principled(mat)
    if b is None:
        return
    nt = mat.node_tree
    nodes, links = nt.nodes, nt.links
    textured = look.get('tint') is None
    fid = look.get('id', '')
    images = {k: bpy.data.images.get(f'graphica-finish-{fid}-{k}') for k in ('color', 'rough', 'normal')}
    if textured and images['color'] is None:
        return
    geo = nodes.new('ShaderNodeNewGeometry')
    fac = None
    if vertical:
        sep = nodes.new('ShaderNodeSeparateXYZ')
        links.new(geo.outputs['Normal'], sep.inputs['Vector'])
        fac = node_math(nt, 'LESS_THAN', node_math(nt, 'ABSOLUTE', sep.outputs['Z'], 0.0), 0.5)

    def put(name, kind, value):
        sock = b.inputs[name]
        if fac is None:
            for link in list(sock.links):
                links.remove(link)
            if isinstance(value, bpy.types.NodeSocket):
                links.new(value, sock)
            else:
                sock.default_value = value
            return
        mix = nodes.new('ShaderNodeMix')
        mix.data_type = kind
        suffix = {'FLOAT': 'Float', 'RGBA': 'Color', 'VECTOR': 'Vector'}[kind]
        links.new(fac, socket(mix, 'Factor_Float'))
        a, bb = socket(mix, 'A_' + suffix), socket(mix, 'B_' + suffix)
        if sock.links:
            links.new(sock.links[0].from_socket, a)
        elif kind == 'VECTOR':
            links.new(geo.outputs['Normal'], a)
        else:
            a.default_value = sock.default_value
        if isinstance(value, bpy.types.NodeSocket):
            links.new(value, bb)
        else:
            bb.default_value = value
        for link in list(sock.links):
            links.remove(link)
        links.new(socket(mix, 'Result_' + suffix), sock)

    if not textured:
        t = float(look['tint'])
        put('Base Color', 'RGBA', (t, t, t, 1.0))
        put('Roughness', 'FLOAT', float(look.get('rough', 0.5)))
        put('Metallic', 'FLOAT', 0.0)
        put('Normal', 'VECTOR', geo.outputs['Normal'])
        return
    mapping = nodes.new('ShaderNodeMapping')
    size = max(float(look.get('size', 1.0)), 0.01)
    mapping.inputs['Scale'].default_value = (1 / size, 1 / size, 1 / size)
    links.new(geo.outputs['Position'], mapping.inputs['Vector'])

    def tex(image):
        n = nodes.new('ShaderNodeTexImage')
        n.image = image
        n.projection = 'BOX'
        n.projection_blend = 0.15
        links.new(mapping.outputs['Vector'], n.inputs['Vector'])
        return n.outputs['Color']

    put('Base Color', 'RGBA', tex(images['color']))
    if look.get('rough') is not None:
        put('Roughness', 'FLOAT', float(look['rough']))
    elif images['rough'] is not None:
        put('Roughness', 'FLOAT', node_math(nt, 'MULTIPLY', tex(images['rough']), float(look.get('roughK', 1.0)), clamp=True))
    put('Metallic', 'FLOAT', float(look.get('metal', 0.0)))
    if images['normal'] is not None:
        nm = nodes.new('ShaderNodeNormalMap')
        links.new(tex(images['normal']), nm.inputs['Color'])
        put('Normal', 'VECTOR', nm.outputs['Normal'])
    else:
        put('Normal', 'VECTOR', geo.outputs['Normal'])


def room_finishes():
    room = JOB.get('room') or {}
    mats = room.get('mats') or {}
    parts = [('floor', mats.get('floor') or [], False), ('walls', [mats['wall']] if mats.get('wall') else [], True)]
    for part, names, vertical in parts:
        look = room.get(part) or {}
        if look.get('id', 'original') == 'original':
            continue
        for name in names:
            mat = bpy.data.materials.get(name)
            if mat is not None and mat.use_nodes:
                apply_room_finish(mat, look, vertical)


def paint_finish(mat, node, tex, image):
    nt = mat.node_tree
    spec = nt.nodes.new('ShaderNodeTexImage')
    spec.image = image
    spec.location = tex.location.x, tex.location.y - 300
    uv = tex.inputs['Vector'].links
    if uv:
        nt.links.new(uv[0].from_socket, spec.inputs['Vector'])
    split = nt.nodes.new('ShaderNodeSeparateColor')
    nt.links.new(spec.outputs['Color'], split.inputs['Color'])

    def op(op, a, b, clamp=False):
        n = nt.nodes.new('ShaderNodeMath')
        n.operation = op
        n.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                nt.links.new(v, n.inputs[i])
        return n.outputs['Value']

    nt.links.new(split.outputs['Red'], node.inputs['Metallic'])
    nt.links.new(op('MAXIMUM', split.outputs['Green'], 0.04), node.inputs['Roughness'])
    if 'Coat Weight' in node.inputs:
        shine = op('SUBTRACT', 1.4, op('MULTIPLY', split.outputs['Green'], 255.0 / 90.0), clamp=True)
        coat = op('MULTIPLY', op('SUBTRACT', 1.0, split.outputs['Blue']), shine)
        nt.links.new(op('MULTIPLY', coat, 0.5), node.inputs['Coat Weight'])


def finish_wheel(mat, node, tex, mask, finish):
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    masked = nodes.new('ShaderNodeTexImage')
    masked.image = mask
    masked.interpolation = 'Linear'
    uv = tex.inputs['Vector'].links
    if uv:
        links.new(uv[0].from_socket, masked.inputs['Vector'])
    for name, value in (('Metallic', finish['metal']), ('Roughness', finish['rough']), ('Coat Weight', finish['coat'])):
        if name not in node.inputs:
            continue
        target = node.inputs[name]
        mix = nodes.new('ShaderNodeMix')
        mix.data_type = 'FLOAT'
        links.new(masked.outputs['Color'], socket(mix, 'Factor_Float'))
        if target.links:
            links.new(target.links[0].from_socket, socket(mix, 'A_Float'))
        else:
            socket(mix, 'A_Float').default_value = target.default_value
        socket(mix, 'B_Float').default_value = value
        links.new(socket(mix, 'Result_Float'), target)
    if 'Coat Roughness' in node.inputs and not node.inputs['Coat Roughness'].links:
        node.inputs['Coat Roughness'].default_value = 0.06


def tint_wheels(indices, color, masks, finish, finish_masks=None):
    if not indices or not (color or finish):
        return
    import numpy as np

    def smooth(a, b, x):
        t = np.clip((x - a) / (b - a), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)

    done, loaded = {}, {}
    for index, mat in [(i, bpy.data.materials.get(name % int(i))) for i in indices for name in ('graphica_m%d', 'graphica_s%d')]:
        node = principled(mat)
        if node is None:
            continue
        link = node.inputs['Base Color'].links
        tex = link[0].from_node if link and link[0].from_node.type == 'TEX_IMAGE' else None
        if tex is None or tex.image is None:
            continue
        if index not in loaded:
            loaded[index] = wheel_mask(index, masks)
        mask = loaded[index]
        if mask is None:
            continue
        source = tex.image
        key = (source.name, int(index))
        if color and key not in done:
            w, h = source.size
            if tuple(mask.size) != (w, h):
                continue
            px = np.empty(w * h * 4, np.float32)
            source.pixels.foreach_get(px)
            px = px.reshape(-1, 4)
            rim = np.empty(w * h * 4, np.float32)
            mask.pixels.foreach_get(rim)
            rim = rim.reshape(-1, 4)[:, 0]
            c = px[:, :3]
            hi, lo = c.max(1), c.min(1)
            sat = np.where(hi > 0, (hi - lo) / np.maximum(hi, 1e-6), 1.0)
            weight = (smooth(0.35, 0.6, hi) * (1.0 - smooth(0.12, 0.25, sat)) * rim)[:, None]
            level = np.clip((c @ np.array([0.2126, 0.7152, 0.0722], np.float32)) / 0.9, 0.0, 1.0)[:, None]
            px[:, :3] = c + (np.array(color[:3], np.float32)[None, :] * level - c) * weight
            tinted = bpy.data.images.new('%s wheel %d' % (source.name, int(index)), w, h, alpha=True)
            tinted.colorspace_settings.name = source.colorspace_settings.name
            tinted.alpha_mode = source.alpha_mode
            tinted.pixels.foreach_set(px.ravel())
            tinted.pack()
            done[key] = tinted
        if color and key in done:
            tex.image = done[key]
        if finish:
            finish_wheel(mat, node, tex, wheel_mask(index, finish_masks or {}, 'wheelfinish') or mask, finish)


def add_mirrors(scene, to_room):
    parts = JOB.get('mirrors') or []
    made = []
    if not parts:
        return made
    mat = bpy.data.materials.new('GraphicaMirror')
    mat.use_nodes = True
    node = principled(mat)
    if node is not None:
        node.inputs['Base Color'].default_value = (0.686, 0.686, 0.686, 1.0)
        node.inputs['Metallic'].default_value = 1.0
        node.inputs['Roughness'].default_value = 0.0
    for i, tris in enumerate(parts):
        verts = [tuple(to_room @ Vector((float(tris[k]), float(tris[k + 1]), float(tris[k + 2])))) for k in range(0, len(tris) - 2, 3)]
        faces = [(j, j + 1, j + 2) for j in range(0, len(verts) - 2, 3)]
        if not faces:
            continue
        mesh = bpy.data.meshes.new('GraphicaMirror%d' % i)
        mesh.from_pydata(verts, [], faces)
        mesh.update()
        mesh.materials.append(mat)
        obj = bpy.data.objects.new('GraphicaMirror%d' % i, mesh)
        scene.collection.objects.link(obj)
        made.append(obj)
    return made


CAMERA_LIGHT_SCALE = 24.0


def add_camera_light(scene, to_room, lit):
    light = JOB.get('camLight')
    if not light or float(light.get('level', 0)) <= 0:
        return
    data = bpy.data.lights.new('GraphicaCameraLight', 'POINT')
    data.energy = 1.0
    setting(data, None, 'shadow_soft_size', 0.0)
    setting(data, None, 'use_shadow', False)
    if hasattr(data, 'cycles'):
        setting(data.cycles, None, 'cast_shadow', False)
    data.use_nodes = True
    tree = data.node_tree
    emit = next((n for n in tree.nodes if n.type == 'EMISSION'), None)
    if emit is None:
        return
    falloff = tree.nodes.new('ShaderNodeLightFalloff')
    falloff.inputs['Strength'].default_value = 1.0
    setting(falloff, 'Smooth', None, 0.0)
    flat = falloff.outputs['Constant']
    reach = float(light.get('reach', 0))
    level = float(light['level']) * CAMERA_LIGHT_SCALE
    if reach > 0:
        away = node_math(tree, 'SQRT', flat, 0.0)
        fade = node_math(tree, 'POWER', node_math(tree, 'SUBTRACT', 1.0, node_math(tree, 'DIVIDE', away, reach), clamp=True), float(light.get('decay', 1.0)))
        strength = node_math(tree, 'MULTIPLY', node_math(tree, 'MULTIPLY', flat, fade), level)
    else:
        strength = node_math(tree, 'MULTIPLY', flat, level)
    tree.links.new(strength, emit.inputs['Strength'])
    obj = bpy.data.objects.new('GraphicaCameraLight', data)
    obj.location = to_room @ Vector(light['at'])
    scene.collection.objects.link(obj)
    if hasattr(obj, 'light_linking'):
        group = bpy.data.collections.new('GraphicaCameraLightCar')
        for o in lit:
            group.objects.link(o)
        obj.light_linking.receiver_collection = group


STUDIO_WORLD = 0.25
STUDIO_RING = 0.5625
STUDIO_EXPOSURE = 3.4
STUDIO_RING_STEPS = 24
STUDIO_FADE = (18.0, 70.0)
STUDIO_SKY_STEPS = (0.0, 0.015, 0.03, 0.05, 0.07, 0.09, 0.12, 0.16, 0.21, 0.27, 0.34, 0.42, 0.5, 0.6, 0.75, 1.0)


def studio_sky(y, ground, band, top):
    def smooth(a, b, x):
        t = min(1.0, max(0.0, (x - a) / (b - a)))
        return t * t * (3.0 - 2.0 * t)
    a, b = smooth(0.0, 0.12, y), smooth(0.06, 0.6, y)
    low = [g + (h - g) * a for g, h in zip(ground, band)]
    return [v + (t - v) * b for v, t in zip(low, top)]


def studio_ring(scene, index, ring, group, sky_fix):
    half, radius, width = float(ring['a']), float(ring['r']), float(ring['w'])
    centre = [float(v) for v in ring['c'][:3]]
    outline = []
    for side, start in ((1.0, -math.pi / 2.0), (-1.0, math.pi / 2.0)):
        for step in range(STUDIO_RING_STEPS + 1):
            angle = start + math.pi * step / STUDIO_RING_STEPS
            outline.append((side * half, math.cos(angle), math.sin(angle)))
    count = len(outline)
    verts = []
    for rad in (radius + width / 2.0, radius - width / 2.0):
        for cx, cos, sin in outline:
            verts.append((group[0] + centre[0] + cx + rad * cos, -(group[2] + centre[2] + rad * sin), group[1] + centre[1]))
    faces = [(i, (i + 1) % count, count + (i + 1) % count, count + i) for i in range(count)]
    mesh = bpy.data.meshes.new('Graphica studio ring %d' % index)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    holder = bpy.data.objects.new('Graphica studio ring %d' % index, mesh)
    scene.collection.objects.link(holder)
    mat = bpy.data.materials.new('Graphica studio ring %d' % index)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    nodes.clear()
    out = nodes.new('ShaderNodeOutputMaterial')
    glow = nodes.new('ShaderNodeEmission')
    light = [float(v) * m for v, m in zip(ring['light'][:3], sky_fix)]
    peak = max(max(light), 1e-6)
    glow.inputs['Color'].default_value = tuple(v / peak for v in light) + (1.0,)
    glow.inputs['Strength'].default_value = STUDIO_RING * peak
    mat.node_tree.links.new(glow.outputs['Emission'], out.inputs['Surface'])
    holder.data.materials.append(mat)


def studio_panel(scene, panel, group, sky_fix):
    import base64
    path = os.path.join(os.path.dirname(os.path.abspath(ARGS[0])), 'panel.png')
    with open(path, 'wb') as f:
        f.write(base64.b64decode(panel['mask']))
    image = bpy.data.images.load(path)
    image.colorspace_settings.name = 'Non-Color'
    half, y = float(panel['half']), float(panel['y'])
    corners = [(-half, -half), (half, -half), (half, half), (-half, half)]
    mesh = bpy.data.meshes.new('Graphica studio panel')
    mesh.from_pydata([(group[0] + x, -(group[2] + z), group[1] + y) for x, z in corners], [], [(0, 1, 2, 3)])
    uv = mesh.uv_layers.new(name='UVMap')
    for loop in mesh.loops:
        x, z = corners[loop.vertex_index]
        uv.data[loop.index].uv = ((x + half) / (2.0 * half), (z + half) / (2.0 * half))
    mesh.update()
    holder = bpy.data.objects.new('Graphica studio panel', mesh)
    scene.collection.objects.link(holder)
    mat = bpy.data.materials.new('Graphica studio panel')
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out = nodes.new('ShaderNodeOutputMaterial')
    smooth = nodes.new('ShaderNodeTexImage')
    smooth.image = image
    smooth.interpolation = 'Linear'
    exact = nodes.new('ShaderNodeTexImage')
    exact.image = image
    exact.interpolation = 'Closest'
    cover = nodes.new('ShaderNodeSeparateColor')
    which = nodes.new('ShaderNodeSeparateColor')
    links.new(smooth.outputs['Color'], cover.inputs['Color'])
    links.new(exact.outputs['Color'], which.inputs['Color'])
    total = None
    for k, light in enumerate(panel.get('parts') or []):
        pick = nodes.new('ShaderNodeMath')
        pick.operation = 'COMPARE'
        pick.inputs[1].default_value = k * 32.0 / 255.0
        pick.inputs[2].default_value = 8.0 / 255.0
        links.new(which.outputs['Green'], pick.inputs[0])
        scale = nodes.new('ShaderNodeVectorMath')
        scale.operation = 'SCALE'
        scale.inputs[0].default_value = [float(v) * m * STUDIO_RING for v, m in zip(light[:3], sky_fix)]
        links.new(pick.outputs['Value'], scale.inputs['Scale'])
        if total is None:
            total = scale.outputs['Vector']
        else:
            add = nodes.new('ShaderNodeVectorMath')
            add.operation = 'ADD'
            links.new(total, add.inputs[0])
            links.new(scale.outputs['Vector'], add.inputs[1])
            total = add.outputs['Vector']
    glow = nodes.new('ShaderNodeEmission')
    glow.inputs['Strength'].default_value = 1.0
    if total is not None:
        links.new(total, glow.inputs['Color'])
    clear = nodes.new('ShaderNodeBsdfTransparent')
    blend = nodes.new('ShaderNodeMixShader')
    links.new(cover.outputs['Red'], blend.inputs[0])
    links.new(clear.outputs['BSDF'], blend.inputs[1])
    links.new(glow.outputs['Emission'], blend.inputs[2])
    links.new(blend.outputs['Shader'], out.inputs['Surface'])
    holder.data.materials.append(mat)


def build_studio(scene):
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    try:
        scene.view_settings.view_transform = 'Filmic'
        scene.view_settings.look = 'None'
    except TypeError:
        scene.view_settings.view_transform = 'AgX'
    scene.view_settings.exposure = math.log2(STUDIO_EXPOSURE)
    studio = JOB.get('studio') or {}
    light = JOB.get('lights') or {}
    level = float(studio['level']) if 'level' in studio else float(light.get('level', 0.5)) / 0.5
    tint = [float(v) for v in studio.get('tint', light.get('color', (1.0, 1.0, 1.0)))[:3]]
    cal = studio.get('cal') or {}
    fix = lambda key: [float(v) for v in (cal.get(key) or (1.0, 1.0, 1.0))[:3]]
    sky_fix = fix('sky')
    paint = lambda key, fallback: [float(v) * t * m for v, t, m in zip(studio.get(key, fallback), tint, sky_fix)]
    top, band, ground = paint('sky', (1.15, 1.3, 1.6)), paint('horizon', (0.8, 0.86, 0.98)), paint('ground', (1.85, 1.88, 1.95))
    albedo = [float(studio.get('floorAlbedo', 0.75))] * 3
    ground_y = float(JOB['group'][1])

    world = bpy.data.worlds.new('Graphica studio')
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    coords = nt.nodes.new('ShaderNodeTexCoord')
    split = nt.nodes.new('ShaderNodeSeparateXYZ')
    remap = nt.nodes.new('ShaderNodeMapRange')
    remap.inputs['From Min'].default_value = -1.0
    remap.inputs['From Max'].default_value = 1.0
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.interpolation = 'LINEAR'
    stops = ramp.color_ramp.elements
    stops[0].position = 0.0
    stops[0].color = tuple(ground) + (1.0,)
    stops[1].position = 1.0
    stops[1].color = tuple(studio_sky(1.0, ground, band, top)) + (1.0,)
    for y in STUDIO_SKY_STEPS[:-1]:
        stops.new(0.5 + y / 2.0).color = tuple(studio_sky(y, ground, band, top)) + (1.0,)
    background = nt.nodes.new('ShaderNodeBackground')
    background.inputs['Strength'].default_value = STUDIO_WORLD * level
    output = nt.nodes.new('ShaderNodeOutputWorld')
    nt.links.new(coords.outputs['Generated'], split.inputs['Vector'])
    nt.links.new(split.outputs['Z'], remap.inputs['Value'])
    nt.links.new(remap.outputs['Result'], ramp.inputs['Fac'])
    nt.links.new(ramp.outputs['Color'], background.inputs['Color'])
    nt.links.new(background.outputs['Background'], output.inputs['Surface'])

    mesh = bpy.data.meshes.new('Graphica studio floor')
    half = 2000.0
    mesh.from_pydata([(-half, -half, ground_y), (half, -half, ground_y), (half, half, ground_y), (-half, half, ground_y)], [], [(0, 1, 2, 3)])
    mesh.update()
    floor = bpy.data.objects.new('Graphica studio floor', mesh)
    scene.collection.objects.link(floor)
    mat = bpy.data.materials.new('Graphica studio floor')
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    out = next(n for n in nodes if n.type == 'OUTPUT_MATERIAL')
    surface = principled(mat)
    surface.inputs['Base Color'].default_value = tuple(min(1.0, a) for a in albedo) + (1.0,)
    surface.inputs['Roughness'].default_value = 0.9
    lit = surface.outputs['BSDF']
    extra = [max(0.0, a - 1.0) for a in albedo]
    if any(v > 0 for v in extra):
        more = nodes.new('ShaderNodeBsdfDiffuse')
        more.inputs['Color'].default_value = tuple(extra) + (1.0,)
        both = nodes.new('ShaderNodeAddShader')
        links.new(lit, both.inputs[0])
        links.new(more.outputs['BSDF'], both.inputs[1])
        lit = both.outputs['Shader']
    glow = nodes.new('ShaderNodeEmission')
    glow.inputs['Color'].default_value = tuple(ground) + (1.0,)
    glow.inputs['Strength'].default_value = STUDIO_WORLD * level
    geo = nodes.new('ShaderNodeNewGeometry')
    away = nodes.new('ShaderNodeVectorMath')
    away.operation = 'LENGTH'
    links.new(geo.outputs['Position'], away.inputs[0])
    fade = nodes.new('ShaderNodeMapRange')
    fade.interpolation_type = 'SMOOTHSTEP'
    fade.inputs['From Min'].default_value = STUDIO_FADE[0]
    fade.inputs['From Max'].default_value = STUDIO_FADE[1]
    links.new(away.outputs['Value'], fade.inputs['Value'])
    blend = nodes.new('ShaderNodeMixShader')
    links.new(fade.outputs['Result'], blend.inputs[0])
    links.new(lit, blend.inputs[1])
    links.new(glow.outputs['Emission'], blend.inputs[2])
    links.new(blend.outputs['Shader'], out.inputs['Surface'])
    floor.data.materials.append(mat)

    group = [float(v) for v in JOB['group'][:3]]
    for index, ring in enumerate(studio.get('rings') or []):
        studio_ring(scene, index, ring, group, sky_fix)
    if studio.get('panel'):
        studio_panel(scene, studio['panel'], group, sky_fix)


SPACE_STARS = ((40.0, 2.2, 0.85, 1.5), (90.0, 1.5, 0.94, 0.7))
SPACE_SUN_ANGLE = 2.0
SPACE_RIM_ANGLE = 25.0
SPACE_SHEEN = (0.55, 0.58, 0.62)
SPACE_SHEEN_RISE = (0.0, 0.7)


def vec_math(tree, op, a, b=None):
    node = tree.nodes.new('ShaderNodeVectorMath')
    node.operation = op
    for i, v in enumerate((a, b)):
        if v is None or (op == 'SCALE' and i == 1):
            continue
        if isinstance(v, (tuple, list)):
            node.inputs[i].default_value = v
        else:
            tree.links.new(v, node.inputs[i])
    if op == 'SCALE' and b is not None:
        scale = node.inputs['Scale']
        if isinstance(b, float):
            scale.default_value = b
        else:
            tree.links.new(b, scale)
    return node.outputs['Vector']


def space_stars(nt, direction, scale, radius, keep, level):
    cells = nt.nodes.new('ShaderNodeTexVoronoi')
    setting(cells, None, 'voronoi_dimensions', '3D')
    setting(cells, None, 'feature', 'F1')
    cells.inputs['Scale'].default_value = scale
    setting(cells, 'Randomness', None, 1.0)
    nt.links.new(direction, cells.inputs['Vector'])
    pick = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(cells.outputs['Color'], pick.inputs['Vector'])
    core = nt.nodes.new('ShaderNodeMapRange')
    core.interpolation_type = 'SMOOTHSTEP'
    core.inputs['From Min'].default_value = 0.0
    core.inputs['From Max'].default_value = radius
    core.inputs['To Min'].default_value = 1.0
    core.inputs['To Max'].default_value = 0.0
    nt.links.new(cells.outputs['Distance'], core.inputs['Value'])
    shown = node_math(nt, 'GREATER_THAN', pick.outputs['X'], keep)
    bright = node_math(nt, 'POWER', pick.outputs['Y'], 3.0)
    bright = node_math(nt, 'ADD', node_math(nt, 'MULTIPLY', bright, 0.6), 0.4)
    amount = node_math(nt, 'MULTIPLY', node_math(nt, 'MULTIPLY', core.outputs['Result'], shown), node_math(nt, 'MULTIPLY', bright, level))
    tint = vec_math(nt, 'ADD', (1.0, 1.0, 1.0), vec_math(nt, 'SCALE', (-0.22, -0.12, 0.0), pick.outputs['Z']))
    return vec_math(nt, 'SCALE', tint, amount)


def build_space(scene):
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    space = JOB.get('space') or {}
    for transform in ('Khronos PBR Neutral', 'Standard'):
        try:
            scene.view_settings.view_transform = transform
            break
        except TypeError:
            pass
    try:
        scene.view_settings.look = 'None'
    except TypeError:
        pass
    scene.view_settings.exposure = math.log2(max(0.01, float(space.get('exposure', 1.0))))

    world = bpy.data.worlds.new('Graphica space')
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    coords = nt.nodes.new('ShaderNodeTexCoord')
    lit = None
    env = space.get('env')
    if env:
        import base64
        path = os.path.join(os.path.dirname(JOB['output']), 'space-env.hdr')
        with open(path, 'wb') as f:
            f.write(base64.b64decode(env))
        tex = nt.nodes.new('ShaderNodeTexEnvironment')
        tex.image = bpy.data.images.load(path)
        lit = vec_math(nt, 'SCALE', tex.outputs['Color'], float(space.get('refl', 1.0)))
    hemi = space.get('hemi')
    if hemi and float(hemi.get('level', 0)) > 0:
        split = nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(coords.outputs['Generated'], split.inputs['Vector'])
        up = node_math(nt, 'ADD', node_math(nt, 'MULTIPLY', split.outputs['Z'], 0.5), 0.5)
        sky, ground = tuple(float(v) for v in hemi['sky'][:3]), tuple(float(v) for v in hemi['ground'][:3])
        gradient = vec_math(nt, 'ADD', ground, vec_math(nt, 'SCALE', tuple(a - b for a, b in zip(sky, ground)), up))
        gradient = vec_math(nt, 'SCALE', gradient, float(hemi['level']))
        lit = gradient if lit is None else vec_math(nt, 'ADD', lit, gradient)
    around = nt.nodes.new('ShaderNodeBackground')
    around.inputs['Strength'].default_value = 1.0
    if lit is not None:
        nt.links.new(lit, around.inputs['Color'])
    else:
        around.inputs['Color'].default_value = (0.0, 0.0, 0.0, 1.0)
    stars = None
    pixel = math.radians(float(JOB['camera']['fov'])) / max(1, int(JOB['height']))
    for scale, size, keep, level in SPACE_STARS:
        layer = space_stars(nt, coords.outputs['Generated'], scale, size * pixel * scale, keep, level)
        stars = layer if stars is None else vec_math(nt, 'ADD', stars, layer)
    sky = nt.nodes.new('ShaderNodeBackground')
    sky.inputs['Strength'].default_value = 1.0
    nt.links.new(stars, sky.inputs['Color'])
    path = nt.nodes.new('ShaderNodeLightPath')
    high = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(coords.outputs['Generated'], high.inputs['Vector'])
    rise = nt.nodes.new('ShaderNodeMapRange')
    rise.interpolation_type = 'SMOOTHSTEP'
    rise.inputs['From Min'].default_value = SPACE_SHEEN_RISE[0]
    rise.inputs['From Max'].default_value = SPACE_SHEEN_RISE[1]
    nt.links.new(high.outputs['Z'], rise.inputs['Value'])
    sheen = vec_math(nt, 'SCALE', SPACE_SHEEN, rise.outputs['Result'])
    shine = nt.nodes.new('ShaderNodeBackground')
    shine.inputs['Strength'].default_value = 1.0
    nt.links.new(sheen if lit is None else vec_math(nt, 'ADD', lit, sheen), shine.inputs['Color'])
    seen = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(path.outputs['Is Glossy Ray'], seen.inputs[0])
    nt.links.new(around.outputs['Background'], seen.inputs[1])
    nt.links.new(shine.outputs['Background'], seen.inputs[2])
    both = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(path.outputs['Is Camera Ray'], both.inputs[0])
    nt.links.new(seen.outputs['Shader'], both.inputs[1])
    nt.links.new(sky.outputs['Background'], both.inputs[2])
    output = nt.nodes.new('ShaderNodeOutputWorld')
    nt.links.new(both.outputs['Shader'], output.inputs['Surface'])

    for i, light in enumerate(space.get('suns') or []):
        power = float(light.get('power', 0))
        if power <= 0:
            continue
        d = Vector(light['dir'])
        d = Vector((d.x, -d.z, d.y)).normalized()
        sun = bpy.data.lights.new('Graphica space sun %d' % i, 'SUN')
        sun.energy = power * math.pi
        sun.color = [float(v) for v in light.get('color', (1.0, 1.0, 1.0))[:3]]
        sun.angle = math.radians(SPACE_RIM_ANGLE if light.get('rim') else SPACE_SUN_ANGLE)
        holder = bpy.data.objects.new('Graphica space sun %d' % i, sun)
        scene.collection.objects.link(holder)
        holder.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()


def save_car(scene, parts):
    # "Open car in Blender": the car with its finished materials, under one empty to move it by,
    # every picture packed in so the .blend works after the temp folder is gone.
    status('saving')
    holder = bpy.data.objects.new('Graphica Car', None)
    holder.empty_display_type = 'ARROWS'
    holder.empty_display_size = 1.5
    group = bpy.data.collections.new('Graphica Car')
    scene.collection.children.link(group)
    group.objects.link(holder)
    for o in parts:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        group.objects.link(o)
        if o.parent is None:
            keep = o.matrix_world.copy()
            o.parent = holder
            o.matrix_world = keep
    world = scene.world or bpy.data.worlds.new('World')
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get('Background')
    if bg is not None:
        bg.inputs['Color'].default_value = (0.8, 0.8, 0.8, 1)
        bg.inputs['Strength'].default_value = 1.0
    for image in bpy.data.images:
        if image.source == 'FILE' and not image.packed_file:
            try:
                image.pack()
            except RuntimeError:
                pass
    bpy.ops.wm.save_as_mainfile(filepath=JOB['save'], compress=True)
    status('done')


def main():
    scene = bpy.context.scene
    status('device ' + gpu(scene))
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = int(JOB['samples'])
    noise = float(JOB.get('noise', 0 if JOB.get('denoise', True) else 1) or 0)
    scene.cycles.use_denoising = noise < 1
    if 0 < noise < 1:
        for layer in scene.view_layers:
            setting(layer.cycles, None, 'denoising_store_passes', True)
    scene.render.resolution_x = int(JOB['width'])
    scene.render.resolution_y = int(JOB['height'])
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'

    light = JOB['lights']
    tint = Vector(light['color'][:3])
    level = float(light['level'])
    rings = light.get('rings') or []
    for mat in bpy.data.materials:
        if not mat.use_nodes:
            continue
        ring = re.fullmatch(r'ring (\d+)', mat.name.strip().lower())
        own = rings[int(ring.group(1)) - 1] if ring and 0 < int(ring.group(1)) <= len(rings) else None
        mat_tint = Vector(own['color'][:3]) if own else tint
        mat_level = float(own['level']) if own else level
        for node in mat.node_tree.nodes:
            if node.type == 'EMISSION':
                node.inputs['Strength'].default_value *= mat_level
                c = node.inputs['Color'].default_value
                node.inputs['Color'].default_value = (c[0] * mat_tint.x, c[1] * mat_tint.y, c[2] * mat_tint.z, c[3])

    if JOB.get('save'):
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o, do_unlink=True)
    if JOB.get('scene') == 'studio':
        build_studio(scene)
    elif JOB.get('scene') == 'space':
        build_space(scene)
    room_finishes()

    status('loading car')
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=JOB['car'])
    added = [o for o in bpy.data.objects if o not in before]

    B = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    spot = Vector(JOB['spot'])
    group = Vector(JOB['group'])
    toRoom = Matrix.Translation(spot) @ Matrix.Rotation(-float(JOB['turn']), 4, 'Y') @ Matrix.Translation(-group)
    frame = B @ toRoom
    place = frame @ matrix(JOB['model']) @ B.inverted()
    for o in added:
        if o.parent is None:
            o.matrix_world = place @ o.matrix_world

    lift_layers(added, set(int(i) for i in JOB.get('layers', [])))
    part_glass(added, set(int(i) for i in JOB.get('glass', [])))

    skip = {'graphica_m%d' % int(i) for kind in ('body', 'glass') for i in JOB.get(kind, [])}
    try:
        shine_maps(JOB['car'], skip)
    except (OSError, ValueError, KeyError):
        pass
    livery = bpy.data.images.load(JOB['livery'])
    finish = JOB['finish']
    finish_map = None
    if JOB.get('finishMap'):
        import base64
        path = os.path.join(os.path.dirname(os.path.abspath(ARGS[0])), 'finish.png')
        with open(path, 'wb') as f:
            f.write(base64.b64decode(JOB['finishMap']))
        finish_map = bpy.data.images.load(path)
        finish_map.colorspace_settings.name = 'Non-Color'
    body_glass = bool(JOB.get('bodyGlass'))
    kinds = {}
    for kind in ('cut', 'glass', 'body'):
        for index in JOB.get(kind, []):
            kinds['graphica_m%d' % int(index)] = kind
    for index in JOB.get('glass', []):
        kinds['graphica_s%d' % int(index)] = 'cut'
    for name, kind in kinds.items():
        mat = bpy.data.materials.get(name)
        if mat is not None:
            node = principled(mat)
            if node is None:
                continue
            link = node.inputs['Base Color'].links
            original = link[0].from_node if link and link[0].from_node.type == 'TEX_IMAGE' else None
            if kind == 'body':
                tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
                tex.image = livery
                if original is not None:
                    tex.location = original.location.x, original.location.y - 300
                    uv = original.inputs['Vector'].links
                    if uv:
                        mat.node_tree.links.new(uv[0].from_socket, tex.inputs['Vector'])
                mat.node_tree.links.new(tex.outputs['Color'], node.inputs['Base Color'])
                node.inputs['Metallic'].default_value = finish['metal']
                node.inputs['Roughness'].default_value = max(0.04, finish['rough'])
                if 'Coat Weight' in node.inputs:
                    node.inputs['Coat Weight'].default_value = finish['coat'] * 0.5
                if 'Specular IOR Level' in node.inputs:
                    node.inputs['Specular IOR Level'].default_value = 0.0
                    node.inputs['Coat Roughness'].default_value = 0.06
                if finish_map is not None:
                    paint_finish(mat, node, tex, finish_map)
                if body_glass and original is not None:
                    see_through(mat, node, original, 0.5)
            elif original is not None:
                see_through(mat, node, original, 1.01 if kind == 'glass' else 0.5, clip=kind == 'cut')

    tint_wheels(JOB.get('wheels') or [], JOB.get('wheelColor'), JOB.get('wheelMasks') or {}, JOB.get('wheelFinish'), JOB.get('wheelFinishMasks') or {})
    mirrors = add_mirrors(scene, frame @ matrix(JOB['model']))
    add_camera_light(scene, frame, added + mirrors)

    cam = JOB['camera']
    q = cam['quaternion']
    view = Matrix.Translation(Vector(cam['position'])) @ Quaternion((q[3], q[0], q[1], q[2])).to_matrix().to_4x4()
    data = bpy.data.cameras.new('GraphicaCamera')
    camera = bpy.data.objects.new('GraphicaCamera', data)
    scene.collection.objects.link(camera)
    camera.matrix_world = frame @ view
    data.sensor_fit = 'VERTICAL'
    data.angle_y = math.radians(float(cam['fov']))
    data.clip_start = 0.02
    data.clip_end = 500
    scene.camera = camera

    if JOB.get('save'):
        save_car(scene, added + mirrors)
        return
    glow(scene)
    status('rendering')
    bpy.app.handlers.render_stats.append(on_stats)
    raw = os.path.splitext(JOB['output'])[0] + '-raw.png'
    scene.render.filepath = raw
    bpy.ops.render.render(write_still=True)
    bpy.app.handlers.render_stats.remove(on_stats)
    film(raw, JOB['output'])
    status('done')


try:
    main()
except Exception:
    status('error ' + traceback.format_exc().splitlines()[-1])
