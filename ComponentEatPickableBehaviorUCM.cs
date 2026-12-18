using Engine;

namespace Game {
    // Lets the creature also eat cotton (Cotton Wad, and the Cotton block if it's ever dropped as an item).
    // Must be registered in an .xdb file (see Assets/CamelCottonDatabase.xdb).
    //
    // The game decides what a creature eats from the "FoodFactors" in its entity template, which are keyed
    // by the block's food type. Cotton has no food type, and giving it one would make every grass-eating
    // animal want it, so this subclass accepts cotton for the creatures it's registered on only.
    public class ComponentEatPickableBehaviorUCM : ComponentEatPickableBehavior {
        public override bool TryAddPickable(Pickable pickable) {
            if (base.TryAddPickable(pickable)) {
                return true;
            }
            int contents = Terrain.ExtractContents(pickable.Value);
            if ((contents == CottonWadBlock.Index || contents == CottonBlock.Index)
                && Vector3.DistanceSquared(pickable.Position, m_componentCreature.ComponentBody.Position) < 256f) {
                m_pickables[pickable] = true;
                return true;
            }
            return false;
        }
    }
}
