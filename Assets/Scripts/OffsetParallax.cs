using UnityEngine;

/// <summary>Taustakerros, joka seuraa kameraa osan (k) kameran liikkeestä keskikohdasta mitattuna: keskikohdassa siirto on 0, rajattu ±maxShift.
/// Käytetään Bricktownin avoimen tontin, katon ja takakujan taustoille (taivas k = 0,75, kaukokerros k = 0,35).</summary>
public class OffsetParallax : MonoBehaviour
{
    public float baseX;
    public float centerCamX;
    [Range(0f, 1f)] public float k = 0.5f;
    public float maxShift = 10f;
    void LateUpdate()
    {
        var c = Camera.main; if (c == null) return;
        float s = Mathf.Clamp((c.transform.position.x - centerCamX) * k, -maxShift, maxShift);
        var p = transform.position; p.x = baseX + s; transform.position = p;
    }
}
