using System;
using ContractSlayers;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class CombatRuleChecks
    {
        public static void Run(CombatDefinition data)
        {
            const float dt = 0.01f;
            var light = new ActionTiming { Windup = 0.22f, Active = 0.12f, Recovery = 0.35f };
            int active = CombatRules.Ticks(light.Windup, dt);
            int recovery = active + CombatRules.Ticks(light.Active, dt);
            Check(CombatRules.Window(light, active - 1, dt) == ActionWindow.Windup, "Attack became active too early.");
            Check(CombatRules.Window(light, active, dt) == ActionWindow.Active && CombatRules.Window(light, recovery, dt) == ActionWindow.Recovery, "Attack phase boundary is incorrect.");
            Check(!CombatRules.CanChain(HunterAction.Light1, light, active, dt, data.ComboWindowFrom, data.ComboWindowTo), "Combo cannot queue during impact.");
            int middleRecovery = recovery + CombatRules.Ticks(light.Recovery * 0.6f, dt);
            Check(CombatRules.CanChain(HunterAction.Light1, light, middleRecovery, dt, data.ComboWindowFrom, data.ComboWindowTo), "Combo recovery window is unavailable.");
            Check(!CombatRules.CanChain(HunterAction.Light3, light, middleRecovery, dt, data.ComboWindowFrom, data.ComboWindowTo), "A fourth combo strike must not queue.");
            Check(CombatRules.CanDodgeCancel(HunterAction.Light1, light, middleRecovery, dt), "Explicit late recovery dodge was rejected.");
            Check(!CombatRules.CanDodgeCancel(HunterAction.Light1, light, active, dt), "Attack impact cannot be dodge-cancelled.");
            Check(!CombatRules.CanDodgeCancel(HunterAction.Heavy, data.HeavyAttack.Timing, CombatRules.Ticks(data.HeavyAttack.Timing.Windup, dt), dt), "Heavy impact must remain committed.");
            Check(!CombatRules.CanDodgeCancel(HunterAction.Heal, data.Heal, 999, dt), "Healing must not allow free dodge cancellation.");
            Check(CombatRules.Ticks(data.Dodge.Active, dt) == 25 && CombatRules.Ticks(data.ParryWindow, dt) == 15, "Defense windows use the wrong simulation duration.");
            Check(CombatRules.InArc(Vector3.forward, Vector3.forward, data.BlockArc) && !CombatRules.InArc(Vector3.forward, Vector3.back, data.BlockArc), "Defense must remain frontal.");
            Check(!CombatRules.CanReceive(true, true, CombatTeam.Hunters, CombatTeam.Hunters, 100) &&
                !CombatRules.CanReceive(false, true, CombatTeam.Enemies, CombatTeam.Hunters, 100), "Friendly or unauthoritative damage was accepted.");
            var parry = new AttackDefinition { Damage = 20, BlockCost = 35, Parryable = true };
            var normal = new AttackDefinition { Damage = 20, BlockCost = 35, Parryable = false };
            Check(Resolve(data, parry, true, true, true, true, 100).Outcome == DamageOutcome.Evaded, "Dodge must avoid the hit.");
            Check(Resolve(data, parry, false, true, true, true, 100).Outcome == DamageOutcome.Parried, "Valid frontal parry was rejected.");
            Check(Resolve(data, parry, false, true, false, true, 100).Damage == parry.Damage, "Rear attacks bypass defense.");
            var blocked = Resolve(data, normal, false, true, true, true, 100);
            Check(blocked.Outcome == DamageOutcome.Blocked && Mathf.Approximately(blocked.Damage, normal.Damage * data.BlockDamageMultiplier) && blocked.StaminaCost == normal.BlockCost, "A normal non-parryable hit must block, not parry.");
            Check(Resolve(data, data.TestUnblockable, false, true, true, true, 100).Outcome == DamageOutcome.Hit, "Unblockable attack was defended.");
            var area = new AttackDefinition { IsArea = true, Parryable = true };
            Check(Resolve(data, area, false, true, true, true, 100).Outcome != DamageOutcome.Parried, "Area attacks must never be parried.");
            var broken = Resolve(data, normal, false, true, true, false, 30);
            Check(broken.Outcome == DamageOutcome.GuardBroken && broken.StaminaCost == 30 && broken.Damage == 20, "Insufficient block balance must break guard without overspending.");
            Check(Resolve(data, normal, false, true, true, false, 35).Outcome == DamageOutcome.GuardBroken, "Exact depletion must break guard.");
            float stamina = 11;
            Check(!HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[0].StaminaCost) && stamina == 11, "Rejected action must not spend resources.");
            Check(Mathf.Min(100, 80 + 100 * data.HealingFraction) == 100, "Healing must clamp to maximum.");
        }

        private static HitResolution Resolve(CombatDefinition data, AttackDefinition attack, bool invulnerable, bool block, bool frontal, bool parry, float stamina) =>
            CombatRules.ResolveDefense(attack, invulnerable, block, frontal, parry, stamina, data.BlockDamageMultiplier, data.ParryPostureContribution);
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
