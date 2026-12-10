using UnityEngine;

namespace ContractSlayers
{
    public enum BossState { Idle, Approach, Preparation, Attacking, Recovery, Staggered, PhaseTransition, Dead, Overloaded, BeastExhausted }
    public enum BossPattern { Combo, Thrust, Overhead, Charge, Bite, Tail, Leap, Punch, Sweep, Stomp, DoubleSlam, Execution, FrontalPair, RoyalWaveChain, RoyalAreaChain,
        ChargedThrust, AshCut, AshEruption, BurningRush, AshBlast, BurningTrail,
        Thorns, PackCall, QuillRain, TrappingRoots, PredatorStalk, SavageRend,
        GraniteLine, SectorStomp, MonolithThrow, MonolithColumns, CoreBeam, LivingFragments, EarthFracture,
        StoneArmor, GraniteSweep, StompFracture, CryptLegion, CryptStep, CryptEchoes, CryptSouls, CryptHands,
        CryptSentence, CryptCircle, CryptWave, CryptFeint, CryptReplay, CryptRiposte,
        RuinSweep, RuinPairMagic, RuinSectorPulse, RuinArsenal, RuinRain, RuinFracture,
        RuinFractureChain, RuinGuardians, RuinPillars, RuinVortex, RuinFinale, RuinWave }
    public enum BossFamily { Humanoid, Quadruped, Guardian }
    public enum BossVariant { Standard, Executioner, Sovereign }

    [CreateAssetMenu(menuName = "Contract Slayers/Boss Combat Definition")]
    public sealed class BossCombatDefinition : ScriptableObject
    {
        public BossDefinition Boss;
        public BossFamily Family;
        public BossVariant Variant;
        public BossTactics Tactics = new BossTactics();
        [Header("Ruin Sovereign")]
        public SovereignCombat Sovereign = new SovereignCombat();
        public bool IsAshGuardian => Family == BossFamily.Humanoid && Variant == BossVariant.Standard;
        public bool IsMonolith => Family == BossFamily.Guardian && Variant == BossVariant.Standard;
        public bool IsPhase4B => IsMonolith || Variant == BossVariant.Executioner;
        [Header("Encounter conditions")]
        [Min(.1f)] public float FuryExhaustion = 4;
        [Min(.1f)] public float TerrainWarning = 4;
        [Min(.1f)] public float TerrainDuration = 3;
        public int[] TerrainMasks = { 9, 6, 3, 12 };
        public AttackDefinition TerrainDamage = new AttackDefinition
        { Damage = 20, StaminaCost = 0, PostureContribution = 0, Unblockable = true, IsArea = true };
        [Min(1)] public float DetectionRange = 24;
        [Min(0.1f)] public float MoveSpeed = 2.6f;
        [Min(1)] public float TurnSpeed = 180;
        [Min(0.5f)] public float PreferredDistance = 2.3f;
        [Min(0.1f)] public float RecentDamageMemory = 8f;
        [Min(0)] public float RecentDamageWeight = 4f;
        [Min(0.1f)] public float TransitionDuration = 2.5f;
        [Min(0.1f)] public float PostureBreakDuration = 3;
        [Min(0)] public float HeavyPostureMultiplier = 1;
        [Min(0)] public float ParryPostureMultiplier = 1;
        [Min(1)] public float VulnerableDamageMultiplier = 1.25f;
        public AttackDefinition[] Combo =
        {
            Strike(18, 3.3f, 120, 0.7f, 0.18f, 0.35f),
            Strike(20, 3.3f, 120, 0.5f, 0.18f, 1.15f),
            Strike(24, 3.5f, 130, 1.05f, 0.2f, 1.5f)
        };
        public AttackDefinition Thrust = Strike(26, 4.2f, 30, 0.9f, 0.18f, 1.35f, true);
        public AttackDefinition LegendaryTripleOpener = Strike(18, 3.3f, 120, 1.1f, .18f, .35f);
        public AttackDefinition Overhead = Strike(36, 4.5f, 38, 1.5f, 0.22f, 2.4f, false, true);
        [Min(0.1f)] public float AshWarning = 0.85f;
        [Min(0.1f)] public float AshDuration = 3;
        public Vector2 AshSize = new Vector2(1.5f, 6);
        public AttackDefinition AshDamage = new AttackDefinition
        { Damage = 18, StaminaCost = 0, PostureContribution = 0, Parryable = false, Unblockable = true, IsArea = true };
        [Header("Ash Guardian redesign")]
        public AshGuardianCombat Ash = new AshGuardianCombat();
        [Header("Quadruped")]
        public HeathFangCombat Heath = new HeathFangCombat();
        public AttackDefinition Charge = Strike(30, 2.4f, 110, 1.2f, 0.75f, 1.8f, false, true);
        public AttackDefinition[] Bites =
        {
            Strike(19, 3.5f, 90, 0.8f, 0.16f, 0.35f),
            Strike(23, 3.6f, 100, 0.6f, 0.16f, 1.4f),
            Strike(26, 3.7f, 110, 0.95f, 0.18f, 1.6f)
        };
        public AttackDefinition Tail = Strike(26, 4.2f, 160, 1f, 0.22f, 1.6f);
        public AttackDefinition Leap = new AttackDefinition
        {
            Damage = 34, StaminaCost = 0, PostureContribution = 0, Range = 3.2f, Arc = 360,
            Unblockable = true, Parryable = false, IsArea = true,
            Timing = new ActionTiming { Windup = 1.6f, Active = 0.22f, Recovery = 2f, AllowDodgeCancel = false }
        };
        [Min(1)] public float ChargeDistance = 11;
        [Min(0.5f)] public float ChargeWidth = 2.4f;
        [Min(0.1f)] public float ChargeLinkRecovery = 0.8f;
        [Min(1)] public float LeapDistance = 9;
        [Min(0.1f)] public float LeapFlightSeconds = 0.8f;
        [Min(0.1f)] public float LeapHeight = 3;
        [Min(0.1f)] public float RearThreatSeconds = 2.2f;
        [Min(0.1f)] public float BodyRadius = 0.8f;
        [Min(0)] public float BodyHalfLength = 0.95f;

        [Header("Heavy guardian")]
        public AttackDefinition Punch = Strike(32, 4.6f, 65, 1.5f, .2f, 1.8f);
        public AttackDefinition Sweep = Strike(27, 5.8f, 220, 1.3f, .25f, 1.8f);
        public AttackDefinition Stomp = new AttackDefinition
        {
            Damage = 28, StaminaCost = 0, BlockCost = 60, PostureContribution = 0, Range = 15, Arc = 360,
            Parryable = false, IsArea = true,
            Timing = new ActionTiming { Windup = 1.5f, Active = 1.6f, Recovery = 1.8f, AllowDodgeCancel = false }
        };
        public AttackDefinition DoubleSlam = new AttackDefinition
        {
            Damage = 38, StaminaCost = 0, BlockCost = 50, PostureContribution = 0, Range = 2.5f, Arc = 360,
            Parryable = false, Unblockable = true, IsArea = true,
            Timing = new ActionTiming { Windup = 1.3f, Active = .22f, Recovery = 3, AllowDodgeCancel = false }
        };
        [Min(.1f)] public float WaveStartRadius = 1.2f;
        [Min(.1f)] public float WaveThickness = .65f;
        [Min(.1f)] public float PulseLinkRecovery = .6f;
        public AttackDefinition SecondPulse = new AttackDefinition();
        public Vector2 SlamOffset = new Vector2(2.6f, 3);
        [Min(.1f)] public float SlamLinkRecovery = .6f;
        [Min(1)] public float CoreDamageMultiplier = 1.5f;
        [Range(1, 180)] public float CoreArc = 120;
        [Min(.1f)] public float CoreReach = 4.8f;
        public MonolithCombat Monolith = new MonolithCombat();
        [Header("Later family variants")]
        public CryptCombat Crypt = new CryptCombat();
        [Min(.1f)] public float ExecutionLinkRecovery = .75f;
        public AttackDefinition SecondPunch = Strike(38, 5.2f, 75, 1.05f, .22f, 2f);
        [Min(.1f)] public float PairLinkRecovery = .55f;
        [Min(.1f)] public float RoyalLinkRecovery = .85f;
        [Min(.1f)] public float RoyalCoreRecovery = 4.5f;

        public BossPattern ActionPattern(BossPattern pattern, int step) =>
            IsMonolith ? MonolithCombat.Action(pattern) :
            Variant == BossVariant.Executioner ? CryptCombat.Action(pattern, step) :
            pattern == BossPattern.PredatorStalk && step > 0 ? BossPattern.Leap : LaterBossRules.ActionPattern(pattern, step);
        public AttackDefinition Attack(BossPattern pattern, int step) => pattern switch
        {
            BossPattern.CryptStep => Crypt.StepThrust,
            BossPattern.CryptFeint when step == 0 => Crypt.Feint,
            BossPattern.CryptSentence => Crypt.Sentence,
            BossPattern.CryptLegion or BossPattern.CryptEchoes or BossPattern.CryptSouls or
                BossPattern.CryptHands or BossPattern.CryptCircle => Crypt.Cast,
            _ => FamilyAttack(pattern, step)
        };

        private AttackDefinition FamilyAttack(BossPattern pattern, int step) => IsMonolith && pattern == BossPattern.Stomp && step == 1 ? SecondPulse :
            (pattern == BossPattern.FrontalPair || pattern == BossPattern.RoyalAreaChain) && step == 1 ? SecondPunch : ActionPattern(pattern, step) switch
        {
            BossPattern.Punch => Punch, BossPattern.Sweep => Sweep, BossPattern.Stomp => Stomp, BossPattern.DoubleSlam => DoubleSlam,
            BossPattern.MonolithThrow => Monolith.Throw, BossPattern.MonolithColumns => Monolith.Columns,
            BossPattern.CoreBeam => Monolith.Beam, BossPattern.LivingFragments => Monolith.Fragments,
            BossPattern.EarthFracture => Monolith.Fracture, BossPattern.StoneArmor => Monolith.Armor,
            BossPattern.Charge => Charge, BossPattern.Bite => Family == BossFamily.Quadruped && step == 2 ? Heath.BiteFinisher : Bites[step],
            BossPattern.Tail => Tail, BossPattern.Leap => Leap,
            BossPattern.PackCall => Heath.Cast, BossPattern.Thorns => Heath.Thorns,
            BossPattern.QuillRain => Heath.Quill, BossPattern.TrappingRoots => Heath.Roots,
            BossPattern.PredatorStalk => Heath.Stalk, BossPattern.SavageRend => Heath.Rend[step],
            BossPattern.Combo => Combo[step], BossPattern.Thrust => Thrust, BossPattern.Overhead => Overhead,
            var action => (Variant == BossVariant.Sovereign ? Sovereign.Cast(action) : null) ?? Ash.Move(action)?.Attack ?? Overhead
        };
        public int Strikes(BossPattern pattern)
        {
            if (Variant == BossVariant.Sovereign) return LaterBossRules.Strikes(pattern);
            if (Variant == BossVariant.Executioner)
                return pattern == BossPattern.CryptStep ? CryptCombat.MaxSteps :
                    CryptCombat.DescendingChain(pattern) || pattern == BossPattern.CryptRiposte ? 2 : 1;
            if (Family == BossFamily.Quadruped)
                return pattern switch
                {
                    BossPattern.Bite or BossPattern.SavageRend => 3,
                    BossPattern.Charge => BeastRules.MaximumCharges,
                    BossPattern.Leap => BeastRules.MaximumLeaps,
                    BossPattern.PredatorStalk => BeastRules.MaximumLeaps + 1,
                    _ => 1
                };
            if (IsMonolith) return pattern switch
            {
                BossPattern.MonolithThrow => MonolithCombat.MaxThrowVolleys,
                BossPattern.Punch or BossPattern.Sweep or BossPattern.SectorStomp => MonolithCombat.MaxMeleeStrikes,
                BossPattern.Stomp or BossPattern.DoubleSlam => 2,
                _ => 1
            };
            return pattern == BossPattern.Combo ? 3 : IsAshGuardian && pattern == BossPattern.BurningRush ? AshGuardianCombat.MaxRushCount : 1;
        }

        public bool VariableStrikes(BossPattern pattern) => Variant == BossVariant.Executioner ? pattern == BossPattern.CryptStep :
            IsAshGuardian ? pattern is BossPattern.Combo or BossPattern.BurningRush :
            IsMonolith ? pattern == BossPattern.Stomp || MonolithCombat.MinimumStrikes(pattern) > 1 : Family == BossFamily.Quadruped &&
            pattern is BossPattern.Bite or BossPattern.Charge or BossPattern.Leap or BossPattern.PredatorStalk;

        public ActionTiming StrikeTiming(BossPattern pattern, int step, int phase)
        {
            var attack = Attack(pattern, step);
            var authored = attack.Timing;
            var pace = Tactics.Aggression(phase);
            var action = ActionPattern(pattern, step);
            float warning = pattern switch
            {
                BossPattern.CryptStep => .46f,
                BossPattern.CryptSentence => 1.2f,
                BossPattern.CryptFeint when step == 0 => 1.2f,
                BossPattern.RuinFinale => 1.25f,
                BossPattern.RuinVortex => 1.5f,
                _ => action switch
                {
                    BossPattern.Charge or BossPattern.Leap when Family == BossFamily.Quadruped => .58f,
                    BossPattern.Charge or BossPattern.Leap or BossPattern.BurningTrail => .64f,
                    BossPattern.BurningRush => .55f,
                    BossPattern.MonolithThrow => Monolith.ThrowFlight + .28f,
                    BossPattern.MonolithColumns or BossPattern.RuinRain or BossPattern.RuinFracture => .8f,
                    BossPattern.QuillRain => Heath.QuillFlight + .3f,
                    BossPattern.AshBlast or BossPattern.DoubleSlam or BossPattern.CoreBeam => .72f,
                    _ => attack.Unblockable || attack.IsArea ? .53f : attack.Parryable ? .44f : .34f
                }
            };
            float active = action switch
            {
                BossPattern.CoreBeam => 7.6f,
                BossPattern.Stomp => .78f,
                BossPattern.Charge or BossPattern.BurningTrail => .40f,
                BossPattern.BurningRush => .38f,
                BossPattern.AshCut => .50f,
                BossPattern.RuinArsenal or BossPattern.RuinRain => .75f,
                _ => authored.Active
            };
            return new ActionTiming
            {
                Windup = pace.Accelerate(authored.Windup, warning),
                Active = pace.Accelerate(authored.Active, active),
                Recovery = authored.Recovery,
                AllowDodgeCancel = authored.AllowDodgeCancel,
                DodgeCancelFrom = authored.DodgeCancelFrom
            };
        }

        public bool PreservesRecovery(BossPattern pattern, int step, int count) => step + 1 == count &&
            (IsMonolith && (pattern == BossPattern.GraniteLine || MonolithCombat.Exposes(pattern, step, count)) ||
             Variant == BossVariant.Executioner && (CryptCombat.DescendingChain(pattern) || pattern == BossPattern.CryptSentence) ||
             Variant == BossVariant.Sovereign && (LaterBossRules.IsRoyalChain(pattern) ||
                SovereignCombat.Ultimate(ActionPattern(pattern, step)) || ActionPattern(pattern, step) == BossPattern.DoubleSlam));

        public float StrikeRecovery(BossPattern pattern, int step, int count, int phase)
        {
            float authored = Recovery(pattern, step, count);
            if (PreservesRecovery(pattern, step, count)) return authored;
            float minimum = step + 1 < count ? 0 : pattern == BossPattern.Charge ? .65f : .36f;
            return Mathf.Max(Mathf.Min(authored, minimum), authored * Tactics.Aggression(phase).RecoveryMultiplier);
        }

        public float Recovery(BossPattern pattern, int step, int strikeCount = 0)
        {
            int count = strikeCount > 0 ? strikeCount : Strikes(pattern);
            if (IsAshGuardian) return BossRules.AshRecovery(this, pattern, step, count);
            if (Family == BossFamily.Quadruped) return BeastRules.Recovery(this, pattern, step, count);
            if (Variant == BossVariant.Sovereign) return LaterBossRules.Recovery(this, pattern, step);
            if (IsMonolith)
            {
                if (pattern == BossPattern.MonolithThrow && step + 1 < count) return MonolithCombat.ThrowLinkRecovery;
                if (step + 1 < count && pattern is (BossPattern.Punch or BossPattern.Sweep or BossPattern.SectorStomp))
                    return MonolithCombat.MeleeLinkRecovery;
                if (pattern == BossPattern.GraniteLine) return Mathf.Max(Punch.Timing.Recovery,
                    Monolith.GraniteRock.Timing.Windup + (Monolith.GraniteCount - 1) * Monolith.GraniteInterval + Monolith.GraniteRock.Timing.Active);
                if (pattern == BossPattern.Stomp) return step == 1 ? 1.45f : count == 2 ? 0 : 1.25f;
                if (pattern == BossPattern.DoubleSlam && step == 0 && count > 1) return SlamLinkRecovery;
            }
            if (Variant == BossVariant.Executioner && step == 0 && count > 1 &&
                (CryptCombat.DescendingChain(pattern) || pattern == BossPattern.CryptRiposte)) return ExecutionLinkRecovery;
            if (Variant == BossVariant.Executioner && pattern == BossPattern.CryptStep && step + 1 < count)
                return CryptCombat.StepLinkRecovery;
            return Attack(pattern, step).Timing.Recovery;
        }
        private static AttackDefinition Strike(float damage, float range, float arc, float windup, float active,
            float recovery, bool parryable = false, bool unblockable = false) => new AttackDefinition
        {
            Damage = damage, Range = range, Arc = arc, StaminaCost = 0, BlockCost = 28,
            PostureContribution = 0, Parryable = parryable, Unblockable = unblockable,
            Timing = new ActionTiming { Windup = windup, Active = active, Recovery = recovery, AllowDodgeCancel = false }
        };
    }

    public static class BossRules
    {
        public const float CooperativePostureRearmSeconds = 2f;

        public static float AshRecovery(BossCombatDefinition data, BossPattern pattern, int step, int count) =>
            pattern == BossPattern.Combo && step + 1 < count ? 0 :
            pattern == BossPattern.Combo && count == 1 ? data.Ash.SingleSlashRecovery :
            pattern == BossPattern.BurningRush && step + 1 < count ? data.Ash.RushLinkRecovery :
            data.Attack(pattern, step).Timing.Recovery;
        public static float EffectivePosture(float current, float contribution, float maximum, BossState state) =>
            state == BossState.Staggered || state == BossState.PhaseTransition || state == BossState.Dead ? 0 :
            AddPosture(current, contribution, maximum) - current;
        public static AttemptPhase? Outcome(float bossHealth, bool anyStanding) =>
            bossHealth <= 0 ? AttemptPhase.Victory : !anyStanding ? AttemptPhase.Defeat : null;
        public static int ImpactEndTick(ActionTiming timing, int elapsed, int tick, float delta) => timing != null &&
            CombatRules.Window(timing, elapsed, delta) == ActionWindow.Active ?
            tick + Mathf.Max(0, CombatRules.Ticks(timing.Windup, delta) + CombatRules.Ticks(timing.Active, delta) - elapsed) : tick;
        // Allow one centimeter at arrival instead of requesting movements smaller than float position precision.
        public static bool NeedsApproach(float distance, float stoppingDistance) => distance > stoppingDistance + 0.01f;
        // Lethal damage wins over phase change; phase change wins over a simultaneous posture break.
        public static bool SuspendsSummonActions(BossState state) =>
            state is BossState.PhaseTransition or BossState.Staggered or BossState.Overloaded;

        public static bool ShouldTransition(float health, float maximum, int phase) => health > 0 && health <= maximum * 0.5f && phase == 1;
        public static float AddPosture(float current, float contribution, float maximum) =>
            HunterResourceRules.IsFinite(contribution) && contribution > 0 ? Mathf.Min(maximum, current + contribution) : current;
        public static bool InsideAsh(Vector3 point, Vector3 center, Quaternion rotation, Vector2 size)
        {
            var local = Quaternion.Inverse(rotation) * (point - center);
            return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.z) <= size.y * 0.5f && Mathf.Abs(local.y) <= 2;
        }
    }
}
