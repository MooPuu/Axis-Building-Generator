using System;
using System.Collections.Generic;
using System.Numerics;

namespace AxisBuildingGenerator.Core
{
    public static class RooftopEngine
    {
        private struct Rect2D
        {
            public float MinX, MaxX, MinZ, MaxZ;
            public bool Intersects(Rect2D other)
            {
                return !(MaxX <= other.MinX || MinX >= other.MaxX || MaxZ <= other.MinZ || MinZ >= other.MaxZ);
            }
        }

        public static bool IsPointInPolygon(Vector2 pt, List<Vector2> poly)
        {
            if (poly == null || poly.Count < 3) return false;
            bool inside = false;
            int j = poly.Count - 1;
            for (int i = 0; i < poly.Count; j = i++)
            {
                if (((poly[i].Y > pt.Y) != (poly[j].Y > pt.Y)) &&
                    (pt.X < (poly[j].X - poly[i].X) * (pt.Y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        public static void GenerateRoof(MeshData mesh, List<Vector2> roofPoly, float roofY, BuildingParameters p, StylePalette style)
        {
            if (roofPoly == null || roofPoly.Count < 3) return;

            // Compute 2D bounds of roof footprint
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var pt in roofPoly)
            {
                if (pt.X < minX) minX = pt.X;
                if (pt.X > maxX) maxX = pt.X;
                if (pt.Y < minZ) minZ = pt.Y;
                if (pt.Y > maxZ) maxZ = pt.Y;
            }

            float spanX = maxX - minX;
            float spanZ = maxZ - minZ;
            Vector3 center = new Vector3((minX + maxX) * 0.5f, roofY, (minZ + maxZ) * 0.5f);

            switch (p.Roof)
            {
                case RoofType.PitchedGable:
                    GeneratePitchedGable(mesh, roofPoly, roofY, center, spanX, spanZ, p, style);
                    break;

                case RoofType.PitchedHip:
                    GeneratePitchedHip(mesh, roofPoly, roofY, center, spanX, spanZ, p, style);
                    break;

                case RoofType.MansardZinc:
                    GenerateMansardRoof(mesh, roofPoly, roofY, center, spanX, spanZ, p, style);
                    break;

                case RoofType.ArtDecoSpire:
                    GenerateArtDecoSpire(mesh, roofPoly, roofY, center, spanX, spanZ, p, style);
                    break;

                case RoofType.RooftopGarden:
                    GenerateRooftopGarden(mesh, roofPoly, roofY, center, spanX, spanZ, p, style);
                    break;

                case RoofType.HelipadSkylight:
                    GenerateHelipadSkylight(mesh, roofPoly, roofY, center, spanX, spanZ, p, style);
                    break;

                case RoofType.FlatParapet:
                default:
                    GenerateFlatParapet(mesh, roofPoly, roofY, center, p, style);
                    break;
            }

            // Post-Apocalyptic Collapsed Rooftop Ruin & Exposed Steel Breach
            if (p.Condition == BuildingCondition.PostApocalyptic && p.EnableStructuralDamage)
            {
                GenerateRooftopRuinBreach(mesh, roofPoly, roofY, center, spanX, spanZ, p, style);
            }
        }

        private static void GenerateRooftopRuinBreach(MeshData mesh, List<Vector2> roofPoly, float roofY, Vector3 center, float spanX, float spanZ, BuildingParameters p, StylePalette style)
        {
            Random rng = new Random(p.RandomSeed + 999);

            float craterRadius = Math.Min(spanX, spanZ) * 0.25f;
            craterRadius = Math.Clamp(craterRadius, 2.2f, 5.5f);
            Vector3 craterPos = center + new Vector3(spanX * 0.12f, 0, spanZ * 0.10f);

            // 1. Sunken Crater Void: Subterranean breach into floor below
            float breachDepth = 2.2f;
            Vector3 voidFloor = craterPos - new Vector3(0, breachDepth * 0.5f, 0);
            mesh.AddBox(voidFloor, new Vector3(craterRadius * 1.8f, 0.25f, craterRadius * 1.8f), "Concrete_Rubble");
            mesh.AddBox(voidFloor + new Vector3(0, breachDepth * 0.5f, 0), new Vector3(craterRadius * 1.9f, breachDepth, 0.3f), "Wall_PBR");
            mesh.AddBox(voidFloor + new Vector3(0, breachDepth * 0.5f, 0), new Vector3(0.3f, breachDepth, craterRadius * 1.9f), "Wall_PBR");

            // 2. Jagged fractured concrete slabs around perimeter of breach
            int chunkCount = 7;
            for (int i = 0; i < chunkCount; i++)
            {
                float angle = (float)(i * 2 * Math.PI / chunkCount) + (float)rng.NextDouble() * 0.4f;
                float dist = craterRadius * (0.85f + (float)rng.NextDouble() * 0.35f);
                Vector3 chunkPos = craterPos + new Vector3((float)Math.Cos(angle) * dist, 0.2f, (float)Math.Sin(angle) * dist);

                float cw = 0.8f + (float)rng.NextDouble() * 0.8f;
                float ch = 0.35f + (float)rng.NextDouble() * 0.4f;
                float cd = 0.8f + (float)rng.NextDouble() * 0.8f;

                Vector3 fwd = Vector3.Normalize(chunkPos - craterPos);
                Vector3 rgt = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, fwd));
                Vector3 tiltRgt = Vector3.Normalize(rgt + Vector3.UnitY * ((float)rng.NextDouble() * 0.5f - 0.25f));
                Vector3 tiltUp = Vector3.Normalize(Vector3.Cross(fwd, tiltRgt));

                mesh.AddOrientedBox(chunkPos, tiltRgt, tiltUp, fwd, new Vector3(cw, ch, cd), "Concrete_Rubble");
            }

            // 3. Exposed twisted structural steel I-beams & bent rebar spanning the void
            int beamCount = 3;
            for (int b = 0; b < beamCount; b++)
            {
                float bOffset = (b - 1) * (craterRadius * 0.45f);
                Vector3 beamP0 = craterPos + new Vector3(-craterRadius * 1.1f, 0.1f, bOffset);
                Vector3 beamP1 = craterPos + new Vector3(craterRadius * 1.1f, -0.6f + (float)rng.NextDouble() * 0.4f, bOffset + ((float)rng.NextDouble() - 0.5f) * 0.8f);

                mesh.AddCylinderOriented(beamP0, beamP1, 0.08f, 6, "Rusted_Steel");
                mesh.AddOrientedBox((beamP0 + beamP1) * 0.5f, Vector3.Normalize(beamP1 - beamP0), Vector3.UnitY, Vector3.UnitZ, new Vector3((beamP1 - beamP0).Length(), 0.18f, 0.12f), "Rusted_Steel");

                Vector3 rebar0 = craterPos + new Vector3(-craterRadius * 0.8f, 0.05f, bOffset + 0.3f);
                Vector3 rebar1 = craterPos + new Vector3(craterRadius * 0.7f, -0.9f, bOffset - 0.3f);
                mesh.AddCylinderOriented(rebar0, rebar1, 0.03f, 6, "Rusted_Steel");
            }

            // 4. Overgrown wild shrubs & weed trees growing directly inside the ruined breach
            if (p.EnableOvergrownIvy)
            {
                int shrubCount = 4;
                for (int s = 0; s < shrubCount; s++)
                {
                    float angle = (float)(s * 2 * Math.PI / shrubCount) + 0.3f;
                    float dist = craterRadius * 0.45f;
                    Vector3 shrubPos = craterPos + new Vector3((float)Math.Cos(angle) * dist, -0.4f, (float)Math.Sin(angle) * dist);

                    float shrubW = 1.0f + (float)rng.NextDouble() * 0.8f;
                    float shrubH = 1.2f + (float)rng.NextDouble() * 1.0f;
                    mesh.AddBox(shrubPos + new Vector3(0, shrubH * 0.5f, 0), new Vector3(shrubW, shrubH, shrubW), "Foliage_Ivy");
                    mesh.AddBox(shrubPos + new Vector3(0, shrubH * 0.8f, 0), new Vector3(shrubW * 0.7f, shrubH * 0.5f, shrubW * 0.7f), "Foliage_Ivy");
                }
            }
        }

        private static void GenerateFlatParapet(MeshData mesh, List<Vector2> roofPoly, float roofY, Vector3 center, BuildingParameters p, StylePalette style)
        {
            // 1. Watertight Roof Slab
            mesh.AddSolidPolygonSlab(roofPoly, roofY, 0.30f, "Roof_Stone", "Wall_Trim", "Wall_PBR");

            // 2. Continuous Mitered Parapet Wall
            mesh.AddExtrudedBeltcourse(roofPoly, roofY + 0.30f, p.ParapetHeight, 0.10f, "Wall_PBR");

            // 3. Projecting Coping Stone Cap on Parapet
            if (p.PolyLevel != MeshQualityLevel.GameReady)
            {
                mesh.AddExtrudedBeltcourse(roofPoly, roofY + 0.30f + p.ParapetHeight, 0.12f, 0.18f, "Wall_Trim");
                // Rooftop Mechanicals
                GenerateDetails(mesh, roofPoly, roofY + 0.30f, p, style);
            }
        }

        private static void GeneratePitchedGable(MeshData mesh, List<Vector2> roofPoly, float roofY, Vector3 center, float spanX, float spanZ, BuildingParameters p, StylePalette style)
        {
            // Base ceiling slab
            mesh.AddSolidPolygonSlab(roofPoly, roofY, 0.25f, "Roof_Stone", "Wall_Trim", "Wall_PBR");

            float pitchH = Math.Min(spanX, spanZ) * 0.40f;
            Vector3 baseCenter = new Vector3(center.X, roofY + 0.25f, center.Z);

            if (spanX >= spanZ)
            {
                mesh.AddPrismX(baseCenter, spanZ + p.RoofOverhang * 2, spanX + p.RoofOverhang * 2, pitchH, "Roof_Stone");
                // Ridge cap
                mesh.AddBox(baseCenter + new Vector3(0, pitchH + 0.06f, 0), new Vector3(spanX + p.RoofOverhang * 2 + 0.1f, 0.12f, 0.35f), "Wall_Trim");
            }
            else
            {
                mesh.AddPrismX(baseCenter, spanX + p.RoofOverhang * 2, spanZ + p.RoofOverhang * 2, pitchH, "Roof_Stone");
                mesh.AddBox(baseCenter + new Vector3(0, pitchH + 0.06f, 0), new Vector3(0.35f, 0.12f, spanZ + p.RoofOverhang * 2 + 0.1f), "Wall_Trim");
            }

            // Brick Chimney
            if (p.PolyLevel != MeshQualityLevel.GameReady)
            {
                Vector3 chimPos = baseCenter + new Vector3(spanX * 0.25f, pitchH * 0.6f, spanZ * 0.15f);
                mesh.AddBox(chimPos + new Vector3(0, 1.2f, 0), new Vector3(1.1f, 2.4f, 0.9f), "Wall_PBR");
                mesh.AddBox(chimPos + new Vector3(0, 2.45f, 0), new Vector3(1.3f, 0.15f, 1.1f), "Wall_Trim");
                mesh.AddCylinder(chimPos + new Vector3(-0.25f, 2.5f, 0), 0.15f, 0.45f, 8, "Roof_Stone");
                mesh.AddCylinder(chimPos + new Vector3( 0.25f, 2.5f, 0), 0.15f, 0.45f, 8, "Roof_Stone");
            }
        }

        private static void GeneratePitchedHip(MeshData mesh, List<Vector2> roofPoly, float roofY, Vector3 center, float spanX, float spanZ, BuildingParameters p, StylePalette style)
        {
            mesh.AddSolidPolygonSlab(roofPoly, roofY, 0.25f, "Roof_Stone", "Wall_Trim", "Wall_PBR");
            float pitchH = Math.Min(spanX, spanZ) * 0.38f;
            Vector3 baseCenter = new Vector3(center.X, roofY + 0.25f, center.Z);

            mesh.AddPyramid(baseCenter, spanX + p.RoofOverhang * 2, spanZ + p.RoofOverhang * 2, pitchH, "Roof_Stone");

            // Perimeter Gutters
            mesh.AddExtrudedBeltcourse(roofPoly, roofY + 0.25f, 0.15f, 0.22f, "Trim_Metal");
        }

        private static void GenerateMansardRoof(MeshData mesh, List<Vector2> roofPoly, float roofY, Vector3 center, float spanX, float spanZ, BuildingParameters p, StylePalette style)
        {
            // Base roof slab
            mesh.AddSolidPolygonSlab(roofPoly, roofY, 0.25f, "Roof_Stone", "Wall_Trim", "Wall_PBR");

            float mansardH = 3.2f;
            float insetDist = Math.Min(spanX, spanZ) * 0.18f;
            var upperDeckPoly = Footprint.InsetPolygon(roofPoly, insetDist);
            float topY = roofY + 0.25f + mansardH;

            // 1. Steep Zinc Mansard Perimeter Slope
            int n = roofPoly.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 b0 = roofPoly[i];
                Vector2 b1 = roofPoly[(i + 1) % n];
                Vector2 t0 = upperDeckPoly[i];
                Vector2 t1 = upperDeckPoly[(i + 1) % n];

                Vector3 vB0 = new Vector3(b0.X, roofY + 0.25f, b0.Y);
                Vector3 vB1 = new Vector3(b1.X, roofY + 0.25f, b1.Y);
                Vector3 vT1 = new Vector3(t1.X, topY, t1.Y);
                Vector3 vT0 = new Vector3(t0.X, topY, t0.Y);

                float edgeLen = (b1 - b0).Length();
                Vector2 uv0 = new Vector2(0, 0);
                Vector2 uv1 = new Vector2(edgeLen * 0.5f, 0);
                Vector2 uv2 = new Vector2(edgeLen * 0.5f, mansardH * 0.5f);
                Vector2 uv3 = new Vector2(0, mansardH * 0.5f);

                mesh.AddQuad(vB0, vB1, vT1, vT0, uv0, uv1, uv2, uv3, "Roof_Stone");

                // Dormer Windows along major edges
                if (p.PolyLevel != MeshQualityLevel.GameReady && edgeLen > 5.0f)
                {
                    int dormerCount = Math.Max(1, (int)(edgeLen / 4.0f));
                    Vector3 edgeDir = Vector3.Normalize(vB1 - vB0);
                    Vector3 norm = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, edgeDir));

                    for (int d = 1; d <= dormerCount; d++)
                    {
                        float frac = (float)d / (dormerCount + 1);
                        Vector3 dormerPos = Vector3.Lerp(vB0, vB1, frac) + new Vector3(0, mansardH * 0.35f, 0) + norm * 0.2f;

                        // Dormer body
                        mesh.AddOrientedBox(dormerPos, edgeDir, Vector3.UnitY, norm, new Vector3(1.3f, 1.8f, 1.0f), "Wall_Trim");
                        // Dormer glass
                        mesh.AddOrientedBox(dormerPos + norm * 0.42f, edgeDir, Vector3.UnitY, norm, new Vector3(0.9f, 1.3f, 0.05f), "Window_Glass");
                        // Arched / Pediment Roof
                        mesh.AddOrientedBox(dormerPos + new Vector3(0, 1.0f, 0), edgeDir, Vector3.UnitY, norm, new Vector3(1.5f, 0.25f, 1.2f), "Roof_Stone");
                    }
                }
            }

            // 2. Upper Flat Zinc Deck
            mesh.AddSolidPolygonSlab(upperDeckPoly, topY, 0.25f, "Roof_Stone", "Wall_Trim", "Wall_PBR");

            // 3. Wrought-Iron Roof Cresting Filigree along Upper Ridge
            if (p.PolyLevel != MeshQualityLevel.GameReady)
            {
                for (int i = 0; i < upperDeckPoly.Count; i++)
                {
                    Vector2 p0 = upperDeckPoly[i];
                    Vector2 p1 = upperDeckPoly[(i + 1) % upperDeckPoly.Count];
                    Vector3 v0 = new Vector3(p0.X, topY + 0.25f, p0.Y);
                    Vector3 v1 = new Vector3(p1.X, topY + 0.25f, p1.Y);
                    Vector3 dir = Vector3.Normalize(v1 - v0);
                    Vector3 norm = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir));
                    float len = (v1 - v0).Length();

                    mesh.AddOrientedBox((v0 + v1) * 0.5f + new Vector3(0, 0.35f, 0), dir, Vector3.UnitY, norm, new Vector3(len, 0.7f, 0.04f), "Trim_Metal");
                }
            }
        }

        private static void GenerateArtDecoSpire(MeshData mesh, List<Vector2> roofPoly, float roofY, Vector3 center, float spanX, float spanZ, BuildingParameters p, StylePalette style)
        {
            // Base roof slab
            mesh.AddSolidPolygonSlab(roofPoly, roofY, 0.3f, "Roof_Stone", "Wall_Trim", "Wall_PBR");

            // Tier 1 Setback
            float tier1H = 3.0f;
            var t1Poly = Footprint.InsetPolygon(roofPoly, 1.8f);
            mesh.AddSolidPolygonSlab(t1Poly, roofY + 0.3f, tier1H, "Wall_Trim", "Wall_PBR", "Wall_Trim");
            mesh.AddExtrudedBeltcourse(t1Poly, roofY + 0.3f + tier1H, 0.25f, 0.25f, "Trim_Metal");

            // Tier 2 Setback
            float tier2H = 2.8f;
            var t2Poly = Footprint.InsetPolygon(t1Poly, 1.8f);
            mesh.AddSolidPolygonSlab(t2Poly, roofY + 0.3f + tier1H + 0.25f, tier2H, "Wall_Trim", "Wall_PBR", "Wall_Trim");
            mesh.AddExtrudedBeltcourse(t2Poly, roofY + 0.3f + tier1H + 0.25f + tier2H, 0.25f, 0.25f, "Trim_Metal");

            // Tier 3 Setback
            float tier3H = 2.4f;
            var t3Poly = Footprint.InsetPolygon(t2Poly, 1.8f);
            float spireBaseY = roofY + 0.3f + tier1H + tier2H + tier3H + 0.5f;
            mesh.AddSolidPolygonSlab(t3Poly, spireBaseY - tier3H, tier3H, "Trim_Metal", "Wall_Trim", "Trim_Metal");

            // Stainless Steel Pyramid & Spire Needle
            float pyramidH = 5.0f;
            mesh.AddPyramid(new Vector3(center.X, spireBaseY, center.Z), 4.5f, 4.5f, pyramidH, "Trim_Metal");

            // Spire Mast
            float mastH = 10.0f;
            Vector3 mastBase = new Vector3(center.X, spireBaseY + pyramidH, center.Z);
            mesh.AddCylinder(mastBase, 0.25f, mastH * 0.6f, 8, "Trim_Metal");
            mesh.AddCylinder(mastBase + new Vector3(0, mastH * 0.6f, 0), 0.12f, mastH * 0.4f, 6, "Trim_Metal");

            // Illuminated Aviation Warning Beacon
            mesh.AddBox(mastBase + new Vector3(0, mastH + 0.15f, 0), new Vector3(0.45f, 0.45f, 0.45f), "Beacon_Light");
        }

        private static void GenerateRooftopGarden(MeshData mesh, List<Vector2> roofPoly, float roofY, Vector3 center, float spanX, float spanZ, BuildingParameters p, StylePalette style)
        {
            // 1. Deck Floor with Wood Planks
            mesh.AddSolidPolygonSlab(roofPoly, roofY, 0.3f, "Wall_PBR", "Wall_Trim", "Wall_PBR");

            // 2. Perimeter Glass Windbreak Balustrade
            for (int i = 0; i < roofPoly.Count; i++)
            {
                Vector2 p0 = roofPoly[i];
                Vector2 p1 = roofPoly[(i + 1) % roofPoly.Count];
                Vector3 v0 = new Vector3(p0.X, roofY + 0.3f, p0.Y);
                Vector3 v1 = new Vector3(p1.X, roofY + 0.3f, p1.Y);
                Vector3 dir = Vector3.Normalize(v1 - v0);
                Vector3 norm = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir));
                float len = (v1 - v0).Length();

                mesh.AddOrientedBox((v0 + v1) * 0.5f + new Vector3(0, 0.65f, 0), dir, Vector3.UnitY, norm, new Vector3(len, 1.3f, 0.05f), "Window_Glass");
                mesh.AddOrientedBox((v0 + v1) * 0.5f + new Vector3(0, 1.32f, 0), dir, Vector3.UnitY, norm, new Vector3(len, 0.06f, 0.08f), "Trim_Metal");
            }

            // 3. Timber Pergola Structure
            Vector3 pergCenter = new Vector3(center.X, roofY + 0.3f, center.Z);
            float pergW = Math.Min(spanX * 0.55f, 8.0f);
            float pergD = Math.Min(spanZ * 0.55f, 6.0f);
            float pergH = 2.8f;

            // 4 Corner Posts
            float hpW = pergW * 0.5f;
            float hpD = pergD * 0.5f;
            mesh.AddBox(pergCenter + new Vector3(-hpW, pergH * 0.5f, -hpD), new Vector3(0.25f, pergH, 0.25f), "Wall_Trim");
            mesh.AddBox(pergCenter + new Vector3( hpW, pergH * 0.5f, -hpD), new Vector3(0.25f, pergH, 0.25f), "Wall_Trim");
            mesh.AddBox(pergCenter + new Vector3( hpW, pergH * 0.5f,  hpD), new Vector3(0.25f, pergH, 0.25f), "Wall_Trim");
            mesh.AddBox(pergCenter + new Vector3(-hpW, pergH * 0.5f,  hpD), new Vector3(0.25f, pergH, 0.25f), "Wall_Trim");

            // Open Trellis Slats
            for (int s = 0; s < 7; s++)
            {
                float frac = (float)s / 6;
                float z = -hpD + frac * pergD;
                mesh.AddBox(pergCenter + new Vector3(0, pergH + 0.1f, z), new Vector3(pergW + 0.6f, 0.15f, 0.12f), "Wall_Trim");
            }

            // 4. Raised Planter Boxes with Greenery Hedges
            Vector3 planter1 = pergCenter + new Vector3(-hpW - 1.5f, 0.45f, 0);
            Vector3 planter2 = pergCenter + new Vector3( hpW + 1.5f, 0.45f, 0);
            mesh.AddBox(planter1, new Vector3(1.2f, 0.9f, pergD), "Roof_Stone");
            mesh.AddBox(planter1 + new Vector3(0, 0.65f, 0), new Vector3(1.0f, 0.5f, pergD - 0.2f), "Ground_Plinth"); // Foliage hedge

            mesh.AddBox(planter2, new Vector3(1.2f, 0.9f, pergD), "Roof_Stone");
            mesh.AddBox(planter2 + new Vector3(0, 0.65f, 0), new Vector3(1.0f, 0.5f, pergD - 0.2f), "Ground_Plinth");
        }

        private static void GenerateHelipadSkylight(MeshData mesh, List<Vector2> roofPoly, float roofY, Vector3 center, float spanX, float spanZ, BuildingParameters p, StylePalette style)
        {
            // Base roof slab & parapet
            mesh.AddSolidPolygonSlab(roofPoly, roofY, 0.3f, "Roof_Stone", "Wall_Trim", "Wall_PBR");
            mesh.AddExtrudedBeltcourse(roofPoly, roofY + 0.3f, 1.0f, 0.1f, "Wall_PBR");

            // 1. Pyramidal Glass Skylight Atrium
            Vector3 skylightCenter = new Vector3(center.X - spanX * 0.22f, roofY + 0.3f, center.Z);
            float skySize = Math.Min(spanX, spanZ) * 0.35f;
            float skyH = 2.2f;
            mesh.AddBox(skylightCenter + new Vector3(0, 0.3f, 0), new Vector3(skySize + 0.4f, 0.6f, skySize + 0.4f), "Trim_Metal");
            mesh.AddPyramid(skylightCenter + new Vector3(0, 0.6f, 0), skySize, skySize, skyH, "Window_Glass");
            mesh.AddBox(skylightCenter + new Vector3(0, 0.6f + skyH, 0), new Vector3(0.2f, 0.2f, 0.2f), "Trim_Metal");

            // 2. Elevated Octagonal Helipad Platform
            Vector3 heliCenter = new Vector3(center.X + spanX * 0.20f, roofY + 0.3f, center.Z);
            float heliRadius = Math.Min(spanX, spanZ) * 0.25f;
            float padH = 1.4f;

            // Support Stanchions
            mesh.AddCylinder(heliCenter, heliRadius * 0.8f, padH, 8, "Trim_Metal");

            // Octagonal Deck
            float step = (float)(Math.PI * 2.0 / 8);
            var octPts = new List<Vector2>();
            for (int i = 0; i < 8; i++)
            {
                float a = i * step + (float)Math.PI / 8;
                octPts.Add(new Vector2(heliCenter.X + (float)Math.Cos(a) * heliRadius, heliCenter.Z + (float)Math.Sin(a) * heliRadius));
            }
            mesh.AddSolidPolygonSlab(octPts, roofY + 0.3f + padH, 0.35f, "Trim_Metal", "Trim_Metal", "Trim_Metal");

            // Painted Yellow 'H' Marking on Platform
            Vector3 hCenter = new Vector3(heliCenter.X, roofY + 0.3f + padH + 0.37f, heliCenter.Z);
            float hSize = heliRadius * 0.55f;
            mesh.AddBox(hCenter - new Vector3(hSize * 0.35f, 0, 0), new Vector3(0.35f, 0.02f, hSize), "Beacon_Light");
            mesh.AddBox(hCenter + new Vector3(hSize * 0.35f, 0, 0), new Vector3(0.35f, 0.02f, hSize), "Beacon_Light");
            mesh.AddBox(hCenter, new Vector3(hSize * 0.7f, 0.02f, 0.35f), "Beacon_Light");

            // Boundary Perimeter Lights
            for (int i = 0; i < 8; i++)
            {
                Vector2 pt = octPts[i];
                mesh.AddBox(new Vector3(pt.X, roofY + 0.3f + padH + 0.45f, pt.Y), new Vector3(0.18f, 0.18f, 0.18f), "Beacon_Light");
            }
        }

        public static void GenerateDetails(MeshData mesh, List<Vector2> roofPoly, float roofY, BuildingParameters p, StylePalette style)
        {
            if (p.RooftopDetailDensity <= 0.01f || roofPoly == null || roofPoly.Count < 3)
                return;

            Random rng = new Random(p.RandomSeed + 9999);
            var occupied = new List<Rect2D>();

            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var pt in roofPoly)
            {
                if (pt.X < minX) minX = pt.X;
                if (pt.X > maxX) maxX = pt.X;
                if (pt.Y < minZ) minZ = pt.Y;
                if (pt.Y > maxZ) maxZ = pt.Y;
            }

            float margin = 2.2f;
            float spanX = (maxX - minX) - (margin * 2.0f);
            float spanZ = (maxZ - minZ) - (margin * 2.0f);

            if (spanX < 3.0f || spanZ < 3.0f)
                return;

            Vector2 center = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);

            // 1. Elevator Housing / Stairwell Access Kiosk
            Vector2 kioskSize = new Vector2(4.2f, 3.2f);
            float kioskH = 2.8f;
            Vector2 kioskPos = center;

            if (!IsPointInPolygon(kioskPos, roofPoly))
            {
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    Vector2 testPos = new Vector2(minX + margin + (float)rng.NextDouble() * spanX, minZ + margin + (float)rng.NextDouble() * spanZ);
                    if (IsPointInPolygon(testPos, roofPoly))
                    {
                        kioskPos = testPos;
                        break;
                    }
                }
            }

            if (IsPointInPolygon(kioskPos, roofPoly))
            {
                Rect2D kioskRect = new Rect2D
                {
                    MinX = kioskPos.X - kioskSize.X * 0.5f - 0.5f,
                    MaxX = kioskPos.X + kioskSize.X * 0.5f + 0.5f,
                    MinZ = kioskPos.Y - kioskSize.Y * 0.5f - 0.5f,
                    MaxZ = kioskPos.Y + kioskSize.Y * 0.5f + 0.5f
                };
                occupied.Add(kioskRect);

                if (p.PolyLevel == MeshQualityLevel.HighPoly && ObjModelCache.Get("Roof_door.obj") != null && rng.NextDouble() > 0.5)
                {
                    mesh.AddObjInstance("Roof_door.obj", new Vector3(kioskPos.X, roofY, kioskPos.Y), Vector3.UnitZ, Vector3.UnitY, Vector3.One * 1.15f, "Rooftop_Structure");
                }
                else
                {
                    mesh.AddBox(new Vector3(kioskPos.X, roofY + kioskH * 0.5f, kioskPos.Y), new Vector3(kioskSize.X, kioskH, kioskSize.Y), "Rooftop_Structure");
                    mesh.AddBox(new Vector3(kioskPos.X, roofY + kioskH + 0.08f, kioskPos.Y), new Vector3(kioskSize.X + 0.3f, 0.16f, kioskSize.Y + 0.3f), "Trim_Metal");
                    mesh.AddBox(new Vector3(kioskPos.X, roofY + 1.1f, kioskPos.Y + kioskSize.Y * 0.5f + 0.05f), new Vector3(1.1f, 2.1f, 0.1f), "Trim_Metal");
                }
            }

            // 2. HVAC Chiller Units & Rooftop Vents
            int hvacCount = (int)Math.Round(p.RooftopDetailDensity * (spanX * spanZ / 90.0f));
            hvacCount = Math.Clamp(hvacCount, 1, 4);

            for (int i = 0; i < hvacCount; i++)
            {
                Vector2 hvacSize = new Vector2(2.4f + (float)rng.NextDouble() * 1.0f, 1.8f + (float)rng.NextDouble() * 0.6f);
                float hvacH = 1.5f + (float)rng.NextDouble() * 0.5f;

                for (int attempt = 0; attempt < 35; attempt++)
                {
                    float rx = minX + margin + (float)rng.NextDouble() * spanX;
                    float rz = minZ + margin + (float)rng.NextDouble() * spanZ;
                    Vector2 pt = new Vector2(rx, rz);

                    if (!IsPointInPolygon(pt, roofPoly)) continue;

                    Rect2D testRect = new Rect2D
                    {
                        MinX = rx - hvacSize.X * 0.5f - 0.6f,
                        MaxX = rx + hvacSize.X * 0.5f + 0.6f,
                        MinZ = rz - hvacSize.Y * 0.5f - 0.6f,
                        MaxZ = rz + hvacSize.Y * 0.5f + 0.6f
                    };

                    bool collides = false;
                    foreach (var occ in occupied)
                    {
                        if (occ.Intersects(testRect)) { collides = true; break; }
                    }

                    if (!collides)
                    {
                        occupied.Add(testRect);
                        // Try placing authentic modular rooftop unit for HighPoly
                        string[] roofProps = { "kitbash_roof_vent_01.obj", "kitbash_exhauster_01.obj", "kitbash_chimney_01.obj", "small_chimney_round.obj", "module_roof_01.obj", "module_roof_05.obj" };
                        string pickedProp = roofProps[rng.Next(roofProps.Length)];
                        var cached = ObjModelCache.Get(pickedProp);

                        if (p.PolyLevel == MeshQualityLevel.HighPoly && cached != null)
                        {
                            mesh.AddObjInstance(pickedProp, new Vector3(rx, roofY, rz), Vector3.UnitZ, Vector3.UnitY, Vector3.One, "Greeble_HVAC");
                        }
                        else
                        {
                            mesh.AddBox(new Vector3(rx, roofY + hvacH * 0.5f, rz), new Vector3(hvacSize.X, hvacH, hvacSize.Y), "Greeble_HVAC");
                            mesh.AddCylinder(new Vector3(rx, roofY + hvacH, rz), 0.55f, 0.22f, 10, "Trim_Metal");
                            mesh.AddBox(new Vector3(rx, roofY + 0.1f, rz - hvacSize.Y * 0.4f), new Vector3(hvacSize.X * 1.05f, 0.18f, 0.18f), "Trim_Metal");
                            mesh.AddBox(new Vector3(rx, roofY + 0.1f, rz + hvacSize.Y * 0.4f), new Vector3(hvacSize.X * 1.05f, 0.18f, 0.18f), "Trim_Metal");
                        }
                        break;
                    }
                }
            }

            // 3. Telecommunication Antennas & Lightning Rods
            int antennaCount = (int)Math.Round(p.RooftopDetailDensity * 2.0f);
            antennaCount = Math.Clamp(antennaCount, 1, 2);

            for (int i = 0; i < antennaCount; i++)
            {
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    float rx = minX + margin + (float)rng.NextDouble() * spanX;
                    float rz = minZ + margin + (float)rng.NextDouble() * spanZ;
                    Vector2 pt = new Vector2(rx, rz);

                    if (!IsPointInPolygon(pt, roofPoly)) continue;

                    Rect2D testRect = new Rect2D
                    {
                        MinX = rx - 0.8f, MaxX = rx + 0.8f,
                        MinZ = rz - 0.8f, MaxZ = rz + 0.8f
                    };

                    bool collides = false;
                    foreach (var occ in occupied)
                    {
                        if (occ.Intersects(testRect)) { collides = true; break; }
                    }

                    if (!collides)
                    {
                        occupied.Add(testRect);
                        var antMesh = ObjModelCache.Get("kitbash_antenna_01.obj");
                        if (antMesh != null && i == 0)
                        {
                            mesh.AddObjInstance("kitbash_antenna_01.obj", new Vector3(rx, roofY, rz), Vector3.UnitZ, Vector3.UnitY, Vector3.One * 0.95f, "Trim_Metal");
                            mesh.AddBox(new Vector3(rx, roofY + 5.0f, rz), new Vector3(0.2f, 0.2f, 0.2f), "Beacon_Light");
                        }
                        else
                        {
                            float mastH = 4.2f + (float)rng.NextDouble() * 3.0f;
                            mesh.AddCylinder(new Vector3(rx, roofY, rz), 0.1f, mastH, 8, "Trim_Metal");
                            mesh.AddBox(new Vector3(rx, roofY + mastH * 0.75f, rz), new Vector3(1.2f, 0.08f, 0.08f), "Trim_Metal");
                            mesh.AddBox(new Vector3(rx, roofY + mastH * 0.9f, rz), new Vector3(0.8f, 0.08f, 0.08f), "Trim_Metal");
                            mesh.AddBox(new Vector3(rx, roofY + mastH + 0.1f, rz), new Vector3(0.18f, 0.18f, 0.18f), "Beacon_Light");
                        }
                        break;
                    }
                }
            }
        }
    }
}
