using UnityEngine;

namespace UniSplines.Editor
{
    public static class InspectorRules
    {
        public static bool MissingBody(PhysicsMode mode, bool hasRigidbody, bool hasRigidbody2D)
        {
            if (mode == PhysicsMode.Rigidbody) return !hasRigidbody;
            if (mode == PhysicsMode.Rigidbody2D) return !hasRigidbody2D;
            return false;
        }

        public static bool MissingBody(PhysicsMode mode, Transform owner)
        {
            if (owner == null) return false;
            return MissingBody(mode, owner.TryGetComponent<Rigidbody>(out _), owner.TryGetComponent<Rigidbody2D>(out _));
        }

        public static bool ShowsAxis(bool is2D, int axis, bool rotation)
        {
            if (!is2D) return true;
            return rotation ? axis == 2 : axis != 2;
        }

        public static bool CustomDataConflict(bool moduleEnabled, ParticleSystemCustomDataMode mode)
        {
            return moduleEnabled && mode != ParticleSystemCustomDataMode.Disabled;
        }

        public static bool CustomDataConflict(ParticleSystem system, ParticleSystemCustomData stream)
        {
            if (system == null) return false;
            var module = system.customData;
            return CustomDataConflict(module.enabled, module.GetMode(stream));
        }
    }
}
