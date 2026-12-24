# Needs admin. Gives every other person on this PC the welcome intro with their own name. -Off undoes it.
# It runs from Program Files because other people cannot open Dex's folder, and must not be able to change what it runs.
param([switch]$Off)
$ErrorActionPreference='Stop'; $d='C:\Users\dex\glass-start'; $log="$d\signin\others.log"; $to='C:\Program Files\Glass Start'; $n='Glass Start for others'
try {
  if($Off){ Unregister-ScheduledTask -TaskName $n -Confirm:$false -EA SilentlyContinue; if(Test-Path $to){ Remove-Item $to -Recurse -Force }; 'OFF' | Out-File $log -Encoding utf8; exit }
  New-Item -ItemType Directory "$to\fonts" -Force | Out-Null
  Copy-Item "$d\build\*" $to -Recurse -Force; Copy-Item "$d\fonts\*" "$to\fonts" -Force; Copy-Item "$d\intro-other.wav","$d\bye-other.wav" $to -Force
  $a=New-ScheduledTaskAction -Execute "$to\GlassStart.exe" -Argument '--hello --skip dex' -WorkingDirectory $to
  $p=New-ScheduledTaskPrincipal -GroupId 'S-1-5-32-545' -RunLevel Limited     # whoever signs in, without extra rights
  $s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -Priority 4 -MultipleInstances Parallel
  Register-ScheduledTask -TaskName $n -Action $a -Trigger (New-ScheduledTaskTrigger -AtLogOn) -Principal $p -Settings $s -Force | Out-Null
  'OK' | Out-File $log -Encoding utf8
} catch { "FAILED $_" | Out-File $log -Encoding utf8 }
