using System.Collections.Generic;
using UnityEngine;

namespace UniSplines.Editor
{
    public enum BendToggle
    {
        Enabled,
        ApplyRotation,
        ApplyScale,
        BendMesh,
        BendCollider,
        BendSpline
    }

    public static class BendToggles
    {
        public const int Count = 6;

        public static readonly GUIContent[] Labels = { new GUIContent("On"), new GUIContent("Rot", "Rotation"), new GUIContent("Scale"), new GUIContent("Mesh"), new GUIContent("Coll", "Collider"), new GUIContent("Spline") };

        public static bool Get(in BendProperty property, BendToggle toggle)
        {
            switch (toggle)
            {
                case BendToggle.Enabled: return property.Enabled;
                case BendToggle.ApplyRotation: return property.ApplyRotation;
                case BendToggle.ApplyScale: return property.ApplyScale;
                case BendToggle.BendMesh: return property.BendMesh;
                case BendToggle.BendCollider: return property.BendCollider;
                default: return property.BendSpline;
            }
        }

        public static BendProperty With(BendProperty property, BendToggle toggle, bool value)
        {
            switch (toggle)
            {
                case BendToggle.Enabled: property.Enabled = value; break;
                case BendToggle.ApplyRotation: property.ApplyRotation = value; break;
                case BendToggle.ApplyScale: property.ApplyScale = value; break;
                case BendToggle.BendMesh: property.BendMesh = value; break;
                case BendToggle.BendCollider: property.BendCollider = value; break;
                default: property.BendSpline = value; break;
            }
            return property;
        }

        public static int Apply(SplineBender bender, IReadOnlyList<int> indices, BendToggle toggle, bool value)
        {
            var changed = 0;
            for (var i = 0; i < indices.Count; i++)
            {
                var index = indices[i];
                if ((uint)index >= (uint)bender.ObjectCount) continue;
                var property = bender.GetProperty(index);
                if (Get(property, toggle) == value) continue;
                bender.SetProperty(index, With(property, toggle, value));
                changed++;
            }
            return changed;
        }
    }
}
