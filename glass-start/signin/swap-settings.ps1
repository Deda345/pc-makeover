$d='C:\Users\dex\glass-start'; if(Test-Path "$d\settings.next.json"){ Start-Process "$d\build\GlassStart.exe" -ArgumentList '--quit'; Start-Sleep 3; Move-Item "$d\settings.next.json" "$d\settings.json" -Force }
& "$d\restart.ps1"
