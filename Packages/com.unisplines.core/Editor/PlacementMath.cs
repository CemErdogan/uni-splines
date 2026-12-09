using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Editor
{
    public enum PlacementMode
    {
        PlaneX,
        PlaneY,
        PlaneZ,
        CameraPlane,
        Surface,
        InsertOnSpline
    }

    public enum NewPointNormal
    {
        Default,
        LookAtCamera,
        AlignWithCamera,
        Calculate,
        Left,
        Right,
        Up,
        Down,
        Forward,
        Back
    }

    public static class PlacementMath
    {
        const float ParallelEpsilon = 1e-6f;

        public static float3 AxisNormal(PlacementMode mode)
        {
            switch (mode)
            {
                case PlacementMode.PlaneX:
                    return new float3(1f, 0f, 0f);
                case PlacementMode.PlaneZ:
                    return new float3(0f, 0f, 1f);
                default:
                    return new float3(0f, 1f, 0f);
            }
        }

        public static bool OnAxisPlane(Ray ray, PlacementMode mode, float offset, out float3 position)
        {
            var normal = AxisNormal(mode);
            return OnPlane(ray, normal, normal * offset, out position);
        }

        public static bool OnPlane(Ray ray, float3 normal, float3 pointOnPlane, out float3 position)
        {
            float3 origin = ray.origin;
            float3 direction = ray.direction;
            var denominator = math.dot(normal, direction);
            if (math.abs(denominator) < ParallelEpsilon)
            {
                position = origin;
                return false;
            }
            var distance = math.dot(pointOnPlane - origin, normal) / denominator;
            position = origin + direction * distance;
            return distance >= 0f;
        }

        public static float3 OnCameraPlane(Ray ray, float3 cameraForward, float distance)
        {
            float3 origin = ray.origin;
            float3 direction = math.normalizesafe(ray.direction);
            var forward = math.normalizesafe(cameraForward, direction);
            var along = math.dot(direction, forward);
            if (along < ParallelEpsilon) return origin + direction * distance;
            return origin + direction * (distance / along);
        }

        public static float3 OnSurface(float3 hitPoint, float3 hitNormal, float offset)
        {
            return hitPoint + math.normalizesafe(hitNormal) * offset;
        }

        public static float3 Snap(float3 position, float grid)
        {
            if (grid <= 0f) return position;
            return math.round(position / grid) * grid;
        }

        public static float3 Snap(float3 position, float3 origin, quaternion rotation, float grid)
        {
            if (grid <= 0f) return position;
            var local = math.mul(math.inverse(rotation), position - origin);
            return origin + math.mul(rotation, Snap(local, grid));
        }

        public static float3 Normal(NewPointNormal mode, float3 placementNormal, float3 position, float3 cameraPosition, float3 cameraForward)
        {
            switch (mode)
            {
                case NewPointNormal.LookAtCamera:
                    return math.normalizesafe(cameraPosition - position, placementNormal);
                case NewPointNormal.AlignWithCamera:
                    return math.normalizesafe(-cameraForward, placementNormal);
                case NewPointNormal.Left:
                    return new float3(-1f, 0f, 0f);
                case NewPointNormal.Right:
                    return new float3(1f, 0f, 0f);
                case NewPointNormal.Up:
                    return new float3(0f, 1f, 0f);
                case NewPointNormal.Down:
                    return new float3(0f, -1f, 0f);
                case NewPointNormal.Forward:
                    return new float3(0f, 0f, 1f);
                case NewPointNormal.Back:
                    return new float3(0f, 0f, -1f);
                default:
                    return math.normalizesafe(placementNormal, new float3(0f, 1f, 0f));
            }
        }

        public static bool OffersClose(Vector3 oppositeEndGuiPoint, Vector2 mouse, float radius, int pointCount, bool closed)
        {
            if (closed || pointCount < 3 || !ScreenPicking.Visible(oppositeEndGuiPoint)) return false;
            return (new Vector2(oppositeEndGuiPoint.x, oppositeEndGuiPoint.y) - mouse).sqrMagnitude <= radius * radius;
        }

        public static bool InsertsOnCurve(Vector3 curveGuiPoint, Vector2 mouse, float radius, bool overPoint, bool appendHeld)
        {
            if (overPoint || appendHeld || !ScreenPicking.Visible(curveGuiPoint)) return false;
            return (new Vector2(curveGuiPoint.x, curveGuiPoint.y) - mouse).sqrMagnitude <= radius * radius;
        }
    }
}
