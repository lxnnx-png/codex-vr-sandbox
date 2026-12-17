@echo off
cd /d "%~dp0"
if not exist node_modules\playwright-core call npm.cmd ci
node server.mjs --unity --vr
if errorlevel 1 pause
