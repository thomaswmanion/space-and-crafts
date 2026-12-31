using System;
using System.Collections.Generic;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Optional, locally streamed craft patrols on the outer meadow.</summary>
    public sealed class RainbowExpansePatrols : MonoBehaviour
    {
        private sealed class Patrol
        {
            public string id, title, reward;
            public Vector3 center;
            public bool[] orbs;
            public bool pencil;
            public readonly List<GameObject> actors = new();
            public readonly List<ScrapMite> mites = new();
            public readonly List<Collider> bodies = new();
            public bool cleared, spawned;
            public GameObject warning;
        }

        [Serializable]
        private sealed class MaterialDefinitionData
        {
            public string id, displayName, description;
            public CollectibleCategory category;
        }

        private readonly List<Patrol> _patrols = new();
        private readonly List<CollectibleDefinition> _rewards = new();
        private GameObject _scissorsVisual, _orbVisual, _pencilVisual;
        private SplatMotor _player;
        private SecretWonderRegistry _registry;
        private float _nextCheck;
        private float _nextVisualScan;
        private bool _warnedMissingVisual;
        public int PatrolCount => _patrols.Count;
        public bool IsCleared(int index) => _patrols[index].cleared;
        public bool IsSpawned(int index) => _patrols[index].spawned;
        public Vector3 PatrolCenter(int index) => _patrols[index].center;
        public int ActorCount(int index) => _patrols[index].actors.Count;
        public GameObject Actor(int index, int actor) => _patrols[index].actors[actor];
        public bool HasWarning(int index) => _patrols[index].warning != null;
        public string PatrolName(int index) => _patrols[index].title;
        public string PatrolInstruction(int index)
        {
            var p = _patrols[index];
            if (p.cleared) return "Cleared";
            int orbs = 0;
            foreach (bool orb in p.orbs) if (orb) orbs++;
            return (p.orbs.Length - orbs > 0 ? "Scissors" : "")
                + (orbs > 0 ? (p.orbs.Length - orbs > 0 ? " + " : "") + "Doom Orbs" : "")
                + (p.pencil ? (p.orbs.Length > 0 ? " + " : "") + "Pencil Popper" : "")
                + (orbs > 0 ? " · Stomp or cool, then spray again" : " · Stomp to defeat");
        }
        private Material _warningMaterial;

        /// <summary>Optional visual arguments are authored enemy visual roots, without AI.</summary>
        public static void Create(Transform parent, GameObject scissorsVisual = null, GameObject orbVisual = null)
        {
            if (parent == null || parent.Find("RainbowExpansePatrols") != null) return;
            var root = new GameObject("RainbowExpansePatrols");
            root.transform.SetParent(parent, true);
            var component = root.AddComponent<RainbowExpansePatrols>();
            component._scissorsVisual = scissorsVisual;
            component._orbVisual = orbVisual;
            component.Initialize();
        }

        private void Initialize()
        {
            _registry = SecretWonderRegistry.Ensure();
            ResolveVisuals();
            Add("rainbow_patrol_spool", "Spool Meadow patrol", -275, 205,
                "material_rainbow_field_fiber", "Ribbon Fiber", false, false);
            Add("rainbow_patrol_orchard", "Prism Orchard patrol", -555, 290,
                "material_rainbow_field_resin", "Prism Resin", false, true);
            Add("rainbow_patrol_basin", "Lantern Basin patrol", -905, -220,
                "material_rainbow_field_coil", "Spring Coil", true, true);
            Add("rainbow_patrol_graphite", "Graphite Ridge patrol", -680, 90,
                RainbowMaterialWorkshop.Petal, "Wind Petal", false);
            _patrols[_patrols.Count - 1].pencil = true;
        }

        private void Add(string id, string title, float x, float z, string reward, string rewardName,
            params bool[] orbs)
        {
            var patrol = new Patrol { id = id, title = title, reward = reward, orbs = orbs,
                center = new Vector3(x, RainbowExpanseTerrain.HeightAt(x, z), z),
                cleared = _registry.RestoreSavedClaim(id) || _registry.HasClaimed(id) };
            _patrols.Add(patrol);
            var definition = ScriptableObject.CreateInstance<CollectibleDefinition>();
            var data = new MaterialDefinitionData { id = reward, displayName = rewardName,
                description = rewardName + " recovered from a craft patrol.", category = CollectibleCategory.Material };
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(data), definition);
            _rewards.Add(definition);
        }

        private void ResolveVisuals()
        {
            if (_scissorsVisual != null && _orbVisual != null && _pencilVisual != null) return;
            // Scene-authored visuals are reused only as visual subtrees. Never clone
            // their original AI roots, patrol state, or colliders.
            var animators = FindObjectsByType<CraftEnemyAnimator>(FindObjectsInactive.Include);
            foreach (var animator in animators)
            {
                var mite = animator.GetComponentInParent<ScrapMite>();
                var orb = animator.GetComponentInParent<ScrapDoomOrb>();
                var pencil = animator.GetComponentInParent<ScrapSpitter>();
                Transform actor = mite != null ? mite.transform : orb != null ? orb.transform : pencil != null ? pencil.transform : null;
                if (actor == null || animator.transform == actor) continue;
                var visual = animator.transform;
                while (visual.parent != null && visual.parent != actor) visual = visual.parent;
                if (visual.parent != actor) continue;
                if (_scissorsVisual == null && mite != null && animator.Kind == CraftEnemyVisualKind.ScissorsMite)
                    _scissorsVisual = visual.gameObject;
                if (_orbVisual == null && orb != null && animator.Kind == CraftEnemyVisualKind.DoomOrb)
                    _orbVisual = visual.gameObject;
                if (_pencilVisual == null && pencil != null && animator.Kind == CraftEnemyVisualKind.PencilPopper)
                    _pencilVisual = visual.gameObject;
            }
        }

        private void Update()
        {
            if (_registry == null || Time.time < _nextCheck) return;
            _nextCheck = Time.time + .25f;
            if (_player == null) _player = FindAnyObjectByType<SplatMotor>();
            if (_player == null) return;
            if ((_scissorsVisual == null || _orbVisual == null || _pencilVisual == null) && Time.time >= _nextVisualScan)
            {
                _nextVisualScan = Time.time + 5f;
                ResolveVisuals();
                if (!_warnedMissingVisual && (_scissorsVisual == null || _orbVisual == null || _pencilVisual == null))
                {
                    _warnedMissingVisual = true;
                    Debug.LogWarning("[RainbowExpansePatrols] Missing authored craft visual. Affected patrols will wait for it.", this);
                }
            }
            for (var i = 0; i < _patrols.Count; i++)
            {
                var p = _patrols[i];
                if (p.cleared) continue;
                var delta = _player.transform.position - p.center;
                delta.y = 0f;
                var distance = delta.magnitude;
                if (p.spawned)
                {
                    if (AllDefeated(p)) { Award(p, i); continue; }
                    // Retreat resets unfinished encounters after leaving the area.
                    if (distance > 95f) ResetPatrol(p);
                }
                else if (distance <= 32f && CanSpawn(p))
                    Spawn(p);
            }
        }

        private bool CanSpawn(Patrol p)
        {
            if (p.pencil && _pencilVisual == null) return false;
            foreach (var orb in p.orbs)
                if ((orb ? _orbVisual : _scissorsVisual) == null) return false;
            return true;
        }

        private static bool GroundAt(float x, float z, out Vector3 ground)
        {
            ground = new Vector3(x, RainbowExpanseTerrain.HeightAt(x, z), z);
            // Sample the actual terrain collider and reject steep surfaces. Other
            // scenery or a neighboring structure must never become a spawn floor.
            var hits = Physics.RaycastAll(ground + Vector3.up * 12f, Vector3.down, 24f,
                ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.collider.GetComponentInParent<RainbowExpanseTerrain>() == null) continue;
                if (hit.normal.y < .90f) return false;
                ground = hit.point + Vector3.up * .035f;
                return true;
            }
            return false;
        }

        private void Spawn(Patrol p)
        {
            // Validate every footprint and patrol endpoint before creating anything.
            Vector3 spawnCenter = p.center;
            if (_player != null)
            {
                var away = Vector3.ProjectOnPlane(p.center - _player.transform.position, Vector3.up);
                if (away.magnitude < 12f)
                    spawnCenter += (away.sqrMagnitude > .01f ? away.normalized : Vector3.forward) * 12f;
            }
            int count = p.orbs.Length + (p.pencil ? 1 : 0);
            var positions = new Vector3[count];
            var left = new Vector3[count];
            var right = new Vector3[count];
            for (var i = 0; i < positions.Length; i++)
            {
                var x = spawnCenter.x + (i - (positions.Length - 1) * .5f) * 6f;
                var z = spawnCenter.z + (i % 2 == 0 ? -1.5f : 1.5f);
                if (!GroundAt(x, z, out positions[i]) || !GroundAt(x - 1.8f, z, out left[i])
                    || !GroundAt(x + 1.8f, z, out right[i])
                    || Mathf.Abs(left[i].y - right[i].y) > .65f) return;
                // Avoid scenery and structures occupying the ground-first spawn.
                var overlaps = Physics.OverlapSphere(positions[i] + Vector3.up * .6f, .65f,
                    ~0, QueryTriggerInteraction.Ignore);
                foreach (var col in overlaps)
                    if (col.GetComponentInParent<RainbowExpanseTerrain>() == null
                        && col.GetComponentInParent<SplatMotor>() == null) return;
            }
            for (var i = 0; i < positions.Length; i++)
            {
                bool pencil = i == p.orbs.Length;
                bool orb = !pencil && p.orbs[i];
                var actor = new GameObject(pencil ? "Field Pencil Popper" : orb ? "Field Doom Orb" : "Field Scissors Mite");
                actor.SetActive(false);
                actor.transform.SetParent(transform, true);
                actor.transform.position = positions[i];
                var body = actor.AddComponent<SphereCollider>();
                body.isTrigger = true; body.center = Vector3.up * .55f; body.radius = .62f;
                var visual = Instantiate(pencil ? _pencilVisual : orb ? _orbVisual : _scissorsVisual, actor.transform, false);
                visual.name = "ART_MeshyEnemyVisual";
                foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                if (pencil)
                {
                    var spitter = actor.AddComponent<ScrapSpitter>();
                    spitter.Configure(positions[i]);
                }
                else if (orb) actor.AddComponent<ScrapDoomOrb>();
                else
                {
                    var a = new GameObject("Patrol A").transform;
                    var b = new GameObject("Patrol B").transform;
                    // Fixed world-space points remain outside the moving actor.
                    a.SetParent(transform, true); b.SetParent(transform, true);
                    a.position = left[i]; b.position = right[i];
                    a.name = p.id + " A"; b.name = p.id + " B";
                    actor.SetActive(true);
                    var mite = actor.AddComponent<ScrapMite>();
                    // Alternate directions so paired scissors approach from different sides.
                    mite.ConfigurePatrol(i % 2 == 0 ? a : b, i % 2 == 0 ? b : a, 2.1f);
                    p.mites.Add(mite);
                    // Keep waypoint lifetime tied to the actor via a cleanup helper.
                    var cleanup = actor.AddComponent<RainbowPatrolWaypoints>();
                    cleanup.Bind(a.gameObject, b.gameObject);
                }
                if (!actor.activeSelf) actor.SetActive(true);
                p.actors.Add(actor); p.bodies.Add(body);
            }
            p.warning = CreateWarning(p);
            p.spawned = true;
        }

        private GameObject CreateWarning(Patrol p)
        {
            if (_warningMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) return null;
                _warningMaterial = new Material(shader);
            }
            var root = new GameObject("Patrol warning");
            root.transform.SetParent(transform, true);
            // Short dashed arcs follow the actual terrain rather than floating above slopes.
            for (int arc = 0; arc < 12; arc++)
            {
                var segment = new GameObject("Warning arc");
                segment.transform.SetParent(root.transform, true);
                var line = segment.AddComponent<LineRenderer>();
                line.sharedMaterial = _warningMaterial;
                line.useWorldSpace = true;
                line.positionCount = 5;
                line.widthMultiplier = .12f;
                line.startColor = line.endColor = new Color(1f, .58f, .12f, .85f);
                for (int j = 0; j < 5; j++)
                {
                    float angle = (arc + j / 4f * .64f) * Mathf.PI * 2f / 12f;
                    float x = p.center.x + Mathf.Cos(angle) * 9f;
                    float z = p.center.z + Mathf.Sin(angle) * 9f;
                    float y = RainbowExpanseTerrain.HeightAt(x,z) + .12f;
                    line.SetPosition(j, new Vector3(x,y,z));
                }
            }
            return root;
        }

        private static bool AllDefeated(Patrol p)
        {
            if (p.actors.Count == 0) return false;
            var miteIndex = 0;
            for (var i = 0; i < p.actors.Count; i++)
            {
                if (i == p.orbs.Length && p.pencil)
                {
                    var pencil = p.actors[i] != null ? p.actors[i].GetComponent<ScrapSpitter>() : null;
                    if (pencil != null && !pencil.IsDefeatedForDiagnostics) return false;
                    continue;
                }
                if (!p.orbs[i])
                {
                    var mite = p.mites[miteIndex++];
                    if (mite != null && !mite.IsDefeated) return false;
                }
                else if (p.bodies[i] != null && p.bodies[i].enabled && p.actors[i] != null
                    && p.actors[i].activeInHierarchy) return false;
            }
            return true;
        }

        private void Award(Patrol p, int index)
        {
            p.cleared = true;
            ProgressSaveBridge.Ensure();
            if (_registry.TryClaim(p.id))
            {
                var inventory = FindAnyObjectByType<InventoryComponent>();
                if (inventory == null || !inventory.Has(p.reward))
                    GameEvents.RaiseCollectibleAcquired(_rewards[index]);
                GameplayFeedback.Toast(p.title + " cleared! " + _rewards[index].DisplayName + " recovered.");
            }
            ResetPatrol(p);
        }

        private static void ResetPatrol(Patrol p)
        {
            foreach (var actor in p.actors) if (actor != null) Destroy(actor);
            if (p.warning != null) Destroy(p.warning);
            p.warning = null;
            p.actors.Clear(); p.mites.Clear(); p.bodies.Clear(); p.spawned = false;
        }

        private void OnDestroy()
        {
            foreach (var p in _patrols) ResetPatrol(p);
            if (_warningMaterial != null) Destroy(_warningMaterial);
            foreach (var definition in _rewards) if (definition != null) Destroy(definition);
        }
    }

    public sealed class RainbowPatrolWaypoints : MonoBehaviour
    {
        private GameObject _a, _b;
        public void Bind(GameObject a, GameObject b) { _a = a; _b = b; }
        private void OnDestroy()
        {
            if (_a != null) Destroy(_a);
            if (_b != null) Destroy(_b);
        }
    }
}
