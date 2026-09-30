import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;

public class Liste extends GhidraScript {
    public void run() throws Exception {
        long[] ziele = {0x124bfc2eL, 0x124e512aL, 0x124eb1ebL, 0x124f11e6L};
        DecompInterface di = new DecompInterface();
        di.openProgram(currentProgram);
        for (long z : ziele) {
            Address a = currentProgram.getAddressFactory().getDefaultAddressSpace().getAddress(z);
            Function fn = getFunctionContaining(a);
            println("######## Stelle 0x" + Long.toHexString(z) + " ########");
            if (fn == null) { println("keine Funktion"); continue; }
            println("Funktion: " + fn.getEntryPoint());
            DecompileResults r = di.decompileFunction(fn, 120, monitor);
            if (r != null && r.decompileCompleted()) {
                String c = r.getDecompiledFunction().getC();
                if (c.length() > 2200) c = c.substring(0, 2200) + "\n...[gekuerzt]";
                println(c);
            }
        }
        di.dispose();
    }
}
