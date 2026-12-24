//////////////////////////////////////////////////////////////////////////////////////
// ClipAttr.cs - lmtools clipattr <mst> <folder of whole-triangle .wld> [<world>...]: what the clipper's port makes of normals, UVs and alphas at the cut, against the compiled vertices
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class ClipAttr {
		static string _P( Vec3 p ) { return FBits.Of( p.X + 0f ).ToString( "x8" ) + FBits.Of( p.Y + 0f ).ToString( "x8" ) + FBits.Of( p.Z + 0f ).ToString( "x8" ); }
		public static int Run( string[] asArgs ) {
			bool bSayAll = asArgs.Contains( "-v" ); var Want = new HashSet<string>( asArgs.Skip( 3 ).Where( x => x != "-v" ), StringComparer.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
				string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" ); if( !File.Exists( sFile ) ) continue;
				XbWorld w = XbWorld.Read( M, e ); var C = new PasmClip( M.Read( e ) ); PasmClip.AlphaAt = 5; ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) ); var Tri = new Dictionary<string, List<XbMesh.Vertex[]>>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbMaterial m in X.Materials ) foreach( XbCluster c in m.Clusters ) foreach( int[] t in X.Triangles( c ) ) {
					XbMesh.Vertex[] q = t.Select( i => X.GetVertex( c.VB, i ) ).ToArray(); string k = v.ID + "|" + (m.Layers[0] == null ? "" : (m.Layers[0].Name ?? "").ToLowerInvariant()) + string.Join( "", q.Select( x => _P( x.Pos ) ).OrderBy( z => z, StringComparer.Ordinal ) );
					List<XbMesh.Vertex[]> L; if( !Tri.TryGetValue( k, out L ) ) Tri[k] = L = new List<XbMesh.Vertex[]>(); L.Add( q ); } }
				int nCut = 0, nN = 0, nU = 0, nA = 0, nNear = 0, nLit = 0, nLitA = 0; var Say = new List<string>();
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) if( ((m.Flags | m.Commands.Flags) & 1) == 0 && m.Layers[0].TwoSided == 0 ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					ApeVert[] o = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).ToArray(); var t = o.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z, x.U[0], x.V[0], x.A } } ).ToArray(); bool bVr = ((m.Flags | m.Commands.Flags) & 0x80) != 0;
					foreach( PasmClip.Piece p in C.Clip( t, PasmClip.FaceNormal( t ) ) ) {
						if( !p.Cut ) continue; List<XbMesh.Vertex[]> L;
						if( !Tri.TryGetValue( p.Vol + "|" + (m.Layers[0].Texnames[0] ?? "").ToLowerInvariant() + string.Join( "", p.V.Select( x => _P( x.P ) ).OrderBy( z => z, StringComparer.Ordinal ) ), out L ) || L.Count > 1 ) continue;
						foreach( PasmClip.Vert x in p.V ) {
							if( x.Orig ) continue; XbMesh.Vertex y = L[0].First( z => _P( z.Pos ) == _P( x.P ) ); nCut++;
							if( FBits.Of( y.Norm.X + 0f ) == FBits.Of( x.A[0] + 0f ) && FBits.Of( y.Norm.Y + 0f ) == FBits.Of( x.A[1] + 0f ) && FBits.Of( y.Norm.Z + 0f ) == FBits.Of( x.A[2] + 0f ) ) nN++;
							else if( Say.Count < 24 ) Say.Add( string.Format( "  normal: vol {0} {1} {2} at {3} made {4:R} {5:R} {6:R} retail {7:R} {8:R} {9:R}; of {10}", p.Vol, sg.Materials.IndexOf( m ), m.Layers[0].Texnames[0], x.P, x.A[0], x.A[1], x.A[2], y.Norm.X, y.Norm.Y, y.Norm.Z, string.Join( " ", o.Select( z => string.Format( "({0:F2} {1:F2} {2:F2} n {3:R} {4:R} {5:R})", z.Pos.X, z.Pos.Y, z.Pos.Z, z.Norm.X, z.Norm.Y, z.Norm.Z ) ) ) ) );
							if( FBits.Of( y.U[0] + 0f ) == FBits.Of( x.A[3] + 0f ) && FBits.Of( y.V[0] + 0f ) == FBits.Of( x.A[4] + 0f ) ) nU++;
							int a = (int)((double)x.A[5] * 255.0) & 255, b = (int)(y.ARGB >> 24); if( a == b ) nA++; else { if( Math.Abs( a - b ) == 1 ) nNear++; if( bVr ) nLitA++; if( Say.Count < 12 && a != 255 || Say.Count < 6 ) Say.Add( string.Format( "  {0}{1}: made {2} retail {3}; corners {4}; at {5}; vol {6} {7:R} {8:R} {9:R}", m.Layers[0].Texnames[0], bVr ? " vr" : "", a, b, string.Join( " ", o.Select( z => (z.A * 255).ToString( "F2" ) ) ), string.Join( " ", o.Select( z => { double d = Math.Sqrt( Math.Pow( (double)z.Pos.X - x.P.X, 2 ) + Math.Pow( (double)z.Pos.Y - x.P.Y, 2 ) + Math.Pow( (double)z.Pos.Z - x.P.Z, 2 ) ); return d.ToString( "F2" ); } ) ), p.Vol, x.P.X, x.P.Y, x.P.Z ) ); }
							if( bVr ) nLit++;
						}
					}
				}
				// (undrawn ones have no triangles to pair with, but their corners are in the volume's buffers)
				// (how the collision has the corners of an undrawn piece: which of the piece's comes first there, the way round being the other)
				var First = new int[4]; var InC = new Dictionary<string, Vec3[]>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbCollTri c in X.CollTris ) { var q = c.Idx.Select( i => X.GetVertex( c.VB, i ).Pos ).ToArray(); InC[v.ID + string.Join( "", q.Select( z => _P( z ) ).OrderBy( z => z, StringComparer.Ordinal ) )] = q; } }
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) if( ((m.Flags | m.Commands.Flags) & 1) != 0 && m.Commands.NoColl == 0 ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					var t = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray();
					foreach( PasmClip.Piece p in C.Clip( t, PasmClip.FaceNormal( t ) ) ) {
						Vec3[] q; if( !InC.TryGetValue( p.Vol + string.Join( "", p.V.Select( z => _P( z.P ) ).OrderBy( z => z, StringComparer.Ordinal ) ), out q ) ) { First[3]++; continue; }
						int r = Array.FindIndex( p.V, z => _P( z.P ) == _P( q[0] ) ); First[r]++; bool bOther = _P( p.V[(r + 1) % 3].P ) == _P( q[2] ); if( !bOther || (bSayAll && r != 0) ) Say.Add( string.Format( "  collision: vol {0} {1} {2} {3}{4}", p.Vol, p.V[0].P, p.V[1].P, p.V[2].P, bOther ? " starts at " + r : " the SAME way round" ) );
					}
				}
				Console.WriteLine( "{0,-12} undrawn pieces in the collision starting at their corner 0, 1, 2: {1} {2} {3}; not there {4}", e.Base, First[0], First[1], First[2], First[3] );
				int nUn = 0, nUnAt = 0, nUnAll = 0; var At = new Dictionary<string, List<XbMesh.Vertex>>(); var Seen = new HashSet<string>(); var Used = new HashSet<string>(); var Vols = new Dictionary<int, XbMesh>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; Vols[(int)v.ID] = X; for( int b = 0; b < X.VBs.Count; b++ ) for( int i = 0; i < X.VBs[b].VtxCount; i++ ) {
					XbMesh.Vertex y = X.GetVertex( b, i ); string k = v.ID + "|" + _P( y.Pos ); List<XbMesh.Vertex> L; if( !At.TryGetValue( k, out L ) ) At[k] = L = new List<XbMesh.Vertex>(); L.Add( y ); } }
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) if( ((m.Flags | m.Commands.Flags) & 1) != 0 ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					var t = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z, x.U[0], x.V[0], x.A } } ).ToArray();
					{ var Bad = C.Clip( t, PasmClip.FaceNormal( t ) ).Where( p => p.V.Any( x => !At.ContainsKey( p.Vol + "|" + _P( x.P ) ) ) ).ToList(); if( Bad.Count > 0 ) Say.Add( string.Format( "  not retail's: undrawn {0}.{1} #{2} {3}; {4} pieces in volumes {5}", sg.Name, sg.Materials.IndexOf( m ), i / 3, string.Join( " ", t.Select( x => x.P.ToString() ) ), Bad.Count, string.Join( " ", Bad.Select( p => p.Vol ).Distinct() ) ) ); }
					foreach( PasmClip.Piece p in C.Clip( t, PasmClip.FaceNormal( t ) ) ) foreach( PasmClip.Vert x in p.V ) {
						string k = p.Vol + "|" + _P( x.P ), k2 = k + "|" + string.Join( "/", x.A.Take( 5 ).Select( z => FBits.Of( z + 0f ).ToString( "x8" ) ) ); if( !Seen.Add( k2 ) ) continue;
						nUn++; List<XbMesh.Vertex> L; if( !At.TryGetValue( k, out L ) ) { if( Say.Count < 24 ) Say.Add( string.Format( "  undrawn, no such place: vol {0} {1}{2}", p.Vol, x.P, x.Orig ? "" : " cut" ) ); continue; }
						nUnAt++; if( L.Any( y => FBits.Of( y.Norm.X + 0f ) == FBits.Of( x.A[0] + 0f ) && FBits.Of( y.Norm.Y + 0f ) == FBits.Of( x.A[1] + 0f ) && FBits.Of( y.Norm.Z + 0f ) == FBits.Of( x.A[2] + 0f ) && FBits.Of( y.U[0] + 0f ) == FBits.Of( x.A[3] + 0f ) && FBits.Of( y.V[0] + 0f ) == FBits.Of( x.A[4] + 0f ) ) ) nUnAll++;
						else if( Say.Count < 24 ) Say.Add( string.Format( "  undrawn, other normal or UV: vol {0} {1}{2} n {3} {4} {5} uv {6} {7}; retail n {8} uv {9} {10}", p.Vol, x.P, x.Orig ? "" : " cut", x.A[0], x.A[1], x.A[2], x.A[3], x.A[4], L[0].Norm, L[0].U[0], L[0].V[0] ) );
					}
				}
				Console.WriteLine( "{0,-12} undrawn: {1} corners, {2} at a vertex of retail's, {3} of them with its normal and UV", e.Base, nUn, nUnAt, nUnAll );
				Console.WriteLine( "{0,-12} {1} cut vertices: normals {2}, UVs {3}, alphas {4} right ({5} one off); vertex radiosity {6}, {7} of them wrong", e.Base, nCut, nN, nU, nA, nNear, nLit, nLitA ); foreach( string s in Say ) Console.WriteLine( s );
			}
			return 0;
		}
	}
}
