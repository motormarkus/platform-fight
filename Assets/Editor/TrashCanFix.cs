using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Roskapöntöt takaisin seinän viereen samalle linjalle kuin tynnyrit ja laatikot (y = kävelyalueen yläraja − 0,16…0,28). Toimii avoimissa sceneissä, ei vaadi Unityn sulkemista. Voi ajaa uudelleen.</summary>
public static class TrashCanFix
{
    // Valikko poistettu käytöstä 9.12.2026: kaava (yläraja − 0,16) nosti Bricktownin pöntöt tynnyreiden linjalta (-1,05) leijumaan (-0,59).
    // [MenuItem("Total Fist/Korjaa roskisten korkeus")]
    static void Fix()
    {
        if (EditorApplication.isPlaying) { Debug.Log("[Roskis] lopeta Play ensin"); return; }
        var areas = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int n = 0;
        foreach (var c in Object.FindObjectsByType<Crate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.lidSprite == null) continue;
            var p = c.transform.position;
            Area a = areas.Where(z => z.gameObject.scene == c.gameObject.scene && p.x >= z.walkMinX && p.x <= z.walkMaxX).OrderBy(z => Mathf.Abs(z.maxDepthY)).FirstOrDefault()
                     ?? areas.Where(z => z.gameObject.scene == c.gameObject.scene).FirstOrDefault();
            if (a == null) continue;
            float d = Mathf.Abs(Mathf.Sin(p.x * 12.9898f)) * 0.6f;   // pieni vaihtelu, sama jokaisella ajolla
            float y = a.MaxDepthAtX(p.x, a.maxDepthY) - 0.16f - 0.12f * d;
            Undo.RecordObject(c.transform, "Roskis");
            c.transform.position = new Vector3(p.x, y, p.z); n++;
            EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        }
        foreach (var s in Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isDirty)) EditorSceneManager.SaveScene(s);
        Debug.Log("[Roskis] " + n + " pönttöä siirretty alas (y = yläraja − 0,16…0,28). Scenet tallennettu.");
    }
}
