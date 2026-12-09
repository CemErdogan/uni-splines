using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public abstract class PlacementRule : ScriptableObject
    {
        uint _version;

        public uint Version => _version;

        public void NotifyChanged()
        {
            _version++;
            SplinePlacement.RuleChanged(this);
        }

        protected virtual void OnValidate()
        {
            NotifyChanged();
        }

        public virtual float3 GetOffset(int index, int count)
        {
            return Data.Offset(index, count);
        }

        public virtual float3 GetRotation(int index, int count)
        {
            return Data.Rotation(index, count);
        }

        public virtual float3 GetScale(int index, int count)
        {
            return Data.Scale(index, count);
        }

        internal virtual RuleData Data => new RuleData { Kind = RuleKind.Custom };
    }
}
