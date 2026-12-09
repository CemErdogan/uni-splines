using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public abstract unsafe partial class SplinePlacement : SplineConsumer
    {
        const double FullSpan = 1.0 - 1e-9;

        [SerializeField] SpawnMethod _spawnMethod = SpawnMethod.Count;
        [SerializeField] int _count = 10;
        [SerializeField] Positioning _positioning = Positioning.Stretch;
        [SerializeField] bool _uniform = true;
        [SerializeField] double _evaluateOffset;
        [SerializeField] float _minObjectDistance = 1f;
        [SerializeField] float _maxObjectDistance = 1f;
        [SerializeField] uint _seed = 1;

        NativeList<PlacementPose> _poses;
        NativeList<float3> _custom;

        public SpawnMethod SpawnMethod
        {
            get => _spawnMethod;
            set
            {
                if (_spawnMethod == value) return;
                _spawnMethod = value;
                Rebuild();
            }
        }

        public int Count
        {
            get => _count;
            set
            {
                value = math.max(value, 0);
                if (_count == value) return;
                _count = value;
                Rebuild();
            }
        }

        public Positioning Positioning
        {
            get => _positioning;
            set
            {
                if (_positioning == value) return;
                _positioning = value;
                Rebuild();
            }
        }

        public bool Uniform
        {
            get => _uniform;
            set
            {
                if (_uniform == value) return;
                _uniform = value;
                Rebuild();
            }
        }

        public double EvaluateOffset
        {
            get => _evaluateOffset;
            set
            {
                if (_evaluateOffset == value) return;
                _evaluateOffset = value;
                Rebuild();
            }
        }

        public float MinObjectDistance
        {
            get => _minObjectDistance;
            set
            {
                value = math.max(value, 0f);
                if (_minObjectDistance == value) return;
                _minObjectDistance = value;
                Rebuild();
            }
        }

        public float MaxObjectDistance
        {
            get => _maxObjectDistance;
            set
            {
                value = math.max(value, 0f);
                if (_maxObjectDistance == value) return;
                _maxObjectDistance = value;
                Rebuild();
            }
        }

        public uint Seed
        {
            get => _seed;
            set
            {
                if (_seed == value) return;
                _seed = value;
                Rebuild();
            }
        }

        public int PoseCount => _poses.IsCreated ? _poses.Length : 0;

        public PlacementPose GetPose(int index)
        {
            var count = PoseCount;
            return count == 0 ? default : _poses[math.clamp(index, 0, count - 1)];
        }

        internal NativeArray<PlacementPose> Poses => _poses.IsCreated ? _poses.AsArray() : default;

        protected override bool UsesSamples => false;

        protected virtual int TargetCount => _spawnMethod == SpawnMethod.PerPoint ? ControlPointCount : _count;

        protected int ControlPointCount => Spline != null ? Spline.PointCount : 0;

        protected override void OnEnable()
        {
            _poses = new NativeList<PlacementPose>(0, Allocator.Persistent);
            _custom = new NativeList<float3>(0, Allocator.Persistent);
            Rebuild();
            base.OnEnable();
            Register();
        }

        protected override void OnDisable()
        {
            Unregister();
            base.OnDisable();
            if (_poses.IsCreated) _poses.Dispose();
            if (_custom.IsCreated) _custom.Dispose();
        }

        protected override void OnValidate()
        {
            _count = math.max(_count, 0);
            _minObjectDistance = math.max(_minObjectDistance, 0f);
            _maxObjectDistance = math.max(_maxObjectDistance, 0f);
            base.OnValidate();
        }

        protected int ComputePoses(int count, float4x4* matrices, float3 meshCenter, float3 meshExtents, out Bounds bounds)
        {
            bounds = default;
            RecordRuleVersions();
            if (!_poses.IsCreated) return 0;
            var spline = Spline;
            if (count <= 0 || spline == null || !spline.isActiveAndEnabled || spline.PointCount < 2)
            {
                _poses.Clear();
                return 0;
            }
            _poses.ResizeUninitialized(count);
            var input = BuildInput(spline, meshCenter, meshExtents);
            var custom = FillCustomRules(count, ref input);
            var native = spline.Native;
            PlacementBuilder.Build(native, &input, count, custom, _poses.GetUnsafePtr(), matrices, out var visible, out var min, out var max);
            if (visible > 0) bounds.SetMinMax(min, max);
            return visible;
        }

        PlacementInput BuildInput(SplineContainer spline, float3 meshCenter, float3 meshExtents)
        {
            var closed = spline.Closed;
            var clip = Clip;
            if (clip.Wraps && !closed) clip = new ClipRange(clip.From, clip.From);
            var input = new PlacementInput
            {
                Clip = clip,
                Closed = closed,
                FullLoop = closed && clip.Span >= FullSpan,
                Origin = spline.GetDistance(clip.From),
                ClipLength = CalculateLength(),
                SpawnMethod = _spawnMethod,
                Positioning = _positioning,
                Uniform = _uniform,
                EvaluateOffset = _evaluateOffset,
                MinDistance = _minObjectDistance,
                MaxDistance = _maxObjectDistance,
                Seed = _seed,
                MeshCenter = meshCenter,
                MeshExtents = meshExtents,
                Modifiers = ModifierView
            };
            FillOffsets(ref input);
            return input;
        }

        float3* FillCustomRules(int count, ref PlacementInput input)
        {
            var offsetCustom = input.OffsetRule.Kind == RuleKind.Custom;
            var rotationCustom = input.RotationRule.Kind == RuleKind.Custom;
            var scaleCustom = input.ScaleRule.Kind == RuleKind.Custom;
            if (!offsetCustom && !rotationCustom && !scaleCustom) return null;
            _custom.ResizeUninitialized(count * 3);
            var custom = _custom.GetUnsafePtr();
            for (var i = 0; i < count; i++)
            {
                if (offsetCustom) custom[i] = _offsetRule.GetOffset(i, count);
                if (rotationCustom) custom[count + i] = _rotationRule.GetRotation(i, count);
                if (scaleCustom) custom[2 * count + i] = _scaleRule.GetScale(i, count);
            }
            return custom;
        }
    }
}
