# Needs admin. Starts Glass Start the moment Dex signs in, and tells Windows not to hold the Welcome screen longer than needed.
param([string]$User)
$ErrorActionPreference='Stop'; $log='C:\Users\dex\glass-start\signin\admin.log'
try {
  $a=New-ScheduledTaskAction -Execute 'C:\Users\dex\glass-start\build\GlassStart.exe' -Argument '--signin' -WorkingDirectory 'C:\Users\dex\glass-start\build'
  $t=New-ScheduledTaskTrigger -AtLogOn -User $User
  $p=New-ScheduledTaskPrincipal -UserId $User -LogonType Interactive -RunLevel Limited
  $s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -Priority 4 -MultipleInstances IgnoreNew
  Register-ScheduledTask -TaskName 'Glass Start sign-in' -Action $a -Trigger $t -Principal $p -Settings $s -Force | Out-Null
  New-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' -Name DelayedDesktopSwitchTimeout -Value 1 -PropertyType DWord -Force | Out-Null
  'OK' | Out-File $log -Encoding utf8
} catch { "FAILED $_" | Out-File $log -Encoding utf8 }
