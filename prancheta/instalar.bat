@echo off
setlocal
cd /d "%~dp0"
echo.
echo  Instalador do AIrchitect para Revit - versao 0.3.0
echo.
where dotnet >nul 2>nul
if errorlevel 1 (
  echo  Falta o .NET SDK. Baixe a versao 10 em https://dotnet.microsoft.com/download e rode este arquivo de novo.
  pause
  exit /b 1
)
set /p ANO= Ano do seu Revit, por exemplo 2026: 
set "LEMBRA=%LOCALAPPDATA%\Prancheta\revit-%ANO%.txt"
set "PASTA="
if exist "%LEMBRA%" set /p PASTA=<"%LEMBRA%"
if not defined PASTA set "PASTA=C:\Program Files\Autodesk\Revit %ANO%"
if not exist "%PASTA%\RevitAPI.dll" for %%d in (C D E F) do for %%p in ("Program Files\Autodesk" "Autodesk" "Programas\Autodesk") do if exist "%%d:\%%~p\Revit %ANO%\RevitAPI.dll" set "PASTA=%%d:\%%~p\Revit %ANO%"
if not exist "%PASTA%\RevitAPI.dll" (
  echo  Nao achei o Revit %ANO% sozinho.
  set /p PASTA= Cole aqui a pasta onde ele esta instalado, sem aspas: 
)
if not exist "%PASTA%\RevitAPI.dll" (
  echo  RevitAPI.dll nao esta nessa pasta. Nada foi instalado.
  pause
  exit /b 1
)
echo.
echo  Feche o Revit antes de continuar.
pause
set "REVITNET="
dotnet run --project src\Prancheta.Detectar -- "%PASTA%" > "%TEMP%\prancheta-net.txt"
type "%TEMP%\prancheta-net.txt"
for /f "usebackq tokens=1,2 delims==" %%a in ("%TEMP%\prancheta-net.txt") do if "%%a"=="REVIT_NET" set "REVITNET=%%b"
if not defined REVITNET (
  echo  Nao consegui descobrir a versao do .NET do seu Revit. Nada foi instalado.
  echo  Copie o texto acima e envie na conversa.
  pause
  exit /b 1
)
echo  Seu Revit usa .NET %REVITNET%. Montando o plugin...
echo.
call :montar
if errorlevel 1 if "%REVITNET%"=="8" (
  echo.
  echo  Nao deu certo com .NET 8. Tentando com .NET 10...
  set "REVITNET=10"
  call :montar
)
if errorlevel 1 (
  echo.
  echo  A instalacao falhou. Copie o texto acima e envie na conversa.
) else (
  echo.
  if not exist "%LOCALAPPDATA%\Prancheta" mkdir "%LOCALAPPDATA%\Prancheta"
  >"%LEMBRA%" echo %PASTA%
  echo  Pronto. Abra o Revit e procure a aba AIrchitect.
)
pause
exit /b

:montar
dotnet build "src\Prancheta.Revit\Prancheta.Revit.csproj" -c Release -p:RevitAno=%ANO% -p:RevitNet=%REVITNET% "-p:RevitPasta=%PASTA%" -p:Instalar=true
exit /b %errorlevel%
