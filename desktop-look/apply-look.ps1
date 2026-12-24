# Taskbar cleanup + accent color matching the wallpapers. Backs up the old settings first.
$bk = "$PSScriptRoot\backup"
if (-not (Test-Path $bk)) {
  New-Item -ItemType Directory $bk | Out-Null
  $keys = @{
    'advanced' = 'HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'
    'search'   = 'HKCU\Software\Microsoft\Windows\CurrentVersion\Search'
    'accent'   = 'HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent'
    'theme'    = 'HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
    'dwm'      = 'HKCU\Software\Microsoft\Windows\DWM'
  }
  foreach ($k in $keys.Keys) { reg.exe export $keys[$k] "$bk\$k.reg" /y | Out-Null; if ($LASTEXITCODE) { "Backup of $k failed, stopping"; exit 1 } }
}
function Set-Dword($path, $name, $hex) {
  try {
    if (-not (Test-Path $path)) { New-Item $path -Force -ErrorAction Stop | Out-Null }
    $v = [BitConverter]::ToInt32([BitConverter]::GetBytes([Convert]::ToUInt32($hex, 16)), 0)
    New-ItemProperty $path $name -Value $v -PropertyType DWord -Force -ErrorAction Stop | Out-Null
    "ok      $name"
  } catch { "BLOCKED $name : $($_.Exception.Message)" }
}
$cv = 'HKCU:\Software\Microsoft\Windows\CurrentVersion'
Set-Dword "$cv\Search" 'SearchboxTaskbarMode' '0'
Set-Dword "$cv\Explorer\Advanced" 'ShowTaskViewButton' '0'
Set-Dword "$cv\Explorer\Advanced" 'TaskbarDa' '0'
Set-Dword "$cv\Themes\Personalize" 'EnableTransparency' '1'
Set-Dword "$cv\Themes\Personalize" 'ColorPrevalence' '0'
# Accent: icy blue #4F7FB5 (registry stores it as AABBGGRR)
Set-Dword "$cv\Explorer\Accent" 'AccentColorMenu' 'FFB57F4F'
Set-Dword "$cv\Explorer\Accent" 'StartColorMenu' 'FF94643A'
$pal = [byte[]](0xC4,0xDC,0xF5,0, 0x9F,0xC3,0xE8,0, 0x76,0xA2,0xD1,0, 0x4F,0x7F,0xB5,0, 0x3A,0x64,0x94,0, 0x29,0x4A,0x70,0, 0x18,0x2D,0x47,0, 0xD9,0x6B,0x4A,0)
New-ItemProperty "$cv\Explorer\Accent" 'AccentPalette' -Value $pal -PropertyType Binary -Force | Out-Null
$dwm = 'HKCU:\Software\Microsoft\Windows\DWM'
Set-Dword $dwm 'AccentColor' 'FFB57F4F'
Set-Dword $dwm 'ColorizationColor' 'C44F7FB5'
Set-Dword $dwm 'ColorizationAfterglow' 'C44F7FB5'
Add-Type 'using System;using System.Runtime.InteropServices;public class Msg{[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,string l,uint f,uint t,out IntPtr r);}'
foreach ($s in 'ImmersiveColorSet', 'TraySettings') { $r = [IntPtr]::Zero; [void][Msg]::SendMessageTimeout([IntPtr]0xffff, 0x1A, [IntPtr]::Zero, $s, 2, 3000, [ref]$r) }
'LOOK APPLIED'
