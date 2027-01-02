<#
.SYNOPSIS
    Writes the server address into a deployed admin portal, without building it again.
.EXAMPLE
    .\Set-PortalApiAddress.ps1 -SiteRoot D:\Sites\QuickCart.Portal -ApiBaseUrl https://api.example.com/api
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SiteRoot,

    # A full http or https address, or a path on the portal's own site such as /api.
    [Parameter(Mandatory = $true)]
    [string]$ApiBaseUrl
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath (Join-Path $SiteRoot 'index.html'))) {
    throw "No portal found in '$SiteRoot' (index.html is missing)."
}

$address = $ApiBaseUrl.Trim().TrimEnd('/')
if ($address -notmatch '^(https?://[A-Za-z0-9.\-\[\]:]+(/[A-Za-z0-9._~\-/]*)?|/(?!/)[A-Za-z0-9._~\-/]*)$') {
    throw "'$ApiBaseUrl' is not usable. Give an http or https address, or a path starting with one /."
}

if ($address -match '^http://(?!(localhost|127\.0\.0\.1)([:/]|$))') {
    Write-Warning 'Plain http: passwords would travel unprotected. Use https on a server.'
}

$content = @"
// Written by Set-PortalApiAddress.ps1. Nothing secret belongs here: every visitor can read it.
window.__API_BASE_URL__ = '$address';
"@

[System.IO.File]::WriteAllText((Join-Path $SiteRoot 'app-config.js'), $content)
Write-Output "The portal in $SiteRoot now uses $address"
