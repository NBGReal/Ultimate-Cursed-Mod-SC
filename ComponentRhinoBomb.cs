using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    // Makes a creature (the Rhino) explode when a player gets close.
    // Must be registered in an .xdb file (see Assets/RhinoBombDatabase.xdb).
    public class ComponentRhinoBomb : Component, IUpdateable {
        // Distance to a player that lights the fuse.
        public const float TriggerDistance = 5f;

        // Seconds between "getting close" and the blast.
        public const float FuseTime = 1f;

        // Explosion pressure. NOT a radius: SubsystemExplosions spreads pressure through
        // connected air/blocks. A Large Gunpowder Keg is 2160. By my estimate of the
        // SimulateExplosion formula, ~16000 in open air reaches roughly 20 blocks;
        // solid terrain absorbs pressure, so the real radius is usually smaller.
        // Tune by testing in-game.
        public const float ExplosionPressure = 16000f;

        public ComponentCreature m_componentCreature;
        public SubsystemPlayers m_subsystemPlayers;
        public SubsystemExplosions m_subsystemExplosions;

        public float m_fuse = -1f; // < 0 means not lit
        public bool m_exploded;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap) {
            m_componentCreature = Entity.FindComponent<ComponentCreature>(true);
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);
            m_subsystemExplosions = Project.FindSubsystem<SubsystemExplosions>(true);
        }

        public void Update(float dt) {
            if (m_exploded
                || m_componentCreature.ComponentHealth.Health <= 0f) {
                return;
            }
            Vector3 position = m_componentCreature.ComponentBody.Position;
            if (m_fuse < 0f) {
                foreach (ComponentPlayer player in m_subsystemPlayers.ComponentPlayers) {
                    if (player.ComponentHealth.Health > 0f
                        && Vector3.Distance(player.ComponentBody.Position, position) <= TriggerDistance) {
                        m_fuse = FuseTime;
                        break;
                    }
                }
                return;
            }
            m_fuse -= dt;
            if (m_fuse <= 0f) {
                m_exploded = true;
                Point3 cell = Terrain.ToCell(position);
                m_subsystemExplosions.AddExplosion(cell.X, cell.Y, cell.Z, ExplosionPressure, false, false);
                // Kill the rhino itself (damage is divided by AttackResilience, so use a big number).
                m_componentCreature.ComponentHealth.Injure(1000000f, null, true, "Exploded");
            }
        }
    }
}
