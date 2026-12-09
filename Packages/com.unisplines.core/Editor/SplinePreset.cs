using System;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed class SplinePreset : ScriptableObject
    {
        [SerializeField] ControlPoint[] _points = Array.Empty<ControlPoint>();
        [SerializeField] SplineType _type = SplineType.CatmullRom;
        [SerializeField] bool _closed;

        public ControlPoint[] Points
        {
            get => _points;
            set => _points = value ?? Array.Empty<ControlPoint>();
        }

        public SplineType Type
        {
            get => _type;
            set => _type = value;
        }

        public bool Closed
        {
            get => _closed;
            set => _closed = value;
        }
    }
}
