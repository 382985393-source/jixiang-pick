param(
 [ValidateSet('json','sarif','github','gitlab','text','catalog')][string]$Format='text',
 [string]$Target='.',
 [switch]$Changed
)
$ErrorActionPreference='Stop'
$engine=Join-Path (Split-Path -Parent $PSScriptRoot) 'vendor\impeccable\impeccable.exe'
if((Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash -ne '0cbb395f0543e1d68fa7b5b56a8eb95e1bf6c15d6ad22b8ada87a8e377ca0304'){throw 'Detector integrity check failed'}
$env:DO_NOT_TRACK='1'
$env:IMPECCABLE_TELEMETRY='off'
$env:IMPECCABLE_NO_UPDATE_CHECK='1'
$opts=@('detect')
if($Format -eq 'catalog'){$opts+='--list-rules';$opts+='--json'}
else{
 if($Format -ne 'text'){$opts+='--'+$Format}
 if($Changed){$opts+='--changed'}else{
  $item=Get-Item -LiteralPath $Target
  if($item.PSProvider.Name -ne 'FileSystem' -or $item.FullName -match '^\\\\'){throw 'Local targets only'}
  $opts+=$item.FullName
 }
}
& $engine @opts
exit $LASTEXITCODE
