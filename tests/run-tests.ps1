$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root

if (@(Get-Process -Name YuTie,ChatSim,UiDriver -ErrorAction SilentlyContinue).Count -gt 0) {
    throw 'Close YuTie, ChatSim and UiDriver before running the automated tests: the hotkeys are global.'
}

$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
if ($screen.Width -lt 1800 -or $screen.Height -lt 900) {
    throw "The UI scenarios need a display of at least 1800x900; current screen is $($screen.Width)x$($screen.Height)."
}

& cmd.exe /c build.cmd
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }

$testRoot = Join-Path $root '.testdata\test-run'
if (Test-Path -LiteralPath $testRoot) {
    $resolved = (Resolve-Path -LiteralPath $testRoot).Path
    if ($resolved -ne $testRoot) { throw "Refusing to remove unexpected test path: $resolved" }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
$bin = Join-Path $testRoot 'bin'
$shots = Join-Path $testRoot 'shots'
New-Item -ItemType Directory -Force -Path $bin, $shots | Out-Null
$env:YUTIE_CONFIG_DIR = Join-Path $testRoot 'config'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "csc.exe not found: $csc" }
$winForms = @('/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll')
$app = Join-Path $root 'dist\YuTie.exe'

& $csc /nologo /target:winexe /optimize+ /codepage:65001 @winForms ('/out:' + (Join-Path $bin 'ChatSim.exe')) (Join-Path $root 'tests\ChatSim.cs')
if ($LASTEXITCODE -ne 0) { throw 'ChatSim compilation failed.' }
& $csc /nologo /target:exe /optimize+ /codepage:65001 @winForms ('/out:' + (Join-Path $bin 'UiDriver.exe')) (Join-Path $root 'tests\UiDriver.cs')
if ($LASTEXITCODE -ne 0) { throw 'UiDriver compilation failed.' }
& $csc /nologo /target:exe /optimize+ /codepage:65001 /reference:System.Drawing.dll ('/out:' + (Join-Path $bin 'UiProbe.exe')) (Join-Path $root 'tests\UiProbe.cs')
if ($LASTEXITCODE -ne 0) { throw 'UiProbe compilation failed.' }
& $csc /nologo /target:exe /optimize+ /codepage:65001 /reference:System.dll /reference:System.Core.dll /reference:System.Runtime.Serialization.dll ('/reference:' + $app) ('/out:' + (Join-Path $bin 'CoreTests.exe')) (Join-Path $root 'tests\CoreTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'CoreTests compilation failed.' }
Copy-Item -LiteralPath $app -Destination (Join-Path $bin 'YuTie.exe') -Force

$contentFile = Join-Path $testRoot 'long-content.txt'
$builder = New-Object System.Text.StringBuilder
$prefix = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('TE9ORy1CRUdJTu+9nOi/meaYr+i2hei/h+S4gOS4h+Wtl+eahOW/q+aNt+efreivre+8jOeUqOS6jumqjOivgeWGheWuueS4jeaIquaWreOAgeS4jeS4ouWkseOAgg=='))
$lineTemplate = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('56ysezA6RDR96KGM77ya6K+t6LS055+t6K+t77ya5qyi6L+O5L2/55So44CB5oSf6LCi5pSv5oyB44CB56iN562J54mH5Yi744CB5ZCI5L2c5oSJ5b+r77yB8J+ZgiBBQkMgYWJjIDEyMzQ1IOKAlOKAlCA='))
$suffix = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('772cTE9ORy1FTkQ='))
[void]$builder.Append($prefix)
[void]$builder.Append("`r`n")
for ($i = 1; $i -le 900; $i++) {
    [void]$builder.Append(($lineTemplate -f $i))
    [void]$builder.Append("`r`n")
}
[void]$builder.Append($suffix)
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText($contentFile, $builder.ToString(), $utf8)
Write-Host "Generated long phrase: $($builder.Length) characters"

$shared = @($app, (Join-Path $bin 'ChatSim.exe'), (Join-Path $bin 'UiDriver.exe'), (Join-Path $bin 'UiProbe.exe'), (Join-Path $bin 'CoreTests.exe'))
if (@($shared | Where-Object { -not (Test-Path -LiteralPath $_) }).Count -gt 0) { throw 'A test executable is missing.' }

Write-Host "`n=== Core storage, validation and multi-phrase tests ==="
& (Join-Path $bin 'CoreTests.exe') (Join-Path $testRoot 'many')
if ($LASTEXITCODE -ne 0) { throw 'CoreTests failed.' }
& (Join-Path $bin 'UiProbe.exe') $app (Join-Path $testRoot 'many') (Join-Path $shots 'main-many.png')
if ($LASTEXITCODE -ne 0) { throw 'Stress-data window probe failed.' }

Write-Host "`n=== Editor: long content, new hotkey, topmost toggle ==="
$uiData = Join-Path $testRoot 'ui-data'
& (Join-Path $bin 'UiDriver.exe') dialog $app $uiData $shots $contentFile
if ($LASTEXITCODE -ne 0) { throw 'Dialog scenario failed.' }

Write-Host "`n=== End-to-end: click-to-paste, copy, per-phrase hotkeys ==="
& (Join-Path $bin 'UiDriver.exe') paste $app (Join-Path $bin 'ChatSim.exe') $uiData (Join-Path $testRoot 'chat-state.txt') $shots $contentFile
if ($LASTEXITCODE -ne 0) { throw 'Paste scenario failed.' }

Write-Host "`n=== Manual phrase ordering (up/down buttons) ==="
& (Join-Path $bin 'UiDriver.exe') reorder $app (Join-Path $testRoot 'reorder-data') $shots
if ($LASTEXITCODE -ne 0) { throw 'Reorder scenario failed.' }

Write-Host "`n=== Settings, save location, tray minimize, close button ==="
& (Join-Path $bin 'UiDriver.exe') settings $app (Join-Path $testRoot 'settings-data') $shots
if ($LASTEXITCODE -ne 0) { throw 'Settings scenario failed.' }

Write-Host "`nALL AUTOMATED TESTS PASSED. Artifacts: $testRoot"
