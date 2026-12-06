// Export evidence for updater analysis without changing source binaries.
// @category Analysis
import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.DecompInterface;
import ghidra.app.decompiler.DecompileResults;
import ghidra.program.model.address.Address;
import ghidra.program.model.address.AddressIterator;
import ghidra.program.model.listing.*;
import ghidra.program.model.mem.MemoryBlock;
import ghidra.program.model.symbol.*;
import ghidra.program.model.scalar.Scalar;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public class XigncodeReport extends GhidraScript {
    public void run() throws Exception {
        File out = new File(getScriptArgs()[0], currentProgram.getName() + ".ghidra.txt");
        Set<Function> candidates = new LinkedHashSet<>();
        for (int n = 1; n < getScriptArgs().length; n++) {
            Function f = getFunctionContaining(toAddr(getScriptArgs()[n]));
            if (f != null) candidates.add(f);
        }
        try (PrintWriter w = new PrintWriter(out, StandardCharsets.UTF_8)) {
            w.println("Program: " + currentProgram.getName());
            w.println("Language: " + currentProgram.getLanguageID());
            w.println("Image base: " + currentProgram.getImageBase());
            w.println("Executable SHA256: " + currentProgram.getExecutableSHA256());
            for (MemoryBlock b : currentProgram.getMemory().getBlocks())
                w.println("BLOCK " + b.getName() + " " + b.getStart() + "-" + b.getEnd() + " exec=" + b.isExecute());
            SymbolTable st = currentProgram.getSymbolTable();
            AddressIterator entries = st.getExternalEntryPointIterator();
            while (entries.hasNext()) {
                Address a = entries.next();
                w.println("ENTRY " + a + " " + Arrays.toString(st.getSymbols(a)));
                Function f = getFunctionAt(a);
                if (f != null) candidates.add(f);
            }
            SymbolIterator symbols = st.getExternalSymbols();
            while (symbols.hasNext()) {
                Symbol s = symbols.next();
                w.println("IMPORT " + s.getName(true));
            }
            InstructionIterator code = currentProgram.getListing().getInstructions(true);
            List<Instruction> stores = new ArrayList<>();
            List<Long> values = new ArrayList<>();
            while (code.hasNext()) {
                Instruction i = code.next();
                if (i.getMnemonicString().equals("MOV") && i.getNumOperands() == 2 &&
                    i.getDefaultOperandRepresentation(0).contains("ptr [") &&
                    i.getOpObjects(1).length == 1 && i.getOpObjects(1)[0] instanceof Scalar) {
                    Scalar scalar = (Scalar) i.getOpObjects(1)[0];
                    if (scalar.bitLength() == 16) {
                        stores.add(i);
                        values.add(scalar.getUnsignedValue());
                    }
                }
                for (int op = 0; op < i.getNumOperands(); op++) {
                    for (Object object : i.getOpObjects(op)) {
                        if (!(object instanceof Scalar)) continue;
                        long value = ((Scalar) object).getUnsignedValue();
                        if (value != 0x786d6f4cL && value != 0x7473754dL && value != 0x614e6458L) continue;
                        Function f = getFunctionContaining(i.getAddress());
                        w.println("FORMAT_MAGIC " + i.getAddress() + " " + i + " " + (f == null ? "?" : f.getName()));
                        if (f != null) candidates.add(f);
                    }
                }
            }
            w.println("WORD_STORE_COUNT " + stores.size());
            for (String target : new String[] {"Current.rev", "current.rev", "CURRENT.REV", ".rev", "Current", "current", "xdna.xem"}) {
                for (int n = 0; n + target.length() <= values.size(); n++) {
                    long key = values.get(n) ^ target.charAt(0);
                    for (int step : new int[] {0, 1}) {
                        boolean match = true;
                        for (int j = 1; j < target.length(); j++) {
                            if ((values.get(n + j) ^ ((key + step * j) & 0xffff)) != target.charAt(j)) {
                                match = false;
                                break;
                            }
                        }
                        if (!match) continue;
                        Function f = getFunctionContaining(stores.get(n).getAddress());
                        w.println("ENCODED_STRING " + target + " " + stores.get(n).getAddress() + " key=" + key + " step=" + step);
                        if (f != null) candidates.add(f);
                    }
                }
            }
            DataIterator data = currentProgram.getListing().getDefinedData(true);
            while (data.hasNext()) {
                Data d = data.next();
                if (!d.hasStringValue()) continue;
                String value = String.valueOf(d.getValue());
                String low = value.toLowerCase(Locale.ROOT);
                if (!(low.contains(".rev") || low.contains("xign") || low.contains("xcorona") ||
                      low.contains("xnina") || low.contains("patch") || low.contains("curl_easy") ||
                      low.contains("download") || low.contains("vlizer") || low.contains("themida"))) continue;
                w.println("STRING " + d.getAddress() + " " + value.replace('\n', ' '));
                ReferenceIterator refs = currentProgram.getReferenceManager().getReferencesTo(d.getAddress());
                int count = 0;
                while (refs.hasNext() && count++ < 30) {
                    Reference r = refs.next();
                    Function f = getFunctionContaining(r.getFromAddress());
                    w.println("  XREF " + r.getFromAddress() + " " + r.getReferenceType() + " " + (f == null ? "?" : f.getName()));
                    if (f != null && candidates.size() < 35) candidates.add(f);
                }
            }
            w.println("FUNCTION_COUNT " + currentProgram.getFunctionManager().getFunctionCount());
            DecompInterface decompiler = new DecompInterface();
            try {
                decompiler.openProgram(currentProgram);
                for (Function f : candidates) {
                    monitor.checkCancelled();
                    w.println("\nFUNCTION " + f.getEntryPoint() + " " + f.getName());
                    ReferenceIterator callers = currentProgram.getReferenceManager().getReferencesTo(f.getEntryPoint());
                    while (callers.hasNext()) w.println("CALLER " + callers.next().getFromAddress());
                    InstructionIterator instructions = currentProgram.getListing().getInstructions(f.getBody(), true);
                    int count = 0;
                    while (instructions.hasNext() && count++ < 50) {
                        Instruction i = instructions.next();
                        w.println(i.getAddress() + " " + i);
                    }
                    DecompileResults result = decompiler.decompileFunction(f, 15, monitor);
                    if (result.decompileCompleted()) w.println(result.getDecompiledFunction().getC());
                    else w.println("DECOMPILE_ERROR " + result.getErrorMessage());
                    w.flush();
                }
            } finally { decompiler.dispose(); }
        }
        println("Evidence written: " + out);
    }
}
