using System;
using System.Collections.Generic;
using System.Numerics;

namespace AxisBuildingGenerator.Core
{
    public class FootprintEdge
    {
        public Vector2 Start { get; set; }
        public Vector2 End { get; set; }
        public Vector2 Direction { get; set; }
        public Vector2 Normal { get; set; }
        public float Length { get; set; }
        public int BayCount { get; set; }
        public float ActualBayWidth { get; set; }
    }

    public class FootprintCorner
    {
        public Vector2 Position { get; set; }
        public Vector2 BisectorNormal { get; set; }
        public float AngleDegrees { get; set; }
        public bool IsConvex { get; set; }
    }

    public static class Footprint
    {
        public static List<Vector2> Generate(BuildingParameters p)
        {
            float hw = p.Width * 0.5f;
            float hd = p.Depth * 0.5f;
            var pts = new List<Vector2>();

            if (p.Shape == FootprintShape.Polygon)
            {
                if (p.CustomFootprint != null && p.CustomFootprint.Count >= 3)
                {
                    return EnsureCounterClockwise(p.CustomFootprint);
                }
                // Fallback default polygon (Pentagon)
                int sides = 5;
                float r = Math.Min(hw, hd);
                for (int i = 0; i < sides; i++)
                {
                    float angle = (float)(i * 2.0 * Math.PI / sides - Math.PI / 2.0);
                    pts.Add(new Vector2(r * (float)Math.Cos(angle), r * (float)Math.Sin(angle)));
                }
                return EnsureCounterClockwise(pts);
            }

            switch (p.Shape)
            {
                case FootprintShape.Rectangle:
                    pts.Add(new Vector2(-hw, -hd));
                    pts.Add(new Vector2( hw, -hd));
                    pts.Add(new Vector2( hw,  hd));
                    pts.Add(new Vector2(-hw,  hd));
                    break;

                case FootprintShape.LShape:
                    float cw = Math.Clamp(p.CutoutWidth, 2.0f, p.Width - 4.0f);
                    float cd = Math.Clamp(p.CutoutDepth, 2.0f, p.Depth - 4.0f);
                    pts.Add(new Vector2(-hw, -hd));
                    pts.Add(new Vector2( hw, -hd));
                    pts.Add(new Vector2( hw,  hd - cd));
                    pts.Add(new Vector2( hw - cw,  hd - cd));
                    pts.Add(new Vector2( hw - cw,  hd));
                    pts.Add(new Vector2(-hw,  hd));
                    break;

                case FootprintShape.UShape:
                    float uw = Math.Clamp(p.CutoutWidth, 2.0f, p.Width - 6.0f);
                    float ud = Math.Clamp(p.CutoutDepth, 2.0f, p.Depth - 4.0f);
                    float wing = (p.Width - uw) * 0.5f;
                    pts.Add(new Vector2(-hw, -hd));
                    pts.Add(new Vector2( hw, -hd));
                    pts.Add(new Vector2( hw,  hd));
                    pts.Add(new Vector2( hw - wing,  hd));
                    pts.Add(new Vector2( hw - wing,  hd - ud));
                    pts.Add(new Vector2(-hw + wing,  hd - ud));
                    pts.Add(new Vector2(-hw + wing,  hd));
                    pts.Add(new Vector2(-hw,  hd));
                    break;

                case FootprintShape.TShape:
                    float stemW = Math.Clamp(p.CutoutWidth, 4.0f, p.Width - 4.0f);
                    float stemD = Math.Clamp(p.CutoutDepth, 2.0f, p.Depth - 4.0f);
                    float hstem = stemW * 0.5f;
                    pts.Add(new Vector2(-hw, -hd));
                    pts.Add(new Vector2( hw, -hd));
                    pts.Add(new Vector2( hw, -hd + (p.Depth - stemD)));
                    pts.Add(new Vector2( hstem, -hd + (p.Depth - stemD)));
                    pts.Add(new Vector2( hstem,  hd));
                    pts.Add(new Vector2(-hstem,  hd));
                    pts.Add(new Vector2(-hstem, -hd + (p.Depth - stemD)));
                    pts.Add(new Vector2(-hw, -hd + (p.Depth - stemD)));
                    break;

                case FootprintShape.CrossShape:
                    float armW = Math.Clamp(p.CutoutWidth, 4.0f, p.Width * 0.6f) * 0.5f;
                    float armD = Math.Clamp(p.CutoutDepth, 4.0f, p.Depth * 0.6f) * 0.5f;
                    pts.Add(new Vector2(-armW, -hd));
                    pts.Add(new Vector2( armW, -hd));
                    pts.Add(new Vector2( armW, -armD));
                    pts.Add(new Vector2( hw, -armD));
                    pts.Add(new Vector2( hw,  armD));
                    pts.Add(new Vector2( armW,  armD));
                    pts.Add(new Vector2( armW,  hd));
                    pts.Add(new Vector2(-armW,  hd));
                    pts.Add(new Vector2(-armW,  armD));
                    pts.Add(new Vector2(-hw,  armD));
                    pts.Add(new Vector2(-hw, -armD));
                    pts.Add(new Vector2(-armW, -armD));
                    break;

                case FootprintShape.HShape:
                    float hWingW = Math.Clamp(p.CutoutWidth, 3.0f, p.Width * 0.4f);
                    float hBridgeD = Math.Clamp(p.CutoutDepth, 2.0f, p.Depth * 0.4f) * 0.5f;
                    pts.Add(new Vector2(-hw, -hd));
                    pts.Add(new Vector2(-hw + hWingW, -hd));
                    pts.Add(new Vector2(-hw + hWingW, -hBridgeD));
                    pts.Add(new Vector2( hw - hWingW, -hBridgeD));
                    pts.Add(new Vector2( hw - hWingW, -hd));
                    pts.Add(new Vector2( hw, -hd));
                    pts.Add(new Vector2( hw,  hd));
                    pts.Add(new Vector2( hw - hWingW,  hd));
                    pts.Add(new Vector2( hw - hWingW,  hBridgeD));
                    pts.Add(new Vector2(-hw + hWingW,  hBridgeD));
                    pts.Add(new Vector2(-hw + hWingW,  hd));
                    pts.Add(new Vector2(-hw,  hd));
                    break;

                case FootprintShape.Trapezoid:
                    float rearRatio = 0.45f;
                    pts.Add(new Vector2(-hw, -hd));
                    pts.Add(new Vector2( hw, -hd));
                    pts.Add(new Vector2( hw * rearRatio, hd));
                    pts.Add(new Vector2(-hw * rearRatio, hd));
                    break;

                case FootprintShape.Hexagon:
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = (float)(i * Math.PI / 3.0);
                        pts.Add(new Vector2((float)Math.Cos(angle) * hw, (float)Math.Sin(angle) * hd));
                    }
                    break;

                case FootprintShape.Octagon:
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = (float)(i * Math.PI / 4.0 + Math.PI / 8.0);
                        pts.Add(new Vector2((float)Math.Cos(angle) * hw, (float)Math.Sin(angle) * hd));
                    }
                    break;

                case FootprintShape.ChamferedCorner:
                    float ch = Math.Min(hw, hd) * 0.25f;
                    pts.Add(new Vector2(-hw + ch, -hd));
                    pts.Add(new Vector2( hw - ch, -hd));
                    pts.Add(new Vector2( hw, -hd + ch));
                    pts.Add(new Vector2( hw,  hd - ch));
                    pts.Add(new Vector2( hw - ch,  hd));
                    pts.Add(new Vector2(-hw + ch,  hd));
                    pts.Add(new Vector2(-hw,  hd - ch));
                    pts.Add(new Vector2(-hw, -hd + ch));
                    break;

                case FootprintShape.Courtyard:
                    float courtW = Math.Clamp(p.CutoutWidth, 4.0f, p.Width - 6.0f) * 0.5f;
                    float courtD = Math.Clamp(p.CutoutDepth, 4.0f, p.Depth - 6.0f) * 0.5f;
                    float archHalfW = 2.5f;
                    pts.Add(new Vector2(-hw, -hd));
                    pts.Add(new Vector2(-archHalfW, -hd));
                    pts.Add(new Vector2(-archHalfW, -courtD));
                    pts.Add(new Vector2(-courtW, -courtD));
                    pts.Add(new Vector2(-courtW,  courtD));
                    pts.Add(new Vector2( courtW,  courtD));
                    pts.Add(new Vector2( courtW, -courtD));
                    pts.Add(new Vector2( archHalfW, -courtD));
                    pts.Add(new Vector2( archHalfW, -hd));
                    pts.Add(new Vector2( hw, -hd));
                    pts.Add(new Vector2( hw,  hd));
                    pts.Add(new Vector2(-hw,  hd));
                    break;
            }

            return EnsureCounterClockwise(pts);
        }

        public static List<Vector2> EnsureCounterClockwise(List<Vector2> polygon)
        {
            float signedArea = 0;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];
                signedArea += (a.X * b.Y - b.X * a.Y);
            }

            if (signedArea < 0)
            {
                var reversed = new List<Vector2>(polygon);
                reversed.Reverse();
                return reversed;
            }
            return polygon;
        }

        public static List<FootprintEdge> AnalyzeEdges(List<Vector2> polygon, float targetBayWidth)
        {
            var edges = new List<FootprintEdge>();
            int n = polygon.Count;

            for (int i = 0; i < n; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % n];
                Vector2 delta = b - a;
                float len = delta.Length();
                Vector2 dir = len > 1e-4f ? Vector2.Normalize(delta) : Vector2.UnitX;
                Vector2 norm = new Vector2(dir.Y, -dir.X);

                int bays = Math.Max(1, (int)Math.Round(len / Math.Max(1.0f, targetBayWidth)));
                float actualWidth = len / bays;

                edges.Add(new FootprintEdge
                {
                    Start = a,
                    End = b,
                    Direction = dir,
                    Normal = norm,
                    Length = len,
                    BayCount = bays,
                    ActualBayWidth = actualWidth
                });
            }

            return edges;
        }

        public static List<FootprintCorner> AnalyzeCorners(List<Vector2> polygon)
        {
            var corners = new List<FootprintCorner>();
            int n = polygon.Count;

            for (int i = 0; i < n; i++)
            {
                Vector2 prev = polygon[(i - 1 + n) % n];
                Vector2 curr = polygon[i];
                Vector2 next = polygon[(i + 1) % n];

                Vector2 dPrev = curr - prev;
                Vector2 dNext = next - curr;
                Vector2 vPrev = dPrev.LengthSquared() > 1e-6f ? Vector2.Normalize(dPrev) : Vector2.UnitX;
                Vector2 vNext = dNext.LengthSquared() > 1e-6f ? Vector2.Normalize(dNext) : Vector2.UnitX;

                Vector2 nPrev = new Vector2(vPrev.Y, -vPrev.X);
                Vector2 nNext = new Vector2(vNext.Y, -vNext.X);

                Vector2 bisectorSum = nPrev + nNext;
                Vector2 bisector = bisectorSum.LengthSquared() > 1e-6f ? Vector2.Normalize(bisectorSum) : nPrev;

                float cross = vPrev.X * vNext.Y - vPrev.Y * vNext.X;
                bool isConvex = cross >= 0;

                float dot = Math.Clamp(Vector2.Dot(vPrev, vNext), -1.0f, 1.0f);
                float angle = (float)(Math.Acos(dot) * 180.0 / Math.PI);

                corners.Add(new FootprintCorner
                {
                    Position = curr,
                    BisectorNormal = bisector,
                    AngleDegrees = angle,
                    IsConvex = isConvex
                });
            }

            return corners;
        }

        public static List<Vector2> InsetPolygon(List<Vector2> polygon, float insetDistance)
        {
            return OffsetPolygon(polygon, insetDistance);
        }

        public static List<Vector2> OutsetPolygon(List<Vector2> polygon, float outsetDistance)
        {
            return OffsetPolygon(polygon, -outsetDistance);
        }

        private static List<Vector2> OffsetPolygon(List<Vector2> polygon, float shiftDistance)
        {
            if (polygon == null || polygon.Count < 3) return new List<Vector2>(polygon ?? new List<Vector2>());
            if (Math.Abs(shiftDistance) <= 1e-4f) return new List<Vector2>(polygon);

            var offsets = new List<Vector2>();
            int n = polygon.Count;

            for (int i = 0; i < n; i++)
            {
                Vector2 prev = polygon[(i - 1 + n) % n];
                Vector2 curr = polygon[i];
                Vector2 next = polygon[(i + 1) % n];

                Vector2 dPrev = curr - prev;
                Vector2 dNext = next - curr;
                Vector2 vPrev = dPrev.LengthSquared() > 1e-6f ? Vector2.Normalize(dPrev) : Vector2.UnitX;
                Vector2 vNext = dNext.LengthSquared() > 1e-6f ? Vector2.Normalize(dNext) : Vector2.UnitX;

                Vector2 nPrev = new Vector2(vPrev.Y, -vPrev.X);
                Vector2 nNext = new Vector2(vNext.Y, -vNext.X);

                float denom = 1.0f + Vector2.Dot(vPrev, vNext);
                Vector2 miter = (denom > 0.05f) ? (nPrev + nNext) / denom : nPrev;
                float mLen = miter.Length();
                if (mLen > 2.5f)
                {
                    miter = miter * (2.5f / mLen);
                }

                // Inset (shiftDistance > 0) moves inward along -n; Outset (shiftDistance < 0) moves outward along +n
                Vector2 offsetPt = curr - miter * shiftDistance;
                offsets.Add(offsetPt);
            }

            return offsets;
        }

        public static List<int> TriangulatePolygon(List<Vector2> polygon)
        {
            var indices = new List<int>();
            int n = polygon.Count;
            if (n < 3) return indices;

            var poly = EnsureCounterClockwise(polygon);
            var vertList = new List<int>(n);
            for (int i = 0; i < n; i++) vertList.Add(i);

            int iterations = 0;
            int maxIterations = n * n * 2;

            while (vertList.Count > 3 && iterations < maxIterations)
            {
                iterations++;
                bool earFound = false;

                for (int i = 0; i < vertList.Count; i++)
                {
                    int prevIdx = vertList[(i - 1 + vertList.Count) % vertList.Count];
                    int currIdx = vertList[i];
                    int nextIdx = vertList[(i + 1) % vertList.Count];

                    Vector2 a = poly[prevIdx];
                    Vector2 b = poly[currIdx];
                    Vector2 c = poly[nextIdx];

                    float cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    if (cross <= 1e-6f) continue;

                    bool containsOtherPoint = false;
                    for (int j = 0; j < vertList.Count; j++)
                    {
                        int testIdx = vertList[j];
                        if (testIdx == prevIdx || testIdx == currIdx || testIdx == nextIdx) continue;
                        if (PointInTriangle(poly[testIdx], a, b, c))
                        {
                            containsOtherPoint = true;
                            break;
                        }
                    }

                    if (!containsOtherPoint)
                    {
                        indices.Add(prevIdx);
                        indices.Add(currIdx);
                        indices.Add(nextIdx);
                        vertList.RemoveAt(i);
                        earFound = true;
                        break;
                    }
                }

                if (!earFound)
                {
                    indices.Add(vertList[0]);
                    indices.Add(vertList[1]);
                    indices.Add(vertList[2]);
                    vertList.RemoveAt(1);
                }
            }

            if (vertList.Count == 3)
            {
                indices.Add(vertList[0]);
                indices.Add(vertList[1]);
                indices.Add(vertList[2]);
            }

            return indices;
        }

        private static bool PointInTriangle(Vector2 pt, Vector2 v1, Vector2 v2, Vector2 v3)
        {
            float d1 = Sign(pt, v1, v2);
            float d2 = Sign(pt, v2, v3);
            float d3 = Sign(pt, v3, v1);

            bool hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
            bool hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);

            return !(hasNeg && hasPos);
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.X - p3.X) * (p2.Y - p3.Y) - (p2.X - p3.X) * (p1.Y - p3.Y);
        }
    }
}
