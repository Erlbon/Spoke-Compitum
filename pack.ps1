# Builds the files of a release into .\release: the zip, and SHA256SUMS with its checksum.
# Needs Spoke-Quadrum in the folder beside this one (docs/DEVELOPING.md).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$quadrum = "$PSScriptRoot\..\Spoke-Quadrum"
if (-not (Test-Path "$quadrum\src\Roda.TerminalCore")) { throw "Spoke-Quadrum is not in the folder beside this one: $quadrum" }
$version = "$(@(([xml](Get-Content Directory.Build.props)).Project.PropertyGroup)[0].Version)".Trim()
$name = "Spoke-Compitum-$version-win-x64"
if (Test-Path release) { Remove-Item release -Recurse -Force }
$dir = "$PSScriptRoot\release\$name"
dotnet publish src\Compitum\Compitum.csproj -c Release -r win-x64 --self-contained false -o $dir -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw 'Building Compitum failed.' }
Remove-Item "$dir\*.pdb"
Copy-Item README.md, LICENSE, THIRD-PARTY-NOTICES.md $dir
Copy-Item "$quadrum\src\Roda.TerminalCore\Upstream\THIRD-PARTY-NOTICES.txt" "$dir\THIRD-PARTY-NOTICES-terminal.txt"
Compress-Archive $dir "release\$name.zip"
Remove-Item $dir -Recurse

# The form sha256sum writes: hash, two spaces, name, and a plain line feed.
$sums = Get-ChildItem release -File | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)`n" }
[IO.File]::WriteAllText("$PSScriptRoot\release\SHA256SUMS", -join $sums)
Get-ChildItem release
