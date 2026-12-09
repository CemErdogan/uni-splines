using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public sealed partial class SplineBlend
    {
        const float MinCycleDuration = 1e-4f;

        [SerializeField] bool _cycle;
        [SerializeField] CycleWrap _cycleWrap = CycleWrap.Default;
        [SerializeField] UpdateMethod _cycleUpdateMode = UpdateMethod.Update;
        [SerializeField] float _cycleDuration = 1f;

        float _cycleTime;

        public bool Cycle
        {
            get => _cycle;
            set => _cycle = value;
        }

        public CycleWrap CycleWrap
        {
            get => _cycleWrap;
            set => _cycleWrap = value;
        }

        public UpdateMethod CycleUpdateMode
        {
            get => _cycleUpdateMode;
            set => _cycleUpdateMode = value;
        }

        public float CycleDuration
        {
            get => _cycleDuration;
            set => _cycleDuration = math.max(value, MinCycleDuration);
        }

        public float CycleTime
        {
            get => _cycleTime;
            set
            {
                _cycleTime = math.max(value, 0f);
                SetCyclePosition(CyclePosition(_cycleTime));
            }
        }

        internal void Advance(float deltaTime)
        {
            var time = _cycleTime + math.max(deltaTime, 0f);
            switch (_cycleWrap)
            {
                case CycleWrap.Loop:
                    time -= _cycleDuration * math.floor(time / _cycleDuration);
                    break;
                case CycleWrap.PingPong:
                    var period = 2f * _cycleDuration;
                    time -= period * math.floor(time / period);
                    break;
                default:
                    time = math.min(time, _cycleDuration);
                    break;
            }
            CycleTime = time;
        }

        float CyclePosition(float time)
        {
            var phase = time / _cycleDuration;
            switch (_cycleWrap)
            {
                case CycleWrap.Loop:
                    return phase - math.floor(phase);
                case CycleWrap.PingPong:
                    var wrapped = phase - 2f * math.floor(phase * 0.5f);
                    return wrapped <= 1f ? wrapped : 2f - wrapped;
                default:
                    return math.saturate(phase);
            }
        }

        void SetCyclePosition(float position)
        {
            var shapes = _channels.Count - 1;
            if (shapes <= 0) return;
            var scaled = position * shapes;
            var segment = math.min((int)math.floor(scaled), shapes - 1);
            var fraction = scaled - segment;
            for (var i = 1; i <= shapes; i++)
            {
                var weight = i == segment ? 1f - fraction : i == segment + 1 ? fraction : 0f;
                SetWeight(i, weight);
            }
        }
    }
}
