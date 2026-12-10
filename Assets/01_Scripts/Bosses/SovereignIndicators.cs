
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Cue = ContractSlayers.SovereignAudio.Cue;

namespace ContractSlayers
{
    [DefaultExecutionOrder(100)]
    public sealed partial class SovereignIndicators : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private SovereignVfxRig rigPrefab;
        [SerializeField] private SovereignVisuals visuals;
        [SerializeField] private SkinnedMeshRenderer modelSkin;
        [SerializeField] private Transform body, coreAnchor, crownAnchor, leftPauldron, rightPauldron;
        [SerializeField] private Transform leftFist, rightFist, leftFoot, rightFoot;

        private static readonly Color Garnet = new(.23f, .016f, .085f);
        private static readonly Color Crimson = new(1.45f, .075f, .23f);
        private static readonly Color Magenta = new(.76f, .14f, .58f);
        private static readonly Color Gold = new(1.30f, .64f, .22f);
        private static readonly Color Ivory = new(1.65f, .92f, .65f);
        private static readonly Color WarningGold = new(1, .69f, .21f);
        private static readonly Color WarningRed = new(1, .33f, .19f);
        private static readonly Color WarningParry = new(.41f, .83f, 1);
        private static readonly Color StaffTint = new(.72f, .37f, 1.24f);
        private static readonly Color BladeTint = new(.59f, .81f, .94f);
        private static readonly Color Stone = new(.32f, .25f, .32f);
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Edge = Shader.PropertyToID("_Edge");
        private static readonly int Control = Shader.PropertyToID("_Control");
        private static readonly int Rule = Shader.PropertyToID("_Rule");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int Mineral = Shader.PropertyToID("_Mineral");
        private static readonly int SpectralEdge = Shader.PropertyToID("_Core");
        private static readonly int Fade = Shader.PropertyToID("_Fade");
        private static readonly int Reveal = Shader.PropertyToID("_Reveal");
        private static readonly int Height = Shader.PropertyToID("_CryptHeight");

        private const float ContactLinger = .24f;
        private const float DefeatDuration = SovereignVisuals.DeathDuration;
        private SovereignVfxRig rig;
        private SovereignAudio audio;
        private MaterialPropertyBlock paint;
        private Transform localRoot;
        private float clock, delta;
        private int tick, attempt = int.MinValue, phase = 1;
        private bool reduced, presenting, victory, hasOpaqueTexture;
        private int cameraCue;
        private float cameraCueTime, cameraCueAmplitude;
        private Vector3 cameraCuePoint;
        private float Power => phase == 3 ? 1.26f : phase == 2 ? 1.05f : .80f;
        private Vector3 Floor => boss.SovereignArenaCenter;
        private Vector3 Ground => new(transform.position.x, Floor.y, transform.position.z);
        private Vector3 CorePoint => coreAnchor.position + coreAnchor.forward * .065f;

        internal bool IsConfigured => isActiveAndEnabled && boss != null &&
            visuals != null && modelSkin != null && body != null && coreAnchor != null && crownAnchor != null &&
            leftPauldron != null && rightPauldron != null && leftFist != null && rightFist != null &&
            leftFoot != null && rightFoot != null && rigPrefab != null && rigPrefab.Ready;

        private void Awake()
        {
            if (!IsConfigured) return;
            TryGetComponent(out audio);
            paint = new MaterialPropertyBlock();
            rig = Instantiate(rigPrefab, transform);
            localRoot = rig.transform;
            rig.keyLight.enabled = false;
            BuildPool();
            BuildTelegraphs();
            BuildActors();
            BuildRegalia();
        }

        private void LateUpdate()
        {
            if (rig == null) return;
            if (boss.Object == null || !boss.Object.IsValid)
            {
                if (presenting) ResetView();
                audio?.Suspend();
                return;
            }

            clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            delta = boss.Runner.DeltaTime;
            tick = Mathf.FloorToInt(clock / delta + .0001f);
            audio?.BeginFrame(boss, tick, delta, CorePoint);
            bool introduction = boss.Stage == EncounterStage.Introduction;
            if (!introduction && (!boss.EncounterEnabled || boss.AttemptFinished && boss.Result != AttemptPhase.Victory))
            {
                if (presenting) ResetView();
                audio?.EndFrame();
                return;
            }
            reduced = UiFeedback.ReducedMotion;
            hasOpaqueTexture = !reduced && UniversalRenderPipeline.asset != null &&
                UniversalRenderPipeline.asset.supportsCameraOpaqueTexture;
            if (!presenting || attempt != boss.Attempt)
            {
                ResetView();
                presenting = true;
                attempt = boss.Attempt;
                footfall = visuals.Footfall;
            }

            var state = boss.VisualState;
            distortionPriority = 0;
            refraction.Hide();
            if (introduction) DrawIntroduction();
            else if (boss.Result == AttemptPhase.Victory)
            {
                if (!victory)
                {
                    victory = true;
                    ClearTelegraphs();
                    ClearPool();
                }
                DrawActors(true);
                DrawDefeat();
            }
            else
            {
                EndIntroduction();
                UpdatePhase();
                DrawActors(state == BossState.PhaseTransition);
                DrawAttack(state);
                float protectionAge = Age(boss.SovereignProtectionBrokenTick);
                DrawHazards(state is BossState.PhaseTransition or BossState.Staggered ||
                    boss.SovereignProtectionBrokenTick > 0 && protectionAge is >= 0 and < .14f);
                DrawRegalia(state);
            }
            UpdatePool();
            audio?.EndFrame();
        }

        private void OnDisable()
        {
            audio?.Suspend();
            if (rig != null) ResetView();
        }

        private void ResetView()
        {
            presenting = victory = false;
            phase = 1;
            ClearTelegraphs();
            ClearActors();
            ClearRegalia();
            ClearPool();
            cameraCueAmplitude = 0;
        }

        private float Age(int stamp) => clock - stamp * delta;

        internal bool HasCameraBloom => isActiveAndEnabled && rig != null && rig.bloom.weight > .02f;
        private void CameraPulse(Vector3 point, float strength)
        {
            if (reduced) return;
            cameraCue++;
            cameraCueTime = Time.unscaledTime;
            cameraCueAmplitude = strength;
            cameraCuePoint = point;
        }

        internal bool TakeCameraPulse(Vector3 viewer, ref int seen, out float strength)
        {
            strength = 0;
            if (seen == cameraCue) return false;
            seen = cameraCue;
            if (!presenting || Time.unscaledTime - cameraCueTime > .16f) return false;
            strength = cameraCueAmplitude * Mathf.Clamp01(1 - Vector3.Distance(cameraCuePoint, viewer) / 12);
            return strength > 0;
        }

        internal static bool ReachedNewStamp(int stamp, int renderTick, ref int last)
        {
            if (stamp <= last || stamp > renderTick) return false;
            last = stamp;
            return true;
        }

        private bool CanPlayContact => rig != null && isActiveAndEnabled && boss.Object != null && boss.Object.IsValid &&
            boss.EncounterEnabled && !boss.AttemptFinished;

        public bool PlayHit(Vector3 point, Vector3 direction, HunterImpact impact, bool weakPoint)
        {
            if (!CanPlayContact) return false;
            bool onBoss = (point - transform.position).sqrMagnitude < 33 && point.y <= transform.position.y + 5.6f;
            var actor = ActorAt(point);
            if (!onBoss && actor == null) return false;

            if (actor != null) onBoss = false;
            bool coreHit = onBoss && weakPoint;
            Color edge = coreHit ? Ivory : actor != null && actor.IsGuardian ? actor.Hue : Crimson;
            int count = impact >= HunterImpact.Heavy ? 11 : 6;
            Emit(rig.sparks, point, direction * 2.4f + Vector3.up * .8f, edge, .13f, .31f, count);
            Emit(rig.chips, point, direction * 1.3f + Vector3.up, Stone, .09f, .48f, coreHit ? 9 : 4);
            if (coreHit)
            {
                audio?.Play(Cue.CoreHit, point, .62f, 36);
                coreHitUntil = Time.time + .34f;
                Burst(rig.lens, point, Quaternion.LookRotation(direction.sqrMagnitude > .01f ? direction : body.forward),
                    Vector3.one * .16f, Vector3.one * .58f, .30f, Magenta, Ivory, 2);
            }
            else if (onBoss) audio?.Play(Cue.ArmorHit, point, .38f, 76);
            return true;
        }

        public bool PlayDefense(Vector3 point, Vector3 facing, DamageOutcome outcome)
        {
            if (!CanPlayContact) return false;
            bool parried = outcome == DamageOutcome.Parried;
            bool blocked = outcome is DamageOutcome.Blocked or DamageOutcome.GuardBroken;
            Color color = parried ? WarningParry : blocked ? Gold : Crimson;
            Emit(rig.sparks, point, facing * (parried ? 3.8f : 2.1f) + Vector3.up, color, .12f, .24f, parried ? 15 : 8);
            if (parried || blocked)
                Burst(rig.seal, point, Quaternion.LookRotation(facing) * Quaternion.Euler(90, 0, 0),
                    Vector3.one * .24f, Vector3.one * (parried ? .85f : .62f), .27f, Garnet, color);
            return true;
        }

        private sealed class Layer
        {
            internal readonly Transform Transform;
            internal readonly MeshFilter Filter;
            internal readonly MeshRenderer Renderer;

            internal Layer(Transform parent, string name, Mesh mesh, Material material)
            {
                var go = new GameObject(name);
                Transform = go.transform;
                Transform.SetParent(parent, false);
                Filter = go.AddComponent<MeshFilter>();
                Filter.sharedMesh = mesh;
                Renderer = go.AddComponent<MeshRenderer>();
                Renderer.sharedMaterial = material;
                Renderer.shadowCastingMode = ShadowCastingMode.Off;
                Renderer.receiveShadows = false;
                Renderer.lightProbeUsage = LightProbeUsage.Off;
                Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Renderer.enabled = false;
            }

            internal void Place(Vector3 point, Quaternion rotation, Vector3 scale)
            {
                Transform.SetPositionAndRotation(point, rotation);
                Transform.localScale = scale;
                Renderer.enabled = true;
            }

            internal void Hide() => Renderer.enabled = false;
        }

        private LineRenderer MakeLine(string name, Material material, float width)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(localRoot, false);
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.widthMultiplier = width;
            line.numCornerVertices = 2;
            line.enabled = false;
            return line;
        }

        private void Energy(Layer layer, Vector3 point, Quaternion rotation, Vector3 scale, Color ink,
            Color edge, float opacity, float speed = 1, float profile = 0, float seed = 0)
        {
            if (opacity <= .005f) { layer.Hide(); return; }
            layer.Place(point, rotation, scale);
            paint.Clear();
            paint.SetColor(Tint, ink);
            paint.SetColor(Edge, edge);
            paint.SetVector(Control, new Vector4(opacity, speed, profile, seed));
            layer.Renderer.SetPropertyBlock(paint);
        }

        private static Color Opacity(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }
    }
}
