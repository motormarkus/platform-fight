using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Valikko 444 (9.12.2026): Kalapudas
/// 1) terassin oikeaan päähän ovi takaisin baariin (ennen ulos pääsi vain vasemmasta päästä),
/// 2) yläbaarin ja Välitien ravintolan baarin hahmot pienemmiksi (actorScale 1,6 -> 1,25), terassi samaan kokoon (oli 1 = liian pieni).
/// Tallentaa Kalapudaksen ja ottaa tarkistuskuvat output/baari_koko_*.png (sankari keskisyvyydellä).
/// Batch (Unity kiinni): -executeMethod KalapudasFix444.RunBatch</summary>
public static class KalapudasFix444
{
    public const float BarActorScale = 1.25f;
    /// Baarit ja terassi samaan kokoon (terassilla hahmo oli liian pieni, baareissa liian iso).
    static readonly string[] BarAreas = { "Kalapudas yläbaari", "Kalapudas Välitie: ravintolan baari", "Kalapudas terassi" };
    const string ScenePath = "Assets/Scenes/Areas/Kalapudas.unity";

    /// Ajetaan vain listasta Total Fist / ★ Aja odottavat valikot (RunPending), ei omaa valikkoa.
    public static void RunPendingStep() { Debug.Log("[444] " + Run()); }

    public static void RunBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        Debug.Log("[444] " + Run());
    }

    static string Run()
    {
        var kal = SceneManager.GetSceneByPath(ScenePath);
        bool opened = false;
        if (!kal.isLoaded) { kal = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
        var areas = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(a => a.gameObject.scene == kal).ToArray();
        string rep = "";
        // 1) terassin oikea ovi
        var ter = areas.FirstOrDefault(a => a.areaName == "Kalapudas terassi");
        var yla = areas.FirstOrDefault(a => a.areaName == "Kalapudas yläbaari");
        var back = Object.FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(d => d.gameObject.scene == kal && d.name == "Kalapudas terassi: takaisin baariin");
        if (ter == null || yla == null || back == null) rep += "Terassia, yläbaaria tai terassin paluuovea ei löytynyt. ";
        else
        {
            const string rn = "Kalapudas terassi: takaisin baariin (oikea pää)";
            foreach (var old in Object.FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => d.gameObject.scene == kal && d.name == rn).ToArray()) Object.DestroyImmediate(old.gameObject);
            var d = Object.Instantiate(back.gameObject, back.transform.parent).GetComponent<Door>();
            d.name = rn;
            d.transform.position = new Vector3(ter.walkMaxX - 1.0f, back.transform.position.y, back.transform.position.z);
            d.prompt = back.prompt; d.here = ter; d.target = yla; d.spawnPoint = back.spawnPoint;
            EditorUtility.SetDirty(d.gameObject);
            rep += string.Format("Terassi: oikea ovi x {0:0.0} (kävelyalue {1:0.0}–{2:0.0}), vie baariin kuten vasen ovi. ", d.transform.position.x, ter.walkMinX, ter.walkMaxX);
        }
        // 2) baarien hahmojen koko
        foreach (var n in BarAreas)
        {
            var a = areas.FirstOrDefault(z => z.areaName == n);
            if (a == null) { rep += n + " ei löytynyt. "; continue; }
            rep += n + " actorScale " + a.actorScale.ToString("0.00") + " -> " + BarActorScale.ToString("0.00") + ". ";
            a.actorScale = BarActorScale; EditorUtility.SetDirty(a);
        }
        // 3) baarien Sohvit samaan kokoon (1,6 -> 1,25), kuvan alareuna pysyy tiskin takareunassa
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => t.gameObject.scene == kal && (t.name == "Sohvi (yläbaari)" || t.name == "Sohvi (Välitie: ravintolan baari)")))
        {
            ScaleKeepBottom(t, BarActorScale); EditorUtility.SetDirty(t);
            rep += t.name + " skaala " + BarActorScale.ToString("0.00") + string.Format(System.Globalization.CultureInfo.InvariantCulture, " (y {0:0.000}). ", t.position.y);
        }
        EditorSceneManager.MarkSceneDirty(kal); EditorSceneManager.SaveScene(kal);
        rep += Shots(areas, kal);
        if (opened) EditorSceneManager.CloseScene(kal, true);
        return rep + "Tallennettu. Ajamatta pelissä.";
    }

    /// Skaalaa hahmon (x-suunnan etumerkki säilyy) niin, että sen kuvien alareuna jää samalle korkeudelle.
    public static void ScaleKeepBottom(Transform t, float s)
    {
        float Bottom() { var rs = t.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.sprite != null).ToArray(); return rs.Length > 0 ? rs.Min(r => r.bounds.min.y) : t.position.y; }
        float before = Bottom();
        t.localScale = new Vector3(Mathf.Sign(t.localScale.x) * s, s, 1f);
        t.position += new Vector3(0f, before - Bottom(), 0f);
    }

    /// Kuvat: sankarin kopio baarin keskisyvyydelle (keho x actorScale kuten PlayerController), lähin vihu samaan kuvaan.
    static string Shots(Area[] areas, Scene kal)
    {
        var pl = Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (pl == null) return "Sankaria ei löytynyt kuviin. ";
        Directory.CreateDirectory("output");
        var camGo = new GameObject("TmpCam"); SceneManager.MoveGameObjectToScene(camGo, kal); var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = -50; cam.farClipPlane = 50;
        string rep = ""; int i = 0;
        foreach (var n in BarAreas)
        {
            var a = areas.FirstOrDefault(z => z.areaName == n); if (a == null) continue;
            var sohvi = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name.StartsWith("Sohvi (") && t.gameObject.scene == kal && t.position.x > a.walkMinX - 5 && t.position.x < a.walkMaxX + 5);
            float x = sohvi != null ? sohvi.position.x + 2.5f : (a.walkMinX + a.walkMaxX) * 0.5f;
            var g = Object.Instantiate(pl.gameObject); SceneManager.MoveGameObjectToScene(g, kal); g.SetActive(true);
            var pc = g.GetComponent<PlayerController>();
            g.transform.position = new Vector3(x, Mathf.Lerp(a.maxDepthY, a.minDepthY, 0.4f), 0f);
            pc.body.transform.localScale = new Vector3(pc.body.transform.localScale.x * a.actorScale, pc.body.transform.localScale.y * a.actorScale, 1f);
            cam.orthographicSize = a.camSize;
            float cx = Mathf.Clamp(x, a.camMinX, a.camMaxX), cy = Mathf.Lerp(a.maxDepthY, a.minDepthY, 0.5f) + a.camSize * 0.45f + 1.0f;
            cam.transform.position = new Vector3(cx, cy, -10f);
            var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            File.WriteAllBytes("output/baari_koko_" + i + ".png", tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[444] baari_koko_{0} {1}: sankari {2},{3} keho {4} cam {5},{6} size {7}", i, n, x, g.transform.position.y, pc.body.transform.localScale.y, cx, cy, a.camSize));
            Object.DestroyImmediate(g);
            i++;
        }
        Object.DestroyImmediate(camGo);
        return "Kuvat output/baari_koko_0..2.png (yläbaari, ravintolan baari, terassi). ";
    }
}
