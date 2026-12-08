using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// S-Clubin baaritiski: tiskin edessä E avaa valikon, josta ostetaan juomia ja snackeja markoilla.
/// Peli pysähtyy valikon ajaksi.
/// </summary>
public class ShopCounter : MonoBehaviour
{
    [System.Serializable]
    public class Item
    {
        public string name;
        public int price;
        [Tooltip("Energiaa takaisin. 999 = täyteen.")]
        public int heal;
        [Tooltip("Staminaa takaisin. 999 = täyteen.")]
        public int stamina;
        public string comment;
        [Tooltip("Kotipakettiin: avain (hotdog, lihis, pizza). Ei syödä tiskillä, vaan menee taskuun.")]
        public string takeaway = "";
        [Tooltip("Ääni ostettaessa (Assets/Audio/sfx).")]
        public AudioClip sound;
        [Tooltip("Ostettu esine: pannu = paistinpannu lattialle, lauta = rullalauta lattialle, esine = tavara tapauskansioon (käyttö myöhemmin). Tyhjä = tavallinen ruoka/juoma.")]
        public string give = "";
    }

    public static bool IsOpen;
    [Tooltip("Rullalauta ilmestyy tähän (kaupan piha), jos hasBoardAt.")]
    public Vector2 boardAt; public bool hasBoardAt;
    [Tooltip("Jos annettu: rullalauta ilmestyy tämän oven ulkopuolelle (oven alueen puolelle) ostohetkellä, vaikka ovi olisi siirtynyt. Ohittaa boardAt:n.")]
    public Door boardDoor;
    [Tooltip("Vain tiskin omat tuotteet (ei automaattisia eväitä eikä Böönia): panttilainaamo.")]
    public bool ownItemsOnly;

    public string title = "S-CLUB  BAARI";
    [Tooltip("Myyjän nimi (näkyy vastauksissa).")]
    public string npcName = "Sohvi";
    [Tooltip("Kehote, kun pelaaja on tiskillä.")]
    public string prompt = "Puhu Sohville";
    public Item[] items =
    {
        new Item { name = "Sipsipussi",      price = 3,  heal = 10,  stamina = 10,  comment = "Rapsakka." },
        new Item { name = "Grillimakkara",   price = 3,  heal = 20,  stamina = 15,  comment = "Sinapilla." },
        new Item { name = "Lonkero",         price = 6,  heal = 30,  stamina = 30,  comment = "Kylmä ja kirpeä." },
        new Item { name = "Makkaraperunat",  price = 8,  heal = 60,  stamina = 25,  comment = "Kunnon annos." },
        new Item { name = "Tuoppi",          price = 7,  heal = 40,  stamina = 40,  comment = "Hanasta." },
        new Item { name = "Kossupaukku",     price = 10, heal = 999, stamina = 999, comment = "Täydet voimat!" },
    };

    public const int BooniPrice = 75;
    const string HodariName = "Hodari (kotipakettiin)", LihisName = "Lihis (kotipakettiin)", PizzaName = "Pizza (kotipakettiin)";

    [Header("Tiskin kohta")]
    public Area here;
    public float halfWidth = 4.5f;
    public float maxDistanceFromWall = 1.0f;
    [Tooltip("Tiski avautuu vain myyjän (npcName, esim. Sohvi) kohdalta tämän verran molemmin puolin, ei koko tiskin leveydeltä. 0 = koko leveys. Jos myyjää ei löydy, käytetään koko leveyttä.")]
    public float keeperHalfWidth = 2f;

    [Header("Äänet")]
    [Range(0f, 1f)] public float soundVolume = 0.9f;

    AudioSource audioSource, voiceSource;
    // tarina: Kadun baarin tiskillä Sohvi antaa ensimmäisellä kerralla kirjeen (Rexin kirje Rubylle, Chrissyn kirje Roccolle)
    const string LetterId = "kirje_kadun_baari";
    bool readLetterAfterClose;
    AudioClip[] welcomeLines, purchaseLines, byeLines;   // Sohvin repliikit (Resources/Sfx/sohvi): tiskille, oston jälkeen, poistuessa
    PlayerController pc;
    bool near, open;
    int sel;
    string msg; float msgTime;
    /// Kaksinpeli: molemmat tiskillä olevat pelaajat saavat oman valikkonsa yhtä aikaa. pc / sel / msg / msgTime ovat "nykyisen" valikon tilaa,
    /// Load ja Save vaihtavat sen istunnon ja kenttien välillä.
    class Sess { public PlayerController pc; public int sel; public string msg; public float msgTime; }
    readonly System.Collections.Generic.List<Sess> sessions = new System.Collections.Generic.List<Sess>();
    void Load(Sess x) { pc = x.pc; sel = x.sel; msg = x.msg; msgTime = x.msgTime; }
    void Save(Sess x) { x.sel = sel; x.msg = msg; x.msgTime = msgTime; }
    float oldTimeScale = 1f;

    // [LUONNOS] kirjeiden tekstit; muokkaa vapaasti (tarinaluonnos: STORY-DRAFT.md)
    const string LetterText = "Hei Rocco tai Ruby,\n\njos saat tämän kirjeen, kaikki meni mönkään. Lokin porukka lavasti meidät, kuten arvelin. Heillä on todennäköisesti myös Chrissy.\n\nHorhe Uccopulcossa orkestroi koko homman. Pyydän yhtä asiaa: etsi Chrissy ja pelasta hänet.\n\nVanhojen aikojen muistoksi.\n– Rex";
    const string LetterRuby = "Ruby,\n\nJos saat tämän, älä tule perääni. Autoin erästä kaveria, eikä se ollutkaan pieni juttu. Nyt minua etsivät väärät ihmiset.\n\nSatamassa tiedetään enemmän. Älä luota ketään, joka puhuu lokista.\n\n– Rex";
    const string LetterRocco = "Rocco,\n\nRex ei ole vastannut kahteen päivään. Lähden hänen perässään. Jos en ole palannut viikonloppuun mennessä, älä odota minua.\n\nTiedän, että tulet joka tapauksessa. Satamassa tiedetään enemmän.\n\n– Chrissy";

    void Awake()
    {
        IsOpen = false;
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        // Sohvi on jokaisella tiskillä (Helvi ym. muut myyjät eivät käytä Sohvin ääniä)
        if (npcName == "Sohvi")
        {
            voiceSource = gameObject.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false; voiceSource.spatialBlend = 0f;
            welcomeLines = Resources.LoadAll<AudioClip>("Sfx/sohvi").Where(c => c.name.StartsWith("sohvi_welcome")).ToArray();
            purchaseLines = Resources.LoadAll<AudioClip>("Sfx/sohvi").Where(c => c.name.StartsWith("sohvi_purchase")).ToArray();
            byeLines = Resources.LoadAll<AudioClip>("Sfx/sohvi").Where(c => c.name.StartsWith("sohvi_thanks") || c.name.StartsWith("sohvi_nahdaan")).ToArray();
        }
    }

    /// Myyjän repliikki (vain Sohvi): edellinen katkeaa.
    void Speak(AudioClip[] lines)
    {
        if (voiceSource == null || lines == null || lines.Length == 0) return;
        voiceSource.Stop();
        voiceSource.PlayOneShotLeveled(lines[Random.Range(0, lines.Length)], soundVolume);
    }

    /// Baarin hinnat (markkoina): asetetaan myös sceneen tallennetuille tiskeille.
    static readonly System.Collections.Generic.Dictionary<string, int> Prices = new System.Collections.Generic.Dictionary<string, int>
    {
        { "Sipsipussi", 3 }, { "Grillimakkara", 3 }, { "Lonkero", 6 }, { "Makkaraperunat", 8 }, { "Tuoppi", 7 }, { "Kossupaukku", 10 },
    };

    void Start()
    {
        if (items != null)
            foreach (var it in items)
            {
                if (it != null && Prices.TryGetValue(it.name, out int pr)) it.price = pr;
                // makkaraperunat on ateria: enemmän energiaa kuin tuopista (tuoppi antaa staminaa)
                if (it != null && it.name == "Makkaraperunat") it.heal = 60;
                if (it != null && it.name == "Tuoppi") it.heal = 40;
            }
        // Uccopulcossa (El Loipparin tiski) kossun tilalla rommi: merimieskänni
        if (here != null && (here.areaName == "El Loippari" || here.areaName == "Uccopulco") && items != null)
            foreach (var it in items)
                if (it != null && it.name == "Kossupaukku") { it.name = "Rommi"; it.price = 12; it.heal = 50; it.stamina = 999; it.comment = "Merimieskänni!"; }
        // eväät kotipakettiin: menevät taskuun (yksi paikka, yhteinen Böönin kanssa), syödään pitämällä E / toimintanappi pohjassa
        if (!ownItemsOnly && items != null && System.Array.FindIndex(items, x => x != null && x.takeaway == "hotdog") < 0)
        {
            var l = new System.Collections.Generic.List<Item>(items);
            l.Add(new Item { name = HodariName, price = 5, takeaway = "hotdog", comment = "Sinappia ja ketsuppia." });
            l.Add(new Item { name = LihisName, price = 8, takeaway = "lihis", comment = "Kuumana paperissa." });
            l.Add(new Item { name = PizzaName, price = 50, takeaway = "pizza", comment = "Koko laatikollinen." });
            items = l.ToArray();
        }
        // Rommi vaihtoehtona kaikilla tiskeillä, joilla Sohvi myy (ei jos jo on)
        if (!ownItemsOnly && items != null && npcName == "Sohvi" && System.Array.FindIndex(items, x => x != null && x.name == "Rommi") < 0)
        {
            var l = new System.Collections.Generic.List<Item>(items);
            l.Add(new Item { name = "Rommi", price = 12, heal = 50, stamina = 999, comment = "Merimieskänni!" });
            items = l.ToArray();
        }
        // Turbokengät kaikkiin panttikonttoreihin (Helvin tiskit): juoksu ei kuluta staminaa
        if (ownItemsOnly && items != null && npcName == "Helvi" && System.Array.FindIndex(items, x => x != null && x.name == TurboName) < 0)
        {
            var l = new System.Collections.Generic.List<Item>(items);
            l.Add(new Item { name = TurboName, price = 2000, give = "esine", comment = "Stamina ei kulu juostessa." });
            items = l.ToArray();
        }
        // Tulitikut (Helvin tiskit): sytyttävät jerrygallonan poimintanapilla
        if (ownItemsOnly && items != null && npcName == "Helvi" && System.Array.FindIndex(items, x => x != null && x.name == MatchesName) < 0)
        {
            var l = new System.Collections.Generic.List<Item>(items);
            l.Add(new Item { name = MatchesName, price = 40, give = "esine", comment = "Varo, että pidät etäisyyttä." });
            items = l.ToArray();
        }
        // Soihtu (Helvin tiskit): taukovalikon "Sytytä soihtu" valaisee pimeän luolan
        if (ownItemsOnly && items != null && npcName == "Helvi" && System.Array.FindIndex(items, x => x != null && x.name == CaveDarkness.TorchName) < 0)
        {
            var l = new System.Collections.Generic.List<Item>(items);
            l.Add(new Item { name = CaveDarkness.TorchName, price = 70, give = "esine", comment = "Luolassa on pimeää." });
            items = l.ToArray();
        }
        // Amazon-otsapanta (Helvin tiskit): anna amatsonille (E), niin hän taistelee rinnallasi
        if (ownItemsOnly && items != null && npcName == "Helvi" && System.Array.FindIndex(items, x => x != null && x.name == AmazonBrain.HeadbandName) < 0)
        {
            var l = new System.Collections.Generic.List<Item>(items);
            l.Add(new Item { name = AmazonBrain.HeadbandName, price = 300, give = "esine", comment = "Amatsonit kunnioittavat sitä." });
            items = l.ToArray();
        }
        // Bööni (termospullo) kaikille tiskeille: taskuun, juodaan tarvittaessa
        if (!ownItemsOnly && items != null && System.Array.FindIndex(items, x => x != null && x.name == "Bööni") < 0)
        {
            var l = new System.Collections.Generic.List<Item>(items);
            l.Add(new Item { name = "Bööni", price = BooniPrice, heal = 0, stamina = 0, comment = "Taskuun pahan päivän varalle." });
            items = l.ToArray();
        }
    }

    void Update()
    {
        if (pendingBoard != null) SpawnPendingBoard();
        if (PokerService.BlocksCombat) return;
        if (sessions.Count == 0)
        {
            pc = Players.Nearest(transform.position);
            if (pc == null) return;
            near = NearFor(pc);
            bool pressed = near && Pressed(Btn.Open);
            if (Players.Count > 1)
                foreach (var q in Players.All)
                    if (q != null && NearFor(q) && CoopInput.Pick(q.playerIndex)) { pressed = true; near = true; break; }
            if (pressed) OpenAll();
            return;
        }

        // auki: jokainen tiskillä oleva pelaaja ohjaa omaa valikkoaan omilla napeillaan
        for (int i = sessions.Count - 1; i >= 0; i--)
        {
            var sx = sessions[i];
            Load(sx);
            if (Pressed(Btn.Up)) sel = (sel + items.Length - 1) % items.Length;
            if (Pressed(Btn.Down)) sel = (sel + 1) % items.Length;
            if (Pressed(Btn.Buy)) { Buy(items[sel]); Save(sx); }
            else if (Pressed(Btn.Close)) CloseOne(sx);
            else Save(sx);
        }
    }

    Sprite pendingBoard; Vector3 pendingFallback;
    /// Ostettu lauta ilmestyy oven ulkopuolelle heti, kun se on pelaajan alueella (kaupan sisällä oleva pelaaja ei näe kadun lautaa).
    void SpawnPendingBoard()
    {
        if (pendingBoard == null) return;
        Vector3 bp = BoardSpawnPoint(pendingFallback);
        if (!Area.IsHere(bp, 2f)) return;
        var spawned = LooseBoard.Spawn(pendingBoard, bp, 0f, null);
        var spr = pendingBoard;
        if (spawned != null) spawned.persistent = true;   // ei haalistu pois (omistajaton lauta haalistui ja ei ollut noustavissa)
        if (spawned != null) spawned.onGone = wasTaken => { if (!wasTaken && this != null) pendingBoard = spr; };   // ostettu lauta ei katoa: jos pelaaja meni sisään ennen kuin nousi sille, se ilmestyy uudestaan ulos tultaessa
        pendingBoard = null;
    }

    /// Mihin rullalauta ilmestyy: oven (boardDoor) ulkopuolelle, annettuun paikkaan (boardAt) tai ostajan eteen.
    Vector3 BoardSpawnPoint(Vector3 fallback)
    {
        if (boardDoor != null && boardDoor.here != null)
            return new Vector3(boardDoor.transform.position.x + 3.4f, Mathf.Lerp(boardDoor.here.maxDepthY, boardDoor.here.minDepthY, 0.25f), 0f);
        return hasBoardAt ? new Vector3(boardAt.x, boardAt.y, 0f) : fallback;
    }

    Transform keeper; float nextKeeperSearch;
    /// Myyjä (nimessä npcName), joka seisoo tiskin kohdalla: tiski avautuu hänen edestään.
    Transform Keeper()
    {
        if (keeper != null || keeperHalfWidth <= 0f || Time.unscaledTime < nextKeeperSearch) return keeper;
        nextKeeperSearch = Time.unscaledTime + 1f;
        float best = halfWidth + 1.5f;
        foreach (var n in FindObjectsByType<NpcIdle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (n == null || !n.name.Contains(npcName)) continue;
            float d = Mathf.Abs(n.transform.position.x - transform.position.x);
            if (d < best) { best = d; keeper = n.transform; }
        }
        return keeper;
    }

    /// Onko pelaaja tiskin edessä.
    bool NearFor(PlayerController q)
    {
        Vector3 p = q.transform.position;
        var k = Keeper();
        float cx = k != null ? k.position.x : transform.position.x;
        float hw = k != null ? Mathf.Min(keeperHalfWidth, halfWidth) : halfWidth;
        return !q.GameOver && q.enabled
            && Mathf.Abs(p.x - cx) <= hw
            && (here == null || p.y >= here.MaxDepthAtX(p.x, here.maxDepthY) - (maxDistanceFromWall >= 50f ? maxDistanceFromWall : Mathf.Min(maxDistanceFromWall, 1.0f)))   // tiskiin pitää mennä kiinni; viisto tai porrastettu takaraja (laivan sali)
            && q.AirHeight <= 0.05f
            && !PieWar.LinseyPrompt
            && !PieWar.Active;   // piirakkasodan aikana ei voi puhua Sohville   // Linseyn puhe (piirakkasota) menee edelle, kun hän on lähellä
    }

    /// Avaa valikon kaikille tiskin edessä oleville pelaajille (yksinpelissä vain P1).
    [Tooltip("Tiskille tultaessa heron liittolaiset (Rex) saavat elämänsä täyteen.")]
    public bool refillAllies;
    void OpenAll()
    {
        sessions.Clear();
        if (refillAllies || name.StartsWith("Vankilan kanttiinin"))
            foreach (var al in Enemy.All) if (al != null && al.ally && !al.IsDead && al.Health < al.maxHealth) al.RefillHealth();   // Rex tankkaa täyteen Sohvin tiskillä
        if (Players.Count > 1)
        {
            foreach (var q in Players.All)
                if (q != null && NearFor(q)) sessions.Add(new Sess { pc = q, msg = npcName + ": " + Loc.T("Mitä saisi olla?"), msgTime = Time.unscaledTime });
        }
        if (sessions.Count == 0 && pc != null) sessions.Add(new Sess { pc = pc, msg = npcName + ": " + Loc.T("Mitä saisi olla?"), msgTime = Time.unscaledTime });
        if (sessions.Count == 0) return;
        open = true; IsOpen = true; near = false;
        Speak(welcomeLines);
        if (here != null && here.areaName == "Kadun baari" && !Clues.Has(LetterId))
        {
            // Sohvi ojentaa kirjeen: se menee tapauskansioon ja avautuu luettavaksi tiskin sulkeuduttua
            Clues.Add(LetterId, "Kirje", LetterText, "Kirjeet/kirje_rex");   // sama kirje kummallekin: Rexin käsin kirjoittama
            readLetterAfterClose = true;
            foreach (var sx in sessions) sx.msg = npcName + ": " + Loc.T("Hei, sulle on jätetty kirje. Tässä.");
        }
        foreach (var sx in sessions) sx.pc.enabled = false;
        oldTimeScale = Time.timeScale;
        Time.timeScale = 0f;
    }

    /// Yksi pelaaja poistuu valikosta; kun kaikki ovat poistuneet, peli jatkuu.
    void CloseOne(Sess sx)
    {
        if (sx.pc != null) sx.pc.enabled = true;
        sessions.Remove(sx);
        if (sessions.Count == 0)
        {
            Speak(byeLines);
            open = false; IsOpen = false;
            Time.timeScale = oldTimeScale <= 0.05f ? 1f : oldTimeScale;
            if (readLetterAfterClose) { readLetterAfterClose = false; GameMenu.ReadClue(LetterId); }
        }
    }

    public const string TurboName = "Turbokengät", TurboClueId = "esine_Turbokengät";
    public const string MatchesName = "Tulitikut", MatchesClueId = "esine_Tulitikut";
    public const string SkateboardName = "Rullalauta", SkateboardId = "esine_Rullalauta";   // Kanikonttorin rullalauta: inventaarioon, taukovalikosta jalkojen eteen

    /// Rullalaudan hinta nousee 20 mk jokaisesta aiemmasta ostosta.
    static int Price(Item it) => it.price + ((it.give == "lauta" || it.name == SkateboardName) ? BoardCondition.Bought * BoardCondition.PriceStep : 0);

    void Buy(Item it)
    {
        if (it.name == TurboName && Clues.Has(TurboClueId)) { Say(Loc.T("Sinulla on jo turbokengät.")); return; }
        if (it.name == SkateboardName && Clues.Has(SkateboardId)) { Say(Loc.T("Sinulla on jo rullalauta. Ota se taukovalikosta.")); return; }
        if (it.name == CaveDarkness.TorchName && Clues.Has(CaveDarkness.TorchId)) { Say(Loc.T("Sinulla on jo soihtu.")); return; }
        if (it.name == MatchesName && Clues.Has(MatchesClueId)) { Say(Loc.T("Sinulla on jo tulitikut.")); return; }
        if (it.name == AmazonBrain.HeadbandName && Clues.Has(AmazonBrain.HeadbandId)) { Say(Loc.T("Sinulla on jo otsapanta.")); return; }
        if (!string.IsNullOrEmpty(it.give))
        {
            if (pc.money < Price(it)) { Say(Loc.T("Ei riitä markat!")); return; }
            Vector3 at = pc.transform.position + Vector3.right * (pc.FacingRight ? 1.4f : -1.4f);
            if (it.give == "pannu") { pc.money -= Price(it); Pan.SpawnDropped(at); Say(Loc.T("Pannu putosi lattialle edessäsi. Poimi se.")); }
            else if (it.give == "lauta")
            {
                if (pc.boardSprite == null) { Say(Loc.T("Lautaa ei ole tällä hetkellä saatavilla.")); return; }
                pc.money -= Price(it); BoardCondition.OnBought();
                bool outside = hasBoardAt || boardDoor != null;
                if (outside) { pendingBoard = pc.boardSprite; pendingFallback = at; }   // ilmestyy vasta, kun pelaaja astuu ulos (toisen alueen laudan peli poistaisi heti)
                else LooseBoard.Spawn(pc.boardSprite, at, 0f, null);
                Say(Loc.T(outside ? "Lauta odottaa kaupan pihalla. Astu päälle." : "Lauta on lattialla edessäsi. Astu päälle."));
            }
            else
            {
                pc.money -= Price(it); if (it.name == SkateboardName) BoardCondition.OnBought();
                Clues.Add("esine_" + it.name, it.name, it.name == "Lumilauta" ? Loc.T("Lumilauta. Gondoli vie nyt lumirinteelle.") : it.name == SkateboardName ? Loc.T("Rullalauta. Ota se taukovalikosta (Ota rullalauta), niin se putoaa jalkojesi eteen. Astu päälle.") : it.name == TurboName ? Loc.T("Turbokengät. Juokseminen ei enää kuluta staminaa.") : it.name == AmazonBrain.HeadbandName ? Loc.T("Amazon-otsapanta. Mene amatsonin viereen ja paina E, niin hän taistelee rinnallasi.") : it.name == CaveDarkness.TorchName ? Loc.T("Soihtu. Sytytä se taukovalikosta pimeässä luolassa, niin valo seuraa sinua.") : it.name == MatchesName ? Loc.T("Tulitikut. Pidä poimintanappia pohjassa jerrygallonan vieressä, niin se syttyy. Sen jälkeen aikaa on 3 sekuntia.") : Loc.T("Ostettu panttilainaamosta. Käyttö selviää myöhemmin."), it.name == AmazonBrain.HeadbandName ? "Kirjeet/amazon_otsapanta" : null, false);
                Say(Loc.T("Ostit: ") + Loc.T(it.name) + ". " + Loc.T("Se on tapauskansiossa."));
            }
            Speak(purchaseLines);
            HitFx.PlayPickup(false);
            return;
        }
        if (!string.IsNullOrEmpty(it.takeaway))
        {
            if (pc.PocketFoodFull) { Say(Loc.T(PlayerController.HasExtraPocket ? "Tasku on täynnä: siihen mahtuu kolme evästä ja Bööni." : "Tasku on täynnä: siihen mahtuu kaksi evästä ja Bööni.")); return; }
            if (pc.money < Price(it)) { Say(Loc.T("Ei riitä markat!")); return; }
            pc.money -= Price(it);
            pc.StorePocketFood(it.takeaway);
            Speak(purchaseLines);
            HitFx.PlayPickup(false);
            Say(Loc.T("Eväs taskuun. Syö: pidä E / toimintanappi pohjassa."));
            return;
        }
        if (it.name == "Bööni")
        {
            if (pc.HasBooni) { Say(Loc.T("Taskussa on jo Bööni.")); return; }
            if (pc.money < Price(it)) { Say(Loc.T("Ei riitä markat!")); return; }
            pc.money -= Price(it);
            pc.StoreBooni();
            Speak(purchaseLines);
            HitFx.PlayPickup(false);
            Say(Loc.T("Bööni taskuun. Juo: pidä E / toimintanappi pohjassa tai taukovalikosta."));
            return;
        }
        bool rum = it.name == "Rommi";
        if (!rum && pc.health >= pc.maxHealth && (it.stamina <= 0 || pc.stamina >= pc.maxStamina)) { Say(Loc.T("Energia on jo täynnä.")); return; }
        if (pc.money < Price(it)) { Say(Loc.T("Ei riitä markat!")); return; }
        pc.money -= Price(it);
        Speak(purchaseLines);
        int got = pc.Heal(it.heal);
        int st = pc.AddStamina(it.stamina);
        if (rum) { pc.StartDrunk(pc.drunkDuration); foreach (var other in Players.All) if (other != null && other != pc && !other.GameOver) other.StartDrunk(other.drunkDuration); }   // kaksinpeli: kun toinen ottaa rommin, molemmat menevät känniin
        if (IsDrink(it) && pc.AppliedCharacter == 1 && pc.heroine != null && pc.heroine.gulpSounds != null && pc.heroine.gulpSounds.Length > 0)
        {
            // Ruby juo: oma nielaisu, perään "aah"
            var g = pc.heroine.gulpSounds[Random.Range(0, pc.heroine.gulpSounds.Length)];
            audioSource.Stop();
            if (g != null) audioSource.PlayOneShotLeveled(g, soundVolume * pc.VoiceVolume);
            if (pc.heroine.aahSound != null) StartCoroutine(PlayLater(pc.heroine.aahSound, g != null ? g.length : 0.3f));
        }
        else if (it.sound != null) { audioSource.Stop(); audioSource.PlayOneShotLeveled(it.sound, soundVolume); }
        Say(Loc.F("{0}: +{1} energiaa, +{3} staminaa. {2}", Loc.T(it.name), got, Loc.T(it.comment), st));
    }

    /// Juoma (Rubylla omat juomaäänet): lonkero, tuoppi, kossupaukku ja muut juomaäänelliset.
    static bool IsDrink(Item it)
    {
        if (it.name == "Lonkero" || it.name == "Tuoppi" || it.name == "Kossupaukku" || it.name == "Rommi") return true;
        string sn = it.sound != null ? it.sound.name : "";
        return sn.Contains("lonkero") || sn.Contains("kossu");
    }

    System.Collections.IEnumerator PlayLater(AudioClip c, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);   // kauppa pysäyttää ajan: odotetaan oikeaa aikaa
        if (audioSource != null && c != null) audioSource.PlayOneShotLeveled(c, soundVolume * (pc != null ? pc.VoiceVolume : 1f));
    }

    void Say(string s) { msg = s; msgTime = Time.unscaledTime; }

    enum Btn { Open, Up, Down, Buy, Close }

    /// Valikon napit pelaajakohtaisesti: valikkoa käyttää se pelaaja, joka avasi sen (P1: näppäimistö + ohjain, P2: oma ohjain tai nuolinäppäimet).
    bool Pressed(Btn k)
    {
        int idx = pc != null ? pc.playerIndex : 0;
        var kb = Keyboard.current;
        var g = CoopInput.PadFor(idx);
        bool coop = Players.Count > 1;
        bool kbP1 = idx == 0 && kb != null;
        bool kbP2 = idx == 1 && CoopInput.P2OnKeyboard && kb != null;
        bool arrows = kbP2 || (kbP1 && !(coop && CoopInput.P2OnKeyboard));
        switch (k)
        {
            case Btn.Open:  return CoopInput.Pick(idx);
            case Btn.Up:    return (kbP1 && kb.wKey.wasPressedThisFrame) || (arrows && kb.upArrowKey.wasPressedThisFrame) || (g != null && g.dpad.up.wasPressedThisFrame);
            case Btn.Down:  return (kbP1 && kb.sKey.wasPressedThisFrame) || (arrows && kb.downArrowKey.wasPressedThisFrame) || (g != null && g.dpad.down.wasPressedThisFrame);
            case Btn.Buy:   return (kbP1 && (kb.eKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                                || (kbP2 && (kb.quoteKey.wasPressedThisFrame || kb.commaKey.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame))
                                || (g != null && g.buttonSouth.wasPressedThisFrame);
            default:        return (kbP1 && (kb.escapeKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                                || (kbP2 && (kb.periodKey.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                                || (g != null && g.buttonEast.wasPressedThisFrame);
        }
    }

    // ---------------- Piirto ----------------

    static Texture2D white;
    GUIStyle big, row, small, box;

    void Styles()
    {
        if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
        float u = Screen.height / 1080f;
        big = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(52 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        big.normal.textColor = new Color(1f, 0.3f, 0.75f);
        row = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(34 * u), fontStyle = FontStyle.Bold };
        small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(26 * u), alignment = TextAnchor.MiddleCenter };
        small.normal.textColor = new Color(0.85f, 0.85f, 0.9f);
        box = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(34 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        box.normal.textColor = Color.white;
    }

    void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

    void OnGUI()
    {
        if (!near && !open) return;
        if (big == null) Styles();
        float u = Screen.height / 1080f;

        if (!open)
        {
            float w = 520 * u, h = 70 * u;
            GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.82f, w, h), "[E]  " + Loc.T(prompt), box);
            return;
        }

        GUI.depth = -50;
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
        int n = sessions.Count;
        float k = n > 1 ? 0.78f : 1f;      // kaksi valikkoa vierekkäin: pienemmät
        float pw = 1180 * u * k, ph = (260 + items.Length * 62) * u * k;
        for (int i = 0; i < n; i++)
        {
            Load(sessions[i]);
            float px = n > 1 ? Screen.width * 0.5f + (i == 0 ? -pw - 12 * u : 12 * u) : (Screen.width - pw) * 0.5f;
            DrawPanel(new Rect(px, (Screen.height - ph) * 0.5f, pw, ph), u * k, n > 1);
        }
    }

    void DrawPanel(Rect panel, float u, bool coop)
    {
        float pw = panel.width;
        Fill(new Rect(panel.x - 4 * u, panel.y - 4 * u, panel.width + 8 * u, panel.height + 8 * u), new Color(1f, 0.25f, 0.7f));
        Fill(panel, new Color(0.08f, 0.03f, 0.08f, 0.97f));

        GUI.Label(new Rect(panel.x, panel.y + 18 * u, pw, 70 * u), Loc.T(title) + (coop && !string.IsNullOrEmpty(pc.characterName) ? "  –  " + pc.characterName.ToUpper() : ""), big);

        float y = panel.y + 110 * u;
        for (int i = 0; i < items.Length; i++)
        {
            var it = items[i];
            bool s = i == sel;
            if (s) Fill(new Rect(panel.x + 30 * u, y - 4 * u, pw - 60 * u, 56 * u), new Color(1f, 0.25f, 0.7f, 0.35f));
            bool affordable = pc.money >= Price(it);
            row.normal.textColor = s ? Color.white : (affordable ? new Color(0.9f, 0.9f, 0.9f) : new Color(0.5f, 0.45f, 0.5f));
            row.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(panel.x + 60 * u, y, 700 * u, 48 * u), (s ? "> " : "   ") + Loc.T(it.name), row);
            row.alignment = TextAnchor.MiddleRight;
            GUI.Label(new Rect(panel.x + 740 * u, y, 170 * u, 48 * u), !string.IsNullOrEmpty(it.takeaway) ? (it.takeaway == "pizza" ? Loc.T("TÄYSI") : (it.takeaway == "hotdog" ? "25 %" : "35 %")) : it.heal >= 999 ? Loc.T("TÄYSI") : "+" + it.heal, row);
            GUI.Label(new Rect(panel.x + 930 * u, y, 190 * u, 48 * u), Price(it) + " mk", row);
            y += 62 * u;
        }

        y += 14 * u;
        small.normal.textColor = new Color(1f, 0.85f, 0.25f);
        GUI.Label(new Rect(panel.x, y, pw, 40 * u), Loc.F("Rahaa: {0} mk      Energia: {1} / {2}      Stamina: {3} / {4}", pc.money, pc.health, pc.maxHealth, Mathf.RoundToInt(pc.stamina), Mathf.RoundToInt(pc.maxStamina)), small);
        small.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x, y + 42 * u, pw, 40 * u), msg, small);
        small.normal.textColor = new Color(0.7f, 0.7f, 0.75f);
        GUI.Label(new Rect(panel.x, panel.yMax - 50 * u, pw, 40 * u), Loc.T("W/S valitse   ·   E osta   ·   Esc poistu"), small);
    }
}
