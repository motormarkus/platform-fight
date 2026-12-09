using System.Collections;
using UnityEngine;

/// <summary>
/// Lataa isot Resources-kuvat (karttapallo, pokeripöytä) taustalla pian pelin alun jälkeen, jotta ne eivät
/// pysäytä peliä kun pelaaja avaa kartan tai pokerin. Kuvat pidetään muistissa viittauksella.
/// </summary>
public class AssetWarmup : MonoBehaviour
{
    static readonly string[] Paths = { "Kartta/maailma_5400", "Poker/Artwork/TableScene" };
    static Texture2D[] held;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (held != null) return;
        held = new Texture2D[Paths.Length];
        var go = new GameObject("Kuvien esilataus");
        DontDestroyOnLoad(go);
        go.AddComponent<AssetWarmup>();
    }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(6f);   // vasta kun peli on käynnissä (ei estä scenen latausta)
        for (int i = 0; i < Paths.Length; i++)
        {
            var rq = Resources.LoadAsync<Texture2D>(Paths[i]);
            yield return rq;
            held[i] = rq.asset as Texture2D;
            yield return new WaitForSecondsRealtime(2f);   // yksi kuva kerrallaan, ettei tule piikkiä
        }
        Destroy(gameObject);
    }
}
