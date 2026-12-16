@ECHO OFF

REM set paths
REM set DeployVersionSVN="..\..\..\..\..\MediaPortal\trunk\Tools\Script & Batch tools\DeployVersionSVN\DeployVersionSVN\bin\Release\DeployVersionSVN.exe"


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


REM echo.
REM echo Writing SVN revision assemblies...
REM %DeployVersionSVN% /svn=".."  >> %LOG%


echo.
echo Building MyAlarm...
"%WINDIR%\Microsoft.NET\Framework\v3.5\MSBUILD.exe" /target:Rebuild /property:Configuration=Release;AllowUnsafeBlocks=true "..\MyAlarm.sln" >> %LOG%


REM echo.
REM echo Reverting assemblies...
REM %DeployVersionSVN% /svn=".." /revert >> %LOG%


echo.
echo Building MpeExtension package...
"%ProgramDir%\Team MediaPortal\MediaPortal\MpeMaker.exe" "..\MpeRelease\MyAlarm.xmp2" /B /UpdateXML >> %LOG%

