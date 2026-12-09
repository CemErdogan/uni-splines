using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Mover")]
    public sealed unsafe class SplineMover : SplineTracker
    {
        [SerializeField] FollowMode _followMode = FollowMode.Uniform;
        [SerializeField] float _speed = 1f;
        [SerializeField] float _duration = 10f;
        [SerializeField] FollowWrap _wrap = FollowWrap.Default;
        [SerializeField] bool _follow = true;
        [SerializeField] bool _startFromProjection;
        bool _started;
        [SerializeField] double _startPosition;
        [SerializeField] SpeedModifier _speedModifier;

        NativeList<SpeedKey> _speedKeys;
        Action<SplineMover> _onEndReached;
        Action<SplineMover> _onBeginningReached;

        public FollowMode FollowMode
        {
            get => _followMode;
            set
            {
                _followMode = value;
                State.FollowMode = value;
            }
        }

        public float Speed
        {
            get => _speed;
            set
            {
                _speed = math.max(value, 0f);
                State.Speed = _speed;
            }
        }

        public float Duration
        {
            get => _duration;
            set
            {
                _duration = math.max(value, 0f);
                State.Duration = _duration;
            }
        }

        public FollowWrap Wrap
        {
            get => _wrap;
            set
            {
                _wrap = value;
                State.Wrap = value;
            }
        }

        public bool Follow
        {
            get => _follow;
            set
            {
                _follow = value;
                State.Follow = value;
            }
        }

        public double StartPosition
        {
            get => _startPosition;
            set
            {
                value = math.clamp(value, 0.0, 1.0);
                if (_startPosition == value) return;
                _startPosition = value;
                Rebuild();
            }
        }

        public bool StartFromProjection
        {
            get => _startFromProjection;
            set
            {
                if (_startFromProjection == value) return;
                _startFromProjection = value;
                Rebuild();
            }
        }

        public SpeedModifier SpeedModifier
        {
            get
            {
                if (_speedModifier == null) _speedModifier = new SpeedModifier { Owner = this, Changed = false };
                return _speedModifier;
            }
        }

        public event Action<SplineMover> OnEndReached
        {
            add
            {
                _onEndReached += value;
                RefreshInterest();
            }
            remove
            {
                _onEndReached -= value;
                RefreshInterest();
            }
        }

        public event Action<SplineMover> OnBeginningReached
        {
            add
            {
                _onBeginningReached += value;
                RefreshInterest();
            }
            remove
            {
                _onBeginningReached -= value;
                RefreshInterest();
            }
        }

        internal override bool CanBatch => true;

        internal override bool HasBoundaryListeners => _onEndReached != null || _onBeginningReached != null;

        public void Move(float distance)
        {
            if (!_started) Begin();
            Execute(new TracerMove(TracerMoveKind.Relative, distance), UseTriggers, true, true);
        }

        protected override void OnEnable()
        {
            if (_speedModifier != null)
            {
                _speedModifier.Owner = this;
                _speedModifier.Changed = true;
            }
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            State.SpeedKeys = null;
            State.SpeedKeyCount = 0;
            if (_speedKeys.IsCreated) _speedKeys.Dispose();
        }

        protected override void OnValidate()
        {
            _speed = math.max(_speed, 0f);
            _duration = math.max(_duration, 0f);
            _startPosition = math.clamp(_startPosition, 0.0, 1.0);
            MarkChanged(_speedModifier);
            base.OnValidate();
        }

        internal override void PushSettings(ref TracerState state)
        {
            state.Kind = TracerKind.Follower;
            state.FollowMode = _followMode;
            state.Speed = _speed;
            state.Duration = _duration;
            state.Wrap = _wrap;
            state.Follow = _follow;
            state.SpeedKeys = _speedKeys.IsCreated ? (SpeedKey*)_speedKeys.GetUnsafeReadOnlyPtr() : null;
            state.SpeedKeyCount = _speedKeys.IsCreated ? _speedKeys.Length : 0;
            state.SpeedBlend = BlendOf(_speedModifier);
        }

        internal override void Sync()
        {
            if (!_started) Begin();
            if (IsChanged(_speedModifier) && IsEnabled) UploadSpeedKeys();
        }

        internal override void RaiseBoundary(bool end)
        {
            if (end) _onEndReached?.Invoke(this);
            else _onBeginningReached?.Invoke(this);
        }

        protected override void Preview()
        {
            Place();
        }

        protected override void Teleported()
        {
            _started = true;
        }

        void Begin()
        {
            var spline = Spline;
            if (ReferenceEquals(spline, null) || !spline.HasNative) return;
            _started = true;
            Place();
        }

        void Place()
        {
            var percent = _startPosition;
            if (_startFromProjection)
            {
                Project(CachedTransform.position, out var sample);
                percent = sample.Percent;
            }
            Execute(new TracerMove(TracerMoveKind.Percent, percent), false, false, false);
        }

        void UploadSpeedKeys()
        {
            Upload(_speedModifier, ref _speedKeys);
            ref var state = ref State;
            state.SpeedKeys = _speedKeys.IsCreated ? (SpeedKey*)_speedKeys.GetUnsafeReadOnlyPtr() : null;
            state.SpeedKeyCount = _speedKeys.IsCreated ? _speedKeys.Length : 0;
            state.SpeedBlend = _speedModifier.Blend;
        }
    }
}
