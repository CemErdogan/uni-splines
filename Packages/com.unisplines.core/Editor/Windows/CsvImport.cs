using System.Collections.Generic;
using System.Globalization;

namespace UniSplines.Editor
{
    public static class CsvImport
    {
        public static void Read(string text, List<ImportedSpline> output)
        {
            output.Clear();
            if (string.IsNullOrEmpty(text)) return;
            var lines = text.Split('\n');
            var header = -1;
            for (var i = 0; i < lines.Length; i++)
            {
                if (!Blank(lines[i]))
                {
                    header = i;
                    break;
                }
            }
            if (header < 0) return;
            var separator = Separator(lines[header]);
            var names = Split(lines[header], separator);
            var columns = new int[names.Count];
            var hasTangents = false;
            var known = false;
            var numeric = true;
            var numbers = 0;
            var firstRow = header + 1;
            for (var c = 0; c < names.Count; c++)
            {
                columns[c] = CsvColumns.TryParse(Clean(names[c]), out var column) ? (int)column : -1;
                if (columns[c] >= 0) known = true;
                if (columns[c] >= 0 && CsvColumns.IsTangent(column)) hasTangents = true;
                var cell = Clean(names[c]);
                if (cell.Length == 0) continue;
                if (TryNumber(cell, separator, out _)) numbers++;
                else numeric = false;
            }
            if (!known && numeric && numbers > 0)
            {
                for (var c = 0; c < columns.Length; c++) columns[c] = c <= (int)CsvColumn.PositionZ ? c : -1;
                firstRow = header;
            }
            var type = hasTangents ? SplineType.Bezier : SplineType.CatmullRom;
            ImportedSpline current = null;
            string currentId = null;
            for (var i = firstRow; i < lines.Length; i++)
            {
                if (Blank(lines[i]))
                {
                    current = null;
                    continue;
                }
                var cells = Split(lines[i], separator);
                var point = new ControlPoint(default) { Mode = hasTangents ? TangentMode.Broken : TangentMode.Mirrored };
                string id = null;
                var count = cells.Count < columns.Length ? cells.Count : columns.Length;
                for (var c = 0; c < count; c++)
                {
                    if (columns[c] < 0) continue;
                    var column = (CsvColumn)columns[c];
                    var cell = Clean(cells[c]);
                    if (column == CsvColumn.Spline)
                    {
                        id = cell;
                        continue;
                    }
                    if (TryNumber(cell, separator, out var value)) CsvColumns.Set(ref point, column, value);
                }
                if (current != null && id != null && id != currentId) current = null;
                if (current == null)
                {
                    current = new ImportedSpline { Name = id ?? "Spline " + output.Count, Type = type };
                    output.Add(current);
                }
                currentId = id;
                current.Points.Add(point);
            }
        }

        static char Separator(string header)
        {
            if (header.IndexOf(';') >= 0) return ';';
            if (header.IndexOf(',') >= 0) return ',';
            return '\t';
        }

        static List<string> Split(string line, char separator)
        {
            var cells = new List<string>();
            var start = 0;
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                if (line[i] == '"') quoted = !quoted;
                else if (line[i] == separator && !quoted)
                {
                    cells.Add(line.Substring(start, i - start));
                    start = i + 1;
                }
            }
            cells.Add(line.Substring(start));
            return cells;
        }

        static bool TryNumber(string cell, char separator, out float value)
        {
            if (separator == ';' && cell.IndexOf('.') < 0) cell = cell.Replace(',', '.');
            return float.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        static bool Blank(string line)
        {
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (!char.IsWhiteSpace(c) && c != ',' && c != ';') return false;
            }
            return true;
        }

        static string Clean(string cell)
        {
            return cell.Trim().Trim('"').Trim();
        }
    }
}
