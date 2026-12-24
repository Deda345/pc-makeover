param([string]$Photo='TadamiLineTrain')
Get-Process Rainmeter -EA SilentlyContinue | Stop-Process -Force; Start-Sleep 1
$skins=[Environment]::GetFolderPath('MyDocuments')+'\Rainmeter\Skins'; Copy-Item "$PSScriptRoot\DexClock\DexClock.ini" "$skins\DexClock\DexClock.ini" -Force
"[Rainmeter]`r`nSkinPath=$skins\`r`n[DexClock]`r`nActive=1`r`nWindowX=62`r`nWindowY=0`r`nAnchorX=0`r`nAnchorY=0`r`nAlwaysOnTop=-2`r`nDraggable=0`r`nClickThrough=1`r`nSnapEdges=0`r`nKeepOnScreen=0`r`nSavePosition=1`r`n" | Set-Content "$env:APPDATA\Rainmeter\Rainmeter.ini" -Encoding Unicode
Add-Type -Path "$PSScriptRoot\desk.cs" -ReferencedAssemblies System.Core,Microsoft.CSharp
[Desk]::SetAt(0,"C:\Users\dex\desktop-look\ready\scenery\left\$Photo.jpg")
Start-Process 'C:\Program Files\Rainmeter\Rainmeter.exe'; 'CLOCK SET'
