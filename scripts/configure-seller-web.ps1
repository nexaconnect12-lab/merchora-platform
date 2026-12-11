param([switch]$Apply, [switch]$Enable)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path $PSScriptRoot -Parent
Set-Location $repoPath
$callback = 'http://127.0.0.1:3000/auth/callback'
$logout = 'http://127.0.0.1:3000/?signedout=1'
$envPath = Join-Path $repoPath 'apps/seller-web/.env.local'
$expectedIssuer = 'http://localhost:8080/realms/merchora'
$expectedApi = 'http://127.0.0.1:5000'
if (Test-Path (Join-Path $repoPath '.artifacts/development/https.json')) { $expectedIssuer='https://localhost:8443/realms/merchora'; $expectedApi='https://localhost:5443' }
git check-ignore --quiet $envPath
if ($LASTEXITCODE -ne 0) { throw 'Seller environment must be ignored by Git.' }
$local = @{}
foreach ($line in Get-Content infrastructure/.env) { if ($line -match '^([A-Z_]+)=(.*)$') { $local[$Matches[1]] = $Matches[2] } }
$token = $null
$phase = 'bootstrap authentication'
try {
 $token = Invoke-RestMethod 'http://localhost:8080/realms/master/protocol/openid-connect/token' -Method Post -Body @{ grant_type='password';client_id='admin-cli';username=$local['KEYCLOAK_ADMIN'];password=$local['KEYCLOAK_ADMIN_PASSWORD'] } -MaximumRedirection 0
 $headers = @{ Authorization='Bearer ' + $token.access_token }
 $base = 'http://localhost:8080/admin/realms/merchora/clients'
 $phase = 'client lookup'
 $clients = @(Invoke-RestMethod ($base+'?clientId=merchora-seller-web') -Headers $headers -MaximumRedirection 0)
 if ($clients.Count -ne 1 -or $clients[0].clientId -ne 'merchora-seller-web') { throw 'Unexpected client inventory.' }
 $client = Invoke-RestMethod ($base+'/'+$clients[0].id) -Headers $headers -MaximumRedirection 0
 $phase = 'client flow flags preflight'
 if ($client.publicClient -or $client.directAccessGrantsEnabled -or $client.implicitFlowEnabled -or $client.serviceAccountsEnabled -or -not $client.standardFlowEnabled -or $client.webOrigins.Count -gt 0) { throw 'Unexpected client security settings.' }
 $phase = 'callback preflight'
 if (@($client.redirectUris | Where-Object { $_ -ne $callback }).Count -gt 0) { throw 'Conflicting callback settings.' }
 $phase = 'PKCE preflight'
 if ($client.attributes.'pkce.code.challenge.method' -ne 'S256') { throw 'S256 is required.' }
 $phase = 'logout preflight'
 $logoutSetting = $client.attributes.'post.logout.redirect.uris'
 if ($logoutSetting -and $logoutSetting -ne $logout -and -not (-not $client.enabled -and $logoutSetting -eq '+')) { throw 'Conflicting logout settings.' }
 $phase = 'default scopes preflight'
 foreach ($scopeName in @('basic','profile','email','merchora-api-audience')) { if ($scopeName -notin $client.defaultClientScopes) { throw 'Required client scope is missing.' } }
 $private = @{}
 $phase = 'local settings preflight'
 if (Test-Path $envPath) { foreach ($line in Get-Content $envPath) { if ($line -match '^([A-Z_]+)=(.*)$') { $private[$Matches[1]]=$Matches[2] } } }
 if ($Apply -and $client.enabled -and (-not $private['SELLER_OIDC_CLIENT_SECRET'] -or -not $Enable)) { throw 'Refusing to disable or replace an active client without its existing local settings.' }
 Write-Output 'Seller web: exact loopback callback, confidential authentication, S256 and logout URI reviewed. Other clients remain unchanged.'
 if (-not $Apply) { Write-Output 'Preview only. Use -Apply, then -Apply -Enable after real-browser fixture validation.'; return }
 if (-not (Test-Path $envPath)) {
  $phase = 'ignored settings creation'
  $secret = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)).ToLowerInvariant()
  $key = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)).ToLowerInvariant()
  $content = "SELLER_WEB_ORIGIN=http://127.0.0.1:3000`nSELLER_API_ORIGIN=$expectedApi`nSELLER_OIDC_ISSUER=$expectedIssuer`nSELLER_OIDC_CLIENT_ID=merchora-seller-web`nSELLER_OIDC_CLIENT_SECRET=$secret`nSELLER_SESSION_KEY=$key`nSELLER_SESSION_DATABASE=../../.artifacts/seller-web/sessions.sqlite`n"
  [IO.File]::WriteAllText($envPath,$content)
  $private['SELLER_OIDC_CLIENT_SECRET']=$secret
 }
 $phase = 'exact local environment verification'
 $private = @{}
 foreach ($line in Get-Content $envPath) { if ($line -match '^([A-Z_]+)=(.*)$') { $private[$Matches[1]]=$Matches[2] } }
 foreach ($entry in @{ SELLER_WEB_ORIGIN='http://127.0.0.1:3000'; SELLER_API_ORIGIN=$expectedApi; SELLER_OIDC_ISSUER=$expectedIssuer; SELLER_OIDC_CLIENT_ID='merchora-seller-web' }.GetEnumerator()) {
  if ($private[$entry.Key] -ne $entry.Value) { throw 'Conflicting local environment.' }
 }
 if ($private['SELLER_SESSION_KEY'] -notmatch '^[a-fA-F0-9]{64}$' -or $private['SELLER_OIDC_CLIENT_SECRET'] -notmatch '^[a-fA-F0-9]{64}$' -or -not $private['SELLER_SESSION_DATABASE']) { throw 'Invalid private local settings.' }
 $client.redirectUris=@($callback)
 $client | Add-Member -NotePropertyName 'clientAuthenticatorType' -NotePropertyValue 'client-secret' -Force
 $client | Add-Member -NotePropertyName 'secret' -NotePropertyValue $private['SELLER_OIDC_CLIENT_SECRET'] -Force
 $client.attributes | Add-Member -NotePropertyName 'post.logout.redirect.uris' -NotePropertyValue $logout -Force
 $client.enabled=[bool]$Enable
 $phase = 'client update'
 $null = Invoke-RestMethod ($base+'/'+$client.id) -Method Put -Headers $headers -ContentType 'application/json' -Body ($client | ConvertTo-Json -Depth 40 -Compress) -MaximumRedirection 0
 $verified = Invoke-RestMethod ($base+'/'+$client.id) -Headers $headers -MaximumRedirection 0
 $phase = 'client verification'
 $verifiedSecret = Invoke-RestMethod ($base+'/'+$client.id+'/client-secret') -Headers $headers -MaximumRedirection 0
 if ($verified.enabled -ne [bool]$Enable -or $verified.redirectUris.Count -ne 1 -or $verified.redirectUris[0] -ne $callback -or $verifiedSecret.value -ne $private['SELLER_OIDC_CLIENT_SECRET']) { throw 'Client verification failed.' }
 Write-Output "Local seller web client configured. Enabled: $([bool]$Enable). Secrets remain in ignored settings."
} catch { throw "Local seller web configuration failed at $phase ($($_.Exception.GetType().Name)). No credentials are included in this error." }
finally {
 if ($token.refresh_token) { try { $null = Invoke-RestMethod 'http://localhost:8080/realms/master/protocol/openid-connect/logout' -Method Post -Body @{client_id='admin-cli';refresh_token=$token.refresh_token} -MaximumRedirection 0 } catch {} }
}
