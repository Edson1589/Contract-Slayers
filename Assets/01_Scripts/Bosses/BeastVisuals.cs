using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class BeastVisuals : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Transform body;
        [SerializeField] private Transform jaw;
        [SerializeField] private Transform tail;
        [SerializeField] private Transform[] legs;
        [SerializeField] private Renderer eyes;
        [SerializeField] private LineRenderer warning;
        [SerializeField] private LineRenderer direction;
        [SerializeField] private TMP_Text cue;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip chargeCue;
        [SerializeField] private AudioClip biteCue;
        [SerializeField] private AudioClip tailCue;
        [SerializeField] private AudioClip impactCue;
        [SerializeField] private AudioClip breakCue;
        private MaterialPropertyBlock properties;
        private BossState lastState;
        private int lastTick = -1;
        private int lastAttempt;

        public static string Cue(BossState state, BossPattern pattern, int step, int strikes)
        {
            if (state == BossState.PhaseTransition) return "FASE II · DOBLE EMBESTIDA Y SALTO";
            if (state == BossState.Staggered) return "POSTURA ROTA · ¡CASTIGA!";
            if (state == BossState.Dead) return "COLMILLO DERROTADO";
            if (state == BossState.Recovery) return pattern == BossPattern.Charge && step + 1 < strikes ?
                "PAUSA · ¡OTRA EMBESTIDA!" : "RECUPERACIÓN · CONTRAATACA";
            if (state == BossState.Attacking) return pattern == BossPattern.Leap ? "¡ATERRIZAJE!" : "¡IMPACTO!";
            if (state != BossState.Preparation) return "";
            return pattern switch
            {
                BossPattern.Charge => $"[CARGA] EMBESTIDA {step + 1}/{strikes} · SAL DEL CORREDOR",
                BossPattern.Bite => $"[V] MORDISCO {step + 1}/{strikes} · ESQUIVA / BLOQUEA",
                BossPattern.Tail => "[COLA] BARRIDO · ¡SAL DE DETRÁS!",
                BossPattern.Leap => "[O] SALTO · ABANDONA EL CÍRCULO",
                _ => ""
            };
        }
        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid) return;
            var state = boss.VisualState;
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            float windup = Mathf.Clamp01(elapsed / boss.Attack.Timing.Windup);
            float impact = Mathf.Clamp01((elapsed - boss.Attack.Timing.Windup) / boss.Attack.Timing.Active);
            ApplyPose(state, boss.Pattern, windup, impact, elapsed);
            cue.text = boss.Cue;
            if (Camera.main != null) cue.transform.rotation = Camera.main.transform.rotation;
            DrawWarning(state, boss.Pattern, boss.MotionOrigin, boss.MotionDestination, boss.MotionRotation, boss.Step);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", boss.Phase == 2 ? new Color(1, 0.28f, 0.1f) : new Color(1, 0.8f, 0.25f));
            eyes.SetPropertyBlock(properties);
            if (lastAttempt != boss.Attempt) { lastAttempt = boss.Attempt; lastTick = -1; audioSource.Stop(); }
            if (lastState != state || lastTick != boss.StartedTick)
            {
                var sound = state == BossState.Preparation ? (boss.Pattern == BossPattern.Charge || boss.Pattern == BossPattern.Leap ? chargeCue :
                    boss.Pattern == BossPattern.Tail ? tailCue : biteCue) : state == BossState.Attacking ? impactCue :
                    state == BossState.PhaseTransition || state == BossState.Staggered || state == BossState.Dead ? breakCue : null;
                if (sound != null) audioSource.PlayOneShot(sound);
                lastState = state; lastTick = boss.StartedTick;
            }
        }

        // Cosmetic poses and preview methods never move the authoritative root or confirm damage.
        public void ApplyPose(BossState state, BossPattern pattern, float windup, float impact, float elapsed)
        {
            body.localPosition = new Vector3(0, state == BossState.Dead ? -0.4f : 0, 0);
            body.localRotation = state == BossState.Dead ? Quaternion.Euler(0, 0, 80) : state == BossState.Staggered ? Quaternion.Euler(15, 0, 0) :
                state == BossState.Preparation && pattern == BossPattern.Charge ? Quaternion.Euler(8 * windup, 0, 0) : Quaternion.identity;
            jaw.localRotation = Quaternion.Euler(pattern == BossPattern.Bite && state == BossState.Preparation ? 35 * windup :
                pattern == BossPattern.Bite && state == BossState.Attacking ? Mathf.Lerp(35, -5, impact) : 0, 0, 0);
            tail.localRotation = pattern == BossPattern.Tail && state == BossState.Preparation ? Quaternion.Euler(45 * windup, -65 * windup, 0) :
                pattern == BossPattern.Tail && state == BossState.Attacking ? Quaternion.Euler(20, Mathf.Lerp(-65, 100, impact), 0) : Quaternion.Euler(-10, 0, 0);
            for (int i = 0; i < legs.Length; i++)
                legs[i].localRotation = Quaternion.Euler(state == BossState.Attacking && pattern == BossPattern.Charge ?
                    Mathf.Sin(elapsed * 28 + i * Mathf.PI) * 32 : state == BossState.Approach ? Mathf.Sin(elapsed * 12 + i * Mathf.PI) * 20 :
                    state == BossState.Preparation && pattern == BossPattern.Leap ? -20 * windup : 0, 0, 0);
        }

        public void DrawWarning(BossState state, BossPattern pattern, Vector3 origin, Vector3 destination, Quaternion rotation, int step = 0)
        {
            bool visible = state == BossState.Preparation || state == BossState.Attacking;
            warning.enabled = visible; direction.enabled = visible && pattern == BossPattern.Charge;
            if (!visible) return;
            Color color = state == BossState.Attacking ? new Color(1, .25f, .08f) : new Color(1, .83f, .22f);
            warning.startColor = warning.endColor = direction.startColor = direction.endColor = color;
            properties ??= new MaterialPropertyBlock(); properties.SetColor("_BaseColor", color);
            warning.SetPropertyBlock(properties); direction.SetPropertyBlock(properties);
            if (pattern == BossPattern.Charge)
            {
                Vector3 fwd = rotation * Vector3.forward, right = rotation * Vector3.right * boss.Definition.ChargeWidth * .5f;
                Vector3 start = origin - fwd * .75f + Vector3.up * .08f, end = destination + fwd * 2.25f + Vector3.up * .08f;
                warning.positionCount = 5; warning.SetPositions(new[] { start - right, start + right, end + right, end - right, start - right });
                direction.positionCount = 5; direction.SetPositions(new[] { start, end, end - fwd * 1.2f - right * .6f, end, end - fwd * 1.2f + right * .6f });
            }
            else
            {
                bool leap = pattern == BossPattern.Leap;
                var attack = boss.Definition.Attack(pattern, step);
                float arc = leap ? 360 : attack.Arc;
                Vector3 center = leap ? destination : transform.position;
                Quaternion facing = pattern == BossPattern.Tail ? rotation * Quaternion.Euler(0, 180, 0) : rotation;
                warning.positionCount = leap ? 33 : 35;
                if (!leap) warning.SetPosition(0, center + Vector3.up * .08f);
                for (int i = 0; i <= 32; i++) warning.SetPosition(i + (leap ? 0 : 1), center + facing * Quaternion.Euler(0, -arc * .5f + arc * i / 32, 0) *
                    Vector3.forward * attack.Range + Vector3.up * .08f);
                if (!leap) warning.SetPosition(34, center + Vector3.up * .08f);
            }
        }
    }
}
