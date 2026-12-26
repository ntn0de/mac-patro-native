param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][switch]$DisposableWindows
)
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT' -or -not $DisposableWindows) { throw 'Run only on a disposable Windows VM/CI account.' }
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$app = Join-Path $env:LOCALAPPDATA 'Programs/Patro'
$data = Join-Path $env:LOCALAPPDATA 'Patro'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Patro.Windows_is1'
if ((Test-Path $app) -or (Test-Path $data) -or (Test-Path $uninstallKey) -or
    (Get-ItemProperty $run -Name Patro -ErrorAction SilentlyContinue)) {
    throw 'Account already contains Patro state; use a clean disposable account.'
}
function Invoke-Checked([string]$File, [string[]]$Arguments) {
    $process = Start-Process -FilePath $File -ArgumentList $Arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$File exited with $($process.ExitCode)" }
}
& (Join-Path $root 'packaging/build.ps1') -Version $Version
$setup = Join-Path $root "dist/Patro-$Version-win-x64/Patro-$Version-win-x64-Setup.exe"
$archive = [System.IO.Compression.ZipFile]::OpenRead((Join-Path $root "dist/Patro-$Version-win-x64/Patro-$Version-win-x64.zip"))
try {
    $entries = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    foreach ($required in @('Patro.exe', 'Patro.dll', 'Patro.runtimeconfig.json', 'README.txt', 'CalendarData/2082.json')) {
        if ($entries -notcontains $required) { throw "Portable ZIP is missing $required" }
    }
    foreach ($snapshot in Get-ChildItem (Join-Path $root '.calendar-data') -File -Filter '*.json') {
        if ($entries -notcontains ("CalendarData/" + $snapshot.Name)) { throw 'Portable ZIP is missing generated calendar metadata.' }
    }
    $sources = @($entries | Where-Object { $_ -match '(^|/)calendar-source\.txt$' })
    if ($sources.Count -ne 0) { throw 'Portable ZIP contains a loose calendar source.' }
    $stream = $archive.GetEntry('Patro.dll').Open()
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $assemblyHash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '')
    } finally { $stream.Dispose(); $sha.Dispose() }
} finally { $archive.Dispose() }
$flags = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-')
if (-not (Test-Path $run)) { New-Item $run | Out-Null }
$sentinel = 'PatroInstallerTest-' + [Guid]::NewGuid().ToString('N')
New-ItemProperty $run -Name $sentinel -Value 'unrelated-startup-value' -PropertyType String | Out-Null
Invoke-Checked $setup $flags
if (@(Get-ChildItem $app -Recurse -File -Filter 'calendar-source.txt').Count -ne 0) { throw 'Installed app contains a loose calendar source.' }
if (-not (Test-Path "$app/Patro.dll") -or (Get-FileHash "$app/Patro.dll").Hash -ne $assemblyHash) { throw 'Installed assembly differs from validated portable package.' }
if (-not (Test-Path "$app/Patro.exe") -or -not (Test-Path $uninstallKey)) { throw 'Install/registration missing.' }
if (-not (Test-Path (Join-Path ([Environment]::GetFolderPath('Programs')) 'Patro.lnk'))) { throw 'Start Menu shortcut missing.' }
# Exercise the installed native process, quiet sign-in mode and graceful installer-safe quit.
$running = Start-Process "$app/Patro.exe" -ArgumentList '--background' -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    $ready = $false
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($running.HasExited) { throw 'Installed Patro exited during startup.' }
        try {
            $signal = [System.Threading.EventWaitHandle]::OpenExisting('Local\Patro.Windows.Quit')
            $signal.Dispose()
            $ready = $true
            break
        } catch [System.Threading.WaitHandleCannotBeOpenedException] {
            Start-Sleep -Milliseconds 100
        }
    }
    if (-not $ready) { throw 'Installed Patro did not finish starting.' }
    Invoke-Checked "$app/Patro.exe" @('--background')
    if ($running.HasExited) { throw 'Second launch replaced the existing instance.' }
    Invoke-Checked "$app/Patro.exe" @('--quit')
    if (-not $running.WaitForExit(20000) -or $running.ExitCode -ne 0) { throw 'Graceful app quit failed.' }
} finally {
    if (-not $running.HasExited) { throw 'Patro is still running; dispose this test VM before retrying.' }
    $running.Dispose()
}
New-Item $data -ItemType Directory -Force | Out-Null
Set-Content "$data/installer-test.txt" 'retain me'
# Reinstall exercises the stable upgrade identity without launching the UI.
Invoke-Checked $setup $flags
$portableCommand = '"C:\Portable\Patro.exe"'
New-ItemProperty $run -Name Patro -Value $portableCommand -PropertyType String -Force | Out-Null
Invoke-Checked "$app/unins000.exe" $flags
if ((Get-ItemPropertyValue $run -Name Patro) -cne $portableCommand) { throw 'Portable startup registration was changed.' }
if (-not (Test-Path "$data/installer-test.txt")) { throw 'User data was removed.' }
foreach ($suffix in @('', ' --background')) {
    Invoke-Checked $setup $flags
    Set-ItemProperty $run -Name Patro -Value ('"' + $app.Replace('/', '\') + '\Patro.exe"' + $suffix)
    Invoke-Checked "$app/unins000.exe" $flags
    if (Get-ItemProperty $run -Name Patro -ErrorAction SilentlyContinue) { throw 'Installed startup command was not removed.' }
    if ((Test-Path "$app/Patro.exe") -or (Test-Path $uninstallKey)) { throw 'Uninstall left the executable or registration.' }
    if (-not (Test-Path "$data/installer-test.txt")) { throw 'User data was removed.' }
}
if ((Get-ItemPropertyValue $run -Name $sentinel) -cne 'unrelated-startup-value') { throw 'Unrelated startup registration was changed.' }
Remove-ItemProperty $run -Name $sentinel
Write-Host 'PASS: compile, portable ZIP contents, install, installed-app startup/single-instance/quit, reinstall, uninstall, startup ownership and data retention. Visual UI tests remain manual.'
