//////////////////////////////////////////////////////////////////////////////////////
// PrimOrder.cs - lists that are 3ds Max sphere primitives, in the order Max makes their faces.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// gf_shield02's four materials are Max spheres of 24 segments, gomp12_sky's clouds domes of
// 16.  Max makes a sphere's faces in one fixed order: the cap round the first pole, the rings
// after it square by square (a, b, c), (a, c, d), the cap round the other pole.  All that is
// not known of it is the column it starts at, which way round and from which pole it goes, and
// whether the normals were flipped (each face's first two corners swapped).  Those are at most
// a few hundred orders, and the master's average position, a float sum in that very order,
// names one: gf_shield02's four averages come out to the bit from the same column, where orders
// found for the strips alone were a hundred steps away on every axis.
// An order is taken only where the strips, the first uses and the collision data allow it too.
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
		public static bool PrimOrder = true;			// (--noprimorder)
		public static int PrimTries = 40000;			// (orders of a list of several parts summed at most)

		static string _PrimKey( int a, int b, int c ) { return _RotKey( a, b, c ); }

		// The rings of a part from a pole outward, each in step with the one before: a ring's place k lies over the side k, k + 1 of
		// the ring before it.  Null where the part is no such grid; pEnd the other pole or -1...
		static List<int[]> _PrimRings( List<int[]> T, int nPole, out int nEnd ) {
			nEnd = -1;
			Dictionary<int, int> Cap = new Dictionary<int, int>();
			List<int[]> Left = new List<int[]>();
			foreach( int[] t in T ) {
				int k = Array.IndexOf( t, nPole );
				if( k < 0 ) { Left.Add( t ); continue; }
				if( Cap.ContainsKey( t[(k + 1) % 3] ) ) return null;
				Cap[t[(k + 1) % 3]] = t[(k + 2) % 3];
			}
			int n = Cap.Count, p = Cap.Keys.First();
			List<int> R0 = new List<int>();
			for( int k = 0; k < n; k++ ) { if( R0.Contains( p ) ) return null; R0.Add( p ); if( !Cap.TryGetValue( p, out p ) ) return null; }
			if( n < 3 || p != R0[0] ) return null;
			List<int[]> R = new List<int[]> { R0.ToArray() };
			HashSet<int> Seen = new HashSet<int>( R0 ) { nPole };
			while( Left.Count > 0 ) {
				int[] r = R[R.Count - 1];
				Dictionary<int, int> At = Enumerable.Range( 0, n ).ToDictionary( k => r[k] );
				List<int[]> One = Left.Where( t => t.Count( q => At.ContainsKey( q ) ) == 2 ).ToList(), Two = Left.Where( t => t.Count( q => At.ContainsKey( q ) ) == 1 ).ToList();
				if( One.Count != n ) return null;
				int[] o = Enumerable.Repeat( -1, n ).ToArray();
				foreach( int[] t in One ) {
					int[] an = t.Where( q => At.ContainsKey( q ) ).Select( q => At[q] ).ToArray();
					int k = (an[0] + 1) % n == an[1] ? an[0] : (an[1] + 1) % n == an[0] ? an[1] : -1;
					if( k < 0 || o[k] >= 0 ) return null;
					o[k] = t.First( q => !At.ContainsKey( q ) );
				}
				// (the other cap: every side of the last ring to one place, and nothing after it)
				if( Two.Count == 0 && Left.Count == n && o.All( q => q == o[0] ) ) { nEnd = o[0]; return R; }
				if( Two.Count != n || o.Distinct().Count() != n || o.Any( q => Seen.Contains( q ) ) ) return null;
				foreach( int q in o ) Seen.Add( q );
				R.Add( o );
				HashSet<int[]> Used = new HashSet<int[]>( One.Concat( Two ) );
				Left = Left.Where( t => !Used.Contains( t ) ).ToList();
			}
			return R;
		}
		// The orders Max may have made a part's faces in, as faces on the part's places...
		static List<int[][]> _PrimOrders( List<int[]> T ) {
			List<int[][]> Out = new List<int[][]>();
			Dictionary<int, int> Val = new Dictionary<int, int>();
			foreach( int q in T.SelectMany( t => t ) ) { int n; Val.TryGetValue( q, out n ); Val[q] = n + 1; }
			int nMax = Val.Values.Max();
			if( nMax < 6 || Val.Count( q => q.Value == nMax ) > 2 ) return Out;
			HashSet<string> Have = new HashSet<string>( T.Select( t => _PrimKey( t[0], t[1], t[2] ) ) ), Known = new HashSet<string>();
			if( Have.Count != T.Count ) return Out;
			foreach( int nPole in Val.Where( q => q.Value == nMax ).Select( q => q.Key ).OrderBy( q => q ) ) {
				int nEnd;
				List<int[]> R = _PrimRings( T, nPole, out nEnd );
				if( R == null || R[0].Length != nMax ) continue;
				int n = nMax;
				for( int nVar = 0; nVar < n * 16; nVar++ ) {
					int s = nVar / 16, d = (nVar & 1) == 0 ? 1 : n - 1, nShift = (nVar >> 1) & 1;
					bool bOther = (nVar & 4) != 0, bFlip = (nVar & 8) != 0;
					Func<int, int, int> Q = ( i, k ) => R[i][((s + d * (k % n) - i * nShift) % n + n) % n];
					List<int[]> F = new List<int[]>( T.Count );
					for( int k = 0; k < n; k++ ) F.Add( new[] { nPole, Q( 0, k ), Q( 0, k + 1 ) } );
					for( int i = 0; i + 1 < R.Count; i++ ) for( int k = 0; k < n; k++ ) {
						int a = Q( i, k ), b = Q( i + 1, k ), c = Q( i + 1, k + 1 ), e = Q( i, k + 1 );
						if( !bOther ) { F.Add( new[] { a, b, c } ); F.Add( new[] { a, c, e } ); } else { F.Add( new[] { b, c, e } ); F.Add( new[] { b, e, a } ); }
					}
					if( nEnd >= 0 ) for( int k = 0; k < n; k++ ) F.Add( new[] { nEnd, Q( R.Count - 1, k + 1 ), Q( R.Count - 1, k ) } );
					if( bFlip ) foreach( int[] t in F ) { int q = t[0]; t[0] = t[1]; t[1] = q; }
					if( F.Count == T.Count && F.All( t => Have.Contains( _PrimKey( t[0], t[1], t[2] ) ) ) && Known.Add( string.Join( " ", F.SelectMany( t => t ) ) ) ) Out.Add( F.ToArray() );
				}
			}
			return Out;
		}
		// A list's faces split into parts joined by their places, each as (face, corners as places)...
		static List<List<int>> _PrimParts( List<int[]> T ) {
			Dictionary<int, int> Up = new Dictionary<int, int>();
			Func<int, int> Top = q => { while( Up[q] != q ) q = Up[q] = Up[Up[q]]; return q; };
			foreach( int[] t in T ) { foreach( int q in t ) if( !Up.ContainsKey( q ) ) Up[q] = q; Up[Top( t[0] )] = Top( t[1] ); Up[Top( t[1] )] = Top( t[2] ); }
			return Enumerable.Range( 0, T.Count ).GroupBy( k => Top( T[k][0] ) ).Select( g => g.ToList() ).ToList();
		}
		// A list that is its material's only one, all of it spheres and domes: the order of theirs that gives the material's average to the bit
		// and is legal.  Coded as _CList has it, or null...
		static int[] _PrimList( XbMesh Mesh, _CList L ) {
			Dictionary<string, int> Place = new Dictionary<string, int>();
			List<int[]> T = new List<int[]>( L.N );
			for( int t = 0; t < L.N; t++ ) {
				int[] an = new int[3];
				for( int k = 0; k < 3; k++ ) {
					string s = BitConverter.ToString( BitConverter.GetBytes( L.Pos[1][t * 9 + k * 3] ) ) + BitConverter.ToString( BitConverter.GetBytes( L.Pos[1][t * 9 + k * 3 + 1] ) ) + BitConverter.ToString( BitConverter.GetBytes( L.Pos[1][t * 9 + k * 3 + 2] ) );
					if( !Place.TryGetValue( s, out an[k] ) ) Place[s] = an[k] = Place.Count;
				}
				T.Add( an );
			}
			List<List<int>> Parts = _PrimParts( T );
			if( Parts.Count > 3 || Parts.Any( p => p.Count < 12 ) ) return null;
			List<List<int[]>> Orders = new List<List<int[]>>();
			foreach( List<int> p in Parts ) {
				Dictionary<string, int> Face = p.ToDictionary( t => _PrimKey( T[t][0], T[t][1], T[t][2] ), t => t );
				List<int[]> O = _PrimOrders( p.Select( t => T[t] ).ToList() ).Select( F => F.Select( q => { int t = Face[_PrimKey( q[0], q[1], q[2] )]; return t * 3 + Array.IndexOf( T[t], q[0] ); } ).ToArray() ).ToList();
				if( O.Count == 0 ) return null;
				Orders.Add( O );
			}
			List<int[]> Right = new List<int[]>();
			float[] afT = new float[3];
			int nAsked = 0;
			foreach( int[] anP in _PrimPerms( Parts.Count ) ) {
				int[] at = new int[anP.Length];
				while( nAsked < PrimTries ) {
					nAsked++;
					int[] an = Enumerable.Range( 0, anP.Length ).SelectMany( k => Orders[anP[k]][at[k]] ).ToArray();
					if( _SumIs( L, 1, an, afT ) ) Right.Add( an );
					int j = anP.Length - 1;
					while( j >= 0 && ++at[j] == Orders[anP[j]].Count ) at[j--] = 0;
					if( j < 0 ) break;
				}
			}
			int nPlain = Right.Count;
			if( Right.Count == 0 && Parts.Count == 1 ) Right = _PrimRingBlocks( L, T, ref nAsked );
			int[] anTake = null;
			int nLegal = 0;
			if( Right.Count > 0 ) _WithList( Mesh, L, () => { foreach( int[] an in Right ) if( _ComboLegal( Mesh, L, an ) ) { nLegal++; if( anTake == null ) anTake = an; } } );
			_ComboNote( "{0} seg {1} list at {2} ({3} faces, {4} parts): {5} orders of a Max sphere, {6} with the material's average{8}, {7} legal", Mesh.Name, L.X.Seg, L.C.ListStart, L.N, Parts.Count, nAsked, Right.Count, nLegal, nPlain == 0 && Right.Count > 0 ? " (rings made again)" : "" );
			return anTake;
		}
		// A dome some of whose rings were made again after it: Max's order up to the first of those, then ring after ring, each round from its own
		// first face with its own first corners.  The vertices' numbers, given at their first use, say which ring comes when and most of where it
		// starts (gomp12_sky's gradient: the cap, rings 1 to 5, 8, then 7 and 6); the average tells the rest...
		static List<int[]> _PrimRingBlocks( _CList L, List<int[]> T, ref int nAsked ) {
			List<int[]> Right = new List<int[]>();
			Dictionary<int, int> Val = new Dictionary<int, int>();
			foreach( int q in T.SelectMany( t => t ) ) { int n0; Val.TryGetValue( q, out n0 ); Val[q] = n0 + 1; }
			int n = Val.Values.Max(), nEnd;
			if( n < 6 || Val.Count( q => q.Value == n ) != 1 ) return Right;
			int nPole = Val.First( q => q.Value == n ).Key;
			List<int[]> R = _PrimRings( T, nPole, out nEnd );
			if( R == null || nEnd >= 0 || R.Count < 3 ) return Right;
			Dictionary<string, int> Face = new Dictionary<string, int>();
			for( int t = 0; t < T.Count; t++ ) Face[_PrimKey( T[t][0], T[t][1], T[t][2] )] = t;
			Func<int[], int> Code = q => { int t; return Face.TryGetValue( _PrimKey( q[0], q[1], q[2] ), out t ) ? t * 3 + Array.IndexOf( T[t], q[0] ) : -1; };
			// (the first uses: a block of faces from the next number on; -1 where a vertex comes out of turn)
			Func<bool[], int, int[], int> Use = ( abUsed, nNext, an ) => {
				foreach( int c in an ) for( int k = 0; k < 3; k++ ) {
					int v = L.V[c / 3 * 3 + (c % 3 + k) % 3];
					if( abUsed[v] ) continue;
					if( v != nNext ) return -1;
					abUsed[v] = true; nNext++;
				}
				return nNext;
			};
			// (Max's own caps and rings that begin the list)
			for( int nVar = 0; nVar < n * 16 && Right.Count < 64; nVar++ ) {
				int s = nVar / 16, d = (nVar & 1) == 0 ? 1 : n - 1, nShift = (nVar >> 1) & 1;
				bool bOther = (nVar & 4) != 0, bFlip = (nVar & 8) != 0;
				Func<int, int, int> Q = ( i, k ) => R[i][((s + d * (k % n) - i * nShift) % n + n) % n];
				Func<int[], int> Make = q => Code( bFlip ? new[] { q[1], q[0], q[2] } : q );
				int[] anCap = Enumerable.Range( 0, n ).Select( k => Make( new[] { nPole, Q( 0, k ), Q( 0, k + 1 ) } ) ).ToArray();
				if( anCap.Any( c => c < 0 ) ) continue;
				bool[] abUsed = new bool[L.VB.Length];
				int nNext = Use( abUsed, 0, anCap );
				if( nNext < 0 ) continue;
				// (each ring's faces round it, in the direction gone)
				int[][] Ring = new int[R.Count][];
				bool bOK = true;
				for( int i = 1; i < R.Count && bOK; i++ ) {
					Ring[i] = Enumerable.Range( 0, n ).SelectMany( k => {
						int a = Q( i - 1, k ), b = Q( i, k ), c = Q( i, k + 1 ), e = Q( i - 1, k + 1 );
						return !bOther ? new[] { Make( new[] { a, b, c } ), Make( new[] { a, c, e } ) } : new[] { Make( new[] { b, c, e } ), Make( new[] { b, e, a } ) };
					} ).ToArray();
					bOK = Ring[i].All( c => c >= 0 );
				}
				if( !bOK ) continue;
				List<int> Head = new List<int>( anCap );
				int nRing = 1;
				for( ; nRing < R.Count; nRing++ ) {
					bool[] ab = (bool[])abUsed.Clone();
					int nTo = Use( ab, nNext, Ring[nRing] );
					if( nTo < 0 ) break;
					abUsed = ab; nNext = nTo; Head.AddRange( Ring[nRing] );
				}
				List<int> Rest = Enumerable.Range( nRing, R.Count - nRing ).ToList();
				_ComboNote( "seg {0} list at {1}: Max's order from column {2}: {3} of {4} rings follow the first uses", L.X.Seg, L.C.ListStart, s, nRing, R.Count );
				if( nRing < 2 || Rest.Count > 4 ) continue;
				float[] af0 = (float[])L.Start[1].Clone();
				_AddOrder( af0, L.Pos[1], Head.ToArray() );
				int nSeen = 0;
				_PrimBlocks( L, Ring, Rest, abUsed, nNext, Head, af0, Use, Right, ref nSeen );
				nAsked += nSeen;
			}
			return Right;
		}
		static void _PrimBlocks( _CList L, int[][] Ring, List<int> Rest, bool[] abUsed, int nNext, List<int> Head, float[] afSum, Func<bool[], int, int[], int> Use, List<int[]> Right, ref int nSeen ) {
			if( Rest.Count == 0 ) {
				nSeen++;
				float[] afT = (float[])afSum.Clone();
				_Add( afT, L.After[1] );
				if( (float)(afT[0] * L.Mul[1]) == L.Want[1][0] && (float)(afT[1] * L.Mul[1]) == L.Want[1][1] && (float)(afT[2] * L.Mul[1]) == L.Want[1][2] ) Right.Add( Head.ToArray() );
				return;
			}
			foreach( int i in Rest ) {
				int N = Ring[i].Length;
				int[] an = new int[N];
				for( int nWay = 0; nWay < 2; nWay++ ) for( int s = 0; s < N; s++ ) for( int nTurn = 0; nTurn < 9; nTurn++ ) {
					for( int k = 0; k < N; k++ ) {
						int j = nWay == 0 ? (s + k) % N : (s - k + N) % N, c = Ring[i][j], t = j % 2 == 0 ? nTurn % 3 : nTurn / 3;
						an[k] = c / 3 * 3 + (c % 3 + t) % 3;
					}
					bool[] ab = (bool[])abUsed.Clone();
					int nTo = Use( ab, nNext, an );
					if( nTo < 0 ) continue;
					float[] af = (float[])afSum.Clone();
					_AddOrder( af, L.Pos[1], an );
					Head.AddRange( an );
					_PrimBlocks( L, Ring, Rest.Where( q => q != i ).ToList(), ab, nTo, Head, af, Use, Right, ref nSeen );
					Head.RemoveRange( Head.Count - N, N );
				}
			}
		}
		static IEnumerable<int[]> _PrimPerms( int n ) {
			if( n == 1 ) return new[] { new[] { 0 } };
			if( n == 2 ) return new[] { new[] { 0, 1 }, new[] { 1, 0 } };
			return new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };
		}
		// Every list off by its material's average or its segment's sphere that is made of such parts, put in Max's order.  True: something written...
		static bool _PrimPass( XbMesh Mesh, List<_SegCtx> Ctxs, HashSet<int> SegOff ) {
			bool bAny = false;
			foreach( _SegCtx x in Ctxs ) foreach( _Redo r in x.Redos ) {
				_CList L = _MakeCList( Mesh, x, r );
				if( L == null || L.N < 12 || L.M.Clusters.Count != 1 || L.Mul[1] == 0 || (!SegOff.Contains( x.Seg ) && !_MtlOff( Mesh, L.M )) ) continue;
				int[] an = _PrimList( Mesh, L );
				if( an != null && _WriteCombo( Mesh, L, an ) ) bAny = true;
			}
			return bAny;
		}
	}
}
