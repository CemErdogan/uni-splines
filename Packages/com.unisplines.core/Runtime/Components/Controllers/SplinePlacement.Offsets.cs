using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public abstract partial class SplinePlacement
    {
        [SerializeField] float3 _offset;
        [SerializeField] bool _randomizeOffset;
        [SerializeField] float3 _minOffset;
        [SerializeField] float3 _maxOffset;
        [SerializeField] float3 _rotation;
        [SerializeField] bool _randomizeRotation;
        [SerializeField] float3 _minRotation;
        [SerializeField] float3 _maxRotation;
        [SerializeField] float3 _scale = new float3(1f);
        [SerializeField] bool _randomizeScale;
        [SerializeField] float3 _minScale = new float3(1f);
        [SerializeField] float3 _maxScale = new float3(1f);
        [SerializeField] bool _uniformScale = true;
        [SerializeField] bool _applyRotation = true;
        [SerializeField] bool _applyScale;
        [SerializeField] bool _shellOffset;
        [SerializeField] bool _rotateByOffset;
        [SerializeField] PlacementRule _offsetRule;
        [SerializeField] PlacementRule _rotationRule;
        [SerializeField] PlacementRule _scaleRule;

        public float3 Offset
        {
            get => _offset;
            set
            {
                if (math.all(_offset == value)) return;
                _offset = value;
                Rebuild();
            }
        }

        public bool RandomizeOffset
        {
            get => _randomizeOffset;
            set
            {
                if (_randomizeOffset == value) return;
                _randomizeOffset = value;
                Rebuild();
            }
        }

        public float3 MinOffset
        {
            get => _minOffset;
            set
            {
                if (math.all(_minOffset == value)) return;
                _minOffset = value;
                Rebuild();
            }
        }

        public float3 MaxOffset
        {
            get => _maxOffset;
            set
            {
                if (math.all(_maxOffset == value)) return;
                _maxOffset = value;
                Rebuild();
            }
        }

        public float3 Rotation
        {
            get => _rotation;
            set
            {
                if (math.all(_rotation == value)) return;
                _rotation = value;
                Rebuild();
            }
        }

        public bool RandomizeRotation
        {
            get => _randomizeRotation;
            set
            {
                if (_randomizeRotation == value) return;
                _randomizeRotation = value;
                Rebuild();
            }
        }

        public float3 MinRotation
        {
            get => _minRotation;
            set
            {
                if (math.all(_minRotation == value)) return;
                _minRotation = value;
                Rebuild();
            }
        }

        public float3 MaxRotation
        {
            get => _maxRotation;
            set
            {
                if (math.all(_maxRotation == value)) return;
                _maxRotation = value;
                Rebuild();
            }
        }

        public float3 Scale
        {
            get => _scale;
            set
            {
                if (math.all(_scale == value)) return;
                _scale = value;
                Rebuild();
            }
        }

        public bool RandomizeScale
        {
            get => _randomizeScale;
            set
            {
                if (_randomizeScale == value) return;
                _randomizeScale = value;
                Rebuild();
            }
        }

        public float3 MinScale
        {
            get => _minScale;
            set
            {
                if (math.all(_minScale == value)) return;
                _minScale = value;
                Rebuild();
            }
        }

        public float3 MaxScale
        {
            get => _maxScale;
            set
            {
                if (math.all(_maxScale == value)) return;
                _maxScale = value;
                Rebuild();
            }
        }

        public bool UniformScale
        {
            get => _uniformScale;
            set
            {
                if (_uniformScale == value) return;
                _uniformScale = value;
                Rebuild();
            }
        }

        public bool ApplyRotation
        {
            get => _applyRotation;
            set
            {
                if (_applyRotation == value) return;
                _applyRotation = value;
                Rebuild();
            }
        }

        public bool ApplyScale
        {
            get => _applyScale;
            set
            {
                if (_applyScale == value) return;
                _applyScale = value;
                Rebuild();
            }
        }

        public bool ShellOffset
        {
            get => _shellOffset;
            set
            {
                if (_shellOffset == value) return;
                _shellOffset = value;
                Rebuild();
            }
        }

        public bool RotateByOffset
        {
            get => _rotateByOffset;
            set
            {
                if (_rotateByOffset == value) return;
                _rotateByOffset = value;
                Rebuild();
            }
        }

        public PlacementRule OffsetRule
        {
            get => _offsetRule;
            set
            {
                if (ReferenceEquals(_offsetRule, value)) return;
                _offsetRule = value;
                Rebuild();
            }
        }

        public PlacementRule RotationRule
        {
            get => _rotationRule;
            set
            {
                if (ReferenceEquals(_rotationRule, value)) return;
                _rotationRule = value;
                Rebuild();
            }
        }

        public PlacementRule ScaleRule
        {
            get => _scaleRule;
            set
            {
                if (ReferenceEquals(_scaleRule, value)) return;
                _scaleRule = value;
                Rebuild();
            }
        }

        void FillOffsets(ref PlacementInput input)
        {
            input.Offset = _offset;
            input.MinOffset = _minOffset;
            input.MaxOffset = _maxOffset;
            input.RandomizeOffset = _randomizeOffset;
            input.Rotation = _rotation;
            input.MinRotation = _minRotation;
            input.MaxRotation = _maxRotation;
            input.RandomizeRotation = _randomizeRotation;
            input.Scale = _scale;
            input.MinScale = _minScale;
            input.MaxScale = _maxScale;
            input.RandomizeScale = _randomizeScale;
            input.UniformScale = _uniformScale;
            input.ApplyRotation = _applyRotation;
            input.ApplyScale = _applyScale;
            input.ShellOffset = _shellOffset;
            input.RotateByOffset = _rotateByOffset;
            input.OffsetRule = RuleOf(_offsetRule);
            input.RotationRule = RuleOf(_rotationRule);
            input.ScaleRule = RuleOf(_scaleRule);
        }

        static RuleData RuleOf(PlacementRule rule)
        {
            return rule != null ? rule.Data : default;
        }
    }
}
