##################################################################################################
# build.ps1 - builds the shipping unpasm with the .NET Framework's own C# compiler (no SDK needed):
#   ..\dist\unpasm.exe and ..\dist\Recovered Data\ (README.txt and Script Includes\ from "Recovered Data" here; its
#   Worlds\ and Tables\ are downloaded by unpasm.exe at runtime from their GitHub repository: DataDownload.cs).
##################################################################################################
$ErrorActionPreference = 'Stop'
$Here = Split-Path -Parent $MyInvocation.MyCommand.Path
$Dist = Join-Path (Split-Path -Parent $Here) 'dist'
$Csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $Csc)) { throw "No C# compiler at $Csc" }
New-Item -ItemType Directory -Force $Dist | Out-Null
$Sources = Get-ChildItem $Here -Filter *.cs | ForEach-Object { $_.FullName }
& $Csc /nologo /optimize+ /unsafe /platform:x64 /target:exe /nowarn:0675 /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/out:$(Join-Path $Dist 'unpasm.exe')" $Sources
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
$Data = Join-Path $Dist 'Recovered Data'
if (Test-Path $Data) { Remove-Item -Recurse -Force $Data }
New-Item -ItemType Directory -Force $Data | Out-Null
Copy-Item (Join-Path $Here 'Recovered Data\README.txt') $Data
Copy-Item -Recurse (Join-Path $Here 'Recovered Data\Script Includes') $Data
Write-Host "built $Dist\unpasm.exe and $Data"
