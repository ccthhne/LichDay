param([switch]$SignRelease)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$version=([xml](Get-Content app/LichDay.csproj -Raw)).Project.PropertyGroup.Version
$dir="dist/$version"
$name="LichDay-$version-Portable"
$out="$dir/$name"
dotnet publish app -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:DebugType=None -o $out
if ($LASTEXITCODE) {exit $LASTEXITCODE}
# Explicit allowlist: never distribute Data, settings, test releases or backups.
$files=@("$out/LichDay.exe","$out/LICENSE-Remix.txt")
Compress-Archive -LiteralPath $files -DestinationPath "$dir/$name.zip" -Force
if($SignRelease){ & "$PSScriptRoot/sign.ps1" "$out/LichDay.exe" "$dir/release.json" }
