using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Basics
{
    public sealed class RuntimeSpline : MonoBehaviour
    {
        [SerializeField] float2 _radius = new float2(8f, 5f);
        [SerializeField] float _tubeSize = 0.3f;
        [SerializeField] float _speed = 4f;
        [SerializeField] Material _tubeMaterial;

        public SplineContainer Spline { get; private set; }

        public SplineTube Tube { get; private set; }

        public SplineMover Mover { get; private set; }

        void Start()
        {
            Spline = CreateSpline();
            Mover = CreateMover();
            Tube = CreateTube();
        }

        SplineContainer CreateSpline()
        {
            var spline = CreateChild("Spline").AddComponent<SplineContainer>();
            var points = new NativeList<ControlPoint>(4, Allocator.Temp);
            var shape = SplinePrimitives.Ellipse(_radius, points);
            SplinePrimitives.Orient(points.AsArray().AsSpan(), quaternion.RotateX(math.PI * 0.5f));
            spline.Type = shape.Type;
            spline.Closed = shape.Closed;
            spline.SetPoints(points.AsArray(), SplineSpace.Local);
            points.Dispose();
            return spline;
        }

        SplineMover CreateMover()
        {
            var vehicle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            vehicle.name = "Vehicle";
            vehicle.transform.SetParent(transform, false);
            var mover = vehicle.AddComponent<SplineMover>();
            mover.Spline = Spline;
            mover.Speed = _speed;
            mover.Wrap = FollowWrap.Loop;
            return mover;
        }

        SplineTube CreateTube()
        {
            var tubeObject = CreateChild("Tube");
            var tube = tubeObject.AddComponent<SplineTube>();
            tube.Spline = Spline;
            tube.Size = _tubeSize;
            tube.Sides = 12;
            var defaultMaterial = Mover.GetComponent<MeshRenderer>().sharedMaterial;
            tubeObject.GetComponent<MeshRenderer>().sharedMaterial = _tubeMaterial != null ? _tubeMaterial : defaultMaterial;
            return tube;
        }

        GameObject CreateChild(string childName)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            return child;
        }
    }
}
