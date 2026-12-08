using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Katujen nainen (violetti toppi, farkut): kävelee jalkakäytävällä (Bricktown "Katu", Slidahon "Aavikkokatu", Vegasin katu), ei taistele eikä ole lyötävissä.
/// Kun hero tulee lähelle, hän pysähtyy ja sanoo jotain. Välillä hän kysyy "Mul on uudet ripset, eiks oo kauniit?": valinta 1 "Kyllä" -> "Voi kiitos, hihihi",
/// valinta 2 "No ei ees huomaa" -> "Haista paska sitten" ja hän ei puhu enää 5 minuuttiin. Puheen jälkeen hän lähtee liikkeelle (alku-kuvat: ei katso kameraan).
/// Kuvat: Resources/Nainen/nainen_kavely|puhe|alku|idle.png (4 saraketta, solu 768 x 896; Tools/WorkerAssets/make_nainen_sheets.py), äänet nainen_*.mp3.
/// Ilmestyy itsestään (RuntimeInitializeOnLoad + sceneLoaded) kuten Tyomies.
/// </summary>
public class Nainen : MonoBehaviour
{
    static readonly string[] AreaNames = { "Katu", "Aavikkokatu", "Vegasin katu" };
    // gain: äänten vahvistus mitattu Tools/AudioLevels/measure_audio.py:llä (tavoite -14 dBFS, huipun mukaan rajattu)
    struct Line { public string clip, fi; public float gain; public Line(string c, string f, float g) { clip = c; fi = f; gain = g; } }
    static readonly Line AskLine = new Line("Nainen/nainen_ripset", "Mul on uudet ripset, eiks oo kauniit?", 0.87f);
    static readonly Line ThanksLine = new Line("Nainen/nainen_kiitos", "Voi kiitos, hihihi.", 1.3f);
    static readonly Line RudeLine = new Line("Nainen/nainen_haista", "Haista paska sitten.", 1.38f);
    static readonly Line[] ChatLines =
    {
        new Line("Nainen/nainen_positiivisena", "Pysytään positiivisena.", 1.12f),
        new Line("Nainen/nainen_looking", "Looking good.", 1.16f),
        new Line("Nainen/nainen_moi", "Täytyy mennä... moi!", 1.06f),
        new Line("Nainen/nainen_kiire", "Kauhee kiire himaan.", 1.18f),
    };
    const string ChoiceYes = "Kyllä", ChoiceNo = "No ei ees huomaa";

    enum St { Walk, Start, Say, Choose, Reply }
    public Area area;
    public float speed = 1.7f, talkRange = 3.2f, walkFrameTime = 0.035f, talkFrameTime = 0.07f, startFrameTime = 0.09f, cooldown = 12f, silenceAfterRude = 300f, askChance = 0.4f;
    public float sidewalkLift;
    float laneMin, laneMax, nextTalkAt, silentUntil, stEnd, t, chooseTimeout;
    double px, targetPx;
    St st = St.Walk;
    bool faceRight = true, walkRight = true, placed;
    int chatIndex, sel;
    Line cur;
    SpriteRenderer sr, shadow;
    Sprite[] walk, talk, start, idle;
    AudioSource audioSrc;
    PlayerController hero, locked;
    GUIStyle sub, choice, choiceSel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) => AutoPlace();
        AutoPlace();
    }

    static void AutoPlace()
    {
        var existing = FindObjectsByType<Nainen>(FindObjectsSortMode.None);
        foreach (var name in AreaNames)
        {
            var area = Area.Find(name);
            if (area == null) continue;
            bool has = false;
            foreach (var e in existing) if (e != null && e.area == area) has = true;
            if (has) continue;
            var go = new GameObject("Nainen (" + name + ")");
            var n = go.AddComponent<Nainen>(); n.area = area;
            float lo = area.walkMinX, hi = area.walkMaxX;
            if (!(hi > lo)) { lo = area.camMinX - 20f; hi = area.camMaxX + 20f; }
            float w = hi - lo;
            n.laneMin = lo + w * 0.1f; n.laneMax = hi - w * 0.1f;
            float yy = Mathf.Lerp(area.maxDepthY, area.minDepthY, 0.55f);
            if (area.useSidewalk && area.curbDepthY < area.maxDepthY) { yy = Mathf.Lerp(area.curbDepthY, area.maxDepthY, 0.3f); n.sidewalkLift = area.sidewalkHeight; }
            go.transform.position = new Vector3(Mathf.Lerp(n.laneMin, n.laneMax, 0.7f), yy, 0f);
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
        yield return SliceAsync("Nainen/nainen_idle", 1, r => { idle = r; if (r != null && sr != null && sr.sprite == null) sr.sprite = r[0]; });
        yield return SliceAsync("Nainen/nainen_alku", 10, r => start = r);
        yield return SliceAsync("Nainen/nainen_kavely", 34, r => walk = r);
        yield return SliceAsync("Nainen/nainen_puhe", 52, r => talk = r);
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
        chatIndex = Random.Range(0, ChatLines.Length);
        walkRight = Random.value < 0.5f;
        nextTalkAt = Time.time + 4f;
    }

    void OnDisable() { Release(); }
    void Release() { if (locked != null) { locked.Scripted = false; locked.ScriptedMove = Vector2.zero; } locked = null; }

    void PickTarget(float x)
    {
        float d = Random.Range(8f, 18f);
        if (x + (walkRight ? d : -d) > laneMax || x + (walkRight ? d : -d) < laneMin) walkRight = !walkRight;   // kadun päässä käännytään takaisin
        targetPx = Mathf.Clamp(x + (walkRight ? d : -d), laneMin, laneMax); px = x;
    }

    void Update()
    {
        if (area != null && Area.Current != area) { sr.enabled = shadow.enabled = false; Release(); return; }
        sr.enabled = shadow.enabled = true;
        t += Time.deltaTime;
        Vector3 p = transform.position;
        hero = Players.Nearest(p);
        if (!placed && hero != null)   // ensimmäisellä kerralla kadulle tullessa hän on heti heron lähellä (testaus)
        {
            placed = true;
            p.x = Mathf.Clamp(hero.transform.position.x - 9f, laneMin, laneMax);
            if (Mathf.Abs(p.x - hero.transform.position.x) < 4f) p.x = Mathf.Clamp(hero.transform.position.x + 9f, laneMin, laneMax);
            px = p.x; PickTarget(p.x); st = St.Walk;
        }
        bool heroNear = hero != null && !hero.GameOver && Mathf.Abs(hero.transform.position.x - p.x) <= talkRange && Mathf.Abs(hero.transform.position.y - p.y) <= 1.8f;
        bool faceHero = false;

        switch (st)
        {
            case St.Walk:
                if (heroNear && Time.time >= nextTalkAt && Time.time >= silentUntil && !PokerService.BlocksCombat) { BeginTalk(); break; }
                if (walk != null && walk.Length > 0) sr.sprite = walk[(int)(t / walkFrameTime) % walk.Length];
                double diff = targetPx - px, step = speed * (double)Time.deltaTime;
                walkRight = diff > 0.0; faceRight = walkRight;
                px = System.Math.Abs(diff) <= step ? targetPx : px + System.Math.Sign(diff) * step;
                p.x = (float)px;
                if (System.Math.Abs(targetPx - px) < 0.05) PickTarget(p.x);
                break;
            case St.Say:
            case St.Reply:
                faceHero = true; Mouth();
                if (Time.time >= stEnd) EndSpeech();
                break;
            case St.Choose:
                faceHero = true; Mouth(false);
                UpdateChoice();
                break;
            case St.Start:
                faceRight = walkRight;
                if (start != null && start.Length > 0)
                {
                    int f = (int)(t / startFrameTime);
                    if (f >= start.Length) { st = St.Walk; t = 0f; px = p.x; PickTarget(p.x); }
                    else sr.sprite = start[f];
                }
                else { st = St.Walk; t = 0f; px = p.x; PickTarget(p.x); }
                break;
        }
        if (faceHero && hero != null) faceRight = hero.transform.position.x >= p.x;
        transform.position = p;
        sr.transform.localPosition = shadow.transform.localPosition = new Vector3(0f, sidewalkLift, 0f);
        sr.flipX = !faceRight;   // kuvat katsovat oikealle
        int order = Mathf.RoundToInt(-p.y * 100f);
        sr.sortingOrder = order; shadow.sortingOrder = order - 1;
    }

    void Mouth(bool moving = true)
    {
        if (talk != null && talk.Length > 0) sr.sprite = moving ? talk[(int)(t / talkFrameTime) % talk.Length] : talk[0];
    }

    void Speak(Line l, St next)
    {
        cur = l; st = next; t = 0f;
        var clip = Resources.Load<AudioClip>(l.clip);
        float len = clip != null ? clip.length : 2.5f;
        if (clip != null) audioSrc.PlayOneShot(clip, l.gain);
        stEnd = Time.time + len + 0.3f;
    }

    void BeginTalk()
    {
        if (Random.value < askChance) Speak(AskLine, St.Say);
        else { Speak(ChatLines[chatIndex], St.Say); chatIndex = (chatIndex + 1) % ChatLines.Length; }
    }

    void EndSpeech()
    {
        if (st == St.Say && cur.clip == AskLine.clip)
        {
            // kysymys: hero valitsee vastauksen (1 = kyllä, 2 = no ei ees huomaa); hero pysyy paikallaan valinnan ajan
            st = St.Choose; sel = 0; chooseTimeout = Time.time + 10f; t = 0f;
            locked = hero;
            if (locked != null) { locked.Scripted = true; locked.ScriptedMove = Vector2.zero; }
            return;
        }
        Finish(cur.clip == RudeLine.clip);
    }

    void Finish(bool rude)
    {
        Release();
        nextTalkAt = Time.time + cooldown;
        if (rude) silentUntil = Time.time + silenceAfterRude;   // vihainen: ei puhu 5 minuuttiin
        st = St.Start; t = 0f; walkRight = Random.value < 0.5f;
    }

    void UpdateChoice()
    {
        if (locked != null) { locked.Scripted = true; locked.ScriptedMove = Vector2.zero; }
        var kb = Keyboard.current; var pad = Gamepad.current;
        if (kb != null)
        {
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) { Answer(0); return; }
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) { Answer(1); return; }
            if (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) sel = 1 - sel;
        }
        if (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame)) sel = 1 - sel;
        if (hero != null && CoopInput.Pick(hero.playerIndex)) { Answer(sel); return; }
        if (Time.time >= chooseTimeout) Finish(false);   // ei vastausta: hän jatkaa matkaa
    }

    void Answer(int i)
    {
        Speak(i == 0 ? ThanksLine : RudeLine, St.Reply);
    }

    void OnGUI()
    {
        if (!sr || !sr.enabled) return;
        if (sub == null)
        {
            sub = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(Screen.height * 0.03f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            sub.normal.textColor = Color.white;
            choice = new GUIStyle(sub) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(16, 8, 4, 4) };
            choiceSel = new GUIStyle(choice); choiceSel.normal.textColor = new Color(1f, 0.85f, 0.3f);
        }
        float w = Screen.width * 0.6f, h = Screen.height * 0.1f;
        if (st == St.Say || st == St.Reply)
            GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.88f - h * 0.5f, w, h), Loc.T(cur.fi), sub);   // tekstitys alareunaan
        else if (st == St.Choose)
        {
            GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.70f - h * 0.5f, w, h), Loc.T(AskLine.fi), sub);
            float cw = Screen.width * 0.34f, ch = Screen.height * 0.06f, x = (Screen.width - cw) * 0.5f, y = Screen.height * 0.77f;
            GUI.Box(new Rect(x, y, cw, ch), "1.  " + Loc.T(ChoiceYes), sel == 0 ? choiceSel : choice);
            GUI.Box(new Rect(x, y + ch + 4f, cw, ch), "2.  " + Loc.T(ChoiceNo), sel == 1 ? choiceSel : choice);
        }
    }
}
