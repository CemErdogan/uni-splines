using System.Collections.Generic;
using System.IO;
using System.Xml;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public static class SvgDocument
    {
        public static string Parse(string svg, List<SvgSubpath> output)
        {
            output.Clear();
            if (string.IsNullOrEmpty(svg)) return null;
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true
            };
            var transforms = new List<SvgMatrix>();
            var shape = new List<SvgSubpath>();
            var builder = new SvgPathBuilder(shape);
            try
            {
                using (var reader = XmlReader.Create(new StringReader(svg), settings))
                {
                    reader.MoveToContent();
                    while (!reader.EOF)
                    {
                        if (reader.NodeType != XmlNodeType.Element)
                        {
                            reader.Read();
                            continue;
                        }
                        var name = reader.LocalName;
                        if (Hidden(name))
                        {
                            reader.Skip();
                            continue;
                        }
                        var depth = reader.Depth;
                        var parent = depth > 0 && depth - 1 < transforms.Count ? transforms[depth - 1] : SvgMatrix.Identity;
                        var matrix = parent * SvgMatrix.Parse(reader.GetAttribute("transform"));
                        while (transforms.Count <= depth) transforms.Add(SvgMatrix.Identity);
                        transforms[depth] = matrix;
                        shape.Clear();
                        builder.Name = reader.GetAttribute("id") ?? name;
                        AddShape(reader, name, builder);
                        builder.Finish();
                        for (var i = 0; i < shape.Count; i++)
                        {
                            shape[i].Transform(matrix);
                            output.Add(shape[i]);
                        }
                        reader.Read();
                    }
                }
            }
            catch (XmlException exception)
            {
                return exception.Message;
            }
            return null;
        }

        static bool Hidden(string name)
        {
            return name == "defs" || name == "clipPath" || name == "mask" || name == "symbol" || name == "pattern" || name == "marker" || name == "metadata" || name == "style";
        }

        static void AddShape(XmlReader reader, string name, SvgPathBuilder builder)
        {
            switch (name)
            {
                case "path":
                    SvgPathData.Parse(reader.GetAttribute("d"), builder);
                    break;
                case "line":
                    builder.MoveTo(new double2(Number(reader, "x1"), Number(reader, "y1")));
                    builder.LineTo(new double2(Number(reader, "x2"), Number(reader, "y2")));
                    break;
                case "polyline":
                case "polygon":
                    AddPoints(reader.GetAttribute("points"), name == "polygon", builder);
                    break;
                case "rect":
                    AddRect(reader, builder);
                    break;
                case "circle":
                    var r = Number(reader, "r");
                    AddEllipse(new double2(Number(reader, "cx"), Number(reader, "cy")), r, r, builder);
                    break;
                case "ellipse":
                    AddEllipse(new double2(Number(reader, "cx"), Number(reader, "cy")), Number(reader, "rx"), Number(reader, "ry"), builder);
                    break;
            }
        }

        static double Number(XmlReader reader, string attribute)
        {
            return SvgReader.Number(reader.GetAttribute(attribute), 0.0);
        }

        static void AddPoints(string text, bool closed, SvgPathBuilder builder)
        {
            var reader = new SvgReader(text);
            var first = true;
            while (reader.TryNumber(out var x) && reader.TryNumber(out var y))
            {
                if (first) builder.MoveTo(new double2(x, y));
                else builder.LineTo(new double2(x, y));
                first = false;
            }
            if (closed) builder.Close();
        }

        static void AddRect(XmlReader reader, SvgPathBuilder builder)
        {
            var x = Number(reader, "x");
            var y = Number(reader, "y");
            var width = Number(reader, "width");
            var height = Number(reader, "height");
            if (width <= 0.0 || height <= 0.0) return;
            var rxText = reader.GetAttribute("rx");
            var ryText = reader.GetAttribute("ry");
            var rx = SvgReader.Number(rxText, -1.0);
            var ry = SvgReader.Number(ryText, -1.0);
            if (rx < 0.0) rx = ry;
            if (ry < 0.0) ry = rx;
            rx = math.clamp(rx, 0.0, width * 0.5);
            ry = math.clamp(ry, 0.0, height * 0.5);
            if (rx <= 0.0 || ry <= 0.0)
            {
                builder.MoveTo(new double2(x, y));
                builder.LineTo(new double2(x + width, y));
                builder.LineTo(new double2(x + width, y + height));
                builder.LineTo(new double2(x, y + height));
                builder.Close();
                return;
            }
            builder.MoveTo(new double2(x + rx, y));
            if (width > 2.0 * rx) builder.LineTo(new double2(x + width - rx, y));
            builder.ArcTo(rx, ry, 0.0, false, true, new double2(x + width, y + ry));
            if (height > 2.0 * ry) builder.LineTo(new double2(x + width, y + height - ry));
            builder.ArcTo(rx, ry, 0.0, false, true, new double2(x + width - rx, y + height));
            if (width > 2.0 * rx) builder.LineTo(new double2(x + rx, y + height));
            builder.ArcTo(rx, ry, 0.0, false, true, new double2(x, y + height - ry));
            if (height > 2.0 * ry) builder.LineTo(new double2(x, y + ry));
            builder.ArcTo(rx, ry, 0.0, false, true, new double2(x + rx, y));
            builder.Close();
        }

        static void AddEllipse(double2 center, double rx, double ry, SvgPathBuilder builder)
        {
            rx = math.abs(rx);
            ry = math.abs(ry);
            if (rx <= 0.0 || ry <= 0.0) return;
            builder.MoveTo(center + new double2(rx, 0.0));
            builder.ArcTo(rx, ry, 0.0, false, true, center + new double2(0.0, ry));
            builder.ArcTo(rx, ry, 0.0, false, true, center + new double2(-rx, 0.0));
            builder.ArcTo(rx, ry, 0.0, false, true, center + new double2(0.0, -ry));
            builder.ArcTo(rx, ry, 0.0, false, true, center + new double2(rx, 0.0));
            builder.Close();
        }
    }
}
