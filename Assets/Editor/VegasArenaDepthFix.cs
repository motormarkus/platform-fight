using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Areenan kohdan takaraja kadun tavalliseksi (hahmo pääsi kävelemään areenan seinälle). Ei rakenna mitään uudelleen.
/// Valikko tai komentorivi: -executeMethod BeatEmUpSetup.RunArenaDepthFixBatch.</summary>
public static partial class BeatEmUpSetup
{
#if TF_DEV_MENUS
    [MenuItem("Beat em up/430b. Las Vegas: areenan takaraja kadun tasolle (ei seinälle)", false, 4301)]
#endif
    static void FixArenaDepth()
    {
        if (PlayModeBlocked()) return;
        const string path = "Assets/Scenes/Areas/Vegas.unity";
        var scene = EditorSceneManager.GetSceneByPath(path);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); openedHere = true; }
        try
        {
            var street = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a != null && a.gameObject.scene == scene && a.areaName == "Vegasin katu");
            var motelRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Vegasin motelli");
            var motel = motelRoot != null ? motelRoot.GetComponent<SiteLevels>() : null;
            if (street == null || motel == null || street.depthLimits == null || street.depthLimits.Length == 0) { Info("Katu tai motelli puuttuu."); return; }
            float basey = street.depthLimits[0].y; int n = 0;
            var dl = street.depthLimits;
            for (int i = 1; i < dl.Length; i++)
                if (dl[i].x > motel.zoneMaxX + 0.01f && dl[i].y > basey + 0.01f) { dl[i].y = basey; n++; }
            street.depthLimits = dl;
            EditorUtility.SetDirty(street);
            // areenan ovi kadulla ja aulan paluuovi: ne oli sijoitettu korkean takarajan mukaan (y ~ 26), joten oveen ei päässyt
            int nd = 0;
            foreach (var d in Object.FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => d != null && d.gameObject.scene == scene))
            {
                if (d.name == "Vegas: areenan ovet sisään")
                {
                    var q = d.transform.position; q.y = street.MaxDepthAtX(q.x, street.maxDepthY) - 0.3f; d.transform.position = q; EditorUtility.SetDirty(d); nd++;
                }
                else if (d.name == "Vegas: areenan aulasta kadulle")
                {
                    float sx = d.spawnPoint.x;
                    d.spawnPoint = new Vector2(sx, Mathf.Lerp(street.MaxDepthAtX(sx, street.maxDepthY), street.minDepthY, 0.12f)); EditorUtility.SetDirty(d); nd++;
                }
            }
            n += nd;
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Info("Areenan takaraja korjattu (" + n + " pistettä, raja " + basey.ToString("0.00") + ").");
        }
        finally { if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true); }
    }

    public static void RunArenaDepthFixBatch() { batch = true; try { Step("430b areenan takaraja", FixArenaDepth); } finally { batch = false; } }
}
