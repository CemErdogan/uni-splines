using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class SplinePreferences
    {
        public const SplineType DefaultType = SplineType.CatmullRom;
        public const SplineSpace DefaultSpace = SplineSpace.Local;
        public const int DefaultSampleRate = 10;
        public const bool DefaultIs2D = false;
        public const bool DefaultAlwaysDraw = false;
        public const float DefaultPointSize = 1f;
        public const float DefaultHandleSize = 0.08f;
        public const float DefaultLineThickness = 2f;
        public const bool DefaultStartInCreateMode = false;
        public const string DefaultPresetFolder = "Assets/SplinePresets";

        public static readonly Color DefaultSplineColor = Color.white;
        public static readonly Color DefaultPointColor = Color.white;
        public static readonly Color DefaultHandleColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        public static readonly Color DefaultSelectionColor = new Color(1f, 0.6f, 0.1f, 1f);
        public static readonly Color DefaultTangentColor = new Color(0.3f, 0.7f, 1f, 1f);
        public static readonly Color DefaultNormalColor = new Color(0.4f, 1f, 0.4f, 1f);

        internal static string KeyPrefix = "UniSplines.";

        static bool _loaded;
        static SplineType _type;
        static SplineSpace _space;
        static int _sampleRate;
        static Color _splineColor;
        static bool _is2D;
        static bool _alwaysDraw;
        static float _pointSize;
        static Color _pointColor;
        static float _handleSize;
        static Color _handleColor;
        static Color _selectionColor;
        static Color _tangentColor;
        static Color _normalColor;
        static float _lineThickness;
        static bool _startInCreateMode;
        static string _presetFolder;

        public static SplineType Type
        {
            get { Load(); return _type; }
            set { Load(); if (_type == value) return; _type = value; EditorPrefs.SetInt(Key(nameof(Type)), (int)value); }
        }

        public static SplineSpace Space
        {
            get { Load(); return _space; }
            set { Load(); if (_space == value) return; _space = value; EditorPrefs.SetInt(Key(nameof(Space)), (int)value); }
        }

        public static int SampleRate
        {
            get { Load(); return _sampleRate; }
            set { Load(); if (_sampleRate == value) return; _sampleRate = Mathf.Max(1, value); EditorPrefs.SetInt(Key(nameof(SampleRate)), _sampleRate); }
        }

        public static Color SplineColor
        {
            get { Load(); return _splineColor; }
            set { Load(); if (_splineColor == value) return; _splineColor = value; SetColor(nameof(SplineColor), value); }
        }

        public static bool Is2D
        {
            get { Load(); return _is2D; }
            set { Load(); if (_is2D == value) return; _is2D = value; EditorPrefs.SetBool(Key(nameof(Is2D)), value); }
        }

        public static bool AlwaysDraw
        {
            get { Load(); return _alwaysDraw; }
            set { Load(); if (_alwaysDraw == value) return; _alwaysDraw = value; EditorPrefs.SetBool(Key(nameof(AlwaysDraw)), value); }
        }

        public static float PointSize
        {
            get { Load(); return _pointSize; }
            set { Load(); if (_pointSize == value) return; _pointSize = value; EditorPrefs.SetFloat(Key(nameof(PointSize)), value); }
        }

        public static Color PointColor
        {
            get { Load(); return _pointColor; }
            set { Load(); if (_pointColor == value) return; _pointColor = value; SetColor(nameof(PointColor), value); }
        }

        public static float HandleSize
        {
            get { Load(); return _handleSize; }
            set { Load(); if (_handleSize == value) return; _handleSize = Mathf.Max(0.001f, value); EditorPrefs.SetFloat(Key(nameof(HandleSize)), _handleSize); }
        }

        public static Color HandleColor
        {
            get { Load(); return _handleColor; }
            set { Load(); if (_handleColor == value) return; _handleColor = value; SetColor(nameof(HandleColor), value); }
        }

        public static Color SelectionColor
        {
            get { Load(); return _selectionColor; }
            set { Load(); if (_selectionColor == value) return; _selectionColor = value; SetColor(nameof(SelectionColor), value); }
        }

        public static Color TangentColor
        {
            get { Load(); return _tangentColor; }
            set { Load(); if (_tangentColor == value) return; _tangentColor = value; SetColor(nameof(TangentColor), value); }
        }

        public static Color NormalColor
        {
            get { Load(); return _normalColor; }
            set { Load(); if (_normalColor == value) return; _normalColor = value; SetColor(nameof(NormalColor), value); }
        }

        public static float LineThickness
        {
            get { Load(); return _lineThickness; }
            set { Load(); if (_lineThickness == value) return; _lineThickness = Mathf.Max(0f, value); EditorPrefs.SetFloat(Key(nameof(LineThickness)), _lineThickness); }
        }

        public static bool StartInCreateMode
        {
            get { Load(); return _startInCreateMode; }
            set { Load(); if (_startInCreateMode == value) return; _startInCreateMode = value; EditorPrefs.SetBool(Key(nameof(StartInCreateMode)), value); }
        }

        public static string PresetFolder
        {
            get { Load(); return _presetFolder; }
            set { Load(); if (_presetFolder == value) return; _presetFolder = string.IsNullOrEmpty(value) ? DefaultPresetFolder : value; EditorPrefs.SetString(Key(nameof(PresetFolder)), _presetFolder); }
        }

        public static ControlPoint NewPoint(Vector3 position, Vector3 normal)
        {
            return new ControlPoint(position) { Normal = normal, Size = PointSize, Color = PointColor };
        }

        public static void ApplyDefaults(SplineContainer container)
        {
            container.Type = Type;
            container.Space = Space;
            container.SampleRate = SampleRate;
            container.Color = SplineColor;
            container.Is2D = Is2D;
            container.AlwaysDraw = AlwaysDraw;
        }

        public static void ResetToDefaults()
        {
            for (var i = 0; i < Names.Length; i++) EditorPrefs.DeleteKey(Key(Names[i]));
            Reload();
        }

        public static void Reload()
        {
            _loaded = false;
            Load();
        }

        static readonly string[] Names =
        {
            nameof(Type), nameof(Space), nameof(SampleRate), nameof(SplineColor), nameof(Is2D), nameof(AlwaysDraw),
            nameof(PointSize), nameof(PointColor), nameof(HandleSize), nameof(HandleColor), nameof(SelectionColor),
            nameof(TangentColor), nameof(NormalColor), nameof(LineThickness), nameof(StartInCreateMode), nameof(PresetFolder)
        };

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _type = (SplineType)EditorPrefs.GetInt(Key(nameof(Type)), (int)DefaultType);
            _space = (SplineSpace)EditorPrefs.GetInt(Key(nameof(Space)), (int)DefaultSpace);
            _sampleRate = Mathf.Max(1, EditorPrefs.GetInt(Key(nameof(SampleRate)), DefaultSampleRate));
            _splineColor = GetColor(nameof(SplineColor), DefaultSplineColor);
            _is2D = EditorPrefs.GetBool(Key(nameof(Is2D)), DefaultIs2D);
            _alwaysDraw = EditorPrefs.GetBool(Key(nameof(AlwaysDraw)), DefaultAlwaysDraw);
            _pointSize = EditorPrefs.GetFloat(Key(nameof(PointSize)), DefaultPointSize);
            _pointColor = GetColor(nameof(PointColor), DefaultPointColor);
            _handleSize = Mathf.Max(0.001f, EditorPrefs.GetFloat(Key(nameof(HandleSize)), DefaultHandleSize));
            _handleColor = GetColor(nameof(HandleColor), DefaultHandleColor);
            _selectionColor = GetColor(nameof(SelectionColor), DefaultSelectionColor);
            _tangentColor = GetColor(nameof(TangentColor), DefaultTangentColor);
            _normalColor = GetColor(nameof(NormalColor), DefaultNormalColor);
            _lineThickness = Mathf.Max(0f, EditorPrefs.GetFloat(Key(nameof(LineThickness)), DefaultLineThickness));
            _startInCreateMode = EditorPrefs.GetBool(Key(nameof(StartInCreateMode)), DefaultStartInCreateMode);
            _presetFolder = EditorPrefs.GetString(Key(nameof(PresetFolder)), DefaultPresetFolder);
            if (string.IsNullOrEmpty(_presetFolder)) _presetFolder = DefaultPresetFolder;
        }

        static string Key(string name)
        {
            return KeyPrefix + name;
        }

        static Color GetColor(string name, Color fallback)
        {
            var text = EditorPrefs.GetString(Key(name), string.Empty);
            return text.Length > 0 && ColorUtility.TryParseHtmlString("#" + text, out var color) ? color : fallback;
        }

        static void SetColor(string name, Color color)
        {
            EditorPrefs.SetString(Key(name), ColorUtility.ToHtmlStringRGBA(color));
        }
    }
}
