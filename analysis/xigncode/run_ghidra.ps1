$ErrorActionPreference = 'Stop'
$taskRoot = Join-Path $PSScriptRoot 'runtime'
foreach ($part in 'home', 'projects', 'temp', 'settings', 'cache') {
    New-Item -ItemType Directory -Path (Join-Path $taskRoot $part) -Force | Out-Null
}
$vmArgs = @(
    '-Djava.system.class.loader=ghidra.GhidraClassLoader'
    "-Duser.home=$taskRoot\home"
    "-Djava.io.tmpdir=$taskRoot\temp"
    "-Dapplication.settingsdir=$taskRoot\settings"
    "-Dapplication.cachedir=$taskRoot\cache"
    '-Djava.awt.headless=true', '-Dfile.encoding=UTF-8'
    '--enable-native-access=ALL-UNNAMED', '--sun-misc-unsafe-memory-access=allow'
    '-Xshare:off', '-Xmx2G', '-XX:ParallelGCThreads=2', '-XX:CICompilerCount=2'
)
& 'C:\Program Files\Java\jdk-27.0.1.0.3\bin\java.exe' @vmArgs `
    -cp 'C:\ghidra_12.2_PUBLIC\Ghidra\Framework\Utility\lib\Utility.jar' `
    ghidra.Ghidra ghidra.app.util.headless.AnalyzeHeadless `
    "$taskRoot\projects" Xigncode_20261124 @args
exit $LASTEXITCODE
