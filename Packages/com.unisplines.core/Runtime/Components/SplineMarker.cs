using System;
using UnityEngine;
using UnityEngine.Events;

namespace UniSplines
{
    public enum TriggerType
    {
        Both,
        Forward,
        Backward
    }

    [Serializable]
    public sealed class SplineMarker
    {
        [SerializeField] string _name = "Trigger";
        [SerializeField] double _position;
        [SerializeField] TriggerType _type = TriggerType.Both;
        [SerializeField] bool _workOnce;
        [SerializeField] bool _enabled = true;
        [SerializeField] Color _color = Color.white;
        [SerializeField] UnityEvent _onCross = new UnityEvent();

        [NonSerialized] UnityEvent<SplineConsumer> _onCrossUser;
        [NonSerialized] bool _fired;

        public SplineMarker()
        {
        }

        public SplineMarker(double position, TriggerType type = TriggerType.Both)
        {
            _position = position;
            _type = type;
        }

        public string Name
        {
            get => _name;
            set => _name = value;
        }

        public double Position
        {
            get => _position;
            set => _position = value;
        }

        public TriggerType Type
        {
            get => _type;
            set => _type = value;
        }

        public bool WorkOnce
        {
            get => _workOnce;
            set => _workOnce = value;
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

        public UnityEvent OnCross => _onCross;

        public void AddListener(UnityAction listener)
        {
            _onCross.AddListener(listener);
        }

        public void AddListener(UnityAction<SplineConsumer> listener)
        {
            if (_onCrossUser == null) _onCrossUser = new UnityEvent<SplineConsumer>();
            _onCrossUser.AddListener(listener);
        }

        public void RemoveListener(UnityAction listener)
        {
            _onCross.RemoveListener(listener);
        }

        public void RemoveListener(UnityAction<SplineConsumer> listener)
        {
            _onCrossUser?.RemoveListener(listener);
        }

        public void RemoveAllListeners()
        {
            _onCross.RemoveAllListeners();
            _onCrossUser?.RemoveAllListeners();
        }

        public void Reset()
        {
            _fired = false;
        }

        public bool Check(double previousPercent, double currentPercent)
        {
            if (!_enabled || (_workOnce && _fired)) return false;
            if (currentPercent > previousPercent) return _type != TriggerType.Backward && _position > previousPercent && _position <= currentPercent;
            if (currentPercent < previousPercent) return _type != TriggerType.Forward && _position < previousPercent && _position >= currentPercent;
            return false;
        }

        internal bool Check(double previousPercent, double currentPercent, bool forward, bool wrapped, out double travelled)
        {
            travelled = _position;
            if (!wrapped) return Check(previousPercent, currentPercent);
            if (!_enabled || (_workOnce && _fired)) return false;
            if (forward)
            {
                if (_type == TriggerType.Backward) return false;
                if (_position > previousPercent && _position <= 1.0) return true;
                travelled = _position + 1.0;
                return _position >= 0.0 && _position <= currentPercent;
            }
            if (_type == TriggerType.Forward) return false;
            if (_position < previousPercent && _position >= 0.0) return true;
            travelled = _position - 1.0;
            return _position >= currentPercent && _position <= 1.0;
        }

        public void Invoke(SplineConsumer user)
        {
            _fired = true;
            _onCross.Invoke();
            _onCrossUser?.Invoke(user);
        }
    }
}
