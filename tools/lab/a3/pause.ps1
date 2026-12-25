# pause.ps1 <pid> <0|1>: pause (1) or go on (0) with one of my own lmtools processes (a3\b...), so only one job runs at a time
param( [int]$Id, [int]$Stop )
$p = Get-Process -Id $Id -ErrorAction Stop
if( $p.Path -notlike '*\meshwork\a3\*' ) { throw 'not mine' }
Add-Type -Name Nt -Namespace A3 -MemberDefinition '[DllImport("ntdll.dll")] public static extern int NtSuspendProcess( System.IntPtr h ); [DllImport("ntdll.dll")] public static extern int NtResumeProcess( System.IntPtr h );'
if( $Stop ) { [A3.Nt]::NtSuspendProcess( $p.Handle ) } else { [A3.Nt]::NtResumeProcess( $p.Handle ) }
