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
    /// CompuServe CIS 3 Protocol Handler
    /// Implementiert das CompuServe Information Service Protocol Version 3
    /// </summary>
    public static class CIS3Protocol
    {
        // CIS 3 Steuerzeichen
        public const char ENQ = '\x05';  // Enquiry
        public const char ACK = '\x06';  // Acknowledge
        public const char NAK = '\x15';  // Negative Acknowledge
        public const char ETX = '\x03';  // End of Text
        public const char STX = '\x02';  // Start of Text
        public const char DC1 = '\x11';  // Device Control 1 (XON)
        public const char DC3 = '\x13';  // Device Control 3 (XOFF)
        public const char ESC = '\x1B';  // Escape
        public const char CR = '\r';     // Carriage Return
        public const char LF = '\n';     // Line Feed

        // CIS 3 Befehle
        public const string CMD_GO = "GO";
        public const string CMD_HELP = "HELP";
        public const string CMD_OFF = "OFF";
        public const string CMD_BYE = "BYE";
        public const string CMD_TOP = "TOP";
        public const string CMD_MENU = "MENU";
        public const string CMD_FIND = "FIND";
        public const string CMD_SET = "SET";
        public const string CMD_WHO = "WHO";
        public const string CMD_TIME = "TIME";
        public const string CMD_MAIL = "MAIL";
        public const string CMD_FORUM = "FORUM";
        public const string CMD_NEWS = "NEWS";
        public const string CMD_WEATHER = "WEATHER";
        public const string CMD_STOCKS = "STOCKS";
        public const string CMD_CHAT = "CHAT";
        public const string CMD_FILES = "FILES";
        public const string CMD_DOWNLOAD = "DOWNLOAD";
        public const string CMD_UPLOAD = "UPLOAD";

        // Bekannte Service-Bereiche
        public static readonly Dictionary<string, string> ServiceAreas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "MAIL", "CompuServe Mail" },
            { "EMAIL", "CompuServe Mail" },
            { "FORUM", "Forum-Dienste" },
            { "NEWS", "Nachrichten" },
            { "WEATHER", "Wetterdienst" },
            { "STOCKS", "Börsenkurse" },
            { "CHAT", "CB Simulator" },
            { "CB", "CB Simulator" },
            { "FILES", "Dateibibliothek" },
            { "LIBRARY", "Dateibibliothek" },
            { "GAMES", "Spielebereich" },
            { "TRAVEL", "Reisedienste" },
            { "SHOPPING", "Einkaufen" },
            { "REFERENCE", "Nachschlagewerke" },
            { "COMPUTERS", "Computerbereich" },
            { "PRACTICE", "Übungsbereich" }
        };

        /// <summary>
        /// Generiert die Willkommensnachricht
        /// </summary>
        public static string GetWelcomeMessage()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("??????????????????????????????????????????????????????????????");
            sb.AppendLine("?                                                            ?");
            sb.AppendLine("?     ??????? ??????? ????   ??????????? ???   ???           ?");
            sb.AppendLine("?    ?????????????????????? ????????????????   ???           ?");
            sb.AppendLine("?    ???     ???   ?????????????????????????   ???           ?");
            sb.AppendLine("?    ???     ???   ????????????????????? ???   ???           ?");
            sb.AppendLine("?    ???????????????????? ??? ??????     ?????????           ?");
            sb.AppendLine("?     ??????? ??????? ???     ??????      ???????            ?");
            sb.AppendLine("?                                                            ?");
            sb.AppendLine("?            ??????????????????????? ???   ???????????       ?");
            sb.AppendLine("?            ???????????????????????????   ???????????       ?");
            sb.AppendLine("?            ??????????????  ???????????   ?????????         ?");
            sb.AppendLine("?            ??????????????  ???????????? ??????????         ?");
            sb.AppendLine("?            ???????????????????  ??? ??????? ????????       ?");
            sb.AppendLine("?            ???????????????????  ???  ?????  ????????       ?");
            sb.AppendLine("?                                                            ?");
            sb.AppendLine("?        CompuServe Information Service - Version 3.0        ?");
            sb.AppendLine("?                    Server Emulator                         ?");
            sb.AppendLine("?                                                            ?");
            sb.AppendLine("??????????????????????????????????????????????????????????????");
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>
        /// Generiert den Login-Prompt
        /// </summary>
        public static string GetLoginPrompt()
        {
            return "User ID: ";
        }

        /// <summary>
        /// Generiert den Passwort-Prompt
        /// </summary>
        public static string GetPasswordPrompt()
        {
            return "Password: ";
        }

        /// <summary>
        /// Generiert eine Erfolgsmeldung nach dem Login
        /// </summary>
        public static string GetLoginSuccess(string userId, DateTime lastLogin)
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine($"Willkommen, {userId}!");
            sb.AppendLine($"Letzte Anmeldung: {lastLogin:dd.MM.yyyy HH:mm}");
            sb.AppendLine();
            sb.AppendLine("Geben Sie HELP ein für eine Liste der verfügbaren Befehle.");
            sb.AppendLine("Geben Sie GO <service> ein, um zu einem Dienst zu wechseln.");
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>
        /// Generiert den Hauptmenü-Prompt
        /// </summary>
        public static string GetMainPrompt()
        {
            return "CompuServe! ";
        }

        /// <summary>
        /// Generiert das Hauptmenü
        /// </summary>
        public static string GetMainMenu()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine("?              CompuServe Hauptmenü                        ?");
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine("?  1  Mail              - Elektronische Post               ?");
            sb.AppendLine("?  2  Forums            - Diskussionsforen                 ?");
            sb.AppendLine("?  3  News              - Aktuelle Nachrichten             ?");
            sb.AppendLine("?  4  Weather           - Wettervorhersage                 ?");
            sb.AppendLine("?  5  Stocks            - Börsenkurse                      ?");
            sb.AppendLine("?  6  Chat (CB)         - CB Simulator                     ?");
            sb.AppendLine("?  7  Files             - Dateibibliothek                  ?");
            sb.AppendLine("?  8  Games             - Spielebereich                    ?");
            sb.AppendLine("?  9  Shopping          - Online-Einkauf                   ?");
            sb.AppendLine("?  10 Reference         - Nachschlagewerke                 ?");
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine("?  Befehle: HELP, GO <service>, TOP, OFF                   ?");
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>
        /// Generiert die Hilfe-Ausgabe
        /// </summary>
        public static string GetHelpText()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine("?              CompuServe Hilfe                            ?");
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine("?  GO <service>  - Wechselt zu einem Dienst                ?");
            sb.AppendLine("?  TOP           - Zurück zum Hauptmenü                    ?");
            sb.AppendLine("?  MENU          - Zeigt das aktuelle Menü                 ?");
            sb.AppendLine("?  HELP          - Zeigt diese Hilfe                       ?");
            sb.AppendLine("?  FIND <text>   - Sucht nach Diensten                     ?");
            sb.AppendLine("?  WHO           - Zeigt Benutzerinformationen             ?");
            sb.AppendLine("?  TIME          - Zeigt die aktuelle Uhrzeit              ?");
            sb.AppendLine("?  SET           - Benutzereinstellungen                   ?");
            sb.AppendLine("?  OFF / BYE     - Abmelden und Verbindung beenden         ?");
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine("?  Dienste: MAIL, FORUM, NEWS, WEATHER, STOCKS, CHAT,      ?");
            sb.AppendLine("?           FILES, GAMES, SHOPPING, REFERENCE              ?");
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>
        /// Generiert eine Fehlermeldung für unbekannte Befehle
        /// </summary>
        public static string GetUnknownCommandError(string command)
        {
            return $"\r\n?? Unbekannter Befehl: {command}\r\nGeben Sie HELP ein für eine Liste der Befehle.\r\n";
        }

        /// <summary>
        /// Generiert die Abmeldungsnachricht
        /// </summary>
        public static string GetLogoffMessage()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine("?                                                          ?");
            sb.AppendLine("?    Vielen Dank für Ihren Besuch bei CompuServe!          ?");
            sb.AppendLine("?                                                          ?");
            sb.AppendLine("?    Auf Wiedersehen!                                      ?");
            sb.AppendLine("?                                                          ?");
            sb.AppendLine("????????????????????????????????????????????????????????????");
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>
        /// Generiert eine Service-Begrüßung
        /// </summary>
        public static string GetServiceWelcome(string serviceName)
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine($"??????????????????????????????????????????????????????????");
            sb.AppendLine($"  {serviceName}");
            sb.AppendLine($"??????????????????????????????????????????????????????????");
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>
        /// Formatiert eine Nachricht mit Zeilenumbrüchen
        /// </summary>
        public static string FormatLine(string text)
        {
            return text + "\r\n";
        }

        /// <summary>
        /// Parst einen Befehl und gibt Befehl und Argumente zurück
        /// </summary>
        public static void ParseCommand(string input, out string command, out string arguments)
        {
            command = string.Empty;
            arguments = string.Empty;

            if (string.IsNullOrWhiteSpace(input))
                return;

            input = input.Trim();
            var spaceIndex = input.IndexOf(' ');

            if (spaceIndex == -1)
            {
                command = input.ToUpperInvariant();
                return;
            }

            command = input.Substring(0, spaceIndex).ToUpperInvariant();
            arguments = input.Substring(spaceIndex + 1).Trim();
        }

        /// <summary>
        /// Generiert Zeitinformationen
        /// </summary>
        public static string GetTimeInfo()
        {
            var now = DateTime.Now;
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine($"  Aktuelle Zeit: {now:HH:mm:ss}");
            sb.AppendLine($"  Datum: {now:dddd, dd. MMMM yyyy}");
            sb.AppendLine($"  Zeitzone: {TimeZoneInfo.Local.DisplayName}");
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>
        /// Generiert Benutzerinformationen
        /// </summary>
        public static string GetUserInfo(string userId, DateTime loginTime, string currentService)
        {
            var sessionDuration = DateTime.Now - loginTime;
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("  Benutzerinformationen:");
            sb.AppendLine($"  ?????????????????????????????????????");
            sb.AppendLine($"  User ID:           {userId}");
            sb.AppendLine($"  Angemeldet seit:   {loginTime:HH:mm:ss}");
            sb.AppendLine($"  Online-Zeit:       {sessionDuration.Hours:D2}:{sessionDuration.Minutes:D2}:{sessionDuration.Seconds:D2}");
            sb.AppendLine($"  Aktueller Dienst:  {currentService}");
            sb.AppendLine();
            return sb.ToString();
        }
    }
}
