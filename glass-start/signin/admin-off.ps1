# Needs admin. Undoes admin-on.ps1. The Welcome setting did not exist before, so it is removed.
$log='C:\Users\dex\glass-start\signin\admin.log'
Unregister-ScheduledTask -TaskName 'Glass Start sign-in' -Confirm:$false -EA SilentlyContinue
Remove-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' -Name DelayedDesktopSwitchTimeout -EA SilentlyContinue
'OFF' | Out-File $log -Encoding utf8
