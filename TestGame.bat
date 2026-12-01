@echo off
setlocal
cd /d "%~dp0"
set "UNITY_VERSION="
for /f "tokens=2" %%V in ('findstr /b /c:"m_EditorVersion:" "ProjectSettings\ProjectVersion.txt"') do set "UNITY_VERSION=%%V"
if not defined UNITY_VERSION goto missing
set "UNITY_EXE=%ProgramFiles%\Unity\Hub\Editor\%UNITY_VERSION%\Editor\Unity.exe"
if not exist "%UNITY_EXE%" set "UNITY_EXE=%ProgramFiles(x86)%\Unity\Hub\Editor\%UNITY_VERSION%\Editor\Unity.exe"
if not exist "%UNITY_EXE%" if exist "E:\game\%UNITY_VERSION%\Editor\Unity.exe" set "UNITY_EXE=E:\game\%UNITY_VERSION%\Editor\Unity.exe"
if not exist "%UNITY_EXE%" (
  echo Unity %UNITY_VERSION% was not found in the default installation folder.
  set /p "UNITY_EXE=Enter the full path to Unity.exe: "
)
set UNITY_EXE=%UNITY_EXE:"=%
if not exist "%UNITY_EXE%" goto missing
if exist "Temp\UnityLockfile" (
  echo Please close the Unity Editor for this project, then run TestGame.bat again.
  pause
  exit /b 1
)
if not exist "TestResults" mkdir "TestResults"
if exist "TestResults\results.xml" del "TestResults\results.xml"
echo Running automated collision tests. You do not need to play the game.
start "" /wait "%UNITY_EXE%" -batchmode -projectPath "%CD%" -runTests -testPlatform PlayMode -testFilter EclipseCollisionTests -testResults "%CD%\TestResults\results.xml" -logFile "%CD%\TestResults\unity.log"
set "RESULT=%ERRORLEVEL%"
echo Unity exit code: %RESULT%
if exist "TestResults\results.xml" (
  echo Send TestResults\results.xml to ChatGPT.
) else (
  echo No test report was generated. Send TestResults\unity.log to ChatGPT.
)
explorer "%CD%\TestResults"
pause
exit /b %RESULT%
:missing
echo Cannot find the required Unity Editor executable.
pause
exit /b 1
