$d="$env:APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
$b=(Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband').Favorites
$s=[Text.Encoding]::Unicode.GetString($b)+[Text.Encoding]::Unicode.GetString($b,1,$b.Length-1)
Get-ChildItem $d -Filter *.lnk | % { "{0,-28} used by taskbar: {1}  {2}" -f $_.Name, $s.Contains($_.Name), $_.Length }
