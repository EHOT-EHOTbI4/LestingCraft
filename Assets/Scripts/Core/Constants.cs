namespace LestingCraft
{
    public static class Constants
    {
        public const int ChunkWidth = 16;
        public const int ChunkHeight = 256;
        public const int ChunkDepth = 16;
        public const int SeaLevel = 66;
        // Max chunks loaded around the player (radius). 8 => 17x17 chunks.
        public const int ViewDistance = 6;
        public const int ChunkVoxelCount = ChunkWidth * ChunkHeight * ChunkDepth;
    }
}
