using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers
{
    public sealed partial class TrialSession
    {
        [SerializeField] private NetworkObject privateRoomPrefab;
        public PrivateRoomState Room { get; private set; }
        public bool IsOnline { get; private set; }
        public bool IsHost => !IsOnline || (runner != null && runner.IsServer);
        public string RoomCode { get; private set; } = "";
        internal bool HasRoom => Room != null && Room.Object != null && Room.Object.IsValid;
        public bool ContractProposed => IsOnline && HasRoom && Room.Proposed;
        public bool PartyReady => HasRoom && Room.AllReady;
        internal bool CountingDown => IsRefuge && HasRoom && Room.DepartureCountdown.IsRunning;
        internal float CountdownRemaining => CountingDown ? Room.DepartureCountdown.RemainingTime(runner) ?? 0 : 0;
        internal bool LocalHunterReady => HasRoom && Room.Members.TryGet(runner.LocalPlayer, out var member) && member.Ready;
        internal bool CanProposeContract => IsRefuge && !Busy && !CountingDown && LocalProfileBlocker == null;
        internal bool HostCanDepart => IsHost && IsRefuge && !Busy && LocalProfileBlocker == null;
        internal string LocalProfileBlocker
        {
            get
            {
                if (Progression == null || !Progression.CanSave) return "Tu perfil no está disponible para guardar.";
                if (!HasRoom || runner == null || !Room.Members.TryGet(runner.LocalPlayer, out var member))
                    return "Sincronizando tu cazador…";
                if (!member.ProfileReceived && Room.ProfileInUse(runner.LocalPlayer, Progression.Profile.ProfileId))
                    return "Otro cazador ya usa este perfil.";
                if (!member.ProfileReceived || member.ProfileRevision != Progression.Revision)
                    return "Sincronizando tu perfil con el anfitrión…";
                if (!member.CanSave) return "El anfitrión no pudo validar tu perfil para la sala.";
                if (member.SceneGeneration != Room.SceneGeneration || !Room.HunterNames.ContainsKey(runner.LocalPlayer))
                    return "Sincronizando tu cazador con la sala…";
                return null;
            }
        }
        public bool PaymentsSaved => !IsOnline || HasRoom && Room.AllPaymentsSaved;
        private string roomHunterName;
        private int sentProfileRevision = -1;
        private bool sentProfileCanSave;
        private int sentSceneGeneration = -1;
        private bool sceneLoading;
        private bool roomDisconnected;

        public async void CreatePrivateRoom(string hunterName = "") => await StartPrivateRoom(true, PrivateRoomRules.CreateCode(), hunterName);
        public async void JoinPrivateRoom(string code, string hunterName = "") => await StartPrivateRoom(false, PrivateRoomRules.NormalizeCode(code), hunterName);

        private async Task StartPrivateRoom(bool host, string code, string hunterName)
        {
            if (!IsExpedition || busy || IsRunning || destroying || PendingVictory) return;
            if (!PrivateRoomRules.ValidCode(code)) { Status = "Código inválido: usa las seis letras o números de la sala."; return; }
            if (Progression == null || !Progression.CanSave) { Status = "El perfil personal no está disponible para guardar."; return; }
            busy = true; input.ClearPending(); input.SetUiCapture(true);
            Status = host ? "Creando sala privada..." : "Conectando a sala privada...";
            try
            {
                await CleanupRunner();
                if (destroying) return;
                if (privateRoomPrefab == null || hunterPrefab == null || contract == null || !Contract.IsAvailable)
                    throw new InvalidOperationException("Private room references are incomplete.");
                IsOnline = true; RoomCode = code;
                roomHunterName = PrivateRoomRules.NormalizeHunterName(hunterName);
                roomDisconnected = false;
                sentProfileRevision = -1; sentSceneGeneration = -1;
                runner = new GameObject("PrivateRoomRunner").AddComponent<NetworkRunner>();
                DontDestroyOnLoad(runner.gameObject);
                runner.ProvideInput = true; runner.AddCallbacks(this);
                var result = await runner.StartGame(new StartGameArgs
                {
                    GameMode = host ? GameMode.Host : GameMode.Client,
                    SessionName = PrivateRoomRules.SessionPrefix + code, PlayerCount = PrivateRoomRules.Capacity,
                    IsOpen = true, IsVisible = false, EnableClientSessionCreation = false,
                    ConnectionToken = Encoding.UTF8.GetBytes(PrivateRoomRules.Protocol),
                    SceneManager = runner.gameObject.AddComponent<TrialSceneManager>(),
                    ObjectProvider = runner.gameObject.AddComponent<NetworkObjectProviderDefault>()
                });
                if (!result.Ok) throw new InvalidOperationException(ConnectionError(result.ShutdownReason));
                if (destroying) { await CleanupRunner(); return; }
                if (host)
                {
                    await runner.LoadScene(SceneRef.FromIndex(SceneUtility.GetBuildIndexByScenePath(RefugeScenePath)), LoadSceneMode.Single);
                    Room = runner.Spawn(privateRoomPrefab).GetComponent<PrivateRoomState>();
                    SpawnExpeditionActors(RefugeScenePath);
                }
                Status = "Sala " + code + " · Refugio del gremio";
                input.SetMenuOpen(false);
            }
            catch (Exception error) { await RecoverTransition(error); }
            finally { busy = false; }
        }

        private static string ConnectionError(ShutdownReason reason) => reason switch
        {
            ShutdownReason.GameNotFound => "No existe una sala con ese código. Comprueba código y región.",
            ShutdownReason.GameIsFull => "La sala está llena (máximo cuatro jugadores).",
            ShutdownReason.GameClosed or ShutdownReason.ConnectionRefused => "La sala está cerrada: solo puedes entrar en el refugio.",
            ShutdownReason.GameIdAlreadyExists or ShutdownReason.ServerInRoom => "Ese código ya está en uso. Crea otra sala.",
            _ => "Falló la conexión: " + reason
        };

        internal void AttachRoom(PrivateRoomState room)
        {
            if (room.Runner == runner) { Room = room; sentProfileRevision = -1; sentSceneGeneration = -1; }
        }

        private void SpawnOnlineHunter(PlayerRef player)
        {
            if (runner == null || !runner.IsServer || SceneContext == null || runner.TryGetPlayerObject(player, out _)) return;
            var point = SceneContext.HunterSpawn;
            Vector3 position = point.position;
            for (int slot = 0; slot < PrivateRoomRules.Capacity; slot++)
            {
                position = point.position + point.right * ((slot % 2 == 0 ? -1 : 1) * 1.2f) + point.forward * (slot / 2 * 1.6f);
                Vector3 candidate = position;
                if (!runner.ActivePlayers.Any(p => runner.TryGetPlayerObject(p, out var other) && other.IsValid &&
                    (other.transform.position - candidate).sqrMagnitude < 1.5f * 1.5f)) break;
            }
            var obj = runner.Spawn(hunterPrefab, position, point.rotation, player);
            runner.SetPlayerObject(player, obj);
            if (Room != null && Room.Members.TryGet(player, out var member) && member.ProfileReceived)
                obj.GetComponent<HunterController>().ApplyNetworkLoadout(member);
        }

        private void UpdateOnlineSession()
        {
            if (!IsOnline || !IsRunning) return;
            if (Room == null)
                Room = FindObjectsByType<PrivateRoomState>().FirstOrDefault(r => r.Runner == runner && r.Object.IsValid);
            if (sceneLoading) return;
            if (SceneContext == null)
            {
                var context = FindObjectsByType<ExpeditionScene>().FirstOrDefault(c => c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded);
                if (context != null)
                {
                    SceneContext = ExpeditionScene.RequireContext(context.gameObject.scene);
                    interactions = context.IsRefuge ? FindObjectsByType<RefugeInteraction>() : Array.Empty<RefugeInteraction>();
                    Status = context.IsRefuge ? "Refugio del gremio" : "Zona segura · Esperando a los participantes";
                }
            }
            if (SceneContext == null) return;
            if (runner.IsServer && !busy && HasRoom && Room.Travelling && SceneContext.IsRefuge)
            {
                // The room commits departure on a Fusion tick. Dispatch its scene load once.
                _ = Travel(Contract.ArenaScenePath);
                return;
            }
            if (!SceneContext.IsRefuge && Boss == null) Boss = FindObjectsByType<BossController>().FirstOrDefault(b => b.Runner == runner && b.Object.IsValid);
            if (SceneContext.IsRefuge && Dummy == null) Dummy = FindObjectsByType<TrainingDummy>().FirstOrDefault(d => d.Runner == runner && d.Object.IsValid);
            if (SceneContext.IsRefuge && Emitter == null) Emitter = FindObjectsByType<TrainingEmitter>().FirstOrDefault(e => e.Runner == runner && e.Object.IsValid);
            if (runner.TryGetPlayerObject(runner.LocalPlayer, out var obj) && obj.TryGetComponent<HunterController>(out var local) && Hunter != local)
            {
                Hunter = local; hunterCamera.Bind(local);
                Options.Apply(hunterCamera); input.ClearPending(); input.SetMenuOpen(false);
            }
            if (Boss != null)
            {
                SceneContext.ArenaGate.enabled = Boss.ArenaClosed;
                if (onlineLockTarget != Boss.LockPoint) { onlineLockTarget = Boss.LockPoint; hunterCamera.SetLockTarget(onlineLockTarget); }
            }
            else if (SceneContext.IsRefuge && onlineLockTarget != SceneContext.TrainingFocus)
            { onlineLockTarget = SceneContext.TrainingFocus; hunterCamera.SetLockTarget(onlineLockTarget); }
            if (Room == null || !Room.Object.IsValid || Progression == null) return;
            if (Room.InRefuge && !Room.Travelling && Room.Members.ContainsKey(runner.LocalPlayer) &&
                (sentProfileRevision != Progression.Revision || sentProfileCanSave != Progression.CanSave))
            {
                SendLocalProfile();
            }
            if (!Room.Travelling && Hunter != null && sentSceneGeneration != Room.SceneGeneration)
            {
                sentSceneGeneration = Room.SceneGeneration;
                Room.RPC_SceneReady(sentSceneGeneration);
            }
            if (Hunter != null && IsRefuge) ResolveExpeditionTick(default);
            if (Hunter != null && IsRefuge && localInteractPending)
            { localInteractPending = false; if (CurrentInteraction != null) InteractionRequested?.Invoke(CurrentInteraction.Service); }
        }
        private Transform onlineLockTarget;
        private bool localInteractPending;

        private void SendLocalProfile()
        {
            var profile = Progression.Profile;
            if (!Room.HunterNames.ContainsKey(runner.LocalPlayer)) Room.RPC_HunterName(roomHunterName);
            sentProfileRevision = Progression.Revision;
            sentProfileCanSave = Progression.CanSave;
            Room.RPC_Profile(PrivateRoomRules.Loadout(profile), sentProfileCanSave && profile.IsValid(), sentProfileRevision);
        }

        public string RoomDescription(bool loadout = true)
        {
            if (!IsOnline) return "";
            string region = Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings.FixedRegion;
            string text = "SALA " + RoomCode + " · " + (IsHost ? "Anfitrión" : "Invitado") + " · Región " + region + "\n";
            if (!HasRoom) return text + "Sincronizando participantes...";
            foreach (var pair in Room.Members)
                text += Room.MemberName(pair.Key) + (pair.Key == Room.HostPlayer ? " (anfitrión)" : "") +
                    (pair.Key == runner.LocalPlayer ? " (tú)" : "") + " · " +
                    (Room.ResultConfirmed && pair.Value.Participant ? ExpeditionHud.MemberResultDescription(pair.Value, DisplayedResult) :
                    PrivateRoomRules.AccessBlocker(pair.Value, Contract, Room.SceneGeneration) ??
                    (pair.Value.Saved ? "pago guardado" : pair.Value.Ready ? "Listo" : "Pendiente")) +
                    (loadout ? $"\nEspada {pair.Value.SwordRank}/Escudo {pair.Value.ShieldRank} · {CampaignRules.AbilityName(pair.Value.Ability)}" : "") + "\n";
            return text.TrimEnd();
        }

        public async void RetryExpedition()
        {
            if (!IsOnline) { input.RequestReset(); return; }
            if (!IsHost || Busy || IsRefuge || Boss == null || !CanResetAttempt) return;
            if (!SettleVictory() || !PaymentsSaved || !Room.StartTravel(false)) return;
            await Travel(Contract.ArenaScenePath);
        }
    }
}
