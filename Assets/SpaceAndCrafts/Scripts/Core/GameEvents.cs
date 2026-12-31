using System;
using SpaceAndCrafts.Gameplay;
using UnityEngine;

namespace SpaceAndCrafts.Core
{
    public enum CombatThreatSource
    {
        ScrapMite,
        ScrapSpitter,
        Rattle
    }

    public readonly struct CombatThreatCue
    {
        public readonly CombatThreatSource Source;
        public readonly string Message;
        public readonly float Duration;
        public readonly int Priority;

        public CombatThreatCue(CombatThreatSource source, string message, float duration, int priority)
        {
            Source = source;
            Message = message;
            Duration = duration;
            Priority = priority;
        }
    }

    /// <summary>
    /// Decoupled gameplay signals. Presentation and UI subscribe; core logic raises.
    /// Keep payloads serializable-friendly for a future save system.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<CollectibleDefinition> CollectibleAcquired;
        public static event Action<string> BuildCompleted;
        public static event Action<string> SpaceshipUnlocked;
        public static event Func<string, bool> BossDefeated;
        public static event Action<string> InventionUsed;
        public static event Action BuildRefused;
        public static event Action LevelRestartRequested;
        public static event Action LevelCompleted;
        public static event Action GatewaySignalReceived;
        public static event Action PlayerRespawned;
        public static event Action<string> CheckpointReached;
        public static event Action<string> SecretWonderClaimed;
        public static event Action<string, int, int> ObjectiveProgressed;
        public static event Action<string> QuestCompleted;
        public static event Action QuestBoardChanged;
        public static event Action CombatStarted;
        public static event Action CombatEnded;
        public static event Action<string, float> PlayerCaptionRequested;
        public static event Action<string, float> UrgentPlayerCaptionRequested;
        public static event Action ScrapMiteTelegraphStarted;
        public static event Action<CombatThreatCue> CombatThreatCueRequested;

        public static void RaiseCollectibleAcquired(CollectibleDefinition definition)
        {
            CollectibleAcquired?.Invoke(definition);
        }

        public static void RaiseBuildCompleted(string inventionId)
        {
            BuildCompleted?.Invoke(inventionId);
        }

        public static void RaiseSpaceshipUnlocked(string spaceshipId)
        {
            if (!string.IsNullOrWhiteSpace(spaceshipId))
            {
                SpaceshipUnlocked?.Invoke(spaceshipId);
            }
        }

        /// <summary>
        /// Let an installed scene director own a boss ending. Returns false when
        /// no listener accepts it, so the boss can complete the level as fallback.
        /// </summary>
        public static bool RaiseBossDefeated(string bossId)
        {
            if (string.IsNullOrWhiteSpace(bossId))
            {
                return false;
            }

            var listeners = BossDefeated;
            if (listeners == null)
            {
                return false;
            }

            foreach (Func<string, bool> listener in listeners.GetInvocationList())
            {
                try
                {
                    if (listener(bossId))
                    {
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            return false;
        }

        public static void RaiseInventionUsed(string inventionId)
        {
            if (!string.IsNullOrWhiteSpace(inventionId))
            {
                InventionUsed?.Invoke(inventionId);
            }
        }

        public static void RaiseBuildRefused()
        {
            BuildRefused?.Invoke();
        }

        public static void RaiseLevelRestartRequested()
        {
            LevelRestartRequested?.Invoke();
        }

        public static void RaiseLevelCompleted()
        {
            LevelCompleted?.Invoke();
        }

        public static void RaiseGatewaySignalReceived()
        {
            GatewaySignalReceived?.Invoke();
        }

        public static void RaisePlayerRespawned()
        {
            PlayerRespawned?.Invoke();
        }

        public static void RaiseCheckpointReached(string checkpointId)
        {
            if (!string.IsNullOrWhiteSpace(checkpointId))
            {
                CheckpointReached?.Invoke(checkpointId);
            }
        }

        public static void RaiseSecretWonderClaimed(string wonderId)
        {
            SecretWonderClaimed?.Invoke(wonderId);
        }

        public static void RaiseObjectiveProgressed(string questId, int stepIndex, int progress)
        {
            ObjectiveProgressed?.Invoke(questId, stepIndex, progress);
        }

        public static void RaiseQuestCompleted(string questId)
        {
            QuestCompleted?.Invoke(questId);
        }

        public static void RaiseQuestBoardChanged()
        {
            QuestBoardChanged?.Invoke();
        }

        public static void RaiseCombatStarted()
        {
            CombatStarted?.Invoke();
        }

        public static void RaiseCombatEnded()
        {
            CombatEnded?.Invoke();
        }

        public static void RaiseScrapMiteTelegraphStarted()
        {
            ScrapMiteTelegraphStarted?.Invoke();
        }

        public static void RaiseCombatThreatCue(CombatThreatCue cue)
        {
            if (!string.IsNullOrWhiteSpace(cue.Message) && cue.Duration > 0f)
            {
                CombatThreatCueRequested?.Invoke(cue);
            }
        }

        public static void RaisePlayerCaptionRequested(string text, float duration = 1.1f)
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                PlayerCaptionRequested?.Invoke(text, duration);
            }
        }

        public static void RaiseUrgentPlayerCaptionRequested(string text, float duration = 1.1f)
        {
            if (!string.IsNullOrWhiteSpace(text)) UrgentPlayerCaptionRequested?.Invoke(text, duration);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            CollectibleAcquired = null;
            BuildCompleted = null;
            SpaceshipUnlocked = null;
            BossDefeated = null;
            InventionUsed = null;
            BuildRefused = null;
            LevelRestartRequested = null;
            LevelCompleted = null;
            GatewaySignalReceived = null;
            PlayerRespawned = null;
            CheckpointReached = null;
            SecretWonderClaimed = null;
            ObjectiveProgressed = null;
            QuestCompleted = null;
            QuestBoardChanged = null;
            CombatStarted = null;
            CombatEnded = null;
            PlayerCaptionRequested = null;
            UrgentPlayerCaptionRequested = null;
            ScrapMiteTelegraphStarted = null;
            CombatThreatCueRequested = null;
        }
    }
}
