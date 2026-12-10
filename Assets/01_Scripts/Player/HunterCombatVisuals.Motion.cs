using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterCombatVisuals
    {
        private const float DashWakeSpacing = .54f;
        private const int DashWakeLimit = 4;
        private Vector3 previousTravel, previousBladeBase, previousBladeTip, dashWakePosition;
        private Vector2 footLevels, footMotion;
        private bool grounded, trackingBlade;
        private float stride, airbornePeak, nextGroundAccent, nextCritical, nextStamina, nextSlow, nextPull;
        private int sceneryStamp = int.MinValue, dashWakes;
        private Collider lastSurfaceCollider;
        private HunterVfxSurface lastSurface;

        private void DrawMovement(HunterAction action, bool reset)
        {
            Vector3 position = transform.position;
            bool onGround = hunter.VisualGrounded;
            var travel = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up);
            var direction = travel.sqrMagnitude > .0001f ? travel.normalized : hunter.VisualDodgeDirection;
            if (direction.sqrMagnitude < .001f) direction = transform.forward;
            if (action == HunterAction.Dodge) DrawDash(position, direction, reset);
            if (reset) return;

            if (!onGround)
            {
                airbornePeak = grounded ? Mathf.Max(previousPosition.y, position.y) : Mathf.Max(position.y, airbornePeak);
                stride = 0;
            }
            else if (!grounded && airbornePeak - position.y > .24f && Ground(position, out var landing))
            {
                PlaySound(HunterSound.Land, landing.point, .68f, 57);
                PlaySound(HunterAudio.Step(SurfaceAt(landing.collider)), landing.point, .35f, 97, .88f);
                GroundBurst(landing, -direction, 1.35f, true);
                nextGroundAccent = now + .20f;
            }

            float distance = travel.magnitude;
            float speed = distance / Mathf.Max(.005f, Time.unscaledDeltaTime);
            var velocity = direction * speed;
            var levels = FootLevels(position);
            var verticalMotion = levels - footLevels;
            if (onGround && (action is HunterAction.Ready or HunterAction.Block) && speed < 14)
            {
                float oldSpeed = previousTravel.magnitude;
                bool quickTurn = speed > 3 && oldSpeed > 3 && Vector3.Dot(velocity, previousTravel) < .45f * speed * oldSpeed;
                bool skid = quickTurn || (speed < 1.2f && oldSpeed > 4.4f);
                bool launch = speed > 4.2f && oldSpeed < 1.2f;
                if (now >= nextGroundAccent && (skid || launch) && Ground(position, out var skidHit))
                {
                    if (skid) PlaySound(HunterSound.Skid, skidHit.point, .53f, 87);
                    else PlayFootAudio(skidHit, true);
                    GroundBurst(skidHit, skid ? -previousTravel.normalized : -direction, .95f, skid);
                    nextGroundAccent = now + .23f;
                    stride = 0;
                }
                stride += speed > 1.4f ? distance : 0;
                bool sprint = hunter.IsSprinting;
                bool leftPlant = FootPlanted(footLevels.x, footMotion.x, verticalMotion.x);
                bool rightPlant = FootPlanted(footLevels.y, footMotion.y, verticalMotion.y);
                bool plant = (leftPlant || rightPlant) && stride >= .38f;
                if (now >= nextGroundAccent && speed > 1.4f && (plant || stride >= (sprint ? 1.14f : .98f)))
                {
                    stride = 0;
                    var foot = leftPlant != rightPlant ? leftPlant ? leftFoot : rightFoot :
                        levels.x < levels.y ? leftFoot : rightFoot;
                    if (Ground(foot.position, out var step) && foot.position.y - step.point.y < .28f)
                    {
                        PlayFootAudio(step, sprint);
                        GroundBurst(step, -direction, sprint ? .79f : .49f, false);
                        if (hunter.EquippedTechnique == HunterTechnique.Zarpazo)
                            effects.Burst(HunterVfxCue.WindGust, step.point + step.normal * .034f,
                                GroundFacing(direction, step.normal), now, .64f, .52f * MotionGain());
                        nextGroundAccent = now + (sprint ? .12f : .16f);
                    }
                    else stride = .65f;
                }
            }
            else if (action != HunterAction.Ready) stride = 0;

            footLevels = levels;
            footMotion = verticalMotion;
            previousTravel = velocity;
            grounded = onGround;
        }

        private void DrawDash(Vector3 position, Vector3 direction, bool reset)
        {
            int stamp = hunter.VisualActionStamp;
            if (stamp > lastDodge)
            {
                lastDodge = stamp;
                dashWakePosition = reset ? position : previousPosition;
                dashWakes = 0;
                PlaySound(HunterSound.Dash, position + Vector3.up * .55f, .73f, 43);
                if (hunter.HeathAmulet) PlaySound(HunterSound.Technique, hunter.AimPoint, .33f, 60, 1.12f);
                DashFlame(dashWakePosition, direction, true);
                if (hunter.HeathAmulet)
                    effects.Burst(HunterVfxCue.HeathAmulet, hunter.AimPoint, Facing(direction), now, .65f, MotionGain());
            }

            if (reset || reduced || hunter.VisualWindow != ActionWindow.Active)
            {
                dashWakePosition = position;
                return;
            }

            Vector3 offset = position - dashWakePosition;
            float distance = Vector3.ProjectOnPlane(offset, Vector3.up).magnitude;
            int samples = DashWakeSamples(distance, dashWakes);
            if (samples == 0) return;
            Vector3 step = offset * (DashWakeSpacing / distance);
            for (int i = 0; i < samples; i++)
            {
                dashWakePosition += step;
                DashFlame(dashWakePosition, direction, false);
            }
            dashWakes += samples;
        }

        public static int DashWakeSamples(float distance, int emitted) =>
            Mathf.Clamp(Mathf.FloorToInt(distance / DashWakeSpacing), 0, Mathf.Max(0, DashWakeLimit - emitted));

        private void DashFlame(Vector3 position, Vector3 direction, bool takeoff)
        {
            bool onGround = Ground(position, out var hit);
            Vector3 point = onGround ? hit.point + hit.normal * .06f : position + Vector3.up * .21f;
            Vector3 normal = onGround ? hit.normal : Vector3.up;
            if (onGround || takeoff)
                effects.Burst(takeoff ? HunterVfxCue.Evade : HunterVfxCue.DashWake, point,
                    GroundFacing(direction, normal), now, reduced ? .82f : 1, MotionGain());
            if (onGround && takeoff) GroundBurst(hit, -direction, 1.15f, true);
            Spray(HunterVfxParticle.Spark, point + normal * .09f, -direction * 3.0f + normal * .85f,
                takeoff ? Gold : WarmSpark, takeoff ? 9 : 4, 1.20f, takeoff ? .070f : .052f, .23f);
            if (!reduced)
                Spray(HunterVfxParticle.Dust, point, -direction * .68f + normal * .55f, CinderSmoke,
                    takeoff ? 3 : 1, .36f, takeoff ? .34f : .22f, .29f);
        }

        private void DrawSceneryContact(bool track, bool active, int stamp, bool heavy)
        {
            if (!track) { trackingBlade = false; return; }
            var root = bladeBase.position;
            var tip = bladeTip.position;
            if (active && stamp > sceneryStamp)
            {
                var physics = hunter.Runner.GetPhysicsScene();
                if (trackingBlade && (tip - previousBladeTip).sqrMagnitude <= 2.25f)
                {
                    for (int i = 2; i > 0 && stamp > sceneryStamp; i--)
                    {
                        float span = i * .48f;
                        CheckScenery(physics, Vector3.Lerp(previousBladeBase, previousBladeTip, span),
                            Vector3.Lerp(root, tip, span), stamp, heavy);
                    }
                }
                if (stamp > sceneryStamp) CheckScenery(physics, root, tip, stamp, heavy);
            }
            previousBladeBase = root;
            previousBladeTip = tip;
            trackingBlade = true;
        }

        private void CheckScenery(PhysicsScene physics, Vector3 from, Vector3 to, int stamp, bool heavy)
        {
            var offset = to - from;
            float distance = offset.magnitude;
            if (distance < .018f || !physics.Raycast(from, offset / distance, out var hit, distance, 5, QueryTriggerInteraction.Ignore) ||
                !EncounterObstacle.BlocksPath(hit.collider)) return;
            sceneryStamp = stamp;
            var point = hit.point + hit.normal * .028f;
            var material = SurfaceAt(hit.collider);
            var surface = effects.Look(material);
            float force = heavy ? 1.18f : .75f;
            PlaySound(HunterAudio.Contact(material), point, .45f * force, 78, heavy ? .91f : 1.05f);
            if (surface.Particle == HunterVfxParticle.Spark || heavy)
                effects.Burst(HunterVfxCue.Contact, point, Facing(hit.normal), now, .55f * force, .75f * MotionGain());
            Spray(surface.Particle, point, hit.normal * 2.1f + Vector3.up, surface.Fleck,
                heavy ? 9 : 5, 2 * force, .076f, .25f);
            if (surface.Dust.a > 0)
                Spray(HunterVfxParticle.Dust, point, hit.normal * .55f, surface.Dust, heavy ? 4 : 2, .56f, .29f * force, .36f);
            if (heavy || surface.Particle == HunterVfxParticle.Spark)
                Spray(HunterVfxParticle.Mote, point, hit.normal * .86f + Vector3.up * .62f,
                    WarmSpark, heavy ? 5 : 2, .87f, .054f, .23f);
        }

        private bool Ground(Vector3 foot, out RaycastHit hit) =>
            hunter.Runner.GetPhysicsScene().Raycast(foot + Vector3.up * .24f, Vector3.down, out hit, .83f, 5,
                QueryTriggerInteraction.Ignore) && hit.normal.y > .44f && EncounterObstacle.BlocksPath(hit.collider);

        private void GroundBurst(RaycastHit hit, Vector3 direction, float force, bool fragments)
        {
            var surface = effects.Look(SurfaceAt(hit.collider));
            var point = hit.point + hit.normal * .028f;
            var dust = surface.Dust;
            if (dust.a > 0)
            {
                dust = hunter.VisualArena switch
                {
                    "Crypt" => Color.Lerp(dust, new Color(.29f, .38f, .33f, dust.a), .32f),
                    "RuinThrone" => Color.Lerp(dust, new Color(.44f, .39f, .55f, dust.a), .33f),
                    _ => dust
                };
                Spray(HunterVfxParticle.Dust, point, direction * (.68f * force) + hit.normal * .45f, dust,
                    force > 1 ? 5 : force > .7f ? 3 : 2, .47f * force, .27f * force, .33f);
            }
            if (fragments || dust.a == 0)
                Spray(surface.Particle, point, direction * (1.25f * force) + hit.normal, surface.Fleck,
                    fragments ? 4 : 2, .95f * force, .045f * force, .21f);
            if (fragments && !reduced)
                Spray(HunterVfxParticle.Mote, point, direction * .9f + hit.normal * .58f,
                    WarmSpark, 3, .7f, .043f, .19f);
        }

        private HunterVfxSurface SurfaceAt(Collider collider)
        {
            if (collider == lastSurfaceCollider) return lastSurface;
            lastSurfaceCollider = collider;
            var material = collider.sharedMaterial;
            var label = material != null ? material.name : collider.name;
            lastSurface = SurfaceFrom(label, hunter.VisualArena);
            return lastSurface;
        }

        public static HunterVfxSurface SurfaceFrom(string label, string arena)
        {
            bool Has(string token) => label.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
            if (Has("Iron") || Has("Metal") || Has("Grate") || Has("Chain")) return HunterVfxSurface.Metal;
            if (Has("Wood") || Has("Timber") || Has("Plank") || Has("Root") || Has("Log")) return HunterVfxSurface.Wood;
            if (Has("Grass") || Has("Meadow")) return HunterVfxSurface.Grass;
            if (Has("Dirt") || Has("Mud") || Has("Soil") || Has("Earth")) return HunterVfxSurface.Earth;
            if (Has("Flagstone") || Has("Stone") || Has("Rock") || Has("Brick")) return HunterVfxSurface.Stone;
            if (Has("Ash") || Has("Cinder")) return HunterVfxSurface.Ash;
            return arena switch { "Heath" => HunterVfxSurface.Grass, "AshGuardianArena" => HunterVfxSurface.Ash, _ => HunterVfxSurface.Stone };
        }

        private static Quaternion GroundFacing(Vector3 direction, Vector3 normal)
        {
            direction = Vector3.ProjectOnPlane(direction, normal);
            if (direction.sqrMagnitude < .0001f) direction = Vector3.ProjectOnPlane(Vector3.forward, normal);
            return Quaternion.LookRotation(direction, normal);
        }

        private Vector2 FootLevels(Vector3 position) => new Vector2(leftFoot.position.y - position.y, rightFoot.position.y - position.y);

        private static bool FootPlanted(float level, float priorMotion, float motion) =>
            level < .18f && priorMotion < -.004f && motion >= -.001f;

        private void ResetMovement(Vector3 position)
        {
            lastSurfaceCollider = null;
            grounded = hunter.VisualGrounded;
            airbornePeak = position.y;
            stride = 0;
            nextGroundAccent = nextCritical = nextStamina = nextSlow = nextPull = now;
            previousTravel = Vector3.zero;
            dashWakePosition = position;
            dashWakes = DashWakeLimit;
            footLevels = FootLevels(position);
            footMotion = Vector2.zero;
            trackingBlade = false;
        }

        private void DrawVitals()
        {
            var position = transform.position;
            if (hunter.Health <= hunter.MaxHealth * .24f && now >= nextCritical)
            {
                nextCritical = now + (reduced ? 2f : 1.35f);
                Vector3 point = hunter.AimPoint - Vector3.up * .18f;
                effects.Burst(HunterVfxCue.Critical, point, Facing(transform.forward), now, .80f, MotionGain(), follow: true);
                if (!reduced)
                    Spray(HunterVfxParticle.Mote, point, Vector3.up * .58f, WarmSpark, 2, .50f, .040f, .21f);
            }
            if (hunter.Stamina <= hunter.MaxStamina * .09f && now >= nextStamina)
            {
                nextStamina = now + 1.1f;
                effects.Burst(HunterVfxCue.Exhausted, position + Vector3.up * .06f, transform.rotation, now, .65f, MotionGain());
            }
            bool slowed = hunter.VisualMovementSlowRemaining > 0;
            if (slowed && !slowSound)
                PlaySound(HunterSound.Release, position, .29f, 73, .89f);
            slowSound = slowed;
            if (slowed && now >= nextSlow)
            {
                nextSlow = now + .7f;
                bool roots = hunter.VisualArena == "Heath";
                var point = position + Vector3.up * .055f;
                if (!roots) effects.Burst(HunterVfxCue.Slowed, point, transform.rotation, now, .68f, MotionGain());
                Spray(roots ? HunterVfxParticle.Chip : HunterVfxParticle.Mote, point, Vector3.up * .48f,
                    roots ? new Color(.55f, .62f, .35f) : new Color(.58f, .65f, .94f), 4, .52f, .059f, .29f);
            }
            var pull = hunter.VisualEncounterPull;
            bool pulled = pull.sqrMagnitude > .25f;
            if (pulled && !pullSound)
                PlaySound(HunterSound.Dash, position, .33f, 80, .74f);
            pullSound = pulled;
            if (pulled && now >= nextPull)
            {
                nextPull = now + .42f;
                var point = position + Vector3.up * .065f;
                effects.Burst(HunterVfxCue.WindGust, point, GroundFacing(pull, Vector3.up), now, .68f, .48f * MotionGain());
                Spray(HunterVfxParticle.Mote, point, pull * .65f, new Color(.67f, .53f, .92f), 4, .75f, .06f, .28f);
            }
        }

        private void DrawRescue()
        {
            if (hunter.IsRescuing)
            {
                float progress = hunter.RescueProgress;
                var point = hunter.RescueTarget.transform.position + Vector3.up * .061f;
                if (!rescueSound) PlaySound(HunterSound.Rescue, point, .60f, 53);
                effects.Hold(HunterVfxLoop.Rescue, HunterVfxCue.Rescue, point, Quaternion.identity,
                    1 - .28f * progress, (.34f + .46f * progress) * MotionGain());
            }
            else effects.Hide(HunterVfxLoop.Rescue);
            rescueSound = hunter.IsRescuing;
        }

        private void PlayLifeChange(HunterLifeState life)
        {
            var point = transform.position + Vector3.up * .055f;
            bool revived = life == HunterLifeState.Standing;
            PlaySound(revived ? HunterSound.Return : HunterSound.Downed, point, .83f, 25);
            effects.Burst(revived ? HunterVfxCue.Revived : HunterVfxCue.Fall, point,
                transform.rotation, now, 1, MotionGain());
            Spray(revived ? HunterVfxParticle.Mote : HunterVfxParticle.Dust, point, Vector3.up * (revived ? 1.7f : .3f),
                revived ? Healing : CinderSmoke, revived ? 11 : 7, 1.2f,
                revived ? .075f : .26f, .44f);
            Spray(HunterVfxParticle.Mote, point + Vector3.up * .25f,
                Vector3.up * (revived ? 1.6f : .7f), revived ? Gold : WarmSpark, revived ? 6 : 3, .88f, .057f, .28f);
        }
    }
}
