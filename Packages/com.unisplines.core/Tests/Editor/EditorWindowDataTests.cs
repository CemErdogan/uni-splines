using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class EditorWindowDataTests
    {
        readonly List<ImportedSpline> _splines = new List<ImportedSpline>();

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-5f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        [Test]
        public void CsvHeaderlessFirstLineMayHaveEmptyCells()
        {
            CsvImport.Read("0,0,0,\n1,2,3,\n", _splines);
            Assert.That(_splines.Count, Is.EqualTo(1));
            Assert.That(_splines[0].Points.Count, Is.EqualTo(2));
            AssertClose(new float3(1f, 2f, 3f), _splines[0].Points[1].Position);
            CsvImport.Read("1,,3\n4,5,6\n", _splines);
            Assert.That(_splines[0].Points.Count, Is.EqualTo(2));
            AssertClose(new float3(1f, 0f, 3f), _splines[0].Points[0].Position);
        }

        [Test]
        public void CsvReadsReorderedMissingAndExtraColumns()
        {
            CsvImport.Read("Z, X ,y,Size,unknown\n3,1,2,0.5,hello\n6,4,5,2,x\n", _splines);
            Assert.That(_splines.Count, Is.EqualTo(1));
            var points = _splines[0].Points;
            Assert.That(points.Count, Is.EqualTo(2));
            AssertClose(new float3(1f, 2f, 3f), points[0].Position);
            Assert.That(points[0].Size, Is.EqualTo(0.5f));
            AssertClose(new float3(4f, 5f, 6f), points[1].Position);
            Assert.That(_splines[0].Type, Is.EqualTo(SplineType.CatmullRom));
            Assert.That(points[0].Normal, Is.EqualTo(new float3(0f, 1f, 0f)));
            Assert.That(points[0].Color, Is.EqualTo(Color.white));
            Assert.That(points[0].TangentOut, Is.EqualTo(float3.zero));
            CsvImport.Read("x;tangent out x;Colour R;a\r\n1;2;0.25;0.5\r\n", _splines);
            Assert.That(_splines[0].Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(_splines[0].Points[0].TangentOut.x, Is.EqualTo(2f));
            Assert.That(_splines[0].Points[0].Color, Is.EqualTo(new Color(0.25f, 1f, 1f, 0.5f)));
            CsvImport.Read("x,id,width,path\n1,7,9,a\n2,8,9,b\n", _splines);
            Assert.That(_splines.Count, Is.EqualTo(1));
            Assert.That(_splines[0].Points[1].Size, Is.EqualTo(1f));
            _splines[0].Scale(2f);
            Assert.That(_splines[0].Points[1].Position.x, Is.EqualTo(4f));
            CsvImport.Read("x,y\n1\n2,3,4\n", _splines);
            AssertClose(new float3(1f, 0f, 0f), _splines[0].Points[0].Position);
            AssertClose(new float3(2f, 3f, 0f), _splines[0].Points[1].Position);
        }

        [Test]
        public void CsvBlankRowsAndSplineColumnStartNewSplines()
        {
            CsvImport.Read("\n\nspline,x\na,1\na,2\nb,3\n\nb,4\n,,\nb,5\nb,6\n", _splines);
            Assert.That(_splines.Count, Is.EqualTo(4));
            Assert.That(_splines[0].Points.Count, Is.EqualTo(2));
            Assert.That(_splines[0].Name, Is.EqualTo("a"));
            Assert.That(_splines[1].Points.Count, Is.EqualTo(1));
            Assert.That(_splines[2].Points.Count, Is.EqualTo(1));
            Assert.That(_splines[3].Points.Count, Is.EqualTo(2));
            Assert.That(_splines[3].Points[1].Position.x, Is.EqualTo(6f));
            CsvImport.Read(string.Empty, _splines);
            Assert.That(_splines.Count, Is.EqualTo(0));
            CsvImport.Read("x,y\nfoo,bar\n", _splines);
            Assert.That(_splines[0].Points[0].Position, Is.EqualTo(float3.zero));
        }

        [Test]
        public void CsvIgnoresCurrentCulture()
        {
            var saved = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                CsvImport.Read("x,y,z\n1.5,-2.25,1e3\n", _splines);
                AssertClose(new float3(1.5f, -2.25f, 1000f), _splines[0].Points[0].Position);
                var export = new CsvExport(new[] { CsvColumn.PositionX });
                export.Add(new[] { new ControlPoint(new float3(1.5f, 0f, 0f)) }, ExportFlatten.None);
                Assert.That(export.Finish(), Is.EqualTo("x\n1.5\n"));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = saved;
            }
        }

        [Test]
        public void CsvExportImportRoundTripsPoints()
        {
            var first = TestSplines.RandomPoints(11, 7);
            var second = TestSplines.RandomPoints(12, 4);
            var columns = new List<CsvColumn>();
            for (var i = CsvColumns.Count - 1; i >= 0; i--) columns.Add((CsvColumn)i);
            var export = new CsvExport(columns);
            export.Add(first, ExportFlatten.None);
            export.Add(second, ExportFlatten.None);
            CsvImport.Read(export.Finish(), _splines);
            Assert.That(_splines.Count, Is.EqualTo(2));
            AssertSame(first, _splines[0].Points);
            AssertSame(second, _splines[1].Points);
            var noSplineColumn = new CsvExport(new[] { CsvColumn.PositionX, CsvColumn.PositionY, CsvColumn.PositionZ });
            noSplineColumn.Add(first, ExportFlatten.Y);
            noSplineColumn.Add(second, ExportFlatten.None);
            CsvImport.Read(noSplineColumn.Finish(), _splines);
            Assert.That(_splines.Count, Is.EqualTo(2));
            Assert.That(_splines[0].Points[3].Position.y, Is.EqualTo(0f));
            Assert.That(_splines[0].Points[3].Position.x, Is.EqualTo(first[3].Position.x));
            Assert.That(_splines[1].Points[2].Position, Is.EqualTo(second[2].Position));
        }

        [Test]
        public void CsvSemicolonFilesUseDecimalComma()
        {
            CsvImport.Read("x;y;z\n1,5;2;3\n-0,25;1e2;4.5\n", _splines);
            AssertClose(new float3(1.5f, 2f, 3f), _splines[0].Points[0].Position);
            AssertClose(new float3(-0.25f, 100f, 4.5f), _splines[0].Points[1].Position);
        }

        [Test]
        public void CsvWithoutHeaderReadsXyz()
        {
            CsvImport.Read("1,2,3\n4,5,6\n", _splines);
            Assert.That(_splines.Count, Is.EqualTo(1));
            Assert.That(_splines[0].Points.Count, Is.EqualTo(2));
            AssertClose(new float3(1f, 2f, 3f), _splines[0].Points[0].Position);
            AssertClose(new float3(4f, 5f, 6f), _splines[0].Points[1].Position);
            CsvImport.Read("1,5;2;3\n", _splines);
            AssertClose(new float3(1.5f, 2f, 3f), _splines[0].Points[0].Position);
        }

        [Test]
        public void CsvQuotedCellsKeepTheirSeparators()
        {
            CsvImport.Read("spline,x,y,z\n\"Road, north\",1,2,3\n\"Road, north\",4,5,6\n", _splines);
            Assert.That(_splines.Count, Is.EqualTo(1));
            Assert.That(_splines[0].Name, Is.EqualTo("Road, north"));
            AssertClose(new float3(1f, 2f, 3f), _splines[0].Points[0].Position);
            AssertClose(new float3(4f, 5f, 6f), _splines[0].Points[1].Position);
        }

        [Test]
        public void SvgExportSkipsDisabledContainer()
        {
            var gameObject = new GameObject("Disabled");
            try
            {
                var container = gameObject.AddComponent<SplineContainer>();
                container.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)), new ControlPoint(new float3(2f, 1f, 0f)) });
                container.enabled = false;
                var export = new SvgExport();
                Assert.DoesNotThrow(() => export.Add(container, SplineOps.Axis.Z));
                Assert.That(export.PathCount, Is.EqualTo(0));
                container.enabled = true;
                export.Add(container, SplineOps.Axis.Z);
                Assert.That(export.PathCount, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void ExportSkipsOrReadsNeverEnabledContainer([Values] SplineSpace space)
        {
            var gameObject = new GameObject("Inactive");
            try
            {
                gameObject.SetActive(false);
                gameObject.transform.position = new Vector3(5f, 0f, 0f);
                var container = gameObject.AddComponent<SplineContainer>();
                container.Space = space;
                container.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)), new ControlPoint(new float3(2f, 1f, 0f)) });
                var export = new SvgExport();
                Assert.DoesNotThrow(() => export.Add(container, SplineOps.Axis.Z));
                Assert.That(export.PathCount, Is.EqualTo(0));
                var points = new ControlPoint[container.PointCount];
                Assert.DoesNotThrow(() => container.GetPoints(points, SplineSpace.World));
                Assert.That(points[2].Position.y, Is.EqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        static void AssertSame(ControlPoint[] expected, List<ControlPoint> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Length));
            for (var i = 0; i < expected.Length; i++) Assert.That(actual[i].Equals(expected[i]), Is.True, $"point {i}");
        }

        static ControlPoint[] FlatPoints(uint seed, int count)
        {
            var points = TestSplines.RandomPoints(seed, count);
            for (var i = 0; i < points.Length; i++)
            {
                points[i].Position.z = 0f;
                points[i].TangentIn.z = 0f;
                points[i].TangentOut.z = 0f;
            }
            return points;
        }

        [Test]
        public void SvgExportImportRoundTripsShapeForEveryType([Values] SplineType type, [Values] bool closed)
        {
            var points = FlatPoints(21 + (uint)type, 6);
            var original = TestSplines.Create(points, type, closed);
            var imported = default(NativeSpline);
            try
            {
                var export = new SvgExport();
                export.Add(original.Segments, closed, SplineOps.Axis.Z, null);
                SvgImport.Read(export.Finish(), 1f, SplineOps.Axis.Z, _splines);
                Assert.That(_splines.Count, Is.EqualTo(1));
                Assert.That(_splines[0].Closed, Is.EqualTo(closed));
                imported = TestSplines.Create(_splines[0].Points.ToArray(), SplineType.Bezier, closed);
                var a = original.Segments;
                var b = imported.Segments;
                Assert.That(b.Length, Is.EqualTo(a.Length));
                for (var s = 0; s < a.Length; s++)
                {
                    for (var k = 0; k <= 8; k++)
                    {
                        var u = k / 8f;
                        AssertClose(SplineRayHit.Evaluate(a[s], u), SplineRayHit.Evaluate(b[s], u), 1e-3f);
                    }
                }
            }
            finally
            {
                original.Dispose();
                if (imported.IsCreated) imported.Dispose();
            }
        }

        [Test]
        public void SvgExportProjectsAlongAxisAndFitsViewBox()
        {
            var points = new[] { new ControlPoint(new float3(1f, 5f, 2f)), new ControlPoint(new float3(3f, 7f, 6f)) };
            var spline = TestSplines.Create(points, SplineType.Linear, false);
            try
            {
                var export = new SvgExport();
                export.Add(spline.Segments, false, SplineOps.Axis.Y, "a&b");
                var text = export.Finish();
                StringAssert.Contains("id=\"a&amp;b\"", text);
                var start = text.IndexOf("viewBox=\"") + 9;
                var box = text.Substring(start, text.IndexOf('"', start) - start).Split(' ');
                var expected = new[] { 0.92f, -6.08f, 2.16f, 4.16f };
                for (var i = 0; i < 4; i++) Assert.That(float.Parse(box[i], CultureInfo.InvariantCulture), Is.EqualTo(expected[i]).Within(1e-5f));
                SvgImport.Read(text, 1f, SplineOps.Axis.Y, _splines);
                AssertClose(new float3(1f, 0f, 2f), _splines[0].Points[0].Position);
                AssertClose(new float3(3f, 0f, 6f), _splines[0].Points[1].Position);
            }
            finally
            {
                spline.Dispose();
            }
        }
    }
}
