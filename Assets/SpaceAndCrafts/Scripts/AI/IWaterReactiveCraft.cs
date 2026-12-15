using UnityEngine;

namespace SpaceAndCrafts.AI
{
    /// <summary>
    /// A craft minion that can be interrupted briefly by Splat's water gun.
    /// The response is non-lethal; the enemy remains responsible for its own
    /// defeat, collider, aggro, and reward lifecycle.
    /// </summary>
    public interface IWaterReactiveCraft
    {
        bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds);
    }
}
