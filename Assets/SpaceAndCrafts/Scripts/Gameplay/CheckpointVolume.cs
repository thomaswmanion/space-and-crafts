using System;
using System.Collections.Generic;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public sealed class CheckpointVolume : MonoBehaviour
    {
        private const float GulchNearBankApproachDistance = 4f;
        private const float GulchFarBankArrivalDistance = -1.6f;
        private const float GulchCrossingLateralAllowance = 12f;

        [SerializeField] private Transform checkpointPose;
        [SerializeField] private string checkpointId;

        private bool _gulchCrossingActivated;
        private bool _gulchNearBankApproachSeen;
        private bool _gulchReturnHintShown;
        private SplatMotor _cachedMotor;
        private PlayerRespawn _cachedRespawn;

        public Transform Pose => checkpointPose != null ? checkpointPose : transform;
        public string QuestProgressId
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(checkpointId))
                {
                    return checkpointId;
                }

                // Older Arrival markers may have no serialized ID. Keep their
                // quest event useful by deriving the same readable ID authors
                // expect from the ART_Checkpoint_* object name convention.
                var objectName = gameObject.name;
                const string authoringPrefix = "ART_";
                if (objectName.StartsWith(authoringPrefix, StringComparison.Ordinal))
                {
                    objectName = objectName.Substring(authoringPrefix.Length);
                }

                return string.IsNullOrWhiteSpace(objectName) ? StableId : objectName;
            }
        }
        public string StableId => "volume:" + (string.IsNullOrWhiteSpace(checkpointId)
            ? BuildHierarchyPath(transform)
            : checkpointId);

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

        private void Update()
        {
            // The creek can be crossed by the center Boing-O-Matic, west switchback,
            // or east Ribbon Bridge. Require a grounded near-bank approach, then a
            // grounded far-bank arrival so proximity or a midair pass cannot grant credit.
            if (_gulchCrossingActivated
                || !string.Equals(QuestProgressId, "Checkpoint_GulchFar", StringComparison.Ordinal))
            {
                return;
            }

            if (_cachedMotor == null || !_cachedMotor.isActiveAndEnabled)
            {
                _cachedMotor = FindAnyObjectByType<SplatMotor>();
                _cachedRespawn = _cachedMotor != null ? _cachedMotor.GetComponent<PlayerRespawn>() : null;
            }

            if (_cachedMotor == null || _cachedRespawn == null)
            {
                return;
            }

            var motor = _cachedMotor;
            var delta = motor.transform.position - transform.position;
            delta.y = 0f;
            var crossingForward = transform.forward;
            crossingForward.y = 0f;
            if (crossingForward.sqrMagnitude < 0.001f)
            {
                crossingForward = Vector3.forward;
            }
            crossingForward.Normalize();
            var signedDistance = Vector3.Dot(delta, crossingForward);
            var lateralDistance = Vector3.ProjectOnPlane(delta, crossingForward).magnitude;

            if (!motor.IsGrounded || lateralDistance > GulchCrossingLateralAllowance)
            {
                return;
            }

            if (signedDistance <= -GulchNearBankApproachDistance)
            {
                _gulchNearBankApproachSeen = true;
                return;
            }

            if (_gulchNearBankApproachSeen
                && signedDistance >= GulchFarBankArrivalDistance
                && motor.transform.position.y >= transform.position.y - 1.2f)
            {
                _gulchCrossingActivated = true;
                ActivateCheckpoint(_cachedRespawn);
            }
            else if (!_gulchNearBankApproachSeen && !_gulchReturnHintShown
                && signedDistance >= GulchFarBankArrivalDistance
                && signedDistance <= 3f && motor.transform.position.y >= transform.position.y - 1.2f)
            {
                // Explain the missing approach without granting a checkpoint from
                // an incidental far-bank touch or repeatedly interrupting play.
                _gulchReturnHintShown = true;
                GameplayFeedback.Toast("Gulch checkpoint: approach from the near bank to register the crossing.");
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            var respawn = other.GetComponentInParent<PlayerRespawn>();
            if (respawn == null)
            {
                return;
            }

            if (string.Equals(QuestProgressId, "Checkpoint_GulchFar", StringComparison.Ordinal))
            {
                // This large sphere can be entered during a Boing jump. Defer its
                // checkpoint credit until Update confirms a grounded far-bank landing
                // after the player was observed on the near bank.
                return;
            }

            ActivateCheckpoint(respawn);
        }

        private void ActivateCheckpoint(PlayerRespawn respawn)
        {
            var pose = Pose;
            if (!respawn.SetCheckpoint(pose.position, pose.rotation, StableId))
            {
                return;
            }

            GameEvents.RaiseCheckpointReached(QuestProgressId);
            TempCraftSparkBurst.Spawn(pose.position + Vector3.up * 0.5f, 6, 0.3f);
            if (string.Equals(QuestProgressId, "Checkpoint_GulchFar", StringComparison.Ordinal))
                GameplayFeedback.Toast("Gulch checkpoint saved! Follow the lanterns toward Rainbow Castle.");
            else
                GameplayFeedback.Toast("Checkpoint!");
        }

        public static string BuildHierarchyPath(Transform node)
        {
            if (node == null)
            {
                return string.Empty;
            }

            var names = new List<string>();
            for (var current = node; current != null; current = current.parent)
            {
                names.Add($"{EscapePathPart(current.name)}#{current.GetSiblingIndex()}");
            }

            names.Reverse();
            return string.Join("/", names);
        }

        public static Transform FindTransformByHierarchyPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = FindTransformRecursive(roots[i].transform, path);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Transform FindTransformRecursive(Transform candidate, string path)
        {
            if (candidate != null && BuildHierarchyPath(candidate) == path)
            {
                return candidate;
            }

            if (candidate == null)
            {
                return null;
            }

            for (var i = 0; i < candidate.childCount; i++)
            {
                var found = FindTransformRecursive(candidate.GetChild(i), path);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static string EscapePathPart(string value) =>
            (value ?? string.Empty).Replace("%", "%25").Replace("/", "%2F");
    }
}
