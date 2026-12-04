using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace AxisBuildingGenerator.Core
{
    public static class Exporters
    {
        private static string? ResolveTextureFile(string texKey, string channel, string preferredRes = "1k")
        {
            if (string.IsNullOrWhiteSpace(texKey) || texKey == "custom") return null;

            string baseDir = AppContext.BaseDirectory;
            string[] candidateDirs =
            {
                Path.Combine(baseDir, "Viewport", "web", "textures"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "Viewport", "web", "textures"))
            };

            string[] resOrder = preferredRes switch
            {
                "4k" => new[] { "2k", "1k", "4k", "512" }, // Cap embedded export to 2k unless needed
                "2k" => new[] { "2k", "1k", "512" },
                "512" => new[] { "512", "1k" },
                _ => new[] { "1k", "2k", "512" }
            };

            foreach (var dir in candidateDirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var res in resOrder)
                {
                    string path = Path.Combine(dir, $"{texKey}_{channel}_{res}.jpg");
                    if (File.Exists(path)) return path;
                }
            }
            return null;
        }

        private static (byte[]? bytes, string mime, string ext) GetTextureBytesForMaterial(
            string matName, BuildingParameters? p, string? wallTexKey)
        {
            if (matName == "Wall_PBR" && p?.TexturePreset == PbrTexturePreset.CustomUploaded && !string.IsNullOrEmpty(p.CustomDiffuseBase64))
            {
                if (TryDecodeDataUrl(p.CustomDiffuseBase64, out var customBytes, out var mime, out var ext))
                    return (customBytes, mime, ext);
            }

            string? key = matName switch
            {
                "Wall_PBR" => wallTexKey ?? "concrete",
                "Roof_Stone" => "roof",
                "Ground_Plinth" or "Sidewalk_Paving" or "Concrete_Rubble" => "concrete",
                "Wood_Plank" => "wood",
                _ => null
            };

            if (key == null) return (null, "image/jpeg", ".jpg");

            string? path = ResolveTextureFile(key, "diff", "1k");
            if (path != null && File.Exists(path))
            {
                return (File.ReadAllBytes(path), "image/jpeg", ".jpg");
            }
            return (null, "image/jpeg", ".jpg");
        }

        private static bool TryDecodeDataUrl(string dataUrl, out byte[] bytes, out string mime, out string ext)
        {
            bytes = Array.Empty<byte>();
            mime = "image/png";
            ext = ".png";
            try
            {
                int commaIdx = dataUrl.IndexOf(',');
                if (commaIdx < 0) return false;
                string header = dataUrl.Substring(0, commaIdx);
                if (header.Contains("image/jpeg", StringComparison.OrdinalIgnoreCase) || header.Contains("image/jpg", StringComparison.OrdinalIgnoreCase))
                {
                    mime = "image/jpeg";
                    ext = ".jpg";
                }
                else if (header.Contains("image/webp", StringComparison.OrdinalIgnoreCase))
                {
                    mime = "image/webp";
                    ext = ".webp";
                }
                bytes = Convert.FromBase64String(dataUrl.Substring(commaIdx + 1));
                return bytes.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        public static void ExportObj(MeshData mesh, string objFilePath, BuildingParameters? p = null, string? textureKey = null)
        {
            var inv = CultureInfo.InvariantCulture;
            string dir = Path.GetDirectoryName(objFilePath) ?? "";
            string baseName = Path.GetFileNameWithoutExtension(objFilePath);
            string mtlFilePath = Path.Combine(dir, baseName + ".mtl");
            string mtlFileName = Path.GetFileName(mtlFilePath);
            string texExportDir = Path.Combine(dir, $"{baseName}_textures");

            // 1. Write MTL file + Companion PBR Texture Maps
            var mtlSb = new StringBuilder();
            mtlSb.AppendLine("# Axis Building Generator MTL File");
            mtlSb.AppendLine($"# Generated on {DateTime.UtcNow:O}");
            mtlSb.AppendLine();

            foreach (var kvp in mesh.Materials)
            {
                var mat = kvp.Value;
                mtlSb.AppendLine($"newmtl {mat.Name}");
                mtlSb.AppendLine($"Kd {mat.DiffuseColor.X.ToString("F4", inv)} {mat.DiffuseColor.Y.ToString("F4", inv)} {mat.DiffuseColor.Z.ToString("F4", inv)}");
                mtlSb.AppendLine($"Ks {mat.Metallic.ToString("F4", inv)} {mat.Metallic.ToString("F4", inv)} {mat.Metallic.ToString("F4", inv)}");
                mtlSb.AppendLine($"Ns {(Math.Max(1.0f, (1.0f - mat.Roughness) * 1000.0f)).ToString("F1", inv)}");
                mtlSb.AppendLine($"d {(mat.IsWindow ? 0.75f : 1.0f).ToString("F2", inv)}");
                if (mat.EmissionColor.LengthSquared() > 0.001f)
                {
                    mtlSb.AppendLine($"Ke {mat.EmissionColor.X.ToString("F4", inv)} {mat.EmissionColor.Y.ToString("F4", inv)} {mat.EmissionColor.Z.ToString("F4", inv)}");
                }

                // Link active diffuse texture map if resolved
                var (texBytes, _, texExt) = GetTextureBytesForMaterial(mat.Name, p, textureKey);
                if (texBytes != null && !string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(texExportDir);
                    string relTexPath = $"{baseName}_textures/{mat.Name}_diff{texExt}";
                    File.WriteAllBytes(Path.Combine(dir, relTexPath), texBytes);
                    mtlSb.AppendLine($"map_Kd {relTexPath}");
                }

                mtlSb.AppendLine("illum 2");
                mtlSb.AppendLine();
            }

            File.WriteAllText(mtlFilePath, mtlSb.ToString(), Encoding.UTF8);

            // 2. Write OBJ file
            using (var sw = new StreamWriter(objFilePath, false, Encoding.UTF8))
            {
                sw.WriteLine("# Axis Building Generator Wavefront OBJ File");
                sw.WriteLine($"# Vertices: {mesh.Vertices.Count}, Triangles: {mesh.TotalTriangles}");
                sw.WriteLine($"mtllib {mtlFileName}");
                sw.WriteLine();

                // Vertices
                for (int i = 0; i < mesh.Vertices.Count; i++)
                {
                    Vector3 v = mesh.Vertices[i];
                    sw.WriteLine(string.Format(inv, "v {0:F4} {1:F4} {2:F4}", v.X, v.Y, v.Z));
                }

                // Normals
                for (int i = 0; i < mesh.Normals.Count; i++)
                {
                    Vector3 n = mesh.Normals[i];
                    sw.WriteLine(string.Format(inv, "vn {0:F4} {1:F4} {2:F4}", n.X, n.Y, n.Z));
                }

                // UVs
                for (int i = 0; i < mesh.UVs.Count; i++)
                {
                    Vector2 uv = mesh.UVs[i];
                    sw.WriteLine(string.Format(inv, "vt {0:F4} {1:F4}", uv.X, uv.Y));
                }

                sw.WriteLine();

                // Faces by submesh
                foreach (var kvp in mesh.SubMeshes)
                {
                    string matName = kvp.Key;
                    var group = kvp.Value;
                    if (group.Indices.Count == 0) continue;

                    sw.WriteLine($"o {matName}");
                    sw.WriteLine($"usemtl {matName}");
                    sw.WriteLine("s 1");

                    for (int i = 0; i < group.Indices.Count; i += 3)
                    {
                        int i0 = group.Indices[i] + 1; // 1-based index
                        int i1 = group.Indices[i + 1] + 1;
                        int i2 = group.Indices[i + 2] + 1;

                        sw.WriteLine($"f {i0}/{i0}/{i0} {i1}/{i1}/{i1} {i2}/{i2}/{i2}");
                    }
                    sw.WriteLine();
                }
            }
        }

        private static float Clean(float val) => (float.IsNaN(val) || float.IsInfinity(val)) ? 0.0f : val;

        private static void FastAppendFloat(StringBuilder sb, float val)
        {
            if (float.IsNaN(val) || float.IsInfinity(val))
            {
                sb.Append('0');
                return;
            }
            if (val < 0)
            {
                sb.Append('-');
                val = -val;
            }
            int intPart = (int)val;
            int fracPart = (int)((val - intPart) * 1000.0f + 0.5f);
            if (fracPart >= 1000)
            {
                intPart++;
                fracPart -= 1000;
            }
            sb.Append(intPart);
            if (fracPart > 0)
            {
                sb.Append('.');
                if (fracPart < 10) sb.Append("00");
                else if (fracPart < 100) sb.Append('0');
                sb.Append(fracPart);
            }
        }

        public static string ExportToJsonForViewport(MeshData mesh)
        {
            var sb = new StringBuilder(mesh.Vertices.Count * 48);

            sb.Append("{\"vertices\":[");
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                if (i > 0) sb.Append(',');
                Vector3 v = mesh.Vertices[i];
                FastAppendFloat(sb, v.X); sb.Append(',');
                FastAppendFloat(sb, v.Y); sb.Append(',');
                FastAppendFloat(sb, v.Z);
            }
            sb.Append("],\"normals\":[");
            for (int i = 0; i < mesh.Normals.Count; i++)
            {
                if (i > 0) sb.Append(',');
                Vector3 n = mesh.Normals[i];
                FastAppendFloat(sb, n.X); sb.Append(',');
                FastAppendFloat(sb, n.Y); sb.Append(',');
                FastAppendFloat(sb, n.Z);
            }
            sb.Append("],\"uvs\":[");
            for (int i = 0; i < mesh.UVs.Count; i++)
            {
                if (i > 0) sb.Append(',');
                Vector2 uv = mesh.UVs[i];
                FastAppendFloat(sb, uv.X); sb.Append(',');
                FastAppendFloat(sb, uv.Y);
            }
            sb.Append("],\"submeshes\":[");
            int subIdx = 0;
            foreach (var kvp in mesh.SubMeshes)
            {
                if (kvp.Value.Indices.Count == 0) continue;
                if (subIdx > 0) sb.Append(',');
                subIdx++;

                string matName = kvp.Key;
                mesh.Materials.TryGetValue(matName, out var mat);
                mat ??= new MaterialDefinition { Name = matName };

                sb.Append("{\"material\":\"").Append(matName).Append("\",\"color\":[");
                FastAppendFloat(sb, mat.DiffuseColor.X); sb.Append(',');
                FastAppendFloat(sb, mat.DiffuseColor.Y); sb.Append(',');
                FastAppendFloat(sb, mat.DiffuseColor.Z);
                sb.Append("],\"roughness\":");
                FastAppendFloat(sb, mat.Roughness);
                sb.Append(",\"metallic\":");
                FastAppendFloat(sb, mat.Metallic);
                sb.Append(",\"isWindow\":").Append(mat.IsWindow ? "true" : "false");
                sb.Append(",\"emission\":[");
                FastAppendFloat(sb, mat.EmissionColor.X); sb.Append(',');
                FastAppendFloat(sb, mat.EmissionColor.Y); sb.Append(',');
                FastAppendFloat(sb, mat.EmissionColor.Z);
                sb.Append("],\"indices\":[");
                for (int j = 0; j < kvp.Value.Indices.Count; j++)
                {
                    if (j > 0) sb.Append(',');
                    sb.Append(kvp.Value.Indices[j]);
                }
                sb.Append("]}");
            }
            sb.Append("]}");

            return sb.ToString();
        }

        // =========================================================================
        // REAL glTF 2.0 (.glb BINARY & SELF-CONTAINED .gltf) EXPORTER
        // =========================================================================
        public static void ExportGltfOrGlb(MeshData mesh, string filePath, BuildingParameters? p = null, string? textureKey = null)
        {
            if (mesh.Vertices.Count == 0)
                throw new InvalidOperationException("Cannot export an empty mesh.");

            bool isGlb = Path.GetExtension(filePath).Equals(".glb", StringComparison.OrdinalIgnoreCase);

            using var binStream = new MemoryStream();
            using var bw = new BinaryWriter(binStream);

            void Pad4(byte padByte = 0)
            {
                while ((binStream.Position & 3) != 0)
                    bw.Write(padByte);
            }

            var bufferViews = new List<Dictionary<string, object>>();
            var accessors = new List<Dictionary<string, object>>();
            var materials = new List<Dictionary<string, object>>();
            var textures = new List<Dictionary<string, object>>();
            var images = new List<Dictionary<string, object>>();
            var samplers = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object>
                {
                    ["magFilter"] = 9729, // LINEAR
                    ["minFilter"] = 9987, // LINEAR_MIPMAP_LINEAR
                    ["wrapS"] = 10497,    // REPEAT
                    ["wrapT"] = 10497     // REPEAT
                }
            };

            // 1. Write Vertex Positions (Accessor 0)
            int posOffset = (int)binStream.Position;
            Vector3 minV = new Vector3(float.MaxValue);
            Vector3 maxV = new Vector3(float.MinValue);
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                var v = mesh.Vertices[i];
                float x = Clean(v.X), y = Clean(v.Y), z = Clean(v.Z);
                bw.Write(x); bw.Write(y); bw.Write(z);
                if (x < minV.X) minV.X = x; if (x > maxV.X) maxV.X = x;
                if (y < minV.Y) minV.Y = y; if (y > maxV.Y) maxV.Y = y;
                if (z < minV.Z) minV.Z = z; if (z > maxV.Z) maxV.Z = z;
            }
            int posLen = (int)binStream.Position - posOffset;
            Pad4();

            bufferViews.Add(new Dictionary<string, object>
            {
                ["buffer"] = 0,
                ["byteOffset"] = posOffset,
                ["byteLength"] = posLen,
                ["target"] = 34962 // ARRAY_BUFFER
            });
            accessors.Add(new Dictionary<string, object>
            {
                ["bufferView"] = 0,
                ["componentType"] = 5126, // FLOAT
                ["count"] = mesh.Vertices.Count,
                ["type"] = "VEC3",
                ["min"] = new[] { minV.X, minV.Y, minV.Z },
                ["max"] = new[] { maxV.X, maxV.Y, maxV.Z }
            });

            // 2. Write Vertex Normals (Accessor 1)
            int normOffset = (int)binStream.Position;
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                var n = i < mesh.Normals.Count ? mesh.Normals[i] : Vector3.UnitY;
                float nx = Clean(n.X), ny = Clean(n.Y), nz = Clean(n.Z);
                float lenSq = nx * nx + ny * ny + nz * nz;
                if (lenSq < 1e-8f) { nx = 0; ny = 1; nz = 0; }
                else if (Math.Abs(lenSq - 1.0f) > 1e-3f)
                {
                    float invLen = 1.0f / MathF.Sqrt(lenSq);
                    nx *= invLen; ny *= invLen; nz *= invLen;
                }
                bw.Write(nx); bw.Write(ny); bw.Write(nz);
            }
            int normLen = (int)binStream.Position - normOffset;
            Pad4();

            bufferViews.Add(new Dictionary<string, object>
            {
                ["buffer"] = 0,
                ["byteOffset"] = normOffset,
                ["byteLength"] = normLen,
                ["target"] = 34962
            });
            accessors.Add(new Dictionary<string, object>
            {
                ["bufferView"] = 1,
                ["componentType"] = 5126,
                ["count"] = mesh.Vertices.Count,
                ["type"] = "VEC3"
            });

            // 3. Write Vertex UVs (Accessor 2)
            int uvOffset = (int)binStream.Position;
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                var uv = i < mesh.UVs.Count ? mesh.UVs[i] : Vector2.Zero;
                bw.Write(Clean(uv.X));
                bw.Write(Clean(uv.Y));
            }
            int uvLen = (int)binStream.Position - uvOffset;
            Pad4();

            bufferViews.Add(new Dictionary<string, object>
            {
                ["buffer"] = 0,
                ["byteOffset"] = uvOffset,
                ["byteLength"] = uvLen,
                ["target"] = 34962
            });
            accessors.Add(new Dictionary<string, object>
            {
                ["bufferView"] = 2,
                ["componentType"] = 5126,
                ["count"] = mesh.Vertices.Count,
                ["type"] = "VEC2"
            });

            // 4. Write SubMesh Primitives, Indices & Materials
            var primitives = new List<Dictionary<string, object>>();
            foreach (var kvp in mesh.SubMeshes)
            {
                var group = kvp.Value;
                if (group.Indices.Count == 0) continue;

                string matName = kvp.Key;
                mesh.Materials.TryGetValue(matName, out var mat);
                mat ??= new MaterialDefinition { Name = matName };

                // Indices
                int idxOffset = (int)binStream.Position;
                for (int i = 0; i < group.Indices.Count; i++)
                {
                    bw.Write((uint)group.Indices[i]);
                }
                int idxLen = (int)binStream.Position - idxOffset;
                Pad4();

                int idxBv = bufferViews.Count;
                bufferViews.Add(new Dictionary<string, object>
                {
                    ["buffer"] = 0,
                    ["byteOffset"] = idxOffset,
                    ["byteLength"] = idxLen,
                    ["target"] = 34963 // ELEMENT_ARRAY_BUFFER
                });

                int idxAcc = accessors.Count;
                accessors.Add(new Dictionary<string, object>
                {
                    ["bufferView"] = idxBv,
                    ["componentType"] = 5125, // UNSIGNED_INT
                    ["count"] = group.Indices.Count,
                    ["type"] = "SCALAR"
                });

                // Optional embedded diffuse texture
                var pbr = new Dictionary<string, object>
                {
                    ["baseColorFactor"] = new[]
                    {
                        Clean(mat.DiffuseColor.X),
                        Clean(mat.DiffuseColor.Y),
                        Clean(mat.DiffuseColor.Z),
                        mat.IsWindow ? 0.78f : 1.0f
                    },
                    ["metallicFactor"] = Math.Clamp(Clean(mat.Metallic), 0.0f, 1.0f),
                    ["roughnessFactor"] = Math.Clamp(Clean(mat.Roughness), 0.0f, 1.0f)
                };

                var (texBytes, mime, _) = GetTextureBytesForMaterial(matName, p, textureKey);
                if (texBytes != null)
                {
                    int imgOffset = (int)binStream.Position;
                    bw.Write(texBytes);
                    int imgLen = texBytes.Length;
                    Pad4();

                    int imgBv = bufferViews.Count;
                    bufferViews.Add(new Dictionary<string, object>
                    {
                        ["buffer"] = 0,
                        ["byteOffset"] = imgOffset,
                        ["byteLength"] = imgLen
                    });

                    int imgIdx = images.Count;
                    images.Add(new Dictionary<string, object>
                    {
                        ["name"] = $"{matName}_diff",
                        ["bufferView"] = imgBv,
                        ["mimeType"] = mime
                    });

                    int texIdx = textures.Count;
                    textures.Add(new Dictionary<string, object>
                    {
                        ["sampler"] = 0,
                        ["source"] = imgIdx
                    });

                    pbr["baseColorTexture"] = new Dictionary<string, object> { ["index"] = texIdx };
                    if (matName == "Wall_PBR")
                    {
                        pbr["baseColorFactor"] = new[] { 1.0f, 1.0f, 1.0f, 1.0f };
                    }
                }

                var matDict = new Dictionary<string, object>
                {
                    ["name"] = matName,
                    ["pbrMetallicRoughness"] = pbr,
                    ["doubleSided"] = true
                };

                if (mat.IsWindow)
                {
                    matDict["alphaMode"] = "BLEND";
                }
                if (mat.EmissionColor.LengthSquared() > 0.001f)
                {
                    matDict["emissiveFactor"] = new[]
                    {
                        Math.Clamp(Clean(mat.EmissionColor.X), 0.0f, 1.0f),
                        Math.Clamp(Clean(mat.EmissionColor.Y), 0.0f, 1.0f),
                        Math.Clamp(Clean(mat.EmissionColor.Z), 0.0f, 1.0f)
                    };
                }

                int matIdx = materials.Count;
                materials.Add(matDict);

                primitives.Add(new Dictionary<string, object>
                {
                    ["attributes"] = new Dictionary<string, int>
                    {
                        ["POSITION"] = 0,
                        ["NORMAL"] = 1,
                        ["TEXCOORD_0"] = 2
                    },
                    ["indices"] = idxAcc,
                    ["material"] = matIdx
                });
            }

            byte[] binBytes = binStream.ToArray();

            var bufferObj = new Dictionary<string, object>
            {
                ["byteLength"] = binBytes.Length
            };
            if (!isGlb)
            {
                bufferObj["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(binBytes);
            }

            var root = new Dictionary<string, object>
            {
                ["asset"] = new Dictionary<string, object>
                {
                    ["version"] = "2.0",
                    ["generator"] = "Axis Building Generator"
                },
                ["scene"] = 0,
                ["scenes"] = new[]
                {
                    new Dictionary<string, object> { ["nodes"] = new[] { 0 } }
                },
                ["nodes"] = new[]
                {
                    new Dictionary<string, object>
                    {
                        ["name"] = "AxisBuilding",
                        ["mesh"] = 0
                    }
                },
                ["meshes"] = new[]
                {
                    new Dictionary<string, object>
                    {
                        ["name"] = "AxisBuildingMesh",
                        ["primitives"] = primitives
                    }
                },
                ["materials"] = materials,
                ["accessors"] = accessors,
                ["bufferViews"] = bufferViews,
                ["buffers"] = new[] { bufferObj }
            };

            if (textures.Count > 0)
            {
                root["textures"] = textures;
                root["images"] = images;
                root["samplers"] = samplers;
            }

            string jsonText = JsonSerializer.Serialize(root);
            if (!isGlb)
            {
                File.WriteAllText(filePath, jsonText, Encoding.UTF8);
                return;
            }

            // Pack standard GLB 2.0 binary container
            byte[] jsonBytesRaw = Encoding.UTF8.GetBytes(jsonText);
            int jsonPad = (4 - (jsonBytesRaw.Length % 4)) % 4;
            int jsonChunkLen = jsonBytesRaw.Length + jsonPad;
            int binChunkLen = binBytes.Length; // already 4-byte aligned via Pad4()
            int totalLength = 12 + 8 + jsonChunkLen + 8 + binChunkLen;

            using var outFs = File.Create(filePath);
            using var glb = new BinaryWriter(outFs);
            // Header
            glb.Write(0x46546C67u); // "glTF"
            glb.Write(2u);          // version 2
            glb.Write((uint)totalLength);
            // JSON Chunk
            glb.Write((uint)jsonChunkLen);
            glb.Write(0x4E4F534Au); // "JSON"
            glb.Write(jsonBytesRaw);
            for (int i = 0; i < jsonPad; i++) glb.Write((byte)0x20);
            // BIN Chunk
            glb.Write((uint)binChunkLen);
            glb.Write(0x004E4942u); // "BIN\0"
            glb.Write(binBytes);
        }
    }
}
