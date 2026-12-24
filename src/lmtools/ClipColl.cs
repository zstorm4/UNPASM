//////////////////////////////////////////////////////////////////////////////////////
// ClipColl.cs - lmtools clipcoll <mst> <folder of whole-triangle .wld> [<world>...] [-v]: retail's collision triangles that no triangle of the source is cut into, by the clipper's port
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class ClipColl {
		static string _K( int v, IEnumerable<Vec3> p ) { return v + "|" + string.Join( "", p.Select( q => FBits.Of( q.X + 0f ).ToString( "x8" ) + FBits.Of( q.Y + 0f ).ToString( "x8" ) + FBits.Of( q.Z + 0f ).ToString( "x8" ) ).OrderBy( z => z, StringComparer.Ordinal ) ); }
		// (is the middle of q on t, both in one plane?)
		static bool _In( Vec3[] t, Vec3[] q ) {
			double[] c = { (q[0].X + q[1].X + q[2].X) / 3.0 - t[0].X, (q[0].Y + q[1].Y + q[2].Y) / 3.0 - t[0].Y, (q[0].Z + q[1].Z + q[2].Z) / 3.0 - t[0].Z }, a = { t[1].X - t[0].X, t[1].Y - t[0].Y, t[1].Z - t[0].Z }, b = { t[2].X - t[0].X, t[2].Y - t[0].Y, t[2].Z - t[0].Z };
			double[] n = { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] }; double l = Math.Sqrt( n[0] * n[0] + n[1] * n[1] + n[2] * n[2] ); if( l < 1e-9 || Math.Abs( (c[0] * n[0] + c[1] * n[1] + c[2] * n[2]) / l ) > 0.05 ) return false;
			double aa = a[0] * a[0] + a[1] * a[1] + a[2] * a[2], ab = a[0] * b[0] + a[1] * b[1] + a[2] * b[2], bb = b[0] * b[0] + b[1] * b[1] + b[2] * b[2], ca = c[0] * a[0] + c[1] * a[1] + c[2] * a[2], cb = c[0] * b[0] + c[1] * b[1] + c[2] * b[2], d = aa * bb - ab * ab, u = (ca * bb - cb * ab) / d, v = (cb * aa - ca * ab) / d;
			return u > -0.02 && v > -0.02 && u + v < 1.02;
		}
		public static int Run( string[] asArgs ) {
			bool bSay = asArgs.Contains( "-v" ); var Want = new HashSet<string>( asArgs.Skip( 3 ).Where( x => x != "-v" ), StringComparer.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
				string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" ); if( !File.Exists( sFile ) ) continue;
				XbWorld w = XbWorld.Read( M, e ); var C = new PasmClip( M.Read( e ) ); ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) ); var Made = new Dictionary<string, int>(); var All = new List<Vec3[]>(); var First = new Dictionary<string, List<Tuple<Vec3, bool, string>>>();
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) if( m.Commands.NoColl == 0 ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					var t = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray();
					All.Add( t.Select( x => x.P ).ToArray() );
					foreach( PasmClip.Piece p in C.Clip( t, PasmClip.FaceNormal( t ) ) ) { string k = _K( p.Vol, p.V.Select( x => x.P ) ); int n; Made.TryGetValue( k, out n ); Made[k] = n + 1; List<Tuple<Vec3, bool, string>> L; if( !First.TryGetValue( k, out L ) ) First[k] = L = new List<Tuple<Vec3, bool, string>>();
						L.Add( Tuple.Create( p.V[0].P, p.Cut, sg.Name + "." + sg.Materials.IndexOf( m ) + " #" + i / 3 + " " + m.Layers[0].Texnames[0] ) ); }
				}
				int nAll = 0, nBare = 0; var Turned = new int[2]; var CollN = new Dictionary<string, int>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbCollTri c in X.CollTris ) { string k = _K( (int)v.ID, c.Idx.Select( i => X.GetVertex( c.VB, i ).Pos ) ); int n; CollN.TryGetValue( k, out n ); CollN[k] = n + 1; } }
				Func<Vec3, Vec3, bool> Same = ( a, b ) => a.X == b.X && a.Y == b.Y && a.Z == b.Z; var Say = new List<string>(); var Turn = new List<string>(); var By = new SortedDictionary<int, int>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbCollTri c in X.CollTris ) {
					nAll++; var q = c.Idx.Select( i => X.GetVertex( c.VB, i ).Pos ).ToArray(); string sK = _K( (int)v.ID, q );
					if( Made.ContainsKey( sK ) ) {
						// (the collision keeps a triangle's first corner first, so it tells where the source's triangle begins)
						var L = First[sK]; if( L.Count == 1 && CollN[sK] == 1 && !Same( L[0].Item1, q[0] ) ) { Turned[L[0].Item2 ? 1 : 0]++; Turn.Add( string.Format( "  begins elsewhere{0}: vol {1} {2}: {3}, retail's at {4}", L[0].Item2 ? " (cut)" : "", v.ID, L[0].Item3, L[0].Item1, q[0] ) ); }
						continue;
					}
					int n; By.TryGetValue( (int)v.ID, out n ); By[(int)v.ID] = n + 1; bool bOn = All.Any( t => _In( t, q ) ); if( !bOn ) nBare++; Say.Add( string.Format( "  vol {0} mask {2:x} {3}{1}", v.ID, string.Join( " ", q.Select( x => x.ToString() ) ), c.Mask, bOn ? "" : "ON NONE " ) ); } }
				Console.WriteLine( "{0,-12} {1} collision triangles, {2} not cut out of the source, {4} of them on no triangle of it{3}; begin at another corner: {5} whole, {6} cut", e.Base, nAll, Say.Count, Say.Count == 0 ? "" : " (volumes " + string.Join( " ", By.Select( p => p.Key + ":" + p.Value ) ) + ")", nBare, Turned[0], Turned[1] ); if( bSay ) foreach( string z in Turn ) Console.WriteLine( z ); if( bSay ) foreach( string s in Say ) Console.WriteLine( s );
			}
			return 0;
		}
	}
}
