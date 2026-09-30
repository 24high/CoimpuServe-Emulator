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
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// Einfache Benutzerdatenbank für den CompuServe Emulator
    /// </summary>
    public class UserDatabase
    {
        private readonly Dictionary<string, UserRecord> _users;
        private readonly string _databaseFile;
        private readonly object _lock = new object();

        public UserDatabase(string databaseFile = "users.dat")
        {
            _users = new Dictionary<string, UserRecord>(StringComparer.OrdinalIgnoreCase);
            _databaseFile = databaseFile;
            
            LoadDatabase();
            
            // Standard-Benutzer erstellen falls keine vorhanden
            if (_users.Count == 0)
            {
                CreateDefaultUsers();
            }
        }

        /// <summary>
        /// Validiert Benutzer-Anmeldedaten
        /// </summary>
        public bool ValidateUser(string userId, string password)
        {
            lock (_lock)
            {
                if (!_users.TryGetValue(userId, out var user))
                    return false;

                // Das Klartextpasswort ist fuer das Secure Login Protocol
                // ohnehin noetig; wenn es vorliegt, ist es die massgebliche
                // Quelle - so koennen Hash und Klartext nicht auseinanderlaufen.
                if (!string.IsNullOrEmpty(user.PlainPassword))
                    return string.Equals(user.PlainPassword, password, StringComparison.OrdinalIgnoreCase);

                var passwordHash = HashPassword(password);
                return user.PasswordHash == passwordHash;
            }
        }

        /// <summary>
        /// Erstellt einen neuen Benutzer
        /// </summary>
        public bool CreateUser(string userId, string password, string fullName = "")
        {
            lock (_lock)
            {
                if (_users.ContainsKey(userId))
                    return false;

                var user = new UserRecord
                {
                    UserId = userId,
                    PasswordHash = HashPassword(password),
                    PlainPassword = password,  // Für SLP speichern
                    FullName = string.IsNullOrEmpty(fullName) ? userId : fullName,
                    Created = DateTime.Now,
                    LastLogin = DateTime.Now,
                    AccessLevel = 1
                };

                _users[userId] = user;
                SaveDatabase();
                return true;
            }
        }

        /// <summary>
        /// Entfernt einen Benutzer
        /// </summary>
        public bool RemoveUser(string userId)
        {
            lock (_lock)
            {
                if (_users.Remove(userId))
                {
                    SaveDatabase();
                    return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Holt das letzte Anmeldedatum
        /// </summary>
        public DateTime GetLastLogin(string userId)
        {
            lock (_lock)
            {
                if (_users.TryGetValue(userId, out var user))
                    return user.LastLogin;
                return DateTime.MinValue;
            }
        }

        /// <summary>
        /// Aktualisiert das letzte Anmeldedatum
        /// </summary>
        public void UpdateLastLogin(string userId)
        {
            lock (_lock)
            {
                if (_users.TryGetValue(userId, out var user))
                {
                    user.LastLogin = DateTime.Now;
                    SaveDatabase();
                }
            }
        }

        /// <summary>
        /// Ändert das Passwort eines Benutzers
        /// </summary>
        public bool ChangePassword(string userId, string oldPassword, string newPassword)
        {
            lock (_lock)
            {
                if (!ValidateUser(userId, oldPassword))
                    return false;

                _users[userId].PasswordHash = HashPassword(newPassword);
                _users[userId].PlainPassword = newPassword;
                SaveDatabase();
                return true;
            }
        }

        /// <summary>
        /// Gibt alle Benutzer-IDs zurück
        /// </summary>
        public List<string> GetAllUsers()
        {
            lock (_lock)
            {
                return _users.Keys.ToList();
            }
        }

        /// <summary>
        /// Gibt die Anzahl der Benutzer zurück
        /// </summary>
        public int GetUserCount()
        {
            lock (_lock)
            {
                return _users.Count;
            }
        }

        /// <summary>
        /// Prüft ob ein Benutzer existiert
        /// </summary>
        public bool UserExists(string userId)
        {
            lock (_lock)
            {
                return _users.ContainsKey(userId);
            }
        }

        /// <summary>
        /// Gibt das Klartext-Passwort zurück (für SLP Challenge-Response)
        /// Hinweis: In einer echten Anwendung sollte dies nie möglich sein!
        /// Für den Emulator speichern wir das Passwort zusätzlich.
        /// </summary>
        public string GetPassword(string userId)
        {
            lock (_lock)
            {
                if (_users.TryGetValue(userId, out var user))
                    return user.PlainPassword;
                return null;
            }
        }

        /// <summary>
        /// Gibt Benutzerinformationen zurück
        /// </summary>
        public UserRecord GetUser(string userId)
        {
            lock (_lock)
            {
                if (_users.TryGetValue(userId, out var user))
                    return user.Clone();
                return null;
            }
        }

        private void CreateDefaultUsers()
        {
            // Standard-Administrator
            CreateUser("SYSOP", "SYSOP", "System Operator");
            if (_users.TryGetValue("SYSOP", out var sysop))
            {
                sysop.AccessLevel = 99;
            }

            // Gast-Konto
            CreateUser("GUEST", "GUEST", "Gastzugang");
            if (_users.TryGetValue("GUEST", out var guest))
            {
                guest.AccessLevel = 0;
            }

            // Test-Benutzer mit typischen CompuServe User IDs
            CreateUser("70000,1", "TEST123", "Test User 1");
            CreateUser("71234,567", "PASSWORD", "Max Mustermann");
            CreateUser("72000,100", "COMPUSERVE", "Demo User");

            SaveDatabase();
        }

        private string HashPassword(string password)
        {
            using (var sha256 = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(password.ToUpperInvariant());
                var hash = sha256.ComputeHash(bytes);
                return Convert.ToBase64String(hash);
            }
        }

        private void LoadDatabase()
        {
            try
            {
                if (!File.Exists(_databaseFile))
                    return;

                var lines = File.ReadAllLines(_databaseFile);
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    var parts = line.Split('|');
                    if (parts.Length >= 6)
                    {
                        var user = new UserRecord
                        {
                            UserId = parts[0],
                            PasswordHash = parts[1],
                            FullName = parts[2],
                            Created = DateTime.Parse(parts[3]),
                            LastLogin = DateTime.Parse(parts[4]),
                            AccessLevel = int.Parse(parts[5]),
                            PlainPassword = parts.Length >= 7 ? parts[6] : ""
                        };
                        _users[user.UserId] = user;
                    }
                }
            }
            catch (Exception)
            {
                _users.Clear();
            }
        }

        private void SaveDatabase()
        {
            try
            {
                var lines = _users.Values.Select(u =>
                    $"{u.UserId}|{u.PasswordHash}|{u.FullName}|{u.Created:o}|{u.LastLogin:o}|{u.AccessLevel}|{u.PlainPassword}");
                File.WriteAllLines(_databaseFile, lines);
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>
    /// Benutzer-Datensatz
    /// </summary>
    public class UserRecord
    {
        public string UserId { get; set; }
        public string PasswordHash { get; set; }
        public string PlainPassword { get; set; }  // Für SLP - nur im Emulator!
        public string FullName { get; set; }
        public DateTime Created { get; set; }
        public DateTime LastLogin { get; set; }
        public int AccessLevel { get; set; }

        public UserRecord Clone()
        {
            return new UserRecord
            {
                UserId = UserId,
                PasswordHash = PasswordHash,
                PlainPassword = PlainPassword,
                FullName = FullName,
                Created = Created,
                LastLogin = LastLogin,
                AccessLevel = AccessLevel
            };
        }
    }
}
