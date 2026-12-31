// GcGeo.cs - a GameCube world's recovered geometry put back: the "#! gc..." lines of its data file rebuild the source
// triangles the disc's compile no longer holds whole (we16multi16: the studio's 4,965 uncut triangles, their order, exact
// places and normals), as a new segment section of the .wld unpasm has just written for that world.
//
// Every number points into unpasm's own decompile of the world and says only how far the recovered value is from it, so the
// lines rebuild nothing without the user's own mst:
//   #! gcgeo <SHA-256>          the decompiled segment section these lines are keyed to (another unpasm's: nothing is changed)
//   #! gcseg <k>                the new segment takes decompiled segment k's name, skin and padding
//   #! gcmtl <seg>.<mtl> [c9]   a material record copied from the decompile, in order ("c9": its slot 9, the lightmap name, cleared)
//   #! gcv <k> [n<j>] <c>:<d>.. a vertex: decompiled vertex k (its normal from vertex j), each column c of its 47 floats moved d
//                               float steps (ordered bit patterns, so that 0.0 and -0.0 stay apart)
//   #! gctri <m> <i> ..         material m's vertex indices, in order (several lines append)
// The segment section's layout is the one ApeFile reads and writes (Ape.cs)...
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Unpasm {
	public static class GcGeo {
		const int _MTL_BYTES = 1692, _VERT_FLOATS = 47, _INDEX_BYTES = 20, _SLOT9 = 8 + 16 * 9;

		static ushort _U16( byte[] a, int o ) { return BitConverter.ToUInt16( a, o ); }
		static int _I32( byte[] a, int o ) { return BitConverter.ToInt32( a, o ); }

		// Where the segment section starts (everything before it: header, lights, objects, fogs, shapes, vis volumes, portals)...
		static int _SegmentsAt( byte[] a, out int nSegs ) {
			int nb = _U16( a, 32 ), nvv = _U16( a, 34 ), nl = _U16( a, 36 ), nvp = _U16( a, 38 ), no = _U16( a, 40 ), nf = _U16( a, 42 ), nsh = _U16( a, 46 );
			nSegs = _U16( a, 44 );
			int o = 132 + 176 * nb + 228 * nl;
			for( int i = 0; i < no; i++ ) o += 112 + _I32( a, o + 68 );
			o += 44 * nf;
			for( int i = 0; i < nsh; i++ ) o += 88 + _I32( a, o + 68 );
			return o + 74792 * nvv + 124 * nvp;
		}

		class _Seg {
			public byte[] Head;					// name 16, skin, (counts), padding 16
			public List<byte[]> Mtls = new List<byte[]>();
			public List<uint[]> Verts = new List<uint[]>();
		}

		static List<_Seg> _ReadSegs( byte[] a, int o, int nSegs ) {
			List<_Seg> L = new List<_Seg>();
			for( int s = 0; s < nSegs; s++ ) {
				_Seg g = new _Seg();
				g.Head = a.Skip( o ).Take( 48 ).ToArray();
				int nm = _I32( a, o + 20 ), nv = _I32( a, o + 24 ), ni = _I32( a, o + 28 );
				o += 48;
				for( int m = 0; m < nm; m++, o += _MTL_BYTES ) g.Mtls.Add( a.Skip( o ).Take( _MTL_BYTES ).ToArray() );
				for( int v = 0; v < nv; v++, o += 4 * _VERT_FLOATS ) {
					uint[] r = new uint[_VERT_FLOATS];
					Buffer.BlockCopy( a, o, r, 0, 4 * _VERT_FLOATS );
					g.Verts.Add( r );
				}
				o += _INDEX_BYTES * ni;
				L.Add( g );
			}
			if( o != a.Length ) throw new InvalidDataException( "the segments end at " + o + ", the file at " + a.Length );
			return L;
		}

		// (a float's bits as an ordered whole number, and back: -0.0 is -1, so that both zeros survive)...
		static long _Ord( uint u ) { return (u & 0x80000000u) == 0 ? u : -(long)(u & 0x7FFFFFFFu) - 1; }
		static uint _Bits( long s ) { return s >= 0 ? (uint)s : 0x80000000u | (uint)(-s - 1); }

		public static bool Has( IEnumerable<string> Lines ) { return Lines.Any( s => s.StartsWith( "#! gcgeo " ) ); }

		// The .wld's bytes with its segment section rebuilt from the lines; null (and why) when the lines do not fit it...
		public static byte[] Apply( byte[] a, IList<string> Lines, out string sWhy ) {
			sWhy = null;
			try {
				int nSegs, o = _SegmentsAt( a, out nSegs );
				List<_Seg> Base = _ReadSegs( a, o, nSegs );
				string sHash;
				using( SHA256 H = SHA256.Create() ) sHash = BitConverter.ToString( H.ComputeHash( a, o, a.Length - o ) ).Replace( "-", "" );
				List<uint[]> All = Base.SelectMany( g => g.Verts ).ToList();
				_Seg New = null;
				List<byte[]> Mtls = new List<byte[]>();
				List<uint[]> Verts = new List<uint[]>();
				Dictionary<int, List<uint>> Tris = new Dictionary<int, List<uint>>();
				bool bKeyed = false;
				foreach( string sLine in Lines ) {
					string[] w = sLine.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries );
					if( w.Length < 3 || w[0] != "#!" || !w[1].StartsWith( "gc" ) ) continue;
					switch( w[1] ) {
						case "gcgeo":
							if( !w[2].Equals( sHash, StringComparison.OrdinalIgnoreCase ) ) { sWhy = "the decompiled geometry is not the one the data file was made from"; return null; }
							bKeyed = true;
							break;
						case "gcseg":
							New = Base[int.Parse( w[2] )];
							break;
						case "gcmtl": {
							string[] sm = w[2].Split( '.' );
							byte[] m = (byte[])Base[int.Parse( sm[0] )].Mtls[int.Parse( sm[1] )].Clone();
							if( w.Length > 3 && w[3] == "c9" ) Array.Clear( m, _SLOT9, 16 );
							Mtls.Add( m );
							break;
						}
						case "gcv": {
							uint[] r = (uint[])All[int.Parse( w[2] )].Clone();
							int t = 3;
							if( t < w.Length && w[t][0] == 'n' ) {
								Array.Copy( All[int.Parse( w[t].Substring( 1 ) )], 3, r, 3, 3 );
								t++;
							}
							for( ; t < w.Length; t++ ) {
								int c = w[t].IndexOf( ':' ), nCol = int.Parse( w[t].Substring( 0, c ) );
								r[nCol] = _Bits( _Ord( r[nCol] ) + long.Parse( w[t].Substring( c + 1 ) ) );
							}
							Verts.Add( r );
							break;
						}
						case "gctri": {
							int m = int.Parse( w[2] );
							if( !Tris.ContainsKey( m ) ) Tris[m] = new List<uint>();
							for( int t = 3; t < w.Length; t++ ) Tris[m].Add( uint.Parse( w[t] ) );
							break;
						}
					}
				}
				if( !bKeyed || New == null ) { sWhy = "no #! gcgeo / gcseg line"; return null; }
				if( Enumerable.Range( 0, Mtls.Count ).Any( m => !Tris.ContainsKey( m ) || Tris[m].Count % 3 != 0 ) || Tris.Values.SelectMany( x => x ).Any( i => i >= Verts.Count ) ) {
					sWhy = "the triangle lists do not fit the materials and vertices";
					return null;
				}
				// (the new segment: the head of the one named, its counts, materials with their first index and count, vertices, indices)...
				int nIndices = Tris.Values.Sum( x => x.Count );
				MemoryStream S = new MemoryStream();
				S.Write( a, 0, o );
				byte[] h = (byte[])New.Head.Clone();
				Array.Copy( BitConverter.GetBytes( Mtls.Count ), 0, h, 20, 4 );
				Array.Copy( BitConverter.GetBytes( Verts.Count ), 0, h, 24, 4 );
				Array.Copy( BitConverter.GetBytes( nIndices ), 0, h, 28, 4 );
				S.Write( h, 0, h.Length );
				int nFirst = 0;
				for( int m = 0; m < Mtls.Count; m++ ) {
					byte[] b = Mtls[m];
					Array.Copy( BitConverter.GetBytes( nFirst ), 0, b, 1524, 4 );
					Array.Copy( BitConverter.GetBytes( Tris[m].Count ), 0, b, 1528, 4 );
					S.Write( b, 0, b.Length );
					nFirst += Tris[m].Count;
				}
				byte[] row = new byte[4 * _VERT_FLOATS];
				foreach( uint[] r in Verts ) {
					Buffer.BlockCopy( r, 0, row, 0, row.Length );
					S.Write( row, 0, row.Length );
				}
				byte[] ix = new byte[_INDEX_BYTES];
				for( int m = 0; m < Mtls.Count; m++ ) {
					foreach( uint i in Tris[m] ) {
						Array.Copy( BitConverter.GetBytes( i ), 0, ix, 0, 4 );
						S.Write( ix, 0, ix.Length );
					}
				}
				byte[] r2 = S.ToArray();
				Array.Copy( BitConverter.GetBytes( (ushort)1 ), 0, r2, 44, 2 );
				Array.Copy( BitConverter.GetBytes( r2.Length ), 0, r2, 8, 4 );
				return r2;
			} catch( Exception e ) {
				sWhy = e.Message;
				return null;
			}
		}
	}
}
