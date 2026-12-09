using System;
using System.Collections.Generic;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace UniSplines.Samples.Basics
{
    public enum JunctionChoice
    {
        InOrder,
        Random
    }

    [RequireComponent(typeof(SplineMover))]
    public sealed class JunctionSwitcher : MonoBehaviour
    {
        [SerializeField] JunctionChoice _choice = JunctionChoice.InOrder;
        [SerializeField] uint _seed = 1;

        SplineMover _mover;
        Action<SplineTracker, List<SplineJunction>> _onNode;
        Random _random;
        int _turn;

        public JunctionChoice Choice
        {
            get => _choice;
            set => _choice = value;
        }

        public uint Seed
        {
            get => _seed;
            set
            {
                _seed = value;
                _random = new Random(value == 0 ? 1u : value);
            }
        }

        public int SwitchCount { get; private set; }

        void Awake()
        {
            _mover = GetComponent<SplineMover>();
            _onNode = SwitchAtNode;
            Seed = _seed;
        }

        void OnEnable()
        {
            if (_mover != null) _mover.OnNode += _onNode;
        }

        void OnDisable()
        {
            if (_mover != null) _mover.OnNode -= _onNode;
        }

        void SwitchAtNode(SplineTracker tracker, List<SplineJunction> junctions)
        {
            var pointIndex = junctions[0].PointIndex;
            var options = 1;
            while (options < junctions.Count && junctions[options].PointIndex == pointIndex) options++;
            var pick = _choice == JunctionChoice.InOrder ? _turn++ % options : _random.NextInt(options);
            var from = new SplineNode.Connection { Spline = tracker.Spline, PointIndex = pointIndex };
            tracker.SwitchSpline(from, junctions[pick].Connection);
            SwitchCount++;
        }
    }
}
