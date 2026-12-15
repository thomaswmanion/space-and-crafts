using System.Linq;
using UnityEngine;
var coords=new[]{new Vector3(4,20,24),new Vector3(8,20,26),new Vector3(7,20,28),new Vector3(8,20,24),new Vector3(4,20,28),new Vector3(10,20,24)};
return string.Join("\n",coords.Select(c=>{var ok=Physics.Raycast(c,Vector3.down,out var h,30,~0,QueryTriggerInteraction.Ignore); return $"{c.x:F1},{c.z:F1}: hit={ok} {(ok?h.collider.name:"-")} y={(ok?h.point.y:0):F2} normalY={(ok?h.normal.y:0):F2} layer={(ok?h.collider.gameObject.layer:-1)}";}));
