using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Tentacles
{
    public sealed class CreatureIdle : MonoBehaviour
    {
        const float Turn = 2f * math.PI;

        [SerializeField] Creature _creature;
        [SerializeField] Vector2 _drift = new Vector2(1.4f, 0.9f);
        [SerializeField] float _driftTime = 9f;
        [SerializeField] float _bob = 0.15f;
        [SerializeField] float _spin = 12f;
        [SerializeField] float _tilt = 6f;

        Vector3 _origin;
        float _time;

        void Start()
        {
            _origin = _creature.transform.position;
        }

        void Update()
        {
            _time += Time.deltaTime;
            var phase = Turn * _time / math.max(_driftTime, 1e-3f);
            var offset = new Vector3(_drift.x * math.sin(phase), _bob * math.sin(2.3f * phase), _drift.y * math.sin(2f * phase));
            var rotation = Quaternion.Euler(_tilt * math.sin(1.7f * phase), _spin * _time, _tilt * math.cos(1.3f * phase));
            _creature.transform.SetPositionAndRotation(_origin + offset, rotation);
        }
    }
}
