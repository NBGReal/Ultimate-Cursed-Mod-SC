using System.Collections.Generic;
using Engine;

namespace Game {
    // Makes clothing invisible on female players (clothes still give armor, warmth, etc.).
    // Must be registered in an .xdb file (see Assets/FemaleClothingDatabase.xdb).
    //
    // How clothing is drawn: ComponentClothing.UpdateRenderTargets paints the player's skin plus
    // every worn inner clothing layer into one texture, and every outer layer into a second texture
    // that the outer clothing model uses. For female players we run that same code while pretending
    // no clothes are worn, so the first texture is just the skin and the second is empty.
    public class ComponentClothingUCM : ComponentClothing {
        public readonly List<int> m_noClothes = [];
        public bool m_hideClothesForRendering;
        public bool m_lastWasFemale;

        public bool IsFemale => m_componentPlayer?.PlayerData?.PlayerClass == PlayerClass.Female;

        // Only returns "nothing" while the textures are being drawn; everything else
        // (protection, insulation, the clothing inventory) still sees the real clothes.
        public override ReadOnlyList<int> GetClothes(ClothingSlot slot)
            => m_hideClothesForRendering ? new ReadOnlyList<int>(m_noClothes) : base.GetClothes(slot);

        public override void UpdateRenderTargets() {
            bool female = IsFemale;
            if (female != m_lastWasFemale) { // class changed: redraw the textures
                m_lastWasFemale = female;
                m_clothedTexturesValid = false;
            }
            m_hideClothesForRendering = female;
            try {
                base.UpdateRenderTargets();
            }
            finally {
                m_hideClothesForRendering = false;
            }
        }
    }
}
