using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public sealed partial class SplineContainer
    {
        const int RaycastScratchSize = 32;
        const float MinCastLength = 1e-6f;

        static readonly RaycastHit[] RaycastScratch = new RaycastHit[RaycastScratchSize];

        public bool Raycast(out RaycastHit hit, out double hitPercent, LayerMask layerMask, double resolution = 1.0, double from = 0.0, double to = 1.0, QueryTriggerInteraction hitTriggers = QueryTriggerInteraction.UseGlobal)
        {
            hit = default;
            hitPercent = 0.0;
            if (!Ready()) return false;
            var steps = RaycastSteps(resolution, from, to);
            if (steps == 0) return false;
            var step = (to - from) / steps;
            Vector3 previous = _native.EvaluatePosition(from);
            for (var i = 1; i <= steps; i++)
            {
                Vector3 current = _native.EvaluatePosition(from + step * i);
                if (Physics.Linecast(previous, current, out hit, layerMask, hitTriggers))
                {
                    var length = Vector3.Distance(previous, current);
                    var weight = length > MinCastLength ? math.saturate(hit.distance / length) : 0f;
                    hitPercent = from + step * (i - 1 + weight);
                    return true;
                }
                previous = current;
            }
            return false;
        }

        public int RaycastAll(Span<RaycastHit> hits, Span<double> hitPercents, LayerMask layerMask, double resolution = 1.0, double from = 0.0, double to = 1.0, QueryTriggerInteraction hitTriggers = QueryTriggerInteraction.UseGlobal)
        {
            var capacity = math.min(hits.Length, hitPercents.Length);
            if (capacity == 0 || !Ready()) return 0;
            var steps = RaycastSteps(resolution, from, to);
            if (steps == 0) return 0;
            var step = (to - from) / steps;
            var found = 0;
            Vector3 previous = _native.EvaluatePosition(from);
            for (var i = 1; i <= steps; i++)
            {
                Vector3 current = _native.EvaluatePosition(from + step * i);
                var delta = current - previous;
                var length = delta.magnitude;
                if (length > MinCastLength)
                {
                    var count = Physics.RaycastNonAlloc(previous, delta / length, RaycastScratch, length, layerMask, hitTriggers);
                    SortByDistance(count);
                    for (var k = 0; k < count; k++)
                    {
                        hits[found] = RaycastScratch[k];
                        hitPercents[found] = from + step * (i - 1 + math.saturate(RaycastScratch[k].distance / length));
                        if (++found == capacity) return found;
                    }
                }
                previous = current;
            }
            return found;
        }

        int RaycastSteps(double resolution, double from, double to)
        {
            var segmentCount = _native.SegmentCount;
            if (segmentCount == 0) return 0;
            var sampleCount = _native.SampleCount;
            var baseCount = sampleCount > 1 ? sampleCount - 1 : segmentCount * _sampleRate;
            return math.max(1, (int)math.ceil(baseCount * math.max(resolution, 0.0) * math.abs(to - from)));
        }

        static void SortByDistance(int count)
        {
            for (var i = 1; i < count; i++)
            {
                var current = RaycastScratch[i];
                var j = i - 1;
                while (j >= 0 && RaycastScratch[j].distance > current.distance)
                {
                    RaycastScratch[j + 1] = RaycastScratch[j];
                    j--;
                }
                RaycastScratch[j + 1] = current;
            }
        }
    }
}
