using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Areenan viimeistelyt (ei rakenna mitään uudelleen, ajettavissa uudelleen): kadun ovien syvyys, Sohvi tiskin taakse, katsomon himmennys + valokeila kehään.
/// Valikko tai komentorivi: -executeMethod BeatEmUpSetup.RunArenaFixesBatch.</summary>
public static partial class BeatEmUpSetup
{
#if TF_DEV_MENUS
    [MenuItem("Beat em up/437. Las Vegas: areenan viimeistelyt (ovet, Sohvi, himmennys, kehän valo)", false, 437)]
#endif
    static void ArenaFixes()
    {
        if (PlayModeBlocked()) return;
        const string path = "Assets/Scenes/Areas/Vegas.unity";
        var scene = EditorSceneManager.GetSceneByPath(path);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); openedHere = true; }
        try
        {
            var log = new System.Collections.Generic.List<string>();
            // 1) kadun ovet: kehote vasta seinän vieressä (syvyys 0,7)
            int nd = 0;
            foreach (var d in Object.FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => d != null && d.gameObject.scene == scene && d.here != null && d.here.areaName == "Vegasin katu" && d.onGround && d.groundHalfDepth > 0.7f))
            { d.groundHalfDepth = 0.7f; EditorUtility.SetDirty(d); nd++; }
            log.Add("ovia kavennettu: " + nd);

            // 2) Sohvi matalammaksi tiskin taakse (tiskin etuosan mukaan, ei toistoa)
            var strip = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.gameObject.scene == scene && r.name == "Baaritiskin etuosa");
            var sohvi = Object.FindObjectsByType<Dancer>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.gameObject.scene == scene && c.name == "Sohvi (WTF-areena)");
            if (strip != null && sohvi != null)
            {
                var p = sohvi.transform.position; p.y = strip.transform.position.y - 88f / strip.sprite.pixelsPerUnit; sohvi.transform.position = p; EditorUtility.SetDirty(sohvi.transform);
                log.Add("Sohvi laskettu");
            }
            else log.Add("Sohvia tai tiskin etuosaa ei löytynyt (aja 432)");

            // 3) katsomo: himmennys + valo kehään
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "WTF-areenan katsomo");
            if (root != null)
            {
                var dim = new Color(0.5f, 0.5f, 0.56f, 1f);
                SpriteRenderer a2 = null, a3 = null; int maxOrder = -99999;
                foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (r.name == "Kehän etuosa" || r.name == "Kehän valo") continue;
                    if (r.name.StartsWith("Areena") || r.name.StartsWith("Yleisö")) { r.color = dim; maxOrder = Mathf.Max(maxOrder, r.sortingOrder); EditorUtility.SetDirty(r); }
                    if (r.name == "Areena 2") a2 = r; if (r.name == "Areena 3") a3 = r;
                }
                foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.gameObject.scene == scene && r.name.Contains("(yleisö)")))
                { r.color = new Color(0.62f, 0.62f, 0.68f, 1f); EditorUtility.SetDirty(r); }
                foreach (var o in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Kehän valo").ToArray()) Object.DestroyImmediate(o.gameObject);
                if (a2 != null && a3 != null)
                {
                    float x0 = a2.bounds.min.x + 1520f / 5120f * a2.bounds.size.x, x1 = a3.bounds.min.x + 3680f / 5120f * a3.bounds.size.x;
                    float h = a2.bounds.size.y, top = a2.bounds.max.y;
                    float yc = top - 1500f / 2880f * h;
                    var go = new GameObject("Kehän valo"); go.transform.SetParent(root.transform, false);
                    go.transform.position = new Vector3((x0 + x1) * 0.5f, yc, 0f);
                    var sp = go.AddComponent<ArenaSpot>();
                    sp.size = new Vector2((x1 - x0) * 1.35f, h * 0.55f); sp.color = new Color(1f, 0.9f, 0.72f, 0.45f); sp.sortingOrder = maxOrder + 1;
                    EditorUtility.SetDirty(sp);
                    log.Add("katsomo himmennetty, valo kehään");
                }
                else log.Add("Areena 2/3 ei löytynyt");
            }
            else log.Add("Katsomoa ei löytynyt (aja 434)");
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Info("Areenan viimeistelyt: " + string.Join("; ", log));
        }
        finally { if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true); }
    }

    public static void RunArenaFixesBatch() { batch = true; try { Step("437 areenan viimeistelyt", ArenaFixes); } finally { batch = false; } }
}
