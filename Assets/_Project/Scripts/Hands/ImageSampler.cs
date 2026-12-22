using System;
using Unity.Collections;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Fills the models' NHWC float inputs (RGB, 0 to 1) from an RGBA32 camera image whose first row
    // is the top of the image (unless flipRows/flipCols remap raw camera orientation on the fly),
    // with bilinear filtering. Pixels outside the image are black.
    public static class ImageSampler
    {
        const float k_Inv255 = 1f / 255f;

        // The whole image, fitted into the square detector input.
        public static void SampleLetterbox(NativeArray<byte> rgba, int width, int height, Letterbox letterbox, float[] output) =>
            SampleLetterbox(rgba, width, height, letterbox, output, false, false);

        public static void SampleLetterbox(NativeArray<byte> rgba, int width, int height, Letterbox letterbox, float[] output,
            bool flipRows, bool flipCols)
        {
            var invScale = 1f / letterbox.scale;
            var startX = (0.5f - letterbox.offset.x) * invScale;
            var startY = (0.5f - letterbox.offset.y) * invScale;
            SampleGrid(rgba, width, height, startX, startY, invScale, 0f, 0f, invScale,
                letterbox.inputSize, output, flipRows, flipCols);
        }

        // The region, upright, into a size x size input.
        public static void SampleRegion(NativeArray<byte> rgba, int width, int height, HandRegion region, int size, float[] output) =>
            SampleRegion(rgba, width, height, region, size, output, false, false);

        public static void SampleRegion(NativeArray<byte> rgba, int width, int height, HandRegion region, int size, float[] output,
            bool flipRows, bool flipCols)
        {
            var cos = Mathf.Cos(region.rotation);
            var sin = Mathf.Sin(region.rotation);
            var step = region.size / size;
            var half = (0.5f / size - 0.5f) * region.size;
            var startX = region.center.x + (cos - sin) * half;
            var startY = region.center.y + (sin + cos) * half;
            SampleGrid(rgba, width, height, startX, startY, cos * step, sin * step, -sin * step, cos * step,
                size, output, flipRows, flipCols);
        }

        static void SampleGrid(NativeArray<byte> rgba, int width, int height, float startX, float startY,
            float stepXx, float stepXy, float stepYx, float stepYy, int size, float[] output,
            bool flipRows, bool flipCols)
        {
            if (flipRows)
            {
                startY = height - startY;
                stepXy = -stepXy;
                stepYy = -stepYy;
            }
            if (flipCols)
            {
                startX = width - startX;
                stepXx = -stepXx;
                stepYx = -stepYx;
            }

            var src = rgba.AsReadOnlySpan();
            var rowStride = width * 4;
            var maxX = width - 1;
            var maxY = height - 1;
            var i = 0;

            for (var y = 0; y < size; y++)
            {
                var px = startX + stepYx * y - 0.5f;
                var py = startY + stepYy * y - 0.5f;
                for (var x = 0; x < size; x++, px += stepXx, py += stepXy)
                {
                    var x0 = (int)px;
                    if (px < x0)
                        x0--;
                    var y0 = (int)py;
                    if (py < y0)
                        y0--;
                    var tx = px - x0;
                    var ty = py - y0;
                    var itx = 1f - tx;
                    var ity = 1f - ty;

                    if (x0 >= 0 && y0 >= 0 && x0 < maxX && y0 < maxY)
                    {
                        // Interior fast path: all 4 neighbors are guaranteed in bounds.
                        var p0 = y0 * rowStride + x0 * 4;
                        var p1 = p0 + rowStride;
                        var w00 = itx * ity * k_Inv255;
                        var w10 = tx * ity * k_Inv255;
                        var w01 = itx * ty * k_Inv255;
                        var w11 = tx * ty * k_Inv255;
                        output[i] = src[p0] * w00 + src[p0 + 4] * w10 + src[p1] * w01 + src[p1 + 4] * w11;
                        output[i + 1] = src[p0 + 1] * w00 + src[p0 + 5] * w10 + src[p1 + 1] * w01 + src[p1 + 5] * w11;
                        output[i + 2] = src[p0 + 2] * w00 + src[p0 + 6] * w10 + src[p1 + 2] * w01 + src[p1 + 6] * w11;
                        i += 3;
                        continue;
                    }

                    // Boundary path: samples outside the image are black.
                    float r = 0f, g = 0f, b = 0f;
                    var x1 = x0 + 1;
                    var y1 = y0 + 1;
                    if ((uint)y0 < (uint)height)
                    {
                        var rowOffset = y0 * rowStride;
                        if ((uint)x0 < (uint)width)
                        {
                            var w = itx * ity;
                            var p = rowOffset + x0 * 4;
                            r += src[p] * w;
                            g += src[p + 1] * w;
                            b += src[p + 2] * w;
                        }
                        if ((uint)x1 < (uint)width)
                        {
                            var w = tx * ity;
                            var p = rowOffset + x1 * 4;
                            r += src[p] * w;
                            g += src[p + 1] * w;
                            b += src[p + 2] * w;
                        }
                    }
                    if ((uint)y1 < (uint)height)
                    {
                        var rowOffset = y1 * rowStride;
                        if ((uint)x0 < (uint)width)
                        {
                            var w = itx * ty;
                            var p = rowOffset + x0 * 4;
                            r += src[p] * w;
                            g += src[p + 1] * w;
                            b += src[p + 2] * w;
                        }
                        if ((uint)x1 < (uint)width)
                        {
                            var w = tx * ty;
                            var p = rowOffset + x1 * 4;
                            r += src[p] * w;
                            g += src[p + 1] * w;
                            b += src[p + 2] * w;
                        }
                    }
                    output[i] = r * k_Inv255;
                    output[i + 1] = g * k_Inv255;
                    output[i + 2] = b * k_Inv255;
                    i += 3;
                }
            }
        }
    }
}
