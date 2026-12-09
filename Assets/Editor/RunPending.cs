using UnityEditor;
using UnityEngine;

/// <summary>
/// Yksi valikko kaikille odottaville päivityksille: Total Fist / ★ Aja odottavat valikot.
/// Claude päivittää alla olevan listan aina, kun jokin valikko pitää ajaa uudelleen; muuta ei tarvitse selata.
/// Komentorivi (Unityn ollessa kiinni): -executeMethod RunPending.RunBatch
/// </summary>
public static class RunPending
{
    [MenuItem("Total Fist/★ Aja odottavat valikot", false, 0)]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.Log("[Odottavat] Lopeta peli ensin."); return; }
        RunBatch();
        Debug.Log("[Odottavat] Valmis: kaikki odottavat valikot ajettu.");
    }

    public static void RunBatch()
    {
        // ODOTTAVAT (poista rivi, kun se on ajettu ja testattu; lisää uudet tähän):
        BeatEmUpSetup.RunKalapudasBatch();        // 440 Kalapudas (uudet 8 katukuvaa + 3 parallaksia, x 5000, syvyysraja)
        BeatEmUpSetup.RunSuiteCluesBatch();       // 442 sviitin koru ja takki (koru yöpöydälle)
        BeatEmUpSetup.RunRemoveTestPanBatch();    // 443 testipannu pois Thaitownista (jos vielä paikalla)
    }
}
