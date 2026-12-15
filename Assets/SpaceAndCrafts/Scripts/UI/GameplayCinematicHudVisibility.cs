using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>
    /// Temporarily hides gameplay HUD canvases during a cinematic while leaving
    /// gameplay systems enabled and the pause menu available.
    /// </summary>
    public static class GameplayCinematicHudVisibility
    {
        private sealed class CanvasState
        {
            public Canvas canvas;
            public GraphicRaycaster raycaster;
            public bool canvasWasEnabled;
            public bool raycasterWasEnabled;
        }

        private static readonly List<CanvasState> GameplayCanvases = new();
        private static readonly HashSet<EntityId> ActiveCinematicOwners = new();
        private static GameplayPauseMenu _pauseMenu;

        public static bool IsHidden => ActiveCinematicOwners.Count > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            GameplayCanvases.Clear();
            ActiveCinematicOwners.Clear();
            _pauseMenu = null;
        }

        public static void RegisterGameplayCanvas(Canvas canvas)
        {
            if (canvas == null || canvas.gameObject.name == "UI_GameplayPauseMenu")
            {
                return;
            }

            for (var i = 0; i < GameplayCanvases.Count; i++)
            {
                if (GameplayCanvases[i].canvas == canvas)
                {
                    ApplyCanvasState(GameplayCanvases[i], IsHidden);
                    return;
                }
            }

            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var state = new CanvasState
            {
                canvas = canvas,
                raycaster = raycaster,
                canvasWasEnabled = canvas.enabled,
                raycasterWasEnabled = raycaster != null && raycaster.enabled
            };
            GameplayCanvases.Add(state);
            ApplyCanvasState(state, IsHidden);
        }

        public static void BeginCinematic(Object owner)
        {
            if (owner == null || !ActiveCinematicOwners.Add(owner.GetEntityId()))
            {
                return;
            }

            ApplyVisibility(true);
        }

        public static void EndCinematic(Object owner)
        {
            if (owner == null || !ActiveCinematicOwners.Remove(owner.GetEntityId()))
            {
                return;
            }

            if (!IsHidden)
            {
                ApplyVisibility(false);
            }
        }

        public static void RegisterPauseMenu(GameplayPauseMenu pauseMenu)
        {
            _pauseMenu = pauseMenu;
            if (_pauseMenu != null)
            {
                _pauseMenu.SetCinematicHudSuppressed(IsHidden);
            }
        }

        public static void UnregisterPauseMenu(GameplayPauseMenu pauseMenu)
        {
            if (_pauseMenu == pauseMenu)
            {
                _pauseMenu = null;
            }
        }

        private static void ApplyVisibility(bool hidden)
        {
            for (var i = GameplayCanvases.Count - 1; i >= 0; i--)
            {
                var state = GameplayCanvases[i];
                if (state == null || state.canvas == null)
                {
                    GameplayCanvases.RemoveAt(i);
                    continue;
                }

                ApplyCanvasState(state, hidden);
            }

            if (_pauseMenu != null)
            {
                _pauseMenu.SetCinematicHudSuppressed(hidden);
            }
        }

        private static void ApplyCanvasState(CanvasState state, bool hidden)
        {
            if (state == null || state.canvas == null)
            {
                return;
            }

            state.canvas.enabled = hidden ? false : state.canvasWasEnabled;
            if (state.raycaster != null)
            {
                state.raycaster.enabled = hidden ? false : state.raycasterWasEnabled;
            }
        }
    }
}
