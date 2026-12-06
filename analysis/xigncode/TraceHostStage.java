// Follow statically resolved code from the observed next-stage entry.
// @category Analysis
import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public class TraceHostStage extends GhidraScript {
    public void run() throws Exception {
        File out = new File(getScriptArgs()[0], "host-stage1-reachable.txt");
        Deque<Function> queue = new ArrayDeque<>();
        Set<Address> visited = new LinkedHashSet<>();
        Function start = getFunctionAt(toAddr("007e8e36"));
        if (start == null) throw new IllegalStateException("Missing next-stage entry");
        queue.add(start);
        DecompInterface decompiler = new DecompInterface();
        try (PrintWriter w = new PrintWriter(out, StandardCharsets.UTF_8)) {
            decompiler.openProgram(currentProgram);
            int unresolved = 0;
            while (!queue.isEmpty() && visited.size() < 128) {
                monitor.checkCancelled();
                Function f = queue.removeFirst();
                if (!visited.add(f.getEntryPoint())) continue;
                w.println("\nFUNCTION " + f.getEntryPoint() + " " + f.getName());
                Set<Function> targets = new LinkedHashSet<>(f.getCalledFunctions(monitor));
                InstructionIterator instructions = currentProgram.getListing().getInstructions(f.getBody(), true);
                int count = 0;
                while (instructions.hasNext()) {
                    Instruction i = instructions.next();
                    if (count++ < 30) w.println("  " + i.getAddress() + " " + i);
                    if ((i.getFlowType().isCall() || i.getFlowType().isJump()) && i.getFlowType().isComputed()) {
                        unresolved++;
                        w.println("COMPUTED_FLOW " + i.getAddress() + " " + i);
                    }
                    for (Address flow : i.getFlows()) {
                        Function target = getFunctionAt(flow);
                        if (target != null && target != f) targets.add(target);
                    }
                }
                for (Function target : targets) {
                    w.println("EDGE " + f.getEntryPoint() + " -> " + target.getEntryPoint() + " " + target.getName());
                    long address = target.getEntryPoint().getOffset();
                    if (!target.isExternal() && address >= 0x7a3000 && address < 0xb8b000 && !visited.contains(target.getEntryPoint()))
                        queue.add(target);
                }
                DecompileResults result = decompiler.decompileFunction(f, 10, monitor);
                if (result.decompileCompleted()) w.println(result.getDecompiledFunction().getC());
                else w.println("DECOMPILE_ERROR " + result.getErrorMessage());
                w.flush();
            }
            w.println("VISITED_FUNCTIONS " + visited.size());
            w.println("QUEUED_FUNCTIONS_AT_LIMIT " + queue.size());
            w.println("COMPUTED_FLOW_COUNT " + unresolved);
        } finally { decompiler.dispose(); }
        println("Static reachability written: " + out);
    }
}
