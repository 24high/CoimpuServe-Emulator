import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;

public class FormcbDekomp extends GhidraScript {
    public void run() throws Exception {
        String[] namen = {"Untertyp 0x0C", "Untertyp 6", "Untertyp 8", "Untertyp 4"};
        long[] ziele = {0x124c2f80L, 0x124c29f0L, 0x124c2e90L, 0x124c2750L};
        DecompInterface di = new DecompInterface();
        di.openProgram(currentProgram);
        for (int i = 0; i < ziele.length; i++) {
            Address a = currentProgram.getAddressFactory().getDefaultAddressSpace().getAddress(ziele[i]);
            Function fn = getFunctionContaining(a);
            if (fn == null) { try { disassemble(a); createFunction(a, null); } catch (Exception e) {} fn = getFunctionContaining(a); }
            println("######## " + namen[i] + " @ 0x" + Long.toHexString(ziele[i]) + " ########");
            if (fn == null) { println("keine Funktion"); continue; }
            DecompileResults r = di.decompileFunction(fn, 120, monitor);
            if (r != null && r.decompileCompleted()) println(r.getDecompiledFunction().getC());
            else println("fehlgeschlagen");
        }
        di.dispose();
    }
}
