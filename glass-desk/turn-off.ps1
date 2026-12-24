# Back to normal Windows: closes Glass Desk, removes it from startup, and brings back the taskbar and the normal popups.
$d=$PSScriptRoot; $exe="$d\build\GlassDesk.exe"; Remove-Item "$([Environment]::GetFolderPath('Startup'))\Glass Desk.lnk" -EA SilentlyContinue
if(Test-Path $exe){
  Start-Process $exe '--quit' -Wait; for($i=0;$i -lt 20 -and (Get-Process GlassDesk -EA SilentlyContinue);$i++){ Start-Sleep -Milliseconds 300 }
  Get-Process GlassDesk -EA SilentlyContinue | Stop-Process -Force     # only if it hangs
  Start-Process $exe '--repair' -Wait }
'GLASS DESK IS OFF'
