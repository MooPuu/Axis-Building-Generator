using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;

namespace AxisBuildingGenerator.Core
{
    public class SimpleObjMesh
    {
        public List<Vector3> Positions { get; set; } = new List<Vector3>();
        public List<Vector3> Normals { get; set; } = new List<Vector3>();
        public List<Vector2> UVs { get; set; } = new List<Vector2>();
        public List<int> Indices { get; set; } = new List<int>();
    }

    public static class ObjModelCache
    {
        private static readonly Dictionary<string, SimpleObjMesh> _cache = new Dictionary<string, SimpleObjMesh>(StringComparer.OrdinalIgnoreCase);

        public static SimpleObjMesh? Get(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            if (_cache.TryGetValue(fileName, out var cached)) return cached;

            string? resolvedPath = ResolvePath(fileName);
            if (string.IsNullOrEmpty(resolvedPath) || !File.Exists(resolvedPath))
            {
                return null;
            }

            var mesh = LoadObj(resolvedPath);
            if (mesh != null)
            {
                _cache[fileName] = mesh;
            }
            return mesh;
        }

        private static string? ResolvePath(string fileName)
        {
            if (File.Exists(fileName)) return fileName;

            string baseDir = AppContext.BaseDirectory;
            string p1 = Path.Combine(baseDir, "Assets", "modules", fileName);
            if (File.Exists(p1)) return p1;

            string p2 = Path.Combine(baseDir, fileName);
            if (File.Exists(p2)) return p2;

            // Workspace development path
            string devPath = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "Assets", "modules", fileName));
            if (File.Exists(devPath)) return devPath;

            return null;
        }

        private static SimpleObjMesh? LoadObj(string path)
        {
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();

            var outPositions = new List<Vector3>();
            var outNormals = new List<Vector3>();
            var outUVs = new List<Vector2>();
            var outIndices = new List<int>();

            var inv = CultureInfo.InvariantCulture;

            try
            {
                using (var reader = new StreamReader(path))
                {
                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        line = line.Trim();
                        if (line.Length < 2) continue;

                        if (line.StartsWith("v "))
                        {
                            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 4 &&
                                float.TryParse(parts[1], NumberStyles.Float, inv, out float x) &&
                                float.TryParse(parts[2], NumberStyles.Float, inv, out float y) &&
                                float.TryParse(parts[3], NumberStyles.Float, inv, out float z))
                            {
                                positions.Add(new Vector3(x, y, z));
                            }
                        }
                        else if (line.StartsWith("vn "))
                        {
                            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 4 &&
                                float.TryParse(parts[1], NumberStyles.Float, inv, out float x) &&
                                float.TryParse(parts[2], NumberStyles.Float, inv, out float y) &&
                                float.TryParse(parts[3], NumberStyles.Float, inv, out float z))
                            {
                                normals.Add(new Vector3(x, y, z));
                            }
                        }
                        else if (line.StartsWith("vt "))
                        {
                            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 3 &&
                                float.TryParse(parts[1], NumberStyles.Float, inv, out float u) &&
                                float.TryParse(parts[2], NumberStyles.Float, inv, out float v))
                            {
                                uvs.Add(new Vector2(u, v));
                            }
                        }
                        else if (line.StartsWith("f "))
                        {
                            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length < 4) continue;

                            int count = parts.Length - 1;
                            int[] vertIndices = new int[count];

                            for (int i = 0; i < count; i++)
                            {
                                var token = parts[i + 1].Split('/');
                                int pIdx = int.Parse(token[0], inv) - 1;
                                int uvIdx = (token.Length > 1 && !string.IsNullOrEmpty(token[1])) ? int.Parse(token[1], inv) - 1 : -1;
                                int nIdx = (token.Length > 2 && !string.IsNullOrEmpty(token[2])) ? int.Parse(token[2], inv) - 1 : -1;

                                Vector3 pos = (pIdx >= 0 && pIdx < positions.Count) ? positions[pIdx] : Vector3.Zero;
                                Vector3 norm = (nIdx >= 0 && nIdx < normals.Count) ? normals[nIdx] : Vector3.UnitY;
                                Vector2 uv = (uvIdx >= 0 && uvIdx < uvs.Count) ? uvs[uvIdx] : Vector2.Zero;

                                int idx = outPositions.Count;
                                outPositions.Add(pos);
                                outNormals.Add(norm);
                                outUVs.Add(uv);
                                vertIndices[i] = idx;
                            }

                            // Fan triangulation
                            for (int i = 1; i < count - 1; i++)
                            {
                                outIndices.Add(vertIndices[0]);
                                outIndices.Add(vertIndices[i]);
                                outIndices.Add(vertIndices[i + 1]);
                            }
                        }
                    }
                }

                return new SimpleObjMesh
                {
                    Positions = outPositions,
                    Normals = outNormals,
                    UVs = outUVs,
                    Indices = outIndices
                };
            }
            catch
            {
                return null;
            }
        }
    }
}
