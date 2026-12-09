using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class PreviewPixels
    {
        static readonly Color32 Background = new Color32(32, 32, 32, 255);
        static readonly Color32 Curve = new Color32(255, 170, 40, 255);

        public static void Grayscale(NativeArray<float> values, int width, int depth, int size, Color32[] pixels)
        {
            var step = Step(width, depth, size);
            var outWidth = Downsampled(width, step);
            var outDepth = Downsampled(depth, step);
            for (var z = 0; z < outDepth; z++)
            {
                for (var x = 0; x < outWidth; x++)
                {
                    var value = (byte)(math.saturate(values[z * step * width + x * step]) * 255f + 0.5f);
                    pixels[z * outWidth + x] = new Color32(value, value, value, 255);
                }
            }
        }

        public static void Profile(ReadOnlySpan<float> weights, int height, Color32[] pixels)
        {
            var width = weights.Length;
            for (var i = 0; i < width * height; i++) pixels[i] = Background;
            for (var x = 0; x < width; x++)
            {
                var y = (int)math.round(math.saturate(weights[x]) * (height - 1));
                pixels[y * width + x] = Curve;
            }
        }

        public static int Step(int width, int depth, int size)
        {
            var largest = math.max(width, depth);
            return largest <= size ? 1 : (largest + size - 1) / size;
        }

        public static int Downsampled(int count, int step)
        {
            return (count + step - 1) / step;
        }
    }
}
