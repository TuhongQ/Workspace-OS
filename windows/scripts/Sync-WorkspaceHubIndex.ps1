[CmdletBinding()]
param(
    [string]$Workspace = 'D:\Workspace',
    [string]$HubUrl = '',
    [string]$DeviceName = '',
    [string]$MemberId = '',
    [string]$Token = '',
    [string]$SaveLocal = '',
    [switch]$IncludeHash,
    [switch]$IncludeIndexes,
    [switch]$DryRun
)

. (Join-Path $PSScriptRoot 'WorkspaceOS.Common.ps1')

$Arguments = @('hub-push', '--workspace', $Workspace)
if ($HubUrl) { $Arguments += @('--hub-url', $HubUrl) }
if ($DeviceName) { $Arguments += @('--device-name', $DeviceName) }
if ($MemberId) { $Arguments += @('--member-id', $MemberId) }
if ($Token) { $Arguments += @('--token', $Token) }
if ($SaveLocal) { $Arguments += @('--save-local', $SaveLocal) }
if ($IncludeHash) { $Arguments += '--include-hash' }
if ($IncludeIndexes) { $Arguments += '--include-indexes' }
if ($DryRun) { $Arguments += '--dry-run' }

Invoke-WorkspaceOSPython -Arguments $Arguments
