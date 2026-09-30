import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;

public class Quelle extends GhidraScript {
    public void run() throws Exception {
        long[] ziele = {0x124c17f0L, 0x124c54b0L, 0x124a6900L};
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
            DecompileResults r = di.decompileFunction(fn, 180, monitor);
            if (r != null && r.decompileCompleted()) {
                String c = r.getDecompiledFunction().getC();
                if (c.length() > 1600) c = c.substring(0, 1600) + "\n...[gekuerzt]";
                println(c);
            }
        }
        di.dispose();
    }
}
