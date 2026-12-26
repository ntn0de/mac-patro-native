param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('\A[0-9]+\.[0-9]+\.[0-9]+\z')]
    [string]$Version,
    [ValidateSet('win-x64')]
    [string]$Runtime = 'win-x64'
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Build the installer on Windows with .NET 8 SDK and Inno Setup 6 installed.' }
foreach ($part in $Version.Split('.')) {
    if ([long]$part -gt 65534) { throw 'Version components must be between 0 and 65534 for the .NET assembly version.' }
}
$compiler = $null
foreach ($base in @(${env:ProgramFiles(x86)}, $env:ProgramFiles)) {
    if ($base) {
        $candidate = Join-Path $base 'Inno Setup 6/ISCC.exe'
        if (Test-Path $candidate -PathType Leaf) { $compiler = $candidate; break }
    }
}
if (-not $compiler) { throw 'Install official Inno Setup 6 (https://jrsoftware.org/isdl.php) into Program Files, then rerun. Nothing was installed automatically.' }
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "dist/Patro-$Version-$Runtime"
$project = Join-Path $root 'src/Patro.Windows/Patro.Windows.csproj'
if (Test-Path $output) { throw "Output already exists: $output. Remove it explicitly before rebuilding." }
# Only the helper-generated authorized default may enter a distributable.
if (Test-Path (Join-Path $root 'src/Patro.Windows/calendar-source.txt')) {
    throw 'Remove the developer calendar-source.txt before packaging; only the generated default is authorized.'
}
Push-Location (Split-Path -Parent $root)
try {
    dotnet run --project WindowsPatro/tools/Patro.CalendarData -c Release -- --check
    if ($LASTEXITCODE -ne 0) { throw 'A validated current-year snapshot and generated default calendar source are required. Run the calendar-data helper with REMOTE_URL configured before packaging.' }
} finally { Pop-Location }
$payload = Join-Path $output 'payload'
New-Item $payload -ItemType Directory -Force | Out-Null

dotnet publish $project -c Release -r $Runtime --self-contained true "-p:Version=$Version" -o $payload
if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed. Remove the partial output explicitly before retrying.' }
Push-Location (Split-Path -Parent $root)
try {
    dotnet run --project WindowsPatro/tools/Patro.CalendarData -c Release -- --check-package $payload
    if ($LASTEXITCODE -ne 0) { throw 'Published embedded calendar source or current-year snapshot failed validation.' }
} finally { Pop-Location }
foreach ($file in @('Patro.exe', 'Patro.dll', 'Patro.runtimeconfig.json', 'CalendarData/2081.json', 'CalendarData/2082.json')) {
    if (-not (Test-Path (Join-Path $payload $file) -PathType Leaf)) { throw "Missing packaged file: $file" }
}
$snapshotYears = @(Get-ChildItem (Join-Path $root '.calendar-data') -File -Filter '*.json')
foreach ($snapshot in $snapshotYears) {
    $bundled = Join-Path $payload ("CalendarData/" + $snapshot.Name)
    if (-not (Test-Path $bundled) -or (Get-FileHash $snapshot.FullName).Hash -ne (Get-FileHash $bundled).Hash) { throw 'Current-year snapshot missing or changed in publish output.' }
}
foreach ($year in @('2081', '2082')) {
    $source = Join-Path (Split-Path -Parent $root) "MacPatroNative/Resources/$year.json"
    $bundled = Join-Path $payload "CalendarData/$year.json"
    if ((Get-FileHash $source).Hash -ne (Get-FileHash $bundled).Hash) { throw "Bundled resource differs from source: $year.json" }
}
$zip = Join-Path $output "Patro-$Version-$Runtime.zip"
Compress-Archive -Path (Join-Path $payload '*') -DestinationPath $zip
& $compiler "/DAppVersion=$Version" "/DPayloadDir=$payload" "/DOutputDir=$output" (Join-Path $PSScriptRoot 'Patro.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed. Remove the partial output explicitly before retrying.' }
$setup = Join-Path $output "Patro-$Version-$Runtime-Setup.exe"
if (-not (Test-Path $setup -PathType Leaf)) { throw 'Inno Setup did not produce the expected installer.' }
$bytes = (Get-ChildItem $payload -Recurse -File | Measure-Object -Property Length -Sum).Sum
Write-Host ("Payload: {0:N2} MiB" -f ($bytes / 1MB))
Write-Host ("Setup: {0:N2} MiB" -f ((Get-Item $setup).Length / 1MB))
Write-Host ("Portable ZIP: {0:N2} MiB" -f ((Get-Item $zip).Length / 1MB))
Get-FileHash $setup, $zip -Algorithm SHA256
Write-Host 'Unsigned development installer: no certificate available. No execution, signing, upload, tag or release performed.'
