using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public sealed class EditorGuiHarness
    {
        public const int FramesPerStep = 4;
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public EditorWindow Inspector { get; private set; }
        public SceneView Scene { get; private set; }

        Vector3[] _probeWorld = Array.Empty<Vector3>();
        bool _probed;
        Vector2 _offset;
        Vector2 _seen;
        bool _calibrated;

        static readonly string ShotFolder = Environment.GetEnvironmentVariable("UNISPLINES_SHOTS");

        public void Open()
        {
            var inspectorType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.InspectorWindow");
            Inspector = (EditorWindow)ScriptableObject.CreateInstance(inspectorType);
            Inspector.Show();
            Inspector.position = new Rect(40f, 60f, 350f, 1000f);
            Scene = ScriptableObject.CreateInstance<SceneView>();
            Scene.Show();
            Scene.position = new Rect(400f, 60f, 900f, 640f);
            Scene.in2DMode = false;
            Scene.drawGizmos = true;
        }

        public void Close()
        {
            if (Inspector != null) Inspector.Close();
            if (Scene != null) Scene.Close();
        }

        public IEnumerator Frames(int count = FramesPerStep)
        {
            for (var frame = 0; frame < count; frame++)
            {
                InternalEditorUtility.RepaintAllViews();
                SceneView.RepaintAll();
                yield return null;
            }
        }

        public void DrawNow()
        {
            var repaint = typeof(EditorWindow).GetMethod("RepaintImmediately", Any);
            repaint.Invoke(Inspector, null);
            repaint.Invoke(Scene, null);
        }

        public void LookAt(Vector3 center, float size)
        {
            Scene.LookAtDirect(center, Quaternion.Euler(50f, 0f, 0f), size);
        }

        public void Shot(EditorWindow window, string name)
        {
            if (string.IsNullOrEmpty(ShotFolder)) return;
            var texture = Grab(window);
            Directory.CreateDirectory(ShotFolder);
            File.WriteAllBytes(Path.Combine(ShotFolder, name + ".png"), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        static Texture2D Grab(EditorWindow window)
        {
            var repaint = typeof(EditorWindow).GetMethod("RepaintImmediately", Any);
            if (repaint != null) repaint.Invoke(window, null);
            var parent = typeof(EditorWindow).GetField("m_Parent", Any).GetValue(window);
            var grab = parent.GetType().GetMethod("GrabPixels", Any);
            var scale = EditorGUIUtility.pixelsPerPoint;
            var size = window.position.size;
            var width = Mathf.RoundToInt(size.x * scale);
            var height = Mathf.RoundToInt(size.y * scale);
            var target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            grab.Invoke(parent, new object[] { target, new Rect(0f, 0f, width, height) });
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            var pixels = texture.GetPixels32();
            var flipped = new Color32[pixels.Length];
            for (var row = 0; row < height; row++) Array.Copy(pixels, row * width, flipped, (height - 1 - row) * width, width);
            texture.SetPixels32(flipped);
            texture.Apply();
            RenderTexture.active = previous;
            target.Release();
            Object.DestroyImmediate(target);
            return texture;
        }

        public IEnumerator Probe(params Vector3[] world)
        {
            _probeWorld = world;
            Probes = new Vector2[world.Length];
            _probed = false;
            SceneView.duringSceneGui += ProbeGUI;
            for (var frame = 0; frame < 20 && !_probed; frame++)
            {
                Scene.Repaint();
                yield return null;
            }
            SceneView.duringSceneGui -= ProbeGUI;
        }

        public Vector2[] Probes { get; private set; } = Array.Empty<Vector2>();

        public Vector2 Probed => Probes[0];

        public bool HasProbe => _probed;

        public float ProbedHandleSize { get; private set; }

        void ProbeGUI(SceneView view)
        {
            if (view != Scene || Event.current.type != EventType.Repaint) return;
            for (var i = 0; i < _probeWorld.Length; i++) Probes[i] = HandleUtility.WorldToGUIPoint(_probeWorld[i]) + _offset;
            if (_probeWorld.Length > 0) ProbedHandleSize = HandleUtility.GetHandleSize(_probeWorld[0]);
            _probed = true;
        }

        public IEnumerator Calibrate()
        {
            var sent = new Vector2(Scene.position.width * 0.5f, Scene.position.height * 0.5f);
            _calibrated = false;
            SceneView.duringSceneGui += CalibrateGUI;
            for (var attempt = 0; attempt < 10 && !_calibrated; attempt++)
            {
                Mouse(EventType.MouseMove, sent);
                yield return null;
            }
            SceneView.duringSceneGui -= CalibrateGUI;
            _offset = sent - _seen;
            Assert.That(_calibrated, Is.True, "The scene view never received the calibration mouse move.");
        }

        void CalibrateGUI(SceneView view)
        {
            if (view != Scene || Event.current.type != EventType.MouseMove) return;
            _seen = Event.current.mousePosition;
            _calibrated = true;
        }

        public void Mouse(EventType type, Vector2 position, EventModifiers modifiers = EventModifiers.None)
        {
            var e = new Event { type = type, mousePosition = position, button = 0, modifiers = modifiers, clickCount = type == EventType.MouseDown ? 1 : 0 };
            if (type == EventType.MouseDrag || type == EventType.MouseMove) e.delta = Vector2.one;
            Scene.SendEvent(e);
        }

        public void Command(string name)
        {
            Scene.SendEvent(new Event { type = EventType.ValidateCommand, commandName = name });
            Scene.SendEvent(new Event { type = EventType.ExecuteCommand, commandName = name });
        }

        public static void SetStatic(Type type, string field, object value)
        {
            type.GetField(field, Any).SetValue(null, value);
        }

        public static object GetStatic(Type type, string field)
        {
            return type.GetField(field, Any).GetValue(null);
        }

        public void Key(KeyCode key, EventModifiers modifiers = EventModifiers.None)
        {
            Scene.SendEvent(new Event { type = EventType.KeyDown, keyCode = key, modifiers = modifiers });
            Scene.SendEvent(new Event { type = EventType.KeyUp, keyCode = key, modifiers = modifiers });
        }

    }
}
