using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    public sealed class MotionSettings
    {
        [SerializeField] bool3 _applyPosition = new bool3(true);
        [SerializeField] bool3 _applyRotation = new bool3(true);
        [SerializeField] bool3 _applyScale = new bool3(false);
        [SerializeField] float2 _offset;
        [SerializeField] float3 _rotationOffset;
        [SerializeField] float3 _baseScale = new float3(1f);
        [SerializeField] bool _is2D;
        [SerializeField] bool _retainLocalPosition;
        [SerializeField] bool _retainLocalRotation;
        [SerializeField] VelocityMode _velocityMode = VelocityMode.Zero;

        bool _changed = true;

        [NonSerialized] internal SplineTracker Owner;

        internal bool Changed
        {
            get => _changed;
            set
            {
                _changed = value;
                if (value && !ReferenceEquals(Owner, null)) Owner.Wake();
            }
        }

        public bool3 ApplyPosition
        {
            get => _applyPosition;
            set
            {
                if (math.all(_applyPosition == value)) return;
                _applyPosition = value;
                Changed = true;
            }
        }

        public bool3 ApplyRotation
        {
            get => _applyRotation;
            set
            {
                if (math.all(_applyRotation == value)) return;
                _applyRotation = value;
                Changed = true;
            }
        }

        public bool3 ApplyScale
        {
            get => _applyScale;
            set
            {
                if (math.all(_applyScale == value)) return;
                _applyScale = value;
                Changed = true;
            }
        }

        public float2 Offset
        {
            get => _offset;
            set
            {
                if (math.all(_offset == value)) return;
                _offset = value;
                Changed = true;
            }
        }

        public float3 RotationOffset
        {
            get => _rotationOffset;
            set
            {
                if (math.all(_rotationOffset == value)) return;
                _rotationOffset = value;
                Changed = true;
            }
        }

        public float3 BaseScale
        {
            get => _baseScale;
            set
            {
                if (math.all(_baseScale == value)) return;
                _baseScale = value;
                Changed = true;
            }
        }

        public bool Is2D
        {
            get => _is2D;
            set
            {
                if (_is2D == value) return;
                _is2D = value;
                Changed = true;
            }
        }

        public bool RetainLocalPosition
        {
            get => _retainLocalPosition;
            set
            {
                if (_retainLocalPosition == value) return;
                _retainLocalPosition = value;
                Changed = true;
            }
        }

        public bool RetainLocalRotation
        {
            get => _retainLocalRotation;
            set
            {
                if (_retainLocalRotation == value) return;
                _retainLocalRotation = value;
                Changed = true;
            }
        }

        public VelocityMode VelocityMode
        {
            get => _velocityMode;
            set => _velocityMode = value;
        }

        internal MotionData ToData()
        {
            return new MotionData
            {
                ApplyPosition = _applyPosition,
                ApplyRotation = _applyRotation,
                ApplyScale = _applyScale,
                Offset = _offset,
                RotationOffset = quaternion.EulerZXY(math.radians(_rotationOffset)),
                BaseScale = _baseScale,
                Is2D = _is2D,
                RetainPosition = _retainLocalPosition,
                RetainRotation = _retainLocalRotation
            };
        }
    }

    struct MotionData
    {
        public bool3 ApplyPosition;
        public bool3 ApplyRotation;
        public bool3 ApplyScale;
        public float2 Offset;
        public quaternion RotationOffset;
        public float3 BaseScale;
        public bool Is2D;
        public bool RetainPosition;
        public bool RetainRotation;

        public bool ReadsPosition => RetainPosition || !math.all(ApplyPosition);

        public bool ReadsRotation => RetainRotation || !math.all(ApplyRotation);

        public bool WritesScale => math.any(ApplyScale);
    }
}
