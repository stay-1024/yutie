param(
    [switch]$SkipIcon
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw ".NET Framework 4.x compiler not found: $csc" }

$sourceDir = Join-Path $root 'src'
$buildDir = Join-Path $root 'build'
$distDir = Join-Path $root 'dist'
$assetsDir = Join-Path $root 'assets'
foreach ($dir in @($buildDir, $distDir, $assetsDir)) {
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
}

$sources = @(Get-ChildItem -LiteralPath $sourceDir -Recurse -Filter '*.cs' | Sort-Object FullName | ForEach-Object { $_.FullName })
if ($sources.Count -eq 0) { throw 'No source files were found.' }

$common = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/debug-', '/warn:4',
    '/codepage:65001', '/utf8output',
    '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll', '/reference:System.Runtime.Serialization.dll',
    ('/win32manifest:' + (Join-Path $root 'app.manifest'))
)
$iconPath = Join-Path $assetsDir 'YuTie.ico'
$bootstrap = Join-Path $buildDir 'YuTie.iconbuild.exe'
$final = Join-Path $distDir 'YuTie.exe'

if (-not $SkipIcon -or -not (Test-Path -LiteralPath $iconPath)) {
    Write-Host '1/3 Building the application icon...'
    & $csc @common ('/out:' + $bootstrap) $sources
    if ($LASTEXITCODE -ne 0) { throw "Icon bootstrap compilation failed (exit code $LASTEXITCODE)" }
    $process = Start-Process -FilePath $bootstrap -ArgumentList ('--export-icon="' + $iconPath + '"') -PassThru -Wait
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $iconPath)) { throw "Icon generation failed (exit code $($process.ExitCode))" }
}

Write-Host '2/3 Compiling YuTie...'
& $csc @common ('/win32icon:' + $iconPath) ('/out:' + $final) $sources
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit code $LASTEXITCODE)" }

Write-Host '3/3 Done'
Get-Item -LiteralPath $final | Select-Object FullName, Length, LastWriteTime
