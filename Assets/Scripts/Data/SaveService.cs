using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// JSON save IO with atomic replace, .bak backup, v1-&gt;v2 migration and
    /// backup recovery. Default path: Application.persistentDataPath/save.json.
    /// Tests may set <see cref="savePathOverride"/> to a temp file.
    /// </summary>
    public class SaveService : MonoBehaviour
    {
        public static SaveService Instance { get; private set; }

        /// <summary>Full file path override for QA harness / tests. Empty = default.</summary>
        public string savePathOverride;

        /// <summary>True when the last Load() had to fall back to save.json.bak.</summary>
        public bool RecoveredFromBackup { get; private set; }

        private SaveData data;

#if UNITY_WEBGL && !UNITY_EDITOR
        // Assets/Plugins/WebGL/SaveSync.jslib: FS.syncfs(false, cb)
        // flushes the in-memory IDBFS mount to IndexedDB so the save
        // survives a browser reload/close. Unity syncs on quit only
        // when the page unloads cleanly, which mobile browsers often
        // skip — explicit flush after every Save is the safe path.
        [DllImport("__Internal")]
        private static extern void DeliveryLifeSyncSave();
#endif

        /// <summary>Flush persistentDataPath to durable storage (WebGL).</summary>
        public static void FlushToDisk()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { DeliveryLifeSyncSave(); }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] IndexedDB sync failed: " + e.Message);
            }
#endif
        }

        /// <summary>
        /// Current save data. Lazily created so pure-logic callers can use the
        /// service before Load() (or without a scene) without null guards.
        /// The setter exists for test injection.
        /// </summary>
        public SaveData Data
        {
            get
            {
                if (data == null)
                {
                    data = new SaveData();
                    data.Sanitize();
                }
                return data;
            }
            set
            {
                data = value ?? new SaveData();
                data.Sanitize();
            }
        }

        public string SavePath
        {
            get
            {
                if (!string.IsNullOrEmpty(savePathOverride)) return savePathOverride;
                return Path.Combine(Application.persistentDataPath, "save.json");
            }
        }

        private string BackupPath { get { return SavePath + ".bak"; } }
        private string TempPath { get { return SavePath + ".tmp"; } }

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Loads save.json; on missing/corrupt main file falls back to the
        /// .bak copy and sets RecoveredFromBackup. With no readable file at
        /// all, starts from a fresh SaveData. Never throws.
        /// </summary>
        public void Load()
        {
            RecoveredFromBackup = false;

            SaveData loaded;
            if (TryReadSave(SavePath, out loaded))
            {
                data = loaded;
                return;
            }

            if (TryReadSave(BackupPath, out loaded))
            {
                data = loaded;
                RecoveredFromBackup = true;
                Debug.LogWarning("[SaveService] Main save unreadable; recovered from backup.");
                return;
            }

            data = new SaveData();
            data.Sanitize();
        }

        /// <summary>
        /// Atomically writes the save: serialize to save.json.tmp, keep the
        /// previous valid main file as save.json.bak, then replace the main
        /// file. Updates lastSavedUnix (passive-income anchor). Never throws.
        /// </summary>
        public void Save()
        {
            try
            {
                SaveData current = Data;
                current.version = SaveData.CurrentVersion;
                current.lastSavedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                current.Sanitize();

                string path = SavePath;
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                string json = JsonUtility.ToJson(current, true);
                File.WriteAllText(TempPath, json);

                // Only back up a main file that still parses, so a corrupt
                // main can never overwrite a good backup during recovery.
                SaveData ignored;
                if (File.Exists(path) && TryReadSave(path, out ignored))
                    File.Copy(path, BackupPath, true);

                ReplaceFile(TempPath, path);
                FlushToDisk();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] Save failed: " + e.Message);
                TryDelete(TempPath);
            }
        }

        /// <summary>Wipes progress back to a fresh courier and persists it.</summary>
        public void ResetAll()
        {
            data = new SaveData();
            data.Sanitize();
            RecoveredFromBackup = false;
            TryDelete(BackupPath);
            Save();
            GameEvents.RaiseCashChanged(data.cash);
            GameEvents.RaiseXpChanged(data.xp, data.level);
        }

        private static void ReplaceFile(string tempPath, string destinationPath)
        {
            if (File.Exists(destinationPath))
            {
                try
                {
                    File.Replace(tempPath, destinationPath, null);
                    return;
                }
                catch (Exception)
                {
                    // Some filesystems/runtimes reject File.Replace; fall through.
                }
                File.Delete(destinationPath);
            }
            File.Move(tempPath, destinationPath);
        }

        private bool TryReadSave(string path, out SaveData result)
        {
            result = null;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
                string json = File.ReadAllText(path);
                if (string.IsNullOrEmpty(json)) return false;
                SaveData parsed = JsonUtility.FromJson<SaveData>(json);
                if (parsed == null) return false;
                Migrate(parsed);
                parsed.Sanitize();
                result = parsed;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] Could not read " + path + ": " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// v1 saves predate business/customization/volume fields; JsonUtility
        /// leaves absent fields at their initializers (or zero), so fill any
        /// gaps with v2 defaults and stamp the new version.
        /// </summary>
        private static void Migrate(SaveData save)
        {
            if (save.version >= SaveData.CurrentVersion) return;

            if (save.ownedVehicles == null || save.ownedVehicles.Count == 0)
                save.ownedVehicles = new System.Collections.Generic.List<string> { "Bicycle" };
            if (string.IsNullOrEmpty(save.selectedVehicle))
                save.selectedVehicle = save.ownedVehicles[0];
            if (save.unlockedDistricts == null || save.unlockedDistricts.Count == 0)
                save.unlockedDistricts = new System.Collections.Generic.List<string> { "neighborhood" };
            if (save.upgrades == null)
                save.upgrades = new System.Collections.Generic.List<UpgradeEntry>();
            if (save.settledMissionIds == null)
                save.settledMissionIds = new System.Collections.Generic.List<string>();
            if (save.completedMissions == null)
                save.completedMissions = new System.Collections.Generic.List<string>();
            if (save.achievements == null)
                save.achievements = new System.Collections.Generic.List<string>();

            if (string.IsNullOrEmpty(save.outfit)) save.outfit = "Default";
            if (string.IsNullOrEmpty(save.helmet)) save.helmet = "None";
            if (string.IsNullOrEmpty(save.bag)) save.bag = "Red";
            if (string.IsNullOrEmpty(save.paint)) save.paint = "Blue";

            // A v1 file has no volume fields; zeros here mean "absent".
            if (save.musicVolume <= 0f) save.musicVolume = 0.8f;
            if (save.sfxVolume <= 0f) save.sfxVolume = 0.8f;
            if (save.vehicleVolume <= 0f) save.vehicleVolume = 0.8f;
            if (save.environmentVolume <= 0f) save.environmentVolume = 0.8f;
            if (save.voiceVolume <= 0f) save.voiceVolume = 0.8f;
            if (save.graphicsQuality < 0 || save.graphicsQuality > 2) save.graphicsQuality = 1;
            if (save.steeringSensitivity <= 0f) save.steeringSensitivity = 1f;
            if (save.level < 1) save.level = 1;

            save.version = SaveData.CurrentVersion;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
                // Best effort only; a leftover tmp/bak is harmless.
            }
        }
    }
}
