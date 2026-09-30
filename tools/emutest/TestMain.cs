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
using System.Threading.Tasks;
using CoimpuServe_Emulator;

public static class TestMain
{
    public static async Task Main(string[] args)
    {
        string err = CisSecureLogin.SelfTest();
        Console.WriteLine("SLP-Selbsttest: " + (err == null ? "OK" : "FEHLER - " + err));
        if (args.Length > 0 && args[0] == "selftest") { Environment.Exit(err == null ? 0 : 1); }

        int port = args.Length > 0 ? int.Parse(args[0]) : 2323;
        var server = new CIS3Server();
        server.OnLogMessage += (s, m) => Console.WriteLine(m);
        Console.WriteLine("Starte Emulator auf Port " + port);
        await server.StartAsync(port);
    }
}
