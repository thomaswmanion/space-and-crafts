using UnityEditor;
using UnityEngine;
var path = "Assets/SpaceAndCrafts/Art/Environment/RainbowKingdom/ReviewOnly/ArrivalNordicFjordPanoramaStarsCandidate_Iter2282.png";
AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
return tex == null ? "import failed" : $"imported {tex.width}x{tex.height}";
