# Axis Building Generator

A standalone, hardware-accelerated Windows desktop procedural architecture studio built with **WPF (.NET 9.0)** and an embedded **DirectX / WebView2 Three.js PBR 3D viewport**.

---

## Features

### Procedural Massing & Footprints
* **12 Footprint Shapes**: Rectangle, L-Shape, U-Shape, T-Shape, Courtyard, Cross (+), H-Shape, Trapezoid (Flatiron), Hexagon, Octagon, Chamfered Corner, and an interactive **Custom 2D Polygon Sketch Editor** (1m snap grid).
* **Stepped Setbacks**: Watertight terrace slabs and perimeter guardrails when upper floors step inward.
* **LOD Tiers**: `GameReady`, `LowPoly`, `MediumPoly`, and `HighPoly` (with detailed modular rooftop & facade props).

### Architectural Styles, Facades & Rooftops
* **12 Architectural Styles** with style-authentic default windows, balconies, and entrances (`ModernCommercial`, `EuropeanHistoric`, `KowloonUrban`, `IndustrialBrick`, `JapaneseMinka`, `NordicTimber`, `ArtDeco1930s`, `CyberpunkNeoTokyo`, `ParisianHaussmann`, `BrutalistConcrete`, `FuturisticDiagrid`, `VictorianTownhouse`), plus structural overlays like Diagrid trusses, rusticated corner quoins, timber eaves, and Cyberpunk conduits/neon banners.
* **7 Window Styles**, **5 Balcony Styles**, **5 Ground Entrance Styles** (+ optional Ground Floor Arcade Colonnade & Rear Service Doors), and **3 Safety Fire Escape / Ladder Systems** with automatic balcony/prop path clearance.
* **7 Rooftop Types**: Flat Parapet (with HVAC/kiosks/antennas), Pitched Gable (with configurable overhang), Pitched Hip, Parisian Mansard Zinc, Art Deco Stepped Spire, Rooftop Garden Terrace, and Skylight Atrium + Helipad.
* **Streetscape Generator**: Perimeter sidewalk paving slab, curb bevels, streetlamps, security bollards, and street signs.

### Condition States, PBR Textures & Viewport
* **Building Condition Modes**: Normal / Restored, Abandoned / Dilapidated (boarded windows, climbing ivy), and Post-Apocalyptic / Ruin (collapsed rooftop breach, twisted steel beams, concrete rubble piles, biological moss shader).
* **PBR Material Pipeline**: Multi-resolution CC0 PBR textures (`512`, `1K`, `2K`, `4K`), UV tiling scale, facade color tint presets, and **Custom PBR Texture Upload** with automatic companion normal/roughness detection.
* **Interactive 3D Viewport**: Daylight / Golden Hour / Overcast / Night lighting presets, Sun Azimuth & Elevation controls, Snow / Rain / Wear shaders, 3D Parallax lit room interiors, Camera presets (`Iso`, `Front`, `Side`, `Top`), Turntable Auto-Spin, `1.75m` Human Scale reference, Full Viewport toggle (`Tab`/`F11`), and PNG Snapshot capture.

### Exporters & Productivity
* **Real Binary glTF 2.0 (`.glb`) & Self-Contained `.gltf` Exporter** with embedded buffers and textures.
* **Wavefront `.obj` + `.mtl` Exporter** with linked diffuse texture map export.
* **Batch Variation Exporter** (generates 5 seed variations as `.glb` + `.axis.json`).
* **Preset Save / Load (`.axis.json`)** and **Undo / Redo (`Ctrl+Z` / `Ctrl+Y`)**.

---

## Requirements & Running

* Windows 10/11 (x64)
* [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
* Microsoft Edge WebView2 Runtime (pre-installed on Windows 10/11)

```powershell
# Build and run directly
dotnet run --project src/AxisBuildingGenerator/AxisBuildingGenerator.csproj

# Run automated procedural geometry & exporter tests
dotnet run --project src/AxisBuildingGenerator/AxisBuildingGenerator.csproj -- --test

# Publish Release build and launch
powershell -ExecutionPolicy Bypass -File .\Run-AxisBuildingGenerator.ps1
```
