<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/Axis%20Tools%20Dark.png">
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/Axis%20Tools%202.png">
  <img alt="Axis Tools" src="docs/assets/Axis%20Tools%202.png" width="340" style="margin-bottom: 16px;" />
</picture>

# Axis Building Generator

**Next-Gen Native Procedural 3D Architecture, PBR Facade & Urban Environment Suite**

[![Platform: Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64)-0078D6?logo=windows&logoColor=white)](https://github.com/MooPuu/Axis-Building-Generator/releases/tag/v1.0.0)
[![Official Website](https://img.shields.io/badge/Website-moopuu.github.io%2FAxis--Building--Generator-10b981?logo=googlechrome&logoColor=white)](https://moopuu.github.io/Axis-Building-Generator/)
[![Built with: C# / .NET 9](https://img.shields.io/badge/Backend-C%23%20%2F%20.NET%209-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![Framework: WPF + WebView2](https://img.shields.io/badge/Framework-WPF%20%2B%20WebView2-0098FF?logo=microsoft&logoColor=white)](https://learn.microsoft.com/en-us/microsoft-edge/webview2/)
[![3D Engine: Three.js](https://img.shields.io/badge/3D%20Engine-Three.js-black?logo=three.js&logoColor=white)](https://threejs.org)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Version: 1.0.0](https://img.shields.io/badge/Release-v1.0.0-success.svg)](https://github.com/MooPuu/Axis-Building-Generator/releases/tag/v1.0.0)

<p align="center">
  <a href="https://moopuu.github.io/Axis-Building-Generator/" target="_blank"><strong>🌐 Visit Official Website &amp; Feature Showcase</strong></a> &nbsp;&bull;&nbsp;
  <a href="https://github.com/MooPuu/Axis-Building-Generator/releases/tag/v1.0.0" target="_blank"><strong>📥 Download v1.0.0 for Windows</strong></a>
</p>

<p align="center">
  <img src="docs/assets/logo.svg" alt="Axis Building Generator Logo" width="140" />
</p>

*A blazingly fast, standalone, hardware-accelerated procedural 3D architecture workstation designed for game developers, environment artists, and architectural visualizers. Synthesize watertight multi-story buildings across 12 architectural styles, simulate environmental weathering and post-apocalyptic structural ruins, and export production-ready binary GLB, glTF 2.0, and Wavefront OBJ assets in milliseconds.*

</div>

---

## 📸 Screenshots

<div align="center">
  <p><strong>Real-Time PBR 3D Viewport — Parisian Haussmann L-Shape with Mansard Roof, Arcade &amp; Streetscape</strong></p>
  <img src="docs/screenshots/overview.png" alt="Axis Building Generator - 3D Viewport Overview" width="1000" />
</div>

<br/>

<div align="center">
  <table border="0">
    <tr>
      <td width="50%" align="center">
        <strong>Post-Apocalyptic Ruin &amp; Decay Simulation</strong><br/>
        <img src="docs/screenshots/decay.png" alt="Post-Apocalyptic Decay & Rooftop Breach" width="480" />
      </td>
      <td width="50%" align="center">
        <strong>Cyberpunk Night Neon &amp; 3D Parallax Interiors</strong><br/>
        <img src="docs/screenshots/night-city.png" alt="Cyberpunk Night Neon City" width="480" />
      </td>
    </tr>
    <tr>
      <td colspan="2" align="center">
        <strong>Futuristic Diagrid Tower — Topology &amp; Wireframe Inspection Mode</strong><br/>
        <img src="docs/screenshots/wireframe.png" alt="Wireframe Topology Inspection Mode" width="760" />
      </td>
    </tr>
  </table>
</div>

---

## 🌟 Overview

**Axis Building Generator** is part of the **Axis Tools** open-source game development ecosystem. Engineered with a native **C# (.NET 9.0) SIMD geometry core**, a dark **WPF studio inspector**, and a hardware-accelerated **DirectX / WebGL2 Three.js PBR viewport**, it replaces complex node graphs and multi-gigabyte enterprise procedural suites with an instant desktop studio that generates complete, watertight 3D buildings in **1–15 milliseconds**.

Whether populating an open-world city block with sub-10K triangle `Game-Ready` LOD assets, crafting high-poly Parisian Haussmann or Cyberpunk Neo-Tokyo hero landmarks, or staging overgrown post-apocalyptic ruins, Axis Building Generator provides immediate interactive control and 1-click engine export.

---

## ✨ Features

### 🏛️ 12 Footprints, Custom 2D Sketching & Stepped Massing
- **11 Parametric Footprint Presets**: Rectangle, L-Shape, U-Shape, T-Shape, Perimeter Courtyard, Cross (`+`), H-Shape, Flatiron Trapezoid, Hexagon, Octagon, and Chamfered Corner.
- **Interactive 2D Polygon Sketch Editor**: Draw arbitrary convex or concave building footprints directly on a 1-meter snap grid.
- **Watertight Stepped Setbacks**: Automatic solid triangulated terrace slabs and perimeter guardrails when upper floors step inward — zero floating geometry or light leaks.
- **Shape-Conditioned Randomizer**: Preserves your chosen footprint while harmonizing floor counts, dimensions, cutouts, entrances, setbacks, and roof types to that shape.

### 🎨 12 Architectural Styles & Modular Facade Systems
- **12 Distinct Styles**: Modern Commercial, European Historic, Kowloon Dense Urban, Industrial Brick, Japanese Minka, Nordic Timber, Art Deco / Manhattan 1930s, Cyberpunk Neo-Tokyo, Parisian Haussmann, Brutalist Concrete, Futuristic Diagrid, and Victorian Townhouse.
- **Style-Authentic Structural Overlays**: Diagonal exoskeleton trusses (`FuturisticDiagrid`), glowing neon holo-banners & exposed conduits (`CyberpunkNeoTokyo`), rusticated convex corner quoins (`Victorian` / `Haussmann`), and projecting timber eaves (`JapaneseMinka`).
- **7 Window & 5 Balcony Styles**: Georgian Sash, Modern Ribbon, Romanesque Arched, Industrial Crittall Loft, French Juliet, Deep Reveal Brutalist, and Louvered Shutters; paired with Cantilever Glass, Wrought-Iron, Carved Stone, Industrial Grate, and Nordic Timber balconies.
- **5 Ground Entrances, Arcades & Fire Escapes**: Classical Portico, Revolving Glass, Commercial Storefront, Industrial Roll-Up Dock, and Recessed Porch, plus optional **Ground-Floor Colonnade Arcades**, secondary rear service doors, and **3 Safety Fire Escape Systems** with automatic balcony/prop path clearance.
- **7 Rooftop Architectures & Streetscapes**: Flat Parapet (with HVAC chillers, access kiosks, and telecom masts), Pitched Gable, Pitched Hip, Parisian Mansard Zinc, Art Deco Stepped Spire, Rooftop Garden Pergola, and Skylight Atrium + Helipad — grounded on a configurable **Street Sidewalk** with curbs, streetlamps, bollards, and street signs.

### 🏚️ Environmental Conditions, Weather & PBR Pipeline
- **3 Building Condition States**:
  - **Normal / Restored**: Crisp architectural trim, clean masonry, and warm nocturnal window illumination.
  - **Abandoned / Dilapidated**: Angled wooden barrier planks across windows/doors, climbing ivy trunks, hanging tendrils, and weathered runoff grime.
  - **Post-Apocalyptic / Ruin**: Sunken rooftop collapse craters, twisted rusted steel I-beams and exposed rebar, fallen ground/terrace concrete rubble, perimeter fortifications, and upward biological moss/lichen reclamation shaders.
- **Multi-Resolution CC0 & Custom PBR Textures**: Switch between `512px`, `1K`, `2K`, and `Ultra 4K` PBR maps, adjust UV tiling scale and facade color tints, or **upload custom PBR textures** with automatic `_nor` / `_rough` companion map detection.
- **Real-Time Weather & 3D Parallax Interiors**: Live GPU shader controls for Snow Accumulation, Rain Surface Wetness, Edge Wear & Grunge, 4 Time-of-Day sun presets (`Daylight`, `Golden Hour`, `Overcast`, `Night Neon City`), Sun Azimuth/Elevation sliders, and 3D interior room parallax on lit windows.

### 📦 Game Engine Exporters & Studio Workflow
- **4 Mesh LOD Tiers**: `Game-Ready` (<10K tris), `Low Poly`, `Medium Poly`, and `High Poly` (stamping detailed modular rooftop & facade props).
- **Binary glTF 2.0 (`.glb`) & Self-Contained `.gltf`**: Single-file PBR exports with embedded diffuse textures, metallic/roughness factors, emissive night windows, and alpha-blended glass for **Godot 4**, **Unreal Engine 5**, and **Unity**.
- **Wavefront `.obj` + Texture-Linked `.mtl`**: Exports clean indexed geometry with companion texture folder output and `map_Kd` material bindings.
- **5x Batch City Variation Pack**: Export 5 randomized building variations + `.axis.json` preset manifests in a single click.
- **Undo / Redo & Preset Profiles**: Full `Ctrl+Z` / `Ctrl+Y` parameter history, `.axis.json` preset Save/Load, `Iso`/`Front`/`Side`/`Top` camera snaps, Turntable Auto-Spin, `1.75m` Human Scale reference, Full Viewport (`Tab`), and PNG Snapshot capture.

---

## 🚀 Downloads & Installation (v1.0.0)

| Package | Description | Download | Size | SHA-256 Checksum |
|---|---|---|---|---|
| **Standalone Portable (1K Edition)** | Fast download. Includes 512px & 1K PBR textures and all 3D modular props. | [**Axis-Building-Generator_1.0.0_Lite_Portable.zip**](https://github.com/MooPuu/Axis-Building-Generator/releases/download/v1.0.0/Axis-Building-Generator_1.0.0_Lite_Portable.zip) | ~45.5 MB | `38E19B2F408AA44E8AAFF311B255C3C75686B3B95884F004E2C6A1D9314197D4` |
| **Ultra 4K Studio Portable** | Complete ArchViz package bundling 512px, 1K, 2K, and Ultra 4K PBR texture sets. | [**Axis-Building-Generator_1.0.0_Ultra_4K_Portable.zip**](https://github.com/MooPuu/Axis-Building-Generator/releases/download/v1.0.0/Axis-Building-Generator_1.0.0_Ultra_4K_Portable.zip) | ~222.2 MB | `0719A097A72352032BF2B0CE7FE1AB1E24B93F5B15CF7E28E4F9133922872F72` |

> **System Requirements:** Windows 10/11 (64-bit) with [.NET 9.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0) and Microsoft Edge WebView2 runtime (pre-installed on modern Windows 10 & 11).

---

## 🛠️ Architecture & Tech Stack

```
Axis Building Generator
├── Native Host & Geometry Core (C# / .NET 9.0 WPF)
│   ├── MainWindow.xaml / .cs       — Dark Studio Inspector, Undo/Redo, Presets & IPC Bridge
│   ├── CustomFootprintWindow.cs    — Interactive 1m-Snap 2D Polygon Footprint Sketcher
│   └── Core/
│       ├── ProceduralEngine.cs     — Multi-Story Facades, Entrances, Decay, Escapes & Streetscape
│       ├── RooftopEngine.cs        — 7 Roof Architectures, Ruin Breaches & Collision-Free Greebles
│       ├── Footprint.cs            — 12 Parametric Shapes, Mitered Offsets & Ear-Clip Triangulation
│       ├── Styles.cs               — 12 Architectural Palettes & Authentic Component Defaults
│       ├── MeshData.cs             — Submesh Builder, Oriented Primitives & Modular Prop Instancer
│       ├── ObjModelCache.cs        — Cached Modular 3D Prop Loader (Assets/modules/*.obj)
│       ├── Exporters.cs            — Zero-Alloc Viewport JSON, Binary GLB/glTF 2.0 & Textured OBJ/MTL
│       └── VerificationTest.cs     — Automated 35-Check Geometry, Setback, LOD & Exporter Suite
└── 3D PBR Viewport (DirectX / WebView2 + Three.js WebGL2)
    ├── index.html & styles.css     — Glassmorphic HUD (Shaded/Wire/Clay/Normals, Cam Snaps, Scale Ref)
    ├── viewport.js                 — ACES Filmic PBR Pipeline, Custom GLSL Weather & Parallax Shaders
    └── textures/                   — Multi-Resolution CC0 PBR Material Library (512 / 1K / 2K / 4K)
```

---

## 💻 Building from Source

### Prerequisites
1. **.NET 9.0 SDK**: [dotnet.microsoft.com/download/dotnet/9.0](https://dotnet.microsoft.com/download/dotnet/9.0)
2. **Windows 10 / 11 (x64)** with Microsoft Edge WebView2 Runtime

### Development
```powershell
# 1. Clone repository
git clone https://github.com/MooPuu/Axis-Building-Generator.git
cd Axis-Building-Generator

# 2. Run automated 35-stage geometry & exporter verification suite
dotnet run --project src/AxisBuildingGenerator/AxisBuildingGenerator.csproj -- --test

# 3. Launch interactive desktop studio
dotnet run --project src/AxisBuildingGenerator/AxisBuildingGenerator.csproj
```

### Production Build
```powershell
# Compile Release package to dist/AxisBuildingGenerator and launch
powershell -ExecutionPolicy Bypass -File .\Run-AxisBuildingGenerator.ps1
```

---

## 📄 License

This project is open-source and released under the **MIT License**. See [LICENSE](LICENSE) for details.

---

## 👤 Author & Credits

- **Creator & Lead Developer**: Mahdi Kareem ([MooPuu](https://github.com/MooPuu))
- **Organization**: [Axis Tools](https://github.com/MooPuu) &mdash; *The Open-Source Game Development Stack*
- Copyright &copy; 2026 Mahdi Kareem. All rights reserved.
