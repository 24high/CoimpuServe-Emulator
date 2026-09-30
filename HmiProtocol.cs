using System;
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
using System.Text;

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// Host-Micro Interface - die Nachrichtenschicht oberhalb von B Plus.
    /// Eine Nachricht besteht aus einem Stromkennzeichen, einem Typ und
    /// typabhaengigen Feldern:
    ///
    ///   'L' &lt;strom&gt; &lt;typ&gt; &lt;felder...&gt;
    ///
    /// Das fuehrende 'L' ist die B+-Paketart. Strom und Typ landen im Client
    /// bei conn+0x22 und conn+0x23; die Feldleser stehen in CCTN240C.DLL:
    /// 0x12769141 Byte, 0x12769191 Wort, 0x12769259 24-Bit, 0x127692a1
    /// Zeichenkette, 0x12769209 Varint, 0x127693b3 Datum/Uhrzeit.
    ///
    /// Ganz wichtig: Ein leerer Text liefert im Client einen Nullzeiger
    /// (0x127692a1 gibt bei Laenge 0 NULL zurueck). CS3COR.DLL haengt an
    /// solche Zeichenketten ungeprueft ein ":" an - ein leerer Seitenname
    /// laesst WinCIM also abstuerzen. Deshalb nie leere Pflichttexte senden.
    /// </summary>
    public static class Hmi
    {
        // Typen, die der Client sendet (StartMessage-Aufrufe in CCTN240C).
        public const byte TypeAck = 0x01;   // Quittung, traegt den quittierten Typ
        public const byte TypeStatus = 0x09;   // Statusmeldung
        public const byte TypeSession = 0x0B;   // Sitzungsanfrage, will Quittung
        public const byte TypeKeepAlive = 0x0F;   // Lebenszeichen, will Quittung
        public const byte TypeOpen = 0x20;   // Sitzung oeffnen  -> Antwort 0x21
        public const byte TypeOpenReply = 0x21;
        public const byte TypeFind = 0x22;   // Dienstsuche-Anfrage (Client -> Host)
        public const byte TypeFindReply = 0x23;   // Dienstsuche-Antwort (Host -> Client)
        public const byte TypeGetPage = 0x24;   // Seite anfordern  -> Antwort 0x27
        public const byte TypeSelect = 0x25;   // Eintrag waehlen  -> Antwort 0x27
        public const byte TypePage = 0x27;   // Seitenbeschreibung
        public const byte TypeGetItems = 0x34;   // Eintraege nachladen -> Antwort 0x35
        public const byte TypeItems = 0x35;
        public const byte TypeTextList = 0x39;   // Titel und Textzeilen
        public const byte TypeArticle = 0x28;   // Artikelkopf -> Client holt Text
        public const byte TypeTextFirst = 0x29;   // Client: erstes Textstueck
        public const byte TypeTextNext = 0x2A;   // Client: naechstes Textstueck
        public const byte TypeTextData = 0x04;   // Host: Textstueck
        public const byte TypeTextEnd = 0x2B;   // Host: Text zu Ende
        public const byte TypeLookup = 0x0D;   // Client: Dienste nachschlagen
        public const byte TypeLookupReply = 0x0E;   // Host: Antwort darauf
        public const byte TypeLogoff = 0x07;   // Client: Abmelden

        // --- Feldschreiber ---------------------------------------------------

        /// <summary>Baut die Felder einer HMI-Nachricht zusammen.</summary>
        public sealed class Writer
        {
            private readonly List<byte> _b = new List<byte>();

            public Writer Byte(int v) { _b.Add((byte)(v & 0xFF)); return this; }

            /// <summary>16 Bit, niederwertiges Byte zuerst (0x12769191).</summary>
            public Writer Word(int v)
            {
                _b.Add((byte)(v & 0xFF));
                _b.Add((byte)((v >> 8) & 0xFF));
                return this;
            }

            /// <summary>24 Bit, niederwertiges Byte zuerst (0x12769259).</summary>
            public Writer Triple(int v)
            {
                _b.Add((byte)(v & 0xFF));
                _b.Add((byte)((v >> 8) & 0xFF));
                _b.Add((byte)((v >> 16) & 0xFF));
                return this;
            }

            /// <summary>
            /// 7-Bit-Varint (0x12769209): ist Bit 7 des ersten Bytes gesetzt,
            /// folgt ein zweites, das die oberen Bits liefert.
            /// </summary>
            public Writer Varint(int v)
            {
                if (v < 0x80) { _b.Add((byte)v); return this; }
                _b.Add((byte)(0x80 | (v & 0x7F)));
                _b.Add((byte)((v >> 7) & 0xFF));
                return this;
            }

            /// <summary>Nullterminierte Zeichenkette (0x127692a1).</summary>
            public Writer Str(string s)
            {
                if (s == null) s = "";
                foreach (byte b in Encoding.GetEncoding(28591).GetBytes(s)) _b.Add(b);
                _b.Add(0);
                return this;
            }

            /// <summary>
            /// Datum und Uhrzeit als zwei 16-Bit-Woerter im DOS-Format
            /// (0x127693b3): Tag/Monat/Jahr, dann Sekunde/Minute/Stunde.
            /// </summary>
            public Writer DateTimeField(DateTime t)
            {
                int w1 = (t.Day & 0x1F) | ((t.Month & 0x3F) << 5) | ((Math.Max(0, t.Year - 1980) & 0x1F) << 11);
                int w2 = ((t.Second / 2) & 0x1F) | ((t.Minute & 0x0F) << 5) | ((t.Hour & 0x7F) << 9);
                return Word(w1).Word(w2);
            }

            public byte[] ToArray() { return _b.ToArray(); }
        }

        // --- Feldleser -------------------------------------------------------

        /// <summary>Liest die Felder einer empfangenen HMI-Nachricht.</summary>
        public sealed class Reader
        {
            private readonly byte[] _d;
            private int _i;

            public Reader(byte[] fields) { _d = fields ?? new byte[0]; }

            public bool AtEnd { get { return _i >= _d.Length; } }
            public int Byte() { return _i < _d.Length ? _d[_i++] : 0; }
            public int Word() { int a = Byte(); return a | (Byte() << 8); }
            public int Triple() { int a = Byte(); a |= Byte() << 8; return a | (Byte() << 16); }

            public int Varint()
            {
                int b = Byte();
                if ((b & 0x80) == 0) return b;
                return ((Byte() << 7) | (b & 0x7F));
            }

            public string Str()
            {
                var sb = new StringBuilder();
                while (_i < _d.Length && _d[_i] != 0) sb.Append((char)_d[_i++]);
                if (_i < _d.Length) _i++;   // Nullbyte ueberspringen
                return sb.ToString();
            }
        }

        // --- Nachrichtenbau --------------------------------------------------

        /// <summary>Verpackt Strom, Typ und Felder zu einer B+-Nutzlast.</summary>
        public static byte[] Message(int stream, byte type, byte[] fields)
        {
            var outp = new List<byte> { (byte)'L', (byte)stream, type };
            if (fields != null) outp.AddRange(fields);
            return outp.ToArray();
        }

        /// <summary>Quittung: traegt den Typ, der quittiert wird.</summary>
        public static byte[] Ack(int stream, byte type)
        {
            return Message(stream, TypeAck, new byte[] { type });
        }

        /// <summary>
        /// Antwort auf 0x20 (Sitzung oeffnen), gelesen in CCTN240C ord241
        /// ab 0x1276a447:
        ///
        ///   RW  merkmale
        ///   DT  datum/uhrzeit (2 Woerter)
        ///   RS  begruessung
        ///   RS  dienstname   (CS3COR haengt ":" an - darf nicht leer sein)
        ///   RS  seitenname
        ///   RV  zaehler
        ///
        /// Ist Bit 0x40, 0x80, 0x200 oder 0x1000 gesetzt, folgen weitere
        /// Bloecke. Wir kommen ohne sie aus.
        /// </summary>
        public static byte[] OpenReply(string greeting, string service, string page)
        {
            return new Writer()
                .Word(0x0000)
                .DateTimeField(DateTime.Now)
                .Str(string.IsNullOrEmpty(greeting) ? "CompuServe" : greeting)
                .Str(string.IsNullOrEmpty(service) ? "CIS" : service)
                .Str(string.IsNullOrEmpty(page) ? "TOP" : page)
                .Varint(0)
                .ToArray();
        }

        /// <summary>
        /// Seitenbeschreibung (Typ 0x27), gelesen in CCTN240C ab 0x1276b0cd:
        ///
        ///   RB  merkmale (Bit 0/1 ziehen Zusatztexte nach, Bit 3 macht daraus
        ///       eine Einzelseite statt einer Liste)
        ///   RS  seitenname
        ///   R3  seitennummer
        ///   RB  anzahl eintraege
        ///   RV  zaehler
        ///   RW  merkmale 2
        ///   RB  anzahl zusatzbytes
        ///   RB  reserviert
        ///   je Eintrag: RB nummer | RB art | RS text [| RS ziel]
        /// </summary>
        /// <summary>
        /// Antwort auf die Dienstsuche (Typ 0x23 - der Client sendet die
        /// Anfrage als 0x22 und wartet auf 0x23, siehe SUCHE.md). Aufbau aus
        /// dem Parser 0x1276a9a3 in CCTN240C dekodiert:
        ///
        ///   Byte  merkmale:  Bit 7 (0x80) = Flag, Bits 0-6 = Anzahl N
        ///   N mal:
        ///       wenn Flag:  Byte
        ///       Text        (Name/Titel des Treffers)
        ///       Text        (Ziel/Beschreibung)
        ///       wenn Flag:  Byte
        ///
        /// Ist die Anzahl 0, meldet der Client "keine Treffer". Der Emulator
        /// schickt die Liste ohne Flag (Bit 7 = 0), also je Treffer nur zwei
        /// Texte. Die Anzahl passt in 7 Bit (bis 127).
        /// </summary>
        public static byte[] SearchReply(IList<KeyValuePair<string, string>> hits)
        {
            int n = hits == null ? 0 : hits.Count;
            if (n > 0x7F) n = 0x7F;
            var w = new Writer().Byte(n);   // merkmale: Anzahl (Bits 0-6), Flag 0
            for (int i = 0; i < n; i++)
            {
                string a = hits[i].Key;
                string b = hits[i].Value;
                // Nie leere Pflichttexte (0x127692a1 liefert dann Nullzeiger).
                w.Str(string.IsNullOrEmpty(a) ? " " : a);
                w.Str(string.IsNullOrEmpty(b) ? " " : b);
            }
            return w.ToArray();
        }

        public static byte[] Page(string name, int pageId, IList<HmiItem> items)
        {
            var w = new Writer()
                .Byte(0x00)
                .Str(string.IsNullOrEmpty(name) ? "CIS:TOP" : name)
                .Triple(pageId)
                .Byte(items == null ? 0 : items.Count)
                .Varint(0)
                .Word(0x0000)
                .Byte(0)
                .Byte(0);
            WriteItems(w, items);
            return w.ToArray();
        }

        /// <summary>
        /// Reine Eintragsliste (Typ 0x35), gelesen in CCTN240C ord256 ab
        /// 0x1276bce5. Gleicher Eintragsaufbau wie in der Seitenbeschreibung.
        /// </summary>
        public static byte[] Items(IList<HmiItem> items)
        {
            var w = new Writer().Byte(items == null ? 0 : items.Count);
            WriteItems(w, items);
            return w.ToArray();
        }

        private static void WriteItems(Writer w, IList<HmiItem> items)
        {
            if (items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                HmiItem it = items[i];
                w.Byte(i + 1).Byte(it.Kind).Str(it.Text);
                if ((it.Kind & 0x40) != 0) w.Str(it.Target ?? "");
            }
        }

        /// <summary>
        /// Antwort auf die Verzeichnisanfrage (Typ 0x0E), gelesen in CCTN240C
        /// ord 168 ab 0x127661d2. Je angefragtem Namen ein Satz:
        ///
        ///   Byte  merkmale
        ///   wenn merkmale &amp; 0x80:  Wort
        ///   wenn merkmale &amp; 0x01:  Text
        ///   wenn merkmale &amp; 0x02:  Text
        ///   wenn merkmale &amp; 0x04:  Text
        ///   wenn merkmale &amp; 0x08:  Text
        ///   wenn merkmale &amp; 0x10:  Text
        ///   wenn merkmale &amp; 0x20:  Text
        ///   wenn merkmale &amp; 0x40:  Text
        ///
        /// Der Client fragt mit 0x0D nach Dienstnamen wie "CSRV" oder "HRB".
        /// Bleibt die Antwort aus, laeuft die Anfrage in einen Fehler und
        /// WinCIM meldet sich nach kurzer Zeit ab. Leere Saetze reichen aus,
        /// um sie zufriedenzustellen.
        /// </summary>
        public static byte[] LookupReply(int count)
        {
            var w = new Writer();
            for (int i = 0; i < count; i++) w.Byte(0x00);
            return w.ToArray();
        }

        /// <summary>
        /// Artikelkopf (Typ 0x28), gelesen in CCTN240C ab 0x1276acc4:
        ///
        ///   RS  seitenname
        ///   R3  seitennummer
        ///   RB  merkmale
        ///   RW  reserviert
        ///   wenn merkmale &amp; 0x04:  Text
        ///   wenn merkmale &amp; 0x08:  Text
        ///   wenn merkmale &amp; 0x10:  Text
        ///   wenn merkmale &amp; 0x80:  Wort, dann je nach Bits weitere Bloecke
        ///
        /// Daraufhin fordert der Client den Text selbst an, mit 0x29 fuer das
        /// erste und 0x2A fuer jedes weitere Stueck (ord 248, 0x1276b668).
        /// </summary>
        public static byte[] ArticleHeader(string name, int pageId)
        {
            return new Writer()
                .Str(string.IsNullOrEmpty(name) ? "CIS:TOP" : name)
                .Triple(pageId)
                .Byte(0x00)
                .Word(0x0000)
                .ToArray();
        }

        /// <summary>
        /// Ein Textstueck (Typ 0x04). Das erste Feld wiederholt den Typ der
        /// Anfrage - 0x12768b00 vergleicht es mit dem, worauf gewartet wird,
        /// und nimmt das Stueck nur bei Gleichheit an. Danach folgt der Text
        /// als eine nullterminierte Zeichenkette (0x1276b7f8).
        /// </summary>
        public static byte[] TextChunk(byte requestType, string text)
        {
            return new Writer().Byte(requestType).Str(text).ToArray();
        }

        /// <summary>
        /// Ende des Textes (Typ 0x2B), gelesen ab 0x1276b7b5: ein Merkmalsbyte,
        /// und wenn Bit 0 gesetzt ist, noch eine Zeichenkette.
        /// </summary>
        public static byte[] TextEnd()
        {
            return new Writer().Byte(0x00).ToArray();
        }

        /// <summary>
        /// Textliste (Typ 0x39), gelesen in CCTN240C ab 0x1276afb0:
        ///
        ///   RS  ueberschrift
        ///   RW  anzahl zeilen
        ///   je Zeile: RS text
        ///
        /// Damit zeigt WinCIM einen Artikel statt eines Menues an. CS3COR
        /// reicht den Satz bei 0x12017f16 an die Anzeige weiter. Der Client
        /// nimmt sie ueberall dort an, wo er sonst eine Seite (0x27) erwartet -
        /// also als Antwort auf 0x24 und auf 0x25.
        /// </summary>
        public static byte[] TextList(string title, IList<string> lines)
        {
            var w = new Writer()
                .Str(string.IsNullOrEmpty(title) ? "CompuServe" : title)
                .Word(lines == null ? 0 : lines.Count);
            if (lines != null)
                foreach (string line in lines)
                    w.Str(string.IsNullOrEmpty(line) ? " " : line);
            return w.ToArray();
        }

        /// <summary>
        /// Statusmeldung (Typ 0x09), gelesen in CCTN240C ab 0x1276ac2a.
        /// Art 0: Text und Code folgen. Art 1: nur ein Text.
        /// </summary>
        public static byte[] Status(int kind, string text, int code)
        {
            var w = new Writer().Byte(kind);
            if (kind == 0) w.Str(text ?? "").Byte(code);
            else if (kind == 1) w.Str(text ?? "");
            return w.ToArray();
        }
    }

    /// <summary>Ein Eintrag in einer Seite oder Eintragsliste.</summary>
    public class HmiItem
    {
        /// <summary>Anzeigetext. Darf nicht leer sein.</summary>
        public string Text;

        /// <summary>
        /// Art des Eintrags. Die unteren drei Bits waehlen das Symbol, Bit 6
        /// (0x40) bedeutet, dass hinter dem Text noch ein Ziel folgt.
        /// </summary>
        public int Kind;

        /// <summary>Ziel, nur ausgewertet wenn Bit 6 der Art gesetzt ist.</summary>
        public string Target;

        public HmiItem(string text) : this(text, 0, null) { }

        public HmiItem(string text, int kind) : this(text, kind, null) { }

        public HmiItem(string text, int kind, string target)
        {
            Text = text;
            Kind = kind;
            Target = target;
        }
    }

    /// <summary>
    /// CB-Simulator (Chat) - eigener Protokollstrom 8, getrennt vom HMI-Strom 1.
    ///
    /// Rekonstruiert aus FORMCB.DLL (ICbProtocol, Vtable 0x12520360) und den
    /// CCTN240C-Sendern ord_420..423, und am lebenden Client gemessen: sobald
    /// das native Chat-Fenster offen ist, schickt WinCIM auf Strom 8
    ///
    ///     0x20                            Dienst oeffnen  -> erwartet 0x21
    ///     0xE6  01 00 00 "127.0.0.1"      Adresse melden
    ///     0xE9 &lt;80|00&gt; / 0xE7 &lt;80|00&gt;      zwei Schalter (ohne Antwort)
    ///     0xF9  FF 27 00 7F / 0xEF / 0xF1 32 18
    ///
    /// Allgemeine Regel des Protokolls: auf eine Anfrage vom Typ N (N &gt;= 0x20)
    /// antwortet der Host mit Typ N+1; kleine Typen (1/4/5) sind Quittung bzw.
    /// Datenantwort mit dem angefragten Typ als erstem Byte.
    /// Details in CB-PROTOKOLL.md.
    /// </summary>
    public static class Cb
    {
        public const int Stream = 8;

        public const byte TypeOpen = 0x20;   // Client: Dienst oeffnen
        public const byte TypeOpenReply = 0x21;   // Host:   Antwort darauf
        public const byte TypeHello = 0xE6;   // Client: Version + Adresse
        public const byte TypeHelloReply = 0xE5;   // Host:   Antwort darauf
        public const byte TypeList = 0xEF;   // Client: Liste anfordern
        public const byte TypeListReply = 0xEE;   // Host:   Antwort darauf
        public const byte TypeJoin = 0xFE;   // Client: Raum betreten
        public const byte TypeJoinReply = 0xFD;   // Host:   Antwort darauf
        public const byte TypeAck = 0x01;   // Host:   allgemeine Quittung

        /// <summary>
        /// Antwort auf 0xFE (Raum betreten), gelesen in CCTN ord_383
        /// (0x12773684) ab 0x1277370e:
        ///   RB status | RB merkmale (nur wenn conn+0x2083 != 0)
        /// **Bit 3 (0x08) der Merkmale bedeutet Fehlschlag** - ord_383 gibt
        /// dann 0 zurueck. Ab Protokollstufe 2 folgt noch die Raumkennung
        /// (drei Woerter und zwei Bytes); bei der von WinCIM gemeldeten
        /// Stufe 1 wird nichts weiter gelesen.
        ///
        /// Die Anfrage traegt bei Stufe 1 genau ein Byte: die Kanalnummer
        /// (Schreiber 0x12775bd1).
        /// </summary>
        public static byte[] JoinReply(int status)
        {
            return new Hmi.Writer().Byte(status).Byte(0).ToArray();
        }

        public const byte TypeSay = 0xF6;   // Client: Zeile in den Raum sagen
        public const byte TypeLine = 0xF5;   // Host:   Zeile aus dem Raum (Versuch)

        /// <summary>
        /// Versuch fuer die eingehende Chat-Zeile (Typ 0xF5). CCTN hat dafuer
        /// keinen eigenen Leser - der Typ gehoert zu den unaufgeforderten
        /// (0xD7/0xDA/0xDC/0xDE/0xEC/0xF0/0xF5), die als Anwendungsmeldung
        /// weitergereicht werden; die Nutzlast liest FORMCB. Aufbau daher
        /// nachgebildet nach dem Gegenstueck 0xF6:
        ///   RB kanal | RB merkmale | [RS absender] | RS text
        /// </summary>
        /// <summary>
        /// Eingehende Raum-Nachricht (Typ 0xF5), Aufbau aus CCTN ord_386
        /// (0x12773b34) und dem FORMCB-Verteiler 0x12493910 gewonnen:
        ///
        ///   RB anzahl
        ///   je Eintrag:  RW kopf   (Bit 0..10 = Kanal, Bit 11..15 = Untertyp)
        ///                dann untertyp-abhaengige Felder
        ///
        /// Gueltige Untertypen: 0, 2..0x0C, 0x1F. **Untertyp 0** liest drei
        /// Zeichenketten (0x12773c3b: dreimal 0x127692a1) - der Kandidat fuer
        /// die Chat-Zeile. Bei Protokollstufe 1 steckt der Kopf in einer
        /// einzigen 16-Bit-Zahl (0x127758fa liest sie, die unteren 11 Bit
        /// gehen an 0x127758cb als Kanal).
        /// </summary>
        public static byte[] Room(int kanal, int untertyp, params string[] texte)
        {
            int kopf = (kanal & 0x7FF) | ((untertyp & 0x1F) << 11);
            var w = new Hmi.Writer().Byte(1).Word(kopf);
            foreach (string t in texte) w.Str(t ?? "");
            return w.ToArray();
        }

        /// <summary>
        /// **Die freie Chat-Zeile** (Untertyp 0x1F, Sekundaerselektor 1 -> code 8).
        /// Ueber Ghidra + Haltepunkte vollstaendig rekonstruiert und bis
        /// FUN_124e7300 (Anzeige der Chat-View) live nachverfolgt.
        ///
        /// Der Parser CCTN ord_386 (0x12773b34, 0x1F-Zweig 0x12774121) liest bei
        /// Protokollstufe 1 pro Eintrag:
        ///   RW kopf   (Bit0-10 = Kanal, Bit11-15 = 0x1F)
        ///   RB raum   (Raumnummer, via 0x12775a6a -> kennung+7)
        ///   RB sel    (via 0x12769141): Bit0-1 -> Sekundaerselektor
        ///             (record-Kopf-Bits 5-6); 1 = code 8 (Participate/CMChatView).
        ///             Bit3-6 -> Builder-Wahl (0 = FUN_124c9d30, einfach).
        ///             Bit7   -> Kopf-Flag 0x100.
        ///   RS absender (0x127692a1 @0x127741f6) -> record+0x22
        ///   RS text     (0x127692a1 @0x1277433a) -> record+0x26
        ///
        /// **Die Kopf-Bits 0..10 sind die Sprecher-Kennung, nicht der Raum.**
        /// Der Raum steckt im Payload-Byte (es geht ueber 0x12775a6a nach
        /// satz+0x0C und dient dem Tor und dem Raumabgleich). Die Identitaet
        /// des Sprechers baut FUN_124c36a0 dagegen aus satz+0x14..0x1b - und
        /// das ist die Kennung aus dem Kopf (0x127758fa). FUN_124c9d30 sucht
        /// damit einen vorhandenen Eintrag: gleiche Kennung -> gleicher
        /// Sprecher -> der Renderer laesst die Spalte "From" bei Folgezeilen
        /// leer. Fuer jeden Sprecher also eine eigene Kennung vergeben
        /// (siehe <see cref="SprecherKennung"/>).
        ///
        /// **Zwei** Zeichenketten also. Welche davon angezeigt wird, entscheidet
        /// der Zeilen-Bauer FUN_124c9d30:
        ///     CString::operator=(slot + 4, record+0x22);   // Spalte "From"
        ///     CString::operator=(slot,     record+0x26);   // Spalte "Text received"
        ///     slot+0x28 = 0;                               // -> Anzeige-Fall 0
        /// Der Renderer holt seinen Text ueber FUN_124c9510, und das kopiert
        /// aus **slot+0** - also aus `record+0x26`. Eine Zeile mit nur einer
        /// Zeichenkette laesst slot+0 leer, die Zeilenzahl wird 0 und es
        /// erscheint nichts. Genau das war der lange gesuchte Fehler.
        ///
        /// FORMCB 0x12493A7C verzweigt auf (kopf&0x60)>>5: 1 -> 0x124c33c0 -> code 8.
        /// Nicht-leerer Text ueberspringt den Roster-Fallback in FUN_124c36a0.
        /// </summary>
        public static byte[] ChatZeile(int sprecher, int raum, string absender, string text, int sel = 1)
        {
            int kopf = (sprecher & 0x7FF) | (0x1F << 11);
            return new Hmi.Writer()
                .Byte(1)                 // Anzahl Eintraege
                .Word(kopf)              // Bit0-10 = SPRECHER-Kennung (siehe unten)
                .Byte(raum & 0xFF)       // Raumnummer
                .Byte(sel & 0xFF)        // Sekundaerselektor (1 = code 8), Builder 0
                .Str(absender ?? "")     // -> record+0x22, Spalte "From"
                .Str(text ?? "")         // -> record+0x26, Spalte "Text received"
                .ToArray();
        }

        /// <summary>
        /// Stabile Sprecher-Kennung (11 Bit) aus einem Namen. Der Client
        /// gruppiert Zeilen nach dieser Kennung, nicht nach dem Namenstext:
        /// gleiche Kennung -> gleicher Sprecher -> die Spalte "From" bleibt
        /// bei Folgezeilen leer. Zwei Sprecher brauchen also zwei Kennungen.
        /// 0 wird vermieden (der Wert wirkt wie "keine Kennung").
        /// </summary>
        public static int SprecherKennung(string name)
        {
            if (string.IsNullOrEmpty(name)) return 1;
            int h = 17;
            foreach (char c in name) h = (h * 31 + c) & 0x7FF;
            return h == 0 ? 1 : h;
        }

        /// <summary>
        /// Wie <see cref="Room"/>, aber mit Byte-Nutzlast - fuer die Untertypen
        /// 4, 5, 9, 0x0A, 0x0B und 0x1F, die laut CCTN genau ein Byte lesen.
        /// </summary>
        /// <summary>
        /// Mehrere Eintraege in EINEM 0xF5-Frame. Der Rahmen beginnt mit
        /// `RB anzahl` - bisher immer 1. Eine Teilnehmerliste duerfte genau so
        /// aussehen: ein Frame, das die Mitglieder des Raums auf einmal nennt.
        /// Jeder Eintrag: Kopf (Kanal + Untertyp) und drei Zeichenketten.
        /// </summary>
        public static byte[] RoomListe(int kanal, int untertyp, params string[][] eintraege)
        {
            var w = new Hmi.Writer().Byte(eintraege.Length);
            foreach (var e in eintraege)
            {
                w.Word((kanal & 0x7FF) | ((untertyp & 0x1F) << 11));
                foreach (string t in e) w.Str(t ?? "");
            }
            return w.ToArray();
        }

        public static byte[] RoomByte(int kanal, int untertyp, int wert)
        {
            int kopf = (kanal & 0x7FF) | ((untertyp & 0x1F) << 11);
            return new Hmi.Writer().Byte(1).Word(kopf).Byte(wert).ToArray();
        }

        public static byte[] Line(int kanal, string absender, string text)
        {
            var w = new Hmi.Writer().Byte(kanal).Byte(0);
            if (absender != null) w.Str(absender);
            return w.Str(text ?? "").ToArray();
        }
        public const byte TypeContent = 0x14;   // Host: Raum-/Chat-Inhalt

        /// <summary>
        /// Raum-/Chat-Inhalt (Typ 0x14), gelesen in CCTN 0x12769af3 mit dem
        /// Parser 0x12769bf5:
        ///   RB anzahl | je Eintrag: RB art | RS text1 | RS text2
        /// Der Client legt daraus 12-Byte-Saetze an und reicht sie als
        /// Anwendungsmeldung wParam 0x513 weiter. Welche `art` eine
        /// Chat-Zeile bezeichnet (gegenueber Namensliste/Who's-Here), ist
        /// noch nicht belegt - deshalb einstellbar.
        /// </summary>
        /// <summary>
        /// Die Zeile, die der Client beim Tippen schickt (Typ 0xF6, Sender
        /// CCTN 0x127738f6):
        ///   RB kanal | RB merkmale | RS text
        /// Der Kanal wird vom selben Schreiber erzeugt wie beim Beitritt
        /// (0x12775bd1: bei Protokollstufe 1 genau ein Byte). Merkmale sind
        /// Bit 0x80 (aus Argument 4) und ab Stufe 2 Bit 0x04.
        /// **Der Sender wartet nicht** - nach Flush kehrt er zurueck. Der Host
        /// muss die Zeile also von sich aus als Rauminhalt (0x14)
        /// zurueckspiegeln, sonst sieht der Absender sie nie.
        /// Gemessen: `F6 01 00 "aus dem Emulator" 00`.
        /// </summary>
        public static byte[] Content(int art, string text1, string text2)
        {
            return new Hmi.Writer()
                .Byte(1).Byte(art)
                .Str(text1 ?? "").Str(text2 ?? "")
                .ToArray();
        }

        /// <summary>
        /// Antwort auf 0xEF, gelesen in CCTN ab 0x12773340. Bei Version 1
        /// (conn+0x2083, vom Client mit 0xE6 gemeldet) liest der Client genau
        /// ein Byte: die Anzahl der Eintraege. Ist sie 0, ist die Liste leer
        /// und er ist fertig (0x127733a2: test eax,eax -> Ende); sonst folgen
        /// so viele Datensaetze. Ab Version 2 waeren es Doppelwort + Wort.
        ///
        /// Ein Datensatz (Version 1, Schrittweite 0x1d, gelesen ab 0x127733b5):
        ///   RW nummer | RS name
        /// Der Unterleser 0x12775a6a liest bei Version 1 nichts, er nullt nur
        /// Felder; erst ab Version 2 stehen dort drei Woerter und ein Byte.
        /// </summary>
        public static byte[] ListReply(IList<string> raeume)
        {
            int n = raeume == null ? 0 : raeume.Count;
            var w = new Hmi.Writer().Byte(n);
            for (int i = 0; i < n; i++) w.Word(i + 1).Str(raeume[i]);
            return w.ToArray();
        }

        /// <summary>
        /// Antwort auf 0xE6, gelesen in CCTN 0x12775c4d ab 0x12775d17.
        /// Der Client schickt mit 0xE6 seine Version (erstes Byte, gemessen 1)
        /// und zwei Texte; die Version landet in conn+0x2083 und entscheidet das
        /// Format hier: bei Version 1 liest er genau ZWEI Bytes und ist fertig
        /// (Sprung 0x12775d84 -> 0x12775df1), ab Version 2 zwei Woerter und
        /// weitere Felder. Bleibt die Antwort aus, wiederholt er 0xE6 mit
        /// verringerter Version und gibt dann auf.
        /// </summary>
        public static byte[] HelloReply()
        {
            return new Hmi.Writer().Byte(0).Byte(0).ToArray();
        }

        /// <summary>
        /// Antwort auf 0x20, gelesen in CCTN ord_420 ab 0x1276c837:
        ///   RB b0 | RB merkmale (Bit 0x04) | RB b2 | RS text1 | RS text2
        /// Der zweite Text ist der angezeigte Titel des Dienstes.
        /// </summary>
        public static byte[] OpenReply(string text1, string text2)
        {
            // Das mittlere Byte traegt Merkmale (Bit 0x04 bekannt). Versuch
            // (env CB_OPENFLAGS): ob sich der Client damit zu einer hoeheren
            // Protokollstufe bewegen laesst - bei Stufe 1 uebertraegt CCTN
            // keine Mitglieds-Kennung, ohne die keine Zeile zuzuordnen ist.
            string f = Environment.GetEnvironmentVariable("CB_OPENFLAGS");
            int merkmale;
            if (f == null || !int.TryParse(f, out merkmale)) merkmale = 0;
            return new Hmi.Writer()
                .Byte(0).Byte(merkmale).Byte(0)
                .Str(text1 ?? "").Str(text2 ?? "")
                .ToArray();
        }

        /// <summary>Quittung: ein Byte mit dem angefragten Typ (CCTN 0x12768b00).</summary>
        public static byte[] Ack(byte requestType)
        {
            return new Hmi.Writer().Byte(requestType).ToArray();
        }
    }
}
