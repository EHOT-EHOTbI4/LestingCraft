using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace LestingCraft
{
    // Deterministic, Burst-friendly value-noise + fBm helpers (no managed state).
    public static class MathUtil
    {
        public static uint Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            h = h ^ (h >> 16);
            return h;
        }

        public static uint Hash3(int x, int y, int z, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 1013904223);
            h = (h ^ (h >> 13)) * 1274126177u;
            h = h ^ (h >> 16);
            return h;
        }

        // 2D value noise in [-1,1]
        public static float Value2D(float x, float y, int seed)
        {
            int xi = (int)floor(x);
            int yi = (int)floor(y);
            float xf = x - xi;
            float yf = y - yi;
            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);
            float a = (float)(Hash(xi, yi, seed) >> 1) / 2147483647f;
            float b = (float)(Hash(xi + 1, yi, seed) >> 1) / 2147483647f;
            float c = (float)(Hash(xi, yi + 1, seed) >> 1) / 2147483647f;
            float d = (float)(Hash(xi + 1, yi + 1, seed) >> 1) / 2147483647f;
            return lerp(lerp(a, b, u), lerp(c, d, u), v) * 2f - 1f;
        }

        // 3D value noise in [-1,1]
        public static float Value3D(float x, float y, float z, int seed)
        {
            int xi = (int)floor(x);
            int yi = (int)floor(y);
            int zi = (int)floor(z);
            float xf = x - xi;
            float yf = y - yi;
            float zf = z - zi;
            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);
            float w = zf * zf * (3f - 2f * zf);
            float c000 = (float)(Hash3(xi, yi, zi, seed) >> 1) / 2147483647f;
            float c100 = (float)(Hash3(xi + 1, yi, zi, seed) >> 1) / 2147483647f;
            float c010 = (float)(Hash3(xi, yi + 1, zi, seed) >> 1) / 2147483647f;
            float c110 = (float)(Hash3(xi + 1, yi + 1, zi, seed) >> 1) / 2147483647f;
            float c001 = (float)(Hash3(xi, yi, zi + 1, seed) >> 1) / 2147483647f;
            float c101 = (float)(Hash3(xi + 1, yi, zi + 1, seed) >> 1) / 2147483647f;
            float c011 = (float)(Hash3(xi, yi + 1, zi + 1, seed) >> 1) / 2147483647f;
            float c111 = (float)(Hash3(xi + 1, yi + 1, zi + 1, seed) >> 1) / 2147483647f;
            float x00 = lerp(c000, c100, u);
            float x10 = lerp(c010, c110, u);
            float x01 = lerp(c001, c101, u);
            float x11 = lerp(c011, c111, u);
            float y0 = lerp(x00, x10, v);
            float y1 = lerp(x01, x11, v);
            return lerp(y0, y1, w) * 2f - 1f;
        }

        public static float Fbm2D(float x, float y, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Value2D(x * freq, y * freq, seed + i * 101);
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        public static float Fbm3D(float x, float y, float z, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Value3D(x * freq, y * freq, z * freq, seed + i * 211);
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        // Smooth Hermite interpolation for masks. Unlike a hard threshold this
        // keeps coastlines and biome transitions from becoming square borders.
        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        // Ridged multifractal noise in [0,1]. The sharp ridges are useful for
        // mountain spines; plain fBm alone only makes soft rolling hills.
        public static float Ridged2D(float x, float y, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = Value2D(x * freq, y * freq, seed + i * 131);
                float ridge = 1f - abs(n);
                sum += amp * ridge * ridge;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return sum / norm;
        }
    }
}
