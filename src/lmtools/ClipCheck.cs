//////////////////////////////////////////////////////////////////////////////////////
// ClipCheck.cs - lmtools clipcheck <mst> <folder of whole-triangle .wld> [<world>...] [-v]: the clipper's port (core\PasmClip.cs) against a compiled world: every
// triangle of a source cut, the pieces per volume and texture against the compiled triangles (places, winding, the first corner where pasm did not strip the list)...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class ClipCheck {
		static string _P( Vec3 p ) { return FBits.Of( p.X + 0f ).ToString( "x" ) + FBits.Of( p.Y + 0f ).ToString( "x8" ) + FBits.Of( p.Z + 0f ).ToString( "x8" ); }
		static string _R( Vec3 p ) { return Math.Round( p.X, 1 ) + "," + Math.Round( p.Y, 1 ) + "," + Math.Round( p.Z, 1 ); }
		static string _Turn( string a, string b, string c ) { return string.CompareOrdinal( a, b ) <= 0 && string.CompareOrdinal( a, c ) <= 0 ? a + b + c : string.CompareOrdinal( b, c ) <= 0 ? b + c + a : c + a + b; }

		public static int Run( string[] asArgs ) {
			bool bSay = asArgs.Contains( "-v" ); var Want = new HashSet<string>( asArgs.Skip( 3 ).Where( x => x != "-v" ), StringComparer.OrdinalIgnoreCase ); int[] S = new int[5];
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
				string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" ); if( !File.Exists( sFile ) ) continue;
				byte[] a = M.Read( e ); XbWorld w = XbWorld.Read( M, e ); var C = new PasmClip( a ); ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) );
				// (the compiled triangles by volume and texture: exact corners, first corner forward; and by the turn alone)
				var Seq = new Dictionary<string, int>(); var Turn = new Dictionary<string, int>(); var Near = new HashSet<string>(); int nRet = 0;
				Action<Dictionary<string, int>, string> Inc = ( D, k ) => { int n; D.TryGetValue( k, out n ); D[k] = n + 1; };
				for( int v = 0; v < w.Volumes.Count; v++ ) if( w.Volumes[v].WorldGeo >= 0 ) { XbMesh X = w.Meshes[w.Volumes[v].WorldGeo]; foreach( XbMaterial m in X.Materials ) foreach( XbCluster c in m.Clusters ) foreach( int[] t in X.Triangles( c ) ) {
					Vec3[] p = t.Select( i => X.GetVertex( c.VB, i ).Pos ).ToArray(); string sT = w.Volumes[v].ID + "|" + (m.Layers[0] == null ? "" : (m.Layers[0].Name ?? "").ToLowerInvariant()) + "|"; nRet++;
					Inc( Seq, sT + _P( p[0] ) + _P( p[1] ) + _P( p[2] ) ); Inc( Turn, sT + _Turn( _P( p[0] ), _P( p[1] ), _P( p[2] ) ) ); Near.Add( sT + _Turn( _R( p[0] ), _R( p[1] ), _R( p[2] ) ) );
				} }
				int nCutT = 0, nPieces = 0, nExact = 0, nFirst = 0, nNear = 0, nSay = 0; var Diff = new List<string>(); var How = new Dictionary<string, int>(); int nAll = 0, nAllExact = 0;
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) if( ((m.Flags | m.Commands.Flags) & 1) == 0 ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					var t = new PasmClip.Vert[3]; for( int k = 0; k < 3; k++ ) { ApeVert x = sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]]; t[k] = new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z, x.U[0], x.V[0], x.A } }; }
					Vec3 fn = PasmClip.FaceNormal( t );
					for( int b = 0; b <= (m.Layers[0].TwoSided != 0 ? 1 : 0); b++ ) {
						if( b == 1 ) { t = new[] { t[1], t[0], t[2] }.Select( x => { float[] n = (float[])x.A.Clone(); for( int k = 0; k < 3; k++ ) n[k] = -n[k]; return new PasmClip.Vert { P = x.P, A = n }; } ).ToArray(); fn = new Vec3( -fn.X, -fn.Y, -fn.Z ); }
						C.Say = bSay && Diff.Count < 6 ? new System.Text.StringBuilder() : null; List<PasmClip.Piece> L = C.Clip( t, fn ); string sSay = C.Say == null ? "" : C.Say.ToString(); if( L.Count > 0 && L[0].Cut ) nCutT++;
						if( bSay && L.Count > 0 && L[0].Cut ) {
							Func<List<PasmClip.Piece>, int> Good = z => z.Count( p => Turn.ContainsKey( p.Vol + "|" + (m.Layers[0].Texnames[0] ?? "").ToLowerInvariant() + "|" + _Turn( _P( p.V[0].P ), _P( p.V[1].P ), _P( p.V[2].P ) ) ) );
							int g0 = Good( L ); string sHow = g0 == L.Count ? "as it is" : "none"; int nV = C.VolCount;
							if( g0 < L.Count ) for( int o1 = 0; o1 < nV && sHow == "none"; o1++ ) for( int o2 = 0; o2 < nV && sHow == "none"; o2++ ) if( o2 != o1 ) { C.Order = new[] { o1, o2 }.Concat( Enumerable.Range( 0, nV ).Where( z => z != o1 && z != o2 ) ).ToList(); var L2 = C.Clip( t, fn ); if( Good( L2 ) == L2.Count ) sHow = "order " + string.Join( ",", C.Order ) + " of " + nV; }
							C.Order = null; int h; How.TryGetValue( sHow, out h ); How[sHow] = h + 1;
						}
						foreach( PasmClip.Piece p in L ) {
							string sT = p.Vol + "|" + (m.Layers[0].Texnames[0] ?? "").ToLowerInvariant() + "|"; Vec3[] q = p.V.Select( x => x.P ).ToArray();
							int n; bool bTurn = Turn.TryGetValue( sT + _Turn( _P( q[0] ), _P( q[1] ), _P( q[2] ) ), out n ) && n > 0; if( bTurn ) Turn[sT + _Turn( _P( q[0] ), _P( q[1] ), _P( q[2] ) )] = n - 1;
							nAll++; if( bTurn ) nAllExact++;
							if( !p.Cut && !bTurn && bSay && nSay++ < 40 ) Console.WriteLine( "  whole, not there: vol {0} {1} seg {2} mtl {3} #{4} side {5}: {6}", p.Vol, m.Layers[0].Texnames[0], sg.Name, sg.Materials.IndexOf( m ), i / 3, b, string.Join( " ", q.Select( x => x.ToString() ) ) );
							if( !p.Cut ) continue;
							nPieces++; if( bTurn ) nExact++; else if( Near.Contains( sT + _Turn( _R( q[0] ), _R( q[1] ), _R( q[2] ) ) ) ) { nNear++; Diff.Add( string.Format( "  near: vol {0} {1} {2}", p.Vol, m.Layers[0].Texnames[0], string.Join( " ", q.Select( x => string.Format( "({0:R} {1:R} {2:R})", x.X, x.Y, x.Z ) ) ) ) + (sSay != "" ? "\n    of " + string.Join( " ", t.Select( x => string.Format( "({0:R} {1:R} {2:R})", x.P.X, x.P.Y, x.P.Z ) ) ) + "\n" + sSay : "") ); sSay = ""; }
							else if( bSay && nSay++ < 12 ) { Console.WriteLine( "  no such piece: vol {0} {1} {2}\n{3}", p.Vol, m.Layers[0].Texnames[0], string.Join( " ", q.Select( x => x.ToString() ) ), sSay ); sSay = ""; }
							if( Seq.ContainsKey( sT + _P( q[0] ) + _P( q[1] ) + _P( q[2] ) ) ) nFirst++;
						}
					}
				}
				if( bSay ) {
					Console.WriteLine( "  how: " + string.Join( "; ", How.OrderByDescending( x => x.Value ).Select( x => x.Key + ": " + x.Value ) ) );
					foreach( string s in Diff.Take( 24 ) ) Console.WriteLine( s );
					int k9 = 0; for( int v = 0; v < w.Volumes.Count; v++ ) if( w.Volumes[v].WorldGeo >= 0 ) { XbMesh X = w.Meshes[w.Volumes[v].WorldGeo]; foreach( XbMaterial m in X.Materials ) foreach( XbCluster c in m.Clusters ) foreach( int[] t in X.Triangles( c ) ) {
						Vec3[] p = t.Select( i => X.GetVertex( c.VB, i ).Pos ).ToArray(); string k = w.Volumes[v].ID + "|" + (m.Layers[0] == null ? "" : (m.Layers[0].Name ?? "").ToLowerInvariant()) + "|" + _Turn( _P( p[0] ), _P( p[1] ), _P( p[2] ) ); int n;
						if( Turn.TryGetValue( k, out n ) && n > 0 && k9++ < 40 ) Console.WriteLine( "  retail only: vol {0} {1} {2}", w.Volumes[v].ID, m.Layers[0] == null ? "" : m.Layers[0].Name, string.Join( " ", p.Select( x => string.Format( "({0:R} {1:R} {2:R})", x.X, x.Y, x.Z ) ) ) );
					} }
				}
				Console.WriteLine( "{0,-12} {1} compiled, {2} made, {3} of them bit for bit; {4} triangles cut into {5} pieces: {6} bit for bit ({7} with the first corner too), {8} near, {9} not there", e.Base, nRet, nAll, nAllExact, nCutT, nPieces, nExact, nFirst, nNear, nPieces - nExact - nNear );
				S[0] += nRet; S[1] += nAll; S[2] += nAllExact; S[3] += nPieces; S[4] += nExact;
			}
			Console.WriteLine( "all: {0} compiled, {1} made, {2} bit for bit; pieces {3}, {4} bit for bit", S[0], S[1], S[2], S[3], S[4] );
			return 0;
		}
	}
}
