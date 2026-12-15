using System.Linq;
using UnityEngine;
var cam = Camera.main;
var sky = RenderSettings.skybox;
return $"cam={cam?.name} clear={cam?.clearFlags}, sky={sky?.name}, tex={sky?.GetTexture("_MainTex")?.name}, props={(sky == null ? "none" : string.Join(",", sky.GetTexturePropertyNames()))}";
