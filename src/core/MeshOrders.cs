//////////////////////////////////////////////////////////////////////////////////////
// MeshOrders.cs - the object meshes' solved orders and positions, saved and put back without a search.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The searches for the art's order and floats (StripOrder, StripInvert, _SegmentSum, the material passes, SphereFit,
// PasmLmUV, PasmNormal, ComboOrder) take hours over all the meshes and always end the same.  What they found is saved as
// the difference from the mesh decompiled with none of them (Decompile.Plain: the compiled order, each position and normal
// by the plain transform), one file a mesh, Meshes\<mesh>.txt in the recovered data:
//
//   base <sha1>                 the plain decompile it was made from (so the compiled mesh, and this code)
//   out <sha1>                  the .ape it gives
//   right <lists> <mtls> <spheres>   display lists the stripper draws as compiled, materials whose average position and
//                               segments (and header) whose sphere come out as compiled, all from the order put back
//   seg <s>
//   verts <refs>                the plain vertex each vertex is (only where they are not the same ones in the same order)
//   mtl <m> [<at>=<hex>...]     a material: plain material m of the segment, and the bytes that differ
//   tri <refs>                  its triangles: numbers of the plain segment's; n-m a run of them, n.r starting at corner r
//                               (3 to 5: the other way round), a/b/c vertices of its own
//   f <column> <steps>          a vertex float (ApeVert's 47, positions 0-2, normals 3-5) so many float steps from the plain
//                               one, vertex after vertex; v*n: n times
//
// No value of the master is in them.  A file is used only when the plain decompile is the one it was made from, the result
// is the .ape it was made from, and the stripper and the sums, run on it again, give all that "right" says; else the mesh is
// searched as before.  Written by "lmtools meshorders" from a full run's folder.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/22/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Unpasm {

	static class MeshOrders {
		public static string Folder;			// (the data's folder; null: every mesh is searched)
		public static int Used, NotUsed;		// (meshes put back from their file; those with a file that was not right for them)
		public static void PrintCounts() {
			if( Used + NotUsed > 0 ) Console.WriteLine( "unpasm: {0} meshes put back from their saved orders, {1} with a saved order that was not right for them (searched)", Used, NotUsed );
		}
		const int COLUMNS = ApeVert.BYTES / 4;

		// (by the master entry's name: 20 compiled meshes have none in them)
		public static bool Has( string sMesh ) { return Folder != null && File.Exists( Path.Combine( Folder, sMesh.ToLowerInvariant() + ".txt" ) ); }
		static string _Name( XbMesh Mesh ) { return (Mesh.EntryName ?? Mesh.Name).ToLowerInvariant(); }
		static string _File( XbMesh Mesh ) { return Path.Combine( Folder, _Name( Mesh ) + ".txt" ); }
		static string _Hash( byte[] a ) {
			using( SHA1Managed h = new SHA1Managed() ) return string.Concat( h.ComputeHash( a ).Select( b => b.ToString( "x2" ) ) );
		}

		// The mesh from its file, or null when it has none or the file is not right for it...
		public static ApeFile Replay( XbMesh Mesh, out string sAid ) {
			sAid = null;
			if( Folder == null || Mesh.GameCube || !File.Exists( _File( Mesh ) ) ) return null;
			string sWhy;
			ApeFile f = null;
			try {
				f = _Replay( Mesh, File.ReadAllLines( _File( Mesh ) ), out sAid, out sWhy );
			} catch( Exception e ) {
				sWhy = "not readable: " + e.Message;
			} finally {
				Decompile.PlainDone();
			}
			if( sWhy == null ) { Used++; return f; }
			NotUsed++;
			Console.WriteLine( "unpasm: {0}: saved order not used ({1}): searched", _Name( Mesh ), sWhy );
			return null;
		}

		static ApeFile _Replay( XbMesh Mesh, string[] asLines, out string sAid, out string sWhy ) {
			ApeFile f = Decompile.PlainMesh( Mesh, out sAid );
			string sBase = asLines.Where( l => l.StartsWith( "base " ) ).Select( l => l.Substring( 5 ).Trim() ).FirstOrDefault();
			string sOut = asLines.Where( l => l.StartsWith( "out " ) ).Select( l => l.Substring( 4 ).Trim() ).FirstOrDefault();
			int[] anRight = asLines.Where( l => l.StartsWith( "right " ) ).Select( l => l.Substring( 6 ).Split( ' ' ).Select( int.Parse ).ToArray() ).FirstOrDefault();
			if( sBase == null || sOut == null || anRight == null || anRight.Length != 3 ) { sWhy = "no base, out or right line"; return null; }
			if( _Hash( f.Write() ) != sBase ) { sWhy = "made from another decompile of the mesh"; return null; }
			_Apply( f, asLines );
			if( _Hash( f.Write() ) != sOut ) { sWhy = "does not give the file it was made from"; return null; }
			int[] an = Decompile.PlainRight( Mesh, f );
			for( int i = 0; i < 3; i++ ) if( an[i] < anRight[i] ) { sWhy = string.Format( "right: lists {0}, materials {1}, spheres {2}, not {3}", an[0], an[1], an[2], string.Join( ", ", anRight ) ); return null; }
			sWhy = null;
			return f;
		}

		//////////////////////////////////////////////////////////////////////////////////
		// Floats as whole numbers in their order (-0 just under 0), so a difference of them is in float steps...
		static long _Key( float f ) {
			int n = BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 );
			return n >= 0 ? n : -(long)(n & 0x7fffffff) - 1;
		}
		static float _Float( long n ) {
			return BitConverter.ToSingle( BitConverter.GetBytes( n >= 0 ? checked( (int)n ) : checked( (int)(-n - 1) ) | int.MinValue ), 0 );
		}
		static byte[] _Bytes( ApeVert v ) { BinWriter W = new BinWriter(); v.Write( W ); return W.ToArray(); }
		// (a material's bytes without its place in the indices)
		static byte[] _Bytes( ApeMaterial m ) {
			uint nFirst = m.FirstIndex, nNum = m.NumIndices;
			m.FirstIndex = m.NumIndices = 0;
			BinWriter W = new BinWriter();
			m.Write( W );
			m.FirstIndex = nFirst; m.NumIndices = nNum;
			return W.ToArray();
		}
		static List<uint[]> _Tris( ApeSegment g ) {
			List<uint[]> L = new List<uint[]>();
			foreach( ApeMaterial m in g.Materials ) L.AddRange( TrisOf( g, m ) );
			return L;
		}
		public static List<uint[]> TrisOf( ApeSegment g, ApeMaterial m ) {
			List<uint[]> L = new List<uint[]>();
			for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) L.Add( new[] { g.Indices[k], g.Indices[k + 1], g.Indices[k + 2] } );
			return L;
		}
		// (a triangle from corner r, 3 to 5 the other way round)
		static uint[] _Turn( uint[] t, int r ) {
			return r < 3 ? new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] } : new[] { t[r - 3], t[(r - 3 + 2) % 3], t[(r - 3 + 1) % 3] };
		}

		static int _Int( string s ) { return int.Parse( s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture ); }
		static string[] _Words( string s ) { return s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ); }

		// Numbers with turns: "4-17 3.2 9"...
		static List<int[]> _Refs( IEnumerable<string> Words ) {
			List<int[]> L = new List<int[]>();
			foreach( string s in Words ) {
				int nDash = s.IndexOf( '-' ), nDot = s.IndexOf( '.' );
				if( s.IndexOf( '/' ) >= 0 ) {
					L.Add( s.Split( '/' ).Select( _Int ).ToArray() );
				} else if( nDash > 0 ) {
					int a = _Int( s.Substring( 0, nDash ) ), b = _Int( s.Substring( nDash + 1 ) );
					for( int i = a; ; i += a < b ? 1 : -1 ) { L.Add( new[] { i, 0 } ); if( i == b ) break; }
				} else if( nDot > 0 ) {
					L.Add( new[] { _Int( s.Substring( 0, nDot ) ), _Int( s.Substring( nDot + 1 ) ) } );
				} else {
					L.Add( new[] { _Int( s ), 0 } );
				}
			}
			return L;
		}

		// (triangles of plain vertices by the numbers the vertices taken from those have, the first of each; one not taken: no vertex)
		static List<uint[]> _Renumber( List<uint[]> Tris, int[] anFrom ) {
			Dictionary<uint, uint> To = new Dictionary<uint, uint>();
			for( int i = anFrom.Length - 1; i >= 0; i-- ) To[(uint)anFrom[i]] = (uint)i;
			return Tris.Select( t => t.Select( n => { uint k; return To.TryGetValue( n, out k ) ? k : uint.MaxValue; } ).ToArray() ).ToList();
		}

		// The plain mesh made into the one the lines are of...
		static void _Apply( ApeFile f, string[] asLines ) {
			ApeSegment g = null;
			List<ApeMaterial> WasMtls = null;
			List<uint[]> WasTris = null;
			foreach( string sLine in asLines ) {
				string[] a = _Words( sLine );
				if( a.Length == 0 ) continue;
				switch( a[0] ) {
					case "seg":
						g = f.Segments[_Int( a[1] )];
						WasMtls = g.Materials; WasTris = _Tris( g );
						g.Materials = new List<ApeMaterial>(); g.Indices = new List<uint>();
						break;
					case "verts": {
						List<ApeVert> Was = g.Verts;
						int[] anFrom = _Refs( a.Skip( 1 ) ).Select( r => r[0] ).ToArray();
						g.Verts = anFrom.Select( n => ApeVert.Read( new ApeReader( _Bytes( Was[n] ) ) ) ).ToList();
						WasTris = _Renumber( WasTris, anFrom );
						break;
					}
					case "mtl": {
						byte[] ab = _Bytes( WasMtls[_Int( a[1] )] );
						foreach( string s in a.Skip( 2 ) ) {
							string[] p = s.Split( '=' );
							int nAt = _Int( p[0] );
							for( int k = 0; k + 1 < p[1].Length; k += 2 ) ab[nAt + k / 2] = Convert.ToByte( p[1].Substring( k, 2 ), 16 );
						}
						ApeMaterial m = ApeMaterial.Read( new ApeReader( ab ) );
						m.FirstIndex = (uint)g.Indices.Count;
						g.Materials.Add( m );
						break;
					}
					case "tri":
						foreach( int[] r in _Refs( a.Skip( 1 ) ) ) g.Indices.AddRange( r.Length == 3 ? r.Select( n => checked( (uint)n ) ) : _Turn( WasTris[r[0]], r[1] ) );
						g.Materials[g.Materials.Count - 1].NumIndices = (uint)g.Indices.Count - g.Materials[g.Materials.Count - 1].FirstIndex;
						break;
					case "f": {
						int nCol = _Int( a[1] ), i = 0;
						foreach( string s in a.Skip( 2 ) ) {
							int nStar = s.IndexOf( '*' ), nTimes = nStar < 0 ? 1 : _Int( s.Substring( nStar + 1 ) );
							long n = long.Parse( nStar < 0 ? s : s.Substring( 0, nStar ), CultureInfo.InvariantCulture );
							for( ; nTimes > 0; nTimes--, i++ ) if( n != 0 ) _Move( g.Verts[i], nCol, n );
						}
						break;
					}
				}
			}
			foreach( ApeSegment s in f.Segments ) if( s.Indices.Any( n => n >= s.Verts.Count ) ) throw new FormatException( "a triangle of no vertex" );
		}
		static void _Move( ApeVert v, int nCol, long n ) {
			switch( nCol ) {
				case 0: v.Pos.X = _Float( _Key( v.Pos.X ) + n ); return;
				case 1: v.Pos.Y = _Float( _Key( v.Pos.Y ) + n ); return;
				case 2: v.Pos.Z = _Float( _Key( v.Pos.Z ) + n ); return;
				case 3: v.Norm.X = _Float( _Key( v.Norm.X ) + n ); return;
				case 4: v.Norm.Y = _Float( _Key( v.Norm.Y ) + n ); return;
				case 5: v.Norm.Z = _Float( _Key( v.Norm.Z ) + n ); return;
			}
			byte[] ab = _Bytes( v );
			Array.Copy( BitConverter.GetBytes( _Float( _Key( BitConverter.ToSingle( ab, nCol * 4 ) ) + n ) ), 0, ab, nCol * 4, 4 );
			ApeVert w = ApeVert.Read( new ApeReader( ab ) );
			v.R = w.R; v.G = w.G; v.B = w.B; v.A = w.A; v.U = w.U; v.V = w.V; v.NumWeights = w.NumWeights; v.BoneIndex = w.BoneIndex; v.Weight = w.Weight;
		}

#if LMTOOLS
		//////////////////////////////////////////////////////////////////////////////////
		// Writing them...
		static string _RefText( List<int[]> L ) {
			StringBuilder sb = new StringBuilder();
			for( int i = 0; i < L.Count; ) {
				int n = 1, nStep = 0;
				if( L[i].Length == 2 && L[i][1] == 0 && i + 1 < L.Count && L[i + 1].Length == 2 ) {
					nStep = L[i + 1][0] - L[i][0];
					if( Math.Abs( nStep ) == 1 ) while( i + n < L.Count && L[i + n].Length == 2 && L[i + n][1] == 0 && L[i + n][0] == L[i][0] + n * nStep ) n++;
				}
				sb.Append( ' ' );
				if( L[i].Length == 3 ) sb.Append( string.Join( "/", L[i] ) );
				else if( n > 1 ) sb.Append( L[i][0] ).Append( '-' ).Append( L[i + n - 1][0] );
				else sb.Append( L[i][0] ).Append( L[i][1] != 0 ? "." + L[i][1] : "" );
				i += n;
			}
			return sb.ToString();
		}
		static string _SetKey( uint[] t ) { uint[] a = (uint[])t.Clone(); Array.Sort( a ); return a[0] + "," + a[1] + "," + a[2]; }
		static double _Apart( ApeVert a, ApeVert b ) {
			double x = (double)a.Pos.X - b.Pos.X, y = (double)a.Pos.Y - b.Pos.Y, z = (double)a.Pos.Z - b.Pos.Z, r = (double)a.Norm.X - b.Norm.X, s = (double)a.Norm.Y - b.Norm.Y, t = (double)a.Norm.Z - b.Norm.Z;
			double d = x * x + y * y + z * z + 0.01 * (r * r + s * s + t * t);
			for( int k = 0; k < 4; k++ ) d += Math.Abs( a.U[k] - b.U[k] ) + Math.Abs( a.V[k] - b.V[k] ) + Math.Abs( a.BoneIndex[k] - b.BoneIndex[k] );
			return d + Math.Abs( a.R - b.R ) + Math.Abs( a.G - b.G ) + Math.Abs( a.B - b.B ) + Math.Abs( a.A - b.A );
		}

		// The lines that make f (plain) into Want; null when they are not of one mesh...
		static List<string> _Lines( ApeFile f, ApeFile Want, ref int nOwn, ref int nPatched, ref int nMapped ) {
			if( f.Segments.Count != Want.Segments.Count ) return null;
			List<string> Out = new List<string>();
			for( int s = 0; s < f.Segments.Count; s++ ) {
				ApeSegment g = f.Segments[s], w = Want.Segments[s];
				Out.Add( "seg " + s );
				// (each vertex: the plain one in its place, or the nearest where the places are others)
				int[] anFrom = Enumerable.Range( 0, w.Verts.Count ).ToArray();
				if( g.Verts.Count == 0 && w.Verts.Count > 0 ) return null;
				if( w.Verts.Count != g.Verts.Count || anFrom.Any( i => _Apart( w.Verts[i], g.Verts[i] ) > 0.001 ) ) {
					bool[] abUsed = new bool[g.Verts.Count];
					for( int i = 0; i < anFrom.Length; i++ ) {
						int nBest = -1;
						double fBest = 0;
						for( int k = 0; k < g.Verts.Count; k++ ) {
							double d = _Apart( w.Verts[i], g.Verts[k] ) + (abUsed[k] ? 1e-6 : 0);
							if( nBest < 0 || d < fBest ) { nBest = k; fBest = d; }
						}
						anFrom[i] = nBest;
						abUsed[nBest] = true;
					}
					Out.Add( "verts" + _RefText( anFrom.Select( n => new[] { n, 0 } ).ToList() ) );
					nMapped++;
				}
				List<uint[]> Tris = _Renumber( _Tris( g ), anFrom );
				Dictionary<string, List<int>> BySet = new Dictionary<string, List<int>>();
				for( int t = 0; t < Tris.Count; t++ ) {
					List<int> L;
					if( !BySet.TryGetValue( _SetKey( Tris[t] ), out L ) ) BySet[_SetKey( Tris[t] )] = L = new List<int>();
					L.Add( t );
				}
				List<byte[]> Mtls = g.Materials.Select( _Bytes ).ToList();
				bool[] abMtl = new bool[Mtls.Count];
				foreach( ApeMaterial m in w.Materials ) {
					// (its plain material: the one of the fewest other bytes, of those the first not taken)
					byte[] ab = _Bytes( m );
					int nBest = -1, nOff = 0;
					for( int k = 0; k < Mtls.Count; k++ ) {
						int n = abMtl[k] ? 1 : 0;
						for( int b = 0; b < ab.Length; b++ ) if( ab[b] != Mtls[k][b] ) n += 2;
						if( nBest < 0 || n < nOff ) { nBest = k; nOff = n; }
					}
					if( nBest < 0 ) return null;
					abMtl[nBest] = true;
					StringBuilder sb = new StringBuilder( "mtl " + nBest );
					for( int b = 0; b < ab.Length; b++ ) {
						if( ab[b] == Mtls[nBest][b] ) continue;
						sb.Append( " " + b + "=" );
						for( ; b < ab.Length && ab[b] != Mtls[nBest][b]; b++ ) sb.Append( ab[b].ToString( "x2" ) );
					}
					if( nOff > 1 ) nPatched++;
					Out.Add( sb.ToString() );
					List<int[]> Refs = new List<int[]>();
					foreach( uint[] t in TrisOf( w, m ) ) {
						List<int> L;
						int[] Ref = null;
						if( BySet.TryGetValue( _SetKey( t ), out L ) ) {
							for( int r = 0; r < 6 && Ref == null; r++ ) {
								int k = L.FindIndex( n => _Turn( Tris[n], r ).SequenceEqual( t ) );
								if( k >= 0 ) { Ref = new[] { L[k], r }; L.RemoveAt( k ); }
							}
						}
						if( Ref == null ) { Ref = t.Select( n => (int)n ).ToArray(); nOwn++; }
						Refs.Add( Ref );
					}
					Out.Add( "tri" + _RefText( Refs ) );
				}
				byte[][] A = anFrom.Select( n => _Bytes( g.Verts[n] ) ).ToArray(), B = w.Verts.Select( _Bytes ).ToArray();
				for( int c = 0; c < COLUMNS; c++ ) {
					long[] an = Enumerable.Range( 0, A.Length ).Select( i => _Key( BitConverter.ToSingle( B[i], c * 4 ) ) - _Key( BitConverter.ToSingle( A[i], c * 4 ) ) ).ToArray();
					int nEnd = an.Length;
					while( nEnd > 0 && an[nEnd - 1] == 0 ) nEnd--;
					if( nEnd == 0 ) continue;
					StringBuilder sb = new StringBuilder( "f " + c );
					for( int i = 0; i < nEnd; ) {
						int n = 1;
						while( i + n < nEnd && an[i + n] == an[i] ) n++;
						sb.Append( ' ' ).Append( an[i].ToString( CultureInfo.InvariantCulture ) );
						if( n > 1 ) sb.Append( '*' ).Append( n );
						i += n;
					}
					Out.Add( sb.ToString() );
				}
			}
			return Out;
		}

		// lmtools meshorders <mst> <APE folder> <out folder> [mesh...]: each mesh's file from the .ape a full run wrote; each is put
		// back at once, as "meshes --orders" does, and one that does not come out the same is not written...
		public static int Run( string[] asArgs ) {
			if( asArgs.Length < 4 ) { Console.WriteLine( "lmtools meshorders <mst> <APE folder> <out folder> [mesh...]" ); return 1; }
			HashSet<string> Only = new HashSet<string>( asArgs.Skip( 4 ), StringComparer.OrdinalIgnoreCase );
			List<string[]> LmPass = DataFiles.LmPass();
			int nWritten = 0, nLeft = 0, nOwn = 0, nPatched = 0, nMapped = 0, nLists = 0;
			int[] anRight = new int[3];
			long nBytes = 0;
			Directory.CreateDirectory( asArgs[3] );
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "ape" && (Only.Count == 0 || Only.Contains( e.Base )) ) ) {
					string sFile = Path.Combine( asArgs[2], Entry.Base + ".ape" ), sWhy = null;
					if( !File.Exists( sFile ) ) { Console.WriteLine( "  {0}: not in {1}", Entry.Base, asArgs[2] ); nLeft++; continue; }
					byte[] abFile = File.ReadAllBytes( sFile );
					ApeFile Want = ApeFile.Read( abFile );
					if( !Want.Write().SequenceEqual( abFile ) ) { Console.WriteLine( "  {0}: its file does not read and write the same", Entry.Base ); nLeft++; continue; }
					// (lmpass.csv's names are put in after the decompile)
					foreach( string[] p in LmPass.Where( p => p[0].Equals( Entry.Base, StringComparison.OrdinalIgnoreCase ) ) )
						foreach( ApeSegment s in Want.Segments ) foreach( ApeMaterial m in s.Materials ) foreach( ApeLayer l in m.Layers )
							for( int i = 0; i < l.Texnames.Length; i++ ) if( l.Texnames[i] == p[2] ) l.Texnames[i] = p[1];
					XbMesh Mesh = XbMesh.Read( Master, Entry );
					string sAid;
					ApeFile f = Decompile.PlainMesh( Mesh, out sAid );
					string sBase = _Hash( f.Write() );
					List<string> Lines = _Lines( f, Want, ref nOwn, ref nPatched, ref nMapped );
					if( Lines != null ) {
						_Apply( f, Lines.ToArray() );
						int[] an = Decompile.PlainRight( Mesh, f );
						for( int i = 0; i < 3; i++ ) anRight[i] += an[i];
						nLists += Decompile.PlainLists;
						Lines.InsertRange( 0, new[] { "base " + sBase, "out " + _Hash( Want.Write() ), "right " + string.Join( " ", an ) } );
						_Replay( Mesh, Lines.ToArray(), out sAid, out sWhy );
					} else sWhy = "other segments than the plain decompile's";
					Decompile.PlainDone();
					if( sWhy != null ) { Console.WriteLine( "  {0}: not written: {1}", Entry.Base, sWhy ); nLeft++; continue; }
					string sText = string.Join( "\n", Lines ) + "\n";
					File.WriteAllText( Path.Combine( asArgs[3], _Name( Mesh ) + ".txt" ), sText );
					nBytes += sText.Length;
					nWritten++;
				}
			}
			Console.WriteLine( "meshorders: {0} meshes written ({1} bytes), {2} not; right: {3} display lists of {9} ordered, {4} materials, {5} spheres; segments with vertices in other places {6}, materials with other bytes {7}, triangles of their own {8}",
				nWritten, nBytes, nLeft, anRight[0], anRight[1], anRight[2], nMapped, nPatched, nOwn, nLists );
			return nLeft > 0 ? 2 : 0;
		}
#endif
	}
}
