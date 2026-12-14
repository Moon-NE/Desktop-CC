$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
$voiceRoot=Join-Path $project 'Assets/Resources/Voice'
$cues=Get-Content -Raw -Encoding utf8 (Join-Path $PSScriptRoot 'dafeiyu-voice-lines.json') | ConvertFrom-Json
$dialogue=Get-Content -Raw -Encoding utf8 (Join-Path $project 'Assets/Scripts/DafeiyuDialogue.cs')
$lines=[ordered]@{}
foreach($prop in $cues.PSObject.Properties){$lines[$prop.Name]=$prop.Value}
foreach($topic in [regex]::Split($dialogue,'new DialogueTopic\("') | Select-Object -Skip 1){
    $id=$topic.Substring(0,$topic.IndexOf('"'))
    $matchesText=[regex]::Matches($topic,'new DialogueText\((".*?"), (".*?"), (".*?")\)')
    $step=0
    for($i=0;$i -lt $matchesText.Count;$i+=2){
        $row=$matchesText[$i]
        $lines["talk-$id-$step"]=@(1..3 | ForEach-Object { ConvertFrom-Json -InputObject $row.Groups[$_].Value })
        $step++
    }
}
$keys=@('MSTTS_V110_zhCN_YaoyaoM','MSTTS_V110_jaJP_HarukaM','MSTTS_V110_enUS_ZiraM')
$langs=@('zh','ja','en')
$catalogPath=Join-Path $voiceRoot 'catalog.json'
$catalog=Get-Content $catalogPath -Raw -Encoding utf8 | ConvertFrom-Json
$banks=@($catalog.banks | Where-Object actor -ne dafeiyu)
for($i=0;$i -lt 3;$i++){
    $lang=$langs[$i]
    $folder=Join-Path $voiceRoot "dafeiyu/$lang"
    [void](New-Item -ItemType Directory -Force $folder)
    $voice=New-Object -ComObject SAPI.SpVoice
    $token=New-Object -ComObject SAPI.SpObjectToken
    $token.SetId('HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens\'+$keys[$i])
    $voice.Voice=$token
    $voice.Rate=1
    $bank=[ordered]@{actor='dafeiyu';language=$lang}
    foreach($key in $lines.Keys){
        $path=Join-Path $folder ($key+'.wav')
        $stream=New-Object -ComObject SAPI.SpFileStream
        $stream.Format.Type=22
        $stream.Open($path,3,$false)
        try {
            $voice.AudioOutputStream=$stream
            $line=[Security.SecurityElement]::Escape($lines[$key][$i])
            $pitch=if($key -in 'rest','nightExit'){2}else{4}
            [void]$voice.Speak("<pitch absmiddle='$pitch'>$line</pitch>",8)
        } finally {$stream.Close()}
        if((Get-Item -LiteralPath $path).Length -lt 4096){throw "Empty voice: $path"}
        if($key -notlike 'talk-*'){$bank[$key]=@($key)}
    }
    $banks+=([pscustomobject]$bank)
}
$catalog.banks=$banks
[IO.File]::WriteAllText($catalogPath,($catalog | ConvertTo-Json -Depth 7),[Text.UTF8Encoding]::new($false))