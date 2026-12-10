using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Uccopulcon ulkokahvila (10.12.2026, käyttäjän palaute pelistä):
/// kermapiirakat pois pöydiltä, pöydät ja tuolit pienemmiksi (taas liian isoja), Sohvi isommaksi (liian pieni).
/// Ajetaan listasta Total Fist / ★ Aja odottavat valikot (RunPending). Tallentaa UccoLaivan ja ottaa kuvan output/ucco_kahvila.png.</summary>
public static class UccoCafeFix
{
    const string ScenePath = "Assets/Scenes/Areas/UccoLaiva.unity";
    const float FurnitureScale = 0.8f;   // pöydät ja tuolit 20 % pienemmiksi (olivat 1)
    const float SohviScale = 1.105f;     // Sohvi: 1,3 oli liian iso, -15 % (10.12.)

    public static void RunPendingStep() { Debug.Log("[UccoKahvila] " + Run()); }

    static string Run()
    {
        var sc = SceneManager.GetSceneByPath(ScenePath);
        bool opened = false;
        if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
        string rep = "";
        var root = sc.GetRootGameObjects().FirstOrDefault(g => g.name == "Uccopulcon ulkokahvila");
        if (root == null) rep += "Uccopulcon ulkokahvilaa ei löytynyt. ";
        else
        {
            int pies = 0, furn = 0;
            foreach (Transform t in root.transform.Cast<Transform>().ToArray())
            {
                if (t.name == "Piirakka") { Object.DestroyImmediate(t.gameObject); pies++; continue; }
                if (t.name.StartsWith("Kahvilan pöytä") || t.name.StartsWith("Kahvilan tuoli"))
                {
                    float s = FurnitureScale;   // absoluuttinen: uusinta-ajo ei pienennä lisää
                    KalapudasFix444.ScaleKeepBottom(t, s); EditorUtility.SetDirty(t); furn++;
                }
            }
            rep += pies + " kermapiirakkaa poistettu, " + furn + " pöytää/tuolia skaalattu x" + FurnitureScale + ". ";
        }
        var sohvi = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.gameObject.scene == sc && t.name == "Kahvilan Sohvi");
        if (sohvi == null) rep += "Kahvilan Sohvia ei löytynyt. ";
        else
        {
            float s = SohviScale;
            KalapudasFix444.ScaleKeepBottom(sohvi, s); EditorUtility.SetDirty(sohvi);
            rep += "Sohvi skaala " + s.ToString("0.00") + ". ";
        }
        EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
        rep += Shot(sc, sohvi);
        if (opened) EditorSceneManager.CloseScene(sc, true);
        return rep + "Tallennettu. Ajamatta pelissä.";
    }

    static string Shot(Scene sc, Transform sohvi)
    {
        var a = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(z => z.gameObject.scene == sc && z.areaName == "Uccopulco");
        var pl = Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (a == null || sohvi == null) return "Kuvaa ei otettu. ";
        Directory.CreateDirectory("output");
        var camGo = new GameObject("TmpCam"); SceneManager.MoveGameObjectToScene(camGo, sc); var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = -50; cam.farClipPlane = 50;
        GameObject g = null;
        if (pl != null)
        {
            g = Object.Instantiate(pl.gameObject); SceneManager.MoveGameObjectToScene(g, sc); g.SetActive(true);
            g.transform.position = new Vector3(sohvi.position.x - 3f, Mathf.Lerp(a.maxDepthY, a.minDepthY, 0.3f), 0f);
            var pc = g.GetComponent<PlayerController>();
            if (pc != null && pc.body != null) pc.body.transform.localScale = new Vector3(pc.body.transform.localScale.x * a.actorScale, pc.body.transform.localScale.y * a.actorScale, 1f);
        }
        cam.orthographicSize = a.camSize > 0f ? a.camSize : 5.4f;
        cam.transform.position = new Vector3(sohvi.position.x, Mathf.Lerp(a.maxDepthY, a.minDepthY, 0.5f) + cam.orthographicSize * 0.45f + 1.0f, -10f);
        var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
        File.WriteAllBytes("output/ucco_kahvila.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        if (g != null) Object.DestroyImmediate(g);
        Object.DestroyImmediate(camGo);
        return "Kuva output/ucco_kahvila.png. ";
    }
}
