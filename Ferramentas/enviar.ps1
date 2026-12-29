# Envia o pacote montado por publicar.ps1 para o GitHub. Uso: enviar.ps1 [-pasta ...]
# versao.txt vai por ultimo: os jogos instalados so enxergam a versao quando todos os arquivos dela ja estao no ar.
param([string]$pasta='D:\Games\OmniDeck\publicacao-web',[string]$repo='guilhermesevero-ai/OmniDeck',[string]$etiqueta='jogo',[int]$juntos=3)
$n=(Get-Content "$pasta\versao.txt")[1]
gh release view $etiqueta -R $repo --json tagName | Out-Null
if($LASTEXITCODE -ne 0){ gh release create $etiqueta -R $repo --target main --title 'OmniDeck' --notes "Baixe o **OmniDeck-Setup.exe** e abra. Os outros arquivos sao baixados pelo instalador." ; if($LASTEXITCODE -ne 0){ exit 1 } }
function Get-Enviados { $m=@{}; (gh release view $etiqueta -R $repo --json assets | ConvertFrom-Json).assets | Where-Object { $_.state -eq 'uploaded' } | ForEach-Object { $m[$_.name]=[long]$_.size }; $m }
# Pacotes e listas nunca mudam depois de publicados; memoria.local e a copia de trabalho deste computador.
$fixos=Get-ChildItem $pasta -File | Where-Object { $_.Name -match '^(pacote-.*\.omni|lista-.*\.gz)$' }
foreach($volta in 1..4){
  $ja=Get-Enviados; $faltam=@($fixos | Where-Object { $ja[$_.Name] -ne $_.Length })
  if($faltam.Count -eq 0){ break }
  "volta ${volta}: faltam $($faltam.Count) arquivo(s), $([int](($faltam | Measure-Object Length -Sum).Sum/1MB)) MB"
  $fila=[Collections.Queue]::new($faltam); $ativos=@()
  while($fila.Count -or $ativos.Count){
    while($fila.Count -and $ativos.Count -lt $juntos){ $a=$fila.Dequeue(); $ativos+=Start-Process gh -ArgumentList 'release','upload',$etiqueta,"`"$($a.FullName)`"",'-R',$repo,'--clobber' -PassThru -WindowStyle Hidden }
    Start-Sleep -Milliseconds 500; $ativos=@($ativos | Where-Object { -not $_.HasExited })
  }
}
$ja=Get-Enviados; $faltam=@($fixos | Where-Object { $ja[$_.Name] -ne $_.Length })
if($faltam.Count){ "NAO liberado, faltou: $($faltam.Name -join ', ')"; exit 1 }
foreach($f in 'OmniDeck-Setup.exe','versao.txt'){ gh release upload $etiqueta "$pasta\$f" -R $repo --clobber; if($LASTEXITCODE -ne 0){ "NAO liberado: $f"; exit 1 } }
"versao $n no ar: $($fixos.Count + 2) arquivos"
