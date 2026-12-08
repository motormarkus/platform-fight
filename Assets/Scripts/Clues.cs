using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tarinan vihjeet (tapauskansio): kirjeet, viestit ja muut löydöt. Lista säilyy pelikerran ajan (ei tallennusta) ja nollataan, kun peli aloitetaan alusta.
/// </summary>
public static class Clues
{
    public class Clue { public string id, title, text; public string art; }   // art = kuva (Resources-polku), esim. kirjeen kuva

    public static readonly List<Clue> All = new List<Clue>();
    /// Viimeksi lisätty vihje ja sen aika (HUD näyttää ilmoituksen hetken).
    public static Clue Latest { get; private set; }
    public static float LatestTime { get; private set; } = -99f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Clear(); }

    public static void Clear() { All.Clear(); Latest = null; LatestTime = -99f; }

    public static bool Remove(string id) { int i = IndexOf(id); if (i < 0) return false; All.RemoveAt(i); return true; }
    public static bool Has(string id) => All.Exists(c => c.id == id);

    public static int IndexOf(string id) => All.FindIndex(c => c.id == id);

    /// Tarinalukot (pyörän avain, laivalippu). Editorissa voi kytkeä pois testausta varten (valikko 229).
    public static bool GatesOn
    {
        get
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool("TotalFist.StoryGates", true);
#else
            return true;
#endif
        }
    }
    /// Lukko auki: lukot pois päältä tai vihje löytynyt.
    public static bool Open(string id) => string.IsNullOrEmpty(id) || !GatesOn || Has(id);

    public const string Belt = "mestaruusvyo";
    /// Mestaruusvyö: vihujen lentomatka (sivusuunta) pitenee 50 %.
    public static float LaunchMul => Has(Belt) ? 1.5f : 1f;
    public static void WinBelt() { Add(Belt, "Mestaruusvyö", "Voitit Marcuksen kehässä. Vyö antaa lyönneillesi lisää voimaa: viholliset lentävät 50 % pidemmälle."); }

    public const string BikeKey = "avain_pyora", ShipTicket = "lippu_laiva", PlaneTicket = "lippu_lentokone", ClubInvite = "kutsu_klubi", JungleTicket = "lippu_viidakko", WallTicket = "lippu_muuri", GlobePass = "lippu_maailma", PrisonPass = "pääsy_vankila";   // PrisonPass: Timpan antama pääsy rekkamiehen kyytiin vankilaan   // GlobePass: Rexin lentolippu rantabaarissa -> maailmanpallo (F8) auki

    /// Pomo kaatui: antaa tarinaesineen. Metsuri -> moottoripyörän avaimet, Horhe -> laivalippu, Joulupukki -> viidakkolippu, Timppa -> muurin lippu.
    public static void BossDown(string boss)
    {
        if (boss == "Metsuri") Add(BikeKey, "Moottoripyörän avaimet", "Metsurin taskusta löytyi moottoripyörän avaimet. Nyt pääset ajamaan.");
        else if (boss == "Horhe") Add(ShipTicket, "Laivalippu", "Horhen taskusta löytyi lippu laivaan. Satamassa se avaa tien laivalle.");
        else if (boss == "Kenraali") Add("Pomohuone 1: avain", "Linnakkeen katon hissi", "Kenraali kaatui. Pomohuoneen oikea ovi aukeaa: hissi vie katolle.", null, false);
        else if (boss == "Joulupukki") Add(JungleTicket, "Eldoraaton lippu", "Joulupukin säkistä löytyi lentolippu Eldoraatoon. Korvatunturin kiitotiellä kone vie sinne.");
        else if (boss == "Timppa") Add(PrisonPass, "Pääsy vankilaan", "Timpan taskusta löytyi lappu: rekkamies ottaa kyytiin vankilaan. Rekka odottaa työmaan pysäkillä.");   // Muurin lippu tulee vasta Rexiltä (GlobePass) tarinan lopussa
        else if (boss == "Warden") { Add("Vankila: hissin avain", "Hissin avain", "Wardenin taskusta löytyi henkilökunnan hissin avain. Hissi vie katolle."); }   // Rexin lentolippu (GlobePass) annetaan vankilan katolla ennen kopteriin menoa (valikko 372: ClueSpot); Muurin lippu (WallTicket) avautuu Vegasin jälkeen (päätös tekemättä)
        else if (boss == "Yakuza-pomo" || boss == "Don Kurinai") Add(PlaneTicket, "Lentolippu", "Don Kurinain taskusta löytyi lentolippu. Lentokentän kiitotiellä se avaa oven koneeseen.");
    }

    /// Lisää vihjeen, jos sitä ei vielä ole. Palauttaa true, jos se oli uusi.
    public static bool Add(string id, string title, string text, string art = null, bool notify = true)
    {
        if (string.IsNullOrEmpty(id) || Has(id)) return false;
        var c = new Clue { id = id, title = title, text = text, art = art };
        All.Add(c);
        if (notify) { Latest = c; LatestTime = Time.unscaledTime; }
        return true;
    }
}
