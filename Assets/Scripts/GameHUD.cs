using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Kolikkopelityylinen HUD: pelaajan energia, elämät ja rahat, viimeksi lyödyn vihollisen energia,
/// kelluvat "+20 mk" -tekstit ja peli ohi -ruutu (Enter / Start = uusi peli).
/// </summary>
public class GameHUD : MonoBehaviour
{
    public PlayerController player;
    public string playerName = "PELAAJA";
    [Tooltip("Kuinka kauan vihollisen palkki näkyy osuman jälkeen.")]
    public float enemyBarTime = 3f;

    Texture2D white;
    float styleScale = -1f;
    GUIStyle label, popupStyle, bigStyle;

    // ---------------- Kelluvat tekstit ----------------
    struct Pop { public string text; public Vector3 pos; public Color color; public float t0; }
    static readonly List<Pop> pops = new List<Pop>();
    const float PopTime = 1.1f;

    /// Kelluva teksti maailmassa (esim. "+20 mk").
    public static void Popup(string text, Vector3 worldPos, Color color)
    {
        pops.Add(new Pop { text = text, pos = worldPos, color = color, t0 = Time.unscaledTime });
    }

    void Update()
    {
        if (player == null) player = Players.Primary;
        if (LanguagePressed())
        {
            Loc.Toggle();
            langShown = Time.unscaledTime;
        }
        if (player != null && Players.AllDown && RestartPressed())
        {
            Time.timeScale = 1f;
            pops.Clear();
            if (SaveGame.Continue()) return;   // tallennus: takaisin kentän alkuun
            GameMenu.SkipTitleOnce = true;   // uusi peli suoraan, ei aloitusvalikkoa
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    float langShown = -10f;

    /// F1 vaihtaa kielen (Suomi / English); valinta muistetaan.
    static bool LanguagePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F1);
#endif
    }

    static bool RestartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Return);
#endif
    }

    static Sprite booniIcon;

    void OnGUI()
    {
        if ((StarShooter.Active || KarateGame.Active || FlipperGame.Active)) return;
        if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
        // mittakaava 1920x1080-ruudun mukaan, mutta niin että kapeammallakin ruudulla (esim. editorin Game-ikkuna) kaikki mahtuu
        float s = Mathf.Min(Screen.height / 1080f, Screen.width / 1920f);
        if (label == null || !Mathf.Approximately(s, styleScale))
        {
            styleScale = s;
            // selkeä, leveähkö fontti käyttöjärjestelmästä; ellei löydy, oletusfontti
            var hf = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Arial" }, 30);
            label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30 * s), fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            if (hf != null) label.font = hf;
            label.normal.textColor = Color.white;
            popupStyle = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(35 * s) };
            bigStyle = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(119 * s) };
        }

        // reunoista selvä marginaali: editorin Game-ikkuna voi leikata reunoja
        float x = 40 * s + Screen.width * 0.025f, y = 30 * s + Screen.height * 0.035f, w = 420 * s, h = 26 * s;

        DrawPlayer(player, x, y, s, w, h);
        if (Players.Count > 1)
        {
            // kaksinpeli: P2:n paneeli keskellä ylhäällä
            foreach (var p2 in Players.All) if (p2 != null && p2 != player) DrawPlayer(p2, Screen.width * 0.5f - w * 0.35f, y, s, w, h);
        }

        // pomon energiapalkki oikeaan yläkulmaan, samankokoinen kuin pelaajan
        var boss = Enemy.ActiveBoss;
        if (boss != null)
        {
            float bx = Screen.width - x - w;
            var right = new GUIStyle(label) { alignment = TextAnchor.UpperRight };
            Txt(new Rect(bx, y - 10 * s, w, h * 1.4f), Loc.T(boss.displayName).ToUpper(), right);
            Bar(new Rect(bx, y + h * 1.4f, w, h), boss.Health / (float)Mathf.Max(1, boss.maxHealth), new Color(0.9f, 0.2f, 0.15f), boss.GetInstanceID());
        }

        var e = Enemy.LastHit;
        if (e != null && e != boss && Time.time - Enemy.LastHitTime < enemyBarTime)
        {
            float ey = y + h * (4.6f + (player != null && player.Boosted ? 1.4f : 0f) + (player != null && player.IsDrunk ? 1.4f : 0f));
            Txt(new Rect(x, ey - 10 * s, w, h * 1.4f), Loc.T(e.displayName).ToUpper(), label);
            Bar(new Rect(x, ey + h * 1.4f, w * 0.8f, h * 0.8f), e.Health / (float)Mathf.Max(1, e.maxHealth), new Color(0.9f, 0.2f, 0.15f), e.GetInstanceID());
        }

        // kelluvat tekstit
        var cam = Camera.main;
        for (int i = pops.Count - 1; i >= 0; i--)
        {
            float age = Time.unscaledTime - pops[i].t0;
            if (age > PopTime) { pops.RemoveAt(i); continue; }
            if (cam == null) continue;
            Vector3 sp = cam.WorldToScreenPoint(pops[i].pos + Vector3.up * age * 0.8f);
            var c = pops[i].color; c.a = 1f - age / PopTime;
            Shadowed(new Rect(sp.x - 150 * s, Screen.height - sp.y - 25 * s, 300 * s, 50 * s), pops[i].text, popupStyle, c);
        }

        if (Clues.Latest != null && Time.unscaledTime - Clues.LatestTime < 4f)
        {
            float ca = Mathf.Clamp01(Mathf.Min((Time.unscaledTime - Clues.LatestTime) * 4f, (4f - (Time.unscaledTime - Clues.LatestTime)) * 2f));
            Shadowed(new Rect(0, Screen.height * 0.17f, Screen.width, Screen.height * 0.06f), Loc.T("UUSI VIHJE") + ": " + Clues.Latest.title, popupStyle, new Color(1f, 0.85f, 0.25f, ca));
        }
        if (Time.unscaledTime - langShown < 2f)
            Shadowed(new Rect(0, Screen.height * 0.12f, Screen.width, Screen.height * 0.06f), Loc.T("Kieli: Suomi"), popupStyle, Color.white);

        if (player != null && Players.AllDown)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
            GUI.color = Color.white;
            Shadowed(new Rect(0, Screen.height * 0.35f, Screen.width, Screen.height * 0.15f), "GAME OVER", bigStyle, new Color(1f, 0.2f, 0.2f));
            Shadowed(new Rect(0, Screen.height * 0.52f, Screen.width, Screen.height * 0.06f), Loc.T("Enter = uusi peli"), popupStyle, Color.white);
        }
    }

    // vihreä -> keltainen -> punainen sen mukaan, paljonko energiaa on jäljellä
    static Color HealthColor(float t)
    {
        t = Mathf.Clamp01(t);
        var green = new Color(0.25f, 0.85f, 0.25f); var yellow = new Color(1f, 0.85f, 0.1f); var red = new Color(0.9f, 0.15f, 0.12f);
        return t > 0.5f ? Color.Lerp(yellow, green, (t - 0.5f) * 2f) : Color.Lerp(red, yellow, t * 2f);
    }

    static float HasBooniOff(PlayerController p) => p.HasBooni ? 70f : 0f;

    void DrawPlayer(PlayerController player, float x, float y, float s, float w, float h)
    {
        if (player == null) return;
            Txt(new Rect(x, y - 10 * s, w, h * 1.4f), string.IsNullOrEmpty(player.characterName) ? Loc.T(playerName) : player.characterName.ToUpper(), label);
            // yksi energiapalkki: pitenee voimakuvakkeista (perusmitta = 200 energiaa)
            float bw = w * Mathf.Clamp(player.maxHealth / 200f, 0.6f, 1.35f);   // enintään ~30 % ruudun leveydestä
            Bar(new Rect(x, y + h * 1.4f, bw, h), player.health / (float)Mathf.Max(1, player.maxHealth), HealthColor(player.health / (float)Mathf.Max(1, player.maxHealth)), player.GetInstanceID());
            // stamina sinisenä energian alla; vilkkuu, jos liikkeeseen ei riittänyt
            bool empty = Time.time - player.StaminaEmptyTime < 0.5f && Mathf.FloorToInt((Time.time - player.StaminaEmptyTime) * 10f) % 2 == 0;
            Bar(new Rect(x, y + h * 2.4f + 8 * s, w, h * 0.6f), player.stamina / Mathf.Max(1f, player.maxStamina),
                empty ? new Color(1f, 1f, 1f) : new Color(0.2f, 0.55f, 1f), new Color(0.04f, 0.08f, 0.25f));
            // mayhem-mittari (kulta) staminan alla: täyttyy vihuja lyömällä; täynnä hohtaa, liikkeen aikana tyhjenee
            bool mFull = player.MayhemReady, mOn = player.MayhemActive;
            Color mCol = mFull ? Color.Lerp(new Color(1f, 0.8f, 0.1f), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)) : new Color(1f, 0.75f, 0.05f);
            if (mOn) mCol = Color.Lerp(new Color(1f, 0.55f, 0.05f), new Color(1f, 0.95f, 0.4f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 24f));
            Bar(new Rect(x, y + h * 3.0f + 14 * s, w * 0.7f, h * 0.38f), player.MayhemFraction, mCol, new Color(0.22f, 0.15f, 0f));
            // rahat palkin oikealla puolella; kuvakkeet (Bööni, eväät) omalla rivillään palkkien alla
            float iconY = y - 6 * s;   // nimen oikealla puolella
            label.normal.textColor = new Color(1f, 0.85f, 0.25f);
            Txt(new Rect(x + bw + 20 * s, y + h * 1.25f, 300 * s, h * 1.4f), player.money + " mk", label);
            if (player.HasBooni)
            {
                // Bööni taskussa: pieni termospullo rahojen vieressä
                if (booniIcon == null) booniIcon = Resources.Load<Sprite>("Termari/termospullo");
                if (booniIcon != null)
                {
                    float ih = h * 1.3f, iw = ih * booniIcon.rect.width / booniIcon.rect.height;
                    var tr = booniIcon.textureRect; var tx = booniIcon.texture;
                    GUI.DrawTextureWithTexCoords(new Rect(x + 190 * s, iconY, iw, ih), tx,
                        new Rect(tr.x / tx.width, tr.y / tx.height, tr.width / tx.width, tr.height / tx.height));
                }
            }
            // taskun eväät (2 paikkaa, Violetin lisätaskulla 3) Böönin paikan oikealla puolella
            string[] foods = { player.pocketFood, player.pocketFood2, player.pocketFood3 };
            for (int fi = 0; fi < foods.Length; fi++)
            {
                if (string.IsNullOrEmpty(foods[fi])) continue;
                var fs = Pickup.FoodSprite(foods[fi]);
                if (fs == null) continue;
                float ih = h * 1.3f, iw = ih * fs.rect.width / fs.rect.height;
                if (iw > ih * 1.6f) { iw = ih * 1.6f; }
                var tr = fs.textureRect; var tx = fs.texture;
                GUI.DrawTextureWithTexCoords(new Rect(x + (190 + HasBooniOff(player) + fi * 70) * s, iconY, iw, iw * fs.rect.height / fs.rect.width), tx,
                    new Rect(tr.x / tx.width, tr.y / tx.height, tr.width / tx.width, tr.height / tx.height));
            }
            if (player.Boosted)
            {
                // pärinä: kullanoranssi teksti ja jäljellä oleva aika (känniteksti sen alle)
                label.normal.textColor = new Color(1f, 0.8f, 0.3f);
                Txt(new Rect(x, y + h * 3.5f + 14 * s, 600 * s, h * 1.4f), Loc.T("PÄRINÄ") + "  " + Mathf.CeilToInt(player.BoostLeft), label);
            }
            if (player.IsDrunk)
            {
                // merimieskänni: teksti ja jäljellä oleva aika energiapalkkien alla, keinuu
                label.normal.textColor = new Color(1f, 0.55f, 0.15f);
                float sway = Mathf.Sin(Time.time * 2.3f) * 6f * s;
                Txt(new Rect(x + sway, y + h * (player.Boosted ? 4.9f : 3.5f) + 14 * s, 600 * s, h * 1.4f), Loc.T("MERIMIESKÄNNI") + "  " + Mathf.CeilToInt(player.DrunkLeft), label);
            }
            label.normal.textColor = Color.white;
    }

    void Shadowed(Rect r, string text, GUIStyle st, Color c)
    {
        var old = st.normal.textColor;
        st.normal.textColor = new Color(0f, 0f, 0f, c.a);
        GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, st);
        st.normal.textColor = c;
        GUI.Label(r, text, st);
        st.normal.textColor = old;
    }

    // Teksti varjolla (nykyinen tyylin väri)
    void Txt(Rect r, string text, GUIStyle st)
    {
        var c = st.normal.textColor;
        Shadowed(r, text, st, c);
    }

    static Texture2D gradTex;
    // viipyvä "menetetty elämä" -osa: avain -> näytettävä arvo, joka valuu perässä
    readonly Dictionary<int, float> trail = new Dictionary<int, float>();

    void Bar(Rect r, float t, Color c, int key = 0) => Bar(r, t, c, new Color(0.25f, 0.05f, 0.05f), key);

    void Bar(Rect r, float t, Color c, Color back, int key = 0)
    {
        if (gradTex == null)
        {
            // pystygradientti: yläreuna vaalea, alareuna tumma (kerrotaan palkin värillä)
            gradTex = new Texture2D(1, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 16; i++) { float k = i / 15f; float v = Mathf.Lerp(0.55f, 1.25f, k); gradTex.SetPixel(0, i, new Color(v, v, v, 1f)); }
            gradTex.Apply();
        }
        t = Mathf.Clamp01(t);
        float pad = Mathf.Max(2f, r.height * 0.12f);
        // ulkoreunus: musta, sen sisällä ohut vaalea kehys
        GUI.color = Color.black; GUI.DrawTexture(new Rect(r.x - pad - 1, r.y - pad - 1, r.width + 2 * pad + 2, r.height + 2 * pad + 2), white);
        GUI.color = new Color(0.82f, 0.82f, 0.85f); GUI.DrawTexture(new Rect(r.x - pad, r.y - pad, r.width + 2 * pad, r.height + 2 * pad), white);
        GUI.color = Color.black; GUI.DrawTexture(new Rect(r.x - pad + 1.5f, r.y - pad + 1.5f, r.width + 2 * pad - 3f, r.height + 2 * pad - 3f), white);
        GUI.color = back; GUI.DrawTexture(r, white);
        // valuva "viimeisin menetys" -osa vaaleana
        if (key != 0)
        {
            float shown;
            if (!trail.TryGetValue(key, out shown)) shown = t;
            shown = t >= shown ? t : Mathf.MoveTowards(shown, t, Time.unscaledDeltaTime * 0.35f);
            trail[key] = shown;
            if (shown > t + 0.002f)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.85f);
                GUI.DrawTexture(new Rect(r.x + r.width * t, r.y, r.width * (shown - t), r.height), white);
            }
        }
        if (t > 0f)
        {
            var fill = new Rect(r.x, r.y, r.width * t, r.height);
            GUI.color = c; GUI.DrawTexture(fill, gradTex);
            // kiilto yläosaan
            GUI.color = new Color(1f, 1f, 1f, 0.28f);
            GUI.DrawTexture(new Rect(fill.x, fill.y, fill.width, fill.height * 0.35f), white);
        }
        // sisäinen pystyviiva täytön oikeaan reunaan
        if (t > 0.02f && t < 0.995f)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            GUI.DrawTexture(new Rect(r.x + r.width * t - 1.5f, r.y, 3f, r.height), white);
        }
        // neljännesmerkit
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        for (int q = 1; q < 4; q++) GUI.DrawTexture(new Rect(r.x + r.width * q / 4f - 1f, r.y, 2f, r.height), white);
        GUI.color = Color.white;
    }
}
