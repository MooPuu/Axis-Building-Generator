using System;
using System.Collections.Generic;
using System.Numerics;

namespace AxisBuildingGenerator.Core
{
    public class SubMeshGroup
    {
        public string MaterialName { get; set; } = "Default";
        public List<int> Indices { get; set; } = new List<int>();
    }

    public class MaterialDefinition
    {
        public string Name { get; set; } = "Default";
        public Vector3 DiffuseColor { get; set; } = new Vector3(0.8f, 0.8f, 0.8f);
        public float Roughness { get; set; } = 0.5f;
        public float Metallic { get; set; } = 0.0f;
        public Vector3 EmissionColor { get; set; } = Vector3.Zero;
        public bool IsWindow { get; set; } = false;
    }

    public class MeshData
    {
        public List<Vector3> Vertices { get; set; } = new List<Vector3>();
        public List<Vector3> Normals { get; set; } = new List<Vector3>();
        public List<Vector2> UVs { get; set; } = new List<Vector2>();
        public Dictionary<string, SubMeshGroup> SubMeshes { get; set; } = new Dictionary<string, SubMeshGroup>();
        public Dictionary<string, MaterialDefinition> Materials { get; set; } = new Dictionary<string, MaterialDefinition>();

        public void EnsureMaterial(string matName, Vector3 color, float roughness = 0.5f, float metallic = 0.0f, Vector3? emission = null, bool isWindow = false)
        {
            if (!Materials.ContainsKey(matName))
            {
                Materials[matName] = new MaterialDefinition
                {
                    Name = matName,
                    DiffuseColor = color,
                    Roughness = roughness,
                    Metallic = metallic,
                    EmissionColor = emission ?? Vector3.Zero,
                    IsWindow = isWindow
                };
            }
            if (!SubMeshes.ContainsKey(matName))
            {
                SubMeshes[matName] = new SubMeshGroup { MaterialName = matName };
            }
        }

        public void AddTriangle(Vector3 p0, Vector3 p1, Vector3 p2, Vector2 uv0, Vector2 uv1, Vector2 uv2, string materialName)
        {
            if (!SubMeshes.ContainsKey(materialName))
            {
                SubMeshes[materialName] = new SubMeshGroup { MaterialName = materialName };
            }

            Vector3 v01 = p1 - p0;
            Vector3 v02 = p2 - p0;
            Vector3 normal = Vector3.Cross(v01, v02);
            normal = (normal.LengthSquared() > 1e-6f) ? Vector3.Normalize(normal) : Vector3.UnitY;

            int baseIdx = Vertices.Count;
            Vertices.Add(p0);
            Vertices.Add(p1);
            Vertices.Add(p2);

            Normals.Add(normal);
            Normals.Add(normal);
            Normals.Add(normal);

            UVs.Add(uv0);
            UVs.Add(uv1);
            UVs.Add(uv2);

            var group = SubMeshes[materialName];
            group.Indices.Add(baseIdx + 0);
            group.Indices.Add(baseIdx + 1);
            group.Indices.Add(baseIdx + 2);
        }

        public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, 
                            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, 
                            string materialName)
        {
            if (!SubMeshes.ContainsKey(materialName))
            {
                SubMeshes[materialName] = new SubMeshGroup { MaterialName = materialName };
            }

            Vector3 v01 = p1 - p0;
            Vector3 v02 = p2 - p0;
            Vector3 normal = Vector3.Cross(v01, v02);
            normal = (normal.LengthSquared() > 1e-6f) ? Vector3.Normalize(normal) : Vector3.UnitY;

            int baseIdx = Vertices.Count;
            Vertices.Add(p0);
            Vertices.Add(p1);
            Vertices.Add(p2);
            Vertices.Add(p3);

            Normals.Add(normal);
            Normals.Add(normal);
            Normals.Add(normal);
            Normals.Add(normal);

            UVs.Add(uv0);
            UVs.Add(uv1);
            UVs.Add(uv2);
            UVs.Add(uv3);

            var group = SubMeshes[materialName];
            group.Indices.Add(baseIdx + 0);
            group.Indices.Add(baseIdx + 1);
            group.Indices.Add(baseIdx + 2);

            group.Indices.Add(baseIdx + 0);
            group.Indices.Add(baseIdx + 2);
            group.Indices.Add(baseIdx + 3);
        }

        // Add Box oriented along arbitrary (right, up, forward) basis vectors
        public void AddOrientedBox(Vector3 center, Vector3 right, Vector3 up, Vector3 forward, Vector3 size, string materialName)
        {
            Vector3 rx = right * (size.X * 0.5f);
            Vector3 ry = up * (size.Y * 0.5f);
            Vector3 rz = forward * (size.Z * 0.5f);

            // 8 corners
            Vector3 c000 = center - rx - ry - rz;
            Vector3 c100 = center + rx - ry - rz;
            Vector3 c110 = center + rx + ry - rz;
            Vector3 c010 = center - rx + ry - rz;

            Vector3 c001 = center - rx - ry + rz;
            Vector3 c101 = center + rx - ry + rz;
            Vector3 c111 = center + rx + ry + rz;
            Vector3 c011 = center - rx + ry + rz;

            float uvScale = 0.5f; // 1 texture tile per 2 meters

            // UVs for Front & Back (size.X x size.Y)
            Vector2 uvFb0 = new Vector2(0, 0);
            Vector2 uvFb1 = new Vector2(size.X * uvScale, 0);
            Vector2 uvFb2 = new Vector2(size.X * uvScale, size.Y * uvScale);
            Vector2 uvFb3 = new Vector2(0, size.Y * uvScale);

            // UVs for Left & Right (size.Z x size.Y)
            Vector2 uvLr0 = new Vector2(0, 0);
            Vector2 uvLr1 = new Vector2(size.Z * uvScale, 0);
            Vector2 uvLr2 = new Vector2(size.Z * uvScale, size.Y * uvScale);
            Vector2 uvLr3 = new Vector2(0, size.Y * uvScale);

            // UVs for Top & Bottom (size.X x size.Z)
            Vector2 uvTb0 = new Vector2(0, 0);
            Vector2 uvTb1 = new Vector2(size.X * uvScale, 0);
            Vector2 uvTb2 = new Vector2(size.X * uvScale, size.Z * uvScale);
            Vector2 uvTb3 = new Vector2(0, size.Z * uvScale);

            // Front (+forward)
            AddQuad(c001, c101, c111, c011, uvFb0, uvFb1, uvFb2, uvFb3, materialName);
            // Back (-forward)
            AddQuad(c100, c000, c010, c110, uvFb0, uvFb1, uvFb2, uvFb3, materialName);
            // Left (-right)
            AddQuad(c000, c001, c011, c010, uvLr0, uvLr1, uvLr2, uvLr3, materialName);
            // Right (+right)
            AddQuad(c101, c100, c110, c111, uvLr0, uvLr1, uvLr2, uvLr3, materialName);
            // Top (+up)
            AddQuad(c011, c111, c110, c010, uvTb0, uvTb1, uvTb2, uvTb3, materialName);
            // Bottom (-up)
            AddQuad(c000, c100, c101, c001, uvTb0, uvTb1, uvTb2, uvTb3, materialName);
        }

        public void AddBox(Vector3 center, Vector3 size, string materialName)
        {
            AddOrientedBox(center, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, size, materialName);
        }

        // Add Solid Watertight Polygon Floor/Roof Slab for ANY arbitrary 2D polygon (concave & convex)
        public void AddSolidPolygonSlab(List<Vector2> polygon, float y, float thickness, string topMat, string sideMat, string bottomMat)
        {
            if (polygon == null || polygon.Count < 3) return;

            var triIndices = Footprint.TriangulatePolygon(polygon);
            float topY = y + thickness;

            // 1. Top Surface
            for (int i = 0; i < triIndices.Count; i += 3)
            {
                Vector2 p0 = polygon[triIndices[i]];
                Vector2 p1 = polygon[triIndices[i + 1]];
                Vector2 p2 = polygon[triIndices[i + 2]];

                Vector3 v0 = new Vector3(p0.X, topY, p0.Y);
                Vector3 v1 = new Vector3(p1.X, topY, p1.Y);
                Vector3 v2 = new Vector3(p2.X, topY, p2.Y);

                Vector2 uv0 = p0 * 0.1f;
                Vector2 uv1 = p1 * 0.1f;
                Vector2 uv2 = p2 * 0.1f;

                AddTriangle(v0, v1, v2, uv0, uv1, uv2, topMat);
            }

            // 2. Bottom Surface (Reversed winding)
            for (int i = 0; i < triIndices.Count; i += 3)
            {
                Vector2 p0 = polygon[triIndices[i]];
                Vector2 p1 = polygon[triIndices[i + 2]]; // Swap 1 and 2 for bottom
                Vector2 p2 = polygon[triIndices[i + 1]];

                Vector3 v0 = new Vector3(p0.X, y, p0.Y);
                Vector3 v1 = new Vector3(p1.X, y, p1.Y);
                Vector3 v2 = new Vector3(p2.X, y, p2.Y);

                Vector2 uv0 = p0 * 0.1f;
                Vector2 uv1 = p1 * 0.1f;
                Vector2 uv2 = p2 * 0.1f;

                AddTriangle(v0, v1, v2, uv0, uv1, uv2, bottomMat);
            }

            // 3. Perimeter Side Quads
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 p0 = polygon[i];
                Vector2 p1 = polygon[(i + 1) % polygon.Count];

                Vector3 b0 = new Vector3(p0.X, y, p0.Y);
                Vector3 b1 = new Vector3(p1.X, y, p1.Y);
                Vector3 t1 = new Vector3(p1.X, topY, p1.Y);
                Vector3 t0 = new Vector3(p0.X, topY, p0.Y);

                float len = (p1 - p0).Length();
                Vector2 uv0 = new Vector2(0, 0);
                Vector2 uv1 = new Vector2(len * 0.5f, 0);
                Vector2 uv2 = new Vector2(len * 0.5f, thickness * 0.5f);
                Vector2 uv3 = new Vector2(0, thickness * 0.5f);

                AddQuad(b0, b1, t1, t0, uv0, uv1, uv2, uv3, sideMat);
            }
        }

        public void AddPrismX(Vector3 baseCenter, float width, float length, float height, string materialName)
        {
            float hw = width * 0.5f;
            float hl = length * 0.5f;

            Vector3 b0 = baseCenter + new Vector3(-hl, 0, -hw);
            Vector3 b1 = baseCenter + new Vector3( hl, 0, -hw);
            Vector3 b2 = baseCenter + new Vector3( hl, 0,  hw);
            Vector3 b3 = baseCenter + new Vector3(-hl, 0,  hw);

            Vector3 r0 = baseCenter + new Vector3(-hl, height, 0);
            Vector3 r1 = baseCenter + new Vector3( hl, height, 0);

            Vector2 uv0 = new Vector2(0, 0);
            Vector2 uv1 = new Vector2(1, 0);
            Vector2 uv2 = new Vector2(1, 1);
            Vector2 uv3 = new Vector2(0, 1);

            AddQuad(b3, b2, r1, r0, uv0, uv1, uv2, uv3, materialName);
            AddQuad(b1, b0, r0, r1, uv0, uv1, uv2, uv3, materialName);
            AddTriangle(b0, b3, r0, uv0, uv1, uv2, materialName);
            AddTriangle(b2, b1, r1, uv0, uv1, uv2, materialName);
        }

        public void AddCylinder(Vector3 baseCenter, float radius, float height, int segments, string materialName)
        {
            float step = (float)(Math.PI * 2.0 / segments);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;

                float x0 = (float)Math.Cos(a0) * radius;
                float z0 = (float)Math.Sin(a0) * radius;
                float x1 = (float)Math.Cos(a1) * radius;
                float z1 = (float)Math.Sin(a1) * radius;

                Vector3 p0 = baseCenter + new Vector3(x0, 0, z0);
                Vector3 p1 = baseCenter + new Vector3(x1, 0, z1);
                Vector3 p2 = baseCenter + new Vector3(x1, height, z1);
                Vector3 p3 = baseCenter + new Vector3(x0, height, z0);

                Vector2 uv0 = new Vector2((float)i / segments, 0);
                Vector2 uv1 = new Vector2((float)(i + 1) / segments, 0);
                Vector2 uv2 = new Vector2((float)(i + 1) / segments, 1);
                Vector2 uv3 = new Vector2((float)i / segments, 1);

                AddQuad(p0, p1, p2, p3, uv0, uv1, uv2, uv3, materialName);
            }
        }

        public void AddCylinderOriented(Vector3 p0, Vector3 p1, float radius, int segments, string mat)
        {
            Vector3 axis = p1 - p0;
            float len = axis.Length();
            if (len < 1e-4f) return;
            Vector3 up = Vector3.Normalize(axis);
            Vector3 right = Math.Abs(up.Y) < 0.9f ? Vector3.Normalize(Vector3.Cross(up, Vector3.UnitY)) : Vector3.Normalize(Vector3.Cross(up, Vector3.UnitZ));
            Vector3 forward = Vector3.Normalize(Vector3.Cross(right, up));

            float step = (float)(Math.PI * 2.0 / segments);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;

                Vector3 r0 = (right * (float)Math.Cos(a0) + forward * (float)Math.Sin(a0)) * radius;
                Vector3 r1 = (right * (float)Math.Cos(a1) + forward * (float)Math.Sin(a1)) * radius;

                Vector3 v0 = p0 + r0;
                Vector3 v1 = p0 + r1;
                Vector3 v2 = p1 + r1;
                Vector3 v3 = p1 + r0;

                Vector2 uv0 = new Vector2((float)i / segments, 0);
                Vector2 uv1 = new Vector2((float)(i + 1) / segments, 0);
                Vector2 uv2 = new Vector2((float)(i + 1) / segments, len * 0.5f);
                Vector2 uv3 = new Vector2((float)i / segments, len * 0.5f);

                AddQuad(v0, v1, v2, v3, uv0, uv1, uv2, uv3, mat);
            }
        }

        public void AddPyramid(Vector3 baseCenter, float width, float length, float height, string mat)
        {
            float hw = width * 0.5f;
            float hl = length * 0.5f;
            Vector3 apex = baseCenter + new Vector3(0, height, 0);
            Vector3 b0 = baseCenter + new Vector3(-hw, 0, -hl);
            Vector3 b1 = baseCenter + new Vector3( hw, 0, -hl);
            Vector3 b2 = baseCenter + new Vector3( hw, 0,  hl);
            Vector3 b3 = baseCenter + new Vector3(-hw, 0,  hl);

            Vector2 uv0 = new Vector2(0, 0);
            Vector2 uv1 = new Vector2(1, 0);
            Vector2 uvApex = new Vector2(0.5f, 1);

            AddTriangle(b0, b1, apex, uv0, uv1, uvApex, mat);
            AddTriangle(b1, b2, apex, uv0, uv1, uvApex, mat);
            AddTriangle(b2, b3, apex, uv0, uv1, uvApex, mat);
            AddTriangle(b3, b0, apex, uv0, uv1, uvApex, mat);
        }

        public void AddExtrudedBeltcourse(List<Vector2> poly, float y, float height, float protrusion, string mat)
        {
            if (poly == null || poly.Count < 3 || Math.Abs(protrusion) < 1e-4f) return;
            var outerPoly = Footprint.OutsetPolygon(poly, protrusion);
            int n = poly.Count;
            float topY = y + height;
            float botY = y;

            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = poly[i];
                Vector2 p1 = poly[(i + 1) % n];
                Vector2 o0 = outerPoly[i];
                Vector2 o1 = outerPoly[(i + 1) % n];

                Vector3 p0_top = new Vector3(p0.X, topY, p0.Y);
                Vector3 p1_top = new Vector3(p1.X, topY, p1.Y);
                Vector3 o0_top = new Vector3(o0.X, topY, o0.Y);
                Vector3 o1_top = new Vector3(o1.X, topY, o1.Y);

                Vector3 p0_bot = new Vector3(p0.X, botY, p0.Y);
                Vector3 p1_bot = new Vector3(p1.X, botY, p1.Y);
                Vector3 o0_bot = new Vector3(o0.X, botY, o0.Y);
                Vector3 o1_bot = new Vector3(o1.X, botY, o1.Y);

                float edgeLen = (p1 - p0).Length();
                Vector2 uv0 = new Vector2(0, 0);
                Vector2 uv1 = new Vector2(edgeLen * 0.5f, 0);
                Vector2 uv2 = new Vector2(edgeLen * 0.5f, height * 0.5f);
                Vector2 uv3 = new Vector2(0, height * 0.5f);

                // Outer vertical fascia
                AddQuad(o0_bot, o1_bot, o1_top, o0_top, uv0, uv1, uv2, uv3, mat);

                // Top horizontal coping / wash
                AddQuad(p0_top, o0_top, o1_top, p1_top, uv0, new Vector2(protrusion * 0.5f, 0), new Vector2(protrusion * 0.5f, edgeLen * 0.5f), new Vector2(0, edgeLen * 0.5f), mat);

                // Bottom horizontal soffit
                AddQuad(o0_bot, p0_bot, p1_bot, o1_bot, uv0, new Vector2(protrusion * 0.5f, 0), new Vector2(protrusion * 0.5f, edgeLen * 0.5f), new Vector2(0, edgeLen * 0.5f), mat);
            }
        }

        public void AddObjInstance(string modelFileName, Vector3 position, Vector3 forward, Vector3 up, Vector3 scale, string materialName)
        {
            var model = ObjModelCache.Get(modelFileName);
            if (model == null || model.Positions.Count == 0) return;

            Vector3 normForward = Vector3.Normalize(forward);
            Vector3 normUp = Vector3.Normalize(up);
            Vector3 normRight = Vector3.Normalize(Vector3.Cross(normUp, normForward));
            normUp = Vector3.Normalize(Vector3.Cross(normForward, normRight));

            int baseIdx = Vertices.Count;
            for (int i = 0; i < model.Positions.Count; i++)
            {
                Vector3 p = model.Positions[i] * scale;
                Vector3 worldP = position + normRight * p.X + normUp * p.Y + normForward * p.Z;

                Vector3 n = model.Normals.Count > i ? model.Normals[i] : Vector3.UnitY;
                Vector3 worldN = Vector3.Normalize(normRight * n.X + normUp * n.Y + normForward * n.Z);

                Vector2 uv = model.UVs.Count > i ? model.UVs[i] : Vector2.Zero;

                Vertices.Add(worldP);
                Normals.Add(worldN);
                UVs.Add(uv);
            }

            EnsureMaterial(materialName, Vector3.One * 0.7f, 0.5f, 0.2f);
            var group = SubMeshes[materialName];
            for (int i = 0; i < model.Indices.Count; i++)
            {
                group.Indices.Add(baseIdx + model.Indices[i]);
            }
        }

        public int TotalTriangles
        {
            get
            {
                int sum = 0;
                foreach (var g in SubMeshes.Values)
                {
                    sum += g.Indices.Count / 3;
                }
                return sum;
            }
        }
    }
}
