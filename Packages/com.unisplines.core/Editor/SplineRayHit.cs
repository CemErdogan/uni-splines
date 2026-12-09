using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Editor
{
    public struct SplineRayHit
    {
        const float DepthEpsilon = 1e-4f;
        const int RefineSteps = 24;

        public int Segment;
        public float U;
        public float3 Position;
        public float Angle;

        public static float3 Evaluate(in CubicSegment segment, float u)
        {
            return (segment.C0 + segment.C1 * u + (segment.C2 + segment.C3 * u) * (u * u)).xyz;
        }

        public static float AngularDistance(Ray ray, float3 point)
        {
            float3 origin = ray.origin;
            var direction = math.normalizesafe((float3)ray.direction);
            var offset = point - origin;
            var depth = math.dot(offset, direction);
            if (depth < DepthEpsilon) return float.MaxValue;
            return math.length(offset - direction * depth) / depth;
        }

        public static bool Closest(ReadOnlySpan<CubicSegment> segments, Ray ray, int stepsPerSegment, out SplineRayHit hit)
        {
            hit = new SplineRayHit { Segment = -1, Angle = float.MaxValue };
            stepsPerSegment = math.max(stepsPerSegment, 1);
            for (var s = 0; s < segments.Length; s++)
            {
                var previous = Evaluate(segments[s], 0f);
                for (var k = 1; k <= stepsPerSegment; k++)
                {
                    var u1 = k / (float)stepsPerSegment;
                    var current = Evaluate(segments[s], u1);
                    var t = ClosestOnChord(ray, previous, current);
                    var u = math.lerp((k - 1) / (float)stepsPerSegment, u1, t);
                    var angle = AngularDistance(ray, math.lerp(previous, current, t));
                    if (angle < hit.Angle)
                    {
                        hit.Segment = s;
                        hit.U = u;
                        hit.Angle = angle;
                    }
                    previous = current;
                }
            }
            if (hit.Segment < 0) return false;
            Refine(segments[hit.Segment], ray, 1f / stepsPerSegment, ref hit);
            return hit.Angle < float.MaxValue;
        }

        static void Refine(in CubicSegment segment, Ray ray, float window, ref SplineRayHit hit)
        {
            var low = math.max(0f, hit.U - window);
            var high = math.min(1f, hit.U + window);
            for (var i = 0; i < RefineSteps; i++)
            {
                var a = math.lerp(low, high, 1f / 3f);
                var b = math.lerp(low, high, 2f / 3f);
                if (AngularDistance(ray, Evaluate(segment, a)) <= AngularDistance(ray, Evaluate(segment, b))) high = b;
                else low = a;
            }
            var u = 0.5f * (low + high);
            var position = Evaluate(segment, u);
            var angle = AngularDistance(ray, position);
            if (angle > hit.Angle && hit.Angle < float.MaxValue)
            {
                hit.Position = Evaluate(segment, hit.U);
                return;
            }
            hit.U = u;
            hit.Position = position;
            hit.Angle = angle;
        }

        static float ClosestOnChord(Ray ray, float3 a, float3 b)
        {
            float3 origin = ray.origin;
            var direction = math.normalizesafe((float3)ray.direction);
            var chord = b - a;
            var w = a - origin;
            var chordSq = math.dot(chord, chord);
            if (chordSq < 1e-12f) return 0f;
            var along = math.dot(chord, direction);
            var denominator = chordSq - along * along;
            float t;
            if (denominator < 1e-9f * chordSq) t = 0f;
            else t = (along * math.dot(direction, w) - math.dot(chord, w)) / denominator;
            return math.saturate(t);
        }

        public static bool ProjectRay(SplineContainer container, Ray ray, int stepsPerSegment, out double percent, out float3 position)
        {
            percent = 0.0;
            position = float3.zero;
            if (container == null || container.PointCount < 2 || !container.Native.IsCreated) return false;
            if (!Closest(container.Native.Segments, ray, stepsPerSegment, out var hit)) return false;
            position = hit.Position;
            percent = container.Project(hit.Position).Percent;
            return true;
        }
    }
}
