# Testa o instalador com um jogo de mentira, em uma pasta temporaria. Nao toca no jogo nem na publicacao de verdade.
$ErrorActionPreference='Stop'
$t=Join-Path $env:TEMP 'omnideck-teste-instalador'; if(Test-Path $t){ Remove-Item $t -Recurse -Force }
$pub="$env:TEMP\omnideck-publicador\bin\Publicador.exe"; $setup="$env:TEMP\omnideck-instalador\bin\OmniDeck-Setup.exe"
$o="$t\origem"; $s="$t\servidor"; $j="$t\jogo"; $falhas=0
New-Item -ItemType Directory "$o\Dados\sub","$t\ini" | Out-Null
function Ver($nome,[bool]$ok,$det=''){ if(-not $ok){ $script:falhas++ }; "$(if($ok){'OK   '}else{'FALHA'}) $nome $det" }
function Correr([string[]]$a){ $a=$a | ForEach-Object { if($_ -match ' '){ "`"$_`"" } else { $_ } }; (Start-Process $setup -ArgumentList $a -PassThru -Wait).ExitCode }
function Instalar([string[]]$mais=@()){ Correr (@('--silencioso','--pasta',$j,'--fonte',$s)+$mais) }
function Montar($n){ & $pub montar $n $s "$t\origens.txt" }
function Igual { $r=$true; Get-ChildItem $o -Recurse -File | ForEach-Object { $d=$_.FullName.Replace($o,$j); if(-not (Test-Path -LiteralPath $d) -or (Get-FileHash -LiteralPath $d).Hash -ne (Get-FileHash -LiteralPath $_.FullName).Hash){ $r=$false } }; $r }
$a=New-Object Random 7
$g=New-Object byte[] (30MB); $a.NextBytes($g); [IO.File]::WriteAllBytes("$o\grande.bin",$g)
[IO.File]::WriteAllText("$o\OmniDeck.exe",'nao e um programa'); [IO.File]::WriteAllText("$o\vazio.txt",'')
1..60 | ForEach-Object { $b=New-Object byte[] ($a.Next(10,90000)); $a.NextBytes($b); [IO.File]::WriteAllBytes("$o\Dados\sub\carta $_ ★.jpg",$b) }
[IO.File]::WriteAllText("$o\Dados\sai.txt",'sai na versao 2'); [IO.File]::WriteAllText("$o\Dados\igual1.txt",'mesmo texto'); [IO.File]::WriteAllText("$o\Dados\igual2.txt",'mesmo texto')
[IO.File]::WriteAllText("$t\ini\ajustes.json",'padrao')
[IO.File]::WriteAllText("$t\origens.txt","A|$o|.|`nI|$t\ini\ajustes.json|Dados/ajustes.json|`nA|$setup|OmniDeck-Atualizador.exe|`n")

Montar 1; Ver 'versao 1 publicada' ($LASTEXITCODE -eq 0)
Ver 'instala' ((Instalar) -eq 0 -and (Igual) -and (Get-Content "$j\Dados\ajustes.json") -eq 'padrao')
# O jogador joga
New-Item -ItemType Directory "$j\Deck" | Out-Null; 'meu deck' | Set-Content "$j\Deck\meu.ydk"; 'meu ajuste' | Set-Content "$j\Dados\ajustes.json"; 'x' | Add-Content "$j\Dados\igual1.txt"
Ver 'sem versao nova nao mexe em nada' ((Instalar) -eq 0 -and (Get-Content "$j\Dados\ajustes.json") -eq 'meu ajuste')
# Versao 2: insere 1 KB no meio do arquivo grande, troca um, tira outro, traz outro
$n=New-Object byte[] ($g.Length+1024); [Array]::Copy($g,0,$n,0,9MB); [Array]::Copy($g,9MB,$n,9MB+1024,$g.Length-9MB); [IO.File]::WriteAllBytes("$o\grande.bin",$n)
Remove-Item "$o\Dados\sai.txt"; [IO.File]::WriteAllText("$o\Dados\novo.txt",'novo'); [IO.File]::WriteAllText("$t\ini\ajustes.json",'padrao 2')
Montar 2
$peso=(Get-ChildItem "$s\pacote-0002-*.omni" | Measure-Object Length -Sum).Sum
Ver 'so o que mudou vai para o pacote novo' ($peso -lt 9MB) "$([int]($peso/1KB)) KB de 30 MB"
# Pacote estragado no caminho: nada pode mudar
$pc=(Get-ChildItem "$s\pacote-0002-*.omni")[0].FullName; $bom=[IO.File]::ReadAllBytes($pc); $ruim=$bom.Clone(); $ruim[100]=$ruim[100] -bxor 255; [IO.File]::WriteAllBytes($pc,$ruim)
Ver 'pacote estragado nao instala' ((Instalar) -eq 1 -and (Test-Path "$j\Dados\sai.txt") -and (Get-Item "$j\grande.bin").Length -eq $g.Length)
[IO.File]::WriteAllBytes($pc,$bom)
Ver 'atualiza depois da falha' ((Instalar) -eq 0 -and (Igual))
Ver 'tira o que saiu do jogo' (-not (Test-Path "$j\Dados\sai.txt"))
Ver 'deck e ajuste do jogador continuam' ((Get-Content "$j\Deck\meu.ydk") -eq 'meu deck' -and (Get-Content "$j\Dados\ajustes.json") -eq 'meu ajuste')
Ver 'nao deixa sobra' (-not (Test-Path "$j\.omnideck\novo") -and -not (Test-Path "$j\.omnideck\nova.gz"))
# Atualizador trocando a si mesmo, rodando de dentro da pasta
[IO.File]::WriteAllText("$o\Dados\novo.txt",'novo 3'); $e2="$t\setup2.exe"; Copy-Item $setup $e2; $f=[IO.File]::Open($e2,'Append'); $f.WriteByte(0); $f.Close()
(Get-Content "$t\origens.txt" -Raw).Replace($setup,$e2) | Set-Content "$t\origens.txt" -NoNewline -Encoding UTF8
Montar 3
$c=(Start-Process "$j\OmniDeck-Atualizador.exe" -ArgumentList '--silencioso','--fonte',$s -PassThru -Wait).ExitCode
Ver 'o atualizador troca a si mesmo' ($c -eq 0 -and (Igual) -and (Get-FileHash "$j\OmniDeck-Atualizador.exe").Hash -eq (Get-FileHash $e2).Hash)
# Derrubado no meio
$b=New-Object byte[] (500MB); $a.NextBytes($b); [IO.File]::WriteAllBytes("$o\grande2.bin",$b); Montar 4
$quedas=0
foreach($ms in 250,400,600,800,1000){ $p=Start-Process $setup -ArgumentList '--silencioso','--pasta',$j,'--fonte',$s -PassThru; if(-not $p.WaitForExit($ms)){ try { $p.Kill(); $quedas++ } catch { }; $p.WaitForExit() } }
Ver 'termina depois de ser derrubado' ($quedas -ge 2 -and (Instalar) -eq 0 -and (Igual)) "$quedas quedas"
# Queda no meio da troca: metade ja trocada, sem servidor
[IO.File]::WriteAllText("$o\Dados\novo.txt",'novo 5'); [IO.File]::WriteAllText("$o\Dados\outro.txt",'outro'); Montar 5
$l=(Get-Content "$s\versao.txt")[2]; Copy-Item "$s\$l" "$j\.omnideck\nova.gz"; New-Item -ItemType Directory "$j\.omnideck\novo\Dados" -Force | Out-Null
Copy-Item "$o\Dados\novo.txt" "$j\.omnideck\novo\Dados\novo.txt"; Copy-Item "$o\Dados\outro.txt" "$j\Dados\outro.txt"; '5' | Set-Content "$j\.omnideck\trocar"
Rename-Item $s 'fora'
Ver 'troca interrompida termina sem servidor' ((Instalar) -eq 1 -and (Igual) -and -not (Test-Path "$j\.omnideck\trocar"))
Rename-Item "$t\fora" 'servidor'
# Conserto
[IO.File]::WriteAllText("$j\Dados\igual2.txt",'mesmo textX'); Ver 'reparar conserta arquivo alterado' ((Instalar @('--reparar')) -eq 0 -and (Igual))
# Assinatura
$v=Get-Content "$s\versao.txt"; $v2=$v.Clone(); $v2[1]='99'; [IO.File]::WriteAllText("$s\versao.txt",($v2 -join "`n")+"`n")
Ver 'aviso adulterado e recusado' ((Instalar) -eq 1 -and (Igual))
[IO.File]::WriteAllText("$s\versao.txt",($v -join "`n")+"`n")
# Pasta de outra coisa
New-Item -ItemType Directory "$t\alheia" | Out-Null; 'x' | Set-Content "$t\alheia\foto.txt"
Ver 'recusa pasta com arquivos de outra coisa' ((Correr @('--silencioso','--pasta',"$t\alheia",'--fonte',$s)) -eq 1 -and (Get-Content "$t\alheia\foto.txt") -eq 'x')
Ver 'recusa publicar versao repetida' $($ErrorActionPreference='Continue'; & $pub montar 5 $s "$t\origens.txt" 2>$null; $LASTEXITCODE -eq 1)
$ErrorActionPreference='Stop'
# Atualizacao pedida pelo jogo: baixa sem mexer no que esta em uso e troca depois que ele fecha
function PeloJogo([string]$mais=''){ $i=New-Object Diagnostics.ProcessStartInfo "$j\OmniDeck-Atualizador.exe","--jogo --fonte `"$s`" $mais"; $i.UseShellExecute=$false; $i.RedirectStandardOutput=$true; $i.StandardOutputEncoding=[Text.Encoding]::UTF8; $p=[Diagnostics.Process]::Start($i); $r=$p.StandardOutput.ReadToEnd(); $p.WaitForExit(); $r.Trim() -split "`r?`n" }
$r=@(PeloJogo); Ver 'jogo: sem versao nova' ($r.Count -eq 1 -and $r[0] -eq 'NADA') "$r"
$b=New-Object byte[] (90MB); $a.NextBytes($b); [IO.File]::WriteAllBytes("$o\grande3.bin",$b); [IO.File]::WriteAllText("$o\Dados\novo.txt",'novo 6'); Montar 6
$antes=(Get-Content "$j\Dados\novo.txt")
$r=@(PeloJogo); Ver 'jogo: baixa contando o andamento' ($r[-1] -like 'PRONTO|*' -and @($r | Where-Object { $_ -like 'A|Baixando*' }).Count -ge 1) "$($r.Count) linhas, fim $($r[-1])"
Ver 'jogo: nada muda antes de fechar' ((Get-Content "$j\Dados\novo.txt") -eq $antes -and -not (Test-Path "$j\grande3.bin"))
$r=@(PeloJogo); Ver 'jogo: ja baixado nao baixa de novo' ($r.Count -eq 1 -and $r[0] -like 'PRONTO|*')
$c=(Start-Process "$j\OmniDeck-Atualizador.exe" -ArgumentList '--trocar','--sem-abrir','--teste','--fonte',$s -PassThru -Wait).ExitCode
Ver 'jogo: troca depois de fechar' ($c -eq 0 -and (Igual) -and -not (Test-Path "$j\.omnideck\trocar"))
# O jogo fecha no meio do download: para e continua depois
$b=New-Object byte[] (500MB); $a.NextBytes($b); [IO.File]::WriteAllBytes("$o\grande4.bin",$b); Montar 7
$pai=Start-Process powershell -ArgumentList '-NoProfile','-Command','exit' -WindowStyle Hidden -PassThru; $pai.WaitForExit()
$r=@(PeloJogo "--pai $($pai.Id)"); Ver 'jogo: fechou, o download para sozinho' ($r[-1] -notlike 'PRONTO*' -and -not (Test-Path "$j\.omnideck\trocar")) "$($r[-1])"
$r=@(PeloJogo); $c=(Start-Process "$j\OmniDeck-Atualizador.exe" -ArgumentList '--trocar','--sem-abrir','--teste','--fonte',$s -PassThru -Wait).ExitCode
Ver 'jogo: continua de onde parou' ($r[-1] -like 'PRONTO|*' -and $c -eq 0 -and (Igual))
Rename-Item $s 'fora'; $r=@(PeloJogo); Ver 'jogo: sem servidor avisa e nao trava' ($r[-1] -like 'ERRO|*') "$($r[-1])"; Rename-Item "$t\fora" 'servidor'
# Desinstalar
$c=(Start-Process "$j\OmniDeck-Atualizador.exe" -ArgumentList '--silencioso','--desinstalar' -PassThru -Wait).ExitCode; Start-Sleep 4
$resto=(Get-ChildItem $j -Recurse -File -Force | ForEach-Object Name | Sort-Object) -join ','
Ver 'desinstala e guarda o que e do jogador' ($c -eq 0 -and $resto -eq 'ajustes.json,meu.ydk') $resto
Remove-Item $t -Recurse -Force
"$falhas falha(s)"; exit $falhas
