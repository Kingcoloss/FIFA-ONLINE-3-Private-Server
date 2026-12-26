@echo off
rem Double-click: build the standalone solo copy of the Python server (its own Python, the
rem develop code, this folder's gamedata and save) in FO3-SoloServer next to this folder.
rem Re-running updates the code and keeps the save there. Details: tools\build_solo.py
cd /d "%~dp0"
python tools\build_solo.py %*
echo.
pause
