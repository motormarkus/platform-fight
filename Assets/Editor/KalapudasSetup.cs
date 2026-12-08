using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Kalapudas (valikko 440): bonuskenttä, oma scene Assets/Scenes/Areas/Kalapudas.unity. Katu viidestä kuvasta (kuva 5 = yhdistetty 5+6+7: sivurakennus, bensa-asema ja kauppa)
/// ja neljä parallaksikerrosta kaukaa lähelle: taivas, metsä, pellot, nurmi (jatkuvat peilikopioina). Ei vihuja eikä tehtäviä vielä; kentällä voi kulkea testissä.
/// Komentorivi: -executeMethod BeatEmUpSetup.RunKalapudasBatch (Unityn pitää olla kiinni).</summary>
public static partial class BeatEmUpSetup
{
    const string KalapudasScenePath = "Assets/Scenes/Areas/Kalapudas.unity";
    public const float KalapudasX0 = 200000f;

    public static void RunKalapudasBatch() { batch = true; try { Step("440 Kalapudas", AddKalapudas); } finally { batch = false; } }

    [MenuItem("Beat em up/440. Kalapudas: bonuskenttä (katu ja neljä parallaksia)", false, 440)]
    static void AddKalapudas()
    {
        if (PlayModeBlocked()) return;
        const string T = "Assets/Sprites/Taustat/";
        var street = new[] { "kalapudas_katu_1", "kalapudas_katu_2", "kalapudas_katu_3", "kalapudas_katu_4", "kalapudas_katu_5", "kalapudas_katu_6" };   // 6 = tyhjä jatko huoltoaseman jälkeen (peilattu pari)
        foreach (var f in street.Concat(new[] { "kalapudas_taivas", "kalapudas_metsa", "kalapudas_pellot", "kalapudas_nurmi" }))
        {
            if (!File.Exists(T + f + ".png")) { Info("Puuttuu kuva " + f + ".png (Assets/Sprites/Taustat)."); return; }
            AssetDatabase.ImportAsset(T + f + ".png", ImportAssetOptions.ForceUpdate);
        }
        UnityEngine.SceneManagement.Scene scene;
        bool openedHere = false;
        if (File.Exists(KalapudasScenePath))
        {
            scene = EditorSceneManager.GetSceneByPath(KalapudasScenePath);
            if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(KalapudasScenePath, OpenSceneMode.Additive); openedHere = true; }
        }
        else
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, batch ? NewSceneMode.Single : NewSceneMode.Additive);   // komentorivillä auki on nimetön scene: lisäävä luonti kaatuu
            openedHere = true;
            if (!EditorSceneManager.SaveScene(scene, KalapudasScenePath)) { Info("Scenen luonti epäonnistui: " + KalapudasScenePath); EditorSceneManager.CloseScene(scene, true); return; }
        }
        try
        {
            foreach (var n in new[] { "Kalapudas", "Alue: Kalapudas" })
                foreach (var o in scene.GetRootGameObjects().Where(g => g.name == n).ToArray()) Undo.DestroyObjectImmediate(o);

            // kiinteät mitat (pääscenen kamera: koko 6, y 1.4), jotta tulos ei riipu siitä, onko kamera ladattuna
            const float H = 12f, cy = 1.4f, top = cy + H * 0.5f, X0 = KalapudasX0;
            float W = 1672f / (941f / H);            // ruudun leveys yksikköinä
            float ppu = 753f / H;                    // kaikki kuvat 753 px korkeita

            var root = new GameObject("Kalapudas");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Kalapudas");

            // katu: viisi kuvaa peräkkäin vasemmalta oikealle
            float x = X0;
            for (int i = 0; i < street.Length; i++)
            {
                var sp = ImportShipSprite(T + street[i] + ".png", ppu, false, SpriteAlignment.Center);
                if (sp == null) { Info("Kuvan tuonti epäonnistui: " + street[i]); return; }
                float w = sp.bounds.size.x;
                var sr = new GameObject("Katu " + (i + 1)).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(root.transform, false); sr.sprite = sp; sr.sortingOrder = -10000;
                sr.transform.position = new Vector3(x + w * 0.5f, cy, 0f);
                sr.transform.localScale = new Vector3(1.003f, 1f, 1f);   // limitys: x ~200000 float-tarkkuus jättäisi saumaan raon
                x += w;
            }
            float totalW = x - X0;

            var area = ReuseArea("Alue: Kalapudas");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(area.gameObject, scene);
            area.areaName = "Kalapudas"; area.useSidewalk = false;
            area.maxDepthY = top - 0.66f * H; area.minDepthY = top - 0.985f * H;   // rakennusten alareuna ~66 %, tie kuvan alareunaan
            area.walkMinX = X0 + 1.5f; area.walkMaxX = X0 + totalW - 4f;
            area.camMinX = X0 + W * 0.5f; area.camMaxX = Mathf.Max(area.camMinX, X0 + totalW - W * 0.5f);
            area.camSize = 6f; area.camRiseY = 0f; area.camOffsetY = 0f; area.backScale = 1f; area.depthLimits = new Vector2[0];

            // parallaksit kaukaa lähelle: kuvan rivi nousee ylös (px) niin, että horisontti jää rakennusten takaa näkyviin
            var layers = new[]
            {
                ("Taivas", "kalapudas_taivas", -10100, 0.02f, 0f),
                ("Metsä", "kalapudas_metsa", -10090, 0.15f, 230f),
                ("Pellot", "kalapudas_pellot", -10080, 0.30f, 95f),
                ("Nurmi", "kalapudas_nurmi", -10070, 0.50f, 35f),
            };
            float left = area.camMinX - W * 0.5f, range = area.camMaxX - area.camMinX;
            foreach (var (name, file, order, factor, raisePx) in layers)
            {
                var sp = ImportShipSprite(T + file + ".png", ppu, false, SpriteAlignment.Center);
                if (sp == null) { Info("Kuvan tuonti epäonnistui: " + file); return; }
                float iw = sp.bounds.size.x;
                int mirrors = Mathf.Max(0, Mathf.CeilToInt((W + factor * range) / iw) - 1);
                if (mirrors > 0) mirrors++;   // yksi varalla
                var sr = new GameObject("Kalapudas: " + name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(root.transform, false); sr.sprite = sp; sr.sortingOrder = order;
                sr.transform.position = new Vector3(left + iw * 0.5f, cy + raisePx / ppu, 0f);
                var pl = sr.gameObject.AddComponent<ParallaxLayer>();
                pl.factor = factor; pl.mirrorCopies = mirrors;
                pl.startCamX = area.camMinX; pl.minX = area.camMinX - 2f; pl.maxX = area.camMaxX + 2f;
            }
            EditorUtility.SetDirty(area);

            File.WriteAllLines(KalapudasScenePath.Replace(".unity", ".areas.txt"), new[] { "Kalapudas" });
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == KalapudasScenePath)) { list.Add(new EditorBuildSettingsScene(KalapudasScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
            Info("Kalapudas rakennettu (" + KalapudasScenePath + ", x " + X0.ToString("0") + "–" + (X0 + totalW).ToString("0") + "): katu 5 kuvasta, parallaksit taivas 0,02 / metsä 0,15 / pellot 0,30 / nurmi 0,50 peilikopioilla. " +
                 "Aloituspaikka x " + (X0 + 6f).ToString("0") + ", y " + Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.3f).ToString("0.00") + ". Ei vihuja, ovia eikä tehtäviä. Ajamatta Unityssä.");
        }
        finally { if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true); }
    }
}
