using UnityEngine;

/// <summary>
/// KÖLI-bändi yläbaarin lavalla: koko bändi on yksi videosta leikattu kuvasarja (koko 30 s video, 360 kuvaa, 12 kuvaa/s),
/// jota "kelataan" jatkuvasti edestakaisin ilman hyppyjä. Laulukohdissa kelaus siirtyy kohtaan, jossa laulaja laulaa (mikrofoni suulla),
/// intensiivisissä kohdissa käsi nousee, muuten laulaja katsoo kitaristia mikrofoni alhaalla. Ajoitus seuraa alueen musiikin soittoaikaa.
/// Lavan luona [E] tarjoaa bändille kossupaukun (rahaa pois): laulaja nostaa kätensä kiitokseksi.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class BandStage : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 12f;   // kuvasarja: joka toinen kuva 24 kuvan/s videosta
    // Ajoitus on koodissa (ei scenessä), jotta se päivittyy käännöksellä. Videon sekunnit:
    // Tarkistettu videosta 0,25 s välein (9.12.): ei laula (mikki alhaalla, katsoo kitaristia) 11,0–18,0 s;
    // laulaa (mikki suulla) 20,5–24,2 s; intensiivinen (laulaa, nyrkki ylhäällä) 20,8–21,8 s. Ikkunat vierekkäin -> lyhyet siirtymät.
    const float videoStart = 0f;
    static readonly Vector2 calm = new Vector2(11.0f, 18.0f), sing = new Vector2(20.5f, 24.2f), intense = new Vector2(20.8f, 21.8f);
    [Tooltip("Siirtymän nopeus (kertaa normaali) ikkunasta toiseen.")] public float travelSpeed = 2.1f;
    [Tooltip("Kuinka paljon ennen laulun alkua siirtymä aloitetaan (s).")] public float lead = 1.8f;

    // laulukohdat (kappaleen sekunteina, min.sek -> s) ja intensiiviset
    static readonly Vector2[] Vocals = { new Vector2(29, 86), new Vector2(93, 98), new Vector2(111, 177), new Vector2(202, 251) };
    static readonly Vector2[] Intense = { new Vector2(171, 176), new Vector2(241, 251) };

    public float stageX = 9054f, tipRange = 13f;
    public const int TipAmount = 10;

    SpriteRenderer sr;
    float pos, dir = 1f, thanksUntil, pulseUntil;
    Vector3 baseScale;
    bool near, noMoney;

    void Awake() { sr = GetComponent<SpriteRenderer>(); baseScale = transform.localScale; pos = (calm.x + calm.y) * 0.5f; }

    static bool In(Vector2[] iv, float t, float lead)
    {
        foreach (var v in iv) if (t >= v.x - lead && t <= v.y) return true;
        return false;
    }

    Vector2 TargetWindow()
    {
        float t = MusicPlayer.AreaTime;
        if (Time.time < thanksUntil) return intense;
        if (t < 0f) return calm;
        if (In(Intense, t, 0.8f)) return intense;
        if (In(Vocals, t, lead)) return sing;
        return calm;
    }

    void Update()
    {
        if (frames == null || frames.Length == 0) return;
        if (sr.isVisible || true)
        {
            var w = TargetWindow();
            float dt = Time.deltaTime;
            if (pos < w.x - 0.001f) { pos = Mathf.Min(pos + dt * travelSpeed, w.x + 0.0f); dir = 1f; }
            else if (pos > w.y + 0.001f) { pos = Mathf.Max(pos - dt * travelSpeed, w.y); dir = -1f; }
            else
            {
                pos += dir * dt;                       // ikkunan sisällä edestakaisin normaalinopeudella
                if (pos >= w.y) { pos = w.y; dir = -1f; }
                else if (pos <= w.x) { pos = w.x; dir = 1f; }
            }
            int i = Mathf.Clamp(Mathf.RoundToInt((pos - videoStart) * fps), 0, frames.Length - 1);
            if (sr.sprite != frames[i]) sr.sprite = frames[i];
        }
        transform.localScale = Time.time < pulseUntil ? baseScale * (1f + 0.02f * Mathf.Sin((pulseUntil - Time.time) / 0.25f * Mathf.PI)) : baseScale;
        UpdateTip();
    }

    PlayerController Closest(out float dist)
    {
        PlayerController best = null; dist = 999f;
        foreach (var p in Players.All)
        {
            if (p == null || p.GameOver || p.Scripted) continue;
            float d = Mathf.Abs(p.transform.position.x - stageX);
            if (d < dist) { dist = d; best = p; }
        }
        return best;
    }

    void UpdateTip()
    {
        near = false;
        if (Area.Current == null || Area.Current.areaName != "Kalapudas yläbaari") return;
        var p = Closest(out float d);
        if (p == null || d > tipRange) return;
        near = true;
        noMoney = p.money < TipAmount;
        if (CoopInput.Pick(p.playerIndex) && !noMoney)
        {
            p.money -= TipAmount;
            thanksUntil = Time.time + 4.5f; pulseUntil = Time.time + 0.25f;
            GameHUD.Popup("-" + TipAmount + " mk", p.transform.position + new Vector3(0f, 3.2f, 0f), new Color(1f, 0.85f, 0.3f));
            GameHUD.Popup(Loc.T("Kippis!"), transform.position + new Vector3(2.6f, 4.3f, 0f), new Color(1f, 1f, 1f));
        }
    }

    GUIStyle style;
    void OnGUI()
    {
        if (!near) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(Screen.height * 0.032f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            style.normal.textColor = Color.white;
        }
        string txt = noMoney ? Loc.T("Ei tarpeeksi rahaa kossupaukkuun") : "[E]  " + Loc.T("Tarjoa bändille kossupaukku") + " (" + TipAmount + " mk)";
        float pw = Screen.height * 0.62f, ph = Screen.height * 0.065f;
        GUI.Box(new Rect((Screen.width - pw) * 0.5f, Screen.height * 0.82f, pw, ph), txt, style);
    }
}
