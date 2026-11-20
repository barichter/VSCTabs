@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not exist "artifacts\" mkdir "artifacts"
if errorlevel 1 (
  echo Could not create the artifacts directory.
  popd
  exit /b 1
)
set "temporary=artifacts\CodeWindowTabs.build.exe"
set "output=artifacts\CodeWindowTabs.exe"
if exist "%temporary%" del /q "%temporary%" >nul 2>&1
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%compiler%" (
  echo The .NET Framework 4.x C# compiler is required.
  echo Build failed. The existing artifacts\CodeWindowTabs.exe was left unchanged.
  popd
  exit /b 1
)
"%compiler%" /nologo /optimize+ /warn:4 /target:winexe /platform:anycpu /win32manifest:src\app.manifest /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:"%temporary%" src\*.cs
if errorlevel 1 (
  del /q "%temporary%" >nul 2>&1
  echo Build failed. The existing artifacts\CodeWindowTabs.exe was left unchanged.
  set "buildResult=1"
  goto done
)
move /y "%temporary%" "%output%" >nul
if errorlevel 1 (
  del /q "%temporary%" >nul 2>&1
  echo Build succeeded, but the existing artifacts\CodeWindowTabs.exe could not be replaced and was left unchanged.
  set "buildResult=1"
  goto done
)
echo Built artifacts\CodeWindowTabs.exe successfully.
set "buildResult=0"

:done
popd
exit /b %buildResult%
