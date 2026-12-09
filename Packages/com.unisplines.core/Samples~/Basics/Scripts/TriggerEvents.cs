using UnityEngine;
using UnityEngine.Events;

namespace UniSplines.Samples.Basics
{
    [RequireComponent(typeof(SplineMover))]
    public sealed class TriggerEvents : MonoBehaviour
    {
        const string GroupName = "Checkpoints";
        const string CrossedMessage = "Checkpoint crossed";

        [SerializeField] int _triggerCount = 4;

        SplineMover _mover;
        SplineContainer _spline;
        MarkerGroup _group;
        UnityAction<SplineConsumer> _onCrossed;

        public int TriggerCount => _triggerCount;

        public int Crossings { get; private set; }

        void Awake()
        {
            _mover = GetComponent<SplineMover>();
            _onCrossed = Crossed;
        }

        void OnEnable()
        {
            _spline = _mover.Spline;
            if (_spline == null) return;
            _mover.MarkerGroup = _spline.MarkerGroupCount;
            _mover.UseTriggers = true;
            _group = _spline.AddMarkerGroup(GroupName);
            for (var i = 0; i < _triggerCount; i++)
            {
                var trigger = _group.AddTrigger((i + 0.5) / _triggerCount, TriggerType.Forward);
                trigger.AddListener(_onCrossed);
            }
        }

        void OnDisable()
        {
            if (_group == null) return;
            if (_spline != null)
            {
                for (var i = _spline.MarkerGroupCount - 1; i >= 0; i--)
                {
                    if (_spline.GetMarkerGroup(i) == _group) _spline.RemoveMarkerGroup(i);
                }
            }
            _mover.UseTriggers = false;
            _group = null;
        }

        void Crossed(SplineConsumer consumer)
        {
            Crossings++;
            Debug.Log(CrossedMessage, consumer);
        }
    }
}
