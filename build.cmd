@echo off
setlocal
cd /d "%~dp0"
set "csc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist build mkdir build
"%csc%" /nologo /platform:x64 /optimize+ /out:build\Tests.exe Mapping.cs Tests.cs || exit /b 1
build\Tests.exe || exit /b 1
"%csc%" /nologo /platform:x64 /optimize+ /target:winexe /win32manifest:app.manifest /out:SeamMouse.exe Mapping.cs SeamMouse.cs Alignment.cs || exit /b 1
echo Built SeamMouse.exe
