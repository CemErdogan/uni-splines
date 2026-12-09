using System.Collections.Generic;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Length")]
    public sealed class SplineLength : SplineConsumer
    {
        [SerializeField] List<LengthEvent> _events = new List<LengthEvent>();

        float _length;
        bool _measured;

        public float Length => _length;

        public List<LengthEvent> Events => _events;

        protected override bool UsesSamples => false;

        protected override void OnEnable()
        {
            Rebuild();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _measured = false;
        }

        protected override void Build()
        {
            var previous = _length;
            var measurable = Spline != null && Spline.isActiveAndEnabled;
            _length = measurable ? CalculateLength() : 0f;
            if (!_measured)
            {
                _measured = measurable;
                return;
            }
            if (previous == _length) return;
            for (var i = 0; i < _events.Count; i++) _events[i]?.Check(previous, _length);
        }
    }
}
