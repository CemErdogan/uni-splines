using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniSplines.Samples.Showcase
{
    [RequireComponent(typeof(SplineMover))]
    public sealed class RouteSwitch : MonoBehaviour
    {
        SplineMover _mover;
        Action<SplineTracker, List<SplineJunction>> _onNode;

        public int Switches { get; private set; }

        void Awake()
        {
            _mover = GetComponent<SplineMover>();
            _onNode = Switch;
        }

        void OnEnable()
        {
            _mover.OnNode += _onNode;
        }

        void OnDisable()
        {
            _mover.OnNode -= _onNode;
        }

        void Switch(SplineTracker tracker, List<SplineJunction> junctions)
        {
            var junction = junctions[0];
            var from = new SplineNode.Connection { Spline = tracker.Spline, PointIndex = junction.PointIndex };
            if (tracker.SwitchSpline(from, junction.Connection)) Switches++;
        }
    }
}
