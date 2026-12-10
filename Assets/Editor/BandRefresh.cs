using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Päivittää KÖLI-bändin kuvasarjan (Assets/Sprites/Band/koli_*.png, koko 30 s video) Kalapudaksen yläbaarin BandStage-komponenttiin ilman koko kentän uudelleenrakennusta.
/// Valikko: Total Fist / Päivitä bändin kuvat. Aja Play-tilan ulkopuolella. Toimii Unityn ollessa auki.</summary>
public static class BandRefresh
{
    const string ScenePath = "Assets/Scenes/Areas/Kalapudas.unity";

    [MenuItem("Total Fist/Päivitä bändin kuvat")]
    static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.Log("[Bändi] lopeta Play ensin"); return; }
        string info = "Assets/Sprites/Band/koli_info.txt";
        if (!File.Exists(info)) { Debug.Log("[Bändi] koli_info.txt puuttuu"); return; }
        var bi = File.ReadAllText(info).Trim().Split(' ');
        int cw = int.Parse(bi[0]), ch = int.Parse(bi[1]), cols = int.Parse(bi[2]), rows = int.Parse(bi[3]), count = int.Parse(bi[4]);
        var frames = new List<Sprite>();
        for (int sh = 0; frames.Count < count; sh++)
        {
            string bp = "Assets/Sprites/Band/koli_" + sh + ".png";
            if (!File.Exists(bp)) break;
            AssetDatabase.ImportAsset(bp, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(bp);
            var tex0 = new Texture2D(2, 2); tex0.LoadImage(File.ReadAllBytes(bp));
            int th = tex0.height; Object.DestroyImmediate(tex0);
            var metas = new List<SpriteMetaData>();
            for (int k = 0; k < cols * rows && frames.Count + metas.Count < count; k++)
            {
                int rr = k / cols, cc = k % cols;
                metas.Add(new SpriteMetaData { name = "koli_" + sh + "_" + k, rect = new Rect(cc * cw, th - (rr + 1) * ch, cw, ch), alignment = (int)SpriteAlignment.Custom, pivot = new Vector2(0.5f, 0f) });
            }
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Multiple; ti.spritePixelsPerUnit = 100f;
            ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.mipmapEnabled = false; ti.alphaIsTransparency = true; ti.maxTextureSize = 4096;
            #pragma warning disable CS0618
            ti.spritesheet = metas.ToArray();
            #pragma warning restore CS0618
            ti.SaveAndReimport();
            frames.AddRange(AssetDatabase.LoadAllAssetsAtPath(bp).OfType<Sprite>().OrderBy(sp => int.Parse(sp.name.Substring(sp.name.LastIndexOf('_') + 1))));
        }
        if (frames.Count == 0) { Debug.Log("[Bändi] kuvia ei löytynyt"); return; }
        var scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
        int n = 0;
        foreach (var go in scene.GetRootGameObjects())
            foreach (var bs in go.GetComponentsInChildren<BandStage>(true))
            {
                Undo.RecordObject(bs, "Bändin kuvat"); bs.frames = frames.ToArray(); bs.fps = 12f;
                var sr = bs.GetComponent<SpriteRenderer>(); if (sr != null) sr.sprite = frames[0];
                EditorUtility.SetDirty(bs); n++;
            }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
        Debug.Log("[Bändi] " + n + " bändiä päivitetty, " + frames.Count + " kuvaa (koko 30 s video). Laulaja laulaa 20,5–24,2 s kohdassa, katsoo kitaristia 11–18 s, nyrkki ylös 20,8–21,8 s.");
    }
}
