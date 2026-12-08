using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// Mittaa pelin käynnistyksen: valikko Total Fist / Mittaa pelin käynnistys (Profiler) laittaa Profilerin päälle, käynnistää pelin ja sulkee sen
/// 70 s kuluttua. Sen jälkeen tulos luetaan ja tallennetaan tiedostoon output/startup_profile.txt (hitaimmat kohdat: kuka ja kuinka kauan).
/// Älä paina mitään pelissä mittauksen aikana (otsikkovalikko saa jäädä auki).
/// </summary>
[InitializeOnLoad]
public static class StartupProfile
{
    const string Flag = "TF_StartupProfile", RawPath = "output/startup_profile.raw", OutPath = "output/startup_profile.txt";
    const double Seconds = 8.0;
    static double startedAt;

    static StartupProfile()
    {
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += Tick;
        if (SessionState.GetInt(Flag, 0) == 1 && EditorApplication.isPlaying) startedAt = EditorApplication.timeSinceStartup;
    }

    [MenuItem("Total Fist/Mittaa pelin käynnistys (Profiler)")]
    static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.Log("[Profiler] Lopeta peli ensin."); return; }
        Directory.CreateDirectory("output");
        if (File.Exists(RawPath)) File.Delete(RawPath);
        Profiler.logFile = RawPath; Profiler.enableBinaryLog = true; Profiler.maxUsedMemory = 1024 * 1024 * 1024;
        Profiler.enabled = true;
        SessionState.SetInt(Flag, 1);
        Debug.Log("[Profiler] Mittaus alkaa: peli käynnistyy ja sulkeutuu itsestään " + Seconds + " s kuluttua. Älä paina mitään.");
        EditorApplication.isPlaying = true;
    }

    static void OnState(PlayModeStateChange s)
    {
        if (SessionState.GetInt(Flag, 0) != 1) return;
        if (s == PlayModeStateChange.EnteredPlayMode) startedAt = EditorApplication.timeSinceStartup;
        if (s == PlayModeStateChange.EnteredEditMode) { EditorApplication.delayCall += Finish; }
    }

    static void Tick()
    {
        if (SessionState.GetInt(Flag, 0) != 1 || !EditorApplication.isPlaying || startedAt <= 0) return;
        if (EditorApplication.timeSinceStartup - startedAt > Seconds) { startedAt = 0; EditorApplication.isPlaying = false; }
    }

    static void Finish()
    {
        SessionState.SetInt(Flag, 0);
        Profiler.enabled = false; Profiler.enableBinaryLog = false;
        try { Analyze(); }
        catch (System.Exception e) { Debug.LogError("[Profiler] Analyysi epäonnistui: " + e); }
    }

    /// Näytteet ovat syvyysjärjestyksessä: GetSampleChildrenSequenceCount = kaikkien jälkeläisten määrä, josta saadaan vanhempi ja syvyys.
    static void Structure(RawFrameDataView v, out int[] parent, out int[] depth)
    {
        int n = v.sampleCount; parent = new int[n]; depth = new int[n];
        var ends = new List<int>(); var idxs = new List<int>();
        for (int i = 0; i < n; i++)
        {
            while (ends.Count > 0 && i > ends[ends.Count - 1]) { ends.RemoveAt(ends.Count - 1); idxs.RemoveAt(idxs.Count - 1); }
            parent[i] = idxs.Count > 0 ? idxs[idxs.Count - 1] : -1; depth[i] = idxs.Count;
            int c = v.GetSampleChildrenCount(i);
            if (c > 0) { ends.Add(i + c); idxs.Add(i); }
        }
    }

    class Agg { public double self; public int count; public double maxIncl; }

    static void Analyze()
    {
        ProfilerDriver.LoadProfile(RawPath, false);
        int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
        var sb = new StringBuilder();
        var frames = new List<(int idx, float ms)>();
        for (int i = first; i <= last; i++)
            using (var v = ProfilerDriver.GetRawFrameDataView(i, 0)) { if (v.valid) frames.Add((i, v.frameTimeMs)); }
        sb.AppendLine("Kuvia " + frames.Count + ", yhteensä " + frames.Sum(f => f.ms).ToString("0") + " ms");
        var slow = frames.Where(f => f.ms > 300f).OrderByDescending(f => f.ms).ToList();
        sb.AppendLine("Hitaat kuvat (>300 ms): " + string.Join(", ", slow.Take(15).Select(f => "#" + f.idx + "=" + f.ms.ToString("0"))));
        var agg = new Dictionary<string, Agg>();
        foreach (var f in slow)
            using (var v = ProfilerDriver.GetRawFrameDataView(f.idx, 0))
            {
                int n = v.sampleCount;
                // self = incl - suorien lasten incl
                Structure(v, out var parent, out _);
                var self = new double[n]; for (int i = 0; i < n; i++) self[i] = v.GetSampleTimeMs(i);
                for (int i = 0; i < n; i++) if (parent[i] >= 0) self[parent[i]] -= v.GetSampleTimeMs(i);
                for (int i = 0; i < n; i++)
                {
                    string name = v.GetSampleName(i);
                    if (!agg.TryGetValue(name, out var a)) agg[name] = a = new Agg();
                    a.self += self[i]; a.count++; a.maxIncl = System.Math.Max(a.maxIncl, v.GetSampleTimeMs(i));
                }
            }
        sb.AppendLine("\n=== Eniten omaa aikaa (hitaiden kuvien summa, ms) ===");
        foreach (var kv in agg.OrderByDescending(k => k.Value.self).Take(60))
            sb.AppendLine(kv.Value.self.ToString("0").PadLeft(8) + " ms  x" + kv.Value.count.ToString().PadRight(6) + " (suurin yksittäinen " + kv.Value.maxIncl.ToString("0") + ")  " + kv.Key);
        // hitaimman kuvan puu
        if (slow.Count > 0)
        {
            sb.AppendLine("\n=== Hitaimman kuvan (#" + slow[0].idx + ", " + slow[0].ms.ToString("0") + " ms) puu, yli 250 ms ===");
            using (var v = ProfilerDriver.GetRawFrameDataView(slow[0].idx, 0))
            {
                Structure(v, out _, out var depth);
                for (int i = 0; i < v.sampleCount; i++)
                {
                    double incl = v.GetSampleTimeMs(i);
                    if (incl >= 250) sb.AppendLine(new string(' ', System.Math.Min(depth[i], 30) * 2) + incl.ToString("0") + " ms  " + v.GetSampleName(i));
                }
            }
        }
        File.WriteAllText(OutPath, sb.ToString());
        Debug.Log("[Profiler] Valmis: " + OutPath);
    }
}
