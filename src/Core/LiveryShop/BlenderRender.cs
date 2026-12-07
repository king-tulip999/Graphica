using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Core.Services;
using Microsoft.Win32;

namespace Core.LiveryShop;

internal sealed record BlenderInstall(string Exe, Version Version);

internal static class BlenderRender
{
    public const string SceneKey = "showroom-scene";
    public static readonly Version Minimum = new(4, 2);
    private const string ScriptResource = "blender-render.py";

    private static BlenderInstall? _found;
    private static Version? _tooOld;
    private static Task? _search;
    private static int _busy;

    public static Version? TooOld => _tooOld;

    public static bool Busy => Volatile.Read(ref _busy) != 0;

    private static readonly string[] BuiltInScenes = ["studio", "space", "car"];

    public static bool IsBuiltInScene(JsonElement job) =>
        job.TryGetProperty("scene", out var scene) && scene.ValueKind == JsonValueKind.String && BuiltInScenes.Contains(scene.GetString());

    public static async Task<BlenderInstall?> FindAsync()
    {
        if (_found is not null && File.Exists(_found.Exe)) return _found;
        _search ??= SearchAsync();
        try { await _search; }
        finally { _search = null; }
        return _found;
    }

    private static async Task SearchAsync()
    {
        _found = null;
        _tooOld = null;
        foreach (var exe in Candidates().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Exists(exe)) continue;
            if (await VersionOf(exe) is not { } version) continue;
            if (version >= Minimum) { _found = new BlenderInstall(exe, version); return; }
            if (_tooOld is null || version > _tooOld) _tooOld = version;
        }
    }

    private static bool Exists(string path)
    {
        try { return File.Exists(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    private static IEnumerable<string> Candidates()
    {
        var found = new List<string>();
        void Add(Func<string> path)
        {
            try { found.Add(path()); }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
        {
            if (root.Length == 0) continue;
            string foundation = Path.Combine(root, "Blender Foundation");
            try
            {
                if (Directory.Exists(foundation))
                    foreach (var dir in Directory.EnumerateDirectories(foundation).OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
                        Add(() => Path.Combine(dir, "blender.exe"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        Add(() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string steam
            ? Path.Combine(steam.Replace('/', '\\'), "steamapps", "common", "Blender", "blender.exe")
            : "");
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            Add(() => Path.Combine(dir, "blender.exe"));
        string apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps");
        Add(() => Path.Combine(apps, "blender-launcher.exe"));
        Add(() => Path.Combine(apps, "blender.exe"));
        return found.Where(p => p.Length > 0);
    }

    private static async Task<Version?> VersionOf(string exe)
    {
        string file = Path.Combine(Path.GetTempPath(), "graphica-blender-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            string code = "import bpy;open(r'" + file.Replace("'", "") + "','w').write('%d.%d' % bpy.app.version[:2])";
            if (!await RunAsync(exe, ["-b", "--factory-startup", "--python-expr", code], TimeSpan.FromSeconds(90), null, CancellationToken.None)) return null;
            for (int i = 0; i < 20 && !File.Exists(file); i++) await Task.Delay(250);
            return File.Exists(file) && Version.TryParse(File.ReadAllText(file).Trim(), out var v) ? v : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        finally { TryDelete(file); }
    }

    private static async Task<bool> RunAsync(string exe, string[] args, TimeSpan limit, Action? tick, CancellationToken token)
    {
        if (!External.Allowed("Blender")) return false;
        var info = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var a in args) info.ArgumentList.Add(a);
        Process? process;
        try { process = Process.Start(info); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return false; }
        if (process is null) return false;
        ChildJob.Add(process);
        using (process)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            stop.CancelAfter(limit);
            try
            {
                while (!process.HasExited)
                {
                    tick?.Invoke();
                    await Task.Delay(500, stop.Token);
                }
                tick?.Invoke();
                return true;
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                throw;
            }
        }
    }

    public static async Task<byte[]> RenderAsync(BlenderInstall blender, JsonElement job, byte[] car, byte[]? scene, byte[] livery, Action<string> status, CancellationToken token, string? saveTo = null)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) throw new InvalidOperationException("Blender is already rendering a picture.");
        string dir = Path.Combine(Path.GetTempPath(), "Graphica render " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            SweepOldRenders();
            Directory.CreateDirectory(dir);
            string carPath = Path.Combine(dir, "car.glb"), scenePath = Path.Combine(dir, "scene.blend"), liveryPath = Path.Combine(dir, "livery.png");
            string scriptPath = Path.Combine(dir, "render.py"), jobPath = Path.Combine(dir, "job.json"), output = Path.Combine(dir, "render.png"), statusPath = Path.Combine(dir, "status.txt");
            var node = JsonNode.Parse(job.GetRawText()) as JsonObject ?? throw new InvalidOperationException("The render settings were unreadable.");
            await File.WriteAllBytesAsync(carPath, LabelMaterials(car, SolidParts(node)), token);
            if (scene is not null) await File.WriteAllBytesAsync(scenePath, scene, token);
            await File.WriteAllBytesAsync(liveryPath, livery, token);
            await File.WriteAllTextAsync(scriptPath, Script(), token);
            node["car"] = carPath;
            node["livery"] = liveryPath;
            node["output"] = output;
            node["status"] = statusPath;
            if (saveTo is not null) node["save"] = saveTo;
            node["width"] = Math.Clamp(node["width"]?.GetValue<int>() ?? 1920, 64, 7680);
            node["height"] = Math.Clamp(node["height"]?.GetValue<int>() ?? 1080, 64, 7680);
            node["samples"] = Math.Clamp(node["samples"]?.GetValue<int>() ?? 128, 1, 4096);
            await File.WriteAllTextAsync(jobPath, node.ToJsonString(), token);
            string last = "";
            void Tick()
            {
                try
                {
                    string now = File.Exists(statusPath) ? File.ReadAllText(statusPath).Trim() : "";
                    if (now.Length == 0 || now == last) return;
                    last = now;
                    status(now);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            string[] open = scene is null ? ["-b", "--factory-startup"] : ["-b", scenePath];
            if (!await RunAsync(blender.Exe, [.. open, "--python", scriptPath, "--", jobPath], TimeSpan.FromMinutes(30), Tick, token))
                throw new InvalidOperationException("Blender couldn't be started. Check that Blender 4.2 or newer is installed, then try again.");
            for (int i = 0; i < 20 && !File.Exists(output) && !last.StartsWith("error", StringComparison.Ordinal); i++) { await Task.Delay(250, token); Tick(); }
            if (saveTo is not null && File.Exists(saveTo) && last == "done") return [];
            if (saveTo is null && File.Exists(output)) return await File.ReadAllBytesAsync(output, token);
            throw new InvalidOperationException(last.StartsWith("error", StringComparison.Ordinal)
                ? "Blender stopped with an error: " + last[5..].Trim()
                : "Blender closed without making the picture.");
        }
        finally
        {
            for (int i = 0; i < 10; i++)
            {
                try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); break; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { await Task.Delay(500, CancellationToken.None); }
            }
            Volatile.Write(ref _busy, 0);
        }
    }

    // Opens a saved .blend in Blender's normal window; not tied to Graphica, so it stays open.
    public static bool OpenInBlender(BlenderInstall blender, string blend)
    {
        if (!External.Allowed("Blender")) return false;
        var info = new ProcessStartInfo(blender.Exe) { UseShellExecute = false };
        info.ArgumentList.Add(blend);
        return Process.Start(info) is not null;
    }

    private static void SweepOldRenders()
    {
        try
        {
            foreach (string old in Directory.EnumerateDirectories(Path.GetTempPath(), "Graphica render *"))
                try { Directory.Delete(old, recursive: true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static class ChildJob
    {
        private const int ExtendedLimitInformation = 9;
        private const uint KillOnJobClose = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits
        {
            public BasicLimits Basic;
            public IoCounters Io;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimits info, int length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        private static readonly Lazy<IntPtr> Handle = new(() =>
        {
            IntPtr job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) return IntPtr.Zero;
            var info = new ExtendedLimits { Basic = new BasicLimits { LimitFlags = KillOnJobClose } };
            return SetInformationJobObject(job, ExtendedLimitInformation, ref info, Marshal.SizeOf<ExtendedLimits>()) ? job : IntPtr.Zero;
        });

        public static void Add(Process process)
        {
            try { if (Handle.Value != IntPtr.Zero) AssignProcessToJobObject(Handle.Value, process.Handle); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        }
    }

    internal static byte[] LabelMaterials(byte[] glb, IReadOnlyList<(int Mesh, int Primitive)>? solidParts = null)
    {
        if (glb.Length < 20 || BitConverter.ToUInt32(glb, 0) != 0x46546C67 || BitConverter.ToUInt32(glb, 16) != 0x4E4F534A) return glb;
        int jsonLength = BitConverter.ToInt32(glb, 12);
        if (jsonLength <= 0 || 20 + jsonLength > glb.Length) return glb;
        if (JsonNode.Parse(glb.AsSpan(20, jsonLength)) is not JsonObject root || root["materials"] is not JsonArray materials) return glb;
        int originals = materials.Count;
        for (int i = 0; i < originals; i++)
            if (materials[i] is JsonObject material) material["name"] = "graphica_m" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (solidParts is { Count: > 0 } && root["meshes"] is JsonArray meshes)
        {
            var copies = new Dictionary<int, int>();
            foreach (var (mesh, primitive) in solidParts)
            {
                if (mesh < 0 || mesh >= meshes.Count || meshes[mesh]?["primitives"] is not JsonArray primitives || primitive < 0 || primitive >= primitives.Count) continue;
                if (primitives[primitive] is not JsonObject part || part["material"] is not JsonValue value || !value.TryGetValue(out int source) || source < 0 || source >= originals || materials[source] is not JsonObject original) continue;
                if (!copies.TryGetValue(source, out int copy))
                {
                    var clone = original.DeepClone().AsObject();
                    clone["name"] = "graphica_s" + source.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    materials.Add(clone);
                    copy = materials.Count - 1;
                    copies[source] = copy;
                }
                part["material"] = copy;
            }
        }
        byte[] json = System.Text.Encoding.UTF8.GetBytes(root.ToJsonString());
        int padded = (json.Length + 3) & ~3;
        int rest = glb.Length - 20 - jsonLength;
        var result = new byte[20 + padded + rest];
        Array.Copy(glb, result, 12);
        BitConverter.GetBytes(result.Length).CopyTo(result, 8);
        BitConverter.GetBytes(padded).CopyTo(result, 12);
        BitConverter.GetBytes(0x4E4F534A).CopyTo(result, 16);
        json.CopyTo(result, 20);
        for (int i = 20 + json.Length; i < 20 + padded; i++) result[i] = 0x20;
        Array.Copy(glb, 20 + jsonLength, result, 20 + padded, rest);
        return result;
    }

    internal static List<(int Mesh, int Primitive)> SolidParts(JsonObject job)
    {
        var parts = new List<(int, int)>();
        if (job["solidParts"] is not JsonArray list) return parts;
        foreach (var item in list)
            if (item is JsonArray pair && pair.Count == 2 && pair[0] is JsonValue a && pair[1] is JsonValue b && a.TryGetValue(out int mesh) && b.TryGetValue(out int primitive))
                parts.Add((mesh, primitive));
        return parts;
    }

    private static string Script()
    {
        using var stream = typeof(BlenderRender).Assembly.GetManifestResourceStream(ScriptResource) ?? throw new InvalidOperationException("The Blender script is missing from this build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
