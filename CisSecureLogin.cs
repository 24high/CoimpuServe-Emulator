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
using System.Security.Cryptography;
using System.Text;

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// CompuServe Secure Login Protocol (SLP), wie er von WinCIM 3.x /
    /// CCTN240C.DLL implementiert wird (Skript-Befehle "encode" und "approve",
    /// siehe SECLOG.SCR).
    ///
    /// Rekonstruiert aus CCTN240C.DLL (Imagebase 0x12740000):
    ///   0x12755e2f  Checksumme (16-Bit-Einerkomplement, auf 8 Bit gefaltet)
    ///   0x12755f05  Base64-Encoder (Nutzdaten + Checksummenbyte, Zeilen a 76
    ///               Zeichen, getrennt durch ein einzelnes CR)
    ///   0x1275627e  Base64-Decoder (prueft die Checksumme, Fehlercode 3 sonst)
    ///   0x1274ca95  "encode"   -> UserResponse
    ///   0x1274cf6a  "approve"  -> prueft HostResponse, leitet Session-Key ab
    ///
    /// Ablauf auf der Leitung:
    ///   Host   -> "RA:\r\n" + Encode(HostChallenge)  + ".\r\n"
    ///   Client -> "RB:\r\n" + Encode(MicroChallenge) + ".\r\n"
    ///   Client -> "UR:\r\n" + UserResponse           + ".\r\n"
    ///   Host   -> "HR:\r\n" + HostResponse           + ".\r\n"   (oder "No.")
    ///
    /// Alle Formeln wurden gegen die Original-DLL verifiziert.
    /// </summary>
    public static class CisSecureLogin
    {
        /// <summary>Zeilenbreite des CompuServe-Base64 (0x4C).</summary>
        public const int LineWidth = 76;

        /// <summary>Konstanter 48-Byte-Nullblock zwischen Schluessel und Challenges.</summary>
        public const int PadLength = 0x30;

        private const string Alphabet =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

        private static readonly Random _random = new Random();

        /// <summary>
        /// 8-Bit-Pruefsumme: Summe aller 16-Bit-Worte (little endian), auf
        /// 16 und dann auf 8 Bit gefaltet, anschliessend invertiert.
        /// </summary>
        public static byte Checksum(byte[] data)
        {
            if (data == null) return 0xFF;

            uint sum = 0;
            int i = 0;
            int n = data.Length;

            while (n > 1)
            {
                sum += (uint)(data[i] | (data[i + 1] << 8));
                i += 2;
                n -= 2;
            }
            if (n > 0)
                sum += data[i];

            while ((sum & 0xFFFF0000u) != 0)
                sum = (sum >> 16) + (sum & 0xFFFF);
            while ((sum & 0xFFFFFF00u) != 0)
                sum = (sum & 0xFF) + (sum >> 8);

            return (byte)(~sum);
        }

        /// <summary>
        /// CompuServe-Base64: kodiert data gefolgt vom Pruefsummenbyte,
        /// umbrochen alle 76 Zeichen mit einem einzelnen CR.
        /// </summary>
        public static string Encode(byte[] data)
        {
            if (data == null) data = new byte[0];

            byte[] work = new byte[data.Length + 1];
            Buffer.BlockCopy(data, 0, work, 0, data.Length);
            work[data.Length] = Checksum(data);

            var sb = new StringBuilder();
            int column = 0;

            for (int i = 0; i < work.Length; i += 3)
            {
                int b0 = work[i];
                int b1 = (i + 1 < work.Length) ? work[i + 1] : 0;
                int b2 = (i + 2 < work.Length) ? work[i + 2] : 0;
                int v = (b0 << 16) | (b1 << 8) | b2;

                char[] quad = new char[4];
                quad[0] = Alphabet[(v >> 18) & 0x3F];
                quad[1] = Alphabet[(v >> 12) & 0x3F];
                quad[2] = (i + 1 < work.Length) ? Alphabet[(v >> 6) & 0x3F] : '=';
                quad[3] = (i + 2 < work.Length) ? Alphabet[v & 0x3F] : '=';

                for (int q = 0; q < 4; q++)
                {
                    if (column == LineWidth)
                    {
                        sb.Append('\r');
                        column = 0;
                    }
                    sb.Append(quad[q]);
                    column++;
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Gegenstueck zu <see cref="Encode"/>. Liefert null, wenn der Block
        /// ungueltig ist oder die Pruefsumme nicht passt - genau wie der
        /// Decoder in CCTN240C.DLL (Fehlercode 2 bzw. 3).
        /// </summary>
        public static byte[] Decode(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            // 1. Validierungslauf (entspricht dem ersten Durchlauf der DLL).
            int quantum = 0;
            foreach (char c in text)
            {
                if (c == '\0') break;
                if (c > 0x7F) return null;
                if (char.IsWhiteSpace(c)) continue;
                if (c == '.') continue;
                if (char.IsLetterOrDigit(c) || c == '+' || c == '/' || c == '=')
                {
                    quantum++;
                    continue;
                }
                return null;
            }
            if (quantum == 0 || quantum > 1000 || (quantum % 4) != 0)
                return null;

            // 2. Dekodierlauf. '=' und '.' beenden die Nutzdaten.
            byte[] raw = new byte[(quantum / 4) * 3];
            int outLen = 0;
            int acc = 0, bits = 0;

            foreach (char c in text)
            {
                if (c == '\0' || c == '=' || c == '.') break;
                if (char.IsWhiteSpace(c)) continue;

                int value = Alphabet.IndexOf(c);
                if (value < 0) return null;

                acc = (acc << 6) | value;
                bits += 6;
                if (bits >= 8)
                {
                    bits -= 8;
                    if (outLen >= raw.Length) return null;
                    raw[outLen++] = (byte)((acc >> bits) & 0xFF);
                }
            }

            if (outLen < 1) return null;

            byte[] payload = new byte[outLen - 1];
            Buffer.BlockCopy(raw, 0, payload, 0, outLen - 1);
            if (Checksum(payload) != raw[outLen - 1])
                return null;

            return payload;
        }

        /// <summary>
        /// Passwortschluessel K = MD5(UTF-16BE(kleingeschriebenes Passwort)).
        /// WinCIM setzt jedes Zeichen als 0x00 gefolgt vom Kleinbuchstaben.
        /// </summary>
        public static byte[] PasswordKey(string password)
        {
            if (password == null) password = string.Empty;

            byte[] wide = new byte[password.Length * 2];
            for (int i = 0; i < password.Length; i++)
            {
                char c = password[i];
                if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                wide[2 * i] = 0;
                wide[2 * i + 1] = (byte)c;
            }
            return Md5(wide);
        }

        /// <summary>UserResponse-Digest: MD5(K || 0*48 || Host || Micro || K).</summary>
        public static byte[] UserResponseDigest(byte[] key, byte[] hostChallenge, byte[] microChallenge)
        {
            return Md5(Concat(key, new byte[PadLength], hostChallenge, microChallenge, key));
        }

        /// <summary>HostResponse-Digest: MD5(K || 0*48 || Micro || Host || K).</summary>
        public static byte[] HostResponseDigest(byte[] key, byte[] hostChallenge, byte[] microChallenge)
        {
            return Md5(Concat(key, new byte[PadLength], microChallenge, hostChallenge, key));
        }

        /// <summary>
        /// Session-Key, den "approve" nach erfolgreicher Pruefung ableitet:
        /// MD5(K || 0*48 || Host || K || Micro).
        /// </summary>
        public static byte[] SessionKey(byte[] key, byte[] hostChallenge, byte[] microChallenge)
        {
            return Md5(Concat(key, new byte[PadLength], hostChallenge, key, microChallenge));
        }

        /// <summary>Fertige UserResponse-Zeichenkette (so sendet sie der Client).</summary>
        public static string UserResponse(string password, byte[] hostChallenge, byte[] microChallenge)
        {
            return Encode(UserResponseDigest(PasswordKey(password), hostChallenge, microChallenge));
        }

        /// <summary>Fertige HostResponse-Zeichenkette (so sendet sie der Host).</summary>
        public static string HostResponse(string password, byte[] hostChallenge, byte[] microChallenge)
        {
            return Encode(HostResponseDigest(PasswordKey(password), hostChallenge, microChallenge));
        }

        /// <summary>
        /// Neue Host-Challenge. WinCIM erzeugt seine MicroChallenge mit einer
        /// Laenge von 0x40..0x200 Bytes; wir halten uns an denselben Bereich.
        /// </summary>
        public static byte[] NewChallenge()
        {
            int length;
            lock (_random)
            {
                length = _random.Next(0x40, 0x201);
            }

            byte[] data = new byte[length];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(data);
            }
            return data;
        }

        /// <summary>Entfernt Zeilenumbrueche und Leerraum aus einem Block.</summary>
        public static string Normalize(string block)
        {
            if (block == null) return string.Empty;
            var sb = new StringBuilder(block.Length);
            foreach (char c in block)
            {
                if (char.IsWhiteSpace(c)) continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        public static string ToHex(byte[] data)
        {
            if (data == null) return "<null>";
            var sb = new StringBuilder(data.Length * 2);
            foreach (byte b in data) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        /// <summary>
        /// Prueft die Implementierung gegen Vektoren, die direkt aus
        /// CCTN240C.DLL gewonnen wurden (die DLL wurde dafuer geladen und ihre
        /// internen Routinen wurden aufgerufen). Liefert null, wenn alles
        /// stimmt, sonst eine Fehlerbeschreibung.
        /// </summary>
        public static string SelfTest()
        {
            byte[] host = new byte[96];
            for (int i = 0; i < host.Length; i++) host[i] = (byte)(i * 3 + 1);

            byte[] micro = new byte[130];
            for (int i = 0; i < micro.Length; i++) micro[i] = (byte)(255 - i * 5);

            const string password = "Test123";
            const string expectedKey = "70ab737140a38266c9d3bfc2aae504ae";
            const string expectedUser = "Np0kkHKUf23uvI403FLnxDk=";
            const string expectedHost = "oGVMq5T24l/3+UTs2i1QiS8=";
            const string expectedSess = "558f952f71fc3db2abf12abcbe2f0300";
            const string expectedRa =
                "AQQHCg0QExYZHB8iJSgrLjE0Nzo9QENGSUxPUlVYW15hZGdqbXBzdnl8f4KFiIuOkZSXmp2go6ap" +
                "\rrK+ytbi7vsHEx8rN0NPW2dzf4uXo6+7x9Pf6/QADBgkMDxIVGBseBQ==";

            byte[] key = PasswordKey(password);
            if (ToHex(key) != expectedKey)
                return "PasswordKey falsch: " + ToHex(key);

            string ra = Encode(host);
            if (ra != expectedRa)
                return "Encode falsch: " + ra;

            byte[] roundTrip = Decode(ra);
            if (roundTrip == null || ToHex(roundTrip) != ToHex(host))
                return "Decode-Roundtrip fehlgeschlagen";

            // Ein manipuliertes Byte muss an der Pruefsumme scheitern.
            char[] broken = Encode(micro).ToCharArray();
            broken[0] = (broken[0] == 'A') ? 'B' : 'A';
            if (Decode(new string(broken)) != null)
                return "Decode akzeptiert einen Block mit falscher Pruefsumme";

            string user = Encode(UserResponseDigest(key, host, micro));
            if (user != expectedUser)
                return "UserResponse falsch: " + user;

            string hostResp = Encode(HostResponseDigest(key, host, micro));
            if (hostResp != expectedHost)
                return "HostResponse falsch: " + hostResp;

            string session = ToHex(SessionKey(key, host, micro));
            if (session != expectedSess)
                return "SessionKey falsch: " + session;

            return null;
        }

        private static byte[] Md5(byte[] data)
        {
            using (var md5 = MD5.Create())
                return md5.ComputeHash(data);
        }

        private static byte[] Concat(params byte[][] parts)
        {
            int total = 0;
            for (int i = 0; i < parts.Length; i++)
                total += (parts[i] == null) ? 0 : parts[i].Length;

            byte[] result = new byte[total];
            int pos = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null || parts[i].Length == 0) continue;
                Buffer.BlockCopy(parts[i], 0, result, pos, parts[i].Length);
                pos += parts[i].Length;
            }
            return result;
        }
    }
}
