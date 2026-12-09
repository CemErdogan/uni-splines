using UnityEngine;

namespace UniSplines
{
    struct ColliderThrottle
    {
        float _last;
        bool _started;

        public bool Pending;

        public bool TryPass(float interval)
        {
            if (interval <= 0f || !Application.isPlaying) return Pass(0f);
            var now = Time.time;
            if (_started && now - _last < interval)
            {
                Pending = true;
                return false;
            }
            return Pass(now);
        }

        bool Pass(float now)
        {
            _started = true;
            _last = now;
            Pending = false;
            return true;
        }
    }
}
