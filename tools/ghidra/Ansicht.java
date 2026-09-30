import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;

public class Ansicht extends GhidraScript {
    public void run() throws Exception {
        long[] ziele = {0x124dbf90L};
        DecompInterface di = new DecompInterface();
        di.openProgram(currentProgram);
        for (long z : ziele) {
            Address a = currentProgram.getAddressFactory().getDefaultAddressSpace().getAddress(z);
            Function fn = getFunctionContaining(a);
            if (fn == null) {
                try { disassemble(a); createFunction(a, null); } catch (Exception e) {}
                fn = getFunctionContaining(a);
            }
            println("######## 0x" + Long.toHexString(z) + " ########");
            if (fn == null) { println("keine Funktion"); continue; }
            println("Name: " + fn.getName() + "  Eintritt: " + fn.getEntryPoint());
            DecompileResults r = di.decompileFunction(fn, 180, monitor);
            if (r != null && r.decompileCompleted()) println(r.getDecompiledFunction().getC());
            else println("fehlgeschlagen");
        }
        di.dispose();
    }
}
