<div align="center">

<img src="Graphica-icon.png" width="88" alt="Graphica">

# Graphica

**Paint your iRacing car, saved straight into iRacing. One free Windows app.**

[![Download](https://img.shields.io/github/v/release/king-tulip999/Graphica?label=Download&style=for-the-badge&color=e0157a)](https://github.com/king-tulip999/Graphica/releases/latest)
&nbsp;
[![Discord](https://img.shields.io/badge/Discord-Graphica-5865f2?style=for-the-badge)](https://discord.gg/WeWs6spYep)
&nbsp;
![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-2b2b3a?style=for-the-badge)
&nbsp;
![Free](https://img.shields.io/badge/Free-no%20subscription-2b2b3a?style=for-the-badge)

</div>

<br>

A livery editor made for iRacing: it loads the car's paint template from iRacing, and every save lands in your iRacing paint folder, ready for the next session.

## Painting

| Feature | What it does |
| --- | --- |
| **Shapes and text** | Boxes, circles, polygons and stars, slanted stripes, race numbers with a panel, text that arches or runs along a line in 110 built-in fonts or your Windows fonts, and your own shapes with the pen |
| **Brushes** | Brush, eraser, blur, smudge and clone, with flow and spacing, and pen pressure on a drawing tablet |
| **Fills** | Paint bucket, gradients and a panel fill that paints a whole panel of the car template in one click |
| **Selections** | Marquee, lasso and magic wand with feathered edges; painting then stays inside the selection |
| **Layers** | Groups, blend modes, clipping, locking, and shapes merged, cut or intersected |
| **Team colors** | Main, second and accent colors linked to every shape painted in them, so one change recolors the whole car |
| **Graphics library** | Ready-made number panels, stripes, patterns and materials in your team colors. Your own layers and groups can be saved to it |
| **Mirror** | A copy of a shape on the other side of the car, and a view of where it lands there |
| **Finish** | Matte, metallic or chrome painted straight onto the car, exported as the shine map iRacing uses |

## On the car

| Feature | What it does |
| --- | --- |
| **3D view** | Paint on the 3D car, or on the flat sheet and the car side by side, both editable. Text can be projected from the view so it wraps across panel gaps. Car models download per car |
| **Guides** | Template wireframe, rulers, guide lines and a snapping grid, on the flat sheet and on the car |
| **Scene** | The Studio, with adjustable light and a turntable |
| **Pictures** | Save picture saves the 3D view as a PNG or JPG up to 3840 px wide. Render Blender scenes makes photo-style renders of the same angle (needs Blender 4.2 or newer) |

## Your designs

| Feature | What it does |
| --- | --- |
| **Import** | PNG, JPG, SVG, TGA or a Photoshop file with every layer and group kept, by button, drag and drop or Ctrl+V. A plain background around a logo can be made see-through |
| **My designs** | Save, rename, duplicate and delete designs, several at once with Ctrl-click or Shift-click. Each one saves as a file you can back up or move to another PC |
| **Export** | Save to iRacing writes the paint, on every change if you like. A design also exports as PNG, JPG or a PSD with every layer |
| **Trading Paints** | Graphica tells you when Trading Paints could replace your paint in a session |

<br>

## Getting started

1. **[Download](https://github.com/king-tulip999/Graphica/releases/latest)** `Graphica.exe`.
2. Run it. Windows will say it protected your PC: click **More info → Run anyway**.
3. Pick a few options on the setup screen and click **Get started**. If it runs from Downloads, the setup screen offers to move it to its own install folder.
4. Start a new design and pick your car: Graphica loads its paint template from iRacing.

> [!TIP]
> Graphica doesn't need administrator rights.

> [!NOTE]
> Painted in Velocita's Livery Shop before? The first start copies your designs and versions over. Velocita's folder is left as it was.

<br>

## Questions

<details>
<summary><b>Why does Windows warn me?</b></summary>
<br>

The exe isn't code-signed (certificates cost money every year). To check your copy, compare `Get-FileHash Graphica.exe` in PowerShell with the `.sha256` file on the release page. The built-in updater checks every download's signature before installing it.
</details>

<details>
<summary><b>Is it safe with anti-cheat?</b></summary>
<br>

Nothing is injected into iRacing: Graphica writes paint files into `Documents\iRacing\paint`, like any paint tool.
</details>

<details>
<summary><b>What does it send online?</b></summary>
<br>

An update check against GitHub releases (if you leave it on), iRacing's car templates when you load one, and the 3D car models you choose to download. No accounts, no telemetry. Your designs stay on your PC.
</details>

<details>
<summary><b>How do updates work?</b></summary>
<br>

Graphica checks for updates in Settings → Updates. **Install and restart** downloads, verifies and swaps the exe. Your designs and settings are kept.
</details>

<details>
<summary><b>How do I uninstall?</b></summary>
<br>

1. Turn off **Start with Windows** if you turned it on.
2. Quit from the tray.
3. Delete `Graphica.exe` and `%APPDATA%\Graphica` (this deletes your designs too: export the ones you want to keep first). Paints already saved into iRacing stay.
</details>

<details>
<summary><b>Credits</b></summary>
<br>

| What | Used for | License |
| --- | --- | --- |
| [.NET, WPF and Windows Forms](https://github.com/dotnet) (Microsoft) | The app framework | MIT |
| [WebView2](https://developer.microsoft.com/microsoft-edge/webview2) (Microsoft) | The paint editor's page | Microsoft |
| [three.js](https://threejs.org) | The 3D view | MIT |
| Basis Universal, ktx-parse, zstddec | Reading the 3D car models' textures | Apache 2.0, MIT, BSD |
| [Lucide](https://lucide.dev) | Icons (some adapted) | ISC |
| [Saira](https://github.com/Omnibus-Type/Saira) by Omnibus-Type | The app font and wordmark | SIL Open Font License 1.1 |
| [ag-psd](https://github.com/Agamnentzar/ag-psd) by Agamnentzar | Photoshop file import | MIT |
| [Google Fonts](https://fonts.google.com): 110 font families, among them Anton, Bebas Neue, Orbitron, Oswald, Racing Sans One, Russo One and Teko | Text on your car | SIL Open Font License 1.1, nine under Apache 2.0 |
| [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | Hardware sensors (in the shared code) | MPL 2.0 |

Full license texts ship with the components (`Saira-OFL.txt` beside the fonts, and the editor's font, three.js and ag-psd licenses inside its files).
</details>

<br>

<sub>iRacing is a trademark of iRacing.com Motorsport Simulations, LLC. Trading Paints belongs to its owners. Graphica isn't affiliated with or endorsed by any of them.</sub>
