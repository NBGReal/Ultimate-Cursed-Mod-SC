using Engine;

namespace Game {
    // Mining a Diamond Ore block has a 10% chance to drop dirt instead of diamond chunks.
    // Must be registered in an .xdb file (see Assets/DiamondDirtDatabase.xdb).
    public class SubsystemDiamondDirtBehavior : SubsystemBlockBehavior {
        // Chance (0..1) that one mined ore block gives dirt instead of its diamond chunks.
        public const float DirtChance = 0.2f;

        // One ore block can produce several drops, and each drop calls OnItemHarvested separately.
        // Roll once per ore block so it's either all diamonds or all dirt, never a mix.
        public Random m_random = new();
        public bool m_rolled;
        public bool m_giveDirt;

        // SubsystemTerrain.DestroyCell calls OnItemHarvested on the behaviors of the DROPPED item's block
        // (the Diamond Chunk), not of the block being mined. So we must handle the chunk to receive
        // that call, and the ore to receive OnBlockRemoved (used to reset the roll).
        public override int[] HandledBlocks => [DiamondOreBlock.Index, DiamondChunkBlock.Index];

        public override void OnItemHarvested(int x, int y, int z, int blockValue, ref BlockDropValue dropValue, ref int newBlockValue) {
            // blockValue is the block that was mined. Only react to Diamond Ore, and only to its
            // diamond chunks (the experience orbs it drops are left alone).
            if (Terrain.ExtractContents(blockValue) != DiamondOreBlock.Index
                || Terrain.ExtractContents(dropValue.Value) != DiamondChunkBlock.Index) {
                return;
            }
            if (!m_rolled) {
                m_rolled = true;
                m_giveDirt = m_random.Bool(DirtChance);
            }
            if (m_giveDirt) {
                dropValue.Value = Terrain.MakeBlockValue(DirtBlock.Index);
            }
        }

        // Called after the mined block's drops have been handled; get ready for the next ore block.
        public override void OnBlockRemoved(int value, int newValue, int x, int y, int z) {
            m_rolled = false;
            m_giveDirt = false;
        }
    }
}
