using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public abstract unsafe partial class SplineTracker : SplineConsumer
    {
        [SerializeField] Direction _direction = Direction.Forward;
        [SerializeField] PhysicsMode _physicsMode = PhysicsMode.Transform;
        [SerializeField] MotionSettings _motion;
        [SerializeField] bool _applyDirectionRotation = true;
        [SerializeField] bool _useTriggers;
        bool _bodyResolved;
        [SerializeField] int _triggerGroup;

        static readonly MotionSettings DefaultMotion = new MotionSettings();

        TracerState _state;
        float3 _travelForward;
        SplineContainer _bound;

        [System.NonSerialized] internal int BatchPhase = -1;
        [System.NonSerialized] internal int BatchIndex = -1;
        [System.NonSerialized] internal int BatchSlot = -1;
        [System.NonSerialized] internal int LatePhase = -1;
        [System.NonSerialized] internal int LateIndex = -1;
#if UNITY_EDITOR
        bool _forceComponentPath;

        internal bool ForceComponentPath
        {
            get => _forceComponentPath;
            set
            {
                _forceComponentPath = value;
                Wake();
            }
        }
#endif

        internal ref TracerState State
        {
            get
            {
                if (BatchIndex >= 0) return ref TracerBatch.StateAt(BatchPhase, BatchIndex);
                return ref _state;
            }
        }

        public Direction Direction
        {
            get
            {
                var direction = State.Direction;
                return direction == 0 ? _direction : (Direction)direction;
            }
            set
            {
                _direction = value;
                State.Direction = (int)value;
            }
        }

        public PhysicsMode PhysicsMode
        {
            get => _physicsMode;
            set
            {
                if (_physicsMode == value) return;
                _physicsMode = value;
                ForgetBody();
                Wake();
            }
        }

        public MotionSettings Motion
        {
            get
            {
                if (_motion == null) _motion = new MotionSettings { Owner = this, Changed = false };
                return _motion;
            }
        }

        public bool ApplyDirectionRotation
        {
            get => _applyDirectionRotation;
            set
            {
                _applyDirectionRotation = value;
                State.FaceDirection = value;
            }
        }

        public bool UseTriggers
        {
            get => _useTriggers;
            set
            {
                _useTriggers = value;
                RefreshInterest();
            }
        }

        public int MarkerGroup
        {
            get => _triggerGroup;
            set => _triggerGroup = math.max(value, -1);
        }

        public CurveSample Result => State.Sample;

        public CurveSample ModifiedResult
        {
            get
            {
                var sample = State.Sample;
                if (HasModifiers) ModifySample(ref sample);
                return sample;
            }
        }

        public double Distance => State.Distance;

        public bool IsBatched => BatchIndex >= 0;

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        internal virtual bool CanBatch => false;

        internal virtual bool HasBoundaryListeners => false;

        protected virtual Transform MotionTarget => CachedTransform;

        public void SetPercent(double percent, bool checkTriggers = false, bool handleJunctions = false)
        {
            Teleport(new TracerMove(TracerMoveKind.Percent, percent), checkTriggers, handleJunctions);
        }

        public void SetDistance(float distance, bool checkTriggers = false, bool handleJunctions = false)
        {
            Teleport(new TracerMove(TracerMoveKind.Distance, distance), checkTriggers, handleJunctions);
        }

        public bool SwitchSpline(SplineNode.Connection from, SplineNode.Connection to)
        {
            var current = Spline;
            var next = to.Spline;
            if (ReferenceEquals(current, null) || !current.HasNative || ReferenceEquals(next, null) || !next.HasNative || !ReferenceEquals(from.Spline, current)) return false;
            if (!ReferenceEquals(current, _bound)) Bind(current);
            var state = State;
            var total = current.Length;
            var global = state.Clip.Origin + state.Distance;
            if (global > total) global = current.Closed ? global - total : total;
            var past = global - current.GetDistance(current.GetPointPercent(from.PointIndex));
            if (current.Closed && total > 0f)
            {
                if (past > 0.5 * total) past -= total;
                else if (past < -0.5 * total) past += total;
            }
            var direction = state.Direction < 0 ? -1 : 1;
            past *= direction;
            var incoming = current.EvaluateAtPoint(from.PointIndex).Forward;
            var outgoing = next.EvaluateAtPoint(to.PointIndex).Forward;
            if (math.dot(incoming, outgoing) < 0f) direction = -direction;
            var target = next.GetDistance(next.GetPointPercent(to.PointIndex)) + past * direction;
            Spline = next;
            Bind(next);
            State.Direction = direction;
            Execute(new TracerMove(TracerMoveKind.Global, target), false, false, false);
            return true;
        }

        protected override void OnEnable()
        {
            _bound = null;
            if (_motion != null) _motion.Owner = this;
            PushAll(ref _state);
            base.OnEnable();
            State.Modifiers = ModifierView;
        }

        protected override void OnDisable()
        {
            TracerBatch.Leave(this);
            TracerBatch.RemoveLate(this);
            base.OnDisable();
            State.Modifiers = null;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            _triggerGroup = math.max(_triggerGroup, -1);
            ForgetBody();
            PushAll(ref State);
        }

        protected override void Build()
        {
            ref var state = ref State;
            state.ClipFrom = ClipFrom;
            state.ClipTo = ClipTo;
            state.Stale = true;
            state.Modifiers = ModifierView;
            if (!Application.isPlaying) Preview();
        }

        protected override void Run()
        {
            if (!Prepare()) return;
            if (BatchIndex >= 0)
            {
                ParkIfIdle();
                return;
            }
            Execute(new TracerMove(TracerMoveKind.Auto, 0.0, Time.deltaTime), _useTriggers, true, true);
        }

        internal void ParkIfIdle()
        {
            if (!IsDirty && !HasModifierTargets) Park();
        }

        internal virtual void PushSettings(ref TracerState state)
        {
        }

        internal virtual void RunLate()
        {
        }

        internal void CopyState(in TracerState state)
        {
            _state = state;
        }

        internal virtual double ChainDistance(int depth)
        {
            return State.Distance;
        }

        internal virtual int ChainDirection(int depth)
        {
            return State.Direction < 0 ? -1 : 1;
        }

        internal void Present(in CurveSample sample, ref TracerEvents events, bool triggers, bool nodes)
        {
            ref var state = ref State;
            state.Sample = sample;
            var target = MotionTarget;
            var moves = !ReferenceEquals(target, null) && target != null;
            if (moves)
            {
                var pose = ReadPose(target, state.Motion);
                CurveSample modified;
                fixed (TracerState* statePointer = &state)
                {
                    TracerKernel.Place(statePointer, &modified, &pose);
                }
                _travelForward = modified.Forward;
                WritePose(target, pose, state.Motion.WritesScale);
            }
            Finish(ref events, triggers, nodes, false, moves);
        }

        internal virtual void Sync()
        {
        }

        internal virtual void RaiseBoundary(bool end)
        {
        }

        protected virtual void Preview()
        {
            Execute(new TracerMove(TracerMoveKind.Auto, 0.0), false, false, false);
        }

        protected virtual void Teleported()
        {
        }

        internal bool Prepare()
        {
            var spline = Spline;
            if (ReferenceEquals(spline, null) || !spline.HasNative)
            {
                if (BatchIndex >= 0) TracerBatch.Leave(this);
                return false;
            }
            if (!ReferenceEquals(spline, _bound)) Bind(spline);
            if (_motion != null && _motion.Changed)
            {
                _motion.Changed = false;
                ref var state = ref State;
                state.Motion = _motion.ToData();
                state.HasBase = false;
            }
            Sync();
            ref var current = ref State;
            current.Modifiers = ModifierView;
#if UNITY_EDITOR
            if (CanBatch && !_forceComponentPath && _physicsMode == PhysicsMode.Transform)
#else
            if (CanBatch && _physicsMode == PhysicsMode.Transform)
#endif
            {
                var phase = (int)UpdateMethod;
                if (BatchIndex < 0 || BatchPhase != phase) TracerBatch.Join(this, phase, spline);
            }
            else if (BatchIndex >= 0)
            {
                TracerBatch.Leave(this);
            }
            return true;
        }

        internal void Execute(in TracerMove move, bool triggers, bool nodes, bool boundaries)
        {
            var spline = Spline;
            if (ReferenceEquals(spline, null) || !spline.HasNative) return;
            if (!ReferenceEquals(spline, _bound)) Bind(spline);
            var data = spline.Native.Data;
            var events = new TracerEvents { SkipsCrossings = (byte)(triggers || (nodes && HasNodeListeners) ? 0 : 1) };
            var command = move;
            ref var state = ref State;
            var target = MotionTarget;
            var moves = !ReferenceEquals(target, null) && target != null;
            fixed (TracerState* statePointer = &state)
            {
                if (moves)
                {
                    var pose = ReadPose(target, state.Motion);
                    CurveSample modified;
                    TracerKernel.StepAndPlace(data, statePointer, &events, &command, &modified, &pose);
                    _travelForward = modified.Forward;
                    WritePose(target, pose, state.Motion.WritesScale);
                }
                else
                {
                    TracerKernel.Step(data, statePointer, &events, &command);
                }
            }
            Finish(ref events, triggers, nodes, boundaries, moves);
        }

        void Teleport(in TracerMove move, bool checkTriggers, bool handleJunctions)
        {
            Execute(move, checkTriggers, handleJunctions, false);
            Teleported();
        }

        void Bind(SplineContainer spline)
        {
            _bound = spline;
            State.Stale = true;
            State.Rebound = true;
            if (BatchIndex >= 0) TracerBatch.Rebind(this, spline);
        }

        void PushAll(ref TracerState state)
        {
            state.Direction = (int)_direction;
            state.FaceDirection = _applyDirectionRotation;
            state.ClipFrom = ClipFrom;
            state.ClipTo = ClipTo;
            state.Stale = true;
            state.Motion = (_motion ?? DefaultMotion).ToData();
            state.HasBase = false;
            if (_motion != null) _motion.Changed = false;
            state.EventMask = Interest();
            PushSettings(ref state);
        }

        int Interest()
        {
            return (_useTriggers ? TracerState.TriggerInterest : 0) | (HasNodeListeners ? TracerState.NodeInterest : 0) | (HasBoundaryListeners ? TracerState.BoundaryInterest : 0) | (HasMotionListeners ? TracerState.MotionInterest : 0);
        }

        internal void RefreshInterest()
        {
            State.EventMask = Interest();
        }
    }
}
