using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace LestingCraft
{
    // Pure cave field shared by every chunk. All inputs are world coordinates,
    // so a cave crossing a chunk boundary has exactly the same shape on both
    // sides. The column cache keeps generation affordable while the vertical
    // noise makes halls, branches and shafts irregular in all three axes.
    public struct CaveColumn
    {
        public float broad;
        public float tunnel;
        public float branch;
        public float shaft;
        public float region;
        public float lake;
        public float warp;
    }

    public static class CaveGenerator
    {
        public static CaveColumn CreateColumn(int wx, int wz, int seed)
        {
            return new CaveColumn
            {
                broad = MathUtil.Fbm2D(wx * 0.009f, wz * 0.009f, seed + 501, 2),
                tunnel = MathUtil.Fbm2D(wx * 0.032f + 300f, wz * 0.032f - 200f, seed + 502, 3),
                branch = MathUtil.Fbm2D(wx * 0.067f - 500f, wz * 0.067f + 400f, seed + 503, 2),
                shaft = MathUtil.Fbm2D(wx * 0.014f + 700f, wz * 0.014f + 800f, seed + 504, 2),
                region = MathUtil.Fbm2D(wx * 0.004f - 900f, wz * 0.004f + 1000f, seed + 505, 2),
                lake = MathUtil.Fbm2D(wx * 0.011f + 1100f, wz * 0.011f - 1200f, seed + 506, 2),
                warp = MathUtil.Fbm2D(wx * 0.021f - 1300f, wz * 0.021f + 1400f, seed + 507, 2)
            };
        }

        static float Vertical(int wx, int y, int wz, int seed) =>
            MathUtil.Value2D(y * 0.11f, (wx - wz) * 0.017f, seed + 508);

        static float TunnelValue(int wx, int y, int wz, int seed, CaveColumn c) =>
            c.tunnel + Vertical(wx, y, wz, seed) * 0.28f + c.warp * 0.18f;

        public static bool IsCaveCarved(int wx, int y, int wz, int surfaceHeight, int seed, CaveColumn c)
        {
            if (y <= 1 || y >= surfaceHeight - 2) return false;
            float vertical = Vertical(wx, y, wz, seed);
            float depth = surfaceHeight - y;
            float broad = c.broad + vertical * 0.12f;
            float tunnel = TunnelValue(wx, y, wz, seed, c);
            float branch = c.branch + vertical * 0.22f;

            // Broad low-frequency voids become halls. Narrow ridged fields
            // become winding passages and branches; neither is a straight tube.
            bool hall = broad > 0.34f && depth > 10f && vertical > -0.65f;
            bool winding = abs(tunnel) < 0.14f && depth > 7f && broad > -0.55f;
            bool branching = abs(branch) < 0.075f && depth > 14f && broad > -0.65f;
            float shaft = c.shaft + vertical * 0.08f;
            bool verticalShaft = abs(shaft) < 0.075f && depth > 12f && y > 8f && broad > -0.45f;
            return hall || winding || branching || verticalShaft;
        }

        static bool IsLake(int y, int surfaceHeight, CaveColumn c)
        {
            int lakeLevel = 13 + (int)floor((c.lake + 1f) * 7f);
            return y < lakeLevel && y < surfaceHeight - 8 && c.lake > 0.18f && c.broad > 0.12f;
        }

        static bool IsColumn(int wx, int y, int wz, int seed, CaveColumn c)
        {
            if (c.broad < 0.25f || abs(TunnelValue(wx, y, wz, seed, c)) < 0.22f) return false;
            float pillar = MathUtil.Value2D(wx * 0.09f + y * 0.03f, wz * 0.09f - y * 0.02f, seed + 509);
            return pillar > 0.62f;
        }

        static bool IsStalactite(int wx, int y, int wz, int surfaceHeight, int seed, CaveColumn c)
        {
            if (MathUtil.Hash3(wx, 0, wz, seed + 510) % 41u != 0u) return false;
            for (int k = 1; k <= 4; k++)
            {
                if (!IsCaveCarved(wx, y + k, wz, surfaceHeight, seed, c)) break;
                if (k == 4) return MathUtil.Value2D(y * 0.3f, wx * 0.2f, seed + 511) > -0.15f;
            }
            return false;
        }

        static bool IsStalagmite(int wx, int y, int wz, int surfaceHeight, int seed, CaveColumn c)
        {
            if (MathUtil.Hash3(wx, 1, wz, seed + 512) % 47u != 0u) return false;
            for (int k = 1; k <= 4; k++)
            {
                if (!IsCaveCarved(wx, y - k, wz, surfaceHeight, seed, c)) break;
                if (k == 4) return MathUtil.Value2D(y * 0.27f, wz * 0.21f, seed + 513) > -0.10f;
            }
            return false;
        }

        static byte RockForRegion(int y, int surfaceHeight, CaveColumn c)
        {
            int depth = surfaceHeight - y;
            if (depth > 110 && c.region > 0.45f) return (byte)BlockType.LavaStone;
            if (depth > 65 && c.region > 0.05f) return (byte)BlockType.DeepStone;
            if (c.lake > 0.55f && depth < 70) return (byte)BlockType.CaveSand;
            if (c.region < -0.55f) return (byte)BlockType.CrystalStone;
            if (depth > 90 && c.region > 0.10f) return (byte)BlockType.Ash;
            if (c.region > 0.42f) return (byte)BlockType.Basalt;
            if (c.region < -0.42f) return (byte)BlockType.Gravel;
            if (c.lake > 0.45f) return (byte)BlockType.MossyStone;
            return (byte)BlockType.Stone;
        }

        static bool IsCaveRock(byte block)
        {
            return block == (byte)BlockType.Stone || block == (byte)BlockType.Basalt ||
                block == (byte)BlockType.Gravel || block == (byte)BlockType.MossyStone ||
                block == (byte)BlockType.Ash || block == (byte)BlockType.DeepStone ||
                block == (byte)BlockType.CaveSand || block == (byte)BlockType.CrystalStone ||
                block == (byte)BlockType.LavaStone;
        }

        public static byte GetBlock(int wx, int y, int wz, int surfaceHeight, int seed,
            CaveColumn column, byte original)
        {
            if (!IsCaveRock(original)) return original;
            if (!IsCaveCarved(wx, y, wz, surfaceHeight, seed, column))
                return RockForRegion(y, surfaceHeight, column);
            if (IsLake(y, surfaceHeight, column)) return (byte)BlockType.Water;
            if (IsColumn(wx, y, wz, seed, column)) return RockForRegion(y, surfaceHeight, column);
            if (IsStalactite(wx, y, wz, surfaceHeight, seed, column) ||
                IsStalagmite(wx, y, wz, surfaceHeight, seed, column))
                return RockForRegion(y, surfaceHeight, column);
            return (byte)BlockType.Air;
        }
    }
}
