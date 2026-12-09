using System.Collections.Generic;
using UnityEngine;

/// <summary>Roskapöntön vihreä savu: ohut läpinäkyvä raita nousee pöntöstä niin kauan kuin se seisoo ehjänä (ei ole vielä auennut).
/// Piirretään koodilla (pehmeät ympyrät), ei kuvia.</summary>
[RequireComponent(typeof(Crate))]
public class TrashSmoke : MonoBehaviour
{
    class Puff { public Transform t; public SpriteRenderer sr; public float age, life, phase, size; }
    readonly List<Puff> puffs = new List<Puff>();
    readonly Stack<Puff> pool = new Stack<Puff>();
    static Sprite soft;
    Crate crate;
    float next;
    public Color color = new Color(0.45f, 0.95f, 0.35f, 1f);
    public float topOffset = 1.4f;   // pöntön yläreuna maailmassa

    static Sprite Soft()
    {
        if (soft != null) return soft;
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
        }
        tex.Apply();
        soft = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 32f);
        return soft;
    }

    void Awake() { crate = GetComponent<Crate>(); }

    void Update()
    {
        float dt = Time.deltaTime;
        if (crate != null && crate.SmokeActive && Time.time >= next)
        {
            next = Time.time + 0.14f;
            Emit();
        }
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i]; p.age += dt;
            float k = p.age / p.life;
            if (k >= 1f) { p.sr.enabled = false; pool.Push(p); puffs.RemoveAt(i); continue; }
            var pos = p.t.position;
            pos.y += (0.75f + 0.25f * k) * dt;
            pos.x += Mathf.Cos(p.age * 3.2f + p.phase) * 0.25f * dt;   // aaltoileva raita
            p.t.position = pos;
            p.t.localScale = Vector3.one * Mathf.Lerp(p.size, p.size * 2.2f, k);
            var c = color; c.a = 0.32f * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) ;
            p.sr.color = c;
        }
    }

    void Emit()
    {
        Puff p = pool.Count > 0 ? pool.Pop() : null;
        if (p == null)
        {
            var go = new GameObject("Savu");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Soft();
            p = new Puff { t = go.transform, sr = sr };
        }
        p.sr.enabled = true; p.sr.sortingOrder = crate.SortOrder + 3;
        p.age = 0f; p.life = Random.Range(1.6f, 2.1f); p.phase = Random.Range(0f, 6.28f); p.size = Random.Range(0.12f, 0.18f);
        p.t.position = transform.position + new Vector3(Random.Range(-0.08f, 0.08f), topOffset * crate.visualScale / 0.85f, 0f);
        puffs.Add(p);
    }

    void OnDestroy() { foreach (var p in puffs) if (p.t != null) Destroy(p.t.gameObject); foreach (var p in pool) if (p.t != null) Destroy(p.t.gameObject); }
}
