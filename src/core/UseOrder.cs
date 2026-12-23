//////////////////////////////////////////////////////////////////////////////////////
// UseOrder.cs - a display list's source order read off its vertices' numbers.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm numbers a vertex buffer's vertices as the source's triangles use them for the first
// time (the hash of MLHash.h), list after list.  So a list's vertices in the order of their
// numbers are the source's own walk over the mesh, and where a modelling tool made the faces
// in some regular way (rings, rows, one quad after another) that walk names nearly every
// face's place: the next number belongs to a face that brings it in.  Left open are the faces
// that bring in nothing new and the corner a face starts at.  A face beside its quad's other
// half follows it; the corners follow one rule for the first halves, one for the second and
// one for faces alone, 27 ways in all.  Each order so made is asked of the stripper, the
// first uses, the collision data and the material's average, which is quick, where the search
// from the strips alone has as many orders to go through as there are ways round.
// (The skies' gradient domes, left by every search: the first order asked was the art's.)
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

	static class UseOrder {
		public static bool On = true;				// (--nouseorder)
		public static int OrderFaces = 600000;		// (faces in the orders asked of a list, at most: 60 orders of any)
		public static int MaxRuns = 40;				// (runs of joined faces, for a rule that changes at one)

		class Face { public int[] V, P; public int[] Before;  public int Mate = -1; public List<int> Next = new List<int>(); }		// (its corners as numbered and as places)

		// The orders to ask, best first.  T: the list's faces as drawn; PosOf: a vertex's place; nLo: vertices below it were in before the list;
		// Info: a face's collision triangle, its packet, its place there and
		// its first corner, or null (by the face's place in T)...
		public static IEnumerable<List<int[]>> Orders( List<int[]> T, Func<int, Vec3> PosOf, int nLo, Func<int, int[]> Info ) {
			Func<int, int> Fixed = f => { int[] a = Info( f ); return a == null ? -1 : a[2]; };
			int N = T.Count;
			// (places: corners closer than a thousandth of the list's size are one, the seams of smoothing and texture closed)
			Dictionary<int, int> Place = new Dictionary<int, int>();
			List<Vec3> At = new List<Vec3>();
			int[] anV = T.SelectMany( t => t ).Distinct().OrderBy( i => i ).ToArray();
			Dictionary<string, int> Cell = new Dictionary<string, int>();
			foreach( int v in anV ) {
				Vec3 p = PosOf( v );
				string s = p.X.ToString( "R" ) + " " + p.Y.ToString( "R" ) + " " + p.Z.ToString( "R" );
				int n; if( !Cell.TryGetValue( s, out n ) ) { Cell[s] = n = At.Count; At.Add( p ); }
				Place[v] = n;
			}
			Face[] F = T.Select( t => new Face { V = t, P = t.Select( v => Place[v] ).ToArray() } ).ToArray();
			Func<int, int, double> Len = ( a, b ) => { double x = (double)At[a].X - At[b].X, y = (double)At[a].Y - At[b].Y, z = (double)At[a].Z - At[b].Z; return x * x + y * y + z * z; };
			// (neighbours, over a side gone the other way round; a quad's halves are each other's neighbour over the longest side of both)
			Dictionary<long, List<int>> Side = new Dictionary<long, List<int>>();
			for( int f = 0; f < N; f++ ) for( int k = 0; k < 3; k++ ) {
				long n = ((long)F[f].P[k] << 32) | (uint)F[f].P[(k + 1) % 3];
				List<int> L; if( !Side.TryGetValue( n, out L ) ) Side[n] = L = new List<int>(); L.Add( f );
			}
			// (a packet's triangles are in the source's order: the faces that must be placed before each)
			foreach( var g in Enumerable.Range( 0, N ).Where( f => Info( f ) != null ).GroupBy( f => Info( f )[0] ) ) {
				int nWas = -1;
				foreach( int f in g.OrderBy( f => Info( f )[1] ) ) { if( nWas >= 0 ) F[f].Before = new[] { nWas }; nWas = f; }
			}
			int[] anLong = new int[N];
			for( int f = 0; f < N; f++ ) {
				double fBest = -1;
				for( int k = 0; k < 3; k++ ) {
					double d = Len( F[f].P[k], F[f].P[(k + 1) % 3] );
					if( d > fBest * 1.0001 ) { fBest = d; anLong[f] = k; }
					List<int> L; if( Side.TryGetValue( ((long)F[f].P[(k + 1) % 3] << 32) | (uint)F[f].P[k], out L ) ) foreach( int g in L ) if( g != f && !F[f].Next.Contains( g ) ) F[f].Next.Add( g );
				}
			}
			// (the two halves of a quad.  By the side: each other's neighbour over the longest side of both.  By the bend: the pairs of neighbours that lie
			// flattest together first, a shorter side between them against it)
			int[][] Mates = { Enumerable.Repeat( -1, N ).ToArray(), Enumerable.Repeat( -1, N ).ToArray() };
			for( int f = 0; f < N; f++ ) {
				int k = anLong[f];
				List<int> L; if( !Side.TryGetValue( ((long)F[f].P[(k + 1) % 3] << 32) | (uint)F[f].P[k], out L ) || L.Count != 1 ) continue;
				int g = L[0];
				if( g != f && F[g].P[anLong[g]] == F[f].P[(k + 1) % 3] && F[g].P[(anLong[g] + 1) % 3] == F[f].P[k] ) Mates[0][f] = g;
			}
			double[][] aNorm = F.Select( f => { Vec3 a = At[f.P[0]], b = At[f.P[1]], c = At[f.P[2]]; double ux = (double)b.X - a.X, uy = (double)b.Y - a.Y, uz = (double)b.Z - a.Z, vx = (double)c.X - a.X, vy = (double)c.Y - a.Y, vz = (double)c.Z - a.Z, x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx, l = Math.Sqrt( x * x + y * y + z * z ); return l > 0 ? new[] { x / l, y / l, z / l } : new double[3]; } ).ToArray();
			List<KeyValuePair<double, int[]>> Pairs = new List<KeyValuePair<double, int[]>>();
			for( int f = 0; f < N; f++ ) for( int k = 0; k < 3; k++ ) {
				List<int> L; if( !Side.TryGetValue( ((long)F[f].P[(k + 1) % 3] << 32) | (uint)F[f].P[k], out L ) || L.Count != 1 || L[0] <= f ) continue;
				int g = L[0];
				double fDot = aNorm[f][0] * aNorm[g][0] + aNorm[f][1] * aNorm[g][1] + aNorm[f][2] * aNorm[g][2], fSide = Len( F[f].P[k], F[f].P[(k + 1) % 3] );
				double fLong = Math.Max( Len( F[f].P[anLong[f]], F[f].P[(anLong[f] + 1) % 3] ), Len( F[g].P[anLong[g]], F[g].P[(anLong[g] + 1) % 3] ) );
				Pairs.Add( new KeyValuePair<double, int[]>( Math.Round( 1 - fDot, 3 ) + 0.1 * (1 - (fLong > 0 ? Math.Sqrt( fSide / fLong ) : 0)), new[] { f, g } ) );
			}
			foreach( var q in Pairs.OrderBy( q => q.Key ).ThenBy( q => q.Value[0] ) ) if( q.Key < 0.5 && Mates[1][q.Value[0]] < 0 && Mates[1][q.Value[1]] < 0 ) { Mates[1][q.Value[0]] = q.Value[1]; Mates[1][q.Value[1]] = q.Value[0]; }
			HashSet<string> Known = new HashSet<string>();
			int[,] anWays = { { 0, 3, 1, 0 }, { 0, 0, 1, 0 }, { 0, 4, 1, 1 }, { 0, 4, 1, 0 }, { 0, 3, 1, 1 }, { 1, 4, 1, 1 }, { 0, 2, 0, 0 }, { 1, 3, 1, 0 }, { 0, 1, 1, 0 }, { 1, 2, 0, 0 }, { 1, 0, 1, 0 }, { 2, 4, 1, 1 }, { 2, 3, 1, 1 }, { 2, 3, 1, 0 }, { 2, 0, 0, 0 } };		// (_Walk's bLate, nBring, bAfter; whose quads)
			// (every walk with the plain rules for its corners first, then with a rule that changes, then with the quads' own; so many orders at most, fewer of
			// a longer list: each is a run of the stripper)
			List<KeyValuePair<int, int[]>> Walks = new List<KeyValuePair<int, int[]>>();
			HashSet<string> Seen = new HashSet<string>();
			for( int nWay = 0; nWay < anWays.GetLength( 0 ); nWay++ ) {
				for( int f = 0; f < N; f++ ) F[f].Mate = Mates[anWays[nWay, 3]][f];
				int[] an = _Walk( F, anV, nLo, anWays[nWay, 0], anWays[nWay, 1], anWays[nWay, 2] != 0 );
				if( an != null && Seen.Add( string.Join( " ", an ) ) ) Walks.Add( new KeyValuePair<int, int[]>( anWays[nWay, 3], an ) );
			}
			bool bAllFixed = Enumerable.Range( 0, N ).All( f => Fixed( f ) >= 0 );
			int nGiven = 0, nMost = Math.Max( 60, OrderFaces / N );
			for( int nPhase = 0; nPhase < (bAllFixed ? 1 : 3); nPhase++ ) foreach( var kvWalk in Walks ) {
				int[] anWalk = kvWalk.Value;
				for( int f = 0; f < N; f++ ) F[f].Mate = Mates[kvWalk.Key][f];
				// (the corners: by the side to the other half, for the half that comes first and the one that comes second; a face alone by the
				// corner that brings in the most, or its longest side)
				int[] anPlace = new int[N];
				for( int i = 0; i < N; i++ ) anPlace[anWalk[i]] = i;
				// (first by the side to the face before: a tool that makes its faces one off the other starts each at the same corner from it.  A run of
				// faces so joined goes by one rule; the rule may change once, where a run begins)
				int[] anShared = new int[N];		// (by place: where in the face the side to the face before begins; -1: none)
				List<int> Runs = new List<int>();
				for( int i = 0; i < N; i++ ) {
					anShared[i] = -1;
					if( i > 0 ) for( int k = 0; k < 3; k++ ) { int a = F[anWalk[i]].P[k], b = F[anWalk[i]].P[(k + 1) % 3]; int[] q = F[anWalk[i - 1]].P; for( int j = 0; j < 3; j++ ) if( q[j] == b && q[(j + 1) % 3] == a ) anShared[i] = k; }
					if( anShared[i] < 0 ) Runs.Add( i );
				}
				int nAll = 9 + (Runs.Count <= MaxRuns ? (Runs.Count - 1) * 18 : 0);
				for( int nRule = nPhase == 0 ? 0 : 9; nRule < (nPhase == 0 ? bAllFixed ? 1 : 9 : nPhase == 1 ? nAll : 0); nRule++ ) {
					int nS = nRule < 9 ? nRule / 3 : ((nRule - 9) % 18) / 6, nLead = nRule % 3, nFrom = nRule < 9 ? N : Runs[1 + (nRule - 9) / 18], nS2 = nRule < 9 ? nS : (nS + 1 + ((nRule - 9) % 6) / 3) % 3;
					List<int[]> O = new List<int[]>( N );
					HashSet<int> In = new HashSet<int>( anV.Where( v => v < nLo ) );
					for( int i = 0; i < N; i++ ) {
						int f = anWalk[i], nFixed = Fixed( f ), r = -1;
						int[] t = F[f].V;
						if( nFixed >= 0 ) r = Array.IndexOf( t, nFixed );
						// (the side to begin at corner s: the face turned back by s from where it begins)
						if( r < 0 ) { int n0 = anShared[i] >= 0 ? anShared[i] - (i < nFrom ? nS : nS2) + 3 : anLong[f] + nLead; for( int k = 0; k < 3; k++ ) { r = (n0 + k) % 3; if( _InTurn( t, r, In ) ) break; } }
						foreach( int v in t ) In.Add( v );
						O.Add( new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] } );
					}
					if( Known.Add( string.Join( " ", O.Select( t => t[0] + "," + t[1] ) ) ) ) { if( ++nGiven > nMost ) yield break; yield return O; }
				}
				for( int nTurn = 0; nTurn < (nPhase == 2 ? 27 : 0); nTurn++ ) {
					List<int[]> O = new List<int[]>( N );
					HashSet<int> In = new HashSet<int>( anV.Where( v => v < nLo ) );
					foreach( int f in anWalk ) {
						int nBase = anLong[f], nFixed = Fixed( f ), r = -1;
						int nAdd = F[f].Mate < 0 ? nTurn / 9 : anPlace[f] < anPlace[F[f].Mate] ? nTurn % 3 : nTurn / 3 % 3;
						if( nFixed >= 0 ) r = Array.IndexOf( F[f].V, nFixed );
						if( r < 0 ) {
							for( int k = 0; k < 3; k++ ) { r = (nBase + nAdd + k) % 3; if( _InTurn( F[f].V, r, In ) ) break; }
						}
						int[] t = F[f].V;
						foreach( int v in t ) In.Add( v );
						O.Add( new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] } );
					}
					if( Known.Add( string.Join( " ", O.Select( t => t[0] + "," + t[1] ) ) ) ) { if( ++nGiven > nMost ) yield break; yield return O; }
				}
			}
		}
		// (the corners from r on: do those not in yet come in the order of their numbers?)
		static bool _InTurn( int[] t, int r, HashSet<int> In ) {
			int nLast = -1;
			for( int k = 0; k < 3; k++ ) { int v = t[(r + k) % 3]; if( In.Contains( v ) ) continue; if( v < nLast ) return false; nLast = v; }
			return true;
		}
		// The faces in the order their vertices come in.  nLate 1: a face that brings in nothing waits for the end of its part of the walk, not placed
		// beside its neighbour; 2: so do the quads' other halves, all of them put back from the last to the first where the next face that brings something does not
		// touch the last one (grdggltch00's art, 1141: the first halves of five quads on, then their second halves back); nBring: of the faces that bring the next vertex
		// the one beside the last face and then the fewest (0) or the most (3), the one whose quad is beside it and then the most (4: a quad's faces are
		// (a, b, c), (c, d, a), and the corner it begins at is one of its new ones), the one bringing the fewest (1) or the most (2); bAfter: one whose quad's other half can come next
		// before all that...
		static int[] _Walk( Face[] F, int[] anV, int nLo, int nLate, int nBring, bool bAfter ) {
			int N = F.Length;
			HashSet<int> In = new HashSet<int>( anV.Where( v => v < nLo ) );
			int nNext = anV.Count( v => v < nLo );
			Dictionary<int, List<int>> Of = new Dictionary<int, List<int>>();
			for( int f = 0; f < N; f++ ) foreach( int v in F[f].V.Distinct() ) { List<int> L; if( !Of.TryGetValue( v, out L ) ) Of[v] = L = new List<int>(); L.Add( f ); }
			bool[] abDone = new bool[N];
			List<int> Walk = new List<int>( N );
			Func<int, int> New = f => F[f].V.Distinct().Count( v => !In.Contains( v ) );
			Action<int> Put = f => { abDone[f] = true; Walk.Add( f ); foreach( int v in F[f].V ) if( In.Add( v ) ) { } while( nNext < anV.Length && In.Contains( anV[nNext] ) ) nNext++; };
			// (the vertices it brings must be the next ones)
			Func<int, bool> Ready = f => F[f].Before == null || abDone[F[f].Before[0]];
			Func<int, bool> Fits = f => { if( !Ready( f ) ) return false; int[] an = F[f].V.Distinct().Where( v => !In.Contains( v ) ).OrderBy( v => v ).ToArray(); for( int k = 0; k < an.Length; k++ ) if( nNext + k >= anV.Length || anV[nNext + k] != an[k] ) return false; return true; };
			// (would the other half of the face's quad be able to come right after it?  The one side of a ring's start is a half of its last quad, whose
			// other half brings in the ring's last vertex: not that one)
			Func<int, bool> After = f => {
				int m = F[f].Mate;
				if( m < 0 || abDone[m] ) return true;
				int[] an = F[f].V.Concat( F[m].V ).Distinct().Where( v => !In.Contains( v ) ).OrderBy( v => v ).ToArray();
				for( int k = 0; k < an.Length; k++ ) if( nNext + k >= anV.Length || anV[nNext + k] != an[k] ) return false;
				return true;
			};
			while( Walk.Count < N ) {
				int nCur = Walk.Count > 0 ? Walk[Walk.Count - 1] : -1, nTake = -1;
				if( nLate == 2 && nCur >= 0 && nNext < anV.Length && !Of[anV[nNext]].Any( f => !abDone[f] && Fits( f ) && F[f].P.Any( q => F[nCur].P.Contains( q ) ) ) ) {
					for( int k = Walk.Count - 1; k >= Math.Max( 0, Walk.Count - 60 ) && nTake < 0; k-- ) foreach( int g in F[Walk[k]].Next ) if( !abDone[g] && New( g ) == 0 && Ready( g ) ) { nTake = g; break; }
				}
				if( nCur >= 0 && nTake < 0 && nLate < 2 ) {
					// (the quad's other half first, if it can come now)
					int m = F[nCur].Mate;
					if( m >= 0 && !abDone[m] && Fits( m ) ) nTake = m;
					// (a whole quad, or a face alone, all in already and beside the last face: a ring closed)
					// (but not where a face beside the last one brings in the next vertex: at a ring's start the face that will close it lies there too)
					if( nTake < 0 && nLate == 0 && !F[nCur].Next.Any( g => !abDone[g] && New( g ) > 0 && Fits( g ) ) ) foreach( int g in F[nCur].Next ) {
						if( abDone[g] || New( g ) > 0 || !Ready( g ) ) continue;
						if( F[g].Mate >= 0 && !abDone[F[g].Mate] && New( F[g].Mate ) > 0 ) continue;
						nTake = g; break;
					}
				}
				// (a face all in already that the next one in its packet waits for)
				if( nTake < 0 && nNext < anV.Length && !Of[anV[nNext]].Any( f => !abDone[f] && Fits( f ) ) ) {
					foreach( int f in Of[anV[nNext]] ) {
						int b = f;
						while( b >= 0 && !abDone[b] && !Ready( b ) ) b = F[b].Before[0];
						if( b >= 0 && b != f && !abDone[b] && Fits( b ) && (nTake < 0 || F[b].V.Max() < F[nTake].V.Max()) ) nTake = b;
					}
				}
				if( nTake < 0 && nNext < anV.Length ) {
					int[] an = Of[anV[nNext]].Where( f => !abDone[f] && Fits( f ) ).ToArray();
					if( an.Length > 0 ) nTake = an.OrderBy( f => !bAfter || After( f ) ? 0 : 1 ).ThenBy( f => nBring == 4 && nCur >= 0 ? (F[nCur].Next.Contains( f ) || (F[f].Mate >= 0 && !abDone[F[f].Mate] && F[nCur].Next.Contains( F[f].Mate )) ? 0 : 1) : 0 ).ThenBy( f => nBring == 1 ? New( f ) : nBring == 2 || nBring == 4 ? -New( f ) : 0 ).ThenBy( f => nCur >= 0 && F[nCur].Next.Contains( f ) ? 0 : 1 ).ThenBy( f => nBring == 3 ? -New( f ) : New( f ) ).ThenBy( f => F[f].V.Sum() ).ThenBy( f => f ).First();
				}
				if( nTake < 0 ) {
					// (nothing brings the next one, or all are in: the faces left, beside the last one first, then beside the latest placed)
					if( nNext < anV.Length ) return null;
					for( int k = Walk.Count - 1; k >= 0 && nTake < 0; k-- ) foreach( int g in F[Walk[k]].Next ) if( !abDone[g] && Ready( g ) && (nTake < 0 || F[g].V.Max() < F[nTake].V.Max() || (F[g].V.Max() == F[nTake].V.Max() && F[g].V.Sum() < F[nTake].V.Sum())) ) nTake = g;
					if( nTake < 0 ) nTake = Enumerable.Range( 0, N ).First( f => !abDone[f] && Ready( f ) );
				}
				Put( nTake );
			}
			return Walk.ToArray();
		}
	}

	static partial class Decompile {
		public static int UseOrdersFound;
		static bool s_bNatural;
		// Every list of the segments and materials that hang together with one that is off (a material's lists lie in many segments, a segment has lists of
		// many materials) put in its first natural order at once: one of them alone in it takes the others' sums away.  Kept where less is off...
		static bool _NaturalAll( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, HashSet<int> SegOff ) {
			Func<List<string>> Off = () => Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => "s" + x.Seg ).Concat( Enumerable.Range( 0, Mesh.Materials.Count ).Where( m => _MtlOff( Mesh, Mesh.Materials[m] ) ).Select( m => "m" + m ) ).ToList();
			List<string> Was = Off();
			if( Was.Count == 0 ) return false;
			HashSet<int> S = new HashSet<int>( Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => x.Seg ) ), M = new HashSet<int>( Enumerable.Range( 0, Mesh.Materials.Count ).Where( m => _MtlOff( Mesh, Mesh.Materials[m] ) ) );
			while( true ) {
				int n = S.Count + M.Count;
				for( int m = 0; m < Mesh.Materials.Count; m++ ) if( Mesh.Materials[m].Clusters.Any( c => S.Contains( c.Seg ) ) ) M.Add( m );
				foreach( int m in M ) foreach( XbCluster c in Mesh.Materials[m].Clusters ) S.Add( c.Seg );
				if( S.Count + M.Count == n ) break;
			}
			Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
			uint[][] aIdx = Ctxs.Select( x => x.Ape.Indices.ToArray() ).ToArray();
			Vec3[][] Pos0 = Ctxs.Select( x => x.Ape.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
			int nLists = 0, nPut = 0;
			foreach( _SegCtx x in Ctxs.Where( q => S.Contains( q.Seg ) ) ) foreach( _Redo r in x.Redos ) {
				_CList L = _MakeCList( Mesh, x, r );
				if( L == null || L.N < 12 ) continue;
				nLists++;
				_NaturalOrders( Mesh, L, new[] { false, false }, 1, 0, false );
				if( L.Found.Count > 0 && _WriteCombo( Mesh, L, L.Found[0] ) ) nPut++;
			}
			List<string> Sums = Off();
			if( Mesh.Bones.Count > 0 ) SphereFit.Fit( Mesh, _FitSegs );
			List<string> Now = Off();
			_ComboNote( "{0}: {1} of {2} lists put in their natural order: off {3} -> {4} -> {5} with positions: {6}", Mesh.Name, nPut, nLists, string.Join( " ", Was ), string.Join( " ", Sums ), string.Join( " ", Now ), Now.Count < Was.Count ? "kept" : "not kept" );
			if( Now.Count < Was.Count ) return true;
			// (as many off, but others: those lists that have no legal natural order are what is left, and may be moved for the rest)
			if( Now.Count <= Was.Count + 1 && nPut * 2 > nLists ) {
				foreach( XbMaterial m in Mesh.Materials ) if( _MtlOff( Mesh, m ) ) {
					if( m.Clusters.Count > 1 ) { if( !_ComboMaterial( Mesh, f, Ctxs, m, 0 ) && !(ComboTol > 0 && Mesh.Bones.Count > 0 && _ComboMaterial( Mesh, f, Ctxs, m, ComboTol )) ) _ClimbMaterial( Mesh, f, Ctxs, m ); }
				}
				_ComboSegments( Mesh, f, Ctxs, new HashSet<int>( Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => x.Seg ) ), null );
				Now = Off();
				_ComboNote( "{0}: from the natural orders on: off {1}", Mesh.Name, Now.Count == 0 ? "nothing" : string.Join( " ", Now ) );
				if( Now.Count < Was.Count ) return true;
			}
			for( int i = 0; i < Ctxs.Count; i++ ) {
				for( int k = 0; k < aIdx[i].Length; k++ ) Ctxs[i].Ape.Indices[k] = aIdx[i][k];
				for( int k = 0; k < Pos0[i].Length; k++ ) Ctxs[i].Ape.Verts[k].Pos = Pos0[i][k];
			}
			_FinalOrder = WasFinal;
			return false;
		}
		// (for ComboOrder: a list's orders by its vertices' numbers, all that are legal and hold the sums asked)
		static string _NaturalOrders( XbMesh Mesh, _CList L, bool[] abHold, int nWant, int nRun, bool bDistinct ) {
			List<int[]> T = L.O0;
			_CollFaces Coll = _CollOf( Mesh, L.C );
			int nAsked = 0, nLegal = 0, nBefore = L.Found.Count;
			Dictionary<ulong, List<int>> Of = new Dictionary<ulong, List<int>>();
			for( int t = 0; t < T.Count; t++ ) { ulong k = _RotKeyN( T[t][0], T[t][1], T[t][2] ); List<int> q; if( !Of.TryGetValue( k, out q ) ) Of[k] = q = new List<int>(); q.Add( t ); }
			HashSet<ulong> Keys = new HashSet<ulong>();
			float[] afT = new float[3];
			_WithList( Mesh, L, () => {
				foreach( List<int[]> O in UseOrder.Orders( T, v => _VPos( Mesh, L.C.VB, v ), StripOrder.LastLo, f => { _CollFace q; return Coll.ByFace.TryGetValue( _RotKeyN( T[f][0], T[f][1], T[f][2] ), out q ) && q.T.Length == 1 ? q.T[0] : null; } ) ) {
					nAsked++;
					if( !StripOrder.FirstUseOk( O ) || !StripOrder.Whole( O ) || !StripOrder.Perfect( O ) || !_SegCollOrderOk( Mesh, L.C, O ) ) continue;
					nLegal++;
					Dictionary<ulong, int> Next = new Dictionary<ulong, int>();
					int[] an = new int[O.Count];
					for( int i = 0; i < O.Count; i++ ) { ulong k = _RotKeyN( O[i][0], O[i][1], O[i][2] ); int n; Next.TryGetValue( k, out n ); Next[k] = n + 1; int t = Of[k][n]; an[i] = t * 3 + Array.IndexOf( T[t], O[i][0] ); }
					bool bSeg = _SumIs( L, 0, an, afT );
					if( L.Near != null && !bSeg && (!abHold[1] || _SumIs( L, 1, an, new float[3] )) && Keys.Add( _SumKey( afT[0], afT[1], afT[2] ) ) ) {
						long nOff = 0;
						for( int j = 0; j < 3; j++ ) nOff += Math.Abs( _FStepsL( (float)(afT[j] * L.Mul[0]), L.Want[0][j] ) );
						L.Near.Add( new KeyValuePair<long, int[]>( nOff, an ) );
					}
					if( abHold[0] && !bSeg || abHold[1] && !_SumIs( L, 1, an, afT ) ) continue;
					if( bDistinct ) {
						afT[0] = L.Start[nRun][0]; afT[1] = L.Start[nRun][1]; afT[2] = L.Start[nRun][2];
						_AddOrder( afT, L.Pos[nRun], an );
						if( !Keys.Add( _SumKey( afT[0], afT[1], afT[2] ) ^ 0x5555 ) ) continue;
					}
					L.Found.Add( an );
					if( L.Found.Count - nBefore >= nWant ) break;
				}
			} );
			return string.Format( "by the vertices' numbers: {0} orders asked, {1} legal, {2} kept", nAsked, nLegal, L.Found.Count - nBefore );
		}
		// The list's order by UseOrder, where the stripper, the first uses and the collision data (and, bSum, the material's average) all have it...
		static List<int[]> _UseOrder( XbMesh Mesh, XbCluster C, List<int[]> ListFaces, List<int[]> StripFaces, Func<Func<int[], int[]>> MakeChain, Func<List<int[]>, bool> Sum, out string sNote ) {
			List<int[]> T = ListFaces.Concat( StripFaces ).ToList(), Second = null;
			_CollFaces Coll = _CollOf( Mesh, C );
			int nAsked = 0, nWhole = 0, nLo = StripOrder.LoOverride;
			foreach( List<int[]> O in UseOrder.Orders( T, v => _VPos( Mesh, C.VB, v ), nLo, f => { _CollFace q; return Coll.ByFace.TryGetValue( _RotKeyN( T[f][0], T[f][1], T[f][2] ), out q ) && q.T.Length == 1 ? q.T[0] : null; } ) ) {
				nAsked++;
				StripOrder.OpenOnly = true;
				if( nAsked == 1 ) StripOrder.Solve( ListFaces, StripFaces, 100, 1, O, MakeChain, Sum );
				StripOrder.OpenOnly = false;
				if( !StripOrder.FirstUseOk( O ) || !StripOrder.Whole( O ) ) continue;
				nWhole++;
				if( !StripOrder.Perfect( O ) || !StripOrder.IndicesRight( O ) || !_SegCollOrderOk( Mesh, C, O ) ) continue;
				if( Sum == null || Sum( O ) ) { sNote = string.Format( "order {0} right{1}", nAsked, Sum == null ? "" : ", with its sum" ); return O; }
				if( Second == null ) Second = O;
			}
			sNote = string.Format( "{0} orders, {1} with the strips and first uses{2}", nAsked, nWhole, Second != null ? "; right but for the sum" : "" );
			return Second;
		}
	}
}
