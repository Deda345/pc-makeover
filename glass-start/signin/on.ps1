$d='C:\Users\dex\glass-start'; $c='HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager'
# remember how the lock screen was
if(-not (Test-Path "$d\backup\lock-screen.json")){ $o=Get-ItemProperty $c; @{Rotating=$o.RotatingLockScreenEnabled;Overlay=$o.RotatingLockScreenOverlayEnabled} | ConvertTo-Json | Out-File "$d\backup\lock-screen.json" -Encoding utf8 }
Remove-Item "$d\signin\admin.log" -EA SilentlyContinue
try { Start-Process powershell -Verb RunAs -WindowStyle Hidden -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File $d\signin\admin-on.ps1 -User $env:USERDOMAIN\$env:USERNAME" -EA Stop } catch { "The admin question was not accepted, nothing changed"; exit 1 }
$r=Get-Content "$d\signin\admin.log" -EA SilentlyContinue; "admin part: $r"; if($r -ne 'OK'){ exit 1 }
$l="$([Environment]::GetFolderPath('Startup'))\Glass Start.lnk"; if(Test-Path $l){ Move-Item $l "$d\Glass Start.lnk" -Force }     # the task starts it now
Set-ItemProperty $c RotatingLockScreenEnabled 0; Set-ItemProperty $c RotatingLockScreenOverlayEnabled 0
& "$d\signin\lock-picture.ps1" "$d\signin\black.jpg"
& "$d\restart.ps1"; 'SIGN-IN DONE'
