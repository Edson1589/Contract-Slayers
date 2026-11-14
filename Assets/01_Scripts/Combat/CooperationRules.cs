using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum HunterLifeState { Standing, Downed, Spectating }

    public struct HunterCooperation : INetworkStruct
    {
        public HunterLifeState Life;
        public NetworkBool RescueUsed;
        public int DownedUntilTick;

        public void Fall(int participants, int tick, float delta, bool noAid = false)
        {
            if (Life != HunterLifeState.Standing) return;
            Life = participants > 1 && !RescueUsed && !noAid ? HunterLifeState.Downed : HunterLifeState.Spectating;
            DownedUntilTick = Life == HunterLifeState.Downed ? tick + CombatRules.Ticks(CooperationRules.DownedSeconds, delta) : 0;
        }
        public void Expire(int tick)
        {
            if (Life == HunterLifeState.Downed && tick >= DownedUntilTick) { Life = HunterLifeState.Spectating; DownedUntilTick = 0; }
        }
        public bool TryRescue(int tick)
        {
            Expire(tick);
            if (Life != HunterLifeState.Downed || RescueUsed) return false;
            Life = HunterLifeState.Standing; RescueUsed = true; DownedUntilTick = 0;
            return true;
        }
        public void EndAttempt()
        {
            if (Life == HunterLifeState.Downed) Life = HunterLifeState.Spectating;
            DownedUntilTick = 0;
        }
    }

    public struct RecentBossDamage : INetworkStruct
    {
        public float Amount;
        public int Tick;
    }

    public static class CooperationRules
    {
        public const float DownedSeconds = 20;
        public const float RescueSeconds = 3;
        public const float RescueHealthFraction = 0.35f;
        public static float ParticipantScale(int participants) => 1f + 0.7f * (Mathf.Clamp(participants, 1, 4) - 1);
        // Multiply integer tenths first so 165 * 3.10 stays 511.5 instead of 511.49997 before rounding.
        public static float ScaledStat(float value, int participants) =>
            CombatRules.RoundApplied(value * (10 + 7 * (Mathf.Clamp(participants, 1, 4) - 1)) / 10f);
        public static float RescueHealth(float maximum) => CombatRules.RoundApplied(maximum * RescueHealthFraction);
        public static float RecentDamage(float amount, int lastTick, int tick, int memoryTicks) =>
            Mathf.Max(0, amount) * Mathf.Clamp01(1f - (float)Mathf.Max(0, tick - lastTick) / Mathf.Max(1, memoryTicks));
        public static float TargetScore(float distance, float detectionRange, float damage, float baseHealth, float damageWeight) =>
            1f - Mathf.Clamp01(distance / Mathf.Max(0.01f, detectionRange)) + Mathf.Max(0, damageWeight) * damage / Mathf.Max(1, baseHealth);
        public static bool CanChannel(bool standing, bool downed, bool held, bool stationary, bool clearPath, float distance, float range) =>
            standing && downed && held && stationary && clearPath && distance <= range;
        public static bool RescueFinished(int started, int tick, float delta) => tick - started >= CombatRules.Ticks(RescueSeconds, delta);
    }
}
