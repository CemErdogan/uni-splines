using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace UniSplines.Samples.Train
{
    public sealed class TrainPassengers : MonoBehaviour
    {
        const int Seats = 4;
        const int ShuffleTries = 8;
        const float MinHeading = 0.6f;
        const float SettleTime = 0.22f;

        enum Pose : byte
        {
            Idle,
            Flying,
            Settling
        }

        [SerializeField] Renderer[] _capsules = System.Array.Empty<Renderer>();
        [SerializeField] Material[] _materials = System.Array.Empty<Material>();
        [SerializeField] Transform[] _slots = System.Array.Empty<Transform>();
        [SerializeField] Transform[] _stations = System.Array.Empty<Transform>();
        [SerializeField] Transform _stopCar;
        [SerializeField] float _slow = 3.4f;
        [SerializeField] float _brake = 6f;
        [SerializeField] float _acceleration = 5f;
        [SerializeField] float _range = 7f;
        [SerializeField] float _reach = 3.2f;
        [SerializeField] float _window = 3.2f;
        [SerializeField] float _hopTime = 0.45f;
        [SerializeField] float _hopGap = 0.11f;
        [SerializeField] float _hopHeight = 1.4f;
        [SerializeField] float _mixDelay = 1.2f;
        [SerializeField] uint _seed = 7;

        Transform[] _bodies;
        int[] _color;
        int[] _slot;
        int[] _occupant;
        int[] _next;
        int[] _seated;
        int[] _taken;
        Transform[] _from;
        float[] _clock;
        Pose[] _pose;
        Random _random;
        int _airborne;
        int _moving;
        float _size;
        float _cooldown;
        float _mixClock;
        float _pace = float.MaxValue;

        public bool Sorted { get; private set; }

        public int Rounds { get; private set; }

        public int ColorCount => _materials.Length;

        public int ColorAt(int wagon, int seat)
        {
            var capsule = _occupant[wagon * Seats + seat];
            return capsule < 0 ? -1 : _color[capsule];
        }

        void Awake()
        {
            var count = _capsules.Length;
            _bodies = new Transform[count];
            _color = new int[count];
            _slot = new int[count];
            _next = new int[count];
            _seated = new int[count];
            _taken = new int[_materials.Length];
            _from = new Transform[count];
            _clock = new float[count];
            _pose = new Pose[count];
            _occupant = new int[_slots.Length];
            _random = new Random(math.max(_seed, 1u));
            for (var i = 0; i < _occupant.Length; i++) _occupant[i] = i < count ? i : -1;
            Shuffle();
            for (var i = 0; i < count; i++)
            {
                _bodies[i] = _capsules[i].transform;
                _slot[i] = i;
                Paint(i, _next[i]);
            }
            _size = count > 0 ? _bodies[0].localScale.x : 1f;
        }

        public float Drive(float speed, float dt)
        {
            Animate(dt);
            _cooldown -= dt;
            if (Sorted)
            {
                _mixClock -= dt;
                if (_mixClock <= 0f) Mix();
            }
            var limit = float.MaxValue;
            float3 position = _stopCar.position;
            float3 heading = _stopCar.forward;
            for (var i = 0; i < _stations.Length; i++)
            {
                if (!Wants(i)) continue;
                var station = _stations[i];
                float3 forward = station.forward;
                var delta = (float3)station.position - position;
                if (math.lengthsq(delta) > _range * _range || math.dot(heading, forward) < MinHeading) continue;
                var ahead = math.dot(delta, forward);
                if (ahead < -_window || math.length(delta - forward * ahead) > _reach) continue;
                limit = math.min(limit, math.sqrt(_slow * _slow + 2f * _brake * math.max(ahead - _window, 0f)));
                if (ahead > _window || _cooldown > 0f) continue;
                if (Exchange(i)) _cooldown = _hopGap;
            }
            _pace = math.min(math.min(_pace + _acceleration * dt, speed), limit);
            return _pace;
        }

        void Mix()
        {
            Shuffle();
            var seats = _next.Length;
            for (var seat = 0; seat < seats; seat++) _seated[seat] = _occupant[seat];
            for (var i = 0; i < _taken.Length; i++) _taken[i] = 0;
            for (var seat = 0; seat < seats; seat++)
            {
                var color = _next[seat];
                var capsule = _seated[color * Seats + _taken[color]++];
                _occupant[seat] = capsule;
                if (_slot[capsule] != seat) Fly(capsule, seat);
            }
            Sorted = false;
            Rounds++;
        }

        bool Wants(int station)
        {
            var free = 0;
            var waiting = 0;
            var spots = (_materials.Length + station) * Seats;
            for (var k = 0; k < Seats; k++)
            {
                if (_occupant[station * Seats + k] < 0) free++;
                if (_occupant[spots + k] >= 0) waiting++;
            }
            if (free > 0 && waiting > 0) return true;
            return Misplaced(station) >= 0;
        }

        int Misplaced(int station)
        {
            for (var seat = 0; seat < _materials.Length * Seats; seat++)
            {
                var capsule = _occupant[seat];
                if (seat / Seats != station && capsule >= 0 && _color[capsule] == station && _pose[capsule] != Pose.Flying) return seat;
            }
            return -1;
        }

        bool Exchange(int station)
        {
            var spots = (_materials.Length + station) * Seats;
            var seat = Misplaced(station);
            if (seat >= 0)
            {
                Launch(_occupant[seat], Free(spots));
                return true;
            }
            seat = Free(station * Seats);
            if (seat < 0) return false;
            for (var k = 0; k < Seats; k++)
            {
                var capsule = _occupant[spots + k];
                if (capsule < 0 || _pose[capsule] == Pose.Flying) continue;
                Launch(capsule, seat);
                return true;
            }
            return false;
        }

        int Free(int first)
        {
            for (var k = 0; k < Seats; k++)
            {
                if (_occupant[first + k] < 0) return first + k;
            }
            return -1;
        }

        bool Complete()
        {
            for (var seat = 0; seat < _materials.Length * Seats; seat++)
            {
                var capsule = _occupant[seat];
                if (capsule < 0 || _color[capsule] != seat / Seats) return false;
            }
            return true;
        }

        void Launch(int capsule, int slot)
        {
            _occupant[_slot[capsule]] = -1;
            _occupant[slot] = capsule;
            Fly(capsule, slot);
        }

        void Fly(int capsule, int slot)
        {
            _from[capsule] = _slots[_slot[capsule]];
            _slot[capsule] = slot;
            _bodies[capsule].SetParent(_slots[slot], true);
            Set(capsule, Pose.Flying, 0f);
            _airborne++;
        }

        void Land(int capsule)
        {
            _airborne--;
            Set(capsule, Pose.Settling, 0f);
            if (Sorted || _airborne > 0 || !Complete()) return;
            Sorted = true;
            _mixClock = _mixDelay;
        }

        void Set(int capsule, Pose pose, float clock)
        {
            if (_pose[capsule] == Pose.Idle && pose != Pose.Idle) _moving++;
            if (_pose[capsule] != Pose.Idle && pose == Pose.Idle) _moving--;
            _pose[capsule] = pose;
            _clock[capsule] = clock;
        }

        void Animate(float dt)
        {
            if (_moving == 0) return;
            for (var i = 0; i < _pose.Length; i++)
            {
                var pose = _pose[i];
                if (pose == Pose.Idle) continue;
                _clock[i] += dt;
                var body = _bodies[i];
                if (pose == Pose.Flying)
                {
                    var t = math.saturate(_clock[i] / _hopTime);
                    var arc = 4f * t * (1f - t);
                    var position = math.lerp(_from[i].position, _slots[_slot[i]].position, math.smoothstep(0f, 1f, t));
                    position.y += _hopHeight * arc;
                    body.position = position;
                    Stretch(body, 0.18f * arc);
                    if (t >= 1f) Land(i);
                    continue;
                }
                var u = math.saturate(_clock[i] / SettleTime);
                var squash = math.sin(math.PI * math.sqrt(u)) * (1f - u) * 0.2f;
                body.localPosition = new Vector3(0f, -_size * squash, 0f);
                body.localRotation = Quaternion.identity;
                Stretch(body, -squash);
                if (u >= 1f) Set(i, Pose.Idle, 0f);
            }
        }

        void Stretch(Transform body, float amount)
        {
            var wide = _size * (1f - 0.5f * amount);
            body.localScale = new Vector3(wide, _size * (1f + amount), wide);
        }

        void Shuffle()
        {
            var count = _next.Length;
            for (var attempt = 0; attempt < ShuffleTries; attempt++)
            {
                for (var i = 0; i < count; i++) _next[i] = i / Seats;
                for (var i = count - 1; i > 0; i--)
                {
                    var j = _random.NextInt(i + 1);
                    var swap = _next[i];
                    _next[i] = _next[j];
                    _next[j] = swap;
                }
                var sorted = 0;
                for (var i = 0; i < count; i++)
                {
                    if (_next[i] == i / Seats) sorted++;
                }
                if (sorted * 2 <= count) return;
            }
        }

        void Paint(int capsule, int color)
        {
            _color[capsule] = color;
            _capsules[capsule].sharedMaterial = _materials[color];
        }
    }
}
