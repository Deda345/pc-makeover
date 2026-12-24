# Pins the apps listed in taskbar-pins.xml, in that order. Replaces all current pins (backed up first).
$ErrorActionPreference = 'Stop'
$layout = "$env:LOCALAPPDATA\Microsoft\Windows\Shell\LayoutModification.xml"
if (Test-Path $layout) { 'A layout file already exists, nothing changed'; exit 1 }
$bk = "$PSScriptRoot\backup\pins-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory $bk -Force | Out-Null
$pins = "$env:APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
reg.exe export 'HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband' "$bk\taskband.reg" /y | Out-Null
if ($LASTEXITCODE) { 'Backup failed, nothing changed'; exit 1 }
Copy-Item -LiteralPath $pins -Destination "$bk\TaskBar" -Recurse
if (-not (Get-ChildItem "$bk\TaskBar" -Filter *.lnk)) { 'Backup failed, nothing changed'; exit 1 }
Remove-Item -Path "$pins\*.lnk"      # leftovers would make Windows name the new ones 'App (2)'

Add-Type -Path "$PSScriptRoot\desk.cs" -ReferencedAssemblies System.Core, Microsoft.CSharp
$want = New-Object 'Collections.Generic.Dictionary[string,int[]]'
[Desk]::List() -split "`n" | Select-Object -Skip 1 | Where-Object { $_ } | ForEach-Object { $a = $_ -split '\|'; $want[$a[0]] = [int[]]@([int]$a[1], [int]$a[2]) }
$open = @((New-Object -ComObject Shell.Application).Windows() | ForEach-Object { try { $_.Document.Folder.Self.Path } catch {} } | Where-Object { $_ })

Copy-Item "$PSScriptRoot\taskbar-pins.xml" $layout
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband' -Recurse -Force
Stop-Process -Name explorer -Force
Start-Sleep 3
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
$placed = $false
foreach ($n in 1..10) { Start-Sleep 1; try { [Desk]::Place($want); $placed = $true; break } catch {} }
if (-not $placed) { 'Could not restore icon positions' }
foreach ($f in $open) { Start-Process explorer.exe -ArgumentList "`"$f`"" }
Start-Sleep 5
Remove-Item $layout
Get-ChildItem -LiteralPath $pins -Filter *.lnk | ForEach-Object Name
"Backup: $bk"
'PINS DONE'
