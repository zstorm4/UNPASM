//////////////////////////////////////////////////////////////////////////////////////
// ClipAlpha.cs - lmtools clipalpha <mst> <folder of whole-triangle .wld> <out folder> [<world>...]: the art's alphas from the compiled cut vertices
//
// pasm adds the alphas of an edge's two ends at a cut (it scales red, green and blue only) and keeps the low byte of 255 times the sum, so a cut vertex
// tells what the ends had past their own 255th.  One value is looked for for every 255th; the answer is written as a "#! walk alpha" line...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class ClipAlpha {
		class Rule { public Dictionary<int, int> C = new Dictionary<int, int>(); public double Lo; public int Byte, Num; public string Say; }

		static string _P( Vec3 p ) { return FBits.Of( p.X + 0f ).ToString( "x8" ) + FBits.Of( p.Y + 0f ).ToString( "x8" ) + FBits.Of( p.Z + 0f ).ToString( "x8" ); }
		static string _T( IEnumerable<Vec3> p ) { return string.Join( "", p.Select( _P ).OrderBy( z => z, StringComparer.Ordinal ) ); }

		public static int Run( string[] asArgs ) {
			Directory.CreateDirectory( asArgs[3] ); var Want = new HashSet<string>( asArgs.Skip( 4 ), StringComparer.OrdinalIgnoreCase ); PasmClip.AlphaAt = 3;
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
				string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" ); if( !File.Exists( sFile ) ) continue;
				XbWorld w = XbWorld.Read( M, e ); var Clip = new PasmClip( M.Read( e ) ); ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) ); var There = new Dictionary<string, List<XbMesh.Vertex[]>>(); var IdxOf = new Dictionary<XbMesh.Vertex[], string[]>(); var Shared = new Dictionary<string, HashSet<string>>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbMaterial m in X.Materials ) foreach( XbCluster c in m.Clusters ) foreach( int[] t in X.Triangles( c ) ) {
					XbMesh.Vertex[] q = t.Select( i => X.GetVertex( c.VB, i ) ).ToArray(); IdxOf[q] = t.Select( i => v.ID + "." + c.VB + "." + i ).ToArray(); string k = v.ID + "|" + (m.Layers[0] == null ? "" : (m.Layers[0].Name ?? "").ToLowerInvariant()) + _T( q.Select( x => x.Pos ) );
					List<XbMesh.Vertex[]> L; if( !There.TryGetValue( k, out L ) ) There[k] = L = new List<XbMesh.Vertex[]>(); L.Add( q ); } }
				var Rules = new Dictionary<string, Rule>(); int nCut = 0, nPlain = 0, nTwice = 0, nOff = 0;
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) if( ((m.Flags | m.Commands.Flags) & 1) == 0 && m.Layers[0].TwoSided == 0 ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					ApeVert[] o = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).ToArray(); int[] b = o.Select( x => (int)Math.Floor( x.A * 255.0 + 0.001 ) ).ToArray();
					var t = Enumerable.Range( 0, 3 ).Select( k => new PasmClip.Vert { P = o[k].Pos, A = new[] { o[k].Norm.X, o[k].Norm.Y, o[k].Norm.Z, k == 0 ? 1f : 0f, k == 1 ? 1f : 0f, k == 2 ? 1f : 0f } } ).ToArray();
					foreach( PasmClip.Piece p in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) {
						List<XbMesh.Vertex[]> L; if( !p.Cut || !There.TryGetValue( p.Vol + "|" + (m.Layers[0].Texnames[0] ?? "").ToLowerInvariant() + _T( p.V.Select( x => x.P ) ), out L ) ) continue;
						if( L.Count > 1 ) { nTwice++; continue; }
						foreach( PasmClip.Vert x in p.V ) {
							// (pasm's hash makes one vertex of two only where all of them, alpha too, is the same float (MLHash.h 376): what retail shares has one sum)
							int nAt = Array.FindIndex( L[0], z => _P( z.Pos ) == _P( x.P ) ); string sV = IdxOf[L[0]][nAt]; HashSet<string> E; if( !Shared.TryGetValue( sV, out E ) ) Shared[sV] = E = new HashSet<string>();
							E.Add( string.Join( "+", Enumerable.Range( 0, 3 ).Where( k => x.A[3 + k] != 0 ).GroupBy( k => b[k] ).OrderBy( g => g.Key ).Select( g => g.Sum( k => (int)x.A[3 + k] ) + "*" + g.Key ) ) );
							if( x.Orig ) continue; int B = (int)(L[0].First( z => _P( z.Pos ) == _P( x.P ) ).ARGB >> 24); nCut++;
							var r = new Rule { Byte = B }; for( int k = 0; k < 3; k++ ) { int n = (int)x.A[3 + k]; if( n == 0 ) continue; int h; r.C.TryGetValue( b[k], out h ); r.C[b[k]] = h + n; }
							int nSum = r.C.Sum( z => z.Key * z.Value ); r.Lo = ((B - nSum) % 256 + 256) % 256;
							string sK = B + "=" + string.Join( "+", r.C.OrderBy( z => z.Key ).Select( z => z.Value + "*" + z.Key ) ); Rule Old; if( Rules.TryGetValue( sK, out Old ) ) { Old.Num++; continue; }
							r.Num = 1; r.Say = sK; Rules[sK] = r;
						}
					}
				}
				var Eq = new Dictionary<string, int>();
				foreach( var E in Shared.Values.Where( z => z.Count > 1 ) ) { string[] a = E.OrderBy( z => z, StringComparer.Ordinal ).ToArray(); for( int i = 1; i < a.Length; i++ ) { int h; Eq.TryGetValue( a[0] + " = " + a[i], out h ); Eq[a[0] + " = " + a[i]] = h + 1; } }
				Console.WriteLine( "{0,-12} {1} equations from shared vertices", e.Base, Eq.Count ); foreach( var p in Eq.OrderByDescending( p => p.Value ).Take( 40 ) ) Console.WriteLine( "  {0} x {1}", p.Value, p.Key );
				// (the part past the 255th, of every one: 1 is 1, zero is zero, and every rule keeps the weighed sum between two whole numbers)
				var F = Rules.Values.SelectMany( r => r.C.Keys ).Distinct().ToDictionary( k => k, k => k == 255 || k == 0 ? 0.0 : 0.5 ); var All = Rules.Values.ToList();
				Func<Rule, double> Sum = r => r.C.Sum( z => z.Value * F[z.Key] );
				for( int nPass = 0; nPass < 20000; nPass++ ) {
					bool bAny = false;
					foreach( Rule r in All ) {
						double s = Sum( r ), d = s < r.Lo + 0.02 ? r.Lo + 0.05 - s : s > r.Lo + 0.98 ? r.Lo + 0.95 - s : 0; if( d == 0 ) continue;
						var U = r.C.Where( z => z.Key != 255 && z.Key != 0 ).ToList(); double q = U.Sum( z => (double)z.Value * z.Value ); if( q == 0 ) continue;
						bAny = true; foreach( var z in U ) F[z.Key] = Math.Max( 0, Math.Min( 0.999, F[z.Key] + d * z.Value / q ) );
					}
					if( !bAny ) break;
				}
				var Wrong = All.Where( r => { double s = Sum( r ); return s < r.Lo - 1e-9 || s >= r.Lo + 1; } ).ToList(); nPlain = All.Where( r => !Wrong.Contains( r ) ).Sum( r => r.Num ); nOff = Wrong.Sum( r => r.Num );
				var Out = F.Where( z => z.Key != 0 && z.Key != 255 ).OrderBy( z => z.Key ).Select( z => z.Key + "=" + ((float)((z.Key + z.Value) / 255)).ToString( "R", CultureInfo.InvariantCulture ) ).ToList();
				if( Out.Count > 0 ) File.WriteAllText( Path.Combine( asArgs[3], e.Base.ToLowerInvariant() + ".txt" ), "#! walk alpha " + string.Join( " ", Out ) + "\r\n" );
				Console.WriteLine( "{0,-12} {1} cut vertices, {2} rules on {3} alphas: {4} vertices met, {5} not; {6} pieces there twice, left out", e.Base, nCut, All.Count, Out.Count, nPlain, nOff, nTwice );
				foreach( Rule r in Wrong.OrderByDescending( r => r.Num ).Take( 12 ) ) Console.WriteLine( "  {0} x {1}: sum past the 255ths {2:F3}, wanted {3} to {4}", r.Num, r.Say, Sum( r ), r.Lo, r.Lo + 1 );
			}
			return 0;
		}
	}
}
