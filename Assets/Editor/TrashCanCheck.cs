using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Tarkistus: kuvaa lähimmän roskapöntön levossa pelikameralla ja kirjoittaa tiedot Consoleen. Aja Play-tilassa: Total Fist / Kuvaa roskis (tarkistus). Kuva: output/pontto_levossa.png</summary>
public static class TrashCanCheck
{
    [MenuItem("Total Fist/Kuvaa roskis (tarkistus)")]
    static void Shoot()
    {
        var cams = Camera.allCameras; var main = Camera.main;
        var crates = Object.FindObjectsByType<Crate>(FindObjectsSortMode.None);
        Crate best = null; float bd = 1e9f;
        var hero = Object.FindFirstObjectByType<PlayerController>();
        Vector3 from = hero != null ? hero.transform.position : (main != null ? main.transform.position : Vector3.zero);
        foreach (var c in crates) { if (c.lidSprite == null) continue; float d = Mathf.Abs(c.transform.position.x - from.x); if (d < bd) { bd = d; best = c; } }
        if (best == null) { Debug.Log("[Roskis] ei roskapönttöä"); return; }
        var body = best.body;
        Debug.Log("[Roskis] " + best.name + " pos=" + best.transform.position + " bodyLocalY=" + body.transform.localPosition.y + " spriteBottomWorldY=" + body.bounds.min.y + " spriteTopWorldY=" + body.bounds.max.y + " scale=" + best.visualScale + " hero=" + from);
        var go = new GameObject("TmpShot"); var cam = go.AddComponent<Camera>();
        cam.CopyFrom(main != null ? main : cam); cam.orthographic = true; cam.orthographicSize = 2.6f;
        cam.transform.position = new Vector3(best.transform.position.x, best.transform.position.y + 0.6f, -10f);
        var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
        Directory.CreateDirectory("output"); File.WriteAllBytes("output/pontto_levossa.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
        Debug.Log("[Roskis] kuva tallennettu: output/pontto_levossa.png");
    }
}
