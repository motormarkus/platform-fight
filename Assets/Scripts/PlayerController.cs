using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Beat 'em up -pelaaja.
/// Liikkuu kadun tasolla (x = vasen/oikea, y = syvyys), hyppää erillisellä korkeusakselilla
/// ja soittaa ruutuanimaatioita leikatuista sprite sheeteistä.
/// </summary>
public class PlayerController : MonoBehaviour, IBottleHolder
{
    [Header("Spritet (raahaa kaikki leikatut spritet, järjestys korjataan automaattisesti)")]
    public Sprite[] idleSprites;     // idle.png: 6 kuvaa
    public Sprite[] actionSprites;   // hahmo_spritesheet.png: 19 kuvaa

    [Header("Viittaukset")]
    public SpriteRenderer body;      // lapsi "Visual"
    public SpriteRenderer shadow;    // lapsi "Shadow" (varjo luodaan koodilla jos tyhjä)

    [Header("Liike")]
    public float moveSpeedX = 3.5f;
    public float moveSpeedY = 2f;
    public float minDepthY = -3.5f;
    public float maxDepthY = -0.5f;
    [Tooltip("Pois päältä = ukko liukuu idle-animaatiolla. Päällä = käytetään juoksun 3 kuvaa.")]
    public bool useRunFramesWhenMoving = false;
    [Tooltip("Kävelyn kuvat (kavely.png). Jos tyhjä, käytetään yllä olevaa valintaa.")]
    public Sprite[] walkSprites;
    public float walkFrameTime = 0.11f;

    [Header("Juoksu (Shift / ohjaimen RB)")]
    [Tooltip("Juoksun kuvat (juoksu.png).")]
    public Sprite[] runSprites;
    public float runSpriteFrameTime = 0.075f;
    [Tooltip("Kuinka monta kertaa kävelyä nopeammin juostaan sivusuunnassa.")]
    public float runSpeedMultiplier = 2f;
    [Tooltip("Syvyyssuunnan nopeuskerroin juostessa.")]
    public float runDepthMultiplier = 1.2f;

    [Header("Jalkakäytävä (kynnys)")]
    [Tooltip("Onko kentässä korotettu jalkakäytävä.")]
    public bool useSidewalk = true;
    [Tooltip("Syvyys (y), josta jalkakäytävä alkaa: tätä ylempänä (seinän puolella) ollaan jalkakäytävällä.")]
    public float curbDepthY = -1.20f;
    [Tooltip("Kuinka paljon jalkakäytävä on ajorataa korkeammalla (yksikköä).")]
    public float sidewalkHeight = 0.42f;
    [Tooltip("Kuinka nopeasti kynnyksen yli astutaan (sekuntia).")]
    public float stepTime = 0.07f;

    [Header("Hyppy")]
    [Tooltip("Hypyn lähtönopeus. Korkeus = nopeus² / (2 × painovoima): 12.5 → n. 2.6 yksikköä.")]
    public float jumpVelocity = 12.5f;
    public float gravity = 30f;
    float AirTimeScale => Mathf.Sqrt(Area.Current != null ? Area.Current.gravityScale : 1f);   // heikossa painovoimassa ilmaliikkeet (saksipotku, hyppypotku) hidastuvat samassa suhteessa kuin hyppy
    float G => gravity * (Area.Current != null ? Area.Current.gravityScale : 1f);
    public float jumpSquatTime = 0.08f;
    public float landingTime = 0.14f;

    [Header("Hyökkäykset")]
    public float kickTime = 0.38f;

    [Header("Lyöntikombo (hakkaa lyöntinappia)")]
    [Tooltip("Kombon iskut järjestyksessä. Täytä valikosta Beat em up → 3. Päivitä lyöntikombo.")]
    public ComboHit[] punchCombo =
    {
        new ComboHit { name = "Jab",       windupTime = 0.04f, frame = 8, duration = 0.16f, lunge = 0.18f },
        new ComboHit { name = "Takasuora", windupTime = 0.05f, frame = 8, duration = 0.20f, lunge = 0.26f },
        new ComboHit { name = "Jab",       windupTime = 0.04f, frame = 8, duration = 0.16f, lunge = 0.18f },
        new ComboHit { name = "Uppercut",  windupTime = 0.06f, frame = 8, duration = 0.30f, lunge = 0.30f, knockdown = true },
    };
    [Tooltip("Kuinka aikaisin iskun aikana seuraava painallus jo hyväksytään (0 = heti, 1 = vasta lopussa).")]
    [Range(0f, 1f)] public float comboInputFrom = 0.25f;
    [Tooltip("Pieni tauko kombon viimeisen iskun jälkeen ennen kuin voi taas liikkua.")]
    public float comboRecovery = 0.12f;

    [Header("Kestävyys")]
    public int maxHealth = 100;
    [HideInInspector] public int health;

    [Header("Stamina")]
    public float maxStamina = 100f;
    [HideInInspector] public float stamina;
    [Tooltip("Hyppy (myös saksipotkun hyppy) kuluttaa tämän verran.")]
    public float jumpStamina = 12f;
    [Tooltip("Erikoisliike (tuulimylly) kuluttaa tämän verran.")]
    public float specialStamina = 30f;
    [Tooltip("Pusku kuluttaa tämän verran.")]
    public float pushStamina = 15f;
    [Tooltip("Laatikon tai tynnyrin heitto kuluttaa tämän verran (heitto onnistuu aina, stamina voi mennä nollaan).")]
    public float throwStamina = 15f;
    [Tooltip("Juoksu kuluttaa sekunnissa.")]
    public float runStaminaPerSecond = 7f;
    [Tooltip("Palautuu sekunnissa (hitaasti), kun staminaa ei ole hetkeen käytetty.")]
    public float staminaRegenPerSecond = 3f;
    public float staminaRegenWait = 1.5f;
    float staminaRest;
    /// Milloin viimeksi yritettiin liikettä ilman staminaa (HUD vilkuttaa mittaria).
    public float StaminaEmptyTime { get; private set; } = -10f;

    /// Kuluttaa staminaa, jos sitä on tarpeeksi. Palauttaa, onnistuiko.
    public bool UseStamina(float cost)
    {
        if (Boosted || PieWar.Active || Skating) return true;   // pärinä, piirakkasota ja lauta: stamina ei kulu
        if (ChainArmor) return true;   // käynnissä olevan kombon liikkeet eivät kuluta staminaa (kombo pääsee läpi, vaikka stamina olisi vähissä)
        if (stamina < cost) { StaminaEmptyTime = Time.time; return false; }
        stamina -= cost;
        staminaRest = staminaRegenWait;
        return true;
    }

    /// Staminan lisäys (Sohvin tuotteet, energiajuoma). Palauttaa todellisen lisäyksen.
    public int AddStamina(float amount)
    {
        float before = stamina;
        stamina = Mathf.Min(maxStamina, stamina + amount);
        return Mathf.RoundToInt(stamina - before);
    }

    void UpdateStamina(float dt)
    {
        if (Skating) { stamina = Mathf.Min(maxStamina, stamina + staminaRegenPerSecond * dt); staminaRest = 0f; return; }   // laudalla stamina palautuu eikä kulu
        if (running && Clues.Has(ShopCounter.TurboClueId)) return;   // Turbokengät (panttikonttori, 2000 mk): juoksu ei kuluta staminaa
        if (running && (Boosted || PieWar.Active)) return;   // piirakkasodassa juoksu ei kuluta staminaa (ehtii hakea piirakoita)
        if (running)
        {
            stamina = Mathf.Max(0f, stamina - runStaminaPerSecond * dt);
            staminaRest = staminaRegenWait;
            return;
        }
        if (staminaRest > 0f) { staminaRest -= dt; return; }
        stamina = Mathf.Min(maxStamina, stamina + staminaRegenPerSecond * (Clues.Has(CandiTraining.TrainedId) ? 1.1f : 1f) * dt);
    }
    [Tooltip("Ei käytössä: elämät poistettiin, vain yksi energiapalkki. Kun energia loppuu, peli päättyy.")]
    public int lives = 1;
    [Tooltip("Rahat (markat): vihollisista putoaa, klubin baarissa voi ostaa.")]
    public int money;
    [Tooltip("Suoja-aika (s) elämän menettämisen jälkeen.")]
    public float respawnInvulnerable = 2.5f;
    public float hurtTime = 0.35f;
    [Tooltip("Pelaajan omat kipuäänet (valinnainen).")]
    public AudioClip[] hurtSounds;

    [Header("Potkujen osumat")]
    public int kickDamage = 10;
    public float kickReach = 1.9f;
    public int jumpKickDamage = 12;
    public float jumpKickReach = 1.9f;
    [Tooltip("Kuinka lähellä syvyyssuunnassa vihollisen pitää olla, jotta isku osuu.")]
    public float attackDepth = 0.4f;

    [Header("Saksipotku (hyppy + K): kaksi potkua ilmassa vuorojaloin")]
    [Tooltip("saksipotku.png: 8 kuvaa (0 asento, 1 ponnistus, 2 nousu, 3 1. potku, 4 vaihto, 5 2. potku, 6 lasku, 7 asento).")]
    public Sprite[] scissorSprites;
    public float scissorFrameTime = 0.06f;
    [Tooltip("Kuinka kauan kumpaakin potkua pidetään (osuma-aika).")]
    public float scissorKickHold = 0.12f;
    public int scissorDamage1 = 8;
    public int scissorDamage2 = 12;
    public float scissorReach = 2.1f;
    [Tooltip("Painovoiman kerroin potkujen aikana: ukko leijuu hetken, jotta molemmat potkut ehtivät.")]
    [Range(0.1f, 1f)] public float scissorGravityScale = 0.5f;
    [Tooltip("Ponnistuksen nopeus maasta (eteen-ylös + K). 8 = n. 1.6 yksikön loikka; tavallinen hyppy on Jump Velocity.")]
    public float scissorJumpVelocity = 8f;
    [Tooltip("Maasta: eteen-ylös (vino) + K. Aikaikkuna vinosta potkuun (s).")]
    public float scissorInputWindow = 0.25f;
    bool scissor;           // saksipotku käynnissä ilmassa
    bool scissorJump;       // ponnistus maasta saksipotkuun (eteen-ylös + K)
    bool landedFromScissor;
    bool comboScissor, comboFinisherQueued;   // kombossa saksipotku (eteen-ylös + K) ennen viimeistä kaatavaa potkua
    bool comboScissorQueued;
    /// Eteen-ylös + potku juuri painettu (saksipotkun liike).
    bool ScissorMotion(bool kickPressed) => kickPressed && Time.time - upFwdTime <= scissorInputWindow && HasScissor;
    float upFwdTime = -10f, upFwdDir = 1f;
    float prevMoveX, lastTapTime = -9f, lastTapDir, dashArmedUntil = -9f, dashDir;
    bool kneeDashHit;

    [Header("Liukupolvi (kaksi kertaa eteenpäin + potku)")]
    public float doubleTapWindow = 0.3f;
    public float kneeDashSpeed = 11f, kneeDashSlideTime = 0.32f;
    public int kneeDashDamage = 20;
    public float kneeDashReach = 1.5f;
    float scissorTime;
    bool scissorHit1, scissorHit2;

    [Header("Sivupotku (etupotku, potkukombon keskimmäinen)")]
    public Sprite[] sideKickSprites;
    public float sideKickFrameTime = 0.06f;
    [Tooltip("Kuva, jossa jalka on ojennettuna (0 = ensimmäinen).")]
    public int sideKickImpactFrame = 3;
    [Tooltip("Kuinka kauan ojennettu jalka pidetään (osuma-aika).")]
    public float sideKickImpactHold = 0.14f;
    public int sideKickDamage = 12;
    public float sideKickReach = 2.5f;
    [Tooltip("Sheetissä kuvat on siirretty vasemmalle, jotta potku mahtuu ruutuun (yksikköä); korjataan tässä.")]
    public float sideKickArtOffset = 0.43f;

    [Header("Potkukombo (hakkaa K): matala potku → etupotku (sivupotku) → korkea potku")]
    [Tooltip("korkea_potku.png: 6 kuvaa (0 asento, 1–2 nosto, 3 potku, 4 lasku, 5 asento).")]
    public Sprite[] hiKickSprites;
    public float hiKickFrameTime = 0.05f;
    public int hiKickImpactFrame = 3;
    public float hiKickImpactHold = 0.14f;
    public int hiKickDamage = 10;
    public float hiKickReach = 2.1f;
    [Tooltip("Sheetissä kuvat on siirretty vasemmalle, jotta potku mahtuu ruutuun (yksikköä); korjataan tässä.")]
    public float hiKickArtOffset = 0.64f;
    [Tooltip("Kaataako kombon viimeinen potku (korkea potku) vihollisen.")]
    public bool kickFinisherKnockdown = true;
    [Header("Liuku eteenpäin iskun aikana (yksikköä), antaa iskuille painoa")]
    public float hiKickLunge = 0.22f;
    public float sideKickLunge = 0.3f;
    public float lowKickLunge = 0.2f;
    int kickComboIndex;     // 0 matala, 1 etupotku, 2 korkea
    bool kickQueued;

    [Header("Flurry: J, J, K, K (iskut katkaistaan heti osuman jälkeen)")]
    [Tooltip("Monennesta lyönnistä alkaen potku ketjuttuu flurryksi (1 = toinen lyönti, eli J, J, K).")]
    public int flurryFromPunch = 1;
    [Tooltip("Flurryssa isku katkaistaan näin pian osumakuvan alun jälkeen (s), palautusta ei odoteta.")]
    public float flurryCancelAfterImpact = 0.06f;
    bool flurry;            // ketju käynnissä: lyönneistä potkuihin, korkea potku ilman nostoa
    bool flurryKickQueued;  // lyönnin aikana painettiin potkua

    [Header("Erikoisliike: pyörähdyspotku (L / ohjaimen R3), osuu joka suuntaan")]
    public Sprite[] specialSprites;
    public float specialFrameTime = 0.055f;
    public int specialDamage = 16;
    [Tooltip("Tuulimylly: osuu uudestaan tämän välein (s). 0 = vain kerran.")]
    public float specialHitEvery = 0f;
    int specialRound = -1;
    [Tooltip("Ulottuvuus molempiin suuntiin (yksikköä).")]
    public float specialReach = 2.4f;
    [Tooltip("Aikaikkuna, jolloin potkut osuvat (s liikkeen alusta): ensin taakse, sitten eteen.")]
    public float specialHitFrom = 0.30f;
    public float specialHitTo = 0.88f;

    [Header("Pusku (U / ohjaimen RT, tai lyönti suojauksesta): työntää vihollisen kumoon")]
    [Tooltip("pusku.png: 6 kuvaa (0 asento, 1–2 vauhti, 3 pusku, 4–5 paluu).")]
    public Sprite[] pushSprites;
    public float pushFrameTime = 0.06f;
    [Tooltip("Kuva, jossa olkapää osuu (0 = ensimmäinen).")]
    public int pushImpactFrame = 3;
    [Tooltip("Kuinka kauan osumakuvaa pidetään.")]
    public float pushImpactHold = 0.14f;
    public int pushDamage = 8;
    public float pushReach = 1.6f;
    [Tooltip("Kuinka paljon ukko syöksyy eteenpäin puskun aikana (yksikköä).")]
    public float pushLunge = 0.45f;
    [Tooltip("Syöksyn kesto (s). 0 = osumahetkeen asti; kärrynpyörässä koko pyörähdyksen ajan.")]
    public float pushLungeTime = 0f;

    [Header("Suojaus (pidä I / ohjaimen LT)")]
    [Tooltip("suojaus.png: 5 kuvaa (0 asento, 1 nosto, 2 suoja, 3 lasku, 4 asento).")]
    public Sprite[] blockSprites;
    [Tooltip("Kädet nousevat suojaan (s). Suoja on voimassa heti painalluksesta.")]
    public float blockRaiseTime = 0.06f;
    [Tooltip("Aika per kuva, kun kädet lasketaan.")]
    public float blockLowerFrameTime = 0.06f;
    [Tooltip("Kuinka kauan torjuttu isku pitää suojassa (s).")]
    public float blockStunTime = 0.2f;
    [Tooltip("Torjutun iskun työntö taaksepäin (yksikköä/s).")]
    public float blockPushback = 1.8f;
    [Tooltip("Osuus vahingosta, joka menee suojan läpi (0 = ei mitään).")]
    [Range(0f, 1f)] public float blockDamageFactor = 0f;
    bool blockReleasing;
    float blockReleaseTime, blockStun;

    [Header("Vastaheitto (O / ohjaimen oikean tatin painallus): nappaa lyövästä kädestä ja heittää")]
    [Tooltip("heitto.png: 8 kuvaa (0 kurotus, 1 ote, 2 veto, 3 kädet ristissä, 4 olan yli, 5 heitto, 6 jälkiliike, 7 asento).")]
    public Sprite[] counterThrowSprites;
    [Tooltip("Kuinka kauan kurotus nappaa kiinni (s). Painettava juuri ennen kuin lyönti osuu.")]
    public float catchWindowTime = 0.5f;
    [Tooltip("Haymakerin kiinniotto: kurotus enintään näin kauan ennen kuin käsi lähtee (tiukempi kuin tavallisissa lyönneissä).")]
    public float haymakerCatchWindow = 0.22f;
    [Tooltip("Ohi menneen kurotuksen palautus (s), jonka aikana olet altis.")]
    public float catchMissRecovery = 0.25f;
    [Tooltip("Aika per heittokuva.")]
    public float counterThrowFrameTime = 0.11f;
    [Tooltip("Kuinka kauan jälkiliikettä pidetään heiton jälkeen.")]
    public float counterThrowEndHold = 0.3f;
    public int counterThrowDamage = 20;
    [Tooltip("Lentonopeus selän taakse (yksikköä/s).")]
    public float counterThrowSpeed = 9f;
    [Tooltip("Niskalenkin lennon nousunopeus (pieni = matala ja nopea isku maahan).")]
    public float counterThrowUp = 9f;
    [Tooltip("Niskalenkissä hero liukuu heiton aikana näin paljon eteenpäin (yksikköä).")]
    public float counterThrowSlide = 0.8f;
    [Tooltip("Irtoamishetken singahdus (yksikköä/s): vihu lähtee otteesta heti tällä vauhdilla.")]
    public float throwReleaseBurst = 19f;
    [Tooltip("Heitetty vihu kiihtyy lennossa (yksikköä/s²): niskalenkki, kuperkeikka ja kombon heitto.")]
    public float throwFlightAccel = 32f;
    [Tooltip("Lennon enimmäisvauhti kiihtymisen jälkeen (yksikköä/s).")]
    public float throwFlightMaxSpeed = 27f;
    [Tooltip("Maahan tömähtäneen vihun liukuvauhti selällään (yksikköä/s); kaataa tiellä olevat.")]
    public float throwLandSlideSpeed = 10f;
    [Tooltip("Liu'un hidastuvuus (yksikköä/s²): pienempi = pidempi liuku.")]
    public float throwLandSlideDecel = 15f;

    [Tooltip("Kuperkeikkaheiton kantaman kerroin (1 = entinen; pienempi = lyhyempi, ei lennä ruudusta ulos).")]
    // vakioita (ei Inspectorissa), jotta tallennettu scene ei ylikirjoita arvoja
    const float monkeyFlipRangeScale = 0.4f;    // kuperkeikkaheiton kantaman kerroin (1 = alkuperäinen)
    const float monkeyFlipHeightScale = 2.0f;   // kuperkeikkaheiton nousun kerroin
    const float neckThrowRangeScale = 0.55f;    // niskalenkin ja kombon heiton kantaman kerroin

    [Header("Kuperkeikkaheitto isoille vastuksille (Kovis): sama nappi, valitaan automaattisesti")]
    [Tooltip("kuperkeikka.png: 8 kuvaa (0 ote, 1 kyykky, 2 istahdus, 3 selälleen, 4 jalat vatsaan, 5 potku pään yli, 6–7 makaa). Lopuksi kip-up.")]
    public Sprite[] monkeyFlipSprites;
    public float monkeyFlipFrameTime = 0.1f;
    [Tooltip("Kuinka kauan maataan viimeisessä kuvassa ennen kip-upia.")]
    public float monkeyFlipEndHold = 0.25f;
    public int monkeyFlipDamage = 26;
    [Tooltip("Lentonopeus pään yli taakse (yksikköä/s).")]
    public float monkeyFlipSpeed = 12f;
    [Tooltip("Lennon nousunopeus ylöspäin (suurempi = korkeampi ja pidempi kaari).")]
    public float monkeyFlipUp = 10f;
    Enemy heldEnemy;
    bool counterReleased;
    bool monkeyFlip;     // käynnissä oleva vastaheitto on kuperkeikka

    [Header("Tuoli (kiinniotto: käteen, lyönti: lyö, potku: heitto)")]
    [Tooltip("tuoli_nosto.png: 0–2 nosto, 3–9 lyönti joka menee ohi (palaa pitoon).")]
    public Sprite[] chairPickSprites;
    [Tooltip("tuoli_pito.png: pito (silmukka).")]
    public Sprite[] chairHoldSprites;
    [Tooltip("tuoli_kavely.png: kävely tuoli kädessä (vapaaehtoinen).")]
    public Sprite[] chairWalkSprites;
    [Tooltip("tuoli_lyonti.png: 0–1 pito, 2 yläkautta, 3 isku, 4–9 hajoaa ja paluu asentoon.")]
    public Sprite[] chairSmashSprites;
    [Tooltip("tuoli_heitto.png: 0–4 nosto pään yli, 5 irti, 6–9 paluu.")]
    public Sprite[] chairThrowSprites;
    [Tooltip("tuolilyonti.png (videosta, vapaaehtoinen): sivuttainen swing 11 kuvaa, osuma kuvassa 9. Käytetään tuoli_nosto 3–9:n sijaan.")]
    public Sprite[] chairSwingSprites;
    [Tooltip("tuolilyonti_tyhja.png: osuman jälkeen tyhjin käsin (tuoli hajosi).")]
    public Sprite[] chairSwingBareSprites;
    // tuolinheitto kiihtyy: nosto, hetken pito pään takana, nopea heitto (lähtö kuvan 6 alussa) ja jälkiliike
    static readonly float[] ChairThrowTimes = { 0.09f, 0.08f, 0.08f, 0.14f, 0.035f, 0.05f, 0.06f, 0.07f, 0.07f, 0.07f };
    public float chairFrameTime = 0.07f;
    public int chairDamage = 26;
    public float chairReach = 3.6f;
    [Header("Pannu (Rocco ja Ruby)")]
    public Sprite[] panSwingSprites;
    public Sprite[] panWalkSprites;
    public Sprite[] panIdleSprites;
    bool HasPanWalkArt => panWalkSprites != null && panWalkSprites.Length == (AppliedCharacter == 1 ? 30 : 24);
    int PanWalkFrame()
    {
        if (!moving) return 0;
        if (AppliedCharacter != 1) return (int)(stateTime * 24f) % panWalkSprites.Length;
        // The five near-identical poses around the loop join need less screen time.
        float phase = Mathf.Repeat(stateTime, 25f / 24f + 5f / 40f);
        for (int i = 0; i < 30; i++)
        {
            float duration = i < 2 || i >= 27 ? 1f / 40f : 1f / 24f;
            if (phase < duration) return i;
            phase -= duration;
        }
        return 0;
    }

    public Sprite[] panThrowSprites;
    static readonly float[] RoccoPanThrowTimes = { 0.09f, 0.10f, 0.09f, 0.055f, 0.07f, 0.10f, 0.12f };
    static readonly float[] RubyPanThrowTimes = { 0.07f, 0.08f, 0.08f, 0.07f, 0.055f, 0.06f, 0.08f, 0.08f, 0.10f };
    float[] PanThrowTimes => AppliedCharacter == 1 ? RubyPanThrowTimes : RoccoPanThrowTimes;
    bool HasPanThrowArt => panThrowSprites != null && panThrowSprites.Length == PanThrowTimes.Length;
    public float panFrameTime = 0.065f, panReach = 3.6f;
    static readonly float[] RoccoPanSwingTimes = BuildRoccoPanSwingTimes();
    static float[] BuildRoccoPanSwingTimes()
    {
        var times = new float[51];
        for (int i = 0; i < times.Length; i++) times[i] = i < 14 ? .016f : i < 34 ? .018f : .020f;
        return times;
    }
    static readonly float[] RubyPanSwingTimes = BuildRubyPanSwingTimes();
    static float[] BuildRubyPanSwingTimes()
    {
        var times = new float[49];
        for (int i = 0; i < times.Length; i++) times[i] = i < 15 ? .023f : i < 30 ? .018f : .040f;
        return times;
    }
    float[] PanSwingTimes => AppliedCharacter == 1 ? RubyPanSwingTimes : RoccoPanSwingTimes;
    float PanSwingImpactTime => ThrowPose.Start(PanSwingTimes, AppliedCharacter == 1 ? 22 : 20);
    bool PanSwingFinished => ThrowPose.Index(PanSwingTimes, stateTime) < 0;
    int PanSwingFrame()
    {
        int index = ThrowPose.Index(PanSwingTimes, stateTime);
        return index < 0 ? panSwingSprites.Length - 1 : index;
    }
    public int panDamage = 22;
    bool panResolved;
    bool HasPanArt => panSwingSprites != null && panSwingSprites.Length == (AppliedCharacter == 1 ? 49 : 51) && HasSmallItem;
    public void OnPanDropped()
    {
        // An ignored hit can still drop the prop during invulnerability.
        // Clear the weapon pose immediately, including its pan baked into the sprite.
        if (state == State.PanHold || state == State.PanSwing || state == State.PanPick || state == State.PanThrow)
        {
            Enter(State.Ground);
            // A hit freeze can skip the normal visual update for several frames.
            if (body != null) body.sprite = CurrentSprite();
        }
    }
    public bool CanHoldPan => state == State.PanHold || state == State.PanSwing || state == State.PanPick || state == State.PanThrow;
    public bool PanArtContainsWeapon => state == State.PanSwing || (state == State.PanHold && (!moving || HasPanWalkArt)) || (state == State.PanThrow && HasPanThrowArt);
    void LoadPanArt()
    {
        var swing = new System.Collections.Generic.List<Sprite>();
        var throwing = new System.Collections.Generic.List<Sprite>();
        var walking = new System.Collections.Generic.List<Sprite>();
        var idle = new System.Collections.Generic.List<Sprite>();
        string prefix = AppliedCharacter == 1 ? "ruby_pannu_" : "rocco_pannu_";
        foreach (var sprite in Resources.LoadAll<Sprite>("Pan"))
        {
            if (sprite.name.StartsWith(prefix + "isku_")) swing.Add(sprite);
            else if (sprite.name.StartsWith(prefix + "heitto_")) throwing.Add(sprite);
            else if (sprite.name.StartsWith(prefix + "kavely_")) walking.Add(sprite);
            else if (sprite.name.StartsWith(prefix + "idle_")) idle.Add(sprite);
        }
        panWalkSprites = walking.ToArray(); SortByFrameNumber(panWalkSprites);
        panIdleSprites = idle.ToArray(); SortByFrameNumber(panIdleSprites);
        if (swing.Count == (AppliedCharacter == 1 ? 49 : 51)) { panSwingSprites = swing.ToArray(); SortByFrameNumber(panSwingSprites); }
        if (throwing.Count == PanThrowTimes.Length) { panThrowSprites = throwing.ToArray(); SortByFrameNumber(panThrowSprites); }
    }
    bool chairResolved;

    [Header("Biljardikeppi (kiinniotto: käteen, L2 irti: heitto)")]
    [Tooltip("keppi_idle.png: seisoo keppi kädessä (8 kuvaa). Nosto ja heitto pullon kuvista.")]
    public Sprite[] cueIdleSprites;
    [Tooltip("keppi_kavely.png: kävely keppi kädessä (10 kuvaa, videosta).")]
    public Sprite[] cueWalkSprites;
    [Tooltip("keppi_heitto.png: heitto (6 kuvaa: nosto pään yli, tähtäys, veto, irti kuvassa 4, jälkiliike).")]
    public Sprite[] cueThrowSprites;
    static readonly float[] CueThrowTimes = { 0.07f, 0.09f, 0.12f, 0.06f, 0.05f, 0.14f };
    bool HasCueThrowArt => cueThrowSprites != null && cueThrowSprites.Length >= CueThrowTimes.Length;
    [Tooltip("keppi_lyonti_a.png: huitaisu eteen (7 kuvaa, osuma kuvassa 4).")]
    public Sprite[] cueSwingASprites;
    [Tooltip("keppi_lyonti_b.png: paluuhuitaisu taakse (8 kuvaa, osuma kuvassa 1, kaataa), toisella lyöntinapin painalluksella.")]
    public Sprite[] cueSwingBSprites;
    public int cueDamage = 16, cueDamage2 = 20;
    public float cueReach = 3.6f;   // keppi on pitkä: osuu kauempaa (oli 3,0)
    float[] CueSwingATimes = { 0.05f, 0.06f, 0.05f, 0.04f, 0.04f, 0.12f, 0.1f };
    float[] CueSwingBTimes = { 0.04f, 0.04f, 0.04f, 0.05f, 0.06f, 0.08f, 0.08f, 0.1f };
    int cueAImpact = 4;
    float cueAEndTime = -9f;   // huitaisu A päättyi (myöhäinen 2. painallus vielä paluuhuitaisuksi)
    bool HasCue => cueIdleSprites != null && cueIdleSprites.Length > 0 && HasSmallItem;
    bool HasCueSwing => cueSwingASprites != null && cueSwingASprites.Length >= CueSwingATimes.Length && cueSwingBSprites != null && cueSwingBSprites.Length >= CueSwingBTimes.Length;
    bool cueReleased, cueHitDone, cueSecondQueued;

    /// Kepin isku: kuluttaa keppiä (10 osumaa, sitten katkeaa).
    void CueStrike(int damage, bool knockdown)
    {
        cueHitDone = true;
        if (AttackEnemies(cueReach, damage, knockdown, 2.0f))
        {
            if (CameraFollow.Instance != null) CameraFollow.Shake(0.08f, 0.12f);
            HitFx.PlayClip(Resources.Load<AudioClip>("Sfx/keppi_isku"), 1f);   // kepin läimäys
            Cue.UseHeld(transform.position + new Vector3(facingRight ? 1.4f : -1.4f, 0f, 0f));
        }
    }
    bool rubyChair;                 // Ruby: omat tuolisarjat (heilautus 8 kuvaa, osuma kuvassa 5)
    // Rubyn tuolilyönti videosta (7 kuvaa, sivuttainen swing): 0 pito, 1–2 tuoli taakse vaakatasoon, 3–4 taakse viety, 5 osuma (tuoli edessä vaakatasossa), 6 jälkiliike
    // heilautus kiihtyy: veto taakse rauhallisesti, sitten kuvat nopeutuvat osumaa kohti
    static readonly float[] RubyChairSwingTimes = { 0.055f, 0.05f, 0.055f, 0.04f, 0.028f, 0.12f, 0.1f };
    // Roccon tuolilyönti videosta (11 kuvaa): 0–1 pito, 2–4 tuoli taakse, 5–6 takana, 7 kääntyy, 8 tulossa, 9 osuma, 10 jälkiliike
    static readonly float[] RoccoChairSwingTimes = { 0.05f, 0.045f, 0.045f, 0.05f, 0.055f, 0.045f, 0.033f, 0.024f, 0.018f, 0.12f, 0.1f };
    bool VideoSwing => chairSwingSprites != null && chairSwingSprites.Length >= 6 && chairSwingBareSprites != null && chairSwingBareSprites.Length > 0;
    float[] SwingTimes => rubyChair ? RubyChairSwingTimes : RoccoChairSwingTimes;
    int SwingImpact => rubyChair ? 5 : 9;
    static readonly float[] RubyChairThrowTimes = { 0.07f, 0.07f, 0.08f, 0.09f, 0.13f, 0.05f, 0.04f, 0.2f };   // nosto, taakse, kyykky -> kiihtyvä veto, irti kuvassa 7
    bool HasChair => rubyChair || chairPickSprites != null && chairPickSprites.Length >= 10 && chairHoldSprites != null && chairHoldSprites.Length > 0
                     && chairSmashSprites != null && chairSmashSprites.Length >= 10 && chairThrowSprites != null && chairThrowSprites.Length >= 10;

    [Header("Pelastusrengas")]
    [Tooltip("rengas_otto.png: 6 kuvaa, otto telineestä (teline ja rengas piirretty kuviin).")]
    public Sprite[] ringTakeSprites;
    [Tooltip("rengas_heitto.png: 0 pito, 1–3 heilautus taakse, 4 eteen, 5 irti, 6–7 paluu.")]
    public Sprite[] ringThrowSprites;
    [Tooltip("rengas_lyonti.png: 0 pito, 1–3 nosto pään yli, 4 isku alas (rengas vihun päähän), 5–7 paluu.")]
    public Sprite[] ringSmashSprites;
    [Tooltip("rengas_kavely.png: kävely rengas kädessä (10 kuvaa).")]
    public Sprite[] ringWalkSprites;
    public float ringWalkFrameTime = 0.11f;
    [Tooltip("rengas_idle.png: seisoo rengas kädessä (6 kuvaa, edestakaisin).")]
    public Sprite[] ringIdleSprites;
    public float ringIdleFrameTime = 0.14f;
    public int ringSmashDamage = 20;
    public float ringSmashReach = 2.4f;
    static readonly float[] RingSmashTimes = { 0.06f, 0.08f, 0.09f, 0.14f, 0.07f, 0.09f, 0.1f, 0.12f };
    [Tooltip("rengas_nosto.png: 0–3 nosto lattialta.")]
    public Sprite[] ringPickSprites;
    public float ringFrameTime = 0.1f;
    static readonly float[] RingThrowTimes = { 0.09f, 0.1f, 0.1f, 0.12f, 0.045f, 0.035f, 0.09f, 0.11f };   // kiihtyy: rauhallinen heilautus taakse, nopea veto eteen
    RingStand takingStand;
    LifeRing pickingRing;
    const float RingPickReach = 0.98f;   // nostokuvissa käsi (renkaan keskikohta) näin paljon heron edessä
    bool ringResolved;
    bool tireArtActive;
    System.Collections.Generic.Dictionary<string, Sprite> tireArt;

    Sprite TireVariant(Sprite original)
    {
        if (original == null) return original;
        if (tireArt == null)
        {
            tireArt = new System.Collections.Generic.Dictionary<string, Sprite>();
            foreach (var sprite in Resources.LoadAll<Sprite>("AutonrengasHero")) tireArt[sprite.name] = sprite;
        }
        return tireArt.TryGetValue(original.name, out var variant) ? variant : original;
    }
    bool HasRingSmash => ringSmashSprites != null && ringSmashSprites.Length >= 8;
    bool HasRing => ringTakeSprites != null && ringTakeSprites.Length >= 6 && ringThrowSprites != null && ringThrowSprites.Length >= 8 && ringPickSprites != null && ringPickSprites.Length >= 4;

    [Header("Viemärin kansi")]
    // Kuvat Resources/Kansi/<rocco|ruby>_kansi_NN.png (12): 0–3 nosto, 4–5 kantaa, 6–11 heitto. Kävely (valinnainen): <rocco|ruby>_kavely_NN.png.
    static readonly System.Collections.Generic.Dictionary<string, Sprite[]> lidCache = new System.Collections.Generic.Dictionary<string, Sprite[]>();
    static readonly float[] LidPickTimes = { 0.11f, 0.11f, 0.11f, 0.13f };
    static readonly float[] LidThrowTimes = { 0.07f, 0.1f, 0.05f, 0.06f, 0.08f, 0.12f };   // kuvat 6–11
    float lidWalkCycle = 0.9f;   // kantokävelyn yhden silmukan kesto (s): nopeutta säädetään tästä, kuvien määrä ei vaikuta
    Lid liftingFloor;
    Vector3 lidTarget;
    bool lidResolved;
    public bool HoldingLid => Lid.Held != null;

    Sprite[] LidSet(string suffix, int min)
    {
        string who = AppliedCharacter == 1 ? "ruby" : "rocco";
        string key = who + "_" + suffix;
        if (lidCache.TryGetValue(key, out var cached)) return cached;
        var l = new System.Collections.Generic.List<Sprite>();
        for (int i = 0; i < 24; i++)
        {
            var tex = Resources.Load<Texture2D>("Kansi/" + key + "_" + i.ToString("00"));
            if (tex == null) break;
            l.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect));
        }
        var arr = l.Count >= min ? l.ToArray() : null;
        lidCache[key] = arr;
        return arr;
    }
    Sprite[] LidArt => LidSet("kansi", 12);
    /// Kansi irtoaa Rubylla jo kuvassa 8 (kuvassa 8 ei ole enää kantta käsissä), Roccolla kuvassa 9.
    int LidReleaseIndex => AppliedCharacter == 1 ? 2 : 3;

    /// Kiinni olevan kaivon kansi nostetaan pois (ovi kutsuu): nosto kuvineen, sitten kansi kädessä.
    public bool TryLiftLid(Manhole m)
    {
        if (m == null || state != State.Ground || height > 0.05f || carried != null || Bottle.HeldBy(this) != null || Chair.Held != null
            || Cue.Held != null || Pan.HeldBy(this) != null || LifeRing.Held != null || Lid.Held != null || Riding || LidArt == null) return false;
        var l = Lid.Create(m.lid != null ? m.lid.sprite : null, Area.Current, m.transform.position, m.openSounds);
        l.sizeScale = m.sizeScale;
        l.TakeBy();
        m.LiftByHero();
        liftingFloor = null; lidTarget = m.transform.position;
        facingRight = m.transform.position.x >= transform.position.x;
        StartLidPick();
        return true;
    }

    void StartLidPick() { moving = false; running = false; lidResolved = false; Enter(State.LidPick); }

    [Header("Pudotuspotku (juoksusta lyönti + hyppy yhtä aikaa)")]
    [Tooltip("pudotuspotku.png: 0–1 juoksu (ei käytetä, ponnistus hypystä), 2 kippura, 3 potku lähtee, 4–5 jalat suorana, 6 alastulo selälleen, 7 makaa -> kip-up.")]
    public Sprite[] dropKickSprites;
    public int dropKickDamage = 24;
    public float dropKickReach = 2.0f, dropKickSpeed = 11f;
    [Tooltip("Pudotuspotkun loikan korkeus (yksikköä).")]
    public float dropKickHeight = 2.2f;
    [Tooltip("Pudotuspotkun osuman lennätysvauhti (yksikköä/s).")]
    public float dropKickLaunch = 11f;
    bool dropKickHit, punchFromRun;
    float lastPunchPressTime = -9f, lastJumpPressTime = -9f, lastKickPressTime = -9f;
    bool HasDropKick => dropKickSprites != null && (dropKickLandsOnFeet ? dropKickSprites.Length >= 5 && HasJumpArt
                                                                      : dropKickSprites.Length >= 8 && kipUpSprites != null && kipUpSprites.Length > 0);
    // kuvat 2–7 ja ajat: kippura, potku, suorana (lento), alastulo, makuu
    static readonly int[] DropKickFrames = { 2, 3, 4, 5, 6, 7 };
    // Ruby: 0 polvet koukussa, 1 potku, 2 ojennus, 3 jalat suorana, 4 polvet koukistuvat, 5–6 alastulo hyppykuvilla (jaloilleen, ei kip-upia)
    static readonly float[] DropKickTimesFeet = { 0.07f, 0.1f, 0.13f, 0.1f, 0.1f, 0.09f, 0.13f };
    bool dropKickLandsOnFeet;
    float[] CurDropKickTimes => dropKickLandsOnFeet ? DropKickTimesFeet : DropKickTimes;

    [Header("Iso koukku (alas, eteen + lyönti)")]
    [Tooltip("koukku_iso.png: 0 asento, 1–3 kyykky ja lataus (liukuu eteen), 4–5 nousu, 6 koukku ylös.")]
    public Sprite[] bigHookSprites;
    public int bigHookDamage = 26;
    public float bigHookReach = 2.2f;
    [Tooltip("Kevyet vastustajat lentävät korkealle (ylös, eteen).")]
    public float bigHookLaunchUp = 17f, bigHookLaunchX = 2.5f;
    [Tooltip("Liuku eteen latauksen aikana (yks/s), kiihtyy iskua kohti.")]
    public float bigHookSlide = 3.0f;
    // kiihtyy loppua kohti: rauhallinen lataus, nopea nousu; osuma kuvan 5 alussa, koukku jää hetkeksi ylös
    static readonly float[] BigHookTimes = { 0.07f, 0.1f, 0.13f, 0.12f, 0.06f, 0.045f, 0.32f };
    float[] bigHookTimesOverride;   // Rubyn voimalyönti: omat ajat
    int bigHookImpactIdx = 5, bigHookComboIdx = 3;
    float bigHookAir;               // Ruby ponnahtaa ilmaan iskun jälkeen (korkeus yksikköä)
    float bigHookAirDrift;          // Ruby: liike eteen ilmassa (yksikköä)
    float[] CurBigHookTimes => bigHookTimesOverride ?? BigHookTimes;

    // ---------------- Kyynärpää ja pyörähdyslyönti (eteen, eteen + lyönti / kombossa taakse, taakse + lyönti) ----------------
    [Header("Kyynärpää (eteen, eteen + lyönti) ja pyörähdyslyönti (kombossa taakse, taakse + lyönti)")]
    public int elbowDamage = 9, spinDamage = 17;
    public float elbowReach = 1.7f, spinReach = 2.1f, elbowSlide = 2.2f, spinLunge = 0.4f;   // elbowSlide: liuku eteen yksikköä
    // Resources/Rocco/elbow_00..03, spin_00..08 (Tools/RoccoAssets/make_rocco_moves.py); nopeat: kyynärpää ~0,3 s, pyörähdys ~0,47 s
    static readonly float[] ElbowTimes = { 0.03f, 0.035f, 0.05f, 0.12f, 0.07f };
    static readonly int[] ElbowFrames = { 0, 1, 2, 3, 1 };
    static readonly float[] SpinTimes = { 0.03f, 0.03f, 0.03f, 0.03f, 0.035f, 0.035f, 0.12f, 0.08f, 0.09f };
    const int ElbowImpact = 3, SpinImpact = 6;
    static Sprite[] elbowSprites, spinSprites; static bool moveArtTried;
    bool moveHit, elbowQueued, spinQueued;

    static Sprite[] LoadMoveSprites(string prefix, string folder = "Rocco")
    {
        var l = new System.Collections.Generic.List<Sprite>();
        for (int i = 0; ; i++)
        {
            var tx = Resources.Load<Texture2D>(folder + "/" + prefix + "_" + i.ToString("00"));
            if (tx == null) break;
            l.Add(Sprite.Create(tx, new Rect(0, 0, tx.width, tx.height), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect));
        }
        return l.ToArray();
    }

    bool HasMoveArt
    {
        get
        {
            if (AppliedCharacter == 1) return false;   // Ruby: omat liikkeet
            if (!moveArtTried) { moveArtTried = true; elbowSprites = LoadMoveSprites("elbow"); spinSprites = LoadMoveSprites("spin"); }
            return elbowSprites != null && elbowSprites.Length >= 4 && spinSprites != null && spinSprites.Length >= 9;
        }
    }

    /// Kyynärpää maksaa aina staminaa (myös lyöntisarjan jälkeen, jolloin ketjupanssari tekisi muut liikkeet ilmaisiksi); pärinä, piirakkasota ja lauta ovat ilmaisia.
    bool ElbowPay()
    {
        if (Boosted || PieWar.Active || Skating) return true;
        if (stamina < ElbowStamina) { StaminaEmptyTime = Time.time; return false; }
        stamina -= ElbowStamina; staminaRest = staminaRegenWait;
        return true;
    }
    const float ElbowStamina = 10f;   // kyynärpää (eteen, eteen + lyönti) kuluttaa staminaa; kombon sisällä ilmainen
    void StartElbow()
    {
        moveHit = false; attackHit = false; elbowQueued = false; spinQueued = false; dashArmedUntil = -9f;
        PlayGrunt();
        Enter(State.Elbow);
    }

    void StartSpinPunch()
    {
        moveHit = false; attackHit = false; elbowQueued = false; spinQueued = false; dashArmedUntil = -9f;
        attackLunge = ChaseLunge(spinLunge, spinReach);
        PlayGruntSpecial();
        Enter(State.SpinPunch);
    }

    /// Uppercut = iso koukku (alas, eteen + lyönti): kevyet vihut lentävät korkealle, isot kaatuvat. Kombosta se alkaa syvästä kyykystä, joten tulee nopeasti.
    void FinisherUppercut()
    {
        if (HasBigHook) { downFwdDir = facingRight ? 1f : -1f; StartBigHook(true); }
        else if (HasQuickUppercut) StartQuickUppercut();
        else StartComboHit(punchCombo.Length - 1);
    }

    /// Kyynärpään tai pyörähdyksen jälkeen lyönti jatkaa kombon päätökseen (uppercut).
    bool MoveFinisher(bool punchPressedNow, float impactEnd)
    {
        if (!punchPressedNow || stateTime < impactEnd || punchCombo.Length < 4) return false;
        FinisherUppercut();
        return true;
    }

    // Kombon aikana hahmo ei liu'u vihun läpi: eteenpäin liikkuessa pysähdytään vihun eteen (jäävät muuten selän taakse ja iskut menevät ohi).
    float chainPrevX; bool chainPrevValid;
    const float ChainGap = 0.8f;

    void LateUpdate()
    {
        var ceilA = Area.Current;
        if (ceilA != null && ceilA.useCeiling && height > 0f)   // aluksen katto: pää ei mene kuvan katon läpi (esim. painottomuudessa)
        {
            float maxH = ceilA.ceilingY - HeadHeight - transform.position.y;
            if (height > maxH) { height = Mathf.Max(0f, maxH); if (verticalVel > 0f) verticalVel = 0f; }
        }
        if (Enemy.ChainJuggle && megaOwner)
        {
            float dir = facingRight ? 1f : -1f;
            Vector3 pos = transform.position;
            float moved = (pos.x - chainPrevX) * dir;
            if (chainPrevValid && moved > 0.0001f)
            {
                float nearest = float.MaxValue;
                foreach (var e in Enemy.All)
                {
                    if (e == null || e.IsDead || !e.isActiveAndEnabled) continue;
                    float dxPrev = (e.transform.position.x - chainPrevX) * dir;
                    if (dxPrev < -0.2f || dxPrev > 6f || Mathf.Abs(e.transform.position.y - pos.y) > attackDepth + 0.3f) continue;
                    nearest = Mathf.Min(nearest, dxPrev);
                }
                if (nearest != float.MaxValue)
                {
                    float allowed = Mathf.Max(0f, nearest - ChainGap);
                    if (moved > allowed) { pos.x = chainPrevX + dir * allowed; transform.position = pos; }
                }
            }
        }
        chainPrevX = transform.position.x; chainPrevValid = true;
    }

    // ---------------- Rubyn kirvespotku, kierrepotku ja 11 iskun kombo: K K L L K K L L K L + alas, eteen + potku ----------------
    // etupotku, kierrepotku, jab, takasuora, keskipotku, yläpotku, etukoukku, takakoukku, kirvespotku, tuplalyönti (voimalyönti), heiluripotku.
    // Kirvespotku ja kierrepotku tulevat vain tästä ketjusta (Resources/Ruby/axe_00..11, spin_00..08; Tools/RubyAssets/make_ruby_moves.py).
    // Ketju toimii kuten Roccon: jokainen isku alkaa heti edellisen osuman jälkeen, viholliset leijuvat ketjun ajan ja heiluripotku lennättää.
    [Header("Ruby: kirvespotku ja kierrepotku (11 iskun ketjussa)")]
    public int axeDamage = 16, rubySpinDamage = 15;
    public float axeReach = 2.1f, rubySpinReach = 2.5f;
    // kirvespotku: nosto nopea, hidastus huipulle, isku alas nopeasti (osuma kuva 10), hidastus alhaalla; kierrepotku kiihtyy osumaan (kuvat 5–6), paluu rauhallinen
    static readonly float[] AxeTimes = { 0.07f, 0.045f, 0.045f, 0.055f, 0.08f, 0.17f, 0.08f, 0.045f, 0.035f, 0.11f, 0.13f, 0.17f };
    const int AxeImpact = 9;
    static readonly float[] RubySpinTimes = { 0.10f, 0.08f, 0.06f, 0.045f, 0.12f, 0.17f, 0.11f, 0.13f, 0.16f };
    const int RubySpinImpact = 4;
    static Sprite[] axeSprites, rubySpinSprites; static bool rubyArtTried;
    const string RubyPattern = "KKLLKKLLKL";
    const float RubyChainWindow = 1f;   // tauko napin ja seuraavan napin välillä, jonka jälkeen ketju nollautuu (ajoituksella ei ole muuten väliä)
    // kirvespotkun jälkeen tuplalyönti ja heiluripotku kestävät pitkään, joten tauko saa olla pidempi
    float RubyPause => megaPos >= 9 ? 2.2f : RubyChainWindow;
    float moveSpeedMul = 1f;
    bool rubyAxeQueued, rubySpinQueued, spinFaceRight; Vector2 rubyMoveNow;
    int lastDirSign; float lastDirTime = -9f, spinArmedUntil = -9f;

    bool HasRubyMoveArt
    {
        get
        {
            if (AppliedCharacter != 1) return false;
            if (!rubyArtTried) { rubyArtTried = true; axeSprites = LoadMoveSprites("axe", "Ruby"); rubySpinSprites = LoadMoveSprites("spin", "Ruby"); }
            return axeSprites != null && axeSprites.Length >= 12 && rubySpinSprites != null && rubySpinSprites.Length >= 9;
        }
    }
    /// Ketju käytössä: Roccolla kyynärpää/pyörähdyskuvat, Rubylla kirvespotku/kierrepotku ja oma potkusarja.
    bool ChainArt => AppliedCharacter == 1 ? HasRubyMoveArt && kickChain != null && HasBigHook && HasPendulum : HasMoveArt;
    string ChainPattern => AppliedCharacter == 1 ? RubyPattern : MegaPattern;

    void StartAxeKick(bool fast = false)
    {
        moveSpeedMul = fast ? 1.6f : 1f;   // kombon osana nopeammin
        moveHit = false; attackHit = false;
        attackLunge = ChaseLunge(0.45f, axeReach);
        PlayGruntSpecial();
        Enter(State.AxeKick);
    }

    void StartRubySpin(bool fast = false)
    {
        moveSpeedMul = fast ? 1.4f : 1f;
        moveHit = false; attackHit = false;
        attackLunge = ChaseLunge(0.35f, rubySpinReach);
        PlayGruntSpecial();
        Enter(State.SpinKick);
    }

    bool RubyChainState => state == State.Punch || state == State.SoloKick || state == State.SpinKick || state == State.AxeKick || state == State.BigHook;

    bool SoloReady() => stateTime >= ThrowPose.Start(soloTimes, soloImpact) + 0.06f;

    void RubyFilter(ref bool punchP, ref bool kickP)
    {
        if (state == State.Ground && Time.time - megaLastTime > RubyPause) { megaPos = 0; megaQueue.Clear(); }   // ajoitus ei ratkaise: ketju jatkuu, vaikka edellinen isku olisi jo päättynyt
        if (!punchP && !kickP) return;
        if (!ChainArt) return;
        if (kickP && !punchP && rubyMoveNow.y > 0.5f && Mathf.Abs(rubyMoveNow.x) < 0.5f) { megaPos = 0; megaQueue.Clear(); return; }   // ylös + potku = kirvespotku, ei ketjun potku
        if (state != State.Ground && !RubyChainState) { megaPos = 0; megaQueue.Clear(); return; }
        if (Time.time - megaLastTime > RubyPause) { megaPos = 0; megaQueue.Clear(); }
        megaLastTime = Time.time;
        char t = punchP ? 'L' : 'K';
        if (megaPos < RubyPattern.Length && RubyPattern[megaPos] == t && (megaPos > 0 || state == State.Ground))
        {
            int pos = megaPos++;
            if (pos >= 1 && (RubyChainState || state == State.Ground)) { megaQueue.Add(pos); megaQueuedAt = Time.time; punchP = false; kickP = false; }
        }
        else if (megaPos == RubyPattern.Length && t == 'K' && Time.time - downFwdTime <= 0.3f && (RubyChainState || state == State.Ground))
        {
            megaPos++; megaQueue.Add(10); megaQueuedAt = Time.time; kickP = false;   // alas, eteen + potku: heiluripotku ketjun päätteeksi
        }
        else { megaPos = t == 'K' && state == State.Ground ? 1 : 0; megaQueue.Clear(); }   // uusi alku
    }

    void RubyExecute()
    {
        if (megaQueue.Count == 0) return;
        if (Time.time - megaQueuedAt > 2.5f) { megaQueue.Clear(); megaPos = 0; return; }   // jonossa odottava isku (edellinen liike kestää)
        int pos = megaQueue[0];
        bool free = state == State.Ground;   // edellinen isku on jo päättynyt: seuraava alkaa suoraan maasta
        bool go = false;
        switch (pos)
        {
            case 1: go = free || (state == State.SoloKick && chainIdx == 0 && SoloReady()); if (go) StartRubySpin(true); break;                                              // kierrepotku
            case 2: go = free || (state == State.SpinKick && stateTime >= ThrowPose.Start(RubySpinTimes, RubySpinImpact + 2)); if (go) StartComboHit(0); break;       // jab
            case 3: go = free || (state == State.Punch && comboIndex == 0 && MegaReady()); if (go) StartComboHit(1); break;                                           // takasuora
            case 4: go = free || (state == State.Punch && comboIndex == 1 && MegaReady()); if (go) StartKickChain(2, true); break;                                    // keskipotku
            case 5: go = free || (state == State.SoloKick && chainIdx == 2 && SoloReady()); if (go) StartKickChain(3, true); break;                                   // yläpotku
            case 6: go = free || (state == State.SoloKick && chainIdx == 3 && SoloReady()); if (go) StartComboHit(2); break;                                          // etukoukku
            case 7: go = free || (state == State.Punch && comboIndex == 2 && MegaReady()); if (go) StartComboHit(3); break;                                           // takakoukku
            case 8: go = free || (state == State.Punch && comboIndex == 3 && MegaReady()); if (go) StartAxeKick(true); break;                                             // kirvespotku
            case 9:                                                                                                                                         // tuplalyönti (voimalyönti)
                go = free || (state == State.AxeKick && stateTime >= ThrowPose.Start(AxeTimes, AxeImpact) + AxeTimes[AxeImpact]);
                if (go) { downFwdDir = facingRight ? 1f : -1f; StartBigHook(true); }
                break;
            case 10:                                                                                                                                        // heiluripotku
            {
                float[] bt = CurBigHookTimes;
                float imp = ThrowPose.Start(bt, bigHookImpactIdx), airEnd = ThrowPose.Start(bt, bt.Length - 1);
                go = (state == State.BigHook && stateTime >= imp + 0.8f * (airEnd - imp)) || state == State.Ground;
                if (go)
                {
                    if (!UseStamina(pushStamina)) { megaQueue.Clear(); megaPos = 0; return; }
                    height = 0f;
                    StartPendulum();
                }
                break;
            }
            default: megaQueue.RemoveAt(0); return;
        }
        if (go) { megaQueue.RemoveAt(0); megaQueuedAt = Time.time; }
    }

    // ---------------- Kymmenen iskun kombo: L L K K L K L L K K L ----------------
    // jab, takasuora, etupotku, alapotku, kyynärpää, polvi, jab, rystylyönti, saksipotku (K K), uppercut. Pelkät napit, ei suuntia.
    // L = lyönti, K = potku. Kaksi ensimmäistä iskua menevät tavallisen kombon kautta; siitä eteenpäin painallukset ohjataan tähän jonoon,
    // ja jokainen isku alkaa heti edellisen osuman jälkeen. Väärä nappi tai tauko palauttaa tavalliseen kombon käsittelyyn.
    const string MegaPattern = "LLKKLKLLKKL";
    int megaPos; float megaLastTime = -9f; bool megaOwner;
    readonly System.Collections.Generic.List<int> megaQueue = new System.Collections.Generic.List<int>();
    float megaQueuedAt;

    bool MegaChainState => state == State.Punch || state == State.Kick || state == State.SideKick || state == State.KneeStrike
        || state == State.Elbow || state == State.SpinPunch || state == State.Landing || (state == State.Air && (scissor || comboScissor))
        || (state == State.JumpSquat && comboScissor);   // saksipotkun kyykky: nopea K K L ei saa katkaista kombaa (painallus kyykyn aikana nollasi ketjun)

    void MegaFilter(ref bool punchP, ref bool kickP)
    {
        if (AppliedCharacter == 1) { RubyFilter(ref punchP, ref kickP); return; }
        if (state == State.Ground && Time.time - megaLastTime > (megaPos >= 9 ? 4f : 0.6f)) { megaPos = 0; megaQueue.Clear(); }   // saksipotkun jälkeen uppercutille jää aikaa (saksi kestää yli sekunnin, eikä jono saa tyhjentyä laskeutuessa)
        if (!punchP && !kickP) return;
        if (!HasMoveArt) return;   // Ruby ja kuvattomat: tavallinen kombo
        if (state != State.Ground && !MegaChainState) { megaPos = 0; megaQueue.Clear(); return; }
        if (Time.time - megaLastTime > (megaPos >= 9 ? 4f : 1.2f)) { megaPos = 0; megaQueue.Clear(); }   // saksipotku kestää yli sekunnin: uppercutin saa painaa vielä laskeutuessa
        megaLastTime = Time.time;
        char t = punchP ? 'L' : 'K';
        if (megaPos < MegaPattern.Length && MegaPattern[megaPos] == t)
        {
            int p = megaPos++;
            if (p >= 2 && (MegaChainState || (p == 10 && state == State.Ground)))   // uppercut kelpaa myös heti saksipotkun laskeuduttua
            {
                if (p != 9) { megaQueue.Add(p); megaQueuedAt = Time.time; }   // 9 = saksipotkun toinen K: nielaistaan, saksi tekee molemmat potkut itse
                punchP = false; kickP = false;
            }
        }
        else { megaPos = t == 'L' ? 1 : 0; megaQueue.Clear(); }   // uusi alku
    }

    bool MegaReady()
    {
        switch (state)
        {
            case State.Punch: return stateTime >= CurHit.ImpactTime + flurryCancelAfterImpact;
            case State.SideKick: return stateTime >= sideKickImpactFrame * sideKickFrameTime + 0.06f;
            case State.Kick: return stateTime >= 0.07f + flurryCancelAfterImpact;
            case State.KneeStrike: return stateTime >= ThrowPose.Start(KneeStrikeTimes, KneeStrikeImpact) + KneeStrikeTimes[KneeStrikeImpact];
            case State.Elbow: return stateTime >= ThrowPose.Start(ElbowTimes, ElbowImpact) + ElbowTimes[ElbowImpact];
            case State.SpinPunch: return stateTime >= ThrowPose.Start(SpinTimes, SpinImpact) + SpinTimes[SpinImpact];
        }
        return true;
    }

    void StartKneeChain()
    {
        attackHit = false;
        attackLunge = ChaseLunge(kneeStrikeLunge, kneeStrikeReach);
        PlayGrunt();
        duckKnee = false;
        Enter(State.KneeStrike);
    }

    void MegaExecute()
    {
        if (AppliedCharacter == 1) { RubyExecute(); return; }
        if (megaQueue.Count == 0) return;
        if (Time.time - megaQueuedAt > 4f) { megaQueue.Clear(); megaPos = 0; return; }   // saksipotku kestää ilmassa yli sekunnin
        int p = megaQueue[0];
        bool go = false;
        switch (p)
        {
            case 2: go = state == State.Punch && comboIndex == 1 && MegaReady(); if (go) { flurry = false; StartKick(1); } break;                 // etupotku
            case 3: go = state == State.SideKick && MegaReady(); if (go) { flurry = false; StartKick(0); } break;                                   // alapotku
            case 4: go = state == State.Kick && MegaReady(); if (go) StartElbow(); break;                                                         // kyynärpää
            case 5: go = state == State.Elbow && MegaReady(); if (go) StartKneeChain(); break;                                                    // polvi
            case 6: go = state == State.KneeStrike && MegaReady(); if (go) StartComboHit(0); break;                                              // jab
            case 7: go = state == State.Punch && comboIndex == 0 && MegaReady(); if (go) StartSpinPunch(); break;                                // rystylyönti
            case 8: go = state == State.SpinPunch && MegaReady(); if (go) { if (!TryComboScissor()) { megaQueue.Clear(); megaPos = 0; return; } } break;   // saksipotku
            case 10:   // uppercut (iso koukku): viimeistelee jo saksipotkun aikana, kun toinen potku on osunut
                {
                    bool airOk = state == State.Air && scissor && scissorTime >= ScissorKick2Start + scissorKickHold * 0.5f;
                    go = (airOk || state == State.Landing || state == State.Ground) && punchCombo.Length > 0;
                    if (go)
                    {
                        if (airOk) { height = 0f; verticalVel = 0f; scissor = false; comboScissor = false; comboFinisherQueued = false; landedFromScissor = false; Dust(0.8f); }
                        FinisherUppercut();
                    }
                    break;
                }
            default: megaQueue.RemoveAt(0); return;
        }
        if (go) { megaQueue.RemoveAt(0); megaQueuedAt = Time.time; }
    }

    // ---------------- Heiluripotku (Ruby: alas, eteen + potku) ----------------
    [HideInInspector] public Sprite[] pendulumSprites;
    [Header("Heiluripotku (Ruby)")]
    public int pendulumDamage = 18;
    public float pendulumReach = 2.5f, pendulumLunge = 1.2f, pendulumAir = 1.1f;
    bool pendulumHit, pendulumQueued;
    // nopea ja kiihtyvä: 0–3 jalka taakse, 4 ohitus, 5 potku, 6–7 lentävä potku (osuma 5–7), 8 voltti, 9 vaaka, 10 alastulo, 11 asento
    // 15 kuvaa: 0–7 potku, 8/10/12 voltin välikuvat, 9 ylösalaisin, 11 vaakana, 13 alastulo, 14 asento
    static readonly float[] PendulumTimes = { 0.07f, 0.065f, 0.06f, 0.05f, 0.045f, 0.045f, 0.05f, 0.055f, 0.045f, 0.055f, 0.045f, 0.06f, 0.05f, 0.08f, 0.1f };
    bool HasPendulum => pendulumSprites != null && pendulumSprites.Length >= 15;

    void StartPendulum()
    {
        pendulumHit = false; pendulumQueued = false; attackHit = false;
        if (Time.time - downFwdTime <= 0.35f) facingRight = downFwdDir >= 0f;
        downFwdTime = -9f;
        PlayGruntSpecial();
        Enter(State.Pendulum);
    }

    void UpdatePendulum(float dt)
    {
        float dir = facingRight ? 1f : -1f;
        float lungeFrom = ThrowPose.Start(PendulumTimes, 3), lungeTo = ThrowPose.Start(PendulumTimes, 9);
        if (stateTime >= lungeFrom && stateTime < lungeTo)
        {
            // kiihtyvä syöksy: hidas alku, nopea loppu (keskiarvo sama kuin tasaisessa)
            float k = (stateTime - lungeFrom) / (lungeTo - lungeFrom);
            MoveOnGround(new Vector2(dir * pendulumLunge / (lungeTo - lungeFrom) * (0.25f + 2.25f * k * k) * dt, 0f));
        }
        // ilmassa kuvat 6–12: kaari, alastulo kuvassa 13
        float airFrom = ThrowPose.Start(PendulumTimes, 6), airTo = ThrowPose.Start(PendulumTimes, 13);
        height = stateTime > airFrom && stateTime < airTo ? Mathf.Sin(Mathf.Pow(Mathf.Clamp01((stateTime - airFrom) / (airTo - airFrom)), 0.7f) * Mathf.PI) * pendulumAir : 0f;   // nopea ponnistus ylös
        if (fxStage == 0 && stateTime >= airFrom) { fxStage = 1; Dust(0.9f); }
        if (fxStage == 1 && stateTime >= airTo) { fxStage = 2; Dust(1f); }
        // osuma potkun aikana (kuvat 5–7): lennättää kevyet korkealle, isot kaatuvat
        if (!pendulumHit && stateTime >= ThrowPose.Start(PendulumTimes, 5) && stateTime <= ThrowPose.Start(PendulumTimes, 9))
        {
            if (AttackEnemies(pendulumReach, pendulumDamage, true, 2.6f))
            {
                pendulumHit = true;
                HitFx.Freeze(0.1f);
                if (AppliedCharacter == 1 && megaPos > RubyPattern.Length && Time.time - megaLastTime < 3f)
                {
                    HitFx.FinisherFx("KOMBO!", true);
                    if (CameraFollow.Instance != null) CameraFollow.Shake(0.5f, 0.55f);
                }
                foreach (var e in lastHitEnemies)
                    if (e != null && !HeavyForHook(e)) e.Launch(dir * bigHookLaunchX, bigHookLaunchUp);
                HitFx.PlayClip(Resources.Load<AudioClip>("Sfx/paiskaus"), 1f);
                if (CameraFollow.Instance != null) CameraFollow.Shake(0.2f, 0.22f);
            }
        }
        if (ThrowPose.Index(PendulumTimes, stateTime) < 0) { height = 0f; Enter(State.Ground); }
    }
    bool HasBigHook => bigHookSprites != null && bigHookSprites.Length >= 7;
    float downInputTime = -9f, downFwdTime = -9f, downFwdDir;
    bool bigHookHit, bigHookQueued;
    static readonly float[] DropKickTimes = { 0.07f, 0.1f, 0.22f, 0.18f, 0.1f, 0.22f };   // jalat suorana (kuvat 3–5) ~0.5 s

    [Header("Pienen esineen nosto ja heitto (pullo)")]
    [Tooltip("pullonosto.png: 12 kuvaa (ThrowPose: 1–5 nosto, 6–7 veto, 9 heitto, 10–11 paluu).")]
    public Sprite[] smallItemSprites;
    bool smallReleased;
    bool HasSmallItem => smallItemSprites != null && smallItemSprites.Length >= 12;

    [Header("Polvi päähän (vastaliike vihuille, joilla on omat kuvat: Skettari)")]
    [Tooltip("polvi.png: 10 kuvaa (1 asento, 2 kurotus, 3 ote, 4 veto alas, 5 polvi, 6 irrotus, 7 askel, 8–10 asento).")]
    public Sprite[] kneeSprites;
    public float kneeFrameTime = 0.09f;
    public int kneeDamage = 22;
    [Tooltip("Vihun etäisyys otteessa (yksikköä heron edessä) ja lentonopeus polven jälkeen.")]
    public float kneeHoldOffset = 1.2f, kneeFlySpeed = 8f, kneeFlyUp = 8f;
    bool kneeMode, kneeHit;
    // vaiheet: heron kuva ja vihun otekuva; isku vaiheessa 3, irrotus vaiheessa 4
    // kaksi polvea päähän: veto, polvi, veto uudestaan, polvi, irrotus
    static readonly int[] KneeHero = { 2, 3, 3, 4, 3, 4, 5, 6, 7, 9 };
    static readonly int[] KneeEnemy = { 1, 2, 3, 4, 3, 4 };
    const int KneeHit1 = 3, KneeHit2 = 5, KneeRelease = 6;
    bool kneeHit2;
    bool HasKnee => kneeSprites != null && kneeSprites.Length >= 10;

    [Header("Jab + polvi (lyönti, heti perään potku)")]
    [Tooltip("Polvi-iskun kuvat polvi.png:stä: ote, polvi ylös (osuma), polvi, lasku, asento.")]
    public int kneeStrikeDamage = 15;
    public float kneeStrikeReach = 1.3f, kneeStrikeLunge = 0.3f;
    public bool kneeStrikeKnockdown = false;
    [Tooltip("Oma polvi-isku (polvi_isku.png, 10 kuvaa videosta: 0 asento, 1–4 nousu, 5 polvi ylhäällä, 6–9 paluu). Tyhjä = polvi.png:n kuvat.")]
    public Sprite[] kneeStrikeSprites;
    static readonly int[] KneeStrikeFramesOld = { 3, 4, 5, 6, 7 };
    static readonly float[] KneeStrikeTimesOld = { 0.06f, 0.13f, 0.07f, 0.07f, 0.09f };
    static readonly int[] KneeStrikeFramesNew = { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
    static readonly float[] KneeStrikeTimesNew = { 0.035f, 0.035f, 0.035f, 0.035f, 0.14f, 0.05f, 0.05f, 0.05f, 0.06f };
    bool HasKneeStrikeArt => kneeStrikeSprites != null && kneeStrikeSprites.Length >= 10;
    int[] KneeStrikeFrames => HasKneeStrikeArt ? KneeStrikeFramesNew : KneeStrikeFramesOld;
    float[] KneeStrikeTimes => HasKneeStrikeArt ? KneeStrikeTimesNew : KneeStrikeTimesOld;
    int KneeStrikeImpact => HasKneeStrikeArt ? 4 : 1;
    Sprite[] KneeStrikeSet => HasKneeStrikeArt ? kneeStrikeSprites : kneeSprites;
    bool kneeStrikeQueued;
    [Header("Jab + polvi + pääpusku (Rocco): puskunappi polven aikana")]
    [Tooltip("Kombon viimeinen pääpusku: kova isku, pitkä pysäytys ja vihu lentää kauas.")]
    public int kneeHeadbuttDamage = 24;
    public float kneeHeadbuttLaunchX = 7f, kneeHeadbuttLaunchUp = 5f;
    bool headbuttQueued, headbuttFinisher;
    float lastPushPressAt = -9f, kneeEndedAt = -9f, finisherLunge;
    const float HeadbuttEarly = 0.3f, HeadbuttLate = 0.25f;   // puskunappi saa tulla jo jabin aikana tai hetki polven jälkeen
    public float kneeComboSlide = 0.35f;   // polven jälkeen pieni liuku eteen, jotta pusku yltää
    int kneeKickPresses;   // jab + polvi + potku, potku: saksipotku
    bool kipUpAfterOwnThrow;   // kip-up kuperkeikan jälkeen: ei suoja-aikaa eikä välkettä

    [Header("Laatikon nosto ja heitto (O laatikon vieressä nostaa, lyönti/potku/O heittää)")]
    [Tooltip("nosto_heitto.png: 6 kuvaa (0 kyykky, 1 nousu, 2 pään yllä, 3 veto taakse, 4 heitto, 5 asento).")]
    public Sprite[] carrySprites;
    [Tooltip("Kävely laatikko pään yllä (kanto_kavely.png). Käyttää kävelyn tahtia (Walk Frame Time). Jos tyhjä, liukuu kantoasennossa.")]
    public Sprite[] carryWalkSprites;
    [Tooltip("Kantoasento seisoessa (kanto.png), jos täyttä nosto/heitto-sarjaa ei ole.")]
    public Sprite carryPoseSprite;
    [Tooltip("Laatikon keinunta askelten tahdissa kävellessä (yksikköä).")]
    public float carryBob = 0.06f;
    public float liftTime = 0.3f;
    [Tooltip("Kävelyn nopeuskerroin laatikkoa kantaessa.")]
    public float carrySpeedFactor = 0.75f;
    [Tooltip("Laatikon korkeus pään yllä (yksikköä maasta).")]
    public float carryHeight = 3.45f;
    public float crateThrowTime = 0.32f;
    public float crateThrowSpeed = 11f;
    public float crateThrowUp = 5f;
    [Tooltip("Pöytä nousee heitossa näin paljon kantokorkeutta ylemmäs (kädet ojentuvat).")]
    public float tableThrowRaise = 0.55f;
    [Tooltip("Pöydän heittonopeus × crateThrowSpeed.")]
    public float tableThrowFar = 1.6f;
    [Tooltip("Tavallisen (baarin) pöydän heittonopeus × crateThrowSpeed.")]
    public float basicTableThrowFar = 2.2f;
    [Tooltip("Ylösalaisin kannettava (salin) pöytä nousee näin paljon (yks) ylemmäs kantokorkeudella.")]
    public float upsideDownTableLift = 0.7f;
    [Tooltip("Pöydän, laatikon ja telkkarin heiton nousu × crateThrowUp (pieni: lähtevät jo pään yläpuolelta, eivät lennä vihujen yli).")]
    public float tableThrowUp = 0.3f;
    Crate carried;
    bool crateReleased;

    [Header("Äänet")]
    [Tooltip("Iskujen gruntit (grunt1–grunt6). Täytä valikosta Beat em up → 6. Päivitä äänet.")]
    public AudioClip[] attackGrunts;
    [Range(0f, 1f)] public float gruntVolume = 0.9f;
    [Tooltip("Satunnainen sävelkorkeuden vaihtelu, ettei sama ääni toistu samanlaisena.")]
    [Range(0f, 0.3f)] public float gruntPitchVariation = 0.06f;

    [Header("Animaation nopeus")]
    public float idleFrameTime = 0.15f;
    public float runFrameTime = 0.11f;

    [Header("Spriten sijoitus")]
    [Tooltip("Ruudussa on 8 px tyhjää maiharien alla (PPU 100 = 0.08 yksikköä).")]
    public float footOffset = 0.08f;

    // hahmo_spritesheet.png -ruutujen numerot
    const int F_STAND = 0, F_RUN1 = 1, F_CROUCH = 4, F_JUMP_UP = 5, F_JUMP_TOP = 6, F_JUMP_DOWN = 7;
    const int F_PUNCH = 8, F_HURT = 9, F_KNEE = 10, F_KICK = 11, F_LAND1 = 12, F_LAND2 = 13, F_JUMPKICK1 = 14;

    [Serializable]
    public class ComboHit
    {
        public string name;

        [Header("Oma animaatio (jos tyhjä, käytetään alla olevaa yhtä kuvaa)")]
        public Sprite[] sprites;
        [Tooltip("Aika per kuva, paitsi osumakuva.")]
        public float frameTime = 0.05f;
        [Tooltip("Monesko kuva (0 = ensimmäinen) on osumahetki, jota pidetään pidempään.")]
        public int impactFrame = 2;
        [Tooltip("Kuinka kauan osumakuvaa näytetään.")]
        public float impactHold = 0.10f;

        [Header("Varakuva hahmo_spritesheetistä")]
        [Tooltip("Lyhyt käden veto taakse ennen iskua (näytetään seisontakuva). 0 = ei vetoa.")]
        public float windupTime;
        public int frame;
        public float duration;

        [Header("Liike")]
        [Tooltip("Kuinka paljon ukko liukuu eteenpäin iskun aikana (yksikköä).")]
        public float lunge;

        [Header("Osuma")]
        public int damage = 8;
        [Tooltip("Kuinka kauas isku ulottuu (yksikköä).")]
        public float reach = 1.7f;
        [Tooltip("Kaataako isku vihollisen.")]
        public bool knockdown;

        public bool HasAnimation => sprites != null && sprites.Length > 0;

        /// Iskun kokonaiskesto sekunteina.
        public float TotalTime =>
            HasAnimation ? frameTime * (sprites.Length - 1) + impactHold : windupTime + duration;

        /// Aika alusta osumahetkeen (liukuminen tapahtuu tänä aikana).
        public float ImpactTime =>
            HasAnimation ? frameTime * Mathf.Clamp(impactFrame, 0, sprites.Length - 1) : windupTime + duration * 0.4f;

        /// Mikä animaation kuva näytetään hetkellä t (-1 = käytä varakuvaa).
        public int SpriteIndexAt(float t)
        {
            if (!HasAnimation) return -1;
            int impact = Mathf.Clamp(impactFrame, 0, sprites.Length - 1);
            float impactStart = frameTime * impact;
            if (t < impactStart) return Mathf.Min((int)(t / frameTime), impact);
            if (t < impactStart + impactHold) return impact;
            int after = impact + 1 + (int)((t - impactStart - impactHold) / frameTime);
            return Mathf.Min(after, sprites.Length - 1);
        }
    }

    // ---------------- Toinen pelattava hahmo (Ruby) ----------------

    /// Hahmon kuvasarjat. Täytä valikosta Beat em up → 70. Toinen pelattava hahmo (Ruby).
    [Serializable]
    public class CharacterArt
    {
        [Tooltip("Böönin juontikuvat järjestyksessä (16 kuvaa).") ]
        public Sprite[] drink;
        public string name = "Ruby";
        public Sprite[] idle, walk, run;
        [Tooltip("Lyöntisarja: jab, takasuora, etukoukku, takakoukku (kaataa).")]
        public Sprite[] jab, cross, leadHook, rearHook;
        [Tooltip("Potkusarja takajalalla: matala, keski, korkea (kaataa).")]
        public Sprite[] lowKick, midKick, highKick;
        [Tooltip("Hyppy voltilla (10 kuvaa: 0 asento, 1 kyykky, 2 ponnistus, 3–5 voltti, 6 lasku, 7–8 alastulo, 9 asento) ja potku ilmassa (3 kuvaa).")]
        public Sprite[] jump, jumpKick;
        [Tooltip("Voltti ilmassa: kippura pyörii tasaisesti (välikuvat).")]
        public Sprite[] flip;
        [Tooltip("Tornadopotku (erikoisliike, kuten tuulimylly).")]
        public Sprite[] special;
        [Tooltip("Kärrynpyörä (puskunappi): kaataa.")]
        public Sprite[] cartwheel;
        [Tooltip("Vastaheitto: kuperkeikka, jalat vihun pään ympärille, heitto selän taakse (10 kuvaa).")]
        public Sprite[] counterThrow;
        public Sprite[] block, thrown, fall, getup;
        [Tooltip("Pienen esineen nosto ja heitto (12 kuvaa, sama rakenne kuin pullonosto.png).")]
        public Sprite[] smallItem;
        [Tooltip("Ison esineen (laatikko, pöytä) nosto pään yli (6 kuvaa) ja heitto (6 kuvaa).")]
        public Sprite[] bigLift, bigThrow;
        [Tooltip("Kävely iso esine pään yllä (10 kuvaa).")]
        public Sprite[] bigCarry;
        [Tooltip("Erikoisliike (taakse, alas, eteen + lyönti): 0 kurotus, 1 ote rinnuksista, 2 veto, 3–4 lyönti, 5 viimeinen lyönti.")]
        public Sprite[] pummel;
        [Tooltip("Sama isoille vihuille (Kovis, portsari, pomo, samoalaiset...): lyönnit yläviistoon naamaan.")]
        public Sprite[] pummelBig;
        [Tooltip("Eteen + potku: etupotku (8 kuvaa). Taakse + potku: takapotku (6 kuvaa), kaataa.")]
        public Sprite[] frontKick, backKick;
        [Tooltip("Voimalyönti (alas, eteen + lyönti): kyykky, nyrkit yhteen, kaksoisnyrkki ylös ja pieni hyppy (10 kuvaa).")]
        public Sprite[] power;
        [Tooltip("Heiluripotku (alas, eteen + potku): jalka heilahtaa taakse, lentävä potku eteen, voltti ja alastulo (12 kuvaa).")]
        public Sprite[] pendulum;
        [Tooltip("Kahden jalan potku juoksusta (5 kuvaa: polvet koukussa, potku, ojennus, jalat suorana, polvet koukistuvat); alastulo jaloilleen hyppykuvilla.")]
        public Sprite[] dropKick;
        public Sprite[] chairPick, chairThrow, chairSwing, chairSwingBare, chairWalk;
        public Sprite[] bikeRide, bikeMount, bikeGrab;
        public Sprite[] cueIdle, cueWalk, cueSwingA, cueSwingB, cueThrow;   // biljardikeppi: idle 6, huitaisu 11 (osuma 9), paluu 9 (osuma 1), heitto 6   // prätkä (sama runko kuin Roccolla): ajo 6, nousu 8, kiskaisu 10   // tuoli: nosto (0–2 nosto, 3–4 pito, 5 askel), heitto 8, heilautus 8, osuman jälkeen tyhjin käsin 3
        [Tooltip("Rubyn kipuäänet osumasta (rubygasp1–3).")]
        public AudioClip[] hurtSounds;
        [Tooltip("Rubyn iskuäänet (lyönnit ja potkut).")]
        public AudioClip[] attackGrunts;
        [Tooltip("Rubyn erikoisliikkeiden ja yksittäisten potkujen äänet (rubyspecial*).")]
        public AudioClip[] specialGrunts;
        [Tooltip("Juominen baarissa: nielaisut (satunnainen) ja perään aah.")]
        public AudioClip[] gulpSounds;
        public AudioClip aahSound;
        [Tooltip("Maahan kaaduttua ennen nousua, joskus (ei joka kerta).")]
        public AudioClip riseCurse;
        public bool IsComplete => idle != null && idle.Length > 0 && walk != null && walk.Length > 0 && jab != null && jab.Length > 0;
    }

    [Header("Toinen pelattava hahmo")]
    public string characterName = "Rocco";
    public CharacterArt heroine = new CharacterArt();
    /// 0 = Rocco, 1 = Ruby (valittu alkuvalikossa).
    public int AppliedCharacter { get; private set; }
    /// Hahmon äänten voimakkuuskerroin (Ruby 0.9).
    public float VoiceVolume => AppliedCharacter == 1 ? 0.765f : 1f;
    /// Roccon idle-kuvat hahmonvalintaa varten (talteen ennen kuin Rubyn kuvat vaihdetaan tilalle).
    public Sprite[] HeroIdle { get; private set; }
    /// Roccon lyöntikombon kuvat peräkkäin (hahmonvalinnan esittely).
    public Sprite[] HeroCombo { get; private set; }
    /// Roccon omat kombon iskut ja iso koukku (valikon hahmonvalintaa varten, ennen kuin Ruby vaihtaa ne).
    public ComboHit[] HeroHits { get; private set; }
    public Sprite[] HeroBigHook { get; private set; }
    public AudioClip[] HeroGrunts { get; private set; }
    public static float[] BigHookTimesRocco => BigHookTimes;
    /// Lyöntikombon kuvat yhdeksi sarjaksi (tyhjät ohitetaan).
    public static Sprite[] ComboFrames(params Sprite[][] sets)
    {
        var l = new System.Collections.Generic.List<Sprite>();
        foreach (var st in sets) if (st != null) foreach (var x in st) if (x != null) l.Add(x);
        return l.ToArray();
    }
    [HideInInspector] public Sprite[] lowKickSprites, jumpSprites, jumpKickSprites, fallSprites, flipSprites;
    [HideInInspector] public Sprite hurtSprite;
    int[] counterFramesOverride;
    Vector3 bodyBaseScale;   // kuvan oma mittakaava (perspektiivi kertoo tämän)
    Vector3[] counterKeysOverride, counterKeysArtOverride;
    // Ruby: avaimille kohta (eteen, korkeus), johon vihun pää asetetaan (pää jalkojen väliin); vihu kallistuu tarvittaessa
    Vector2[] counterHeadTargets;
    Vector3[] headKeys;   // tämän heiton avaimet pään paikasta laskettuna (null = taulukon avaimet)
    float[] counterSegsOverride;
    int[] counterPosesOverride;
    bool counterThrowTurns = true;   // heiton jälkeen käännytään heittosuuntaan (Roccon kuvat päättyvät niin)
    bool canCarry = true;
    [HideInInspector] public Sprite[] pummelSprites, pummelBigSprites, frontKickSprites, backKickSprites;
    [Header("Ruby: etupotku (eteen + K) ja takapotku (taakse + K, kaataa)")]
    public int frontKickDamage = 10, backKickDamage = 14;
    public float frontKickReach = 2.3f, backKickReach = 2.3f;
    float lastTurnTime = -9f;
    Sprite[] soloSet; float[] soloTimes; int soloImpact; float soloReach; int soloDamage; bool soloKnock;
    int chainIdx = -1; bool chainQueued, backKickQueued;

    /// Rubyn potkusarjan isku: kuvat, kuvakohtaiset ajat (näkyvä lataus ennen potkua), osumakuva ja osuma.
    class KickStep { public Sprite[] sp; public float[] t; public int impact; public int damage; public float reach, lunge; public bool knock; }
    KickStep[] kickChain;   // Ruby: etupotku → matala → keski → korkea (kaataa)

    static float[] Times(params float[] t) => t;

    void StartKickChain(int idx, bool chained)
    {
        var k = kickChain[idx];
        if (k.sp == null || k.sp.Length == 0 || k.t == null || k.t.Length == 0) return;   // kuvat puuttuvat: ei potkua
        chainIdx = idx; chainQueued = false;
        soloSet = k.sp; soloTimes = k.t; soloImpact = k.impact; soloDamage = k.damage; soloReach = k.reach; soloKnock = k.knock;
        kickComboIndex = idx; kickQueued = false;
        attackHit = false;
        attackLunge = ChaseLunge(k.lunge, k.reach);
        if (chained) PlayGrunt(); else PlayGruntMixed();   // sarjan aloittava potku kuin yksittäinen, jatko-osat iskuäänillä
        Enter(State.SoloKick);
        if (chained) stateTime = k.t[0];   // sarjan jatkona alkaa suoraan latauksesta (ei asentokuvaa välissä)
    }

    void StartSoloKick(bool back, int dir)
    {
        facingRight = dir > 0;
        bool b = back && backKickSprites != null && backKickSprites.Length >= 5;
        if (!b && kickChain != null) { StartKickChain(0, false); return; }   // eteen + potku = potkusarjan alku (etupotku)
        if (!b && (frontKickSprites == null || frontKickSprites.Length == 0)) return;   // ei etupotkun kuvia (esim. takapotkun kuvat vajaat)
        chainIdx = -1; chainQueued = false;
        soloSet = b ? backKickSprites : frontKickSprites;
        // takapotku: 0 asento, 1–2 kääntyy, 3 potku (osuma), 4–5 paluu; etupotku: 0–2 nosto, 3–4 potku (osuma 4), 5–7 paluu
        soloTimes = b ? Times(0.06f, 0.08f, 0.09f, 0.16f, 0.07f, 0.07f) : Times(0.04f, 0.05f, 0.08f, 0.05f, 0.13f, 0.06f, 0.05f, 0.05f);
        soloImpact = b ? 3 : 4;
        soloDamage = b ? backKickDamage : frontKickDamage; soloReach = b ? backKickReach : frontKickReach;
        soloKnock = b;
        attackHit = false;
        attackLunge = ChaseLunge(b ? 0.25f : 0.35f, soloReach);
        PlayGruntMixed();
        Enter(State.SoloKick);
    }
    [Header("Rinnuksista-lyönnit (Ruby: kaksi kertaa eteen + lyönti, myös kombon keskellä)")]
    public int pummelDamage = 4, pummelFinalDamage = 8;
    [Tooltip("Rinnuksista-lyöntien staminakulutus (oma arvonsa, ei sama kuin puskulla).")]
    public float pummelStamina = 22f;
    public float pummelReach = 1.6f;
    [Tooltip("Kuinka pitkän matkan Ruby liukuu eteen tarttuessaan (kombossa vihu on työntynyt kauemmas).")]
    public float pummelSlide = 1.4f;
    [Tooltip("Kuinka paljon vihu kallistuu otteessa Rubya kohti (astetta): tavalliset ja isot (Kovis ym.).")]
    public float pummelTilt = 4f, pummelTiltBig = 6f;
    Enemy pummelTarget;
    int pummelCount, pummelQueued;
    bool quickReach;   // nopea ojennus, kun mitään ei ole otettavissa
    float catchBufferUntil;   // nappauspainalluksen muisti (s)
    const float QuickReachTime = 0.2f;
    bool pummelHooks;   // iso vihu ilman omia kuvia: lyönnit koukkuina ylös naamaan
    bool pummelUp;      // iso vihu: oma sarja, lyönnit yläviistoon
    Sprite[] HookArt(int which) => punchCombo != null && punchCombo.Length >= 4 && punchCombo[2 + which].HasAnimation && punchCombo[2 + which].sprites.Length >= 4 ? punchCombo[2 + which].sprites : null;
    float pummelPhase, pummelJolt;
    /// Rinnuksista kiinni: aina onnistuu, stamina kuluu sen mitä on (ennen tyhjä stamina esti otteen kokonaan).
    bool PummelStamina() { if (Boosted) return true; stamina = Mathf.Max(0f, stamina - pummelStamina); staminaRest = staminaRegenWait; return true; }
    bool HasPummel => pummelSprites != null && pummelSprites.Length >= 6;

    [Header("Päät yhteen (Rocco): vastaheitto-nappi + pusku yhtä aikaa (O + U, ohjaimella LT + RT)")]
    [Tooltip("paat_yhteen.png: 5 kuvaa (0 sivuasento, 1 etuasento, 2 kädet sivulle, 3 kynnet auki, 4 veto sisään).")]
    [HideInInspector] public Sprite[] headCrushSprites;
    [Tooltip("Kuinka lähellä (yksikköä) vihun pitää olla kummallakin puolella, jotta ote onnistuu.")]
    public float headCrushReach = 2.4f;
    [Tooltip("Vahinko kummallekin vihulle.")]
    public int headCrushDamage = 30;
    [Tooltip("Kuinka lähellä toisiaan napit pitää painaa (s).")]
    public float headCrushWindow = 0.12f;
    [Tooltip("Stamina, joka kuluu liikkeestä.")]
    public float headCrushStamina = 20f;
    bool HasHeadCrush => AppliedCharacter == 0 && headCrushSprites != null && headCrushSprites.Length >= 5;
    // kuvien kestot: 0 sivuasento, 1 etuasento, 2 kädet sivulle, 3 kynnet (ote), 4 veto sisään; sitten kolahdus ja jälkiliike
    static readonly float[] HeadCrushFrameTimes = { 0.07f, 0.08f, 0.09f, 0.08f };
    const float HeadCrushPull = 0.16f, HeadCrushHold = 0.3f;
    float lastCatchPressAt = -9f;
    Enemy crushLeft, crushRight;
    bool crushGrabbed, crushSmashed;
    float crushStartDist;
    float HeadCrushGripAt => HeadCrushFrameTimes[0] + HeadCrushFrameTimes[1] + HeadCrushFrameTimes[2] + HeadCrushFrameTimes[3] * 0.5f;
    float HeadCrushImpactAt => HeadCrushFrameTimes[0] + HeadCrushFrameTimes[1] + HeadCrushFrameTimes[2] + HeadCrushFrameTimes[3] + HeadCrushPull;

    void StartHeadCrush()
    {
        crushLeft = null; crushRight = null; crushGrabbed = false; crushSmashed = false;
        if (!Boosted) { stamina = Mathf.Max(0f, stamina - headCrushStamina); staminaRest = staminaRegenWait; }
        lastPushPressAt = -9f; lastCatchPressAt = -9f; catchBufferUntil = 0f;
        PlayGruntSpecial();
        Enter(State.HeadCrush);
    }

    /// Lähin tartuttavissa oleva vihu valitulla puolella (-1 vasen, 1 oikea).
    Enemy CrushTarget(int side)
    {
        Vector3 me = transform.position;
        Enemy best = null; float bd = 99f;
        foreach (var e in Enemy.All)
        {
            if (e == null || e.IsDead || !e.isActiveAndEnabled || !e.CanBeGrabbed) continue;
            Vector3 p = e.transform.position; float dx = (p.x - me.x) * side;
            if (dx < 0.2f || dx > headCrushReach || Mathf.Abs(p.y - me.y) > attackDepth + 0.3f) continue;
            if (dx < bd) { bd = dx; best = e; }
        }
        return best;
    }

    void ReleaseHeadCrushTargets()
    {
        if (crushLeft != null) crushLeft.ReleaseKnockdown(0, transform.position.x);
        if (crushRight != null) crushRight.ReleaseKnockdown(0, transform.position.x);
        crushLeft = null; crushRight = null;
    }

    void UpdateHeadCrush(float dt)
    {
        Vector3 me = transform.position;
        // ote: vihut molemmin puolin otetaan päistä kiinni (jos jompikumpi puuttuu, liike jää tyhjäksi)
        if (!crushGrabbed && stateTime >= HeadCrushGripAt)
        {
            crushGrabbed = true;
            var l = CrushTarget(-1); var r = CrushTarget(1);
            if (l != null && r != null)
            {
                crushLeft = l; crushRight = r;
                crushStartDist = Mathf.Max(me.x - l.transform.position.x, r.transform.position.x - me.x, 1.1f);
                l.BeginHeldByPlayer(me.x); r.BeginHeldByPlayer(me.x);
                l.heldAsIdle = true; r.heldAsIdle = true;   // osumakuvassa pää on taakse: käytetään seisovaa kuvaa
            }
        }
        if (crushLeft != null && crushRight != null && !crushSmashed)
        {
            // vihut vedetään kasvokkain: yläruumis kallistuu kohti heroa
            float k = Mathf.Clamp01((stateTime - HeadCrushGripAt) / (HeadCrushImpactAt - HeadCrushGripAt));
            k = k * k * (3f - 2f * k);
            float dist = Mathf.Lerp(crushStartDist, 0.75f, k);
            float tilt = 14f * k;
            crushLeft.SetHeldByPlayer(new Vector3(me.x - dist, me.y - 0.02f, 0f), 0f, -tilt);
            crushRight.SetHeldByPlayer(new Vector3(me.x + dist, me.y - 0.02f, 0f), 0f, tilt);
            if (stateTime >= HeadCrushImpactAt)
            {
                crushSmashed = true;
                HitSpark.Spawn(new Vector3(me.x, me.y + 2.5f, 0f), true, Mathf.RoundToInt(-me.y * 100f) + 5);
                crushLeft.ReleaseKnockdown(headCrushDamage, me.x);   // kaatuu poispäin heroa
                crushRight.ReleaseKnockdown(headCrushDamage, me.x);
                crushLeft = null; crushRight = null;
                HitFx.OnHit(true);
                PlayGrunt();
                if (CameraFollow.Instance != null) CameraFollow.Shake(0.18f, 0.2f);
            }
        }
        if (stateTime >= HeadCrushImpactAt + HeadCrushHold) Enter(State.Ground);
    }

    Sprite HeadCrushSprite()
    {
        float t = stateTime;
        for (int i = 0; i < HeadCrushFrameTimes.Length; i++)
        {
            if (t < HeadCrushFrameTimes[i]) return headCrushSprites[i];
            t -= HeadCrushFrameTimes[i];
        }
        return headCrushSprites[4];
    }

    // ---------------- Spagaattipotku (Ruby): vastaheitto-nappi + pusku yhtä aikaa (L2 + R2) ----------------
    [Header("Spagaattipotku (Ruby)")]
    [Tooltip("ruby_spagaatti.png: 20 kuvaa (0 asento, 1-4 kyykky, 5-9 loikka, 10-14 spagaatti, 15-19 palautuminen).")]
    public Sprite[] splitKickSprites;
    public int splitKickDamage = 28;
    [Tooltip("Ulottuma molemmille puolille (yksikköä).")]
    public float splitKickReach = 3.0f;
    [Tooltip("Stamina, joka kuluu liikkeestä.")]
    public float splitKickStamina = 22f;
    [Tooltip("Nousu loikassa (yksikköä, kuvan oman loikan päälle).")]
    public float splitKickHeight = 1.1f;
    const float SplitLiftFrom = 0.26f, SplitLiftTo = 0.95f;
    bool HasSplitKick => AppliedCharacter == 1 && splitKickSprites != null && splitKickSprites.Length >= 20;
    // kuvien kestot; spagaatti (kuva 10) alkaa 0,51 s kohdalla, jolloin potku osuu
    static readonly float[] SplitKickTimes = { 0.06f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.06f, 0.08f, 0.08f, 0.08f, 0.08f, 0.06f, 0.06f, 0.06f, 0.06f, 0.08f };
    bool splitHit;
    const int SplitHitFrame = 10;

    void StartSplitKick()
    {
        splitHit = false;
        if (!Boosted) { stamina = Mathf.Max(0f, stamina - splitKickStamina); staminaRest = staminaRegenWait; }
        lastPushPressAt = -9f; lastCatchPressAt = -9f; catchBufferUntil = 0f;
        moving = false; running = false;
        PlayGruntSpecial();
        Enter(State.SplitKick);
    }

    float SplitLaunchX(Enemy e)
    {
        float mass = e.bigBody || Enemy.IsHeavyweight(e) ? 0.4f : e.lightweight ? 1.25f : 0.9f;
        return Mathf.Min(22f, drunkLaunchX * mass) * UnityEngine.Random.Range(0.92f, 1.08f);
    }

    void UpdateSplitKick(float dt)
    {
        float hitAt = 0f;
        for (int i = 0; i < SplitHitFrame; i++) hitAt += SplitKickTimes[i];
        Vector3 me = transform.position;
        if (!splitHit && stateTime >= hitAt)
        {
            splitHit = true;
            bool any = false;
            foreach (var e in Enemy.All.ToArray())
            {
                if (e == null || e.IsDead || e.ally || !e.isActiveAndEnabled) continue;
                Vector3 p = e.transform.position; float dx = p.x - me.x;
                if (Mathf.Abs(dx) > splitKickReach || Mathf.Abs(p.y - me.y) > attackDepth + 0.3f) continue;
                if (e.TakeHit(splitKickDamage, me.x, true))
                {
                    float side = dx >= 0f ? 1f : -1f;
                    if (!e.JustBlocked) e.Launch(side * SplitLaunchX(e), 7f);
                    HitSpark.Spawn(new Vector3(p.x - side * 0.35f, p.y + 1.5f, 0f), !e.JustBlocked, Mathf.RoundToInt(-p.y * 100f) + 5, e.JustBlocked);
                    any = true;
                }
            }
            if (any)
            {
                HitFx.OnHit(true);
                if (CameraFollow.Instance != null) CameraFollow.Shake(0.22f, 0.22f);
            }
        }
        // nousu kaarena loikan ajan (kuvissa on jo oma pieni nousu)
        float lk = Mathf.Clamp01((stateTime - SplitLiftFrom) / (SplitLiftTo - SplitLiftFrom));
        height = Mathf.Sin(lk * Mathf.PI) * splitKickHeight;
        float total = 0f;
        foreach (var t in SplitKickTimes) total += t;
        if (stateTime >= total) { height = 0f; Enter(State.Ground); }
    }

    Sprite SplitKickSprite()
    {
        float t = stateTime;
        for (int i = 0; i < SplitKickTimes.Length && i < splitKickSprites.Length; i++)
        {
            if (t < SplitKickTimes[i]) return splitKickSprites[i];
            t -= SplitKickTimes[i];
        }
        return splitKickSprites[splitKickSprites.Length - 1];
    }

    const float PummelReachTime = 0.16f, PummelGripTime = 0.14f, PummelStep = 0.17f;   // yksi lyönti: veto, lyönti, osuma
    const int PummelHits = 5;

    /// Onko edessä hereillä oleva vihollinen (ei liittolainen) annetun matkan sisällä.
    bool FoeInFront(float range)
    {
        Vector3 me = transform.position; float d = facingRight ? 1f : -1f;
        foreach (var e in Enemy.All)
        {
            if (e == null || e.IsDead || e.ally || !e.isActiveAndEnabled || !e.IsAwake) continue;
            Vector3 p = e.transform.position; float dx = (p.x - me.x) * d;
            if (dx > -0.3f && dx <= range && Mathf.Abs(p.y - me.y) <= attackDepth + 0.2f) return true;
        }
        return false;
    }


    void StartPummel(int dir)
    {
        facingRight = dir > 0;
        pummelTarget = null; pummelCount = 0; pummelJolt = 0f;
        attackHit = false;
        PlayGruntSpecial();
        Enter(State.Pummel);
    }

    void UpdatePummel(float dt)
    {
        float d = facingRight ? 1f : -1f;
        Vector3 me = transform.position;
        if (pummelTarget == null)
        {
            if (pummelCount > 0) return;   // viimeinen lyönti jo lähti: jälkiliike (lopetus Updatessa)
            if (stateTime < PummelReachTime)
            {
                // kurotuksen aikana liu'utaan lähimmän kohti otekohtaan (kombossa vihu on työntynyt kauemmas)
                Enemy near = null; float nd = 99f;
                foreach (var e in Enemy.All)
                {
                    if (e == null || e.IsDead || !e.isActiveAndEnabled || !e.CanBeGrabbed) continue;
                    Vector3 p = e.transform.position; float dx = (p.x - me.x) * d;
                    if (dx < 0.2f || dx > pummelReach + pummelSlide || Mathf.Abs(p.y - me.y) > attackDepth) continue;
                    if (dx < nd) { nd = dx; near = e; }
                }
                if (near != null && nd > 1.25f)
                {
                    float left = Mathf.Max(PummelReachTime - stateTime, dt);
                    MoveOnGround(new Vector2(d * Mathf.Min(nd - 1.25f, (nd - 1.25f) / left * dt), 0f));
                }
                return;
            }
            if (!attackHit)
            {
                attackHit = true;   // yksi tarttumisyritys
                Enemy best = null; float bd = 99f;
                foreach (var e in Enemy.All)
                {
                    if (e == null || e.IsDead || !e.isActiveAndEnabled || !e.CanBeGrabbed) continue;
                    Vector3 p = e.transform.position; float dx = (p.x - me.x) * d;
                    if (dx < 0.2f || dx > pummelReach || Mathf.Abs(p.y - me.y) > attackDepth) continue;
                    if (dx < bd) { bd = dx; best = e; }
                }
                if (best != null)
                {
                    pummelTarget = best;
                    pummelUp = best.bigBody && pummelBigSprites != null;
                    pummelHooks = best.bigBody && !pummelUp && HookArt(0) != null && HookArt(1) != null;
                    best.BeginHeldByPlayer(me.x);
                    stateTime = PummelReachTime;   // ajastus alkaa otteesta
                    return;
                }
            }
            if (stateTime >= PummelReachTime + 0.25f) Enter(State.Ground);   // ohi: käsi palaa
            return;
        }
        // vihu pysyy otteessa Rubyn edessä, nytkähtää taakse joka lyönnistä
        pummelJolt = Mathf.MoveTowards(pummelJolt, 0f, 1.2f * dt);
        // vihu vedetään rinnuksista kumaraan (yläruumis Rubya kohti), jotta lyönnit osuvat naamaan myös pitkiin; isot enemmän
        float tiltK = Mathf.Clamp01((stateTime - PummelReachTime) / PummelGripTime);
        float tilt = (pummelTarget.bigBody ? pummelTiltBig : pummelTilt) * tiltK * tiltK * (3f - 2f * tiltK) - pummelJolt * 40f;
        pummelTarget.SetHeldByPlayer(new Vector3(me.x + d * ((pummelHooks ? 1.1f : pummelUp ? 1.2f : 1.25f) + pummelJolt), me.y - 0.02f, 0f), 0f, d * tilt);
        float t = stateTime - PummelReachTime - PummelGripTime;
        if (t < 0f) return;
        int hit = (int)(t / PummelStep);
        float inHit = t - hit * PummelStep;
        if (hit < PummelHits && inHit >= PummelStep * 0.55f && pummelCount == hit)
        {
            pummelCount++;
            Vector3 q = pummelTarget.transform.position;
            HitSpark.Spawn(new Vector3(q.x - d * 0.45f, q.y + (pummelHooks || pummelUp ? 3.05f : 2.45f), 0f), pummelCount == PummelHits, Mathf.RoundToInt(-q.y * 100f) + 5);   // nyrkin korkeudella
            if (pummelCount < PummelHits)
            {
                pummelTarget.HitWhileHeld(pummelDamage);
                pummelJolt = 0.12f;
                HitFx.OnHit(false);
                PlayGrunt();
            }
            else
            {
                // viimeinen lyönti: irti, vihu kaatuu taaksepäin kuin tavallisesta kaatavasta lyönnistä
                pummelTarget.ReleaseKnockdown(pummelFinalDamage, me.x);
                pummelTarget = null;
                HitFx.OnHit(true);
                PlayGrunt();
                if (CameraFollow.Instance != null) CameraFollow.Shake(0.12f, 0.15f);
                stateTime = PummelReachTime + PummelGripTime + PummelHits * PummelStep;   // jälkiliike
            }
        }
    }

    Sprite PummelSprite()
    {
        var sp = pummelUp ? pummelBigSprites : pummelSprites;
        if (stateTime < PummelReachTime) return sp[0];
        float t = stateTime - PummelReachTime;
        if (pummelTarget == null && pummelCount == 0) return sp[0];   // ohi
        if (t < PummelGripTime) return sp[1];
        t -= PummelGripTime;
        int hit = (int)(t / PummelStep);
        if (pummelHooks)
        {
            // iso vihu: etu- ja takakoukku vuorotellen ylös naamaan, viimeinen takakoukku jää hetkeksi
            var hk = HookArt(hit >= PummelHits || hit % 2 == 1 ? 1 : 0);
            if (hit >= PummelHits) return hk[3];
            float kk = (t - hit * PummelStep) / PummelStep;
            return kk < 0.3f ? hk[1] : kk < 0.55f ? hk[2] : hk[3];
        }
        if (hit >= PummelHits) return sp[5];                          // viimeinen lyönti jää hetkeksi
        float k = (t - hit * PummelStep) / PummelStep;
        bool last = hit == PummelHits - 1;
        return k < 0.3f ? sp[2] : k < 0.55f ? sp[3] : (last ? sp[5] : sp[4]);
    }
    Sprite[] liftArt, heaveArt;   // isompi nosto- ja heittosarja (Ruby)
    System.Collections.Generic.Dictionary<int, ThrowPose.Grip> smallGrips;   // käden paikat pullonostossa (null = Rocco)
    bool knockedDown;   // kaatava isku (ei heitto): omat kaatumiskuvat, jos on

    void ApplyHeroine()
    {
        var a = heroine;
        if (a == null || !a.IsComplete) return;
        AppliedCharacter = 1;
        LoadPanArt();
        drinkLoadedFor = -1; drinkSprites = null;
        characterName = string.IsNullOrEmpty(a.name) ? "Ruby" : a.name;
        idleSprites = a.idle;
        actionSprites = new[] { a.idle[0] };   // varakuva: Roccon kuvat eivät näy koskaan
        walkSprites = a.walk; walkFrameTime = 0.1f;
        runSprites = a.run; runSpriteFrameTime = 0.05f;   // täysi juoksusykli (14 kuvaa, n. 0,7 s)
        punchCombo = new[]
        {
            Hit("Jab",        a.jab,      3, 0.045f, 0.09f, 0.18f,  6, 1.6f, false),
            Hit("Takasuora",  a.cross,    3, 0.05f,  0.11f, 0.26f,  8, 1.7f, false),
            Hit("Etukoukku",  a.leadHook, 3, 0.05f,  0.11f, 0.22f,  8, 1.6f, false),
            Hit("Takakoukku", a.rearHook, 3, 0.055f, 0.16f, 0.30f, 14, 1.7f, true),
        };
        quickUppercutRuby = Hit("Alakoukku", a.rearHook, 3, 0.045f, 0.12f, 0.30f, 14, 1.7f, true);   // väistöstä nouseva nopea koukku (kaataa)
        lowKickSprites = a.lowKick;
        sideKickSprites = a.midKick; sideKickFrameTime = 0.06f; sideKickImpactFrame = 2; sideKickImpactHold = 0.14f; sideKickArtOffset = 0f; sideKickReach = 2.3f;
        hiKickSprites = a.highKick; hiKickFrameTime = 0.055f; hiKickImpactFrame = 2; hiKickImpactHold = 0.14f; hiKickArtOffset = 0f;
        jumpSprites = a.jump; jumpKickSprites = a.jumpKick; flipSprites = a.flip;
        if (a.special != null && a.special.Length > 0)
        {
            specialSprites = a.special;
            if (a.special.Length == 37)
            {
                // yksi pyörähdys: alku ja pyörähdys (0–10), suoraan loppuun (31–36; kuva 31 jatkaa kuvan 10 potkusta)
                var t = new System.Collections.Generic.List<Sprite>();
                for (int i = 0; i <= 10; i++) t.Add(a.special[i]);
                for (int i = 31; i <= 36; i++) t.Add(a.special[i]);
                specialSprites = t.ToArray();
            }
            mayhemSprites = a.special.Length == 37 ? System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(System.Linq.Enumerable.Skip(a.special, 2), 30)) : null;   // mayhem-silmukka: vain jatkuva pyörähdys (ei asentokuvia, jotka pysäyttäisivät)
            specialFrameTime = 0.065f;                       // 17 kuvaa = n. 1,1 s, rauhallisempi kuvatahti
            float specialLen = specialFrameTime * specialSprites.Length;
            specialHitFrom = 0.12f; specialHitTo = specialLen - 0.3f; specialHitEvery = 0.4f;
            specialDamage = 10; specialReach = 2.6f;
        }
        // kärrynpyörä: kuvat on keskitetty, joten liike eteen tehdään koodissa koko pyörähdyksen ajan (kuvat 1–7)
        pushSprites = a.cartwheel; pushFrameTime = 0.07f; pushImpactFrame = 4; pushImpactHold = 0.12f;
        pushLunge = 2.4f; pushLungeTime = 7 * pushFrameTime + pushImpactHold; pushReach = 2.0f; pushDamage = 12;
        if (a.block != null && a.block.Length >= 4) blockSprites = new[] { a.block[0], a.block[1], a.block[3], a.block[2], a.block[0] };
        if (a.counterThrow != null && a.counterThrow.Length >= 10)
        {
            counterThrowSprites = a.counterThrow;
            // nousu käsille rauhallisesti, jalat vihun pään ympärille, veto alas kiihtyen: vihu lentää Rubyn yli selän taakse
            // kyykky → nousu käsille → käsiseisonta → jalat alas vihun pään ympärille (PITO: pää jalkojen välissä)
            // → veto alas kiihtyen → irti; lopuksi makuu, kyykky ja asento
            counterFramesOverride = new[] { 1, 2, 4, 5, 6, 6, 7, 8, 9 };
            counterSegsOverride = new[] { 2.0f, 2.0f, 1.6f, 2.6f, 1.5f, 0.7f };   // kaksi viimeistä väliä kiihtyvät
            counterKeysOverride = new[]
            {
                new Vector3( 0.95f, 1.50f,   0f),   // ote, Ruby kyykyssä
                new Vector3( 0.90f, 1.50f,   0f),   // Ruby nousee käsilleen (jalat heilahtavat taakse)
                new Vector3( 0.85f, 1.50f,   0f),   // käsiseisonta vihun edessä
                new Vector3( 0.85f, 1.50f,   8f),   // jalat alas pään ympärille: pää Rubyn jalkojen välissä
                new Vector3( 0.85f, 1.50f,   8f),   // pito
                new Vector3( 0.05f, 2.50f, 110f),   // veto alas: vihu kiepsahtaa yli
                new Vector3(-1.00f, 1.40f, 200f),   // irti selän taakse
            };
            counterKeysArtOverride = new[]
            {
                new Vector3( 0.95f, 1.50f,  0f),
                new Vector3( 0.90f, 1.50f,  0f),
                new Vector3( 0.85f, 1.50f,  0f),
                new Vector3( 0.85f, 1.50f,  0f),
                new Vector3( 0.85f, 1.50f,  0f),
                new Vector3( 0.00f, 3.00f,  5f),
                new Vector3(-1.00f, 2.40f, 10f),
            };
            counterPosesOverride = new[] { 1, 2, 2, 2, 2, 4, 5 };   // vihun omat kuvat: pidossa vielä otekuva
            // pään paikka Rubyn kuvissa: käsiseisonnassa jalat laskeutuvat pään ympärille, pidossa pää reisien ja säärten välissä
            counterHeadTargets = new[]
            {
                new Vector2(0.75f, 2.30f),   // kyykky: vihu vielä pystyssä edessä
                new Vector2(0.55f, 2.25f),   // nousu käsille
                new Vector2(0.35f, 2.20f),   // käsiseisonta: pää säärten edessä
                new Vector2(0.22f, 2.10f),   // jalat pään ympärillä (kuva 5)
                new Vector2(0.32f, 1.95f),   // veto alas alkaa (kuva 6)
            };
            counterThrowFrameTime = 0.1f; counterThrowEndHold = 0.45f; counterThrowSlide = 0.3f;
            counterThrowTurns = false;   // Ruby nousee samaan suuntaan kuin aloitti
        }
        if (a.thrown != null && a.thrown.Length >= 8)
        {
            var t = a.thrown;   // 0 kallistuu, 1–3 lento ylösalaisin, 4 isku maahan, 5 pomppu, 6–7 makaa
            thrownSprites = new[] { t[0], t[0], t[1], t[2], t[3], t[4], t[5], t[7] };
        }
        if (a.fall != null && a.fall.Length >= 8) { fallSprites = a.fall; hurtSprite = a.fall[1]; }
        if (a.getup != null && a.getup.Length > 0)
        {
            kipUpSprites = a.getup; kipUpFrameTime = 0.045f;
            if (a.getup.Length == 36)
            {
                // windmill: ponnistus (0–7) ripeästi, pyörähdys (8–23) rauhallisemmin, nousu asentoon (24–35)
                kipUpTimes = new float[36];
                for (int i = 0; i < 36; i++) kipUpTimes[i] = i < 8 ? 0.045f : i < 24 ? 0.07f : 0.05f;
                getupSweep = true;
            }
        }
        // esineet: pullot ja lasit (pieni) sekä laatikot, tynnyrit ja pöydät (iso); tuolit ja renkaat eivät
        smallItemSprites = a.smallItem != null && a.smallItem.Length >= 12 ? a.smallItem : null;
        smallGrips = ThrowPose.Ruby;
        pummelSprites = a.pummel;
        if (a.hurtSounds != null && a.hurtSounds.Length > 0) hurtSounds = a.hurtSounds;          // Rubyn omat äänet
        if (a.attackGrunts != null && a.attackGrunts.Length > 0) attackGrunts = a.attackGrunts;
        specialGrunts = a.specialGrunts;
        riseCurse = a.riseCurse;
        pummelBigSprites = a.pummelBig != null && a.pummelBig.Length >= 6 ? a.pummelBig : null;
        pummelTilt = 4f; pummelTiltBig = 6f;   // pieni kumara riittää, kun isoille on omat yläviistoon-lyönnit
        frontKickSprites = a.frontKick != null && a.frontKick.Length >= 6 ? a.frontKick : null;
        backKickSprites = a.backKick != null && a.backKick.Length >= 5 ? a.backKick : null;
        // potkusarja: etupotku → matala → keski → korkea (kaataa). Jokaisessa näkyvä lataus (polvi ylös) ennen potkua, ripeä tahti.
        if (frontKickSprites != null && a.lowKick != null && a.lowKick.Length >= 5 && a.midKick != null && a.midKick.Length >= 5 && a.highKick != null && a.highKick.Length >= 5)
        {
            kickChain = new[]
            {
                new KickStep { sp = frontKickSprites, t = Times(0.032f, 0.04f, 0.064f, 0.04f, 0.104f, 0.048f, 0.04f, 0.04f), impact = 4, damage = 9,  reach = 2.2f, lunge = 0.3f },
                new KickStep { sp = a.lowKick,  t = Times(0.032f, 0.072f, 0.096f, 0.048f, 0.04f), impact = 2, damage = 8,  reach = 1.9f, lunge = 0.2f },
                new KickStep { sp = a.midKick,  t = Times(0.032f, 0.08f, 0.112f, 0.056f, 0.04f), impact = 2, damage = 10, reach = 2.3f, lunge = 0.25f },
                new KickStep { sp = a.highKick, t = Times(0.032f, 0.096f, 0.128f, 0.064f, 0.056f), impact = 2, damage = 12, reach = 2.2f, lunge = 0.25f, knock = true },
            };
        }
        // Rubyn kestävyys: liikkeet kuluttavat vähemmän ja stamina palautuu nopeammin kuin Roccolla
        jumpStamina *= 0.8f; specialStamina *= 0.8f; pushStamina *= 0.8f; throwStamina *= 0.8f;
        runStaminaPerSecond *= 0.8f; staminaRegenPerSecond *= 1.3f; staminaRegenWait *= 0.8f;
        carryWalkSprites = a.bigCarry != null && a.bigCarry.Length > 0 ? a.bigCarry : null; carryPoseSprite = null; carrySprites = null;
        if (a.bigLift != null && a.bigLift.Length >= 6 && a.bigThrow != null && a.bigThrow.Length >= 6)
        {
            var L = a.bigLift; var T = a.bigThrow;
            liftArt = new[] { L[0], L[1], L[2], L[3], L[4], T[0] };     // kurotus, kyykky, nosto, rinnalle, pään yli, kantoasento
            heaveArt = T;                                              // pään yllä, taakse, heitto, jälkiliike
            carrySprites = new[] { L[1], L[3], T[0], T[2], T[4], T[5] };   // varalle (Roccon 6 kuvan rakenne)
            carryHeight = 3.44f; liftTime = 0.45f; crateThrowTime = 0.4f;
        }
        canCarry = smallItemSprites != null || carrySprites != null;
        scissorSprites = null; kneeSprites = null; kneeStrikeSprites = null; monkeyFlipSprites = null;
        // kahden jalan potku juoksusta: Ruby putoaa jaloilleen (ei kip-upia)
        dropKickSprites = a.dropKick != null && a.dropKick.Length >= 5 ? a.dropKick : null;
        dropKickLandsOnFeet = dropKickSprites != null;
        if (dropKickLandsOnFeet) { dropKickHeight = 2.6f; dropKickSpeed = 12f; dropKickDamage = 22; }
        pendulumSprites = a.pendulum != null && a.pendulum.Length >= 15 ? a.pendulum : null;
        pendulumAir = 2.4f;            // Ruby hyppää heiluripotkussa korkealle (oli 1,6)
        pendulumLunge = 2.0f;          // ja syöksyy pidemmälle kiihtyen (oli 1,2)
        bigHookLaunchUp = 19.5f;       // vihut lentävät voimalyönnistä ja heiluripotkusta vähän korkeammalle (Rocco 17)
        if (a.power != null && a.power.Length >= 10)
        {
            // voimalyönti: 0 asento, 1–3 kyykky ja nyrkit ylös (latausta), 4 ponnistus, 5 isku, 6–8 ilmassa, 9 alastulo
            bigHookSprites = a.power;
            bigHookTimesOverride = new[] { 0.05f, 0.07f, 0.09f, 0.32f, 0.05f, 0.05f, 0.06f, 0.07f, 0.08f, 0.14f };   // syvä kyykky (3) pysähtyy latautumaan, muu normaalivauhtia
            bigHookImpactIdx = 5; bigHookComboIdx = 2; bigHookAir = 1.9f; bigHookAirDrift = 1.6f;   // korkeampi ja pidempi nousu (oli 0,9 / 1,0)
            bigHookSlide = 5.5f; bigHookLaunchX = 4f;                                                     // räjähtävä liuku, vihut lentävät kauemmas
            bigHookTimesOverride[4] = 0.08f;                                                              // ponnistus: näkyvä kiihdytys eteen
            bigHookTimesOverride[6] = 0.07f; bigHookTimesOverride[7] = 0.09f; bigHookTimesOverride[8] = 0.1f;   // ilmassa vähän pidempään (korkeampi kaari)
        }
        else bigHookSprites = null;
        chairPickSprites = chairHoldSprites = chairWalkSprites = chairSmashSprites = chairThrowSprites = chairSwingSprites = chairSwingBareSprites = null;
        // biljardikeppi: Rubyn omat kuvat (kävelyä ei vielä: liukuu idle-kuvilla)
        cueWalkSprites = a.cueWalk != null && a.cueWalk.Length > 0 ? a.cueWalk : null;
        bool rc = a.cueIdle != null && a.cueIdle.Length > 0;
        cueIdleSprites = rc ? a.cueIdle : null;
        cueSwingASprites = rc ? a.cueSwingA : null; cueSwingBSprites = rc ? a.cueSwingB : null; cueThrowSprites = rc ? a.cueThrow : null;
        CueSwingATimes = new[] { 0.05f, 0.05f, 0.05f, 0.05f, 0.08f, 0.04f, 0.035f, 0.035f, 0.04f, 0.12f, 0.1f }; cueAImpact = 9;   // taakse, pään yli, eteen
        CueSwingBTimes = new[] { 0.04f, 0.04f, 0.04f, 0.05f, 0.07f, 0.06f, 0.05f, 0.05f, 0.08f };
        rubyChair = a.chairPick != null && a.chairPick.Length >= 5 && a.chairThrow != null && a.chairThrow.Length >= 8
                    && a.chairSwing != null && a.chairSwing.Length >= 6 && a.chairSwingBare != null && a.chairSwingBare.Length > 0;
        if (rubyChair)
        {
            chairPickSprites = a.chairPick;
            chairHoldSprites = new[] { a.chairPick[3], a.chairPick[4] };
            chairWalkSprites = a.chairWalk != null && a.chairWalk.Length > 0 ? a.chairWalk : null;
            // seisonta tuoli kädessä: kävelyn kuva, jossa jalat vierekkäin (sama tuolin asento kuin kävellessä), kunnes oma idle tulee
            if (chairWalkSprites != null && chairWalkSprites.Length >= 10) chairHoldSprites = new[] { chairWalkSprites[4] };
            chairSwingSprites = a.chairSwing; chairSwingBareSprites = a.chairSwingBare; chairSmashSprites = a.chairSwingBare; chairThrowSprites = a.chairThrow;
        }
        ringTakeSprites = ringThrowSprites = ringSmashSprites = ringWalkSprites = ringIdleSprites = ringPickSprites = null;
    }

    static ComboHit Hit(string label, Sprite[] sp, int impact, float frameTime, float hold, float lunge, int damage, float reach, bool knockdown)
    {
        return new ComboHit
        {
            name = label, sprites = sp, frameTime = frameTime,
            impactFrame = Mathf.Min(impact, Mathf.Max(0, (sp != null ? sp.Length : 1) - 1)), impactHold = hold,
            windupTime = 0.05f, frame = 0, duration = 0.2f, lunge = lunge, damage = damage, reach = reach, knockdown = knockdown,
        };
    }

    enum State { Ground, JumpSquat, Air, Landing, Punch, Kick, Recovery, Hurt, Special, SideKick, Grabbed, Thrown, Down, KipUp, Push, Block, Catch, CounterThrow, Lift, Carry, CrateThrow, HiKick, SmallPick, SmallThrow, KneeStrike, KneeDash, DropKick, ChairPick, ChairHold, ChairSwing, ChairSmash, ChairThrow, RingTake, RingPick, RingHold, RingThrow, RingSmash, BigHook, Pummel, SoloKick, Pendulum, CuePick, CueHold, CueThrow, CueSwingA, CueSwingB, Drink, WhipCatch, PieHit, HeadCrush, Eat, LidPick, LidHold, LidThrow, SplitKick, SkatePunch, PanPick, PanHold, PanSwing, PanThrow, Duck, Counter, Elbow, SpinPunch, AxeKick, SpinKick }

    int comboIndex;
    /// Hero on kesken nyrkkikombon: myöhemmästä iskusta (indeksi 1+) tai jonossa on jo seuraava isku. Vihu ei vastaiskulla katkaise tällaista sarjaa.
    public bool InPunchChain => IsAttackState(state) && (chainLinks >= 1
        || (state == State.Punch && (comboQueued || flurryKickQueued || backKickQueued || kneeStrikeQueued || comboScissorQueued || bigHookQueued || pendulumQueued)));
    /// Montako iskua on ketjutettu edellisestä suoraan (isku alkaa toisesta iskusta, ei maasta/palautuksesta). 0 = yksittäinen isku.
    int chainLinks;
    static bool IsAttackState(State s) =>
        s == State.Punch || s == State.Kick || s == State.SideKick || s == State.HiKick || s == State.KneeStrike || s == State.KneeDash
        || s == State.DropKick || s == State.BigHook || s == State.Pummel || s == State.SoloKick || s == State.Pendulum || s == State.Special || s == State.Elbow || s == State.SpinPunch || s == State.AxeKick || s == State.SpinKick;
    bool comboQueued;

    State state = State.Ground;
    float stateTime;
    float height;          // korkeus maasta (hyppy)
    float verticalVel;
    Vector2 airVel;
    bool jumpKick;
    float jumpKickTime;
    bool facingRight = true;
    bool moving;
    float animClock;
    float rubyWalkClock;
    // Kaksi kuuden kuvan askelta: jalan palautuksen loppukuvia ei pidetä yhtä pitkään kuin tukivaihetta.
    static readonly float[] RubyWalkTimes = { 0.09f, 0.085f, 0.08f, 0.08f, 0.075f, 0.07f,
        0.09f, 0.085f, 0.08f, 0.08f, 0.075f, 0.07f };
    const float RubyWalkCycle = 0.96f;

    void Awake()
    {
        LoadPanArt();
        if (Players.Cloning) return;   // P2:n mallikopio: Awake ei tee mitään (kopio pysyy puhtaana, hahmo asetetaan vasta synnyttäessä)
        if (playerIndex == 0) Players.MakeTemplate(this);
        Players.Register(this);
        maxHealth = GameSettings.StartHealth; healthBoost = 0;   // vaikeustaso: alkuenergia (voimakuvakkeet pidentävät palkkia)
        { int lb = BossPerks.LifeBonus(maxHealth); maxHealth += lb; healthBoost += lb; }   // pomopudotukset: +10 % per voitettu energiapomo
        SortByFrameNumber(idleSprites);
        HeroIdle = idleSprites;
        SortByFrameNumber(actionSprites);
        SortByFrameNumber(walkSprites);
        SortByFrameNumber(smallItemSprites);
        SortByFrameNumber(dropKickSprites);
        SortByFrameNumber(ringTakeSprites); SortByFrameNumber(ringThrowSprites); SortByFrameNumber(ringPickSprites); SortByFrameNumber(ringSmashSprites); SortByFrameNumber(ringWalkSprites); SortByFrameNumber(ringIdleSprites); SortByFrameNumber(bigHookSprites);
        SortByFrameNumber(chairPickSprites); SortByFrameNumber(chairHoldSprites); SortByFrameNumber(chairWalkSprites);
        SortByFrameNumber(chairSmashSprites); SortByFrameNumber(chairThrowSprites); SortByFrameNumber(chairSwingSprites); SortByFrameNumber(chairSwingBareSprites); SortByFrameNumber(cueIdleSprites); SortByFrameNumber(cueWalkSprites); SortByFrameNumber(cueThrowSprites); SortByFrameNumber(cueSwingASprites); SortByFrameNumber(cueSwingBSprites);
        SortByFrameNumber(kneeStrikeSprites);
        SortByFrameNumber(runSprites);
        SortByFrameNumber(specialSprites);
        SortByFrameNumber(thrownSprites);
        SortByFrameNumber(kipUpSprites);
        SortByFrameNumber(pushSprites);
        SortByFrameNumber(blockSprites);
        SortByFrameNumber(counterThrowSprites);
        SortByFrameNumber(whipCatchSprites);
        SortByFrameNumber(rubyWhipCatchSprites);
        SortByFrameNumber(pieHitSprites); SortByFrameNumber(rubyPieHitSprites);
        SortByFrameNumber(kneeSprites);
        SortByFrameNumber(monkeyFlipSprites);
        SortByFrameNumber(carrySprites);
        SortByFrameNumber(hiKickSprites);
        SortByFrameNumber(scissorSprites);
        SortByFrameNumber(carryWalkSprites);
        HeroHits = punchCombo; HeroBigHook = bigHookSprites; HeroGrunts = attackGrunts;
        if (punchCombo != null) HeroCombo = ComboFrames(System.Array.ConvertAll(punchCombo, c => c.HasAnimation ? c.sprites : null));
        if ((Players.SpawnCharacter >= 0 ? Players.SpawnCharacter : GameSettings.Character) == 1) ApplyHeroine();   // hahmonvalinta (järjestyksen jälkeen: osa sarjoista järjestetään uudelleen)
        // Roccon hyppy videosta (Resources/Hyppy/rocco_hyppy_00…08): 0 seisoo, 1 kyykky, 2–6 ilmassa nopeuden mukaan, 7–8 alastulo
        if (AppliedCharacter == 0 && (jumpSprites == null || jumpSprites.Length < 9))
        {
            var l = new System.Collections.Generic.List<Sprite>();
            for (int i = 0; i < 9; i++) { var sp = Resources.Load<Sprite>("Hyppy/rocco_hyppy_" + i.ToString("00")); if (sp == null) break; l.Add(sp); }
            if (l.Count == 9) jumpSprites = l.ToArray();
        }
        groundHeight = TargetGroundHeight();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;   // 2D-ääni
        health = maxHealth;
        stamina = maxStamina;
        if (shadow != null && shadow.sprite == null)
            shadow.sprite = CreateShadowSprite();
    }

    void Update()
    {
#if UNITY_EDITOR
        if (playerIndex == 0 && Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame) money += 1000;   // testausta varten: F9 = +1000 mk (vain editorissa)
#endif
        if (PokerService.BlocksCombat) return;
        float dt = Time.deltaTime * (Boosted ? boostHeroSpeed : 1f);   // pärinä: kaikki liikkeet nopeutuvat
        heroDt = dt;
        Enemy.TimeScale = Players.AnyBoosted ? boostEnemySlow : 1f;
        float tempo = 1f;   // Rubyn ketju: kaikki iskut 10 % nopeammin, tuplanyrkki enemmän
        if (AppliedCharacter == 1 && megaPos >= 1 && RubyChainState) tempo = state == State.BigHook ? 1.35f : 1.1f;
        stateTime += dt * (state == State.AxeKick || state == State.SpinKick ? moveSpeedMul : 1f) * tempo;
        animClock += dt;

        if (invulnTimer > 0f)
        {
            invulnTimer -= dt;
            if (body != null) body.enabled = (invulnTimer <= 0f || Mathf.FloorToInt(invulnTimer * 12f) % 2 == 0) && !BullHidden;
        }
        if (BullHidden && body != null) body.enabled = false;
        if (GameOver) { ApplyVisual(); return; }
        if (GameMenu.IsOpen || InventoryView.IsOpen) { ApplyVisual(); return; }   // valikko tai inventaario auki: ei ohjausta
        UpdateStamina(dt);

        Vector2 move = Scripted ? ScriptedMove : ReadMove();
        // eteen-ylös (vino) saksipotkua varten
        if (move.y > 0.4f && Mathf.Abs(move.x) > 0.4f) { upFwdTime = Time.time; upFwdDir = Mathf.Sign(move.x); }
        // kaksi kertaa eteenpäin (napautus) + potku = liukupolvi
        if (Mathf.Abs(move.x) > 0.5f && Mathf.Abs(prevMoveX) <= 0.3f)
        {
            float tdir = Mathf.Sign(move.x);
            if (tdir == lastTapDir && Time.time - lastTapTime <= doubleTapWindow) { dashArmedUntil = Time.time + 0.6f; dashDir = tdir; }
            lastTapDir = tdir; lastTapTime = Time.time;
        }
        prevMoveX = move.x; rubyMoveNow = move;
        // Ruby: kierrepotku = eteen, sitten taakse (suunnanvaihto 0,4 s sisällä) + potku; potku kääntyy alkuperäiseen suuntaan
        {
            int sgn = Mathf.Abs(move.x) > 0.5f ? (int)Mathf.Sign(move.x) : 0;
            if (sgn != 0)
            {
                if (sgn != lastDirSign && lastDirSign != 0 && Time.time - lastDirTime <= 0.4f) { spinArmedUntil = Time.time + 0.5f; spinFaceRight = lastDirSign > 0; }
                lastDirSign = sgn; lastDirTime = Time.time;
            }
        }
        // alas, eteen + lyönti = iso koukku
        // alas pitää painaa suoraan (ei vinoon kävellessä), sitten eteen: muuten alaviistoon kävely + lyönti laukaisisi koukun
        if (move.y < -0.5f && Mathf.Abs(move.x) < 0.35f) downInputTime = Time.time;
        if (Mathf.Abs(move.x) > 0.5f && Time.time - downInputTime <= 0.3f) { downFwdTime = Time.time; downFwdDir = Mathf.Sign(move.x); downInputTime = -9f; }
        bool jumpPressed = !Scripted && JumpPressed();
        bool punchPressed = !Scripted && PunchPressed();
        if (punchPressed) lastPunchPressTime = Time.time;
        if (jumpPressed) lastJumpPressTime = Time.time;
        // pudotuspotku: juoksusta lyönti ja hyppy (lähes) yhtä aikaa
        bool bigHookInput = HasBigHook && punchPressed && Time.time - downFwdTime <= 0.25f;
        // Rubyn rinnuksista-lyönnit: kaksi kertaa eteen + lyönti (alas, eteen + lyönti on voimalyönti)
        int pummelDir = HasPummel && punchPressed && Time.time <= dashArmedUntil ? (dashDir >= 0f ? 1 : -1) : 0;
        bool dropKickInput = HasDropKick && Mathf.Abs(lastPunchPressTime - lastJumpPressTime) <= 0.12f && (punchPressed || jumpPressed);
        bool kickPressed = !Scripted && KickPressed();
        if (kickPressed) lastKickPressTime = Time.time;
        MegaFilter(ref punchPressed, ref kickPressed);   // kymmenen iskun kombo (L L K K L K L L K K L)
        {
            // ketjun aikana: ilmaosumat sallittu ja kaatuminen pehmeä; lopetusliike (uppercut) lennättää kunnolla; saksipotku nostaa korkealle
            bool megaOn = ChainArt && megaPos >= (AppliedCharacter == 1 ? 2 : 3) && Time.time - megaLastTime < (AppliedCharacter == 1 ? 3f : 3.5f);
            bool finisher = AppliedCharacter == 1 ? state == State.Pendulum && megaPos > RubyPattern.Length
                : (state == State.BigHook || (state == State.Punch && comboIndex == punchCombo.Length - 1)) && megaPos >= MegaPattern.Length;
            if (megaOn)
            {
                Enemy.ChainJuggle = true; megaOwner = true;
                Enemy.ChainSoft = !finisher;
                Enemy.ChainUp = state == State.Air && scissor ? 7.4f : 6.2f;   // saksipotku nostaa vain vähän
                Enemy.ChainMaxHeight = AppliedCharacter == 1 ? (state == State.BigHook ? 2.0f : 0.8f) : 99f;   // Ruby: vihu ei nouse ilmaan kombon aikana (tuplanyrkissä vähän)
            }
            else if (megaOwner) { Enemy.ChainJuggle = false; Enemy.ChainSoft = false; Enemy.ChainMaxHeight = 99f; megaOwner = false; }   // vain ketjun aloittanut pelaaja nollaa (kaksinpeli)
        }
        MegaExecute();
        bool pendulumInput = HasPendulum && kickPressed && Time.time - downFwdTime <= 0.3f;   // Ruby: alas, eteen + potku
        bool axeKickInput = HasRubyMoveArt && kickPressed && move.y > 0.5f && Mathf.Abs(move.x) < 0.5f;   // Ruby: ylös + potku = kirvespotku
        bool spinKickInput = HasRubyMoveArt && kickPressed && Time.time <= spinArmedUntil;               // Ruby: eteen, taakse + potku = kierrepotku
        bool specialPressed = !Scripted && SpecialPressed();
        bool pushPressed = !Scripted && PushPressed();
        bool blockHeld = !Scripted && BlockHeld();
        if ((pushPressed || (!Scripted && CoopInput.L3Pressed(playerIndex))) && blockHeld && BossPerks.TryBull(this)) pushPressed = false;   // suojaus + pusku/kärrynpyörä: muutu häräksi (taikurin kyky)
        if (pushPressed) lastPushPressAt = Time.time;
        if (specialPressed && blockHeld && BossPerks.TrySummonSkeletons(this)) specialPressed = false;   // suojaus + erikoisliike: Temppelin kuninkaan luurankojen kutsu
        if (!(blockHeld && move.y < -0.5f)) duckReady = true;   // alasväistö vaatii uuden painalluksen (alas + suojaus)
        bool catchPressed = !Scripted && CatchPressed();
        // nappauspainallus muistetaan hetken: toimii heti edellisen liikkeen loputtua (ennen hukkui)
        if (catchPressed) { catchBufferUntil = Time.time + 0.18f; lastCatchPressAt = Time.time; }
        // päät yhteen: vastaheitto-nappi + pusku (lähes) yhtä aikaa vapaana maassa tai heti ensimmäisen napin aloittaman liikkeen alussa
        if ((HasHeadCrush || HasSplitKick) && Bottle.HeldBy(this) == null && carried == null
            && (state == State.Ground || ((state == State.Push || state == State.Catch) && stateTime < headCrushWindow + 0.05f))
            && Mathf.Abs(lastCatchPressAt - lastPushPressAt) <= headCrushWindow && (catchPressed || pushPressed))
        {
            if (HasSplitKick) StartSplitKick(); else StartHeadCrush();   // Rocco: päät yhteen, Ruby: spagaattipotku
        }
        bool catchNow = catchPressed || (Time.time <= catchBufferUntil && state == State.Ground);
        // esineen poiminta omalla napilla (E / toimintanappi); sama nappi myös heittää kädessä olevan esineen
        bool pickPressed = !Scripted && PickPressed();
        if (pickPressed) pickBufferUntil = Time.time + 0.18f;
        bool pickNow = pickPressed || (Time.time <= pickBufferUntil && state == State.Ground);
        bool picking = state == State.SmallPick || state == State.PanPick || state == State.CuePick || state == State.ChairPick || state == State.Lift || state == State.RingTake || state == State.RingPick;
        if ((catchPressed || pickPressed) && picking) throwQueued = true;   // painettiin uudelleen jo noston aikana: heitto heti, kun esine on käsissä
        bool releaseThrow = ((catchPressed || pickPressed) && !picking) || throwQueued;   // 1. painallus nostaa, 2. painallus heittää

        UpdateGroundHeight(dt);

        // poimintanappi pohjassa 0,45 s vapaana maassa: taskun Bööni juodaan
        if (!Scripted && (HasBooni || HasPocketFood) && state == State.Ground && PickHeld())
        {
            pickHoldTime += Time.deltaTime;
            if (pickHoldTime >= 0.45f) { pickHoldTime = 0f; if (HasPocketFood && (NeedsFood || !HasBooni)) UsePocketFood(); else if (HasBooni) UseBooni(); }   // eväs ensin, jos energiaa tai staminaa puuttuu; muuten Bööni
        }
        else pickHoldTime = 0f;

        switch (state)
        {
            case State.Ground:
                if (kickPressed && Time.time - duckEndedAt <= 0.35f && HasDuckKick && Bottle.HeldBy(this) == null) { StartDuckKick(); break; }   // potku heti väistön jälkeen: polviisku
                if (pummelDir != 0 && Bottle.HeldBy(this) == null && PummelStamina()) { dashArmedUntil = -9f; StartPummel(pummelDir); break; }
                if (bigHookInput) { StartBigHook(); break; }
                if (dropKickInput && (running || Skating) && UseStamina(jumpStamina)) { StartDropKick(); break; }
                if (jumpPressed && UseStamina(jumpStamina))
                {
                    // muista juoksu ja vauhti, jotta ne säilyvät hypyssä
                    jumpFromRun = running;
                    squatVel = moving ? lastGroundVel : Vector2.zero;
                    Enter(State.JumpSquat);
                    break;
                }
                // combo-breaker: suojaus ja lyönti yhtä aikaa vihun hyökätessä (ennen osumaa tai kombon keskellä); jos vihu ei vielä hyökkää, yritys muistetaan 0,25 s
                if (blockHeld && punchPressed && HasBlock) { if (StartCounterIfPossible()) break; counterBufferUntil = Time.time + 0.25f; }
                else if (blockHeld && HasBlock && Time.time < counterBufferUntil && StartCounterIfPossible()) break;
                if (blockHeld && move.y < -0.5f && duckReady && HasDuck && !Skating && Time.time >= nextDuckTime && Bottle.HeldBy(this) == null && carried == null) { duckReady = false; StartDuck(); break; }   // alas + suojaus: alasväistö
                if (blockHeld && HasBlock) { StartBlock(); break; }
                // jab–polvi–pusku: puskunappi heti polven loputtua -> silti viimeistely
                if (pushPressed && HasPush && AppliedCharacter != 1 && Time.time - kneeEndedAt <= HeadbuttLate) { StartHeadbuttFinisher(); break; }
                if (pushPressed && HasPush && UseStamina(pushStamina)) { StartPush(); break; }
                if (Bottle.HeldBy(this) != null && releaseThrow) { throwQueued = false; catchPressed = false; catchNow = false; catchBufferUntil = 0f; pickNow = false; pickBufferUntil = 0f; punchPressed = true; }   // pullo kädessä: nappi uudelleen = heitto
                if (pickNow && Bottle.HeldBy(this) == null)
                {
                    pickBufferUntil = 0f;
                    if (canCarry && TvSet.TryPickUp(this)) { Enter(State.Lift); break; }   // telkkari pöydältä: nosto pään yli
                    if (canCarry && Bottle.TryPickUpFromTable(this)) { facingRight = Bottle.HeldBy(this).transform.position.x >= transform.position.x; if (HasSmallItem) Enter(State.SmallPick); break; }   // piirakka pöydältä suoraan käteen
                    if (Jerrycan.BeginHold(this)) break;                    // tulitikut + gallona vieressä: pito sytyttää, lyhyt painallus nostaa (Jerrycan hoitaa)
                    Crate c = canCarry ? NearbyCrate() : null;
                    if (c != null) { StartLift(c); break; }                 // laatikko vieressä: nosto
                    if (Lid.Held == null && LidArt != null)
                    {
                        var lidOnFloor = Lid.NearbyOnFloor(transform.position);
                        if (lidOnFloor != null)
                        {
                            facingRight = lidOnFloor.transform.position.x >= transform.position.x;
                            lidTarget = lidOnFloor.transform.position; lidOnFloor.TakeBy(); liftingFloor = lidOnFloor;
                            StartLidPick(); break;
                        }
                    }
                    if (HasRing && LifeRing.Held == null)
                    {
                        var stand = RingStand.Nearby(transform.position);
                        if (stand != null)
                        {
                            // heron paikka telineen viereen (kuvissa teline on heron edessä)
                            facingRight = stand.transform.position.x >= transform.position.x;
                            float d = facingRight ? 1f : -1f;
                            TeleportTo(new Vector3(stand.transform.position.x - d * stand.heroOffset, stand.transform.position.y, 0f));
                            takingStand = stand; stand.BeginTake(transform.position, facingRight);
                            Enter(State.RingTake); break;
                        }
                        var fr = LifeRing.NearbyOnFloor(transform.position);
                        if (fr != null) { facingRight = fr.transform.position.x >= transform.position.x; pickingRing = fr; Enter(State.RingPick); break; }
                    }
                    if (HasPanArt && Pan.TryPickUp(this)) { throwQueued = false; Enter(State.PanPick); break; }
                    if (HasCue && Cue.TryPickUp(this)) { throwQueued = false; Enter(State.CuePick); break; }   // biljardikeppi
                    if (HasChair && Chair.TryPickUp(this)) { facingRight = Chair.Held.transform.position.x >= transform.position.x; Enter(State.ChairPick); break; }
                    if (canCarry && Bottle.TryPickUp(this)) { facingRight = Bottle.HeldBy(this).transform.position.x >= transform.position.x; if (HasSmallItem) Enter(State.SmallPick); break; }   // ehjä pullo lattialla: kumartuu ja nostaa
                }
                if (catchNow && Bottle.HeldBy(this) == null)
                {
                    catchBufferUntil = 0f;
                    if (HasCounterThrow && (FoeInFront(2.4f) || WhipIncoming())) { quickReach = false; Enter(State.Catch); break; }   // vastaheiton kurotus vain, kun joku on lyöntietäisyydellä
                    if (HasPummel || HasCounterThrow) { quickReach = true; Enter(State.Catch); break; }   // nopea ojennus tyhjään joka painalluksella (ei pitkää pysähdystä)
                }
                if (punchPressed && Bottle.HeldBy(this) != null)
                {
                    // pullon heitto: käsi taakse ja heitto omilla kuvilla (ilman kuvia vanha tapa: lyönti ja heitto)
                    PlayGrunt();
                    if (HasSmallItem) { smallReleased = false; Enter(State.SmallThrow); break; }
                    if (Bottle.ThrowHeld(this) && punchCombo.Length > 0) StartComboHit(0);
                    break;
                }
                if (Skating && HasSkatePunch && punchPressed) { StartSkatePunch(); break; }   // laudalta omat lyönnit
                if (punchPressed && Time.time <= dashArmedUntil && HasMoveArt && Bottle.HeldBy(this) == null && carried == null && ElbowPay()) { StartElbow(); break; }   // eteen, eteen + lyönti: kyynärpää
                if (punchPressed && punchCombo.Length > 0) { StartComboHit(0); break; }
                if (kickPressed && Time.time <= dashArmedUntil && HasKneeStrikeArt && UseStamina(pushStamina))
                {
                    facingRight = dashDir > 0f;
                    kneeDashHit = false; attackHit = false;
                    PlayGrunt();
                    Enter(State.KneeDash);
                    dashArmedUntil = -9f;
                    break;
                }
                if (spinKickInput && Bottle.HeldBy(this) == null && carried == null && UseStamina(pushStamina)) { facingRight = spinFaceRight; spinArmedUntil = -9f; StartRubySpin(); break; }   // Ruby: kierrepotku
                if (axeKickInput && Bottle.HeldBy(this) == null && carried == null && UseStamina(pushStamina)) { StartAxeKick(); break; }                                                   // Ruby: kirvespotku
                if (pendulumInput && UseStamina(pushStamina)) { StartPendulum(); break; }   // Ruby: heiluripotku
                // Ruby: eteen + K = etupotku, taakse + K = takapotku (myös heti kääntymisen jälkeen)
                if (kickPressed && Mathf.Abs(move.x) > 0.5f && (frontKickSprites != null || backKickSprites != null))
                {
                    int kd = move.x > 0f ? 1 : -1;
                    bool back = (kd > 0) != facingRight || Time.time - lastTurnTime <= 0.2f;
                    // takapotku osuu eteen (alkuperäiseen katsomissuuntaan): Ruby kääntyy kuvissa ja potkaisee selkä edellä
                    if ((back && backKickSprites != null && backKickSprites.Length >= 5) || (!back && frontKickSprites != null && frontKickSprites.Length > 0)) { StartSoloKick(back, back ? -kd : kd); break; }
                }
                if (kickPressed)
                {
                    // eteen-ylös (vino) + potku = saksipotku
                    if (Time.time - upFwdTime <= scissorInputWindow && HasScissor && UseStamina(jumpStamina)) { facingRight = upFwdDir > 0f; comboScissor = false; StartScissorJump(); break; }
                    StartKick(0);
                    break;
                }
                if (specialPressed && specialSprites != null && specialSprites.Length > 0 && MayhemReady)
                {
                    mayhem = 0f; mayhemOn = true; mayhemNextHit = 0f; mayhemNextGrunt = 0f; mayhemNextBang = 0f; mayhemLastHit.Clear(); mayhemHitCount.Clear();
                    Enter(State.Special); specialHits.Clear(); specialCrates.Clear(); specialFxDone = false; PlayGruntSpecial(); DrunkSpecialRoll(); break;
                }
                if (Skating)
                {
                    if (pickPressed) { Dismount(true); break; }   // poimintanappi: hyppää pois laudalta
                    SkateMove(move, dt);
                }
                else
                {
                    if (pickPressed) TryMountBoard();   // laudalle noustaan poimintanapilla
                    Walk(move, dt);
                }
                break;

            case State.JumpSquat:
                if (dropKickInput && (jumpFromRun || Skating) && !scissorJump) { StartDropKick(); break; }   // hyppy ensin, lyönti heti perään
                MoveOnGround(squatVel * dt);   // vauhti ei katkea ponnistuksen ajaksi
                if (stateTime >= (Skating ? SkateSquatTime : jumpSquatTime) && !(Skating && !Scripted && CoopInput.JumpHeld(playerIndex)))   // laudalla hyppy lähtee vasta, kun nappi päästetään irti (pito = lataus, enimmäislataus säilyy)
                {
                    verticalVel = jumpVelocity;
                    if (Skating) { verticalVel *= 1f + SkateChargeBoost * Mathf.Clamp01((stateTime - SkateSquatTime) / (SkateChargeMax - SkateSquatTime)); skateJumpV = verticalVel; }
                    bool runJump = jumpFromRun || (RunHeld() && Mathf.Abs(move.x) > 0.1f);
                    float sx = moveSpeedX * (runJump ? runSpeedMultiplier : 1f);
                    float sy = moveSpeedY * (runJump ? runDepthMultiplier : 1f);
                    airVel = Skating ? skateVel : new Vector2(move.x * sx, move.y * sy);
                    if (Mathf.Abs(move.x) > 0.1f) facingRight = move.x > 0;
                    jumpKick = false;
                    scissor = false;
                    if (scissorJump)
                    {
                        // saksipotku maasta: lyhyt loikka eteen, potkut alkavat heti
                        scissorJump = false;
                        verticalVel = scissorJumpVelocity;
                        airVel = new Vector2((facingRight ? 1f : -1f) * moveSpeedX * 0.8f, 0f);
                        scissor = true; scissorTime = 0f; scissorHit1 = scissorHit2 = false;
                    }
                    if (Skating) WearBoard(2f);   // hyppy kuluttaa lautaa
                    Enter(State.Air);
                }
                break;

            case State.Air:
                MoveOnGround(airVel * dt);
                // saksipotkun aikana leijutaan laskussa hetki, jotta molemmat potkut ehtivät (ei nosta lisää korkeutta)
                float g = scissor && scissorTime < ScissorKick2End && verticalVel < 0f ? G * scissorGravityScale : G;
                verticalVel -= g * dt;
                height += verticalVel * dt;
                // laudalta tuplapotku (pudotuspotku): hyppy + lyönti yhtä aikaa; lauta jatkaa matkaa
                if ((Skating || Time.time < skateAttackUntil) && HasDropKick && dropKickInput && !scissor && (!jumpKick || jumpKickTime < 0.15f))
                {
                    LaunchBoard(); StartDropKick(); break;
                }
                if (Skating && !jumpKick && !scissor && kickPressed)
                {
                    // laudalta potkunappi = hyppypotku (ei saksipotkua); lauta pysyy jalkojen alla ja hero laskeutuu takaisin sen päälle
                    jumpKick = true; jumpKickTime = 0f; attackHit = false; PlayGrunt();
                }
                else if (!jumpKick && !scissor && kickPressed && HasScissor)
                {
                    scissor = true; scissorTime = 0f; scissorHit1 = scissorHit2 = false; PlayGrunt(); comboScissor = false;
                    if (verticalVel < 0f) verticalVel *= 0.3f;   // laskussa aloitettu: pieni pysähdys ilmassa
                }
                else if (!jumpKick && !scissor && (kickPressed || punchPressed)) { jumpKick = true; jumpKickTime = 0f; attackHit = false; PlayGrunt(); }
                if (scissor)
                {
                    scissorTime += dt * Mathf.Sqrt(AirTimeScale);   // hitaampi kuin hyppypotku: vihun tyrmäys (0,35 s) kestää vielä toiseen potkuun asti
                    float k1 = ScissorKick1Start, k2 = ScissorKick2Start;
                    if (!scissorHit1 && scissorTime >= k1 && scissorTime <= k1 + scissorKickHold)
                        scissorHit1 = AttackEnemies(scissorReach, scissorDamage1, false, 2.6f);
                    if (!scissorHit2 && scissorTime >= k2 && scissorTime <= k2 + scissorKickHold)
                    {
                        if (AttackEnemies(scissorReach, scissorDamage2, true, 2.6f)) { scissorHit2 = true; PlayGrunt(); }   // toinen potku kaataa myös kombossa
                    }
                }
                if (jumpKick)
                {
                    jumpKickTime += dt * AirTimeScale;
                    if (!attackHit && jumpKickTime >= 0.08f && jumpKickTime <= 0.45f)
                        attackHit = AttackEnemies(jumpKickReach, jumpKickDamage, true, 2.2f);
                }
                // kombon saksipotku: potku ilmassa (ensimmäisen potkun jälkeen) jonoon -> viimeinen korkea potku alastulon jälkeen
                if (scissor && comboScissor && kickPressed && scissorTime >= ScissorKick1Start) comboFinisherQueued = true;
                if (height <= 0f) { height = 0f; landedFromScissor = scissor; scissor = false; if (OnIce && !Skating) { iceVel = airVel * 1.25f; iceStamp = Time.time; } Enter(State.Landing); }
                break;

            case State.Landing:
                if (Skating) MoveOnGround(skateVel * dt);   // laudalla vauhti jatkuu alastulossa (ei jämähdä paikalleen)
                else if (OnIce && iceVel.sqrMagnitude > 0.0004f)
                {   // jäällä alastulo liukuu: hyppyvauhti jatkuu hiipuen
                    iceVel = Vector2.MoveTowards(iceVel, Vector2.zero, Area.Current.GlideNow * dt); iceStamp = Time.time;
                    MoveOnGround(iceVel * dt);
                }
                if (comboScissor && landedFromScissor && stateTime >= landingTime * 0.4f)
                {
                    comboScissor = false;
                    if (comboFinisherQueued && HasHiKick) { comboFinisherQueued = false; StartKick(2); break; }
                }
                if (stateTime >= landingTime) { comboScissor = false; comboFinisherQueued = false; Enter(State.Ground); }
                break;

            case State.Duck:
                // väistön aikana lyönti = nopea takakäden alakoukku, potku = polviisku (kaataa), pusku-nappi = pusku
                if (punchPressed && HasQuickUppercut && stateTime >= DuckTotal * 0.1f) { StartQuickUppercut(); break; }
                if (kickPressed && HasDuckKick && stateTime >= DuckTotal * 0.1f) { StartDuckKick(); break; }
                if (pushPressed && HasPush && stateTime >= DuckTotal * 0.1f && UseStamina(pushStamina)) { StartPush(); break; }
                // alas + suojaus pohjassa: Rocco jää kyykkyyn (kuva pysähtyy syvimpään kohtaan), nousee kun nappi päästetään
                if (blockHeld && move.y < -0.5f && stateTime >= duckFrameTime * DuckHold) { stateTime = duckFrameTime * DuckHold; duckHoldTime += dt; }
                if (stateTime >= DuckTotal) { duckEndedAt = Time.time; Enter(State.Ground); }
                break;

            case State.Punch:
            {
                if (dropKickInput && (punchFromRun || Skating) && comboIndex == 0 && stateTime < 0.15f) { StartDropKick(); break; }   // lyönti ensin, hyppy heti perään
                ComboHit hit = CurHit;
                float total = hit.TotalTime;

                // eteenpäin liukuminen osumahetkeen asti
                float lungeTime = Mathf.Max(hit.ImpactTime, 0.03f);
                if (stateTime <= lungeTime && lungeTime > 0f)
                    MoveOnGround(new Vector2((facingRight ? 1f : -1f) * attackLunge / lungeTime * dt, 0f));

                // osumahetki: tarkistetaan lyhyen aikaikkunan ajan, osuuko isku
                if (!attackHit && stateTime >= hit.ImpactTime && stateTime <= hit.ImpactTime + 0.08f)
                {
                    attackHit = AttackEnemies(hit.reach, hit.damage, hit.knockdown, hit.knockdown ? 2.9f : 2.4f);   // uppercut leukaan
                    if (attackHit && hit.name == "Uppercut")
                        foreach (var e in lastHitEnemies)
                            if (e != null && e.lightweight && !e.JustBlocked) e.Launch((facingRight ? 1f : -1f) * e.lightUppercutX, e.lightUppercutUp / e.lightLaunchMul);   // kevyt vihu lentää korkealle
                    // kymmenen iskun kombon lopetus: uppercut lennättää ilmaan nostetun vihun kunnolla (isot kaatuvat)
                    if (attackHit && hit.name == "Uppercut" && Enemy.ChainJuggle && megaPos >= MegaPattern.Length)
                        foreach (var e in lastHitEnemies)
                            if (e != null && !e.JustBlocked && !HeavyForHook(e)) e.Launch((facingRight ? 1f : -1f) * bigHookLaunchX, bigHookLaunchUp * 0.85f);
                }

                // jab–takasuora–jab + (alas, eteen, lyönti): neljäs isku on iso koukku, nopeasti
                if (bigHookInput && comboIndex >= 2) bigHookQueued = true;
                // Ruby: alas, eteen + lyönti kombon keskellä → tarttuu rinnuksista heti osuman jälkeen
                if (pummelDir != 0 && comboIndex >= 1) pummelQueued = pummelDir;
                // heiluripotku kombon keskellä (kuten voimalyönti): alas, eteen + potku
                if (pendulumInput && comboIndex >= 2) pendulumQueued = true;
                if (pendulumQueued && stateTime >= hit.ImpactTime + flurryCancelAfterImpact) { if (UseStamina(pushStamina)) { StartPendulum(); break; } pendulumQueued = false; }
                if (pummelQueued != 0 && stateTime >= hit.ImpactTime + flurryCancelAfterImpact)
                {
                    int pd = pummelQueued; pummelQueued = 0;
                    if (PummelStamina()) { dashArmedUntil = -9f; StartPummel(pd); break; }
                }
                if (bigHookQueued && stateTime >= hit.ImpactTime + flurryCancelAfterImpact) { StartBigHook(true); break; }
                // seuraava painallus puskuriin, kun isku on tarpeeksi pitkällä
                if (punchPressed && !bigHookQueued && pummelQueued == 0 && pummelDir == 0 && stateTime >= total * comboInputFrom && !(Time.time <= dashArmedUntil && HasMoveArt) && !(HasMoveArt && comboIndex >= 1 && (facingRight ? move.x < -0.5f : move.x > 0.5f))) comboQueued = true;
                // lyöntien jälkeen eteen-ylös + potku: saksipotku (kuten iso koukku alas-eteen + lyönti)
                if (ScissorMotion(kickPressed) && comboIndex >= 1 && stateTime >= total * comboInputFrom) comboScissorQueued = true;
                // Ruby: kirvespotku (ylös + K) ja kierrepotku (eteen, taakse + K) sarjan keskellä (toisesta lyönnistä alkaen)
                if (kickPressed && (axeKickInput || spinKickInput) && comboIndex >= 1 && stateTime >= total * comboInputFrom)
                {
                    if (spinKickInput) { rubySpinQueued = true; rubyAxeQueued = false; } else { rubyAxeQueued = true; rubySpinQueued = false; }
                    kickPressed = false; comboQueued = false;
                }
                // flurry: potku lyönnin aikana (toisesta lyönnistä alkaen) ketjuttaa matalaan potkuun
                // Ruby: lyönti, lyönti, taakse + potku = jab, suora, takapotku (osuu eteen, kaataa)
                else if (kickPressed && backKickSprites != null && comboIndex >= 1 && (facingRight ? move.x < -0.5f : move.x > 0.5f) && stateTime >= total * comboInputFrom) backKickQueued = true;
                else if (kickPressed && comboIndex >= flurryFromPunch && stateTime >= total * comboInputFrom) flurryKickQueued = true;
                // jab + potku: polvi-isku (ote ja polvi ylös)
                if (kickPressed && comboIndex == 0 && (HasKnee || HasKneeStrikeArt) && stateTime >= total * comboInputFrom) kneeStrikeQueued = true;
                // kombon aikana eteen,eteen + lyönti: kyynärpää; taakse,taakse + lyönti: pyörähdyslyönti (kaataa)
                bool backPunch = punchPressed && HasMoveArt && comboIndex >= 1 && (facingRight ? move.x < -0.5f : move.x > 0.5f);   // taakse + lyönti toisesta iskusta alkaen: rystylyönti (kombon lopetus)
                if ((punchPressed && Time.time <= dashArmedUntil && HasMoveArt || backPunch) && stateTime >= total * comboInputFrom)
                {
                    bool fwdTap = !backPunch && (dashDir >= 0f) == facingRight;
                    if (fwdTap) elbowQueued = true; else spinQueued = true;
                    comboQueued = false; dashArmedUntil = -9f;
                }
                // kombon aikana eteen, eteen + potku (kuten iso koukku alas-eteen + lyönti): kaatava polvipotku
                if (kickPressed && Time.time <= dashArmedUntil && (HasKnee || HasKneeStrikeArt) && !ScissorMotion(kickPressed) && stateTime >= total * comboInputFrom)
                { kneeStrikeQueued = true; dashKneeQueued = true; flurryKickQueued = false; backKickQueued = false; dashArmedUntil = -9f; }

                // kombon heitto: toisesta lyönnistä alkaen vastaheitto-nappi = osuman saanut vihu niskalenkkiin (iso vastus kuperkeikalla)
                if (catchPressed && HasCounterThrow && comboIndex >= 1 && stateTime >= total * comboInputFrom)
                { comboThrowQueued = true; comboQueued = false; catchBufferUntil = 0f; }

                // ketjussa isku katkaistaan heti osuman jälkeen, palautusta ei odoteta
                float cancelAt = hit.ImpactTime + flurryCancelAfterImpact;
                if (comboThrowQueued && stateTime >= cancelAt)
                {
                    comboThrowQueued = false;
                    Enemy grabFoe = attackHit ? ComboGrabTarget() : null;
                    if (grabFoe != null) { StartCounterThrow(grabFoe); break; }
                }
                if (kneeStrikeQueued && stateTime >= cancelAt)
                {
                    attackHit = false;
                    attackLunge = ChaseLunge(kneeStrikeLunge, kneeStrikeReach);
                    PlayGrunt();
                    duckKnee = dashKneeQueued; dashKneeQueued = false;   // eteen-eteen-potku kombossa kaataa
                    Enter(State.KneeStrike);
                    break;
                }
                if (rubySpinQueued && stateTime >= cancelAt) { rubySpinQueued = false; facingRight = spinFaceRight; spinArmedUntil = -9f; if (UseStamina(pushStamina)) { StartRubySpin(true); break; } }
                if (rubyAxeQueued && stateTime >= cancelAt) { rubyAxeQueued = false; if (UseStamina(pushStamina)) { StartAxeKick(true); break; } }
                if (elbowQueued && stateTime >= cancelAt) { if (ElbowPay()) { StartElbow(); break; } elbowQueued = false; }
                if (spinQueued && stateTime >= cancelAt) { StartSpinPunch(); break; }
                if (comboScissorQueued && stateTime >= cancelAt) { comboScissorQueued = false; if (TryComboScissor()) break; }
                if (backKickQueued && stateTime >= cancelAt) { backKickQueued = false; StartSoloKick(true, facingRight ? 1 : -1); break; }
                if (flurryKickQueued && stateTime >= cancelAt)
                {
                    flurry = true;
                    StartKick(0);
                    break;
                }
                bool hasNextPunch = !quickPunchActive && comboIndex + 1 < punchCombo.Length;
                // seuraava lyönti jo painettu: katkaistaan heti osuman jälkeen (nopea sarja)
                if (comboQueued && hasNextPunch && stateTime >= cancelAt) { StartComboHit(comboIndex + 1); break; }

                if (stateTime >= total)
                {
                    bool hasNext = !quickPunchActive && comboIndex + 1 < punchCombo.Length;
                    if (comboQueued && hasNext) StartComboHit(comboIndex + 1);
                    else if (!hasNext) Enter(State.Recovery);
                    else Enter(State.Ground);
                }
                break;
            }

            case State.Recovery:
                if (stateTime >= comboRecovery) Enter(State.Ground);
                break;

            case State.KneeDash:
            {
                // polvi nousee (kuvat 1–4), liuku polvi edellä (kuva 5), lasku (6–9)
                float rise = 0.12f, slideEnd = rise + kneeDashSlideTime;
                float dir = facingRight ? 1f : -1f;
                if (stateTime >= rise * 0.5f && stateTime < slideEnd)
                {
                    float k = Mathf.Clamp01((stateTime - rise * 0.5f) / (slideEnd - rise * 0.5f));
                    MoveOnGround(new Vector2(dir * kneeDashSpeed * (1f - k * k) * dt, 0f));
                    if (!kneeDashHit) kneeDashHit = AttackEnemies(kneeDashReach, kneeDashDamage, true, 2.0f);
                }
                if (stateTime >= slideEnd + 0.24f) Enter(State.Ground);
                break;
            }

            case State.BigHook:
            {
                // lataa kyykyssä ja liukuu eteen kiihtyen, koukku ylös: kevyet lentävät korkealle, isot kaatuvat
                float dir = facingRight ? 1f : -1f;
                float[] bt = CurBigHookTimes;
                float impact = ThrowPose.Start(bt, bigHookImpactIdx);
                // Ruby: kyykky paikallaan, liuku vasta ponnistuksesta (kuva 4); Rocco liukuu alusta
                float slideFrom = bigHookAir > 0f ? ThrowPose.Start(bt, 4) : 0f;
                if (stateTime >= slideFrom && stateTime < impact)
                {
                    float k = (stateTime - slideFrom) / Mathf.Max(impact - slideFrom, 0.01f);
                    // Ruby: lähtee hitaasti ja kiihtyy räjähtävästi iskuun (Rocco tasaisemmin)
                    float acc = bigHookAir > 0f ? 0.1f + 2.6f * k * k * k : 0.3f + 1.4f * k * k;
                    MoveOnGround(new Vector2(dir * bigHookSlide * acc * dt, 0f));
                }
                if (!bigHookHit && stateTime >= impact)
                {
                    bigHookHit = true; BigHookImpact();
                    if (bigHookAir > 0f) Dust(1f);   // ponnistus
                }
                if (bigHookAir > 0f && fxStage == 0 && ThrowPose.Index(bt, stateTime) == 3) { fxStage = 1; Dust(0.7f); }   // syvä kyykky
                if (bigHookAir > 0f && fxStage < 2 && stateTime >= ThrowPose.Start(bt, bt.Length - 1)) { fxStage = 2; Dust(1f); }   // alastulo
                if (bigHookAir > 0f)
                {
                    // iskun jälkeen pieni hyppy: ilmassa kuvat iskusta viimeistä edeltävään, alastulo viimeisessä
                    float airEnd = ThrowPose.Start(bt, bt.Length - 1);
                    float ka = Mathf.Clamp01((stateTime - impact) / Mathf.Max(airEnd - impact, 0.01f));
                    // nopea ponnistus ylös, hetki lakipisteessä, laskeutuminen (kaari painottuu alkuun)
                    height = stateTime > impact && stateTime < airEnd ? Mathf.Sin(Mathf.Pow(ka, 0.65f) * Mathf.PI) * bigHookAir : 0f;
                    if (bigHookAirDrift > 0f && stateTime > impact && stateTime < airEnd)   // räjähtävä lähtö: vauhti suurin ponnistuksessa, hidastuu lakea kohti
                        MoveOnGround(new Vector2(dir * bigHookAirDrift / Mathf.Max(airEnd - impact, 0.01f) * 2f * (1f - ka) * dt, 0f));
                }
                if (ThrowPose.Index(bt, stateTime) < 0) { if (bigHookAir > 0f) height = 0f; Enter(State.Ground); }
                break;
            }

            case State.Elbow:
            {
                float imp = ThrowPose.Start(ElbowTimes, ElbowImpact);
                // liuku eteen osumahetkestä osuman loppuun asti (hidastuen)
                float slideEnd = imp + ElbowTimes[ElbowImpact];
                if (stateTime - dt < slideEnd)
                {
                    float a0 = Mathf.Clamp01((stateTime - dt) / slideEnd), a1 = Mathf.Clamp01(stateTime / slideEnd);
                    float e0 = 1f - (1f - a0) * (1f - a0), e1 = 1f - (1f - a1) * (1f - a1);
                    MoveOnGround(new Vector2((facingRight ? 1f : -1f) * elbowSlide * (e1 - e0), 0f));
                }
                if (!moveHit && stateTime >= imp && stateTime <= imp + ElbowTimes[ElbowImpact])
                {
                    moveHit = AttackEnemies(elbowReach, elbowDamage, true, 2.5f);   // kyynärpää kaataa
                    if (moveHit) { HitFx.Freeze(0.05f); if (CameraFollow.Instance != null) CameraFollow.Shake(0.08f, 0.1f); }
                }
                if (MoveFinisher(punchPressed, imp)) break;
                if (ThrowPose.Index(ElbowTimes, stateTime) < 0) Enter(State.Ground);
                break;
            }

            case State.SpinPunch:
            {
                float imp = ThrowPose.Start(SpinTimes, SpinImpact);
                Lunge(attackLunge, imp, dt);
                if (!moveHit && stateTime >= imp && stateTime <= imp + SpinTimes[SpinImpact] + SpinTimes[SpinImpact + 1])
                {
                    moveHit = AttackEnemies(spinReach, spinDamage, true, 2.8f);
                    if (moveHit) { HitFx.Freeze(0.09f); if (CameraFollow.Instance != null) CameraFollow.Shake(0.16f, 0.16f); }
                }
                if (ThrowPose.Index(SpinTimes, stateTime) < 0) Enter(State.Ground);
                break;
            }

            case State.AxeKick:
            {
                float imp = ThrowPose.Start(AxeTimes, AxeImpact);
                Lunge(attackLunge, imp, dt);
                if (!moveHit && stateTime >= imp && stateTime <= imp + AxeTimes[AxeImpact])
                {
                    moveHit = AttackEnemies(axeReach, axeDamage, true, 1.4f);
                    if (moveHit) { HitFx.Freeze(0.1f); if (CameraFollow.Instance != null) CameraFollow.Shake(0.2f, 0.18f); Dust(0.6f); }
                }
                if (ThrowPose.Index(AxeTimes, stateTime) < 0) Enter(State.Ground);
                break;
            }

            case State.SpinKick:
            {
                float imp = ThrowPose.Start(RubySpinTimes, RubySpinImpact);
                Lunge(attackLunge, imp, dt);
                if (!moveHit && stateTime >= imp && stateTime <= imp + RubySpinTimes[RubySpinImpact] + RubySpinTimes[RubySpinImpact + 1])
                {
                    moveHit = AttackEnemies(rubySpinReach, rubySpinDamage, true, 2.2f);
                    if (moveHit)
                    {
                        HitFx.Freeze(0.09f); if (CameraFollow.Instance != null) CameraFollow.Shake(0.16f, 0.16f);
                        if (!(Enemy.ChainJuggle && megaOwner))   // ketjussa vihu jää leijumaan (heiluripotku lennättää), muuten kaatuu ja lentää kauas
                            foreach (var e in lastHitEnemies)
                                if (e != null && !e.JustBlocked && !HeavyForHook(e)) e.Launch((facingRight ? 1f : -1f) * bigHookLaunchX * 1.1f, bigHookLaunchUp * 0.55f);
                    }
                }
                if (ThrowPose.Index(RubySpinTimes, stateTime) < 0) Enter(State.Ground);
                break;
            }

            case State.DropKick:
            {
                // loikka eteen jalat edellä, osuma jalkojen ollessa suorana, alastulo selälleen ja kip-up
                float dir = facingRight ? 1f : -1f;
                float[] dkt = CurDropKickTimes;
                float airEnd = ThrowPose.Start(dkt, dropKickLandsOnFeet ? 6 : 4);   // Ruby: ilmassa alastulokuvaan asti
                if (stateTime < airEnd)
                {
                    float k = stateTime / airEnd;
                    height = Mathf.Sin(k * Mathf.PI) * dropKickHeight;
                    MoveOnGround(new Vector2(dir * dropKickSpeed * (1f - 0.5f * k) * dt, 0f));
                    dkSlide = dir * dropKickSpeed * (1f - 0.5f * k);
                }
                else
                {
                    height = 0f;
                    if (!dropKickLandsOnFeet && OnIce)
                    {   // jäällä selällään liukuminen jatkuu pitkälle (myös ylösnousun aikana)
                        dkSlide = Mathf.MoveTowards(dkSlide, 0f, 2.5f * dt); MoveOnGround(new Vector2(dkSlide * dt, 0f));
                    }
                    else if (!dropKickLandsOnFeet) MoveOnGround(new Vector2(dir * dropKickSpeed * 0.25f * Mathf.Max(0f, 1f - (stateTime - airEnd) * 4f) * dt, 0f));   // liukuu selällään
                }
                float hitFrom = ThrowPose.Start(dkt, 1), hitTo = dropKickLandsOnFeet ? ThrowPose.Start(dkt, 4) : airEnd;
                if (!dropKickHit && stateTime >= hitFrom && stateTime <= hitTo)
                {
                    dropKickHit = AttackEnemies(dropKickReach, dropKickDamage, true, 1.8f);
                    if (dropKickHit)
                    {
                        // osuma: vihu lentää kauas ja kaataa matkalla muut, iso kipinä ja tärähdys
                        foreach (var e in lastHitEnemies)
                        {
                            if (e == null) continue;
                            e.Launch(dir * Mathf.Max(dropKickLaunch, SkateHitSpeed >= SkateLaunchMinSpeed ? SkateLaunchX(e, SkateHitSpeed) : 0f), 8f);
                            Vector3 q = e.transform.position;
                            HitSpark.Spawn(new Vector3(q.x - dir * 0.2f, q.y + height + 1.4f, 0f), true, Mathf.RoundToInt(-q.y * 100f) + 6);
                        }
                        if (lastHitEnemies.Count > 0)
                        {
                            HitFx.PlayClip(Resources.Load<AudioClip>("Sfx/paiskaus"), 1f);   // tömähdys
                            if (CameraFollow.Instance != null) CameraFollow.Shake(0.2f, 0.22f);
                        }
                    }
                }
                if (ThrowPose.Index(dkt, stateTime) < 0)
                {
                    height = 0f;
                    if (dropKickLandsOnFeet) { Dust(0.8f); Enter(State.Ground); }   // Ruby putoaa jaloilleen
                    else { kipUpAfterOwnThrow = true; Enter(State.KipUp); }
                }
                break;
            }

            case State.KneeStrike:
            {
                float impact = ThrowPose.Start(KneeStrikeTimes, KneeStrikeImpact);
                Lunge(attackLunge, impact, dt);
                // osuman jälkeen pieni liuku eteen (hidastuen): vihu pysyy puskun ulottuvilla
                float kneeEnd = impact + KneeStrikeTimes[KneeStrikeImpact] + 0.12f;
                if (kneeComboSlide > 0f && stateTime > impact && stateTime - dt < kneeEnd)
                {
                    float a0 = Mathf.Clamp01((stateTime - dt - impact) / (kneeEnd - impact)), a1 = Mathf.Clamp01((stateTime - impact) / (kneeEnd - impact));
                    float e0 = 1f - (1f - a0) * (1f - a0), e1 = 1f - (1f - a1) * (1f - a1);
                    MoveOnGround(new Vector2((facingRight ? 1f : -1f) * kneeComboSlide * (e1 - e0), 0f));
                }
                if (!attackHit && stateTime >= impact && stateTime <= impact + KneeStrikeTimes[KneeStrikeImpact])
                {
                    attackHit = AttackEnemies(kneeStrikeReach, kneeStrikeDamage, kneeStrikeKnockdown || duckKnee, 2.0f);   // polvi vatsaan / leukaan
                    if (attackHit) { HitFx.Freeze(0.07f); if (CameraFollow.Instance != null) CameraFollow.Shake(0.1f, 0.12f); }   // selvä osuma kombon keskellä
                }
                // jab + polvi + pusku: puskunappi polven aikana (tai jo jabin lopussa) -> heti polven jälkeen kova pääpusku (Rocco)
                if ((pushPressed || lastPushPressAt >= Time.time - stateTime - HeadbuttEarly) && HasPush && AppliedCharacter != 1) headbuttQueued = true;
                // jab + polvi + kaksi potkua: saksipotku polven jälkeen
                if (kickPressed && HasScissor) kneeKickPresses++;   // polven käynnistänyt potku oli vielä jabin aikana: ei lasketa
                if (kneeKickPresses >= 2 && !headbuttQueued && stateTime >= impact + KneeStrikeTimes[KneeStrikeImpact])
                {
                    kneeKickPresses = 0;
                    if (TryComboScissor()) break;
                }
                if (headbuttQueued && stateTime >= impact + KneeStrikeTimes[KneeStrikeImpact]) { StartHeadbuttFinisher(); break; }   // kombossa ei vaadi staminaa
                if (ThrowPose.Index(KneeStrikeTimes, stateTime) < 0) { kneeEndedAt = Time.time; Enter(State.Ground); }
                break;
            }

            case State.SideKick:
            {
                float hitFrom = sideKickImpactFrame * sideKickFrameTime;
                float hitTo = hitFrom + sideKickImpactHold;
                if (pendulumInput) pendulumQueued = true;
                if (pendulumQueued && stateTime >= hitFrom + 0.06f) { if (UseStamina(pushStamina)) { StartPendulum(); break; } pendulumQueued = false; }
                Lunge(attackLunge, hitFrom, dt);
                if (!attackHit && stateTime >= hitFrom && stateTime <= hitTo)
                    attackHit = AttackEnemies(sideKickReach, sideKickDamage, false, 2.0f);
                float sideTotal = hitTo + (sideKickSprites.Length - sideKickImpactFrame - 1) * sideKickFrameTime;
                if (ScissorMotion(kickPressed) && stateTime >= sideTotal * comboInputFrom) comboScissorQueued = true;
                else if (kickPressed && stateTime >= sideTotal * comboInputFrom) kickQueued = true;
                if (stateTime >= sideTotal) EndKick();
                break;
            }

            case State.Push:
            {
                float impact = pushImpactFrame * pushFrameTime;
                // syöksy eteenpäin osumahetkeen asti (tai koko liikkeen ajan, jos pushLungeTime on asetettu)
                float lungeT = pushLungeTime > 0f ? pushLungeTime : impact;
                float lungeD = headbuttFinisher ? finisherLunge : pushLunge;   // viimeistely: syöksy vihuun asti
                if (stateTime <= lungeT && lungeT > 0f)
                    MoveOnGround(new Vector2((facingRight ? 1f : -1f) * lungeD / lungeT * dt, 0f));
                if (!attackHit && stateTime >= impact && stateTime <= impact + pushImpactHold)
                {
                    attackHit = AttackEnemies(pushReach, headbuttFinisher ? kneeHeadbuttDamage : pushDamage, true, 2.1f);
                    if (attackHit && headbuttFinisher)
                    {
                        // kombon viimeistely: kova osuma, vihu lentää kauas
                        HitFx.Freeze(0.14f);
                        CameraFollow.Shake(0.3f, 0.2f);
                        float dir = facingRight ? 1f : -1f;
                        foreach (var e in lastHitEnemies) if (e != null) e.Launch(dir * kneeHeadbuttLaunchX, kneeHeadbuttLaunchUp);
                    }
                }
                if (stateTime >= PushTotalTime) Enter(State.Ground);
                break;
            }

            case State.SmallPick:
                if (ThrowPose.Index(ThrowPose.PickTimes, stateTime) < 0) Enter(State.Ground);
                break;

            case State.ChairPick:
                if (stateTime >= 3 * chairFrameTime * 1.3f) Enter(State.ChairHold);
                break;

            case State.RingTake:
                if (stateTime >= ringTakeSprites.Length * ringFrameTime * 1.2f)
                {
                    if (takingStand != null) takingStand.EndTake();
                    takingStand = null;
                    Enter(LifeRing.Held != null ? State.RingHold : State.Ground);
                }
                break;

            case State.RingPick:
                // kumartuessa hero asettuu niin, että käsi osuu lattialla olevaan renkaaseen (kuvissa ei ole omaa lattiarengasta)
                if (pickingRing != null && stateTime < 2.4f * ringFrameTime)
                {
                    float want = pickingRing.transform.position.x - (facingRight ? 1f : -1f) * RingPickReach;
                    float dx = want - transform.position.x;
                    MoveOnGround(new Vector2(Mathf.Clamp(dx, -4f * dt, 4f * dt), 0f));
                }
                // rengas käteen vasta, kun kuvassa on rengas kädessä (kuva 3)
                if (pickingRing != null && stateTime >= 3 * ringFrameTime * 1.2f) { pickingRing.TakeBy(); pickingRing = null; }
                if (stateTime >= 4 * ringFrameTime * 1.2f) Enter(LifeRing.Held != null ? State.RingHold : State.Ground);
                break;

            case State.RingHold:
            {
                if (LifeRing.Held == null) { Enter(State.Ground); break; }
                if (punchPressed && HasRingSmash) { ringResolved = false; PlayGrunt(); Enter(State.RingSmash); break; }   // rengas vihun päähän
                if (kickPressed || releaseThrow || punchPressed) { throwQueued = false; ringResolved = false; PlayGrunt(); Enter(State.RingThrow); break; }
                moving = move.sqrMagnitude > 0.01f;
                if (moving)
                {
                    if (Mathf.Abs(move.x) > 0.1f) facingRight = move.x > 0;
                    MoveOnGround(new Vector2(move.x * moveSpeedX, move.y * moveSpeedY) * carrySpeedFactor * dt);
                }
                break;
            }

            case State.RingSmash:
                if (!ringResolved && stateTime >= ThrowPose.Start(RingSmashTimes, 4)) { ringResolved = true; RingSmashImpact(); }
                if (ThrowPose.Index(RingSmashTimes, stateTime) < 0) Enter(State.Ground);
                break;

            case State.RingThrow:
                if (!ringResolved && stateTime >= ThrowPose.Start(RingThrowTimes, 5))
                {
                    ringResolved = true;
                    float dir = facingRight ? 1f : -1f;
                    LifeRing.ThrowHeld(transform.position + new Vector3(dir * 2.0f, -0.01f, 0f), 2.2f + height, dir);   // käden korkeudelta
                }
                if (ThrowPose.Index(RingThrowTimes, stateTime) < 0) Enter(State.Ground);
                break;

            case State.LidPick:
            {
                // hero astuu niin, että kansi (kuvissa n. 1,5 yksikköä edessä) on käden ulottuvilla
                Vector3 target = lidTarget;
                if (stateTime < 0.2f)
                {
                    float want = target.x - (facingRight ? 1f : -1f) * 1.5f;
                    MoveOnGround(new Vector2(Mathf.Clamp(want - transform.position.x, -5f * dt, 5f * dt), Mathf.Clamp(target.y - transform.position.y, -2f * dt, 2f * dt)));
                }
                if (ThrowPose.Index(LidPickTimes, stateTime) < 0) { liftingFloor = null; Enter(Lid.Held != null ? State.LidHold : State.Ground); }
                break;
            }

            case State.LidHold:
            {
                if (Lid.Held == null) { Enter(State.Ground); break; }
                if (kickPressed || releaseThrow || punchPressed) { throwQueued = false; lidResolved = false; PlayGrunt(); Enter(State.LidThrow); break; }
                moving = move.sqrMagnitude > 0.01f;
                if (moving)
                {
                    if (Mathf.Abs(move.x) > 0.1f) facingRight = move.x > 0;
                    MoveOnGround(new Vector2(move.x * moveSpeedX, move.y * moveSpeedY) * carrySpeedFactor * dt);
                }
                break;
            }

            case State.LidThrow:
                if (!lidResolved && stateTime >= ThrowPose.Start(LidThrowTimes, LidReleaseIndex))
                {
                    lidResolved = true;
                    float dir = facingRight ? 1f : -1f;
                    Lid.ThrowHeld(transform.position + new Vector3(dir * 1.7f, -0.01f, 0f), 1.9f + height, dir);
                }
                if (ThrowPose.Index(LidThrowTimes, stateTime) < 0) Enter(State.Ground);
                break;

            case State.PanPick:
                if (ThrowPose.Index(ThrowPose.PickTimes, stateTime) < 0) Enter(Pan.HeldBy(this) != null ? State.PanHold : State.Ground);
                break;
            case State.PanHold:
            {
                if (Pan.HeldBy(this) == null) { Enter(State.Ground); break; }
                if (punchPressed) { panResolved = false; PlayGrunt(); Enter(State.PanSwing); break; }
                if (kickPressed || releaseThrow) { throwQueued = false; panResolved = false; PlayGrunt(); Enter(State.PanThrow); break; }
                moving = move.sqrMagnitude > 0.01f;
                if (moving)
                {
                    if (Mathf.Abs(move.x) > 0.1f) facingRight = move.x > 0f;
                    MoveOnGround(new Vector2(move.x * moveSpeedX, move.y * moveSpeedY) * 0.9f * dt);
                }
                break;
            }
            case State.PanSwing:
                if (!panResolved && stateTime >= PanSwingImpactTime)
                {
                    panResolved = true;
                    if (AttackEnemies(panReach, panDamage, true, 2.3f))
                    {
                        float dir = facingRight ? 1f : -1f;
                        foreach (var enemy in lastHitEnemies)
                        {
                            if (enemy == null) continue;
                            bool heavy = enemy.bigBody || Enemy.IsHeavyweight(enemy);
                            // Launch applies the existing lightweight multiplier to upward speed.
                            float up = heavy ? 10f : enemy.lightweight ? 9.5f : 12f;
                            float speed = heavy ? 3f : enemy.lightweight ? 5.5f : 4.5f;
                            enemy.Launch(dir * speed, up);
                        }
                        Pan.UseHeld(this);
                    }
                }
                if (PanSwingFinished)
                    Enter(Pan.HeldBy(this) != null ? State.PanHold : State.Ground);
                break;
            case State.PanThrow:
                if (!panResolved && stateTime >= (HasPanThrowArt ? ThrowPose.Start(PanThrowTimes, AppliedCharacter == 1 ? 5 : 4) : ThrowPose.Start(ThrowPose.ThrowTimes, ThrowPose.ReleaseIndex)))
                { panResolved = true; Pan.ThrowHeld(this); }
                if (ThrowPose.Index(HasPanThrowArt ? PanThrowTimes : ThrowPose.ThrowTimes, stateTime) < 0) Enter(State.Ground);
                break;
            case State.CuePick:
                if (ThrowPose.Index(ThrowPose.PickTimes, stateTime) < 0) Enter(State.CueHold);
                break;

            case State.CueHold:
            {
                if (Cue.Held == null) { Enter(State.Ground); break; }
                if (punchPressed && HasCueSwing && Time.time - cueAEndTime <= 0.3f) { cueAEndTime = -9f; cueHitDone = false; PlayGrunt(); Enter(State.CueSwingB); break; }   // myöhäinen 2. painallus: paluuhuitaisu
                if (punchPressed && HasCueSwing) { cueHitDone = false; cueSecondQueued = false; PlayGrunt(); Enter(State.CueSwingA); break; }   // huitaisu (2. painallus: takaisin)
                if (releaseThrow || punchPressed || kickPressed) { throwQueued = false; cueReleased = false; PlayGrunt(); Enter(State.CueThrow); break; }
                moving = move.sqrMagnitude > 0.01f;
                if (moving)
                {
                    if (Mathf.Abs(move.x) > 0.1f) facingRight = move.x > 0;
                    MoveOnGround(new Vector2(move.x * moveSpeedX, move.y * moveSpeedY) * 0.85f * dt);
                }
                break;
            }

            case State.CueSwingA:
            {
                float impact = ThrowPose.Start(CueSwingATimes, cueAImpact);
                Lunge(0.2f, impact, dt);
                if (!cueHitDone && stateTime >= impact) CueStrike(cueDamage, false);
                if (punchPressed && stateTime >= 0.08f) cueSecondQueued = true;   // 2. painallus milloin tahansa huitaisun aikana (Rubyn pitkä taakse veto)
                if (ThrowPose.Index(CueSwingATimes, stateTime) < 0 || (cueSecondQueued && cueHitDone && stateTime >= ThrowPose.Start(CueSwingATimes, cueAImpact + 1) + 0.04f))
                {
                    if (Cue.Held == null) { Enter(State.Ground); break; }
                    if (cueSecondQueued) { cueHitDone = false; PlayGrunt(); Enter(State.CueSwingB); break; }
                    cueAEndTime = Time.time;
                    Enter(State.CueHold);
                }
                break;
            }

            case State.CueSwingB:
                if (!cueHitDone && stateTime >= ThrowPose.Start(CueSwingBTimes, 1)) CueStrike(cueDamage2, true);
                if (ThrowPose.Index(CueSwingBTimes, stateTime) < 0) Enter(Cue.Held != null ? State.CueHold : State.Ground);
                break;

            case State.CueThrow:
                if (!cueReleased && stateTime >= (HasCueThrowArt ? ThrowPose.Start(CueThrowTimes, 4) : ThrowPose.Start(ThrowPose.ThrowTimes, ThrowPose.ReleaseIndex)))
                {
                    cueReleased = true;
                    Cue.ThrowHeld(transform.position, (HasCueThrowArt ? 2.7f : 2.0f) + height, facingRight ? 1f : -1f);
                }
                if (ThrowPose.Index(HasCueThrowArt ? CueThrowTimes : ThrowPose.ThrowTimes, stateTime) < 0) Enter(State.Ground);
                break;

            case State.ChairHold:
            {
                if (Chair.Held == null) { Enter(State.Ground); break; }
                if (punchPressed) { chairResolved = false; PlayGrunt(); Enter(State.ChairSwing); break; }
                if (kickPressed || releaseThrow) { throwQueued = false; chairResolved = false; PlayGrunt(); Enter(State.ChairThrow); break; }
                moving = move.sqrMagnitude > 0.01f;
                if (moving)
                {
                    if (Mathf.Abs(move.x) > 0.1f) facingRight = move.x > 0;
                    MoveOnGround(new Vector2(move.x * moveSpeedX, move.y * moveSpeedY) * carrySpeedFactor * dt);
                }
                break;
            }

            case State.ChairSwing:
            {
                // heilautus: kuvat 3–9 (nosto-sarjasta); osumahetki kuvassa 6 -> osui: tuoli hajoaa (lyöntisarja kuvasta 4)
                float impact = VideoSwing ? ThrowPose.Start(SwingTimes, SwingImpact) : 3 * chairFrameTime;
                Lunge(0.25f, impact, dt);
                if (!chairResolved && stateTime >= impact)
                {
                    chairResolved = true;
                    // Myos vanhan scenen 2.4-arvolla tuoli ylettaa 3.6 yksikkoon.
                    if (AttackEnemies(Mathf.Max(chairReach, 3.6f), chairDamage, true, 2.4f))
                    {
                        Chair.BreakHeld(transform.position + new Vector3(facingRight ? 1.4f : -1.4f, -0.02f, 0f), facingRight ? 1f : -1f);
                        if (CameraFollow.Instance != null) CameraFollow.Shake(0.12f, 0.15f);
                        Enter(State.ChairSmash);
                        stateTime = VideoSwing ? 0f : 4 * chairFrameTime;
                        break;
                    }
                }
                if (VideoSwing ? ThrowPose.Index(SwingTimes, stateTime) < 0 : stateTime >= 7f * chairFrameTime) Enter(Chair.Held != null ? State.ChairHold : State.Ground);
                break;
            }

            case State.ChairSmash:
                if (stateTime >= (VideoSwing ? chairSwingBareSprites.Length * chairFrameTime * 1.6f : chairSmashSprites.Length * chairFrameTime * 1.1f)) Enter(State.Ground);
                break;

            case State.ChairThrow:
                if (!chairResolved && stateTime >= (rubyChair ? ThrowPose.Start(RubyChairThrowTimes, 7) : ThrowPose.Start(ChairThrowTimes, 5)))
                {
                    chairResolved = true;
                    float dir = facingRight ? 1f : -1f;
                    Chair.ThrowHeld(transform.position + new Vector3(dir * 1.3f, -0.01f, 0f), 2.6f + height, dir);
                }
                if (ThrowPose.Index(rubyChair ? RubyChairThrowTimes : ChairThrowTimes, stateTime) < 0) Enter(State.Ground);
                break;

            case State.SmallThrow:
                if (!smallReleased && stateTime >= ThrowPose.Start(ThrowPose.ThrowTimes, ThrowPose.ReleaseIndex))
                {
                    smallReleased = true;
                    Bottle.ThrowHeld(this);
                }
                if (ThrowPose.Index(ThrowPose.ThrowTimes, stateTime) < 0) Enter(State.Ground);
                break;

            case State.Lift:
            {
                // kyykky, sitten laatikko nousee pään yli
                float k = Mathf.Clamp01((stateTime - liftTime * 0.35f) / (liftTime * 0.65f));
                float dir = facingRight ? 1f : -1f;
                HoldCrate(Mathf.Lerp(0.9f, 0.05f, k) * dir, Mathf.Lerp(0f, carryHeight, k));
                if (stateTime >= liftTime) Enter(State.Carry);
                break;
            }

            case State.Carry:
                if (carried == null && TvSet.Held == null) { Enter(State.Ground); break; }
                if (punchPressed || kickPressed || releaseThrow || pushPressed)
                {
                    throwQueued = false;
                    crateReleased = false;
                    stamina = Mathf.Max(0f, stamina - throwStamina); staminaRest = staminaRegenWait;
                    PlayGrunt();
                    Enter(State.CrateThrow);
                    break;
                }
                // kävely hitaammin, ei juoksua eikä hyppyä
                moving = move.sqrMagnitude > 0.01f;
                if (moving)
                {
                    if (Mathf.Abs(move.x) > 0.1f) facingRight = move.x > 0;
                    MoveOnGround(new Vector2(move.x * moveSpeedX, move.y * moveSpeedY) * carrySpeedFactor * dt);
                }
                // laatikko keinuu askelten tahdissa (kaksi keinahdusta kävelysyklissä)
                float bob = 0f;
                if (moving && HasCarryWalk)
                {
                    float cycle = walkFrameTime * carryWalkSprites.Length;
                    bob = -Mathf.Abs(Mathf.Sin(animClock / cycle * Mathf.PI * 2f)) * carryBob;
                }
                HoldCrate((facingRight ? 1f : -1f) * 0.05f, carryHeight + bob);
                break;

            case State.CrateThrow:
            {
                float dir = facingRight ? 1f : -1f;
                float release = crateThrowTime * 0.45f;    // irti heittokuvan alussa
                if (!crateReleased)
                {
                    // veto taakse, sitten eteen
                    float k = Mathf.Clamp01(stateTime / release);
                    bool table = carried != null && carried.carryLower > 0f;
                    if (table)
                        HoldCrate(Mathf.Lerp(-0.15f, 0.5f, k) * dir, Mathf.Lerp(carryHeight + 0.15f, carryHeight + tableThrowRaise, k));   // pöytä nousee ojennettujen käsien päälle
                    else
                        HoldCrate(Mathf.Lerp(-0.25f, 0.6f, k) * dir, Mathf.Lerp(carryHeight + 0.1f, carryHeight - 0.4f, k));
                    if (stateTime >= release && carried != null)
                    {
                        if (table) carried.Throw(dir * crateThrowSpeed * (carried.plowThrough && !carried.carryUpsideDown ? basicTableThrowFar : tableThrowFar), crateThrowUp * tableThrowUp);   // pöytä lentää kauemmas, matalalla kaarella (osuu lähelläkin oleviin)
                        else carried.Throw(dir * crateThrowSpeed * carried.ThrowMul, crateThrowUp * tableThrowUp * Mathf.Lerp(1f, carried.ThrowMul, 0.4f));   // laatikko: sama matala kaari pään yläpuolelta
                        carried = null;
                        crateReleased = true;
                    }
                    else if (stateTime >= release && TvSet.Held != null)
                    {
                        TvSet.ThrowHeld(dir * crateThrowSpeed, crateThrowUp * tableThrowUp);
                        crateReleased = true;
                    }
                }
                if (stateTime >= crateThrowTime) Enter(State.Ground);
                break;
            }

            case State.Catch:
                if (quickReach) { if (stateTime >= QuickReachTime) Enter(State.Ground); break; }
                if (stateTime >= catchWindowTime + catchMissRecovery) Enter(State.Ground);   // ohi
                break;

            case State.CounterThrow:
                UpdateCounterThrow();
                break;

            case State.WhipCatch:
                // vetäessä hero liukuu hieman taaksepäin (Rusty lähtee perässä)
                if (stateTime >= WhipCatchSlideFrom && stateTime <= WhipCatchSlideTo)
                    MoveOnGround(new Vector2((facingRight ? -1f : 1f) * WhipCatchSlide * dt, 0f));
                if (stateTime >= WhipCatchTotal) Enter(State.Ground);
                break;

            case State.Pendulum:
                UpdatePendulum(dt);
                break;

            case State.SoloKick:
            {
                float hitFrom = ThrowPose.Start(soloTimes, soloImpact), hitTo = hitFrom + soloTimes[soloImpact];
                Lunge(attackLunge, hitFrom, dt);
                if (!attackHit && stateTime >= hitFrom && stateTime <= hitTo)
                    attackHit = AttackEnemies(soloReach, soloDamage, soloKnock, soloKnock ? 2.4f : 2.0f);
                if (chainIdx >= 0)
                {
                    // potkusarja: seuraava potku jonoon, alkaa heti osuman jälkeen latauksesta
                    if (kickPressed && (axeKickInput || spinKickInput) && stateTime >= hitFrom * 0.5f)
                    {
                        if (spinKickInput) { rubySpinQueued = true; rubyAxeQueued = false; } else { rubyAxeQueued = true; rubySpinQueued = false; }
                        kickPressed = false;
                    }
                    if ((rubySpinQueued || rubyAxeQueued) && stateTime >= hitFrom + 0.06f)
                    {
                        bool sp = rubySpinQueued; rubySpinQueued = rubyAxeQueued = false;
                        if (UseStamina(pushStamina)) { if (sp) { facingRight = spinFaceRight; spinArmedUntil = -9f; StartRubySpin(true); } else StartAxeKick(true); break; }
                    }
                    if (pendulumInput) pendulumQueued = true;
                    if (pendulumQueued && stateTime >= hitFrom + 0.06f) { if (UseStamina(pushStamina)) { StartPendulum(); break; } pendulumQueued = false; }
                    if (kickPressed && !pendulumInput && stateTime >= hitFrom * 0.5f) chainQueued = true;
                    if (chainQueued && chainIdx + 1 < kickChain.Length && stateTime >= hitFrom + 0.07f) { StartKickChain(chainIdx + 1, true); break; }
                }
                if (ThrowPose.Index(soloTimes, stateTime) < 0) { chainIdx = -1; Enter(State.Ground); }
                break;
            }

            case State.HeadCrush:
                UpdateHeadCrush(dt);
                break;
            case State.SplitKick:
                UpdateSplitKick(dt);
                break;
            case State.SkatePunch:
                UpdateSkatePunch(dt);
                break;
            case State.Pummel:
                UpdatePummel(dt);
                if (state == State.Pummel && pummelCount >= PummelHits && stateTime >= PummelReachTime + PummelGripTime + PummelHits * PummelStep + 0.22f) Enter(State.Ground);
                break;

            case State.Block:
                MoveOnGround(hurtVel * dt);   // torjutun iskun työntö
                hurtVel = Vector2.MoveTowards(hurtVel, Vector2.zero, 10f * dt);
                blockStun -= dt;
                if (!blockReleasing)
                {
                    // alas + suojaus: alasväistö myös suojauksesta (suojaus pidetty jo pohjassa)
                    if (blockHeld && move.y < -0.5f && duckReady && HasDuck && !Skating && Time.time >= nextDuckTime && Bottle.HeldBy(this) == null && carried == null) { duckReady = false; StartDuck(); break; }
                    // suojaus + lyönti kesken vihun hyökkäyksen/kombon: counter-isku (nopea, katkaisee sarjan)
                    if ((punchPressed || Time.time < counterBufferUntil) && StartCounterIfPossible()) break;
                    // suojasta suoraan puskuun (lyönti tai puskunappi)
                    if ((pushPressed || punchPressed) && HasPush && blockStun <= 0f && UseStamina(pushStamina)) { StartPush(); break; }
                    if (!blockHeld && stateTime >= blockRaiseTime && blockStun <= 0f)
                    {
                        blockReleasing = true;
                        blockReleaseTime = 0f;
                    }
                }
                else
                {
                    blockReleaseTime += dt;
                    if (blockHeld) { blockReleasing = false; stateTime = blockRaiseTime; }   // takaisin suojaan
                    else if (blockReleaseTime >= blockLowerFrameTime * 2f) Enter(State.Ground);
                }
                break;

            case State.Counter:
                UpdateCounter(dt);
                break;

            case State.Special:
                if (drunkSpecialFailAt > 0f && stateTime >= drunkSpecialFailAt)
                {
                    // kännissä pyörähtää pari kierrosta ja kaatuu selälleen
                    drunkSpecialFailAt = -1f;
                    Enter(State.Ground);
                    DrunkFall(3.5f, 3.5f);
                    break;
                }
                if (mayhemOn) { UpdateMayhem(dt, move); break; }
                // tuulimylly: osumat nollataan joka kierroksella, joten jokainen kierros osuu uudestaan
                if (specialHitEvery > 0f && stateTime >= specialHitFrom)
                {
                    int round = (int)((stateTime - specialHitFrom) / (specialHitEvery / BossPerks.SpecialFactor));   // matala taso: harvemmin osuu
                    if (round != specialRound) { specialRound = round; specialHits.Clear(); specialCrates.Clear(); }
                }
                if (stateTime >= specialHitFrom && stateTime <= specialHitTo) AttackAround();
                if (stateTime >= specialSprites.Length * specialFrameTime) Enter(State.Ground);
                break;

            case State.Kick:   // matala potku, kombon ensimmäinen
                if (pendulumInput) pendulumQueued = true;
                if (pendulumQueued && stateTime >= 0.14f) { if (UseStamina(pushStamina)) { StartPendulum(); break; } pendulumQueued = false; }
                Lunge(attackLunge, 0.1f, dt);
                if (!attackHit && stateTime >= 0.07f && stateTime <= 0.2f)
                    attackHit = AttackEnemies(kickReach, kickDamage, false, 1.2f);
                if (ScissorMotion(kickPressed) && stateTime >= kickTime * comboInputFrom) comboScissorQueued = true;
                else if (kickPressed && stateTime >= kickTime * comboInputFrom) kickQueued = true;
                if (flurry && (kickQueued || comboScissorQueued) && stateTime >= 0.07f + flurryCancelAfterImpact) { EndKick(); break; }   // flurry: heti perään
                if (stateTime >= kickTime) EndKick();
                break;

            case State.HiKick:
            {
                float hitFrom = hiKickImpactFrame * hiKickFrameTime;
                Lunge(attackLunge, hitFrom, dt);
                if (!attackHit && stateTime >= hitFrom && stateTime <= hitFrom + hiKickImpactHold)
                    attackHit = AttackEnemies(hiKickReach, hiKickDamage, kickFinisherKnockdown, 2.8f);   // kombon viimeinen
                if (stateTime >= HiKickTotal) Enter(State.Ground);
                break;
            }

            case State.Grabbed:
                break;   // tarttuja liikuttaa (SetHeld)

            case State.Thrown:
                if (creamSlip)
                {
                    if (Time.time < creamSlipUntil)
                    {   // kermassa liukastuminen: sätkii, liukuu eteenpäin matalalla
                        MoveOnGround(airVel * dt);
                        airVel = Vector2.MoveTowards(airVel, Vector2.zero, 2.2f * dt);
                        height = 0.08f + 0.09f * Mathf.Abs(Mathf.Sin(stateTime * 16f)); verticalVel = 0f; heldRot = 0f;
                        break;
                    }
                    creamSlip = false; verticalVel = 3.2f;   // pieni hypähdys ja selälleen
                }
                MoveOnGround(airVel * dt);
                verticalVel -= gravity * 1.6f * dt;   // heitetty iskeytyy maahan nopeasti
                height += verticalVel * dt;
                if (ceilingLaunch && verticalVel > 0f)
                {
                    // alakoukku: pää kattoon (ruudun yläreuna), tömähdys ja suoraan alas
                    var cam = Camera.main;
                    float ceil = cam != null ? cam.transform.position.y + cam.orthographicSize - 0.15f : transform.position.y + 7f;
                    if (transform.position.y + height + HeadHeight >= ceil)
                    {
                        height = Mathf.Max(0f, ceil - HeadHeight - transform.position.y);
                        verticalVel = -3f;
                        ceilingLaunch = false;
                        PlayClip(hurtSounds);
                        HitFx.OnHit(true);
                        HitSpark.Spawn(transform.position + new Vector3(0f, height + HeadHeight, 0f), true, Mathf.RoundToInt(-transform.position.y * 100f) + 5);
                        if (CameraFollow.Instance != null) CameraFollow.Shake(0.4f, 0.3f);
                    }
                }
                if (verticalVel <= 0f) ceilingLaunch = false;
                // kierähtää lennossa vaaka-asentoon (pää lentosuuntaan); kattoon lentäessä pysyy pystymmässä
                heldRot = Mathf.MoveTowards(heldRot, airVel.x < 0f ? 90f : -90f, (ceilingLaunch ? 60f : 360f) * dt);
                if (height <= 0f)
                {
                    height = 0f;
                    heldRot = airVel.x < 0f ? 90f : -90f;
                    PlayClip(hurtSounds);
                    if (slideOnLand) HitFx.OnHitQuiet();   // liukuheitto: ei pysäytystä maahan osuessa, liuku alkaa heti
                    else { HitFx.OnHit(true); if (CameraFollow.Instance != null) CameraFollow.Shake(0.2f, 0.25f); }
                    ApplyDamage(pendingDamage);
                    slideVel = slideOnLand ? airVel * (1.35f * slideScale) : SoftSlide(airVel); slideOnLand = false;
                    if (slideVel != Vector2.zero) DustPuff.Spawn(transform.position, Mathf.RoundToInt(-transform.position.y * 100f) + 2, 1.2f);
                    Enter(State.Down);
                }
                break;

            case State.Drink:
                UpdateDrink();
                break;

            case State.Eat:
                UpdateEat();
                break;

            case State.Down:
                if (slideVel.sqrMagnitude > 0.01f)
                {
                    float sx0 = transform.position.x;
                    MoveOnGround(slideVel * dt);
                    if (Mathf.Abs(slideVel.x) > 1.5f)
                    {
                        SlideBowl();
                        if (Mathf.Abs(transform.position.x - sx0) < Mathf.Abs(slideVel.x * dt) * 0.3f) slideVel = Vector2.zero;   // törmäsi päätyyn: liuku loppuu heti, pääsee ylös
                    }   // liukuva hero kaataa tielle osuneet vihut
                    slideVel = Vector2.MoveTowards(slideVel, Vector2.zero, 7.5f * dt);
                }
                if (stateTime >= thrownDownTime && slideVel.sqrMagnitude < 0.01f)   // liuku loppuun ennen ylösnousua
                {
                    heldRot = 0f;
                    if (kipUpSprites != null && kipUpSprites.Length > 0)
                    {
                        kipUpAfterOwnThrow = false;
                        // Ruby kiroaa joskus ennen nousua
                        if (riseCurse != null && UnityEngine.Random.value < riseCurseChance) PlayFrom(new[] { riseCurse });
                        drunkGetUp = drunkFallAnim && DrunkGetUpArt != null; drunkFallAnim = false; Enter(State.KipUp);   // ponnistaa jaloilleen (kännissä kaatuneena: oma nousu mahalta)
                    }
                    else
                    {
                        invulnTimer = Mathf.Max(invulnTimer, 1.0f);   // hetki suojaa noustessa
                        Enter(State.Ground);
                    }
                }
                break;

            case State.KipUp:
                if (kipUpAfterOwnThrow && OnIce && Mathf.Abs(dkSlide) > 0.05f) { dkSlide = Mathf.MoveTowards(dkSlide, 0f, 2.5f * dt); MoveOnGround(new Vector2(dkSlide * dt, 0f)); }
                if (getupSweep && kipUpTimes != null && !kipUpAfterOwnThrow && !drunkGetUp)
                {
                    // jalat pyörivät kuvissa 8–23: osuu niiden aikana
                    if (stateTime < ThrowPose.Start(kipUpTimes, 8)) getupHits.Clear();
                    else if (stateTime <= ThrowPose.Start(kipUpTimes, 24)) GetupSweep();
                }
                if (stateTime >= (drunkGetUp ? 8 * DrunkGetUpFrameTime : kipUpTimes != null ? ThrowPose.Total(kipUpTimes) : kipUpSprites.Length * kipUpFrameTime))
                {
                    // heitetyksi joutumisen jälkeen hetki suojaa; oman heiton jälkeen ei (ei välkettä)
                    if (!kipUpAfterOwnThrow) invulnTimer = Mathf.Max(invulnTimer, 0.6f);
                    kipUpAfterOwnThrow = false;
                    drunkGetUp = false; Enter(State.Ground);
                }
                break;

            case State.Hurt:
                // kombon rikkoja: osuman aikana suojaus + lyönti (tai jo pidetty suojaus + lyönti) katkaisee vihun sarjan, jos sarja on yhä käynnissä
                if (height <= 0f && HasBlock && blockHeld && (punchPressed || Time.time < counterBufferUntil) && StartCounterIfPossible()) break;
                MoveOnGround(hurtVel * dt);
                hurtVel = Vector2.MoveTowards(hurtVel, Vector2.zero, 10f * dt);
                if (height > 0f)   // osuma ilmassa: pudotaan maahan
                {
                    verticalVel -= G * dt;
                    height = Mathf.Max(0f, height + verticalVel * dt);
                }
                if (stateTime >= (dazeLen > 0f ? dazeLen : hurtTime) && height <= 0f) { dazeLen = 0f; Enter(State.Ground); }
                break;

            case State.PieHit:
                MoveOnGround(hurtVel * dt);
                hurtVel = Vector2.MoveTowards(hurtVel, Vector2.zero, 10f * dt);
                if (height > 0f)
                {
                    verticalVel -= G * dt;
                    height = Mathf.Max(0f, height + verticalVel * dt);
                }
                if (stateTime >= PieHitTimes[0] + PieHitTimes[1] + PieHitTimes[2] && height <= 0f) Enter(State.Ground);
                break;
        }

        ApplyVisual();
        UpdateSpecialFx();
    }

    // ---- erikoisliikkeiden efektit: haamukuvat, latauksen hehku, pöly ----
    int fxStage;          // tilan sisäiset kertaefektit (pöly ym.), nollautuu tilan vaihtuessa
    float fxTimer;
    static readonly Color TrailTint = new Color(0.78f, 0.62f, 1f), ChargeTint = new Color(1f, 0.85f, 0.3f);

    void Dust(float size)
    {
        int order = body != null ? body.sortingOrder - 1 : Mathf.RoundToInt(-transform.position.y * 100f);
        DustPuff.Spawn(transform.position, order, size);
    }

    void UpdateSpecialFx()
    {
        if (body == null || Time.timeScale < 0.1f) return;
        fxTimer -= Time.deltaTime;
        // tuplanyrkin lataus (Ruby): kultainen hehku sykkii hahmon takana syvässä kyykyssä
        if (state == State.BigHook && bigHookAir > 0f && ThrowPose.Index(CurBigHookTimes, stateTime) == 3)
        {
            if (fxTimer <= 0f) { fxTimer = 0.08f; Afterimage.Spawn(body, ChargeTint, 0.16f, 0.55f, 1.07f, -1); }
            return;
        }
        // nopeat erikoisliikkeet: haalistuvat haamukuvat perään
        bool trail = state == State.Pendulum || state == State.Special || state == State.DropKick
                     || (state == State.BigHook && height > 0.05f);
        if (trail && fxTimer <= 0f) { fxTimer = 0.04f; Afterimage.Spawn(body, TrailTint, 0.2f, 0.45f, 1f, -1); }
    }

    void Enter(State s)
    {
        if (s != State.Special) mayhemOn = false;
        if (s != State.Thrown) creamSlip = false;
        if (s != State.KneeStrike) duckKnee = false;   // väistöstä lähtenyt polviisku kaataa vain itse iskun ajan
        bool panState = s == State.PanPick || s == State.PanHold || s == State.PanSwing || s == State.PanThrow;
        if (!panState && Pan.HeldBy(this) != null) Pan.DropHeld(this);
        SkateOnEnter(s);
        fxStage = 0;
        // rinnuksista-lyönnit keskeytyivät (esim. ovi tai kuolema): vihu irti, ettei jää otteeseen
        if (state == State.Pummel && s != State.Pummel && pummelTarget != null)
        {
            pummelTarget.ReleaseKnockdown(0, transform.position.x);
            pummelTarget = null;
        }
        if (state == State.HeadCrush && s != State.HeadCrush) ReleaseHeadCrushTargets();
        chainLinks = IsAttackState(s) && IsAttackState(state) ? chainLinks + 1 : 0;   // isku alkaa suoraan toisesta iskusta = ketju
        state = s;
        stateTime = 0f;
        if (s == State.Punch || s == State.Kick || s == State.SideKick || s == State.HiKick || s == State.SoloKick || s == State.KneeStrike || s == State.KneeDash || s == State.DropKick || s == State.BigHook || s == State.SkatePunch || s == State.Elbow || s == State.SpinPunch || s == State.AxeKick || s == State.SpinKick) HitFx.PlayWhoosh();   // viuhahdus aina kun isku tai potku heilahtaa
        if (s != State.Punch && s != State.Kick && s != State.HiKick && s != State.SideKick) flurry = false;
        if (s != State.Punch) { flurryKickQueued = false; kneeStrikeQueued = false; dashKneeQueued = false; backKickQueued = false; elbowQueued = false; spinQueued = false; }
        if (s == State.Ground) { rubyAxeQueued = false; rubySpinQueued = false; }
        if (s != State.KneeStrike) { headbuttQueued = false; kneeKickPresses = 0; }
        if (s != State.Push) headbuttFinisher = false;
        if (s != State.Punch && s != State.Kick && s != State.SideKick) pendulumQueued = false;
        if (s != State.JumpSquat) scissorJump = false;
        if (s != State.Ground) { moving = false; running = false; }
        if (s != State.Hurt) dazeLen = 0f;
    }

    AudioSource audioSource;
    int lastGrunt = -1;
    AudioClip[] specialGrunts;   // Ruby: erikoisliikkeiden ja yksittäisten potkujen äänet
    AudioClip riseCurse;         // Ruby: "perkele" ennen nousua
    [Tooltip("Kuinka usein Ruby kiroaa noustessaan (0–1).")]
    [Range(0f, 1f)] public float riseCurseChance = 0.35f;

    /// Erikoisliike: omat äänet, jos on (muuten tavallinen grunt).
    void PlayGruntSpecial()
    {
        if (specialGrunts == null || specialGrunts.Length == 0) { PlayGruntRaw(); return; }
        PlayFrom(specialGrunts);
    }

    /// Yksittäinen potku: satunnaisesti erikois- tai iskuääni.
    void PlayGruntMixed()
    {
        if (ComboVoiceSkip()) return;
        if (specialGrunts == null || specialGrunts.Length == 0 || UnityEngine.Random.value < 0.5f) { PlayGruntRaw(); return; }
        PlayFrom(specialGrunts);
    }

    // Ruby: kombossa ääni vain joka toisella iskulla (peräkkäiset iskut alle 0,8 s välein), ettei huutoa tule jatkuvasti
    float lastComboGruntCall = -9f;
    int comboGruntN;
    bool ComboVoiceSkip()
    {
        if (AppliedCharacter != 1) return false;
        float now = Time.time;
        comboGruntN = now - lastComboGruntCall < 0.8f ? comboGruntN + 1 : 0;
        lastComboGruntCall = now;
        return comboGruntN % 2 == 1;
    }

    void PlayFrom(AudioClip[] set)
    {
        if (audioSource == null) return;
        var c = set[UnityEngine.Random.Range(0, set.Length)];
        if (c == null) return;
        audioSource.pitch = 1f + UnityEngine.Random.Range(-gruntPitchVariation, gruntPitchVariation);
        audioSource.PlayOneShotLeveled(c, gruntVolume * VoiceVolume);
    }

    /// Soittaa satunnaisen gruntin (ei samaa kahdesti peräkkäin) pienellä sävelkorkeuden vaihtelulla.
    void PlayGrunt()
    {
        if (ComboVoiceSkip()) return;
        PlayGruntRaw();
    }

    void PlayGruntRaw()
    {
        if (audioSource == null || attackGrunts == null || attackGrunts.Length == 0) return;
        int i = UnityEngine.Random.Range(0, attackGrunts.Length);
        if (attackGrunts.Length > 1 && i == lastGrunt) i = (i + 1) % attackGrunts.Length;
        lastGrunt = i;
        if (attackGrunts[i] == null) return;
        audioSource.pitch = 1f + UnityEngine.Random.Range(-gruntPitchVariation, gruntPitchVariation);
        audioSource.PlayOneShotLeveled(attackGrunts[i], gruntVolume * VoiceVolume);
    }

    // ---------------- Taistelu ----------------

    bool attackHit;
    Vector2 hurtVel;
    float shakeUntil;       // osuman tärinä (reaaliaikaa, näkyy osumapysäytyksen aikana)

    /// Onko pelaaja maassa tai osuman kourissa (viholliset eivät silloin aloita uutta lyöntiä).
    public bool IsDown => state == State.Hurt || state == State.PieHit || state == State.CounterThrow || state == State.WhipCatch || state == State.Pummel || state == State.HeadCrush || state == State.SplitKick || state == State.Grabbed || state == State.Thrown || state == State.Down || state == State.KipUp
                          || GameOver || invulnTimer > 0f;

    // ---------------- Heitto (vihollinen tarttuu kiinni) ----------------
    [Header("Heitetyksi joutuminen")]
    [Tooltip("Kuinka kauan maataan heiton jälkeen.")]
    public float thrownDownTime = 0.9f;
    [Tooltip("8 kuvaa: 0–1 ote, 2 nostettuna, 3 pään yllä, 4 lento, 5 isku maahan, 6 pomppu, 7 makaa.")]
    public Sprite[] thrownSprites;
    public bool HasThrowSprites => thrownSprites != null && thrownSprites.Length >= 8;
    [Tooltip("Kip-up-nousu maasta (6 kuvaa).")]
    public Sprite[] kipUpSprites;
    public float kipUpFrameTime = 0.1f;
    float[] kipUpTimes;   // kuvakohtaiset ajat (Rubyn windmill), null = tasainen kipUpFrameTime
    [Tooltip("Windmill-nousu tönäisee ympärillä olevat kumoon (vain kaaduttua, ei oman heiton jälkeen).")]
    public int getupSweepDamage = 5;
    public float getupSweepReach = 2.0f;
    bool getupSweep;   // Ruby: nousun pyörähdys on hyökkäys
    readonly System.Collections.Generic.HashSet<Enemy> getupHits = new System.Collections.Generic.HashSet<Enemy>();

    /// Nousun pyörähdys: osuu kerran jokaiseen lähellä olevaan molemmin puolin, pieni vahinko ja kaato.
    void GetupSweep()
    {
        Vector3 me = transform.position;
        bool any = false;
        foreach (var e in Enemy.All.ToArray())
        {
            if (e == null || e.IsDead || e.ally || getupHits.Contains(e)) continue;
            Vector3 p = e.transform.position;
            if (Mathf.Abs(p.x - me.x) > getupSweepReach || Mathf.Abs(p.y - me.y) > attackDepth + 0.15f) continue;
            getupHits.Add(e);
            if (e.TakeHit(getupSweepDamage, me.x, true))
            {
                any = true;
                HitSpark.Spawn(new Vector3(p.x - Mathf.Sign(p.x - me.x) * 0.3f, p.y + 1.0f, 0f), false, Mathf.RoundToInt(-p.y * 100f) + 5);
            }
        }
        if (any) HitFx.OnHit(false);
    }
    float heldRot;          // kuvan kierto nostossa ja lennossa (astetta), jos omia kuvia ei ole
    int heldPose;           // mikä kuvista 0–3 näytetään nostossa
    int pendingDamage;

    /// Vihollinen yrittää tarttua. Onnistuu vain, kun pelaaja on maassa eikä kesken erikoisliikkeen.
    public bool BeginGrab(float enemyX)
    {
        if (Riding) return false;
        if (GameOver || invulnTimer > 0f || height > 0.3f) return false;
        if (ChainArmor) return false;   // kombon aikana ei voi tarttua
        if ((state == State.Hurt && dazeLen <= 0f) || state == State.PieHit || state == State.Special || state == State.Grabbed || state == State.Thrown || state == State.Down
            || state == State.Air || state == State.JumpSquat || state == State.CounterThrow || state == State.Pummel || state == State.HeadCrush || state == State.SplitKick || state == State.Counter) return false;
        facingRight = enemyX > transform.position.x;    // kasvot tarttujaan päin
        DropCrate();
        Enter(State.Grabbed);
        heldRot = 0f;
        return true;
    }

    /// Tarttuja liikuttaa pelaajaa: paikka (x, syvyys), korkeus maasta ja kierto.
    public void SetHeld(Vector3 pos, float lift, float rot, int pose = 0)
    {
        if (state != State.Grabbed) return;
        transform.position = new Vector3(pos.x, Mathf.Clamp(pos.y, minDepthY, maxDepthY), 0f);
        height = lift;
        heldRot = rot;
        heldPose = pose;
    }

    /// Tarttuja heittää: lento vaakanopeudella vx, ylöspäin up; vahinko tulee maahan osuessa.
    readonly System.Collections.Generic.HashSet<Enemy> slideBowled = new System.Collections.Generic.HashSet<Enemy>();
    void SlideBowl()
    {
        if (stateTime < 0.05f) slideBowled.Clear();
        Vector3 me = transform.position;
        foreach (var e in Enemy.All.ToArray())
        {
            if (e == null || e.IsDead || slideBowled.Contains(e)) continue;
            Vector3 q = e.transform.position;
            if (Mathf.Abs(q.x - me.x) > 1.1f || Mathf.Abs(q.y - me.y) > 0.55f) continue;
            slideBowled.Add(e);
            if (e.TakeHit(10, q.x - Mathf.Sign(slideVel.x), true)) HitSpark.Spawn(new Vector3(q.x, q.y + 1.8f, 0f), true, Mathf.RoundToInt(-q.y * 100f) + 5);
        }
        // liukuva hero rikkoo pöydät ja kaataa tuolit tieltään
        for (int ci = Crate.All.Count - 1; ci >= 0; ci--)
        {
            var c = Crate.All[ci];
            if (c == null || !c.breakable || !c.CanBeHit || c.breakSprites == null || c.breakSprites.Length == 0) continue;
            Vector3 q = c.transform.position;
            if (Mathf.Abs(q.x - me.x) < c.impactRadiusX && Mathf.Abs(q.y - me.y) < 0.6f) c.Smash();
        }
        foreach (var ch in Chair.All.ToArray())
        {
            if (ch == null || !ch.CanBeHit) continue;
            Vector3 q = ch.transform.position;
            if (Mathf.Abs(q.x - me.x) < 1.1f && Mathf.Abs(q.y - me.y) < 0.6f) ch.Knock(me.x - Mathf.Sign(slideVel.x), false);
        }
    }
    /// Kulmassa maahan tullessa liukuu vähän: pienestä iskusta pari askelta, kovasta (alakoukku) pitkälle.
    static Vector2 SoftSlide(Vector2 v)
    {
        float sp = Mathf.Abs(v.x);
        if (sp < 2.5f) return Vector2.zero;
        return new Vector2(v.x, 0f) * Mathf.Lerp(0.3f, 0.5f, Mathf.InverseLerp(6f, 30f, sp));
    }
    Vector2 slideVel; bool slideOnLand; float slideScale = 1f;   // liukuheitto (kapteeni): lattialla liukuu heittäjästä poispäin
    public void Throw(float vx, float up, int damage, bool slide = false, float slideDist = 1f)
    {
        if (state != State.Grabbed) return;
        slideScale = Mathf.Sqrt(Mathf.Max(0.05f, slideDist)); slideOnLand = slide; slideVel = Vector2.zero;
        airVel = new Vector2(vx, 0f);
        verticalVel = up;
        pendingDamage = damage;
        Enter(State.Thrown);
        knockedDown = false;
    }

    /// Tarttuja päästää irti ilman heittoa (esim. ote keskeytyi): takaisin jaloilleen.
    public void ReleaseGrab()
    {
        if (state != State.Grabbed) return;
        height = 0f; heldRot = 0f;
        Enter(State.Ground);
    }

    /// Isku otteessa (Horhen turpaanveto): vahinko, ääni ja kipinä, pelaaja pysyy otteessa.
    public void HitWhileHeld(int damage)
    {
        if (state != State.Grabbed || GameOver) return;
        PlayClip(hurtSounds);
        HitFx.OnHit(false);
        ApplyDamage(GameSettings.ScaleToPlayer(damage));
        if (GameOver) ReleaseGrab();
    }

    /// Otteen viimeinen isku: irti ja lentää selälleen (torjumaton).
    public void ReleaseFromClinch(float enemyX, int damage, float speed, float up)
    {
        if (state != State.Grabbed) return;
        height = 0f; heldRot = 0f;
        Enter(State.Ground);
        TakeKnockdown(damage, enemyX, speed, up, null, true);
    }

    /// Osuma ajon aikana (esim. vihun potku prätkän selästä): vahinko ja ääni, ei kaatumista.
    public void HitWhileRiding(int damage)
    {
        if (GameOver || invulnTimer > 0f) return;
        PlayClip(hurtSounds);
        ApplyDamage(damage);
        invulnTimer = Mathf.Max(invulnTimer, 0.8f);
    }

    /// Sparraus kehässä (MarcusBoxer asettaa): osumat eivät tapa pelaajaa.
    public static bool Sparring;
    /// Sparrauksessa energia loppui: MarcusBoxer kaataa heron, näyttää YOU LOSE ja vie kehän ulkopuolelle.
    public static System.Action<PlayerController> SparDefeated;

    /// Kaataa heron maahan ilman vahinkoa (sparrauksen häviö); ohittaa osuma- ja kaatumissuojat.
    public void SparKnockOut(float attackerX)
    {
        bool fromRight = attackerX > transform.position.x;
        DropCrate();
        Bottle.DropHeld(this);
        Chair.DropHeld(transform.position);
        Pan.DropHeld(this);
        Cue.DropHeld(transform.position);
        LifeRing.DropHeld(transform.position);
        Lid.DropHeld(transform.position);
        facingRight = fromRight;
        heldRot = 0f;
        height = Mathf.Max(height, 0.05f);
        airVel = new Vector2(fromRight ? -3.5f : 3.5f, 0f);
        verticalVel = 5f;
        pendingDamage = 0;
        HitFx.OnHit(true);
        Enter(State.Thrown);
        knockedDown = true;
    }

    /// Pakotettu häviö (esim. pelastettava kaveri Rex kuolee): energia nollaan, GameOver.
    public void Defeat() { if (GameOver) return; health = 0; DeadAt = Time.time; GameOver = true; }

    void ApplyDamage(int damage)
    {
        if (IsDrunk) damage = Mathf.CeilToInt(damage * drunkDamageTaken);
        health = Mathf.Max(Sparring ? 1 : 0, health - damage);   // sparraus (Marcus): ei kuole
        if (Sparring && health <= 1 && SparDefeated != null) SparDefeated(this);   // energia loppui sparrauksessa: häviö (MarcusBoxer)
        if (health <= 0) { health = 0; if (!GameOver) DeadAt = Time.time; GameOver = true; }   // yksi energiapalkki: ei elämiä
    }
    /// Elämät loppuivat.
    public bool GameOver { get; private set; }
    /// Pelaajan numero: 0 = P1 (Rocco tai valittu hahmo), 1 = P2 (kaksinpeli).
    [HideInInspector] public int playerIndex;
    /// Milloin energia loppui (kaksinpelin herätys).
    public float DeadAt { get; private set; }

    void OnDestroy() { Players.Unregister(this); }

    /// Kaksinpeli: P2 perii P1:n alueen rajat (syvyys, jalkakäytävä).
    public void CopyAreaFrom(PlayerController o)
    {
        minDepthY = o.minDepthY; maxDepthY = o.maxDepthY; useSidewalk = o.useSidewalk; sidewalkHeight = o.sidewalkHeight; curbDepthY = o.curbDepthY;
    }

    /// Kaksinpeli: kaatunut pelaaja herää annettuun paikkaan annetulla energialla.
    public void Revive(int hp, Vector3 pos)
    {
        GameOver = false;
        health = Mathf.Clamp(hp, 1, maxHealth);
        invulnTimer = 2f;
        TeleportTo(pos);
        Enter(State.Ground);
    }
    float invulnTimer;

    /// Energian palautus (ruoka ja juoma). Palauttaa todellisen lisäyksen.
    public int Heal(int amount)
    {
        int before = health;
        health = Mathf.Min(maxHealth, health + amount);
        return health - before;
    }

    public void AddMoney(int amount) { money += amount; }
    [ContextMenu("Lisää 1000 mk")] void Add1000Marks() { money += 1000; }   // testausta varten: Playssa hahmon (Player) komponentin kolmen pisteen valikosta
    int healthBoost;
    public const int MaxHealthCap = 500;
    /// Voimakuvake: energiapalkki pitenee (ja täyttyy saman verran).
    public void AddMaxHealth(int amount)
    {
        int add = Mathf.Min(amount, MaxHealthCap - maxHealth);
        if (add <= 0) { Heal(amount); return; }
        maxHealth += add; healthBoost += add; health += add;
    }
    /// Vaikeustason vaihto kesken pelin: alkuenergia muuttuu, voimakuvakkeiden lisäykset säilyvät.
    public void SetBaseHealth(int baseMax)
    {
        maxHealth = Mathf.Min(MaxHealthCap, baseMax + healthBoost);
        health = Mathf.Min(health, maxHealth);
    }
    /// Kuinka korkealla pelaaja on hypyssä (vihollisen lyönti menee ali, jos korkealla).
    public float AirHeight => height;

    bool creamSlip; float creamSlipUntil;
    /// Liukastuminen kermaläikässä (CreamPuddle): kävellessä/juostessa sätkii hetken liukuen suuntaan dir ja kaatuu selälleen (ei vahinkoa).
    public bool CreamSlip(float dir, float time, float speed)
    {
        if (state != State.Ground || height > 0.01f || GameOver || Riding || Scripted || invulnTimer > 0f) return false;
        DropCrate(); Bottle.DropHeld(this);
        facingRight = dir > 0f; heldRot = 0f;
        height = 0.1f; verticalVel = 0f; airVel = new Vector2(Mathf.Sign(dir) * speed, 0f);
        pendingDamage = 0;
        Enter(State.Thrown);
        knockedDown = true; creamSlip = true; creamSlipUntil = Time.time + time;
        PlayClip(hurtSounds);
        return true;
    }

    /// Putoaminen kerroksen reunalta (SiteLevels): jalat siirtyvät alemmalle tasolle (newY), korkeus kasvaa saman verran (hahmo pysyy kuvassa paikallaan) ja hero putoaa.
    /// Ilmassa/lennossa olevaan lisätään vain korkeus (oma fysiikka jatkuu); muuten pudotaan hyppytilassa. Vahinko ei tapa (vähintään 1).
    public void DropToLevel(float newY, int damage)
    {
        float dh = transform.position.y - newY;
        if (dh <= 0.01f) return;
        var p = transform.position; p.y = newY; transform.position = p;
        height += dh;
        bool ownPhysics = state == State.Air || state == State.Hurt || state == State.PieHit || state == State.Thrown;
        if (!ownPhysics)
        {
            verticalVel = 0f; jumpKick = false; scissor = false;
            airVel = new Vector2((facingRight ? 1f : -1f) * 1.2f, 0f);
            Enter(State.Air);
        }
        if (damage > 0) health = Mathf.Max(1, health - damage);
    }

    // ---------------- Huumaus (Gustavin hiekka) ----------------
    float dazeLen;
    [Header("Huumaus (Gustavin hiekka)")]
    [Tooltip("3 kuvaa: 0 vavahdus, 1–2 silmien hieronta (valikko 214).")]
    public Sprite[] dazeSpritesRocco, dazeSpritesRuby;
    /// Huumattu: ei voi liikkua tai lyödä (osumatila), mutta iskut ja ote osuvat. Ei vaikuta ilmassa, maassa, heitossa tms.
    public bool IsDazed => state == State.Hurt && dazeLen > 0f;
    public bool IsGrabbed => state == State.Grabbed;
    public void Daze(float seconds)
    {
        if (GameOver || Riding || invulnTimer > 0f || height > 0.3f || ChainArmor) return;   // kombon aikana hiekka ei huumaa
        if (state == State.Hurt || state == State.PieHit || state == State.Special || state == State.Grabbed || state == State.Thrown || state == State.Down || state == State.KipUp
            || state == State.CounterThrow || state == State.Pummel || state == State.HeadCrush || state == State.SplitKick || state == State.WhipCatch) return;
        DropCrate();
        hurtVel = Vector2.zero;
        Enter(State.Hurt);
        dazeLen = seconds;
        PlayClip(hurtSounds);
    }
    // ---------------- Counter-isku: suojaus + lyönti kesken vihun hyökkäyksen/kombon ----------------
    [Header("Counter-isku (suojaus + lyönti)")]
    [Tooltip("5 kuvaa: torjunta, käsi alas, veto taakse, lyönti, lyönti pitkänä (valikko 219).")]
    public Sprite[] counterSpritesRocco, counterSpritesRuby;
    public int counterDamage = 14, counterBossDamage = 10;
    [Tooltip("Vihun horjahdus (s): tavallinen vihu / pomo (pomoilla vain sarja katkeaa).")]
    public float counterStun = 0.8f, counterBossStun = 0.35f;
    public float counterCooldown = 0.7f, counterLunge = 0.9f, counterRange = 2.6f;
    const float CounterFrameTime = 0.035f;                    // nopea: vihu ei ehdi reagoida
    const float CounterImpactTime = 3f * CounterFrameTime;    // lyönti osuu kuvan 4 alkaessa
    const float CounterTotal = 5f * CounterFrameTime + 0.12f;
    float counterReadyAt, counterBufferUntil;
    bool counterHitDone;
    [Tooltip("Counterin jysähdysääni (counter_thud1–3): soi heti kun combo-breaker lähtee, ennen iskua.")]
    public AudioClip[] counterSounds;
    bool HasCounter { get { var cs = AppliedCharacter == 1 ? counterSpritesRuby : counterSpritesRocco; return cs != null && cs.Length >= 5; } }

    /// Suojassa lyöntinappi: jos vihu on kesken hyökkäyksen edessä, tehdään counter. Palauttaa true, jos alkoi.
    bool StartCounterIfPossible()
    {
        if (!HasCounter || Time.time < counterReadyAt || (state == State.Block && blockReleasing)) return false;
        if (Scripted || GameOver || Riding || carried != null || Bottle.HeldBy(this) != null) return false;
        float side = facingRight ? 1f : -1f;
        Vector3 me = transform.position;
        bool found = false;
        foreach (var en in Enemy.All)
        {
            if (en == null || en.IsDead || !en.isActiveAndEnabled || !en.InAttack) continue;
            float dx = en.transform.position.x - me.x;
            if (dx * side < -0.3f || Mathf.Abs(dx) > counterRange + 0.4f || Mathf.Abs(en.transform.position.y - me.y) > attackDepth) continue;
            found = true; break;
        }
        if (!found) return false;
        counterReadyAt = Time.time + counterCooldown;
        counterBufferUntil = -1f;
        counterHitDone = false;
        Enter(State.Counter);
        PlayClip(counterSounds);   // jysähdys: combo-breaker kuuluu ennen iskua
        return true;
    }

    void UpdateCounter(float dt)
    {
        Lunge(counterLunge, CounterImpactTime, dt);
        if (!counterHitDone && stateTime >= CounterImpactTime) { counterHitDone = true; CounterStrike(); }
        if (stateTime >= CounterTotal) Enter(State.Ground);
    }

    /// Lyönti osuu kaikkiin edessä oleviin vielä hyökkääviin vihuihin: sarja katkeaa, vihu horjahtaa.
    void CounterStrike()
    {
        float side = facingRight ? 1f : -1f;
        Vector3 me = transform.position;
        bool any = false;
        foreach (var en in Enemy.All.ToArray())
        {
            if (en == null || en.IsDead || !en.isActiveAndEnabled || !en.InAttack) continue;
            Vector3 p = en.transform.position;
            float dx = p.x - me.x;
            if (dx * side < -0.3f || Mathf.Abs(dx) > counterRange || Mathf.Abs(p.y - me.y) > attackDepth) continue;
            if (en.CounterHit(en.isBoss ? counterBossDamage : counterDamage, me.x, en.isBoss ? counterBossStun : counterStun))
            {
                any = true;
                HitSpark.Spawn(new Vector3(p.x - side * 0.35f, p.y + 2.2f, 0f), false, Mathf.RoundToInt(-p.y * 100f) + 5);
            }
        }
        if (any) { HitFx.OnHit(false); shakeUntil = HitFx.ShakeUntil(false); }
    }

    /// Suojaus on ylhäällä ja käännetty hyökkääjää (x) kohti: torjuu edestä tulevan.
    public bool BlocksFrom(float attackerX) => state == State.Block && !blockReleasing && ((attackerX > transform.position.x) == facingRight);
    /// Etummaisen nyrkin paikka maailmassa (pullo piirretään sen taakse).
    public Vector3 FistWorld
    {
        get
        {
            if (body == null) return transform.position + new Vector3(facingRight ? 0.76f : -0.76f, 2.25f + height, 0f);
            Vector2 f = HeroFist.For(body.sprite);
            return body.transform.position + new Vector3(facingRight ? f.x : -f.x, f.y, 0f);
        }
    }
    public int BodySortOrder => body != null ? body.sortingOrder : Mathf.RoundToInt(-transform.position.y * 100f);
    /// Heron kuva (pullon päälle piirrettävää nyrkkiä varten).
    public SpriteRenderer BodyRenderer => body;

    /// fromCombo: kombon jatkona lataus jää pois (alkaa syvästä kyykystä), joten koukku tulee nopeasti.
    void StartBigHook(bool fromCombo = false)
    {
        bigHookHit = false; attackHit = false; bigHookQueued = false;
        facingRight = downFwdDir >= 0f;
        downFwdTime = -9f;
        PlayGruntSpecial();
        Enter(State.BigHook);
        if (fromCombo) stateTime = ThrowPose.Start(CurBigHookTimes, bigHookComboIdx) + (bigHookAir > 0f ? 0.29f : 0f);   // Ruby: latausta vain hetki
    }

    /// Kovis, samoalainen ja portsari kestävät koukun kaatuen; muut lentävät ilmaan.
    static bool HeavyForHook(Enemy e)
    {
        string n = e.gameObject.name;
        return n.Contains("Kovis") || n.Contains("Samoa") || n.Contains("Portsari");
    }

    void BigHookImpact()
    {
        float dir = facingRight ? 1f : -1f;
        if (AppliedCharacter == 1 && ChainArt && megaPos >= RubyPattern.Length && Time.time - megaLastTime < 3f)
        {
            // Rubyn ketjussa tuplalyönti vain osuu (vihu jää leijumaan), heiluripotku lennättää
            if (AttackEnemies(bigHookReach, bigHookDamage, true, 3.0f)) { HitFx.Freeze(0.12f); if (CameraFollow.Instance != null) CameraFollow.Shake(0.22f, 0.22f); }
            return;
        }
        bool megaFinish = megaPos >= MegaPattern.Length && Time.time - megaLastTime < 4f;   // kymmenen iskun kombo meni läpi
        if (!AttackEnemies(bigHookReach, bigHookDamage, true, 3.0f)) { if (megaFinish) { HitFx.FinisherFx("KOMBO!", false); CameraFollow.Shake(0.3f, 0.3f); } return; }
        bool any = false;
        foreach (var e in lastHitEnemies)
        {
            if (e == null) continue;
            any = true;
            if (!HeavyForHook(e)) e.Launch(dir * bigHookLaunchX, bigHookLaunchUp);   // lentää korkealle
        }
        if (any && megaFinish)
        {
            HitFx.FinisherFx("KOMBO!", true);
            if (CameraFollow.Instance != null) CameraFollow.Shake(0.5f, 0.55f);
        }
        if (any)
        {
            bool ruby = bigHookAir > 0f;
            HitFx.Freeze(ruby ? 0.17f : 0.12f);   // erikoisliikkeen osuma: pidempi pysäytys (Rubyn tuplalyönti vielä pidempi)
            HitFx.PlayClip(Resources.Load<AudioClip>("Sfx/paiskaus"), 1f);
            if (CameraFollow.Instance != null) CameraFollow.Shake(ruby ? 0.32f : 0.22f, ruby ? 0.3f : 0.25f);
        }
    }

    void StartDropKick()
    {
        if (Skating) { skateVel.x = skateVel.x * 0.9f; LaunchBoard(); }   // tuplapotku laudalta: lauta jatkaa matkaa
        dropKickHit = false; attackHit = false;
        if (Mathf.Abs(lastGroundVel.x) > 0.1f) facingRight = lastGroundVel.x > 0f;
        lastPunchPressTime = lastJumpPressTime = -9f;
        PlayGrunt();
        Enter(State.DropKick);
    }

    /// Nosto- tai heittosarjan kuva (pullonosto.png).
    int SmallFrame()
    {
        bool pick = state == State.SmallPick || state == State.CuePick || state == State.PanPick;
        float[] times = pick ? ThrowPose.PickTimes : ThrowPose.ThrowTimes;
        int[] frames = pick ? ThrowPose.PickFrames : ThrowPose.ThrowFrames;
        int i = ThrowPose.Index(times, stateTime);
        return frames[i < 0 ? frames.Length - 1 : i];
    }

    /// Pullo käden takana: nosto- ja heittokuvissa kuvakohtainen käsi, muuten etummainen nyrkki.
    public bool BottleGrip(out Vector3 hand, out float rot, out int order)
    {
        float dir = facingRight ? 1f : -1f;
        order = BodySortOrder + 1;   // vartalon eteen; nyrkki piirretään pullon päälle (Bottle)
        if ((state == State.SmallPick || state == State.SmallThrow) && HasSmallItem && body != null)
        {
            if (!(smallGrips ?? ThrowPose.Hero).TryGetValue(SmallFrame(), out var g)) { hand = Vector3.zero; rot = 0f; return false; }
            hand = body.transform.position + new Vector3(dir * g.hand.x, g.hand.y, 0f);
            rot = dir * g.rot;
            return true;
        }
        hand = FistWorld;
        rot = dir * 10f;
        return true;
    }

    /// Tarkistaa, osuuko pelaajan isku viholliseen. Palauttaa true, jos osui ainakin yhteen.
    /// sparkHeight = osumaläiskän korkeus maasta (pää n. 2.8, vatsa 2.0, jalat 1.2).
    /// Onko käynnissä oleva isku potku (telkkari lentää vain potkusta).
    public static bool AttackIsKick { get; private set; }

    readonly System.Collections.Generic.List<Enemy> lastHitEnemies = new System.Collections.Generic.List<Enemy>();

    bool AttackEnemies(float reach, int damage, bool knockdown, float sparkHeight = 2.2f)
    {
        AttackIsKick = state == State.Kick || state == State.SoloKick || state == State.Pendulum || state == State.HiKick || state == State.SideKick || state == State.Air || state == State.Special || state == State.KneeStrike || state == State.KneeDash || state == State.ChairSwing || state == State.CueSwingA || state == State.CueSwingB || state == State.DropKick;
        float side = facingRight ? 1f : -1f;
        Vector3 me = transform.position;
        bool any = false, heavy = false;
        if (AttackIsKick && state != State.ChairSwing && state != State.CueSwingA && state != State.CueSwingB)
        {
            any = DesertTumbleweeds.TryKick(me, side, reach, attackDepth);
            any |= LifeRing.KickTires(me, side, reach, attackDepth);
        }
        lastHitEnemies.Clear();
        if (MirrorImages.TryHit(me, facingRight, reach, attackDepth)) any = true;
        if (Jerrycan.TryDeflect(me, facingRight, reach, attackDepth)) any = true;   // taikurin ampuman gallonan voi lyödä takaisin   // taikurin peilikuvat häviävät savuna, kun niihin osuu
        bool drunkKnock = IsDrunk && !knockdown && UnityEngine.Random.value < drunkKnockChance;   // kännissä heilautus kaataa
        foreach (var e in Enemy.All.ToArray())
        {
            if (e == null || e.IsDead) continue;
            if (e.ally && !e.TurnsOnHero) continue;   // liittolaiseen ei osu (kannen auttajat kääntyvät, kun rosvot on kaadettu)
            Vector3 p = e.transform.position;
            float dx = p.x - me.x;
            bool inFront = facingRight ? dx >= -0.3f && dx <= reach : dx <= 0.3f && dx >= -reach;
            if (!inFront || Mathf.Abs(p.y - me.y) > attackDepth) continue;
            if (e.ally) Enemy.TurnAlliesHostile(me);
            float skateHit = SkateHitSpeed;   // laudalta vauhdissa tehty isku kaataa ja lennättää
            bool kd = knockdown || drunkKnock || skateHit >= SkateLaunchMinSpeed;
            if (e.TakeHit(damage, me.x, kd))
            {
                if (skateHit >= SkateLaunchMinSpeed && !e.JustBlocked) WearBoard(4f);   // lauta kuluu osumista
                if (skateHit >= SkateLaunchMinSpeed && kd && !e.JustBlocked && !IsDrunk) e.Launch(side * SkateLaunchX(e, skateHit), drunkLaunchUp * (0.7f + 0.3f * Mathf.Min(1.6f, skateHit / skateSpeedX)));
                // merimieskänni: kaatunut vihu lentää ruudun poikki ja kaataa matkalla muita
                if (IsDrunk && kd && !e.JustBlocked) e.Launch(side * drunkLaunchX * UnityEngine.Random.Range(0.85f, 1.15f) * (knockdown && UnityEngine.Random.value < drunkFarChance ? 1.9f : 1f), drunkLaunchUp);   // kaatava isku (alakoukku) lennättää välillä paljon kauemmas
                any = true;
                // torjuttu isku: sinertävä pieni läiskä
                HitSpark.Spawn(new Vector3(p.x - side * 0.35f, p.y + sparkHeight, 0f), knockdown && !e.JustBlocked, Mathf.RoundToInt(-p.y * 100f) + 5, e.JustBlocked);
                if (knockdown && !e.JustBlocked) heavy = true;   // torjuttu isku: kevyt pysäytys
                if (!e.JustBlocked) lastHitEnemies.Add(e);
            }
        }
        foreach (var c in Crate.All.ToArray())
        {
            if (c == null || !c.CanBeHit) continue;
            Vector3 p = c.transform.position;
            float dx = p.x - me.x;
            if (c.anchored) dx = Mathf.Sign(dx) * Mathf.Max(0f, Mathf.Abs(dx) - c.impactRadiusX);
            bool inFront = facingRight ? dx >= -0.3f && dx <= reach + 0.3f : dx <= 0.3f && dx >= -reach - 0.3f;
            if (!inFront || Mathf.Abs(p.y - me.y) > attackDepth) continue;
            if (c.TakeHit(damage, me.x))
            {
                any = true;
                heavy |= knockdown;
                HitSpark.Spawn(new Vector3(p.x - side * 0.4f, p.y + 0.8f, 0f), false, Mathf.RoundToInt(-p.y * 100f) + 5);
            }
        }
        // nyrkkeilysäkki (Roccon kämppä): heiluu iskusta
        foreach (var bag in PunchingBag.All.ToArray())
        {
            if (bag == null) continue;
            Vector3 p = bag.transform.position;
            float dx = Mathf.Sign(p.x - me.x) * Mathf.Max(0f, Mathf.Abs(p.x - me.x) - bag.halfWidth);
            bool inFront = facingRight ? dx >= -0.3f && dx <= reach + 0.3f : dx <= 0.3f && dx >= -reach - 0.3f;
            if (!inFront || Mathf.Abs(p.y - me.y) > attackDepth) continue;
            bag.Hit(p.x >= me.x ? 1f : -1f, damage, knockdown);
            any = true;
            heavy |= knockdown;
            HitSpark.Spawn(new Vector3(p.x - side * 0.4f, p.y + 1.6f, 0f), false, Mathf.RoundToInt(-p.y * 100f) + 5);
        }
        // biljardipöytä: potkut ja lyönnit hajottavat vähitellen
        foreach (var ob in Obstacle.All.ToArray())
        {
            if (ob == null || !ob.CanBeHit || ob.smashOnly) continue;
            Vector3 q = ob.NearestPoint(me);
            float dx = q.x - me.x;
            bool inFront = facingRight ? dx >= -0.3f && dx <= reach + 0.3f : dx <= 0.3f && dx >= -reach - 0.3f;
            if (!inFront || Mathf.Abs(q.y - me.y) > attackDepth + 0.3f) continue;
            if (ob.TakeHit(damage)) { any = true; HitSpark.Spawn(new Vector3(q.x - side * 0.2f, q.y + 1.0f, 0f), false, Mathf.RoundToInt(-q.y * 100f) + 5); }
        }
        // pelastusrenkaan telineet: pari iskua hajottaa (kaatava heti)
        foreach (var st in RingStand.All.ToArray())
        {
            if (st == null || !st.CanBeHit) continue;
            Vector3 p = st.transform.position;
            float dx = p.x - me.x;

            bool inFront = facingRight ? dx >= -0.3f && dx <= reach + 0.3f : dx <= 0.3f && dx >= -reach - 0.3f;
            if (!inFront || Mathf.Abs(p.y - me.y) > attackDepth) continue;
            if (st.Hit(knockdown)) { any = true; HitSpark.Spawn(new Vector3(p.x - side * 0.3f, p.y + 2.0f, 0f), false, Mathf.RoundToInt(-p.y * 100f) + 5); }
        }
        // kadun telkkarit (maassa): potku lennättää, lyönti hajottaa
        foreach (var tv in TvSet.All.ToArray())
        {
            if (tv == null || !tv.CanBeHit) continue;
            Vector3 p = tv.transform.position;
            float dx = p.x - me.x;

            bool inFront = facingRight ? dx >= -0.3f && dx <= reach + 0.3f : dx <= 0.3f && dx >= -reach - 0.3f;
            if (!inFront || Mathf.Abs(p.y - me.y) > attackDepth) continue;
            if (tv.TakeHit(me.x, AttackIsKick)) any = true;
        }
        // tuolit lattialla: lennähtävät vähän ja kaatuvat (kaatuneen voi nostaa)
        if (state != State.ChairSwing)
            foreach (var ch in Chair.All.ToArray())
            {
                if (ch == null || !ch.CanBeHit) continue;
                Vector3 p = ch.transform.position;
                float dx = p.x - me.x;
                bool inFront = facingRight ? dx >= -0.3f && dx <= reach + 0.3f : dx <= 0.3f && dx >= -reach - 0.3f;
                if (!inFront || Mathf.Abs(p.y - me.y) > attackDepth) continue;
                ch.Knock(me.x, AttackIsKick);
            }
        if (any) HitFx.OnHit(heavy);
        else WhiffDiag(me, reach);
        return any;
    }

    static float nextWhiffLog;
    /// Loki, kun isku ei osu mihinkään vaikka vihuja on lähellä: kertoo miksi (piirakkasota, liittolainen, korkeusero, tila...). Enintään kerran 2 s välein.
    void WhiffDiag(Vector3 me, float reach)
    {
        if (Time.unscaledTime < nextWhiffLog) return;
        var sb = new System.Text.StringBuilder();
        int n = 0;
        foreach (var e in Enemy.All)
        {
            if (e == null || Mathf.Abs(e.transform.position.x - me.x) > reach + 2.5f) continue;
            if (++n > 6) break;
            sb.Append("\n   ").Append(e.DiagString(me));
        }
        if (n == 0) return;   // ei ketään lähellä: tavallinen ohi huitaisu
        nextWhiffLog = Time.unscaledTime + 2f;
        Debug.Log("[Ohi] " + name + " heiluttaa ilmaa: PieWar.Active=" + PieWar.Active + " hero y=" + me.y.ToString("0.00") + " kohdeulottuvuus=" + reach.ToString("0.0") + " syvyysraja=" + attackDepth + " tila=" + state + ", lähivihut:" + sb);
    }

    /// Renkaalla lyönti osuu: rengas lyödään edessä olevan vihun päähän (jos vihulla on renkaan kuvat),
    /// muuten isku kaataa ja rengas putoaa lattialle. Ohi mennessä rengas putoaa eteen.
    void RingSmashImpact()
    {
        Vector3 me = transform.position;
        float dir = facingRight ? 1f : -1f;
        // lähin vihu edessä; seilori (liittolainen) vain, jos vihuja ei ole edessä
        Enemy best = null; float bd = 99f;
        foreach (var e in Enemy.All)
        {
            if (e == null || e.IsDead) continue;
            Vector3 p = e.transform.position;
            float dx = (p.x - me.x) * dir;
            if (dx < -0.3f || dx > ringSmashReach || Mathf.Abs(p.y - me.y) > attackDepth) continue;
            float score = Mathf.Abs(dx) + (e.ally ? 10f : 0f);
            if (score < bd) { bd = score; best = e; }
        }
        RingStand.SmashNear(me + new Vector3(dir * 1.6f, 0f, 0f), 1.0f, attackDepth);
        if (best != null)
        {
            Vector3 p = best.transform.position;
            var held = LifeRing.Held;
            if (held != null && !held.tire && best.HasRingArt && best.PutRing(held.sprites, me.x))
            {
                LifeRing.ConsumeHeld();
                HitFx.OnHit(true);
                HitSpark.Spawn(new Vector3(p.x, p.y + 2.6f, 0f), true, Mathf.RoundToInt(-p.y * 100f) + 5);
                return;
            }
            if (best.TakeHit(ringSmashDamage, me.x, true))
            {
                HitFx.OnHit(true);
                HitSpark.Spawn(new Vector3(p.x - dir * 0.35f, p.y + 2.6f, 0f), !best.JustBlocked, Mathf.RoundToInt(-p.y * 100f) + 5, best.JustBlocked);
            }
            LifeRing.DropHeld(new Vector3(p.x - dir * 0.6f, p.y - 0.05f, 0f));
            return;
        }
        LifeRing.DropHeldUpright(me + new Vector3(dir * 1.6f, -0.05f, 0f));
    }

    /// Katsooko pelaaja oikealle (viholliset kiertävät selän taakse).
    public bool FacingRight => facingRight;
    /// Kääntyy katsomaan annettua x-paikkaa kohti (esim. Candin treeni).
    public void FaceTowards(float x) { facingRight = x >= transform.position.x; }
    /// Ohjattu liike (esim. kävely Auroran luo): napit eivät toimi, liike tulee ScriptedMove-arvosta.
    public bool Scripted { get; set; }
    /// Härkämuodossa (HeroBull): hero on piilossa.
    public bool BullHidden { get; set; }
    public void GrantInvulnerable(float t) { invulnTimer = Mathf.Max(invulnTimer, t); }
    /// Asettaa loukkaamattomuuden tarkalleen (esim. kapselista ulos: pitkä suoja pois)
    public void SetInvulnerable(float t) { invulnTimer = t; }
    public Vector2 ScriptedMove { get; set; }
    public void Face(bool right) { facingRight = right; }

    /// Siirtää pelaajan heti uuteen paikkaan (ovet): maahan, perustilaan.
    public void TeleportTo(Vector3 pos)
    {
        Pan.DropHeld(this);
        transform.position = pos;
        height = 0f;
        verticalVel = 0f;
        airVel = Vector2.zero;
        hurtVel = Vector2.zero;
        jumpKick = false;
        DropCrate();
        Enter(State.Ground);
        groundHeight = TargetGroundHeight();
        ApplyVisual();
    }

    readonly System.Collections.Generic.HashSet<Enemy> specialHits = new System.Collections.Generic.HashSet<Enemy>();
    readonly System.Collections.Generic.HashSet<Crate> specialCrates = new System.Collections.Generic.HashSet<Crate>();

    /// Pyörähdyspotku: osuu kaikkiin lähellä oleviin molemmin puolin, kerran kuhunkin, ja kaataa.
    void AttackAround()
    {
        Vector3 me = transform.position;
        bool any = false;
        float sf = BossPerks.SpecialFactor, reach = specialReach * (0.5f + 0.5f * sf); int dmg = Mathf.Max(1, Mathf.RoundToInt(specialDamage * sf));   // pomopudotusten taso (4 = täysi voima)
        foreach (var e in Enemy.All.ToArray())
        {
            if (e == null || e.IsDead || specialHits.Contains(e)) continue;
            Vector3 p = e.transform.position;
            if (Mathf.Abs(p.x - me.x) > reach || Mathf.Abs(p.y - me.y) > attackDepth + 0.15f) continue;
            if (e.TakeHit(dmg, me.x, true)) { specialHits.Add(e); any = true; }
        }
        foreach (var c in Crate.All.ToArray())
        {
            if (c == null || !c.CanBeHit || specialCrates.Contains(c)) continue;
            Vector3 p = c.transform.position;
            if (Mathf.Abs(p.x - me.x) > reach || Mathf.Abs(p.y - me.y) > attackDepth + 0.15f) continue;
            if (c.TakeHit(dmg)) { specialCrates.Add(c); any = true; }
        }
        if (!any) return;
        // koko erikoisliikkeestä vain ensimmäinen osuma tärähtää ja pysäyttää; loput vain äänenä, ettei peli pätki joukon keskellä
        if (specialFxDone) HitFx.OnHitQuiet();
        else { specialFxDone = true; HitFx.OnHit(true); }
    }
    bool specialFxDone;

    // ---------------- Mayhem: kultainen mittari staminan alla; täynnä -> tuulimylly / tornadopotku muuttuu 3 s tuhoamiseksi ----------------
    [Header("Mayhem-mittari: täyttyy vihuja lyömällä; täynnä erikoisliike (tuulimylly / tornadopotku) on 3 s tuhoisa liike ruudun poikki")]
    public float mayhem;
    public float mayhemMax = 100f;
    [Tooltip("Mittari täyttyy näin paljon (osuus iskun vahingosta, mittari 0–100).")]
    public float mayhemPerDamage = 0.9f;
    public float mayhemDuration = 3f, mayhemSpeedX = 6.5f, mayhemSpeedY = 3.2f, mayhemReach = 3.6f, mayhemTick = 0.18f;
    public int mayhemDamage = 16;
    [Tooltip("Sama vihu voi saada osuman tästä liikkeestä korkeintaan tämän välein (s); pomoilla pidempi.")]
    public float mayhemHitGap = 0.3f, mayhemBossRehit = 1.8f;
    [Tooltip("Pomoihin osuva vahinko on tämän osuus (eikä pomo kaadu liikkeestä).")]
    [Range(0f, 1f)] public float mayhemBossDamage = 0.4f;
    readonly System.Collections.Generic.Dictionary<Enemy, float> mayhemLastHit = new System.Collections.Generic.Dictionary<Enemy, float>();
    [Tooltip("Yksi vihu voi saada tästä liikkeestä enintään näin monta osumaa.")]
    public int mayhemMaxHitsPerFoe = 3;
    readonly System.Collections.Generic.Dictionary<Enemy, int> mayhemHitCount = new System.Collections.Generic.Dictionary<Enemy, int>();
    bool mayhemOn; float mayhemNextHit, mayhemNextGrunt, mayhemNextBang;
    Sprite[] mayhemSprites;           // Ruby: oma silmukka (tornadon pyörähdyskuvat); Rocco käyttää specialSpritesia
    const float MayhemLoopFrameTime = 0.045f;
    public bool MayhemReady => !mayhemOn && state != State.Special && mayhem >= mayhemMax - 0.01f;
    public bool MayhemActive => mayhemOn && state == State.Special;
    /// Mittarin täyttö (0–1): liikkeen aikana tyhjenee 3 sekunnissa.
    public float MayhemFraction => MayhemActive ? Mathf.Clamp01(1f - stateTime / Mathf.Max(0.1f, mayhemDuration)) : Mathf.Clamp01(mayhem / Mathf.Max(1f, mayhemMax));
    /// Pelaajan osuma vihuun täyttää mittaria.
    public void AddMayhem(float damage)
    {
        if (mayhemOn || state == State.Special) return;
        mayhem = Mathf.Min(mayhemMax, mayhem + Mathf.Max(0f, damage) * mayhemPerDamage);
    }

    void UpdateMayhem(float dt, Vector2 move)
    {
        // ohjattavissa; ilman suuntaa hakeutuu lähimmän vihun luo
        Vector2 dir = move;
        if (dir.sqrMagnitude < 0.04f)
        {
            Enemy near = null; float bestD = 14f; Vector3 me0 = transform.position;
            foreach (var e in Enemy.All)
            {
                if (e == null || e.IsDead) continue;
                float d = Mathf.Abs(e.transform.position.x - me0.x);
                if (d < bestD) { bestD = d; near = e; }
            }
            if (near != null)
            {
                Vector3 dv = near.transform.position - me0;
                dir = new Vector2(Mathf.Abs(dv.x) < 0.8f ? 0f : Mathf.Sign(dv.x), Mathf.Clamp(dv.y * 1.5f, -1f, 1f));
            }
        }
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        MoveOnGround(new Vector2(dir.x * mayhemSpeedX, dir.y * mayhemSpeedY) * dt);
        if (Mathf.Abs(dir.x) > 0.2f) facingRight = dir.x > 0f;
        if (Time.time >= mayhemNextHit) { mayhemNextHit = Time.time + mayhemTick; MayhemStrike(); }
        if (Time.time >= mayhemNextGrunt) { mayhemNextGrunt = Time.time + 0.9f; PlayGruntSpecial(); }
        if (stateTime >= mayhemDuration) { mayhemOn = false; Enter(State.Ground); }
    }

    /// Lähellä olevat vihut lentävät; laatikot, pöydät, tv:t ja muut hajoavat.
    void MayhemStrike()
    {
        Vector3 me = transform.position;
        float depth = attackDepth + 0.7f;
        bool any = false;
        foreach (var e in Enemy.All.ToArray())
        {
            if (e == null || e.IsDead || e.IsDownOrDead) continue;   // maassa makaavaan ei osu; ilmassa olevaan osuu (enintään 3 iskua / vihu / liike)
            Vector3 p = e.transform.position;
            if (Mathf.Abs(p.x - me.x) > mayhemReach || Mathf.Abs(p.y - me.y) > depth) continue;
            if (mayhemLastHit.TryGetValue(e, out float lastT) && Time.time - lastT < (e.isBoss ? mayhemBossRehit : mayhemHitGap)) continue;   // sama vihu ei jauhu uudestaan heti
            mayhemHitCount.TryGetValue(e, out int hitsSoFar);
            if (hitsSoFar >= mayhemMaxHitsPerFoe) continue;   // enintään 3 osumaa / vihu / liike
            bool boss = e.isBoss;
            if (!e.TakeHit(boss ? Mathf.Max(1, Mathf.RoundToInt(mayhemDamage * mayhemBossDamage)) : mayhemDamage, me.x, !boss)) continue;   // pomo ei kaadu
            mayhemLastHit[e] = Time.time; mayhemHitCount[e] = hitsSoFar + 1;
            any = true;
            if (!boss && !HeavyForHook(e)) e.Launch((p.x >= me.x ? 1f : -1f) * 3.2f, 14.5f);   // lentää korkealle (pysyy ulottuvilla, joten kolme osumaa ehtii ilmassa)
        }
        foreach (var c in Crate.All.ToArray())
        {
            if (c == null || !c.CanBeHit) continue;
            Vector3 p = c.transform.position;
            if (Mathf.Abs(p.x - me.x) > mayhemReach || Mathf.Abs(p.y - me.y) > depth) continue;
            if (c.breakable) c.Smash(); else c.TakeHit(mayhemDamage, me.x);
            any = true;
        }
        foreach (var o in Obstacle.All.ToArray())
        {
            if (o == null || !o.isActiveAndEnabled || !o.CanBeHit || o.smashOnly) continue;
            Vector3 np = o.NearestPoint(me);
            if (Mathf.Abs(np.x - me.x) > mayhemReach || Mathf.Abs(np.y - me.y) > depth) continue;
            o.Smash(); any = true;
        }
        foreach (var t in TvSet.All.ToArray())
        {
            if (t == null || !t.CanBeHit) continue;
            Vector3 p = t.transform.position;
            if (Mathf.Abs(p.x - me.x) > mayhemReach || Mathf.Abs(p.y - me.y) > depth) continue;
            if (t.TakeHit(me.x, true)) any = true;
        }
        foreach (var r in RingStand.All.ToArray())
        {
            if (r == null || !r.CanBeHit) continue;
            Vector3 p = r.transform.position;
            if (Mathf.Abs(p.x - me.x) > mayhemReach || Mathf.Abs(p.y - me.y) > depth) continue;
            r.Smash(); any = true;
        }
        if (!any) return;
        HitFx.OnHitQuiet();
        if (Time.time >= mayhemNextBang) { mayhemNextBang = Time.time + 0.5f; HitFx.OnHit(true); if (CameraFollow.Instance != null) CameraFollow.Shake(0.14f, 0.18f); }
    }

    /// Vihollisen isku osuu pelaajaan. attackerX = lyöjän x-sijainti.
    /// Kaatava isku (esim. pomon taklaus): pelaaja lentää taaksepäin ja kaatuu. Suojaus torjuu edestä.
    /// Kombon aikana vihun osuma vie energiaa mutta ei keskeytä ketjua (muuten sitä ei saa tehtyä loppuun väkijoukossa). Pomojen nurkkapurkaus ja suojaus ohittavat tämän.
    bool ChainArmor
    {
        get
        {
            if (!ChainArt || megaPos < 1 || GameOver) return false;
            bool ruby = AppliedCharacter == 1;
            if (ruby ? (RubyChainState || state == State.Pendulum) : MegaChainState) return true;   // ketjun isku käynnissä: aika ei ratkaise (hitaat iskut kestävät yli sekunnin)
            return state == State.Ground && (megaQueue.Count > 0 || Time.time - megaLastTime <= (ruby ? RubyPause : 1.2f));
        }
    }
    bool ChainArmorHit(int damage, float attackerX, Enemy attacker)
    {
        if (invulnTimer > 0f || !ChainArmor || (attacker != null && attacker.InterruptStrike)) return false;
        bool fromRight = attackerX > transform.position.x;
        PlayClip(hurtSounds);
        HitFx.OnHit(false);
        shakeUntil = HitFx.ShakeUntil(false);
        HitSpark.Spawn(transform.position + new Vector3(fromRight ? 0.35f : -0.35f, height + 2.2f, 0f), false, Mathf.RoundToInt(-transform.position.y * 100f) + 5);
        ApplyDamage(GameSettings.ScaleToPlayer(damage));
        return true;
    }

    public bool TakeKnockdown(int damage, float attackerX, float speed, float up, Enemy attacker = null, bool unblockable = false)
    {
        if (attacker != null && attacker.CornerBurstOn) { damage = Mathf.Min(damage, 6); speed = Mathf.Max(speed, attacker.BurstLaunchSpeed); up = Mathf.Max(up, attacker.BurstLaunchUp); unblockable = true; }   // pomon nurkkapurkaus
        if (Riding || state == State.Drink || state == State.Counter) return false;   // ryypyn ja counter-iskun aikana iskut eivät osu
        if (Ducking) return false;   // alasväistö: isku menee yli
        if (ChainArmorHit(damage, attackerX, attacker)) return true;
        // haymaker: ei voi torjua, mutta ajoitetulla kurotuksella lyövästä kädestä saa kiinni ja heitettyä
        // (vain ojennuksessa: kurotus painettava juuri ennen kuin käsi lähtee, latauksen aikana painettu menee ohi)
        if (state == State.Catch && stateTime <= (attacker != null && attacker.KnockdownHeavy ? haymakerCatchWindow : catchWindowTime) && (attackerX > transform.position.x) == facingRight
            && attacker != null && attacker.CanBeCaught && attacker.KnockdownCatchable && !GameOver)
        {
            StartCounterThrow(attacker);
            return true;
        }
        if (state == State.Block && !unblockable) return TakeHit(damage, attackerX, attacker);
        bool bellyHit = attacker != null && attacker.IsBellying;   // vatsatöytäisy lennättää aina, vaikka hero olisi kipuasennossa tai suojattu
        if ((!bellyHit && (state == State.Hurt || state == State.PieHit)) || state == State.Special || state == State.CounterThrow || state == State.Pummel || state == State.HeadCrush || state == State.SplitKick || state == State.WhipCatch) return false;
        damage = GameSettings.ScaleToPlayer(damage);   // vaikeustaso
        if (state == State.Grabbed || state == State.Thrown || state == State.Down || state == State.KipUp) return false;
        if (GameOver || (invulnTimer > 0f && !bellyHit)) return false;
        bool fromRight = attackerX > transform.position.x;
        if (state == State.Block) Enter(State.Ground);   // torjumaton isku: suoja murtuu
        DropCrate();
        Bottle.DropHeld(this);
        Chair.DropHeld(transform.position);
        Pan.DropHeld(this);
        Cue.DropHeld(transform.position);
        LifeRing.DropHeld(transform.position);
        Lid.DropHeld(transform.position);
        facingRight = fromRight;
        heldRot = 0f;
        height = Mathf.Max(height, 0.05f);
        airVel = new Vector2(fromRight ? -speed : speed, 0f);
        verticalVel = up;
        pendingDamage = damage;
        HitFx.OnHit(true);
        HitSpark.Spawn(transform.position + new Vector3(fromRight ? 0.4f : -0.4f, 2.0f, 0f), true, Mathf.RoundToInt(-transform.position.y * 100f) + 5);
        Enter(State.Thrown);
        knockedDown = true;
        return true;
    }

    /// Potkukombon takapotku (Horhe): kaataa myös kipuasennosta (ensimmäinen potku jättää heron kipuun).
    /// force = purkaus: ei voi torjua eikä väistää (alasväistö ei auta), hero lentää aina kauas ja liukuu lattiaa pitkin.
    public bool TakeKickLaunch(int damage, float attackerX, float speed, float up, Enemy attacker, bool force, float slideDist = 2.5f)
    {
        if (Riding || state == State.Drink || state == State.Counter) return false;
        if (!force && Ducking) return false;
        if (!force && state == State.Block) return TakeHit(damage, attackerX, attacker);
        if (state == State.Special || state == State.CounterThrow || state == State.Pummel || state == State.HeadCrush || state == State.SplitKick || state == State.WhipCatch) return false;
        if (state == State.Grabbed || state == State.Thrown || state == State.Down || state == State.KipUp) return false;
        if (GameOver || invulnTimer > 0f) return false;
        damage = GameSettings.ScaleToPlayer(damage);
        bool fromRight = attackerX > transform.position.x;
        if (state == State.Block) Enter(State.Ground);
        DropCrate(); Bottle.DropHeld(this); Chair.DropHeld(transform.position); Pan.DropHeld(this); Cue.DropHeld(transform.position); LifeRing.DropHeld(transform.position); Lid.DropHeld(transform.position);
        facingRight = fromRight; heldRot = 0f;
        height = Mathf.Max(height, 0.05f);
        airVel = new Vector2(fromRight ? -speed : speed, 0f);
        verticalVel = up;
        pendingDamage = damage;
        if (force) { slideOnLand = true; slideScale = Mathf.Sqrt(Mathf.Max(0.05f, slideDist)); slideVel = Vector2.zero; }
        HitFx.OnHit(true);
        HitSpark.Spawn(transform.position + new Vector3(fromRight ? 0.4f : -0.4f, 2.0f, 0f), true, Mathf.RoundToInt(-transform.position.y * 100f) + 5);
        Enter(State.Thrown);
        knockedDown = true;
        return true;
    }

    /// Alakoukku (Horhe): lennättää suoraan ylös kattoon, josta putoaa selälleen. Torjuttavissa; ajoitetulla kurotuksella
    /// nousevasta kädestä saa kiinni ja heitettyä.
    public bool TakeUppercut(int damage, float attackerX, float up, Enemy attacker)
    {
        if (Riding || state == State.Counter) return false;
        if (attacker != null && attacker.CornerBurstOn) return TakeKnockdown(damage, attackerX, attacker.BurstLaunchSpeed, attacker.BurstLaunchUp, attacker, true);   // nurkkapurkaus lennättää sivuun, ei ylös
        if (ChainArmorHit(damage, attackerX, attacker)) return true;
        if (state == State.Catch && stateTime <= catchWindowTime && (attackerX > transform.position.x) == facingRight
            && attacker != null && attacker.CanBeCaught && !GameOver)
        {
            StartCounterThrow(attacker);
            return true;
        }
        if (!TakeKnockdown(damage, attackerX, 1.2f, up, attacker)) return false;
        if (state != State.Thrown) return true;   // torjuttu
        ceilingLaunch = true;
        heldRot = 0f;
        HitFx.Freeze(0.2f);
        if (CameraFollow.Instance != null) CameraFollow.Shake(0.35f, 0.3f);
        return true;
    }
    bool ceilingLaunch;
    public bool IsAirborneThrown => state == State.Thrown;
    const float HeadHeight = 3.3f;

    /// Vapaana maassa (ei iskussa, kantamassa tai ilmassa): voi käyttää esineitä kuten moottoripyörää.
    public bool IsFloored => state == State.Down || state == State.KipUp;
    public bool IsFree => state == State.Ground && carried == null && height <= 0.05f && !GameOver;

    /// Ajaa moottoripyörää (Motorbike ohjaa liikettä ja kuvaa; iskut eivät osu).
    public bool Riding { get; set; }

    // ---------------- Rullalauta (Rocco) ----------------

    [Header("Rullalauta")]
    [Tooltip("Laudalla: 0-12 = liukuidle (edestakaisin), 13-25 = yksi vauhdinpotku (rocco_skeitti_liuku).")]
    public Sprite[] skateSprites;
    [Tooltip("Kickflip-hyppy: 0-4 kyykky, 5-7 ponnistus, 8-13 flip, 14-17 lasku (rocco_skeitti_kickflip).")]
    public Sprite[] kickflipSprites;
    [Tooltip("Laudan kuva (iskuissa lauta näkyy jalkojen alla, kun laudalla ei ole omaa kuvaa).")]
    public Sprite boardSprite;
    [Tooltip("Jarrutus: laudan takapää painetaan maahan (rocco_skeitti_jarru). Tyhjä = jarrutus toimii ilman omaa kuvaa.")]
    public Sprite[] skateBrakeSprites;
    [Tooltip("Rubyn liuku: 0-12 liukuidle, 13-25 vauhdinotto (ruby_skeitti_liuku).")]
    public Sprite[] rubySkateSprites;
    [Tooltip("Rubyn ollie-hyppy: 0-4 kyykky, 5-7 ponnistus, 8-15 ilma (8), 16-19 lasku (ruby_skeitti_ollie, 20 kuvaa).")]
    public Sprite[] rubyOllieSprites;
    [Tooltip("Rubyn jarrutus (ruby_skeitti_jarru).")]
    public Sprite[] rubyBrakeSprites;
    // hahmon omat kuvat (Rocco / Ruby)
    Sprite[] SkateArt => AppliedCharacter == 1 ? rubySkateSprites : skateSprites;
    Sprite[] FlipArt => AppliedCharacter == 1 ? rubyOllieSprites : kickflipSprites;
    Sprite[] BrakeArt => AppliedCharacter == 1 ? rubyBrakeSprites : skateBrakeSprites;
    // vakioita (ei Inspectorissa: vanhan scenen arvot eivät jää voimaan)
    const float skateSpeedX = 8.5f, skateSpeedY = 3.2f, skateAccel = 6f, skateCoast = 1.2f, skateRunMul = 1.6f;
    public float SkateSquatTime = 0.2f;
    const float SkatePushFrame = 0.05f, SkateIdleFrame = 0.09f;
    const int SkateIdleFrames = 13;
    public bool Skating { get; private set; }
    Vector2 skateVel;
    float skateClock;
    bool skatePushing, skateBraking;
    float skateBrakeClock;
    const float SkateBrakeDecel = 17f, SkateBrakeMinSpeed = 2.5f, SkateBrakeFrame = 0.07f;
    SpriteRenderer boardProp;
    float skateAttackSpeed, skateAttackUntil, skateJumpV;
    // pidempi pito = korkeampi kickflip: täysi lataus nostaa jalat vihun pään korkeudelle (n. 3,6 yks.)
    const float SkateChargeMax = 0.6f, SkateChargeBoost = 0.18f;
    const float SkateLaunchMinSpeed = 5f;
    /// Vauhti, jolla isku osuu: laudalla nykyinen vauhti, laudasta irtautuneella iskulla (tuplahyppypotku) vauhti irtautumishetkellä.
    float SkateHitSpeed => Skating ? Mathf.Abs(skateVel.x) : Time.time < skateAttackUntil ? skateAttackSpeed : 0f;

    /// Lentomatka vauhdin ja vihun painon mukaan: kevyet lentävät ruudun laitaan, raskaat vain lyhyen matkan.
    float SkateLaunchX(Enemy e, float speed)
    {
        float mass = e.bigBody || Enemy.IsHeavyweight(e) ? 0.3f : e.lightweight ? 1.2f : 0.7f;
        return Mathf.Min(26f, drunkLaunchX * (speed / skateSpeedX) * mass) * UnityEngine.Random.Range(0.92f, 1.08f);
    }
    bool CanSkate => (AppliedCharacter == 0 || AppliedCharacter == 1) && SkateArt != null && SkateArt.Length > 1 && boardSprite != null;
    bool KickflipArt => FlipArt != null && FlipArt.Length >= 18;

    /// Nousee seisovan laudan päälle poimintanapilla (vapaana maassa): hahmon kuva vaihtuu kuviin, joissa lauta on mukana.
    void TryMountBoard()
    {
        if (!CanSkate || !IsFree || Riding || Bottle.HeldBy(this) != null || Chair.Held != null || Cue.Held != null || Pan.HeldBy(this) != null || LifeRing.Held != null || Lid.Held != null) return;
        var b = LooseBoard.FindRideable(transform.position);
        if (b == null) return;
        b.Take();
        if (BoardCondition.Health <= 0f) { BoardCondition.Health = 40f; GameHUD.Popup(Loc.T("Löytölauta: huonossa kunnossa"), transform.position + new Vector3(0f, 3.2f, 0f), new Color(1f, 0.85f, 0.4f)); }
        Skating = true; skateVel = Vector2.zero; skateClock = 0f; skatePushing = false;
    }

    /// Rullalauta kuluu; palauttaa true, jos se hajosi (hahmo putoaa laudalta eikä lauta jää maahan).
    bool WearBoard(float amount)
    {
        if (!Skating) return false;
        BoardCondition.Health -= amount;
        if (BoardCondition.Health > 0f) return false;
        BoardCondition.Health = 0f;
        Skating = false; skatePushing = false; skateVel = Vector2.zero;
        if (boardProp != null) boardProp.enabled = false;
        Clues.Remove(ShopCounter.SkateboardId);   // inventaarion lauta häviää
        PlaySkateOneShot(false, 1.4f);
        if (CameraFollow.Instance != null) CameraFollow.Shake(0.25f, 0.2f);
        GameHUD.Popup(Loc.T("Lauta hajosi!"), transform.position + new Vector3(0f, 3.2f, 0f), new Color(1f, 0.5f, 0.3f));
        return true;
    }

    /// Pois laudalta: lauta jää maahan (tai jatkaa matkaa vauhdin mukana).
    void Dismount(bool hop)
    {
        if (!Skating) return;
        Skating = false; skatePushing = false;
        if (boardProp != null) boardProp.enabled = false;
        float vx = hop ? skateVel.x * 0.6f : (facingRight ? 3f : -3f);
        var b = LooseBoard.Spawn(boardSprite, transform.position, vx, null);
        b.persistent = true; b.Mute(hop ? 1.2f : 0.4f);   // ei noustavissa heti takaisin
        skateVel = Vector2.zero;
    }

    /// Inventaarion rullalauta (taukovalikon "Ota rullalauta"): lauta putoaa jalkojen eteen, siihen astutaan päälle.
    public void DropBoardInFront()
    {
        if (boardSprite == null || Skating) return;
        var b = LooseBoard.Spawn(boardSprite, transform.position + Vector3.right * (facingRight ? 1.4f : -1.4f), 0f, null);
        b.persistent = true;
    }

    /// Potkuliike ilmasta: lauta jää ajamaan omaa matkaansa maata pitkin eikä hero putoa sen päälle.
    void LaunchBoard()
    {
        if (!Skating) return;
        skateAttackSpeed = Mathf.Abs(skateVel.x); skateAttackUntil = Time.time + 1.3f;
        Skating = false; skatePushing = false;
        if (boardProp != null) boardProp.enabled = false;
        float vx = skateVel.x;
        if (Mathf.Abs(vx) < 3f) vx = (facingRight ? 1f : -1f) * 3f;
        var b = LooseBoard.Spawn(boardSprite, new Vector3(transform.position.x, transform.position.y, 0f), vx, null);
        b.persistent = true; b.Mute(2.5f);
    }

    // ---- rullalaudan äänet: vieriminen loopilla, hyppy ja alastulo risteyshäivytyksellä loopin päälle ----
    static AudioClip skateRollClip, skateJumpClip, skateLandClip;
    static bool skateSfxLoaded;
    AudioSource skateRoll, skateSfx;
    float skateRollVol;
    const float SkateRollMax = 0.55f, SkateRollFadeIn = 3.5f, SkateRollFadeOut = 8f;

    void LoadSkateSfx()
    {
        if (skateSfxLoaded) return;
        skateSfxLoaded = true;
        skateRollClip = Resources.Load<AudioClip>("Sfx/Skate/skate_rolling_loop");
        skateJumpClip = Resources.Load<AudioClip>("Sfx/Skate/skate_jump");
        skateLandClip = Resources.Load<AudioClip>("Sfx/Skate/skate_land");
    }

    AudioSource MakeSkateSource(string name, bool loop)
    {
        var go = new GameObject(name); go.transform.SetParent(transform, false);
        var a = go.AddComponent<AudioSource>();
        a.playOnAwake = false; a.loop = loop; a.spatialBlend = 0f; a.volume = 0f;
        return a;
    }

    void PlaySkateOneShot(bool jump, float vol)
    {
        LoadSkateSfx();
        var c = jump ? skateJumpClip : skateLandClip;
        if (c == null) return;
        if (skateSfx == null) skateSfx = MakeSkateSource("SkateSfx", false);
        skateSfx.pitch = 1f; skateSfx.volume = 1f;   // PlayOneShot kertoo lähteen voimakkuudella (aiemmin 0)
        skateSfx.PlayOneShotLeveled(c, vol * GameSettings.SfxVolume);
    }

    /// Vieriminen soi, kun lauta liikkuu maassa; ilmassa se häivytetään pois ja alastulon jälkeen takaisin.
    void UpdateSkateAudio()
    {
        if (!Skating && skateRollVol <= 0.001f) return;
        LoadSkateSfx();
        if (skateRollClip == null) return;
        float speed = Mathf.Abs(skateVel.x) + Mathf.Abs(skateVel.y) * 0.5f;
        bool rolling = Skating && !GameOver && !GameMenu.IsOpen && height <= 0.05f && state != State.JumpSquat && state != State.Air && speed > 0.4f;
        float target = rolling ? SkateRollMax * Mathf.Clamp01(0.25f + speed / 9f) : 0f;
        float rate = target > skateRollVol ? SkateRollFadeIn : SkateRollFadeOut;
        skateRollVol = Mathf.MoveTowards(skateRollVol, target, rate * SkateRollMax * Time.deltaTime);
        if (skateRollVol > 0.001f)
        {
            if (skateRoll == null) skateRoll = MakeSkateSource("SkateRoll", true);
            if (skateRoll.clip != skateRollClip) skateRoll.clip = skateRollClip;
            if (!skateRoll.isPlaying) skateRoll.Play();
            skateRoll.volume = skateRollVol * GameSettings.SfxVolume;
            skateRoll.pitch = 0.92f + 0.22f * Mathf.Clamp01(speed / 13f);
        }
        else if (skateRoll != null && skateRoll.isPlaying) skateRoll.Pause();
    }

    // ---- lyönnit laudalta: jab ja suora vuorotellen (kuvat sisältävät laudan) ----
    [Tooltip("Laudalta lyönnit (rocco_skeitti_lyonnit): 0-5 jab, 6-11 suora; osumakuva on 3 ja 9.")]
    public Sprite[] skatePunchSprites;
    [Tooltip("Rubyn laudalta lyönnit (ruby_skeitti_lyonnit): 0-5 jab, 6-11 suora.")]
    public Sprite[] rubySkatePunchSprites;
    Sprite[] SkatePunchArt => AppliedCharacter == 1 ? rubySkatePunchSprites : skatePunchSprites;
    bool HasSkatePunch => SkatePunchArt != null && SkatePunchArt.Length >= 12;
    static readonly float[][] SkatePunchTimes =
    {
        new[] { 0.04f, 0.04f, 0.05f, 0.10f, 0.06f, 0.06f },
        new[] { 0.06f, 0.05f, 0.05f, 0.12f, 0.07f, 0.07f },
    };
    int skatePunchIdx, skatePunchLast = 1;
    bool skatePunchHit;
    float skatePunchEndedAt = -9f;

    void StartSkatePunch()
    {
        skatePunchIdx = Time.time - skatePunchEndedAt <= 0.5f ? 1 - skatePunchLast : 0;   // jab, suora, jab...
        skatePunchHit = false; attackHit = false;
        PlayGrunt();
        Enter(State.SkatePunch);
    }

    float SkatePunchHitAt()
    {
        var t = SkatePunchTimes[skatePunchIdx];
        return t[0] + t[1] + t[2];
    }

    void UpdateSkatePunch(float dt)
    {
        var t = SkatePunchTimes[skatePunchIdx];
        // vauhti jatkuu iskun aikana ja hiipuu hitaasti
        MoveOnGround(skateVel * dt);
        skateVel.x = Mathf.MoveTowards(skateVel.x, 0f, skateCoast * dt);
        skateVel.y = Mathf.MoveTowards(skateVel.y, 0f, skateCoast * 2f * dt);
        float hitAt = SkatePunchHitAt();
        if (!skatePunchHit && stateTime >= hitAt)
        {
            skatePunchHit = true;
            var ch = punchCombo != null && punchCombo.Length > skatePunchIdx ? punchCombo[skatePunchIdx] : null;
            int dmg = ch != null ? ch.damage : (skatePunchIdx == 0 ? 6 : 8);
            float reach = ch != null ? Mathf.Max(ch.reach, 1.8f) : 1.9f;
            attackHit = AttackEnemies(reach, dmg, false, 2.4f);
            if (attackHit) HitFx.OnHit(false);
        }
        float total = 0f;
        foreach (var x in t) total += x;
        // uusi painallus osuman jälkeen: seuraava isku heti
        if (skatePunchHit && stateTime >= hitAt + 0.1f && lastPunchPressTime >= hitAt - 0.05f + (Time.time - stateTime))
        {
            skatePunchLast = skatePunchIdx; skatePunchEndedAt = Time.time;
            StartSkatePunch();
            return;
        }
        if (stateTime >= total) { skatePunchLast = skatePunchIdx; skatePunchEndedAt = Time.time; Enter(State.Ground); }
    }

    Sprite SkatePunchSprite()
    {
        var art = SkatePunchArt;
        if (art == null || art.Length < 12) return null;
        var t = SkatePunchTimes[skatePunchIdx];
        float tt = stateTime;
        for (int i = 0; i < t.Length; i++)
        {
            if (tt < t[i]) return art[skatePunchIdx * 6 + i];
            tt -= t[i];
        }
        return art[skatePunchIdx * 6 + 5];
    }

    void SkateOnEnter(State s)
    {
        if (Skating)
        {
            if (s == State.Air && state == State.JumpSquat) PlaySkateOneShot(true, 1f);   // hyppy: ääni loopin päälle
            else if (s == State.Landing && state == State.Air) PlaySkateOneShot(false, 1f);   // alastulo
        }
        if (!Skating) return;
        switch (s)
        {
            case State.Ground: case State.JumpSquat: case State.Air: case State.Landing: case State.Punch: case State.Kick: case State.Recovery:
            case State.Hurt: case State.SideKick: case State.HiKick: case State.Push: case State.Block: case State.Catch: case State.KneeStrike:
            case State.KneeDash: case State.DropKick: case State.SoloKick: case State.BigHook: case State.Special: case State.SkatePunch:
                if (s != State.SkatePunch && s != State.Ground && s != State.JumpSquat && s != State.Air && s != State.Landing) skateVel *= 0.25f;
                return;
            default: if (!WearBoard(12f)) Dismount(false); return;   // kaatuminen laudalta: lauta kuluu (tai hajoaa)
        }
    }

    void SkateMove(Vector2 move, float dt)
    {
        move = DrunkSway(move);
        moving = move.sqrMagnitude > 0.01f;
        running = moving && RunHeld() && Mathf.Abs(move.x) > 0.1f;   // laudalla juoksunappi toimii ilman staminaa
        float k = running ? skateRunMul : 0.5f;   // juoksunappi = potkut (vauhti); ilman sitä vain hiljainen liuku
        Vector2 target = moving ? new Vector2(move.x * skateSpeedX * k, move.y * skateSpeedY * (running ? 1f : 0.7f)) : Vector2.zero;
        // jarrutus: vastakkainen suunta kovassa vauhdissa painaa laudan takapään maahan (ei käännytä ennen kuin vauhti on hiipunut)
        bool wasBraking = skateBraking;
        skateBraking = moving && Mathf.Abs(skateVel.x) > SkateBrakeMinSpeed && Mathf.Abs(move.x) > 0.3f && Mathf.Sign(move.x) != Mathf.Sign(skateVel.x);
        if (skateBraking) { skateBrakeClock += dt; skateVel.x = Mathf.MoveTowards(skateVel.x, 0f, SkateBrakeDecel * dt); facingRight = skateVel.x > 0f; move.x = 0f; target.x = 0f; }
        else skateBrakeClock = 0f;
        // jarrutuksen jälkeen vauhti käännetään heti uuteen suuntaan (ei polkemista paikallaan)
        if (wasBraking && !skateBraking && running && Mathf.Abs(move.x) > 0.3f) skateVel.x = Mathf.Sign(move.x) * skateSpeedX * 0.35f;
        if (!skateBraking && Mathf.Abs(move.x) > 0.1f) { bool nf = move.x > 0; if (nf != facingRight) lastTurnTime = Time.time; facingRight = nf; }
        // vauhti kasvaa potkuilla ja rullaa pitkälle: ylinopeutta (juoksunappi vapautettu) hidastetaan vain vierimisvastuksella
        bool reversing = moving && Mathf.Abs(move.x) > 0.3f && Mathf.Abs(skateVel.x) > 0.05f && Mathf.Sign(skateVel.x) != Mathf.Sign(move.x);
        float ax = (moving && !(Mathf.Abs(skateVel.x) > Mathf.Abs(target.x) && Mathf.Sign(skateVel.x) == Mathf.Sign(move.x)) ? (reversing ? skateAccel * 3f : skateAccel) : skateCoast) * dt;
        skateVel.x = Mathf.MoveTowards(skateVel.x, target.x, ax);
        skateVel.y = Mathf.MoveTowards(skateVel.y, target.y, (moving ? skateAccel : skateCoast * 2f) * dt);
        lastGroundVel = skateVel;
        Vector3 before = transform.position;
        MoveOnGround(skateVel * dt);
        Vector3 d = transform.position - before;
        if (Mathf.Abs(d.x) < Mathf.Abs(skateVel.x * dt) * 0.3f) skateVel.x *= 0.5f;   // seinä/este: vauhti hiipuu
        if (Mathf.Abs(d.y) < Mathf.Abs(skateVel.y * dt) * 0.3f) skateVel.y = 0f;
        bool wasPushing = skatePushing;
        skatePushing = running && !skateBraking;
        if (skatePushing) skateClock += dt; else skateClock = 0f;
        if (skatePushing && !wasPushing) skateVel.x += (facingRight ? 1f : -1f) * skateSpeedX * 0.3f;   // ensimmäinen potku antaa pienen sysäyksen
    }

    /// Kuva, jossa lauta on mukana (null = tavallinen hahmokuva + lauta jalkojen alla).
    Sprite SkateSprite()
    {
        if (!Skating || !CanSkate) return null;
        switch (state)
        {
            case State.Ground:
            {
                if (skateBraking && BrakeArt != null && BrakeArt.Length > 0)
                    return BrakeArt[Mathf.Min(BrakeArt.Length - 1, (int)(skateBrakeClock / SkateBrakeFrame))];
                if (skatePushing && SkateArt.Length > SkateIdleFrames) return SkateArt[SkateIdleFrames + (int)(skateClock / SkatePushFrame) % (SkateArt.Length - SkateIdleFrames)];
                int n = Mathf.Min(SkateIdleFrames, SkateArt.Length), period = 2 * n - 2, i = (int)(animClock / SkateIdleFrame) % period;
                return SkateArt[i < n ? i : period - i];
            }
            case State.JumpSquat:
                if (!KickflipArt || scissorJump) return null;
                return FlipArt[Mathf.Clamp((int)(stateTime / SkateSquatTime * 5f), 0, 4)];
            case State.Air:
            {
                if (!KickflipArt || jumpKick || scissor) return null;
                float u = Mathf.Clamp01(stateTime / (2f * Mathf.Max(skateJumpV, jumpVelocity) / G));
                int airN = FlipArt.Length - 12;   // ilmakuvien määrä (Rocco 6, Ruby 8); 0-4 kyykky, 5-7 ponnistus, lopussa 4 laskua
                return FlipArt[u < 0.1f ? 5 + Mathf.Min(2, (int)(u * 30f)) : 8 + Mathf.Min(airN - 1, (int)((u - 0.1f) / 0.8f * airN))];
            }
            case State.SkatePunch:
                return SkatePunchSprite();
            case State.Landing:
                if (!KickflipArt || landedFromScissor) return null;
                return FlipArt[FlipArt.Length - 4 + Mathf.Clamp((int)(stateTime / landingTime * 4f), 0, 3)];
        }
        return null;
    }

    void UpdateBoardProp(int order)
    {
        bool show = Skating && CanSkate && SkateSprite() == null;
        if (boardProp == null)
        {
            if (!show) return;
            var go = new GameObject("LautaKuva"); go.transform.SetParent(transform, false);
            boardProp = go.AddComponent<SpriteRenderer>();
        }
        boardProp.enabled = show;
        if (!show) return;
        float ds = Area.DepthScale(transform.position.y);
        boardProp.sprite = boardSprite;
        boardProp.flipX = !facingRight;
        boardProp.transform.localScale = new Vector3(bodyBaseScale.x * ds, bodyBaseScale.y * ds, 1f);
        float ppu = boardSprite.pixelsPerUnit;
        boardProp.transform.localPosition = new Vector3(0f, groundHeight + height - footOffset * ds + boardSprite.pivot.y / ppu * ds, 0f);
        boardProp.sortingOrder = order - 1;
    }

    bool burstLaunching;
    public bool TakeHit(int damage, float attackerX, Enemy attacker = null, bool comboFollow = false)
    {
        // pomon nurkkapurkaus: isku lennättää heron kauas toiseen laitaan, vahinko vähäistä
        if (attacker != null && attacker.CornerBurstOn && !burstLaunching && !Riding)
        {
            burstLaunching = true;
            bool launched = TakeKnockdown(damage, attackerX, attacker.BurstLaunchSpeed, attacker.BurstLaunchUp, attacker, true);
            burstLaunching = false;
            if (launched) return true;
        }
        if (Riding || state == State.Drink || state == State.Counter) return false;
        if (Ducking) return false;   // alasväistö: isku menee yli
        if (PieWar.Active && !PieWar.PieDamage) return false;   // piirakkasodassa vain piirakka osuu
        if (ChainArmorHit(damage, attackerX, attacker)) return true;
        damage = GameSettings.ScaleToPlayer(damage);   // vaikeustaso
        if (state != State.Block && !(PieWar.Active && Bottle.HeldBy(this) != null && Bottle.HeldBy(this).pie)) Bottle.DropHeld(this);   // piirakkasodassa osuma ei pudota piirakkaa kädestä
        if (state != State.Block && Chair.Held != null) Chair.DropHeld(transform.position);
        if (state != State.Block) Pan.DropHeld(this);
        if (state != State.Block && Cue.Held != null) Cue.DropHeld(transform.position);
        if (state != State.Block && LifeRing.Held != null) LifeRing.DropHeld(transform.position);
        if (state != State.Block && Lid.Held != null) Lid.DropHeld(transform.position);
        if (takingStand != null) { takingStand.EndTake(); takingStand = null; }
        if (state == State.Hurt && (comboFollow || dazeLen > 0f)) { dazeLen = 0f; } // kombon jatkoisku (jab -> suora) osuu vielä osumatilassa
        else if (state == State.Hurt || state == State.PieHit || state == State.Special || state == State.CounterThrow || state == State.Pummel || state == State.HeadCrush || state == State.SplitKick || state == State.WhipCatch) return false;   // pyörähdyksen ja heiton aikana ei voi lyödä
        if (state == State.Grabbed || state == State.Thrown || state == State.Down || state == State.KipUp) return false;
        if (GameOver || invulnTimer > 0f) return false;
        bool fromRight = attackerX > transform.position.x;
        // ajoitettu kurotus: napataan lyövästä kädestä kiinni ja heitetään
        if (state == State.Catch && stateTime <= catchWindowTime && fromRight == facingRight
            && attacker != null && attacker.CanBeCaught)
        {
            StartCounterThrow(attacker);
            return true;
        }
        // suojaus torjuu edestä tulevat iskut (ei selän takaa)
        if (state == State.Block && !blockReleasing && fromRight == facingRight)
        {
            hurtVel = new Vector2(fromRight ? -blockPushback : blockPushback, 0f);
            blockStun = blockStunTime;
            stateTime = Mathf.Max(stateTime, blockRaiseTime);   // kädet heti ylös
            HitFx.OnHit(false);
            shakeUntil = HitFx.ShakeUntil(false);
            HitSpark.Spawn(transform.position + new Vector3((fromRight ? 0.5f : -0.5f), 2.3f, 0f), false,
                           Mathf.RoundToInt(-transform.position.y * 100f) + 5, true);
            int chip = Mathf.RoundToInt(damage * blockDamageFactor);
            if (chip > 0) ApplyDamage(chip);
            return true;
        }
        DropCrate();
        facingRight = fromRight;                    // käänny lyöjää kohti
        hurtVel = new Vector2(fromRight ? -2.5f : 2.5f, 0f);
        if (height > 0f) verticalVel = Mathf.Min(verticalVel, 0f);
        Enter(State.Hurt);
        PlayClip(hurtSounds);
        HitFx.OnHit(false);
        shakeUntil = HitFx.ShakeUntil(false);
        HitSpark.Spawn(transform.position + new Vector3((fromRight ? 0.35f : -0.35f), height + 2.2f, 0f), false,
                       Mathf.RoundToInt(-transform.position.y * 100f) + 5);
        ApplyDamage(damage);
        return true;
    }

    void PlayClip(AudioClip[] clips)
    {
        if (audioSource == null || clips == null || clips.Length == 0) return;
        var c = clips[UnityEngine.Random.Range(0, clips.Length)];
        if (c == null) return;
        audioSource.pitch = 1f + UnityEngine.Random.Range(-0.05f, 0.05f);
        audioSource.PlayOneShotLeveled(c, 0.9f * VoiceVolume);
    }

    bool HasPush => pushSprites != null && pushSprites.Length > 0;
    bool HasBlock => blockSprites != null && blockSprites.Length >= 5;
    float PushTotalTime => pushFrameTime * (pushSprites.Length - 1) + pushImpactHold;

    bool HasCarryWalk => carryWalkSprites != null && carryWalkSprites.Length > 0;
    bool HasCarrySprites => carrySprites != null && carrySprites.Length >= 6;
    // ---------------- Ruoskasta kiinni (Rusty) ----------------
    [Header("Ruoskan kiinniotto (Rocco): ajoitettu kurotus nappaa Rustyn ruoskasta ja nykäisee kumoon")]
    [Tooltip("ruoskan_kiinniotto.png: 0 kurotus, 1 nyrkki ojossa, 2 ote, 3–5 veto.")]
    public Sprite[] whipCatchSprites;
    [Tooltip("sankaritar_ruoskan_kiinniotto.png: Rubyn kuvat samassa järjestyksessä.")]
    public Sprite[] rubyWhipCatchSprites;
    Sprite[] WhipArt => AppliedCharacter == 1 ? rubyWhipCatchSprites : whipCatchSprites;
    // ---------------- Piirakka naamaan ----------------
    [Header("Piirakka naamaan: vihun heittämä piirakka katoaa osumahetkellä ja tämä sarja soi")]
    [Tooltip("rocco_piirakka.png: 0 osuu naamaan, 1 roiskuu, 2 valuu. Tyhjä = piirakka läsähtää omilla kuvillaan.")]
    public Sprite[] pieHitSprites;
    [Tooltip("Rubyn kuvat samassa järjestyksessä (jos puuttuu, piirakka läsähtää omilla kuvillaan).")]
    public Sprite[] rubyPieHitSprites;
    Sprite[] PieArt => AppliedCharacter == 1 ? rubyPieHitSprites : pieHitSprites;
    public bool HasPieArt => PieArt != null && PieArt.Length >= 3;
    static readonly float[] PieHitTimes = { 0.12f, 0.16f, 0.4f };

    /// Heitetty piirakka osuu. 0 = ei osunut, 1 = osui ja piirakka-animaatio alkoi (piirakka häviää), 2 = osui ilman animaatiota (torjuttu).
    public void WarHeal() { health = maxHealth; }

    public int PieHit(int damage, float attackerX, Enemy attacker = null)
    {
        if (!HasPieArt) return 0;
        PieWar.PieDamage = true;
        bool hit = TakeHit(damage, attackerX, attacker);
        PieWar.PieDamage = false;
        if (!hit) return 0;
        PieWar.OnHeroHit(this);
        if (PieWar.Active) invulnTimer = Mathf.Max(invulnTimer, 0.45f);   // sodassa ei jatkuvaa pyörittelyä: ehtii poimia piirakan
        if (state != State.Hurt) return 2;
        Enter(State.PieHit);
        return 1;
    }

    Sprite PieFrame()
    {
        float t = stateTime;
        for (int i = 0; i < PieHitTimes.Length - 1; i++) { if (t < PieHitTimes[i]) return PieArt[i]; t -= PieHitTimes[i]; }
        return PieArt[PieHitTimes.Length - 1];
    }

    static readonly float[] WhipCatchTimes = { 0.04f, 0.04f, 0.04f, 0.05f, 0.05f, 0.2f };
    const float WhipCatchTotal = 0.3f, WhipCatchSlideFrom = 0.08f, WhipCatchSlideTo = 0.2f, WhipCatchSlide = 4f;   // nopea nykäisy, hero vapaa heti   // lyhyt: ehtii lyödä vihua, kun se lentää päin
    bool HasWhipArt => WhipArt != null && WhipArt.Length >= 6;

    /// Ruoskaa heiluttava vihu iskee: jos hero on kurottanut (Catch) sen suuntaan ajoissa, ruoskasta napataan kiinni.
    public bool TryCatchWhip(Enemy attacker)
    {
        if (Riding || GameOver || state != State.Catch || stateTime > catchWindowTime) return false;
        if ((attacker.transform.position.x > transform.position.x) != facingRight) return false;
        Enter(State.WhipCatch);
        PlayGrunt();
        HitFx.OnHit(false);
        return true;
    }

    /// Joku ruoskii heroa kohti (edessä): kurotus tehdään täysimittaisena jo kaukaa.
    bool WhipIncoming()
    {
        Vector3 me = transform.position; float d = facingRight ? 1f : -1f;
        foreach (var e in Enemy.All)
        {
            if (e == null || e.IsDead || !e.isActiveAndEnabled || !e.IsWhipping) continue;
            Vector3 p = e.transform.position;
            if ((p.x - me.x) * d > 0f && Mathf.Abs(p.y - me.y) <= attackDepth + 0.4f) return true;
        }
        return false;
    }

    int WhipCatchFrame()
    {
        float t = stateTime;
        for (int i = 0; i < WhipCatchTimes.Length - 1; i++) { if (t < WhipCatchTimes[i]) return i; t -= WhipCatchTimes[i]; }
        return WhipCatchTimes.Length - 1;
    }

    bool HasCounterThrow => counterThrowSprites != null && counterThrowSprites.Length >= 7;
    bool HasMonkeyFlip => monkeyFlipSprites != null && monkeyFlipSprites.Length >= 8;

    // Heiton kuvat järjestyksessä (heitto.png) ja vihollisen kehon keskikohta kussakin:
    // (eteenpäin pelaajasta, korkeus maasta, kierto astetta)
    static readonly int[] CounterFrames = { 1, 3, 4, 5, 6 };
    static readonly Vector3[] CounterKeys =
    {
        new Vector3( 0.95f, 1.50f,   0f),   // ote ranteesta
        new Vector3( 0.60f, 1.65f,  15f),   // veto lähelle
        new Vector3( 0.25f, 2.30f,  70f),   // selkään
        new Vector3(-0.20f, 2.80f, 130f),   // olan yli
        new Vector3(-1.00f, 2.00f, 175f),   // irti, selän taakse
    };

    // Kuperkeikkaheitto (kuperkeikka.png): kuvat 0–7, irti kuvan 5 alussa
    static readonly int[] FlipFrames = { 0, 1, 2, 3, 4, 5, 6, 7 };
    static readonly Vector3[] FlipKeys =
    {
        new Vector3( 1.00f, 1.50f,   0f),   // ote
        new Vector3( 0.85f, 1.45f,  10f),   // kyykky, veto
        new Vector3( 0.60f, 1.35f,  30f),   // istahdus, vastus kallistuu
        new Vector3( 0.35f, 1.30f,  55f),   // selälleen, vastus kaatuu päälle
        new Vector3( 0.10f, 1.60f,  95f),   // jalat vatsassa, vastus vaakatasossa
        new Vector3(-0.70f, 2.40f, 150f),   // potku pään yli, irti
    };

    // Sama heitto, kun vastuksella on omat kuvat (Kovis): kuvat hoitavat asennon, kiertoa vain potkussa.
    // Vastuksen kuva kussakin avainkohdassa: 0 ote, 1 veto, 2 nostettuna jaloille.
    static readonly Vector3[] FlipKeysArt =
    {
        new Vector3( 1.00f, 1.50f,   0f),
        new Vector3( 0.85f, 1.50f,   0f),
        new Vector3( 0.60f, 1.50f,   0f),
        new Vector3( 0.35f, 1.80f,   0f),
        new Vector3( 0.10f, 2.10f,  30f),
        new Vector3(-0.60f, 2.60f, 110f),
    };
    static readonly int[] FlipPosesArt = { 0, 1, 1, 2, 2, 2 };
    // Niskalenkki, kun vastuksella on omat kuvat (Punkkari): 1 ote, 2 veto, 3 askel, 4 olan yli, 5 ylösalaisin
    static readonly Vector3[] CounterKeysArt =
    {
        new Vector3( 0.95f, 1.50f,   0f),
        new Vector3( 0.60f, 1.50f,   0f),
        new Vector3( 0.30f, 2.20f,  10f),   // jalat irti maasta
        new Vector3(-0.20f, 3.40f,   5f),   // korkealla olan yli
        new Vector3(-1.00f, 2.70f,  10f),
    };
    static readonly int[] CounterPosesArt = { 1, 2, 3, 4, 5 };
    bool heldArt;        // vastus käyttää omia heittokuviaan

    int[] CurFrames => monkeyFlip ? FlipFrames : counterFramesOverride ?? CounterFrames;
    Vector3[] CurKeys => headKeys != null ? headKeys : monkeyFlip ? (heldArt ? FlipKeysArt : FlipKeys)
                       : heldArt ? counterKeysArtOverride ?? CounterKeysArt : counterKeysOverride ?? CounterKeys;
    int[] CurPoses => monkeyFlip ? FlipPosesArt : counterPosesOverride ?? CounterPosesArt;
    Sprite[] CurThrowSprites => monkeyFlip ? monkeyFlipSprites : counterThrowSprites;
    float CurThrowFrameTime => Mathf.Max(monkeyFlip ? monkeyFlipFrameTime : counterThrowFrameTime, 0.01f);

    // ---------------- Laatikko ----------------

    /// Ehjä laatikko edessä nostoetäisyydellä.
    Crate NearbyCrate()
    {
        Vector3 me = transform.position;
        Crate best = null; float bestD = float.MaxValue;
        foreach (var c in Crate.All)
        {
            if (c == null || !c.CanPickUp || ArcadeMachine.LiftBlocked(c)) continue;
            Vector3 p = c.transform.position;
            float dx = p.x - me.x;
            float edge = c.body != null ? Mathf.Max(0f, c.body.bounds.extents.x - 0.9f) : 0f;   // leveä esine (levytanko): mitataan reunasta, ei keskikohdasta
            bool front = facingRight ? dx >= -0.4f - edge && dx <= 1.5f + edge : dx <= 0.4f + edge && dx >= -1.5f - edge;
            if (!front || Mathf.Abs(p.y - me.y) > (edge > 0f ? 1.1f : 0.45f)) continue;
            if (Mathf.Abs(dx) < bestD) { bestD = Mathf.Abs(dx); best = c; }
        }
        return best;
    }

    /// Jerrygallonan lyhyt painallus (tulitikut taskussa): nosta lähin esine, jos hero on edelleen valmis nostamaan.
    public bool TryLiftNearby()
    {
        if (state != State.Ground || carried != null || Scripted || GameOver || Bottle.HeldBy(this) != null) return false;
        Crate c = NearbyCrate();
        if (c == null) return false;
        StartLift(c);
        return true;
    }

    void StartLift(Crate c)
    {
        carried = c;
        c.PickUp();
        Enter(State.Lift);
    }

    /// Pitää laatikkoa: dx vaakasuunnassa pelaajasta, korkeus pelaajan jaloista.
    void HoldCrate(float dx, float lift)
    {
        Vector3 me = transform.position;
        if (carried == null)
        {
            // telkkari kannetaan samalla tavalla pään päällä
            if (TvSet.Held != null) TvSet.Held.SetCarried(new Vector3(me.x + dx, me.y - 0.01f, 0f), height + lift - 0.25f, Mathf.RoundToInt(-me.y * 100f) + 1);
            return;
        }
        carried.SetCarried(new Vector3(me.x + dx, me.y - 0.01f, 0f), height + lift - carried.carryLower * Mathf.Clamp01(lift / carryHeight)
                           + (carried.carryUpsideDown ? upsideDownTableLift * Mathf.Clamp01(lift / carryHeight) : 0f),
                           Mathf.RoundToInt(-me.y * 100f) + (carried.carryLower > 0f ? -1 : 1));   // pöytä heron taakse: jalat pään takana, kädet kannen alla
    }

    /// Laatikko putoaa käsistä (osuma, tarttuminen, ovi).
    void DropCrate()
    {
        TvSet.DropHeld();
        if (carried != null) carried.Drop();
        carried = null;
    }

    void StartCounterThrow(Enemy e)
    {
        heldEnemy = e;
        counterReleased = false;
        monkeyFlip = (e.bigBody || (e.HasFlipArt && !e.HasHeadlockArt)) && HasMonkeyFlip;   // isot vastukset (ja ne, joilla on oma kuperkeikkasarja mutta ei niskalenkkikuvia, esim. Rusty) kuperkeikalla, muut niskalenkillä
        kneeMode = !monkeyFlip && HasKnee && e.HasKneeArt;   // Skettari: polvi päähän
        kneeHit = false; kneeHit2 = false;
        heldArt = e.HasArtFor(monkeyFlip);
        headKeys = !monkeyFlip && !kneeMode && counterHeadTargets != null ? HeadKeys(e) : null;
        // vihu liukuu otekohtaan omasta paikastaan (ei hyppää), eikä otteessa ole osumapysäytystä
        grabStartOffset = (e.transform.position.x - transform.position.x) * (facingRight ? 1f : -1f);
        grabStartDepth = e.transform.position.y - transform.position.y;
        e.BeginHeldByPlayer(transform.position.x, monkeyFlip, kneeMode);
        PlayGrunt();
        Enter(State.CounterThrow);
        UpdateCounterThrow();
    }

    /// Laskee avaimet niin, että vihun pää osuu kohteeseen: kallistus valitaan niin, että jalat jäävät lähelle lattiaa.
    /// Avain: x = vihun keskikohta eteen, y = korkeus + 1.5, z = kierto (vihu kiertyy pää edellä heroa kohti).
    Vector3[] HeadKeys(Enemy e)
    {
        Vector3[] baseKeys = heldArt ? counterKeysArtOverride ?? CounterKeysArt : counterKeysOverride ?? CounterKeys;
        var keys = (Vector3[])baseKeys.Clone();
        Vector2 head = e.HeldHeadPoint(heldArt);
        Vector2 r = new Vector2(-head.x, head.y - 1.5f);   // pää kiertopisteestä (vihu katsoo heroon päin)
        for (int i = 0; i < counterHeadTargets.Length && i < keys.Length; i++)
        {
            Vector2 g = counterHeadTargets[i];
            if (g.y <= 0f) continue;   // ei kohdetta: taulukon avain
            float best = float.MaxValue; Vector3 key = keys[i];
            for (int a = -35; a <= 75; a++)
            {
                float t = a * Mathf.Deg2Rad, c = Mathf.Cos(t), s = Mathf.Sin(t);
                Vector2 rr = new Vector2(r.x * c - r.y * s, r.x * s + r.y * c);
                float lift = g.y - 1.5f - rr.y;          // vihun korkeus (jalat ilman kiertoa)
                float feet = lift + 1.5f - 1.5f * c;     // jalkojen korkeus kierron jälkeen
                if (feet < -0.03f) continue;
                float score = feet + 0.003f * Mathf.Abs(a);
                if (score < best) { best = score; key = new Vector3(g.x - rr.x, g.y - rr.y, a); }
            }
            keys[i] = key;
        }
        return keys;
    }

    // Avainvälien kestot (× kuvan aika): nosto rauhallisesti, heitto lyhyt. Kaksi viimeistä väliä kiihtyvät (ease-in).
    static readonly float[] CounterSegs = { 1.3f, 1.3f, 1.0f, 0.55f };
    static readonly float[] FlipSegs = { 1.2f, 1.2f, 1.1f, 0.9f, 0.5f };
    float[] CurSegs => monkeyFlip ? FlipSegs : counterSegsOverride ?? CounterSegs;
    float ThrowReleaseTime { get { float s = 0f; foreach (var d in CurSegs) s += d; return s * CurThrowFrameTime; } }

    /// Heiton eteneminen avainasentoina (0 … avaimia-1) hetkellä t, irrotuksen jälkeen kuvat jatkuvat tasaisesti.
    float ThrowKeyAt(float t)
    {
        float ft = CurThrowFrameTime;
        float[] segs = CurSegs;
        for (int i = 0; i < segs.Length; i++)
        {
            float d = segs[i] * ft;
            if (t < d)
            {
                float f = t / d;
                if (i >= segs.Length - 2) f *= f;   // heittovaihe kiihtyy loppua kohti
                return i + f;
            }
            t -= d;
        }
        return segs.Length + t / ft;   // irrotuksen jälkeen: loput kuvat tasaisesti
    }

    void UpdateKnee()
    {
        int step = (int)(stateTime / Mathf.Max(kneeFrameTime, 0.01f));
        float dir = facingRight ? 1f : -1f;
        Vector3 me = transform.position;
        if (!counterReleased && heldEnemy != null)
        {
            // vihu liukuu otekohtaan ja vedetään polvea vasten
            float blend = Mathf.Clamp01(stateTime / kneeFrameTime);
            float off = Mathf.Lerp(grabStartOffset, kneeHoldOffset * (step >= 1 ? 0.85f : 1f), blend * blend * (3f - 2f * blend));
            heldEnemy.SetHeldByPlayer(new Vector3(me.x + dir * off, me.y - 0.02f + grabStartDepth * (1f - blend), 0f), 0f, 0f, KneeEnemy[Mathf.Min(step, KneeEnemy.Length - 1)]);
            bool hitNow = (!kneeHit && step >= KneeHit1) || (kneeHit && !kneeHit2 && step >= KneeHit2);
            if (hitNow)
            {
                if (step >= KneeHit2) kneeHit2 = true; else kneeHit = true;
                HitFx.OnHit(true);
                PlayGrunt();
                if (CameraFollow.Instance != null) CameraFollow.Shake(0.15f, 0.18f);
                HitSpark.Spawn(new Vector3(me.x + dir * kneeHoldOffset * 0.8f, me.y + 1.5f, 0f), true, Mathf.RoundToInt(-me.y * 100f) + 5);
            }
            if (step >= KneeRelease)
            {
                counterReleased = true;
                heldEnemy.ReleaseThrow(dir * kneeFlySpeed, kneeFlyUp, kneeDamage + 8);   // kaksi polvea: lentää selälleen poispäin
                heldEnemy = null;
            }
        }
        if (step >= KneeHero.Length) Enter(State.Ground);
    }

    void UpdateCounterThrow()
    {
        if (kneeMode) { UpdateKnee(); return; }
        float ft = CurThrowFrameTime;
        Vector3[] keys = CurKeys;
        float releaseAt = ThrowReleaseTime;
        float dir = facingRight ? 1f : -1f;
        if (!counterReleased && heldEnemy != null)
        {
            float k = Mathf.Clamp(ThrowKeyAt(stateTime), 0f, keys.Length - 1);
            int i = Mathf.Min((int)k, keys.Length - 2);
            // pehmeä kaari avainkohtien läpi (ei kulmikkaita suoria pätkiä), kierto tasaisesti
            // sama avain kahdesti = pito: ei liikettä (käyrä heiluisi muuten naapureiden suuntaan)
            bool hold = keys[i] == keys[i + 1];
            Vector3 v = hold ? keys[i] : CatmullRom(keys[Mathf.Max(i - 1, 0)], keys[i], keys[i + 1], keys[Mathf.Min(i + 2, keys.Length - 1)], k - i);
            v.z = Mathf.Lerp(keys[i].z, keys[i + 1].z, k - i);
            // ensimmäisen välin aikana vihu liukuu omasta paikastaan otekohtaan
            float blend = Mathf.Clamp01(k);
            blend = blend * blend * (3f - 2f * blend);
            v.x = Mathf.Lerp(grabStartOffset, v.x, blend);
            Vector3 me = transform.position;
            me.y += grabStartDepth * (1f - blend);
            int[] poses = CurPoses;
            int pose = heldArt ? poses[Mathf.Min((int)k, poses.Length - 1)] : -1;
            heldEnemy.SetHeldByPlayer(new Vector3(me.x + dir * v.x, me.y - 0.02f, 0f), v.y - 1.5f, dir * v.z, pose);
            if (stateTime >= releaseAt)
            {
                counterReleased = true;
                float rf = monkeyFlip ? monkeyFlipRangeScale : neckThrowRangeScale;   // heiton kantama: kuperkeikka lyhyemmäksi ja korkeammaksi, niskalenkki hillitymmäksi
                if (monkeyFlip) heldEnemy.ReleaseThrow(-dir * monkeyFlipSpeed * rf, monkeyFlipUp * monkeyFlipHeightScale, monkeyFlipDamage);
                else heldEnemy.ReleaseThrow(-dir * counterThrowSpeed * rf, counterThrowUp, counterThrowDamage);
                heldEnemy.HardThrow(throwFlightAccel * rf, throwFlightMaxSpeed * rf, throwLandSlideSpeed * rf, throwLandSlideDecel, throwReleaseBurst * rf);   // kiihtyy lennossa, tömähtää ja liukuu
                heldEnemy = null;
            }
        }
        if (monkeyFlip)
        {
            // kuvat loppuun, hetki makuulla ja kip-upilla ylös (kuvat jatkuvat samasta asennosta)
            if (stateTime >= releaseAt + ft * (FlipFrames.Length - 1 - FlipSegs.Length) + monkeyFlipEndHold)
            {
                if (kipUpSprites != null && kipUpSprites.Length > 0) { kipUpAfterOwnThrow = true; Enter(State.KipUp); }
                else Enter(State.Ground);
            }
            return;
        }
        // niskalenkki: hero liukuu heiton voimasta eteenpäin (loivenee loppua kohti)
        if (counterThrowSlide > 0f)
        {
            float slideTime = releaseAt + counterThrowEndHold * 0.5f;
            float a0 = Mathf.Clamp01((stateTime - heroDt) / slideTime), a1 = Mathf.Clamp01(stateTime / slideTime);
            float e0 = 1f - (1f - a0) * (1f - a0), e1 = 1f - (1f - a1) * (1f - a1);
            MoveOnGround(new Vector2(dir * counterThrowSlide * (e1 - e0), 0f));
        }
        if (stateTime >= releaseAt + counterThrowEndHold)
        {
            if (counterThrowTurns) facingRight = !facingRight;   // heiton jälkeen katsotaan heittosuuntaan
            Enter(State.Ground);
        }
    }

    float grabStartOffset, grabStartDepth;
    bool comboThrowQueued;

    /// Kombon heiton kohde: lähin juuri lyöty vihu, joka horjuu osumasta edessä.
    Enemy ComboGrabTarget()
    {
        Enemy best = null; float bd = float.MaxValue;
        foreach (var e in lastHitEnemies)
        {
            if (e == null || !e.ComboGrabbable) continue;
            float dx = e.transform.position.x - transform.position.x;
            if ((dx > 0f) != facingRight || Mathf.Abs(dx) > 2.4f || Mathf.Abs(e.transform.position.y - transform.position.y) > 0.6f) continue;
            if (Mathf.Abs(dx) < bd) { bd = Mathf.Abs(dx); best = e; }
        }
        return best;
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    /// Jab–polvi–pusku -kombon viimeistely: kova pääpusku syöksyen vihuun.
    void StartHeadbuttFinisher()
    {
        kneeEndedAt = -9f; lastPushPressAt = -9f;
        finisherLunge = ChaseLunge(pushLunge, pushReach);
        StartPush();
        headbuttFinisher = true;
    }

    void StartPush()
    {
        attackHit = false;
        PlayGruntSpecial();
        Enter(State.Push);
    }

    // ---------------- Alasväistö (Rocco): alas + suojaus ----------------
    [Header("Alasväistö (alas + suojaus): painuu alas, iskut menevät yli")]
    [Tooltip("rocco_alasvaisto.png: painuminen alas, pito ja nousu (12 kuvaa).")]
    public Sprite[] duckSprites;
    [HideInInspector] public Sprite[] duckSpritesRuby;   // ruby_alasvaisto: kuvajärjestys 0,1,2,3,3,3,4,4 (pohja = kuva 3)
    Sprite[] DuckArt => AppliedCharacter == 1 ? duckSpritesRuby : duckSprites;
    int DuckHold => AppliedCharacter == 1 ? 3 : duckHoldIndex;
    public float duckFrameTime = 0.05f, duckCooldown = 0.35f;
    [Tooltip("Väistön osuma-aikaikkuna kokonaiskeston osuutena (alku ja loppu ovat haavoittuvia).")]
    public Vector2 duckSafeWindow = new Vector2(0.15f, 0.85f);
    [Tooltip("Kuva, jossa kyykky pysähtyy, kun alas + suojaus pidetään pohjassa (0 = ensimmäinen).")]
    public int duckHoldIndex = 5;
    [Tooltip("Kuinka kauan kyykyssä pysyminen suojaa iskuilta (s); sen jälkeen kyykky on haavoittuva.")]
    public float duckHoldSafeTime = 1.0f;
    float nextDuckTime, duckHoldTime, duckEndedAt = -9f;
    bool duckKnee;   // polviisku väistöstä tai kombon eteen-eteen-potkusta: kaataa
    bool dashKneeQueued;   // kombon aikana kaksi kertaa eteen + potku: kaatava polvipotku
    bool duckReady = true;
    bool HasDuck => DuckArt != null && DuckArt.Length >= 6;
    float DuckTotal => HasDuck ? duckFrameTime * DuckArt.Length : 0.6f;
    /// Alasväistö on käynnissä ja iskut menevät yli.
    public bool Ducking => state == State.Duck && stateTime >= DuckTotal * duckSafeWindow.x && stateTime <= DuckTotal * duckSafeWindow.y && duckHoldTime <= duckHoldSafeTime;

    bool HasDuckKnee => HasKnee || HasKneeStrikeArt;
    bool HasRubyDuckKick => AppliedCharacter == 1 && kickChain != null && kickChain.Length >= 4 && kickChain[3].sp != null;   // Ruby: korkea (kaatava) potku kyykystä
    bool HasDuckKick => AppliedCharacter == 1 ? HasRubyDuckKick : HasDuckKnee;
    void StartDuckKick() { if (AppliedCharacter == 1) StartKickChain(3, false); else StartDuckKnee(); }

    /// Polviisku väistöstä (potku väistön aikana tai heti sen jälkeen): kaataa.
    void StartDuckKnee()
    {
        attackHit = false;
        attackLunge = ChaseLunge(kneeStrikeLunge, kneeStrikeReach);
        PlayGrunt();
        duckKnee = true;
        Enter(State.KneeStrike);
    }

    void StartDuck()
    {
        hurtVel = Vector2.zero;
        duckHoldTime = 0f;
        nextDuckTime = Time.time + DuckTotal + duckCooldown;
        Enter(State.Duck);
    }

    void StartBlock()
    {
        blockReleasing = false;
        blockStun = 0f;
        hurtVel = Vector2.zero;
        Enter(State.Block);
    }

    /// Ylös-alas tehty juuri ennen potkua: seuraava K (pian) laukaisee saksipotkun.
    void StartScissorJump()
    {
        scissorJump = true;
        jumpFromRun = false;
        squatVel = Vector2.zero;
        PlayGrunt();
        Enter(State.JumpSquat);
    }

    bool HasScissor => scissorSprites != null && scissorSprites.Length >= 8;
    bool HasJumpArt => jumpSprites != null && jumpSprites.Length >= 9;
    bool HasFallArt => fallSprites != null && fallSprites.Length >= 8;
    float ScissorKick1Start => scissorFrameTime;
    float ScissorKick2Start => ScissorKick1Start + scissorKickHold + scissorFrameTime;
    float ScissorKick2End => ScissorKick2Start + scissorKickHold;
    bool HasHiKick => hiKickSprites != null && hiKickSprites.Length > hiKickImpactFrame;
    bool HasSideKick => sideKickSprites != null && sideKickSprites.Length > 0;
    float HiKickTotal => hiKickFrameTime * (hiKickSprites.Length - 1) + hiKickImpactHold;

    /// Potkukombon isku: 0 matala, 1 etupotku (sivupotku), 2 korkea (viimeinen, kaataa).
    void StartKick(int index)
    {
        if (kickChain != null) { StartKickChain(flurry ? 1 : 0, flurry); return; }   // Ruby: oma potkusarja (lyönneistä jatkuu matalasta)
        if (index == 1 && !HasSideKick) index = 2;   // ei sivupotkun kuvia: suoraan korkeaan
        if (index == 2 && !HasHiKick) { Enter(State.Ground); return; }
        kickComboIndex = index;
        kickQueued = false;
        if (index == 0 && !flurry) comboScissorQueued = false;   // uusi potkusarja
        attackHit = false;
        PlayGrunt();
        Enter(index == 0 ? State.Kick : index == 1 ? State.SideKick : State.HiKick);
        attackLunge = index == 0 ? ChaseLunge(lowKickLunge, kickReach)
                    : index == 1 ? ChaseLunge(sideKickLunge, sideKickReach)
                    : ChaseLunge(hiKickLunge, hiKickReach);
    }

    /// Liukuu eteenpäin yhteensä distance yksikköä ajassa until (iskun osumahetkeen asti), hidastuen loppua kohti.
    void Lunge(float distance, float until, float dt)
    {
        if (distance <= 0f || until <= 0f || stateTime > until) return;
        float k = stateTime / until;
        float speed = distance / until * 2f * (1f - k);   // alussa nopea, osumahetkellä pysähtyy
        MoveOnGround(new Vector2((facingRight ? 1f : -1f) * speed * dt, 0f));
    }

    /// Potku loppui: seuraava kombossa, jos K painettiin ajoissa, muuten perusasentoon (kombo alkaa alusta).
    void EndKick()
    {
        if (comboScissorQueued) { comboScissorQueued = false; if (TryComboScissor()) return; }   // eteen-ylös + K kombossa: saksipotku
        if (flurry && kickQueued && kickComboIndex == 0 && HasHiKick)
        {
            // flurry: korkea potku heti matalan perään, nostovaihe ohitetaan (alkaa osumakuvasta)
            StartKick(2);
            stateTime = hiKickImpactFrame * hiKickFrameTime;
            return;
        }
        if (kickQueued && kickComboIndex < 2) StartKick(kickComboIndex + 1);
        else Enter(State.Ground);
    }

    /// Potkukombon saksipotku viimeisen (kaatavan) potkun paikalle; viimeinen potku tulee alastulon jälkeen, jos K painetaan ilmassa.
    bool TryComboScissor()
    {
        if (!HasScissor || !HasHiKick || !UseStamina(jumpStamina)) return false;
        comboScissor = true; comboFinisherQueued = false;
        StartScissorJump();
        return true;
    }

    void StartComboHit(int index)
    {
        if (index == 0 && DrunkTrip()) return;
        if (index == 0) comboScissorQueued = false;   // uusi lyöntisarja
        punchFromRun = index == 0 && state == State.Ground && running;
        attackHit = false;
        kneeStrikeQueued = false; dashKneeQueued = false; bigHookQueued = false;
        PlayGrunt();
        comboIndex = index;
        comboQueued = false;
        comboThrowQueued = false;
        quickPunchActive = false;
        Enter(State.Punch);
        attackLunge = ChaseLunge(punchCombo[index].lunge, punchCombo[index].reach);
    }

    // Nopea takakäden alakoukku väistön perään (alas + suojaus, sitten lyönti): oma isku, ei kombon jatkoa.
    [Header("Nopea alakoukku (väistön aikana lyönti)")]
    public ComboHit quickUppercut;
    ComboHit quickUppercutRuby;   // Ruby: alakoukku kyykystä (takakoukun kuvilla)
    ComboHit QuickUp => AppliedCharacter == 1 ? quickUppercutRuby : quickUppercut;
    bool quickPunchActive;
    bool HasQuickUppercut => QuickUp != null && QuickUp.HasAnimation;
    ComboHit CurHit => quickPunchActive && HasQuickUppercut ? QuickUp : punchCombo[comboIndex];

    void StartQuickUppercut()
    {
        if (DrunkTrip()) return;
        attackHit = false;
        kneeStrikeQueued = false; dashKneeQueued = false; bigHookQueued = false;
        PlayGrunt();
        quickPunchActive = true;
        comboIndex = Mathf.Max(0, punchCombo.Length - 1);
        comboQueued = false;
        Enter(State.Punch);
        attackLunge = ChaseLunge(QuickUp.lunge, QuickUp.reach);
    }

    [Header("Liuku seuraa vihollista")]
    [Tooltip("Kuinka pitkälle isku saa enintään liukua vihollisen perään (yksikköä), jotta kombo pysyy kasassa.")]
    public float maxChaseLunge = 0.9f;
    [Tooltip("Mihin osaan ulottuvuudesta liu'utaan (0.7 = vihollinen jää 70 % ulottuvuuden päähän).")]
    [Range(0.3f, 1f)] public float chaseReachFactor = 0.7f;
    float attackLunge;      // käynnissä olevan iskun liuku

    /// Liuku iskun alussa: vähintään baseLunge, ja tarvittaessa enemmän, jotta lähin edessä oleva
    /// vihollinen (esim. edellisen osuman työntämä) on ulottuvilla.
    float ChaseLunge(float baseLunge, float reach)
    {
        Vector3 me = transform.position;
        float best = float.MaxValue;
        float cap = Enemy.ChainJuggle ? maxChaseLunge * 1.8f : maxChaseLunge;   // kymmenen iskun ketjussa hahmo seuraa vihua pidemmälle
        foreach (var e in Enemy.All)
        {
            if (e == null || e.IsDead) continue;
            Vector3 p = e.transform.position;
            float dx = (p.x - me.x) * (facingRight ? 1f : -1f);
            if (dx < -0.3f || dx > reach + cap + 0.5f || Mathf.Abs(p.y - me.y) > attackDepth) continue;
            best = Mathf.Min(best, dx);
        }
        if (best == float.MaxValue) return baseLunge;
        return Mathf.Clamp(best - reach * chaseReachFactor, baseLunge, Mathf.Max(baseLunge, cap));
    }

    bool running;
    bool jumpFromRun;
    Vector2 lastGroundVel, squatVel;

    [Header("Pärinä (termospullo)")]
    public float boostDuration = 20f;
    [Tooltip("Roccon Böönin juontikuvat (16 kuvaa).") ]
    public Sprite[] booniDrinkSprites;
    [Tooltip("Heron liikkeiden ja animaatioiden nopeus.")]
    public float boostHeroSpeed = 1.43f;
    [Tooltip("Vihujen nopeus pärinän aikana.")]
    public float boostEnemySlow = 0.85f;
    public Color boostGlow = new Color(1f, 0.78f, 0.35f);
    float boostUntil, heroDt;
    public bool Boosted => Time.time < boostUntil && !GameOver;
    public float BoostLeft => Mathf.Max(0f, boostUntil - Time.time);
    Sprite[] drinkSprites; int drinkLoadedFor = -1; bool drinkSoundPlayed;
    static readonly float[] DrinkTimes = { 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.06f, 0.13f, 0.13f, 0.13f, 0.13f, 0.13f, 0.05f, 0.05f, 0.05f, 0.05f, 0.08f };
    /// Termospullon voi juoda, kun seisoo vapaana maassa (ei kanna mitään, ei jo juo).
    public bool CanDrinkThermos => state == State.Ground && height <= 0.05f && carried == null && Bottle.HeldBy(this) == null && Chair.Held == null && Cue.Held == null && Pan.HeldBy(this) == null && LifeRing.Held == null && Lid.Held == null && !Riding;
    Sprite[] DrinkSprites
    {
        get
        {
            var assigned = AppliedCharacter == 1 ? heroine?.drink : booniDrinkSprites;
            if (assigned != null && assigned.Length == DrinkTimes.Length)
            {
                bool complete = true;
                foreach (var frame in assigned) if (frame == null) { complete = false; break; }
                if (complete) return assigned;
            }
            if (drinkLoadedFor != AppliedCharacter || drinkSprites == null)
            {
                // Vanhojen scenejen kuvat haetaan edelleen Resources-kansiosta.
                drinkLoadedFor = AppliedCharacter;
                string pre = AppliedCharacter == 1 ? "Termari/ruby_juo_" : "Termari/rocco_juo_";
                var l = new System.Collections.Generic.List<Sprite>();
                for (int i = 0; i < DrinkTimes.Length; i++)
                {
                    string path = pre + i.ToString("00");
                    var frame = Resources.Load<Sprite>(path);
                    if (frame == null)
                    {
                        var sprites = Resources.LoadAll<Sprite>(path);
                        if (sprites.Length == 1) frame = sprites[0];
                    }
                    if (frame == null) break;
                    l.Add(frame);
                }
                drinkSprites = l.Count == DrinkTimes.Length ? l.ToArray() : null;
            }
            return drinkSprites;
        }
    }
    [Tooltip("Böönejä taskussa (enintään 1): juodaan taukovalikosta tai pitämällä poimintanappia (E / toimintanappi) pohjassa.")]
    public int booniPocket;
    public bool HasBooni => booniPocket > 0;
    float pickHoldTime;
    /// Bööni taskuun (Sohvilta ostettu tai löydetty, kun tasku on tyhjä). False = tasku jo täynnä.
    public bool StoreBooni()
    {
        if (HasBooni) return false;   // Bööni on oma paikkansa (taskuun mahtuu Bööni + 2 evästä)
        booniPocket = 1;
        GameHUD.Popup(Loc.T("BÖÖNI TASKUUN"), transform.position + Vector3.up * 3.6f, boostGlow);
        return true;
    }
    /// Juo taskun Böönin (kun seisoo vapaana maassa).
    public bool UseBooni()
    {
        if (!HasBooni || !CanDrinkThermos) return false;
        booniPocket = 0;
        DrinkThermos();
        return true;
    }
    /// Taskun eväät (kaupasta kotipakettiin): hodari, lihis tai pizza. Taskuun mahtuu Bööni (oma paikka) ja 2 evästä; Violetin antama lisätasku (Clues ExtraPocketId) tuo kolmannen.
    public string pocketFood = "", pocketFood2 = "", pocketFood3 = "";
    public const string ExtraPocketId = "tasku_violetti";
    public static bool HasExtraPocket => Clues.Has(ExtraPocketId);
    public int PocketFoodSlots => HasExtraPocket ? 3 : 2;
    public bool HasPocketFood => !string.IsNullOrEmpty(pocketFood) || !string.IsNullOrEmpty(pocketFood2) || !string.IsNullOrEmpty(pocketFood3);
    public bool PocketFoodFull => !string.IsNullOrEmpty(pocketFood) && !string.IsNullOrEmpty(pocketFood2) && (!HasExtraPocket || !string.IsNullOrEmpty(pocketFood3));
    /// Evään tarve: energia tai stamina ei ole täynnä.
    bool NeedsFood => health < maxHealth || stamina < maxStamina - 0.5f;
    public bool StorePocketFood(string key)
    {
        if (PocketFoodFull) return false;
        if (string.IsNullOrEmpty(pocketFood)) pocketFood = key; else if (string.IsNullOrEmpty(pocketFood2)) pocketFood2 = key; else pocketFood3 = key;
        GameHUD.Popup(Loc.T("EVÄS TASKUUN"), transform.position + Vector3.up * 3.6f, boostGlow);
        return true;
    }
    /// Syö taskun vanhimman evään (vapaana maassa): energia ja stamina samoin kuin maasta poimitusta.
    public bool UsePocketFood()
    {
        if (!HasPocketFood || !CanDrinkThermos) return false;
        if (string.IsNullOrEmpty(pocketFood)) ShiftPocketFood();
        if (string.IsNullOrEmpty(pocketFood)) ShiftPocketFood();
        if (!Pickup.FoodStats(pocketFood, out _, out _, out _)) { ShiftPocketFood(); return false; }
        if (!NeedsFood) { GameHUD.Popup(Loc.T("Energia on jo täynnä."), transform.position + Vector3.up * 3.2f, Color.white); return false; }
        string key = pocketFood;
        ShiftPocketFood();   // seuraavat eväät siirtyvät eteenpäin
        return EatFood(key, transform.position + Vector3.up * 3.4f);
    }
    void ShiftPocketFood() { pocketFood = pocketFood2; pocketFood2 = pocketFood3; pocketFood3 = ""; }
    // ---- syöminen: hodari, lihis ja pizza omilla kuvillaan (Resources/Syonti/<rocco|ruby>_<ruoka>_NN.png) ----
    static readonly System.Collections.Generic.Dictionary<string, Sprite[]> eatCache = new System.Collections.Generic.Dictionary<string, Sprite[]>();
    static AudioClip[] chewClips;
    float eatChewNext;
    int eatChewCount;
    bool eatPizza;
    Sprite[] eatSprites;
    float[] eatTimes;

    Sprite[] EatSpritesFor(string key)
    {
        string who = AppliedCharacter == 1 ? "ruby" : "rocco";
        string ck = who + "_" + key;
        if (eatCache.TryGetValue(ck, out var cached)) return cached;
        var l = new System.Collections.Generic.List<Sprite>();
        for (int i = 0; i < 16; i++)
        {
            var tex = Resources.Load<Texture2D>("Syonti/" + ck + "_" + i.ToString("00"));
            if (tex == null) break;
            l.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect));
        }
        var arr = l.Count >= 6 ? l.ToArray() : null;
        eatCache[ck] = arr;
        return arr;
    }

    /// Syö ruoan (avain hotdog, lihis, pizza): energia ja stamina heti, kuvat ja pureskelu perään. Ilman kuvia vain vaikutus.
    /// Palauttaa true, jos ruoka kulutettiin (vaikutus annettu).
    public bool EatFood(string key, Vector3 popupAt)
    {
        if (!Pickup.FoodStats(key, out int pct, out int st, out bool full)) return false;
        int hp = Heal(full ? maxHealth : Mathf.RoundToInt(maxHealth * pct / 100f));
        int sg = AddStamina(st);
        if (full) GameHUD.Popup("TÄYSI LATAUS!", popupAt + Vector3.up * 0.3f, new Color(1f, 0.95f, 0.4f));
        else
        {
            if (hp > 0) GameHUD.Popup("+" + hp + " ENERGIA", popupAt, new Color(0.4f, 1f, 0.45f));
            if (sg > 0) GameHUD.Popup("+" + sg + " STAMINA", popupAt + Vector3.up * 0.5f, new Color(0.35f, 0.7f, 1f));
        }
        var spr = CanEatNow ? EatSpritesFor(key) : null;
        if (spr != null)
        {
            eatSprites = spr; eatChewCount = 0; eatChewNext = 0f;
            // 8 kuvaa (7 pizzalla): ote, nosto, esille, pureskelu x3, siisti, perusasento
            eatTimes = spr.Length >= 8 ? new[] { 0.07f, 0.07f, 0.1f, 0.14f, 0.14f, 0.14f, 0.1f, 0.08f }
                                       : new[] { 0.07f, 0.07f, 0.1f, 0.16f, 0.16f, 0.1f, 0.08f };
            eatPizza = key.Contains("pizza");
            if (eatPizza)
            {
                // pizza: koko syöntianimaatio kaksi kertaa peräkkäin normaalilla nopeudella (kaksi puraisua)
                var twice = new Sprite[spr.Length * 2]; spr.CopyTo(twice, 0); spr.CopyTo(twice, spr.Length);
                var twiceT = new float[eatTimes.Length * 2]; eatTimes.CopyTo(twiceT, 0); eatTimes.CopyTo(twiceT, eatTimes.Length);
                eatSprites = twice; eatTimes = twiceT;
            }
            moving = false; running = false;
            Enter(State.Eat);
        }
        HitFx.PlayPickup(full);
        return true;
    }
    /// Vapaana maassa: syöntianimaatio voidaan näyttää.
    public bool CanEatNow => state == State.Ground && height <= 0.05f && carried == null && Bottle.HeldBy(this) == null && Chair.Held == null && Cue.Held == null && Pan.HeldBy(this) == null && LifeRing.Held == null && Lid.Held == null && !Riding;

    void UpdateEat()
    {
        if (eatSprites == null || eatTimes == null) { Enter(State.Ground); return; }
        int f = ThrowPose.Index(eatTimes, stateTime);
        if (f < 0) { eatSprites = null; Enter(State.Ground); return; }
        // pureskelu: ääni puremakuvissa (3.–5.), jos Resources/Syonti/pureskelu*-ääniä on
        int chewFrame = eatChewCount == 0 ? 3 : (eatPizza ? eatSprites.Length / 2 + 3 : 5);   // pizzalla toinen pureskelu toisella kierroksella
        if (f >= chewFrame && eatChewCount < (eatPizza ? 2 : 1))   // sama ääni kuin Sohvin baarissa makkaraa syödessä: kerran ensimmäisessä puraisussa (pizzalla kaksi)
        {
            if (chewClips == null) chewClips = System.Array.FindAll(Resources.LoadAll<AudioClip>("Syonti"), c => c != null && c.name.StartsWith("pureskelu"));
            if (chewClips.Length > 0) HitFx.PlayClip(chewClips[UnityEngine.Random.Range(0, chewClips.Length)], 0.9f);
            eatChewCount++; eatChewNext = stateTime + 0.14f;
        }
    }

    bool PickHeld() => CoopInput.PickHeld(playerIndex);

    /// Molemmat hahmot juovat omilla kuvillaan, sitten sama pärinä päälle.
    public void DrinkThermos()
    {
        if (DrinkSprites != null) { moving = false; running = false; drinkSoundPlayed = false; Enter(State.Drink); return; }
        // Ruby: oma nielaisu
        if (AppliedCharacter == 1 && heroine != null && heroine.gulpSounds != null && heroine.gulpSounds.Length > 0) PlayFrom(heroine.gulpSounds);
        StartBoost();
    }
    void StartBoost()
    {
        boostUntil = Time.time + boostDuration;
        stamina = maxStamina;
        GameHUD.Popup(Loc.T("PÄRINÄ!"), transform.position + Vector3.up * 3.6f, boostGlow);
    }
    void UpdateDrink()
    {
        if (!drinkSoundPlayed && stateTime >= 0.3f)
        {
            drinkSoundPlayed = true;
            // Ruby: oma nielaisu; Rocco: juomaääni
            if (AppliedCharacter == 1 && heroine != null && heroine.gulpSounds != null && heroine.gulpSounds.Length > 0) PlayFrom(heroine.gulpSounds);
            else
            {
                var c = Resources.Load<AudioClip>("Pickups/energiajuoma_aani");
                if (c != null) HitFx.PlayClip(c, 0.9f);
            }
        }
        if (ThrowPose.Index(DrinkTimes, stateTime) < 0) { Enter(State.Ground); StartBoost(); }
    }

    [Header("Merimieskänni (rommi)")]
    public float drunkDuration = 25f;
    [Tooltip("Kännissä kaatavat iskut lennättävät vihut ruudun poikki (kaatavat matkalla muitakin).")]
    public float drunkLaunchX = 22f, drunkLaunchUp = 8f;
    [Range(0f, 1f)] public float drunkKnockChance = 0.5f;   // tavallinen lyönti muuttuu kaatavaksi
    [Range(0f, 1f)] public float drunkDamageTaken = 0.5f;    // humala turruttaa
    [Range(0f, 1f)] public float drunkFarChance = 0.3f;     // kaatava isku lentää kauemmas (x1,9)
    [Range(0f, 1f)] public float drunkTripChance = 0.25f;   // lyöntiä yrittäessä kaatuu itse
    [Range(0f, 1f)] public float drunkRunTripChance = 0.55f;   // juostessa kallistuu yhä enemmän eteenpäin ja kaatuu
    float drunkRunT, drunkRunAt, drunkLeanNow, drunkLeanTime = -10f; float drunkStaggerTime = -10f;
    /// Kännissä juostessa: kallistuu eteenpäin yhä enemmän (0,9 s) ja kaatuu kasvoilleen.
    void DrunkRun(float dt)
    {
        if (!IsDrunk || !running || !moving || state != State.Ground) { drunkRunT = 0f; drunkRunAt = 0f; return; }
        if (drunkRunAt <= 0f) drunkRunAt = UnityEngine.Random.value < drunkRunTripChance ? UnityEngine.Random.Range(1.5f, 4f) : 9999f;
        drunkRunT += dt;
        drunkLeanNow = Mathf.Clamp01((drunkRunT - (drunkRunAt - 0.9f)) / 0.9f); drunkLeanTime = Time.time;
        if (drunkRunT >= drunkRunAt - 1.3f) drunkStaggerTime = Time.time;   // muutama horjuva askel ennen kaatumista
        if (drunkRunT >= drunkRunAt)
        {
            drunkRunT = 0f; drunkRunAt = 0f; drunkLeanNow = 0f;
            float side = facingRight ? 1f : -1f;
            DrunkFall(4.5f, 3.5f);
        }
    }
    [Range(0f, 1f)] public float drunkSpecialFailChance = 0.7f;   // tuulimylly/tornadopotku kännissä: kaatuu kesken liikkeen
    float drunkSpecialFailAt = -1f;
    void DrunkSpecialRoll()
    {
        drunkSpecialFailAt = -1f;
        if (!IsDrunk || UnityEngine.Random.value >= drunkSpecialFailChance) return;
        // kaatuu pari kierrosta pyörähdettyään (noin 0,8-1,3 s)
        drunkSpecialFailAt = UnityEngine.Random.Range(0.8f, 1.3f);
    }
    // Kännin kuvasarjat (Resources/Kanni/<rocco|ruby>_kanni_00..07 kaatuminen, _nousu_00..07 ylösnousu, _humala_nn horjuva kävely): ladataan kerran hahmoa kohti
    static readonly System.Collections.Generic.Dictionary<string, Sprite[]> drunkArt = new System.Collections.Generic.Dictionary<string, Sprite[]>();
    static Sprite[] LoadDrunkArt(string who, string kind, int min)
    {
        string key = who + "_" + kind;
        if (drunkArt.TryGetValue(key, out var cached)) return cached;
        var l = new System.Collections.Generic.List<Sprite>();
        for (int k = 0; k < 60; k++)
        {
            var tex = Resources.Load<Texture2D>("Kanni/" + key + "_" + k.ToString("00"));
            if (tex == null) break;
            l.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), who == "rocco" && kind == "nousu" ? 115f : 100f, 0, SpriteMeshType.FullRect));   // Roccon kännin ylösnousukuvat olivat vähän liian isot: 15 % pienemmiksi
        }
        var arr = l.Count >= min ? l.ToArray() : null;
        drunkArt[key] = arr;
        return arr;
    }
    string DrunkWho => AppliedCharacter == 1 ? "ruby" : "rocco";
    Sprite[] DrunkFallArt => LoadDrunkArt(DrunkWho, "kanni", 8);
    Sprite[] DrunkGetUpArt => LoadDrunkArt(DrunkWho, "nousu", 8);
    Sprite[] DrunkWalkArt => LoadDrunkArt(DrunkWho, "humala", 12);
    float DrunkWalkFrameTime => DrunkWalkArt != null && DrunkWalkArt.Length >= 33 ? 0.042f : 0.07f;   // Roccolla joka toinen ruutu (29), Rubylla kaikki (34)
    bool drunkGetUp;                  // käynnissä oleva ylösnousu on kännin ylösnousu (kuvat Resources/Kanni/rocco_nousu)
    const float DrunkGetUpFrameTime = 0.15f;
    bool drunkFallAnim; float drunkFallStart;
    static readonly float[] DrunkFallAt = { 0f, 0.1f, 0.22f, 0.36f, 0.5f, 0.62f, 0.75f, 0.9f };
    Sprite DrunkFallFrame()
    {
        var art = DrunkFallArt;
        if (!drunkFallAnim || art == null || (state != State.Thrown && state != State.Down)) { drunkFallAnim = false; return null; }
        float t = Time.time - drunkFallStart; int f = 0;
        for (int k = 0; k < DrunkFallAt.Length; k++) if (t >= DrunkFallAt[k]) f = k;
        return art[f];
    }
    /// Kännissä kaatuminen eteenpäin kasvoilleen (ei vahinkoa). Katse pysyy menosuunnassa.
    bool DrunkFall(float speed, float up)
    {
        bool face = facingRight; float side = face ? 1f : -1f;
        if (state == State.Special) Enter(State.Ground);
        if (!TakeKnockdown(0, transform.position.x - side, speed, up, null, true)) return false;   // hyökkääjä takana: lentää eteenpäin
        facingRight = face;
        drunkFallAnim = DrunkFallArt != null; drunkFallStart = Time.time;
        return true;
    }
    [Range(0f, 1f)] public float drunkIdleFallRate = 0.07f;   // kännissä paikallaan seistessä kaatuu itsekseen (kertaa sekunnissa)
    float drunkIdleFallAt = -1f;
    void DrunkIdle(float dt)
    {
        if (!IsDrunk || state != State.Ground || moving || Scripted) { drunkIdleFallAt = -1f; return; }   // ei kaadu kesken ohjatun kohtauksen (suudelma, sytytys)
        if (drunkIdleFallAt < 0f) { if (UnityEngine.Random.value < drunkIdleFallRate * dt) drunkIdleFallAt = Time.time + 1.3f; return; }
        drunkStaggerTime = Time.time; MoveOnGround(new Vector2((facingRight ? 1f : -1f) * 1.1f * dt, 0f));   // ottaa muutaman horjuvan askeleen eteenpäin
        drunkLeanNow = Mathf.Clamp01(1f - (drunkIdleFallAt - Time.time) / 0.8f); drunkLeanTime = Time.time;   // keinahtaa eteenpäin ennen kaatumista
        if (Time.time >= drunkIdleFallAt) { drunkIdleFallAt = -1f; drunkLeanNow = 0f; DrunkFall(1.8f, 3f); }
    }
    /// Kännissä lyöntiä aloittaessa hero voi kompastua ja kaatua selälleen.
    /// Kännissä kaatava isku (myös erikoisliikkeet: alakoukku, potkut, tuulimylly) lennättää vihun ruudun poikki. Enemy.TakeHit kysyy tätä.
    public bool DrunkLaunch(out float vx, out float up)
    {
        vx = 0f; up = 0f;
        if (!IsDrunk || !IsAttackState(state)) return false;
        bool big = state != State.Punch && state != State.Kick;   // erikoisliikkeet ja potkut lentävät vielä kauemmas
        vx = drunkLaunchX * (big ? 1.3f : 1f) * UnityEngine.Random.Range(0.9f, 1.15f);
        up = drunkLaunchUp;
        return true;
    }
    bool DrunkTrip()
    {
        if (!IsDrunk || UnityEngine.Random.value >= drunkTripChance) return false;
        float side = facingRight ? 1f : -1f;
        return DrunkFall(3.5f, 3.5f);
    }
    float drunkUntil, drunkStart;
    public bool IsDrunk => Time.time < drunkUntil && !GameOver;
    public float DrunkLeft => Mathf.Max(0f, drunkUntil - Time.time);
    public void StartDrunk(float seconds) { if (!IsDrunk) drunkStart = Time.time; drunkUntil = Time.time + seconds; }
    /// Horjuminen: liike vaeltaa sivuille ja syvyyssuunnassa (voimakkaimmillaan alussa, laimenee loppua kohti).
    Vector2 DrunkSway(Vector2 move)
    {
        if (!IsDrunk || move.sqrMagnitude < 0.01f) return move;
        float t = Time.time - drunkStart, k = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(DrunkLeft / 8f));
        var w = new Vector2(Mathf.Sin(t * 1.9f) * 0.45f + Mathf.Sin(t * 4.3f) * 0.15f, Mathf.Sin(t * 1.3f + 1f) * 0.55f) * k * move.magnitude;
        return (move + w) * 0.92f;
    }
    float DrunkTilt()
    {
        if (!IsDrunk) return 0f;
        float t = Time.time - drunkStart;
        float lean = Time.time - drunkLeanTime < 0.2f ? drunkLeanNow * 30f * (facingRight ? -1f : 1f) : 0f;   // eteenkumara ennen kaatumista
        return (Mathf.Sin(t * 2.1f) * 5f + Mathf.Sin(t * 0.9f) * 3f) * (moving ? 1.4f : 1f) + lean;
    }

    float dkSlide;   // tuplapotkun liuku jäällä
    Vector2 iceVel; float iceStamp = -99f;   // liukas pinta (Area.slippery): nykyinen vauhti
    bool OnIce => (Area.Current != null && Area.Current.slippery) || (CreamPuddle.All.Count > 0 && CreamPuddle.At(transform.position)) || (IcePatch.All.Count > 0 && IcePatch.At(transform.position));   // jää, kermaläikkä tai taikurin jäälaikka

    void Walk(Vector2 move, float dt)
    {
        move = DrunkSway(move);
        moving = move.sqrMagnitude > 0.01f;
        running = moving && RunHeld() && Mathf.Abs(move.x) > 0.1f && stamina > 0f;   // stamina loppu: kävellään
        DrunkRun(dt);
        DrunkIdle(dt);
        bool ice = OnIce;
        if (!ice || Time.time - iceStamp > 0.25f) iceVel = Vector2.zero;   // tauko muissa tiloissa: vauhti nollataan
        if (ice) iceStamp = Time.time;
        if (!moving)
        {
            if (ice && iceVel.sqrMagnitude > 0.0004f)
            {
                iceVel = Vector2.MoveTowards(iceVel, Vector2.zero, Area.Current.GlideNow * dt);
                Vector3 b0 = transform.position;
                MoveOnGround(iceVel * dt);
                if (Mathf.Abs(transform.position.x - b0.x) < Mathf.Abs(iceVel.x * dt) * 0.3f) iceVel.x = 0f;   // seinä: vauhti loppuu
                if (Mathf.Abs(transform.position.y - b0.y) < Mathf.Abs(iceVel.y * dt) * 0.3f) iceVel.y = 0f;
                moving = iceVel.sqrMagnitude > 0.04f;   // liukuessa kävelykuvat
            }
            return;
        }
        if (Mathf.Abs(move.x) > 0.1f) { bool nf = move.x > 0; if (nf != facingRight) lastTurnTime = Time.time; facingRight = nf; }
        // Ruby etenee hieman pidemmälle samalla askelsyklillä, jotta jalat eivät polje paikallaan.
        float walkPace = AppliedCharacter == 1 && !running ? 1.12f : 1f;
        float sx = moveSpeedX * (running ? runSpeedMultiplier : walkPace);
        float sy = moveSpeedY * (running ? runDepthMultiplier : walkPace);
        lastGroundVel = new Vector2(move.x * sx, move.y * sy);
        if (ice)
        {
            iceVel = Vector2.MoveTowards(iceVel, lastGroundVel, Area.Current.AccelNow * dt);
            lastGroundVel = iceVel;
        }
        Vector3 beforeMove = transform.position;
        MoveOnGround(lastGroundVel * dt);
        if (AppliedCharacter == 1 && !running)
        {
            float requestedDistance = lastGroundVel.magnitude * dt;
            float travelled = Vector2.Distance(beforeMove, transform.position);
            moving = travelled > 0.0001f;
            if (moving && requestedDistance > 0f)
                rubyWalkClock = Mathf.Repeat(rubyWalkClock + dt * Mathf.Clamp01(travelled / requestedDistance), RubyWalkCycle);
        }
    }

    /// Kahlaus (LagoonWading): 1 = normaali, alle 1 = hidastaa maaliikkeen.
    public float wadeMul = 1f;
    void MoveOnGround(Vector2 delta)
    {
        delta *= wadeMul;
        Vector3 p = transform.position;
        p.x += delta.x;
        // ei kävellä alueen taustakuvan ulkopuolelle (kameran rajat + puoli ruutua, hahmo kokonaan ruudussa)
        var cf = CameraFollow.Instance;
        var cam = Camera.main;
        if (cf != null && cam != null)
        {
            float halfW = cam.orthographicSize * cam.aspect - 1.3f;
            p.x = Mathf.Clamp(p.x, cf.minX - halfW, cf.maxX + halfW);
            if (Area.Current != null && Area.Current.walkMaxX != 0f) p.x = Mathf.Min(p.x, Area.Current.walkMaxX);   // esim. laiturin reuna
            if (Area.Current != null && Area.Current.walkMinX != 0f) p.x = Mathf.Max(p.x, Area.Current.walkMinX);   // esim. laivan keula
        }
        { float hiY = Area.MaxDepthAt(p.x, maxDepthY); p.y = Mathf.Clamp(p.y + delta.y, Mathf.Min(Area.MinDepthAt(p.x, minDepthY), hiY), hiY); }   // esim. terassin kaide, sillan kuilu
        if (height < 1.2f)
        {
            // heitettynä tai osumasta pöytää vasten: pallot kalisevat
            if (state == State.Thrown || state == State.Hurt) { var hitOb = Obstacle.BlockingAt(p); if (hitOb != null) hitOb.Rattle(); }
            p = Obstacle.Resolve(transform.position, p);   // biljardipöytä ym. (hypyllä yli)
        }
        transform.position = p;
    }

    // ---------------- Grafiikka ----------------

    float groundHeight;   // maan korkeus ukon kohdalla (0 = ajorata, sidewalkHeight = jalkakäytävä)

    float TargetGroundHeight()
    {
        return useSidewalk && transform.position.y > curbDepthY && !SiteLevels.AboveStreet(transform.position) ? sidewalkHeight : 0f;
    }

    /// Kynnyksen yli astuminen. Maassa noustaan/laskeudutaan nopealla askeleella;
    /// ilmassa ukon oikea korkeus säilyy, jolloin hyppy jalkakäytävälle laskeutuu sen pinnalle.
    void UpdateGroundHeight(float dt)
    {
        float target = TargetGroundHeight();
        if (Mathf.Approximately(target, groundHeight)) return;

        if (state == State.Air)
        {
            height -= target - groundHeight;   // pidä ukko samassa kohdassa ruudulla
            groundHeight = target;
        }
        else
        {
            float speed = sidewalkHeight / Mathf.Max(stepTime, 0.001f);
            groundHeight = Mathf.MoveTowards(groundHeight, target, speed * dt);
        }
    }

    void ApplyVisual()
    {
        UpdateSkateAudio();
        if (body == null) return;

        if (state == State.RingPick && pickingRing != null) tireArtActive = pickingRing.tire;
        if (LifeRing.Held != null) tireArtActive = LifeRing.Held.tire;
        // Säilytä autonrengasversio myös heiton/lyönnin loppukuvissa, kun Held on jo tyhjennetty.
        bool ringAnimation = state == State.RingPick || state == State.RingHold || state == State.RingThrow || state == State.RingSmash;
        var frame = CurrentSprite();
        body.sprite = tireArtActive && ringAnimation ? TireVariant(frame) : frame;
        body.flipX = !facingRight;
        // pärinä: kullanoranssi hehku sykkii, viimeiset 4 s nopeammin (loppumassa)
        if (Boosted)
        {
            float rate = BoostLeft < 4f ? 9f : 3.5f;
            float k = 0.35f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * rate));
            body.color = Color.Lerp(Color.white, boostGlow, k);
        }
        else if (body.color != Color.white) body.color = Color.white;
        // Korjaa spriten kiinnityspisteen (pivot) vaikutus: jalat keskelle alas joka kuvassa,
        // leikattiinpa kuva millä pivot-asetuksella tahansa.
        Vector2 pivotFix = Vector2.zero;
        Sprite spr = body.sprite;
        if (spr != null)
        {
            float ppu = spr.pixelsPerUnit;
            pivotFix.x = (spr.pivot.x - spr.rect.width * 0.5f) / ppu;
            pivotFix.y = spr.pivot.y / ppu;
            if (state == State.SideKick) pivotFix.x += sideKickArtOffset;   // kuvat on siirretty sheetissä vasemmalle -> takaisin oikealle
            if (state == State.HiKick) pivotFix.x += hiKickArtOffset;
            if (body.flipX) pivotFix.x = -pivotFix.x;
        }
        // perspektiivi (syvä huone): takana pienempi
        float ds = Area.DepthScale(transform.position.y);
        if (bodyBaseScale.x == 0f) bodyBaseScale = body.transform.localScale;
        body.transform.localScale = new Vector3(bodyBaseScale.x * ds, bodyBaseScale.y * ds, bodyBaseScale.z);
        pivotFix *= ds;
        body.transform.localPosition = new Vector3(pivotFix.x + HitFx.ShakeOffset(shakeUntil), groundHeight + height - footOffset * ds + pivotFix.y, 0f);
        bool held = state == State.Grabbed || state == State.Thrown || state == State.Down;
        body.transform.localRotation = Quaternion.Euler(0f, 0f, held && !HasThrowSprites ? heldRot : held ? 0f : DrunkTilt());
        if (shadow != null) shadow.transform.localPosition = new Vector3(0f, groundHeight, 0f);

        // lähempänä kameraa (pienempi y) piirretään päälle
        int order = Mathf.RoundToInt(-transform.position.y * 100f);
        body.sortingOrder = order;

        UpdateBoardProp(order);
        if (shadow != null)
        {
            shadow.sortingOrder = Skating ? order - 2 : order - 1;
            float s = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(height / 2.5f)) * ds;
            shadow.transform.localScale = new Vector3(1.5f * s, 0.45f * s, 1f);
        }
    }

    Sprite CurrentSprite()
    {
        if (drunkFallAnim) { var dfs = DrunkFallFrame(); if (dfs != null) return dfs; }
        var skateFrame = SkateSprite();
        if (skateFrame != null) return skateFrame;
        switch (state)
        {
            case State.Eat:
            {
                if (eatSprites == null || eatTimes == null) return Action(F_STAND);
                int ef = ThrowPose.Index(eatTimes, stateTime);
                return eatSprites[Mathf.Clamp(ef < 0 ? eatSprites.Length - 1 : ef, 0, eatSprites.Length - 1)];
            }

            case State.Drink:
            {
                var ds = DrinkSprites;
                if (ds == null) return Action(F_STAND);
                int f = ThrowPose.Index(DrinkTimes, stateTime);
                return ds[f < 0 ? ds.Length - 1 : f];
            }

            case State.JumpSquat:
                if (scissorJump && HasScissor) return scissorSprites[stateTime < jumpSquatTime * 0.5f ? 0 : 1];
                if (HasJumpArt) return jumpSprites[1];
                return Action(F_CROUCH);

            case State.Air:
                if (scissor)
                {
                    // 2 nousu, 3 ensimmäinen potku, 4 vaihto, 5 toinen potku, 6 lasku
                    float t = scissorTime;
                    if (t < ScissorKick1Start) return scissorSprites[2];
                    if (t < ScissorKick1Start + scissorKickHold) return scissorSprites[3];
                    if (t < ScissorKick2Start) return scissorSprites[4];
                    if (t < ScissorKick2End) return scissorSprites[5];
                    return scissorSprites[6];
                }
                if (jumpKick && jumpKickSprites != null && jumpKickSprites.Length >= 3)
                    return jumpKickSprites[jumpKickTime < 0.08f ? 0 : jumpKickTime < 0.42f ? 1 : 2];
                if (jumpKick)
                {
                    float t = jumpKickTime;
                    if (t < 0.05f) return Action(F_JUMPKICK1);
                    if (t < 0.10f) return Action(F_JUMPKICK1 + 1);
                    if (t < 0.40f) return Action(F_JUMPKICK1 + 2);   // täysi potku
                    if (t < 0.50f) return Action(F_JUMPKICK1 + 3);
                    return Action(F_JUMPKICK1 + 4);
                }
                if (HasJumpArt && flipSprites != null && flipSprites.Length > 1)
                {
                    // voltti: ponnistus, kippura pyörii tasaisesti lennon aikana, lasku
                    float prog = Mathf.Clamp01((jumpVelocity - verticalVel) / (2f * jumpVelocity));
                    if (prog < 0.1f) return jumpSprites[2];
                    if (prog > 0.85f) return jumpSprites[6];
                    return flipSprites[Mathf.Min((int)((prog - 0.1f) / 0.75f * flipSprites.Length), flipSprites.Length - 1)];
                }
                if (HasJumpArt)   // voltti: ponnistus, kippura, ylösalaisin, kippura, lasku
                    return jumpSprites[verticalVel > 7f ? 2 : verticalVel > 2.5f ? 3 : verticalVel > -2.5f ? 4 : verticalVel > -7f ? 5 : 6];
                if (verticalVel > 3f) return Action(F_JUMP_UP);
                if (verticalVel > -3f) return Action(F_JUMP_TOP);
                return Action(F_JUMP_DOWN);

            case State.Landing:
                if (landedFromScissor && HasScissor && stateTime >= landingTime * 0.5f) return scissorSprites[7];
                if (HasJumpArt) return jumpSprites[stateTime < landingTime * 0.5f ? 7 : 8];
                return Action(stateTime < landingTime * 0.5f ? F_LAND1 : F_LAND2);

            case State.Punch:
            {
                ComboHit hit = CurHit;
                int idx = hit.SpriteIndexAt(stateTime);
                if (idx >= 0 && hit.sprites[idx] != null) return hit.sprites[idx];
                return Action(stateTime < hit.windupTime ? F_STAND : hit.frame);
            }

            case State.Recovery:
            {
                if (punchCombo.Length == 0) return Action(F_STAND);
                ComboHit last = punchCombo[punchCombo.Length - 1];
                if (last.HasAnimation) return last.sprites[last.sprites.Length - 1];
                return Action(last.frame);
            }

            case State.Grabbed:
                if (heldPose < 0) return hurtSprite != null ? hurtSprite : Action(F_HURT);   // rinnuksista kiinni pystyssä (Horhe)
                if (HasThrowSprites) return thrownSprites[Mathf.Clamp(heldPose, 0, 3)];
                return Action(F_HURT);
            case State.Thrown:
                if (creamSlip) return HasFallArt ? fallSprites[Mathf.Min((int)(stateTime / 0.075f), Mathf.Min(3, fallSprites.Length - 1))] : Action(F_HURT);
                if (knockedDown && HasFallArt) return fallSprites[verticalVel > 0f ? 3 : 4];
                if (HasThrowSprites) return thrownSprites[4];
                return Action(F_HURT);
            case State.Down:
                if (knockedDown && HasFallArt) return fallSprites[stateTime < 0.08f ? 5 : stateTime < 0.2f ? 6 : 7];
                if (HasThrowSprites) return thrownSprites[stateTime < 0.08f ? 5 : stateTime < 0.2f ? 6 : 7];
                return Action(F_HURT);
            case State.KipUp:
                if (drunkGetUp && DrunkGetUpArt != null) return DrunkGetUpArt[Mathf.Min((int)(stateTime / DrunkGetUpFrameTime), 7)];
                if (kipUpTimes != null) { int ki = ThrowPose.Index(kipUpTimes, stateTime); return kipUpSprites[ki < 0 ? kipUpSprites.Length - 1 : Mathf.Min(ki, kipUpSprites.Length - 1)]; }
                return kipUpSprites[Mathf.Min((int)(stateTime / kipUpFrameTime), kipUpSprites.Length - 1)];
            case State.Hurt:
                if (dazeLen > 0f)
                {
                    var ds = AppliedCharacter == 1 ? dazeSpritesRuby : dazeSpritesRocco;   // hiekka silmissä: vavahdus, sitten silmien hieronta
                    if (ds != null && ds.Length >= 3)
                        return stateTime < 0.18f ? ds[0] : ds[1 + (int)((stateTime - 0.18f) / 0.28f) % 2];
                }
                if (hurtSprite != null) return hurtSprite;
                return Action(F_HURT);

            case State.PieHit:
                return HasPieArt ? PieFrame() : Action(F_HURT);

            case State.SideKick:
            {
                float hitFrom = sideKickImpactFrame * sideKickFrameTime;
                float hitTo = hitFrom + sideKickImpactHold;
                int i;
                if (stateTime < hitFrom) i = (int)(stateTime / sideKickFrameTime);
                else if (stateTime < hitTo) i = sideKickImpactFrame;
                else i = sideKickImpactFrame + 1 + (int)((stateTime - hitTo) / sideKickFrameTime);
                return sideKickSprites[Mathf.Clamp(i, 0, sideKickSprites.Length - 1)];
            }

            case State.Push:
            {
                float hitFrom = pushImpactFrame * pushFrameTime;
                float hitTo = hitFrom + pushImpactHold;
                int i;
                if (stateTime < hitFrom) i = (int)(stateTime / pushFrameTime);
                else if (stateTime < hitTo) i = pushImpactFrame;
                else i = pushImpactFrame + 1 + (int)((stateTime - hitTo) / pushFrameTime);
                return pushSprites[Mathf.Clamp(i, 0, pushSprites.Length - 1)];
            }

            case State.PanHold:
                if (!moving && panIdleSprites != null && panIdleSprites.Length > 0) return panIdleSprites[(int)(stateTime * 12f) % panIdleSprites.Length];
                if (HasPanWalkArt) return panWalkSprites[PanWalkFrame()];
                if (moving && walkSprites != null && walkSprites.Length > 0) return walkSprites[(int)(animClock / walkFrameTime) % walkSprites.Length];
                return panSwingSprites[AppliedCharacter == 1 ? 2 : 0];
            case State.PanSwing:
                return panSwingSprites[PanSwingFrame()];
            case State.PanThrow:
                if (HasPanThrowArt)
                {
                    int frame = ThrowPose.Index(PanThrowTimes, stateTime);
                    return panThrowSprites[frame < 0 ? panThrowSprites.Length - 1 : frame];
                }
                return smallItemSprites[SmallFrame()];
            case State.PanPick:
            case State.SmallPick:
            case State.SmallThrow:
            case State.CuePick:
                return smallItemSprites[SmallFrame()];
            case State.CueThrow:
                if (HasCueThrowArt) { int ti = ThrowPose.Index(CueThrowTimes, stateTime); return cueThrowSprites[ti < 0 ? CueThrowTimes.Length - 1 : ti]; }
                return smallItemSprites[SmallFrame()];
            case State.CueHold:
                if (moving && cueWalkSprites != null && cueWalkSprites.Length > 0)
                    return cueWalkSprites[(int)(animClock / 0.085f) % cueWalkSprites.Length];
                return cueIdleSprites[(int)(animClock / 0.12f) % cueIdleSprites.Length];
            case State.CueSwingA:
            {
                int ci = ThrowPose.Index(CueSwingATimes, stateTime);
                return cueSwingASprites[ci < 0 ? CueSwingATimes.Length - 1 : ci];
            }
            case State.CueSwingB:
            {
                int ci = ThrowPose.Index(CueSwingBTimes, stateTime);
                return cueSwingBSprites[ci < 0 ? CueSwingBTimes.Length - 1 : ci];
            }

            case State.ChairPick:
                return chairPickSprites[Mathf.Min((int)(stateTime / (chairFrameTime * 1.3f)), 2)];
            case State.RingTake:
                return ringTakeSprites[Mathf.Min((int)(stateTime / (ringFrameTime * 1.2f)), ringTakeSprites.Length - 1)];
            case State.RingPick:
                return ringPickSprites[Mathf.Min((int)(stateTime / (ringFrameTime * 1.2f)), 3)];
            case State.RingHold:
                if (moving && ringWalkSprites != null && ringWalkSprites.Length > 0)
                    return ringWalkSprites[(int)(animClock / ringWalkFrameTime) % ringWalkSprites.Length];
                if (ringIdleSprites != null && ringIdleSprites.Length > 1)
                {
                    int n = ringIdleSprites.Length, period = 2 * n - 2, i = (int)(animClock / ringIdleFrameTime) % period;
                    return ringIdleSprites[i < n ? i : period - i];
                }
                return ringThrowSprites[0];
            case State.RingSmash:
            {
                int f = ThrowPose.Index(RingSmashTimes, stateTime);
                return ringSmashSprites[f < 0 ? ringSmashSprites.Length - 1 : Mathf.Min(f, ringSmashSprites.Length - 1)];
            }
            case State.RingThrow:
            {
                int f = ThrowPose.Index(RingThrowTimes, stateTime);
                return ringThrowSprites[f < 0 ? ringThrowSprites.Length - 1 : Mathf.Min(f, ringThrowSprites.Length - 1)];
            }
            case State.LidPick:
            {
                var ls = LidArt; int f = ThrowPose.Index(LidPickTimes, stateTime);
                return ls[f < 0 ? 3 : f];
            }
            case State.LidHold:
            {
                var walk = LidSet("kavely", 4);
                if (moving && walk != null) return walk[(int)(animClock / (lidWalkCycle / walk.Length)) % walk.Length];
                return LidArt[4];
            }
            case State.LidThrow:
            {
                var ls = LidArt; int f = ThrowPose.Index(LidThrowTimes, stateTime);
                return ls[6 + (f < 0 ? LidThrowTimes.Length - 1 : f)];
            }
            case State.ChairHold:
                if (moving && chairWalkSprites != null && chairWalkSprites.Length > 0)
                    return chairWalkSprites[(int)(animClock / walkFrameTime) % chairWalkSprites.Length];
                return chairHoldSprites[(int)(animClock / 0.16f) % chairHoldSprites.Length];
            case State.ChairSwing:
                if (VideoSwing) { int si = ThrowPose.Index(SwingTimes, stateTime); return chairSwingSprites[si < 0 ? chairSwingSprites.Length - 1 : Mathf.Min(si, chairSwingSprites.Length - 1)]; }
                return chairPickSprites[Mathf.Min(3 + (int)(stateTime / chairFrameTime), 9)];
            case State.ChairSmash:
                if (VideoSwing) return chairSwingBareSprites[Mathf.Min((int)(stateTime / (chairFrameTime * 1.6f)), chairSwingBareSprites.Length - 1)];
                return chairSmashSprites[Mathf.Min((int)(stateTime / (chairFrameTime * 1.1f)), chairSmashSprites.Length - 1)];
            case State.ChairThrow:
            {
                int f = ThrowPose.Index(rubyChair ? RubyChairThrowTimes : ChairThrowTimes, stateTime);
                return chairThrowSprites[f < 0 ? chairThrowSprites.Length - 1 : Mathf.Min(f, chairThrowSprites.Length - 1)];
            }

            case State.KneeDash:
            {
                float rise = 0.12f, slideEnd = rise + kneeDashSlideTime;
                int f = stateTime < rise ? 1 + Mathf.Min(3, (int)(stateTime / (rise / 4f)))
                      : stateTime < slideEnd ? 5
                      : 6 + Mathf.Min(3, (int)((stateTime - slideEnd) / 0.06f));
                return kneeStrikeSprites[Mathf.Min(f, kneeStrikeSprites.Length - 1)];
            }

            case State.BigHook:
            {
                int i = ThrowPose.Index(CurBigHookTimes, stateTime);
                return bigHookSprites[i < 0 ? bigHookSprites.Length - 1 : Mathf.Min(i, bigHookSprites.Length - 1)];
            }
            case State.Elbow:
            {
                int i = ThrowPose.Index(ElbowTimes, stateTime);
                return elbowSprites[ElbowFrames[i < 0 ? ElbowFrames.Length - 1 : i]];
            }
            case State.SpinPunch:
            {
                int i = ThrowPose.Index(SpinTimes, stateTime);
                return spinSprites[i < 0 ? spinSprites.Length - 1 : Mathf.Min(i, spinSprites.Length - 1)];
            }
            case State.AxeKick:
            {
                int i = ThrowPose.Index(AxeTimes, stateTime);
                return axeSprites[i < 0 ? axeSprites.Length - 1 : Mathf.Min(i, axeSprites.Length - 1)];
            }
            case State.SpinKick:
            {
                int i = ThrowPose.Index(RubySpinTimes, stateTime);
                return rubySpinSprites[i < 0 ? rubySpinSprites.Length - 1 : Mathf.Min(i, rubySpinSprites.Length - 1)];
            }
            case State.DropKick:
            {
                int i = ThrowPose.Index(CurDropKickTimes, stateTime);
                if (dropKickLandsOnFeet)
                {
                    if (i < 0 || i >= 6) return jumpSprites[7];          // kyykkyalastulo
                    return i == 5 ? jumpSprites[6] : dropKickSprites[i]; // laskeutuminen kädet sivuilla
                }
                return dropKickSprites[DropKickFrames[i < 0 ? DropKickFrames.Length - 1 : i]];
            }

            case State.KneeStrike:
            {
                int i = ThrowPose.Index(KneeStrikeTimes, stateTime);
                return KneeStrikeSet[KneeStrikeFrames[i < 0 ? KneeStrikeFrames.Length - 1 : i]];
            }

            case State.Lift:
                if (liftArt != null) return liftArt[Mathf.Min((int)(stateTime / liftTime * liftArt.Length), liftArt.Length - 1)];
                if (HasCarrySprites) return carrySprites[stateTime < liftTime * 0.35f ? 0 : stateTime < liftTime * 0.7f ? 1 : 2];
                if (carryPoseSprite != null && stateTime >= liftTime * 0.5f) return carryPoseSprite;
                return Action(F_CROUCH);

            case State.Carry:
                if (heaveArt != null && !(moving && HasCarryWalk)) return heaveArt[0];
                if (moving && HasCarryWalk)
                    return carryWalkSprites[(int)(animClock / walkFrameTime) % carryWalkSprites.Length];
                if (HasCarrySprites) return carrySprites[2];   // laatikko pään yllä
                if (carryPoseSprite != null) return carryPoseSprite;
                if (moving && walkSprites != null && walkSprites.Length > 0)
                    return walkSprites[(int)(animClock / walkFrameTime) % walkSprites.Length];
                return IdleFrame();

            case State.CrateThrow:
                if (heaveArt != null) return heaveArt[Mathf.Min((int)(stateTime / crateThrowTime * heaveArt.Length), heaveArt.Length - 1)];
                if (HasCarrySprites)
                {
                    float r = crateThrowTime * 0.45f;
                    return carrySprites[stateTime < r ? 3 : stateTime < crateThrowTime * 0.85f ? 4 : 5];
                }
                if (punchCombo.Length > 1 && punchCombo[1].HasAnimation)
                {
                    var hs = punchCombo[1].sprites;
                    return hs[Mathf.Min((int)(stateTime / crateThrowTime * hs.Length), hs.Length - 1)];
                }
                return Action(F_PUNCH);

            case State.HeadCrush:
                return HeadCrushSprite();
            case State.SplitKick:
                return SplitKickSprite();
            case State.Pummel:
                return PummelSprite();
            case State.Pendulum:
            {
                int pi = ThrowPose.Index(PendulumTimes, stateTime);
                return pendulumSprites[pi < 0 ? pendulumSprites.Length - 1 : Mathf.Min(pi, pendulumSprites.Length - 1)];
            }
            case State.SoloKick:
            {
                if (soloSet == null || soloSet.Length == 0) return Action(F_PUNCH);
                int i = ThrowPose.Index(soloTimes, stateTime);
                return soloSet[i < 0 ? soloSet.Length - 1 : Mathf.Min(i, soloSet.Length - 1)];
            }

            case State.Catch:
                if (quickReach && HasPummel) return pummelSprites[stateTime < QuickReachTime * 0.6f ? 0 : 1];
                // Ruby: vastaheiton kuvasarjan 1. kuva on pelkkä asento, joten kurotus näytetään rinnuksista-kuvilla
                if (AppliedCharacter == 1 && HasPummel) return pummelSprites[stateTime < 0.08f || stateTime > catchWindowTime ? 0 : 1];
                if (quickReach) return counterThrowSprites[0];   // Rocco: kurotus tyhjään
                return counterThrowSprites[stateTime <= catchWindowTime ? 0 : counterThrowSprites.Length - 1];

            case State.WhipCatch:
                if (HasWhipArt) return WhipArt[WhipCatchFrame()];
                if (AppliedCharacter == 1 && HasPummel) return pummelSprites[1];
                return HasCounterThrow ? counterThrowSprites[0] : Action(F_PUNCH);

            case State.CounterThrow:
            {
                if (kneeMode)
                    return kneeSprites[KneeHero[Mathf.Min((int)(stateTime / Mathf.Max(kneeFrameTime, 0.01f)), KneeHero.Length - 1)]];
                int[] fr = CurFrames;
                Sprite[] sp = CurThrowSprites;
                int k = Mathf.Min((int)ThrowKeyAt(stateTime), fr.Length - 1);
                return sp[Mathf.Min(fr[k], sp.Length - 1)];
            }

            case State.Duck:
                return DuckArt[Mathf.Min((int)(stateTime / Mathf.Max(0.01f, duckFrameTime)), DuckArt.Length - 1)];

            case State.Counter:
            {
                var cs = AppliedCharacter == 1 ? counterSpritesRuby : counterSpritesRocco;
                if (cs != null && cs.Length >= 5) return cs[Mathf.Min((int)(stateTime / CounterFrameTime), cs.Length - 1)];
                return blockSprites[2];
            }

            case State.Block:
                if (blockReleasing)
                    return blockSprites[Mathf.Min(3 + (int)(blockReleaseTime / blockLowerFrameTime), 4)];
                return blockSprites[stateTime < blockRaiseTime ? 1 : 2];

            case State.HiKick:
            {
                float hitFrom = hiKickImpactFrame * hiKickFrameTime;
                float hitTo = hitFrom + hiKickImpactHold;
                int i;
                if (stateTime < hitFrom) i = (int)(stateTime / hiKickFrameTime);
                else if (stateTime < hitTo) i = hiKickImpactFrame;
                else i = hiKickImpactFrame + 1 + (int)((stateTime - hitTo) / hiKickFrameTime);
                return hiKickSprites[Mathf.Clamp(i, 0, hiKickSprites.Length - 1)];
            }

            case State.Special:
                if (mayhemOn)
                {
                    if (AppliedCharacter == 1 && mayhemSprites != null && mayhemSprites.Length > 0) return mayhemSprites[(int)(stateTime / MayhemLoopFrameTime) % mayhemSprites.Length];
                    return specialSprites[(int)(stateTime / specialFrameTime) % specialSprites.Length];   // mayhem: pyörähdys jatkuu silmukkana
                }
                return specialSprites[Mathf.Min((int)(stateTime / specialFrameTime), specialSprites.Length - 1)];

            case State.Kick:
                if (lowKickSprites != null && lowKickSprites.Length >= 5)   // 1 nosto, 2 potku, 3 paluu, 4 asento
                    return lowKickSprites[stateTime < 0.06f ? 1 : stateTime < 0.24f ? 2 : stateTime < 0.31f ? 3 : 4];
                if (stateTime < 0.07f) return Action(F_KNEE);
                if (stateTime < 0.30f) return Action(F_KICK);
                return Action(F_KNEE);

            default: // Ground
                if (Time.time - drunkStaggerTime < 0.1f && DrunkWalkArt != null) return DrunkWalkArt[(int)(animClock / DrunkWalkFrameTime) % DrunkWalkArt.Length];   // horjuva kävely vain juuri ennen kaatumista (muutama askel)
                if (running && runSprites != null && runSprites.Length > 0)
                    return runSprites[(int)(animClock / runSpriteFrameTime) % runSprites.Length];
                if (moving && walkSprites != null && walkSprites.Length > 0)
                    return AppliedCharacter == 1 ? RubyWalkFrame() : walkSprites[(int)(animClock / walkFrameTime) % walkSprites.Length];
                if (moving && useRunFramesWhenMoving)
                    return Action(F_RUN1 + (int)(animClock / runFrameTime) % 3);
                return IdleFrame();
        }
    }

    Sprite RubyWalkFrame()
    {
        if (walkSprites.Length != RubyWalkTimes.Length)
            return walkSprites[(int)(rubyWalkClock / Mathf.Max(0.01f, walkFrameTime)) % walkSprites.Length];
        float t = rubyWalkClock;
        for (int i = 0; i < RubyWalkTimes.Length; i++)
        {
            if (t < RubyWalkTimes[i]) return walkSprites[i];
            t -= RubyWalkTimes[i];
        }
        return walkSprites[0];
    }

    Sprite IdleFrame()
    {
        if (idleSprites == null || idleSprites.Length == 0) return Action(F_STAND);
        int n = idleSprites.Length;
        if (n == 1) return idleSprites[0];
        // edestakaisin: 0,1,...,n-1,n-2,...,1
        int period = 2 * n - 2;
        int i = (int)(animClock / idleFrameTime) % period;
        return idleSprites[i < n ? i : period - i];
    }

    Sprite Action(int index)
    {
        if (actionSprites == null || actionSprites.Length == 0) return null;
        return actionSprites[Mathf.Clamp(index, 0, actionSprites.Length - 1)];
    }

    // ---------------- Syöte (näppäimistö + peliohjain, pelaajakohtainen: CoopInput) ----------------

    Vector2 ReadMove() => CoopInput.Move(playerIndex);

    /// Liikesyöte (P1: näppäimistö + peliohjain), myös muiden skriptien käyttöön (esim. moottoripyörä).
    public static Vector2 ReadMoveInput() => CoopInput.Move(0);

    bool JumpPressed() => CoopInput.Jump(playerIndex);

    bool PunchPressed() => CoopInput.Punch(playerIndex);

    /// Lyöntinappi (J / ohjaimen vasen nappi), P1:n, myös muiden skriptien käyttöön (esim. prätkä).
    public static bool PunchInput() => CoopInput.Punch(0);

    // Juoksunapin pitoaika: ohjain voi välkyttää nappia (turbo / huono kontakti), jolloin juoksu pätkii; napin katkon alle 0,12 s ohitetaan.
    float runHeldUntil;
    bool RunHeld()
    {
        if (Scripted) return false;
        if (CoopInput.Run(playerIndex)) runHeldUntil = Time.unscaledTime + 0.12f;
        return Time.unscaledTime < runHeldUntil;
    }

    bool KickPressed() => CoopInput.Kick(playerIndex);

    bool SpecialPressed() => CoopInput.Special(playerIndex);   // erikoisliike R3:een (L-olkanappi on nosto/heitto)

    bool PushPressed() => CoopInput.Push(playerIndex);

    /// Puskunappi (U / ohjaimen RT), P1:n, myös muiden skriptien käyttöön (esim. prätkän kiihdytys).
    public static bool PushInput() => CoopInput.Push(0);

    bool CatchPressed() => CoopInput.Catch(playerIndex);

    bool throwQueued;
    float pickBufferUntil;

    /// Esineen poiminta (E / ohjaimen oikea nappi): pullot, pallot, keppi, tuoli, rengas, laatikot, pöydät ja telkkari.
    bool PickPressed() => CoopInput.Pick(playerIndex);   // nappia painettiin uudelleen jo noston aikana: heitto heti, kun esine on käsissä

    /// Nappausnappi (O / ohjaimen vasen liipaisin L2): vastaheiton kurotus; heittää myös kädessä olevan esineen. P1:n, myös muiden skriptien käyttöön.
    public static bool CatchInput() => CoopInput.Catch(0);

    bool BlockHeld() => CoopInput.Block(playerIndex);   // suojaus / parry: L1

    // ---------------- Apufunktiot ----------------

    /// Unity nimeää leikatut spritet "tiedosto_0", "tiedosto_1"... Järjestetään numeron mukaan,
    /// ettei raahausjärjestyksellä ole väliä (muuten _10 voisi tulla ennen _2).
    public static void SortByFrameNumber(Sprite[] sprites)
    {
        if (sprites == null) return;
        Array.Sort(sprites, (a, b) => FrameNumber(a).CompareTo(FrameNumber(b)));
    }

    static int FrameNumber(Sprite s)
    {
        if (s == null) return int.MaxValue;
        int u = s.name.LastIndexOf('_');
        return u >= 0 && int.TryParse(s.name.Substring(u + 1), out int n) ? n : 0;
    }

    static Sprite shadowSprite;
    /// Pehmeä varjosoikio. Luodaan kerran ja jaetaan kaikille (ei uutta tekstuuria jokaiselle esineelle).
    public static Sprite CreateShadowSprite()
    {
        if (shadowSprite != null) return shadowSprite;
        const int w = 64, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - d) * 3f) * 0.45f;
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
        tex.Apply();
        shadowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w, 0, SpriteMeshType.FullRect);
        return shadowSprite;
    }
}
