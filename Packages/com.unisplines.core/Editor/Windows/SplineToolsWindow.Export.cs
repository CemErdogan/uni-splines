using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineToolsWindow
    {
        [SerializeField] SplineOps.Axis _svgAxis = SplineOps.Axis.Z;
        [SerializeField] ExportFlatten _csvFlatten = ExportFlatten.None;
        [SerializeField] List<CsvColumn> _csvColumns = new List<CsvColumn>
        {
            CsvColumn.PositionX, CsvColumn.PositionY, CsvColumn.PositionZ,
            CsvColumn.TangentInX, CsvColumn.TangentInY, CsvColumn.TangentInZ,
            CsvColumn.TangentOutX, CsvColumn.TangentOutY, CsvColumn.TangentOutZ,
            CsvColumn.NormalX, CsvColumn.NormalY, CsvColumn.NormalZ,
            CsvColumn.Size, CsvColumn.ColorR, CsvColumn.ColorG, CsvColumn.ColorB, CsvColumn.ColorA
        };
        [SerializeField] CsvColumn _csvAdd = CsvColumn.Spline;

        void DrawExport()
        {
            if (!RequireSplines(false)) return;
            EditorGUILayout.LabelField("SVG", EditorStyles.boldLabel);
            _svgAxis = (SplineOps.Axis)EditorGUILayout.EnumPopup("Projection Axis", _svgAxis);
            if (GUILayout.Button("Export SVG...")) ExportSvg();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("CSV", EditorStyles.boldLabel);
            _csvFlatten = (ExportFlatten)EditorGUILayout.EnumPopup("Flatten Axis", _csvFlatten);
            DrawColumns();
            if (GUILayout.Button("Export CSV...")) ExportCsv();
        }

        void DrawColumns()
        {
            var remove = -1;
            var up = -1;
            for (var i = 0; i < _csvColumns.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(CsvColumns.Header(_csvColumns[i]));
                GUI.enabled = i > 0;
                if (GUILayout.Button("Up", GUILayout.Width(40f))) up = i;
                GUI.enabled = true;
                if (GUILayout.Button("Remove", GUILayout.Width(64f))) remove = i;
                EditorGUILayout.EndHorizontal();
            }
            if (up > 0)
            {
                var column = _csvColumns[up];
                _csvColumns[up] = _csvColumns[up - 1];
                _csvColumns[up - 1] = column;
            }
            if (remove >= 0) _csvColumns.RemoveAt(remove);
            EditorGUILayout.BeginHorizontal();
            _csvAdd = (CsvColumn)EditorGUILayout.EnumPopup("Column", _csvAdd);
            GUI.enabled = !_csvColumns.Contains(_csvAdd);
            if (GUILayout.Button("Add", GUILayout.Width(64f))) _csvColumns.Add(_csvAdd);
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
        }

        void ExportSvg()
        {
            var path = EditorUtility.SaveFilePanel("Export SVG", string.Empty, _selected[0].name, "svg");
            if (string.IsNullOrEmpty(path)) GUIUtility.ExitGUI();
            var export = new SvgExport();
            for (var i = 0; i < _selected.Count; i++) export.Add(_selected[i], _svgAxis);
            Write(path, export.Finish(), export.PathCount);
        }

        void ExportCsv()
        {
            var path = EditorUtility.SaveFilePanel("Export CSV", string.Empty, _selected[0].name, "csv");
            if (string.IsNullOrEmpty(path)) GUIUtility.ExitGUI();
            var export = new CsvExport(_csvColumns);
            for (var i = 0; i < _selected.Count; i++)
            {
                var container = _selected[i];
                if (container == null) continue;
                var points = new ControlPoint[container.PointCount];
                container.GetPoints(points, SplineSpace.World);
                export.Add(points, _csvFlatten);
            }
            Write(path, export.Finish(), _selected.Count);
        }

        void Write(string path, string text, int count)
        {
            try
            {
                File.WriteAllText(path, text);
                _status = "Exported " + count + " splines to " + Path.GetFileName(path) + ".";
            }
            catch (Exception exception)
            {
                _status = "Could not write " + path + ": " + exception.Message;
            }
            GUIUtility.ExitGUI();
        }
    }
}
