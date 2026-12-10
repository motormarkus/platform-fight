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
        // (440 Kalapudas, 442 sviitin vihjeet ja 443 testipannu ajettu 9.12.2026)
        KalapudasFix444.RunPendingStep();         // Kalapudas: baarien Sohvit 1,25 (kuvan alareuna tiskissä) + tarkistuskuvat output/baari_koko_0..2.png
        UccoCafeFix.RunPendingStep();             // Uccopulcon kahvila: piirakat pois, pöydät+tuolit 0,8, Sohvi 1,3 + kuva output/ucco_kahvila.png
        BeatEmUpSetup.HorheNewArtStep();          // Horhen uudet kuvat (10.12.): idle, kävely, juoksu, suora, potkut, torjunta, harkko, osuma, kaatuminen, ylösnousu
    }
}
