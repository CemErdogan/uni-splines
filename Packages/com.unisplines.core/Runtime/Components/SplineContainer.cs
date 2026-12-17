using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("UniSplines/Spline Container")]
    public sealed partial class SplineContainer : MonoBehaviour, ISerializationCallbackReceiver
    {
        const float MinAdaptiveAngle = 0.01f;
        const float MaxAdaptiveAngle = 180f;

        [SerializeField] ControlPoint[] _points = Array.Empty<ControlPoint>();
        [SerializeField] SplineType _type = SplineType.CatmullRom;
        [SerializeField] SplineSpace _space = SplineSpace.Local;
        [SerializeField] SampleMode _sampleMode = SampleMode.Parametric;
        [SerializeField] int _sampleRate = 10;
        [SerializeField] float _adaptiveAngle = 5f;
        [SerializeField] bool _closed;
        [SerializeField] float _knotParameterization = 0.5f;
        [SerializeField] bool _linearAverageDirection;
        [SerializeField] bool _is2D;
        [SerializeField] bool _refineArcLength;
        [SerializeField] bool _bakeSamples = true;
        [SerializeField] FrameMode _frameMode = FrameMode.Interpolated;
        [SerializeField] UpdateMode _updateMode = UpdateMode.Update;
        [SerializeField] AnimationCurve _valueEase;
        [SerializeField] AnimationCurve _normalEase;
        [SerializeField] Color _color = Color.white;
        [SerializeField] bool _alwaysDraw;
        [SerializeField] float _drawThickness = 1f;

#if UNITY_EDITOR
        internal static int LiveNativeCount;
#endif

        readonly List<SplineConsumer> _subscribers = new List<SplineConsumer>();
        NativeSpline _native;
        Transform _transform;
        float4x4 _pushedMatrix;
        bool _dirty;
        bool _resync;
        bool _pointsDiverged;
        uint _version;

        [NonSerialized] internal int QueueIndex = -1;
        [NonSerialized] internal int TrackList = -1;
        [NonSerialized] internal int TrackIndex = -1;
        [NonSerialized] internal int CellsIndex = -1;

        public uint Version => _version;

        public SplineType Type
        {
            get => _type;
            set
            {
                if (_type == value) return;
                _type = value;
                if (!_native.IsCreated) return;
                _native.Type = value;
                MarkDirty();
            }
        }

        public SplineSpace Space
        {
            get => _space;
            set
            {
                if (_space == value) return;
                _space = value;
                ConvertStoredPoints(value == SplineSpace.World);
                if (!_native.IsCreated) return;
                PushTransform();
                SplineSystem.Retrack(this);
                MarkDirty();
            }
        }

        public SampleMode SampleMode
        {
            get => _sampleMode;
            set
            {
                if (_sampleMode == value) return;
                _sampleMode = value;
                if (!_native.IsCreated) return;
                _native.SampleMode = value;
                MarkDirty();
            }
        }

        public int SampleRate
        {
            get => _sampleRate;
            set
            {
                value = math.max(value, 1);
                if (_sampleRate == value) return;
                _sampleRate = value;
                if (!_native.IsCreated) return;
                _native.SampleRate = value;
                MarkDirty();
            }
        }

        public float AdaptiveAngle
        {
            get => _adaptiveAngle;
            set
            {
                value = math.clamp(value, MinAdaptiveAngle, MaxAdaptiveAngle);
                if (_adaptiveAngle == value) return;
                _adaptiveAngle = value;
                if (!_native.IsCreated) return;
                _native.AdaptiveAngle = value;
                MarkDirty();
            }
        }

        public bool Closed
        {
            get => _closed;
            set
            {
                if (_closed == value) return;
                _closed = value;
                if (!_native.IsCreated) return;
                _native.Closed = value;
                MarkDirty();
            }
        }

        public float KnotParameterization
        {
            get => _knotParameterization;
            set
            {
                value = math.saturate(value);
                if (_knotParameterization == value) return;
                _knotParameterization = value;
                if (!_native.IsCreated) return;
                _native.KnotParameterization = value;
                MarkDirty();
            }
        }

        public bool LinearAverageDirection
        {
            get => _linearAverageDirection;
            set
            {
                if (_linearAverageDirection == value) return;
                _linearAverageDirection = value;
                if (!_native.IsCreated) return;
                _native.LinearAverageDirection = value;
                MarkDirty();
            }
        }

        public bool Is2D
        {
            get => _is2D;
            set
            {
                if (_is2D == value) return;
                _is2D = value;
                if (!_native.IsCreated) return;
                _native.Is2D = value;
                MarkDirty();
            }
        }

        public bool RefineArcLength
        {
            get => _refineArcLength;
            set
            {
                if (_refineArcLength == value) return;
                _refineArcLength = value;
                if (!_native.IsCreated) return;
                _native.RefineArcLength = value;
                MarkDirty();
            }
        }

        public bool BakeSamples
        {
            get => _bakeSamples;
            set
            {
                if (_bakeSamples == value) return;
                _bakeSamples = value;
                if (!_native.IsCreated) return;
                _native.BakeSamples = value;
                MarkDirty();
            }
        }

        public FrameMode FrameMode
        {
            get => _frameMode;
            set
            {
                if (_frameMode == value) return;
                _frameMode = value;
                if (!_native.IsCreated) return;
                _native.FrameMode = value;
                MarkDirty();
            }
        }

        public UpdateMode UpdateMode
        {
            get => _updateMode;
            set
            {
                if (_updateMode == value) return;
                _updateMode = value;
                if (!_native.IsCreated) return;
                SplineSystem.Retrack(this);
                if (_dirty && value != UpdateMode.None) SplineSystem.Enqueue(this);
            }
        }

        public AnimationCurve ValueEase
        {
            get => _valueEase;
            set
            {
                _valueEase = value;
                if (!_native.IsCreated) return;
                PushEase();
                MarkDirty();
            }
        }

        public AnimationCurve NormalEase
        {
            get => _normalEase;
            set
            {
                _normalEase = value;
                if (!_native.IsCreated) return;
                PushEase();
                MarkDirty();
            }
        }

        public Color Color
        {
            get => _color;
            set => _color = value;
        }

        public bool AlwaysDraw
        {
            get => _alwaysDraw;
            set => _alwaysDraw = value;
        }

        public float DrawThickness
        {
            get => _drawThickness;
            set => _drawThickness = value;
        }

        public NativeSpline Native
        {
            get
            {
                if (_dirty) Flush();
                else if (CellsIndex >= 0) HealCells();
                return _native;
            }
        }

        public int SubscriberCount => _subscribers.Count;

        public SplineConsumer GetSubscriber(int index)
        {
            return (uint)index < (uint)_subscribers.Count ? _subscribers[index] : null;
        }

        public bool IsSubscribed(SplineConsumer consumer)
        {
            if (ReferenceEquals(consumer, null)) return false;
            var index = consumer.SubscriberIndex;
            return (uint)index < (uint)_subscribers.Count && ReferenceEquals(_subscribers[index], consumer);
        }

        internal void Register(SplineConsumer consumer)
        {
            if (ReferenceEquals(consumer, null) || IsSubscribed(consumer)) return;
            consumer.SubscriberIndex = _subscribers.Count;
            _subscribers.Add(consumer);
            if (CellsIndex < 0 || !ReadsDistance(consumer)) return;
            _native.FillMissingCells();
            SplineSystem.TrackCells(this, false);
        }

        internal void Unregister(SplineConsumer consumer)
        {
            if (!IsSubscribed(consumer)) return;
            var index = consumer.SubscriberIndex;
            var last = _subscribers.Count - 1;
            var moved = _subscribers[last];
            _subscribers[index] = moved;
            moved.SubscriberIndex = index;
            _subscribers.RemoveAt(last);
            consumer.SubscriberIndex = -1;
        }

        public void Rebuild()
        {
            if (!_native.IsCreated) return;
            _dirty = true;
            SplineSystem.Enqueue(this);
        }

        public void RebuildImmediate()
        {
            if (!_native.IsCreated) return;
            Flush();
        }

        void OnEnable()
        {
            _transform = transform;
            _native = new NativeSpline(Allocator.Persistent);
#if UNITY_EDITOR
            LiveNativeCount++;
#endif
            PushSettings();
            PushEase();
            PushTransform();
            _native.SetPoints(_points);
            _native.Rebuild();
            _dirty = false;
            _resync = false;
            _pointsDiverged = false;
            _version++;
            SplineSystem.Add(this);
            RebuildSubscribers();
        }

        void OnDisable()
        {
            SplineSystem.Remove(this);
            if (!_native.IsCreated) return;
            if (_pointsDiverged) StoreNativePoints();
            _native.Dispose();
            _polyline.Dispose();
#if UNITY_EDITOR
            LiveNativeCount--;
#endif
            _dirty = false;
            _resync = false;
            RebuildSubscribers();
        }

        void RebuildSubscribers()
        {
            for (var i = 0; i < _subscribers.Count; i++)
            {
                var user = _subscribers[i];
                if (!ReferenceEquals(user, null)) user.Rebuild();
            }
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
            if (_pointsDiverged && _native.IsCreated) StoreNativePoints();
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
        }

        void OnValidate()
        {
            if (!_native.IsCreated) return;
            _resync = true;
            MarkDirty();
        }

        internal bool IsDirty => _dirty;

        internal uint CurrentVersion
        {
            get
            {
                if (_dirty) Flush();
                return _version;
            }
        }

        internal bool TransformMoved => MovedFrom(CachedTransform.localToWorldMatrix);

        internal bool MovedFrom(in float4x4 matrix)
        {
            return !SplineMath.Same(matrix, _pushedMatrix);
        }

        internal bool HasNative => _native.IsCreated;

        internal bool TracksTransform => _native.IsCreated && _space == SplineSpace.Local && _updateMode != UpdateMode.None;

        internal int RebuildCost => _native.PointCount * _sampleRate;

        internal Transform CachedTransform => ReferenceEquals(_transform, null) ? _transform = transform : _transform;

        internal NativeSpline NativeHandle => _native;

        internal void SyncTransform()
        {
            PushTransform();
            MarkDirty();
            if (_nodes.Count != 0) SyncNodes();
        }

        internal void Flush()
        {
            PrepareRebuild();
            FinishRebuild(_native.Rebuild());
        }

        internal void PrepareRebuild()
        {
            _dirty = false;
            _native.InverseCells = ReadsDistance();
            if (_resync) ApplySerialized();
            PushTransform();
        }

        bool ReadsDistance()
        {
            if (_subscribers.Count == 0) return true;
            for (var i = 0; i < _subscribers.Count; i++)
            {
                if (ReadsDistance(_subscribers[i])) return true;
            }
            return false;
        }

        static bool ReadsDistance(SplineConsumer consumer)
        {
            if (!(consumer is SplineMeshGenerator generator) || generator is SplineLoft) return true;
            return generator.UVMode == UVMode.UniformClamp && generator.ClipFrom > 0.0;
        }

        internal void FinishRebuild(bool changed)
        {
            if (changed) _version++;
            SplineSystem.TrackCells(this, _native.MissingCells);
        }

        internal void HealCells()
        {
            if (!_native.CellsDemanded) return;
            _native.FillMissingCells();
            SplineSystem.TrackCells(this, false);
        }

        void MarkDirty()
        {
            if (_dirty) return;
            _dirty = true;
            if (_updateMode != UpdateMode.None) SplineSystem.Enqueue(this);
        }

        bool Ready()
        {
            if (_dirty) Flush();
            else if (CellsIndex >= 0) HealCells();
            return _native.IsCreated;
        }

        void ApplySerialized()
        {
            _resync = false;
            PushSettings();
            PushEase();
            if (!Application.isPlaying) _native.SetPoints(_points);
            SplineSystem.Retrack(this);
            if (_nodes.Count != 0) SyncNodes();
        }

        void PushSettings()
        {
            _native.Type = _type;
            _native.SampleMode = _sampleMode;
            _native.SampleRate = _sampleRate;
            _native.AdaptiveAngle = _adaptiveAngle;
            _native.Closed = _closed;
            _native.KnotParameterization = _knotParameterization;
            _native.LinearAverageDirection = _linearAverageDirection;
            _native.Is2D = _is2D;
            _native.RefineArcLength = _refineArcLength;
            _native.BakeSamples = _bakeSamples;
            _native.FrameMode = _frameMode;
        }

        void PushTransform()
        {
            _pushedMatrix = CachedTransform.localToWorldMatrix;
            _native.SetTransform(_space == SplineSpace.Local ? _pushedMatrix : float4x4.identity);
        }

        void PushEase()
        {
            Span<float> table = stackalloc float[CurveTable.EaseSize];
            _native.SetValueEase(BakeEase(_valueEase, table));
            _native.SetNormalEase(BakeEase(_normalEase, table));
        }

        static ReadOnlySpan<float> BakeEase(AnimationCurve curve, Span<float> table)
        {
            if (curve == null || curve.length < 2) return ReadOnlySpan<float>.Empty;
            CurveTable.Bake(curve, table);
            return table;
        }
    }
}
