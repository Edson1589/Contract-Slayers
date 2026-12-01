using UnityEngine;

namespace ContractSlayers
{
    public sealed class GuardianVisuals : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Transform body;
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;
        [SerializeField] private Transform coreCover;
        [SerializeField] private Renderer core;
        [SerializeField] private LineRenderer warning;
        [SerializeField] private LineRenderer innerFront;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip windupCue;
        [SerializeField] private AudioClip waveCue;
        [SerializeField] private AudioClip impactCue;
        [SerializeField] private AudioClip breakCue;
        private MaterialPropertyBlock properties;
        private MonolithMarkers monolithMarkers;
        private SovereignIndicators sovereignIndicators;
        private BossState lastState;
        private int lastTick = -1;
        private int lastAttempt;

        private void Awake()
        {
            TryGetComponent(out monolithMarkers);
            if (boss.IsSovereign) TryGetComponent(out sovereignIndicators);
        }

        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid) return;
            var state = boss.VisualState;
            int elapsed = boss.VisualElapsedTicks;
            var timing = boss.Attack.Timing;
            float seconds = elapsed * boss.Runner.DeltaTime;
            bool exposed = boss.CoreVisuallyExposed || state == BossState.PhaseTransition;
            bool shutterOpen = boss.IsMonolith ? boss.MonolithCoreVisuallyExposed || state == BossState.PhaseTransition : exposed;
            float relax = Mathf.Clamp01((seconds - timing.Windup - timing.Active) / .3f);
            ApplyPose(state, boss.ActionPattern, boss.Step, Mathf.Clamp01(seconds / timing.Windup),
                Mathf.Clamp01((seconds - timing.Windup) / timing.Active), exposed, seconds, shutterOpen,
                boss.PursuitMoveMultiplier, relax);
            DrawWarning(state, boss.Pattern, boss.MotionOrigin, boss.MotionDestination, boss.MotionRotation, elapsed, boss.Runner.DeltaTime, boss.Step);
            if (lastAttempt != boss.Attempt) { lastAttempt = boss.Attempt; lastTick = -1; audioSource.Stop(); }
            if (lastState != state || lastTick != boss.StartedTick)
            {
                var sound = state == BossState.Preparation ? (boss.ActionPattern == BossPattern.Stomp ? waveCue : boss.ActionPattern == BossPattern.DoubleSlam ? breakCue : windupCue) :
                    state == BossState.Attacking ? impactCue : state == BossState.Staggered || state == BossState.PhaseTransition ||
                    state == BossState.Dead || boss.CoreVisuallyExposed ? breakCue : null;
                if (sound != null) audioSource.PlayOneShot(sound);
                lastState = state; lastTick = boss.StartedTick;
            }
        }

        // Presentation samples replicated ticks; the root, defense and damage remain simulation-owned.
        public void ApplyPose(BossState state, BossPattern pattern, int step, float preparation, float impact, bool exposed, float seconds,
            bool? shutterOpen = null, float walkRate = 1, float relax = 1)
        {
            bool preparing = state == BossState.Preparation, attacking = state == BossState.Attacking;
            body.localPosition = new Vector3(0, attacking && pattern == BossPattern.DoubleSlam ? -.4f * impact : 0, 0);
            body.localRotation = state == BossState.Dead ? Quaternion.Euler(65, 0, 0) :
                exposed || state == BossState.Staggered ? Quaternion.Euler(18, 0, 0) :
                attacking && pattern == BossPattern.DoubleSlam ? Quaternion.Euler(50 * impact, (step == 0 ? -35 : 35) * impact, 0) : Quaternion.identity;
            float swing = preparing ? preparation : attacking ? 1 - impact : 0;
            leftArm.localRotation = rightArm.localRotation = Quaternion.identity;
            if (pattern == BossPattern.Punch) rightArm.localRotation = Quaternion.Euler(preparing ? 85 * preparation : attacking ? Mathf.Lerp(85, -80, impact) : 0, 0, 0);
            if (pattern == BossPattern.Sweep) rightArm.localRotation = Quaternion.Euler(0, preparing ? -110 * preparation : attacking ? Mathf.Lerp(-110, 110, impact) : 0, -70 * swing);
            if (pattern == BossPattern.DoubleSlam)
            {
                var pose = Quaternion.Euler(preparing ? 150 * preparation : attacking ? Mathf.Lerp(150, 0, impact) : exposed ? -15 : 0,
                    (step == 0 ? -25 : 25) * swing, 0);
                leftArm.localRotation = rightArm.localRotation = pose;
                if (boss.IsSovereign)
                {
                    leftArm.localRotation = Quaternion.Euler(-30 * swing, 0, -100 * swing);
                    rightArm.localRotation = Quaternion.Euler(-30 * swing, 0, 100 * swing);
                }
            }
            if (boss.IsSovereign && pattern == BossPattern.Punch)
                leftArm.localRotation = rightArm.localRotation = Quaternion.Euler(preparing ? 120 * preparation : attacking ? Mathf.Lerp(120, -30, impact) : 0, 0, 0);
            if (boss.IsSovereign && pattern == BossPattern.Stomp)
            {
                leftArm.localRotation = Quaternion.Euler(0, 0, -55 * swing);
                rightArm.localRotation = Quaternion.Euler(0, 0, 55 * swing);
            }
            bool beam = pattern == BossPattern.CoreBeam;
            bool throwRock = pattern == BossPattern.MonolithThrow;
            bool cast = beam || throwRock || pattern is BossPattern.MonolithColumns or BossPattern.EarthFracture or
                BossPattern.LivingFragments or BossPattern.StoneArmor || boss.IsSovereign && boss.Sovereign.Cast(pattern) != null;
            if (cast && state is (BossState.Preparation or BossState.Attacking or BossState.Recovery))
            {
                float lift = preparing ? Mathf.SmoothStep(0, 1, preparation) : attacking ? 1 : 1 - relax;
                if (beam)
                {
                    body.localRotation = Quaternion.Euler(-12 * lift,
                        (preparing ? -1 : Mathf.Lerp(-1, 1, impact)) * boss.Definition.Monolith.BeamHalfArc * .38f * lift, 0);
                    leftArm.localRotation = Quaternion.Euler(-55 * lift, 20 * lift, -26 * lift);
                    rightArm.localRotation = Quaternion.Euler(-55 * lift, -20 * lift, 26 * lift);
                }
                else if (throwRock)
                {
                    float arm = preparing ? 126 : Mathf.Lerp(126, 35, impact);
                    rightArm.localRotation = Quaternion.Euler(arm * lift, -18 * lift, 27 * lift);
                    leftArm.localRotation = Quaternion.Euler(38 * lift, 0, -18 * lift);
                }
                else
                {
                    float spread = SovereignCombat.Ultimate(pattern) ? 108 : boss.IsSovereign ? 76 : 45;
                    leftArm.localRotation = Quaternion.Euler(-35 * lift, 18 * lift, -spread * lift);
                    rightArm.localRotation = Quaternion.Euler(-35 * lift, -18 * lift, spread * lift);
                }
            }
            float walk = state == BossState.Approach ? Mathf.Sin(seconds * 7 * walkRate) * 18 : 0;
            leftLeg.localRotation = Quaternion.Euler(walk, 0, 0);
            rightLeg.localRotation = Quaternion.Euler(pattern == BossPattern.Stomp && preparing ? -65 * preparation : -walk, 0, 0);
            if (state == BossState.PhaseTransition) leftArm.localRotation = rightArm.localRotation = Quaternion.Euler(90, 0, 0);
            bool channeling = boss.IsSovereign && pattern == BossPattern.Stomp && (preparing || attacking);
            bool showCore = shutterOpen ?? exposed;
            coreCover.localScale = new Vector3(showCore || channeling ? .2f : 1, 1, 1);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", showCore ? new Color(.3f, 1, 1) : channeling ? new Color(1, .85f, .25f) : new Color(.75f, .3f, .08f));
            core.SetPropertyBlock(properties);
        }

        public void DrawWarning(BossState state, BossPattern pattern, Vector3 origin, Vector3 impact, Quaternion rotation, int elapsed, float delta, int step = 0)
        {
            bool visible = state is (BossState.Preparation or BossState.Attacking) &&
                (monolithMarkers == null || !monolithMarkers.HasGroundTelegraphs) &&
                (sovereignIndicators == null || !sovereignIndicators.IsConfigured) &&
                (!boss.IsSovereign || boss.Sovereign.Cast(boss.Definition.ActionPattern(pattern, step)) == null);
            warning.enabled = visible; innerFront.enabled = false;
            if (!visible) return;
            var attack = boss.Definition.Attack(pattern, step);
            var original = pattern;
            bool sector = boss.IsMonolith && pattern == BossPattern.SectorStomp;
            pattern = boss.Definition.ActionPattern(pattern, step);
            if (boss.IsMonolith && pattern is BossPattern.MonolithThrow or BossPattern.MonolithColumns or BossPattern.CoreBeam or
                BossPattern.LivingFragments or BossPattern.EarthFracture or BossPattern.StoneArmor)
            {
                warning.enabled = false;
                return;
            }
            innerFront.enabled = pattern == BossPattern.Stomp && state == BossState.Attacking;
            bool wave = pattern == BossPattern.Stomp, slam = pattern == BossPattern.DoubleSlam;
            Color color = state == BossState.Attacking ? new Color(1, .3f, .08f) : new Color(1, .85f, .25f);
            SetColor(warning, color); SetColor(innerFront, color);
            if (boss.IsSovereign && slam)
            {
                innerFront.enabled = true;
                CollapseSector(warning, origin, rotation, attack.Range, 0);
                CollapseSector(innerFront, origin, rotation, attack.Range, 180);
                return;
            }
            Vector3 center = slam ? impact : origin;
            if (wave || slam)
            {
                float radius = wave && state == BossState.Attacking ? GuardianRules.WaveRadius(boss.Definition, elapsed, delta, step) : attack.Range;
                float arc = !wave ? 360 : sector ? boss.Definition.Monolith.SectorArc :
                    boss.IsSovereign ? boss.SovereignPulseArc(original, step) : 360;
                float outer = radius + (wave && state == BossState.Attacking ? boss.Definition.WaveThickness * .5f : 0);
                if (arc < 360)
                {
                    Sector(warning, center, rotation, outer, arc, state == BossState.Preparation);
                    if (innerFront.enabled) Sector(innerFront, center, rotation, Mathf.Max(0, radius - boss.Definition.WaveThickness * .5f), arc, false);
                }
                else
                {
                    Circle(warning, center, outer);
                    if (innerFront.enabled) Circle(innerFront, center, Mathf.Max(0, radius - boss.Definition.WaveThickness * .5f));
                }
            }
            else
            {
                warning.positionCount = 35; warning.SetPosition(0, center + Vector3.up * .08f);
                for (int i = 0; i <= 32; i++) warning.SetPosition(i + 1, center + rotation * Quaternion.Euler(0, -attack.Arc * .5f + attack.Arc * i / 32, 0) *
                    Vector3.forward * attack.Range + Vector3.up * .08f);
                warning.SetPosition(34, center + Vector3.up * .08f);
            }
        }

        private static void CollapseSector(LineRenderer line, Vector3 origin, Quaternion rotation, float radius, float turn)
        {
            float arc = Mathf.Acos(LaterBossRules.CorridorHalfWidth / radius) * Mathf.Rad2Deg;
            line.positionCount = 34;
            for (int i = 0; i <= 32; i++) line.SetPosition(i, origin + rotation * Quaternion.Euler(0, turn - arc + 2 * arc * i / 32, 0) * Vector3.forward * radius + Vector3.up * .08f);
            line.SetPosition(33, line.GetPosition(0));
        }

        private void SetColor(LineRenderer line, Color color)
        {
            line.startColor = line.endColor = color;
            properties ??= new MaterialPropertyBlock(); properties.SetColor("_BaseColor", color); line.SetPropertyBlock(properties);
        }
        private static void Circle(LineRenderer line, Vector3 center, float radius)
        {
            line.positionCount = 65;
            for (int i = 0; i <= 64; i++) line.SetPosition(i, center + Quaternion.Euler(0, i * 360f / 64, 0) * Vector3.forward * radius + Vector3.up * .08f);
        }

        private static void Sector(LineRenderer line, Vector3 center, Quaternion rotation, float radius, float arc, bool close)
        {
            center += Vector3.up * .08f;
            int offset = close ? 1 : 0;
            line.positionCount = 33 + offset * 2;
            for (int i = 0; i <= 32; i++)
                line.SetPosition(i + offset, center + rotation * Quaternion.Euler(0, Mathf.Lerp(-arc * .5f, arc * .5f, i / 32f), 0) *
                    Vector3.forward * radius);
            if (close) { line.SetPosition(0, center); line.SetPosition(34, center); }
        }
    }
}
