using UnityEngine;

/// <summary>
/// TILAPÄINEN testipaketti (vain editorissa): pelin alussa taskuun tulee kolme evästä, Bööni, rullalauta, soihtu, tulitikut, kaikki pomokyvyt ja Amazonin otsapanta.
/// Poista tämä tiedosto (ja sen .meta), kun ei enää tarvita. Valikosta Total Fist / Testipaketti voi kytkeä pois.
/// </summary>
#if UNITY_EDITOR
public class TestKit : MonoBehaviour
{
    const string Pref = "TF_TestKit", MinePref = "TF_TestKitMine", FlatPref = "TF_TestKitFlat", ScenePerkPref = "TF_TestKitScenePerks";

    [UnityEditor.MenuItem("Total Fist/Testipaketti: luurankokutsu ja härkä (lataa Viidakon ja Vegasin, ~20 s) päälle–pois")]
    static void ToggleScenePerks() { UnityEditor.EditorPrefs.SetBool(ScenePerkPref, !UnityEditor.EditorPrefs.GetBool(ScenePerkPref, false)); Debug.Log("[TestKit] luurankokutsu ja härkä pelin alussa " + (UnityEditor.EditorPrefs.GetBool(ScenePerkPref, false) ? "PÄÄLLÄ (latautuu hitaasti)" : "POIS (nopea käynnistys)")); }

    [UnityEditor.MenuItem("Total Fist/Testipaketti: aloita Roccon kämpältä päälle–pois")]
    static void ToggleFlat() { UnityEditor.EditorPrefs.SetBool(FlatPref, !UnityEditor.EditorPrefs.GetBool(FlatPref, true)); Debug.Log("[TestKit] aloitus Roccon kämpältä " + (UnityEditor.EditorPrefs.GetBool(FlatPref, true) ? "PÄÄLLÄ" : "POIS")); }

    [UnityEditor.MenuItem("Total Fist/Testipaketti: aloita Vankilasta päälle–pois")]
    static void ToggleMine() { UnityEditor.EditorPrefs.SetBool(MinePref, !UnityEditor.EditorPrefs.GetBool(MinePref, true)); Debug.Log("[TestKit] aloitus Vankilasta " + (UnityEditor.EditorPrefs.GetBool(MinePref, true) ? "PÄÄLLÄ" : "POIS")); }

    [UnityEditor.MenuItem("Total Fist/Testipaketti taskuun (eväät, Bööni, lauta, soihtu) päälle\u2013pois")]
    static void Toggle() { UnityEditor.EditorPrefs.SetBool(Pref, !UnityEditor.EditorPrefs.GetBool(Pref, true)); Debug.Log("[TestKit] " + (UnityEditor.EditorPrefs.GetBool(Pref, true) ? "PÄÄLLÄ" : "POIS")); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!UnityEditor.EditorPrefs.GetBool(Pref, true) || FindFirstObjectByType<TestKit>() != null) return;
        var go = new GameObject("TestKit"); DontDestroyOnLoad(go); go.AddComponent<TestKit>();
    }

    float until;
    void Start() { until = Time.unscaledTime + 1800f; }   // odottaa pelin alkua (otsikkovalikko voi olla auki pitkään; ennen 20 s riitti vain jos valitsi heti)

    void Update()
    {
        if (Time.unscaledTime > until) { Destroy(gameObject); return; }
        foreach (var p in Players.All)
        {
            if (p == null || !p.enabled) continue;
            p.pocketFood = "hotdog"; p.pocketFood2 = "lihis"; p.pocketFood3 = "pizza"; p.booniPocket = 1;
            if (!Clues.Has(PlayerController.ExtraPocketId)) Clues.Add(PlayerController.ExtraPocketId, "Lisätasku", "Violetin antama lisätasku.", null, false);
            if (!Clues.Has(ShopCounter.SkateboardId)) Clues.Add(ShopCounter.SkateboardId, ShopCounter.SkateboardName, "Rullalauta. Ota se inventaariosta jalkojen eteen.", null, false);
            if (!Clues.Has(CaveDarkness.TorchId)) Clues.Add(CaveDarkness.TorchId, CaveDarkness.TorchName, "Soihtu. Sytytä se inventaariosta pimeässä luolassa.", null, false);
            if (!Clues.Has(ShopCounter.MatchesClueId)) Clues.Add(ShopCounter.MatchesClueId, ShopCounter.MatchesName, "Tulitikut. Pidä poimintanappia pohjassa jerrygallonan vieressä.", null, false);
            Debug.Log("[TestKit] taskuun: hodari, lihis, pizza, Bööni, rullalauta, soihtu");
            var flat = UnityEditor.EditorPrefs.GetBool(FlatPref, true) ? Area.Find("Roccon kämppä") : null;
            if (flat != null && FindFirstObjectByType<GameStart>() == null)   // peli alkaa Roccon kämpän sisältä (nyrkkeilysäkki)
            {
                var gs0 = new GameObject("TestKit aloitus: Roccon kämppä").AddComponent<GameStart>();
                gs0.area = flat; gs0.position = PunchingBag.RoomStart(flat);
                Debug.Log("[TestKit] aloitus: Roccon kämppä");
            }
            else if (UnityEditor.EditorPrefs.GetBool(MinePref, true) && FindFirstObjectByType<GameStart>() == null)   // scenen oma Aloituskohta (aloitusvalikot 331/338/420/421) voittaa
            {
                var gs = new GameObject("TestKit aloitus: Vankila").AddComponent<GameStart>();   // peli alkaa Kuuasemalta
                gs.areaName = "Vankila"; gs.sceneName = "Vankila"; gs.position = new Vector2(85004f, -2.2f);   // vankilan sisäpiha, portin luona (valikko 353)
                Debug.Log("[TestKit] aloitus: Vankila");
            }
            StartCoroutine(GrantPerks()); enabled = false; return;   // kyvyt vaativat Viidakon ja Vegasin mallit: ladataan hetkeksi
        }
    }

    /// Kaikki pomokyvyt (härkä, luurankokutsu, pyörähdyspotku, lisäelämä) ja Amazonin otsapanta testiin.
    System.Collections.IEnumerator GrantPerks()
    {
        if (!Clues.Has(AmazonBrain.HeadbandId)) Clues.Add(AmazonBrain.HeadbandId, AmazonBrain.HeadbandName, "Amazon-otsapanta. Mene amatsonin viereen ja paina E, niin hän taistelee rinnallasi.", "Kirjeet/amazon_otsapanta", false);
        if (!Clues.Has(Clues.Belt)) Clues.WinBelt();
        if (!Clues.Has(CandiTraining.TrainedId)) Clues.Add(CandiTraining.TrainedId, "Candin treeniohjelma", "Candi antoi sinulle treeniohjelmansa. Stamina palautuu 10 % nopeammin.", "Kirjeet/candi_treeniohjelma", false);
        if (!Clues.Has(ShopCounter.TurboClueId)) Clues.Add(ShopCounter.TurboClueId, ShopCounter.TurboName, "Turbokengät. Juokseminen ei enää kuluta staminaa.", null, false);
        if (!Clues.Has("esine_Lumilauta")) Clues.Add("esine_Lumilauta", "Lumilauta", "Lumilauta. Gondoli vie nyt lumirinteelle.", null, false);
        if (!LaundryQuest.HasAmulet) LaundryQuest.GiveAmulet();
        if (!Clues.Has(ShopCounter.MatchesClueId)) Clues.Add(ShopCounter.MatchesClueId, ShopCounter.MatchesName, "Tulitikut.", null, false);
        if (!Clues.Has(ShopCounter.SkateboardId)) Clues.Add(ShopCounter.SkateboardId, ShopCounter.SkateboardName, "Rullalauta.", null, false);
        if (!Clues.Has(CaveDarkness.TorchId)) Clues.Add(CaveDarkness.TorchId, CaveDarkness.TorchName, "Soihtu.", null, false);
        var keyNames = new[] { "Pyöränavain", "Rexin lentolippu", "Avainkaapin avain" };
        for (int k = 0; k < InventoryView.KeyItemIds.Length; k++)
            if (!Clues.Has(InventoryView.KeyItemIds[k])) Clues.Add(InventoryView.KeyItemIds[k], keyNames[k], keyNames[k] + ".", null, false);
        if (!Clues.Has(HelviDance.NecklaceClue)) Clues.Add(HelviDance.NecklaceClue, "Kaulakoru", "Kaulakoru.", null, false);
        if (!UnityEditor.EditorPrefs.GetBool(ScenePerkPref, false))
        {
            BossPerks.GrantAll();   // ilman Viidakon ja Vegasin latausta (se vei ~20 s joka pelin alussa): liput, elämälisät ja potkutaso tulevat, luurankokutsu ja härkä eivät
            Debug.Log("[TestKit] kyvyt ilman luurankokutsua ja härkää (nopea käynnistys); kytke ne valikosta Total Fist / Testipaketti: luurankokutsu ja härkä");
            Destroy(gameObject); yield break;
        }
        foreach (var sn in new[] { "Viidakko", "Vegas" })
        {
            bool had = UnityEngine.SceneManagement.SceneManager.GetSceneByName(sn).isLoaded;
            if (!had) { var l = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sn, UnityEngine.SceneManagement.LoadSceneMode.Additive); if (l != null) while (!l.isDone) yield return null; }
            BossPerks.GrantAll();
            if (!had) { var u = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(sn); if (u != null) while (!u.isDone) yield return null; }
        }
        yield return Resources.UnloadUnusedAssets();   // ladatut Viidakko/Vegas jättivät ~4 GB kuvamuistia
        Debug.Log("[TestKit] kyvyt: luurankokutsu " + BossPerks.HasSkeletonCall + ", härkä " + BossPerks.HasBull);
        Destroy(gameObject);
    }
}
#endif
