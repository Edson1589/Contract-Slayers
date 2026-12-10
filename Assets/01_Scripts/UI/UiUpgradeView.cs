using System;
using TMPro;
using UnityEngine;
using Effect = ContractSlayers.UiSurfaceEffect.Style;

namespace ContractSlayers
{
    // Presentation only: existing HUD controllers retain all gameplay actions and ownership.
    public sealed partial class UiUpgradeView : MonoBehaviour
    {
        [Serializable] public sealed class Poster
        {
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image Portrait, Frame, Seal, Lock, Material;
            public TMP_Text Name, Difficulty, Requirement, Coins, Materials, Experience;
        }
        [Serializable] public sealed class AllyRow
        {
            public GameObject Root;
            public TMP_Text Name, State;
            public UnityEngine.UI.Image Health;
            [NonSerialized] public HunterController Observed;
            [NonSerialized] public HunterLifeState Life;
            [NonSerialized] public UiSurfaceEffect StatusEffect;
        }

        [SerializeField] private RectTransform menu, actionList;
        [SerializeField] private TMP_Text description;
        [SerializeField] private GameObject board, gallery, rewards, smith;
        [SerializeField] private Poster[] posters;
        [SerializeField] private UnityEngine.UI.Image detailPortrait, galleryPortrait, resultSeal;
        [SerializeField] private TMP_Text detailName, detailText, proposal, page, galleryCaption;
        [SerializeField] private TMP_Text[] rewardValues;
        [SerializeField] private TMP_Text[] paymentValues, walletValues;
        [SerializeField] private TMP_Text[] settingValues;
        [SerializeField] private TMP_Text[] smithWalletValues, smithRanks, smithBonuses;
        [SerializeField] private TMP_Text smithMessage, smithCharges;
        [SerializeField] private UnityEngine.UI.Image paymentMaterial;
        [SerializeField] private Sprite experienceSymbol;
        [SerializeField] private UnityEngine.UI.Image[] rewardIcons, actionIcons;
        [SerializeField] private Sprite[] portraits, materialIcons, abilityIcons, equipmentIcons;
        [SerializeField] private GameObject combatExtras, hunterCard, bossCard, controlsBand;
        [SerializeField] private TMP_Text healthValue, staminaValue, combatStatus, bossName, bossCue, sessionStatus, lockStatus, allyText;
        [SerializeField] private UnityEngine.UI.Image[] flasks;
        [SerializeField] private UnityEngine.UI.Image abilityIcon, cooldown, phaseIcon, conditionIcon;
        [SerializeField] private TMP_Text abilityText, phaseText, conditionText;
        [SerializeField] private Sprite phaseOne, phaseTwo, furySymbol, postureSymbol, terrainSymbol;
        [SerializeField] private AllyRow[] allies;
        private ExpeditionScreen lastScreen = (ExpeditionScreen)(-1);
        private int viewedNode = -1;
        private UiSurfaceEffect treeEffect;
        private UiSurfaceEffect abilityEffect, flaskEffect, lifeEffect;
        private HunterController observedHunter;
        private HunterLifeState previousLife;
        private ActiveAbility previousAbility;
        private int previousTechniqueSequence;
        private bool wasCooling;
        private int previousCharges;
        private ExpeditionHud hud;
        private readonly TMP_Text[] hunterNames = new TMP_Text[PrivateRoomRules.Capacity];
        private Material hunterNameMaterial;
        private static readonly Color Gold = UiPalette.Gold;
        private static readonly Color Paper = UiPalette.Paper;

        private void Awake()
        {
            hud = GetComponent<ExpeditionHud>();
            if (bossCue == null) return;
            bossCue.enableAutoSizing = true;
            bossCue.fontSizeMin = 16;
            bossCue.fontSizeMax = 21;
        }

        public void RenderMenu(ExpeditionScreen screen, TrialSession session, int selected)
        {
            if (screen == ExpeditionScreen.None && !session.Busy)
            {
                if (screenContent != null) screenContent.gameObject.SetActive(false);
                lastScreen = screen;
                return;
            }
            if (hud == null) hud = GetComponent<ExpeditionHud>();
            bool entering = screen != lastScreen;
            lastScreen = screen;
            LayoutSheet(screen, session.Busy);
            screenContent.gameObject.SetActive(true);
            if (session.Busy)
            {
                var waiting = Page(ExpeditionScreen.None);
                Artwork(waiting, "Seal", 68, 137, 120, 160, guildCrest, Color.white, true);
                string status = session.HasRoom && session.Room.Travelling ? "Viajando con el equipo…" : session.Status;
                Inscription(waiting, "Status", status, 238, 142, 604, 166, 34);
                return;
            }

            switch (screen)
            {
                case ExpeditionScreen.Main: DrawTitle(session); break;
                case ExpeditionScreen.Join: DrawJoin(session); break;
                case ExpeditionScreen.Room: DrawRoom(session); break;
                case ExpeditionScreen.Pause: DrawPause(session); break;
                case ExpeditionScreen.Options: DrawOptions(session.Options); break;
                case ExpeditionScreen.Help: DrawHelp(); break;
                case ExpeditionScreen.Contracts: DrawContracts(session, selected); break;
                case ExpeditionScreen.ContractDetails: DrawContractDetails(session, selected); break;
                case ExpeditionScreen.Smith: DrawSmith(session); break;
                case ExpeditionScreen.Record: DrawRecord(session); break;
                case ExpeditionScreen.Attributes: DrawTree(session); break;
                case ExpeditionScreen.Preparation: DrawPreparation(session); break;
                case ExpeditionScreen.Inventory: DrawInventory(session); break;
                case ExpeditionScreen.Result: DrawResult(session, entering); break;
                case ExpeditionScreen.Training: DrawTraining(session); break;
            }
        }

        public void RenderOptions(ExpeditionOptions options)
        {
            if (settingValues == null || settingValues.Length != 6) return;
            settingValues[0].text = options.HorizontalSensitivity.ToString("0.00");
            settingValues[1].text = options.VerticalSensitivity.ToString("0.00");
            settingValues[2].text = Mathf.RoundToInt(options.MasterVolume * 100) + "%";
            settingValues[3].text = Mathf.RoundToInt(options.MusicVolume * 100) + "%";
            settingValues[4].text = Mathf.RoundToInt(options.EffectsVolume * 100) + "%";
            settingValues[5].text = Mathf.RoundToInt(options.InterfaceVolume * 100) + "%";
        }


        public static string BossDescription(int boss)
        {
            var (description, hint) = BossBriefing(boss);
            return description + " " + hint;
        }

        private static (string Description, string Hint) BossBriefing(int boss) => boss switch
        {
            2 => ("Una bestia del brezal.", "Lee sus embestidas y conserva espacio para esquivar."),
            3 => ("Un centinela de piedra.", "Estudia sus ondas y golpea cuando descubra el núcleo."),
            4 => ("El verdugo de la cripta encadena su acero.", "Espera el final de su secuencia."),
            5 => ("El soberano custodia el trono en ruinas.", "Mantén la calma ante su furia."),
            _ => ("Acero entre cenizas.", "Observa la preparación y castiga la recuperación.")
        };

        private static Color TechniqueColor(ActiveAbility ability) => ability switch
        {
            ActiveAbility.Bastion => UiPalette.SteelBlue,
            ActiveAbility.Aliento or ActiveAbility.Replica or ActiveAbility.Zarpazo => UiPalette.Verdigris,
            ActiveAbility.ReturnStep or ActiveAbility.Juramento => UiPalette.Violet,
            _ => UiPalette.Gold
        };

        public static float CooldownFraction(ActiveAbility ability, float seconds) =>
            Mathf.Clamp01(seconds / CampaignRules.AbilityCooldown(ability));

        private static void Flash(ref UiSurfaceEffect effect, RectTransform target, Effect style, Color tint, float position = .5f)
        {
            if (effect == null) effect = UiSurfaceEffect.Attach(target, "StateEffect");
            effect.Play(style, tint, position: position);
        }

        public void RenderCombat(TrialSession session)
        {
            var hunter = session.Hunter;
            bool ready = hunter != null && hunter.Object != null && hunter.Object.IsValid;
            bool menuOpen = hud != null && hud.Screen != ExpeditionScreen.None;
            bool encounterSequence = session.PresentingEncounter;
            RenderEncounterPresentation(session, ready && !session.Busy, menuOpen);
            hunterCard.SetActive(ready && !menuOpen && !encounterSequence);
            combatExtras.SetActive(ready && !menuOpen && !encounterSequence);
            RenderRefugeControls(ready && session.IsRefuge && !menuOpen);
            var boss = session.Boss;
            bool fighting = ready && session.ArenaStage == EncounterStage.Combat;
            bool practicing = ready && session.IsRefuge && (session.PracticeActive || session.TechniquePractice.HasValue ||
                session.Emitter != null && session.Emitter.Object != null && session.Emitter.Object.IsValid && session.Emitter.Mode != TrainingAttack.None);
            bossCard.SetActive(!menuOpen && (fighting || practicing || !session.IsExpedition));
            if (session.IsExpedition) RenderBossAnnouncement(fighting ? boss : null, !menuOpen && !session.Busy);
            if (!ready)
            {
                observedHunter = null;
                foreach (var ally in allies) { ally.Observed = null; ally.Root.SetActive(false); }
                return;
            }
            if (!session.IsExpedition) return; // Retain the diagnostic trial text and test controls.
            healthValue.text = $"{hunter.Health:0} / {hunter.MaxHealth:0}";
            staminaValue.text = hunter.UnlimitedStamina ? "∞" : $"{hunter.Stamina:0} / {hunter.MaxStamina:0}";
            combatStatus.text = hunter.IsDowned ? $"DERRIBADO · {hunter.DownedSeconds:0.0}s" : hunter.IsSpectating ? "ESPECTADOR" : "";
            for (int i = 0; i < flasks.Length; i++) flasks[i].color = i < hunter.HealingCharges ? Paper : new Color(.4f, .4f, .4f, .35f);
            abilityIcon.sprite = abilityIcons[Mathf.Clamp((int)hunter.EquippedAbility, 0, abilityIcons.Length - 1)];
            bool cooling = hunter.AbilityCooldownSeconds > 0;
            cooldown.fillAmount = Mathf.Clamp01(hunter.AbilityCooldownSeconds / hunter.TechniqueCooldown);
            if (!menuOpen && observedHunter == hunter)
            {
                if (previousTechniqueSequence != hunter.TechniqueSequence)
                    Flash(ref abilityEffect, abilityIcon.rectTransform, Effect.Shine, TechniqueColor(hunter.EquippedAbility));
                else if (previousAbility == hunter.EquippedAbility && wasCooling && !cooling && hunter.IsStanding)
                    Flash(ref abilityEffect, abilityIcon.rectTransform, Effect.Pulse, UiSurfaceEffect.Accent(Effect.Runes));
                if (hunter.HealingCharges != previousCharges && flasks.Length > 0)
                {
                    int changed = Mathf.Clamp(Mathf.Min(previousCharges, hunter.HealingCharges), 0, flasks.Length - 1);
                    if (flaskEffect != null && flaskEffect.rectTransform.parent != flasks[changed].transform)
                        flaskEffect.rectTransform.SetParent(flasks[changed].transform, false);
                    Flash(ref flaskEffect, flasks[changed].rectTransform, Effect.Pulse, UiSurfaceEffect.Accent(Effect.Frost));
                }
                if (previousLife != hunter.Cooperation.Life)
                    Flash(ref lifeEffect, combatStatus.rectTransform, Effect.Shine, hunter.IsStanding ? Gold : UiFeedback.Red);
            }
            observedHunter = hunter;
            previousAbility = hunter.EquippedAbility;
            previousTechniqueSequence = hunter.TechniqueSequence;
            previousLife = hunter.Cooperation.Life;
            previousCharges = hunter.HealingCharges;
            wasCooling = cooling;
            string abilityStatus = TrialHud.ReturnStepPrompt(hunter) ?? (hunter.AbilityActiveSeconds > 0
                ? $"ACTIVO {hunter.AbilityActiveSeconds:0}s" : hunter.AbilityCooldownSeconds > 0 ? $"{hunter.AbilityCooldownSeconds:0}s" : "E");
            abilityText.text = CampaignRules.AbilityName(hunter.EquippedAbility) + " · " + abilityStatus;
            if (!hunter.IsSpectating) lockStatus.text = session.IsRefuge ? "" : lockStatus.text == "OBJETIVO FIJADO" ? "OBJETIVO FIJADO" : "";
            sessionStatus.text = session.UsingTestProfile ? "PERFIL DE PRUEBA" : "";
            if (fighting)
            {
                bossName.text = boss.Definition.Boss.DisplayName;
                bossCue.gameObject.SetActive(false);
                phaseText.text = boss.Phase switch { 2 => "FASE II", 3 => "FASE III", _ => "FASE I" };
                phaseIcon.sprite = boss.Phase > 1 ? phaseTwo : phaseOne;
                int state = boss.IsFurious ? 1 : boss.IsExhausted ? 2 : boss.TerrainMask != 0 ? 3 : boss.State == BossState.Staggered ? 4 : 0;
                conditionIcon.sprite = state == 1 ? furySymbol : state == 2 ? abilityIcons[1] : state == 3 ? terrainSymbol : state == 4 ? postureSymbol : phaseOne;
                conditionText.text = boss.ConditionCue;
                conditionIcon.gameObject.SetActive(state != 0 || session.Condition != EncounterCondition.None);
            }
            else if (practicing)
            {
                int newline = bossName.text.IndexOf('\n');
                bossCue.gameObject.SetActive(true);
                bossCue.text = newline >= 0 ? bossName.text.Substring(newline + 1) : "";
                bossName.text = newline >= 0 ? bossName.text.Substring(0, newline) : bossName.text;
                phaseText.text = "PRÁCTICA"; phaseIcon.sprite = phaseOne;
                conditionText.text = ""; conditionIcon.gameObject.SetActive(false);
            }
            allyText.gameObject.SetActive(false);
            int row = 0;
            if (session.HasRoom && fighting)
                foreach (var player in hunter.Runner.ActivePlayers)
                    if (row < allies.Length && hunter.Runner.TryGetPlayerObject(player, out var obj) && obj != null && obj.IsValid &&
                        obj != hunter.Object && obj.TryGetComponent<HunterController>(out var ally))
                    {
                        var view = allies[row++];
                        view.Root.SetActive(!menuOpen);
                        OutlineHunterText(view.Name);
                        OutlineHunterText(view.State);
                        view.Name.text = session.Room.MemberName(player);
                        view.Health.fillAmount = ally.MaxHealth > 0 ? Mathf.Clamp01(ally.Health / ally.MaxHealth) : 0;
                        float rescue = ally.Rescuer != null && ally.Rescuer.IsValid ? ally.Rescuer.GetComponent<HunterController>().RescueProgress : 0;
                        view.State.text = ally.IsDowned ? $"DERRIBADO {ally.DownedSeconds:0}s · AUXILIO {rescue * 100:0}%" : ally.IsSpectating ? "ESPECTADOR" : "EN PIE";
                        var life = ally.Cooperation.Life;
                        if (!menuOpen && view.Observed == ally && view.Life != life)
                            Flash(ref view.StatusEffect, view.State.rectTransform, Effect.Shine, ally.IsStanding ? Gold : UiFeedback.Red);
                        view.Observed = ally;
                        view.Life = life;
                    }
            for (; row < allies.Length; row++) { allies[row].Observed = null; allies[row].Root.SetActive(false); }
        }

        internal void RenderHunterNames(TrialSession session, Camera camera, LayerMask obstructionMask)
        {
            int slot = 0;
            var local = session.Hunter;
            if (camera != null && session.HasRoom && !session.Busy && !session.PresentingEncounter &&
                hud != null && hud.Screen == ExpeditionScreen.None &&
                local != null && local.Object != null && local.Object.IsValid)
            {
                var runner = local.Runner;
                var physics = runner.GetPhysicsScene();
                Vector3 origin = camera.transform.position;
                foreach (var player in runner.ActivePlayers)
                {
                    if (slot == hunterNames.Length) break;
                    if (!runner.TryGetPlayerObject(player, out var obj) || obj == null || !obj.IsValid ||
                        !obj.TryGetComponent<HunterController>(out var hunter)) continue;

                    Vector3 head = hunter.HeadPosition;
                    Vector3 sight = head - origin;
                    if (physics.Raycast(origin, sight.normalized, sight.magnitude, obstructionMask, QueryTriggerInteraction.Ignore)) continue;
                    if (TryDrawHunterName(slot, session.Room.MemberName(player), head + Vector3.up * .3f, camera)) slot++;
                }
            }
            HideHunterNames(slot);
        }

        private bool TryDrawHunterName(int slot, string name, Vector3 position, Camera camera)
        {
            Vector3 viewport = camera.WorldToViewportPoint(position);
            if (viewport.z <= camera.nearClipPlane || viewport.z >= camera.farClipPlane ||
                viewport.x < 0 || viewport.x > 1 || viewport.y < 0 || viewport.y > 1) return false;

            var label = hunterNames[slot];
            if (label == null)
            {
                label = hunterNames[slot] = Inscription(transform, "HunterName" + slot, "", 0, 0, 320, 28, 18, Paper,
                    alignment: TextAlignmentOptions.Bottom);
                label.richText = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0);
                rect.SetAsFirstSibling();
                OutlineHunterText(label);
            }

            if (label.text != name) label.text = name;
            var size = ((RectTransform)transform).rect.size;
            float halfWidth = Mathf.Min(label.preferredWidth + 12f, Mathf.Min(label.rectTransform.rect.width, size.x)) * .5f;
            label.rectTransform.anchoredPosition = new Vector2(
                Mathf.Clamp(viewport.x * size.x, halfWidth, size.x - halfWidth) - size.x * .5f,
                Mathf.Min(viewport.y * size.y, size.y - label.rectTransform.rect.height));
            label.gameObject.SetActive(true);
            return true;
        }

        private void OutlineHunterText(TMP_Text label)
        {
            if (readingFont == null || label.font != readingFont) return;
            if (hunterNameMaterial == null)
            {
                hunterNameMaterial = new Material(readingFont.material) { hideFlags = HideFlags.HideAndDontSave };
                hunterNameMaterial.SetColor(ShaderUtilities.ID_OutlineColor, UiPalette.Ink);
                hunterNameMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, .18f);
            }
            if (label.fontSharedMaterial != hunterNameMaterial) label.fontSharedMaterial = hunterNameMaterial;
        }

        internal void HideHunterNames(int first = 0)
        {
            for (int i = first; i < hunterNames.Length; i++)
                if (hunterNames[i] != null) hunterNames[i].gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            DrawPreviews();
        }

        private void OnDisable()
        {
            HideHunterNames();
            announcementBoss = null;
            HideBossAnnouncement();
            HideEncounterCard();
            ReleasePreviews();
            lastScreen = (ExpeditionScreen)(-1);
        }

        private void OnDestroy()
        {
            UnityEngine.Rendering.CoreUtils.Destroy(hunterNameMaterial);
            UnityEngine.Rendering.CoreUtils.Destroy(encounterColor);
            UnityEngine.Rendering.CoreUtils.Destroy(encounterVolumeProfile);
        }
    }
}
