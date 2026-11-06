using System;
using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    // Presentation only: existing HUD controllers retain all gameplay actions and ownership.
    public sealed class UiUpgradeView : MonoBehaviour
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
        }

        [SerializeField] private RectTransform menu, actionList;
        [SerializeField] private TMP_Text description;
        [SerializeField] private GameObject board, gallery, rewards, smith;
        [SerializeField] private Poster[] posters;
        [SerializeField] private UnityEngine.UI.Image detailPortrait, galleryPortrait, resultSeal;
        [SerializeField] private TMP_Text detailName, detailText, proposal, page, galleryCaption;
        [SerializeField] private TMP_Text[] rewardValues;
        [SerializeField] private TMP_Text[] paymentValues, walletValues;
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
        private float revealStarted;
        private string viewedContract;
        private ExpeditionHud hud;
        private static readonly Color Gold = new Color(.72f, .60f, .37f);
        private static readonly Color Paper = new Color(.90f, .84f, .70f);

        private void Awake()
        {
            hud = GetComponent<ExpeditionHud>();
            for (int i = 0; i < posters.Length; i++)
            {
                int slot = i;
                posters[i].Button.onClick.AddListener(() => hud.BrowseContract(posterIndices[slot]));
            }
        }

        public void RenderMenu(ExpeditionScreen screen, TrialSession session, int selected)
        {
            bool contracts = screen == ExpeditionScreen.Contracts && !session.Busy;
            bool smithOpen = screen == ExpeditionScreen.Smith && !session.Busy;
            bool illustrated = !session.Busy && (screen == ExpeditionScreen.Main || screen == ExpeditionScreen.Result);
            board.SetActive(contracts);
            smith.SetActive(smithOpen);
            gallery.SetActive(illustrated);
            rewards.SetActive(illustrated && screen != ExpeditionScreen.Main);
            description.gameObject.SetActive(!contracts && !smithOpen && (screen != ExpeditionScreen.Options || session.Busy));
            menu.sizeDelta = contracts ? new Vector2(1680, 1000) : new Vector2(1320, 840);
            menu.Find("GuildFooter").gameObject.SetActive(!contracts);
            actionList.anchoredPosition = new Vector2(-35, screen == ExpeditionScreen.Join ? -260 : contracts ? -650 : -160);
            actionList.sizeDelta = new Vector2(450, contracts ? 300 : 520);
            actionList.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = contracts ? 8 : 14;
            for (int i = 0; i < actionIcons.Length; i++)
            {
                var button = actionIcons[i].transform.parent.GetComponent<UnityEngine.UI.Button>();
                var element = button.GetComponent<UnityEngine.UI.LayoutElement>();
                element.preferredHeight = contracts ? 48 : 74;
                element.ignoreLayout = contracts && i < 2;
                if (element.ignoreLayout)
                {
                    var rect = (RectTransform)button.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                    rect.anchoredPosition = new Vector2(-1141 + i * 540, -30); rect.sizeDelta = new Vector2(510, 48);
                }
                var colors = button.colors;
                colors.normalColor = i == (contracts ? 2 : 0) ? new Color(.44f, .2f, .23f) : new Color(.16f, .19f, .22f);
                button.colors = colors;
            }
            bool tiles = illustrated && screen != ExpeditionScreen.Main;
            description.rectTransform.anchoredPosition = new Vector2(64, tiles ? -566 : illustrated ? -446 : -160);
            description.rectTransform.sizeDelta = new Vector2(650, tiles ? 190 : illustrated ? 285 : 570);
            if (screen != lastScreen) { lastScreen = screen; revealStarted = Time.unscaledTime; }
            if (session.Busy) return;
            for (int i = 0; i < actionIcons.Length; i++)
                actionIcons[i].sprite = screen == ExpeditionScreen.Smith && i < 2 ? equipmentIcons[i] :
                    screen == ExpeditionScreen.Record && i < 3 ? abilityIcons[i] : equipmentIcons[3];
            if (contracts) RenderBoard(session, selected);
            if (smithOpen) RenderSmith(session);
            if (!illustrated) return;
            galleryPortrait.sprite = portraits[screen == ExpeditionScreen.Result ? Mathf.Clamp(session.Contract.BossNumber, 1, 5) : 0];
            galleryCaption.text = screen == ExpeditionScreen.Result ? session.Contract.Boss.DisplayName : "CINCO SELLOS.\nUN JURAMENTO.";
            resultSeal.gameObject.SetActive(screen == ExpeditionScreen.Result);
            if (screen == ExpeditionScreen.Main)
                description.text = "Acepta un contrato. Prepara tu acero. Regresa con el sello.\n\n" + session.Status + "\n" + session.Progression?.Message;
            else
            {
                bool victory = session.Boss.Result == AttemptPhase.Victory;
                var receipt = session.AppliedReward;
                resultSeal.color = victory ? Gold : new Color(.65f, .25f, .28f);
                galleryCaption.text = victory ? "VICTORIA · SELLO DEL GREMIO" : "CAÍDO, PERO NO OLVIDADO";
                SetRewards(new[] { receipt == null ? "—\nMONEDAS" : $"+{receipt.Coins}\nMONEDAS",
                    receipt == null ? "—\nMATERIALES" : $"+{receipt.Iron + receipt.Fangs + receipt.Cores}\n" + (receipt.Iron > 0 ? "HIERRO" : receipt.Fangs > 0 ? "COLMILLOS" : "NÚCLEOS"),
                    receipt == null ? "—\nEXPERIENCIA" : $"+{receipt.Experience}\nEXPERIENCIA" });
                rewardIcons[0].sprite = equipmentIcons[4];
                rewardIcons[1].sprite = materialIcons[receipt == null || receipt.Iron > 0 ? 0 : receipt.Fangs > 0 ? 1 : 2];
                rewardIcons[2].sprite = experienceSymbol;
                description.text = victory ? receipt == null ? "PAGO SIN CONFIRMAR\n" + session.Status + "\nReintenta guardar antes de salir." :
                    "PAGO APLICADO Y GUARDADO · Victoria registrada.\n" + (string.IsNullOrEmpty(receipt.GrantedSeal) ? "" : "Sello obtenido: " + CampaignRules.SealNames[Array.IndexOf(CampaignRules.BossIds, receipt.GrantedSeal)] + "\n") +
                    (receipt.GrantedSupremeGuild ? "Título obtenido: Gremio Supremo\n" : "") + ExpeditionHud.Wallet(session.Progression.Profile) :
                    "Sin pago ni pérdida de recursos.\nObserva la preparación. Castiga la recuperación.";
                if (session.IsOnline) description.text += session.PaymentsSaved ? "\nRegreso coordinado por el anfitrión." : "\nEsperando guardado de todos los pagos.";
            }
            if (session.UsingTestProfile) description.text = "PERFIL DE PRUEBA · DATOS AISLADOS\n" + description.text;
        }

        private void SetRewards(string[] values)
        {
            for (int i = 0; i < rewardValues.Length; i++) rewardValues[i].text = values[i];
        }

        private void RenderSmith(TrialSession session)
        {
            var profile = session.Progression.Profile;
            RenderWallet(smithWalletValues, profile);
            smithRanks[0].text = $"ESPADA · {profile.SwordRank} / III";
            smithRanks[1].text = $"ESCUDO · {profile.ShieldRank} / III";
            smithBonuses[0].text = $"+{profile.SwordRank * 8}% de daño";
            smithBonuses[1].text = $"−{profile.ShieldRank * 5}% coste de bloqueo";
            smithCharges.text = $"{session.Hunter?.Combat.HealingCharges ?? 0} CURAS";
            smithMessage.text = "Mejoras por rango · Compra y guardado individual.\n" + session.Progression.Message;
            if (session.UsingTestProfile) smithMessage.text = "PERFIL DE PRUEBA · DATOS AISLADOS\n" + smithMessage.text;
        }

        private static void RenderWallet(TMP_Text[] values, PlayerProfile profile)
        {
            values[0].text = profile.Coins.ToString();
            values[1].text = profile.Level.ToString();
            values[2].text = profile.Level < 10 ? $"{profile.Experience}/{CampaignRules.ExperienceForLevel(profile.Level + 1)}" : $"{profile.Experience} · MÁX.";
            values[3].text = profile.Iron.ToString();
            values[4].text = profile.Fangs.ToString();
            values[5].text = profile.Cores.ToString();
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
                poster.Difficulty.text = contract.Difficulty.ToUpperInvariant();
                poster.Requirement.text = eligible ? contract.ArenaDisplayName : contract.Requirements;
                poster.Lock.gameObject.SetActive(!eligible);
                poster.Seal.gameObject.SetActive(index == selected);
                poster.Frame.color = index == selected ? Gold : new Color(.35f, .28f, .20f, .65f);
                var condition = PreviewCondition(session, contract);
                poster.Coins.text = EncounterConditionRules.Coins(contract.ExpectedCoins, contract.DifficultyIndex, condition).ToString();
                poster.Materials.text = (contract.ExpectedIron + contract.ExpectedFangs + contract.ExpectedCores).ToString();
                poster.Material.sprite = materialIcons[contract.ExpectedIron > 0 ? 0 : contract.ExpectedFangs > 0 ? 1 : 2];
                poster.Experience.text = contract.ExpectedExperience.ToString();
                // Locked posters remain inspectable; proposal/confirmation keep their existing validation.
                poster.Button.interactable = true;
            }
            var viewed = contracts[selected];
            detailPortrait.sprite = portraits[Mathf.Clamp(viewed.BossNumber, 1, 5)];
            if (viewedContract != viewed.Id)
            {
                viewedContract = viewed.Id;
                detailText.GetComponentInParent<UnityEngine.UI.ScrollRect>().content.anchoredPosition = Vector2.zero;
            }
            detailName.text = viewed.Boss.DisplayName;
            detailText.text = viewed.ArenaDisplayName + " · " + viewed.Difficulty + "\n" + BossDescription(viewed.BossNumber) +
                "\n\n" + (viewed.DifficultyIndex == 2 ? viewed.Conditions : EncounterConditionRules.Name(PreviewCondition(session, viewed)) + "\n" + EncounterConditionRules.Description(PreviewCondition(session, viewed))) +
                "\n\n" + viewed.Requirements + (!viewed.IsAvailable ? "\nENCUENTRO NO DISPONIBLE" : "") +
                $"\nVida ×{CampaignRules.BossHealthMultiplier(viewed.DifficultyIndex):0.00} · Daño ×{CampaignRules.BossDamageMultiplier(viewed.DifficultyIndex):0.00}";
            proposal.text = "PROPUESTA · " + session.Contract.DisplayName + "\n" + session.ConditionDescription + "\n" +
                (session.PartyReady ? "LISTOS PARA PARTIR" : "Pendiente de confirmar preparación") +
                (session.IsOnline ? "\n" + session.RoomDescription(false) : "");
            var proposed = session.Contract;
            paymentValues[0].text = EncounterConditionRules.Coins(proposed.ExpectedCoins, proposed.DifficultyIndex, session.Condition) + " MONEDAS";
            paymentValues[1].text = (proposed.ExpectedIron + proposed.ExpectedFangs + proposed.ExpectedCores) + " " +
                (proposed.ExpectedIron > 0 ? "HIERRO" : proposed.ExpectedFangs > 0 ? "COLMILLOS" : "NÚCLEOS");
            paymentValues[2].text = proposed.ExpectedExperience + " XP";
            paymentMaterial.sprite = materialIcons[proposed.ExpectedIron > 0 ? 0 : proposed.ExpectedFangs > 0 ? 1 : 2];
            RenderWallet(walletValues, session.Progression.Profile);
        }

        private static EncounterCondition PreviewCondition(TrialSession session, ContractDefinition contract) =>
            contract.Id == session.Contract.Id ? session.Condition : contract.DifficultyIndex == 2 ?
                EncounterConditionRules.Legendary(contract.BossNumber) : EncounterCondition.None;

        public static string BossDescription(int boss) => boss switch
        {
            2 => "Una bestia del brezal. Lee sus embestidas y conserva espacio para esquivar.",
            3 => "Un centinela de piedra. Estudia sus ondas y golpea cuando descubra el núcleo.",
            4 => "El verdugo de la cripta encadena su acero. Espera el final de su secuencia.",
            5 => "El soberano custodia el trono en ruinas. Mantén la calma ante su furia.",
            _ => "Acero entre cenizas. Observa la preparación y castiga la recuperación."
        };

        public static float CooldownFraction(ActiveAbility ability, float seconds) =>
            Mathf.Clamp01(seconds / (ability == ActiveAbility.Impulso ? 25f : ability == ActiveAbility.Aliento ? 30f : 35f));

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
            if (!ready) { foreach (var ally in allies) ally.Root.SetActive(false); return; }
            if (!session.IsExpedition) return; // Retain the diagnostic trial text and test controls.
            healthValue.text = $"{hunter.Health:0} / {hunter.MaxHealth:0}";
            staminaValue.text = $"{hunter.Stamina:0} / {hunter.MaxStamina:0}";
            combatStatus.text = hunter.IsDowned ? $"DERRIBADO · {hunter.DownedSeconds:0.0}s" : hunter.IsSpectating ? "ESPECTADOR" : "";
            for (int i = 0; i < flasks.Length; i++) flasks[i].color = i < hunter.HealingCharges ? Paper : new Color(.4f, .4f, .4f, .35f);
            abilityIcon.sprite = abilityIcons[Mathf.Clamp((int)hunter.EquippedAbility, 0, abilityIcons.Length - 1)];
            cooldown.fillAmount = CooldownFraction(hunter.EquippedAbility, hunter.AbilityCooldownSeconds);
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
                if (state != previousState || boss.Phase != previousPhase)
                { previousState = state; previousPhase = boss.Phase; pulseUntil = Time.unscaledTime + .45f; }
                float scale = 1 + .16f * Mathf.Clamp01((pulseUntil - Time.unscaledTime) / .45f);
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
            }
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
                    }
            for (; row < allies.Length; row++) allies[row].Root.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!rewards.activeInHierarchy) return;
            float t = Mathf.Clamp01((Time.unscaledTime - revealStarted) / .3f);
            rewards.transform.localScale = Vector3.one * Mathf.Lerp(.96f, 1, Mathf.SmoothStep(0, 1, t));
        }
    }
}
