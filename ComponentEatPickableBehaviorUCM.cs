using Engine;

namespace Game {
    // Lets the creature also eat a few extra items on top of its normal food: cotton and cooked bird.
    // Must be registered in an .xdb file (see Assets/CamelCottonDatabase.xdb).
    //
    // The game decides what a creature eats from the "FoodFactors" in its entity template, which are keyed
    // by the block's food type. Giving these items a food type would make every animal of that type want
    // them, so this subclass accepts them for the creatures it's registered on only.
    public class ComponentEatPickableBehaviorUCM : ComponentEatPickableBehavior {
        // Add more block indices here to make the creature eat them too.
        public static bool IsExtraFood(int contents)
            => contents == CottonWadBlock.Index
                || contents == CottonBlock.Index
                || contents == CookedBirdBlock.Index;

        public override bool TryAddPickable(Pickable pickable) {
            if (base.TryAddPickable(pickable)) {
                return true;
            }
            if (IsExtraFood(Terrain.ExtractContents(pickable.Value))
                && Vector3.DistanceSquared(pickable.Position, m_componentCreature.ComponentBody.Position) < 256f) {
                m_pickables[pickable] = true;
                return true;
            }
            return false;
        }
    }
}
