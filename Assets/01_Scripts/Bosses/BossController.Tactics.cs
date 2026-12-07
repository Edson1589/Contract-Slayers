using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [Networked, Capacity(BossTactics.MoveCapacity)] private NetworkArray<int> MoveReadyTicks => default;
        [Networked, Capacity(BossTactics.GroupCount)] private NetworkArray<int> GroupReadyTicks => default;
        [Networked, Capacity(BossTactics.HistoryCapacity)] private NetworkArray<int> MoveHistory => default;
        [Networked, Capacity(BossTactics.HistoryCapacity)] private NetworkArray<int> ComboHistory => default;
        [Networked] private int ActiveMoveIndex { get; set; }
        [Networked] private int PlannedStrikes { get; set; }
        [Networked] private int PreviousComboStrikes { get; set; }
        [Networked] private int ComboPrefix { get; set; }
        [Networked] private int LastMoveTick { get; set; }
        [Networked] private int DecisionSeed { get; set; }
        [Networked] private TickTimer NextDecision { get; set; }
        [Networked] private TickTimer DetourLock { get; set; }
        [Networked] private Vector3 DetourDirection { get; set; }
        [Networked] private int PursuitSide { get; set; }
        [Networked] internal int ApproachStrafe { get; private set; }

        private BossTactics Tactics => definition.Tactics;
        private BossAggression Aggression => Tactics.Aggression(Phase);
        internal float PursuitMoveMultiplier => Aggression.MoveMultiplier;
        internal BossPattern? LinkedFrom => PreviousComboStrikes > 0 && MoveHistory[1] > 0 ?
            Tactics.Moves[MoveHistory[1] - 1].Pattern : null;

        private void ResetTactics()
        {
            MoveReadyTicks.Clear();
            GroupReadyTicks.Clear();
            MoveHistory.Clear();
            ComboHistory.Clear();
            ActiveMoveIndex = -1;
            PlannedStrikes = 1;
            LastMoveTick = 0;
            DecisionSeed = Attempt;
            PursuitSide = 1;
            ApproachStrafe = 0;
            EndCombo();
        }

        private void EndCombo()
        {
            ComboPrefix = PreviousComboStrikes = 0;
            NextDecision = TickTimer.None;
            DetourLock = TickTimer.None;
        }

        private void ApproachAndAttack()
        {
            if (NextDecision.ExpiredOrNotRunning(Runner))
            {
                NextDecision = TickTimer.CreateFromSeconds(Runner, Aggression.DecisionInterval);
                var previous = Target;
                SelectTarget();
                if (Target != previous) DetourLock = TickTimer.None;
                if (LivingTarget())
                {
                    if (Result == AttemptPhase.Preparation) AttemptStartedTick = Runner.Tick.Raw;
                    Result = AttemptPhase.Combat;

                    if (IsBeast && BeastBurst >= Aggression.AttacksBeforeRest)
                    {
                        BeastBurst = 0;
                        Target = null;
                        ClearBeastPhaseRoots();
                        Enter(BossState.BeastExhausted);
                        return;
                    }
                    if (TryStartTacticalMove(false)) return;
                }
            }
            if (!LivingTarget()) { State = BossState.Idle; return; }
            var offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            if (offset.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), definition.TurnSpeed * Runner.DeltaTime);
            float spacing = definition.PreferredDistance * Aggression.SpacingMultiplier;
            bool closing = BossRules.NeedsApproach(offset.magnitude, spacing);
            Vector3 forward = offset.sqrMagnitude > .001f ? offset.normalized : transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward) * PursuitSide;
            var direction = closing ? forward : (side + forward * .15f).normalized;
            float speed = definition.MoveSpeed * Aggression.MoveMultiplier * (closing ? 1 : Tactics.StrafeSpeed);
            State = BossState.Approach;
            MoveWithDetour(direction, speed);
        }

        private void MoveWithDetour(Vector3 direction, float speed)
        {
            var origin = transform.position;
            float stride = speed * Runner.DeltaTime;
            if (stride <= 0 || direction.sqrMagnitude < .001f) return;

            // shortcut: swept local routes fit the current arenas, bake paths if future arenas add concave routes.
            const float preview = 1.45f;
            var planned = direction;
            if (!DetourLock.ExpiredOrNotRunning(Runner) && RouteClearance(origin, DetourDirection, .75f) >= .55f)
                planned = DetourDirection;
            else if (RouteClearance(origin, direction, preview) < preview * .8f)
            {
                var left = Quaternion.Euler(0, -65 * PursuitSide, 0) * direction;
                var right = Quaternion.Euler(0, 65 * PursuitSide, 0) * direction;
                float leftRoom = RouteClearance(origin, left, preview);
                float rightRoom = RouteClearance(origin, right, preview);
                planned = leftRoom + .2f >= rightRoom ? left : right;
                if (Mathf.Max(leftRoom, rightRoom) < .35f) planned = -direction;
                DetourDirection = planned;
                DetourLock = TickTimer.CreateFromSeconds(Runner, .42f);
            }
            var destination = ClipBossDestination(origin + planned * stride);
            if (TryArenaGround(destination, out var ground))
            {
                float lateral = Vector3.Dot(planned, transform.right);
                ApproachStrafe = Mathf.Abs(lateral) > .5f ? (lateral < 0 ? -1 : 1) : 0;
                transform.position = new Vector3(destination.x, ground.y - .025f, destination.z);
            }
        }

        private float RouteClearance(Vector3 origin, Vector3 direction, float length)
        {
            var end = ClipBossDestination(origin + direction * length);
            return TryArenaGround(end, out _) ? Vector3.Distance(origin, end) : 0;
        }

        private BossAttackContext ReadAttackContext(NetworkObject target)
        {
            var offset = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up);
            int standing = 0, grouped = 0;
            bool flanked = false;
            foreach (var player in Runner.ActivePlayers)
            {
                if (!Runner.TryGetPlayerObject(player, out var obj) || !obj.TryGetComponent<HunterController>(out var hunter) || !hunter.IsStanding) continue;
                standing++;
                if ((obj.transform.position - target.transform.position).sqrMagnitude <= 16) grouped++;
                var side = Vector3.ProjectOnPlane(obj.transform.position - transform.position, Vector3.up);
                flanked |= side.sqrMagnitude < 25 && Vector3.Dot(transform.forward, side.normalized) < .15f;
            }
            bool atEdge = RouteClearance(transform.position, transform.right, 1.65f) < 1.1f ||
                RouteClearance(transform.position, -transform.right, 1.65f) < 1.1f;
            return new BossAttackContext(offset.magnitude, Vector3.Angle(transform.forward, offset), Posture / Mathf.Max(1, MaxPosture),
                standing, grouped, !hitbox.AreaHasCover(Runner.GetPhysicsScene(), target.transform.position + Vector3.up),
                flanked, Vector3.Dot(target.transform.forward, -offset.normalized) > .15f, atEdge);
        }

        private bool TryStartTacticalMove(bool linked)
        {
            if (!LivingTarget() || AshVolumeCount > 0 || IsAshGuardian && AshHeat >= Ash.HeatLimit ||
                IsBeast && BeastBurst >= Aggression.AttacksBeforeRest) return false;

            var moves = Tactics.Moves;
            int count = Mathf.Min(moves.Length, MoveReadyTicks.Length);
            if (count == 0) return false;
            var target = Target;
            var context = ReadAttackContext(target);
            var rear = IsBeast && !linked && RearHunter != null && RearHunter.IsValid &&
                Runner.Tick.Raw - RearStartedTick >= CombatRules.Ticks(definition.RearThreatSeconds, Runner.DeltaTime) ? RearHunter : target;
            var rearContext = rear == target ? context : ReadAttackContext(rear);
            var threat = ReadThreats(out int pressure);
            var aggression = Aggression;
            int budget = aggression.PressureBudget(context.Hunters);
            int tick = Runner.Tick.Raw;
            bool enforceRepeat = tick - LastMoveTick < CombatRules.Ticks(Tactics.RepeatWindow, Runner.DeltaTime);
            int usedStrikes = linked ? PreviousComboStrikes + StrikeCount : 0;
            Span<float> scores = stackalloc float[count];
            Span<int> strikes = stackalloc int[count];
            Span<int> recent = stackalloc int[BossTactics.HistoryCapacity];
            Span<int> combos = stackalloc int[BossTactics.HistoryCapacity];
            for (int i = 0; i < recent.Length; i++)
            {
                recent[i] = MoveHistory[i];
                combos[i] = ComboHistory[i];
            }
            int priority = -1;
            for (int i = 0; i < count; i++)
            {
                scores[i] = 0;
                var move = moves[i];
                if (move == null || !CooldownReady(i, tick) || !BossTacticsRules.FitsPressure(budget, pressure, threat, move)) continue;

                var situation = move.Pattern == BossPattern.Tail ? rearContext : context;
                float score = BossTacticsRules.ContextWeight(move, situation, aggression) *
                    BossTacticsRules.HistoryWeight(i, recent, moves, Tactics.MaximumRepeat, enforceRepeat);
                if (score <= 0) continue;
                if (linked)
                {
                    score *= ContinuationWeight(move.Pattern, combos, aggression);
                    if (score <= 0) continue;
                }
                int length = PlanStrikes(move.Pattern, situation, threat, combos);
                int limit = !linked && IsMonolith && move.Pattern == BossPattern.MonolithThrow ?
                    MonolithCombat.MaxThrowVolleys : Tactics.MaximumComboStrikes;
                if (usedStrikes + length > limit) continue;
                strikes[i] = length;
                scores[i] = score * SignatureMoveWeight(move.Pattern);
                if (!linked && IsExecutioner && move.Pattern == BossPattern.CryptSentence && MoveReadyTicks[i] == 0)
                    priority = i;
            }

            for (int retry = 0; retry < count; retry++)
            {
                int index = BossTacticsRules.Pick(scores, TacticalRoll(71 + retry * 131), priority);
                if (index < 0) break;
                var move = moves[index];
                Target = move.Pattern == BossPattern.Tail ? rear : target;
                Quaternion previousRotation = transform.rotation;
                var facing = FlatDirection(transform.position, Target.transform.position);
                if (move.Pattern != BossPattern.Tail && facing != Vector3.zero)
                    transform.rotation = Quaternion.RotateTowards(previousRotation, Quaternion.LookRotation(facing), 22);
                if (!PrepareTacticalMove(move.Pattern))
                {
                    transform.rotation = previousRotation;
                    scores[index] = 0;
                    continue;
                }

                if (linked) PreviousComboStrikes = usedStrikes;
                else EndCombo();
                int key = BossTacticsRules.ComboKey(ComboPrefix, move.Pattern);
                if (linked) PushHistory(ComboHistory, key);
                ComboPrefix = key;
                CommitCooldown(index);
                PushHistory(MoveHistory, index + 1);
                LastMoveTick = tick;
                ActiveMoveIndex = index;
                PlannedStrikes = strikes[index];
                DetourLock = TickTimer.None;
                PursuitSide = TacticalRoll(319) < .5f ? -1 : 1;
                if (IsAshGuardian) { AshRushParried = false; AshStrafeDirection = 0; }
                if (IsBeast) { BeastBurst++; BeastOrbitSign = PursuitSide; }
                BeginSequence(move.Pattern);
                return true;
            }
            Target = target;
            return false;
        }

        private bool CooldownReady(int index, int tick)
        {
            var group = Tactics.Moves[index].Group;
            return tick >= MoveReadyTicks[index] && (group == BossCooldownGroup.None || tick >= GroupReadyTicks[(int)group]);
        }

        private void CommitCooldown(int index)
        {
            var move = Tactics.Moves[index];
            int tick = Runner.Tick.Raw;
            float cooldown = Mathf.Max(.1f, move.Cooldown * Aggression.CooldownMultiplier);
            MoveReadyTicks.Set(index, tick + CombatRules.Ticks(cooldown, Runner.DeltaTime));
            if (move.Group != BossCooldownGroup.None)
                GroupReadyTicks.Set((int)move.Group, tick + CombatRules.Ticks(move.SharedCooldown, Runner.DeltaTime));
        }

        private float ContinuationWeight(BossPattern to, ReadOnlySpan<int> combos, BossAggression aggression)
        {
            foreach (var link in Tactics.Links)
            {
                if (link.From != Pattern || link.To != to) continue;
                float roll = BossTacticsRules.Roll(StartedTick, SequenceNumber, DecisionSeed + (int)to * 601);
                if (roll >= link.Chance * aggression.ComboChance) return 0;
                return link.Weight * BossTacticsRules.ComboNovelty(BossTacticsRules.ComboKey(ComboPrefix, to), combos);
            }
            return 0;
        }

        private int PlanStrikes(BossPattern move, BossAttackContext context, BossThreat threat, ReadOnlySpan<int> combos)
        {
            int maximum = definition.Strikes(move);
            if (maximum < 2 || !definition.VariableStrikes(move)) return maximum;

            float chance = Aggression.ComboChance * BossTacticsRules.ComboNovelty(
                BossTacticsRules.NativeComboKey(move, maximum), combos);
            float roll = TacticalRoll((int)move * 733 + 911);
            switch (move)
            {
                case BossPattern.Combo:
                    if (context.Distance > definition.Combo[0].Range * .93f || roll < Ash.SingleSlashChance) return 1;
                    return context.Distance >= definition.Combo[0].Range * .48f &&
                        TacticalRoll(918) < Ash.DelayedSlashChance * chance ? 3 : 2;
                case BossPattern.BurningRush:
                    var rush = Ash.Move(move);
                    int overhead = Array.FindIndex(Tactics.Moves, entry => entry.Pattern == BossPattern.Overhead);
                    return rush != null && overhead >= 0 && CooldownReady(overhead, Runner.Tick.Raw) &&
                        context.Distance <= rush.Travel + .8f && AshHeat + rush.Heat < Ash.HeatLimit &&
                        roll < Ash.RushLinkChance * chance ? 2 : 1;
                case BossPattern.Charge:
                    return (ActiveCondition == EncounterCondition.ContinuousStalking || roll < chance * Heath.DoubleChargeChance) &&
                        context.Distance <= definition.ChargeDistance && threat == BossThreat.None ? 2 : 1;
                case BossPattern.Leap:
                    return roll < chance * Heath.DoubleLeapChance && threat == BossThreat.None ? 2 : 1;
                case BossPattern.Bite:
                    return roll < chance * Heath.BiteFinisherChance ? 3 : 2;
                case BossPattern.Stomp:
                    return roll < chance ? 2 : 1;
                case BossPattern.MonolithThrow:
                    return MonolithCombat.BatchCount(roll, MonolithCombat.MinThrowVolleys, maximum);
                case BossPattern.CryptStep:
                    return CryptCombat.BatchCount(roll, CryptCombat.MinSteps, maximum);
                default:
                    return maximum;
            }
        }

        private bool ContinueNativeSequence()
        {
            if (!LivingTarget()) return false;
            if (IsExecutioner && Pattern == BossPattern.CryptStep) return PrepareCryptStep(Step + 1);
            if (IsMonolith && Pattern == BossPattern.MonolithThrow)
                return PlanMonolithThrow(Runner.GetPhysicsScene(), BeastArena(), Target.transform.position);
            if (IsAshGuardian && Pattern == BossPattern.BurningRush)
            {
                int index = Array.FindIndex(Tactics.Moves, move => move.Pattern == BossPattern.Overhead);
                if (AshRushParried || index < 0 || !CooldownReady(index, Runner.Tick.Raw) || !CanLinkAshDescent()) return false;
                CommitCooldown(index);
                PushHistory(MoveHistory, index + 1);
                LastMoveTick = Runner.Tick.Raw;
            }
            if (IsBeast)
            {
                var direction = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
                var next = definition.ActionPattern(Pattern, Step + 1);
                if (next is BossPattern.Charge or BossPattern.Leap)
                    return ReadThreats(out _) == BossThreat.None && BeastMotionHasExit(next, direction);
                if (Pattern == BossPattern.Bite && (direction.magnitude > Attack.Range + .65f ||
                    Vector3.Angle(transform.forward, direction) > 65)) return false;
            }
            return true;
        }

        private float SignatureMoveWeight(BossPattern move)
        {
            if (IsSovereign && Phase == 3 && LaterBossRules.IsRoyalChain(move) && (RoyalChainsUsed & RoyalChainFlag(move)) == 0)
                return 3.2f;
            return 1;
        }

        private static int RoyalChainFlag(BossPattern move) => move == BossPattern.RoyalWaveChain ? 1 : 2;

        private bool PrepareTacticalMove(BossPattern move)
        {
            var offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            if (IsAshGuardian) return Ash.Move(move) is AshGuardianMove ash && AshMoveHasEscape(ash);
            if (IsBeast) return (!CreatesBeastHazards(move) || !HasLiveBeastHazards()) &&
                (move != BossPattern.PackCall || CanCallPack()) &&
                (move is not (BossPattern.Charge or BossPattern.Leap) || BeastMotionHasExit(move, offset));
            if (IsMonolith)
                return move switch
                {
                    BossPattern.MonolithThrow => PlanMonolithThrow(Runner.GetPhysicsScene(), BeastArena(), Target.transform.position),
                    BossPattern.MonolithColumns => PlanMonolithColumnBatch(BeastArena(), false) >= MonolithCombat.MinColumns,
                    BossPattern.EarthFracture => PlanMonolithFractures(Runner.GetPhysicsScene(), BeastArena(), transform.position, transform.rotation),
                    BossPattern.LivingFragments => Posture >= MaxPosture * Monolith.FragmentCastThreshold &&
                        Monolith.FragmentPrefab != null && FreeFragmentSlots() > 0,
                    BossPattern.StoneArmor => !StoneArmored && Posture < MaxPosture * .72f,
                    _ => true
                };
            if (IsExecutioner)
                return (!CryptCombat.DescendingChain(move) || HasAshSideExits(Runner.GetPhysicsScene())) && PrepareCryptMove(move);
            if (IsSovereign)
                return CanPrepareRuinMove(move);
            return false;
        }

        private float TacticalRoll(int salt) => BossTacticsRules.Roll(Runner.Tick.Raw, SequenceNumber, DecisionSeed + salt);

        private void RememberNativeCombo()
        {
            if (StrikeCount > 1) PushHistory(ComboHistory, BossTacticsRules.NativeComboKey(Pattern, StrikeCount));
        }

        private static void PushHistory(NetworkArray<int> history, int value)
        {
            for (int i = history.Length - 1; i > 0; i--) history.Set(i, history[i - 1]);
            history.Set(0, value);
        }
    }
}
