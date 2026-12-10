using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pelin tekstit ja kielivalinta. Tekstit kirjoitetaan koodiin ja sceneen suomeksi;
/// tästä taulukosta haetaan englanninkielinen vastine, kun kieli on English.
/// Jos käännöstä ei ole, näytetään suomenkielinen teksti.
/// Uusi teksti: kirjoita se suomeksi ja lisää rivi { "suomeksi", "in English" } alle.
/// </summary>
public static class Loc
{
    public enum Lang { Suomi, English }

    static Lang? current;
    public static Lang Current
    {
        get
        {
            if (current == null) current = (Lang)PlayerPrefs.GetInt("kieli", 0);
            return current.Value;
        }
        set { current = value; PlayerPrefs.SetInt("kieli", (int)value); PlayerPrefs.Save(); }
    }

    public static void Toggle() => Current = Current == Lang.Suomi ? Lang.English : Lang.Suomi;

    /// Palauttaa tekstin valitulla kielellä.
    public static string T(string fi)
    {
        if (fi == "Skettari") return Current == Lang.Suomi ? "Skeittari" : "Skater";   // vihun sisäinen nimi on Skettari (scenet ja koodi); näkyvä nimi oikein kirjoitettuna
        if (string.IsNullOrEmpty(fi) || Current == Lang.Suomi) return fi;
        return En.TryGetValue(fi, out string en) ? en : fi;
    }

    /// Kuten T, mutta täyttää {0}, {1}... -kohdat.
    public static string F(string fi, params object[] args) => string.Format(T(fi), args);

    static readonly Dictionary<string, string> En = new Dictionary<string, string>
    {
        { "Suutele Auroraa", "Kiss Aurora" },
        // Työmaaukko (katujen kävelijä)
        { "Nää sekopäät ryöstelee ja riehuu täällä ihan vapaasti. Minkä takia täsä vielä verojakin maksetaan.", "These lunatics rob and rampage around here totally unchecked. Why are we even paying taxes?" },
        { "On tämä saatana työmaa.", "This damn place is one hell of a construction site." },
        // Nainen (katujen kävelijä)
        { "Mul on uudet ripset, eiks oo kauniit?", "I got new lashes, aren't they pretty?" }, { "Voi kiitos, hihihi.", "Oh, thank you, hehehe." }, { "Haista paska sitten.", "Well, piss off then." },
        { "Pysytään positiivisena.", "Let's stay positive." }, { "Looking good.", "Looking good." }, { "Täytyy mennä... moi!", "Gotta go... bye!" }, { "Kauhee kiire himaan.", "I'm in such a rush to get home." },
        { "Kyllä", "Yes" }, { "No ei ees huomaa", "Can't even tell" },
        { "Vittu onneksi on perjantai, lähen samperiin bisselle.", "Damn, thank God it's Friday. I'm off to the bar for a beer." },
        { "Se o vähä komssii komssaa tää homma nyt.", "This whole thing is kind of so-so right now." },
        // Vegasin juoni (valikko 436)
        { "Puhu Violetille", "Talk to Violet" }, { "Puhu Candille", "Talk to Candi" }, { "Selvä", "OK" }, { "Seuraava", "Next" },
        { "{hero}! Sinä teit sen! Siskoni on turvassa, ja Donin suunnitelma meni myttyyn.", "{hero}! You did it! My sister is safe, and Don's plan fell apart." },
        { "En tiedä, miten voisin ikinä kiittää sinua tarpeeksi…", "I don't know how I could ever thank you enough…" },
        { "Ota nämä: 1000 markkaa ja tämä tasku. Siihen mahtuu yksi eväs lisää. Kiitos, {hero}!", "Take these: 1000 marks and this pocket. It fits one more snack. Thank you, {hero}!" },
        { "Kiitos vielä kerran, {hero}. Candi tuolla halusi jutella kanssasi.", "Thanks again, {hero}. Candi over there wanted to talk to you." },
        { "UUSI TASKU: 3 EVÄSPAIKKAA", "NEW POCKET: 3 SNACK SLOTS" },
        { "Hei {hero}, Shadow Inn on jengin hallinnassa, eikä siitä pääse ohi. Voisitko auttaa? Minun pitäisi päästä siskoni luo…", "Hey {hero}, the gang controls the Shadow Inn and there's no way past it. Could you help? I need to get to my sister…" },
        { "Siellä on jengin päämaja. Sieltä hallitaan koko Vegasin rikollisuutta. Motelli on kadulla, työmaan ja konttorin takana.", "That's the gang's headquarters. All the crime in Vegas is run from there. The motel is on the street, past the construction site and the office." },
        { "Ole varovainen Shadow Innissä, {hero}. Siellä on paljon jengiläisiä.", "Be careful at the Shadow Inn, {hero}. There are a lot of gang members there." },
        { "Mene motellille", "Go to the motel" }, { "Shadow Inn on kadulla työmaan ja konttorin takana", "The Shadow Inn is on the street past the construction site and the office" },
        { "Piha tyhjä", "Yard cleared" }, { "Mene huoneeseen 203 (yläkerta)", "Go to room 203 (upstairs)" },
        { "Kassakaapin avain", "Safe key" }, { "KASSAKAAPIN AVAIN", "SAFE KEY" }, 
        { "Ota koru", "Take the necklace" }, { "Ota takki", "Take the jacket" }, { "Chrissyn koru", "Chrissy's necklace" }, { "Rexin takki", "Rex's jacket" },
        { "Sängyllä on Chrissyn hopeinen koru, ketju katkennut. Hän oli täällä, mutta ei enää.", "Chrissy's silver necklace lies on the bed, the chain broken. She was here, but not anymore." },
        { "Sängylle on heitetty Rexin nahkatakki. Taskussa ei ole mitään. Heidät on viety täältä.", "Rex's leather jacket has been tossed on the bed. The pockets are empty. They have been taken away from here." },
        { "Avaa kassakaappi", "Open the safe" }, { "Kassakaappi on tyhjä.", "The safe is empty." },
        { "Kassakaappi on lukossa. Avain on jollakin jengiläisellä.", "The safe is locked. One of the gang members has the key." },
        { "Ovi on lukossa. Pihalla on vielä jengiläisiä.", "The door is locked. There are still gang members in the yard." },
        { "Tarvitset lipun illan otteluun.", "You need a ticket to tonight's fight." }, { "MUURIN LIPPU", "WALL TICKET" },
        { "Tasku on täynnä: siihen mahtuu kolme evästä ja Bööni.", "Your pocket is full: it holds three snacks and a Bööni." },
        { "Poistu baarista", "Leave the bar" }, { "Poistutko baarista? Peli päättyy ja lopputekstit alkavat.", "Leave the bar? The game ends and the credits roll." },
        { "Äitini ei uskalla mennä mellakoiden takia pyykkituvalle. Voisitko kenties auttaa?", "My mom is too scared to go to the laundry room because of the riots. Could you maybe help?" },
        { "Tottakai, kerro mitä pitää tehdä.", "Of course, tell me what to do." },
        { "Joku toinen kerta, on vähän kiire.", "Some other time, I'm in a bit of a hurry." },
        { "…jeps.", "…yep." },
        { "Dinan äiti", "Dina's mom" }, { "Puhu Dinan äidille", "Talk to Dina's mom" },
        { "Voi kiitos, kultaseni! Sinä ajoit ne roistot pois.", "Oh thank you, dear! You drove those thugs away." },
        { "Dina kertoi, että tuntee yhden kunnollisen pojan. Hän oli oikeassa.", "Dina said she knows one decent young man. She was right." },
        { "Tässä, ota tämä onnenamuletti. Se on kulkenut suvussamme sukupolvia.", "Here, take this lucky amulet. It has been in our family for generations." },
        { "Se tuo onnea: viholliset pudottavat isoja rahanippuja useammin. (Onnenamuletti saatu!)", "It brings luck: enemies drop big wads of cash more often. (Lucky amulet received!)" },
        { "Pyykit pyörivät taas rauhassa. Kiitos vielä, kultaseni!", "The laundry is spinning in peace again. Thanks once more, dear!" },
        { "Mahtavaa, olet niin huippu tyyppi Rocco! Äitini kerrostalon pyykkitupa on jengiläisten vallassa. Jos saisit heidät häädettyä sieltä? Osoite on Bricktown Ave 13, tiedätkö missä se on?", "Awesome, you're such a great guy, Rocco! The laundry room in my mom's building has been taken over by gang members. Could you drive them out? The address is 13 Bricktown Ave, do you know where that is?" },
        { "Tiedän, asun siellä! Tarkistan pyykkituvan heti, minulla ei tosin ole avainta sinne…", "I know it, I live there! I'll check the laundry room right away, though I don't have a key…" },
        { "Tässä on avain sinne. Kiitos tosi paljon!", "Here's the key. Thanks so much!" },
        { "Pyykkitupa on sinun käsissäsi. Avain on sinulla, Bricktown Ave 13. Kiitos jo etukäteen!", "The laundry room is in your hands. You have the key, 13 Bricktown Ave. Thanks in advance!" },
        { "Katso TV", "Watch TV" }, { "Hissi", "Elevator" }, { "Valitse kerros", "Select floor" }, { "täällä", "here" }, { "lukossa", "locked" }, { "Kellarin hissipainike ei toimi.", "The basement button does not work." },
        { "Vapauta olio", "Release beast" }, { "Jätä olio rauhaan", "Leave the beast" }, { "Vapautetaanko olio?", "Release the beast?" }, { "Robotti on liian vahva! Vapauta olio ovesta.", "The robot is too strong! Release the beast from the door." }, { "Kuuluu jytinää ja karjuntaa oven takaa...", "Thuds and roars come from behind the door..." },
        // --- Valikot ---
        { "Aloita peli", "Start game" }, { "Aloita raksalta", "Start at the construction site" }, { "Pelaajia", "Players" }, { "FPS-laskuri", "FPS counter" }, { "Ohjaus", "Controls" }, { "OHJAUS", "CONTROLS" }, { "Pelaaja", "Player" },
        { "Lyönti", "Punch" }, { "Potku", "Kick" }, { "Hyppy", "Jump" }, { "Juoksu", "Run" }, { "Juoksu (pidä pohjassa)", "Run (hold)" },
        { "Tornado", "Tornado" }, { "Tuulimylly", "Windmill" }, { "Kärrynpyörä", "Cartwheel" }, { "Pusku", "Shove" }, { "Toiminto", "Action" },
        { "Toiminto / poiminta", "Action / pick up" }, { "Heitto", "Throw" }, { "Vastaheitto / heitto", "Counter / throw" }, { "Suojaus", "Block" },
        { "Liiku", "Move" }, { "Tauko", "Pause" }, { "Palauta oletukset", "Restore defaults" },
        { "Nappi 1", "Button 1" }, { "Nappi 2", "Button 2" }, { "Nappi 3", "Button 3" }, { "Nappi 4", "Button 4" },
        { "Vasen olkanappi", "Left shoulder" }, { "Oikea olkanappi", "Right shoulder" }, { "Vasen liipaisin", "Left trigger" }, { "Oikea liipaisin", "Right trigger" },
        { "Vasen tikku (paina)", "Left stick (press)" }, { "Oikea tikku (paina)", "Right stick (press)" },
        { "Päät yhteen", "Heads together" },
        { "Paina uutta nappia ohjaimella   Esc / Start = peru", "Press the new button on the controller   Esc / Start = cancel" },
        { "Ohjainta ei löydy: kytke ohjain ja yritä uudelleen", "No controller found: connect one and try again" },
        { "Ylös / alas valitse   Enter / A muuta nappi   Esc / B takaisin", "Up / down select   Enter / A change button   Esc / B back" }, { "Ääni", "Audio" }, { "Peli", "Game" }, { "ÄÄNI", "AUDIO" }, { "PELI", "GAME" }, { "Pääääni", "Master volume" }, { "Tehosteet", "Effects" }, { "Näyttötila", "Display mode" },
        { "Reunaton ikkuna", "Borderless window" }, { "Ikkuna", "Windowed" }, { "FPS-raja", "FPS limit" }, { "Rajaton", "Unlimited" },
        { "Kirkkaus", "Brightness" }, { "Ruudun tärinä", "Screen shake" }, { "Pidä E: nosta", "Hold E: revive" }, { "Molempien pelaajien pitää olla oven luona.", "Both players must be at the door." }, { "Asetukset", "Options" }, { "Tekijät", "Credits" }, { "Lopeta", "Quit" },
        { "Helppo", "Easy" }, { "Normaali", "Normal" }, { "Vaikea", "Hard" }, { "Takaisin", "Back" },
        { "Jatka", "Resume" }, { "Jatka peliä", "Continue" }, { "Uusi peli", "New game" }, { "Kentän alkuun", "Restart level" }, { "PELI TALLENNETTU", "GAME SAVED" }, { "Aloita alusta", "Restart" }, { "Päävalikkoon", "Main menu" }, { "Lopeta peli", "Quit game" },
        { "Kyllä, lopeta", "Yes, quit" }, { "Ei", "No" }, { "Lopetetaanko peli?", "Quit the game?" },
        { "Äänet", "Sound" }, { "Musiikki", "Music" }, { "Koko näyttö", "Fullscreen" }, { "Päällä", "On" }, { "Pois", "Off" },
        { "Resoluutio", "Resolution" }, { "Kieli", "Language" }, { "Vaikeustaso", "Difficulty" },
        { "TAUKO", "PAUSED" }, { "ASETUKSET", "OPTIONS" }, { "Valitse vaikeustaso", "Choose difficulty" }, { "Valitse hahmo", "Choose your fighter" },
        { "Viholliset lyövät heikommin, iskusi tehoavat enemmän. Energiaa 250.", "Enemies hit softer, your hits land harder. 250 energy." },
        { "Tasapainoinen haaste. Energiaa 200.", "A balanced challenge. 200 energy." },
        { "Viholliset lyövät kovempaa ja kestävät enemmän. Energiaa 150.", "Enemies hit harder and take more. 150 energy." },
        { "Ylös / alas valitse   Vasen / oikea säädä   Enter / A muuta   Esc / B takaisin", "Up / down select   Left / right adjust   Enter / A change   Esc / B back" },
        { "Ylös / alas valitse   Enter / A hyväksy   Esc / B takaisin", "Up / down select   Enter / A confirm   Esc / B back" },
        { "Enter / A / Esc takaisin", "Enter / A / Esc back" },
        { "Lopeta tanssi", "Stop dancing" },
        // --- HUD ---
        { "PELAAJA", "PLAYER" },
        { "Enter = uusi peli", "Press Enter to play again" },
        { "Kieli: Suomi", "Language: English" },

        // --- Viholliset ---
        { "Kovis", "Kovis" },
        { "Punkkari", "Punk" },

        // --- Ovet ---
        { "Mene sisään", "Go inside" },
        { "Mene S-Clubiin", "Enter S-Club" },
        { "Mene baariin", "Enter the bar" },
        { "Mene pokerihuoneeseen", "Enter the poker room" },
        { "Takaisin baariin", "Back to the bar" },
        { "Ulos kadulle", "Back to the street" },
        { "Kiipeä katolle", "Climb to the roof" },
        { "Nouse pyörän selkään", "Get on the bike" },
        { "Laskeudu kujalle", "Climb down to the alley" },
        { "Valtatie", "Highway" },
        { "Nouse pyörän selästä", "Get off the bike" },
        { "Laskeudu kadulle", "Climb down to the street" },

        // --- Baaritiski ---
        { "S-CLUB  BAARI", "S-CLUB  BAR" },
        { "Baaritiski", "Bar counter" },
        { "Puhu Sohville", "Talk to Sohvi" },
        { "Anna otsapanta amatsonille", "Give the headband to the Amazon" },
        { "Amatsoni liittyi seuraasi!", "The Amazon joined you!" },
        { "Suukko amatsonille (hän imee elämääsi)", "Kiss the Amazon (she drains your life)" },
        { "Lopeta suudelma", "Stop kissing" },
        { "Mitä saisi olla?", "What'll it be?" },
        { "Energia on jo täynnä.", "You're already at full health." },
        { "Ei riitä markat!", "Not enough markka!" },
        { "{0}: +{1} energiaa. {2}", "{0}: +{1} health. {2}" },
        { "{0}: +{1} energiaa, +{3} staminaa. {2}", "{0}: +{1} health, +{3} stamina. {2}" },
        { "Rahaa: {0} mk      Energia: {1} / {2}", "Money: {0} mk      Health: {1} / {2}" },
        { "Rahaa: {0} mk      Energia: {1} / {2}      Stamina: {3} / {4}", "Money: {0} mk      Health: {1} / {2}      Stamina: {3} / {4}" },
        { "W/S valitse   ·   E osta   ·   Esc poistu", "W/S select   ·   E buy   ·   Esc leave" },
        { "TÄYSI", "FULL" },

        // --- Tuotteet ---
        { "Sipsipussi", "Chips" },
        { "Rapsakka.", "Crunchy." },
        { "Grillimakkara", "Makkara (grilled sausage)" },
        { "Sinapilla.", "With mustard." },
        { "Lonkero", "Lonkero (long drink)" },
        { "Kylmä ja kirpeä.", "Cold and fizzy." },
        { "Makkaraperunat", "Makkaraperunat (sausage & fries)" },
        { "Kunnon annos.", "A proper meal." },
        { "Tuoppi", "Pint of beer" },
        { "Hanasta.", "Straight from the tap." },
        { "Kossupaukku", "Kossu shot (Finnish vodka)" },
        { "Tarjoa bändille kossupaukku", "Buy the band a Kossu shot" }, { "Ei tarpeeksi rahaa kossupaukkuun", "Not enough money for a shot" }, { "Kippis!", "Cheers!" },
        { "Täydet voimat!", "Full power!" },
        { "Rommi", "Rum" },
        { "Merimieskänni!", "Sailor's bender!" },
        { "MERIMIESKÄNNI", "SAILOR'S BENDER" },
        { "PÄRINÄ!", "BUZZ!" },
        { "Bööni", "Bööni coffee" },
        { "Juo Bööni", "Drink Bööni" },
        { "BÖÖNI TASKUUN", "BÖÖNI IN POCKET" },
        { "Taskuun pahan päivän varalle.", "For a rainy day." },
        { "Taskussa on jo Bööni.", "You already have a Bööni." },
        { "Bööni taskuun. Juo: pidä E / toimintanappi pohjassa tai taukovalikosta.", "Bööni in pocket. Drink: hold E / action button, or from the pause menu." },
        { "PÄRINÄ", "BUZZ" },
    };
}
