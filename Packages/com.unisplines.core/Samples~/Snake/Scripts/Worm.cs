using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Snake
{
    public sealed class Worm : MonoBehaviour
    {
        [SerializeField] SplineContainer _track;
        [SerializeField] SplineTube _tube;
        [SerializeField] Transform _head;
        [SerializeField] Vector2Int[] _cells;
        [SerializeField] int _bodyCells;
        [SerializeField] float _length;
        [SerializeField] float _entry;
        [SerializeField] float _travel;

        float _travelled;
        float _shown = -1f;

        public SplineContainer Track => _track;

        public SplineTube Tube => _tube;

        public Transform Head => _head;

        public Vector2Int[] Cells => _cells;

        public int BodyCells => _bodyCells;

        public Vector2Int Hole => _cells[_cells.Length - 1];

        public float Length => _length;

        public float Entry => _entry;

        public float Travel => _travel;

        public float Travelled => _travelled;

        public float Front => _travelled + _length;

        public bool Home => _travelled >= _travel;

        public void Restart()
        {
            _travelled = 0f;
            _shown = -1f;
        }

        public bool Crawl(float distance)
        {
            _travelled = math.min(_travelled + distance, _travel);
            return _travelled < _travel;
        }

        public void Publish()
        {
            if (_shown == _travelled) return;
            _shown = _travelled;
            var to = _track.GetPercent(Front);
            _tube.SetClipRange(_track.GetPercent(_travelled), to);
            _track.Evaluate(to, out var sample);
            _head.SetPositionAndRotation(sample.Position, sample.Rotation);
        }
    }
}
