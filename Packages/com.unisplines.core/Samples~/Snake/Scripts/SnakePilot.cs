using Unity.Mathematics;

namespace UniSplines.Samples.Snake
{
    public struct SnakePilot
    {
        const float MinHold = 0.4f;
        const float MaxHold = 1.6f;
        const float Blend = 2.5f;

        Random _random;
        float _current;
        float _target;
        float _hold;

        public SnakePilot(uint seed)
        {
            _random = new Random(math.max(seed, 1u));
            _current = 0f;
            _target = 0f;
            _hold = 0f;
        }

        public float Wander(float dt)
        {
            _hold -= dt;
            if (_hold <= 0f)
            {
                _target = _random.NextFloat(-1f, 1f);
                _hold = _random.NextFloat(MinHold, MaxHold);
            }
            _current += math.clamp(_target - _current, -Blend * dt, Blend * dt);
            return _current;
        }

        public static float Toward(float3 forward, float3 direction)
        {
            var lengthSq = direction.x * direction.x + direction.z * direction.z;
            if (lengthSq < 1e-8f) return 0f;
            var side = (forward.z * direction.x - forward.x * direction.z) * math.rsqrt(lengthSq);
            if (forward.x * direction.x + forward.z * direction.z >= 0f) return side;
            return side >= 0f ? 1f : -1f;
        }
    }
}
