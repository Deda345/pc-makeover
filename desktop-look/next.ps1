# Shows the next photo on each screen. Photo Picker (app\core.py) does the work, settings are in config.json.
& 'C:\Users\dex\AppData\Local\Programs\Python\Python312\pythonw.exe' "$PSScriptRoot\app\photopicker.py" --next | Out-Null
exit $LASTEXITCODE
