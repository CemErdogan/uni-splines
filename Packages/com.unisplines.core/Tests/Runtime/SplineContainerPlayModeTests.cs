using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class SplineContainerPlayModeTests
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        static ControlPoint[] Wave(int count, float spacing = 2f, float phase = 0f)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(new float3(i * spacing, math.sin(i * 0.7f + phase) * 2f, math.cos(i * 0.3f + phase)));
            return points;
        }

        SplineContainer CreateSpline(string name, ControlPoint[] points, SplineSpace space = SplineSpace.Local, UpdateMode mode = UpdateMode.Update)
        {
            var spline = Create(name).AddComponent<SplineContainer>();
            spline.Space = space;
            spline.UpdateMode = mode;
            spline.SetPoints(points, space);
            return spline;
        }

        PhaseProbe CreateProbe()
        {
            return Create("Probe").AddComponent<PhaseProbe>();
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-3f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        [UnityTest]
        public IEnumerator UsageSnippetWorks()
        {
            var gameObject = Create("Spline");
            var points = Wave(12);

            var spline = gameObject.AddComponent<SplineContainer>();
            spline.SetPoints(points);
            CurveSample sample = spline.Evaluate(0.5);
            double next = spline.Travel(0.0, 15f);

            Assert.That(math.all(math.isfinite(sample.Position)), Is.True);
            Assert.That(next, Is.GreaterThan(0.0));
            Assert.That(spline.CalculateLength(0.0, next), Is.EqualTo(15f).Within(1e-3f));
            AssertClose(points[0].Position, spline.EvaluatePosition(0.0));
            yield return null;
            AssertClose(sample.Position, spline.Evaluate(0.5).Position, 1e-5f);
        }

        [UnityTest]
        public IEnumerator ReadYourWrites()
        {
            var spline = CreateSpline("Spline", Wave(8));
            yield return null;
            var target = new float3(5f, 40f, -3f);
            spline.SetPointPosition(3, target);
            AssertClose(target, spline.EvaluatePosition(spline.GetPointPercent(3)));
            AssertClose(target, spline.Evaluate(spline.GetPointPercent(3), EvaluateMode.Cached).Position);
        }

        [UnityTest]
        public IEnumerator ManySettersCostOneRebuildPerFrame()
        {
            var spline = CreateSpline("Spline", Wave(16));
            var probe = CreateProbe();
            uint before = 0;
            var frame = 0;
            var deltas = new List<uint>();
            probe.OnUpdate = () =>
            {
                frame++;
                before = spline.Version;
                for (var i = 0; i < 50; i++) spline.SetPointPosition(i % 16, new float3(i, frame, 0f));
                spline.Rebuild();
            };
            probe.OnLateUpdate = () =>
            {
                if (frame > 0) deltas.Add(spline.Version - before);
            };
            for (var i = 0; i < 4; i++) yield return null;
            Assert.That(deltas.Count, Is.GreaterThanOrEqualTo(2));
            for (var i = 0; i < deltas.Count; i++) Assert.That(deltas[i], Is.EqualTo(1u));
        }

        IEnumerator AssertRebuildPhase(UpdateMode mode)
        {
            var spline = CreateSpline("Spline", Wave(8), SplineSpace.World, mode);
            var probe = CreateProbe();
            var dirtyFrame = -1;
            uint dirtyVersion = 0;
            uint lateVersion = 0;
            uint nextUpdateVersion = 0;
            var fixedSteps = 0;
            var fixedStepsAtDirty = 0;
            probe.OnFixedUpdate = () => fixedSteps++;
            probe.OnUpdate = () =>
            {
                if (dirtyFrame < 0)
                {
                    dirtyFrame = Time.frameCount;
                    dirtyVersion = spline.Version;
                    fixedStepsAtDirty = fixedSteps;
                    spline.SetPointPosition(2, new float3(3f, 9f, 1f));
                    return;
                }
                if (Time.frameCount == dirtyFrame + 1) nextUpdateVersion = spline.Version;
            };
            probe.OnLateUpdate = () =>
            {
                if (Time.frameCount == dirtyFrame) lateVersion = spline.Version;
            };
            yield return null;
            yield return null;
            yield return null;
            switch (mode)
            {
                case UpdateMode.Update:
                case UpdateMode.All:
                    Assert.That(lateVersion, Is.EqualTo(dirtyVersion + 1));
                    break;
                case UpdateMode.LateUpdate:
                    Assert.That(lateVersion, Is.EqualTo(dirtyVersion));
                    Assert.That(nextUpdateVersion, Is.EqualTo(dirtyVersion + 1));
                    break;
                case UpdateMode.FixedUpdate:
                    Assert.That(lateVersion, Is.EqualTo(dirtyVersion));
                    for (var i = 0; i < 200 && fixedSteps == fixedStepsAtDirty; i++) yield return null;
                    Assert.That(fixedSteps, Is.GreaterThan(fixedStepsAtDirty));
                    yield return null;
                    Assert.That(spline.Version, Is.EqualTo(dirtyVersion + 1));
                    break;
                case UpdateMode.None:
                    for (var i = 0; i < 5; i++) yield return null;
                    Assert.That(spline.Version, Is.EqualTo(dirtyVersion));
                    spline.Evaluate(0.5);
                    Assert.That(spline.Version, Is.EqualTo(dirtyVersion + 1));
                    spline.SetPointPosition(2, new float3(0f, 0f, 0f));
                    spline.Rebuild();
                    yield return null;
                    Assert.That(spline.Version, Is.EqualTo(dirtyVersion + 2));
                    break;
            }
        }

        [UnityTest]
        public IEnumerator UpdateModeUpdateRebuildsAfterUpdate()
        {
            return AssertRebuildPhase(UpdateMode.Update);
        }

        [UnityTest]
        public IEnumerator UpdateModeLateUpdateRebuildsAfterLateUpdate()
        {
            return AssertRebuildPhase(UpdateMode.LateUpdate);
        }

        [UnityTest]
        public IEnumerator UpdateModeFixedUpdateRebuildsAfterFixedUpdate()
        {
            return AssertRebuildPhase(UpdateMode.FixedUpdate);
        }

        [UnityTest]
        public IEnumerator UpdateModeAllRebuildsAtTheFirstStep()
        {
            return AssertRebuildPhase(UpdateMode.All);
        }

        [UnityTest]
        public IEnumerator UpdateModeNoneRebuildsOnlyOnRequest()
        {
            return AssertRebuildPhase(UpdateMode.None);
        }

        [UnityTest]
        public IEnumerator LocalSpaceFollowsTheTransform()
        {
            var points = Wave(6);
            var local = CreateSpline("Local", points);
            var world = CreateSpline("World", points, SplineSpace.World);
            yield return null;
            var worldBefore = world.EvaluatePosition(0.3);
            for (var step = 0; step < 3; step++)
            {
                var transform = local.transform;
                if (step == 0) transform.position = new Vector3(10f, -4f, 2f);
                if (step == 1) transform.rotation = Quaternion.Euler(30f, 70f, -10f);
                if (step == 2) transform.localScale = new Vector3(2f, 0.5f, 3f);
                world.transform.SetPositionAndRotation(transform.position, transform.rotation);
                world.transform.localScale = transform.localScale;
                yield return null;
                AssertClose(transform.TransformPoint(points[0].Position), local.EvaluatePosition(0.0));
                AssertClose(transform.TransformPoint(points[5].Position), local.EvaluatePosition(1.0));
                AssertClose(transform.TransformPoint(points[2].Position), local.GetPointPosition(2));
                AssertClose(worldBefore, world.EvaluatePosition(0.3), 1e-5f);
            }
        }

        [UnityTest]
        public IEnumerator InstantiateEvaluatesAtTheNewPositionOnTheFirstFrame([Values] bool inactiveTemplate)
        {
            var points = Wave(5);
            var template = Create("Template");
            if (inactiveTemplate) template.SetActive(false);
            var spline = template.AddComponent<SplineContainer>();
            spline.SetPoints(points, SplineSpace.Local);
            yield return null;
            var position = new Vector3(100f, 20f, -50f);
            var rotation = Quaternion.Euler(0f, 45f, 0f);
            var clone = Object.Instantiate(template, position, rotation);
            _objects.Add(clone);
            clone.SetActive(true);
            var cloned = clone.GetComponent<SplineContainer>();
            var matrix = Matrix4x4.TRS(position, rotation, Vector3.one);
            AssertClose(matrix.MultiplyPoint3x4(points[0].Position), cloned.EvaluatePosition(0.0));
            AssertClose(matrix.MultiplyPoint3x4(points[4].Position), cloned.EvaluatePosition(1.0));
            Assert.That(cloned.PointCount, Is.EqualTo(5));
        }

        [UnityTest]
        public IEnumerator EnableDisableDestroyCyclesLeaveNoNativeMemory()
        {
            var leakMode = Unity.Collections.NativeLeakDetection.Mode;
            Unity.Collections.NativeLeakDetection.Mode = Unity.Collections.NativeLeakDetectionMode.EnabledWithStackTrace;
            try
            {
                var baseline = SplineContainer.LiveNativeCount;
                var splines = new List<SplineContainer>();
                for (var i = 0; i < 20; i++) splines.Add(CreateSpline("Spline", Wave(10, 1f, i), i % 2 == 0 ? SplineSpace.Local : SplineSpace.World, (UpdateMode)(i % 5)));
                Assert.That(SplineContainer.LiveNativeCount, Is.EqualTo(baseline + 20));
                var moved = new float3(1f, 2f, 3f);
                splines[3].SetPointPosition(4, moved, SplineSpace.Local);
                for (var cycle = 0; cycle < 10; cycle++)
                {
                    for (var i = 0; i < splines.Count; i++)
                    {
                        if (cycle % 2 == 0) splines[i].enabled = false;
                        else splines[i].gameObject.SetActive(false);
                        splines[i].SetPointPosition(1, new float3(cycle, 0f, 0f));
                    }
                    Assert.That(SplineContainer.LiveNativeCount, Is.EqualTo(baseline));
                    for (var i = 0; i < splines.Count; i++)
                    {
                        var spline = splines[i];
                        Assert.That(spline.Evaluate(0.5).Position, Is.EqualTo(float3.zero));
                        Assert.That(spline.EvaluatePosition(0.5), Is.EqualTo(float3.zero));
                        Assert.That(spline.Length, Is.EqualTo(0f));
                        Assert.That(spline.Native.IsCreated, Is.False);
                        spline.Rebuild();
                        spline.RebuildImmediate();
                    }
                    yield return null;
                    for (var i = 0; i < splines.Count; i++)
                    {
                        splines[i].enabled = true;
                        splines[i].gameObject.SetActive(true);
                    }
                    Assert.That(SplineContainer.LiveNativeCount, Is.EqualTo(baseline + 20));
                    Assert.That(splines[3].GetPointPosition(4, SplineSpace.Local), Is.EqualTo(moved));
                    Assert.That(splines[3].GetPointPosition(1, SplineSpace.Local), Is.EqualTo(new float3(cycle, 0f, 0f)));
                    yield return null;
                }
                for (var i = 0; i < splines.Count; i++)
                {
                    if (i % 2 == 0) Object.Destroy(splines[i].gameObject);
                    else Object.DestroyImmediate(splines[i].gameObject);
                }
                yield return null;
                Assert.That(SplineContainer.LiveNativeCount, Is.EqualTo(baseline));
            }
            finally
            {
                Unity.Collections.NativeLeakDetection.Mode = leakMode;
            }
        }

        [UnityTest]
        public IEnumerator RaycastFindsCollidersOnTheSpline()
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(10f, 0f, 0f)) };
            var spline = CreateSpline("Spline", points, SplineSpace.World);
            spline.Type = SplineType.Linear;
            spline.SampleMode = SampleMode.Uniform;
            var first = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _objects.Add(first);
            first.transform.position = new Vector3(4f, 0f, 0f);
            var second = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _objects.Add(second);
            second.transform.position = new Vector3(7.5f, 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(spline.Raycast(out var hit, out var percent, ~0), Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(first));
            Assert.That(percent, Is.EqualTo(0.35).Within(1e-4));
            Assert.That(spline.Raycast(out hit, out percent, ~0, 0.5, 0.5, 1.0), Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(second));
            Assert.That(percent, Is.EqualTo(0.7).Within(1e-4));
            Assert.That(spline.Raycast(out _, out _, 0), Is.False);
            var hits = new RaycastHit[4];
            var percents = new double[4];
            Assert.That(spline.RaycastAll(hits, percents, ~0), Is.EqualTo(2));
            Assert.That(hits[0].collider.gameObject, Is.SameAs(first));
            Assert.That(hits[1].collider.gameObject, Is.SameAs(second));
            Assert.That(percents[0], Is.EqualTo(0.35).Within(1e-4));
            Assert.That(percents[1], Is.EqualTo(0.7).Within(1e-4));
            Assert.That(spline.RaycastAll(new RaycastHit[1], new double[1], ~0), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator StaticSplinesAreNotVisited()
        {
            for (var i = 0; i < 1000; i++)
            {
                var mode = i % 2 == 0 ? UpdateMode.Update : UpdateMode.None;
                CreateSpline("Static", Wave(6, 1f, i), i % 2 == 0 ? SplineSpace.World : SplineSpace.Local, mode);
            }
            yield return null;
            yield return null;
            var visits = SplineSystem.VisitCount;
            var rebuilds = SplineSystem.RebuildCount;
            yield return null;
            yield return null;
            Assert.That(SplineSystem.VisitCount, Is.EqualTo(visits));
            Assert.That(SplineSystem.RebuildCount, Is.EqualTo(rebuilds));
        }

        IEnumerator AssertDirtySplinesRebuildBeforeLateUpdate(int pointCount)
        {
            var splines = new SplineContainer[100];
            for (var i = 0; i < splines.Length; i++) splines[i] = CreateSpline("Dirty", Wave(pointCount, 1f, i));
            var versions = new uint[splines.Length];
            var rebuiltBeforeLateUpdate = -1;
            var parallelBefore = 0;
            var dirtied = false;
            var probe = CreateProbe();
            probe.OnUpdate = () =>
            {
                if (dirtied) return;
                dirtied = true;
                parallelBefore = SplineSystem.ParallelRebuildCount;
                for (var i = 0; i < splines.Length; i++)
                {
                    versions[i] = splines[i].Version;
                    splines[i].SetPointPosition(pointCount / 2, new float3(i, 50f, 0f));
                }
            };
            probe.OnLateUpdate = () =>
            {
                if (!dirtied || rebuiltBeforeLateUpdate >= 0) return;
                rebuiltBeforeLateUpdate = 0;
                for (var i = 0; i < splines.Length; i++)
                {
                    if (splines[i].Version != versions[i]) rebuiltBeforeLateUpdate++;
                }
            };
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(rebuiltBeforeLateUpdate, Is.EqualTo(splines.Length));
            var parallel = SplineSystem.ParallelRebuildCount - parallelBefore;
            var large = pointCount * splines[0].SampleRate >= SplineSystem.ParallelRebuildCost;
            Assert.That(parallel, Is.EqualTo(large ? splines.Length : 0));
            for (var i = 0; i < splines.Length; i++) AssertClose(new float3(i, 50f, 0f), splines[i].EvaluatePosition(splines[i].GetPointPercent(pointCount / 2)));
        }

        [UnityTest]
        public IEnumerator HundredSmallDirtySplinesRebuildBeforeLateUpdate()
        {
            return AssertDirtySplinesRebuildBeforeLateUpdate(4);
        }

        [UnityTest]
        public IEnumerator HundredLargeDirtySplinesRebuildInJobsBeforeLateUpdate()
        {
            return AssertDirtySplinesRebuildBeforeLateUpdate(600);
        }

        static int InstalledSteps()
        {
            var count = 0;
            var phases = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop().subSystemList;
            for (var i = 0; i < phases.Length; i++)
            {
                var systems = phases[i].subSystemList;
                if (systems == null) continue;
                for (var k = 0; k < systems.Length; k++)
                {
                    if (systems[k].type == null || systems[k].type.DeclaringType != typeof(SplineSystem)) continue;
                    count++;
                    Assert.That(k, Is.GreaterThan(0));
                    Assert.That(systems[k - 1].type, Is.EqualTo(ExpectedAnchor(phases[i].type)));
                }
            }
            return count;
        }

        static System.Type ExpectedAnchor(System.Type phase)
        {
            if (phase == typeof(UnityEngine.PlayerLoop.Update)) return typeof(UnityEngine.PlayerLoop.Update.ScriptRunDelayedDynamicFrameRate);
            if (phase == typeof(UnityEngine.PlayerLoop.FixedUpdate)) return typeof(UnityEngine.PlayerLoop.FixedUpdate.ScriptRunBehaviourFixedUpdate);
            if (phase == typeof(UnityEngine.PlayerLoop.PreLateUpdate)) return typeof(UnityEngine.PlayerLoop.PreLateUpdate.ScriptRunBehaviourLateUpdate);
            return null;
        }

        [UnityTest]
        public IEnumerator ResetKeepsLiveContainersAndInstallsStepsOnce()
        {
            Assert.That(InstalledSteps(), Is.EqualTo(3));
            var points = Wave(6);
            var tracked = CreateSpline("Tracked", points);
            var dirty = CreateSpline("Dirty", points, SplineSpace.World);
            yield return null;
            dirty.SetPointPosition(1, new float3(0f, 30f, 0f));
            var version = dirty.Version;
            SplineSystem.Initialize();
            SplineSystem.Initialize();
            Assert.That(InstalledSteps(), Is.EqualTo(3));
            tracked.transform.position = new Vector3(0f, 0f, 40f);
            yield return null;
            Assert.That(dirty.Version, Is.EqualTo(version + 1));
            AssertClose(tracked.transform.TransformPoint(points[0].Position), tracked.EvaluatePosition(0.0));
            Object.DestroyImmediate(dirty.gameObject);
            SplineSystem.Initialize();
            tracked.transform.position = new Vector3(0f, 10f, 0f);
            yield return null;
            AssertClose(tracked.transform.TransformPoint(points[0].Position), tracked.EvaluatePosition(0.0));
        }

        [UnityTest]
        public IEnumerator SixtyFramesWithMovingPointsDoNotAllocate()
        {
            var splines = new SplineContainer[100];
            for (var i = 0; i < splines.Length; i++) splines[i] = CreateSpline("Moving", Wave(i < 2 ? 600 : 16, 1f, i), i % 2 == 0 ? SplineSpace.Local : SplineSpace.World, i < 2 ? UpdateMode.Update : (UpdateMode)(i % 4));
            var probe = CreateProbe();
            var frame = 0;
            var parallelBefore = 0;
            var rebuildsBefore = 0;
            var allocateOnce = false;
            var sanity = 0;
            object garbage = null;
            var window = new FrameAllocationWindow();
            probe.OnUpdate = () =>
            {
                frame++;
                window.Begin();
                if (allocateOnce) garbage = new object[16];
                for (var k = 0; k < 10; k++)
                {
                    var spline = splines[(frame * 10 + k) % splines.Length];
                    spline.SetPointPosition(frame % 16, new float3(frame % 7, k, 1f));
                }
                splines[2].AddPoint(new ControlPoint(new float3(30f, frame % 4, 0f)));
                splines[3].InsertPoint(5, new ControlPoint(new float3(5.5f, frame % 4, 0f)));
                splines[2].RemovePoint(splines[2].PointCount - 1);
                splines[3].RemovePoint(5);
                splines[0].SetPointPosition(300, new float3(300f, frame % 3, 0f));
                splines[1].SetPointPosition(300, new float3(300f, frame % 3, 0f));
                splines[frame % splines.Length].transform.position = new Vector3(frame % 5, 0f, 0f);
                SplineSystem.Step(UpdateMode.FixedUpdate);
                SplineSystem.Step(UpdateMode.Update);
                SplineSystem.Step(UpdateMode.LateUpdate);
                var blocks = window.End();
                if (allocateOnce)
                {
                    allocateOnce = false;
                    sanity = blocks;
                }
            };
            for (var i = 0; i < 30; i++) yield return null;
            allocateOnce = true;
            yield return null;
            Assert.That(sanity, Is.GreaterThan(0));
            Assert.That(garbage, Is.Not.Null);
            using var recorder = new ProfilerRecorder(ProfilerCategory.Memory, "GC.Alloc", 128, ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            rebuildsBefore = SplineSystem.RebuildCount;
            parallelBefore = SplineSystem.ParallelRebuildCount;
            recorder.Start();
            yield return window.Measure();
            recorder.Stop();
            Debug.Log($"[perf] playmode-frame-gc-alloc-count-editor-noise-included {SumCounts(recorder)} allocations/{recorder.Count} frames");
            Debug.Log($"[perf] playmode-spline-work-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(SplineSystem.RebuildCount - rebuildsBefore, Is.GreaterThanOrEqualTo(window.MeasuredFrames * 10));
            Assert.That(SplineSystem.ParallelRebuildCount - parallelBefore, Is.GreaterThanOrEqualTo(window.MeasuredFrames));
            window.AssertNoAllocation();
        }

        [UnityTest]
        public IEnumerator BatchedTransformPollingFindsTheMovedContainer()
        {
            var splines = new SplineContainer[100];
            for (var i = 0; i < splines.Length; i++) splines[i] = CreateSpline("Polled", Wave(5, 1f, i));
            yield return null;
            for (var i = 40; i < 46; i++) splines[i].enabled = false;
            splines[42].enabled = true;
            SplineSystem.Initialize();
            yield return null;
            yield return null;
            var versions = new uint[splines.Length];
            for (var i = 0; i < splines.Length; i++) versions[i] = splines[i].Version;
            var allocations = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            for (var round = 0; round < 4; round++)
            {
                var moved = splines[round == 0 ? 99 : round * 31 % 100];
                if (!moved.enabled) moved = splines[42];
                moved.transform.position = new Vector3(round + 1f, 7f, -3f);
                allocations.enabled = false;
                allocations.FilterToCurrentThread();
                allocations.enabled = true;
                SplineSystem.Step(UpdateMode.Update);
                allocations.enabled = false;
                allocations.CollectFromAllThreads();
                if (round > 0) Assert.That(allocations.sampleBlockCount, Is.EqualTo(0));
                for (var i = 0; i < splines.Length; i++)
                {
                    var expected = ReferenceEquals(splines[i], moved) ? versions[i] + 1 : versions[i];
                    Assert.That(splines[i].NativeHandle.IsCreated ? splines[i].Version : versions[i], Is.EqualTo(expected), $"spline {i} round {round}");
                    versions[i] = splines[i].Version;
                }
                var points = Wave(5, 1f, System.Array.IndexOf(splines, moved));
                AssertClose(moved.transform.TransformPoint(points[0].Position), moved.NativeHandle.EvaluatePosition(0.0));
            }
        }

        static long SumCounts(ProfilerRecorder recorder)
        {
            long sum = 0;
            for (var i = 0; i < recorder.Count; i++) sum += recorder.GetSample(i).Count;
            return sum;
        }
    }
}
