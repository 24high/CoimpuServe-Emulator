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
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// CIS B Plus - die Transportschicht, die WinCIM nach der Anmeldung
    /// benutzt. Rekonstruiert aus CCTN240C.DLL (Paketbau 0x1277f58d,
    /// DLE-Ersetzung 0x12780621, Zustandsautomat 0x1277ec5c).
    ///
    /// Rahmenformat eines Datenpakets:
    ///
    ///   DLE 'B' &lt;'0'+seq&gt; &lt;nutzdaten, DLE-ersetzt&gt; ETX &lt;pruefsumme, DLE-ersetzt&gt;
    ///
    /// Eine Quittung ist DLE &lt;'0'+seq&gt;, eine Ablehnung ein einzelnes NAK.
    /// Die Sequenznummern laufen getrennt je Richtung von 0 bis 9. Der
    /// haeufigste Fehler beim Nachbau ist, den eigenen Zaehler aus der
    /// zuletzt empfangenen Nummer abzuleiten - dann quittiert der Client
    /// jedes Paket mit NAK.
    /// </summary>
    public class BPlusTransport
    {
        public const byte DLE = 0x10;
        public const byte ETX = 0x03;
        public const byte ENQ = 0x05;
        public const byte ACK = 0x06;
        public const byte NAK = 0x15;

        private readonly Stream _stream;
        private readonly List<byte> _rx = new List<byte>();
        private readonly byte[] _buffer = new byte[8192];
        private int _txSeq = 1;

        /// <summary>
        /// Pruefsummenebene, wie sie das eigene '+'-Paket vorgibt (Byte 4).
        /// 0 ist die CIS-B Rotationssumme; 1 und 2 sind CRC16-Varianten und
        /// sind hier zwar gerechnet, aber nicht ausgehandelt.
        /// </summary>
        private int _checkLevel = 0;

        public event Action<string> OnLog;

        /// <summary>
        /// Schreibt jedes gesendete und empfangene Byte ins Protokoll. Fuer
        /// die Fehlersuche am Rahmenformat unentbehrlich, sonst nur Laerm.
        /// </summary>
        public bool LogWire { get; set; }

        /// <summary>Die vom Client gemeldeten Verbindungsparameter ('+'-Paket).</summary>
        public byte[] ClientParameters { get; private set; }

        public BPlusTransport(Stream stream)
        {
            _stream = stream;
        }

        private void Log(string m)
        {
            var h = OnLog;
            if (h != null) h(m);
        }

        // --- Pruefsummen -----------------------------------------------------

        private static readonly ushort[] TabMsb = BuildMsb(0x1021);
        private static readonly ushort[] TabLsb = BuildLsb(0x8408);

        private static ushort[] BuildMsb(int poly)
        {
            var t = new ushort[256];
            for (int i = 0; i < 256; i++)
            {
                int c = i << 8;
                for (int k = 0; k < 8; k++)
                    c = ((c & 0x8000) != 0) ? (((c << 1) ^ poly) & 0xFFFF) : ((c << 1) & 0xFFFF);
                t[i] = (ushort)c;
            }
            return t;
        }

        private static ushort[] BuildLsb(int poly)
        {
            var t = new ushort[256];
            for (int i = 0; i < 256; i++)
            {
                int c = i;
                for (int k = 0; k < 8; k++)
                    c = ((c & 1) != 0) ? ((c >> 1) ^ poly) : (c >> 1);
                t[i] = (ushort)c;
            }
            return t;
        }

        /// <summary>Ebene 0: CIS-B Rotationssumme, 1: CRC16-CCITT, 2: CRC16-X.25.</summary>
        private sealed class Check
        {
            private readonly int _level;
            private int _v;

            public Check(int level)
            {
                _level = level;
                _v = (level == 0) ? 0 : 0xFFFF;
            }

            public void Update(byte b)
            {
                if (_level == 0)
                {
                    int v = (int)(((uint)_v * 2) & 0xFFFFFFFF);
                    if ((v & 0xFF00) != 0) v = (v & 0xFF) + 1;
                    v = v + (b & 0xFF);
                    if ((v & 0xFF00) != 0) v = (v & 0xFF) + 1;
                    _v = v & 0xFFFF;
                }
                else if (_level == 1)
                {
                    int idx = ((_v >> 8) ^ b) & 0xFF;
                    _v = ((_v << 8) ^ TabMsb[idx]) & 0xFFFF;
                }
                else
                {
                    int idx = (_v ^ b) & 0xFF;
                    _v = (TabLsb[idx] ^ (_v >> 8)) & 0xFFFF;
                }
            }

            public byte[] Emit()
            {
                if (_level == 0) return new byte[] { (byte)(_v & 0xFF) };
                if (_level == 1) return new byte[] { (byte)((_v >> 8) & 0xFF), (byte)(_v & 0xFF) };
                int x = _v ^ 0xFFFF;
                return new byte[] { (byte)(x & 0xFF), (byte)((x >> 8) & 0xFF) };
            }
        }

        // --- DLE-Ersetzung ---------------------------------------------------

        /// <summary>
        /// 0x00..0x1F wird zu DLE (b+0x40), 0x80..0x9F zu DLE (b-0x20).
        /// Die beiden Zielbereiche 0x40..0x5F und 0x60..0x7F ueberschneiden
        /// sich nicht, die Ersetzung ist also eindeutig umkehrbar.
        /// </summary>
        private static void Quote(byte b, List<byte> outp)
        {
            if (b < 0x20) { outp.Add(DLE); outp.Add((byte)(b + 0x40)); }
            else if (b >= 0x80 && b < 0xA0) { outp.Add(DLE); outp.Add((byte)(b - 0x20)); }
            else outp.Add(b);
        }

        private static byte Unquote(byte second)
        {
            if (second >= 0x40 && second <= 0x5F) return (byte)(second - 0x40);
            if (second >= 0x60 && second <= 0x7F) return (byte)(second + 0x20);
            return second;
        }

        // --- Paketbau --------------------------------------------------------

        public byte[] BuildPacket(byte[] payload, int seq)
        {
            var chk = new Check(_checkLevel);
            var outp = new List<byte> { DLE, (byte)'B', (byte)(0x30 + seq) };
            chk.Update((byte)(0x30 + seq));
            foreach (byte b in payload) { chk.Update(b); Quote(b, outp); }
            outp.Add(ETX);
            chk.Update(ETX);
            foreach (byte b in chk.Emit()) Quote(b, outp);
            return outp.ToArray();
        }

        private async Task WriteAsync(byte[] data)
        {
            await _stream.WriteAsync(data, 0, data.Length);
            await _stream.FlushAsync();
        }

        /// <summary>Sendet Nutzdaten als naechstes Paket der eigenen Sequenz.</summary>
        public async Task SendAsync(byte[] payload)
        {
            byte[] frame = BuildPacket(payload, _txSeq);
            if (LogWire) Log("B+ TX seq=" + _txSeq + ": " + Hex(frame));
            await WriteAsync(frame);
            _txSeq = (_txSeq + 1) % 10;
        }

        // --- Empfang ---------------------------------------------------------

        private async Task<bool> PumpAsync(int timeoutMs)
        {
            var start = DateTime.UtcNow;
            while ((DateTime.UtcNow - start).TotalMilliseconds < timeoutMs)
            {
                var ns = _stream as System.Net.Sockets.NetworkStream;
                if (ns == null || ns.DataAvailable)
                {
                    int read = await _stream.ReadAsync(_buffer, 0, _buffer.Length);
                    if (read <= 0) return false;
                    if (LogWire)
                    {
                        var got = new byte[read];
                        Array.Copy(_buffer, got, read);
                        Log("B+ RX: " + Hex(got));
                    }
                    for (int i = 0; i < read; i++) _rx.Add(_buffer[i]);
                    return true;
                }
                await Task.Delay(20);
            }
            return true;
        }

        /// <summary>
        /// Ein empfangenes Paket: Nutzdaten ohne Rahmen, Ersetzung schon
        /// rueckgaengig gemacht.
        /// </summary>
        public sealed class Packet
        {
            public int Seq;
            public byte[] Payload;
        }

        /// <summary>
        /// Holt das naechste vollstaendige Paket. Quittungen und NAKs werden
        /// unterwegs verbucht. Gibt null zurueck, wenn innerhalb der Frist
        /// nichts kam oder die Verbindung zu ist.
        /// </summary>
        public async Task<Packet> ReceiveAsync(int timeoutMs, CancellationToken token)
        {
            var start = DateTime.UtcNow;
            while (!token.IsCancellationRequested)
            {
                Packet p = TryParse();
                if (p != null)
                {
                    // Empfang bestaetigen: DLE '0'+seq
                    await WriteAsync(new byte[] { DLE, (byte)(0x30 + p.Seq) });
                    return p;
                }
                if ((DateTime.UtcNow - start).TotalMilliseconds >= timeoutMs) return null;
                if (!await PumpAsync(Math.Min(500, timeoutMs))) return null;
            }
            return null;
        }

        private Packet TryParse()
        {
            // Fuehrende Quittungen, NAKs und Fuellbytes ueberspringen.
            while (_rx.Count > 0)
            {
                if (_rx[0] == NAK)
                {
                    Log("B+: NAK vom Client");
                    _rx.RemoveAt(0);
                    continue;
                }
                if (_rx[0] == DLE && _rx.Count >= 2 && _rx[1] != (byte)'B')
                {
                    _rx.RemoveRange(0, 2);   // Quittung DLE '0'+seq
                    continue;
                }
                if (_rx[0] != DLE) { _rx.RemoveAt(0); continue; }
                break;
            }

            if (_rx.Count < 4) return null;
            if (_rx[0] != DLE || _rx[1] != (byte)'B') return null;

            int seq = _rx[2] - 0x30;
            var payload = new List<byte>();
            int i = 3;
            while (i < _rx.Count)
            {
                byte b = _rx[i];
                if (b == ETX) break;
                if (b == DLE)
                {
                    if (i + 1 >= _rx.Count) return null;      // noch unvollstaendig
                    payload.Add(Unquote(_rx[i + 1]));
                    i += 2;
                    continue;
                }
                payload.Add(b);
                i++;
            }
            if (i >= _rx.Count) return null;                   // kein ETX gesehen

            // Hinter dem ETX steht die Pruefsumme (1 oder 2 Byte, ersetzt).
            int need = (_checkLevel == 0) ? 1 : 2;
            int j = i + 1;
            int got = 0;
            while (j < _rx.Count && got < need)
            {
                if (_rx[j] == DLE) { if (j + 1 >= _rx.Count) return null; j += 2; }
                else j++;
                got++;
            }
            if (got < need) return null;

            _rx.RemoveRange(0, j);
            return new Packet { Seq = seq, Payload = payload.ToArray() };
        }

        // --- Sitzungsaufbau --------------------------------------------------

        /// <summary>
        /// Startet B+: ENQ senden, die Antwort des Clients abwarten und die
        /// Verbindungsparameter aushandeln.
        ///
        /// Wichtig ist Byte 6 des '+'-Pakets. Ist es 0, bleibt HmiInit
        /// (0x1277d3c4) bei 0x1277d666 haengen und der Client kommt nie
        /// online. Mit einem Wert ungleich 0 schaltet er die HMI-Schicht frei.
        /// Das abschliessende "DLE 0" der ENQ-Antwort ist bereits die
        /// Quittung fuer Sequenz 0, das erste eigene Paket traegt also die 1.
        /// </summary>
        public async Task<bool> HandshakeAsync(CancellationToken token)
        {
            Log("B+ starten: ENQ");
            await WriteAsync(new byte[] { ENQ });

            var start = DateTime.UtcNow;
            while (_rx.Count < 5 && (DateTime.UtcNow - start).TotalMilliseconds < 5000)
                if (!await PumpAsync(500)) return false;

            Log("B+ ENQ-Antwort: " + Hex(_rx.ToArray()));
            _rx.Clear();
            _txSeq = 1;

            //          '+'  ?     ?    groesse ebene  ?     ?    HMI frei
            var parms = new byte[] { 0x2B, 0x04, 0x04, 0x08, 0x00, 0x00, 0x01 };
            Log("B+ sende '+' (Parameter), seq=1");
            await SendAsync(parms);

            var p = await ReceiveAsync(15000, token);
            if (p == null || p.Payload.Length == 0 || p.Payload[0] != (byte)'+')
            {
                Log("B+: kein Parameterpaket vom Client");
                return p != null;
            }

            ClientParameters = p.Payload;
            Log("B+ Parameter des Clients: " + Hex(p.Payload));
            return true;
        }

        public static string Hex(byte[] d)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < d.Length && i < 96; i++) sb.Append(d[i].ToString("X2")).Append(' ');
            if (d.Length > 96) sb.Append("...");
            return sb.ToString().TrimEnd();
        }
    }
}
