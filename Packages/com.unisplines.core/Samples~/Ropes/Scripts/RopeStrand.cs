using System;
using UnityEngine;

namespace UniSplines.Samples.Ropes
{
    [Serializable]
    public struct RopeStrand
    {
        public SplineContainer Spline;
        public Transform Start;
        public Transform End;
    }
}
