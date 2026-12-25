//////////////////////////////////////////////////////////////////////////////////////
// WalkOrder.cs - lmtools walkorder <folder of walk .wld> <designers' folder> <data files> <out> [world...]: the "#! walk order" line of a world
//////////////////////////////////////////////////////////////////////////////////////
// The walk lines hold each kind once, but the artists' file has a material once for every object it is on, and pasm takes the triangles in that order.  Which triangle is
// linked to which (three links at most, the first found) follows from it, and from the links the basis vectors.  Every triangle of the walk is looked up in the designers'
// file by its corners; one that is not there (retail's own) stays with the one before it in its kind...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Unpasm {
	static class WalkOrder {
		static string _P( Vec3 v ) { return FBits.Of( v.X + 0f ).ToString( "x8" ) + FBits.Of( v.Y + 0f ).ToString( "x8" ) + FBits.Of( v.Z + 0f ).ToString( "x8" ); }
		// (the three places from the least on: which corner comes first may differ, the turn may not)
		static string _K( ApeSegment sg, ApeMaterial m, int t ) {
			string[] a = Enumerable.Range( 0, 3 ).Select( k => _P( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + t * 3 + k]].Pos ) ).ToArray(); int n = 0;
			for( int k = 1; k < 3; k++ ) if( string.CompareOrdinal( a[k], a[n] ) < 0 ) n = k; return a[n] + a[(n + 1) % 3] + a[(n + 2) % 3];
		}
		static string _Tex( ApeMaterial m ) { return m.Layers[0].Texnames[0].ToLowerInvariant() + "|" + m.Layers[0].TwoSided; }
		public static int Run( string[] asArgs ) {
			string sW = asArgs[1], sD = asArgs[2], sIn = asArgs[3], sOut = asArgs[4]; Directory.CreateDirectory( sOut );
			foreach( string sName in asArgs.Length > 5 ? asArgs.Skip( 5 ) : Directory.GetFiles( sW, "*.wld" ).Select( x => Path.GetFileNameWithoutExtension( x ) ) ) {
				if( !File.Exists( Path.Combine( sD, sName + ".wld" ) ) ) { Console.WriteLine( "{0}: no designers' file", sName ); continue; }
				ApeSegment O = ApeFile.Read( File.ReadAllBytes( Path.Combine( sW, sName + ".wld" ) ) ).Segments[0]; ApeFile D = ApeFile.Read( File.ReadAllBytes( Path.Combine( sD, sName + ".wld" ) ) );
				var By = new Dictionary<string, List<KeyValuePair<int, string>>>(); int nD = 0, nTris = 0, nLost = 0, nBack = 0; List<KeyValuePair<int, string>> L;
				foreach( ApeSegment sg in D.Segments ) foreach( ApeMaterial m in sg.Materials ) { for( int t = 0; t * 3 + 2 < m.NumIndices; t++ ) { string k = _K( sg, m, t ); if( !By.TryGetValue( k, out L ) ) By[k] = L = new List<KeyValuePair<int, string>>(); L.Add( new KeyValuePair<int, string>( nD, _Tex( m ) ) ); } nD++; }
				var Runs = new List<int[]>();		// (part of the designers' file, kind, triangles, place)
				var First = new List<int>();
				for( int k = 0; k < O.Materials.Count; k++ ) {
					ApeMaterial m = O.Materials[k]; int n = (int)m.NumIndices / 3; var G = new int[n]; string sT = _Tex( m ); nTris += n;
					for( int t = 0; t < n; t++ ) {
						G[t] = -1; if( !By.TryGetValue( _K( O, m, t ), out L ) || L.Count == 0 ) { nLost++; continue; }
						int nPrev = t > 0 ? G[t - 1] : -1, i = L.FindIndex( x => x.Value == sT && x.Key >= nPrev ); if( i < 0 ) i = L.FindIndex( x => x.Value == sT ); if( i < 0 ) i = 0;
						G[t] = L[i].Key; L.RemoveAt( i );
					}
					// (the longest run of parts that never goes back; what is off it goes with the one before)
					var Tail = new List<int>(); var Prev = new int[n]; for( int t = 0; t < n; t++ ) {
						Prev[t] = -1; if( G[t] < 0 ) continue; int lo = 0, hi = Tail.Count; while( lo < hi ) { int c = (lo + hi) / 2; if( G[Tail[c]] <= G[t] ) lo = c + 1; else hi = c; }
						if( lo > 0 ) Prev[t] = Tail[lo - 1]; if( lo == Tail.Count ) Tail.Add( t ); else Tail[lo] = t;
					}
					var Keep = new HashSet<int>(); for( int t = Tail.Count > 0 ? Tail[Tail.Count - 1] : -1; t >= 0; t = Prev[t] ) Keep.Add( t );
					nBack += G.Count( x => x >= 0 ) - Keep.Count; int g = Keep.Count > 0 ? G[Keep.Min()] : (First.Count > 0 ? First[First.Count - 1] : 0); First.Add( g );
					for( int t = 0; t < n; t++ ) { if( Keep.Contains( t ) ) g = G[t]; if( Runs.Count == 0 || Runs[Runs.Count - 1][1] != k || Runs[Runs.Count - 1][0] != g ) Runs.Add( new[] { g, k, 0 } ); Runs[Runs.Count - 1][2]++; }
				}
				int nWrong = Enumerable.Range( 1, Math.Max( 0, First.Count - 1 ) ).Count( k => First[k] < First[k - 1] );
				var S = Runs.Select( ( x, i ) => new { x, i } ).OrderBy( z => z.x[0] ).ThenBy( z => z.i ).Select( z => z.x ).ToList(); var M = new List<int[]>();
				foreach( int[] x in S ) if( M.Count > 0 && M[M.Count - 1][1] == x[1] ) M[M.Count - 1][2] += x[2]; else M.Add( new[] { x[0], x[1], x[2] } );
				Console.WriteLine( "{0}: {1} kinds in {2} parts; {3} triangles, {4} not in the designers' file, {5} of another part than their neighbours; {6} kinds begin before the one ahead of them", sName, O.Materials.Count, M.Count, nTris, nLost, nBack, nWrong );
				string sFile = Path.Combine( sIn, sName + ".txt" ); var F = File.ReadAllText( sFile, Encoding.GetEncoding( 28591 ) ).Split( '\n' ).Where( x => !x.StartsWith( "#! walk order " ) ).ToList();
				int nAt = F.FindLastIndex( x => x.StartsWith( "#! walk " ) ); string sEnd = F[nAt].EndsWith( "\r" ) ? "\r" : ""; F.Insert( nAt + 1, "#! walk order " + string.Join( " ", M.Select( x => x[1] + "*" + x[2] ) ) + sEnd );
				File.WriteAllText( Path.Combine( sOut, sName + ".txt" ), string.Join( "\n", F ), Encoding.GetEncoding( 28591 ) );
			}
			return 0;
		}
	}
}
