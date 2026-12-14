param([string]$UnityExe)
$ErrorActionPreference='Stop'
if(!$UnityExe){
 $version=(Select-String -LiteralPath (Join-Path $PSScriptRoot 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (\S+)').Matches.Groups[1].Value
 if(!$version){throw 'ProjectSettings/ProjectVersion.txt does not specify a Unity Editor version.'}
 foreach($root in @('C:\games\Unity',"$env:ProgramFiles\Unity\Hub\Editor")){$candidate=Join-Path $root "$version\Editor\Unity.exe";if(Test-Path -LiteralPath $candidate){$UnityExe=$candidate;break}}
}
if(!$UnityExe -or !(Test-Path -LiteralPath $UnityExe)){throw 'Unity Editor not found. Install the editor pinned in ProjectSettings/ProjectVersion.txt in Unity Hub, activate a license, then pass -UnityExe if needed.'}
$log=Join-Path $PSScriptRoot 'Evidence\v2\unity-build.log'
New-Item -ItemType Directory -Path (Split-Path -Parent $log) -Force | Out-Null
$arguments = '-batchmode -quit -projectPath "{0}" -executeMethod BuildV2.BuildPrepared -logFile "{1}"' -f $PSScriptRoot,$log
$buildProcess = Start-Process -FilePath $UnityExe -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
if($buildProcess.ExitCode -ne 0){throw "Unity failed ($($buildProcess.ExitCode)). Read $log"}
$exe=Join-Path $PSScriptRoot 'BuildV2\desktop cc v4.exe'
if(!(Select-String -LiteralPath $log -SimpleMatch 'MINT_V2_BUILD_OK' -Quiet)){throw "Current build did not finish. Read $log"}
if(!(Test-Path -LiteralPath $exe)){throw "Unity did not produce the executable. Read $log"}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.txt') -Destination (Join-Path $PSScriptRoot 'BuildV2\README.txt') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README-Codex.txt') -Destination (Join-Path $PSScriptRoot 'BuildV2\README-Codex.txt') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Packages\com.unity.nuget.newtonsoft-json\LICENSE.md') -Destination (Join-Path $PSScriptRoot 'BuildV2\Newtonsoft.Json-LICENSE.md') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Packages\com.unity.nuget.newtonsoft-json\Third Party Notices.md') -Destination (Join-Path $PSScriptRoot 'BuildV2\Newtonsoft.Json-Notices.md') -Force
& (Join-Path $PSScriptRoot 'tools\sign-release.ps1') -Directory (Join-Path $PSScriptRoot 'BuildV2') -ReportPath (Join-Path $PSScriptRoot 'Evidence\v2\signing-latest.json')
Write-Output "Built: $exe"

