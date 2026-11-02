using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers
{
    public sealed partial class TrialSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        [SerializeField] private NetworkObject hunterPrefab;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private ContractDefinition contract;
        [SerializeField] private HunterInput input;
        [SerializeField] private HunterCamera hunterCamera;
        [SerializeField] private NetworkObject dummyPrefab;
        [SerializeField] private NetworkObject emitterPrefab;
        [SerializeField] private Transform trainingSpawn;
        [SerializeField] private Transform emitterSpawn;
        [SerializeField] private NetworkObject bossPrefab;
        [SerializeField] private Transform bossSpawn;
        private NetworkRunner runner;
        private bool busy;
        private bool destroying;
        public HunterController Hunter { get; private set; }
        public TrainingDummy Dummy { get; private set; }
        public TrainingEmitter Emitter { get; private set; }
        public BossController Boss { get; private set; }
        public bool IsBossTrial => IsExpedition ? Boss != null : bossPrefab != null;
        public bool Busy => busy;
        public bool IsRunning => runner != null && runner.IsRunning;
        public string Status { get; private set; } = "Sin sesión";
        public int AttemptNumber { get; private set; }
        public ContractDefinition Contract => contract;

        private void Start()
        {
            if (!IsExpedition) StartSession();
            else { Options.Apply(hunterCamera); input.SetUiCapture(true); }
        }

        public async void StartSession()
        {
            if (IsExpedition) { await StartExpeditionSession(); return; }
            if (busy || IsRunning || destroying) return;
            busy = true;
            Status = "Iniciando sesión individual…";
            try
            {
                await CleanupRunner();
                if (destroying) return;
                if (hunterPrefab == null || spawnPoint == null || contract == null ||
                    (IsBossTrial ? bossSpawn == null : dummyPrefab == null || emitterPrefab == null || trainingSpawn == null || emitterSpawn == null))
                    throw new InvalidOperationException("Trial scene references are incomplete.");
                int buildIndex = gameObject.scene.buildIndex;
                if (buildIndex < 0) throw new InvalidOperationException("Add TestArena to the build scene list.");
                await StartRunner(buildIndex, LoadSceneMode.Additive);
                if (destroying) { await CleanupRunner(); return; }
                var spawned = runner.Spawn(hunterPrefab, spawnPoint.position, spawnPoint.rotation, runner.LocalPlayer);
                runner.SetPlayerObject(runner.LocalPlayer, spawned);
                Hunter = spawned.GetComponent<HunterController>();
                if (IsBossTrial)
                    Boss = runner.Spawn(bossPrefab, bossSpawn.position, bossSpawn.rotation).GetComponent<BossController>();
                else
                {
                    Dummy = runner.Spawn(dummyPrefab, trainingSpawn.position, trainingSpawn.rotation).GetComponent<TrainingDummy>();
                    Emitter = runner.Spawn(emitterPrefab, emitterSpawn.position, emitterSpawn.rotation).GetComponent<TrainingEmitter>();
                }
                hunterCamera.Bind(Hunter);
                if (Boss != null) hunterCamera.SetLockTarget(Boss.LockPoint);
                AttemptNumber++;
                Status = "Individual · Preparación";
                input.SetMenuOpen(false);
            }
            catch (Exception error)
            {
                Status = "Error al iniciar: " + error.Message;
                Debug.LogError("Solo session startup failed: " + error, this);
                try { await CleanupRunner(); }
                catch (Exception cleanupError) { Debug.LogError("Solo cleanup failed: " + cleanupError, this); }
                if (!destroying) input.SetMenuOpen(true);
            }
            finally { busy = false; }
        }

        public async void StopSession()
        {
            if (busy || destroying) return;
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

        public void OnInput(NetworkRunner source, NetworkInput networkInput) => networkInput.Set(input.Consume(hunterCamera.Yaw));
        public void EmitTestAttack(TrainingAttack attack) { if (Emitter != null && runner != null && runner.GameMode == GameMode.Single) Emitter.TryEmit(attack); }
        public void ResolveTrainingTick() { if (Emitter != null && runner != null && runner.GameMode == GameMode.Single) Emitter.ResolveTick(); }
        public void RestoreTraining()
        {
            if (runner == null || runner.GameMode != GameMode.Single) return;
            if (Dummy != null) Dummy.Restore();
            if (Emitter != null) Emitter.ResetEmitter();
            if (Boss != null)
            {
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
        public void OnInputMissing(NetworkRunner source, PlayerRef player, NetworkInput networkInput) => networkInput.Set(default(HunterNetworkInput));
        public void OnShutdown(NetworkRunner source, ShutdownReason reason)
        {
            if (source != runner || destroying) return;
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
            Destroy(source.gameObject);
        }
        public void OnPlayerJoined(NetworkRunner source, PlayerRef player)
        {
            if (source != runner || player != source.LocalPlayer || Hunter == null) return;
            // Single mode can add its local player after StartGame returns, replacing the earlier player metadata.
            source.SetPlayerObject(player, Hunter.Object);
        }
        public void OnPlayerLeft(NetworkRunner source, PlayerRef player) { }
        public void OnConnectedToServer(NetworkRunner source) { }
        public void OnDisconnectedFromServer(NetworkRunner source, NetDisconnectReason reason) { }
        public void OnConnectRequest(NetworkRunner source, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) => request.Refuse();
        public void OnConnectFailed(NetworkRunner source, NetAddress address, NetConnectFailedReason reason) { }
        public void OnUserSimulationMessage(NetworkRunner source, SimulationMessagePtr message) { }
        public void OnSessionListUpdated(NetworkRunner source, List<SessionInfo> sessions) { }
        public void OnCustomAuthenticationResponse(NetworkRunner source, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner source, HostMigrationToken token) { }
        public void OnSceneLoadDone(NetworkRunner source) { }
        public void OnSceneLoadStart(NetworkRunner source) { }
        public void OnObjectExitAOI(NetworkRunner source, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner source, NetworkObject obj, PlayerRef player) { }
        public void OnReliableDataReceived(NetworkRunner source, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner source, PlayerRef player, ReliableKey key, float progress) { }
    }
}
