#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowMaterialMixerProbe
    {
        public static IEnumerator Run(Action<bool, string> done)
        {
            if (!Application.isPlaying || !PersistentStoragePaths.IsEditorIsolatedSessionActive
                || SceneManager.GetActiveScene().name != "RainbowWorld_Arrival")
            { done(false, "Isolated Rainbow Play Mode required."); yield break; }

            yield return null;
            var mixer = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialMixer>();
            var workshop = UnityEngine.Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
            var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryComponent>();
            if (mixer == null || workshop == null || inventory == null)
            { done(false, "Mixer, workshop or inventory missing."); yield break; }
            ProgressSaveBridge.Ensure();
            bool rejected = !mixer.ReceiveWaterShot(mixer.transform.position, Vector3.forward, 0f);
            for (int i = 0; i < 5; i++)
            {
                string id = RainbowMaterialMixer.MaterialId(i);
                for (int n = 0; n < workshop.MaterialNodeCount && !inventory.Has(id); n++)
                {
                    var node = workshop.MaterialNode(n);
                    if (node.MaterialId == id) node.Interact(inventory.gameObject);
                }
                if (!inventory.Has(id)) { done(false, "Could not gather " + id); yield break; }
            }

            bool symmetry = true, keys = true;
            for (int i = 0; i < 5; i++)
            for (int j = i + 1; j < 5; j++)
            {
                string a = RainbowMaterialMixer.MaterialId(i), b = RainbowMaterialMixer.MaterialId(j);
                symmetry &= CraftMaterialProperties.Combine(a, b) == CraftMaterialProperties.Combine(b, a);
                keys &= RainbowMaterialMixer.DiscoveryKey(i, j) == RainbowMaterialMixer.DiscoveryKey(j, i);
            }

            bool Select(int socket, int index)
            {
                for (int n = 0; n < 6 && mixer.SelectedIndex(socket) != index; n++)
                    mixer.SelectNextMaterial(socket);
                return mixer.SelectedIndex(socket) == index;
            }

            bool selected = Select(0, 0) && Select(1, 1);
            if (!selected) { done(false, "Could not select first material pair."); yield break; }
            var expected = CraftMaterialProperties.Combine(RainbowMaterialMixer.MaterialId(0), RainbowMaterialMixer.MaterialId(1));
            bool traits = mixer.Traits == expected;
            bool started = mixer.ReceiveWaterShot(mixer.transform.position, Vector3.forward, 0f);
            bool busyRejected = !mixer.ReceiveWaterShot(mixer.transform.position, Vector3.forward, 0f);
            bool running = false, progressed = false;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (mixer.IsRunning && Time.realtimeSinceStartup < deadline)
            {
                running = true;
                progressed |= mixer.Progress > 0f;
                yield return null;
            }
            string key = RainbowMaterialMixer.DiscoveryKey(0, 1);
            bool saved = !mixer.IsRunning && mixer.IsDiscovered && PlayerProgressSave.GetFieldQuestStage(key) >= 1;
            // Use a spare material while swapping, since sockets reject duplicates.
            bool reverse = Select(0, 2) && Select(1, 0) && Select(0, 1)
                && mixer.Traits == expected && mixer.IsDiscovered;
            done(rejected && symmetry && keys && traits && started && busyRejected && running && progressed && saved && reverse,
                $"Missing rejected={rejected}, symmetry={symmetry}, keys={keys}, traits={traits}, started={started}, "
                + $"busy rejected={busyRejected}, running={running}, progressed={progressed}, saved={saved}, reverse={reverse}. "
                + "Gathering, selection and water calls staged; natural interaction and visual responses require play review.");
        }
    }
}
#endif
