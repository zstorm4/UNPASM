using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {
	// lmtools listtris <mst> <world> <volume.material.list> <n,...>: compiled triangles of a list, corner by corner (place, first UVs, vertex number, vertex colour)...
	static class ListTris {
		public static int Run( string[] asArgs ) {
			using( Mst M = new Mst( asArgs[1] ) ) {
				XbWorld w = XbWorld.Read( M, M.Entries.First( x => x.Ext == "wld" && x.Base.Equals( asArgs[2], StringComparison.OrdinalIgnoreCase ) ) );
				if( asArgs[3].StartsWith( "coll" ) ) { XbMesh c0 = w.Meshes[w.Volumes[int.Parse( asArgs[3].Substring( 4 ) )].WorldGeo]; foreach( XbCollTri t in c0.CollTris ) Console.WriteLine( "{0:x}/{1:x} {2}", t.Mask, t.Type, string.Join( " ", t.Idx.Select( i => c0.GetVertex( t.VB, i ).Pos ).Select( p => string.Format( "({0:F2} {1:F2} {2:F2})", p.X, p.Y, p.Z ) ) ) ); return 0; }
				int[] k = asArgs[3].Split( '.' ).Select( int.Parse ).ToArray(); XbMesh m = w.Meshes[w.Volumes[k[0]].WorldGeo]; XbCluster c = m.Materials[k[1]].Clusters[k[2]]; List<int[]> T = m.Triangles( c );
				foreach( int n in asArgs[4].Split( ',' ).Select( int.Parse ) ) Console.WriteLine( "{0}: {1}", n, string.Join( " | ", T[n].Select( i => { var v = m.GetVertex( c.VB, i ); return string.Format( "{0} ({1:F3} {2:F3} {3:F3}) uv {4:R} {5:R} n {6:R} {7:R} {8:R} c {9:x8} lm {10}", i, v.Pos.X, v.Pos.Y, v.Pos.Z, v.U[0], v.V[0], v.Norm.X, v.Norm.Y, v.Norm.Z, v.ARGB, v.LMU.Length > 0 ? v.LMU[0] + "," + v.LMV[0] : "-" ); } ) ) );
			}
			return 0;
		}
	}
}
