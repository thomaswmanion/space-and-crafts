using UnityEditor;
using UnityEngine;

const string sourcePath = "Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero/Materials/Mat_Splat_Catchlight.mat";
const string resourcePath = "Assets/SpaceAndCrafts/Resources/Characters/Mat_Splat_Catchlight_ProductionV1.mat";
var source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
if (source == null) throw new System.Exception($"Source catchlight material is missing: {sourcePath}");
if (AssetDatabase.LoadAssetAtPath<Material>(resourcePath) != null) throw new System.Exception($"Refusing to overwrite {resourcePath}");
var material = new Material(source) { name = "Mat_Splat_Catchlight_ProductionV1" };
AssetDatabase.CreateAsset(material, resourcePath);
AssetDatabase.SaveAssets();
$"Created Resources material from existing authored catchlight: shader={material.shader.name}" 
