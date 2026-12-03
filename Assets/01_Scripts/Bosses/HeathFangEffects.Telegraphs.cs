using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HeathFangEffects
    {
        private enum TelegraphShape { Disc, Sector, Lane }
        private const int ClawMark = 3;
        private const int BiteMark = 4;
        private static readonly int TelegraphSize = Shader.PropertyToID("_TelegraphSize");
        private static readonly int TelegraphFootprint = Shader.PropertyToID("_TelegraphShape");
        private static readonly int TelegraphMark = Shader.PropertyToID("_TelegraphMark");
        private static readonly int TelegraphActive = Shader.PropertyToID("_TelegraphActive");
        private MeshSlot attackTelegraph;

        internal bool HasGroundTelegraphs => properties != null && isActiveAndEnabled;

        private MeshSlot CreateTelegraph(string label)
        {
            var marker = CreateMesh(label, warningMaterial);
            marker.Filter.sharedMesh = warningMesh;
            return marker;
        }

        private static void DrawTelegraph(MeshRenderer marker, MaterialPropertyBlock properties,
            Vector3 center, Quaternion facing, Vector2 halfSize,
            TelegraphShape shape, int mark, float progress, bool active, float phase, float arc = 360)
        {
            float halfArc = arc * .5f * Mathf.Deg2Rad;
            marker.transform.SetPositionAndRotation(center + Vector3.up * .062f, facing);
            marker.transform.localScale = new Vector3(2 * halfSize.x, 1, 2 * halfSize.y);
            properties.Clear();
            properties.SetVector(TelegraphSize, new Vector4(halfSize.x, halfSize.y, Mathf.Sin(halfArc), Mathf.Cos(halfArc)));
            properties.SetFloat(TelegraphFootprint, (float)shape);
            properties.SetFloat(TelegraphMark, mark);
            properties.SetFloat(TelegraphActive, active ? 1 : 0);
            properties.SetFloat(Progress, active ? 1 : progress);
            properties.SetFloat(Phase, phase);
            marker.SetPropertyBlock(properties);
            marker.enabled = true;
        }

        internal static void DrawPacklingTelegraph(MeshRenderer marker, MaterialPropertyBlock properties, Vector3 center, Quaternion facing,
            AttackDefinition attack, bool striking, int elapsed, float delta)
        {
            if (marker == null) return;
            var window = CombatRules.Window(attack.Timing, elapsed, delta);
            if (properties == null || !striking || window == ActionWindow.Recovery)
            {
                marker.enabled = false;
                return;
            }
            float progress = Mathf.Clamp01((float)elapsed / Mathf.Max(1, CombatRules.Ticks(attack.Timing.Windup, delta)));
            DrawTelegraph(marker, properties, center, facing, Vector2.one * attack.Range,
                attack.Arc >= 360 ? TelegraphShape.Disc : TelegraphShape.Sector, BiteMark,
                progress, window == ActionWindow.Active, UiFeedback.ReducedMotion ? 0 : elapsed * delta, attack.Arc);
        }

        private void DrawAttackTelegraph(BossController boss, BossState state, BossPattern pattern, float progress)
        {
            bool active = state == BossState.Attacking;
            if ((!active && state != BossState.Preparation) ||
                pattern is not (BossPattern.Charge or BossPattern.Leap or BossPattern.Bite or BossPattern.Tail or BossPattern.SavageRend))
            {
                attackTelegraph.Renderer.enabled = false;
                return;
            }

            Quaternion facing = boss.MotionRotation;
            float phase = Reduced ? 0 : boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            if (pattern == BossPattern.Charge)
            {
                Vector3 forward = facing * Vector3.forward;
                // The contact box is three meters deep and centered 0.75 m ahead as it sweeps.
                Vector3 start = boss.MotionOrigin - forward * .75f;
                Vector3 end = boss.MotionDestination + forward * 2.25f;
                Vector2 halfSize = new Vector2(boss.Definition.ChargeWidth * .5f, Vector3.Distance(start, end) * .5f);
                DrawTelegraph(attackTelegraph.Renderer, properties, (start + end) * .5f, facing, halfSize, TelegraphShape.Lane,
                    ClawMark, progress, active, phase);
                return;
            }

            bool landing = pattern == BossPattern.Leap;
            if (pattern == BossPattern.Tail) facing *= Quaternion.Euler(0, 180, 0);
            var attack = boss.Attack;
            DrawTelegraph(attackTelegraph.Renderer, properties, landing ? boss.MotionDestination : boss.transform.position, facing, Vector2.one * attack.Range,
                landing || attack.Arc >= 360 ? TelegraphShape.Disc : TelegraphShape.Sector, ClawMark, progress, active, phase, attack.Arc);
        }
    }
}
