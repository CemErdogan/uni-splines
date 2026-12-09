using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Snapper")]
    public sealed class SplineSnapper : SplineTracker
    {
        [SerializeField] EvaluateMode _mode = EvaluateMode.Exact;
        [SerializeField] Transform _target;
        [SerializeField] Transform _applyTarget;

        SplineContainer _hintSpline;
        double _hint = -1.0;

        public EvaluateMode Mode
        {
            get => _mode;
            set => _mode = value;
        }

        public Transform Target
        {
            get => _target;
            set => _target = value;
        }

        public Transform ApplyTarget
        {
            get => _applyTarget;
            set => _applyTarget = value;
        }

        protected override Transform MotionTarget => _applyTarget;

        internal override void PushSettings(ref TracerState state)
        {
            state.Kind = TracerKind.Fixed;
            _hint = -1.0;
        }

        protected override void Run()
        {
            if (!Prepare()) return;
            Track(true);
        }

        protected override void Preview()
        {
            Track(false);
        }

        void Track(bool dispatch)
        {
            var spline = Spline;
            if (ReferenceEquals(spline, null) || !spline.HasNative) return;
            if (!ReferenceEquals(spline, _hintSpline))
            {
                _hintSpline = spline;
                _hint = -1.0;
            }
            var source = !ReferenceEquals(_target, null) && _target != null ? _target : CachedTransform;
            float3 position = source.position;
            CurveSample sample;
            double global;
            var wraps = ClipFrom > ClipTo && spline.Closed;
            if (_mode == EvaluateMode.Cached || _hint < 0.0 || wraps)
            {
                Project(position, out sample, _mode);
                global = UnclipPercent(sample.Percent);
            }
            else
            {
                spline.ProjectNear(position, _hint, out sample, ClipFrom, ClipTo);
                global = sample.Percent;
                sample.Percent = ClipPercent(global);
            }
            var events = default(TracerEvents);
            var seam = wraps ? (_hint >= ClipFrom) != (global >= ClipFrom) : spline.Closed && ClipFrom <= 0.0 && ClipTo >= 1.0 && math.abs(global - _hint) > 0.5;
            if (dispatch && _hint >= 0.0 && global != _hint) Cross(seam, _hint, global, ref events);
            _hint = global;
            State.Distance = ClipDistance(spline, global);
            Present(sample, ref events, dispatch && UseTriggers, dispatch);
        }

        double ClipDistance(SplineContainer spline, double global)
        {
            var from = ClipFrom;
            var distance = spline.GetDistance(global) - spline.GetDistance(from);
            if (distance < 0.0 && spline.Closed && from > ClipTo) distance += spline.Length;
            return math.max(distance, 0.0);
        }

        static void Cross(bool seam, double from, double to, ref TracerEvents events)
        {
            if (seam)
            {
                if (to < from)
                {
                    events.AddCrossing(from, 1.0, false, true);
                    events.AddCrossing(0.0, to, true, true);
                }
                else
                {
                    events.AddCrossing(from, 0.0, false, false);
                    events.AddCrossing(1.0, to, true, false);
                }
                return;
            }
            events.AddCrossing(from, to, false, to > from);
        }
    }
}
