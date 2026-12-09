using System;
using UnityEngine;

namespace UniSplines
{
    static class CurveTable
    {
        public const int EaseSize = 64;

        public static void Bake(AnimationCurve curve, Span<float> table)
        {
            var last = table.Length - 1;
            for (var i = 0; i <= last; i++) table[i] = curve.Evaluate(i / (float)last);
        }
    }
}
