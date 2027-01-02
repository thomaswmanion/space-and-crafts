using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpaceAndCrafts.Core
{
    /// <summary>
    /// Persistent Odyssey-style progress: worlds, inventions, components, wonders, sparks.
    /// JSON under Application.persistentDataPath.
    /// </summary>
    [Serializable]
    public sealed class PlayerProgressData
    {
        public int version = 10;
        public List<WorldPlaytimeRecord> playtime = new();
        public List<string> completedWorldIds = new();
        public List<string> unlockedInventionIds = new();
        // Absent in older saves, whose inventions retain their bench demonstrations.
        public List<string> fieldAssembledInventionIds = new();
        public List<string> unlockedSpaceshipIds = new();
        public List<string> claimedWonderIds = new();
        public List<string> discoveryBadgeIds = new();
        public List<string> acquiredComponentIds = new();
        public List<string> acquiredMaterialIds = new();
        public List<FieldQuestProgress> fieldQuestProgress = new();
        public List<PortableCraftRecord> portableCrafts = new();
        public List<string> rainbowWaystoneIds = new();
        public List<int> rainbowSurveyCells = new();
        // Quest events are namespaced with the active scene so Continue can
        // restore a world's use/checkpoint steps without bleeding across worlds.
        public List<string> inventionUseProgressKeys = new();
        public List<string> reachedCheckpointProgressKeys = new();
        public List<string> activeCheckpointKeys = new();
        public int sparkCount;
        public int workshopTier;
        public string lastPlayedWorldId = "RainbowWorld_Arrival";
        public string continueSceneId = string.Empty;
    }

    [Serializable]
    public sealed class PortableCraftRecord
    {
        public string id;
        // Legacy placements belong to the Rainbow hub.
        public string sceneId;
        public Vector3 position;
        public float yaw;
        public bool prismLit;
        public bool hasSpanEnds;
        public Vector3 spanStart;
        public Vector3 spanEnd;
    }

    [Serializable]
    public sealed class FieldQuestProgress
    {
        public string id;
        public int stage;
        public int dialAngle;
        public bool hasCheckpoint;
        public Vector3 checkpoint;
    }

    [Serializable]
    public sealed class WorldPlaytimeRecord
    {
        public string sceneId;
        public float firstClearSeconds;
        public float revisitSeconds;
        public bool firstClearComplete;
        public bool firstClearRecorded;
        // Version 0 means earlier active time was never classified.
        public int optionalTimingVersion;
        public float firstClearOptionalSeconds;
        public List<OptionalActivityPlaytime> optionalActivities = new();
        // First-clear splits are absent for older saves and are never inferred.
        public List<RoutePlaytimeSplit> routeSplits = new();
    }

    [Serializable]
    public sealed class OptionalActivityPlaytime
    {
        public string activityId;
        public float seconds;
        public bool completed;
    }

    [Serializable]
    public sealed class RoutePlaytimeSplit
    {
        public string milestoneId;
        public float seconds;
    }

    public static class PlayerProgressSave
    {
        private const string LegacyFileName = "space_and_crafts_progress.json";
        private static int _boundSlot = -1;
        private static PlayerProgressData _cache;
        private static bool _restoreSessionProgress;

        public static bool ShouldRestoreSessionProgress => _restoreSessionProgress;

#if UNITY_EDITOR
        public static int BoundSlotForEditorTesting => _boundSlot;

        public static string CaptureEditorCacheJsonForTesting()
            => _cache == null ? string.Empty : JsonUtility.ToJson(_cache);

        public static void RestoreEditorSessionStateForTesting(int boundSlot, bool restoreSessionProgress,
            string cacheJson)
        {
            _boundSlot = boundSlot;
            _restoreSessionProgress = restoreSessionProgress;
            _cache = string.IsNullOrWhiteSpace(cacheJson)
                ? null
                : JsonUtility.FromJson<PlayerProgressData>(cacheJson);
        }
#endif

        public static void BeginFreshSession() => _restoreSessionProgress = false;

        public static void BeginContinueSession() => _restoreSessionProgress = true;

        /// <summary>Active slot file, or legacy single-save path when no slot bound.</summary>
        public static string SavePath =>
            _boundSlot >= 0
                ? GameSlotStore.SlotProgressPath(_boundSlot)
                : Path.Combine(PersistentStoragePaths.RootPath, LegacyFileName);

        public static void BindSlot(int slot)
        {
            _boundSlot = slot;
            _cache = null;
        }

        internal static void SetLoadedDataForBoundSlot(int slot, PlayerProgressData data)
        {
            if (slot < 0 || slot >= GameSlotStore.SlotCount || _boundSlot != slot || data == null)
            {
                throw new ArgumentException("Loaded save data must match the currently bound slot.", nameof(data));
            }

            _cache = data;
        }

        public static PlayerProgressData Current
        {
            get
            {
                if (_cache == null)
                {
                    _cache = Load();
                }

                return _cache;
            }
        }

        public static PlayerProgressData Load()
        {
            var primaryPath = SavePath;
            if (TryLoadProgress(primaryPath, out var loaded))
            {
                _cache = loaded;
                return _cache;
            }

            // Preserve the legacy behavior for callers that intentionally start
            // fresh when no save can be read. Continue uses TryLoadSlot so an
            // occupied but corrupt save cannot enter this fallback path.
            _cache = new PlayerProgressData();
            return _cache;
        }

        public static bool TryLoadSlot(int slot, out PlayerProgressData data)
        {
            if (slot < 0 || slot >= GameSlotStore.SlotCount)
            {
                data = null;
                return false;
            }

            return TryLoadProgress(GameSlotStore.SlotProgressPath(slot), out data);
        }

        private static bool TryLoadProgress(string primaryPath, out PlayerProgressData loaded)
        {
            loaded = null;
            var candidates = new[]
            {
                primaryPath,
                primaryPath + ".tmp",
                primaryPath + ".bak"
            };

            for (var i = 0; i < candidates.Length; i++)
            {
                if (!TryReadProgress(candidates[i], out var data))
                {
                    continue;
                }

                loaded = data;
                if (!string.Equals(candidates[i], primaryPath, StringComparison.Ordinal))
                {
                    try
                    {
                        // Repair a missing/corrupt primary after recovering a valid
                        // previous save or a fully-written staged save.
                        File.Copy(candidates[i], primaryPath, true);
                        PersistentStorageSync.RequestSync();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[Space & Crafts] Recovered progress in memory, but could not repair the primary save ({ex.GetType().Name}, 0x{ex.HResult:X8}).");
                    }
                }

                return true;
            }

            return false;
        }

        private static bool TryReadProgress(string path, out PlayerProgressData data)
        {
            data = null;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                data = JsonUtility.FromJson<PlayerProgressData>(File.ReadAllText(path));
                if (data == null)
                {
                    throw new InvalidDataException("Save JSON did not contain a progress object.");
                }

                Normalize(data);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Space & Crafts] Save candidate '{Path.GetFileName(path)}' could not be loaded ({ex.GetType().Name}, 0x{ex.HResult:X8}).");
                data = null;
                return false;
            }
        }

        private static void Normalize(PlayerProgressData data)
        {
            // Older slot files predate component persistence and may deserialize
            // missing lists as null. Keep them safe to read and write.
            data.completedWorldIds ??= new List<string>();
            data.unlockedInventionIds ??= new List<string>();
            data.fieldAssembledInventionIds ??= new List<string>();
            data.unlockedSpaceshipIds ??= new List<string>();
            data.claimedWonderIds ??= new List<string>();
            data.discoveryBadgeIds ??= new List<string>();
            data.acquiredComponentIds ??= new List<string>();
            data.acquiredMaterialIds ??= new List<string>();
            data.portableCrafts ??= new List<PortableCraftRecord>();
            data.fieldQuestProgress ??= new List<FieldQuestProgress>();
            data.rainbowWaystoneIds ??= new List<string>();
            data.rainbowSurveyCells ??= new List<int>();
            data.inventionUseProgressKeys ??= new List<string>();
            data.reachedCheckpointProgressKeys ??= new List<string>();
            data.activeCheckpointKeys ??= new List<string>();
            data.playtime ??= new List<WorldPlaytimeRecord>();
            // Version 9 surveyed the outer lands in 44 columns. Version 10
            // adds six hub columns while retaining the same 25 m cell size.
            if (data.version == 9)
                MigrateRainbowSurveyV9(data.rainbowSurveyCells);
            data.version = Math.Max(data.version, 10);
            if (string.IsNullOrWhiteSpace(data.continueSceneId))
            {
                var lastWorld = string.IsNullOrWhiteSpace(data.lastPlayedWorldId)
                    ? "RainbowWorld_Arrival"
                    : data.lastPlayedWorldId;
                data.continueSceneId = data.completedWorldIds.Contains(lastWorld)
                    ? ResolveCompletionResumeScene(lastWorld)
                    : lastWorld;
            }
        }

        internal static void MigrateRainbowSurveyV9(List<int> cells)
        {
            if (cells == null) return;
            for (int i = cells.Count - 1; i >= 0; i--)
            {
                int cell = cells[i];
                if (cell < 0 || cell >= 44 * 36) cells.RemoveAt(i);
                else cells[i] = (cell / 44) * 50 + cell % 44;
            }
        }

        public static bool Save()
        {
            if (_cache == null)
            {
                _cache = new PlayerProgressData();
            }

            var stage = "resolve save path";
            try
            {
                var path = SavePath;
                stage = "create save directory";
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                stage = "serialize progress";
                var json = JsonUtility.ToJson(_cache, true);
                if (JsonUtility.FromJson<PlayerProgressData>(json) == null)
                {
                    throw new InvalidDataException("Serialized progress could not be read back before saving.");
                }

                var stagedPath = path + ".tmp";
                var backupPath = path + ".bak";
                stage = "write staged progress";
                File.WriteAllText(stagedPath, json);
                stage = "verify staged progress";
                var stagedText = File.ReadAllText(stagedPath);
                if (!string.Equals(stagedText, json, StringComparison.Ordinal)
                    || !TryReadProgress(stagedPath, out _))
                {
                    throw new InvalidDataException("Staged progress did not pass disk read-back verification.");
                }

                // Preserve the last known-good file before promoting the fully
                // written staged copy. Load() can recover either side if startup
                // is interrupted around the promotion.
                stage = "back up previous progress";
                if (File.Exists(path))
                {
                    File.Copy(path, backupPath, true);
                }

                stage = "promote staged progress";
                PromoteStagedSave(stagedPath, path);
                stage = "request persistent storage sync";
                PersistentStorageSync.RequestSync();
                return true;
            }
            catch (Exception ex)
            {
                // Filesystem exception messages can contain the full user save
                // path. Report the operation and HRESULT without exposing it.
                var safeDetail = ex is IOException io
                    && io.Message.StartsWith("Progress save promotion failed during ", StringComparison.Ordinal)
                    ? $" {io.Message}"
                    : string.Empty;
                Debug.LogWarning($"[Space & Crafts] Save write failed during {stage} ({ex.GetType().Name}, 0x{ex.HResult:X8}).{safeDetail}");
                return false;
            }
        }

        private static void PromoteStagedSave(string stagedPath, string primaryPath)
        {
            if (!File.Exists(primaryPath))
            {
                try
                {
                    File.Move(stagedPath, primaryPath);
                }
                catch (Exception ex)
                {
                    throw PromotionFailure("initial staged move", ex);
                }

                return;
            }

            try
            {
                File.Replace(stagedPath, primaryPath, null);
                return;
            }
            catch (NotSupportedException replaceFailure)
            {
                // Some sandboxed targets do not implement replace. The previous
                // primary was copied to .bak before this point, so this fallback
                // can still recover if promotion is interrupted.
                PromoteWithFallback(stagedPath, primaryPath, replaceFailure);
            }
            catch (IOException replaceFailure)
            {
                // A few Unity targets report an unsupported/failed replace as an
                // IOException (for example, "Unable to remove the file to be
                // replaced") rather than NotSupportedException. Keep the staged
                // file and known-good .bak; only attempt the non-atomic promotion
                // when both expected files still exist. If the destination is
                // genuinely locked, Delete will fail without masking the backup.
                if (!File.Exists(stagedPath) || !File.Exists(primaryPath))
                {
                    throw PromotionFailure("replace (staged or primary file missing before fallback)", replaceFailure);
                }

                PromoteWithFallback(stagedPath, primaryPath, replaceFailure);
            }
        }

        private static void PromoteWithFallback(string stagedPath, string primaryPath, Exception replaceFailure)
        {
            try
            {
                File.Delete(primaryPath);
            }
            catch (Exception deleteFailure)
            {
                throw new IOException(
                    "Progress save promotion failed during fallback delete after replace failure.",
                    new AggregateException(replaceFailure, deleteFailure));
            }

            try
            {
                File.Move(stagedPath, primaryPath);
            }
            catch (Exception moveFailure)
            {
                throw new IOException(
                    "Progress save promotion failed during fallback move after replace failure; backup copy remains available.",
                    new AggregateException(replaceFailure, moveFailure));
            }
        }

        private static IOException PromotionFailure(string stage, Exception innerException)
        {
            return new IOException($"Progress save promotion failed during {stage}.", innerException);
        }

        public static void ResetAll()
        {
            _cache = new PlayerProgressData();
            try
            {
                foreach (var path in new[] { SavePath, SavePath + ".tmp", SavePath + ".bak" })
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
            }
            catch
            {
                // ignore
            }

            PersistentStorageSync.RequestSync();
        }

        public static bool TryAddUnique(List<string> list, string id)
        {
            if (string.IsNullOrWhiteSpace(id) || list.Contains(id))
            {
                return false;
            }

            list.Add(id);
            return true;
        }

        public static bool WasFieldAssembled(string inventionId)
            => !string.IsNullOrWhiteSpace(inventionId)
                && Current.fieldAssembledInventionIds != null
                && Current.fieldAssembledInventionIds.Contains(inventionId);

        // Record in memory before BuildCompleted. RecordBuild persists both fields
        // in the same save, so a field unlock cannot be saved without its origin.
        public static void MarkFieldAssembled(string inventionId)
        {
            if (string.IsNullOrWhiteSpace(inventionId)) return;
            var data = Current;
            data.fieldAssembledInventionIds ??= new List<string>();
            TryAddUnique(data.fieldAssembledInventionIds, inventionId);
        }

        public static void RecordBuild(string inventionId)
        {
            var data = Current;
            if (TryAddUnique(data.unlockedInventionIds, inventionId))
            {
                data.workshopTier = Mathf.Max(data.workshopTier, data.unlockedInventionIds.Count);
                Save();
            }
        }

        public static bool HasSpaceshipUnlocked(string spaceshipId)
        {
            return !string.IsNullOrWhiteSpace(spaceshipId)
                && Current.unlockedSpaceshipIds.Contains(spaceshipId);
        }

        /// <summary>Persist a ship reward after its actual in-world unlock beat completes.</summary>
        public static bool RecordSpaceshipUnlocked(string spaceshipId)
        {
            if (string.IsNullOrWhiteSpace(spaceshipId))
            {
                return false;
            }

            var data = Current;
            if (!TryAddUnique(data.unlockedSpaceshipIds, spaceshipId))
            {
                return false;
            }

            Save();
            RefreshActiveSlotMetadata();
            return true;
        }

        public static void RecordComponent(string componentId)
        {
            var data = Current;
            if (TryAddUnique(data.acquiredComponentIds, componentId))
            {
                Save();
            }
        }

        public static void RecordMaterial(string materialId)
        {
            var data = Current;
            if (TryAddUnique(data.acquiredMaterialIds, materialId))
            {
                Save();
            }
        }

        public static bool HasRainbowWaystone(string id)
            => !string.IsNullOrEmpty(id) && Current.rainbowWaystoneIds.Contains(id);

        public static void ActivateRainbowWaystone(string id)
        {
            if (TryAddUnique(Current.rainbowWaystoneIds, id)) Save();
        }

        public static int GetFieldQuestStage(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return 0;
            foreach (var entry in Current.fieldQuestProgress)
                if (entry != null && entry.id == id) return Mathf.Clamp(entry.stage, 0, 7);
            return 0;
        }

        public static bool TryGetFieldCheckpoint(string id, out Vector3 point)
        {
            point = default;
            foreach (var entry in Current.fieldQuestProgress)
            {
                if (entry == null || entry.id != id || !entry.hasCheckpoint) continue;
                point = entry.checkpoint;
                return true;
            }
            return false;
        }

        public static bool RecordFieldCheckpoint(string id, Vector3 point)
        {
            if (string.IsNullOrWhiteSpace(id) || float.IsNaN(point.x) || float.IsNaN(point.y)
                || float.IsNaN(point.z) || float.IsInfinity(point.x) || float.IsInfinity(point.y)
                || float.IsInfinity(point.z)) return false;
            foreach (var entry in Current.fieldQuestProgress)
            {
                if (entry == null || entry.id != id) continue;
                entry.checkpoint = point;
                entry.hasCheckpoint = true;
                return Save();
            }
            return false;
        }

        public static int GetFieldDialAngle(string id)
        {
            foreach (var entry in Current.fieldQuestProgress)
                if (entry != null && entry.id == id) return Mathf.Clamp(entry.dialAngle, 0, 3);
            return 0;
        }

        public static void RecordFieldDial(string id, int stage, int angle)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            stage = Mathf.Clamp(stage, 0, 7);
            angle = Mathf.Clamp(angle, 0, 3);
            foreach (var entry in Current.fieldQuestProgress)
            {
                if (entry == null || entry.id != id) continue;
                if (stage < entry.stage) return;
                entry.stage = stage;
                entry.dialAngle = angle;
                Save();
                return;
            }
            Current.fieldQuestProgress.Add(new FieldQuestProgress { id = id, stage = stage, dialAngle = angle });
            Save();
        }

        public static void RecordFieldQuestStage(string id, int stage)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            stage = Mathf.Clamp(stage, 0, 7);
            var entries = Current.fieldQuestProgress;
            foreach (var entry in entries)
            {
                if (entry == null || entry.id != id) continue;
                if (stage <= entry.stage) return;
                entry.stage = stage;
                Save();
                return;
            }
            if (stage == 0) return;
            entries.Add(new FieldQuestProgress { id = id, stage = stage });
            Save();
        }

        // Reversible mechanisms can return to an earlier configuration.
        public static void SetFieldQuestStage(string id, int stage)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            stage = Mathf.Clamp(stage, 0, 7);
            var entries = Current.fieldQuestProgress;
            foreach (var entry in entries)
            {
                if (entry == null || entry.id != id) continue;
                if (entry.stage == stage) return;
                entry.stage = stage;
                Save();
                return;
            }
            if (stage == 0) return;
            entries.Add(new FieldQuestProgress { id = id, stage = stage });
            Save();
        }

        public static void RecordInventionUse(string sceneId, string inventionId)
        {
            var key = ScopedProgressKey(sceneId, inventionId);
            if (key == null)
            {
                return;
            }

            // Keep duplicates: repeated uses count toward objectives that need
            // more than one activation.
            Current.inventionUseProgressKeys.Add(key);
            Save();
        }

        public static int GetInventionUseCount(string sceneId, string inventionId)
        {
            var key = ScopedProgressKey(sceneId, inventionId);
            if (key == null)
            {
                return 0;
            }

            var count = 0;
            var keys = Current.inventionUseProgressKeys;
            for (var i = 0; i < keys.Count; i++)
            {
                if (keys[i] == key)
                {
                    count++;
                }
            }

            return count;
        }

        public static List<string> GetUsedInventionIds(string sceneId)
        {
            var prefix = ScopedProgressPrefix(sceneId);
            var ids = new List<string>();
            if (prefix == null)
            {
                return ids;
            }

            var keys = Current.inventionUseProgressKeys;
            for (var i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                if (key != null && key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    var id = key.Substring(prefix.Length);
                    if (!ids.Contains(id))
                    {
                        ids.Add(id);
                    }
                }
            }

            return ids;
        }

        public static void RecordReachedCheckpoint(string sceneId, string checkpointId)
        {
            var key = ScopedProgressKey(sceneId, checkpointId);
            if (key != null && TryAddUnique(Current.reachedCheckpointProgressKeys, key))
            {
                Save();
            }
        }

        public static List<string> GetReachedCheckpointIds(string sceneId)
        {
            var prefix = ScopedProgressPrefix(sceneId);
            var ids = new List<string>();
            if (prefix == null)
            {
                return ids;
            }

            var keys = Current.reachedCheckpointProgressKeys;
            for (var i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                if (key != null && key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    ids.Add(key.Substring(prefix.Length));
                }
            }

            return ids;
        }

        public static void RecordActiveCheckpoint(string sceneId, string checkpointId)
        {
            var prefix = ScopedProgressPrefix(sceneId);
            var key = ScopedProgressKey(sceneId, checkpointId);
            if (prefix == null || key == null)
            {
                return;
            }

            var keys = Current.activeCheckpointKeys;
            keys.RemoveAll(existing => existing != null
                && existing.StartsWith(prefix, StringComparison.Ordinal));
            keys.Add(key);
            Save();
        }

        public static string GetActiveCheckpointId(string sceneId)
        {
            var prefix = ScopedProgressPrefix(sceneId);
            if (prefix == null)
            {
                return string.Empty;
            }

            var keys = Current.activeCheckpointKeys;
            for (var i = keys.Count - 1; i >= 0; i--)
            {
                var key = keys[i];
                if (key != null && key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return key.Substring(prefix.Length);
                }
            }

            return string.Empty;
        }

        public static void ClearQuestSubstepsForWorld(string sceneId)
        {
            var prefix = ScopedProgressPrefix(sceneId);
            if (prefix == null)
            {
                return;
            }

            var data = Current;
            var usesChanged = data.inventionUseProgressKeys.RemoveAll(
                key => key != null && key.StartsWith(prefix, StringComparison.Ordinal)) > 0;
            var checkpointsChanged = data.reachedCheckpointProgressKeys.RemoveAll(
                key => key != null && key.StartsWith(prefix, StringComparison.Ordinal)) > 0;
            var activeCheckpointChanged = data.activeCheckpointKeys.RemoveAll(
                key => key != null && key.StartsWith(prefix, StringComparison.Ordinal)) > 0;
            if (usesChanged || checkpointsChanged || activeCheckpointChanged)
            {
                Save();
            }
        }

        private static string ScopedProgressPrefix(string sceneId) =>
            string.IsNullOrWhiteSpace(sceneId) ? null : sceneId + "\u001f";

        private static string ScopedProgressKey(string sceneId, string id) =>
            string.IsNullOrWhiteSpace(id) ? null : ScopedProgressPrefix(sceneId) + id;

        public static void RecordWorldStart(string worldId)
        {
            if (string.IsNullOrWhiteSpace(worldId))
            {
                return;
            }

            var data = Current;
            data.lastPlayedWorldId = worldId;
            data.continueSceneId = worldId;
            Save();
            RefreshActiveSlotMetadata();
        }

        public static bool RecordWorldComplete(string worldId)
        {
            if (string.IsNullOrWhiteSpace(worldId))
            {
                return false;
            }

            var data = Current;
            var firstCompletion = TryAddUnique(data.completedWorldIds, worldId);
            data.lastPlayedWorldId = worldId;
            data.continueSceneId = ResolveCompletionResumeScene(worldId);
            if (firstCompletion)
            {
                data.workshopTier = Mathf.Max(data.workshopTier, 1 + data.completedWorldIds.Count);
                data.sparkCount += 3;
            }

            var progressSaved = Save();
            var slotMetadataSaved = RefreshActiveSlotMetadata();
            return progressSaved && slotMetadataSaved;
        }

        public static bool HasCompletedWorld(string worldId)
        {
            return !string.IsNullOrWhiteSpace(worldId)
                && Current.completedWorldIds.Contains(worldId);
        }

        private static string ResolveCompletionResumeScene(string completedWorldId)
        {
            // Rainbow Kingdom is both the opening adventure and the permanent
            // crossroads. Continue should return to its newly opened gateways.
            if (Application.CanStreamedLevelBeLoaded("RainbowWorld_Arrival"))
            {
                return "RainbowWorld_Arrival";
            }

            if (Application.CanStreamedLevelBeLoaded("WorkshopHub"))
            {
                return "WorkshopHub";
            }

            return Application.CanStreamedLevelBeLoaded("HomeMenu")
                ? "HomeMenu"
                : completedWorldId;
        }

        public static string PortableSceneId(PortableCraftRecord record)
            => string.IsNullOrEmpty(record?.sceneId) ? "RainbowWorld_Arrival" : record.sceneId;

        public static bool SetPortablePrismLit(PortableCraftRecord record)
        {
            if (record == null) return false;
            var list = Current.portableCrafts;
            PortableCraftRecord match = null;
            foreach (var candidate in list)
            {
                if (candidate == null || candidate.id != record.id
                    || PortableSceneId(candidate) != PortableSceneId(record)
                    || (candidate.position - record.position).sqrMagnitude >= .0001f
                    || Mathf.Abs(Mathf.DeltaAngle(candidate.yaw, record.yaw)) >= .01f) continue;
                match = candidate;
                break;
            }
            if (match == null) return false;
            if (match.prismLit) return true;
            match.prismLit = true;
            if (Save()) { record.prismLit = true; return true; }
            match.prismLit = false;
            return false;
        }

        public static bool RemovePortableCraft(PortableCraftRecord record)
        {
            var list = Current.portableCrafts;
            int index = list.IndexOf(record);
            // A disk reload replaces the cached records with deserialized
            // instances. Match the placement if its original reference expired.
            if (index < 0 && record != null)
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var candidate = list[i];
                    if (candidate != null && candidate.id == record.id
                        && PortableSceneId(candidate) == PortableSceneId(record)
                        && (candidate.position - record.position).sqrMagnitude < .0001f
                        && Mathf.Abs(Mathf.DeltaAngle(candidate.yaw, record.yaw)) < .01f
                        && candidate.hasSpanEnds == record.hasSpanEnds
                        && (!record.hasSpanEnds || ((candidate.spanStart - record.spanStart).sqrMagnitude < .0001f
                            && (candidate.spanEnd - record.spanEnd).sqrMagnitude < .0001f)))
                    { index = i; break; }
                }
            }
            if (index < 0) return false;
            list.RemoveAt(index);
            if (Save()) return true;
            list.Insert(index, record);
            return false;
        }

        public static bool ReplacePortableCraft(PortableCraftRecord original, PortableCraftRecord replacement)
        {
            if (original == null || replacement == null || original.id != replacement.id) return false;
            var list = Current.portableCrafts;
            int index = list.IndexOf(original);
            // A reload can replace the cached record instances while the placed
            // objects still refer to the previous records.
            if (index < 0)
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var candidate = list[i];
                    if (candidate != null && candidate.id == original.id
                        && PortableSceneId(candidate) == PortableSceneId(original)
                        && (candidate.position - original.position).sqrMagnitude < .0001f
                        && Mathf.Abs(Mathf.DeltaAngle(candidate.yaw, original.yaw)) < .01f
                        && candidate.hasSpanEnds == original.hasSpanEnds
                        && (!original.hasSpanEnds || ((candidate.spanStart - original.spanStart).sqrMagnitude < .0001f
                            && (candidate.spanEnd - original.spanEnd).sqrMagnitude < .0001f)))
                    { index = i; break; }
                }
            }
            if (index < 0) return false;
            var savedOriginal = list[index];
            list[index] = replacement;
            if (Save()) return true;
            list[index] = savedOriginal;
            return false;
        }

        public static bool UpdatePortablePuckPosition(PortableCraftRecord record, Vector3 position)
        {
            if (record == null || record.id != "rainbow_iron_puck"
                || float.IsNaN(position.x) || float.IsInfinity(position.x)
                || float.IsNaN(position.y) || float.IsInfinity(position.y)
                || float.IsNaN(position.z) || float.IsInfinity(position.z)) return false;
            var list = Current.portableCrafts;
            var saved = list.Find(candidate => candidate == record ||
                (candidate != null && candidate.id == record.id
                 && PortableSceneId(candidate) == PortableSceneId(record)
                 && (candidate.position - record.position).sqrMagnitude < .0001f
                 && Mathf.Abs(Mathf.DeltaAngle(candidate.yaw, record.yaw)) < .01f));
            if (saved == null) return false;
            Vector3 previous = saved.position;
            saved.position = position;
            if (Save()) { record.position = position; return true; }
            saved.position = previous;
            return false;
        }

        public static bool RecordPortableCraft(PortableCraftRecord record)
        {
            if (record == null || string.IsNullOrWhiteSpace(record.id)) return false;
            var list = Current.portableCrafts;
            if (list.Count >= 12) return false;
            list.Add(record);
            if (Save()) return true;
            list.Remove(record);
            return false;
        }

        public static void RecordWonder(string wonderId)
        {
            var data = Current;
            if (TryAddUnique(data.claimedWonderIds, wonderId))
            {
                data.sparkCount += 1;
                Save();
                RefreshActiveSlotMetadata();
            }
        }

        public static void RecordDiscoveryBadge(string badgeId)
        {
            var data = Current;
            if (TryAddUnique(data.discoveryBadgeIds, badgeId))
            {
                data.sparkCount += 2;
                Save();
                RefreshActiveSlotMetadata();
            }
        }

        private static bool RefreshActiveSlotMetadata()
        {
            var activeSlot = GameSlotStore.ActiveSlot;
            if (activeSlot >= 0)
            {
                return GameSlotStore.RefreshMetaFromProgress(activeSlot);
            }

            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _cache = null;
            _restoreSessionProgress = false;
        }
    }
}
