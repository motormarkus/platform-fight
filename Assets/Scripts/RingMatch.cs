using System.Collections;
using UnityEngine;

/// <summary>
/// WTF-areenan kehä (valikko 435): kaksi nyrkkeilijää (Marcus ja Deacon) ottelee keskenään, kun hero tulee katsomoon.
/// Kumpikaan ei kuole (sparraus): ensimmäinen KO ratkaisee voittajan. Häviäjä kannetaan pois, voittaja haastaa heron:
/// kun hero nousee kehään, alkaa ottelu voittajaa vastaan (hero ei kuole; KO = häviö, voi yrittää uudelleen).
/// Väliin meno: jos hero nousee kehään kesken näytöksen, kaikki tappelevat kaikkia vastaan (ottelijat vaihtavat kohdetta toisen ja heron välillä).
/// Kehä on SiteLevels-taso 1 (ottelijat pysyvät siellä: Enemy.stayOnLevel). Aivot ottavat vastustajansa Enemy.duelFoe-kentästä (tyhjä = hero).
/// </summary>
public class RingMatch : MonoBehaviour
{
    public Area area;
    public SiteLevels levels;
    public Enemy fighterA, fighterB;
    [Tooltip("Aloituspaikat kehässä (jalat).")]
    public Vector2 cornerA, cornerB;
    [Tooltip("Näytösottelun energia (pieni: ottelu kestää noin puoli minuuttia).")]
    public int exhibitionHealth = 150;
    [Tooltip("Voittajan energia heroa vastaan.")]
    public int challengeHealth = 420;
    public float startDelay = 2.5f, winnerPause = 3.5f;
    [Tooltip("Häviön jälkeen hero herää tästä (kehän edestä lattialta).")]
    public Vector2 heroWakeSpot;
    public string championClue = "vegas_wtf_mestari";
    [Tooltip("Voitosta Muurin lippu (Clues.WallTicket): viimeisenä pystyssä ollut vastus pudottaa sen.")]
    public bool dropWallTicket = true;
    Enemy lastDown;

    /// Finaali: kun hero on voittanut kehän voittajan (tai kaikki väliin menossa), kehään tulee kovia vihuja aalloittain (ei perusporukkaa).
    /// Aallot ovat valmiiksi tehtyjä, piilossa olevia kopioita; muurin lippu tulee vasta viimeisen aallon jälkeen.
    [System.Serializable] public class FinaleWave { public string title, sub; public Enemy[] fighters; public Vector2[] spots; }
    public FinaleWave[] finale;
    int waveIndex; bool finaleDone, breakCarried;
    Enemy finaleLast; string finaleSub, finaleClue;
    readonly System.Collections.Generic.HashSet<Enemy> koSeen = new System.Collections.Generic.HashSet<Enemy>();
    [Tooltip("Väliin menossa ottelija vaihtaa kohdetta (toinen ottelija tai hero) näin usein (s).")]
    public Vector2 brawlRetarget = new Vector2(1.2f, 2.4f);
    [Tooltip("Väliin menossa heron etäisyys kerrotaan tällä (< 1 = hero houkuttelevampi kohde).")]
    public float brawlHeroBias = 0.8f;

    enum Phase { Waiting, Exhibition, Victory, Challenge, HeroFight, Brawl, HeroWon, HeroLost, FinaleBreak, Finale, FinaleWait }
    Phase phase = Phase.Waiting;
    float timer;
    Enemy winner, loser;
    readonly float[] retargetAt = new float[2];
    readonly float[] koTime = { -1f, -1f };
    string banner, sub;
    float bannerStart = -99f, bannerUntil = -99f;
    GUIStyle style, subStyle;

    Enemy[] Fighters => new[] { fighterA, fighterB };
    static bool Standing(Enemy f) => f != null && f.gameObject.activeSelf && !f.SparKO;
    Enemy Other(Enemy f) => f == fighterA ? fighterB : fighterA;

    void OnEnable() { PlayerController.SparDefeated += OnHeroDefeated; }
    void OnDisable() { PlayerController.SparDefeated -= OnHeroDefeated; if (phase == Phase.HeroFight || phase == Phase.Brawl || phase == Phase.Finale || phase == Phase.FinaleBreak) PlayerController.Sparring = false; }

    void Start()
    {
        foreach (var f in Fighters)
        {
            if (f == null) continue;
            f.sparring = true; f.sparBelt = false; f.stayOnLevel = true;
            SetHold(f, true);
        }
        Place(fighterA, cornerA, true); Place(fighterB, cornerB, false);
        if (levels != null) levels.laddersLocked = true;
    }

    static void Place(Enemy f, Vector2 p, bool faceRight)
    {
        if (f == null) return;
        f.transform.position = new Vector3(p.x, p.y, 0f);
        f.FacingRight = faceRight;
    }

    static void SetHold(Enemy f, bool on)
    {
        if (f == null) return;
        var m = f.GetComponent<MarcusBoxer>(); if (m != null) { m.hold = on; m.manageHeroSparring = false; }
        var d = f.GetComponent<DeaconBoss>(); if (d != null) d.hold = on;
        if (on) f.IsAwake = false;
    }

    /// Genetiivi: Marcus -> Marcuksen, Deacon -> Deaconin.
    static string Gen(Enemy f) { string n = f != null ? f.displayName : ""; return n.EndsWith("us") ? n.Substring(0, n.Length - 2) + "uksen" : n + "in"; }
    static string Name(Enemy f) => f != null ? f.displayName.ToUpperInvariant() : "";
    void Banner(string text, string subText = null, float time = 3f)
    {
        banner = text; sub = subText; bannerStart = Time.unscaledTime; bannerUntil = Time.unscaledTime + time;
    }

    bool HeroHere
    {
        get
        {
            var h = Players.Primary;
            return h != null && Area.Current == area && h.transform.position.x >= area.walkMinX - 1f && h.transform.position.x <= area.walkMaxX + 1f;
        }
    }

    bool HeroInRing
    {
        get
        {
            var h = Players.Primary;
            if (h == null || levels == null || levels.levelY == null || levels.levelY.Length < 2) return false;
            float y = h.transform.position.y;
            return Area.Current == area && y >= levels.levelY[1] - levels.bandHalf - 0.02f && y <= levels.levelY[1] + levels.bandHalf + 0.02f && h.AirHeight < 0.1f;
        }
    }

    /// Ottelun aikana kehästä ei pääse pois (portaat kiinni, ei hyppyä edestä); muuten portaat auki.
    void LockRing(bool fight)
    {
        if (levels == null) return;
        levels.laddersLocked = fight; levels.edgeDrop = !fight;
    }

    void Update()
    {
        if (fighterA == null || fighterB == null) return;
        bool here = HeroHere;
        timer += Time.deltaTime;
        switch (phase)
        {
            case Phase.Waiting:
                if (!here) { timer = 0f; break; }
                if (timer >= startDelay) StartExhibition();
                break;

            case Phase.Exhibition:
                // hero lähti katsomosta: ottelu tauolle (muuten ottelijat valuisivat toisen alueen syvyysrajoihin)
                SetHold(fighterA, !here); SetHold(fighterB, !here);
                if (here) { fighterA.IsAwake = true; fighterB.IsAwake = true; }
                if (fighterA.SparKO || fighterB.SparKO) { EndExhibition(fighterA.SparKO ? fighterB : fighterA); break; }
                if (HeroInRing) StartBrawl();   // hero nousi kehään kesken näytöksen: kaikki kaikkia vastaan
                break;

            case Phase.Victory:
                if (timer >= winnerPause && loser != null && loser.gameObject.activeSelf) StartCoroutine(CarryOff(loser));
                if (HeroInRing)
                {
                    if (loser != null && loser.gameObject.activeSelf) StartCoroutine(CarryOff(loser));
                    StartHeroFight();
                    break;
                }
                if (timer >= winnerPause + 1.2f)
                {
                    phase = Phase.Challenge; timer = 0f;
                    Banner(Name(winner) + " CHALLENGES YOU!", "Nouse kehään portaista", 4.5f);
                }
                break;

            case Phase.Challenge:
                SetHold(winner, true);
                if (HeroInRing) StartHeroFight();
                break;

            case Phase.HeroFight:
                PlayerController.Sparring = true;
                if (winner.SparKO) AfterWin(winner, "WTF-mestaruus on sinun", "Voitit " + Gen(winner) + " WTF-areenan kehässä Las Vegasissa.");
                break;

            case Phase.Brawl:
                BrawlUpdate();
                break;

            case Phase.HeroWon:
                if (timer >= 4f)
                {
                    foreach (var f in Fighters) if (f != null && f.gameObject.activeSelf && f.SparKO) StartCoroutine(CarryOff(f));
                    if (finale != null) foreach (var w in finale) if (w != null && w.fighters != null) foreach (var f in w.fighters) if (f != null && f.gameObject.activeSelf && f.SparKO) StartCoroutine(CarryOff(f));
                }
                break;

            case Phase.FinaleBreak:
                PlayerController.Sparring = true;
                if (!breakCarried && timer >= 1.2f)
                {
                    breakCarried = true;
                    foreach (var f in Fighters) if (f != null && f.gameObject.activeSelf) StartCoroutine(CarryOff(f));
                    if (waveIndex >= 0) foreach (var f in finale[waveIndex].fighters) if (f != null && f.gameObject.activeSelf) StartCoroutine(CarryOff(f));
                }
                if (timer >= 3.2f) StartWave(waveIndex + 1);
                break;

            case Phase.Finale:
                FinaleUpdate();
                break;

            case Phase.FinaleWait:
                if (HeroInRing) StartWave(waveIndex);
                break;
        }
    }

    void StartExhibition()
    {
        phase = Phase.Exhibition; timer = 0f;
        foreach (var f in Fighters) { f.Renew(exhibitionHealth); f.SparReset(); }
        fighterA.duelFoe = fighterB; fighterB.duelFoe = fighterA;
        SetHold(fighterA, false); SetHold(fighterB, false);
        fighterA.IsAwake = true; fighterB.IsAwake = true;
        LockRing(false);   // väliin saa mennä
        Banner(Name(fighterA) + "  VS  " + Name(fighterB), "Näytösottelu – voit mennä väliin", 3f);
    }

    void EndExhibition(Enemy w)
    {
        winner = w; loser = Other(w);
        phase = Phase.Victory; timer = 0f;
        winner.duelFoe = null; loser.duelFoe = null;
        SetHold(winner, true);
        Banner("KO!", Name(winner) + " WINS", winnerPause);
    }

    void StartHeroFight()
    {
        phase = Phase.HeroFight; timer = 0f;
        LockRing(true);
        winner.Renew(challengeHealth); winner.SparReset();
        winner.duelFoe = null;
        SetHold(winner, false); winner.IsAwake = true;
        PlayerController.Sparring = true;
        Banner("FIGHT!", null, 1.6f);
    }

    // ---------------- väliin meno: kaikki kaikkia vastaan ----------------

    void StartBrawl()
    {
        phase = Phase.Brawl; timer = 0f;
        LockRing(true);
        koTime[0] = koTime[1] = -1f;
        retargetAt[0] = retargetAt[1] = 0f;
        PlayerController.Sparring = true;
        Banner("BRAWL!", "Kaikki kaikkia vastaan", 2.2f);
    }

    void BrawlUpdate()
    {
        PlayerController.Sparring = true;
        var hero = Players.Primary;
        var fs = Fighters;
        for (int i = 0; i < 2; i++)
        {
            var f = fs[i];
            if (!Standing(f))
            {
                if (f != null && f.gameObject.activeSelf && f.SparKO)
                {
                    if (koTime[i] < 0f) { koTime[i] = Time.time; f.duelFoe = null; lastDown = f; Banner("KO!", Name(f) + " IS DOWN", 2f); }
                    else if (Time.time - koTime[i] > 3f) StartCoroutine(CarryOff(f));
                }
                continue;
            }
            SetHold(f, false); f.IsAwake = true;
            if (Time.time < retargetAt[i] && (f.duelFoe == null || Standing(f.duelFoe))) continue;
            retargetAt[i] = Time.time + Random.Range(brawlRetarget.x, brawlRetarget.y);
            // kohde: toinen ottelija (jos pystyssä) tai hero; lähempi voittaa, hero hieman houkuttelevampi, vähän satunnaisuutta
            var o = Other(f);
            Vector3 me = f.transform.position;
            float dOther = Standing(o) ? Mathf.Abs(o.transform.position.x - me.x) + 2f * Mathf.Abs(o.transform.position.y - me.y) : float.MaxValue;
            float dHero = hero != null ? (Mathf.Abs(hero.transform.position.x - me.x) + 2f * Mathf.Abs(hero.transform.position.y - me.y)) * brawlHeroBias * Random.Range(0.75f, 1.25f) : float.MaxValue;
            f.duelFoe = dOther < dHero ? o : null;
        }
        if (!Standing(fighterA) && !Standing(fighterB))
            AfterWin(lastDown, "Kaadoit molemmat", "Menit väliin WTF-areenan näytösotteluun Las Vegasissa ja kaadoit sekä Marcusin että Deaconin.");
    }

    /// Viimeisenä pystyssä ollut vastus (kaksintaistelun voittaja tai rähinässä viimeksi kaatunut) pudottaa Muurin lipun.
    void HeroWins(Enemy last, string subText, string clueText)
    {
        phase = Phase.HeroWon; timer = 0f;
        PlayerController.Sparring = false;
        foreach (var f in Fighters) if (f != null) { f.duelFoe = null; SetHold(f, true); }
        LockRing(false);
        Banner("YOU WIN!", subText, 4f);
        if (!string.IsNullOrEmpty(championClue)) Clues.Add(championClue, "WTF-mestaruus", clueText, null, false);
        if (dropWallTicket && !Clues.Has(Clues.WallTicket))
        {
            string who = last != null ? Gen(last) : "Vastustajan";
            Clues.Add(Clues.WallTicket, "Muurin lippu", who + " taskusta putosi lippu Kiinan muurille. Maailmanpallo (F8 / kartta-nappi) vie sinne.");
            if (last != null) GameHUD.Popup(Loc.T("MUURIN LIPPU"), last.transform.position + Vector3.up * 3f, new Color(1f, 0.9f, 0.35f));
            HitFx.PlayPickup(true);
        }
    }

    void OnHeroDefeated(PlayerController hero)
    {
        if ((phase != Phase.HeroFight && phase != Phase.Brawl && phase != Phase.Finale) || hero == null) return;
        bool inFinale = phase == Phase.Finale;
        phase = Phase.HeroLost;
        StartCoroutine(inFinale ? FinaleLostRoutine(hero) : HeroLostRoutine(hero));
    }

    // ---------------- finaali: kovat vihut kehään aalloittain ----------------

    /// Voitto kehässä: jos finaali on määritelty, se alkaa ennen palkintoa.
    void AfterWin(Enemy last, string subText, string clueText)
    {
        if (finale != null && finale.Length > 0 && !finaleDone)
        {
            finaleLast = last; finaleSub = subText; finaleClue = clueText;
            waveIndex = -1; BeginBreak();
        }
        else HeroWins(last, subText, clueText);
    }

    void BeginBreak()
    {
        phase = Phase.FinaleBreak; timer = 0f; breakCarried = false;
        LockRing(true); PlayerController.Sparring = true;
        var h = Players.Primary;
        if (h != null) h.health = Mathf.Min(h.maxHealth, h.health + Mathf.RoundToInt(h.maxHealth * 0.35f));   // pieni huilahdus aaltojen välissä
        var next = finale[waveIndex + 1];
        Banner(next.title, next.sub, 3f);
    }

    void StartWave(int i)
    {
        waveIndex = i; phase = Phase.Finale; timer = 0f;
        LockRing(true); PlayerController.Sparring = true;
        koSeen.Clear();
        var w = finale[i];
        for (int k = 0; k < w.fighters.Length; k++)
        {
            var f = w.fighters[k]; if (f == null) continue;
            f.gameObject.SetActive(true); f.enabled = true;
            foreach (var r in f.GetComponentsInChildren<SpriteRenderer>(true)) { var c = r.color; c.a = 1f; r.color = c; }
            f.sparring = true; f.sparBelt = false; f.stayOnLevel = true; f.duelFoe = null;
            f.Renew(f.maxHealth); f.SparReset();
            Vector2 p = k < w.spots.Length ? w.spots[k] : cornerB;
            f.transform.position = new Vector3(p.x, p.y, 0f);
            var h = Players.Primary;
            f.FacingRight = h != null && h.transform.position.x > p.x;
            f.IsAwake = true;
        }
        Banner("FIGHT!", null, 1.6f);
    }

    void FinaleUpdate()
    {
        PlayerController.Sparring = true;
        var w = finale[waveIndex];
        bool allDown = true;
        foreach (var f in w.fighters)
        {
            if (f == null || !f.gameObject.activeSelf) continue;
            if (f.SparKO) { if (koSeen.Add(f)) { finaleLast = f; Banner("KO!", Name(f) + " IS DOWN", 1.6f); } }
            else allDown = false;
        }
        if (!allDown) return;
        if (waveIndex + 1 < finale.Length) BeginBreak();
        else { finaleDone = true; HeroWins(finaleLast, finaleSub, finaleClue); }
    }

    IEnumerator FinaleLostRoutine(PlayerController hero)
    {
        PlayerController.Sparring = false;
        var w = finale[waveIndex];
        Enemy near = null;
        foreach (var f in w.fighters)
            if (Standing(f) && (near == null || Mathf.Abs(f.transform.position.x - hero.transform.position.x) < Mathf.Abs(near.transform.position.x - hero.transform.position.x))) near = f;
        hero.SparKnockOut(near != null ? near.transform.position.x : hero.transform.position.x + 1f);
        Banner("YOU LOSE", near != null ? Name(near) + " WINS" : null, 3.5f);
        yield return new WaitForSecondsRealtime(1.2f);
        hero.enabled = false;
        yield return new WaitForSecondsRealtime(1.6f);
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime) { ScreenFader.Alpha = t / 0.5f; yield return null; }
        ScreenFader.Alpha = 1f;
        var pos = new Vector3(heroWakeSpot.x, heroWakeSpot.y, 0f);
        hero.TeleportTo(pos);
        hero.enabled = true;
        hero.health = Mathf.Max(hero.health, hero.maxHealth / 2);
        if (CameraFollow.Instance != null) CameraFollow.Instance.SnapTo(pos.x);
        foreach (var f in w.fighters) if (f != null) f.gameObject.SetActive(false);   // aalto alkaa alusta, kun hero nousee kehään
        LockRing(false);
        yield return new WaitForSecondsRealtime(0.15f);
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime) { ScreenFader.Alpha = 1f - t / 0.4f; yield return null; }
        ScreenFader.Alpha = 0f;
        timer = 0f; phase = Phase.FinaleWait;
        Banner("THEY WAIT", "Nouse kehään uudelleen", 3f);
    }

    IEnumerator HeroLostRoutine(PlayerController hero)
    {
        PlayerController.Sparring = false;
        var standing = System.Array.FindAll(Fighters, Standing);
        foreach (var f in Fighters) if (f != null) { f.duelFoe = null; SetHold(f, true); }
        Enemy near = null;
        foreach (var f in standing)
            if (near == null || Mathf.Abs(f.transform.position.x - hero.transform.position.x) < Mathf.Abs(near.transform.position.x - hero.transform.position.x)) near = f;
        hero.SparKnockOut(near != null ? near.transform.position.x : hero.transform.position.x + 1f);
        Banner("YOU LOSE", standing.Length == 1 ? Name(standing[0]) + " WINS" : null, 3.5f);
        yield return new WaitForSecondsRealtime(1.2f);
        hero.enabled = false;
        yield return new WaitForSecondsRealtime(1.6f);
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime) { ScreenFader.Alpha = t / 0.5f; yield return null; }
        ScreenFader.Alpha = 1f;
        var pos = new Vector3(heroWakeSpot.x, heroWakeSpot.y, 0f);
        hero.TeleportTo(pos);
        hero.enabled = true;
        hero.health = Mathf.Max(hero.health, hero.maxHealth / 2);
        if (CameraFollow.Instance != null) CameraFollow.Instance.SnapTo(pos.x);
        foreach (var f in Fighters) if (f != null && f.gameObject.activeSelf && f.SparKO) StartCoroutine(CarryOff(f));   // kanveesiin jääneet viedään pois
        foreach (var f in standing) { f.WarHeal(); f.SparReset(); Place(f, f == fighterA ? cornerA : cornerB, f == fighterA); }
        LockRing(false);
        yield return new WaitForSecondsRealtime(0.15f);
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime) { ScreenFader.Alpha = 1f - t / 0.4f; yield return null; }
        ScreenFader.Alpha = 0f;
        timer = 0f;
        if (standing.Length >= 2) StartExhibition();   // molemmat pystyssä: näytös alkaa alusta
        else if (standing.Length == 1)
        {
            winner = standing[0]; loser = Other(winner);
            phase = Phase.Challenge;
            Banner(Name(winner) + " WAITS", "Nouse kehään uudelleen", 3f);
        }
        else phase = Phase.HeroWon;
    }

    /// Kanveesiin jäänyt ottelija viedään pois (häivytys).
    IEnumerator CarryOff(Enemy f)
    {
        if (f == null || !f.enabled) yield break;   // jo menossa
        f.enabled = false;   // Enemy värittää kehon joka ruudulla: pysäytetään, jotta häivytys näkyy
        var rs = f.GetComponentsInChildren<SpriteRenderer>();
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            foreach (var r in rs) if (r != null) { var c = r.color; c.a = 1f - t / 0.8f; r.color = c; }
            yield return null;
        }
        f.gameObject.SetActive(false);
    }

    void OnGUI()
    {
        if (banner == null || Time.unscaledTime > bannerUntil) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            subStyle = new GUIStyle(style) { fontStyle = FontStyle.Bold };
        }
        style.fontSize = Mathf.RoundToInt(Screen.height * 0.05f);   // pieni ja ylhäällä: ei peitä ottelua
        subStyle.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);
        float a = Mathf.Clamp01((Time.unscaledTime - bannerStart) / 0.3f) * Mathf.Clamp01((bannerUntil - Time.unscaledTime) / 0.4f);
        GUI.depth = -300;
        var r = new Rect(Screen.width * 0.25f, Screen.height * 0.02f, Screen.width * 0.5f, Screen.height * 0.075f);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.8f * a);
        GUI.Label(new Rect(r.x + 4f, r.y + 5f, r.width, r.height), banner, style);
        style.normal.textColor = new Color(1f, 0.82f, 0.2f, a);
        GUI.Label(r, banner, style);
        if (!string.IsNullOrEmpty(sub))
        {
            var r2 = new Rect(Screen.width * 0.25f, r.yMax - Screen.height * 0.005f, Screen.width * 0.5f, Screen.height * 0.04f);
            subStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f * a);
            GUI.Label(new Rect(r2.x + 3f, r2.y + 3f, r2.width, r2.height), sub, subStyle);
            subStyle.normal.textColor = new Color(1f, 1f, 1f, a);
            GUI.Label(r2, sub, subStyle);
        }
    }
}
