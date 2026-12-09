using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Train
{
    public sealed class TrainSwitch : MonoBehaviour
    {
        const float AimDistance = 3f;
        const float ThrownAngle = 40f;

        [SerializeField] SplineNode _node;
        [SerializeField] SplineContainer _branch;
        [SerializeField] Transform _pointer;
        [SerializeField] bool _thrown;

        quaternion _main = quaternion.identity;
        quaternion _turn = quaternion.identity;

        public SplineNode Node => _node;

        public SplineContainer Branch => _branch;

        public bool Route { get; private set; }

        public bool Thrown
        {
            get => _thrown;
            set
            {
                _thrown = value;
                Point();
            }
        }

        public void Flip()
        {
            Thrown = !_thrown;
        }

        public void Latch()
        {
            Route = _thrown;
        }

        void Start()
        {
            var forward = new float3(0f, 0f, 1f);
            var branch = float3.zero;
            for (var i = 0; i < _node.ConnectionCount; i++)
            {
                var connection = _node.GetConnection(i);
                var spline = connection.Spline;
                if (!ReferenceEquals(spline, _branch))
                {
                    forward = spline.EvaluateAtPoint(connection.PointIndex).Forward;
                    continue;
                }
                var distance = spline.GetDistance(spline.GetPointPercent(connection.PointIndex)) + AimDistance;
                branch = spline.EvaluatePosition(spline.GetPercent(distance)) - (float3)_node.transform.position;
            }
            forward.y = 0f;
            _main = quaternion.LookRotationSafe(forward, math.up());
            _turn = quaternion.RotateY(math.radians(ThrownAngle) * math.sign(math.cross(forward, branch).y));
            Point();
        }

        void Point()
        {
            _pointer.rotation = _thrown ? math.mul(_turn, _main) : _main;
        }
    }
}
