using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace UniSplines
{
    static class SplineSystem
    {
        internal const int DefaultParallelRebuildCost = 50;
        internal const int MinParallelSplines = 2;
        const int TrackListCount = 4;
        const int UserListCount = 3;
        const int ParallelPollCount = 32;
        const int PollBatchSize = 64;

        static readonly List<SplineContainer> DirtyQueue = new List<SplineContainer>();
        static readonly List<SplineContainer> ParallelBatch = new List<SplineContainer>();
        static readonly List<SplineContainer> WithoutCells = new List<SplineContainer>();
        static readonly List<SplineContainer>[] Tracked =
        {
            new List<SplineContainer>(),
            new List<SplineContainer>(),
            new List<SplineContainer>(),
            new List<SplineContainer>()
        };

        static readonly List<SplineConsumer>[] Users =
        {
            new List<SplineConsumer>(),
            new List<SplineConsumer>(),
            new List<SplineConsumer>()
        };

        static readonly TransformAccessArray[] TrackedTransforms = new TransformAccessArray[TrackListCount];
        static NativeList<float4x4> PolledMatrices;
        static readonly List<SplineNode> Nodes = new List<SplineNode>();
        static readonly List<SplineBlend> Morphs = new List<SplineBlend>();

#if UNITY_EDITOR || UNISPLINES_PHASE_TIMING
        internal static int ParallelRebuildCost = DefaultParallelRebuildCost;
#else
        const int ParallelRebuildCost = DefaultParallelRebuildCost;
#endif
#if UNITY_EDITOR
        internal static int VisitCount;
        internal static int RebuildCount;
        internal static int ParallelRebuildCount;
#endif

        struct SplineUpdateStep
        {
        }

        struct SplineFixedUpdateStep
        {
        }

        struct SplineLateUpdateStep
        {
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Initialize()
        {
#if UNITY_EDITOR
            VisitCount = 0;
            RebuildCount = 0;
            ParallelRebuildCount = 0;
            ParallelRebuildCost = DefaultParallelRebuildCost;
            SplineContainer.LiveNativeCount = 0;
            SplineMeshGenerator.LiveBufferCount = 0;
            SplineBender.LiveMeshCount = 0;
            SplineBender.LiveDataCount = 0;
            SplineBoxColliders.CreatedCount = 0;
            SplineCapsuleColliders.CreatedCount = 0;
#endif
            ParallelBatch.Clear();
            PruneQueue();
            PruneWithoutCells();
            for (var list = 0; list < TrackListCount; list++) PruneTracked(list);
            for (var list = 0; list < UserListCount; list++) PruneUsers(list);
            PruneNodes();
            PruneMorphs();
            InstallPlayerLoop();
        }

        internal static void Add(SplineContainer container)
        {
            Retrack(container);
            if (container.IsDirty) Enqueue(container);
        }

        internal static void Remove(SplineContainer container)
        {
            Untrack(container);
            TrackCells(container, false);
            if (container.QueueIndex < 0) return;
            if (container.QueueIndex < DirtyQueue.Count && ReferenceEquals(DirtyQueue[container.QueueIndex], container)) DirtyQueue[container.QueueIndex] = null;
            container.QueueIndex = -1;
        }

        internal static void Enqueue(SplineContainer container)
        {
            if (container.QueueIndex >= 0) return;
            container.QueueIndex = DirtyQueue.Count;
            DirtyQueue.Add(container);
        }

        internal static void TrackCells(SplineContainer container, bool missing)
        {
            if (missing == container.CellsIndex >= 0) return;
            if (missing)
            {
                container.CellsIndex = WithoutCells.Count;
                WithoutCells.Add(container);
                return;
            }
            var last = WithoutCells.Count - 1;
            var moved = WithoutCells[last];
            WithoutCells[container.CellsIndex] = moved;
            moved.CellsIndex = container.CellsIndex;
            WithoutCells.RemoveAt(last);
            container.CellsIndex = -1;
        }

        static void HealDemanded()
        {
            if (!CellDemand.Raised || !CellDemand.Take()) return;
            for (var i = WithoutCells.Count - 1; i >= 0; i--)
            {
                if (i >= WithoutCells.Count) continue;
                var container = WithoutCells[i];
                if (!container.IsDirty) container.HealCells();
            }
        }

        internal static void Retrack(SplineContainer container)
        {
            var wanted = container.TracksTransform ? (int)container.UpdateMode : -1;
            if (container.TrackList == wanted) return;
            Untrack(container);
            if (wanted < 0) return;
            var list = Tracked[wanted];
            container.TrackList = wanted;
            container.TrackIndex = list.Count;
            list.Add(container);
            TransformsOf(wanted).Add(container.CachedTransform);
        }

        static TransformAccessArray TransformsOf(int list)
        {
            if (!TrackedTransforms[list].isCreated) TrackedTransforms[list] = new TransformAccessArray(PollBatchSize);
            return TrackedTransforms[list];
        }

        static void Untrack(SplineContainer container)
        {
            if (container.TrackList < 0) return;
            var list = Tracked[container.TrackList];
            var last = list.Count - 1;
            var moved = list[last];
            list[container.TrackIndex] = moved;
            moved.TrackIndex = container.TrackIndex;
            list.RemoveAt(last);
            TransformsOf(container.TrackList).RemoveAtSwapBack(container.TrackIndex);
            container.TrackList = -1;
            container.TrackIndex = -1;
        }

        internal static void RetrackUser(SplineConsumer user)
        {
            var wanted = (int)user.UpdateMethod;
            if (user.TickList == wanted) return;
            RemoveUser(user);
            var list = Users[wanted];
            user.TickList = wanted;
            user.TickIndex = list.Count;
            list.Add(user);
        }

        internal static void RemoveUser(SplineConsumer user)
        {
            if (user.TickList < 0) return;
            var list = Users[user.TickList];
            var last = list.Count - 1;
            var moved = list[last];
            list[user.TickIndex] = moved;
            moved.TickIndex = user.TickIndex;
            list.RemoveAt(last);
            user.TickList = -1;
            user.TickIndex = -1;
        }

        internal static void AddNode(SplineNode node)
        {
            if (node.SystemIndex >= 0) return;
            node.SystemIndex = Nodes.Count;
            Nodes.Add(node);
        }

        internal static void RemoveNode(SplineNode node)
        {
            if (node.SystemIndex < 0) return;
            var last = Nodes.Count - 1;
            var moved = Nodes[last];
            Nodes[node.SystemIndex] = moved;
            moved.SystemIndex = node.SystemIndex;
            Nodes.RemoveAt(last);
            node.SystemIndex = -1;
        }

        internal static void AddMorph(SplineBlend morph)
        {
            if (morph.SystemIndex >= 0) return;
            morph.SystemIndex = Morphs.Count;
            Morphs.Add(morph);
        }

        internal static void RemoveMorph(SplineBlend morph)
        {
            if (morph.SystemIndex < 0) return;
            var last = Morphs.Count - 1;
            var moved = Morphs[last];
            Morphs[morph.SystemIndex] = moved;
            moved.SystemIndex = morph.SystemIndex;
            Morphs.RemoveAt(last);
            morph.SystemIndex = -1;
        }

        internal static void Step(UpdateMode phase)
        {
#if UNISPLINES_PHASE_TIMING
            var started = SplinePhaseTiming.Now;
#endif
            TickNodes(phase);
            TickMorphs(phase);
            PollTransforms(phase);
#if UNISPLINES_PHASE_TIMING
            var rebuild = SplinePhaseTiming.Now;
#endif
            RebuildQueued(phase);
            HealDemanded();
#if UNISPLINES_PHASE_TIMING
            SplinePhaseTiming.Rebuild += SplinePhaseTiming.Now - rebuild;
#endif
            TickUsers(phase);
            TracerBatch.Step(phase);
#if UNISPLINES_PHASE_TIMING
            SplinePhaseTiming.Step += SplinePhaseTiming.Now - started;
#endif
        }

        static void PollTransforms(UpdateMode phase)
        {
            if (phase == UpdateMode.All)
            {
                for (var list = 0; list < TrackListCount; list++) PollTransforms(list);
                return;
            }
            PollTransforms((int)phase);
            PollTransforms((int)UpdateMode.All);
        }

        static unsafe void PollTransforms(int index)
        {
            var list = Tracked[index];
            var count = list.Count;
#if UNITY_EDITOR
            VisitCount += count;
#endif
            if (count < ParallelPollCount)
            {
                for (var i = 0; i < count; i++)
                {
                    var container = list[i];
                    if (container.TransformMoved) container.SyncTransform();
                }
                return;
            }
            if (!PolledMatrices.IsCreated) PolledMatrices = new NativeList<float4x4>(count, Allocator.Persistent);
            PolledMatrices.ResizeUninitialized(count);
            new TransformReadJob { Matrices = PolledMatrices.AsArray() }.ScheduleReadOnly(TrackedTransforms[index], PollBatchSize).Complete();
            var matrices = (float4x4*)PolledMatrices.GetUnsafeReadOnlyPtr();
            for (var i = 0; i < count && i < list.Count; i++)
            {
                var container = list[i];
                if (container.MovedFrom(matrices[i])) container.SyncTransform();
            }
        }

        internal static void Drain()
        {
            for (var list = 0; list < TrackListCount; list++)
            {
                var tracked = Tracked[list];
                for (var i = 0; i < tracked.Count; i++)
                {
                    var container = tracked[i];
                    container.TrackList = -1;
                    container.TrackIndex = -1;
                }
                tracked.Clear();
                if (TrackedTransforms[list].isCreated) TrackedTransforms[list].Dispose();
            }
            if (PolledMatrices.IsCreated) PolledMatrices.Dispose();
        }

        static void RebuildQueued(UpdateMode phase)
        {
            var count = DirtyQueue.Count;
            if (count == 0) return;
            var write = 0;
            for (var read = 0; read < count; read++)
            {
                var container = DirtyQueue[read];
                if (ReferenceEquals(container, null)) continue;
#if UNITY_EDITOR
                VisitCount++;
#endif
                if (!container.IsDirty)
                {
                    container.QueueIndex = -1;
                    continue;
                }
                if (!Matches(container.UpdateMode, phase))
                {
                    DirtyQueue[write] = container;
                    container.QueueIndex = write++;
                    continue;
                }
                container.QueueIndex = -1;
                if (container.RebuildCost >= ParallelRebuildCost)
                {
                    ParallelBatch.Add(container);
                    continue;
                }
#if UNISPLINES_PHASE_TIMING
                var flushed = SplinePhaseTiming.Now;
#endif
                container.Flush();
#if UNISPLINES_PHASE_TIMING
                SplinePhaseTiming.RebuildSerial += SplinePhaseTiming.Now - flushed;
#endif
#if UNITY_EDITOR
                RebuildCount++;
#endif
            }
            for (var read = count; read < DirtyQueue.Count; read++)
            {
                var container = DirtyQueue[read];
                DirtyQueue[write] = container;
                if (!ReferenceEquals(container, null)) container.QueueIndex = write;
                write++;
            }
            DirtyQueue.RemoveRange(write, DirtyQueue.Count - write);
            if (ParallelBatch.Count > 0) RebuildParallel();
        }

        static bool Matches(UpdateMode mode, UpdateMode phase)
        {
            return phase == UpdateMode.All || mode == phase || mode == UpdateMode.All || mode == UpdateMode.None;
        }

        static void RebuildParallel()
        {
            var count = ParallelBatch.Count;
            if (count < MinParallelSplines)
            {
#if UNISPLINES_PHASE_TIMING
                var flushed = SplinePhaseTiming.Now;
#endif
                for (var i = 0; i < count; i++) ParallelBatch[i].Flush();
#if UNISPLINES_PHASE_TIMING
                SplinePhaseTiming.RebuildSerial += SplinePhaseTiming.Now - flushed;
#endif
#if UNITY_EDITOR
                RebuildCount += count;
#endif
                ParallelBatch.Clear();
                return;
            }
#if UNISPLINES_PHASE_TIMING
            var prepared = SplinePhaseTiming.Now;
#endif
            var splines = new NativeArray<NativeSpline>(count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var changed = new NativeArray<bool>(count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            for (var i = 0; i < count; i++)
            {
                var container = ParallelBatch[i];
                container.PrepareRebuild();
                splines[i] = container.NativeHandle;
            }
#if UNISPLINES_PHASE_TIMING
            var scheduled = SplinePhaseTiming.Now;
            SplinePhaseTiming.RebuildPrepare += scheduled - prepared;
#endif
            new SplineRebuildJob { Splines = splines, Changed = changed }.Schedule(count, 1).Complete();
#if UNISPLINES_PHASE_TIMING
            var completed = SplinePhaseTiming.Now;
            SplinePhaseTiming.RebuildJob += completed - scheduled;
#endif
            for (var i = 0; i < count; i++) ParallelBatch[i].FinishRebuild(changed[i]);
            splines.Dispose();
            changed.Dispose();
#if UNISPLINES_PHASE_TIMING
            SplinePhaseTiming.RebuildFinish += SplinePhaseTiming.Now - completed;
#endif
#if UNITY_EDITOR
            RebuildCount += count;
            ParallelRebuildCount += count;
#endif
            ParallelBatch.Clear();
        }

        static void TickUsers(UpdateMode phase)
        {
            if (phase == UpdateMode.All)
            {
                for (var list = 0; list < UserListCount; list++) TickUsers(Users[list], false);
                return;
            }
            if ((int)phase < UserListCount) TickUsers(Users[(int)phase], true);
        }

        static void TickUsers(List<SplineConsumer> list, bool run)
        {
            for (var i = 0; i < list.Count; i++)
            {
                var user = list[i];
                user.Tick(run);
                if (i < list.Count && !ReferenceEquals(list[i], user)) i--;
            }
        }

        static void TickNodes(UpdateMode phase)
        {
            for (var i = 0; i < Nodes.Count; i++)
            {
                var node = Nodes[i];
                node.Tick(phase);
                if (i < Nodes.Count && !ReferenceEquals(Nodes[i], node)) i--;
            }
        }

        static void TickMorphs(UpdateMode phase)
        {
            for (var i = 0; i < Morphs.Count; i++)
            {
                var morph = Morphs[i];
                if (phase != UpdateMode.All && (int)phase != (int)morph.CycleUpdateMode) continue;
                morph.Tick();
                if (i < Morphs.Count && !ReferenceEquals(Morphs[i], morph)) i--;
            }
        }

        static void PruneMorphs()
        {
            var write = 0;
            for (var read = 0; read < Morphs.Count; read++)
            {
                var morph = Morphs[read];
                if (morph == null)
                {
                    if (!ReferenceEquals(morph, null)) morph.SystemIndex = -1;
                    continue;
                }
                Morphs[write] = morph;
                morph.SystemIndex = write++;
            }
            Morphs.RemoveRange(write, Morphs.Count - write);
        }

        static void PruneNodes()
        {
            var write = 0;
            for (var read = 0; read < Nodes.Count; read++)
            {
                var node = Nodes[read];
                if (node == null)
                {
                    if (!ReferenceEquals(node, null)) node.SystemIndex = -1;
                    continue;
                }
                Nodes[write] = node;
                node.SystemIndex = write++;
            }
            Nodes.RemoveRange(write, Nodes.Count - write);
        }

        static void PruneUsers(int index)
        {
            var list = Users[index];
            var write = 0;
            for (var read = 0; read < list.Count; read++)
            {
                var user = list[read];
                if (user == null)
                {
                    if (!ReferenceEquals(user, null))
                    {
                        user.TickList = -1;
                        user.TickIndex = -1;
                    }
                    continue;
                }
                list[write] = user;
                user.TickIndex = write++;
            }
            list.RemoveRange(write, list.Count - write);
        }

        static void PruneWithoutCells()
        {
            var write = 0;
            for (var read = 0; read < WithoutCells.Count; read++)
            {
                var container = WithoutCells[read];
                if (container == null || !container.HasNative)
                {
                    if (!ReferenceEquals(container, null)) container.CellsIndex = -1;
                    continue;
                }
                WithoutCells[write] = container;
                container.CellsIndex = write++;
            }
            WithoutCells.RemoveRange(write, WithoutCells.Count - write);
        }

        static void PruneQueue()
        {
            var write = 0;
            for (var read = 0; read < DirtyQueue.Count; read++)
            {
                var container = DirtyQueue[read];
                if (container == null || !container.HasNative)
                {
                    if (!ReferenceEquals(container, null)) container.QueueIndex = -1;
                    continue;
                }
                DirtyQueue[write] = container;
                container.QueueIndex = write++;
            }
            DirtyQueue.RemoveRange(write, DirtyQueue.Count - write);
        }

        static void PruneTracked(int index)
        {
            var list = Tracked[index];
            var write = 0;
            for (var read = 0; read < list.Count; read++)
            {
                var container = list[read];
                if (container == null || !container.HasNative)
                {
                    if (!ReferenceEquals(container, null))
                    {
                        container.TrackList = -1;
                        container.TrackIndex = -1;
                    }
                    continue;
                }
                list[write] = container;
                container.TrackIndex = write++;
            }
            list.RemoveRange(write, list.Count - write);
            if (TrackedTransforms[index].isCreated) TrackedTransforms[index].Dispose();
            var transforms = TransformsOf(index);
            for (var i = 0; i < list.Count; i++) transforms.Add(list[i].CachedTransform);
        }

        static void RunUpdate()
        {
            if (Application.isPlaying) Step(UpdateMode.Update);
        }

        static void RunFixedUpdate()
        {
            if (Application.isPlaying) Step(UpdateMode.FixedUpdate);
        }

        static void RunLateUpdate()
        {
            if (Application.isPlaying) Step(UpdateMode.LateUpdate);
        }

        static void InstallPlayerLoop()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            RemoveSteps(ref loop);
            InsertStep(ref loop, typeof(Update), typeof(Update.ScriptRunDelayedDynamicFrameRate), typeof(SplineUpdateStep), RunUpdate);
            InsertStep(ref loop, typeof(FixedUpdate), typeof(FixedUpdate.ScriptRunBehaviourFixedUpdate), typeof(SplineFixedUpdateStep), RunFixedUpdate);
            InsertStep(ref loop, typeof(PreLateUpdate), typeof(PreLateUpdate.ScriptRunBehaviourLateUpdate), typeof(SplineLateUpdateStep), RunLateUpdate);
            PlayerLoop.SetPlayerLoop(loop);
        }

        internal static void UninstallPlayerLoop()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            if (RemoveSteps(ref loop)) PlayerLoop.SetPlayerLoop(loop);
        }

        static void InsertStep(ref PlayerLoopSystem loop, System.Type phase, System.Type after, System.Type step, PlayerLoopSystem.UpdateFunction update)
        {
            var phases = loop.subSystemList;
            for (var i = 0; i < phases.Length; i++)
            {
                if (phases[i].type != phase) continue;
                var systems = phases[i].subSystemList;
                var position = systems.Length;
                for (var k = 0; k < systems.Length; k++)
                {
                    if (systems[k].type == after) position = k + 1;
                }
                var expanded = new PlayerLoopSystem[systems.Length + 1];
                System.Array.Copy(systems, 0, expanded, 0, position);
                expanded[position] = new PlayerLoopSystem { type = step, updateDelegate = update };
                System.Array.Copy(systems, position, expanded, position + 1, systems.Length - position);
                phases[i].subSystemList = expanded;
                return;
            }
        }

        static bool RemoveSteps(ref PlayerLoopSystem loop)
        {
            var removed = false;
            var phases = loop.subSystemList;
            if (phases == null) return false;
            for (var i = 0; i < phases.Length; i++)
            {
                var systems = phases[i].subSystemList;
                if (systems == null) continue;
                var keep = 0;
                for (var k = 0; k < systems.Length; k++)
                {
                    if (!IsStep(systems[k].type)) keep++;
                }
                if (keep == systems.Length) continue;
                var reduced = new PlayerLoopSystem[keep];
                var write = 0;
                for (var k = 0; k < systems.Length; k++)
                {
                    if (!IsStep(systems[k].type)) reduced[write++] = systems[k];
                }
                phases[i].subSystemList = reduced;
                removed = true;
            }
            return removed;
        }

        static bool IsStep(System.Type type)
        {
            return type == typeof(SplineUpdateStep) || type == typeof(SplineFixedUpdateStep) || type == typeof(SplineLateUpdateStep);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void InitializeEditor()
        {
            UnityEditor.EditorApplication.update += RunEditor;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += UninstallPlayerLoop;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Drain;
            UnityEditor.EditorApplication.quitting += Drain;
        }

        static void RunEditor()
        {
            if (!Application.isPlaying) Step(UpdateMode.All);
        }

        static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.ExitingPlayMode) UninstallPlayerLoop();
        }
#endif
    }
}
