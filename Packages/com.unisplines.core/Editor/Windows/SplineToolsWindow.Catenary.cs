using System;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineToolsWindow
    {
        static readonly Color CatenaryColor = new Color(1f, 0.75f, 0.2f, 1f);

        [SerializeField] CatenarySettings _catenarySettings = new CatenarySettings();

        ShapePreview _catenaryPreview;
        SplineContainer _catenaryTarget;
        uint _catenaryVersion;

        void DrawCatenary()
        {
            if (!RequireSplines(true)) return;
            var container = _selected[0];
            EditorGUI.BeginChangeCheck();
            _catenarySettings.Mode = (CatenaryMode)EditorGUILayout.EnumPopup("Mode", _catenarySettings.Mode);
            _catenarySettings.Amount = math.max(0f, EditorGUILayout.FloatField(_catenarySettings.Mode == CatenaryMode.Sag ? "Sag" : "Slack", _catenarySettings.Amount));
            _catenarySettings.PointsPerSpan = EditorGUILayout.IntSlider("Points Per Span", _catenarySettings.PointsPerSpan, 1, 64);
            _catenarySettings.Gravity = EditorGUILayout.Vector3Field("Gravity", _catenarySettings.Gravity);
            var changed = EditorGUI.EndChangeCheck();
            var selection = CatenarySelection(container);
            EditorGUILayout.LabelField("Spans", selection.Length >= 2 ? "between the " + selection.Length + " selected points" : "all");
            var active = _catenaryPreview != null && _catenaryPreview.Active && ReferenceEquals(_catenaryTarget, container);
            if (changed && active) PreviewCatenary(container);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(active ? "Refresh Preview" : "Preview")) PreviewCatenary(container);
            GUI.enabled = active;
            if (GUILayout.Button("Apply"))
            {
                _catenaryPreview.Apply(container, "Catenary");
                _status = "Catenary applied.";
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("Revert")) DisableCatenary();
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
        }

        static ReadOnlySpan<int> CatenarySelection(SplineContainer container)
        {
            return ReferenceEquals(SplineEditState.SelectionOwner, container) ? SplineEditState.Selection.AsSpan() : ReadOnlySpan<int>.Empty;
        }

        void PreviewCatenary(SplineContainer container)
        {
            if (_catenaryPreview == null) _catenaryPreview = new ShapePreview();
            _catenaryTarget = container;
            var points = PointEdit.Read(container, SplineSpace.World);
            CatenaryBuilder.Build(points, container.Closed, container.Type, CatenarySelection(container), _catenarySettings, _catenaryPreview.Buffer);
            _catenaryVersion = container.Version;
            _catenaryPreview.Show(container.Type, container.Closed, SplineSpace.World, float4x4.identity);
            SceneView.RepaintAll();
        }

        void SelectionChangedCatenary()
        {
            if (_catenaryPreview == null || !_catenaryPreview.Active) return;
            if (_selected.Count == 0 || !ReferenceEquals(_selected[0], _catenaryTarget)) DisableCatenary();
        }

        void SceneGUICatenary()
        {
            if (_catenaryPreview == null || !_catenaryPreview.Active) return;
            if (_catenaryTarget == null)
            {
                DisableCatenary();
                return;
            }
            if (Event.current.type == EventType.Layout && _catenaryTarget.Version != _catenaryVersion) PreviewCatenary(_catenaryTarget);
            if (Event.current.type != EventType.Repaint) return;
            SplineDrawing.DrawPreview(_catenaryPreview.Segments, CatenaryColor, SplinePreferences.LineThickness + 1f);
        }

        void DisableCatenary()
        {
            if (_catenaryPreview != null) _catenaryPreview.Dispose();
            _catenaryPreview = null;
            _catenaryTarget = null;
            SceneView.RepaintAll();
        }
    }
}
