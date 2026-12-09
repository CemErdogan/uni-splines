using System;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class SplineDrawing
    {
        public const int MaxLineVertices = 8192;
        public const int ChunkSize = 64;
        public const int MaxPointHandles = 2000;
        const int StepsPerSegment = 12;

        static Vector3[] _line = new Vector3[ChunkSize + 1];
        static Vector3[] _crosses = new Vector3[ChunkSize * 2];
        static readonly Plane[] Frustum = new Plane[6];

        public static int Stride(int count, int budget)
        {
            return count <= budget ? 1 : (count + budget - 1) / budget;
        }

        public static bool UpdateFrustum(Camera camera)
        {
            if (camera == null) return false;
            GeometryUtility.CalculateFrustumPlanes(camera, Frustum);
            return true;
        }

        static bool InView(bool culling, Vector3 min, Vector3 max)
        {
            if (!culling) return true;
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return GeometryUtility.TestPlanesAABB(Frustum, bounds);
        }

        public static void Draw(SplineContainer container, Color color, float width, bool gizmo, double from = 0.0, double to = 1.0)
        {
            if (container == null || container.PointCount < 2) return;
            var native = container.Native;
            if (!native.IsCreated) return;
            var culling = UpdateFrustum(Camera.current);
            var samples = native.BakedSamples;
            if (samples.Length > 1)
            {
                DrawSamples(samples, native.SampleParameters, native.Closed, color, width, gizmo, culling, from, to);
                if (SplineEditState.ShowThickness && container.DrawThickness > 0f) DrawThickness(samples, native.SampleUps, container.DrawThickness, color, gizmo, culling);
                return;
            }
            DrawSegments(native.Segments, color, width, gizmo, culling);
        }

        static void DrawSamples(ReadOnlySpan<BakedSample> samples, ReadOnlySpan<double> parameters, bool closed, Color color, float width, bool gizmo, bool culling, double from, double to)
        {
            var stride = Stride(samples.Length, MaxLineVertices);
            var count = 0;
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            var clipped = from > 0.0 || to < 1.0;
            var last = samples.Length - 1;
            var index = 0;
            while (true)
            {
                if (clipped && !InClip(parameters[index], from, to))
                {
                    Flush(ref count, ref min, ref max, color, width, gizmo, culling);
                }
                else
                {
                    Append(samples[index].Position, ref count, ref min, ref max);
                    if (count > ChunkSize)
                    {
                        var carry = _line[count - 1];
                        Flush(ref count, ref min, ref max, color, width, gizmo, culling);
                        Append(carry, ref count, ref min, ref max);
                    }
                }
                if (index == last) break;
                index = math.min(index + stride, last);
            }
            if (closed && !clipped && count > 0) Append(samples[0].Position, ref count, ref min, ref max);
            Flush(ref count, ref min, ref max, color, width, gizmo, culling);
        }

        static bool InClip(double percent, double from, double to)
        {
            return from <= to ? percent >= from && percent <= to : percent >= from || percent <= to;
        }

        static void Append(float3 position, ref int count, ref Vector3 min, ref Vector3 max)
        {
            Vector3 point = position;
            _line[count++] = point;
            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
        }

        static void Flush(ref int count, ref Vector3 min, ref Vector3 max, Color color, float width, bool gizmo, bool culling)
        {
            if (count > 1 && InView(culling, min, max)) Polyline(count, color, width, gizmo);
            count = 0;
            min = Vector3.positiveInfinity;
            max = Vector3.negativeInfinity;
        }

        static void Polyline(int count, Color color, float width, bool gizmo)
        {
            if (gizmo)
            {
                Gizmos.color = color;
                Gizmos.DrawLineStrip(new ReadOnlySpan<Vector3>(_line, 0, count), false);
                return;
            }
            Handles.color = color;
            Handles.DrawAAPolyLine(width, count, _line);
        }

        static void DrawSegments(ReadOnlySpan<CubicSegment> segments, Color color, float width, bool gizmo, bool culling)
        {
            var stride = Stride(segments.Length * StepsPerSegment, MaxLineVertices);
            var steps = math.max(1, StepsPerSegment / stride);
            var count = 0;
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            for (var s = 0; s < segments.Length; s++)
            {
                if (count == 0) Append(SplineRayHit.Evaluate(segments[s], 0f), ref count, ref min, ref max);
                for (var k = 1; k <= steps; k++)
                {
                    Append(SplineRayHit.Evaluate(segments[s], k / (float)steps), ref count, ref min, ref max);
                    if (count <= ChunkSize - 1) continue;
                    var carry = _line[count - 1];
                    Flush(ref count, ref min, ref max, color, width, gizmo, culling);
                    Append(carry, ref count, ref min, ref max);
                }
            }
            Flush(ref count, ref min, ref max, color, width, gizmo, culling);
        }

        static void DrawThickness(ReadOnlySpan<BakedSample> samples, ReadOnlySpan<float3> ups, float thickness, Color color, bool gizmo, bool culling)
        {
            var stride = Stride(samples.Length, MaxLineVertices / 2);
            var count = 0;
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            var faded = new Color(color.r, color.g, color.b, color.a * 0.6f);
            for (var i = 0; i < samples.Length; i += stride)
            {
                var sample = samples[i];
                var right = math.normalizesafe(math.cross(ups[i], sample.Forward)) * (0.5f * sample.Size * thickness);
                Vector3 a = sample.Position - right;
                Vector3 b = sample.Position + right;
                _crosses[count++] = a;
                _crosses[count++] = b;
                min = Vector3.Min(min, Vector3.Min(a, b));
                max = Vector3.Max(max, Vector3.Max(a, b));
                if (count < _crosses.Length) continue;
                CrossLines(ref count, ref min, ref max, faded, gizmo, culling);
            }
            CrossLines(ref count, ref min, ref max, faded, gizmo, culling);
        }

        static void CrossLines(ref int count, ref Vector3 min, ref Vector3 max, Color color, bool gizmo, bool culling)
        {
            if (count > 1 && InView(culling, min, max))
            {
                if (gizmo)
                {
                    Gizmos.color = color;
                    Gizmos.DrawLineList(new ReadOnlySpan<Vector3>(_crosses, 0, count));
                }
                else
                {
                    Handles.color = color;
                    for (var i = 0; i + 1 < count; i += 2) Handles.DrawLine(_crosses[i], _crosses[i + 1]);
                }
            }
            count = 0;
            min = Vector3.positiveInfinity;
            max = Vector3.negativeInfinity;
        }

        public static void DrawPreview(ReadOnlySpan<CubicSegment> segments, Color color, float width)
        {
            var culling = UpdateFrustum(Camera.current);
            DrawSegments(segments, color, width, false, culling);
        }

        [DrawGizmo(GizmoType.NonSelected | GizmoType.Pickable)]
        static void DrawUnselected(SplineContainer container, GizmoType type)
        {
            if (!container.AlwaysDraw) return;
            Draw(container, container.Color, 0f, true);
        }
    }
}
