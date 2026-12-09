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
        [Networked] private int LinkedPattern { get; set; }
        [Networked] private int DecisionSeed { get; set; }
        [Networked] private TickTimer NextDecision { get; set; }
        [Networked] private TickTimer DetourLock { get; set; }
        [Networked] private Vector3 DetourDirection { get; set; }
        [Networked] private int PursuitSide { get; set; }
        [Networked] internal int ApproachStrafe { get; private set; }

        private BossTactics Tactics => definition.Tactics;
        private BossAggression Aggression => Tactics.Aggression(Phase);
        internal float PursuitMoveMultiplier => Aggression.MoveMultiplier;
        internal BossPattern? LinkedFrom => LinkedPattern > 0 ? (BossPattern)(LinkedPattern - 1) : null;

        private void ResetTactics()
        {
            MoveReadyTicks.Clear();
            GroupReadyTicks.Clear();
            MoveHistory.Clear();
            ComboHistory.Clear();
            ActiveMoveIndex = -1;
            PlannedStrikes = 1;
            DecisionSeed = Attempt;
            PursuitSide = 1;
            ApproachStrafe = 0;
            EndCombo();
        }

        private void EndCombo()
        {
            LinkedPattern = 0;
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
                    if (Result == AttemptPhase.Preparation)
                    {
                        AttemptStartedTick = Runner.Tick.Raw;
                        Result = AttemptPhase.Combat;
                        ScheduleArenaHazards();
                    }
                    if (TryStartTacticalMove(false)) return;
                }
            }
            if (!LivingTarget()) { State = BossState.Idle; return; }
            var offset = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
            if (offset.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset),
                    definition.TurnSpeed * Aggression.MoveMultiplier * Runner.DeltaTime);
            float spacing = definition.PreferredDistance * Aggression.SpacingMultiplier;
            bool closing = BossRules.NeedsApproach(offset.magnitude, spacing);
            Vector3 forward = offset.sqrMagnitude > .001f ? offset.normalized : transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward) * PursuitSide;
            var direction = closing ? forward : (side + forward * .15f).normalized;
            float strafeSpeed = IsAshGuardian ? Ash.StrafeSpeed : definition.MoveSpeed * Tactics.StrafeSpeed;
            float speed = (closing ? definition.MoveSpeed : strafeSpeed) * Aggression.MoveMultiplier;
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
                if (Mathf.Max(leftRoom, rightRoom) < .35f)
                {
                    var retreat = -direction;
                    if (RouteClearance(origin, retreat, preview) > Mathf.Max(leftRoom, rightRoom)) planned = retreat;
                }
                DetourDirection = planned;
                DetourLock = TickTimer.CreateFromSeconds(Runner, .42f);
            }
            var destination = ClipBossDestination(origin + planned * stride);
            if ((destination - origin).sqrMagnitude > .000001f && TryArenaGround(destination, out var ground))
            {
                float lateral = Vector3.Dot(planned, transform.right);
                ApproachStrafe = Mathf.Abs(lateral) > .5f ? (lateral < 0 ? -1 : 1) : 0;
                transform.position = new Vector3(destination.x, ground.y - .025f, destination.z);
            }
            else ApproachStrafe = 0;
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
            if (!LivingTarget() || AshVolumeCount > 0 || IsAshGuardian && AshHeat >= Ash.HeatLimit) return false;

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
            Span<float> scores = stackalloc float[count];
            Span<int> recent = stackalloc int[BossTactics.HistoryCapacity];
            Span<int> combos = stackalloc int[BossTactics.HistoryCapacity];
            for (int i = 0; i < recent.Length; i++)
            {
                recent[i] = MoveHistory[i];
                combos[i] = ComboHistory[i];
            }
            for (int i = 0; i < count; i++)
            {
                scores[i] = 0;
                var move = moves[i];
                if (move == null || !CooldownReady(i, tick)) continue;
                bool fits = IsBeast ? BeastRules.FitsPressure(budget, pressure, threat, move) :
                    IsExecutioner ? CryptCombat.FitsPressure(budget, pressure, threat, move) :
                    BossTacticsRules.FitsPressure(budget, pressure, threat, move);
                if (!fits) continue;

                var situation = move.Pattern == BossPattern.Tail ? rearContext : context;
                float score = BossTacticsRules.ContextWeight(move, situation, aggression) *
                    BossTacticsRules.HistoryWeight(i, recent, moves);
                if (score <= 0) continue;
                if (linked)
                {
                    score *= ContinuationWeight(move.Pattern, combos, aggression);
                    if (score <= 0) continue;
                }
                float signature = IsExecutioner ? CryptCombat.FeaturedWeight(move.Pattern, MoveReadyTicks[i], tick, Runner.DeltaTime) :
                    SignatureMoveWeight(move.Pattern);
                scores[i] = score * signature;
            }

            for (int retry = 0; retry < count; retry++)
            {
                int index = BossTacticsRules.Pick(scores, TacticalRoll(71 + retry * 131));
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

                if (linked)
                {
                    LinkedPattern = (int)Pattern + 1;
                    PushHistory(ComboHistory, BossTacticsRules.ComboKey(LinkedPattern, move.Pattern));
                }
                else EndCombo();
                PlannedStrikes = PlanStrikes(move.Pattern, Target == rear ? rearContext : context, combos);
                CommitCooldown(index);
                PushHistory(MoveHistory, index + 1);
                ActiveMoveIndex = index;
                DetourLock = TickTimer.None;
                PursuitSide = TacticalRoll(319) < .5f ? -1 : 1;
                if (IsAshGuardian) AshRushParried = false;
                if (IsBeast) BeastOrbitSign = PursuitSide;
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
            float cooldown = move.CooldownSeconds(Aggression);
            MoveReadyTicks.Set(index, tick + CombatRules.Ticks(cooldown, Runner.DeltaTime));
            if (move.Group != BossCooldownGroup.None)
                GroupReadyTicks.Set((int)move.Group, tick + CombatRules.Ticks(move.SharedCooldown * Aggression.CooldownMultiplier, Runner.DeltaTime));
        }

        private float ContinuationWeight(BossPattern to, ReadOnlySpan<int> combos, BossAggression aggression)
        {
            foreach (var link in Tactics.Links)
            {
                if (link.From != Pattern || link.To != to) continue;
                float roll = BossTacticsRules.Roll(StartedTick, SequenceNumber, DecisionSeed + (int)to * 601);
                if (roll >= link.Chance * aggression.ComboChance) return 0;
                return link.Weight * BossTacticsRules.ComboNovelty(BossTacticsRules.ComboKey((int)Pattern + 1, to), combos);
            }
            return 0;
        }

        private int PlanStrikes(BossPattern move, BossAttackContext context, ReadOnlySpan<int> combos)
        {
            int maximum = definition.Strikes(move);
            if (maximum < 2 || !definition.VariableStrikes(move)) return maximum;

            float chance = Aggression.ComboChance * BossTacticsRules.ComboNovelty(
                BossTacticsRules.NativeComboKey(move, maximum), combos);
            float roll = TacticalRoll((int)move * 733 + 911);
            switch (move)
            {
                case BossPattern.Combo:
                    if (context.Distance > definition.Combo[0].Range * .93f || roll < Ash.SingleSlashChance * (1.5f - chance)) return 1;
                    return context.Distance >= definition.Combo[0].Range * .48f &&
                        TacticalRoll(918) < Ash.DelayedSlashChance * chance ? 3 : 2;
                case BossPattern.BurningRush:
                    return AshGuardianCombat.BatchCount(roll, AshGuardianCombat.MinRushCount, maximum);
                case BossPattern.Charge:
                    return BeastRules.BatchCount(roll, BeastRules.MinimumCharges, maximum);
                case BossPattern.Leap:
                    return BeastRules.BatchCount(roll, BeastRules.MinimumLeaps, maximum);
                case BossPattern.PredatorStalk:
                    return BeastRules.BatchCount(roll, BeastRules.MinimumLeaps + 1, maximum);
                case BossPattern.Bite:
                    return roll < chance * Heath.BiteFinisherChance ? 3 : 2;
                case BossPattern.Stomp:
                    return roll < chance ? 2 : 1;
                case BossPattern.Punch:
                case BossPattern.Sweep:
                case BossPattern.SectorStomp:
                case BossPattern.MonolithThrow:
                    return MonolithCombat.BatchCount(roll, MonolithCombat.MinimumStrikes(move), maximum);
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
                return !AshRushParried && PlanAshRush(Runner.GetPhysicsScene(), BeastArena(), Ash.Move(Pattern), Target.transform.position);
            if (IsBeast)
            {
                var direction = Vector3.ProjectOnPlane(Target.transform.position - transform.position, Vector3.up);
                var next = definition.ActionPattern(Pattern, Step + 1);
                if (next is BossPattern.Charge or BossPattern.Leap)
                    return !HasLiveBeastHazards() && !HasLiveBeastPhaseRoots() &&
                        (ReadThreats(out _) & (BossThreat.Area | BossThreat.Projectile)) == 0 &&
                        PlanBeastMotion(next, direction, linked: true);
                if (Pattern == BossPattern.Bite && (direction.magnitude > Attack.Range + .65f ||
                    Vector3.Angle(transform.forward, direction) > definition.Attack(Pattern, Step + 1).Arc * .5f + 10)) return false;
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
            if (IsBeast) return (!(CreatesBeastHazards(move) || move == BossPattern.PredatorStalk) || !HasLiveBeastHazards()) &&
                (move != BossPattern.PackCall || CanCallPack()) &&
                (move is not (BossPattern.Charge or BossPattern.Leap or BossPattern.PredatorStalk) ||
                    PlanBeastMotion(move, offset, linked: false));
            if (IsMonolith)
                return move switch
                {
                    BossPattern.MonolithThrow => PlanMonolithThrow(Runner.GetPhysicsScene(), BeastArena(), Target.transform.position),
                    BossPattern.MonolithColumns => MonolithColumnCount == 0 &&
                        PlanMonolithColumnBatch(BeastArena(), false) >= MonolithCombat.MinColumns,
                    BossPattern.EarthFracture => PlanMonolithFractures(Runner.GetPhysicsScene(), BeastArena(), transform.position, transform.rotation),
                    BossPattern.GraniteLine => PlanMonolithGranite(Runner.GetPhysicsScene(), BeastArena(), transform.position, transform.rotation),
                    BossPattern.LivingFragments => Posture >= MaxPosture * Monolith.FragmentCastThreshold &&
                        CanCallMonolithFragments(),
                    BossPattern.StoneArmor => !StoneArmored && Posture < MaxPosture * .72f,
                    _ => true
                };
            if (IsExecutioner)
                return PrepareCryptMove(move);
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
