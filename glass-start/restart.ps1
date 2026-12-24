Start-Process 'C:\Users\dex\glass-start\build\GlassStart.exe' -ArgumentList '--quit'; Start-Sleep 3
if (Test-Path C:\Users\dex\glass-start\build2\GlassStart.exe) { Copy-Item C:\Users\dex\glass-start\build2\* C:\Users\dex\glass-start\build -Recurse -Force; Remove-Item C:\Users\dex\glass-start\build2 -Recurse -Force }
$l='C:\Users\dex\glass-start\Glass Start.lnk'; if(-not (Test-Path $l)){ $l="$([Environment]::GetFolderPath('Startup'))\Glass Start.lnk" }
explorer.exe $l
