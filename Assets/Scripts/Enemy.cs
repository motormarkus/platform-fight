using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Beat 'em up -vihollinen: lähestyy pelaajaa, asettuu lyöntietäisyydelle ja lyö.
/// Ottaa osumia, kaatuu, nousee ylös ja kuolee. Puuttuvat animaatiot korvataan
/// väliaikaisesti idle-kuvalla (osuma = väläys ja tärinä, kaatuminen = kuvan kääntö).
/// </summary>
public class Enemy : MonoBehaviour, IBottleHolder
{
    public static readonly List<Enemy> All = new List<Enemy>();
    /// Viimeksi osuman saanut vihollinen (energiapalkkia varten).
    public static Enemy LastHit;
    public static float LastHitTime;

    public string displayName = "Kovis";
    [Tooltip("Iso vastus (Kovis): pelaajan vastaheitto on kuperkeikkaheitto, muille niskalenkki.")]
    public bool bigBody;
    [Tooltip("Heitettynä (iso vihu) kaataa tieltään muut vihut: vahinko.")]
    public int bowlDamage = 10;
    [Tooltip("Oma kuvasarja pelaajan kuperkeikkaheittoon (vihu_kuperkeikka.png, 8 kuvaa): 0 ote, 1 veto, 2 nosto jaloille, 3 lento, 4–7 alastulo selälleen.")]
    public Sprite[] flipThrownSprites;
    [Tooltip("Kuperkeikan lentokuvien määrä (kuvasta 3 alkaen). 1 = yksi lentokuva, jota kierretään (Kovis); useampi = kuvat piirretty valmiiksi pyörimään.")]
    public int flipFlightFrames = 1;
    public float flipFlightFrameTime = 0.05f, flipLandFrameTime = 0.08f;
    [Tooltip("Oma kuvasarja pelaajan niskalenkkiin (punk_niskalenkki.png, 8 kuvaa): 0 lyönti, 1 ote, 2 veto, 3 askel, 4 olan yli, 5 ylösalaisin, 6–7 alastulo selälleen.")]
    public Sprite[] headlockThrownSprites;
    [Tooltip("Niskalenkin lento ja alastulo (punk_niskalenkki_lento.png, 6 kuvaa): 0 ylösalaisin, 1 lento, 2 juuri ennen maata, 3 isku, 4 pomppu, 5 makaa.")]
    public Sprite[] headlockFlightSprites;
    [Tooltip("Polvi päähän (Skettari): otteessa 5 kuvaa (0 asento, 1 ote päästä, 2–3 kumarassa, 4 isku).")]
    public Sprite[] kneeHeldSprites;
    [Tooltip("Polven jälkeen: 0 horjahtaa, 1 lentää, 2 juuri ennen maata, 3 isku maahan, 4 maassa, 5… kierähdys ja makaa.")]
    public Sprite[] kneeFlightSprites;
    public bool HasKneeArt => kneeHeldSprites != null && kneeHeldSprites.Length >= 5 && kneeFlightSprites != null && kneeFlightSprites.Length >= 6;
    bool kneeMode;
    Sprite[] FlightSet => kneeMode ? kneeFlightSprites : headlockFlightSprites;

    [Header("Spritet (jos tyhjä, käytetään idleä)")]
    public Sprite[] idleSprites;
    [Tooltip("Rauhallinen asento ennen tappelua (esim. rokkimimmi tiskillä). Tyhjä = idleSprites.")]
    public Sprite[] calmIdleSprites; public bool calmIdleLoop;
    [Tooltip("Neutraali kävely ennen tappelua (esim. rokkimimmi kädet alhaalla). Tyhjä = tavallinen kävely.")]
    public Sprite[] calmWalkSprites;
    public float calmWalkFrameTime = 0.08f;
    [Tooltip("Ei käy päälle itsestään: herää, kun tämän säteen sisällä joku saa osuman (tappelu syntyy). 0 = ei käytössä.")]
    public float wakeOnFightRadius = 0f;
    public Sprite[] walkSprites;
    [Tooltip("Juoksukuvat. Jos puuttuvat, hahmo liikkuu vain kävelynopeudella.")]
    public Sprite[] runSprites;
    [Tooltip("Hengitys juoksun jälkeen: kun juokseva vihu pysähtyy odottamaan iskua, näytetään tämä kuvasarja kerran (esim. Lätkäfani huohottaa).")]
    public Sprite[] breathSprites;
    public float breathFrameTime = 0.05f;
    float breathStart = -99f; bool breathPrevRun;

    /// Juoksun jälkeinen hengitys: kuva tai null, kun hengitys ei ole käynnissä.
    Sprite BreathFrame()
    {
        bool runNow = moving && running;
        if (breathPrevRun && !moving) breathStart = Time.time;
        breathPrevRun = runNow;
        float t = Time.time - breathStart;
        if (moving || t < 0f || t >= breathSprites.Length * breathFrameTime) return null;
        return breathSprites[Mathf.Min((int)(t / Mathf.Max(0.01f, breathFrameTime)), breathSprites.Length - 1)];
    }
    public float runFrameTime = 0.066f;
    [Tooltip("Toinen lyöntisarja (esim. yläkoukku), valitaan satunnaisesti tavallisen lyönnin tilalle.")]
    public Sprite[] punch2Sprites;
    [Header("Tuplapotku")]
    public Sprite[] doubleKickSprites;
    [Range(0f, 1f)] public float doubleKickChance;
    public int doubleKickImpactFrame = 21, doubleKickDamage = 24;
    public float doubleKickFrameTime = 0.05f;
    public float doubleKickReach = 2.8f, doubleKickLaunchX = 14f, doubleKickLaunchUp = 6f;
    bool usingDoubleKick;
    public int punch2ImpactFrame = 5;
    public int punch2Damage = 14;
    public bool punch2Knockdown = true;
    [Tooltip("Toisen lyönnin lennätys (ylös, sivulle): vahva yläkoukku nostaa vastustajan korkealle.")]
    public float punch2LaunchUp = 0f, punch2LaunchX = 4f;
    [Range(0f, 1f)] public float punch2Chance = 0.3f;
    [Tooltip("Isku 2 on alakoukku: osuessaan lennättää pelaajan kattoon (Horhe). Torjuttavissa, vastaheitolla napattavissa.")]
    public bool punch2Uppercut;
    public float uppercutUp = 24f;
    [Header("Kolmas isku (esim. merirosvon kierrepotku)")]
    public Sprite[] punch3Sprites;
    public int punch3ImpactFrame = 8;
    public int punch3Damage = 20;
    public bool punch3Knockdown = true;
    public float punch3LaunchUp = 0f, punch3LaunchX = 5f;
    [Range(0f, 1f)] public float punch3Chance = 0f;
    [Tooltip("Vetoaika (iskua edeltävät kuvat), esim. pyörähdys ennen potkua.")]
    public float punch3WindupTime = 0.5f;
    public float punch3RecoverTime = 0.5f;
    public float punch3Reach = 2.4f;
    [Tooltip("Raskas isku (Koviksen haymaker): iso pysäytys, tärähdys ja kipinä osuessa, ei voi torjua.")]
    public bool punch3Heavy;
    [Tooltip("Kolmas isku on lyönti (ei potku): kaatavana napattavissa vastaheitolla.")]
    public bool punch3IsPunch;
    [Tooltip("Iskua 3 ei voi torjua (Horhen tuplanyrkkivasara), mutta sitä ei myöskään voi napata vastaliikkeellä kuten haymakeria.")]
    public bool punch3Unblockable;
    [Tooltip("Kolmas isku liukuu eteen vedon ja iskun ajan (yksikköä/s), esim. Horhen polvipotku. 0 = ei liukua.")]
    public float punch3Glide = 0f;
    [Tooltip("Juoksun päätteeksi liukuva polvi (taklaus): juoksee kohti ja liukuu polvi edellä, kaataa. Horhe.")]
    public bool runKneeTackle;
    bool runKnee; float nextRunKnee;
    [Tooltip("Lataus-grunt (soi vedon alussa) ja huuto/puhallus (soi heilautuksessa). Tyhjä = tavallinen hyökkäysääni.")]
    public AudioClip[] punch3WindupSounds, punch3SwingSounds;
    [Range(0f, 1f)] public float punch3Volume = 1f;
    bool usingPunch2, usingPunch3, running;

    [Header("Alakoukku (Rekkamies, kombon kirjain U): lennättää osuneen ruudun yläreunaan, kevyet (lightweight) yli ruudun")]
    public Sprite[] uppercutSprites;
    public int uppercutImpactFrame = 3;
    [Tooltip("Kuvakohtaiset kestot (koko sarja): veto ja palautus näytetään näiden suhteessa, skaalattuna veto- ja palautusaikaan (Horhe: nopea alku). Tyhjä = tasainen jako.")]
    public float[] uppercutTimes;
    public int uppercutDamage = 22;
    [Tooltip("Todennäköisyys, että tavallisen iskun tilalle tulee alakoukku (kombojen ulkopuolella).")]
    [Range(0f, 1f)] public float uppercutChance = 0f;
    public float uppercutReach = 2.4f, uppercutWindupTime = 0.5f, uppercutRecoverTime = 0.5f;
    [Tooltip("Heron lentonopeus ylös (24 = kattoon, kuten Horhe) ja muiden vihujen (21 = ruudun yläreunaan; kevyillä x1,6).")]
    public float uppercutHeroUp = 24f, uppercutLaunchUp = 21f, uppercutLaunchX = 1.5f;
    bool usingUppercut;
    [Tooltip("Alakoukku (ei kombossa) ladataan: pitkä lataus (uppercutChargeTime) ja humaus. Osuessaan heittää pelaajan kauas sivulle (uppercutChargeKnockX/Up), ei voi torjua eikä napata. Kombossa alakoukku on normaali.")]
    public bool uppercutCharged;
    public float uppercutChargeTime = 1.0f;
    public int uppercutChargedDamage = 26;
    [Tooltip("Ladatun alakoukun lennätys: vaakanopeus (28 = noin ruudun toiselle puolelle) ja nousu.")]
    public float uppercutChargeKnockX = 28f, uppercutChargeKnockUp = 13f;
    bool TimedUppercut => usingUppercut && !usingAlt && !ChargedUppercut && uppercutTimes != null && uppercutSprites != null && uppercutTimes.Length == uppercutSprites.Length && uppercutImpactFrame >= 1;
    bool ChargedUppercut => usingUppercut && uppercutCharged && comboSeq == null && !usingAlt;

    [Header("Kombot")]
    [Tooltip("Iskusarjat peräkkäin: J = lyönti, S = toinen isku (suora), P = vaihtoehtoinen (polvi), K = kolmas (kierrepotku). Esim. \"JSJ\".")]
    public string[] combos;
    [Tooltip("Kombot valitaan aina samassa järjestyksessä (A, B, C, D, A...) satunnaisen sijaan: pelaaja oppii rytmin.")] public bool comboInOrder; int comboOrderIdx;
    [Header("Lakinheitto (C) + suora (X)")] public Sprite[] capSprites, capCrossSprites;
    [Tooltip("Suoran jälkeen Lenkkari poimii lakin maasta (Resources/Lenkkari/nosto_NN); kuvat näytetään hitaammin kuin heitto ja lyönti.")]
    public float capPickFrameTime = 0.17f;
    static Sprite[] capPickShared; static bool capPickTried;
    Sprite[] CapPick
    {
        get
        {
            if (!capPickTried)
            {
                capPickTried = true;
                var l = new System.Collections.Generic.List<Sprite>();
                for (int i = 0; ; i++)
                {
                    var tx = Resources.Load<Texture2D>("Lenkkari/nosto_" + i.ToString("00"));
                    if (tx == null) break;
                    l.Add(Sprite.Create(tx, new Rect(0, 0, tx.width, tx.height), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect));
                }
                capPickShared = l.ToArray();
            }
            return capPickShared;
        }
    }
    /// Noston kuvan kesto: hidastuu loppua kohti (0,8 / 1,0 / 1,2 / 1,4 x capPickFrameTime).
    float lastCapThrow = -9f;
    [Tooltip("Lippiksen lentonopeus (yksikköä/s) ja kantama.")]
    public float capSpeed = 24f, capRange = 9f;
    /// Lippis lähtee heittokäden kohdalta (kuvan 2 asento) suoraan heroa kohti.
    void ThrowCap()
    {
        if (Time.time - lastCapThrow < 0.4f || body == null) return;
        lastCapThrow = Time.time;
        float sgn = facingRight ? 1f : -1f;
        Vector3 start = body.transform.TransformPoint(new Vector3(1.98f * (body.flipX ? -1f : 1f), 2.32f, 0f));
        CapProjectile.Spawn(this, player, start, transform.position.y, facingRight, capDamage, capSpeed, capRange, Mathf.Max(0.01f, body.transform.lossyScale.x) * 1.6f);
    }

    float CapPickFrameLen(int i) => capPickFrameTime * (0.8f + 0.2f * i);
    float CapPickTime { get { if (!(usingCapCross && Has(capCrossSprites)) || CapPick.Length == 0) return 0f; float t = 0f; for (int i = 0; i < CapPick.Length; i++) t += CapPickFrameLen(i); return t; } }
    int CapPickIndex(float t) { for (int i = 0; i < CapPick.Length; i++) { t -= CapPickFrameLen(i); if (t < 0f) return i; } return CapPick.Length - 1; }
    bool capTimingApplied;
    /// Lakki-liikkeen tahti: alku hitaammin, heitto ja suora nopeasti, nosto taas hitaasti (ei vaadi valikon ajoa).
    void ApplyCapTiming()
    {
        if (capTimingApplied || !Has(capSprites) || !Has(capCrossSprites)) return;
        capTimingApplied = true;
        capWindupTime = 0.3f; capRecoverTime = 0.10f; capCrossWindup = 0.05f; capCrossRecover = 0.2f;
    }
    public int capImpactFrame = 2, capCrossImpactFrame = 1, capDamage = 4, capCrossDamage = 12;
    public float capWindupTime = 0.3f, capRecoverTime = 0.2f, capReach = 4.5f, capCrossWindup = 0.1f, capCrossRecover = 0.45f;
    bool usingCap, usingCapCross;
    [Range(0f, 1f)] public float comboChance = 0f;
    [Tooltip("Kombon seuraavien iskujen vetoaika suhteessa normaaliin.")]
    public float comboWindupScale = 0.55f;
    [Tooltip("Tauko iskujen välissä kombossa (s).")]
    public float comboGap = 0.07f;
    [Tooltip("Jos > 0: seuraava kombon isku alkaa, kun tämä osuus edellisen iskun palautumisajasta on kulunut (esim. 0,97 = heti kun edellinen on valmis; korvaa comboGapin).")]
    [Range(0f, 1f)] public float comboRecoverFraction;
    string comboSeq; int comboPos;
    [Tooltip("Vuoroaan odottava lyö nopeammin, kun pelaaja on vieressä (0,35 s; muuten 0,6 s). Perääntymättömyys on kaikilla.")]
    public bool holdGround;
    [Tooltip("Kombo menee loppuun: tavallinen (kaatamaton) isku ei katkaise sitä, vain kaatava.")]
    public bool comboArmor;
    [Tooltip("Kombon haarniska vain tätä pidemmissä komboissa (iskujen määrä); 0 = kaikissa.")] public int comboArmorMinLength;
    [Tooltip("Tarttuminen, nosto ja heitto eivät katkea iskuihin (vahinko menee läpi, pomo).")]
    public bool grabArmor;
    [Tooltip("Väliaikainen: kirjoittaa Consoleen kombojen alun, jatkon ja katkeamisen syyn.")]
    public bool debugCombos;
    void ComboLog(string msg) { /* lokitus pois: kymmenet viholliset kirjoittivat Consoleen joka iskulla ja hidastivat editoria (piirakkasota) */ }
    bool ComboContinues => comboSeq != null && comboPos < comboSeq.Length - 1;

    [Header("Puhuen kävely (huuto, esim. \"tämä on ryöstö\")")]
    [Tooltip("Kävely suu liikkuen: samassa vaiheessa kuin walkSprites, käytetään huudon ajan.")]
    public Sprite[] walkTalkSprites;
    [Tooltip("Paikallaan puhuminen (suu liikkuu): näytetään lepokuvien sijaan repliikin ajan (Horhe).")]
    public Sprite[] idleTalkSprites;
    [Tooltip("Ilman huutoääniä: kauanko puhekävely kestää kerrallaan (s).")]
    public float talkDuration = 1.6f;
    float talkUntil;
    public Sprite[] punchSprites;
    public Sprite[] hurtSprites;
    public Sprite[] knockdownSprites;
    public Sprite[] getUpSprites;
    public float idleFrameTime = 0.26f;
    public float walkFrameTime = 0.13f;

    [Header("Viittaukset")]
    public SpriteRenderer body;
    public SpriteRenderer shadow;

    [Header("Herääminen")]
    [Tooltip("Vihollinen seisoo paikallaan, kunnes pelaaja tulee näin lähelle (yksikköä vaakasuunnassa).")]
    public float wakeDistance = 9f;
    [Tooltip("Rauhassa (ei hereillä, ei vaeltele) katsoo tähän suuntaan: 1 oikealle, -1 vasemmalle, 0 = ei pakoteta.")]
    public int calmFacing;

    [Header("Liike")]
    public float moveSpeedX = 2.2f;
    public float moveSpeedY = 1.4f;

    [Header("Hyökkäys")]
    [Tooltip("Etäisyys, jolta lyönti osuu (yksikköä).")]
    public float attackRange = 1.9f;
    [Tooltip("Kuinka lähellä syvyyssuunnassa pitää olla, jotta lyönti osuu.")]
    public float depthTolerance = 0.35f;
    public float attackCooldown = 1.6f;
    [Tooltip("Lyönnin veto taakse – pelaaja ehtii väistää tämän aikana.")]
    public float windupTime = 0.4f;
    public float punchActiveTime = 0.12f;
    public float punchRecoverTime = 0.4f;
    public int punchDamage = 8;
    [Tooltip("Lyöntianimaatiossa kuva, jossa käsi on täysin ojennettu (0 = ensimmäinen).")]
    public int punchImpactFrame = 3;
    [Tooltip("Kombon toinen osuma samassa lyöntisarjassa (esim. jab + suora). -1 = ei toista osumaa.")]
    public int secondImpactFrame = -1;
    [Tooltip("Toinen osuma vain tavallisessa lyöntisarjassa (ei toisessa/kolmannessa iskussa, esim. potkuissa).")]
    public bool secondImpactPunchOnly;
    [Tooltip("Toisen iskun (S) oma toinen osumakuva; ohittaa secondImpactFrame-arvon toisessa iskussa. -1 = ei.")]
    public int punch2SecondImpactFrame = -1;
    [System.Serializable]
    public class AltVariant
    {
        public string name; public Sprite[] sprites; public int impactFrame; public float frameTime = 0.04f;
        public int damage = 10; public float reach = 3f; public bool knockdown; public float knockSpeed = 6f, knockUp = 4f;
        [Tooltip("Lisäosumat: kuvien indeksit, joissa isku osuu uudelleen palautumisen aikana (viimeinen kaataa, muut kevyesti). hitAllAround: osuu myös vihun takana oleviin (pyörähdyspotku).")]
        public int[] extraImpacts; public bool hitAllAround;
        [Tooltip("Äänet, jotka soitetaan latauksen alussa (esim. erikoisliikkeen puhe). weight = arvonnan paino (1 = tavallinen, pienempi = harvinaisempi).")]
        public AudioClip[] windupSounds; public float weight = 1f;
        [Tooltip("Variantin oma syöksy (yksikköä/s), syöksyn kesto (s) ja hypyn korkeus; -1 = käytetään altLungeSpeed/altLungeTime/altJumpHeight-arvoja.")]
        public float lungeSpeed = -1f, lungeTime = -1f, jumpHeight = -1f;
        [Tooltip("Ylivoima: kun variantti on alkanut, mikään isku (kaatavakaan) ei katkaise sitä; vahinko menee silti läpi.")] public bool hyperArmor;
    }
    [Tooltip("Vaihtoehtoisen iskun (alt) variantit: jokaisella alt-iskulla arvotaan yksi (esim. polvipotku, etupotku, roundhouse). Tyhjä = käytetään altAttackSprites-kenttiä.")]
    public AltVariant[] altVariants;
    int[] altExtraImpactFrames; bool altHitAllAround, altExtraSoft, altExtraFinal; int altExtraDone;
    bool spinLogged;
    void LogSpin(string tag, bool hit)
    {
        if (displayName != "Lätkäfani" || player == null) return;
        Vector3 d = player.transform.position - transform.position;
        Debug.Log("[Pera] pyörähdys " + tag + ": " + (hit ? "OSUI" : "ohi") + " (dx " + d.x.ToString("0.0") + ", dy " + d.y.ToString("0.0") + ", ulottuvuus " + altReach.ToString("0.0") + ", syvyystoleranssi " + depthTolerance.ToString("0.0") + ", hero ilmassa " + player.AirHeight.ToString("0.0") + ")");
    }
    /// Kombon numeromerkki (0–9) valitsee tietyn alt-variantin (altVariants[n]) satunnaisen sijaan; kuluu yhdessä iskussa.
    int forcedAlt = -1;
    bool altHyperArmor; bool altBaseSaved; float baseAltLungeSpeed, baseAltLungeTime, baseAltJump;
    void ApplyAltVariant()
    {
        float total = 0f; foreach (var w in altVariants) total += Mathf.Max(0f, w.weight);
        float roll = Random.value * total; var v = altVariants[0];
        foreach (var w in altVariants) { roll -= Mathf.Max(0f, w.weight); if (roll <= 0f) { v = w; break; } }
        if (forcedAlt >= 0 && forcedAlt < altVariants.Length) v = altVariants[forcedAlt];
        forcedAlt = -1;
        altHyperArmor = v.hyperArmor; if (!altBaseSaved) { altBaseSaved = true; baseAltLungeSpeed = altLungeSpeed; baseAltLungeTime = altLungeTime; baseAltJump = altJumpHeight; }
        altLungeSpeed = v.lungeSpeed >= 0f ? v.lungeSpeed : baseAltLungeSpeed; altLungeTime = v.lungeTime >= 0f ? v.lungeTime : baseAltLungeTime; altJumpHeight = v.jumpHeight >= 0f ? v.jumpHeight : baseAltJump;
        altAttackSprites = v.sprites; altImpactFrame = v.impactFrame; altAnimationFrameTime = v.frameTime; altDamage = v.damage; altReach = v.reach;
        altKnockdown = v.knockdown || v.hitAllAround; altKnockSpeed = v.hitAllAround ? Mathf.Max(v.knockSpeed, 8f) : v.knockSpeed; altKnockUp = v.hitAllAround ? Mathf.Max(v.knockUp, 5f) : v.knockUp; altExtraWindup = 0f;   // pyörähdyspotku kaataa heti ensimmäisestä osumasta (hero ja vihut); myöhemmät osumat kaatumiseen eivät enää uppoa
        altExtraImpactFrames = v.extraImpacts; altHitAllAround = v.hitAllAround; altExtraDone = 0;
        altWindupSounds = v.windupSounds;
        spinLogged = false;
        if (displayName == "Lätkäfani") Debug.Log("[Pera] potku: " + v.name + " (" + (v.sprites != null ? v.sprites.Length : 0) + " kuvaa, paino " + v.weight + ")");
    }
    int SecondFrame => usingPunch2 && punch2SecondImpactFrame > 0 ? punch2SecondImpactFrame : secondImpactFrame;
    bool secondHitDone;

    [Header("Toinen hyökkäys (esim. pusku) – vapaaehtoinen")]
    public Sprite[] altAttackSprites;
    [Tooltip("Kuva, jossa isku osuu (0 = ensimmäinen).")]
    public int altImpactFrame = 4;
    public int altDamage = 12;
    [Tooltip("Kuinka usein toista hyökkäystä käytetään (0–1).")]
    [Range(0f, 1f)] public float altChance = 0.35f;
    [Tooltip("Veto kestää tämän verran pidempään (pelaaja ehtii väistää).")]
    public float altExtraWindup = 0.15f;
    [Tooltip("Ulottuvuus (pusku syöksyy pidemmälle kuin lyönti).")]
    public float altReach = 2.3f;
    [Tooltip("Askel eteenpäin jokaisessa iskussa (yksikköä/s, 0 = ei): vetovaiheen jälkipuoliskolla ja iskuhetkellä, kunnes ollaan lähellä kohdetta.")]
    public float strikeStep = 0f;
    [Tooltip("Alakoukun liuku eteen (yksikköä/s) latauksen loppuosan aikana; 0 = käytetään strikeStep-arvoa. Pysähtyy kohteen eteen.")]
    public float uppercutStep = 0f;
    /// Polvipotkun liuku eteen (Horhe): pysähtyy, kun pelaaja on jo polven ulottuvilla.
    void Punch3Glide(float dt)
    {
        Transform tt = enemyTarget != null ? enemyTarget.transform : player != null ? player.transform : null;
        if (tt != null && Mathf.Abs(tt.position.x - transform.position.x) < 0.75f) return;
        Move(new Vector2((facingRight ? 1f : -1f) * (runKnee ? 8.5f : punch3Glide) * dt, 0f));   // juoksupolvi liukuu juoksuvauhdilla
    }

    void StrikeStep(float dt)
    {
        float step = usingUppercut && !usingAlt && uppercutStep > 0f ? uppercutStep : strikeStep;   // alakoukulla oma liuku eteen (Tankki-Tony)
        if (step <= 0f) return;
        Transform tt = enemyTarget != null ? enemyTarget.transform : player != null ? player.transform : null;
        if (tt == null || Mathf.Abs(tt.position.x - transform.position.x) < 1.4f) return;
        Move(new Vector2((facingRight ? 1f : -1f) * step * dt, 0f));
    }
    [Tooltip("Toisen hyökkäyksen syöksy eteen (yksikköä/s). 0 = ei syöksyä. Syöksy pysähtyy osumaan.")]
    public float altLungeSpeed = 0f;
    [Tooltip("Kuinka kauan syöksy kestää (s). Hyökkäys on aktiivinen koko syöksyn ajan.")]
    public float altLungeTime = 0.25f;
    [Tooltip("Toinen hyökkäys hypyllä (esim. hyppypotku): hypyn korkeus yksikköinä (0 = ei hyppyä).")]
    public float altJumpHeight = 0f;

    [Tooltip("Tavallinen lyönti kaataa pelaajan (pomon isku ylhäältä).")]
    public bool punchKnockdown;
    [Tooltip("Lyönnin osuessa maahan kamera tärähtää (voimakkuus). 0 = ei.")]
    public float punchShake = 0f;
    [Tooltip("Toinen hyökkäys kaataa pelaajan (taklaus): lento taaksepäin.")]
    public bool altKnockdown;
    [Tooltip("Toista hyökkäystä ei voi torjua (esim. samoalaisen taklaus).")]
    public bool altUnblockable;
    [Tooltip("Vaihtoehtoinen isku kaataa vain kevyet vihut (ei isoja: Kovis, portsari, rosvo…); pelaajaan normaalisti.")]
    public bool altKnockdownLightOnly;
    [Header("Tappelu muita vastaan (peltihalli: motoristit, rokkimimmit, puliukko)")]
    [Tooltip("Valitsee kohteekseen lähimmän toisen ryhmän tappelijan (ruudulla), kunnes hero tulee aivan viereen.")]
    public bool brawlsWithOthers;
    [Tooltip("Ryhmä: saman ryhmän tappelijat eivät lyö toisiaan. Tyhjä = lyö kaikkia (puliukko).")]
    public string brawlGroup = "";
    [Tooltip("Hero ohittaa muiden kohteet, kun hän on tätä lähempänä (etäisyys x + 2 × y).")]
    public float brawlHeroPriority = 2.5f;

    [Header("Tepastelu ennen tappelua")]
    [Tooltip("Hereillä vasta, kun tappelu alkaa (BouncerSquad herättää); siihen asti tepastelee välillä wanderMinX…wanderMaxX.")]
    public bool joinsFightWhenSquadComes;
    public float wanderMinX, wanderMaxX;
    [Tooltip("Ennen heräämistä katse: 1 = oikealle, -1 = vasemmalle, 0 = ei väliä (esim. baarin asiakkaat katsovat baarin perälle eivätkä ovelle).")]
    public int idleFacing;
    float wanderTarget, wanderPause;
    public float altKnockSpeed = 7f, altKnockUp = 6f;
    [Tooltip("Rynnäkkö: toinen hyökkäys aloitetaan jo näin kaukaa (x), ja syöksy kantaa pelaajaan asti. 0 = ei käytössä.")]
    public float chargeRange = 0f;
    [Tooltip("Rynnäkkö aloitetaan aikaisintaan tältä etäisyydeltä (lähempänä lyö tavallisesti).")]
    public float chargeMinRange = 2.6f;
    [Tooltip("Rynnäkkö jatkuu ohi mentyään ruudun reunaan asti (Metsuri juoksee ruudun päästä päähän) ja hakeutuu pelaajan syvyydelle.")]
    public bool chargeToEdge;
    [Tooltip("Juoksee (juoksukuvat ja runSpeedMultiplier), kun kohde on tämän kauempana. Oletus 3,5; Metsuri juoksee lähes koko ajan.")]
    public float runDistance = 3.5f;
    [Tooltip("Pomo katkaisee pelaajan kombon: vatsatöytäisy- ja yleinen vastaisku toimivat myös, kun pelaaja on lyöntisarjan keskellä (muuten lyöntisarja nollaa laskurin ja vihua voi hakata loputtomiin).")]
    public bool breaksCombos;
    [Tooltip("Ahdistus: pelaaja on 'nurkassa', kun hän on näin lähellä ruudun tai alueen reunaa ja vihu on hänen ja kentän keskustan puolella. Silloin rynnäkkö ja taklaus tulevat paljon useammin, myös lähietäisyydeltä. 0 = ei käytössä.")]
    public float corneredRange = 0f;
    [Tooltip("Rynnäkkö (chargeRange > 0) voi laueta myös vierestä tällä todennäköisyydellä (esim. prätkäjätkän hyppylyönti).")]
    [Range(0f, 1f)] public float altNearChance = 0f;
    [Tooltip("Toisen hyökkäyksen veto ja palautus kerrotaan tällä (0.5 = kaksi kertaa nopeampi).")]
    public float altTimeScale = 1f;
    [Tooltip("Vaihtoehtoisen iskun ruutuaika. 0 = tavallinen iskun ajoitus.")]
    public float altAnimationFrameTime;

    [Header("Tynnyrit (pomo)")]
    [Tooltip("Hakee lähellä olevan tynnyrin ja heittää sen pelaajaa kohti (heittokuvat: 2–3 nosto, 4 veto, 5 heitto, 7 jälkeen).")]
    public bool throwsBarrels;
    [Tooltip("Lyö tynnyrin lentoon (Metsuri): hakee tynnyrin, menee sen taakse pelaajasta katsoen ja lyö sen vierimään pelaajaa kohti (ei nosta käsiin). Vaatii throwsBarrels.")]
    public bool punchesBarrels;
    Crate barrelPunchTarget;   // tynnyri, joka lyödään vierimään iskun osuessa
    [Tooltip("Heittää myös pöytiä (Rekkamies): hakee lähimmän ehjän pöydän ja heittää sen samoilla nosto- ja heittokuvilla (grabSprites). Pienempiä esineitä ei heitetä.")]
    public bool throwsTables;
    public float tableRange = 7f;
    [Tooltip("Kävely nostettu (pöytä tai vihu) pään yllä (Rekkamies): kantaa heroa kohti ja heittää vasta lähempää. Tyhjä = heittää heti noston jälkeen.")]
    public Sprite[] carryWalkSprites;
    public float carryWalkFrameTime = 0.0417f, carryWalkSpeedMul = 0.85f, carryThrowRange = 6f, carryWalkMaxTime = 4f;
    [Tooltip("Voi napata ja heittää heron (Kovis). Pois = heittää vain vihuja (Rekkamies).")]
    public bool grabsHero = true;
    [Tooltip("Heittää vain kevyitä vihuja (ei isoja: Kovis, samoalainen, portsari, puliukko, pomot).")]
    public bool grabsLightOnly;
    public float barrelThrowSpeed = 16f, barrelThrowUp = 4f;
    public int barrelDamage = 20;
    [Tooltip("Kuinka usein (1/s) tynnyriä lähdetään hakemaan, kun pelaaja on kaukana.")]
    public float barrelRate = 0.35f;

    [Header("Pullot (punkkari)")]
    [Tooltip("punk_pullo.png: 13 kuvaa (ThrowPose: 1–5 nosto, 6–7 veto, 9 heitto, 10–12 paluu). Tyhjä = ei hae pulloja.")]
    public Sprite[] bottleSprites;
    [Tooltip("Oma käden paikka kuvissa (x, y yksikköä jalkojen keskeltä, kallistus, w = 1 kun esine kädessä); 13 alkiota. Tyhjä = punkkarin oletukset (ThrowPose).")]
    public Vector4[] bottleGrips;
    [Tooltip("Kuinka usein (1/s) lähdetään hakemaan lattialla olevaa ehjää pulloa, kun pelaaja ei ole aivan vieressä.")]
    public float bottleRate = 0.3f;
    Bottle targetBottle, heldBottle;
    float bottleRunTime;
    bool bottleThrown;
    bool HasBottleSprites => bottleSprites != null && bottleSprites.Length >= 13;

    [Header("Kaikkien kimppuun (portsari)")]
    [Tooltip("Hyökkää lähimmän kimppuun: pelaaja tai muut vihut (ei omiaan). Lyödyt vihut lyövät takaisin.")]
    public bool fightsEveryone;
    [Tooltip("Tavallinen vihu käy myös kaikkien kimppuun käyvien (fightsEveryone: puliukko, prätkäjätkä) kimppuun, ei omiensa.")]
    public bool huntsBrawlers;
    [Tooltip("Liittolainen (esim. laivan seilori): taistelee vain muita vihuja vastaan, ei koskaan pelaajaa. Muut vihut hyökkäävät myös liittolaisten kimppuun.")]
    public bool ally;
    [Tooltip("Huudot (portsari: poke1, poke2), joita sanotaan välillä tappelun aikana. Vain yksi kerrallaan koko pelissä.")]
    public AudioClip[] tauntSounds;
    [Tooltip("Repliikit, joita sanotaan vain rauhassa ennen tappelua (idlessä), ei tappelun aikana.")]
    public AudioClip[] calmTauntSounds;
    [Tooltip("Repliikit, joita sanotaan vain tappelun aikana, ei idlessä (Regina: taistelu speak).")]
    public AudioClip[] fightTauntSounds;
    [Tooltip("Heiton ääni (hönkäys): soi, kun vihu alkaa nostaa kohdetta heitettäväksi.")]
    public AudioClip[] throwSounds;
    [Tooltip("Puhuu repliikkejään (tauntSounds) myös rauhassa, ennen kuin tappelu alkaa.")]
    public bool talksWhenCalm;
    [Tooltip("Jos ruudulla on useita samanlaisia hahmoja (sama displayName), vain yksi niistä puhuu omia repliikkejään.")]
    public bool oneSpeakerPerKind = true;
    [HideInInspector] public bool tauntNoRepeat = true;   // Horhe: repliikit täysin satunnaisesti
    [Tooltip("Avokämmenläimäys: soi, kun tämän vihun isku osuu tai torjutaan (puliukko, Horhen läpsyt).")]
    public AudioClip[] slapSounds;
    [Tooltip("Kaikki tavalliset iskut ovat läpsyjä (puliukko); muuten läimäys vain läpsykombossa.")]
    public bool punchesAreSlaps;
    [HideInInspector] public bool hammerArt;   // Horhe: vasaran nosto näytetään selvästi
    [Tooltip("Lento- ja kaatumishuuto (launchVoice, fallVoice) soitetaan puheena: ei vaimene väkijoukon rajoittimessa. Rusty aina.")]
    public bool shoutsAsSpeech;
    bool ShoutIsSpeech => shoutsAsSpeech || displayName == "Rusty";
    [Tooltip("Oma ääni kaatuessa ja ylös noustessa (Horhe).")]
    public AudioClip fallVoice, getUpVoice;
    [Tooltip("Ylösnousuäänen todennäköisyys ja vähimmäisväli (s): harvemmin, ettei toista itseään.")]
    public float getUpVoiceChance = 1f, getUpVoiceGap = 0f;
    float nextGetUpVoice;
    [Tooltip("Toinen ylösnousuääni: arvotaan getUpVoicen kanssa (tyhjä = vain getUpVoice).")]
    public AudioClip getUpVoiceAlt;
    [Tooltip("Ylösnousuäänet listana (arvotaan): korvaa getUpVoice/getUpVoiceAlt-parin, jos ei tyhjä (Regina: 3 ääntä).")]
    public AudioClip[] getUpVoices;
    [Tooltip("Toinen kaatumisääni: arvotaan fallVoicen kanssa (tyhjä = vain fallVoice).")]
    public AudioClip fallVoiceAlt;
    [Range(0f, 1f)] public float fallVoiceVolume = 1f, altWindupVolume = 1f, altSwingVolume = 1f, deathVoiceVolume = 1f, launchVoiceVolume = 1f;
    public float tauntVolume = 1f;
    [Tooltip("Satunnainen huuto vain, kun hero on tätä kauempana (0 = aina). Ei puhu heron naamalle.")]
    public float tauntMinDistance = 0f;
    [Tooltip("Todennäköisyys huutaa kerran herätessä eli ruudulle tullessa, ennen tappelua (0–1).")]
    [Range(0f, 1f)] public float tauntOnWakeChance = 0f;
    [Tooltip("Tauko huutojen välillä (s, satunnainen väliltä).")]
    public Vector2 tauntPause = new Vector2(4f, 9f);
    static float nextTauntTime;
    float ownNextTaunt; bool ownTauntTimer;   // oma puhevuoro (Pera): ei jaa muiden kanssa yhtä aikaa puhuvien vuoroa
    float NextTaunt { get => ownTauntTimer ? ownNextTaunt : nextTauntTime; set { if (ownTauntTimer) ownNextTaunt = value; else nextTauntTime = value; } }
    /// Siirtää seuraavaa repliikkiä (esim. amatsoni ei puhu taistelupuheitaan suudelman aikana).
    public void DelayTaunt(float seconds) { NextTaunt = Mathf.Max(NextTaunt, Time.time + seconds); }
    static int lastTaunt = -1;
    Enemy enemyTarget;          // toinen vihu, jota jahdataan (portsari tai kosto)
    public Enemy TargetEnemy => enemyTarget;   // aivot (Amatsoni) voivat napata sen
    float grudgeUntil, retargetTime;

    [Header("Taktiikka")]
    [Tooltip("Kaukana pelaajasta liikutaan näin paljon nopeammin (juoksu).")]
    public float runSpeedMultiplier = 1.3f;
    [Tooltip("Kuinka usein lähin vihu kiertää pelaajan selän taakse (0–1).")]
    [Range(0f, 1f)] public float flankChance = 0.25f;
    [Tooltip("Iskun jälkeen todennäköisyys kiertää heron selän taakse ja iskeä heti uudestaan (Punkkari).")]
    [Range(0f, 1f)] public float postHitFlankChance = 0f;
    bool forcedFlank;
    [Tooltip("Kierrettäessä kaarretaan syvyyssuunnassa näin kauas pelaajan ohi.")]
    public float flankArcDepth = 1.3f;
    [Tooltip("Kuinka usein hyökkäyksen jälkeen perääntyy hetkeksi (0–1).")]
    [Range(0f, 1f)] public float retreatChance = 0.2f;
    public float retreatTime = 0.7f;

    [Header("Torjunta (vapaaehtoinen)")]
    [Tooltip("Torjuntakuvat: 0 suoja ylös, 1 torjunta, 2 paluu. Jos tyhjä, käytetään idle-kuvaa.")]
    public Sprite[] blockSprites;
    [Tooltip("Kuinka usein edestä tuleva isku torjutaan (0–1). 0 = ei torju koskaan.")]
    [Range(0f, 1f)] public float blockChance = 0f;
    [Tooltip("Montako iskua peräkkäin voi torjua; seuraava menee läpi.")]
    public int maxBlocksInRow = 2;
    public float blockTime = 0.35f;
    [Tooltip("Voi torjua myös osuman saatuaan (kesken pelaajan kombon), esim. välipomo.")]
    public bool guardWhenHurt;

    [Header("Heitto (vapaaehtoinen): tarttuu, nostaa pään yli ja heittää taakse")]
    [Tooltip("8 kuvaa: 0 kurotus, 1 ote, 2–4 nosto, 5–6 heitto, 7 asento heiton jälkeen (katsoo heittosuuntaan).")]
    public Sprite[] grabSprites;
    [Tooltip("Ajastettu heittosarja (Horhe): kuvakohtaiset kestot. Tarttuminen kuvan grabCatchFrame alussa, irrotus kuvan grabReleaseFrame alussa; "
           + "hero pidetään rinnalla, kääntö ja matala viskaus selän taakse, hero liukuu lattiaa pitkin. Tyhjä = tavallinen 8 kuvan heitto.")]
    public float[] grabTimes;
    public int grabCatchFrame = 5, grabReleaseFrame = 16, grabTurnFrame = 10;
    [Header("Ote ja turpaanveto (Horhe): kurotus, rinnuksista kiinni, iskuja takakädellä, viimeinen kaataa")]
    [Tooltip("0 kurotus, 1 avoin käsi, 2 ote, 3 pito, 4 käsi taakse, 5 isku, 6 isku perillä")]
    public Sprite[] clinchSprites;
    [Range(0f, 1f)] public float clinchChance = 0.35f;
    public int clinchHits = 3, clinchDamage = 7, clinchFinalDamage = 12;
    public float clinchReach = 2.1f;        // käden mitta: pelaaja otteessa tämän verran edessä
    public float clinchReachTime = 0.34f, clinchHitTime = 0.42f;
    public float clinchLaunchX = 8f, clinchLaunchUp = 5f;
    [Header("Läpsykombo (Horhe): sekunnin lataus, sitten nopeat läpsyt vuorokäsin eteenpäin astuen; vain suojaus auttaa")]
    [Tooltip("0 takakäsi taakse, 1 takakäsi ylös, 2–3 takakäden läpsy; 4–5 etukäsi ylös, 6–7 etukäden läpsy")]
    public Sprite[] slapSprites;
    [Range(0f, 1f)] public float slapChance = 0.25f;
    public int slapCount = 10, slapDamage = 3, slapFinalDamage = 10;
    public float slapWindup = 1.0f, slapTime = 0.2f, slapStep = 0.16f, slapReach = 2.2f;
    [Tooltip("Läpsykombo liukuu tasaisesti eteenpäin koko sarjan ajan (Horhe: slapStep per läpsy).")]
    public bool slapGlide;
    [Tooltip("Suojan murto: näin monen torjutun läpsyn jälkeen suoja murtuu (hero horjuu) ja loput läpsyt osuvat. 0 = ei murru.")]
    public int slapGuardBreak;
    [Tooltip("Läpsykombon latauksen ääni (tyhjä: punch3WindupSounds).")]
    public AudioClip[] slapWindupSounds;
    [Tooltip("Nauru, kun tämä vihu (tai kuka tahansa lähellä) kaataa heron.")]
    public AudioClip heroDownLaugh;
    public float winVolume = 1f, burstVolume = 1f;
    [Tooltip("Avunhuuto, kun energiaa on jäljellä kolmannes: kutsuu kaksi portsaria.")]
    public AudioClip helpShout;
    public int helpBouncers = 2;
    bool heroWasFloored, helpCalled;
    float nextHeroLaugh;
    [Header("Esineen heitto (Horhe: kultaharkko taskusta, pään korkeudelta suoraan eteen)")]
    [Tooltip("0 asento, 1 taskusta, 2 veto taakse, 3 heilautus, 4 irrotus (tyhjä käsi), 5–6 palautus")]
    public Sprite[] barThrowSprites;
    public Sprite barSprite;
    [Range(0f, 1f)] public float barThrowChance = 0.5f;
    public float barThrowMinRange = 3.2f, barThrowMaxRange = 11f, barThrowCooldown = 4f;
    public int barDamage = 16;
    static readonly float[] BarThrowTimes = { 0.06f, 0.09f, 0.13f, 0.05f, 0.2f, 0.1f, 0.12f };   // nopea: harkko lähtee n. 0,33 s
    [Tooltip("Heittokuvien kestot (s), yksi per kuva. Tyhjä = vanha 7 kuvan ajoitus.")]
    public float[] barThrowTimes;
    [Tooltip("Kuva, jonka alussa harkko lähtee kädestä (vanhassa 7 kuvan sarjassa 4).")]
    public int barReleaseFrame = 4;
    [Tooltip("Harkon lähtöpiste: x eteenpäin ja korkeus (yksikköä) hahmon jalkojen kohdasta.")]
    public Vector2 barSpawnOffset = new Vector2(1.1f, 2.7f);
    float nextBarThrow;

    [Header("Rengas (Romuukko)")]
    [Tooltip("Rengas kädessä: idle, kävely ja juoksu vaihtuvat näihin, ja rengas voidaan heittää matkan päästä (heittokuvat: viimeinen kuva jää).")]
    public Sprite[] tireIdleSprites, tireWalkSprites, tireRunSprites, tireThrowSprites;
    public Sprite tireAirSprite, tireFloorSprite, tireRollingSprite;
    public bool startsWithTire;
    [Tooltip("Heittokuvien kestot (s) ja kuva, jonka alussa rengas lähtee kädestä.")]
    public float[] tireThrowTimes = { 0.12f, 0.1f, 0.1f, 0.1f, 0.08f, 0.08f, 0.05f, 0.2f, 0.2f };
    public int tireReleaseFrame = 7;
    [Range(0f, 1f)] public float tireThrowChance = 0.6f;
    public float tireThrowMinRange = 3f, tireThrowMaxRange = 10f, tireThrowCooldown = 2f;
    public int tireDamage = 18;
    [Tooltip("Heiton tai pudotuksen jälkeen uusi rengas käteen näin monen sekunnin kuluttua, kun hero on kaukana (0 = ei uutta).")]
    public float tireRearmTime = 15f;
    bool hasTire, usingTireThrow;
    float tireRearmAt;
    Sprite[] origIdle, origWalk, origRun;
    float origRunTime;

    bool HasTireArt => Has(tireThrowSprites) && Has(tireIdleSprites) && tireAirSprite != null;
    static bool KeepsTire(State s) => s == State.Idle || s == State.Chase || s == State.BarThrow || s == State.Recover;

    void SetTire(bool on)
    {
        if (on == hasTire || !HasTireArt) return;
        if (on)
        {
            origIdle = idleSprites; origWalk = walkSprites; origRun = runSprites;
            idleSprites = tireIdleSprites;
            if (Has(tireWalkSprites)) walkSprites = tireWalkSprites;
            if (Has(tireRunSprites)) runSprites = tireRunSprites;
        }
        else { idleSprites = origIdle; walkSprites = origWalk; runSprites = origRun; }
        hasTire = on;
    }

    /// Rengas pois käsistä (hyökkäys, osuma tms.): putoaa maahan.
    void DropTire()
    {
        if (!hasTire) return;
        SetTire(false);
        tireRearmAt = Time.time + tireRearmTime;
        float d = facingRight ? 1f : -1f;
        ThrownTire.SpawnDropped(tireAirSprite, transform.position + new Vector3(d * 0.5f, -0.02f, 0f), 1.3f, d, tireFloorSprite, tireRollingSprite);
    }

    [Header("Ständi (Melvin)")]
    [Tooltip("Ständi kädessä: idle/kävely/juoksu/osuma ja hyökkäykset (swingi = yläisku, taklaus = rynnäkkö) vaihtuvat ständikuviin, kunnes vihu kaatuu; silloin ständi putoaa ja tavalliset (ständittömät) iskut palaavat.")]
    public bool startsWithStand;
    public Sprite[] standIdle, standWalk, standRun, standHurt, standSwing, standTackle;
    public Sprite standAirSprite;
    [Tooltip("Pudonneen ständin koko (1 = kuvan oma koko).")] public float standDropScale = 0.4f;
    [Tooltip("Idle ilman ständiä: käytetään kun ständi on pudonnut (jos tyhjä, jää ständillinen idle).")] public Sprite[] noStandIdle, noStandWalk, noStandRun;
    public int standSwingImpact = 10, standSwingDamage = 24, standTackleImpact = 12, standTackleDamage = 22;
    public float standSwingWindup = 0.45f, standSwingRecover = 0.5f, standSwingStep = 1.5f, standSwingReach = 3f;
    public float standTackleFrameTime = 0.035f, standTackleLunge = 10f, standTackleLungeTime = 0.4f, standTackleReach = 3.2f, standTackleKnockSpeed = 14f, standTackleKnockUp = 3f;
    public float standChargeRange = 14f, standChargeMinRange = 3.5f, standTackleNearChance = 0.3f;
    public AudioClip[] standHitSounds;
    bool hasStand;
    Sprite[] stIdle, stWalk, stRun, stHurt, stUpper, stAlt; int stUpImpact, stAltImpact, stUpDamage, stAltDamage; float stUpWind, stUpRec, stUpChance, stUpStep, stUpReach, stAltFrame, stAltReach, stAltKS, stAltKU, stAltLunge, stAltLungeTime, stAltChance, stAltNear, stCharge, stChargeMin, stAttackSoundChance;
    bool stAltKnock; AudioClip[] stAttackSounds; AltVariant[] stAltVariants;
    void SetStand(bool on)
    {
        if (on == hasStand || !Has(standIdle) || !Has(standSwing) || !Has(standTackle)) return;
        if (on)
        {
            stIdle = idleSprites; stWalk = walkSprites; stRun = runSprites; stHurt = hurtSprites;
            stUpper = uppercutSprites; stUpImpact = uppercutImpactFrame; stUpDamage = uppercutDamage; stUpWind = uppercutWindupTime; stUpRec = uppercutRecoverTime; stUpChance = uppercutChance; stUpStep = uppercutStep; stUpReach = uppercutReach;
            stAlt = altAttackSprites; stAltImpact = altImpactFrame; stAltDamage = altDamage; stAltFrame = altAnimationFrameTime; stAltReach = altReach; stAltKS = altKnockSpeed; stAltKU = altKnockUp; stAltLunge = altLungeSpeed; stAltLungeTime = altLungeTime; stAltChance = altChance; stAltNear = altNearChance; stCharge = chargeRange; stChargeMin = chargeMinRange; stAltKnock = altKnockdown; stAltVariants = altVariants;
            stAttackSounds = attackSounds; stAttackSoundChance = attackSoundChance;
            idleSprites = standIdle; if (Has(standWalk)) walkSprites = standWalk; if (Has(standRun)) runSprites = standRun; if (Has(standHurt)) hurtSprites = standHurt;
            uppercutSprites = standSwing; uppercutImpactFrame = standSwingImpact; uppercutDamage = standSwingDamage; uppercutWindupTime = standSwingWindup; uppercutRecoverTime = standSwingRecover; uppercutChance = 1f; uppercutStep = standSwingStep; uppercutReach = standSwingReach;
            altVariants = null; altAttackSprites = standTackle; altImpactFrame = standTackleImpact; altDamage = standTackleDamage; altAnimationFrameTime = standTackleFrameTime; altReach = standTackleReach; altKnockdown = true; altKnockSpeed = standTackleKnockSpeed; altKnockUp = standTackleKnockUp;
            altLungeSpeed = standTackleLunge; altLungeTime = standTackleLungeTime; altChance = 0.9f; altNearChance = standTackleNearChance; chargeRange = standChargeRange; chargeMinRange = standChargeMinRange;
            if (standHitSounds != null && standHitSounds.Length > 0) { attackSounds = standHitSounds; attackSoundChance = 1f; }
        }
        else
        {
            idleSprites = Has(noStandIdle) ? noStandIdle : stIdle; walkSprites = Has(noStandWalk) ? noStandWalk : stWalk; runSprites = Has(noStandRun) ? noStandRun : stRun; hurtSprites = stHurt;
            uppercutSprites = stUpper; uppercutImpactFrame = stUpImpact; uppercutDamage = stUpDamage; uppercutWindupTime = stUpWind; uppercutRecoverTime = stUpRec; uppercutChance = stUpChance; uppercutStep = stUpStep; uppercutReach = stUpReach;
            altAttackSprites = stAlt; altImpactFrame = stAltImpact; altDamage = stAltDamage; altAnimationFrameTime = stAltFrame; altReach = stAltReach; altKnockSpeed = stAltKS; altKnockUp = stAltKU; altLungeSpeed = stAltLunge; altLungeTime = stAltLungeTime; altChance = stAltChance; altNearChance = stAltNear; chargeRange = stCharge; chargeMinRange = stChargeMin; altKnockdown = stAltKnock; altVariants = stAltVariants;
            attackSounds = stAttackSounds; attackSoundChance = stAttackSoundChance;
        }
        hasStand = on;
    }
    /// Ständi pois käsistä (kaatuminen, heitto tms.): putoaa maahan.
    void DropStand()
    {
        if (!hasStand) return;
        SetStand(false);
        if (standAirSprite != null)
        {
            float d = facingRight ? 1f : -1f;
            var dropped = ThrownTire.SpawnDroppedProp(standAirSprite, transform.position + new Vector3(d * 0.5f, -0.02f, 0f), 1.3f, d);   // makaa hetken, välkkyy ja häviää
            if (dropped != null && dropped.body != null) dropped.body.transform.localScale = Vector3.one * standDropScale;
        }
    }
    // Saattue (Don + Tankki-Tonyt): vartijat suojaavat johtajaa, johtaja pysyy vartijoiden takana kunnes ne kaatuvat
    [Header("Saattue")] public Enemy guardOf; public Enemy[] guards; public float escortShieldDist = 2.4f, escortFightRange = 6.5f, escortStandoff = 8f;
    bool escortMoving;
    [Tooltip("Johtajan käsky vartijoille: soitetaan kerran, kun vartijat lähtevät taistelemaan pelaajaa vastaan.")] public AudioClip commandVoice; bool commandPlayed;
    void PlayCommand() { if (commandPlayed || commandVoice == null || audioSource == null || IsDead) return; commandPlayed = true; audioSource.PlayOneShotLeveled(commandVoice, 1f); }
    bool EscortStep(float dt)
    {
        Vector3 p = player.transform.position, me = transform.position;
        Vector2 spot; float startD, stopD;
        if (guardOf != null && !guardOf.IsDead)
        {
            var v = guardOf.transform.position;
            if (Mathf.Abs(p.x - v.x) <= escortFightRange || Mathf.Abs(p.x - me.x) <= 3.5f) { guardOf.PlayCommand(); return false; }   // pelaaja lähellä johtajaa: taistelemaan
            int idx = System.Array.IndexOf(guardOf.guards, this);
            float sgn = p.x >= v.x ? 1f : -1f;
            spot = new Vector2(v.x + sgn * escortShieldDist, v.y + (idx == 0 ? 0.7f : -0.7f)); startD = 0.9f; stopD = 0.35f;
        }
        else if (guards != null && guards.Length > 0 && System.Array.Exists(guards, g => g != null && !g.IsDead))
        {
            float dx = me.x - p.x, ad = Mathf.Abs(dx);
            if (ad <= 3.5f) return false;   // pelaaja kimpussa: Don puolustautuu
            float sgn = dx >= 0f ? 1f : -1f;
            if (ad < escortStandoff - 3f) spot = new Vector2(p.x + sgn * escortStandoff, me.y);   // liian lähellä: peruuttaa vartijoiden taakse
            else if (ad > escortStandoff + 1.5f) spot = new Vector2(p.x + sgn * escortStandoff, p.y);   // kaukana: lähestyy
            else { moving = false; running = false; escortMoving = false; facingRight = p.x > me.x; return true; }
            startD = 0.9f; stopD = 0.35f;
        }
        else return false;
        Vector2 to = spot - (Vector2)me;
        escortMoving = escortMoving ? to.magnitude > stopD : to.magnitude > startD;
        if (!escortMoving) { moving = false; running = false; facingRight = p.x > me.x; return true; }
        moving = true; facingRight = Mathf.Abs(to.x) > 0.3f ? to.x > 0f : facingRight;
        Vector2 dir = to.normalized;
        float run = LocomotionMultiplier(Mathf.Abs(to.x) > (running ? 2.2f : 5f));
        Vector2 step = new Vector2(dir.x * moveSpeedX, dir.y * moveSpeedY) * run * dt;
        step.x = Mathf.Sign(to.x) * Mathf.Min(Mathf.Abs(to.x), Mathf.Abs(step.x)); step.y = Mathf.Sign(to.y) * Mathf.Min(Mathf.Abs(to.y), Mathf.Abs(step.y));
        Move(step);
        return true;
    }

    bool barReleased;
    bool rushAfterBar; float rushUntil;   // harkon jälkeen juostaan lähelle ja aloitetaan läpsy- tai potkukombo

    [Header("Potkukombo (Horhe): pyörähdyspotku ja perään takapotku")]
    [Tooltip("22 kuvaa: 0–2 lataus, 3 ensimmäinen potku osuu, 4–13 pyörähdys, 14 toinen potku osuu, 15–21 palautus.")]
    public Sprite[] kickComboSprites;
    [Tooltip("Toinen potkukombo samalla rakenteella (22 kuvaa, osumat kuvissa 3 ja 14): kombo arvotaan näistä kahdesta (Horhe: pyörähdyspotku / videon sivupotku+takapotku).")]
    public Sprite[] kickCombo2Sprites;
    Sprite[] kickSet;
    [Range(0f, 1f)] public float kickComboChance = 0.35f;
    public int kickDamage1 = 14, kickDamage2 = 20;
    public float kickReach = 3.9f, kickStartRange = 3.6f;
    public AudioClip[] kickComboSounds;
    static readonly float[] KickTimes = { 0.13f, 0.08f, 0.04f, 0.09f,   // lataus kiihtyy (0–2), osuma 3
                                          0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f,
                                          0.1f, 0.1f, 0.1f, 0.09f, 0.09f, 0.09f, 0.09f, 0.1f };
    const int KickHit1 = 3, KickHit2 = 14;
    int kicksDone; bool kickSoundPlayed;
    [Header("Liukutaklaus (kapteeni): juoksu, liuku jalat edellä, ylösnousu. Ei voi torjua, yli voi hypätä.")]
    [Tooltip("6 kuvaa: 0 pudotus liukuun, 1–5 liuku.")]
    public Sprite[] slideSprites;
    [Tooltip("4 kuvaa: ylösnousu liu'un jälkeen.")]
    public Sprite[] slideUpSprites;
    [Range(0f, 1f)] public float slideChance = 0.5f;
    public float slideMinRange = 4f, slideMaxRange = 12f, slideCooldown = 5f;
    public float slideRunSpeed = 7f, slideSpeed = 10f, slideTime = 0.55f, slideStartDist = 3.4f, slideUpTime = 0.45f;
    public int slideDamage = 18;
    int slidePhase; float slideT, slideDir, nextSlide; bool slideHit;
    bool HasSlide => slideSprites != null && slideSprites.Length >= 2 && slideUpSprites != null && slideUpSprites.Length >= 1;

    void UpdateSlideTackle(float dt)
    {
        slideT += dt;
        if (player == null) { Enter(State.Recover); return; }
        Vector3 me = transform.position, p = player.transform.position;
        if (slidePhase == 0)
        {
            // juoksu kohti: syvyys asettuu pelaajan kohdalle, liuku alkaa lähellä
            facingRight = p.x > me.x;
            float d = facingRight ? 1f : -1f;
            float dy = Mathf.Clamp(p.y - me.y, -moveSpeedY * 1.5f * dt, moveSpeedY * 1.5f * dt);
            Move(new Vector2(d * slideRunSpeed * dt, dy));
            if (Mathf.Abs(p.x - me.x) <= slideStartDist || slideT > 1.8f) { slidePhase = 1; slideT = 0f; slideDir = d; slideHit = false; PlayAttackSound(); }
            return;
        }
        if (slidePhase == 1)
        {
            // liuku: hidastuu loppua kohti; osuu maassa olevaan (hyppy yli väistää), ei voi torjua
            Move(new Vector2(slideDir * slideSpeed * Mathf.Lerp(1f, 0.35f, slideT / slideTime) * dt, 0f));
            if (!slideHit)
            {
                float dx = (p.x - transform.position.x) * slideDir;
                if (dx > -0.4f && dx <= 2.4f && Mathf.Abs(p.y - me.y) <= depthTolerance && player.AirHeight < 0.5f)
                {
                    slideHit = true;
                    if (player.TakeKnockdown(slideDamage, transform.position.x, 6f, 5f, this, true) && CameraFollow.Instance != null) CameraFollow.Shake(0.2f, 0.2f);
                }
            }
            if (slideT >= slideTime) { slidePhase = 2; slideT = 0f; }
            return;
        }
        if (slideT >= slideUpTime) { cooldown = attackCooldown * Random.Range(1f, 1.4f); Enter(State.Recover); }
    }

    Sprite SlideFrame()
    {
        if (slidePhase == 0) return Has(runSprites) ? runSprites[(int)(Time.time / runFrameTime) % runSprites.Length] : IdleFrame();
        if (slidePhase == 1)
        {
            if (slideT < 0.08f) return slideSprites[0];
            int n = slideSprites.Length - 1;
            return slideSprites[1 + Mathf.Min((int)((slideT - 0.08f) / Mathf.Max(0.01f, slideTime - 0.08f) * n), n - 1)];
        }
        return slideUpSprites[Mathf.Min((int)(slideT / slideUpTime * slideUpSprites.Length), slideUpSprites.Length - 1)];
    }

    bool HasKickCombo => kickComboSprites != null && kickComboSprites.Length >= 22;
    [Tooltip("Potkukombon nopeuskerroin (Horhe 1,8 = lähes puolet nopeampi, käyttäjä 10.12.).")]
    public float kickComboSpeed = 1f;
    int KickFrame() => ThrowPose.Index(KickTimes, stateTime * Mathf.Max(0.1f, kickComboSpeed));
    [Tooltip("Kuinka usein hyökkäys on heitto (0–1).")]
    [Range(0f, 1f)] public float grabChance = 0.3f;
    [Tooltip("Heittoyrityksen todennäköisyys, kun hero torjuu (suojaa) Tonya kohti; 0 = ei erikseen.")]
    [Range(0f, 1f)] public float grabVsBlockChance = 0f;
    [Tooltip("Kuinka läheltä tarttuminen onnistuu.")]
    public float grabRange = 1.3f;
    public float grabReachTime = 0.3f;
    public float grabLiftTime = 0.8f;
    [Tooltip("Heitetty vihu lentää matalalla ja lujaa ja liukuu lattiaa pitkin heittäjästä poispäin (kapteeni). Lisäksi nosto kiihtyy loppua kohti.")]
    public bool slideThrow;
    public int throwDamage = 18;
    [Tooltip("Heittää eteenpäin (ruudun poikki) eikä selän taakse.")]
    public bool throwForward;
    [Tooltip("Käänteinen lentosuunta heitettävälle (hero, vihu tai pöytä): kuvat ja ote pysyvät ennallaan, vain heiton suunta kääntyy. Prätkäjätkä ja Rekkamies saavat tämän automaattisesti.")]
    public bool throwFlip;
    [Tooltip("Noston, kannon ja heiton kuvat on piirretty katsomaan vastakkaiseen suuntaan kuin muut kuvat: peilaa ne näissä tiloissa, jolloin hahmo katsoo heitettävää kohti ja heittää eteensä. Prätkäjätkä ja Rekkamies saavat tämän automaattisesti.")]
    public bool throwArtMirrored;
    [Tooltip("Selän taakse heitettäessä: kääntyykö heittäjä heittosuuntaan (Kovis) vai pysyykö alkuperäisessä suunnassa (kuvat päättyvät alkuasentoon).")]
    public bool throwTurnsAround = true;
    [Tooltip("Heittää kenet tahansa (portsari), ei vain liittolaisia. Isot hahmot lentävät lyhyemmälle (heavyThrowScale).")]
    public bool grabsAnyone;
    [Tooltip("Rinnuksista heitto (portsari): ote rinnasta, veto lähelle ja viskaus olan yli taakse matalalta (ei nostoa pään yli).")]
    public bool collarThrow;
    [Tooltip("Kuperkeikkaheitto: laskeutuu maahan, heittaa taakse ja nousee kuvasarjan loppuun (12 kuvaa).")]
    public bool somersaultThrow;
    [Range(0.2f, 1f)] public float heavyThrowScale = 0.55f;
    [Tooltip("Heiton vauhti vaakaan ja ylös.")]
    public float throwSpeed = 5.5f, throwUp = 4f;
    [Tooltip("Jos pelaaja pysyy näin kauan (s) aivan vieressä, vihu tarttuu heti. 0 = ei käytössä.")]
    public float grabWhenCloseTime = 0f;

    [Header("Kestävyys")]
    [Header("Vatsatöytäisy (pomo)")]
    [Tooltip("8 kuvaa: 0–1 lataus, 2–3 maha eteen (3 = isku), 4 palautus, 5–6 nauru, 7 asento.")]
    public Sprite[] bellySprites;
    [Tooltip("Lähietäisyydellä osa hyökkäyksistä on vatsatöytäisyjä.")]
    [Range(0f, 1f)] public float bellyChance = 0f;
    public float bellyRange = 1.6f;
    [Tooltip("Kombon keskellä: torjuu iskun ja vastaa töytäisyllä (todennäköisyys per isku, kun kombossa on jo bellyCounterAfterHits osumaa).")]
    [Range(0f, 1f)] public float bellyCounterChance = 0f;
    public int bellyCounterAfterHits = 2;
    [Tooltip("Suojaus vatsatöytäisyllä: edestä tuleva isku torjutaan töytäisyn latauksella ja vastataan töytäisyllä (todennäköisyys per isku).")]
    [Range(0f, 1f)] public float bellyBlockChance = 0f;
    float bellyBlockCd;
    public int bellyDamage = 14;
    [Tooltip("Pelaaja lentää kauas.")]
    public float bellyKnockSpeed = 14f, bellyKnockUp = 5.5f;
    [Tooltip("Töytäisyn kuvat (0–4) ja naurun kuvat (5,6,5,6,7): nauru kestää vähän töytäisyä pidempään.")]
    public float bellyPumpFrameTime = 0.08f, bellyLaughFrameTime = 0.13f;
    [Tooltip("Nauru töytäisyn jälkeen.")]
    public AudioClip laughSound;
    [Range(0f, 1f)] public float laughVolume = 1f;

    [Header("Töminä (pomon taklausjuoksu)")]
    public AudioClip[] stompSounds;
    [Range(0f, 1f)] public float stompVolume = 0.85f;
    [Tooltip("Askelväli taklauksen juoksussa (s).")]
    public float stompInterval = 0.2f;
    [Tooltip("Ruudun tärinä jokaisella askeleella.")]
    public float stompShake = 0f;
    float stompTimer;

    [Header("Rullalauta (Skettari)")]
    [Tooltip("Irtolauta: kun laudalla liikkuva vihu kaatuu, lauta irtoaa ja jatkaa matkaa. Tyhjä = ei lautaa.")]
    public Sprite looseBoardSprite;
    [Tooltip("Kierähdys maassa kaatumisen jälkeen (viimeinen = makaa).")]
    public Sprite[] landSprites;
    public float landFrameTime = 0.08f;
    [Tooltip("Pölypilvi maahan mätkähtäessä (0 = ei; pomon makuukuvien siisti peitto).")] public float landDustSize = 0f;
    void LandDust() { if (landDustSize > 0f) DustPuff.Spawn(transform.position + new Vector3(facingRight ? -0.5f : 0.5f, 0f, 0f), Mathf.RoundToInt(-transform.position.y * 100f) + 2, landDustSize); }
    [Tooltip("Kaatumisen ilmakuvien kuva-aika (s).")] public float airFrameTime = 0.1f;
    [Header("Heitettynä (oma kuvajärjestys kaatumissarjan kuvista; indeksit alkavat nollasta)")]
    [Tooltip("Heiton alkuun: nämä kuvat kerran peräkkäin.")] public int[] thrownStartFrames;
    [Tooltip("Ilmassa: näitä kuvia silmukkana, kunnes vihu on laskussa.")] public int[] thrownLoopFrames;
    [Tooltip("Alas tullessa: kuvat jakautuvat laskun korkeuden mukaan (korkealta maahan).")] public int[] thrownLandFrames;
    public float thrownFrameTime = 0.07f;
    float thrownPeakH;
    float thrownT0 = -1f, thrownT = 1f;
    /// Lennon edistyminen 0–1 heiton alkukuvien jälkeen: arvio jäljellä olevasta lentoajasta lasketaan kerran silmukan alussa (heitetty putoaa kovemmalla painovoimalla).
    float ThrownU()
    {
        float ft = Mathf.Max(0.02f, thrownFrameTime);
        int ns = thrownStartFrames != null ? thrownStartFrames.Length : 0;
        if (stateTime < 0.05f) thrownT0 = -1f;
        if (stateTime < ns * ft) return 0f;
        if (thrownT0 < 0f)
        {
            thrownT0 = stateTime;
            float g = 48f * (Area.Current != null ? Area.Current.gravityScale : 1f);
            thrownT = Mathf.Max(0.15f, (verticalVel + Mathf.Sqrt(Mathf.Max(0f, verticalVel * verticalVel + 2f * g * height))) / g);
        }
        return Mathf.Clamp01((stateTime - thrownT0) / thrownT);
    }
    Sprite ThrownCustomFrame()
    {
        Sprite KS(int i) { return knockdownSprites[Mathf.Clamp(i, 0, knockdownSprites.Length - 1)]; }
        float ft = Mathf.Max(0.02f, thrownFrameTime);
        if (stateTime < 0.05f) thrownPeakH = 0f;
        if (height > thrownPeakH) thrownPeakH = height;
        int ns = thrownStartFrames != null ? thrownStartFrames.Length : 0;
        if (stateTime < ns * ft) return KS(thrownStartFrames[Mathf.Min((int)(stateTime / ft), ns - 1)]);
        bool falling = verticalVel < 0f && stateTime > ns * ft + 0.05f;
        if (falling && thrownLandFrames != null && thrownLandFrames.Length > 0)
        {
            float p = 1f - Mathf.Clamp01(height / Mathf.Max(0.3f, thrownPeakH));
            return KS(thrownLandFrames[Mathf.Min((int)(p * thrownLandFrames.Length), thrownLandFrames.Length - 1)]);
        }
        // ilmalento kiihtyy: silmukka pyörii hitaasti alussa ja yhä nopeammin loppua kohti (3 kierrosta)
        float u = ThrownU();
        return KS(thrownLoopFrames[(int)(AttackEase.Progress(u) * thrownLoopFrames.Length * 3f) % thrownLoopFrames.Length]);
    }
    float AirAnimScale => Mathf.Sqrt(Area.Current != null ? Area.Current.gravityScale : 1f);   // heikossa painovoimassa lentokuvat hidastuvat (muuten viimeinen kuva jää kellumaan ennen laskeutumista)
    [Tooltip("Ilman lautaa (noustua): idle/tappeluasento, kävely, lyönti, osuma. Tyhjät korvataan tappeluasennolla.")]
    public Sprite[] footIdleSprites, footWalkSprites, footPunchSprites, footHurtSprites;
    public int footPunchImpactFrame = 3;
    [Tooltip("Jalan lyöntisarjan toinen osuma (jab + suora), -1 = ei.")]
    public int footSecondImpactFrame = -1;
    public float footWindupTime = 0.15f, footPunchRecoverTime = 0.6f;
    [Tooltip("Hyppypotku jalan (loikka eteen, osuma kuvassa footKickImpactFrame).")]
    public Sprite[] footKickSprites;
    public int footKickImpactFrame = 5;
    public float footKickLunge = 6f;
    public float footKickJump = 1.3f;
    public float footMoveSpeedX = 2.8f, footMoveSpeedY = 1.6f;
    public float footWalkFrameTime = 0.05f;
    [Tooltip("Laudalla: ajaa kovaa edestakaisin pelaajan ohi (kääntyy toisella puolella) ja lyö ohittaessaan.")]
    public bool skatePass;
    [Tooltip("Kuinka pitkälle pelaajan ohi ajetaan ennen kääntymistä (yksikköä).")]
    public float passOvershoot = 6.5f;
    int passDir;
    float lastTurnTime = -10f;
    [Tooltip("Käännösten vähimmäisväli laudalla (s).")]
    public float passTurnInterval = 2.5f;
    bool boardLost;
    float lastMoveX = 1f;
    int pushedSamples;       // peräkkäiset mittaukset, joissa liike oli vastakkainen aiottuun (joukon työntö)
    float walkDirectionX;

    public int maxHealth = 60;
    public float hurtTime = 0.35f;
    public float downTime = 1.0f;
    public float getUpTime = 0.5f;
    [Tooltip("Nousukuvien lopussa hahmo katsoo taaksepäin (peilatut viimeiset kuvat): suunta käännetään noustua, ettei kuva hyppää.")]
    public bool getUpFacesBack;
    [Tooltip("Selältä vatsalleen kääntyminen ennen ylösnousua (heiton jälkeen selällään). Ylösnousukuvat alkavat vatsaltaan.")]
    public Sprite[] getUpRollSprites;
    public float getUpRollTime = 0.45f;
    bool rollFirst;   // tämä ylösnousu alkaa kääntymisellä (laskeutui selälleen)
    float RollTime => rollFirst ? getUpRollTime : 0f;

    [Header("Pelastusrengas")]
    [Tooltip("Renkaaseen joutuminen (8 kuvaa): 0 rengas pään yllä, 1–3 jumissa renkaassa, 4–7 kaatuu renkaan kanssa ja makaa.")]
    public Sprite[] ringedSprites;
    [Tooltip("Kauanko renkaassa ollaan jumissa, ellei kaadeta (s).")]
    public float ringedTime = 3.5f;
    public bool HasRingArt => ringedSprites != null && ringedSprites.Length >= 8;
    bool ringFall;            // kaatui renkaan kanssa (makaa renkaassa)
    int ringHits;
    Sprite[] ringItem;        // pudotettavan renkaan kuvat

    [Header("Pudotus (kun kaatuu lopullisesti)")]
    [Tooltip("Tavallinen pudotus: yksi seteli.")]
    public int noteValue = 1;
    [Tooltip("Harvinainen pudotus: setelitukku.")]
    public int stackValue = 50;
    [Tooltip("Tukun todennäköisyys (0.04 = 1/25).")]
    [Range(0f, 1f)] public float stackChance = 0.04f;

    [Header("Äänet")]
    [Tooltip("Toisen hyökkäyksen (esim. ruoska) isku: ääni soi iskun alkaessa; tyhjä = tavallinen huuto.")]
    public AudioClip[] altSwingSounds;
    [Tooltip("Toisen hyökkäyksen (esim. hyppylyönti) latausääni: soi veto alkaessa.")]
    public AudioClip[] altWindupSounds;
    [Tooltip("Tuplapotkun alun huuto (Tanya).")]
    public AudioClip[] doubleKickSounds;
    [Tooltip("Ääni, kun vihu kaatuu eikä nouse enää.")]
    public AudioClip deathVoice;
    [Tooltip("Soitetaan kerran, kun elämät putoavat alle 30 %:n (Kuurobotti).")] public AudioClip lowHealthVoice; public float lowHealthVolume = 1f; bool lowHealthPlayed;
    [Tooltip("Soitetaan kerran, kun elämät putoavat alle 50 %:n (Rosvokapteeni).")] public AudioClip midHealthVoice; bool midHealthPlayed;
    [Header("Vaurioitunut tila (Kuurobotti): alle damagedFraction elämistä oma idle, savu (DamageSmoke) ja glitch-puheet")]
    public Sprite[] damagedIdleSprites; public AudioClip[] damagedTauntSounds; [Range(0f, 1f)] public float damagedFraction = 0.3f; public float damagedIdleFrameTime = 0.1f;
    public bool Damaged => damagedIdleSprites != null && damagedIdleSprites.Length > 0 && state != State.Dead && health > 0 && health <= maxHealth * damagedFraction;
    [Tooltip("Ääni, kun vihu lennätetään korkealle (uppercut, potku, tuplanyrkki): korvaa tavallisen kaatumisäänen.")]
    public AudioClip launchVoice;
    public AudioClip[] hurtSounds;
    [Tooltip("Osumaäänet soitetaan listan järjestyksessä (ei arpomalla), esim. pannu/tynnyri vuorotellen.")] public bool alternateHurt;
    [Range(0f, 1f)] public float hurtVolume = 0.99f;
    [Tooltip("Huudot iskun lähtiessä (esim. attack1–3).")]
    public AudioClip[] attackSounds;
    [Range(0f, 1f)] public float attackVolume = 0.9f;
    [Tooltip("Kuinka usein isku saa huudon (0–1), ettei se toistu joka lyönnillä.")]
    [Range(0f, 1f)] public float attackSoundChance = 0.6f;

    [Header("Spriten sijoitus")]
    public float footOffset = 0.08f;
    [Tooltip("Kuvan koko pelissä (1 = kuvat sellaisenaan). Portsari: sarjat tasattu samaan pään kokoon ja suurennettu tällä.")]
    public float visualScale = 1f;
    public bool hoverHurtPose;   // kombossa ilmassa leijuessa näytetään osumakuvat (ei pysyvää putoamisasentoa)
    public float visualWidth = 1f;   // vaakasuuntainen venytys (leveämpi hahmo)
    [Tooltip("Lisäkerroin hyökkäys-, torjunta- ja osumakuville (jos ne on piirretty eri kokoon kuin kävely). Säädettävissä pelin aikana.")]
    public float attackArtScale = 1f;
    [Tooltip("Lisäkerroin kaatumis-, makuu-, nousu- ja heittokuville.")]
    public float knockArtScale = 1f;
    [Tooltip("Lisäkerroin kävelykuville (jos kävely on piirretty eri kokoon, esim. videosta).")]
    public float walkArtScale = 1f;
    [Tooltip("Lisäkerroin nosto-, kurkotus- ja heittokuville (pöydän/vihun/heron nosto ja heitto), jos ne on piirretty pienempään kokoon kuin muut kuvat.")]
    public float throwArtScale = 1f;

    enum State { Idle, Block, Belly, BarrelLift, BarrelThrow, CarryWalk, BottlePick, BottleThrow, Chase, Windup, Punch, Recover, Hurt, Airborne, Down, GetUp, Dead, GrabReach, GrabLift, GrabThrow, Held, Ringed, Clinch, Slaps, BarThrow, KickCombo, SlideTackle, Yanked, PieHit, CarryPie }
    bool grabIntent;   // seuraava hyökkäys on heittoyritys
    bool attackRolled; // onko seuraavan hyökkäyksen tyyppi jo arvottu
    State state = State.Idle;
    float stateTime, animClock, cooldown;
    int health;
    bool facingRight;
    bool moving;
    bool motionSampleActive, sampledMoving;
    float motionSampleTime, sampledWalkDirection;
    Vector3 motionSampleStart;
    float height, verticalVel;
    Vector2 knockVel;
    bool punchLanded;
    float flashTimer;
    /// Aivo pyytää voimakasta punaista välähdystä (esim. pomon purkauksen lataus).
    public bool redFlash;
    float groundHeight;
    AudioSource audioSource;
    [Header("Askeläänet (pomo)")]
    [Tooltip("Soitetaan kävelyn jalan laskeutuessa (kuvaindeksi stepFrame ja sama + puolet silmukasta).")] public AudioClip[] stepSounds;
    public int stepFrame = 2; public float stepVolume = 0.8f, stepHearDistance = 20f;
    int lastStepFrame = -1;

    Sprite WalkFrame()
    {
        int i = (int)(animClock / walkFrameTime) % walkSprites.Length;
        if (i != lastStepFrame && stepSounds != null && stepSounds.Length > 0 && audioSource != null && (i == stepFrame || i == stepFrame + walkSprites.Length / 2))
        {
            float k = Hero != null ? Mathf.Clamp01(1f - Mathf.Abs(Hero.transform.position.x - transform.position.x) / stepHearDistance) : 1f;
            if (k > 0.02f) { audioSource.pitch = Random.Range(0.95f, 1.05f); audioSource.PlayOneShotLeveled(stepSounds[Random.Range(0, stepSounds.Length)], stepVolume * k); }
        }
        lastStepFrame = i;
        return walkSprites[i];
    }

    /// <summary>Aivojen (MongolBrain) liikekohtainen ääni.</summary>
    public void PlayExtraSound(AudioClip clip, float volume) { if (clip != null && audioSource != null) audioSource.PlayOneShotLeveled(clip, volume); }
    int lastSound = -1;

    PlayerController playerCache;
    int sortSide = -1;   // piirtojärjestyksen hystereesi heron kanssa (-1 = vihu heron takana, 1 = edessä)
    /// Kohde: lähin elossa oleva pelaaja (kaksinpelissä), yksinpelissä aina P1.
    PlayerController player { get { playerCache = Players.Target(transform.position, playerCache); return playerCache; } }
    bool awake;
    Crate targetBarrel;     // tynnyri, jota ollaan hakemassa
    Crate heldBarrel;       // tynnyri käsissä
    float closeTimer;       // kauanko pelaaja on ollut aivan vieressä
    bool flanking;          // tämä hyökkäys tehdään pelaajan selän takaa
    float retreatTimer;     // perääntyy hetken hyökkäyksen jälkeen
    bool turningFromEdge, edgeApproach;
    int blocksInRow;
    int comboHits; float lastHitTime;   // pelaajan kombo (vatsatöytäisyn vastaisku)
    bool bellyHit, bellyLaughed;
    bool burstTackle, tackleAfterBelly;   // purkaus: vatsatöytäisyn jälkeen heti pysäyttämätön taklausjuoksu
    float bellyPressure, bellyPressureAt, bellyBurstCd;   // osumapaine: tarpeeksi monta osumaa -> vatsatöytäisy
    static readonly int[] BellyPump = { 0, 1, 2, 3, 4 }, BellyLaugh = { 5, 6, 5, 6, 7 };
    float BellyImpactTime => 3f * bellyPumpFrameTime;
    float BellyPumpTime => BellyPump.Length * bellyPumpFrameTime;
    float BellyTotalTime => BellyPumpTime + BellyLaugh.Length * bellyLaughFrameTime;
    /// Torjuiko vihu juuri saamansa iskun (pelaaja näyttää sinisen läiskän).
    public bool JustBlocked { get; private set; }
    int attackRank;   // 0 = lähin, 1 = toinen (vastakkaiselta puolelta), 2+ = odottaa vuoroaan

    public int Health => health;
    /// Liittolaisen elämät täyteen (esim. kanttiinin tiskillä).
    public void RefillHealth() { if (state != State.Dead) health = maxHealth; }
    /// Pomo (Horhe, Metsuri): oma energiapalkki ruudun oikeaan yläkulmaan.
    [HideInInspector] public bool isBoss;
    /// Taistelussa oleva pomo (hereillä, näkyvissä, ei kuollut), tai null.
    public static Enemy ActiveBoss
    {
        get
        {
            var cam = Camera.main;
            foreach (var e in All)
            {
                if (e == null || !e.isBoss || !e.isActiveAndEnabled || !e.awake || e.waitingToAppear) continue;
                if (e.state == State.Dead && e.stateTime > 1f) continue;
                if (cam != null && Mathf.Abs(e.transform.position.x - cam.transform.position.x) > cam.orthographicSize * cam.aspect + 4f) continue;
                return e;
            }
            return null;
        }
    }
    public bool IsDead => state == State.Dead;

    // Kannen liittolaiset (seilorit ja apuri-Puliukko): auttavat rosvoja vastaan; kun rosvot on kaadettu ja pelaaja lyö heitä, he kääntyvät ja tappelevat
    bool turnSeen; float nextTurnCheck;
    bool AllyTurnable => displayName == "Seilori" || name.StartsWith("Puliukko (kansi, apuri");
    bool HostileNear()
    {
        foreach (var o in All)
            if (o != null && o != this && !o.ally && !o.IsDead && o.isActiveAndEnabled && o.awake && Mathf.Abs(o.transform.position.x - transform.position.x) < 25f) return true;
        return false;
    }
    /// Pelaajan isku voi osua liittolaiseen vain, jos hän on ollut rosvojen tappelussa mukana ja vihuja ei enää ole lähellä.
    public bool TurnsOnHero => ally && AllyTurnable && turnSeen && !HostileNear();
    public static void TurnAlliesHostile(Vector3 near)
    {
        foreach (var o in All.ToArray())
        {
            if (o == null || o.IsDead || !o.ally || !o.AllyTurnable || Mathf.Abs(o.transform.position.x - near.x) > 20f) continue;
            o.ally = false; o.fightsEveryone = false; o.huntsBrawlers = false; o.brawlsWithOthers = false; o.awake = true;
        }
    }
    /// Diagnostiikka (ohi menneen heron iskun loki): vihun tila, liittolaisuus, piilossa-lippu ja etäisyys heroon.
    public string DiagString(Vector3 me) => name + " [" + state + (ally ? ", ally" : "") + (waitingToAppear ? ", piilossa" : "") + (!enabled ? ", pois" : "") + "] dx=" + (transform.position.x - me.x).ToString("0.0") + " dy=" + (transform.position.y - me.y).ToString("0.00");
    [Tooltip("Otetun vahingon kerroin (aivo voi muuttaa: Tom berserkissä 0,5).")]
    public float damageTakenMul = 1f;
    [Tooltip("Heron (ja esineiden) vahingon kerroin: pomo on lähes voittamaton, kunnes tämä nollataan 1:een (esim. laboratorion robottipomo, kunnes olio on vapautettu). Vihujen keskinäiset iskut eivät vaimene.")]
    public float heroDamageMul = 1f;
    int Dmg(int d)
    {
        if (heroDamageMul != 1f && !EnemyStrike) d = Mathf.Max(1, Mathf.RoundToInt(d * heroDamageMul));
        return damageTakenMul == 1f ? d : Mathf.Max(1, Mathf.RoundToInt(d * damageTakenMul));
    }
    /// Vihu on kesken hyökkäystä (valmistelu, isku tai palautus): pelaajan counter-isku (suojaus + lyönti) voi katkaista sen.
    /// Anteeksiantava: myös 0,25 s hyökkäystilan jälkeen (sarjan askelten väli, aivopomojen siirtymät), kun vihu on vielä perustilassa.
    public bool InAttack => !waitingToAppear && (state == State.Windup || state == State.Punch || state == State.Recover
        || (comboSeq != null && (state == State.Chase || state == State.Idle || state == State.Block))   // kesken pitkää kombon askelta: counter katkaisee
        || ((state == State.Chase || state == State.Idle) && Time.time - lastAttackStateTime < 0.45f));
    float lastAttackStateTime = -9f;
    float hurtOverride;

    /// Counter-isku: katkaisee meneillään olevan hyökkäyksen ja kombon, vahinko ja horjahdus stunTime sekuntia (aivopomot: aivot keskeyttävät sarjansa itse horjahduksen alkaessa).
    public bool CounterHit(int damage, float attackerX, float stunTime)
    {
        if (!InAttack) return false;
        comboSeq = null; counterActive = false;
        awake = true;
        health = Mathf.Max(0, health - Dmg(GameSettings.ScaleToEnemy(damage, isBoss)));
        LastHit = this; LastHitTime = Time.time;
        bool fromLeft = attackerX < transform.position.x;
        facingRight = !fromLeft;
        flashTimer = 0.1f;
        shakeUntil = HitFx.ShakeUntil(false);
        PlayHurtSound();
        if (health <= 0)
        {
            if (undying) { health = 1; undyingFallen = true; }
            else if (sparring) { health = 1; sparKO = true; if (sparBelt) Clues.WinBelt(); }
            knockVel = new Vector2(fromLeft ? 4.5f : -4.5f, 0f);
            verticalVel = 7f;
            height = Mathf.Max(height, 0.05f);
            Enter(State.Airborne);
            return true;
        }
        knockVel = new Vector2(fromLeft ? 2.5f : -2.5f, 0f);
        hurtOverride = stunTime;
        Enter(State.Hurt);
        return true;
    }

    /// Maassa, nousemassa, otteessa, kuollut tai piilossa odottava: ei kelpaa kohteeksi (Tom).
    public bool IsDownOrDead => TargetDown(this) || waitingToAppear;
    public bool IsHeldNow => state == State.Held;   // pelaajan kantama
    /// Lennossa (kaatuu / lentää): ei kelpaa jatkoiskujen kohteeksi (mayhem ei lyö ilmassa olevaa).
    int airHits;
    /// Enintään näin monta iskua osuu ilmassa olevaan (yhden lennon aikana).
    public const int MaxJuggleHits = 3;
    /// Kymmenen iskun kombo (PlayerController.Mega*): ilmassa olevaan osuvat kaikki iskut (ei 3 osuman rajaa), ja kaatuminen on pehmeä:
    /// vihu nousee ilmaan mutta ei lennä sivuun (ChainSoft), ChainUp = nousun nopeus. Lopetusliike (uppercut) lennättää normaalisti.
    public static bool ChainJuggle, ChainSoft;
    bool chainHover;   // kombon pehmeä kaato: vihu leijuu (pieni painovoima) kunnes ketju päättyy
    public static float ChainUp = 6f;
    public static float ChainMaxHeight = 99f;   // kombossa vihu ei nouse tämän korkeammalle (Ruby: matalalla, tuplanyrkissä vähän ylemmäs)
    public bool IsAirborneNow => state == State.Airborne || height > 0.15f;
    public bool IsDownNow => state == State.Down;   // makaa maassa (ei vielä nousemassa)
    /// Pystyssä jaloillaan (ei lennä, makaa, nouse eikä ole kannettavana): pään kohta on kuvan yläosassa (HeadHat).
    public bool IsGettingUpNow => state == State.GetUp;
    public bool IsUprightNow => state != State.Airborne && state != State.Down && state != State.GetUp && state != State.Held && state != State.Dead && state != State.Yanked && height <= 0.15f;
    public bool StateAirborne => state == State.Airborne;   // taikurin hattu seuraa kaatumista (MagicianHat)
    public bool StateGetUp => state == State.GetUp;
    public float StateTimeNow => stateTime;
    /// Portailla kaatunut vihu: pyörii ilmalentokuvilla portaat alas (TwoFloorCorridor ohjaa x:n); alhaalla lopetetaan ja lasketaan maahan.
    bool stairTumble;
    public bool StairTumbling => stairTumble;
    public bool ThrownByPlayerNow => thrownByPlayer;
    public void BeginStairTumble()
    {
        stairTumble = true; knockVel = Vector2.zero; thrownByPlayer = false;
        if (state != State.Airborne) { Enter(State.Airborne); height = Mathf.Max(height, 0.2f); }
        verticalVel = Mathf.Max(verticalVel, 3.2f);
    }
    public void EndStairTumble(float dirDown)
    {
        if (!stairTumble) return;
        stairTumble = false; knockVel = new Vector2(dirDown * 2.2f, 0f);   // lentää vielä vähän alatasanteelle ja jää makaamaan
    }
    /// Tilannekuva vianetsintään (PuliukkoDebug kirjoittaa tiedostoon).
    public string DebugInfo()
    {
        return $"{name} tila={state} hereillä={awake} liikkuu={moving} kohde={(enemyTarget != null ? enemyTarget.name : "-")} sijainti=({transform.position.x:0.00},{transform.position.y:0.00}) " +
               $"vaellus={wanderMinX:0.0}..{wanderMaxX:0.0} tavoite={wanderTarget:0.0} nopeus=({moveSpeedX},{moveSpeedY}) kävelykuvia={(walkSprites != null ? walkSprites.Length : -1)} fightsEveryone={fightsEveryone} " +
               $"ulkopuolella={OutsideHeroArea()} brain={(brain != null)} cooldown={cooldown:0.0}";
    }
    /// Vihujen kellon kerroin (heron pärinä hidastaa vihuja).
    public static float TimeScale = 1f;
    /// Pysäyttää kaikki (paitsi ignoreFreeze) viholliset idleen: esim. pukin sisääntulon repliikin ajaksi.
    public static bool FreezeToIdle;
    [System.NonSerialized] public bool ignoreFreeze;

    [Tooltip("Kevyt hahmo (Rusty): heron uppercut ja kaikki lennättävät iskut singoavat korkealle.")]
    public bool lightweight;
    public float lightLaunchMul = 1.6f, lightUppercutUp = 12f, lightUppercutX = 1.5f;

    [Header("Ruoska (Rusty): hero voi napata ruoskasta kiinni ja nykäistä vihun kumoon")]
    [Tooltip("Toinen hyökkäys on ruoska: ajoitettu kurotus (vastaheitto) nappaa ruoskasta. Nykäisyn jälkeen vihu ei käytä ruoskaa vaan tulee lähitaisteluun.")]
    public bool whipAttack;
    [Tooltip("rusty_nykaisy.png: 0 horjahdus, 1–3 lento heroa kohti, 4–5 liuku vatsallaan (viimeinen jää makuuksi).")]
    public Sprite[] yankSprites;
    public float yankStopGap = 1.5f;
    [Tooltip("Ruoskan menetyksen jälkeen toinen hyökkäys (esim. korkea potku) korvaa ruoskan.")]
    public Sprite[] afterWhipSprites;
    public int afterWhipImpact = 3;
    public int afterWhipDamage = 16;
    public float afterWhipReach = 2.5f, afterWhipChance = 0.3f;
    const float YankStumble = 0.6f, YankFly = 0.45f, YankTotal = 1.4f, YankHeight = 1.1f;   // sekunnin viive nykäisyn jälkeen, sitten ilmalento heroa kohti   // nopea nykäisy: heron ehtii läimäyttää takaisin, kun vihu tulee päin
    Vector2 yankFrom, yankTo; bool yankLanded, yankDust;

    [Header("Piirakka naamaan: heitetty piirakka katoaa osumahetkellä ja tämä sarja soi")]
    [Tooltip("3 kuvaa: piirakka osuu naamaan, roiskuu, valuu (tina putoaa). Tyhjä = piirakka läsähtää omilla kuvillaan.")]
    public Sprite[] pieSprites;
    public float[] pieTimes = { 0.12f, 0.14f, 0.55f };
    public bool HasPieArt => pieSprites != null && pieSprites.Length >= 3;

    [Header("Piirakan poiminta ja heitto (5 kuvaa): 0 kurkottaa, 1 piirakka kämmenellä, 2 veto, 3 heitto, 4 seuranta")]
    [Tooltip("Poiminta = kuvat 0–1, heitto = kuvat 1–4 (irti kuvan 3 alussa). Tyhjä = piirakka nostetaan ja heitetään pullon kuvilla.")]
    public Sprite[] pieThrowSprites;
    [Tooltip("Piirakan paikka kuvissa (x eteen, y korkeus jaloista yksikköinä, z kallistus), 5 kpl.")]
    public Vector3[] pieGrips;
    [Tooltip("Kävely piirakka kädessä (oma kuvasarja, esim. Rekkamies kädet alhaalla): käytetään piirakkaa kantaessa; piirakka piirretään kämmenelle kohtaan pieCarryGrip.")]
    public Sprite[] pieCarrySprites;
    public Vector3 pieCarryGrip = new Vector3(0.75f, 2.0f, 8f);
    public float pieCarryFrameTime = 0.08f;
    public bool HasPieThrowArt => pieThrowSprites != null && pieThrowSprites.Length >= 5 && pieGrips != null && pieGrips.Length >= 5;
    static readonly float[] PiePickTimes = { 0.12f, 0.16f };
    static readonly float[] PieThrowTimes = { 0.1f, 0.12f, 0.1f, 0.18f };   // kuvat 1, 2, 3, 4: irti kolmannen (kuva 3) alussa
    bool pieSeq;   // käynnissä oleva poiminta/heitto käyttää piirakan omia kuvia

    int PieFrameIndex()
    {
        if (state == State.BottlePick) { int i = ThrowPose.Index(PiePickTimes, stateTime); return i < 0 ? 1 : i; }
        int j = ThrowPose.Index(PieThrowTimes, stateTime);
        return j < 0 ? 4 : 1 + j;
    }

    /// Heitetty kermapiirakka osuu. 0 = ei osunut (esim. kaatunut vihu), 1 = osui ja piirakka-animaatio alkoi (piirakka häviää),
    /// 2 = osui, mutta animaatiota ei voi näyttää (torjuttu tai kaatui): piirakka läsähtää omilla kuvillaan.
    /// Piirakkasota: vihu ei taistele, hakee piirakoita ja heittää niitä heroon; muuten pysyttelee etäällä.
    /// pieOnly-vihu ilman piirakkasotaa: true = hakee tai heittää piirakkaa (käytti vuoron).
    bool PieOnlyStep(float dt)
    {
        if (player == null) return false;
        return BottleRun(dt, player.transform.position, transform.position, true);
    }

    void PieWarChase(float dt)
    {
        if (player == null) { moving = false; return; }
        Vector3 p = player.transform.position, me = transform.position;
        if (BottleRun(dt, p, me, true)) return;
        facingRight = p.x > me.x;
        moving = false;
        float dx = Mathf.Abs(p.x - me.x);
        if (dx < 4f)
        {
            moving = true;
            Move(new Vector2(Mathf.Sign(me.x - p.x) * moveSpeedX * 0.6f * dt, 0f));
        }
    }

    public void WarWake() { awake = true; }
    public void WarHeal() { health = maxHealth; }
    /// Parantaa osan enimmäiselämistä (esim. amatsonin suukko).
    public void HealFraction(float f) { if (state != State.Dead) health = Mathf.Min(maxHealth, health + Mathf.RoundToInt(maxHealth * f)); }

    /// Piirakkasota loppui: takaisin paikalle, täysille voimille ja rauhalliseen alkutilaan.
    public void WarReset(Vector3 pos)
    {
        gameObject.SetActive(true);
        transform.position = pos;
        health = maxHealth;
        if (heldBottle != null) { heldBottle.Drop(); heldBottle = null; }
        targetBottle = null;
        knockVel = Vector2.zero; height = 0f; verticalVel = 0f;
        awake = false;
        Enter(State.Idle);
    }

    public int PieHit(int damage, float attackerX)
    {
        if (!HasPieArt) return 0;
        PieWar.PieDamage = true;
        bool hit = TakeHit(damage, attackerX, false);
        PieWar.PieDamage = false;
        if (!hit) return 0;
        PieWar.OnEnemyHit(this);
        if (state != State.Hurt || JustBlocked) return 2;
        knockVel *= 0.5f;
        Enter(State.PieHit);
        return 1;
    }

    /// Ruoska on juuri iskemässä (lataus tai isku): hero voi valmistautua kurotukseen jo kaukaa.
    public bool IsWhipping => whipAttack && usingAlt && (state == State.Windup || state == State.Punch) && Has(altAttackSprites);
    public bool WhipLost => whipAttack && !Has(altAttackSprites);

    /// Hero nappasi ruoskasta: nykäisy heron eteen, kumoon, ja ruoska on menetetty.
    void StartYank()
    {
        Vector3 me = transform.position, hp = player.transform.position;
        float side = me.x >= hp.x ? 1f : -1f;
        facingRight = hp.x > me.x;
        yankFrom = me;
        yankTo = new Vector2(hp.x + side * yankStopGap, Mathf.Lerp(me.y, hp.y, 0.8f));
        yankDust = false; yankLanded = false;
        shakeUntil = Time.unscaledTime + 0.25f;   // nykäisy: Rusty hytkähtää
        // ei enää ruoskaa: lähitaisteluun
        whipAttack = false;
        chargeRange = 0f; altNearChance = 0f; altSwingSounds = null;
        if (Has(afterWhipSprites))
        {
            altAttackSprites = afterWhipSprites; altImpactFrame = afterWhipImpact; altDamage = afterWhipDamage;
            altKnockdown = true; altReach = afterWhipReach; altChance = afterWhipChance;
            altLungeSpeed = 0f; altExtraWindup = 0.1f; altKnockSpeed = 6f; altKnockUp = 6f;
        }
        else { altAttackSprites = null; altChance = 0f; }
        awake = true;
        Enter(State.Yanked);
    }

    void UpdateYank(float dt)
    {
        float t = stateTime;
        if (player != null)
        {
            // hero liukuu vetäessä taaksepäin: Rusty tulee perässä heron nykyiseen paikkaan
            Vector3 hp = player.transform.position;
            float side = yankFrom.x >= hp.x ? 1f : -1f;
            yankTo = new Vector2(hp.x + side * yankStopGap, Mathf.Lerp(yankFrom.y, hp.y, 0.8f));
        }
        // ensin hidas liuku eteen (ruoska vetää), sitten lento
        const float slideFrac = 0.3f;
        Vector2 pos;
        if (t < YankStumble)
        {
            float k = t / YankStumble;
            pos = Vector2.Lerp(yankFrom, yankTo, slideFrac * k * k);   // lähtee liikkeelle hitaasti ja kiihtyy
        }
        else
        {
            float u = Mathf.Clamp01((t - YankStumble) / (YankFly + 0.12f));
            float e = 1f - (1f - u) * (1f - u);
            pos = Vector2.Lerp(Vector2.Lerp(yankFrom, yankTo, slideFrac), yankTo, e);
        }
        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
        float fu = Mathf.Clamp01((t - YankStumble) / YankFly);
        height = t < YankStumble ? 0f : YankHeight * Mathf.Sin(fu * Mathf.PI);
        if (!yankDust && t >= YankStumble + YankFly)
        {
            yankDust = true;
            HitFx.OnLand();
            DustPuff.Spawn(transform.position, Mathf.RoundToInt(-transform.position.y * 100f) + 2, 1.3f);
            PlayHurtSound();
        }
        if (t >= YankTotal) { yankLanded = true; height = 0f; Enter(State.Down); }
    }

    Sprite YankFrame()
    {
        float t = stateTime;
        if (t < YankStumble) return yankSprites[0];
        if (t < YankStumble + YankFly) return yankSprites[Mathf.Min(1 + (int)((t - YankStumble) / YankFly * 3f), 3)];
        return yankSprites[t < YankStumble + YankFly + 0.1f ? 4 : 5];
    }

    /// Raskaat (eivät kaadu kevyestä iskusta): Kovis, samoalainen, portsari ja puliukko.
    public static bool IsHeavyweight(Enemy e)
    {
        string n = e.gameObject.name;
        return n.Contains("Kovis") || n.Contains("Samoa") || n.Contains("Portsari") || n.Contains("Puliukko") || n.Contains("Horhe");
    }

    /// Joku lähellä (vihu tai pelaaja) on juuri saanut osuman tai kaatuu: tappelu on syntynyt.
    bool FightNearby()
    {
        Vector3 me = transform.position;
        foreach (var e in All)
        {
            if (e == this || e == null || !e.isActiveAndEnabled) continue;
            if (e.state != State.Hurt && e.state != State.Airborne && e.state != State.Down) continue;
            if (Mathf.Abs(e.transform.position.x - me.x) <= wakeOnFightRadius && Mathf.Abs(e.transform.position.y - me.y) <= wakeOnFightRadius * 0.5f) return true;
        }
        return player != null && player.IsDown && Mathf.Abs(player.transform.position.x - me.x) <= wakeOnFightRadius;
    }

    void Wander(float dt)
    {
        if (wanderPause > 0f) { wanderPause -= dt; return; }
        if (wanderTarget < wanderMinX || wanderTarget > wanderMaxX) wanderTarget = Random.Range(wanderMinX, wanderMaxX);
        float dx = wanderTarget - transform.position.x;
        if (Mathf.Abs(dx) < 0.1f)
        {
            wanderPause = Random.Range(1.5f, 4f);        // seisoskelee ja huojuu
            if (idleFacing != 0) facingRight = idleFacing > 0;
            wanderTarget = Random.Range(wanderMinX, wanderMaxX);
            return;
        }
        moving = true;
        facingRight = dx > 0f;
        float sway = Mathf.Sin(Time.time * 1.7f + GetInstanceID()) * 0.25f;   // humalainen kulku: pientä sivuttaisheilahtelua
        Move(new Vector2(Mathf.Sign(dx) * moveSpeedX * 0.6f, sway) * dt);
    }

    /// Tappelua lähellä: hereillä oleva (ei kaatunut) hahmo annetun etäisyyden sisällä (sivulle; syvyys painotettu).
    public static bool FightNear(Vector2 pos, float range)
    {
        foreach (var e in All)
        {
            if (e == null || !e.isActiveAndEnabled || e.IsDead || !e.awake) continue;
            Vector3 q = e.transform.position;
            if (Mathf.Abs(q.x - pos.x) < range && Mathf.Abs(q.y - pos.y) < range * 0.6f) return true;
        }
        return false;
    }

    /// Onko lähellä pystyssä olevia vihollisia (ei liittolaisia): esim. tanssia ei aloiteta tappelun keskellä.
    public static bool HostileNear(Vector3 pos, float range)
    {
        foreach (var e in All)
            if (e != null && e.isActiveAndEnabled && !e.ally && !e.IsDead && e.awake && Mathf.Abs(e.transform.position.x - pos.x) < range) return true;
        return false;
    }

    void OnEnable() { All.Add(this); }
    /// Herää heti (portsarit tulevat ovesta tappelun alkaessa).
    public void WakeUp() { awake = true; }
    /// Rauhallinen esitys (calmIdleSprites) alkaa alusta kuvasta 0 (taikurin showroom-esitys).
    public void RestartCalmShow() { animClock = 0f; }
    public float CalmShowLength => Has(calmIdleSprites) ? calmIdleSprites.Length * Mathf.Max(0.01f, idleFrameTime) : 0f;
    void OnDisable() { All.Remove(this); if (heldBottle != null) { heldBottle.Drop(); heldBottle = null; } }   // pois pelistä: kädessä oleva piirakka ei jää jumiin

    static Sprite[] punkCrossShared; static bool punkCrossTried;
    /// Punkkarin takakäden suora (Resources/Punkkari/punk_takasuora: 5 kuvaa 512 x 384). Palautus: jatkokuva 4, sitten kuvat 3, 2, 1.
    static Sprite[] PunkCrossSprites()
    {
        if (!punkCrossTried)
        {
            punkCrossTried = true;
            var tx = Resources.Load<Texture2D>("Punkkari/punk_takasuora");
            if (tx != null && tx.width >= 2560 && tx.height >= 384)
            {
                var f = new Sprite[5];
                for (int i = 0; i < 5; i++) { f[i] = Sprite.Create(tx, new Rect(i * 512, 0, 512, 384), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect); f[i].name = "punk_takasuora_" + i; }
                // veto kiihtyy (kuva 0 pitkään, 1 lyhyemmin, 2 hetken), osuma kuvassa indeksi 6, jatkokuva, paluu
                // jatkokuva (4) pidetään kuusinkertaisena: ojennettu isku näkyy pitkään ja iskee tehokkaammin
                punkCrossShared = new[] { f[0], f[0], f[0], f[1], f[1], f[2], f[3], f[4], f[4], f[4], f[4], f[4], f[4], f[3], f[2], f[1] };
            }
        }
        return punkCrossShared;
    }

    /// Punkkarin kombot: jab + takakäden suora (JS) ja jab + suora + pusku (JSP); iskun jälkeen joskus kierto selän taakse.
    void SetupPunkCombos()
    {
        var cross = PunkCrossSprites();
        if (cross == null || Has(punch2Sprites)) return;
        punch2Sprites = cross; punch2ImpactFrame = 6; punch2TimeScale = 0.7f; punch2Damage = 11; punch2Knockdown = false; punch2Chance = 0.15f; punch2LaunchUp = 0f;
        combos = new[] { "JS", "JS", "JSP" }; comboChance = 0.4f; comboWindupScale = 0.6f; comboGap = 0.08f;
        altChance = Mathf.Min(altChance, 0.3f);
        postHitFlankChance = 0.3f;
    }

    /// Lippiksen takasuora ja kombo JSP (jab, takasuora, potku); väistö ja counter tulevat LippisBrainista.
    void SetupLippis()
    {
        var cross = LippisBrain.Cross;
        if (cross == null || Has(punch2Sprites)) return;
        punch2Sprites = cross; punch2ImpactFrame = 6; punch2TimeScale = 0.65f; punch2Damage = 12; punch2Knockdown = false; punch2Chance = 0.15f; punch2LaunchUp = 0f;
        combos = new[] { "JSP" }; comboChance = 0.35f; comboWindupScale = 0.6f; comboGap = 0.08f;
        altChance = Mathf.Min(altChance, 0.3f);
    }

    void Awake()
    {
        health = maxHealth;
        if (displayName == "Lippis" && GetComponent<LippisBrain>() == null && LippisBrain.Cross != null) gameObject.AddComponent<LippisBrain>();
        brain = GetComponent<IEnemyBrain>();
        // uusi rokkimimmi (valikko 73) asetti herätysetäisyydeksi -1 (rauhallinen baarin asiakas): dinerin, peltihallin ja junan rokkimimmit hyökkäävät kuten muut vihut
        if (displayName == "Rokkimimmi" && wakeDistance < 0f && (name.StartsWith("Dinerin") || name.StartsWith("Peltihallin") || name.Contains("(vaunu"))) { wakeDistance = name.Contains("(vaunu") ? 8f : 12f; wakeOnFightRadius = 0f; }
        if (displayName == "Rokkimimmi") { maxHealth = Mathf.Max(maxHealth, 125); health = maxHealth; }
        if (displayName == "Pierre") { getUpTime = Mathf.Min(getUpTime, 0.7f); knockArtScale = 1.05f; }   // viemärin Pierre: nopeampi ylösnousu, makaava kuva 5 % isompi (oli pystyssä seisovaa pienempi)   // rokkimimmin energia 125
        if (displayName == "Rokkimimmi" && combos != null && combos.Length > 0) { comboChance = Mathf.Max(comboChance, 0.85f); altChance = Mathf.Min(altChance, 0.1f); }   // kombo (JSJPK) useammin: yksittäinen potku ei vie vuoroa
        if (displayName == "Romuukko") { tireRearmTime = Mathf.Min(tireRearmTime, 8f); clinchChance = Mathf.Max(clinchChance, 0.5f); tireThrowChance = 1f; }   // erikoisliikkeet (rengas, karhunpuristus) useammin
        if (displayName == "Romuukko" || displayName == "Horhe")
        {
            // liian helppoja: aggressiivisemmat. Katkaisevat pelaajan kombon, hyökkäävät tiheämmin, liikkuvat ja juoksevat nopeammin
            breaksCombos = true;
            attackCooldown = Mathf.Min(attackCooldown, 0.4f);
            windupTime *= 0.8f; punchRecoverTime *= 0.75f;
            moveSpeedX *= 1.3f; moveSpeedY *= 1.2f;
            runDistance = Mathf.Min(runDistance, 2.0f);
            comboChance = Mathf.Max(comboChance, 0.75f);
            corneredRange = Mathf.Max(corneredRange, 3.2f);
            retreatChance = 0f;
        }
        if (displayName == "Lätkäfani")
        {
            throwForward = true;   // heittokuvat työntävät eteen (katsomissuuntaan): ei selän taakse
            altChance = Mathf.Max(altChance, 0.4f);
            ownTauntTimer = true; tauntPause = new Vector2(3.5f, 7f); oneSpeakerPerKind = false; tauntNoRepeat = true;   // puhuu usein, vaikka muita puhujia olisi paikalla
            if (altVariants != null) foreach (var v in altVariants) if (v != null && v.hitAllAround) v.weight = Mathf.Max(v.weight, 2.5f);   // pyörähdyspotku useammin (45 % potkuista)
        }
        if (displayName == "Prätkäjätkä") throwArtMirrored = true;
        if (displayName == "Rekkamies") throwArtMirrored = false;   // 10.12.: heitto- ja pöytäkuvat katsovat samaan suuntaan kuin taisteluasento: peilaus sai hänet heittämään selän taakse lentosuuntaan nähden
        if (displayName == "Rekkamies") { throwForward = true; throwFlip = false; throwTurnsAround = false; }   // heittokuvat työntävät eteen (peilattu kuva katsoo heitettävää): vihu lentää samaan suuntaan kuin heitto, ei selän taakse
        if (displayName == "Warden") { throwSpeed = Mathf.Max(throwSpeed, 18f); throwUp = Mathf.Max(throwUp, 7f); }   // Wardenin heitto lennättää kauas (oli oletus 5,5: hero tuskin liikahti)
        if (displayName == "Rekkamies") throwArtScale = 1.35f;   // pöydän nosto- ja heittokuvat on piirretty n. 30 % pienemmiksi kuin taisteluasento: ei kutistu heittäessä (säädettävissä pelin aikana)   // noston ja heiton kuvat katsoivat väärään suuntaan: peilataan (lentosuunta pysyy katsomissuuntana)
        if (displayName == "Horhe" || displayName == "Puliukko")
        {
            // avokämmenläimäykset (Resources/Sfx/horhe/slap1–3): puliukon kaikki iskut, Horhen läpsykombo
            var sl = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; i <= 3; i++) { var c = Resources.Load<AudioClip>("Sfx/horhe/slap" + i); if (c != null) sl.Add(c); }
            if (sl.Count > 0) slapSounds = sl.ToArray();
            punchesAreSlaps = displayName == "Puliukko";
        }
        if (displayName == "Puliukko")
        {
            // puheet puliukko_speak1–3 satunnaisesti (Resources/Sfx/puliukko)
            var sp = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; i <= 3; i++) { var c = Resources.Load<AudioClip>("Sfx/puliukko/puliukko_speak" + i); if (c != null) sp.Add(c); }
            if (sp.Count > 0) { tauntSounds = sp.ToArray(); tauntVolume = Mathf.Max(tauntVolume, 1f); tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; }
        }
        if (displayName == "Pensalenkkari")
        {
            // äänet Resources/Sfx/pensalenkkari: puheet, kipuäänet, iskuhuudot ja kaatumishuuto (ei vaadi valikon uudelleenajoa)
            System.Func<string[], AudioClip[]> load = names => { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var n in names) { var c = Resources.Load<AudioClip>("Sfx/pensalenkkari/pensalenkkari_" + n); if (c != null) l.Add(c); } return l.ToArray(); };
            if (tauntSounds == null || tauntSounds.Length == 0) { var sp = load(new[] { "welcome", "speak1", "speak2", "fight_speak1" }); if (sp.Length > 0) { tauntSounds = sp; tauntPause = new Vector2(5f, 10f); tauntNoRepeat = true; tauntOnWakeChance = 0.7f; } }
            tauntVolume = 0.5f;   // puhe oli kovalla (ensin 20 %, sitten vielä −4 dB): muita puhujia hiljaisemmaksi
            if (hurtSounds == null || hurtSounds.Length == 0) { var pn = load(new[] { "pain1", "pain2", "pain3" }); if (pn.Length > 0) { hurtSounds = pn; hurtVolume = 1f; } }
            if (attackSounds == null || attackSounds.Length == 0) { var ly = load(new[] { "lyo1", "lyo2", "lyo3" }); if (ly.Length > 0) { attackSounds = ly; attackSoundChance = 1f; } }
            if (fallVoice == null) fallVoice = Resources.Load<AudioClip>("Sfx/pensalenkkari/pensalenkkari_fall");
            talksWhenCalm = true;
        }
        if (displayName == "Khan")
        {
            // kipu- ja iskuäänet (pain, hit) haetaan Temppelin kuninkaalta (Resources/Sfx/Kuningas); Khanin puhe khan_speak1-5 (Resources/Sfx/Khan); sotahuuto ja henkäysten huudot soitetaan KhanBrainista
            var kk = Resources.LoadAll<AudioClip>("Sfx/Kuningas");
            AudioClip[] KKV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in kk) if (c != null && c.name.StartsWith(pre)) l.Add(c); l.Sort((a, b) => string.CompareOrdinal(a.name, b.name)); return l.ToArray(); }
            var kPain = KKV("pain"); if (kPain.Length > 0) { hurtSounds = kPain; hurtVolume = 1f; fallVoice = kPain[kPain.Length - 1]; }
            var kHit = KKV("hit"); if (kHit.Length > 0) { attackSounds = kHit; attackSoundChance = 1f; attackVolume = 1f; }
            var kh = Resources.LoadAll<AudioClip>("Sfx/Khan"); var ks = new System.Collections.Generic.List<AudioClip>();
            foreach (var c in kh) if (c != null && c.name.StartsWith("khan_speak")) ks.Add(c);
            ks.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            if (ks.Count > 0) { tauntSounds = ks.ToArray(); tauntVolume = Mathf.Max(tauntVolume, 1f); tauntPause = new Vector2(8f, 15f); tauntNoRepeat = true; tauntOnWakeChance = 0f; talksWhenCalm = false; ownTauntTimer = true; }
        }
        if (displayName == "Taikuri")
        {
            // äänet Resources/Sfx/Taikuri: osuma + kipu (hurt), kaatuminen (fall1/2), tempputaikojen puhe (kun esiintyy rauhassa); ei vaadi valikon uudelleenajoa
            var tkAll = Resources.LoadAll<AudioClip>("Sfx/Taikuri");
            AudioClip[] TKV(params string[] pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in tkAll) if (c != null) foreach (var pf in pre) if (c.name.StartsWith(pf)) { l.Add(c); break; } l.Sort((a, b) => string.CompareOrdinal(a.name, b.name)); return l.ToArray(); }
            var tkHurt = TKV("taikuri_hit", "taikuri_pain"); if (tkHurt.Length > 0) { hurtSounds = tkHurt; hurtVolume = 1f; }
            var tkFall = TKV("taikuri_fall"); if (tkFall.Length > 0) { fallVoice = tkFall[0]; if (tkFall.Length > 1) fallVoiceAlt = tkFall[1]; fallVoiceVolume = 1f; }
            var tkTalk = TKV("taikuri_temppu"); if (tkTalk.Length > 0) { tauntSounds = tkTalk; tauntVolume = Mathf.Max(tauntVolume, 1f); tauntPause = new Vector2(6f, 11f); tauntNoRepeat = true; tauntOnWakeChance = 0f; talksWhenCalm = true; ownTauntTimer = true; }
        }
        if (displayName == "Horhe" || displayName == "Metsuri" || displayName == "Kapteeni" || displayName == "Romuukko" || displayName == "Deacon" || displayName == "Gustav" || displayName == "Joulupukki" || displayName == "Yakuza-pomo" || displayName == "Don Kurinai" || displayName == "Rottakeisari" || displayName == "Pierre" || displayName == "Timppa" || displayName == "Koe-olento" || displayName == "Kenraali" || displayName == "Nokkamies" || displayName == "Khan" || displayName == "Lokki") isBoss = true;
        if (displayName == "Horhe")
        {
            // repliikit horhe_speak1, 2, … vuorotellen; kipuäänet horhe_grunt1, 2, … osumista
            var sp = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; i <= 9; i++) { var c = Resources.Load<AudioClip>("Sfx/horhe/horhe_speak" + i); if (c != null) sp.Add(c); }
            if (sp.Count > 0) { tauntSounds = sp.ToArray(); tauntVolume = Mathf.Max(tauntVolume, 1f); tauntPause = new Vector2(8f, 14f); tauntNoRepeat = false; tauntOnWakeChance = 1f; }
            var gr = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; i <= 9; i++) { var c = Resources.Load<AudioClip>("Sfx/horhe/horhe_gasp" + i); if (c != null) gr.Add(c); }
            if (gr.Count > 0) { hurtSounds = gr.ToArray(); hurtVolume = 1f; }
            fallVoice = Resources.Load<AudioClip>("Sfx/horhe/horhe_kaatuminen");
            getUpVoice = Resources.Load<AudioClip>("Sfx/horhe/horhe_ylosnousu");
            // välipomo: kestävämpi; läpsykombo vain mausteena (10.12.: 0,55 -> 0,12, läpsyjä tuli liikaa ja tappelu oli tylsä)
            slapChance = 0.12f;
            maxHealth = Mathf.Max(maxHealth, 360); health = maxHealth;
            attackCooldown = Mathf.Min(attackCooldown, 0.9f);
            blockChance = Mathf.Max(blockChance, 0.4f); maxBlocksInRow = Mathf.Max(maxBlocksInRow, 2); guardWhenHurt = true;   // torjuu, myös kesken kombon
            barThrowChance = Mathf.Max(barThrowChance, 0.6f);
            punch2Uppercut = !(punch2Sprites != null && punch2Sprites.Length > 0 && punch2Sprites[0] != null && punch2Sprites[0].name.StartsWith("horhe_suora"));   // vanha takakoukku lennätti; uusi takasuora (10.12.) on tavallinen isku
            punch2Damage = Mathf.Max(punch2Damage, 16); punch2Chance = Mathf.Max(punch2Chance, 0.45f);
            bool knee = punch3Sprites != null && punch3Sprites.Length > 0 && punch3Sprites[0] != null && punch3Sprites[0].name.StartsWith("horhe_polvi");
            if (knee)
            {   // polvipotku (10.12.): nopea, liukuu eteen, ei kaada
                hammerArt = false; punch3Unblockable = false; punch3Knockdown = false; punch3IsPunch = false;
                punch3WindupTime = 0.28f; punch3RecoverTime = 0.34f; punch3Damage = 14; punch3Reach = 1.7f; punch3Glide = 3.2f;
                punch3Chance = Mathf.Max(punch3Chance, 0.35f);
            }
            else { hammerArt = true; punch3Unblockable = true; punch3WindupTime = Mathf.Max(punch3WindupTime, 0.75f); }
            if (uppercutTimes != null && uppercutTimes.Length > 0 && Has(uppercutSprites))
            {   // alakoukku (10.12.): lennättää heron kattoon kuten vanha takakoukku; nopea alku
                uppercutChance = Mathf.Max(uppercutChance, 0.3f); uppercutWindupTime = 0.6f; uppercutRecoverTime = 0.73f;
                uppercutDamage = Mathf.Max(uppercutDamage, 22); uppercutReach = 2.0f; uppercutHeroUp = 24f;
            }
            // kombot (käyttäjä 10.12.): J suora, S takasuora, K polvipotku, U alakoukku, L potkukombo, H heitto
            if (Has(uppercutSprites) && punch3Sprites != null && punch3Sprites.Length >= 12)
            {
                combos = new[] { "JSK", "JSL", "JKU", "JSKH" };
                kickComboSpeed = 1.8f; runKneeTackle = true;
                comboChance = 0.65f; comboWindupScale = 0.6f; comboGap = 0.06f;
                uppercutChance = 0.12f; punch3Chance = 0.12f;   // yksittäisinä harvemmin: tulevat pääosin kombojen kautta
            }
            if (grabTimes != null && grabTimes.Length > 0 && Has(grabSprites))
            {   // heitto (10.12.): ote rinnuksista, kääntö ja matala viskaus taakse, hero liukuu lattiaa pitkin
                grabsHero = true; grabChance = 0.12f; grabVsBlockChance = 0.75f;   // suojaavaa heroa heitetään (käyttäjä 10.12.)
                grabRange = 1.25f; slideThrow = true; throwSpeed = 13f; throwUp = 2.2f; throwDamage = Mathf.Max(throwDamage, 20);
            }
            // läpsykombo liukuu reilusti eteen (10 läpsyä ≈ 5 yksikköä)
            slapGlide = true; slapStep = Mathf.Max(slapStep, 0.5f); slapReach = Mathf.Max(slapReach, 2.9f);
            // vaarallisempi läpsykombo: nopeammat ja kovemmat läpsyt, 12 kpl, viimeinen kaataa lujaa; suoja murtuu viidennestä torjutusta läpsystä
            slapCount = slapSprites != null && slapSprites.Length >= 24 ? 10 : Mathf.Max(slapCount, 12); slapDamage = Mathf.Max(slapDamage, 5); slapFinalDamage = Mathf.Max(slapFinalDamage, 18);
            slapTime = Mathf.Min(slapTime, 0.16f); slapWindup = Mathf.Min(slapWindup, slapSprites != null && slapSprites.Length >= 24 ? 0.5f : 0.85f);   // uusi läpsysarja: lataus 0,5 s (käyttäjä 10.12.)
            slapGuardBreak = 5;
            // tuplanyrkkivasaran ääni myös läpsykombon lataukseen
            var hv = Resources.Load<AudioClip>("Sfx/horhe/horhe_vasara");
            if (hv != null) { slapWindupSounds = new[] { hv }; punch3WindupSounds = new[] { hv }; }
            heroDownLaugh = Resources.Load<AudioClip>("Sfx/horhe/horhe_nauru");
            helpShout = Resources.Load<AudioClip>("Sfx/horhe/horhe_avunhuuto");
            // juoksu (horhe_juoksu, 14 kuvaa = kaksi askelta): selvästi kävelyä nopeampi, askel noin 2 yksikköä
            if (hv != null) kickComboSounds = new[] { hv };   // potkuihin sama ääni kuin tuplanyrkkivasaraan
            if (runSprites != null && runSprites.Length >= 8) { runSpeedMultiplier = Mathf.Max(runSpeedMultiplier, 2.1f); runFrameTime = runSprites.Length >= 18 ? 0.045f : 0.055f; }   // uusi juoksu (19 kuvaa = yksi sykli videosta, 10.12.2026)
        }
        if (displayName == "Tanya")   // äänet Resources/Sfx/Tanya: kipu, iskut, erikoisliikkeiden huuto (heitto, tuplapotku, käsinseisontapotku), puhe, taisteluhuuto ja voitto; sama kaikissa sceneissä
        {
            var tn = Resources.LoadAll<AudioClip>("Sfx/Tanya");
            AudioClip[] TV(params string[] pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in tn) if (c != null) foreach (var pf in pre) if (c.name.StartsWith(pf)) { l.Add(c); break; } return l.ToArray(); }
            var tnPain = TV("pain"); if (tnPain.Length > 0) { hurtSounds = tnPain; hurtVolume = 1f; fallVoice = tnPain[tnPain.Length - 1]; }
            var tnHit = TV("hit"); if (tnHit.Length > 0) { attackSounds = tnHit; attackSoundChance = 0.85f; }
            var tnSpecial = TV("special"); if (tnSpecial.Length > 0) { throwSounds = tnSpecial; altWindupSounds = tnSpecial; doubleKickSounds = tnSpecial; }
            var tnTalk = TV("speak", "fightspeak"); if (tnTalk.Length > 0) { tauntSounds = tnTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }
            var tnWin = TV("voitto"); if (tnWin.Length > 0) { heroDownLaugh = tnWin[0]; knockdownShoutChance = 0.3f; }
        }
        if (displayName == "Don")   // äänet Resources/Sfx/Don: kipu, kaatuminen, iskut, ilmalento, voitto, kuolema (defeated), puhe ja käsky vartijoille (ohjaa)
        {
            var dn = Resources.LoadAll<AudioClip>("Sfx/Don");
            AudioClip[] DV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in dn) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var dnPain = DV("pain"); if (dnPain.Length > 0) { hurtSounds = dnPain; hurtVolume = 1f; }
            var dnFall = DV("fall"); if (dnFall.Length > 0) fallVoice = dnFall[0];
            var dnHit = DV("hit"); if (dnHit.Length > 0) { attackSounds = dnHit; attackSoundChance = 0.85f; }
            var dnFly = DV("ilmalento"); if (dnFly.Length > 0) launchVoice = dnFly[0];
            var dnWin = DV("voitto"); if (dnWin.Length > 0) { heroDownLaugh = dnWin[0]; knockdownShoutChance = 0.3f; }
            var dnDead = DV("defeated"); if (dnDead.Length > 0) { deathVoice = dnDead[0]; deathVoiceVolume = 1f; }
            var dnCmd = DV("ohjaa"); if (dnCmd.Length > 0) commandVoice = dnCmd[0];
            var dnTalk = DV("speak"); if (dnTalk.Length > 0) { tauntSounds = dnTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }
        }
        if (displayName == "Melvin")   // omat äänet Resources/Sfx/Melvin: ilmalento ja puhe; muuten perusäänet (kipu, iskut)
        {
            var mv = Resources.LoadAll<AudioClip>("Sfx/Melvin");
            AudioClip[] MV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in mv) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var mvFly = MV("ilmalento"); if (mvFly.Length > 0) launchVoice = mvFly[0];
            var mvTalk = MV("speak"); if (mvTalk.Length > 0) { tauntSounds = mvTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }
        }
        if (displayName == "Amatsoni")   // äänet Resources/Sfx/Amatsoni: kipu, iskut (hit + potkuhit), kaatoisku (koukut, vastaisku, erikoisliike), kaatuminen, ilmalento ja puhe
        {
            var am = Resources.LoadAll<AudioClip>("Sfx/Amatsoni");
            AudioClip[] AV(params string[] pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in am) if (c != null) foreach (var pf in pre) if (c.name.StartsWith(pf)) { l.Add(c); break; } return l.ToArray(); }
            var amPain = AV("pain"); if (amPain.Length > 0) { hurtSounds = amPain; hurtVolume = 1f; }
            var amFall = AV("fall"); if (amFall.Length > 0) fallVoice = amFall[0]; else if (amPain.Length > 0) fallVoice = amPain[amPain.Length - 1];
            var amHit = AV("hit", "potkuhit"); if (amHit.Length > 0) { attackSounds = amHit; attackSoundChance = 1f; attackVolume = 1f; }
            var amKo = AV("kaatoisku"); if (amKo.Length > 0) altWindupSounds = amKo;
            var amFly = AV("ilmalento"); if (amFly.Length > 0) launchVoice = amFly[0];
            var amTalk = AV("speak"); if (amTalk.Length > 0) { tauntSounds = amTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }
        }
        if (displayName == "Temppelin kuningas")   // äänet Resources/Sfx/Kuningas: kipu, iskut (hit), kaatuminen, ylösnousu, voitto ja puhe (speak); tulipallo, heittohuuto ja tervehdys (welcome) soitetaan KingBrainista
        {
            var kn = Resources.LoadAll<AudioClip>("Sfx/Kuningas");
            AudioClip[] KV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in kn) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var knPain = KV("pain"); if (knPain.Length > 0) { hurtSounds = knPain; hurtVolume = 1f; }
            var knFall = KV("fall"); if (knFall.Length > 0) fallVoice = knFall[0]; else if (knPain.Length > 0) fallVoice = knPain[knPain.Length - 1];
            var knHit = KV("hit"); if (knHit.Length > 0) { attackSounds = knHit; attackSoundChance = 1f; attackVolume = 1f; }
            var knUp = KV("nousu"); if (knUp.Length > 0) { getUpVoice = knUp[0]; getUpVoiceChance = 0.15f; getUpVoiceGap = 25f; }   // Eldo sanoo nousurepliikin vain harvoin
            var knWin = KV("voitto"); if (knWin.Length > 0) { heroDownLaugh = knWin[0]; knockdownShoutChance = 0.4f; }
            var knTalk = KV("speak"); if (knTalk.Length > 0) { tauntSounds = knTalk; tauntPause = new Vector2(7f, 14f); tauntNoRepeat = true; tauntOnWakeChance = 0f; talksWhenCalm = false; ownTauntTimer = true; }
        }
        if (displayName == "Luurankosoturi")   // äänet Resources/Sfx/Luuranko: kipu, iskut (hit), potku, ilmalento, voitto, puhe, räjähdys; luunheitto ja hyppypotku soitetaan SkeletonBrainista. Joukossa ääniä rajataan (harva puhe).
        {
            var sk = Resources.LoadAll<AudioClip>("Sfx/Luuranko");
            AudioClip[] SV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in sk) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var skPain = SV("pain"); if (skPain.Length > 0) { hurtSounds = skPain; hurtVolume = 0.8f * 0.708f; fallVoice = skPain[skPain.Length - 1]; }   // luurankojen äänet -3 dB
            var skHit = SV("hit"); if (skHit.Length > 0) { attackSounds = skHit; attackSoundChance = 0.5f; attackVolume = 0.9f * 0.708f; }
            var skKick = SV("potku"); if (skKick.Length > 0) punch3WindupSounds = skKick;
            var skFly = SV("ilmalento"); if (skFly.Length > 0) { launchVoice = skFly[0]; launchVoiceVolume = 0.3f * 0.708f; fallVoiceVolume = 0.3f * 0.708f; }
            var skWin = SV("voitto"); if (skWin.Length > 0) { heroDownLaugh = skWin[Random.Range(0, skWin.Length)]; knockdownShoutChance = 0.25f; winVolume = 0.708f; }
            var skTalk = SV("speak"); if (skTalk.Length > 0) { tauntSounds = skTalk; tauntVolume = 0.708f; tauntPause = new Vector2(10f, 22f); tauntNoRepeat = true; tauntOnWakeChance = 0f; talksWhenCalm = false; ownTauntTimer = true; }
            var skBurst = SV("rajahdys"); if (skBurst.Length > 0) { burstSounds = skBurst; burstVolume = 0.708f; }
        }
        if (displayName == "Timppa")
        {   // heitto: tarttuu vasta aivan läheltä (ei kauempaa kurottamalla); kurotus näkyy hetken ennen kuin ote tarttuu
            grabRange = Mathf.Min(grabRange, 1.15f); grabReachTime = Mathf.Max(grabReachTime, 0.22f);
        }
        if (displayName == "Timppa")   // äänet Resources/Sfx/Timppa: kipu (pain1-3), iskut (hit1-3), heitto (myös vasaran veto) ja puhe (speak)
        {
            var tp = Resources.LoadAll<AudioClip>("Sfx/Timppa");
            AudioClip[] TPV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in tp) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var tpPain = TPV("pain"); if (tpPain.Length > 0) { hurtSounds = tpPain; hurtVolume = 1f; fallVoice = tpPain[tpPain.Length - 1]; }
            var tpHit = TPV("hit"); if (tpHit.Length > 0) { attackSounds = tpHit; attackSoundChance = 0.7f; attackVolume = 1f; }
            var tpThrow = TPV("heitto"); if (tpThrow.Length > 0) { throwSounds = tpThrow; altWindupSounds = tpThrow; }
            var tpTalk = TPV("speak"); if (tpTalk.Length > 0) { tauntSounds = tpTalk; tauntPause = new Vector2(8f, 16f); tauntNoRepeat = true; tauntOnWakeChance = 0.8f; talksWhenCalm = false; ownTauntTimer = true; }
        }
        if (displayName == "Betty") noEdgeDrop = true;
        if (displayName == "Betty")   // äänet Resources/Sfx/Betty: kipu, iskut (hit + polvipotku), taklaus, kaatuminen, ylösnousu, voitto ja puhe; sama kaikissa sceneissä
        {
            var bt = Resources.LoadAll<AudioClip>("Sfx/Betty");
            AudioClip[] BV(params string[] pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in bt) if (c != null) foreach (var pf in pre) if (c.name.StartsWith(pf)) { l.Add(c); break; } return l.ToArray(); }
            var btPain = BV("pain"); if (btPain.Length > 0) { hurtSounds = btPain; hurtVolume = 1f; }
            var btFall = BV("fall"); if (btFall.Length > 0) fallVoice = btFall[0]; else if (btPain.Length > 0) fallVoice = btPain[btPain.Length - 1];
            var btHit = BV("hit", "polvipotku"); if (btHit.Length > 0) { attackSounds = btHit; attackSoundChance = 0.85f; }
            var btTackle = BV("taklaus"); if (btTackle.Length > 0) { altWindupSounds = btTackle; }
            var btUp = BV("nousu"); if (btUp.Length > 0) { getUpVoice = btUp[0]; if (btUp.Length > 1) getUpVoiceAlt = btUp[1]; }
            var btFly = BV("ilmalento"); if (btFly.Length > 0) launchVoice = btFly[0];
            var btWin = BV("voitto"); if (btWin.Length > 0) { heroDownLaugh = btWin[0]; knockdownShoutChance = 0.3f; }
            var btTalk = BV("speak"); if (btTalk.Length > 0) { tauntSounds = btTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }
        }
        if (displayName == "Gestapo" || displayName == "Kenraali" || displayName == "Nokkamies")   // omat äänet Resources/Sfx/Gestapo (Kenraalilla väliaikaisesti samat): kipu, iskut, ilmalento, ylösnousu, voitto ja puhe
        {
            var gp = Resources.LoadAll<AudioClip>("Sfx/Gestapo");
            AudioClip[] GV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in gp) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var gpPain = GV("pain"); if (gpPain.Length > 0) { hurtSounds = gpPain; hurtVolume = 1f; fallVoice = gpPain[gpPain.Length - 1]; }
            var gpHit = GV("hit"); if (gpHit.Length > 0) { attackSounds = gpHit; attackSoundChance = 0.85f; }
            var gpFly = GV("ilmalento"); if (gpFly.Length > 0) launchVoice = gpFly[0];
            var gpUp = GV("nousu"); if (gpUp.Length > 0) getUpVoice = gpUp[0];
            var gpWin = GV("voitto"); if (gpWin.Length > 0) { heroDownLaugh = gpWin[0]; knockdownShoutChance = 0.3f; }
            var gpTalk = GV("speak"); if (gpTalk.Length > 0) { tauntSounds = gpTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }
        }
        if (displayName == "Jakuza" || displayName == "Mongolisoturi" || displayName == "Vartija")   // Mongolisoturilla samat äänet kuin Jakuzalla. Äänet Resources/Sfx/Jakuza: kipu, iskut, kampitus (sweepkick = liukupotku), ilmalento, ylösnousu, voitto ja puhe; sama kaikissa sceneissä
        {
            var jk = Resources.LoadAll<AudioClip>("Sfx/Jakuza");
            AudioClip[] JV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in jk) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var jkPain = JV("pain"); if (jkPain.Length > 0) { hurtSounds = jkPain; hurtVolume = 1f; fallVoice = jkPain[jkPain.Length - 1]; }
            var jkHit = JV("hit"); if (jkHit.Length > 0) { attackSounds = jkHit; attackSoundChance = 0.85f; }
            var jkSweep = JV("sweepkick"); if (jkSweep.Length > 0) { altWindupSounds = jkSweep; }
            var jkFly = JV("ilmalento"); if (jkFly.Length > 0) launchVoice = jkFly[Random.Range(0, jkFly.Length)];
            var jkUp = JV("nousu"); if (jkUp.Length > 0) getUpVoice = jkUp[0];
            var jkWin = JV("voitto"); if (jkWin.Length > 0) { heroDownLaugh = jkWin[Random.Range(0, jkWin.Length)]; knockdownShoutChance = 0.3f; }
            var jkTalk = JV("speak"); if (jkTalk.Length > 0) { tauntSounds = jkTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true;
                if (displayName == "Jakuza") { tauntPause = new Vector2(12f, 22f); tauntOnWakeChance = 0.3f; ownTauntTimer = false; } }   // useita Jakuzoja: jaettu puhevuoro, harvempi puhe
        }
        if (displayName == "Kapteeni")   // Rosvokapteenin omat äänet Resources/Sfx/Rosvokapteeni (welcome, speak, pain, hit, erikois, lataus, nousu, fall, voitto, puoliva = 50 % elämää, neljannes = 25 %)
        {
            var rcAll = Resources.LoadAll<AudioClip>("Sfx/Rosvokapteeni");
            AudioClip[] RC(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in rcAll) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var rcPain = RC("pain"); if (rcPain.Length > 0) { hurtSounds = rcPain; hurtVolume = 1f; }
            var rcHit = RC("hit"); if (rcHit.Length > 0) { attackSounds = rcHit; attackSoundChance = 0.85f; }
            var rcSp = RC("erikois"); if (rcSp.Length > 0) altSwingSounds = rcSp;
            var rcCh = RC("lataus"); if (rcCh.Length > 0) altWindupSounds = rcCh;
            var rcUp = RC("nousu"); if (rcUp.Length > 0) { getUpVoices = rcUp; }
            var rcFall = RC("fall"); if (rcFall.Length > 0) fallVoice = rcFall[0];
            var rcWin = RC("voitto"); if (rcWin.Length > 0) { heroDownLaugh = rcWin[Random.Range(0, rcWin.Length)]; knockdownShoutChance = 0.3f; }
            var rcDead = RC("defeated"); if (rcDead.Length > 0) { deathVoice = rcDead[0]; deathVoiceVolume = 1f; }
            var rcMid = RC("puoliva"); if (rcMid.Length > 0) { midHealthVoice = rcMid[0]; lowHealthVolume = 1f; }
            var rcLow = RC("neljannes"); if (rcLow.Length > 0) { lowHealthVoice = rcLow[0]; damagedFraction = 0.25f; lowHealthVolume = 1f; }
            var rcTalk = RC("speak"); var rcWel = RC("welcome");
            if (rcTalk.Length > 0) { tauntSounds = rcTalk; tauntPause = new Vector2(8f, 15f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }
            if (rcWel.Length > 0) { var calm = new System.Collections.Generic.List<AudioClip>(rcWel); calmTauntSounds = calm.ToArray(); if (tauntSounds == null || tauntSounds.Length == 0) tauntSounds = rcWel; }
        }
        if (displayName == "Robottipomo")   // laboratorion pomo: täysin oma vihollinen; äänet Resources/Sfx/Robottipomo (osuma, kaatuminen, nousu, askeleet, iskut)
        {
            var rpAll = Resources.LoadAll<AudioClip>("Sfx/Robottipomo");
            AudioClip[] RP(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in rpAll) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            // osuessa oma osuma-ääni sekä pannun ja tynnyrin/jerrykannun metalliääni (kuten Kuurobotilla), satunnaisesti
            {
                var rpHl = new System.Collections.Generic.List<AudioClip>(RP("osuma"));
                var rpPan = Resources.Load<AudioClip>("Sfx/Kuurobotti/pan_hit"); if (rpPan == null) rpPan = Resources.Load<AudioClip>("Sfx/Pan/pannu_hit_2");
                if (rpPan != null) { rpHl.Add(rpPan); rpHl.Add(rpPan); }
                foreach (var bc in Resources.LoadAll<AudioClip>("Sfx/Barrel")) if (bc != null) rpHl.Add(bc);
                if (rpHl.Count > 0) { hurtSounds = rpHl.ToArray(); alternateHurt = false; hurtVolume = 1f; }
            }
            var rpFall = RP("kaatuminen"); if (rpFall.Length > 0) { fallVoice = rpFall[0]; fallVoiceVolume = 1f; }
            var rpUp = RP("nousu"); if (rpUp.Length > 0) getUpVoice = rpUp[0];
            var rpStep = RP("askel"); if (rpStep.Length > 0) stepSounds = rpStep;
            var rpHit = RP("isku"); if (rpHit.Length > 0) { attackSounds = rpHit; attackSoundChance = 1f; }
            var rpDeath = RP("kuolema"); if (rpDeath.Length > 0) { deathVoice = rpDeath[0]; deathVoiceVolume = 1.5f; }   // TILAPÄINEN (Kuurobotin break)
            var rpTalk = RP("puhe"); if (rpTalk.Length > 0) { tauntSounds = rpTalk; tauntPause = new Vector2(7f, 14f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = false; ownTauntTimer = true; tauntVolume = 1f; }   // TILAPÄINEN: puhe1-3 kopioitu Kuurobotilta testausta varten; korvataan pomon omilla
            else tauntSounds = null;
            var rpLow = RP("matala"); if (rpLow.Length > 0) { lowHealthVoice = rpLow[0]; lowHealthVolume = 2.2f; }   // TILAPÄINEN (Kuurobotin lowhealth)
            launchVoice = null; heroDownLaugh = null;
        }
        if (displayName == "Kuurobotti")   // äänet Resources/Sfx/Kuurobotti; osuman ääni on tynnyrin/jerrykannun metalliääni (Resources/Sfx/Barrel, sama kuin Crate)
        {
            var kb = Resources.LoadAll<AudioClip>("Sfx/Kuurobotti");
            AudioClip[] RV2(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in kb) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var rb = Resources.LoadAll<AudioClip>("Sfx/Barrel");
            var pan = RV2("pan");   // Kuurobotti/pan_hit: pannun osumaääni nostettuna (oma kopio, Pan-kansion alkuperäinen ei muutu)   // osuessa vuorotellen paistinpannu ja tynnyri/jerrykannu
            if (rb.Length > 0)
            {
                var hl = new System.Collections.Generic.List<AudioClip>();
                foreach (var bc in rb) { if (pan.Length > 0) hl.Add(pan[hl.Count / 2 % pan.Length]); hl.Add(bc); }
                hurtSounds = hl.ToArray(); alternateHurt = pan.Length > 0; hurtVolume = 1f;
            }
            var kbHit = RV2("hit"); if (kbHit.Length > 0) { attackSounds = kbHit; attackSoundChance = 0.85f; }
            var kbGl = RV2("glitch"); if (kbGl.Length > 0) { fallVoice = kbGl[0]; if (kbGl.Length > 1) fallVoiceAlt = kbGl[1]; damagedTauntSounds = kbGl; shoutsAsSpeech = true; fallVoiceVolume = 1.8f; }   // glitch-äänet ovat käytännössä puhetta: puheen tasolle, ei väkijoukkorajoitinta
            if (GetComponent<DamageSmoke>() == null) gameObject.AddComponent<DamageSmoke>();
            var kbUp = RV2("nousu"); if (kbUp.Length > 0) getUpVoice = kbUp[0];
            var kbBr = RV2("break"); if (kbBr.Length > 0) { deathVoice = kbBr[0]; deathVoiceVolume = 1.5f; }   // break kuuluu puheen tasolla
            var kbLow = RV2("lowhealth"); if (kbLow.Length > 0) { lowHealthVoice = kbLow[0]; lowHealthVolume = 2.2f; }
            var kbTalk = RV2("speak"); if (kbTalk.Length > 0) { tauntSounds = kbTalk; tauntPause = new Vector2(7f, 14f); tauntNoRepeat = true; tauntOnWakeChance = 0.5f; talksWhenCalm = false; ownTauntTimer = true; tauntVolume = 1f; }   // speak1/2 hiljaisia -> nostettu; speak3.wav on tiedostossa vaimennettu 8 dB; ei Jakuzan ääniä
            else tauntSounds = null;
            launchVoice = null; heroDownLaugh = null;
        }
        if (displayName == "Koe-olento")   // äänet Resources/Sfx/Alien: karjaisu soitetaan AlienBrainista (karjaisu.wav); muut (pain, hit, fall, nousu) otetaan käyttöön, kun tiedostot lisätään
        {
            var al = Resources.LoadAll<AudioClip>("Sfx/Alien");
            AudioClip[] ALV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in al) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var alPain = ALV("pain"); if (alPain.Length > 0) { hurtSounds = alPain; hurtVolume = 0.891f; fallVoice = alPain[alPain.Length - 1]; }
            var alFall = ALV("fall"); if (alFall.Length > 0) fallVoice = alFall[0];
            var alHit = ALV("hit"); if (alHit.Length > 0) { attackSounds = alHit; attackSoundChance = 0.85f; }
            var alUp = ALV("nousu"); if (alUp.Length > 0) getUpVoice = alUp[0];
            var alAtk = ALV("attack"); if (alAtk.Length > 0) { attackSounds = alAtk; attackSoundChance = 0.7f; }
            var alIdle = ALV("idle"); if (alIdle.Length > 0) { tauntSounds = alIdle; tauntPause = new Vector2(4f, 9f); tauntNoRepeat = true; tauntOnWakeChance = 1f; talksWhenCalm = true; ownTauntTimer = true; }   // idle-murinat
            else tauntSounds = null;
            attackVolume = 0.9f * 0.891f; tauntVolume = 0.891f; fallVoiceVolume = 0.891f;   // olion äänet -1 dB
            launchVoice = null; heroDownLaugh = null;
        }
        if (displayName == "Prätkäjätkä")   // puheet Resources/Sfx/Motoristi (speak0 = vanha, speak1–4 uudet): puhuu sekä rauhassa että tapellessa kaikissa sceneissä
        {
            var mo = Resources.LoadAll<AudioClip>("Sfx/Motoristi");
            if (mo.Length > 0)
            {
                tauntSounds = mo; tauntVolume = 0.708f; tauntNoRepeat = true;
                tauntPause = new Vector2(7f, 14f); tauntMinDistance = 2f; tauntOnWakeChance = 0.5f; talksWhenCalm = true; ownTauntTimer = true;
            }
        }
        if (displayName == "Rokkimimmi")   // äänet Resources/Sfx/Rokkimimmi: kipu, iskut, potku, lento, ylösnousu ja puhe; sama kaikissa sceneissä
        {
            var rk = Resources.LoadAll<AudioClip>("Sfx/Rokkimimmi");
            AudioClip[] RV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in rk) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var rkPain = RV("pain"); if (rkPain.Length > 0) { hurtSounds = rkPain; hurtVolume = 1f; fallVoice = rkPain[rkPain.Length - 1]; }
            var rkHit = RV("hit"); if (rkHit.Length > 0) { attackSounds = rkHit; attackSoundChance = 0.85f; }
            var rkKick = RV("potku"); if (rkKick.Length > 0) { altWindupSounds = rkKick; altSwingSounds = rkKick; }
            var rkFly = RV("lento"); if (rkFly.Length > 0) launchVoice = rkFly[0];
            var rkUp = RV("nousu"); if (rkUp.Length > 0) getUpVoice = rkUp[0];
            var rkCalm = RV("calm"); if (rkCalm.Length > 0) calmTauntSounds = rkCalm;   // speak3 ja speak4: vain idlessä ennen tappelua
            var rkTalk = RV("speak"); if (rkTalk.Length > 0) { tauntSounds = rkTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }
        }
        if (displayName == "Lippis")   // äänet Resources/Sfx/Lippis: kipu (pain), iskuäänet (hit), puhe (speak) ja ylösnousu (nousu); sama kaikissa sceneissä
        {
            var lp = Resources.LoadAll<AudioClip>("Sfx/Lippis");
            AudioClip[] LV(string pre) { var l = new System.Collections.Generic.List<AudioClip>(); foreach (var c in lp) if (c != null && c.name.StartsWith(pre)) l.Add(c); return l.ToArray(); }
            var lpPain = LV("pain"); if (lpPain.Length > 0) { hurtSounds = lpPain; hurtVolume = 1f; if (lpPain.Length > 2) fallVoice = lpPain[2]; }
            var lpHit = LV("hit"); if (lpHit.Length > 0) { attackSounds = lpHit; attackSoundChance = 0.9f; }
            var lpTalk = LV("speak"); if (lpTalk.Length > 0) { tauntSounds = lpTalk; tauntPause = new Vector2(6f, 12f); tauntNoRepeat = true; tauntOnWakeChance = 0.6f; talksWhenCalm = true; ownTauntTimer = true; }   // puhuu sekä rauhassa että tapellessa
            var lpUp = LV("nousu"); if (lpUp.Length > 0) getUpVoice = lpUp[0];
        }
        // pelihallin melu: nämä eivät puhu rauhassa ennen tappelua (vain heränneinä)
        if (displayName == "Jakuza" || displayName == "Tanya") { talksWhenCalm = false; quietUntilFight = true; }
        if (displayName == "Metsuri")
        {
            appearAfterOthers = true;   // katon pomo tulee vasta, kun muut on voitettu (myös vanhoissa sceneissä)
            // taklausjuoksu ruudun päästä päähän on pääliike: vähemmän kävelyä
            chargeToEdge = true; chargeRange = 24f; chargeMinRange = 3.6f; altChance = Mathf.Max(altChance, 0.9f);   // taklaus vain kauempaa: lähellä lyö nyrkein
            // juoksee lähes koko ajan (kävelykuvat vain aivan lähellä) ja taklaa useammin, varsinkin kun pelaaja on ahdistettu nurkkaan
            if (!HasLocomotion(runSprites) && HasLocomotion(walkSprites)) runSprites = walkSprites;
            runSpeedMultiplier = Mathf.Max(runSpeedMultiplier, 1.9f); runFrameTime = 0.055f;
            runDistance = 1.6f; corneredRange = 3.4f;
            breaksCombos = true;                                                   // katkaisee pelaajan kombon (vatsatöytäisy), ei hakattavissa nurkkaan
            punch3Chance = Mathf.Max(punch3Chance, 0.4f); uppercutChance = Mathf.Max(uppercutChance, 0.3f);   // erikoisliikkeitä useammin
            punch3LaunchX = Mathf.Max(punch3LaunchX, 14f); punch3LaunchUp = Mathf.Max(punch3LaunchUp, 7f); altKnockSpeed = Mathf.Max(altKnockSpeed, 13f);   // erikoisiskut (iso koukku, taklaus) lennättävät kauemmas
            bellyBlockChance = Mathf.Max(bellyBlockChance, 0.4f);   // suojaa vatsatöytäisy-liikkeellä
            bellyCounterChance = Mathf.Max(bellyCounterChance, 0.85f); bellyCounterAfterHits = Mathf.Min(Mathf.Max(bellyCounterAfterHits, 1), 2);
            attackRange = Mathf.Max(attackRange, 2.1f); punchActiveTime = Mathf.Max(punchActiveTime, 0.18f);   // iskut yltävät ja osuvat paremmin
            altNearChance = Mathf.Min(Mathf.Max(altNearChance, 0.2f), 0.2f); bellyChance = Mathf.Min(bellyChance, 0.15f);   // lähellä enimmäkseen nyrkit (suora, yläisku, koukku, kombot)
            comboChance = Mathf.Max(comboChance, 0.55f);
            attackCooldown = Mathf.Min(attackCooldown, 0.6f);
            altTimeScale = Mathf.Min(altTimeScale, 1.2f);
        }
        // vanhentunut kuvaviittaus (sheet leikattu uudelleen) näkyisi tyhjänä ruutuna: poistetaan puuttuvat kuvat sarjoista
        idleSprites = StripMissing(idleSprites); walkSprites = StripMissing(walkSprites); runSprites = StripMissing(runSprites);
        SortAnimationFrames(idleSprites);
        SortAnimationFrames(walkSprites);
        SortAnimationFrames(runSprites);
        if (displayName == "Prätkäjätkä" && runSprites != null && runSprites.Length == 27 && runSprites[0] != null && runSprites[0].name.StartsWith("motoristi_juoksu_uusi_")) runFrameTime = 1f / 30f;
        if (startsWithTire) SetTire(true);
        if (startsWithStand) SetStand(true);
        SortAnimationFrames(punch2Sprites);
        SortAnimationFrames(walkTalkSprites);
        SortAnimationFrames(punchSprites);
        SortAnimationFrames(altAttackSprites);
        SortAnimationFrames(grabSprites);
        SortAnimationFrames(hurtSprites);
        // blockSprites: järjestys asetetaan editorissa (voi sisältää toistoja)
        SortAnimationFrames(bellySprites);
        SortAnimationFrames(knockdownSprites);
        SortAnimationFrames(getUpSprites);
        SortAnimationFrames(flipThrownSprites);
        SortAnimationFrames(headlockThrownSprites);
        SortAnimationFrames(headlockFlightSprites);
        SortAnimationFrames(kneeHeldSprites);
        if (displayName == "Punkkari") SetupPunkCombos();
        if (displayName == "Lippis") SetupLippis();
        if (shadow != null && shadow.sprite == null) shadow.sprite = PlayerController.CreateShadowSprite();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        // Horhen äänet on tasattu tiedostoihin samalle tasolle kuin muiden puheet (Tools/AudioLevels/level_hits.py): ei enää erillistä vaimennusta (oli 0,55)
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        cooldown = Random.Range(0.5f, 1.2f);
    }

    void Start()
    {
        ApplyGenericVoice();
        ApplyCapTiming();
        playerCache = Players.Primary;
        groundHeight = TargetGround();
        if (idleFacing != 0) facingRight = idleFacing > 0;
        CacheBouncerTemplate();
        CacheHelperTemplate();
    }

    /// Piilotettu alkuperäinen portsari Horhen avunhuutoa varten: kuolleet vihut tuhotaan, joten jos kaikki kentän portsarit on voitettu,
    /// kopioitavaa ei muuten löytyisi eikä apu tulisi.
    static GameObject bouncerTemplate;
    void CacheBouncerTemplate()
    {
        if (bouncerTemplate != null || displayName != "Portsari" || name.Contains("Horhen apu") || name.Contains("(malli)")) return;
        bouncerTemplate = Instantiate(gameObject, transform.parent);
        bouncerTemplate.name = "Portsari (malli)";
        bouncerTemplate.SetActive(false);
    }

    [Tooltip("Pomo (Metsuri): ilmestyy vasta, kun muut lähistön vihut on voitettu, ja juoksee ruudun reunasta sisään.")]
    public bool appearAfterOthers;
    bool waitingToAppear;

    /// Odottaa piilossa, kunnes muita vihuja ei ole enää pystyssä lähistöllä; sitten tulee ruudun oikeasta reunasta.
    bool WaitToAppear()
    {
        if (!appearAfterOthers || awake) { waitingToAppear = false; return false; }
        Vector3 me = transform.position;
        bool others = false;
        foreach (var e in All)
            if (e != this && e != null && e.isActiveAndEnabled && !e.ally && !e.IsDead && Mathf.Abs(e.transform.position.x - me.x) < 60f) { others = true; break; }
        var cam = Camera.main;
        bool heroNear = player != null && Mathf.Abs(player.transform.position.x - me.x) < 60f;
        if (others || !heroNear || cam == null)
        {
            waitingToAppear = true;
            if (body != null) body.enabled = false;
            if (shadow != null) shadow.enabled = false;
            return true;
        }
        // kaikki muut kaatuneet: juoksee sisään ruudun oikeasta reunasta
        waitingToAppear = false;
        float halfW = cam.orthographicSize * cam.aspect;
        transform.position = new Vector3(cam.transform.position.x + halfW + 1.2f, me.y, me.z);
        if (body != null) body.enabled = true;
        if (shadow != null) shadow.enabled = true;
        awake = true;
        facingRight = false;
        return false;
    }

    /// Vihu on kaukana heron nykyisestä alueesta (eri alue): sen liikettä ei rajata väärän alueen syvyyteen.
    bool OutsideHeroArea()
    {
        var a = Area.Current;
        if (a == null) return false;
        // alueen laidat: kävelyrajat, tai vanhoilla alueilla (walk 0) kameran rajat
        float min = a.walkMinX != 0f ? a.walkMinX : a.camMinX - 15f;
        float max = a.walkMaxX != 0f ? a.walkMaxX : a.camMaxX + 15f;
        float x = transform.position.x;
        return x < min - 300f || x > max + 300f;
    }

    [Header("Äänen panorointi")]
    [Tooltip("Vihun äänet (puhe, huudot, kipu) kuuluvat sen suunnasta: reunalla ja ruudun ulkopuolella lähes kokonaan sivulla, lähemmäs tultaessa keskellä. Iskujen ja osumien äänet (HitFx) eivät panoroidu.")]
    public bool panVoices = true;
    [Tooltip("Panorointi ruudun reunalla ja sen ulkopuolella (1 = kokonaan sivulla).")]
    [Range(0f, 1f)] public float panMax = 0.95f;

    /// Stereopanorointi vihun paikasta kameraan nähden: ruudun keskellä 0, reunalla ja ulkopuolella panMax.
    float VoicePan()
    {
        var cam = Camera.main;
        if (cam == null) return 0f;
        float half = Mathf.Max(0.1f, cam.orthographicSize * cam.aspect);
        float u = (transform.position.x - cam.transform.position.x) / half;      // -1 … 1 = ruudun reunat
        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 1f, Mathf.Abs(u)));   // lähellä keskeltä, reunalla täysi
        return Mathf.Sign(u) * k * panMax;
    }

    /// Onko tämä vihu samalla alueella kuin hero (äänet kuuluvat vaikka vihu ei olisi ruudulla, mutta eivät toiselta alueelta).
    /// Toisessa scenessä (esim. salin scene, kun hero on kadulla) oleva vihu on aina "muualla": x-koordinaatit voivat osua päällekkäin.
    public bool AudibleHere()
    {
        var cur = Area.Effective;
        if (cur != null)
        {
            var es = gameObject.scene;
            if (es != cur.gameObject.scene)
            {
                var pl = Players.Primary;
                if (pl == null || es != pl.gameObject.scene) return false;   // toisen alueen oma scene
            }
        }
        return Area.IsHere(transform.position);
    }

    /// Saako puhua: samalla alueella kuin hero; leveällä ulkoalueella (katu) vain ruudulla olevat, sisätiloissa (baari, klubi, halli) myös ruudun ulkopuolella olevat.
    public bool CanSpeakNow()
    {
        if (!AudibleHere()) return false;
        var cur = Area.Effective;
        bool indoor = cur != null && cur.camMaxX > cur.camMinX && (cur.camMaxX - cur.camMinX) < 60f;
        return indoor || OnScreenX();
    }

    void Update()
    {
        if (midHealthVoice != null && !midHealthPlayed && health > 0 && health <= maxHealth * 0.5f && audioSource != null) { midHealthPlayed = true; audioSource.pitch = 1f; audioSource.PlayOneShotLeveled(midHealthVoice, lowHealthVolume, ShoutIsSpeech); }
        if (lowHealthVoice != null && !lowHealthPlayed && health > 0 && health <= maxHealth * damagedFraction && audioSource != null) { lowHealthPlayed = true; audioSource.pitch = 1f; audioSource.PlayOneShotLeveled(lowHealthVoice, lowHealthVolume, ShoutIsSpeech); }
        if (displayName == "Puliukko") TryRetort();
        // toisella alueella olevat viholliset eivät pidä ääntä (äänet eivät jää edellisestä ruudusta kuulumaan)
        if (audioSource != null) { bool here = AudibleHere(); audioSource.mute = !here; if (!here && audioSource.isPlaying) audioSource.Stop(); }
        if (audioSource != null && panVoices) audioSource.panStereo = VoicePan();
        if (OutsideHeroArea()) { moving = false; return; }   // toisella alueella: ei päivitetä (muuten liike rajautuisi heron alueen syvyyteen ja vihut siirtyisivät väärään kohtaan)
        if (appearAfterOthers && !awake && WaitToAppear()) return;
        Vector3 frameStart = transform.position;
        running = false;
        float dt = Time.deltaTime * TimeScale;
        if (FreezeToIdle && !ignoreFreeze && (state == State.Idle || state == State.Chase || state == State.Windup || state == State.Punch || state == State.Recover || state == State.Block || state == State.Hurt))
        { if (state != State.Idle) Enter(State.Idle); dt = 0f; }   // idleen ja pysähtyy
        stateTime += dt;
        animClock += dt;
        cooldown -= dt;
        if (flashTimer > 0f) flashTimer -= dt;

        UpdateGround(dt);
        Stomp(dt);
        BossVoices();

        if (state == State.Windup || state == State.Punch || state == State.Recover) lastAttackStateTime = Time.time;   // counter-iskun anteeksiantava ikkuna
        if (BrainDrives && height > 0.02f) height = Mathf.MoveTowards(height, 0f, 14f * dt);   // aivopomo ei jää leijumaan: perustilassa (ei lennossa) korkeus palaa maahan
        if (!BrainDrives && height > 0.02f && (state == State.Hurt || state == State.Chase || state == State.Idle || state == State.Block || state == State.Recover || state == State.GetUp))
            height = Mathf.MoveTowards(height, 0f, 14f * dt);   // osuma tms. ei jätä leijumaan ilmaan: korkeus palaa maahan
        if (BrainDrives) brain.Tick(dt);
        else switch (state)
        {
            case State.Idle:
                moving = false;
                if (!awake && wanderMaxX > wanderMinX) Wander(dt);
                else if (!awake && calmFacing != 0) facingRight = calmFacing > 0;   // paikallaan rauhassa: katsoo annettuun suuntaan (esim. hääkappelin vieraat alttaria kohti)
                if (!awake && talksWhenCalm && CanSpeakNow()) MaybeTaunt();   // rauhassakin puhuu välillä (esim. Pensalenkkari)
                if (!awake && player != null && Mathf.Abs(player.transform.position.x - transform.position.x) <= wakeDistance)
                {
                    awake = true;
                    if (tauntOnWakeChance > 0f && Random.value < tauntOnWakeChance) SayTaunt();   // sanoo jotain ruudulle tullessa
                }
                if (!awake && wakeOnFightRadius > 0f && FightNearby()) awake = true;
                if (!awake && guardOf != null && guardOf.awake) awake = true;   // saattue herää yhdessä
                if (!awake && guards != null && System.Array.Exists(guards, g => g != null && g.awake)) awake = true;   // tappelu syntyi lähellä: mukaan
                if (HelpShouting && player != null) facingRight = player.transform.position.x > transform.position.x;   // avunhuuto: seisoo heroa kohti
                if (awake && stateTime > 0.3f && !HelpShouting) Enter(State.Chase);
                break;

            case State.Chase:
                if (PieWar.Active) PieWarChase(dt);
                else if (pieOnly) { if (!PieOnlyStep(dt)) Chase(dt); }   // piirakkarokkimimmi: hakee ja heittää piirakoita, mutta jos piirakoita ei ole, tappelee tavallisesti (ei seiso paikallaan)
                else Chase(dt);
                break;

            case State.Windup:
                if (usingPunch3 && !usingAlt && punch3Glide > 0f) Punch3Glide(dt);
                else if (stateTime > CurrentWindup * 0.4f) StrikeStep(dt);
                if (stateTime >= CurrentWindup)
                {
                    punchLanded = false;
                    if (!usingAlt && punchShake > 0f && enemyTarget == null && CameraFollow.Instance != null) CameraFollow.Shake(0.15f, punchShake);   // isku maahan (vain pelaajaa vastaan)
                    if (barrelPunchTarget != null) KickBarrelPunch();
                    if (usingPunch3 && punch3SwingSounds != null && punch3SwingSounds.Length > 0) PlayClipFrom(punch3SwingSounds, punch3Volume);
                    else if (usingAlt && altSwingSounds != null && altSwingSounds.Length > 0) PlayClipFrom(altSwingSounds, altSwingVolume);
                    else if (Random.value < attackSoundChance) PlayAttackSound();
                    Enter(State.Punch);
                }
                break;

            case State.Punch:
            {
                bool lunging = usingAlt && altLungeSpeed > 0f;
                if (usingPunch3 && !usingAlt && punch3Glide > 0f) Punch3Glide(dt);
                else if (!lunging && stateTime < 0.12f) StrikeStep(dt);
                // pusku: syöksy eteen, kunnes osuu tai aika loppuu
                if (lunging && !punchLanded && (stateTime < altLungeTime || ChargeContinues()))
                {
                    float vy = chargeToEdge && player != null ? Mathf.Clamp(player.transform.position.y - transform.position.y, -1f, 1f) * 1.6f : 0f;   // hakeutuu pelaajan syvyydelle
                    Move(new Vector2((facingRight ? 1f : -1f) * altLungeSpeed * dt, vy * dt));
                }
                if (!punchLanded) { punchLanded = TryHitPlayer(); if (punchLanded && punchesAreSlaps) PlaySlap(); }
                if (usingAlt && altHitAllAround && !spinLogged) { spinLogged = true; LogSpin("osumahetki", punchLanded); }
                if (state != State.Punch) break;   // pelaaja nappasi kädestä kiinni
                float paT = (usingCap || usingCapCross) ? 0.06f : punchActiveTime;   // lakki ja suora: nopea iskuhetki
                if (stateTime >= (lunging ? Mathf.Max(paT, altLungeTime) : paT) && !(lunging && !punchLanded && ChargeContinues())) Enter(State.Recover);
            }
                break;

            case State.Recover:
                // kombo: seuraava isku heti perään
                if (ComboContinues && stateTime >= (comboRecoverFraction > 0f ? CurrentRecover * comboRecoverFraction : comboGap))
                {
                    if (ComboTargetOk())
                    {
                        comboPos++;
                        char cc = comboSeq[comboPos];
                        // kombon päätteet (Horhe): L = potkukombo (päättyy takapotkuun), H = heitto
                        if (cc == 'L' && HasKickCombo) { ComboLog("päätteenä potkukombo"); comboSeq = null; Enter(State.KickCombo); break; }
                        if (cc == 'H' && Has(grabSprites) && enemyTarget == null) { ComboLog("päätteenä heitto"); comboSeq = null; thrown = false; grabIntent = false; Enter(State.GrabReach); break; }
                        SetAttack(cc); ComboLog($"isku {comboPos + 1}/{comboSeq.Length}: {cc}"); Enter(State.Windup); break;
                    }
                    ComboLog(ComboBreakReason());
                    comboSeq = null;
                }
                // kombon toinen isku (lyöntisarjan myöhempi kuva)
                if (!usingAlt && SecondFrame > PunchImpact && !secondHitDone && Has(AtkSprites) && !(secondImpactPunchOnly && (usingPunch2 || usingPunch3 || usingUppercut || usingDoubleKick) && !(usingPunch2 && punch2SecondImpactFrame > 0)))
                {
                    int n = AtkSprites.Length - PunchImpact;
                    int f = PunchImpact + (int)(stateTime / CurrentRecover * n);
                    if (f >= SecondFrame)
                    {
                        secondHitDone = true;
                        if (Random.value < attackSoundChance) PlayAttackSound();
                        if (TryHitPlayer(true) && punchesAreSlaps) PlaySlap();
                    }
                }
                // alt-variantin lisäosumat (pyörähdyspotku): viimeinen kaataa, muut osuvat kevyesti
                if (usingAlt && altExtraImpactFrames != null && altExtraImpactFrames.Length > 0 && Has(AtkSprites))
                {
                    int an = AtkSprites.Length - PunchImpact;
                    int af = PunchImpact + (int)(stateTime / Mathf.Max(0.01f, CurrentRecover) * an);
                    for (int q = 0; q < altExtraImpactFrames.Length; q++)
                    {
                        if ((altExtraDone & (1 << q)) != 0 || af < altExtraImpactFrames[q]) continue;
                        altExtraDone |= 1 << q;
                        altExtraSoft = q < altExtraImpactFrames.Length - 1; altExtraFinal = !altExtraSoft;
                        if (Random.value < attackSoundChance) PlayAttackSound();
                        bool xh = TryHitPlayer(true); LogSpin("lisäosuma " + (q + 1), xh);
                        if (altExtraFinal && altHitAllAround) VictoryShout();   // erikoisliike (pyörähdyspotku) valmis: voitonhuuto
                        altExtraSoft = false; altExtraFinal = false;
                    }
                }
                if (stateTime >= CurrentRecover)
                {
                    cooldown = attackCooldown * Random.Range(0.7f, 1.3f);
                    if (postHitFlankChance > 0f && !ComboContinues && player != null && Random.value < postHitFlankChance)
                    {
                        // iske ja kierrä: selän taakse ja heti uusi isku
                        forcedFlank = true; flanking = true; retreatTimer = 0f;
                        cooldown = Mathf.Min(cooldown, 0.55f);
                    }
                    else if (Random.value < retreatChance) retreatTimer = retreatTime;   // iske ja vetäydy
                    Enter(State.Idle);
                }
                break;

            case State.BarrelLift:
            {
                // nosto pään yli ja tähtäys: siirtyy samalle syvyydelle pelaajan kanssa
                float k = Mathf.Clamp01(stateTime / 0.45f);
                if (player != null)
                {
                    facingRight = player.transform.position.x > transform.position.x;
                }
                HoldBarrel(Mathf.Lerp(0.9f, 0.1f, k), Mathf.Lerp(0.3f, 3.5f, k));
                if (stateTime >= 0.7f) Enter(CanCarryWalk() ? State.CarryWalk : State.BarrelThrow);
            }
                break;

            case State.CarryWalk:
            {
                // kantaa nostettua (pöytä tai vihu) pään yllä heroa kohti ja heittää, kun hero on heittoetäisyydellä
                if (player == null || (heldBarrel == null && grabbedEnemy == null)) { Enter(State.Idle); break; }
                Vector3 pp = player.transform.position;
                facingRight = pp.x > transform.position.x;
                float cdx = pp.x - transform.position.x, cdy = pp.y - transform.position.y;
                float spd = carryWalkSpeedMul * LocomotionMultiplier(false);
                Move(new Vector2(Mathf.Abs(cdx) > carryThrowRange * 0.8f ? Mathf.Sign(cdx) * moveSpeedX * spd * dt : 0f,
                                 Mathf.Abs(cdy) > 0.15f ? Mathf.Sign(cdy) * Mathf.Min(Mathf.Abs(cdy), moveSpeedY * spd * dt) : 0f));
                if (heldBarrel != null) HoldBarrel(0.1f, 3.5f); else HoldEnemy(3f);
                if ((Mathf.Abs(cdx) <= carryThrowRange && Mathf.Abs(cdy) <= depthTolerance * 1.2f) || stateTime >= carryWalkMaxTime)
                    Enter(heldBarrel != null ? State.BarrelThrow : State.GrabThrow);
                break;
            }

            case State.BarrelThrow:
                if (stateTime < 0.15f) HoldBarrel(-0.3f, 3.6f);                 // veto taakse
                else if (heldBarrel != null)
                {
                    HoldBarrel(0.7f, 3.0f);
                    float dir = (facingRight ? 1f : -1f) * (throwFlip ? -1f : 1f);
                    heldBarrel.Throw(dir * barrelThrowSpeed, barrelThrowUp, this, barrelDamage);
                    heldBarrel = null;
                    if (CameraFollow.Instance != null) CameraFollow.Shake(0.08f, 0.12f);
                }
                if (stateTime >= 0.6f)
                {
                    cooldown = attackCooldown * Random.Range(0.9f, 1.3f);
                    Enter(State.Idle);
                }
                break;

            case State.BottlePick:
                if (ThrowPose.Index(pieSeq ? PiePickTimes : ThrowPose.PickTimes, stateTime) < 0)
                {
                    if (heldBottle == null) { Enter(State.Idle); break; }
                    // piirakka: kävelee sen kanssa pelaajaa kohti ja heittää vasta lähempää
                    if (heldBottle.pie) ChooseWarTarget();
                    Enter(heldBottle.pie ? State.CarryPie : State.BottleThrow);
                }
                break;

            case State.CarryPie:
                UpdateCarryPie(dt);
                break;

            case State.BottleThrow:
                // tähtäys: kääntyy pelaajaan ja hakeutuu samalle syvyydelle vedon aikana
                if (!bottleThrown && player != null)
                {
                    facingRight = TargetPos().x > transform.position.x;
                }
                if (!bottleThrown && stateTime >= ThrowPose.Start(pieSeq ? PieThrowTimes : ThrowPose.PunkThrowTimes, pieSeq ? 2 : ThrowPose.ReleaseIndex))
                {
                    bottleThrown = true;
                    if (heldBottle != null)
                    {
                        heldBottle.Throw(transform.position.y, facingRight ? 1f : -1f, true);
                        heldBottle = null;
                        if (Random.value < attackSoundChance) PlayAttackSound();
                    }
                }
                if (ThrowPose.Index(pieSeq ? PieThrowTimes : ThrowPose.PunkThrowTimes, stateTime) < 0)
                {
                    cooldown = attackCooldown * Random.Range(0.9f, 1.3f);
                    Enter(State.Idle);
                }
                break;

            case State.Belly:
                if (!bellyHit && stateTime >= BellyImpactTime)
                {
                    bellyHit = true;
                    if (Random.value < attackSoundChance) PlayAttackSound();
                    if (enemyTarget == null && CameraFollow.Instance != null) CameraFollow.Shake(0.1f, 0.12f);   // vain pelaajaa vastaan
                    TryBellyHit();
                }
                if (!bellyLaughed && stateTime >= BellyPumpTime)
                {
                    bellyLaughed = true;
                    if (laughSound != null && audioSource != null) { audioSource.pitch = 1f; audioSource.PlayOneShotLeveled(laughSound, laughVolume); }
                }
                if (stateTime >= BellyTotalTime)
                {
                    if (tackleAfterBelly && Has(altAttackSprites) && player != null)
                    {
                        tackleAfterBelly = false; burstTackle = true;   // purkaus jatkuu heti taklausjuoksulla, jota ei voi katkaista
                        facingRight = player.transform.position.x > transform.position.x;
                        attackRolled = false; usingAlt = true; usingPunch2 = usingPunch3 = usingUppercut = false;
                        Enter(State.Windup);
                        break;
                    }
                    tackleAfterBelly = false;
                    cooldown = attackCooldown * Random.Range(0.8f, 1.2f);
                    Enter(State.Idle);
                }
                break;

            case State.Block:
                Move(knockVel * dt);
                knockVel = Vector2.MoveTowards(knockVel, Vector2.zero, 10f * dt);
                if (stateTime >= blockTime)
                {
                    cooldown = Mathf.Min(cooldown, 0.1f);   // vastaisku heti torjunnan perään
                    attackRolled = false;
                    Enter(State.Chase);
                }
                break;

            case State.Hurt:
                Move(knockVel * dt);
                knockVel = Vector2.MoveTowards(knockVel, Vector2.zero, 12f * dt);
                if (stateTime >= (hurtOverride > 0f ? hurtOverride : hurtTime)) { hurtOverride = 0f; Enter(State.Chase); }
                break;

            case State.Ringed:
                // jumissa renkaassa: ei hyökkää; ajan loputtua ravistaa renkaan pois
                if (stateTime >= ringedTime) { DropRing(2.0f); if (boardLost) GoOnFoot(); cooldown = Mathf.Max(cooldown, 0.5f); Enter(State.Chase); }
                break;

            case State.Yanked:
                UpdateYank(dt);
                break;

            case State.PieHit:
                Move(knockVel * dt);
                knockVel = Vector2.MoveTowards(knockVel, Vector2.zero, 12f * dt);
                { float total = 0f; foreach (var pt in pieTimes) total += pt; if (stateTime >= total) Enter(State.Chase); }
                break;

            case State.Held:
                // pelaaja liikuttaa (SetHeldByPlayer); varmuuden vuoksi irti, jos heitto jää kesken
                if (stateTime > 3f) ReleaseThrow(0f, 2f, 0);
                break;

            case State.Airborne:
                Move(knockVel * dt);
                // pelaajan heitto (niskalenkki, kuperkeikka, kombon heitto): vihu kiihtyy lennossa kohti maata
                if (thrownByPlayer && hardAccel > 0f && Mathf.Abs(knockVel.x) > 0.1f)
                    knockVel.x = Mathf.MoveTowards(knockVel.x, Mathf.Sign(knockVel.x) * hardMaxVx, hardAccel * dt);
                // lentävä vihu rikkoo pöydät (ja niiden pullot) tieltään
                if (height < 1.8f && Mathf.Abs(knockVel.x) > 2f)
                    for (int ci = Crate.All.Count - 1; ci >= 0; ci--)
                    {
                        var c = Crate.All[ci];
                        if (c == null || !c.breakable || !c.CanBeHit || c.breakSprites == null || c.breakSprites.Length == 0) continue;
                        Vector3 q = c.transform.position, me2 = transform.position;
                        if (Mathf.Abs(q.x - me2.x) < c.impactRadiusX && Mathf.Abs(q.y - me2.y) < 0.5f) c.Smash();
                    }
                if (height < 1.8f && Mathf.Abs(knockVel.x) > 2f) RingStand.SmashNear(transform.position);
                // iso heitetty vihu (Kovis, portsari) kaataa tieltään muut vihut
                if ((thrownByPlayer && bigBody) || launched) BowlOthers();
                if (chainHover && ChainJuggle && !launched && !thrownByPlayer && height < 0.8f && verticalVel < 0.6f) verticalVel = 0.6f;   // ketjun aikana vihu ei saa laskeutua maahan: leijuu, kunnes ketju päättyy
                if (creamSlip && Time.time < creamSlipUntil)
                {   // kermassa liukastuminen: jalat sätkii (kaatumisen alkukuvat silmukkana), liukuu eteenpäin matalalla
                    knockVel = Vector2.MoveTowards(knockVel, Vector2.zero, 2.2f * dt);
                    height = 0.08f + 0.09f * Mathf.Abs(Mathf.Sin(stateTime * 16f)); verticalVel = 0f;
                }
                else
                {
                    if (creamSlip) { creamSlip = false; verticalVel = 3.2f; stateTime = 0f; }   // pieni hypähdys ja selälleen
                    verticalVel -= (thrownByPlayer ? (hardAccel > 0f ? 60f : 48f) : (chainHover && !launched ? 11f : 30f)) * ShipGravity() * dt;
                }   // heitetty iskeytyy maahan nopeasti; kombon aikana vihu leijuu ilmassa, ettei ehdi maahan ennen seuraavia iskuja
                height += verticalVel * dt;
                var ceilA = Area.Current;
                if (ceilA != null && ceilA.useCeiling && height > 0f)   // aluksen katto: vihu ei lennä kuvan katon yli
                {
                    float maxH = ceilA.ceilingY - 3.3f - transform.position.y;
                    if (height > maxH) { height = Mathf.Max(0f, maxH); if (verticalVel > 0f) verticalVel = 0f; }
                }
                if (stairTumble) { knockVel = Vector2.zero; if (height <= 0.15f) { height = 0.15f; verticalVel = 3.4f; } }   // portaita alas: pomppii ilmassa, ei laskeudu ennen alatasannetta
                if (thrownByPlayer && flightArt)
                    spinRot = 0f;   // lentokuvat piirretty valmiiksi oikeaan asentoon
                else if (thrownByPlayer && artThrow)
                {
                    // omat kuvat: kiertokuva kiertyy eteenpäin (kuperkeikassa hetken, sitten suora lentokuva)
                    float dir = facingRight ? -1f : 1f;   // eteenpäin kaatuminen pelaajan yli
                    if (artFlightPose < 0 || stateTime < ArtSpinTime)
                        spinRot = Mathf.MoveTowards(spinRot, dir * artSpinTarget, artSpinRate * dt);
                    else spinRot = 0f;
                }
                else if (thrownByPlayer && thrownLoopFrames != null && thrownLoopFrames.Length > 0 && Has(knockdownSprites))
                {
                    // oma heittösarja: hahmo pyörähtää täyden ympyrän ilmalennon aikana, kiertyminen kiihtyy loppua kohti (hidas nousu, nopea lento)
                    float dir = facingRight ? -1f : 1f;
                    spinRot = dir * 360f * AttackEase.Progress(ThrownU());
                    spinCenter = Mathf.MoveTowards(spinCenter, 1.1f, 2f * dt);
                }
                else if (thrownByPlayer)
                {
                    // pyörähdys jatkuu selälleen, kiertopiste laskeutuu kohti maata
                    float dir = facingRight ? -1f : 1f;
                    spinRot = Mathf.MoveTowards(spinRot, dir * 265f, 650f * dt);
                    spinCenter = Mathf.MoveTowards(spinCenter, 0.4f, 3f * dt);
                }
                if (height <= 0f)
                {
                    height = 0f;
                    bool thudDone = false;
                    if (launched)
                    {
                        launched = false;
                        if (thrownByEnemy) HitFx.OnHitQuiet(); else HitFx.OnLand(); thudDone = true;
                        DustPuff.Spawn(transform.position, Mathf.RoundToInt(-transform.position.y * 100f) + 2, 1.2f);
                        if (SlideDiagnostics && Mathf.Abs(knockVel.x) > 2.5f) Debug.Log("[Liuku] kova: " + name + " vauhti " + knockVel.x.ToString("0.0") + ", kuva " + (body != null && body.sprite != null ? body.sprite.name : "?"));
                        if (Mathf.Abs(knockVel.x) > 2.5f) { slideLand = true; softSlide = false; knockVel *= Mathf.Lerp(0.6f, 0.9f, Mathf.InverseLerp(6f, 30f, Mathf.Abs(knockVel.x))); }   // kova isku (pukin moukari): liukuu pitkälle
                                else if (OnIceNow) { slideLand = true; softSlide = true; knockVel *= 0.9f; }   // jäällä lyhytkin lento liukuu
                        else if (Mathf.Abs(knockVel.x) > 0.8f) { slideLand = true; softSlide = true; knockVel *= 0.8f; }   // hiekassakin liukuu vähän
                        else knockVel *= 0.3f;   // liukuu vähän
                    }
                    else if (!thrownByPlayer && Mathf.Abs(knockVel.x) > 2.5f)
                    {
                        slideLand = true; softSlide = true; knockVel *= 0.25f;   // kulmassa maahan tullessa liukuu vähän (ei kaada muita)
                        if (SlideDiagnostics) Debug.Log("[Liuku] pieni: " + name + " vauhti " + knockVel.x.ToString("0.0") + ", korkeus " + height.ToString("0.00") + ", kuva " + (body != null && body.sprite != null ? body.sprite.name : "?") + ", maahankuvia " + (landSprites != null ? landSprites.Length : 0));
                    }
                    if (thrownByPlayer && flightArt)
                    {
                        // niskalenkin paiskaus: isku, pomppu ja makuu omilla kuvilla, kunnon tärähdys ja pöly
                        slamLanded = true;
                        flightArt = false; artThrow = false;
                        spinRot = 0f;
                        thrownByPlayer = false;
                        PlayHurtSound();
                        if (thrownByEnemy) HitFx.OnHitQuiet(); else HitFx.OnLand(); thudDone = true;
                        HitFx.PlayClip(SlamSound, 1f);
                        DustPuff.Spawn(transform.position, Mathf.RoundToInt(-transform.position.y * 100f) + 2, 1.3f);
                        if (hardAccel > 0f) HardLanding();   // kova tömähdys ja pitkä liuku selällään
                        else
                        {
                            knockVel *= OnIceNow ? 0.8f : 0.55f;   // liukuu vähän iskun jälkeen (jäällä pitkälle)
                            if (OnIceNow) { slideLand = true; softSlide = true; }
                        }
                        LandDust();
                        Enter(State.Down);
                        break;
                    }
                    if (thrownByPlayer)
                    {
                        flipLanded = artThrow;   // omat alastulokuvat
                        artThrow = false;
                        spinRot = 0f;
                        thrownByPlayer = false;
                        PlayHurtSound();
                        if (thrownByEnemy) HitFx.OnHitQuiet(); else HitFx.OnLand(); thudDone = true;
                        if (hardAccel > 0f) { HitFx.PlayClip(SlamSound, 0.9f); HardLanding(); }
                        else if (slideLand) { knockVel *= 1.35f * slideScaleE; DustPuff.Spawn(transform.position, Mathf.RoundToInt(-transform.position.y * 100f) + 2, 1.2f); }   // liukuu lattiaa pitkin
                        else if (OnIceNow && Mathf.Abs(knockVel.x) > 0.5f) { slideLand = true; softSlide = false; knockVel *= 1.3f; DustPuff.Spawn(transform.position, Mathf.RoundToInt(-transform.position.y * 100f) + 2, 1.2f); }   // Roccon heitto jäällä: vihu liukuu pitkälle
                        else knockVel = Vector2.zero;
                    }
                    if (!thudDone && displayName == "Amatsoni") HitFx.OnLand();   // tömähdys lattiaan osuessa
                    LandDust();
                    if (health <= 0 && Has(burstSprites) && !undying && !sparring)
                    {   // heitolla/kovalla iskulla kuollut luuranko hajoaa heti maahan osuessaan (ei vasta makuun jälkeen)
                        burstOffset = 1; slideLand = false; Enter(State.Dead); PlayBurstSound();
                        BoneBurst.Spawn(transform.position, Mathf.Max(0.1f, visualScale), Mathf.RoundToInt(-transform.position.y * 100f) + 10, knockVel.x >= 0f ? 1f : -1f);
                        bool rareB = LaundryQuest.RollBigMoney(stackChance); Pickup.DropFromEnemy(transform.position, isBoss, displayName); Pickup.SpawnMoney(transform.position, rareB ? stackValue : noteValue, rareB); if (isBoss) Clues.BossDown(displayName);
                        break;
                    }
                    Enter(State.Down);
                }
                break;

            case State.Down:
                if (slamLanded || slideLand)
                {
                    float x0 = transform.position.x;
                    Move(knockVel * dt);
                    if (slideLand && !softSlide && Mathf.Abs(knockVel.x) > 1.5f)
                    {
                        BowlOthers();   // liukuva heitetty kaataa tielle osuneet
                        SlideSmash();
                        if (Mathf.Abs(transform.position.x - x0) < Mathf.Abs(knockVel.x * dt) * 0.3f) knockVel = Vector2.zero;   // törmäsi päätyyn: liuku loppuu heti, pääsee ylös
                    }
                    knockVel = Vector2.MoveTowards(knockVel, Vector2.zero, (OnIceNow && slideLand ? Mathf.Min(3.4f, Area.Current.GlideNow + 2f) : hardSlide ? hardSlideDecel : softSlide ? 11f : slideLand ? 7.5f : 9f) * dt);   // pieni liuku sammuu nopeasti
                    if (slideLand && knockVel.sqrMagnitude < 0.01f) { slideLand = false; softSlide = false; hardSlide = false; }
                }
                if (stateTime >= downTime + (ringFall ? 0.6f : 0f) && !sparKO && !(slideLand && !(OnIceNow && knockVel.magnitude < 2.5f)))   // liuku loppuun ennen ylösnousua
                {
                    if (ringFall && health > 0) { DropRing(0.3f); ringFall = false; }
                    if (health <= 0 && undying) { health = 1; undyingFallen = true; }   // muu kuolemantie (heitto, ote): sama kuin iskussa
                    if (health <= 0 && Has(burstSprites)) { burstOffset = 1; Enter(State.Dead); PlayBurstSound(); BoneBurst.Spawn(transform.position, Mathf.Max(0.1f, visualScale), Mathf.RoundToInt(-transform.position.y * 100f) + 10, knockVel.x >= 0f ? 1f : -1f); bool rareL = LaundryQuest.RollBigMoney(stackChance); Pickup.DropFromEnemy(transform.position, isBoss, displayName); Pickup.SpawnMoney(transform.position, rareL ? stackValue : noteValue, rareL); if (isBoss) Clues.BossDown(displayName); }
                    else if (health <= 0) { Enter(State.Dead); bool rare = LaundryQuest.RollBigMoney(stackChance); Pickup.DropFromEnemy(transform.position, isBoss, displayName); Pickup.SpawnMoney(transform.position, rare ? stackValue : noteValue, rare); if (isBoss) Clues.BossDown(displayName); }
                    else
                    {
                        rollFirst = Has(getUpRollSprites) && (slamLanded || flipLanded);   // heitosta selälleen: ensin vatsalleen
                        Enter(State.GetUp);
                    }
                }
                break;

            case State.GetUp:
                if (stateTime >= getUpTime + RollTime) { if (getUpFacesBack && Has(getUpSprites)) facingRight = !facingRight; cooldown = Mathf.Max(cooldown, 0.6f); if (boardLost) GoOnFoot(); LastGetUpTime = Time.time; Enter(State.Chase); }
                break;

            case State.Clinch:
                UpdateClinch();
                break;

            case State.Slaps:
                UpdateSlaps(dt);
                break;

            case State.KickCombo:
                UpdateKickCombo();
                break;

            case State.SlideTackle:
                UpdateSlideTackle(dt);
                break;

            case State.BarThrow:
            {
                int f = BarFrame();
                if (!barReleased && f >= (usingTireThrow ? tireReleaseFrame : barReleaseFrame))
                {
                    barReleased = true;
                    float d = facingRight ? 1f : -1f;
                    if (usingTireThrow)
                    {
                        ThrownTire.Spawn(tireAirSprite, transform.position + new Vector3(d * 1.0f, -0.02f, 0f), 1.8f, d, this, tireDamage, tireFloorSprite, tireRollingSprite);
                        PlayClipFrom(punch3SwingSounds, punch3Volume);
                        SetTire(false);   // rengas lähti: kuvat takaisin tavallisiin, heittokuvat soivat loppuun
                        tireRearmAt = Time.time + tireRearmTime;
                    }
                    else
                    {
                        if (HasSlaps || HasKickCombo) { rushAfterBar = true; rushUntil = Time.time + 4f; }
                        GoldBar.Spawn(barSprite, transform.position + new Vector3(d * barSpawnOffset.x, -0.02f, 0f), barSpawnOffset.y, d, this, barDamage);
                        PlayClipFrom(punch3SwingSounds, punch3Volume);
                    }
                }
                if (f < 0) { cooldown = attackCooldown; Enter(!usingTireThrow && barThrowTimes != null && barThrowTimes.Length > 0 ? State.Idle : State.Recover); }   // uusi heittosarja palaa itse valmiusasentoon: ei palautusiskukuvia perään
                break;
            }

            case State.GrabReach:
                if (stateTime >= (TimedGrab ? ThrowPose.Start(grabTimes, grabCatchFrame) : grabReachTime))
                {
                    grabIntent = false;
                    if (CanGrabPlayer() && player.BeginGrab(transform.position.x)) { Enter(State.GrabLift); holdsPlayerGrab = true; }
                    else if (TimedGrab) { cooldown = attackCooldown; Enter(State.Idle); }   // ohi: ajastettu sarja palaa suoraan valmiusasentoon
                    else Enter(State.Recover);           // ohi
                }
                break;

            case State.GrabLift:
                if (grabbedEnemy != null) { HoldEnemy(LiftEase * 3f); if (stateTime >= grabLiftTime) Enter(CanCarryWalk() ? State.CarryWalk : State.GrabThrow); break; }
                if (TimedGrab)
                {
                    HoldPlayerTimed(ThrowPose.Start(grabTimes, grabCatchFrame) + stateTime);
                    if (stateTime >= ThrowPose.Start(grabTimes, grabReleaseFrame) - ThrowPose.Start(grabTimes, grabCatchFrame)) Enter(State.GrabThrow);
                    break;
                }
                HoldPlayer(LiftEase * 3f);        // avainasennot 0..3 (kuvat 1..4), nosto pehmeästi kiihtyen ja hidastuen
                if (stateTime >= grabLiftTime) Enter(State.GrabThrow);
                break;

            case State.GrabThrow:
                if (TimedGrab && grabbedEnemy == null)
                {
                    if (!thrown)
                    {   // matala viskaus selän taakse: hero lentää matalalla ja liukuu lattiaa pitkin
                        thrown = true;
                        if (holdsPlayerGrab && player != null) { player.Throw((facingRight ? -1f : 1f) * throwSpeed, throwUp, throwDamage, true, 2.2f); holdsPlayerGrab = false; }
                        if (CameraFollow.Instance != null) CameraFollow.Shake(0.15f, 0.2f);
                    }
                    if (stateTime >= ThrowPose.Total(grabTimes) - ThrowPose.Start(grabTimes, grabReleaseFrame))
                    {
                        cooldown = attackCooldown * Random.Range(0.9f, 1.3f); grabIntent = false; Enter(State.Idle);
                    }
                    break;
                }
                if (stateTime < ThrowSwing) { float k = stateTime / ThrowSwing; if (grabbedEnemy != null) HoldEnemy(3f + k * k); else HoldPlayer(3f + k * k); }   // heilautus kiihtyy loppua kohti
                else if (!thrown)
                {
                    thrown = true;
                    float dir = (facingRight ? 1f : -1f) * (throwForward ? 1f : -1f) * (throwFlip ? -1f : 1f);   // eteen tai selän taakse (throwFlip kääntää lentosuunnan)
                    if (grabbedEnemy != null)
                    {
                        grabbedEnemy.thrownByEnemy = true;   // keinoja: ei kameran tärähdystä eikä pysäytystä
                        VictoryShout();   // heittää vihun: voitonhuuto
                        grabbedEnemy.slideLand = slideThrow;
                        // isot (Kovis, samoalainen, portsari, puliukko) lentävät lyhyemmälle
                        float hw = IsHeavyweight(grabbedEnemy) || grabbedEnemy.bigBody ? heavyThrowScale : 1f;
                        grabbedEnemy.ReleaseThrow(dir * throwSpeed * hw, throwUp * Mathf.Lerp(1f, hw, 0.6f), throwDamage);
                        grabbedEnemy = null; HitFx.OnHitQuiet();
                    }
                    else { player.Throw(dir * throwSpeed, throwUp, throwDamage, slideThrow); holdsPlayerGrab = false; }
                }
                if (stateTime >= ThrowSwing + (somersaultThrow ? 0.72f : 0.45f))
                {
                    if (!throwForward && throwTurnsAround) facingRight = !facingRight;       // Kovis on kääntynyt heittosuuntaan
                    cooldown = attackCooldown * Random.Range(0.9f, 1.3f);
                    grabIntent = false;
                    Enter(State.Idle);
                }
                break;

            case State.Dead:
                if (Has(burstSprites))
                {
                    float endT = burstSprites.Length * burstFrameTime + burstHold;
                    if (body != null) body.enabled = stateTime < endT || Mathf.FloorToInt(stateTime * 12f) % 2 == 0;
                    if (stateTime > endT + 0.8f) Destroy(gameObject);
                    break;
                }
                // vilkkuu ja katoaa (pitkä kuolinrepliikki saa loppua ennen kuin hahmo alkaa vilkkua ja katoaa)
                float deathHold = deathVoice != null ? Mathf.Max(0f, deathVoice.length - 1.2f) : 0f;
                if (body != null) body.enabled = stateTime < deathHold || Mathf.FloorToInt((stateTime - deathHold) * 12f) % 2 == 0;
                if (stateTime > 1.2f + deathHold) Destroy(gameObject);
                break;
        }

        if (ally && AllyTurnable && !turnSeen && Time.time >= nextTurnCheck) { nextTurnCheck = Time.time + 0.5f; turnSeen = HostileNear(); }
        Separate(dt);
        if (state == State.Idle || state == State.Chase)
        {
            // Esteen reunassa resolven ja erottelun millimetriliike ei ole askel.
            // Mitataan nettoliike 0.1 sekunnilta, ei yksittaista tormayskorjausta.
            if (!motionSampleActive)
            {
                motionSampleActive = true; motionSampleStart = frameStart;
                motionSampleTime = 0f; sampledMoving = false; sampledWalkDirection = 0f;
            }
            motionSampleTime += dt;
            if (motionSampleTime >= 0.1f)
            {
                Vector3 travelled = transform.position - motionSampleStart;
                sampledMoving = travelled.sqrMagnitude > 0.0025f;
                // Tormays ei saa kaantaa kuvaa vastakkaiseen suuntaan kuin aiottu askel.
                // Jos joukko työntää vihun kestävästi vastakkaiseen suuntaan (2 mittausta), kuva katsoo todelliseen liikkeeseen: ei kävellä takaperin.
                float walkDir = 0f;
                if (sampledMoving && Mathf.Abs(travelled.x) > 0.04f)
                {
                    float want = lastMoveX != 0f ? lastMoveX : Mathf.Sign(travelled.x);
                    if (Mathf.Sign(travelled.x) == Mathf.Sign(want)) { pushedSamples = 0; walkDir = Mathf.Abs(travelled.x) * want; }
                    else if (++pushedSamples >= 2) walkDir = travelled.x;
                    else walkDir = Mathf.Abs(travelled.x) * want;
                }
                else pushedSamples = 0;
                sampledWalkDirection = walkDir;
                motionSampleStart = transform.position; motionSampleTime = 0f;
            }
            moving = sampledMoving; walkDirectionX = sampledWalkDirection;
            if (!moving) running = false;
        }
        else motionSampleActive = false;
        ApplyVisual();
    }

    /// Hahmot levittäytyvät: jos toinen pystyssä oleva hahmo on liki päällekkäin, työnnetään hiljalleen erilleen
    /// (soikea alue: leveyssuunnassa enemmän kuin syvyydessä).
    const float SepX = 0.95f, SepY = 0.38f, SepSpeed = 3.2f, CrowdSepY = 0.85f, CrowdSepSpeed = 4.4f;
    void Separate(float dt)
    {
        // Paikallaan oleva isku-, torjunta- tai odotuskuva ei saa liukua erilleen.
        if (state != State.Chase && state != State.Idle) return;
        Vector3 me = transform.position;
        Vector2 push = Vector2.zero;
        // tungoksessa (4+ lähellä) levitään pystysuunnassa laajemmin, jotta ukot eivät ole kaikki samalla rivillä päällekkäin
        int near = 0;
        foreach (var e in All)
        {
            if (e == this || e == null || !e.isActiveAndEnabled || !SeparatesNow(e.state)) continue;
            Vector3 q = e.transform.position;
            if (Mathf.Abs(q.x - me.x) < 2.4f && Mathf.Abs(q.y - me.y) < 1.7f) near++;
        }
        float crowdK = Mathf.Clamp01((near - 1) / 3f);
        float sepY = Mathf.Lerp(SepY, CrowdSepY, crowdK), sepSpeed = Mathf.Lerp(SepSpeed, CrowdSepSpeed, crowdK);
        foreach (var e in All)
        {
            if (e == this || e == null || !e.isActiveAndEnabled || !SeparatesNow(e.state)) continue;
            Vector3 q = e.transform.position;
            float nx = (me.x - q.x) / SepX, ny = (me.y - q.y) / sepY;
            if (crowdK > 0f && Mathf.Abs(me.y - q.y) < 0.3f) ny += (GetInstanceID() > e.GetInstanceID() ? 1f : -1f) * 0.6f * crowdK;   // samalla rivillä: toinen väistää ylös, toinen alas
            float d2 = nx * nx + ny * ny;
            if (d2 >= 1f) continue;
            float d = Mathf.Sqrt(d2);
            if (d < 0.02f)
            {
                // täsmälleen päällekkäin: suunta tunnisteesta, ettei molemmat työnny samaan suuntaan
                nx = GetInstanceID() > e.GetInstanceID() ? 1f : -1f; ny = nx * 0.4f; d = 0.02f;
            }
            float k = 1f - d;                                    // mitä lähempänä, sitä kovempi työntö
            push += new Vector2(nx / d * SepX, ny / d * sepY) * k;
        }
        if (push.sqrMagnitude < 0.0001f) return;
        if (push.magnitude > 1f) push.Normalize();
        Vector2 separationStep = push * sepSpeed * dt;
        float pace = running ? Mathf.Max(1f, runSpeedMultiplier) : 1f;
        separationStep.x = Mathf.Clamp(separationStep.x, -moveSpeedX * pace * dt, moveSpeedX * pace * dt);
        separationStep.y = Mathf.Clamp(separationStep.y, -moveSpeedY * pace * dt, moveSpeedY * pace * dt);
        float keepMoveX = lastMoveX;   // erottelun työntö ei saa muuttaa kävelyn suuntaa (muuten vihu kävelee takaperin)
        Move(separationStep);
        lastMoveX = keepMoveX;
    }

    static bool SeparatesNow(State s) =>
        s == State.Idle || s == State.Chase || s == State.Windup || s == State.Recover || s == State.Hurt || s == State.Block || s == State.Ringed;

    const float ThrowSwing = 0.13f;
    /// Noston eteneminen 0..1: rauhallinen alku, vauhti keskellä, pieni pysähdys pään yllä ennen heilautusta.
    float LiftEase { get { float t = Mathf.Clamp01(stateTime / grabLiftTime); return slideThrow ? t * t : t * t * (3f - 2f * t); } }
    float slideScaleE = 1f;
    bool slideLand;   // tämä vihu heitettiin liukuheitolla: lattialla liukuu
    public static bool SlideDiagnostics = true;   // lokirivit liu'usta (konsoliin); false = pois
    bool softSlide;   // pieni liuku kulmassa maahan tullessa: ei kaada tielle osuneita
    bool thrown;
    Enemy grabbedEnemy;     // heitettävä toinen vihu (esim. Kovis heittää seilorin)
    bool holdsPlayerGrab;   // pelaaja on tämän vihun otteessa (GrabLift/GrabThrow)

    /// Pidä toista vihua käsissä (sama liike kuin pelaajan heitossa, kierto keskikohdan ympäri).
    void HoldEnemy(float k)
    {
        if (grabbedEnemy == null) return;
        Vector3[] keys =
        {
            new Vector3(0.9f, 0.0f, 0f),
            new Vector3(0.8f, 0.9f, 25f),
            new Vector3(1.5f, 3.0f, 90f),
            new Vector3(1.4f, 3.2f, 95f),
            throwForward ? new Vector3(1.6f, 2.4f, 60f) : new Vector3(-0.3f, 3.1f, 130f),
        };
        bool art = grabbedEnemy.HasFlipArt;   // omat kuvat: ei kiertoa, kuvat hoitavat asennon
        if (art)
        {
            keys[1] = new Vector3(0.9f, 0.3f, 0f); keys[2] = new Vector3(0.3f, 2.2f, 0f); keys[3] = new Vector3(0f, 2.4f, 0f);
            keys[4] = throwForward ? new Vector3(1.3f, 2.0f, 0f) : new Vector3(-0.6f, 2.5f, 0f);
        }
        if (collarThrow)   // rinnuksista: matalalla, viskaus olan yli taakse
            keys = art ? new[] { new Vector3(0.95f, 0f, 0f), new Vector3(0.8f, 0.05f, 0f), new Vector3(0.55f, 0.15f, 0f), new Vector3(0.35f, 0.4f, 0f), new Vector3(-0.7f, 1.3f, 0f) }
                       : new[] { new Vector3(0.9f, 0f, 0f), new Vector3(0.75f, 0.05f, 5f), new Vector3(0.5f, 0.15f, 10f), new Vector3(0.3f, 0.5f, 30f), new Vector3(-0.6f, 1.4f, 110f) };
        if (collarThrow && throwForward) keys[4] = art ? new Vector3(1.4f, 1.2f, 0f) : new Vector3(1.4f, 1.3f, 70f);   // heitto eteen (kapteeni)
        if (somersaultThrow)
            keys = new[] { new Vector3(0.9f, 0f, 0f), new Vector3(0.8f, 0.05f, 10f), new Vector3(0.7f, 0.6f, 40f), new Vector3(0.1f, 1.5f, 80f), new Vector3(-0.8f, 2f, 130f) };
        int i = Mathf.Clamp(Mathf.FloorToInt(k), 0, keys.Length - 2);
        Vector3 v = Vector3.Lerp(keys[i], keys[i + 1], Mathf.Clamp01(k - i));
        float dir = facingRight ? 1f : -1f;
        Vector3 me = transform.position;
        int pose = k < (collarThrow ? 3f : 1f) ? 1 : 2;            // 1 = napattu, 2 = kierähdys (rinnuksista vasta viskatessa)
        grabbedEnemy.SetHeldByPlayer(new Vector3(me.x + dir * v.x, me.y - 0.05f, 0f), v.y, art ? 0f : dir * v.z, pose);
    }

    /// Ruudun reunaan asti jatkuva taklausjuoksu: jatkuu, kunnes reuna on lähellä (enintään 2,5 s).
    bool ChargeContinues()
    {
        if (!chargeToEdge || stateTime > 2.5f) return false;
        var cam = Camera.main;
        if (cam == null) return false;
        float halfW = cam.orthographicSize * cam.aspect, x = transform.position.x, cx = cam.transform.position.x;
        return facingRight ? x < cx + halfW - 1.6f : x > cx - halfW + 1.6f;
    }

    bool HasClinch => clinchSprites != null && clinchSprites.Length >= 7;
    bool clinchHolding;
    int clinchHitsDone;
    const float ClinchPull = 0.22f;   // ote: pelaaja vedetään käden mitalle

    /// Ote ja turpaanveto: kurotus (kuvat 0–1), ote (2), sitten iskusarjat (4 veto, 5 isku, 6 perillä), viimeinen kaataa.
    void UpdateClinch()
    {
        float dir = facingRight ? 1f : -1f;
        Vector3 me = transform.position;
        if (!clinchHolding)
        {
            if (stateTime < clinchReachTime) return;
            if (clinchHitsDone > 0) { if (stateTime >= clinchReachTime + 0.35f) { cooldown = attackCooldown * Random.Range(1.0f, 1.4f); Enter(State.Recover); } return; }   // viimeinen isku lähetti lentoon
            facingRight = player.transform.position.x > me.x; dir = facingRight ? 1f : -1f;
            if (CanClinch() && player.BeginGrab(me.x)) { clinchHolding = true; clinchFrom = player.transform.position; }
            else { Enter(State.Recover); return; }   // ohi
        }
        float t = stateTime - clinchReachTime;
        // pelaaja vedetään käden mitalle ja pidetään siinä; iskun hetkellä nytkähtää taaksepäin
        float pull = Mathf.Clamp01(t / ClinchPull); pull = pull * pull * (3f - 2f * pull);
        Vector3 hold = new Vector3(me.x + dir * clinchReach, me.y - 0.03f, 0f);
        float jolt = ClinchJolt(t);
        Vector3 pos = Vector3.Lerp(new Vector3(clinchFrom.x, me.y - 0.03f, 0f), hold, pull) + new Vector3(dir * jolt, 0f, 0f);
        player.SetHeld(pos, 0f, dir * jolt * -25f, -1);
        int cycle = Mathf.FloorToInt((t - ClinchPull) / clinchHitTime);
        float ph = t - ClinchPull - cycle * clinchHitTime;
        if (t >= ClinchPull && cycle >= clinchHitsDone && ph >= clinchHitTime * 0.4f)
        {
            clinchHitsDone++;
            bool last = clinchHitsDone >= clinchHits;
            Vector3 face = new Vector3(hold.x - dir * 0.1f, me.y + 2.6f, 0f);
            HitSpark.Spawn(face, last, Mathf.RoundToInt(-me.y * 100f) + 6);
            if (punch3SwingSounds != null && punch3SwingSounds.Length > 0) PlayClipFrom(punch3SwingSounds, punch3Volume);
            if (last)
            {
                clinchHolding = false;
                player.ReleaseFromClinch(me.x, clinchFinalDamage, clinchLaunchX, clinchLaunchUp);
                if (CameraFollow.Instance != null) CameraFollow.Shake(0.22f, 0.22f);
                stateTime = clinchReachTime;   // loppu: isku perillä hetki, sitten palautus
            }
            else player.HitWhileHeld(clinchDamage);
        }
    }
    Vector3 clinchFrom;

    float ClinchJolt(float t)
    {
        if (t < ClinchPull) return 0f;
        float ph = (t - ClinchPull) % clinchHitTime - clinchHitTime * 0.4f;
        return ph >= 0f && ph < 0.12f ? Mathf.Sin(ph / 0.12f * Mathf.PI) * 0.18f : 0f;
    }

    int ClinchFrame()
    {
        if (!clinchHolding && clinchHitsDone > 0) return 6;   // viimeinen isku perillä
        if (stateTime < clinchReachTime) return stateTime < clinchReachTime * 0.5f ? 0 : 1;
        if (!clinchHolding) return 1;
        float t = stateTime - clinchReachTime;
        if (t < ClinchPull) return 2;
        float ph = (t - ClinchPull) % clinchHitTime / clinchHitTime;
        return ph < 0.15f ? 3 : ph < 0.4f ? 4 : ph < 0.6f ? 5 : 6;
    }

    void PlaySlap()
    {
        if (slapSounds == null || slapSounds.Length == 0) return;
        var c = slapSounds[Random.Range(0, slapSounds.Length)];
        if (c != null) HitFx.PlayClip(c, Random.Range(0.85f, 1f));
    }

    bool HasBarThrow => barThrowSprites != null && barThrowSprites.Length >= 7 && barSprite != null;
    int BarFrame() => ThrowPose.Index(usingTireThrow ? tireThrowTimes : (barThrowTimes != null && barThrowTimes.Length > 0 ? barThrowTimes : BarThrowTimes), stateTime);

    bool HasSlaps => slapSprites != null && slapSprites.Length >= 8;
    int slapsDone, slapsBlocked;

    /// Läpsykombo: lataus (takakäsi taakse, tärisee), sitten slapCount läpsyä vuorokäsin, joka läpsyllä askel eteen.
    /// Osuu torjumatta jäävään joka kerta (pelaaja jää osumatilaan), viimeinen kaataa. Suojaus torjuu kaikki.
    void UpdateSlaps(float dt)
    {
        if (stateTime < slapWindup) return;
        float t = stateTime - slapWindup;
        int k = Mathf.FloorToInt(t / slapTime);
        float ph = t / slapTime - k;
        float dir = facingRight ? 1f : -1f;
        if (k < slapCount)
        {
            // askel eteen läpsyn alkuosalla (pelaaja ei pääse pakoon, suojaavaa työnnetään)
            if (slapGlide) Move(new Vector2(dir * slapStep / slapTime * dt, 0f));   // liukuu koko ajan eteen
            else if (ph < 0.5f) Move(new Vector2(dir * slapStep / (slapTime * 0.5f) * dt, 0f));
            if (k >= slapsDone && ph >= 0.35f)
            {
                slapsDone = k + 1;
                if (k % 2 == 0) PlayClipFrom(attackSounds, 0.7f);
                if (player != null && SlapInReach())
                {
                    PlaySlap();   // läimäys osuessa ja torjuttaessa
                    bool last = slapsDone >= slapCount;
                    if (slapGuardBreak > 0 && !last && player.BlocksFrom(transform.position.x) && ++slapsBlocked >= slapGuardBreak)
                    {   // suoja murtuu: hero horjuu, ja loput läpsyt osuvat (viimeinen kaataa)
                        slapsBlocked = -999;
                        player.TakeHit(slapDamage, transform.position.x, this, true);
                        player.Daze(0.5f);
                        HitFx.PlayWhoosh();
                        if (CameraFollow.Instance != null) CameraFollow.Shake(0.2f, 0.2f);
                        return;
                    }
                    if (last) player.TakeKnockdown(slapFinalDamage, transform.position.x, 6f, 4f, this);
                    else player.TakeHit(slapDamage, transform.position.x, this, true);
                }
            }
        }
        else if (t >= slapCount * slapTime + 0.4f)
        {
            cooldown = attackCooldown * Random.Range(1.1f, 1.5f);
            Enter(State.Recover);
        }
    }

    /// Potkukombo: lataus, pyörähdyspotku (osuma), pyörähdys, takapotku (kaataa). Torjuttavissa.
    void UpdateKickCombo()
    {
        if (!kickSoundPlayed && stateTime * Mathf.Max(0.1f, kickComboSpeed) >= 0.12f)
        {
            // ääni kahdella iskulla (n. 0,1 s ja 1,0 s alusta): ajoitettu potkuihin
            kickSoundPlayed = true;
            PlayClipFrom(kickComboSounds != null && kickComboSounds.Length > 0 ? kickComboSounds : punch3WindupSounds, punch3Volume);
        }
        int f = KickFrame();
        if (f < 0)
        {
            kickBurst = false;
            cooldown = attackCooldown * Random.Range(1.0f, 1.4f); Enter(State.Recover); return;
        }
        int hitIdx = kicksDone == 0 ? KickHit1 : kicksDone == 1 ? KickHit2 : 99;
        if (f >= hitIdx)
        {
            kicksDone++;
            if (player != null && KickInReach())
            {
                if (kicksDone == 1) player.TakeHit(kickDamage1, transform.position.x, this, true);
                else if (kickBurst) player.TakeKickLaunch(Mathf.Min(kickDamage2, 12), transform.position.x, 16f, 5f, this, true, 3f);   // purkaus: ei torjuntaa eikä väistöä, lentää kauas ja liukuu
                else player.TakeKickLaunch(kickDamage2, transform.position.x, 7f, 4f, this, false);
                if (CameraFollow.Instance != null) CameraFollow.Shake(0.12f, 0.14f);
            }
        }
    }

    bool kickBurst;   // potkukombo purkauksena (Horhe)

    bool KickInReach()
    {
        Vector3 p = player.transform.position, me = transform.position;
        float dx = (p.x - me.x) * (facingRight ? 1f : -1f);
        if (kickBurst) return dx > -0.4f && dx <= kickReach + 0.8f && Mathf.Abs(p.y - me.y) <= depthTolerance * 1.6f && player.AirHeight <= 2.5f;   // purkaus: väistö ei auta
        return dx > -0.2f && dx <= kickReach && Mathf.Abs(p.y - me.y) <= depthTolerance && player.AirHeight <= 1.4f;
    }

    /// Horhe: nauraa, kun hero kaatuu lähellä; kolmanneksen energialla huutaa portsarit apuun.
    float nextShout;
    /// Voitonhuuto (heroDownLaugh-ääni): kun vihu heittää toisen vihun tai viimeistelee erikoisliikkeen.
    void VictoryShout()
    {
        if (heroDownLaugh == null || audioSource == null || Time.time < nextShout) return;
        nextShout = Time.time + 2.5f;
        if (displayName == "Luurankosoturi" && !SkeletonMaySpeak(heroDownLaugh.length)) return;
        Voice(heroDownLaugh, winVolume, 1, true);
    }

    void BossVoices()
    {
        if (!awake || IsDead || player == null) return;
        if (heroDownLaugh != null)
        {
            bool floored = player.IsFloored;
            if (floored && !heroWasFloored && Time.time >= nextHeroLaugh && state != State.Airborne && state != State.Down
                && Mathf.Abs(player.transform.position.x - transform.position.x) < 12f && audioSource != null)
            {
                nextHeroLaugh = Time.time + 6f;
                if (displayName != "Luurankosoturi" || SkeletonMaySpeak(heroDownLaugh.length)) Voice(heroDownLaugh, winVolume, 1, true);
            }
            heroWasFloored = floored;
        }
        // avunhuuto (käyttäjä 10.12.): Horhe pysähtyy, puhuu (puhuva lepo), on vahingoittumaton puheen ajan,
        // ja portsarit ilmestyvät vasta puheen jälkeen. Odottaa, kunnes Horhe on jaloillaan eikä kesken liikkeen.
        if (helpShout != null && !helpCalled && health > 0 && health <= maxHealth / 3
            && (state == State.Idle || state == State.Chase || state == State.Recover || state == State.Block || state == State.Hurt))
        {
            helpCalled = true;
            comboSeq = null; moving = false; attackRolled = false; rushAfterBar = false;
            facingRight = player.transform.position.x > transform.position.x;
            Enter(State.Idle);
            Voice(helpShout, 1f, 3, true);   // avunhuuto keskeyttää muut omat äänet; muut vihut vaikenevat sen ajaksi
            helpShoutUntil = Time.time + helpShout.length + 0.1f;
            bouncersPending = true;
        }
        if (bouncersPending && Time.time >= helpShoutUntil) { bouncersPending = false; CallBouncers(); }
        if (isBoss && !coopHelpCalled && displayName != "Horhe" && Players.Count > 1 && health > 0 && health <= maxHealth * 0.2f)
        {
            coopHelpCalled = true;
            CallCoopHelpers();
        }
    }

    float helpShoutUntil; bool bouncersPending;
    /// Avunhuudon ajan Horhe seisoo, puhuu eikä ota vahinkoa.
    public bool HelpShouting => Time.time < helpShoutUntil;

    /// Kaksi portsaria tulee ruudun reunoilta Horhen avuksi (kopio kentän portsarista, käy vain heron kimppuun).
    void CallBouncers()
    {
        Enemy tmpl = bouncerTemplate != null ? bouncerTemplate.GetComponent<Enemy>() : null;
        if (tmpl == null)
            foreach (var e in FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (e != null && e != this && e.displayName == "Portsari") { tmpl = e; if (!e.IsDead) break; }
        if (tmpl == null) return;
        var cam = Camera.main;
        float half = cam != null ? cam.orthographicSize * cam.aspect : 9f;
        float cx = cam != null ? cam.transform.position.x : transform.position.x;
        for (int i = 0; i < helpBouncers; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;   // yksi kummaltakin reunalta
            var p = new Vector3(cx + side * (half - 0.6f), transform.position.y + (i % 2 == 0 ? 0.4f : -0.4f), 0f);
            var go = Instantiate(tmpl.gameObject, p, Quaternion.identity, transform.parent);
            go.name = "Portsari (Horhen apu " + (i + 1) + ")";
            var b = go.GetComponent<Enemy>();
            b.fightsEveryone = false; b.huntsBrawlers = false; b.ally = false; b.isBoss = false;
            b.appearAfterOthers = false; b.wanderMinX = b.wanderMaxX = 0f;
            b.helpShout = null; b.heroDownLaugh = null;
            go.SetActive(true);
            b.WakeUp();
        }
    }

    bool SlapInReach()
    {
        Vector3 p = player.transform.position, me = transform.position;
        float dx = (p.x - me.x) * (facingRight ? 1f : -1f);
        return dx > -0.3f && dx <= slapReach && Mathf.Abs(p.y - me.y) <= depthTolerance && player.AirHeight <= 1.2f;
    }

    int SlapFrame()
    {
        if (slapSprites.Length >= 24) return SlapLoopFrame();
        if (stateTime < slapWindup) return 0;   // takakäsi taakse: varoitus
        float t = stateTime - slapWindup;
        int k = Mathf.Min(Mathf.FloorToInt(t / slapTime), slapCount - 1);
        float ph = Mathf.Clamp01(t / slapTime - k);
        int b = k % 2 == 0 ? 0 : 4;                 // vuorotellen takakäsi ja etukäsi
        return b + (ph < 0.35f ? 1 : ph < 0.6f ? 2 : 3);
    }

    /// Horhen uusi läpsysarja (24 kuvaa, 10.12.2026): lataus kuvat 0–5, sitten läpsyparit toistuvat:
    /// etukäsi kuvat 2–11 (osuu 6), takakäsi 12–19 (osuu 16); viimeisen läpsyn jälkeen palautus 20–23.
    /// Osumakuva näkyy läpsyn vaiheessa 0,35–0,5, jolloin UpdateSlaps tekee osuman.
    int SlapLoopFrame()
    {
        if (stateTime < slapWindup) return Mathf.Min(5, Mathf.FloorToInt(stateTime / 0.06f));
        float t = stateTime - slapWindup;
        int k = Mathf.FloorToInt(t / slapTime);
        if (k >= slapCount) return Mathf.Min(23, 20 + Mathf.FloorToInt((t - slapCount * slapTime) / 0.1f));
        float ph = Mathf.Clamp01(t / slapTime - k);
        bool lead = k % 2 == 0;
        int a = lead ? 2 : 12, hit = lead ? 6 : 16, b = lead ? 11 : 19;
        if (ph < 0.35f) return a + Mathf.Min(hit - a - 1, Mathf.FloorToInt(ph / 0.35f * (hit - a)));
        if (ph < 0.5f) return hit;
        return Mathf.Min(b, hit + 1 + Mathf.FloorToInt((ph - 0.5f) / 0.5f * (b - hit)));
    }

    bool CanClinch()
    {
        if (player == null || player.IsDown) return false;
        Vector3 p = player.transform.position, me = transform.position;
        return Mathf.Abs(p.x - me.x) <= Mathf.Max(clinchReach + 0.4f, attackRange + 0.2f) && Mathf.Abs(p.y - me.y) <= depthTolerance && player.AirHeight <= 0.3f;
    }

    bool CanGrabPlayer()
    {
        if (player == null || player.IsDown) return false;
        Vector3 p = player.transform.position, me = transform.position;
        float dx = p.x - me.x;
        bool front = facingRight ? dx >= -0.2f : dx <= 0.2f;
        return front && Mathf.Abs(dx) <= grabRange + 0.3f && Mathf.Abs(p.y - me.y) <= depthTolerance && player.AirHeight <= 0.3f;
    }

    /// Pidä pelaajaa käsissä. k = 0 ote, 1 nosto, 2–3 pään yllä, 4 heilautus taakse.
    bool TimedGrab => grabTimes != null && grabTimes.Length > 0 && grabSprites != null && grabSprites.Length >= grabTimes.Length;

    /// Ajastetun heiton pito (Horhe): e = aika sarjan alusta. Veto rintaan, kääntö (hero siirtyy selän puolelle), matala heilautus.
    void HoldPlayerTimed(float e)
    {
        float tc = ThrowPose.Start(grabTimes, grabCatchFrame), tt = ThrowPose.Start(grabTimes, grabTurnFrame), tr = ThrowPose.Start(grabTimes, grabReleaseFrame);
        float tTurnEnd = ThrowPose.Start(grabTimes, grabTurnFrame + 1);
        float x, h;
        if (e < tt) { float u = Mathf.InverseLerp(tc, tt, e); u = u * u * (3f - 2f * u); x = Mathf.Lerp(0.95f, 0.55f, u); h = 0.1f * u; }              // veto rintaan
        else if (e < tTurnEnd) { float u = Mathf.InverseLerp(tt, tTurnEnd, e); x = Mathf.Lerp(0.55f, -0.55f, u); h = 0.1f + 0.2f * u; }              // kääntö
        else { float u = Mathf.InverseLerp(tTurnEnd, tr, e); u *= u; x = Mathf.Lerp(-0.55f, -1.25f, u); h = Mathf.Lerp(0.3f, 0.45f, u); }          // heilautus kiihtyy
        float dir = facingRight ? 1f : -1f; Vector3 me = transform.position;
        player.SetHeld(new Vector3(me.x + dir * x, me.y - 0.05f, 0f), h, 0f, e < tt ? 0 : 1);
    }

    void HoldPlayer(float k)
    {
        // avainasennot: (x eteenpäin, korkeus, kierto) Koviksen katsesuunnan mukaan
        bool art = player.HasThrowSprites;   // pelaajalla omat heittokuvat -> ei kiertoa, kuvat hoitavat asennon
        Vector3[] artKeys =
        {
            new Vector3(1.0f, 0.0f, 0f),     // ote
            new Vector3(0.9f, 0.3f, 0f),     // nostettuna, jalat irti
            new Vector3(0.3f, 2.2f, 0f),     // pään yllä vaakatasossa
            new Vector3(0.0f, 2.4f, 0f),
            new Vector3(-0.6f, 2.5f, 0f),    // heilautus selän taakse
        };
        Vector3[] rotKeys =
        {
            new Vector3(0.9f, 0.0f, 0f),
            new Vector3(0.8f, 0.9f, 25f),
            new Vector3(1.5f, 3.0f, 90f),
            new Vector3(1.4f, 3.2f, 95f),
            new Vector3(-0.3f, 3.1f, 130f),
        };
        if (throwForward) { artKeys[4] = new Vector3(1.3f, 2.0f, 0f); rotKeys[4] = new Vector3(1.6f, 2.4f, 60f); }   // heitto eteen: pelaaja lähtee käsistä edestä
        if (collarThrow)
        {
            // rinnuksista: jalat maassa vedon ajan, viimeisenä viskaus olan yli selän taakse
            artKeys = new[] { new Vector3(0.95f, 0f, 0f), new Vector3(0.8f, 0.05f, 0f), new Vector3(0.55f, 0.15f, 0f), new Vector3(0.35f, 0.4f, 0f), new Vector3(-0.7f, 1.3f, 0f) };
            rotKeys = new[] { new Vector3(0.9f, 0f, 0f), new Vector3(0.75f, 0.05f, 5f), new Vector3(0.5f, 0.15f, 10f), new Vector3(0.3f, 0.5f, 30f), new Vector3(-0.6f, 1.4f, 110f) };
        }
        Vector3[] keys = art ? artKeys : rotKeys;
        if (somersaultThrow)
            keys = new[] { new Vector3(0.9f, 0f, 0f), new Vector3(0.8f, 0.05f, 10f), new Vector3(0.7f, 0.6f, 40f), new Vector3(0.1f, 1.5f, 80f), new Vector3(-0.8f, 2f, 130f) };
        int i = Mathf.Clamp(Mathf.FloorToInt(k), 0, keys.Length - 2);
        int pose = collarThrow ? (k < 0.5f ? 0 : k < 3f ? 1 : 2) : k < 0.5f ? 0 : k < 1f ? 1 : k < 2f ? 2 : 3;
        Vector3 v = Vector3.Lerp(keys[i], keys[i + 1], Mathf.Clamp01(k - i));
        float dir = facingRight ? 1f : -1f;
        Vector3 me = transform.position;
        player.SetHeld(new Vector3(me.x + dir * v.x, me.y - 0.05f, 0f), v.y, dir * v.z, pose);
    }

    bool BottleRun(float dt, Vector3 p, Vector3 me, bool war = false)
    {
        if (targetBottle != null && !targetBottle.CanPickUp) targetBottle = null;
        if (targetBottle == null && (war || (cooldown <= 0f && Mathf.Abs(p.x - me.x) > 2.2f && Random.value < (HasBottleSprites ? bottleRate : pieFightRate) * dt)))
        {
            float best = war ? 20f : 5f;
            foreach (var b in Bottle.All)
            {
                if (b == null || !b.CanPickUp || ((war || !HasBottleSprites) && !b.pie)) continue;   // sodassa ja pelkillä piirakkakuvilla vain piirakat
                if (war && Vector2.Distance(b.transform.position, p) < Vector2.Distance(b.transform.position, me) * 0.7f) continue;   // sodassa hero ehtii ensin piirakalle, jonka vieressä hän on
                bool taken = false;
                foreach (var e in All) if (e != this && e.targetBottle == b) { taken = true; break; }
                if (taken) continue;
                float d = Vector2.Distance(b.transform.position, me);
                if (d < best) { best = d; targetBottle = b; }
            }
            bottleRunTime = 0f;
        }
        if (targetBottle == null) return false;
        bottleRunTime += dt;
        if (bottleRunTime > 5f) { targetBottle = null; cooldown = 1f; return false; }   // ei pääse perille (esim. pöytä välissä): luovuttaa
        if (!war && Mathf.Abs(p.x - me.x) < 1.2f && Mathf.Abs(p.y - me.y) < depthTolerance) { targetBottle = null; return false; }   // pelaaja kimpussa: tappelee
        Vector3 bp = targetBottle.transform.position;
        float side = me.x <= bp.x ? -1f : 1f;
        Vector2 spot = new Vector2(bp.x + side * 0.7f, bp.y + 0.01f);   // käsi ylettyy pulloon (kuvat 2–3)
        Vector2 to = spot - (Vector2)me;
        // snookerpallo pöydällä: ylettyy pöydän reunalta kuten pelaaja
        bool reach = to.magnitude < 0.15f || (targetBottle.restHeight > 0f && Mathf.Abs(bp.x - me.x) < targetBottle.pickRangeX && Mathf.Abs(bp.y - me.y) < targetBottle.pickRangeY);
        if (reach)
        {
            facingRight = bp.x > me.x;
            if (targetBottle.TakeBy(this)) { heldBottle = targetBottle; pieSeq = heldBottle.pie && HasPieThrowArt; moving = false; targetBottle = null; Enter(State.BottlePick); return true; }
            targetBottle = null;
            return false;
        }
        facingRight = to.x > 0f;
        moving = true;
        float run = LocomotionMultiplier(true);
        float stepX = Mathf.Min(Mathf.Abs(to.x), moveSpeedX * run * dt);
        float stepY = Mathf.Min(Mathf.Abs(to.y), moveSpeedY * run * dt);
        Move(new Vector2(Mathf.Sign(to.x) * stepX, Mathf.Sign(to.y) * stepY));
        return true;
    }

    /// Piirakka kädessä: kävelee pelaajaa kohti tavallisilla kävelykuvilla (piirakka piirretään käden paikkaan) ja heittää, kun on kohdalla.
    [Tooltip("Heittelee vain piirakoita heroon (hakee piirakoita ja heittää) myös silloin, kun piirakkasotaa ei ole käynnissä.")]
    public bool pieOnly;
    [Tooltip("Tavallisessa tappelussa (ei sotaa): todennäköisyys sekunnissa, että kaukana oleva vihu hakee lähellä olevan piirakan ja heittää sen (vain vihut, joilla on piirakan heittokuvat). Pieni = harvoin.")]
    public float pieFightRate = 0.05f;
    Crate badBarrel; float badBarrelUntil, barrelSeekTime;
    Enemy warFoe;   // piirakkasodassa joskus toinen vihu on heron sijasta maalina

    /// Piirakkasota: puolet heitoista menee toiselle vihulle, puolet heroon.
    void ChooseWarTarget()
    {
        warFoe = null;
        if (!PieWar.Active || Random.value >= 0.5f) return;
        var cands = new List<Enemy>();
        foreach (var e in All) if (e != null && e != this && !e.IsDead && e.isActiveAndEnabled && PieWar.IsFoe(e)) cands.Add(e);
        if (cands.Count > 0) warFoe = cands[Random.Range(0, cands.Count)];
    }

    Vector3 TargetPos()
    {
        if (warFoe != null && !warFoe.IsDead && warFoe.isActiveAndEnabled && PieWar.IsFoe(warFoe)) return warFoe.transform.position;
        return player.transform.position;
    }

    void UpdateCarryPie(float dt)
    {
        if (heldBottle == null || player == null) { Enter(State.Chase); return; }
        Vector3 me = transform.position, hp = TargetPos();
        float dx = hp.x - me.x, dy = hp.y - me.y, dist = Mathf.Abs(dx);
        facingRight = dx > 0f;
        bool aligned = Mathf.Abs(dy) < depthTolerance + 0.1f;
        if ((aligned && dist <= 6f) || dist < 2f || stateTime > 7f) { moving = false; Enter(State.BottleThrow); return; }
        moving = true;
        LocomotionMultiplier(false);
        float stepX = dist > 5.5f ? Mathf.Sign(dx) * moveSpeedX * dt : 0f;
        float stepY = Mathf.Abs(dy) > 0.15f ? Mathf.Sign(dy) * Mathf.Min(Mathf.Abs(dy), moveSpeedY * dt) : 0f;
        Move(new Vector2(stepX, stepY));
    }

    int BottleFrame()
    {
        bool pick = state == State.BottlePick;
        float[] times = pick ? ThrowPose.PickTimes : ThrowPose.PunkThrowTimes;
        int[] frames = pick ? ThrowPose.PunkPickFrames : ThrowPose.PunkThrowFrames;
        int i = ThrowPose.Index(times, stateTime);
        return frames[i < 0 ? frames.Length - 1 : i];
    }

    /// Pullo punkkarin käden takana (nosto- ja heittokuvat).
    public bool BottleGrip(out Vector3 hand, out float rot, out int order)
    {
        float dir = facingRight ? 1f : -1f;
        order = body != null ? body.sortingOrder - 1 : Mathf.RoundToInt(-transform.position.y * 100f) - 1;
        if (body != null && pieSeq && HasPieThrowArt && (state == State.BottlePick || state == State.BottleThrow || state == State.CarryPie))
        {
            // piirakan omat kuvat: piirakka kämmenellä (kuva 1), vedossa pään takana (2) ja irti ojennetussa kädessä (3)
            order = body.sortingOrder + 1;
            int fi = state == State.CarryPie ? 1 : PieFrameIndex();
            if (fi == 0 || fi > 3) { hand = Vector3.zero; rot = 0f; return false; }   // kurkottaa: piirakka vielä lattialla
            Vector3 pg = pieGrips[fi];
            float bob = state == State.CarryPie ? Mathf.Sin(animClock * 10f) * 0.04f : 0f;
            hand = body.transform.position + new Vector3(dir * pg.x * visualScale, pg.y * visualScale + bob, 0f);
            rot = dir * pg.z;
            return true;
        }
        if (body != null && state == State.CarryPie)
        {
            // kävellessä piirakka edessä vatsan korkeudella (vartalon päällä), kevyt keinunta askelten tahdissa
            order = body.sortingOrder + 1;
            Vector3 cg = Has(pieCarrySprites) ? pieCarryGrip : new Vector3(0.75f, 2.0f, 8f);
            hand = body.transform.position + new Vector3(dir * cg.x * visualScale, cg.y * visualScale + Mathf.Sin(animClock * 10f) * 0.04f, 0f);
            rot = dir * cg.z;
            return true;
        }
        if (body != null && (state == State.BottlePick || state == State.BottleThrow) && bottleGrips != null && bottleGrips.Length >= 13)
        {
            Vector4 cg = bottleGrips[BottleFrame()];
            if (cg.w <= 0f) { hand = Vector3.zero; rot = 0f; return false; }   // esine vielä lattialla
            hand = body.transform.position + new Vector3(dir * cg.x * visualScale, cg.y * visualScale, 0f);
            rot = dir * cg.z;
            return true;
        }
        if (body == null || (state != State.BottlePick && state != State.BottleThrow)
            || !ThrowPose.Punk.TryGetValue(BottleFrame(), out var g)) { hand = Vector3.zero; rot = 0f; return false; }
        hand = body.transform.position + new Vector3(dir * g.hand.x, g.hand.y, 0f);
        rot = dir * g.rot;
        return true;
    }

    /// Nostettu pöytä tai vihu kannetaan heroa kohti, jos kantokuvat on ja hero on kaukana.
    bool CanCarryWalk()
    {
        return Has(carryWalkSprites) && player != null && !player.IsDown
            && Mathf.Abs(player.transform.position.x - transform.position.x) > carryThrowRange + 0.5f;
    }

    void HoldBarrel(float forward, float lift)
    {
        if (heldBarrel == null) return;
        Vector3 me = transform.position;
        heldBarrel.SetCarried(new Vector3(me.x + (facingRight ? forward : -forward), me.y - 0.01f, 0f), lift,
                              Mathf.RoundToInt(-me.y * 100f) + 2);
    }

    void DropBarrel()
    {
        if (heldBarrel != null) heldBarrel.Drop();
        heldBarrel = null;
    }

    /// Hyppyhyökkäyksen nousu: kaari vedon loppupuolelta iskun yli palautuksen alkuun.
    float AttackJumpLift()
    {
        if (!usingAlt || altJumpHeight <= 0f) return 0f;
        float W = CurrentWindup, P = Mathf.Max(punchActiveTime, altLungeTime), R = CurrentRecover;
        float e;
        if (state == State.Windup) e = stateTime - 0.5f * W;
        else if (state == State.Punch) e = 0.5f * W + stateTime;
        else if (state == State.Recover) e = 0.5f * W + P + stateTime;
        else return 0f;
        float J = 0.5f * W + P + 0.6f * R;
        if (e <= 0f || e >= J) return 0f;
        return Mathf.Sin(e / J * Mathf.PI) * altJumpHeight;
    }

    /// Laudalta tippuminen: lauta jatkaa matkaa omaan suuntaansa ja jää maahan.
    void DropBoard()
    {
        if (boardLost || looseBoardSprite == null) return;
        boardLost = true;
        var lb = LooseBoard.Spawn(looseBoardSprite, transform.position, lastMoveX * 6.5f, this);
        if (lb != null) lb.persistent = true;   // lauta jää maahan ottajaa varten (ei häviä omistajan mukana)
    }

    /// Noustua jatketaan tappelua jalan (lauta jäi maahan).
    void GoOnFoot()
    {
        Sprite[] stance = Has(getUpSprites) ? new[] { getUpSprites[getUpSprites.Length - 1] } : idleSprites;
        idleSprites = Has(footIdleSprites) ? footIdleSprites : stance;
        walkSprites = footWalkSprites;
        runSprites = null;   // laudalla käytetty liike ei ole jalan juoksuanimaatio
        if (Has(footWalkSprites)) walkFrameTime = footWalkFrameTime;
        idleFrameTime = 0.12f;
        punchSprites = Has(footPunchSprites) ? footPunchSprites : Has(footKickSprites) ? footKickSprites : idleSprites;
        punchImpactFrame = Has(footPunchSprites) ? footPunchImpactFrame : Has(footKickSprites) ? footKickImpactFrame : 0;
        if (Has(footPunchSprites))
        {
            secondImpactFrame = footSecondImpactFrame;    // jab ja heti perään suora
            windupTime = footWindupTime; punchRecoverTime = footPunchRecoverTime;
        }
        if (Has(footHurtSprites)) hurtSprites = footHurtSprites;
        chargeRange = 0f;                            // syöksylyönti vain laudalla
        skatePass = false;
        if (Has(footKickSprites))
        {
            // hyppypotku: loikka eteen ja potku
            altAttackSprites = footKickSprites; altImpactFrame = footKickImpactFrame;
            altChance = Has(footPunchSprites) ? 0.5f : 1f;
            altLungeSpeed = footKickLunge; altLungeTime = 0.3f; altReach = 2.4f;
            altTimeScale = 1f; altExtraWindup = 0.1f;
            altJumpHeight = footKickJump;
        }
        else altChance = 0f;
        moveSpeedX = footMoveSpeedX; moveSpeedY = footMoveSpeedY;
    }

    bool quietUntilFight;   // Jakuza ja Tanya eivät puhu, kun tappelu ei ole käynnissä (vihu ei ole herännyt)

    void Enter(State s)
    {
        if (s != State.Airborne) { stairTumble = false; creamSlip = false; }
        if (s == State.Airborne && state != State.Airborne)
        {
            airHits = 0;   // uusi lento: ilmaosumien laskuri nollaan
            if (displayName == "Luurankosoturi" && launchVoice != null && audioSource != null && Random.value < 0.33f) { audioSource.pitch = 1f; audioSource.PlayOneShotLeveled(launchVoice, launchVoiceVolume, true); }   // luuranko huutaa lentoon lähtiessä vain noin joka kolmannella kerralla
        }
        if (s == State.GetUp || s == State.Chase || s == State.Idle) thrownByEnemy = false;
        if (s != State.Windup && s != State.Punch && s != State.Recover) burstTackle = false;   // pysäyttämätön taklaus päättyy
        if (s != State.Hurt) hurtOverride = 0f;   // counter-iskun pidennetty horjahdus päättyy aina tilan vaihtuessa
        if (s == State.Windup && usingAlt && altVariants != null && altVariants.Length > 0) ApplyAltVariant();   // valitaan potkun variantti ennen latausta
        if (s == State.Windup && usingAlt && altWindupSounds != null && altWindupSounds.Length > 0) PlayClipFrom(altWindupSounds, altWindupVolume);
        if (s == State.Windup && usingDoubleKick && doubleKickSounds != null && doubleKickSounds.Length > 0) PlayClipFrom(doubleKickSounds, 1f);
        if (s == State.Windup && usingPunch3)
        {
            // haymakerin lataus: veto kestää yhtä kauan kuin latausmurahdus, käsi lähtee kun murahdus loppuu
            var c = PlayClipFrom(punch3WindupSounds, punch3Volume);
            punch3WindupNow = c != null && displayName != "Luurankosoturi" ? Mathf.Clamp(c.length - 0.05f, 0.7f, 1.4f) : punch3WindupTime;   // luurangon potku on nopea (ei odota murahdusta)
        }
        if (s == State.Airborne || s == State.Held || s == State.Yanked) DropBoard();
        if (s == State.Punch) { secondHitDone = false; altExtraDone = 0; }
        if (hasStand && (s == State.Airborne || s == State.Down || s == State.Dead || s == State.Held || s == State.Yanked || s == State.Ringed || s == State.GrabThrow)) DropStand();   // kaatuminen: ständi tippuu käsistä
        if (hasTire && !KeepsTire(s)) DropTire();   // lyöminen, osuma tms.: rengas putoaa käsistä
        if (s != State.BarrelLift && s != State.BarrelThrow && s != State.CarryWalk) DropBarrel();   // osuma tms. keskeyttää: tynnyri putoaa
        if (s != State.BottlePick && s != State.BottleThrow && s != State.CarryPie && heldBottle != null) { heldBottle.Drop(); heldBottle = null; }
        if (s == State.BottleThrow) bottleThrown = false;
        if (s == State.GrabThrow) thrown = false;
        if (s == State.GrabLift && throwSounds != null && throwSounds.Length > 0) PlayClipFrom(throwSounds, 1f);
        if (s != State.Windup && s != State.Punch) barrelPunchTarget = null;   // isku keskeytyi: tynnyri jää
        if (s != State.Clinch && clinchHolding) { clinchHolding = false; if (player != null) player.ReleaseGrab(); }   // ote keskeytyi: pelaaja irti
        // heittäjä (Tom ym.) joutuu pois toiminnasta (osuma, kaato, kuolema): napattu hero tai vihu vapautetaan heti, ettei jää roikkumaan ilmaan
        if (holdsPlayerGrab && s != State.GrabLift && s != State.GrabThrow) { holdsPlayerGrab = false; if (player != null) player.ReleaseGrab(); }
        if (brain is TomBrain tomBrain && (s == State.Hurt || s == State.Airborne || s == State.Down || s == State.GetUp || s == State.Dead || s == State.Held || s == State.Yanked)) tomBrain.Interrupt();
        if (s == State.Clinch) { clinchHolding = false; clinchHitsDone = 0; }
        if (s == State.SlideTackle) { slidePhase = 0; slideT = 0f; slideHit = false; nextSlide = Time.time + slideCooldown; rushAfterBar = false; }
        if (s == State.KickCombo) { kickBurst = false; kicksDone = 0; kickSoundPlayed = false; rushAfterBar = false; kickSet = kickCombo2Sprites != null && kickCombo2Sprites.Length >= 22 && Random.value < 0.5f ? kickCombo2Sprites : kickComboSprites; }
        if (s == State.Slaps) rushAfterBar = false;
        if (s == State.BarThrow) { barReleased = false; nextBarThrow = Time.time + (usingTireThrow ? tireThrowCooldown : barThrowCooldown); }
        if (s == State.Airborne && state != State.Airborne) PickFallVariant();
        if (s == State.Airborne && fallVoice != null && state != State.Airborne && audioSource != null && VoiceGate("fall")) Voice(fallVoiceAlt != null && Random.value < 0.5f ? fallVoiceAlt : fallVoice, fallVoiceVolume, 0, ShoutIsSpeech);
        if (s == State.Dead && state != State.Dead && deathVoice != null && audioSource != null && VoiceGate("death")) { audioSource.pitch = 1f; audioSource.PlayOneShotLeveled(deathVoice, deathVoiceVolume, ShoutIsSpeech); }
        if (s == State.GetUp && (getUpVoice != null || (getUpVoices != null && getUpVoices.Length > 0)) && audioSource != null && Random.value < getUpVoiceChance && Time.time >= nextGetUpVoice) { nextGetUpVoice = Time.time + getUpVoiceGap; Voice(getUpVoices != null && getUpVoices.Length > 0 ? getUpVoices[Random.Range(0, getUpVoices.Length)] : getUpVoiceAlt != null && Random.value < 0.5f ? getUpVoiceAlt : getUpVoice, 1f, 0, false); }
        if (s == State.Slaps)
        {
            slapsDone = 0; slapsBlocked = 0;
            shakeUntil = Time.unscaledTime + slapWindup * 0.85f;   // lataus: tärisee (varoitus, ehtii suojata)
            PlayClipFrom(slapWindupSounds != null && slapWindupSounds.Length > 0 ? slapWindupSounds : punch3WindupSounds, punch3Volume);
        }
        if (s != State.GrabLift && s != State.GrabThrow && s != State.CarryWalk && grabbedEnemy != null)
        {
            // heitto keskeytyi (esim. heittäjä sai osuman): napattu putoaa
            grabbedEnemy.ReleaseThrow(0f, 2f, 0); grabbedEnemy = null;
        }
        if (s != State.Down && s != State.Dead) { flipLanded = false; slamLanded = false; }
        if (s != State.Down && s != State.Dead && s != State.Yanked) yankLanded = false;
        if (s != State.Down && s != State.Dead && s != State.Ringed && ringItem != null) DropRing(1.0f);   // esim. heitto renkaasta
        if (s != State.Down && s != State.Dead) ringFall = false;
        if (s != State.Windup && s != State.Punch && s != State.Recover && comboSeq != null)
        {
            if (ComboContinues) ComboLog("kombo katkesi: tila " + s);   // osuma tms. katkaisee kombon
            comboSeq = null;
        }
        if (s != State.Windup && s != State.Punch && s != State.Recover) counterActive = false;
        // hakkaamisen kestävyys: jos vihua on lyöty monta kertaa eikä se ole ehtinyt iskeä, sen seuraava isku ei katkea yksittäiseen osumaan
        if (s == State.Windup && !counterActive && NoExternalBrain && hitPressure >= 3 && Time.time - hitPressureAt < 3f) { counterActive = true; hitPressure = 0; }
        if (s == State.Punch) hitPressure = 0;
        state = s;
        stateTime = 0f;
        if (s != State.Chase) { moving = false; edgeApproach = false; }
    }

    // ---------------- Tekoäly ----------------

    /// Huuto välillä: vain yksi vihu kerrallaan, ja seuraava vasta edellisen loputtua ja tauon jälkeen.
    void MaybeTaunt()
    {
        if (!CanSpeakNow()) return;   // kadulla vain ruudulla olevat puhuvat
        if (NextTaunt > Time.time + 60f) NextTaunt = 0f;   // uusi pelikerta editorissa (staattinen jäi edellisestä)
        bool silent = (tauntSounds == null || tauntSounds.Length == 0) && Has(walkTalkSprites);
        if (silent)
        {
            // ei ääntä vielä: suu liikkuu välillä kävellessä (yksi kerrallaan)
            if (Time.time < NextTaunt || !moving || Random.value > 0.25f * Time.deltaTime) return;
            talkUntil = Time.time + talkDuration;
            NextTaunt = Time.time + talkDuration + Random.Range(tauntPause.x, tauntPause.y);
            return;
        }
        if (tauntSounds == null || tauntSounds.Length == 0 || audioSource == null || Time.time < NextTaunt) return;
        if (Random.value > 0.5f * Time.deltaTime) return;
        if (oneSpeakerPerKind && !IsKindSpeaker()) return;   // ei heti ensimmäisellä mahdollisella hetkellä
        if (tauntMinDistance > 0f && player != null && Mathf.Abs(player.transform.position.x - transform.position.x) < tauntMinDistance) return;
        SayTaunt();
    }

    // Puliukon "turpa kiinni" (speak2): hän huutaa sen välillä toisen puhujan perään (rekkamies, Tom, pensalenkkari)
    static Enemy lastSpeaker; static float lastSpeechEnd = -99f; static int lastSpeechId, retortChecked;
    float nextRetortAt;
    [Tooltip("Puliukko: todennäköisyys, että hän sanoo speak2:n (turpa kiinni) rekkamiehen, Tomin tai pensalenkkarin repliikin perään.")]
    [Range(0f, 1f)] public float retortChance = 0.35f;

    /// Kirjaa, että joku puhui (loppuu length sekunnin päästä).
    public static void NoteSpeech(Enemy who, float length)
    {
        lastSpeaker = who; lastSpeechEnd = Time.time + length; lastSpeechId++;
    }

    void TryRetort()
    {
        if (retortChance <= 0f || lastSpeaker == null || lastSpeaker == this || lastSpeechId == retortChecked) return;
        string k = lastSpeaker.displayName;
        if (k != "Rekkamies" && k != "Tom" && k != "Pensalenkkari") { retortChecked = lastSpeechId; return; }
        float since = Time.time - lastSpeechEnd;
        if (since < 0.35f) return;                                  // odottaa, että toinen lopettaa
        retortChecked = lastSpeechId;                               // arvonta kerran per repliikki
        if (since > 1.5f || Time.time < nextRetortAt || IsDead || !isActiveAndEnabled) return;
        var cam = Camera.main;
        if (cam != null && Mathf.Abs(transform.position.x - cam.transform.position.x) > cam.orthographicSize * cam.aspect + 1f) return;   // vain ruudulla
        if (Random.value > retortChance) return;
        if (SpeakByName("speak2")) nextRetortAt = Time.time + 25f;
    }

    /// Onko hahmo kameran näkyvissä (vaakasuunnassa).
    bool OnScreenX()
    {
        var cam = Camera.main;
        if (cam == null) return true;
        return Mathf.Abs(transform.position.x - cam.transform.position.x) <= cam.orthographicSize * cam.aspect + 0.5f;
    }

    /// Onko tämä se samanlaisista (sama displayName) ruudulla olevista hahmoista, joka saa puhua: pienin instanssinumero voittaa.
    bool IsKindSpeaker()
    {
        var cam = Camera.main;
        if (cam == null) return true;
        float halfW = cam.orthographicSize * cam.aspect + 1f, cx = cam.transform.position.x;
        int mine = GetInstanceID();
        foreach (var o in All)
        {
            if (o == null || o == this || o.IsDead || !o.isActiveAndEnabled || o.displayName != displayName) continue;
            if (o.tauntSounds == null || o.tauntSounds.Length == 0 || o.waitingToAppear) continue;   // piilossa odottava ei estä muita puhumasta
            if (Mathf.Abs(o.transform.position.x - cx) > halfW) continue;
            if (o.GetInstanceID() < mine) return false;
        }
        return true;
    }

    /// Sanoo repliikin (esim. Salsafestin Puliukko vittuilee Tomille).
    public void Speak() { SayTaunt(); }

    /// Sanoo tietyn repliikin (tiedoston nimessä esiintyvä teksti, esim. "speak3") heti, vaikka toinen vihu juuri puhuisi. Palauttaa false, jos repliikkiä ei löydy.
    public bool SpeakByName(string part)
    {
        if (tauntSounds == null || audioSource == null || string.IsNullOrEmpty(part)) return false;
        for (int i = 0; i < tauntSounds.Length; i++)
        {
            var clip = tauntSounds[i];
            if (clip == null || !clip.name.ToLowerInvariant().Contains(part.ToLowerInvariant())) continue;
            audioSource.pitch = 1f;
            if (!Voice(clip, tauntVolume, 2, true)) return false;
            lastTaunt = i;
            talkUntil = Time.time + clip.length;
            NoteSpeech(this, clip.length);
            NextTaunt = Time.time + clip.length + Random.Range(tauntPause.x, tauntPause.y);
            return true;
        }
        return false;
    }

    /// Luurankojen puhe: vain yksi luuranko puhuu kerrallaan (myös maasta nousun repliikki).
    static float skeletonSpeechUntil;
    public static bool SkeletonMaySpeak(float length)
    {
        if (Time.time < skeletonSpeechUntil) return false;
        skeletonSpeechUntil = Time.time + length;
        return true;
    }

    /// Soittaa yhden huudon (vain yksi vihu kerrallaan, tauko seuraavaan).
    void SayTaunt()
    {
        if (quietUntilFight && !awake) return;
        if (Time.time < bossLineUntil && bossLineBy != this && bossLineBy != null) return;   // pomon repliikki (esim. Horhen avunhuuto) kuuluu yksin
        if (tauntSounds == null || tauntSounds.Length == 0 || audioSource == null || Time.time < NextTaunt || !CanSpeakNow()) return;
        var pool = Damaged && damagedTauntSounds != null && damagedTauntSounds.Length > 0 ? damagedTauntSounds : tauntSounds;
        if (!awake && calmTauntSounds != null && calmTauntSounds.Length > 0)   // rauhassa mukana myös vain idleen tarkoitetut repliikit
        {
            pool = new AudioClip[tauntSounds.Length + calmTauntSounds.Length];
            tauntSounds.CopyTo(pool, 0); calmTauntSounds.CopyTo(pool, tauntSounds.Length);
        }
        else if (awake && pool == tauntSounds && fightTauntSounds != null && fightTauntSounds.Length > 0)   // tappelussa mukana myös vain tappeluun tarkoitetut
        {
            pool = new AudioClip[tauntSounds.Length + fightTauntSounds.Length];
            tauntSounds.CopyTo(pool, 0); fightTauntSounds.CopyTo(pool, tauntSounds.Length);
        }
        int i = Random.Range(0, pool.Length);
        if (pool.Length > 1 && i == lastTaunt && tauntNoRepeat) i = (i + 1) % pool.Length;
        var clip = pool[i];
        if (clip == null) return;
        if (displayName == "Luurankosoturi" && !SkeletonMaySpeak(clip.length)) { NextTaunt = Time.time + Random.Range(1.5f, 4f); return; }   // toinen luuranko puhuu: odota vuoroa
        audioSource.pitch = 1f;
        if (!Voice(clip, tauntVolume, 2, true)) { NextTaunt = Time.time + 1.5f; return; }   // oma puhekanava varattu (Horhe): yritetään hetken päästä
        lastTaunt = i;
        if (SlideDiagnostics) Debug.Log("[Puhe] " + name + " (" + displayName + "): " + clip.name + " / " + pool.Length + " repliikkiä");
        talkUntil = Time.time + clip.length;
        NoteSpeech(this, clip.length);
        NextTaunt = Time.time + clip.length + Random.Range(tauntPause.x, tauntPause.y);
    }

    void Chase(float dt)
    {
        if (player == null) { moving = false; return; }
        if (HelpShouting) { moving = false; Enter(State.Idle); return; }
        MaybeTaunt();
        if (UpdateEnemyTarget()) { ChaseEnemy(dt); return; }   // portsari tai kosto: toisen vihun kimppuun
        if ((guardOf != null || guards != null) && !ally && EscortStep(dt)) return;
        if (ally)
        {
            // liittolainen ilman vihua: pysyttelee pelaajan lähellä. Hystereesi (lähtö kauempaa kuin pysähtyminen, juoksu/kävely omilla rajoillaan) ja katseen kuolleet kulmat estävät värisemisen.
            Vector3 pp = player.transform.position, mm = transform.position;
            Vector2 toP = new Vector2(pp.x - mm.x, pp.y - mm.y);
            bool wasMoving = moving;
            float startX = 3.2f, stopX = 2.0f, startY = 1.1f, stopY = 0.6f;
            bool far = Mathf.Abs(toP.x) > (wasMoving ? stopX : startX) || Mathf.Abs(toP.y) > (wasMoving ? stopY : startY);
            if (far)
            {
                moving = true;
                if (Mathf.Abs(toP.x) > 0.4f) facingRight = toP.x > 0f;
                Vector2 dirP = toP.normalized;
                float runP = LocomotionMultiplier(Mathf.Abs(toP.x) > (running ? 2.4f : 5.5f));   // juoksu jatkuu lähelle asti (ei kävely/juoksu-vuorottelua)   // kauempana juoksee heron perässä (muuten kävelee)
                Vector2 stepP = new Vector2(dirP.x * moveSpeedX, dirP.y * moveSpeedY) * runP * dt;
                stepP.x = Mathf.Sign(toP.x) * Mathf.Min(Mathf.Abs(toP.x), Mathf.Abs(stepP.x));   // ei ylitä heron kohtaa
                stepP.y = Mathf.Sign(toP.y) * Mathf.Min(Mathf.Abs(toP.y), Mathf.Abs(stepP.y));
                Move(stepP);
            }
            else { moving = false; running = false; if (Mathf.Abs(toP.x) > 0.8f) facingRight = pp.x > mm.x; }
            return;
        }
        Vector3 p = player.transform.position;
        Vector3 me = transform.position;
        bool otherFighterVisible = OtherFighterVisible();
        if (!otherFighterVisible) { retreatTimer = 0f; flanking = false; }
        // pelaaja on toisella alueella (esim. sisällä klubissa): odotetaan paikallaan
        if (Mathf.Abs(p.x - me.x) > 30f) { moving = false; return; }

        // ryhmässä: lähin tulee omalta puoleltaan, toinen vastakkaiselta, muut odottavat vähän kauempana
        float myD = Mathf.Abs(me.x - p.x);
        attackRank = 0;
        Enemy first = null; float firstD = float.MaxValue;
        foreach (var e in All)
        {
            // vain samaa pelaajaa jahtaavat lähellä olevat: muualla hereillä olevat ja toisia vihuja jahtaavat eivät työnnä jonoa kauemmas
            if (e == this || !VisibleFighter(e) || e.ally || e.enemyTarget != null) continue;
            if (Mathf.Abs(e.transform.position.x - p.x) > 12f || e.state == State.Down || e.state == State.Airborne || e.state == State.GetUp) continue;
            float d = Mathf.Abs(e.transform.position.x - p.x);
            if (d < myD || (Mathf.Approximately(d, myD) && e.GetInstanceID() < GetInstanceID()))
            {
                attackRank++;
                if (d < firstD) { firstD = d; first = e; }
            }
        }
        if (displayName == "Kapteeni") attackRank = 0;   // pomo ei jää rosvojen jonoon
        float side = me.x >= p.x ? 1f : -1f;

        // tynnyri: pelaajan ollessa kaukana haetaan lähin tynnyri ja heitetään se
        if (throwsBarrels || throwsTables)
        {
            if (targetBarrel != null && !targetBarrel.CanPickUp) targetBarrel = null;
            if (targetBarrel == null && cooldown <= 0f && Mathf.Abs(p.x - me.x) > 3.5f && Random.value < barrelRate * dt)
            {
                float best = throwsTables ? tableRange : 6f;
                foreach (var c in Crate.All)
                {
                    if (c == null || !c.CanPickUp) continue;
                    if (punchesBarrels && !c.IsKickable) continue;   // lyötävä tynnyri: seisova, ei pinossa
                    if (c == badBarrel && Time.time < badBarrelUntil) continue;
                    if (c.IsTable ? !throwsTables : (!throwsBarrels || c.breakable)) continue;
                    float d = Vector2.Distance(c.transform.position, me);
                    if (d < best) { best = d; targetBarrel = c; }
                }
            }
            if (targetBarrel != null)
            {
                barrelSeekTime += dt;
                if (barrelSeekTime > 5f) { badBarrel = targetBarrel; badBarrelUntil = Time.time + 20f; targetBarrel = null; barrelSeekTime = 0f; cooldown = 2f; }   // ei pääse perille (jumissa pöydän tms. kanssa): luovuttaa ja kokeilee toista
            }
            else barrelSeekTime = 0f;
            if (targetBarrel != null)
            {
                Vector3 b = targetBarrel.transform.position;
                float toPlayer = p.x > b.x ? 1f : -1f;
                Vector2 spot = new Vector2(b.x - toPlayer * 0.8f, b.y);   // tynnyrin taakse, pelaajasta katsoen
                Vector2 tb = spot - (Vector2)me;
                facingRight = b.x > me.x;
                if (punchesBarrels && tb.magnitude < 0.4f)
                {
                    // perillä: isku tynnyriin (yläisku), tynnyri lähtee vierimään pelaajaa kohti kun isku osuu
                    barrelPunchTarget = targetBarrel;
                    targetBarrel = null;
                    moving = false;
                    attackRolled = false;
                    usingAlt = false; usingCap = false; usingCapCross = false; usingPunch3 = false; usingUppercut = false; comboSeq = null;
                    usingPunch2 = Has(punch2Sprites);
                    Enter(State.Windup);
                    return;
                }
                if (tb.magnitude < 0.4f)
                {
                    targetBarrel.PickUp();
                    heldBarrel = targetBarrel;
                    targetBarrel = null;
                    moving = false;
                    Enter(State.BarrelLift);
                    return;
                }
                moving = true;
                float run = LocomotionMultiplier(true);
                float stepX = Mathf.Min(Mathf.Abs(tb.x), moveSpeedX * run * dt);
                float stepY = Mathf.Min(Mathf.Abs(tb.y), moveSpeedY * run * dt);
                Move(new Vector2(Mathf.Sign(tb.x) * stepX, Mathf.Sign(tb.y) * stepY));
                return;
            }
        }

        // pullo: lattialla ehjä pullo lähellä ja pelaaja ei aivan vieressä -> haetaan, nostetaan ja heitetään
        if ((HasBottleSprites || HasPieThrowArt) && BottleRun(dt, p, me)) return;

        // liian kauan aivan vieressä: tarttuu heti (pomo)
        bool close = Mathf.Abs(p.x - me.x) <= grabRange + 0.3f && Mathf.Abs(p.y - me.y) <= depthTolerance;
        closeTimer = close ? closeTimer + dt : Mathf.Max(0f, closeTimer - dt);
        if (grabWhenCloseTime > 0f && closeTimer >= grabWhenCloseTime && Has(grabSprites) && !player.IsDown)
        {
            closeTimer = 0f;
            facingRight = p.x > me.x;
            if (CanGrabPlayer()) { moving = false; grabIntent = false; attackRolled = false; Enter(State.GrabReach); return; }
        }
        if (skatePass && !boardLost) { SkatePass(dt, p, me); return; }   // laudalla aina ohiajossa (ei vaihtelua jahtiin -> ei välkettä)

        // kun hyökkäys on taas mahdollinen, arvotaan kerran: lyönti vai heittoyritys
        if (cooldown <= 0f && !attackRolled)
        {
            bool heroBlocks = player != null && grabVsBlockChance > 0f && player.BlocksFrom(transform.position.x);   // torjuva hero napataan herkemmin
            grabIntent = grabsHero && Has(grabSprites) && Random.value < (heroBlocks ? Mathf.Max(grabChance, grabVsBlockChance) : grabChance);
            flanking = otherFighterVisible && (forcedFlank || Random.value < flankChance);
            forcedFlank = false;
            attackRolled = true;
        }
        float dist = grabIntent ? grabRange * 0.6f : attackRange * 0.8f;   // heittoa varten mennään aivan viereen
        float yOff = 0f;
        if (attackRank == 0 && flanking) side = player.FacingRight ? -1f : 1f;   // pelaajan selän taakse
        else if (attackRank == 1 && first != null) side = first.transform.position.x >= p.x ? -1f : 1f;
        else if (attackRank >= 2)
        {
            if (displayName == "Rosvo")
            {
                // Rosvot tulevat lähelle myös muiden tapellessa, eivät jää laitaan.
                dist = attackRange * 0.8f;
                yOff = (GetInstanceID() % 3) * 0.2f;
            }
            else
            {
                dist = Mathf.Min(3.4f + (attackRank - 2) * 0.9f, 5.2f);
                yOff = (attackRank % 2 == 0) ? 0.7f : -0.7f;
                yOff += Mathf.Sin(Time.time * 1.1f + GetInstanceID() * 0.37f) * 0.5f;
            }
        }
        if (retreatTimer > 0f)
        {
            // iske ja vetäydy: hetki kauempana ennen seuraavaa hyökkäystä
            retreatTimer -= dt;
            dist = 3.6f;
            // pelaaja painaa perään (lähellä ja katsoo kohti): vetäytyminen loppuu, ei karata kesken tappelun
            if (myD < attackRange + 0.9f && player.FacingRight == (me.x > p.x)) { retreatTimer = 0f; dist = attackRange * 0.8f; }
        }
        Vector2 target = new Vector2(p.x + side * dist, p.y + yOff);
        target = ClampChaseTarget(target, me, p);
        side = target.x >= p.x ? 1f : -1f;
        // toiselle puolelle mennessä kaarretaan pelaajan ohi syvyyssuunnassa, ei kävellä läpi
        bool crossing = Mathf.Sign(me.x - p.x) != side && Mathf.Abs(me.x - p.x) < dist + 1.5f;
        if (crossing)
        {
            float minY = player.minDepthY, maxY = player.maxDepthY;
            float arc = me.y >= p.y ? 1f : -1f;
            if (p.y + arc * flankArcDepth > maxY || p.y + arc * flankArcDepth < minY) arc = -arc;
            target.y = Mathf.Clamp(p.y + arc * flankArcDepth, minY + 0.1f, Area.MaxDepthAt(target.x, maxY) - 0.1f);
        }
        Vector2 to = target - (Vector2)me;
        // vuoroaan odottava ei peräänny, kun pelaaja tulee kohti: pysyy paikallaan (pelaaja pääsee kimppuun). Kaikilla vihuilla:
        // muuten järjestyksen vaihtuessa (pelaaja liikkuu) äsken lähin lähtee kävelemään poispäin.
        if (attackRank >= 2 && retreatTimer <= 0f && !crossing && !turningFromEdge && Mathf.Sign(to.x) == Mathf.Sign(me.x - p.x)) to.x = 0f;

        facingRight = turningFromEdge ? target.x > me.x : p.x > me.x;

        // rynnäkkö (taklaus): samalla syvyydellä matkan päässä -> syöksy pelaajaa kohti
        float adx = Mathf.Abs(me.x - p.x);
        // juoksun päätteeksi liukuva polvi (taklaus): juoksusta suoraan polvi edellä heroa kohti
        if (runKneeTackle && running && moving && cooldown <= 0.3f && Time.time >= nextRunKnee && !player.IsDown && Has(punch3Sprites)
            && adx >= 1.5f && adx <= 3.3f && Mathf.Abs(me.y - p.y) <= depthTolerance && Random.value < 3f * Time.deltaTime)   // noin puolet juoksuista
        {
            nextRunKnee = Time.time + 3.5f; rushAfterBar = false;
            moving = false; attackRolled = false; facingRight = p.x > me.x;
            usingCap = usingCapCross = usingAlt = usingPunch2 = usingUppercut = usingDoubleKick = false; comboSeq = null;
            SetAttack('K'); runKnee = true;
            Enter(State.Windup);
            return;
        }
        // harkon heiton jälkeen juostaan lähelle ja aloitetaan läpsy- tai potkukombo
        if (rushAfterBar && (Time.time > rushUntil || player.IsDown)) rushAfterBar = false;
        if (rushAfterBar && cooldown <= 0.6f && adx <= kickStartRange && Mathf.Abs(me.y - p.y) <= depthTolerance)
        {
            moving = false; attackRolled = false; facingRight = p.x > me.x;
            Enter(HasKickCombo && (!HasSlaps || Random.value < 0.5f) ? State.KickCombo : State.Slaps);
            return;
        }
        // liukutaklaus matkan päästä: juoksee kohti ja liukuu jalat edellä
        if (HasSlide && cooldown <= 0f && Time.time >= nextSlide && !player.IsDown && adx >= slideMinRange && adx <= slideMaxRange
            && Mathf.Abs(me.y - p.y) <= depthTolerance * 1.5f && attackRank <= 1 && Random.value < slideChance * dt * 2f)
        {
            moving = false; attackRolled = false; facingRight = p.x > me.x;
            Enter(State.SlideTackle);
            return;
        }
        if (HasKickCombo && cooldown <= 0f && !player.IsDown && adx >= 1.6f && adx <= kickStartRange && Mathf.Abs(me.y - p.y) <= depthTolerance && attackRank <= 1
            && Random.value < kickComboChance * dt * 2f)
        {
            moving = false; attackRolled = false; facingRight = p.x > me.x;
            Enter(State.KickCombo);
            return;
        }
        // läpsykombo jo puolen ruudun päästä: astuu läpsiessään eteen (10 × askel), joten tavoittaa pelaajan
        if (HasSlaps && cooldown <= 0f && !player.IsDown && adx <= 4.2f && Mathf.Abs(me.y - p.y) <= depthTolerance && attackRank <= 1
            && Random.value < slapChance * dt * 2.5f)
        {
            moving = false; attackRolled = false; facingRight = p.x > me.x;
            Enter(State.Slaps);
            return;
        }
        // kultaharkon heitto matkan päästä samalla syvyydellä
        if (HasBarThrow && cooldown <= 0f && Time.time >= nextBarThrow && !player.IsDown && adx >= barThrowMinRange && adx <= barThrowMaxRange
            && Mathf.Abs(me.y - p.y) <= depthTolerance * 0.8f && Random.value < barThrowChance * dt * 2f)
        {
            moving = false; attackRolled = false;
            facingRight = p.x > me.x;
            usingTireThrow = false;
            Enter(State.BarThrow);
            return;
        }
        // rengas: uusi käteen, kun edellisestä on aikaa ja hero on kaukana
        if (!hasTire && HasTireArt && tireRearmTime > 0f && Time.time >= tireRearmAt && adx >= 6f) SetTire(true);
        // renkaan heitto matkan päästä samalla syvyydellä
        if (hasTire && HasTireArt && cooldown <= 0f && Time.time >= nextBarThrow && !player.IsDown && adx >= tireThrowMinRange && adx <= tireThrowMaxRange
            && Mathf.Abs(me.y - p.y) <= depthTolerance * 0.8f && Random.value < tireThrowChance * dt * 2f)
        {
            moving = false; attackRolled = false;
            facingRight = p.x > me.x;
            usingTireThrow = true;
            Enter(State.BarThrow);
            return;
        }
        bool cornered = PlayerCornered();   // nurkkaan ahdistettu pelaaja: taklaus lähempää ja moninkertaisella todennäköisyydellä
        if (chargeRange > 0f && Has(altAttackSprites) && attackRank <= 1 && cooldown <= 0f && retreatTimer <= 0f && !player.IsDown
            && !grabIntent && adx >= (cornered ? Mathf.Min(chargeMinRange, 1.0f) : chargeMinRange) && adx <= chargeRange
            && Mathf.Abs(me.y - p.y) <= (chargeToEdge ? (cornered ? 2.2f : 1.4f) : depthTolerance * 0.8f)
            && Random.value < altChance * dt * 3f * (cornered ? 3f : 1f))
        {
            moving = false;
            attackRolled = false;
            usingAlt = true;
            Enter(State.Windup);
            return;
        }

        // ennakko: lataus alkaa hieman ennen lyöntietäisyyttä (pelaaja on tulossa kohti), muuten hero ehtii aina lyödä ensin latauksen aikana
        float lead = (!grabIntent && NoExternalBrain && attackRank <= 1 && !player.IsDown) ? 0.7f : 0f;
        bool inRange = Mathf.Abs(me.x - p.x) <= (grabIntent ? grabRange : attackRange + lead) && Mathf.Abs(me.y - p.y) <= depthTolerance;
        // vuoroaan odottavakin lyö, jos pelaaja on tullut viereen (holdGround)
        bool myTurn = attackRank <= 1 || closeTimer > (holdGround ? 0.35f : 0.6f);
        // pelaaja tulee lyöntietäisyydelle: vihu reagoi nopeasti (jäljellä oleva odotus lyhenee), ei jää tuijottamaan sekunteja
        if (inRange && !wasInAttackRange && myTurn && NoExternalBrain && !grabIntent) cooldown = Mathf.Min(cooldown, 0.25f);
        wasInAttackRange = inRange;
        if (inRange && myTurn && cooldown <= 0f && retreatTimer <= 0f && !player.IsDown)
        {
            moving = false;
            attackRolled = false;                 // seuraava hyökkäys arvotaan uudelleen
            if (grabIntent) { Enter(State.GrabReach); return; }
            if (HasClinch && Mathf.Abs(me.x - p.x) <= Mathf.Max(clinchReach + 0.2f, attackRange) && Random.value < clinchChance) { Enter(State.Clinch); return; }
            if (HasSlaps && Random.value < slapChance) { facingRight = p.x > me.x; Enter(State.Slaps); return; }
            if (HasKickCombo && Random.value < kickComboChance) { facingRight = p.x > me.x; Enter(State.KickCombo); return; }
            if (Has(bellySprites) && bellySprites.Length >= 8 && Mathf.Abs(me.x - p.x) <= bellyRange && Random.value < bellyChance)
            { StartBelly(false); return; }
            usingAlt = Has(altAttackSprites) && Random.value < (chargeRange <= 0f ? altChance : (cornered ? Mathf.Max(altNearChance, 0.85f) : SelfCornered() ? Mathf.Max(altNearChance, 0.6f) : altNearChance));   // rynnäkkö kaukaa, vierestä vain altNearChance (nurkassa useammin)
            RollPunch23();
            Enter(State.Windup);
            return;
        }

        if (to.magnitude > 0.08f)
        {
            moving = true;
            Vector2 dir = to.normalized;
            // kaukana juostaan (myös kierrettäessä selän taakse)
            float run = LocomotionMultiplier(to.magnitude > (running ? runDistance * 0.75f : runDistance) || crossing || rushAfterBar);   // hystereesi: juoksu ei välky juoksun ja kävelyn välillä rajamatkalla (kuvat vaihtuvat silloin joka ruudulla)
            Vector2 step = new Vector2(dir.x * moveSpeedX, dir.y * moveSpeedY) * run * dt;
            step.x = Mathf.Sign(to.x) * Mathf.Min(Mathf.Abs(to.x), Mathf.Abs(step.x));
            step.y = Mathf.Sign(to.y) * Mathf.Min(Mathf.Abs(to.y), Mathf.Abs(step.y));
            Move(step);
        }
        else moving = false;
    }

    float nextDeflectAt;
    [Tooltip("Tynnyrin lyönti takaisin (Metsuri): todennäköisyys, että pelaajan heittämä tynnyri lyödään takaisin sen sijaan että se osuu. Vaatii punchesBarrels.")]
    public float barrelDeflectChance = 0.55f;
    /// Pelaajan heittämä tynnyri on osumassa: vihu lyö sen takaisin pelaajaa kohti (jos ehtii, ei ole kesken iskun tai kaatumisen ja arpa osuu). True = tynnyri torjuttu, ei vahinkoa.
    public bool TryDeflectBarrel(Crate c)
    {
        if (!punchesBarrels || c == null || IsDead || player == null || Time.time < nextDeflectAt) return false;
        if (state != State.Idle && state != State.Chase && state != State.Recover && state != State.Block) return false;
        if (Random.value > barrelDeflectChance) return false;
        nextDeflectAt = Time.time + 3.5f;
        float toward = player.transform.position.x >= transform.position.x ? 1f : -1f;
        facingRight = toward > 0f;
        SetAttack('-');                 // tavallinen isku
        punchLanded = true;             // ei osu itse pelaajaan
        Enter(State.Punch);
        if (c.Kick(toward, this, barrelDamage, barrelThrowSpeed) && CameraFollow.Instance != null) CameraFollow.Shake(0.1f, 0.12f);
        Debug.Log("[Metsuri] löi tynnyrin takaisin");
        return true;
    }

    /// Isku osuu tynnyriin: tynnyri lähtee vierimään pelaajaa kohti ja kaataa vihut ja pelaajan tieltään.
    void KickBarrelPunch()
    {
        var c = barrelPunchTarget;
        barrelPunchTarget = null;
        if (c == null || !c.IsBarrel) return;
        float dir = player != null ? (player.transform.position.x < c.transform.position.x ? -1f : 1f) : (facingRight ? 1f : -1f);
        if (c.Kick(dir, this, barrelDamage, barrelThrowSpeed) && CameraFollow.Instance != null) CameraFollow.Shake(0.1f, 0.12f);
    }

    /// Tämä vihu on itse ahdistettu nurkkaan: lähellä ruudun / alueen reunaa ja pelaaja on reunan ja kentän keskustan välissä (Metsuri purkautuu taklauksella).
    bool SelfCornered()
    {
        if (corneredRange <= 0f || player == null) return false;
        float px = player.transform.position.x, mx = transform.position.x;
        float lo = float.NegativeInfinity, hi = float.PositiveInfinity;
        var cam = Camera.main;
        if (cam != null)
        {
            float half = Mathf.Max(0.1f, cam.orthographicSize * cam.aspect - 0.9f);
            lo = cam.transform.position.x - half;
            hi = cam.transform.position.x + half;
        }
        var area = Area.Current;
        if (area != null)
        {
            if (area.walkMinX != 0f) lo = Mathf.Max(lo, area.walkMinX + 0.25f);
            if (area.walkMaxX != 0f) hi = Mathf.Min(hi, area.walkMaxX - 0.25f);
        }
        if (!(lo < hi) || float.IsInfinity(lo)) return false;
        if (mx <= lo + corneredRange && px > mx && px - mx < 3.2f) return true;
        if (mx >= hi - corneredRange && px < mx && mx - px < 3.2f) return true;
        return false;
    }

    /// Pelaaja on ahdistettu nurkkaan: lähellä ruudun / alueen reunaa ja tämä vihu on hänen ja kentän keskustan välissä.
    bool PlayerCornered()
    {
        if (corneredRange <= 0f || player == null) return false;
        float px = player.transform.position.x, mx = transform.position.x;
        float lo = float.NegativeInfinity, hi = float.PositiveInfinity;
        var cam = Camera.main;
        if (cam != null)
        {
            float half = Mathf.Max(0.1f, cam.orthographicSize * cam.aspect - 0.9f);
            lo = cam.transform.position.x - half;
            hi = cam.transform.position.x + half;
        }
        var area = Area.Current;
        if (area != null)
        {
            if (area.walkMinX != 0f) lo = Mathf.Max(lo, area.walkMinX + 0.25f);
            if (area.walkMaxX != 0f) hi = Mathf.Min(hi, area.walkMaxX - 0.25f);
        }
        if (!(lo < hi) || float.IsInfinity(lo)) return false;
        if (px <= lo + corneredRange && mx > px) return true;    // pelaaja vasemmassa reunassa, vihu oikealla
        if (px >= hi - corneredRange && mx < px) return true;    // pelaaja oikeassa reunassa, vihu vasemmalla
        return false;
    }

    Vector2 ClampChaseTarget(Vector2 target, Vector3 me, Vector3 opponent)
    {
        turningFromEdge = false;
        if (player != null && Mathf.Abs(player.transform.position.x - me.x) > 30f) return target;
        float lo = float.NegativeInfinity, hi = float.PositiveInfinity;
        var cam = Camera.main;
        if (cam != null)
        {
            float half = Mathf.Max(0.1f, cam.orthographicSize * cam.aspect - 0.9f);
            lo = cam.transform.position.x - half;
            hi = cam.transform.position.x + half;
        }
        var area = Area.Current;
        if (area != null)
        {
            if (area.walkMinX != 0f) lo = Mathf.Max(lo, area.walkMinX + 0.25f);
            if (area.walkMaxX != 0f) hi = Mathf.Min(hi, area.walkMaxX - 0.25f);
        }
        if (lo <= hi)
        {
            // Reunasta palataan kohteeseen koko lähestymisen ajan, ei vain yhden askeleen.
            if (me.x <= lo + 0.7f || me.x >= hi - 0.7f || target.x < lo || target.x > hi)
                edgeApproach = true;
            if (edgeApproach)
            {
                float side = me.x >= opponent.x ? 1f : -1f;
                target = new Vector2(opponent.x + side * attackRange * 0.65f, opponent.y);
                retreatTimer = 0f; flanking = false;
                turningFromEdge = true;
            }
            target.x = Mathf.Clamp(target.x, lo, hi);
        }
        if (player != null)
        {
            float minY = player.minDepthY + 0.1f;
            float maxY = Area.MaxDepthAt(target.x, player.maxDepthY) - 0.1f;
            target.y = Mathf.Clamp(target.y, minY, Mathf.Max(minY, maxY));
        }
        return target;
    }

    /// Taklauksen juoksu (vauhdinotto ja liuku): tömisevät askeleet ja ruudun tärinä.
    void Stomp(float dt)
    {
        bool charging = usingAlt && altLungeSpeed > 0f
            && (state == State.Windup || (state == State.Punch && !punchLanded && stateTime < altLungeTime));
        bool hasStomp = stompSounds != null && stompSounds.Length > 0;
        if (!charging || (stompShake <= 0f && !hasStomp)) { stompTimer = 0f; return; }
        stompTimer -= dt;
        if (stompTimer > 0f) return;
        stompTimer = stompInterval * Random.Range(0.9f, 1.1f);
        if (hasStomp && audioSource != null) audioSource.PlayOneShotLeveled(stompSounds[Random.Range(0, stompSounds.Length)], stompVolume);
        if (stompShake > 0f && enemyTarget == null && CameraFollow.Instance != null) CameraFollow.Shake(stompShake, 0.1f);   // ei vihujen keskinäisessä tappelussa
    }

    /// Skettari laudalla: kova vauhti pelaajan ohi, käännös toisella puolella, lyönti ohituksessa.
    void SkatePass(float dt, Vector3 p, Vector3 me)
    {
        if (passDir == 0) passDir = me.x < p.x ? 1 : -1;
        facingRight = passDir > 0;
        moving = true;
        float spd = moveSpeedX * runSpeedMultiplier;
        float dy = p.y - me.y;
        Move(new Vector2(passDir * spd * dt, Mathf.Clamp(dy, -moveSpeedY * dt, moveSpeedY * dt)));
        animClock += dt * (runSpeedMultiplier - 1f);
        float moved = Mathf.Abs(transform.position.x - me.x);
        float past = (me.x - p.x) * passDir;   // > 0: pelaajan ohi
        // käännös: vasta reilusti pelaajan ohi (tai ruudun reunassa ohi ajettua), ja enintään yksi käännös / passTurnInterval
        bool farPast = past >= passOvershoot;
        bool blocked = moved < spd * dt * 0.3f;
        if ((farPast || blocked) && Time.time - lastTurnTime >= passTurnInterval)
        {
            passDir = -passDir;
            lastTurnTime = Time.time;
        }
        // lyönti ohituksessa: pelaaja edessä lyöntietäisyydellä samalla syvyydellä
        float ahead = -past;
        if (attackRank <= 1 && cooldown <= 0f && retreatTimer <= 0f && !player.IsDown && ahead > 0.4f && ahead < attackRange + 0.8f && Mathf.Abs(dy) <= depthTolerance)
        {
            moving = false;
            attackRolled = false;
            usingAlt = Has(altAttackSprites);   // syöksylyönti: vauhti jatkuu iskussa
            Enter(State.Windup);
        }
    }

    void StartBelly(bool counter)
    {
        moving = false;
        bellyHit = false; bellyLaughed = false;
        if (player != null) facingRight = player.transform.position.x > transform.position.x;
        Enter(State.Belly);
        if (counter) stateTime = bellyPumpFrameTime;   // vastaisku alkaa suoraan latauksesta
    }

    void TryBellyHit()
    {
        if (player == null) return;
        Vector3 p = player.transform.position, me = transform.position;
        float dx = p.x - me.x;
        bool burst = true;   // jokainen töytäisy lennättää: anteliaampi osumaetäisyys (hero hakkaa pomoa lähietäisyydeltä seinää vasten), suunta käännetään iskuhetkellä
        if (burst) facingRight = dx >= 0f;
        bool front = facingRight ? dx >= -0.3f : dx <= 0.3f;
        float rangeX = bellyRange + (burst ? 1.0f : 0.3f), tolY = depthTolerance * (burst ? 1.5f : 1f);
        if (!front || Mathf.Abs(dx) > rangeX || Mathf.Abs(p.y - me.y) > tolY) { if (burst) Debug.Log("[Purkaus] töytäisy meni ohi: dx=" + dx.ToString("0.0") + " dy=" + (p.y - me.y).ToString("0.0")); return; }
        if (player.AirHeight > (burst ? 2.2f : 0.9f)) return;
        if (!player.TakeKnockdown(bellyDamage, me.x, bellyKnockSpeed, bellyKnockUp, this, true) && burst)   // vatsatöytäisyä ei voi torjua
            Debug.Log("[Purkaus] hero ei lentänyt (tila: iskunkestävä tai jo kaatumassa)");
    }

    // ---------------- Vihut toisiaan vastaan ----------------

    /// Laivan rosvo (myös salin Kovikset): rosvojen ryhmässä tai nimeltään rosvo.
    bool IsPirate
    {
        get
        {
            if (pirateChecked) return pirate;
            pirateChecked = true;
            pirate = !ally && (displayName == "Rosvo" || name.StartsWith("Rosvo")
                     || (transform.parent != null && transform.parent.name.ToLowerInvariant().Contains("rosvot")));
            return pirate;
        }
    }
    bool pirate, pirateChecked;

    /// Onko pystyssä olevia rosvoja lähellä: silloin seilorit ja puliukot käyvät vain niiden kimppuun eivätkä toistensa.
    bool PirateNear(Vector3 me, float range)
    {
        foreach (var e in All)
            if (VisibleFighter(e) && e.IsPirate && !e.TargetDown(e)
                && Mathf.Abs(e.transform.position.x - me.x) <= range) return true;
        return false;
    }

    bool TargetDown(Enemy e) => e.state == State.Down || e.state == State.GetUp || e.state == State.Dead || e.state == State.Held;

    /// Valitsee kohteen: portsari lähimmän (pelaaja tai muu kuin portsari), muut vain kostavat lyöjälleen hetken.
    [Tooltip("Tappelun voimakkuus kohteen valinnassa (0 = automaattinen: elämäpisteet; Tom, Rekkamies ja Betty ovat paljon vahvempia).")]
    public float fightWeight;
    float FightWeight
    {
        get
        {
            if (fightWeight > 0f) return fightWeight;
            float w = Mathf.Max(30f, maxHealth);
            if (bigBody) w *= 1.25f;
            if (displayName == "Tom" || displayName == "Rekkamies" || displayName == "Betty") w *= 1.8f;
            return w;
        }
    }

    /// Kohteen "etäisyys" kun kaikki tappelevat kaikkia vastaan: pienemmät vihut hakeutuvat ensisijaisesti isompien kimppuun (isompi näyttää lähempänä).
    float TargetScore(Enemy e, float dist)
    {
        float mine = FightWeight, theirs = e.FightWeight;
        return dist * Mathf.Clamp(Mathf.Pow(mine / theirs, 0.6f), 0.4f, 2f);
    }

    bool UpdateEnemyTarget()
    {
        if (enemyTarget != null && (!VisibleFighter(enemyTarget) || TargetDown(enemyTarget) || (!string.IsNullOrEmpty(brawlGroup) && enemyTarget.brawlGroup == brawlGroup) || (!fightsEveryone && !ally && Time.time > grudgeUntil)))
            enemyTarget = null;
        if (brawlsWithOthers && !ally)
        {
            if (Time.time >= retargetTime || enemyTarget == null)
            {
                retargetTime = Time.time + 0.6f;
                Vector3 me = transform.position;
                float heroD = player != null && !player.IsDown ? Mathf.Abs(player.transform.position.x - me.x) + Mathf.Abs(player.transform.position.y - me.y) * 2f : float.MaxValue;
                Enemy pick = null; float best = float.MaxValue;
                foreach (var e in All)
                {
                    if (e == this || e.ally || !VisibleFighter(e) || TargetDown(e)) continue;
                    if (brawlGroup.Length > 0 && e.brawlGroup == brawlGroup) continue;   // oma ryhmä ei lyö toisiaan
                    Vector3 q = e.transform.position;
                    if (Mathf.Abs(q.x - me.x) > 14f) continue;
                    float d = TargetScore(e, Mathf.Abs(q.x - me.x) + Mathf.Abs(q.y - me.y) * 2f);
                    if (d < best) { best = d; pick = e; }
                }
                enemyTarget = pick != null && heroD > brawlHeroPriority ? pick : null;
                if (enemyTarget != null) grudgeUntil = Time.time + 1.5f;
            }
            return enemyTarget != null;
        }
        if (ally)
        {
            // liittolainen: lähin vihu (ei pelaaja, ei toinen liittolainen)
            // kohde pysyy samana, kunnes se kaatuu tai karkaa (ei edestakaista kohteenvaihtoa)
            if (enemyTarget != null && !TargetDown(enemyTarget) && VisibleFighter(enemyTarget) && Mathf.Abs(enemyTarget.transform.position.x - transform.position.x) < 9f) { retargetTime = Time.time + 0.6f; return true; }
            if (Time.time >= retargetTime || (enemyTarget != null && TargetDown(enemyTarget)))
            {
                retargetTime = Time.time + 0.6f;
                Vector3 me = transform.position; float best = float.MaxValue; Enemy pick = null;
                bool pirates = PirateNear(me, 14f);   // rosvoja paikalla: vain niitä vastaan (ei puliukkoja)
                foreach (var e in All)
                {
                    if (e == this || e.ally || !VisibleFighter(e) || TargetDown(e)) continue;
                    if (pirates && !e.IsPirate) continue;
                    Vector3 q = e.transform.position;
                    if (Mathf.Abs(q.x - me.x) > 14f) continue;
                    if (player != null && Mathf.Abs(q.x - player.transform.position.x) > 12f) continue;   // ei karkaa heron luota vihujen perään
                    float d = Mathf.Abs(q.x - me.x) + Mathf.Abs(q.y - me.y) * 2f;
                    if (d < best) { best = d; pick = e; }
                }
                enemyTarget = pick;
            }
            return enemyTarget != null;
        }
        if (!fightsEveryone && Time.time >= retargetTime && (enemyTarget == null || Time.time > grudgeUntil))
        {
            // tavallinen vihu: lähellä oleva liittolainen (seilori) kelpaa kohteeksi, jos se on lähempänä kuin pelaaja
            retargetTime = Time.time + 0.8f;
            Vector3 me = transform.position;
            float dp = player != null && !player.IsDown ? Mathf.Abs(player.transform.position.x - me.x) + Mathf.Abs(player.transform.position.y - me.y) * 2f : float.MaxValue;
            Enemy pick = null; float best = dp - 0.5f;
            foreach (var e in All)
            {
                if (!(e.ally || (huntsBrawlers && e.fightsEveryone)) || !VisibleFighter(e) || TargetDown(e)) continue;
                Vector3 q = e.transform.position;
                float d = Mathf.Abs(q.x - me.x) + Mathf.Abs(q.y - me.y) * 2f;
                if (d < best) { best = d; pick = e; }
            }
            if (pick != null) { enemyTarget = pick; grudgeUntil = Time.time + 2.5f; }
        }
        // puliukko: rosvojen kanssa samaan aikaan vain rosvoja vastaan (seilorit ja hero rauhaan); kosto seilorille unohtuu heti
        bool piratesNear = fightsEveryone && PirateNear(transform.position, 12f);
        if (piratesNear && enemyTarget != null && !enemyTarget.IsPirate) { enemyTarget = null; retargetTime = 0f; }
        if (fightsEveryone && Time.time >= retargetTime)
        {
            retargetTime = Time.time + 0.6f;
            Vector3 me = transform.position;
            Vector3 pp = player.transform.position;
            float best = player.IsDown || piratesNear ? float.MaxValue : Mathf.Abs(pp.x - me.x) + Mathf.Abs(pp.y - me.y) * 2f;
            Enemy pick = null;
            foreach (var e in All)
            {
                if (e == this || (e.fightsEveryone && e.displayName == displayName) || !VisibleFighter(e) || TargetDown(e)) continue;   // samannimiset (puliukot) eivät tappele keskenään
                if (!string.IsNullOrEmpty(brawlGroup) && e.brawlGroup == brawlGroup) continue;   // samalla puolella (esim. punkkari ja kovis, tanya ja jakuza)
                if (piratesNear && !e.IsPirate) continue;
                Vector3 q = e.transform.position;
                if (Mathf.Abs(q.x - me.x) > 12f) continue;
                float d = TargetScore(e, Mathf.Abs(q.x - me.x) + Mathf.Abs(q.y - me.y) * 2f);
                if (d < best - 0.5f) { best = d; pick = e; }
            }
            if (Time.time > grudgeUntil || enemyTarget == null) enemyTarget = pick;
        }
        return enemyTarget != null;
    }

    void ChaseEnemy(float dt)
    {
        Vector3 t = enemyTarget.transform.position, me = transform.position;
        float side = me.x >= t.x ? 1f : -1f;
        Vector2 target = ClampChaseTarget(new Vector2(t.x + side * attackRange * 0.8f, t.y), me, t);
        Vector2 to = target - (Vector2)me;
        facingRight = turningFromEdge ? target.x > me.x : t.x > me.x;
        bool inRange = Mathf.Abs(me.x - t.x) <= attackRange && Mathf.Abs(me.y - t.y) <= depthTolerance;
        // heittäjä (Kovis) voi napata liittolaisen (seilorin) ja heittää sen
        if (inRange && cooldown <= 0f && !TargetDown(enemyTarget) && (enemyTarget.ally || grabsAnyone) && Has(grabSprites) && !TimedGrab
            && (!grabsLightOnly || (!IsHeavyweight(enemyTarget) && !enemyTarget.bigBody))
            && Mathf.Abs(me.x - t.x) <= grabRange + 0.3f && enemyTarget.state != State.Held && enemyTarget.state != State.Airborne
            && enemyTarget.state != State.GrabLift && enemyTarget.state != State.GrabThrow   // ei kesken toisen heittoa
            && Random.value < grabChance)
        {
            moving = false; thrown = false;
            grabbedEnemy = enemyTarget;
            grabbedEnemy.BeginHeldByPlayer(me.x, grabbedEnemy.HasFlipArt);   // omat lentokuvat, jos on
            Enter(State.GrabLift);
            return;
        }
        if (inRange && cooldown <= 0f && !TargetDown(enemyTarget))
        {
            moving = false;
            attackRolled = false;
            usingAlt = Has(altAttackSprites) && Random.value < altChance;
            RollPunch23();
            Enter(State.Windup);
            return;
        }
        if (to.magnitude > 0.08f)
        {
            moving = true;
            float run = LocomotionMultiplier(to.magnitude > (ally && running ? 2.2f : 3.5f));
            Vector2 dir = to.normalized;
            Vector2 step = new Vector2(dir.x * moveSpeedX, dir.y * moveSpeedY) * run * dt;
            step.x = Mathf.Sign(to.x) * Mathf.Min(Mathf.Abs(to.x), Mathf.Abs(step.x));
            step.y = Mathf.Sign(to.y) * Mathf.Min(Mathf.Abs(to.y), Mathf.Abs(step.y));
            Move(step);
        }
        else moving = false;
    }

    /// Toinen ja kolmas isku arvotaan, ellei vaihtoehtoista hyökkäystä valittu.
    void RollPunch23()
    {
        runKnee = false;
        usingDoubleKick = false;
        comboSeq = null;
        usingUppercut = false;
        if (!usingAlt && Has(uppercutSprites) && Random.value < uppercutChance) { usingUppercut = true; usingPunch2 = false; usingPunch3 = false; return; }
        if (!usingAlt && Has(doubleKickSprites) && Random.value < doubleKickChance)
        {
            usingDoubleKick = true; usingPunch2 = usingPunch3 = usingUppercut = false; return;
        }
        // kolmas isku (esim. kierrepotku) arvotaan ensin, ettei kombo vie sen vuoroa
        if (!usingAlt && Has(punch3Sprites) && Random.value < punch3Chance) { usingPunch3 = true; usingPunch2 = false; return; }
        if (!usingAlt && combos != null && combos.Length > 0 && Random.value < comboChance)
        {
            comboSeq = comboInOrder ? combos[comboOrderIdx++ % combos.Length] : combos[Random.Range(0, combos.Length)];   // comboInOrder: kombot aina samassa järjestyksessä (opittava rytmi, esim. Lokin lopputaistelu)
            if (string.IsNullOrEmpty(comboSeq)) comboSeq = null;
            else { comboPos = 0; SetAttack(comboSeq[0]); ComboLog("kombo " + comboSeq + " alkaa" + (enemyTarget != null ? " (kohde " + enemyTarget.name + ")" : " (kohde hero)")); return; }
        }
        usingPunch3 = false;
        usingPunch2 = !usingAlt && Has(punch2Sprites) && Random.value < punch2Chance;
    }

    void SetAttack(char c)
    {
        runKnee = false;
        usingDoubleKick = c == 'D' && Has(doubleKickSprites);
        usingCap = c == 'C' && Has(capSprites); usingCapCross = c == 'X' && Has(capCrossSprites);
        forcedAlt = -1;
        usingAlt = c == 'P' && Has(altAttackSprites);
        if (c >= '0' && c <= '9' && altVariants != null && c - '0' < altVariants.Length && Has(altAttackSprites)) { usingAlt = true; forcedAlt = c - '0'; }   // numero = tietty alt-variantti
        usingPunch2 = c == 'S' && Has(punch2Sprites);
        usingPunch3 = c == 'K' && Has(punch3Sprites);
        usingUppercut = c == 'U' && Has(uppercutSprites);
    }

    /// Kombo menee aina loppuun (vaikka varjonyrkkeilynä), ellei rosvo itse saa kaatavaa iskua.
    /// Kombo jatkuu, ellei hero ole ehtinyt selän taakse (silloin kombo katkeaa ja vihu kääntyy normaalisti).
    bool ComboTargetOk()
    {
        if (enemyTarget != null || player == null) return true;
        return !HeroBehind(0.35f);
    }
    /// Hero on selän puolella vähintään marginin verran.
    public bool HeroBehind(float margin)
    {
        if (player == null) return false;
        float dx = player.transform.position.x - transform.position.x;
        return facingRight ? dx < -margin : dx > margin;
    }

    string ComboBreakReason()
    {
        Vector3 me = transform.position;
        if (enemyTarget != null)
            return TargetDown(enemyTarget) ? "kombo katkesi: kohde maassa" : $"kombo katkesi: kohde liian kaukana ({Mathf.Abs(enemyTarget.transform.position.x - me.x):F1})";
        if (player == null || player.IsDown) return "kombo katkesi: hero maassa";
        if (HeroBehind(0.35f)) return "kombo katkesi: hero selän takana";
        return $"kombo katkesi: hero liian kaukana ({Mathf.Abs(player.transform.position.x - me.x):F1})";
    }

    bool TryHitEnemy(Enemy e)
    {
        if (e == null || (!string.IsNullOrEmpty(brawlGroup) && e.brawlGroup == brawlGroup)) return false;
        Vector3 p = e.transform.position, me = transform.position;
        float dx = p.x - me.x;
        bool front = facingRight ? dx >= -0.2f : dx <= 0.2f;
        if (!front || Mathf.Abs(dx) > CurrentReach + 0.2f || Mathf.Abs(p.y - me.y) > depthTolerance) return false;
        if (usingDoubleKick)
        {
            if (!EnemyHits(e, doubleKickDamage, me.x, true)) return false;
            if (!e.JustBlocked) e.Launch((facingRight ? 1f : -1f) * doubleKickLaunchX, doubleKickLaunchUp);
            e.GotHitBy(this); return true;
        }
        bool upper = usingUppercut && !usingAlt;
        bool kd = upper || (!ComboContinues && !(usingAlt && altKnockdownLightOnly && IsHeavyweight(e)) && (usingAlt ? altKnockdown : usingPunch3 ? punch3Knockdown : usingPunch2 ? punch2Knockdown : punchKnockdown));
        if (!EnemyHits(e, upper ? uppercutDamage : usingAlt ? altDamage : usingPunch3 ? punch3Damage : usingPunch2 ? punch2Damage : punchDamage, me.x, kd)) return false;
        if (upper && !e.JustBlocked) e.Launch((facingRight ? 1f : -1f) * uppercutLaunchX, uppercutLaunchUp);   // alakoukku: ruudun yläreunaan
        if (usingPunch3 && punch3LaunchUp > 0f && !e.JustBlocked) e.Launch((facingRight ? 1f : -1f) * punch3LaunchX, punch3LaunchUp);
        if (usingPunch2 && punch2LaunchUp > 0f && !e.JustBlocked) e.Launch((facingRight ? 1f : -1f) * punch2LaunchX, punch2LaunchUp);   // yläkoukku lennättää
        e.GotHitBy(this);
        e.thrownByEnemy = true;   // kaatuessaan ei osumapysäytystä (maahan iskeytyminen pätki ruutua vihujen tapellessa)
        HitFx.OnHitQuiet();   // vihu vs. vihu: ei osumapysäytystä
        HitSpark.Spawn(new Vector3(p.x, p.y + 2.3f, 0f), kd, Mathf.RoundToInt(-p.y * 100f) + 5, e.JustBlocked);
        return true;
    }

    /// Toinen vihu löi: kosto hetkeksi (portsari vaihtaa kohteen lyöjään).
    void GotHitBy(Enemy a)
    {
        if (a == null || a == this) return;
        if (!string.IsNullOrEmpty(brawlGroup) && a.brawlGroup == brawlGroup) return;
        if (fightsEveryone && a.fightsEveryone && a.displayName == displayName) return;
        if (ally && a.ally) return;
        enemyTarget = a;
        grudgeUntil = Time.time + 5f;
        retargetTime = Time.time + 1.5f;
    }

    readonly HashSet<Enemy> bowled = new HashSet<Enemy>();

    /// Heitetty iso vihu lentää muiden päälle: ne kaatuvat lentosuuntaan (pieni vahinko).
    void BowlOthers()
    {
        if (stateTime < 0.05f) bowled.Clear();
        Vector3 me = transform.position;
        foreach (var e in All.ToArray())
        {
            if (e == this || e == null || e == thrownBy || e.IsDead || bowled.Contains(e) || TargetDown(e) || e.state == State.Airborne) continue;
            if (e.ally && !thrownByEnemy) continue;   // heron lyömä lentävä vihu ei kaada eikä vahingoita heron liittolaista
            Vector3 q = e.transform.position;
            if (Mathf.Abs(q.x - me.x) > 1.1f || Mathf.Abs(q.y - me.y) > 0.55f || height > 2.6f) continue;
            bowled.Add(e);
            float from = knockVel.x != 0f ? q.x - Mathf.Sign(knockVel.x) : me.x;   // kaatuu lentosuuntaan
            if (EnemyHits(e, bowlDamage, from, true))
            {
                if (thrownByEnemy) e.thrownByEnemy = true;   // vihun heittämän kaatama: hiljainen alastulo
                HitFx.OnHitQuiet();   // heitetty vihu kaataa muita: vain osumaääni, ei tärähdystä eikä pysäytystä (monen osuessa peli nykisi)
                HitSpark.Spawn(new Vector3(q.x, q.y + 1.8f, 0f), true, Mathf.RoundToInt(-q.y * 100f) + 5);
            }
        }
    }

    /// Vihun isku toiseen viholliseen: merimieskännin superlyönti koskee vain heron iskuja, ei vihujen keskinäisiä.
    public static bool EnemyStrike;
    public static bool EnemyHits(Enemy target, int damage, float fromX, bool knockdown)
    {
        EnemyStrike = true;
        try { return target.TakeHit(damage, fromX, knockdown); }
        finally { EnemyStrike = false; }
    }

    [Tooltip("Todennäköisyys, että vihu huutaa voitonhuudon (heroDownLaugh), kun hänen iskunsa kaataa kenet tahansa (hero tai toinen vihu).")]
    [Range(0f, 1f)] public float knockdownShoutChance;
    bool TryHitPlayer(bool comboFollow = false)
    {
        bool hit = TryHitPlayerRaw(comboFollow);
        if (hit && knockdownShoutChance > 0f && Random.value < knockdownShoutChance)
        {
            bool floored = enemyTarget != null ? (enemyTarget.state == State.Airborne || enemyTarget.state == State.Down) : (player != null && (player.IsFloored || player.IsAirborneThrown));
            if (floored) VictoryShout();
        }
        return hit;
    }

    bool TryHitPlayerRaw(bool comboFollow = false)
    {
        if (enemyTarget != null) return TryHitEnemy(enemyTarget);
        if (player == null || ally) return false;
        if (usingCap && Has(capSprites)) { ThrowCap(); return false; }   // lippis on oma ammus: lentää heron suuntaan ja osuu perillä
        Vector3 p = player.transform.position, me = transform.position;
        float dx = p.x - me.x;
        bool front = facingRight ? dx >= -0.2f : dx <= 0.2f;
        if ((!front && !(usingAlt && altHitAllAround)) || Mathf.Abs(dx) > CurrentReach + 0.2f) return false;
        if (Mathf.Abs(p.y - me.y) > depthTolerance) return false;
        if (player.AirHeight > 0.9f) return false;   // hypyllä voi väistää
        if (usingCap) return player.TakeHit(capDamage, me.x, this, false);   // lakki silmille: torjuttavissa; osuessaan jättää heron osumatilaan
        if (usingCapCross) return player.TakeHit(capCrossDamage, me.x, this, true);   // suora lakin perään: osuu osumatilassa olevaan (ei torjuntaa eikä counteria)
        if (usingDoubleKick)
            return player.TakeKnockdown(doubleKickDamage, me.x, doubleKickLaunchX, doubleKickLaunchUp, this); // torjuttavissa
        bool mid = ComboContinues;   // kombon keskellä ei kaadeta (seuraava isku tulee perään)
        if (usingUppercut && !usingAlt)
        {
            if (ChargedUppercut)
            {
                // ladattu alakoukku: pelaaja lentää toiselle puolelle ruutua (ei voi torjua, ei napata)
                bool ch = player.TakeKnockdown(uppercutChargedDamage, me.x, uppercutChargeKnockX, uppercutChargeKnockUp, this, true);
                if (ch)
                {
                    HitSpark.Spawn(new Vector3(p.x - Mathf.Sign(dx) * 0.3f, p.y + 2.3f, 0f), true, Mathf.RoundToInt(-p.y * 100f) + 6);
                    HitFx.Freeze(0.28f);
                    if (CameraFollow.Instance != null) CameraFollow.Shake(0.5f, 0.3f);
                }
                return ch;
            }
            bool upHit = player.TakeUppercut(uppercutDamage, me.x, uppercutHeroUp, this);
            if (upHit && player.IsAirborneThrown) nextHeroLaugh = 0f;
            return upHit;
        }
        if (usingAlt && whipAttack && Has(yankSprites) && player.TryCatchWhip(this)) { StartYank(); return true; }
        if (usingAlt && (altKnockdown || altExtraFinal) && !mid && !altExtraSoft) return player.TakeKnockdown(altDamage, me.x, altKnockSpeed, altKnockUp, this, altUnblockable);
        if (!usingAlt && usingPunch3 && punch3Knockdown && !mid)
        {
            bool hit = player.TakeKnockdown(punch3Damage, me.x, punch3LaunchUp > 0f ? punch3LaunchX : 4.5f, punch3LaunchUp > 0f ? punch3LaunchUp : 6f, this, punch3Heavy || punch3Unblockable);
            if (hit && (punch3Heavy || punch3Unblockable))
            {
                // haymaker: iso kipinä nyrkin kohdalla, pitkä pysäytys ja kunnon tärähdys
                HitSpark.Spawn(new Vector3(p.x - Mathf.Sign(dx) * 0.3f, p.y + 2.3f, 0f), true, Mathf.RoundToInt(-p.y * 100f) + 6);
                HitFx.Freeze(0.28f);
                CameraFollow.Shake(0.45f, 0.35f);
            }
            return hit;
        }
        if (!usingAlt && usingPunch3 && runKnee) return player.TakeKnockdown(Mathf.Max(punch3Damage, 16), me.x, 7f, 4.5f, this);   // juoksupolvi kaataa
        if (!usingAlt && usingPunch3) return player.TakeHit(punch3Damage, me.x, this, comboFollow);
        if (!usingAlt && usingPunch2 && punch2Uppercut)
        {
            bool up = player.TakeUppercut(punch2Damage, me.x, uppercutUp, this);
            if (up && player.IsAirborneThrown) nextHeroLaugh = 0f;   // nauru perään, kun hero rojahtaa lattiaan
            return up;
        }
        if (!usingAlt && usingPunch2 && punch2Knockdown && !mid) return player.TakeKnockdown(punch2Damage, me.x, punch2LaunchUp > 0f ? punch2LaunchX : 3.5f, punch2LaunchUp > 0f ? punch2LaunchUp : 5f, this);
        if (!usingAlt && !usingPunch2 && !usingPunch3 && punchKnockdown && !mid) return player.TakeKnockdown(punchDamage, me.x, 3.5f, 4.5f, this);
        return player.TakeHit(usingAlt ? altDamage : usingPunch3 ? punch3Damage : usingPunch2 ? punch2Damage : punchDamage, me.x, this, comboFollow || (comboSeq != null && comboPos > 0));
    }

    // ---------------- Osumat ----------------

    /// Pelaajan isku osuu. attackerX = lyöjän sijainti (mistä suunnasta isku tulee).
    /// Pelaaja lyö renkaan vihun päähän: jää jumiin renkaaseen (vain jos vihulla on renkaan kuvat).
    public bool PutRing(Sprite[] ring, float attackerX)
    {
        if (!HasRingArt) return false;   // myös seilorit (liittolaiset): hero voi lyödä renkaan heidänkin päähänsä
        if (state == State.Down || state == State.GetUp || state == State.Dead || state == State.Ringed) return false;
        if (state == State.GrabLift || state == State.GrabThrow || state == State.Held || state == State.Airborne) return false;
        DropBoard();
        awake = true;
        ringItem = ring; ringHits = 0;
        facingRight = attackerX > transform.position.x;
        height = 0f; verticalVel = 0f;
        flashTimer = 0.1f;
        shakeUntil = HitFx.ShakeUntil(true);
        PlayHurtSound();
        Enter(State.Ringed);
        return true;
    }

    /// Rengas irtoaa ja putoaa lattialle (voi nostaa uudelleen).
    void DropRing(float h)
    {
        if (ringItem == null) return;
        LifeRing.Create(ringItem, transform.position).DropFrom(transform.position + new Vector3(facingRight ? -0.4f : 0.4f, -0.05f, 0f), h);
        ringItem = null;
    }

    /// Räjähdys (Jerrycan) asettaa tämän osuman ajaksi: räjähdystä ei voi torjua (muuten suojaava pomo ohitti sen).
    public static bool ExplosionHit;
    /// Erikoisliike käynnissä (Metsurin iso koukku ja alakoukku, Pierren tornadopotku ja iskuaalto): ei katkea iskuihin eikä kaatoihin, vahinko menee läpi.
    bool SpecialArmorNow => (displayName == "Metsuri" && (usingPunch3 || usingUppercut || usingAlt)) || (brain is PierreBoss prSp && prSp.SpecialActive);
    public bool TakeHit(int damage, float attackerX, bool knockdown)
    {
        if (PieWar.Active && !PieWar.PieDamage) return false;   // piirakkasodassa vain piirakka osuu
        if (ally && !EnemyStrike) return false;   // heron liittolaiseen ei osu heron iskut, esineet eikä räjähdykset (vain vihujen iskut)
        if (waitingToAppear) return false;   // piilossa odottava pomo
        if (HelpShouting) return false;   // avunhuudon ajan vahingoittumaton
        if (brain != null && brain.enabled && brain.InterceptHit(damage, attackerX, knockdown)) return false;   // Deacon väistää
        // nurkkapurkaus: sen aikana iskut uppoavat (puolet vahingosta) mutta eivät keskeytä
        if (isBoss && Time.time < breakoutUntil && state != State.Down && state != State.GetUp && state != State.Dead && state != State.Held && state != State.Ringed)
        {
            int hd = Mathf.Max(1, damage / 2);
            if (health > Dmg(hd))
            {
                awake = true; health -= Dmg(hd);
                LastHit = this; LastHitTime = Time.time; JustBlocked = false;
                flashTimer = 0.1f; shakeUntil = HitFx.ShakeUntil(false); PlayHurtSound();
                return true;
            }
        }
        if (!IsDead) { var mp = Players.Nearest(new Vector3(attackerX, transform.position.y, 0f)); if (mp != null && Mathf.Abs(mp.transform.position.x - attackerX) < 0.6f) mp.AddMayhem(damage); }   // lyönti täyttää mayhem-mittaria
        // kymmenen iskun kombo: kun ketju on päässyt alkamaan, vihu ei torju, vastaa eikä katkaise sitä (pomot vain joskus, ~6 % osumasta)
        bool chainLock = ChainJuggle && (!isBoss || Random.value > 0.06f);
        thrownByEnemy = false;   // pelaajan (tai esineen) isku: normaali pysäytys; vihun isku merkitsee tämän heti perään
        damage = GameSettings.ScaleToEnemy(damage, isBoss);   // vaikeustaso
        // purkauksen taklausjuoksu: mikään isku ei katkaise sitä (vahinko menee läpi)
        if ((burstTackle || altHyperArmor) && usingAlt && health > damage && (state == State.Windup || state == State.Punch || state == State.Recover))
        {
            awake = true; health -= damage; LastHit = this; LastHitTime = Time.time; JustBlocked = false;
            flashTimer = 0.1f; shakeUntil = HitFx.ShakeUntil(false); PlayHurtSound();
            return true;
        }
        // pomon ylivoima: heitto (tarttuminen, nosto, heitto) ja Timpan pääpusku eivät katkea mihinkään (kaatavaankaan iskuun); vahinko menee läpi
        if (health > damage && ((grabArmor && (state == State.GrabReach || state == State.GrabLift || state == State.GrabThrow))
            || (brain is TimppaBrain tpArm && tpArm.Active && (state == State.Windup || state == State.Punch || state == State.Recover))))
        {
            awake = true; health -= damage; LastHit = this; LastHitTime = Time.time; JustBlocked = false;
            flashTimer = 0.1f; shakeUntil = HitFx.ShakeUntil(false); PlayHurtSound();
            return true;
        }
        // kombon aikana tavallinen isku uppoaa, mutta ei katkaise sarjaa (vasen–oikea–vasen menee loppuun)
        if (!chainLock && ((SpecialArmorNow) || (comboArmor && comboSeq != null && comboSeq.Length >= comboArmorMinLength && !((attackerX > transform.position.x) != facingRight && Mathf.Abs(attackerX - transform.position.x) > 0.25f)) || (usingAlt && altHitAllAround && altExtraImpactFrames != null) || counterActive || (brain != null && brain.ArmorNow)) && (!knockdown || SpecialArmorNow || (brain is KingBrain kingArmor && kingArmor.Active) || (brain is AlienBrain alienArmor && alienArmor.SuperArmor)) && health > damage   // pyörähdyspotku (erikoisliike) ei katkea tavalliseen iskuun: 1,1 s lataus katkesi aina ennen osumaa
            && (state == State.Windup || state == State.Punch || state == State.Recover))
        {
            awake = true;
            health -= damage;
            LastHit = this; LastHitTime = Time.time;
            JustBlocked = false;
            flashTimer = 0.1f;
            shakeUntil = HitFx.ShakeUntil(false);
            PlayHurtSound();
            return true;
        }
        if (state == State.Ringed)
        {
            // renkaassa ei voi torjua: iskut uppoavat, kolmas (tai kaatava) isku kaataa renkaan kanssa
            awake = true;
            health = Mathf.Max(0, health - Dmg(damage));
            LastHit = this; LastHitTime = Time.time;
            JustBlocked = false;
            flashTimer = 0.1f;
            bool fall = knockdown || health <= 0 || ++ringHits >= 3;
            shakeUntil = HitFx.ShakeUntil(fall);
            PlayHurtSound();
            if (fall)
            {
                facingRight = attackerX > transform.position.x;
                ringFall = true;
                knockVel = Vector2.zero;
                Enter(State.Down);
            }
            return true;
        }
        if (state == State.Down || state == State.GetUp || state == State.Dead) return false;
        if (state == State.GrabLift || state == State.GrabThrow || state == State.Held || (state == State.Clinch && clinchHolding) || state == State.Slaps
            || (state == State.SlideTackle && slidePhase == 1)) return false;   // heiton, otteen, läpsykombon ja liu'un aikana ei keskeytetä
        if (state == State.Airborne && height > 0.1f)
        {
            if (ChainJuggle) knockdown = true;   // kombon aikana kaikki iskut osuvat ilmassa olevaan
            if (!knockdown) return false;
            if (++airHits > (ChainJuggle ? 14 : MaxJuggleHits)) return false;   // ilmassa olevaan osuu enintään 3 iskua: ei loputonta pätkimistä (nurkassa / seinää vasten)
        }
        if (state == State.Yanked)
        {
            if (stateTime < YankStumble - 0.2f) return false;   // vasta kun lento on alkamassa (läimäisy saa osua hieman ennen lentoa)
            knockdown = true;   // lennossa olevan voi läimäistä takaisin: kaatuu iskusta
        }

        // vatsatöytäisy: iskuun asti maha ottaa iskut vastaan (torjunta); naurun aikana saa osua
        if (state == State.Belly && stateTime < BellyImpactTime)
        {
            JustBlocked = true;
            shakeUntil = HitFx.ShakeUntil(false);
            return true;
        }
        // töytäisyn loppuosa (isku ja nauru): iskut vähentävät energiaa, mutta eivät keskeytä liikettä
        if (state == State.Belly && health > damage)
        {
            awake = true; health -= Dmg(damage); LastHit = this; LastHitTime = Time.time; JustBlocked = false;
            flashTimer = 0.1f; shakeUntil = HitFx.ShakeUntil(false); PlayHurtSound();
            return true;
        }
        // kombon keskellä: torjuu ja vastaa vatsatöytäisyllä
        if (Time.time - lastHitTime > 0.9f || chainLock) comboHits = 0;
        bool unblockable = chainLock || ExplosionHit || (player != null && (player.Boosted || player.IsDrunk) && !isBoss);   // pärinä ja merimieskänni: heron iskuja ei voi torjua (pomot torjuvat silti)
        if (!unblockable && bellyCounterChance > 0f && Has(bellySprites) && bellySprites.Length >= 8 && state == State.Hurt && !knockdown
            && comboHits >= bellyCounterAfterHits && Random.value < bellyCounterChance)
        {
            comboHits = 0;
            JustBlocked = true;
            shakeUntil = HitFx.ShakeUntil(false);
            StartBelly(true);
            return true;
        }
        // purkaus: kun osumia tulee paljon (5 alle 2,2 s välein), vatsatöytäisy lennättää pelaajan pois (ei voi torjua); toistuu muutaman kerran (väli 3,5 s)
        if (bellyCounterChance > 0f && Has(bellySprites) && bellySprites.Length >= 8 && !knockdown && state != State.Belly
            && (state == State.Hurt || state == State.Chase || state == State.Idle || state == State.Recover || state == State.Block || state == State.Windup || state == State.Punch))
        {
            if (Time.time - bellyPressureAt > 2.2f) bellyPressure = 0;
            bellyPressureAt = Time.time; bellyPressure++;
            bool pinned = SelfCornered() || NearEdge(2.6f);   // ahdistettu nurkkaan: purkaus paljon aiemmin
            if (bellyPressure >= (chainLock ? (pinned ? 6 : 9) : (pinned ? 3 : 5)) && Time.time >= (pinned ? bellyBurstCd - 1f : bellyBurstCd))   // kymmenen iskun ketjussa vasta lähes lopussa
            {
                bellyPressure = 0; bellyBurstCd = Time.time + 3.5f; comboHits = 0; tackleAfterBelly = Has(altAttackSprites);
                breakoutUntil = Time.time + BellyTotalTime;   // purkaustöytäisy läpäisee suojat ja lennättää heron kauas (CornerBurstOn)
                Debug.Log("[Purkaus] " + displayName + ": vatsatöytäisy + taklaus" + (tackleAfterBelly ? "" : " (ei taklauskuvia)"));
                JustBlocked = true;
                shakeUntil = HitFx.ShakeUntil(false);
                StartBelly(true);
                return true;
            }
        }
        // suojaus vatsatöytäisyllä: edestä tuleva isku uppoaa mahaan ja töytäisy vastaa heti
        if (!unblockable && bellyBlockChance > 0f && Has(bellySprites) && bellySprites.Length >= 8 && !knockdown && Time.time >= bellyBlockCd
            && (attackerX > transform.position.x) == facingRight
            && (state == State.Chase || state == State.Recover || state == State.Block || (state == State.Idle && awake))
            && Random.value < bellyBlockChance)
        {
            bellyBlockCd = Time.time + 1.4f;
            JustBlocked = true; LastBlockTime = Time.time;
            shakeUntil = HitFx.ShakeUntil(false);
            StartBelly(true);
            return true;
        }
        // torjunta: vain edestä, kun ei olla itse kesken iskun; muutaman torjunnan jälkeen suoja murtuu
        bool facingAttacker = (attackerX > transform.position.x) == facingRight;
        bool guardState = state == State.Chase || state == State.Recover || state == State.Block || (state == State.Idle && awake)
                          || (guardWhenHurt && state == State.Hurt && stateTime > 0.12f);   // välipomo saa suojan ylös kesken pelaajan kombon
        if (!unblockable && blockChance > 0f && facingAttacker && guardState && blocksInRow < maxBlocksInRow
            && (state == State.Block || Random.value < blockChance))
        {
            blocksInRow++;
            LastBlockTime = Time.time;
            JustBlocked = true;
            knockVel = new Vector2(attackerX < transform.position.x ? 1.6f : -1.6f, 0f);
            shakeUntil = HitFx.ShakeUntil(false);
            Enter(State.Block);
            return true;
        }
        JustBlocked = false;
        blocksInRow = 0;

        awake = true;
        if (Time.time - hitPressureAt > 3f) hitPressure = 0;
        hitPressure++; hitPressureAt = Time.time;
        // Metsuri: jos häntä hakataan (nurkkaan, seinää vasten) neljä kertaa eikä hän ole ehtinyt itse tehdä mitään, hän purkautuu varmasti vatsatöytäisyllä ja taklauksella
        if (displayName == "Metsuri" && hitPressure >= 4 && !chainLock && !knockdown && Time.time >= metsuriBurstCd && health > damage && Has(bellySprites) && bellySprites.Length >= 8
            && (state == State.Hurt || state == State.Chase || state == State.Idle || state == State.Recover || state == State.Block || state == State.Windup))
        {
            hitPressure = 0; metsuriBurstCd = Time.time + 3f; comboHits = 0;
            health = Mathf.Max(1, health - Dmg(damage)); LastHit = this; LastHitTime = Time.time;
            tackleAfterBelly = Has(altAttackSprites);
            breakoutUntil = Time.time + BellyTotalTime;   // töytäisy läpäisee heron suojat ja lennättää kauas
            JustBlocked = true; flashTimer = 0.1f; shakeUntil = HitFx.ShakeUntil(false); PlayHurtSound();
            Debug.Log("[Purkaus] Metsuri: pakkopurkaus (hakattu " + 4 + " osumaa ilman omaa liikettä)");
            StartBelly(true);
            return true;
        }
        comboHits++; lastHitTime = Time.time;
        if ((player != null && player.InPunchChain && !breaksCombos) || chainLock) comboHits = 0;   // hero on kombossa: vastaisku koskee vain irrallisia, ajoitettuja lyöntejä
        health = Mathf.Max(0, health - Dmg(damage));
        if (sparring && health <= 0) { knockdown = true; sparKO = true; health = 1; if (sparBelt) Clues.WinBelt(); }
        else if (undying && health <= 0) { knockdown = true; undyingFallen = true; health = 1; }   // uusiutuva pomo: ei kuole, kaatuu ja aivo ajaa pakoon   // sparraus: nollasta kaatuu kanveesiin (ei kuole) ja jää makaamaan, kunnes hero lähtee kehästä
        LastHit = this; LastHitTime = Time.time;
        bool fromLeft = attackerX < transform.position.x;
        facingRight = !fromLeft;   // käänny lyöjään päin
        flashTimer = 0.1f;
        shakeUntil = HitFx.ShakeUntil(knockdown || health <= 0);   // tärisee osumapysäytyksen ajan
        PlayHurtSound();
        if (health <= 0 && Has(burstSprites) && !undying && !sparring)
        {   // räjähtää kappaleiksi heti osuman jälkeen
            knockVel = Vector2.zero; moving = false;
            burstOffset = 0; Enter(State.Dead); PlayBurstSound();
            BoneBurst.Spawn(transform.position, Mathf.Max(0.1f, visualScale), Mathf.RoundToInt(-transform.position.y * 100f) + 10, fromLeft ? 1f : -1f);
            bool rareB = LaundryQuest.RollBigMoney(stackChance); Pickup.DropFromEnemy(transform.position, isBoss, displayName); Pickup.SpawnMoney(transform.position, rareB ? stackValue : noteValue, rareB); if (isBoss) Clues.BossDown(displayName);
            return true;
        }
        if (isBoss && health > 0 && (!chainLock || displayName == "Warden") && BossBreakout(knockdown, chainLock)) return true;   // Warden purkautuu myös kymmenen iskun ketjun aikana (muuten ketju esti purkauksen lähes aina)   // pomo pääsee irti, kun sitä hakataan nurkassa

        if (knockdown || health <= 0)
        {
            knockVel = new Vector2(fromLeft ? 4.5f : -4.5f, 0f) * (player != null ? Clues.LaunchMul : 1f) * (ChainSoft ? 0.2f : 1f);   // kombossa vihu ei ehdi lentää kauas
            verticalVel = ChainSoft ? Mathf.Min(ChainUp, Mathf.Sqrt(2f * 11f * Mathf.Max(0f, ChainMaxHeight - height))) : 7f;   // nousu rajattu: ei kasaudu iskuista ruudun yläpuolelle
            chainHover = ChainSoft;
            height = Mathf.Max(height, 0.05f);
            Enter(State.Airborne);
            if (player != null && !thrownByEnemy && !EnemyStrike && player.DrunkLaunch(out float dlx, out float dlu)) Launch((fromLeft ? 1f : -1f) * dlx, dlu);   // merimieskänni: kaikki heron kaatavat iskut lennättävät kauas
        }
        else if (NoExternalBrain && !unblockable && comboHits >= counterAfterHits && comboSeq == null && !counterActive && !isHeld() && !(player != null && player.InPunchChain && !breaksCombos) && (state == State.Hurt || state == State.Chase || state == State.Idle || state == State.Recover || state == State.Block)
                 && !(PieWar.Active || pieOnly))
        {
            // yleinen vastaisku: tasainen hakkaaminen ei kelpaa, kahden osuman jälkeen vihu lyö takaisin (iskun ajan panssari)
            comboHits = 0;
            knockVel = Vector2.zero;
            moving = false; attackRolled = false;
            usingAlt = false; usingCap = false; usingCapCross = false; usingPunch3 = false; usingUppercut = false; usingPunch2 = false;
            comboSeq = null;
            Enter(State.Windup);
            counterActive = true;
        }
        else
        {
            knockVel = new Vector2(fromLeft ? 3.2f : -3.2f, 0f) * (ChainSoft ? 0.25f : 1f);   // tuntuva työntö osumasta (kombossa vain vähän: vihu pysyy ulottuvilla)
            Enter(State.Hurt);
        }
        return true;
    }

    // ---------------- Pomon nurkkapurkaus ----------------
    // Kun pomo ajetaan nurkkaan (lähellä alueen tai ruudun reunaa, hero lähellä) ja siihen kertyy osumia, se purkautuu keskeyttämättömällä erikoisliikkeellä:
    // sen iskut lennättävät heron kauas toiseen laitaan (PlayerController: CornerBurstOn), vahinko vähäistä. Purkaus arvotaan vain osalla kerroista
    // (65 %) ja kymmenen iskun kombo (chainLock) menee silti läpi, joten pomoa voi voittaa. Liike: Metsuri vasara, Horhe potku + koukku,
    // Kapteeni kierrepotku, Romuukko erikoisisku, Deacon vimmattu sarja (aivo), Gustav kirves + takapotku (aivo).
    float bossPressure, bossPressureAt = -9f, breakoutUntil, breakoutCd;
    public bool CornerBurstOn => Time.time < breakoutUntil;
    /// Purkauksen sinkoutus: Warden lennättää heron selvästi kauemmas kuin muut pomot.
    public float BurstLaunchSpeed => displayName == "Warden" ? 15.5f : 9.5f;
    public float BurstLaunchUp => displayName == "Warden" ? 7.5f : 6.5f;
    public bool IsBellying => state == State.Belly;
    /// Vihun keskeytysisku (vastaisku / vatsatöytäisy / purkaus): menee heron ketjupanssarin läpi, muuten jaksotettu lyöntisarja estäisi sen ikuisesti.
    public bool InterruptStrike => counterActive || IsBellying || CornerBurstOn;

    /// Aivo käynnistää purkauksen itse (ei nurkassa): iskut lennättävät heron sivuun dur sekunnin ajan.
    public void BeginBurstWindow(float dur)
    {
        breakoutUntil = Time.time + dur; breakoutCd = Time.time + 9f; bossPressure = 0f;
        knockVel = Vector2.zero; moving = false; flashTimer = 0.3f;
        if (CameraFollow.Instance != null) CameraFollow.Shake(0.3f, 0.25f);
    }

    public bool AtEdge(float range) => NearEdge(range);

    bool NearEdge(float range)
    {
        float mx = transform.position.x, lo = float.NegativeInfinity, hi = float.PositiveInfinity;
        var cam = Camera.main;
        if (cam != null) { float half = Mathf.Max(0.1f, cam.orthographicSize * cam.aspect - 0.9f); lo = cam.transform.position.x - half; hi = cam.transform.position.x + half; }
        var area = Area.Current;
        if (area != null)
        {
            if (area.walkMinX != 0f) lo = Mathf.Max(lo, area.walkMinX + 0.25f);
            if (area.walkMaxX != 0f) hi = Mathf.Min(hi, area.walkMaxX - 0.25f);
        }
        if (!(lo < hi) || float.IsInfinity(lo)) return false;
        return mx <= lo + range || mx >= hi - range;
    }

    bool BurstOk(char c)
    {
        switch (c)
        {
            case 'K': return Has(punch3Sprites);
            case 'P': return Has(altAttackSprites);
            case 'U': return Has(uppercutSprites);
            case 'S': return Has(punch2Sprites);
            case 'D': return Has(doubleKickSprites);
        }
        return false;
    }

    /// Nurkkapurkauksen hyökkäysjono (kombon merkit kuten SetAttack): käytetään pomon omia, jo olemassa olevia iskuja.
    string BurstSeq()
    {
        if (displayName == "Horhe")
        {
            string s = (BurstOk('D') ? "D" : "") + (BurstOk('U') ? "U" : "");   // potku ja koukku
            if (s.Length > 0) return s;
        }
        if (displayName == "Warden" && BurstOk('K') && altVariants != null && altVariants.Length > 2) return "K2";   // haymaker + uppercut-hyppy (ei katkea)
        string pref = displayName == "Metsuri" ? "KPUD" : displayName == "Kapteeni" ? "KDPU" : displayName == "Romuukko" ? "PUKD" : "KPUDS";
        foreach (char c in pref) if (BurstOk(c)) return c.ToString();
        return "P";
    }

    bool BossBreakout(bool knockdown, bool inChain = false)
    {
        if (knockdown) { bossPressure = 0f; return false; }   // kaatuminen purkaa paineen
        if (Time.time - bossPressureAt > 1.8f) bossPressure = 0f;
        bossPressureAt = Time.time; bossPressure++;
        bool wd = displayName == "Warden";   // Warden purkautuu herkemmin ja useammin (ei vastustanut ketään liian helposti)
        bool sewer = brain is RatBoss || brain is PierreBoss;   // viemärin pomot purkautuvat herkemmin ja useammin (hakkaaminen jaksottamalla ei saa onnistua)
        if (Time.time < breakoutCd) return false;
        bool edge = NearEdge(Players.Count > 1 ? 3.6f : 2.6f);   // kaksinpelissä reunavyöhyke leveämpi
        // reunassa riittää muutama isku; keskelläkin kentällä pomo purkautuu, jos sitä hakataan pitkään (ei vain nurkassa): pomoa ei voi hakata loputtomiin paikoillaan
        if (bossPressure < (wd ? (inChain ? 7 : edge ? 3 : 5) : (edge ? (Players.Count > 1 ? 3 : sewer ? 3 : 4) : (Players.Count > 1 ? 7 : sewer ? 5 : 8)))) return false;
        bossPressure = 0f;
        if (Random.value > (wd ? 0.95f : Players.Count > 1 ? 0.9f : sewer ? 0.9f : 0.65f)) { breakoutCd = Time.time + 2.5f; return false; }   // välillä isku/kombo menee läpi ilman purkausta
        PlayerController target = null; float best = 4.5f;
        foreach (var pl in Players.All)
        {
            if (pl == null || Mathf.Abs(pl.transform.position.y - transform.position.y) > 2.4f) continue;
            float d = Mathf.Abs(pl.transform.position.x - transform.position.x);
            if (d < best) { best = d; target = pl; }
        }
        if (target == null) return false;
        breakoutCd = Time.time + (wd ? 5f : sewer ? 5.5f : 9f);
        facingRight = target.transform.position.x > transform.position.x;
        knockVel = Vector2.zero; moving = false; attackRolled = false;
        flashTimer = 0.3f;
        float dur = 2.8f;
        var cb = brain as ICornerBurstBrain;
        bool brainBurst = false;
        if (cb != null && brain.enabled)
        {
            cb.CornerBurst();
            brainBurst = !(brain is IPartialBrain pb) || pb.Active;   // osittainen aivo ei aina aloita liikettä (ei sopivaa): silloin tavallinen purkaus
            if (brainBurst) dur = 3.4f;
        }
        if (!brainBurst && displayName == "Horhe" && HasKickCombo)
        {   // Horhen purkaus: potkukombo (potku + kaatava takapotku), ei mitään perään (käyttäjä 10.12.)
            usingCap = usingCapCross = usingAlt = usingPunch2 = usingPunch3 = usingUppercut = usingDoubleKick = false; comboSeq = null;
            Enter(State.KickCombo);
            dur = ThrowPose.Total(KickTimes) / Mathf.Max(0.1f, kickComboSpeed) + 0.4f;
            kickBurst = true;
            brainBurst = true;
        }
        if (!brainBurst)
        {
            string seq = BurstSeq();
            usingCap = usingCapCross = usingAlt = usingPunch2 = usingPunch3 = usingUppercut = usingDoubleKick = false;
            comboSeq = seq.Length > 1 ? seq : null; comboPos = 0;
            SetAttack(seq[0]);
            dur = 2.2f + 0.9f * seq.Length;
            Enter(State.Windup);
        }
        if (!(brain is ISelfTimedBurst)) breakoutUntil = Time.time + dur;   // oma-ajoitteinen aivo avaa ikkunan itse (BeginBurstWindow)
        if (CameraFollow.Instance != null) CameraFollow.Shake(0.3f, 0.25f);
        return true;
    }

    // ---------------- Pomon apurit kaksinpelissä (20 % energiaa) ----------------
    static readonly string[] HelperTypes = { "Kovis", "Rosvo", "Rusty", "Prätkäjätkä", "Jakuza", "Tanya" };
    static readonly System.Collections.Generic.Dictionary<string, GameObject> helperTemplates = new System.Collections.Generic.Dictionary<string, GameObject>();
    bool coopHelpCalled;

    /// Piilotettu alkuperäinen apuvihu (kuten portsari): kuolleet vihut tuhotaan, joten kopioitavaa ei muuten välttämättä löytyisi.
    /// Aavikon motoristit ovat scenessä ilman displayName-nimeä: tunnistetaan olion nimestä (ei junan vaunujen motoristeja).
    static bool IsAavikkoBiker(Enemy x) => x.name.Contains("otoristi") && !x.name.Contains("vaunu") && !x.name.Contains(" apu") && !x.name.Contains("(malli)");

    void CacheHelperTemplate()
    {
        if (name.Contains("(malli)") || name.Contains(" apu")) return;
        foreach (var t in HelperTypes)
        {
            if (displayName != t && !(t == "Prätkäjätkä" && IsAavikkoBiker(this))) continue;
            helperTemplates.TryGetValue(t, out var g);
            if (g != null) return;
            g = Instantiate(gameObject, transform.parent);
            g.name = t + " (malli)";
            g.SetActive(false);
            helperTemplates[t] = g;
            return;
        }
    }

    /// Kopio kentän vihusta (pohja välimuistista): käy heron kimppuun, ei pomo. Palauttaa null, jos pohjaa ei ole.
    public static Enemy SpawnHelper(string type, Vector3 pos, string label)
    {
        Enemy tmpl = null;
        if (helperTemplates.TryGetValue(type, out var tg) && tg != null) tmpl = tg.GetComponent<Enemy>();
        if (tmpl == null)
            foreach (var x in FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (x != null && (x.displayName == type || (type == "Prätkäjätkä" && IsAavikkoBiker(x)))) { tmpl = x; if (!x.IsDead) break; }
        if (tmpl == null) return null;
        var go = Instantiate(tmpl.gameObject, pos, Quaternion.identity, tmpl.transform.parent);
        go.name = label;
        var b = go.GetComponent<Enemy>();
        b.fightsEveryone = false; b.huntsBrawlers = false; b.ally = false; b.isBoss = false;
        b.appearAfterOthers = false; b.wanderMinX = b.wanderMaxX = 0f;
        b.helpShout = null; b.heroDownLaugh = null;
        go.SetActive(true);
        b.WakeUp();
        return b;
    }

    void CallCoopHelpers()
    {
        string type = displayName == "Metsuri" ? "Kovis" : displayName == "Kapteeni" ? "Rosvo" : displayName == "Romuukko" ? "Rusty"
                    : displayName == "Deacon" ? "Prätkäjätkä" : displayName == "Gustav" ? "Jakuza" : null;
        if (type == null) return;
        Enemy tmpl = null;
        if (helperTemplates.TryGetValue(type, out var tg) && tg != null) tmpl = tg.GetComponent<Enemy>();
        if (tmpl == null)
            foreach (var x in FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (x != null && x != this && (x.displayName == type || (type == "Prätkäjätkä" && IsAavikkoBiker(x)))) { tmpl = x; if (!x.IsDead) break; }
        if (tmpl == null) return;
        var cam = Camera.main;
        float half = cam != null ? cam.orthographicSize * cam.aspect : 9f;
        float cx = cam != null ? cam.transform.position.x : transform.position.x;
        for (int i = 0; i < 2; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;   // yksi kummaltakin reunalta
            var p = new Vector3(cx + side * (half - 0.6f), transform.position.y + (i % 2 == 0 ? 0.4f : -0.4f), 0f);
            var go = Instantiate(tmpl.gameObject, p, Quaternion.identity, transform.parent);
            go.name = type + " (" + displayName + " apu " + (i + 1) + ")";
            var b = go.GetComponent<Enemy>();
            b.fightsEveryone = false; b.huntsBrawlers = false; b.ally = false; b.isBoss = false;
            b.appearAfterOthers = false; b.wanderMinX = b.wanderMaxX = 0f;
            b.helpShout = null; b.heroDownLaugh = null;
            go.SetActive(true);
            b.WakeUp();
        }
    }

    [Header("Uusiutuva pomo (Gustav)")]
    [Tooltip("Nollaan lyötynä ei kuole: kaatuu, nousee ja aivo ajaa pakoon (UndyingFallen).")]
    public bool undying;
    bool undyingFallen;
    /// Energia loppui (viimeinen kaatuminen): aivo lukee tämän ja kuittaa ClearUndyingFallen.
    public bool UndyingFallen => undyingFallen;
    public void ClearUndyingFallen() { undyingFallen = false; }
    /// Uusi kohtaaminen: energia täyteen (maxHealth voi vaihtua kohtaamisittain).
    public void Renew(int newMax) { maxHealth = newMax; health = newMax; undyingFallen = false; }

    [Header("Sparraus ja toinen kaatumistapa (Marcus)")]
    [Tooltip("Sparraus: nollaan lyöty kaatuu mutta ei kuole (energia täyttyy takaisin).")]
    public bool sparring;
    [Tooltip("Sparrauksen KO antaa mestaruusvyön (salin Marcus). Areenan ottelussa pois.")]
    public bool sparBelt = true;
    [Tooltip("Nyrkkeilijäaivojen vastustaja toinen vihu (näytösottelu); tyhjä = hero.")]
    public Enemy duelFoe;
    [Tooltip("Pysyy omalla kerroksellaan (SiteLevels): ei lähde tikkaille heron perään.")]
    public bool stayOnLevel;
    [Tooltip("Ei putoa kerroksen reunan yli heitettynä/lyötynä (pysähtyy reunaan): pomotappelu jää omalle kerrokselle.")]
    public bool noEdgeDrop;
    /// Kaatumassa, maassa tai nousemassa (ei kannata lyödä).
    public bool DownOrRising => state == State.Down || state == State.GetUp || state == State.Airborne || state == State.Dead;
    public float Height => height;
    /// Sparraus: energia loppui, makaa kanveesissa kunnes SparReset.
    public bool SparKO => sparKO;
    bool sparKO;
    /// Hero lähti kehästä: Marcus herää, energia täyteen ja nousee ylös.
    public void SparReset()
    {
        if (!sparKO) return;
        sparKO = false; health = maxHealth;
        if (state == State.Down) Enter(State.GetUp);
    }
    [Tooltip("Vaihtoehtoinen kaatuminen (ilma, makuu, ylösnousu): arvotaan joka kaatumisella tavallisen rinnalla.")]
    public Sprite[] knockdownAltSprites, landAltSprites, getUpAltSprites;
    Sprite[] kdMain, landMain, getUpMain;
    void PickFallVariant()
    {
        if (!Has(knockdownAltSprites) || !Has(getUpAltSprites)) return;
        if (kdMain == null) { kdMain = knockdownSprites; landMain = landSprites; getUpMain = getUpSprites; }
        bool alt = sparKO || Random.value < 0.5f;   // kanveesiin lyöty jää aina käsien nojaan (toinen kaatuminen)
        knockdownSprites = alt ? knockdownAltSprites : kdMain;
        landSprites = alt ? (Has(landAltSprites) ? landAltSprites : null) : landMain;
        getUpSprites = alt ? getUpAltSprites : getUpMain;
    }

    float metsuriBurstCd;
    bool wasInAttackRange;
    int hitPressure; float hitPressureAt;      // osumia ilman omaa iskua (3 s sisällä): kolmannen jälkeen seuraava isku saa panssarin
    bool counterActive;                       // yleinen vastaisku käynnissä (panssari, lyhyt lataus)
    [Tooltip("Montako osumaa (peräkkäin, alle 0.9 s välein) otetaan ennen kuin vihu lyö takaisin, kun ei olla kombossa.")]
    public int counterAfterHits = 2;
    bool isHeld() => state == State.Held || state == State.Ringed || state == State.Clinch;

    // ---------------- Pelaajan vastaheitto ----------------

    bool thrownByPlayer;
    float shakeUntil;       // osuman tärinä (reaaliaikaa)
    bool artThrow;          // heitetään omilla kuvilla (artSet)
    bool flipLanded;        // maassa omilla alastulokuvilla
    bool flightArt;         // niskalenkin lento omilla lentokuvilla (headlockFlightSprites)
    bool slamLanded;        // paiskattu maahan: isku, pomppu ja makuu lentokuvista
    public bool HasFlightArt => FlightSet != null && FlightSet.Length >= 6;
    const float SlamImpactTime = 0.12f, SlamBounceTime = 0.26f;
    static AudioClip slamSound; static bool slamLoaded;
    static AudioClip SlamSound { get { if (!slamLoaded) { slamSound = Resources.Load<AudioClip>("Sfx/paiskaus"); slamLoaded = true; } return slamSound; } }
    int heldPose = -1;      // mikä omista kuvista näytetään otteessa (-1 = osumakuva + kierto)
    const float ArtSpinTime = 0.1f;

    // Käytössä oleva kuvasarja ja sen rakenne (kuperkeikka tai niskalenkki)
    Sprite[] artSet;
    int artSpinPose, artFlightPose, artLandFirst;
    float artSpinTarget, artSpinRate, artLandFrameTime;

    public bool HasFlipArt => flipThrownSprites != null && flipThrownSprites.Length >= 6 + Mathf.Max(1, flipFlightFrames);   // ote 3 + lento + alastulo ≥ 3
    public bool HasHeadlockArt => headlockThrownSprites != null && headlockThrownSprites.Length >= 8;
    /// Onko vastuksella omat kuvat tähän heittoon.
    public bool HasArtFor(bool monkeyFlip) => monkeyFlip ? HasFlipArt : HasHeadlockArt;
    float spinRot;          // kierto (astetta, maailman z), kun pelaaja pitää tai heittää
    float spinCenter;       // kiertopisteen korkeus jaloista (yksikköä)

    /// Pään keskikohta otekuvassa (pose 2) jaloista mitattuna, x kasvojen suuntaan; ilman omia kuvia osumakuvan pää.
    /// Rubyn saksiheitto asettaa vihun niin, että tämä kohta osuu Rubyn jalkojen väliin.
    public Vector2 HeldHeadPoint(bool art)
    {
        Vector2 p = new Vector2(0.1f, 2.75f);
        if (art && HasHeadlockArt)
        {
            string n = headlockThrownSprites[0] != null ? headlockThrownSprites[0].name : "";
            if (n.StartsWith("lippis")) p = new Vector2(1.10f, 2.40f);
            else if (n.StartsWith("punk")) p = new Vector2(1.25f, 2.25f);
            else if (n.StartsWith("rokkari2")) p = new Vector2(0.55f, 1.30f);
            else if (n.StartsWith("rokkari")) p = new Vector2(0.60f, 2.75f);
            else p = new Vector2(0.8f, 2.4f);
        }
        return p * visualScale * knockArtScale;
    }

    /// Voiko pelaaja napata kiinni (vain kesken lyönnin, ei heiton tai kaatuneena).
    public bool CanBeCaught => state == State.Punch;
    /// Kaatavasta iskusta saa kiinni vain haymakerissa (ei esim. taklauksesta).
    /// Kaatavan lyönnin saa napata vastaheitolla (lyönti = käsi; ei potku, taklaus, erikoisliike eikä aivojen ohjaama isku). Kolmas isku on oletuksena potku/erikoisisku: napattavissa vain, jos se on raskas haymaker tai merkitty lyönniksi (punch3IsPunch).
    public bool KnockdownCatchable => !BrainDrives && !usingAlt && !usingCap && !usingCapCross && !usingDoubleKick && !usingUppercut && (usingPunch3 ? (punch3Heavy || punch3IsPunch) : true);
    /// Raskas haymaker: kiinniotto tiukalla ikkunalla (haymakerCatchWindow); muut kaatavat lyönnit tavallisella (catchWindowTime).
    public bool KnockdownHeavy => !BrainDrives && usingPunch3 && punch3Heavy && !usingAlt;

    /// Pelaaja nappaa lyövästä kädestä kiinni.
    public void BeginHeldByPlayer(float playerX, bool monkeyFlip = false, bool knee = false)
    {
        artSet = null;
        kneeMode = knee && HasKneeArt;
        if (monkeyFlip && HasFlipArt)
        {
            // kuperkeikka: nosto (2) kiertyy puolikkaan, lento (3) suorana, alastulo 4–7
            artSet = flipThrownSprites;
            artSpinPose = 2; artFlightPose = 3; artSpinTarget = 180f; artSpinRate = 700f;
            artLandFirst = 3 + Mathf.Max(1, flipFlightFrames); artLandFrameTime = flipLandFrameTime;
            if (flipFlightFrames > 1) artSpinTarget = 0f;   // pyöriminen piirretty kuviin: ei kierretä
        }
        else if (!monkeyFlip && HasHeadlockArt)
        {
            // niskalenkki: ylösalaisin-kuva (5) kiertyy lennon aikana selälleen päin, alastulo 6–7
            artSet = headlockThrownSprites;
            artSpinPose = 5; artFlightPose = -1; artSpinTarget = 45f; artSpinRate = 300f;
            artLandFirst = 6; artLandFrameTime = 0.12f;
        }
        flightArt = !monkeyFlip && HasFlightArt;
        if (kneeMode)
        {
            // polvi päähän: otteen kuvat pelaajan ohjaamina, sitten oma lento ja alastulo
            artSet = kneeHeldSprites;
            artSpinPose = kneeHeldSprites.Length - 1; artFlightPose = -1; artSpinTarget = 0f; artSpinRate = 0f;
            flightArt = true;
        }
        facingRight = playerX > transform.position.x;   // kasvot pelaajaan päin
        knockVel = Vector2.zero;
        spinRot = 0f;
        spinCenter = 1.5f;
        heldPose = -1;
        heldAsIdle = false; heldLying = false;
        Enter(State.Held);
    }

    /// Pelaaja liikuttaa: kehon keskikohta (x, syvyys), korkeus ja kierto keskikohdan ympäri.
    public void SetHeldByPlayer(Vector3 pos, float lift, float rot, int pose = -1)
    {
        if (state != State.Held) return;
        Vector3 p = transform.position;
        float minY = player != null ? player.minDepthY : -4.3f;
        float maxY = player != null ? player.maxDepthY : -0.8f;
        transform.position = new Vector3(pos.x, Mathf.Clamp(pos.y, minY, maxY), p.z);
        height = lift;
        spinRot = rot;
        heldPose = artSet != null ? pose : -1;
    }

    /// Kova potku (pudotuspotku): osuman jälkeen lento kauas, matkalla kaataa muut vihut, alastulossa pöly ja tärähdys.
    public void Launch(float vx, float up)
    {
        if (state != State.Airborne) return;
        if (launchVoice != null && audioSource != null && VoiceGate("launch")) { audioSource.Stop(); audioSource.pitch = 1f; audioSource.PlayOneShotLeveled(launchVoice, launchVoiceVolume, ShoutIsSpeech); }
        if (lightweight) up *= lightLaunchMul;
        knockVel = new Vector2(vx * Clues.LaunchMul, 0f);
        verticalVel = up;
        launched = true;
    }
    bool launched;
    bool creamSlip; float creamSlipUntil;
    public bool CreamSlipping => creamSlip;
    /// Liukastuminen kermaläikässä (CreamPuddle): kävelevä/seisova vihu sätkii hetken liukuen suuntaan dir ja kaatuu selälleen.
    public bool CreamSlip(float dir, float time, float speed)
    {
        if (!BrainIdleOrChase || IsDead || state == State.Airborne || height > 0.05f) return false;
        FacingRight = dir > 0f;
        thrownByPlayer = false; launched = false; thrownByEnemy = false;
        Enter(State.Airborne);
        height = 0.1f; verticalVel = 0f; knockVel = new Vector2(Mathf.Sign(dir) * speed, 0f);
        creamSlip = true; creamSlipUntil = Time.time + time;
        PlayHurtSound();
        return true;
    }
    /// Putoaminen kerroksen reunalta (SiteLevels): jalat alemmalle tasolle, korkeus kasvaa saman verran (kuva pysyy paikallaan), lento jatkuu ja vihu iskeytyy maahan.
    /// Vahinko ei tapa (vähintään 1), jotta kuolema hoituu tavallisesta iskusta.
    public void DropToLevel(float newY, int damage)
    {
        float dh = transform.position.y - newY;
        if (dh <= 0.01f || state == State.Held) return;
        var p = transform.position; p.y = newY; transform.position = p;
        height += dh;
        if (state != State.Airborne) { Enter(State.Airborne); verticalVel = 0f; knockVel *= 0.5f; }
        if (damage > 0 && health > 1) health = Mathf.Max(1, health - Dmg(damage));
    }
    /// Räjähdys osuu myös maassa makaavaan (Down/GetUp): vahinko ja uusi lento (TakeHit ei kelpaa kaatuneeseen).
    public bool BlastFromDown(int damage, float vx, float up)
    {
        if (state != State.Down && state != State.GetUp) return false;
        if (ally && !EnemyStrike) return false;
        awake = true; health -= Dmg(damage); LastHit = this; LastHitTime = Time.time;
        flashTimer = 0.1f; shakeUntil = HitFx.ShakeUntil(false); PlayHurtSound();
        height = Mathf.Max(height, 0.05f);
        Enter(State.Airborne);
        if (lightweight) up *= lightLaunchMul;
        knockVel = new Vector2(vx * Clues.LaunchMul, 0f); verticalVel = up; launched = true;
        return true;
    }
    /// Otteessa näytetään seisova perusasento osumakuvan (pää taakse) sijaan: päät yhteen -liike.
    [System.NonSerialized] public bool heldAsIdle;
    [System.NonSerialized] public bool heldLying;   // toisen vihun heittämänä (ei omia otekuvia): näytetään kaatumiskuva eikä seisoma-asentoa

    [System.NonSerialized] public bool thrownByEnemy;   // toisen vihun heittämä (portsari): ei kameran tärähdystä
    [System.NonSerialized] public Enemy thrownBy;       // heittäjä (Tom): heitetty vihu ei kaada häntä lentoreitillään

    /// Voiko pelaaja tarttua rinnuksista (pystyssä, ei kantamassa mitään eikä jo kiinni).
    public bool CanBeGrabbed => !ally && !HelpShouting && !(brain is TomBrain tomBrain && tomBrain.Invulnerable) && ((brain is LokkiBrain lokF && lokF.finale && !lokF.Fleeing && state != State.Dead && state != State.Down && state != State.GetUp && state != State.Airborne && state != State.Held) || state == State.Idle || state == State.Block || state == State.Chase || state == State.Windup
                                          || state == State.Punch || state == State.Recover || state == State.Hurt);

    /// Otteesta irti tavallisena kaatavana iskuna (Rubyn viimeinen lyönti): kaatuu taaksepäin kuin kaatavasta lyönnistä, ei heittolentoa eikä pyörimistä.
    public void ReleaseKnockdown(int damage, float attackerX)
    {
        if (state != State.Held) return;
        heldAsIdle = false;
        artSet = null; artThrow = false; flightArt = false; thrownByPlayer = false; launched = false;
        spinRot = 0f; heldPose = -1;
        awake = true;
        health = Mathf.Max(0, health - Dmg(GameSettings.ScaleToEnemy(damage, isBoss)));
        LastHit = this; LastHitTime = Time.time;
        bool fromLeft = attackerX < transform.position.x;
        facingRight = !fromLeft;
        flashTimer = 0.1f;
        shakeUntil = HitFx.ShakeUntil(true);
        PlayHurtSound();
        knockVel = new Vector2(fromLeft ? 4.5f : -4.5f, 0f);
        verticalVel = 7f;
        height = Mathf.Max(height, 0.05f);
        Enter(State.Airborne);
    }

    /// Isku pidettynä (Rubyn rinnuksista-lyönnit): vahinko ja välähdys, ei kaadu (pysyy kiinni).
    public void HitWhileHeld(int damage)
    {
        if (state != State.Held) return;
        awake = true;
        health = Mathf.Max(1, health - Dmg(GameSettings.ScaleToEnemy(damage, isBoss)));
        flashTimer = 0.1f;
        LastHit = this; LastHitTime = Time.time;
    }

    /// Pelaaja heittää: lento vaakanopeudella vx, ylös up; vahinko heti, tärähdys maahan osuessa.
    /// Liukuheitto: vihu liukuu lattiaa pitkin (slideDist 1 = kapteenin liuku), kaataa muut ja rikkoo pöydät tieltään.
    public void ReleaseThrow(float vx, float up, int damage, bool slide, float slideDist = 1f)
    {
        if (state != State.Held) return;
        slideLand = slide; slideScaleE = Mathf.Sqrt(Mathf.Max(0.05f, slideDist));
        ReleaseThrow(vx, up, damage);
    }

    // Pelaajan kova heitto: lennossa kiihtyvä vauhti, maahan osuessa tömähdys ja liuku selällään (kaataa tiellä olevat).
    float hardAccel, hardMaxVx, hardSlideSpeed, hardSlideDecel;
    bool hardSlide;
    /// Kutsu heti ReleaseThrow'n jälkeen: vihu kiihtyy lennossa (accel, enintään maxVx) ja liukuu maahan osuttuaan (slideSpeed, hidastuu decel).
    public void HardThrow(float accel, float maxVx, float slideSpeed, float slideDecel, float burst = 0f)
    {
        if (state != State.Airborne) return;
        if (burst > 0f && Mathf.Abs(knockVel.x) > 0.01f)   // irtoamishetken singahdus: lähtee heti kovaa
            knockVel.x = Mathf.Sign(knockVel.x) * Mathf.Max(Mathf.Abs(knockVel.x), burst * Clues.LaunchMul);
        hardAccel = Mathf.Max(0f, accel); hardMaxVx = Mathf.Max(Mathf.Abs(knockVel.x), maxVx * Clues.LaunchMul);
        hardSlideSpeed = slideSpeed; hardSlideDecel = Mathf.Max(1f, slideDecel);
    }
    void HardLanding()
    {
        float sx = Mathf.Abs(knockVel.x) > 0.1f ? Mathf.Sign(knockVel.x) : 0f;
        knockVel = new Vector2(sx * Mathf.Min(Mathf.Abs(knockVel.x) * 0.65f, hardSlideSpeed), 0f);
        hardAccel = 0f;
        if (sx != 0f) { slideLand = true; softSlide = false; hardSlide = true; }
        if (!thrownByEnemy && CameraFollow.Instance != null) CameraFollow.Shake(0.2f, 0.25f);
        DustPuff.Spawn(transform.position, Mathf.RoundToInt(-transform.position.y * 100f) + 2, 1.5f);
    }
    /// Kombon heitto: lyönnistä horjuva vihu (ei aivojen ohjaama) voidaan napata niskalenkkiin.
    public bool ComboGrabbable => state == State.Hurt && health > 0 && !BrainDrives && isActiveAndEnabled;

    void SlideSmash()
    {
        Vector3 me = transform.position;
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
            if (Mathf.Abs(q.x - me.x) < 1.1f && Mathf.Abs(q.y - me.y) < 0.6f) ch.Knock(me.x - Mathf.Sign(knockVel.x), false);
        }
    }

    public void ReleaseThrow(float vx, float up, int damage)
    {
        if (state != State.Held) return;
        hardAccel = 0f; hardSlide = false;
        awake = true;
        health = Mathf.Max(0, health - Dmg(damage));
        LastHit = this; LastHitTime = Time.time;
        knockVel = new Vector2(vx * Clues.LaunchMul, 0f);
        verticalVel = up;
        height = Mathf.Max(height, 0.05f);
        thrownByPlayer = true;
        artThrow = heldPose >= 0;
        Enter(State.Airborne);
    }

    /// Ilmassa näytettävien kaatumiskuvien enimmäismäärä: luurangolla vain pystymmät kuvat (ei makuuasentoa kesken lennon).
    /// Painovoima vihulle: aluksen painottomuudessa vihu ei kellu pitkään (alaraja 0,7), muualla alueen kerroin.
    static float ShipGravity() { var a = Area.Current; if (a == null) return 1f; return a.useCeiling ? Mathf.Max(a.gravityScale, 0.7f) : a.gravityScale; }
    bool LiesInAir => displayName == "Kuurobotti" && knockdownSprites != null && knockdownSprites.Length >= 8;
    Sprite FallingAirFrame()
    {
        if (stateTime < 0.12f && Has(hurtSprites)) return hurtSprites[0];   // lähtö osumakuvalla
        // kuvat etenevät lennon etenemän mukaan (kuun heikossa painovoimassa lento on pitkä): litteä makuukuva vain maassa
        float g = 30f * (Area.Current != null ? Area.Current.gravityScale : 1f);
        float remaining = (verticalVel + Mathf.Sqrt(Mathf.Max(0f, verticalVel * verticalVel + 2f * g * Mathf.Max(0f, height)))) / g;
        float progress = Mathf.Clamp01(stateTime / Mathf.Max(0.05f, stateTime + remaining));
        int last = knockdownSprites.Length - 4;   // ilmassa ei koskaan litteää makuukuvaa (kolme viimeistä kuvaa = maassa makaava asento)
        return knockdownSprites[Mathf.Clamp(Mathf.RoundToInt(progress * last), 0, last)];
    }
    // ilmassa ei näytetä maassa makaavaa asentoa: kuvien määrä ilmassa (mitattu kaatumisarkeista, litteät kuvat jäävät maahan)
    [Tooltip("Ilmalennon silmukka (kaatumiskuvien indeksit): ensin kuvat 0..ensimmäinen-1 kerran, sitten nämä kuvat toistuvat kunnes vihu laskeutuu. Ei makuuasentoa ilmassa (sääntö).")]
    public int[] airLoopFrames;
    Sprite AirLoopFrame()
    {
        float ft = Mathf.Max(0.02f, airFrameTime / AirAnimScale);
        int idx = (int)(stateTime / ft), first = airLoopFrames[0], n = knockdownSprites.Length;
        if (idx < first) return knockdownSprites[Mathf.Clamp(idx, 0, n - 1)];
        return knockdownSprites[Mathf.Clamp(airLoopFrames[(idx - first) % airLoopFrames.Length], 0, n - 1)];
    }
    int AirFrameCap => displayName == "Luurankosoturi" ? 4 : displayName == "Koe-olento" ? 6 : displayName == "Mongolisoturi" || displayName == "Vartija" || displayName == "Rex" ? 12 : displayName == "Mainari" ? 13 : displayName == "Timppa" ? 7 : displayName == "Taikuri" ? 15 : 999;   // Taikuri: kaatumiskuvat 11-25 ilmassa (kuva 26 alkaen selällään = makuuta)
    int lastAttackSound = -1;
    float punch3WindupNow = 0.9f;

    AudioClip PlayClipFrom(AudioClip[] clips, float volume)
    {
        if (clips == null || clips.Length == 0 || audioSource == null) return null;
        var c = clips[Random.Range(0, clips.Length)];
        if (c == null) return null;
        audioSource.pitch = 1f;   // ei sävelkorkeuden vaihtelua: pituus pysyy (veto ajoitetaan äänen mukaan)
        if (VoiceLane && c.name.StartsWith("horhe_")) { Voice(c, volume, 1, false); return c; }   // Horhen vasarahuuto on ääntä: puhekanavaan (ei puheen päälle)
        audioSource.PlayOneShotLeveled(c, volume);
        return c;
    }

    // Samanaikaiset samat äänet (kolme samaa hahmoa saa osuman yhtä aikaa) summautuisivat vaiheistushäiriöksi: sama hahmo + äänilaji soi vain kerran lyhyessä ikkunassa.
    static readonly System.Collections.Generic.Dictionary<string, float> voiceGate = new System.Collections.Generic.Dictionary<string, float>();
    bool VoiceGate(string kind, float window = 0.15f)
    {
        string key = (string.IsNullOrEmpty(displayName) ? gameObject.name : displayName) + "|" + kind;
        float now = Time.unscaledTime;
        if (voiceGate.TryGetValue(key, out float last) && now >= last && now - last < window) return false;
        voiceGate[key] = now;
        return true;
    }

    // yleiset iskuäänet (Resources/Sfx/Hit/voice_*), niille joilta omat puuttuvat; sävelkorkeus vaihtelee reilusti
    bool genericVoice, genericBig;
    static readonly string[] NoGenericVoice = { "Tanya", "Betty", "Amatsoni", "Rokkimimmi", "Pierre", "Deacon", "Horhe", "Puliukko", "Tom", "Gustav", "Pomo", "Don Kurinai" };

    void ApplyGenericVoice()
    {
        if (displayName == "Punkkari" && attackSounds != null && attackSounds.Length > 0) { attackSoundChance = Mathf.Max(attackSoundChance, 0.85f); attackVolume = Mathf.Max(attackVolume, 0.85f); }   // punkkarin omat iskuäänet kuuluivat liian harvoin
        if (attackSounds != null && attackSounds.Length > 0) return;
        if (slapSounds != null && slapSounds.Length > 0) return;
        string n = string.IsNullOrEmpty(displayName) ? gameObject.name : displayName;
        foreach (var x in NoGenericVoice) if (n.Contains(x)) return;
        genericBig = IsHeavyweight(this) || n.Contains("Rekkamies") || n.Contains("Prätkä");
        var a = Resources.Load<AudioClip>(genericBig ? "Sfx/Hit/voice_big_a" : "Sfx/Hit/voice_small_a");
        var b = Resources.Load<AudioClip>(genericBig ? "Sfx/Hit/voice_big_b" : "Sfx/Hit/voice_small_b");
        var l = new System.Collections.Generic.List<AudioClip>();
        if (a != null) l.Add(a);
        if (b != null) l.Add(b);
        if (l.Count == 0) return;
        attackSounds = l.ToArray(); genericVoice = true;
        attackSoundChance = Mathf.Max(attackSoundChance, 0.55f);
        attackVolume = Mathf.Min(attackVolume, 0.85f);
    }

    void PlayAttackSound()
    {
        if (attackSounds == null || attackSounds.Length == 0 || audioSource == null || !VoiceGate("attack")) return;
        int i = Random.Range(0, attackSounds.Length);
        if (attackSounds.Length > 1 && i == lastAttackSound) i = (i + 1) % attackSounds.Length;
        lastAttackSound = i;
        if (attackSounds[i] == null) return;
        if (genericVoice) { HitFx.PlayPitched(attackSounds[i], attackVolume, genericBig ? Random.Range(0.88f, 1.0f) : Random.Range(0.95f, 1.12f)); return; }
        audioSource.pitch = Random.Range(0.95f, 1.05f);
        audioSource.PlayOneShotLeveled(attackSounds[i], attackVolume);
    }

    void PlayHurtSound()
    {
        if (hurtSounds == null || hurtSounds.Length == 0 || audioSource == null || !VoiceGate("hurt")) return;
        int i = alternateHurt ? (lastSound + 1) % hurtSounds.Length : Random.Range(0, hurtSounds.Length);
        if (!alternateHurt && hurtSounds.Length > 1 && i == lastSound) i = (i + 1) % hurtSounds.Length;
        lastSound = i;
        if (hurtSounds[i] == null) return;
        audioSource.pitch = Random.Range(0.95f, 1.05f);
        Voice(hurtSounds[i], hurtVolume, 0, false);
    }

    // ---- Puhekanava (Horhe, 10.12.2026): puhe, nauru, avunhuuto, kipu-, kaatumis- ja nousuäänet soivat omasta lähteestä yksi kerrallaan ----
    // Ennen kaikki soivat samasta (0,55:een vaimennetusta) lähteestä päällekkäin: puheesta ei saanut selvää, avunhuuto hukkui portsarien puheisiin.
    // Tärkeys: 0 kipu/kaatuminen/nousu, 1 nauru, 2 repliikki, 3 avunhuuto. Tärkeämpi keskeyttää, yhtä tärkeä tai vähäisempi jää soittamatta.
    AudioSource voiceSource; float voiceUntil; int voicePrio;
    static float bossLineUntil; static Enemy bossLineBy;
    bool VoiceLane => displayName == "Horhe";
    bool Voice(AudioClip clip, float vol, int prio, bool speech)
    {
        if (clip == null || audioSource == null) return false;
        if (!VoiceLane) { audioSource.PlayOneShotLeveled(clip, vol, speech); return true; }
        if (voiceSource == null)
        {
            voiceSource = gameObject.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false; voiceSource.spatialBlend = 0f; voiceSource.volume = 1f;
            voiceSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
        }
        if (Time.time < voiceUntil)
        {
            if (prio <= voicePrio) return false;
            voiceSource.Stop();
        }
        voiceSource.pitch = prio == 0 ? audioSource.pitch : 1f;
        voiceSource.PlayOneShotLeveled(clip, vol, speech || prio >= 1);
        voiceUntil = Time.time + clip.length; voicePrio = prio;
        if (prio >= 2) { bossLineUntil = voiceUntil + 0.3f; bossLineBy = this; NoteSpeech(this, clip.length); if (speech) talkUntil = Mathf.Max(talkUntil, voiceUntil); }
        return true;
    }

    // ---------------- Liike ja maa ----------------

    static void SortAnimationFrames(Sprite[] sprites)
    {
        if (sprites == null) return;
        foreach (var sprite in sprites)
        {
            if (sprite == null) continue;
            // Tanyan sarjat on koottu sivu- ja ruutujarjestykseen editorissa.
            // Pelkka viimeinen numero sekoittaisi sivujen 0..19-ruudut keskenaan.
            if (sprite.name.StartsWith("tanya_")) return;
            break;
        }
        // Eri sheeteistä koottu sarja (esim. osuma + kaatuminen + maahan) on jo oikeassa järjestyksessä: numerojärjestys sekoittaisi sen (lennon sätkiminen)
        string prefix = null;
        foreach (var sprite in sprites)
        {
            if (sprite == null) continue;
            int u = sprite.name.LastIndexOf('_'); string p = u >= 0 ? sprite.name.Substring(0, u) : sprite.name;
            if (prefix == null) prefix = p; else if (p != prefix) return;
        }
        PlayerController.SortByFrameNumber(sprites);
    }

    static bool HasLocomotion(Sprite[] sprites)
    {
        if (sprites == null) return false;
        Sprite first = null;
        foreach (var sprite in sprites)
        {
            if (sprite == null) continue;
            if (first == null) first = sprite;
            else if (sprite != first) return true;
        }
        return false;
    }

    float LocomotionMultiplier(bool wantsRun)
    {
        running = wantsRun && HasLocomotion(runSprites);
        return running ? Mathf.Max(1f, runSpeedMultiplier) : 1f;
    }

    bool VisibleFighter(Enemy e)
    {
        if (e == null || !e.isActiveAndEnabled || e.IsDead || !e.awake) return false;
        if (Mathf.Abs(e.transform.position.x - transform.position.x) > 30f) return false;
        var cam = Camera.main;
        if (cam == null) return false;
        Vector3 viewport = cam.WorldToViewportPoint(e.transform.position + Vector3.up);
        return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
    }

    bool OtherFighterVisible()
    {
        foreach (var e in All)
            if (e != this && VisibleFighter(e) && !TargetDown(e)) return true;
        return false;
    }

    void LateUpdate()
    {
        if (iceVel == Vector2.zero) return;
        bool idleOrChase = (state == State.Idle || state == State.Chase) && NoExternalBrain;
        var ar = Area.Current;
        if (!idleOrChase || ar == null || !ar.slippery) { iceVel = Vector2.zero; return; }
        if (iceFrame != Time.frameCount)
        {
            if (iceVel.sqrMagnitude < 0.0004f) { iceVel = Vector2.zero; return; }
            Move(Vector2.zero);   // ei ohjausta tällä ruudulla: liu'utaan eteenpäin
        }
    }

    float xCarry;   // Move: x-askeleen pyöristysjäännös (float-tarkkuus suurilla x-arvoilla)
    bool OnIceNow => (Area.Current != null && Area.Current.slippery) || (CreamPuddle.All.Count > 0 && CreamPuddle.At(transform.position)) || (IcePatch.All.Count > 0 && IcePatch.At(transform.position));   // jää, kermaläikkä tai taikurin jäälaikka
    Vector2 iceVel; int iceFrame = -1;   // liukas pinta (Area.slippery): nykyinen vauhti
    /// Kahlaus (LagoonWading): 1 = normaali, alle 1 = hidastaa liikettä.
    [System.NonSerialized] public float wadeMul = 1f;
    [Tooltip("Räjähdyskuolema (esim. luurankosoturi): tappavan osuman jälkeen sarja toistetaan heti (ensimmäinen kuva = osumapose), viimeinen kuva jää hetkeksi maahan ja katoaa.")]
    public Sprite[] burstSprites; public float burstFrameTime = 0.09f, burstHold = 1.4f; int burstOffset;
    public AudioClip[] burstSounds;
    void PlayBurstSound() { if (burstSounds != null && burstSounds.Length > 0 && audioSource != null) audioSource.PlayOneShotLeveled(burstSounds[Random.Range(0, burstSounds.Length)], burstVolume, true); }
    void Move(Vector2 delta)
    {
        delta *= wadeMul;
        bool locomotion = (state == State.Idle || state == State.Chase) && NoExternalBrain;   // ulkoinen aivo (Deacon) liikkuu vapaasti
        bool skating = skatePass && !boardLost;
        var iceArea = Area.Current;
        if (locomotion && !skating && iceArea != null && iceArea.slippery && Time.deltaTime > 0f)
        {
            // jäällä vauhti kasvaa ja hiipuu hitaasti; pysähdys liukuu (Update jatkaa liukua, kun Movea ei kutsuta)
            iceVel = Vector2.MoveTowards(iceVel, delta / Time.deltaTime, (delta.sqrMagnitude < 1e-8f ? iceArea.GlideNow : iceArea.AccelNow) * Time.deltaTime);
            delta = iceVel * Time.deltaTime; iceFrame = Time.frameCount;
        }
        if (locomotion && !skating)
        {
            bool canWalk = HasLocomotion(walkSprites) || (!awake && HasLocomotion(calmWalkSprites));
            if (!canWalk && !(running && HasLocomotion(runSprites))) { moving = false; return; }
            if (awake && !ally && enemyTarget == null && player != null && !OtherFighterVisible())
            {
                // Yksin pelaajaa vastaan ei peräännytä, haeta tavaraa takaa tai työnnytä poispäin.
                Vector3 toPlayer = player.transform.position - transform.position;
                delta.x = toPlayer.x >= 0f ? Mathf.Clamp(delta.x, 0f, toPlayer.x) : Mathf.Clamp(delta.x, toPlayer.x, 0f);
                delta.y = toPlayer.y >= 0f ? Mathf.Clamp(delta.y, 0f, toPlayer.y) : Mathf.Clamp(delta.y, toPlayer.y, 0f);
                retreatTimer = 0f;
            }
        }
        if (Mathf.Abs(delta.x) > 0.0001f && (state == State.Chase || state == State.Punch)) lastMoveX = Mathf.Sign(delta.x);
        Vector3 p = transform.position;
        float minY = player != null ? player.minDepthY : -4.3f;
        float maxY = player != null ? player.maxDepthY : -0.8f;
        // float-tarkkuus suurilla x-arvoilla (Thaitown x ≈ 109000: tarkkuus 0,0078): hitaan vihun (puliukko, kävely 0,9 yks/s) askel nopealla ruudunpäivityksellä
        // on alle puolen tarkkuusyksikön ja pyöristyisi nollaksi, jolloin vihu liikkuisi vain pystysuunnassa. Pyöristysjäännös siirretään seuraavalle ruudulle.
        double xWanted = (double)p.x + delta.x + xCarry;
        p.x = (float)xWanted;
        xCarry = (float)System.Math.Max(-0.02, System.Math.Min(0.02, xWanted - p.x));
        { float hiY = Area.MaxDepthAt(p.x, maxY); p.y = Mathf.Clamp(p.y + delta.y, Mathf.Min(Area.MinDepthAt(p.x, minY), hiY), hiY); }
        // pelaajan alueella pysytään taustakuvan sisällä (esim. taklaus ei liu'u katolta yli)
        var cf = CameraFollow.Instance; var cam = Camera.main;
        if (cf != null && cam != null)
        {
            float halfW = cam.orthographicSize * cam.aspect - 0.5f;
            float lo = cf.minX - halfW, hi = cf.maxX + halfW;
            if (p.x >= lo - 3f && p.x <= hi + 3f)
            {
                p.x = Mathf.Clamp(p.x, lo, hi);
                // hereillä oleva vihu pysyy ruudulla (kamera voi olla lukittu ennen kuvan reunaa, esim. kadun pää ja katto);
                // ruudun ulkopuolelta saa tulla sisään, mutta ei kauemmas
                if (awake && state != State.Airborne && state != State.Held && state != State.Dead)
                {
                    float cx = cam.transform.position.x, sl = cx - halfW, sr = cx + halfW;
                    float ox = transform.position.x;
                    if (ox >= sl && ox <= sr) p.x = Mathf.Clamp(p.x, sl, sr);
                    else if (ox < sl) p.x = Mathf.Max(p.x, ox);
                    else p.x = Mathf.Min(p.x, ox);
                }
                // alueen omat sivurajat (esim. pokerihuoneen seinät): leveälläkään ruudulla ei kävellä kuvan reunan yli
                var ar = Area.Current;
                if (ar != null && ar.walkMaxX != 0f) p.x = Mathf.Min(p.x, ar.walkMaxX);
                if (ar != null && ar.walkMinX != 0f) p.x = Mathf.Max(p.x, ar.walkMinX);
            }
        }
        // lentävä (heitetty tai lennätetty) vihu ei mene alueen sivurajojen yli, vaikka kameran rajat eivät sitä estäisi
        if (state == State.Airborne)
        {
            var ar2 = Area.Current;
            if (ar2 != null && ar2.walkMaxX != 0f && transform.position.x >= ar2.walkMinX - 8f && transform.position.x <= ar2.walkMaxX + 8f)
            {
                float cx = Mathf.Clamp(p.x, ar2.walkMinX, ar2.walkMaxX);
                if (!Mathf.Approximately(cx, p.x)) { p.x = cx; knockVel.x *= -0.2f; }
            }
        }
        // iso vihu lentää heitosta pöytään: pöytä hajoaa ja vihu menee läpi
        if (state == State.Airborne && height < 2.5f && Mathf.Abs(knockVel.x) > 3f)
        {
            var ob = Obstacle.BreakableAt(p);
            // puhelinkoppi (smashOnly) hajoaa kenen tahansa heitetyn tai lennätetyn osumasta; pöydät vain isoilta
            if (ob != null && (ob.smashOnly || bigBody || IsHeavyweight(this) || displayName == "Rekkamies")) ob.Smash();
        }
        if (height < 1.2f)
        {
            // lentää tai horjahtaa pöytää vasten: pallot kalisevat
            if (state == State.Airborne || state == State.Hurt) { var hitOb = Obstacle.BlockingAt(p); if (hitOb != null) hitOb.Rattle(); }
            p = Obstacle.Resolve(transform.position, p);   // biljardipöytä ym.
        }
        if (state == State.Chase)
        {
            walkDirectionX = p.x - transform.position.x;
            if (((Vector2)(p - transform.position)).sqrMagnitude < 0.000001f)
            { moving = false; running = false; }
        }
        transform.position = p;
    }

    float TargetGround()
    {
        if (player == null || !player.useSidewalk) return 0f;
        return transform.position.y > player.curbDepthY && !SiteLevels.AboveStreet(transform.position) ? player.sidewalkHeight : 0f;
    }

    void UpdateGround(float dt)
    {
        float target = TargetGround();
        if (Mathf.Approximately(target, groundHeight)) return;
        if (state == State.Airborne) { height -= target - groundHeight; groundHeight = target; }
        else groundHeight = Mathf.MoveTowards(groundHeight, target, 6f * dt);
    }

    // ---------------- Grafiikka ----------------

    float StateArtScale()
    {
        switch (state)
        {
            case State.Windup: case State.Punch: case State.Recover: case State.Hurt: case State.Block: case State.Belly: case State.PieHit:
                if (displayName == "Metsuri")
                {
                    if (state == State.Belly) return attackArtScale * 1.05f;
                    if (usingAlt && (state == State.Windup || state == State.Punch || state == State.Recover)) return attackArtScale * 1.07f;   // taklaus 7 % isommaksi (kyyryssä näytti pienemmältä)
                }
                if (displayName == "Rekkamies" && usingUppercut && (state == State.Windup || state == State.Punch || state == State.Recover) && body != null && Has(uppercutSprites) && System.Array.IndexOf(uppercutSprites, body.sprite) >= 0)
                {   // 10.12.: koko alakoukkusarja on piirretty n. 15 % pienemmäksi kuin taisteluasento (saappaat 31 px vs 36 px): kyyryn kuvat 1-2 vielä vähän pienempiä
                    int ui = System.Array.IndexOf(uppercutSprites, body.sprite);
                    return attackArtScale * (ui == 1 || ui == 2 ? 1.19f : 1.15f);
                }
                return attackArtScale;   // Metsurin vanhat vatsatöytäisykuvat ovat n. 5 % pienempiä kuin uudet taistelukuvat (mitattu saappaista)
            case State.Airborne: case State.Down: case State.Dead: case State.GetUp: case State.Held: case State.Yanked:
                return knockArtScale;
            case State.Chase: case State.CarryPie:
                return moving && Has(walkSprites) ? (displayName == "Metsuri" ? walkArtScale * 1.07f : walkArtScale) : 1f;   // Metsuri: juoksukuvat 7 % isommiksi (kyyryssä näytti pienemmältä)
            case State.GrabReach: case State.GrabLift: case State.GrabThrow: case State.BarrelLift: case State.BarrelThrow:
                return throwArtScale;
            default: return 1f;
        }
    }

    void ApplyVisual()
    {
        if (body == null) return;
        float rot = 0f;
        bool brainSprite = BrainDrives && brain.HasSprite;
        body.sprite = brainSprite ? brain.CurrentSprite : CurrentSprite(ref rot);
        // Kiertäessä kävelykuva katsoo liikkeeseen, isku edelleen kohteeseen.
        bool walkFacing = (state == State.Chase || state == State.Idle) && moving && Mathf.Abs(walkDirectionX) > 0.0001f;
        body.flipX = walkFacing ? walkDirectionX < 0f : !facingRight;
        if (brainSprite) body.flipX = !facingRight;
        if (throwArtMirrored && (state == State.GrabReach || state == State.GrabLift || state == State.GrabThrow || state == State.BarrelLift || state == State.BarrelThrow)) body.flipX = !body.flipX;   // kantokävely (CarryWalk) ei peilata: kuvat katsovat jo kulkusuuntaan

        Vector2 pivotFix = Vector2.zero;
        Sprite spr = body.sprite;
        if (spr != null)
        {
            float ppu = spr.pixelsPerUnit;
            pivotFix.x = (spr.pivot.x - spr.rect.width * 0.5f) / ppu;
            pivotFix.y = spr.pivot.y / ppu;
            if (spr.border != Vector4.zero) { pivotFix.x += (spr.border.x - spr.border.z) / ppu; pivotFix.y += spr.border.y / ppu; }   // tiukka atlas (Lätkäfani): leikkauksen siirtymä px (vasen - oikea, ala), jotta kuva piirtyy kuten ruudukkona
            if (body.flipX) pivotFix.x = -pivotFix.x;
        }
        float shake = HitFx.ShakeOffset(shakeUntil);
        float bounce = AttackJumpLift();
        if (state == State.Down && slamLanded && stateTime >= SlamImpactTime && stateTime < SlamImpactTime + SlamBounceTime)
            bounce = Mathf.Sin((stateTime - SlamImpactTime) / SlamBounceTime * Mathf.PI) * 0.3f;   // pomppu iskun jälkeen
        float ds = Area.DepthScale(transform.position.y);   // perspektiivi (syvä huone): takana pienempi
        float vs = visualScale * StateArtScale() * ds;
        // leveä hahmo (visualWidth): maassa makaavana ei venytetä vaakaan (muuten liian pitkä), vaan kasvatetaan korkeutta vastaavasti; ylösnousussa liukuu takaisin
        float wf = visualWidth, hf = 1f;
        if (visualWidth != 1f)
        {
            if (state == State.Down || state == State.Dead || state == State.Airborne) { wf = 1f; hf = Mathf.Lerp(1f, visualWidth, 0.4f); }
            else if (state == State.GetUp) { float lying = Mathf.Clamp01(1f - stateTime / Mathf.Max(0.1f, getUpTime * 0.4f)); wf = Mathf.Lerp(visualWidth, 1f, lying); hf = Mathf.Lerp(1f, Mathf.Lerp(1f, visualWidth, 0.4f), lying); }   // makaa vain ylösnousun alussa; pystyssä korkeus = idle
        }
        pivotFix *= vs; pivotFix.x *= wf; pivotFix.y *= hf;
        body.transform.localScale = new Vector3(vs * wf, vs * hf, 1f);
        body.transform.localPosition = new Vector3(pivotFix.x + shake, groundHeight + height + bounce - footOffset + pivotFix.y, 0f);
        // kaatumisen väliaikainen korvike: käännetään kuvaa, kun oikeat kuvat puuttuvat
        body.transform.localRotation = Quaternion.Euler(0f, 0f, facingRight ? rot : -rot);
        if (state == State.Held || (state == State.Airborne && thrownByPlayer))
        {
            // pelaajan heitossa kierretään kehon keskikohdan ympäri, ei jalkojen
            var q = Quaternion.Euler(0f, 0f, spinRot);
            Vector3 c = new Vector3(0f, spinCenter, 0f);
            body.transform.localRotation = q;
            body.transform.localPosition += c - q * c;
        }

        body.color = redFlash && state != State.Dead && state != State.Down && state != State.Hurt && state != State.Airborne ? new Color(1f, 0.12f, 0.12f) : flashTimer > 0f ? new Color(1f, 0.55f, 0.55f) : Color.white;

        int order = Mathf.RoundToInt(-transform.position.y * 100f);
        {
            // samalla syvyydellä oleva vihu ja pelaaja eivät saa vaihtaa piirtojärjestystä joka kuvassa (välkkyy, kun vihu juoksee heron kanssa samassa y:ssä):
            // kaistalla (±0,3; juoksu heiluttaa y:tä enemmän kuin kävely) pidetään edellinen puoli (hystereesi), ulkopuolella normaali y-järjestys
            var pl = player;
            if (pl != null && pl.BodyRenderer != null)
            {
                float dy = transform.position.y - pl.transform.position.y;
                if (dy > 0.3f) sortSide = -1; else if (dy < -0.3f) sortSide = 1;
                if (Mathf.Abs(dy) <= 0.3f) order = pl.BodySortOrder + (sortSide >= 0 ? 1 : -1) * 2;            }
        }
        body.sortingOrder = order;
        if (shadow != null)
        {
            shadow.sortingOrder = order - 1;
            shadow.transform.localPosition = new Vector3(0f, groundHeight, 0f);
            float s = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(height / 2.5f)) * ds;
            shadow.transform.localScale = new Vector3(1.6f * s, 0.48f * s, 1f);
            shadow.enabled = state != State.Dead || body.enabled;
        }
    }

    /// Osumapose lennon ja otteen ajaksi: mainarin osumakuvan ensimmäisessä kuvassa on kuvaan piirretty valopurkaus (osumahetken salama), joka ei kuulu lentoon.
    Sprite HurtPose() { return displayName == "Mainari" && hurtSprites.Length > 1 && hurtSprites[1] != null ? hurtSprites[1] : hurtSprites[0]; }

    Sprite CurrentSprite(ref float rot)
    {
        switch (state)
        {
            case State.Idle:
                if (Has(breathSprites)) { var br = BreathFrame(); if (br != null) return br; }
                if (moving && running && HasLocomotion(runSprites)) return runSprites[(int)(animClock / Mathf.Max(0.01f, runFrameTime)) % runSprites.Length];
                if (moving && !awake && Has(calmWalkSprites)) return calmWalkSprites[(int)(animClock / calmWalkFrameTime) % calmWalkSprites.Length];
                if (moving && Has(walkSprites)) return WalkFrame();
                return IdleFrame();

            case State.Chase:
            case State.CarryPie:
                if (state == State.Chase && Has(breathSprites)) { var br2 = BreathFrame(); if (br2 != null) return br2; }
                if (state == State.CarryPie && moving && Has(pieCarrySprites)) return pieCarrySprites[(int)(animClock / Mathf.Max(0.01f, pieCarryFrameTime)) % pieCarrySprites.Length];
                if (moving && running && Has(runSprites)) return runSprites[(int)(Time.time / runFrameTime) % runSprites.Length];
                if (moving && Has(walkTalkSprites) && Time.time < talkUntil) return walkTalkSprites[(int)(animClock / walkFrameTime) % walkTalkSprites.Length];
                if (moving && Has(walkSprites)) return WalkFrame();
                return IdleFrame();

            case State.Windup:
                if (TimedUppercut)
                {
                    int ui = PunchImpact; float sum = ThrowPose.Start(uppercutTimes, ui), tt = stateTime / Mathf.Max(0.01f, CurrentWindup) * sum;
                    int g = ThrowPose.Index(uppercutTimes, tt); return uppercutSprites[g < 0 ? ui - 1 : Mathf.Min(g, ui - 1)];
                }
                if (ChargedUppercut && Has(uppercutSprites))
                {
                    // lataus: käsi taakse ja vartalo vapisee, lopussa (viimeiset 20 %) humaus
                    float cu = stateTime / Mathf.Max(0.01f, CurrentWindup);
                    int lastWind = Mathf.Max(0, PunchImpact - 1);
                    if (cu < 0.8f) { rot = Mathf.Sin(stateTime * 75f) * 2.5f * Mathf.Clamp01(stateTime / 0.3f); return uppercutSprites[Mathf.Min(1, lastWind)]; }
                    return uppercutSprites[Mathf.Min(2 + (int)((cu - 0.8f) / 0.2f * 2f), lastWind)];
                }
                if (hammerArt && usingPunch3 && !usingAlt && Has(punch3Sprites) && punch3Sprites.Length >= 6)
                {
                    // vasara: asento hetken, nosto, kädet pään yllä pidetään (selvä varoitus)
                    float u = stateTime / Mathf.Max(0.01f, CurrentWindup);
                    return punch3Sprites[u < 0.15f ? 0 : u < 0.4f ? 1 : 2];
                }
                if (Has(AtkSprites))
                {
                    // veto taakse: kuvat ennen iskun liikettä (esim. 0 ja 1), jaettuna vetoajalle
                    int wind = Mathf.Clamp(PunchImpact - 1, 1, AtkSprites.Length);
                    return AtkSprites[AttackEase.Wind(stateTime, CurrentWindup, wind)];
                }
                rot = 10f * Mathf.Clamp01(stateTime / Mathf.Max(0.01f, CurrentWindup));   // ei iskukuvia: nojaa taakse vetäessä
                return IdleFrame();

            case State.Punch:
                // Metsurin taklausjuoksu: juoksee (juoksukuvat nopeasti), olkataklaus vasta pelaajan kohdalla
                if (chargeToEdge && usingAlt && !punchLanded && (HasLocomotion(runSprites) || Has(walkSprites)) && player != null
                    && Mathf.Abs(player.transform.position.x - transform.position.x) > 2.4f)
                {
                    var chargeFrames = HasLocomotion(runSprites) ? runSprites : walkSprites;
                    return chargeFrames[(int)(animClock / 0.05f) % chargeFrames.Length];
                }
                if (Has(AtkSprites))
                {
                    // lyhyt välikuva ja sitten täysin ojennettu käsi (vasarassa alastulo näkyy pidempään)
                    int imp = PunchImpact;
                    float mid = hammerArt && usingPunch3 ? 0.09f : 0.04f;
                    return AtkSprites[stateTime < mid && imp > 0 ? imp - 1 : imp];
                }
                rot = -16f;   // ei iskukuvia: nojaa eteen iskussa
                return IdleFrame();

            case State.Recover:
                if (CapPickTime > 0f && Has(AtkSprites))
                {
                    // suoran jälkeen: vartiokuvat ensin nopeasti, sitten lakin poiminta hitaammin
                    if (stateTime >= capCrossRecover) return CapPick[CapPickIndex(stateTime - capCrossRecover)];
                    int ci = PunchImpact, cn = AtkSprites.Length - ci;
                    return AtkSprites[ci + Mathf.Min((int)(stateTime / capCrossRecover * cn), cn - 1)];
                }
                if (TimedUppercut)
                {
                    int ui = PunchImpact + 1; float sum = ThrowPose.Total(uppercutTimes) - ThrowPose.Start(uppercutTimes, ui);
                    float tt = ThrowPose.Start(uppercutTimes, ui) + stateTime / Mathf.Max(0.01f, CurrentRecover) * sum;
                    int g = ThrowPose.Index(uppercutTimes, tt); return uppercutSprites[g < 0 ? uppercutSprites.Length - 1 : Mathf.Max(g, ui)];
                }
                if (Has(AtkSprites))
                {
                    // käsi pysyy ojennettuna hetken, sitten palautuskuvat
                    int imp = PunchImpact;
                    int n = AtkSprites.Length - imp;
                    return AtkSprites[imp + Mathf.Min((int)(stateTime / CurrentRecover * n), n - 1)];
                }
                rot = -16f * (1f - Mathf.Clamp01(stateTime / Mathf.Max(0.01f, CurrentRecover)));   // palaa pystyyn
                return IdleFrame();

            case State.BottlePick:
            case State.BottleThrow:
                if (pieSeq && HasPieThrowArt) return pieThrowSprites[PieFrameIndex()];
                if (HasBottleSprites) return bottleSprites[BottleFrame()];
                return IdleFrame();

            case State.BarrelLift:
                if (Has(grabSprites) && grabSprites.Length >= 8) return grabSprites[stateTime < 0.2f ? 1 : stateTime < 0.45f ? 2 : 3];
                return IdleFrame();

            case State.CarryWalk:
                if (Has(carryWalkSprites)) return carryWalkSprites[(int)(stateTime / carryWalkFrameTime) % carryWalkSprites.Length];
                return IdleFrame();

            case State.BarrelThrow:
                if (Has(grabSprites) && grabSprites.Length >= 8) return grabSprites[stateTime < 0.15f ? 4 : stateTime < 0.3f ? 5 : 7];
                return IdleFrame();

            case State.Belly:
                if (Has(bellySprites) && bellySprites.Length >= 8)
                {
                    int i = stateTime < BellyPumpTime
                        ? BellyPump[Mathf.Min((int)(stateTime / bellyPumpFrameTime), BellyPump.Length - 1)]
                        : BellyLaugh[Mathf.Min((int)((stateTime - BellyPumpTime) / bellyLaughFrameTime), BellyLaugh.Length - 1)];
                    return bellySprites[i];
                }
                return IdleFrame();

            case State.Block:
                if (Has(blockSprites)) return blockSprites[Mathf.Min((int)(stateTime / blockTime * blockSprites.Length), blockSprites.Length - 1)];
                return FirstIdle();

            case State.Hurt:
                if (Has(hurtSprites)) return hurtSprites[Mathf.Min((int)(stateTime / hurtTime * hurtSprites.Length), hurtSprites.Length - 1)];
                return FirstIdle();

            case State.Airborne:
                if (creamSlip && Has(knockdownSprites)) return knockdownSprites[Mathf.Min((int)(stateTime / 0.075f), Mathf.Min(4, knockdownSprites.Length - 1))];   // liukastuminen (kerma, jää): muutama kaatumiskuva nopeasti peräkkäin, ei sätkintää
                if (stairTumble && Has(knockdownSprites))
                {
                    // portaita alas pyörien: heittokuvien silmukka (vartija, Rico, Warden) tai kaatumiskuvat ilman makuukuvaa
                    if (thrownLoopFrames != null && thrownLoopFrames.Length > 0)
                        return knockdownSprites[Mathf.Clamp(thrownLoopFrames[(int)(stateTime / 0.08f) % thrownLoopFrames.Length], 0, knockdownSprites.Length - 1)];
                    return knockdownSprites[(int)(stateTime / 0.08f) % Mathf.Max(1, knockdownSprites.Length - 1)];
                }
                if (thrownByPlayer && flightArt)
                {
                    // 0 ylösalaisin irrotessa, 1 lento, 2 juuri ennen maata
                    int fi = stateTime < 0.1f ? 0 : height > 0.9f ? 1 : 2;
                    return FlightSet[fi];
                }
                if (thrownByPlayer && artThrow)
                {
                    if (artFlightPose < 0 || stateTime < ArtSpinTime) return artSet[artSpinPose];
                    int nf = artSet == flipThrownSprites ? Mathf.Max(1, flipFlightFrames) : 1;
                    int fi = Mathf.Min((int)((stateTime - ArtSpinTime) / Mathf.Max(0.01f, flipFlightFrameTime)), nf - 1);
                    return artSet[Mathf.Min(artFlightPose + fi, artSet.Length - 1)];
                }
                if (thrownByPlayer && thrownLoopFrames != null && thrownLoopFrames.Length > 0 && Has(knockdownSprites)) return ThrownCustomFrame();   // oma heittökuvajärjestys (vartija)
                if (LiesInAir && Has(knockdownSprites)) return FallingAirFrame();   // Kuurobotti: lähtö osumakuvalla, sitten kaatumiskuvat jakautuvat koko lennon ajalle (makuuasento vasta maassa)
                if (airLoopFrames != null && airLoopFrames.Length > 0 && Has(knockdownSprites)) return AirLoopFrame();   // ilmalento: ei makuuasentoa, loppuvaiheen kuvia pyöritetään
                if (thrownByPlayer && Has(knockdownSprites))   // heitetty ilman omaa heittokuvaa: lentää kaatumiskuvissa (ei osumakuvassa)
                    return knockdownSprites[Mathf.Min((int)(stateTime / Mathf.Max(0.02f, airFrameTime / AirAnimScale)), Mathf.Min(Mathf.Max(1, knockdownSprites.Length - 1), AirFrameCap) - 1)];   // heitetty: lentää kaatumiskuvissa, mutta ei maassa makaavassa asennossa
                if (thrownByPlayer) return Has(hurtSprites) ? HurtPose() : FirstIdle();
                if (hoverHurtPose && chainHover && !launched && Has(hurtSprites))
                    return hurtSprites[Mathf.Clamp((int)((Time.time - lastHitTime) / 0.07f), 0, hurtSprites.Length - 1)];
                if (Has(knockdownSprites))
                {
                    int airFrames = Mathf.Min(Mathf.Max(1, knockdownSprites.Length - 1), AirFrameCap);
                    return knockdownSprites[Mathf.Min((int)(stateTime / (airFrameTime / AirAnimScale)), airFrames - 1)];
                }
                rot = Mathf.Lerp(20f, 80f, Mathf.Clamp01(stateTime / 0.35f));
                return FirstIdle();

            case State.Yanked:
                return YankFrame();

            case State.PieHit:
                {
                    float acc = 0f;
                    for (int i = 0; i < pieSprites.Length && i < pieTimes.Length; i++)
                    {
                        acc += pieTimes[i];
                        if (stateTime < acc) return pieSprites[i];
                    }
                    return pieSprites[Mathf.Min(pieSprites.Length, pieTimes.Length) - 1];
                }

            case State.Held:
                if (heldPose >= 0) return artSet[Mathf.Clamp(heldPose, 0, artSpinPose)];
                if (heldLying && Has(knockdownSprites)) return knockdownSprites[Mathf.Clamp(knockdownSprites.Length / 4, 1, knockdownSprites.Length - 1)];   // heitettävänä: kaatuvan asento, ei pystyssä
                if (heldAsIdle) return FirstIdle();   // pää pystyssä (osumakuvissa pää kallistuu taakse)
                return Has(hurtSprites) ? HurtPose() : FirstIdle();

            case State.Ringed:
                if (stateTime < 0.12f) return ringedSprites[0];
                { int[] loop = { 1, 2, 3, 2 }; return ringedSprites[loop[(int)((stateTime - 0.12f) / 0.16f) % loop.Length]]; }

            case State.Down:
            case State.Dead:
                if (state == State.Dead && Has(burstSprites)) return burstSprites[Mathf.Min(burstOffset + (int)(stateTime / burstFrameTime), burstSprites.Length - 1)];
                if (ringFall && HasRingArt)
                    return ringedSprites[Mathf.Min(4 + (int)((state == State.Down ? stateTime : 99f) / 0.1f), 7)];
                if (Has(landSprites) && !slamLanded && !flipLanded)
                    return landSprites[Mathf.Min((int)((state == State.Down ? stateTime : 99f) / landFrameTime), landSprites.Length - 1)];
                if (slamLanded && HasFlightArt)
                {
                    var fs = FlightSet;
                    if (state == State.Down && stateTime < SlamImpactTime) return fs[3];               // isku
                    if (state == State.Down && stateTime < SlamImpactTime + SlamBounceTime) return fs[4]; // pomppu
                    if (state != State.Down) return fs[fs.Length - 1];
                    // pidempi sarja: loput kuvat (kierähdys) tasaisesti, viimeinen jää
                    return fs[Mathf.Min(5 + (int)((stateTime - SlamImpactTime - SlamBounceTime) / 0.1f), fs.Length - 1)];
                }
                if (yankLanded && Has(yankSprites)) return yankSprites[yankSprites.Length - 1];
                if (flipLanded && artSet != null)
                    return artSet[Mathf.Min(artLandFirst + (int)(stateTime / artLandFrameTime), artSet.Length - 1)];
                if (Has(knockdownSprites)) return knockdownSprites[knockdownSprites.Length - 1];
                rot = 90f;
                return FirstIdle();

            case State.Clinch:
                return clinchSprites[ClinchFrame()];

            case State.Slaps:
                return slapSprites[SlapFrame()];

            case State.SlideTackle:
                return SlideFrame();

            case State.KickCombo:
            {
                int f = KickFrame();
                var ks = kickSet != null && kickSet.Length >= 22 ? kickSet : kickComboSprites;
                return ks[f < 0 ? ks.Length - 1 : Mathf.Min(f, ks.Length - 1)];
            }

            case State.BarThrow:
            {
                int f = BarFrame();
                var bs = usingTireThrow ? tireThrowSprites : barThrowSprites;
                return bs[f < 0 ? bs.Length - 1 : Mathf.Min(f, bs.Length - 1)];
            }

            case State.GrabReach:
                if (TimedGrab) { int g = ThrowPose.Index(grabTimes, stateTime); return grabSprites[g < 0 ? grabCatchFrame : Mathf.Min(g, grabCatchFrame)]; }
                return Has(grabSprites) ? grabSprites[0] : IdleFrame();

            case State.GrabLift:
                if (TimedGrab) { int g = ThrowPose.Index(grabTimes, ThrowPose.Start(grabTimes, grabCatchFrame) + stateTime); return grabSprites[g < 0 ? grabReleaseFrame - 1 : Mathf.Min(g, grabReleaseFrame - 1)]; }
                if (somersaultThrow && Has(grabSprites)) return grabSprites[Mathf.Min(1 + (int)(LiftEase * 4f), Mathf.Min(4, grabSprites.Length - 1))];
                if (Has(grabSprites)) return grabSprites[Mathf.Clamp(1 + (int)((slideThrow ? AttackEase.Progress(Mathf.Clamp01(stateTime / grabLiftTime)) : LiftEase) * 4f), 1, 4)];   // liukuheiton (Timppa, Kapteeni) nosto kiihtyy: hidas alku, nopea loppu
                return IdleFrame();

            case State.GrabThrow:
                if (TimedGrab) { int g = ThrowPose.Index(grabTimes, ThrowPose.Start(grabTimes, grabReleaseFrame) + stateTime); return grabSprites[g < 0 ? grabTimes.Length - 1 : g]; }
                if (Has(grabSprites))
                {
                    if (somersaultThrow)
                    {
                        int frame = stateTime < ThrowSwing ? 5 : 6 + (int)((stateTime - ThrowSwing) / 0.12f);
                        return grabSprites[Mathf.Min(frame, grabSprites.Length - 1)];
                    }
                    if (stateTime < ThrowSwing) return grabSprites[Mathf.Min(5, grabSprites.Length - 1)];
                    if (stateTime < ThrowSwing + 0.15f) return grabSprites[Mathf.Min(6, grabSprites.Length - 1)];
                    return grabSprites[grabSprites.Length - 1];
                }
                return IdleFrame();

            case State.GetUp:
                if (rollFirst && stateTime < RollTime)
                    return getUpRollSprites[Mathf.Min((int)(stateTime / getUpRollTime * getUpRollSprites.Length), getUpRollSprites.Length - 1)];
                if (Has(getUpSprites)) return getUpSprites[Mathf.Min((int)((stateTime - RollTime) / getUpTime * getUpSprites.Length), getUpSprites.Length - 1)];
                rot = Mathf.Lerp(90f, 0f, Mathf.Clamp01(stateTime / getUpTime));
                return FirstIdle();

            default:
                return IdleFrame();
        }
    }

    bool usingAlt;   // onko käynnissä toinen hyökkäys (pusku)
    Sprite[] AtkSprites => usingCap ? capSprites : usingCapCross ? capCrossSprites : usingDoubleKick ? doubleKickSprites : usingAlt ? altAttackSprites : usingUppercut ? uppercutSprites : usingPunch3 ? punch3Sprites : usingPunch2 ? punch2Sprites : punchSprites;
    int PunchImpact => Mathf.Clamp(usingCap ? capImpactFrame : usingCapCross ? capCrossImpactFrame : usingDoubleKick ? doubleKickImpactFrame : usingAlt ? altImpactFrame : usingUppercut ? uppercutImpactFrame : usingPunch3 ? punch3ImpactFrame : usingPunch2 ? punch2ImpactFrame : punchImpactFrame, 0, AtkSprites.Length - 1);
    float CurrentWindup => (usingCap ? capWindupTime : usingCapCross ? capCrossWindup : usingDoubleKick ? Mathf.Max(0.1f, doubleKickImpactFrame * Mathf.Max(0.01f, doubleKickFrameTime)) : usingAlt ? (altAnimationFrameTime > 0f ? Mathf.Max(0.01f, altImpactFrame * altAnimationFrameTime) : (windupTime + altExtraWindup) * altTimeScale) : usingUppercut ? (ChargedUppercut ? uppercutChargeTime : uppercutWindupTime) : usingPunch3 ? punch3WindupNow : windupTime)
                           * (comboSeq != null && comboPos > 0 ? comboWindupScale : 1f) * (counterActive ? 0.6f : 1f) * (usingPunch2 && !usingAlt && !usingUppercut && !usingPunch3 ? punch2TimeScale : 1f)
                           * (NoExternalBrain && !counterActive ? 0.65f : 1f);   // vihut vaarallisempia: lataus lyhyempi (hero ei ehdi aina lyödä ensin)
    [Tooltip("Toisen iskun (S, suora) vedon ja palautuksen aikakerroin; alle 1 = nopeampi.")] public float punch2TimeScale = 1f;
    float CurrentRecover => (usingPunch2 && !usingAlt && !usingUppercut && !usingPunch3 && !usingCap && !usingCapCross && !usingDoubleKick ? punch2TimeScale : 1f) * CurrentRecoverBase;
    float CurrentRecoverBase => usingCap ? capRecoverTime : usingCapCross ? capCrossRecover + CapPickTime : usingDoubleKick ? Mathf.Max(0.1f, (doubleKickSprites.Length - doubleKickImpactFrame) * Mathf.Max(0.01f, doubleKickFrameTime)) : usingAlt ? (altAnimationFrameTime > 0f ? Mathf.Max(0.01f, (altAttackSprites.Length - altImpactFrame) * altAnimationFrameTime) : punchRecoverTime * altTimeScale) : usingUppercut ? uppercutRecoverTime : usingPunch3 ? punch3RecoverTime : punchRecoverTime;
    float CurrentReach => usingCap ? capReach : usingCapCross ? attackRange + 0.4f : usingDoubleKick ? doubleKickReach : usingAlt ? altReach : usingUppercut ? uppercutReach : usingPunch3 ? punch3Reach : attackRange;


    // ---------------- Ulkoinen aivo (Deacon) ----------------
    [HideInInspector] public IEnemyBrain brain;
    /// Elämä osuutena (0–1): aivot käyttävät esim. erikoisliikkeen ajoitukseen.
    public float HealthFraction => maxHealth > 0 ? Mathf.Clamp01((float)health / maxHealth) : 1f;
    public enum BrainPhase { Idle, Chase, Windup, Punch }
    /// Pelaaja, jota vastaan taistellaan.
    public PlayerController Hero => player;
    public bool FacingRight { get { return facingRight; } set { facingRight = value; } }
    public bool IsAwake { get { return awake; } set { awake = value; } }
    /// Viimeisin onnistunut torjunta (aivo vastaa torjunnan jälkeen jabilla).
    [HideInInspector] public float LastBlockTime = -99f;
    /// Viimeisin ylösnousun päättyminen (aivo voi esim. harmistua noustessaan).
    [HideInInspector] public float LastGetUpTime = -99f;
    public AudioSource Audio => audioSource;
    /// Enemy on perustilassa (ei osumaa, kaatumista, otetta tms.), jolloin aivo saa ohjata.
    /// Aivon erikoisliike saa alkaa vain levossa tai takaa-ajossa (ei kesken omaa iskua: muuten isku ja heitto/liike tapahtuvat yhtä aikaa).
    public bool BrainIdleOrChase => state == State.Idle || state == State.Chase;
    public bool BrainNeutral => state == State.Idle || state == State.Chase || state == State.Windup || state == State.Punch || state == State.Recover;
    public bool BrainDrives => brain != null && brain.enabled && BrainNeutral && (!(brain is IPartialBrain pb) || pb.Active);
    /// Osittainen aivo (Amatsoni) ei ole ulkoinen aivo: tavallinen tekoäly hoitaa liikkeen, kunnes aivo ottaa vuoron (väistö).
    bool NoExternalBrain => brain == null || brain is IPartialBrain;
    /// Aivon liike (sama rajaus kuin muulla liikkeellä: alue, ruutu, esteet), ilman perustilan peruutuskieltoa.
    public void BrainMove(Vector2 delta) { Move(delta); }
    public void BrainPhaseSet(BrainPhase p)
    {
        State target = p == BrainPhase.Punch ? State.Punch : p == BrainPhase.Windup ? State.Windup : p == BrainPhase.Chase ? State.Chase : State.Idle;
        if (state != target) Enter(target);
    }

    static bool Has(Sprite[] s) => s != null && s.Length > 0;

    static Sprite[] StripMissing(Sprite[] s)
    {
        if (s == null) return null;
        int n = 0;
        foreach (var x in s) if (x != null) n++;
        if (n == s.Length) return s;
        var r = new Sprite[n]; n = 0;
        foreach (var x in s) if (x != null) r[n++] = x;
        return r;
    }

    Sprite FirstIdle() => Has(idleSprites) ? idleSprites[0] : null;

    Sprite IdleFrame()
    {
        var set = !awake && Has(calmIdleSprites) ? calmIdleSprites : idleSprites;   // ennen tappelua rauhallinen asento
        float ft = idleFrameTime;
        if (Has(idleTalkSprites) && Time.time < talkUntil) set = idleTalkSprites;   // puhuu paikallaan: suu liikkuu repliikin ajan
        if (Damaged) { set = damagedIdleSprites; ft = damagedIdleFrameTime; }
        if (!Has(set)) return null;
        int n = set.Length;
        if (n == 1) return set[0];
        if (calmIdleLoop && ReferenceEquals(set, calmIdleSprites)) return set[(int)(animClock / ft) % n];   // rauhallinen esitys (taikurin temput) toistuu eteenpäin, ei edestakaisin
        int period = 2 * n - 2;
        int i = (int)(animClock / ft) % period;
        return set[i < n ? i : period - i];
    }
}

/// Ulkoinen aivo (Deacon, Rottakeisari): ohjaa Enemyn liikettä, iskuja ja kuvia, kun Enemy on perustilassa.
/// Aivo, joka osaa nurkkapurkauksen (pomo ajettu nurkkaan): aloittaa oman keskeyttämättömän erikoissarjansa.
public interface ICornerBurstBrain { void CornerBurst(); }
/// Purkausaivo, joka avaa heron sivuunlennätysikkunan (Enemy.BeginBurstWindow) itse oikealla hetkellä.
public interface ISelfTimedBurst { }
/// Osittainen aivo: ohjaa Enemyä vain, kun Active (esim. väistö ja vastaisku); muulloin tavallinen tekoäly.
public interface IPartialBrain { bool Active { get; } }

public interface IEnemyBrain
{
    bool enabled { get; set; }
    void Tick(float dt);
    bool InterceptHit(int damage, float attackerX, bool knockdown);
    bool ArmorNow { get; }
    bool HasSprite { get; }
    Sprite CurrentSprite { get; }
}
