@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not exist "artifacts\" mkdir "artifacts"
if errorlevel 1 (
  echo Could not create the artifacts directory.
  popd
  exit /b 1
)
if exist "artifacts\CodeWindowTabs.exe" del /q "artifacts\CodeWindowTabs.exe" >nul 2>&1
if exist "artifacts\CodeWindowTabs.exe" (
  echo Warning: the obsolete artifacts\CodeWindowTabs.exe is still in use and was left in place.
)

set "version="
for /f "tokens=2 delims=()" %%V in ('findstr /b /l /c:"[assembly: AssemblyInformationalVersion" src\Program.cs') do set "version=%%~V"
if not defined version (
  echo A single three-part AssemblyInformationalVersion could not be read from src\Program.cs.
  echo Build failed. The existing artifacts\VSCTabs.exe was left unchanged.
  popd
  exit /b 1
)

if /i not "%version%"=="0.2.11" (
  echo No reviewed deterministic build stamp is defined for version %version%.
  echo Update the canonical timestamp and module identifier in build.cmd for the new release.
  echo Build failed. The existing artifacts\VSCTabs.exe was left unchanged.
  popd
  exit /b 1
)

set "temporaryDirectory=artifacts\VSCTabs.build"
set "temporary=%temporaryDirectory%\VSCTabs.exe"
set "output=artifacts\VSCTabs.exe"
if exist "%temporaryDirectory%" rmdir /s /q "%temporaryDirectory%"
if exist "%temporaryDirectory%" (
  echo Could not clear the temporary VSCTabs build directory.
  echo Build failed. The existing artifacts\VSCTabs.exe was left unchanged.
  popd
  exit /b 1
)
mkdir "%temporaryDirectory%"
if errorlevel 1 (
  echo Could not create the temporary VSCTabs build directory.
  popd
  exit /b 1
)
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%compiler%" (
  echo The .NET Framework 4.x C# compiler is required.
  echo Build failed. The existing artifacts\VSCTabs.exe was left unchanged.
  popd
  exit /b 1
)

"%compiler%" /nologo /optimize+ /warn:4 /target:winexe /platform:anycpu /win32manifest:src\app.manifest /win32icon:src\VSCTabs.ico /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:"%temporary%" src\*.cs
if errorlevel 1 (
  del /q "%temporary%" >nul 2>&1
  echo Build failed. The existing artifacts\VSCTabs.exe was left unchanged.
  set "buildResult=1"
  goto done
)

rem The .NET Framework compiler randomizes the PE timestamp and metadata module identifier.
rem v0.2.11 canonical stamp: 2026-12-18 00:00 UTC; MVID b4b6bc38-20d8-4c0d-9b11-4a7f4a2c3d01.
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command ^
  "$ErrorActionPreference='Stop';" ^
  "$path=[IO.Path]::GetFullPath('%temporary%'); $bytes=[IO.File]::ReadAllBytes($path);" ^
  "function ReadU16([int]$offset) { [BitConverter]::ToUInt16($bytes, $offset) };" ^
  "function ReadU32([int]$offset) { [BitConverter]::ToUInt32($bytes, $offset) };" ^
  "$pe=[int](ReadU32 60); if ([BitConverter]::ToUInt32($bytes, $pe) -ne 0x4550) { throw 'Invalid PE signature.' };" ^
  "$sectionCount=[int](ReadU16 ($pe+6)); $optionalSize=[int](ReadU16 ($pe+20)); $optional=$pe+24; if ((ReadU16 $optional) -ne 0x10b) { throw 'Expected a PE32 executable.' };" ^
  "$sectionTable=$optional+$optionalSize;" ^
  "function RvaOffset([uint32]$rva) {" ^
  "  for ($i=0; $i -lt $sectionCount; $i++) {" ^
  "    $section=$sectionTable+(40*$i); $virtualAddress=ReadU32 ($section+12); $virtualSize=ReadU32 ($section+8); $rawSize=ReadU32 ($section+16); $rawOffset=ReadU32 ($section+20);" ^
  "    if ($rva -ge $virtualAddress -and $rva -lt ($virtualAddress+[Math]::Max($virtualSize, $rawSize))) { return [int]($rawOffset+($rva-$virtualAddress)) };" ^
  "  }" ^
  "  throw 'A PE RVA did not map to a section.';" ^
  "};" ^
  "$cliOffset=[int](RvaOffset (ReadU32 ($optional+208))); $metadataOffset=[int](RvaOffset (ReadU32 ($cliOffset+8)));" ^
  "if ((ReadU32 $metadataOffset) -ne 0x424a5342) { throw 'Invalid CLI metadata signature.' };" ^
  "$streamHeader=$metadataOffset+16+[int](ReadU32 ($metadataOffset+12)); while (($streamHeader %% 4) -ne 0) { $streamHeader++ }; $streamCount=[int](ReadU16 ($streamHeader+2)); $streamHeader+=4; $streams=@{};" ^
  "for ($i=0; $i -lt $streamCount; $i++) {" ^
  "  $offset=ReadU32 $streamHeader; $size=ReadU32 ($streamHeader+4); $streamHeader+=8; $nameBytes=New-Object Collections.Generic.List[byte];" ^
  "  while ($bytes[$streamHeader] -ne 0) { $nameBytes.Add($bytes[$streamHeader]); $streamHeader++ }; $name=[Text.Encoding]::ASCII.GetString($nameBytes.ToArray()); $streamHeader++;" ^
  "  while (($streamHeader %% 4) -ne 0) { $streamHeader++ }; $streams[$name]=[int]($metadataOffset+$offset);" ^
  "};" ^
  "$tables=$streams['#~']; $guidHeap=$streams['#GUID']; if ($null -eq $tables -or $null -eq $guidHeap) { throw 'Required CLI metadata streams were not found.' };" ^
  "$heapSizes=$bytes[$tables+6]; $valid=[BitConverter]::ToUInt64($bytes, $tables+8); if (($valid -band 1) -eq 0) { throw 'The CLI Module table is missing.' };" ^
  "$tableCount=0; for ($i=0; $i -lt 64; $i++) { if (([uint64]$valid -band ([uint64]1 -shl $i)) -ne 0) { $tableCount++ } }; $moduleRow=$tables+24+(4*$tableCount); $stringIndexSize=if (($heapSizes -band 1) -ne 0) { 4 } else { 2 };" ^
  "$guidIndexOffset=$moduleRow+2+$stringIndexSize; $guidIndex=if (($heapSizes -band 2) -ne 0) { [int](ReadU32 $guidIndexOffset) } else { [int](ReadU16 $guidIndexOffset) }; if ($guidIndex -lt 1) { throw 'The CLI Module MVID index is invalid.' };" ^
  "$mvidOffset=$guidHeap+16*($guidIndex-1); [Array]::Copy([byte[]](0x80,0x77,0x24,0x6b), 0, $bytes, $pe+8, 4);" ^
  "[Array]::Copy([byte[]](0x38,0xbc,0xb6,0xb4,0xd8,0x20,0x0d,0x4c,0x9b,0x11,0x4a,0x7f,0x4a,0x2c,0x3d,0x01), 0, $bytes, $mvidOffset, 16);" ^
  "[IO.File]::WriteAllBytes($path, $bytes)"
if errorlevel 1 (
  del /q "%temporary%" >nul 2>&1
  echo Deterministic build normalization failed.
  echo Build failed. The existing artifacts\VSCTabs.exe was left unchanged.
  set "buildResult=1"
  goto done
)

move /y "%temporary%" "%output%" >nul
if errorlevel 1 (
  del /q "%temporary%" >nul 2>&1
  echo Build succeeded, but the existing artifacts\VSCTabs.exe could not be replaced and was left unchanged.
  set "buildResult=1"
  goto done
)
echo Built deterministic artifacts\VSCTabs.exe successfully.
set "buildResult=0"

:done
if exist "%temporaryDirectory%" rmdir /s /q "%temporaryDirectory%"
popd
exit /b %buildResult%
