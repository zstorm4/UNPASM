//////////////////////////////////////////////////////////////////////////////////////
// ClipAt.cs - lmtools clipat <mst> <folder of whole-triangle .wld> <world> <x> <y> <z> [radius] [-v]: every source triangle whose pieces have a corner there, how the port cuts it, and the compiled vertices at the place
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class ClipAt {
		public static int Run( string[] asArgs ) {
			bool bSay = asArgs.Contains( "-v" ); asArgs = asArgs.Where( x => x != "-v" ).ToArray(); var ci = System.Globalization.CultureInfo.InvariantCulture;
			var c = new Vec3( float.Parse( asArgs[4], ci ), float.Parse( asArgs[5], ci ), float.Parse( asArgs[6], ci ) ); double fR = asArgs.Length > 7 ? double.Parse( asArgs[7], ci ) : 0.005;
			Func<Vec3, bool> At = p => Math.Max( Math.Abs( p.X - c.X ), Math.Max( Math.Abs( p.Y - c.Y ), Math.Abs( p.Z - c.Z ) ) ) < fR;
			Func<Vec3, string> S = p => string.Format( ci, "({0:R} {1:R} {2:R})", p.X, p.Y, p.Z );
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && x.Base.Equals( asArgs[3], StringComparison.OrdinalIgnoreCase ) ); XbWorld w = XbWorld.Read( M, e ); var C = new PasmClip( M.Read( e ) ); PasmClip.AlphaAt = 5;
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; for( int b = 0; b < X.VBs.Count; b++ ) for( int i = 0; i < X.VBs[b].VtxCount; i++ ) {
					XbMesh.Vertex y = X.GetVertex( b, i ); if( !At( y.Pos ) ) continue; var Use = new HashSet<string>(); foreach( XbMaterial m in X.Materials ) foreach( XbCluster k in m.Clusters ) if( k.VB == b && X.Triangles( k ).Any( t => t.Contains( i ) ) ) Use.Add( X.Materials.IndexOf( m ) + ":" + (m.Layers[0] == null ? "" : m.Layers[0].Name) );
					Console.WriteLine( "retail vol {0} vb {1} #{2} {3} n {4} argb {5:x8} uv {6:R} {7:R} in {8}", v.ID, b, i, S( y.Pos ), S( y.Norm ), y.ARGB, y.U[0], y.V[0], string.Join( " ", Use ) ); } }
				ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[2], asArgs[3] + ".wld" ) ) );
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					ApeVert[] o = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).ToArray(); var t = o.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z, x.U[0], x.V[0], x.A } } ).ToArray();
					C.Say = new System.Text.StringBuilder(); List<PasmClip.Piece> L = C.Clip( t, PasmClip.FaceNormal( t ) ); if( !L.Any( p => p.V.Any( x => At( x.P ) ) ) ) continue;
					Console.WriteLine( "{0}.{1} #{2} {3} flags {4:x}", sg.Name, sg.Materials.IndexOf( m ), i / 3, m.Layers[0].Texnames[0], m.Flags | m.Commands.Flags ); foreach( ApeVert x in o ) Console.WriteLine( "   corner {0} n {1} rgba {2:R} {3:R} {4:R} {5:R} ({6:F3}) uv {7:R} {8:R}", S( x.Pos ), S( x.Norm ), x.R, x.G, x.B, x.A, x.A * 255, x.U[0], x.V[0] );
					foreach( PasmClip.Piece p in L ) if( p.V.Any( x => At( x.P ) ) ) Console.WriteLine( "   -> vol {0}: {1}", p.Vol, string.Join( " ", p.V.Select( x => S( x.P ) + (x.Orig ? "" : "*") + " a" + (x.A[5] * 255).ToString( "F3", ci ) + (At( x.P ) ? " n " + S( new Vec3( x.A[0], x.A[1], x.A[2] ) ) : "") ) ) );
					if( bSay ) Console.Write( C.Say );
				}
			}
			return 0;
		}
	}
}
