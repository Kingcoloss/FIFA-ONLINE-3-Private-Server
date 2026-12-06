// Bounded CPU-only emulation to resolve the first computed dispatch.
// Synthetic registers/stack are recorded; this is not a live-process trace.
// @category Analysis
import ghidra.app.script.GhidraScript;
import ghidra.app.emulator.EmulatorHelper;
import ghidra.app.util.PseudoDisassembler;
import ghidra.pcode.memstate.MemoryFaultHandler;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Instruction;
import ghidra.pcode.emulate.BreakCallBack;
import ghidra.pcode.pcoderaw.PcodeOpRaw;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public class EmulateHostDispatch extends GhidraScript {
    public void run() throws Exception {
        boolean modelClock = getScriptArgs().length > 1 && getScriptArgs()[1].equals("model-clock");
        File out = new File(getScriptArgs()[0], modelClock ? "host-stage1-clock-model.txt" : "host-stage1-emulation.txt");
        try (PrintWriter w = new PrintWriter(out, StandardCharsets.UTF_8)) {
            w.println("CPU-only model; no operating-system API stubs or live process.");
            w.println("Single-thread model: LOCK/UNLOCK markers are no-ops; instruction memory/register effects remain emulated.");
            for (int scenario = 0; scenario < 2; scenario++) {
                EmulatorHelper emulator = new EmulatorHelper(currentProgram);
                try {
                    final int[] atomicMarkers = {0};
                    for (String marker : new String[] {"LOCK", "UNLOCK"}) {
                        emulator.registerCallOtherCallback(marker, new BreakCallBack() {
                            @Override
                            public boolean pcodeCallback(PcodeOpRaw op) {
                                atomicMarkers[0]++;
                                return true;
                            }
                        });
                    }
                    for (String flag : new String[] {"NT", "DF", "IF", "TF", "AF", "ID", "VIP", "VIF", "AC", "CF", "PF", "ZF", "SF", "OF"})
                        if (currentProgram.getRegister(flag) != null) emulator.writeRegister(flag, flag.equals("IF") ? 1 : 0);
                    long stack = 0x20000000L + scenario * 0x1000000L;
                    String[] registers = {"EAX", "EBX", "ECX", "EDX", "ESI", "EDI", "EBP"};
                    for (int n = 0; n < registers.length; n++)
                        emulator.writeRegister(registers[n], scenario == 0 ? 0 : 0x11111111L * (n + 1));
                    emulator.writeMemory(toAddr(stack - 0x8000), new byte[0x10000]);
                    emulator.writeMemoryValue(toAddr(stack), 4, scenario == 0 ? 0x0badf00dL : 0x0defacedL);
                    emulator.writeRegister(emulator.getStackPointerRegister(), stack);
                    emulator.writeRegister(emulator.getPCRegister(), 0x7e8e36);
                    long importMarker = 0x70001000L + scenario * 0x1000000L;
                    if (modelClock) {
                        // The actual PE loader resolves this IAT slot before entry.
                        // Represent the imported function by a stop marker, with no API result.
                        emulator.writeMemoryValue(toAddr("007a1048"), 4, importMarker);
                        w.println("IMPORT_BOUNDARY GetModuleHandleA iat=007a1048 marker=" + Long.toHexString(importMarker));
                    }
                    emulator.enableMemoryWriteTracking(true);
                    emulator.setMemoryFaultHandler(new MemoryFaultHandler() {
                        public boolean unknownAddress(Address address, boolean write) {
                            w.println("UNKNOWN_MEMORY " + address + " write=" + write);
                            return false;
                        }
                        public boolean uninitializedRead(Address address, int size, byte[] buffer, int bufferOffset) {
                            w.println("UNINITIALIZED_READ " + address + " size=" + size);
                            return false;
                        }
                    });
                    w.println("\nSCENARIO " + scenario + " stack=" + Long.toHexString(stack) + " initial_registers=" + (scenario == 0 ? "zero" : "distinct synthetic constants"));
                    Deque<Address> tail = new ArrayDeque<>();
                    PseudoDisassembler disassembler = new PseudoDisassembler(currentProgram);
                    Map<Address, Instruction> decoded = new HashMap<>();
                    int computedFlows = 0;
                    int clockReads = 0;
                    if (modelClock) w.println("CLOCK_MODEL base=" + (scenario == 0 ? "0x100000000" : "0x900000000") + " cycles_per_modeled_instruction=" + (scenario == 0 ? 1 : 100));
                    long started = System.nanoTime();
                    String reason = "instruction bound";
                    int steps = 0;
                    for (; steps < 3000000; steps++) {
                        monitor.checkCancelled();
                        Address pc = emulator.getExecutionAddress();
                        if (tail.size() == 24) tail.removeFirst();
                        tail.addLast(pc);
                        long offset = pc.getOffset();
                        if (modelClock && offset == importMarker) {
                            long esp = emulator.readRegister(emulator.getStackPointerRegister()).longValue() & 0xffffffffL;
                            byte[] stackWords = emulator.readMemory(toAddr(esp), 8);
                            long returnAddress = 0, argument = 0;
                            for (int n = 0; n < 4; n++) {
                                returnAddress |= (stackWords[n] & 255L) << (8 * n);
                                argument |= (stackWords[n + 4] & 255L) << (8 * n);
                            }
                            w.println("IMPORT_REACHED GetModuleHandleA return=" + Long.toHexString(returnAddress) + " lpModuleName=" + Long.toHexString(argument));
                            if (argument != 0 && currentProgram.getMemory().contains(toAddr(argument))) {
                                byte[] name = emulator.readMemory(toAddr(argument), 64);
                                int length = 0;
                                while (length < name.length && name[length] != 0) length++;
                                w.println("IMPORT_ARGUMENT_ASCII " + new String(name, 0, length, StandardCharsets.US_ASCII));
                            }
                            reason = "reached imported GetModuleHandleA; OS function not modeled or invoked";
                            break;
                        }
                        if (offset == 0x946949) {
                            long eax = emulator.readRegister("EAX").longValue() & 0xffffffffL;
                            byte[] bytes = emulator.readMemory(toAddr(eax), 4);
                            long destination = 0;
                            for (int n = 0; n < 4; n++) destination |= (bytes[n] & 255L) << (8 * n);
                            w.println("DISPATCH pc=" + pc + " eax=" + Long.toHexString(eax) + " destination=" + Long.toHexString(destination));
                            for (String r : registers) w.println("REGISTER " + r + "=" + emulator.readRegister(r).toString(16));
                            w.println("REGISTER ESP=" + emulator.readRegister(emulator.getStackPointerRegister()).toString(16));
                        }
                        if (offset < 0x400000 || offset >= 0xde3000 || !currentProgram.getMemory().contains(pc)) {
                            reason = "left modeled host memory: " + pc;
                            break;
                        }
                        Instruction instruction = decoded.get(pc);
                        if (instruction == null) instruction = getInstructionAt(pc);
                        if (instruction != null && !Arrays.equals(instruction.getBytes(), emulator.readMemory(pc, instruction.getLength())))
                            instruction = null;
                        if (instruction == null) {
                            try {
                                instruction = disassembler.disassemble(pc, emulator.readMemory(pc, 16));
                            } catch (Exception e) {
                                reason = "model disassembly stopped: " + pc + " " + e.getMessage();
                                break;
                            }
                        }
                        decoded.put(pc, instruction);
                        String assembly = instruction.toString().toUpperCase(Locale.ROOT);
                        if (modelClock && instruction.getMnemonicString().equals("RDTSC")) {
                            long clock = (scenario == 0 ? 0x100000000L : 0x900000000L) + (long) steps * (scenario == 0 ? 1 : 100);
                            emulator.writeRegister("EAX", clock & 0xffffffffL);
                            emulator.writeRegister("EDX", clock >>> 32);
                            emulator.getEmulator().setExecuteAddress(pc.add(instruction.getLength()).getOffset());
                            if (clockReads++ < 64) w.println("MODELED_RDTSC " + pc + " value=" + Long.toHexString(clock));
                            if (clockReads > 10000) {
                                reason = "clock-model bound";
                                break;
                            }
                            continue;
                        }
                        if (assembly.contains("FS:") || assembly.contains("GS:") ||
                            instruction.getMnemonicString().startsWith("INT") ||
                            Arrays.asList("SYSCALL", "SYSENTER", "CPUID", "RDTSC", "RDTSCP").contains(instruction.getMnemonicString())) {
                            reason = "operating-system/environment dependency: " + pc + " " + instruction;
                            break;
                        }
                        if (steps % 1000 == 0 && System.nanoTime() - started > 45000000000L) {
                            reason = "45 second model bound";
                            break;
                        }
                        if (!emulator.step(monitor)) {
                            reason = "emulator stopped: " + emulator.getLastError();
                            break;
                        }
                        if ((instruction.getFlowType().isCall() || instruction.getFlowType().isJump()) && instruction.getFlowType().isComputed()) {
                            computedFlows++;
                            if (computedFlows <= 128) w.println("MODELED_FLOW " + pc + " " + instruction + " -> " + emulator.getExecutionAddress());
                        }
                    }
                    w.println("STOP steps=" + steps + " reason=" + reason);
                    for (String r : registers) w.println("FINAL_REGISTER " + r + "=" + emulator.readRegister(r).toString(16));
                    w.println("FINAL_REGISTER ESP=" + emulator.readRegister(emulator.getStackPointerRegister()).toString(16));
                    w.println("ATOMIC_MARKERS " + atomicMarkers[0]);
                    w.println("COMPUTED_FLOWS " + computedFlows);
                    w.println("MODELED_CLOCK_READS " + clockReads);
                    w.println("TAIL " + tail);
                    w.flush();
                } finally { emulator.dispose(); }
            }
        }
        println("Emulation evidence written: " + out);
    }
}
