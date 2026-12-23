// A6Lab.cs - mesh agent 6's experiments: a list's order climbed from its first uses (lmtools a6 climb ...)...
//
// Modification History:
// 12/23/26 unpasm      Created.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class A6Lab {
		static int Mt2( XbMesh M, XbCluster c ) { for( int i = 0; i < M.Materials.Count; i++ ) if( M.Materials[i].Clusters.Contains( c ) ) return i; return -1; }
		static bool s_bSay = Environment.GetEnvironmentVariable( "UNPASM_SAY" ) != null;
		// The order the first uses give (each face that brings a vertex in, in index order; a face that brings none as early as its
		// packet and its vertices let it), then climbed: one face to another place, taken by how many neighbours of the compiled list come out
		// of the stripper as neighbours.  a6 climb <raw .ape> <list start> <tries> [<seed> [<order file in> [<order file out>]]]
		public static int Run( string[] asArgs ) {
			// (every list of 12 faces and more of the meshes named: a6 lists <tries> <raw .ape>...)
			if( asArgs.Length > 3 && asArgs[1] == "lists" ) {
				foreach( string sArg in asArgs.Skip( 3 ) ) {
					// (<file>@<list start>[,...]: those alone)
					string sFile = sArg.Split( '@' )[0];
					HashSet<int> Only = sArg.Contains( "@" ) ? new HashSet<int>( sArg.Split( '@' )[1].Split( ',' ).Select( int.Parse ) ) : null;
					XbMesh M = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue );
					foreach( XbCluster c1 in M.Materials.SelectMany( q => q.Clusters ).OrderBy( q => q.ListStart ) ) {
						if( M.Triangles( c1 ).Count < 12 || (Only != null && !Only.Contains( c1.ListStart )) ) continue;
						System.Diagnostics.Stopwatch W1 = System.Diagnostics.Stopwatch.StartNew();
						bool bDone = FirstUseClimb.Solve( M, c1, int.Parse( asArgs[2] ), 1, long.MaxValue ) != null;
						// (UNPASM_FUCOUT=<folder>: the best order of each, <mesh>_<list>_<faces>.ord, .solved.ord where it is whole)
						string sOutDir = Environment.GetEnvironmentVariable( "UNPASM_FUCOUT" );
						if( sOutDir != null && FirstUseClimb.BestOrder != null ) File.WriteAllText( Path.Combine( sOutDir, Path.GetFileNameWithoutExtension( sFile ) + "_" + c1.ListStart + "_" + M.Triangles( c1 ).Count + (bDone ? ".solved" : "") + ".ord" ), string.Join( " ", FirstUseClimb.BestOrder.Select( f => string.Join( ",", f ) ) ) );
						Console.WriteLine( "{0}\t{1}\t{2}\t{3}\tstart {4}\tbest {5}\tof {6}\tasked {7}\t{8} ms\t{9}\t{10}", Path.GetFileNameWithoutExtension( sFile ), c1.ListStart, M.Triangles( c1 ).Count, c1.Strips.Count, FirstUseClimb.Start, FirstUseClimb.Best, FirstUseClimb.Full, FirstUseClimb.Asked, W1.ElapsedMilliseconds, bDone ? "SOLVED" : "left", FirstUseClimb.Note );
					}
				}
				return 0;
			}
			// (are a VB's vertices numbered by its lists in the order they stand in the index buffer?  a6 ibvb <raw .ape>...: of the pairs of lists
			// one of which ends lower and holds every vertex up to its end, how many have the lower one first in the index buffer)
			if( asArgs.Length > 2 && asArgs[1] == "ibvb" ) {
				int nFirst = 0, nAfter = 0, nLists = 0, nVBs = 0, nKeyAfter = 0; int[] anBad = new int[5], anVB = new int[5];
				foreach( string sFile in asArgs.Skip( 2 ).SelectMany( a => Directory.Exists( a ) ? Directory.GetFiles( a, "*.ape" ) : new[] { a } ) ) {
					XbMesh M = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue );
					List<XbCluster> C = M.Materials.SelectMany( q => q.Clusters ).Where( q => M.Triangles( q ).Count > 0 ).ToList();
					foreach( var g in C.GroupBy( q => q.VB ) ) {
						// (the lists in one order or another: the vertices each brings in must all go on from those before it)
						Dictionary<XbCluster, int> Mt = new Dictionary<XbCluster, int>();
						for( int m1 = 0; m1 < M.Materials.Count; m1++ ) foreach( XbCluster k in M.Materials[m1].Clusters ) Mt[k] = m1;
						for( int nKey = 0; nKey < 5; nKey++ ) {
							int nTop = -1, nBad = 0; HashSet<int> Have = new HashSet<int>();
							IEnumerable<XbCluster> By = nKey == 0 ? g.OrderBy( q => q.IB ).ThenBy( q => q.ListStart ) : nKey == 1 ? g.OrderBy( q => Mt[q] ).ThenBy( q => q.Seg ) : nKey == 2 ? g.OrderBy( q => q.Seg ).ThenBy( q => Mt[q] ) : nKey == 3 ? g.OrderBy( q => q.Seg ).ThenBy( q => q.IB ).ThenBy( q => q.ListStart ) : g.OrderBy( q => q.Seg ).ThenBy( q => q.LOD ).ThenBy( q => Mt[q] );
							foreach( XbCluster k in By ) {
								List<int> New = M.Triangles( k ).SelectMany( f => f ).Distinct().Where( v => !Have.Contains( v ) ).ToList();
								if( New.Count > 0 && (New.Min() != nTop + 1 || New.Max() - New.Min() + 1 != New.Count) ) nBad++;
								foreach( int v in New ) { Have.Add( v ); nTop = Math.Max( nTop, v ); }
							}
							anBad[nKey] += nBad; if( nBad > 0 ) anVB[nKey]++;
						}
						nVBs++; nLists += g.Count();
						foreach( XbCluster k in g ) foreach( XbCluster c2 in g ) {
							if( k == c2 || k.IB != c2.IB ) continue;
							List<int[]> TK = M.Triangles( k ), T2 = M.Triangles( c2 );
							int n2 = T2.Max( f => f.Max() );
							if( n2 >= TK.Max( f => f.Max() ) || n2 < TK.Min( f => f.Min() ) || !Decompile._NumberedBelow( M, k, n2 ) ) continue;
							if( c2.ListStart < k.ListStart ) nFirst++; else nAfter++;
							// (the other's place by segment, LOD and material against this one's)
							int nCmp = c2.Seg != k.Seg ? c2.Seg - k.Seg : c2.LOD != k.LOD ? c2.LOD - k.LOD : Mt2( M, c2 ) - Mt2( M, k );
							if( nCmp > 0 ) { nKeyAfter++; if( s_bSay ) Console.WriteLine( "{0}: list {1} (seg {2}) shares vertices with list {3} (seg {4}), which ends lower and comes after it", Path.GetFileNameWithoutExtension( sFile ), k.ListStart, k.Seg, c2.ListStart, c2.Seg ); }
						}
					}
				}
				Console.WriteLine( "{0} lists in {1} VBs; lists that do not go on (VBs with one) by index buffer {2}, material segment {3}, segment material {4}, segment index buffer {5}, segment LOD material {6}; pairs {7} / {8}, by segment LOD material the lower one after {9}", nLists, nVBs, anBad[0] + " (" + anVB[0] + ")", anBad[1] + " (" + anVB[1] + ")", anBad[2] + " (" + anVB[2] + ")", anBad[3] + " (" + anVB[3] + ")", anBad[4] + " (" + anVB[4] + ")", nFirst, nAfter, nKeyAfter );
				return 0;
			}
			// (lists that have faces twice, and whether their repeats as one block are the whole order: a6 repeats <raw .ape>...)
			if( asArgs.Length > 2 && asArgs[1] == "repeats" ) {
				foreach( string sFile in asArgs.Skip( 2 ).SelectMany( a => Directory.Exists( a ) ? Directory.GetFiles( a, "*.ape" ) : new[] { a } ) ) {
					XbMesh M = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue );
					foreach( XbCluster c1 in M.Materials.SelectMany( q => q.Clusters ) ) {
						List<int[]> T1 = M.Triangles( c1 );
						int nTwice = T1.Count - T1.Select( f => { int[] g = ListRun.Turned( f[0], f[1], f[2] ); return g[0] + "," + g[1] + "," + g[2]; } ).Distinct().Count();
						if( nTwice == 0 || T1.Count < 12 ) continue;
						bool bDone = FirstUseClimb.Solve( M, c1, 0, 1, long.MaxValue ) != null;
						Console.WriteLine( "{0}\t{1}\t{2}\t{3} twice\t{4}\t{5}", Path.GetFileNameWithoutExtension( sFile ), c1.ListStart, T1.Count, nTwice, bDone ? "whole" : "-", FirstUseClimb.Note );
					}
				}
				return 0;
			}
			if( asArgs.Length < 5 || asArgs[1] != "climb" ) { Console.Error.WriteLine( "lmtools a6 climb <raw .ape> <list start> <tries> [<seed> [<in> [<out>]]]" ); return 1; }
			XbMesh m = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
			int nStart = int.Parse( asArgs[3] ), nTries = int.Parse( asArgs[4] ), nSeed = asArgs.Length > 5 ? int.Parse( asArgs[5] ) : 1;
			string sIn = asArgs.Length > 6 && asArgs[6] != "-" ? asArgs[6] : null, sOut = asArgs.Length > 7 ? asArgs[7] : null;
			XbCluster c = m.Materials.SelectMany( q => q.Clusters ).First( q => q.ListStart == nStart );
			int[][] F = m.Triangles( c ).Select( f => (int[])f.Clone() ).ToArray();
			int N = F.Length, nList = c.ListTriCount, nLo = F.Min( f => f.Min() );
			ushort[] anIB = m.IBs[c.IB];
			List<int[]> T = c.Strips.Select( st => Enumerable.Range( st.Start, st.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList();
			// (vertices the lists before it brought in: free)
			HashSet<int> Old = new HashSet<int>();
			foreach( XbCluster c2 in m.Materials.SelectMany( q => q.Clusters ) ) if( c2 != c && c2.VB == c.VB ) { int nTop = m.Triangles( c2 ).Max( f => f.Max() ); if( nTop < F.Max( f => f.Max() ) ) foreach( int[] f in m.Triangles( c2 ) ) foreach( int v in f ) Old.Add( v ); }
			// (each face's collision triangle; a list face's corners are the input's as they stand, a strip face's first corner the collision's)
			Dictionary<string, List<XbCollTri>> ByFace = Decompile._CollByFace( m, c.VB );
			Dictionary<string, int> Met = new Dictionary<string, int>();
			long[] anRun = new long[N]; int[] anPlace = new int[N];
			for( int t = 0; t < N; t++ ) {
				string sKey = Decompile._RotKey( F[t][0], F[t][1], F[t][2] );
				List<XbCollTri> L;
				anRun[t] = -1;
				if( !ByFace.TryGetValue( sKey, out L ) ) continue;
				L = L.Where( q => q.Seg == c.Seg ).ToList();
				int n;
				Met.TryGetValue( sKey, out n ); Met[sKey] = n + 1;
				if( n >= L.Count ) continue;
				anRun[t] = ((long)L[n].Tree << 32) | ((long)L[n].Node << 8) | (long)L[n].Packet; anPlace[t] = L[n].Order;
				int k = Array.IndexOf( F[t], L[n].Idx[0] );
				if( k > 0 ) { if( t < nList ) Console.WriteLine( "list face {0} turned against its collision", t ); F[t] = new[] { F[t][k], F[t][(k + 1) % 3], F[t][(k + 2) % 3] }; }
			}
			ulong[] K = F.Select( f => ((ulong)(uint)f[0] << 42) | ((ulong)(uint)f[1] << 21) | (ulong)(uint)f[2] ).ToArray();
			Func<int[], bool> Legal = O => {
				int nNext = 0;
				int[] V = _New;
				Array.Clear( V, 0, V.Length );
				Dictionary<long, int> Last = _Last;
				Last.Clear();
				foreach( int t in O ) {
					for( int k = 0; k < 3; k++ ) { int v = F[t][k]; if( V[v] != 0 || Old.Contains( v ) ) continue; V[v] = 1; if( v < nNext ) return false; nNext = v; }
					if( anRun[t] < 0 ) continue;
					int n;
					if( Last.TryGetValue( anRun[t], out n ) && n > anPlace[t] ) return false;
					Last[anRun[t]] = anPlace[t];
				}
				return true;
			};
			_New = new int[F.Max( f => f.Max() ) + 1];
			// the start...
			int[] an;
			if( sIn != null ) {
				Dictionary<ulong, Queue<int>> By = new Dictionary<ulong, Queue<int>>();
				for( int t = 0; t < N; t++ ) { if( !By.ContainsKey( K[t] ) ) By[K[t]] = new Queue<int>(); By[K[t]].Enqueue( t ); }
				an = File.ReadAllText( sIn ).Split( new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries ).Select( s => { int[] f = s.Split( ',' ).Select( int.Parse ).ToArray(); return By[((ulong)(uint)f[0] << 42) | ((ulong)(uint)f[1] << 21) | (ulong)(uint)f[2]].Dequeue(); } ).ToArray();
			} else {
				List<int> O = new List<int>();
				bool[] abIn = new bool[N];
				HashSet<int> Have = new HashSet<int>( Old );
				Dictionary<long, Queue<int>> Runs = Enumerable.Range( 0, N ).Where( t => anRun[t] >= 0 ).GroupBy( t => anRun[t] ).ToDictionary( g => g.Key, g => new Queue<int>( g.OrderBy( t => anPlace[t] ) ) );
				int[] anNew = F.SelectMany( f => f ).Distinct().Where( v => !Old.Contains( v ) ).OrderBy( v => v ).ToArray();
				int nAt = 0;
				while( O.Count < N ) {
					int nPick = -1, nMost = -1;
					for( int t = 0; t < N; t++ ) {
						if( abIn[t] || (anRun[t] >= 0 && Runs[anRun[t]].Peek() != t) ) continue;
						int nB = 0;
						bool bOK = true;
						foreach( int v in F[t] ) if( !Have.Contains( v ) ) { if( nAt + nB >= anNew.Length || anNew[nAt + nB] != v ) { bOK = false; break; } nB++; }
						// (a face that brings nothing first, then the one that brings most)
						if( bOK && (nB == 0 ? 9 : nB) > nMost ) { nMost = nB == 0 ? 9 : nB; nPick = t; }
					}
					if( nPick < 0 ) { Console.WriteLine( "no face can follow after {0} of {1}: next vertex {2}", O.Count, N, nAt < anNew.Length ? anNew[nAt] : -1 ); return 1; }
					abIn[nPick] = true; O.Add( nPick );
					if( anRun[nPick] >= 0 ) Runs[anRun[nPick]].Dequeue();
					foreach( int v in F[nPick] ) if( Have.Add( v ) ) nAt++;
				}
				an = O.ToArray();
			}
			Console.WriteLine( "{0} faces, {1} list, {2} strips; {3} with no collision; start legal {4}", N, nList, T.Count, anRun.Count( r => r < 0 ), Legal( an ) );
			ListRun R = ListRun.Open( F, nList, T );
			// (what a face's neighbours are in the compiled list; the strips' runs of three as drawn)
			HashSet<string> Want = new HashSet<string>();
			for( int i = 0; i + 1 < nList; i++ ) Want.Add( K[i] + ">" + K[i + 1] );
			HashSet<string> WantS = new HashSet<string>( T.SelectMany( s => Enumerable.Range( 0, s.Length - 2 ).Select( i => s[i] + "," + s[i + 1] + "," + s[i + 2] ) ) );
			int nFull = nList - 1 + T.Sum( s => s.Length - 2 );
			int nPrefix = 0;
			Func<int[], int> Score = O => {
				List<int[]> P = O.Select( t => F[t] ).ToList();
				if( !R.Do( P, false ) ) return -1;
				List<int> L = R.Sim.OutList;
				int n = 0;
				nPrefix = 0;
				while( nPrefix < L.Count && nPrefix < nList && K[O[L[nPrefix]]] == K[nPrefix] ) nPrefix++;
				for( int i = 0; i + 1 < L.Count; i++ ) if( Want.Contains( K[O[L[i]]] + ">" + K[O[L[i + 1]]] ) ) n++;
				foreach( int[] s in R.Sim.OutStrips ) for( int i = 0; i + 2 < s.Length; i++ ) if( WantS.Contains( s[i] + "," + s[i + 1] + "," + s[i + 2] ) ) n++;
				return n;
			};
			System.Diagnostics.Stopwatch W = System.Diagnostics.Stopwatch.StartNew();
			int nNow = Score( an );
			Console.WriteLine( "start: {0} of {1} neighbours, prefix {2}, strips {3} ({4} ms)", nNow, nFull, nPrefix, string.Join( ",", R.Sim.OutStrips.Select( s => s.Length - 2 ) ), W.ElapsedMilliseconds );
			double fT0 = asArgs.Length > 8 ? double.Parse( asArgs[8], System.Globalization.CultureInfo.InvariantCulture ) : 2.0;
			Random Rnd = new Random( nSeed );
			int nBest = nNow, nLegal = 0, nTaken = 0;
			int[] anBest = (int[])an.Clone(), anT = new int[N];
			for( int t = 0; t < nTries && nBest < nFull; t++ ) {
				double fT = fT0 * (1 - (double)t / nTries) + 0.1;
				int a = -1, b = -1;
				// (a legal change of one face's place)
				for( int j = 0; j < 100000; j++ ) {
					a = Rnd.Next( N ); int nR = Rnd.Next( 3 ) == 0 ? N : Rnd.Next( 2 ) == 0 ? 30 : 4;
					int nLen = Rnd.Next( 3 ) == 0 ? 1 + Rnd.Next( 8 ) : 1;		// (or a run of faces)
					if( a + nLen > N ) { a = -1; continue; }
					b = Math.Max( 0, Math.Min( N - nLen, a + Rnd.Next( 2 * nR + 1 ) - nR ) );
					if( a == b ) { a = -1; continue; }
					Array.Copy( an, anT, N );
					if( b > a ) Array.Copy( an, a + nLen, anT, a, b - a ); else Array.Copy( an, b, anT, b + nLen, a - b );
					Array.Copy( an, a, anT, b, nLen );
					if( Legal( anT ) ) break;
					a = -1;
				}
				if( a < 0 ) { Console.WriteLine( "no legal change" ); break; }
				nLegal++;
				int nGot = Score( anT );
				if( nGot < nNow && Rnd.NextDouble() >= Math.Exp( (nGot - nNow) / fT ) ) continue;
				int[] z = an; an = anT; anT = z;
				nNow = nGot; nTaken++;
				if( nGot > nBest ) { nBest = nGot; anBest = (int[])an.Clone(); if( sOut != null ) File.WriteAllText( sOut, string.Join( " ", anBest.Select( q => string.Join( ",", F[q] ) ) ) ); }
				if( t % (nTries / 20 + 1) == 0 || nGot == nFull ) Console.WriteLine( "  {0}: now {1}, best {2} ({3} s)", t, nNow, nBest, W.ElapsedMilliseconds / 1000 );
			}
			Score( anBest );
			Console.WriteLine( "best {0} of {1}, prefix {2}; {3} changes asked, {4} taken, {5} s", nBest, nFull, nPrefix, nLegal, nTaken, W.ElapsedMilliseconds / 1000 );
			return 0;
		}
		static int[] _New;
		static Dictionary<long, int> _Last = new Dictionary<long, int>();
	}
}
