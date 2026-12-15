using UnityEditor;
var path="Assets/SpaceAndCrafts/Art/Enemies/CraftPack/CraftPencilPopper.fbx";
var importer=AssetImporter.GetAtPath(path) as ModelImporter;
if(importer==null) return $"missing ModelImporter at {path}";
if(UnityEngine.Mathf.Abs(importer.globalScale-100f)>0.001f){ importer.globalScale=100f; importer.SaveAndReimport(); }
return $"globalScale={importer.globalScale}";
