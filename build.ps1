$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $frameworkRoot 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Requires Windows with .NET Framework 4.8.' }
$outputRoot = Join-Path $projectRoot 'build'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$iconBuilder = Join-Path $outputRoot 'PrepareIcons.exe'
& $compiler /nologo /target:exe /reference:System.Drawing.dll ('/out:' + $iconBuilder) (Join-Path $projectRoot 'tools\PrepareIcons.cs')
if ($LASTEXITCODE -ne 0) { throw 'Icon converter compilation failed.' }
$iconRoot = Join-Path $outputRoot 'generated-icons'
& $iconBuilder (Join-Path $projectRoot 'assets\icons\qingjian-notebook-v2.png') (Join-Path $projectRoot 'assets\icons\qingjian-pin-v1.png') $iconRoot
if ($LASTEXITCODE -ne 0) { throw 'Icon conversion failed.' }
$references = @('System.dll','System.Core.dll','System.Net.Http.dll','System.Security.dll','System.Runtime.Serialization.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Xaml.dll','System.Windows.Forms.dll','System.Drawing.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll')
$compilerArgs = @('/nologo','/langversion:5','/target:winexe','/platform:anycpu','/optimize+','/utf8output',('/out:' + (Join-Path $outputRoot 'Qingjian-v0.22.1.exe')),('/win32manifest:' + (Join-Path $projectRoot 'app.manifest')),('/win32icon:' + (Join-Path $iconRoot 'qingjian.ico')))
$compilerArgs += '/resource:' + (Join-Path $iconRoot 'notebook.png') + ',Qingjian.Notebook.png'
$compilerArgs += '/resource:' + (Join-Path $iconRoot 'pin.png') + ',Qingjian.Pin.png'
$compilerArgs += '/resource:' + (Join-Path $iconRoot 'qingjian.ico') + ',Qingjian.App.ico'
foreach ($reference in $references) { $compilerArgs += '/reference:' + (Join-Path $frameworkRoot $reference) }
$compilerArgs += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
& $compiler @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'Qingjian.exe.config') -Destination (Join-Path $outputRoot 'Qingjian-v0.22.1.exe.config') -Force
Write-Output ('Built: ' + (Join-Path $outputRoot 'Qingjian-v0.22.1.exe'))
