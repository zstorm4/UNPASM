// PasmPatch.cs - a copy of the 2003 pasm.exe whose rcpss, rsqrtss and rsqrtps give Intel's results on any CPU.
//
// Those three SSE instructions return approximations whose bits differ by CPU maker (IntelSse.cs); Fang's math library, which pasm
// links, uses them in fmath_Sqrt / InvSqrt / Inv / Div, Unitize, InvMag and matrix inverses, so pasm's animation, mesh and lightmap
// code compiles other bytes on an AMD CPU than on the Intel one retail was built on.  pasm.exe holds 288 of them (found in its
// disassembly; none of its code asks which maker the CPU is).  Each is replaced by a jump to a stub in a new section that does the
// same work with Intel's tables and jumps back: the stub keeps every register and flag, looks each lane up (Intel's two
// 2,048-entry tables and the exponent worked out as IntelSse.cs does; NaNs are quieted as the instruction does) and puts it in its lane, and then runs the instruction that followed the site where a jump needed its bytes too (a movss or mulps,
// never a branch, never a branch target: checked against the disassembly).  Only that code section's bytes are accepted (its SHA-1),
// the image never relocates (its relocations are stripped), and nothing else in the file changes...
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Unpasm {
	public static class PasmPatch {
		// The 2003 pasm.exe's code section (.text, 1 MB at file offset 0x1000); worker copies differ only in data strings...
		public const string TEXT_SHA1 = "00cf84217ca30d599bcdcb65da2b773e3c2b2fca";
		const uint _IMAGE_BASE = 0x400000;
		public const int TABLE_ENTRIES = 2048;
		public const int RUNTIME_RCP = 0, RUNTIME_RSQ = TABLE_ENTRIES * 4, RUNTIME_CODE = RUNTIME_RSQ + TABLE_ENTRIES * 4;

		// Each site: "<address>:<site bytes>[,<bytes of the instruction moved with it>]"...
		const string _BLOCKS =
			"401161:6 4048A1:6 4048A7:4,6 4048C1:6 429B41:6 460BEF:3,3 463A9E:6 463AA4:4,6 463B63:6 463B69:4,6 463BE5:6 " +
			"463BEB:4,6 463C65:6 463C6B:4,6 463D5E:6 463DA9:6 463DF8:6 463E30:6 463E92:6 463EB8:6 463F28:6 463F82:6 " +
			"46403C:6 464087:6 4640D6:6 46410E:6 464170:6 464196:6 464206:6 464260:6 464306:6 46430C:4,6 4643D0:6 4647A3:6 " +
			"4647B7:6 46485D:6 464D71:5 465075:4,6 4657D6:6 465D1A:5 465D1F:4,5 465D6D:5 465D72:4,5 465DA6:5 465DAB:4,5 " +
			"465DDF:5 465DE4:4,5 465E16:5 465E1B:4,5 465E4F:5 465E54:4,5 465E88:5 465E8D:4,5 465EC1:5 465EC6:4,5 465EF8:5 " +
			"465EFD:4,5 465F0C:5 465FDC:5 46624B:5 4663BF:5 4664E7:6 4664ED:4,6 4666F0:6 466767:6 466E16:6 467545:6 " +
			"46754B:4,6 4676E2:6 4676E8:4,6 467837:6 46783D:4,6 4679BD:6 4679C3:4,6 467B73:6 468317:3,3 46846B:3,3 46881F:6 " +
			"468825:4,9 468A77:3,3 468B44:3,3 468C1B:6 468F5C:6 469D47:6 469D4D:4,6 469E46:6 469E4C:4,6 46B003:6 46B5E7:6 " +
			"46BDF1:6 46BE9A:6 46CC76:6 46CC7C:4,6 46CDA1:6 46E225:6 46E22B:4,6 46E6E9:9 46E6F2:4,6 46F5D3:6 46F5D9:4,6 " +
			"46FFAB:6 4701A6:6 4702E0:6 47034F:6 47049C:6 4704A2:4,6 470552:6 470558:4,6 47060C:6 470612:4,6 472DDD:5 " +
			"472E69:5 472FAB:5 47303A:5 473924:3,3 4739CE:3,3 473A93:6 478F8E:3,3 47AEBF:6 47B1D8:6 47B293:6 47B35B:3,3 " +
			"47B3AA:6 47B687:6 47B76E:6 47B897:6 47B97E:6 47EC90:6 47EC96:4,6 482134:6 48252A:6 482815:6 4828A7:6 " +
			"4828AD:4,6 482931:6 48356B:6 483571:4,6 483583:6 4835E0:6 48361C:6 48363E:6 483681:6 4837E5:6 4837EB:4,6 " +
			"4838CE:6 4843A9:5 4843AE:4,5 4846DC:5 4846E1:4,5 48595A:6 485960:4,6 485986:6 485B19:6 485BA3:6 486A7B:6 " +
			"488633:5 4886DE:5 48A26D:3,3 48A2D4:3,3 48C975:5 48C97A:4,5 48C989:5 48C98E:4,5 48C99D:5 48C9A2:4,5 48C9B1:5 " +
			"48C9B6:4,5 48C9C5:5 48C9CA:4,5 48C9D9:5 48C9DE:4,5 48FBE4:6 48FC4D:6 48FCC7:6 491EA1:6 491EA7:4,6 491EBE:6 " +
			"493710:6 49373D:6 4945FB:6 49462E:6 494891:6 4948C1:6 495149:6 495D79:3,3 496C29:6 496D9A:6 496E47:6 " +
			"496E4D:4,6 496F84:6 496FF9:6 496FFF:4,6 497F26:9 497F4D:9 4983F0:9 498411:9 498B5A:9 498B7C:9 49914C:6 " +
			"49916A:9 4999C4:9 4999E6:9 49A025:9 49A047:9 49B4DC:5 49BB37:6 49BB3D:4,6 49BEFE:6 49BF04:4,6 49BFB7:6 " +
			"4A44F2:6 4A44F8:4,6 4A451C:6 4A454C:6 4A4616:6 4A46C6:6 4A46CC:4,6 4A46F0:6 4A4720:6 4A4D9E:9 4A4E2F:9 " +
			"4A4EC0:9 4A4F5A:9 4A5007:6 4A50CF:9 4A517D:6 4A5249:9 4A52DE:6 4A5496:6 4A549C:4,6 4A54B7:9 4A5A8E:6 4A5D29:6 " +
			"4A6191:6 4A6214:6 4A628F:6 4A6313:6 4A63B1:6 4A6428:6 4A64D3:6 4A659E:6 4A6628:6 4A67FA:6 4A6800:4,6 4A6818:6 " +
			"4A6FDE:6 4A7119:6 4A810B:6 4A815C:6 4A8162:4,6 4A81AC:6 4A81FC:6 4A929B:6 4A9300:6 4A9369:6 4A93BF:6 4A9426:6 " +
			"4A9491:6 4A94FB:6 4A9573:6 4A95EA:6 4A9D44:3,3 4A9D94:3,3 4A9E6D:3,3 4A9EBD:3,3 4AA392:6 4AA39C:4,3 4AA5EA:6 " +
			"4AA5F0:4,9 4AA638:6 4AA63E:4,9 4AA868:3,3 4AA8EA:6 4AA8F0:4,9 4AA92D:6 4AA933:4,6 4AA985:6 4AA98B:4,9 4AA9BA:9 " +
			"4AACA5:6 4AACAB:4,9 4AACF3:6 4AACF9:4,9 4AAD4C:3,3 4AB012:6 4AB0AB:3,3 4ABA9A:3,3 4ABE31:3,3 ";

		public class Block {
			public uint Va;
			public int[] Lens;
			public int Bytes { get { return Lens.Sum(); } }
		}

		public static List<Block> Blocks() {
			return _BLOCKS.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( s => {
				string[] a = s.Split( ':' );
				return new Block { Va = Convert.ToUInt32( a[0], 16 ), Lens = a[1].Split( ',' ).Select( int.Parse ).ToArray() };
			} ).ToList();
		}

		// ---- The runtime: Intel's two 2,048-entry tables (16 KB, they stay in the CPU's cache), then the two lookups ----

		// (a few lines of x86 with short jumps to labels)...
		class _Asm {
			public List<byte> C = new List<byte>();
			readonly Dictionary<string, int> _Labels = new Dictionary<string, int>();
			readonly List<Tuple<int, string>> _Jumps = new List<Tuple<int, string>>();
			public _Asm B( params int[] a ) { foreach( int x in a ) C.Add( (byte)x ); return this; }
			public _Asm D( uint n ) { C.AddRange( BitConverter.GetBytes( n ) ); return this; }
			public _Asm J( int nOp, string sTo ) { C.Add( (byte)nOp ); _Jumps.Add( Tuple.Create( C.Count, sTo ) ); C.Add( 0 ); return this; }
			public _Asm L( string s ) { _Labels[s] = C.Count; return this; }
			public byte[] Done() {
				foreach( var j in _Jumps ) {
					int d = _Labels[j.Item2] - (j.Item1 + 1);
					if( d < -128 || d > 127 ) throw new InvalidOperationException( "short jump out of reach" );
					C[j.Item1] = (byte)(sbyte)d;
				}
				return C.ToArray();
			}
		}

		// rcpss of eax's bits into eax, as IntelSse.RcpBits: keeps ebx, ecx and the rest (edx and the flags are not kept)...
		static byte[] _RcpLookup( uint nTable ) {
			return new _Asm()
				.B( 0x53 )									// push ebx
				.B( 0x8B, 0xD0 )							// mov edx, eax
				.B( 0x81, 0xE2 ).D( 0x7FFFFFFF )			// and edx, 7FFFFFFFh
				.B( 0x81, 0xFA ).D( 0x7F800000 )			// cmp edx, 7F800000h
				.J( 0x77, "nan" )							// ja nan
				.B( 0x8B, 0xD8 )							// mov ebx, eax
				.B( 0x81, 0xE3 ).D( 0x80000000 )			// and ebx, 80000000h (the sign)
				.B( 0xC1, 0xEA, 23 )						// shr edx, 23 (the exponent)
				.J( 0x74, "zero" )							// jz zero
				.B( 0x81, 0xFA ).D( 255 )					// cmp edx, 255
				.J( 0x74, "sign" )							// je sign (infinity)
				.B( 0xF7, 0xDA )							// neg edx
				.B( 0x81, 0xC2 ).D( 253 )					// add edx, 253
				.J( 0x7E, "sign" )							// jle sign (too small)
				.B( 0xC1, 0xE2, 23 )						// shl edx, 23
				.B( 0x0B, 0xDA )							// or ebx, edx
				.B( 0xC1, 0xE8, 12 )						// shr eax, 12
				.B( 0x25 ).D( 0x7FF )						// and eax, 7FFh
				.B( 0x8B, 0x04, 0x85 ).D( nTable )			// mov eax, [eax*4 + table]
				.B( 0x0B, 0xC3, 0x5B, 0xC3 )				// or eax, ebx; pop ebx; ret
				.L( "zero" ).B( 0x8B, 0xC3 ).B( 0x0D ).D( 0x7F800000 ).B( 0x5B, 0xC3 )	// signed infinity
				.L( "sign" ).B( 0x8B, 0xC3, 0x5B, 0xC3 )	// signed zero
				.L( "nan" ).B( 0x0D ).D( 0x400000 ).B( 0x5B, 0xC3 )	// quieted
				.Done();
		}

		// rsqrtss of eax's bits into eax, as IntelSse.RsqBits: keeps every register but edx (and the flags)...
		static byte[] _RsqLookup( uint nTable ) {
			return new _Asm()
				.B( 0x8B, 0xD0 )							// mov edx, eax
				.B( 0x81, 0xE2 ).D( 0x7FFFFFFF )			// and edx, 7FFFFFFFh
				.B( 0x81, 0xFA ).D( 0x7F800000 )			// cmp edx, 7F800000h
				.J( 0x77, "nan" )							// ja nan
				.B( 0x85, 0xC0 )							// test eax, eax
				.J( 0x78, "neg" )							// js neg
				.B( 0xC1, 0xEA, 23 )						// shr edx, 23
				.J( 0x74, "pzero" )							// jz pzero
				.B( 0x81, 0xFA ).D( 255 )					// cmp edx, 255
				.J( 0x74, "pinf" )							// je pinf
				.B( 0x83, 0xE2, 0xFE )						// and edx, -2
				.B( 0x83, 0xEA, 126 )						// sub edx, 126
				.B( 0xD1, 0xFA )							// sar edx, 1
				.B( 0xC1, 0xE2, 23 )						// shl edx, 23
				.B( 0xC1, 0xE8, 13 )						// shr eax, 13
				.B( 0x25 ).D( 0x7FF )						// and eax, 7FFh
				.B( 0x8B, 0x04, 0x85 ).D( nTable )			// mov eax, [eax*4 + table]
				.B( 0x2B, 0xC2, 0xC3 )						// sub eax, edx; ret
				.L( "pzero" ).B( 0xB8 ).D( 0x7F800000 ).B( 0xC3 )
				.L( "pinf" ).B( 0x33, 0xC0, 0xC3 )
				.L( "neg" ).B( 0xC1, 0xEA, 23 ).J( 0x74, "nzero" ).B( 0xB8 ).D( 0xFFC00000 ).B( 0xC3 )
				.L( "nzero" ).B( 0xB8 ).D( 0xFF800000 ).B( 0xC3 )
				.L( "nan" ).B( 0x0D ).D( 0x400000 ).B( 0xC3 )
				.Done();
		}

		// The tables and lookups to sit at address nBase; nRcp / nRsq: where each lookup starts...
		public static byte[] Runtime( uint nBase, out uint nRcp, out uint nRsq ) {
			byte[] a = new byte[RUNTIME_CODE];
			for( uint i = 0; i < TABLE_ENTRIES; i++ ) {
				Array.Copy( BitConverter.GetBytes( IntelSse.RcpBits( 0x3F800000u | i << 12 ) & 0x7FFFFFu ), 0, a, RUNTIME_RCP + i * 4, 4 );	// (Intel's mantissas)
				Array.Copy( BitConverter.GetBytes( IntelSse.RsqBits( 0x3F000000u + (i << 13) ) ), 0, a, RUNTIME_RSQ + i * 4, 4 );
			}
			List<byte> c = new List<byte>( a );
			nRcp = nBase + (uint)c.Count;
			c.AddRange( _RcpLookup( nBase + RUNTIME_RCP ) );
			while( c.Count % 16 != 0 ) c.Add( 0xCC );
			nRsq = nBase + (uint)c.Count;
			c.AddRange( _RsqLookup( nBase + RUNTIME_RSQ ) );
			while( c.Count % 16 != 0 ) c.Add( 0xCC );
			return c.ToArray();
		}

		// ---- One site ----

		class Site {
			public bool Scalar, Rcp, RegSrc, BaseEsp;
			public int Dst, Src, Rm, Sib = -1, Disp;
		}

		static Site _Decode( byte[] b ) {
			Site s = new Site();
			int i = 0;
			if( b[0] == 0xF3 ) { s.Scalar = true; i = 1; }
			if( b[i] != 0x0F || (b[i + 1] != 0x52 && b[i + 1] != 0x53) ) throw new InvalidDataException( "not rcp / rsqrt: " + BitConverter.ToString( b ) );
			s.Rcp = b[i + 1] == 0x53;
			if( !s.Scalar && s.Rcp ) throw new InvalidDataException( "rcpps is not among the sites" );
			int m = b[i + 2], nMod = m >> 6;
			s.Dst = (m >> 3) & 7;
			s.Rm = m & 7;
			int n = i + 3;
			if( nMod == 3 ) {
				s.RegSrc = true;
				s.Src = s.Rm;
			} else {
				if( s.Rm == 4 ) {
					s.Sib = b[n++];
					if( (s.Sib & 7) == 5 && nMod == 0 ) throw new InvalidDataException( "an operand with no base register" );
					s.BaseEsp = (s.Sib & 7) == 4;
				} else if( s.Rm == 5 && nMod == 0 ) {
					throw new InvalidDataException( "an absolute operand" );
				}
				if( nMod == 1 ) s.Disp = (sbyte)b[n++];
				else if( nMod == 2 ) { s.Disp = BitConverter.ToInt32( b, n ); n += 4; }
			}
			if( n != b.Length ) throw new InvalidDataException( "site length " + b.Length + ", decoded " + n );
			return s;
		}

		// The site's work, done with the lookups, for code that starts at nAt.  Keeps every register and flag but the destination's
		// lanes the instruction writes: the flags through lahf / seto and back (sahf, and OF from add al, 7Fh), each result put in
		// its lane with pinsrw (the other lanes untouched, no store and reload)...
		public static byte[] Emulate( byte[] aSite, uint nAt, uint nRcp, uint nRsq ) {
			Site s = _Decode( aSite );
			const int ADJ = 12;										// push eax, ecx, edx
			bool bStack = s.RegSrc && !s.Scalar;					// (a packed register source: its lanes kept on the stack while they are read)
			List<byte> c = new List<byte>();
			c.AddRange( new byte[] { 0x50, 0x51, 0x52 } );			// push eax; push ecx; push edx
			c.AddRange( new byte[] { 0x9F, 0x0F, 0x90, 0xC0, 0x8B, 0xC8 } );		// lahf; seto al; mov ecx, eax (the flags)
			if( bStack ) c.AddRange( new byte[] { 0x83, 0xEC, 0x10, 0x0F, 0x11, (byte)(s.Src << 3 | 4), 0x24 } );	// sub esp, 16; movups [esp], xmmSrc
			for( int k = 0; k < (s.Scalar ? 1 : 4); k++ ) {
				if( bStack ) {
					c.AddRange( new byte[] { 0x8B, 0x44, 0x24, (byte)(4 * k) } );			// mov eax, [esp+4k]
				} else if( s.RegSrc ) {
					c.AddRange( new byte[] { 0x66, 0x0F, 0x7E, (byte)(0xC0 | s.Src << 3) } );	// movd eax, xmmSrc
				} else {
					c.Add( 0x8B );															// mov eax, <the site's operand> + 4k
					c.Add( (byte)(0x80 | s.Rm) );
					if( s.Sib >= 0 ) c.Add( (byte)s.Sib );
					c.AddRange( BitConverter.GetBytes( s.Disp + (s.BaseEsp ? ADJ : 0) + 4 * k ) );
				}
				uint nTo = s.Rcp ? nRcp : nRsq;
				c.Add( 0xE8 );																// call lookup
				c.AddRange( BitConverter.GetBytes( (int)(nTo - (nAt + (uint)c.Count + 4)) ) );
				c.AddRange( new byte[] { 0x66, 0x0F, 0xC4, (byte)(0xC0 | s.Dst << 3), (byte)(2 * k) } );		// pinsrw xmmDst, eax, 2k
				c.AddRange( new byte[] { 0xC1, 0xE8, 0x10 } );							// shr eax, 16
				c.AddRange( new byte[] { 0x66, 0x0F, 0xC4, (byte)(0xC0 | s.Dst << 3), (byte)(2 * k + 1) } );	// pinsrw xmmDst, eax, 2k+1
			}
			if( bStack ) c.AddRange( new byte[] { 0x83, 0xC4, 0x10 } );				// add esp, 16
			c.AddRange( new byte[] { 0x8B, 0xC1, 0x04, 0x7F, 0x9E } );					// mov eax, ecx; add al, 7Fh; sahf
			c.AddRange( new byte[] { 0x5A, 0x59, 0x58 } );								// pop edx; pop ecx; pop eax
			return c.ToArray();
		}

		// ---- The file ----

		static uint _Align( uint n, uint a ) { return (n + a - 1) / a * a; }

		public static string TextSha1( byte[] a ) {
			int pe = BitConverter.ToInt32( a, 0x3C ), nOpt = pe + 24, nSec = nOpt + BitConverter.ToUInt16( a, pe + 20 );
			uint nRaw = BitConverter.ToUInt32( a, nSec + 20 ), nRawBytes = BitConverter.ToUInt32( a, nSec + 16 );
			if( System.Text.Encoding.ASCII.GetString( a, nSec, 5 ) != ".text" || nRaw + nRawBytes > a.Length ) return "";
			using( SHA1 H = SHA1.Create() ) return BitConverter.ToString( H.ComputeHash( a, (int)nRaw, (int)nRawBytes ) ).Replace( "-", "" ).ToLowerInvariant();
		}

		// A patched copy of a 2003 pasm.exe (or a worker's renamed copy of it); throws when the file is another build...
		public static byte[] Patch( byte[] a ) {
			if( TextSha1( a ) != TEXT_SHA1 ) throw new InvalidDataException( "not the 2003 pasm.exe (its code section is another build), or already patched" );
			int pe = BitConverter.ToInt32( a, 0x3C ), nOpt = pe + 24;
			int nSections = BitConverter.ToUInt16( a, pe + 6 ), nSec = nOpt + BitConverter.ToUInt16( a, pe + 20 );
			uint nSecAlign = BitConverter.ToUInt32( a, nOpt + 32 ), nFileAlign = BitConverter.ToUInt32( a, nOpt + 36 ), nHeaders = BitConverter.ToUInt32( a, nOpt + 60 );
			if( BitConverter.ToUInt32( a, nOpt + 28 ) != _IMAGE_BASE || (BitConverter.ToUInt16( a, pe + 22 ) & 1) == 0 ) throw new InvalidDataException( "the image could relocate" );
			if( nSec + 40 * (nSections + 1) > nHeaders ) throw new InvalidDataException( "no room for another section header" );
			uint nEndVa = 0, nEndRaw = 0;
			for( int k = 0; k < nSections; k++ ) {
				int h = nSec + 40 * k;
				nEndVa = Math.Max( nEndVa, BitConverter.ToUInt32( a, h + 12 ) + BitConverter.ToUInt32( a, h + 8 ) );
				nEndRaw = Math.Max( nEndRaw, BitConverter.ToUInt32( a, h + 20 ) + BitConverter.ToUInt32( a, h + 16 ) );
			}
			if( nEndRaw != a.Length ) throw new InvalidDataException( "data after the last section" );
			uint nVa = _Align( nEndVa, nSecAlign ), nRaw = _Align( nEndRaw, nFileAlign ), nBase = _IMAGE_BASE + nVa;
			Func<uint, int> Off = va => (int)(va - _IMAGE_BASE);	// (.text: file offset = RVA)
			uint nRcp, nRsq;
			List<byte> c = new List<byte>( Runtime( nBase, out nRcp, out nRsq ) );
			byte[] o = (byte[])a.Clone();
			foreach( Block B in Blocks() ) {
				uint nStub = nBase + (uint)c.Count;
				byte[] aSite = new byte[B.Lens[0]];
				Array.Copy( a, Off( B.Va ), aSite, 0, aSite.Length );
				c.AddRange( Emulate( aSite, nStub, nRcp, nRsq ) );
				for( int i = 1, n = B.Lens[0]; i < B.Lens.Length; n += B.Lens[i++] ) {
					for( int j = 0; j < B.Lens[i]; j++ ) c.Add( a[Off( B.Va ) + n + j] );		// (the moved instruction, as it was)
				}
				uint nBack = B.Va + (uint)B.Bytes;
				c.Add( 0xE9 );
				c.AddRange( BitConverter.GetBytes( (int)(nBack - (nBase + (uint)c.Count + 4)) ) );
				int p = Off( B.Va );
				o[p] = 0xE9;
				Array.Copy( BitConverter.GetBytes( (int)(nStub - (B.Va + 5)) ), 0, o, p + 1, 4 );
				for( int j = 5; j < B.Bytes; j++ ) o[p + j] = 0x90;
			}
			uint nBytes = (uint)c.Count, nRawBytes = _Align( nBytes, nFileAlign );
			byte[] r = new byte[nRaw + nRawBytes];
			Array.Copy( o, r, o.Length );
			c.CopyTo( r, (int)nRaw );
			int hdr = nSec + 40 * nSections;
			System.Text.Encoding.ASCII.GetBytes( ".intlsse" ).CopyTo( r, hdr );
			BitConverter.GetBytes( nBytes ).CopyTo( r, hdr + 8 );
			BitConverter.GetBytes( nVa ).CopyTo( r, hdr + 12 );
			BitConverter.GetBytes( nRawBytes ).CopyTo( r, hdr + 16 );
			BitConverter.GetBytes( nRaw ).CopyTo( r, hdr + 20 );
			BitConverter.GetBytes( 0x60000020u ).CopyTo( r, hdr + 36 );					// code, execute, read
			BitConverter.GetBytes( (ushort)(nSections + 1) ).CopyTo( r, pe + 6 );
			BitConverter.GetBytes( _Align( nVa + nBytes, nSecAlign ) ).CopyTo( r, nOpt + 56 );	// SizeOfImage
			BitConverter.GetBytes( 0u ).CopyTo( r, nOpt + 64 );							// (no checksum)
			return r;
		}

		// unpasm intelpasm <pasm.exe> [<patched copy>]...
		public static int Run( string[] asArgs ) {
			if( asArgs.Length < 2 || asArgs.Contains( "--help" ) ) {
				Console.WriteLine( "unpasm intelpasm <pasm.exe> [<patched copy .exe>]" );
				Console.WriteLine();
				Console.WriteLine( "  Writes a copy of the 2003 pasm.exe whose rcpss / rsqrtss / rsqrtps give Intel's results on any CPU, so that" );
				Console.WriteLine( "  it compiles the same bytes on an AMD PC as on the Intel PC retail was built on. pasm.exe itself is not changed." );
				Console.WriteLine( "  Default copy: pasm_intel.exe beside it." );
				return asArgs.Contains( "--help" ) ? 0 : 1;
			}
			string sIn = asArgs[1], sOut = asArgs.Length > 2 ? asArgs[2] : Path.Combine( Path.GetDirectoryName( Path.GetFullPath( sIn ) ), "pasm_intel.exe" );
			byte[] r;
			try {
				r = Patch( File.ReadAllBytes( sIn ) );
			} catch( Exception e ) {
				Console.Error.WriteLine( "unpasm intelpasm: " + sIn + ": " + e.Message );
				return 2;
			}
			File.WriteAllBytes( sOut, r );
			Console.WriteLine( "Wrote {0}: {1} sites patched, {2} bytes.", sOut, Blocks().Count, r.Length );
			return 0;
		}
	}
}
