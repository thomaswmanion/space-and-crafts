using UnityEngine;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Crafting;
using SpaceAndCrafts.Player;
var pickups = UnityEngine.Object.FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var rows = new System.Collections.Generic.List<string>();
foreach (var pickup in pickups)
{
    if (pickup == null || pickup.Definition == null) continue;
    var id = pickup.Definition.Id;
    if (id == "component_spring" || id == "component_metal_dish" || id == "component_power_crystal")
        rows.Add($"{id} name={pickup.name} active={pickup.gameObject.activeInHierarchy} canInteract={pickup.CanInteract} pos={pickup.transform.position:F2}");
}
var motor = UnityEngine.Object.FindAnyObjectByType<SplatMotor>();
var camera = Camera.main;
var build = UnityEngine.Object.FindAnyObjectByType<BuildSite>();
$"scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} player={(motor != null ? motor.transform.position.ToString("F2") : "missing")} camYaw={(camera != null ? camera.transform.eulerAngles.y.ToString("F1") : "missing")} build={(build != null ? build.transform.position.ToString("F2") : "missing")} parts={string.Join(" | ", rows)}"
