# Uploads Builds\UbuntuServerBuild to the EC2 server and restarts the netcode-server service.
# Run it through DeployServer.bat in the project root.
# The server address and key file come from Tools\deploy-config.json, which is not in git.
# Copy Tools\deploy-config.example.json to create it, or pass -Server and -KeyFile.
param(
    [string]$Server = "",
    [string]$KeyFile = "",
    # Package the build and test the connection, but upload and change nothing.
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$buildDir = Join-Path $root "Builds\UbuntuServerBuild"
$exeName = "NetcodeExperimenting.x86_64"
$archive = Join-Path $env:TEMP "netcode-server.tar.gz"
$remoteScript = Join-Path $env:TEMP "netcode-deploy-remote.sh"

function Stop-Deploy($message) {
    Write-Host ""
    Write-Host "DEPLOY FAILED: $message" -ForegroundColor Red
    exit 1
}

$configFile = Join-Path $PSScriptRoot "deploy-config.json"
if (Test-Path $configFile) {
    $config = Get-Content $configFile -Raw | ConvertFrom-Json
    if (-not $Server -and $config.server) { $Server = $config.server }
    if (-not $KeyFile -and $config.keyFile) { $KeyFile = $config.keyFile }
}
if (-not $Server) {
    Stop-Deploy "No server set. Copy Tools\deploy-config.example.json to Tools\deploy-config.json and fill in the server, or pass -Server user@host."
}
if (-not $KeyFile) { $KeyFile = "a key.pem" }

if (-not [IO.Path]::IsPathRooted($KeyFile)) { $KeyFile = Join-Path $root $KeyFile }
$sshOptions = @("-i", $KeyFile, "-o", "BatchMode=yes", "-o", "ConnectTimeout=15")

# 1. Check the build
$exe = Join-Path $buildDir $exeName
if (-not (Test-Path $KeyFile)) { Stop-Deploy "SSH key not found: $KeyFile" }
if (-not (Test-Path $exe) -or -not (Test-Path (Join-Path $buildDir "NetcodeExperimenting_Data"))) {
    Stop-Deploy "No server build in $buildDir. In Unity, choose Build > Ubuntu Server first."
}
$built = (Get-ChildItem $buildDir -Recurse -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1).LastWriteTime
Write-Host ("Server build from {0:yyyy-MM-dd HH:mm} ({1:N0} minutes ago)" -f $built, ((Get-Date) - $built).TotalMinutes)

# 2. Package it
Write-Host "Packaging..."
& "$env:SystemRoot\System32\tar.exe" -czf $archive --exclude "*DoNotShip*" -C $buildDir .
if ($LASTEXITCODE -ne 0) { Stop-Deploy "Could not package the build." }
Write-Host ("Package size: {0:N1} MB" -f ((Get-Item $archive).Length / 1MB))

# 3. Check the connection
Write-Host "Connecting to $Server..."
& ssh @sshOptions $Server "systemctl cat netcode-server >/dev/null && sudo -n true"
if ($LASTEXITCODE -ne 0) {
    Stop-Deploy "Cannot reach the server or its netcode-server service. If it timed out, check the instance is running and the security group allows SSH from your current IP."
}

if ($DryRun) {
    Remove-Item $archive
    Write-Host ""
    Write-Host "Dry run OK. Nothing was uploaded or changed." -ForegroundColor Green
    exit 0
}

# 4. Upload (the remote script needs Unix line endings)
$script = [IO.File]::ReadAllText((Join-Path $PSScriptRoot "deploy-remote.sh")) -replace "`r", ""
[IO.File]::WriteAllText($remoteScript, $script)

Write-Host "Uploading..."
& scp @sshOptions $archive "${Server}:netcode-server.tar.gz"
if ($LASTEXITCODE -ne 0) { Stop-Deploy "Upload failed. The running server was not touched." }
& scp @sshOptions $remoteScript "${Server}:netcode-deploy-remote.sh"
if ($LASTEXITCODE -ne 0) { Stop-Deploy "Upload failed. The running server was not touched." }

# 5. Install and restart
& ssh @sshOptions $Server "bash netcode-deploy-remote.sh"
if ($LASTEXITCODE -ne 0) { Stop-Deploy "The server did not accept the new build. See the messages above." }

Remove-Item $archive, $remoteScript
Write-Host ""
Write-Host "Deployed. The new build is running." -ForegroundColor Green
