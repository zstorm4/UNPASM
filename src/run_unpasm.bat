@echo off
rem UNPASM from a menu: 1 UNPASM an MST, 2 UNPASM AND REBUILD, 3 Rebuild Only. Options: see the top of run_unpasm.ps1.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0run_unpasm.ps1" %*
pause
