using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Inventaario (yksinpeli): yksi painallus (Tab tai ohjaimen Select / Back) avaa, toinen sulkee (myös Esc / B) -> tausta harmaantuu, maailma hidastuu (ei pysähdy), hahmo ei liiku ja näkyviin tulee
/// taskun sisältö ja mukana olevat esineet. (Ison keskinapin Guide / kotinappi jää Steamille.)
/// Valinta: nuolet / ristiohjain / hiiri, käyttö: Enter / A / hiiren klikkaus
/// (Bööni juodaan, eväs syödään, rullalauta pudotetaan eteen, soihtu sytytetään tai sammutetaan).
/// Kaksinpelissä ei käytössä (siellä HUDin pieni kuvakerivi riittää).
/// </summary>
public class InventoryView : MonoBehaviour
{
    public const float SlowScale = 0.2f;
    bool shown;
    static InventoryView inst;
    int closedFrame = -1;
    /// Auki tai juuri suljettu (Esc ei saa samalla avata taukovalikkoa; hahmo ei saa ohjausta).
    public static bool IsOpen => inst != null && (inst.shown || Time.frameCount <= inst.closedFrame);
    void Awake() { inst = this; }
    GUIStyle head, text, small, wrapSmall, bigInitial;
    float styleScale = -1f;
    Texture2D white;
    int selIndex;

    class Entry { public string label, hint; public Sprite sprite; public System.Action use; public Rect rect; public int row; public string desc; }
    readonly List<Entry> entries = new List<Entry>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("Inventaario");
        DontDestroyOnLoad(go);
        go.AddComponent<InventoryView>();
    }

    static bool TogglePressed()
    {
        var kb = Keyboard.current; var pad = Gamepad.current;
        return (kb != null && kb.tabKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame);
    }

    static bool ClosePressed()
    {
        var kb = Keyboard.current; var pad = Gamepad.current;
        return TogglePressed() || (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
    }

    bool CanShow()
    {
        var pc = Players.Primary;
        if (pc == null || Players.Count > 1 || pc.GameOver) return false;
        if (GameMenu.IsOpen || WorldGlobe.IsOpen || ShopCounter.IsOpen) return false;
        return true;
    }

    static readonly string[] RowNames = { "EVÄÄT", "VARUSTEET", "TAVARAT", "PERKIT" };

    // varusteet: kantaa mukana tai pukee päälle; kaikki muut esine_-vihjeet ovat tavaroita
    static bool IsPerkClue(string id) => id == ShopCounter.TurboClueId || id == AmazonBrain.HeadbandId;
    // avaimet, liput ja kutsut näkyvät myös tavaroina
    public static readonly string[] KeyItemIds = { Clues.BikeKey, Clues.GlobePass, "Vankila: avainkaapin avain" };
    static bool IsKeyItem(string id) => System.Array.IndexOf(KeyItemIds, id) >= 0;
    static bool IsGear(string id) => id == ShopCounter.SkateboardId || id == CaveDarkness.TorchId || id == "esine_Lumilauta";

    static readonly Dictionary<string, Sprite> clueSprites = new Dictionary<string, Sprite>();
    /// Kuva Resources-polusta (sprite tai pelkkä tekstuuri), välimuistissa.
    static Sprite Icon(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        Sprite sp;
        if (clueSprites.TryGetValue(path, out sp)) return sp;
        sp = Resources.Load<Sprite>(path);
        if (sp == null) { var t = Resources.Load<Texture2D>(path); if (t != null) sp = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); }
        clueSprites[path] = sp;
        return sp;
    }

    // vihjeen oma kuva; ellei ole (esim. tallennuksesta palautettu), tunnettu kuva tunnuksella; muuten Resources/Ikonit/<nimi>.png jos sellainen lisätään
    static Sprite ClueSprite(Clues.Clue c)
    {
        var sp = Icon("Ikonit/" + c.title) ?? Icon(c.art);
        if (sp == null && c.id == AmazonBrain.HeadbandId) sp = Icon("Kirjeet/amazon_otsapanta");
        if (sp == null && c.id == CandiTraining.TrainedId) sp = Icon("Kirjeet/candi_treeniohjelma");
        return sp;
    }

    void Build(PlayerController pc)
    {
        entries.Clear();
        // rivi 0: eväät (Bööni + taskun ruoat)
        entries.Add(new Entry { row = 0, label = "Bööni", hint = "Juo", sprite = pc.HasBooni ? Resources.Load<Sprite>("Termari/termospullo") : null, use = pc.HasBooni ? (System.Action)(() => pc.UseBooni()) : null });
        string[] foods = { pc.pocketFood, pc.pocketFood2, pc.pocketFood3 };
        for (int i = 0; i < pc.PocketFoodSlots; i++)
        {
            bool has = !string.IsNullOrEmpty(foods[i]);
            entries.Add(new Entry { row = 0, label = has ? Cap1(foods[i]) : "tyhjä", hint = "Syö", sprite = has ? Pickup.FoodSprite(foods[i]) : null, use = has ? (System.Action)(() => pc.UsePocketFood()) : null });
        }
        // rivi 1: varusteet
        if (Clues.Has(ShopCounter.SkateboardId))
            entries.Add(new Entry { row = 1, label = "Rullalauta", hint = "Ota jalkojen eteen", desc = "Kunto: " + BoardCondition.Percent + " %. Kuluu vihuihin osuessa, hypyistä ja kaatumisista.", sprite = pc.boardSprite, use = () => { if (!pc.Skating) pc.DropBoardInFront(); } });
        if (Clues.Has(CaveDarkness.TorchId))
            entries.Add(new Entry { row = 1, label = "Soihtu", sprite = Icon("Ikonit/Soihtu"), hint = CaveDarkness.TorchLit ? "Sammuta" : "Sytytä", use = () =>
            {
                if (CaveDarkness.InCave) CaveDarkness.TorchLit = !CaveDarkness.TorchLit;
                else GameHUD.Popup(Loc.T("Soihtua tarvitaan vain pimeässä luolassa."), pc.transform.position + Vector3.up * 3.2f, Color.white);
            } });
        foreach (var c in Clues.All) if (c.id.StartsWith("esine_") && IsGear(c.id) && c.id != ShopCounter.SkateboardId && c.id != CaveDarkness.TorchId)
            entries.Add(new Entry { row = 1, label = c.title, sprite = ClueSprite(c), desc = c.text });
        // rivi 2: tavarat (tulitikut ym.)
        foreach (var c in Clues.All) if (((c.id.StartsWith("esine_") && !IsGear(c.id) && !IsPerkClue(c.id)) || IsKeyItem(c.id))) entries.Add(new Entry { row = 2, label = c.title, sprite = ClueSprite(c), desc = c.text });
        // rivi 3: perkit (pysyvät edut)
        if (BossPerks.LifeCount > 0) entries.Add(new Entry { row = 3, label = "Lisäelämä x" + BossPerks.LifeCount, sprite = Icon("Ikonit/Lisäelämä") ?? Icon("Pickups/voima_sydan_25"), desc = "Pomoilta saatu: energiapalkki on pidempi." });
        if (BossPerks.SpecialLevel > 0) entries.Add(new Entry { row = 3, label = "Pyörähdyspotku " + BossPerks.SpecialLevel + "/" + BossPerks.MaxSpecialLevel, sprite = Icon("Ikonit/Pyörähdyspotku"), desc = "Pomoilta saatu erikoisliike, vahvistuu pomoista." });
        if (BossPerks.HasSkeletonCall) entries.Add(new Entry { row = 3, label = "Luurankokutsu", sprite = Icon("Ikonit/Luurankokutsu"), desc = "Kutsuu kolme luurankoa taistelemaan rinnallasi. Käyttö: " + (Gamepad.current != null ? "suojaus + oikea tatti (R3)" : "suojaus + L") + "." });
        if (BossPerks.HasBull) entries.Add(new Entry { row = 3, label = "Härkä", sprite = Icon("Ikonit/Härkä"), desc = "Muutut häräksi ja lennätät kaikki tieltäsi. Käyttö: " + (Gamepad.current != null ? "suojaus + vasen tatti (L3)" : "suojaus + U") + "." });
        if (LaundryQuest.HasAmulet) entries.Add(new Entry { row = 3, label = "Onnenamuletti", sprite = Icon("Ikonit/Onnenamuletti"), desc = "Dinan äidiltä: viholliset pudottavat isoja rahanippuja useammin (+20 %)." });
        foreach (var c in Clues.All) if (c.id == Clues.Belt || c.id == CandiTraining.TrainedId || IsPerkClue(c.id)) entries.Add(new Entry { row = 3, label = c.title, sprite = ClueSprite(c), desc = c.text });
        selIndex = Mathf.Clamp(selIndex, 0, entries.Count - 1);
    }

    void Update()
    {
        if (!shown)
        {
            if (!TogglePressed() || !CanShow() || Time.timeScale < 0.5f) return;   // ei päälle, jos peli on jo pysäytetty (hitstop, kohtaus)
            shown = true; Time.timeScale = SlowScale; selIndex = 0;
            return;
        }
        if (!CanShow() || ClosePressed()) { Hide(); return; }
        if (Time.timeScale <= 0.05f) return;   // osumapysäytys (hitstop) kesken: odotetaan, HitFx palauttaa ajan; muuten valikko sulkeutuisi ja hidastus jäisi päälle
        if (!Mathf.Approximately(Time.timeScale, SlowScale)) { shown = false; return; }   // joku muu otti ajan haltuunsa

        var pc = Players.Primary;
        Build(pc);
        var kb = Keyboard.current; var pad = Gamepad.current; var ms = Mouse.current;
        int dx = 0, dy = 0;
        if (kb != null) { if (kb.leftArrowKey.wasPressedThisFrame) dx--; if (kb.rightArrowKey.wasPressedThisFrame) dx++; }
        if (pad != null) { if (pad.dpad.left.wasPressedThisFrame) dx--; if (pad.dpad.right.wasPressedThisFrame) dx++; }
        if (kb != null) { if (kb.upArrowKey.wasPressedThisFrame) dy--; if (kb.downArrowKey.wasPressedThisFrame) dy++; }
        if (pad != null) { if (pad.dpad.up.wasPressedThisFrame) dy--; if (pad.dpad.down.wasPressedThisFrame) dy++; }
        if (dx != 0) selIndex = MoveInRow(selIndex, dx);
        if (dy != 0) selIndex = MoveRow(selIndex, dy);

        bool click = false;
        if (ms != null)
        {
            Vector2 mp = ms.position.ReadValue(); mp.y = Screen.height - mp.y;
            if (ms.delta.ReadValue().sqrMagnitude > 0.5f)
                for (int i = 0; i < entries.Count; i++) if (entries[i].rect.Contains(mp)) selIndex = i;
            click = ms.leftButton.wasPressedThisFrame && entries[selIndex].rect.Contains(mp);
        }
        bool confirm = click
            || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        if (confirm && entries[selIndex].use != null)
        {
            var act = entries[selIndex].use;
            Hide();       // ensin peli takaisin normaaliksi, sitten toiminto
            act();
        }
    }

    int RowStart(int row) { for (int i = 0; i < entries.Count; i++) if (entries[i].row == row) return i; return -1; }
    int RowCount(int row) { int n = 0; foreach (var e in entries) if (e.row == row) n++; return n; }

    int MoveInRow(int idx, int d)
    {
        int row = entries[idx].row, st = RowStart(row), n = RowCount(row);
        return st + ((idx - st + d + n) % n);
    }

    int MoveRow(int idx, int d)
    {
        int row = entries[idx].row, col = idx - RowStart(row);
        for (int k = 1; k <= 4; k++)
        {
            int r = ((row + d * k) % 4 + 4) % 4;
            int st = RowStart(r), n = RowCount(r);
            if (st >= 0) return st + Mathf.Min(col, n - 1);
        }
        return idx;
    }

    void Hide()
    {
        shown = false; closedFrame = Time.frameCount + 1;
        if (Mathf.Approximately(Time.timeScale, SlowScale)) Time.timeScale = 1f;
    }

    void OnDisable() { if (shown) Hide(); }

    void OnGUI()
    {
        if (!shown) return;
        var pc = Players.Primary;
        if (pc == null) return;
        if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
        float s = Mathf.Min(Screen.height / 1080f, Screen.width / 1920f) * 0.8f;   // 0,8 = paneelin koko suhteessa ruutuun
        if (head == null || !Mathf.Approximately(s, styleScale))
        {
            styleScale = s;
            var f = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Arial" }, 30);
            head = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(34 * s), fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            text = new GUIStyle(head) { fontSize = Mathf.RoundToInt(28 * s) };
            small = new GUIStyle(head) { fontSize = Mathf.RoundToInt(22 * s), fontStyle = FontStyle.Normal };
            wrapSmall = new GUIStyle(small) { wordWrap = true };
            bigInitial = new GUIStyle(head) { fontSize = Mathf.RoundToInt(52 * s), alignment = TextAnchor.MiddleCenter };
            if (f != null) { head.font = f; bigInitial.font = f; text.font = f; small.font = f; wrapSmall.font = f; }
        }

        // harmaa kerros koko ruudun päälle + tumma paneeli
        GUI.color = new Color(0.45f, 0.45f, 0.47f, 0.72f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
        float pw = 1100 * s, ph = 960 * s, px = (Screen.width - pw) * 0.5f, py = (Screen.height - ph) * 0.5f;
        GUI.color = new Color(0f, 0f, 0f, 0.8f); GUI.DrawTexture(new Rect(px, py, pw, ph), white);
        GUI.color = new Color(0.82f, 0.82f, 0.85f); GUI.DrawTexture(new Rect(px, py, pw, 3 * s), white); GUI.DrawTexture(new Rect(px, py + ph - 3 * s, pw, 3 * s), white);
        GUI.color = Color.white;

        float x = px + 40 * s, y = py + 24 * s;
        Line(new Rect(x, y, pw, 44 * s), "INVENTAARIO", head, new Color(1f, 0.85f, 0.25f));
        y += 70 * s;

        // --- kolme riviä: eväät, varusteet, tavarat ---
        float slot = 90 * s, gap = 20 * s;
        for (int row = 0; row < 4; row++)
        {
            Line(new Rect(x, y, 400 * s, 36 * s), RowNames[row], head, Color.white); y += 42 * s;
            float sx = x; bool any = false;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.row != row) continue;
                any = true;
                e.rect = new Rect(sx, y, slot, slot);
                Slot(e.rect, e.sprite, s, i == selIndex, e.row != 0 && e.sprite == null && e.label.Length > 0 ? e.label.Substring(0, 1).ToUpper() : null);
                Cap(sx, y + slot, slot, e.label, wrapSmall, s);
                sx += slot + gap;
            }
            if (!any) Line(new Rect(x, y + 20 * s, pw, 36 * s), "ei mitään", text, new Color(1f, 1f, 1f, 0.45f));
            y += slot + 56 * s;
        }
        if (selIndex < entries.Count)
        {
            var se = entries[selIndex];
            if (se.use != null) Line(new Rect(x, y + 22 * s, pw, 36 * s), se.label + ":  " + se.hint + "   (Enter / A / klikkaus)", text, new Color(1f, 0.85f, 0.25f));
            else if (!string.IsNullOrEmpty(se.desc)) Line(new Rect(x, y + 22 * s, pw - 80 * s, 70 * s), se.label + ":  " + se.desc, wrapSmall, new Color(0.55f, 0.85f, 1f));
        }

        Line(new Rect(px, py + ph - 52 * s, pw, 36 * s), "Nuolet / ristiohjain / hiiri: valitse   •   Tab / Select / Esc: sulje", small, new Color(1f, 1f, 1f, 0.6f), true);
    }

    static string Cap1(string k) => string.IsNullOrEmpty(k) ? k : char.ToUpper(k[0]) + k.Substring(1).Replace('_', ' ');

    void Slot(Rect r, Sprite sp, float s, bool selected, string initial = null)
    {
        GUI.color = selected ? new Color(1f, 0.85f, 0.25f) : new Color(1f, 1f, 1f, 0.9f);
        float b = (selected ? 6 : 3) * s;
        GUI.DrawTexture(r, white);
        GUI.color = new Color(0.08f, 0.08f, 0.1f); GUI.DrawTexture(new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b), white);
        GUI.color = Color.white;
        if (sp == null)
        {
            if (!string.IsNullOrEmpty(initial)) { GUI.color = new Color(1f, 1f, 1f, 0.35f); GUI.Label(r, initial, bigInitial); GUI.color = Color.white; }
            return;
        }
        var tr = sp.textureRect; var tx = sp.texture;
        float k = Mathf.Min((r.width - 16 * s) / sp.rect.width, (r.height - 16 * s) / sp.rect.height);
        float iw = sp.rect.width * k, ih = sp.rect.height * k;
        GUI.DrawTextureWithTexCoords(new Rect(r.x + (r.width - iw) * 0.5f, r.y + (r.height - ih) * 0.5f, iw, ih), tx,
            new Rect(tr.x / tx.width, tr.y / tx.height, tr.width / tx.width, tr.height / tx.height));
    }

    void Cap(float x, float y, float w, string t, GUIStyle st, float s)
    {
        var a = st.alignment; st.alignment = TextAnchor.UpperCenter;
        Line(new Rect(x - 12 * s, y + 4 * s, w + 24 * s, 52 * s), t, st, Color.white);
        st.alignment = a;
    }

    void Line(Rect r, string t, GUIStyle st, Color c, bool center = false)
    {
        var old = st.normal.textColor; var al = st.alignment;
        if (center) st.alignment = TextAnchor.UpperCenter;
        st.normal.textColor = new Color(0f, 0f, 0f, c.a);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), t, st);
        st.normal.textColor = c; GUI.Label(r, t, st);
        st.normal.textColor = old; st.alignment = al;
    }
}
