# Back to normal: closes Glass Start, removes it from startup and gives folders back to File Explorer.
Start-Process 'C:\Users\dex\glass-start\build\GlassStart.exe' -ArgumentList '--quit'
if(Get-ScheduledTask -TaskName 'Glass Start sign-in' -EA SilentlyContinue){ & 'C:\Users\dex\glass-start\signin\off.ps1' }
Remove-Item "$([Environment]::GetFolderPath('Startup'))\Glass Start.lnk" -EA SilentlyContinue
& "$PSScriptRoot\old-explorer.ps1"
'Done'
