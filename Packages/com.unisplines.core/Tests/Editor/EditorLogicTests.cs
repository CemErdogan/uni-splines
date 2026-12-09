using System.Collections.Generic;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class EditorLogicTests
    {
        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-4f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        [Test]
        public void AxisPlanePlacementHitsPlaneWithOffset()
        {
            var ray = new Ray(new Vector3(1f, 10f, 2f), new Vector3(0.2f, -1f, 0.1f).normalized);
            Assert.That(PlacementMath.OnAxisPlane(ray, PlacementMode.PlaneY, 2f, out var position), Is.True);
            Assert.That(position.y, Is.EqualTo(2f).Within(1e-4f));
            Assert.That(position.x, Is.EqualTo(1f + 0.2f * 8f).Within(1e-3f));
            Assert.That(position.z, Is.EqualTo(2f + 0.1f * 8f).Within(1e-3f));
            Assert.That(PlacementMath.OnAxisPlane(new Ray(new Vector3(-5f, 0f, 0f), Vector3.right), PlacementMode.PlaneX, 3f, out position), Is.True);
            AssertClose(new float3(3f, 0f, 0f), position);
            Assert.That(PlacementMath.OnAxisPlane(new Ray(new Vector3(0f, 0f, -5f), Vector3.right), PlacementMode.PlaneZ, 0f, out _), Is.False);
            Assert.That(PlacementMath.OnAxisPlane(new Ray(new Vector3(0f, 0f, 5f), Vector3.forward), PlacementMode.PlaneZ, 0f, out _), Is.False);
        }

        [Test]
        public void CameraPlanePlacementKeepsDepthAlongCameraForward()
        {
            var forward = new float3(0f, 0f, 1f);
            var ray = new Ray(Vector3.zero, new Vector3(1f, 0f, 1f).normalized);
            var position = PlacementMath.OnCameraPlane(ray, forward, 5f);
            Assert.That(position.z, Is.EqualTo(5f).Within(1e-4f));
            Assert.That(position.x, Is.EqualTo(5f).Within(1e-4f));
        }

        [Test]
        public void SurfacePlacementOffsetsAlongNormal()
        {
            AssertClose(new float3(1f, 2.5f, 3f), PlacementMath.OnSurface(new float3(1f, 2f, 3f), new float3(0f, 2f, 0f), 0.5f));
        }

        [Test]
        public void GridSnapRoundsToGridAndInFrame()
        {
            AssertClose(new float3(1f, -0.5f, 2.5f), PlacementMath.Snap(new float3(1.1f, -0.6f, 2.4f), 0.5f));
            AssertClose(new float3(1.1f, 2f, 3f), PlacementMath.Snap(new float3(1.1f, 2f, 3f), 0f));
            var rotation = quaternion.RotateY(math.PI / 4f);
            var origin = new float3(10f, 0f, 0f);
            var snapped = PlacementMath.Snap(origin + math.mul(rotation, new float3(1.2f, 0.1f, 2.9f)), origin, rotation, 1f);
            AssertClose(origin + math.mul(rotation, new float3(1f, 0f, 3f)), snapped);
        }

        [Test]
        public void NewPointNormalModes()
        {
            var position = new float3(0f, 0f, 0f);
            var camera = new float3(0f, 0f, -10f);
            AssertClose(new float3(0f, 0f, -1f), PlacementMath.Normal(NewPointNormal.LookAtCamera, new float3(0f, 1f, 0f), position, camera, new float3(0f, 0f, 1f)));
            AssertClose(new float3(0f, 0f, -1f), PlacementMath.Normal(NewPointNormal.AlignWithCamera, new float3(0f, 1f, 0f), position, camera, new float3(0f, 0f, 1f)));
            AssertClose(new float3(1f, 0f, 0f), PlacementMath.Normal(NewPointNormal.Default, new float3(2f, 0f, 0f), position, camera, new float3(0f, 0f, 1f)));
            AssertClose(new float3(0f, -1f, 0f), PlacementMath.Normal(NewPointNormal.Down, new float3(2f, 0f, 0f), position, camera, new float3(0f, 0f, 1f)));
            AssertClose(new float3(0f, 0f, -1f), PlacementMath.Normal(NewPointNormal.Back, new float3(2f, 0f, 0f), position, camera, new float3(0f, 0f, 1f)));
        }

        [Test]
        public void CloseOfferNeedsThreePointsAndProximity()
        {
            var first = new Vector3(100f, 100f, 5f);
            Assert.That(PlacementMath.OffersClose(first, new Vector2(104f, 100f), 6f, 3, false), Is.True);
            Assert.That(PlacementMath.OffersClose(first, new Vector2(110f, 100f), 6f, 3, false), Is.False);
            Assert.That(PlacementMath.OffersClose(first, new Vector2(104f, 100f), 6f, 2, false), Is.False);
            Assert.That(PlacementMath.OffersClose(first, new Vector2(104f, 100f), 6f, 3, true), Is.False);
            Assert.That(PlacementMath.OffersClose(new Vector3(100f, 100f, -1f), new Vector2(100f, 100f), 6f, 3, false), Is.False);
        }

        [Test]
        public void CurveUnderTheCursorInsertsUnlessOverAPointOrAppendHeld()
        {
            var curve = new Vector3(100f, 100f, 5f);
            Assert.That(PlacementMath.InsertsOnCurve(curve, new Vector2(104f, 100f), 6f, false, false), Is.True);
            Assert.That(PlacementMath.InsertsOnCurve(curve, new Vector2(110f, 100f), 6f, false, false), Is.False);
            Assert.That(PlacementMath.InsertsOnCurve(curve, new Vector2(104f, 100f), 6f, true, false), Is.False);
            Assert.That(PlacementMath.InsertsOnCurve(curve, new Vector2(104f, 100f), 6f, false, true), Is.False);
            Assert.That(PlacementMath.InsertsOnCurve(new Vector3(100f, 100f, -1f), new Vector2(100f, 100f), 6f, false, false), Is.False);
        }

        [Test]
        public void PickingBoxAndBrushUseProjectedPositions()
        {
            var points = new[]
            {
                new Vector3(10f, 10f, 1f),
                new Vector3(50f, 50f, 1f),
                new Vector3(52f, 49f, 2f),
                new Vector3(90f, 10f, -1f),
                new Vector3(30f, 70f, 1f)
            };
            Assert.That(ScreenPicking.Nearest(points, new Vector2(51f, 50f), 5f), Is.EqualTo(1));
            Assert.That(ScreenPicking.Nearest(points, new Vector2(90f, 10f), 5f), Is.EqualTo(-1));
            Assert.That(ScreenPicking.Nearest(points, new Vector2(200f, 200f), 5f), Is.EqualTo(-1));
            var results = new List<int>();
            ScreenPicking.InBox(points, ScreenPicking.Box(new Vector2(60f, 0f), new Vector2(0f, 55f)), results);
            Assert.That(results, Is.EqualTo(new[] { 0, 1, 2 }));
            ScreenPicking.InBox(points, ScreenPicking.Box(new Vector2(0f, 0f), new Vector2(100f, 100f)), results);
            Assert.That(results.Contains(3), Is.False);
            ScreenPicking.InCircle(points, new Vector2(30f, 65f), 6f, results);
            Assert.That(results, Is.EqualTo(new[] { 4 }));
        }

        [Test]
        public void SelectionSetOperations()
        {
            var selection = new PointSelection();
            selection.Add(4);
            selection.Add(1);
            selection.Add(4);
            selection.Toggle(2);
            Assert.That(selection.AsSpan().ToArray(), Is.EqualTo(new[] { 1, 2, 4 }));
            selection.Toggle(2);
            Assert.That(selection.Contains(2), Is.False);
            selection.PointRemoved(1);
            Assert.That(selection.AsSpan().ToArray(), Is.EqualTo(new[] { 3 }));
            selection.SelectAll(3);
            Assert.That(selection.AsSpan().ToArray(), Is.EqualTo(new[] { 0, 1, 2 }));
            selection.Reversed(5);
            Assert.That(selection.AsSpan().ToArray(), Is.EqualTo(new[] { 2, 3, 4 }));
            selection.Clamp(4);
            Assert.That(selection.AsSpan().ToArray(), Is.EqualTo(new[] { 2, 3 }));
            selection.SetRange(new List<int> { 0, 3 }, true);
            Assert.That(selection.AsSpan().ToArray(), Is.EqualTo(new[] { 0, 2, 3 }));
            selection.SetRange(new List<int> { 1 }, false);
            Assert.That(selection.AsSpan().ToArray(), Is.EqualTo(new[] { 1 }));
            selection.Set(-1);
            Assert.That(selection.Count, Is.EqualTo(0));
        }

        static ControlPoint[] Points()
        {
            var points = new ControlPoint[3];
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = new ControlPoint(new float3(i * 2f, 0f, 0f));
                points[i].TangentIn = new float3(-0.5f, 0f, 0f);
                points[i].TangentOut = new float3(0.5f, 0f, 0f);
            }
            return points;
        }

        [Test]
        public void TranslateMovesOnlySelection()
        {
            var points = Points();
            PointTransforms.Translate(points, new[] { 0, 2 }, new float3(0f, 1f, 0f));
            AssertClose(new float3(0f, 1f, 0f), points[0].Position);
            AssertClose(new float3(2f, 0f, 0f), points[1].Position);
            AssertClose(new float3(4f, 1f, 0f), points[2].Position);
        }

        [Test]
        public void RotateSinglePointTurnsTangentsAndNormalOnly()
        {
            var points = Points();
            var rotation = quaternion.RotateY(math.PI / 2f);
            PointTransforms.Rotate(points, new[] { 1 }, points[1].Position, rotation, true, false);
            AssertClose(new float3(2f, 0f, 0f), points[1].Position);
            AssertClose(new float3(0f, 0f, -0.5f), points[1].TangentOut);
            AssertClose(new float3(0f, 1f, 0f), points[1].Normal);
            points = Points();
            PointTransforms.Rotate(points, new[] { 1 }, points[1].Position, quaternion.RotateZ(math.PI / 2f), false, true);
            AssertClose(new float3(0.5f, 0f, 0f), points[1].TangentOut);
            AssertClose(new float3(-1f, 0f, 0f), points[1].Normal);
        }

        [Test]
        public void RotateGroupAroundCenter()
        {
            var points = Points();
            var selection = new[] { 0, 1, 2 };
            var center = SplineOps.Center(points, selection);
            AssertClose(new float3(2f, 0f, 0f), center);
            PointTransforms.Rotate(points, selection, center, quaternion.RotateY(math.PI / 2f), true, true);
            AssertClose(new float3(2f, 0f, 2f), points[0].Position);
            AssertClose(new float3(2f, 0f, -2f), points[2].Position);
            AssertClose(new float3(0f, 0f, -0.5f), points[2].TangentOut);
        }

        [Test]
        public void ScaleSingleAndGroupInFrame()
        {
            var points = Points();
            PointTransforms.Scale(points, new[] { 1 }, points[1].Position, quaternion.identity, new float3(2f, 2f, 2f), true, true);
            AssertClose(new float3(2f, 0f, 0f), points[1].Position);
            AssertClose(new float3(1f, 0f, 0f), points[1].TangentOut);
            Assert.That(points[1].Size, Is.EqualTo(2f).Within(1e-5f));
            points = Points();
            var selection = new[] { 0, 1, 2 };
            var frame = quaternion.RotateY(math.PI / 2f);
            PointTransforms.Scale(points, selection, new float3(2f, 0f, 0f), frame, new float3(1f, 1f, 3f), false, false);
            AssertClose(new float3(-4f, 0f, 0f), points[0].Position);
            AssertClose(new float3(8f, 0f, 0f), points[2].Position);
            AssertClose(new float3(0.5f, 0f, 0f), points[2].TangentOut);
            Assert.That(points[2].Size, Is.EqualTo(1f));
        }

        [Test]
        public void HandleOrientationPerMode()
        {
            var transformRotation = quaternion.RotateX(0.3f);
            Assert.That(PointTransforms.Orientation(HandleOrientation.World, transformRotation, new float3(1f, 0f, 0f), new float3(0f, 1f, 0f)).value, Is.EqualTo(quaternion.identity.value));
            Assert.That(PointTransforms.Orientation(HandleOrientation.Transform, transformRotation, new float3(1f, 0f, 0f), new float3(0f, 1f, 0f)).value, Is.EqualTo(transformRotation.value));
            var spline = PointTransforms.Orientation(HandleOrientation.Spline, transformRotation, new float3(1f, 0f, 0f), new float3(0f, 1f, 0f));
            AssertClose(new float3(1f, 0f, 0f), math.mul(spline, new float3(0f, 0f, 1f)));
            AssertClose(new float3(0f, 1f, 0f), math.mul(spline, new float3(0f, 1f, 0f)));
        }

        [Test]
        public void RayHitFindsSegmentParameterNearSpline()
        {
            var spline = new NativeSpline(Allocator.Temp);
            spline.Type = SplineType.CatmullRom;
            spline.BakeSamples = false;
            var points = new ControlPoint[4];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 3f, math.sin(i), 0f));
            spline.SetPoints(points);
            spline.Rebuild();
            var target = SplineRayHit.Evaluate(spline.Segments[1], 0.37f);
            var origin = new float3(target.x + 0.5f, target.y + 10f, target.z - 10f);
            var ray = new Ray(origin, math.normalize(target - origin));
            Assert.That(SplineRayHit.Closest(spline.Segments, ray, 8, out var hit), Is.True);
            Assert.That(hit.Segment, Is.EqualTo(1));
            Assert.That(hit.U, Is.EqualTo(0.37f).Within(2e-3f));
            AssertClose(target, hit.Position, 1e-2f);
            Assert.That(hit.Angle, Is.LessThan(1e-3f));
            spline.Dispose();
        }

        [Test]
        public void RegionSlideAndFractions()
        {
            var region = new ModifierRegion(0.2, 0.5, 0.25f, 0.75f);
            Assert.That(RegionMath.Percent(region, 0.5f), Is.EqualTo(0.35).Within(1e-9));
            Assert.That(RegionMath.Fraction(region, 0.35), Is.EqualTo(0.5f).Within(1e-6f));
            var slid = RegionMath.Slide(region, 0.6);
            Assert.That(slid.Start, Is.EqualTo(0.8).Within(1e-9));
            Assert.That(slid.End, Is.EqualTo(0.1).Within(1e-9));
            Assert.That(RegionMath.Percent(slid, 0.5f), Is.EqualTo(0.95).Within(1e-9));
            Assert.That(RegionMath.Fraction(slid, 0.05), Is.EqualTo(0.25f / 0.3f).Within(1e-5f));
            Assert.That(RegionMath.Fraction(slid, 0.4), Is.EqualTo(1f));
            Assert.That(RegionMath.Fraction(slid, 0.7), Is.EqualTo(0f));
            Assert.That(RegionMath.SetStart(region, 0.7, false).Start, Is.EqualTo(0.5));
            Assert.That(RegionMath.SetStart(region, 0.7, true).Start, Is.EqualTo(0.7));
            var full = new ModifierRegion(0.0, 1.0);
            Assert.That(RegionMath.Slide(full, 0.3).End, Is.EqualTo(1.0));
        }
    }
}
