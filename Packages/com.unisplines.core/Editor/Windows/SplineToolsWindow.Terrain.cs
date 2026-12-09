using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineToolsWindow
    {
        const int PreviewSize = 160;
        const int ProfileWidth = 160;
        const int ProfileHeight = 48;

        [SerializeField] TerrainLevelSettings _terrainSettings = new TerrainLevelSettings();
        [SerializeField] Terrain _terrain;

        TerrainLeveler _leveler;
        LevelPaths _levelPaths;
        Texture2D _heightTexture;
        Texture2D _maskTexture;
        Texture2D _profileTexture;
        Color32[] _pixels;

        void DrawTerrain()
        {
            if (_terrain == null) _terrain = FindTerrain();
            _terrain = (Terrain)EditorGUILayout.ObjectField("Terrain", _terrain, typeof(Terrain), true);
            EditorGUI.BeginChangeCheck();
            _terrainSettings.BrushRadius = math.max(0f, EditorGUILayout.FloatField("Brush Radius", _terrainSettings.BrushRadius));
            _terrainSettings.Feather = math.max(0f, EditorGUILayout.FloatField("Feather", _terrainSettings.Feather));
            _terrainSettings.HeightOffset = EditorGUILayout.FloatField("Height Offset", _terrainSettings.HeightOffset);
            var settingsChanged = EditorGUI.EndChangeCheck();
            if (_terrain == null || _terrain.terrainData == null) EditorGUILayout.HelpBox("Select a terrain, or keep exactly one terrain in the scene.", MessageType.Info);
            else RequireSplines(false);
            if (settingsChanged || _profileTexture == null) UpdateProfile();
            var previewing = _leveler != null && _leveler.Previewing;
            var ready = _terrain != null && _terrain.terrainData != null && _selected.Count > 0;
            EditorGUILayout.BeginHorizontal();
            GUI.enabled = ready;
            if (GUILayout.Button(previewing ? "Level Again" : "Level")) Level();
            GUI.enabled = previewing;
            if (GUILayout.Button("Apply")) ApplyLevel();
            if (GUILayout.Button("Revert")) RevertLevel();
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
            if (previewing) EditorGUILayout.HelpBox("Preview. Apply keeps the new heights; Revert restores the original ones.", MessageType.None);
            if (settingsChanged && previewing && ready) Level();
            DrawTexture("Heightmap", _heightTexture, PreviewSize, PreviewSize);
            DrawTexture("Path Mask", _maskTexture, PreviewSize, PreviewSize);
            DrawTexture("Feather Profile", _profileTexture, ProfileWidth, ProfileHeight);
        }

        static Terrain FindTerrain()
        {
            var active = Selection.activeGameObject;
            if (active != null)
            {
                var selected = active.GetComponent<Terrain>();
                if (selected != null) return selected;
            }
            var terrains = Terrain.activeTerrains;
            return terrains.Length == 1 ? terrains[0] : null;
        }

        void Level()
        {
            if (_leveler == null) _leveler = new TerrainLeveler();
            if (_levelPaths == null) _levelPaths = new LevelPaths();
            var data = _terrain.terrainData;
            var grid = TerrainGrid.Of(data, _terrain.GetPosition());
            var spacing = 0.5f * math.cmin(grid.Cell);
            _levelPaths.Clear();
            for (var i = 0; i < _selected.Count; i++)
            {
                if (_selected[i] != null) _levelPaths.AddSpline(_selected[i].Native, spacing);
            }
            _leveler.Level(data, _terrain.GetPosition(), _levelPaths, _terrainSettings);
            _terrain.Flush();
            UpdateTextures();
            _status = null;
        }

        void ApplyLevel()
        {
            _leveler.Apply();
            if (_terrain != null) _terrain.Flush();
            _status = "Terrain levelled.";
        }

        void RevertLevel()
        {
            _leveler.Revert();
            if (_terrain != null) _terrain.Flush();
            _status = "Terrain heights restored.";
        }

        void DisableTerrain()
        {
            if (_leveler != null) _leveler.Dispose();
            _leveler = null;
            if (_levelPaths != null) _levelPaths.Dispose();
            _levelPaths = null;
            DestroyImmediate(_heightTexture);
            DestroyImmediate(_maskTexture);
            DestroyImmediate(_profileTexture);
        }

        void UpdateTextures()
        {
            if (_leveler == null || !_leveler.HasResult) return;
            var grid = _leveler.Grid;
            var step = PreviewPixels.Step(grid.Width, grid.Depth, PreviewSize);
            var width = PreviewPixels.Downsampled(grid.Width, step);
            var depth = PreviewPixels.Downsampled(grid.Depth, step);
            Pixels(width * depth);
            PreviewPixels.Grayscale(_leveler.Heights, grid.Width, grid.Depth, PreviewSize, _pixels);
            _heightTexture = Upload(_heightTexture, width, depth);
            PreviewPixels.Grayscale(_leveler.Mask, grid.Width, grid.Depth, PreviewSize, _pixels);
            _maskTexture = Upload(_maskTexture, width, depth);
        }

        void UpdateProfile()
        {
            var weights = new float[ProfileWidth];
            TerrainLevel.FeatherProfile(_terrainSettings, 1f, weights);
            Pixels(ProfileWidth * ProfileHeight);
            PreviewPixels.Profile(weights, ProfileHeight, _pixels);
            _profileTexture = Upload(_profileTexture, ProfileWidth, ProfileHeight);
        }

        void Pixels(int count)
        {
            if (_pixels == null || _pixels.Length != count) _pixels = new Color32[count];
        }

        Texture2D Upload(Texture2D texture, int width, int height)
        {
            if (texture == null || texture.width != width || texture.height != height)
            {
                DestroyImmediate(texture);
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            }
            texture.SetPixels32(_pixels);
            texture.Apply(false, false);
            return texture;
        }

        static void DrawTexture(string label, Texture2D texture, int width, int height)
        {
            if (texture == null) return;
            EditorGUILayout.LabelField(label);
            var rect = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(false));
            EditorGUI.DrawPreviewTexture(rect, texture);
        }
    }
}
