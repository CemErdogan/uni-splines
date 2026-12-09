using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Showcase
{
    public sealed class GalleryCamera : SplineConsumer
    {
        const float MaxStepTime = 0.1f;

        [SerializeField] Transform[] _views = Array.Empty<Transform>();
        [SerializeField] float _sharpness = 4f;
        [SerializeField] float _hold = 6f;

        Transform _transform;
        int _view;
        float _held;
        bool _started;

        public int ViewCount => _views.Length;

        public int View => _view;

        public float Hold => _hold;

        public Transform GetView(int index)
        {
            return _views[index];
        }

        public void Focus(int view)
        {
            var count = _views.Length;
            if (count == 0) return;
            _view = (view % count + count) % count;
            _held = 0f;
        }

        public void Snap()
        {
            if (_views.Length == 0) return;
            var target = _views[_view];
            transform.SetPositionAndRotation(target.position, target.rotation);
        }

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        void Start()
        {
            if (!Application.isPlaying || _views.Length == 0) return;
            _transform = transform;
            Snap();
            _started = true;
        }

        protected override void Run()
        {
            if (!_started) return;
            var dt = math.min(Time.deltaTime, MaxStepTime);
            _held += dt;
            if (_held >= _hold) Focus(_view + 1);
            var blend = 1f - math.exp(-_sharpness * dt);
            var target = _views[_view];
            _transform.GetPositionAndRotation(out var position, out var rotation);
            _transform.SetPositionAndRotation(Vector3.Lerp(position, target.position, blend), Quaternion.Slerp(rotation, target.rotation, blend));
        }
    }
}
