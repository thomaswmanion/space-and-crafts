#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    public static class RainbowPulleyYardProbe
    {
        public static IEnumerator Run(Action<bool, string> finish)
        {
            var yard = UnityEngine.Object.FindAnyObjectByType<RainbowPulleyYard>();
            if (yard == null || yard.IsComplete)
            {
                finish(false, "Fresh pulley yard missing or already complete.");
                yield break;
            }
            var inlet = yard.GetComponentInChildren<RainbowPulleyInlet>();
            if (inlet == null)
            {
                finish(false, "Pulley water target missing.");
                yield break;
            }
            bool Shot() => inlet.ReceiveWaterShot(inlet.transform.position, Vector3.forward, .8f);
            if (!Shot() || yard.Lift > 0f)
            {
                finish(false, "Heavy load moved at 1:1.");
                yield break;
            }
            yard.SelectRatio();
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(.4f);
                if (!Shot())
                {
                    finish(false, "Wheel rejected a spaced water hit.");
                    yield break;
                }
            }
            if (Mathf.Abs(yard.Lift - 1f) > .01f || yard.IsComplete)
            {
                finish(false, "2:1 rope travel did not lift the parcel halfway.");
                yield break;
            }
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(.4f);
                if (!Shot())
                {
                    finish(false, "Wheel rejected a finishing hit.");
                    yield break;
                }
            }
            bool saved = SecretWonderRegistry.Ensure().HasClaimed(RainbowPulleyYard.RewardId);
            finish(yard.IsComplete && saved && !Shot(),
                $"Pulley complete={yard.IsComplete}, registry claim={saved}, lift={yard.Lift:F1}m. Direct water callbacks; aiming and reload untested.");
        }
    }
}
#endif
