using System.Linq;
using UnityEngine;
string Path(Transform t){var s=t.name;while(t.parent!=null){t=t.parent;s=t.name+"/"+s;}return s;}
return string.Join("\n",Object.FindObjectsByType<SpaceAndCrafts.AI.ScrapSpitter>().Select(s=>$"{Path(s.transform)} pos={s.transform.position} local={s.transform.localPosition} rootScale={s.transform.lossyScale} origin={s.transform.root.position}"));
