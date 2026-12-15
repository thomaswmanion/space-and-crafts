using System.Linq;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
var presenter = Object.FindAnyObjectByType<GatewayRevealPresenter>();
var bounds = presenter != null ? presenter.GatewayRenderers.Where(r => r != null).Select(r => new { name = r.name, center = r.bounds.center.ToString("F1"), size = r.bounds.size.ToString("F1") }).ToArray() : new object[0];
var gates = Enumerable.Range(0, 9).Select(i => GameObject.Find($"ART_DistantMeshyGateway_{i}")).Count(o => o != null);
return new { activeScene = SceneManager.GetActiveScene().name, presenter = presenter != null, gates, dormantRendererBounds = bounds };
