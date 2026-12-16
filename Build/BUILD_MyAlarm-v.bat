@ECHO OFF

REM set paths
set DeployVersionSVN="..\..\..\..\..\MediaPortal\trunk\Tools\Script & Batch tools\DeployVersionSVN\DeployVersionSVN\bin\Release\DeployVersionSVN.exe"


REM Select program path based on current machine environment
set ProgramDir=%ProgramFiles%
if not "%ProgramFiles(x86)%".=="". set ProgramDir=%ProgramFiles(x86)%


REM set logfile where the infos are written to, and clear that file
set LOG=build.log
echo. > %LOG%


echo.
echo -= MyAlarm =-
echo -=====================-
echo.


echo.
echo Writing SVN revision assemblies...
%DeployVersionSVN% /svn=".."  >> %LOG%


echo.
echo Building MyAlarm...
"%WINDIR%\Microsoft.NET\Framework\v3.5\MSBUILD.exe" /target:Rebuild /property:Configuration=Release;AllowUnsafeBlocks=true "..\MyAlarm.sln" >> %LOG%


echo.
echo Reverting assemblies...
%DeployVersionSVN% /svn=".." /revert >> %LOG%


echo.
echo Reading the version number...
set plugindll=..\MyAlarm\bin\Release\MyAlarm.dll
if not exist "%plugindll%" goto version_error
for /f "Tokens=5" %%a in ('filever "%plugindll%"') do set version=%%a
goto :version_done
:version_error
echo "MyAlarm.dll not found. version could not be read" >> %LOG%
goto :EOF
:version_done


echo.
echo Building MpeExtension package...
del ..\MpeRelease\update.xml >> %LOG%
"%ProgramDir%\Team MediaPortal\MediaPortal\MpeMaker.exe" "..\MpeRelease\MyAlarm.xmp2" /V=%version% /B /UpdateXML >> %LOG%

