param([Parameter(Mandatory)][string]$Exe,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$version=([version](Get-Item $Exe).VersionInfo.FileVersion).ToString(3)
$hash=(Get-FileHash $Exe -Algorithm SHA256).Hash
$key=[Security.Cryptography.CngKey]::Open('LichDay.Release.2026')
$signer=[Security.Cryptography.ECDsaCng]::new($key)
try {
    $message=[Text.Encoding]::UTF8.GetBytes("LichDay-win-x64`n$version`n$hash")
    $sig=$signer.SignData($message,[Security.Cryptography.HashAlgorithmName]::SHA256)
    @{Version=$version;Sha256=$hash;Signature=[Convert]::ToBase64String($sig)} | ConvertTo-Json | Set-Content $Output -Encoding utf8
} finally {$signer.Dispose();$key.Dispose()}
