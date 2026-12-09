using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UniSplines.Editor;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class EditorGuiComponentTests : EditorGuiFixture
    {
        const int MaxStatesPerComponent = 400;

        static readonly HashSet<string> Untouched = new HashSet<string> { "m_Script", "m_Enabled", "_bending", "_spline" };

        SplineContainer _spline;

        IEnumerator Host<T>(string name, Action<T> setup, string shot) where T : Component
        {
            var gameObject = new GameObject(name);
            gameObject.transform.position = new Vector3(0f, 0.5f, 0f);
            var component = gameObject.AddComponent<T>();
            if (component is SplineConsumer user) user.Spline = _spline;
            if (setup != null) setup(component);
            CollapseUnityComponents(gameObject);
            yield return Show(gameObject);
            if (component is MonoBehaviour) yield return CycleStates(component);
            yield return Gui.Frames();
            if (shot != null) Gui.Shot(Gui.Inspector, shot);
        }

        IEnumerator CycleStates(Object component)
        {
            var serialized = new SerializedObject(component);
            var paths = new List<string>();
            var property = serialized.GetIterator();
            while (property.NextVisible(true) && paths.Count < MaxStatesPerComponent)
            {
                if (Untouched.Contains(property.name) || property.depth > 3) continue;
                if (property.propertyType == SerializedPropertyType.Enum || property.propertyType == SerializedPropertyType.Boolean) paths.Add(property.propertyPath);
            }
            for (var i = 0; i < paths.Count; i++)
            {
                serialized.Update();
                var field = serialized.FindProperty(paths[i]);
                if (field.propertyType == SerializedPropertyType.Boolean)
                {
                    var original = field.boolValue;
                    field.boolValue = !original;
                    serialized.ApplyModifiedProperties();
                    Gui.DrawNow();
                    serialized.Update();
                    serialized.FindProperty(paths[i]).boolValue = original;
                    serialized.ApplyModifiedProperties();
                    continue;
                }
                var index = field.enumValueIndex;
                for (var value = 0; value < field.enumNames.Length; value++)
                {
                    serialized.Update();
                    serialized.FindProperty(paths[i]).enumValueIndex = value;
                    serialized.ApplyModifiedProperties();
                    Gui.DrawNow();
                }
                serialized.Update();
                serialized.FindProperty(paths[i]).enumValueIndex = index;
                serialized.ApplyModifiedProperties();
            }
            Gui.DrawNow();
            yield return Gui.Frames(2);
        }

        static void CollapseUnityComponents(GameObject gameObject)
        {
            var components = gameObject.GetComponents<Component>();
            for (var i = 0; i < components.Length; i++)
            {
                if (components[i] is Renderer || components[i] is MeshFilter || components[i] is ParticleSystem || components[i] is Transform) UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(components[i], false);
            }
        }

        static void SetArraySize(Object component, string path, int size)
        {
            var serialized = new SerializedObject(component);
            serialized.FindProperty(path).arraySize = size;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        IEnumerator BuildSpline(bool closed)
        {
            _spline = CreateSpline("Spline", 6, Vector3.zero);
            if (closed) _spline.Close();
            yield return null;
        }

        [UnityTest]
        public IEnumerator TracerInspectorsInEveryState()
        {
            yield return BuildSpline(false);
            EditorGuiHarness.SetStatic(typeof(SplineMoverEditor), "_speedOpen", true);
            yield return Host<SplineMover>("Follower", follower =>
            {
                follower.StartFromProjection = false;
                SetArraySize(follower, SplineMoverEditor.SpeedKeysField, 2);
            }, "40_follower_start_and_speed_keys");
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            Gui.Shot(Gui.Scene, "41_scene_follower_start_handle");
            EditorGuiHarness.SetStatic(typeof(SplineMoverEditor), "_speedOpen", false);
            var follower = Object.FindAnyObjectByType<SplineMover>();
            yield return Host<SplineAnchor>("Positioner", positioner => positioner.Mode = PositionMode.Distance, null);
            yield return Host<SplineAnchor>("Following", positioner => positioner.FollowTarget = follower, null);
            yield return Host<SplineSnapper>("Projector", projector => projector.Target = follower.transform, null);
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            Gui.Shot(Gui.Scene, "43_scene_projector_line");
        }

        [UnityTest]
        public IEnumerator PlacementParticleAndColliderInspectors()
        {
            yield return BuildSpline(false);
            EditorGuiHarness.SetStatic(typeof(SplinePlacementEditor), "_rulesOpen", true);
            var prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.name = "Prefab";
            yield return Host<SplineObjects>("Objects", objects =>
            {
                var serialized = new SerializedObject(objects);
                var prefabs = serialized.FindProperty(SplineObjectsEditor.PrefabsField);
                prefabs.arraySize = 2;
                prefabs.GetArrayElementAtIndex(0).objectReferenceValue = prefab;
                prefabs.GetArrayElementAtIndex(1).objectReferenceValue = prefab;
                serialized.FindProperty(SplinePlacementEditor.PositioningField).enumValueIndex = (int)Positioning.Clip;
                serialized.FindProperty(SplinePlacementEditor.RandomizeOffsetField).boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }, "44_objects_clip_random_rules");
            EditorGuiHarness.SetStatic(typeof(SplinePlacementEditor), "_rulesOpen", false);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = false };
            yield return Host<SplineInstances>("Instances", instances =>
            {
                var serialized = new SerializedObject(instances);
                serialized.FindProperty(SplineInstancesEditor.MaterialField).objectReferenceValue = material;
                serialized.FindProperty(SplineInstancesEditor.MeshField).objectReferenceValue = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }, "45_instances_instancing_warning");
            Object.DestroyImmediate(material);
            yield return Host<ParticleSystem>("Particles", system =>
            {
                var custom = system.customData;
                custom.enabled = true;
                custom.SetMode(ParticleSystemCustomData.Custom1, ParticleSystemCustomDataMode.Vector);
                system.gameObject.AddComponent<SplineParticles>().Spline = _spline;
                CollapseUnityComponents(system.gameObject);
            }, null);
            yield return CycleStates(Object.FindAnyObjectByType<SplineParticles>());
            Gui.Shot(Gui.Inspector, "46_particles_custom_data_warning");
            yield return Host<SplinePolygonCollider2D>("Polygon", null, null);
            yield return Host<SplineEdgeCollider2D>("Edge", null, null);
            yield return Host<SplineBoxColliders>("Boxes", null, null);
            yield return Host<SplineCapsuleColliders>("Capsules", null, null);
        }

        [UnityTest]
        public IEnumerator LengthMorphAndBenderInspectors()
        {
            yield return BuildSpline(false);
            yield return Host<SplineLength>("Length", length => SetArraySize(length, SplineLengthEditor.EventsField, 2), "48_length_two_events");
            yield return Host<SplineLength>("LengthEmpty", null, null);
            var morph = _spline.gameObject.AddComponent<SplineBlend>();
            yield return Show(_spline.gameObject);
            morph.AddChannel("Base");
            morph.AddChannel("Wave");
            yield return CycleStates(morph);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_pointsOpen", false);
            yield return Gui.Frames();
            Gui.Shot(Gui.Inspector, "49_morph_two_channels");
            yield return Host<SplineBender>("Bender", bender =>
            {
                var child = GameObject.CreatePrimitive(PrimitiveType.Cube);
                child.transform.SetParent(bender.transform, false);
                var second = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                second.transform.SetParent(bender.transform, false);
                second.transform.localPosition = new Vector3(1f, 0f, 0f);
                bender.RefreshObjects();
            }, null);
            var benderObject = Object.FindAnyObjectByType<SplineBender>();
            yield return Frame(new Vector3(1f, 0.5f, 0f), 4f);
            Gui.Shot(Gui.Scene, "50_scene_bender_hierarchy_bounds");
            benderObject.Bend();
            yield return Gui.Frames();
            Gui.Shot(Gui.Inspector, "51_bender_bending_objects");
        }

        [UnityTest]
        public IEnumerator MeshGeneratorInspectorsAndTextInspector()
        {
            yield return BuildSpline(false);
            var types = TypeCache.GetTypesDerivedFrom<SplineMeshGenerator>();
            var shot = false;
            foreach (var type in types)
            {
                if (type.IsAbstract || type.Assembly != typeof(SplineMeshGenerator).Assembly) continue;
                var gameObject = new GameObject(type.Name);
                var generator = (SplineMeshGenerator)gameObject.AddComponent(type);
                generator.Spline = _spline;
                CollapseUnityComponents(gameObject);
                yield return Show(gameObject);
                yield return CycleStates(generator);
                if (type != typeof(SplineTube) || shot) continue;
                shot = true;
                Gui.Shot(Gui.Inspector, "52_mesh_inspector_tube");
            }
            var text = Type.GetType("UniSplines.SplineText, UniSplines.TextMeshPro");
            if (text == null) yield break;
            var host = new GameObject("Text");
            ((SplineConsumer)host.AddComponent(text)).Spline = _spline;
            yield return Show(host);
            yield return CycleStates(host.GetComponent(text));
            Gui.Shot(Gui.Inspector, "53_spline_text_without_tmp");
        }

        [UnityTest]
        public IEnumerator UserBaseInspectorModifiersClipsAndMissingSpline()
        {
            yield return BuildSpline(true);
            var host = new GameObject("User");
            var user = host.AddComponent<SplineAnchor>();
            yield return Show(host);
            yield return Gui.Frames();
            user.Spline = _spline;
            user.SetClipRange(0.8, 0.2);
            var serialized = new SerializedObject(user);
            var groups = new[] { "_offsetModifier", "_rotationModifier", "_colorModifier", "_sizeModifier" };
            for (var g = 0; g < groups.Length; g++)
            {
                var keys = serialized.FindProperty(groups[g] + "._keys");
                keys.arraySize = 1;
                var region = keys.GetArrayElementAtIndex(0).FindPropertyRelative(nameof(OffsetKey.Region));
                region.FindPropertyRelative(nameof(ModifierRegion.Start)).doubleValue = g == 0 ? 0.85 : 0.1 + 0.2 * g;
                region.FindPropertyRelative(nameof(ModifierRegion.End)).doubleValue = g == 0 ? 0.15 : 0.25 + 0.2 * g;
                region.FindPropertyRelative(nameof(ModifierRegion.CenterStart)).floatValue = 0.25f;
                region.FindPropertyRelative(nameof(ModifierRegion.CenterEnd)).floatValue = 0.75f;
                region.FindPropertyRelative(nameof(ModifierRegion.Blend)).floatValue = 1f;
            }
            var offset = serialized.FindProperty("_offsetModifier._keys").GetArrayElementAtIndex(0).FindPropertyRelative(nameof(OffsetKey.Offset));
            offset.FindPropertyRelative("x").floatValue = 0.5f;
            offset.FindPropertyRelative("y").floatValue = 1f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_modifiersOpen", true);
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedUser", user);
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedKey", 0);
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            var kinds = Enum.GetValues(EditorGuiHarness.GetStatic(typeof(SplineConsumerEditor), "_selectedKind").GetType());
            for (var k = 0; k < groups.Length; k++)
            {
                EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedKind", kinds.GetValue(k));
                yield return Gui.Frames();
                if (k == 0) Gui.Shot(Gui.Scene, "5" + (4 + k) + "_scene_modifier_handles_" + kinds.GetValue(k));
            }
            Gui.Shot(Gui.Inspector, "56_user_modifiers_wrapped_clip");
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedKey", -1);
            var drawAll = (bool[])EditorGuiHarness.GetStatic(typeof(SplineConsumerEditor), "DrawAll");
            for (var i = 0; i < drawAll.Length; i++) drawAll[i] = true;
            yield return Gui.Frames();
            Gui.Shot(Gui.Scene, "57_scene_modifiers_draw_all");
            _spline.Break();
            yield return Gui.Frames();
        }

        [UnityTest]
        public IEnumerator NodeInspectorConnectionsAndScenePicking()
        {
            yield return BuildSpline(false);
            _spline.ConvertToBezier();
            var other = CreateSpline("Other", 3, new Vector3(4f, 0f, 4f));
            var node = new GameObject("Node").AddComponent<SplineNode>();
            yield return Show(node.gameObject);
            NodeConnect.Connect(node, _spline, 2, FirstConnection.SnapAndAlign);
            yield return Gui.Frames();
            Assert.That(node.ConnectionCount, Is.EqualTo(1));
            EditorGuiHarness.SetStatic(typeof(SplineNodeEditor), "_pickingNode", node);
            typeof(SplineNodeEditor).GetMethod("RefreshCandidates", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
            yield return Frame(new Vector3(5f, 0f, 2f), 8f);
            yield return Gui.Calibrate();
            yield return Gui.Probe(other.GetPoint(1).Position);
            Gui.Shot(Gui.Scene, "59_scene_node_pick_point");
            Gui.Mouse(EventType.MouseMove, Gui.Probed);
            Gui.Mouse(EventType.MouseDown, Gui.Probed);
            Gui.Mouse(EventType.MouseUp, Gui.Probed);
            yield return Gui.Frames();
            Assert.That(node.ConnectionCount, Is.EqualTo(2), "Picking a point in the scene did not connect it.");
            Assert.That(EditorGuiHarness.GetStatic(typeof(SplineNodeEditor), "_pickingNode"), Is.Null);
            Gui.Shot(Gui.Inspector, "60_node_two_connections");
        }
    }
}
