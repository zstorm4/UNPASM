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
#if LMTOOLS
		// UNPASM_TRYORDERS=<file>: orders for a list worked out elsewhere, one a line (<mesh> <list start>: v,v,v v,v,v ... in the VB's numbers), each asked of
		// the stripper, the first uses and the collision data; the first that all of them give is taken, else the search starts from the one that comes furthest...
		static List<int[]> _TryOrders( XbMesh Mesh, XbCluster C, List<int[]> ListFaces, List<int[]> StripFaces, Func<Func<int[], int[]>> MakeChain, Func<List<int[]>, bool> Sum ) {
			string sFile = Environment.GetEnvironmentVariable( "UNPASM_TRYORDERS" );
			if( sFile == null || s_bCollectOnly ) return null;
			string sHead = Mesh.Name + " " + C.ListStart + ": ";
			int nAsked = 0, nStrips = 0, nUses = 0;
			foreach( string sLine in System.IO.File.ReadLines( sFile ).Where( q => q.StartsWith( sHead ) ) ) {
				List<int[]> O = sLine.Substring( sHead.Length ).Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( q => q.Split( ',' ).Select( int.Parse ).ToArray() ).ToList();
				nAsked++;
				StripOrder.OpenOnly = true;
				StripOrder.Solve( ListFaces, StripFaces, 100, 1, O, MakeChain, Sum );
				StripOrder.OpenOnly = false;
				bool bW = StripOrder.Whole( O ), bU = StripOrder.FirstUseOk( O );
				if( bW ) nStrips++; if( bU ) nUses++;
				if( bW && bU && StripOrder.Perfect( O ) && StripOrder.IndicesRight( O ) && _SegCollOrderOk( Mesh, C, O ) ) { Console.WriteLine( "  tryorders: {0} list at {1}: order {2} right", Mesh.Name, C.ListStart, nAsked ); return O; }
			}
			if( nAsked > 0 ) Console.WriteLine( "  tryorders: {0} list at {1}: {2} orders, {3} with the strips, {4} with the first uses, none with all", Mesh.Name, C.ListStart, nAsked, nStrips, nUses );
			return null;
		}
#endif
		// A segment off with one undrawn material: its place among the drawn ones is known by the vertices only where it shares their buffer, and by the
		// leaves' packets only where no packet holds triangles of the materials on both sides of it (pasm puts a triangle in the leaf's packet of its kind,
		// whichever material came before).  So every other place that gives the leaves' packets in the master's order, the segment asked again at each.
		// (godm_bars: after the first material, where the leaves' first packets have triangles of the first and the second.)
		public static bool NoDrawPlaces = true;			// (--nonodrawplaces)
		static bool _NoDrawPlacePass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, HashSet<int> SegOff ) {
			bool bAny = false;
			foreach( _SegCtx x in Ctxs ) {
				if( !SegOff.Contains( x.Seg ) || !_SphereOff( Mesh, x ) ) continue;
				List<ApeMaterial> Was = x.Ape.Materials.ToList();
				List<ApeMaterial> Undrawn = Was.Where( m => (m.Flags & 0x01) != 0 ).ToList();
				if( Undrawn.Count != 1 || Was.Count < 3 ) continue;
				ApeMaterial U = Undrawn[0];
				// (each collision triangle's material: a drawn list's by its face, else the undrawn one)
				Dictionary<XbCluster, ApeMaterial> MtlOf = new Dictionary<XbCluster, ApeMaterial>();
				foreach( _Redo r in x.Redos ) MtlOf[r.Cluster] = r.Mtl;
				Dictionary<string, ApeMaterial> ByFace = new Dictionary<string, ApeMaterial>();
				bool bKnown = true;
				HashSet<int> DrawnVB = new HashSet<int>(), UndrawnVB = new HashSet<int>();
				Dictionary<ApeMaterial, int> VBOf = new Dictionary<ApeMaterial, int>();
				foreach( XbMaterial xm in Mesh.Materials ) foreach( XbCluster c in xm.Clusters.Where( c => c.Seg == x.Seg ) ) {
					ApeMaterial am;
					if( !MtlOf.TryGetValue( c, out am ) && (am = _MtlByFaces( Mesh, x, c, Was, MtlOf )) == null ) { bKnown = false; continue; }
					MtlOf[c] = am;
					VBOf[am] = c.VB;
					foreach( int[] t in Mesh.Triangles( c ) ) ByFace[c.VB + ":" + _RotKey( t[0], t[1], t[2] )] = am;
				}
				List<XbCollTri> Coll = Mesh.CollTris.Where( q => q.Seg == x.Seg ).ToList();
				if( !bKnown || Coll.Count == 0 ) { _ComboNote( "{0} seg {1}: {2}: its undrawn material's place not asked", Mesh.Name, x.Seg, bKnown ? "no collision data" : "lists without a material" ); continue; }
				Dictionary<XbCollTri, ApeMaterial> Of = new Dictionary<XbCollTri, ApeMaterial>();
				foreach( XbCollTri q in Coll ) {
					ApeMaterial am;
					// (a collision triangle has the face's corners 0, 2, 1)
					if( !ByFace.TryGetValue( q.VB + ":" + _RotKey( q.Idx[0], q.Idx[2], q.Idx[1] ), out am ) ) { am = U; UndrawnVB.Add( q.VB ); }
					Of[q] = am;
				}
				if( UndrawnVB.Count == 0 ) { _ComboNote( "{0} seg {1}: no collision triangle of its undrawn material", Mesh.Name, x.Seg ); continue; }
				var Leaves = Coll.GroupBy( q => (q.Tree << 16) | q.Node ).Select( g => g.GroupBy( q => q.Packet ).OrderBy( p => p.Key ).Select( p => p.Select( q => Of[q] ).Distinct().ToArray() ).ToArray() ).ToArray();
				Func<bool> Holds = () => {
					List<ApeMaterial> KM = _KongMtls( x.Ape );
					foreach( var Leaf in Leaves ) { int nLast = -1; foreach( var P in Leaf ) { int n = P.Min( am => KM.IndexOf( am ) ); if( n < nLast ) return false; nLast = n; } }
					return true;
				};
				if( !Holds() ) { _ComboNote( "{0} seg {1}: the leaves' packets are not in its materials' order as it stands", Mesh.Name, x.Seg ); continue; }
				int nWas = Was.IndexOf( U ), nTried = 0;
				uint[] anWas = x.Ape.Indices.ToArray();
				Vec3[] Pos0 = x.Ape.Verts.Select( v => v.Pos ).ToArray();
				Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
				Action Undo = () => {
					x.Ape.Materials.Clear(); x.Ape.Materials.AddRange( Was );
					for( int k = 0; k < anWas.Length; k++ ) x.Ape.Indices[k] = anWas[k];
					for( int k = 0; k < Pos0.Length; k++ ) x.Ape.Verts[k].Pos = Pos0[k];
					_FinalOrder = new Dictionary<XbCluster, List<int[]>>( WasFinal );
				};
				bool bDone = false;
				for( int p = 0; p < Was.Count && !bDone; p++ ) {
					if( p == nWas ) continue;
					// (not past a material whose vertices are in its buffer)
					if( Enumerable.Range( Math.Min( p, nWas ), Math.Abs( p - nWas ) + 1 ).Any( k => { int vb; return Was[k] != U && VBOf.TryGetValue( Was[k], out vb ) && UndrawnVB.Contains( vb ); } ) ) { _ComboNote( "{0} seg {1}: its undrawn material not to place {2}: a buffer shared", Mesh.Name, x.Seg, p ); continue; }
					x.Ape.Materials.Remove( U ); x.Ape.Materials.Insert( p, U );
					if( !Holds() ) { _ComboNote( "{0} seg {1}: its undrawn material not to place {2}: the packets", Mesh.Name, x.Seg, p ); Undo(); continue; }
					nTried++;
					string sSteps = string.Join( " ", _SegSumSteps( Mesh, x.Seg, x.Ape ) );
					if( _SphereOff( Mesh, x ) && Mesh.Bones.Count > 0 ) SphereFit.Fit( Mesh, _FitSegs );
					bDone = !_SphereOff( Mesh, x );
					if( !bDone && UseOrder.On ) {
						s_bNatural = true;
						try { _ComboSegments( Mesh, f, new List<_SegCtx> { x }, new HashSet<int> { x.Seg }, null ); } finally { s_bNatural = false; }
						bDone = !_SphereOff( Mesh, x );
					}
					if( !bDone ) { _ComboSegments( Mesh, f, new List<_SegCtx> { x }, new HashSet<int> { x.Seg }, null ); bDone = !_SphereOff( Mesh, x ); }
					if( !bDone && SumChain ) bDone = _ChainOne( Mesh, f, Ctxs, x, null, false, 0, 1 );
					_ComboNote( "{0} seg {1}: its undrawn material at place {2} of {3} in place of {4} (sum {5} steps off there): {6}", Mesh.Name, x.Seg, p, Was.Count, nWas, sSteps, bDone ? "right" : "not right" );
					if( !bDone ) Undo();
				}
				if( bDone ) bAny = true;
			}
			return bAny;
		}
		// (the .ape's material of a list too short to be searched, which the segment's lists for that do not name: by its triangles' places)
		static ApeMaterial _MtlByFaces( XbMesh Mesh, _SegCtx x, XbCluster c, List<ApeMaterial> Mtls, Dictionary<XbCluster, ApeMaterial> Taken ) {
			XbSeg Seg = Mesh.Segs[x.Seg];
			if( Seg.BoneMtxCount > 1 ) return null;
			bool bBone = Mesh.Bones.Count > 0 && Seg.BoneMtxCount == 1 && Seg.BoneMtxIndex[0] < Mesh.Bones.Count;
			Func<Vec3, string> S1 = p => (p.X + 0f).ToString( "R" ) + "," + (p.Y + 0f).ToString( "R" ) + "," + (p.Z + 0f).ToString( "R" );
			Func<IEnumerable<Vec3>, string> Key = P => string.Join( ";", P.Select( S1 ).OrderBy( s => s, StringComparer.Ordinal ) );
			List<int[]> T = Mesh.Triangles( c );
			string sWant = Key( T.SelectMany( t => t ).Select( i => _VPos( Mesh, c.VB, i ) ) );
			foreach( ApeMaterial m in Mtls ) {
				if( (m.Flags & 0x01) != 0 || (int)m.NumIndices != T.Count * 3 || Taken.ContainsValue( m ) ) continue;
				if( Key( Enumerable.Range( (int)m.FirstIndex, (int)m.NumIndices ).Select( k => x.Ape.Verts[(int)x.Ape.Indices[k]].Pos ).Select( p => bBone ? _PasmToBone( Mesh.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p ) : p ) ) == sWant ) return m;
			}
			return null;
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
