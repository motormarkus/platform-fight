using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>Latausaikojen staattinen tarkastus: valikko Total Fist / Latausauditointi tai -executeMethod LoadAudit.RunBatch. Tulos: output/load_audit.txt.</summary>
public static class LoadAudit
{
    [MenuItem("Total Fist/Latausauditointi (raskaat kuvat ja latausriskit)")]
    public static void Run() { RunBatch(); }

    public static void RunBatch()
    {
        var sb = new StringBuilder();
        // A: kuvat, joiden muistikoko suuri
        var rows = new System.Collections.Generic.List<(long mb, string path, string dim, bool res)>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t == null) continue;
            long bytes = Profiler.GetRuntimeMemorySizeLong(t);
            rows.Add((bytes, p, t.width + "x" + t.height, p.Contains("/Resources/")));
            Resources.UnloadAsset(t);
        }
        sb.AppendLine("=== A. Resources-kansion kuvat > 16 Mt muistissa (ladataan Resources.Load:lla kesken pelin) ===");
        foreach (var r in rows.Where(r => r.res && r.mb > 16L * 1048576).OrderByDescending(r => r.mb))
            sb.AppendLine((r.mb / 1048576) + " Mt  " + r.dim + "  " + r.path);
        sb.AppendLine("Resources yhteensä muistissa: " + (rows.Where(r => r.res).Sum(r => r.mb) / 1048576) + " Mt");
        sb.AppendLine();
        sb.AppendLine("=== B. Muut kuvat > 64 Mt muistissa ===");
        foreach (var r in rows.Where(r => !r.res && r.mb > 64L * 1048576).OrderByDescending(r => r.mb))
            sb.AppendLine((r.mb / 1048576) + " Mt  " + r.dim + "  " + r.path);
        sb.AppendLine();

        // C: skriptit
        var rtInit = new Regex(@"RuntimeInitializeOnLoadMethod");
        sb.AppendLine("=== C1. Ajonaikaiset alustukset (RuntimeInitializeOnLoadMethod), joissa ladataan resursseja ===");
        foreach (var f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(f);
            for (int i = 0; i < lines.Length; i++)
            {
                if (!rtInit.IsMatch(lines[i])) continue;
                int end = System.Math.Min(lines.Length, i + 40);
                var hits = Enumerable.Range(i, end - i).Where(k => Regex.IsMatch(lines[k], @"Resources\.Load|Sprite\.Create|LoadSceneAsync|new Texture2D")).ToList();
                if (hits.Count > 0) sb.AppendLine(f + ":" + (i + 1) + "  -> " + hits.Count + " latausta (esim. rivi " + (hits[0] + 1) + ")");
            }
        }
        sb.AppendLine();
        sb.AppendLine("=== C2. Sprite.Create ilman FullRect (tiukka verkko hidastaa isoilla kuvilla) ===");
        foreach (var f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(f);
            for (int i = 0; i < lines.Length; i++)
                if (lines[i].Contains("Sprite.Create(") && !lines[i].Contains("FullRect")) sb.AppendLine(f + ":" + (i + 1));
        }
        sb.AppendLine();
        sb.AppendLine("=== C3. Synkroninen Resources.Load Awake/Start/OnEnable-metodissa (tiedostoittain, määrä) ===");
        foreach (var f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            var txt = File.ReadAllText(f);
            int n = 0;
            foreach (Match m in Regex.Matches(txt, @"void\s+(Awake|Start|OnEnable)\s*\(\)\s*\{"))
            {
                int depth = 0, j = m.Index + m.Length - 1;
                int s = j;
                for (; j < txt.Length; j++) { if (txt[j] == '{') depth++; else if (txt[j] == '}' && --depth == 0) break; }
                n += Regex.Matches(txt.Substring(s, j - s), @"Resources\.Load(?!Async)").Count;
            }
            if (n > 0) sb.AppendLine(n + "  " + f);
        }
        sb.AppendLine();

        // D: scenet
        sb.AppendLine("=== D. Scenet (tiedostokoko) ===");
        foreach (var f in Directory.GetFiles("Assets/Scenes", "*.unity", SearchOption.AllDirectories).OrderByDescending(f => new FileInfo(f).Length))
            sb.AppendLine((new FileInfo(f).Length / 1048576) + " Mt  " + f);
        Directory.CreateDirectory("output");
        File.WriteAllText("output/load_audit.txt", sb.ToString());
        Debug.Log("[LoadAudit] valmis: output/load_audit.txt");
    }
}
