using System.Reflection;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
var presenter = Object.FindAnyObjectByType<GatewayRevealPresenter>();
var field = typeof(GatewayRevealPresenter).GetField("worldCatalog", BindingFlags.NonPublic | BindingFlags.Instance);
var catalog = presenter != null ? (WorldCatalog)field.GetValue(presenter) : null;
return new { scene = SceneManager.GetActiveScene().name, presenterFound = presenter != null, catalogAssigned = catalog != null, destinationCount = catalog != null ? catalog.worlds.Count - 1 : 0 };
