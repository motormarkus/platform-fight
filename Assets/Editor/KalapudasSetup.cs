using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Kalapudas (valikko 440): bonuskenttä, oma scene Assets/Scenes/Areas/Kalapudas.unity. Katu viidestä kuvasta (kuva 5 = yhdistetty 5+6+7: sivurakennus, bensa-asema ja kauppa)
/// ja neljä parallaksikerrosta kaukaa lähelle: taivas, metsä, pelto (toistuvat saumattomasti). Ei vihuja eikä tehtäviä vielä; kentällä voi kulkea testissä.
/// Komentorivi: -executeMethod BeatEmUpSetup.RunKalapudasBatch (Unityn pitää olla kiinni).</summary>
public static partial class BeatEmUpSetup
{
    const string KalapudasScenePath = "Assets/Scenes/Areas/Kalapudas.unity";
    public const float KalapudasX0 = 5000f;   // pieni x: suuri x (200000) pätkii kävellessä ja jättää hiusrakoja (float-tarkkuus)

    public static void RunKalapudasBatch() { batch = true; try { Step("440 Kalapudas", AddKalapudas); } finally { batch = false; } }

#if TF_DEV_MENUS
    [MenuItem("Beat em up/440. Kalapudas: bonuskenttä (katu ja neljä parallaksia)", false, 440)]
#endif
    static void AddKalapudas()
    {
        if (PlayModeBlocked()) return;
        const string T = "Assets/Sprites/Taustat/";
        var street = new[] { "kalapudas_katu_1", "kalapudas_katu_2", "kalapudas_katu_3", "kalapudas_katu_4", "kalapudas_katu_5", "kalapudas_katu_6", "kalapudas_katu_7", "kalapudas_katu_8" };   // 6 ja 7: kahvilaversio (huoltoaseman ikkunat täytetty); kuvat 4096 x 1476, saumattomat, ei limitystä
        foreach (var f in street.Concat(new[] { "kalapudas_taivas", "kalapudas_metsa", "kalapudas_pellot" }))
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
            const float Zoom = 1.15f, ActorScale = 1f;   // hahmo oli liian iso katuun nähden: kuva ja kamera suurennetaan yhdessä 15 % (ActorScale 1 = hahmoja ei pienennetä erikseen; kokeiltavana ensin vain tämä)
            const float H = 12f * Zoom, cy = 1.4f, top = cy + H * 0.5f, X0 = KalapudasX0;
            float W = 1672f / (941f / H);            // ruudun leveys yksikköinä
            float ppu = 1476f / H;                   // kaikki kuvat 1476 px korkeita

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
                sr.transform.SetParent(root.transform, false); sr.sprite = sp; sr.sortingOrder = -10000 + i;
                sr.transform.position = new Vector3(x + w * 0.5f, cy, 0f);
                sr.transform.localScale = Vector3.one;
                x += w;
            }
            float totalW = x - X0;

            var area = ReuseArea("Alue: Kalapudas");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(area.gameObject, scene);
            area.areaName = "Kalapudas"; area.useSidewalk = false;
            area.maxDepthY = top - 0.64f * H;   // ylin sallittu raja (levennys); muualla rajoittaa depthLimits (0,70 = rakennusten alareuna)
            area.minDepthY = top - 0.985f * H;   // tie kuvan alareunaan
            area.walkMinX = X0 + 1.5f; area.walkMaxX = X0 + totalW - 4f;
            area.camMinX = X0 + W * 0.5f; area.camMaxX = Mathf.Max(area.camMinX, X0 + totalW - W * 0.5f);
            area.actorScale = ActorScale; area.camSize = 6f * Zoom; area.camRiseY = 0f; area.camOffsetY = 0f; area.backScale = 1f;
            {   // takaraja kohdittain (kadun kuva 2, px vasemmasta reunasta): jalkakäytävä levenee pylväiden ja pihan kohdalla, jolloin hahmo voi nousta vähän ylemmäs
                float p2 = X0 + 4096f / ppu;
                System.Func<float, float, Vector2> L = (px, fr) => new Vector2(p2 + px / ppu, top - fr * H);
                area.depthLimits = new[] { L(150f, 0.70f), L(450f, 0.65f), L(750f, 0.64f), L(3000f, 0.64f), L(3300f, 0.70f) };
            }

            // parallaksit kaukaa lähelle: kuvan rivi nousee ylös (px) niin, että horisontti jää rakennusten takaa näkyviin
            var layers = new[]
            {
                ("Taivas", "kalapudas_taivas", -10100, 0.08f),
                ("Metsä", "kalapudas_metsa", -10090, 0.25f),
                ("Pelto", "kalapudas_pellot", -10080, 0.45f),
            };
            float left = area.camMinX - W * 0.5f, range = area.camMaxX - area.camMinX;
            foreach (var (name, file, order, factor) in layers)
            {
                var sp = ImportShipSprite(T + file + ".png", ppu, true, SpriteAlignment.Center);
                if (sp == null) { Info("Kuvan tuonti epäonnistui: " + file); return; }
                float iw = sp.bounds.size.x;
                // kuvat ovat vaakasuunnassa saumattomia ja samankokoisia kuin katu (sama alareuna): toistetaan sellaisenaan, ei peilausta
                int extra = Mathf.Max(0, Mathf.CeilToInt((W + factor * range) / iw)) ;
                var sr = new GameObject("Kalapudas: " + name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(root.transform, false); sr.sprite = sp; sr.sortingOrder = order;
                sr.transform.position = new Vector3(left + iw * 0.5f, cy, 0f);
                var pl = sr.gameObject.AddComponent<ParallaxLayer>();
                pl.factor = factor; pl.mirrorCopies = 0;
                pl.extraSprites = Enumerable.Repeat(sp, extra).ToArray();
                pl.startCamX = area.camMinX; pl.minX = area.camMinX - 2f; pl.maxX = area.camMaxX + 2f;
            }
            // ---- grilli: sisätila (kaksi kuvaa, uloskäynti oikealla) ja ovi kadun kahvilarakennuksen lasiovista ----
            string grilliReport = "";
            if (File.Exists(T + "kalapudas_grilli_1.png") && File.Exists(T + "kalapudas_grilli_2.png"))
            {
                const float Gx0 = 7000f;
                const float entrancePx = 575f;     // kadun kuva 2: lasiovet (kuvan x, px vasemmasta reunasta)
                const float exitPx = 3709f;        // grillin kuva 2: uloskäynnin lasiovi (kuvan x, px)
                foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Kalapudas grilli" || g.name == "Alue: Kalapudas grilli" || g.name == "Kalapudas grillin ovet").ToArray()) Undo.DestroyObjectImmediate(o);
                var groot = new GameObject("Kalapudas grilli");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(groot, scene);
                Undo.RegisterCreatedObjectUndo(groot, "Kalapudas grilli");
                float gx = Gx0, firstW = 0f;
                for (int i = 1; i <= 2; i++)
                {
                    var gsp = ImportShipSprite(T + "kalapudas_grilli_" + i + ".png", ppu, false, SpriteAlignment.Center);
                    if (gsp == null) { Info("Kuvan tuonti epäonnistui: kalapudas_grilli_" + i); return; }
                    float gw = gsp.bounds.size.x; if (i == 1) firstW = gw;
                    var gsr = new GameObject("Grilli " + i).AddComponent<SpriteRenderer>();
                    gsr.transform.SetParent(groot.transform, false); gsr.sprite = gsp; gsr.sortingOrder = -10000;
                    gsr.transform.position = new Vector3(gx + gw * 0.5f, cy, 0f);
                    gx += gw;
                }
                float gTotal = gx - Gx0;
                var garea = ReuseArea("Alue: Kalapudas grilli");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(garea.gameObject, scene);
                garea.areaName = "Kalapudas grilli"; garea.useSidewalk = false;
                garea.maxDepthY = top - 0.78f * H; garea.minDepthY = top - 0.985f * H;   // lattia alkaa tiskin alareunasta (~78 % kuvan korkeudesta)
                garea.walkMinX = Gx0 + 1.5f; garea.walkMaxX = Gx0 + gTotal - 1.5f;
                garea.camMinX = Gx0 + W * 0.5f; garea.camMaxX = Mathf.Max(garea.camMinX, Gx0 + gTotal - W * 0.5f);
                garea.actorScale = 1.6f; garea.camSize = 6f * Zoom; garea.camRiseY = 0f; garea.camOffsetY = 0f; garea.backScale = 1f; garea.depthLimits = new Vector2[0];
                EditorUtility.SetDirty(garea);

                var gdoors = new GameObject("Kalapudas grillin ovet");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gdoors, scene);
                Undo.RegisterCreatedObjectUndo(gdoors, "Kalapudas grillin ovet");
                Door MakeGDoor(string dn, string prompt, Area here, Area target, Vector3 pos, Vector2 spawn)
                {
                    var d = new GameObject(dn).AddComponent<Door>();
                    d.transform.SetParent(gdoors.transform, false); d.transform.position = pos;
                    d.prompt = prompt; d.here = here; d.target = target; d.spawnPoint = spawn; d.halfWidth = 1.6f; d.maxDistanceFromWall = 2.2f;
                    return d;
                }
                float entX = X0 + 4096f / ppu + entrancePx / ppu;               // kadun kuva 2 alkaa 4096 px:n päästä
                float exitX = Gx0 + firstW + exitPx / ppu;
                MakeGDoor("Kalapudas: grilliin", "Mene grilliin", area, garea, new Vector3(entX, area.maxDepthY, 0f), new Vector2(exitX - 3.0f, Mathf.Lerp(garea.maxDepthY, garea.minDepthY, 0.5f)));
                MakeGDoor("Kalapudas grilli: ulos", "Mene ulos", garea, area, new Vector3(exitX, garea.maxDepthY, 0f), new Vector2(entX + 0.5f, Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.3f)));
                // koriste-esineet tiskin päällä (käyttäjän esikatseluluonnoksen mukaan; mitat ja paikat grillin kuvan 2 pikseleinä)
                var props = new GameObject("Grillin esineet");
                props.transform.SetParent(groot.transform, false);
                void Prop(string file, string pn, float centerPx, float bottomPx, float widthPx)
                {
                    string path = "Assets/Sprites/Props/" + file;
                    if (!File.Exists(path)) return;
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (tex == null) return;
                    float spritePpu = tex.width / (widthPx / ppu);
                    var psp = ImportShipSprite(path, spritePpu, false, SpriteAlignment.BottomCenter);
                    if (psp == null) return;
                    var pr = new GameObject(pn).AddComponent<SpriteRenderer>();
                    pr.transform.SetParent(props.transform, false); pr.sprite = psp; pr.sortingOrder = -9900;
                    pr.transform.position = new Vector3(Gx0 + firstW + centerPx / ppu, top - bottomPx / ppu, 0f);
                }
                Prop("grilli_pehmiskone.png", "Pehmiskone", 1606f, 842f, 360f);
                Prop("grilli_sipsihylly.png", "Sipsihylly", 2484f, 846f, 717f);
                grilliReport = " Grilli: sisäänkäynti kadulla x " + entX.ToString("0.0") + ", sisätila x " + Gx0.ToString("0") + "–" + (Gx0 + gTotal).ToString("0") + ", uloskäynti x " + exitX.ToString("0.0") + ".";
            }
            else grilliReport = " Grillin kuvia (kalapudas_grilli_1/2.png) ei löytynyt: grilliä ei tehty.";

            // ---- yläbaari: sisätila (4 kuvaa), portaat kadun kuvassa 3 (metalliportaat), uloskäynti oikean päädyn ovesta ----
            string ylaReport = "";
            if (Enumerable.Range(1, 4).All(i => File.Exists(T + "kalapudas_yla_" + i + ".png")))
            {
                const float Yx0 = 9000f;
                const float stairsPx = 2230f;      // kadun kuva 3: portaiden keskikohta (px kuvan vasemmasta reunasta)
                const float yExitPx = 3754f;       // yläbaarin kuva 4: oikean päädyn lasiovi (px)
                foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Kalapudas yläbaari" || g.name == "Alue: Kalapudas yläbaari" || g.name == "Kalapudas yläbaarin ovet").ToArray()) Undo.DestroyObjectImmediate(o);
                var yroot = new GameObject("Kalapudas yläbaari");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(yroot, scene);
                Undo.RegisterCreatedObjectUndo(yroot, "Kalapudas yläbaari");
                float yx = Yx0, yW = 0f;
                for (int i = 1; i <= 4; i++)
                {
                    var ysp = ImportShipSprite(T + "kalapudas_yla_" + i + ".png", ppu, false, SpriteAlignment.Center);
                    if (ysp == null) { Info("Kuvan tuonti epäonnistui: kalapudas_yla_" + i); return; }
                    float w = ysp.bounds.size.x; if (i == 1) yW = w;
                    var ysr = new GameObject("Yläbaari " + i).AddComponent<SpriteRenderer>();
                    ysr.transform.SetParent(yroot.transform, false); ysr.sprite = ysp; ysr.sortingOrder = -10000;
                    ysr.transform.position = new Vector3(yx + w * 0.5f, cy, 0f);
                    yx += w;
                }
                float yTotal = yx - Yx0;
                const string exitPath = "Assets/Sprites/Props/kalapudas_exit.png";
                if (File.Exists(exitPath))
                {
                    var esp = ImportShipSprite(exitPath, ppu, false, SpriteAlignment.BottomCenter);   // käyttäjän ohje: pivot alhaalla keskellä, sijainti (8192, 0) px, sama PPU
                    if (esp != null)
                    {
                        var esr = new GameObject("EXIT").AddComponent<SpriteRenderer>();
                        esr.transform.SetParent(yroot.transform, false); esr.sprite = esp; esr.sortingOrder = -9900;
                        esr.transform.position = new Vector3(Yx0 + 8192f / ppu, top - H, 0f);
                    }
                }
                var yarea = ReuseArea("Alue: Kalapudas yläbaari");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(yarea.gameObject, scene);
                yarea.areaName = "Kalapudas yläbaari"; yarea.useSidewalk = false; yarea.music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Musiikki/CrashlandedMix4.mp3"); yarea.musicGain = 1f;   // bändin kappale soi baarissa, vessoissa ja terassilla (BarAmbience säätää)
                yarea.maxDepthY = top - 0.68f * H; yarea.minDepthY = top - 0.985f * H;   // lattia alkaa seinän alareunasta (~62 % kuvan korkeudesta)
                yarea.walkMinX = Yx0 + 1.5f; yarea.walkMaxX = Yx0 + yTotal - 1.5f;
                yarea.camMinX = Yx0 + W * 0.5f; yarea.camMaxX = Mathf.Max(yarea.camMinX, Yx0 + yTotal - W * 0.5f);
                yarea.actorScale = KalapudasFix444.BarActorScale; yarea.camSize = 6f * Zoom; yarea.camRiseY = 0f; yarea.camOffsetY = 0f; yarea.backScale = 1f; yarea.depthLimits = new Vector2[0];
                EditorUtility.SetDirty(yarea);
                foreach (var oldAmb in scene.GetRootGameObjects().Where(g => g.name == "Baarin musiikki").ToArray()) Undo.DestroyObjectImmediate(oldAmb);
                var ambGo = new GameObject("Baarin musiikki");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ambGo, scene);
                Undo.RegisterCreatedObjectUndo(ambGo, "Baarin musiikki");
                ambGo.AddComponent<BarAmbience>().stageX = Yx0 + 5760f / ppu;   // lava: kuvien 1–2 rajalta noin 4350–7170 px
                // KÖLI-bändi lavalle (Tools/BandAssets/koli_kuvat.py -> Assets/Sprites/Band/koli_0..5.png)
                foreach (var oldBand in scene.GetRootGameObjects().Where(g => g.name == "Bändi KÖLI").ToArray()) Undo.DestroyObjectImmediate(oldBand);
                string bandInfo = "Assets/Sprites/Band/koli_info.txt";
                if (File.Exists(bandInfo))
                {
                    var bi = File.ReadAllText(bandInfo).Split(' ');
                    int bcw = int.Parse(bi[0]), bch = int.Parse(bi[1]), bcols = int.Parse(bi[2]), brows = int.Parse(bi[3]), bcount = int.Parse(bi[4]);
                    var bandFrames = new List<Sprite>();
                    for (int sh = 0; bandFrames.Count < bcount; sh++)
                    {
                        string bp = "Assets/Sprites/Band/koli_" + sh + ".png";
                        if (!File.Exists(bp)) break;
                        var ti = (TextureImporter)AssetImporter.GetAtPath(bp);
                        var tex0 = new Texture2D(2, 2); tex0.LoadImage(File.ReadAllBytes(bp));
                        int tw = tex0.width, th = tex0.height; Object.DestroyImmediate(tex0);
                        var metas = new List<SpriteMetaData>();
                        for (int k = 0; k < bcols * brows && bandFrames.Count + metas.Count < bcount; k++)
                        {
                            int rr = k / bcols, cc = k % bcols;
                            metas.Add(new SpriteMetaData { name = "koli_" + sh + "_" + k, rect = new Rect(cc * bcw, th - (rr + 1) * bch, bcw, bch), alignment = (int)SpriteAlignment.Custom, pivot = new Vector2(0.5f, 0f) });
                        }
                        ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Multiple; ti.spritePixelsPerUnit = 100f;
                        ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.mipmapEnabled = false; ti.alphaIsTransparency = true; ti.maxTextureSize = 4096;
                        #pragma warning disable CS0618
                        ti.spritesheet = metas.ToArray();
                        #pragma warning restore CS0618
                        ti.SaveAndReimport();
                        var subs = AssetDatabase.LoadAllAssetsAtPath(bp).OfType<Sprite>().OrderBy(sp => int.Parse(sp.name.Substring(sp.name.LastIndexOf('_') + 1))).ToList();
                        bandFrames.AddRange(subs);
                    }
                    if (bandFrames.Count > 0)
                    {
                        float stageX = Yx0 + 5760f / ppu, stageFeetY = top - 0.545f * H;   // lavan lattian keskikohta (lattia ~0,47–0,54 kuvan korkeudesta)
                        var bgo = new GameObject("Bändi KÖLI");
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(bgo, scene);
                        Undo.RegisterCreatedObjectUndo(bgo, "Bändi KÖLI");
                        bgo.transform.position = new Vector3(stageX, stageFeetY, 0f);
                        bgo.transform.localScale = Vector3.one * 1.6f;   // päät lähes kattoon (laulajan pää ~0,17 kuvan korkeudesta)
                        var bsr = bgo.AddComponent<SpriteRenderer>(); bsr.sprite = bandFrames[0]; bsr.sortingOrder = -9900;
                        var bs = bgo.AddComponent<BandStage>(); bs.frames = bandFrames.ToArray(); bs.stageX = stageX;
                        EditorUtility.SetDirty(bgo);
                    }
                }
                var ydoors = new GameObject("Kalapudas yläbaarin ovet");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ydoors, scene);
                Undo.RegisterCreatedObjectUndo(ydoors, "Kalapudas yläbaarin ovet");
                Door MakeYDoor(string dn, string prompt, Area here, Area target, Vector3 pos, Vector2 spawn)
                {
                    var d = new GameObject(dn).AddComponent<Door>();
                    d.transform.SetParent(ydoors.transform, false); d.transform.position = pos;
                    d.prompt = prompt; d.here = here; d.target = target; d.spawnPoint = spawn; d.halfWidth = 1.6f; d.maxDistanceFromWall = 2.2f;
                    return d;
                }
                float stX = X0 + (2f * 4096f + stairsPx) / ppu;
                float yExitX = Yx0 + 3f * yW + yExitPx / ppu;
                float signX = Yx0 + 8192f / ppu;   // EXIT-kyltti lattialla keskellä baaria = uloskäynti (ruudun alareunassa)
                MakeYDoor("Kalapudas: yläbaariin (portaat)", "Nouse yläbaariin", area, yarea, new Vector3(stX, top - 0.74f * H, 0f), new Vector2(signX, Mathf.Lerp(yarea.maxDepthY, yarea.minDepthY, 0.4f)));
                var exitDoor = MakeYDoor("Kalapudas yläbaari: ulos (EXIT)", "Mene ulos portaille", yarea, area, new Vector3(signX, yarea.minDepthY, 0f), new Vector2(stX + 0.5f, Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.3f)));
                exitDoor.atFront = true; exitDoor.halfWidth = 2.2f;
                // vessat: kopio Vegasin vessoista (omat kuvakopiot, ettei Vegasin tuontiasetukset muutu); miesten ovi = sininen kolmio, naisten = punainen pallo (yläbaarin kuva 1)
                string wcReport = "";
                var wcFiles = new[] { "kalapudas_vessa_pesu", "kalapudas_vessa_kopit" };
                if (wcFiles.All(wf => File.Exists(T + wf + ".png")))
                {
                    foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Kalapudas miesten vessa" || g.name == "Kalapudas naisten vessa" || g.name == "Kalapudas vessat ovet" || g.name == "Alue: Kalapudas miesten vessa" || g.name == "Alue: Kalapudas naisten vessa").ToArray()) Undo.DestroyObjectImmediate(o);
                    var wcTex0 = AssetDatabase.LoadAssetAtPath<Texture2D>(T + wcFiles[0] + ".png");
                    float wcPpu = wcTex0.height / H, wcImgW = wcTex0.width / wcPpu, wcTotal = wcFiles.Length * wcImgW;
                    var wdoors = new GameObject("Kalapudas vessat ovet");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wdoors, scene);
                    Undo.RegisterCreatedObjectUndo(wdoors, "Kalapudas vessat ovet");
                    Door MakeWDoor(string dn, string prompt, Area here, Area target, float dx, Vector2 spawn)
                    {
                        var d = new GameObject(dn).AddComponent<Door>();
                        d.transform.SetParent(wdoors.transform, false); d.transform.position = new Vector3(dx, here.maxDepthY - 0.3f, 0f);
                        d.prompt = prompt; d.here = here; d.target = target; d.spawnPoint = spawn;
                        d.halfWidth = 1.5f; d.maxDistanceFromWall = 2.4f; d.onGround = true; d.groundHalfDepth = 1.6f;
                        return d;
                    }
                    foreach (var (wcName, wx0, doorPx, wprompt) in new[] { ("Kalapudas miesten vessa", 11000f, 530f, "Mene miesten vessaan"), ("Kalapudas naisten vessa", 12000f, 1090f, "Mene naisten vessaan") })
                    {
                        var wroot = new GameObject(wcName);
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wroot, scene);
                        Undo.RegisterCreatedObjectUndo(wroot, wcName);
                        var warea = ReuseArea("Alue: " + wcName);
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(warea.gameObject, scene);
                        warea.areaName = wcName; warea.useSidewalk = false; warea.music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Musiikki/CrashlandedMix4.mp3"); warea.musicGain = 1f;   // bändin kappale soi baarissa, vessoissa ja terassilla (BarAmbience säätää)
                        warea.maxDepthY = top - 0.60f * H; warea.minDepthY = top - 0.985f * H;
                        warea.walkMinX = wx0 + wcImgW * 0.04f; warea.walkMaxX = wx0 + wcTotal - wcImgW * 0.04f;
                        warea.camMinX = wx0 + W * 0.5f; warea.camMaxX = Mathf.Max(warea.camMinX, wx0 + wcTotal - W * 0.5f);
                        warea.camSize = 6f * Zoom; warea.camRiseY = 0f; warea.camOffsetY = 0f; warea.backScale = 1f; warea.depthLimits = new Vector2[0];
                        for (int i = 0; i < wcFiles.Length; i++)
                        {
                            var wsp = ImportShipSprite(T + wcFiles[i] + ".png", wcPpu, false, SpriteAlignment.Center);
                            if (wsp == null) { Info("Kuvan tuonti epäonnistui: " + wcFiles[i]); return; }
                            var wsr = new GameObject("Vessa " + (i + 1)).AddComponent<SpriteRenderer>();
                            wsr.transform.SetParent(wroot.transform, false); wsr.sprite = wsp; wsr.sortingOrder = -10000;
                            wsr.transform.position = new Vector3(wx0 + wcImgW * (i + 0.5f), cy, 0f);
                        }
                        float wInX = wx0 + wcImgW * 0.150f, bX = Yx0 + doorPx / ppu;
                        float wInY = Mathf.Lerp(warea.maxDepthY, warea.minDepthY, 0.12f), bY = Mathf.Lerp(yarea.maxDepthY, yarea.minDepthY, 0.12f);
                        MakeWDoor("Kalapudas: " + wcName + " ovi sisään", wprompt, yarea, warea, bX, new Vector2(wInX + 1.2f, wInY));
                        MakeWDoor("Kalapudas: " + wcName + " ovi ulos", "Mene takaisin baariin", warea, yarea, wInX, new Vector2(bX, bY));
                        EditorUtility.SetDirty(warea);
                        wcReport += wcName + " x " + wx0.ToString("0") + ", ";
                    }
                    wcReport = " Vessat (kopio Vegasista): " + wcReport.TrimEnd(' ', ',') + ".";
                }
                else wcReport = " Vessakuvia (kalapudas_vessa_*.png) ei löytynyt: vessoja ei tehty.";
                // terassi: 3 tasoa (kauko, kylä, terassi), kaksi kuvaa kussakin; terassi paikallaan, kauko ja kylä parallaksina
                string terReport = "";
                var terFiles = new[] { "kalapudas_kauko_1", "kalapudas_kauko_2", "kalapudas_kyla_1", "kalapudas_kyla_2", "kalapudas_terassi_1", "kalapudas_terassi_2" };
                if (terFiles.All(tf => File.Exists(T + tf + ".png")))
                {
                    const float Tx0 = 14000f;
                    foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Kalapudas terassi" || g.name == "Alue: Kalapudas terassi" || g.name == "Kalapudas terassin ovet").ToArray()) Undo.DestroyObjectImmediate(o);
                    var troot = new GameObject("Kalapudas terassi");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(troot, scene);
                    Undo.RegisterCreatedObjectUndo(troot, "Kalapudas terassi");
                    Sprite TS(string tn) { return ImportShipSprite(T + tn + ".png", ppu, false, SpriteAlignment.Center); }
                    var t1 = TS("kalapudas_terassi_1"); var t2 = TS("kalapudas_terassi_2");
                    if (t1 == null || t2 == null) { Info("Terassin kuvien tuonti epäonnistui."); return; }
                    float tw = t1.bounds.size.x, tTotal = tw * 2f;
                    for (int i = 0; i < 2; i++)
                    {
                        var tsr = new GameObject("Terassi " + (i + 1)).AddComponent<SpriteRenderer>();
                        tsr.transform.SetParent(troot.transform, false); tsr.sprite = i == 0 ? t1 : t2; tsr.sortingOrder = -10000;
                        tsr.transform.position = new Vector3(Tx0 + tw * (i + 0.5f), cy, 0f);
                    }
                    var tarea = ReuseArea("Alue: Kalapudas terassi");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(tarea.gameObject, scene);
                    tarea.areaName = "Kalapudas terassi"; tarea.useSidewalk = false; tarea.music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Musiikki/CrashlandedMix4.mp3"); tarea.musicGain = 1f;   // bändin kappale soi baarissa, vessoissa ja terassilla (BarAmbience säätää)
                    tarea.maxDepthY = top - 0.66f * H; tarea.minDepthY = top - 0.985f * H;   // kaiteen/loossien alareuna ~63 % kuvan korkeudesta
                    tarea.actorScale = KalapudasFix444.BarActorScale; tarea.walkMinX = Tx0 + 1.5f; tarea.walkMaxX = Tx0 + tTotal - 1.5f;
                    tarea.camMinX = Tx0 + W * 0.5f; tarea.camMaxX = Mathf.Max(tarea.camMinX, Tx0 + tTotal - W * 0.5f);
                    tarea.camSize = 6f * Zoom; tarea.camRiseY = 0f; tarea.camOffsetY = 0f; tarea.backScale = 1f; tarea.depthLimits = new Vector2[0];
                    EditorUtility.SetDirty(tarea);
                    // parallaksit: kauko liikkuu maailmassa 85 % kameran liikkeestä (kerroin 0,15), kylä 50 % (kerroin 0,50); keskellä kenttää kuvat ovat linjassa terassin kanssa
                    float travel = tarea.camMaxX - tarea.camMinX, camMid = (tarea.camMinX + tarea.camMaxX) * 0.5f;
                    foreach (var (pn, pf, porder) in new[] { ("kauko", 0.15f, -10200), ("kyla", 0.50f, -10100) })
                    {
                        var p1 = TS("kalapudas_" + pn + "_1"); var p2 = TS("kalapudas_" + pn + "_2");
                        if (p1 == null || p2 == null) continue;
                        var psr = new GameObject("Terassi: " + pn).AddComponent<SpriteRenderer>();
                        psr.transform.SetParent(troot.transform, false); psr.sprite = p1; psr.sortingOrder = porder;
                        psr.transform.position = new Vector3(Tx0 + tw * 0.5f, cy, 0f);
                        var ppl = psr.gameObject.AddComponent<ParallaxLayer>();
                        ppl.factor = pf; ppl.mirrorCopies = 0; ppl.extraSprites = new[] { p2 };
                        ppl.startCamX = camMid - travel / (2f * pf);
                        ppl.minX = tarea.camMinX - 2f; ppl.maxX = tarea.camMaxX + 2f;
                    }
                    var tdoors = new GameObject("Kalapudas terassin ovet");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(tdoors, scene);
                    Undo.RegisterCreatedObjectUndo(tdoors, "Kalapudas terassin ovet");
                    float barDoorX = Yx0 + 3f * yW + yExitPx / ppu;
                    MakeYDoor("Kalapudas yläbaari: terassille", "Mene terassille", yarea, tarea, new Vector3(barDoorX, yarea.maxDepthY, 0f), new Vector2(Tx0 + 4f, Mathf.Lerp(tarea.maxDepthY, tarea.minDepthY, 0.4f)));
                    MakeYDoor("Kalapudas terassi: takaisin baariin", "Mene sisään baariin", tarea, yarea, new Vector3(Tx0 + 2.5f, tarea.maxDepthY, 0f), new Vector2(barDoorX - 3f, Mathf.Lerp(yarea.maxDepthY, yarea.minDepthY, 0.4f)));
                    MakeYDoor("Kalapudas terassi: takaisin baariin (oikea pää)", "Mene sisään baariin", tarea, yarea, new Vector3(tarea.walkMaxX - 1.0f, tarea.maxDepthY, 0f), new Vector2(barDoorX - 3f, Mathf.Lerp(yarea.maxDepthY, yarea.minDepthY, 0.4f)));   // 9.12.: oikeasta päästä ei päässyt pois
                    terReport = " Terassi x " + Tx0.ToString("0") + "–" + (Tx0 + tTotal).ToString("0") + ", ovi baarin oikeasta päädystä x " + barDoorX.ToString("0.0") + ", paluuovi terassin vasemmassa päässä.";
                }
                else terReport = " Terassin kuvia ei löytynyt: terassia ei tehty.";
                ylaReport = " Yläbaari: portaat kadulla x " + stX.ToString("0.0") + ", sisätila x " + Yx0.ToString("0") + "–" + (Yx0 + yTotal).ToString("0") + ", uloskäynti (EXIT-kyltti) x " + signX.ToString("0.0") + ". " + wcReport + terReport;
            }
            else ylaReport = " Yläbaarin kuvia (kalapudas_yla_1–4.png) ei löytynyt: yläbaaria ei tehty.";

            // ---- Välitie: toinen katu (Haukipudas, 4 kuvaa 4096 x 1476, rakennukset ja katu samassa kuvassa); ruutu pimenee kun ensimmäinen katu on kuljettu loppuun, hahmo tulee Välitien vasempaan päähän ----
            string valReport = "";
            {
                bool vok = Enumerable.Range(1, 4).All(i => File.Exists(T + "valitie_katu_" + i + ".png")) && File.Exists(T + "valitie_kaukometsa.png") && File.Exists(T + "valitie_lahipuut.png");
                if (!vok) valReport = " Välitien kuvia (valitie_*) ei löytynyt: Välitietä ei tehty.";
                else
                {
                    const float Vx0 = 16000f;
                    foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Kalapudas Välitie" || g.name == "Alue: Kalapudas Välitie" || g.name == "Kalapudas Välitien ovet").ToArray()) Undo.DestroyObjectImmediate(o);
                    var vroot = new GameObject("Kalapudas Välitie");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(vroot, scene);
                    Undo.RegisterCreatedObjectUndo(vroot, "Kalapudas Välitie");
                    var vkatu = Enumerable.Range(1, 4).Select(i => ImportShipSprite(T + "valitie_katu_" + i + ".png", ppu, false, SpriteAlignment.Center)).ToArray();
                    if (vkatu.Any(sp => sp == null)) { Info("Välitien kuvien tuonti epäonnistui."); return; }
                    float vw = vkatu[0].bounds.size.x, vTotal = vw * 4f;
                    var varea = ReuseArea("Alue: Kalapudas Välitie");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(varea.gameObject, scene);
                    varea.areaName = "Kalapudas Välitie"; varea.useSidewalk = false;
                    varea.maxDepthY = top - 0.66f * H; varea.minDepthY = top - 0.985f * H;   // rakennusten ja terassin alareuna ~63 %, jalkakäytävä ~63–71 %, tie alla
                    varea.walkMinX = Vx0 + 1.5f; varea.walkMaxX = Vx0 + vTotal - 1.5f;
                    varea.camMinX = Vx0 + W * 0.5f; varea.camMaxX = Mathf.Max(varea.camMinX, Vx0 + vTotal - W * 0.5f);
                    varea.camSize = 6f * Zoom; varea.camRiseY = 0f; varea.camOffsetY = 0f; varea.backScale = 1f; varea.depthLimits = new Vector2[0];
                    EditorUtility.SetDirty(varea);
                    for (int i = 0; i < 4; i++)
                    {
                        var vsr = new GameObject("Välitie katu " + (i + 1)).AddComponent<SpriteRenderer>();
                        vsr.transform.SetParent(vroot.transform, false); vsr.sprite = vkatu[i]; vsr.sortingOrder = -10000 + i;
                        vsr.transform.position = new Vector3(Vx0 + vw * (i + 0.5f), cy, 0f);
                    }
                    // ravintolan ikkunapohja (palan 3 kohdalla): maski avoimille ikkunoille. Jos baarisalin kuvat löytyvät, baari näkyy ikkunoista parallaksina (maski rajaa sen ikkunoihin), muuten tumma pohja
                    string vwinPath = T + "valitie_ikkunapohja_3.png";
                    bool barImgs = File.Exists(T + "valitie_baari_1.png") && File.Exists(T + "valitie_baari_2.png");
                    if (File.Exists(vwinPath))
                    {
                        var wsp = ImportShipSprite(vwinPath, ppu, false, SpriteAlignment.Center);
                        if (wsp != null)
                        {
                            Vector3 wpos = new Vector3(Vx0 + vw * 2.5f, cy, 0f);
                            if (!barImgs)
                            {
                                var wsr = new GameObject("Välitie ravintolan ikkunapohja").AddComponent<SpriteRenderer>();
                                wsr.transform.SetParent(vroot.transform, false); wsr.sprite = wsp; wsr.sortingOrder = -10010;
                                wsr.transform.position = wpos;
                            }
                            else
                            {
                                var mgo = new GameObject("Välitie ikkunamaski");
                                mgo.transform.SetParent(vroot.transform, false); mgo.transform.position = wpos;
                                var mask = mgo.AddComponent<SpriteMask>(); mask.sprite = wsp; mask.alphaCutoff = 0.2f;
                                var b1 = ImportShipSprite(T + "valitie_baari_1.png", ppu, false, SpriteAlignment.Center);
                                var b2 = ImportShipSprite(T + "valitie_baari_2.png", ppu, false, SpriteAlignment.Center);
                                if (b1 != null && b2 != null)
                                {
                                    float bw = b1.bounds.size.x;
                                    // baari kahdesta kuvasta ikkunoiden takana; siirtyy kameran mukana viidenneksen (k 0,2): sisällä oleva liikkuu ruudulla hitaammin kuin julkisivu
                                    var inroot = new GameObject("Välitie ikkunoiden baari");
                                    inroot.transform.SetParent(vroot.transform, false);
                                    inroot.transform.position = new Vector3(wpos.x, cy - 15f / ppu, 0f);
                                    inroot.transform.localScale = new Vector3(0.6f, 0.6f, 1f);   // baari 60 % kokoisena: ikkunoihin mahtuu enemmän salia
                                    foreach (var (bs, bx) in new[] { (b1, -bw * 0.5f), (b2, bw * 0.5f) })
                                    {
                                        var bsr = new GameObject("Baari").AddComponent<SpriteRenderer>();
                                        bsr.transform.SetParent(inroot.transform, false); bsr.sprite = bs; bsr.sortingOrder = -10010;
                                        bsr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                                        bsr.transform.localPosition = new Vector3(bx, 0f, 0f);
                                    }
                                    var iop = inroot.AddComponent<OffsetParallax>(); iop.baseX = wpos.x; iop.centerCamX = wpos.x; iop.k = 0.2f; iop.maxShift = 600f / ppu;
                                }
                            }
                        }
                    }
                    // parallaksit kaukaa lähelle: taivas Kalapudaksen olemassa olevasta taivaskerroksesta (sama kuva ja kerroin), sitten kaukometsä ja lähipuut (toistuvat)
                    float vleft = varea.camMinX - W * 0.5f, vrange = varea.camMaxX - varea.camMinX;
                    foreach (var (pname, pfile, porder, pfactor) in new[] { ("Taivas", "kalapudas_taivas", -10300, 0.08f), ("Kaukometsä", "valitie_kaukometsa", -10200, 0.25f), ("Lähipuut", "valitie_lahipuut", -10100, 0.45f) })
                    {
                        var psp = ImportShipSprite(T + pfile + ".png", ppu, true, SpriteAlignment.Center);
                        if (psp == null) { Info("Kuvan tuonti epäonnistui: " + pfile); return; }
                        float piw = psp.bounds.size.x;
                        int pextra = Mathf.Max(0, Mathf.CeilToInt((W + pfactor * vrange) / piw));
                        var psr = new GameObject("Välitie: " + pname).AddComponent<SpriteRenderer>();
                        psr.transform.SetParent(vroot.transform, false); psr.sprite = psp; psr.sortingOrder = porder;
                        psr.transform.position = new Vector3(vleft + piw * 0.5f, cy, 0f);
                        var ppl = psr.gameObject.AddComponent<ParallaxLayer>();
                        ppl.factor = pfactor; ppl.mirrorCopies = 0; ppl.extraSprites = Enumerable.Repeat(psp, pextra).ToArray();
                        ppl.startCamX = varea.camMinX; ppl.minX = varea.camMinX - 2f; ppl.maxX = varea.camMaxX + 2f;
                    }
                    // siirtymä: kun ensimmäinen katu on kuljettu loppuun, ruutu pimenee ja hahmo ilmestyy Välitien vasempaan päähän
                    var vdoors = new GameObject("Kalapudas Välitien ovet");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(vdoors, scene);
                    Undo.RegisterCreatedObjectUndo(vdoors, "Kalapudas Välitien ovet");
                    var vd = new GameObject("Kalapudas: Välitielle (katu loppu)").AddComponent<Door>();
                    vd.transform.SetParent(vdoors.transform, false);
                    vd.transform.position = new Vector3(area.walkMaxX - 0.5f, Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.5f), 0f);
                    vd.here = area; vd.target = varea; vd.prompt = "Välitie"; vd.autoTrigger = true; vd.halfWidth = 0.6f;
                    vd.onGround = true; vd.groundHalfDepth = 100f; vd.fadeTime = 0.7f;
                    vd.spawnPoint = new Vector2(Vx0 + 4f, Mathf.Lerp(varea.maxDepthY, varea.minDepthY, 0.4f));
                    // ravintolan aula (Kaytava) ja baarisali: hotellin/ravintolan sinisestä lasiovesta aulaan, aulan aukosta baariin
                    string roomReport = "";
                    if (new[] { "valitie_aula_1", "valitie_aula_2", "valitie_baari_1", "valitie_baari_2" }.All(rf => File.Exists(T + rf + ".png")))
                    {
                        Area MakeRoom(string rname, string r1, string r2, float rx0, float wallFrac)
                        {
                            foreach (var o in scene.GetRootGameObjects().Where(g => g.name == rname || g.name == "Alue: " + rname).ToArray()) Undo.DestroyObjectImmediate(o);
                            var rroot = new GameObject(rname);
                            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rroot, scene);
                            Undo.RegisterCreatedObjectUndo(rroot, rname);
                            float rx = rx0, rw = 0f;
                            foreach (var rf in new[] { r1, r2 })
                            {
                                var rsp = ImportShipSprite(T + rf + ".png", ppu, false, SpriteAlignment.Center);
                                if (rsp == null) return null;
                                rw = rsp.bounds.size.x;
                                var rsr = new GameObject(rf).AddComponent<SpriteRenderer>();
                                rsr.transform.SetParent(rroot.transform, false); rsr.sprite = rsp; rsr.sortingOrder = -10000;
                                rsr.transform.position = new Vector3(rx + rw * 0.5f, cy, 0f);
                                rx += rw;
                            }
                            var ra = ReuseArea("Alue: " + rname);
                            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ra.gameObject, scene);
                            ra.areaName = rname; ra.useSidewalk = false;
                            ra.maxDepthY = top - wallFrac * H; ra.minDepthY = top - 0.985f * H;
                            ra.walkMinX = rx0 + 1.5f; ra.walkMaxX = rx0 + 2f * rw - 1.5f;
                            ra.camMinX = rx0 + W * 0.5f; ra.camMaxX = Mathf.Max(ra.camMinX, rx0 + 2f * rw - W * 0.5f);
                            ra.actorScale = rname.EndsWith("baari") ? KalapudasFix444.BarActorScale : 1f; ra.camSize = 6f * Zoom; ra.camRiseY = 0f; ra.camOffsetY = 0f; ra.backScale = 1f; ra.depthLimits = new Vector2[0];
                            EditorUtility.SetDirty(ra);
                            return ra;
                        }
                        var aula = MakeRoom("Kalapudas Välitie: ravintolan aula", "valitie_aula_1", "valitie_aula_2", 20000f, 0.72f);
                        var baari = MakeRoom("Kalapudas Välitie: ravintolan baari", "valitie_baari_1", "valitie_baari_2", 22000f, 0.60f);
                        if (aula != null && baari != null)
                        {
                            Door RD(string dn, string prompt, Area here, Area target, float dx, Vector2 spawn)
                            {
                                var d = new GameObject(dn).AddComponent<Door>();
                                d.transform.SetParent(vdoors.transform, false); d.transform.position = new Vector3(dx, here.maxDepthY - 0.15f, 0f);
                                d.prompt = prompt; d.here = here; d.target = target; d.spawnPoint = spawn;
                                d.halfWidth = 1.6f; d.maxDistanceFromWall = 2.4f; d.onGround = true; d.groundHalfDepth = 1.8f;
                                return d;
                            }
                            float ax = 20000f, bx0 = 22000f;
                            float lobbyDoorX = ax + 512f / ppu, archX = ax + 2390f / ppu, barOpenX = bx0 + 7815f / ppu;
                            float ly = Mathf.Lerp(aula.maxDepthY, aula.minDepthY, 0.4f), by = Mathf.Lerp(baari.maxDepthY, baari.minDepthY, 0.4f);
                            var hd = new GameObject("Välitie: ravintolaan (aulaan)").AddComponent<Door>();
                            hd.transform.SetParent(vdoors.transform, false); hd.transform.position = new Vector3(Vx0 + (3f * 4096f + 614f) / ppu, varea.maxDepthY, 0f);   // sininen lasiovi: kuvan 4 vasen alue, 614 px kuvan alusta
                            hd.prompt = "Mene ravintolaan"; hd.here = varea; hd.target = aula; hd.spawnPoint = new Vector2(lobbyDoorX + 3f, ly); hd.halfWidth = 1.8f; hd.maxDistanceFromWall = 2.4f;
                            RD("Aula: ulos kadulle", "Mene ulos", aula, varea, lobbyDoorX, new Vector2(hd.transform.position.x + 0.5f, Mathf.Lerp(varea.maxDepthY, varea.minDepthY, 0.3f)));
                            RD("Aula: baariin", "Mene baariin", aula, baari, archX, new Vector2(barOpenX - 3f, by));
                            RD("Baari: aulaan", "Mene aulaan", baari, aula, barOpenX, new Vector2(archX + 3f, ly));
                            roomReport = " Ravintola: aula x " + ax.ToString("0") + ", baari x " + bx0.ToString("0") + ", ovi Välitien sinisestä lasiovesta x " + hd.transform.position.x.ToString("0.0") + ".";
                        }
                        else roomReport = " Ravintolan huoneiden luonti epäonnistui.";
                    }
                    valReport = " Välitie x " + Vx0.ToString("0") + "–" + (Vx0 + vTotal).ToString("0") + " (neljä kuvaa 4096 x 1476), siirtymä fade-pimennyksellä kadun oikeasta päästä x " + vd.transform.position.x.ToString("0.0") + ". Muut ovet ja vihut tekemättä." + roomReport;
                }
            }

            EditorUtility.SetDirty(area);

            File.WriteAllLines(KalapudasScenePath.Replace(".unity", ".areas.txt"), new[] { "Kalapudas", "Kalapudas grilli", "Kalapudas yläbaari", "Kalapudas miesten vessa", "Kalapudas naisten vessa", "Kalapudas terassi", "Kalapudas Välitie", "Kalapudas Välitie: ravintolan aula", "Kalapudas Välitie: ravintolan baari" });
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == KalapudasScenePath)) { list.Add(new EditorBuildSettingsScene(KalapudasScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
            Info("Kalapudas rakennettu (" + KalapudasScenePath + ", x " + X0.ToString("0") + "–" + (X0 + totalW).ToString("0") + "): katu 8 kuvasta, parallaksit taivas 0,08 / metsä 0,25 / pelto 0,45 toistettuina. " +
                 "Aloituspaikka x " + (X0 + 6f).ToString("0") + ", y " + Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.3f).ToString("0.00") + ". Ei vihuja eikä tehtäviä." + grilliReport + ylaReport + valReport + " Ajamatta Unityssä.");
        }
        finally { if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true); }
    }
}
