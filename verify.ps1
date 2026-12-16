param([string]$TestDataDirectory, [string]$ArtifactDirectory)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1')
& (Join-Path $PSScriptRoot 'test.ps1') -DataDirectory $TestDataDirectory
$verificationRoot = if ([string]::IsNullOrWhiteSpace($ArtifactDirectory)) { Join-Path $PSScriptRoot ('build\verification-' + (Get-Date -Format 'yyyyMMdd-HHmmss')) } else { [System.IO.Path]::GetFullPath($ArtifactDirectory) }
New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
$appPath = Join-Path $PSScriptRoot 'build\Qingjian-v0.22.1.exe'
foreach ($mode in @('--render', '--verify-desktop')) {
    $resultPath = Join-Path $verificationRoot $mode.TrimStart('-')
    $argumentText = $mode + ' "' + $resultPath + '"'
    $process = Start-Process -FilePath $appPath -ArgumentList $argumentText -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0) {
        Get-Content -LiteralPath (Join-Path $resultPath 'verification-error.txt') -ErrorAction SilentlyContinue
        throw ('Verification failed: ' + $mode)
    }
    Get-ChildItem -LiteralPath $resultPath -Filter '*-success.txt' | ForEach-Object { Get-Content -LiteralPath $_.FullName }
}
Write-Output ('Verification artifacts: ' + $verificationRoot)
