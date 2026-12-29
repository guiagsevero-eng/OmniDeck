# Espera o OmniDeck fechar, guarda os arquivos antigos e instala as cartas novas e a build pronta em build-next.
param([int]$n); $ErrorActionPreference='Stop'; $r='D:\Games\OmniDeck'; $p="$r\tools\cartas\pacote"
Get-Process OmniDeck -ErrorAction SilentlyContinue | Wait-Process
Start-Sleep 3
if(Get-Process OmniDeck -ErrorAction SilentlyContinue){ 'OmniDeck reaberto; nada instalado'; exit 2 }
$b="$r\backup\cartas-antes-$n"
if(!(Test-Path $b)){
  foreach($l in Get-ChildItem "$r\build\Data\locales" -Directory){ [void](New-Item -ItemType Directory -Force "$b\locales\$($l.Name)"); foreach($f in 'cards.cdb','strings.conf'){ if(Test-Path "$($l.FullName)\$f"){ Copy-Item "$($l.FullName)\$f" "$b\locales\$($l.Name)\$f" } } }
  Copy-Item "$r\build\Data\script.zip" "$b\script.zip"
}
Copy-Item "$p\Data\*" "$r\build\Data" -Recurse -Force
Copy-Item "$p\script.zip" "$r\build\Data\script.zip" -Force
foreach($f in Get-ChildItem "$p\Data" -Recurse -File){ $d=$f.FullName.Replace("$p\Data","$r\build\Data"); if((Get-FileHash $f.FullName).Hash -ne (Get-FileHash $d).Hash){ throw "diferente: $d" } }
robocopy "$r\build-next\OmniDeck_Data" "$r\build\OmniDeck_Data" /E /NFL /NDL /NJH /NJS /NP | Out-Null
if($LASTEXITCODE -ge 8){ throw "robocopy $LASTEXITCODE" }
"instalado: cartas novas e build-$n"
exit 0
