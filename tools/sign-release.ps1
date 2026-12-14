param(
    [string]$Directory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'BuildV2'),
    [switch]$VerifyOnly,
    [string]$ReportPath,
    [string]$CertificateConfiguration = (Join-Path $PSScriptRoot 'signing-certificate.json')
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$config = Get-Content -LiteralPath $CertificateConfiguration -Raw | ConvertFrom-Json
$previousThumbprints = if ($config.PSObject.Properties['previousThumbprints']) { @($config.previousThumbprints) } else { @() }
$root = (Resolve-Path -LiteralPath $Directory).Path
if (!(Test-Path -LiteralPath (Join-Path $root 'desktop cc v4.exe')) -or !(Test-Path -LiteralPath (Join-Path $root 'desktop cc v4_Data') -PathType Container)) {
    throw 'Expected a MintDesktop Windows build with its matching desktop cc v4_Data directory.'
}
if (([datetime]$config.notAfterUtc).ToUniversalTime() -le [datetime]::UtcNow) {
    throw 'The configured signing certificate has expired. Renew the release certificate explicitly before publishing.'
}
if (!('MintSigningIntegrity' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'SigningIntegrity.cs') }
$certificate = $null
if (!$VerifyOnly) {
    $keyPath = $config.store + '\' + $config.thumbprint
    if (!(Test-Path -LiteralPath $keyPath)) {
        throw "Release signing key is not visible in this Windows user profile: $keyPath. Run signing as the user who created the certificate; do not publish an unsigned fallback."
    }
    $certificate = Get-Item -LiteralPath $keyPath
    if (!$certificate.HasPrivateKey -or $certificate.NotAfter.ToUniversalTime() -le [datetime]::UtcNow) { throw 'Signing key unavailable or certificate expired.' }
}
$signed = 0
$renewed = 0
$existing = 0
$vendor = 0
$rows = @(foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object Extension -in @('.exe', '.dll')) {
    $relative = [IO.Path]::GetRelativePath($root, $file.FullName)
    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if ($signature.Status -eq 'NotSigned') {
        if ($VerifyOnly) { throw "Unsigned release binary: $relative" }
        $signature = Set-AuthenticodeSignature -LiteralPath $file.FullName -Certificate $certificate -HashAlgorithm SHA256 -IncludeChain Signer
        $signed++
    } elseif ($signature.SignerCertificate -and $signature.SignerCertificate.Thumbprint -in $previousThumbprints) {
        if ($VerifyOnly) { throw "Previous release certificate must be renewed: $relative" }
        $previousStatus = '0x{0:X8}' -f [MintSigningIntegrity]::Verify($file.FullName)
        if ($previousStatus -notin @('0x00000000', '0x800B0109')) { throw "Previous signature integrity check failed: $relative ($previousStatus)" }
        $signature = Set-AuthenticodeSignature -LiteralPath $file.FullName -Certificate $certificate -HashAlgorithm SHA256 -IncludeChain Signer
        $renewed++
    } elseif ($signature.SignerCertificate -and $signature.SignerCertificate.Thumbprint -eq $config.thumbprint) {
        $existing++
    } elseif ($signature.Status -eq 'Valid') {
        $vendor++
        [pscustomobject]@{ File=$relative; Kind='Original vendor signature'; Status='Valid'; Sha256=(Get-FileHash -LiteralPath $file.FullName).Hash }
        continue
    } else { throw "Unexpected or invalid existing signature: $relative ($($signature.Status))" }
    if (!$signature.SignerCertificate -or $signature.SignerCertificate.Thumbprint -ne $config.thumbprint) { throw "Wrong release signer: $relative" }
    $nativeStatus = '0x{0:X8}' -f [MintSigningIntegrity]::Verify($file.FullName)
    # The approved certificate is self-signed. Untrusted-root is expected;
    # invalid digest, expiration, revoked certificate, and all other failures stop release.
    if ($nativeStatus -notin @('0x00000000', '0x800B0109')) { throw "Release signature verification failed: $relative ($nativeStatus)" }
    [pscustomobject]@{ File=$relative; Kind='Approved self-signature'; Status=$nativeStatus; Sha256=(Get-FileHash -LiteralPath $file.FullName).Hash }
})
if (!$VerifyOnly) {
    [IO.File]::WriteAllBytes((Join-Path $root $config.publicCertificateFile), $certificate.Export([Security.Cryptography.X509Certificates.X509ContentType]::Cert))
}
$publicPath = Join-Path $root $config.publicCertificateFile
if (!(Test-Path -LiteralPath $publicPath)) { throw 'Release public certificate is missing.' }
$publicCertificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($publicPath)
if ($publicCertificate.Thumbprint -ne $config.thumbprint -or $publicCertificate.HasPrivateKey) { throw 'Unexpected public certificate contents.' }
$report = [ordered]@{
    Directory=$root; Thumbprint=$config.thumbprint; Subject=$config.subject
    NewlySigned=$signed; RenewedPreviousSignatures=$renewed; ExistingApprovedSignatures=$existing; OriginalVendorSignatures=$vendor
    VerifiedBinaries=$rows.Count; VerifyOnly=[bool]$VerifyOnly; PubliclyTrusted=$false
    CertificateExpiresUtc=$publicCertificate.NotAfter.ToUniversalTime().ToString('o')
    PrivateKeyExported=$false; Files=$rows
}
if ($ReportPath) {
    New-Item -ItemType Directory -Path (Split-Path -Parent ([IO.Path]::GetFullPath($ReportPath))) -Force | Out-Null
    $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $ReportPath -Encoding utf8
}
Write-Output "Mint signing verified: $($rows.Count) binaries; newly signed=$signed; renewed=$renewed; existing=$existing; vendor=$vendor; certificate=$($config.thumbprint)"
