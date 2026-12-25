// StripAnneal.cs - StripInvert's last search: every round of an order judged, not only the first wrong one.  The searches in
// StripInvert.cs take a move when the first wrong round comes later, and see nothing of what the move does to the rounds behind
// it: a list whose round 7 comes right only by a move that spoils the nine rounds after it looks better to them, and one that puts
// nine later rounds right and leaves round 7 as it is looks the same.  Here a wrong round does not end the run: the best experiment
// that leaves only what the compiled list has is committed in its place (a reset face's, or, where none would do, any face's), what
// it took is counted, and the stripper goes on.  So an order has one number, the wrongness of all its rounds, and it is annealed:
// faces moved alone, dragged or with the order built again, runs of faces moved, faces free to turn turned; half of the moves aimed
// at one of the wrong rounds.  Counts only, no clock, its own random draw from a fixed seed...
//
// Modification History:
// 12/23/26 Claude      Created.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	partial class StripInvert {
		public static bool AnnealSearch = true;
		public static bool AnnealOff;		// (set by StripOrder where a sibling's collision data is to be tried after this search)
		public static int AnnealMaxFaces = 1000, AnnealRuns = 60000, AnnealStarts = 3, AnnealLists, AnnealSolved;
		public static double AnnealHot = 0.8, AnnealCold = 0.12;
		bool m_bAnneal, m_bHidOwn;		// (m_bHidOwn: hidden faces learnt a strip and a run at a time: the annealing, ForceClimb)
#if LMTOOLS
		bool m_bADump;
#endif

		// The hidden faces (HiddenSwap, HiddenLearn: _LearnHidden) a run at a time.  _LearnHidden keeps what one experiment's swap taught
		// for every order after it, and asks of a place in the list and an edge once, whatever strip asks: grdzzobby00 list 0's fan
		// round vertex 38 can only be the strip [7 6 *38.92 8 *38.91 9 *38.90 10 *38.88 11], which gives the list its 6 7 8 9 10 11
		// (38.92 is worth two hits while 6 and 7 are worth one), but the strip the other way round had asked of (38,92) before 6
		// first, and every order was left four rounds short.  Here each strip has its own answers (kept by its faces and swaps and by
		// the hidden faces so far), a run starts from the list's own ties, and only a committed experiment's stay to the run's end...
		public static int HidOwnMax = 200000;
		bool m_bInCons;
		int[][] m_PredBase;
		List<int[]>[] m_HidBase;
		ulong m_nHidKey;
		int m_nHidDeep;
		class HidVar { public int[][] Pred; public List<int[]>[] Hid; public ulong Key; }
		Dictionary<ulong, List<HidVar>> m_HidKept = new Dictionary<ulong, List<HidVar>>();
		void _HidBase() {
			if( m_PredBase == null ) { m_PredBase = ListPred; m_HidBase = m_aHid; }
			ListPred = m_PredBase; m_aHid = m_HidBase; m_nHidKey = 0; m_nHidDeep = 0; m_Owed = null; m_Broken = null;
		}
		bool _ConsOwn( SExp x, int[] Ord, bool[] InTemp, bool bApply ) {
			int[][] Pred = ListPred;
			List<int[]>[] Hid = m_aHid;
			ulong nKey = m_nHidKey;
			int nDeep = m_nHidDeep;
			int[][] Owed = m_Owed, Broken = m_Broken;
			m_bInCons = true;
			m_bOther = false;
			bool bOK = _Cons( x, Ord, InTemp, bApply );
			m_bInCons = false;
			if( !bOK || !bApply ) { ListPred = Pred; m_aHid = Hid; m_nHidKey = nKey; m_nHidDeep = nDeep; m_Owed = Owed; m_Broken = Broken; }
			return bOK;
		}
		// (a piece with no hidden face of its own can still be put wrong by one in a piece after it: grdggltchmp list 5764's
		// [48] [49 50] [46 45 *3645.3644 47] gives 45 46 47 48 49 50, as the hidden face is worth two hits and brings 3644 in, but
		// 48 was asked to come after 45.  One such piece an experiment...)
		public static bool HiddenOther = true;		// (--nohiddenother)
		bool m_bOther;
		bool _LearnOther( SExp x, SPiece p, int[] Ord, bool[] InTemp ) {
			if( !HiddenOther || m_bOther ) return false;
			IntBuf BP = Sim.Faces( p );
			bool bAfter = false;
			foreach( SPiece q in Sim.Pieces( x ) ) {
				if( q == p ) { bAfter = true; continue; }
				if( !bAfter || q.Count >= StripSim.MinStrip ) continue;
				if( _LearnOwn( q, Ord, InTemp, BP ) ) { m_bOther = true; return true; }
			}
			return false;
		}
		bool _LearnOwn( SPiece p, int[] Ord, bool[] InTemp, IntBuf Too = null ) {
			if( m_nHidDeep >= HiddenLearnMax ) return false;
			bool bFake = false;
			ulong h = m_nHidKey * 31 + 7;
			foreach( int g in p.G ) { if( g < 0 ) bFake = true; h = (h ^ (uint)g) * 0x9E3779B97F4A7C15UL; h ^= h >> 31; }
			if( !bFake ) return false;
			IntBuf B = Sim.Faces( p );
			List<HidVar> L;
			if( !m_HidKept.TryGetValue( h, out L ) ) {
				if( m_HidKept.Count > (m_bAim ? HidAimMax : HidOwnMax) ) m_HidKept.Clear();
				m_HidKept[h] = L = new List<HidVar>();
				int nLo = int.MaxValue, nHi = -1;
				List<int[]> Fakes = new List<int[]>();
				for( int i = 0; i < B.Count; i += 4 ) {
					if( B[i] < 0 ) { Fakes.Add( new[] { B[i + 1], B[i + 2] } ); continue; }
					int id = Ord[B[i]];
					if( id >= NList ) return false;
					nLo = Math.Min( nLo, id ); nHi = Math.Max( nHi, id );
				}
				if( nHi < 0 ) return false;
				int[][] Snap = new int[NList][];
				_ListCheck( m_aHid, NList, NList, NList, null, null, 0, Snap );
				int nBase = _ListCheck( m_aHid, 0, NList, NList, null, null, 0, null );
				foreach( int[] e in Fakes ) {
					for( int k = nLo; k <= nHi; k++ ) {
						int nTo = Math.Min( NList - 1, nHi + HiddenWin ), nGTo = nHi + HiddenWin * 2;
						List<int[]>[] Hid = m_aHid == null ? new List<int[]>[NList] : (List<int[]>[])m_aHid.Clone();
						Hid[k] = Hid[k] == null ? new List<int[]>() : new List<int[]>( Hid[k] );
						int nLocal0 = _ListCheck( m_aHid, k, nTo, nGTo, null, Snap[k], k, null );
						Hid[k].Add( e );
						if( _ListCheck( Hid, k, nTo, nGTo, null, Snap[k], k, null ) > nLocal0 ) continue;
						List<int>[] Q = new List<int>[NList];
						for( int i = 0; i < NList; i++ ) Q[i] = new List<int>();
						if( _ListCheck( Hid, 0, NList, NList, Q, null, 0, null ) > nBase ) continue;
						L.Add( new HidVar { Pred = Q.Select( q => q.ToArray() ).ToArray(), Hid = Hid, Key = (h ^ ((ulong)(uint)k << 40) ^ ((ulong)(uint)e[0] << 20) ^ (uint)e[1]) * 0x9E3779B97F4A7C15UL } );
					}
				}
			}
			if( L.Count == 0 ) return false;
			int[][] Was = ListPred;
			foreach( HidVar v in L ) {
				if( v.Key == m_nHidKey ) continue;
				ListPred = v.Pred;
				if( Too != null ? _PieceKeeps( Too, Ord, InTemp ) : _PieceKeeps( B, Ord, InTemp ) ) { m_aHid = v.Hid; m_nHidKey = v.Key; m_nHidDeep++; return true; }
			}
			ListPred = Was;
			return false;
		}

		// (AnnealOwed, --noannealowed: a strip's face can be taken before another it ties with where the other's strip, committed LATER,
		// brings a hidden face: gowrratad00 list 0's [130 129 128 127] is met before 124, and was asked to come after it, but 124's strip
		// [125 124 *185.376 126] has 185 twice, two hits, so 124 is taken first whichever strip was committed first.  The hidden face is
		// taken for given when the first strip is committed, and owed: a strip that then takes either of the two faces on its edge
		// without it costs 1 (refused, it held back every face after it: 68 rounds wrong for one).  Only in the starts AnnealAim adds)...
		public static bool AnnealOwed = true;
		public static int HidAimMax = 3000;		// (in those starts: more of a list's states meet, each kept reading some 100 kB for 600 faces)
		int[][] m_OwedSnap;
		int[][] m_Owed;			// (each: the hidden face's a, b, and the two faces on its edge)
		int[][] m_Broken;		// (those a strip has left out)
		void _OwedKept( SPiece p ) {
			List<int[]> Left = null;
			foreach( int[] o in m_Owed ) {
				bool bHas = false, bPaid = false;
				for( int i = 0; i < p.G.Length; i++ ) {
					if( p.G[i] < 0 ) { if( p.G[i + 1] == o[0] && p.G[i + 2] == o[1] ) bPaid = true; i += 2; continue; }
					if( p.G[i] == o[2] || p.G[i] == o[3] ) bHas = true;
				}
				if( bHas && !bPaid ) m_Broken = (m_Broken ?? new int[0][]).Concat( new[] { o } ).ToArray();
				if( bHas ) { if( Left == null ) Left = m_Owed.ToList(); Left.Remove( o ); }
			}
			if( Left != null ) m_Owed = Left.Count > 0 ? Left.ToArray() : null;
		}
		// (what _LearnLater goes by first: the faces the strip waits for that are not its own.  Two, and it reads nothing while both are left (q1, q2); none, and
		// never; one: false, it may)
		bool _LaterWaits( SPiece p, bool[] InTemp, out int q1, out int q2 ) {
			q1 = q2 = -1;
			for( int i = 0; i < p.G.Length; i++ ) {
				int id = p.G[i];
				if( id < 0 ) { i += 2; continue; }
				if( id >= NList ) { q1 = q2 = -1; return true; }
				foreach( int q in ListPred[id] ) {
					if( InTemp[q] || q == q1 || Array.IndexOf( p.G, q ) >= 0 ) continue;
					if( q1 >= 0 ) { q2 = q; return true; }
					q1 = q;
				}
			}
			return q1 < 0;
		}
		bool _LearnLater( SPiece p, int[] Ord, bool[] InTemp ) {
			if( !m_bAim || !AnnealOwed || m_nHidDeep >= HiddenLearnMax ) return false;
			int nWait = -1, nWaits = 0;
			for( int i = 0; i < p.G.Length; i++ ) {
				int id = p.G[i];
				if( id < 0 ) { i += 2; continue; }
				if( id >= NList ) return false;
				foreach( int q in ListPred[id] ) {
					if( InTemp[q] || q == nWait || Array.IndexOf( p.G, q ) >= 0 ) continue;
					if( ++nWaits > 1 ) return false;
					nWait = q;
				}
			}
			if( nWait < 0 ) return false;
			// (the cache as the compiled list has it when the face waited for is taken)
			if( m_OwedSnap == null ) {
				m_OwedSnap = new int[NList][];
				_ListCheck( m_HidBase, NList, NList, NList, null, null, 0, m_OwedSnap );
			}
			int[] Cache = m_OwedSnap[nWait];
			IntBuf B = null;
			int[][] Was = ListPred;
			foreach( int z in m_AimAdj[nWait] ) {
				if( z >= NList || InTemp[z] ) continue;
				int[] E = F0[nWait].Where( v => Array.IndexOf( F0[z], v ) >= 0 ).ToArray();
				if( E.Length != 2 ) continue;
				for( int w = 0; w < 2; w++ ) {
					int a = E[w], b = E[1 - w];
					// (worth asking only where the hidden face is worth two hits and puts the face waited for above the strip's: the
					// ties are read again over the whole list for each, and each reading is kept)
					if( Array.IndexOf( Cache, a ) < 0 || Array.IndexOf( Cache, b ) >= 0 ) continue;
					int nHits = _Hits( Cache, F0[nWait] ) + 1;
					bool bAbove = true;
					for( int i = 0; i < p.G.Length && bAbove; i++ ) {
						if( p.G[i] < 0 ) { i += 2; continue; }
						if( _Hits( Cache, F0[p.G[i]] ) + (Array.IndexOf( F0[p.G[i]], b ) >= 0 ? 1 : 0) >= nHits ) bAbove = false;
					}
					if( !bAbove ) continue;
					if( B == null ) B = Sim.Faces( p );
					ulong h = ((m_nHidKey * 31 + 11) ^ ((ulong)(uint)nWait << 42) ^ ((ulong)(uint)a << 21) ^ (uint)b) * 0x9E3779B97F4A7C15UL;
					h ^= h >> 31;
					List<HidVar> L;
					if( !m_HidKept.TryGetValue( h, out L ) ) {
						if( m_HidKept.Count > HidAimMax ) m_HidKept.Clear();
						m_HidKept[h] = L = new List<HidVar>();
						List<int[]>[] Hid = m_aHid == null ? new List<int[]>[NList] : (List<int[]>[])m_aHid.Clone();
						Hid[nWait] = Hid[nWait] == null ? new List<int[]>() : new List<int[]>( Hid[nWait] );
						Hid[nWait].Add( new[] { a, b } );
						int nBase = _ListCheck( m_aHid, 0, NList, NList, null, null, 0, null );
						List<int>[] Q = new List<int>[NList];
						for( int i = 0; i < NList; i++ ) Q[i] = new List<int>();
						if( _ListCheck( Hid, 0, NList, NList, Q, null, 0, null ) <= nBase ) L.Add( new HidVar { Pred = Q.Select( q => q.ToArray() ).ToArray(), Hid = Hid, Key = h } );
					}
					if( L.Count == 0 ) continue;
					ListPred = L[0].Pred;
					if( _PieceKeeps( B, Ord, InTemp ) ) {
						m_aHid = L[0].Hid; m_nHidKey = L[0].Key; m_nHidDeep++;
						m_Owed = (m_Owed ?? new int[0][]).Concat( new[] { new[] { a, b, nWait, z } } ).ToArray();
						return true;
					}
				}
			}
			ListPred = Was;
			return false;
		}

		// (a wrong round: its reset faces, those in the way first; the faces that would do, the best first)
		class AWrong {
			public int Round;
			public int[] Smp, Good, Starts;
			public int[] Wait, Left;	// (AnnealAim: the list faces those in the way wait for; the faces not committed yet)
			public bool Any;			// (one of its reset faces would do)
		}
		class ARes {
			public double E;
			public int Rounds, Bad;
			public List<AWrong> Wrong = new List<AWrong>();
			public int[][] Broken;			// (AnnealOwed: the hidden faces taken for given and left out)
		}

		public static bool DeadGoOn = true;		// (--nodeadgoon)
		// An experiment that would not do: its faces in pieces that would, less those in pieces that would not.  bApply: all its list
		// faces taken as come, and the strips it has right...
		int _ConsPart( SExp x, int[] Ord, bool[] InTemp, bool bApply ) {
			int nGot = 0;
			List<int> Added = new List<int>();
			foreach( SPiece p in Sim.Pieces( x ) ) {
				bool bOK = true;
				int nFaces = 0;
				if( p.Count >= StripSim.MinStrip ) {
					int j = _TargetOf( p );
					bOK = j >= 0 && !InTemp[N + j];
					if( bOK && StripPred != null ) foreach( int q in StripPred[j] ) if( !InTemp[N + q] ) bOK = false;
					if( bOK ) { InTemp[N + j] = true; Added.Add( N + j ); }
				}
				for( int i = 0; i < p.G.Length; i++ ) {
					int id = p.G[i];
					if( id < 0 ) { i += 2; continue; }
					nFaces++;
					if( id >= NList ) { if( p.Count < StripSim.MinStrip ) bOK = false; continue; }
					if( p.Count < StripSim.MinStrip ) foreach( int q in ListPred[id] ) if( !InTemp[q] ) bOK = false;
					if( !InTemp[id] ) { InTemp[id] = true; Added.Add( id ); }
				}
				nGot += bOK ? nFaces : -nFaces;
			}
			if( !bApply ) foreach( int id in Added ) InTemp[id] = false;
			return nGot;
		}

		// (AnnealAim, --noannealaim: what the starts before leave is annealed on from their best order, with two more moves and a
		// smaller cost where a face waited for is ready.  gowrratad00 list 0 (676 faces) ended twice at the same four wrong rounds:
		// [130 129 128 127] is worth 4 and met first, and must wait for 124.  124 comes first only from the strip
		// [125 124 *185.376 126], and the stripper makes that one where edge 185-376 is stored as 126 has it: 126 before 124 in the
		// input.  And a face that commits late has to stand before 127, for a reset point to meet.  Either move by itself changes no
		// round, so no order between was any better)...
		public static bool AnnealAim = true;
		public static int AnnealAimRuns = 100000, AnnealAimStarts = 4, AnnealAimSolved;
		public static double AnnealAimHot = 0.4;
		bool m_bAim;
		int[][] m_AimAdj;
		int[] _AimWaits( SExp x, bool[] InTemp ) {
			List<int> L = new List<int>();
			foreach( SPiece p in Sim.Pieces( x ) ) {
				if( p.Count >= StripSim.MinStrip ) continue;
				for( int i = 0; i < p.G.Length; i++ ) {
					int id = p.G[i];
					if( id < 0 ) { i += 2; continue; }
					if( id < NList ) foreach( int q in ListPred[id] ) if( !InTemp[q] && !L.Contains( q ) ) L.Add( q );
				}
			}
			return L.ToArray();
		}
		// (how far the nearest face that would do is from being met: the faces not in a strip a reset point meets before it, or the
		// places to the next start, 0 to 1.  A wrong round no reset face would do for cost 2 however near one was, so nothing led the
		// annealing to bring one there)
		double _AimNear( int[] Ord, bool[] InTemp ) {
			int nNear = 400;
			int[] St = Sim.RoundStarts;
			int nS = Sim.RoundStartCount;
			for( int k = 0; k < nS; k++ ) {
				int nMet = 0, nB;
				for( int i = 0; i < N && nMet < nNear; i++ ) {
					int p = (St[k] + i) % N;
					if( Sim.StripId[p] >= 0 ) continue;
					if( _Cons( Sim.BestExperiment( p, out nB ), Ord, InTemp, false ) ) { nNear = nMet; break; }
					nMet++;
				}
				for( int i = 1; i < nNear && St[k] - i >= 0; i++ ) {
					int p = St[k] - i;
					if( Sim.StripId[p] < 0 && _Cons( Sim.BestExperiment( p, out nB ), Ord, InTemp, false ) ) { nNear = i; break; }
				}
			}
			return nNear / (nNear + 10.0);
		}
		void _AimInit() {
			Dictionary<ulong, List<int>> E = new Dictionary<ulong, List<int>>();
			m_AimAdj = new int[N][];
			for( int nPass = 0; nPass < 2; nPass++ ) for( int id = 0; id < N; id++ ) {
				List<int> A = new List<int>();
				for( int k = 0; k < 3; k++ ) {
					int u = F0[id][k], v = F0[id][(k + 1) % 3];
					ulong nKey = ((ulong)(uint)Math.Min( u, v ) << 32) | (uint)Math.Max( u, v );
					List<int> L;
					if( !E.TryGetValue( nKey, out L ) ) E[nKey] = L = new List<int>();
					if( nPass == 0 ) L.Add( id ); else A.AddRange( L.Where( z => z != id ) );
				}
				if( nPass == 1 ) m_AimAdj[id] = A.Distinct().ToArray();
			}
		}
		// (two faces exchanged, every other one left where it is: a face put across the list shifts all it passes by one place, and with
		// them the faces every reset start between meets.  grdrratad01 list 0: face 49, which brings nothing in, stood at place 659 and
		// was wanted at the start at 370, 280 faces on; no search took the move, three rounds for dozens.  A face that would do, or one
		// in the way, and one by a reset start or any)
		int[] _AimSwap( int[] Ord, int[] Rot, int[] RotOut, AWrong W, Random R ) {
			_Intro( Ord );
			int a, b;
			if( W != null && W.Good != null && W.Good.Length > 0 && R.Next( 2 ) != 0 ) {
				a = Array.IndexOf( Ord, W.Good[R.Next( W.Good.Length )] );
				b = R.Next( 3 ) == 0 ? Array.IndexOf( Ord, W.Smp[R.Next( W.Smp.Length )] ) : W.Starts[R.Next( W.Starts.Length )] + R.Next( 6 );
			} else {
				// (the faces in the way stand first in Smp)
				a = W != null && R.Next( 4 ) != 0 ? Array.IndexOf( Ord, W.Smp[(int)(W.Smp.Length * FixedMath.Cube( R.NextDouble() ))] ) : R.Next( N );
				b = R.Next( N );
			}
			if( b >= N || a == b ) return null;
			// (a face that brings vertices in: a free one near it instead)
			for( int n = 0; n < 4 && b < N - 1 && _IntroN[Ord[b]] != 0; n++ ) b++;
			if( a == b || _IntroN[Ord[a]] != 0 || _IntroN[Ord[b]] != 0 ) return null;
			int[] New = (int[])Ord.Clone();
			New[a] = Ord[b]; New[b] = Ord[a];
			Array.Copy( Rot, RotOut, N );
			return _Valid( New, RotOut ) ? New : null;
		}
		// (a face that would do, a few places before a reset start or behind the face met there: if it brings a vertex in, its place is
		// the number of faces before it, and no move of its own can change that.  So free faces, those that bring nothing in, are taken
		// across: from behind the start to before it, one a place, or the other way.  A few at a time only)
		int[] _AimNudge( int[] Ord, int[] Rot, int[] RotOut, AWrong W, Random R ) {
			if( W.Good == null || W.Good.Length == 0 || W.Left == null ) return null;
			int[] anAt = new int[N];
			for( int i = 0; i < N; i++ ) anAt[Ord[i]] = i;
			bool[] abLeft = new bool[N];
			foreach( int id in W.Left ) abLeft[anAt[id]] = true;
			// (each right face and start with the places it is short of: > 0 it must come later, < 0 those met before it sooner)
			List<int[]> C = new List<int[]>();
			foreach( int id in W.Good ) foreach( int st in W.Starts ) {
				int p = anAt[id];
				if( p < st && st - p <= 6 ) { C.Add( new[] { id, st, st - p } ); continue; }
				if( p <= st || p - st > 60 ) continue;
				int nLast = -1;
				for( int i = st; i < p; i++ ) if( abLeft[i] ) nLast = i;
				if( nLast >= 0 && nLast - st < 6 ) C.Add( new[] { id, st, -(nLast - st + 1) } );
			}
			if( C.Count == 0 ) return null;
			int[] c = C[R.Next( C.Count )];
			int[] New = Ord, RotN = Rot;
			for( int n = Math.Abs( c[2] ); n > 0; n-- ) {
				_Intro( New );
				int nG = Array.IndexOf( New, c[0] ), nReach = 3 + (int)(60 * FixedMath.Sq( R.NextDouble() ));
				List<int> F = new List<int>();
				if( c[2] > 0 ) { for( int i = nG + 1; i < N && i <= c[1] + nReach; i++ ) if( _IntroN[New[i]] == 0 ) F.Add( i ); }
				else for( int i = Math.Max( 0, c[1] - nReach ); i < c[1]; i++ ) if( _IntroN[New[i]] == 0 && New[i] != c[0] ) F.Add( i );
				if( F.Count == 0 ) return null;
				int a = F[R.Next( F.Count )], b = c[2] > 0 ? Math.Max( 0, nG - R.Next( 8 ) ) : Math.Min( N - 1, nG + R.Next( 8 ) );
				int[] RotM = new int[N];
				int[] M = _Shift( New, a, b, RotN, RotM );
				if( M == null ) return null;
				New = M; RotN = RotM;
			}
			Array.Copy( RotN, RotOut, N );
			return New;
		}
		// (a hidden face left out: the later of its edge's two faces put just before the earlier, so the edge is stored the other
		// way; or either of them to where a reset point looks from)
		int[] _AimEdge( int[] Ord, int[] Rot, int[] RotOut, int[] O, Random R ) {
			int a = Array.IndexOf( Ord, O[2] ), b = Array.IndexOf( Ord, O[3] );
			if( R.Next( 3 ) == 0 ) {
				if( R.Next( 2 ) == 0 ) a = b;
				b = Math.Max( 0, Math.Min( N - 1, a + R.Next( -40, 41 ) ) );
			} else if( a < b ) { int t = a; a = b; b = t; }
			if( a == b ) return null;
			return R.Next( 2 ) == 0 ? _Shift( Ord, a, b, Rot, RotOut ) : _IntroMove( Ord, a, b, Rot, RotOut );
		}
		// (a face waited for put the other side of one beside it (the edge between is stored as the first has it), a face that
		// commits later put just before one in the way, or both)
		int[] _AimMove( int[] Ord, int[] Rot, int[] RotOut, AWrong W, Random R ) {
			int[] New = Ord, RotN = Rot;
			int nKind = R.Next( 3 );		// (0 the edge, 1 the shield, 2 both)
			if( W.Wait == null || W.Wait.Length == 0 ) nKind = 1;
			if( nKind != 1 ) {
				int q = W.Wait[(int)(W.Wait.Length * FixedMath.Cube( R.NextDouble() ))];
				if( m_AimAdj[q].Length == 0 ) return null;
				int z = m_AimAdj[q][R.Next( m_AimAdj[q].Length )];
				if( R.Next( 2 ) == 0 ) { int t = q; q = z; z = t; }
				int[] RotM = new int[N];
				int a = Array.IndexOf( New, q ), b = Array.IndexOf( New, z );
				New = R.Next( 2 ) == 0 ? _Shift( New, a, b, RotN, RotM ) : _IntroMove( New, a, b, RotN, RotM );
				if( New == null ) return null;
				RotN = RotM;
			}
			if( nKind != 0 && W.Left != null && W.Left.Length > 0 ) {
				if( New != Ord ) _Intro( New );
				int[] RotM = new int[N];
				int a = Array.IndexOf( New, W.Left[R.Next( W.Left.Length )] ), nAt = Array.IndexOf( New, W.Smp[(int)(W.Smp.Length * FixedMath.Cube( R.NextDouble() ))] ), nSt = -1;
				foreach( int st in W.Starts ) if( st <= nAt && st > nSt ) nSt = st;
				if( nSt < 0 ) nSt = nAt;
				int b = nSt + R.Next( Math.Min( nAt - nSt, 40 ) + 1 );
				if( a < b ) b--;
				if( a == b || b < 0 ) return null;
				New = R.Next( 4 ) != 0 ? _Shift( New, a, b, RotN, RotM ) : _IntroMove( New, a, b, RotN, RotM );
				if( New == null ) return null;
				RotN = RotM;
			}
			if( New == Ord ) return null;
			Array.Copy( RotN, RotOut, N );
			return New;
		}

		// An order's rounds gone through to the end, the wrong ones put right by hand and counted.  bRecord: what each wrong round
		// had and wanted, for the moves...
		ARes _Forced( int[] Ord, int[] Rot, bool bRecord, double fStop ) {
			ARes R = new ARes();
			_HidBase();
			Sim.Init( _FV( Ord, Rot ), N, MaxVS, Ord );
			bool[] InTemp = new bool[N + TStrips.Count];
			s_nConsRun++;
			int nLeft = N;
			while( nLeft > 0 ) {
				int[] Starts = bRecord ? Sim.PeekStarts() : null;
				if( !Sim.SampleRound() ) break;
				float fBest = 0, fGood = 0;
				int nWin = -1, nGood = -1, nOff = 0;
				int nAimB;
				bool bWinOK = false;
				List<int> Smp = Sim.RoundFaces;
				for( int i = 0; i < Smp.Count; i++ ) {
					int nB;
					SExp x = Sim.BestExperiment( Smp[i], out nB );
					if( x.Val > fBest ) { fBest = x.Val; nWin = i; }
				}
				{
					int nB;
					bWinOK = _Cons( Sim.BestExperiment( Smp[nWin], out nB ), Ord, InTemp, false );
				}
				int nTake = Smp[nWin];
				if( !bWinOK ) {
					for( int i = 0; i < Smp.Count; i++ ) {
						int nB;
						SExp x = Sim.BestExperiment( Smp[i], out nB );
						if( x.Val > fGood && _Cons( x, Ord, InTemp, false ) ) { fGood = x.Val; nGood = i; }
					}
					if( nGood >= 0 ) {
						for( int i = 0; i < Smp.Count; i++ ) { int nB; float f = Sim.BestExperiment( Smp[i], out nB ).Val; if( f > fGood || (f == fGood && i < nGood) ) nOff++; }
						nTake = Smp[nGood];
						R.E += 1 + 0.25 * (nOff - 1);
					} else R.E += m_bAim ? 1.25 + 0.75 * _AimNear( Ord, InTemp ) : 2;
					AWrong W = null;
					if( bRecord ) {
						W = new AWrong { Round = R.Rounds, Starts = Starts, Any = nGood >= 0 };
						W.Smp = Smp.Select( ( p, i ) => new { p, i } ).OrderBy( q => { int nB; float f = Sim.BestExperiment( q.p, out nB ).Val; return q.i == nGood ? 1 : (f > fGood || (f == fGood && q.i < nGood)) ? 0 : 2; } ).ThenBy( q => q.i ).Select( q => Ord[q.p] ).ToArray();
						R.Wrong.Add( W );
						if( m_bAim ) {
							W.Wait = _AimWaits( Sim.BestExperiment( Smp[nWin], out nAimB ), InTemp );
							W.Left = Enumerable.Range( 0, N ).Where( p => Sim.StripId[p] < 0 ).Select( p => Ord[p] ).ToArray();
						}
#if LMTOOLS
						// (lab, INVDIAG 2: what each reset face, and the first right faces, would commit, and the list faces it waits for)
						if( m_bADump && Diag ) {
							foreach( int id in W.Smp.Take( 3 ).Concat( W.Smp.Take( 3 ).SelectMany( z => { int n3; return Sim.Pieces( Sim.BestExperiment( Array.IndexOf( Ord, z ), out n3 ) ).SelectMany( y => y.G ).Where( g => g >= 0 && g < NList ).SelectMany( g => ListPred[g].Where( q => !InTemp[q] ) ).OrderBy( g => g ).Take( 3 ); } ) ).Distinct().ToList() ) {
								int pAt = Array.IndexOf( Ord, id ), nB2;
								SExp x2 = Sim.BestExperiment( pAt, out nB2 );
								Console.WriteLine( "    anneal: round {0}: {1}@{2}: {3:0.##}: {4}", R.Rounds, id, pAt, x2.Val, string.Join( " ", Sim.Pieces( x2 ).Select( z => { IntBuf B2 = Sim.Faces( z ); List<int> I2 = Enumerable.Range( 0, z.Count ).Select( i => B2[i * 4] >= 0 ? Ord[B2[i * 4]] : -1 ).ToList(); return "[" + string.Join( " ", Enumerable.Range( 0, z.Count ).Select( i => I2[i] >= 0 ? I2[i].ToString() : "*" + B2[i * 4 + 1] + "." + B2[i * 4 + 2] ) ) + "]waits:" + string.Join( ",", I2.Where( i => i >= 0 && i < NList ).SelectMany( i => ListPred[i].Where( q => !InTemp[q] && !I2.Contains( q ) ) ).Distinct().Take( 12 ) ); } ) ) );
							}
						}
#endif
					}
					if( nGood < 0 || bRecord ) {
						// (any face that would do: the best of them)
						List<KeyValuePair<float, int>> G = bRecord ? new List<KeyValuePair<float, int>>() : null;
						float fAny = 0;
						int nAny = -1;
						for( int p = 0; p < N; p++ ) {
							if( Sim.StripId[p] >= 0 ) continue;
							int nB;
							SExp x = Sim.BestExperiment( p, out nB );
							if( !bRecord && x.Val <= fAny ) continue;
							if( !_Cons( x, Ord, InTemp, false ) ) continue;
							if( x.Val > fAny ) { fAny = x.Val; nAny = p; }
							if( bRecord ) G.Add( new KeyValuePair<float, int>( x.Val, Ord[p] ) );
						}
						if( bRecord ) W.Good = G.OrderByDescending( g => g.Key ).Select( g => g.Value ).ToArray();
						if( nGood < 0 ) {
#if LMTOOLS
							if( nAny < 0 && m_bADump ) {
								Console.WriteLine( "    anneal: dead end at round {0}: faces left: {1}", R.Rounds, string.Join( " ", Enumerable.Range( 0, N ).Where( p => Sim.StripId[p] < 0 ).Select( p => Ord[p] + (Ord[p] >= NList ? "S" : "<" + string.Join( ",", ListPred[Ord[p]].Where( z => !InTemp[z] ) )) ) ) );
								for( int p = 0; p < N; p++ ) {
									if( Sim.StripId[p] >= 0 ) continue;
									int nB;
									SExp x = Sim.BestExperiment( p, out nB );
									Console.WriteLine( "    anneal:   from {0}: {1:0.##}: {2}", Ord[p], x.Val, string.Join( " ", Sim.Pieces( x ).Select( z => { IntBuf B = Sim.Faces( z ); return "[" + string.Join( " ", Enumerable.Range( 0, z.Count ).Select( i => B[i * 4] >= 0 ? Ord[B[i * 4]].ToString() : "*" + B[i * 4 + 1] + "." + B[i * 4 + 2] ) ) + "]"; } ) ) );
								}
							}
#endif
							if( nAny < 0 && !DeadGoOn ) { R.E += 2 + nLeft * 0.1; R.Bad++; R.Rounds++; return R; }		// (nothing left would do)
							if( nAny < 0 ) {
								// (nothing left would do: the experiment least wrong by its faces committed all the same, and on, so the
								// rounds after it are judged too)
								// (the list's first face left waits for nothing, and the others for it: an experiment that takes it goes first)
								int nTop = int.MinValue, nFirst = int.MaxValue;
								for( int p = 0; p < N; p++ ) if( Sim.StripId[p] < 0 && Ord[p] < nFirst ) nFirst = Ord[p];
								for( int p = 0; p < N; p++ ) {
									if( Sim.StripId[p] >= 0 ) continue;
									int nB;
									SExp x = Sim.BestExperiment( p, out nB );
									int n = _ConsPart( x, Ord, InTemp, false );
									foreach( ushort q in x.F ) if( q == nFirst ) { n += N * 4; break; }
									if( n > nTop ) { nTop = n; nAny = p; }
								}
								R.E += 2;
								R.Bad++;
								if( !bRecord && R.E > fStop ) return R;
								int nBd;
								SExp XD = Sim.BestExperiment( nAny, out nBd );
								_ConsPart( XD, Ord, InTemp, true );
								foreach( ushort id in XD.F ) if( id != 0xffff ) nLeft--;
								Sim.CommitFace( nAny );
								R.Rounds++;
								continue;
							}
							nTake = nAny;
						}
					}
					R.Bad++;
					if( !bRecord && R.E > fStop ) return R;
				}
				int nBt;
				SExp X = Sim.BestExperiment( nTake, out nBt );
				_Cons( X, Ord, InTemp, true );
				foreach( ushort id in X.F ) if( id != 0xffff ) nLeft--;
				Sim.CommitFace( nTake );
				R.Rounds++;
			}
			if( m_Broken != null ) { R.Broken = m_Broken; R.E += m_Broken.Length; }
			return R;
		}

		// (FirstUseClimb's best order for the list being solved, its faces by corners, or null: the annealing's first and third start
		// (--noannealfirstuse).  Most of a list's rounds are right in it: godt_statue 6296, 661 faces, 3 wrong of 249...)
		public static Func<List<int[]>> FirstUseStart;
		public static bool AnnealFirstUse = true;
		public static int AnnealPolish = 3000;		// (--annealpolish n; 0: none)
		bool _FromFaces( List<int[]> P, int[] Ord, int[] Rot ) {
			if( P == null || P.Count != N ) return false;
			bool[] abU = new bool[N];
			for( int i = 0; i < N; i++ ) {
				int nId = -1;
				for( int id = 0; id < N && nId < 0; id++ ) for( int r = 0; r < 3 && !abU[id]; r++ ) if( F0[id][r] == P[i][0] && F0[id][(r + 1) % 3] == P[i][1] && F0[id][(r + 2) % 3] == P[i][2] ) { nId = id; Rot[id] = r; break; }
				if( nId < 0 ) return false;
				abU[nId] = true;
				Ord[i] = nId;
			}
			return _Valid( Ord, Rot );
		}
		// (a start left before its runs are up, and the aimed starts not begun where all before were left so: more than half of the rounds wrong in its
		// least wrong order, and none less wrong for so many runs a face.  The list is not one the annealing brings nearer: something asked of it is
		// not so.  grzazomba00 6615, 24 faces: 4 of 5 rounds wrong, 3 without the collision data, the same from all 14 starts, after 1,000 runs as after
		// 100,000: two hours.  No other list of the 1,289 meshes ends a start with half its rounds wrong; --annealstill n, 0: never)
		public static int AnnealStill = 200;
		string _Anneal( ref int[] OrdIO, ref int[] RotIO, ref Res CurIO, int nSeed ) {
			Random R = new Random( 7919 * (nSeed + 1) );
			int[] Ord0 = OrdIO, Rot0 = RotIO;
			int nRunsAll = 0, nMoves = 0;
			string sNote = "";
			int[] FreeTurn = Enumerable.Range( 0, N ).Where( id => RotFix[id] < 0 ).ToArray();
			int[] OrdU = new int[N], RotU = new int[N];
			bool bUses = AnnealFirstUse && FirstUseStart != null && _FromFaces( FirstUseStart(), OrdU, RotU );
			int[] GOrd = null, GRot = null;
			double fGLeast = double.MaxValue;
			m_bAim = false;
			int nStill = 0;
			int nGo = -1, nMore = 0;		// (the start that goes on from the drift's order; one start more for it)
			for( int nStart = 0; nStart < AnnealStarts + (AnnealAim ? AnnealAimStarts : 0) + nMore; nStart++ ) {
				if( nStart == AnnealStarts && nStill == nStart ) return sNote + " [no aimed starts]";
				if( nStart == AnnealStarts ) {
					m_bAim = true; _AimInit();
					R = new Random( 7919 * (nSeed + 1) + 1 );		// (a draw of their own: the same whatever starts came before)
				}
				int nRuns = m_bAim ? AnnealAimRuns : AnnealRuns;
				// (every other of the aimed starts afresh, the first from the best order so far: what that one is short of can be the order's
				// own, grdrratad01 list 0 stood three times one face short at rounds 24-26, which gowrratad00's passed from another)
				bool bFresh = m_bAim && nStart != nGo && ((nStart - AnnealStarts) & 1) == 1;
				double fHot = m_bAim && !bFresh ? AnnealAimHot : AnnealHot;
				bool bU = bUses && (m_bAim ? bFresh : (nStart & 1) == 0);
				if( bU ) sNote += " (from the first uses)";
				bool bG = m_bAim && !bFresh && GOrd != null;
				int[] Ord = (int[])(bG ? GOrd : bU ? OrdU : Ord0).Clone(), Rot = (int[])(bG ? GRot : bU ? RotU : Rot0).Clone();
				ARes Cur = _Forced( Ord, Rot, true, 1e9 );
				double fFirst = Cur.E, fLeast = Cur.E;
				int[] BOrd = Ord, BRot = Rot;
				if( Cur.E == 0 ) {
					Res Rs = _Eval( Ord, Rot, true );
					if( !Rs.Solved && Rs.Bad > Rs.Rounds ) { int[] RotT = Rot; if( _TurnFirst( Ord, ref RotT, ref Rs ) ) Rot = RotT; }
					if( Rs.Solved ) { OrdIO = Ord; RotIO = Rot; CurIO = Rs; return sNote + " [annealed: right as it starts]"; }
				}
				int nTry = 0, nLeastAt = 0, nLeastBad = Cur.Bad, nLeastRounds = Cur.Rounds;
				bool bIntro = true;
				for( int nRun = 0; nRun < nRuns && nTry < nRuns * 4; nTry++ ) {
					if( AnnealStill > 0 && nLeastBad * 2 > nLeastRounds && nTry - nLeastAt > (long)AnnealStill * N ) { nStill++; break; }
					double fT = fHot * FixedMath.Pow( AnnealCold / fHot, (double)nRun / nRuns );
					if( bIntro ) { _Intro( Ord ); bIntro = false; }
					int[] New = null, NewRot = new int[N];
					bool bAimed = m_bAim && (Cur.Wrong.Count > 0 || Cur.Broken != null) && R.NextDouble() < 0.5;
					if( bAimed && R.Next( 2 ) == 0 ) { New = _AimSwap( Ord, Rot, NewRot, Cur.Wrong.Count > 0 ? Cur.Wrong[R.Next( Cur.Wrong.Count )] : null, R ); bIntro = true; }
					else if( bAimed ) { New = Cur.Broken != null && (Cur.Wrong.Count == 0 || R.Next( 2 ) == 0) ? _AimEdge( Ord, Rot, NewRot, Cur.Broken[R.Next( Cur.Broken.Length )], R ) : R.Next( 2 ) == 0 ? _AimNudge( Ord, Rot, NewRot, Cur.Wrong[R.Next( Cur.Wrong.Count )], R ) : _AimMove( Ord, Rot, NewRot, Cur.Wrong[R.Next( Cur.Wrong.Count )], R ); bIntro = true; }
					double q = bAimed ? 1 : R.NextDouble();
					int a, b;
					if( bAimed ) a = b = 0;
					else if( q < 0.5 && Cur.Wrong.Count > 0 ) {
						// (aimed at a wrong round: a face that would do to where one of its reset faces is met, or a face in the way
						// out of there)
						AWrong W = Cur.Wrong[R.Next( Cur.Wrong.Count )];
						if( W.Good != null && W.Good.Length > 0 && R.NextDouble() < 0.7 ) {
							int nG = (int)(W.Good.Length * FixedMath.Sq( R.NextDouble() ));
							a = Array.IndexOf( Ord, W.Good[nG] );
							int k = R.Next( W.Smp.Length );
							int nAt = Array.IndexOf( Ord, W.Smp[k] ), nS = W.Starts[R.Next( W.Starts.Length )];
							b = R.Next( 3 ) == 0 ? nS : nAt;
							if( R.Next( 4 ) == 0 ) b += R.Next( -2, 3 );
						} else {
							a = Array.IndexOf( Ord, W.Smp[(int)(W.Smp.Length * FixedMath.Sq( R.NextDouble() ))] );
							b = R.Next( 2 ) == 0 ? R.Next( N ) : a + R.Next( -12, 13 );
						}
					} else {
						a = R.Next( N );
						b = R.Next( 3 ) == 0 ? R.Next( N ) : a + R.Next( -15, 16 );
					}
					b = Math.Max( 0, Math.Min( N - 1, b ) );
					double fKind = bAimed ? 1 : R.NextDouble();
					if( bAimed ) {
					} else if( fKind < 0.08 && FreeTurn.Length > 0 ) {
						New = (int[])Ord.Clone();
						Array.Copy( Rot, NewRot, N );
						int id = q < 0.5 ? Ord[a] : FreeTurn[R.Next( FreeTurn.Length )];
						if( RotFix[id] >= 0 ) continue;
						int nWas = NewRot[id] = (NewRot[id] + 1 + R.Next( 2 )) % 3;
						if( !_Valid( New, NewRot ) || NewRot[id] != nWas ) continue;
					} else if( a == b ) continue;
					else if( fKind < 0.70 ) {
						New = _Shift( Ord, a, b, Rot, NewRot );
					} else if( fKind < 0.85 ) {
						New = _IntroMove( Ord, a, b, Rot, NewRot );
					} else {
						// (a run of faces, as near its new place as the first uses let it)
						int n = Math.Min( N - a, 2 + (int)(20 * FixedMath.Sq( R.NextDouble() )) );
						List<int> L = Ord.ToList();
						List<int> Run = L.GetRange( a, n );
						L.RemoveRange( a, n );
						if( R.Next( 5 ) == 0 ) Run.Reverse();
						L.InsertRange( Math.Min( b, L.Count ), Run );
						New = _Rebuild( L.ToArray(), Rot, NewRot, new int[0] );
						if( New != null && !_Valid( New, NewRot ) ) New = null;
					}
					if( New == null ) continue;
					bool bSame = true;
					for( int i = 0; i < N && bSame; i++ ) if( New[i] != Ord[i] || NewRot[i] != Rot[i] ) bSame = false;
					if( bSame ) continue;
					// (the most it may be wrong by and still be taken, drawn first: the run stops past it)
					double fMax = Cur.E - fT * FixedMath.Log( 1.0 - R.NextDouble() );
					ARes Rn = _Forced( New, NewRot, false, fMax );
					nRun++; nRunsAll++;
					if( Rn.E > fMax ) continue;
					nMoves++;
					Ord = New; Rot = NewRot;
					Cur = Rn.E == 0 ? Rn : _Forced( Ord, Rot, true, 1e9 );
					bIntro = true;
					if( Cur.E < fLeast ) { fLeast = Cur.E; BOrd = Ord; BRot = Rot; nLeastAt = nTry; nLeastBad = Cur.Bad; nLeastRounds = Cur.Rounds; }
					// (every round right, a hidden face taken for given still left out: that reading may be the wrong one, so the stripper is asked)
					if( Rn.E == 0 || (m_bAim && Rn.Bad == 0) ) {
						Res Rs = _Eval( Ord, Rot, true );
						if( !Rs.Solved && Rs.Bad > Rs.Rounds ) { int[] RotT = Rot; if( _TurnFirst( Ord, ref RotT, ref Rs ) ) Rot = RotT; }
						if( Rs.Better( CurIO ) ) { OrdIO = Ord; RotIO = Rot; CurIO = Rs; }
#if LMTOOLS
						if( Diag && Rs.Solved ) Console.WriteLine( "    annealed order: {0}", string.Join( " ", Ord.Select( id => id + ":" + Rot[id] ) ) );
#endif
						if( Rs.Solved && m_bAim ) AnnealAimSolved++;
						if( Rs.Solved ) return sNote + string.Format( " [annealed{2}, {0} runs, start {1}: ok]", nRunsAll, nStart, m_bAim ? " with aim" : "" );
						// (every round right, the strips in another order: the commits that order needs asked for from here on)
						if( Rs.Bad > Rs.Rounds && StripPred == null && _StripOrder( Ord, Rot ) ) { sNote += " (strips' order asked)"; Cur = _Forced( Ord, Rot, true, 1e9 ); fLeast = Cur.E; BOrd = Ord; BRot = Rot;
							// (the aimed starts: from here with the heat and the runs of a new start.  grdrratad01 list 0 came to this with every round
							// and list face right, 6 of the strips' places wrong, too cold to put a strip before another)
							if( m_bAim ) { nRun = 0; nTry = 0; }
						}
					}
#if LMTOOLS
					if( Diag && nMoves % 2000 == 0 ) Console.WriteLine( "    inv:   anneal: start {0}, run {1}: {2:0.##} ({3} of {4} rounds wrong), least {5:0.##}; heat {6:0.###}", nStart, nRun, Cur.E, Cur.Bad, Cur.Rounds, fLeast, fT );
#endif
				}
				// (nearly right: the last wrong rounds by ForceClimb's aimed moves and pairs, taken only where it solves the list)
				if( AnnealPolish > 0 && fLeast < 6 ) {
					int[] OrdF = BOrd, RotF = BRot;
					Res ResF = CurIO;
					int nWasR = ForceRuns, nWasF = ForceRunFaces;
					ForceRuns = AnnealPolish; ForceRunFaces = int.MaxValue;
					bool bF = _ForceClimb( ref OrdF, ref RotF, ref ResF );
					ForceRuns = nWasR; ForceRunFaces = nWasF;
					sNote += string.Format( " [{0} from {1:0.##}, {2} runs: {3}]", bF && ResF.Solved ? "forced runs" : "forced runs no", fLeast, m_nForceRuns, bF && ResF.Solved ? "ok" : "left" );
					if( bF && ResF.Solved ) { OrdIO = OrdF; RotIO = RotF; CurIO = ResF; return sNote; }
				}
				// (nearly right: Drift from it, with its paired moves (SeatMoves): grdggltchmp 5317, one round of 55 wrong from every start, comes
				// right in some 20,000 cheap runs, 2 s)
				if( Drift && fLeast < 6 ) {
					int[] OrdD = BOrd, RotD = BRot;
					int nD;
					bool bWas = m_bDrift;
					long nWas = DriftFaces;
					m_bDrift = true; DriftFaces = Math.Min( DriftFaces, DriftNear );
					Res ResD = _Eval( OrdD, RotD, true );
					bool bD = _Drift( ref OrdD, ref RotD, ref ResD, nSeed + nStart, out nD );
					m_bDrift = bWas; DriftFaces = nWas;
					DriftTried++;
					sNote += string.Format( " [drift from {0:0.##}, {1} runs: {2}]", fLeast, nD, bD && ResD.Solved ? "ok" : ResD.Bad + "/" + ResD.Rounds );
					if( bD && ResD.Solved ) { DriftSolved++; OrdIO = OrdD; RotIO = RotD; CurIO = ResD; return sNote; }
					// (the aimed starts: every round right in it, the strips in another order: the commits that order needs asked for from here
					// on, and one more start from it, with the heat of a start)
					if( m_bAim && !ResD.Solved && ResD.Bad > ResD.Rounds && StripPred == null && _StripOrder( OrdD, RotD ) ) {
						sNote += " (strips' order asked after the drift)";
						BOrd = OrdD; BRot = RotD; fGLeast = double.MaxValue; nGo = nStart + 1; nMore = 1;
					}
				}
				Res Rb = _Eval( BOrd, BRot, true );
#if LMTOOLS
				// (lab, UNPASM_ANNEALNEAR=<path>: each start's least wrong order to <path>_<start>.ord)
				{ string sNear = Environment.GetEnvironmentVariable( "UNPASM_ANNEALNEAR" ); if( sNear != null ) System.IO.File.WriteAllText( sNear + "_" + nStart + ".ord", string.Join( " ", BOrd.Select( id => F0[id][BRot[id]] + "," + F0[id][(BRot[id] + 1) % 3] + "," + F0[id][(BRot[id] + 2) % 3] ) ) ); }
#endif
				if( Rb.Better( CurIO ) ) { OrdIO = BOrd; RotIO = BRot; CurIO = Rb; }
#if LMTOOLS
				m_bADump = Diag;
#endif
				ARes Ab = _Forced( BOrd, BRot, true, 1e9 );
				if( Ab.E < fGLeast ) { fGLeast = Ab.E; GOrd = BOrd; GRot = BRot; }
#if LMTOOLS
				m_bADump = false;
#endif
				sNote += string.Format( " [annealed {0}: {1:0.##} to {2:0.##}, rounds {3} wrong of {4}, first {5}]", nStart, fFirst, fLeast, Ab.Bad, Ab.Rounds, Rb.Bad );
#if LMTOOLS
				if( Diag ) Console.WriteLine( "    inv:   anneal: {0}; wrong: {1}", sNote, string.Join( " | ", Ab.Wrong.Select( w => w.Round + (w.Any ? "" : "!") + ": smp " + string.Join( ",", w.Smp ) + " good " + string.Join( ",", (w.Good ?? new int[0]).Take( 12 ) ) ) ) );
#endif
			}
			return sNote;
		}
	}
}
