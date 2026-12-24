@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0turn-off.ps1"
timeout /t 4
