using System;
using System.Collections.Generic;
using System.Numerics;

namespace AxisBuildingGenerator.Core
{
    public class GenerationResult
    {
        public MeshData Mesh { get; set; } = new MeshData();
        public int VertexCount => Mesh.Vertices.Count;
        public int TriangleCount => Mesh.TotalTriangles;
        public float BuildingHeight { get; set; }
        public float FootprintArea { get; set; }
        public int TotalComponents { get; set; }
        public long ExecutionTimeMs { get; set; }
        public string TextureKey { get; set; } = "concrete";
    }

    public static class ProceduralEngine
    {
        public static GenerationResult Generate(BuildingParameters p)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var mesh = new MeshData();
            var style = StyleRegistry.Get(p.Style);
            Random rng = new Random(p.RandomSeed);

            string activeTextureKey = p.TexturePreset switch
            {
                PbrTexturePreset.RedBrick => "brick",
                PbrTexturePreset.ConcreteTiles => "concrete",
                PbrTexturePreset.ArchitecturalPanels => "tiles",
                PbrTexturePreset.LimestonePlaster => "plaster",
                PbrTexturePreset.WoodPlanks => "wood",
                PbrTexturePreset.CeramicRoof => "roof",
                PbrTexturePreset.CustomUploaded => "custom",
                _ => style.PreferredTextureKey
            };

            Vector3 wallTint = ParseHexTint(p.WallTintHex);
            Vector3 glassTint = ParseHexTint(p.GlassTintHex);
            Vector3 trimTint = ParseHexTint(p.TrimTintHex);

            // Register standard PBR materials
            mesh.EnsureMaterial("Wall_PBR", style.WallColor * wallTint, style.WallRoughness, 0.05f);
            mesh.EnsureMaterial("Wall_Trim", style.WallTrimColor * trimTint, style.WallRoughness * 0.85f, 0.1f);
            mesh.EnsureMaterial("Window_Frame", style.WindowFrameColor * trimTint, 0.35f, 0.2f);
            float effectiveEmission = (p.Condition == BuildingCondition.Normal)
                ? p.NightWindowEmission * 0.8f
                : (p.Condition == BuildingCondition.Abandoned ? p.NightWindowEmission * 0.08f : 0.0f);
            Vector3 glassBase = style.GlassColor * glassTint;
            mesh.EnsureMaterial("Window_Glass", glassBase, style.GlassRoughness, 0.1f,
                glassBase * effectiveEmission, isWindow: true);
            mesh.EnsureMaterial("Trim_Metal", style.MetalColor * trimTint, style.MetalRoughness, style.Metalness);
            mesh.EnsureMaterial("Ground_Plinth", style.PlinthColor, 0.85f, 0.05f);
            mesh.EnsureMaterial("Sidewalk_Paving", new Vector3(0.42f, 0.43f, 0.45f), 0.90f, 0.02f);
            mesh.EnsureMaterial("Roof_Stone", style.RoofColor, 0.75f, 0.05f);
            mesh.EnsureMaterial("Rooftop_Structure", style.WallColor * 0.9f, 0.8f, 0.05f);
            mesh.EnsureMaterial("Greeble_HVAC", new Vector3(0.6f, 0.62f, 0.65f), 0.4f, 0.6f);
            mesh.EnsureMaterial("Beacon_Light", new Vector3(1.0f, 0.15f, 0.05f), 0.2f, 0.0f, new Vector3(1.0f, 0.15f, 0.05f));

            // Environmental Decay & Post-Apocalyptic Materials
            mesh.EnsureMaterial("Wood_Plank", new Vector3(0.46f, 0.36f, 0.27f), 0.88f, 0.05f);
            mesh.EnsureMaterial("Foliage_Ivy", new Vector3(0.20f, 0.34f, 0.13f), 0.78f, 0.0f);
            mesh.EnsureMaterial("Concrete_Rubble", new Vector3(0.50f, 0.48f, 0.44f), 0.92f, 0.05f);
            mesh.EnsureMaterial("Rusted_Steel", new Vector3(0.48f, 0.28f, 0.17f), 0.70f, 0.45f);

            var basePolygon = Footprint.Generate(p);
            float currentY = 0.0f;
            int totalComponents = 0;
            List<Vector2> prevFloorPolygon = basePolygon;
            float prevInset = 0.0f;

            var floorPolygons = new List<List<Vector2>>();
            var floorElevations = new List<float>();

            // Generate Each Floor
            for (int f = 0; f < p.TotalFloors; f++)
            {
                bool isGround = (f == 0);
                float floorHeight = isGround ? p.GroundFloorHeight : p.UpperFloorHeight;
                float floorTopY = currentY + floorHeight;

                // Determine setback inset with safe bounds clamping
                float inset = 0.0f;
                if (p.EnableSetback && f >= p.SetbackStartFloor && p.TotalFloors > p.SetbackStartFloor)
                {
                    int step = (f - p.SetbackStartFloor + 1);
                    float totalSteps = Math.Max(1, p.TotalFloors - p.SetbackStartFloor);
                    float rawInset = step * (p.SetbackDepth / totalSteps);
                    float maxSafeInset = Math.Min(p.Width, p.Depth) * 0.42f;
                    inset = Math.Min(rawInset, maxSafeInset);
                }

                var floorPoly = Footprint.InsetPolygon(basePolygon, inset);
                if (floorPoly == null || floorPoly.Count < 3)
                {
                    floorPoly = prevFloorPolygon;
                }

                floorPolygons.Add(floorPoly);
                floorElevations.Add(currentY);

                // FIX STEPPED SETBACK GAPS:
                // When a floor steps back, create a solid terrace slab spanning the ENTIRE previous footprint!
                if (f > 0 && inset > prevInset + 0.001f)
                {
                    mesh.AddSolidPolygonSlab(prevFloorPolygon, currentY - 0.05f, 0.35f, "Roof_Stone", "Wall_Trim", "Wall_PBR");
                    GenerateTerraceRailing(mesh, prevFloorPolygon, currentY + 0.3f, p.PolyLevel);
                    totalComponents++;
                }

                // Solid floor slab for current floor
                mesh.AddSolidPolygonSlab(floorPoly, currentY, 0.25f, "Roof_Stone", "Wall_Trim", "Wall_PBR");
                totalComponents++;

                prevFloorPolygon = floorPoly;
                prevInset = inset;

                // Build Facades along all edges with corner margins to eliminate overlapping/clipping
                var edges = Footprint.AnalyzeEdges(floorPoly, p.BayWidth);
                var corners = Footprint.AnalyzeCorners(floorPoly);

                // Solid seamless corner column at each vertex to guarantee zero corner gaps across all shapes
                foreach (var corner in floorPoly)
                {
                    mesh.AddBox(new Vector3(corner.X, currentY + floorHeight * 0.5f, corner.Y), new Vector3(0.38f, floorHeight, 0.38f), "Wall_PBR");
                }

                // Style-authentic rusticated corner quoins on convex corners (Victorian / Parisian Haussmann)
                if (p.PolyLevel != MeshQualityLevel.GameReady &&
                    (p.Style == ArchitecturalStyle.VictorianTownhouse || p.Style == ArchitecturalStyle.ParisianHaussmann || p.Style == ArchitecturalStyle.EuropeanHistoric))
                {
                    foreach (var c in corners)
                    {
                        if (!c.IsConvex) continue;
                        int qCount = Math.Max(2, (int)(floorHeight / 0.55f));
                        for (int q = 0; q < qCount; q++)
                        {
                            float qW = (q % 2 == 0) ? 0.50f : 0.42f;
                            float qY = currentY + (q + 0.5f) * (floorHeight / qCount);
                            mesh.AddBox(new Vector3(c.Position.X, qY, c.Position.Y), new Vector3(qW, 0.28f, qW), "Wall_Trim");
                        }
                    }
                }

                int ladderEdgeIdx = (p.SafetyLadder != SafetyLadderType.None) ? GetLadderEdgeIndex(floorPoly.Count, p.SafetyLadderPosition) : -1;

                for (int edgeIdx = 0; edgeIdx < edges.Count; edgeIdx++)
                {
                    var edge = edges[edgeIdx];
                    Vector3 edgeDir = new Vector3(edge.Direction.X, 0, edge.Direction.Y);
                    Vector3 edgeNorm = new Vector3(edge.Normal.X, 0, edge.Normal.Y);
                    Vector3 up = Vector3.UnitY;

                    float edgeLen = edge.Length;
                    float cornerClearance = 0.95f; // Generous architectural corner reveal

                    if (edgeLen <= cornerClearance * 2.0f + 1.2f)
                    {
                        // Narrow segment: solid infill wall with centered simple opening
                        Vector3 w0 = new Vector3(edge.Start.X, currentY, edge.Start.Y);
                        Vector3 w1 = new Vector3(edge.End.X, currentY, edge.End.Y);
                        mesh.AddOrientedBox((w0 + w1) * 0.5f + new Vector3(0, floorHeight * 0.5f, 0), edgeDir, up, edgeNorm, new Vector3(edgeLen, floorHeight, 0.3f), "Wall_PBR");
                        totalComponents++;
                        continue;
                    }

                    Vector2 facadeStart = edge.Start + edge.Direction * cornerClearance;
                    Vector2 facadeEnd = edge.End - edge.Direction * cornerClearance;
                    float activeLen = (facadeEnd - facadeStart).Length();

                    // Corner masonry piers flanking the active facade
                    Vector3 pierStartPos = new Vector3((edge.Start.X + facadeStart.X) * 0.5f, currentY + floorHeight * 0.5f, (edge.Start.Y + facadeStart.Y) * 0.5f);
                    Vector3 pierEndPos = new Vector3((facadeEnd.X + edge.End.X) * 0.5f, currentY + floorHeight * 0.5f, (facadeEnd.Y + edge.End.Y) * 0.5f);
                    mesh.AddOrientedBox(pierStartPos, edgeDir, up, edgeNorm, new Vector3(cornerClearance, floorHeight, 0.30f), "Wall_PBR");
                    mesh.AddOrientedBox(pierEndPos, edgeDir, up, edgeNorm, new Vector3(cornerClearance, floorHeight, 0.30f), "Wall_PBR");

                    // Architectural Corner Pilasters (flush with wall, zero overlapping diamond boxes)
                    if (p.PolyLevel != MeshQualityLevel.GameReady)
                    {
                        mesh.AddOrientedBox(pierStartPos + edgeNorm * 0.03f, edgeDir, up, edgeNorm, new Vector3(cornerClearance * 0.85f, floorHeight, 0.06f), "Wall_Trim");
                        mesh.AddOrientedBox(pierEndPos + edgeNorm * 0.03f, edgeDir, up, edgeNorm, new Vector3(cornerClearance * 0.85f, floorHeight, 0.06f), "Wall_Trim");
                    }

                    int bayCount = Math.Max(1, (int)Math.Round(activeLen / p.BayWidth));

                    // Ground Floor Arcade Colonnade along primary street facade
                    if (isGround && p.EnableGroundArcade && edgeIdx == 0 && p.PolyLevel != MeshQualityLevel.GameReady)
                    {
                        float arcadeD = 1.6f;
                        for (int cIdx = 0; cIdx <= bayCount; cIdx++)
                        {
                            float tCol = (float)cIdx / bayCount;
                            Vector2 col2d = facadeStart + (facadeEnd - facadeStart) * tCol + edge.Normal * arcadeD;
                            Vector3 colBase = new Vector3(col2d.X, currentY, col2d.Y);
                            mesh.AddCylinder(colBase, 0.22f, floorHeight - 0.35f, 10, "Wall_Trim");
                            mesh.AddBox(colBase + new Vector3(0, floorHeight - 0.25f, 0), new Vector3(0.58f, 0.22f, 0.58f), "Wall_Trim");
                            mesh.AddBox(colBase + new Vector3(0, 0.14f, 0), new Vector3(0.56f, 0.28f, 0.56f), "Ground_Plinth");
                        }
                        Vector3 beamCenter = new Vector3((facadeStart.X + facadeEnd.X) * 0.5f, currentY + floorHeight - 0.2f, (facadeStart.Y + facadeEnd.Y) * 0.5f) + edgeNorm * (arcadeD * 0.5f);
                        mesh.AddOrientedBox(beamCenter, edgeDir, up, edgeNorm, new Vector3(activeLen + 0.6f, 0.42f, arcadeD + 0.4f), "Wall_Trim");
                    }

                    for (int b = 0; b < bayCount; b++)
                    {
                        float t0 = (float)b / bayCount;
                        float t1 = (float)(b + 1) / bayCount;
                        Vector2 p0_2d = facadeStart + (facadeEnd - facadeStart) * t0;
                        Vector2 p1_2d = facadeStart + (facadeEnd - facadeStart) * t1;

                        Vector3 b0 = new Vector3(p0_2d.X, currentY, p0_2d.Y);
                        Vector3 b1 = new Vector3(p1_2d.X, currentY, p1_2d.Y);

                        if (isGround)
                        {
                            bool isMainEntrance = (edgeIdx == 0 && b == bayCount / 2);
                            bool isSecondaryDoor = p.EnableSecondaryEntrances &&
                                ((edgeIdx == ladderEdgeIdx && b == bayCount / 2) ||
                                 (edgeIdx == edges.Count / 2 && edgeIdx != 0 && b == bayCount / 2));
                            bool isEntrance = isMainEntrance || isSecondaryDoor;
                            EntranceStyle bayEntStyle = isSecondaryDoor ? EntranceStyle.IndustrialRollUpDock : p.EntranceType;
                            GenerateGroundBayOriented(mesh, b0, b1, currentY, floorHeight, edgeDir, edgeNorm, up, isEntrance, bayEntStyle, style, p.PolyLevel, rng, p);
                        }
                        else
                        {
                            int baySeed = p.RandomSeed + f * 101 + edgeIdx * 37 + b * 13;
                            Random bayRng = new Random(baySeed);

                            // Safety Ladder clearance: do NOT place balconies or props along the ladder escape path!
                            bool isLadderBay = (edgeIdx == ladderEdgeIdx && b == bayCount / 2);
                            bool isInteriorBay = (bayCount >= 3) ? (b > 0 && b < bayCount - 1) : false;
                            bool hasBalcony = p.EnableBalconies && isInteriorBay && !isLadderBay && (bayRng.NextDouble() < p.BalconyFrequency) && (f < p.TotalFloors - 1);

                            GenerateUpperBayOriented(mesh, b0, b1, currentY, floorHeight, edgeDir, edgeNorm, up, hasBalcony, p.WindowType, p.BalconyType, style, bayRng, p.PolyLevel, p);

                            // Style-Specific Structural Overlays (Diagrid Exoskeleton & Cyberpunk Conduits)
                            if (p.PolyLevel != MeshQualityLevel.GameReady && p.Style == ArchitecturalStyle.FuturisticDiagrid)
                            {
                                GenerateDiagridOverlay(mesh, b0, b1, floorHeight, edgeDir, edgeNorm, up);
                            }
                            else if (p.PolyLevel != MeshQualityLevel.GameReady && p.Style == ArchitecturalStyle.CyberpunkNeoTokyo && !isLadderBay)
                            {
                                GenerateCyberpunkBayOverlay(mesh, b0, b1, floorHeight, edgeDir, edgeNorm, up, f, bayRng, p.PolyLevel);
                            }

                            // Facade Props (AC units, satellite dishes, blade signs, billboards) - Never block safety ladder!
                            if (p.EnableFacadeProps && !isLadderBay && p.PolyLevel != MeshQualityLevel.GameReady)
                            {
                                GenerateBayProps(mesh, b0, b1, currentY, floorHeight, edgeDir, edgeNorm, up, f, b, p, bayRng);
                            }
                        }
                        totalComponents++;
                    }
                }

                // Inter-Story Beltcourse Cornice (and Japanese Minka Timber Eaves)
                if (p.PolyLevel != MeshQualityLevel.GameReady)
                {
                    float corniceH = (p.Style == ArchitecturalStyle.JapaneseMinka) ? 0.16f : 0.22f;
                    float corniceOut = (p.Style == ArchitecturalStyle.JapaneseMinka) ? 0.42f : 0.15f;
                    mesh.AddExtrudedBeltcourse(floorPoly, floorTopY - 0.16f, corniceH, corniceOut, "Wall_Trim");
                    totalComponents++;
                }

                currentY = floorTopY;
            }

            // ROOFTOP ASSEMBLY (7 Distinct Rooftop Types)
            RooftopEngine.GenerateRoof(mesh, prevFloorPolygon, currentY, p, style);
            totalComponents++;

            // VERTICAL DOWNSPOUTS ALONG EVERY CORNER
            if (p.EnableDownspouts && p.PolyLevel != MeshQualityLevel.GameReady && basePolygon.Count >= 3)
            {
                foreach (var corner in basePolygon)
                {
                    Vector3 sp0 = new Vector3(corner.X, 0.2f, corner.Y);
                    Vector3 sp1 = new Vector3(corner.X, currentY - 0.2f, corner.Y);
                    mesh.AddCylinderOriented(sp0, sp1, 0.07f, 8, "Trim_Metal");
                    // Wall brackets every 3.5m
                    for (float yB = 1.5f; yB < currentY - 0.5f; yB += 3.5f)
                    {
                        mesh.AddBox(new Vector3(corner.X, yB, corner.Y), new Vector3(0.2f, 0.08f, 0.2f), "Trim_Metal");
                    }
                }
            }

            // SAFETY LADDERS / FIRE ESCAPES
            if (p.SafetyLadder != SafetyLadderType.None && floorPolygons.Count > 1)
            {
                GenerateSafetyEscape(mesh, floorPolygons, floorElevations, p, style);
                totalComponents++;
            }

            // CLIMBING IVY & POST-APOCALYPTIC RUBBLE
            if (p.Condition != BuildingCondition.Normal)
            {
                GenerateFacadeDecayAndIvy(mesh, floorPolygons, floorElevations, p, rng);
                totalComponents++;
            }

            // STREET-LEVEL SIDEWALK, CURB & URBAN FURNITURE
            if (p.EnableSidewalk && basePolygon.Count >= 3)
            {
                GenerateStreetscape(mesh, basePolygon, p, rng);
                totalComponents++;
            }

            // Apply global UV Tiling Scale to mesh coordinates
            if (Math.Abs(p.TextureTilingScale - 1.0f) > 0.005f)
            {
                float s = Math.Max(0.1f, p.TextureTilingScale);
                for (int i = 0; i < mesh.UVs.Count; i++)
                {
                    mesh.UVs[i] *= s;
                }
            }

            sw.Stop();

            // Accurate Building Height from generated vertices
            float maxVertexY = currentY;
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                if (mesh.Vertices[i].Y > maxVertexY) maxVertexY = mesh.Vertices[i].Y;
            }

            // Footprint Area
            float area = 0.0f;
            for (int i = 0; i < basePolygon.Count; i++)
            {
                Vector2 a = basePolygon[i];
                Vector2 b = basePolygon[(i + 1) % basePolygon.Count];
                area += (a.X * b.Y - b.X * a.Y);
            }
            area = Math.Abs(area * 0.5f);

            return new GenerationResult
            {
                Mesh = mesh,
                BuildingHeight = maxVertexY,
                FootprintArea = area,
                TotalComponents = totalComponents,
                ExecutionTimeMs = sw.ElapsedMilliseconds,
                TextureKey = activeTextureKey
            };
        }

        // =========================================================================
        // GROUND FLOOR BAYS & DEDICATED ENTRANCE STYLES (5 Styles)
        // =========================================================================
        private static void GenerateGroundBayOriented(MeshData mesh, Vector3 b0, Vector3 b1, float y, float h, 
                                                      Vector3 right, Vector3 forward, Vector3 up, 
                                                      bool isEntrance, EntranceStyle entranceType, StylePalette style, 
                                                      MeshQualityLevel poly, Random rng, BuildingParameters p)
        {
            float bayW = (b1 - b0).Length();
            Vector3 center = (b0 + b1) * 0.5f;

            if (poly == MeshQualityLevel.GameReady)
            {
                mesh.AddOrientedBox(center + new Vector3(0, h * 0.5f, 0), right, up, forward, new Vector3(bayW, h, 0.25f), "Wall_PBR");
                mesh.AddOrientedBox(center + new Vector3(0, h * 0.45f, 0) + forward * 0.02f, right, up, forward, new Vector3(bayW * 0.85f, h * 0.7f, 0.02f), isEntrance ? "Window_Frame" : "Window_Glass");
                return;
            }

            if (isEntrance)
            {
                var entStyle = entranceType != EntranceStyle.StyleAuto ? entranceType : style.DefaultEntranceStyle;
                switch (entStyle)
                {
                    case EntranceStyle.ClassicalPortico:
                        GeneratePorticoEntrance(mesh, center, bayW, h, right, forward, up, style);
                        break;
                    case EntranceStyle.ModernRevolvingGlass:
                        GenerateRevolvingEntrance(mesh, center, bayW, h, right, forward, up, style);
                        break;
                    case EntranceStyle.CommercialStorefront:
                        GenerateStorefrontEntrance(mesh, center, bayW, h, right, forward, up, style);
                        break;
                    case EntranceStyle.IndustrialRollUpDock:
                        GenerateRollUpDockEntrance(mesh, center, bayW, h, right, forward, up, style);
                        break;
                    case EntranceStyle.RecessedPorchSteps:
                    default:
                        GenerateRecessedPorchEntrance(mesh, center, bayW, h, right, forward, up, style);
                        break;
                }

                // Barricade entrance if Abandoned or Post-Apocalyptic
                if (p.Condition == BuildingCondition.Abandoned && p.EnableBoardedWindows)
                {
                    mesh.AddOrientedBox(center + new Vector3(0, 1.3f, 0) + forward * 0.32f, right, up, forward, new Vector3(2.4f, 0.25f, 0.08f), "Wood_Plank");
                    mesh.AddOrientedBox(center + new Vector3(0, 2.1f, 0) + forward * 0.32f, right, up, forward, new Vector3(2.4f, 0.25f, 0.08f), "Wood_Plank");
                    mesh.AddOrientedBox(center + new Vector3(0, 1.7f, 0) + forward * 0.34f, right, up, forward, new Vector3(0.12f, 1.3f, 0.10f), "Trim_Metal");
                }
                else if (p.Condition == BuildingCondition.PostApocalyptic)
                {
                    Vector3 fortPos = center + forward * 0.75f + new Vector3(0, 0.5f, 0);
                    mesh.AddOrientedBox(fortPos, right, up, forward, new Vector3(Math.Min(bayW * 0.85f, 3.4f), 1.0f, 0.55f), "Concrete_Rubble");
                    mesh.AddOrientedBox(center + new Vector3(0, 1.8f, 0) + forward * 0.32f, right, up, forward, new Vector3(2.5f, 2.2f, 0.06f), "Rusted_Steel");
                    mesh.AddOrientedBox(center + new Vector3(0, 2.8f, 0) + forward * 0.35f, right, up, forward, new Vector3(2.0f, 0.35f, 0.05f), "Beacon_Light");
                }
                return;
            }

            // Standard Ground Floor Bay (Plinth + Large Display / Office Window)
            float plinthH = 0.8f;
            Vector3 plinthCenter = center + new Vector3(0, plinthH * 0.5f, 0) + forward * 0.05f;
            mesh.AddOrientedBox(plinthCenter, right, up, forward, new Vector3(bayW, plinthH, 0.35f), "Ground_Plinth");

            float headerH = 0.65f;
            Vector3 headerCenter = center + new Vector3(0, h - headerH * 0.5f, 0) + forward * 0.05f;
            mesh.AddOrientedBox(headerCenter, right, up, forward, new Vector3(bayW, headerH, 0.35f), "Wall_Trim");

            float openH = h - plinthH - headerH;
            Vector3 openCenter = center + new Vector3(0, plinthH + openH * 0.5f, 0);

            float pierW = 0.3f;
            Vector3 leftPier = openCenter - right * (bayW * 0.5f - pierW * 0.5f);
            Vector3 rightPier = openCenter + right * (bayW * 0.5f - pierW * 0.5f);
            mesh.AddOrientedBox(leftPier, right, up, forward, new Vector3(pierW, openH, 0.3f), "Wall_PBR");
            mesh.AddOrientedBox(rightPier, right, up, forward, new Vector3(pierW, openH, 0.3f), "Wall_PBR");

            float glassW = bayW - pierW * 2.0f;
            Vector3 glassCenter = openCenter - forward * 0.02f;
            mesh.AddOrientedBox(openCenter - forward * 0.15f, right, up, forward, new Vector3(glassW, openH, 0.06f), "Wall_PBR");
            mesh.AddOrientedBox(glassCenter, right, up, forward, new Vector3(glassW, openH, 0.1f), "Window_Frame");
            mesh.AddOrientedBox(glassCenter + forward * 0.02f, right, up, forward, new Vector3(glassW * 0.94f, openH * 0.94f, 0.03f), "Window_Glass");

            // Boarded ground display windows in Abandoned & Post-Apocalyptic
            if (p.Condition != BuildingCondition.Normal && p.EnableBoardedWindows)
            {
                mesh.AddOrientedBox(openCenter + new Vector3(0, -0.4f, 0) + forward * 0.14f, right, up, forward, new Vector3(glassW * 1.04f, 0.28f, 0.06f), "Wood_Plank");
                mesh.AddOrientedBox(openCenter + new Vector3(0,  0.4f, 0) + forward * 0.14f, right, up, forward, new Vector3(glassW * 1.04f, 0.28f, 0.06f), "Wood_Plank");
                if (p.Condition == BuildingCondition.PostApocalyptic)
                {
                    mesh.AddOrientedBox(openCenter + forward * 0.16f, right, up, forward, new Vector3(glassW * 0.65f, openH * 0.85f, 0.04f), "Rusted_Steel");
                }
            }
        }

        private static void GeneratePorticoEntrance(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float doorW = Math.Min(bayW * 0.65f, 2.6f);
            float doorH = 2.8f;
            Vector3 doorCenter = center + new Vector3(0, doorH * 0.5f + 0.35f, 0);

            // Double Mahogany / Brass Doors
            mesh.AddOrientedBox(doorCenter, right, up, forward, new Vector3(doorW, doorH, 0.12f), "Window_Frame");
            mesh.AddOrientedBox(doorCenter + forward * 0.03f, right, up, forward, new Vector3(doorW * 0.88f, doorH * 0.88f, 0.04f), "Wall_Trim");
            mesh.AddOrientedBox(doorCenter + forward * 0.05f, right, up, forward, new Vector3(0.08f, doorH * 0.9f, 0.06f), "Trim_Metal"); // Brass center stile
            mesh.AddOrientedBox(doorCenter + forward * 0.06f + new Vector3(0, -0.2f, 0), right, up, forward, new Vector3(doorW * 0.85f, 0.35f, 0.06f), "Trim_Metal"); // Brass kickplate

            // 3 Approach Steps
            for (int s = 0; s < 3; s++)
            {
                float stepH = 0.12f;
                float stepD = 0.35f * (3 - s);
                Vector3 stepPos = center + new Vector3(0, s * stepH + stepH * 0.5f, 0) + forward * (stepD * 0.5f + 0.15f);
                mesh.AddOrientedBox(stepPos, right, up, forward, new Vector3(doorW + 1.2f, stepH, stepD), "Ground_Plinth");
            }

            // Portico Canopy projecting 1.4m supported by Twin Classical Columns
            float canopyD = 1.4f;
            Vector3 canopyPos = center + new Vector3(0, doorH + 0.55f, 0) + forward * (canopyD * 0.5f);
            mesh.AddOrientedBox(canopyPos, right, up, forward, new Vector3(doorW + 1.0f, 0.35f, canopyD), "Wall_Trim");

            // Triangular Classical Pediment on Canopy
            Vector3 pedCenter = canopyPos + new Vector3(0, 0.35f, 0);
            mesh.AddOrientedBox(pedCenter, right, up, forward, new Vector3(doorW + 0.8f, 0.45f, canopyD * 0.8f), "Wall_Trim");

            // Twin Classical Columns
            float colRadius = 0.18f;
            Vector3 col1 = center + right * (doorW * 0.5f + 0.3f) + forward * (canopyD - 0.25f);
            Vector3 col2 = center - right * (doorW * 0.5f + 0.3f) + forward * (canopyD - 0.25f);
            mesh.AddCylinderOriented(col1, col1 + new Vector3(0, doorH + 0.35f, 0), colRadius, 12, "Wall_Trim");
            mesh.AddCylinderOriented(col2, col2 + new Vector3(0, doorH + 0.35f, 0), colRadius, 12, "Wall_Trim");

            // Surrounding masonry wall
            mesh.AddOrientedBox(center + new Vector3(0, h * 0.5f, 0) - forward * 0.1f, right, up, forward, new Vector3(bayW, h, 0.25f), "Wall_PBR");
        }

        private static void GenerateRevolvingEntrance(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float doorH = 3.0f;
            float revRadius = 1.2f;
            Vector3 revCenter = center + new Vector3(0, doorH * 0.5f, 0) + forward * 0.4f;

            // Glass Cylinder Enclosure
            mesh.AddCylinder(new Vector3(revCenter.X, center.Y, revCenter.Z), revRadius, doorH, 16, "Window_Glass");
            mesh.AddCylinder(new Vector3(revCenter.X, center.Y + doorH, revCenter.Z), revRadius + 0.05f, 0.15f, 16, "Trim_Metal"); // Header cap

            // 3-Wing Internal Turnstile Doors
            for (int w = 0; w < 3; w++)
            {
                float a = w * (float)(Math.PI * 2.0 / 3.0);
                Vector3 wingDir = right * (float)Math.Cos(a) + forward * (float)Math.Sin(a);
                Vector3 wingPos = revCenter + wingDir * (revRadius * 0.45f);
                mesh.AddOrientedBox(wingPos, wingDir, up, Vector3.Cross(up, wingDir), new Vector3(revRadius * 0.9f, doorH * 0.95f, 0.04f), "Trim_Metal");
            }

            // Modern Cantilevered Steel/Glass Canopy
            Vector3 canopyPos = center + new Vector3(0, doorH + 0.3f, 0) + forward * 1.0f;
            mesh.AddOrientedBox(canopyPos, right, up, forward, new Vector3(bayW * 0.85f, 0.08f, 1.8f), "Window_Glass");
            mesh.AddOrientedBox(canopyPos, right, up, forward, new Vector3(bayW * 0.87f, 0.1f, 0.06f), "Trim_Metal");

            // Stainless Steel Tie-Rods supporting canopy
            Vector3 rodAttach1 = center + right * (bayW * 0.38f) + forward * 1.8f + new Vector3(0, doorH + 0.3f, 0);
            Vector3 rodWall1 = center + right * (bayW * 0.38f) + new Vector3(0, doorH + 1.6f, 0);
            Vector3 rodAttach2 = center - right * (bayW * 0.38f) + forward * 1.8f + new Vector3(0, doorH + 0.3f, 0);
            Vector3 rodWall2 = center - right * (bayW * 0.38f) + new Vector3(0, doorH + 1.6f, 0);
            mesh.AddCylinderOriented(rodAttach1, rodWall1, 0.025f, 6, "Trim_Metal");
            mesh.AddCylinderOriented(rodAttach2, rodWall2, 0.025f, 6, "Trim_Metal");

            // Infill wall
            mesh.AddOrientedBox(center + new Vector3(0, h * 0.5f, 0) - forward * 0.1f, right, up, forward, new Vector3(bayW, h, 0.25f), "Wall_PBR");
        }

        private static void GenerateStorefrontEntrance(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            // Full Width Retail Storefront
            float doorW = Math.Min(bayW * 0.55f, 2.2f);
            float doorH = 2.6f;
            Vector3 doorCenter = center + new Vector3(0, doorH * 0.5f, 0);

            // Double Glass Doors
            mesh.AddOrientedBox(doorCenter, right, up, forward, new Vector3(doorW, doorH, 0.1f), "Window_Frame");
            mesh.AddOrientedBox(doorCenter + forward * 0.02f, right, up, forward, new Vector3(doorW * 0.9f, doorH * 0.9f, 0.03f), "Window_Glass");
            mesh.AddOrientedBox(doorCenter + forward * 0.05f, right, up, forward, new Vector3(0.06f, doorH * 0.8f, 0.06f), "Trim_Metal");

            // Side Large Display Windows filling remainder of bay width
            float dispW = (bayW - doorW) * 0.5f;
            Vector3 leftDisp = center - right * (bayW * 0.5f - dispW * 0.5f) + new Vector3(0, doorH * 0.5f, 0);
            Vector3 rightDisp = center + right * (bayW * 0.5f - dispW * 0.5f) + new Vector3(0, doorH * 0.5f, 0);
            mesh.AddOrientedBox(leftDisp, right, up, forward, new Vector3(dispW, doorH, 0.1f), "Window_Frame");
            mesh.AddOrientedBox(leftDisp + forward * 0.02f, right, up, forward, new Vector3(dispW * 0.92f, doorH * 0.9f, 0.03f), "Window_Glass");
            mesh.AddOrientedBox(rightDisp, right, up, forward, new Vector3(dispW, doorH, 0.1f), "Window_Frame");
            mesh.AddOrientedBox(rightDisp + forward * 0.02f, right, up, forward, new Vector3(dispW * 0.92f, doorH * 0.9f, 0.03f), "Window_Glass");

            // Projecting Awning Canopy
            float awnD = 1.3f;
            Vector3 awnPos = center + new Vector3(0, doorH + 0.3f, 0) + forward * (awnD * 0.5f);
            mesh.AddOrientedBox(awnPos, right, up, forward, new Vector3(bayW * 0.92f, 0.15f, awnD), "Wall_Trim");

            // Upper Commercial Signband
            Vector3 signPos = center + new Vector3(0, h - 0.4f, 0) + forward * 0.12f;
            mesh.AddOrientedBox(signPos, right, up, forward, new Vector3(bayW * 0.92f, 0.65f, 0.12f), "Trim_Metal");

            // Solid backing & upper wall infill (watertight, zero gaps)
            mesh.AddOrientedBox(center + new Vector3(0, h * 0.5f, 0) - forward * 0.1f, right, up, forward, new Vector3(bayW, h, 0.25f), "Wall_PBR");
        }

        private static void GenerateRollUpDockEntrance(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float shutterW = Math.Min(bayW * 0.85f, 3.8f);
            float shutterH = h * 0.82f;
            Vector3 shutCenter = center + new Vector3(0, shutterH * 0.5f, 0);

            // Heavy Ribbed Steel Shutter
            mesh.AddOrientedBox(shutCenter, right, up, forward, new Vector3(shutterW, shutterH, 0.12f), "Trim_Metal");

            // Shutter Slats (horizontal corrugations)
            for (float sY = 0.3f; sY < shutterH; sY += 0.35f)
            {
                mesh.AddOrientedBox(shutCenter - new Vector3(0, shutterH * 0.5f - sY, 0) + forward * 0.05f, right, up, forward, new Vector3(shutterW * 0.98f, 0.08f, 0.04f), "Greeble_HVAC");
            }

            // Hazard Warning Lintel Banner
            Vector3 lintelPos = shutCenter + new Vector3(0, shutterH * 0.5f + 0.2f, 0) + forward * 0.08f;
            mesh.AddOrientedBox(lintelPos, right, up, forward, new Vector3(shutterW + 0.4f, 0.35f, 0.15f), "Beacon_Light");

            // Concrete Loading Dock Ramp
            mesh.AddOrientedBox(center + forward * 0.6f + new Vector3(0, 0.12f, 0), right, up, forward, new Vector3(shutterW + 0.6f, 0.24f, 1.2f), "Ground_Plinth");

            // Dual Safety Bollards flanking dock
            Vector3 bollard1 = center + right * (shutterW * 0.5f + 0.35f) + forward * 1.1f;
            Vector3 bollard2 = center - right * (shutterW * 0.5f + 0.35f) + forward * 1.1f;
            mesh.AddCylinderOriented(bollard1, bollard1 + new Vector3(0, 1.0f, 0), 0.14f, 8, "Beacon_Light");
            mesh.AddCylinderOriented(bollard2, bollard2 + new Vector3(0, 1.0f, 0), 0.14f, 8, "Beacon_Light");

            // Infill wall
            mesh.AddOrientedBox(center + new Vector3(0, h * 0.5f, 0) - forward * 0.1f, right, up, forward, new Vector3(bayW, h, 0.25f), "Wall_PBR");
        }

        private static void GenerateRecessedPorchEntrance(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float porchW = Math.Min(bayW * 0.7f, 2.8f);
            float porchH = 3.2f;
            float recessD = 1.2f;
            Vector3 porchCenter = center + new Vector3(0, porchH * 0.5f, 0) - forward * (recessD * 0.5f);

            // Recessed entry alcove walls
            Vector3 leftWall = center - right * (porchW * 0.5f) - forward * (recessD * 0.5f) + new Vector3(0, porchH * 0.5f, 0);
            Vector3 rightWall = center + right * (porchW * 0.5f) - forward * (recessD * 0.5f) + new Vector3(0, porchH * 0.5f, 0);
            mesh.AddOrientedBox(leftWall, forward, up, right, new Vector3(recessD, porchH, 0.3f), "Wall_PBR");
            mesh.AddOrientedBox(rightWall, forward, up, right, new Vector3(recessD, porchH, 0.3f), "Wall_PBR");

            // Deep Wooden Entrance Doors
            Vector3 doorPos = center - forward * recessD + new Vector3(0, porchH * 0.45f, 0);
            mesh.AddOrientedBox(doorPos, right, up, forward, new Vector3(porchW * 0.85f, porchH * 0.85f, 0.1f), "Wall_Trim");
            mesh.AddOrientedBox(doorPos + forward * 0.04f, right, up, forward, new Vector3(0.06f, porchH * 0.8f, 0.08f), "Trim_Metal"); // Brass dividing stile

            // 2 Approach Steps
            mesh.AddOrientedBox(center + forward * 0.3f + new Vector3(0, 0.1f, 0), right, up, forward, new Vector3(porchW + 0.4f, 0.2f, 0.6f), "Ground_Plinth");

            // Arched Stone Molding over Porch
            Vector3 archPos = center + new Vector3(0, porchH + 0.15f, 0) + forward * 0.05f;
            mesh.AddOrientedBox(archPos, right, up, forward, new Vector3(porchW + 0.5f, 0.35f, 0.3f), "Wall_Trim");

            // Dual Carriage Lanterns flanking opening
            Vector3 lantern1 = center + right * (porchW * 0.5f + 0.35f) + new Vector3(0, 2.2f, 0) + forward * 0.1f;
            Vector3 lantern2 = center - right * (porchW * 0.5f + 0.35f) + new Vector3(0, 2.2f, 0) + forward * 0.1f;
            mesh.AddBox(lantern1, new Vector3(0.18f, 0.35f, 0.22f), "Beacon_Light");
            mesh.AddBox(lantern2, new Vector3(0.18f, 0.35f, 0.22f), "Beacon_Light");

            // Infill wall
            mesh.AddOrientedBox(center + new Vector3(0, h * 0.5f, 0) - forward * 0.15f, right, up, forward, new Vector3(bayW, h, 0.25f), "Wall_PBR");
        }

        // =========================================================================
        // UPPER FLOORS: MULTIPLE WINDOW STYLES & BALCONY STYLES
        // =========================================================================
        private static void GenerateUpperBayOriented(MeshData mesh, Vector3 b0, Vector3 b1, float y, float h, 
                                                     Vector3 right, Vector3 forward, Vector3 up, 
                                                     bool hasBalcony, WindowStyle winStyleParam, BalconyStyle balcStyleParam, 
                                                     StylePalette style, Random rng, MeshQualityLevel poly, BuildingParameters p)
        {
            float bayW = (b1 - b0).Length();
            Vector3 center = (b0 + b1) * 0.5f;

            if (poly == MeshQualityLevel.GameReady)
            {
                mesh.AddOrientedBox(center + new Vector3(0, h * 0.5f, 0), right, up, forward, new Vector3(bayW, h, 0.25f), "Wall_PBR");
                mesh.AddOrientedBox(center + new Vector3(0, h * 0.5f, 0) + forward * 0.02f, right, up, forward, new Vector3(bayW * 0.65f, h * 0.6f, 0.02f), "Window_Glass");
                return;
            }

            var winStyle = winStyleParam != WindowStyle.StyleAuto ? winStyleParam : style.DefaultWindowStyle;

            // Generate Window geometry by style
            switch (winStyle)
            {
                case WindowStyle.ModernRibbon:
                    GenerateModernRibbonWindow(mesh, center, bayW, h, right, forward, up, style);
                    break;
                case WindowStyle.RomanesqueArched:
                    GenerateRomanesqueArchedWindow(mesh, center, bayW, h, right, forward, up, style);
                    break;
                case WindowStyle.IndustrialLoft:
                    GenerateIndustrialLoftWindow(mesh, center, bayW, h, right, forward, up, style);
                    break;
                case WindowStyle.FrenchJuliet:
                    GenerateFrenchJulietWindow(mesh, center, bayW, h, right, forward, up, style);
                    break;
                case WindowStyle.DeepRevealBrutalist:
                    GenerateDeepRevealWindow(mesh, center, bayW, h, right, forward, up, style);
                    break;
                case WindowStyle.LouveredShutters:
                    GenerateLouveredShutterWindow(mesh, center, bayW, h, right, forward, up, style);
                    break;
                case WindowStyle.GeorgianSash:
                default:
                    GenerateGeorgianSashWindow(mesh, center, bayW, h, right, forward, up, style);
                    break;
            }

            // Balconies with distinct architectural styles & safe clearance
            if (hasBalcony)
            {
                var balcStyle = balcStyleParam != BalconyStyle.StyleAuto ? balcStyleParam : style.DefaultBalconyStyle;
                GenerateStyledBalcony(mesh, center, bayW, h, right, forward, up, balcStyle, style);
            }

            // Condition Decay & Overgrowth overlays (Boarded windows, hanging ivy)
            if (p.Condition != BuildingCondition.Normal)
            {
                float winW = Math.Min(bayW * 0.65f, 2.0f);
                float winH = h * 0.55f;
                Vector3 winCenter = center + new Vector3(0, h * 0.5f, 0);

                if (p.EnableBoardedWindows && rng.NextDouble() < p.DecayIntensity * 0.75f)
                {
                    GenerateBoardedPlanks(mesh, winCenter, winW, winH, right, forward, up, rng, p.Condition == BuildingCondition.PostApocalyptic);
                }

                if (p.EnableOvergrownIvy && rng.NextDouble() < p.DecayIntensity * 0.65f)
                {
                    Vector3 sillBase = center + new Vector3(0, h * 0.28f, 0) + forward * 0.15f;
                    GenerateHangingIvy(mesh, sillBase, winW * 1.1f, right, forward, up, rng);
                }
            }
        }

        private static void GenerateBoardedPlanks(MeshData mesh, Vector3 winCenter, float winW, float winH, Vector3 right, Vector3 forward, Vector3 up, Random rng, bool isApocalyptic)
        {
            int plankCount = isApocalyptic ? rng.Next(2, 5) : rng.Next(1, 4);
            float plankW = winW * 1.08f;
            float plankH = 0.22f;
            float plankThick = 0.05f;

            for (int i = 0; i < plankCount; i++)
            {
                float yOff = ((float)rng.NextDouble() - 0.5f) * (winH * 0.7f);
                float fwdOff = 0.14f + i * 0.04f;
                Vector3 plankPos = winCenter + new Vector3(0, yOff, 0) + forward * fwdOff;

                if (i % 2 == 1 && rng.NextDouble() > 0.4)
                {
                    Vector3 diagRight = Vector3.Normalize(right * 0.95f + up * 0.25f);
                    Vector3 diagUp = Vector3.Normalize(Vector3.Cross(forward, diagRight));
                    mesh.AddOrientedBox(plankPos, diagRight, diagUp, forward, new Vector3(plankW * 1.05f, plankH, plankThick), "Wood_Plank");
                }
                else
                {
                    mesh.AddOrientedBox(plankPos, right, up, forward, new Vector3(plankW, plankH, plankThick), "Wood_Plank");
                }
            }

            if (isApocalyptic && rng.NextDouble() < 0.45)
            {
                Vector3 sheetPos = winCenter + forward * 0.16f + right * (((float)rng.NextDouble() - 0.5f) * 0.3f);
                mesh.AddOrientedBox(sheetPos, right, up, forward, new Vector3(winW * 0.65f, winH * 0.6f, 0.03f), "Rusted_Steel");
            }
        }

        private static void GenerateHangingIvy(MeshData mesh, Vector3 basePos, float width, Vector3 right, Vector3 forward, Vector3 up, Random rng)
        {
            int tendrilCount = rng.Next(2, 5);
            for (int i = 0; i < tendrilCount; i++)
            {
                float tOffset = ((float)rng.NextDouble() - 0.5f) * width * 0.8f;
                float hangLength = 0.6f + (float)rng.NextDouble() * 1.4f;
                float ivyW = 0.25f + (float)rng.NextDouble() * 0.35f;
                Vector3 ivyCenter = basePos + right * tOffset - new Vector3(0, hangLength * 0.5f, 0) + forward * 0.06f;

                mesh.AddOrientedBox(ivyCenter, right, up, forward, new Vector3(ivyW, hangLength, 0.10f), "Foliage_Ivy");

                if (rng.NextDouble() > 0.4)
                {
                    Vector3 clusterPos = ivyCenter - new Vector3(0, hangLength * 0.4f, 0) + forward * 0.04f;
                    mesh.AddOrientedBox(clusterPos, right, up, forward, new Vector3(ivyW * 1.25f, 0.22f, 0.14f), "Foliage_Ivy");
                }
            }
        }

        private static void GenerateGeorgianSashWindow(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float sillH = 0.85f;
            float lintelH = 0.55f;
            float winH = h - sillH - lintelH;
            float winW = Math.Min(bayW * 0.60f, 1.8f);
            float pierW = (bayW - winW) * 0.5f;

            // Full-width Bottom Sill and Top Lintel Wall Panels
            mesh.AddOrientedBox(center + new Vector3(0, sillH * 0.5f, 0), right, up, forward, new Vector3(bayW, sillH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + new Vector3(0, h - lintelH * 0.5f, 0), right, up, forward, new Vector3(bayW, lintelH, 0.30f), "Wall_PBR");

            // Left & Right Piers bridging sill and lintel with exact bay width
            mesh.AddOrientedBox(center - right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");

            Vector3 winCenter = center + new Vector3(0, sillH + winH * 0.5f, 0);
            mesh.AddOrientedBox(winCenter - forward * 0.14f, right, up, forward, new Vector3(winW, winH, 0.06f), "Wall_PBR");
            mesh.AddOrientedBox(winCenter - forward * 0.02f, right, up, forward, new Vector3(winW, winH, 0.10f), "Window_Frame");
            mesh.AddOrientedBox(winCenter, right, up, forward, new Vector3(winW * 0.92f, winH * 0.92f, 0.03f), "Window_Glass");

            // 2x3 Sash Glazing Bars (Muntins)
            mesh.AddOrientedBox(winCenter + forward * 0.02f, right, up, forward, new Vector3(0.04f, winH * 0.9f, 0.04f), "Window_Frame");
            mesh.AddOrientedBox(winCenter + forward * 0.02f + new Vector3(0, winH * 0.18f, 0), right, up, forward, new Vector3(winW * 0.9f, 0.04f, 0.04f), "Window_Frame");
            mesh.AddOrientedBox(winCenter + forward * 0.02f - new Vector3(0, winH * 0.18f, 0), right, up, forward, new Vector3(winW * 0.9f, 0.04f, 0.04f), "Window_Frame");

            // Projecting Classical Lintel with Keystone
            Vector3 lintelPos = center + new Vector3(0, sillH + winH + 0.06f, 0) + forward * 0.08f;
            mesh.AddOrientedBox(lintelPos, right, up, forward, new Vector3(winW + 0.25f, 0.14f, 0.35f), "Wall_Trim");
            mesh.AddOrientedBox(lintelPos + forward * 0.04f, right, up, forward, new Vector3(0.24f, 0.22f, 0.38f), "Wall_Trim"); // Keystone

            // Molded Stone Sill
            Vector3 sillPos = center + new Vector3(0, sillH + 0.04f, 0) + forward * 0.09f;
            mesh.AddOrientedBox(sillPos, right, up, forward, new Vector3(winW + 0.22f, 0.10f, 0.36f), "Wall_Trim");
        }

        private static void GenerateModernRibbonWindow(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float sillH = 0.75f;
            float lintelH = 0.35f;
            float winH = h - sillH - lintelH;
            
            // Full-width Bottom Sill and Top Lintel Wall Panels
            mesh.AddOrientedBox(center + new Vector3(0, sillH * 0.5f, 0), right, up, forward, new Vector3(bayW, sillH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + new Vector3(0, h - lintelH * 0.5f, 0), right, up, forward, new Vector3(bayW, lintelH, 0.30f), "Wall_PBR");

            // Architectural vertical mullion piers at bay edges (closes the 24cm gap!)
            float pierW = 0.18f;
            float winW = bayW - pierW * 2.0f;
            Vector3 winCenter = center + new Vector3(0, sillH + winH * 0.5f, 0);

            // Left and Right Masonry & Metal Piers
            mesh.AddOrientedBox(center - right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center - right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0) + forward * 0.02f, right, up, forward, new Vector3(pierW * 0.85f, winH, 0.05f), "Trim_Metal");
            mesh.AddOrientedBox(center + right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0) + forward * 0.02f, right, up, forward, new Vector3(pierW * 0.85f, winH, 0.05f), "Trim_Metal");

            // Backing wall behind window opening (watertight, zero see-through holes)
            mesh.AddOrientedBox(winCenter - forward * 0.14f, right, up, forward, new Vector3(winW, winH, 0.06f), "Wall_PBR");

            // Window Frame
            mesh.AddOrientedBox(winCenter - forward * 0.02f, right, up, forward, new Vector3(winW, winH, 0.08f), "Window_Frame");

            // Glass pane
            mesh.AddOrientedBox(winCenter, right, up, forward, new Vector3(winW * 0.96f, winH * 0.94f, 0.03f), "Window_Glass");

            // Slim Aluminum Horizontal & Vertical Mullions
            mesh.AddOrientedBox(winCenter + forward * 0.025f, right, up, forward, new Vector3(winW, 0.045f, 0.05f), "Trim_Metal");
            mesh.AddOrientedBox(winCenter + forward * 0.025f - right * (winW * 0.25f), right, up, forward, new Vector3(0.045f, winH, 0.05f), "Trim_Metal");
            mesh.AddOrientedBox(winCenter + forward * 0.025f + right * (winW * 0.25f), right, up, forward, new Vector3(0.045f, winH, 0.05f), "Trim_Metal");
        }

        private static void GenerateRomanesqueArchedWindow(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float sillH = 0.9f;
            float lintelH = 0.5f;
            float winH = h - sillH - lintelH;
            float winW = Math.Min(bayW * 0.60f, 1.9f);
            float pierW = (bayW - winW) * 0.5f;

            mesh.AddOrientedBox(center + new Vector3(0, sillH * 0.5f, 0), right, up, forward, new Vector3(bayW, sillH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + new Vector3(0, h - lintelH * 0.5f, 0), right, up, forward, new Vector3(bayW, lintelH, 0.30f), "Wall_PBR");

            mesh.AddOrientedBox(center - right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");

            Vector3 winCenter = center + new Vector3(0, sillH + winH * 0.5f, 0);
            mesh.AddOrientedBox(winCenter - forward * 0.14f, right, up, forward, new Vector3(winW, winH, 0.06f), "Wall_PBR");
            mesh.AddOrientedBox(winCenter - forward * 0.02f, right, up, forward, new Vector3(winW, winH, 0.08f), "Window_Frame");
            mesh.AddOrientedBox(winCenter, right, up, forward, new Vector3(winW * 0.92f, winH * 0.92f, 0.04f), "Window_Glass");

            // Arched Semi-Circular Header Surround
            Vector3 archPos = center + new Vector3(0, sillH + winH + 0.05f, 0) + forward * 0.08f;
            mesh.AddOrientedBox(archPos, right, up, forward, new Vector3(winW + 0.3f, 0.35f, 0.36f), "Wall_Trim");
            mesh.AddOrientedBox(archPos + forward * 0.04f, right, up, forward, new Vector3(0.28f, 0.42f, 0.4f), "Wall_Trim"); // Keystone

            // Central Stone Colonnette dividing twin lancet panes
            mesh.AddOrientedBox(winCenter + forward * 0.03f, right, up, forward, new Vector3(0.12f, winH * 0.9f, 0.15f), "Wall_Trim");
            mesh.AddOrientedBox(center + new Vector3(0, sillH + 0.04f, 0) + forward * 0.08f, right, up, forward, new Vector3(winW + 0.25f, 0.12f, 0.36f), "Wall_Trim");
        }

        private static void GenerateIndustrialLoftWindow(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float sillH = 0.7f;
            float lintelH = 0.45f;
            float winH = h - sillH - lintelH;
            float winW = Math.Min(bayW * 0.75f, 2.4f);
            float pierW = (bayW - winW) * 0.5f;

            mesh.AddOrientedBox(center + new Vector3(0, sillH * 0.5f, 0), right, up, forward, new Vector3(bayW, sillH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + new Vector3(0, h - lintelH * 0.5f, 0), right, up, forward, new Vector3(bayW, lintelH, 0.30f), "Wall_PBR");

            mesh.AddOrientedBox(center - right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");

            Vector3 winCenter = center + new Vector3(0, sillH + winH * 0.5f, 0);
            mesh.AddOrientedBox(winCenter - forward * 0.14f, right, up, forward, new Vector3(winW, winH, 0.06f), "Wall_PBR");
            mesh.AddOrientedBox(winCenter - forward * 0.02f, right, up, forward, new Vector3(winW, winH, 0.08f), "Trim_Metal");
            mesh.AddOrientedBox(winCenter, right, up, forward, new Vector3(winW * 0.94f, winH * 0.94f, 0.04f), "Window_Glass");

            // Crittall Steel 3x4 Grid Mullions
            float hwStep = winW / 3.0f;
            float hhStep = winH / 4.0f;
            mesh.AddOrientedBox(winCenter - right * (hwStep * 0.5f) + forward * 0.02f, right, up, forward, new Vector3(0.035f, winH, 0.04f), "Trim_Metal");
            mesh.AddOrientedBox(winCenter + right * (hwStep * 0.5f) + forward * 0.02f, right, up, forward, new Vector3(0.035f, winH, 0.04f), "Trim_Metal");

            for (int r = 1; r < 4; r++)
            {
                float yOffset = -winH * 0.5f + r * hhStep;
                mesh.AddOrientedBox(winCenter + new Vector3(0, yOffset, 0) + forward * 0.02f, right, up, forward, new Vector3(winW, 0.035f, 0.04f), "Trim_Metal");
            }
        }

        private static void GenerateFrenchJulietWindow(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float sillH = 0.20f; // Low casement plinth sill
            float lintelH = 0.45f;
            float winH = h - sillH - lintelH;
            float winW = Math.Min(bayW * 0.55f, 1.7f);
            float pierW = (bayW - winW) * 0.5f;

            // Plinth and lintel panels spanning full bay width
            mesh.AddOrientedBox(center + new Vector3(0, sillH * 0.5f, 0), right, up, forward, new Vector3(bayW, sillH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + new Vector3(0, h - lintelH * 0.5f, 0), right, up, forward, new Vector3(bayW, lintelH, 0.30f), "Wall_PBR");

            mesh.AddOrientedBox(center - right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");

            Vector3 winCenter = center + new Vector3(0, sillH + winH * 0.5f, 0);
            mesh.AddOrientedBox(winCenter - forward * 0.14f, right, up, forward, new Vector3(winW, winH, 0.06f), "Wall_PBR");
            mesh.AddOrientedBox(winCenter - forward * 0.02f, right, up, forward, new Vector3(winW, winH, 0.08f), "Window_Frame");
            mesh.AddOrientedBox(winCenter, right, up, forward, new Vector3(winW * 0.92f, winH * 0.92f, 0.04f), "Window_Glass");
            mesh.AddOrientedBox(winCenter + forward * 0.02f, right, up, forward, new Vector3(0.05f, winH, 0.06f), "Window_Frame");

            // Wrought-Iron Juliet Guardrail across lower third
            float railH = 1.0f;
            Vector3 railCenter = center + new Vector3(0, sillH + railH * 0.5f, 0) + forward * 0.18f;
            mesh.AddOrientedBox(railCenter, right, up, forward, new Vector3(winW + 0.15f, railH, 0.04f), "Trim_Metal");
            mesh.AddOrientedBox(railCenter + new Vector3(0, railH * 0.5f, 0), right, up, forward, new Vector3(winW + 0.2f, 0.06f, 0.08f), "Trim_Metal");
        }

        private static void GenerateDeepRevealWindow(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float sillH = 0.85f;
            float lintelH = 0.55f;
            float winH = h - sillH - lintelH;
            float winW = Math.Min(bayW * 0.65f, 2.0f);
            float pierW = (bayW - winW) * 0.5f;
            float revealD = 0.22f; // Refined clean shadow reveal

            mesh.AddOrientedBox(center + new Vector3(0, sillH * 0.5f, 0), right, up, forward, new Vector3(bayW, sillH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + new Vector3(0, h - lintelH * 0.5f, 0), right, up, forward, new Vector3(bayW, lintelH, 0.30f), "Wall_PBR");

            mesh.AddOrientedBox(center - right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");

            Vector3 winCenter = center + new Vector3(0, sillH + winH * 0.5f, 0) - forward * revealD;
            mesh.AddOrientedBox(winCenter - forward * 0.04f, right, up, forward, new Vector3(winW, winH, 0.06f), "Wall_PBR");
            mesh.AddOrientedBox(winCenter, right, up, forward, new Vector3(winW, winH, 0.08f), "Window_Frame");
            mesh.AddOrientedBox(winCenter + forward * 0.02f, right, up, forward, new Vector3(winW * 0.94f, winH * 0.94f, 0.03f), "Window_Glass");

            // Reveal Jamb Linings (top, bottom, left, right) bridging the wall to the inset glass
            Vector3 jambTop = center + new Vector3(0, sillH + winH, 0) - forward * (revealD * 0.5f);
            Vector3 jambBot = center + new Vector3(0, sillH, 0) - forward * (revealD * 0.5f);
            Vector3 jambL = center - right * (winW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0) - forward * (revealD * 0.5f);
            Vector3 jambR = center + right * (winW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0) - forward * (revealD * 0.5f);

            mesh.AddOrientedBox(jambTop, right, up, forward, new Vector3(winW, 0.08f, revealD), "Wall_Trim");
            mesh.AddOrientedBox(jambBot, right, up, forward, new Vector3(winW, 0.08f, revealD), "Wall_Trim");
            mesh.AddOrientedBox(jambL, forward, up, right, new Vector3(revealD, winH, 0.08f), "Wall_Trim");
            mesh.AddOrientedBox(jambR, forward, up, right, new Vector3(revealD, winH, 0.08f), "Wall_Trim");
        }

        private static void GenerateLouveredShutterWindow(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, StylePalette style)
        {
            float sillH = 0.85f;
            float lintelH = 0.55f;
            float winH = h - sillH - lintelH;
            float winW = Math.Min(bayW * 0.50f, 1.5f);
            float shutterW = winW * 0.42f;
            float pierW = (bayW - winW) * 0.5f;

            // Full-width Bottom Sill and Top Lintel Wall Panels
            mesh.AddOrientedBox(center + new Vector3(0, sillH * 0.5f, 0), right, up, forward, new Vector3(bayW, sillH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + new Vector3(0, h - lintelH * 0.5f, 0), right, up, forward, new Vector3(bayW, lintelH, 0.30f), "Wall_PBR");

            // Left & Right Piers bridging sill and lintel with exact bay width (solid wall behind shutters!)
            mesh.AddOrientedBox(center - right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");
            mesh.AddOrientedBox(center + right * (bayW * 0.5f - pierW * 0.5f) + new Vector3(0, sillH + winH * 0.5f, 0), right, up, forward, new Vector3(pierW, winH, 0.30f), "Wall_PBR");

            Vector3 winCenter = center + new Vector3(0, sillH + winH * 0.5f, 0);
            mesh.AddOrientedBox(winCenter - forward * 0.14f, right, up, forward, new Vector3(winW, winH, 0.06f), "Wall_PBR");
            mesh.AddOrientedBox(winCenter - forward * 0.02f, right, up, forward, new Vector3(winW, winH, 0.08f), "Window_Frame");
            mesh.AddOrientedBox(winCenter, right, up, forward, new Vector3(winW * 0.92f, winH * 0.92f, 0.04f), "Window_Glass");

            // Left & Right Louvered Shutters mounted on the outer wall face
            Vector3 leftShutter = winCenter - right * (winW * 0.5f + shutterW * 0.52f) + forward * 0.16f;
            Vector3 rightShutter = winCenter + right * (winW * 0.5f + shutterW * 0.52f) + forward * 0.16f;
            mesh.AddOrientedBox(leftShutter, right, up, forward, new Vector3(shutterW, winH * 0.95f, 0.05f), "Wall_Trim");
            mesh.AddOrientedBox(rightShutter, right, up, forward, new Vector3(shutterW, winH * 0.95f, 0.05f), "Wall_Trim");

            // Flower Box Planter on Sill
            Vector3 planterPos = center + new Vector3(0, sillH + 0.15f, 0) + forward * 0.22f;
            mesh.AddOrientedBox(planterPos, right, up, forward, new Vector3(winW * 0.95f, 0.25f, 0.25f), "Wall_Trim");
            mesh.AddOrientedBox(planterPos + new Vector3(0, 0.15f, 0), right, up, forward, new Vector3(winW * 0.9f, 0.12f, 0.2f), "Foliage_Ivy");
        }

        // =========================================================================
        // BALCONIES WITH 5 DISTINCT STYLES & SAFE CORNER CLEARANCE
        // =========================================================================
        private static void GenerateStyledBalcony(MeshData mesh, Vector3 center, float bayW, float h, Vector3 right, Vector3 forward, Vector3 up, BalconyStyle balcStyle, StylePalette style)
        {
            float balW = Math.Min(bayW * 0.65f, 2.2f);
            float balD = 0.95f;
            float balH = 0.95f;
            float sillH = 0.85f;

            Vector3 balBase = center + new Vector3(0, sillH, 0) + forward * (balD * 0.5f + 0.12f);

            // 1. Solid Balcony Floor Deck Slab
            mesh.AddOrientedBox(balBase, right, up, forward, new Vector3(balW, 0.15f, balD), "Wall_Trim");

            // 2. Structural Cantilever Support Corbels / Brackets underneath
            Vector3 corbelL = balBase - right * (balW * 0.35f) - new Vector3(0, 0.25f, 0) - forward * 0.1f;
            Vector3 corbelR = balBase + right * (balW * 0.35f) - new Vector3(0, 0.25f, 0) - forward * 0.1f;
            mesh.AddOrientedBox(corbelL, right, up, forward, new Vector3(0.18f, 0.45f, balD * 0.7f), "Wall_Trim");
            mesh.AddOrientedBox(corbelR, right, up, forward, new Vector3(0.18f, 0.45f, balD * 0.7f), "Wall_Trim");

            Vector3 frontPos = balBase + forward * (balD * 0.5f - 0.04f) + new Vector3(0, balH * 0.5f + 0.07f, 0);
            Vector3 leftPos = balBase - right * (balW * 0.5f - 0.04f) + new Vector3(0, balH * 0.5f + 0.07f, 0);
            Vector3 rightPos = balBase + right * (balW * 0.5f - 0.04f) + new Vector3(0, balH * 0.5f + 0.07f, 0);

            switch (balcStyle)
            {
                case BalconyStyle.ModernGlass:
                    // Tempered Glass Panels + Chrome Handrail
                    mesh.AddOrientedBox(frontPos, right, up, forward, new Vector3(balW - 0.08f, balH, 0.04f), "Window_Glass");
                    mesh.AddOrientedBox(leftPos, forward, up, right, new Vector3(balD - 0.08f, balH, 0.04f), "Window_Glass");
                    mesh.AddOrientedBox(rightPos, forward, up, right, new Vector3(balD - 0.08f, balH, 0.04f), "Window_Glass");

                    // Top Chrome Handrail
                    mesh.AddOrientedBox(frontPos + new Vector3(0, balH * 0.5f, 0), right, up, forward, new Vector3(balW, 0.06f, 0.08f), "Trim_Metal");
                    mesh.AddOrientedBox(leftPos + new Vector3(0, balH * 0.5f, 0), forward, up, right, new Vector3(balD, 0.06f, 0.08f), "Trim_Metal");
                    mesh.AddOrientedBox(rightPos + new Vector3(0, balH * 0.5f, 0), forward, up, right, new Vector3(balD, 0.06f, 0.08f), "Trim_Metal");
                    break;

                case BalconyStyle.WroughtIron:
                    // Black Wrought-Iron Filigree Handrails
                    mesh.AddOrientedBox(frontPos, right, up, forward, new Vector3(balW, balH, 0.03f), "Trim_Metal");
                    mesh.AddOrientedBox(leftPos, forward, up, right, new Vector3(balD, balH, 0.03f), "Trim_Metal");
                    mesh.AddOrientedBox(rightPos, forward, up, right, new Vector3(balD, balH, 0.03f), "Trim_Metal");

                    // Top Rail
                    mesh.AddOrientedBox(frontPos + new Vector3(0, balH * 0.5f, 0), right, up, forward, new Vector3(balW + 0.05f, 0.06f, 0.06f), "Trim_Metal");
                    mesh.AddOrientedBox(leftPos + new Vector3(0, balH * 0.5f, 0), forward, up, right, new Vector3(balD + 0.05f, 0.06f, 0.06f), "Trim_Metal");
                    mesh.AddOrientedBox(rightPos + new Vector3(0, balH * 0.5f, 0), forward, up, right, new Vector3(balD + 0.05f, 0.06f, 0.06f), "Trim_Metal");
                    break;

                case BalconyStyle.CarvedStone:
                    // Classical Molded Stone Balustrade
                    mesh.AddOrientedBox(frontPos, right, up, forward, new Vector3(balW, balH, 0.14f), "Wall_Trim");
                    mesh.AddOrientedBox(leftPos, forward, up, right, new Vector3(balD, balH, 0.14f), "Wall_Trim");
                    mesh.AddOrientedBox(rightPos, forward, up, right, new Vector3(balD, balH, 0.14f), "Wall_Trim");

                    // Molded Stone Coping Rail
                    mesh.AddOrientedBox(frontPos + new Vector3(0, balH * 0.5f + 0.04f, 0), right, up, forward, new Vector3(balW + 0.1f, 0.10f, 0.20f), "Wall_Trim");
                    mesh.AddOrientedBox(leftPos + new Vector3(0, balH * 0.5f + 0.04f, 0), forward, up, right, new Vector3(balD + 0.1f, 0.10f, 0.20f), "Wall_Trim");
                    mesh.AddOrientedBox(rightPos + new Vector3(0, balH * 0.5f + 0.04f, 0), forward, up, right, new Vector3(balD + 0.1f, 0.10f, 0.20f), "Wall_Trim");
                    break;

                case BalconyStyle.IndustrialSteel:
                    // Perforated Steel Angle-Iron Frame & Grating
                    mesh.AddOrientedBox(frontPos, right, up, forward, new Vector3(balW, balH, 0.04f), "Trim_Metal");
                    mesh.AddOrientedBox(leftPos, forward, up, right, new Vector3(balD, balH, 0.04f), "Trim_Metal");
                    mesh.AddOrientedBox(rightPos, forward, up, right, new Vector3(balD, balH, 0.04f), "Trim_Metal");

                    // Diagonal Steel Cantilever Struts to Wall
                    Vector3 strutBaseL = balBase - right * (balW * 0.4f) + forward * (balD * 0.8f);
                    Vector3 strutWallL = center - right * (balW * 0.4f) + new Vector3(0, -0.6f, 0);
                    mesh.AddCylinderOriented(strutBaseL, strutWallL, 0.035f, 6, "Trim_Metal");

                    Vector3 strutBaseR = balBase + right * (balW * 0.4f) + forward * (balD * 0.8f);
                    Vector3 strutWallR = center + right * (balW * 0.4f) + new Vector3(0, -0.6f, 0);
                    mesh.AddCylinderOriented(strutBaseR, strutWallR, 0.035f, 6, "Trim_Metal");
                    break;

                case BalconyStyle.NordicTimber:
                default:
                    // Slatted Wooden Deck & Balusters
                    mesh.AddOrientedBox(frontPos, right, up, forward, new Vector3(balW, balH, 0.08f), "Wall_Trim");
                    mesh.AddOrientedBox(leftPos, forward, up, right, new Vector3(balD, balH, 0.08f), "Wall_Trim");
                    mesh.AddOrientedBox(rightPos, forward, up, right, new Vector3(balD, balH, 0.08f), "Wall_Trim");

                    // Wood Top Handrail
                    mesh.AddOrientedBox(frontPos + new Vector3(0, balH * 0.5f, 0), right, up, forward, new Vector3(balW + 0.08f, 0.08f, 0.12f), "Wall_Trim");
                    mesh.AddOrientedBox(leftPos + new Vector3(0, balH * 0.5f, 0), forward, up, right, new Vector3(balD + 0.08f, 0.08f, 0.12f), "Wall_Trim");
                    mesh.AddOrientedBox(rightPos + new Vector3(0, balH * 0.5f, 0), forward, up, right, new Vector3(balD + 0.08f, 0.08f, 0.12f), "Wall_Trim");
                    break;
            }
        }

        // =========================================================================
        // FACADE PROPS (AC Units, Satellite Dishes, Blade Signs)
        // =========================================================================
        private static void GenerateBayProps(MeshData mesh, Vector3 b0, Vector3 b1, float y, float h, 
                                             Vector3 right, Vector3 forward, Vector3 up, 
                                             int floor, int bay, BuildingParameters p, Random rng)
        {
            float roll = (float)rng.NextDouble();
            if (roll > p.FacadePropsDensity * 0.40f) return;

            Vector3 center = (b0 + b1) * 0.5f;

            if (floor == 0 && roll < 0.12f)
            {
                // Ground Floor Electrical Power / Meter Box
                Vector3 powerPos = center + right * 0.7f + new Vector3(0, 1.2f, 0) + forward * 0.18f;
                if (p.PolyLevel == MeshQualityLevel.HighPoly && ObjModelCache.Get("kitbash_powerbox_01.obj") != null)
                {
                    mesh.AddObjInstance("kitbash_powerbox_01.obj", powerPos, forward, up, Vector3.One * 0.9f, "Trim_Metal");
                }
                else
                {
                    mesh.AddOrientedBox(powerPos, right, up, forward, new Vector3(0.5f, 0.7f, 0.25f), "Trim_Metal");
                }
            }
            else if (roll < 0.10f)
            {
                // Wall-mounted AC Compressor Unit under window
                Vector3 acPos = center + new Vector3(0, 0.4f, 0) + forward * 0.42f;
                string acModel = rng.NextDouble() > 0.5 ? "kitbash_ac_01.obj" : "air_vent_a.obj";
                if (p.PolyLevel == MeshQualityLevel.HighPoly && ObjModelCache.Get(acModel) != null)
                {
                    mesh.AddObjInstance(acModel, acPos, forward, up, Vector3.One * 0.85f, "Greeble_HVAC");
                }
                else
                {
                    mesh.AddOrientedBox(acPos, right, up, forward, new Vector3(0.9f, 0.6f, 0.45f), "Greeble_HVAC");
                    mesh.AddCylinderOriented(acPos + forward * 0.23f, acPos + forward * 0.26f, 0.22f, 8, "Trim_Metal");
                    mesh.AddOrientedBox(acPos - new Vector3(0, 0.35f, 0) - right * 0.3f - forward * 0.1f, right, up, forward, new Vector3(0.06f, 0.25f, 0.35f), "Trim_Metal");
                    mesh.AddOrientedBox(acPos - new Vector3(0, 0.35f, 0) + right * 0.3f - forward * 0.1f, right, up, forward, new Vector3(0.06f, 0.25f, 0.35f), "Trim_Metal");
                }
            }
            else if (roll < 0.20f && floor >= 2)
            {
                // Parabolic Satellite Dish on Wall Bracket
                Vector3 dishPos = center + right * 0.8f + new Vector3(0, h * 0.65f, 0) + forward * 0.35f;
                string dishModel = rng.NextDouble() > 0.5 ? "kitbash_satellite_01.obj" : "satelite.obj";
                if (p.PolyLevel == MeshQualityLevel.HighPoly && ObjModelCache.Get(dishModel) != null)
                {
                    mesh.AddObjInstance(dishModel, dishPos, forward, up, Vector3.One * 0.8f, "Greeble_HVAC");
                }
                else
                {
                    mesh.AddCylinderOriented(center + right * 0.8f + new Vector3(0, h * 0.65f, 0), dishPos, 0.035f, 6, "Trim_Metal");
                    mesh.AddCylinderOriented(dishPos, dishPos + forward * 0.08f, 0.35f, 8, "Greeble_HVAC");
                    mesh.AddCylinderOriented(dishPos + forward * 0.08f, dishPos + forward * 0.32f + new Vector3(0, -0.05f, 0), 0.02f, 6, "Trim_Metal");
                }
            }
            else if (roll < 0.28f && floor >= 3 && floor <= 6)
            {
                // High Wall Structural Steel Billboard
                Vector3 bbPos = center + new Vector3(0, h * 0.5f, 0) + forward * 0.55f;
                string bbModel = rng.NextDouble() > 0.5 ? "kitbash_billboard_02.obj" : "kitbash_billboard_01.obj";
                if (p.PolyLevel == MeshQualityLevel.HighPoly && ObjModelCache.Get(bbModel) != null)
                {
                    mesh.AddObjInstance(bbModel, bbPos, forward, up, Vector3.One * 0.75f, "Trim_Metal");
                }
                else
                {
                    mesh.AddOrientedBox(bbPos, right, up, forward, new Vector3(3.2f, 1.8f, 0.15f), "Trim_Metal");
                    mesh.AddOrientedBox(bbPos + forward * 0.08f, right, up, forward, new Vector3(3.0f, 1.6f, 0.02f), "Beacon_Light");
                }
            }
            else if (roll < 0.35f && floor >= 1 && floor <= 4)
            {
                // Projecting Neon / Commercial Blade Sign
                Vector3 signPos = center + right * 0.95f + new Vector3(0, h * 0.5f, 0) + forward * 0.65f;
                mesh.AddOrientedBox(signPos, forward, up, right, new Vector3(1.1f, 2.2f, 0.12f), "Beacon_Light");
                mesh.AddOrientedBox(center + right * 0.95f + new Vector3(0, h * 0.5f + 0.8f, 0) + forward * 0.35f, forward, up, right, new Vector3(0.7f, 0.08f, 0.08f), "Trim_Metal");
                mesh.AddOrientedBox(center + right * 0.95f + new Vector3(0, h * 0.5f - 0.8f, 0) + forward * 0.35f, forward, up, right, new Vector3(0.7f, 0.08f, 0.08f), "Trim_Metal");
            }
        }

        // =========================================================================
        // SAFETY ESCAPE SYSTEM (Classic Fire Escape, Caged Ladder, Metal Stairs)
        // =========================================================================
        private static int GetLadderEdgeIndex(int polygonCount, LadderPlacement placement)
        {
            if (polygonCount < 3) return 0;
            return placement switch
            {
                LadderPlacement.RearFacade => polygonCount / 2,
                LadderPlacement.LeftSide => Math.Min(1, polygonCount - 1),
                LadderPlacement.RightSide => Math.Max(0, polygonCount - 2),
                _ => polygonCount / 2
            };
        }

        private static void GenerateSafetyEscape(MeshData mesh, List<List<Vector2>> floorPolys, List<float> floorYs, BuildingParameters p, StylePalette style)
        {
            if (floorPolys == null || floorPolys.Count < 2) return;

            var basePoly = floorPolys[0];
            int edgeIdx = GetLadderEdgeIndex(basePoly.Count, p.SafetyLadderPosition);

            for (int f = 1; f < floorPolys.Count; f++)
            {
                var curPoly = floorPolys[f];
                if (edgeIdx >= curPoly.Count) continue;

                Vector2 e0 = curPoly[edgeIdx];
                Vector2 e1 = curPoly[(edgeIdx + 1) % curPoly.Count];
                Vector2 eDir = Vector2.Normalize(e1 - e0);
                Vector2 eNorm = new Vector2(eDir.Y, -eDir.X);

                Vector3 right = new Vector3(eDir.X, 0, eDir.Y);
                Vector3 forward = new Vector3(eNorm.X, 0, eNorm.Y);
                Vector3 up = Vector3.UnitY;

                Vector3 edgeCenter = new Vector3((e0.X + e1.X) * 0.5f, floorYs[f], (e0.Y + e1.Y) * 0.5f);

                if (p.SafetyLadder == SafetyLadderType.ClassicFireEscape || p.SafetyLadder == SafetyLadderType.IndustrialExteriorStairs)
                {
                    // Steel Platform Grating projecting from facade
                    float platW = (p.SafetyLadder == SafetyLadderType.IndustrialExteriorStairs) ? 2.8f : 2.4f;
                    float platD = (p.SafetyLadder == SafetyLadderType.IndustrialExteriorStairs) ? 1.3f : 1.1f;
                    float railH = 0.95f;
                    Vector3 platPos = edgeCenter + forward * (platD * 0.5f + 0.12f) + new Vector3(0, 0.08f, 0);

                    // Floor Grate
                    mesh.AddOrientedBox(platPos, right, up, forward, new Vector3(platW, 0.12f, platD), "Trim_Metal");

                    // Safety Railings (Front, Left, Right)
                    Vector3 rFront = platPos + forward * (platD * 0.5f - 0.03f) + new Vector3(0, railH * 0.5f, 0);
                    Vector3 rLeft = platPos - right * (platW * 0.5f - 0.03f) + new Vector3(0, railH * 0.5f, 0);
                    Vector3 rRight = platPos + right * (platW * 0.5f - 0.03f) + new Vector3(0, railH * 0.5f, 0);
                    mesh.AddOrientedBox(rFront, right, up, forward, new Vector3(platW, railH, 0.04f), "Trim_Metal");
                    mesh.AddOrientedBox(rLeft, forward, up, right, new Vector3(platD, railH, 0.04f), "Trim_Metal");
                    mesh.AddOrientedBox(rRight, forward, up, right, new Vector3(platD, railH, 0.04f), "Trim_Metal");

                    // Diagonal Cantilever Wall Struts underneath platform
                    Vector3 strutWallL = edgeCenter - right * (platW * 0.4f) - new Vector3(0, 0.8f, 0);
                    Vector3 strutPlatL = platPos - right * (platW * 0.4f) + forward * (platD * 0.35f);
                    mesh.AddCylinderOriented(strutWallL, strutPlatL, 0.035f, 6, "Trim_Metal");

                    Vector3 strutWallR = edgeCenter + right * (platW * 0.4f) - new Vector3(0, 0.8f, 0);
                    Vector3 strutPlatR = platPos + right * (platW * 0.4f) + forward * (platD * 0.35f);
                    mesh.AddCylinderOriented(strutWallR, strutPlatR, 0.035f, 6, "Trim_Metal");

                    // Inclined Connecting Ladder down to previous floor
                    float prevY = (f > 1) ? floorYs[f - 1] : 0.0f;
                    Vector3 ladderTop = platPos - right * (platW * 0.35f) + forward * 0.2f;
                    Vector3 ladderBot = new Vector3(edgeCenter.X, prevY, edgeCenter.Z) + right * (platW * 0.35f) + forward * (platD * 0.8f);

                    mesh.AddCylinderOriented(ladderTop - right * 0.25f, ladderBot - right * 0.25f, 0.035f, 6, "Trim_Metal");
                    mesh.AddCylinderOriented(ladderTop + right * 0.25f, ladderBot + right * 0.25f, 0.035f, 6, "Trim_Metal");

                    int rungs = (f == 1) ? 12 : 8;
                    for (int r = 1; r < rungs; r++)
                    {
                        Vector3 rungPos = Vector3.Lerp(ladderTop, ladderBot, (float)r / rungs);
                        mesh.AddOrientedBox(rungPos, right, up, forward, new Vector3(0.5f, 0.035f, 0.035f), "Trim_Metal");
                    }
                }
                else if (p.SafetyLadder == SafetyLadderType.VerticalCagedLadder && f == 1)
                {
                    // Continuous Vertical Caged Ladder running uninterrupted from ground to roof
                    float topRoofY = floorYs[floorYs.Count - 1] + 3.5f;
                    Vector3 ladBase = edgeCenter + forward * 0.45f;
                    Vector3 ladTop = new Vector3(edgeCenter.X, topRoofY, edgeCenter.Z) + forward * 0.45f;

                    // Dual Vertical Stringer Rails
                    mesh.AddCylinderOriented(ladBase - right * 0.25f, ladTop - right * 0.25f, 0.035f, 6, "Trim_Metal");
                    mesh.AddCylinderOriented(ladBase + right * 0.25f, ladTop + right * 0.25f, 0.035f, 6, "Trim_Metal");

                    // Wall Brackets every 3m
                    for (float yB = 1.0f; yB < topRoofY; yB += 3.0f)
                    {
                        Vector3 bPos = new Vector3(edgeCenter.X, yB, edgeCenter.Z) + forward * 0.22f;
                        mesh.AddOrientedBox(bPos, right, up, forward, new Vector3(0.6f, 0.06f, 0.45f), "Trim_Metal");
                    }

                    // Rungs every 0.32m
                    for (float yR = 0.5f; yR < topRoofY; yR += 0.32f)
                    {
                        Vector3 rungCenter = new Vector3(ladBase.X, yR, ladBase.Z);
                        mesh.AddOrientedBox(rungCenter, right, up, forward, new Vector3(0.5f, 0.03f, 0.03f), "Trim_Metal");
                    }

                    // Safety Hoop Cage (circular rings from 2m above ground to roof)
                    for (float yH = 2.2f; yH < topRoofY; yH += 0.85f)
                    {
                        Vector3 hoopCenter = new Vector3(ladBase.X, yH, ladBase.Z) + forward * 0.35f;
                        mesh.AddCylinder(hoopCenter, 0.42f, 0.06f, 12, "Trim_Metal");
                    }
                }
            }
        }

        private static void GenerateTerraceRailing(MeshData mesh, List<Vector2> ledgePoly, float y, MeshQualityLevel polyLevel)
        {
            for (int i = 0; i < ledgePoly.Count; i++)
            {
                Vector2 p0 = ledgePoly[i];
                Vector2 p1 = ledgePoly[(i + 1) % ledgePoly.Count];
                Vector2 delta = p1 - p0;
                float len = delta.Length();
                if (len < 1e-4f) continue;
                Vector2 dir = Vector2.Normalize(delta);
                Vector2 norm = new Vector2(dir.Y, -dir.X);

                Vector3 right = new Vector3(dir.X, 0, dir.Y);
                Vector3 forward = new Vector3(norm.X, 0, norm.Y);
                Vector3 center = new Vector3((p0.X + p1.X) * 0.5f, y + 0.5f, (p0.Y + p1.Y) * 0.5f);

                mesh.AddOrientedBox(center, right, Vector3.UnitY, forward, new Vector3(len, 1.0f, 0.1f), "Trim_Metal");
            }
        }

        private static void GenerateFacadeDecayAndIvy(MeshData mesh, List<List<Vector2>> floorPolygons, List<float> floorElevations, BuildingParameters p, Random rng)
        {
            if (floorPolygons == null || floorPolygons.Count == 0 || floorElevations == null || floorElevations.Count == 0) return;

            var basePoly = floorPolygons[0];
            int cornerCount = basePoly.Count;
            if (cornerCount < 3) return;

            // 1. VERTICAL CLIMBING IVY ALONG FACADE CORNERS & RECESSED PIERS
            if (p.EnableOvergrownIvy)
            {
                int ivyCornerCount = Math.Max(1, (int)Math.Round(cornerCount * p.DecayIntensity * 0.75f));
                for (int ci = 0; ci < ivyCornerCount; ci++)
                {
                    int cIdx = (ci * 3 + rng.Next(2)) % cornerCount;
                    Vector2 corner2d = basePoly[cIdx];
                    Vector2 prev2d = basePoly[(cIdx + cornerCount - 1) % cornerCount];
                    Vector2 next2d = basePoly[(cIdx + 1) % cornerCount];

                    Vector2 dPrev = Vector2.Normalize(corner2d - prev2d);
                    Vector2 dNext = Vector2.Normalize(next2d - corner2d);
                    Vector2 outNormal = Vector2.Normalize(new Vector2(dPrev.Y + dNext.Y, -(dPrev.X + dNext.X)));

                    Vector3 cornerPos = new Vector3(corner2d.X, 0, corner2d.Y);
                    Vector3 outVec = new Vector3(outNormal.X, 0, outNormal.Y);
                    Vector3 rightVec = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, outVec));

                    int climbFloors = Math.Min(floorElevations.Count, rng.Next(2, 6));
                    float climbH = floorElevations[climbFloors - 1] * (0.6f + (float)rng.NextDouble() * 0.4f);

                    // Root base mound on ground
                    mesh.AddOrientedBox(cornerPos + outVec * 0.28f + new Vector3(0, 0.35f, 0), rightVec, Vector3.UnitY, outVec, new Vector3(1.1f, 0.7f, 0.45f), "Foliage_Ivy");

                    // Climbing vine patches
                    float segH = 1.2f;
                    for (float y = 0.5f; y < climbH; y += segH * 0.85f)
                    {
                        float ivyW = 0.45f + (float)rng.NextDouble() * 0.55f;
                        float ivyThick = 0.16f;
                        float xOff = ((float)rng.NextDouble() - 0.5f) * 0.25f;
                        Vector3 segPos = cornerPos + rightVec * xOff + outVec * 0.15f + new Vector3(0, y + segH * 0.5f, 0);

                        mesh.AddOrientedBox(segPos, rightVec, Vector3.UnitY, outVec, new Vector3(ivyW, segH, ivyThick), "Foliage_Ivy");

                        if (rng.NextDouble() > 0.4)
                        {
                            Vector3 budPos = segPos + outVec * 0.08f;
                            mesh.AddOrientedBox(budPos, rightVec, Vector3.UnitY, outVec, new Vector3(ivyW * 1.25f, segH * 0.45f, 0.22f), "Foliage_Ivy");
                        }
                    }
                }
            }

            // 2. GROUND RUBBLE, CRACKED SLABS & REBAR DEBRIS
            if (p.EnableStructuralDamage || p.Condition == BuildingCondition.PostApocalyptic)
            {
                int rubbleClusters = Math.Max(2, (int)Math.Round(cornerCount * (p.Condition == BuildingCondition.PostApocalyptic ? 0.9f : 0.45f)));
                for (int ri = 0; ri < rubbleClusters; ri++)
                {
                    int cIdx = (ri * 2 + 1) % cornerCount;
                    Vector2 c2d = basePoly[cIdx];
                    Vector2 next2d = basePoly[(cIdx + 1) % cornerCount];
                    float t = 0.2f + (float)rng.NextDouble() * 0.6f;
                    Vector2 pos2d = Vector2.Lerp(c2d, next2d, t);
                    Vector2 edgeDelta = next2d - c2d;
                    Vector2 edgeDir = Vector2.Normalize(edgeDelta);
                    Vector2 edgeNorm = new Vector2(edgeDir.Y, -edgeDir.X);

                    Vector3 basePos = new Vector3(pos2d.X, 0, pos2d.Y);
                    Vector3 fwd = new Vector3(edgeNorm.X, 0, edgeNorm.Y);
                    Vector3 rgt = new Vector3(edgeDir.X, 0, edgeDir.Y);

                    int blockCount = (p.Condition == BuildingCondition.PostApocalyptic) ? rng.Next(3, 7) : rng.Next(2, 4);
                    for (int b = 0; b < blockCount; b++)
                    {
                        float dist = 0.4f + (float)rng.NextDouble() * 1.2f;
                        float sideDist = ((float)rng.NextDouble() - 0.5f) * 1.5f;
                        Vector3 blockPos = basePos + fwd * dist + rgt * sideDist;

                        float bw = 0.4f + (float)rng.NextDouble() * 0.5f;
                        float bh = 0.25f + (float)rng.NextDouble() * 0.35f;
                        float bd = 0.4f + (float)rng.NextDouble() * 0.5f;
                        blockPos.Y = bh * 0.5f;

                        float angle = (float)rng.NextDouble() * 0.6f - 0.3f;
                        Vector3 tiltRgt = Vector3.Normalize(rgt + Vector3.UnitY * angle);
                        Vector3 tiltUp = Vector3.Normalize(Vector3.Cross(fwd, tiltRgt));

                        mesh.AddOrientedBox(blockPos, tiltRgt, tiltUp, fwd, new Vector3(bw, bh, bd), "Concrete_Rubble");

                        if (p.Condition == BuildingCondition.PostApocalyptic && b == 0)
                        {
                            Vector3 rebar0 = blockPos;
                            Vector3 rebar1 = blockPos + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.8f, 0.6f + (float)rng.NextDouble() * 0.4f, ((float)rng.NextDouble() - 0.5f) * 0.8f);
                            mesh.AddCylinderOriented(rebar0, rebar1, 0.025f, 6, "Rusted_Steel");
                        }
                    }

                    if (p.EnableOvergrownIvy)
                    {
                        Vector3 weedPos = basePos + fwd * 0.9f + new Vector3(0, 0.2f, 0);
                        mesh.AddOrientedBox(weedPos, rgt, Vector3.UnitY, fwd, new Vector3(0.9f, 0.35f, 0.6f), "Foliage_Ivy");
                    }
                }

                // Terrace rubble
                if (p.EnableSetback && floorPolygons.Count > p.SetbackStartFloor)
                {
                    int terraceFloor = p.SetbackStartFloor;
                    if (terraceFloor < floorPolygons.Count && terraceFloor < floorElevations.Count)
                    {
                        var tPoly = floorPolygons[terraceFloor];
                        float tY = floorElevations[terraceFloor];
                        for (int k = 0; k < Math.Min(3, tPoly.Count); k++)
                        {
                            Vector2 pt = tPoly[k];
                            mesh.AddBox(new Vector3(pt.X, tY + 0.15f, pt.Y), new Vector3(0.5f, 0.25f, 0.5f), "Concrete_Rubble");
                            if (p.EnableOvergrownIvy)
                            {
                                mesh.AddBox(new Vector3(pt.X + 0.3f, tY + 0.18f, pt.Y), new Vector3(0.45f, 0.3f, 0.4f), "Foliage_Ivy");
                            }
                        }
                    }
                }
            }
        }

        private static Vector3 ParseHexTint(string? hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return Vector3.One;
            string s = hex.Trim().TrimStart('#');
            if (s.Length == 6 &&
                int.TryParse(s.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out int r) &&
                int.TryParse(s.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out int g) &&
                int.TryParse(s.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out int b))
            {
                return new Vector3(r / 255.0f, g / 255.0f, b / 255.0f);
            }
            return Vector3.One;
        }

        private static void GenerateDiagridOverlay(MeshData mesh, Vector3 b0, Vector3 b1, float h, Vector3 right, Vector3 forward, Vector3 up)
        {
            Vector3 pBL = b0 + forward * 0.18f;
            Vector3 pBR = b1 + forward * 0.18f;
            Vector3 pTL = b0 + new Vector3(0, h, 0) + forward * 0.18f;
            Vector3 pTR = b1 + new Vector3(0, h, 0) + forward * 0.18f;
            mesh.AddCylinderOriented(pBL, pTR, 0.08f, 6, "Trim_Metal");
            mesh.AddCylinderOriented(pBR, pTL, 0.08f, 6, "Trim_Metal");
        }

        private static void GenerateCyberpunkBayOverlay(MeshData mesh, Vector3 b0, Vector3 b1, float h, Vector3 right, Vector3 forward, Vector3 up, int floor, Random rng, MeshQualityLevel poly)
        {
            Vector3 center = (b0 + b1) * 0.5f;
            // Exposed vertical utility conduit pipes along pier edge
            Vector3 pipePos0 = b0 + right * 0.12f + forward * 0.18f;
            Vector3 pipePos1 = pipePos0 + new Vector3(0, h, 0);
            mesh.AddCylinderOriented(pipePos0, pipePos1, 0.055f, 6, "Greeble_HVAC");

            double roll = rng.NextDouble();
            if (roll < 0.30)
            {
                // Luminous Neon Vertical Holo-Banner
                Vector3 signPos = center + right * 0.6f + new Vector3(0, h * 0.5f, 0) + forward * 0.52f;
                mesh.AddOrientedBox(signPos, forward, up, right, new Vector3(0.65f, h * 0.85f, 0.08f), "Beacon_Light");
                mesh.AddOrientedBox(center + right * 0.6f + new Vector3(0, h * 0.5f, 0) + forward * 0.28f, forward, up, right, new Vector3(0.45f, 0.06f, 0.06f), "Trim_Metal");
            }
            else if (poly == MeshQualityLevel.HighPoly && roll < 0.55)
            {
                string[] greebles = { "wall_greeble_001.obj", "wall_greeble_002.obj", "wall_greeble_003.obj" };
                string gName = greebles[rng.Next(greebles.Length)];
                if (ObjModelCache.Get(gName) != null)
                {
                    mesh.AddObjInstance(gName, center + new Vector3(0, h * 0.25f, 0) + forward * 0.24f, forward, up, Vector3.One * 0.65f, "Greeble_HVAC");
                }
            }
        }

        private static void GenerateStreetscape(MeshData mesh, List<Vector2> basePolygon, BuildingParameters p, Random rng)
        {
            float swWidth = Math.Clamp(p.SidewalkWidth, 1.5f, 7.0f);
            var sidewalkPoly = Footprint.OutsetPolygon(basePolygon, swWidth);

            // 1. Concrete Sidewalk Paving & Curb Step
            mesh.AddSolidPolygonSlab(sidewalkPoly, -0.22f, 0.22f, "Sidewalk_Paving", "Ground_Plinth", "Ground_Plinth");

            if (p.PolyLevel == MeshQualityLevel.GameReady) return;

            var edges = Footprint.AnalyzeEdges(sidewalkPoly, 8.0f);
            for (int e = 0; e < edges.Count; e++)
            {
                var edge = edges[e];
                if (edge.Length < 4.0f) continue;

                Vector3 edgeDir = new Vector3(edge.Direction.X, 0, edge.Direction.Y);
                Vector3 edgeNorm = new Vector3(edge.Normal.X, 0, edge.Normal.Y);
                Vector3 up = Vector3.UnitY;

                // Place Streetlamps every ~10m along sidewalk outer curb
                int lampCount = Math.Max(1, (int)(edge.Length / 10.0f));
                for (int i = 0; i < lampCount; i++)
                {
                    float frac = (i + 0.5f) / lampCount;
                    Vector2 pt = edge.Start + (edge.End - edge.Start) * frac - edge.Normal * 0.55f;
                    Vector3 lampBase = new Vector3(pt.X, 0.0f, pt.Y);

                    // Pole & Luminaire Head
                    float poleH = 4.4f;
                    mesh.AddCylinder(lampBase, 0.09f, poleH, 8, "Trim_Metal");
                    Vector3 armEnd = lampBase + new Vector3(0, poleH, 0) - edgeNorm * 0.85f;
                    mesh.AddCylinderOriented(lampBase + new Vector3(0, poleH - 0.1f, 0), armEnd, 0.05f, 6, "Trim_Metal");
                    mesh.AddOrientedBox(armEnd - new Vector3(0, 0.06f, 0), edgeDir, up, edgeNorm, new Vector3(0.32f, 0.10f, 0.55f), "Beacon_Light");

                    // Security Bollards flanking main street front (edge 0)
                    if (e == 0 && i == 0)
                    {
                        Vector3 bPos = lampBase + edgeDir * 1.4f;
                        mesh.AddCylinder(bPos, 0.11f, 0.9f, 8, "Trim_Metal");
                        mesh.AddCylinder(bPos - edgeDir * 2.8f, 0.11f, 0.9f, 8, "Trim_Metal");
                    }

                    // Optional HighPoly street sign or guard rail
                    if (p.PolyLevel == MeshQualityLevel.HighPoly && i == 0 && rng.NextDouble() < 0.65)
                    {
                        string signObj = (e % 2 == 0) ? "street_sign_a.obj" : "street_sign_b.obj";
                        if (ObjModelCache.Get(signObj) != null)
                        {
                            mesh.AddObjInstance(signObj, lampBase + edgeDir * 1.8f, edgeNorm, up, Vector3.One * 0.9f, "Trim_Metal");
                        }
                    }
                }
            }
        }
    }
}
