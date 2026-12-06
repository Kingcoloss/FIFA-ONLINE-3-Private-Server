// Overlay decoded data in a separate Ghidra analysis copy, not the source file.
// @category Analysis
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.mem.Memory;
import ghidra.program.model.mem.MemoryBlock;
import java.nio.file.Files;
import java.nio.file.Path;

public class OverlayHostStage extends GhidraScript {
    public void run() throws Exception {
        byte[] stage = Files.readAllBytes(Path.of(getScriptArgs()[0]));
        if (stage.length != 0x3e8000) throw new IllegalArgumentException("Unexpected stage length");
        Memory memory = currentProgram.getMemory();
        Address start = toAddr("007a3000");
        MemoryBlock block = memory.getBlock(start);
        if (!block.isInitialized()) memory.convertToInitialized(block, (byte) 0);
        memory.setBytes(start, stage);
        memory.getBlock(start).setExecute(true);
        Address entry = toAddr("007e8e36");
        currentProgram.getSymbolTable().addExternalEntryPoint(entry);
        disassemble(entry);
        createFunction(entry, "offline_stage1_entry");
        println("Applied decoded bytes in Ghidra memory only; source bytes unchanged");
    }
}
