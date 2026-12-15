using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;

var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>("Assets/Settings/Build Profiles/WebGL.asset");
if (profile == null) return "missing WebGL build profile";
var options = new BuildPlayerWithProfileOptions
{
    buildProfile = profile,
    locationPathName = "Builds/Iter2491-Workshop-Wayfinder-WebGL",
    options = BuildOptions.None
};
var report = BuildPipeline.BuildPlayer(options);
var summary = report.summary;
return "result=" + summary.result + " platform=" + summary.platform + " size=" + summary.totalSize + " output=" + summary.outputPath + " errors=" + summary.totalErrors + " warnings=" + summary.totalWarnings;
