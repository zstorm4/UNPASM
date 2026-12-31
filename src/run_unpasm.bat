@echo off
rem unpasm: a menu (unpasm only / unpasm and rebuild / rebuild only). Options: see the top of run_unpasm.ps1.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0run_unpasm.ps1" %*
pause
