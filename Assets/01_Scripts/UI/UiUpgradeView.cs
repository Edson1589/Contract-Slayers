using System;
using DG.Tweening;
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
        private readonly int[] posterIndices = new int[3];
        private int previousPhase = -1, previousState = -1;
        private float pulseUntil;
        private ExpeditionScreen lastScreen = (ExpeditionScreen)(-1);
        private Tween rewardReveal;
        private string viewedContract;
        private int viewedNode = -1, viewedBoss = -1, viewedTechnique = -1, viewedSmith = -1;
        private UiSurfaceEffect dossierEffect, treeEffect, recordEffect, techniqueEffect, smithEffect, resultEffect;
        private UiSurfaceEffect abilityEffect, flaskEffect, phaseEffect, lifeEffect;
        private HunterController observedHunter;
        private BossController observedBoss;
        private HunterLifeState previousLife;
        private ActiveAbility previousAbility;
        private bool wasCooling;
        private int previousCharges;
        private ExpeditionHud hud;
        private static readonly Color Gold = UiPalette.Gold;
        private static readonly Color Paper = UiPalette.Paper;
        private static readonly string[] MaterialLabels = { "HIERROS", "COLMILLOS", "NÚCLEOS", "ACEROS", "ESQUIRLAS" };

        private void Awake()
        {
            hud = GetComponent<ExpeditionHud>();
            for (int i = 0; i < posters.Length; i++)
            {
                int slot = i;
                posters[i].Button.onClick.AddListener(() => hud.BrowseContract(posterIndices[slot]));
                if (posters[i].Button.TryGetComponent<UiControlFeedback>(out var feedback)) feedback.Cue = UiSound.Contract;
            }
            BindJournalControls();
            if (smithVariantNext != null) smithVariantNext.onClick.AddListener(hud.BrowseSmithVariant);
        }

        public void RenderMenu(ExpeditionScreen screen, TrialSession session, int selected)
        {
            bool contracts = screen == ExpeditionScreen.Contracts && !session.Busy;
            bool smithOpen = screen == ExpeditionScreen.Smith && !session.Busy;
            bool journalOpen = !session.Busy && (screen == ExpeditionScreen.Record || screen == ExpeditionScreen.Attributes);
            bool illustrated = !session.Busy && (screen == ExpeditionScreen.Main || screen == ExpeditionScreen.Result);
            bool main = screen == ExpeditionScreen.Main && !session.Busy;
            board.SetActive(contracts);
            smith.SetActive(smithOpen);
            gallery.SetActive(illustrated);
            rewards.SetActive(illustrated && screen != ExpeditionScreen.Main);
            if (recordPanel != null) recordPanel.SetActive(journalOpen && screen == ExpeditionScreen.Record);
            if (treePanel != null) treePanel.SetActive(journalOpen && screen == ExpeditionScreen.Attributes);
            description.gameObject.SetActive(!contracts && !smithOpen && !journalOpen && (screen != ExpeditionScreen.Options || session.Busy));
            menu.sizeDelta = contracts || smithOpen || journalOpen ? new Vector2(1680, 1040) : main ? new Vector2(1680, 960) : new Vector2(1440, 920);
            var close = (RectTransform)menu.Find("Close");
            close.anchorMin = close.anchorMax = close.pivot = Vector2.one;
            close.anchoredPosition = new Vector2(-40, -42);
            close.sizeDelta = new Vector2(210, 52);
            var heading = menu.Find("Title").GetComponent<TMP_Text>();
            heading.rectTransform.anchoredPosition = main ? new Vector2(64, -40) : new Vector2(136, -42);
            heading.rectTransform.sizeDelta = main ? new Vector2(600, 210) : new Vector2(menu.sizeDelta.x - 420, 68);
            heading.fontSize = heading.fontSizeMax = main ? 66 : 40;
            heading.fontSizeMin = main ? 60 : 30;
            if (main) heading.text = "CONTRACT\nSLAYERS";
            menu.Find("HeaderSeal").gameObject.SetActive(!main);
            menu.Find("GuildCaption").gameObject.SetActive(false);
            menu.Find("GuildFooter").gameObject.SetActive(false);
            var rule = (RectTransform)menu.Find("GoldRule");
            rule.anchorMin = rule.anchorMax = rule.pivot = new Vector2(0, 1);
            rule.anchoredPosition = new Vector2(64, main ? -260 : -120);
            rule.sizeDelta = new Vector2(main ? 560 : menu.sizeDelta.x - 128, 1);
            actionList.anchorMin = actionList.anchorMax = actionList.pivot = smithOpen ? new Vector2(0, 1) : new Vector2(1, 1);
            actionList.anchoredPosition = new Vector2(-48, screen == ExpeditionScreen.Join ? -284 : contracts ? -650 : -180);
            actionList.sizeDelta = new Vector2(480, contracts ? 300 : 600);
            actionList.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = contracts ? 12 : 20;
            if (main)
            {
                actionList.anchorMin = actionList.anchorMax = actionList.pivot = new Vector2(0, 1);
                actionList.anchoredPosition = new Vector2(64, -300);
                actionList.sizeDelta = new Vector2(560, 510);
                actionList.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 14;
            }
            var roomCode = (RectTransform)menu.Find("RoomCode");
            roomCode.anchoredPosition = new Vector2(-48, -180);
            roomCode.sizeDelta = new Vector2(480, 76);
            for (int i = 0; i < actionIcons.Length; i++)
            {
                var button = actionIcons[i].transform.parent.GetComponent<UnityEngine.UI.Button>();
                var caption = button.GetComponentInChildren<TMP_Text>(true);
                caption.font = smithOpen ? smithRanks[0].font : description.font;
                caption.color = button.interactable ? description.color : UiPalette.Muted;
                caption.textWrappingMode = TextWrappingModes.Normal;
                actionIcons[i].color = Gold;
                var element = button.GetComponent<UnityEngine.UI.LayoutElement>();
                element.preferredHeight = contracts ? 52 : main ? 76 : 80;
                element.ignoreLayout = smithOpen || journalOpen || contracts && i < 2;
                if (element.ignoreLayout)
                {
                    var rect = (RectTransform)button.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                    rect.anchoredPosition = new Vector2(-1141 + i * 540, -30); rect.sizeDelta = new Vector2(510, 48);
                }
                else
                {
                    var rect = (RectTransform)button.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = main ? new Vector2(0, 1) : new Vector2(1, 1);
                }
                button.colors = UiPalette.ButtonColors(i == (contracts ? 2 : 0));
            }
            bool tiles = illustrated && screen != ExpeditionScreen.Main;
            description.rectTransform.anchoredPosition = new Vector2(64, tiles ? -590 : illustrated ? -466 : -180);
            description.rectTransform.sizeDelta = new Vector2(800, tiles ? 260 : illustrated ? 350 : 650);
            if (main)
            {
                description.rectTransform.anchoredPosition = new Vector2(64, -830);
                description.rectTransform.sizeDelta = new Vector2(620, 84);
            }
            var galleryRect = (RectTransform)gallery.transform;
            galleryRect.anchoredPosition = main ? new Vector2(816, -142) : new Vector2(64, -150);
            galleryRect.sizeDelta = main ? new Vector2(800, 680) : new Vector2(800, 270);
            galleryPortrait.rectTransform.anchoredPosition = main ? new Vector2(60, 0) : new Vector2(534, -12);
            galleryPortrait.rectTransform.sizeDelta = main ? new Vector2(680, 680) : new Vector2(246, 246);
            gallery.transform.Find("Plate").gameObject.SetActive(!main);
            gallery.transform.Find("GuildMark").gameObject.SetActive(false);
            galleryCaption.gameObject.SetActive(!main);
            bool entering = screen != lastScreen && !session.Busy;
            if (entering)
            {
                lastScreen = screen;
                viewedContract = null;
                viewedNode = viewedBoss = viewedTechnique = viewedSmith = -1;
                rewardReveal?.Kill(); rewardReveal = null;
                rewards.transform.localScale = Vector3.one;
                if (tiles && !UiFeedback.ReducedMotion)
                {
                    rewards.transform.localScale = Vector3.one * .98f;
                    rewardReveal = rewards.transform.DOScale(1, .24f).SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(this).SetAutoKill(false).Pause();
                }
            }
            if (session.Busy) return;
            if (screen == ExpeditionScreen.Options) RenderOptions(session.Options);
            for (int i = 0; i < actionIcons.Length; i++)
                actionIcons[i].sprite = screen == ExpeditionScreen.Smith && i < 2 ? equipmentIcons[i] :
                    screen == ExpeditionScreen.Record && i < 3 ? abilityIcons[i] : equipmentIcons[3];
            if (contracts) RenderBoard(session, selected);
            if (smithOpen) RenderSmithCards(session);
            if (journalOpen) RenderJournal(screen, session);
            if (!illustrated) return;
            galleryPortrait.sprite = portraits[screen == ExpeditionScreen.Result ? Mathf.Clamp(session.Contract.BossNumber, 1, 5) : 0];
            galleryCaption.text = screen == ExpeditionScreen.Result ? session.Contract.Boss.DisplayName : "CINCO SELLOS.\nUN JURAMENTO.";
            resultSeal.gameObject.SetActive(screen == ExpeditionScreen.Result);
            if (screen == ExpeditionScreen.Main)
                description.text = session.Status + (string.IsNullOrEmpty(session.Progression?.Message) ? "" : "\n" + session.Progression.Message);
            else
            {
                bool victory = session.DisplayedResult == AttemptPhase.Victory;
                var receipt = session.AppliedReward;
                resultSeal.sprite = victory ? journalCheck : furySymbol;
                resultSeal.color = victory ? Gold : new Color(.65f, .25f, .28f);
                if (entering)
                    Flash(ref resultEffect, resultSeal.rectTransform, victory ? Effect.Triumph : Effect.Pulse,
                        victory ? UiSurfaceEffect.Accent(Effect.Triumph) : UiFeedback.Red);
                galleryCaption.text = session.Contract.Boss.DisplayName;
                SetRewards(new[] { receipt == null ? "—\nMONEDAS" : $"+{receipt.Coins}\nMONEDAS",
                    receipt == null ? "—\nMATERIALES" : $"+{receipt.Iron + receipt.Fangs + receipt.Cores + receipt.CryptSteel + receipt.RuinShards}\n" + MaterialLabels[session.Contract.BossNumber - 1],
                    receipt == null ? "—\nFRAGMENTOS" : $"+{receipt.GuildFragments}\nFRAGMENTOS" });
                rewardIcons[0].sprite = equipmentIcons[4];
                rewardIcons[1].sprite = materialIcons[Mathf.Clamp(session.Contract.BossNumber - 1, 0, materialIcons.Length - 1)];
                description.text = session.ResultDescription;
                if (session.IsOnline) description.text += "\n\n" + session.RoomDescription(false);
            }
            if (session.UsingTestProfile) description.text = "PERFIL DE PRUEBA · DATOS AISLADOS\n" + description.text;
        }

        private void SetRewards(string[] values)
        {
            for (int i = 0; i < rewardValues.Length; i++) rewardValues[i].text = values[i];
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

        private static void RenderWallet(TMP_Text[] values, PlayerProfile profile)
        {
            values[0].text = profile.Coins.ToString();
            values[1].text = profile.GuildFragments.ToString();
            values[2].text = profile.CreditedPm.ToString();
            values[3].text = profile.Iron.ToString();
            values[4].text = profile.Fangs.ToString();
            values[5].text = profile.Cores.ToString();
            if (values.Length > 6) values[6].text = profile.CryptSteel.ToString();
            if (values.Length > 7) values[7].text = profile.RuinShards.ToString();
        }

        private void RenderBoard(TrialSession session, int selected)
        {
            var contracts = session.Contracts;
            if (contracts.Length == 0) { board.SetActive(false); description.gameObject.SetActive(true); return; }
            selected = Mathf.Clamp(selected, 0, contracts.Length - 1);
            int first = selected / 3 * 3;
            page.text = $"ARCHIVO DE CAZA   /   {first + 1:00}—{Mathf.Min(first + 3, contracts.Length):00} DE {contracts.Length:00}";
            for (int i = 0; i < posters.Length; i++)
            {
                int index = first + i;
                var poster = posters[i];
                poster.Button.gameObject.SetActive(index < contracts.Length);
                if (index >= contracts.Length) continue;
                posterIndices[i] = index;
                var contract = contracts[index];
                bool eligible = CampaignRules.Eligible(session.Progression.Profile, contract.Id) && contract.IsAvailable;
                poster.Portrait.sprite = portraits[Mathf.Clamp(contract.BossNumber, 1, 5)];
                poster.Portrait.color = eligible ? Color.white : new Color(.52f, .52f, .52f);
                poster.Name.text = contract.Boss.DisplayName;
                poster.Difficulty.text = session.Progression.Profile.Seals.Contains(CampaignRules.BossIds[contract.BossNumber - 1]) ? "COMPLETADO · REPETIBLE" : "CONTRATO DE CAZA";
                poster.Requirement.text = eligible ? contract.ArenaDisplayName : CampaignRules.Requirements(contract.BossNumber, 0);
                poster.Lock.gameObject.SetActive(!eligible);
                poster.Seal.gameObject.SetActive(session.Progression.Profile.Seals.Contains(CampaignRules.BossIds[contract.BossNumber - 1]));
                poster.Frame.color = index == selected ? Gold : new Color(.35f, .28f, .20f, .65f);
                poster.Coins.text = contract.ExpectedCoins.ToString();
                poster.Materials.text = "2";
                poster.Material.sprite = materialIcons[Mathf.Clamp(contract.BossNumber - 1, 0, materialIcons.Length - 1)];
                poster.Experience.text = contract.ExpectedGuildFragments + " FG";
                // Locked posters remain inspectable; proposal/confirmation keep their existing validation.
                poster.Button.interactable = true;
            }
            var viewed = contracts[selected];
            detailPortrait.sprite = portraits[Mathf.Clamp(viewed.BossNumber, 1, 5)];
            if (viewedContract != viewed.Id)
            {
                viewedContract = viewed.Id;
                detailText.GetComponentInParent<UnityEngine.UI.ScrollRect>().content.anchoredPosition = Vector2.zero;
                Flash(ref dossierEffect, detailPortrait.rectTransform, Effect.Shine, Gold);
            }
            detailName.text = viewed.Boss.DisplayName;
            detailText.text = viewed.ArenaDisplayName + "\n" + BossDescription(viewed.BossNumber) +
                "\n\n" + CampaignRules.Requirements(viewed.BossNumber, 0) + "\n\n" + viewed.ExpectedReward;
            proposal.text = "PROPUESTA · " + session.Contract.DisplayName + "\n" + session.ConditionDescription + "\n" +
                (session.PartyReady ? "LISTOS PARA PARTIR" : "Pendiente de confirmar preparación") +
                (session.IsOnline ? "\n" + session.RoomDescription(false) : "");
            var proposed = session.Contract;
            paymentValues[0].text = proposed.ExpectedCoins + " MONEDAS";
            paymentValues[1].text = "2 " + HuntResultRules.Materials[proposed.BossNumber - 1].ToUpperInvariant();
            paymentValues[2].text = proposed.ExpectedGuildFragments + " FRAGMENTO DE GREMIO";
            paymentMaterial.sprite = materialIcons[Mathf.Clamp(proposed.BossNumber - 1, 0, materialIcons.Length - 1)];
            RenderWallet(walletValues, session.Progression.Profile);
        }

        public static string BossDescription(int boss) => boss switch
        {
            2 => "Una bestia del brezal. Lee sus embestidas y conserva espacio para esquivar.",
            3 => "Un centinela de piedra. Estudia sus ondas y golpea cuando descubra el núcleo.",
            4 => "El verdugo de la cripta encadena su acero. Espera el final de su secuencia.",
            5 => "El soberano custodia el trono en ruinas. Mantén la calma ante su furia.",
            _ => "Acero entre cenizas. Observa la preparación y castiga la recuperación."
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
            hunterCard.SetActive(ready && !menuOpen);
            combatExtras.SetActive(ready && !menuOpen);
            controlsBand.SetActive(ready && session.IsRefuge && !menuOpen);
            var boss = session.Boss;
            bool fighting = ready && !session.IsRefuge && boss != null && boss.Object != null && boss.Object.IsValid;
            bool practicing = ready && session.IsRefuge && (session.PracticeActive ||
                session.Emitter != null && session.Emitter.Object != null && session.Emitter.Object.IsValid && session.Emitter.Mode != TrainingAttack.None);
            bossCard.SetActive(!menuOpen && (fighting || practicing || !session.IsExpedition));
            if (!ready)
            {
                observedHunter = null;
                observedBoss = null;
                foreach (var ally in allies) { ally.Observed = null; ally.Root.SetActive(false); }
                return;
            }
            if (!session.IsExpedition) return; // Retain the diagnostic trial text and test controls.
            healthValue.text = $"{hunter.Health:0} / {hunter.MaxHealth:0}";
            staminaValue.text = $"{hunter.Stamina:0} / {hunter.MaxStamina:0}";
            combatStatus.text = hunter.IsDowned ? $"DERRIBADO · {hunter.DownedSeconds:0.0}s" : hunter.IsSpectating ? "ESPECTADOR" : "";
            for (int i = 0; i < flasks.Length; i++) flasks[i].color = i < hunter.HealingCharges ? Paper : new Color(.4f, .4f, .4f, .35f);
            abilityIcon.sprite = abilityIcons[Mathf.Clamp((int)hunter.EquippedAbility, 0, abilityIcons.Length - 1)];
            bool cooling = hunter.AbilityCooldownSeconds > 0;
            cooldown.fillAmount = Mathf.Clamp01(hunter.AbilityCooldownSeconds / hunter.TechniqueCooldown);
            if (!menuOpen && observedHunter == hunter)
            {
                if (previousAbility == hunter.EquippedAbility && wasCooling && !cooling && hunter.IsStanding)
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
            previousLife = hunter.Cooperation.Life;
            previousCharges = hunter.HealingCharges;
            wasCooling = cooling;
            abilityText.text = CampaignRules.AbilityName(hunter.EquippedAbility) + (hunter.ChallengePending ? " · PENDIENTE" :
                hunter.AbilityActiveSeconds > 0 ? $" · ACTIVO {hunter.AbilityActiveSeconds:0}s" : hunter.AbilityCooldownSeconds > 0 ? $" · {hunter.AbilityCooldownSeconds:0}s" : " · E");
            if (!hunter.IsSpectating) lockStatus.text = session.IsRefuge ? "" : lockStatus.text == "OBJETIVO FIJADO" ? "OBJETIVO FIJADO" : "";
            sessionStatus.text = session.UsingTestProfile ? "PERFIL DE PRUEBA" : "";
            if (fighting)
            {
                bossName.text = boss.Definition.Boss.DisplayName;
                bossCue.text = boss.Cue + (boss.AshPresent ? "\n¡CENIZA! · SAL DE LA FRANJA" : "");
                phaseText.text = "FASE " + boss.Phase;
                phaseIcon.sprite = boss.Phase > 1 ? phaseTwo : phaseOne;
                int state = boss.IsFurious ? 1 : boss.IsExhausted ? 2 : boss.TerrainMask != 0 ? 3 : boss.State == BossState.Staggered ? 4 : 0;
                conditionIcon.sprite = state == 1 ? furySymbol : state == 2 ? abilityIcons[1] : state == 3 ? terrainSymbol : state == 4 ? postureSymbol : phaseOne;
                conditionText.text = boss.ConditionCue;
                conditionIcon.gameObject.SetActive(state != 0 || session.Condition != EncounterCondition.None);
                if (observedBoss == boss && (state != previousState || boss.Phase != previousPhase) && !menuOpen)
                {
                    pulseUntil = Time.unscaledTime + .45f;
                    Flash(ref phaseEffect, phaseIcon.rectTransform, Effect.Pulse,
                        state == 1 || state == 3 ? UiFeedback.Red : Gold);
                }
                observedBoss = boss;
                previousState = state;
                previousPhase = boss.Phase;
                float scale = UiFeedback.ReducedMotion ? 1 : 1 + .12f * Mathf.Clamp01((pulseUntil - Time.unscaledTime) / .45f);
                phaseIcon.transform.localScale = conditionIcon.transform.localScale = Vector3.one * scale;
            }
            else if (practicing)
            {
                int newline = bossName.text.IndexOf('\n');
                bossCue.gameObject.SetActive(true);
                bossCue.text = newline >= 0 ? bossName.text.Substring(newline + 1) : "";
                bossName.text = newline >= 0 ? bossName.text.Substring(0, newline) : bossName.text;
                phaseText.text = "PRÁCTICA"; phaseIcon.sprite = phaseOne;
                conditionText.text = ""; conditionIcon.gameObject.SetActive(false);
                phaseIcon.transform.localScale = Vector3.one;
            }
            if (!fighting) { observedBoss = null; pulseUntil = 0; }
            allyText.gameObject.SetActive(false);
            int row = 0;
            if (session.IsOnline && !session.IsRefuge)
                foreach (var player in hunter.Runner.ActivePlayers)
                    if (row < allies.Length && hunter.Runner.TryGetPlayerObject(player, out var obj) && obj != hunter.Object && obj.TryGetComponent<HunterController>(out var ally))
                    {
                        var view = allies[row++];
                        view.Root.SetActive(!menuOpen);
                        view.Name.text = "CAZADOR " + player.PlayerId;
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

        private void LateUpdate()
        {
            if (rewardReveal != null && rewards.activeInHierarchy)
                rewardReveal.Goto(rewardReveal.Elapsed() + Time.unscaledDeltaTime, false);
        }

        private void OnDisable() { rewardReveal?.Kill(); rewardReveal = null; lastScreen = (ExpeditionScreen)(-1); }
    }
}
