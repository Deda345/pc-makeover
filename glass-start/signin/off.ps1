# Undo: normal sign-in, normal lock screen, Glass Start back in the normal startup folder.
$d='C:\Users\dex\glass-start'; $c='HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager'
Start-Process powershell -Verb RunAs -WindowStyle Hidden -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File $d\signin\admin-off.ps1"
if(Test-Path "$d\Glass Start.lnk"){ Move-Item "$d\Glass Start.lnk" "$([Environment]::GetFolderPath('Startup'))\Glass Start.lnk" -Force }
& "$d\signin\lock-picture.ps1" 'C:\Windows\Web\Screen\img100.jpg'
if(Test-Path "$d\backup\lock-screen.json"){ $o=Get-Content "$d\backup\lock-screen.json" -Raw | ConvertFrom-Json; Set-ItemProperty $c RotatingLockScreenEnabled ([int]$o.Rotating); Set-ItemProperty $c RotatingLockScreenOverlayEnabled ([int]$o.Overlay) }
'SIGN-IN UNDONE'
