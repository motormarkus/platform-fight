using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Kalapudaksen testisisältö: roskapöntöt ja vihut kadulle, rekkamies ja kovikset grilliin, pöydät, pullot ja Sohvi baareihin ja grilliin.
/// Kopioi mallit muiden sceneiden vihuista ja rekvisiitasta (nimen mukaan). Komentorivi: -executeMethod BeatEmUpSetup.RunKalapudasPopulateBatch (Unityn pitää olla kiinni).</summary>
public static partial class BeatEmUpSetup
{
    public static void RunKalapudasPopulateBatch()
    {
        batch = true;
        try { Step("Kalapudas testisisältö", () => { EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single); WithLevelScenes(KalapudasPopulateImpl); }); }
        finally { batch = false; }
    }

    static void KalapudasPopulateImpl()
    {
        var kal = EditorSceneManager.GetSceneByPath(KalapudasScenePath);
        if (!kal.IsValid() || !kal.isLoaded) { Info("Kalapudas-scenea ei löytynyt (aja ensin valikko 440)."); return; }
        var report = new List<string>();
        foreach (var rn in new[] { "Kalapudas viholliset", "Kalapudas roskapöntöt", "Kalapudas rekvisiitta" })
            foreach (var o in kal.GetRootGameObjects().Where(g => g.name == rn).ToArray()) Object.DestroyImmediate(o);
        GameObject Root(string n) { var g = new GameObject(n); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, kal); return g; }
        var rootE = Root("Kalapudas viholliset"); var rootT = Root("Kalapudas roskapöntöt"); var rootP = Root("Kalapudas rekvisiitta");

        var allAreas = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Area A(string name) { var a = allAreas.FirstOrDefault(x => x.areaName == name && x.gameObject.scene == kal); if (a == null) report.Add("(alue puuttuu: " + name + ")"); return a; }
        var street = A("Kalapudas"); var grill = A("Kalapudas grilli"); var up = A("Kalapudas yläbaari"); var vstreet = A("Kalapudas Välitie"); var vbar = A("Kalapudas Välitie: ravintolan baari");

        var enemies = Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(e => e.gameObject.scene != kal).ToArray();
        Enemy Tmpl(System.Func<string, bool> nameOk)
        {
            var e = enemies.FirstOrDefault(x => x.gameObject.activeSelf && nameOk(x.gameObject.name)) ?? enemies.FirstOrDefault(x => nameOk(x.gameObject.name));
            return e;
        }
        var tKovis = Tmpl(n => n == "Kovis"); var tBiker = Tmpl(n => n == "Prätkäjätkä"); var tRusty = Tmpl(n => n == "Aavikkokadun Rusty 1");
        var tPensa = Tmpl(n => n.StartsWith("Pensalenkkari")); var tSkate = Tmpl(n => n == "Skettari");
        var tTony = Tmpl(n => n.StartsWith("Tankki-Tony") && !n.StartsWith("Finaali")); var tTruck = Tmpl(n => n == "Rekkamies");
        foreach (var (nm, t) in new[] { ("Kovis", tKovis), ("Prätkäjätkä", tBiker), ("Rusty", tRusty), ("Tankki-Tony", tTony), ("Rekkamies", tTruck), ("Pensalenkkari", tPensa), ("Skeittari", tSkate) }) if (t == null) report.Add("(vihu puuttuu: " + nm + ")");

        int ne = 0;
        void Put(Enemy tmpl, string label, Area a, float x, float depth, int facing, float wander, float wake = 9f)
        {
            if (tmpl == null || a == null) return;
            var e = Object.Instantiate(tmpl.gameObject).GetComponent<Enemy>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(e.gameObject, kal);
            e.transform.SetParent(rootE.transform, true);
            e.gameObject.name = label + " (" + a.areaName.Replace("Kalapudas ", "") + ")";
            float top = a.MaxDepthAtX(x, a.maxDepthY);
            e.transform.position = new Vector3(x, Mathf.Lerp(top, a.minDepthY, depth), 0f);
            e.wanderMinX = x - wander; e.wanderMaxX = x + wander; e.idleFacing = facing; e.wakeDistance = wake;
            e.gameObject.SetActive(true); ne++;
        }
        // katu (Kalapudas): ryhmiä joka ~30 yksikön välein; ovien (grilli x≈5044) ja päädyn tilaa jätetty
        if (street != null)
        {
            float x0 = street.walkMinX;
            var plan = new (Enemy t, string l, float dx, float d, int f)[]
            {
                (tKovis,"Kovis",48,0.45f,-1),(tKovis,"Kovis",54,0.7f,-1),
                (tBiker,"Prätkäjätkä",85,0.5f,-1),(tRusty,"Rusty",92,0.7f,-1),
                (tTony,"Tankki-Tony",122,0.55f,-1),(tKovis,"Kovis",128,0.35f,-1),
                (tBiker,"Prätkäjätkä",158,0.4f,-1),(tBiker,"Prätkäjätkä",164,0.7f,-1),
                (tRusty,"Rusty",195,0.5f,-1),(tKovis,"Kovis",201,0.65f,-1),
                (tTony,"Tankki-Tony",232,0.45f,-1),(tRusty,"Rusty",238,0.7f,-1),
                (tPensa,"Pensalenkkari",68,0.6f,-1),(tSkate,"Skeittari",108,0.4f,-1),(tPensa,"Pensalenkkari",145,0.55f,-1),(tSkate,"Skeittari",180,0.6f,-1),(tSkate,"Skeittari",214,0.35f,-1),(tPensa,"Pensalenkkari",250,0.5f,-1),
                (tKovis,"Kovis",262,0.5f,-1),(tBiker,"Prätkäjätkä",268,0.65f,-1),(tTony,"Tankki-Tony",274,0.4f,-1),
            };
            foreach (var p in plan) Put(p.t, p.l, street, x0 + p.dx, p.d, p.f, 4f);
        }
        if (vstreet != null)
        {
            float x0 = vstreet.walkMinX;
            foreach (var p in new (Enemy t, string l, float dx, float d, int f)[] { (tKovis, "Kovis", 30, 0.5f, -1), (tBiker, "Prätkäjätkä", 36, 0.65f, -1), (tRusty, "Rusty", 75, 0.5f, -1), (tTony, "Tankki-Tony", 110, 0.5f, -1), (tPensa, "Pensalenkkari", 50, 0.6f, -1), (tSkate, "Skeittari", 92, 0.4f, -1), (tSkate, "Skeittari", 125, 0.6f, -1) })
                Put(p.t, p.l, vstreet, x0 + p.dx, p.d, p.f, 4f);
        }
        // grilli: koviksia vasemmassa puolessa, Rekkamies oikeassa päässä erillään (miniboss: ei apureita samaan tappeluun)
        if (grill != null)
        {
            Put(tKovis, "Kovis", grill, grill.walkMinX + 22f, 0.5f, 1, 3f, 8f);
            Put(tKovis, "Kovis", grill, grill.walkMinX + 29f, 0.7f, 1, 3f, 8f);
            Put(tTruck, "Rekkamies", grill, grill.walkMaxX - 12f, 0.6f, -1, 3f, 9f);
        }
        if (up != null)
        {
            Put(tKovis, "Kovis", up, up.walkMinX + 30f, 0.55f, 1, 4f); Put(tBiker, "Prätkäjätkä", up, up.walkMaxX - 30f, 0.5f, -1, 4f);
        }

        // rekvisiitta: pöydät + pullot (kopioidaan malli ja sen pullot), pullot tiskin taakse, Sohvi
        var crates = Object.FindObjectsByType<Crate>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.gameObject.scene != kal && c.gameObject.name == "Pöytä").ToArray();
        var bottles = Object.FindObjectsByType<Bottle>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(b => b.gameObject.scene != kal).ToArray();
        var tTable = crates.OrderByDescending(c => bottles.Count(b => b.table == c)).FirstOrDefault(c => bottles.Any(b => b.table == c));   // pöytä, jolla on eniten pulloja
        int nt = 0, nb = 0;
        void Table(Area a, float x, float depth)
        {
            if (tTable == null || a == null) return;
            var tc = Object.Instantiate(tTable.gameObject).GetComponent<Crate>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(tc.gameObject, kal);
            tc.transform.SetParent(rootP.transform, true); tc.gameObject.name = "Pöytä";
            tc.transform.position = new Vector3(x, Mathf.Lerp(a.maxDepthY, a.minDepthY, depth), 0f); nt++;
            foreach (var b0 in bottles.Where(b => b.table == tTable))
            {
                var nb2 = Object.Instantiate(b0.gameObject).GetComponent<Bottle>();
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(nb2.gameObject, kal);
                nb2.transform.SetParent(rootP.transform, true); nb2.table = tc; nb2.transform.position = tc.transform.position; nb++;
            }
        }
        var tBottle = bottles.FirstOrDefault(b => b.table == null) ?? bottles.FirstOrDefault();
        void CounterBottles(Area a, float x0, float x1, int count, float topY)
        {
            if (tBottle == null || a == null) return;
            var rnd = new System.Random((int)x0);
            var kinds = bottles.Where(b => b.sprites != null && b.sprites.Length > 0 && !b.food && !b.pie && !b.ball).ToArray();
            for (int i = 0; i < count; i++)
            {
                var src = kinds[rnd.Next(kinds.Length)];
                var nb2 = Object.Instantiate(src.gameObject).GetComponent<Bottle>();
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(nb2.gameObject, kal);
                nb2.transform.SetParent(rootP.transform, true); nb2.table = null; nb2.gameObject.name = "Pullo (tiski)";
                float x = Mathf.Lerp(x0, x1, (i + 0.5f) / count) + (float)(rnd.NextDouble() - 0.5) * 0.3f;
                nb2.transform.position = new Vector3(x, topY, 0f); nb++;
            }
        }
        T topOf<T>(T o) => o;
        float imgTop = street != null ? street.maxDepthY + 0.64f * 13.8f : 0f;   // kuvan yläreuna (Kalapudaksen kadun maxDepthY = top − 0,64 H)
        float H = 13.8f;
        if (up != null)
        {
            float yTop = up.maxDepthY + 0.68f * H;   // yläbaarin kuvan yläreuna
            foreach (var (x, d) in new[] { (9024f, 0.45f), (9083f, 0.7f), (9120f, 0.78f), (9141f, 0.5f) }) Table(up, x, d);
            CounterBottles(up, 9082.5f, 9108f, 9, yTop - 0.435f * H);   // tiskin takareuna (tiski kuvassa x ≈ 9079–9111, pinta ~0,43 H)
        }
        if (vbar != null)
        {
            float yTop = vbar.maxDepthY + 0.60f * H;
            float bx0 = vbar.walkMinX - 1.5f;
            foreach (var (dx, d) in new[] { (12f, 0.55f), (30f, 0.7f), (62f, 0.55f) }) Table(vbar, bx0 + dx, d);
            CounterBottles(vbar, bx0 + 3600f / 106.96f + 1f, bx0 + 5630f / 106.96f - 1f, 10, yTop - 0.385f * H);   // tiski kuvissa ~3600–5630 px, pinta ~0,385 H
        }
        // Sohvi: grilliin ja molempiin baareihin
        var sohvi = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.gameObject.scene != kal && t.name == "Sohvi" && t.GetComponent<Dancer>() != null);
        int ns = 0;
        // paikat 9.12.2026 renderöinnistä: Sohvi tiskin takana, kuvan alareuna tiskin takareunassa, skaala 1,6 (alueiden actorScale 1,6)
        void Sohvi(Area a, float x, float y)
        {
            if (sohvi == null || a == null) return;
            var g = Object.Instantiate(sohvi.gameObject);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, kal);
            g.transform.SetParent(rootP.transform, true); g.name = "Sohvi (" + a.areaName.Replace("Kalapudas ", "") + ")";
            g.transform.position = new Vector3(x, y, 0f); g.transform.localScale = new Vector3(1.6f, 1.6f, 1f); ns++;
            if (a != grill) KalapudasFix444.ScaleKeepBottom(g.transform, KalapudasFix444.BarActorScale);   // 9.12.: baareissa pienempi, kuvan alareuna pysyy tiskin reunassa
        }
        Sohvi(grill, 7018.2f, 0.355f);        // kassanäytön oikealla puolella
        Sohvi(up, 9095.2f, 2.487f);           // baaritiskin takana
        if (vbar != null) Sohvi(vbar, 22044.83f, 3.044f);   // hanojen ja kassakoneen välissä

        // roskapöntöt: kadulle ja Välitielle seinän viereen
        SetupAndSlice(TrashCanPath); SetupAndSlice(TrashCanRollPath);
        Sprite[] Frames(string p) => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Sprite>().OrderBy(sp => int.TryParse(sp.name.Substring(sp.name.LastIndexOf('_') + 1), out int n) ? n : 0).ToArray();
        var stand = Frames(TrashCanPath); var roll = Frames(TrashCanRollPath).Take(6).ToArray();
        var junk = Enumerable.Range(1, 14).Where(i => i != 7).Select(i => ImportShipSprite("Assets/Sprites/Rekvisiitta/roskat/roska_" + i.ToString("00") + ".png", 200f, false, SpriteAlignment.Center)).Where(sp => sp != null).ToArray();
        var lid = ImportShipSprite("Assets/Sprites/Rekvisiitta/roskat/kansi.png", 200f, false, SpriteAlignment.Center);
        var hat = ImportShipSprite("Assets/Sprites/Rekvisiitta/roskat/roska_13.png", 200f, false, SpriteAlignment.Center);
        int ntc = 0;
        void Can(Area a, float x, float d)
        {
            if (a == null || stand.Length == 0) return;
            var go = new GameObject("Roskapönttö " + (++ntc));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, kal);
            go.transform.SetParent(rootT.transform, false);
            go.transform.position = new Vector3(x, a.MaxDepthAtX(x, a.maxDepthY) - 0.16f - 0.12f * d, 0f);
            var vis = new GameObject("Visual").AddComponent<SpriteRenderer>(); vis.transform.SetParent(go.transform, false);
            var sh = new GameObject("Shadow").AddComponent<SpriteRenderer>(); sh.transform.SetParent(go.transform, false);
            var c = go.AddComponent<Crate>();
            c.sprites = stand; c.breakable = false; c.rollSprites = roll; c.visualScale = 0.64f; c.throwDamage = 18; c.hitRadiusX = 0.8f;
            c.lidSprite = lid; c.hatSprite = hat; c.hatChance = 0.5f; c.spillSprites = junk; c.spillCount = 7; c.moneyChance = 0f; c.energyChance = 0f; c.body = vis; c.shadow = sh;
            vis.sprite = stand[0];
            go.AddComponent<TrashSmoke>();
        }
        if (street != null) foreach (var (dx, d) in new[] { (30f, 0.3f), (72f, 0.5f), (108f, 0.3f), (145f, 0.5f), (180f, 0.3f), (215f, 0.5f), (250f, 0.3f), (285f, 0.5f) }) Can(street, street.walkMinX + dx, d);
        if (vstreet != null) foreach (var (dx, d) in new[] { (20f, 0.4f), (55f, 0.3f), (95f, 0.5f), (130f, 0.3f) }) Can(vstreet, vstreet.walkMinX + dx, d);

        EditorSceneManager.MarkSceneDirty(kal); EditorSceneManager.SaveScene(kal);
        Info("Kalapudas: " + ne + " vihua, " + ntc + " roskista, " + nt + " pöytää, " + nb + " pulloa, " + ns + " Sohvia." + (report.Count > 0 ? "\n" + string.Join("\n", report) : "") + "\nAjamatta Unityssä.");
    }
}
