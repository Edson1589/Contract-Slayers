using System;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers
{
    public sealed partial class TrialSession
    {
        public const string MenuScenePath = "Assets/00_Scenes/MainMenu/MainMenu.unity";
        public const string RefugeScenePath = "Assets/00_Scenes/Refuge/GuildRefuge.unity";
        [SerializeField] private bool expeditionFlow;
        [SerializeField] private ExpeditionOptions options = new ExpeditionOptions();
        [SerializeField] private EncounterPresentationSettings presentationSettings;
        public static TrialSession Active { get; private set; }
        public bool IsExpedition => expeditionFlow;
        public ExpeditionOptions Options => options;
        public EncounterPresentationSettings PresentationSettings => presentationSettings;
        internal EncounterStage ArenaStage => IsExpedition && SceneContext is { IsRefuge: false } &&
            Boss != null && Boss.Object != null && Boss.Object.IsValid ? Boss.Stage : EncounterStage.None;
        internal bool PresentingEncounter => EncounterPresentationSettings.IsSequence(ArenaStage);
        public SoloPreparation Preparation { get; } = new SoloPreparation();
        public EncounterCondition Condition => IsOnline && Room != null && Room.Object.IsValid ? Room.Condition : Preparation.Condition;
        public string ConditionDescription => "Encuentro único";
        public string ExpectedReward => Contract.RewardFor(Condition);
        public ExpeditionScene SceneContext { get; private set; }
        public bool IsRefuge => IsExpedition && IsRunning && SceneContext != null && SceneContext.IsRefuge &&
            (!IsOnline || Room != null && Room.InRefuge && !Room.Travelling);
        public RefugeInteraction CurrentInteraction { get; private set; }
        public event Action<RefugeService> InteractionRequested;
        private RefugeInteraction[] interactions = Array.Empty<RefugeInteraction>();

        internal RefugeInteraction FindRefugeStation(RefugeService service)
        {
            foreach (var station in interactions)
                if (station != null && station.isActiveAndEnabled && station.Service == service) return station;
            return null;
        }

        private void Awake()
        {
            contracts = Array.FindAll(contracts, item => item != null && item.IsAvailable);
            if (IsExpedition && Active != null && Active != this) { Destroy(transform.root.gameObject); return; }
            Active = this;
            if (IsExpedition)
            {
                DontDestroyOnLoad(transform.root.gameObject);
                options.LoadAudio();
            }
            InitializeProgression();
        }

        private async Task StartRunner(int buildIndex)
        {
            runner = new GameObject("SoloRunner").AddComponent<NetworkRunner>();
            DontDestroyOnLoad(runner.gameObject);
            runner.ProvideInput = true;
            runner.AddCallbacks(this);
            var result = await runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Single, PlayerCount = 1,
                SceneManager = runner.gameObject.AddComponent<TrialSceneManager>(),
                ObjectProvider = runner.gameObject.AddComponent<NetworkObjectProviderDefault>()
            });
            if (!result.Ok) throw new InvalidOperationException(result.ShutdownReason.ToString());
            // StartGame can finish before initial scene loading; await the actual load before spawning.
            if (!destroying)
                await runner.LoadScene(SceneRef.FromIndex(buildIndex), LoadSceneMode.Single);
        }

        private async Task StartExpeditionSession()
        {
            if (busy || IsRunning || destroying || PendingVictory || Progression == null || !Progression.CanSave) return;
            busy = true;
            Status = "Preparando refugio...";
            input.ClearPending();
            input.SetUiCapture(true);
            try
            {
                await CleanupRunner();
                if (destroying) return;
                int index = SceneUtility.GetBuildIndexByScenePath(RefugeScenePath);
                if (index < 0 || hunterPrefab == null || contract == null || !Contract.IsAvailable)
                    throw new InvalidOperationException("The refuge, Hunter or normal contract is not configured.");
                await StartRunner(index);
                if (destroying) { await CleanupRunner(); return; }
                SpawnExpeditionActors(RefugeScenePath);
                Preparation.Propose(null);
                Status = "Refugio del gremio";
                input.SetMenuOpen(false);
            }
            catch (Exception error) { await RecoverTransition(error); }
            finally { busy = false; }
        }

        internal bool CanAccessContract(ContractDefinition selected) => selected != null && selected.IsAvailable &&
            Progression != null && Progression.CanSave && CampaignRules.Eligible(Progression.Profile, selected.Id);

        internal void ProposeContract(string id, int proposalRevision)
        {
            if (CanProposeContract) Room.RPC_Propose(id, Progression.Revision, proposalRevision);
        }
        internal void SetPreparation(bool ready, string id, int proposalRevision)
        {
            if (!IsOnline || !IsRefuge || Busy || !ContractProposed) return;
            if (ready && (!CanProposeContract || !CanAccessContract(Contract))) return;
            Room.RPC_SetReady(ready, Progression.Revision, proposalRevision, id);
        }

        internal async void BeginExpedition(string id, int proposalRevision = 0)
        {
            if (!IsRefuge || Busy || !IsHost) return;
            var selected = FindContract(id);
            if (!CanAccessContract(selected)) return;
            if (SceneUtility.GetBuildIndexByScenePath(selected.ArenaScenePath) < 0)
            { Status = "La escena solicitada no está incluida en la compilación."; return; }
            if (IsOnline)
            {
                if (ContractProposed && id == Contract.Id) Room.TryStartCountdown(proposalRevision);
                return;
            }
            Preparation.Propose(selected);
            if (!Preparation.Confirm() || !Preparation.TryStart()) return;
            contract = selected;
            await Travel(selected.ArenaScenePath);
        }
        public async void ReturnToRefuge()
        {
            if (!IsExpedition || !IsRunning || busy || IsRefuge || PresentingEncounter) return;
            CloseAttempt();
            if (!SettleVictory()) return;
            if (IsOnline && (!IsHost || !PaymentsSaved || !Room.StartTravel(true)))
            { Status = "El anfitrión coordina el regreso cuando todos los pagos estén guardados."; return; }
            Preparation.ResetReady();
            await Travel(RefugeScenePath);
        }

        private async Task Travel(string path)
        {
            if (busy) return;
            if (runner == null || !runner.IsSceneAuthority)
            {
                Preparation.ResetReady();
                Status = "La sesión no tiene autoridad para viajar.";
                return;
            }
            int index = SceneUtility.GetBuildIndexByScenePath(path);
            if (index < 0) { Preparation.ResetReady(); Status = "La escena solicitada no está incluida en la compilación."; return; }
            busy = true;
            Status = "Viajando...";
            input.ClearPending();
            input.SetUiCapture(true);
            try
            {
                ClearExpeditionActors();
                await runner.LoadScene(SceneRef.FromIndex(index), LoadSceneMode.Single);
                if (destroying) return;
                SpawnExpeditionActors(path);
                if (IsOnline) { Room.CompleteTravel(SceneContext.IsRefuge); sentProfileRevision = -1; sentSceneGeneration = -1; }
                Status = IsRefuge ? "Refugio del gremio" : "Zona segura · Cruza el umbral para comenzar";
                input.SetMenuOpen(false);
            }
            catch (Exception error) { await RecoverTransition(error); }
            finally { busy = false; }
        }

        private async Task RecoverTransition(Exception error)
        {
            Debug.LogError("Expedition transition failed: " + error, this);
            Status = "No se pudo completar el viaje: " + error.Message;
            Preparation.ResetReady();
            try { await CleanupRunner(); }
            catch (Exception cleanup) { Debug.LogError("Expedition cleanup failed: " + cleanup, this); }
            SceneContext = null;
            input.SetMenuOpen(true);
        }

        private void ClearExpeditionActors()
        {
            CloseAttempt();
            AppliedReward = null;
            attemptReward = null;
            settlementObserved = null;
            hunterCamera.Bind(null);
            CurrentInteraction = null;
            if (IsOnline)
                foreach (var player in runner.ActivePlayers)
                    if (runner.TryGetPlayerObject(player, out var obj) && obj.IsValid) runner.Despawn(obj);
            foreach (var actor in new NetworkBehaviour[] { Boss, IsOnline ? null : Hunter })
                if (actor != null && actor.Object != null && actor.Object.IsValid) runner.Despawn(actor.Object);
            Boss = null; Hunter = null;
            SceneContext = null;
        }

        private void SpawnExpeditionActors(string scenePath)
        {
            SceneContext = ExpeditionScene.RequireContext(SceneManager.GetSceneByPath(scenePath));
            spawnPoint = SceneContext.HunterSpawn;
            if (IsOnline)
            {
                foreach (var player in runner.ActivePlayers) SpawnOnlineHunter(player);
                if (runner.TryGetPlayerObject(runner.LocalPlayer, out var local)) Hunter = local.GetComponent<HunterController>();
            }
            else
            {
                var obj = runner.Spawn(hunterPrefab, spawnPoint.position, spawnPoint.rotation, runner.LocalPlayer);
                Hunter = obj.GetComponent<HunterController>();
                runner.SetPlayerObject(runner.LocalPlayer, obj);
            }
            hunterCamera.Bind(Hunter);
            if (SceneContext.IsRefuge)
            {
                hunterCamera.SetLockTarget(null);
                interactions = FindObjectsByType<RefugeInteraction>();
            }
            else
            {
                Boss = runner.Spawn(Contract.EncounterPrefab, SceneContext.BossSpawn.position, SceneContext.BossSpawn.rotation).GetComponent<BossController>();
                Boss.ConfigureDifficulty(Contract.DifficultyIndex);
                Boss.PrepareEncounter();
                if (!Boss.ConfigureCondition(Condition)) throw new InvalidOperationException("The selected encounter condition is not configured.");
                SceneContext.ArenaGate.enabled = false;
                hunterCamera.SetLockTarget(Boss.LockPoint);
                interactions = Array.Empty<RefugeInteraction>();
            }
            if (!IsOnline) Hunter.ApplyProfileLoadout(Progression.Profile, initializeResources: true);
            Options.Apply(hunterCamera);
        }

        internal void BeginArenaPresentation(int participants)
        {
            if (Boss.BeginEncounter(participants)) SceneContext.ArenaGate.enabled = true;
        }

        internal void OnArenaCombatStarted(BossController boss)
        {
            if (boss != Boss) return;
            string attemptId = boss.AttemptId.ToString();
            if (IsOnline) Room.BeginAttempt(attemptId);
            else
            {
                CaptureAttemptReward(attemptId);
                AttemptNumber++;
                Status = "Contrato en combate";
            }
        }

        public void ResolveExpeditionTick(HunterNetworkInput intent)
        {
            if (!IsExpedition || Busy || Hunter == null || (!IsOnline && !Hunter.HasStateAuthority) || SceneContext == null) return;
            if (!SceneContext.IsRefuge)
            {
                if (!IsOnline && !PendingVictory && Boss != null && Boss.CanBeginEncounter && SceneContext.IsInsideArena(Hunter.transform.position))
                    BeginArenaPresentation(1);
                return;
            }
            CurrentInteraction = null;
            float closest = float.MaxValue;
            foreach (var station in interactions)
            {
                if (station == null || !station.IsInRange(Hunter.transform.position)) continue;
                float distance = (station.transform.position - Hunter.transform.position).sqrMagnitude;
                if (distance < closest) { closest = distance; CurrentInteraction = station; }
            }
            if (intent.Presses.IsSet(HunterButton.Interact) && CurrentInteraction != null)
                InteractionRequested?.Invoke(CurrentInteraction.Service);
        }

        public async void QuitApplication()
        {
            if (busy || destroying) return;
            if (!IsOnline && !SettleVictory()) return;
            busy = true;
            input.ClearPending();
            input.SetUiCapture(true);
            try
            {
                await CleanupRunner();
                if (!Application.isEditor) Application.Quit();
                else Status = "Salir cerrará la aplicación en una compilación.";
            }
            catch (Exception error) { Debug.LogError("Quit cleanup failed: " + error, this); Status = "Error al cerrar: " + error.Message; }
            finally { busy = false; }
        }
    }
}
