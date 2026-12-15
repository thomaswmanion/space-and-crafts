using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>
    /// Teaches the safe walking route and presents the Boing-O-Matic as a shortcut.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class InventionRequiredHint : MonoBehaviour
    {
        [SerializeField] private string requiredInventionId = "boing_o_matic";
        [SerializeField] private string message = "Follow the lower Rainbow trail to cross safely. Boing-O-Matic is a shortcut!";
        [SerializeField] private float cooldown = 4f;

        private bool _hasInvention;
        private float _nextToastTime;

        private void Reset()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        private void Awake()
        {
            foreach (var trigger in GetComponents<Collider>())
            {
                SpaceAndCrafts.AI.KinematicTriggerBody.EnsureFor(trigger);
            }
        }

        private void OnEnable()
        {
            GameEvents.BuildCompleted += HandleBuildCompleted;
            RefreshInventionState();
        }

        private void OnDisable()
        {
            GameEvents.BuildCompleted -= HandleBuildCompleted;
        }

        private void HandleBuildCompleted(string inventionId)
        {
            if (InventionCompatibility.Satisfies(requiredInventionId, inventionId))
            {
                _hasInvention = true;
            }
        }

        private void RefreshInventionState()
        {
            var session = FindAnyObjectByType<LevelSession>();
            if (session != null && session.HasInvention(requiredInventionId))
            {
                _hasInvention = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Time.time < _nextToastTime)
            {
                return;
            }

            if (other.GetComponentInParent<Player.SplatMotor>() == null)
            {
                return;
            }

            RefreshInventionState();
            if (_hasInvention)
            {
                return;
            }

            GameplayFeedback.Toast(message);
            TempCraftSparkBurst.Spawn(transform.position + Vector3.up * 0.5f, 4, 0.25f);
            _nextToastTime = Time.time + cooldown;
        }
    }
}
