using UnityEngine;

/// Baarin musiikin tila: kappale soi yläbaarissa kovempana ja vaimenee sekä saa enemmän kaikua baarin laitoja kohti (lavan luona kovimmillaan).
/// Terassilla ja vessoissa se kuuluu seinän läpi: selvästi hiljaisempana, kaikuisana ja yläpäästä vaimennettuna.
/// Kappale on alueen musiikki (Area.music), joten se jatkuu katkeamatta baarin, terassin ja vessojen välillä.
/// </summary>
public class BarAmbience : MonoBehaviour
{
    [Tooltip("Lavan keskikohta (x).")] public float stageX = 9054f;
    [Tooltip("Etäisyys lavasta, jonka sisällä äänenvoimakkuus on täysi.")] public float nearRadius = 14f;
    [Tooltip("Voimakkuus lavan luona (1 = kappaleen oma taso; yli 1 = kovempi, koska baari ja heavy).")] public float gainStage = 1.35f;
    [Tooltip("Voimakkuus baarin kaukaisimmassa päässä.")] public float gainFar = 0.75f;
    [Tooltip("Kuinka lähellä seinää (x) kaiku ja vaimennus kasvavat vielä.")] public float wallZone = 9f;
    public float gainTerrace = 0.2f, gainWc = 0.4f;
    public float lowpassTerrace = 1600f, lowpassWc = 3200f;
    public float reverbStage = 0.22f, reverbFar = 0.5f, reverbWall = 0.8f, reverbTerrace = 0.95f, reverbWc = 0.7f;

    float gain = 1f, reverb, lowpass = 22000f;
    bool active;

    static float HeroX()
    {
        foreach (var p in Players.All) if (p != null) return p.transform.position.x;
        return 0f;
    }

    void Update()
    {
        var a = Area.Current;
        string n = a != null ? a.areaName : null;
        bool bar = n == "Kalapudas yläbaari", wc = n != null && n.StartsWith("Kalapudas") && n.Contains("vessa"), terr = n == "Kalapudas terassi";
        if (!bar && !wc && !terr)
        {
            if (active) { MusicPlayer.SetAreaFx(0f, 22000f); gain = 1f; reverb = 0f; lowpass = 22000f; active = false; }
            return;
        }
        active = true;
        float tg, tr, tl = 22000f;
        if (bar)
        {
            float x = HeroX();
            float far = Mathf.Max(0.01f, Mathf.Max(stageX - a.walkMinX, a.walkMaxX - stageX) - nearRadius);
            float e = Mathf.Clamp01((Mathf.Abs(x - stageX) - nearRadius) / far);
            float w = Mathf.Clamp01(1f - Mathf.Min(x - a.walkMinX, a.walkMaxX - x) / Mathf.Max(0.1f, wallZone));   // 1 = ihan seinässä
            tg = Mathf.Lerp(gainStage, gainFar, e) * (1f - 0.12f * w);
            tr = Mathf.Lerp(reverbStage, reverbFar, e); tr = Mathf.Lerp(tr, reverbWall, w);
        }
        else if (terr) { tg = gainTerrace; tr = reverbTerrace; tl = lowpassTerrace; }
        else { tg = gainWc; tr = reverbWc; tl = lowpassWc; }
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.2f);   // pehmeä siirtymä (ovet ja reunat)
        gain = Mathf.Lerp(gain, tg, k); reverb = Mathf.Lerp(reverb, tr, k);
        lowpass = Mathf.Exp(Mathf.Lerp(Mathf.Log(lowpass), Mathf.Log(tl), k));
        MusicPlayer.SetAreaGain(gain);
        MusicPlayer.SetAreaFx(reverb, lowpass > 20000f ? 22000f : lowpass);
    }
}
