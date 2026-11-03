using UnityEngine;
using TMPro;

namespace ContractSlayers
{
    public sealed class BossVisuals : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Transform body;
        [SerializeField] private Transform weaponPivot;
        [SerializeField] private Renderer crest;
        [SerializeField] private LineRenderer attackLine;
        [SerializeField] private LineRenderer ashLine;
        [SerializeField] private Transform ashSurface;
        [SerializeField] private TMP_Text cue;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip normalCue;
        [SerializeField] private AudioClip thrustCue;
        [SerializeField] private AudioClip heavyCue;
        [SerializeField] private AudioClip impactCue;
        [SerializeField] private AudioClip breakCue;
        private MaterialPropertyBlock properties;
        private BossState lastState;
        private int lastTick = -1;
        private int lastAttempt;

        public static string Cue(BossState state, BossPattern pattern, int step, int phase, int strikeCount = 0)
        {
            if (state == BossState.Staggered) return "POSTURA ROTA · ¡CASTIGA!";
            if (state == BossState.PhaseTransition) return "FASE II · DESPERTAR DE CENIZA";
            if (state == BossState.Dead) return "GUARDIÁN DERROTADO";
            if (state == BossState.Recovery) return "RECUPERACIÓN · CONTRAATACA";
            if (state == BossState.Attacking) return "¡IMPACTO!";
            if (state != BossState.Preparation) return "";
            return pattern == BossPattern.Thrust ? "[P] ESTOCADA · PARRY / ESQUIVA LATERAL" :
                pattern == BossPattern.Overhead ? "[X] VERTICAL · IMBLOQUEABLE · ESQUIVA" :
                $"TAJOS {step + 1}/{(strikeCount > 0 ? strikeCount : phase == 1 ? 2 : 3)}" + (step == 2 ? " · ESPERA..." : " · BLOQUEA / ESQUIVA");
        }

        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid) return;
            var state = boss.VisualState;
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            var timing = boss.Attack.Timing;
            float preparation = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, timing.Windup));
            float impact = Mathf.Clamp01((elapsed - timing.Windup) / Mathf.Max(0.01f, timing.Active));
            ApplyPose(state, boss.Pattern, boss.Step, preparation, impact);
            cue.text = boss.Cue;
            if (Camera.main != null) cue.transform.rotation = Camera.main.transform.rotation;
            Color color = state == BossState.Staggered ? Color.white : state == BossState.Recovery ? new Color(0.45f, 0.9f, 0.5f) :
                boss.Pattern == BossPattern.Thrust ? Color.cyan : boss.Pattern == BossPattern.Overhead ? new Color(1, 0.3f, 0.1f) : new Color(1, 0.8f, 0.3f);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", boss.Phase == 2 ? new Color(1, 0.3f, 0.08f) : new Color(0.9f, 0.65f, 0.2f));
            crest.SetPropertyBlock(properties);
            attackLine.enabled = boss.InSequence && state != BossState.Recovery;
            if (attackLine.enabled) DrawAttack(color);
            DrawAsh();
            if (lastAttempt != boss.Attempt) { audioSource.Stop(); lastTick = -1; lastAttempt = boss.Attempt; }
            if (lastState != state || lastTick != boss.StartedTick)
            {
                AudioClip sound = state == BossState.Preparation ? (boss.Pattern == BossPattern.Thrust ? thrustCue :
                    boss.Pattern == BossPattern.Overhead ? heavyCue : normalCue) : state == BossState.Attacking ? impactCue :
                    state == BossState.Staggered || state == BossState.PhaseTransition || state == BossState.Dead ? breakCue : null;
                if (sound != null) audioSource.PlayOneShot(sound);
                lastState = state;
                lastTick = boss.StartedTick;
            }
        }

        // Cosmetic pose preview is also used in edit mode; it never writes the network root or resolves damage.
        public void ApplyPose(BossState state, BossPattern pattern, int step, float preparation, float impact)
        {
            body.localPosition = state == BossState.Dead ? new Vector3(0, -0.65f, 0) : Vector3.zero;
            body.localRotation = state == BossState.Dead ? Quaternion.Euler(65, 0, 0) :
                state == BossState.Staggered ? Quaternion.Euler(25, 0, 0) :
                state == BossState.PhaseTransition ? Quaternion.Euler(-18, 0, 0) : Quaternion.identity;
            var rest = new Vector3(20, 0, -15);
            if (state == BossState.Preparation || state == BossState.Attacking || state == BossState.Recovery)
            {
                var windup = pattern == BossPattern.Overhead ? new Vector3(-25, 0, 15) :
                    pattern == BossPattern.Thrust ? new Vector3(65, 0, -5) : new Vector3(0, step == 1 ? 100 : -100, -65);
                var end = pattern == BossPattern.Overhead ? new Vector3(110, 0, 0) :
                    pattern == BossPattern.Thrust ? new Vector3(95, 0, 0) : new Vector3(0, step == 1 ? -100 : 100, -65);
                rest = state == BossState.Preparation ? Vector3.Lerp(rest, windup, preparation) :
                    state == BossState.Attacking ? Vector3.Lerp(windup, end, impact) : Vector3.Lerp(end, rest, 0.7f);
            }
            weaponPivot.localRotation = Quaternion.Euler(rest);
        }

        private void DrawAttack(Color color)
        {
            float range = boss.Attack.Range;
            if (boss.Pattern == BossPattern.Combo)
            {
                attackLine.positionCount = 19;
                attackLine.SetPosition(0, Vector3.up * 0.06f);
                for (int i = 0; i <= 16; i++)
                    attackLine.SetPosition(i + 1, Quaternion.Euler(0, -boss.Attack.Arc * 0.5f + boss.Attack.Arc * i / 16, 0) * Vector3.forward * range + Vector3.up * 0.06f);
                attackLine.SetPosition(18, Vector3.up * 0.06f);
            }
            else
            {
                float halfWidth = Mathf.Tan(boss.Attack.Arc * 0.5f * Mathf.Deg2Rad) * range;
                attackLine.positionCount = 5;
                attackLine.SetPositions(new[] { new Vector3(0, 0.06f, 0), new Vector3(-halfWidth, 0.06f, range),
                    new Vector3(0, 0.06f, range + 0.25f), new Vector3(halfWidth, 0.06f, range), new Vector3(0, 0.06f, 0) });
            }
            attackLine.startColor = attackLine.endColor = color;
            properties.SetColor("_BaseColor", color);
            attackLine.SetPropertyBlock(properties);
        }

        private void DrawAsh()
        {
            ashLine.enabled = boss.AshPresent;
            ashSurface.gameObject.SetActive(boss.AshVisuallyActive);
            if (!boss.AshPresent) return;
            var size = boss.Definition.AshSize;
            var center = boss.AshCenter + Vector3.up * 0.04f;
            var rotation = boss.AshRotation;
            ashSurface.SetPositionAndRotation(center, rotation);
            ashSurface.localScale = new Vector3(size.x, 0.015f, size.y);
            ashLine.positionCount = 5;
            var corners = new[] { new Vector3(-size.x, 0, -size.y), new Vector3(-size.x, 0, size.y),
                new Vector3(size.x, 0, size.y), new Vector3(size.x, 0, -size.y), new Vector3(-size.x, 0, -size.y) };
            for (int i = 0; i < corners.Length; i++) ashLine.SetPosition(i, center + rotation * (corners[i] * 0.5f));
            properties.SetColor("_BaseColor", boss.AshVisuallyActive ? new Color(1, 0.25f, 0.08f) : new Color(1, 0.8f, 0.3f));
            ashLine.SetPropertyBlock(properties);
        }
    }
}
