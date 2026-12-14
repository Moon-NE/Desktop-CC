param([string]$Workspace=(Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))))
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$build=Join-Path $project 'BuildV2'
$workspaceRoot=(Resolve-Path -LiteralPath $Workspace).Path
# Independent v4 installation and archive.
$name='desktop cc v4'
$destination=Join-Path $workspaceRoot $name
$archive=Join-Path $workspaceRoot "$name.7z"
$stageRoot=Join-Path $project 'Temp'
$stage=Join-Path $stageRoot ('cc-distribution-'+[guid]::NewGuid().ToString('N'))
$folder=Join-Path $stage $name
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$entries=@("$name.exe",($name+'_Data'),'UnityPlayer.dll','UnityCrashHandler64.exe','MonoBleedingEdge','D3D12','mint.ico','MintDesktop-SelfSigned.cer','README.txt','README-Codex.txt','MODEL_LICENSE.txt','KEQING_MODEL_LICENSE.txt','LACRIMOSA_MODEL_LICENSE.txt','DAFEIYU_MODEL_LICENSE.txt','COLUMBINA_MODEL_LICENSE.txt','CompanionFont-OFL.txt','ChatMaru-OFL.txt','ChatRound-OFL.txt','ChatKuaile-OFL.txt','Newtonsoft.Json-LICENSE.md','Newtonsoft.Json-Notices.md')
foreach($entry in $entries){Copy-Item -LiteralPath (Join-Path $build $entry) -Destination $folder -Recurse}
& (Join-Path $PSScriptRoot 'sign-release.ps1') -Directory $folder -VerifyOnly
$packed=Join-Path $stage "$name.7z"
$seven=Join-Path $env:ProgramFiles '7-Zip/7z.exe'
Push-Location $stage
try{
    & $seven a -t7z -mx=5 -bd -bso0 $packed $name
    if($LASTEXITCODE){throw 'Archive creation failed'}
    & $seven t -bd -bso0 $packed
    if($LASTEXITCODE){throw 'Archive integrity test failed'}
}finally{Pop-Location}
if(Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object Path -eq (Join-Path $destination "$name.exe")){
    throw 'Exit Desktop CC v4 before installing a release.'
}
if(Test-Path -LiteralPath $destination){
    if((Get-Item -LiteralPath $destination).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
       (Get-ChildItem -LiteralPath $destination -Recurse -Force -Attributes ReparsePoint | Select-Object -First 1)){
        throw 'Installation contains a reparse point.'
    }
}
# Only replace signed package entries. Never synchronize or delete other local files.
$sourceRoot=(Resolve-Path -LiteralPath $folder).Path
$files=@(Get-ChildItem -LiteralPath $sourceRoot -File -Recurse)
$rollback=[Collections.Generic.Stack[object]]::new()
try{
    foreach($file in $files){
        $relative=[IO.Path]::GetRelativePath($sourceRoot,$file.FullName)
        $target=Join-Path $destination $relative
        $expected=(Get-FileHash -LiteralPath $file.FullName).Hash
        $backup=$null
        if(Test-Path -LiteralPath $target -PathType Leaf){
            if((Get-FileHash -LiteralPath $target).Hash -eq $expected){continue}
            $backup=Join-Path $stage ('old-'+[guid]::NewGuid().ToString('N'))
            [IO.File]::Replace($file.FullName,$target,$backup)
        }else{
            [void][IO.Directory]::CreateDirectory((Split-Path -Parent $target))
            [IO.File]::Move($file.FullName,$target)
        }
        $rollback.Push(@{Target=$target; Backup=$backup; Source=$file.FullName})
        if((Get-FileHash -LiteralPath $target).Hash -ne $expected){throw "Installed file mismatch: $relative"}
    }
    if(Test-Path -LiteralPath $archive){
        [IO.File]::Replace($packed,$archive,(Join-Path $stage 'previous-release.7z'))
    }else{[IO.File]::Move($packed,$archive)}
}catch{
    $failure=$_
    foreach($item in $rollback){
        try{
            if($item.Backup){[IO.File]::Replace($item.Backup,$item.Target,$item.Source)}
            else{[IO.File]::Move($item.Target,$item.Source)}
        }catch{Write-Warning "Rollback failed at $($item.Target). Backup: $($item.Backup). $_"}
    }
    throw $failure
}
Write-Output "Verified $($files.Count) installed files"
Write-Output $destination
Write-Output $archive
