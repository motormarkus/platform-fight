using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nyrkkeilysäkki (Roccon kämppä): roikkuu katosta ja heiluu, kun herolta tulee isku. Ei vahingoitu, vain treenattavaksi.
/// Kuva: Resources/Rocco/sakki_sheet.png (1536 x 1024, 3 x 2 ruutua à 512 px; rengas joka ruudussa kohdassa x 256, y 25):
/// 0 lepo, 1/3/5 painuma vasemmalla (isku), 4 heilahdus. PlayerController kutsuu Hit() säkin kohdalla.
/// </summary>
public class PunchingBag : MonoBehaviour
{
    public static readonly List<PunchingBag> All = new List<PunchingBag>();
    [Tooltip("Iskun vaakaetäisyys säkin keskeltä, jonka sisällä isku osuu (yks).")]
    public float halfWidth = 0.6f;
    [Tooltip("Ripustuskohdan (renkaan) korkeus lattiasta (yks).")]
    public float hangHeight = 3.97f;
    [Tooltip("Telineen kuvan mittakaava (px / yks).")]
    public float standPixelsPerUnit = 250f;
    public float pixelsPerUnit = 131f;
    [Tooltip("Säkin renkaan nosto koukun sisään (yks).")]
    public float ringLift = 0.14f;

    Transform pivot;
    SpriteRenderer sr, standSr;
    Sprite[] frames;
    float angle, vel;        // aste, aste/s
    public int hits;
    float dentUntil; int dentFrame; bool dentFlip;

    /// Säkki ilmestyy Roccon kämppään itsestään (ei tarvitse käsin sceneen): paikka lasketaan kämpän alueen rajoista.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) => AutoPlace();   // myös game overin / jatkon jälkeen (scene ladataan uudelleen)
        AutoPlace();
    }

    static void AutoPlace()
    {
        var area = Area.Find("Roccon kämppä");
        if (area == null || FindFirstObjectByType<PunchingBag>() != null) return;
        float pxPerUnit = (4000f - 220f) / Mathf.Max(0.01f, area.walkMaxX - area.walkMinX);   // kämpän kuvan px / yks (walkMin = px 110, walkMax = px 3890)
        var go = new GameObject("Nyrkkeilysäkki");
        go.transform.position = new Vector3(area.walkMinX + (1550f - 110f) / pxPerUnit, Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.4f), 0f);
        go.AddComponent<PunchingBag>();
    }

    /// Kämpän alue, jos se on ladattu (TestKit aloittaa täältä).
    public static Vector2 RoomStart(Area area)
    {
        float pxPerUnit = (4000f - 220f) / Mathf.Max(0.01f, area.walkMaxX - area.walkMinX);
        return new Vector2(area.walkMinX + (1800f - 110f) / pxPerUnit, Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.4f));
    }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Awake()
    {
        var tex = Resources.Load<Texture2D>("Rocco/sakki_sheet");
        if (tex != null)
        {
            tex.filterMode = FilterMode.Bilinear;
            frames = new Sprite[6];
            for (int i = 0; i < 6; i++)
                frames[i] = Sprite.Create(tex, new Rect((i % 3) * 512, tex.height - (i / 3 + 1) * 512, 512, 512), new Vector2(0.5f, (512f - 25f) / 512f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
        // teline (kuva sakki_teline.png, 1254 x 1254): koukun kohta (896, 232) on ripustuspiste
        var stex = Resources.Load<Texture2D>("Rocco/sakki_teline");
        if (stex != null)
        {
            var sg = new GameObject("Teline"); sg.transform.SetParent(transform, false);
            sg.transform.localPosition = new Vector3(0f, hangHeight, 0f);
            standSr = sg.AddComponent<SpriteRenderer>();
            standSr.sprite = Sprite.Create(stex, new Rect(0, 0, stex.width, stex.height), new Vector2(896f / 1254f, 1f - 232f / 1254f), standPixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        pivot = new GameObject("Heilunta").transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = new Vector3(0f, hangHeight + ringLift, 0f);   // rengas koukun sisään
        sr = pivot.gameObject.AddComponent<SpriteRenderer>();
        if (frames != null) sr.sprite = frames[0];
    }

    void LateUpdate()
    {
        int order = Mathf.RoundToInt(-transform.position.y * 100f);
        sr.sortingOrder = order + 2;
        if (standSr != null) standSr.sortingOrder = order + 1;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.033f);
        vel += (-60f * angle - 2.4f * vel) * dt;   // heiluri: jousi + vaimennus
        angle += vel * dt;
        pivot.localRotation = Quaternion.Euler(0f, 0f, angle);
        if (frames == null) return;
        if (Time.time < dentUntil) { sr.sprite = frames[dentFrame]; sr.flipX = dentFlip; }
        else { sr.sprite = frames[0]; sr.flipX = false; }
    }

    /// side: +1 = isku tulee vasemmalta (säkki lentää oikealle), -1 = oikealta.
    public bool Hit(float side, int damage, bool heavy)
    {
        float push = 55f + damage * 4f + (heavy ? 50f : 0f);
        vel += Mathf.Sign(side) * push;   // positiivinen kulma: alapää liikkuu oikealle
        vel = Mathf.Clamp(vel, -200f, 200f);
        hits++;
        dentFrame = new[] { 1, 3, 5 }[Random.Range(0, 3)];
        dentFlip = side < 0f;             // painuma kuvassa vasemmalla: oikealta tulevassa iskussa peilataan
        dentUntil = Time.time + 0.14f;
        return true;
    }
}
