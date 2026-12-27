# Packages a release into dist\ (run after build.cmd; used by "build.cmd setup" and by the GitHub Actions workflow):
#   LoadoutManager.exe                   standalone exe
#   LoadoutManager-<ver>-portable.zip    exe + README + LICENSE in one folder
#   LoadoutManager-Setup-<ver>.exe       Inno Setup installer (skipped with -NoSetup)
#   manifest.json                       version and SHA256 of the downloads (read by the app's update check)
param([switch]$NoSetup, [string]$Iscc = "")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$repo = "blitzkneisser/dcs-loadout-manager"

$m = Select-String -Path "src\Version.cs" -Pattern 'const string Version = "([^"]+)"'
if (-not $m) { throw "Version not found in src\Version.cs" }
$ver = $m.Matches[0].Groups[1].Value
if (-not (Test-Path "LoadoutManager.exe")) { throw "LoadoutManager.exe missing, run build.cmd first" }
function Get-Sha256([string]$path) { (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant() }

$dist = Join-Path $root "dist"
if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
$stage = Join-Path $dist "stage\LoadoutManager"
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item "LoadoutManager.exe", "README.md", "LICENSE" $stage
Copy-Item "LoadoutManager.exe" $dist
$zip = Join-Path $dist "LoadoutManager-$ver-portable.zip"
Compress-Archive -Path $stage -DestinationPath $zip

$base = "https://github.com/$repo/releases/download/v$ver"
$manifest = [ordered]@{
    version = $ver
    tag     = "v$ver"
    exe     = [ordered]@{ url = "$base/LoadoutManager.exe"; sha256 = (Get-Sha256 "$dist\LoadoutManager.exe") }
    zip     = [ordered]@{ url = "$base/LoadoutManager-$ver-portable.zip"; sha256 = (Get-Sha256 $zip) }
}
if (-not $NoSetup) {
    if (-not $Iscc) {
        foreach ($p in @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe")) {
            if (Test-Path $p) { $Iscc = $p; break }
        }
    }
    if (-not $Iscc) { throw "Inno Setup 6 not found (winget install JRSoftware.InnoSetup), or use -NoSetup" }
    & $Iscc /Q "/DMyAppVersion=$ver" "/DStageDir=$stage" "installer\LoadoutManager.iss"
    if ($LASTEXITCODE -ne 0) { throw "ISCC failed" }
    $manifest.setup = [ordered]@{ url = "$base/LoadoutManager-Setup-$ver.exe"; sha256 = (Get-Sha256 "$dist\LoadoutManager-Setup-$ver.exe") }
}
[IO.File]::WriteAllText("$dist\manifest.json", ($manifest | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false))
Remove-Item -Recurse -Force (Join-Path $dist "stage")
Get-ChildItem $dist | ForEach-Object { "{0,-44} {1,10:N0} bytes" -f $_.Name, $_.Length }
