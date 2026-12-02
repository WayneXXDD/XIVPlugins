[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$upstreamBase = '0abfda428fe6506b708b73f924315c474072c56a'
$version = '1.0.1.8'
$root = (Get-Location).Path
$unchanged = @('PortaitFixer/Plugin.cs', 'PortaitFixer/Configuration.cs', 'PortaitFixer/PluginUI.cs', 'Shared/Attributes.cs', 'Shared/Classes.cs', 'Shared/PluginCommandManager.cs')
git diff --exit-code $upstreamBase -- @unchanged | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Upstream behavior or configuration changed unexpectedly.' }
$source = Get-Content -LiteralPath 'PortaitFixer/Plugin.cs' -Raw
if ($source -notmatch 'delegate int RaptureGearsetDelegate\(RaptureGearsetModule\* gearsetModule, int gearsetIndex\)' -or
    $source -notmatch 'int result = onUpdateGearsetHook\.Original\(gearsetModule, gearsetIndex\)' -or
    $source -notmatch 'return result;' -or
    $source -notmatch '\[Command\("/pfixsave"\)\]' -or $source -notmatch '\[Command\("/pfixconfig"\)\]') {
    throw 'Upstream hook or command contract is missing.'
}
$sdkDir = Join-Path $env:RUNNER_TEMP 'portrait-dalamud-api15'
$sdkZip = Join-Path $env:RUNNER_TEMP 'portrait-dalamud.zip'
Invoke-WebRequest 'https://goatcorp.github.io/dalamud-distrib/latest.zip' -OutFile $sdkZip
Expand-Archive -LiteralPath $sdkZip -DestinationPath $sdkDir
if ([Reflection.AssemblyName]::GetAssemblyName((Join-Path $sdkDir 'Dalamud.dll')).Version.Major -ne 15) { throw 'Expected Dalamud API 15.' }
$buildDir = Join-Path $env:RUNNER_TEMP 'portrait-build'
dotnet build PortaitFixer/PortraitFixer.csproj -c Release "-p:DalamudDir=$sdkDir" -o $buildDir
if ($LASTEXITCODE -ne 0) { throw 'PortraitFixer compilation failed.' }
$dll = Join-Path $buildDir 'PortraitFixer.dll'
dotnet run --project .github/scripts/Verify-PortraitFixer.csproj --configuration Release -- $dll
if ($LASTEXITCODE -ne 0) { throw 'Binary compatibility verification failed.' }

$sourceSha = (git rev-parse HEAD).Trim()
$manifest = Get-Content -LiteralPath 'PortaitFixer/PortraitFixer.json' -Raw | ConvertFrom-Json -AsHashtable
foreach ($key in @('CategoryTags','TestingAssemblyVersion','TestingDalamudApiLevel','DownloadLinkTesting')) { $manifest.Remove($key) }
$download = "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/plugin-repo/plugins/PortraitFixer/latest.zip"
$manifest.InternalName = 'PortraitFixer'
$manifest.AssemblyVersion = $version
$manifest.DalamudApiLevel = 15
$manifest.IsTestingExclusive = $false
$manifest.DownloadLinkInstall = $download
$manifest.DownloadLinkUpdate = $download
$manifest.LastUpdate = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$manifest.Changelog = 'Rebuilt the upstream gearset hook fix for Dalamud API 15. Existing settings and commands are retained.'
$utf8 = [Text.UTF8Encoding]::new($false)
$stage = Join-Path $env:RUNNER_TEMP 'portrait-package'
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Path $stage,$artifacts -Force | Out-Null
Copy-Item -LiteralPath $dll -Destination (Join-Path $stage 'PortraitFixer.dll')
[IO.File]::WriteAllText((Join-Path $stage 'PortraitFixer.json'), (ConvertTo-Json $manifest -Depth 20) + [char]10, $utf8)
$notice = @'
Portrait Fixer
Original plugin and hook correction: Aida Enna
Original source: https://github.com/Aida-Enna/XIVPlugins
This build retains the original plugin identity, configuration and commands.
The missing shared helpers are supplied only for the functions this plugin uses.
Game runtime behavior has not been verified by an automated build.
'@
[IO.File]::WriteAllText((Join-Path $stage 'NOTICE.txt'), $notice, $utf8)
$zip = Join-Path $artifacts 'latest.zip'
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $actual = @($archive.Entries.FullName | Sort-Object)
    if (($actual -join ',') -cne 'NOTICE.txt,PortraitFixer.dll,PortraitFixer.json') { throw 'Unexpected package contents.' }
    foreach ($entry in $archive.Entries) {
        $stream = $entry.Open()
        $memory = [IO.MemoryStream]::new()
        try { $stream.CopyTo($memory); $bytes = $memory.ToArray() } finally { $stream.Dispose(); $memory.Dispose() }
        foreach ($encoding in @([Text.Encoding]::UTF8, [Text.Encoding]::Unicode)) {
            $text = $encoding.GetString($bytes)
            if ($text -match '(?i)@gmail\.com|[A-Z]:\\Users\\|/home/runner/work/') { throw 'Private contact or local path found in package.' }
        }
    }
} finally { $archive.Dispose() }
[IO.File]::WriteAllText((Join-Path $artifacts 'build-manifest.json'), (ConvertTo-Json -InputObject @($manifest) -Depth 20) + [char]10, $utf8)
$report = [ordered]@{
    Plugin = 'PortraitFixer'
    Version = $version
    DalamudApiLevel = 15
    SourceCommit = $sourceSha
    UpstreamBase = $upstreamBase
    DllSha256 = (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash.ToLowerInvariant()
    ZipSha256 = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    SdkSha256 = (Get-FileHash -LiteralPath $sdkZip -Algorithm SHA256).Hash.ToLowerInvariant()
    ConfigurationSourceUnchanged = $true
    CommandsUnchanged = $true
    HookSignatureVerified = $true
    BinaryPrivacyCheckPassed = $true
    InGameTested = $false
}
[IO.File]::WriteAllText((Join-Path $artifacts 'validation-report.json'), (ConvertTo-Json $report -Depth 20) + [char]10, $utf8)
Write-Output 'PortraitFixer package and verification report are ready.'
