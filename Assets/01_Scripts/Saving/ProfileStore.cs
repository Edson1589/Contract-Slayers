using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ContractSlayers
{
    public sealed class ProfileStore
    {
        [Serializable]
        private sealed class SaveEnvelope
        {
            public int Version;
            public string Payload;
            public string Checksum;
        }

        public string Path { get; }
        public string BackupPath => Path + ".bak";
        public string TemporaryPath => Path + ".tmp";
        public bool CanWrite { get; private set; }
        public string Notice { get; private set; } = "";
        private bool preserveBackup;

        public ProfileStore(string path) { Path = path; }

        public PlayerProfile Load()
        {
            CanWrite = false;
            preserveBackup = false;
            Notice = "";
            try
            {
                bool unsupported;
                var profile = Read(Path, out unsupported);
                if (unsupported) { Notice = "Perfil de una versión no compatible. No se sobrescribirá."; return new PlayerProfile(); }
                if (profile != null) { CanWrite = true; return profile; }
                profile = Read(BackupPath, out unsupported);
                if (unsupported) { Notice = "Respaldo de una versión no compatible. No se sobrescribirá."; return new PlayerProfile(); }
                if (profile != null)
                {
                    preserveBackup = true;
                    CanWrite = true;
                    Notice = "Perfil recuperado desde el último respaldo válido; puede faltar el último cambio.";
                    return profile;
                }
                if (File.Exists(Path) || File.Exists(BackupPath) || File.Exists(TemporaryPath))
                {
                    Notice = "No se pudo recuperar el perfil. Archivos conservados; guardado y compras bloqueados.";
                    return new PlayerProfile();
                }
                CanWrite = true;
                return new PlayerProfile();
            }
            catch (Exception error) when (IsStorageError(error))
            {
                Notice = "No se pudo leer el perfil. Archivos conservados; guardado bloqueado.";
                return new PlayerProfile();
            }
        }

        public bool TrySave(PlayerProfile profile, out string message)
        {
            message = "";
            if (!CanWrite) { message = Notice; return false; }
            if (profile == null || !profile.IsValid()) { message = "El perfil contiene valores inválidos; no se guardó."; return false; }
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                string payload = JsonUtility.ToJson(profile);
                string json = JsonUtility.ToJson(new SaveEnvelope { Version = PlayerProfile.CurrentVersion, Payload = payload, Checksum = Digest(payload) });
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                using (var file = new FileStream(TemporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                if (File.Exists(Path))
                {
                    // A corrupt primary must not replace the valid backup during recovery.
                    if (preserveBackup) File.Copy(Path, Path + ".corrupt-" + Guid.NewGuid().ToString("N"));
                    File.Replace(TemporaryPath, Path, preserveBackup ? null : BackupPath);
                }
                else
                {
                    File.Move(TemporaryPath, Path);
                    // The primary is committed first; an uncommitted candidate must never become a recovery backup.
                    if (!File.Exists(BackupPath))
                    {
                        try { File.Copy(Path, BackupPath); }
                        catch (Exception error) when (IsStorageError(error))
                        { Notice = "Perfil guardado; no se pudo crear el respaldo inicial."; return true; }
                    }
                }
                preserveBackup = false;
                Notice = "";
                return true;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                message = "No se pudo guardar. El cambio no se confirmó; revisa el almacenamiento y reintenta.";
                return false;
            }
        }

        private static PlayerProfile Read(string path, out bool unsupported)
        {
            unsupported = false;
            if (!File.Exists(path)) return null;
            try
            {
                var envelope = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path, Encoding.UTF8));
                if (envelope == null || string.IsNullOrEmpty(envelope.Payload) || envelope.Checksum != Digest(envelope.Payload)) return null;
                var profile = JsonUtility.FromJson<PlayerProfile>(envelope.Payload);
                unsupported = envelope.Version < 1 || envelope.Version > PlayerProfile.CurrentVersion ||
                    profile != null && (profile.Version != envelope.Version);
                if (!unsupported && profile != null && profile.Version == 1)
                {
                    // Validate the legacy budget before deriving levels from previously banked XP.
                    if (profile.Level < 1 || profile.Level > 10 || profile.HealthPoints < 0 || profile.StaminaPoints < 0 || profile.SpeedPoints < 0 ||
                        profile.HealthPoints + profile.StaminaPoints + profile.SpeedPoints > profile.Level - 1 ||
                        !PlayerProfile.ValidIds(profile.Victories) || !PlayerProfile.ValidIds(profile.LegendarySeals) ||
                        !PlayerProfile.ValidIds(profile.UnlockedContracts) || !PlayerProfile.ValidIds(profile.UnlockedAbilities) ||
                        !profile.UnlockedContracts.Contains(PlayerProfile.InitialContractId) || !profile.UnlockedAbilities.Contains(PlayerProfile.ImpulsoId) ||
                        profile.EquippedAbility == null || profile.EquippedAbility != "" && !profile.UnlockedAbilities.Contains(profile.EquippedAbility)) return null;
                    profile.Version = PlayerProfile.CurrentVersion;
                    if (profile.EquippedAbility == "") profile.EquippedAbility = PlayerProfile.ImpulsoId;
                    CampaignRules.Synchronize(profile);
                }
                if (!unsupported && profile != null && profile.Version == 2)
                {
                    if (!PlayerProfile.ValidIds(profile.LegendarySeals)) return null;
                    profile.Version = PlayerProfile.CurrentVersion;
                    profile.SupremeGuild = CampaignRules.SealMask(profile) == 31;
                }
                return !unsupported && profile != null && profile.IsValid() ? profile : null;
            }
            catch (ArgumentException) { return null; }
        }

        private static string Digest(string value)
        {
            using (var hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        private static bool IsStorageError(Exception error) => error is IOException || error is UnauthorizedAccessException ||
            error is System.Security.SecurityException || error is NotSupportedException || error is ArgumentException;
    }
}
