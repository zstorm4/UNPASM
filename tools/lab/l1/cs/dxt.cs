// dxtc <in.tga> <out.bin> [dither 0/1] [flip 0/1] : pasm's own DXT3 compressor, nvDXTlib.lib (App\pasm2) loaded from its COFF objects
// into this 32-bit process (sections copied, relocations applied, CRT symbols from msvcrt.dll), called as CreateXBoxTgaFile.cpp
// GenerateDxtFile does (no mips, box filter, DXT3, depth = the TGA's bytes per pixel); out = the DXT3 blocks of the top level...
using System; using System.IO; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Text;
unsafe class Dxt {
	static Dictionary<string, IntPtr> glob;
	[DllImport( "kernel32" )] static extern IntPtr VirtualAlloc( IntPtr a, UIntPtr s, uint t, uint p );
	[DllImport( "kernel32", CharSet = CharSet.Ansi )] static extern IntPtr LoadLibraryA( string n );
	[DllImport( "kernel32", CharSet = CharSet.Ansi )] static extern IntPtr GetProcAddress( IntPtr h, string n );
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )] delegate int Compress( byte* raw, uint w, uint h, uint pitch, byte* opt, uint depth, IntPtr cb );
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )] delegate int MipCb( IntPtr data, int level, uint size );
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )] delegate void Stub2( uint a, IntPtr b );
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )] delegate int AtExit( IntPtr f );
	static List<byte[]> Out = new List<byte[]>();
	static int OnMip( IntPtr d, int lv, uint sz ) { var b = new byte[sz]; Marshal.Copy( d, b, 0, (int)sz ); Out.Add( b ); return 0; }
	static void NoIo( uint a, IntPtr b ) { }
	static int NoAtExit( IntPtr f ) { return 0; }
	static MipCb keep1; static Stub2 keep2; static AtExit keep3;
	class Obj { public byte[] d; public string name; public int nsec; public int symp, nsym; public IntPtr[] secBase; public uint[] secSize; public string[] secName; public uint[] secCh; }
	static string SymName( byte[] d, int symp, int nsym, int i ) { int o = symp + i * 18; if( BitConverter.ToUInt32( d, o ) == 0 ) { int st = symp + nsym * 18 + (int)BitConverter.ToUInt32( d, o + 4 ); int e = st; while( d[e] != 0 ) e++; return Encoding.ASCII.GetString( d, st, e - st ); } int n = 0; while( n < 8 && d[o + n] != 0 ) n++; return Encoding.ASCII.GetString( d, o, n ); }
	public static int Init() {
		if( IntPtr.Size != 4 ) { Console.WriteLine( "needs a 32-bit process" ); return 1; }
		byte[] ar = File.ReadAllBytes( Environment.GetEnvironmentVariable( "NVLIB" ) ?? @"D:\UNPASM\3dsAttempt\ma-master\ma-master\App\pasm2\nvDXTlib.lib" );
		var objs = new List<Obj>(); int o = 8;
		while( o < ar.Length ) { string nm = Encoding.ASCII.GetString( ar, o, 16 ).Trim(); int size = int.Parse( Encoding.ASCII.GetString( ar, o + 48, 10 ).Trim() ); var d = new byte[size]; Array.Copy( ar, o + 60, d, 0, size );
			if( size > 20 && BitConverter.ToUInt16( d, 0 ) == 0x14c ) objs.Add( new Obj { d = d, name = nm } ); o += 60 + size + (size & 1); }
		glob = new Dictionary<string, IntPtr>();
		// sections...
		foreach( var ob in objs ) {
			var d = ob.d; ob.nsec = BitConverter.ToUInt16( d, 2 ); ob.symp = BitConverter.ToInt32( d, 8 ); ob.nsym = BitConverter.ToInt32( d, 12 ); int opt = BitConverter.ToUInt16( d, 16 );
			ob.secBase = new IntPtr[ob.nsec + 1]; ob.secSize = new uint[ob.nsec + 1]; ob.secName = new string[ob.nsec + 1]; ob.secCh = new uint[ob.nsec + 1];
			for( int s = 1; s <= ob.nsec; s++ ) {
				int h = 20 + opt + (s - 1) * 40; string sn = Encoding.ASCII.GetString( d, h, 8 ).TrimEnd( '\0' ); uint sz = BitConverter.ToUInt32( d, h + 16 ), ptr = BitConverter.ToUInt32( d, h + 20 ), ch = BitConverter.ToUInt32( d, h + 36 );
				ob.secName[s] = sn; ob.secSize[s] = sz; ob.secCh[s] = ch;
				if( sn.StartsWith( ".debug" ) || sn == ".drectve" || (ch & 0x800) != 0 ) continue;	// LNK_REMOVE / info
				IntPtr m = VirtualAlloc( IntPtr.Zero, (UIntPtr)Math.Max( sz + 16, 16 ), 0x3000, 0x40 );
				if( ptr != 0 && (ch & 0x80) == 0 ) Marshal.Copy( d, (int)ptr, m, (int)sz );
				ob.secBase[s] = m;
			}
		}
		// global definitions (first wins: COMDAT duplicates)...
		foreach( var ob in objs ) for( int i = 0; i < ob.nsym; i++ ) { int e = ob.symp + i * 18; short sec = BitConverter.ToInt16( ob.d, e + 12 ); byte cls = ob.d[e + 16], aux = ob.d[e + 17];
			if( cls == 2 && sec > 0 && ob.secBase[sec] != IntPtr.Zero ) { string nm = SymName( ob.d, ob.symp, ob.nsym, i ); if( !glob.ContainsKey( nm ) ) glob[nm] = ob.secBase[sec] + (int)BitConverter.ToUInt32( ob.d, e + 8 ); }
			i += aux; }
		IntPtr msv = LoadLibraryA( "msvcrt.dll" ), u32 = LoadLibraryA( "user32.dll" ), mp = LoadLibraryA( "msvcp60.dll" );
		keep1 = OnMip; keep2 = NoIo; keep3 = NoAtExit;
		IntPtr stubIo = Marshal.GetFunctionPointerForDelegate( keep2 ), stubAt = Marshal.GetFunctionPointerForDelegate( keep3 );
		var unresolved = new HashSet<string>();
		Func<string, IntPtr> Resolve = nm => {
			IntPtr p; if( glob.TryGetValue( nm, out p ) ) return p;
			if( nm == "?WriteDTXnFile@@YAXKPAX@Z" || nm == "?ReadDTXnFile@@YAXKPAX@Z" ) return stubIo;
			if( nm == "_atexit" ) return stubAt;
			if( nm == "__except_list" ) return IntPtr.Zero;
			if( nm.StartsWith( "__imp__" ) ) { string fn = nm.Substring( 7 ); int at = fn.IndexOf( '@' ); if( at > 0 ) fn = fn.Substring( 0, at ); IntPtr f = GetProcAddress( u32, fn ); if( f == IntPtr.Zero ) f = GetProcAddress( msv, fn ); IntPtr cell = Marshal.AllocHGlobal( 4 ); Marshal.WriteIntPtr( cell, f ); glob[nm] = cell; return cell; }
			IntPtr q = GetProcAddress( msv, nm ); if( q == IntPtr.Zero && nm.StartsWith( "_" ) ) q = GetProcAddress( msv, nm.Substring( 1 ) ); if( q == IntPtr.Zero && mp != IntPtr.Zero ) q = GetProcAddress( mp, nm );
			if( q == IntPtr.Zero ) { unresolved.Add( nm ); q = Marshal.AllocHGlobal( 64 ); for( int k = 0; k < 64; k++ ) Marshal.WriteByte( q, k, 0 ); }
			glob[nm] = q; return q;
		};
		// relocations...
		foreach( var ob in objs ) {
			var d = ob.d; int opt = BitConverter.ToUInt16( d, 16 );
			for( int s = 1; s <= ob.nsec; s++ ) {
				if( ob.secBase[s] == IntPtr.Zero ) continue; int h = 20 + opt + (s - 1) * 40; uint rp = BitConverter.ToUInt32( d, h + 24 ); int nr = BitConverter.ToUInt16( d, h + 32 );
				for( int r = 0; r < nr; r++ ) {
					int ro = (int)rp + r * 10; uint va = BitConverter.ToUInt32( d, ro ); int si = BitConverter.ToInt32( d, ro + 4 ); ushort ty = BitConverter.ToUInt16( d, ro + 8 );
					int e = ob.symp + si * 18; short sec = BitConverter.ToInt16( d, e + 12 ); byte cls = d[e + 16]; uint val = BitConverter.ToUInt32( d, e + 8 );
					IntPtr S;
					if( sec > 0 && cls != 2 ) S = ob.secBase[sec] + (int)val;
					else if( sec > 0 && ob.secBase[sec] != IntPtr.Zero ) S = glob[SymName( d, ob.symp, ob.nsym, si )];
					else if( sec == -1 ) S = (IntPtr)val;
					else S = Resolve( SymName( d, ob.symp, ob.nsym, si ) );
					byte* P = (byte*)ob.secBase[s] + va;
					if( ty == 6 ) *(uint*)P += (uint)S;
					else if( ty == 0x14 ) *(uint*)P += (uint)S - (uint)(P + 4);
					else if( ty == 7 ) *(uint*)P += (uint)S;
					else if( ty == 0 ) { }
					else Console.Error.WriteLine( "reloc type {0} in {1} {2}", ty, ob.name, ob.secName[s] );
				}
			}
		}
		if( unresolved.Count > 0 ) Console.Error.WriteLine( "stubbed: " + string.Join( " ", unresolved ) );
		return 0;
	}
	// px: B,G,R,A rows as the TGA lies; returns the decoded R,G,B texels
	public static byte[] Enc( byte[] px, int w, int hh ) {
		Out.Clear(); var opt2 = new byte[64]; fixed( byte* op = opt2 ) {
			op[0] = 0; *(short*)(op + 2) = 32; *(short*)(op + 4) = 33; op[6] = 0; op[28] = 0; *(short*)(op + 30) = 80; *(short*)(op + 32) = 12; op[34] = 0;
			var f = (Compress)Marshal.GetDelegateForFunctionPointer( glob["?nvDXTcompress@@YAJPAEKKKPAUCompressionOptions@@KP6AJPAXHK@Z@Z"], typeof( Compress ) );
			fixed( byte* rp = px ) { int hr = f( rp, (uint)w, (uint)hh, (uint)(w * 4), op, 4, Marshal.GetFunctionPointerForDelegate( keep1 ) ); if( hr != 0 ) Console.Error.WriteLine( "err " + hr ); }
		}
		var d = Out[0]; var r = new byte[w * hh * 3]; var P = new int[4, 3];
		for( int b = 0; b < w * hh / 16; b++ ) {
			int o = b * 16 + 8; int c0 = d[o] | d[o + 1] << 8, c1 = d[o + 2] | d[o + 3] << 8; uint bits = BitConverter.ToUInt32( d, o + 4 );
			for( int k = 0; k < 2; k++ ) { int c = k == 0 ? c0 : c1; int R = c >> 11 & 31, G = c >> 5 & 63, B = c & 31; P[k, 0] = R << 3 | R >> 2; P[k, 1] = G << 2 | G >> 4; P[k, 2] = B << 3 | B >> 2; }
			for( int c = 0; c < 3; c++ ) { if( c0 > c1 ) { P[2, c] = (2 * P[0, c] + P[1, c]) / 3; P[3, c] = (P[0, c] + 2 * P[1, c]) / 3; } else { P[2, c] = (P[0, c] + P[1, c]) / 2; P[3, c] = 0; } }
			int bx = b % (w / 4), by = b / (w / 4);
			for( int j = 0; j < 16; j++ ) { int q = (int)(bits >> 2 * j & 3); int p = ((by * 4 + j / 4) * w + bx * 4 + j % 4) * 3; r[p] = (byte)P[q, 0]; r[p + 1] = (byte)P[q, 1]; r[p + 2] = (byte)P[q, 2]; }
		}
		return r;
	}
}
