# Turns on Glass Start and makes Files the default file manager. turn-off.ps1 undoes it.
$ErrorActionPreference='Stop'
$me='C:\Users\dex\glass-start'; $bk="$me\backup"; New-Item -ItemType Directory $bk -Force | Out-Null
$pkg=Get-AppxPackage Files; $set="$env:LOCALAPPDATA\Packages\$($pkg.PackageFamilyName)\LocalState\settings"
New-Item -ItemType Directory $set -Force | Out-Null
if(Test-Path "$set\user_settings.json"){ Copy-Item "$set\user_settings.json" $bk -Force; $j=Get-Content "$set\user_settings.json" -Raw | ConvertFrom-Json } else { $j=New-Object PSObject }
$want=[ordered]@{AppThemeMode='Dark';AppThemeBackgroundImageSource="$me\files-background.jpg";AppThemeBackgroundImageOpacity=1.0;AppThemeBackgroundColor='#33101A28';AppThemeAddressBarBackgroundColor='#26FFFFFF';AppThemeToolbarBackgroundColor='#1AFFFFFF';AppThemeSidebarBackgroundColor='#4D101A28';AppThemeFileAreaBackgroundColor='#1FFFFFFF';AppThemeInfoPaneBackgroundColor='#26101A28';ShowWslSection=$false;ShowFileTagsSection=$false;ShowRecentFilesWidget=$false}
foreach($k in $want.Keys){ $j | Add-Member -NotePropertyName $k -NotePropertyValue $want[$k] -Force }
[IO.File]::WriteAllText("$set\user_settings.json",($j|ConvertTo-Json -Depth 8))
$d="$env:LOCALAPPDATA\Files"; New-Item -ItemType Directory $d -Force | Out-Null
Copy-Item "$($pkg.InstallLocation)\Assets\FilesOpenDialog\*" $d -Recurse -Force
if(-not (Test-Path "$d\Files.App.Launcher.exe")){ throw 'Launcher missing, default not changed' }
foreach($k in 'Folder','Directory'){ if(Test-Path "HKCU:\Software\Classes\$k\shell"){ reg export "HKCU\Software\Classes\$k\shell" "$bk\$k-shell.reg" /y | Out-Null } }
cmd /c "reg import `"$d\SetFilesAsDefault.reg`" >nul 2>&1"; if($LASTEXITCODE){ throw "Default not changed" }
$l="$([Environment]::GetFolderPath('Startup'))\Glass Start.lnk"; $s=(New-Object -ComObject WScript.Shell).CreateShortcut($l); $s.TargetPath="$me\build\GlassStart.exe"; $s.WorkingDirectory=$me; $s.Save()
if(Get-ScheduledTask -TaskName 'Glass Start sign-in' -EA SilentlyContinue){ Move-Item $l "$me\Glass Start.lnk" -Force; $l="$me\Glass Start.lnk" }     # the sign-in task starts it, twice would open the menu
explorer.exe $l; Start-Sleep 4
Start-Process "$d\Files.App.Launcher.exe" -ArgumentList '"C:\Users\dex\Desktop"'; Start-Sleep 9
$r=@("default: "+(Get-ItemProperty 'HKCU:\Software\Classes\Folder\shell\open\command').'(default)', "startup: $(Test-Path $l)")
$r+=Get-Process GlassStart,Files -EA SilentlyContinue | % { "$($_.Name) $($_.Id) $([int]($_.WorkingSet64/1MB))MB '$($_.MainWindowTitle)'" }
$r | Out-File "$me\turn-on.log" -Encoding utf8; $r
