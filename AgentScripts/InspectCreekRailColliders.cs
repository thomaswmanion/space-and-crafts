var rails = UnityEngine.GameObject.Find("World1_OpenLandRoot/Architecture/ART_CreekBridge_Guardrails_Iter2290");
UnityEngine.Debug.Log("RAILS=" + (rails != null));
if (rails != null) foreach (var c in rails.GetComponentsInChildren<UnityEngine.BoxCollider>(true)) UnityEngine.Debug.Log(c.gameObject.name + " enabled=" + c.enabled + " trigger=" + c.isTrigger + " layer=" + c.gameObject.layer + " center=" + c.bounds.center + " size=" + c.bounds.size);
