# Back to normal: closes Glass Start, removes it from startup and gives folders back to File Explorer.
Start-Process 'C:\Users\dex\glass-start\build\GlassStart.exe' -ArgumentList '--quit'
if(Get-ScheduledTask -TaskName 'Glass Start sign-in' -EA SilentlyContinue){ & 'C:\Users\dex\glass-start\signin\off.ps1' }
Remove-Item "$([Environment]::GetFolderPath('Startup'))\Glass Start.lnk" -EA SilentlyContinue
foreach($k in 'HKCU\Software\Classes\Folder\shell\open\command','HKCU\Software\Classes\Folder\shell\explore\command','HKCU\Software\Classes\CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}'){ reg delete $k /f 2>$null | Out-Null }
if(Test-Path 'C:\Users\dex\glass-start\backup\Folder-shell.reg'){ reg import 'C:\Users\dex\glass-start\backup\Folder-shell.reg' }
'Done'
