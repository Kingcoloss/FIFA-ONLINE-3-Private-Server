// Mark only the next entry selected by the observed boot loader.
// @category Analysis
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;

public class PrepareHostStage extends GhidraScript {
    public void run() throws Exception {
        Address entry = toAddr("007e8e36");
        currentProgram.getMemory().getBlock(entry).setExecute(true);
        currentProgram.getSymbolTable().addExternalEntryPoint(entry);
        disassemble(entry);
        createFunction(entry, "host_stage1_entry");
    }
}
