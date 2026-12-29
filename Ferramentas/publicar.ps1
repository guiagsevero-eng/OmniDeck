# Monta a versao <numero> para distribuir, a partir de build-next, e o programa de instalacao.
# Uso: publicar.ps1 <numero> [-destino pasta] [-fonte endereco que vai dentro do instalador]
param([Parameter(Mandatory)][int]$n,[string]$destino='D:\Games\OmniDeck\publicacao',[string]$fonte)
$ErrorActionPreference='Stop'
$r='D:\Games\OmniDeck'; $i="$r\tools\instalador"
if(Get-Process Unity -ErrorAction SilentlyContinue){ 'Unity em execucao; abortado'; exit 2 }
if(-not (Select-String "$r\logs\build-$n.log" -Pattern '\[OmniDeck\] Build concluido' -Quiet)){ "A build $n nao foi concluida"; exit 2 }
if((Get-Item "$r\logs\build-$n.log").LastWriteTime -lt (Get-ChildItem "$r\logs\build-*.log" | Sort-Object LastWriteTime | Select-Object -Last 1).LastWriteTime){ "build-next nao e mais a build $n"; exit 2 }
New-Item -ItemType Directory -Force $destino | Out-Null
if($fonte){ [IO.File]::WriteAllText("$i\Instalador\fonte.txt",$fonte) }
foreach($p in 'Publicador','Instalador'){
  $s=& dotnet build "$i\$p" -c Release -v q --nologo --disable-build-servers
  if($LASTEXITCODE -ne 0){ $s | Select-String 'error'; exit 1 }
}
$setup="$env:TEMP\omnideck-instalador\bin\OmniDeck-Setup.exe"
& "$env:TEMP\omnideck-publicador\bin\Publicador.exe" montar $n $destino "$i\origens.txt"
if($LASTEXITCODE -ne 0){ exit 1 }
Copy-Item $setup "$destino\OmniDeck-Setup.exe" -Force
"instalador: $destino\OmniDeck-Setup.exe"
exit 0
