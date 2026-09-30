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

"""CIS B+ Paketbau, rekonstruiert aus CCTN240C.DLL 0x1277f58d."""
import sys

DLE, ETX, ENQ, ACK, NAK = 0x10, 0x03, 0x05, 0x06, 0x15

# --- Pruefsummen, Ebene 0/1/2 (Tabelle bei 0x12790c30) ---
def _tab_msb(poly):
    t=[]
    for i in range(256):
        c=i<<8
        for _ in range(8):
            c=((c<<1)^poly)&0xFFFF if c&0x8000 else (c<<1)&0xFFFF
        t.append(c)
    return t
def _tab_lsb(poly):
    t=[]
    for i in range(256):
        c=i
        for _ in range(8):
            c=(c>>1)^poly if c&1 else c>>1
        t.append(c)
    return t
TAB1=_tab_msb(0x1021)      # 0x12790ee0
TAB2=_tab_lsb(0x8408)      # 0x127910e0

class Check:
    """Ebene 0: CIS-B Rotationssumme; 1: CRC16-CCITT; 2: CRC16-X.25"""
    def __init__(self, level):
        self.level=level
        self.v = 0 if level==0 else 0xFFFF
    def update(self, b):
        if self.level==0:
            v=(self.v*2)&0xFFFFFFFF
            if v & 0xFF00: v=(v & 0xFF)+1
            v=v+(b & 0xFF)
            if v & 0xFF00: v=(v & 0xFF)+1
            self.v=v & 0xFFFF
        elif self.level==1:
            idx=((self.v>>8)^b)&0xFF
            self.v=((self.v<<8)^TAB1[idx])&0xFFFF
        else:
            idx=(self.v^b)&0xFF
            self.v=(TAB2[idx]^(self.v>>8))&0xFFFF
    def emit(self):
        if self.level==0:   return [self.v & 0xFF]
        if self.level==1:   return [(self.v>>8)&0xFF, self.v & 0xFF]
        x=self.v ^ 0xFFFF
        return [x & 0xFF, (x>>8)&0xFF]

def quote(b, out):
    """DLE-Quoting wie 0x12780621.
       0x00..0x1F -> DLE (c+0x40)  =>  zweites Byte 0x40..0x5F
       0x80..0x9F -> DLE (c-0x20)  =>  zweites Byte 0x60..0x7F
       Die Zielbereiche ueberschneiden sich nicht, also eindeutig umkehrbar."""
    if b < 0x20:
        out.append(DLE); out.append(b+0x40)
    elif 0x80 <= b < 0xA0:
        out.append(DLE); out.append(b-0x20)
    else:
        out.append(b)

def unquote_byte(second):
    """Gegenstueck zu quote() fuer das Byte hinter einem DLE."""
    if 0x40 <= second <= 0x5F: return second - 0x40
    if 0x60 <= second <= 0x7F: return second + 0x20
    return second

def packet(payload, seq=0, level=0):
    """DLE 'B' <'0'+seq> <payload, gequotet> ETX <pruefsumme, gequotet>"""
    if isinstance(payload,str): payload=payload.encode('latin1')
    chk=Check(level)
    out=[DLE, ord('B'), 0x30+seq]
    chk.update(0x30+seq)
    for b in payload:
        chk.update(b)
        quote(b, out)
    out.append(ETX)
    chk.update(ETX)
    for b in chk.emit():
        quote(b, out)
    return bytes(out)

if __name__=="__main__":
    lvl=int(sys.argv[1]); seq=int(sys.argv[2]); pl=sys.argv[3]
    data=bytes(int(x,16) for x in pl.split()) if all(c in '0123456789abcdefABCDEF ' for c in pl) else pl.encode('latin1')
    p=packet(data,seq,lvl)
    print(' '.join('%02X'%b for b in p))
