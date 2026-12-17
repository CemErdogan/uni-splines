using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [ExecuteAlways]
    public abstract unsafe partial class SplineConsumer : MonoBehaviour
    {
        [SerializeField] SplineContainer _spline;
        [SerializeField] ClipRange _clip = ClipRange.Full;
        [SerializeField] UpdateMethod _updateMethod = UpdateMethod.Update;
        [SerializeField] bool _autoRebuild = true;
        [SerializeField] bool _buildOnAwake;
        [SerializeField] bool _buildOnEnable;

        NativeList<CurveSample> _samples;
        SplineContainer _subscribed;
        uint _builtVersion;
        bool _dirty;
        bool _enabled;
        bool _awakeBuildPending;
        bool _parked;

        internal int SubscriberIndex = -1;
        [System.NonSerialized] internal int TickList = -1;
        [System.NonSerialized] internal int TickIndex = -1;

        public SplineContainer Spline
        {
            get => _spline;
            set
            {
                if (ReferenceEquals(_spline, value)) return;
                _spline = value;
                if (_enabled) Subscribe();
                MarkDirty();
            }
        }

        public ClipRange Clip
        {
            get => _clip;
            set => SetClipRange(value.From, value.To);
        }

        public double ClipFrom
        {
            get => _clip.From;
            set => SetClipRange(value, _clip.To);
        }

        public double ClipTo
        {
            get => _clip.To;
            set => SetClipRange(_clip.From, value);
        }

        public void SetClipRange(double from, double to)
        {
            from = math.clamp(from, 0.0, 1.0);
            to = math.clamp(to, 0.0, 1.0);
            if (_clip.From == from && _clip.To == to) return;
            _clip = new ClipRange(from, to);
            MarkDirty();
        }

        public UpdateMethod UpdateMethod
        {
            get => _updateMethod;
            set
            {
                if (_updateMethod == value) return;
                _updateMethod = value;
                if (TickList >= 0) SplineSystem.RetrackUser(this);
                else Wake();
            }
        }

        public bool AutoRebuild
        {
            get => _autoRebuild;
            set
            {
                if (_autoRebuild == value) return;
                _autoRebuild = value;
                MarkDirty();
            }
        }

        public bool BuildOnAwake
        {
            get => _buildOnAwake;
            set => _buildOnAwake = value;
        }

        public bool BuildOnEnable
        {
            get => _buildOnEnable;
            set => _buildOnEnable = value;
        }

        internal bool IsDirty => _dirty;

        public int SampleCount => _samples.IsCreated ? _samples.Length : 0;

        protected NativeArray<CurveSample> Samples => _samples.IsCreated ? _samples.AsArray() : default;

        protected virtual bool RunsEveryTick => false;

        protected virtual bool RunsInEditMode => false;

        protected virtual bool UsesSamples => true;

        public void GetSample(int index, out CurveSample sample)
        {
            var count = SampleCount;
            if (count == 0)
            {
                sample = default;
                return;
            }
            sample = _samples[math.clamp(index, 0, count - 1)];
        }

        public void Rebuild()
        {
            MarkDirty();
        }

        public void RebuildImmediate()
        {
            if (_enabled) BuildNow();
        }

        protected virtual void Run()
        {
        }

        protected virtual void Build()
        {
        }

        protected virtual void PostBuild()
        {
        }

        protected virtual void ModifySamples(NativeArray<CurveSample> samples)
        {
        }

        protected virtual void Awake()
        {
            _awakeBuildPending = _buildOnAwake;
        }

        protected virtual void OnEnable()
        {
            _enabled = true;
            AllocateModifiers();
            Subscribe();
            SplineSystem.RetrackUser(this);
            var build = _awakeBuildPending || _buildOnEnable;
            _awakeBuildPending = false;
            if (build) BuildNow();
        }

        protected virtual void OnDisable()
        {
            _parked = false;
            SplineSystem.RemoveUser(this);
            Unsubscribe();
            _enabled = false;
            if (_samples.IsCreated) _samples.Dispose();
            DisposeModifiers();
        }

        protected virtual void OnValidate()
        {
            _clip = new ClipRange(math.clamp(_clip.From, 0.0, 1.0), math.clamp(_clip.To, 0.0, 1.0));
            MarkModifiersChanged();
            MarkDirty();
            if (!_enabled) return;
            Subscribe();
            if (TickList >= 0) SplineSystem.RetrackUser(this);
        }

#if UNITY_EDITOR
        internal bool IsParked => _parked;
#endif

        internal void Wake()
        {
            if (!_parked) return;
            _parked = false;
            if (_enabled) SplineSystem.RetrackUser(this);
        }

        internal void Park()
        {
            if (_parked || !_enabled) return;
            _parked = true;
            SplineSystem.RemoveUser(this);
        }

        void MarkDirty()
        {
            _dirty = true;
            Wake();
        }

        internal void Tick(bool run)
        {
            if (SyncModifiers()) _dirty = true;
            if (_dirty || (_autoRebuild && !ReferenceEquals(_subscribed, null) && _subscribed.CurrentVersion != _builtVersion)) BuildNow();
            if ((run || RunsInEditMode) && RunsEveryTick) Run();
        }

        void BuildNow()
        {
            _dirty = false;
            SyncModifiers();
            _builtVersion = ReferenceEquals(_subscribed, null) ? 0u : _subscribed.CurrentVersion;
#if UNISPLINES_PHASE_TIMING
            var started = SplinePhaseTiming.Now;
#endif
            if (UsesSamples) RefreshSamples();
            else if (_samples.IsCreated) _samples.Clear();
#if UNISPLINES_PHASE_TIMING
            SplinePhaseTiming.Samples += SplinePhaseTiming.Now - started;
#endif
            Build();
            PostBuild();
        }

        void RefreshSamples()
        {
            if (ReferenceEquals(_subscribed, null) || !_subscribed.HasNative)
            {
                if (_samples.IsCreated) _samples.Clear();
                return;
            }
            var native = _subscribed.Native;
            if (!_samples.IsCreated) _samples = new NativeList<CurveSample>(native.SampleCount, Allocator.Persistent);
            var clip = ActiveClip(native.Closed);
            var modifiers = Modifiers;
            fixed (BakedSample* baked = native.BakedSamples)
            fixed (float3* ups = native.SampleUps)
            fixed (float4* colors = native.SampleColors)
            fixed (double* parameters = native.SampleParameters)
            {
                UserSampleBuilder.Build(baked, ups, colors, parameters, native.SampleCount, clip, _samples.GetUnsafeList(), modifiers);
            }
            if (_samples.Length > 0) ModifySamples(_samples.AsArray());
        }

        void Subscribe()
        {
            var target = _spline != null ? _spline : null;
            if (ReferenceEquals(_subscribed, target)) return;
            Unsubscribe();
            _subscribed = target;
            if (!ReferenceEquals(target, null)) target.Register(this);
        }

        void Unsubscribe()
        {
            if (ReferenceEquals(_subscribed, null)) return;
            _subscribed.Unregister(this);
            _subscribed = null;
        }

        ClipRange ActiveClip(bool closed)
        {
            return _clip.Wraps && !closed ? new ClipRange(_clip.From, _clip.From) : _clip;
        }

        ClipRange ActiveClip()
        {
            return ActiveClip(!ReferenceEquals(_spline, null) && _spline.Closed);
        }
    }
}
