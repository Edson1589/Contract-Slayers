using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class TrialSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        [SerializeField] private NetworkObject hunterPrefab;
        internal HunterController HunterTemplate => hunterPrefab.GetComponent<HunterController>();
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private ContractDefinition contract;
        [SerializeField] private ContractDefinition[] contracts = Array.Empty<ContractDefinition>();
        [SerializeField] private HunterInput input;
        [SerializeField] private HunterCamera hunterCamera;
        [SerializeField] private NetworkObject dummyPrefab;
        [SerializeField] private NetworkObject emitterPrefab;
        private NetworkRunner runner;
        private bool busy;
        private bool destroying;
        public HunterController Hunter { get; private set; }
        public TrainingDummy Dummy { get; private set; }
        public TrainingEmitter Emitter { get; private set; }
        public BossController Boss { get; private set; }
        public bool IsBossTrial => Boss != null;
        public bool Busy => busy || sceneLoading || (Room != null && Room.Object.IsValid && Room.Travelling);
        public bool IsRunning => runner != null && runner.IsRunning;
        public string Status { get; private set; } = "Sin sesión";
        public int AttemptNumber { get; private set; }
        public ContractDefinition Contract => IsOnline && Room != null && Room.Object.IsValid ? FindContract(Room.ContractId.ToString()) ?? contract : contract;
        public ContractDefinition[] Contracts => contracts;
        public ContractDefinition FindContract(string id) => Array.Find(contracts, item => item != null && item.IsAvailable && item.Id == id) ??
            (contract != null && contract.IsAvailable && contract.Id == id ? contract : null);
        public AttemptPhase? LastAttemptResult { get; private set; }

        private void Start()
        {
            Options.Apply(hunterCamera);
            input.SetUiCapture(true);
        }

        public async void StartSession() => await StartExpeditionSession();

        public async void StopSession()
        {
            if (busy || destroying) return;
            CloseAttempt();
            CaptureLocalAbandonment();
            SettleVictory();
            busy = true;
            Status = "Finalizando sesión…";
            try
            {
                await CleanupRunner();
                Status = "Sesión finalizada";
            }
            catch (Exception error)
            {
                Status = "Error al finalizar: " + error.Message;
                Debug.LogError("Solo session shutdown failed: " + error, this);
            }
            finally { busy = false; if (!destroying) input.SetMenuOpen(true); }
        }

        private async Task CleanupRunner()
        {
            CloseAttempt();
            SettleVictory();
            roomDisconnected = true;
            Room = null; IsOnline = false; RoomCode = ""; sceneLoading = false; onlineLockTarget = null;
            contract = FindContract(PlayerProfile.InitialContractId) ?? contract;
            sentProfileRevision = -1; sentSceneGeneration = -1;
            attemptReward = null; settlementObserved = null;
            if (input != null) input.ClearPending();
            PracticeActive = false;
            practiceRequested = false;
            CurrentInteraction = null;
            SceneContext = null;
            interactions = Array.Empty<RefugeInteraction>();
            Hunter = null;
            Dummy = null;
            Emitter = null;
            Boss = null;
            if (hunterCamera != null) hunterCamera.Bind(null);
            var oldRunner = runner;
            runner = null;
            if (oldRunner == null) return;
            try { await oldRunner.Shutdown(destroyGameObject: false); }
            finally { if (oldRunner != null) Destroy(oldRunner.gameObject); }
        }

        private async void OnDestroy()
        {
            destroying = true;
            if (Active == this) Active = null;
            if (busy) return;
            try { await CleanupRunner(); }
            catch (Exception error) { Debug.LogWarning("Solo teardown failed: " + error.Message); }
        }

        public void OnInput(NetworkRunner source, NetworkInput networkInput)
        {
            var intent = input.Consume(hunterCamera.Yaw);
            if (IsOnline) localInteractPending |= intent.Presses.IsSet(HunterButton.Interact);
            networkInput.Set(intent);
        }
        public void EmitTestAttack(TrainingAttack attack)
        {
            if (runner == null || runner.GameMode != GameMode.Single) return;
            if (IsExpedition && IsRefuge)
            {
                EnsurePracticeActors();
                if (Emitter.Mode == TrainingAttack.None && !PracticeActive)
                {
                    PlaceForPracticeAttack();
                    hunterCamera.Bind(Hunter);
                }
            }
            if (Emitter != null) Emitter.TryEmit(attack);
        }

        public void ResolveTrainingTick()
        {
            if (runner == null || runner.GameMode != GameMode.Single) return;
            if (Emitter != null) Emitter.ResolveTick();
            if (IsExpedition && IsRefuge) ReleaseIdlePracticeActors();
        }
        public void RestoreTraining()
        {
            if (runner == null || runner.GameMode != GameMode.Single) return;
            if (Dummy != null) Dummy.Restore();
            if (Emitter != null) Emitter.ResetEmitter();
            if (Boss != null)
            {
                // The hunter was already reset by this tick; do not finish its replacement attempt.
                if (Boss.AttemptFinished) LastAttemptResult = Boss.Result;
                else if (Boss.Result == AttemptPhase.Combat) LastAttemptResult = AttemptPhase.Abandoned;
                Boss.Restore();
                if (IsExpedition) { Boss.PrepareEncounter(); SceneContext.ArenaGate.enabled = false; }
                else AttemptNumber++;
                input.ClearPending();
                input.SetMenuOpen(false);
                hunterCamera.Bind(Hunter);
                hunterCamera.SetLockTarget(Boss.LockPoint);
            }
            if (IsExpedition && IsRefuge) RestorePractice();
        }
        private void CloseAttempt()
        {
            if (Boss == null || Boss.Object == null || !Boss.Object.IsValid) return;
            Boss.AbandonEncounter();
            if (Boss.AttemptFinished) LastAttemptResult = Boss.Result;
            else if (Boss.Result == AttemptPhase.Combat) LastAttemptResult = AttemptPhase.Abandoned;
        }
        public void OnInputMissing(NetworkRunner source, PlayerRef player, NetworkInput networkInput) => networkInput.Set(default(HunterNetworkInput));
        internal event Action SessionInterrupted;

        public void OnShutdown(NetworkRunner source, ShutdownReason reason)
        {
            if (source != runner || destroying) return;
            if (IsOnline && !roomDisconnected) SessionInterrupted?.Invoke();
            CaptureLocalAbandonment();
            SettleVictory();
            roomDisconnected = true;
            PracticeActive = false;
            practiceRequested = false;
            CurrentInteraction = null;
            SceneContext = null;
            interactions = Array.Empty<RefugeInteraction>();
            Hunter = null;
            Dummy = null;
            Emitter = null;
            Boss = null;
            hunterCamera.Bind(null);
            Status = "Sesión cerrada: " + reason;
            input.ClearPending();
            input.SetMenuOpen(true);
            runner = null;
            Room = null; IsOnline = false; RoomCode = ""; sceneLoading = false; onlineLockTarget = null;
            attemptReward = null; settlementObserved = null;
            // Confirmed profile commits survive; unconfirmed payments are canceled on host loss.
            Status = "Sesión finalizada: " + ConnectionError(reason) + " Los pagos ya guardados se conservan.";
            Destroy(source.gameObject);
        }
        public void OnPlayerJoined(NetworkRunner source, PlayerRef player)
        {
            if (source == runner && IsOnline && source.IsServer)
            {
                if (Room != null && (!Room.InRefuge || Room.Travelling)) { source.Disconnect(player); return; }
                if (Room != null) Room.AddMember(player);
                if (!busy) SpawnOnlineHunter(player);
                if (player == source.LocalPlayer && Hunter != null) source.SetPlayerObject(player, Hunter.Object);
                return;
            }
            if (source != runner || player != source.LocalPlayer || Hunter == null) return;
            // Single mode can add its local player after StartGame returns, replacing the earlier player metadata.
            source.SetPlayerObject(player, Hunter.Object);
        }
        public void OnPlayerLeft(NetworkRunner source, PlayerRef player)
        {
            if (source != runner || !IsOnline || !source.IsServer) return;
            if (source.TryGetPlayerObject(player, out var obj) && obj.IsValid) source.Despawn(obj);
            if (Room != null) Room.RemoveMember(player);
        }
        public void OnConnectedToServer(NetworkRunner source) { }
        public void OnDisconnectedFromServer(NetworkRunner source, NetDisconnectReason reason)
        {
            if (source != runner || !IsOnline) return;
            if (!roomDisconnected) SessionInterrupted?.Invoke();
            roomDisconnected = true;
            CaptureLocalAbandonment();
            Status = "Conexión finalizada: " + reason + ". Los pagos ya guardados se conservan.";
        }
        public void OnConnectRequest(NetworkRunner source, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
            if (source == runner && IsOnline && source.IsServer && Room != null && Room.InRefuge && !Room.Travelling &&
                Room.Members.Count < PrivateRoomRules.Capacity && token != null &&
                System.Text.Encoding.UTF8.GetString(token) == PrivateRoomRules.Protocol) request.Accept();
            else request.Refuse();
        }
        public void OnConnectFailed(NetworkRunner source, NetAddress address, NetConnectFailedReason reason) { }
        public void OnUserSimulationMessage(NetworkRunner source, SimulationMessagePtr message) { }
        public void OnSessionListUpdated(NetworkRunner source, List<SessionInfo> sessions) { }
        public void OnCustomAuthenticationResponse(NetworkRunner source, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner source, HostMigrationToken token) { }
        public void OnSceneLoadDone(NetworkRunner source)
        {
            if (source != runner || !IsOnline) return;
            sceneLoading = false;
            SceneContext = null; sentSceneGeneration = -1;
        }
        public void OnSceneLoadStart(NetworkRunner source)
        {
            if (source != runner || !IsOnline) return;
            sceneLoading = true; SceneContext = null; Hunter = null; Boss = null; Dummy = null; Emitter = null;
            onlineLockTarget = null; CurrentInteraction = null;
            attemptReward = null; settlementObserved = null;
            hunterCamera.Bind(null); input.ClearPending(); input.SetUiCapture(true);
            if (!source.IsServer) Status = "Viajando con el anfitrión...";
        }
        public void OnObjectExitAOI(NetworkRunner source, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner source, NetworkObject obj, PlayerRef player) { }
        public void OnReliableDataReceived(NetworkRunner source, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner source, PlayerRef player, ReliableKey key, float progress) { }
    }
}
