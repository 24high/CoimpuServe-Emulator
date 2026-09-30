# CoimpuServe Emulator

A CompuServe host emulator that speaks enough of the original protocol to put
WinCIM 3.x back online.

## About

CompuServe Classic was switched off in 2009. The client software still runs
fine — WinCIM 3.0.2 starts under Wine without complaint — but there is nothing
left on the other end of the line. This project is that other end: a server
that implements the CompuServe login sequence, the CIS B Plus transport and
the Host-Micro Interface (HMI) layer, so that an unmodified WinCIM connects,
logs in and browses pages again.

Nothing here was written from documentation, because none survives. The
protocol was recovered by disassembling the client's own binaries
(`CCTN240C.DLL` at base `0x12740000`, `CS3COR.DLL` at `0x12000000`,
`CS3.EXE` at `0x400000`) and checking every assumption against the running
client. Where a detail is documented, the address it came from is given
alongside it, so the reasoning can be retraced. The Secure Login Protocol was
verified by loading the original DLL and calling its internal routines with
test vectors; `CisSecureLogin.SelfTest()` checks the C# implementation against
exactly those vectors on every start.

### What works

| Feature | Status | Notes |
| --- | --- | --- |
| Secure Login Protocol (SLP) | Working | Challenge/response, verified against the DLL's own routines |
| Plaintext login | Working | Only when `DisableSecureLogin=ON` |
| Terminal negotiation | Working | `ESC I` identification, mode 3 |
| CIS B Plus transport | Working | DLE framing, sequencing, checksums, ACK/NAK |
| HMI pages and menus | Working | Navigable page tree from `HmiContent.cs` |
| Article text | Working | Chunked transfer (`0x29`/`0x2A`) |
| Electronic Mail — reading | Working | `HOM:MAILHMI`, inbox listing and message bodies |
| Forums | Working | Overview, message boards, individual posts |
| Service search ("Find") | Working | Request type `0x22`, reply type `0x23` |
| Electronic Mail — sending | Not working | See [Roadmap](#roadmap) |
| Chat, file libraries | Not implemented | |

Everything marked *Working* has been driven from the real client and watched
on the wire, not inferred from the disassembly alone.

## Requirements

* **A copy of WinCIM 3.x.** Not included, and not distributable here. The
  emulator is useless on its own: it is a server for a client you must already
  have. Development and testing were done with WinCIM 3.0.2; the client
  identifies itself on the wire as `WinCIM:3.0.1`.
* **.NET Framework 4.7.2** for the Windows GUI build, or the
  **.NET 8 SDK** for the headless build, which runs on Linux and macOS too.
* **Wine** if you want to run the client on Linux. Wine 9.0 runs WinCIM but
  renders some native dialogs blank; Wine 11.14 renders them correctly. See
  [RENDERING-WINE11.md](RENDERING-WINE11.md).

## Installation

### Windows, with the GUI

Open `CoimpuServe Emulator.slnx` in Visual Studio and build. The GUI shows
the listener state, connected sessions and a live protocol log, and lets you
add users.

### Headless, any platform

The same protocol code builds against .NET 8 without the WinForms front end:

```bash
cd tools/emutest
cp ../../bin/Debug/users.dat .
dotnet run 4144
```

The port is the only argument, and WinCIM expects 4144. `dotnet run selftest`
runs the Secure Login reference vectors and exits without opening a socket.

Set `CIS_WIRE=1` to log every byte sent and received at the B Plus layer.
It is verbose, and indispensable when something in the framing is off.

### Pointing WinCIM at the emulator

WinCIM dials a modem by default. To make it open a TCP connection instead,
edit `CIS.INI` in the WinCIM directory:

| Section | Key | Value |
| --- | --- | --- |
| `[Connector (CIS Connection)]` | `CommType` | `WINSOCK` |
| | `WinsockCommType` | `Local` |
| | `HostIPAddress` | `127.0.0.1` |
| `[Primary Network (CIS Connection)]` | `DisableSecureLogin` | `OFF` |

WinCIM connects on port **4144** and offers no setting for it, so run the
emulator on that port. The port argument exists for testing against other
clients.

Users live in `users.dat` next to the executable. The shipped file contains
`SYSOP`/`SYSOP` and `GUEST`/`GUEST`; the GUI can add more.

## Content

Pages, mailbox and forums are built in `HmiContent.cs`. They are plain C#
objects, not a data format, and the file is meant to be edited:

* `BuildDefaultPages()` — the page tree and its aliases
* `BuildMailbox()` / `BuildMailPages()` — the inbox
* `BuildForums()` / `BuildForumPages()` — forums and posts

To serve real content, replace those methods. Everything below them is
protocol and does not need to change.

## How it fits together

```
TCP
 └── Text phase      banner, Host Name, User ID, SLP, ESC I, mode negotiation
      └── CIS B Plus DLE frames, sequence numbers, checksums   BPlusTransport.cs
           └── HMI   <stream> <type> <fields>                  HmiProtocol.cs
                └──  pages, items, articles                    HmiContent.cs
```

## Documentation

The protocol notes are the substance of this project; the server is mostly a
transcription of them. They are in German.

| File | Contents |
| --- | --- |
| [HMI-PROTOKOLL.md](HMI-PROTOKOLL.md) | The HMI layer: message types, field encodings, B Plus framing |
| [SECURE-LOGIN.md](SECURE-LOGIN.md) | The Secure Login Protocol, with the derivation of every constant |
| [POST.md](POST.md) | Electronic Mail: what runs over HMI and what does not |
| [SUCHE.md](SUCHE.md) | Service search, and why the reply type is `0x23` |
| [MAILSEND-RE.md](MAILSEND-RE.md) | The unfinished mail-sending path, traced through both binaries |
| [RENDERING-WINE11.md](RENDERING-WINE11.md) | Running the client under Wine |
| [NAECHSTER-SCHRITT.md](NAECHSTER-SCHRITT.md) | Current state and pitfalls worth knowing before you start |
| [tools/README.md](tools/README.md) | The disassembly and probing tools |

## Roadmap

- [x] Login, transport and page layer
- [x] Mail reading, forums, service search
- [ ] **Mail sending.** Traced as far as `CS3.EXE 0x418561`: the send task
      fetches items for `CIS:MAIL` with a type `0x34` request and aborts
      immediately when the reply reports zero items. Feeding it a non-empty
      list gets past that check and keeps the connection open, but the client
      still refuses the upload, so the item flags it expects are not yet
      understood. Details in [MAILSEND-RE.md](MAILSEND-RE.md).
- [ ] Chat
- [ ] File libraries and downloads
- [ ] A content format, so that `HmiContent.cs` does not have to be edited

## Contributing

Bug reports and patches are welcome. If you change protocol behaviour, please
say which client build you tested against and, where relevant, quote the
address in the original binary that supports the change. That convention is
what keeps the documentation trustworthy.

## Licence

Copyright 2026 Dennis Heine.

Licensed under the Apache License, Version 2.0. See [LICENSE](LICENSE) for the
full text.

Parts of this repository are **not** covered by that licence: the original
WinCIM connection scripts in `Scripts/`, the decompiler output and extracted
resources in `CS3.reko/`, `CS3COR.reko/` and `src/`, and the Ghidra listings
in `re/`. Those are third-party material, kept for interoperability and
documentation only. See [NOTICE](NOTICE) for details.

CompuServe and WinCIM are trademarks of their respective owners. This project
is not affiliated with CompuServe Incorporated.
