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
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CoimpuServe_Emulator
{
    public partial class Form1 : Form
    {
        private CIS3Server _server;

        public Form1()
        {
            InitializeComponent();
            InitializeServer();
        }

        private void InitializeServer()
        {
            _server = new CIS3Server();
            _server.OnLogMessage += Server_OnLogMessage;
            _server.OnClientCountChanged += Server_OnClientCountChanged;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            UpdateUserCount();
            LogMessage("CompuServe CIS 3 Server Emulator bereit.");
            LogMessage("Standard-Benutzer: SYSOP/SYSOP, GUEST/GUEST");
            LogMessage("Beispiel-Benutzer: 70000,1/TEST123");
            LogMessage("");
            LogMessage("Secure Login (WinCIM sendet '/secure:1') wird direkt unterstützt.");
            LogMessage("Dafür muss der Benutzer hier mit demselben Passwort angelegt sein,");
            LogMessage("das in CIS.INI unter [User (...)] hinterlegt ist. Groß-/Kleinschreibung");
            LogMessage("spielt keine Rolle - WinCIM rechnet ohnehin mit Kleinbuchstaben.");

            LogMessage("");
            LogMessage("Nach der Anmeldung schaltet der Emulator auf B Plus und HMI um");
            LogMessage("und liefert echte, navigierbare Seiten. Der Seitenbestand steht");
            LogMessage("in HmiContent.cs, das Protokoll in HMI-PROTOKOLL.md.");

            string slpError = CisSecureLogin.SelfTest();
            LogMessage(slpError == null
                ? "SLP-Selbsttest: OK (Referenzvektoren aus CCTN240C.DLL)"
                : "SLP-SELBSTTEST FEHLGESCHLAGEN: " + slpError);
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_server != null && _server.IsRunning)
            {
                _server.Stop();
            }
        }

        private async void buttonStart_Click(object sender, EventArgs e)
        {
            int port = (int)numericPort.Value;
            
            buttonStart.Enabled = false;
            numericPort.Enabled = false;
            buttonStop.Enabled = true;

            labelStatusValue.Text = "Läuft";
            labelStatusValue.ForeColor = System.Drawing.Color.Green;

            await _server.StartAsync(port);

            if (!_server.IsRunning)
            {
                buttonStart.Enabled = true;
                numericPort.Enabled = true;
                buttonStop.Enabled = false;
                labelStatusValue.Text = "Gestoppt";
                labelStatusValue.ForeColor = System.Drawing.Color.Red;
            }
        }

        private void buttonStop_Click(object sender, EventArgs e)
        {
            _server.Stop();

            buttonStart.Enabled = true;
            numericPort.Enabled = true;
            buttonStop.Enabled = false;

            labelStatusValue.Text = "Gestoppt";
            labelStatusValue.ForeColor = System.Drawing.Color.Red;
        }

        private void buttonAddUser_Click(object sender, EventArgs e)
        {
            string userId = textBoxUserId.Text.Trim();
            string password = textBoxPassword.Text;

            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Bitte User ID und Passwort eingeben.", 
                    "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var userDb = _server.GetUserDatabase();
            if (userDb.CreateUser(userId, password))
            {
                LogMessage($"Neuer Benutzer erstellt: {userId}");
                UpdateUserCount();
                textBoxUserId.Clear();
                textBoxPassword.Clear();
                textBoxUserId.Focus();
            }
            else
            {
                MessageBox.Show($"Benutzer '{userId}' existiert bereits.", 
                    "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void buttonClearLog_Click(object sender, EventArgs e)
        {
            richTextBoxLog.Clear();
        }

        private void buttonPatchDll_Click(object sender, EventArgs e)
        {
            PatchWinCIMDll();
        }

        /// <summary>
        /// Patcht die WinCIM DLL mit einem neuen RSA-Schlüssel
        /// </summary>
        public void PatchWinCIMDll()
        {
            LogMessage("=== WinCIM DLL Patcher ===");
            
            using (var openDialog = new OpenFileDialog())
            {
                openDialog.Title = "CCTN240C.DLL auswählen";
                openDialog.Filter = "DLL-Dateien (*.dll)|*.dll|Alle Dateien (*.*)|*.*";
                openDialog.FileName = "CCTN240C.DLL";

                if (openDialog.ShowDialog() != DialogResult.OK)
                {
                    LogMessage("Abgebrochen.");
                    return;
                }

                string dllPath = openDialog.FileName;
                string backupPath = dllPath + ".backup";
                string keyFile = "server_private_key.xml";

                try
                {
                    var patcher = new RSAKeyPatcher();

                    if (File.Exists(keyFile))
                    {
                        LogMessage($"Lade existierenden Schlüssel: {keyFile}");
                        patcher.LoadPrivateKey(keyFile);
                    }
                    else
                    {
                        LogMessage("Generiere neues RSA-Schlüsselpaar...");
                        patcher.GenerateKeyPair();
                        patcher.SavePrivateKey(keyFile);
                        LogMessage($"Schlüssel gespeichert: {keyFile}");
                    }

                    if (!File.Exists(backupPath))
                    {
                        LogMessage($"Erstelle Backup: {backupPath}");
                        File.Copy(dllPath, backupPath);
                    }
                    else
                    {
                        LogMessage($"Backup existiert bereits: {backupPath}");
                    }

                    LogMessage("Analysiere DLL...");
                    AnalyzeDllForRSA(backupPath);

                    // Offset-Eingabe-Dialog
                    using (var inputForm = new Form())
                    {
                        inputForm.Text = "RSA-Key Offset";
                        inputForm.Size = new Size(400, 180);
                        inputForm.StartPosition = FormStartPosition.CenterParent;
                        inputForm.FormBorderStyle = FormBorderStyle.FixedDialog;
                        inputForm.MaximizeBox = false;
                        inputForm.MinimizeBox = false;

                        var label = new Label();
                        label.Text = "Geben Sie den Offset des RSA-Modulus ein (hex):\n\nSchauen Sie im Log nach 'Hohe Entropie'-Einträgen.";
                        label.Location = new Point(10, 10);
                        label.Size = new Size(370, 60);

                        var textBox = new TextBox();
                        textBox.Text = "0x";
                        textBox.Location = new Point(10, 75);
                        textBox.Size = new Size(360, 20);

                        var okButton = new Button();
                        okButton.Text = "Patchen";
                        okButton.DialogResult = DialogResult.OK;
                        okButton.Location = new Point(200, 105);
                        okButton.Size = new Size(80, 25);

                        var cancelButton = new Button();
                        cancelButton.Text = "Abbrechen";
                        cancelButton.DialogResult = DialogResult.Cancel;
                        cancelButton.Location = new Point(290, 105);
                        cancelButton.Size = new Size(80, 25);

                        inputForm.Controls.Add(label);
                        inputForm.Controls.Add(textBox);
                        inputForm.Controls.Add(okButton);
                        inputForm.Controls.Add(cancelButton);
                        inputForm.AcceptButton = okButton;
                        inputForm.CancelButton = cancelButton;

                        if (inputForm.ShowDialog() != DialogResult.OK || 
                            string.IsNullOrEmpty(textBox.Text) || 
                            textBox.Text == "0x")
                        {
                            LogMessage("Abgebrochen - kein Offset eingegeben.");
                            return;
                        }

                        int offset;
                        string input = textBox.Text;
                        if (input.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                        {
                            offset = Convert.ToInt32(input, 16);
                        }
                        else
                        {
                            offset = int.Parse(input);
                        }

                        LogMessage($"Patche DLL bei Offset 0x{offset:X8}...");
                        patcher.PatchDll(backupPath, dllPath, offset);

                        LogMessage("=== Patching abgeschlossen ===");
                        LogMessage("Bitte starten Sie WinCIM neu.");

                        MessageBox.Show(
                            "DLL wurde gepatcht!\n\n" +
                            "Der private Schlüssel wurde in 'server_private_key.xml' gespeichert.\n\n" +
                            "Bitte starten Sie WinCIM neu.",
                            "Erfolg",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                }
                catch (Exception ex)
                {
                    LogMessage($"Fehler: {ex.Message}");
                    MessageBox.Show($"Fehler beim Patchen:\n{ex.Message}", "Fehler",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void AnalyzeDllForRSA(string dllPath)
        {
            byte[] data = File.ReadAllBytes(dllPath);
            LogMessage($"DLL-Größe: {data.Length} Bytes");

            // Suche XOR-Key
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
                    LogMessage($"XOR-Key bei Offset 0x{i:X8}");
                }
            }

            // Suche nach RSA-Key-Kandidaten
            LogMessage("Suche nach RSA-Key-Kandidaten (hohe Entropie)...");
            int found = 0;
            for (int i = 0; i < data.Length - 256; i += 64)
            {
                double entropy = CalculateEntropy(data, i, 256);
                if (entropy > 7.5)
                {
                    LogMessage($"  Hohe Entropie ({entropy:F2}) bei 0x{i:X8}");
                    found++;
                    if (found >= 10) break;
                }
            }

            if (found == 0)
            {
                LogMessage("Keine offensichtlichen RSA-Key-Kandidaten gefunden.");
            }
        }

        private double CalculateEntropy(byte[] data, int offset, int length)
        {
            var freq = new int[256];
            for (int i = 0; i < length && offset + i < data.Length; i++)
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

        private void Server_OnLogMessage(object sender, string message)
        {
            LogMessage(message);
        }

        private void Server_OnClientCountChanged(object sender, int count)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => labelClientsValue.Text = count.ToString()));
            }
            else
            {
                labelClientsValue.Text = count.ToString();
            }
        }

        private void LogMessage(string message)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => AppendLogMessage(message)));
            }
            else
            {
                AppendLogMessage(message);
            }
        }

        private void AppendLogMessage(string message)
        {
            richTextBoxLog.AppendText(message + Environment.NewLine);
            richTextBoxLog.ScrollToCaret();
        }

        private void UpdateUserCount()
        {
            var userDb = _server.GetUserDatabase();
            labelUsersValue.Text = userDb.GetUserCount().ToString();
        }
    }
}
