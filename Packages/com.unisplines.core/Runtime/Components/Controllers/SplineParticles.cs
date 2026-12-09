using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.ParticleSystemJobs;

namespace UniSplines
{
    [RequireComponent(typeof(ParticleSystem))]
    [AddComponentMenu("UniSplines/Spline Particles")]
    public sealed unsafe class SplineParticles : SplineConsumer
    {
        const int BatchSize = 256;

        static readonly List<Vector4> EmptyStream = new List<Vector4>();

        [SerializeField] EmitPoint _emitPoint = EmitPoint.Random;
        [SerializeField] MotionType _motionType = MotionType.UseParticleSystem;
        [SerializeField] bool _applySampleSize;
        [SerializeField] bool _applySampleColor;
        [SerializeField] ParticleSystemCustomData _customDataStream = ParticleSystemCustomData.Custom1;

        ParticleSystem _system;
        NativeList<ParticlePathPoint> _path;
        float _pathLength;
        JobHandle _handle;

#if UNITY_EDITOR
        internal int ScheduleCount;
#endif

        public EmitPoint EmitPoint
        {
            get => _emitPoint;
            set => _emitPoint = value;
        }

        public MotionType MotionType
        {
            get => _motionType;
            set => _motionType = value;
        }

        public bool ApplySampleSize
        {
            get => _applySampleSize;
            set => _applySampleSize = value;
        }

        public bool ApplySampleColor
        {
            get => _applySampleColor;
            set => _applySampleColor = value;
        }

        public ParticleSystemCustomData CustomDataStream
        {
            get => _customDataStream;
            set
            {
                if (_customDataStream == value) return;
                CompleteJob();
                _customDataStream = value;
                EnableStream();
            }
        }

        public ParticleSystem ParticleSystem => _system;

        protected override void OnEnable()
        {
            _system = GetComponent<ParticleSystem>();
            _path = new NativeList<ParticlePathPoint>(0, Allocator.Persistent);
            _pathLength = 0f;
            EnableStream();
            Rebuild();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            CompleteJob();
            base.OnDisable();
            if (_path.IsCreated) _path.Dispose();
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            if (_path.IsCreated) EnableStream();
        }

        protected override void Build()
        {
            CompleteJob();
            var samples = Samples;
            var count = samples.IsCreated ? samples.Length : 0;
            _path.ResizeUninitialized(count);
            _pathLength = 0f;
            if (count > 0) ParticlePath.Fill((CurveSample*)samples.GetUnsafeReadOnlyPtr(), count, _path.GetUnsafePtr(), out _pathLength);
        }

        void OnParticleUpdateJobScheduled()
        {
            if (!_path.IsCreated || _path.Length == 0 || ReferenceEquals(_system, null)) return;
            var module = _system.customData;
            if (module.enabled && module.GetMode(_customDataStream) != ParticleSystemCustomDataMode.Disabled) return;
            var main = _system.main;
            var job = new SplineParticleJob
            {
                Path = _path.AsArray(),
                Length = _pathLength,
                WorldToSimulation = WorldToSimulation(main),
                EmitPoint = _emitPoint,
                MotionType = _motionType,
                ApplySize = (byte)(_applySampleSize ? 1 : 0),
                ApplyColor = (byte)(_applySampleColor ? 1 : 0),
                SecondStream = (byte)(_customDataStream == ParticleSystemCustomData.Custom2 ? 1 : 0),
                Capacity = main.maxParticles
            };
            _handle = job.ScheduleBatch(_system, BatchSize, _handle);
#if UNITY_EDITOR
            ScheduleCount++;
#endif
        }

        float4x4 WorldToSimulation(ParticleSystem.MainModule main)
        {
            switch (main.simulationSpace)
            {
                case ParticleSystemSimulationSpace.Local:
                    var local = _system.transform;
                    if (main.scalingMode == ParticleSystemScalingMode.Hierarchy) return local.worldToLocalMatrix;
                    var scale = main.scalingMode == ParticleSystemScalingMode.Local ? (float3)local.localScale : new float3(1f);
                    return math.inverse(float4x4.TRS(local.position, local.rotation, scale));
                case ParticleSystemSimulationSpace.Custom:
                    var custom = main.customSimulationSpace;
                    return custom != null ? (float4x4)custom.worldToLocalMatrix : float4x4.identity;
                default:
                    return float4x4.identity;
            }
        }

        void EnableStream()
        {
            if (ReferenceEquals(_system, null)) return;
            _system.SetCustomParticleData(EmptyStream, _customDataStream);
        }

        void CompleteJob()
        {
            _handle.Complete();
            _handle = default;
        }
    }
}
