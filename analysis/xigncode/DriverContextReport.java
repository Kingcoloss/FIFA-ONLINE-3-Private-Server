// Read-only evidence for driver handles, architecture fields and their callers.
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

public class DriverContextReport extends GhidraScript {
    public void run() throws Exception {
        String[] args = getScriptArgs();
        File out = new File(args[0]);
        Set<Function> functions = new LinkedHashSet<>();
        try (PrintWriter w = new PrintWriter(out, StandardCharsets.UTF_8)) {
            w.println("PROGRAM " + currentProgram.getName() + " SHA256 " + currentProgram.getExecutableSHA256());
            for (int n = 1; n < args.length; n++) {
                Address a = toAddr(args[n]);
                Function f = getFunctionContaining(a);
                w.println("TARGET " + a + " FUNCTION " + (f == null ? "undefined" : f.getEntryPoint()));
                if (f != null) functions.add(f);
                Instruction instruction = getInstructionAt(a);
                for (int j = 0; instruction != null && j < 16; j++, instruction = instruction.getNext())
                    w.println("TARGET_WINDOW " + instruction.getAddress() + " " + instruction);
            }
            InstructionIterator code = currentProgram.getListing().getInstructions(true);
            while (code.hasNext()) {
                Instruction i = code.next();
                if (!Set.of("CMP", "TEST").contains(i.getMnemonicString())) continue;
                for (int op = 0; op < i.getNumOperands(); op++) {
                    Object[] objects = i.getOpObjects(op);
                    if (objects.length != 1) continue;
                    for (Object object : objects) {
                        if (!(object instanceof Scalar)) continue;
                        long v = ((Scalar)object).getUnsignedValue();
                        if (v != 0xaa64L && v != 0x8664L && v != 0x14cL && v != 0xe0191003L) continue;
                        Function f = getFunctionContaining(i.getAddress());
                        w.println("MACHINE_OR_ERROR_COMPARE " + i.getAddress() + " " + i + " FUNCTION " + (f == null ? "undefined" : f.getEntryPoint()));
                    }
                }
            }
            DecompInterface decompiler = new DecompInterface();
            try {
                decompiler.openProgram(currentProgram);
                for (Function f : functions) {
                    monitor.checkCancelled();
                    w.println("\nFUNCTION " + f.getEntryPoint() + " " + f.getName());
                    w.println("SIGNATURE " + f.getSignature());
                    ReferenceIterator refs = currentProgram.getReferenceManager().getReferencesTo(f.getEntryPoint());
                    while (refs.hasNext()) {
                        Reference r = refs.next();
                        Function caller = getFunctionContaining(r.getFromAddress());
                        w.println("REFERENCE " + r.getFromAddress() + " " + r.getReferenceType() + " FUNCTION " + (caller == null ? "undefined" : caller.getEntryPoint()));
                    }
                    InstructionIterator listing = currentProgram.getListing().getInstructions(f.getBody(), true);
                    int count = 0;
                    while (listing.hasNext() && count++ < 1600) {
                        Instruction i = listing.next();
                        w.println("ASM " + i.getAddress() + " " + i);
                    }
                    if (listing.hasNext()) w.println("ASM_TRUNCATED");
                    DecompileResults result = decompiler.decompileFunction(f, 25, monitor);
                    if (result.decompileCompleted()) w.println(result.getDecompiledFunction().getC());
                    else w.println("DECOMPILE_ERROR " + result.getErrorMessage());
                    w.flush();
                }
            } finally { decompiler.dispose(); }
        }
        println("Driver-context evidence written: " + out);
    }
}
