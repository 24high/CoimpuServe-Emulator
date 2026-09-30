# Elektronische Post

Die Post laeuft im Emulator ueber die **HMI-Seitenschicht**, nicht ueber
den Infoplex-Zweig. Gemessen und live gegen WinCIM 3.0.2 geprueft am
28.08.2026. Der Weg dorthin steht in [HMI-PROTOKOLL.md](HMI-PROTOKOLL.md)
(Abschnitt "Die Post"), die Laufzeitmessung der Weiche in
[NAECHSTER-SCHRITT.md](NAECHSTER-SCHRITT.md).

## Der Ablauf auf der Leitung

Klick auf **Mail Centre -> Get Mail** (der Reiter "Read", Schaltflaeche
"Get Mail") schickt eine gewoehnliche Seitenanfrage:

```
Client -> 0x24  "HOM:MAILHMI"
Host   <- 0x27  Seite CIS:MAIL, ein Eintrag je Nachricht + Verfassen + Zurueck
Client -> 0x34  "CIS:MAIL" ...        (fragt nach weiteren Eintraegen)
Host   <- 0x35  leer                  (kein Rest)
```

Doppelklick auf eine Nachricht:

```
Client -> 0x25  "CIS:MAIL" <index>
Host   <- 0x28  Artikelkopf CIS:MAIL/<index>
Client -> 0x29  <seitenname> <wort> <hoechstlaenge>
Host   <- 0x04  <textstueck>
   ... bei Bedarf weitere 0x2A/0x04 ...
Host   <- 0x2B  Ende
```

WinCIM oeffnet dafuer sein Textfenster mit Bildlaufleiste. Der Text
traegt Kopf (Von/Datum/Betreff), eine Trennlinie und den Rumpf.

## Wo der Inhalt steht

`HmiContent.cs`:

* `BuildMailbox()` - das Postfach als Liste von `MailMessage` (Absender,
  Datum, Betreff, Rumpfzeilen). Beispieldaten; hier bindet man echte Post
  an (Maildir, Datenbank, ...).
* `BuildMailPages()` - uebersetzt das Postfach in Seiten: die Uebersicht
  `CIS:MAIL` mit einem Eintrag je Nachricht, und je Nachricht eine
  Artikelseite `CIS:MAIL/<n>`.

Die Namen `HOM:MAILHMI` und `HOM:MAIL` sind auf `CIS:MAIL` aliasiert.

## Zwei Fallstricke, die bei der Umsetzung Zeit gekostet haben

* **Eintragsart 0, nicht 1.** Mit `Kind = 1` rendert der Client die
  Nachrichten als blaue, **nicht anwaehlbare** Beschriftungen; der
  Doppelklick loest dann kein `0x25` aus. Art 0 ist der gewoehnliche,
  waehlbare Eintrag. (Die unteren drei Bits der Art waehlen ein Symbol -
  nicht jedes Symbol ist ein anklickbarer Eintrag.)
* **Mail Centre ist eine lokale Ansicht.** Der Klick auf die
  Seitenleiste "Mail Centre" oeffnet nur das native Postfenster, ohne
  etwas ans Netz zu schicken. Erst **Get Mail** stoesst die HMI-Anfrage
  `HOM:MAILHMI` an. Wer auf eine Verbindung nach dem blossen
  Mail-Centre-Klick wartet, wartet vergebens.

## Was noch fehlt

* **Senden/Verfassen.** Der Reiter "Create" schreibt ueber das native
  Postfenster auf einem eigenen Weg, nicht ueber die HMI-Seitenschicht.
  Das anzubinden waere der naechste Schritt der Post.
* **Adressbuch, Anhaenge, Ordner** - alles native Postfenster-Funktionen.

## Mail senden: untersucht, laeuft NICHT ueber HMI (29.08.2026)

Das Verfassen-Fenster ("Create Mail", nativer Dialog in CS3.EXE) rendert
unter wine-11.14 und laesst sich ausfuellen (Name/Adresse, Betreff, Rumpf).
Aber: **Ein Klick auf "Send" erzeugt keinerlei Verkehr auf der
Verbindung** - gemessen am Emulator, zwischen dem Absenden und dem
Sitzungs-Timeout kam kein einziges Paket an (weder HMI noch sonst).

Die Post wird also beim Absenden nur **lokal in die Ausgangs-
Warteschlange** gelegt. Die tatsaechliche Uebertragung passiert spaeter
("Send All" bzw. beim Verbindungsaufbau) und laeuft **nicht** ueber die
HMI-Seitenschicht, die der Emulator bedient - vermutlich ueber den
nativen Mail-/Infoplex-Weg (derselbe Zweig, den auch das native
Postfenster nutzt, siehe HMI-PROTOKOLL.md).

Damit ist Mail-**Senden** ein eigenes, groesseres Teilsystem als das
Mail-**Lesen** (das ueber HOM:MAILHMI als HMI-Seite laeuft und umgesetzt
ist). Es braeuchte die Rekonstruktion des nativen Sende-Protokolls -
nicht nur eine weitere HMI-Antwort. Die Umgebung dafuer steht bereit
(wine-11.14 rendert die Dialoge, gdb haengt sich mit ptrace_scope=0
stabil an), aber es ist keine kleine Ergaenzung.

Fallstrick am Rande: Die modalen Bestaetigungsdialoge (Adressbuch-
Eintrag, MessageBoxes) reagieren unter wine-11.14 kaum auf synthetische
Klicks/Tasten - fuer echte Messungen des Sende-Wegs braucht es entweder
zuverlaessigere GUI-Automatisierung oder einen vorbefuellten Adressbuch-
Eintrag, damit die Prompts ausbleiben.

## Praezisierung (29.08.2026, spaeter): Senden ist DOCH HMI (IInMailSendTV)

Die obige Vermutung "nativer/Infoplex-Sendeweg" wird durch statische RE
korrigiert. In CS3COR.DLL steht eine Registrierungstabelle von HMI-
Transaktions-Views (.data ab 0x12093f80, Namen ab 0x120941e0):

    IInMailTVC   IInMailReadTV   IInMailSendTV   IInMailAddressTV
    IInMailSearchTV   IFoMsgSendTV   IFoLibSendTV   ...

`IInMailReadTV` (Lesen) und `IInMailSearchTV` (Suche) sind bereits als
HMI umgesetzt und funktionieren. `IInMailSendTV` ist ihr direktes
Geschwister - also **dieselbe HMI-Schicht, nur die Upload-Richtung**.
Mail-Senden ist damit KEIN separates natives Protokoll, sondern eine
weitere HMI-Transaktion auf `HOM:MAILHMI`.

Der Ablauf:
1. "Create Mail" + "Send (Later)" legt die Nachricht nur lokal in den
   Outbasket (File Cabinet, `CMailOutbasketDoc`/`COutbasketView`,
   Ordner "Outgoing Messages"). Deshalb null Draht-Verkehr beim Klick -
   deckt sich mit der frueheren Messung.
2. "Send/Retrieve All Mail" (bzw. der HOM:MAILHMI-Besuch mit gefuelltem
   Outbasket) laedt die Nachricht per `IInMailSendTV` als HMI-Nachricht
   hoch. DAS ist der Draht-Verkehr, den es zu erfassen gilt.

### Mitschnitt-Kanal: COMMSES0.LOG
`CS3/COMMSES0.LOG` ist der **client-eigene** Voll-Mitschnitt jeder
Sitzung (B+/HMI in Hex, `=>` gesendet / `<=` empfangen) - unabhaengig vom
Emulator. Beispiel aus einer Lese-Sitzung (Zeile 91):

    => 10 35 10 42 36 4C 01 24 48 4F 4D 3A 4D 41 49 4C 48 4D 49 00 03 AA
                        'L' ....  H  O  M  :  M  A  I  L  H  M  I

Sobald eine Mail im Outbasket liegt, faengt COMMSES0.LOG die Upload-
Nachricht automatisch mit - kein tcpdump/Emulator-Logging noetig.

### Der eigentliche Blocker
Um die Upload-Nachricht zu erfassen (oder das Sende-Handling zu
verifizieren), braucht es EINE Mail im Outbasket. Das Verfassen scheitert
in dieser Umgebung: unter wine-11.14 rendert der **Client-Bereich** der
Compose-Kette (Create Mail -> Message Recipients -> Define Address Book
Entry) NICHT (nur der Fensterrahmen vom WM kommt; die Controls, u.a. ein
Custom-Editor-Control, bleiben transparent). Die drei modalen Dialoge
stapeln sich und weisen synthetische Klicks/Tasten ab. Ergebnis: es liess
sich keine Nachricht in den Outbasket legen (Ordner bleibt leer).

### Was das Sende-Handling im Emulator konkret braucht
- Den HMI-Nachrichtentyp + Feldlayout, das `IInMailSendTV` beim Upload
  sendet (aus COMMSES0.LOG, sobald eine Mail queued werden kann; ODER
  durch tiefere RE der IInMailSendTV-Factory in CS3COR.DLL).
- Einen Handler in CIS3Session.cs, der diese Upload-Nachricht annimmt,
  quittiert und ins Emulator-Postfach einsortiert (symmetrisch zum
  vorhandenen Lese-Handler auf HOM:MAILHMI).

Freischalten liesse sich das am schnellsten durch: (a) ein echtes Windows
/ ein Prefix, in dem der Compose-Dialog rendert und eine Mail queued
werden kann -> COMMSES0.LOG liefert dann sofort das Format; oder (b) einen
vorbefuellten Adressbuch-/Outbasket-Eintrag, der die Modals umgeht.

## Durchbruch + tieferer Befund (29.08.2026, Abend)

### 1. Das "Rendering-Problem" war ein Capture-Artefakt
Der Compose-Dialog rendert unter wine-11.14 **einwandfrei**. Er erschien
nur "leer", weil `xwd -root` die GL-Surface der Dialoge nicht erfasst.
Mit **`xwd -id <winid>`** ist alles sichtbar (Create Mail: To Name/Address,
Subject, Body, Buttons Send/Send Later/File It). Merke: fuer WinCIM-Dialoge
IMMER `xwd -id`, nie `xwd -root`.

Damit liess sich eine Testmail komplett verfassen und per **"Send Later"**
in den Outbasket legen (Bestaetigung: "This message was filed in the
Outgoing Messages Folder"). Der Adressbuch-Dialog "Define Address Book
Entry" ist vorausgefuellt und mit OK zu bestaetigen.

### 2. Der Sende-/Empfangs-Mechanismus (Mail-Menue -> Send/Retrieve All)
"Send/Retrieve All Mail" erzeugt zwei Aufgaben in einem Fortschrittsfenster:
- "Send all mail messages from Outgoing Messages"
- "Receive all unread messages"
Der Client baut je eine HMI-Sitzung auf. Gemessen im Roh-Log:
- Empfangs-Task: Typ 0x24 Seite HOM:MAILHMI.
- Sende-Task: Typ **0x34** `43 49 53 3A 4D 41 49 4C 00 0F 06`
  ("L" Strom1 Typ0x34 "CIS:MAIL\0" 0F 06).

### 3. Regression gefunden und gefixt
`HmiContent`-Konstruktor rief nur `BuildDefaultPages()` - die Methoden
`BuildMailbox/BuildMailPages/BuildForums/BuildForumPages` waren **definiert,
aber nie aufgerufen**. Dadurch fehlten CIS:MAIL und CIS:FORUMS ganz, die
Aliasse (HOM:MAILHMI->CIS:MAIL) schlugen still fehl, und HOM:MAILHMI landete
auf der Fallback-Seite. **Post-Lesen und Foren waren komplett tot.** Fix:
die vier Aufrufe VOR dem Alias-Block in BuildDefaultPages eingefuegt.
Danach: "Seite CIS:MAIL (5 Eintraege)" statt Fallback (im Roh-Log belegt).

### 4. Der eigentliche, tiefere Befund
Nach dem Fix liest der Client die Mail-Seite korrekt - aber beide Tasks
melden weiter **"Unable to process"**. Grund: Das bisherige "Mail-Lesen"
ist eine **seitenbasierte Nachbildung** (ein Menue mit Beispielnachrichten
ueber den generischen Seiten-Mechanismus). Die echten Send/Retrieve-Tasks
erwarten das **strukturierte HMI-Mail-Transaktionsprotokoll** (Client-Klasse
`IInMailTVC` mit `IInMailReadTV`/`IInMailSendTV`) - eine eigene
Nachrichten-Choreografie, nicht nur eine Seite. Der Sende-Task schickt
Typ 0x34; mein Emulator antwortet "0 Eintraege" (als Scroll interpretiert),
worauf der Client aufgibt und nie den Mail-Rumpf hochlaedt.

**Offen bleibt** das Mail-Transaktionsprotokoll selbst: welche Host-Antwort
auf den 0x34-Mail-Request den Client zum Upload bewegt, und das Format der
Upload-Nachricht (Empfaenger/Betreff/Rumpf). Das braucht RE der
IInMailTVC/IInMailSendTV-Zustandsmaschine in CS3.EXE/CS3COR.DLL (oder einen
echten Host-Mitschnitt). Die Umgebung dafuer steht: Testmail liegt im
Outbasket bereit, COMMSES0.LOG/CIS_WIRE fangen den Upload sofort, sobald
die Host-Seite ihn ausloest.
