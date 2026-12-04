# Axis Building Generator - Launcher Script
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $scriptDir) { $scriptDir = (Get-Location).Path }

$appPath = Join-Path $scriptDir "dist\AxisBuildingGenerator\AxisBuildingGenerator.exe"

if (-not (Test-Path $appPath)) {
    $appPath = Join-Path $scriptDir "src\AxisBuildingGenerator\bin\Release\net9.0-windows\AxisBuildingGenerator.exe"
}

if (Test-Path $appPath) {
    Write-Host "Launching Axis Building Generator from $appPath..." -ForegroundColor Cyan
    $workDir = Split-Path -Parent $appPath
    try {
        Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $appPath; CurrentDirectory = $workDir } | Out-Null
    } catch {
        Start-Process -FilePath $appPath -WorkingDirectory $workDir
    }
} else {
    Write-Host "Application executable not found. Publishing release..." -ForegroundColor Yellow
    dotnet publish (Join-Path $scriptDir "src\AxisBuildingGenerator\AxisBuildingGenerator.csproj") -c Release -o (Join-Path $scriptDir "dist\AxisBuildingGenerator")
    $appPath = Join-Path $scriptDir "dist\AxisBuildingGenerator\AxisBuildingGenerator.exe"
    $workDir = Split-Path -Parent $appPath
    try {
        Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $appPath; CurrentDirectory = $workDir } | Out-Null
    } catch {
        Start-Process -FilePath $appPath -WorkingDirectory $workDir
    }
}
