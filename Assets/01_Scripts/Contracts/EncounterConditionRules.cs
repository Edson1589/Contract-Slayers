using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum EncounterCondition { None, NoAid, ProlongedFury, UnstableTerrain, ContinuousStalking }
    public enum FuryStage { None, Active, Exhausted, Finished }

    public struct EncounterFury : INetworkStruct
    {
        public FuryStage Stage;
        public int UntilTick;
        public int PendingThresholds;
        public int StartedThresholds;
        public void ObserveHealth(float health, float maximum, bool secondThreshold)
        {
            if (health <= 0 || maximum <= 0) return;
            int reached = (health <= maximum * .5f ? 1 : 0) | (secondThreshold && health <= maximum * .2f ? 2 : 0);
            PendingThresholds |= reached & ~StartedThresholds;
        }
        public bool TryStartPending(int tick, float delta)
        {
            if (PendingThresholds == 0 || Stage == FuryStage.Active || Stage == FuryStage.Exhausted) return false;
            int next = (PendingThresholds & 1) != 0 ? 1 : 2;
            Stage = FuryStage.None;
            if (!TryStart(tick, delta)) return false;
            StartedThresholds |= next; PendingThresholds &= ~next;
            return true;
        }
        public bool TryStart(int tick, float delta)
        {
            if (Stage != FuryStage.None) return false;
            Stage = FuryStage.Active; UntilTick = tick + CombatRules.Ticks(25, delta); return true;
        }
        public bool Advance(int tick, float delta, float exhaustion)
        {
            if (tick < UntilTick) return false;
            if (Stage == FuryStage.Active)
            { Stage = FuryStage.Exhausted; UntilTick = tick + CombatRules.Ticks(exhaustion, delta); return true; }
            if (Stage == FuryStage.Exhausted) { Stage = FuryStage.Finished; UntilTick = 0; }
            return false;
        }
    }

    public static class EncounterConditionRules
    {
        public static EncounterCondition Legendary(int boss) => boss switch
        { 1 => EncounterCondition.NoAid, 2 => EncounterCondition.ContinuousStalking, 3 or 5 => EncounterCondition.ProlongedFury,
            4 => EncounterCondition.UnstableTerrain, _ => EncounterCondition.None };
        public static bool Compatible(int boss, int difficulty, EncounterCondition condition) => boss >= 1 && boss <= 5 && difficulty >= 0 && difficulty <= 2 &&
            (boss != 1 || difficulty == 0 && condition == EncounterCondition.None) &&
            (difficulty == 2 ? condition == Legendary(boss) :
                condition == EncounterCondition.None || difficulty == 1 && condition >= EncounterCondition.NoAid && condition <= EncounterCondition.UnstableTerrain);
        public static int Coins(int coins, int difficulty, EncounterCondition condition) =>
            difficulty == 1 && condition >= EncounterCondition.NoAid && condition <= EncounterCondition.UnstableTerrain ? coins * 5 / 4 : coins;
        public static float IncomingDamageMultiplier(FuryStage stage) => stage == FuryStage.Active ? .2f : 1;
        public static ActionWindow TerrainWindow(int tick, int start, float delta, float warning, float duration) =>
            tick - start < CombatRules.Ticks(warning, delta) ? ActionWindow.Windup :
            tick - start < CombatRules.Ticks(warning, delta) + CombatRules.Ticks(duration, delta) ? ActionWindow.Active : ActionWindow.Recovery;
        public static string Name(EncounterCondition condition) => condition switch
        {
            EncounterCondition.NoAid => "Caza sin auxilio", EncounterCondition.ProlongedFury => "Furia prolongada",
            EncounterCondition.UnstableTerrain => "Terreno inestable", EncounterCondition.ContinuousStalking => "Acecho continuo", _ => "Ninguna"
        };
        public static string Description(EncounterCondition condition) => condition switch
        {
            EncounterCondition.NoAid => "Sin restauración de vida ni rescates. Cero vida: espectador. Sin cazadores en pie: derrota.",
            EncounterCondition.ProlongedFury => "Al entrar en fase II: furia de 25 s, daño recibido −80%. Después: agotamiento para contraatacar.",
            EncounterCondition.UnstableTerrain => "Sectores alternos: marcas y aviso antes del daño. La cruz central permanece segura.",
            EncounterCondition.ContinuousStalking => "Solo Colmillo Legendario: menor pausa entre cargas y recuperación al final de la cadena.",
            _ => "Reglas habituales. Sin bonificación adicional."
        };
        public static float ChargeRecovery(EncounterCondition condition, BossPattern pattern, int step, int strikes, float recovery) =>
            condition == EncounterCondition.ContinuousStalking && pattern == BossPattern.Charge && step + 1 < strikes ? recovery * .5f : recovery;
        public static bool ValidTerrainPattern(int[] masks)
        {
            if (masks == null || masks.Length < 2) return false;
            int union = 0, intersection = 15;
            foreach (int mask in masks)
            { if (mask <= 0 || mask >= 15) return false; union |= mask; intersection &= mask; }
            return union == 15 && intersection == 0;
        }
        // A four-metre cross stays outside all hazard boxes, including their boundaries.
        public static Vector3 SectorCenter(int sector) => new Vector3((sector % 2 == 0 ? -1 : 1) * 8, .06f, (sector < 2 ? -1 : 1) * 8);
        public static readonly Vector2 SectorSize = new Vector2(12, 12);
    }
}
