using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class AshGuardianEffects : MonoBehaviour
    {
        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material flameMaterial;
        [SerializeField] private AudioClip kindlingCue;
        [SerializeField] private AudioClip fireCue;
        [SerializeField] private AudioClip overloadCue;
        [SerializeField] private AudioClip releaseCue;
        [SerializeField] private AudioClip awakeningCue;
        [SerializeField, Range(0, 4)] private float lightIntensity = 1.7f;
        [SerializeField, Min(.5f)] private float lightRange = 8;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Shape = Shader.PropertyToID("_Shape");
        private static readonly int Intensity = Shader.PropertyToID("_Intensity");
        private static readonly int Progress = Shader.PropertyToID("_Progress");
        private static readonly Color Amber = new Color(1.6f, .46f, .08f);
        private static readonly Color Flame = new Color(2.3f, .35f, .055f);
        private static readonly Color Soot = new Color(.17f, .12f, .12f, .37f);
        private readonly int[] ignited = new int[BossController.AshVolumeCapacity];
        private readonly MeshRenderer[] ground = new MeshRenderer[BossController.AshVolumeCapacity + 2];
        private MaterialPropertyBlock properties;
        private Mesh quad;
        private ParticleSystem particles;
        private TrailRenderer swordTrail;
        private Light fireLight;
        private Transform bladeBone;
        private Vector3 bladeHeel;
        private Vector3 bladeTip;
        private BossState lastState;
        private int lastAttempt = -1;
        private int lastStrike = -1;
        private float lastHeat;
        private float nextEmission;

        public void Draw(BossController boss, BossState state, Renderer weapon, AudioSource audio)
        {
            if (groundMaterial == null || flameMaterial == null || weapon == null) return;
            if (particles == null) CreatePool(weapon);
            if (lastAttempt != boss.Attempt)
            {
                particles.Clear();
                swordTrail.Clear();
                System.Array.Clear(ignited, 0, ignited.Length);
                lastState = BossState.Idle;
                lastAttempt = boss.Attempt;
                lastStrike = -1;
                lastHeat = 0;
            }

            bool reduced = UiFeedback.ReducedMotion;
            bool present = boss.EncounterEnabled && !boss.AttemptFinished;
            bool changing = present && state == BossState.PhaseTransition;
            bool overloaded = present && state == BossState.Overloaded;
            float elapsed = boss.VisualElapsedTicks * boss.Runner.DeltaTime;
            bool planted = changing && elapsed >= boss.Definition.TransitionDuration * boss.Definition.Ash.PhaseIgnitionFraction;
            bool lit = present && boss.Phase == 2 && (!changing || planted);
            float heat = present ? boss.AshHeatFraction : 0;
            bool fireMove = present && boss.InSequence && boss.Definition.Ash.Move(boss.ActionPattern)?.Heat > 0;
            bool working = state == BossState.Attacking && fireMove;
            int tick = boss.AshRenderTick;
            Vector3 tip = bladeBone.TransformPoint(bladeTip);
            Vector3 heel = bladeBone.TransformPoint(bladeHeel);
            if (planted && lastStrike != boss.StartedTick)
            {
                lastStrike = boss.StartedTick;
                audio.PlayOneShot(awakeningCue);
                Burst(boss.transform.position + boss.transform.forward, Vector3.up, 14, 3.0f, reduced);
            }
            if (overloaded && lastState != state)
            {
                audio.PlayOneShot(overloadCue);
                Burst(tip, Vector3.up, 19, 3.7f, reduced);
            }
            else if (lastState == BossState.Overloaded && present)
            {
                audio.PlayOneShot(releaseCue);
                Burst(tip, Vector3.up, 8, 1.1f, reduced);
            }
            if (working && lastStrike != boss.StartedTick)
            {
                lastStrike = boss.StartedTick;
                audio.PlayOneShot(fireCue, .8f);
                Burst(tip, boss.transform.forward, 9, 2.2f, reduced);
            }
            if (heat > lastHeat && !overloaded) audio.PlayOneShot(kindlingCue, Mathf.Lerp(.3f, .67f, heat));
            lastHeat = heat;
            lastState = state;

            bool emit = Time.unscaledTime >= nextEmission;
            if (emit) nextEmission = Time.unscaledTime + (reduced ? .16f : .065f);
            if (emit && (lit || fireMove || heat > 0))
            {
                int count = reduced ? 1 : working || overloaded ? 4 : 2;
                for (int i = 0; i < count; i++)
                    Spark(Vector3.Lerp(heel, tip, Random.value), Vector3.up * (1 + heat) + Random.insideUnitSphere * .5f,
                        overloaded ? Color.Lerp(Flame, Color.white, .5f) : Flame, .24f + heat * .11f,
                        Random.Range(.20f, .41f));
                if (!reduced && lit && !overloaded)
                    Spark(tip, Vector3.up * .65f, Soot, .37f, .53f);
                if (!reduced && lit)
                {
                    var ash = Random.insideUnitCircle * 3.5f;
                    Spark(boss.transform.position + new Vector3(ash.x, .28f, ash.y), new Vector3(.4f, .65f, .18f),
                        new Color(.70f, .42f, .23f, .30f), .065f, .8f);
                }
                if (state == BossState.Preparation && boss.ActionPattern == BossPattern.AshBlast)
                {
                    var radial = Random.insideUnitCircle.normalized * 2.2f;
                    Vector3 point = boss.transform.position + new Vector3(radial.x, .24f, radial.y);
                    Spark(point, (heel - point).normalized * 4, Amber, .24f, .36f);
                }
            }
            swordTrail.transform.position = tip;
            swordTrail.emitting = !reduced && present && state == BossState.Attacking && (lit || working) && !boss.AshRushParried &&
                (!boss.Attack.IsArea || boss.ActionPattern is BossPattern.AshCut or BossPattern.BurningTrail);
            fireLight.enabled = present && (lit || working || changing || overloaded);
            fireLight.transform.position = Vector3.Lerp(boss.AimPoint, tip, .38f);
            float light = working || planted || overloaded ? 1 : .39f;
            fireLight.intensity = lightIntensity * light * (reduced ? .7f : .88f + .12f * Mathf.Sin(Time.unscaledTime * 13));

            for (int i = 0; i < BossController.AshVolumeCapacity; i++)
            {
                if (!present || i >= boss.AshVolumeCount) { ground[i].enabled = false; continue; }
                var volume = boss.AshVolume(i);
                bool active = volume.Active(tick);
                ground[i].enabled = tick < volume.EndTick;
                if (!ground[i].enabled) continue;
                bool disc = volume.Shape is ElementalShape.Column or ElementalShape.Disc;
                Vector3 center = volume.Position(tick);
                Vector2 size = volume.Size;
                if (!active && volume.Shape == ElementalShape.Wave)
                {
                    center = (volume.Origin + volume.Destination) * .5f;
                    size.y += Vector3.Distance(volume.Origin, volume.Destination);
                }
                float warning = 1 - Mathf.Clamp01((volume.StartTick - tick) * boss.Runner.DeltaTime / .95f);
                DrawGround(i, center, volume.Rotation, size, disc, active ? Flame : Amber, active ? 1 : 0, warning);
                if (!active) continue;
                if (ignited[i] != volume.StartTick)
                {
                    ignited[i] = volume.StartTick;
                    Burst(center, volume.Shape == ElementalShape.Wave ? volume.Rotation * Vector3.forward : Vector3.up,
                        disc ? 12 : 5, volume.Shape == ElementalShape.Column ? 5.4f : 2.35f, reduced);
                }
                if (!emit) continue;
                if (volume.Shape == ElementalShape.Wave)
                {
                    int lateral = reduced ? 0 : 1;
                    for (int j = -lateral; j <= lateral; j++)
                    {
                        var point = center + volume.Rotation * Vector3.right * (volume.Size.x * .3f * j);
                        Spark(point + Vector3.up * (.45f - .14f * Mathf.Abs(j)), Vector3.up * 1.14f, Amber, .55f, .19f);
                    }
                }
                else if (volume.Shape is ElementalShape.Column or ElementalShape.Trail)
                    Spark(center + Random.insideUnitSphere * (.3f * size.x), Vector3.up * (disc ? 4.4f : 1.3f),
                        Flame, disc ? .52f : .38f, .36f);
            }

            int lane = BossController.AshVolumeCapacity;
            bool rushWarning = present && state == BossState.Preparation && boss.ActionPattern == BossPattern.BurningRush;
            ground[lane].enabled = rushWarning;
            if (rushWarning)
            {
                Vector3 from = boss.MotionOrigin, to = boss.MotionDestination + boss.MotionRotation * Vector3.forward * 1.4f;
                DrawGround(lane, (from + to) * .5f, boss.MotionRotation,
                    new Vector2(boss.Definition.Ash.Move(BossPattern.BurningRush).Width, Vector3.Distance(from, to)),
                    false, new Color(.33f, 1.5f, 1.9f), 0, Mathf.Clamp01(elapsed / boss.Attack.Timing.Windup));
            }
            ground[lane + 1].enabled = planted || overloaded;
            if (ground[lane + 1].enabled)
                DrawGround(lane + 1, boss.transform.position, boss.transform.rotation, Vector2.one * (overloaded ? 4.8f : 7.5f),
                    true, overloaded ? new Color(1.8f, 1.3f, .6f, .55f) : new Color(1.6f, .46f, .08f, .55f),
                    .55f, Mathf.Clamp01(elapsed));
        }

        private void DrawGround(int i, Vector3 center, Quaternion rotation, Vector2 size, bool disc, Color color, float fire, float progress)
        {
            var marker = ground[i];
            marker.transform.SetPositionAndRotation(center + Vector3.up * (.065f + .002f * i), rotation);
            marker.transform.localScale = new Vector3(size.x, 1, size.y);
            properties.SetColor(Tint, color);
            properties.SetFloat(Shape, disc ? 1 : 0);
            properties.SetFloat(Intensity, fire);
            properties.SetFloat(Progress, progress);
            marker.SetPropertyBlock(properties);
        }

        private void Burst(Vector3 point, Vector3 direction, int count, float speed, bool reduced)
        {
            for (int i = 0; i < (reduced ? 2 : count); i++)
            {
                var scatter = Random.insideUnitSphere;
                Spark(point + scatter * .4f + Vector3.up * .35f, (direction + scatter * .65f) * speed,
                    i % 4 == 0 ? Soot : Amber, i % 4 == 0 ? .57f : .26f, Random.Range(.24f, .52f));
            }
        }

        private void Spark(Vector3 point, Vector3 velocity, Color color, float size, float lifetime)
        {
            particles.Emit(new ParticleSystem.EmitParams
            { position = point, velocity = velocity, startColor = color, startSize = size, startLifetime = lifetime }, 1);
        }

        private void CreatePool(Renderer weapon)
        {
            properties = new MaterialPropertyBlock();
            quad = new Mesh
            {
                name = "Ash Ground Quad",
                vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            for (int i = 0; i < ground.Length; i++)
            {
                var slot = NewChild("Ash Ground");
                slot.AddComponent<MeshFilter>().sharedMesh = quad;
                ground[i] = slot.AddComponent<MeshRenderer>();
                ground[i].sharedMaterial = groundMaterial;
                ground[i].shadowCastingMode = ShadowCastingMode.Off;
                ground[i].receiveShadows = false;
                ground[i].enabled = false;
            }
            particles = NewChild("Ash Particles").AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 128;
            main.useUnscaledTime = true;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            fade.color = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .34f), new GradientAlphaKey(0, 1) }
            };
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = flameMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            particles.Play();

            var sword = weapon as SkinnedMeshRenderer;
            var bounds = sword != null ? sword.sharedMesh.bounds : weapon.localBounds;
            Vector3 span = bounds.extents;
            Vector3 axis = span.y >= span.x && span.y >= span.z ? Vector3.up * span.y :
                span.x >= span.z ? Vector3.right * span.x : Vector3.forward * span.z;
            bladeBone = weapon.transform;
            bladeHeel = bounds.center - axis * .83f;
            bladeTip = bounds.center + axis * .96f;
            if (sword != null && sword.bones.Length > 0)
            {
                bladeBone = sword.bones[0];
                var bind = sword.sharedMesh.bindposes[0];
                bladeHeel = bind.MultiplyPoint3x4(bladeHeel);
                bladeTip = bind.MultiplyPoint3x4(bladeTip);
            }
            if (bladeTip.sqrMagnitude < bladeHeel.sqrMagnitude) (bladeTip, bladeHeel) = (bladeHeel, bladeTip);

            swordTrail = NewChild("Ash Blade Trail").AddComponent<TrailRenderer>();
            swordTrail.sharedMaterial = flameMaterial;
            swordTrail.time = .18f;
            swordTrail.minVertexDistance = .06f;
            swordTrail.startWidth = .40f;
            swordTrail.endWidth = .05f;
            swordTrail.startColor = new Color(1, .52f, .12f, .85f);
            swordTrail.endColor = new Color(.82f, .13f, .03f, 0);
            swordTrail.shadowCastingMode = ShadowCastingMode.Off;
            swordTrail.emitting = false;
            fireLight = NewChild("Ash Reflected Light").AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1, .37f, .13f);
            fireLight.range = lightRange;
            fireLight.shadows = LightShadows.None;
        }

        private GameObject NewChild(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            return child;
        }

        private void OnDestroy()
        {
            if (quad != null) Destroy(quad);
        }
    }
}
