using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Basics
{
    public class CustomConsumer : SplineConsumer
    {
        [SerializeField] Transform[] _items = System.Array.Empty<Transform>();
        [SerializeField] float _height;
        [SerializeField] float _spinSpeed;

        NativeList<CurveSample> _placements;

        public Transform[] Items
        {
            get => _items;
            set
            {
                _items = value ?? System.Array.Empty<Transform>();
                Rebuild();
            }
        }

        public float Height
        {
            get => _height;
            set
            {
                if (_height == value) return;
                _height = value;
                Rebuild();
            }
        }

        public float SpinSpeed
        {
            get => _spinSpeed;
            set => _spinSpeed = value;
        }

        protected override bool RunsEveryTick => _spinSpeed != 0f;

        protected override void OnEnable()
        {
            _placements = new NativeList<CurveSample>(_items.Length, Allocator.Persistent);
            base.OnEnable();
            Rebuild();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _placements.Dispose();
        }

        protected override void Build()
        {
            _placements.Clear();
            var samples = Samples;
            if (samples.Length == 0) return;
            var last = _items.Length - 1;
            for (var i = 0; i <= last; i++)
            {
                var index = last == 0 ? 0 : i * (samples.Length - 1) / last;
                var sample = samples[index];
                sample.Position += sample.Up * _height;
                _placements.Add(sample);
            }
        }

        protected override void PostBuild()
        {
            var count = math.min(_placements.Length, _items.Length);
            for (var i = 0; i < count; i++)
            {
                var item = _items[i];
                if (item == null) continue;
                var sample = _placements[i];
                item.SetPositionAndRotation(sample.Position, sample.Rotation);
            }
        }

        protected override void Run()
        {
            var angle = _spinSpeed * Time.deltaTime;
            var count = math.min(_placements.Length, _items.Length);
            for (var i = 0; i < count; i++)
            {
                var item = _items[i];
                if (item != null) item.Rotate(0f, 0f, angle, Space.Self);
            }
        }
    }
}
