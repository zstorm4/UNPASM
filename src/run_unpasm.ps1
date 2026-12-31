# run_unpasm.ps1 - unpasm from a menu. Double-click run_unpasm.bat and pick one:
#   1  UNPASM an MST       process an MST into PASM compatible files
#   2  UNPASM AND REBUILD  the same, then recompile them back into an MST (and check it against the MST you started from)
#   3  Rebuild Only        run PASM and compile files into an MST without an UNPASM extraction
# It asks where the Xbox MST, the GameCube MST (optional: it adds we16multi16, the level only the European discs have), the
# output and PASM are; a blank answer uses the folder this script is in (the game's own names: mettlearms_xb.mst,
# mettlearms_gc.mst; the output folder unpasm_output; pasm.exe, or pasm\pasm.exe).
# Without the menu: run_unpasm.bat -Mode unpasm|rebuild|repasm [-Mst <xbox mst>] [-GcMst <gc mst>|none] [-Out <folder>|local]
#                   [-Pasm <pasm.exe>] [-AsGiven] [-Yes]
# A rebuild needs PASM set up once first (README.md, "pasm's settings"), and closed.

param(
	[ValidateSet( '', 'unpasm', 'rebuild', 'repasm' )][string]$Mode = '',
	[string]$Mst = '',		# the Xbox MST to unpasm (and to check the rebuild against), or its folder
	[string]$GcMst = '',	# a GameCube MST for its own worlds (we16multi16), or its folder; "none" for no GameCube MST
	[string]$Out = '',		# unpasm's output folder; for -Mode repasm also "local": what is already in PASM's local folder
	[string]$Pasm = '',		# pasm.exe, or its folder: its patched copy pasm_intel.exe compiles (made beside it if missing)
	[switch]$AsGiven,		# compile with -Pasm itself, not its patched copy
	[switch]$Yes			# no questions: blank answers, a folder that is not empty accepted, the build started
)

$ErrorActionPreference = 'Continue'	# unpasm's own messages on stderr must not stop the script...
$Root = $PSScriptRoot
$Blank = 'Leave this blank to use the same directory UNPASM runs in'

function Write-Step( [string]$s ) {
	Write-Host ''
	Write-Host ( '==== {0}  {1}' -f ( Get-Date -Format 'MM/dd HH:mm' ), $s ) -ForegroundColor Cyan
}

function Stop-Run( [string]$s ) {
	Write-Host ''
	Write-Host "STOPPED: $s" -ForegroundColor Red
	exit 1
}

# A question as "<label>: [<hint>]", answered on the next line; blank (or -Yes) gives ''...
function Read-Answer( [string]$Label, [string]$Hint ) {
	if( $Yes ) { return '' }
	Write-Host ''
	Write-Host "$Label`: [$Hint]"
	Write-Host '> ' -NoNewline
	$a = [Console]::ReadLine()
	if( $a -eq $null ) { return '' }
	return $a.Trim().Trim( '"' ).Trim()
}

function Confirm-Step( [string]$Question ) {
	if( $Yes ) { return $true }
	Write-Host "$Question (y/n): " -NoNewline
	$a = [Console]::ReadLine()
	return $a -ne $null -and $a.Trim().ToLower().StartsWith( 'y' )
}

# A file from an answer: blank = the script's folder; a folder = the given name in it; else the file itself...
function Resolve-File( [string]$Answer, [string[]]$Names ) {
	$dir = if( $Answer ) { $Answer } else { $Root }
	if( Test-Path -LiteralPath $dir -PathType Leaf ) { return ( Resolve-Path -LiteralPath $dir ).Path }
	if( Test-Path -LiteralPath $dir -PathType Container ) {
		foreach( $n in $Names ) {
			$p = Join-Path $dir $n
			if( Test-Path -LiteralPath $p -PathType Leaf ) { return ( Resolve-Path -LiteralPath $p ).Path }
		}
	}
	return ''
}

function Get-Where( [string]$Answer ) { if( $Answer ) { return $Answer } return "$Root (the directory UNPASM runs in)" }

# PASM's folders, read from unpasm build --check's lines...
function Read-PasmFolders( [string[]]$Lines ) {
	$f = @{}
	foreach( $l in $Lines ) {
		if( $l -match '^Output folder:\s+(.+?) \(\d+ worlds\)' ) { $f.Source = $Matches[1] }
		elseif( $l -match '^Mst:\s+(.+?)( \(.*\))?$' ) { $f.Mst = $Matches[1] }
		elseif( $l -match '^Log:\s+(.+)$' ) { $f.Log = $Matches[1].Trim() }
	}
	return $f
}

$Unpasm = ''
foreach( $p in ( Join-Path $Root 'unpasm.exe' ), ( Join-Path $Root 'unpasm\unpasm.exe' ) ) { if( -not $Unpasm -and ( Test-Path -LiteralPath $p ) ) { $Unpasm = $p } }
if( -not $Unpasm ) { Stop-Run "no unpasm.exe in $Root" }

# ---- What to do ----
if( -not $Mode ) {
	Write-Host ''
	Write-Host '  UNPASM' -ForegroundColor Cyan
	Write-Host '  1. UNPASM an MST:      Process an MST into PASM compatible files'
	Write-Host '  2. UNPASM AND REBUILD: Process an MST into PASM compatible files, then recompile them back into an MST'
	Write-Host '  3. Rebuild Only:       Run PASM and compile files into an MST without an UNPASM extraction'
	Write-Host '                         (requires a prior UNPASM run or local folder contents)'
	Write-Host '  Q. Quit'
	Write-Host ''
	Write-Host '  Pick 1, 2, 3 or Q: ' -NoNewline
	$a = [Console]::ReadLine()
	switch( $( if( $a ) { $a.Trim().ToUpper() } else { '' } ) ) {
		'1' { $Mode = 'unpasm' }
		'2' { $Mode = 'rebuild' }
		'3' { $Mode = 'repasm' }
		default { exit 0 }
	}
}
$doUnpasm = $Mode -ne 'repasm'
$doBuild = $Mode -ne 'unpasm'

# ---- The Xbox MST (to unpasm, or to check the rebuild against) ----
if( $doUnpasm ) {
	$a = if( $Mst ) { $Mst } else { Read-Answer 'Directory to Xbox MST' $Blank }
	$Mst = Resolve-File $a @( 'mettlearms_xb.mst' )
	if( -not $Mst ) { Stop-Run "no mettlearms_xb.mst in $(Get-Where $a). Put the Xbox MST there under that name, or type the MST file's full path." }
} else {
	$a = if( $Mst ) { $Mst } else { Read-Answer 'Directory to Xbox MST to check the rebuild against' "$Blank; type none to skip the check" }
	if( $a -eq 'none' ) { $Mst = '' } else {
		$Mst = Resolve-File $a @( 'mettlearms_xb.mst' )
		if( -not $Mst -and $a ) { Stop-Run "no mettlearms_xb.mst in $a. Type the MST file's full path, or none to skip the check." }
		if( -not $Mst ) { Write-Host "  No mettlearms_xb.mst in ${Root}: the new MST is not checked." }
	}
}

# ---- The GameCube MST: it adds the worlds only it has (we16multi16 on the European discs), with their recovered data ----
if( $doUnpasm ) {
	$a = if( $GcMst ) { $GcMst } else { Read-Answer 'Directory to GameCube MST (optional: adds we16multi16)' "$Blank; type none to skip" }
	if( $a -eq 'none' ) { $GcMst = '' } else {
		$GcMst = Resolve-File $a @( 'mettlearms_gc.mst' )
		if( -not $GcMst -and $a ) { Stop-Run "no mettlearms_gc.mst in $a. Type the MST file's full path, or none to skip it." }
		if( -not $GcMst ) { Write-Host "  No mettlearms_gc.mst in ${Root}: none is used (we16multi16 is left out)." }
	}
}

# ---- The output: where UNPASM writes, or what PASM compiles ----
$UseLocal = $false
if( $doUnpasm ) {
	$a = if( $Out ) { $Out } else { Read-Answer 'Directory for UNPASM output' 'Leave this blank to use unpasm_output in the same directory UNPASM runs in' }
	$Out = if( $a ) { $a } else { Join-Path $Root 'unpasm_output' }
} else {
	$a = if( $Out ) { $Out } else { Read-Answer 'Directory of the files to compile' "Leave this blank to use unpasm_output in the same directory UNPASM runs in; type local to compile what is already in PASM's local folder" }
	if( $a -eq 'local' ) { $UseLocal = $true; $Out = '' } else {
		$Out = if( $a ) { $a } else { Join-Path $Root 'unpasm_output' }
		if( -not ( Test-Path -LiteralPath $Out -PathType Container ) ) { Stop-Run "no folder $Out. Run option 1 or 2 first, or type the folder UNPASM wrote, or local." }
	}
}
if( $Out ) { $Out = [IO.Path]::GetFullPath( $Out ).TrimEnd( '\' ) }

# Whether a PASM is the patched one: unpasm intelpasm adds the section .intlsse...
function Test-Patched( [string]$Exe ) {
	$b = [IO.File]::ReadAllBytes( $Exe )
	$head = [Text.Encoding]::ASCII.GetString( $b, 0, [Math]::Min( 4096, $b.Length ) )
	return $head.Contains( '.intlsse' )
}

# ---- PASM ----
if( $doBuild ) {
	$a = if( $Pasm ) { $Pasm } else { Read-Answer 'Directory to PASM' $Blank }
	$Pasm = Resolve-File $a @( 'pasm.exe', 'pasm\pasm.exe' )
	if( -not $Pasm ) { Stop-Run "no pasm.exe in $(Get-Where $a). Type the folder pasm.exe is in, or its full path." }
	# The patched PASM compiles as an Intel CPU would, on any CPU: the same MST on Intel and AMD PCs...
	if( -not $AsGiven -and -not ( Test-Patched $Pasm ) ) {
		$patched = Join-Path ( Split-Path -Parent $Pasm ) 'pasm_intel.exe'
		if( -not ( ( Test-Path -LiteralPath $patched ) -and ( Test-Patched $patched ) ) ) {
			Write-Step "Making the patched PASM $patched from $Pasm (your pasm.exe is not changed)"
			& $Unpasm intelpasm $Pasm $patched
			if( $LASTEXITCODE -ne 0 -or -not ( Test-Path -LiteralPath $patched ) ) { Stop-Run 'unpasm intelpasm failed (above): is it the 2003 pasm.exe?' }
		}
		$Pasm = $patched
	}
	# PASM's runtime: the Visual C++ 2002 libraries and Bink beside it, or on PATH...
	$pasmDir = Split-Path -Parent $Pasm
	foreach( $dll in 'MFC70.DLL', 'MSVCR70.dll', 'binkw32.dll' ) {
		$found = Test-Path -LiteralPath ( Join-Path $pasmDir $dll )
		foreach( $d in $env:PATH -split ';' ) { if( -not $found -and $d -and ( Test-Path -LiteralPath ( Join-Path $d $dll ) ) ) { $found = $true } }
		if( -not $found ) { Stop-Run "PASM needs $dll beside it in $pasmDir (or on PATH); it will not start without it" }
	}
}

Write-Host ''
Write-Host "  UNPASM:        $Unpasm"
if( $Mst ) { Write-Host "  Xbox MST:      $Mst" }
if( $doUnpasm ) { Write-Host "  GameCube MST:  $( if( $GcMst ) { $GcMst } else { '(none)' } )" }
Write-Host "  $( if( $doUnpasm ) { 'UNPASM output:' } else { 'Files:        ' } ) $( if( $UseLocal ) { "PASM's local folder" } else { $Out } )"
if( $doBuild ) { Write-Host "  PASM:          $Pasm" }

# ---- UNPASM ----
if( $doUnpasm ) {
	Write-Step "UNPASM: $Mst into $Out"
	$a = @( $Mst, $Out )
	if( $GcMst ) {
		if( ( & $Unpasm --help 2>&1 | Out-String ) -notmatch '--gc' ) { Stop-Run "$Unpasm is too old for a GameCube MST (no --gc): use v2026.12.31 or later" }
		$a += '--gc', $GcMst
	}
	if( $Yes ) { $a += '--yes' }
	& $Unpasm @a
	if( $LASTEXITCODE -ne 0 ) { Stop-Run "UNPASM ended with exit code $LASTEXITCODE (above)" }
	if( -not $doBuild ) {
		Write-Step 'Done'
		Write-Host "  The PASM compatible files are in $Out (keep $($Out)_bake_only beside it)."
		Write-Host '  To compile them into an MST later: run_unpasm.bat, option 3.'
		exit 0
	}
}

# ---- Rebuild ----
Write-Step "Rebuild: checking PASM's settings and folders"
$b = @( 'build', '--pasm', $Pasm )
if( -not $UseLocal ) { $b += '--out', $Out }
$check = @( & $Unpasm @b --check 2>&1 | ForEach-Object { "$_" } )
$check | Where-Object { $_ -notmatch "^STOPPED: " } | ForEach-Object { "  $_" }
if( ( $check -join "`n" ) -match 'STOPPED: (.*)' ) { Stop-Run "$($Matches[1])`n  Fix that (with PASM closed), then run_unpasm.bat, option 3." }
$F = Read-PasmFolders $check
if( -not ( Confirm-Step "`nStart the build? It takes about 3 hours; PASM's window shows while it works: leave it alone." ) ) {
	Write-Host '  Not started. To build later: run_unpasm.bat, option 3.'
	exit 0
}
Write-Step "Rebuild: PASM compiles $( if( $F.Source ) { $F.Source } else { $Out } )"
if( $Yes ) { $b += '--yes' }
& $Unpasm @b
if( $LASTEXITCODE -ne 0 ) { Stop-Run "the build ended with exit code $LASTEXITCODE (above; its log is in $($F.Log)). It says how to go on." }
if( $F.Mst -and -not ( Test-Path -LiteralPath $F.Mst ) ) { Stop-Run "the build made no MST at $($F.Mst)" }

# ---- The check ----
if( $Mst -and $F.Mst ) {
	Write-Step "Check: the new MST against $Mst"
	$report = "$( if( $F.Source ) { $F.Source.TrimEnd( '\' ) } else { Join-Path $Root 'rebuild' } )_verify.txt"
	& $Unpasm verify $Mst $F.Mst 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath $report | Out-Host
	$code = $LASTEXITCODE
	Write-Step 'Done'
	Write-Host "  The new MST: $($F.Mst)"
	Write-Host "  The check's report: $report"
	if( $code -eq 0 ) { Write-Host '  BYTE-MATCHED' -ForegroundColor Green } elseif( $code -eq 1 ) { Write-Host '  NOT BYTE-MATCHED (the report says where)' -ForegroundColor Yellow } else { Write-Host "  The check failed ($code)" -ForegroundColor Yellow }
} else {
	Write-Step 'Done'
	Write-Host "  The new MST: $($F.Mst)"
}
Write-Host '  Move the new MST out of PASM''s master folder before the next build (a build makes a whole MST from none).'
