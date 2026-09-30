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

"""Kleines Werkzeug, um die WinCIM-DLLs zu lesen.

Damit ist das ganze HMI-Protokoll aus CCTN240C.DLL und CS3COR.DLL
zurueckgewonnen worden. Braucht nur capstone.

Beispiele:

    python3 pe.py disasm CCTN240C.DLL 0x1276848c 40
    python3 pe.py exports CCTN240C.DLL 240 260
    python3 pe.py imports CS3COR.DLL 0x1209d3c8
    python3 pe.py xrefs CS3COR.DLL ADMHMI
    python3 pe.py calls CCTN240C.DLL 0x1276848c
"""
import struct
import sys

from capstone import CS_ARCH_X86, CS_MODE_32, Cs


class PE:
    def __init__(self, path):
        self.path = path
        d = open(path, 'rb').read()
        self.d = d
        pe = struct.unpack_from('<I', d, 0x3c)[0]
        nsec, optsz = struct.unpack_from('<H', d, pe + 6)[0], struct.unpack_from('<H', d, pe + 20)[0]
        opt = pe + 24
        self.imgbase = struct.unpack_from('<I', d, opt + 28)[0]
        self.secs = []
        off = opt + optsz
        for _ in range(nsec):
            name = d[off:off + 8].rstrip(b'\0').decode(errors='replace')
            vsz, va, rsz, rp = struct.unpack_from('<IIII', d, off + 8)
            self.secs.append(dict(name=name, va=va, vsz=vsz, rp=rp, rsz=rsz))
            off += 40
        self.datadirs = []
        ndd = struct.unpack_from('<I', d, opt + 92)[0]
        for i in range(ndd):
            self.datadirs.append(struct.unpack_from('<II', d, opt + 96 + i * 8))

    # --- Adressumrechnung ---------------------------------------------------

    def va2off(self, va):
        rva = va - self.imgbase
        for s in self.secs:
            if s['va'] <= rva < s['va'] + max(s['vsz'], s['rsz']):
                o = s['rp'] + (rva - s['va'])
                if o < len(self.d):
                    return o
        return None

    def off2va(self, off):
        for s in self.secs:
            if s['rp'] <= off < s['rp'] + s['rsz']:
                return self.imgbase + s['va'] + (off - s['rp'])
        return None

    def sec(self, name):
        for s in self.secs:
            if s['name'] == name:
                return s
        return None

    def read(self, va, n):
        o = self.va2off(va)
        return None if o is None else self.d[o:o + n]

    def cstr(self, va, limit=200):
        b = self.read(va, limit) or b''
        return b.split(b'\0')[0].decode('latin-1')

    # --- Disassemblieren ----------------------------------------------------

    def disasm(self, va, n=60):
        """Ab einer Adresse dekodieren. Nur sinnvoll, wenn va wirklich ein
        Befehlsanfang ist - sonst laeuft der Dekoder aus dem Tritt."""
        md = Cs(CS_ARCH_X86, CS_MODE_32)
        code = self.d[self.va2off(va):self.va2off(va) + n * 16]
        out = []
        for ins in md.disasm(code, va):
            out.append('%08x  %s %s' % (ins.address, ins.mnemonic, ins.op_str))
            if len(out) >= n:
                break
        return '\n'.join(out)

    def func(self, va, limit=0x800):
        """Ab dem Funktionsanfang bis zum ersten ret."""
        md = Cs(CS_ARCH_X86, CS_MODE_32)
        o = self.va2off(va)
        out = []
        for ins in md.disasm(self.d[o:o + limit], va):
            out.append((ins.address, '%s %s' % (ins.mnemonic, ins.op_str)))
            if ins.mnemonic == 'ret':
                break
        return out

    def func_start(self, va, back=0x600):
        """Rueckwaerts nach 'push ebp; mov ebp,esp' suchen."""
        o = self.va2off(va)
        for i in range(o, max(0, o - back), -1):
            if self.d[i] == 0x55 and self.d[i + 1] == 0x8b and self.d[i + 2] == 0xec:
                return self.off2va(i)
        return None

    # --- Verweise -----------------------------------------------------------

    def imm_refs(self, value):
        """Alle Stellen, an denen der 32-Bit-Wert woertlich vorkommt."""
        pat = struct.pack('<I', value)
        res, i = [], self.d.find(pat)
        while i != -1:
            va = self.off2va(i)
            if va:
                res.append(va)
            i = self.d.find(pat, i + 1)
        return res

    def calls_to(self, target):
        """Alle 'call rel32' auf eine Adresse, innerhalb von .text."""
        sec = self.sec('.text')
        res = []
        for off in range(sec['rp'], sec['rp'] + sec['rsz'] - 5):
            if self.d[off] == 0xE8:
                rel = struct.unpack_from('<i', self.d, off + 1)[0]
                va = self.off2va(off)
                if va is not None and va + 5 + rel == target:
                    res.append(va)
        return res

    # --- Aus- und Einfuhr ---------------------------------------------------

    def exports(self):
        """Ordinal -> Adresse."""
        rva, _ = self.datadirs[0]
        o = self.va2off(self.imgbase + rva)
        vals = struct.unpack_from('<IIHHIIIIIII', self.d, o)
        base, naddr, addrrva = vals[5], vals[6], vals[8]
        fa = self.va2off(self.imgbase + addrrva)
        out = {}
        for i in range(naddr):
            f = struct.unpack_from('<I', self.d, fa + 4 * i)[0]
            if f:
                out[i + base] = f + self.imgbase
        return out

    def imports(self):
        """IAT-Adresse -> (dll, name oder ord_N)."""
        rva, _ = self.datadirs[1]
        o = self.va2off(self.imgbase + rva)
        out = {}
        while True:
            olt, _ts, _fc, namerva, fdt = struct.unpack_from('<IIIII', self.d, o)
            if namerva == 0:
                break
            no = self.va2off(self.imgbase + namerva)
            dll = self.d[no:self.d.find(b'\0', no)].decode()
            t = self.va2off(self.imgbase + (olt or fdt))
            slot = self.imgbase + fdt
            i = 0
            while True:
                v = struct.unpack_from('<I', self.d, t + 4 * i)[0]
                if v == 0:
                    break
                if v & 0x80000000:
                    nm = 'ord_%d' % (v & 0xFFFF)
                else:
                    n2 = self.va2off(self.imgbase + v)
                    nm = self.d[n2 + 2:self.d.find(b'\0', n2 + 2)].decode(errors='replace')
                out[slot + 4 * i] = (dll, nm)
                i += 1
            o += 20
        return out

    def thunk_target(self, va):
        """Bei 'jmp dword ptr [x]' die Adresse x liefern."""
        b = self.read(va, 6)
        if b and b[0] == 0xFF and b[1] == 0x25:
            return struct.unpack_from('<I', b, 2)[0]
        return None


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return
    cmd, path = sys.argv[1], sys.argv[2]
    p = PE(path)

    if cmd == 'disasm':
        va = int(sys.argv[3], 0)
        n = int(sys.argv[4]) if len(sys.argv) > 4 else 60
        print(p.disasm(va, n))

    elif cmd == 'func':
        va = int(sys.argv[3], 0)
        for a, t in p.func(va):
            print('%08x  %s' % (a, t))

    elif cmd == 'exports':
        lo = int(sys.argv[3]) if len(sys.argv) > 3 else 0
        hi = int(sys.argv[4]) if len(sys.argv) > 4 else 100000
        for o, a in sorted(p.exports().items()):
            if lo <= o <= hi:
                print('ord %-5d %08x' % (o, a))

    elif cmd == 'imports':
        want = int(sys.argv[3], 0) if len(sys.argv) > 3 else None
        for slot, (dll, nm) in sorted(p.imports().items()):
            if want is None or slot == want:
                print('%08x  %s!%s' % (slot, dll, nm))

    elif cmd == 'xrefs':
        text = sys.argv[3].encode('latin-1') + b'\0'
        i = p.d.find(text)
        while i != -1:
            va = p.off2va(i)
            if va:
                print('Zeichenkette %08x' % va)
                for r in p.imm_refs(va):
                    print('   verwendet bei %08x' % r)
            i = p.d.find(text, i + 1)

    elif cmd == 'calls':
        for c in p.calls_to(int(sys.argv[3], 0)):
            print('%08x' % c)

    else:
        print(__doc__)


if __name__ == '__main__':
    main()
