#if UNITY_EDITOR
using System;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEditor;
using UnityEngine;

namespace SpaceAndCrafts.EditorTools
{
    // Uses the Preview Arrival isolated-save lifecycle. Never attaches to an existing play session.
    [InitializeOnLoad]
    public static class SpectrumTerraceAcceptance
    {
        private const string OwnerKey = "SpaceAndCrafts.SpectrumAcceptance.Owner";
        private const string PreviewRootKey = "SpaceAndCrafts.ArrivalPlayModeSmoke.Root";
        private static GameObject staged;
        private static PortableCraftRecord record;
        private static RainbowSpectrumTerrace terrace;
        private static double deadline, nextStep;
        private static int step = -1;

        static SpectrumTerraceAcceptance()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnState;
        }

        [MenuItem("Space & Crafts/Run Spectrum Terrace Acceptance (Isolated Save)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode
                || PersistentStoragePaths.IsEditorIsolatedSessionActive
                || !string.IsNullOrEmpty(SessionState.GetString(OwnerKey, "")))
            {
                Debug.LogWarning("[SpectrumAcceptance] An editor session is already active.");
                return;
            }
            ArrivalPlayModeSmokeMenu.PreviewArrival();
            if (EditorApplication.isPlayingOrWillChangePlaymode && PersistentStoragePaths.IsEditorIsolatedSessionActive)
                SessionState.SetString(OwnerKey, SessionState.GetString(PreviewRootKey, ""));
        }

        private static bool OwnsSession()
        {
            var owner = SessionState.GetString(OwnerKey, "");
            return !string.IsNullOrEmpty(owner) && PersistentStoragePaths.IsEditorIsolatedSessionActive
                && owner == SessionState.GetString(PreviewRootKey, "");
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && OwnsSession())
            {
                step = -1;
                deadline = EditorApplication.timeSinceStartup + 45;
                nextStep = EditorApplication.timeSinceStartup;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseString(OwnerKey);
                staged = null; terrace = null; record = null; step = -1;
            }
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || !OwnsSession()) return;
            if (EditorApplication.timeSinceStartup < nextStep) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Timed out waiting for terrace or saved progress.");
                if (step == -1)
                {
                    terrace = UnityEngine.Object.FindAnyObjectByType<RainbowSpectrumTerrace>();
                    if (terrace == null) return;
                    record = new PortableCraftRecord { id = RainbowFieldPairInventions.PrismId,
                        position = Collector(0), yaw = 0 };
                    if (!PlayerProgressSave.RecordPortableCraft(record)) throw new Exception("Cannot stage portable record.");
                    staged = new GameObject("~SpectrumAcceptancePrism");
                    staged.SetActive(false);
                    staged.transform.position = record.position;
                    var beacon = staged.AddComponent<RainbowPrismBeacon>();
                    beacon.BindPortableRecord(record);
                    staged.SetActive(true);
                    if (!beacon.ReceiveWaterShot(staged.transform.position, Vector3.forward, 0)
                        || !beacon.IsLit || !record.prismLit)
                        throw new Exception("Portable prism did not light and persist.");
                    step = 0;
                }
                else if (step < 3)
                {
                    if (step > 0)
                    {
                        if (terrace.Progress != step || (terrace.TargetPosition - Collector(step)).sqrMagnitude > .01f)
                            throw new Exception("Collector progress or next waypoint did not advance.");
                        var moved = new PortableCraftRecord { id = record.id, position = Collector(step),
                            yaw = record.yaw, prismLit = record.prismLit };
                        if (!PlayerProgressSave.ReplacePortableCraft(record, moved)) throw new Exception("Relocation failed.");
                        record = moved;
                        staged.transform.position = moved.position;
                        staged.GetComponent<RainbowPrismBeacon>().BindPortableRecord(moved);
                    }
                    step++;
                    nextStep = EditorApplication.timeSinceStartup + .8;
                    return;
                }
                else
                {
                    var loaded = PlayerProgressSave.Load();
                    bool reward = loaded.claimedWonderIds != null && loaded.claimedWonderIds.Contains(RainbowSpectrumTerrace.RewardId);
                    bool lit = loaded.portableCrafts.Exists(p => p.id == record.id && p.prismLit
                        && (p.position - record.position).sqrMagnitude < .01f);
                    if (!terrace.IsComplete || terrace.Progress != 3 || PlayerProgressSave.GetFieldQuestStage(RainbowSpectrumTerrace.RewardId) != 7 || !reward || !lit)
                        throw new Exception($"Incomplete terrace={terrace.IsComplete}, reward={reward}, lit={lit}.");
                    Debug.Log("[SpectrumAcceptance] PASS: water, three collectors, relocation, saved mask/reward and lit state after reload.");
                    Finish();
                }
            }
            catch (Exception e) { Debug.LogError("[SpectrumAcceptance] FAIL: " + e.Message); Finish(); }
        }

        private static Vector3 Collector(int index)
        {
            var child = terrace.transform.Find("Spectrum collector " + (index + 1));
            if (child == null) throw new Exception("Collector missing.");
            return child.position;
        }

        private static void Finish()
        {
            if (staged != null) UnityEngine.Object.Destroy(staged);
            staged = null;
            if (OwnsSession() && EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        }
    }
}
#endif
