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
    public static class FinalBossSetup
    {
        public const string CryptPath = "Assets/00_Scenes/Arenas/Crypt.unity";
        public const string ThronePath = "Assets/00_Scenes/Arenas/RuinThrone.unity";
        public const string ExecutionerPrefab = "Assets/02_Prefabs/Bosses/CryptExecutioner.prefab";
        public const string SovereignPrefab = "Assets/02_Prefabs/Bosses/RuinSovereign.prefab";
        public const string ExecutionerData = "Assets/09_Data/Bosses/CryptExecutionerCombat.asset";
        public const string SovereignData = "Assets/09_Data/Bosses/RuinSovereignCombat.asset";

        [MenuItem("Contract Slayers/Configure Phase 11 Final Encounters")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Final encounter setup is edit-mode only.");
            Require(!SceneManager.GetSceneByPath(CryptPath).isLoaded && !SceneManager.GetSceneByPath(ThronePath).isLoaded,
                "Close the two final arenas before configuring their saved content.");
            var executioner = Data(false); var sovereign = Data(true);
            var previous = SceneManager.GetActiveScene();
            var staging = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(staging);
                CreateVariant(executioner, false, staging); CreateVariant(sovereign, true, staging);
            }
            finally { EditorSceneManager.CloseScene(staging, true); SceneManager.SetActiveScene(previous); }
            CreateArena(false); CreateArena(true);
            for (int boss = 4; boss <= 5; boss++) for (int difficulty = 0; difficulty < 2; difficulty++)
            {
                var c = AssetDatabase.LoadAssetAtPath<ContractDefinition>("Assets/09_Data/Contracts/" + CampaignRules.ContractId(boss, difficulty) + ".asset");
                Require(c != null, "The existing phase 8 catalog is required.");
                c.Boss = boss == 4 ? executioner.Boss : sovereign.Boss;
                c.EncounterPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(boss == 4 ? ExecutionerPrefab : SovereignPrefab);
                c.ArenaScenePath = boss == 4 ? CryptPath : ThronePath;
                c.ArenaDisplayName = boss == 4 ? "Cripta del Verdugo" : "Trono de la Ruina";
                EditorUtility.SetDirty(c);
            }
            var entries = EditorBuildSettings.scenes.ToList();
            foreach (string path in new[] { CryptPath, ThronePath })
            {
                if (!entries.Any(s => s.path == path)) entries.Add(new EditorBuildSettingsScene(path, true)
                { guid = new UnityEngine.GUID(AssetDatabase.AssetPathToGUID(path)) });
                Require(entries.Any(s => s.path == path && s.enabled), "Enable the final encounter scene: " + path);
            }
            EditorBuildSettings.scenes = entries.ToArray();
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable(); AssetDatabase.SaveAssets();
            Debug.Log("Phase 11 authored: two family prefab variants, crypt/throne ruins variants and four Normal/Difficult contracts. No legendary condition, personal save, runner or build was used.");
        }

        private static BossCombatDefinition Data(bool royal)
        {
            string bossPath = "Assets/09_Data/Bosses/" + (royal ? "RuinSovereign" : "CryptExecutioner") + ".asset";
            var boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(bossPath);
            if (boss == null)
            {
                boss = ScriptableObject.CreateInstance<BossDefinition>(); boss.DisplayName = CampaignRules.BossNames[royal ? 4 : 3];
                boss.MaxHealth = royal ? 1500 : 1150; boss.MaxPosture = royal ? 150 : 125; AssetDatabase.CreateAsset(boss, bossPath);
            }
            string path = royal ? SovereignData : ExecutionerData;
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(path);
            if (data != null) return data;
            data = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(royal ? GuardianSetup.DataPath : BossSetup.DataPath));
            data.Boss = boss; data.Variant = royal ? BossVariant.Sovereign : BossVariant.Executioner;
            data.DetectionRange = 60; data.MoveSpeed = royal ? 1.8f : 2.4f; data.TurnSpeed = royal ? 100 : 160;
            data.PreferredDistance = royal ? 3.4f : 2.7f; data.SequencePause = royal ? 1.1f : .9f;
            if (royal)
            {
                Configure(data.Sweep, 34, 6.2f, 240, 1.7f, .3f, 2.2f);
                Configure(data.Punch, 33, 5, 70, 1.25f, .22f, 1.7f);
                Configure(data.SecondPunch, 38, 5.2f, 75, 1.05f, .22f, 2);
                data.Punch.BlockCost = data.SecondPunch.BlockCost = 36;
                Configure(data.Stomp, 32, 17, 360, 1.9f, 1.8f, 2.1f); data.Stomp.BlockCost = 65;
                Configure(data.DoubleSlam, 40, 2.8f, 360, 1.55f, .24f, 2);
                data.WaveStartRadius = 1.4f; data.WaveThickness = .7f; data.SlamOffset = new Vector2(3.1f, 3.6f);
                data.CoreReach = 5.2f; data.RoyalCoreRecovery = 4.5f; data.RoyalLinkRecovery = .85f;
            }
            else
            {
                Configure(data.Combo[0], 24, 4, 140, .9f, .2f, 1.7f);
                Configure(data.Combo[1], 26, 4.2f, 150, .65f, .2f, 1.8f);
                Configure(data.Thrust, 29, 4.8f, 32, .75f, .18f, 1.6f);
                Configure(data.Overhead, 42, 5, 42, 2.2f, .24f, 2.6f);
                Configure(data.Sweep, 30, 5.5f, 220, 1.15f, .25f, 2.3f); data.Sweep.BlockCost = 34;
                data.ExecutionLinkRecovery = .75f;
                data.AshWarning = 1; data.AshDuration = 3.2f; data.AshSize = new Vector2(2.2f, 9); data.AshDamage.Damage = 20;
            }
            AssetDatabase.CreateAsset(data, path); return data;
        }
        private static void Configure(AttackDefinition attack, float damage, float range, float arc, float windup, float active, float recovery)
        {
            attack.Damage = damage; attack.Range = range; attack.Arc = arc;
            attack.Timing.Windup = windup; attack.Timing.Active = active; attack.Timing.Recovery = recovery;
        }
        private static Material Skin(bool royal)
        {
            string path = "Assets/03_Materials/Bosses/" + (royal ? "RoyalStone" : "CryptSteel") + ".mat";
            var skin = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (skin != null) return skin;
            skin = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Bosses/AshIron.mat"));
            skin.SetColor("_BaseColor", royal ? new Color(.35f, .29f, .22f) : new Color(.28f, .32f, .36f));
            AssetDatabase.CreateAsset(skin, path); return skin;
        }
        private static void Part(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube); part.name = name; part.layer = 2;
            part.transform.SetParent(parent, false); part.transform.localPosition = position; part.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>()); part.GetComponent<Renderer>().sharedMaterial = material;
        }
        private static void CreateVariant(BossCombatDefinition data, bool royal, Scene staging)
        {
            string path = royal ? SovereignPrefab : ExecutionerPrefab;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(royal ? GuardianSetup.PrefabPath : BossSetup.PrefabPath), staging);
            try
            {
                root.name = royal ? "RuinSovereign" : "CryptExecutioner";
                TrialSetup.Set(root.GetComponent<BossController>(), "definition", data);
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (renderer.sharedMaterial != null && (renderer.sharedMaterial.name == "AshIron" || renderer.sharedMaterial.name == "AshStone")) renderer.sharedMaterial = Skin(royal);
                var body = root.transform.Find(royal ? "GuardianVisualRoot" : "VisualRoot");
                var gold = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/MVP/MutedGold.mat");
                if (royal)
                {
                    for (int i = -1; i <= 1; i++) Part("CrownStone" + i, body, new Vector3(i * .55f, 5.15f + (i == 0 ? .25f : 0), 0),
                        new Vector3(.3f, i == 0 ? 1 : .7f, .4f), gold);
                    root.GetComponentInChildren<TMP_Text>().transform.localPosition = new Vector3(0, 6.1f, 0);
                }
                else
                {
                    var weapon = body.Find("WeaponPivot");
                    Part("ExecutionAxeHead", weapon, new Vector3(0, 1.15f, .1f), new Vector3(1.35f, .55f, .25f), gold);
                    var visual = root.GetComponent<BossVisuals>();
                    TrialSetup.Set(visual, "heavyCue", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/06_Audio/SFX/AshGuardian/Break.wav"));
                    TrialSetup.Set(visual, "normalCue", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/06_Audio/SFX/AshGuardian/Thrust.wav"));
                    root.GetComponentInChildren<TMP_Text>().rectTransform.sizeDelta = new Vector2(16, 1.5f);
                }
                root.GetComponent<AudioSource>().pitch = royal ? .8f : .7f;
                root.GetComponentInChildren<TMP_Text>().text = data.Boss.DisplayName.ToUpperInvariant();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                new Fusion.Editor.NetworkObjectBakerEditTime().Bake(prefab); AssetDatabase.SetLabels(prefab, new[] { "FusionPrefab" });
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void CreateArena(bool royal)
        {
            string path = royal ? ThronePath : CryptPath;
            if (!File.Exists(path)) Require(AssetDatabase.CopyAsset(GuardianSetup.ArenaPath, path), "Could not create a shared-ruins arena variant.");
            var previous = SceneManager.GetActiveScene(); var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene); var context = ExpeditionScene.RequireContext(scene);
                string name = royal ? "RoyalArenaContext" : "CryptArenaContext";
                if (context.name == name) return;
                context.name = name; context.BossSpawn.name = royal ? "SovereignSpawn" : "ExecutionerSpawn";
                var label = context.GetComponentInChildren<TMP_Text>(); label.text = (royal ? "SOBERANO DE LA RUINA" : "VERDUGO DE LA CRIPTA") + "\nCruza el umbral";
                var light = context.GetComponentInChildren<Light>(); light.color = royal ? new Color(1, .88f, .7f) : new Color(.75f, .85f, 1);
                light.intensity = 1.5f;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = royal ? new Color(.55f, .5f, .43f) : new Color(.43f, .48f, .55f);
                for (int i = 0; i < 4; i++)
                {
                    var block = ShapeGenerator.GenerateCube(PivotLocation.Center, royal ? new Vector3(1.1f, 2.8f, 1.2f) : new Vector3(1.6f, .85f, 3.5f));
                    block.name = (royal ? "PerimeterMonolith" : "Sarcophagus") + i;
                    block.transform.SetParent(context.transform, false); block.transform.localPosition = new Vector3(i % 2 == 0 ? -19 : 19, royal ? 1.4f : .425f, i < 2 ? -5 : 11);
                    block.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/MVP/DarkIron.mat");
                    if (block.GetComponent<BoxCollider>() == null) block.gameObject.AddComponent<BoxCollider>();
                }
                Require(EditorSceneManager.SaveScene(scene), "Could not save final encounter arena: " + path);
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }
        private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
