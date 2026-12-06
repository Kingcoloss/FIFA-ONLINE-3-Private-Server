// Inventory decoded instructions and VM-related references without changing code.
// @category Analysis
import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.*;
import ghidra.program.model.scalar.Scalar;
import ghidra.program.model.symbol.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public class VmIndicators extends GhidraScript {
    public void run() throws Exception {
        File out = new File(getScriptArgs()[0], currentProgram.getName() + ".vm-indicators.txt");
        Set<String> cpu = Set.of("CPUID", "RDTSC", "RDTSCP", "SIDT", "SGDT", "SLDT", "STR", "IN", "OUT", "VMCALL", "VMMCALL");
        Set<Function> candidates = new LinkedHashSet<>();
        Map<String, Integer> counts = new TreeMap<>();
        try (PrintWriter w = new PrintWriter(out, StandardCharsets.UTF_8)) {
            w.println("Program " + currentProgram.getName() + " sha256=" + currentProgram.getExecutableSHA256());
            w.println("Instructions are from the static listing; presence alone does not prove a VM rejection path.");
            InstructionIterator code = currentProgram.getListing().getInstructions(true);
            while (code.hasNext()) {
                Instruction i = code.next();
                String mnemonic = i.getMnemonicString();
                boolean interesting = cpu.contains(mnemonic);
                boolean error = false;
                for (int op = 0; op < i.getNumOperands(); op++) {
                    for (Object object : i.getOpObjects(op)) {
                        if (!(object instanceof Scalar)) continue;
                        long value = ((Scalar) object).getUnsignedValue();
                        if (value == 0xe0191003L || value == 0xe0191009L) error = true;
                    }
                }
                if (!interesting && !error) continue;
                int count = counts.merge(mnemonic, 1, Integer::sum);
                Function f = getFunctionContaining(i.getAddress());
                w.println((error ? "ERROR_CODE " : "CPU ") + i.getAddress() + " " + i + " function=" + (f == null ? "?" : f.getName()));
                if ((mnemonic.equals("CPUID") || error) && f != null) candidates.add(f);
                if (!mnemonic.equals("CPUID") && !error && count > 8) continue;
                Instruction before = i;
                for (int n = 0; n < 12 && before.getPrevious() != null; n++) before = before.getPrevious();
                int n = 0;
                for (Instruction context = before; context != null && n++ < 34; context = context.getNext())
                    w.println("  " + context.getAddress() + " " + context);
            }
            w.println("COUNTS " + counts);
            for (DataIterator data = currentProgram.getListing().getDefinedData(true); data.hasNext();) {
                Data d = data.next();
                if (!d.hasStringValue()) continue;
                String value = String.valueOf(d.getValue());
                String low = value.toLowerCase(Locale.ROOT);
                if (!(low.contains("vmware") || low.contains("virtualbox") || low.contains("vbox") || low.contains("parallels") ||
                      low.contains("hypervisor") || low.contains("microsoft hv") || low.contains("virtual machine") ||
                      low.contains("innotek") || low.contains("qemu") || low.contains("kvmkvm"))) continue;
                w.println("STRING " + d.getAddress() + " " + value);
                ReferenceIterator refs = currentProgram.getReferenceManager().getReferencesTo(d.getAddress());
                int n = 0;
                while (refs.hasNext() && n++ < 20) {
                    Reference r = refs.next();
                    Function f = getFunctionContaining(r.getFromAddress());
                    w.println("XREF " + r.getFromAddress() + " " + r.getReferenceType() + " " + (f == null ? "?" : f.getName()));
                    if (f != null) candidates.add(f);
                }
            }
            DecompInterface decompiler = new DecompInterface();
            try {
                decompiler.openProgram(currentProgram);
                for (Function f : candidates) {
                    w.println("\nFUNCTION " + f.getEntryPoint() + " " + f.getName());
                    ReferenceIterator callers = currentProgram.getReferenceManager().getReferencesTo(f.getEntryPoint());
                    int n = 0;
                    while (callers.hasNext() && n++ < 40) w.println("CALLER " + callers.next().getFromAddress());
                    DecompileResults result = decompiler.decompileFunction(f, 15, monitor);
                    if (result.decompileCompleted()) w.println(result.getDecompiledFunction().getC());
                    else w.println("DECOMPILE_ERROR " + result.getErrorMessage());
                    w.flush();
                }
            } finally { decompiler.dispose(); }
        }
        println("VM indicator evidence written: " + out);
    }
}
