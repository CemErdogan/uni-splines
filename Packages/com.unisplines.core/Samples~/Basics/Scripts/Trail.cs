using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Basics
{
    [RequireComponent(typeof(SplineContainer))]
    public class Trail : SplineConsumer
    {
        [SerializeField] Transform _target;
        [SerializeField] float _spacing = 0.5f;
        [SerializeField] int _maxPoints = 32;

        public Transform Target
        {
            get => _target;
            set => _target = value;
        }

        public float Spacing
        {
            get => _spacing;
            set => _spacing = math.max(value, 0.01f);
        }

        public int MaxPoints
        {
            get => _maxPoints;
            set => _maxPoints = math.max(value, 2);
        }

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        protected override void OnEnable()
        {
            Spline = GetComponent<SplineContainer>();
            base.OnEnable();
        }

        protected override void OnValidate()
        {
            _spacing = math.max(_spacing, 0.01f);
            _maxPoints = math.max(_maxPoints, 2);
            base.OnValidate();
        }

        protected override void Run()
        {
            var spline = Spline;
            if (spline == null || _target == null) return;
            float3 head = _target.position;
            var count = spline.PointCount;
            if (count < 2)
            {
                spline.AddPoint(new ControlPoint(head));
                return;
            }
            spline.SetPointPosition(count - 1, head);
            if (math.distance(spline.GetPointPosition(count - 2), head) < _spacing) return;
            for (; count >= _maxPoints; count--) spline.RemovePoint(0);
            spline.AddPoint(new ControlPoint(head));
        }
    }
}
