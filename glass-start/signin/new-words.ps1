$d='C:\Users\dex\glass-start'
Start-Process "$d\build\GlassStart.exe" -ArgumentList '--quit'; Start-Sleep 3
$t=[IO.File]::ReadAllText("$d\settings.json").Replace('This is...|Customization','Welcome,|Dexter'); [IO.File]::WriteAllText("$d\settings.json",$t)
Copy-Item "$d\voice\intro-dexter.wav" "$d\intro.wav" -Force
& "$d\restart.ps1"; Start-Sleep 4; & "$d\signin\others.ps1"; 'WORDS DONE'
