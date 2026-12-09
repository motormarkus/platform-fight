using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Valikko 442: Thaitownin hotellin sviittiin kaksi tutkittavaa vihjettä (E): Chrissyn koru ja Rexin takki (molemmat sängyllä).
/// Tarinaluonnos: sviitissä on vain Chrissyn koru ja Rexin takki, ei heitä. Teksti ja käännökset ovat Loc.cs:ssä. Komentorivi: -executeMethod BeatEmUpSetup.RunSuiteCluesBatch (Unityn pitää olla kiinni).</summary>
public static partial class BeatEmUpSetup
{
    public const string SuiteJewelId = "sviitti_chrissyn_koru", SuiteCoatId = "sviitti_rexin_takki";
    public static void RunSuiteCluesBatch() { batch = true; try { Step("442 sviitin vihjeet", AddSuiteClues); } finally { batch = false; } }

#if TF_DEV_MENUS
    [MenuItem("Beat em up/442. Thaitown: sviitin vihjeet (Chrissyn koru, Rexin takki)", false, 442)]
#endif
    static void AddSuiteClues()
    {
        if (PlayModeBlocked()) return;
        if (!System.IO.File.Exists(ThaitownScenePath)) { Info("Aja ensin valikko 201 (Thaitown)."); return; }
        var scene = EditorSceneManager.GetSceneByPath(ThaitownScenePath);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(ThaitownScenePath, OpenSceneMode.Additive); openedHere = true; }
        try
        {
            var suite = Object.FindObjectsByType<Area>(FindObjectsSortMode.None).FirstOrDefault(a => a.areaName == "Thaitown sviitti" && a.gameObject.scene == scene);
            if (suite == null) { Info("Sviittiä ei löytynyt: aja valikko 209."); return; }
            foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Sviitin vihjeet").ToArray()) Undo.DestroyObjectImmediate(o);
            float ppu = 941f / (2f * CamHalf), imgW = 1672f / ppu;
            var root = new GameObject("Sviitin vihjeet");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Sviitin vihjeet");
            float y = Mathf.Lerp(suite.maxDepthY, suite.minDepthY, 0.25f);
            void Spot(string name, float imgPx, string prompt, string id, string title, string text)
            {
                var s = new GameObject(name).AddComponent<ClueSpot>();
                s.transform.SetParent(root.transform, false);
                s.transform.position = new Vector3(SuiteX0 + imgW + imgPx / ppu, y, 0f);
                s.prompt = prompt; s.clueId = id; s.clueTitle = title; s.clueText = text; s.emptyText = "Täällä ei ole enää mitään.";
                s.halfWidth = 1.6f; s.halfDepth = 2.6f;
            }
            // kuva 2 (1672 px leveä, 941 px korkea): vasen yöpöytä x ~490, pöydän pinta y ~430; sänky x ~510-1050
            Spot("Chrissyn koru", 470f, "Ota koru", SuiteJewelId, "Chrissyn koru",
                 "Yöpöydällä on Chrissyn hopeinen koru, ketju katkennut. Hän oli täällä, mutta ei enää.");
            float top = CamY + 941f / ppu * 0.5f;
            // koru: pieni sprite yöpöydän pinnalla (Assets/Sprites/Props/sviitti_koru.png) ja kolme tuikkivaa tähteä sen päällä; kimallus katoaa, kun koru otetaan
            const string jewelPath = "Assets/Sprites/Props/sviitti_koru.png";
            var jsp = System.IO.File.Exists(jewelPath) ? ImportShipSprite(jewelPath, ppu, false, SpriteAlignment.Center) : null;
            if (jsp != null)
            {
                var jr = new GameObject("Chrissyn koru (kuva)").AddComponent<SpriteRenderer>();
                jr.transform.SetParent(root.transform, false); jr.sprite = jsp; jr.sortingOrder = -9900;
                jr.transform.position = new Vector3(SuiteX0 + imgW + 470f / ppu, top - 495f / ppu, 0f);
                var jc = jr.gameObject.AddComponent<ClueHide>(); jc.clueId = SuiteJewelId;
            }
            foreach (var (gx, gy, gs, gv) in new[] { (452f, 489f, 0.30f, 2.4f), (488f, 494f, 0.22f, 3.1f), (470f, 484f, 0.34f, 1.9f) })
            {
                var glint = new GameObject("Korun tuike").AddComponent<ClueGlint>();
                glint.transform.SetParent(root.transform, false);
                glint.transform.position = new Vector3(SuiteX0 + imgW + gx / ppu, top - gy / ppu, 0f);
                glint.clueId = SuiteJewelId; glint.size = gs; glint.pulseSpeed = gv;
            }
            // takki: sprite sängyllä, jos kuva on olemassa (Assets/Sprites/Props/sviitti_takki.png); kehote sängyn oikealla puolella
            Spot("Rexin takki", 850f, "Ota takki", SuiteCoatId, "Rexin takki",
                 "Sängylle on heitetty Rexin nahkatakki. Taskussa ei ole mitään. Heidät on viety täältä.");
            const string coatPath = "Assets/Sprites/Props/sviitti_takki.png";
            bool coatSprite = false;
            if (System.IO.File.Exists(coatPath))
            {
                var sp = ImportShipSprite(coatPath, ppu, false, SpriteAlignment.Center);
                if (sp != null)
                {
                    var sr = new GameObject("Rexin takki (kuva)").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(root.transform, false); sr.sprite = sp; sr.sortingOrder = -9900;   // taustakuvan (sänky) päällä
                    sr.transform.position = new Vector3(SuiteX0 + imgW + 850f / ppu, top - 505f / ppu, 0f);
                    coatSprite = true;
                }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Info("Sviittiin lisätty: Chrissyn koru tuikkii vasemmalla yöpöydällä (x " + (SuiteX0 + imgW + 470f / ppu).ToString("0.0") + ") ja Rexin takki sängyllä (x " + (SuiteX0 + imgW + 850f / ppu).ToString("0.0") + "). " + (coatSprite ? "Takin kuva asetettu sängylle." : "Takin kuvaa ei ole: lisää Assets/Sprites/Props/sviitti_takki.png ja aja uudelleen.") + " Ajamatta Unityssä.");
        }
        finally { if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true); }
    }
}
