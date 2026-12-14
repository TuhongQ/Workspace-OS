Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-WorkspaceOSPython {
    param([Parameter(Mandatory)][string[]]$Arguments)
    $BundledCli = Join-Path $PSScriptRoot '..\python\workspace_cli.py'
    $RepoCli = Join-Path $PSScriptRoot '..\..\macos\scripts\python\workspace_cli.py'
    $Cli = if (Test-Path -LiteralPath $BundledCli) { $BundledCli } elseif (Test-Path -LiteralPath $RepoCli) { $RepoCli } else { throw "找不到核心 CLI：$BundledCli" }

    $RootDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $BundledPython = Join-Path $RootDir 'runtime\python\python.exe'
    $UserPython = Join-Path $env:LOCALAPPDATA 'Programs\Python\Python311\python.exe'
    if (Test-Path -LiteralPath $BundledPython) {
        $PythonPath = $BundledPython
    } elseif (Test-Path -LiteralPath $UserPython) {
        $PythonPath = $UserPython
    } else {
        $Python = Get-Command python -ErrorAction SilentlyContinue
        if (-not $Python) { throw '需要 Python 3.11+，但未找到 python 命令。' }
        $PythonPath = $Python.Source
    }

    $env:PYTHONIOENCODING = 'utf-8'
    $env:PYTHONUTF8 = '1'
    & $PythonPath $Cli @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Workspace OS 失败，退出码 $LASTEXITCODE" }
}
