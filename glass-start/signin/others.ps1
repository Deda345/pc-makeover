# Turns the welcome intro for other people on (Windows asks for permission). others.ps1 -Off undoes it. Run again after changing the intro.
param([switch]$Off)
$d='C:\Users\dex\glass-start'; Remove-Item "$d\signin\others.log" -EA SilentlyContinue; $x=''; if($Off){ $x=' -Off' }
try { Start-Process powershell -Verb RunAs -WindowStyle Hidden -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File $d\signin\others-admin.ps1$x" -EA Stop } catch { 'OTHERS: the permission question was not accepted'; exit 1 }
"OTHERS: $(Get-Content "$d\signin\others.log" -EA SilentlyContinue)"
