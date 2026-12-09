using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    public sealed class MarkerGroup
    {
        [SerializeField] string _name = "Triggers";
        [SerializeField] bool _enabled = true;
        [SerializeField] Color _color = Color.white;
        [SerializeField] List<SplineMarker> _triggers = new List<SplineMarker>();

        public MarkerGroup()
        {
        }

        public MarkerGroup(string name)
        {
            _name = name;
        }

        public string Name
        {
            get => _name;
            set => _name = value;
        }

        public bool Enabled
        {
            get => _enabled;
            set => _enabled = value;
        }

        public Color Color
        {
            get => _color;
            set => _color = value;
        }

        public int TriggerCount => _triggers.Count;

        public SplineMarker GetTrigger(int index)
        {
            return (uint)index < (uint)_triggers.Count ? _triggers[index] : null;
        }

        public SplineMarker AddTrigger(double position, TriggerType type)
        {
            var trigger = new SplineMarker(position, type);
            _triggers.Add(trigger);
            return trigger;
        }

        public SplineMarker AddTrigger(double position, TriggerType type, string name, Color color)
        {
            var trigger = AddTrigger(position, type);
            trigger.Name = name;
            trigger.Color = color;
            return trigger;
        }

        public void RemoveTrigger(int index)
        {
            if ((uint)index < (uint)_triggers.Count) _triggers.RemoveAt(index);
        }

        public void Reset()
        {
            for (var i = 0; i < _triggers.Count; i++) _triggers[i].Reset();
        }

        public void GetTriggers(double from, double to, List<SplineMarker> results)
        {
            results.Clear();
            var low = from < to ? from : to;
            var high = from < to ? to : from;
            for (var i = 0; i < _triggers.Count; i++)
            {
                var position = _triggers[i].Position;
                if (position >= low && position <= high) results.Add(_triggers[i]);
            }
        }
    }
}
