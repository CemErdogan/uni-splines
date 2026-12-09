using System.Collections.Generic;
using UnityEngine;

namespace UniSplines
{
    public sealed partial class SplineContainer
    {
        static readonly List<List<SplineMarker>> TriggerScratch = new List<List<SplineMarker>>();
        static readonly List<double> TravelScratch = new List<double>();
        static int TriggerDepth;

        [SerializeField] List<MarkerGroup> _triggerGroups = new List<MarkerGroup>();

        public int MarkerGroupCount => _triggerGroups.Count;

        public MarkerGroup GetMarkerGroup(int index)
        {
            return (uint)index < (uint)_triggerGroups.Count ? _triggerGroups[index] : null;
        }

        public MarkerGroup AddMarkerGroup(string name)
        {
            var group = new MarkerGroup(name);
            _triggerGroups.Add(group);
            return group;
        }

        public void RemoveMarkerGroup(int index)
        {
            if ((uint)index < (uint)_triggerGroups.Count) _triggerGroups.RemoveAt(index);
        }

        public void CheckTriggers(double start, double end, SplineConsumer consumer = null)
        {
            CheckTriggers(-1, start, end, consumer);
        }

        public void CheckTriggers(int group, double start, double end, SplineConsumer consumer = null)
        {
            CheckTriggers(group, start, end, end >= start ? Direction.Forward : Direction.Backward, false, consumer);
        }

        public void CheckTriggers(double previous, double current, Direction direction, bool wrapped, SplineConsumer consumer = null)
        {
            CheckTriggers(-1, previous, current, direction, wrapped, consumer);
        }

        public void CheckTriggers(int group, double previous, double current, Direction direction, bool wrapped, SplineConsumer consumer = null)
        {
            if (group < -1 || group >= _triggerGroups.Count) return;
            if (TriggerDepth == TriggerScratch.Count) TriggerScratch.Add(new List<SplineMarker>());
            var crossed = TriggerScratch[TriggerDepth++];
            try
            {
                CollectTriggers(group, previous, current, wrapped ? direction != Direction.Backward : current >= previous, wrapped, crossed);
                for (var i = 0; i < crossed.Count; i++) crossed[i].Invoke(consumer);
            }
            finally
            {
                crossed.Clear();
                TriggerDepth--;
            }
        }

        internal void CollectTriggers(int group, double previous, double current, bool forward, bool wrapped, List<SplineMarker> results)
        {
            results.Clear();
            TravelScratch.Clear();
            if (group >= 0)
            {
                if (group < _triggerGroups.Count) Collect(_triggerGroups[group], previous, current, forward, wrapped, results);
            }
            else
            {
                for (var i = 0; i < _triggerGroups.Count; i++) Collect(_triggerGroups[i], previous, current, forward, wrapped, results);
            }
            for (var i = 1; i < results.Count; i++)
            {
                var trigger = results[i];
                var travelled = TravelScratch[i];
                var j = i - 1;
                while (j >= 0 && After(results[j], TravelScratch[j], trigger, travelled, forward))
                {
                    results[j + 1] = results[j];
                    TravelScratch[j + 1] = TravelScratch[j];
                    j--;
                }
                results[j + 1] = trigger;
                TravelScratch[j + 1] = travelled;
            }
            TravelScratch.Clear();
        }

        static bool After(SplineMarker a, double travelledA, SplineMarker b, double travelledB, bool forward)
        {
            if (travelledA != travelledB) return forward ? travelledA > travelledB : travelledA < travelledB;
            return travelledA != a.Position && travelledB == b.Position;
        }

        static void Collect(MarkerGroup group, double previous, double current, bool forward, bool wrapped, List<SplineMarker> results)
        {
            if (group == null || !group.Enabled) return;
            for (var i = 0; i < group.TriggerCount; i++)
            {
                var trigger = group.GetTrigger(i);
                if (!trigger.Check(previous, current, forward, wrapped, out var travelled)) continue;
                results.Add(trigger);
                TravelScratch.Add(travelled);
            }
        }

        public void ResetTriggers()
        {
            for (var i = 0; i < _triggerGroups.Count; i++) _triggerGroups[i].Reset();
        }

        public void ResetTriggers(int group)
        {
            if ((uint)group < (uint)_triggerGroups.Count) _triggerGroups[group].Reset();
        }
    }
}
