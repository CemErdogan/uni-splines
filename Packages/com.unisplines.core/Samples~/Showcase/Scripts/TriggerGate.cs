using System;
using UnityEngine;
using UnityEngine.Events;

namespace UniSplines.Samples.Showcase
{
    public sealed class TriggerGate : MonoBehaviour
    {
        [SerializeField] SplineContainer _spline;
        [SerializeField] int _group;
        [SerializeField] int _trigger;
        [SerializeField] Renderer[] _paint = Array.Empty<Renderer>();
        [SerializeField] Material _material;

        UnityAction<SplineConsumer> _onCross;
        SplineMarker _subscribed;

        public int Crossings { get; private set; }

        void Awake()
        {
            _onCross = Cross;
        }

        void OnEnable()
        {
            var group = _spline != null ? _spline.GetMarkerGroup(_group) : null;
            if (group == null || (uint)_trigger >= (uint)group.TriggerCount) return;
            _subscribed = group.GetTrigger(_trigger);
            _subscribed.AddListener(_onCross);
        }

        void OnDisable()
        {
            _subscribed?.RemoveListener(_onCross);
            _subscribed = null;
        }

        void Cross(SplineConsumer consumer)
        {
            Crossings++;
            for (var i = 0; i < _paint.Length; i++) _paint[i].sharedMaterial = _material;
        }
    }
}
