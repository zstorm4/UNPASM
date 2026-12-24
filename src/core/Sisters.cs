//////////////////////////////////////////////////////////////////////////////////////
// Sisters.cs - a list's order asked of the meshes made from the same model.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// gowr_rock a, b, c and d are one rock of 86 faces pushed about four ways: other places, other
// texture seams, but the faces one to one by their neighbours, and in the order the model had
// them.  What each compiled mesh says of that order is little: its vertices' numbers (the first
// uses), its collision packets, its average, a float sum that the order rounds.  Taken together
// it is a lot: one order for all of them, annealed until no first use and no packet is out of
// place in any and every average is right to the bit, was a right one for gowr_rockb by the
// strips too, where thousands of its own legal orders stayed 8 steps off its average.
// Only for a mesh of one display list whose average is still off, and sisters of one list.
// The other meshes are read from the same master.  Order only: no value of the source moves.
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
		public static bool Sisters = true;				// (--nosisters)
		public static int SistersUsed;
		public static int SisterLegs = 10, SisterLeg = 3000000;		// (times annealed, changes tried each)
		public static int SisterAsks = 3000;			// (orders right in every sister put to the stripper)

		// One mesh's say: by the list's faces and their corners as our own list has them...
		class _Sister {
			public string Name;
			public int[] V, Pk, Pl, First;				// (3 vertex numbers a face; its packet and place there, -1 none; the corner it starts at, -1 not known)
			public float[] P, Want = new float[3];		// (9 a face)
			public float Mul;
			public int[] Seen;
			public int nStamp;
			public List<int[]> Pairs = new List<int[]>();		// (faces next to each other in a packet)
		}
		static _Sister _SisterOf( XbMesh X, XbMaterial m, XbCluster c, List<int[]> T, int[] anFace, int[] anTurn ) {
			// (face i of ours is its face anFace[i], our corner k its corner k + anTurn[i])
			int N = T.Count;
			_Sister S = new _Sister { Name = X.Name, V = new int[N * 3], Pk = new int[N], Pl = new int[N], First = new int[N], P = new float[N * 9], Mul = (float)(1f / (float)(N * 3)) };
			S.Want[0] = m.AveragePos.X; S.Want[1] = m.AveragePos.Y; S.Want[2] = m.AveragePos.Z;
			_CollFaces Coll = _CollOf( X, c );
			for( int i = 0; i < N; i++ ) {
				int[] t = T[anFace[i]];
				for( int k = 0; k < 3; k++ ) {
					int v = t[(k + anTurn[i]) % 3];
					Vec3 p = _VPos( X, c.VB, v );
					S.V[i * 3 + k] = v; S.P[i * 9 + k * 3] = p.X; S.P[i * 9 + k * 3 + 1] = p.Y; S.P[i * 9 + k * 3 + 2] = p.Z;
				}
				S.Pk[i] = S.First[i] = -1;
				_CollFace q;
				if( !Coll.ByFace.TryGetValue( _RotKeyN( t[0], t[1], t[2] ), out q ) || q.T.Length != 1 ) continue;
				S.Pk[i] = q.T[0][0]; S.Pl[i] = q.T[0][1];
				for( int k = 0; k < 3; k++ ) if( S.V[i * 3 + k] == q.T[0][2] ) S.First[i] = k;
			}
			foreach( var g in Enumerable.Range( 0, N ).Where( i => S.Pk[i] >= 0 ).GroupBy( i => S.Pk[i] ) ) { int[] an = g.OrderBy( i => S.Pl[i] ).ToArray(); for( int i = 0; i + 1 < an.Length; i++ ) S.Pairs.Add( new[] { an[i], an[i + 1] } ); }
			S.Seen = new int[S.V.Max() + 1];
			return S;
		}
		// (faces by places, corners at one place one)
		static List<int[]> _Welded( XbMesh X, XbCluster c, List<int[]> T ) {
			Dictionary<string, int> At = new Dictionary<string, int>();
			return T.Select( t => t.Select( v => { Vec3 p = _VPos( X, c.VB, v ); string s = p.X.ToString( "R" ) + " " + p.Y.ToString( "R" ) + " " + p.Z.ToString( "R" ); int n; if( !At.TryGetValue( s, out n ) ) At[s] = n = At.Count; return n; } ).ToArray() ).ToList();
		}
		static Dictionary<long, int> _Sides( List<int[]> W ) {
			Dictionary<long, int> E = new Dictionary<long, int>();		// (a side to its face * 3 + corner; -1 where two faces have it)
			for( int f = 0; f < W.Count; f++ ) for( int k = 0; k < 3; k++ ) { long n = ((long)W[f][k] << 32) | (uint)W[f][(k + 1) % 3]; E[n] = E.ContainsKey( n ) ? -1 : f * 3 + k; }
			return E;
		}
		// The faces of A one to one on those of B, by their neighbours from one face on; false: not the same model...
		static bool _SameModel( List<int[]> A, Dictionary<long, int> SA, List<int[]> B, Dictionary<long, int> SB, out int[] anFace, out int[] anTurn ) {
			int N = A.Count;
			anFace = new int[N]; anTurn = new int[N];
			for( int s = 0; s < N * 3; s++ ) {
				for( int i = 0; i < N; i++ ) anFace[i] = -1;
				Dictionary<int, int> To = new Dictionary<int, int>(), From = new Dictionary<int, int>();
				bool[] abB = new bool[N];
				Stack<int> Q = new Stack<int>();
				anFace[0] = s / 3; anTurn[0] = s % 3; abB[s / 3] = true; Q.Push( 0 );
				int nIn = 1;
				bool bOK = true;
				while( Q.Count > 0 && bOK ) {
					int f = Q.Pop(), g = anFace[f], r = anTurn[f];
					for( int k = 0; k < 3 && bOK; k++ ) {
						int a = A[f][k], b = B[g][(k + r) % 3], n;
						if( To.TryGetValue( a, out n ) ? n != b : From.ContainsKey( b ) ) { bOK = false; break; }
						To[a] = b; From[b] = a;
						int e, h;
						if( !SA.TryGetValue( ((long)A[f][(k + 1) % 3] << 32) | (uint)a, out e ) || e < 0 || anFace[e / 3] >= 0 ) continue;
						if( !SB.TryGetValue( ((long)B[g][(k + r + 1) % 3] << 32) | (uint)b, out h ) || h < 0 || abB[h / 3] ) { bOK = false; break; }
						anFace[e / 3] = h / 3; anTurn[e / 3] = (h % 3 - e % 3 + 3) % 3; abB[h / 3] = true; nIn++; Q.Push( e / 3 );
					}
				}
				if( bOK && nIn == N ) return true;
			}
			return false;
		}
		static int _SisterOff( _Sister S, int[] o, int[] at ) {
			int n = 0, nLast = -1;
			S.nStamp++;
			for( int i = 0; i < o.Length; i++ ) {
				int f = o[i];
				for( int k = 0; k < 3; k++ ) { int v = S.V[f * 3 + (S.First[f] + k) % 3]; if( S.Seen[v] == S.nStamp ) continue; S.Seen[v] = S.nStamp; if( v < nLast ) n++; else nLast = v; }
			}
			foreach( int[] q in S.Pairs ) if( at[q[0]] > at[q[1]] ) n++;
			return n;
		}
		static double _SisterSum( _Sister S, int[] o ) {
			float x = 0, y = 0, z = 0;
			for( int i = 0; i < o.Length; i++ ) for( int k = 0; k < 3; k++ ) { int j = o[i] * 9 + (S.First[o[i]] + k) % 3 * 3; x = (float)(x + S.P[j]); y = (float)(y + S.P[j + 1]); z = (float)(z + S.P[j + 2]); }
			return FixedMath.Log2( 1 + Math.Abs( (double)_FStepsL( (float)(x * S.Mul), S.Want[0] ) ) ) + FixedMath.Log2( 1 + Math.Abs( (double)_FStepsL( (float)(y * S.Mul), S.Want[1] ) ) ) + FixedMath.Log2( 1 + Math.Abs( (double)_FStepsL( (float)(z * S.Mul), S.Want[2] ) ) );
		}
		// The order (coded on L.O0) that holds in the list's mesh and all its sisters, and is legal here; null: none...
		static int[] _SisterOrder( XbMesh Mesh, _CList L ) {
			if( !Sisters || s_bInSibling || SiblingMaster == null || Mesh.GameCube || L.N < 12 || L.Twice || L.M.Clusters.Count != 1 || Mesh.Materials.Sum( m => m.Clusters.Count ) != 1 ) return null;
			List<int[]> WA = _Welded( Mesh, L.C, L.O0 );
			Dictionary<long, int> SA = _Sides( WA );
			int[] anSame = Enumerable.Range( 0, L.N ).ToArray(), anF, anT;
			List<_Sister> All = new List<_Sister> { _SisterOf( Mesh, L.M, L.C, L.O0, anSame, new int[L.N] ) };
			foreach( MstEntry e in SiblingMaster.Entries.Where( q => q.Ext == "ape" && !q.Base.Equals( Mesh.Name, StringComparison.OrdinalIgnoreCase ) ).OrderBy( q => q.Base, StringComparer.Ordinal ) ) {
				XbMesh X;
				try { X = XbMesh.Read( SiblingMaster, e ); } catch( Exception ) { continue; }
				if( X.Materials.Sum( m => m.Clusters.Count ) != 1 ) continue;
				XbMaterial M = X.Materials.First( m => m.Clusters.Count == 1 );
				List<int[]> T = X.Triangles( M.Clusters[0] );
				if( T.Count != L.N ) continue;
				List<int[]> WB = _Welded( X, M.Clusters[0], T );
				if( !_SameModel( WA, SA, WB, _Sides( WB ), out anF, out anT ) ) continue;
				All.Add( _SisterOf( X, M, M.Clusters[0], T, anF, anT ) );
			}
			if( All.Count < 2 ) return null;
			// (each face starts at one corner in all of them: the collision data's)
			for( int i = 0; i < L.N; i++ ) {
				int[] an = All.Select( s => s.First[i] ).Where( k => k >= 0 ).Distinct().ToArray();
				if( an.Length != 1 ) { _ComboNote( "{0}: the same model as {1}, but face {2} starts at {3}", Mesh.Name, string.Join( ", ", All.Skip( 1 ).Select( s => s.Name ) ), i, an.Length == 0 ? "a corner not known" : "different corners" ); return null; }
				foreach( _Sister s in All ) s.First[i] = an[0];
			}
			Random Rng = new Random( L.N );
			int N = L.N, nAsked = 0;
			int[] o = (int[])anSame.Clone(), p = new int[N], at = new int[N], anGot = null;
			Func<int[], int> Off = q => { for( int i = 0; i < N; i++ ) at[q[i]] = i; int n = 0; foreach( _Sister s in All ) n += _SisterOff( s, q, at ); return n; };
			long nTries = 0;
			double fNow = 5 * Off( o ) + All.Sum( s => _SisterSum( s, o ) ), fBest = fNow;
			HashSet<ulong> Known = new HashSet<ulong>();
			_WithList( Mesh, L, () => {
				for( int nLeg = 0; nLeg < SisterLegs && anGot == null; nLeg++ ) for( int t = 0; t < SisterLeg; t++ ) {
					nTries++;
					double fT = 3.0 * (1 - (double)t / SisterLeg) + 0.15;
					int nLen = Rng.Next( 3 ) == 0 ? 2 + Rng.Next( 10 ) : 1;
					if( nLen >= N ) continue;
					int a = Rng.Next( N - nLen + 1 ), b = Math.Max( 0, Math.Min( N - nLen, a + Rng.Next( 81 ) - 40 ) );
					if( a == b ) continue;
					Array.Copy( o, p, N );
					if( b > a ) Array.Copy( o, a + nLen, p, a, b - a ); else Array.Copy( o, b, p, b + nLen, a - b );
					Array.Copy( o, a, p, b, nLen );
					int nOff = Off( p );
					if( nOff * 5 > fNow + 12 * fT ) continue;
					double f = nOff * 5;
					foreach( _Sister s in All ) f += _SisterSum( s, p );
					if( f > fNow && Rng.NextDouble() >= FixedMath.Exp( (fNow - f) / fT ) ) continue;
					int[] z = o; o = p; p = z;
					fNow = f; fBest = Math.Min( fBest, f );
					if( f > 0 ) continue;
					// (right in all of them: the strips)
					int[] an = o.Select( i => i * 3 + All[0].First[i] ).ToArray();
					ulong h = 14695981039346656037UL;
					foreach( int c in an ) h = (h ^ (ulong)c) * 1099511628211UL;
					if( !Known.Add( h ) ) continue;
					nAsked++;
					if( _ComboLegal( Mesh, L, an ) && StripOrder.IndicesRight( _Decode( L, an ) ) ) { anGot = an; break; }
					if( nAsked >= SisterAsks ) return;
				}
			} );
			_ComboNote( "{0}: the same model as {1}: one order for all, {2} changes tried, nearest {3:F1}, {4} right in all: {5}", Mesh.Name, string.Join( ", ", All.Skip( 1 ).Select( s => s.Name ) ), nTries, fBest, nAsked, anGot != null ? "legal here" : "none legal here" );
			return anGot;
		}
	}
}
