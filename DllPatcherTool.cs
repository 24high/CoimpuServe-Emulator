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

namespace CoimpuServe_Emulator
{
    /// <summary>
    /// Kommandozeilen-Tool zum Patchen von WinCIM CCTN240C.DLL
    /// </summary>
    public class DllPatcherTool
    {
        public static void RunPatcher(string[] args)
        {
            Console.WriteLine("=== WinCIM RSA Key Patcher ===\n");

            string wincimPath = null;
            string keyFile = "server_private_key.xml";

            // Suche WinCIM-Verzeichnis
            string[] possiblePaths = {
                @"C:\WINCIM",
                @"C:\Program Files\WinCIM",
                @"C:\Program Files (x86)\WinCIM",
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + @"\WinCIM"
            };

            foreach (var path in possiblePaths)
            {
                if (Directory.Exists(path))
                {
                    wincimPath = path;
                    break;
                }
            }

            if (args.Length > 0)
                wincimPath = args[0];

            if (string.IsNullOrEmpty(wincimPath) || !Directory.Exists(wincimPath))
            {
                Console.WriteLine("WinCIM-Verzeichnis nicht gefunden.");
                Console.WriteLine("Verwendung: DllPatcher.exe <WinCIM-Pfad>");
                return;
            }

            string dllPath = Path.Combine(wincimPath, "CCTN240C.DLL");
            string backupPath = Path.Combine(wincimPath, "CCTN240C.DLL.backup");
            string patchedPath = Path.Combine(wincimPath, "CCTN240C.DLL");

            if (!File.Exists(dllPath))
            {
                Console.WriteLine($"DLL nicht gefunden: {dllPath}");
                return;
            }

            Console.WriteLine($"WinCIM-Pfad: {wincimPath}");
            Console.WriteLine($"DLL: {dllPath}");

            var patcher = new RSAKeyPatcher();

            // Prüfe ob bereits ein Schlüssel existiert
            if (File.Exists(keyFile))
            {
                Console.WriteLine($"\nLade existierenden Schlüssel: {keyFile}");
                patcher.LoadPrivateKey(keyFile);
            }
            else
            {
                Console.WriteLine("\nGeneriere neues RSA-Schlüsselpaar...");
                patcher.GenerateKeyPair();
                patcher.SavePrivateKey(keyFile);
            }

            // Backup erstellen
            if (!File.Exists(backupPath))
            {
                Console.WriteLine($"\nErstelle Backup: {backupPath}");
                File.Copy(dllPath, backupPath);
            }
            else
            {
                Console.WriteLine($"\nBackup existiert bereits: {backupPath}");
            }

            // Suche nach RSA-Key in DLL
            Console.WriteLine("\nSuche nach RSA-Public-Key in DLL...");
            int offset = patcher.FindPublicKeyOffset(backupPath);

            if (offset < 0)
            {
                Console.WriteLine("\nKein RSA-Key-Offset gefunden.");
                Console.WriteLine("Manuelle Analyse erforderlich.");
                
                // Zeige mögliche Offsets basierend auf bekannten Patterns
                Console.WriteLine("\nBekannte Offsets für CCTN240C.DLL:");
                Console.WriteLine("  Versuche: 0x1278F770 (XOR-Key Bereich)");
                
                return;
            }

            Console.WriteLine($"\nPatche DLL bei Offset 0x{offset:X8}...");
            patcher.PatchDll(backupPath, patchedPath, offset);

            Console.WriteLine("\n=== Patching abgeschlossen ===");
            Console.WriteLine($"Privater Schlüssel: {keyFile}");
            Console.WriteLine("Starten Sie WinCIM und den Server neu.");
        }

        /// <summary>
        /// Analysiert die DLL ohne zu patchen
        /// </summary>
        public static void AnalyzeDll(string dllPath)
        {
            Console.WriteLine($"=== DLL-Analyse: {dllPath} ===\n");

            byte[] data = File.ReadAllBytes(dllPath);
            Console.WriteLine($"Dateigröße: {data.Length} Bytes");

            // Suche nach interessanten Patterns
            Console.WriteLine("\nSuche nach Patterns...\n");

            // XOR-Key Pattern
            byte[] xorKeyPattern = { 0x46, 0x7D, 0x47, 0x21, 0x6D, 0x7B, 0x36, 0x7E };
            for (int i = 0; i < data.Length - xorKeyPattern.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < xorKeyPattern.Length; j++)
                {
                    if (data[i + j] != xorKeyPattern[j])
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                {
                    Console.WriteLine($"XOR-Key gefunden bei Offset 0x{i:X8}");
                    Console.WriteLine($"  Daten: {BitConverter.ToString(data, i, 24)}");
                }
            }

            // Suche nach großen Null-terminierten Datenblöcken (potentielle Schlüssel)
            Console.WriteLine("\nSuche nach großen Datenblöcken (>= 128 Bytes)...");
            int blockCount = 0;
            for (int i = 0; i < data.Length - 128; i++)
            {
                // Prüfe ob dies ein "interessanter" Block ist
                int nonZeroCount = 0;
                bool hasHighBytes = false;
                for (int j = 0; j < 128; j++)
                {
                    if (data[i + j] != 0)
                        nonZeroCount++;
                    if (data[i + j] >= 0x80)
                        hasHighBytes = true;
                }

                // Ein RSA-Modulus hat typisch 50-100% non-zero Bytes und hohe Bytes
                if (nonZeroCount >= 100 && hasHighBytes)
                {
                    // Prüfe Entropie
                    var freq = new int[256];
                    for (int j = 0; j < 128; j++)
                        freq[data[i + j]]++;

                    double entropy = 0;
                    for (int j = 0; j < 256; j++)
                    {
                        if (freq[j] > 0)
                        {
                            double p = (double)freq[j] / 128;
                            entropy -= p * Math.Log(p, 2);
                        }
                    }

                    if (entropy > 7.0)
                    {
                        Console.WriteLine($"  Block bei 0x{i:X8}: Entropie={entropy:F2}, NonZero={nonZeroCount}");
                        Console.WriteLine($"    Start: {BitConverter.ToString(data, i, 16)}...");
                        blockCount++;
                        if (blockCount >= 10)
                        {
                            Console.WriteLine("  (weitere Blöcke übersprungen)");
                            break;
                        }
                    }
                }
            }
        }
    }
}
