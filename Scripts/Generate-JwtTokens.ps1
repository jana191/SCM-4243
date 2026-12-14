
$ErrorActionPreference = "Stop"

$projectDir = Join-Path $PSScriptRoot "..\RentalService"
$projectDir = (Resolve-Path $projectDir).Path

# Read public JWT configuration.
$configPath = Join-Path $projectDir "appsettings.json"
$config = Get-Content $configPath -Raw | ConvertFrom-Json

$issuer = $config.Jwt.Issuer
$audience = $config.Jwt.Audience

if (-not $issuer -or -not $audience) {
    throw "JWT Issuer or Audience is missing."
}

# Read the signing key from .NET User Secrets without displaying it.
$secretOutput = & dotnet user-secrets list --project $projectDir

if ($LASTEXITCODE -ne 0) {
    throw "Unable to read .NET User Secrets."
}

$keyLine = $secretOutput |
    Where-Object { $_ -match '^Jwt:Key\s*=' } |
    Select-Object -First 1

if (-not $keyLine -or $keyLine -notmatch '^Jwt:Key\s*=\s*(.+)$') {
    throw "JWT signing key was not found."
}

$keyBytes = [Convert]::FromBase64String($Matches[1].Trim())

if ($keyBytes.Length -lt 32) {
    throw "JWT signing key must contain at least 32 bytes."
}

function ConvertTo-Base64Url([byte[]]$Bytes) {
    return [Convert]::ToBase64String($Bytes).
        TrimEnd('=').
        Replace('+', '-').
        Replace('/', '_')
}

function New-JwtToken(
    [string]$Name,
    [string]$Role,
    [byte[]]$Key,
    [string]$Issuer,
    [string]$Audience
) {
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()

    $header = [ordered]@{
        alg = "HS256"
        typ = "JWT"
    }

    $payload = [ordered]@{
        iss = $Issuer
        aud = $Audience
        sub = $Name
        iat = $now
        nbf = $now
        exp = $now + 3600
    }

    $payload["http://schemas.microsoft.com/ws/2008/06/identity/claims/role"] = $Role
    $payload["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name"] = $Name

    $headerJson = ConvertTo-Json -InputObject $header -Compress
    $payloadJson = ConvertTo-Json -InputObject $payload -Compress -Depth 10

    $headerPart = ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes($headerJson))
    $payloadPart = ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes($payloadJson))

    $unsignedToken = "$headerPart.$payloadPart"

    $hmac = [System.Security.Cryptography.HMACSHA256]::new($Key)

    try {
        $signature = $hmac.ComputeHash(
            [Text.Encoding]::UTF8.GetBytes($unsignedToken)
        )
    }
    finally {
        $hmac.Dispose()
    }

    $signaturePart = ConvertTo-Base64Url $signature

    return "$unsignedToken.$signaturePart"
}

try {
    # Create two local tokens.
    $adminToken = New-JwtToken "demo-admin" "Admin" $keyBytes $issuer $audience
    $userToken = New-JwtToken "demo-user" "User" $keyBytes $issuer $audience

    # Save them outside Git.
    $tokenDir = Join-Path $projectDir ".local-tokens"
    New-Item -ItemType Directory -Force -Path $tokenDir | Out-Null

    [IO.File]::WriteAllText(
        (Join-Path $tokenDir "admin.jwt"),
        $adminToken,
        [Text.Encoding]::ASCII
    )

    [IO.File]::WriteAllText(
        (Join-Path $tokenDir "user.jwt"),
        $userToken,
        [Text.Encoding]::ASCII
    )

    Write-Host "Admin and User tokens generated successfully."
    Write-Host "Tokens saved in RentalService/.local-tokens/"
    Write-Host "Token lifetime: 60 minutes."
}
finally {
    [Array]::Clear($keyBytes, 0, $keyBytes.Length)
    $adminToken = $null
    $userToken = $null
    $keyBytes = $null
}
