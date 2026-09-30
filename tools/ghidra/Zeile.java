import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;

public class Zeile extends GhidraScript {
    public void run() throws Exception {
        long[] ziele = {0x124dc3d0L, 0x124dc930L, 0x124c2440L};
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
                if (c.length() > 2500) c = c.substring(0, 2500) + "\n...[gekuerzt]";
                println(c);
            }
        }
        di.dispose();
    }
}
