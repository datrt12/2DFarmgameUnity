// ============================================================================
// [CHỨC NĂNG]: Quản lý Lưu/Tải Game 3 Slot
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Quản lý danh sách 3 ô lưu độc lập, nhập save cũ không phá hủy và đồng bộ thời gian chơi/vị trí.
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FarmDungeon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.MenuSystem
{
    [Serializable]
    public sealed class SaveSlotMetadata
    {
        public int saveVersion = 1;
        public string slotId;
        public string playerName = "Nông Dân";
        public string farmName = "Nông Trại Xanh";
        public string favoriteThing = "";
        public CharacterAppearanceData appearance = new();
        public int day = 1;
        public int month = 3;
        public int season = (int)SeasonType.Spring;
        public int year = 2026;
        public int money = 500;
        public double totalPlayTimeSeconds = 0;
        public long createdUtcTicks = 0;
        public long lastSavedUtcTicks = 0;
        public string currentScenePath = "Assets/Vung1.unity";
        public int dungeonDeepest = 0;
        public bool isLegacyImported = false;
    }

    public sealed class SaveSlotSummary
    {
        public string SlotId;
        public string SaveFilePath;
        public string MetadataFilePath;
        public SaveSlotMetadata Metadata;
        public bool IsCorrupt;
        public bool HasBackup;
        public string ErrorMessage;
    }

    /// <summary>
    /// Multi-slot Save/Load manager extending the existing atomic SHA-256 DungeonSaveStore.
    /// Stores each slot independently in Application.persistentDataPath/Saves/slot_<id>/
    /// and discovers legacy farm-dungeon-v1.json non-destructively without modifying/deleting it.
    /// </summary>
    [DefaultExecutionOrder(-1200)]
    public sealed class SaveGameManager : MonoBehaviour
    {
        public static SaveGameManager Instance { get; private set; }

        public const string LegacySlotId = "legacy_default";

        public string ActiveSlotId { get; private set; }
        public SaveSlotMetadata ActiveMetadata { get; private set; }
        public bool HasUnsavedChanges { get; private set; }
        public double ActiveSessionPlaySeconds { get; private set; }

        // Pending handoff when launching a New Game or loading a specific Save Slot
        public static CharacterAppearanceData PendingNewGameAppearance { get; private set; }
        public static bool PendingNewGameReset { get; private set; }
        public static string PendingTargetScenePath { get; private set; }
        public static bool PendingRestoreTransform { get; private set; }
        public static Vector3 PendingRestorePosition { get; private set; }
        public static Vector2 PendingRestoreFacing { get; private set; }

        public static event Action<bool, string> OnSaveFeedback;

        public static string SavesRootDirectory => Path.Combine(Application.persistentDataPath, "Saves");
        public static string LegacySavePath => Path.Combine(Application.persistentDataPath, "farm-dungeon-v1.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            PendingNewGameAppearance = null;
            PendingNewGameReset = false;
            PendingTargetScenePath = null;
            PendingRestoreTransform = false;
            OnSaveFeedback = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        public static SaveGameManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("SaveGameManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SaveGameManager>();
            return Instance;
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (!UIStateManager.IsMainMenuScene && !UIStateManager.IsGameplayPaused && !UIStateManager.IsLoadingScene && DungeonPlayer.Instance != null && DungeonPlayer.Instance.Ready)
            {
                ActiveSessionPlaySeconds += Time.deltaTime;
                if (ActiveMetadata != null)
                {
                    ActiveMetadata.totalPlayTimeSeconds = ActiveSessionPlaySeconds;
                }
            }
        }

        public void MarkGameplayDirty()
        {
            HasUnsavedChanges = true;
        }

        public static string GetSlotDirectory(string slotId) => Path.Combine(SavesRootDirectory, "slot_" + SanitizeId(slotId));
        public static string GetSlotSaveFile(string slotId) => Path.Combine(GetSlotDirectory(slotId), "save.json");
        public static string GetSlotMetadataFile(string slotId) => Path.Combine(GetSlotDirectory(slotId), "metadata.json");

        private static string SanitizeId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return "default";
            var sb = new StringBuilder(id.Length);
            foreach (char c in id)
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
            }
            return sb.Length > 0 ? sb.ToString() : "default";
        }

        /// <summary>
        /// If the user's pre-existing farm-dungeon-v1.json exists and has not been mirrored yet,
        /// creates a non-destructive read-only copy into Saves/slot_legacy_default/ so it appears
        /// in the Load Game menu without ever altering or deleting farm-dungeon-v1.json.
        /// </summary>
        public void EnsureLegacyImportedNonDestructive()
        {
            try
            {
                if (!File.Exists(LegacySavePath)) return;
                string legacyDir = GetSlotDirectory(LegacySlotId);
                string targetSave = GetSlotSaveFile(LegacySlotId);
                string targetMeta = GetSlotMetadataFile(LegacySlotId);
                if (File.Exists(targetSave) && File.Exists(targetMeta)) return;

                // Validate legacy file read-only before copying
                string prevOverride = DungeonSaveStore.PathOverride;
                DungeonSaveData legacyData;
                try
                {
                    DungeonSaveStore.PathOverride = LegacySavePath;
                    legacyData = DungeonSaveStore.Read(out _);
                }
                finally
                {
                    DungeonSaveStore.PathOverride = prevOverride;
                }

                if (legacyData == null) return;

                Directory.CreateDirectory(legacyDir);
                if (!File.Exists(targetSave))
                    File.Copy(LegacySavePath, targetSave, overwrite: false);
                if (File.Exists(LegacySavePath + ".bak") && !File.Exists(targetSave + ".bak"))
                    File.Copy(LegacySavePath + ".bak", targetSave + ".bak", overwrite: false);

                var fi = new FileInfo(LegacySavePath);
                var meta = BuildMetadataFromSave(LegacySlotId, legacyData, fi.CreationTimeUtc.Ticks, fi.LastWriteTimeUtc.Ticks);
                meta.isLegacyImported = true;
                if (string.IsNullOrWhiteSpace(meta.playerName)) meta.playerName = LocalizationManager.Get("load.legacy_player");
                if (string.IsNullOrWhiteSpace(meta.farmName)) meta.farmName = LocalizationManager.Get("load.legacy_farm");
                WriteMetadataAtomic(targetMeta, meta);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveGameManager] Non-destructive legacy import skipped: {e.Message}");
            }
        }

        public List<SaveSlotSummary> ListAllSlots()
        {
            EnsureLegacyImportedNonDestructive();
            var list = new List<SaveSlotSummary>();
            if (!Directory.Exists(SavesRootDirectory)) return list;

            foreach (string dir in Directory.GetDirectories(SavesRootDirectory, "slot_*"))
            {
                string folderName = Path.GetFileName(dir);
                string slotId = folderName.StartsWith("slot_", StringComparison.Ordinal) ? folderName.Substring(5) : folderName;
                string saveFile = Path.Combine(dir, "save.json");
                string metaFile = Path.Combine(dir, "metadata.json");
                if (!File.Exists(saveFile) && !File.Exists(saveFile + ".bak")) continue;

                var summary = new SaveSlotSummary
                {
                    SlotId = slotId,
                    SaveFilePath = saveFile,
                    MetadataFilePath = metaFile,
                    HasBackup = File.Exists(saveFile + ".bak")
                };

                SaveSlotMetadata meta = ReadMetadata(metaFile);
                if (meta == null)
                {
                    // Try reconstructing metadata from save.json
                    string prev = DungeonSaveStore.PathOverride;
                    try
                    {
                        DungeonSaveStore.PathOverride = saveFile;
                        var data = DungeonSaveStore.Read(out string err);
                        if (data != null)
                        {
                            var fi = new FileInfo(File.Exists(saveFile) ? saveFile : saveFile + ".bak");
                            meta = BuildMetadataFromSave(slotId, data, fi.CreationTimeUtc.Ticks, fi.LastWriteTimeUtc.Ticks);
                            WriteMetadataAtomic(metaFile, meta);
                        }
                        else
                        {
                            summary.IsCorrupt = true;
                            summary.ErrorMessage = err ?? "Unreadable save file";
                            meta = new SaveSlotMetadata
                            {
                                slotId = slotId,
                                playerName = slotId,
                                farmName = "???",
                                lastSavedUtcTicks = File.Exists(saveFile) ? File.GetLastWriteTimeUtc(saveFile).Ticks : 0
                            };
                        }
                    }
                    finally
                    {
                        DungeonSaveStore.PathOverride = prev;
                    }
                }

                summary.Metadata = meta;
                list.Add(summary);
            }

            // Sort most recently saved first
            list.Sort((a, b) => (b.Metadata?.lastSavedUtcTicks ?? 0).CompareTo(a.Metadata?.lastSavedUtcTicks ?? 0));
            return list;
        }

        public bool HasAnyValidSaves()
        {
            return ListAllSlots().Any(s => !s.IsCorrupt);
        }

        public bool CreateNewGameAndLaunch(CharacterAppearanceData appearance, out string error)
        {
            error = null;
            if (appearance == null)
            {
                error = LocalizationManager.Get("cc.err_create_failed");
                return false;
            }

            appearance.Sanitize();
            if (string.IsNullOrWhiteSpace(appearance.playerName))
            {
                error = LocalizationManager.Get("cc.err_empty_player");
                return false;
            }
            if (string.IsNullOrWhiteSpace(appearance.farmName))
            {
                error = LocalizationManager.Get("cc.err_empty_farm");
                return false;
            }

            string slotId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
            string slotDir = GetSlotDirectory(slotId);
            string saveFile = GetSlotSaveFile(slotId);
            string metaFile = GetSlotMetadataFile(slotId);

            long nowTicks = DateTime.UtcNow.Ticks;
            var newData = new DungeonSaveData
            {
                version = 1,
                seed = UnityEngine.Random.Range(1, int.MaxValue),
                deepest = 0,
                currentFloor = 1,
                selectedSlot = 0,
                money = 500,
                health = 100,
                energy = 270,
                maxHealth = 100,
                maxEnergy = 270,
                slotId = slotId,
                playerName = appearance.playerName,
                farmName = appearance.farmName,
                favoriteThing = appearance.favoriteThing,
                hasAppearance = true,
                appearance = appearance.Clone(),
                hasPlayerTransform = false,
                playerScenePath = "Assets/Vung1.unity",
                tutorialCompleted = false,
                totalPlayTimeSeconds = 0,
                createdUtcTicks = nowTicks,
                lastSavedUtcTicks = nowTicks,
                hasGameTime = true,
                gameTime = new GameTimeState
                {
                    date = new GameDate(2026, 3, 1),
                    hour = 6,
                    minute = 0,
                    minuteFraction = 0,
                    totalGrowthSeconds = 0,
                    realSecondsPerGameMinute = 1f,
                    paused = false
                }
            };

            try
            {
                var config = GameFlowConfig.Load();
                string firstFarmScene = config != null && !string.IsNullOrEmpty(config.firstGameplayScenePath)
                    ? config.firstGameplayScenePath
                    : "Assets/Vung1.unity";
                string tutorialScene = config != null && !string.IsNullOrEmpty(config.tutorialScenePath)
                    ? config.tutorialScenePath
                    : "Assets/Scenes/TutorialIntro.unity";
                bool hasTutorial = Application.CanStreamedLevelBeLoaded(tutorialScene);
                newData.playerScenePath = hasTutorial ? tutorialScene : firstFarmScene;
                newData.tutorialCompleted = !hasTutorial;

                Directory.CreateDirectory(slotDir);
                string prev = DungeonSaveStore.PathOverride;
                bool ok;
                try
                {
                    DungeonSaveStore.PathOverride = saveFile;
                    ok = DungeonSaveStore.Write(newData, out error);
                }
                finally
                {
                    DungeonSaveStore.PathOverride = prev;
                }

                if (!ok) return false;

                var meta = BuildMetadataFromSave(slotId, newData, nowTicks, nowTicks);
                WriteMetadataAtomic(metaFile, meta);

                ActivateSlot(slotId, meta);
                PendingNewGameAppearance = appearance.Clone();
                PendingNewGameReset = true;
                PendingTargetScenePath = hasTutorial ? tutorialScene : firstFarmScene;
                PendingRestoreTransform = false;

                // Always boot through Vung1.unity so persistent Player & Canvases instantiate cleanly
                // behind the loading screen before DungeonPlayer automatically warps to TutorialIntro.
                UIStateManager.EnsureInstance().LoadSceneWithFade(
                    firstFarmScene,
                    hasTutorial ? "common.loading_tutorial" : "common.loading_farm",
                    cleanupGameplayBeforeLoad: !UIStateManager.IsMainMenuScene);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        public bool LoadSlotAndLaunch(string slotId, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(slotId))
            {
                error = "Invalid slot ID";
                return false;
            }

            string saveFile = GetSlotSaveFile(slotId);
            string metaFile = GetSlotMetadataFile(slotId);

            string prev = DungeonSaveStore.PathOverride;
            DungeonSaveData data;
            try
            {
                DungeonSaveStore.PathOverride = saveFile;
                data = DungeonSaveStore.Read(out error);
            }
            finally
            {
                DungeonSaveStore.PathOverride = prev;
            }

            if (data == null)
            {
                error = string.IsNullOrEmpty(error) ? "Unable to load save file" : error;
                return false;
            }

            var meta = ReadMetadata(metaFile) ?? BuildMetadataFromSave(slotId, data, data.createdUtcTicks, data.lastSavedUtcTicks);
            ActivateSlot(slotId, meta);

            PendingNewGameAppearance = data.hasAppearance && data.appearance != null ? data.appearance.Clone() : null;
            PendingNewGameReset = false;
            bool completedStuckInTutorial = data.tutorialCompleted && !string.IsNullOrEmpty(data.playerScenePath) &&
                data.playerScenePath.IndexOf("TutorialIntro", StringComparison.OrdinalIgnoreCase) >= 0;
            PendingTargetScenePath = completedStuckInTutorial
                ? "Assets/Vung1.unity"
                : (!string.IsNullOrEmpty(data.playerScenePath) ? data.playerScenePath : "Assets/Vung1.unity");  // Ghi nhớ Scene cần tải lại cho nhân vật
            PendingRestoreTransform = !completedStuckInTutorial && data.hasPlayerTransform;
            PendingRestorePosition = data.playerPosition;
            PendingRestoreFacing = data.playerFacing;

            // Always boot through Vung1.unity so persistent Player & Canvases instantiate cleanly,
            // then DungeonPlayer automatically warps to PendingTargetScenePath if it is Vung2 or Dungeon.
            UIStateManager.EnsureInstance().LoadSceneWithFade(
                "Assets/Vung1.unity",
                "common.loading_farm",
                cleanupGameplayBeforeLoad: true);
            return true;
        }

        public bool DeleteSlot(string slotId, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(slotId))
            {
                error = "Empty slot ID";
                return false;
            }

            string slotDir = GetSlotDirectory(slotId);
            // Safety guard: strictly restrict deletion to a single slot_* subfolder inside SavesRootDirectory
            string fullRoot = Path.GetFullPath(SavesRootDirectory);
            string fullTarget = Path.GetFullPath(slotDir);
            if (!fullTarget.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) || fullTarget.Equals(fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                error = "Unsafe delete path rejected";
                return false;
            }

            try
            {
                if (Directory.Exists(fullTarget))
                {
                    Directory.Delete(fullTarget, recursive: true);
                }
                if (string.Equals(ActiveSlotId, slotId, StringComparison.Ordinal))
                {
                    ActiveSlotId = null;
                    ActiveMetadata = null;
                }
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        public void ActivateSlot(string slotId, SaveSlotMetadata meta)
        {
            ActiveSlotId = slotId;  // Ghi nhận Slot hiện đang kích hoạt
            ActiveMetadata = meta;
            ActiveSessionPlaySeconds = meta != null ? meta.totalPlayTimeSeconds : 0;
            DungeonSaveStore.PathOverride = GetSlotSaveFile(slotId);
            HasUnsavedChanges = false;
        }

        public static void ClearPendingLaunchState()
        {
            PendingNewGameReset = false;
            PendingTargetScenePath = null;
            PendingRestoreTransform = false;
        }

        /// <summary>
        /// Enriches DungeonSaveData with active slot metadata, player position/scene/facing,
        /// appearance, and play time right before DungeonSaveStore.Write().
        /// </summary>
        public void EnrichSaveDataBeforeWrite(DungeonSaveData data, Transform playerTransform, PlayerMovement movement)
        {
            if (data == null) return;
            EnsureActiveSlotForDirectPlay(data);

            long nowTicks = DateTime.UtcNow.Ticks;
            if (data.createdUtcTicks <= 0) data.createdUtcTicks = nowTicks;
            data.lastSavedUtcTicks = nowTicks;
            data.slotId = ActiveSlotId;
            data.totalPlayTimeSeconds = ActiveSessionPlaySeconds;

            if (ActiveMetadata != null)
            {
                if (!string.IsNullOrWhiteSpace(ActiveMetadata.playerName)) data.playerName = ActiveMetadata.playerName;
                if (!string.IsNullOrWhiteSpace(ActiveMetadata.farmName)) data.farmName = ActiveMetadata.farmName;
                data.favoriteThing = ActiveMetadata.favoriteThing ?? "";
                if (ActiveMetadata.appearance != null && ActiveMetadata.appearance.useCustomAppearance)
                {
                    data.hasAppearance = true;
                    data.appearance = ActiveMetadata.appearance.Clone();
                }
            }

            if (playerTransform != null)
            {
                var scene = SceneManager.GetActiveScene();
                if (scene.IsValid() && !string.Equals(scene.name, "MainMenu", StringComparison.OrdinalIgnoreCase))
                {
                    bool completedInTutorial = data.tutorialCompleted &&
                        string.Equals(scene.name, "TutorialIntro", StringComparison.OrdinalIgnoreCase);
                    if (completedInTutorial)
                    {
                        data.hasPlayerTransform = false;
                        data.playerScenePath = "Assets/Vung1.unity";
                    }
                    else
                    {
                        data.hasPlayerTransform = true;
                        data.playerScenePath = scene.path;
                        data.playerPosition = playerTransform.position;
                        data.playerFacing = movement != null ? movement.Facing : Vector2.down;
                    }
                }
            }
        }

        public void OnSaveWriteCompleted(DungeonSaveData data, bool success, bool showToast = false)
        {
            if (success && data != null && !string.IsNullOrEmpty(ActiveSlotId))
            {
                HasUnsavedChanges = false;
                var meta = BuildMetadataFromSave(ActiveSlotId, data, data.createdUtcTicks, data.lastSavedUtcTicks);
                if (ActiveMetadata != null)
                {
                    if (string.IsNullOrWhiteSpace(meta.playerName)) meta.playerName = ActiveMetadata.playerName;
                    if (string.IsNullOrWhiteSpace(meta.farmName)) meta.farmName = ActiveMetadata.farmName;
                    meta.isLegacyImported = ActiveMetadata.isLegacyImported;
                }
                ActiveMetadata = meta;
                WriteMetadataAtomic(GetSlotMetadataFile(ActiveSlotId), meta);
            }

            if (showToast)
            {
                if (success) UIAudioController.PlaySave();
                else UIAudioController.PlayError();
                OnSaveFeedback?.Invoke(success, LocalizationManager.Get(success ? "common.saved_toast" : "common.save_failed"));
            }
        }

        public bool SaveActiveGameManual()
        {
            if (DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready)
            {
                OnSaveFeedback?.Invoke(false, LocalizationManager.Get("common.save_failed"));
                return false;
            }
            bool ok = DungeonPlayer.Instance.SaveNow(showToast: true);
            return ok;
        }

        public void ReturnToMainMenu(bool saveFirst)
        {
            if (saveFirst && DungeonPlayer.Instance != null && DungeonPlayer.Instance.Ready)
            {
                if (!DungeonPlayer.Instance.SaveNow(showToast: true))
                {
                    // Do not silently exit if manual Save & Exit failed!
                    return;
                }
            }

            var config = GameFlowConfig.Load();
            string menuPath = config != null && !string.IsNullOrEmpty(config.mainMenuScenePath)
                ? config.mainMenuScenePath
                : "Assets/Scenes/MainMenu.unity";

            UIStateManager.EnsureInstance().LoadSceneWithFade(
                menuPath,
                "common.loading_menu",
                cleanupGameplayBeforeLoad: true);
        }

        private void EnsureActiveSlotForDirectPlay(DungeonSaveData data)
        {
            // When testing Vung1 directly in Unity Editor without going through MainMenu,
            // route to the mirrored legacy slot rather than touching the raw root legacy file.
            if (!string.IsNullOrEmpty(ActiveSlotId) && !string.IsNullOrEmpty(DungeonSaveStore.PathOverride)) return;

            EnsureLegacyImportedNonDestructive();
            string slotId = LegacySlotId;
            string metaFile = GetSlotMetadataFile(slotId);
            var meta = ReadMetadata(metaFile) ?? BuildMetadataFromSave(slotId, data, DateTime.UtcNow.Ticks, DateTime.UtcNow.Ticks);
            if (string.IsNullOrWhiteSpace(meta.playerName)) meta.playerName = LocalizationManager.Get("load.legacy_player");
            if (string.IsNullOrWhiteSpace(meta.farmName)) meta.farmName = LocalizationManager.Get("load.legacy_farm");
            ActivateSlot(slotId, meta);
        }

        private static SaveSlotMetadata BuildMetadataFromSave(string slotId, DungeonSaveData data, long createdTicks, long savedTicks)
        {
            var meta = new SaveSlotMetadata
            {
                saveVersion = data != null ? data.version : 1,
                slotId = slotId,
                playerName = data != null && !string.IsNullOrWhiteSpace(data.playerName) ? data.playerName : LocalizationManager.Get("load.legacy_player"),
                farmName = data != null && !string.IsNullOrWhiteSpace(data.farmName) ? data.farmName : LocalizationManager.Get("load.legacy_farm"),
                favoriteThing = data?.favoriteThing ?? "",
                appearance = data != null && data.hasAppearance && data.appearance != null ? data.appearance.Clone() : CharacterAppearanceData.CreateDefault(),
                money = data != null ? data.money : 500,
                totalPlayTimeSeconds = data != null ? data.totalPlayTimeSeconds : 0,
                createdUtcTicks = createdTicks > 0 ? createdTicks : DateTime.UtcNow.Ticks,
                lastSavedUtcTicks = savedTicks > 0 ? savedTicks : DateTime.UtcNow.Ticks,
                currentScenePath = data != null && !string.IsNullOrEmpty(data.playerScenePath) ? data.playerScenePath : "Assets/Vung1.unity",
                dungeonDeepest = data != null ? data.deepest : 0
            };

            if (data != null && data.hasGameTime && data.gameTime != null && data.gameTime.date.IsValid)
            {
                meta.day = data.gameTime.date.day;
                meta.month = data.gameTime.date.month;
                meta.season = (int)data.gameTime.date.Season;
                meta.year = data.gameTime.date.year;
            }
            return meta;
        }

        private static SaveSlotMetadata ReadMetadata(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                return JsonUtility.FromJson<SaveSlotMetadata>(json);
            }
            catch
            {
                return null;
            }
        }

        private static void WriteMetadataAtomic(string path, SaveSlotMetadata meta)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(meta, true), Encoding.UTF8);
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
                else File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveGameManager] Metadata write warning: {e.Message}");
            }
        }
    }
}
