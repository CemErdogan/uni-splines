using UnityEngine;

namespace UniSplines
{
    [CreateAssetMenu(menuName = "UniSplines/Placement Rules/Spiral", fileName = "SpiralRule")]
    public sealed class SpiralRule : PlacementRule
    {
        [SerializeField] float _radius = 1f;
        [SerializeField] float _turns = 1f;
        [SerializeField] float _phase;

        public float Radius
        {
            get => _radius;
            set
            {
                if (_radius == value) return;
                _radius = value;
                NotifyChanged();
            }
        }

        public float Turns
        {
            get => _turns;
            set
            {
                if (_turns == value) return;
                _turns = value;
                NotifyChanged();
            }
        }

        public float Phase
        {
            get => _phase;
            set
            {
                if (_phase == value) return;
                _phase = value;
                NotifyChanged();
            }
        }

        internal override RuleData Data => new RuleData { Kind = RuleKind.Spiral, Amplitude = _radius, Frequency = _turns, Phase = _phase };
    }
}
