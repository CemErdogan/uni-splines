using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Anchor")]
    public sealed class SplineAnchor : SplineTracker
    {
        const int MaxChainDepth = 64;

        [SerializeField] PositionMode _mode = PositionMode.Percent;
        [SerializeField] double _position;
        [SerializeField] SplineTracker _followTarget;
        [SerializeField] float _followOffset;

        public PositionMode Mode
        {
            get => _mode;
            set
            {
                _mode = value;
                State.TargetIsPercent = value == PositionMode.Percent;
            }
        }

        public double Position
        {
            get => _position;
            set
            {
                _position = math.max(value, 0.0);
                State.Target = _position;
            }
        }

        public SplineTracker FollowTarget
        {
            get => _followTarget;
            set
            {
                _followTarget = ReferenceEquals(value, this) ? null : value;
                Wake();
            }
        }

        public float FollowOffset
        {
            get => _followOffset;
            set => _followOffset = value;
        }

        bool Following => !ReferenceEquals(_followTarget, null) && _followTarget != null;

        internal override bool CanBatch => !Following;

        protected override void OnValidate()
        {
            _position = math.max(_position, 0.0);
            if (ReferenceEquals(_followTarget, this)) _followTarget = null;
            base.OnValidate();
        }

        internal override void PushSettings(ref TracerState state)
        {
            state.Kind = TracerKind.Positioner;
            state.Target = _position;
            state.TargetIsPercent = _mode == PositionMode.Percent;
        }

        protected override void Run()
        {
            if (!Prepare()) return;
            if (Following)
            {
                TracerBatch.AddLate(this, (int)UpdateMethod);
                return;
            }
            TracerBatch.RemoveLate(this);
            if (BatchIndex >= 0)
            {
                ParkIfIdle();
                return;
            }
            Execute(new TracerMove(TracerMoveKind.Auto, 0.0, Time.deltaTime), UseTriggers, true, false);
        }

        internal override void RunLate()
        {
            if (!Following)
            {
                TracerBatch.RemoveLate(this);
                return;
            }
            Trail(UseTriggers, true);
        }

        protected override void Preview()
        {
            if (Following) Trail(false, false);
            else base.Preview();
        }

        protected override void Teleported()
        {
            ref var state = ref State;
            _position = _mode == PositionMode.Percent ? state.Sample.Percent : state.Distance;
            state.Target = _position;
        }

        internal override double ChainDistance(int depth)
        {
            if (!Following || depth >= MaxChainDepth) return State.Distance;
            return _followTarget.ChainDistance(depth + 1) + _followOffset;
        }

        internal override int ChainDirection(int depth)
        {
            if (!Following || depth >= MaxChainDepth) return base.ChainDirection(depth);
            return _followTarget.ChainDirection(depth + 1);
        }

        void Trail(bool triggers, bool nodes)
        {
            var target = ChainDistance(0);
            State.Direction = ChainDirection(0);
            Execute(new TracerMove(TracerMoveKind.Nearest, target), triggers, nodes, false);
        }
    }
}
