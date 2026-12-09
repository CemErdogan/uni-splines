using System;
using UnityEngine;

namespace UniSplines.Tests
{
    public sealed class PhaseProbe : MonoBehaviour
    {
        public Action OnUpdate;
        public Action OnLateUpdate;
        public Action OnFixedUpdate;

        void Update()
        {
            OnUpdate?.Invoke();
        }

        void LateUpdate()
        {
            OnLateUpdate?.Invoke();
        }

        void FixedUpdate()
        {
            OnFixedUpdate?.Invoke();
        }
    }
}
