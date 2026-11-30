using System;
using System.Linq;
using System.Reflection;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers.Editor
{
    public static class CryptCombatChecks
    {
        [MenuItem("Contract Slayers/Validate Crypt combat (Edit Mode)")]
        public static void Run()
        {
            MonolithCombatSetup.RequireEditMode();
            var definition = CryptCombatSetup.Load<BossCombatDefinition>(FinalBossSetup.ExecutionerData);
            CheckRules(definition);
            CheckAssets(definition.Crypt);
            Debug.Log("Crypt combat: PASS - phase, cadence, defense, interruption, clearance, model bounds, prefab bindings and Fusion registration. Edit Mode only.");
        }

        private static void CheckRules(BossCombatDefinition definition)
        {
            var crypt = definition.Crypt;
            Check(definition.Variant == BossVariant.Executioner && definition.Boss.MaxHealth == 2850 &&
                !BossRules.ShouldTransition(1426, 2850, 1) && BossRules.ShouldTransition(1425, 2850, 1) &&
                !BossRules.ShouldTransition(1425, 2850, 2), "The pact begins once at half health.");
            Check(crypt.Moves.Length == CryptCombat.MoveCount && crypt.Moves.All(move => move.Weight > 0 && move.Cooldown > 0) &&
                crypt.Moves.Select(move => move.Pattern).Distinct().Count() == CryptCombat.MoveCount &&
                crypt.PhaseTwoStepCooldown < crypt.Moves.Single(move => move.Pattern == BossPattern.CryptStep).Cooldown,
                "Each move has authored tuning and phase two enables faster spectral steps.");
            foreach (var move in new[] { BossPattern.CryptEchoes, BossPattern.CryptCircle, BossPattern.CryptSentence,
                BossPattern.CryptReplay, BossPattern.CryptRiposte })
                Check(!CryptCombat.PhaseAllows(move, 1) && CryptCombat.PhaseAllows(move, 2), "Phase gate for " + move);
            Check(crypt.StepThrust.Parryable && !crypt.StepThrust.Unblockable && crypt.StepThrust.Damage == definition.Thrust.Damage &&
                crypt.Hands.Unblockable && crypt.Sentence.Unblockable && !crypt.Echo.Parryable && !crypt.Echo.Unblockable &&
                crypt.Soul.IsArea && !crypt.Soul.Unblockable && crypt.Wave.IsArea && !crypt.Wave.Unblockable, "Shared defense flags.");
            Check(crypt.Feint.Timing.Windup > definition.Overhead.Timing.Windup &&
                definition.ActionPattern(BossPattern.CryptReplay, 1) == BossPattern.Sweep &&
                definition.ActionPattern(BossPattern.CryptRiposte, 0) == BossPattern.Combo &&
                definition.ActionPattern(BossPattern.CryptRiposte, 1) == BossPattern.Thrust &&
                definition.Strikes(BossPattern.CryptFeint, 2, 0) == 2 && definition.Strikes(BossPattern.CryptRiposte, 2, 0) == 2,
                "The feint and new branches retain separate windups and recovery.");
            Check(!CryptCombat.ShouldInterrupt(16, 20, 37) && CryptCombat.ShouldInterrupt(17, 20, 37) &&
                !CryptCombat.ShouldInterrupt(37, 0, 37), "Only effective posture during the charge can interrupt it.");
            Check(!CryptCombat.HasSpace(Vector3.zero, new Vector3(1.25f, 3, 0), 1.4f) &&
                CryptCombat.HasSpace(Vector3.zero, new Vector3(1.45f, .1f, 0), 1.4f), "Landing checks planar hunter clearance.");
            Check(crypt.MaxSummons is >= 2 and <= CryptCombat.SummonCapacity && crypt.SummonLifetime < crypt.CircleLifetime &&
                crypt.CircleLifetime < crypt.Moves.Single(move => move.Pattern == BossPattern.CryptCircle).Cooldown &&
                crypt.LinkedDamage > 1 && crypt.LinkedSpeed > 1 && crypt.LinkedIncomingDamage < 1 &&
                crypt.WeakenDamage > 1 && crypt.WeakenPosture > 1 && crypt.SoulLifetime <= 4 &&
                crypt.SlowSpeedMultiplier < 1 && crypt.SlowDuration > 0, "Bounded minions, source, homing and slow with measurable buffs.");
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                int landing = CombatRules.Ticks(crypt.StepReappearTime, delta);
                Check(landing * delta >= 1.1f && (CombatRules.Ticks(crypt.StepThrust.Timing.Windup, delta) - landing) * delta > .65f,
                    "An arrival marker precedes teleportation and the thrust retains its own reaction window.");
                Check(CombatRules.Ticks(crypt.EchoInterval, delta) > CombatRules.Ticks(crypt.Echo.Timing.Active + .65f, delta),
                    "Echo impacts cannot share an active window.");
            }
        }

        private static void CheckAssets(CryptCombat crypt)
        {
            var prefab = CryptCombatSetup.Load<GameObject>(FinalBossSetup.ExecutionerPrefab);
            var boss = prefab.GetComponent<BossController>();
            var network = prefab.GetComponent<NetworkObject>();
            var damageSlots = new SerializedObject(boss).FindProperty("cryptHitboxes");
            Check(damageSlots.arraySize == CryptCombat.HazardCapacity &&
                new SerializedObject(boss).FindProperty("cryptBody").objectReferenceValue is CapsuleCollider, "Boss damage slots and body.");
            for (int i = 0; i < damageSlots.arraySize; i++)
                Check(damageSlots.GetArrayElementAtIndex(i).objectReferenceValue is MeleeHitbox box && box.Team == CombatTeam.Enemies &&
                    network.NetworkedBehaviours.Contains(box), "Each hazard owns a baked enemy hit ledger.");
            var markers = new SerializedObject(prefab.GetComponent<CryptMarkers>());
            Check(markers.FindProperty("body").arraySize >= 1, "The teleport body has prefab bindings.");
            foreach (var name in new[] { "echo", "soul", "debris" })
                Check(markers.FindProperty(name).objectReferenceValue is GameObject model &&
                    model.GetComponentInChildren<MeshFilter>()?.sharedMesh != null &&
                    model.GetComponentInChildren<Collider>() == null && model.GetComponentInChildren<NetworkObject>() == null,
                    "Pooled, nonblocking model for " + name);
            var hands = markers.FindProperty("hands");
            Check(hands.arraySize == 3 && Enumerable.Range(0, hands.arraySize)
                .Select(i => hands.GetArrayElementAtIndex(i).objectReferenceValue).Distinct().Count() == 3, "Three different hand meshes.");
            Check(crypt.Skeletons.Length == 2 && crypt.Skeletons.Distinct().Count() == 2, "Two armed skeleton variants.");
            foreach (var summon in crypt.Skeletons)
            {
                CheckRegistered<EncounterSummon>(summon);
                Check(summon.GetComponent<CapsuleCollider>() != null && summon.GetComponent<MeleeHitbox>().Team == CombatTeam.Enemies &&
                    summon.GetComponentsInChildren<MeshRenderer>().Length is >= 4 and <= 8 &&
                    new SerializedObject(summon.GetComponent<EncounterSummon>()).FindProperty("warning").objectReferenceValue is LineRenderer,
                    "Armed skeleton meshes combine by material and carry a melee warning.");
            }
            CheckRegistered<EncounterFocus>(crypt.Focus);
            Check(crypt.Focus.GetComponent<BoxCollider>() != null &&
                new SerializedObject(crypt.Focus.GetComponent<EncounterFocus>()).FindProperty("circle").objectReferenceValue is Transform circle &&
                circle.GetComponentInChildren<MeshFilter>()?.sharedMesh != null, "A hittable source owns the imported ritual geometry.");
            var stage = EditorSceneManager.NewPreviewScene();
            try
            {
                var skeleton = (GameObject)PrefabUtility.InstantiatePrefab(crypt.Skeletons[0].gameObject, stage);
                var pieces = skeleton.GetComponentsInChildren<MeshRenderer>();
                var bounds = pieces[0].bounds;
                foreach (var piece in pieces) bounds.Encapsulate(piece.bounds);
                Check(bounds.min.y >= -.09f && bounds.max.y >= 1.7f && bounds.max.y < 2.6f &&
                    bounds.size.x > .7f && bounds.size.z < .7f, "Skeleton imports at meter scale, with an upright ground pivot.");
                var echo = (GameObject)PrefabUtility.InstantiatePrefab(
                    markers.FindProperty("echo").objectReferenceValue, stage);
                CheckEcho(echo);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static void CheckEcho(GameObject echo)
        {
            var skins = echo.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(echo.GetComponentInChildren<Animator>() == null && skins.Length == 2 &&
                skins.All(skin => skin.enabled && skin.bones.Length > 0 && skin.bones.All(bone => bone != null && bone.IsChildOf(echo.transform))),
                "The echo stands in a fixed pose with its complete rig, body and weapon.");
            var skin = skins.Single(renderer => renderer.name == "AshGuardianMesh");
            var axe = echo.GetComponentsInChildren<MeshRenderer>().Single(renderer => renderer.name == "ExecutionAxeHead").bounds;
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh, useScale: true);
                var vertices = mesh.vertices;
                var body = new Bounds(skin.transform.TransformPoint(vertices[0]), Vector3.zero);
                foreach (var vertex in vertices) body.Encapsulate(skin.transform.TransformPoint(vertex));
                Check(body.min.y >= -.25f && body.min.y <= .18f && body.max.y >= 2.6f && body.max.y <= 3.1f &&
                    body.size.x <= 2.25f && body.size.z >= .75f && body.size.z <= 1.8f &&
                    axe.center.y >= 1.2f && axe.center.y <= 3.2f && (axe.center - body.center).magnitude <= 2f,
                    "The full echo silhouette stands at boss scale with its axe within reach.");
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        private static void CheckRegistered<T>(NetworkObject obj) where T : NetworkBehaviour
        {
            Check(obj != null && obj.IsSpawnable && obj.GetComponent<NetworkTransform>() != null &&
                obj.NetworkedBehaviours.Contains(obj.GetComponent<T>()), typeof(T).Name + " prefab has baked network state.");
            var guid = NetworkObjectGuid.Parse(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(obj)));
            var table = NetworkProjectConfig.Global.PrefabTable;
            Check(table.Contains(table.GetId(guid)), typeof(T).Name + " is in the Fusion prefab table.");
        }

        private static void Check(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException(message);
        }

        [MenuItem("Contract Slayers/Validate Crypt VFX (Edit Mode)")]
        public static void ValidateVfx()
        {
            MonolithCombatSetup.RequireEditMode();
            var boss = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.ExecutionerPrefab);
            var marks = boss.GetComponent<CryptMarkers>();
            var fields = new SerializedObject(marks);
            var rig = fields.FindProperty("vfxPrefab").objectReferenceValue as CryptVfxRig;
            Check(marks.IsConfigured && rig != null && rig.IsConfigured, "The Crypt boss references its authored VFX prefab.");
            Check(AssetDatabase.GetAssetPath(rig) == CryptVfxSetup.PrefabPath && rig.GetComponentInChildren<Collider>(true) == null &&
                rig.GetComponentInChildren<NetworkObject>(true) == null, "The VFX prefab is local and introduces no collision.");
            var head = (Transform)fields.FindProperty("helm").objectReferenceValue;
            var chest = (Transform)fields.FindProperty("chest").objectReferenceValue;
            Check(head.parent.name == "Head" && chest.parent.name == "Spine" &&
                ((Transform)fields.FindProperty("axe").objectReferenceValue).name == "ExecutionAxeHead",
                "The visual anchors follow the current rig and axe.");

            CheckResources(rig);
            CheckCueOrder();
            CheckProjectileInterpolation();
            CheckEchoAndCleanup(boss, fields);
            Debug.Log("Crypt VFX: PASS - prefab, 9 imported meshes, 4 URP shaders, warnings, 270 particle capacity, pooled teardown, echo pose, effect stamps and projectile interpolation. Edit Mode only.");
        }

        private static void CheckResources(CryptVfxRig rig)
        {
            var meshes = AssetDatabase.LoadAllAssetsAtPath(CryptVfxSetup.MeshPath).OfType<Mesh>().ToArray();
            Check(meshes.Length == 9 && meshes.All(mesh => mesh.HasVertexAttribute(VertexAttribute.TexCoord0) &&
                mesh.subMeshCount == 1 && mesh.GetIndexCount(0) / 3 < 720), "All exported geometry has UVs and a bounded triangle count.");
            var seal = meshes.Single(mesh => mesh.name == "CryptRitualSeal");
            var stroke = meshes.Single(mesh => mesh.name == "CryptCrescent");
            var plume = meshes.Single(mesh => mesh.name == "CryptVeil");
            Check(seal.bounds.size.y < .06f && seal.bounds.extents.x is >= .96f and <= 1.0f &&
                stroke.bounds.max.z > .95f && stroke.bounds.min.z >= 0 && plume.bounds.max.y > 1,
                "Imported local axes and meter-scale pivots match the renderer.");
            var systems = rig.GetComponentsInChildren<ParticleSystem>(true);
            Check(systems.Length == 5 && systems.Sum(emitter => emitter.main.maxParticles) == 270 &&
                systems.All(emitter => emitter.main.simulationSpace == ParticleSystemSimulationSpace.World &&
                    !emitter.main.playOnAwake && !emitter.emission.enabled),
                "Five capped emitters respond to local cues.");
            Check(systems.Count(emitter => emitter.GetComponent<ParticleSystemRenderer>().renderMode == ParticleSystemRenderMode.Mesh) == 2,
                "Bone and stone debris use authored geometry.");
            var lights = rig.GetComponentsInChildren<Light>(true);
            Check(lights.Length == 1 && !lights[0].enabled && lights[0].shadows == LightShadows.None,
                "The rig uses one opt-in shadowless light.");

            string[] shaders = { "Energy", "Apparition", "Particles", "Warning" };
            foreach (string name in shaders)
            {
                var shader = Shader.Find("Contract Slayers/Crypt/" + name);
                Check(shader != null && shader.isSupported && !ShaderUtil.GetShaderMessages(shader)
                    .Any(message => message.severity.ToString() == "Error"), "URP shader compiles: " + name);
            }
            var settings = new SerializedObject(rig);
            foreach (string field in new[] { "energy", "apparition", "warning" })
            {
                var material = (Material)settings.FindProperty(field).objectReferenceValue;
                var texture = material.GetTexture("_CryptPatterns") as Texture2D;
                Check(texture != null && texture.width == 128 && texture.height == 128 &&
                    texture.wrapMode == TextureWrapMode.Repeat, "The authored mask is bound: " + field);
            }
        }

        private static void CheckCueOrder()
        {
            var method = typeof(CryptMarkers).GetMethod("AcceptCue", BindingFlags.NonPublic | BindingFlags.Static);
            int last = 0;
            bool Accept(int tick, float age)
            {
                var args = new object[] { tick, age, .4f, last };
                bool accepted = (bool)method.Invoke(null, args);
                last = (int)args[3];
                return accepted;
            }

            Check(!Accept(119, -.05f) && last == 0 && Accept(119, 0) &&
                !Accept(119, .1f) && !Accept(118, .1f), "Render ticks play a cue once after release.");
            Check(!Accept(120, .6f) && last == 120 && !Accept(120, .15f) && Accept(121, .33f),
                "A skipped effect cannot replay after a newer snapshot.");
        }

        private static void CheckProjectileInterpolation()
        {
            var method = typeof(CryptMarkers).GetMethod("InterpolateHazard", BindingFlags.NonPublic | BindingFlags.Static);
            var a = new CryptHazard
            {
                Kind = CryptHazardKind.Soul, ReleaseTick = 100, EndTick = 270, Direction = Vector3.forward, Position = Vector3.one
            };
            var b = a;
            b.Position += Vector3.forward * 2;
            b.Direction = Vector3.right;
            CryptHazard Sample(float t) => (CryptHazard)method.Invoke(null, new object[] { a, b, t });
            var mid = Sample(.5f);
            Check(mid.Position == a.Position + Vector3.forward && mid.Direction.x > .6f && mid.ReleaseTick == a.ReleaseTick,
                "An active soul interpolates only position and direction.");
            b.ReleaseTick++;
            Check(Sample(.5f).Position == a.Position && Sample(1f).ReleaseTick == b.ReleaseTick,
                "The slot never interpolates between two attacks.");
            b = default;
            Check(Sample(.5f).Kind == CryptHazardKind.Soul && Sample(1).Kind == CryptHazardKind.None,
                "A slot retires at its snapshot boundary.");
        }

        private static void CheckEchoAndCleanup(GameObject boss, SerializedObject marks)
        {
            var stage = EditorSceneManager.NewPreviewScene();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(boss, stage);
                var marker = instance.GetComponent<CryptMarkers>();
                var type = marker.GetType();
                type.GetMethod("Awake", flags).Invoke(marker, null);
                var rig = instance.GetComponentInChildren<CryptVfxRig>(true);
                var clip = (AnimationClip)new SerializedObject(rig).FindProperty("echoSwipe").objectReferenceValue;
                var echo = (GameObject)PrefabUtility.InstantiatePrefab(marks.FindProperty("echo").objectReferenceValue, stage);
                var pose = echo.transform.GetChild(0);
                var bones = pose.GetComponentsInChildren<Transform>(true);
                clip.SampleAnimation(pose.gameObject, clip.length * .22f);
                var rotations = bones.Select(bone => bone.localRotation).ToArray();
                clip.SampleAnimation(pose.gameObject, clip.length * .68f);
                Check(bones.Where((bone, index) => Quaternion.Angle(bone.localRotation, rotations[index]) > 3f).Count() >= 3,
                    "Echo anticipation and strike sample different poses from the existing rig.");

                var light = rig.GetComponentInChildren<Light>(true);
                light.enabled = true;
                var blade = (TrailRenderer)type.GetField("blade", flags).GetValue(marker);
                blade.emitting = true;
                var warning = CheckWarning(marker, flags);
                type.GetField("wasActive", flags).SetValue(marker, true);
                type.GetMethod("Clear", flags).Invoke(marker, null);
                Check(!light.enabled && !blade.emitting && !warning.enabled &&
                    rig.GetComponentsInChildren<ParticleSystem>(true).All(emitter => emitter.particleCount == 0),
                    "Closing the encounter removes warnings, light, trails and particles together.");
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static MeshRenderer CheckWarning(CryptMarkers marker, BindingFlags flags)
        {
            var type = marker.GetType();
            var layer = type.GetField("attackWarning", flags).GetValue(marker);
            var renderer = (MeshRenderer)layer.GetType().GetField("Renderer", flags).GetValue(layer);
            var sigils = type.GetNestedType("Sigil", BindingFlags.NonPublic);
            var properties = new MaterialPropertyBlock();
            type.GetMethod("Sector", flags).Invoke(marker, new[] { layer, Vector3.zero, Vector3.forward,
                1.45f, 360f, Enum.Parse(sigils, "Hands"), Color.white, .4f, false });
            renderer.GetPropertyBlock(properties);
            Check(renderer.enabled && Mathf.Abs(renderer.bounds.size.x - 2.9f) < .01f &&
                properties.GetVector("_Cue") == new Vector4(.4f, 0, 0, 4),
                "The hand warning uses the authored radius and anticipation phase.");

            type.GetMethod("Sector", flags).Invoke(marker, new[] { layer, Vector3.zero, Vector3.right,
                4.35f, 110f, Enum.Parse(sigils, "Sentence"), Color.white, 1f, true });
            renderer.GetPropertyBlock(properties);
            var footprint = properties.GetVector("_Footprint");
            Check(Mathf.Abs(footprint.w - Mathf.Cos(55 * Mathf.Deg2Rad)) < .001f &&
                properties.GetVector("_Cue") == new Vector4(1, 1, 1, 3),
                "The active Sentence warning uses the sector angle.");

            type.GetMethod("Rectangle", flags).Invoke(marker, new[] { layer, Vector3.zero,
                Quaternion.Euler(0, 90, 0), new Vector2(.75f, 3f), Enum.Parse(sigils, "Descent"), Color.white, .7f, false });
            renderer.GetPropertyBlock(properties);
            Check(Mathf.Abs(renderer.bounds.size.x - 6f) < .01f && Mathf.Abs(renderer.bounds.size.z - 1.5f) < .01f &&
                properties.GetVector("_Cue") == new Vector4(.7f, 0, 2, 2), "The lane warning keeps its oriented footprint.");
            return renderer;
        }
    }
}
