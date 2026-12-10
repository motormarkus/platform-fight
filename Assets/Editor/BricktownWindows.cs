using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Bricktownin kadun BAR:n ja S-Clubin viereiset alakerran ikkunat: kaikki neljä ovat maitolasia: sisemmistä näkyy himmeä baarisali, uloimmat lähes umpinaiset.
/// Ikkunoiden paikat ovat katukuvan (katu_vasen_sali + katu_sarja + katu_jatko, 11804 px) pikseleitä. Komentorivi: -executeMethod BeatEmUpSetup.RunBricktownWindowsBatch (Unityn pitää olla kiinni).</summary>
public static partial class BeatEmUpSetup
{
    public static void RunBricktownWindowsBatch() { batch = true; try { Step("Bricktownin ikkunat", AddBricktownWindows); } finally { batch = false; } }

    static void AddBricktownWindows()
    {
        if (PlayModeBlocked()) return;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Bricktown ikkunat").ToArray()) Object.DestroyImmediate(o);
        string[] pieces = { "katu_vasen_sali", "katu_sarja", "katu_jatko" };
        int[] widths = { 1536, 4488, 5780 };
        var rends = pieces.Select(n => Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.sprite != null && r.sprite.name == n)).ToArray();
        if (rends.Any(r => r == null)) { Info("Katukuvia ei löytynyt scenestä (" + string.Join(", ", pieces.Where((n, i) => rends[i] == null)) + ")."); return; }
        // px (koko katukuva) -> maailma
        Vector2 W(float px, float py)
        {
            int i = 0; float start = 0f;
            while (i < 2 && px >= start + widths[i]) { start += widths[i]; i++; }
            var b = rends[i].bounds; float ppuP = widths[i] / b.size.x;
            return new Vector2(b.min.x + (px - start) / ppuP, b.max.y - py / ppuP);
        }
        float PxUnits(float px) { var b = rends[1].bounds; return px / (widths[1] / b.size.x); }
        int order = rends[1].sortingOrder;
        const float ppuI = 1476f / 13.8f;
        var s1 = ImportShipSprite("Assets/Sprites/Taustat/valitie_baari_ikkuna_1.png", ppuI / 2f, false, SpriteAlignment.Center);   // himmennetty (maitolasi), neljännes koosta
        var s2 = ImportShipSprite("Assets/Sprites/Taustat/valitie_baari_ikkuna_2.png", ppuI / 2f, false, SpriteAlignment.Center);
        var white = ImportShipSprite("Assets/Sprites/Props/ikkuna_valkoinen.png", 8f, false, SpriteAlignment.Center);
        var curtain = ImportShipSprite("Assets/Sprites/Props/ikkuna_verho.png", 400f, false, SpriteAlignment.Center);
        
        if (s1 == null || s2 == null || white == null || curtain == null ) { Info("Baarisalin tai ikkunakuvia ei saatu tuotua."); return; }
        var root = new GameObject("Bricktown ikkunat");
        // rakennus: oven x, ikkunat (x, y, w, h px; järjestys vasen->oikea; 1 ja 2 sisemmät = baarisali, 0 ja 3 = verho), baarisalin kohta oven kohdalla (px 8192:sta)
        var groups = new (string name, float doorX, float anchor, (int x, int y, int w, int h)[] win)[]
        {
            ("BAR", 28.75f, 0f, new[] { (3215, 346, 105, 119), (3473, 345, 102, 117), (4030, 345, 95, 119), (4283, 346, 106, 124) }),
            ("S-Club", 57.71f, 0f, new[] { (4713, 345, 103, 127), (4971, 345, 107, 125), (5521, 340, 108, 131), (5779, 345, 108, 127) }),
        };
        const float S = 0.26f;   // baarisalin mittakaava ikkunoissa: ikkunan korkeus ~77 % kuvan korkeudesta, jolloin kuva peittää lasin kokonaan (ei mustaa reunaa)
        int n = 0;
        foreach (var g in groups)
        {
            var gr = new GameObject(g.name); gr.transform.SetParent(root.transform, false);
            float yc = g.win.Average(w => W(w.x + w.w * 0.5f, w.y + w.h * 0.5f).y);
            for (int i = 0; i < g.win.Length; i++)
            {
                var w = g.win[i]; var c = W(w.x + w.w * 0.5f, w.y + w.h * 0.5f);
                float ins = 0f;   // laatikot ovat jo tarkat lasin rajat (mitattu kuvasta), karmit jäävät näkyviin
                float uw = PxUnits(w.w) - 2 * ins, uh = PxUnits(w.h) - 2 * ins;
                bool room = (g.name == "BAR" && i == 1) || (g.name == "S-Club" && i == 2);   // vain yhdestä ikkunasta per talo näkyy baarisali
                if (room)
                {
                    float anchor = g.name == "BAR" ? 2380f : 1320f;   // kohta salista (kuvapikseli 8192:sta)
                    var hall = new GameObject("Baarisali " + (i + 1)); hall.transform.SetParent(gr.transform, false);
                    hall.transform.position = new Vector3(c.x - S * (anchor - 4096f) / ppuI, c.y - S * (0.5f - 0.44f) * 13.8f, 0f);
                    hall.transform.localScale = new Vector3(S, S, 1f);
                    foreach (var (sp, lx) in new[] { (s1, -s1.bounds.size.x * 0.5f), (s2, s2.bounds.size.x * 0.5f) })
                    {
                        var r = new GameObject(sp.name).AddComponent<SpriteRenderer>(); r.transform.SetParent(hall.transform, false);
                        r.sprite = sp; r.sortingLayerID = rends[1].sortingLayerID; r.sortingOrder = order + 100 + n; r.maskInteraction = SpriteMaskInteraction.VisibleInsideMask; r.transform.localPosition = new Vector3(lx, 0f, 0f);
                    }
                    var m = new GameObject("Ikkunamaski " + (i + 1)).AddComponent<SpriteMask>(); m.transform.SetParent(gr.transform, false);
                    m.sprite = white; m.alphaCutoff = 0.1f;
                    m.transform.position = new Vector3(c.x, c.y, 0f); m.transform.localScale = new Vector3(uw, uh, 1f);
                    var dim = new GameObject("Himmennys " + (i + 1)).AddComponent<SpriteRenderer>(); dim.transform.SetParent(gr.transform, false);
                    dim.sprite = white; dim.sortingLayerID = rends[1].sortingLayerID; dim.sortingOrder = order + 400; dim.transform.position = new Vector3(c.x, c.y, 0f); dim.transform.localScale = new Vector3(uw, uh, 1f);
                    dim.color = new Color(0.05f, 0.07f, 0.1f, 0.1f);   // hento lasi (tumma, melkein läpinäkyvä)
                    var glassSpr = ImportShipSprite("Assets/Sprites/Props/ikkuna_lasi.png", 100f, false, SpriteAlignment.Center);
                    if (glassSpr != null)
                    {
                        // lasin heijastukset: viistot vaaleat kaistat päällä
                        var gl = new GameObject("Lasin heijastus " + (i + 1)).AddComponent<SpriteRenderer>(); gl.transform.SetParent(gr.transform, false);
                        gl.sprite = glassSpr; gl.sortingLayerID = rends[1].sortingLayerID; gl.sortingOrder = order + 410; gl.transform.position = new Vector3(c.x, c.y, 0f);
                        gl.transform.localScale = new Vector3(uw / glassSpr.bounds.size.x, uh / glassSpr.bounds.size.y, 1f);
                    }
                }
                else
                {
                    // verho: sama sprite eri sävyillä (väri kerrotaan kuvaan)
                    Color[] tints = { new Color(1f, 1f, 1f), new Color(1f, 0.62f, 0.55f), new Color(0.62f, 0.85f, 0.8f), new Color(0.85f, 0.7f, 0.95f) };
                    var cur = new GameObject("Verho " + (i + 1)).AddComponent<SpriteRenderer>(); cur.transform.SetParent(gr.transform, false);
                    cur.sprite = curtain; cur.sortingLayerID = rends[1].sortingLayerID; cur.sortingOrder = order + 400;
                    cur.transform.position = new Vector3(c.x, c.y, 0f);
                    cur.transform.localScale = Vector3.one; var cs = cur.bounds.size;   // todellinen piirtokoko
                    cur.transform.localScale = new Vector3((uw + PxUnits(2f)) / cs.x, (uh + PxUnits(2f)) / cs.y, 1f);
                    cur.color = tints[(i + (g.name == "BAR" ? 0 : 2)) % tints.Length];
                }
                {
                    // ruskea poikkilista: keskeltä vaaleampi, reunoilta tumma
                    var barSpr = ImportShipSprite("Assets/Sprites/Props/ikkuna_lista.png", 100f, false, SpriteAlignment.Center);
                    if (barSpr != null)
                    {
                        var lr = new GameObject("Poikkilista " + (i + 1)).AddComponent<SpriteRenderer>(); lr.transform.SetParent(gr.transform, false);
                        lr.sprite = barSpr; lr.sortingLayerID = rends[1].sortingLayerID; lr.sortingOrder = order + 420;
                        lr.transform.position = new Vector3(c.x, c.y, 0f);
                        lr.transform.localScale = new Vector3(uw / barSpr.bounds.size.x, PxUnits(5.5f) / barSpr.bounds.size.y, 1f);
                    }
                }
                n++;
            }
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Info("Bricktownin " + n + " ikkunaa muutettu (BAR ja S-Club): yhdestä ikkunasta per talo näkyy baarisali, muissa verho eri sävyin. Ajamatta Unityssä.");
    }
}
