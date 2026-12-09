using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineToolsWindow
    {
        [SerializeField] float _importScale = 1f;
        [SerializeField] SplineOps.Axis _importFacing = SplineOps.Axis.Z;
        [SerializeField] bool _importAlwaysDraw = true;

        readonly List<ImportedSpline> _imported = new List<ImportedSpline>();

        void DrawImport()
        {
            _importScale = EditorGUILayout.FloatField("Scale Factor", _importScale);
            _importFacing = (SplineOps.Axis)EditorGUILayout.EnumPopup("Facing Axis", _importFacing);
            _importAlwaysDraw = EditorGUILayout.Toggle("Always Draw", _importAlwaysDraw);
            EditorGUILayout.HelpBox("SVG drawings are placed on the plane that faces the chosen axis (Z: the XY plane). Both SVG and CSV are multiplied by the scale factor.", MessageType.None);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Import SVG...")) Import(true);
            if (GUILayout.Button("Import CSV...")) Import(false);
            EditorGUILayout.EndHorizontal();
        }

        void Import(bool svg)
        {
            var path = EditorUtility.OpenFilePanel(svg ? "Import SVG" : "Import CSV", string.Empty, svg ? "svg" : "csv");
            if (string.IsNullOrEmpty(path)) GUIUtility.ExitGUI();
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception exception)
            {
                _status = "Could not read " + path + ": " + exception.Message;
                GUIUtility.ExitGUI();
                return;
            }
            string error = null;
            if (svg) error = SvgImport.Read(text, _importScale, _importFacing, _imported);
            else
            {
                CsvImport.Read(text, _imported);
                for (var i = 0; i < _imported.Count; i++) _imported[i].Scale(_importScale);
            }
            var root = SplineImporter.Create(Path.GetFileNameWithoutExtension(path), _imported, _importAlwaysDraw);
            _status = root == null ? "No splines found in " + Path.GetFileName(path) + "." : "Imported " + _imported.Count + " splines.";
            if (error != null) _status = "The file is not valid SVG and was read only up to the error: " + error + "\n" + _status;
            if (root != null) Selection.activeGameObject = root;
            GUIUtility.ExitGUI();
        }
    }
}
