// SiblingColl.cs - a display list's collision data from a sibling mesh.  Two meshes made from one art file share display lists face
// for face; where one of them has no collision data for such a list and the other has, the order the art had is held by the other's
// packets and first corners (grdislim_00 list 347, 504 faces, none in its collision data; grdislim_01's list 347 is the same list
// with all 504).  A list with no collision data of its own that the searches leave is searched once more with the sibling's: the
// order must still give this list's strips, first uses and sums.  Siblings: the master's meshes whose names differ only in the
// digits they end with.  From the master alone, whatever order the meshes are decompiled in...
//
// Modification History:
// 12/23/26 unpasm      Created.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static partial class Decompile {
		public static bool SiblingColl = true;
		public static int SiblingSolved;
		static XbMesh _SibFor;
		static List<XbMesh> _Sibs;

		static string _SibStem( string sName ) { return sName.TrimEnd( '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' ).ToLowerInvariant(); }
		static List<XbMesh> _SiblingsOf( XbMesh Mesh ) {
			if( _SibFor == Mesh ) return _Sibs;
			_SibFor = Mesh;
			_Sibs = new List<XbMesh>();
			if( SiblingMaster == null ) return _Sibs;
			string sBase = System.IO.Path.GetFileNameWithoutExtension( Mesh.Name ), sStem = _SibStem( sBase );
			if( sStem.Length == sBase.Length ) return _Sibs;
			foreach( MstEntry e in SiblingMaster.Entries.Where( q => q.Ext == "ape" && !q.Base.Equals( sBase, StringComparison.OrdinalIgnoreCase ) && _SibStem( q.Base ) == sStem ).OrderBy( q => q.Base, StringComparer.Ordinal ) ) {
				_Sibs.Add( XbMesh.Read( SiblingMaster, e ) );
			}
			return _Sibs;
		}
		// The same for a list with collision data of its own (ListsElsewhere, --nolistselsewhere): any mesh of the master with the same list,
		// face for face by the vertices' order, whose packets part the faces otherwise.  gowrratad00, grmrratad00, grdrratad01 and
		// grmrratad01 have one list 0 (676 faces) in two poses, so in two sets of packets, and one order has both...
		public static bool ListsElsewhere = true;
		static Dictionary<string, List<string>> _ListsBy;		// (the meshes a list of so many faces and such strips is in)
		static string _ListSig( XbCluster c ) { return c.ListTriCount + ":" + string.Join( ",", c.Strips.Select( s => s.TriCount ) ); }
		static int[][] _ListInfoElsewhere( XbMesh Mesh, XbCluster Cluster, List<int[]> ListFaces, List<int[]> StripFaces, int[][] aOwn ) {
			if( !ListsElsewhere || SiblingMaster == null || ListFaces.Count + StripFaces.Count < 100 ) return null;
			if( _ListsBy == null ) {
				_ListsBy = new Dictionary<string, List<string>>();
				foreach( MstEntry e in SiblingMaster.Entries.Where( q => q.Ext == "ape" ).OrderBy( q => q.Base, StringComparer.Ordinal ) ) {
					XbMesh m;
					try { m = XbMesh.Read( SiblingMaster, e ); } catch( Exception ) { continue; }
					if( m.CollTris.Count == 0 ) continue;
					foreach( string s in m.Materials.SelectMany( q => q.Clusters ).Select( c => _ListSig( c ) ).Distinct() ) {
						List<string> L;
						if( !_ListsBy.TryGetValue( s, out L ) ) _ListsBy[s] = L = new List<string>();
						L.Add( e.Base );
					}
				}
			}
			List<string> In;
			if( !_ListsBy.TryGetValue( _ListSig( Cluster ), out In ) ) return null;
			string sBase = System.IO.Path.GetFileNameWithoutExtension( Mesh.Name );
			Func<int[][], string> Parts = a => { Dictionary<int, int> At = new Dictionary<int, int>(); return string.Join( " ", a.Select( q => { int n; if( q == null ) return "-"; if( !At.TryGetValue( q[0], out n ) ) At[q[0]] = n = At.Count; return n + "." + q[1]; } ) ); };
			string sOwn = Parts( aOwn );
			foreach( string s in In ) {
				if( s.Equals( sBase, StringComparison.OrdinalIgnoreCase ) ) continue;
				int[][] a = _InfoIn( new List<XbMesh> { XbMesh.Read( SiblingMaster, SiblingMaster.Find( s + ".ape" ) ) }, Cluster, ListFaces, StripFaces );
				if( a == null || Parts( a ) == sOwn ) continue;
#if LMTOOLS
				Console.WriteLine( "  elsewhere: {0} list at {1}: {2} has it too, in other packets", Mesh.Name, Cluster.ListStart, s );
#endif
				return a;
			}
			return null;
		}
		// Each face's collision triangle (as MakeChain gives it, in this list's vertices) from the first sibling with the same list and
		// collision data for it; null where none has...
		static int[][] _SiblingInfo( XbMesh Mesh, XbCluster Cluster, List<int[]> ListFaces, List<int[]> StripFaces ) { return _InfoIn( _SiblingsOf( Mesh ), Cluster, ListFaces, StripFaces ); }
		static int[][] _InfoIn( List<XbMesh> In, XbCluster Cluster, List<int[]> ListFaces, List<int[]> StripFaces ) {
			List<int[]> FA = ListFaces.Concat( StripFaces ).ToList();
			List<int> V = _TwinVerts( ListFaces, StripFaces );
			Dictionary<int, int> Loc = new Dictionary<int, int>();
			for( int i = 0; i < V.Count; i++ ) Loc[V[i]] = i;
			foreach( XbMesh m in In ) {
				if( m.CollTris.Count == 0 ) continue;
				foreach( XbCluster c in m.Materials.SelectMany( q => q.Clusters ) ) {
					if( c.ListTriCount != Cluster.ListTriCount || !c.Strips.Select( s => s.TriCount ).SequenceEqual( Cluster.Strips.Select( s => s.TriCount ) ) ) continue;
					List<int[]> FB = m.Triangles( c );
					if( FB.Count != FA.Count ) continue;
					List<int> W = FB.SelectMany( f => f ).Distinct().OrderBy( v => v ).ToList();
					if( W.Count != V.Count ) continue;
					Dictionary<int, int> LocW = new Dictionary<int, int>();
					for( int i = 0; i < W.Count; i++ ) LocW[W[i]] = i;
					bool bSame = true;
					for( int t = 0; t < FA.Count && bSame; t++ ) for( int k = 0; k < 3; k++ ) if( Loc[FA[t][k]] != LocW[FB[t][k]] ) { bSame = false; break; }
					if( !bSame ) continue;
					Dictionary<string, List<XbCollTri>> ByFace = new Dictionary<string, List<XbCollTri>>();
					foreach( XbCollTri Tri in m.CollTris.Where( q => q.VB == c.VB && (!SegColl || q.Seg == c.Seg) ) ) {
						string sKey = _RotKey( Tri.Idx[0], Tri.Idx[2], Tri.Idx[1] );
						List<XbCollTri> L;
						if( !ByFace.TryGetValue( sKey, out L ) ) ByFace[sKey] = L = new List<XbCollTri>();
						L.Add( Tri );
					}
					Dictionary<string, int> Next = new Dictionary<string, int>();
					int[][] a = new int[FA.Count][];
					bool bAny = false;
					for( int t = 0; t < FB.Count; t++ ) {
						string sKey = _RotKey( FB[t][0], FB[t][1], FB[t][2] );
						List<XbCollTri> L;
						if( !ByFace.TryGetValue( sKey, out L ) ) continue;
						int n;
						Next.TryGetValue( sKey, out n );
						if( n >= L.Count ) continue;
						Next[sKey] = n + 1;
						a[t] = new[] { (L[n].Tree << 24) | (L[n].Node << 8) | L[n].Packet, L[n].Order, V[LocW[L[n].Idx[0]]] };
						bAny = true;
					}
					if( bAny ) return a;
				}
			}
			return null;
		}
	}
}
