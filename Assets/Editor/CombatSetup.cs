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
    public static class CombatSetup
    {
        public const string DataPath = "Assets/09_Data/Combat/HunterCombat.asset";
        public const string DummyPath = "Assets/02_Prefabs/Combat/TrainingDummy.prefab";
        public const string EmitterPath = "Assets/02_Prefabs/Combat/TrainingEmitter.prefab";

        [MenuItem("Contract Slayers/Configure Phase 2 Combat")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Combat setup is edit-mode only.");
            Require(SceneManager.GetActiveScene().path == TrialSetup.ScenePath && !SceneManager.GetActiveScene().isDirty,
                "Open and save TestArena before configuring combat.");
            Require(GameObject.Find("TrialHUD").transform.Find("TrialMenus") == null, "Phase 2 is already configured. Edit existing assets in place.");
            Directory.CreateDirectory("Assets/09_Data/Combat");
            AssetDatabase.Refresh();
            var data = AssetDatabase.LoadAssetAtPath<CombatDefinition>(DataPath);
            if (data == null) { data = ScriptableObject.CreateInstance<CombatDefinition>(); AssetDatabase.CreateAsset(data, DataPath); }
            var steel = Material("PracticeSteel", new Color(0.65f, 0.72f, 0.8f));
            var leather = Material("PracticeLeather", new Color(0.22f, 0.13f, 0.1f));
            var gold = Material("PracticeTarget", new Color(0.7f, 0.45f, 0.15f));
            var signal = Material("CombatSignal", Color.white, true);
            ConfigureHunter(data, signal);
            CreateDummy(data, gold);
            CreateEmitter(data, steel, signal);
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            var session = UnityEngine.Object.FindAnyObjectByType<TrialSession>();
            var anchor = GameObject.Find("StationaryTarget");
            anchor.GetComponent<Renderer>().enabled = false;
            anchor.GetComponent<Collider>().enabled = false;
            anchor.transform.position = new Vector3(0, 0.3f, 7);
            anchor.transform.localScale = Vector3.one;
            anchor.transform.Find("LockPoint").localPosition = new Vector3(0, 1.8f, 0);
            var emitterSpawn = new GameObject("TrainingEmitterSpawn").transform;
            emitterSpawn.SetPositionAndRotation(new Vector3(0, 0, -4), Quaternion.Euler(0, 180, 0));
            var marker = Primitive("EmitterMarker", emitterSpawn, PrimitiveType.Cylinder, new Vector3(0, 0.025f, 0), new Vector3(1.6f, 0.02f, 1.6f), gold);
            var pad = Primitive("DefensePracticePad", null, PrimitiveType.Cylinder, new Vector3(0, 0.025f, -7.5f), new Vector3(1.8f, 0.02f, 1.8f), leather);
            TrialSetup.Set(session, "dummyPrefab", AssetDatabase.LoadAssetAtPath<NetworkObject>(DummyPath));
            TrialSetup.Set(session, "emitterPrefab", AssetDatabase.LoadAssetAtPath<NetworkObject>(EmitterPath));
            TrialSetup.Set(session, "trainingSpawn", anchor.transform);
            TrialSetup.Set(session, "emitterSpawn", emitterSpawn);
            ConfigureHud();
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            EditorSceneManager.SaveScene(session.gameObject.scene);
            AssetDatabase.SaveAssets();
            Validate();
        }

        private static Material Material(string name, Color color, bool unlit = false)
        {
            string path = $"Assets/03_Materials/MVP/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Simple Lit");
            Require(shader != null, "The required installed URP shader is missing.");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject Primitive(string name, Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.layer = 2;
            return go;
        }

        private static Transform HandAnchor(GameObject root, string bone, string name)
        {
            var hand = root.GetComponentsInChildren<Transform>(true).Single(t => t.name == bone);
            var anchor = new GameObject(name).transform;
            anchor.SetParent(hand, false);
            anchor.SetPositionAndRotation(hand.position, root.transform.rotation);
            var scale = hand.lossyScale;
            anchor.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
            return anchor;
        }

        private static void ConfigureHunter(CombatDefinition data, Material signal)
        {
            var root = PrefabUtility.LoadPrefabContents(TrialSetup.PrefabPath);
            try
            {
                var hitbox = root.GetComponent<MeleeHitbox>() ?? root.AddComponent<MeleeHitbox>();
                var hunter = root.GetComponent<HunterController>();
                TrialSetup.Set(hunter, "combat", data);
                TrialSetup.Set(hunter, "hitbox", hitbox);
                var sword = HandAnchor(root, "mixamorig:RightHand", "PracticeSwordPivot");
                var shield = HandAnchor(root, "mixamorig:LeftHand", "PracticeShieldPivot");
                foreach (var weapon in new[] { ("Sword", sword), ("Shield", shield) })
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/02_Prefabs/Weapons/{weapon.Item1}.prefab");
                    Require(prefab != null, weapon.Item1 + " equipment prefab is missing.");
                    PrefabUtility.InstantiatePrefab(prefab, weapon.Item2);
                }
                var ring = Primitive("ActionIndicator", root.transform, PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0), new Vector3(1, 0.015f, 1), signal).GetComponent<Renderer>();
                ring.enabled = false;
                var visuals = root.AddComponent<HunterCombatVisuals>();
                TrialSetup.Set(visuals, "hunter", hunter);
                TrialSetup.Set(visuals, "swordPivot", sword);
                TrialSetup.Set(visuals, "shieldPivot", shield);
                TrialSetup.Set(visuals, "actionRing", ring);
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root);
                PrefabUtility.SaveAsPrefabAsset(root, TrialSetup.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void CreateDummy(CombatDefinition data, Material material)
        {
            var root = new GameObject("TrainingDummy") { layer = 2 };
            try
            {
                root.AddComponent<NetworkObject>();
                var body = Primitive("Body", root.transform, PrimitiveType.Capsule, new Vector3(0, 1.25f, 0), new Vector3(1.2f, 1.25f, 1.2f), material);
                Primitive("Crossbar", root.transform, PrimitiveType.Cube, new Vector3(0, 1.65f, 0), new Vector3(2, 0.16f, 0.2f), material);
                var collider = root.AddComponent<CapsuleCollider>();
                collider.center = new Vector3(0, 1.25f, 0);
                collider.height = 2.5f;
                collider.radius = 0.6f;
                var dummy = root.AddComponent<TrainingDummy>();
                TrialSetup.Set(dummy, "definition", data);
                TrialSetup.Set(dummy, "body", body.GetComponent<Renderer>());
                SaveNetworkPrefab(root, DummyPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void CreateEmitter(CombatDefinition data, Material material, Material signal)
        {
            var root = new GameObject("TrainingEmitter") { layer = 2 };
            try
            {
                root.AddComponent<NetworkObject>();
                Primitive("EmitterBody", root.transform, PrimitiveType.Cylinder, new Vector3(0, 0.6f, 0), new Vector3(0.65f, 0.6f, 0.65f), material);
                Primitive("DirectionArrow", root.transform, PrimitiveType.Cube, new Vector3(0, 1, 0.5f), new Vector3(0.18f, 0.15f, 1), material);
                var collider = root.AddComponent<CapsuleCollider>();
                collider.center = new Vector3(0, 0.6f, 0);
                collider.height = 1.2f;
                collider.radius = 0.325f;
                var hitbox = root.AddComponent<MeleeHitbox>();
                var settings = new SerializedObject(hitbox);
                settings.FindProperty("team").enumValueIndex = (int)CombatTeam.Enemies;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var line = new GameObject("AttackTelegraph").AddComponent<LineRenderer>();
                line.transform.SetParent(root.transform, false);
                line.useWorldSpace = false;
                line.widthMultiplier = 0.065f;
                line.sharedMaterial = signal;
                line.enabled = false;
                var emitter = root.AddComponent<TrainingEmitter>();
                TrialSetup.Set(emitter, "definition", data);
                TrialSetup.Set(emitter, "hitbox", hitbox);
                TrialSetup.Set(emitter, "telegraph", line);
                SaveNetworkPrefab(root, EmitterPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void SaveNetworkPrefab(GameObject root, string path)
        {
            root.GetComponent<NetworkObject>().IsSpawnable = true;
            new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.SetLabels(prefab, new[] { "FusionPrefab" });
        }

        private static void ConfigureHud()
        {
            var canvas = GameObject.Find("TrialHUD").transform;
            var hud = canvas.GetComponent<TrialHud>();
            var topLeft = new Vector2(0, 1);
            TrialSetup.Set(hud, "combatText", TrialSetup.Text("CombatStatus", "CURAS  3/3\nDisponible", canvas, topLeft, new Vector2(40, -205), new Vector2(600, 110), 22));
            TrialSetup.Set(hud, "trainingText", TrialSetup.Text("TrainingStatus", "MUÑECO  300/300\nEsc: solicitar golpe de prueba", canvas,
                new Vector2(1, 1), new Vector2(-40, -40), new Vector2(460, 90), 22));
            TrialSetup.Set(hud, "dummyHealthBar", TrialSetup.Bar("DummyHealth", canvas, new Vector2(1, 1), new Vector2(-40, -145), new Vector2(460, 24), new Color(0.65f, 0.43f, 0.15f)));
            var controls = canvas.GetComponentsInChildren<TextMeshProUGUI>(true).Single(t => t.name == "Controls");
            controls.text = "WASD Mover · Ratón Cámara · Central Fijar · Shift Correr\nLMB Ligero · Shift+LMB Pesado · Espacio Esquiva · RMB Bloqueo/Parry · Q Curar · Esc Pruebas";
            controls.rectTransform.sizeDelta = new Vector2(1800, 65);
            controls.fontSize = 21;
            controls.alignment = TextAlignmentOptions.Center;
            var menu = canvas.Find("TrialMenu").GetComponent<RectTransform>();
            var wrapper = TrialSetup.Rect("TrialMenus", canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060, 650));
            menu.SetParent(wrapper, false);
            menu.anchoredPosition = new Vector2(-270, 0);
            menu.Find("Note").GetComponent<TextMeshProUGUI>().text = "La simulación sigue activa en el menú.\nRestaurar también reinicia muñeco, emisor y cargas.\nSin salas online ni guardado.";
            TrialSetup.Set(hud, "menu", wrapper.gameObject);
            var panel = TrialSetup.Rect("CombatTestMenu", wrapper, new Vector2(0.5f, 0.5f), new Vector2(270, 0), new Vector2(520, 650));
            panel.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.045f, 0.06f, 0.085f, 0.97f);
            TrialSetup.Text("Title", "PRUEBAS DE COMBATE", panel, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(440, 45), 28);
            TrialSetup.Set(hud, "normalAttackButton", TrialSetup.Button("Normal", "Emitir golpe normal", panel, -100));
            TrialSetup.Set(hud, "parryableAttackButton", TrialSetup.Button("Parryable", "Emitir golpe parryable", panel, -170));
            TrialSetup.Set(hud, "unblockableAttackButton", TrialSetup.Button("Unblockable", "Emitir golpe imbloqueable", panel, -240));
            TrialSetup.Set(hud, "areaAttackButton", TrialSetup.Button("Area", "Emitir área imbloqueable", panel, -310));
            TrialSetup.Text("Instructions", "Defensa: vuelve al círculo próximo al spawn.\nMira hacia el emisor para bloquear o hacer parry.\nEl golpe llega tras 1,2 s de preparación.\nCada botón cierra el menú y emite un solo golpe.\n\nCombo: pulsa al ver ENCADENAR.\nQ cura; recibir daño interrumpe la curación.\nA cero de vida: Esc y Restaurar.", panel,
                new Vector2(0.5f, 1), new Vector2(0, -395), new Vector2(440, 210), 20);
        }

        [MenuItem("Contract Slayers/Validate Phase 2 (Edit Mode)")]
        public static void Validate()
        {
            TrialSetup.Validate();
            var data = AssetDatabase.LoadAssetAtPath<CombatDefinition>(DataPath);
            Require(data != null && data.LightAttacks.Length == 3 && data.LightAttacks.All(a => a.StaminaCost == 12) &&
                data.HeavyAttack.StaminaCost == 25 && data.DodgeCost == 22 && data.Dodge.Active == 0.25f && data.ParryWindow == 0.15f &&
                data.HealingCharges == 3 && data.HealingFraction == 0.4f, "Combat defaults do not match phase 2 requirements.");
            foreach (var path in new[] { TrialSetup.PrefabPath, DummyPath, EmitterPath })
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(root != null && Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(path, out _), "Unregistered combat prefab: " + path);
                var obj = root.GetComponent<NetworkObject>();
                Require(root.GetComponentsInChildren<NetworkBehaviour>(true).All(n => obj.NetworkedBehaviours.Contains(n)), "Network behaviour not baked: " + path);
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    Require(component != null, "Missing script: " + path);
                    if (component.GetType().Namespace != "ContractSlayers") continue;
                    var property = new SerializedObject(component).GetIterator();
                    while (property.NextVisible(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference && !TrialSetup.IsOptionalReference(component, property.propertyPath))
                            Require(property.objectReferenceValue != null, "Missing prefab reference: " + component.GetType().Name + "." + property.propertyPath);
                }
                Require(root.GetComponentsInChildren<Collider>(true).All(c => c.transform == root.transform), "Visual equipment must not add damage or physics colliders.");
            }
            CombatRuleChecks.Run(data);
            var hunter = AssetDatabase.LoadAssetAtPath<GameObject>(TrialSetup.PrefabPath);
            foreach (var weapon in new[] { "Sword", "Shield" })
            {
                var pivot = hunter.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Practice" + weapon + "Pivot");
                Require(pivot.parent.name == (weapon == "Sword" ? "mixamorig:RightHand" : "mixamorig:LeftHand"),
                    weapon + " must follow the Mixamo hand bone.");
                Require(pivot.childCount == 1 && PrefabUtility.GetCorrespondingObjectFromSource(pivot.GetChild(0).gameObject) ==
                    AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/02_Prefabs/Weapons/{weapon}.prefab"), weapon + " prefab is not equipped.");
                Require(pivot.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m =>
                    m != null && m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline/") &&
                    m.GetTexture("_BaseMap") != null)), weapon + " materials are incomplete.");
            }
            Debug.Log("Phase 2 edit-mode checks passed: combat data, references, baked prefabs and pure combat rules. Gameplay was not run.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
