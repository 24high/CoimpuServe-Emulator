# Native Dialoge rendern: wine-11.14 statt wine 9.0

Ein Durchbruch am 29.08.2026. Die nativen MFC-Dialoge von WinCIM - der
Suchdialog "Services Search" und die Verfassen-Maske "Create Mail" -
**rendern unter dem System-wine 9.0 blank** (weisses Fenster, obwohl die
Steuerelemente laut winedbg existieren). Das blockierte die Verifikation
aller interaktiven Funktionen.

**Unter wine-11.14 (aus Lutris) rendern diese Dialoge korrekt.** Damit
laesst sich die Suche sichtbar bedienen, Ergebnisse werden angezeigt,
und dasselbe sollte fuer Verfassen/Chat gelten.

## Aufbau (isoliert, ohne das System oder andere Prefixe anzufassen)

```bash
LW=/home/dh/.local/share/lutris/runners/wine/wine-11.14-amd64-wow64/bin/wine
export WINEPREFIX=<scratch>/cim11

# frisches Prefix booten
"$LW" wineboot -i

# WinCIM braucht MFC42.DLL - wine-11.14 bringt sie nicht mit, das
# System-wine-9.0-Prefix schon. Von dort kopieren:
cp ~/.wine/drive_c/windows/syswow64/mfc42.dll  $WINEPREFIX/drive_c/windows/system32/
cp ~/.wine/drive_c/windows/syswow64/mfc42.dll  $WINEPREFIX/drive_c/windows/syswow64/

# CServe einbinden und starten
ln -sfn /home/dh/CServe $WINEPREFIX/drive_c/CServe
cd /home/dh/CServe/CS3
DISPLAY=:99 "$LW" "C:\CServe\CS3\CS3.EXE"
```

Die Konfiguration (Host 127.0.0.1:4144, Secure-Login-Setup) liegt in
`/home/dh/CServe` und wird ueber den Symlink mitbenutzt - der Client
verbindet sich also mit demselben Emulator wie unter wine 9.0.

## Fallstricke

* **xwd -root ist unter wine-11.14 schwarz** (GPU/Compositing). Immer das
  konkrete Fenster einfangen: `xwd -id <winid>`.
* **LIBGL_ALWAYS_SOFTWARE=1 laesst CS3.EXE gar nicht starten** - Standard-GL
  nehmen (die libEGL-Warnungen sind harmlos).
* **Eine ShellExecute-Warnung beim Start** ("Datei nicht gefunden") ist
  harmlos, der Client laeuft trotzdem und verbindet sich.
* **winedbg des lutris-wine** ist beim feingranularen Einzelschritt
  instabil (bringt den Client zum Absturz). Fuer sichtbare Verifikation
  reicht der gerenderte Dialog ohne Debugger.

## Was das aufschliesst - und was noch offen ist

Mit sichtbaren Dialogen laesst sich die **Dienstsuche** endlich pruefen:
sie feuert (`0x22`), und die Ergebnisliste ("Service"/"Location") wird
angezeigt. Gemessen wurde damit: die bisher implementierte Antwort
(`Hmi.SearchReply`) ist **falsch** - der Client zeigt "No items were
found". Verschiedene Formatvarianten (Anzahl-Byte + Textpaare,
Flag-Bit, Kopf-Felder) ergaben alle 0 Treffer oder einen Absturz (bei
gesetztem Bit 7). Das exakte Format des Item-Records (12 Byte:
{String, String, Wert}, aus CS3.EXE 0x43f210 abgeleitet) ist noch nicht
geknackt.

**Naechster Schritt:** den Parser `[ebx]` bei CS3.EXE `0x43f124` sauber
auslesen (die Methode, die die Felder liest) - mit einem stabileren
Debugger-Zugang als heute - und das Format Feld fuer Feld gegen die nun
sichtbare Ergebnisliste verifizieren. Dieselbe Umgebung erlaubt dann
auch Verfassen/Senden und Chat sichtbar zu bauen.
