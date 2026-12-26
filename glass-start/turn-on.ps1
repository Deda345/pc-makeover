# Turns on Glass Start. turn-off.ps1 undoes it. Folders stay with the normal File Explorer.
$ErrorActionPreference='Stop'
$me='C:\Users\dex\glass-start'; $bk="$me\backup"; New-Item -ItemType Directory $bk -Force | Out-Null
$l="$([Environment]::GetFolderPath('Startup'))\Glass Start.lnk"; $s=(New-Object -ComObject WScript.Shell).CreateShortcut($l); $s.TargetPath="$me\build\GlassStart.exe"; $s.WorkingDirectory=$me; $s.Save()
if(Get-ScheduledTask -TaskName 'Glass Start sign-in' -EA SilentlyContinue){ Move-Item $l "$me\Glass Start.lnk" -Force; $l="$me\Glass Start.lnk" }     # the sign-in task starts it, twice would open the menu
explorer.exe $l; Start-Sleep 4
$r=@("startup: $(Test-Path $l)")
$r+=Get-Process GlassStart -EA SilentlyContinue | % { "$($_.Name) $($_.Id) $([int]($_.WorkingSet64/1MB))MB '$($_.MainWindowTitle)'" }
$r | Out-File "$me\turn-on.log" -Encoding utf8; $r
