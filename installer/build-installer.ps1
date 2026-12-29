param(
    [string]$Configuration = 'Release',
    [string]$CertThumbprint,
    [string]$TimestampUrl = 'http://timestamp.digicert.com',
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$binDir = Join-Path $root "src\SsmsExtPoc\bin\$Configuration"
$objDir = Join-Path $PSScriptRoot 'obj'

function Find-Tool([string]$name, [string[]]$candidates) {
    $found = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $found) { throw "找不到 $name。" }
    $found
}

function Invoke-Sign([string]$file) {
    if (-not $CertThumbprint) { return }
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $signtool = Get-ChildItem $kits -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.DirectoryName -like '*\x64' } | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $signtool) { throw '找不到 signtool.exe（需要 Windows SDK）。' }
    & $signtool.FullName sign /sha1 $CertThumbprint /fd sha256 /tr $TimestampUrl /td sha256 $file
    if ($LASTEXITCODE -ne 0) { throw "簽章失敗：$file" }
}

if (-not $SkipBuild) {
    & (Join-Path $root 'build.ps1') -Configuration $Configuration
}

$pkgdef = Join-Path $binDir 'SsmsExtPoc.pkgdef'
if (-not (Test-Path $pkgdef)) { throw "找不到建置輸出：$pkgdef" }

New-Item -ItemType Directory -Force $objDir | Out-Null
$template = Join-Path $objDir 'SsmsExtPoc.pkgdef'
[IO.File]::WriteAllText($template, [IO.File]::ReadAllText($pkgdef), (New-Object Text.UTF8Encoding $true))

Invoke-Sign (Join-Path $binDir 'SsmsExtPoc.dll')

$iscc = Find-Tool 'Inno Setup 6（ISCC.exe）' @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe")

& $iscc /Q "/DBinDir=$binDir" "/DPkgdefTemplate=$template" (Join-Path $PSScriptRoot 'SsmsExtPoc.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC 失敗（exit $LASTEXITCODE）" }

$setup = Get-ChildItem (Join-Path $PSScriptRoot 'Output') -Filter 'SsmsExtPoc-Setup-*.exe' |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
Invoke-Sign $setup.FullName

Write-Host "完成：$($setup.FullName)" -ForegroundColor Green
if (-not $CertThumbprint) { Write-Host '（未簽章；正式發布請加 -CertThumbprint）' -ForegroundColor Yellow }
