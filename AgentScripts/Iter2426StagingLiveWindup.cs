using System.Linq;
using System.Reflection;
using UnityEngine;
var s=Object.FindObjectsByType<SpaceAndCrafts.AI.ScrapSpitter>().First(x=>x.name=="ART_ScrapSpitter_0");
var f=BindingFlags.Instance|BindingFlags.NonPublic;var t=typeof(SpaceAndCrafts.AI.ScrapSpitter);
t.GetField("_windupStartedAt",f).SetValue(s,-1f);t.GetField("_nextFire",f).SetValue(s,Time.time+0.1f);Time.timeScale=1f;
return $"enemy={s.transform.position} fireCount={s.FireCountForDiagnostics} time={Time.time:F2}";
