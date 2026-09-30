# Baut 0xF5-Frames und legt sie in die Einspeisungsdatei.
import sys
DATEI = "/tmp/claude-1000/-home-dh-CoimpuServe-Emulator/59f599b7-e09a-41e3-a81b-dde88f0f83b9/scratchpad/cb_inject.txt"

def cstr(t): return t.encode("latin1") + b"\x00"

def frame(kanal, untertyp, *texte, byte=None):
    kopf = (kanal & 0x7FF) | ((untertyp & 0x1F) << 11)
    b = bytes([1]) + kopf.to_bytes(2, "little")
    if byte is not None:
        b += bytes([byte])
    for t in texte:
        b += cstr(t)
    return b

def schreibe(zeilen):
    with open(DATEI, "a") as f:
        for typ, roh in zeilen:
            f.write("%02X %s\n" % (typ, roh.hex()))

if __name__ == "__main__":
    pass
