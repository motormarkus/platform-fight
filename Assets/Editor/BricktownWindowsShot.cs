using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class BeatEmUpSetup
{
    public static void RunBricktownWindowsShotBatch()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Bricktown ikkunat");
        if (root == null) { Debug.Log("[Kuva] ikkunajuurta ei löytynyt"); return; }
        foreach (var rr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)) { if (rr.transform.IsChildOf(root.transform) || rr.sprite == null) continue; if (rr.sprite.name.StartsWith("katu_")) continue; rr.enabled = false; }
        foreach (var rr in root.GetComponentsInChildren<SpriteRenderer>()) Debug.Log("[Kuva] SR " + rr.transform.parent.name + "/" + rr.name + " layer=" + rr.sortingLayerID + " order=" + rr.sortingOrder + " mask=" + rr.maskInteraction + " bounds=" + rr.bounds + " en=" + rr.enabled);
        foreach (var mm in root.GetComponentsInChildren<SpriteMask>()) Debug.Log("[Kuva] MASK " + mm.name + " custom=" + mm.isCustomRangeActive + " f=" + mm.frontSortingOrder + " b=" + mm.backSortingOrder + " layerF=" + mm.frontSortingLayerID + " bounds=" + mm.bounds + " sprite=" + (mm.sprite != null ? mm.sprite.name : "null"));
        foreach (var rr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)) if (rr.sprite != null && rr.sprite.name.StartsWith("katu_")) Debug.Log("[Kuva] KATU " + rr.name + " " + rr.sprite.name + " order=" + rr.sortingOrder + " layer=" + rr.sortingLayerID + " x=" + rr.bounds.center.x + " active=" + rr.gameObject.activeInHierarchy);
        if (System.Environment.GetEnvironmentVariable("NOCUSTOM") == "1") foreach (var mm in root.GetComponentsInChildren<SpriteMask>()) mm.isCustomRangeActive = false;
        var camGo = new GameObject("TmpCam"); var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 3.4f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = -50; cam.farClipPlane = 50;
        foreach (var name in new[] { "BAR", "S-Club" })
        {
            var g = root.transform.Find(name); if (g == null) continue;
            var b = new Bounds(g.GetChild(0).position, Vector3.zero);
            foreach (var t in g.GetComponentsInChildren<Transform>()) b.Encapsulate(t.position);
            var maskT = g.GetComponentInChildren<SpriteMask>();
            for (int k = 0; k < 3; k++)
            {
                float zoom = k == 0 ? 3.6f : k == 1 ? 1.6f : 2.2f; cam.orthographicSize = zoom;
                cam.transform.position = k == 2 && maskT != null ? new Vector3(maskT.transform.position.x, maskT.transform.position.y - 0.2f, -10f) : new Vector3(b.center.x, b.center.y - (k == 0 ? 0.3f : 0.0f), -10f);
                var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("output/ikkunat_peli_" + name + "_" + k + ".png", tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
        }
        Object.DestroyImmediate(camGo);
        EditorSceneManager.MarkSceneDirty(scene);   // ei tallenneta
        Debug.Log("[Kuva] valmis");
    }
}
