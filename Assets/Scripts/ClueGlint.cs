using UnityEngine;

/// <summary>Tuikkiva kimallus esineen kohdalla (esim. Chrissyn koru yöpöydällä): nelisakarainen tähti, joka sykkii ja pyörii hitaasti.
/// Piiloutuu, kun vihje <see cref="clueId"/> on otettu. Tähti piirretään koodissa, ei kuvatiedostoa.</summary>
public class ClueGlint : MonoBehaviour
{
    public string clueId;
    public float size = 0.45f, pulseSpeed = 2.6f;
    public Color color = new Color(1f, 0.97f, 0.8f, 1f);
    static Sprite star;
    SpriteRenderer sr;
    float phase;

    static Sprite MakeStar()
    {
        const int n = 48;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float arm1 = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 5f) * Mathf.Clamp01(1f - Mathf.Abs(v) * 9f);
                float arm2 = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 5f) * Mathf.Clamp01(1f - Mathf.Abs(u) * 9f);
                float glow = Mathf.Exp(-(u * u + v * v) * 22f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(arm1 + arm2 + glow)));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
    }

    void Awake()
    {
        if (star == null) star = MakeStar();
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = star; sr.sortingOrder = 5000;
        phase = Random.value * 6.28f;
    }

    void Update()
    {
        if (!string.IsNullOrEmpty(clueId) && Clues.Has(clueId)) { sr.enabled = false; return; }
        sr.enabled = true;
        float p = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed + phase);
        p = p * p;   // lyhyitä välähdyksiä
        transform.localScale = Vector3.one * size * (0.35f + 0.65f * p);
        transform.rotation = Quaternion.Euler(0f, 0f, Time.time * 18f);
        sr.color = new Color(color.r, color.g, color.b, 0.25f + 0.75f * p);
    }
}
