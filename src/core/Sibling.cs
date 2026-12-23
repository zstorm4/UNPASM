//////////////////////////////////////////////////////////////////////////////////////
// Sibling.cs - a material left off by its average, put in the order its double in another
// mesh came out right with.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The studio built robots from one another: grdccolos01's material 3 is grdccolos00's
// material 4, every list, every corner's place and the average the same.  The search starts
// each list from a number of its own place in the mesh, so the one mesh came out right and the
// other a step off in y with every order it met.  Where a material is still off, the master's
// other meshes are gone through for one whose lists are its own (the same triangles in the
// same order on corners at the same places, the same average); that mesh is decompiled, and if
// its material is right this one is decompiled again with its orders for those lists, and its
// own first orders for the rest.  Kept only where less is off than before.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/23/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static partial class Decompile {
		public static bool Siblings = true;				// (--nosiblings)
		public static int SiblingsUsed;
		public static Mst SiblingMaster;				// (where the other meshes are read from; null: none are)
		static List<int> _MtlOffLast = new List<int>();	// (what _ComboFinish left off: the materials, and how many segments)
		static int _SegOffLast;
		static bool s_bInSibling;
		static Dictionary<long, List<int>> _Given;		// (orders to be taken as they are, by material and list: each face's place in the compiled list * 3 + its turn)

		static List<int[]> _GivenOrder( XbMesh Mesh, XbCluster C, List<int[]> VBTris ) {
			if( _Given == null ) return null;
			for( int m = 0; m < Mesh.Materials.Count; m++ ) {
				int c = Mesh.Materials[m].Clusters.IndexOf( C );
				List<int> an;
				if( c < 0 ) continue;
				if( !_Given.TryGetValue( ((long)m << 32) | (uint)c, out an ) || an.Count != VBTris.Count ) return null;
				return an.Select( n => { int[] t = VBTris[n / 3]; int r = n % 3; return new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] }; } ).ToList();
			}
			return null;
		}
		// (a known order as places and turns; null where a face is not found)
		static List<int> _OrderCode( XbMesh Mesh, XbCluster C, List<int[]> O ) {
			Dictionary<ulong, Queue<int>> Of = new Dictionary<ulong, Queue<int>>();
			List<int[]> T = Mesh.Triangles( C );
			for( int t = 0; t < T.Count; t++ ) { ulong k = _RotKeyN( T[t][0], T[t][1], T[t][2] ); Queue<int> q; if( !Of.TryGetValue( k, out q ) ) Of[k] = q = new Queue<int>(); q.Enqueue( t ); }
			List<int> an = new List<int>();
			foreach( int[] f in O ) {
				Queue<int> q;
				if( !Of.TryGetValue( _RotKeyN( f[0], f[1], f[2] ), out q ) || q.Count == 0 ) return null;
				int t = q.Dequeue();
				an.Add( t * 3 + Array.IndexOf( T[t], f[0] ) );
			}
			return an.Count == T.Count ? an : null;
		}
		static bool _SameLists( XbMesh A, XbMaterial a, XbMesh B, XbMaterial b ) {
			if( !a.AveragePos.X.Equals( b.AveragePos.X ) || !a.AveragePos.Y.Equals( b.AveragePos.Y ) || !a.AveragePos.Z.Equals( b.AveragePos.Z ) || a.Clusters.Count == 0 || a.Clusters.Count != b.Clusters.Count ) return false;
			for( int c = 0; c < a.Clusters.Count; c++ ) {
				XbCluster p = a.Clusters[c], q = b.Clusters[c];
				if( p.ListTriCount != q.ListTriCount || p.Strips.Count != q.Strips.Count ) return false;
				List<int[]> P = A.Triangles( p ), Q = B.Triangles( q );
				if( P.Count != Q.Count || P.Count == 0 ) return false;
				int nP = P.Min( t => t.Min() ), nQ = Q.Min( t => t.Min() );
				for( int t = 0; t < P.Count; t++ ) for( int k = 0; k < 3; k++ ) {
					if( P[t][k] - nP != Q[t][k] - nQ ) return false;
					Vec3 u = _VPos( A, p.VB, P[t][k] ), v = _VPos( B, q.VB, Q[t][k] );
					if( u.X != v.X || u.Y != v.Y || u.Z != v.Z ) return false;
				}
			}
			return true;
		}

		static ApeFile _SiblingPass( XbMesh Mesh, ApeFile f, ref string sAid ) {
			List<int> Off = _MtlOffLast.ToList();
			int nOff = Off.Count + _SegOffLast;
			if( !Siblings || s_bInSibling || SiblingMaster == null || Mesh.GameCube || Off.Count == 0 ) return f;
			MstEntry Own = SiblingMaster.Find( Mesh.Name + ".ape" );
			if( Own == null ) return f;
			// (this mesh's orders as they came out, read off its file)
			string sNone;
			PlainMesh( Mesh, out sNone );
			PlainRight( Mesh, f );
			Dictionary<long, List<int>> Given = new Dictionary<long, List<int>>();
			for( int m = 0; m < Mesh.Materials.Count; m++ ) for( int c = 0; c < Mesh.Materials[m].Clusters.Count; c++ ) {
				List<int[]> O;
				if( !_FinalOrder.TryGetValue( Mesh.Materials[m].Clusters[c], out O ) ) continue;
				List<int> an = _OrderCode( Mesh, Mesh.Materials[m].Clusters[c], O );
				if( an != null ) Given[((long)m << 32) | (uint)c] = an;
			}
			PlainDone();
			bool bAny = false;
			s_bInSibling = true;
			try {
				foreach( int m in Off ) {
					foreach( MstEntry e in SiblingMaster.Entries.Where( q => q.Ext == "ape" && q != Own ).OrderBy( q => q.Base, StringComparer.Ordinal ) ) {
						XbMesh X;
						try { X = XbMesh.Read( SiblingMaster, e ); } catch( Exception ) { continue; }
						int nTwin = X.Materials.FindIndex( q => _SameLists( Mesh, Mesh.Materials[m], X, q ) );
						if( nTwin < 0 ) continue;
						string sNo;
						_FinalOrder.Clear();
						ApeFile fX = Decompile.Mesh( X, out sNo );
						// (put back from its saved orders, MeshOrders: its lists read off the file)
						if( _FinalOrder.Count == 0 ) { PlainMesh( X, out sNo ); PlainRight( X, fX ); }
						bool bRight = _MtlSumRight( X, X.Materials[nTwin], null, null ) == 1;
						Dictionary<long, List<int>> Take = new Dictionary<long, List<int>>();
						for( int c = 0; bRight && c < X.Materials[nTwin].Clusters.Count; c++ ) {
							List<int[]> O;
							if( X.Materials[nTwin].Clusters[c].StripCount == 0 && X.Materials[nTwin].Clusters[c].ListTriCount < 12 ) continue;		// (not stripped: as compiled)
							List<int> an = _FinalOrder.TryGetValue( X.Materials[nTwin].Clusters[c], out O ) ? _OrderCode( X, X.Materials[nTwin].Clusters[c], O ) : null;
							if( an == null ) bRight = false; else Take[((long)m << 32) | (uint)c] = an;
						}
						_ComboNote( "{0} material {1}: the same lists as {2} material {3}, {4}", Mesh.Name, m, X.Name, nTwin, bRight ? "right there: its orders" : "not right there (" + _MtlSumRight( X, X.Materials[nTwin], null, null ) + "; known " + X.Materials[nTwin].Clusters.Count( c => _FinalOrder.ContainsKey( c ) ) + " of " + X.Materials[nTwin].Clusters.Count + ")" );
						PlainDone();
						if( !bRight ) continue;
						foreach( var kv in Take ) Given[kv.Key] = kv.Value;
						bAny = true;
						break;
					}
				}
				if( !bAny ) return f;
				_Given = Given;
				string sAid2;
				ApeFile f2 = _MeshOf( XbMesh.Read( SiblingMaster, Own ), out sAid2 );
				_ComboNote( "{0}: {1} off -> {2} with them", Mesh.Name, nOff, _MtlOffLast.Count + _SegOffLast );
				if( _MtlOffLast.Count + _SegOffLast >= nOff ) return f;
				SiblingsUsed++;
				sAid = sAid2;
				return f2;
			} finally {
				_Given = null;
				s_bInSibling = false;
			}
		}
	}
}
