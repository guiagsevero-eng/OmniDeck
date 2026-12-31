# Compila em build-next. Uso: build.ps1 <numero>
param([int]$n)
if(Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { -not $_.HasExited }){ 'Unity em execucao; abortado'; exit 2 }
$r='D:\Games\OmniDeck'; $env:OMNIDECK_BUILD_DIR="$r\build-next"; $l="$r\logs\build-$n.log"; $t=Get-Date
$p=Start-Process 'C:\Program Files\Unity\Hub\Editor\6000.3.31f1\Editor\Unity.exe' -ArgumentList '-batchmode','-nographics','-quit','-projectPath',"$r\src",'-buildTarget','StandaloneWindows64','-executeMethod','OmniDeck.EditorTools.OmniDeckBuild.BuildWindows','-logFile',$l -PassThru -Wait
"build-$n exit $($p.ExitCode) em $([int]((Get-Date)-$t).TotalSeconds)s"
Select-String $l -Pattern 'error CS|\[OmniDeck\] Build|InvalidOperationException|Shader error' | ForEach-Object Line | Select-Object -Unique -First 15
exit $p.ExitCode
