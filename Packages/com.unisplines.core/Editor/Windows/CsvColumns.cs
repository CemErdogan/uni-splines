using System.Text;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class CsvColumns
    {
        public const int Count = (int)CsvColumn.Spline + 1;

        static readonly string[] HeaderNames =
        {
            "x", "y", "z",
            "tangent_in_x", "tangent_in_y", "tangent_in_z",
            "tangent_out_x", "tangent_out_y", "tangent_out_z",
            "normal_x", "normal_y", "normal_z",
            "size",
            "r", "g", "b", "a",
            "spline"
        };

        static readonly string[][] Aliases =
        {
            new[] { "positionx", "posx" }, new[] { "positiony", "posy" }, new[] { "positionz", "posz" },
            new[] { "tanginx" }, new[] { "tanginy" }, new[] { "tanginz" },
            new[] { "tangoutx" }, new[] { "tangouty" }, new[] { "tangoutz" },
            new string[0], new string[0], new string[0],
            new string[0],
            new[] { "colorr", "colourr" }, new[] { "colorg", "colourg" }, new[] { "colorb", "colourb" }, new[] { "colora", "coloura" },
            new[] { "splineindex" }
        };

        public static string Header(CsvColumn column)
        {
            return HeaderNames[(int)column];
        }

        public static bool TryParse(string header, out CsvColumn column)
        {
            var key = Normalize(header);
            for (var i = 0; i < Count; i++)
            {
                column = (CsvColumn)i;
                if (key == Normalize(HeaderNames[i])) return true;
                var aliases = Aliases[i];
                for (var k = 0; k < aliases.Length; k++)
                {
                    if (key == aliases[k]) return true;
                }
            }
            column = CsvColumn.PositionX;
            return false;
        }

        public static bool IsTangent(CsvColumn column)
        {
            return column >= CsvColumn.TangentInX && column <= CsvColumn.TangentOutZ;
        }

        public static float Get(in ControlPoint point, CsvColumn column)
        {
            switch (column)
            {
                case CsvColumn.PositionX: return point.Position.x;
                case CsvColumn.PositionY: return point.Position.y;
                case CsvColumn.PositionZ: return point.Position.z;
                case CsvColumn.TangentInX: return point.TangentIn.x;
                case CsvColumn.TangentInY: return point.TangentIn.y;
                case CsvColumn.TangentInZ: return point.TangentIn.z;
                case CsvColumn.TangentOutX: return point.TangentOut.x;
                case CsvColumn.TangentOutY: return point.TangentOut.y;
                case CsvColumn.TangentOutZ: return point.TangentOut.z;
                case CsvColumn.NormalX: return point.Normal.x;
                case CsvColumn.NormalY: return point.Normal.y;
                case CsvColumn.NormalZ: return point.Normal.z;
                case CsvColumn.Size: return point.Size;
                case CsvColumn.ColorR: return point.Color.r;
                case CsvColumn.ColorG: return point.Color.g;
                case CsvColumn.ColorB: return point.Color.b;
                case CsvColumn.ColorA: return point.Color.a;
                default: return 0f;
            }
        }

        public static void Set(ref ControlPoint point, CsvColumn column, float value)
        {
            switch (column)
            {
                case CsvColumn.PositionX: point.Position.x = value; break;
                case CsvColumn.PositionY: point.Position.y = value; break;
                case CsvColumn.PositionZ: point.Position.z = value; break;
                case CsvColumn.TangentInX: point.TangentIn.x = value; break;
                case CsvColumn.TangentInY: point.TangentIn.y = value; break;
                case CsvColumn.TangentInZ: point.TangentIn.z = value; break;
                case CsvColumn.TangentOutX: point.TangentOut.x = value; break;
                case CsvColumn.TangentOutY: point.TangentOut.y = value; break;
                case CsvColumn.TangentOutZ: point.TangentOut.z = value; break;
                case CsvColumn.NormalX: point.Normal.x = value; break;
                case CsvColumn.NormalY: point.Normal.y = value; break;
                case CsvColumn.NormalZ: point.Normal.z = value; break;
                case CsvColumn.Size: point.Size = value; break;
                case CsvColumn.ColorR: point.Color = new Color(value, point.Color.g, point.Color.b, point.Color.a); break;
                case CsvColumn.ColorG: point.Color = new Color(point.Color.r, value, point.Color.b, point.Color.a); break;
                case CsvColumn.ColorB: point.Color = new Color(point.Color.r, point.Color.g, value, point.Color.a); break;
                case CsvColumn.ColorA: point.Color = new Color(point.Color.r, point.Color.g, point.Color.b, value); break;
            }
        }

        static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var builder = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (char.IsLetterOrDigit(c)) builder.Append(char.ToLowerInvariant(c));
            }
            return builder.ToString();
        }
    }
}
