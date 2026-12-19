@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not exist "artifacts\" mkdir "artifacts"
if errorlevel 1 (
  echo Could not create the artifacts directory.
  popd
  exit /b 1
)
set "temporary=artifacts\VSCTabs.Tests.build.exe"
set "featureTemporary=artifacts\VSCTabs.FeatureTests.build.exe"
if exist "%temporary%" del /q "%temporary%" >nul 2>&1
if exist "%featureTemporary%" del /q "%featureTemporary%" >nul 2>&1
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%compiler%" (
  echo The .NET Framework 4.x C# compiler is required to run the tests.
  popd
  exit /b 1
)
"%compiler%" /nologo /optimize+ /warn:4 /target:exe /platform:anycpu /win32manifest:src\app.manifest /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:"%temporary%" tests\ProjectGroupTests.cs src\Native.cs src\ProjectGroup.cs
if errorlevel 1 (
  del /q "%temporary%" >nul 2>&1
  echo Test compilation failed.
  popd
  exit /b 1
)
"%temporary%"
set "testResult=%errorlevel%"
del /q "%temporary%" >nul 2>&1
if not "%testResult%"=="0" (
  echo VSCTabs tests failed.
  popd
  exit /b %testResult%
)
"%compiler%" /nologo /optimize+ /warn:4 /target:exe /platform:anycpu /main:VSCTabs.InteractionTests /win32manifest:src\app.manifest /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:"%featureTemporary%" tests\InteractionTests.cs src\DragGesture.cs src\ExecutableTrust.cs src\Native.cs src\ProjectGroup.cs src\VsCodeLauncher.cs src\SingleInstance.cs src\StartupRegistration.cs src\TraySettings.cs src\HelpDialog.cs src\TabStrip.cs src\Program.cs
if errorlevel 1 (
  del /q "%featureTemporary%" >nul 2>&1
  echo Feature test compilation failed.
  popd
  exit /b 1
)
"%featureTemporary%"
set "testResult=%errorlevel%"
del /q "%featureTemporary%" >nul 2>&1
if not "%testResult%"=="0" (
  echo VSCTabs feature tests failed.
  popd
  exit /b %testResult%
)
echo VSCTabs tests passed.
popd
exit /b 0
