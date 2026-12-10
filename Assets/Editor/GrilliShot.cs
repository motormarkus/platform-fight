using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Batch (Unity kiinni): 1) Bricktownin roskapöntöistä joka toinen pois (11 -> 6), SampleScene tallennetaan.
/// 2) Kuva Kalapudaksen grillistä hahmot pelin koossa (alueen actorScale) -> output/grilli_hahmot_*.png. Kalapudasta ei tallenneta.</summary>
public static class GrilliShot
{
    public static void HalveTrashBatch()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var cans = Object.FindObjectsByType<Crate>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.lidSprite != null && c.gameObject.scene == scene).OrderBy(c => c.transform.position.x).ToList();
        int removed = 0;
        for (int i = 1; i < cans.Count; i += 2) { Debug.Log("[Roskis] pois x=" + cans[i].transform.position.x); Object.DestroyImmediate(cans[i].gameObject); removed++; }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("[Roskis] " + cans.Count + " -> " + (cans.Count - removed) + " pönttöä");
    }

    /// <summary>Grillin hahmot 20 % pienemmiksi (actorScale 2 -> 1,6, Sohvi 2 -> 1,6) ja Sohvi taaemmas (y + SOHVI_DY). Tallentaa Kalapudaksen ja ottaa kuvat.</summary>
    public static void ResizeAndShotBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var kal = EditorSceneManager.OpenScene("Assets/Scenes/Areas/Kalapudas.unity", OpenSceneMode.Additive);
        var grill = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(a => a.areaName == "Kalapudas grilli");
        grill.actorScale = 1.6f; EditorUtility.SetDirty(grill);
        float dy = float.Parse(System.Environment.GetEnvironmentVariable("SOHVI_DY") ?? "0.5", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Sohvi (grilli)" && t.gameObject.scene == kal))
        {
            t.localScale = new Vector3(Mathf.Sign(t.localScale.x) * 1.6f, 1.6f, 1f);
            var sx = System.Environment.GetEnvironmentVariable("SOHVI_X");
            float nx = sx != null ? float.Parse(sx, System.Globalization.CultureInfo.InvariantCulture) : t.position.x;
            t.position = new Vector3(nx, -0.26f + dy, t.position.z);
            EditorUtility.SetDirty(t);
            Debug.Log("[Kuva] Sohvi nyt " + t.position + " skaala " + t.localScale);
        }
        EditorSceneManager.MarkSceneDirty(kal); EditorSceneManager.SaveScene(kal);
        ShotBatch();
    }

    /// <summary>Yläbaari ja Välitien ravintolan baari: actorScale 1,6, Sohvi 1,6 (paikka env SOHVI_YLA / SOHVI_VBAR = "x,y", muuten ennallaan).
    /// Tallentaa Kalapudaksen ja ottaa kuvan Sohvin kohdalta: output/sohvi_&lt;alue&gt;.png (+ lokiin kameran tiedot pikselimittausta varten).</summary>
    public static void BarsBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var kal = EditorSceneManager.OpenScene("Assets/Scenes/Areas/Kalapudas.unity", OpenSceneMode.Additive);
        var areas = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var camGo = new GameObject("TmpCam"); SceneManager.MoveGameObjectToScene(camGo, kal); var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = -50; cam.farClipPlane = 50;
        foreach (var (areaName, sohviName, env, file) in new[] { ("Kalapudas yläbaari", "Sohvi (yläbaari)", "SOHVI_YLA", "ylabaari"), ("Kalapudas Välitie: ravintolan baari", "Sohvi (Välitie: ravintolan baari)", "SOHVI_VBAR", "ravintolan_baari") })
        {
            var a = areas.FirstOrDefault(z => z.areaName == areaName);
            if (a == null) { Debug.Log("[Kuva] aluetta ei löytynyt: " + areaName); continue; }
            a.actorScale = 1.6f; EditorUtility.SetDirty(a);
            var t = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(z => z.name == sohviName && z.gameObject.scene == kal);
            if (t == null) { Debug.Log("[Kuva] Sohvia ei löytynyt: " + sohviName); continue; }
            t.localScale = new Vector3(Mathf.Sign(t.localScale.x) * 1.6f, 1.6f, 1f);
            var ev = System.Environment.GetEnvironmentVariable(env);
            if (!string.IsNullOrEmpty(ev)) { var p = ev.Split(','); t.position = new Vector3(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), 0f); }
            EditorUtility.SetDirty(t);
            cam.orthographicSize = a.camSize;
            float cx = Mathf.Clamp(t.position.x, a.camMinX, a.camMaxX), cy = t.position.y + 0.5f;
            cam.transform.position = new Vector3(cx, cy, -10f);
            var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            File.WriteAllBytes("output/sohvi_" + file + ".png", tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[Kuva] {0}: Sohvi {1},{2} cam {3},{4} size {5}", file, t.position.x, t.position.y, cx, cy, a.camSize));
        }
        Object.DestroyImmediate(camGo);
        EditorSceneManager.MarkSceneDirty(kal); EditorSceneManager.SaveScene(kal);
    }

    /// <summary>Koko alueen yleiskuva (ei tallenna): output/alue_&lt;n&gt;.png, lokiin kamera pikselimittausta varten.</summary>
    public static void WideBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var kal = EditorSceneManager.OpenScene("Assets/Scenes/Areas/Kalapudas.unity", OpenSceneMode.Additive);
        var areas = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var camGo = new GameObject("TmpCam"); SceneManager.MoveGameObjectToScene(camGo, kal); var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = -50; cam.farClipPlane = 50;
        int i = 0;
        foreach (var n in new[] { "Kalapudas yläbaari", "Kalapudas Välitie: ravintolan baari" })
        {
            var a = areas.First(z => z.areaName == n);
            float w = a.walkMaxX - a.walkMinX + 16f, cx = (a.walkMinX + a.walkMaxX) * 0.5f, cy = (a.maxDepthY + a.minDepthY) * 0.5f + 3f;
            cam.orthographicSize = Mathf.Max(w / 2f / (16f / 9f), 7f);
            cam.transform.position = new Vector3(cx, cy, -10f);
            var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            File.WriteAllBytes("output/alue_" + i + ".png", tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[Kuva] alue_{0} {1}: cam {2},{3} size {4} walk {5}..{6} depth {7}..{8}", i, n, cx, cy, cam.orthographicSize, a.walkMinX, a.walkMaxX, a.minDepthY, a.maxDepthY));
            i++;
        }
        Object.DestroyImmediate(camGo);
    }

    /// <summary>Yläbaarin tyhjät hyllyt (tiskin takana) täyteen pelin pulloja ja laseja (Rekvisiitta/pullo_*.png, pystykuva _0). Koristeita, ei poimittavia.
    /// Hyllytasot mitattu renderöinnistä 9.12.2026. Tallentaa Kalapudaksen ja ottaa kuvat output/hyllyt_*.png.</summary>
    public static void ShelvesBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var kal = EditorSceneManager.OpenScene("Assets/Scenes/Areas/Kalapudas.unity", OpenSceneMode.Additive);
        foreach (var o in kal.GetRootGameObjects().Where(g => g.name == "Yläbaarin hyllyt").ToArray()) Object.DestroyImmediate(o);
        Sprite S(string path) { string n = Path.GetFileNameWithoutExtension(path); return AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/" + path).OfType<Sprite>().First(s => s.name == n + "_0"); }
        // (kuva, sisällön korkeus px, läpinäkyvä alareuna px, korkeus hyllyllä yks). Kaikki pelin omia kuvia, solu 96 px korkea, pivot alareunassa.
        var bottles = new[] {
            (S("Rekvisiitta/pullo_sininen.png"), 57f, 4f, 0.72f), (S("Rekvisiitta/pullo_likoori.png"), 57f, 4f, 0.72f),
            (S("Rekvisiitta/pullo_vodka.png"), 57f, 4f, 0.72f), (S("Rekvisiitta/pullo_olut.png"), 57f, 4f, 0.72f),
            (S("pullo_shamppanja.png"), 80f, 2f, 0.86f), (S("pullo_shamppanja.png"), 80f, 2f, 0.86f) };   // samppanja kahdesti = yleisempi
        var tumbler = (S("Rekvisiitta/pullo_lasi_tumbler.png"), 29f, 4f, 0.34f);
        var tuoppi = (S("Rekvisiitta/pullo_lasi_tuoppi.png"), 37f, 4f, 0.42f);
        var flute = (S("pullo_lasi_shamppanja_tyhja.png"), 55f, 2f, 0.62f);
        var shelfGlasses = new[] { tumbler, tumbler, flute };
        var lowGlasses = new[] { tuoppi, tuoppi, tumbler, flute };
        // taustakuvan renderöijä hyllyn kohdalla -> pullot sen eteen, Sohvi niiden eteen
        var sohvi = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(t => t.name == "Sohvi (yläbaari)" && t.gameObject.scene == kal);
        var probe = new Vector3(9090f, 3.4f, 0f);
        var bg = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(r => r.gameObject.scene == kal && r.sprite != null && r.bounds.Contains(new Vector3(probe.x, probe.y, r.bounds.center.z)) && !r.transform.IsChildOf(sohvi))
            .OrderByDescending(r => r.sortingOrder).First();
        var sohviSr = sohvi.GetComponentsInChildren<SpriteRenderer>(true);
        Debug.Log("[Hylly] tausta " + bg.name + " layer " + bg.sortingLayerName + " order " + bg.sortingOrder + "; Sohvi orders " + string.Join(",", sohviSr.Select(r => r.sortingLayerName + ":" + r.sortingOrder)));
        int order = bg.sortingOrder + 1;
        var root = new GameObject("Yläbaarin hyllyt"); SceneManager.MoveGameObjectToScene(root, kal);
        var rnd = new System.Random(7);
        int n = 0;
        // esine seisoo hyllyn pinnalla shelfY: pivot (solun alareuna) lasketaan läpinäkyvän alareunan verran alemmas
        void Put((Sprite sp, float contentPx, float padPx, float h) it, float x, float shelfY)
        {
            var g = new GameObject(it.sp.name); g.transform.SetParent(root.transform, false);
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = it.sp; sr.sortingLayerID = bg.sortingLayerID; sr.sortingOrder = order;
            float cell = it.sp.bounds.size.y;                 // solun korkeus yksikköinä skaalalla 1
            float s = it.h / (cell * it.contentPx / 96f);
            g.transform.position = new Vector3(x, shelfY - cell * it.padPx / 96f * s, 0f);
            g.transform.localScale = new Vector3(rnd.Next(2) == 0 ? s : -s, s, 1f);
            n++;
        }
        float x0 = 9081.9f, x1 = 9109.0f;
        float[] dividers = { 9092.03f, 9103.15f };
        bool NearDivider(float x) => dividers.Any(d => Mathf.Abs(x - d) < 0.35f);
        // 1) ylähylly: pullot rivissä, välillä pieni rako
        for (float x = x0; x <= x1; x += 0.30f + (float)rnd.NextDouble() * 0.08f)
        {
            if (NearDivider(x)) continue;
            if (rnd.NextDouble() < 0.08) { x += 0.25f; continue; }
            Put(bottles[rnd.Next(bottles.Length)], x, 4.495f);
        }
        // 2) keskihylly: pullo- ja tyhjien lasien ryhmiä vuorotellen
        bool glassGroup = false;
        for (float x = x0; x <= x1;)
        {
            int cnt = 3 + rnd.Next(4);
            for (int k = 0; k < cnt && x <= x1; k++)
            {
                if (NearDivider(x)) { x += 0.4f; continue; }
                if (glassGroup) { Put(shelfGlasses[rnd.Next(shelfGlasses.Length)], x, 3.358f); x += 0.28f; }
                else { Put(bottles[rnd.Next(bottles.Length)], x, 3.358f); x += 0.32f; }
            }
            glassGroup = !glassGroup; x += 0.25f;
        }
        // 3) alataso tiskin takana: tyhjiä tuoppeja, tumblereita ja samppanjalaseja
        for (float x = x0 + 0.1f; x <= x1; x += 0.34f)
        {
            if (NearDivider(x)) continue;
            Put(lowGlasses[rnd.Next(lowGlasses.Length)], x, 2.501f);
        }
        EditorSceneManager.MarkSceneDirty(kal); EditorSceneManager.SaveScene(kal);
        Debug.Log("[Hylly] " + n + " esinettä, order " + order);
        // kuvat: lähikuva Sohvin kohdalta + koko tiski
        var camGo = new GameObject("TmpCam"); SceneManager.MoveGameObjectToScene(camGo, kal); var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = -50; cam.farClipPlane = 50;
        var shots = new[] { (9095.2f, 2.987f, 6.9f, "lahi"), (9095.5f, 2.6f, 9.5f, "koko") };
        foreach (var (cx, cy, size, nm) in shots)
        {
            cam.orthographicSize = size; cam.transform.position = new Vector3(cx, cy, -10f);
            var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            File.WriteAllBytes("output/hyllyt_" + nm + ".png", tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
        Object.DestroyImmediate(camGo);
    }

    public static void ShotBatch()
    {
        var main = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var kal = EditorSceneManager.OpenScene("Assets/Scenes/Areas/Kalapudas.unity", OpenSceneMode.Additive);
        var grill = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(a => a.areaName == "Kalapudas grilli");
        Area.Current = grill;
        float k = grill.actorScale;
        // vihut grillissä: pelin oma kokolaskenta (ApplyVisual) alueen kertoimella
        var apply = typeof(Enemy).GetMethod("ApplyVisual", BindingFlags.Instance | BindingFlags.NonPublic);
        int ne = 0;
        foreach (var e in Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var p = e.transform.position;
            if (p.x < grill.walkMinX - 2 || p.x > grill.walkMaxX + 2 || p.y > grill.maxDepthY + 3 || p.y < grill.minDepthY - 3) continue;
            if (e.body != null && e.body.sprite == null)
            {
                var f = typeof(Enemy).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault(x => x.FieldType == typeof(Sprite[]) && x.GetValue(e) is Sprite[] arr && arr.Length > 0);
                if (f != null) e.body.sprite = ((Sprite[])f.GetValue(e))[0];
            }
            try { apply.Invoke(e, null); } catch (System.Exception ex) { e.body.transform.localScale = Vector3.one * e.visualScale * k; Debug.Log("[Kuva] ApplyVisual ei onnistunut " + e.name + ": " + ex.InnerException?.Message); }
            Debug.Log("[Kuva] vihu " + e.name + " x=" + p.x + " skaala=" + e.body.transform.localScale.x);
            ne++;
        }
        // pelaaja: kopio sankarista grillin keskelle, keho x actorScale (kuten PlayerController tekee)
        var pl = Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (pl != null)
        {
            var g = Object.Instantiate(pl.gameObject); SceneManager.MoveGameObjectToScene(g, kal); g.SetActive(true);
            var pc = g.GetComponent<PlayerController>();
            g.transform.position = new Vector3((grill.walkMinX + grill.walkMaxX) * 0.5f - 6f, Mathf.Lerp(grill.maxDepthY, grill.minDepthY, 0.5f), 0f);
            pc.body.transform.localScale = new Vector3(pc.body.transform.localScale.x * k, pc.body.transform.localScale.y * k, 1f);
            Debug.Log("[Kuva] sankari x=" + g.transform.position.x + " keho=" + pc.body.transform.localScale);
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith("Sohvi (grilli")))
            Debug.Log("[Kuva] Sohvi " + t.position + " skaala " + t.lossyScale);
        var camGo = new GameObject("TmpCam"); SceneManager.MoveGameObjectToScene(camGo, kal); var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = -50; cam.farClipPlane = 50;
        cam.orthographicSize = grill.camSize;
        float cy = Mathf.Lerp(grill.maxDepthY, grill.minDepthY, 0.5f) + grill.camSize * 0.45f + 1.0f;
        var xs = new[] { grill.camMinX, (grill.camMinX + grill.camMaxX) * 0.5f, grill.camMaxX };
        for (int i = 0; i < xs.Length; i++)
        {
            cam.transform.position = new Vector3(xs[i], cy, -10f);
            var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            File.WriteAllBytes("output/grilli_hahmot_" + i + ".png", tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
        Debug.Log("[Kuva] valmis, vihuja " + ne + ", kamera y=" + cy);
    }
}
