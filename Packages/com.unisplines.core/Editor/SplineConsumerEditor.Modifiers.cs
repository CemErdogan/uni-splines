using Unity.Mathematics;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace UniSplines.Editor
{
    public partial class SplineConsumerEditor
    {
        internal enum ModifierKind
        {
            Offset,
            Rotation,
            Color,
            Size,
            MeshScale
        }

        static readonly string[] GroupFields = { "_offsetModifier", "_rotationModifier", "_colorModifier", "_sizeModifier", "_meshScaleModifier" };
        static readonly string[] GroupNames = { "Offset", "Rotation", "Color", "Size", "Mesh Scale" };
        static readonly Color[] GroupColors = { new Color(0.3f, 0.85f, 1f, 0.8f), new Color(1f, 0.4f, 0.9f, 0.8f), new Color(1f, 0.9f, 0.3f, 0.8f), new Color(0.4f, 1f, 0.5f, 0.8f), new Color(1f, 0.6f, 0.3f, 0.8f) };
        static readonly GUIContent DrawAllLabel = new GUIContent("Draw All", "Draw the region of every key of this group in the scene view.");
        static readonly bool[] DrawAll = new bool[5];

        readonly ReorderableList[] _lists = new ReorderableList[5];
        static SplineConsumer _selectedUser;
        static ModifierKind _selectedKind;
        static int _selectedKey = -1;

        void DrawModifierGroup(ModifierKind kind)
        {
            var group = serializedObject.FindProperty(GroupFields[(int)kind]);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(GroupNames[(int)kind], EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            DrawAll[(int)kind] = EditorGUILayout.ToggleLeft(DrawAllLabel, DrawAll[(int)kind], GUILayout.Width(80f));
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Slider(group.FindPropertyRelative("_blend"), 0f, 1f, "Blend");
            var list = ListFor(kind, group.FindPropertyRelative("_keys"));
            list.index = ReferenceEquals(_selectedUser, target) && _selectedKind == kind ? _selectedKey : -1;
            list.DoLayoutList();
        }

        internal ReorderableList ListFor(ModifierKind kind, SerializedProperty keys)
        {
            var list = _lists[(int)kind];
            if (list != null && list.serializedProperty.propertyPath == keys.propertyPath && list.serializedProperty.serializedObject == serializedObject) return list;
            list = new ReorderableList(serializedObject, keys, true, false, true, true);
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                var element = keys.serializedObject.FindProperty(keys.propertyPath).GetArrayElementAtIndex(index);
                EditorGUI.PropertyField(new Rect(rect.x + 10f, rect.y, rect.width - 10f, rect.height), element, new GUIContent("Key " + index), true);
            };
            list.elementHeightCallback = index =>
            {
                var element = keys.serializedObject.FindProperty(keys.propertyPath).GetArrayElementAtIndex(index);
                return EditorGUI.GetPropertyHeight(element, true) + 2f;
            };
            list.onSelectCallback = selected =>
            {
                _selectedUser = (SplineConsumer)target;
                _selectedKind = kind;
                _selectedKey = selected.index;
                SceneView.RepaintAll();
            };
            list.onReorderCallback = reordered =>
            {
                if (ReferenceEquals(_selectedUser, target) && _selectedKind == kind) _selectedKey = reordered.index;
            };
            list.onAddCallback = added =>
            {
                var array = added.serializedProperty;
                var first = array.arraySize == 0;
                array.arraySize++;
                var key = array.GetArrayElementAtIndex(array.arraySize - 1);
                if (first && kind == ModifierKind.Color) key.FindPropertyRelative(nameof(ColorKey.Color)).colorValue = Color.white;
                if (first && kind == ModifierKind.MeshScale) SetOne(key.FindPropertyRelative(nameof(MeshScaleKey.Scale)));
                var region = key.FindPropertyRelative(nameof(OffsetKey.Region));
                region.FindPropertyRelative(nameof(ModifierRegion.Start)).doubleValue = 0.0;
                region.FindPropertyRelative(nameof(ModifierRegion.End)).doubleValue = 1.0;
                region.FindPropertyRelative(nameof(ModifierRegion.CenterStart)).floatValue = 0.25f;
                region.FindPropertyRelative(nameof(ModifierRegion.CenterEnd)).floatValue = 0.75f;
                region.FindPropertyRelative(nameof(ModifierRegion.Blend)).floatValue = 1f;
                _selectedUser = (SplineConsumer)target;
                _selectedKind = kind;
                _selectedKey = array.arraySize - 1;
            };
            list.onRemoveCallback = removed =>
            {
                removed.serializedProperty.DeleteArrayElementAtIndex(removed.index);
                _selectedKey = -1;
            };
            _lists[(int)kind] = list;
            return list;
        }

        void ModifierHandles(SplineConsumer user)
        {
            if (_selectedKey < 0 || !ReferenceEquals(_selectedUser, user)) return;
            var serialized = SceneObject();
            var keys = serialized.FindProperty(GroupFields[(int)_selectedKind]).FindPropertyRelative("_keys");
            if (_selectedKey >= keys.arraySize) return;
            var key = keys.GetArrayElementAtIndex(_selectedKey);
            var regionProperty = key.FindPropertyRelative(nameof(OffsetKey.Region));
            var region = ReadRegion(regionProperty);
            var spline = user.Spline;
            var closed = spline.Closed;
            var changed = false;
            var startId = GUIUtility.GetControlID(FocusType.Passive);
            var endId = GUIUtility.GetControlID(FocusType.Passive);
            var innerStartId = GUIUtility.GetControlID(FocusType.Passive);
            var innerEndId = GUIUtility.GetControlID(FocusType.Passive);
            var centerId = GUIUtility.GetControlID(FocusType.Passive);
            if (PercentHandle(startId, spline, region.Start, 1.2f, Color.white, out var start))
            {
                region = RegionMath.SetStart(region, start, closed);
                changed = true;
            }
            if (PercentHandle(endId, spline, region.End, 1.2f, Color.white, out var end))
            {
                region = RegionMath.SetEnd(region, end, closed);
                changed = true;
            }
            if (PercentHandle(innerStartId, spline, RegionMath.Percent(region, region.CenterStart), 0.8f, Color.yellow, out var innerStart))
            {
                region.CenterStart = math.min(RegionMath.Fraction(region, innerStart), region.CenterEnd);
                changed = true;
            }
            if (PercentHandle(innerEndId, spline, RegionMath.Percent(region, region.CenterEnd), 0.8f, Color.yellow, out var innerEnd))
            {
                region.CenterEnd = math.max(RegionMath.Fraction(region, innerEnd), region.CenterStart);
                changed = true;
            }
            var middle = RegionMath.Percent(region, 0.5f);
            if ((Event.current.shift || GUIUtility.hotControl == centerId) && PercentHandle(centerId, spline, middle, 1.6f, SplinePreferences.SelectionColor, out var moved))
            {
                region = RegionMath.Slide(region, SlideDelta(region, moved - middle, closed));
                changed = true;
            }
            if (changed) WriteRegion(regionProperty, region);
            if (_selectedKind == ModifierKind.Offset) OffsetHandle(spline, key, middle);
            if (_selectedKind == ModifierKind.Rotation) RotationHandle(spline, key, middle);
            if (serialized.ApplyModifiedProperties()) Repaint();
        }

        void DrawAllRegions(SplineConsumer user)
        {
            var spline = user.Spline;
            SerializedObject serialized = null;
            for (var kind = 0; kind < GroupFields.Length; kind++)
            {
                if (!DrawAll[kind]) continue;
                if (serialized == null) serialized = SceneObject();
                var group = serialized.FindProperty(GroupFields[kind]);
                if (group == null) continue;
                var keys = group.FindPropertyRelative("_keys");
                Handles.color = GroupColors[kind];
                for (var k = 0; k < keys.arraySize; k++)
                {
                    var region = ReadRegion(keys.GetArrayElementAtIndex(k).FindPropertyRelative(nameof(OffsetKey.Region)));
                    SplineDrawing.Draw(spline, GroupColors[kind], SplinePreferences.LineThickness + 4f, false, region.Start, region.End);
                    Vector3 start = spline.EvaluatePosition(region.Start);
                    Vector3 end = spline.EvaluatePosition(region.End);
                    var size = HandleUtility.GetHandleSize(start) * SplinePreferences.HandleSize;
                    Handles.SphereHandleCap(0, start, Quaternion.identity, size, EventType.Repaint);
                    Handles.SphereHandleCap(0, end, Quaternion.identity, HandleUtility.GetHandleSize(end) * SplinePreferences.HandleSize, EventType.Repaint);
                    Handles.Label(spline.EvaluatePosition(RegionMath.Percent(region, 0.5f)), GroupNames[kind] + " " + k);
                }
            }
        }

        static double SlideDelta(in ModifierRegion region, double delta, bool closed)
        {
            if (closed)
            {
                if (delta > 0.5) delta -= 1.0;
                if (delta < -0.5) delta += 1.0;
                return delta;
            }
            if (region.Wraps) return 0.0;
            return math.clamp(delta, -region.Start, 1.0 - region.End);
        }

        static bool PercentHandle(int id, SplineContainer spline, double percent, float scale, Color color, out double result)
        {
            result = percent;
            Vector3 position = spline.EvaluatePosition(percent);
            var size = HandleUtility.GetHandleSize(position) * SplinePreferences.HandleSize * scale;
            Handles.color = color;
            EditorGUI.BeginChangeCheck();
            Handles.FreeMoveHandle(id, position, size, Vector3.zero, Handles.SphereHandleCap);
            if (!EditorGUI.EndChangeCheck()) return false;
            var ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
            return SplineRayHit.ProjectRay(spline, ray, 16, out result, out _);
        }

        static void OffsetHandle(SplineContainer spline, SerializedProperty key, double percent)
        {
            var sample = spline.Evaluate(percent);
            var offset = key.FindPropertyRelative(nameof(OffsetKey.Offset));
            var x = offset.FindPropertyRelative("x");
            var y = offset.FindPropertyRelative("y");
            Vector3 origin = sample.Position;
            Vector3 right = math.normalizesafe(sample.Right);
            Vector3 up = math.normalizesafe(sample.Up);
            var current = origin + right * x.floatValue + up * y.floatValue;
            Handles.color = SplinePreferences.SelectionColor;
            Handles.DrawDottedLine(origin, current, 3f);
            EditorGUI.BeginChangeCheck();
            var moved = Handles.FreeMoveHandle(current, HandleUtility.GetHandleSize(current) * SplinePreferences.HandleSize * 1.2f, Vector3.zero, Handles.RectangleHandleCap);
            if (!EditorGUI.EndChangeCheck()) return;
            x.floatValue = Vector3.Dot(moved - origin, right);
            y.floatValue = Vector3.Dot(moved - origin, up);
        }

        static void RotationHandle(SplineContainer spline, SerializedProperty key, double percent)
        {
            var sample = spline.Evaluate(percent);
            var rotation = key.FindPropertyRelative(nameof(RotationKey.Rotation));
            var x = rotation.FindPropertyRelative("x");
            var y = rotation.FindPropertyRelative("y");
            var z = rotation.FindPropertyRelative("z");
            Quaternion frame = sample.Rotation;
            var current = frame * Quaternion.Euler(x.floatValue, y.floatValue, z.floatValue);
            EditorGUI.BeginChangeCheck();
            var rotated = Handles.RotationHandle(current, sample.Position);
            if (!EditorGUI.EndChangeCheck()) return;
            var euler = (Quaternion.Inverse(frame) * rotated).eulerAngles;
            x.floatValue = euler.x;
            y.floatValue = euler.y;
            z.floatValue = euler.z;
        }

        static void SetOne(SerializedProperty scale)
        {
            scale.FindPropertyRelative("x").floatValue = 1f;
            scale.FindPropertyRelative("y").floatValue = 1f;
            scale.FindPropertyRelative("z").floatValue = 1f;
        }

        static ModifierRegion ReadRegion(SerializedProperty region)
        {
            return new ModifierRegion(
                region.FindPropertyRelative(nameof(ModifierRegion.Start)).doubleValue,
                region.FindPropertyRelative(nameof(ModifierRegion.End)).doubleValue,
                region.FindPropertyRelative(nameof(ModifierRegion.CenterStart)).floatValue,
                region.FindPropertyRelative(nameof(ModifierRegion.CenterEnd)).floatValue,
                region.FindPropertyRelative(nameof(ModifierRegion.Blend)).floatValue);
        }

        static void WriteRegion(SerializedProperty property, in ModifierRegion region)
        {
            property.FindPropertyRelative(nameof(ModifierRegion.Start)).doubleValue = region.Start;
            property.FindPropertyRelative(nameof(ModifierRegion.End)).doubleValue = region.End;
            property.FindPropertyRelative(nameof(ModifierRegion.CenterStart)).floatValue = region.CenterStart;
            property.FindPropertyRelative(nameof(ModifierRegion.CenterEnd)).floatValue = region.CenterEnd;
        }
    }
}
