using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lavatanssijan tippaaminen: kun hero on tanssijan lähellä, [E] antaa tipin (rahaa pois) ja tanssijalta nousee sydän.
/// Lisätään automaattisesti tanssijoille nimen perusteella (Dancer.Awake -> DancerTip.TryAttach): S-Clubin lava, hotellin Mary,
/// Thaitownin klubin Liz ja Candi, Alppikylän yläkerran Mary ja Liz, El Loipparin lava, rantabaari ym.
/// Sydän: Resources/Ikonit/sydan.png, jos löytyy; muuten piirretään yksinkertainen paikkakuva.
/// </summary>
public class DancerTip : MonoBehaviour
{
    public const int TipAmount = 20;
    public float range = 1.6f;
    static readonly List<DancerTip> All = new List<DancerTip>();
    static readonly string[] NameParts = { "tanssija", "tanko", "yläkerran mary", "yläkerran liz", "klubin liz", "klubin candi", "mary ja tanko" };

    SpriteRenderer sr;
    Vector3 baseScale;
    float pulseUntil;
    bool near, noMoney;

    /// Kutsutaan Dancer.Awakesta.
    public static void TryAttach(GameObject go)
    {
        if (go.GetComponent<DancerTip>() != null) return;
        string n = go.name.ToLowerInvariant();
        foreach (var part in NameParts) if (n.Contains(part)) { go.AddComponent<DancerTip>(); return; }
    }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Awake() { sr = GetComponent<SpriteRenderer>(); baseScale = transform.localScale; }

    PlayerController Closest(out float dist)
    {
        PlayerController best = null; dist = 999f;
        foreach (var p in Players.All)
        {
            if (p == null || p.GameOver || p.Scripted) continue;
            // 10.12.: tippi vain lavan reunalta: hero lattian takareunassa (lavan edessä) ja tanssijan kohdalla, ei salin etuosasta
            if (p.transform.position.y < p.maxDepthY - 0.7f) continue;
            float d = Mathf.Abs(p.transform.position.x - transform.position.x);
            if (d < dist) { dist = d; best = p; }
        }
        return best;
    }

    void Update()
    {
        // pulssi tipin jälkeen
        transform.localScale = Time.time < pulseUntil ? baseScale * (1f + 0.07f * Mathf.Sin((pulseUntil - Time.time) / 0.25f * Mathf.PI)) : baseScale;
        near = false;
        if (sr == null || !sr.isVisible) return;
        var p = Closest(out float d);
        if (p == null || d > range) return;
        // vain lähin tanssija reagoi
        foreach (var o in All) if (o != this && o != null && o.sr != null && o.sr.isVisible && Mathf.Abs(p.transform.position.x - o.transform.position.x) < d) return;
        near = true;
        noMoney = p.money < TipAmount;
        if (CoopInput.Pick(p.playerIndex) && !noMoney)
        {
            p.money -= TipAmount;
            pulseUntil = Time.time + 0.25f;
            SpawnHeart();
            GameHUD.Popup("-" + TipAmount + " mk", p.transform.position + new Vector3(0f, 3.2f, 0f), new Color(1f, 0.85f, 0.3f));
        }
    }

    void SpawnHeart()
    {
        var b = sr.bounds;
        var go = new GameObject("Sydän");
        go.transform.position = new Vector3(b.center.x + Random.Range(-0.25f, 0.25f), b.max.y - 0.3f, 0f);
        var hsr = go.AddComponent<SpriteRenderer>();
        hsr.sprite = HeartSprite();
        hsr.sortingOrder = sr.sortingOrder + 50;
        go.AddComponent<RisingHeart>();
    }

    string promptText;
    GUIStyle style;
    void OnGUI()
    {
        if (!near) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(Screen.height * 0.032f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            style.normal.textColor = Color.white;
        }
        promptText = noMoney ? Loc.T("Ei tarpeeksi rahaa tippiin") : "[E]  " + Loc.T("Tippaa tanssijaa") + " (" + TipAmount + " mk)";
        float pw = Screen.height * 0.55f, ph = Screen.height * 0.065f;
        GUI.Box(new Rect((Screen.width - pw) * 0.5f, Screen.height * 0.82f, pw, ph), promptText, style);
    }

    // ---- sydän ----
    static Sprite heart;
    public static Sprite HeartSprite()
    {
        if (heart != null) return heart;
        var tex = Resources.Load<Texture2D>("Ikonit/sydan");
        if (tex != null) { tex.filterMode = FilterMode.Bilinear; heart = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width / 0.7f, 0, SpriteMeshType.FullRect); return heart; }
        // paikkakuva: pikselisydän 13 x 12
        string[] rows =
        {
            "..xxx...xxx..",
            ".xxxxx.xxxxx.",
            "xxxxxxxxxxxxx",
            "xxxxxxxxxxxxx",
            "xxxxxxxxxxxxx",
            ".xxxxxxxxxxx.",
            "..xxxxxxxxx..",
            "...xxxxxxx...",
            "....xxxxx....",
            ".....xxx.....",
            "......x......",
        };
        int w = 13, h = rows.Length;
        var t = new Texture2D(w + 2, h + 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var px = new Color32[(w + 2) * (h + 2)];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (rows[y][x] != 'x') continue;
                int tx = x + 1, ty = h - y;
                px[ty * (w + 2) + tx] = (x + y < 4 && y < 3 && x < 5 && x > 0) ? new Color32(255, 150, 175, 255) : new Color32(235, 40, 80, 255);
            }
        t.SetPixels32(px); t.Apply();
        heart = Sprite.Create(t, new Rect(0, 0, w + 2, h + 2), new Vector2(0.5f, 0.5f), 20f, 0, SpriteMeshType.FullRect);
        return heart;
    }

    class RisingHeart : MonoBehaviour
    {
        float t; SpriteRenderer r; float sway;
        void Start() { r = GetComponent<SpriteRenderer>(); sway = Random.Range(0f, 6f); transform.localScale = Vector3.one * 0.6f; }
        void Update()
        {
            t += Time.deltaTime;
            transform.position += new Vector3(Mathf.Sin(t * 5f + sway) * 0.4f * Time.deltaTime, 1.3f * Time.deltaTime, 0f);
            float s = Mathf.Lerp(0.6f, 1.1f, Mathf.Clamp01(t / 0.25f));
            transform.localScale = Vector3.one * s;
            var c = r.color; c.a = Mathf.Clamp01(1f - (t - 0.7f) / 0.5f); r.color = c;
            if (t > 1.2f) Destroy(gameObject);
        }
    }
}
