param([string]$PeerRoot)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$manifest=Get-Content -LiteralPath (Join-Path $root 'DWM.Shared\Integrations\source-manifest.json') -Raw | ConvertFrom-Json
foreach($entry in $manifest.Files.PSObject.Properties) {
    $file=Join-Path $root $entry.Name
    $actual=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes([IO.File]::ReadAllText($file).Replace("`r`n","`n"))))
    if($actual -ne $entry.Value) {throw "Integration source changed: $($entry.Name). Review and regenerate the source manifest before release."}
    if($PeerRoot) {
        $peer=Join-Path $PeerRoot $entry.Name
        if([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes([IO.File]::ReadAllText($peer).Replace("`r`n","`n")))) -ne $actual) {throw "Integration source differs from peer: $($entry.Name)"}
    }
}
Write-Output "Verified $(@($manifest.Files.PSObject.Properties).Count) integration source files against version $($manifest.Version)."
