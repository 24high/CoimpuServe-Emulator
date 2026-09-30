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
using System.Security.Cryptography;
using System.Text;

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// Tool zum Patchen des RSA-Public-Keys in CCTN240C.DLL
    /// und Generieren eines passenden Schlüsselpaars für den Server
    /// </summary>
    public class RSAKeyPatcher
    {
        // RSA-Schlüsselgröße (2048 bit = 256 bytes Modulus)
        private const int KEY_SIZE = 2048;
        private const int MODULUS_SIZE = 256;

        private RSAParameters _privateKey;
        private RSAParameters _publicKey;
        private bool _keysGenerated = false;

        /// <summary>
        /// Generiert ein neues RSA-Schlüsselpaar
        /// </summary>
        public void GenerateKeyPair()
        {
            using (var rsa = new RSACryptoServiceProvider(KEY_SIZE))
            {
                rsa.PersistKeyInCsp = false;
                _privateKey = rsa.ExportParameters(true);
                _publicKey = rsa.ExportParameters(false);
                _keysGenerated = true;
            }

            Console.WriteLine($"RSA-Schlüsselpaar generiert:");
            Console.WriteLine($"  Modulus-Länge: {_publicKey.Modulus.Length} Bytes");
            Console.WriteLine($"  Exponent: {BitConverter.ToString(_publicKey.Exponent)}");
        }

        /// <summary>
        /// Speichert den privaten Schlüssel in eine Datei
        /// </summary>
        public void SavePrivateKey(string filename)
        {
            if (!_keysGenerated)
                throw new InvalidOperationException("Erst GenerateKeyPair() aufrufen");

            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.ImportParameters(_privateKey);
                string xml = rsa.ToXmlString(true);
                File.WriteAllText(filename, xml);
            }
            Console.WriteLine($"Privater Schlüssel gespeichert: {filename}");
        }

        /// <summary>
        /// Lädt einen privaten Schlüssel aus einer Datei
        /// </summary>
        public void LoadPrivateKey(string filename)
        {
            string xml = File.ReadAllText(filename);
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(xml);
                _privateKey = rsa.ExportParameters(true);
                _publicKey = rsa.ExportParameters(false);
                _keysGenerated = true;
            }
            Console.WriteLine($"Privater Schlüssel geladen: {filename}");
        }

        /// <summary>
        /// Sucht nach RSA-Public-Key-Patterns in einer DLL
        /// </summary>
        public int FindPublicKeyOffset(string dllPath)
        {
            byte[] dllData = File.ReadAllBytes(dllPath);
            Console.WriteLine($"DLL geladen: {dllPath} ({dllData.Length} Bytes)");

            // Suche nach typischen RSA-Public-Key-Patterns:
            // - Große Byte-Sequenzen (256 Bytes) mit hoher Entropie
            // - Gefolgt von Exponent 0x010001 (65537)

            // Methode 1: Suche nach dem Exponenten 65537 (01 00 01 in Big-Endian oder 01 00 01 00 in Little-Endian)
            byte[] exponentPattern1 = { 0x01, 0x00, 0x01 };  // Big-Endian
            byte[] exponentPattern2 = { 0x01, 0x00, 0x01, 0x00 };  // Little-Endian DWORD

            var candidates = new System.Collections.Generic.List<int>();

            for (int i = 0; i < dllData.Length - 260; i++)
            {
                // Suche nach Exponenten-Pattern
                bool found1 = MatchPattern(dllData, i, exponentPattern1);
                bool found2 = MatchPattern(dllData, i, exponentPattern2);

                if (found1 || found2)
                {
                    // Prüfe ob 256 Bytes davor ein gültiger Modulus sein könnte
                    int modulusOffset = i - MODULUS_SIZE;
                    if (modulusOffset >= 0)
                    {
                        // Einfache Heuristik: Modulus sollte mit einem Byte > 0x80 beginnen
                        // (da es eine große Zahl ist)
                        if (dllData[modulusOffset] >= 0x80 || dllData[modulusOffset] > 0)
                        {
                            candidates.Add(modulusOffset);
                            Console.WriteLine($"  Kandidat gefunden bei Offset 0x{modulusOffset:X8}");
                        }
                    }

                    // Prüfe auch ob 256 Bytes danach ein Modulus ist
                    int modulusAfter = i + (found2 ? 4 : 3);
                    if (modulusAfter + MODULUS_SIZE < dllData.Length)
                    {
                        candidates.Add(modulusAfter);
                        Console.WriteLine($"  Kandidat (nach Exponent) bei Offset 0x{modulusAfter:X8}");
                    }
                }
            }

            // Suche nach großen Datenblöcken mit hoher Entropie
            Console.WriteLine("\nSuche nach Datenblöcken mit hoher Entropie...");
            for (int i = 0; i < dllData.Length - MODULUS_SIZE; i += 16)
            {
                double entropy = CalculateEntropy(dllData, i, MODULUS_SIZE);
                if (entropy > 7.5)  // Hohe Entropie = möglicherweise kryptographische Daten
                {
                    // Prüfe ob dies in der .data oder .rdata Sektion ist
                    Console.WriteLine($"  Hohe Entropie ({entropy:F2}) bei Offset 0x{i:X8}");
                    if (!candidates.Contains(i))
                        candidates.Add(i);
                    
                    if (candidates.Count > 20)
                        break;  // Genug Kandidaten
                }
            }

            if (candidates.Count > 0)
            {
                Console.WriteLine($"\n{candidates.Count} Kandidaten gefunden.");
                return candidates[0];
            }

            return -1;
        }

        /// <summary>
        /// Patcht die DLL mit dem neuen Public Key
        /// </summary>
        public bool PatchDll(string inputDll, string outputDll, int offset)
        {
            if (!_keysGenerated)
                throw new InvalidOperationException("Erst GenerateKeyPair() oder LoadPrivateKey() aufrufen");

            byte[] dllData = File.ReadAllBytes(inputDll);
            
            Console.WriteLine($"Original-Modulus bei 0x{offset:X8}:");
            Console.WriteLine($"  {BitConverter.ToString(dllData, offset, 32)}...");

            // Ersetze den Modulus
            Array.Copy(_publicKey.Modulus, 0, dllData, offset, MODULUS_SIZE);

            Console.WriteLine($"Neuer Modulus:");
            Console.WriteLine($"  {BitConverter.ToString(_publicKey.Modulus, 0, 32)}...");

            File.WriteAllBytes(outputDll, dllData);
            Console.WriteLine($"Gepatchte DLL gespeichert: {outputDll}");

            return true;
        }

        /// <summary>
        /// Entschlüsselt Daten mit dem privaten Schlüssel
        /// </summary>
        public byte[] Decrypt(byte[] encryptedData)
        {
            if (!_keysGenerated)
                throw new InvalidOperationException("Erst LoadPrivateKey() aufrufen");

            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.ImportParameters(_privateKey);
                return rsa.Decrypt(encryptedData, false);  // PKCS#1 v1.5 padding
            }
        }

        /// <summary>
        /// Verschlüsselt Daten mit dem privaten Schlüssel (für Signatur/Response)
        /// </summary>
        public byte[] EncryptWithPrivate(byte[] data)
        {
            if (!_keysGenerated)
                throw new InvalidOperationException("Erst LoadPrivateKey() aufrufen");

            // RSA "Verschlüsselung" mit privatem Schlüssel = Signatur
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.ImportParameters(_privateKey);
                // Verwende SignData für Signatur-Operation
                return rsa.SignData(data, HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1);
            }
        }

        private bool MatchPattern(byte[] data, int offset, byte[] pattern)
        {
            if (offset + pattern.Length > data.Length)
                return false;

            for (int i = 0; i < pattern.Length; i++)
            {
                if (data[offset + i] != pattern[i])
                    return false;
            }
            return true;
        }

        private double CalculateEntropy(byte[] data, int offset, int length)
        {
            var freq = new int[256];
            for (int i = 0; i < length; i++)
                freq[data[offset + i]]++;

            double entropy = 0;
            for (int i = 0; i < 256; i++)
            {
                if (freq[i] > 0)
                {
                    double p = (double)freq[i] / length;
                    entropy -= p * Math.Log(p, 2);
                }
            }
            return entropy;
        }

        /// <summary>
        /// Gibt den öffentlichen Schlüssel zurück
        /// </summary>
        public RSAParameters GetPublicKey()
        {
            if (!_keysGenerated)
                throw new InvalidOperationException("Erst GenerateKeyPair() oder LoadPrivateKey() aufrufen");
            return _publicKey;
        }

        /// <summary>
        /// Gibt den privaten Schlüssel zurück
        /// </summary>
        public RSAParameters GetPrivateKey()
        {
            if (!_keysGenerated)
                throw new InvalidOperationException("Erst GenerateKeyPair() oder LoadPrivateKey() aufrufen");
            return _privateKey;
        }
    }
}
