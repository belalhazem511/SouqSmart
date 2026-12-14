@echo off
setlocal
cd /d "%~dp0"
where node >nul 2>&1 || goto missing
where pnpm >nul 2>&1 || goto missing
call pnpm install --frozen-lockfile || goto failed
call pnpm build || goto failed
call pnpm preview || goto failed
exit /b 0
:missing
echo Install Node 24.23 or later in the 24 series and pnpm 12.26.0 first.
:failed
echo Check the message above and README.md.
pause
exit /b 1
