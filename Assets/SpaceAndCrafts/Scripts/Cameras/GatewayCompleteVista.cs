using System.Collections;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Cameras
{
    /// <summary>Briefly stages Splat and the revealed gateways together after the boss.</summary>
    public sealed class GatewayCompleteVista : MonoBehaviour
    {
        private string _rescueCaption;
        private GUIStyle _rescueCaptionStyle;
        private GUIStyle _rescuePanelStyle;

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_rescueCaption)) return;
            if (_rescueCaptionStyle == null)
            {
                _rescueCaptionStyle = new GUIStyle(GUI.skin.label) {
                    alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Bold
                };
                _rescueCaptionStyle.normal.textColor = Color.white;
                _rescuePanelStyle = new GUIStyle(GUI.skin.box);
            }
            float scale = Mathf.Min(Screen.width / 900f, Screen.height / 560f);
            if (scale <= 0f) return;
            float width = Mathf.Min(Screen.width * .82f, 620f * scale);
            float height = 58f * scale;
            var rect = new Rect((Screen.width - width) * .5f, Screen.height * .83f, width, height);
            _rescueCaptionStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(22f * scale));
            GUI.Box(rect, GUIContent.none, _rescuePanelStyle);
            GUI.Label(rect, _rescueCaption, _rescueCaptionStyle);
        }
        [SerializeField] private PlatformingCameraRig cameraRig;
        [SerializeField] private Transform gatewayFocus;
        [SerializeField] private float holdSeconds = 8.0f;
        [SerializeField] private float transitionSeconds = 0.9f;
        [SerializeField] private float sideOffset = 4f;
        [SerializeField] private float backOffset = 5.5f;
        [SerializeField] private float heightOffset = 4f;
        [SerializeField, Range(0.3f, 0.7f)] private float targetBetweenPlayerAndGate = 0.42f;
        [SerializeField] private float vistaFieldOfView = 62f;

        private static readonly RaycastHit[] BlockingRaycastBuffer = new RaycastHit[32];
        private Camera _shotCamera;
        private Transform _cameraParent;
        private Vector3 _cameraLocalPosition;
        private Quaternion _cameraLocalRotation;
        private Vector3 _cameraLocalScale;
        private float _cameraFieldOfView;
        private bool _cameraRigWasEnabled;
        private bool _cameraRigStateSaved;
        private SplatMotor _splatMotor;
        private bool _motorWasEnabled;
        private bool _motorStateSaved;
        private Transform _rescuePlayer;
        private Transform _rescueKing;
        private Transform _rescueShip;
        private Transform _rescueKingActorRoot;
        private Quaternion _rescuePlayerOriginalRotation;
        private Quaternion _rescueKingOriginalLocalRotation;
        private bool _rescueActorRotationsSaved;
        private bool _cinematicHudLeaseActive;

        public bool RescueShotsCompleteForDiagnostics { get; private set; }
        public bool KingCloseupFacesSplatForDiagnostics { get; private set; }
        public bool SplatCloseupFacesKingForDiagnostics { get; private set; }
        public bool HeroShotSubjectsInSafeFrameForDiagnostics { get; private set; }
        public bool RewardShotSubjectsInSafeFrameForDiagnostics { get; private set; }
        public bool RoadPanoramaInSafeFrameForDiagnostics { get; private set; }
        public float HeroSplatVisualHeightForDiagnostics { get; private set; }
        public float HeroKingVisualHeightForDiagnostics { get; private set; }
        public float RewardSplatVisualHeightForDiagnostics { get; private set; }
        public float RewardKingVisualHeightForDiagnostics { get; private set; }
        public float RewardShipVisualHeightForDiagnostics { get; private set; }
        public bool SplatCloseupSafeForDiagnostics { get; private set; }
        public bool KingCloseupSafeForDiagnostics { get; private set; }
        public bool ShipRevealSafeForDiagnostics { get; private set; }

        private readonly struct ShotComposition
        {
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            public readonly Vector3 Target;
            public readonly float FieldOfView;

            public ShotComposition(Vector3 position, Vector3 target, float fieldOfView)
            {
                Position = position;
                Target = target;
                Rotation = Quaternion.LookRotation(target - position, Vector3.up);
                FieldOfView = fieldOfView;
            }
        }

        private struct ShotCandidate
        {
            public readonly ShotComposition Shot;
            public float FramingScore;

            public ShotCandidate(ShotComposition shot, float framingScore)
            {
                Shot = shot;
                FramingScore = framingScore;
            }
        }

        private void OnEnable()
        {
            GameEvents.LevelCompleted += HandleLevelCompleted;
        }

        private void OnDisable()
        {
            _rescueCaption = null;
            GameEvents.LevelCompleted -= HandleLevelCompleted;
            StopAllCoroutines();
            RestoreCinematicHud();
            RestoreShot();
        }

        public void Bind(PlatformingCameraRig rig, Transform focus)
        {
            cameraRig = rig;
            gatewayFocus = focus;
        }

        private void HandleLevelCompleted()
        {
            if (_shotCamera != null)
            {
                return;
            }

            var playerObject = GameObject.FindGameObjectWithTag("Player");
            var camera = Camera.main;
            if (playerObject == null || camera == null)
            {
                return;
            }

            var player = playerObject.transform;
            var gatewayBounds = GetGatewayBounds();
            var towardGate = gatewayBounds.center - player.position;
            towardGate.y = 0f;
            if (towardGate.sqrMagnitude < 0.01f)
            {
                towardGate = player.forward;
                towardGate.y = 0f;
            }

            var forward = towardGate.normalized;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var shotPosition = player.position + right * sideOffset
                - forward * backOffset + Vector3.up * heightOffset;
            var playerFocus = player.position + Vector3.up * 1.15f;
            var shotTarget = Vector3.Lerp(playerFocus, gatewayBounds.center, targetBetweenPlayerAndGate);
            var shotRotation = Quaternion.LookRotation(shotTarget - shotPosition, Vector3.up);
            var ending = FindAnyObjectByType<RainbowKingdomEndingDirector>();
            var splatShot = default(ShotComposition);
            var kingShot = default(ShotComposition);
            var rewardShot = default(ShotComposition);
            var shipRevealShot = default(ShotComposition);
            var panoramaShot = default(ShotComposition);
            var revealRoadBounds = default(Bounds);
            var hasRescueShots = ending != null
                && ending.KingRootForCamera != null && ending.KingRootForCamera.gameObject.activeInHierarchy
                && ending.KingVisualRootForCamera != null && ending.KingVisualRootForCamera.gameObject.activeInHierarchy
                && ending.ShipRootForCamera != null && ending.ShipRootForCamera.gameObject.activeInHierarchy
                && TryBuildRescueShots(playerObject, ending, gatewayBounds,
                    out splatShot, out kingShot, out rewardShot, out shipRevealShot,
                    out panoramaShot, out revealRoadBounds);
            RescueShotsCompleteForDiagnostics = false;
            KingCloseupFacesSplatForDiagnostics = false;
            SplatCloseupFacesKingForDiagnostics = false;
            HeroShotSubjectsInSafeFrameForDiagnostics = false;
            RewardShotSubjectsInSafeFrameForDiagnostics = false;
            RoadPanoramaInSafeFrameForDiagnostics = false;
            SplatCloseupSafeForDiagnostics = false;
            KingCloseupSafeForDiagnostics = false;
            ShipRevealSafeForDiagnostics = false;
            RewardSplatVisualHeightForDiagnostics = 0f;
            RewardKingVisualHeightForDiagnostics = 0f;
            RewardShipVisualHeightForDiagnostics = 0f;
            if (hasRescueShots)
            {
                _rescuePlayer = player;
                _rescueKing = ending.KingVisualRootForCamera;
                _rescueKingActorRoot = ending.KingRootForCamera;
                _rescueShip = ending.ShipRootForCamera;
                _rescuePlayerOriginalRotation = player.rotation;
                _rescueKingOriginalLocalRotation = _rescueKingActorRoot.localRotation;
                _rescueActorRotationsSaved = true;
            }

            _shotCamera = camera;
            _cameraParent = camera.transform.parent;
            _cameraLocalPosition = camera.transform.localPosition;
            _cameraLocalRotation = camera.transform.localRotation;
            _cameraLocalScale = camera.transform.localScale;
            _cameraFieldOfView = camera.fieldOfView;
            if (cameraRig != null)
            {
                _cameraRigWasEnabled = cameraRig.enabled;
                _cameraRigStateSaved = true;
                cameraRig.enabled = false;
            }

            _splatMotor = playerObject.GetComponent<SplatMotor>();
            if (_splatMotor != null)
            {
                _motorWasEnabled = _splatMotor.enabled;
                _motorStateSaved = true;
                _splatMotor.enabled = false;
            }

            camera.transform.SetParent(null, true);
            Debug.Log($"[Space & Crafts] Gateway victory shot: player={player.position:F2}, gatewayBoundsCenter={gatewayBounds.center:F2}, gatewayBoundsSize={gatewayBounds.size:F2}, cameraFrom={camera.transform.position:F2}, cameraTo={shotPosition:F2}, target={shotTarget:F2}.");
            if (hasRescueShots)
            {
                Debug.Log($"[ArrivalRescueVista] splat={splatShot.Position:F2}->{splatShot.Target:F2}; king={kingShot.Position:F2}->{kingShot.Target:F2}; duo={rewardShot.Position:F2}->{rewardShot.Target:F2}; ship={shipRevealShot.Position:F2}->{shipRevealShot.Target:F2}; panorama={panoramaShot.Position:F2}->{panoramaShot.Target:F2}; roads={revealRoadBounds.center:F2}/{revealRoadBounds.size:F2}.");
                SuppressCinematicHud();
                StartCoroutine(PlayRescueShots(splatShot, kingShot, rewardShot, shipRevealShot,
                    panoramaShot, revealRoadBounds));
            }
            else
            {
                StartCoroutine(PlayShot(shotPosition, shotRotation, shotTarget));
            }
        }

        private static bool TryBuildRescueShots(GameObject playerObject, RainbowKingdomEndingDirector ending,
            Bounds gatewayBounds, out ShotComposition splatShot, out ShotComposition kingShot,
            out ShotComposition rewardShot, out ShotComposition shipRevealShot,
            out ShotComposition panoramaShot, out Bounds revealRoadBounds)
        {
            splatShot = default;
            kingShot = default;
            rewardShot = default;
            shipRevealShot = default;
            panoramaShot = default;
            revealRoadBounds = gatewayBounds;
            var king = ending.KingVisualRootForCamera;
            var ship = ending.ShipRootForCamera;
            if (playerObject == null || king == null || ship == null
                || !king.gameObject.activeInHierarchy || !ship.gameObject.activeInHierarchy)
                return false;

            var playerBounds = GetPlayerBounds(playerObject);
            var playerVisualBounds = GetActiveRendererBounds(playerObject.transform);
            if (playerVisualBounds.size.sqrMagnitude < 0.001f)
                playerVisualBounds = playerBounds;
            var kingBounds = GetActiveRendererBounds(king);
            var shipBounds = GetActiveRendererBounds(ship);
            if (shipBounds.size.sqrMagnitude < 0.001f) return false;
            revealRoadBounds = GetRevealedRoadBounds(gatewayBounds);

            var cameraSideAwayFromShip = playerVisualBounds.center - shipBounds.center;
            cameraSideAwayFromShip.y = 0f;
            if (cameraSideAwayFromShip.sqrMagnitude < 0.01f)
                cameraSideAwayFromShip = -playerObject.transform.forward;

            // These are authored story beats, not a forced group portrait:
            // keep each subject large enough to read even when the player and
            // rescued King are on opposite sides of the plaza.
            splatShot = BuildPortraitShot(playerObject.transform, playerVisualBounds, playerBounds,
                3.2f, 46f, 1.35f, new[] { playerObject.transform }, cameraSideAwayFromShip,
                unrestrictedOrbit: true);
            kingShot = BuildPortraitShot(king, kingBounds, kingBounds,
                3.6f, 48f, 1.45f, new[] { king }, cameraSideAwayFromShip,
                unrestrictedOrbit: true);
            // Give the three rescue subjects their own tight reward portrait.
            // The roads receive a distinct panorama beat so they no longer
            // force the characters to shrink in the same composition.
            rewardShot = BuildRescueRewardShot(playerObject.transform, playerVisualBounds,
                playerBounds, king, kingBounds, ship, shipBounds);
            shipRevealShot = BuildShipRevealShot(playerVisualBounds, kingBounds, ship, shipBounds);
            panoramaShot = BuildRoadPanoramaShot(playerVisualBounds, kingBounds, shipBounds,
                revealRoadBounds, new[] { playerObject.transform, king.root, ship.root });
            return true;
        }

        private static ShotComposition BuildRescueRewardShot(Transform player, Bounds playerVisualBounds,
            Bounds playerSafetyBounds, Transform king, Bounds kingBounds, Transform ship, Bounds shipBounds)
        {
            // Compose around the two story characters. The scoutship is a
            // backdrop and reward cue, not a third equal-weight portrait: its
            // broad bounds previously pulled the camera away until the King
            // and Splat read as tiny figures. Place the lens on the side
            // opposite the ship so the reward sits behind the pair.
            // The ship is visibly larger than either character in the current
            // art. Do not score its full bounds as an equal portrait subject:
            // that was rewarding a ship-dominant frame. The ship remains in
            // the world behind the pair and gets its own reveal check later.
            var visualSubjects = new[] { playerVisualBounds, kingBounds };
            var safetySubjects = new[] { playerSafetyBounds, kingBounds };
            var groupBounds = playerVisualBounds;
            groupBounds.Encapsulate(kingBounds);

            var forward = shipBounds.center - groupBounds.center;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = player.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            var ignoredRoots = new[] { player, king.root, ship.root };
            var preferredDistance = Mathf.Max(5.6f, groupBounds.extents.magnitude * 1.1f);
            var preferredHeight = Mathf.Max(1.35f, groupBounds.extents.y * 0.4f);
            var cameraSideAwayFromShip = groupBounds.center - shipBounds.center;
            cameraSideAwayFromShip.y = 0f;
            return FindBestSubjectShot(visualSubjects, safetySubjects, groupBounds, forward,
                preferredDistance, 0.35f, preferredHeight, 46f, ignoredRoots, cameraSideAwayFromShip,
                unrestrictedOrbit: true, avoidSideClutter: true,
                readabilitySubjects: new[] { playerVisualBounds, kingBounds },
                minimumReadableHeight: 0.29f);
        }

        private static ShotComposition BuildRoadPanoramaShot(Bounds playerBounds, Bounds kingBounds,
            Bounds shipBounds, Bounds roadsBounds, Transform[] ignoredRoots)
        {
            var characterCenter = (playerBounds.center + kingBounds.center + shipBounds.center) / 3f;
            var forward = roadsBounds.center - characterCenter;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            var preferredDistance = Mathf.Max(14f, roadsBounds.extents.magnitude * 1.8f);
            var preferredHeight = Mathf.Max(4.5f, roadsBounds.extents.y + 2f);
            return FindBestSubjectShot(new[] { roadsBounds }, new[] { roadsBounds }, roadsBounds,
                forward, preferredDistance, 0.36f, preferredHeight, 56f, ignoredRoots, Vector3.zero,
                unrestrictedOrbit: true);
        }

        private static ShotComposition BuildShipRevealShot(Bounds playerBounds, Bounds kingBounds,
            Transform ship, Bounds shipBounds)
        {
            var characterCenter = (playerBounds.center + kingBounds.center) * 0.5f;
            var towardCharacters = characterCenter - shipBounds.center;
            towardCharacters.y = 0f;
            if (towardCharacters.sqrMagnitude < 0.01f)
                towardCharacters = -ship.forward;
            towardCharacters.Normalize();
            var towardShip = -towardCharacters;
            var preferredDistance = Mathf.Max(8f, shipBounds.extents.magnitude * 1.4f);
            var preferredHeight = Mathf.Max(2.1f, shipBounds.extents.y * 0.35f);
            return FindBestSubjectShot(new[] { shipBounds }, new[] { shipBounds }, shipBounds,
                towardShip, preferredDistance, 0.3f, preferredHeight, 50f,
                new[] { ship.root }, towardCharacters, unrestrictedOrbit: true,
                readabilitySubjects: new[] { shipBounds }, minimumReadableHeight: 0.3f);
        }

        private static Bounds GetRevealedRoadBounds(Bounds gatewayBounds)
        {
            // The roads extend hundreds of metres toward distant kingdoms.
            // Frame only the first 7.5 world metres of each road, measured
            // from whichever endpoint is nearest the gateways, so the fan is
            // visible without forcing the King and ship into tiny silhouettes.
            var routeRoot = GameObject.Find("ART_AwakenedRainbowRoutes");
            var lines = routeRoot != null ? routeRoot.GetComponentsInChildren<LineRenderer>() : null;
            var found = false;
            var bounds = gatewayBounds;
            var maximumLineWidth = 0f;
            const float roadLeadDistance = 7.5f;
            if (lines == null) return bounds;

            foreach (var line in lines)
            {
                if (line == null || !line.enabled || line.positionCount < 2
                    || !line.gameObject.activeInHierarchy)
                    continue;

                var firstPoint = GetWorldLinePosition(line, 0);
                var lastPoint = GetWorldLinePosition(line, line.positionCount - 1);
                var forward = (gatewayBounds.ClosestPoint(firstPoint) - firstPoint).sqrMagnitude
                    <= (gatewayBounds.ClosestPoint(lastPoint) - lastPoint).sqrMagnitude;
                var direction = forward ? 1 : -1;
                var index = forward ? 0 : line.positionCount - 1;
                var point = GetWorldLinePosition(line, index);
                bounds.Encapsulate(point);
                found = true;
                var travelled = 0f;
                while (travelled < roadLeadDistance)
                {
                    var nextIndex = index + direction;
                    if (nextIndex < 0 || nextIndex >= line.positionCount) break;
                    var nextPoint = GetWorldLinePosition(line, nextIndex);
                    var segmentLength = Vector3.Distance(point, nextPoint);
                    var remaining = roadLeadDistance - travelled;
                    if (segmentLength > remaining && segmentLength > 0.0001f)
                    {
                        bounds.Encapsulate(Vector3.Lerp(point, nextPoint, remaining / segmentLength));
                        break;
                    }

                    bounds.Encapsulate(nextPoint);
                    travelled += segmentLength;
                    point = nextPoint;
                    index = nextIndex;
                }
                maximumLineWidth = Mathf.Max(maximumLineWidth, line.startWidth, line.endWidth);
            }

            if (found) bounds.Expand(maximumLineWidth);
            return found ? bounds : gatewayBounds;
        }

        private static Vector3 GetWorldLinePosition(LineRenderer line, int index)
        {
            var point = line.GetPosition(index);
            return line.useWorldSpace ? point : line.transform.TransformPoint(point);
        }

        private static ShotComposition BuildPortraitShot(Transform subject, Bounds visualBounds,
            Bounds safetyBounds, float distance, float fieldOfView, float height,
            Transform[] ignoredRoots, Vector3 preferredCameraSide, bool unrestrictedOrbit = false)
        {
            var forward = subject.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            return FindBestSubjectShot(new[] { visualBounds }, new[] { safetyBounds }, visualBounds,
                forward, distance, unrestrictedOrbit ? 0.95f : 0.52f, height,
                fieldOfView, ignoredRoots, preferredCameraSide.sqrMagnitude > 0.001f
                    ? preferredCameraSide : unrestrictedOrbit ? Vector3.zero : forward,
                unrestrictedOrbit,
                avoidSideClutter: unrestrictedOrbit,
                readabilitySubjects: unrestrictedOrbit ? new[] { visualBounds } : null,
                minimumReadableHeight: unrestrictedOrbit ? 0.30f : 0f);
        }

        private static ShotComposition FindBestSubjectShot(Bounds[] visualSubjects, Bounds[] safetySubjects,
            Bounds groupBounds,
            Vector3 forward, float preferredDistance, float sideRatio, float preferredHeight,
            float fieldOfView, Transform[] ignoredRoots, Vector3 preferredCameraSide,
            bool unrestrictedOrbit = false, bool avoidSideClutter = false,
            Bounds[] readabilitySubjects = null, float minimumReadableHeight = 0f)
        {
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            // Prefer an intimate rescue portrait. The old wide range let a safe
            // but distant camera win, reducing Splat and the King to tiny figures.
            var distanceScales = unrestrictedOrbit
                ? new[] { 0.8f, 1.2f, 1.8f, 2.4f }
                : new[] { 0.55f, 0.7f, 0.85f, 1f, 1.2f, 1.45f };
            // Search a broad orbit for the ship, but keep character portraits
            // in the front hemisphere so Splat's face reads to the camera.
            var depthSides = unrestrictedOrbit
                ? new[] { -1f, 0f, 1f }
                : new[] { 0f, 0.5f, 1f };
            var sideScales = new[] { -1f, 0f, 1f };
            var heightOffsets = unrestrictedOrbit ? new[] { -0.3f, 0.5f } : new[] { -0.45f, 0f, 0.55f };
            var aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
            var allCandidates = new System.Collections.Generic.List<ShotCandidate>();
            var safeCandidates = new System.Collections.Generic.List<ShotCandidate>();
            var lineOfSightCandidates = new System.Collections.Generic.List<ShotCandidate>();
            var visualOccluders = GetCameraOccluders();

            foreach (var distanceScale in distanceScales)
            foreach (var depthSide in depthSides)
            foreach (var sideScale in sideScales)
            foreach (var heightOffset in heightOffsets)
            {
                var distance = preferredDistance * distanceScale;
                var position = groupBounds.center + forward * (distance * depthSide)
                    + right * (distance * sideRatio * sideScale)
                    + Vector3.up * (preferredHeight + heightOffset);
                // Keep hero shots in front of the character instead of
                // selecting a safe but back-facing composition.
                if (preferredCameraSide.sqrMagnitude > 0.001f
                    && Vector3.Dot(position - groupBounds.center, preferredCameraSide) < -0.01f)
                    continue;
                var shot = new ShotComposition(position, groupBounds.center + Vector3.up * 0.08f, fieldOfView);
                var framingScore = ScoreSubjectShot(shot, visualSubjects, preferredDistance, aspect, ignoredRoots);
                if (avoidSideClutter)
                    framingScore += ScoreForegroundSideClutter(shot, groupBounds, ignoredRoots, visualOccluders, aspect);
                if (readabilitySubjects != null && minimumReadableHeight > 0f)
                {
                    foreach (var subject in readabilitySubjects)
                        framingScore += ScoreMinimumViewportHeight(shot, subject,
                            minimumReadableHeight, aspect);
                    framingScore += ScoreSubjectSeparation(shot, readabilitySubjects, aspect);
                }
                var candidate = new ShotCandidate(shot, framingScore);
                allCandidates.Add(candidate);
                // The collider is a safety envelope, not the rendered framing
                // source. Require both so a technically safe collider cannot
                // hide clipped mesh bounds behind the victory-camera label.
                if (SubjectsInsideSafeViewport(shot, safetySubjects, aspect, 0.08f)
                    && SubjectsInsideSafeViewport(shot, visualSubjects, aspect, 0.06f))
                {
                    safeCandidates.Add(candidate);
                    if (HasClearPhysicsLineOfSight(shot, visualSubjects, ignoredRoots))
                        lineOfSightCandidates.Add(candidate);
                }
            }

            var candidatesToScore = lineOfSightCandidates.Count > 0 ? lineOfSightCandidates
                : safeCandidates.Count > 0 ? safeCandidates : allCandidates;
            candidatesToScore.Sort((left, right) => left.FramingScore.CompareTo(right.FramingScore));
            var visualCandidates = candidatesToScore.Count;
            for (var i = 0; i < visualCandidates; i++)
            {
                var candidate = candidatesToScore[i];
                candidate.FramingScore += ScoreVisualOcclusion(candidate.Shot, visualSubjects,
                    ignoredRoots, visualOccluders);
                candidatesToScore[i] = candidate;
            }
            candidatesToScore.Sort((left, right) => left.FramingScore.CompareTo(right.FramingScore));
            var selected = candidatesToScore[0];
            var bestShot = selected.Shot;
            var bestScore = selected.FramingScore;
            if (safeCandidates.Count == 0 || lineOfSightCandidates.Count == 0)
            {
                Debug.LogWarning($"[ArrivalRescueVista] Rescue shot fallback: safeFrameCandidates={safeCandidates.Count}, unobstructedCandidates={lineOfSightCandidates.Count}.");
            }
            Debug.Log($"[ArrivalRescueVista] selected camera={bestShot.Position:F2}, fov={fieldOfView:F1}, framingScore={bestScore:F1}, safeFrame={safeCandidates.Count > 0}, unobstructed={lineOfSightCandidates.Count > 0}.");
            return bestShot;
        }

        // Both characters can be inside the safe frame while one hides the other.
        // Prefer a portrait angle that separates their projected silhouettes.
        private static float ScoreSubjectSeparation(ShotComposition shot, Bounds[] subjects, float aspect)
        {
            if (subjects == null || subjects.Length < 2) return 0f;
            float halfHeight = Mathf.Tan(shot.FieldOfView * Mathf.Deg2Rad * 0.5f);
            float penalty = 0f;
            for (int i = 0; i < subjects.Length; i++)
            for (int j = i + 1; j < subjects.Length; j++)
            {
                if (!TryProjectBounds(shot, subjects[i], halfHeight, aspect, out var a)
                    || !TryProjectBounds(shot, subjects[j], halfHeight, aspect, out var b))
                {
                    penalty += 10000f;
                    continue;
                }
                float width = Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin));
                float height = Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
                float smallerArea = Mathf.Max(0.0001f, Mathf.Min(a.width * a.height, b.width * b.height));
                penalty += 900f * width * height / smallerArea;
            }
            return penalty;
        }

        private static bool TryProjectBounds(ShotComposition shot, Bounds bounds, float halfHeight,
            float aspect, out Rect rect)
        {
            float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                var point = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                var viewport = ProjectToViewport(shot, point, halfHeight, aspect);
                if (viewport.z <= 0.01f) { rect = default; return false; }
                minX = Mathf.Min(minX, viewport.x); maxX = Mathf.Max(maxX, viewport.x);
                minY = Mathf.Min(minY, viewport.y); maxY = Mathf.Max(maxY, viewport.y);
            }
            rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        private static float ScoreMinimumViewportHeight(ShotComposition shot, Bounds subject,
            float minimumHeight, float aspect)
        {
            var halfHeightScale = Mathf.Tan(shot.FieldOfView * Mathf.Deg2Rad * 0.5f);
            var minY = float.PositiveInfinity;
            var maxY = float.NegativeInfinity;
            for (var corner = 0; corner < 8; corner++)
            {
                var point = new Vector3(
                    (corner & 1) == 0 ? subject.min.x : subject.max.x,
                    (corner & 2) == 0 ? subject.min.y : subject.max.y,
                    (corner & 4) == 0 ? subject.min.z : subject.max.z);
                var viewport = ProjectToViewport(shot, point, halfHeightScale, aspect);
                if (viewport.z <= 0.01f) return 10000f;
                minY = Mathf.Min(minY, viewport.y);
                maxY = Mathf.Max(maxY, viewport.y);
            }

            var projectedHeight = maxY - minY;
            if (projectedHeight >= minimumHeight) return 0f;
            return 500f + (minimumHeight - projectedHeight) * 2200f;
        }

        private static float ScoreForegroundSideClutter(ShotComposition shot, Bounds groupBounds,
            Transform[] ignoredRoots, Renderer[] renderers, float aspect)
        {
            const float edgeBand = 0.11f;
            const float minimumProjectedHeight = 0.36f;
            const float minimumProjectedWidth = 0.025f;
            var halfHeightScale = Mathf.Tan(shot.FieldOfView * Mathf.Deg2Rad * 0.5f);
            var groupDistance = Vector3.Distance(shot.Position, groupBounds.center);
            var clutterCount = 0;
            foreach (var renderer in renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;
                var ignored = false;
                foreach (var root in ignoredRoots)
                {
                    if (root != null && (renderer.transform == root || renderer.transform.IsChildOf(root)))
                    {
                        ignored = true;
                        break;
                    }
                }
                if (ignored) continue;

                var size = renderer.bounds.size;
                if (size.y < 1.8f || size.y < Mathf.Max(size.x, size.z) * 1.15f
                    || Vector3.Distance(shot.Position, renderer.bounds.center) >= groupDistance - 0.5f)
                    continue;

                var minX = float.PositiveInfinity;
                var maxX = float.NegativeInfinity;
                var minY = float.PositiveInfinity;
                var maxY = float.NegativeInfinity;
                var allInFront = true;
                for (var corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? renderer.bounds.min.x : renderer.bounds.max.x,
                        (corner & 2) == 0 ? renderer.bounds.min.y : renderer.bounds.max.y,
                        (corner & 4) == 0 ? renderer.bounds.min.z : renderer.bounds.max.z);
                    var viewport = ProjectToViewport(shot, point, halfHeightScale, aspect);
                    if (viewport.z <= 0.01f)
                    {
                        allInFront = false;
                        break;
                    }
                    minX = Mathf.Min(minX, viewport.x);
                    maxX = Mathf.Max(maxX, viewport.x);
                    minY = Mathf.Min(minY, viewport.y);
                    maxY = Mathf.Max(maxY, viewport.y);
                }

                if (!allInFront || maxY - minY < minimumProjectedHeight
                    || maxX - minX < minimumProjectedWidth)
                    continue;
                var crowdsLeft = minX < edgeBand && maxX > 0f;
                var crowdsRight = maxX > 1f - edgeBand && minX < 1f;
                if (crowdsLeft || crowdsRight) clutterCount++;
            }

            return Mathf.Min(clutterCount, 6) * 55f;
        }

        private static Renderer[] GetCameraOccluders()
        {
            var all = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            var result = new System.Collections.Generic.List<Renderer>(all.Length);
            foreach (var renderer in all)
            {
                if (renderer == null || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer
                    || renderer is SpriteRenderer)) continue;
                var size = renderer.bounds.size;
                // AABB rays are not useful for sky-sized terrain slabs or
                // ring-shaped plaza meshes with large empty interiors.
                if (Mathf.Max(size.x, size.z) > 40f || size.x * size.z > 220f
                    || (size.x > 8f && size.y > 5f && size.z > 4f)) continue;
                result.Add(renderer);
            }
            return result.ToArray();
        }

        private static bool HasClearPhysicsLineOfSight(ShotComposition shot, Bounds[] subjects,
            Transform[] ignoredRoots)
        {
            foreach (var subject in subjects)
            {
                var center = subject.center + Vector3.up * (subject.extents.y * 0.35f);
                var upper = subject.center + Vector3.up * (subject.extents.y * 0.72f);
                if (CountBlockingHits(shot.Position, center, ignoredRoots) > 0
                    || CountBlockingHits(shot.Position, upper, ignoredRoots) > 0)
                    return false;
            }
            return true;
        }

        private static bool SubjectsInsideSafeViewport(ShotComposition shot, Bounds[] subjects, float aspect, float margin)
        {
            var halfHeightScale = Mathf.Tan(shot.FieldOfView * Mathf.Deg2Rad * 0.5f);
            foreach (var subject in subjects)
            for (var corner = 0; corner < 8; corner++)
            {
                var point = new Vector3(
                    (corner & 1) == 0 ? subject.min.x : subject.max.x,
                    (corner & 2) == 0 ? subject.min.y : subject.max.y,
                    (corner & 4) == 0 ? subject.min.z : subject.max.z);
                var viewport = ProjectToViewport(shot, point, halfHeightScale, aspect);
                if (viewport.z <= 0.01f || viewport.x < margin || viewport.x > 1f - margin
                    || viewport.y < margin || viewport.y > 1f - margin)
                    return false;
            }
            return true;
        }

        private static float ScoreSubjectShot(ShotComposition shot, Bounds[] subjects,
            float preferredDistance, float aspect, Transform[] ignoredRoots)
        {
            var score = Vector3.Distance(shot.Position, shot.Target) * 0.2f
                + Mathf.Abs(Vector3.Distance(shot.Position, shot.Target) - preferredDistance) * 0.25f;
            var halfHeightScale = Mathf.Tan(shot.FieldOfView * Mathf.Deg2Rad * 0.5f);

            foreach (var subject in subjects)
            {
                // A safe viewport alone can still select a camera behind a wall
                // or inside the oversized Arrival gatehouse. Penalize solid
                // blockers between the lens and each character before scoring
                // scale so a clear, readable composition wins.
                var center = subject.center + Vector3.up * (subject.extents.y * 0.35f);
                var upper = subject.center + Vector3.up * (subject.extents.y * 0.72f);
                score += Mathf.Min(1, CountBlockingHits(shot.Position, center, ignoredRoots)) * 240f;
                score += Mathf.Min(1, CountBlockingHits(shot.Position, upper, ignoredRoots)) * 160f;
                var projectedMinY = float.PositiveInfinity;
                var projectedMaxY = float.NegativeInfinity;
                for (var corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? subject.min.x : subject.max.x,
                        (corner & 2) == 0 ? subject.min.y : subject.max.y,
                        (corner & 4) == 0 ? subject.min.z : subject.max.z);
                    var viewport = ProjectToViewport(shot, point, halfHeightScale, aspect);
                    projectedMinY = Mathf.Min(projectedMinY, viewport.y);
                    projectedMaxY = Mathf.Max(projectedMaxY, viewport.y);
                    score += ViewportMarginPenalty(viewport);
                }

                var subjectHeight = projectedMaxY - projectedMinY;
                const float desiredSubjectHeight = 0.22f;
                if (subjectHeight < desiredSubjectHeight)
                    score += (desiredSubjectHeight - subjectHeight) * 700f;
                const float maximumPortraitHeight = 0.46f;
                if (subjectHeight > maximumPortraitHeight)
                    score += (subjectHeight - maximumPortraitHeight) * 300f;

            }

            return score;
        }

        private static float ScoreVisualOcclusion(ShotComposition shot, Bounds[] subjects,
            Transform[] ignoredRoots, Renderer[] renderers)
        {
            var blockedSamples = 0;
            var cameraRight = shot.Rotation * Vector3.right;
            foreach (var subject in subjects)
            {
                // Center and head rays can both be clear while a gatehouse post
                // still hides most of the character's body. Sample the visible
                // silhouette across its width and height so the orbit search
                // prefers genuinely open views, not just an unobstructed face.
                var sideRadius = Mathf.Max(0.12f,
                    Mathf.Min(Mathf.Max(subject.extents.x, subject.extents.z) * 0.7f,
                        subject.extents.magnitude * 0.45f));
                var lower = subject.center + Vector3.up * (subject.extents.y * 0.16f);
                var middle = subject.center + Vector3.up * (subject.extents.y * 0.48f);
                var upper = subject.center + Vector3.up * (subject.extents.y * 0.82f);
                var samples = new[]
                {
                    lower, middle, upper,
                    lower - cameraRight * sideRadius, lower + cameraRight * sideRadius,
                    middle - cameraRight * sideRadius, middle + cameraRight * sideRadius,
                    upper - cameraRight * sideRadius, upper + cameraRight * sideRadius
                };
                foreach (var sample in samples)
                    blockedSamples += CountVisualBlockers(shot.Position, sample, ignoredRoots, renderers);
            }
            return blockedSamples * 115f;
        }

        private static int CountVisualBlockers(Vector3 origin, Vector3 target,
            Transform[] ignoredRoots, Renderer[] renderers)
        {
            var direction = target - origin;
            var distance = direction.magnitude;
            if (distance < 0.01f) return 0;
            var ray = new Ray(origin, direction / distance);
            var blockers = 0;
            foreach (var renderer in renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;
                var ignored = false;
                foreach (var root in ignoredRoots)
                {
                    if (root != null && (renderer.transform == root || renderer.transform.IsChildOf(root)))
                    {
                        ignored = true;
                        break;
                    }
                }
                if (ignored || !renderer.bounds.IntersectRay(ray, out var entryDistance)) continue;
                if (entryDistance >= distance - 0.25f) continue;
                return 1;
            }
            return blockers;
        }

        private static Vector3 ProjectToViewport(ShotComposition shot, Vector3 point,
            float halfHeightScale, float aspect)
        {
            var cameraLocal = Quaternion.Inverse(shot.Rotation) * (point - shot.Position);
            if (cameraLocal.z <= 0.01f)
                return new Vector3(0.5f, 0.5f, cameraLocal.z);
            var halfHeight = cameraLocal.z * halfHeightScale;
            var halfWidth = halfHeight * Mathf.Max(0.1f, aspect);
            return new Vector3(0.5f + cameraLocal.x / (2f * halfWidth),
                0.5f + cameraLocal.y / (2f * halfHeight), cameraLocal.z);
        }

        private static float ViewportMarginPenalty(Vector3 viewport)
        {
            if (viewport.z <= 0.01f) return 120f;
            const float margin = 0.065f;
            var horizontal = Mathf.Max(0f, margin - viewport.x, viewport.x - (1f - margin));
            var vertical = Mathf.Max(0f, margin - viewport.y, viewport.y - (1f - margin));
            return (horizontal + vertical) * 180f;
        }

        private static Bounds GetPlayerBounds(GameObject playerObject)
        {
            var controller = playerObject.GetComponent<CharacterController>();
            if (controller == null)
                return new Bounds(playerObject.transform.position + Vector3.up, Vector3.one * 0.8f);
            // CharacterController.bounds is already in world space and includes
            // the root's non-unit scale. Raw height/radius made 0.6x Splat look
            // 1.67x larger to the framing search than the collider really is.
            return controller.bounds;
        }

        private static Bounds GetActiveRendererBounds(Transform root)
        {
            var found = false;
            var bounds = default(Bounds);
            EncapsulateActiveRenderers(root, ref bounds, ref found);
            return found ? bounds : new Bounds(root.position, Vector3.zero);
        }

        private static void EncapsulateActiveRenderers(Transform root, ref Bounds bounds)
        {
            var found = bounds.size.sqrMagnitude > 0.001f;
            EncapsulateActiveRenderers(root, ref bounds, ref found);
        }

        private static void EncapsulateActiveRenderers(Transform root, ref Bounds bounds, ref bool found)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                // ParticleSystemRenderer bounds can expand to tens of metres
                // around the actor (for example Splat's water drops), which
                // are effect volumes rather than character size. Keep the
                // framing envelope tied to rendered mesh art.
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)
                    && !(renderer is SpriteRenderer)) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
        }

        private static Vector3 FindClearSidePosition(Vector3 center, Vector3 forward, float distance,
            float sideRatio, float height, params Transform[] ignoredRoots)
        {
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var first = center - forward * distance - right * (distance * sideRatio) + Vector3.up * height;
            var second = center - forward * distance + right * (distance * sideRatio) + Vector3.up * height;
            var firstBlockers = CountBlockingHits(first, center + Vector3.up * 0.35f, ignoredRoots);
            var secondBlockers = CountBlockingHits(second, center + Vector3.up * 0.35f, ignoredRoots);
            return firstBlockers <= secondBlockers ? first : second;
        }

        private static int CountBlockingHits(Vector3 origin, Vector3 target, Transform[] ignoredRoots)
        {
            var direction = target - origin;
            var distance = direction.magnitude;
            if (distance < 0.01f) return 0;
            var hits = Physics.RaycastNonAlloc(origin, direction / distance, BlockingRaycastBuffer, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var blockers = 0;
            for (var i = 0; i < hits; i++)
            {
                var hit = BlockingRaycastBuffer[i];
                if (hit.collider == null) continue;
                var ignored = false;
                foreach (var root in ignoredRoots)
                {
                    if (root != null && (hit.collider.transform == root || hit.collider.transform.IsChildOf(root)))
                    {
                        ignored = true;
                        break;
                    }
                }
                if (!ignored) blockers++;
            }
            return blockers;
        }

        private Bounds GetGatewayBounds()
        {
            var presenter = FindAnyObjectByType<GatewayRevealPresenter>();
            if (presenter != null && presenter.TryGetGatewayBounds(out var bounds))
            {
                return bounds;
            }

            // ArrivalMeshyPathDress can instantiate these portals before or
            // without a serialized reveal presenter. Resolve the live landmarks
            // by their stable runtime names so the shot still frames real art.
            var found = false;
            var liveBounds = default(Bounds);
            for (var i = 0; i < 3; i++)
            {
                var gateway = GameObject.Find($"ART_DistantMeshyGateway_{i}");
                if (gateway == null)
                {
                    continue;
                }

                var renderers = gateway.GetComponentsInChildren<Renderer>(true);
                foreach (var renderer in renderers)
                {
                    if (renderer == null)
                    {
                        continue;
                    }

                    if (!found)
                    {
                        liveBounds = renderer.bounds;
                        found = true;
                    }
                    else
                    {
                        liveBounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            if (found)
            {
                Debug.Log($"[Space & Crafts] Victory shot resolved live gateway bounds: center={liveBounds.center:F2}, size={liveBounds.size:F2}.");
                return liveBounds;
            }

            return new Bounds(gatewayFocus != null ? gatewayFocus.position : Vector3.zero, Vector3.one * 4f);
        }

        private IEnumerator PlayRescueShots(ShotComposition splatShot, ShotComposition kingShot,
            ShotComposition rewardShot, ShotComposition shipRevealShot,
            ShotComposition panoramaShot, Bounds revealRoadBounds)
        {
            var transition = Mathf.Max(0.1f, transitionSeconds);
            const int beatCount = 5;
            var beatHold = Mathf.Max(0.9f, (holdSeconds - transition * beatCount) / beatCount);
            yield return BlendToShot(splatShot, transition);
            _rescueCaption = "Splat and the Rainbow King";
            FaceToward(_rescuePlayer, _rescueKingActorRoot);
            SplatCloseupFacesKingForDiagnostics = FacesToward(_rescuePlayer, _rescueKingActorRoot);
            SplatCloseupSafeForDiagnostics = CurrentRescueSubjectInSafeFrame(_rescuePlayer, includePlayerCollider: true);
            HeroSplatVisualHeightForDiagnostics = CurrentVisualSubjectViewportHeight(_rescuePlayer);
            Debug.Log($"[ArrivalRescueVista] Splat close-up safeFrame={SplatCloseupSafeForDiagnostics}, visualHeight={HeroSplatVisualHeightForDiagnostics:F2}.");
            yield return new WaitForSecondsRealtime(beatHold);

            yield return BlendToShot(kingShot, transition);
            _rescueCaption = "The Rainbow King is free!";
            if (_rescuePlayer != null)
                RainbowKingdomEndingDirector.FaceKingToward(_rescueKingActorRoot, _rescuePlayer.position);
            KingCloseupFacesSplatForDiagnostics = FacesToward(_rescueKingActorRoot, _rescuePlayer);
            KingCloseupSafeForDiagnostics = CurrentRescueSubjectInSafeFrame(_rescueKing, includePlayerCollider: false);
            HeroKingVisualHeightForDiagnostics = CurrentVisualSubjectViewportHeight(_rescueKing);
            HeroShotSubjectsInSafeFrameForDiagnostics = SplatCloseupSafeForDiagnostics && KingCloseupSafeForDiagnostics;
            Debug.Log($"[ArrivalRescueVista] King close-up safeFrame={KingCloseupSafeForDiagnostics}, visualHeight={HeroKingVisualHeightForDiagnostics:F2}.");
            yield return new WaitForSecondsRealtime(beatHold);

            yield return BlendToShot(rewardShot, transition);
            _rescueCaption = "Together, you restored the colors.";
            FaceToward(_rescuePlayer, _rescueKingActorRoot);
            if (_rescuePlayer != null)
                RainbowKingdomEndingDirector.FaceKingToward(_rescueKingActorRoot, _rescuePlayer.position);
            RewardShotSubjectsInSafeFrameForDiagnostics = CurrentRescueRewardGroupInSafeFrame();
            RewardSplatVisualHeightForDiagnostics = CurrentVisualSubjectViewportHeight(_rescuePlayer);
            RewardKingVisualHeightForDiagnostics = CurrentVisualSubjectViewportHeight(_rescueKing);
            Debug.Log($"[ArrivalRescueVista] Splat/King duo safeFrame={RewardShotSubjectsInSafeFrameForDiagnostics}, visualHeights={RewardSplatVisualHeightForDiagnostics:F2}/{RewardKingVisualHeightForDiagnostics:F2}.");
            yield return new WaitForSecondsRealtime(beatHold);

            yield return BlendToShot(shipRevealShot, transition);
            _rescueCaption = "Scoutship unlocked";
            ShipRevealSafeForDiagnostics = CurrentRescueSubjectInSafeFrame(_rescueShip, includePlayerCollider: false);
            RewardShipVisualHeightForDiagnostics = CurrentVisualSubjectViewportHeight(_rescueShip);
            Debug.Log($"[ArrivalRescueVista] dedicated ship reveal safeFrame={ShipRevealSafeForDiagnostics}, visualHeight={RewardShipVisualHeightForDiagnostics:F2}.");
            yield return new WaitForSecondsRealtime(beatHold);

            yield return BlendToShot(panoramaShot, transition);
            _rescueCaption = "Nine rainbow roads open through space";
            RoadPanoramaInSafeFrameForDiagnostics = CurrentRoadPanoramaInSafeFrame(revealRoadBounds);
            Debug.Log($"[ArrivalRescueVista] nine-road panorama safeFrame={RoadPanoramaInSafeFrameForDiagnostics}, roads={revealRoadBounds.center:F2}/{revealRoadBounds.size:F2}.");
            yield return new WaitForSecondsRealtime(beatHold);
            RescueShotsCompleteForDiagnostics = true;
            _rescueCaption = null;
            RestoreCinematicHud();
            RestoreShot();
            var firstClear = LocalPlayClock.RainbowFirstClearTime;
            GameplayFeedback.Toast(string.IsNullOrEmpty(firstClear)
                ? "Rainbow roads are open! Browse the star-road board."
                : "Rainbow complete! First clear " + firstClear + ". Browse the star-road board.", 5f);
        }

        private void SuppressCinematicHud()
        {
            if (_cinematicHudLeaseActive)
            {
                return;
            }

            GameplayCinematicHudVisibility.BeginCinematic(this);
            _cinematicHudLeaseActive = true;
        }

        private void RestoreCinematicHud()
        {
            if (!_cinematicHudLeaseActive)
            {
                return;
            }

            GameplayCinematicHudVisibility.EndCinematic(this);
            _cinematicHudLeaseActive = false;
        }

        private bool CurrentRescueRewardGroupInSafeFrame()
        {
            if (_shotCamera == null || _rescuePlayer == null || _rescueKing == null)
                return false;

            var playerBounds = GetActiveRendererBounds(_rescuePlayer);
            var kingBounds = GetActiveRendererBounds(_rescueKing);
            var subjects = new[] { playerBounds, kingBounds };
            for (var i = 0; i < subjects.Length; i++)
            {
                if (!IsBoundsInsideSafeFrame(subjects[i], i == 0 ? 0.08f : 0.06f))
                    return false;
            }
            if (!IsBoundsInsideSafeFrame(GetPlayerBounds(_rescuePlayer.gameObject), 0.08f))
                return false;

            var shot = new ShotComposition(_shotCamera.transform.position,
                _shotCamera.transform.position + _shotCamera.transform.forward, _shotCamera.fieldOfView);
            return HasClearPhysicsLineOfSight(shot, subjects,
                new[] { _rescuePlayer, _rescueKingActorRoot });
        }

        private bool CurrentRoadPanoramaInSafeFrame(Bounds roadBounds)
        {
            if (_shotCamera == null || !IsBoundsInsideSafeFrame(roadBounds, 0.05f))
                return false;
            var shot = new ShotComposition(_shotCamera.transform.position,
                _shotCamera.transform.position + _shotCamera.transform.forward, _shotCamera.fieldOfView);
            return HasClearPhysicsLineOfSight(shot, new[] { roadBounds },
                new[] { _rescuePlayer, _rescueKingActorRoot, _rescueShip });
        }

        private float CurrentVisualSubjectViewportHeight(Transform root)
        {
            if (_shotCamera == null || root == null) return 0f;
            var subject = GetActiveRendererBounds(root);
            var minY = float.PositiveInfinity;
            var maxY = float.NegativeInfinity;
            for (var corner = 0; corner < 8; corner++)
            {
                var point = new Vector3(
                    (corner & 1) == 0 ? subject.min.x : subject.max.x,
                    (corner & 2) == 0 ? subject.min.y : subject.max.y,
                    (corner & 4) == 0 ? subject.min.z : subject.max.z);
                var viewport = _shotCamera.WorldToViewportPoint(point);
                if (viewport.z <= 0.01f) return 0f;
                minY = Mathf.Min(minY, viewport.y);
                maxY = Mathf.Max(maxY, viewport.y);
            }
            return Mathf.Max(0f, maxY - minY);
        }

        private bool CurrentRescueSubjectInSafeFrame(Transform subjectRoot, bool includePlayerCollider)
        {
            if (_shotCamera == null || subjectRoot == null) return false;
            var visibleBounds = GetActiveRendererBounds(subjectRoot);
            if (!IsBoundsInsideSafeFrame(visibleBounds, 0.06f)) return false;
            if (includePlayerCollider
                && !IsBoundsInsideSafeFrame(GetPlayerBounds(subjectRoot.gameObject), 0.08f))
                return false;
            var shot = new ShotComposition(_shotCamera.transform.position,
                _shotCamera.transform.position + _shotCamera.transform.forward, _shotCamera.fieldOfView);
            var roots = new[] { subjectRoot };
            return HasClearPhysicsLineOfSight(shot, new[] { visibleBounds }, roots);
        }

        private static void FaceToward(Transform actorRoot, Transform target)
        {
            if (actorRoot == null || target == null) return;
            var direction = target.position - actorRoot.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
                actorRoot.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        private static bool FacesToward(Transform actorRoot, Transform target)
        {
            if (actorRoot == null || target == null) return false;
            var direction = target.position - actorRoot.position;
            direction.y = 0f;
            var forward = actorRoot.forward;
            forward.y = 0f;
            return direction.sqrMagnitude > 0.001f && forward.sqrMagnitude > 0.001f
                && Vector3.Dot(forward.normalized, direction.normalized) >= 0.75f;
        }

        private bool IsBoundsInsideSafeFrame(Bounds subject, float margin)
        {
            if (_shotCamera == null) return false;
            for (var corner = 0; corner < 8; corner++)
            {
                var point = new Vector3(
                    (corner & 1) == 0 ? subject.min.x : subject.max.x,
                    (corner & 2) == 0 ? subject.min.y : subject.max.y,
                    (corner & 4) == 0 ? subject.min.z : subject.max.z);
                var viewport = _shotCamera.WorldToViewportPoint(point);
                if (viewport.z <= 0.01f || viewport.x < margin || viewport.x > 1f - margin
                    || viewport.y < margin || viewport.y > 1f - margin) return false;
            }
            return true;
        }

        private IEnumerator BlendToShot(ShotComposition composition, float duration)
        {
            var camera = _shotCamera;
            if (camera == null) yield break;
            var startPosition = camera.transform.position;
            var startRotation = camera.transform.rotation;
            var startFov = camera.fieldOfView;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                camera.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, composition.Position, t),
                    Quaternion.Slerp(startRotation, composition.Rotation, t));
                camera.fieldOfView = Mathf.Lerp(startFov, composition.FieldOfView, t);
                yield return null;
            }

            camera.transform.SetPositionAndRotation(composition.Position, composition.Rotation);
            camera.fieldOfView = composition.FieldOfView;
            var player = GameObject.FindGameObjectWithTag("Player");
            var playerViewport = player != null
                ? camera.WorldToViewportPoint(player.transform.position + Vector3.up * 1.15f)
                : Vector3.zero;
            var targetViewport = camera.WorldToViewportPoint(composition.Target);
            Debug.Log($"[ArrivalRescueVista] settled camera={camera.transform.position:F2}, fov={camera.fieldOfView:F1}, playerViewport={playerViewport:F2}, targetViewport={targetViewport:F2}.");
        }

        private IEnumerator PlayShot(Vector3 targetPosition, Quaternion targetRotation, Vector3 lookTarget)
        {
            var camera = _shotCamera;
            if (camera == null)
            {
                RestoreShot();
                yield break;
            }

            var startPosition = camera.transform.position;
            var startRotation = camera.transform.rotation;
            var startFov = camera.fieldOfView;
            var elapsed = 0f;
            var duration = Mathf.Max(0.1f, transitionSeconds);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                camera.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, targetPosition, t),
                    Quaternion.Slerp(startRotation, targetRotation, t));
                camera.fieldOfView = Mathf.Lerp(startFov, vistaFieldOfView, t);
                yield return null;
            }

            camera.transform.SetPositionAndRotation(targetPosition, targetRotation);
            camera.fieldOfView = vistaFieldOfView;
            var player = GameObject.FindGameObjectWithTag("Player");
            var playerViewport = player != null
                ? camera.WorldToViewportPoint(player.transform.position + Vector3.up * 1.15f)
                : Vector3.zero;
            var targetViewport = camera.WorldToViewportPoint(lookTarget);
            var gatewayViewport = camera.WorldToViewportPoint(GetGatewayBounds().center);
            Debug.Log($"[Space & Crafts] Gateway victory shot settled: camera={camera.transform.position:F2}, rotation={camera.transform.eulerAngles:F1}, fov={camera.fieldOfView:F1}, playerViewport={playerViewport:F2}, targetViewport={targetViewport:F2}, gatewayViewport={gatewayViewport:F2}.");
            var presenter = FindAnyObjectByType<GatewayRevealPresenter>();
            var presentedRenderers = presenter != null ? presenter.GatewayRenderers : null;
            for (var i = 0; i < 3; i++)
            {
                var gatewayRenderers = presentedRenderers != null && i < presentedRenderers.Length
                    ? new[] { presentedRenderers[i] }
                    : null;
                var gateway = gatewayRenderers == null || gatewayRenderers[0] == null
                    ? GameObject.Find($"ART_DistantMeshyGateway_{i}")
                    : null;
                gatewayRenderers ??= gateway != null ? gateway.GetComponentsInChildren<Renderer>(true) : null;
                if (gatewayRenderers == null || gatewayRenderers.Length == 0 || gatewayRenderers[0] == null)
                {
                    Debug.LogWarning($"[Space & Crafts] Victory gateway renderer {i} is missing at shot settle.");
                    continue;
                }

                var lod = gatewayRenderers[0].GetComponentInParent<LODGroup>();
                foreach (var renderer in gatewayRenderers)
                {
                    if (renderer != null)
                    {
                        var visibleByCamera = (camera.cullingMask & (1 << renderer.gameObject.layer)) != 0;
                        Debug.Log($"[Space & Crafts] Victory gateway renderer: index={i}, name={renderer.name}, active={renderer.gameObject.activeInHierarchy}, enabled={renderer.enabled}, forceOff={renderer.forceRenderingOff}, visible={renderer.isVisible}, layer={renderer.gameObject.layer}, cameraLayerVisible={visibleByCamera}, bounds={renderer.bounds.center:F2}/{renderer.bounds.size:F2}, lodGroup={(lod != null ? lod.enabled.ToString() : "none")}, lodSize={(lod != null ? lod.size : 0f):F2}, materials={renderer.sharedMaterials.Length}.");
                    }
                }
            }

            yield return new WaitForSeconds(Mathf.Max(0f, holdSeconds - duration));
            RestoreShot();
        }

        private void RestoreShot()
        {
            if (_rescueActorRotationsSaved)
            {
                if (_rescuePlayer != null) _rescuePlayer.rotation = _rescuePlayerOriginalRotation;
                if (_rescueKingActorRoot != null)
                    _rescueKingActorRoot.localRotation = _rescueKingOriginalLocalRotation;
            }

            if (_shotCamera != null)
            {
                if (_cameraParent != null)
                {
                    _shotCamera.transform.SetParent(_cameraParent, false);
                    _shotCamera.transform.localPosition = _cameraLocalPosition;
                    _shotCamera.transform.localRotation = _cameraLocalRotation;
                    _shotCamera.transform.localScale = _cameraLocalScale;
                }

                _shotCamera.fieldOfView = _cameraFieldOfView;
            }

            if (cameraRig != null && _cameraRigStateSaved)
            {
                cameraRig.enabled = _cameraRigWasEnabled;
            }

            if (_splatMotor != null && _motorStateSaved)
            {
                _splatMotor.enabled = _motorWasEnabled;
            }

            _shotCamera = null;
            _cameraParent = null;
            _cameraRigStateSaved = false;
            _motorStateSaved = false;
            _splatMotor = null;
            _rescuePlayer = null;
            _rescueKing = null;
            _rescueShip = null;
            _rescueKingActorRoot = null;
            _rescueActorRotationsSaved = false;
        }
    }
}
