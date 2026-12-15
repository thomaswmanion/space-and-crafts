var go=new UnityEngine.GameObject("Probe");
var f=go.GetComponent<UnityEngine.MeshFilter>();
if(f==null)f=go.AddComponent<UnityEngine.MeshFilter>();
var has=go.GetComponent<UnityEngine.MeshFilter>()!=null;
UnityEngine.Object.DestroyImmediate(go);
return $"meshFilter={has}";
