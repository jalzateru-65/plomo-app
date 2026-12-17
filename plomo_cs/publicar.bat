@echo off
REM Genera un .exe unico y autocontenido (no requiere instalar .NET en el computador destino).
dotnet publish PlomoApp\PlomoApp.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -o publicado
echo.
echo Listo. El ejecutable esta en la carpeta "publicado\PlomoApp.exe"
pause
