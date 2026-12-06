param([switch]$Stable)
$ErrorActionPreference='Stop'
$workspace=Split-Path -Parent $PSScriptRoot
Push-Location $workspace
try {
  $refs=@('/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.Runtime.Serialization.dll','/r:System.Net.Http.dll','/r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll','/r:outputs\rune_manager_release\Donnees\Tesseract.dll')
  $refs+=Get-ChildItem 'C:\Windows\System32\WinMetadata' -Filter '*.winmd'|ForEach-Object {'/r:'+$_.FullName}
  foreach($name in @('System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.ObjectModel')){$refs+=Get-ChildItem ('C:\Windows\Microsoft.NET\assembly\GAC_MSIL\'+$name) -Recurse -Filter '*.dll'|ForEach-Object {'/r:'+$_.FullName}}
  $src=@('Loc','RuneManagerApp','RuneEngine','RuneEnhancements','WorldBossOptimizer','RtaDraftAdvisor','RtaMetaRefresh','RtaPoolTracker','RtaBuildOptimizer','RtaTargetEditor','RtaPeekName','ScreenCaptureLens','SwGameCodes')|ForEach-Object {'rune_manager_app\'+$_+'.cs'}
      $src+='rune_manager_app\WorldBossStableBridge.cs'
  $src+='rune_manager_app\PresetMenus.cs'
  $src+='rune_manager_app\PremiumRuneArt.cs'
  $src+='rune_manager_app\Accel.cs'
  $src+='rune_manager_app\ShellLayout.cs'
  $src+='rune_manager_app\RuneCardBoard.cs'
  $src+='rune_manager_app\PvpTeamsForm.cs'
  $src+='rune_manager_app\CairosTeamsForm.cs'
  $src+='rune_manager_app\KeepAverageForm.cs'
  $src+='rune_manager_app\TutorialTour.cs'
  $src+='rune_manager_app\Perf.cs'
  $src+='rune_manager_app\RuneEngineCache.cs'
  $src+='rune_manager_app\TeamCard.cs'
  $src+='rune_manager_app\NavStyle.cs'
  $src+='rune_manager_app\SkillUp5.cs'
  $src+='rune_manager_app\ElementFilter.cs'
  $src+='rune_manager_app\ArtifactEngine.cs'
  $src+='rune_manager_app\ArtifactUI.cs'
  $src+='rune_manager_app\ArtifactCardBoard.cs'
  $refs+=Get-ChildItem 'rune_manager_app\assets\runes\detailed-v1' -Filter 'glyph-*.png'|ForEach-Object {'/resource:'+$_.FullName+',RuneArt.'+$_.Name}
  $refs+=Get-ChildItem 'rune_manager_app\assets\elements' -Filter '*.png'|ForEach-Object {'/resource:'+$_.FullName+',ElementIcon.'+$_.Name}
  $refs+='/resource:'+(Resolve-Path 'rune_manager_app\assets\artifacts\artifact-data.json').Path+',ArtifactData.json'
  $refs+=Get-ChildItem 'rune_manager_app\assets\artifacts\icons' -Filter '*.png'|ForEach-Object {'/resource:'+$_.FullName+',ArtifactIcon.'+$_.Name}
  $flavor=if($Stable){@('/define:WORLD_BOSS_STABLE','/out:outputs\Rune_Manager_Principal_Update.exe')}else{@('/out:outputs\Rune_Manager_Modern_Core_Test.exe')}
  # Icone embarquee dans l'exe (barre des taches / raccourci / explorateur avant meme
  # le lancement). Sans /win32icon, seule l'icone de fenetre a l'execution (Icon=LoadAppIcon())
  # est correcte ; le fichier .exe lui-meme reste generique tant qu'il n'est pas ouvert.
  $icon='/win32icon:rune_manager_app\assets\app_icon.ico'
  & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /optimize+ /codepage:65001 /target:winexe $icon $flavor $refs $src
  if($LASTEXITCODE -ne 0){throw 'Compilation application failed'}
  & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /optimize+ /codepage:65001 /target:exe /main:RuneUpdateRegressionTest /out:outputs\RuneUpdateRegressionTest.exe $refs $src rune_manager_app\RuneUpdateRegressionTest.cs
  if($LASTEXITCODE -ne 0){throw 'Compilation tests failed'}
  if($Stable){
    $upd=@('/out:outputs\Rune_Manager_Update.exe','/resource:outputs\Rune_Manager_Principal_Update.exe,Payload.Core')
    if(Test-Path 'outputs\rta-publish\season38.json'){$upd+='/resource:outputs\rta-publish\season38.json,Payload.Season'}
    if(Test-Path 'outputs\rta-publish\rta-meta-top300.json'){$upd+='/resource:outputs\rta-publish\rta-meta-top300.json,Payload.Meta'}
    if(Test-Path 'outputs\rta-publish\catalog.json'){$upd+='/resource:outputs\rta-publish\catalog.json,Payload.Catalog'}
    if(Test-Path 'outputs\rta-publish\monster-icons.pack'){$upd+='/resource:outputs\rta-publish\monster-icons.pack,Payload.Icons'}
    if(Test-Path 'outputs\rta-publish\teams.json'){$upd+='/resource:outputs\rta-publish\teams.json,Payload.Teams'}
    if(Test-Path 'outputs\rta-publish\cairos.json'){$upd+='/resource:outputs\rta-publish\cairos.json,Payload.Cairos'}
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /optimize+ /codepage:65001 /target:winexe $icon $upd rune_manager_app\RuneManagerUpdater.cs
    if($LASTEXITCODE -ne 0){throw 'Compilation updater failed'}
  }
} finally {Pop-Location}
