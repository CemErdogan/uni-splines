using UnityEngine;

namespace UniSplines
{
    [CreateAssetMenu(menuName = "UniSplines/Placement Rules/Sine", fileName = "SineRule")]
    public sealed class SineRule : PlacementRule
    {
        [SerializeField] Vector3 _axis = Vector3.up;
        [SerializeField] float _amplitude = 1f;
        [SerializeField] float _frequency = 1f;
        [SerializeField] float _phase;

        public Vector3 Axis
        {
            get => _axis;
            set
            {
                if (_axis == value) return;
                _axis = value;
                NotifyChanged();
            }
        }

        public float Amplitude
        {
            get => _amplitude;
            set
            {
                if (_amplitude == value) return;
                _amplitude = value;
                NotifyChanged();
            }
        }

        public float Frequency
        {
            get => _frequency;
            set
            {
                if (_frequency == value) return;
                _frequency = value;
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

        internal override RuleData Data => new RuleData { Kind = RuleKind.Sine, Axis = _axis, Amplitude = _amplitude, Frequency = _frequency, Phase = _phase };
    }
}
