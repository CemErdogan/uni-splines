using System;
using UnityEngine;

namespace UniSplines.Editor
{
    public enum CatenaryMode
    {
        Sag,
        Slack
    }

    [Serializable]
    public sealed class CatenarySettings
    {
        public CatenaryMode Mode = CatenaryMode.Sag;
        public float Amount = 1f;
        public int PointsPerSpan = 4;
        public Vector3 Gravity = Vector3.down;
    }
}
