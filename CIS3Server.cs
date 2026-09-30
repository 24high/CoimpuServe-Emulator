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
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// CompuServe CIS 3 Server Emulator
    /// Handles TCP/IP connections and manages client sessions
    /// </summary>
    public class CIS3Server
    {
        private TcpListener _listener;
        private CancellationTokenSource _cancellationTokenSource;
        private readonly ConcurrentDictionary<string, CIS3Session> _sessions;
        private readonly UserDatabase _userDatabase;
        private bool _isRunning;
        private int _port;

        public event EventHandler<string> OnLogMessage;
        public event EventHandler<int> OnClientCountChanged;

        public bool IsRunning => _isRunning;
        public int Port => _port;
        public int ClientCount => _sessions.Count;

        public CIS3Server()
        {
            _sessions = new ConcurrentDictionary<string, CIS3Session>();
            _userDatabase = new UserDatabase();
        }

        public async Task StartAsync(int port = 23)
        {
            if (_isRunning)
            {
                Log("Server läuft bereits.");
                return;
            }

            _port = port;
            _cancellationTokenSource = new CancellationTokenSource();

            try
            {
                _listener = new TcpListener(IPAddress.Any, port);
                _listener.Start();
                _isRunning = true;

                Log($"CompuServe CIS 3 Server gestartet auf Port {port}");
                Log("Warte auf Verbindungen...");

                await AcceptClientsAsync(_cancellationTokenSource.Token);
            }
            catch (Exception ex)
            {
                Log($"Fehler beim Starten: {ex.Message}");
                _isRunning = false;
            }
        }

        public void Stop()
        {
            if (!_isRunning)
                return;

            Log("Server wird gestoppt...");

            _cancellationTokenSource?.Cancel();
            
            // Alle Sessions beenden
            foreach (var session in _sessions.Values)
            {
                session.Disconnect("Server wird heruntergefahren.");
            }
            _sessions.Clear();

            _listener?.Stop();
            _isRunning = false;

            Log("Server gestoppt.");
            OnClientCountChanged?.Invoke(this, 0);
        }

        private async Task AcceptClientsAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync();
                    var sessionId = Guid.NewGuid().ToString();
                    var session = new CIS3Session(client, sessionId, _userDatabase);
                    
                    session.OnLogMessage += (s, msg) => Log(msg);
                    session.OnDisconnected += (s, id) => RemoveSession(id);

                    if (_sessions.TryAdd(sessionId, session))
                    {
                        var endpoint = client.Client.RemoteEndPoint?.ToString() ?? "Unbekannt";
                        Log($"Neue Verbindung: {endpoint} (Session: {sessionId.Substring(0, 8)}...)");
                        OnClientCountChanged?.Invoke(this, _sessions.Count);

                        // Session in eigenem Task starten
                        _ = Task.Run(() => session.StartAsync(token), token);
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Server wurde gestoppt
                    break;
                }
                catch (Exception ex)
                {
                    if (!token.IsCancellationRequested)
                    {
                        Log($"Fehler beim Akzeptieren einer Verbindung: {ex.Message}");
                    }
                }
            }
        }

        private void RemoveSession(string sessionId)
        {
            if (_sessions.TryRemove(sessionId, out _))
            {
                Log($"Session beendet: {sessionId.Substring(0, 8)}...");
                OnClientCountChanged?.Invoke(this, _sessions.Count);
            }
        }

        private void Log(string message)
        {
            OnLogMessage?.Invoke(this, $"[{DateTime.Now:HH:mm:ss}] {message}");
        }

        public UserDatabase GetUserDatabase()
        {
            return _userDatabase;
        }
    }
}
