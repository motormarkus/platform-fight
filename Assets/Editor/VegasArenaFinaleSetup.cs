using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Valikko 441: WTF-areenan finaali. Kun hero on voittanut kehän voittajan (tai kaikki väliin menossa), kehään tulee kovia vihuja aalloittain:
/// 1. Don + Tankki-Tony, 2. Lätkäfani + Tom. Ei perusporukkaa. Vihut ovat piilossa olevia kopioita Vegasin omista vihuista (aja ensin 380, 383 ja 435 sekä
/// Vegasin baarin Tom ja Lätkäfani). Palkinto (Muurin lippu) tulee vasta viimeisen aallon jälkeen; hävitessä herää kehän edessä ja aalto alkaa alusta.
/// Komentorivi: -executeMethod BeatEmUpSetup.RunArenaFinaleBatch (Unityn pitää olla kiinni).
/// </summary>
public static partial class BeatEmUpSetup
{
    public static void RunArenaFinaleBatch() { batch = true; try { Step("441 areenan finaali", AddArenaFinale); } finally { batch = false; } }

#if TF_DEV_MENUS
    [MenuItem("Beat em up/441. Las Vegas: WTF-areenan finaali (Don + Tankki-Tony, Lätkäfani + Tom kehään)", false, 441)]
#endif
    static void AddArenaFinale()
    {
        if (PlayModeBlocked()) return;
        if (!System.IO.File.Exists(VegasScenePath)) { Info("Aja ensin valikko 376 (Vegas)."); return; }
        var scene = EditorSceneManager.GetSceneByPath(VegasScenePath);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(VegasScenePath, OpenSceneMode.Additive); openedHere = true; }
        try
        {
            var matchRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "WTF-areenan ottelu");
            var m = matchRoot != null ? matchRoot.GetComponent<RingMatch>() : null;
            if (m == null) { Info("WTF-areenan ottelu puuttuu: aja valikko 435."); return; }
            foreach (var old in matchRoot.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name == "Areenan finaali").Select(t => t.gameObject).ToArray()) Undo.DestroyObjectImmediate(old);

            var all = Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(e => e != null && e.gameObject.scene == scene && !e.transform.IsChildOf(matchRoot.transform)).ToArray();
            Enemy Find(string name, System.Func<Enemy, bool> extra = null) => all.FirstOrDefault(e => e.displayName == name && e.guardOf == null && (extra == null || extra(e)));
            var don = Find("Don");
            var tony = Find("Tankki-Tony", e => e.transform.parent != null && e.transform.parent.name.StartsWith("Tankki-Tonyt"));
            var latka = Find("Lätkäfani");
            var tom = Find("Tom");
            var missing = new[] { (don, "Don (valikko 383)"), (tony, "Tankki-Tony (380)"), (latka, "Lätkäfani (Vegasin baari/kasino)"), (tom, "Tom (Vegasin baari)") }.Where(x => x.Item1 == null).Select(x => x.Item2).ToArray();
            if (missing.Length > 0) { Info("Vegasista puuttuu malli: " + string.Join(", ", missing)); return; }

            var root = new GameObject("Areenan finaali");
            root.transform.SetParent(matchRoot.transform, false);
            Undo.RegisterCreatedObjectUndo(root, "Areenan finaali");

            Enemy Clone(Enemy src, string name)
            {
                var go = Object.Instantiate(src.gameObject, root.transform);
                go.name = "Finaali: " + name;
                var e = go.GetComponent<Enemy>();
                e.guardOf = null; e.guards = null; e.talksWhenCalm = false; e.wanderMinX = 0f; e.wanderMaxX = 0f;
                var tb = go.GetComponent<TomBrain>();
                if (tb != null) { tb.wakeAfterSeconds = 0f; tb.wanderMinX = 0f; tb.wanderMaxX = 0f; tb.liftsWeights = false; tb.attacksEveryone = false; }
                e.sparring = true; e.sparBelt = false; e.stayOnLevel = true;
                go.SetActive(false);
                EditorUtility.SetDirty(e);
                return e;
            }

            var cd = Clone(don, "Don"); var ct = Clone(tony, "Tankki-Tony"); var cl = Clone(latka, "Lätkäfani"); var cm = Clone(tom, "Tom");
            m.finale = new[]
            {
                new RingMatch.FinaleWave { title = "DON & TANKKI-TONY ENTER THE RING!", sub = "Kaksi kovaa kerralla", fighters = new[] { cd, ct }, spots = new[] { m.cornerB, m.cornerA } },
                new RingMatch.FinaleWave { title = "LÄTKÄFANI & TOM STEP IN!", sub = "Viimeinen aalto", fighters = new[] { cl, cm }, spots = new[] { m.cornerB, m.cornerA } },
            };
            EditorUtility.SetDirty(m);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Info("WTF-areenan finaali lisätty: kun voitat kehän voittajan (tai kaikki väliin menossa), kehään tulee 1) Don + Tankki-Tony ja 2) Lätkäfani + Tom (piilotettuja kopioita Vegasin vihuista, omat elämänsä). " +
                 "Aaltojen välissä pieni huilaus (+35 % elämää). Hävitessä heräät kehän edestä ja aalto alkaa alusta. Muurin lippu tulee vasta viimeisen aallon jälkeen. Ajamatta Unityssä.");
        }
        finally { if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true); }
    }
}
