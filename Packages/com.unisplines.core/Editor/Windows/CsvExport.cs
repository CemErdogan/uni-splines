using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UniSplines.Editor
{
    public enum ExportFlatten
    {
        None,
        X,
        Y,
        Z
    }

    public sealed class CsvExport
    {
        readonly StringBuilder _text = new StringBuilder();
        readonly List<CsvColumn> _columns = new List<CsvColumn>();
        int _splines;

        public CsvExport(IReadOnlyList<CsvColumn> columns)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                if (!_columns.Contains(columns[i])) _columns.Add(columns[i]);
            }
            for (var i = 0; i < _columns.Count; i++)
            {
                if (i > 0) _text.Append(',');
                _text.Append(CsvColumns.Header(_columns[i]));
            }
            _text.Append('\n');
        }

        public void Add(ReadOnlySpan<ControlPoint> points, ExportFlatten flatten)
        {
            if (_splines > 0) _text.Append('\n');
            for (var p = 0; p < points.Length; p++)
            {
                var point = Flatten(points[p], flatten);
                for (var i = 0; i < _columns.Count; i++)
                {
                    if (i > 0) _text.Append(',');
                    var column = _columns[i];
                    if (column == CsvColumn.Spline) _text.Append(_splines.ToString(CultureInfo.InvariantCulture));
                    else _text.Append(CsvColumns.Get(point, column).ToString("G9", CultureInfo.InvariantCulture));
                }
                _text.Append('\n');
            }
            _splines++;
        }

        public string Finish()
        {
            return _text.ToString();
        }

        public static ControlPoint Flatten(ControlPoint point, ExportFlatten flatten)
        {
            if (flatten == ExportFlatten.None) return point;
            var axis = (int)flatten - 1;
            point.Position[axis] = 0f;
            point.TangentIn[axis] = 0f;
            point.TangentOut[axis] = 0f;
            return point;
        }
    }
}
