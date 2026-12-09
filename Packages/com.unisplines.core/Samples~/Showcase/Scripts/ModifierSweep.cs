using System;
using UnityEngine;

namespace UniSplines.Samples.Showcase
{
    public sealed class ModifierSweep : SplineConsumer
    {
        [SerializeField] SplineConsumer[] _targets = Array.Empty<SplineConsumer>();
        [SerializeField] float _speed = 0.1f;

        public float Travelled { get; private set; }

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        protected override void Run()
        {
            if (!Application.isPlaying) return;
            var step = _speed * Time.deltaTime;
            Travelled += step;
            for (var i = 0; i < _targets.Length; i++)
            {
                var target = _targets[i];
                var sizes = target.SizeModifier.Keys;
                for (var k = 0; k < sizes.Length; k++) Shift(ref sizes[k].Region, step);
                target.SizeModifier.SetDirty();
                var offsets = target.OffsetModifier.Keys;
                for (var k = 0; k < offsets.Length; k++) Shift(ref offsets[k].Region, step);
                target.OffsetModifier.SetDirty();
                var colors = target.ColorModifier.Keys;
                for (var k = 0; k < colors.Length; k++) Shift(ref colors[k].Region, step);
                target.ColorModifier.SetDirty();
                var rotations = target.RotationModifier.Keys;
                for (var k = 0; k < rotations.Length; k++) Shift(ref rotations[k].Region, step);
                target.RotationModifier.SetDirty();
            }
        }

        static void Shift(ref ModifierRegion region, double step)
        {
            region.Start = Wrap(region.Start + step);
            region.End = Wrap(region.End + step);
        }

        static double Wrap(double percent)
        {
            return percent - Math.Floor(percent);
        }
    }
}
