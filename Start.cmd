@echo off
cd /d "%~dp0"
if not exist node_modules\playwright-core call npm.cmd ci
if not exist node_modules\three exit /b
node server.mjs --open
pause
