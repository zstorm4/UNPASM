##################################################################################################
# build.ps1 - builds both programs from this one tree with the .NET Framework's own C# compiler (no SDK needed):
#   unpasm.exe   core\ + unpasm\                    the master back into pasm's local folder (the five steps)
#   lmtools.exe  core\ + lmtools\, LMTOOLS defined  every command of the development unpasm: the extraction
#                                                   steps, the lightmap simulator and fitter, the checks
# with the repository's README.md and run_unpasm.bat / .ps1 (a menu: unpasm only, unpasm and rebuild, rebuild only), into ..\dist (or -OutDir <folder>, so that a test build never overwrites dist), with dist\Recovered Data\ (README.txt
# and Script Includes\ from "Recovered Data" here; its Worlds\ and Tables\ are downloaded by unpasm.exe at runtime from
# their GitHub repository: DataDownload.cs).  lmtools reads its data beside lmtools.exe, as the development tool did:
# Recovered\, pasmlayout.csv, lmpass.csv, lmtexel.csv, standins.csv, small_include\ (core\DataFiles.cs).
#
#   powershell -ExecutionPolicy Bypass -File src\build.ps1 [-OutDir <folder>]
##################################################################################################
param( [string]$OutDir )
$ErrorActionPreference = 'Stop'
$Here = Split-Path -Parent $MyInvocation.MyCommand.Path
$Dist = if ($OutDir) { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath( $OutDir ) } else { Join-Path (Split-Path -Parent $Here) 'dist' }
$Csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $Csc)) { throw "No C# compiler at $Csc" }
New-Item -ItemType Directory -Force $Dist | Out-Null
$Core = Get-ChildItem (Join-Path $Here 'core') -Filter *.cs | ForEach-Object { $_.FullName }
$Main = Get-ChildItem (Join-Path $Here 'unpasm') -Filter *.cs | ForEach-Object { $_.FullName }
$LmTools = Get-ChildItem (Join-Path $Here 'lmtools') -Filter *.cs | ForEach-Object { $_.FullName }
$Flags = @( '/nologo', '/optimize+', '/unsafe', '/platform:x64', '/target:exe', '/nowarn:0675', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll' )
& $Csc @Flags "/out:$(Join-Path $Dist 'unpasm.exe')" $Core $Main
if ($LASTEXITCODE -ne 0) { throw "csc failed on unpasm.exe ($LASTEXITCODE)" }
& $Csc @Flags '/define:LMTOOLS' "/out:$(Join-Path $Dist 'lmtools.exe')" $Core $LmTools
if ($LASTEXITCODE -ne 0) { throw "csc failed on lmtools.exe ($LASTEXITCODE)" }
# The searches' own source, as one hash: what lmtools meshes --listcache keeps is for these alone (core\ListCache.cs)...
$Search = 'NvStrip.cs', 'StripInvert.cs', 'StripAnneal.cs', 'FirstUseClimb.cs', 'SiblingColl.cs', 'StripSim.cs', 'FixedMath.cs', 'ListCache.cs' | ForEach-Object { (Get-FileHash (Join-Path $Here "core\$_") -Algorithm SHA1).Hash }
Set-Content -Path (Join-Path $Dist 'searchhash.txt') -Value ($Search -join '-') -Encoding ascii
$Data = Join-Path $Dist 'Recovered Data'
if (Test-Path $Data) { Remove-Item -Recurse -Force $Data }
New-Item -ItemType Directory -Force $Data | Out-Null
Copy-Item (Join-Path $Here 'Recovered Data\README.txt') $Data
Copy-Item -Recurse (Join-Path $Here 'Recovered Data\Script Includes') $Data
Copy-Item (Join-Path (Split-Path -Parent $Here) 'README.md') $Dist
Copy-Item (Join-Path $Here 'run_unpasm.bat'), (Join-Path $Here 'run_unpasm.ps1') $Dist
Write-Host "built $Dist\unpasm.exe, $Dist\lmtools.exe $Data, README.md and run_unpasm.bat / .ps1"
