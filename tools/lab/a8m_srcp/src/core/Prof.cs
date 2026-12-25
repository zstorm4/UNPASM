//////////////////////////////////////////////////////////////////////////////////////
// Prof.cs - where a mesh's time goes, by phase (UNPASM_TIMES=1, development build only).
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/22/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Unpasm {

	// The thread's own cycles (not the clock: the machine is shared), each phase's without the phases inside it.  Nothing here changes what is found...
	static class Prof {
		public static bool On = Environment.GetEnvironmentVariable( "UNPASM_TIMES" ) != null;
		[DllImport( "kernel32.dll" )] static extern IntPtr GetCurrentThread();
		[DllImport( "kernel32.dll" )] static extern bool QueryThreadCycleTime( IntPtr hThread, out ulong nCycles );
		class _Row { public double Own, All; public long Count; }
		static Dictionary<string, _Row> _Rows = new Dictionary<string, _Row>();
		static List<KeyValuePair<string, ulong[]>> _Stack = new List<KeyValuePair<string, ulong[]>>();		// (its start, the cycles of the phases inside)
		static System.Diagnostics.Stopwatch _Watch = System.Diagnostics.Stopwatch.StartNew();
		static double _PerMs = _Rate();
		static double _Rate() {
			if( !On ) return 1;
			// (cycles a millisecond of this thread's processor time)
			ulong a = _Now(), b;
			TimeSpan t0 = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime, t1;
			double x = 1;
			do { for( int i = 0; i < 2000000; i++ ) x = x * 1.0000001; t1 = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime; } while( (t1 - t0).TotalMilliseconds < 300 && x > 0 );
			b = _Now();
			return (b - a) / (t1 - t0).TotalMilliseconds;
		}
		static ulong _Now() { ulong n; QueryThreadCycleTime( GetCurrentThread(), out n ); return n; }
		public static double Ms( ulong nFrom ) { return (_Now() - nFrom) / _PerMs; }
		public static ulong Now() { return On ? _Now() : 0; }
		[DllImport( "kernel32.dll" )] static extern uint GetCurrentThreadId();
		static bool _bMapped;
		// (lab: this thread's number and where each method of the searches begins, for fmt\samp.exe)
		static unsafe void _Map() {
			_bMapped = true;
			string sOut = Environment.GetEnvironmentVariable( "UNPASM_SAMPLE" );
			if( sOut == null ) return;
			List<string> L = new List<string> { System.Diagnostics.Process.GetCurrentProcess().Id + " " + GetCurrentThreadId() };
			foreach( Type t in new[] { typeof( StripInvert ), typeof( StripSim ), typeof( StripOrder ), typeof( NvStrip ), typeof( Decompile ), typeof( FixedMath ), typeof( SphereFit ) }.SelectMany( q => new[] { q }.Concat( q.GetNestedTypes( System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public ) ) ) ) {
				if( t.ContainsGenericParameters ) continue;
				foreach( System.Reflection.MethodBase m in t.GetMethods( (System.Reflection.BindingFlags)62 ).Cast<System.Reflection.MethodBase>().Concat( t.GetConstructors( (System.Reflection.BindingFlags)62 ) ) ) {
					if( m.IsAbstract || m.ContainsGenericParameters || m.GetMethodBody() == null ) continue;
					try {
						System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod( m.MethodHandle );
						byte* q = (byte*)m.MethodHandle.GetFunctionPointer();
						for( int n = 0; n < 4 && *q == 0xE9; n++ ) q = q + 5 + *(int*)(q + 1);
						L.Add( ((ulong)q).ToString( "x" ) + " " + t.Name + "." + m.Name );
					} catch( Exception ) { }
				}
			}
			System.IO.File.WriteAllLines( sOut, L );
		}
		[System.Diagnostics.Conditional( "LMTOOLS" )] public static void In( string s ) { if( !_bMapped ) _Map(); if( On ) _Stack.Add( new KeyValuePair<string, ulong[]>( s, new[] { _Now(), 0UL } ) ); }
		[System.Diagnostics.Conditional( "LMTOOLS" )] public static void Out() {
			if( !On ) return;
			KeyValuePair<string, ulong[]> k = _Stack[_Stack.Count - 1];
			_Stack.RemoveAt( _Stack.Count - 1 );
			ulong n = _Now() - k.Value[0];
			_Row r;
			if( !_Rows.TryGetValue( k.Key, out r ) ) _Rows[k.Key] = r = new _Row();
			r.Count++; r.Own += (n - k.Value[1]) / _PerMs;
			if( !_Stack.Any( q => q.Key == k.Key ) ) r.All += n / _PerMs;
			if( _Stack.Count > 0 ) _Stack[_Stack.Count - 1].Value[1] += n;
			// (every five minutes of a mesh: how it stands)
			if( _Watch.ElapsedMilliseconds > 300000 ) {
				_Watch.Restart();
				Console.WriteLine( "  profnow: {0} in {1}: {2}", DateTime.Now.ToString( "HH:mm:ss" ), Path(), string.Join( ", ", _Rows.OrderByDescending( q => q.Value.Own ).Take( 12 ).Select( q => q.Key + " " + (int)(q.Value.Own / 1000) + "s/" + q.Value.Count ) ) );
			}
		}
		// (the phases still open inside s too)
		[System.Diagnostics.Conditional( "LMTOOLS" )] public static void Out( string s ) { if( !On || !_Stack.Any( k => k.Key == s ) ) return; while( On && _Stack.Count > 0 ) { bool b = _Stack[_Stack.Count - 1].Key == s; Out(); if( b ) return; } }
		public static string Path() { return string.Join( ">", _Stack.Select( k => k.Key ) ); }
		[System.Diagnostics.Conditional( "LMTOOLS" )] public static void Dump( string sMesh ) {
			if( !On ) return;
			foreach( var kv in _Rows.OrderByDescending( k => k.Value.Own ) ) Console.WriteLine( "  prof: {0}\t{1}\t{2:F0}\t{3:F0}\t{4}", sMesh, kv.Key, kv.Value.Own, kv.Value.All, kv.Value.Count );
			_Rows.Clear(); _Stack.Clear();
		}
	}
}
