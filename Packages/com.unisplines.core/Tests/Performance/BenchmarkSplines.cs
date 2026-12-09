using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Unity.Mathematics;
using UnityEngine.Profiling;

namespace UniSplines.Tests.Performance
{
    static class BenchmarkSplines
    {
        public const int Calls = 100000;

        public static float3 PointPosition(int index)
        {
            return new float3(index, math.sin(index * 0.7f) * 3f, math.cos(index * 0.4f) * 2f);
        }

        public static ControlPoint[] Points(int count)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(PointPosition(i));
            return points;
        }

        public static double Median(Action action)
        {
            var times = new double[15];
            action();
            action();
            for (var i = 0; i < times.Length; i++)
            {
                var start = Stopwatch.GetTimestamp();
                action();
                times[i] = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            }
            Array.Sort(times);
            return times[times.Length / 2];
        }

        public static void Report(string name, double value, string unit)
        {
            UnityEngine.Debug.Log($"[perf] {name} {value:F2} {unit}");
        }

        [DllImport("libmonobdwgc-2.0")]
        static extern ulong GC_get_total_bytes();

        static long TotalAllocatedBytes()
        {
            try
            {
                return (long)GC_get_total_bytes();
            }
            catch (Exception exception) when (exception is DllNotFoundException || exception is EntryPointNotFoundException)
            {
                return -1;
            }
        }

        public static void ReportAlloc(string name, Action action, int count)
        {
            action();
            var recorder = Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            recorder.enabled = false;
            var bytes = TotalAllocatedBytes();
            recorder.enabled = true;
            for (var i = 0; i < count; i++) action();
            recorder.enabled = false;
            var after = TotalAllocatedBytes();
            var allocations = recorder.sampleBlockCount;
            recorder.CollectFromAllThreads();
            Report($"{name}-alloc-count", (double)allocations / count, "allocs");
            if (bytes >= 0) Report($"{name}-alloc", (double)(after - bytes) / count, "B");
            else UnityEngine.Debug.Log($"[perf] {name}-alloc unknown B (no Boehm byte counter in this runtime)");
        }
    }
}
