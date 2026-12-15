var boardObject = UnityEngine.GameObject.Find("ART_RainbowStarRoadsBoard");
var board = boardObject != null
    ? boardObject.GetComponent<SpaceAndCrafts.Gameplay.RainbowHubRouteBoard>()
    : null;
var catalogs = UnityEngine.Resources.FindObjectsOfTypeAll<SpaceAndCrafts.Core.WorldCatalog>();
var catalog = catalogs.Length > 0 ? catalogs[0] : null;
if (board == null || catalog == null)
{
    throw new System.Exception("Route board or WorldCatalog missing.");
}

var startIndex = board.SelectedWorldIndex;
var progressBefore = UnityEngine.JsonUtility.ToJson(SpaceAndCrafts.Core.PlayerProgressSave.Current);
board.NudgeSelection(1);
var secondIndex = board.SelectedWorldIndex;
for (var i = 0; i < 7; i++) board.NudgeSelection(1);
var lastIndex = board.SelectedWorldIndex;
board.NudgeSelection(1);
var wrappedIndex = board.SelectedWorldIndex;

var destinationCount = 0;
var playableCount = 0;
for (var i = 2; i <= 10; i++)
{
    var world = catalog.GetByIndex(i);
    if (world == null) continue;
    destinationCount++;
    if (world.systemsPlayable) playableCount++;
}

var allowed = board.TryGetTravelSceneName(out var sceneName, out var blockedReason);
var progressAfter = UnityEngine.JsonUtility.ToJson(SpaceAndCrafts.Core.PlayerProgressSave.Current);
board.SendMessage("RefreshLabel", UnityEngine.SendMessageOptions.DontRequireReceiver);
var labelText = boardObject.GetComponentInChildren<UnityEngine.TextMesh>().text;
if (startIndex != 2 || secondIndex != 3 || lastIndex != 10 || wrappedIndex != 2
    || destinationCount != 9 || playableCount != 0 || allowed || progressBefore != progressAfter
    || !labelText.Contains("Z / X") || !labelText.Contains("D-pad"))
{
    throw new System.Exception($"Acceptance failed: start={startIndex}, next={secondIndex}, last={lastIndex}, wrap={wrappedIndex}, destinations={destinationCount}, playable={playableCount}, allowed={allowed}.");
}

UnityEngine.Debug.Log($"HubRouteBoardCheck PASS: destinations={destinationCount}, cycle=2-3-10-2, playable={playableCount}, travelAllowed={allowed}, controlHint=Z/X+D-pad, block='{blockedReason}', saveUnchanged={progressBefore == progressAfter}");
