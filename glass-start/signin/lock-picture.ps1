# Sets the lock and sign-in picture for this user only. No admin needed.
param([string]$File)
Add-Type -AssemblyName System.Runtime.WindowsRuntime
[void][Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]; [void][Windows.System.UserProfile.LockScreen,Windows.System.UserProfile,ContentType=WindowsRuntime]
$m=[WindowsRuntimeSystemExtensions].GetMethods() | ? { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
$op=[Windows.Storage.StorageFile]::GetFileFromPathAsync($File)
$g=($m | ? { $_.IsGenericMethod -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0].MakeGenericMethod([Windows.Storage.StorageFile])
$k=$g.Invoke($null,@($op)); [void]$k.Wait(10000)
$n=($m | ? { -not $_.IsGenericMethod -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' })[0]
$j=$n.Invoke($null,@([Windows.System.UserProfile.LockScreen]::SetImageFileAsync($k.Result))); [void]$j.Wait(10000)
"lock picture: $([Windows.System.UserProfile.LockScreen]::OriginalImageFile)"
