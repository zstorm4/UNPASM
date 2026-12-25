// dbgrun.exe <exe> <working folder> : starts the program as a debugged process (so Windows gives it the debug heap: new blocks
// filled with 0xBAADF00D, freed ones with 0xFEEEFEEE), prints its process id, and passes every debug event on until it exits...
using System;
using System.Runtime.InteropServices;

static class DbgRun {
	[StructLayout( LayoutKind.Sequential, CharSet = CharSet.Unicode )]
	struct STARTUPINFO {
		public int cb; public string lpReserved, lpDesktop, lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
		public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
	}
	[StructLayout( LayoutKind.Sequential )] struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
	[DllImport( "kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode )]
	static extern bool CreateProcessW( string app, string cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi );
	[DllImport( "kernel32.dll", SetLastError = true )] static extern bool WaitForDebugEvent( IntPtr ev, uint ms );
	[DllImport( "kernel32.dll", SetLastError = true )] static extern bool ContinueDebugEvent( int pid, int tid, uint status );
	[DllImport( "kernel32.dll" )] static extern bool CloseHandle( IntPtr h );
	[DllImport( "kernel32.dll" )] static extern bool DebugSetProcessKillOnExit( bool b );

	static int Main( string[] a ) {
		STARTUPINFO si = new STARTUPINFO(); si.cb = Marshal.SizeOf( typeof( STARTUPINFO ) );
		PROCESS_INFORMATION pi;
		if( !CreateProcessW( a[0], null, IntPtr.Zero, IntPtr.Zero, false, 0x2 /*DEBUG_ONLY_THIS_PROCESS*/, IntPtr.Zero, a[1], ref si, out pi ) ) {
			Console.WriteLine( "CreateProcess failed " + Marshal.GetLastWin32Error() ); return 1;
		}
		Console.WriteLine( pi.dwProcessId ); Console.Out.Flush();
		DebugSetProcessKillOnExit( true );
		IntPtr ev = Marshal.AllocHGlobal( 256 );
		bool bFirstBreak = true;
		for( ;; ) {
			if( !WaitForDebugEvent( ev, 0xffffffff ) ) break;
			int nCode = Marshal.ReadInt32( ev, 0 ), nPid = Marshal.ReadInt32( ev, 4 ), nTid = Marshal.ReadInt32( ev, 8 );
			int nU = IntPtr.Size == 8 ? 16 : 12;
			uint nStatus = 0x00010002;		// DBG_CONTINUE
			if( nCode == 1 ) {				// EXCEPTION: the first breakpoint is the loader's; anything else goes back to the program
				uint nEx = (uint)Marshal.ReadInt32( ev, nU );
				if( (nEx == 0x80000003 || nEx == 0x4000001f) && bFirstBreak ) { if( nEx == 0x80000003 ) bFirstBreak = false; }
				else nStatus = 0x80010001;	// DBG_EXCEPTION_NOT_HANDLED
			} else if( nCode == 3 ) {		// CREATE_PROCESS: hFile first
				IntPtr h = Marshal.ReadIntPtr( ev, nU ); if( h != IntPtr.Zero ) CloseHandle( h );
			} else if( nCode == 6 ) {		// LOAD_DLL: hFile first
				IntPtr h = Marshal.ReadIntPtr( ev, nU ); if( h != IntPtr.Zero ) CloseHandle( h );
			} else if( nCode == 5 ) {		// EXIT_PROCESS
				ContinueDebugEvent( nPid, nTid, nStatus ); break;
			}
			ContinueDebugEvent( nPid, nTid, nStatus );
		}
		return 0;
	}
}
