# Unpins everything from the taskbar. Old pins are saved in backup\pins-<time> first.
$ErrorActionPreference = 'Stop'
$bk = "$PSScriptRoot\backup\pins-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory $bk -Force | Out-Null
$pins = "$env:APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
reg.exe export 'HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband' "$bk\taskband.reg" /y | Out-Null
if ($LASTEXITCODE) { 'Backup failed, nothing changed'; exit 1 }
Copy-Item -LiteralPath $pins -Destination "$bk\TaskBar" -Recurse
$src = @(Get-ChildItem -LiteralPath $pins -Filter *.lnk -File)
$copied = @(Get-ChildItem -LiteralPath "$bk\TaskBar" -Filter *.lnk -File)
if ($src.Count -ne $copied.Count) { 'Backup incomplete, nothing changed'; exit 1 }

# Remember icon positions and open folder windows
Add-Type -Path "$PSScriptRoot\desk.cs" -ReferencedAssemblies System.Core, Microsoft.CSharp
$want = New-Object 'Collections.Generic.Dictionary[string,int[]]'
[Desk]::List() -split "`n" | Select-Object -Skip 1 | Where-Object { $_ } | ForEach-Object { $a = $_ -split '\|'; $want[$a[0]] = [int[]]@([int]$a[1], [int]$a[2]) }
$open = @((New-Object -ComObject Shell.Application).Windows() | ForEach-Object { try { $_.Document.Folder.Self.Path } catch {} } | Where-Object { $_ })

# FF is an empty pin list. A missing value would make Windows put its default pins back.
$k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband'
New-ItemProperty $k 'Favorites' -Value ([byte[]](0xFF)) -PropertyType Binary -Force | Out-Null
Remove-ItemProperty $k 'FavoritesResolve' -ErrorAction SilentlyContinue
$src | Remove-Item -Force
Stop-Process -Name explorer -Force
Start-Sleep 4
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
$placed = $false
foreach ($n in 1..10) { Start-Sleep 2; try { [Desk]::Place($want); $placed = $true; break } catch {} }
if (-not $placed) { 'Could not restore icon positions' }
foreach ($f in $open) { Start-Process explorer.exe -ArgumentList "`"$f`"" }
"Backed up $($src.Count) pinned shortcuts to $bk"
"Folder windows reopened: $($open.Count)"
'UNPIN DONE'
