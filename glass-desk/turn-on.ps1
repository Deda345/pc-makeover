# Turns on Glass Desk (dock, Alt+Tab, notifications, quick settings) and starts it with Windows. turn-off.ps1 undoes everything.
# Without one piece: turn-on.ps1 -Off Dock        (Dock, Switcher, Toasts, Quick; several with commas). It is remembered.
param([string[]]$Off)
$ErrorActionPreference='Stop'; $d=$PSScriptRoot; $exe="$d\build\GlassDesk.exe"
if(Test-Path $exe){ Start-Process $exe '--quit' -Wait; for($i=0;$i -lt 20 -and (Get-Process GlassDesk -EA SilentlyContinue);$i++){ Start-Sleep -Milliseconds 300 } }
if(Test-Path "$d\out\All\GlassDesk.exe"){ New-Item -ItemType Directory "$d\build" -Force | Out-Null; Copy-Item "$d\out\All\*" "$d\build" -Recurse -Force }
if($PSBoundParameters.ContainsKey('Off')){
  $f="$d\settings.json"; if(Test-Path $f){ $j=[IO.File]::ReadAllText($f) | ConvertFrom-Json } else { $j=New-Object PSObject }
  $j | Add-Member -NotePropertyName Off -NotePropertyValue @($Off | ? { $_ }) -Force; [IO.File]::WriteAllText($f,($j | ConvertTo-Json -Depth 8)) }
$l="$([Environment]::GetFolderPath('Startup'))\Glass Desk.lnk"; $s=(New-Object -ComObject WScript.Shell).CreateShortcut($l); $s.TargetPath=$exe; $s.WorkingDirectory="$d\build"; $s.Save()
explorer.exe $l; Start-Sleep 4; "running: $([bool](Get-Process GlassDesk -EA SilentlyContinue))"; Get-Content "$d\glass-desk.log" -Tail 3
