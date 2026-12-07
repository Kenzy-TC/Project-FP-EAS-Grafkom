using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] ProfilerRecorder wrapper for the in-game F3 overlay and the automated benchmark.
    /// Render counters (batches, SetPass, triangles ...) are only reported in the Editor and Development builds;
    /// in a Release build they read as invalid and are written as "n/a".</summary>
    public class PerfStats : System.IDisposable
    {
        public static readonly (string label, ProfilerCategory cat, string name, bool mem)[] Counters =
        {
            ("Batches", ProfilerCategory.Render, "Batches Count", false),
            ("SetPass", ProfilerCategory.Render, "SetPass Calls Count", false),
            ("DrawCalls", ProfilerCategory.Render, "Draw Calls Count", false),
            ("Triangles", ProfilerCategory.Render, "Triangles Count", false),
            ("Vertices", ProfilerCategory.Render, "Vertices Count", false),
            ("ShadowCasters", ProfilerCategory.Render, "Shadow Casters Count", false),
            ("TotalMemMB", ProfilerCategory.Memory, "Total Used Memory", true),
            ("GfxMemMB", ProfilerCategory.Memory, "Gfx Used Memory", true),
        };

        private readonly ProfilerRecorder[] _rec;
        public PerfStats()
        {
            _rec = new ProfilerRecorder[Counters.Length];
            for (int i = 0; i < Counters.Length; i++) _rec[i] = ProfilerRecorder.StartNew(Counters[i].cat, Counters[i].name);
        }

        public bool Valid(int i) => _rec[i].Valid;
        public double Value(int i)
        {
            if (!_rec[i].Valid) return double.NaN;
            double v = _rec[i].LastValue;
            return Counters[i].mem ? v / (1024.0 * 1024.0) : v;
        }

        public void Dispose() { foreach (var r in _rec) r.Dispose(); }

        /// <summary>Running frame-time statistics.</summary>
        public class FrameSampler
        {
            private readonly List<float> _ms = new List<float>(4096);
            private readonly double[] _sum = new double[Counters.Length];
            private readonly int[] _n = new int[Counters.Length];
            public void Clear() { _ms.Clear(); System.Array.Clear(_sum, 0, _sum.Length); System.Array.Clear(_n, 0, _n.Length); }
            public void Add(float dtSeconds, PerfStats s)
            {
                _ms.Add(dtSeconds * 1000f);
                for (int i = 0; i < Counters.Length; i++) { double v = s.Value(i); if (!double.IsNaN(v)) { _sum[i] += v; _n[i]++; } }
            }
            public int Frames => _ms.Count;
            public float AvgMs { get { double t = 0; foreach (var m in _ms) t += m; return _ms.Count > 0 ? (float)(t / _ms.Count) : 0f; } }
            public float AvgFps => AvgMs > 0f ? 1000f / AvgMs : 0f;
            /// <summary>"1% low" FPS: average FPS of the slowest 1% of frames.</summary>
            public float LowFps
            {
                get
                {
                    if (_ms.Count == 0) return 0f;
                    var sorted = new List<float>(_ms); sorted.Sort(); sorted.Reverse();
                    int k = Mathf.Max(1, sorted.Count / 100); double t = 0; for (int i = 0; i < k; i++) t += sorted[i];
                    return (float)(1000.0 / (t / k));
                }
            }
            public string Avg(int i) => _n[i] > 0 ? (_sum[i] / _n[i]).ToString(Counters[i].mem ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) : "n/a";
        }
    }
}
