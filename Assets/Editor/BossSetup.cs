using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class BossSetup
    {
        public const string PrefabPath = "Assets/02_Prefabs/Bosses/AshGuardian.prefab";
        public const string DataPath = "Assets/09_Data/Bosses/AshGuardianCombat.asset";
        public const string BossPath = "Assets/09_Data/Bosses/AshGuardian.asset";

        [MenuItem("Contract Slayers/Apply v0.2 Phase 1B Data (Edit Mode)")]
        public static void ApplyPhase1BData()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Guardian data setup is edit-mode only.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(DataPath);
            Require(data != null && data.Boss != null, "Reuse the existing Guardian definitions.");
            data.Boss.MaxHealth = 2400; data.Boss.MaxPosture = 160;
            data.TransitionDuration = 1.2f;
            data.PostureBreakDuration = 3;
            data.Combo[0].Damage = 18; data.Combo[0].Timing.Windup = .60f;
            data.Combo[1].Damage = 20; data.Combo[1].Timing.Windup = .45f - data.Combo[0].Timing.Active;
            data.Combo[1].Timing.Recovery = .90f;
            data.Combo[2].Damage = 26; data.Combo[2].Timing.Windup = .82f - data.Combo[1].Timing.Active;
            data.Combo[2].Timing.Recovery = 1.35f;
            data.Thrust.Damage = 24; data.Thrust.Timing.Windup = .72f; data.Thrust.Timing.Recovery = 1.05f;
            data.Thrust.Parryable = true; data.Thrust.Unblockable = false;
            data.Overhead.Damage = 34; data.Overhead.Timing.Windup = .95f; data.Overhead.Timing.Recovery = 1.65f;
            data.Overhead.Parryable = false; data.Overhead.Unblockable = true;
            foreach (var attack in data.Combo.Concat(new[] { data.Thrust, data.Overhead })) attack.BlockCost = 30;
            data.AshWarning = data.Overhead.Timing.Windup; data.AshDuration = 2; data.AshDamage.Damage = 12;
            var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>(ExpeditionSetup.ContractPath);
            Require(contract != null && contract.Boss == data.Boss, "Reuse the existing Guardian contract identity.");
            contract.DisplayName = "Guardián de Ceniza"; contract.Difficulty = ""; contract.Conditions = "Ninguna";
            EditorUtility.SetDirty(data.Boss); EditorUtility.SetDirty(data); EditorUtility.SetDirty(contract);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var blade = root.GetComponentsInChildren<Renderer>(true).Single(r => r.name == "AshGuardianSword");
                TrialSetup.Set(root.GetComponent<BossVisuals>(), "weaponFlash", blade);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Contract Slayers/Configure Phase 3 Guardian")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Guardian setup is edit-mode only.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == TrialSetup.ScenePath && !scene.isDirty, "Open and save TestArena before configuring the Guardian.");
            foreach (var folder in new[] { "Assets/03_Materials/Bosses", "Assets/06_Audio/SFX/AshGuardian" }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var bossData = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossPath);
            if (bossData == null)
            {
                bossData = ScriptableObject.CreateInstance<BossDefinition>();
                bossData.DisplayName = "Guardián de Ceniza";
                bossData.MaxHealth = 2400;
                bossData.MaxPosture = 160;
                AssetDatabase.CreateAsset(bossData, BossPath);
            }
            var combat = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(DataPath);
            if (combat == null)
            {
                combat = ScriptableObject.CreateInstance<BossCombatDefinition>();
                combat.Boss = bossData;
                AssetDatabase.CreateAsset(combat, DataPath);
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) CreateBoss(combat);
            var session = UnityEngine.Object.FindAnyObjectByType<TrialSession>();
            Require(session != null, "The trial session is missing.");
            var spawn = GameObject.Find("AshGuardianSpawn")?.transform ?? new GameObject("AshGuardianSpawn").transform;
            spawn.SetPositionAndRotation(new Vector3(0, 0, 4), Quaternion.Euler(0, 180, 0));
            TrialSetup.Set(session, "bossPrefab", AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath));
            TrialSetup.Set(session, "bossSpawn", spawn);
            // Keep the original training assets; clear the fighting floor for the flat-arena prototype.
            foreach (var name in new[] { "BrokenPillarA", "BrokenPillarB", "LowObstacle", "WalkableRamp", "TargetPlinth" })
                GameObject.Find("ArenaGeometry/" + name)?.SetActive(false);
            GameObject.Find("TrainingEmitterSpawn/EmitterMarker")?.SetActive(false);
            GameObject.Find("DefensePracticePad")?.SetActive(false);
            ConfigureHud();
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Could not save the Guardian scene.");
            AssetDatabase.SaveAssets();
            Validate();
        }

        private static Material Material(string name, Color color, bool unlit = false)
        {
            string path = "Assets/03_Materials/Bosses/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var template = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/MVP/" + (unlit ? "CombatSignal" : "PracticeSteel") + ".mat");
            Require(template != null && template.shader != null, "Existing URP material is missing.");
            material = new Material(template) { name = name };
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Transform Part(string name, Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.layer = 2;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj.transform;
        }
        private static Transform Child(string name, Transform parent, Vector3 position)
        {
            var obj = new GameObject(name).transform;
            obj.SetParent(parent, false);
            obj.localPosition = position;
            return obj;
        }
        private static LineRenderer Line(string name, Transform parent, Material material, bool world)
        {
            var line = Child(name, parent, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = world;
            line.widthMultiplier = 0.055f;
            line.enabled = false;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        private static void CreateBoss(BossCombatDefinition data)
        {
            var armor = Material("AshIron", new Color(0.22f, 0.27f, 0.32f));
            var trim = Material("AshBrass", new Color(0.55f, 0.37f, 0.15f));
            var ember = Material("AshEmber", new Color(0.95f, 0.55f, 0.15f), true);
            var signal = Material("AshSignal", Color.white, true);
            var ash = Material("AshGround", new Color(0.32f, 0.12f, 0.045f), true);
            var root = new GameObject("AshGuardian") { layer = 2 };
            try
            {
                root.AddComponent<NetworkObject>();
                root.AddComponent<NetworkTransform>();
                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0, 1.4f, 0);
                capsule.height = 2.8f;
                capsule.radius = 0.6f;
                var rigidbody = root.AddComponent<Rigidbody>();
                rigidbody.isKinematic = true;
                rigidbody.useGravity = false;
                var body = Child("VisualRoot", root.transform, Vector3.zero);
                Part("Torso", body, PrimitiveType.Cube, new Vector3(0, 1.8f, 0), new Vector3(1.05f, 0.95f, 0.6f), armor);
                Part("Waist", body, PrimitiveType.Cube, new Vector3(0, 1.2f, 0), new Vector3(0.8f, 0.35f, 0.55f), trim);
                Part("Helmet", body, PrimitiveType.Cube, new Vector3(0, 2.6f, 0), new Vector3(0.5f, 0.55f, 0.5f), armor);
                var crest = Part("Visor", body, PrimitiveType.Cube, new Vector3(0, 2.65f, 0.27f), new Vector3(0.4f, 0.09f, 0.045f), ember);
                Part("Crest", body, PrimitiveType.Cube, new Vector3(0, 2.98f, 0), new Vector3(0.08f, 0.28f, 0.4f), trim);
                foreach (int side in new[] { -1, 1 })
                {
                    Part(side < 0 ? "LeftLeg" : "RightLeg", body, PrimitiveType.Capsule, new Vector3(side * 0.3f, 0.6f, 0), new Vector3(0.32f, 0.55f, 0.38f), armor);
                    Part(side < 0 ? "LeftBoot" : "RightBoot", body, PrimitiveType.Cube, new Vector3(side * 0.3f, 0.13f, 0.15f), new Vector3(0.4f, 0.25f, 0.65f), armor);
                    Part(side < 0 ? "LeftShoulder" : "RightShoulder", body, PrimitiveType.Sphere, new Vector3(side * 0.65f, 2.12f, 0), new Vector3(0.6f, 0.5f, 0.65f), trim);
                }
                Part("LeftArm", body, PrimitiveType.Capsule, new Vector3(-0.7f, 1.65f, 0), new Vector3(0.3f, 0.45f, 0.3f), armor);
                var weapon = Child("WeaponPivot", body, new Vector3(0.7f, 2.1f, 0));
                Part("RightArm", weapon, PrimitiveType.Capsule, new Vector3(0, -0.3f, 0), new Vector3(0.32f, 0.35f, 0.32f), armor);
                Part("Grip", weapon, PrimitiveType.Cylinder, new Vector3(0, -0.65f, 0.1f), new Vector3(0.12f, 0.28f, 0.12f), trim);
                Part("Guard", weapon, PrimitiveType.Cube, new Vector3(0, -0.32f, 0.1f), new Vector3(0.65f, 0.1f, 0.14f), trim);
                Part("GreatBlade", weapon, PrimitiveType.Cube, new Vector3(0, 0.7f, 0.1f), new Vector3(0.25f, 1.95f, 0.12f), armor);
                Part("BladeEdge", weapon, PrimitiveType.Cube, new Vector3(0.13f, 0.7f, 0.1f), new Vector3(0.025f, 1.95f, 0.13f), ember);
                var hitbox = root.AddComponent<MeleeHitbox>();
                Enemy(hitbox);
                var ashBox = Child("AshDamageOrigin", root.transform, Vector3.zero).gameObject.AddComponent<MeleeHitbox>();
                Enemy(ashBox);
                var boss = root.AddComponent<BossController>();
                TrialSetup.Set(boss, "definition", data);
                TrialSetup.Set(boss, "hitbox", hitbox);
                TrialSetup.Set(boss, "ashHitbox", ashBox);
                TrialSetup.Set(boss, "lockPoint", Child("LockPoint", root.transform, new Vector3(0, 1.8f, 0)));
                var visual = root.AddComponent<BossVisuals>();
                TrialSetup.Set(visual, "boss", boss);
                TrialSetup.Set(visual, "body", body);
                TrialSetup.Set(visual, "weaponPivot", weapon);
                TrialSetup.Set(visual, "crest", crest.GetComponent<Renderer>());
                TrialSetup.Set(visual, "attackLine", Line("AttackWarning", root.transform, signal, false));
                TrialSetup.Set(visual, "ashLine", Line("AshWarning", root.transform, signal, true));
                var surface = Part("AshSurface", root.transform, PrimitiveType.Cube, Vector3.zero, Vector3.one, ash);
                surface.gameObject.SetActive(false);
                TrialSetup.Set(visual, "ashSurface", surface);
                var cue = Child("StateCue", root.transform, new Vector3(0, 3.4f, 0)).gameObject.AddComponent<TextMeshPro>();
                cue.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                cue.fontSize = 2.5f;
                cue.alignment = TextAlignmentOptions.Center;
                cue.rectTransform.sizeDelta = new Vector2(8, 0.7f);
                cue.text = "GUARDIÁN DE CENIZA";
                TrialSetup.Set(visual, "cue", cue);
                var audio = root.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.volume = 0.3f;
                audio.spatialBlend = 0.4f;
                audio.maxDistance = 30;
                TrialSetup.Set(visual, "audioSource", audio);
                TrialSetup.Set(visual, "normalCue", Tone("Slash", 330, 1));
                TrialSetup.Set(visual, "thrustCue", Tone("Thrust", 660, 2));
                TrialSetup.Set(visual, "heavyCue", Tone("Overhead", 110, 3));
                TrialSetup.Set(visual, "impactCue", Tone("Impact", 75, 1));
                TrialSetup.Set(visual, "breakCue", Tone("Break", 880, 3));
                visual.ApplyPose(BossState.Idle, BossPattern.Combo, 0, 0, 0);
                root.GetComponent<NetworkObject>().IsSpawnable = true;
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SetLabels(prefab, new[] { "FusionPrefab" });
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void Enemy(MeleeHitbox hitbox)
        {
            var settings = new SerializedObject(hitbox);
            settings.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AudioClip Tone(string name, float frequency, int pulses)
        {
            string path = "Assets/06_Audio/SFX/AshGuardian/" + name + ".wav";
            if (!File.Exists(path))
            {
                const int rate = 22050;
                int samples = (int)(rate * 0.15f * pulses);
                using (var file = new BinaryWriter(File.Create(path)))
                {
                    file.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); file.Write(36 + samples * 2);
                    file.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); file.Write(16);
                    file.Write((short)1); file.Write((short)1); file.Write(rate); file.Write(rate * 2);
                    file.Write((short)2); file.Write((short)16);
                    file.Write(System.Text.Encoding.ASCII.GetBytes("data")); file.Write(samples * 2);
                    for (int i = 0; i < samples; i++)
                    {
                        float pulse = (i / (float)rate) % 0.15f;
                        float envelope = pulse < 0.1f ? Mathf.Sin(Mathf.PI * pulse / 0.1f) : 0;
                        file.Write((short)(Mathf.Sin(i * 2 * Mathf.PI * frequency / rate) * envelope * 12000));
                    }
                }
            }
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void ConfigureHud()
        {
            var canvas = GameObject.Find("TrialHUD").transform;
            var hud = canvas.GetComponent<TrialHud>();
            var topRight = new Vector2(1, 1);
            var training = canvas.GetComponentsInChildren<TextMeshProUGUI>(true).Single(t => t.name == "TrainingStatus");
            training.text = "Guardián de Ceniza\nVIDA 900/900 · FASE 1\nPOSTURA 0/100";
            training.rectTransform.sizeDelta = new Vector2(500, 100);
            training.rectTransform.anchoredPosition = new Vector2(-40, -35);
            var posture = canvas.GetComponentsInChildren<UnityEngine.UI.Slider>(true).SingleOrDefault(t => t.name == "BossPosture") ??
                TrialSetup.Bar("BossPosture", canvas, topRight, new Vector2(-40, -180), new Vector2(460, 18), new Color(0.8f, 0.65f, 0.3f));
            posture.value = 0;
            TrialSetup.Set(hud, "bossPostureBar", posture);
            var cue = canvas.GetComponentsInChildren<TextMeshProUGUI>(true).SingleOrDefault(t => t.name == "BossCue") ??
                TrialSetup.Text("BossCue", "", canvas, topRight, new Vector2(-40, -215), new Vector2(460, 150), 21);
            cue.textWrappingMode = TextWrappingModes.Normal;
            TrialSetup.Set(hud, "bossCueText", cue);
            var menus = canvas.Find("TrialMenus");
            menus.Find("CombatTestMenu").gameObject.SetActive(false);
            var menu = menus.Find("TrialMenu").GetComponent<RectTransform>();
            menu.anchoredPosition = Vector2.zero;
            menu.Find("Title").GetComponent<TextMeshProUGUI>().text = "GUARDIÁN DE CENIZA";
            menu.Find("ResetHunter/Label").GetComponent<TextMeshProUGUI>().text = "Reintentar encuentro";
            menu.Find("Note").GetComponent<TextMeshProUGUI>().text = "La simulación sigue activa en el menú.\nReintentar restaura ambos combatientes.\nSin recompensas ni guardado.";
            canvas.GetComponentsInChildren<TextMeshProUGUI>(true).Single(t => t.name == "Controls").text =
                "WASD Mover · Ratón Cámara · Central Fijar · Shift Correr\nLMB Ligero · Shift+LMB Pesado · Espacio Esquiva · RMB Bloqueo/Parry · Q Curar · Esc Menú";
            if (canvas.Find("EncounterResult") == null)
            {
                var panel = TrialSetup.Rect("EncounterResult", canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 300));
                panel.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.035f, 0.045f, 0.055f, 0.97f);
                var label = TrialSetup.Text("Result", "RESULTADO", panel, new Vector2(0.5f, 1), new Vector2(0, -35), new Vector2(700, 120), 28);
                label.alignment = TextAlignmentOptions.Center;
                TrialSetup.Set(hud, "resultPanel", panel.gameObject);
                TrialSetup.Set(hud, "resultText", label);
                TrialSetup.Set(hud, "retryButton", TrialSetup.Button("Retry", "Reintentar", panel, -205));
                panel.gameObject.SetActive(false);
            }
        }

        [MenuItem("Contract Slayers/Validate Phase 3 (Edit Mode)")]
        public static void Validate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation is edit-mode only.");
            Require(SceneManager.GetActiveScene().path == TrialSetup.ScenePath, "Open TestArena before validation.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(DataPath);
            BossRuleChecks.Run(data, AssetDatabase.LoadAssetAtPath<CombatDefinition>(CombatSetup.DataPath));
            foreach (var path in new[] { PrefabPath, TrialSetup.PrefabPath })
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(root != null && Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(path, out _), "Unregistered prefab: " + path);
                var obj = root.GetComponent<NetworkObject>();
                Require(root.GetComponentsInChildren<NetworkBehaviour>(true).All(b => obj.NetworkedBehaviours.Contains(b)), "Unbaked behaviour: " + path);
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true)) CheckReferences(component);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Require(prefab.GetComponentsInChildren<Collider>(true).Length == 1, "Boss visuals must have no contact-damage colliders.");
            Require(prefab.GetComponent<NetworkTransform>() != null && prefab.GetComponent<Rigidbody>().isKinematic, "Boss movement replication is incomplete.");
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true)) CheckReferences(component);
            Require(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "No runner may be started by validation.");
            Require(UnityEngine.Object.FindAnyObjectByType<TrialSession>().IsBossTrial, "Trial is not configured for the boss.");
            Require(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == TrialSetup.ScenePath), "TestArena must remain available for focused combat checks.");
            Debug.Log("Phase 3 edit-mode checks passed: boss data, defense rules, phase boundaries, posture, hazard geometry, serialized references and Fusion prefab baking. No gameplay was run.");
        }

        private static void CheckReferences(MonoBehaviour component)
        {
            Require(component != null, "Missing script.");
            if (component.GetType().Namespace != "ContractSlayers") return;
            var property = new SerializedObject(component).GetIterator();
            while (property.NextVisible(true))
            {
                // Fusion serializes a null backing field for this runtime-acquired network target.
                if (TrialSetup.IsOptionalReference(component, property.propertyPath)) continue;
                if (property.propertyType == SerializedPropertyType.ObjectReference)
                    Require(property.objectReferenceValue != null, "Missing reference: " + component.GetType().Name + "." + property.propertyPath);
            }
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
