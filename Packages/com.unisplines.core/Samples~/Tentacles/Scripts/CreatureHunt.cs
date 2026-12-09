using System;
using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace UniSplines.Samples.Tentacles
{
    public sealed class CreatureHunt : MonoBehaviour
    {
        enum Phase
        {
            Seek,
            Reach,
            Pull,
            Rest
        }

        const float Turn = 2f * math.PI;
        const float EdgeMargin = 0.8f;
        const float EdgeTurn = 3f;
        const float FleeTurn = 6f;
        const float Agility = 6f;
        const float BobRate = 3f;
        const int SpawnTries = 8;

        [SerializeField] Creature _creature;
        [SerializeField] Transform[] _prey = Array.Empty<Transform>();
        [SerializeField] float _arena = 5f;
        [SerializeField] float _speed = 3.4f;
        [SerializeField] float _preySpeed = 1.3f;
        [SerializeField] float _preyTurn = 2.5f;
        [SerializeField] float _fleeSpeed = 2.5f;
        [SerializeField] float _fleeRange = 4f;
        [SerializeField] float _grabRange = 1.9f;
        [SerializeField] float _reachTime = 0.35f;
        [SerializeField] float _pullTime = 0.6f;
        [SerializeField] float _restTime = 2f;
        [SerializeField] float _bob = 0.08f;
        [SerializeField] uint _seed = 11;

        float[] _headings;
        bool[] _alive;
        Vector3[] _scales;
        Random _random;
        Vector3 _center;
        Vector3 _velocity;
        Vector3 _grip;
        Phase _phase;
        float _height;
        float _preyHeight;
        float _time;
        float _timer;
        int _target;
        int _leg;
        int _left;
        int _rounds;

        public Creature Creature => _creature;

        public int PreyCount => _prey.Length;

        public int Left => _left;

        public int Rounds => _rounds;

        public float Arena => _arena;

        void Start()
        {
            _headings = new float[_prey.Length];
            _alive = new bool[_prey.Length];
            _scales = new Vector3[_prey.Length];
            _random = new Random(math.max(_seed, 1u));
            _center = transform.position;
            _height = _creature.transform.position.y;
            for (var i = 0; i < _prey.Length; i++) _scales[i] = _prey[i].localScale;
            if (_prey.Length > 0) _preyHeight = _prey[0].position.y;
            Spawn();
        }

        void Update()
        {
            var dt = Time.deltaTime;
            _time += dt;
            var body = _creature.transform;
            var position = body.position;
            Wander(position, dt);
            var desired = Vector3.zero;
            switch (_phase)
            {
                case Phase.Seek:
                    desired = Seek(position);
                    break;
                case Phase.Reach:
                    _timer += dt / _reachTime;
                    _grip = _prey[_target].position;
                    _creature.Hold(_leg, Vector3.Lerp(position, _grip, math.smoothstep(0f, 1f, _timer)));
                    if (_timer >= 1f) Enter(Phase.Pull);
                    break;
                case Phase.Pull:
                    _timer += dt / _pullTime;
                    Pull(position);
                    break;
                case Phase.Rest:
                    _timer += dt;
                    if (_timer < _restTime) break;
                    _creature.Legs = _creature.StartLegs;
                    _rounds++;
                    Spawn();
                    break;
            }
            _velocity = Vector3.Lerp(_velocity, desired, 1f - math.exp(-Agility * dt));
            position += _velocity * dt;
            position.y = _height + _bob * math.sin(BobRate * _time);
            body.position = position;
        }

        Vector3 Seek(Vector3 position)
        {
            _target = Nearest(position);
            if (_target < 0)
            {
                Enter(Phase.Rest);
                return Vector3.zero;
            }
            var to = _prey[_target].position - position;
            to.y = 0f;
            var distance = to.magnitude;
            if (distance > _grabRange) return to * (_speed / distance);
            if (_creature.Legs >= _creature.MaxLegs) return Vector3.zero;
            _leg = _creature.Legs;
            _creature.Legs = _leg + 1;
            _creature.Hold(_leg, position);
            Enter(Phase.Reach);
            return Vector3.zero;
        }

        void Pull(Vector3 position)
        {
            var prey = _prey[_target];
            var tip = Vector3.Lerp(_grip, position, math.smoothstep(0f, 1f, _timer));
            _creature.Hold(_leg, tip);
            prey.position = tip;
            prey.localScale = _scales[_target] * (1f - math.smoothstep(0.5f, 1f, _timer));
            if (_timer < 1f) return;
            prey.gameObject.SetActive(false);
            _alive[_target] = false;
            _left--;
            _creature.Release(_leg);
            Enter(_left > 0 ? Phase.Seek : Phase.Rest);
        }

        void Enter(Phase phase)
        {
            _phase = phase;
            _timer = 0f;
        }

        int Nearest(Vector3 position)
        {
            var best = -1;
            var bestSq = float.MaxValue;
            for (var i = 0; i < _prey.Length; i++)
            {
                if (!_alive[i]) continue;
                var distanceSq = (_prey[i].position - position).sqrMagnitude;
                if (distanceSq >= bestSq) continue;
                bestSq = distanceSq;
                best = i;
            }
            return best;
        }

        void Wander(Vector3 hunter, float dt)
        {
            var caught = _phase == Phase.Reach || _phase == Phase.Pull;
            var limit = _arena - EdgeMargin;
            for (var i = 0; i < _prey.Length; i++)
            {
                if (!_alive[i] || (caught && i == _target)) continue;
                var prey = _prey[i];
                var position = prey.position;
                var heading = math.fmod(_headings[i] + _preyTurn * dt * noise.snoise(new float2(0.4f * _time, 7.3f * i)) + Turn, Turn);
                var away = new float2(position.x - hunter.x, position.z - hunter.z);
                var fear = 1f - math.saturate(math.length(away) / _fleeRange);
                var fromCenter = new float2(position.x - _center.x, position.z - _center.z);
                var radius = math.length(fromCenter);
                if (fear > 0f) heading = Steer(heading, math.atan2(away.x, away.y), FleeTurn * dt);
                else if (radius > limit) heading = Steer(heading, math.atan2(-fromCenter.x, -fromCenter.y), EdgeTurn * dt);
                _headings[i] = heading;
                var speed = math.lerp(_preySpeed, _fleeSpeed, math.saturate(2f * fear));
                fromCenter += new float2(math.sin(heading), math.cos(heading)) * (speed * dt);
                radius = math.length(fromCenter);
                if (radius > _arena) fromCenter *= _arena / radius;
                position.x = _center.x + fromCenter.x;
                position.z = _center.z + fromCenter.y;
                prey.position = position;
            }
        }

        static float Steer(float heading, float goal, float step)
        {
            var delta = math.fmod(goal - heading + 3f * math.PI, Turn) - math.PI;
            return math.fmod(heading + math.clamp(delta, -step, step) + Turn, Turn);
        }

        void Spawn()
        {
            var body = _creature.transform.position;
            for (var i = 0; i < _prey.Length; i++)
            {
                var position = _center;
                for (var attempt = 0; attempt < SpawnTries; attempt++)
                {
                    var angle = _random.NextFloat(Turn);
                    var radius = _arena * math.sqrt(_random.NextFloat(0.1f, 0.8f));
                    position = _center + new Vector3(math.cos(angle) * radius, 0f, math.sin(angle) * radius);
                    var away = position - body;
                    if (away.x * away.x + away.z * away.z > (_grabRange + 1f) * (_grabRange + 1f)) break;
                }
                position.y = _preyHeight;
                _prey[i].position = position;
                _prey[i].localScale = _scales[i];
                _prey[i].gameObject.SetActive(true);
                _headings[i] = _random.NextFloat(Turn);
                _alive[i] = true;
            }
            _left = _prey.Length;
            Enter(Phase.Seek);
        }
    }
}
