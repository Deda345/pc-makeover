# Builds installer\out\GlassStart-Setup.exe. Needs the .NET 9 SDK and Inno Setup 6 (winget install JRSoftware.InnoSetup).
$ErrorActionPreference='Stop'; $here=$PSScriptRoot; Remove-Item "$here\publish" -Recurse -Force -EA SilentlyContinue
dotnet publish "$here\..\src" -c Release -r win-x64 --self-contained true -p:DebugType=none -o "$here\publish" --nologo -v q
if($LASTEXITCODE){ throw 'Build failed' }
$iscc="$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe","${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" | ? { Test-Path $_ } | select -First 1
if(-not $iscc){ throw 'Inno Setup 6 not found' }
& $iscc /Qp "$here\setup.iss"; if($LASTEXITCODE){ throw 'Setup failed' }
Get-Item "$here\out\GlassStart-Setup.exe" | select Name,Length
