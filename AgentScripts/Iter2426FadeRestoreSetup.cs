using System.Linq;
using System.Reflection;
using UnityEngine;
var p=Object.FindObjectsByType<SpaceAndCrafts.Player.SplatMotor>().First();
p.enabled=false;p.GetComponent<SpaceAndCrafts.Player.SplatInputReader>().DebugSetMove(Vector2.zero);
var cc=p.GetComponent<CharacterController>();cc.enabled=false;p.transform.position=new Vector3(0f,0.25f,30f);cc.enabled=true;p.HardResetState();
return $"player={p.transform.position}";
