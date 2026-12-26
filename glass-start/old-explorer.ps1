# Gives folders, Win+E, the dock pin and the taskbar pin back to the normal Windows File Explorer. The Files app stays installed.
$log="$PSScriptRoot\old-explorer.log"
$r=@(& {
$ErrorActionPreference='Stop'
$c='HKCU:\Software\Classes'
foreach($k in "$c\Folder\shell\open","$c\Folder\shell\explore","$c\CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}"){
  if(Test-Path $k){ $cmd=Get-ChildItem $k -Recurse | ? PSChildName -eq 'command' | % { $_.GetValue('') }
    if("$cmd" -match 'Files\.App\.Launcher'){ Remove-Item $k -Recurse; "removed $k" } else { "left alone $k" } } }
$menu="$env:APPDATA\Microsoft\Windows\Start Menu\Programs"; $real="$menu\File Explorer.lnk"; $mine="$menu\Glass Start\File Explorer.lnk"
$pin="$env:APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\File Explorer.lnk"
if(-not (Test-Path $real)){ throw 'Windows shortcut missing' }
if(Test-Path $pin){ Copy-Item $real $pin -Force; 'taskbar pin changed' }
$desk='C:\Users\dex\glass-desk'; $exe="$desk\build\GlassDesk.exe"; $f="$desk\settings.json"
$run=[bool](Get-Process GlassDesk -EA SilentlyContinue)
if($run){ Start-Process $exe '--quit' -Wait; for($i=0;$i -lt 20 -and (Get-Process GlassDesk -EA SilentlyContinue);$i++){ Start-Sleep -Milliseconds 300 } }
try {
  $t=[IO.File]::ReadAllText($f); $n=$t.Replace('Programs\\Glass Start\\File Explorer.lnk','Programs\\File Explorer.lnk').Replace('"Id": "Files_1y0xx7n9077q4!App"','"Id": "Microsoft.Windows.Explorer"').Replace('C:\\Users\\dex\\AppData\\Local\\Files\\Files.App.Launcher.exe','C:\\Windows\\explorer.exe')
  $null=$n | ConvertFrom-Json; if($n -ne $t){ [IO.File]::WriteAllText($f,$n); 'dock pin changed' }
} finally { if($run){ explorer.exe "$([Environment]::GetFolderPath('Startup'))\Glass Desk.lnk"; Start-Sleep 4 } }
if(Test-Path $mine){ Remove-Item $mine; 'extra shortcut removed' }
if(-not (Get-Process Files -EA SilentlyContinue | ? MainWindowTitle)){ Get-Process Files,Files.App.Server -EA SilentlyContinue | Stop-Process -Force }
"dock running: $([bool](Get-Process GlassDesk -EA SilentlyContinue))"
} 2>&1 | % { "$_" })
$r; $r | Out-File $log -Encoding utf8
