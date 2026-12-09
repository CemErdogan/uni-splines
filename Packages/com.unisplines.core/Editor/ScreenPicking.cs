using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class ScreenPicking
    {
        public static bool Visible(Vector3 guiPoint)
        {
            return guiPoint.z > 0f;
        }

        public static int Nearest(ReadOnlySpan<Vector3> guiPoints, Vector2 mouse, float radius)
        {
            var best = -1;
            var bestDistanceSq = radius * radius;
            for (var i = 0; i < guiPoints.Length; i++)
            {
                var point = guiPoints[i];
                if (!Visible(point)) continue;
                var dx = point.x - mouse.x;
                var dy = point.y - mouse.y;
                var distanceSq = dx * dx + dy * dy;
                if (distanceSq > bestDistanceSq) continue;
                if (distanceSq == bestDistanceSq && best >= 0 && guiPoints[best].z <= point.z) continue;
                best = i;
                bestDistanceSq = distanceSq;
            }
            return best;
        }

        public static Rect Box(Vector2 from, Vector2 to)
        {
            return Rect.MinMaxRect(Mathf.Min(from.x, to.x), Mathf.Min(from.y, to.y), Mathf.Max(from.x, to.x), Mathf.Max(from.y, to.y));
        }

        public static void InBox(ReadOnlySpan<Vector3> guiPoints, Rect box, List<int> results)
        {
            results.Clear();
            for (var i = 0; i < guiPoints.Length; i++)
            {
                var point = guiPoints[i];
                if (Visible(point) && box.Contains(new Vector2(point.x, point.y))) results.Add(i);
            }
        }

        public static void InCircle(ReadOnlySpan<Vector3> guiPoints, Vector2 center, float radius, List<int> results)
        {
            results.Clear();
            var radiusSq = radius * radius;
            for (var i = 0; i < guiPoints.Length; i++)
            {
                var point = guiPoints[i];
                if (!Visible(point)) continue;
                var dx = point.x - center.x;
                var dy = point.y - center.y;
                if (dx * dx + dy * dy <= radiusSq) results.Add(i);
            }
        }
    }
}
