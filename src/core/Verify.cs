// Verify.cs - unpasm verify <retail mst> <rebuilt mst>: a rebuilt mst against retail's, entry by entry, with only pasm's memory
// bytes (README, "pasm's memory bytes") left out of the compare.  Ported from the project's scorers: masked2.py (object meshes),
// wmasked.py (worlds; its LIT class left out: here every colour byte counts), gtmask.py (AI graphs) and tex.py (DXT1 blocks)...
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Unpasm {
	public static class MstVerify {
		enum Kind { Exact, Mem, Diff, Size, Missing };

		class Result {
			public Kind How;
			public string Detail = "";
			public Result( Kind k, string s ) { How = k; Detail = s ?? ""; }
		}

		// A section of a file: what, where, how long...
		struct Sec {
			public string What;
			public int Off, Len;
			public Sec( string s, int o, int n ) { What = s; Off = o; Len = n; }
		}

		static uint _U32( byte[] a, int o ) { return BitConverter.ToUInt32( a, o ); }
		static ushort _U16( byte[] a, int o ) { return BitConverter.ToUInt16( a, o ); }

		static bool _Same( byte[] a, int oa, byte[] b, int ob, int n ) {
			if( oa < 0 || ob < 0 || oa + n > a.Length || ob + n > b.Length ) return false;
			for( int i = 0; i < n; i++ ) {
				if( a[oa + i] != b[ob + i] ) return false;
			}
			return true;
		}

		static bool _Equal( byte[] a, byte[] b ) {
			return a.Length == b.Length && _Same( a, 0, b, 0, a.Length );
		}

		static void _Set( byte[] m, int o, int n ) {
			for( int i = Math.Max( 0, o ); i < o + n && i < m.Length; i++ ) m[i] = 1;
		}

		// (the number of cuts before an offset: bisect_right( cuts, o - 1 ))...
		static int _Before( List<int> Cuts, long o ) {
			int n = 0;
			foreach( int c in Cuts ) {
				if( c < o ) n++;
			}
			return n;
		}

		// ---- Meshes ----

		static readonly Tuple<int, int, string>[] _MeshHdr = {
			Tuple.Create( 0, 16, "mesh hdr name" ), Tuple.Create( 16, 16, "mesh hdr sphere" ), Tuple.Create( 32, 24, "mesh hdr box" ),
			Tuple.Create( 56, 2, "mesh hdr flags" ), Tuple.Create( 58, 2, "mesh hdr collmask" ), Tuple.Create( 60, 12, "mesh hdr counts" ),
			Tuple.Create( 72, 32, "mesh hdr lod dist" ), Tuple.Create( 104, 32, "mesh hdr pointers" ) };

		static List<Sec> _Sections( byte[] a ) {
			XbMesh m = XbMesh.Read( a, uint.MaxValue );
			return m.Sections.Select( t => new Sec( t.Item1, (int)t.Item2, t.Item3 ) ).ToList();
		}

		// The bytes pasm writes from memory it never cleared (CKongToMLMesh::Convert): 1 = left out.  bWorld: a world's volume mesh,
		// whose name may start with four zero bytes...
		static byte[] _MeshMask( byte[] a, List<Sec> Secs, bool bWorld ) {
			byte[] m = new byte[a.Length];
			int z = 15;
			for( int i = 0; i < 16 && i < a.Length; i++ ) {
				if( a[i] == 0 ) { z = i; break; }
			}
			if( bWorld && a.Length > 16 && _U32( a, 0 ) == 0 && a[4] != 0 ) {
				z = 15;
				for( int i = 4; i < 16; i++ ) {
					if( a[i] == 0 ) { z = i; break; }
				}
			}
			_Set( m, z + 1, 15 - z );
			foreach( Sec s in Secs ) {
				int o = s.Off;
				switch( s.What ) {
					case "segment": _Set( m, o + 21, 3 ); break;
					case "material":
						if( o + 35 <= a.Length && a[o + 32] == 0 && a[o + 33] == 0 && a[o + 34] == 0 ) _Set( m, o + 35, 1 );
						_Set( m, o + 37, 1 ); _Set( m, o + 40, 4 );
						break;
					case "collision node":
						_Set( m, o + 13, 1 );
						if( o + 4 <= a.Length && _U32( a, o ) == 0 ) _Set( m, o + 12, 1 );
						break;
					case "light": _Set( m, o + 31, 1 ); _Set( m, o + 47, 1 ); break;
					case "collision indices":
						if( (o + s.Len) % 4 != 0 ) _Set( m, o + s.Len, 2 );
						break;
					case "collision normals":
						if( (s.Len / 12) % 2 != 0 ) _Set( m, o + s.Len, 4 );
						break;
				}
			}
			return m;
		}

		// For each byte, what retail's sections call it ("gap": none)...
		static string[] _KindMap( List<Sec> Secs, int n ) {
			string[] k = new string[n];
			for( int i = 0; i < n; i++ ) k[i] = "gap";
			foreach( var h in _MeshHdr ) {
				for( int i = h.Item1; i < h.Item1 + h.Item2 && i < n; i++ ) k[i] = h.Item3 == "mesh hdr name" ? "hdr name" : h.Item3;
			}
			foreach( Sec s in Secs ) {
				for( int i = s.Off; i < s.Off + s.Len && i < n; i++ ) k[i] = s.What;
			}
			return k;
		}

		// pasm's spare motifs (20 zero bytes nothing points at, between the first motif and the first register; its stack decides
		// whether a material gets them): the slots in a file, and how many materials lack an environment motif...
		static List<int> _Spares( byte[] a, List<Sec> Secs, out int nNeed ) {
			List<int> Mot = Secs.Where( s => s.What.EndsWith( "motif" ) ).Select( s => s.Off ).ToList();
			List<int> Regs = Secs.Where( s => s.What == "surface registers" || s.What == "light registers" ).Select( s => s.Off ).ToList();
			nNeed = Secs.Count( s => s.What == "material" ) - Secs.Where( s => s.What == "environment motif" ).Select( s => s.Off ).Distinct().Count();
			List<int> Cuts = new List<int>();
			if( Mot.Count == 0 || Regs.Count == 0 ) return Cuts;
			HashSet<int> M = new HashSet<int>( Mot );
			for( int o = Mot.Min(); o < Regs.Min(); o += 20 ) {
				if( !M.Contains( o ) && o + 20 <= a.Length && a.Skip( o ).Take( 20 ).All( x => x == 0 ) ) Cuts.Add( o );
			}
			return Cuts;
		}

		static byte[] _Cut( byte[] b, List<int> Cuts ) {
			List<byte> nb = new List<byte>( b.Length );
			int at = 0;
			foreach( int c in Cuts.Concat( new[] { b.Length } ) ) {
				for( int i = at; i < c && i < b.Length; i++ ) nb.Add( b[i] );
				at = c + 20;
			}
			return nb.ToArray();
		}

		// An object mesh of ours with its spare motifs taken out and each offset past them moved down where that gives retail's
		// word (masked2.py despare); null if the sizes still differ...
		static byte[] _MeshDespare( byte[] a, byte[] b, List<Sec> SecsA ) {
			List<Sec> SecsB;
			try { SecsB = _Sections( b ); } catch( Exception ) { return null; }
			int nNeed;
			List<int> Cuts = _Spares( b, SecsB, out nNeed );
			if( Cuts.Count == 0 || b.Length - 20 * Cuts.Count != a.Length ) return null;
			byte[] nb = _Cut( b, Cuts );
			for( int i = 0; i < nb.Length - 3; i += 4 ) {
				uint w = _U32( nb, i );
				if( w > Cuts[0] && w <= b.Length && !_Same( nb, i, a, i, 4 ) ) {
					uint w2 = (uint)(w - 20 * _Before( Cuts, w ));
					if( BitConverter.GetBytes( w2 ).SequenceEqual( a.Skip( i ).Take( 4 ) ) ) Array.Copy( a, i, nb, i, 4 );
				}
			}
			foreach( Sec s in SecsA.Where( x => x.What == "texture instance" ) ) {
				int o = s.Off + 24;
				if( o + 2 > nb.Length || o + 2 > a.Length ) continue;
				ushort w = _U16( nb, o );
				if( w > Cuts[0] && !_Same( nb, o, a, o, 2 ) ) {
					int w2 = w - 20 * _Before( Cuts, w );
					if( w2 >= 0 && (ushort)w2 == _U16( a, o ) ) Array.Copy( a, o, nb, o, 2 );
				}
			}
			string[] Km = _KindMap( SecsA, a.Length );
			for( int i = 0; i < nb.Length - 1; i += 2 ) {
				// (16-bit offsets in bytes no section claims: texture layer names)...
				if( Km[i] == "gap" && !_Same( nb, i, a, i, 2 ) ) {
					ushort w = _U16( nb, i );
					if( w > Cuts[0] ) {
						int w2 = w - 20 * _Before( Cuts, w );
						if( w2 >= 0 && (ushort)w2 == _U16( a, i ) ) Array.Copy( a, i, nb, i, 2 );
					}
				}
			}
			return nb;
		}

		static string _Kinds( Dictionary<string, int> c ) {
			return string.Join( " ", c.OrderByDescending( kv => kv.Value ).Take( 6 ).Select( kv => kv.Key.Replace( ' ', '_' ) + ":" + kv.Value ) );
		}

		static Result _Mesh( byte[] a, byte[] b ) {
			if( _Equal( a, b ) ) return new Result( Kind.Exact, null );
			List<Sec> SecsA;
			try { SecsA = _Sections( a ); } catch( Exception e ) { return new Result( Kind.Diff, "retail's could not be read: " + e.Message ); }
			bool bSpares = false;
			if( b.Length != a.Length ) {
				b = _MeshDespare( a, b, SecsA );
				if( b == null ) return new Result( Kind.Size, null );
				bSpares = true;
				if( _Equal( a, b ) ) return new Result( Kind.Mem, "spare motifs" );
			}
			byte[] m = _MeshMask( a, SecsA, false );
			string[] Km = null;
			Dictionary<string, int> c = new Dictionary<string, int>();
			for( int i = 0; i < a.Length; i++ ) {
				if( a[i] == b[i] || m[i] != 0 ) continue;
				if( Km == null ) Km = _KindMap( SecsA, a.Length );
				c[Km[i]] = (c.ContainsKey( Km[i] ) ? c[Km[i]] : 0) + 1;
			}
			if( c.Count == 0 ) return new Result( Kind.Mem, bSpares ? "spare motifs" : null );
			return new Result( Kind.Diff, _Kinds( c ) );
		}

		// ---- Worlds ----

		// (kinds that hold no offsets: a word 20*k off there is a real difference)...
		static readonly HashSet<string> _Data = new HashSet<string> { "vertices", "indices", "collision indices", "collision normals", "lightmap UVs",
			"collision packet", "basis vectors", "index counts", "collision root vertices", "collision intervals", "cell tree node", "portal", "plane",
			"light", "portal indices", "colours", "string", "game string", "spline points", "shape line", "shape box", "shape sphere", "shape cylinder",
			"mesh hdr sphere", "mesh hdr box", "mesh hdr flags", "mesh hdr collmask", "mesh hdr counts", "mesh hdr lod dist", "segment",
			"diffuse motif", "environment motif", "emissive motif", "specular motif" };

		class Piece {
			public string Name;
			public byte[] A;
			public int Base;
			public List<Sec> Secs = new List<Sec>();
			public byte[] Mask;
			public Piece( string s, byte[] a, int nBase ) { Name = s; A = a; Base = nBase; }
			public bool Add( string k, int o, int n ) {
				if( n > 0 && o >= 0 && o + n <= A.Length ) { Secs.Add( new Sec( k, o, n ) ); return true; }
				return false;
			}
			public bool IsMesh { get { return Name.StartsWith( "mesh " ); } }
		}

		static byte[] _Slice( byte[] a, long o, long n ) {
			if( o < 0 || n < 0 || o + n > a.Length ) throw new FormatException( "a piece runs past the end of the world" );
			byte[] r = new byte[n];
			Array.Copy( a, o, r, 0, n );
			return r;
		}

		// The vis data: only its volumes' keys are needed here (the volume key mask)...
		static Piece _VisPiece( byte[] a, int nBase ) {
			Piece p = new Piece( "vis", a, nBase );
			if( a.Length < 76 ) return p;
			p.Add( "vis header", 0, 76 );
			int nV = _U16( a, 4 );
			int pV = (int)_U32( a, 64 );
			for( int i = 0; i < nV; i++ ) {
				int o = pV + 124 * i;
				if( !p.Add( "volume", o, 124 ) ) break;
				p.Add( "volume key", o + 4, 12 );
			}
			return p;
		}

		class Split {
			public List<Piece> Pieces = new List<Piece>();
			public bool PadNotZero;
			public List<byte[]> Stack = new List<byte[]>();
		}

		// A world's pieces in file order: header | volume meshes | vis data | streaming data | init block, and the bytes between them.
		// Between meshes, zero bytes (utils_PadFileSize); before the vis data, the streaming data and the init block, one zero byte and
		// then whatever followed it on pasm's stack (ApeToWorldFile.cpp 1796, 1856, 1863, 1870)...
		static Split _Split( byte[] a ) {
			Split S = new Split();
			uint[] h = new uint[11];
			for( int i = 0; i < 11; i++ ) h[i] = _U32( a, 4 * i );
			int n = (int)h[1], po = (int)h[2], ps = (int)h[3];
			int[] offs = new int[n], sizes = new int[n];
			for( int i = 0; i < n; i++ ) { offs[i] = (int)_U32( a, po + 4 * i ); sizes[i] = (int)_U32( a, ps + 4 * i ); }
			int first = n > 0 ? offs[0] : (int)h[5];
			Piece t = new Piece( "header", _Slice( a, 0, first ), 0 );
			t.Add( "world header", 0, 44 ); t.Add( "mesh offsets", po, 4 * n ); t.Add( "mesh sizes", ps, 4 * n );
			S.Pieces.Add( t );
			for( int i = 0; i < n; i++ ) {
				Piece m = new Piece( string.Format( "mesh {0:000}", i ), _Slice( a, offs[i], sizes[i] ), offs[i] );
				foreach( var x in _MeshHdr ) m.Add( x.Item3, x.Item1, x.Item2 );
				List<Sec> Secs = _Sections( m.A );
				foreach( Sec s in Secs ) m.Add( s.What, s.Off, s.Len );
				m.Mask = _MeshMask( m.A, Secs, true );
				S.Pieces.Add( m );
			}
			S.Pieces.Add( _VisPiece( _Slice( a, h[5], h[6] ), (int)h[5] ) );
			if( h[8] != 0 ) {
				Piece s = new Piece( "streaming", _Slice( a, h[7], h[8] ), (int)h[7] );
				s.Add( "streaming data", 0, (int)h[8] );
				S.Pieces.Add( s );
			}
			Piece ini = new Piece( "init", _Slice( a, h[9], h[10] ), (int)h[9] );
			if( ini.A.Length >= 16 ) ini.Add( "init header", 0, 16 );
			S.Pieces.Add( ini );
			bool[] cov = new bool[a.Length];
			foreach( Piece q in S.Pieces ) {
				for( int i = q.Base; i < q.Base + q.A.Length; i++ ) cov[i] = true;
			}
			long[][] Ends = {
				new long[] { n > 0 ? offs[n - 1] + sizes[n - 1] : first, h[5] },
				new long[] { h[5] + h[6], (h[8] != 0 || h[7] != 0) ? h[7] : h[9] },
				new long[] { h[7] != 0 ? h[7] + h[8] : h[5] + h[6], h[9] } };
			foreach( long[] se in Ends ) {
				if( se[1] > se[0] ) {
					S.Stack.Add( _Slice( a, se[0], se[1] - se[0] ) );
					for( long i = se[0]; i < se[1]; i++ ) cov[i] = true;
				} else {
					S.Stack.Add( new byte[0] );
				}
			}
			for( int i = 0; i < a.Length; i++ ) {
				if( !cov[i] && a[i] != 0 ) S.PadNotZero = true;
			}
			return S;
		}

		// A volume mesh with its spare-motif slots taken out, each word that is an offset past them moved down where that gives
		// the other side's word; never in data that holds no offsets (wmasked.py despare)...
		static Piece _WorldDespare( Piece p, Piece q, List<int> Cuts ) {
			Func<long, long> Sh = o => o - 20 * _Before( Cuts, o );
			byte[] nb = _Cut( p.A, Cuts );
			Piece z = new Piece( p.Name, nb, p.Base );
			z.Secs = p.Secs.Select( s => new Sec( s.What, (int)Sh( s.Off ), s.Len ) ).ToList();
			int n = nb.Length;
			string[] Own = new string[n];
			for( int i = 0; i < n; i++ ) Own[i] = "";
			foreach( Sec s in z.Secs ) {
				for( int i = Math.Max( 0, s.Off ); i < s.Off + s.Len && i < n; i++ ) Own[i] = s.What;
			}
			byte[] b = q.A;
			int nMin = Math.Min( n, b.Length );
			for( int i = 0; i < nMin - 3; i += 4 ) {
				if( _Same( nb, i, b, i, 4 ) ) continue;
				uint v = _U32( nb, i );
				if( Cuts[0] < v && v <= p.A.Length && (uint)Sh( v ) == _U32( b, i ) && !Enumerable.Range( i, 4 ).Any( j => _Data.Contains( Own[j] ) ) ) Array.Copy( b, i, nb, i, 4 );
			}
			List<int> At16 = z.Secs.Where( s => s.What == "texture instance" ).Select( s => s.Off + 24 ).ToList();
			for( int i = 0; i < nMin - 1; i += 2 ) {
				if( Own[i] == "" ) At16.Add( i );
			}
			foreach( int i in At16 ) {
				// (16-bit offsets: a texture instance's, and those in bytes no section claims)...
				if( i < 0 || i + 2 > n || i + 2 > b.Length || _Same( nb, i, b, i, 2 ) ) continue;
				ushort v = _U16( nb, i );
				if( v > Cuts[0] ) {
					long v2 = Sh( v );
					if( v2 >= 0 && (ushort)v2 == _U16( b, i ) ) Array.Copy( b, i, nb, i, 2 );
				}
			}
			z.Mask = _MeshMask( nb, z.Secs, true );
			return z;
		}

		// pasm's spare motifs, all or none a world: every volume mesh of P has one for each of its materials without an environment
		// motif, and Q has none...
		static Dictionary<int, List<int>> _WorldSpares( List<Piece> P, List<Piece> Q ) {
			Dictionary<int, List<int>> R = new Dictionary<int, List<int>>();
			var L = new List<Tuple<int, List<int>, int>>();
			for( int i = 0; i < P.Count; i++ ) {
				if( !P[i].IsMesh ) continue;
				int nNeed;
				List<int> c = _Spares( P[i].A, P[i].Secs, out nNeed );
				L.Add( Tuple.Create( i, c, nNeed ) );
			}
			if( L.Count == 0 || !L.Any( x => x.Item2.Count > 0 ) || L.Any( x => x.Item2.Count != x.Item3 ) ) return R;
			foreach( Piece q in Q.Where( x => x.IsMesh ) ) {
				int nNeed;
				if( _Spares( q.A, q.Secs, out nNeed ).Count > 0 ) return R;
			}
			foreach( var x in L.Where( x => x.Item2.Count > 0 ) ) R[x.Item1] = x.Item2;
			return R;
		}

		static List<uint[]> _VolKeys( Piece p ) {
			return p.Secs.Where( s => s.What == "volume key" ).Select( s => new[] { _U32( p.A, s.Off ), _U32( p.A, s.Off + 4 ), _U32( p.A, s.Off + 8 ) } ).ToList();
		}

		static Result _World( byte[] a, byte[] b ) {
			if( _Equal( a, b ) ) return new Result( Kind.Exact, null );
			Split SA, SB;
			try { SA = _Split( a ); } catch( Exception e ) { return new Result( Kind.Diff, "retail's could not be read: " + e.Message ); }
			try { SB = _Split( b ); } catch( Exception e ) { return new Result( Kind.Diff, "could not be read: " + e.Message ); }
			List<Piece> PA = SA.Pieces, PB = SB.Pieces;
			List<string> Diffs = new List<string>();
			if( SA.PadNotZero || SB.PadNotZero ) Diffs.Add( "padding between meshes not zero" );
			for( int i = 0; i < SA.Stack.Count && i < SB.Stack.Count; i++ ) {
				byte[] x = SA.Stack[i], y = SB.Stack[i];
				if( (x.Length > 0 && x[0] != 0) || (y.Length > 0 && y[0] != 0) ) Diffs.Add( "padding's first byte not zero" );
			}
			int nSpare = 0;
			if( PA.Count == PB.Count ) {
				foreach( var PQ in new[] { Tuple.Create( PA, PB ), Tuple.Create( PB, PA ) } ) {
					foreach( var kv in _WorldSpares( PQ.Item1, PQ.Item2 ) ) {
						PQ.Item1[kv.Key] = _WorldDespare( PQ.Item1[kv.Key], PQ.Item2[kv.Key], kv.Value );
						nSpare += kv.Value.Count;
					}
				}
			}
			if( PA.Count != PB.Count ) return new Result( Kind.Size, string.Format( "pieces {0}/{1}", PA.Count, PB.Count ) );
			List<string> Sized = new List<string>();
			for( int j = 0; j < PA.Count; j++ ) {
				Piece pa = PA[j], pb = PB[j];
				if( pa.Name == "vis" ) {
					// The volumes' keys (FVisVolume_t +4): a counter that runs through pasm's whole session, so its base is what pasm
					// compiled before this world.  Left out only where ours minus retail's is one constant over every volume
					// (keys 1 and 2 equal; a key of 0, a volume no walk entered, must be 0 in both)...
					List<uint[]> ka = _VolKeys( pa ), kb = _VolKeys( pb );
					if( ka.Count == kb.Count && ka.Count > 0 && Enumerable.Range( 0, ka.Count ).All( i => (ka[i][0] == 0) == (kb[i][0] == 0) && ka[i][1] == kb[i][1] && ka[i][2] == kb[i][2] )
						&& Enumerable.Range( 0, ka.Count ).Where( i => ka[i][0] != 0 ).Select( i => ka[i][0] - kb[i][0] ).Distinct().Count() == 1 ) {
						pa.Mask = new byte[pa.A.Length];
						foreach( Sec s in pa.Secs.Where( x => x.What == "volume key" ) ) _Set( pa.Mask, s.Off, 4 );
					}
				}
				if( pa.Name == "header" && a.Length != b.Length ) {
					// (offsets and sizes follow the pieces: only the counts are compared)...
					if( _U32( pa.A, 4 ) != _U32( pb.A, 4 ) || _U32( pa.A, 32 ) != _U32( pb.A, 32 ) ) Diffs.Add( "header: counts" );
					continue;
				}
				if( pa.A.Length != pb.A.Length ) { Sized.Add( pa.Name ); continue; }
				if( _Equal( pa.A, pb.A ) ) continue;
				Dictionary<string, int> c = new Dictionary<string, int>();
				for( int i = 0; i < pa.A.Length; i++ ) {
					if( pa.A[i] == pb.A[i] || (pa.Mask != null && pa.Mask[i] != 0) ) continue;
					string k = pa.Name.Split( ' ' )[0] + " gap";
					for( int s = pa.Secs.Count - 1; s >= 0; s-- ) {
						if( pa.Secs[s].Off <= i && i < pa.Secs[s].Off + pa.Secs[s].Len ) { k = pa.Secs[s].What; break; }
					}
					c[k] = (c.ContainsKey( k ) ? c[k] : 0) + 1;
				}
				if( c.Count > 0 ) Diffs.Add( pa.Name + ": " + _Kinds( c ) );
			}
			if( Sized.Count > 0 || (a.Length != b.Length && nSpare == 0) ) {
				return new Result( Kind.Size, Sized.Count > 0 ? "pieces of another size: " + string.Join( ",", Sized.Take( 6 ) ) : "another size" );
			}
			if( Diffs.Count > 0 ) return new Result( Kind.Diff, string.Join( "; ", Diffs.Take( 4 ) ) + (Diffs.Count > 4 ? "; ..." : "") );
			return new Result( Kind.Mem, nSpare > 0 ? "spare motifs" : null );
		}

		// ---- AI graphs ----

		// pasm writes the CAIGraph object as it sits in memory (AIGraph.cpp SaveToBinaryFile): header bytes 12-35 are heap pointers,
		// 36-47 the class's alignment, and after the vertices and points of interest come pointers to the hazard names...
		static byte[] _GtMask( byte[] a ) {
			if( a.Length < 48 ) return null;
			byte[] m = new byte[a.Length];
			foreach( int o in new[] { 12, 16, 24, 28, 32 } ) _Set( m, o, 4 );
			_Set( m, 36, 12 );
			int nv = _U16( a, 0 ), npoi = _U16( a, 2 ), nh = _U16( a, 8 );
			foreach( int nSize in new[] { 128, 160 } ) {
				long h = 48 + (long)nv * nSize + npoi * 16, e = h + nh * 4;
				if( e > a.Length ) continue;
				long p = e;
				for( int i = 0; i < nh && p >= 0; i++ ) {
					int z = Array.IndexOf( a, (byte)0, (int)p );
					p = z < 0 ? -1 : z + 1;
				}
				if( p == a.Length ) {
					_Set( m, (int)h, nh * 4 );
					return m;
				}
			}
			return null;
		}

		static Result _Gt( byte[] a, byte[] b ) {
			if( _Equal( a, b ) ) return new Result( Kind.Exact, null );
			if( a.Length != b.Length ) return new Result( Kind.Size, null );
			byte[] m = _GtMask( a );
			if( m == null ) return new Result( Kind.Diff, "layout not understood" );
			int n = 0;
			for( int i = 0; i < a.Length; i++ ) {
				if( a[i] != b[i] && m[i] == 0 ) n++;
			}
			return n == 0 ? new Result( Kind.Mem, null ) : new Result( Kind.Diff, n + " bytes" );
		}

		// ---- Textures ----

		// A DXT1 block's opaque texels (three-colour mode: index 3 is see-through)...
		static int _Opaque( byte[] a, int o ) {
			ushort c0 = _U16( a, o ), c1 = _U16( a, o + 2 );
			uint ix = _U32( a, o + 4 );
			if( c0 > c1 ) return 16;
			int n = 0;
			for( int i = 0; i < 16; i++ ) {
				if( ((ix >> (2 * i)) & 3) != 3 ) n++;
			}
			return n;
		}

		// Equal, equal apart from DXT1 blocks with exactly one opaque texel (bytes pasm's compressor leaves from memory), or different...
		static Result _Texture( byte[] a, byte[] b ) {
			if( _Equal( a, b ) ) return new Result( Kind.Exact, null );
			if( a.Length != b.Length || a.Length < 128 ) return new Result( Kind.Diff, null );
			int w = _U16( a, 28 ), h = _U16( a, 30 );
			bool bSmall = a.Length < 128 + w * h;
			HashSet<int> Blocks = new HashSet<int>();
			for( int i = 0; i < a.Length; i++ ) {
				if( a[i] == b[i] ) continue;
				if( i < 128 || !bSmall ) return new Result( Kind.Diff, null );
				Blocks.Add( 128 + (i - 128) / 8 * 8 );
			}
			foreach( int o in Blocks ) {
				if( o + 8 > a.Length || _Opaque( a, o ) != 1 || _Opaque( b, o ) != 1 ) return new Result( Kind.Diff, null );
			}
			return new Result( Kind.Mem, null );
		}

		// ---- The command ----

		public static int Run( string[] asArgs ) {
			List<string> Args = asArgs.Skip( 1 ).Where( s => !s.StartsWith( "-" ) ).ToList();
			bool bAll = asArgs.Contains( "-v" ) || asArgs.Contains( "--all" );
			if( Args.Count != 2 || asArgs.Contains( "--help" ) ) {
				Console.WriteLine( "unpasm verify <retail .mst> <rebuilt .mst> [--all]" );
				Console.WriteLine();
				Console.WriteLine( "  Compares a rebuilt mst with retail's, entry by entry. Only pasm's memory bytes are left out (the README's" );
				Console.WriteLine( "  \"pasm's memory bytes\"); every other byte must be retail's. The game's textures are listed apart: they are" );
				Console.WriteLine( "  compressed a second time and cannot come back (the README's \"How close it comes to retail\")." );
				Console.WriteLine( "  --all  names every entry that differs, not the first 12 of each kind." );
				Console.WriteLine( "  Exit code: 0 byte-matched, 1 not, 2 an mst could not be read." );
				return asArgs.Contains( "--help" ) ? 0 : 1;
			}
			Mst R, U;
			try {
				R = new Mst( Args[0] );
				U = new Mst( Args[1] );
			} catch( Exception e ) {
				Console.Error.WriteLine( "unpasm verify: " + e.Message );
				return 2;
			}
			using( R )
			using( U ) {
				Console.WriteLine( "Retail:  {0} ({1} entries)", Args[0], R.Entries.Count );
				Console.WriteLine( "Rebuilt: {0} ({1} entries)", Args[1], U.Entries.Count );
				Console.WriteLine();
				if( R.IsGameCube != U.IsGameCube || R.Version != U.Version || !R.CompilerVersions.SequenceEqual( U.CompilerVersions ) ) {
					Console.WriteLine( "The two msts' headers name other tool versions: {0} {1} against {2} {3}.", R.Version.ToString( "x8" ),
						string.Join( " ", R.CompilerVersions.Select( x => x.ToString( "X" ) ) ), U.Version.ToString( "x8" ), string.Join( " ", U.CompilerVersions.Select( x => x.ToString( "X" ) ) ) );
					Console.WriteLine();
				}
				// (each of retail's entries, by kind: the kinds in the README's table)...
				string[] Order = { "Worlds (.wld)", "Lightmap textures (.tga)", "Object meshes (.ape)", "AI graphs (.gt)", "Animations (.mtx)", "Cameras (.cam)",
					"Tables (.csv)", "Particles (.fpr)", "Load lists (.rdx)", "Sounds (.wvb)", "Sound banks (.sfb)", "Fonts (.fnt)", "Scripts (.sma)" };
				Dictionary<string, string> ByExt = new Dictionary<string, string> { { "wld", Order[0] }, { "ape", Order[2] }, { "gt", Order[3] }, { "mtx", Order[4] },
					{ "cam", Order[5] }, { "csv", Order[6] }, { "fpr", Order[7] }, { "rdx", Order[8] }, { "wvb", Order[9] }, { "sfb", Order[10] }, { "fnt", Order[11] }, { "sma", Order[12] } };
				const string sTex = "The game's textures (.tga)";
				var Tally = new Dictionary<string, Dictionary<Kind, List<string>>>();
				Action<string, Kind, string> Count = ( s, k, n ) => {
					if( !Tally.ContainsKey( s ) ) Tally[s] = new Dictionary<Kind, List<string>>();
					if( !Tally[s].ContainsKey( k ) ) Tally[s][k] = new List<string>();
					Tally[s][k].Add( n );
				};
				List<string> Other = new List<string>();
				int nDone = 0;
				foreach( MstEntry e in R.Entries ) {
					if( ++nDone % 500 == 0 ) Console.Error.Write( "\r  {0} of {1} entries compared...", nDone, R.Entries.Count );
					string sKind;
					bool bTex = false;
					if( e.Ext == "tga" ) {
						if( R.IsLightMap( e.Base ) ) sKind = Order[1];
						else { sKind = sTex; bTex = true; }
					} else if( !ByExt.TryGetValue( e.Ext, out sKind ) ) {
						sKind = "Other (." + e.Ext + ")";
						if( !Other.Contains( sKind ) ) Other.Add( sKind );
					}
					MstEntry f = U.Find( e.Name );
					if( f == null ) { Count( sKind, Kind.Missing, e.Name ); continue; }
					byte[] a = R.Read( e ), b = U.Read( f );
					Result r;
					if( bTex ) r = _Texture( a, b );
					else if( e.Ext == "ape" ) r = _Mesh( a, b );
					else if( e.Ext == "wld" ) r = _World( a, b );
					else if( e.Ext == "gt" ) r = _Gt( a, b );
					else r = new Result( _Equal( a, b ) ? Kind.Exact : a.Length == b.Length ? Kind.Diff : Kind.Size, null );
					Count( sKind, r.How, e.Name + (r.Detail.Length > 0 && (r.How == Kind.Diff || r.How == Kind.Size) ? " (" + r.Detail + ")" : "") );
				}
				Console.Error.Write( "\r" + new string( ' ', 50 ) + "\r" );
				bool bMatched = true;
				Func<List<string>, string> Names = L => string.Join( ", ", L.Take( bAll ? int.MaxValue : 12 ) ) + (L.Count > 12 && !bAll ? ", ..." : "");
				foreach( string sKind in Order.Concat( Other ).Concat( new[] { sTex } ) ) {
					if( !Tally.ContainsKey( sKind ) ) continue;
					var T = Tally[sKind];
					Func<Kind, int> N = k => T.ContainsKey( k ) ? T[k].Count : 0;
					int nAll = T.Values.Sum( L => L.Count ), nExact = N( Kind.Exact ), nMem = N( Kind.Mem ), nBad = N( Kind.Diff ) + N( Kind.Size ) + N( Kind.Missing );
					string sLine;
					if( sKind == sTex ) {
						sLine = string.Format( "{0} byte for byte, {1} equal apart from compressor leftovers, {2} differ (compressed a second time; expected){3}", nExact, nMem,
							N( Kind.Diff ) + N( Kind.Size ), N( Kind.Missing ) > 0 ? string.Format( ", {0} missing", N( Kind.Missing ) ) : "" );
						if( N( Kind.Missing ) > 0 ) bMatched = false;
					} else {
						if( nBad == 0 && nMem == 0 ) sLine = "all byte for byte";
						else if( nBad == 0 ) sLine = nExact > 0 ? string.Format( "{0} byte for byte, {1} equal apart from pasm's memory bytes", nExact, nMem ) : "all equal apart from pasm's memory bytes";
						else {
							sLine = string.Format( "NOT MATCHED: {0} byte for byte, {1} equal apart from pasm's memory bytes, {2} differ, {3} another size, {4} missing", nExact, nMem, N( Kind.Diff ), N( Kind.Size ), N( Kind.Missing ) );
							bMatched = false;
						}
					}
					Console.WriteLine( "{0,-28} {1,5}  {2}", sKind, nAll, sLine );
					if( sKind != sTex ) {
						foreach( Kind k in new[] { Kind.Diff, Kind.Size, Kind.Missing } ) {
							if( N( k ) > 0 ) Console.WriteLine( "{0,-36}{1}: {2}", "", k == Kind.Diff ? "differ" : k == Kind.Size ? "another size" : "missing", Names( T[k] ) );
						}
					} else if( N( Kind.Missing ) > 0 ) {
						Console.WriteLine( "{0,-36}missing: {1}", "", Names( T[Kind.Missing] ) );
					}
				}
				// (the directory: entries only in the rebuilt mst, and flags)...
				Console.WriteLine();
				HashSet<string> InR = new HashSet<string>( R.Entries.Select( e => e.Name ), StringComparer.OrdinalIgnoreCase );
				var Extra = U.Entries.Where( e => !InR.Contains( e.Name ) ).ToList();
				int nExtraLm = Extra.Count( e => e.Ext == "tga" && U.IsLightMap( e.Base ) );
				var ExtraOther = Extra.Where( e => !(e.Ext == "tga" && U.IsLightMap( e.Base )) ).Select( e => e.Name ).ToList();
				Console.WriteLine( "Only in the rebuilt mst: {0} lightmap textures pasm bakes for placed objects (nothing refers to them; retail's mst left them out){1}",
					nExtraLm, ExtraOther.Count > 0 ? string.Format( ", and {0} more: {1}", ExtraOther.Count, Names( ExtraOther ) ) : "" );
				if( R.HasEntryFlags && U.HasEntryFlags ) {
					var Flags = R.Entries.Select( e => Tuple.Create( e, U.Find( e.Name ) ) ).Where( t => t.Item2 != null && t.Item1.Flags != t.Item2.Flags ).ToList();
					if( Flags.Count > 0 ) {
						Console.WriteLine( "Directory flags unlike retail's (retail / rebuilt): {0}", Names( Flags.Select( t => string.Format( "{0} {1}/{2}", t.Item1.Name, t.Item1.Flags, t.Item2.Flags ) ).ToList() ) );
						Console.WriteLine( "  (the vertex-lit mark: known for godm_drill, gomkskiff00 and gowrcwalk02, whose own bytes are retail's; the README's \"How close it comes to retail\")" );
					}
				}
				Console.WriteLine();
				Console.WriteLine( bMatched ? "BYTE-MATCHED: every entry is retail's bytes apart from pasm's memory bytes, except the game's textures (compressed a second time)."
					: "NOT BYTE-MATCHED: see the lines marked NOT MATCHED above." );
				return bMatched ? 0 : 1;
			}
		}
	}
}
