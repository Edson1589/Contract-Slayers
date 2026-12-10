using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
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
        public string JournalPath => Path + ".receipts";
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
                if (profile != null) return FinishLoad(profile, Path);
                profile = Read(BackupPath, out unsupported);
                if (unsupported) { Notice = "Respaldo de una versión no compatible. No se sobrescribirá."; return new PlayerProfile(); }
                if (profile != null)
                {
                    preserveBackup = true;
                    CanWrite = true;
                    Notice = "Perfil recuperado desde el último respaldo válido; puede faltar el último cambio.";
                    return FinishLoad(profile, BackupPath);
                }
                if (File.Exists(Path) || File.Exists(BackupPath) || File.Exists(TemporaryPath))
                {
                    Notice = "No se pudo recuperar el perfil. Archivos conservados; guardado y compras bloqueados.";
                    return new PlayerProfile();
                }
                CanWrite = true;
                profile = new PlayerProfile();
                if (Directory.Exists(JournalPath) && Directory.EnumerateFiles(JournalPath).Any())
                { CanWrite = false; Notice = "Falta el perfil del diario. Archivos conservados; guardado bloqueado."; return profile; }
                if (!TrySave(profile, out string error)) { CanWrite = false; Notice = error; }
                return profile;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                CanWrite = false;
                Notice = "No se pudo leer el perfil. Archivos conservados; guardado bloqueado.";
                return new PlayerProfile();
            }
        }

        private PlayerProfile FinishLoad(PlayerProfile profile, string source)
        {
            // Older snapshots retain eligible receipts even when they predate the fast-time achievement.
            foreach (var receipt in profile.Rewards)
            {
                int boss = Array.IndexOf(CampaignRules.BossIds, receipt.BossId) + 1;
                if (!HuntMasteryRules.IsFastVictory(receipt, boss)) continue;
                string id = receipt.BossId + ":" + HuntMasteryRules.FastTimeId;
                if (!profile.Achievements.Contains(id)) profile.Achievements.Add(id);
            }
            CanWrite = true;
            if (profile.MigrationVersion == -1)
            {
                string archive = Path + ".legacy-" + Guid.NewGuid().ToString("N") + ".json";
                File.Copy(source, archive);
                if (File.Exists(BackupPath)) File.Copy(BackupPath, archive + ".bak");
                profile.MigrationVersion = PlayerProfile.CurrentVersion;
                // Seed a current backup before the migrated profile can receive a result journal.
                if (!TrySave(profile, out string error) || !TrySave(profile, out error)) { CanWrite = false; Notice = error; }
                else Notice = "Perfil migrado a v0.2. Original conservado; sin pagos retroactivos.";
            }
            return profile;
        }

        public bool TryJournal(RewardReceipt receipt, string owner, out string message)
        {
            message = "";
            if (!CanWrite || !HuntResultRules.Valid(receipt, owner)) { message = "Comprobante inválido o almacenamiento bloqueado."; return false; }
            try
            {
                Directory.CreateDirectory(JournalPath);
                string path = System.IO.Path.Combine(JournalPath, receipt.AttemptId + ".json");
                string payload = JsonUtility.ToJson(receipt);
                if (File.Exists(path))
                {
                    string existing = ReadPayload(path, out int version);
                    var previous = existing == null ? null : JsonUtility.FromJson<RewardReceipt>(existing);
                    if (version >= 4 && version <= PlayerProfile.CurrentVersion && HuntResultRules.Valid(previous, owner) && JsonUtility.ToJson(previous) == payload) return true;
                    message = "El intento ya tiene otro comprobante. Diario conservado."; return false;
                }
                WriteEnvelope(path + ".tmp", payload);
                File.Move(path + ".tmp", path);
                return true;
            }
            catch (Exception error) when (IsStorageError(error))
            { message = "Resultado confirmado; no se pudo escribir el diario. Reintenta guardar."; return false; }
        }

        public List<RewardReceipt> ReadJournal(string owner)
        {
            var receipts = new List<RewardReceipt>();
            try
            {
                if (!Directory.Exists(JournalPath)) return receipts;
                // Recover a fully flushed receipt even if interruption preceded its rename.
                foreach (string path in Directory.EnumerateFiles(JournalPath).Where(p => p.EndsWith(".json", StringComparison.Ordinal) || p.EndsWith(".json.tmp", StringComparison.Ordinal)))
                {
                    string payload = ReadPayload(path, out int version);
                    var receipt = payload == null ? null : JsonUtility.FromJson<RewardReceipt>(payload);
                    if ((version < 4 || version > PlayerProfile.CurrentVersion) || !HuntResultRules.Valid(receipt, owner))
                    { CanWrite = false; Notice = "Diario inválido. Archivos conservados; guardado bloqueado."; return receipts; }
                    var previous = receipts.FirstOrDefault(r => r.AttemptId == receipt.AttemptId);
                    if (previous != null && JsonUtility.ToJson(previous) != JsonUtility.ToJson(receipt))
                    { CanWrite = false; Notice = "Comprobantes en conflicto. Guardado bloqueado."; return receipts; }
                    if (previous == null) receipts.Add(receipt);
                }
            }
            catch (Exception error) when (IsStorageError(error))
            { CanWrite = false; Notice = "No se pudo recuperar el diario. Archivos conservados."; }
            return receipts.OrderBy(r => r.ConfirmedAt).ThenBy(r => r.AttemptId, StringComparer.Ordinal).ToList();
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
                WriteEnvelope(TemporaryPath, payload);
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
                string payload = ReadPayload(path, out int version);
                if (payload == null) return null;
                var profile = JsonUtility.FromJson<PlayerProfile>(payload);
                unsupported = version < 1 || version > PlayerProfile.CurrentVersion || profile != null && profile.Version != version;
                if (!unsupported && profile != null && version < PlayerProfile.CurrentVersion)
                { profile = PlayerProfile.Migrate(profile); if (profile != null) profile.MigrationVersion = -1; }
                return !unsupported && profile != null && profile.IsValid() ? profile : null;
            }
            catch (ArgumentException) { return null; }
        }

        private static string ReadPayload(string path, out int version)
        {
            version = 0;
            try
            {
                var envelope = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path, Encoding.UTF8));
                if (envelope == null || string.IsNullOrEmpty(envelope.Payload) || envelope.Checksum != Digest(envelope.Payload)) return null;
                version = envelope.Version;
                return envelope.Payload;
            }
            catch (ArgumentException) { return null; }
        }

        private static void WriteEnvelope(string path, string payload)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new SaveEnvelope
                { Version = PlayerProfile.CurrentVersion, Payload = payload, Checksum = Digest(payload) }));
            using (var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
        }

        private static string Digest(string value)
        {
            using (var hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        private static bool IsStorageError(Exception error) => error is IOException || error is UnauthorizedAccessException ||
            error is System.Security.SecurityException || error is NotSupportedException || error is ArgumentException;
    }
}
