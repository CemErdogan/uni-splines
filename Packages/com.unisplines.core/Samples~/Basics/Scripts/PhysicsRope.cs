using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Basics
{
    public class PhysicsRope : MonoBehaviour
    {
        [SerializeField] SplineContainer _spline;
        [SerializeField] int _segments = 24;
        [SerializeField] float _thickness = 0.2f;
        [SerializeField] float _nodeMass = 0.2f;
        [SerializeField] float _endMass = 0.2f;
        [SerializeField] bool _pinStart = true;
        [SerializeField] bool _pinEnd = true;
        [SerializeField] Rigidbody _endBody;

        Rigidbody[] _nodes;

        void Start()
        {
            if (_spline == null || _spline.PointCount < 2 || _spline.Length <= 0f) return;
            var count = math.max(_segments, 1) + 1;
            var distances = new double[count];
            var positions = new float3[count];
            var step = _spline.Length / (count - 1);
            for (var i = 0; i < count; i++) distances[i] = step * i;
            _spline.EvaluatePositionsAtDistance(distances, positions);

            _nodes = new Rigidbody[count];
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var node = new GameObject("Rope Node " + i);
                node.transform.position = positions[i];
                node.AddComponent<SphereCollider>().radius = _thickness * 0.5f;

                var body = node.AddComponent<Rigidbody>();
                body.mass = i == count - 1 ? _endMass : _nodeMass;
                body.linearDamping = 0.2f;
                body.angularDamping = 0.5f;
                body.solverIterations = 20;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.isKinematic = (i == 0 && _pinStart) || (i == count - 1 && _pinEnd);

                if (i > 0) Link(body, _nodes[i - 1]);

                _nodes[i] = body;
                points[i] = new ControlPoint(positions[i]);
            }

            if (_endBody != null) Link(_endBody, _nodes[count - 1]);
            _spline.SetPoints(points);
        }

        static void Link(Rigidbody body, Rigidbody to)
        {
            var joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = to;
            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;
        }

        void LateUpdate()
        {
            if (_nodes == null) return;
            for (var i = 0; i < _nodes.Length; i++) _spline.SetPointPosition(i, _nodes[i].transform.position);
        }

        void OnDestroy()
        {
            if (_nodes == null) return;
            for (var i = 0; i < _nodes.Length; i++)
            {
                if (_nodes[i] != null) Destroy(_nodes[i].gameObject);
            }
        }
    }
}
