using System.Collections.Generic;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class EditorWindowSvgTests
    {
        readonly List<ImportedSpline> _splines = new List<ImportedSpline>();
        readonly List<SvgSubpath> _subpaths = new List<SvgSubpath>();

        static string Svg(string body)
        {
            return "<svg xmlns=\"http://www.w3.org/2000/svg\">" + body + "</svg>";
        }

        static string Path(string data)
        {
            return Svg("<path d=\"" + data + "\"/>");
        }

        void Import(string svg, float scale = 1f, SplineOps.Axis facing = SplineOps.Axis.Z)
        {
            SvgImport.Read(svg, scale, facing, _splines);
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-4f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        static void AssertPositions(ImportedSpline spline, params float[] xy)
        {
            Assert.That(spline.Points.Count, Is.EqualTo(xy.Length / 2));
            for (var i = 0; i < spline.Points.Count; i++) AssertClose(new float3(xy[2 * i], xy[2 * i + 1], 0f), spline.Points[i].Position);
        }

        static double2 Bezier(List<double2> controls, int segment, double u)
        {
            var p0 = controls[3 * segment];
            var p1 = controls[3 * segment + 1];
            var p2 = controls[3 * segment + 2];
            var p3 = controls[3 * segment + 3];
            var v = 1.0 - u;
            return v * v * v * p0 + 3.0 * v * v * u * p1 + 3.0 * v * u * u * p2 + u * u * u * p3;
        }

        [Test]
        public void StraightCommandsGiveStraightClosedBezier()
        {
            Import(Path("M 0 0 L 10 0 H 20 V 10 Z"));
            Assert.That(_splines.Count, Is.EqualTo(1));
            var spline = _splines[0];
            Assert.That(spline.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(spline.Closed, Is.True);
            AssertPositions(spline, 0f, 0f, 10f, 0f, 20f, 0f, 20f, -10f);
            for (var i = 0; i < spline.Points.Count; i++)
            {
                Assert.That(math.lengthsq(spline.Points[i].TangentIn), Is.EqualTo(0f));
                Assert.That(math.lengthsq(spline.Points[i].TangentOut), Is.EqualTo(0f));
            }
        }

        [Test]
        public void RelativeCommandsMatchAbsolute()
        {
            Import(Path("m 0 0 l 10 0 h 10 v 10 z"));
            AssertPositions(_splines[0], 0f, 0f, 10f, 0f, 20f, 0f, 20f, -10f);
            Assert.That(_splines[0].Closed, Is.True);
            Import(Path("M 5 5 c 0 10 10 10 10 0 s 10 -10 10 0 q 5 10 10 0 t 10 0"));
            var relative = _splines[0];
            Import(Path("M 5 5 C 5 15 15 15 15 5 S 25 -5 25 5 Q 30 15 35 5 T 45 5"));
            var absolute = _splines[0];
            Assert.That(relative.Points.Count, Is.EqualTo(absolute.Points.Count));
            for (var i = 0; i < absolute.Points.Count; i++)
            {
                AssertClose(absolute.Points[i].Position, relative.Points[i].Position);
                AssertClose(absolute.Points[i].TangentIn, relative.Points[i].TangentIn);
                AssertClose(absolute.Points[i].TangentOut, relative.Points[i].TangentOut);
            }
        }

        [Test]
        public void CurveCommandsSetTangents()
        {
            Import(Path("M0 0 C 0 10 10 10 10 0 S 20 -10 20 0"));
            var spline = _splines[0];
            AssertPositions(spline, 0f, 0f, 10f, 0f, 20f, 0f);
            AssertClose(new float3(0f, -10f, 0f), spline.Points[0].TangentOut);
            AssertClose(new float3(0f, -10f, 0f), spline.Points[1].TangentIn);
            AssertClose(new float3(0f, 10f, 0f), spline.Points[1].TangentOut);
            AssertClose(new float3(0f, 10f, 0f), spline.Points[2].TangentIn);
            Import(Path("M0 0 Q 5 10 10 0 T 20 0"));
            spline = _splines[0];
            AssertClose(new float3(10f / 3f, -20f / 3f, 0f), spline.Points[0].TangentOut);
            AssertClose(new float3(-10f / 3f, -20f / 3f, 0f), spline.Points[1].TangentIn);
            AssertClose(new float3(10f / 3f, 20f / 3f, 0f), spline.Points[1].TangentOut);
            AssertClose(new float3(-10f / 3f, 20f / 3f, 0f), spline.Points[2].TangentIn);
            Import(Path("M0 0 L 10 0 S 20 10 20 0"));
            AssertClose(float3.zero, _splines[0].Points[1].TangentOut);
        }

        [Test]
        public void ArcsStayOnTheirEllipse()
        {
            var degrees = 30.0;
            var phi = math.radians(degrees);
            var start = Rotate(new double2(20.0, 0.0), phi);
            var end = Rotate(new double2(0.0, 10.0), phi);
            var cases = new[] { "0 1", "1 0", "0 0", "1 1" };
            for (var c = 0; c < cases.Length; c++)
            {
                var center = c < 2 ? double2.zero : start + end;
                SvgDocument.Parse(Path($"M {start.x:R} {start.y:R} A 20 10 {degrees:R} {cases[c]} {end.x:R} {end.y:R}"), _subpaths);
                Assert.That(_subpaths.Count, Is.EqualTo(1));
                var controls = _subpaths[0].Controls;
                Assert.That(_subpaths[0].SegmentCount, Is.EqualTo(c == 0 || c == 2 ? 1 : 3));
                for (var s = 0; s < _subpaths[0].SegmentCount; s++)
                {
                    for (var k = 0; k <= 8; k++)
                    {
                        var q = Rotate(Bezier(controls, s, k / 8.0) - center, -phi);
                        var level = q.x * q.x / 400.0 + q.y * q.y / 100.0;
                        Assert.That(level, Is.EqualTo(1.0).Within(2e-3), $"case {c} segment {s} u {k / 8.0}");
                    }
                }
                Assert.That(math.distance(controls[controls.Count - 1], end), Is.LessThan(1e-9));
            }
        }

        static double2 Rotate(double2 p, double angle)
        {
            math.sincos(angle, out var sin, out var cos);
            return new double2(cos * p.x - sin * p.y, sin * p.x + cos * p.y);
        }

        [Test]
        public void SmallArcRadiiScaleUpAndFlagsMayBeGlued()
        {
            SvgDocument.Parse(Path("M0 0 A 1 1 0 0 1 10 0"), _subpaths);
            var controls = _subpaths[0].Controls;
            for (var s = 0; s < _subpaths[0].SegmentCount; s++)
            {
                for (var k = 0; k <= 8; k++) Assert.That(math.distance(Bezier(controls, s, k / 8.0), new double2(5.0, 0.0)), Is.EqualTo(5.0).Within(5e-3));
            }
            SvgDocument.Parse(Path("M0 0 a5 5 0 1010 0"), _subpaths);
            Assert.That(_subpaths.Count, Is.EqualTo(1));
            Assert.That(math.distance(_subpaths[0].Controls[_subpaths[0].Controls.Count - 1], new double2(10.0, 0.0)), Is.LessThan(1e-9));
            SvgDocument.Parse(Path("M0 0 A 0 5 0 0 1 10 0"), _subpaths);
            Assert.That(_subpaths[0].SegmentCount, Is.EqualTo(1));
            Assert.That(math.distance(_subpaths[0].Controls[1], double2.zero), Is.LessThan(1e-12));
        }

        [Test]
        public void BasicShapes()
        {
            Import(Svg("<line x1=\"1\" y1=\"2\" x2=\"3\" y2=\"4\"/>"));
            AssertPositions(_splines[0], 1f, -2f, 3f, -4f);
            Assert.That(_splines[0].Closed, Is.False);
            Import(Svg("<polyline points=\"0,0 10,0 10,10\"/><polygon points=\"0 0 5 0 5 5\"/>"));
            Assert.That(_splines.Count, Is.EqualTo(2));
            AssertPositions(_splines[0], 0f, 0f, 10f, 0f, 10f, -10f);
            Assert.That(_splines[0].Closed, Is.False);
            AssertPositions(_splines[1], 0f, 0f, 5f, 0f, 5f, -5f);
            Assert.That(_splines[1].Closed, Is.True);
            Import(Svg("<rect x=\"1\" y=\"2\" width=\"4\" height=\"3\"/>"));
            AssertPositions(_splines[0], 1f, -2f, 5f, -2f, 5f, -5f, 1f, -5f);
            Assert.That(_splines[0].Closed, Is.True);
            Import(Svg("<rect x=\"0\" y=\"0\" width=\"10\" height=\"6\" rx=\"2\"/>"));
            Assert.That(_splines[0].Points.Count, Is.EqualTo(8));
            Assert.That(_splines[0].Closed, Is.True);
            AssertClose(new float3(2f, 0f, 0f), _splines[0].Points[0].Position);
            AssertClose(new float3(10f, -2f, 0f), _splines[0].Points[2].Position);
            Import(Svg("<rect width=\"10\" height=\"10\" rx=\"5\" ry=\"5\"/>"));
            Assert.That(_splines[0].Points.Count, Is.EqualTo(4));
            SvgDocument.Parse(Svg("<circle cx=\"3\" cy=\"4\" r=\"5\"/><ellipse cx=\"0\" cy=\"0\" rx=\"6\" ry=\"2\"/>"), _subpaths);
            Assert.That(_subpaths.Count, Is.EqualTo(2));
            for (var s = 0; s < 4; s++)
            {
                for (var k = 0; k <= 4; k++)
                {
                    Assert.That(math.distance(Bezier(_subpaths[0].Controls, s, k / 4.0), new double2(3.0, 4.0)), Is.EqualTo(5.0).Within(5e-3));
                    var e = Bezier(_subpaths[1].Controls, s, k / 4.0);
                    Assert.That(e.x * e.x / 36.0 + e.y * e.y / 4.0, Is.EqualTo(1.0).Within(2e-3));
                }
            }
            Import(Svg("<circle cx=\"3\" cy=\"4\" r=\"5\"/>"));
            Assert.That(_splines[0].Points.Count, Is.EqualTo(4));
            Assert.That(_splines[0].Closed, Is.True);
        }

        [Test]
        public void TransformsNestAndApplyRightToLeft()
        {
            Import(Svg("<g transform=\"translate(10 20)\"><g transform=\"scale(2)\"><path transform=\"translate(1,0)\" d=\"M1 1 L2 1\"/></g></g>"));
            AssertPositions(_splines[0], 14f, -22f, 16f, -22f);
            Import(Svg("<path transform=\"translate(10,0) rotate(90)\" d=\"M1 0 L2 0\"/>"));
            AssertPositions(_splines[0], 10f, -1f, 10f, -2f);
            Import(Svg("<path transform=\"rotate(90 5 5)\" d=\"M5 0 L6 0\"/>"));
            AssertPositions(_splines[0], 10f, -5f, 10f, -6f);
            Import(Svg("<path transform=\"matrix(1 0 0 1 3 4) scale(2 3)\" d=\"M1 1 L2 1\"/>"));
            AssertPositions(_splines[0], 5f, -7f, 7f, -7f);
            Import(Svg("<g transform=\"translate(100 0)\"></g><path d=\"M1 1 L2 1\"/>"));
            AssertPositions(_splines[0], 1f, -1f, 2f, -1f);
        }

        [Test]
        public void MultipleSubpathsBecomeSeparateSplines()
        {
            Import(Path("M0 0 L1 0 M5 5 L6 5 L7 5 Z m 1 1 l 1 0"));
            Assert.That(_splines.Count, Is.EqualTo(3));
            AssertPositions(_splines[0], 0f, 0f, 1f, 0f);
            AssertPositions(_splines[1], 5f, -5f, 6f, -5f, 7f, -5f);
            Assert.That(_splines[1].Closed, Is.True);
            AssertPositions(_splines[2], 6f, -6f, 7f, -6f);
            Import(Path("M0 0 L1 0 2 0 3 1"));
            AssertPositions(_splines[0], 0f, 0f, 1f, 0f, 2f, 0f, 3f, -1f);
        }

        [Test]
        public void LeadingRelativeMoveOfEachPathIsAbsolute()
        {
            Import(Svg("<path d=\"M0 0 L10 0\"/><path d=\"m 5 5 l 1 0\"/>"), 2f);
            Assert.That(_splines.Count, Is.EqualTo(2));
            AssertPositions(_splines[1], 10f, -10f, 12f, -10f);
            Import(Svg("<line x1=\"3\" y1=\"3\" x2=\"4\" y2=\"4\"/><path d=\"m 1 1 l 1 0 z m 2 0 l 0 1\"/>"));
            Assert.That(_splines.Count, Is.EqualTo(3));
            AssertPositions(_splines[1], 1f, -1f, 2f, -1f);
            AssertPositions(_splines[2], 3f, -1f, 3f, -2f);
        }

        [Test]
        public void ScaleAndFacingAxisMapThePlane()
        {
            Import(Path("M1 2 L3 4"), 2f, SplineOps.Axis.Y);
            AssertClose(new float3(2f, 0f, -4f), _splines[0].Points[0].Position);
            AssertClose(new float3(6f, 0f, -8f), _splines[0].Points[1].Position);
            AssertClose(new float3(0f, 1f, 0f), _splines[0].Points[0].Normal);
            Import(Path("M1 2 L3 4"), 1f, SplineOps.Axis.X);
            AssertClose(new float3(0f, -2f, 1f), _splines[0].Points[0].Position);
        }

        [Test]
        public void MalformedInputIsIgnoredWithoutExceptions()
        {
            Assert.DoesNotThrow(() => Import(string.Empty));
            Assert.That(_splines.Count, Is.EqualTo(0));
            Assert.DoesNotThrow(() => Import("not xml at all"));
            Assert.DoesNotThrow(() => Import(Svg("<path d=\"M 0 0 L 10 10 x y 7 L 20 0 Q\"/>")));
            Assert.That(_splines.Count, Is.EqualTo(1));
            AssertPositions(_splines[0], 0f, 0f, 10f, -10f, 20f, 0f);
            Assert.DoesNotThrow(() => Import("<svg><path d=\"M0 0 L1 1\"/><g>"));
            Assert.That(_splines.Count, Is.EqualTo(1));
            Assert.DoesNotThrow(() => Import(Path("M 1.5.5 L 2")));
            Assert.That(_splines.Count, Is.EqualTo(0));
            Assert.DoesNotThrow(() => Import(Path("Z Z M L C A 1 1 0 2 2 3 3 e1 , , 1e400 NaN")));
            Assert.DoesNotThrow(() => Import(Svg("<rect width=\"-1\" height=\"2\"/><circle r=\"0\"/><polyline points=\"1\"/><path/>")));
            Assert.That(_splines.Count, Is.EqualTo(0));
            Assert.DoesNotThrow(() => Import(Svg("<path transform=\"rotate(\" d=\"M0 0 L1 0\"/><path transform=\"foo(1) scale\" d=\"M0 0 L1 0\"/>")));
            Assert.That(_splines.Count, Is.EqualTo(2));
        }

        [Test]
        public void MalformedXmlReportsTheParserMessage()
        {
            Assert.That(SvgImport.Read("<svg><path d=\"M0 0 L1 1\"/><g>", 1f, SplineOps.Axis.Z, _splines), Is.Not.Null.And.Not.Empty);
            Assert.That(_splines.Count, Is.EqualTo(1));
            Assert.That(SvgImport.Read("not xml at all", 1f, SplineOps.Axis.Z, _splines), Is.Not.Null.And.Not.Empty);
            Assert.That(SvgImport.Read(Path("M0 0 L1 1"), 1f, SplineOps.Axis.Z, _splines), Is.Null);
            Assert.That(SvgImport.Read(string.Empty, 1f, SplineOps.Axis.Z, _splines), Is.Null);
        }

        [Test]
        public void DoctypeAndHiddenElementsAreHandled()
        {
            var svg = "<?xml version=\"1.0\"?><!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\">"
                + Svg("<defs><path d=\"M0 0 L9 9\"/></defs><path id=\"road\" d=\"M0 0 L1 0\"/>");
            Import(svg);
            Assert.That(_splines.Count, Is.EqualTo(1));
            Assert.That(_splines[0].Name, Is.EqualTo("road"));
        }
    }
}
