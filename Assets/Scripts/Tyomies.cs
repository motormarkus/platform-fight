using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Työmaaukko: kävelee kaduilla (Bricktown "Katu", Slidahon "Aavikkokatu", Vegasin katu), ei taistele eikä ole lyötävissä.
/// Kun hero tulee lähelle, hän pysähtyy, kääntyy heroon päin ja sanoo repliikin (suu liikkuu: puhekuvat toistetaan eteen ja takaisin niin pitkään kuin ääni kestää),
/// teksti näkyy päänsä päällä. Jatkaa sitten matkaa. Ilmestyy itsestään (ei tarvitse sceneen): RuntimeInitializeOnLoad + sceneLoaded.
/// Kuvat: Resources/Tyomies/tyomies_kavely|puhe|idle.png (4 saraketta, solu 768 x 896, jalat 16 px ylhäällä, ankkuri x 384; Tools/WorkerAssets/make_tyomies_sheets.py), äänet puhe_*.mp3.
/// </summary>
public class Tyomies : MonoBehaviour
{
    static readonly string[] AreaNames = { "Katu", "Aavikkokatu", "Vegasin katu" };
    // gain: äänet ovat hiljaisia (-19…-23 dBFS, muiden puheet -14): vahvistus mitattu Tools/AudioLevels/measure_audio.py:llä, rajattu huipun mukaan (ei särö)
    static readonly (string clip, string fi, float gain)[] Lines =
    {
        ("Tyomies/puhe_verot", "Nää sekopäät ryöstelee ja riehuu täällä ihan vapaasti. Minkä takia täsä vielä verojakin maksetaan.", 1.64f),
        ("Tyomies/puhe_tyomaa", "On tämä saatana työmaa.", 2.05f),
        ("Tyomies/puhe_perjantai", "Vittu onneksi on perjantai, lähen samperiin bisselle.", 2.1f),
        ("Tyomies/puhe_komssii", "Se o vähä komssii komssaa tää homma nyt.", 2.05f),
    };

    public Area area;
    public float speed = 1.8f, talkRange = 3.2f, walkFrameTime = 0.035f, talkFrameTime = 0.07f, cooldown = 14f;
    float laneMin, laneMax, nextTalkAt, talkEnd, idleUntil, t;
    public float sidewalkLift;   // jalkakäytävällä kuva nousee korokkeelle (kuten sankarilla)
    double px, targetPx;   // tarkka x: Vegasin ja Aavikon x on yli 70000, jolloin float ei erota pientä askelta
    int lineIndex, talkLine = -1;
    bool walking, faceRight = true, placed;
    SpriteRenderer sr, shadow;
    Sprite[] walk, talk, idle;
    AudioSource audioSrc;
    PlayerController hero;
    GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) => AutoPlace();
        AutoPlace();
    }

    static void AutoPlace()
    {
        var existing = FindObjectsByType<Tyomies>(FindObjectsSortMode.None);
        foreach (var name in AreaNames)
        {
            var area = Area.Find(name);
            if (area == null) continue;
            bool has = false;
            foreach (var e in existing) if (e != null && e.area == area) has = true;
            if (has) continue;
            var go = new GameObject("Työmaaukko (" + name + ")");
            var tm = go.AddComponent<Tyomies>(); tm.area = area;
            // kadulla ei yleensä ole kävelyrajoja (walkMinX/MaxX = 0): silloin käytetään kameran rajoja kuten Area.Spans
            float lo = area.walkMinX, hi = area.walkMaxX;
            if (!(hi > lo)) { lo = area.camMinX - 20f; hi = area.camMaxX + 20f; }
            float w = hi - lo;
            tm.laneMin = lo + w * 0.1f; tm.laneMax = hi - w * 0.1f;
            float yy = Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.55f);
            if (area.useSidewalk && area.curbDepthY < area.maxDepthY) { yy = Mathf.Lerp(area.curbDepthY, area.maxDepthY, 0.6f); tm.sidewalkLift = area.sidewalkHeight; }   // kävelee ylhäällä jalkakäytävällä
            go.transform.position = new Vector3(Mathf.Lerp(tm.laneMin, tm.laneMax, 0.4f), yy, 0f);
        }
    }

    static Sprite[] Slice(string res, int count)
    {
        var tex = Resources.Load<Texture2D>(res);
        if (tex == null) return null;
        tex.filterMode = FilterMode.Bilinear;
        const int cw = 768, ch = 896, cols = 4;
        var a = new Sprite[count];
        for (int i = 0; i < count; i++)
            a[i] = Sprite.Create(tex, new Rect((i % cols) * cw, tex.height - (i / cols + 1) * ch, cw, ch), new Vector2(0.5f, 16f / ch), 200f, 0, SpriteMeshType.FullRect);
        return a;
    }

    /// Lataa kuvasarjan taustalla (Resources.LoadAsync) ja leikkaa ruudut: ei pysäytä pääsäiettä kuten Resources.Load.
    static System.Collections.IEnumerator SliceAsync(string res, int count, System.Action<Sprite[]> done)
    {
        var rq = Resources.LoadAsync<Texture2D>(res);
        yield return rq;
        var tex = rq.asset as Texture2D;
        if (tex == null) { done(null); yield break; }
        tex.filterMode = FilterMode.Bilinear;
        const int cw = 768, ch = 896, cols = 4;
        var a = new Sprite[count];
        for (int i = 0; i < count; i++)
            a[i] = Sprite.Create(tex, new Rect((i % cols) * cw, tex.height - (i / cols + 1) * ch, cw, ch), new Vector2(0.5f, 16f / ch), 200f, 0, SpriteMeshType.FullRect);
        done(a);
    }

    System.Collections.IEnumerator LoadSheets()
    {
        yield return new WaitForSecondsRealtime(1.5f);   // ei estä sceneen latausta Editorissa
        yield return SliceAsync("Tyomies/tyomies_idle", 1, r => { idle = r; if (r != null && sr != null && sr.sprite == null) sr.sprite = r[0]; });
        yield return SliceAsync("Tyomies/tyomies_kavely", 31, r => walk = r);
        yield return SliceAsync("Tyomies/tyomies_puhe", 46, r => talk = r);
    }

    void Awake()
    {
        StartCoroutine(LoadSheets());
        var body = new GameObject("Kuva"); body.transform.SetParent(transform, false);
        sr = body.AddComponent<SpriteRenderer>();
        // kuvat latautuvat taustalla (LoadSheets): jättikuvat (satoja Mt) eivät pysäytä pelin alkua
        var sh = new GameObject("Varjo"); sh.transform.SetParent(transform, false);
        shadow = sh.AddComponent<SpriteRenderer>(); shadow.sprite = PlayerController.CreateShadowSprite(); sh.transform.localScale = new Vector3(2.2f, 1.6f, 1f);
        audioSrc = gameObject.AddComponent<AudioSource>(); audioSrc.spatialBlend = 0f; audioSrc.playOnAwake = false;
        lineIndex = Random.Range(0, Lines.Length);
        idleUntil = 0f;
        nextTalkAt = Time.time + 4f;
    }

    void Update()
    {
        if (area != null && Area.Current != area) { sr.enabled = shadow.enabled = false; return; }
        sr.enabled = shadow.enabled = true;
        t += Time.deltaTime;
        Vector3 p = transform.position;
        hero = Players.Nearest(p);
        if (!placed && hero != null)   // ensimmäisellä kerralla kadulle tullessa hän on heti heron lähellä (testaus)
        {
            placed = true;
            p.x = Mathf.Clamp(hero.transform.position.x + 7f, laneMin, laneMax);
            if (Mathf.Abs(p.x - hero.transform.position.x) < 4f) p.x = Mathf.Clamp(hero.transform.position.x - 7f, laneMin, laneMax);
            transform.position = p; px = p.x;
        }
        bool heroNear = hero != null && !hero.GameOver && Mathf.Abs(hero.transform.position.x - p.x) <= talkRange && Mathf.Abs(hero.transform.position.y - p.y) <= 1.8f;

        if (talkLine >= 0)
        {
            // puhuu: suu liikkuu (eteen–taakse -silmukka), kunnes ääni loppuu
            if (hero != null) faceRight = hero.transform.position.x >= p.x;
            if (talk != null && talk.Length > 0) sr.sprite = talk[(int)(t / talkFrameTime) % talk.Length];
            if (Time.time >= talkEnd) { talkLine = -1; nextTalkAt = Time.time + cooldown; walking = false; t = 0f; idleUntil = 0f; }
        }
        else if (heroNear && Time.time >= nextTalkAt && !PokerService.BlocksCombat) StartTalk();
        else if (walking)
        {
            if (walk != null && walk.Length > 0) sr.sprite = walk[(int)(t / walkFrameTime) % walk.Length];
            double diff = targetPx - px, step = speed * (double)Time.deltaTime;
            faceRight = diff > 0.0;
            px = System.Math.Abs(diff) <= step ? targetPx : px + System.Math.Sign(diff) * step;
            p.x = (float)px;
            if (System.Math.Abs(targetPx - px) < 0.05) PickTarget(p.x);   // jatkaa heti: ei pysähtele kesken kävelyn
        }
        else
        {
            if (idle != null && idle.Length > 0) sr.sprite = idle[0];
            if (t >= idleUntil) PickTarget(p.x);
        }
        transform.position = p;
        sr.transform.localPosition = shadow.transform.localPosition = new Vector3(0f, sidewalkLift, 0f);
        sr.flipX = !faceRight;   // kuvat katsovat oikealle
        int order = Mathf.RoundToInt(-p.y * 100f);
        sr.sortingOrder = order; shadow.sortingOrder = order - 1;
    }

    /// Seuraava kohde samaan suuntaan; kadun päässä käännytään takaisin.
    void PickTarget(float x)
    {
        float d = Random.Range(8f, 18f); bool right = faceRight;
        if (x + (right ? d : -d) > laneMax || x + (right ? d : -d) < laneMin) right = !right;
        targetPx = Mathf.Clamp(x + (right ? d : -d), laneMin, laneMax); px = x;
        walking = true; t = 0f;
    }

    void StartTalk()
    {
        talkLine = lineIndex; lineIndex = (lineIndex + 1) % Lines.Length;
        t = 0f; walking = false;
        var clip = Resources.Load<AudioClip>(Lines[talkLine].clip);
        float len = clip != null ? clip.length : 3f;
        if (clip != null) audioSrc.PlayOneShot(clip, Lines[talkLine].gain);   // ei Enemy-komponenttia: oma vahvistus
        talkEnd = Time.time + len + 0.4f;
    }

    void OnGUI()
    {
        if (talkLine < 0 || Camera.main == null || sr == null || !sr.enabled) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(Screen.height * 0.03f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            style.normal.textColor = Color.white;
        }
        float w = Screen.width * 0.6f, h = Screen.height * 0.1f;   // tekstitys alareunaan
        GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.88f - h * 0.5f, w, h), Loc.T(Lines[talkLine].fi), style);
    }
}
