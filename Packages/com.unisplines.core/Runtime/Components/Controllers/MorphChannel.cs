using System;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    sealed class MorphChannel
    {
        [SerializeField] string _name;
        [SerializeField] ControlPoint[] _points = Array.Empty<ControlPoint>();
        [SerializeField] float _weight;
        [SerializeField] MorphInterpolation _interpolation = MorphInterpolation.Linear;
        [SerializeField] AnimationCurve _curve;

        public MorphChannel(string name)
        {
            _name = name;
        }

        public string Name
        {
            get => _name;
            set => _name = value;
        }

        public ControlPoint[] Points
        {
            get => _points ?? Array.Empty<ControlPoint>();
            set => _points = value;
        }

        public float Weight
        {
            get => _weight;
            set => _weight = value;
        }

        public MorphInterpolation Interpolation
        {
            get => _interpolation;
            set => _interpolation = value;
        }

        public AnimationCurve Curve
        {
            get => _curve;
            set => _curve = value;
        }

        public float EffectiveWeight
        {
            get
            {
                var weight = Mathf.Clamp01(_weight);
                return _curve != null && _curve.length > 0 ? _curve.Evaluate(weight) : weight;
            }
        }
    }
}
