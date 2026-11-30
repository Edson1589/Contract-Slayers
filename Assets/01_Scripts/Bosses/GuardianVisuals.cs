using TMPro;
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
        [SerializeField] private TMP_Text cue;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip windupCue;
        [SerializeField] private AudioClip waveCue;
        [SerializeField] private AudioClip impactCue;
        [SerializeField] private AudioClip breakCue;
        private MaterialPropertyBlock properties;
        private MonolithMarkers monolithMarkers;
        private BossState lastState;
        private int lastTick = -1;
        private int lastAttempt;

        public static string Cue(BossState state, BossPattern pattern, int step, int count)
        {
            if (state == BossState.PhaseTransition) return "FASE II · DOS ONDAS · NÚCLEO";
            if (state == BossState.Staggered) return "POSTURA ROTA · ¡CASTIGA!";
            if (state == BossState.Dead) return "CENTINELA DERROTADO";
            if (GuardianRules.CoreOpen(state, pattern, step, count)) return "[<>] NÚCLEO ABIERTO · CONTRAATACA";
            if (state == BossState.Recovery) return step + 1 < count ? "PAUSA · PREPARA EL SIGUIENTE IMPACTO" : "RECUPERACIÓN · CONTRAATACA";
            if (state == BossState.Attacking) return pattern == BossPattern.Stomp ? $"[O] ONDA {step + 1}/{count} · ATRAVIESA EL FRENTE" : "¡IMPACTO!";
            if (state != BossState.Preparation) return "";
            return pattern switch
            {
                BossPattern.Punch => "[V] PUÑETAZO LENTO · SAL DEL FRENTE",
                BossPattern.Sweep => "[—] BARRIDO AMPLIO · REPOSICIÓNATE",
                BossPattern.Stomp => $"[O] PISOTÓN {step + 1}/{count} · ESQUIVA LA ONDA",
                BossPattern.DoubleSlam => $"[X] DOBLE MARTILLO {step + 1}/{count} · IMBLOQUEABLE",
                _ => ""
            };
        }

        public static string SovereignCue(BossState state, BossPattern sequence, int step, int phase = 2)
        {
            if (state == BossState.PhaseTransition) return phase == 3 ? "FASE III · DOS CADENAS · BUSCA LA APERTURA" : "FASE II · BARRIDO / PULSO / COLAPSO";
            if (state == BossState.Dead) return "SOBERANO DERROTADO";
            if (state == BossState.Staggered) return "POSTURA ROTA · ¡CASTIGA!";
            bool chain = LaterBossRules.IsRoyalChain(sequence);
            int count = LaterBossRules.Strikes(sequence);
            if (chain && state == BossState.Recovery && step == count - 1) return "[<>] NÚCLEO REAL ABIERTO · CONTRAATACA";
            if (state == BossState.Recovery) return step + 1 < count ? $"PAUSA {step + 1}/{count} · AÚN NO TERMINA" : "RECUPERACIÓN · CONTRAATACA";
            if (state != BossState.Preparation && state != BossState.Attacking) return "";
            var action = LaterBossRules.ActionPattern(sequence, step);
            string name = action == BossPattern.Stomp ? "[O] PULSO · IMBLOQUEABLE" : action == BossPattern.DoubleSlam ? "[X] COLAPSO · CORREDOR LATERAL" :
                action == BossPattern.Punch ? (step == 1 ? "[!] SEGUNDO IMPACTO · IMBLOQUEABLE" : "[V] IMPACTO FRONTAL") : "[—] BARRIDO DE TRONO";
            return $"{name} {step + 1}/{count}" + (state == BossState.Attacking ? " · ¡IMPACTO!" : chain ? " · RESERVA UNA ESQUIVA" : " · PREPÁRATE");
        }

        private void Awake() => TryGetComponent(out monolithMarkers);

        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid) return;
            var state = boss.VisualState;
            int elapsed = boss.VisualElapsedTicks;
            var timing = boss.Attack.Timing;
            float seconds = elapsed * boss.Runner.DeltaTime;
            bool exposed = boss.CoreVisuallyExposed || state == BossState.PhaseTransition;
            bool shutterOpen = boss.IsMonolith ? boss.MonolithCoreVisuallyExposed || state == BossState.PhaseTransition : exposed;
            ApplyPose(state, boss.ActionPattern, boss.Step, Mathf.Clamp01(seconds / timing.Windup),
                Mathf.Clamp01((seconds - timing.Windup) / timing.Active), exposed, seconds, shutterOpen);
            DrawWarning(state, boss.Pattern, boss.MotionOrigin, boss.MotionDestination, boss.MotionRotation, elapsed, boss.Runner.DeltaTime, boss.Step);
            cue.text = boss.Cue;
            if (Camera.main != null) cue.transform.rotation = Camera.main.transform.rotation;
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
            bool? shutterOpen = null)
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
            float walk = state == BossState.Approach ? Mathf.Sin(seconds * 7) * 18 : 0;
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
                (monolithMarkers == null || !monolithMarkers.HasGroundTelegraphs);
            warning.enabled = visible; innerFront.enabled = false;
            if (!visible) return;
            var attack = boss.Definition.Attack(pattern, step);
            bool sector = boss.IsMonolith && (pattern is BossPattern.SectorStomp or BossPattern.StompFracture);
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
                float arc = wave && sector ? boss.Definition.Monolith.SectorArc : 360;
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
