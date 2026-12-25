# Turns hibernate on and shows it in the Windows power menus. Asks for admin rights by itself. Undo: powercfg /hibernate off
$log = Join-Path $PSScriptRoot 'hibernate.log'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
  try { Start-Process powershell -Verb RunAs -Wait -WindowStyle Hidden -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"" -ErrorAction Stop; Get-Content $log } catch { 'Not allowed, nothing was changed.' }
  return
}
$o = powercfg /hibernate on
$code = $LASTEXITCODE
$k = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FlyoutMenuSettings'
if (-not (Test-Path $k)) { New-Item $k -Force | Out-Null }
Set-ItemProperty $k ShowHibernateOption 1 -Type DWord
"HIBERNATE: code $code $o" | Set-Content $log
