using System;
using UnityEngine;

namespace UniSplines
{
    public abstract partial class SplineConsumer
    {
        public bool Raycast(out RaycastHit hit, out double hitPercent, LayerMask layerMask, double resolution = 1.0, double from = 0.0, double to = 1.0, QueryTriggerInteraction hitTriggers = QueryTriggerInteraction.UseGlobal)
        {
            hitPercent = 0.0;
            if (ReferenceEquals(_spline, null))
            {
                hit = default;
                return false;
            }
            var clip = ActiveClip().Window;
            if (!_spline.Raycast(out hit, out var global, layerMask, resolution, clip.Unwrap(from), clip.Unwrap(to), hitTriggers)) return false;
            hitPercent = clip.Clip(global);
            return true;
        }

        public int RaycastAll(Span<RaycastHit> hits, Span<double> hitPercents, LayerMask layerMask, double resolution = 1.0, double from = 0.0, double to = 1.0, QueryTriggerInteraction hitTriggers = QueryTriggerInteraction.UseGlobal)
        {
            if (ReferenceEquals(_spline, null)) return 0;
            var clip = ActiveClip().Window;
            var found = _spline.RaycastAll(hits, hitPercents, layerMask, resolution, clip.Unwrap(from), clip.Unwrap(to), hitTriggers);
            for (var i = 0; i < found; i++) hitPercents[i] = clip.Clip(hitPercents[i]);
            return found;
        }
    }
}
