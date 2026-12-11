$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32manifest:app.manifest /win32icon:app.ico /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll /out:..\QuickTranslate.exe Program.cs Core.cs Selection.cs
if($LASTEXITCODE -ne 0){throw 'Build failed'}
Copy-Item -LiteralPath QuickTranslate.exe.config -Destination ..
