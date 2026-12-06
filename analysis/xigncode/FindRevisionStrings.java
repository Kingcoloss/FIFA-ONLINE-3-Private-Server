// Recover revision strings assembled via constant arithmetic and stack stores.
// @category Analysis
import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.lang.Register;
import ghidra.program.model.listing.*;
import ghidra.program.model.scalar.Scalar;
import ghidra.program.util.*;
import java.math.BigInteger;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public class FindRevisionStrings extends GhidraScript {
    private int storeWidth(Instruction i) {
        if (!i.getMnemonicString().equals("MOV") || i.getNumOperands() != 2) return 0;
        String destination = i.getDefaultOperandRepresentation(0);
        if (destination.startsWith("word ptr [")) return 16;
        if (destination.startsWith("byte ptr [")) return 8;
        return 0;
    }

    public void run() throws Exception {
        File out = new File(getScriptArgs()[0], currentProgram.getName() + ".revision-search.txt");
        String[] targets = getScriptArgs().length > 1 ? Arrays.copyOfRange(getScriptArgs(), 1, getScriptArgs().length) :
            new String[] {"Current.rev", "current.rev", "CURRENT.REV", ".rev", "Current", "current", "xdna.xem", "x3b:: iex", "IsWow64Process"};
        Set<Function> matches = new LinkedHashSet<>();
        int scanned = 0;
        try (PrintWriter w = new PrintWriter(out, StandardCharsets.UTF_8)) {
            w.println("TARGETS " + Arrays.toString(targets));
            FunctionIterator functions = currentProgram.getFunctionManager().getFunctions(true);
            while (functions.hasNext()) {
                monitor.checkCancelled();
                Function f = functions.next();
                int count = 0;
                InstructionIterator code = currentProgram.getListing().getInstructions(f.getBody(), true);
                while (code.hasNext()) if (storeWidth(code.next()) != 0) count++;
                if (count < 4) continue;
                scanned++;
                Map<Integer, TreeMap<Address, Long>> allStores = new HashMap<>();
                allStores.put(8, new TreeMap<>());
                allStores.put(16, new TreeMap<>());
                ContextEvaluator evaluator = new ContextEvaluatorAdapter() {
                    @Override
                    public boolean evaluateContext(VarnodeContext context, Instruction i) {
                        int width = storeWidth(i);
                        if (width == 0) return false;
                        TreeMap<Address, Long> stores = allStores.get(width);
                        Scalar scalar = i.getScalar(1);
                        if (scalar != null) stores.put(i.getAddress(), scalar.getUnsignedValue());
                        else {
                            Register r = i.getRegister(1);
                            BigInteger value = r == null ? null : context.getValue(r, false);
                            if (value != null) stores.put(i.getAddress(), value.longValue() & ((1L << width) - 1));
                        }
                        return false;
                    }
                };
                SymbolicPropogator propagator = new SymbolicPropogator(currentProgram, false);
                propagator.flowConstants(f.getEntryPoint(), f.getBody(), evaluator, true, monitor);
                for (int width : new int[] {8, 16}) {
                TreeMap<Address, Long> stores = allStores.get(width);
                List<Address> addresses = new ArrayList<>(stores.keySet());
                List<Long> values = new ArrayList<>(stores.values());
                long mask = (1L << width) - 1;
                for (String target : targets) {
                    for (int n = 0; n + target.length() <= values.size(); n++) {
                        for (String cipher : new String[] {"XOR", "ADD"}) {
                        long key = cipher.equals("XOR") ? values.get(n) ^ target.charAt(0) :
                            (values.get(n) - target.charAt(0)) & mask;
                        for (int step : new int[] {-1, 0, 1}) {
                            boolean match = true;
                            for (int j = 1; j < target.length(); j++) {
                                long encoded = cipher.equals("XOR") ? target.charAt(j) ^ ((key + step * j) & mask) :
                                    (target.charAt(j) + key + step * j) & mask;
                                if (values.get(n + j) != encoded) {
                                    match = false;
                                    break;
                                }
                            }
                            if (!match) continue;
                            w.println("MATCH " + target + " function=" + f.getEntryPoint() + " store=" + addresses.get(n) + " width=" + width + " cipher=" + cipher + " key=" + key + " step=" + step);
                            matches.add(f);
                            w.flush();
                        }
                        }
                    }
                }
                }
            }
            w.println("FUNCTIONS_WITH_BYTE_OR_WORD_STORES_SCANNED " + scanned);
            DecompInterface decompiler = new DecompInterface();
            try {
                decompiler.openProgram(currentProgram);
                for (Function f : matches) {
                    w.println("\nFUNCTION " + f.getEntryPoint());
                    DecompileResults result = decompiler.decompileFunction(f, 20, monitor);
                    if (result.decompileCompleted()) w.println(result.getDecompiledFunction().getC());
                    else w.println(result.getErrorMessage());
                }
            } finally { decompiler.dispose(); }
        }
        println("Revision evidence written: " + out);
    }
}
