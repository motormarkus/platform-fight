using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Bricktownin uudet taustat: parallaksikerrokset avoimen tontin (katu_jatko), katon ja takakujan taakse. Komentorivi: -executeMethod BeatEmUpSetup.RunBricktownParallaxBatch</summary>
public static partial class BeatEmUpSetup
{
    public static void RunBricktownParallaxBatch() { batch = true; try { Step("Bricktown parallaksit", AddBricktownParallax); } finally { batch = false; } }

    static void AddBricktownParallax()
    {
        if (PlayModeBlocked()) return;
        const string T = "Assets/Sprites/Taustat/";
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Bricktown parallaksit").ToArray()) Object.DestroyImmediate(o);
        var root = new GameObject("Bricktown parallaksit");
        string report = "";
        SpriteRenderer Find(string n) => Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(s => s.sprite != null && s.sprite.texture.name == n);
        void Layer(string fg, float fgLeftPx, string file, string lname, float k, float maxPx, int order)
        {
            var f = Find(fg);
            if (f == null) { report += " " + fg + " puuttuu;"; return; }
            float ppu = f.sprite.pixelsPerUnit;
            var sp = ImportShipSprite(T + file + ".png", ppu, false, SpriteAlignment.BottomCenter);
            if (sp == null) { report += " " + file + " tuonti epäonnistui;"; return; }
            float cx = f.bounds.min.x + fgLeftPx / ppu;       // taustan ja kameran keskikohta (px kuvan vasemmasta reunasta)
            var go = new GameObject("Bricktown: " + lname);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(cx, f.bounds.min.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order;
            var op = go.AddComponent<OffsetParallax>(); op.baseX = cx; op.centerCamX = cx; op.k = k; op.maxShift = maxPx / ppu;
            report += " " + lname + " x " + cx.ToString("0.0") + ";";
        }
        Layer("katu_jatko", 1472f, "bricktown_katu_taivas", "katu taivas", 0.75f, 1024f, -10200);
        Layer("katu_jatko", 1472f, "bricktown_katu_korttelit", "katu korttelit", 0.35f, 560f, -10100);
        Layer("katto", 1526f, "bricktown_katto_taivas", "katto taivas", 0.75f, 500f, -10200);
        Layer("katto", 1526f, "bricktown_katto_vesitornit", "katto vesitornit", 0.35f, 160f, -10100);
        Layer("takakuja", 1369f, "bricktown_takakuja_taivas", "takakuja taivas", 0.75f, 520f, -10200);
        Layer("takakuja", 1369f, "bricktown_takakuja_korttelit", "takakuja korttelit", 0.35f, 290f, -10100);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Info("Bricktownin parallaksit lisätty:" + report);
    }
}
