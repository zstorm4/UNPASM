# run_unpasm.ps1 - unpasm, the easy way. Double-click run_unpasm.bat and pick one:
#   1  Unpasm only        an mst into a folder of pasm's input files
#   2  Unpasm and rebuild the same, then pasm compiles that folder into a new mst, checked against the mst you started from
#   3  Rebuild only       pasm compiles a folder unpasm already wrote, and the check
# It asks for the Xbox mst, a GameCube mst (optional: it adds we16multi16, the world only the EUR / GER / FR discs have), the
# output folder and pasm, each with a default that Enter takes.
# Without the menu: run_unpasm.bat -Mode unpasm|rebuild|repasm [-Mst <xbox mst>] [-GcMst <gc mst>|none] [-Out <folder>]
#                   [-Pasm <pasm.exe>] [-AsGiven] [-Yes]
# Every default is in this folder (or its retail\ and pasm\ folders). A rebuild needs pasm set up once first (README.md,
# "pasm's settings"), and closed.

param(
	[ValidateSet( '', 'unpasm', 'rebuild', 'repasm' )][string]$Mode = '',
	[string]$Mst = '',		# the Xbox mst to unpasm (and to check the rebuild against)
	[string]$GcMst = '',	# a GameCube mst for its own worlds (we16multi16); "none" for no GameCube mst
	[string]$Out = '',		# unpasm's output folder
	[string]$Pasm = '',		# pasm.exe: its patched copy pasm_intel.exe compiles (made beside it if missing)
	[switch]$AsGiven,		# compile with -Pasm itself, not its patched copy
	[switch]$Yes			# no questions: defaults taken, a folder that is not empty accepted, the build started
)

$ErrorActionPreference = 'Continue'	# unpasm's own messages on stderr must not stop the script...
$Root = $PSScriptRoot

function Write-Step( [string]$s ) {
	Write-Host ''
	Write-Host ( '==== {0}  {1}' -f ( Get-Date -Format 'MM/dd HH:mm' ), $s ) -ForegroundColor Cyan
}

function Stop-Run( [string]$s ) {
	Write-Host ''
	Write-Host "STOPPED: $s" -ForegroundColor Red
	exit 1
}

# A question with a default (Enter takes it); -Yes takes it without asking...
function Read-Answer( [string]$Question, [string]$Default ) {
	if( $Yes ) { return $Default }
	$a = Read-Host ( $( if( $Default ) { "$Question [Enter = $Default]" } else { $Question } ) )
	if( $a.Trim() -eq '' ) { return $Default }
	return $a.Trim().Trim( '"' )
}

function Confirm-Step( [string]$Question ) {
	if( $Yes ) { return $true }
	return ( Read-Host "$Question (y/n)" ).Trim().ToLower().StartsWith( 'y' )
}

function Find-First( [string[]]$Paths ) {
	foreach( $p in $Paths ) { if( $p -and ( Test-Path -LiteralPath $p ) ) { return ( Resolve-Path -LiteralPath $p ).Path } }
	return ''
}

# pasm's folders, read from unpasm build --check's lines...
function Read-PasmFolders( [string[]]$Lines ) {
	$f = @{}
	foreach( $l in $Lines ) {
		if( $l -match "^pasm's local:\s+(.+?) \(the output is copied there first\)" ) { $f.Local = $Matches[1] }
		elseif( $l -match '^Mst:\s+(.+?)( \(.*\))?$' ) { $f.Mst = $Matches[1] }
		elseif( $l -match '^Log:\s+(.+)$' ) { $f.Log = $Matches[1].Trim() }
	}
	return $f
}

$Unpasm = Find-First @( ( Join-Path $Root 'unpasm\unpasm.exe' ), ( Join-Path $Root 'unpasm.exe' ) )
if( -not $Unpasm ) { Stop-Run "no unpasm.exe in $Root or $Root\unpasm" }

# ---- What to do ----
if( -not $Mode ) {
	Write-Host ''
	Write-Host '  unpasm' -ForegroundColor Cyan
	Write-Host '  1  Unpasm only          an mst into a folder of pasm''s input files (about 5 minutes)'
	Write-Host '  2  Unpasm and rebuild   the same, then pasm compiles it into a new mst and unpasm checks it (about 3 hours more)'
	Write-Host '  3  Rebuild only         pasm compiles a folder unpasm already wrote, then the check'
	Write-Host '  Q  Quit'
	switch( ( Read-Host '  Pick 1, 2, 3 or Q' ).Trim().ToUpper() ) {
		'1' { $Mode = 'unpasm' }
		'2' { $Mode = 'rebuild' }
		'3' { $Mode = 'repasm' }
		default { exit 0 }
	}
}
$doUnpasm = $Mode -ne 'repasm'
$doBuild = $Mode -ne 'unpasm'

# ---- The msts, the output folder, pasm ----
# The msts in this folder or its retail\ folder: a name with "gc" in it is taken for the GameCube's...
$Msts = @( $Root, ( Join-Path $Root 'retail' ) | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Get-ChildItem -LiteralPath $_ -Filter '*.mst' -File } | ForEach-Object { $_.FullName } )
$defMst = Find-First @( $Msts | Where-Object { ( Split-Path -Leaf $_ ) -notmatch 'gc' } )
$q = if( $doUnpasm ) { 'Xbox mst to unpasm' } else { 'Xbox mst to check the rebuild against (type none for no check)' }
$Mst = if( $Mst ) { $Mst } else { Read-Answer $q $defMst }
if( $Mst -eq 'none' ) { $Mst = '' }
if( $doUnpasm -and -not $Mst ) { Stop-Run 'no Xbox mst given' }
if( $Mst -and -not ( Test-Path -LiteralPath $Mst -PathType Leaf ) ) { Stop-Run "no file $Mst" }
if( $Mst ) { $Mst = ( Resolve-Path -LiteralPath $Mst ).Path }

# A GameCube mst adds the worlds only it has (we16multi16 on the EUR / GER / FR discs), with their recovered data...
if( $doUnpasm ) {
	$defGc = Find-First @( $Msts | Where-Object { ( Split-Path -Leaf $_ ) -match 'gc' } )
	if( -not $defGc ) { $defGc = 'none' }
	$GcMst = if( $GcMst ) { $GcMst } else { Read-Answer 'GameCube mst (adds we16multi16; type none to skip)' $defGc }
	if( $GcMst -eq 'none' ) { $GcMst = '' }
	if( $GcMst -and -not ( Test-Path -LiteralPath $GcMst -PathType Leaf ) ) { Stop-Run "no file $GcMst" }
	if( $GcMst ) { $GcMst = ( Resolve-Path -LiteralPath $GcMst ).Path }
}

$defOut = Join-Path $Root 'unpasm_output'
$Out = if( $Out ) { $Out } else { Read-Answer $( if( $doUnpasm ) { 'Output folder' } else { 'The folder unpasm wrote' } ) $defOut }
$Out = [IO.Path]::GetFullPath( $Out ).TrimEnd( '\' )
if( -not $doUnpasm -and -not ( Test-Path -LiteralPath $Out ) ) { Stop-Run "no folder $Out" }

# Whether a pasm is the patched one: unpasm intelpasm adds the section .intlsse...
function Test-Patched( [string]$Exe ) {
	$b = [IO.File]::ReadAllBytes( $Exe )
	$head = [Text.Encoding]::ASCII.GetString( $b, 0, [Math]::Min( 4096, $b.Length ) )
	return $head.Contains( '.intlsse' )
}

if( $doBuild ) {
	$defPasm = Find-First @( ( Join-Path $Root 'pasm\pasm.exe' ), ( Join-Path $Root 'pasm.exe' ) )
	$Pasm = if( $Pasm ) { $Pasm } else { Read-Answer 'pasm.exe (the 2003 one; its patched copy compiles, the same on any CPU)' $defPasm }
	if( -not $Pasm -or -not ( Test-Path -LiteralPath $Pasm -PathType Leaf ) ) { Stop-Run "no file $Pasm" }
	$Pasm = ( Resolve-Path -LiteralPath $Pasm ).Path
	# The patched pasm compiles as an Intel CPU would, on any CPU: the same mst on Intel and AMD PCs...
	if( -not $AsGiven -and -not ( Test-Patched $Pasm ) ) {
		$patched = Join-Path ( Split-Path -Parent $Pasm ) 'pasm_intel.exe'
		if( -not ( ( Test-Path -LiteralPath $patched ) -and ( Test-Patched $patched ) ) ) {
			Write-Step "Making the patched pasm $patched from $Pasm"
			& $Unpasm intelpasm $Pasm $patched
			if( $LASTEXITCODE -ne 0 -or -not ( Test-Path -LiteralPath $patched ) ) { Stop-Run 'unpasm intelpasm failed (above): is it the 2003 pasm.exe?' }
		}
		$Pasm = $patched
	}
	# pasm's runtime: the Visual C++ 2002 libraries and Bink beside it, or on PATH...
	$pasmDir = Split-Path -Parent $Pasm
	foreach( $dll in 'MFC70.DLL', 'MSVCR70.dll', 'binkw32.dll' ) {
		$found = Test-Path -LiteralPath ( Join-Path $pasmDir $dll )
		foreach( $d in $env:PATH -split ';' ) { if( -not $found -and $d -and ( Test-Path -LiteralPath ( Join-Path $d $dll ) ) ) { $found = $true } }
		if( -not $found ) { Stop-Run "pasm needs $dll beside it in $pasmDir (or on PATH); it will not start without it" }
	}
}

Write-Host ''
Write-Host "  unpasm:     $Unpasm"
if( $Mst ) { Write-Host "  Xbox mst:   $Mst" }
if( $doUnpasm ) { Write-Host "  GameCube:   $( if( $GcMst ) { $GcMst } else { '(none)' } )" }
Write-Host "  output:     $Out"
if( $doBuild ) { Write-Host "  pasm:       $Pasm" }

# ---- Unpasm ----
if( $doUnpasm ) {
	Write-Step "Unpasm: $Mst into $Out"
	$a = @( $Mst, $Out )
	if( $GcMst ) {
		if( ( & $Unpasm --help 2>&1 | Out-String ) -notmatch '--gc' ) { Stop-Run "$Unpasm is too old for a GameCube mst (no --gc): use v2026.12.31 or later" }
		$a += '--gc', $GcMst
	}
	if( $Yes ) { $a += '--yes' }
	& $Unpasm @a
	if( $LASTEXITCODE -ne 0 ) { Stop-Run "unpasm ended with exit code $LASTEXITCODE (above)" }
	if( -not $doBuild ) {
		Write-Step 'Done'
		Write-Host "  pasm's input files are in $Out (and $($Out)_bake_only beside it: keep the two together)."
		Write-Host "  To build an mst from them later: run_unpasm.bat, option 3."
		exit 0
	}
}

# ---- Rebuild ----
Write-Step "Rebuild: checking pasm's settings and folders"
$check = @( & $Unpasm build --pasm $Pasm --out $Out --check 2>&1 | ForEach-Object { "$_" } )
$check | ForEach-Object { "  $_" }
if( ( $check -join "`n" ) -match 'STOPPED: (.*)' ) { Stop-Run "$($Matches[1])`n  Fix that (pasm closed), then run_unpasm.bat, option 3." }
$F = Read-PasmFolders $check
if( -not ( Confirm-Step "`nStart the build? It takes about 3 hours; pasm's window shows while it works, leave it alone." ) ) {
	Write-Host '  Not started. To build later: run_unpasm.bat, option 3.'
	exit 0
}
Write-Step "Rebuild: pasm compiles $Out"
$a = @( 'build', '--pasm', $Pasm, '--out', $Out )
if( $Yes ) { $a += '--yes' }
& $Unpasm @a
if( $LASTEXITCODE -ne 0 ) { Stop-Run "the build ended with exit code $LASTEXITCODE (above; unpasm's log is in $($F.Log)). It says how to go on." }
if( $F.Mst -and -not ( Test-Path -LiteralPath $F.Mst ) ) { Stop-Run "the build made no mst at $($F.Mst)" }

# ---- The check ----
if( $Mst -and $F.Mst ) {
	Write-Step "Check: the new mst against $Mst"
	$report = "$($Out)_verify.txt"
	& $Unpasm verify $Mst $F.Mst 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath $report | Out-Host
	$code = $LASTEXITCODE
	Write-Step 'Done'
	Write-Host "  The new mst: $($F.Mst)"
	Write-Host "  The check's report: $report"
	if( $code -eq 0 ) { Write-Host '  BYTE-MATCHED' -ForegroundColor Green } elseif( $code -eq 1 ) { Write-Host '  NOT BYTE-MATCHED (the report says where)' -ForegroundColor Yellow } else { Write-Host "  The check failed ($code)" -ForegroundColor Yellow }
} else {
	Write-Step 'Done'
	Write-Host "  The new mst: $($F.Mst)"
}
Write-Host '  Move the new mst out of pasm''s master folder before the next build (unpasm builds a whole mst from none).'
