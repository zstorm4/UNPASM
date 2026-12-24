//////////////////////////////////////////////////////////////////////////////////////
// FirstUseClimb.cs - an unsolved display list's order climbed from its first uses.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm numbers a list's vertices as the faces bring them in, so the faces that bring one
// in stand in index order; the collision packets keep the art's order too, and the list
// faces' corners are the art's as they stand.  In a list of many small parts next to
// nothing is left open: gowr_holog's 2,548 faces lie to 2,450 in one order, and that order
// alone gives 2,533 of the 2,547 neighbours of the compiled list.  The rest is climbed: a
// face or a run of faces to another place, first uses and packets held, by how many of the
// compiled list's neighbours come out of the stripper as neighbours, uphill by temperature.
// An order is given back only where the strips and the list come out index for index.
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

	static class FirstUseClimb {
		public static double Heat = 0.5;		// (neighbours)
		public static bool RepeatBlock = true;	// (--norepeatblock)
		public static int Start, Best, Full, Asked;	// (of the last run)
		public static string Note = "";
		public static List<int[]> BestOrder;		// (the best met, also of a list left)

		public static List<int[]> Solve( XbMesh m, XbCluster c, int nTries, int nSeed, long nWork ) {
			Note = ""; Start = Best = Full = Asked = 0; BestOrder = null;
			int[][] F = m.Triangles( c ).Select( f => (int[])f.Clone() ).ToArray();
			int N = F.Length, nList = c.ListTriCount;
			if( N < 12 || F.Any( f => f[0] == f[1] || f[1] == f[2] || f[0] == f[2] ) ) { Note = "a face with a corner twice"; return null; }
			ushort[] anIB = m.IBs[c.IB];
			List<int[]> T = c.Strips.Select( st => Enumerable.Range( st.Start, st.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList();
			int nMaxV = F.Max( f => f.Max() );
			// (vertices the lists that end lower brought in)
			bool[] abOld = new bool[nMaxV + 1];
			foreach( XbCluster c2 in m.Materials.SelectMany( q => q.Clusters ) ) {
				if( c2 == c || c2.VB != c.VB ) continue;
				List<int[]> T2 = m.Triangles( c2 );
				if( T2.Count > 0 && T2.Max( f => f.Max() ) < nMaxV ) foreach( int[] f in T2 ) foreach( int v in f ) abOld[v] = true;
			}
			// (each face's collision triangle)
			Dictionary<string, List<XbCollTri>> ByFace = Decompile._CollByFace( m, c.VB );
			Dictionary<string, int> Met = new Dictionary<string, int>();
			Dictionary<long, int> RunNo = new Dictionary<long, int>();
			int[] anRun = new int[N], anPlace = new int[N];
			for( int t = 0; t < N; t++ ) {
				string sKey = Decompile._RotKey( F[t][0], F[t][1], F[t][2] );
				List<XbCollTri> L;
				anRun[t] = -1;
				if( !ByFace.TryGetValue( sKey, out L ) ) continue;
				L = L.Where( q => q.Seg == c.Seg ).ToList();
				int n;
				Met.TryGetValue( sKey, out n ); Met[sKey] = n + 1;
				if( n >= L.Count ) continue;
				long nKey = ((long)L[n].Tree << 32) | ((long)L[n].Node << 8) | (long)L[n].Packet;
				if( !RunNo.TryGetValue( nKey, out anRun[t] ) ) RunNo[nKey] = anRun[t] = RunNo.Count;
				anPlace[t] = L[n].Order;
				int k = Array.IndexOf( F[t], L[n].Idx[0] );
				if( k > 0 ) F[t] = new[] { F[t][k], F[t][(k + 1) % 3], F[t][(k + 2) % 3] };
			}
			// (a strip's face out of collision: its first corner is not known; the others' are)
			bool[] abTurn = Enumerable.Range( 0, N ).Select( t => t >= nList && anRun[t] < 0 ).ToArray();
			bool bTurns = abTurn.Any( b => b );
			Func<int[], ulong> Key = f => ((ulong)(uint)f[0] << 42) | ((ulong)(uint)f[1] << 21) | (ulong)(uint)f[2];
			ulong[] K = F.Select( Key ).ToArray();
			Note = "";

			// The first uses' own order of the faces asked for: a face that brings nothing in as early as its packet and vertices let it, else the one that
			// brings most.  Null where no face can follow...
			Func<bool[], int[]> FirstOrder = abUse => {
				List<int> O = new List<int>( N );
				int nUse = abUse.Count( b => b );
				bool[] abIn = new bool[N], abHave = (bool[])abOld.Clone();
				Dictionary<int, Queue<int>> Runs = Enumerable.Range( 0, N ).Where( t => abUse[t] && anRun[t] >= 0 ).GroupBy( t => anRun[t] ).ToDictionary( g => g.Key, g => new Queue<int>( g.OrderBy( t => anPlace[t] ) ) );
				int[] anNew = F.SelectMany( f => f ).Distinct().Where( v => !abOld[v] ).OrderBy( v => v ).ToArray();
				int nAt = 0;
				while( O.Count < nUse ) {
					int nPick = -1, nMost = -1, nRot = 0;
					for( int t = 0; t < N && nMost < 9; t++ ) {
						if( !abUse[t] || abIn[t] || (anRun[t] >= 0 && Runs[anRun[t]].Peek() != t) ) continue;
						for( int r = 0; r < (abTurn[t] ? 3 : 1); r++ ) {
							int nB = 0;
							bool bOK = true;
							for( int k = 0; k < 3; k++ ) { int v = F[t][(r + k) % 3]; if( abHave[v] ) continue; if( nAt + nB >= anNew.Length || anNew[nAt + nB] != v ) { bOK = false; break; } nB++; }
							if( bOK && (nB == 0 ? 9 : nB) > nMost ) { nMost = nB == 0 ? 9 : nB; nPick = t; nRot = r; }
						}
					}
					if( nPick < 0 ) { Note = "no face can follow after " + O.Count; return null; }
					abIn[nPick] = true; O.Add( nPick * 3 + nRot );
					if( anRun[nPick] >= 0 ) Runs[anRun[nPick]].Dequeue();
					foreach( int v in F[nPick] ) if( !abHave[v] ) { abHave[v] = true; nAt++; }
				}
				return O.ToArray();
			};
			int[] an = FirstOrder( Enumerable.Repeat( true, N ).ToArray() );
			if( an == null ) return null;
			int[] anMet = new int[nMaxV + 1], anLast = new int[RunNo.Count], anLastAt = new int[RunNo.Count];
			int nStamp = 0;
			Func<int[], bool> Legal = O => {
				nStamp++;
				int nNext = -1;
				for( int i = 0; i < N; i++ ) {
					int t = O[i] / 3, r = O[i] % 3;
					for( int k = 0; k < 3; k++ ) { int v = F[t][(r + k) % 3]; if( abOld[v] || anMet[v] == nStamp ) continue; anMet[v] = nStamp; if( v < nNext ) return false; nNext = v; }
					int q = anRun[t];
					if( q < 0 ) continue;
					if( anLastAt[q] == nStamp && anLast[q] > anPlace[t] ) return false;
					anLastAt[q] = nStamp; anLast[q] = anPlace[t];
				}
				return true;
			};
			int[][] aTurned = Enumerable.Range( 0, N * 3 ).Select( n => new[] { F[n / 3][n % 3], F[n / 3][(n % 3 + 1) % 3], F[n / 3][(n % 3 + 2) % 3] } ).ToArray();
			ListRun R = ListRun.Open( F, nList, T );
			HashSet<Tuple<ulong, ulong>> Want = new HashSet<Tuple<ulong, ulong>>();
			for( int i = 0; i + 1 < nList; i++ ) Want.Add( Tuple.Create( K[i], K[i + 1] ) );
			HashSet<ulong> WantS = new HashSet<ulong>( T.SelectMany( s => Enumerable.Range( 0, s.Length - 2 ).Select( i => Key( new[] { s[i], s[i + 1], s[i + 2] } ) ) ) );
			Full = Math.Max( 0, nList - 1 ) + T.Sum( s => s.Length - 2 );
			int[] anKey = new int[3];
			bool bWhole = false;
			Func<int[], int> Score = O => {
				List<int[]> P = new List<int[]>( N );
				for( int i = 0; i < N; i++ ) P.Add( aTurned[O[i]] );
				bWhole = false;
				if( !R.Do( P, false ) ) return -1;
				List<int> L = R.Sim.OutList;
				List<int[]> S = R.Sim.OutStrips;
				int n = 0;
				bool bAll = L.Count == nList && S.Count == T.Count;
				for( int i = 0; i < L.Count; i++ ) {
					ulong k = Key( P[L[i]] );
					if( bAll && k != K[i] ) bAll = false;
					if( i + 1 < L.Count && Want.Contains( Tuple.Create( k, Key( P[L[i + 1]] ) ) ) ) n++;
				}
				for( int q = 0; q < S.Count; q++ ) {
					int[] s = S[q];
					if( bAll && !s.SequenceEqual( T[q] ) ) bAll = false;
					for( int i = 0; i + 2 < s.Length; i++ ) { anKey[0] = s[i]; anKey[1] = s[i + 1]; anKey[2] = s[i + 2]; if( WantS.Contains( Key( anKey ) ) ) n++; }
				}
				bWhole = bAll;
				return n;
			};
			if( !Legal( an ) ) { Note = "the first uses' order is not legal"; return null; }
			int nNow = Score( an );
			Start = Best = nNow;
			if( nNow < 0 ) { Note = "not run"; return null; }
			BestOrder = an.Select( n => (int[])aTurned[n].Clone() ).ToList();
			if( bWhole ) return BestOrder;
			// Faces twice: the art may have the second copies as one block, a part pasted in after its first (gowj_cage_2: 80 faces, in every packet after all
			// the first copies and before vertex 466 and up; scattered as early as they may go they put every reset point a few faces on).  The block
			// in the first copies' order, two that share an edge, or that their packet has so, the other way round; tried at every place it may stand...
			Dictionary<ulong, int> FirstOf = new Dictionary<ulong, int>();
			int[] anFirst = Enumerable.Repeat( -1, N ).ToArray();		// (a second copy's first)
			for( int t = 0; t < N; t++ ) { int[] f = ListRun.Turned( F[t][0], F[t][1], F[t][2] ); ulong n = Key( f ); int nF; if( FirstOf.TryGetValue( n, out nF ) ) anFirst[t] = nF; else FirstOf[n] = t; }
			int[] anA = RepeatBlock && anFirst.Any( t => t >= 0 ) ? FirstOrder( anFirst.Select( t => t < 0 ).ToArray() ) : null;
			if( anA != null ) {
				Dictionary<int, int> PlaceA = new Dictionary<int, int>();
				for( int i = 0; i < anA.Length; i++ ) PlaceA[anA[i] / 3] = i;
				int[] anB = Enumerable.Range( 0, N ).Where( t => anFirst[t] >= 0 ).OrderBy( t => PlaceA[anFirst[t]] ).ThenBy( t => t ).ToArray();
				for( int i = 0; i + 1 < anB.Length; i++ ) {
					int p = anB[i], q = anB[i + 1];
					if( F[p].Count( v => F[q].Contains( v ) ) != 2 && !(anRun[p] >= 0 && anRun[p] == anRun[q] && anPlace[p] > anPlace[q]) ) continue;
					anB[i] = q; anB[i + 1] = p; i++;
				}
				int[] anO = new int[N];
				for( int nAt = 0; nAt <= anA.Length; nAt++ ) {
					Array.Copy( anA, anO, nAt );
					for( int i = 0; i < anB.Length; i++ ) anO[nAt + i] = anB[i] * 3;
					Array.Copy( anA, nAt, anO, nAt + anB.Length, anA.Length - nAt );
					if( !Legal( anO ) ) continue;
					Asked++;
					int nGot = Score( anO );
					if( nGot > Best ) { Best = nGot; BestOrder = anO.Select( n => (int[])aTurned[n].Clone() ).ToList(); }
					if( bWhole ) { Note = "its " + anB.Length + " repeats as a block at " + nAt; return BestOrder = anO.Select( n => (int[])aTurned[n].Clone() ).ToList(); }
				}
			}
			Random Rnd = new Random( nSeed );
			int[] anT = new int[N];
			long nWork0 = R.Sim.Work;
			for( int t = 0; t < nTries && R.Sim.Work - nWork0 < nWork; t++ ) {
				double fT = Heat * (1 - (double)t / nTries) + 0.1;
				bool bOK = false;
				for( int j = 0; j < 2000 && !bOK; j++ ) {
					int a = Rnd.Next( N );
					Array.Copy( an, anT, N );
					if( bTurns && Rnd.Next( 8 ) == 0 ) {
						if( !abTurn[an[a] / 3] ) continue;
						anT[a] = an[a] / 3 * 3 + (an[a] + 1 + Rnd.Next( 2 )) % 3;
					} else {
						int nR = Rnd.Next( 3 ) == 0 ? N : Rnd.Next( 2 ) == 0 ? 30 : 4, nLen = Rnd.Next( 3 ) == 0 ? 1 + Rnd.Next( 8 ) : 1;
						if( a + nLen > N ) continue;
						int b = Math.Max( 0, Math.Min( N - nLen, a + Rnd.Next( 2 * nR + 1 ) - nR ) );
						if( a == b ) continue;
						if( b > a ) Array.Copy( an, a + nLen, anT, a, b - a ); else Array.Copy( an, b, anT, b + nLen, a - b );
						Array.Copy( an, a, anT, b, nLen );
					}
					bOK = Legal( anT );
				}
				if( !bOK ) { Note = "no legal change"; break; }
				Asked++;
				int nGot = Score( anT );
				if( nGot > Best || bWhole ) { Best = nGot; BestOrder = anT.Select( n => (int[])aTurned[n].Clone() ).ToList(); }
				if( bWhole ) return BestOrder;
				if( nGot < nNow && Rnd.NextDouble() >= FixedMath.Exp( (nGot - nNow) / fT ) ) continue;
				int[] z = an; an = anT; anT = z;
				nNow = nGot;
			}
			return null;
		}
	}
}
