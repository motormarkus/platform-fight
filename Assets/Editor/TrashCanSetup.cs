using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Roskapöntöt (heitettävät, tynnyrin tavoin): Crate ilman rikkoutumista, vierii ja kolisee (Sfx/Barrel). Kuvat Assets/Sprites/Rekvisiitta/roskis.png ja roskis_pyorii.png.
/// Komentorivi: -executeMethod BeatEmUpSetup.RunTrashCansBatch (Unityn pitää olla kiinni). Sijoittaa pöntöt Bricktownin kadulle.</summary>
public static partial class BeatEmUpSetup
{
    const string TrashCanPath = "Assets/Sprites/Rekvisiitta/roskis.png";
    const string TrashCanRollPath = "Assets/Sprites/Rekvisiitta/roskis_pyorii.png";

    public static void RunTrashCansBatch() { batch = true; try { Step("Roskapöntöt", AddTrashCans); } finally { batch = false; } }

    static void AddTrashCans()
    {
        if (PlayModeBlocked()) return;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        SetupAndSlice(TrashCanPath); SetupAndSlice(TrashCanRollPath);
        Sprite[] Frames(string p) => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Sprite>()
            .OrderBy(sp => int.TryParse(sp.name.Substring(sp.name.LastIndexOf('_') + 1), out int n) ? n : 0).ToArray();
        var stand = Frames(TrashCanPath); var roll = Frames(TrashCanRollPath).Take(6).ToArray();   // kuvassa 6 kuvaa (8 solua)
        if (stand.Length == 0 || roll.Length == 0) { Info("Roskiksen kuvia ei saatu leikattua."); return; }
        var junk = Enumerable.Range(1, 14).Where(i => i != 7).Select(i => { string p = "Assets/Sprites/Rekvisiitta/roskat/roska_" + i.ToString("00") + ".png"; return ImportShipSprite(p, 200f, false, SpriteAlignment.Center); }).Where(sp => sp != null).ToArray();
        var lid = ImportShipSprite("Assets/Sprites/Rekvisiitta/roskat/kansi.png", 200f, false, SpriteAlignment.Center);
        var hat = ImportShipSprite("Assets/Sprites/Rekvisiitta/roskat/roska_13.png", 200f, false, SpriteAlignment.Center);   // paskaiset boksarit
        foreach (var o in scene.GetRootGameObjects().Where(g => g.name == "Roskapöntöt").ToArray()) Object.DestroyImmediate(o);
        var root = new GameObject("Roskapöntöt");
        var street = Object.FindObjectsByType<Area>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a.areaName == "Katu");
        if (street == null) { Info("Aluetta Katu ei löytynyt."); return; }
        int n = 0;
        // jalkakäytävä (kävelykatu) on kadun takaosassa: pöntöt seisovat siellä seinän ja reunakiven välissä (maxDepthY … curbDepthY), eivät ajoradalla
        float sideTop = street.maxDepthY - 0.3f, sideBottom = street.useSidewalk ? Mathf.Max(street.curbDepthY + 0.3f, street.minDepthY) : Mathf.Lerp(street.maxDepthY, street.minDepthY, 0.4f);
        if (sideBottom > sideTop) sideBottom = sideTop - 0.2f;
        // x (maailma): osa ovien vieressä (salin, Roccon, BAR:n, S-Clubin ja pelihallin ovet), osa välillä; syvyys 0 = seinän vieressä, 1 = reunakiven vieressä; ei ovien (−32, 0, 29, 58, 66, 151, 175) kohdalle
        var blocked = StreetObstacles(true);   // ovet, prätkät, laatikot ja tynnyrit (vanhat pöntöt on jo poistettu)
        foreach (var jc in Object.FindObjectsByType<Jerrycan>(FindObjectsSortMode.None)) blocked.Add(new Vector2(jc.transform.position.x, 0.8f));
        const float canHalf = 0.9f;
        float FreeX(float x0)
        {
            for (int k = 0; k <= 16; k++)
                foreach (float sgn in new[] { 1f, -1f })
                {
                    float x = x0 + sgn * k * 1.0f;
                    if (!Blocked(blocked, x, canHalf)) return x;
                    if (k == 0) break;
                }
            return x0;
        }
        // 9.12.2026: harvennettu puoleen (11 -> 6) käyttäjän pyynnöstä; paikat = scenessä jäljelle jääneet
        foreach (var (x0, d) in new[] { (-29.3f, 0.3f), (7f, 0.6f), (44.2f, 0.6f), (79f, 0.5f), (124f, 0.6f), (160f, 0.5f) })
        {
            float x = FreeX(x0); blocked.Add(new Vector2(x, 0.9f));
            var go = new GameObject("Roskapönttö " + (++n));
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(x, street.MaxDepthAtX(x, street.maxDepthY) - 0.625f - 0.12f * d, 0f);   // tynnyreiden linjalla (y ≈ -1,05; -0,16 jätti pöntön leijumaan)
            var vis = new GameObject("Visual").AddComponent<SpriteRenderer>(); vis.transform.SetParent(go.transform, false);
            var sh = new GameObject("Shadow").AddComponent<SpriteRenderer>(); sh.transform.SetParent(go.transform, false);
            var c = go.AddComponent<Crate>();
            c.sprites = stand; c.breakable = false; c.rollSprites = roll; c.visualScale = 0.64f; c.throwDamage = 18; c.hitRadiusX = 0.8f;   // kuva 512x384 on ppu 100 (3,3 yks), joten 0,64 = 2,1 yks (tynnyrin korkuinen)
            c.lidSprite = lid; c.hatSprite = hat; c.hatChance = 0.5f; c.spillSprites = junk; c.spillCount = 7; c.moneyChance = 0f; c.energyChance = 0f; c.body = vis; c.shadow = sh;
            vis.sprite = stand[0];
            go.AddComponent<TrashSmoke>();
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Info("Bricktownin kadulle lisätty " + n + " roskapönttöä jalkakäytävälle (y " + sideTop.ToString("0.00") + " … " + sideBottom.ToString("0.00") + ", curbDepthY " + street.curbDepthY.ToString("0.00") + ", useSidewalk " + street.useSidewalk + "). Ajamatta Unityssä.");
    }
}
