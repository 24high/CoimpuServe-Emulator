/*
 * Copyright 2026 Dennis Heine
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System;
using System.Collections.Generic;

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// Eine Seite, wie WinCIM sie anzeigt: eine Ueberschrift und eine Liste
    /// von Eintraegen. Ein Eintrag verweist ueber seine laufende Nummer auf
    /// eine Unterseite.
    /// </summary>
    public class HmiPage
    {
        public string Name;
        public string Title;
        public int PageId;

        /// <summary>Seite, zu der ein Text zurueckfuehrt.</summary>
        public string Parent;
        public readonly List<HmiItem> Items = new List<HmiItem>();

        /// <summary>Seitennamen der Eintraege, gleiche Reihenfolge wie Items.</summary>
        public readonly List<string> Targets = new List<string>();

        /// <summary>True, wenn die Seite Text zeigt und kein Menue ist.</summary>
        public bool IsArticle;

        /// <summary>Die Textzeilen eines Artikels, in der Reihenfolge der Eintraege.</summary>
        public readonly List<string> Lines = new List<string>();

        public HmiPage(string name, string title, int pageId)
        {
            Name = name;
            Title = title;
            PageId = pageId;
        }

        public HmiPage Add(string text, string targetPage)
        {
            Items.Add(new HmiItem(text));
            Targets.Add(targetPage);
            return this;
        }

        /// <summary>
        /// Experiment (env CHAT_GIDITEM): Eintrag mit explizitem Wire-Ziel
        /// (Item-Art-Bit 0x40). Der Client soll das GID-Ziel per Namen
        /// navigieren; Schema X-CSIRTC -> natives Chat-Department. Test, ob
        /// ein 0x40-Ziel eine Namens-Navigation ausloest. Siehe CB-PROTOKOLL.md.
        /// </summary>
        public HmiPage AddGid(string text, string gid)
        {
            Items.Add(new HmiItem(text, 0x40, gid));
            Targets.Add(gid);
            return this;
        }

        /// <summary>
        /// Macht aus der Seite einen Text. Der Emulator schickt dafuer einen
        /// Artikelkopf (0x28); den Text holt der Client danach selbst ab, mit
        /// 0x29 fuer das erste und 0x2A fuer jedes weitere Stueck. WinCIM
        /// oeffnet ein eigenes Textfenster mit Bildlaufleiste.
        ///
        /// Die Eintragsliste wird trotzdem gefuellt: Zeilen und Ziele halten
        /// die Seite auch dann brauchbar, wenn sie einmal als Menue geliefert
        /// werden soll.
        ///
        /// Der naheliegendere Weg ueber die Textliste (0x39) scheidet aus: das
        /// Zielobjekt im Client ist 99 Byte gross (ord251, 0x1276ba09), das
        /// Feld der Zeilenzeiger beginnt bei +0x5B. Es passen also genau zwei
        /// Zeiger hinein, ab der dritten Zeile schreibt 0x1276b023 hinter das
        /// Objekt und WinCIM stuerzt ab. Nachgemessen: drei Zeilen genuegen.
        /// </summary>
        public HmiPage Text(string parent, params string[] lines)
        {
            IsArticle = true;
            Parent = parent;
            foreach (string line in lines)
            {
                Lines.Add(line ?? "");
                Items.Add(new HmiItem(string.IsNullOrEmpty(line) ? " " : line));
                Targets.Add(parent);
            }
            return this;
        }
    }

    /// <summary>
    /// Eine Nachricht im Postfach. Absender, Datum, Betreff und der Rumpf als
    /// Zeilen. Die Post laeuft im Emulator ueber die HMI-Seitenschicht: der
    /// Client fragt HOM:MAILHMI an (Strom 1, Typ 0x24), bekommt eine
    /// Seitenbeschreibung mit einem Eintrag je Nachricht und holt den
    /// Nachrichtentext danach als gewoehnlichen Artikel.
    ///
    /// Gemessen am 28.08.2026: HOM:MAILHMI ist genau dann eine Seitenanfrage,
    /// wenn [conn+0x9c] != 2 - also ohne [Infoplex]-Abschnitt in CS3.ini.
    /// Der Infoplex-Zweig (0x1204e2b0) waere ein zweiter, eigener Zugang und
    /// fuehrt nicht ans Netz. Naeheres in HMI-PROTOKOLL.md.
    /// </summary>
    public class MailMessage
    {
        public string From;
        public string Date;
        public string Subject;
        public readonly List<string> Body = new List<string>();

        public MailMessage(string from, string date, string subject, params string[] body)
        {
            From = from;
            Date = date;
            Subject = subject;
            foreach (string line in body) Body.Add(line ?? "");
        }
    }

    /// <summary>
    /// Ein Forenbeitrag: Betreff, Verfasser, Datum und der Text als Zeilen.
    /// Beitraege haengen in einem Nachrichtenbrett eines Forums.
    /// </summary>
    public class ForumThread
    {
        public string Subject;
        public string Author;
        public string Date;
        public readonly List<string> Body = new List<string>();

        public ForumThread(string subject, string author, string date, params string[] body)
        {
            Subject = subject;
            Author = author;
            Date = date;
            foreach (string line in body) Body.Add(line ?? "");
        }
    }

    /// <summary>
    /// Ein Forum: Name, kurze Beschreibung und eine Liste von Beitraegen im
    /// Nachrichtenbrett. Wie die Post laufen Foren im Emulator ueber die
    /// HMI-Seitenschicht - gemessen: der Klick auf "Forums &amp; Communities"
    /// fragt schlicht die Seite CIS:FORUMS an (Strom 1, Typ 0x24). Es sind
    /// also gewoehnliche Seiten, keine host-definierten Formulare (die
    /// braeuchte FORMCB.DLL, siehe die Dienstsuche).
    /// </summary>
    public class Forum
    {
        public string Name;
        public string Description;
        public readonly List<ForumThread> Threads = new List<ForumThread>();

        public Forum(string name, string description)
        {
            Name = name;
            Description = description;
        }

        public Forum Post(ForumThread t) { Threads.Add(t); return this; }
    }

    /// <summary>
    /// Der Seitenbestand des Emulators. Bewusst schlicht gehalten: eine
    /// Zuordnung von Seitennamen auf Seiten, plus eine Ersatzseite fuer alles
    /// Unbekannte. Wer echte Inhalte anbinden will, ersetzt Lookup.
    /// </summary>
    public class HmiContent
    {
        private readonly Dictionary<string, HmiPage> _pages =
            new Dictionary<string, HmiPage>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Das Postfach. Wird beim Aufbau in Seiten uebersetzt.</summary>
        private readonly List<MailMessage> _mailbox = new List<MailMessage>();

        /// <summary>Die Foren. Werden beim Aufbau in Seiten uebersetzt.</summary>
        private readonly List<Forum> _forums = new List<Forum>();

        private int _nextId = 100;

        public string ServiceName { get { return "CIS"; } }
        public string Greeting { get { return "CompuServe Information Service"; } }
        public string HomePage { get { return "CIS:TOP"; } }

        public HmiContent()
        {
            BuildDefaultPages();
        }

        private HmiPage NewPage(string name, string title)
        {
            var p = new HmiPage(name, title, _nextId++);
            _pages[name] = p;
            return p;
        }

        /// <summary>Aktuelles Datum als Kopfzeile fuer Nachrichtenseiten.</summary>
        private static string DateStamp()
        {
            return DateTime.Now.ToString("dd.MM.yyyy");
        }

        /// <summary>
        /// Traegt eine Seite unter einem zweiten Namen ein. WinCIM kennt zwei
        /// Namensraeume: die Schaltflaechen der Oberflaeche fragen "CIS:..."
        /// an, das Adressfeld setzt "HOM:" vor das, was man eintippt.
        /// </summary>
        private void Alias(string name, string vorhanden)
        {
            HmiPage p;
            if (_pages.TryGetValue(vorhanden, out p)) _pages[name] = p;
        }

        private void BuildDefaultPages()
        {
            NewPage("CIS:TOP", "CompuServe")
                .Add("Was ist neu bei CompuServe", "CIS:NEWPAGE")
                .Add("Inhaltsverzeichnis", "CIS:CONTENTS")
                .Add("Nachrichten", "CIS:NEWS")
                .Add("Wetter", "CIS:WEATHER")
                .Add("Boerse und Finanzen", "CIS:FINANCE")
                .Add("Nachschlagewerke", "CIS:REFERENCE")
                .Add("Reise", "CIS:TRAVEL")
                .Add("Einkaufen (Electronic Mall)", "CIS:SHOP")
                .Add("Spiele und Unterhaltung", "CIS:GAMES")
                .Add("Chat", "CIS:CHAT")
                .Add("Foren", "CIS:FORUMS")
                .Add("Mitgliederverzeichnis", "CIS:MEMBER")
                .Add("Elektronische Post", "CIS:MAIL")
                .Add("Hilfe und Support", "CIS:HELP");

            NewPage("CIS:NEWPAGE", "Was ist neu")
                .Add("Der Emulator spricht HMI", "CIS:NEWPAGE/1")
                .Add("Sichere Anmeldung", "CIS:NEWPAGE/2")
                .Add("Post und Foren laufen", "CIS:NEWPAGE/3")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:NEWPAGE/1", "Der Emulator spricht HMI").Text("CIS:NEWPAGE",
                "Der Emulator beherrscht die vollstaendige Kette:",
                "  Anmeldung ueber das Secure Login Protocol",
                "  Terminalkennung und Betriebsartenaushandlung",
                "  CIS B Plus als Transport",
                "  HMI als Nachrichtenschicht",
                "Alles rekonstruiert aus CCTN240C.DLL und CS3COR.DLL.",
                "Doppelklick fuehrt zurueck.");

            NewPage("CIS:NEWPAGE/2", "Sichere Anmeldung").Text("CIS:NEWPAGE",
                "WinCIM meldet sich mit '/secure:1' an und erwartet",
                "das Secure Login Protocol:",
                "",
                "  Host   RA:  Zufallsblock des Hosts",
                "  Client RB:  Zufallsblock des Clients",
                "  Client UR:  Antwort des Benutzers",
                "  Host   HR:  Antwort des Hosts",
                "",
                "Der Schluessel ist die MD5-Summe des Passworts in",
                "Kleinbuchstaben, UTF-16 mit fuehrendem Nullbyte je Zeichen.",
                "Naeheres in SECURE-LOGIN.md.");

            NewPage("CIS:NEWPAGE/3", "Post und Foren laufen").Text("CIS:NEWPAGE",
                "Neu im Emulator:",
                "",
                "  Elektronische Post - Posteingang lesen, Nachrichten",
                "  oeffnen. Der Client fragt HOM:MAILHMI als Seite an.",
                "",
                "  Foren - Uebersicht, Nachrichtenbretter und Beitraege,",
                "  alles ueber die HMI-Seitenschicht.",
                "",
                "  Dienstsuche - Anfrage entschluesselt, Antwort im",
                "  dekodierten 0x22-Format.",
                "",
                "Alles gegen den echten WinCIM 3.0.2 geprueft.");

            // ---- Inhaltsverzeichnis: der Dienstkatalog ----
            NewPage("CIS:CONTENTS", "Inhaltsverzeichnis")
                .Add("Nachrichten und Wetter", "CIS:NEWS")
                .Add("Boerse und Finanzen", "CIS:FINANCE")
                .Add("Nachschlagewerke", "CIS:REFERENCE")
                .Add("Reise", "CIS:TRAVEL")
                .Add("Einkaufen (Electronic Mall)", "CIS:SHOP")
                .Add("Spiele und Unterhaltung", "CIS:GAMES")
                .Add("Chat", "CIS:CHAT")
                .Add("Foren und Gemeinschaften", "CIS:FORUMS")
                .Add("Mitgliederverzeichnis", "CIS:MEMBER")
                .Add("Elektronische Post", "CIS:MAIL")
                .Add("Hilfe und Support", "CIS:HELP")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            // ---- Nachrichten ----
            NewPage("CIS:NEWS", "Nachrichten")
                .Add("Schlagzeilen", "CIS:NEWS/1")
                .Add("Wirtschaft", "CIS:NEWS/2")
                .Add("Sport", "CIS:NEWS/3")
                .Add("Wissenschaft und Technik", "CIS:NEWS/4")
                .Add("Wetter", "CIS:WEATHER")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:NEWS/1", "Schlagzeilen").Text("CIS:NEWS",
                "SCHLAGZEILEN - " + DateStamp(),
                "",
                "  Emulator erreicht Meilenstein: Post und Foren",
                "  laufen erstmals vollstaendig ueber HMI.",
                "",
                "  Reverse Engineering von WinCIM 3.0.2 zeigt, wie",
                "  CompuServe seine Dienste 1996 ausgeliefert hat.",
                "",
                "  Hinweis: Dies sind Beispieltexte aus HmiContent.cs,",
                "  keine echten Nachrichten.");

            NewPage("CIS:NEWS/2", "Wirtschaft").Text("CIS:NEWS",
                "WIRTSCHAFT",
                "",
                "  Der Markt fuer Retro-Computing waechst weiter.",
                "  Emulatoren historischer Online-Dienste finden",
                "  ein wachsendes Publikum.",
                "",
                "  Boersenkurse: siehe Boerse und Finanzen (CIS:FINANCE).");

            NewPage("CIS:NEWS/3", "Sport").Text("CIS:NEWS",
                "SPORT",
                "",
                "  Keine aktuellen Ergebnisse hinterlegt.",
                "  Dieser Bereich ist ein Beispiel und laesst sich",
                "  in HmiContent.cs mit echten Daten fuellen.");

            NewPage("CIS:NEWS/4", "Wissenschaft und Technik").Text("CIS:NEWS",
                "WISSENSCHAFT UND TECHNIK",
                "",
                "  HMI (Host-Micro Interface) war das Protokoll, mit",
                "  dem WinCIM 3.x Seiten und Artikel darstellte - eine",
                "  binaere Schicht ueber CIS B Plus.",
                "",
                "  Der Emulator hat es vollstaendig rekonstruiert.");

            // ---- Wetter ----
            NewPage("CIS:WEATHER", "Wetter")
                .Add("Vorhersage Deutschland", "CIS:WEATHER/1")
                .Add("Vorhersage Europa", "CIS:WEATHER/2")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:WEATHER/1", "Vorhersage Deutschland").Text("CIS:WEATHER",
                "VORHERSAGE DEUTSCHLAND - Beispieldaten",
                "",
                "  Norden    wechselnd bewoelkt,  12 bis 16 Grad",
                "  Mitte     zeitweise Regen,     10 bis 15 Grad",
                "  Sueden    heiter,              14 bis 19 Grad");

            NewPage("CIS:WEATHER/2", "Vorhersage Europa").Text("CIS:WEATHER",
                "VORHERSAGE EUROPA - Beispieldaten",
                "",
                "  London     bedeckt,     11 Grad",
                "  Paris      heiter,      17 Grad",
                "  Rom        sonnig,      22 Grad",
                "  Stockholm  Schnee,       1 Grad");

            // ---- Boerse und Finanzen ----
            NewPage("CIS:FINANCE", "Boerse und Finanzen")
                .Add("Aktienkurse", "CIS:FINANCE/1")
                .Add("Waehrungen", "CIS:FINANCE/2")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:FINANCE/1", "Aktienkurse").Text("CIS:FINANCE",
                "AKTIENKURSE - Beispieldaten (Schlusskurse)",
                "",
                "  CSRV   CompuServe        29,50   +0,75",
                "  RETRO  Retro Computing   14,20   -0,10",
                "  WINE   Wine Systems      42,00   +1,25",
                "",
                "  Kurse sind erfunden und dienen nur der Anschauung.");

            NewPage("CIS:FINANCE/2", "Waehrungen").Text("CIS:FINANCE",
                "WAEHRUNGEN - Beispielkurse",
                "",
                "  1 USD  =  1,52 DM",
                "  1 GBP  =  2,35 DM",
                "  1 CHF  =  1,25 DM");

            // ---- Nachschlagewerke ----
            NewPage("CIS:REFERENCE", "Nachschlagewerke")
                .Add("Was ist CompuServe?", "CIS:REFERENCE/1")
                .Add("Kurzlexikon HMI", "CIS:REFERENCE/2")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:REFERENCE/1", "Was ist CompuServe?").Text("CIS:REFERENCE",
                "CompuServe Information Service (CIS)",
                "",
                "  1969 gegruendet, ab den 1980ern einer der grossen",
                "  kommerziellen Online-Dienste: Foren, Post, Nachrichten,",
                "  Datenbanken und Dateibibliotheken - erreichbar ueber",
                "  Einwahlknoten weltweit.",
                "",
                "  WinCIM war die grafische Zugangssoftware. Dieser",
                "  Emulator spricht ihr Protokoll nach.");

            NewPage("CIS:REFERENCE/2", "Kurzlexikon HMI").Text("CIS:REFERENCE",
                "KURZLEXIKON",
                "",
                "  HMI    Host-Micro Interface, die Nachrichtenschicht",
                "  B Plus CIS B Plus, das Rahmenprotokoll (DLE-Rahmen)",
                "  SLP    Secure Login Protocol",
                "  Seite  ein Menue oder Artikel, per Seitenname adressiert",
                "  Strom  Kanal innerhalb einer HMI-Sitzung");

            // ---- Reise ----
            NewPage("CIS:TRAVEL", "Reise")
                .Add("Fluginformationen", "CIS:TRAVEL/1")
                .Add("Reisetipps", "CIS:TRAVEL/2")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:TRAVEL/1", "Fluginformationen").Text("CIS:TRAVEL",
                "FLUGINFORMATIONEN - Beispiel",
                "",
                "  Die Flugauskunft ist im Emulator nicht angebunden.",
                "  Bei CompuServe lief sie ueber die Datenbank EAASY SABRE.");

            NewPage("CIS:TRAVEL/2", "Reisetipps").Text("CIS:TRAVEL",
                "REISETIPPS",
                "",
                "  Beispielinhalt. Hier standen bei CompuServe",
                "  Laenderinformationen und Reisefuehrer.");

            // ---- Einkaufen ----
            NewPage("CIS:SHOP", "Electronic Mall")
                .Add("Ueber die Electronic Mall", "CIS:SHOP/1")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:SHOP/1", "Electronic Mall").Text("CIS:SHOP",
                "ELECTRONIC MALL",
                "",
                "  CompuServes Online-Kaufhaus. Bestellungen liefen",
                "  ueber Formulare (FORMCB.DLL) - im Emulator nicht",
                "  umgesetzt, weil das Formularsystem eigene Bausteine",
                "  braucht. Dieser Text ist ein Platzhalter.");

            // ---- Spiele ----
            NewPage("CIS:GAMES", "Spiele und Unterhaltung")
                .Add("Ueber die Spiele", "CIS:GAMES/1")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:GAMES/1", "Spiele").Text("CIS:GAMES",
                "SPIELE UND UNTERHALTUNG",
                "",
                "  CompuServe bot Mehrspieler-Spiele wie 'You Guessed It!'",
                "  und Textabenteuer. Echtzeitspiele brauchen eigene",
                "  Stroeme und sind hier nicht umgesetzt.");

            // ---- Chat-Lobby (die Echtzeit-Unterhaltung selbst ist ein
            //      eigenes Protokoll und nicht umgesetzt; die Lobby ist eine
            //      gewoehnliche HMI-Seite und funktioniert). ----
            HmiPage chatMenu = NewPage("CIS:CHAT", "Chat")
                .Add("So funktioniert Chat", "CIS:CHAT/INFO")
                .Add("Raum: Allgemein", "CIS:CHAT/1")
                .Add("Raum: Technik", "CIS:CHAT/2")
                .Add("Raum: Retro-Computing", "CIS:CHAT/3")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");
            string gidItem = System.Environment.GetEnvironmentVariable("CHAT_GIDITEM");
            if (gidItem != null) chatMenu.AddGid("Nativer Chat (X-CSIRTC)", gidItem);

            NewPage("CIS:CHAT/INFO", "So funktioniert Chat").Text("CIS:CHAT",
                "CHAT (CB Simulator)",
                "",
                "  CompuServes Chat hiess CB Simulator - nach dem",
                "  CB-Funk, mit nummerierten 'Kanaelen'.",
                "",
                "  Die Echtzeit-Unterhaltung laeuft ueber einen eigenen",
                "  Datenstrom und ist im Emulator nicht umgesetzt. Diese",
                "  Lobby und die Raumliste sind gewoehnliche Seiten.");

            NewPage("CIS:CHAT/1", "Raum: Allgemein").Text("CIS:CHAT",
                "RAUM: ALLGEMEIN",
                "",
                "  Der Raum ist leer - Echtzeit-Chat ist nicht angebunden.",
                "  In HmiContent.cs laesst sich stattdessen ein Protokoll",
                "  frueherer Sitzungen anzeigen.");

            NewPage("CIS:CHAT/2", "Raum: Technik").Text("CIS:CHAT",
                "RAUM: TECHNIK",
                "",
                "  Kein aktiver Chat. Beispielraum.");

            NewPage("CIS:CHAT/3", "Raum: Retro-Computing").Text("CIS:CHAT",
                "RAUM: RETRO-COMPUTING",
                "",
                "  Kein aktiver Chat. Beispielraum.");

            // ---- Mitgliederverzeichnis (durchblaetterbar; die Volltext-
            //      suche ist der native 'Find'-Dialog). ----
            NewPage("CIS:MEMBER", "Mitgliederverzeichnis")
                .Add("Ueber das Verzeichnis", "CIS:MEMBER/INFO")
                .Add("Dennis Heine  [100016,2001]", "CIS:MEMBER/1")
                .Add("Emulatorteam  [70006,101]", "CIS:MEMBER/2")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:MEMBER/INFO", "Ueber das Verzeichnis").Text("CIS:MEMBER",
                "MITGLIEDERVERZEICHNIS",
                "",
                "  CompuServe-Nummern hatten die Form 7xxxx,xxxx.",
                "  Die Volltextsuche laeuft ueber den 'Find'-Dialog",
                "  (Strom 1, Typ 0x22); dieses Verzeichnis ist zum",
                "  Durchblaettern.");

            NewPage("CIS:MEMBER/1", "Dennis Heine").Text("CIS:MEMBER",
                "MITGLIED",
                "",
                "  Name:    Dennis Heine",
                "  Nummer:  100016,2001",
                "  Ort:     Deutschland",
                "  Interesse: Reverse Engineering, Emulatoren");

            NewPage("CIS:MEMBER/2", "Emulatorteam").Text("CIS:MEMBER",
                "MITGLIED",
                "",
                "  Name:    Emulatorteam",
                "  Nummer:  70006,101",
                "  Rolle:   Systemkonto des Emulators");

            // ---- Hilfe ----
            NewPage("CIS:HELP", "Hilfe und Support")
                .Add("Navigation", "CIS:HELP/1")
                .Add("Was funktioniert im Emulator?", "CIS:HELP/2")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:HELP/1", "Navigation").Text("CIS:HELP",
                "NAVIGATION",
                "",
                "  Doppelklick auf einen Eintrag oeffnet ihn.",
                "  'Zurueck'-Eintraege fuehren zum vorigen Menue.",
                "  Das Adressfeld oben springt Seiten direkt an, z.B.",
                "  NEWS, WEATHER, FORUMS, MAIL.");

            NewPage("CIS:HELP/2", "Was funktioniert im Emulator?").Text("CIS:HELP",
                "STAND DES EMULATORS",
                "",
                "  Umgesetzt (ueber HMI-Seiten, gegen WinCIM geprueft):",
                "    Anmeldung, Menues, Artikel",
                "    Post lesen, Foren lesen",
                "    Dienstsuche (Antwort im dekodierten Format)",
                "    Dienstkatalog: News, Wetter, Finanzen, Reference,",
                "    Reise, Shop, Spiele, Chat-Lobby, Verzeichnis, Hilfe",
                "",
                "  Nicht umgesetzt (native Fenster / Fremdprotokolle):",
                "    Post senden, Echtzeit-Chat, Internet-Browser,",
                "    Dateidownloads, Formular-Dienste (FORMCB).");

            NewPage("CIS:INTERNET", "Internet").Text("CIS:TOP",
                "INTERNET",
                "",
                "  Die Internet-Schaltflaeche oeffnet in WinCIM den",
                "  eingebauten Webbrowser - ein natives Fenster, das",
                "  nicht ueber die HMI-Seitenschicht laeuft und daher",
                "  nicht Teil des Emulators ist.");

            // Post- und Forenseiten bauen, BEVOR die Aliasse gesetzt werden:
            // Alias() traegt eine Seite nur unter zweitem Namen ein, wenn das
            // Ziel bereits existiert. Fehlen diese Aufrufe, faellt HOM:MAILHMI
            // (der Weg von "Send/Retrieve All Mail") auf die Fallback-Seite.
            BuildMailbox();
            BuildMailPages();
            BuildForums();
            BuildForumPages();

            // Das Adressfeld setzt "HOM:" vor den eingetippten Namen.
            Alias("HOM:MAILHMI", "CIS:MAIL");
            Alias("HOM:MAIL", "CIS:MAIL");
            Alias("HOM:FORUMS", "CIS:FORUMS");
            Alias("HOM:NEWS", "CIS:NEWS");
            Alias("HOM:WEATHER", "CIS:WEATHER");
            Alias("HOM:FINANCE", "CIS:FINANCE");
            Alias("HOM:REFERENCE", "CIS:REFERENCE");
            Alias("HOM:TRAVEL", "CIS:TRAVEL");
            Alias("HOM:SHOP", "CIS:SHOP");
            Alias("HOM:MALL", "CIS:SHOP");
            Alias("HOM:GAMES", "CIS:GAMES");
            Alias("HOM:CHAT", "CIS:CHAT");
            Alias("HOM:INTERNET", "CIS:INTERNET");
            Alias("HOM:MEMBER", "CIS:MEMBER");
            Alias("HOM:HELP", "CIS:HELP");
            Alias("HOM:CONTENTS", "CIS:CONTENTS");
            Alias("HOM:TOP", "CIS:TOP");
        }

        /// <summary>
        /// Fuellt das Postfach mit Beispielnachrichten. Wer echte Post
        /// anbinden will, ersetzt diese Methode - etwa durch das Einlesen
        /// eines Maildir oder einer Datenbank. Die Reihenfolge ist die
        /// Anzeigereihenfolge, neueste zuerst.
        /// </summary>
        private void BuildMailbox()
        {
            _mailbox.Add(new MailMessage(
                "CompuServe [70006,101]", "28.08.2026 10:15",
                "Willkommen im Emulator",
                "Hallo und willkommen zurueck bei CompuServe.",
                "",
                "Diese Nachricht liegt in Ihrem Postfach, damit Sie sehen,",
                "dass die elektronische Post im Emulator funktioniert. Die",
                "Post laeuft ueber die HMI-Seitenschicht: der Client fragt",
                "HOM:MAILHMI an, bekommt diese Liste und holt den Text jeder",
                "Nachricht als eigenen Artikel ab.",
                "",
                "Viel Vergnuegen beim Stoebern.",
                "",
                "  -- Das Emulatorteam"));

            _mailbox.Add(new MailMessage(
                "Dennis Heine [100016,2001]", "27.08.2026 21:40",
                "Sichere Anmeldung laeuft",
                "Kurze Rueckmeldung: die Anmeldung ueber das Secure Login",
                "Protocol steht, WinCIM geht sauber online und zeigt die",
                "Seiten aus HmiContent.cs.",
                "",
                "Als naechstes die Post - und die liegt jetzt vor dir.",
                "",
                "Gruss"));

            _mailbox.Add(new MailMessage(
                "CompuServe Mail System", "27.08.2026 08:00",
                "Ihre Verbindungsdaten",
                "Dies ist eine automatische Nachricht.",
                "",
                "Benutzernummer:  1234",
                "Dienst:          CompuServe Information Service",
                "Zugang:          HMI ueber CIS B Plus",
                "",
                "Bitte antworten Sie nicht auf diese Nachricht."));
        }

        /// <summary>
        /// Uebersetzt das Postfach in Seiten: eine Uebersichtsseite CIS:MAIL
        /// mit einem Eintrag je Nachricht, und je Nachricht eine Artikelseite
        /// CIS:MAIL/n mit Kopf und Rumpf.
        ///
        /// Der Eintragstext traegt Betreff und Absender, damit die Liste im
        /// Seitenfenster wie ein Posteingang aussieht. Die Art (Kind) 1 waehlt
        /// im Client ein anderes Symbol als das Standardsymbol 0 - so heben
        /// sich die Nachrichten von der Navigationszeile ab.
        /// </summary>
        private void BuildMailPages()
        {
            HmiPage inbox = NewPage("CIS:MAIL", "Posteingang");

            for (int i = 0; i < _mailbox.Count; i++)
            {
                MailMessage m = _mailbox[i];
                string pageName = "CIS:MAIL/" + (i + 1);

                // Eintrag in der Uebersicht: Betreff und Absender in einer
                // Zeile. Art 0 ist ein gewoehnlicher, per Doppelklick
                // waehlbarer Eintrag - gemessen: Art 1 rendert der Client als
                // nicht anwaehlbare blaue Beschriftung, der Doppelklick loest
                // dann kein 0x25 aus.
                inbox.Items.Add(new HmiItem(m.Subject + "  (" + m.From + ")", 0));
                inbox.Targets.Add(pageName);

                // Die Nachricht selbst als Artikel: Kopfzeilen und Rumpf.
                var lines = new List<string>
                {
                    "Von:     " + m.From,
                    "Datum:   " + m.Date,
                    "Betreff: " + m.Subject,
                    "".PadRight(52, '-'),
                    ""
                };
                lines.AddRange(m.Body);

                NewPage(pageName, m.Subject).Text("CIS:MAIL", lines.ToArray());
            }

            inbox.Add("Neue Nachricht verfassen", "CIS:MAIL/COMPOSE");
            inbox.Add("Zurueck zum Hauptmenue", "CIS:TOP");

            NewPage("CIS:MAIL/COMPOSE", "Nachricht verfassen").Text("CIS:MAIL",
                "Das Verfassen und Senden von Nachrichten laeuft im echten",
                "WinCIM ueber das native Postfenster (Reiter 'Create'), nicht",
                "ueber die HMI-Seitenschicht.",
                "",
                "Der Emulator zeigt eingehende Post; das Senden waere der",
                "naechste Schritt und braucht die Anbindung des nativen",
                "Postfensters, das ueber einen eigenen Weg schickt.");
        }

        /// <summary>
        /// Fuellt die Foren mit Beispielinhalt. Wer echte Foren anbinden will,
        /// ersetzt diese Methode. Jedes Forum hat ein Nachrichtenbrett mit
        /// ein paar Beitraegen.
        /// </summary>
        private void BuildForums()
        {
            var dev = new Forum("Emulator-Entwicklung",
                "Rund um den Nachbau von CompuServe unter wine.");
            dev.Post(new ForumThread(
                "Post laeuft ueber HMI", "Dennis Heine", "28.08.2026 22:10",
                "Kleiner Meilenstein: die elektronische Post ist umgesetzt.",
                "Sie laeuft nicht ueber Infoplex, sondern als gewoehnliche",
                "HMI-Seite - HOM:MAILHMI ist eine Seitenanfrage, gemessen am",
                "laufenden Client.",
                "",
                "Der Posteingang ist eine 0x27-Seite mit einem Eintrag je",
                "Nachricht, die Nachricht selbst ein Artikel.",
                "",
                "Foren gehen denselben Weg - dieser Beitrag ist der Beweis."));
            dev.Post(new ForumThread(
                "Re: Post laeuft ueber HMI", "Emulatorteam", "28.08.2026 23:05",
                "Sauber. Und die Textansicht bricht nur um, wenn die Folgezeile",
                "mit einem Leerzeichen beginnt - deshalb steht vor jeder Zeile",
                "eins. Sonst laeuft alles zusammen.",
                "",
                "Naechstes grosses Stueck: die Dienstsuche. Die braucht aber",
                "host-definierte Formulare (FORMCB.DLL), das ist ein eigenes",
                "Kapitel."));
            dev.Post(new ForumThread(
                "Sequenznummern getrennt je Richtung", "Dennis Heine", "27.08.2026 14:30",
                "Zur Erinnerung, weil es Wochen gekostet hat: die B+-Sequenz-",
                "zaehler laufen getrennt je Richtung. Wer den Sendezaehler aus",
                "der zuletzt empfangenen Nummer ableitet, landet in einer",
                "Endlosschleife aus NAKs.",
                "",
                "Das war der Fehler hinter 'Accessing service. Please wait...'."));
            _forums.Add(dev);

            var tech = new Forum("Technik-Forum",
                "Reverse Engineering, wine, alte Windows-Software.");
            tech.Post(new ForumThread(
                "winedbg braucht ein Terminal", "Dennis Heine", "28.08.2026 16:00",
                "Falls jemand WinCIM unter wine vermessen will: winedbg nimmt",
                "ueber eine Pipe zwar Befehle an, antwortet aber nie. Man",
                "braucht ein Pseudoterminal (script -c winedbg) und muss Zeilen",
                "mit Wagenruecklauf abschliessen.",
                "",
                "Und ptrace_scope muss nicht auf 0 - wine setzt PR_SET_PTRACER."));
            tech.Post(new ForumThread(
                "Xephyr statt Benutzerbildschirm", "Emulatorteam", "28.08.2026 16:20",
                "Zum Klicken im Client nie den echten Bildschirm nehmen, wenn",
                "jemand daran arbeitet. Ein Xephyr :99 gibt einen eigenen",
                "Bildschirm; darin wine und ein kleiner Fenstermanager, sonst",
                "zeichnen sich Dialoge nicht."));
            _forums.Add(tech);

            var welcome = new Forum("Willkommen",
                "Ein einfaches Forum zum Ausprobieren.");
            welcome.Post(new ForumThread(
                "Herzlich willkommen", "CompuServe", "27.08.2026 08:00",
                "Willkommen in den Foren des Emulators.",
                "",
                "Doppelklick auf einen Beitrag oeffnet ihn als Textfenster mit",
                "Bildlaufleiste. Ueber 'Zurueck' geht es zur Beitragsliste, von",
                "dort zur Forenuebersicht."));
            _forums.Add(welcome);
        }

        /// <summary>
        /// Uebersetzt die Foren in Seiten:
        ///   CIS:FORUMS            Uebersicht, ein Eintrag je Forum
        ///   CIS:FORUMS/f          ein Forum: Nachrichtenbrett, Bibliothek, Info
        ///   CIS:FORUMS/f/MSG      Beitragsliste, ein Eintrag je Beitrag
        ///   CIS:FORUMS/f/MSG/n    ein Beitrag als Artikel
        ///   CIS:FORUMS/f/LIB      Bibliothek (Hinweis - Dateien nicht modelliert)
        ///   CIS:FORUMS/f/INFO     Beschreibung des Forums als Artikel
        /// </summary>
        private void BuildForumPages()
        {
            HmiPage overview = NewPage("CIS:FORUMS", "Foren");

            for (int f = 0; f < _forums.Count; f++)
            {
                Forum forum = _forums[f];
                string fp = "CIS:FORUMS/" + (f + 1);

                overview.Add(forum.Name, fp);

                // Das Forum selbst: Nachrichtenbrett, Bibliothek, Info, zurueck.
                HmiPage forumPage = NewPage(fp, forum.Name)
                    .Add("Nachrichtenbrett (" + forum.Threads.Count + " Beitraege)", fp + "/MSG")
                    .Add("Bibliothek", fp + "/LIB")
                    .Add("Ueber dieses Forum", fp + "/INFO")
                    .Add("Zurueck zur Forenuebersicht", "CIS:FORUMS");

                // Das Nachrichtenbrett: ein Eintrag je Beitrag.
                HmiPage board = NewPage(fp + "/MSG", forum.Name + " - Nachrichtenbrett");
                for (int i = 0; i < forum.Threads.Count; i++)
                {
                    ForumThread t = forum.Threads[i];
                    string tp = fp + "/MSG/" + (i + 1);
                    board.Add(t.Subject + "  (" + t.Author + ")", tp);

                    var lines = new List<string>
                    {
                        "Forum:    " + forum.Name,
                        "Von:      " + t.Author,
                        "Datum:    " + t.Date,
                        "Betreff:  " + t.Subject,
                        "".PadRight(52, '-'),
                        ""
                    };
                    lines.AddRange(t.Body);
                    NewPage(tp, t.Subject).Text(fp + "/MSG", lines.ToArray());
                }
                board.Add("Zurueck zum Forum", fp);

                NewPage(fp + "/LIB", forum.Name + " - Bibliothek").Text(fp,
                    "Die Dateibibliothek dieses Forums ist im Emulator nicht",
                    "hinterlegt.",
                    "",
                    "Dateibibliotheken liefen bei CompuServe ueber die",
                    "Dateiuebertragung (eigene Stroeme), die der Emulator noch",
                    "nicht bedient. Das Nachrichtenbrett funktioniert.");

                NewPage(fp + "/INFO", "Ueber " + forum.Name).Text(fp,
                    forum.Name,
                    "",
                    forum.Description,
                    "",
                    "Beitraege: " + forum.Threads.Count);
            }

            overview.Add("Zurueck zum Hauptmenue", "CIS:TOP");
        }

        /// <summary>
        /// Sucht eine Seite. Unbekannte Namen bekommen eine erzeugte Seite,
        /// damit der Client nie ins Leere laeuft - ein Nullzeiger oder ein
        /// leerer Name bringt WinCIM zum Absturz.
        /// </summary>
        public HmiPage Lookup(string name)
        {
            if (string.IsNullOrEmpty(name)) name = HomePage;

            HmiPage page;
            if (_pages.TryGetValue(name, out page)) return page;

            page = NewPage(name, name)
                .Add("Dieser Dienst ist im Emulator nicht hinterlegt", "CIS:TOP")
                .Add("Zurueck zum Hauptmenue", "CIS:TOP");
            return page;
        }

        /// <summary>
        /// Sucht Dienste/Seiten zum Suchbegriff der Dienstsuche ("Find").
        /// Liefert Paare (Titel, Seitenname), die als Suchergebnis 0x22 an den
        /// Client gehen. Trifft der Begriff nichts, kommt eine leere Liste -
        /// WinCIM meldet dann "keine Treffer".
        /// </summary>
        public List<KeyValuePair<string, string>> FindServices(string query)
        {
            var hits = new List<KeyValuePair<string, string>>();
            string q = (query ?? "").Trim().ToLowerInvariant();
            if (q.Length == 0) return hits;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in _pages)
            {
                HmiPage p = kv.Value;
                if (!seen.Add(p.Name)) continue;   // Aliase nicht doppelt
                bool match = p.Name.ToLowerInvariant().Contains(q) ||
                             (p.Title != null && p.Title.ToLowerInvariant().Contains(q));
                if (match)
                {
                    hits.Add(new KeyValuePair<string, string>(p.Title ?? p.Name, p.Name));
                    // Auf so viele Treffer begrenzen, wie sicher in ein
                    // B+-Paket passen (die 0x23-Antwort ist eine einzige
                    // Nachricht, nicht blaetterbar).
                    if (hits.Count >= 12) break;
                }
            }
            return hits;
        }

        /// <summary>Folgt dem Eintrag mit der angegebenen Nummer (ab 1).</summary>
        /// <summary>
        /// Die Raeume des CB-Simulators (Chat). Der native Chat laeuft nicht
        /// ueber HMI-Seiten, sondern ueber den eigenen Protokollstrom 8; dort
        /// fragt der Client die Raumliste mit 0xEF an. Siehe CB-PROTOKOLL.md.
        /// </summary>
        public readonly List<string> ChatRooms = new List<string>
        {
            "Allgemein", "Technik", "Retro-Computing"
        };

        public HmiPage Follow(string pageName, int index)
        {
            HmiPage page = Lookup(pageName);
            if (index >= 1 && index <= page.Targets.Count)
                return Lookup(page.Targets[index - 1]);
            return page;
        }
    }
}
