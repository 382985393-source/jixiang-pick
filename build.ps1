param([string]$Destination="delivery",[switch]$TestUI)
$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
$output= [IO.Path]::GetFullPath((Join-Path $PSScriptRoot $Destination))
if($output -match '^[Cc]:'){throw "Use a non-system drive."}
if(-not $TestUI){& (Join-Path $PSScriptRoot 'scripts/Restore-Dependencies.ps1')}
[void][IO.Directory]::CreateDirectory($output)
$env:TEMP=$output
$env:TMP=$output
$inputs=@(Get-ChildItem -LiteralPath src -Filter *.cs | Sort-Object Name | ForEach-Object {$_.FullName})
$opts=@('/nologo','/noconfig','/utf8output','/codepage:65001','/platform:anycpu','/optimize+','/debug-',('/win32manifest:'+(Resolve-Path -LiteralPath 'src/app.manifest').Path),'/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xml.dll','/r:System.Data.dll','/r:System.Net.Http.dll')
foreach($language in 'ZH','EN'){
  $name=if($language -eq 'ZH'){([string][char]0x5373+[char]0x8c61+[char]0x5c0f+[char]0x6311)+'.exe'}else{'JiXiangPick.exe'}
  if($TestUI){
    $name="AuditUI.exe"
    $inputs=@((Resolve-Path -LiteralPath 'tests/UiTest.cs').Path,(Resolve-Path -LiteralPath 'src/AssemblyInfo.cs').Path)
    if($language -eq 'EN'){break}
    $target=@('/target:exe','/main:JixiangReview.UiTest')
  }else{$target=@('/target:winexe')}
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @opts @target "/define:$language" "/out:$output\$name" @inputs
  if($LASTEXITCODE -ne 0){throw "Build failed for $language"}
  Copy-Item -LiteralPath 'src/app.config' -Destination (Join-Path $output ($name+'.config')) -Force
}

if(-not $TestUI){
  foreach($pair in @(@('JiXiangPick','PickStudio'),@((-join ([char[]](0x5373,0x8c61,0x5c0f,0x6311))),(-join ([char[]](0x5c0f,0x6311,0x8bbe,0x8ba1,0x53f0)))))){
    foreach($ext in '.exe','.exe.config'){
      Copy-Item -LiteralPath (Join-Path $output ($pair[0]+$ext)) -Destination (Join-Path $output ($pair[1]+$ext))
    }
  }
  foreach($p in 'studio','vendor','runtime','scripts'){
    $dest=Join-Path $output $p
    if(!(Test-Path -LiteralPath $dest)){[void][IO.Directory]::CreateDirectory($dest)}
    Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $p) | ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $dest -Recurse -Force}
  }
  foreach($p in 'README.md','README.en.md','CHANGELOG.md','NOTICE.md','LICENSE'){Copy-Item -LiteralPath $p -Destination $output -Force}
}
