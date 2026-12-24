Remove-Item C:\Users\dex\glass-start\swap-pin.log -EA SilentlyContinue
python C:\Users\dex\glass-start\make-pin.py
if($LASTEXITCODE){ exit 1 }
$r = & C:\Users\dex\desktop-look\apply-pins.ps1 *>&1 | Out-String
$r; $r | Out-File C:\Users\dex\glass-start\swap-pin.log -Encoding utf8
