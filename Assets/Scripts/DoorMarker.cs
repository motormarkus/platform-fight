using UnityEngine;

/// <summary>
/// Keltainen nuoli oven yläpuolella (hypähtelee), kun showClue on olemassa eikä hideClue vielä.
/// Vegasin motelli: huoneen 203 ovi, kun piha on tyhjä, kunnes kassakaapin avain on saatu (lisätään valikossa 436).
/// </summary>
public class DoorMarker : MonoBehaviour
{
    public string showClue, hideClue;
    public float height = 4.4f;
    SpriteRenderer sr;
    static Sprite arrow;

    static Sprite Arrow()
    {
        if (arrow != null) return arrow;
        const int W = 48, H = 56;
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                bool head = y < 26 && Mathf.Abs(x - W / 2f + 0.5f) < y * 0.9f + 1f;      // kärki alhaalla (y=0 on alareuna)
                bool shaft = y >= 26 && Mathf.Abs(x - W / 2f + 0.5f) < 8f;
                bool edge = false;
                if (head || shaft) edge = y < 3 || Mathf.Abs(x - W / 2f + 0.5f) > (head ? y * 0.9f - 2f : 6f);
                if (head || shaft) px[y * W + x] = edge ? new Color32(120, 70, 0, 255) : new Color32(255, 215, 40, 255);
            }
        t.SetPixels32(px); t.Apply();
        arrow = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 40f, 0, SpriteMeshType.FullRect);
        return arrow;
    }

    void Awake()
    {
        var go = new GameObject("Merkki"); go.transform.SetParent(transform, false);
        sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Arrow(); sr.sortingOrder = 30000;
        sr.enabled = false;
    }

    void Update()
    {
        bool on = (string.IsNullOrEmpty(showClue) || Clues.Has(showClue)) && (string.IsNullOrEmpty(hideClue) || !Clues.Has(hideClue));
        if (sr.enabled != on) sr.enabled = on;
        if (on) sr.transform.localPosition = new Vector3(0f, height + Mathf.Abs(Mathf.Sin(Time.time * 3.2f)) * 0.35f, 0f);
    }
}
