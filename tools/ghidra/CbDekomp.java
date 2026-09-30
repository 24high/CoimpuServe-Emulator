import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;

public class CbDekomp extends GhidraScript {
    public void run() throws Exception {
        long[] ziele = {
            0x12774ed2L,  // Sender 0xE7
            0x127747a5L,  // Sender 0xE9
            0x12774adaL,  // Sender 0xF9
            0x12775216L   // Sender 0xF1
        };
        DecompInterface di = new DecompInterface();
        di.openProgram(currentProgram);
        for (long z : ziele) {
            Address a = currentProgram.getAddressFactory().getDefaultAddressSpace().getAddress(z);
            Function fn = getFunctionContaining(a);
            if (fn == null) {
                try { disassemble(a); createFunction(a, null); } catch (Exception e) {}
                fn = getFunctionContaining(a);
            }
            println("######## Ziel 0x" + Long.toHexString(z) + " ########");
            if (fn == null) { println("keine Funktion gefunden"); continue; }
            println("Funktion: " + fn.getName() + " @ " + fn.getEntryPoint());
            DecompileResults r = di.decompileFunction(fn, 120, monitor);
            if (r != null && r.decompileCompleted()) {
                println(r.getDecompiledFunction().getC());
            } else {
                println("Dekompilierung fehlgeschlagen: " + (r == null ? "null" : r.getErrorMessage()));
            }
        }
        di.dispose();
    }
}
