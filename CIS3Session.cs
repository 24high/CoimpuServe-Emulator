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
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// Eine Client-Sitzung des CompuServe-Emulators.
    ///
    /// Der Anmeldeablauf folgt exakt den Original-Skripten von WinCIM 3.x
    /// (Scripts\CSERVE.SCR und Scripts\SECLOG.SCR):
    ///
    ///   Host   -> "Host Name: "                Client -> "CISAGREE"
    ///   Host   -> "User ID: "                  Client -> "+1234/INT:60 /secure:1"
    ///                                            oder -> "1234/INT:60"
    ///
    ///   Sicher (Secure Login Protocol):
    ///     Host   -> "RA:\r\n" HostChallenge  ".\r\n"
    ///     Client -> "RB:\r\n" MicroChallenge ".\r\n"
    ///     Client -> "UR:\r\n" UserResponse   ".\r\n"
    ///     Host   -> "HR:\r\n" HostResponse   ".\r\n"     bzw. "No." bei Ablehnung
    ///
    ///   Unsicher (nur wenn DisableSecureLogin=ON in CIS.INI):
    ///     Host   -> "Password: "                 Client -> Klartextpasswort
    ///
    /// Danach wartet das Skript auf einen Text, der "CompuServe" enthaelt
    /// (Label Logon_Wait), und beendet sich mit %Success.
    /// </summary>
    public class CIS3Session
    {
        private readonly TcpClient _client;
        private readonly string _sessionId;
        private readonly UserDatabase _userDatabase;
        private NetworkStream _stream;

        private string _userId;
        private DateTime _loginTime;
        private string _currentForum;
        private bool _isAuthenticated;
        private bool _isConnected;
        private byte[] _sessionKey;
        private string _terminalId;
        private int _terminalMode = -1;
        private int _disconnecting;
        private int _cbKanal;
        private bool _injLaeuft;
        private int _cbNachJoin;

        private const int MaxLoginAttempts = 3;

        private const byte ETX = 0x03;
        private const byte ENQ = 0x05;
        private const byte ACK = 0x06;
        private const byte CR = 0x0D;
        private const byte LF = 0x0A;

        private readonly byte[] _ioBuffer = new byte[8192];
        private readonly StringBuilder _rx = new StringBuilder();

        public event EventHandler<string> OnLogMessage;
        public event EventHandler<string> OnDisconnected;

        public string SessionId { get { return _sessionId; } }
        public string UserId { get { return _userId; } }
        public bool IsAuthenticated { get { return _isAuthenticated; } }

        /// <summary>Der von "approve" abgeleitete Sitzungsschluessel (16 Byte).</summary>
        public byte[] SessionKey { get { return _sessionKey; } }

        /// <summary>Die per ESC I gemeldete Terminal-Kennung des Clients.</summary>
        public string TerminalId { get { return _terminalId; } }

        /// <summary>Die ausgehandelte Betriebsart, oder -1.</summary>
        public int TerminalMode { get { return _terminalMode; } }

        public CIS3Session(TcpClient client, string sessionId, UserDatabase userDatabase)
        {
            _client = client;
            _sessionId = sessionId;
            _userDatabase = userDatabase;
            _currentForum = "";
            _isConnected = true;
        }

        public async Task StartAsync(CancellationToken token)
        {
            try
            {
                _stream = _client.GetStream();
                _client.NoDelay = true;

                Log("Verbindung hergestellt");

                if (!await PerformLoginHandshakeAsync())
                {
                    await DisconnectAsync("Anmeldung fehlgeschlagen");
                    return;
                }

                await InterrogateTerminalAsync();
                await SendWelcomeAsync();
                await NegotiateTerminalModeAsync();

                if (IsHmiClient)
                {
                    // WinCIM & Co. erwarten hier die binaere HMI-Sitzung und
                    // koennen mit einem Textprompt nichts anfangen.
                    Log("Client ist HMI-faehig - starte HMI-Sitzung");
                    await RunHmiSessionAsync(token);
                }
                else
                {
                    while (_isConnected && !token.IsCancellationRequested)
                    {
                        string prompt = string.IsNullOrEmpty(_currentForum) ? "CIS" : _currentForum;
                        await SendRawAsync(prompt + "> ");

                        string input = await ReadLineAsync(300000);
                        if (input == null) break;
                        if (await ProcessCommandAsync(input) < 0) break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Fehler: " + ex.Message);
            }
            finally
            {
                await DisconnectAsync("Verbindung beendet");
            }
        }

        // ------------------------------------------------------------------
        // Anmeldung
        // ------------------------------------------------------------------

        private async Task<bool> PerformLoginHandshakeAsync()
        {
            // Der Client schickt beim Verbindungsaufbau ein paar CR (CSERVE.SCR
            // Label Send_CR), bis er einen bekannten Prompt sieht.
            await PumpAsync(500);
            _rx.Length = 0;

            Log("Sende Modem-Banner und Host-Name-Prompt");
            await SendRawAsync("\r\nCONNECT 9600\r\n");
            await SendRawAsync("\r\nHost Name: ");

            string hostName = await ReadLineAsync(20000);
            if (hostName == null)
            {
                Log("Keine Antwort auf 'Host Name:'");
                return false;
            }
            hostName = hostName.Trim();
            Log("Host Name: [" + hostName + "]");

            // CSERVE.SCR erlaubt mehrere Anlaeufe (Label Try_Again bzw.
            // SecureTries), deshalb fragen wir nach einem Fehlschlag erneut.
            for (int attempt = 1; attempt <= MaxLoginAttempts; attempt++)
            {
                _rx.Length = 0;
                await SendRawAsync("\r\nUser ID: ");

                string loginLine = await ReadLineAsync(30000);
                if (loginLine == null)
                {
                    Log("Keine Antwort auf 'User ID:'");
                    return false;
                }
                loginLine = loginLine.Trim();
                Log("User ID Zeile: [" + loginLine + "]");

                bool secure = loginLine.IndexOf("/secure:1", StringComparison.OrdinalIgnoreCase) >= 0;

                string id = loginLine;
                if (id.StartsWith("+")) id = id.Substring(1);
                int slash = id.IndexOf('/');
                if (slash >= 0) id = id.Substring(0, slash);
                int space = id.IndexOf(' ');
                if (space >= 0) id = id.Substring(0, space);
                _userId = id.Trim();

                if (string.IsNullOrEmpty(_userId))
                {
                    Log("Leere User ID");
                    await SendRawAsync("\r\n? LOG INS\r\n");
                    continue;
                }

                Log("Benutzer: [" + _userId + "], Secure Login: " + (secure ? "ja" : "nein"));

                bool ok = secure
                    ? await PerformSecureLoginAsync()
                    : await PerformPlainLoginAsync();

                if (ok) return true;
                if (!_isConnected) return false;

                Log("Anmeldeversuch " + attempt + " von " + MaxLoginAttempts + " fehlgeschlagen");
                await Task.Delay(300);
            }

            return false;
        }

        /// <summary>
        /// Secure Login Protocol - Gegenstueck zu SECLOG.SCR.
        /// </summary>
        private async Task<bool> PerformSecureLoginAsync()
        {
            string password = _userDatabase.GetPassword(_userId);
            if (string.IsNullOrEmpty(password))
            {
                if (_userDatabase.UserExists(_userId))
                    Log("FEHLER: Fuer '" + _userId + "' ist kein Klartextpasswort hinterlegt. " +
                        "Secure Login braucht es zur Berechnung der Antwort - Benutzer neu anlegen.");
                else
                    Log("FEHLER: Unbekannter Benutzer '" + _userId + "'. Secure Login nicht moeglich.");

                await SendRawAsync("No.\r\n");
                return false;
            }

            byte[] hostChallenge = CisSecureLogin.NewChallenge();
            string hostChallengeText = CisSecureLogin.Encode(hostChallenge);

            Log("Sende RA (HostChallenge, " + hostChallenge.Length + " Byte)");

            _rx.Length = 0;
            await SendRawAsync("RA:\r\n" + hostChallengeText + ".\r\n");

            // Der Client antwortet mit dem RB-Block und direkt danach mit UR.
            if (!await WaitForAsync(HasSecureBlocks, 60000))
            {
                if (_rx.ToString().IndexOf((char)ETX) >= 0)
                    Log("Client hat ETX gesendet: sein 'encode' ist fehlgeschlagen " +
                        "(ungueltige HostChallenge).");
                else
                    Log("Timeout beim Warten auf RB:/UR: Bloecke");
                return false;
            }

            string received = _rx.ToString();
            string microText = ExtractBlock(received, "RB:", 0);
            int afterRb = received.IndexOf("RB:", StringComparison.Ordinal);
            afterRb = received.IndexOf('.', afterRb);
            string userResponse = ExtractBlock(received, "UR:", afterRb);

            byte[] microChallenge = CisSecureLogin.Decode(microText);
            if (microChallenge == null)
            {
                Log("RB-Block ungueltig (Base64 oder Pruefsumme falsch)");
                await SendRawAsync("No.\r\n");
                return false;
            }
            Log("MicroChallenge empfangen: " + microChallenge.Length + " Byte");

            byte[] key = CisSecureLogin.PasswordKey(password);
            string expected = CisSecureLogin.Encode(
                CisSecureLogin.UserResponseDigest(key, hostChallenge, microChallenge));

            string got = CisSecureLogin.Normalize(userResponse);
            if (!string.Equals(got, CisSecureLogin.Normalize(expected), StringComparison.Ordinal))
            {
                Log("UserResponse stimmt nicht: erwartet " + CisSecureLogin.Normalize(expected) +
                    ", empfangen " + got);
                Log("=> Das Passwort in der Emulator-Datenbank passt nicht zu dem, " +
                    "das WinCIM gespeichert hat.");
                await SendRawAsync("No.\r\n");
                return false;
            }

            string hostResponse = CisSecureLogin.Encode(
                CisSecureLogin.HostResponseDigest(key, hostChallenge, microChallenge));

            Log("UserResponse korrekt - sende HR");
            await SendRawAsync("HR:\r\n" + hostResponse + ".\r\n");

            _sessionKey = CisSecureLogin.SessionKey(key, hostChallenge, microChallenge);
            Log("Session-Key: " + CisSecureLogin.ToHex(_sessionKey));

            CompleteLogin();
            return true;
        }

        /// <summary>
        /// Klartextanmeldung - nur aktiv, wenn in CIS.INI
        /// DisableSecureLogin=ON gesetzt ist.
        /// </summary>
        private async Task<bool> PerformPlainLoginAsync()
        {
            await SendRawAsync("\r\nPassword: ");

            string password = await ReadLineAsync(60000);
            if (password == null)
            {
                Log("Kein Passwort empfangen");
                return false;
            }
            password = password.Trim();

            if (!_userDatabase.UserExists(_userId))
            {
                _userDatabase.CreateUser(_userId, password);
                Log("Neuer Benutzer angelegt: " + _userId);
            }
            else if (!_userDatabase.ValidateUser(_userId, password))
            {
                Log("Falsches Passwort fuer " + _userId);
                await SendRawAsync("\r\n? LOG INE\r\n");
                return false;
            }

            CompleteLogin();
            return true;
        }

        private void CompleteLogin()
        {
            _isAuthenticated = true;
            _loginTime = DateTime.Now;
            _userDatabase.UpdateLastLogin(_userId);
            Log("=== Anmeldung erfolgreich: " + _userId + " ===");
        }

        private bool HasSecureBlocks(string text)
        {
            if (text.IndexOf((char)ETX) >= 0) return false;

            int rb = text.IndexOf("RB:", StringComparison.Ordinal);
            if (rb < 0) return false;
            int dot1 = text.IndexOf('.', rb);
            if (dot1 < 0) return false;

            int ur = text.IndexOf("UR:", dot1, StringComparison.Ordinal);
            if (ur < 0) return false;
            return text.IndexOf('.', ur) >= 0;
        }

        /// <summary>Holt den Inhalt zwischen "TAG:" und dem abschliessenden Punkt.</summary>
        private static string ExtractBlock(string text, string tag, int startAt)
        {
            if (startAt < 0) startAt = 0;
            int pos = text.IndexOf(tag, startAt, StringComparison.Ordinal);
            if (pos < 0) return null;
            pos += tag.Length;
            int dot = text.IndexOf('.', pos);
            if (dot < 0) return null;
            return text.Substring(pos, dot - pos);
        }

        // ------------------------------------------------------------------
        // Terminal nach der Anmeldung
        // ------------------------------------------------------------------

        /// <summary>
        /// Terminal-Aushandlung nach der Anmeldung, rekonstruiert aus dem
        /// Zustandsautomaten in CCTN240C.DLL (0x12753681):
        ///
        ///   Host -> "ESC [ > 0 q"          Client -> "#1,2,3,6,8,10" CR
        ///                                  (unterstuetzte Betriebsarten)
        ///   Host -> "ESC [ > n ; n p"      Client -> "#a,b,c,d,e,f;summe" CR
        ///                                  (n muss aus der Liste stammen)
        ///   Host -> ACK (0x06)             Client schaltet auf HMI um
        ///
        /// Die Zahl hinter dem ';' ist die 16-Bit-Bytesumme alles davor,
        /// das ';' eingeschlossen. Ein NAK (0x15) statt ACK laesst den Client
        /// erneut warten; alles andere bricht mit Fehler ab.
        /// </summary>
        private async Task<bool> NegotiateTerminalModeAsync()
        {
            _rx.Length = 0;
            Log("Frage Betriebsarten ab (ESC [ > 0 q)");
            await SendRawAsync("\u001b[>0q");

            string caps = await ReadLineAsync(8000);
            if (string.IsNullOrEmpty(caps) || !caps.StartsWith("#"))
            {
                Log("Keine Betriebsartenliste erhalten" +
                    (caps == null ? "" : ": [" + caps + "]"));
                return false;
            }
            Log("Unterstuetzte Betriebsarten: " + caps);

            int mode = PickMode(caps.Substring(1));
            if (mode < 0)
            {
                Log("Keine brauchbare Betriebsart in [" + caps + "]");
                return false;
            }

            _rx.Length = 0;
            Log("Schalte auf Betriebsart " + mode + " (ESC [ > " + mode + " ; " + mode + " p)");
            await SendRawAsync("\u001b[>" + mode + ";" + mode + "p");

            string parms = await ReadLineAsync(10000);
            if (string.IsNullOrEmpty(parms) || !parms.StartsWith("#"))
            {
                Log("Client hat die Betriebsart abgelehnt" +
                    (parms == null ? "" : ": [" + parms + "]"));
                return false;
            }

            if (!VerifyParameterChecksum(parms))
            {
                Log("Pruefsumme der Parameterzeile falsch: [" + parms + "] - sende NAK");
                await SendRawAsync("\u0015");
                return false;
            }

            Log("Sitzungsparameter: " + parms + " (Pruefsumme OK)");
            _terminalMode = mode;

            await SendRawAsync("\u0006");
            Log("ACK gesendet - Client ist jetzt im HMI-Modus (Betriebsart " + mode + ")");
            return true;
        }

        /// <summary>
        /// Waehlt aus der gemeldeten Liste eine Betriebsart. Betriebsart 3 ist
        /// die, mit der WinCIM 3.0.2 nachweislich umschaltet.
        /// </summary>
        private static int PickMode(string list)
        {
            var offered = new System.Collections.Generic.List<int>();
            foreach (string part in list.Split(','))
            {
                int value;
                if (int.TryParse(part.Trim(), out value)) offered.Add(value);
            }

            int[] preferred = { 3, 2, 1, 6, 8, 10 };
            foreach (int candidate in preferred)
                if (offered.Contains(candidate)) return candidate;

            return offered.Count > 0 ? offered[0] : -1;
        }

        /// <summary>
        /// "#a,b,c,d,e,f;summe" - summe ist die 16-Bit-Bytesumme bis
        /// einschliesslich des ';'.
        /// </summary>
        private static bool VerifyParameterChecksum(string line)
        {
            int semi = line.LastIndexOf(';');
            if (semi < 0 || semi == line.Length - 1) return false;

            int claimed;
            if (!int.TryParse(line.Substring(semi + 1).Trim(), out claimed)) return false;

            int sum = 0;
            for (int i = 0; i <= semi; i++)
                sum = (sum + (byte)line[i]) & 0xFFFF;

            return sum == claimed;
        }

        /// <summary>
        /// True, wenn sich der Client per ESC I als CIM/HMI-Terminal gemeldet
        /// hat (z.B. "#WinCIM:3.0.1:..." oder die Kurzform ";HMI*PC3").
        /// </summary>
        private bool IsHmiClient
        {
            get
            {
                if (string.IsNullOrEmpty(_terminalId)) return false;
                return _terminalId.StartsWith("#") ||
                       _terminalId.IndexOf("HMI", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        /// <summary>
        /// Setzt die Zeilen eines Textes zusammen. Die Textansicht von WinCIM
        /// bricht nur dort um, wo die naechste Zeile mit einem Leerzeichen
        /// beginnt - Zeilen ohne Einzug haengt sie an die vorige an. Deshalb
        /// bekommt jede Zeile ein fuehrendes Leerzeichen.
        /// </summary>
        private static string JoinLines(System.Collections.Generic.List<string> lines)
        {
            var sb = new StringBuilder();
            foreach (string line in lines)
            {
                if (sb.Length > 0) sb.Append("\r\n");
                sb.Append(' ').Append(line);
            }
            return sb.ToString();
        }

        /// <summary>Der Text, den der Client gerade stueckweise abholt.</summary>
        private string _articleText;
        private int _articlePos;

        /// <summary>
        /// Verpackt eine Seite so, wie WinCIM sie erwartet: ein Menue als
        /// Seitenbeschreibung (0x27), einen Text als Artikelkopf (0x28). Beim
        /// Kopf holt sich der Client den Text danach selbst ab, Stueck fuer
        /// Stueck mit 0x29 und 0x2A.
        /// </summary>
        private byte[] Deliver(int stream, HmiPage page)
        {
            if (page.IsArticle)
            {
                _articleText = JoinLines(page.Lines);
                _articlePos = 0;
                Log("HMI > Artikelkopf " + page.Name + " (" +
                    _articleText.Length + " Zeichen Text)");
                return Hmi.Message(stream, Hmi.TypeArticle,
                    Hmi.ArticleHeader(page.Name, page.PageId));
            }

            Log("HMI > Seite " + page.Name + " (" + page.Items.Count + " Eintraege)");
            return Hmi.Message(stream, Hmi.TypePage,
                Hmi.Page(page.Name, page.PageId, page.Items));
        }

        /// <summary>
        /// Liefert das naechste Stueck des laufenden Textes, oder die
        /// Abschlussnachricht, wenn nichts mehr da ist.
        /// </summary>
        private byte[] NextTextChunk(int stream, byte requestType, int max)
        {
            if (_articleText == null || _articlePos >= _articleText.Length)
            {
                Log("HMI > Text zu Ende");
                _articleText = null;
                return Hmi.Message(stream, Hmi.TypeTextEnd, Hmi.TextEnd());
            }

            // Der Client nennt seine Wunschgroesse (meist 1500), aber das
            // Stueck muss auch in ein B+-Paket passen.
            int room = Math.Min(max <= 0 ? 512 : max, 700);
            int take = Math.Min(room, _articleText.Length - _articlePos);
            string part = _articleText.Substring(_articlePos, take);
            _articlePos += take;
            Log("HMI > Textstueck " + take + " Zeichen (" +
                _articlePos + "/" + _articleText.Length + ")");
            return Hmi.Message(stream, Hmi.TypeTextData,
                Hmi.TextChunk(requestType, part));
        }

        /// <summary>
        /// Die HMI-Sitzung: B+ aufbauen und dann die Nachrichten des Clients
        /// beantworten. Erst wenn hier echte Antworten kommen, verlaesst
        /// WinCIM den Zustand "Accessing service. Please wait..." und zeigt
        /// eine Seite an.
        /// </summary>
        private async Task RunHmiSessionAsync(CancellationToken token)
        {
            var bplus = new BPlusTransport(_stream);
            bplus.OnLog += Log;

            // Mit CIS_WIRE=1 schreibt der Transport jedes Byte mit. Fuer die
            // Fehlersuche am Rahmenformat unentbehrlich, sonst nur Laerm.
            bplus.LogWire = Environment.GetEnvironmentVariable("CIS_WIRE") == "1";

            if (!await bplus.HandshakeAsync(token))
            {
                Log("HMI: B+-Aufbau fehlgeschlagen");
                return;
            }

            var content = new HmiContent();
            string currentPage = content.HomePage;
            bool settled = false;   // erste Antwort braucht mehr Anlauf
            Log("HMI-Sitzung laeuft");

            while (_isConnected && !token.IsCancellationRequested)
            {
                BPlusTransport.Packet p = await bplus.ReceiveAsync(300000, token);
                if (p == null) break;

                byte[] d = p.Payload;
                if (d.Length < 3 || (d[0] != (byte)'L' && d[0] != (byte)'M'))
                {
                    Log("HMI: unerwartetes Paket " + BPlusTransport.Hex(d));
                    continue;
                }

                int stream = d[1];
                byte type = d[2];
                var fields = new byte[d.Length - 3];
                Array.Copy(d, 3, fields, 0, fields.Length);
                var r = new Hmi.Reader(fields);

                Log("HMI < Strom " + stream + " Typ 0x" + type.ToString("X2") +
                    (fields.Length > 0 ? " " + BPlusTransport.Hex(fields) : ""));

                // Der CB-Simulator (Chat) laeuft auf einem eigenen Strom und hat
                // eigene Nachrichtentypen - die Pruefung muss vor den HMI-Typen
                // stehen, sonst verwechselt 0x20 den Dienst mit "Sitzung oeffnen".
                if (stream == Cb.Stream)
                {
                    byte[] cbReply = null;
                    if (type == Cb.TypeOpen)
                    {
                        Log("CB > Dienst geoeffnet");
                        cbReply = Hmi.Message(stream, Cb.TypeOpenReply,
                            Cb.OpenReply("CB", content.ServiceName + " CB Simulator"));
                    }
                    else if (type == Cb.TypeHello)
                    {
                        Log("CB > Version bestaetigt");
                        cbReply = Hmi.Message(stream, Cb.TypeHelloReply, Cb.HelloReply());
                    }
                    else if (type == Cb.TypeJoin)
                    {
                        int kanal = fields.Length > 0 ? fields[0] : 0;
                        Log("CB > Raum " + kanal + " betreten");
                        cbReply = Hmi.Message(stream, Cb.TypeJoinReply, Cb.JoinReply(0));
                        _cbNachJoin = stream;   // gleich danach eine Chat-Zeile schicken
                        _cbKanal = kanal;
                    }
                    else if (type == Cb.TypeSay)
                    {
                        // Der Client sagt eine Zeile in den Raum. Er wartet auf
                        // nichts - damit der Absender (und spaeter die anderen)
                        // sie sieht, spiegelt der Host sie als Rauminhalt zurueck.
                        int kanal = r.Byte();
                        r.Byte();                       // Merkmale
                        string gesagt = r.Str();
                        Log("CB < Raum " + kanal + ": \"" + gesagt + "\"");
                        string art = Environment.GetEnvironmentVariable("CB_CHATTAG");
                        int a;
                        if (art == null || !int.TryParse(art, out a)) a = 0;
                        string wie = Environment.GetEnvironmentVariable("CB_ECHO");
                        string absender = string.IsNullOrEmpty(_userId) ? "Gast" : _userId;
                        if (wie == null)
                        {
                            // Standardweg: die rekonstruierte Chat-Zeile
                            // (Untertyp 0x1F, Sekundaerselektor 1 -> code 8).
                            // Belegt bis FUN_124e7940 (Renderer der Chat-View).
                            cbReply = Hmi.Message(stream, Cb.TypeLine,
                                Cb.ChatZeile(Cb.SprecherKennung(absender), _cbKanal,
                                             absender, gesagt));
                            Log("CB > Zeile zurueckgespiegelt (0x1F/code 8): "
                                + absender + ": " + gesagt);
                        }
                        else if (wie == "F5A")
                            cbReply = Hmi.Message(stream, Cb.TypeLine, Cb.Line(kanal, null, gesagt));
                        else if (wie == "F5KSWEEP")
                        {
                            // Welche Raumkennung passt zu den Raeumen aus der
                            // 0xEE-Liste? Fuer jeden Kandidaten einen Teilnehmer
                            // schicken, dessen NAME die Kennung enthaelt - wer
                            // in "Who's Here" auftaucht, beantwortet die Frage.
                            foreach (int k in new[] { 0, 1, 2, 3, 4, 256, 512, 768, 1024 })
                            {
                                await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                    Cb.Room(k, 0, "K" + k, "", "")));
                                await Task.Delay(300);
                            }
                            Log("CB > Teilnehmer fuer 9 Kennungen geschickt");
                            cbReply = null;
                        }
                        else if (wie == "F5ZERO")
                        {
                            // Gegenprobe: die Raeume aus der Liste (0xEE) haben
                            // bei Protokollstufe 1 eine Raumkennung aus lauter
                            // Nullen. Teilnehmer und Zeile also mit Kanal 0.
                            await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                Cb.Room(0, 0, absender, "", "")));
                            await Task.Delay(800);
                            foreach (int ut in new[] { 2, 3 })
                            {
                                await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                    Cb.Room(0, ut, "u" + ut + ": " + gesagt)));
                                await Task.Delay(500);
                            }
                            Log("CB > Teilnehmer + Zeilen, Kanal 0");
                            cbReply = null;
                        }
                        else if (wie == "F5FULL")
                        {
                            // Erst den Teilnehmer melden (Untertyp 0 legt ein
                            // 0x50-Byte-Personenobjekt an, 0x12499180), dann die
                            // Zeile - beides mit verschobenem Kanal, damit die
                            // Raumkennung zur Beitritts-Kodierung passt.
                            int k = (kanal << 8) & 0x7FF;
                            await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                Cb.Room(k, 0, absender, "", "")));
                            await Task.Delay(800);
                            foreach (int ut in new[] { 2, 3 })
                            {
                                await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                    Cb.Room(k, ut, "u" + ut + ": " + gesagt)));
                                await Task.Delay(500);
                            }
                            Log("CB > Teilnehmer + Zeilen, Kanal " + k);
                            cbReply = null;
                        }
                        else if (wie == "F5SHIFT")
                        {
                            // Beim Beitritt schreibt der Client die Kanalnummer
                            // als EIN BYTE an roomid+7 (0x12775bd1). Bei
                            // eingehenden Frames legt CCTN die unteren 11 Bit
                            // dagegen als WORT an roomid+6 ab (0x127758cb).
                            // Damit die Raumsuche trifft, muss der Kanal also
                            // um acht Bit nach links: kanal * 256.
                            int k = (kanal << 8) & 0x7FF;
                            foreach (int ut in new[] { 2, 3, 8, 0x0C })
                            {
                                await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                    Cb.Room(k, ut, "u" + ut + ": " + gesagt)));
                                await Task.Delay(400);
                            }
                            Log("CB > Zeilen mit verschobenem Kanal (" + k + ")");
                            cbReply = null;
                        }
                        else if (wie == "F5ROST")
                        {
                            // Vermutung: die unteren 11 Bit des Kopfes sind die
                            // Knotennummer des Sprechers, nicht der Raum. Erst
                            // einen Teilnehmer anmelden (Untertyp 0, drei
                            // Zeichenketten), dann von diesem Knoten reden.
                            int knoten = 1;
                            await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                Cb.Room(knoten, 0, absender, "", "")));
                            await Task.Delay(700);
                            foreach (int ut in new[] { 2, 3, 8, 0x0C })
                            {
                                await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                    Cb.Room(knoten, ut, "u" + ut + ": " + gesagt)));
                                await Task.Delay(400);
                            }
                            Log("CB > Teilnehmer + Zeilen (Knoten " + knoten + ")");
                            cbReply = null;
                        }
                        else if (wie == "F5TRY2")
                        {
                            // Die restlichen text-tragenden Untertypen:
                            // 8 (0x12773eec) und 0x0C (0x127740ed), je eine
                            // Zeichenkette bei Protokollstufe 1.
                            foreach (int ut in new[] { 8, 0x0C })
                            {
                                await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                    Cb.Room(kanal, ut, "u" + ut + ": " + gesagt)));
                                await Task.Delay(500);
                            }
                            Log("CB > Untertypen 8 und 0x0C geschickt");
                            cbReply = null;
                        }
                        else if (wie == "F5TRY")
                        {
                            // Untertyp 2 und 3 lesen bei Stufe 1 genau eine
                            // Zeichenkette (0x12773ca9 / 0x12773cc7) - beide
                            // in einem Lauf ausprobieren.
                            await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                Cb.Room(kanal, 2, "u2: " + gesagt)));
                            await Task.Delay(500);
                            await bplus.SendAsync(Hmi.Message(stream, Cb.TypeLine,
                                Cb.Room(kanal, 3, "u3: " + gesagt)));
                            Log("CB > Untertypen 2 und 3 geschickt");
                            cbReply = null;
                        }
                        else if (wie != null && wie.StartsWith("F5S"))
                        {
                            // F5S<n>: Typ 0xF5, Untertyp n, drei Zeichenketten
                            int ut;
                            if (!int.TryParse(wie.Substring(3), out ut)) ut = 0;
                            cbReply = Hmi.Message(stream, Cb.TypeLine,
                                Cb.Room(kanal, ut, absender, gesagt, ""));
                        }
                        else if (wie == "F5B")
                            cbReply = Hmi.Message(stream, Cb.TypeLine, Cb.Line(kanal, absender, gesagt));
                        else
                            cbReply = Hmi.Message(stream, Cb.TypeContent, Cb.Content(a, absender, gesagt));
                        // Der Standardweg (wie == null) hat oben schon protokolliert.
                        if (wie != null)
                            Log("CB > Zeile zurueckgespiegelt (" + wie + ")");
                    }
                    else if (type == Cb.TypeList)
                    {
                        var raeume = content.ChatRooms;
                        Log("CB > Raumliste (" + raeume.Count + ")");
                        cbReply = Hmi.Message(stream, Cb.TypeListReply, Cb.ListReply(raeume));
                    }
                    // Die uebrigen gemessenen Typen (0xE6/0xE7/0xE9/0xEF/0xF1/0xF9)
                    // erwarten keine Antwort; der Client sendet sie und laeuft weiter.
                    if (cbReply != null) await bplus.SendAsync(cbReply);

                    // Versuch (env CB_CHATTAG): direkt nach dem Beitritt eine
                    // Chat-Zeile nachschieben. Der Client fragt Rauminhalte nicht
                    // ab - der Host schickt sie von sich aus.
                    if (_cbNachJoin > 0)
                    {
                        string tagText = Environment.GetEnvironmentVariable("CB_CHATTAG");
                        int art;
                        if (tagText != null && int.TryParse(tagText, out art))
                        {
                            Log("CB > Chat-Zeile (art=" + art + ")");
                            await bplus.SendAsync(Hmi.Message(_cbNachJoin, Cb.TypeContent,
                                Cb.Content(art, "SysOp", "Willkommen im Raum!")));
                        }

                        // Reihenversuch (env CB_CHATSWEEP): je eine Zeile mit
                        // art 0..N, um zu sehen, welche Art im Chat-Fenster
                        // landet und welche anderswo (z.B. im Konto-Dialog).
                        // Kennungs-Reihenversuch direkt nach dem Beitritt: fuer
                        // jeden Kandidaten ein Teilnehmer, dessen NAME die
                        // Kennung traegt. Wer in "Who's Here" erscheint, zeigt,
                        // wie die Raeume aus der 0xEE-Liste belegt sind.
                        // Reihenversuch mit Zeitverzug: der Treiber schaltet nach
                        // dem Beitritt die Mitschrift ein ("Record Text"), danach
                        // landet jede dargestellte Zeile in
                        // C:\CServe\Support\<Raum>.txt - ein verlaesslicherer
                        // Pruefpunkt als eine Bildschirmaufnahme.
                        // Untertyp 0 legt den Teilnehmer nur global an. Die
                        // Zuordnung zum Raum machen vermutlich die Untertypen mit
                        // Byte-Nutzlast (4/5/9/0x0A/0x0B/0x1F) - Byte ist dann
                        // wohl der Index des zuvor gemeldeten Teilnehmers.
                        // Einer der Byte-Untertypen schaltet den Raum-Modus: mit
                        // Wert 0 meldet der Client "The floor is closed. To submit
                        // a question, click the Ask button." Also den Gegenwert
                        // probieren und danach Zeilen schicken.
                        // Einspeisung zur Laufzeit (env CB_INJECT=<datei>): der
                        // Emulator liest Zeilen der Form "<typ-hex> <nutzlast-hex>"
                        // aus der Datei und schickt sie in die LAUFENDE Sitzung.
                        // So lassen sich Varianten durchprobieren, ohne Client und
                        // Sitzung jedesmal neu aufzubauen.
                        string inj = Environment.GetEnvironmentVariable("CB_INJECT");
                        if (inj != null && !_injLaeuft)
                        {
                            _injLaeuft = true;
                            int strom7 = _cbNachJoin;
                            var _i = Task.Run(async () =>
                            {
                                while (true)
                                {
                                    await Task.Delay(500);
                                    string text;
                                    try
                                    {
                                        if (!File.Exists(inj)) continue;
                                        text = File.ReadAllText(inj);
                                        if (text.Trim().Length == 0) continue;
                                        File.WriteAllText(inj, "");
                                    }
                                    catch { continue; }

                                    foreach (string zeile in text.Split('\n'))
                                    {
                                        string z = zeile.Trim();
                                        if (z.Length == 0 || z.StartsWith("#")) continue;
                                        int leer = z.IndexOf(' ');
                                        if (leer < 0) continue;
                                        byte typ;
                                        if (!byte.TryParse(z.Substring(0, leer),
                                                System.Globalization.NumberStyles.HexNumber,
                                                null, out typ)) continue;
                                        string hex = z.Substring(leer + 1).Replace(" ", "");
                                        var roh = new byte[hex.Length / 2];
                                        for (int q = 0; q < roh.Length; q++)
                                            roh[q] = Convert.ToByte(hex.Substring(q * 2, 2), 16);
                                        await bplus.SendAsync(Hmi.Message(strom7, typ, roh));
                                        Log("CB > eingespeist: Typ 0x" + typ.ToString("X2")
                                            + " (" + roh.Length + " Byte)");
                                        await Task.Delay(120);
                                    }
                                }
                            });
                        }

                        // Rohes Durchprobieren: alle text-tragenden Untertypen
                        // (2/3/8/0x0C) mit jedem Kopfwert 0..31 und zusaetzlich
                        // den Raum-Kodierungen. Jede Zeile traegt ihre Herkunft
                        // im Text; was im Mitschnitt landet, ist die Loesung.
                        // Zweite Runde: Untertyp 6 (liest bei Stufe 1 genau eine
                        // Zeichenkette, eigener FORMCB-Handler 0x124c29f0) ueber
                        // alle Kopfwerte, dazu Untertyp 0 mit dem Text in jeder
                        // der drei Positionen.
                        if (Environment.GetEnvironmentVariable("CB_ECHO") == "F5BRUTE6")
                        {
                            int strom6 = _cbNachJoin;
                            var _c = Task.Run(async () =>
                            {
                                await Task.Delay(95000);
                                int n = 0;
                                foreach (int k in new[] { 0, 1, 2, 3, 4, 8, 16, 32, 64,
                                                          128, 256, 257, 512, 768, 1024, 2047 })
                                {
                                    await bplus.SendAsync(Hmi.Message(strom6, Cb.TypeLine,
                                        Cb.Room(k, 6, "U6K" + k)));
                                    n++; await Task.Delay(120);
                                }
                                foreach (int k in new[] { 0, 1, 256 })
                                {
                                    await bplus.SendAsync(Hmi.Message(strom6, Cb.TypeLine,
                                        Cb.Room(k, 0, "P1K" + k, "b", "c")));
                                    await Task.Delay(120);
                                    await bplus.SendAsync(Hmi.Message(strom6, Cb.TypeLine,
                                        Cb.Room(k, 0, "a", "P2K" + k, "c")));
                                    await Task.Delay(120);
                                    await bplus.SendAsync(Hmi.Message(strom6, Cb.TypeLine,
                                        Cb.Room(k, 0, "a", "b", "P3K" + k)));
                                    n += 3; await Task.Delay(120);
                                }
                                Log("CB > Runde 2 durchprobiert: " + n);
                            });
                        }

                        if (Environment.GetEnvironmentVariable("CB_ECHO") == "F5BRUTE")
                        {
                            int strom5 = _cbNachJoin;
                            var _b = Task.Run(async () =>
                            {
                                await Task.Delay(40000);   // Mitschrift einschalten lassen
                                int n = 0;
                                foreach (int ut in new[] { 2, 3, 8, 0x0C })
                                {
                                    foreach (int k in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8,
                                                              16, 32, 64, 128, 256, 257,
                                                              512, 768, 1024, 1280, 2047 })
                                    {
                                        await bplus.SendAsync(Hmi.Message(strom5, Cb.TypeLine,
                                            Cb.Room(k, ut, "U" + ut + "K" + k)));
                                        n++;
                                        await Task.Delay(120);
                                    }
                                }
                                Log("CB > Durchprobiert: " + n + " Zeilen-Varianten");
                            });
                        }

                        // Teilnehmerliste als EIN Frame mit mehreren Eintraegen -
                        // der Rahmen beginnt mit einer Anzahl, bisher immer 1.
                        if (Environment.GetEnvironmentVariable("CB_ECHO") == "F5ROSTER")
                        {
                            int strom4 = _cbNachJoin;
                            int k4 = (_cbKanal << 8) & 0x7FF;
                            var ____ = Task.Run(async () =>
                            {
                                await Task.Delay(1500);
                                await bplus.SendAsync(Hmi.Message(strom4, Cb.TypeLine,
                                    Cb.RoomListe(k4, 0,
                                        new[] { "77712,100", "Emulator", "" },
                                        new[] { "70006,101", "RetroFan",  "" },
                                        new[] { "71234,567", "SysOp",     "" })));
                                Log("CB > Teilnehmerliste als ein Frame (3 Eintraege)");
                                await Task.Delay(25000);
                                foreach (int ut in new[] { 2, 3 })
                                {
                                    await bplus.SendAsync(Hmi.Message(strom4, Cb.TypeLine,
                                        Cb.Room(k4, ut, "LISTE-U" + ut)));
                                    await Task.Delay(400);
                                }
                                Log("CB > Zeilen nach Teilnehmerliste");
                            });
                        }

                        if (Environment.GetEnvironmentVariable("CB_ECHO") == "F5OPEN")
                        {
                            int strom3 = _cbNachJoin;
                            int k3 = (_cbKanal << 8) & 0x7FF;
                            var ___ = Task.Run(async () =>
                            {
                                await Task.Delay(1500);
                                foreach (int ut in new[] { 4, 5, 9, 0x0A, 0x0B, 0x1F })
                                {
                                    await bplus.SendAsync(Hmi.Message(strom3, Cb.TypeLine,
                                        Cb.RoomByte(k3, ut, 1)));
                                    await Task.Delay(300);
                                }
                                Log("CB > Byte-Untertypen mit Wert 1");
                                await Task.Delay(25000);       // Mitschrift einschalten lassen
                                foreach (int ut in new[] { 2, 3, 8, 0x0C })
                                {
                                    await bplus.SendAsync(Hmi.Message(strom3, Cb.TypeLine,
                                        Cb.Room(k3, ut, "OFFEN-U" + ut)));
                                    await Task.Delay(300);
                                }
                                Log("CB > Zeilen bei offenem Rederecht");
                            });
                        }

                        if (Environment.GetEnvironmentVariable("CB_ECHO") == "F5ATTACH")
                        {
                            int strom2 = _cbNachJoin;
                            int k2 = (_cbKanal << 8) & 0x7FF;
                            var __ = Task.Run(async () =>
                            {
                                await Task.Delay(1500);
                                await bplus.SendAsync(Hmi.Message(strom2, Cb.TypeLine,
                                    Cb.Room(k2, 0, "77712,100", "Emulator", "Gast")));
                                await Task.Delay(600);
                                foreach (int ut in new[] { 4, 5, 9, 0x0A, 0x0B, 0x1F })
                                {
                                    await bplus.SendAsync(Hmi.Message(strom2, Cb.TypeLine,
                                        Cb.RoomByte(k2, ut, 0)));
                                    await Task.Delay(400);
                                }
                                Log("CB > Teilnehmer + 6 Byte-Untertypen");
                            });
                        }

                        if (Environment.GetEnvironmentVariable("CB_ECHO") == "F5LOG")
                        {
                            int strom = _cbNachJoin;
                            var _ = Task.Run(async () =>
                            {
                                await Task.Delay(45000);
                                foreach (int k in new[] { 0, 1, 256 })
                                    foreach (int ut in new[] { 2, 3, 8, 0x0C })
                                    {
                                        await bplus.SendAsync(Hmi.Message(strom, Cb.TypeLine,
                                            Cb.Room(k, ut, "K" + k + "U" + ut)));
                                        await Task.Delay(250);
                                    }
                                Log("CB > 12 Zeilen-Varianten geschickt");
                            });
                        }

                        if (Environment.GetEnvironmentVariable("CB_ECHO") == "F5KSWEEP")
                        {
                            // Alle DREI Zeichenketten belegen: das Who's-Here-
                            // Fenster hat die Spalten "Nickname" und "Member ID",
                            // FORMCB 0x12499180 liest rec+4, rec+8 und rec+0xC.
                            foreach (int k in new[] { 0, 1, 256 })
                            {
                                await bplus.SendAsync(Hmi.Message(_cbNachJoin, Cb.TypeLine,
                                    Cb.Room(k, 0, "77" + k + ",100", "Nick" + k, "Info" + k)));
                                await Task.Delay(400);
                            }
                            Log("CB > Teilnehmer mit vollen Feldern (0/1/256)");
                        }

                        string sweep = Environment.GetEnvironmentVariable("CB_CHATSWEEP");
                        int bis;
                        if (sweep != null && int.TryParse(sweep, out bis))
                        {
                            for (int k = 0; k <= bis; k++)
                            {
                                Log("CB > Probe art=" + k);
                                await bplus.SendAsync(Hmi.Message(_cbNachJoin, Cb.TypeContent,
                                    Cb.Content(k, "art" + k, "Zeile mit art " + k)));
                                await Task.Delay(400);
                            }
                        }
                        _cbNachJoin = 0;
                    }
                    continue;
                }

                byte[] reply;
                switch (type)
                {
                    case Hmi.TypeOpen:
                        {
                            r.Word();                       // Merkmale des Clients
                            string want = r.Str();
                            if (!string.IsNullOrEmpty(want)) currentPage = want;
                            HmiPage page = content.Lookup(currentPage);
                            Log("HMI > Sitzung oeffnen, Startseite " + page.Name);
                            reply = Hmi.Message(stream, Hmi.TypeOpenReply,
                                Hmi.OpenReply(content.Greeting, content.ServiceName, page.Title));
                            break;
                        }

                    case Hmi.TypeGetPage:
                        {
                            currentPage = r.Str();
                            HmiPage page = content.Lookup(currentPage);
                            reply = Deliver(stream, page);
                            break;
                        }

                    case Hmi.TypeSelect:
                        {
                            string from = r.Str();
                            int index = r.Varint();
                            HmiPage page = content.Follow(from, index);
                            currentPage = page.Name;
                            Log("HMI > Eintrag " + index + " von " + from + " -> " + page.Name);
                            reply = Deliver(stream, page);
                            break;
                        }

                    case Hmi.TypeFind:
                        {
                            // Dienstsuche aus dem "Services Search"-Fenster
                            // (nativer Dialog in CS3.EXE). Request gemessen und
                            // verifiziert:  Byte art (0x14), Text suchbegriff.
                            //
                            // Antwort: Typ 0x22 (kein 0x27 - per Haltepunkt auf
                            // dem Seiten-Leser widerlegt), verarbeitet vom Parser
                            // CS3.EXE 0x43f060. Die Feldstruktur folgt der aus dem
                            // Schwester-Parser 0x1276a9a3 dekodierten CompuServe-
                            // Suchergebnis-Konvention (Hmi.SearchReply). Verifiziert
                            // ist der Antworttyp, das fuehrende Byte und dass eine
                            // solche Antwort den Client nicht aus dem Takt bringt;
                            // die sichtbare Trefferanzeige ist unter wine 9.0 nicht
                            // pruefbar (Dialog rendert blank). Details in SUCHE.md.
                            int art = r.Byte();
                            string query = r.Str();
                            var results = content.FindServices(query);
                            Log("HMI < Dienstsuche art=0x" + art.ToString("X2") +
                                " '" + query + "' -> " + results.Count + " Treffer");
                            reply = Hmi.Message(stream, Hmi.TypeFindReply,
                                Hmi.SearchReply(results));
                            break;
                        }

                    case Hmi.TypeLookup:
                        {
                            // <merkmale> [<wort>] <anzahl> <name>...
                            int f = r.Byte();
                            if ((f & 0x80) != 0) r.Word();
                            int count = r.Byte();
                            var namen = new List<string>();
                            for (int i = 0; i < count; i++) namen.Add(r.Str());
                            Log("HMI > Verzeichnis: " + string.Join(", ", namen.ToArray()));
                            reply = Hmi.Message(stream, Hmi.TypeLookupReply,
                                Hmi.LookupReply(count));
                            break;
                        }

                    case Hmi.TypeLogoff:
                        Log("Client meldet sich ab");
                        return;

                    case Hmi.TypeTextFirst:
                        {
                            string name = r.Str();
                            r.Word();
                            int max = r.Word();
                            HmiPage page = content.Lookup(name);
                            _articleText = JoinLines(page.Lines);
                            _articlePos = 0;
                            Log("HMI > Text von " + page.Name + " anfangen");
                            reply = NextTextChunk(stream, Hmi.TypeTextFirst, max);
                            break;
                        }

                    case Hmi.TypeTextNext:
                        {
                            int max = r.Word();
                            reply = NextTextChunk(stream, Hmi.TypeTextNext, max);
                            break;
                        }

                    case Hmi.TypeGetItems:
                        {
                            // Der Client fragt nach Eintraegen ab einer Nummer.
                            // Die Seite hat er schon, er will nur wissen, ob es
                            // weitere gibt - also die Liste ab dieser Nummer.
                            string name = r.Str();
                            r.Byte();
                            int from = r.Varint();
                            HmiPage page = content.Lookup(name);
                            var rest = new List<HmiItem>();
                            for (int i = from - 1; i >= 0 && i < page.Items.Count; i++)
                                rest.Add(page.Items[i]);
                            // Paging-Protokoll (gemessen am Client, CS3.EXE
                            // 0x418561/0x418575): der Client fragt Seiten zu je
                            // 0x0F Eintraegen ab "from" und wertet die Anzahl aus:
                            //   count == 0     -> Abbruch (Fehler)
                            //   count <  0x0F  -> Liste zu Ende
                            //   count == 0x0F  -> er fragt die naechste Seite
                            // Deshalb nie mehr als 0x0F Eintraege auf einmal
                            // liefern, sonst verschluckt der Client den Rest.
                            const int SeitenGroesse = 0x0F;
                            if (rest.Count > SeitenGroesse)
                                rest.RemoveRange(SeitenGroesse, rest.Count - SeitenGroesse);
                            Log("HMI > Eintraege ab " + from + " zu " + page.Name +
                                ": " + rest.Count);
                            reply = Hmi.Message(stream, Hmi.TypeItems, Hmi.Items(rest));
                            break;
                        }

                    default:
                        // Lebenszeichen (0x0F), Sitzungsanfrage (0x0B) und alles
                        // uebrige beantwortet ein echter Host mit einer Quittung,
                        // die den quittierten Typ traegt (CCTN240C 0x12768ccc).
                        //
                        // Quittungen gehen immer ueber Strom 1, auch wenn die
                        // Anfrage auf einem anderen Strom kam. Nur Strom 1 ist
                        // von Anfang an offen; alles andere verwirft der Client
                        // stillschweigend, bis der Strom mit 0x20 geoeffnet
                        // wurde. Gemessen: eine Quittung auf Strom 3 kommt bei
                        // 0x12768804 nie an, dieselbe auf Strom 1 sofort.
                        // Fuer Typen unter 0x20 prueft der Client den Strom
                        // ohnehin nicht (0x12768b00), nur fuer Typen ab 0x20
                        // (0x12768f99).
                        reply = Hmi.Ack(1, type);
                        break;
                }

                if (reply == null) continue;   // Diagnose: bewusst keine Antwort

                await Task.Delay(120);
                await bplus.SendAsync(reply);

                if (!settled)
                {
                    // Die allererste Antwort nach dem B+-Aufbau verschluckt der
                    // Client immer - unabhaengig davon, wie lange man wartet
                    // (gemessen mit 120 ms, 300 ms und 900 ms). Erst die zweite
                    // erreicht 0x12768804. Bleibt sie aus, laeuft das
                    // Lebenszeichen in ord166 (0x12765f9e) in seine volle Frist
                    // von HMIMaxTime/2 - bei Werkseinstellung 60 s, in denen
                    // WinCIM "Accessing service" anzeigt.
                    //
                    // Genau zweimal senden, nicht oefter: ueberzaehlige
                    // Quittungen werden von den naechsten Wartestellen
                    // eingesammelt und bringen den Ablauf durcheinander (dann
                    // faellt das 0x20 aus und der Client meldet sich ab).
                    settled = true;
                    await Task.Delay(300);
                    Log("HMI > Erstquittung wiederholt (Client verschluckt die erste)");
                    await bplus.SendAsync(reply);
                }


            }

            Log("HMI-Sitzung beendet");
        }

        /// <summary>
        /// Terminal-Identifikation, wie sie ein echter CIS-Host durchfuehrt:
        /// Der Host sendet ESC I, das Terminal antwortet mit seiner Kennung.
        ///
        /// CSERVE.SCR faengt ESC I im Label Logon_Wait ab und antwortet mit
        /// "sendi %ESCIResponse". WinCIM 3.0.2 schickt zum Beispiel:
        ///
        ///   #WinCIM:3.0.1:WN6,PB,DT,CA,GF,GJ,GP,GJP,GI188780438,+,MS,AP,PB,
        ///   LA1,CH1,CO0,+4657&lt;CR&gt;
        ///
        /// Die Zahl hinter dem letzten '+' ist die 16-Bit-Summe aller Bytes
        /// davor (das '+' eingeschlossen). Aeltere Clients melden stattdessen
        /// die Kurzform ";HMI*PC3".
        /// </summary>
        private async Task<string> InterrogateTerminalAsync()
        {
            _rx.Length = 0;
            Log("Sende ESC I (Terminal-Identifikation)");
            await SendRawAsync("\u001bI");

            string id = await ReadLineAsync(8000);
            if (string.IsNullOrEmpty(id))
            {
                Log("Keine Antwort auf ESC I - Client meldet keine Kennung");
                return null;
            }

            Log("Terminal-Kennung: " + id);
            _terminalId = id;

            int plus = id.LastIndexOf('+');
            if (plus > 0 && plus < id.Length - 1)
            {
                int claimed;
                if (int.TryParse(id.Substring(plus + 1), out claimed))
                {
                    int sum = 0;
                    for (int i = 0; i <= plus; i++)
                        sum = (sum + (byte)id[i]) & 0xFFFF;

                    Log(sum == claimed
                        ? "Kennungspruefsumme OK (" + claimed + ")"
                        : "Kennungspruefsumme falsch: erwartet " + sum + ", gemeldet " + claimed);
                }
            }

            return id;
        }

        private async Task SendWelcomeAsync()
        {
            // CSERVE.SCR (Logon_Wait) beendet sich erfolgreich, sobald es
            // "CompuServe" sieht.
            await SendRawAsync("\r\n\r\nWelcome to CompuServe Information Service\r\n");
            await SendRawAsync("Welcome, " + _userId + "\r\n\r\n");
            await SendRawAsync("    1-10  Service Areas\r\n");
            await SendRawAsync("    GO    Navigate\r\n");
            await SendRawAsync("    OFF   Sign off\r\n\r\n");
        }

        private async Task<int> ProcessCommandAsync(string input)
        {
            string cmd = input.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(cmd)) return 0;

            if (cmd == "BYE" || cmd == "EXIT" || cmd == "OFF" || cmd == "QUIT")
            {
                await SendRawAsync("\r\nThank you for using CompuServe!\r\nNO CARRIER\r\n");
                return -1;
            }

            if (cmd == "HELP" || cmd == "?")
            {
                await SendRawAsync(CIS3Protocol.GetHelpText());
                return 0;
            }

            if (cmd == "TIME")
            {
                await SendRawAsync(CIS3Protocol.GetTimeInfo());
                return 0;
            }

            if (cmd == "WHO")
            {
                await SendRawAsync(CIS3Protocol.GetUserInfo(_userId, _loginTime,
                    string.IsNullOrEmpty(_currentForum) ? "TOP" : _currentForum));
                return 0;
            }

            if (cmd == "TOP")
            {
                _currentForum = "";
                await SendRawAsync(CIS3Protocol.GetMainMenu());
                return 0;
            }

            if (cmd.StartsWith("GO "))
            {
                string service = cmd.Substring(3).Trim();
                string title;
                if (CIS3Protocol.ServiceAreas.TryGetValue(service, out title))
                {
                    _currentForum = service;
                    await SendRawAsync(CIS3Protocol.GetServiceWelcome(title));
                }
                else
                {
                    await SendRawAsync("\r\nUnknown service: " + service + "\r\n");
                }
                return 0;
            }

            await SendRawAsync(CIS3Protocol.GetUnknownCommandError(cmd));
            return 0;
        }

        // ------------------------------------------------------------------
        // Ein-/Ausgabe
        // ------------------------------------------------------------------

        /// <summary>Liest, was gerade da ist, in den Empfangspuffer.</summary>
        private async Task<bool> PumpAsync(int timeoutMs)
        {
            var watch = Stopwatch.StartNew();
            while (_isConnected && watch.ElapsedMilliseconds < timeoutMs)
            {
                if (_stream.DataAvailable)
                {
                    int read = await _stream.ReadAsync(_ioBuffer, 0, _ioBuffer.Length);
                    if (read <= 0)
                    {
                        _isConnected = false;
                        return false;
                    }

                    if (_isAuthenticated)
                    {
                        // Nach der Anmeldung spricht WinCIM HMI (binaer).
                        // Mitschreiben, damit man sieht, was der Client will.
                        Log("RX " + read + " Byte: " + Dump(_ioBuffer, read));
                    }

                    for (int i = 0; i < read; i++)
                    {
                        byte b = _ioBuffer[i];
                        if (b == ENQ)
                        {
                            await _stream.WriteAsync(new byte[] { ACK }, 0, 1);
                            await _stream.FlushAsync();
                            continue;
                        }
                        _rx.Append((char)b);
                    }
                    return true;
                }
                await Task.Delay(20);
            }
            return false;
        }

        private static string Dump(byte[] data, int count)
        {
            int shown = Math.Min(count, 64);
            var hex = new StringBuilder();
            var txt = new StringBuilder();
            for (int i = 0; i < shown; i++)
            {
                hex.Append(data[i].ToString("X2")).Append(' ');
                txt.Append((data[i] >= 32 && data[i] < 127) ? (char)data[i] : '.');
            }
            if (count > shown) hex.Append("...");
            return hex.ToString() + " |" + txt.ToString() + "|";
        }

        private async Task<bool> WaitForAsync(Func<string, bool> condition, int timeoutMs)
        {
            var watch = Stopwatch.StartNew();
            if (condition(_rx.ToString())) return true;

            while (_isConnected && watch.ElapsedMilliseconds < timeoutMs)
            {
                if (!await PumpAsync(500)) continue;
                if (condition(_rx.ToString())) return true;
            }
            return false;
        }

        /// <summary>
        /// Liest eine mit CR und/oder LF abgeschlossene Zeile aus dem
        /// Empfangspuffer. Liefert null bei Timeout oder Verbindungsabbruch.
        /// </summary>
        private async Task<string> ReadLineAsync(int timeoutMs)
        {
            var watch = Stopwatch.StartNew();
            while (_isConnected)
            {
                string line = TakeLine();
                if (line != null) return line;

                if (watch.ElapsedMilliseconds >= timeoutMs) return null;
                await PumpAsync(500);
            }
            return null;
        }

        private string TakeLine()
        {
            string text = _rx.ToString();
            int end = -1;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == (char)CR || text[i] == (char)LF) { end = i; break; }
            }
            if (end < 0) return null;

            string line = text.Substring(0, end);

            int consume = end + 1;
            if (consume < text.Length &&
                text[end] == (char)CR && text[consume] == (char)LF)
            {
                consume++;
            }
            _rx.Remove(0, consume);

            // Fuehrende Steuerzeichen (z.B. Reste vom vorigen Zeilenende) weg.
            return line.Trim('\0', '\r', '\n', '\u0003');
        }

        private async Task SendRawAsync(string text)
        {
            if (!_isConnected || _stream == null) return;
            try
            {
                byte[] data = Encoding.ASCII.GetBytes(text);
                await _stream.WriteAsync(data, 0, data.Length);
                await _stream.FlushAsync();
            }
            catch
            {
                _isConnected = false;
            }
        }

        public void Disconnect(string reason)
        {
            var ignored = DisconnectAsync(reason);
        }

        private async Task DisconnectAsync(string reason)
        {
            if (Interlocked.Exchange(ref _disconnecting, 1) != 0) return;

            // Dem Gegenueber Zeit lassen, die letzte Ausgabe (z.B. "No." oder
            // "? LOG INE") noch zu lesen, bevor der Socket zugeht.
            if (_isConnected) await Task.Delay(250);

            _isConnected = false;
            try
            {
                if (_stream != null) _stream.Close();
                if (_client != null) _client.Close();
            }
            catch { }

            Log("Beendet: " + reason);
            var handler = OnDisconnected;
            if (handler != null) handler(this, _sessionId);
        }

        private void Log(string message)
        {
            var handler = OnLogMessage;
            if (handler != null)
                handler(this, "[" + _sessionId.Substring(0, 8) + "] " + message);
        }
    }
}
