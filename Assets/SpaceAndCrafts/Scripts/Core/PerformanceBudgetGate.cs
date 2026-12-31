using System.IO;
using System.Text;
using UnityEngine;

namespace SpaceAndCrafts.Core
{
    /// <summary>
    /// Lightweight runtime budget watcher — logs spikes + periodic density snapshots
    /// so Galaxy-scale content passes stay honest.
    /// </summary>
    public sealed class PerformanceBudgetGate : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private float warnFrameMs = 22f;
        [SerializeField] private int sampleEvery = 30;
        [SerializeField] private float densityIntervalSeconds = 30f;

        private int _frame;
        private float _worstMs;
        private int _spikeCount;
        private int _lastTriEstimate;
        private int _lastRendererCount;
        private float _nextDensityAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            Ensure();
        }
#endif

        public static PerformanceBudgetGate Ensure()
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            // Keep diagnostic collection out of release players. The periodic
            // all-scene mesh walk is useful while profiling, but can stall play.
            return null;
#else
            // This watcher is a runtime service. Editor scene builders may call
            // Ensure while authoring, but DontDestroyOnLoad is valid only in play.
            if (!Application.isPlaying)
            {
                return null;
            }

            var existing = FindAnyObjectByType<PerformanceBudgetGate>();
            if (existing != null)
            {
                Object.DontDestroyOnLoad(existing.gameObject);
                return existing;
            }

            var go = new GameObject("SYS_PerformanceBudget");
            var gate = go.AddComponent<PerformanceBudgetGate>();
            Object.DontDestroyOnLoad(go);
            return gate;
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Update()
        {
            var dt = Time.unscaledDeltaTime * 1000f;
            if (dt > _worstMs)
            {
                _worstMs = dt;
            }

            _frame++;
            if (_frame % Mathf.Max(1, sampleEvery) == 0)
            {
                if (_worstMs >= warnFrameMs)
                {
                    _spikeCount++;
                    Debug.LogWarning($"[PerfBudget] spike {_worstMs:0.0}ms (warn≥{warnFrameMs:0.0})");
                }

                _worstMs = 0f;
            }

            // A full scene scan can itself create a spike in a large kingdom.
            if (Time.unscaledTime >= _nextDensityAt)
            {
                _nextDensityAt = Time.unscaledTime + Mathf.Max(5f, densityIntervalSeconds);
                CaptureDensitySnapshot();
            }
        }

        private void CaptureDensitySnapshot()
        {
            var renderers = FindObjectsByType<MeshRenderer>();
            _lastRendererCount = renderers.Length;
            var tris = 0;
            for (var i = 0; i < renderers.Length; i++)
            {
                var mf = renderers[i].GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var mesh = mf.sharedMesh;
                    for (var subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
                    {
                        if (mesh.GetTopology(subMesh) == MeshTopology.Triangles)
                        {
                            tris += (int)(mesh.GetIndexCount(subMesh) / 3);
                        }
                    }
                }
            }

            _lastTriEstimate = tris;
            Debug.Log($"[PerfBudget] density renderers={_lastRendererCount} tris~{_lastTriEstimate} spikes={_spikeCount}");
            WriteReport();
        }

        private void WriteReport()
        {
            // The WebGL player cannot write alongside its deployed data files.
            // Keep runtime sampling active without logging a filesystem warning
            // every density interval in the browser.
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                return;
            }

            try
            {
                var dir = Path.Combine(Application.dataPath, "..", "Logs");
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, "perf-budget-report.json");
                var sb = new StringBuilder(256);
                sb.Append('{');
                sb.Append($"\"at\":\"{System.DateTime.UtcNow:o}\",");
                sb.Append($"\"renderers\":{_lastRendererCount},");
                sb.Append($"\"trisEstimate\":{_lastTriEstimate},");
                sb.Append($"\"spikeCount\":{_spikeCount},");
                sb.Append($"\"warnFrameMs\":{warnFrameMs.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
                sb.Append('}');
                File.WriteAllText(path, sb.ToString());
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[PerfBudget] report write failed: {ex.Message}");
            }
        }
#endif
    }
}
