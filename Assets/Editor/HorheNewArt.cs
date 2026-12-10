using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Horhen uudet kuvat käyttäjän videoista ja kuvista (10.12.2026, Tools/HorheAssets/make_horhe_new.py):
/// idle 13 (väliaikainen), puhuva idle 29, kävely 14, juoksu 19, suora 21 (0-9 suora, 10-20 takasuora), potkukombo 22, torjunta 9, kultaharkko 24 (oma ajoitus),
/// osuma 6, kaatuminen 9 (0 osuma, 1-7 kaatuu, 8 makaa), ylösnousu 17.
/// Leikkaa sheetit uudelleen ja kytkee ne UccoLaivan Horheen. Vanhoilla kuvilla olleet liikkeet (ote, läpsyt, vasara, koukut, heitetty) pois tai uusilla kuvilla.
/// Ajetaan listasta Total Fist / ★ Aja odottavat valikot (RunPending).</summary>
public static partial class BeatEmUpSetup
{
    const string HorheScene = "Assets/Scenes/Areas/UccoLaiva.unity";
    static readonly string[] HorheNewSheets = { "horhe_idle", "horhe_idle_puhe", "horhe_kavely", "horhe_juoksu", "horhe_suora", "horhe_potkut", "horhe_torjunta",
                                                "horhe_harkko", "horhe_lapsy", "horhe_polvi", "horhe_nappaus", "horhe_alakoukku", "horhe_osuma", "horhe_kaatuminen", "horhe_ylosnousu" };

    public static void HorheNewArtStep() { Debug.Log("[Horhe] " + HorheNewArt()); }

    static string HorheNewArt()
    {
        var rep = new List<string>();
        foreach (var n in HorheNewSheets) { string p = FindTexture(n); if (p != null) rep.Add(n + " " + SetupAndSlice(p)); else rep.Add(n + " PUUTTUU"); }
        var sc = SceneManager.GetSceneByPath(HorheScene);
        bool opened = false;
        if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(HorheScene, OpenSceneMode.Additive); opened = true; }
        var enemies = Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(e => e.displayName == "Horhe").ToArray();
        if (enemies.Length == 0) { if (opened) EditorSceneManager.CloseScene(sc, true); return "Horhea ei löytynyt. " + string.Join(", ", rep); }

        var r = new List<string>();
        var idle = EnemySheet("horhe_idle", r); var talk = EnemySheet("horhe_idle_puhe", r); var walk = EnemySheet("horhe_kavely", r); var run = EnemySheet("horhe_juoksu", r);
        var punch = EnemySheet("horhe_suora", r); var kick = EnemySheet("horhe_potkut", r); var guard = EnemySheet("horhe_torjunta", r);
        var bar = EnemySheet("horhe_harkko", r); var slaps = EnemySheet("horhe_lapsy", r); var knee = EnemySheet("horhe_polvi", r); var grab = EnemySheet("horhe_nappaus", r); var upc = EnemySheet("horhe_alakoukku", r); var hurt = EnemySheet("horhe_osuma", r); var fall = EnemySheet("horhe_kaatuminen", r);
        var up = EnemySheet("horhe_ylosnousu", r);

        // harkon ajoitus ja lähtöpiste: Tools/HorheAssets/horhe_harkko_ajoitus.txt (rivit: ajat, irrotuskuva, lähtöpiste x y)
        float[] barTimes = null; int barRel = 15; Vector2 barOff = new Vector2(2.25f, 2.9f);
        string tf = "Tools/HorheAssets/horhe_harkko_ajoitus.txt";
        if (File.Exists(tf))
        {
            var l = File.ReadAllLines(tf);
            barTimes = l[0].Split(' ').Where(x => x.Length > 0).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            barRel = int.Parse(l[1].Trim());
            var o = l[2].Split(' '); barOff = new Vector2(float.Parse(o[0], CultureInfo.InvariantCulture), float.Parse(o[1], CultureInfo.InvariantCulture));
        }
        int kneeHit = 6; float[] grabTimes = null;
        string tf2 = "Tools/HorheAssets/horhe_polvi_heitto_ajoitus.txt";   // rivit: polven ajat, polven osumakuva, heiton ajat
        if (File.Exists(tf2))
        {
            var l = File.ReadAllLines(tf2);
            kneeHit = int.Parse(l[1].Trim());
            grabTimes = l[2].Split(' ').Where(x => x.Length > 0).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        }

        float[] upTimes = null; int upHit = 16;
        string tf3 = "Tools/HorheAssets/horhe_alakoukku_ajoitus.txt";   // rivit: ajat (isku + palautus, 32), osumakuva
        if (File.Exists(tf3))
        {
            var l = File.ReadAllLines(tf3);
            upTimes = l[0].Split(' ').Where(x => x.Length > 0).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            upHit = int.Parse(l[1].Trim());
        }

        foreach (var t in enemies)
        {
            Undo.RecordObject(t, "Horhen uudet kuvat");
            if (idle.Length >= 10) { t.idleSprites = idle; t.idleFrameTime = 0.09f; if (t.body != null) t.body.sprite = idle[0]; }   // väliaikainen (suu kiinni -kohta puhevideosta), perus-idle tulee vielä
            if (talk.Length >= 20) t.idleTalkSprites = talk;   // puhuva lepo repliikin ajan
            if (walk.Length >= 14) { t.walkSprites = walk; t.walkFrameTime = 0.08f; }
            if (run.Length >= 18) t.runSprites = run;
            if (punch.Length >= 21)
            {
                t.punchSprites = punch.Take(10).ToArray(); t.punchImpactFrame = 3;                 // suora (videon ruutu 43)
                t.punch2Sprites = punch.Skip(10).Take(11).ToArray(); t.punch2ImpactFrame = 4;      // takasuora (ruutu 54) vanhan takakoukun tilalle
            }
            // vanhoilla kuvilla olevat liikkeet pois, kunnes niille tulee videot (käyttäjä 10.12.: vanhoja kuvia ei voi käyttää uusien rinnalla)
            t.clinchSprites = new Sprite[0];      // ote ja turpaanveto
            // läpsykombo: uusi 24 kuvan sarja (etukäsi 6, takakäsi 16) toistetaan läpsypareina, liukuen eteen (Enemy.SlapFrame)
            if (slaps.Length >= 24) { t.slapSprites = slaps.Take(24).ToArray(); t.slapGlide = true; } else t.slapSprites = new Sprite[0];
            // polvipotku vasaran paikalle (osuma kuva 6, liukuu eteen; Enemy.Awake asettaa ajat) ja heitto (ajastettu sarja, Tools/HorheAssets/horhe_polvi_heitto_ajoitus.txt)
            if (knee.Length >= 12) { t.punch3Sprites = knee.Take(12).ToArray(); t.punch3ImpactFrame = kneeHit; } else t.punch3Sprites = new Sprite[0];
            if (upc.Length >= 32 && upTimes != null && upTimes.Length == 32) { t.uppercutSprites = upc.Take(32).ToArray(); t.uppercutTimes = upTimes; t.uppercutImpactFrame = upHit; t.uppercutCharged = false; }   // alakoukku, lennättää
            if (grab.Length >= 24 && grabTimes != null && grabTimes.Length == 24) { t.grabSprites = grab.Take(24).ToArray(); t.grabTimes = grabTimes; t.grabCatchFrame = 5; t.grabTurnFrame = 10; t.grabReleaseFrame = 16; }
            t.flipThrownSprites = new Sprite[0];  // heitettynä: lentää uusissa kaatumiskuvissa
            if (kick.Length >= 22) t.kickComboSprites = kick.Take(22).ToArray();      // vanha pyörähdyspotku siistittynä (Tools/HorheAssets/make_horhe_potkut_vanha.py)
            t.kickCombo2Sprites = new Sprite[0];   // videon potkukombo poistettu (käyttäjä 10.12.: päättyi aneemiseen nilkkapotkuun)
            if (guard.Length >= 9) t.blockSprites = new[] { guard[1], guard[3], guard[5], guard[7], guard[8], guard[8], guard[8], guard[8], guard[8], guard[8], guard[6], guard[4], guard[2], guard[0] };
            if (bar.Length >= 24 && barTimes != null && barTimes.Length == bar.Length) { t.barThrowSprites = bar; t.barThrowTimes = barTimes; t.barReleaseFrame = barRel; t.barSpawnOffset = barOff; }
            if (hurt.Length >= 6) { t.hurtSprites = hurt; }
            if (fall.Length >= 9) t.knockdownSprites = fall;
            if (up.Length >= 15) { t.getUpSprites = up; t.getUpTime = 1.4f; }
            EditorUtility.SetDirty(t);
            if (t.body != null) EditorUtility.SetDirty(t.body);
        }
        EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
        if (opened) EditorSceneManager.CloseScene(sc, true);
        return enemies.Length + " Horhea päivitetty. Leikattu: " + string.Join(", ", rep) + ". " + string.Join(", ", r) + ". Ajamatta pelissä.";
    }
}
