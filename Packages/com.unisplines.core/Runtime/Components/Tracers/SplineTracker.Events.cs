using System;
using System.Collections.Generic;

namespace UniSplines
{
    public abstract partial class SplineTracker
    {
        static readonly List<List<SplineMarker>> CrossedScratch = new List<List<SplineMarker>>();
        static readonly List<List<SplineJunction>> JunctionScratch = new List<List<SplineJunction>>();
        static int DispatchDepth;

        Action<SplineTracker, List<SplineJunction>> _onNode;
        Action<SplineTracker> _onMotionApplied;

        public event Action<SplineTracker, List<SplineJunction>> OnNode
        {
            add
            {
                _onNode += value;
                RefreshInterest();
            }
            remove
            {
                _onNode -= value;
                RefreshInterest();
            }
        }

        public event Action<SplineTracker> OnMotionApplied
        {
            add
            {
                _onMotionApplied += value;
                RefreshInterest();
            }
            remove
            {
                _onMotionApplied -= value;
                RefreshInterest();
            }
        }

        bool HasNodeListeners => _onNode != null;

        bool HasMotionListeners => _onMotionApplied != null;

        internal void DispatchBatched(ref TracerEvents events)
        {
            Finish(ref events, _useTriggers, true, true, true);
        }

        internal void Finish(ref TracerEvents events, bool triggers, bool nodes, bool boundaries, bool moved)
        {
            nodes &= _onNode != null;
            if (events.Count > 0 && (triggers || nodes || boundaries)) Dispatch(ref events, triggers, nodes, boundaries);
            if (moved) _onMotionApplied?.Invoke(this);
        }

        void Dispatch(ref TracerEvents events, bool triggers, bool nodes, bool boundaries)
        {
            var spline = Spline;
            if (ReferenceEquals(spline, null)) return;
            var depth = DispatchDepth++;
            var crossed = triggers ? Scratch(CrossedScratch, depth) : null;
            var junctions = nodes ? Scratch(JunctionScratch, depth * 2) : null;
            var gathered = nodes ? Scratch(JunctionScratch, depth * 2 + 1) : null;
            try
            {
                var merged = false;
                for (var i = 0; i < events.Count; i++)
                {
                    var kind = events.Kind(i);
                    if (kind == TracerEventKind.Crossing)
                    {
                        var from = events.From(i);
                        var to = events.To(i);
                        if (triggers)
                        {
                            if (merged) merged = false;
                            else if (ContinuesAcrossSeam(ref events, i))
                            {
                                CrossTriggers(spline, from, events.To(i + 1), to >= from, true, crossed);
                                merged = true;
                            }
                            else CrossTriggers(spline, from, to, to >= from, false, crossed);
                        }
                        if (nodes) CollectJunctions(spline, from, to, junctions, gathered);
                    }
                    else if (boundaries)
                    {
                        RaiseBoundary(kind == TracerEventKind.End);
                    }
                }
                if (nodes && junctions.Count > 0) _onNode?.Invoke(this, junctions);
            }
            finally
            {
                if (triggers) crossed.Clear();
                if (nodes)
                {
                    junctions.Clear();
                    gathered.Clear();
                }
                DispatchDepth--;
            }
        }

        static List<T> Scratch<T>(List<List<T>> pool, int index)
        {
            while (pool.Count <= index) pool.Add(new List<T>());
            return pool[index];
        }

        static bool ContinuesAcrossSeam(ref TracerEvents events, int index)
        {
            if (index + 1 >= events.Count || events.Kind(index + 1) != TracerEventKind.Crossing) return false;
            var end = events.To(index);
            var next = events.From(index + 1);
            return (end == 1.0 && next == -TracerEvents.Seam) || (end == 0.0 && next == 1.0 + TracerEvents.Seam);
        }

        void CrossTriggers(SplineContainer spline, double from, double to, bool forward, bool wrapped, List<SplineMarker> crossed)
        {
            spline.CollectTriggers(_triggerGroup, from, to, forward, wrapped, crossed);
            var count = crossed.Count;
            for (var i = 0; i < count && i < crossed.Count; i++) crossed[i].Invoke(this);
        }

        static void CollectJunctions(SplineContainer spline, double from, double to, List<SplineJunction> junctions, List<SplineJunction> gathered)
        {
            spline.GetJunctions(from, to, gathered);
            var count = gathered.Count;
            if (to >= from)
            {
                for (var i = 0; i < count; i++)
                {
                    if (gathered[i].Percent != from) junctions.Add(gathered[i]);
                }
                return;
            }
            for (var i = count - 1; i >= 0; i--)
            {
                if (gathered[i].Percent != from) junctions.Add(gathered[i]);
            }
        }
    }
}
