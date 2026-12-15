using System;
using System.IO;
using UnityEngine;

namespace SpaceAndCrafts.Core
{
    /// <summary>
    /// Three new-game / continue slots. Active slot gates PlayerProgressSave path.
    /// </summary>
    [Serializable]
    public sealed class GameSlotMeta
    {
        public bool occupied;
        public string displayName = "Empty";
        public string lastPlayedWorldId = "";
        public int sparkCount;
        public string lastPlayedUtc = "";
    }

    [Serializable]
    public sealed class GameSlotIndex
    {
        public int version = 1;
        public int activeSlot = -1;
        public GameSlotMeta[] slots = { new(), new(), new() };
    }

    public static class GameSlotStore
    {
        public const int SlotCount = 3;
        private const string IndexFile = "space_and_crafts_slots.json";
        private static GameSlotIndex _index;

#if UNITY_EDITOR
        public static string CaptureEditorIndexCacheJsonForTesting()
            => _index == null ? string.Empty : JsonUtility.ToJson(_index);

        public static void RestoreEditorIndexCacheForTesting(string cacheJson)
        {
            _index = string.IsNullOrWhiteSpace(cacheJson)
                ? null
                : JsonUtility.FromJson<GameSlotIndex>(cacheJson);
            if (_index != null)
            {
                NormalizeIndex(_index);
            }
        }
#endif

        public static int ActiveSlot => Index.activeSlot;

        public static GameSlotIndex Index
        {
            get
            {
                if (_index == null)
                {
                    _index = LoadIndex();
                }

                return _index;
            }
        }

        public static string IndexPath => Path.Combine(PersistentStoragePaths.RootPath, IndexFile);

        public static string SlotProgressPath(int slot) =>
            Path.Combine(PersistentStoragePaths.RootPath, $"space_and_crafts_progress_slot{slot}.json");

        public static GameSlotIndex LoadIndex()
        {
            var primaryPath = IndexPath;
            var candidates = new[]
            {
                primaryPath,
                primaryPath + ".tmp",
                primaryPath + ".bak"
            };

            for (var i = 0; i < candidates.Length; i++)
            {
                if (!TryReadIndex(candidates[i], out var data))
                {
                    continue;
                }

                _index = data;
                if (!string.Equals(candidates[i], primaryPath, StringComparison.Ordinal))
                {
                    try
                    {
                        File.Copy(candidates[i], primaryPath, true);
                        PersistentStorageSync.RequestSync();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[Space & Crafts] Recovered slot index in memory, but could not repair the primary index: {ex.Message}");
                    }
                }

                return _index;
            }

            _index = new GameSlotIndex();
            return _index;
        }

        private static bool TryReadIndex(string path, out GameSlotIndex data)
        {
            data = null;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                data = JsonUtility.FromJson<GameSlotIndex>(File.ReadAllText(path));
                if (data?.slots == null || data.slots.Length != SlotCount)
                {
                    throw new InvalidDataException("Slot index did not contain the expected slot array.");
                }

                NormalizeIndex(data);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Space & Crafts] Slot index candidate '{Path.GetFileName(path)}' could not be loaded: {ex.Message}");
                data = null;
                return false;
            }
        }

        private static void NormalizeIndex(GameSlotIndex data)
        {
            data.version = Math.Max(1, data.version);
            if (data.activeSlot < -1 || data.activeSlot >= SlotCount)
            {
                data.activeSlot = -1;
            }

            for (var i = 0; i < data.slots.Length; i++)
            {
                if (data.slots[i] == null)
                {
                    data.slots[i] = new GameSlotMeta();
                }
            }
        }

        public static bool SaveIndex()
        {
            try
            {
                var path = IndexPath;
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var json = JsonUtility.ToJson(Index, true);
                if (!TryParseIndex(json, out _))
                {
                    throw new InvalidDataException("Serialized slot index did not pass JSON validation.");
                }

                var stagedPath = path + ".tmp";
                var backupPath = path + ".bak";
                File.WriteAllText(stagedPath, json);
                if (!string.Equals(File.ReadAllText(stagedPath), json, StringComparison.Ordinal)
                    || !TryReadIndex(stagedPath, out _))
                {
                    throw new InvalidDataException("Staged slot index did not pass disk read-back verification.");
                }

                if (File.Exists(path))
                {
                    File.Copy(path, backupPath, true);
                }

                PromoteStagedIndex(stagedPath, path);
                PersistentStorageSync.RequestSync();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Space & Crafts] Slot index write failed: {ex.Message}");
                return false;
            }
        }

        private static bool TryParseIndex(string json, out GameSlotIndex data)
        {
            data = null;
            try
            {
                data = JsonUtility.FromJson<GameSlotIndex>(json);
                if (data?.slots == null || data.slots.Length != SlotCount)
                {
                    data = null;
                    return false;
                }

                NormalizeIndex(data);
                return true;
            }
            catch
            {
                data = null;
                return false;
            }
        }

        private static void PromoteStagedIndex(string stagedPath, string primaryPath)
        {
            if (!File.Exists(primaryPath))
            {
                File.Move(stagedPath, primaryPath);
                return;
            }

            try
            {
                File.Replace(stagedPath, primaryPath, null);
            }
            catch (NotSupportedException)
            {
                File.Delete(primaryPath);
                File.Move(stagedPath, primaryPath);
            }
            catch (IOException)
            {
                // Some Unity targets report an unsupported/failed replace as an
                // IOException. The caller has already saved a known-good .bak.
                // Retain that recovery copy and attempt the non-atomic promotion
                // only while the staged and current index files are both intact.
                if (!File.Exists(stagedPath) || !File.Exists(primaryPath))
                {
                    throw;
                }

                File.Delete(primaryPath);
                File.Move(stagedPath, primaryPath);
            }
        }

        public static void SelectSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount)
            {
                return;
            }

            Index.activeSlot = slot;
            SaveIndex();
            PlayerProgressSave.BindSlot(slot);
        }

        public static void StartNewGame(int slot, string displayName = null)
        {
            if (slot < 0 || slot >= SlotCount)
            {
                return;
            }

            PlayerProgressSave.BeginFreshSession();

            try
            {
                var path = SlotProgressPath(slot);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // ignore
            }

            Index.activeSlot = slot;
            Index.slots[slot] = new GameSlotMeta
            {
                occupied = true,
                displayName = string.IsNullOrWhiteSpace(displayName) ? $"Slot {slot + 1}" : displayName,
                lastPlayedWorldId = "RainbowWorld_Arrival",
                sparkCount = 0,
                lastPlayedUtc = DateTime.UtcNow.ToString("u"),
            };
            SaveIndex();
            PlayerProgressSave.BindSlot(slot);
            PlayerProgressSave.ResetAll();
            PlayerProgressSave.Current.lastPlayedWorldId = "RainbowWorld_Arrival";
            PlayerProgressSave.Current.continueSceneId = "RainbowWorld_Arrival";
            PlayerProgressSave.Save();
            RefreshMetaFromProgress(slot);
        }

        public static bool ContinueSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount || !Index.slots[slot].occupied)
            {
                return false;
            }

            if (!PlayerProgressSave.TryLoadSlot(slot, out var progress))
            {
                Debug.LogWarning($"[Space & Crafts] Continue refused for occupied slot {slot + 1}: no valid primary, staged, or backup progress save was found. The slot was left unchanged.");
                return false;
            }

            SelectSlot(slot);
            PlayerProgressSave.SetLoadedDataForBoundSlot(slot, progress);
            PlayerProgressSave.BeginContinueSession();
            RefreshMetaFromProgress(slot);
            return true;
        }

        public static bool RefreshMetaFromProgress(int slot)
        {
            if (slot < 0 || slot >= SlotCount)
            {
                return false;
            }

            var data = PlayerProgressSave.Current;
            var meta = Index.slots[slot];
            meta.occupied = true;
            meta.lastPlayedWorldId = data.lastPlayedWorldId;
            meta.sparkCount = data.sparkCount;
            meta.lastPlayedUtc = DateTime.UtcNow.ToString("u");
            if (string.IsNullOrWhiteSpace(meta.displayName))
            {
                meta.displayName = $"Slot {slot + 1}";
            }

            return SaveIndex();
        }

        public static string DescribeSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount)
            {
                return "—";
            }

            var m = Index.slots[slot];
            if (!m.occupied)
            {
                return $"Slot {slot + 1}: Empty — New Game";
            }

            var world = string.IsNullOrWhiteSpace(m.lastPlayedWorldId) ? "Arrival" : m.lastPlayedWorldId.Replace("RainbowWorld_", "").Replace("World", "W");
            return $"Slot {slot + 1}: {m.displayName} · {world} · {m.sparkCount} sparks";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _index = null;
        }
    }
}
