#!/usr/bin/env python3
# Copyright 2026 Dennis Heine
#
# Licensed under the Apache License, Version 2.0 (the "License");
# you may not use this file except in compliance with the License.
# You may obtain a copy of the License at
#
#     http://www.apache.org/licenses/LICENSE-2.0
#
# Unless required by applicable law or agreed to in writing, software
# distributed under the License is distributed on an "AS IS" BASIS,
# WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
# See the License for the specific language governing permissions and
# limitations under the License.

"""Interaktiver CIS-Host: meldet an, macht ESC I und laesst sich dann
ueber eine Kommandodatei mit beliebigen Bytes fuettern."""
import socket, threading, time, hashlib, random, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bplus import packet, Check, DLE, ETX, ENQ, ACK, NAK, unquote_byte

ALPHA="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/"
def cks(b):
    s=0;i=0;n=len(b)
    while n>1: s+=b[i]|(b[i+1]<<8); i+=2; n-=2
    if n>0: s+=b[i]
    while s&0xFFFF0000: s=(s>>16)+(s&0xFFFF)
    while s&0xFFFFFF00: s=(s&0xFF)+(s>>8)
    return (~s)&0xFF
def encode(data,width=76):
    w=bytes(data)+bytes([cks(data)]); out=[];col=0
    for i in range(0,len(w),3):
        b0=w[i];b1=w[i+1] if i+1<len(w) else 0;b2=w[i+2] if i+2<len(w) else 0
        v=(b0<<16)|(b1<<8)|b2
        q=[ALPHA[(v>>18)&63],ALPHA[(v>>12)&63],
           ALPHA[(v>>6)&63] if i+1<len(w) else '=',
           ALPHA[v&63] if i+2<len(w) else '=']
        for c in q:
            if col==width: out.append('\r'); col=0
            out.append(c); col+=1
    return ''.join(out)
def decode(t):
    q=0
    for c in t:
        if c=='\0': break
        if ord(c)>0x7F: return None
        if c.isspace() or c=='.': continue
        if c.isalnum() or c in '+/=': q+=1; continue
        return None
    if q==0 or q>1000 or q%4: return None
    acc=0;bits=0;out=bytearray()
    for c in t:
        if c in '\0=.': break
        if c.isspace(): continue
        v=ALPHA.find(c)
        if v<0: return None
        acc=(acc<<6)|v; bits+=6
        if bits>=8: bits-=8; out.append((acc>>bits)&0xFF)
    if len(out)<1: return None
    pl=bytes(out[:-1])
    return pl if cks(pl)==out[-1] else None
def pwkey(pw): return hashlib.md5(b''.join(bytes([0,ord(c.lower())]) for c in pw)).digest()
Z=bytes(48)
T0=time.time()
def log(d,m): print("%7.2f %s %s"%(time.time()-T0,d,m),flush=True)
def dump(b):
    hx=' '.join('%02X'%x for x in b[:128])
    tx=''.join(chr(x) if 32<=x<127 else '.' for x in b[:128])
    return "%d B: %s |%s|%s"%(len(b),hx,tx,' ...' if len(b)>128 else '')

CMDFILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "host.cmd")
PW = "test123"
ESCI = os.environ.get("ESCI","1")=="1"

LATEST = [0]
CASE = [0]


def w16(v):    return bytes([v & 0xFF, (v>>8) & 0xFF])
def cstr(t):   return t.encode('latin-1')+b"\x00"
def varint(v):
    if v < 0x80: return bytes([v])
    return bytes([0x80 | (v & 0x7F), (v>>7) & 0xFF])
def b3(v):     return bytes([v & 0xFF, (v>>8) & 0xFF, (v>>16) & 0xFF])
def page27(name, items=None, pid=1):
    """HMI-Nachricht Typ 0x27: Seiten-/Menuebeschreibung.
       Aufbau laut CCTN240C 0x1276b0cd:
         RB flags | RS seitenname | R3 seiten-id | RB anzahl
         RV ? | RW flags2 | RB anz-extrabytes | RB ?
         je Eintrag: RB typ | RB eigenschaften | RS text [| RS ziel]"""
    if items is None:
        items = [("Was ist neu bei CompuServe", 0),
                 ("Nachrichten", 0),
                 ("Wetter", 0),
                 ("Foren", 0)]
    body  = bytes([0x00])
    body += cstr(name or "CIS:TOP")
    body += b3(pid)
    body += bytes([len(items)])
    body += varint(0)
    body += w16(0x0000)
    body += bytes([0x00])
    body += bytes([0x00])
    for i,(text,flags) in enumerate(items):
        body += bytes([i+1, flags & 0xFF]) + cstr(text)
    return body

def itementry(idx, text, flags=0, target=None):
    """Ein Menueeintrag: RB index | RB eigenschaften | RS text [| RS ziel]"""
    b = bytes([idx, flags & 0xFF]) + cstr(text)
    if flags & 0x40: b += cstr(target or "")
    return b

def items35(items=None):
    """HMI-Nachricht Typ 0x35: reine Eintragsliste (CCTN240C 0x1276bce5)."""
    if items is None:
        items = [("Nachrichten", 0), ("Wetter", 0), ("Forum", 0)]
    body = bytes([len(items)])
    for i,(t,f) in enumerate(items): body += itementry(i+1, t, f)
    return body

def dostime(d=1,mo=1,y=20,h=12,mi=0,sec=0):
    w1 = (d & 0x1F) | ((mo & 0x3F)<<5) | ((y & 0x1F)<<11)
    w2 = (sec & 0x1F) | ((mi & 0x0F)<<5) | ((h & 0x7F)<<9)
    return w16(w1)+w16(w2)

class Session(threading.Thread):
    def __init__(self,c,a,sid):
        super().__init__(daemon=True); self.c=c; self.a=a; self.buf=""; self.sid=sid
    def send(self,t):
        b=t.encode('latin1') if isinstance(t,str) else t
        log("=>",dump(b)); self.c.sendall(b)
    def pump(self,to):
        self.c.settimeout(to)
        try: d=self.c.recv(65536)
        except socket.timeout: return None
        if not d: raise EOFError
        log("<=",dump(d)); self.buf+=d.decode('latin1'); return d
    def wait_for(self,pat,to=40):
        end=time.time()+to
        while True:
            i=self.buf.find(pat)
            if i>=0:
                sc=self.buf[:i]; self.buf=self.buf[i+len(pat):]; return sc
            if time.time()>end: raise TimeoutError(pat)
            self.pump(max(0.2,end-time.time()))
    def bplus(self):
        """B+-Transport mit korrekter Sequenzfuehrung."""
        if os.environ.get("PROBE")=="1":
            self.probe(); return
        if os.environ.get("BRUTE")=="1":
            self.brute(); return
        self.raw=bytearray()
        log("##","B+ starten: ENQ")
        self.send(bytes([ENQ]))
        # auf die vollstaendige Antwort DLE + + DLE 0 warten
        end=time.time()+5
        while len(self.raw)<5 and time.time()<end:
            self.drain(0.4)
        log("##","ENQ-Antwort: %s" % ' '.join('%02X'%b for b in self.raw))
        self.raw=bytearray()
        self.txseq=1
        log("##","Sende '+' (Parameteranfrage), seq=%d" % self.txseq)
        # data[0]='+', data[3]=max Paketgroesse in 128er-Einheiten, data[4]=Pruefsummenebene
        # data[3]=Paketgroesse, data[4]=Pruefsummenebene, data[6]!=0 schaltet HMI frei
        params=bytes([0x2B,0x04,0x04,0x02,0x00,0x00,0x01])
        self.send(packet(params, self.txseq, 0))
        self.txseq=(self.txseq+1)%10
        # auf das '+'-Paket des Clients warten und quittieren
        end=time.time()+15
        while time.time()<end and not getattr(self,'gotparams',False):
            self.drain(0.3); self.scan()
        if not getattr(self,'gotparams',False):
            log("##","kein Parameterpaket vom Client")
        # Typen durchprobieren
        time.sleep(1.5)
        log("##","warte auf HMI-Nachrichten des Clients")
        log("##","Typen durch, lausche weiter")
        deadline=time.time()+180
        while time.time()<deadline:
            self.drain(0.3)
            self.scan()

    def drain(self, to):
        self.c.settimeout(to)
        try: d=self.c.recv(65536)
        except socket.timeout: return
        if not d: raise EOFError
        log("<=",dump(d)); self.raw+=d

    def scan(self):
        """Sucht vollstaendige Pakete im Rohpuffer und quittiert sie."""
        while True:
            # Quittungen des Clients wegnehmen
            k=0
            while k+1 < len(self.raw):
                if self.raw[k]==DLE and 0x30 <= self.raw[k+1] <= 0x39 and \
                   not (k+1 < len(self.raw) and self.raw[k+1]==ord('B')):
                    log("##","Quittung fuer seq %d" % (self.raw[k+1]-0x30))
                    del self.raw[k:k+2]
                    continue
                break
            i=self.raw.find(bytes([DLE,ord('B')]))
            if i<0:
                if len(self.raw)>4096: del self.raw[:-64]
                return
            if len(self.raw) < i+4: return
            seq=self.raw[i+2]-0x30
            j=i+3; payload=bytearray(); done=False
            while j < len(self.raw):
                b=self.raw[j]
                if b==DLE:
                    if j+1>=len(self.raw): return
                    payload.append(unquote_byte(self.raw[j+1])); j+=2
                elif b==ETX:
                    done=True; j+=1; break
                else:
                    payload.append(b); j+=1
            if not done: return
            # Pruefsumme (gequotet) ueberspringen
            if j<len(self.raw) and self.raw[j]==DLE:
                if j+1>=len(self.raw): return
                j+=2
            elif j<len(self.raw):
                j+=1
            else:
                return
            del self.raw[:j]
            typ=chr(payload[0]) if payload else '?'
            log("##","PAKET seq=%d typ=%r nutzdaten=%s" % (
                seq, typ, ' '.join('%02X'%b for b in payload)))
            txt=''.join(chr(b) if 32<=b<127 else '.' for b in payload)
            log("##","          als Text: |%s|" % txt)
            self.send(bytes([DLE, 0x30+seq]))
            if typ=='+': self.gotparams=True
            # HMI-Nachricht: <stream> <typ> <felder...>
            if typ in ('L','M') and len(payload)>=3:
                stream, htyp = payload[1], payload[2]
                self.hmi(stream, htyp, payload[3:])

    # ---- HMI-Antwortschicht -------------------------------------------------
    def hsend(self, stream, htyp, body=b""):
        time.sleep(0.12)
        self.send(packet(b"L"+bytes([stream,htyp])+body, self.txseq, 0))
        self.txseq=(self.txseq+1)%10

    def hmi(self, stream, htyp, fields):
        log("##","   HMI: stream=%d typ=%#04x felder=%s" % (
            stream, htyp, ' '.join('%02X'%b for b in fields)))
        if htyp==0x20:
            # Antwort: Typ 0x21 (Seiten-/Menuebeschreibung)
            body = w16(0x0000) + dostime() + cstr("CompuServe") + cstr("CIS") + cstr("TOP") + varint(0)
            log("##","   -> Typ 0x21 (Seitenantwort) %s" % ' '.join('%02X'%b for b in body))
            self.hsend(stream, 0x21, body); return
        if htyp==0x24:
            name = fields.split(b"\x00")[0].decode('latin-1')
            body = page27(name)
            log("##","   -> Typ 0x27 (Seite %r) %s" % (name, ' '.join('%02X'%b for b in body)))
            self.hsend(stream, 0x27, body); return
        if htyp==0x25:
            # Eintrag ausgewaehlt: <name> <varint index>  -> Unterseite als Typ 0x27
            name = fields.split(b"\x00")[0].decode('latin-1')
            idx  = fields[len(name)+1] if len(fields) > len(name)+1 else 1
            sub  = "%s/%d" % (name, idx)
            body = page27(sub, items=[("Eintrag A", 0), ("Eintrag B", 0)], pid=0x100+idx)
            log("##","   -> Typ 0x27 (Unterseite %r)" % sub)
            self.hsend(stream, 0x27, body); return
        if htyp==0x34:
            name = fields.split(b"\x00")[0].decode('latin-1')
            body = items35()
            log("##","   -> Typ 0x35 (Eintragsliste zu %r) %s" % (name, ' '.join('%02X'%b for b in body)))
            self.hsend(stream, 0x35, body); return
        # sonst: generisches ACK <stream> 01 <typ>
        log("##","   -> ACK")
        self.hsend(stream, 0x01, bytes([htyp]))

    def run(self):
        log("--","Verbindung von %s:%d"%self.a)
        try:
            time.sleep(0.4); self.buf=""
            self.send("\r\nCONNECT 9600\r\n\r\nHost Name: ")
            self.wait_for("\r")
            self.send("\r\nUser ID: ")
            line=self.wait_for("\r").strip(); log("--","User ID: %r"%line)
            H=bytes(random.getrandbits(8) for _ in range(128))
            self.send("RA:\r\n"+encode(H)+".\r\n")
            self.wait_for("RB:"); M=decode(self.wait_for("."))
            self.wait_for("UR:"); ur=self.wait_for(".")
            K=pwkey(PW)
            if ''.join(ur.split())!=''.join(encode(hashlib.md5(K+Z+H+M+K).digest()).split()):
                log("--","UserResponse falsch"); self.send("No.\r\n"); return
            self.send("HR:\r\n"+encode(hashlib.md5(K+Z+M+H+K).digest())+".\r\n")
            log("--","=== angemeldet ===")
            if ESCI:
                self.send(b"\x1bI")
                time.sleep(1.0); self.pump(3)
                self.buf=""
                self.send(b"\x1b[>0q"); time.sleep(1.0); self.pump(3)
                self.buf=""
                self.send(b"\x1b[>3;3p"); time.sleep(1.0); self.pump(3)
                self.send(b"\x06"); time.sleep(0.5)
                log("--","=== HMI-Modus ausgehandelt ===")
                self.bplus()
                return
            log("##","bereit - schreibe Bytes nach %s"%CMDFILE)
            try: os.remove(CMDFILE)
            except OSError: pass
            while True:
                if self.sid==LATEST[0] and os.path.exists(CMDFILE):
                    try:
                        raw=open(CMDFILE,'rb').read()
                        os.remove(CMDFILE)
                    except OSError:
                        raw=b''
                    if raw:
                        # Format: Hexbytes, Leerzeichen getrennt
                        try:
                            data=bytes(int(x,16) for x in raw.split())
                            log("##","Kommando aus Datei"); self.send(data)
                        except ValueError:
                            log("##","ungueltiges Hex: %r"%raw[:60])
                self.pump(0.4)
        except EOFError: log("--","Client hat geschlossen")
        except Exception as e: log("--","%s: %s"%(type(e).__name__,e))
        finally:
            try: self.c.close()
            except: pass

port=int(sys.argv[1]) if len(sys.argv)>1 else 4144
srv=socket.socket(); srv.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1)
srv.bind(("0.0.0.0",port)); srv.listen(5)
print("Interaktiver Host auf %d, Kommandodatei %s"%(port,CMDFILE),flush=True)
while True:
    c,a=srv.accept(); LATEST[0]+=1; Session(c,a,LATEST[0]).start()
