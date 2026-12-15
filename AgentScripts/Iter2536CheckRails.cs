var names=new[]{"ART_CreekBridge_Guardrails_Iter2290","ART_CreekBridge_BuntingRail_L_01","ART_CreekBridge_BuntingRail_R_01"};
return string.Join("\n",names.Select(n=>{var g=GameObject.Find(n);return g==null?n+" missing":n+" pos="+g.transform.position+" active="+g.activeInHierarchy;}));
