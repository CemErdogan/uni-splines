using System;
using UnityEngine;
using UnityEngine.Events;

namespace UniSplines
{
    [Serializable]
    public sealed class LengthEvent
    {
        [SerializeField] float _targetLength;
        [SerializeField] LengthEventMode _mode = LengthEventMode.Both;
        [SerializeField] UnityEvent _onCross = new UnityEvent();

        public LengthEvent()
        {
        }

        public LengthEvent(float targetLength, LengthEventMode mode)
        {
            _targetLength = targetLength;
            _mode = mode;
        }

        public float TargetLength
        {
            get => _targetLength;
            set => _targetLength = value;
        }

        public LengthEventMode Mode
        {
            get => _mode;
            set => _mode = value;
        }

        public UnityEvent OnCross => _onCross ??= new UnityEvent();

        internal void Check(float previous, float current)
        {
            var growing = previous < _targetLength && current >= _targetLength;
            var shrinking = previous > _targetLength && current <= _targetLength;
            var fire = _mode == LengthEventMode.Growing ? growing : _mode == LengthEventMode.Shrinking ? shrinking : growing || shrinking;
            if (fire) OnCross.Invoke();
        }
    }
}
