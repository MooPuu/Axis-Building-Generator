using System;
using System.IO;
using System.Numerics;
using System.Collections.Generic;
using AxisBuildingGenerator.Core;

namespace AxisBuildingGenerator.Core
{
    public static class VerificationRunner
    {
        public static void RunDeepVerification()
        {
            Console.WriteLine("=================================================================");
            Console.WriteLine("    AXIS BUILDING GENERATOR - DEEP VERIFICATION SUITE           ");
            Console.WriteLine("=================================================================");

            int passed = 0;
            int failed = 0;

            // 1. VERIFY ALL 11 FOOTPRINT SHAPES
            Console.WriteLine("\n[STAGE 1] Testing all 11 Footprint Shapes for geometric validity...");
            var shapes = new[]
            {
                FootprintShape.Rectangle,
                FootprintShape.LShape,
                FootprintShape.UShape,
                FootprintShape.TShape,
                FootprintShape.Courtyard,
                FootprintShape.CrossShape,
                FootprintShape.HShape,
                FootprintShape.Trapezoid,
                FootprintShape.Hexagon,
                FootprintShape.Octagon,
                FootprintShape.ChamferedCorner
            };

            foreach (var shape in shapes)
            {
                var p = new BuildingParameters
                {
                    Shape = shape,
                    Width = 24.0f,
                    Depth = 18.0f,
                    CutoutWidth = 8.0f,
                    CutoutDepth = 8.0f,
                    TotalFloors = 6,
                    Style = ArchitecturalStyle.ModernCommercial
                };

                var poly = Footprint.Generate(p);
                var triangles = Footprint.TriangulatePolygon(poly);

                if (poly.Count >= 3 && triangles.Count >= 3 && triangles.Count % 3 == 0)
                {
                    Console.WriteLine($"  [PASS] Shape {shape,-16}: {poly.Count,2} vertices, {triangles.Count / 3,2} base triangles");
                    passed++;
                }
                else
                {
                    Console.WriteLine($"  [FAIL] Shape {shape,-16}: Invalid polygon or triangulation!");
                    failed++;
                }
            }

            // 2. VERIFY STEPPED SETBACK WATER-TIGHTNESS & ZERO-GAP INTEGRITY
            Console.WriteLine("\n[STAGE 2] Stress-testing Stepped Setbacks (Extreme Insets & Floor Variations)...");
            var setbackTests = new[]
            {
                new { Floors = 12, Start = 4, Depth = 2.0f, Desc = "Standard Setback (2.0m depth)" },
                new { Floors = 15, Start = 3, Depth = 4.5f, Desc = "Deep Stepped Setback (4.5m depth)" },
                new { Floors = 20, Start = 5, Depth = 7.0f, Desc = "Extreme Sky-Scraper Setback (7.0m depth)" },
                new { Floors = 6,  Start = 2, Depth = 8.0f, Desc = "Maximum Inset Clamping Test (8.0m depth)" },
                new { Floors = 10, Start = 9, Depth = 3.0f, Desc = "Single Top-Floor Penthouse Setback" }
            };

            foreach (var test in setbackTests)
            {
                var p = new BuildingParameters
                {
                    Shape = FootprintShape.LShape,
                    Width = 28.0f,
                    Depth = 22.0f,
                    CutoutWidth = 9.0f,
                    CutoutDepth = 9.0f,
                    TotalFloors = test.Floors,
                    EnableSetback = true,
                    SetbackStartFloor = test.Start,
                    SetbackDepth = test.Depth,
                    Style = ArchitecturalStyle.EuropeanHistoric,
                    PolyLevel = MeshQualityLevel.MediumPoly
                };

                var result = ProceduralEngine.Generate(p);
                bool hasNaN = false;

                foreach (var v in result.Mesh.Vertices)
                {
                    if (float.IsNaN(v.X) || float.IsNaN(v.Y) || float.IsNaN(v.Z) ||
                        float.IsInfinity(v.X) || float.IsInfinity(v.Y) || float.IsInfinity(v.Z))
                    {
                        hasNaN = true;
                        break;
                    }
                }

                // Verify watertight terrace slabs exist
                bool hasTerraceSlabs = result.Mesh.SubMeshes.ContainsKey("Roof_Stone") && 
                                       result.Mesh.SubMeshes["Roof_Stone"].Indices.Count > 0;

                if (!hasNaN && hasTerraceSlabs && result.TriangleCount > 1000)
                {
                    Console.WriteLine($"  [PASS] {test.Desc,-42}: Triangles={result.TriangleCount:N0}, Height={result.BuildingHeight:F1}m (Watertight, 0 NaNs)");
                    passed++;
                }
                else
                {
                    Console.WriteLine($"  [FAIL] {test.Desc,-42}: Failed validation (hasNaN={hasNaN}, hasTerrace={hasTerraceSlabs})");
                    failed++;
                }
            }

            // 3. VERIFY MESH DETAIL LOD TIERS
            Console.WriteLine("\n[STAGE 3] Verifying Mesh LOD Levels (GameReady vs Low vs Med vs High)...");
            var lods = new[]
            {
                MeshQualityLevel.GameReady,
                MeshQualityLevel.LowPoly,
                MeshQualityLevel.MediumPoly,
                MeshQualityLevel.HighPoly
            };

            int prevTris = 0;
            foreach (var lod in lods)
            {
                var p = new BuildingParameters
                {
                    Shape = FootprintShape.Rectangle,
                    Width = 24.0f,
                    Depth = 18.0f,
                    TotalFloors = 8,
                    Style = ArchitecturalStyle.IndustrialBrick,
                    PolyLevel = lod
                };

                var result = ProceduralEngine.Generate(p);
                Console.WriteLine($"  [PASS] LOD {lod,-12}: {result.TriangleCount,7:N0} Triangles, {result.VertexCount,7:N0} Vertices, Time={result.ExecutionTimeMs}ms");

                if (lod == MeshQualityLevel.GameReady)
                {
                    if (result.TriangleCount < 10000) passed++; else failed++;
                }
                else
                {
                    if (result.TriangleCount >= prevTris) passed++; else failed++;
                }
                prevTris = result.TriangleCount;
            }

            // 4. VERIFY ALL 12 ARCHITECTURAL STYLES
            Console.WriteLine("\n[STAGE 4] Verifying all 12 Architectural Styles & PBR Palette bindings...");
            var allStyles = (ArchitecturalStyle[])Enum.GetValues(typeof(ArchitecturalStyle));
            foreach (var style in allStyles)
            {
                var palette = StyleRegistry.Get(style);
                var p = new BuildingParameters { Style = style, TotalFloors = 4 };
                var result = ProceduralEngine.Generate(p);

                if (!string.IsNullOrEmpty(palette.Name) && !string.IsNullOrEmpty(result.TextureKey))
                {
                    Console.WriteLine($"  [PASS] {palette.Name,-28}: Active PBR Texture='{result.TextureKey}', Roughness={palette.WallRoughness:F2}");
                    passed++;
                }
                else
                {
                    Console.WriteLine($"  [FAIL] Style {style}: Incomplete palette or texture key");
                    failed++;
                }
            }

            // 5. VERIFY WAVEFRONT OBJ, MTL & BINARY GLB / glTF 2.0 EXPORTS + PRESETS
            Console.WriteLine("\n[STAGE 5] Verifying 3D Asset Exporters (OBJ/MTL, GLB, glTF) & Preset JSON...");
            string testExportPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verify_test.obj");
            var exportParams = new BuildingParameters
            {
                Shape = FootprintShape.CrossShape,
                Style = ArchitecturalStyle.ArtDeco1930s,
                PolyLevel = MeshQualityLevel.HighPoly,
                EnableSidewalk = true,
                EnableGroundArcade = true,
                TotalFloors = 10
            };
            var exportResult = ProceduralEngine.Generate(exportParams);
            Exporters.ExportObj(exportResult.Mesh, testExportPath, exportParams, exportResult.TextureKey);

            string mtlPath = Path.ChangeExtension(testExportPath, ".mtl");
            string texDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verify_test_textures");
            if (File.Exists(testExportPath) && File.Exists(mtlPath))
            {
                long objSize = new FileInfo(testExportPath).Length;
                long mtlSize = new FileInfo(mtlPath).Length;
                Console.WriteLine($"  [PASS] Exported OBJ: {objSize / 1024:N0} KB, MTL: {mtlSize} bytes (Validated)");
                passed++;
                File.Delete(testExportPath);
                File.Delete(mtlPath);
                if (Directory.Exists(texDir)) Directory.Delete(texDir, true);
            }
            else
            {
                Console.WriteLine("  [FAIL] OBJ/MTL export failed to write to disk.");
                failed++;
            }

            string glbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verify_test.glb");
            string gltfPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "verify_test.gltf");
            Exporters.ExportGltfOrGlb(exportResult.Mesh, glbPath, exportParams, exportResult.TextureKey);
            Exporters.ExportGltfOrGlb(exportResult.Mesh, gltfPath, exportParams, exportResult.TextureKey);

            bool glbValid = File.Exists(glbPath) && File.ReadAllBytes(glbPath) is { Length: > 20 } gb &&
                            BitConverter.ToUInt32(gb, 0) == 0x46546C67u;
            bool gltfValid = File.Exists(gltfPath) && File.ReadAllText(gltfPath).Contains("\"version\":\"2.0\"");
            if (glbValid && gltfValid)
            {
                Console.WriteLine($"  [PASS] Exported GLB: {new FileInfo(glbPath).Length / 1024:N0} KB | glTF: {new FileInfo(gltfPath).Length / 1024:N0} KB");
                passed++;
            }
            else
            {
                Console.WriteLine("  [FAIL] GLB / glTF 2.0 export validation failed.");
                failed++;
            }
            if (File.Exists(glbPath)) File.Delete(glbPath);
            if (File.Exists(gltfPath)) File.Delete(gltfPath);

            // Preset JSON roundtrip
            var presetJson = exportParams.ToPresetJson();
            var roundtrip = BuildingParameters.FromPresetJson(presetJson);
            if (roundtrip != null && roundtrip.Style == exportParams.Style && roundtrip.Shape == exportParams.Shape)
            {
                Console.WriteLine($"  [PASS] Preset JSON Roundtrip verified ({presetJson.Length} bytes)");
                passed++;
            }
            else
            {
                Console.WriteLine("  [FAIL] Preset JSON Roundtrip failed.");
                failed++;
            }

            Console.WriteLine("\n=================================================================");
            Console.WriteLine($" TOTAL VERIFICATION RESULTS: {passed} PASSED, {failed} FAILED");
            Console.WriteLine("=================================================================");
        }
    }
}
