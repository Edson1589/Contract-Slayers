using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class BeastSetup
    {
        public const string ArenaPath = "Assets/00_Scenes/Arenas/Heath.unity";
        public const string PrefabPath = "Assets/02_Prefabs/Bosses/HeathFang.prefab";
        public const string DataPath = "Assets/09_Data/Bosses/HeathFangCombat.asset";
        public const string BossPath = "Assets/09_Data/Bosses/HeathFang.asset";
        private const string ArtPath = "Assets/05_Art/Characters/HeathFang";

        [MenuItem("Contract Slayers/Adapt v0.2 Phase 4A Data")]
        public static void AdaptPhase4A()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 4A adaptation requires Edit Mode.");
            var boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossPath);
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(DataPath);
            Require(boss != null && data != null && AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null,
                "Adapt the existing heath encounter; do not replace its authored assets.");
            boss.MaxHealth = 2650; boss.MaxPosture = 165;
            data.TransitionDuration = 1.2f; data.SequencePause = 0;
            data.Charge.Damage = 30; data.Charge.Timing.Windup = .78f; data.Charge.Timing.Recovery = 1.30f; data.ChargeLinkRecovery = .65f;
            data.Bites[0].Damage = 15; data.Bites[0].Timing.Windup = .48f; data.Bites[0].Timing.Recovery = 0;
            data.Bites[1].Damage = 19; data.Bites[1].Timing.Windup = .40f - data.Bites[0].Timing.Active; data.Bites[1].Timing.Recovery = .95f;
            data.Tail.Damage = 23; data.Tail.Timing.Windup = .66f; data.Tail.Timing.Recovery = 1.10f;
            data.Leap.Damage = 33; data.Leap.Timing.Windup = .90f; data.Leap.Timing.Recovery = 1.45f; data.LeapFlightSeconds = .60f;
            EditorUtility.SetDirty(boss); EditorUtility.SetDirty(data);
            CampaignSetup.Apply();
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var view = root.GetComponentInChildren<UiUpgradeView>(true);
                UiSmithSetup.ConfigureHeathOption(view);
                UiJournalSetup.ConfigureHeathTechnique(view);
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Phase4A data adapted: original heath arena/model/animation retained; five contracts, Heath balance and UI options saved. No runner or personal profile used.");
        }

        [MenuItem("Contract Slayers/Configure Phase 9 Heath Encounter")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Heath setup is edit-mode only.");
            var previous = SceneManager.GetActiveScene();
            Directory.CreateDirectory(ArtPath);
            AssetDatabase.Refresh();
            var boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossPath);
            if (boss == null)
            {
                boss = ScriptableObject.CreateInstance<BossDefinition>(); boss.DisplayName = "Colmillo del Brezal"; boss.MaxHealth = 1050; boss.MaxPosture = 110;
                AssetDatabase.CreateAsset(boss, BossPath);
            }
            var combat = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(DataPath);
            if (combat == null)
            {
                combat = ScriptableObject.CreateInstance<BossCombatDefinition>(); combat.Boss = boss; combat.Family = BossFamily.Quadruped;
                combat.DetectionRange = 60; combat.MoveSpeed = 3.5f; combat.TurnSpeed = 150; combat.PreferredDistance = 2.6f;
                AssetDatabase.CreateAsset(combat, DataPath);
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                var staging = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                try { SceneManager.SetActiveScene(staging); CreateBeast(combat); }
                finally { EditorSceneManager.CloseScene(staging, true); SceneManager.SetActiveScene(previous); }
            }
            CreateArena();
            for (int difficulty = 0; difficulty < 1; difficulty++)
            {
                string path = "Assets/09_Data/Contracts/" + CampaignRules.ContractId(2, difficulty) + ".asset";
                var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>(path);
                Require(contract != null, "Phase 8 contract catalog is required.");
                contract.Boss = boss; contract.EncounterPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath);
                contract.ArenaScenePath = ArenaPath; contract.ArenaDisplayName = "Claro del Brezal";
                EditorUtility.SetDirty(contract);
            }
            var entries = EditorBuildSettings.scenes;
            if (!entries.Any(s => s.path == ArenaPath)) EditorBuildSettings.scenes = entries.Concat(new[] { new EditorBuildSettingsScene(ArenaPath, true) }).ToArray();
            else Require(entries.Any(s => s.path == ArenaPath && s.enabled), "Enable the existing heath scene in the scene list.");
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            AssetDatabase.SaveAssets();
            SceneManager.SetActiveScene(previous);
            Debug.Log("Phase 9 authored assets configured: heath clearing, quadruped prefab, normal/difficult contracts. No profile, player, runner or build was started.");
        }

        private static Material Mat(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);
        private static Transform Child(string name, Transform parent, Vector3 position)
        {
            var child = new GameObject(name).transform; child.SetParent(parent, false); child.localPosition = position; return child;
        }
        private static Mesh Shape(string name, bool cone)
        {
            string path = ArtPath + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            var shape = cone ? ShapeGenerator.GenerateCone(PivotLocation.Center, .5f, 1, 6) : ShapeGenerator.GenerateIcosahedron(PivotLocation.Center, .5f, 1);
            try
            {
                foreach (var face in shape.faces) face.smoothingGroup = 0;
                shape.ToMesh(); shape.Refresh();
                mesh = UnityEngine.Object.Instantiate(shape.GetComponent<MeshFilter>().sharedMesh); mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path); return mesh;
            }
            finally { UnityEngine.Object.DestroyImmediate(shape.gameObject); }
        }
        private static Transform Part(string name, Transform parent, Vector3 position, Vector3 scale, Mesh mesh, Material material)
        {
            var part = Child(name, parent, position); part.localScale = scale; part.gameObject.layer = 2;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }
        private static LineRenderer Line(string name, Transform parent)
        {
            var line = Child(name, parent, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = Mat("Assets/03_Materials/Bosses/AshSignal.mat"); line.useWorldSpace = true; line.widthMultiplier = .08f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.enabled = false; return line;
        }
        private static void Enemy(MeleeHitbox hitbox)
        {
            var settings = new SerializedObject(hitbox); settings.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies; settings.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void CreateBeast(BossCombatDefinition data)
        {
            var fur = Mat("Assets/03_Materials/Bosses/AshIron.mat");
            var mane = Mat("Assets/03_Materials/MVP/PracticeLeather.mat");
            var bone = Mat("Assets/03_Materials/MVP/MutedGold.mat");
            var glow = Mat("Assets/03_Materials/Bosses/AshEmber.mat");
            Mesh ico = Shape("LowPolyMass", false), cone = Shape("LowPolyFang", true);
            var root = new GameObject("HeathFang") { layer = 2 };
            try
            {
                root.AddComponent<NetworkObject>(); root.AddComponent<NetworkTransform>();
                var capsule = root.AddComponent<CapsuleCollider>(); capsule.direction = 2; capsule.center = new Vector3(0, .95f, 0);
                capsule.radius = data.BodyRadius; capsule.height = 2 * (data.BodyRadius + data.BodyHalfLength);
                var rigidbody = root.AddComponent<Rigidbody>(); rigidbody.isKinematic = true; rigidbody.useGravity = false;
                var body = Child("VisualRoot", root.transform, Vector3.zero);
                Part("Ribcage", body, new Vector3(0, 1.35f, -.1f), new Vector3(2.1f, 1.9f, 3.5f), ico, fur);
                Part("Shoulders", body, new Vector3(0, 1.6f, .65f), new Vector3(2.3f, 2.2f, 2.2f), ico, mane);
                Part("Hindquarters", body, new Vector3(0, 1.2f, -1.25f), new Vector3(1.8f, 1.7f, 1.7f), ico, fur);
                Part("Head", body, new Vector3(0, 1.75f, 1.35f), new Vector3(1.4f, 1.25f, 1.55f), ico, fur);
                Part("Muzzle", body, new Vector3(0, 1.5f, 2.05f), new Vector3(1.15f, .7f, 1.25f), ico, fur);
                Part("Nose", body, new Vector3(0, 1.55f, 2.62f), new Vector3(.7f, .4f, .2f), ico, mane);
                var jaw = Child("JawPivot", body, new Vector3(0, 1.15f, 1.5f));
                Part("LowerJaw", jaw, new Vector3(0, 0, .65f), new Vector3(1.05f, .4f, 1.5f), ico, mane);
                var eyes = Part("Eyes", body, new Vector3(0, 1.92f, 1.95f), new Vector3(1.05f, .15f, .18f), ico, glow);
                foreach (int side in new[] { -1, 1 })
                {
                    var ear = Part("Ear" + side, body, new Vector3(side * .5f, 2.45f, 1.15f), new Vector3(.45f, .9f, .5f), cone, mane);
                    ear.localRotation = Quaternion.Euler(0, 0, side * -25);
                    var fang = Part("Fang" + side, jaw, new Vector3(side * .54f, .35f, .9f), new Vector3(.3f, 1.1f, .3f), cone, bone);
                    fang.localRotation = Quaternion.Euler(-18, 0, side * -15);
                }
                for (int i = 0; i < 5; i++)
                    Part("ManeSpine" + i, body, new Vector3(0, 2.35f - i * .12f, .7f - i * .48f), new Vector3(.4f, .8f, .5f), cone, mane);
                var legs = new Transform[4];
                for (int i = 0; i < 4; i++)
                {
                    var leg = Child("LegPivot" + i, body, new Vector3(i % 2 == 0 ? -.75f : .75f, 1.1f, i < 2 ? .85f : -1.15f)); legs[i] = leg;
                    Part("Shin", leg, new Vector3(0, -.35f, 0), new Vector3(.65f, 1.1f, .7f), ico, fur);
                    Part("Paw", leg, new Vector3(0, -.95f, .15f), new Vector3(.65f, .35f, .85f), ico, mane);
                    for (int claw = -1; claw <= 1; claw++)
                    {
                        var toe = Part("Claw" + claw, leg, new Vector3(claw * .18f, -.95f, .55f), new Vector3(.12f, .4f, .12f), cone, bone);
                        toe.localRotation = Quaternion.Euler(90, 0, 0);
                    }
                }
                var tail = Child("TailPivot", body, new Vector3(0, 1.5f, -1.65f));
                Part("Tail", tail, new Vector3(0, 0, -.9f), new Vector3(.42f, .42f, 2.1f), ico, mane);
                Part("TailTip", tail, new Vector3(0, 0, -1.9f), new Vector3(.65f, .65f, .8f), ico, fur);
                var hitbox = root.AddComponent<MeleeHitbox>(); Enemy(hitbox);
                var secondary = Child("SecondaryDamageOrigin", root.transform, Vector3.zero).gameObject.AddComponent<MeleeHitbox>(); Enemy(secondary);
                var controller = root.AddComponent<BossController>();
                TrialSetup.Set(controller, "definition", data); TrialSetup.Set(controller, "hitbox", hitbox); TrialSetup.Set(controller, "ashHitbox", secondary);
                TrialSetup.Set(controller, "lockPoint", Child("LockPoint", body, new Vector3(0, 1.8f, .5f)));
                var visuals = root.AddComponent<BeastVisuals>();
                TrialSetup.Set(visuals, "boss", controller); TrialSetup.Set(visuals, "body", body); TrialSetup.Set(visuals, "jaw", jaw); TrialSetup.Set(visuals, "tail", tail);
                TrialSetup.Set(visuals, "eyes", eyes.GetComponent<Renderer>()); TrialSetup.Set(visuals, "warning", Line("AttackBoundary", root.transform));
                TrialSetup.Set(visuals, "direction", Line("ChargeArrow", root.transform));
                var fields = new SerializedObject(visuals); var array = fields.FindProperty("legs"); array.arraySize = legs.Length;
                for (int i = 0; i < legs.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = legs[i]; fields.ApplyModifiedPropertiesWithoutUndo();
                var text = Child("StateCue", root.transform, new Vector3(0, 3.5f, 0)).gameObject.AddComponent<TextMeshPro>();
                text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                text.fontSize = 2.2f; text.alignment = TextAlignmentOptions.Center; text.rectTransform.sizeDelta = new Vector2(12, 1); text.text = "COLMILLO DEL BREZAL";
                TrialSetup.Set(visuals, "cue", text);
                var audio = root.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.volume = .3f; audio.spatialBlend = .4f; audio.maxDistance = 45;
                TrialSetup.Set(visuals, "audioSource", audio);
                string folder = "Assets/06_Audio/SFX/AshGuardian/";
                TrialSetup.Set(visuals, "chargeCue", AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "Overhead.wav"));
                TrialSetup.Set(visuals, "biteCue", AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "Slash.wav"));
                TrialSetup.Set(visuals, "tailCue", AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "Thrust.wav"));
                TrialSetup.Set(visuals, "impactCue", AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "Impact.wav"));
                TrialSetup.Set(visuals, "breakCue", AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "Break.wav"));
                root.AddComponent<SessionAudioVolume>(); root.GetComponent<NetworkObject>().IsSpawnable = true;
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath); AssetDatabase.SetLabels(prefab, new[] { "FusionPrefab" });
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, string material, bool collision = true)
        {
            var mesh = ShapeGenerator.GenerateCube(PivotLocation.Center, size); mesh.name = name; mesh.transform.SetParent(parent, false); mesh.transform.localPosition = position;
            mesh.GetComponent<Renderer>().sharedMaterial = Mat("Assets/03_Materials/MVP/" + material + ".mat");
            if (collision) { if (mesh.GetComponent<BoxCollider>() == null) mesh.gameObject.AddComponent<BoxCollider>(); }
            else { foreach (var c in mesh.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c); mesh.gameObject.layer = 2; }
            return mesh.gameObject;
        }
        private static void CreateArena()
        {
            var previous = SceneManager.GetActiveScene();
            Require(!SceneManager.GetSceneByPath(ArenaPath).isLoaded, "Close the heath scene before configuring its saved content.");
            var scene = File.Exists(ArenaPath) ? EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive) :
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var existing = scene.GetRootGameObjects();
                if (existing.Any(r => r.GetComponent<ExpeditionScene>() != null)) return;
                Require(existing.All(r => r.name == "Main Camera" || r.name == "Directional Light"), "Preserve non-template heath content; merge it explicitly.");
                foreach (var item in existing) UnityEngine.Object.DestroyImmediate(item);
                var root = new GameObject("HeathClearing").transform;
                Box("ClearingFloor", root, new Vector3(0, -.5f, -3), new Vector3(46, 1, 54), "AshStone");
                Box("NorthRidge", root, new Vector3(0, 1, 23), new Vector3(46, 2, 1), "PracticeLeather");
                Box("WestRidge", root, new Vector3(-23, 1, -3), new Vector3(1, 2, 54), "PracticeLeather");
                Box("EastRidge", root, new Vector3(23, 1, -3), new Vector3(1, 2, 54), "PracticeLeather");
                Box("SouthRidge", root, new Vector3(0, 1, -30), new Vector3(46, 2, 1), "PracticeLeather");
                var context = root.gameObject.AddComponent<ExpeditionScene>();
                context.HunterSpawn = Child("HunterSpawn", root, new Vector3(0, .15f, -25));
                context.BossSpawn = Child("HeathFangSpawn", root, new Vector3(0, 0, 7)); context.BossSpawn.localRotation = Quaternion.Euler(0, 180, 0);
                context.Threshold = Child("EncounterThreshold", root, new Vector3(0, 1.5f, -19)).gameObject.AddComponent<BoxCollider>();
                context.Threshold.size = new Vector3(45, 3, 1); context.Threshold.isTrigger = true;
                context.ArenaGate = Box("ArenaGate", root, new Vector3(0, 1.5f, -20.2f), new Vector3(45, 3, .3f), "DarkIron").GetComponent<BoxCollider>();
                context.ArenaGate.GetComponent<Renderer>().enabled = false; context.ArenaGate.enabled = false;
                Box("EntryStripe", root, new Vector3(0, .035f, -19), new Vector3(45, .04f, .3f), "MutedGold", false);
                foreach (int side in new[] { -1, 1 })
                {
                    Box("EntryPost" + side, root, new Vector3(side * 6, 1.5f, -19), new Vector3(.65f, 3, .65f), "PracticeLeather");
                    for (int i = 0; i < 5; i++)
                    {
                        var stump = Box("BoundaryRoot" + side + "_" + i, root, new Vector3(side * 21, .4f, -13 + i * 7), new Vector3(2.2f, .8f, 2.8f), "PracticeLeather");
                        stump.transform.localRotation = Quaternion.Euler(0, i * 23, 0);
                        Box("RuinedStone" + side + "_" + i, root, new Vector3(side * 20.5f, .25f, -10 + i * 7), new Vector3(1.4f, .5f, 1.2f), "DarkIron");
                    }
                }
                var title = Child("EntranceSign", root, new Vector3(0, 3.7f, -19)).gameObject.AddComponent<TextMeshPro>();
                title.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                title.fontSize = 3; title.alignment = TextAlignmentOptions.Center; title.rectTransform.sizeDelta = new Vector2(14, 1.5f);
                title.text = "COLMILLO DEL BREZAL\nCruza el umbral"; title.transform.rotation = Quaternion.Euler(0, 180, 0);
                var light = Child("HeathSun", root, Vector3.zero).gameObject.AddComponent<Light>(); light.type = LightType.Directional;
                light.intensity = 1.5f; light.color = new Color(.9f, .96f, .86f); light.transform.rotation = Quaternion.Euler(55, -30, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.5f, .55f, .5f);
                var camera = Child("ArenaPreviewCamera", root, new Vector3(29, 34, -43)).gameObject.AddComponent<Camera>();
                camera.transform.LookAt(new Vector3(0, 0, -2)); camera.enabled = false;
                Require(EditorSceneManager.SaveScene(scene, ArenaPath), "Could not save the heath arena.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }
        private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
