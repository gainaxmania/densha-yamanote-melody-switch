# Builds the melody switch patch from your own game dump and your own melody files. See README.md.
#   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -RomFs D:\dump\romfs
param(
  [Parameter(Mandatory = $true)][string]$RomFs,              # dumped romfs folder of 0100BC501355A000 (only read)
  [string]$Melodies,  # default: melodies folder next to this script;             # 10201.wav ... 10248.wav, see melodies.csv
  [string]$VGAudio,   # default: VGAudioCli.exe next to this script;        # https://github.com/Thealexbarney/VGAudio/releases
  [string]$Out,       # default: out folder next to this script
  [switch]$NoNormalize                                       # keep the volume of the wav files as it is
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; if (-not $Melodies) { $Melodies = "$here\melodies" }; if (-not $VGAudio) { $VGAudio = "$here\VGAudioCli.exe" }; if (-not $Out) { $Out = "$here\out" }
$RomFs, $Melodies, $VGAudio, $Out = $RomFs, $Melodies, $VGAudio, $Out | ForEach-Object { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($_) }
$work = "$Out\work"; $content = "$RomFs\DgocGame\Content"; $gamePak = "$content\Paks\pakchunk1-Switch.pak"; $gameAcb = "$content\Sound\std_se.acb"
foreach ($f in $gamePak, $gameAcb) { if (-not (Test-Path -LiteralPath $f)) { throw "Not found: $f  (-RomFs must be the folder that contains DgocGame)" } }
if (-not (Test-Path -LiteralPath $VGAudio)) { throw "Not found: $VGAudio  (download VGAudioCli.exe, see README.md)" }
$wavs = @(Get-ChildItem -LiteralPath $Melodies -Filter *.wav -ErrorAction SilentlyContinue | Where-Object { $_.BaseName -match '^102(0[1-9]|[1-3]\d|4[0-8])$' } | Sort-Object Name); if (-not $wavs) { throw "No melodies (10201.wav ... 10248.wav) in $Melodies" }
$use = "using System; using System.Collections.Generic; using System.IO; using System.IO.Compression; using System.Security.Cryptography; using System.Text;`n"
$code = foreach ($n in 'AcbBuilder', 'Melody', 'DTInspect', 'PakRead', 'PakBuildMulti', 'AssetNames', 'AssetEdit', 'Aud') { (Get-Content "$here\src\$n.cs" -Raw -Encoding UTF8) -replace '(?m)^using [^;(]+;( using [^;(]+;)*', '' }
Add-Type -TypeDefinition ($use + ($code -join "`n")) -WarningAction SilentlyContinue
if (Test-Path "$work") { Remove-Item "$work" -Recurse -Force }; [void](New-Item -ItemType Directory -Force "$work\hca", "$work\wav", "$work\game", "$work\pak")
function Invoke-Quiet([scriptblock]$b) { $qOut = [Console]::Out; $qSw = New-Object IO.StringWriter; [Console]::SetOut($qSw); try { [void](& $b) } finally { [Console]::SetOut($qOut) }; $qSw.ToString() }
function Read-Table($ua) { $h = @{}; foreach ($l in (Invoke-Quiet { [DTInspect]::Main(@($ua)) }) -split "`n") { if ($l -match 'ROW \[(.+?)\].*StationMelody=(\d+)@(\d+)') { $h[$matches[1]] = @([int]$matches[2], [int]$matches[3]) } }; $h }
# --- melodies: 16-bit wav, 44.1 or 22.05 kHz -> mono 44.1 kHz, same loudness -> HCA
$have = @{}
foreach ($w in $wavs) { $x = [Aud]::To44100([Aud]::Load($w.FullName)); [Aud]::Fs = 44100; if (-not $NoNormalize) { $x = [Aud]::Normalize($x, -14.0, -1.0) }
  $f = "$work\wav\$($w.Name)"; [Aud]::Save($f, $x); $r = & $VGAudio -c --no-loop $f "$work\hca\$($w.BaseName).hca"; if ($LASTEXITCODE -ne 0) { throw "VGAudio failed on $($w.Name): $r" }; $have[[int]$w.BaseName] = 1; '{0}  {1,5:N1} s  {2:N1} LUFS' -f $w.Name, ($x.Length / 44100), [Aud]::Lufs($x) }
[MelodyAcb]::Build($gameAcb, "$work\hca", "$work\std_se.acb")
# --- game assets from the dump
$SG = 'DgocGame\Content\DgocBlueprints\Common\SaveGame\DgocSaveGameHandler'; $SC = 'DgocGame\Content\DgocBlueprints\OutGame\Option\Widgets\Children\WI_Option_SoundConfig'
$ML = 'DgocGame\Content\Blueprints\LaunchProduction\Sound\LaunchProductionSound_Melody'; $DT = 'DgocGame\Content\DataTables\LaunchProduction\LaunchProductionAnnounce'
$known = Import-Csv "$here\src\original_sha1.csv"; $p = New-Object Pak $gamePak
foreach ($a in $SG, $SC, $ML, $DT) { foreach ($e in '.uasset', '.uexp') { $n = ($a + $e).Replace('\', '/'); $m = @($p.E | Where-Object { $p.Full($_) -eq $n }); if ($m.Count -ne 1) { throw "not in the game pak: $n" }
  $f = "$work\game\$a$e"; [void](New-Item -ItemType Directory -Force (Split-Path $f)); [IO.File]::WriteAllBytes($f, [byte[]]$p.Get($m[0])); $h = (Get-FileHash $f -Algorithm SHA1).Hash
  if ($h -ne ($known | Where-Object File -eq $n).Sha1) { throw "different game version: $n" } } }
foreach ($e in 'uasset', 'uexp') { [MelodyAcb]::Delta("$work\game\$ML.$e", "$here\src\melody.$e.delta", "$work\melody.$e") }
$label = [string[]]@('発車メロディ　◀ 過去 ▶', '発車メロディ　◀ 現在 ▶', '発車メロディ　　 過去', '発車メロディ　　 現在')
[MelodySwitch]::Handler("$work\game\$SG.uasset", "$work\pak\$SG.uasset"); [MelodySwitch]::Melody("$work\melody.uasset", "$work\pak\$ML.uasset"); [MelodySwitch]::Screen("$work\game\$SC.uasset", "$work\pak\$SC.uasset", $label)
# --- station table: past + current * 65536, or one plain number when both are the same. A missing melody is replaced by the other era, then by the bell (25).
[void](New-Item -ItemType Directory -Force (Split-Path "$work\pak\$DT")); foreach ($e in '.uasset', '.uexp') { Copy-Item "$work\game\$DT$e" "$work\pak\$DT$e" }
$tab = Read-Table "$work\pak\$DT.uasset"; $bin = [IO.File]::ReadAllBytes("$work\pak\$DT.uexp"); $want = @{}; $lost = @{}; $sw = 0; $bell = 0
foreach ($m in Import-Csv "$here\station_map.csv" -Encoding UTF8) { $v = foreach ($c in [int]$m.Past, [int]$m.Current) { if ($c -ne 25 -and -not $have[$c]) { $lost[$c] = 1; 25 } else { $c } }; $old = $v[0]; $new = $v[1]
  if ($old -eq 25) { $old = $new }; if ($new -eq 25) { $new = $old }; if ($old -ne $new) { $sw++; $old += 65536 * $new } elseif ($old -eq 25) { $bell++ }
  if (-not $tab.ContainsKey($m.Row)) { throw "station_map.csv: unknown row $($m.Row)" }; $want[$m.Row] = $old; [BitConverter]::GetBytes([int]$old).CopyTo($bin, $tab[$m.Row][0]) }
[IO.File]::WriteAllBytes("$work\pak\$DT.uexp", $bin); $got = Read-Table "$work\pak\$DT.uasset"; foreach ($r in $want.Keys) { if ($got[$r][1] -ne $want[$r]) { throw "row $r" } }
"stations: $sw rows follow the setting, $($want.Count - $sw - $bell) always the same melody, $bell keep the bell"; if ($lost.Count) { Write-Warning "missing melodies: $(($lost.Keys | Sort-Object) -join ', ')" }
# --- output folder
$rf = "$Out\atmosphere\contents\0100BC501355A000\romfs\DgocGame\Content"; [void](New-Item -ItemType Directory -Force "$rf\Paks", "$rf\Sound"); $pak = "$rf\Paks\pakchunk1-Switch_99_P.pak"
[void](Invoke-Quiet { [PakBuildMulti]::Main(@("$work\pak", $pak)) }); Copy-Item "$work\std_se.acb" "$rf\Sound\std_se.acb" -Force
$q = New-Object Pak $pak; if ($q.E.Count -ne 8 -or $q.Info -notmatch 'indexSha=True') { throw 'pak index' }
foreach ($e in $q.E) { if ([Convert]::ToBase64String([byte[]]$q.Get($e)) -cne [Convert]::ToBase64String([IO.File]::ReadAllBytes("$work\pak\" + $q.Full($e).Replace('/', '\')))) { throw "pak content $($e.Name)" } }
Remove-Item "$work" -Recurse -Force
"Done. Copy this folder to the root of the SD card: $Out\atmosphere"
