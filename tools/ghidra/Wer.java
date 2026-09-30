import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.Reference;

public class Wer extends GhidraScript {
    public void run() throws Exception {
        long[] stellen = {0x124c3503L, 0x124be6a6L, 0x124cf179L};
        for (long z : stellen) {
            Address a = currentProgram.getAddressFactory().getDefaultAddressSpace().getAddress(z);
            Function fn = getFunctionContaining(a);
            println("######## Stelle 0x" + Long.toHexString(z) + " ########");
            if (fn == null) { println("keine Funktion"); continue; }
            println("Funktion: " + fn.getEntryPoint() + "  " + fn.getName());
            Reference[] refs = getReferencesTo(fn.getEntryPoint());
            StringBuilder sb = new StringBuilder("Aufrufer: ");
            for (Reference r : refs) sb.append(r.getFromAddress()).append(" ");
            println(sb.toString());
        }
    }
}
