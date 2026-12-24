//////////////////////////////////////////////////////////////////////////////////////
// ClipWeld.cs - lmtools clipweld <mst> <folder of whole-triangle .wld> [<world>...] [-v]: the compiled vertices that pasm would make more than one of from these sources
//
// pasm makes one vertex of two corners only where position, normal, colour, alpha and UVs are the same floats (MLHash.h FindInHashTable).  The compiled mesh
// keeps the colours as bytes, so two vertices alike in it may come of floats that are not...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class ClipWeld {
		static string _P( Vec3 p ) { return FBits.Of( p.X + 0f ).ToString( "x8" ) + FBits.Of( p.Y + 0f ).ToString( "x8" ) + FBits.Of( p.Z + 0f ).ToString( "x8" ); }
		static string _T( IEnumerable<Vec3> p ) { return string.Join( "", p.Select( _P ).OrderBy( z => z, StringComparer.Ordinal ) ); }
		class Seen { public float[] A; public Vec3 P; public string Tex, Kind; public int Vol; }

		public static int Run( string[] asArgs ) {
			bool bSay = asArgs.Contains( "-v" ); var Want = new HashSet<string>( asArgs.Skip( 3 ).Where( x => x != "-v" ), StringComparer.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
				string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" ); if( !File.Exists( sFile ) ) continue;
				XbWorld w = XbWorld.Read( M, e ); var Clip = new PasmClip( M.Read( e ) ); ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) ); var There = new Dictionary<string, List<KeyValuePair<string, Vec3>[]>>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbMaterial m in X.Materials ) foreach( XbCluster c in m.Clusters ) foreach( int[] t in X.Triangles( c ) ) {
					var q = t.Select( i => new KeyValuePair<string, Vec3>( v.ID + "." + c.VB + "." + i, X.GetVertex( c.VB, i ).Pos ) ).ToArray(); string k = v.ID + "|" + (m.Layers[0] == null ? "" : (m.Layers[0].Name ?? "").ToLowerInvariant()) + _T( q.Select( x => x.Value ) );
					List<KeyValuePair<string, Vec3>[]> L; if( !There.TryGetValue( k, out L ) ) There[k] = L = new List<KeyValuePair<string, Vec3>[]>(); L.Add( q ); } }
				var At = new Dictionary<string, List<Seen>>(); int nVerts = 0;
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) if( ((m.Flags | m.Commands.Flags) & 1) == 0 && m.Layers[0].TwoSided == 0 ) {
					int nLay = Math.Max( 1, Math.Min( 4, (int)m.LayersUsed ) ); PasmClip.AlphaAt = 6 + nLay * 2;
					for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
						var t = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z }.Concat( Enumerable.Range( 0, nLay ).SelectMany( z => new[] { x.U[z], x.V[z] } ) ).Concat( new[] { x.R, x.G, x.B, x.A } ).ToArray() } ).ToArray();
						// (red, green and blue stand before the alpha, the UVs before them)
						foreach( PasmClip.Piece p in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) {
							string sTex = (m.Layers[0].Texnames[0] ?? "").ToLowerInvariant(); List<KeyValuePair<string, Vec3>[]> L; if( !There.TryGetValue( p.Vol + "|" + sTex + _T( p.V.Select( x => x.P ) ), out L ) || L.Count > 1 ) continue;
							foreach( PasmClip.Vert x in p.V ) {
								string k = L[0].First( z => _P( z.Value ) == _P( x.P ) ).Key; List<Seen> S; if( !At.TryGetValue( k, out S ) ) { At[k] = S = new List<Seen>(); nVerts++; }
								if( !S.Any( s => s.A.Length == x.A.Length && s.A.Zip( x.A, ( a, b ) => a == b ).All( z => z ) ) ) S.Add( new Seen { A = x.A, P = x.P, Tex = sTex, Vol = p.Vol, Kind = string.Format( "kind {0} #{1} layers {2} flags {3:x} tex2 {4}", sg.Materials.IndexOf( m ), i / 3, m.LayersUsed, m.Flags, m.LayersUsed > 1 ? m.Layers[1].Texnames[0] : "-" ) } );
							}
						}
					}
				}
				var More = At.Where( p => p.Value.Count > 1 ).ToList(); var Why = new Dictionary<string, int>();
				foreach( var p in More ) {
					Seen a = p.Value[0], b = p.Value[1]; string s = "";
					if( a.A.Length != b.A.Length ) s = "layers"; else { int n = a.A.Length; Func<int, int, bool> Off = ( i, j ) => Enumerable.Range( i, j - i ).Any( z => a.A[z] != b.A[z] ); if( Off( 0, 3 ) ) s += " normal"; if( Off( 3, n - 4 ) ) s += " uv"; if( Off( n - 4, n - 1 ) ) s += " rgb"; if( Off( n - 1, n ) ) s += " alpha"; }
					int h; Why.TryGetValue( s.Trim(), out h ); Why[s.Trim()] = h + 1;
				}
				Console.WriteLine( "{0,-12} {1} compiled vertices, {2} would be more than one ({3}), in volumes {4}", e.Base, nVerts, More.Count, string.Join( ", ", Why.OrderByDescending( z => z.Value ).Select( z => z.Key + " " + z.Value ) ), string.Join( " ", More.Select( p => p.Value[0].Vol ).Distinct().OrderBy( z => z ) ) );
				if( bSay ) foreach( var p in More.Take( 12 ) ) { Console.WriteLine( "  vol {0} {1} at {2}", p.Value[0].Vol, p.Value[0].Tex, p.Value[0].P ); foreach( Seen s in p.Value ) Console.WriteLine( "    {0}: {1}", s.Kind, string.Join( " ", s.A.Select( z => z.ToString( "R" ) ) ) ); }
			}
			return 0;
		}
	}
}
