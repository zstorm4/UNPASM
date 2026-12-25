// StripInvert.cs - the order pasm's NvTriStrip was given, worked back from what it made of it.  NvTriStrip reads its
// input's order in few places: which faces sit where FindGoodResetPoint looks (ten places a round, tenths of the way
// through the list, the first face not yet in a strip from there on), the order of a reset face's three edges, the
// first face of the most open edges, and the order edges were first met in around a vertex (FindTraversal).  So an
// order is judged a round at a time (StripSim): a round is right when the experiment it commits leaves only strips the
// compiled list has, whole, and faces the compiled list left unstripped.  At the first round that is wrong, every
// face not yet in a strip is given the six experiments a reset point would try on it; the moves of one face that keep
// the order valid (first uses in the VB's index order, each collision packet's triangles in the packet's order, each
// from its collision triangle's first corner) are judged by the reset faces they would give that round and the rounds
// before it, and the best is checked by a real run...
//
// Modification History:
// 12/18/26 Claude      Created.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	partial class StripInvert {
		public static int Tried, Found, NoOrder, SumFound, DragBad;
		public static bool Diag, Diag2;
#if LMTOOLS
		static int s_nDiagIters = Environment.GetEnvironmentVariable( "UNPASM_INVDIAGITERS" ) != null ? int.Parse( Environment.GetEnvironmentVariable( "UNPASM_INVDIAGITERS" ) ) : 2;
#else
		const int s_nDiagIters = 2;
#endif
		public static int MaxMs = 20000, WalkTries = 6000;
		// The search's time limit (MaxMs) is counted in work, not read off the clock, so a run on a busy machine gives the files
		// a run on an idle one gives: a "millisecond" is WorkPerMs faces put into strips or set up by the stripper (StripSim.Work,
		// measured at one job on this PC: 2,200-4,500 a millisecond, so no list stops sooner than a one-job run stopped by the clock).  The exhaustive search, the turn and band searches keep only their counts.  With
		// --clockcaps every limit is read off the clock, as before...
		public static bool ClockCaps = false;
		public static double WorkPerMs = 6000;
		public static long ScanPerWork = 20;		// (faces looked at by the order's own checks (StripSim.Scan) as one face put into a strip)
		long _VMs( System.Diagnostics.Stopwatch W, long nWork0 ) { return ClockCaps ? W.ElapsedMilliseconds : (long)((Sim.Work + Sim.Scan / ScanPerWork - nWork0) / WorkPerMs); }
		public static int[] LastOrd, LastRot;
		// (the order a search that found none ended on: StripOrder's ring starts go on from it)...
		public static int[] FailOrd, FailRot;
		// (LateStart: the search starts from this order, not from its first orders; a start order that is not valid is not searched)...
		public static int[] StartOrd, StartRot;
		// (HintStart: the search starts from the valid order built from this one (_Rebuild): the order found without the collision
		// data, its strips right; the faces' collision corners and packets' orders put back as near it as the first uses let them)...
		public static int[] StartPref, StartPrefRot;
		// (TwinRelabel: two faces of the list on the same corners the same way round are one face twice: which of the two the compiled
		// list writes first the stripper decides, which has the earlier collision triangle the input's order.  The collision triangles
		// are dealt to them in the compiled order (StripOrder's Chain), so where a round is wrong the two's triangles are exchanged
		// and the two change places in the order (the same faces in the same places: only their names change), kept where the order
		// gets further.  Only in a search of its own, after the search without it has left the list (Solve): a list solved before
		// is solved as before; --notwinrelabel: off...)
		public static bool TwinRelabel = true;
		public static int TwinRelabels, TwinLists, TwinSolved;
		bool m_bTwin;
		// (WideSearch: a list the searches above leave is searched once more, the furthest order first and with moves they do not
		// try: _WideBeam, _WidePairs, _TurnFirst; lists they solve are solved as before; --nowidesearch: off...)
		// (WideMaxFaces 1000, was 600: a wide pass on a list of 600-950 faces is 1.5-2.7 minutes at one job, and gowrwirerat list 0
		// (952 faces, left after 18 runs at round 253 of 254) is solved by one in 40 runs; --widemaxfaces n)
		public static bool WideNow;		// (set by StripOrder for its own two searches of a list, with the collision data and without: not for the searches LateStart and the others make on the way)
		public static bool WideSearch = true, WideSweep = true;		// (WideSweep: also from the sweep's first orders, where the first orders' wide search leaves the list: godm_sbri00 495, grmrrata_00 599 with the short moves; --nowidesweep)
		public static int WideLists, WideSolved, WideTurns, WideMaxFaces = 1000, TurnFirstAll = 7, TurnFirstRuns = 2500;
		bool m_bWide, m_bTurned, m_bOff;
#if LMTOOLS
		static bool s_bAnnealOnly = Environment.GetEnvironmentVariable( "UNPASM_ANNEALONLY" ) != null;
#endif
		List<int[]> _Twins;
		int[] _TwName;			// (by a face's name now: the name it was given, StripOrder's)
		Res _TwTried;

		int N, NList, Lo, MaxV;
		// (the corners the stripper saw, where they were others: DupOwn)
		int[][] FS;
		int MaxVS;
		// A list face on the three vertices of a face before it: pasm drops a triangle that repeats another on the very same
		// vertices, so the art had it on vertices of its own, welded after the stripper ran (Decompile writes it so).  On: the
		// stripper is run with them apart...
		public static bool DupOwn;
		int[][] F0;				// (a face's corners as compiled: a list face as it went in, a strip face as drawn)
		int[][] Info;			// (its collision triangle: packet, place in the packet, first corner; or null)
		int[] RotFix;			// (the turn it must go in with, or -1)
		HashSet<ulong> TargetSet = new HashSet<ulong>();
		List<int[]> TStrips;
		int[] Bnd;				// (edges with no other face)
		StripSim Sim;
		Random Rng;

		static ulong _Hash( int[] a ) {
			ulong h = 1469598103934665603UL;
			foreach( int v in a ) { h ^= (ulong)(uint)v; h *= 1099511628211UL; }
			return h ^ (ulong)a.Length * 0x9E3779B97F4A7C15UL;
		}

		int[] _FV( int[] Ord, int[] Rot ) {
			int[] a = new int[N * 3];
			for( int i = 0; i < N; i++ ) {
				int[] f = FS[Ord[i]];
				int r = Rot[Ord[i]];
				a[i * 3] = f[r]; a[i * 3 + 1] = f[(r + 1) % 3]; a[i * 3 + 2] = f[(r + 2) % 3];
			}
			return a;
		}

		// A valid order: the vertices from Lo up first used in index order, and the collision packets' orders kept.  A face
		// free to turn that brings in two or three is turned so that they come in order.  (The vertices from Lo up a valid
		// beginning has brought in are just those under the next one, so a vertex is in where it is under nNext; each packet's
		// last place is kept by a number a packet, stamped a call)...
		int[] _Seen;
		int _nSeen;
		int[][] _PkInfo;
		int[] _PkIdx, _PkLast, _PkStamp;
		int _nPkStamp;
		void _PkSetup() {
			if( _PkInfo == Info ) return;
			_PkInfo = Info;
			_PkIdx = new int[N];
			Dictionary<int, int> Idx = new Dictionary<int, int>();
			for( int id = 0; id < N; id++ ) {
				_PkIdx[id] = -1;
				if( Info[id] == null ) continue;
				int n;
				if( !Idx.TryGetValue( Info[id][0], out n ) ) Idx[Info[id][0]] = n = Idx.Count;
				_PkIdx[id] = n;
			}
			_PkLast = new int[Idx.Count];
			_PkStamp = new int[Idx.Count];
			_PkFaces = new List<int>[Idx.Count];
			for( int id = 0; id < N; id++ ) if( _PkIdx[id] >= 0 ) { if( _PkFaces[_PkIdx[id]] == null ) _PkFaces[_PkIdx[id]] = new List<int>(); _PkFaces[_PkIdx[id]].Add( id ); }
		}
		bool _Valid( int[] Ord, int[] Rot ) {
			Sim.Scan += N;
			_PkSetup();
			_nPkStamp++;
			int nNext = Lo;
			return _ValidRun( Ord, Rot, 0, N - 1, ref nNext, null, -1 );
		}
		// (places i0..i1 of Ord from the next vertex nNext; anNext: where each place's beginning stood, or null.  nLo >= 0: a packet
		// first met in the run had its faces at Ord places under nLo in the order _VcOrd)
		bool _ValidRun( int[] Ord, int[] Rot, int i0, int i1, ref int nNext, int[] anNext, int nLo ) {
			for( int i = i0; i <= i1; i++ ) {
				if( anNext != null ) anNext[i] = nNext;
				int id = Ord[i];
				int[] f = F0[id];
				int pk = _PkIdx[id];
				if( pk >= 0 ) {
					int nAt = Info[id][1];
					if( _PkStamp[pk] != _nPkStamp && nLo >= 0 ) {
						// (its last place before the run: the faces of it before nLo, in order there as the whole order was valid)
						int nLastB = int.MinValue;
						foreach( int g in _PkFaces[pk] ) if( _VcPos[g] < nLo && Info[g][1] > nLastB ) nLastB = Info[g][1];
						if( nLastB != int.MinValue ) { _PkStamp[pk] = _nPkStamp; _PkLast[pk] = nLastB; }
					}
					if( _PkStamp[pk] == _nPkStamp && nAt < _PkLast[pk] ) return false;
					_PkStamp[pk] = _nPkStamp;
					_PkLast[pk] = nAt;
				}
				int nNew = 0;
				for( int k = 0; k < 3; k++ ) if( f[k] >= nNext ) nNew++;
				if( nNew == 0 ) continue;
				int r = Rot[id];
				bool bOK = false;
				for( int nTurn = 0; nTurn < 3 && !bOK; nTurn++ ) {
					int n = nNext;
					bOK = true;
					for( int k = 0; k < 3; k++ ) {
						int v = f[(r + k) % 3];
						if( v >= nNext ) { if( v != n ) { bOK = false; break; } n++; }
					}
					if( bOK ) break;
					if( RotFix[id] >= 0 ) return false;
					r = (r + 1) % 3;
				}
				if( !bOK ) return false;
				Rot[id] = r;
				nNext += nNew;
			}
			return true;
		}
		// An order that is Ord with only places lo..hi changed, checked there alone: the faces before lo are as in Ord and stand
		// as they did; the faces from lo to hi are the same ones, so after hi the next vertex and each packet's last place are as
		// in Ord, and the faces after hi stand as they did.  Ord and Rot (a valid order and the turns its check gives) are kept
		// with where each place's beginning stood; any other order and turns are checked whole.  The same answer and turns as
		// _Valid, the same work counted...
		public static bool ValidIn = true;
		public static bool FastMoves = true;		// (--nofastmoves: each move's order made and looked at whole)...
		int[] _VcOrd, _VcRot, _VcNext, _VcPos, _VcTmp;
		bool _VcOk;
		List<int>[] _PkFaces;
		bool _ValidIn( int[] Ord, int[] Rot, int[] New, int[] RotOut, int lo, int hi ) {
			if( !ValidIn ) return _Valid( New, RotOut );
			bool bHit = _VcOrd != null && _PkInfo == Info;
			for( int i = 0; i < N && bHit; i++ ) if( _VcOrd[i] != Ord[i] || _VcRot[i] != Rot[i] ) bHit = false;
			if( !bHit ) {
				_PkSetup();
				if( _VcOrd == null ) { _VcOrd = new int[N]; _VcRot = new int[N]; _VcNext = new int[N + 1]; _VcPos = new int[N]; _VcTmp = new int[N]; }
				Array.Copy( Ord, _VcOrd, N );
				Array.Copy( Rot, _VcRot, N );
				Array.Copy( Rot, _VcTmp, N );
				for( int i = 0; i < N; i++ ) _VcPos[Ord[i]] = i;
				_nPkStamp++;
				int nNext0 = Lo;
				_VcOk = _ValidRun( _VcOrd, _VcTmp, 0, N - 1, ref nNext0, _VcNext, -1 );
				_VcNext[N] = nNext0;
				for( int i = 0; i < N && _VcOk; i++ ) if( _VcTmp[i] != Rot[i] ) _VcOk = false;
			}
			if( !_VcOk ) return _Valid( New, RotOut );
#if LMTOOLS
			if( s_bValidCheck ) {
				int[] RotC = (int[])RotOut.Clone();
				long nScan = Sim.Scan;
				bool bWhole = _Valid( New, RotC );
				Sim.Scan = nScan;
				bool bIn = _ValidInRun( New, RotOut, lo, hi );
				if( bIn != bWhole || !RotC.SequenceEqual( RotOut ) ) { ValidInBad++; Console.WriteLine( "    validin: MISMATCH {0} whole {1}, lo {2} hi {3}", bIn, bWhole, lo, hi ); }
				ValidInChecked++;
				return bIn;
			}
#endif
			return _ValidInRun( New, RotOut, lo, hi );
		}
#if LMTOOLS
		static bool s_bValidCheck = Environment.GetEnvironmentVariable( "UNPASM_VALIDCHECK" ) != null;
		public static int ValidInBad, ValidInChecked;
#endif
		bool _ValidInRun( int[] New, int[] RotOut, int lo, int hi ) {
			Sim.Scan += N;
			_nPkStamp++;
			int nNext = _VcNext[lo];
			if( !_ValidRun( New, RotOut, lo, hi, ref nNext, null, lo ) ) return false;
			if( nNext != _VcNext[hi + 1] ) { Sim.Scan -= N; return _Valid( New, RotOut ); }
			return true;
		}

		// A first valid order: the face to bring each vertex in, after the faces its packet has before it (which must
		// bring none in themselves), then the rest in their packets' orders...
		int[] _FirstOrder( int[] Rot, bool bColl ) {
			Dictionary<int, List<int>> Packets = new Dictionary<int, List<int>>();
			for( int id = 0; id < N; id++ ) {
				if( !bColl || Info[id] == null ) continue;
				List<int> L;
				if( !Packets.TryGetValue( Info[id][0], out L ) ) Packets[Info[id][0]] = L = new List<int>();
				L.Add( id );
			}
			int[] anPrev = Enumerable.Repeat( -1, N ).ToArray();
			foreach( List<int> L in Packets.Values ) {
				List<int> S = L.OrderBy( id => Info[id][1] ).ToList();
				for( int i = 1; i < S.Count; i++ ) anPrev[S[i]] = S[i - 1];
			}
			List<int>[] ByVert = new List<int>[MaxV + 1];
			for( int id = 0; id < N; id++ ) foreach( int v in F0[id] ) { if( ByVert[v] == null ) ByVert[v] = new List<int>(); ByVert[v].Add( id ); }
			bool[] abPlaced = new bool[N];
			List<int> Out = new List<int>();
			int nNext = Lo;
			Action<int> Place = null;
			Place = id => {
				if( abPlaced[id] ) return;
				if( anPrev[id] >= 0 ) Place( anPrev[id] );
				abPlaced[id] = true;
				Out.Add( id );
			};
			while( nNext <= MaxV ) {
				bool bDone = false;
				foreach( int c in ByVert[nNext] ) {
					if( abPlaced[c] ) continue;
					// (the faces before it in its packet bring nothing in)
					bool bOK = true;
					for( int p = anPrev[c]; p >= 0 && !abPlaced[p] && bOK; p = anPrev[p] ) if( F0[p].Any( v => v >= nNext ) ) bOK = false;
					if( !bOK ) continue;
					int[] f = F0[c];
					int nTurn = -1, nNew = f.Count( v => v >= nNext );
					for( int t = 0; t < 3 && nTurn < 0; t++ ) {
						int r = RotFix[c] >= 0 ? RotFix[c] : (Rot[c] + t) % 3;
						int n = nNext;
						bool b = true;
						for( int k = 0; k < 3; k++ ) { int v = f[(r + k) % 3]; if( v >= nNext ) { if( v != n ) { b = false; break; } n++; } }
						if( b ) nTurn = r;
						if( RotFix[c] >= 0 ) break;
					}
					if( nTurn < 0 ) continue;
					Rot[c] = nTurn;
					Place( c );
					nNext += nNew;
					bDone = true;
					break;
				}
				if( !bDone ) return null;
			}
			for( int id = 0; id < N; id++ ) Place( id );
			return Out.ToArray();
		}

		// A first order by runs: the collision packets' faces in their packets' orders, a packet gone on with as long as its
		// next face brings in the next vertex or none; then, by nPolicy, 1: a face that brings none in before one that brings
		// the next vertex in, 2: the other way round, 3: whichever lies first in the collision data; 0: the packets one after
		// the other as the collision data has them, where that is a valid order...
		int[] _RunOrder( int[] Rot, int nPolicy ) {
			List<List<int>> Chains = new List<List<int>>();
			foreach( var g in Enumerable.Range( 0, N ).GroupBy( id => Info[id] == null ? -1 - id : Info[id][0] ) ) Chains.Add( g.OrderBy( id => Info[id] == null ? 0 : Info[id][1] ).ToList() );
			Func<int, int> Key = id => Info[id] == null ? 0x40000000 + id : Info[id][1];
			Chains = Chains.OrderBy( c => Key( c[0] ) ).ToList();
			int[] At = new int[Chains.Count];
			List<int> Out = new List<int>();
			int nNext = Lo, nCur = -1;
			int[] anTurn = new int[Chains.Count];
			// (0: its head can't go now; 1: brings no vertex in; 2: brings the next in, turned anTurn)
			Func<int, int> Allowed = c => {
				if( At[c] >= Chains[c].Count ) return 0;
				int id = Chains[c][At[c]];
				int[] f = F0[id];
				int nNew = 0;
				for( int k = 0; k < 3; k++ ) if( f[k] >= nNext ) nNew++;
				if( nNew == 0 ) { anTurn[c] = Rot[id]; return 1; }
				for( int t = 0; t < 3; t++ ) {
					int r = RotFix[id] >= 0 ? RotFix[id] : (Rot[id] + t) % 3;
					int n = nNext;
					bool b = true;
					for( int k = 0; k < 3; k++ ) { int v = f[(r + k) % 3]; if( v >= nNext ) { if( v != n ) { b = false; break; } n++; } }
					if( b ) { anTurn[c] = r; return 2; }
					if( RotFix[id] >= 0 ) break;
				}
				return 0;
			};
			while( Out.Count < N ) {
				int nPick = -1;
				if( nPolicy == 0 ) {
					nPick = nCur >= 0 && At[nCur] < Chains[nCur].Count ? nCur : Enumerable.Range( 0, Chains.Count ).FirstOrDefault( c => At[c] < Chains[c].Count );
					if( Allowed( nPick ) == 0 ) return null;
				} else if( nCur >= 0 && Allowed( nCur ) != 0 ) {
					nPick = nCur;
				} else {
					int nBestKind = 0;
					for( int c = 0; c < Chains.Count; c++ ) {
						int k = Allowed( c );
						if( k == 0 ) continue;
						int nKind = nPolicy == 1 ? (k == 1 ? 2 : 1) : nPolicy == 2 ? k : 1;
						if( nKind > nBestKind ) { nBestKind = nKind; nPick = c; }		// (the chains are in the collision data's order)
					}
					if( nPick < 0 ) return null;
				}
				int nKindP = Allowed( nPick );
				int idP = Chains[nPick][At[nPick]++];
				Rot[idP] = anTurn[nPick];
				if( nKindP == 2 ) nNext += F0[idP].Count( v => v >= nNext );
				Out.Add( idP );
				nCur = nPick;
			}
			return Out.ToArray();
		}

		// Whether an experiment leaves only what the compiled list has: its strips, cut as SplitUpStripsAndOptimize cuts
		// them, each a compiled strip or, under 12 faces, made of faces the compiled list left unstripped...
		List<int> _Added = new List<int>();
		IntBuf _PieceF = new IntBuf();
		int[] _PieceI = new int[256];
		// (the compiled strip a piece's indices are, or -1: kept with the piece by its first face's turn, where no other turn matters)
		int _TargetOf( SPiece p ) {
			int nTurn = 0;
			if( !p.Sens ) {
				nTurn = Sim.FirstTurn( p );
				if( p.Target == null ) p.Target = new[] { -2, -2, -2, -2, -2, -2, -2, -2 };
				else if( p.Target[nTurn] != -2 ) return p.Target[nTurn];
			}
			_PieceF.Count = 0;
			Sim.Faces( p, _PieceF );
			if( _PieceI.Length < p.Count + 3 ) _PieceI = new int[p.Count * 2 + 3];
			bool bSens;
			int n = StripSim.IndicesTo( _PieceF, _PieceI, out bSens ), j;
			ulong h = 1469598103934665603UL;
			for( int i = 0; i < n; i++ ) { h ^= (ulong)(uint)_PieceI[i]; h *= 1099511628211UL; }
			if( !TIdx.TryGetValue( h ^ (ulong)n * 0x9E3779B97F4A7C15UL, out j ) ) j = -1;
			if( bSens ) p.Sens = true; else p.Target[nTurn] = j;
			return j;
		}
		// (InTemp: the list faces committed so far; bApply: add this experiment's to them)
		// (in a run faces are only committed: an experiment that would do does until the ties are read another way, and one that waits for a face does not
		// while that face is not committed.  Where no hidden face can be read into its strips the answer is kept (--noconskeep); with AnnealAim's starts
		// (_LearnLater) only while a second face is waited for too, or none is)
		public static bool ConsKeep = true;
		static int s_nConsRun;
		int m_nConsDeep;
		bool m_bConsLearnt;
		bool _Cons( SExp x, int[] Ord, bool[] InTemp, bool bApply ) {
			if( x.AskRun == s_nConsRun && x.AskPred == ListPred && m_nConsDeep == 0 ) {
				if( x.Ask == 1 ) { if( !bApply ) return true; }
				else if( x.Ask == 2 && (x.Q0 < 0 || !InTemp[x.Q0]) && (x.Q1 < 0 || (!InTemp[x.Q1] && !InTemp[x.Q2])) ) return false;
			}
			if( m_bHidOwn && !m_bInCons ) return _ConsOwn( x, Ord, InTemp, bApply );
			if( m_nConsDeep == 0 ) m_bConsLearnt = false;
			int[][] PredIn = ListPred;
			int nQ0 = -1, nQ1 = -1, nQ2 = -1;
			bool bKeep = ConsKeep && m_nConsDeep == 0;
			_Added.Clear();
			bool bOK = true;
			foreach( SPiece p in Sim.Pieces( x ) ) {
				if( p.Count < StripSim.MinStrip ) {
					int[] G = p.G;
					for( int i = 0; i < G.Length && bOK; i++ ) {
						int id = G[i];
						if( id < 0 ) { i += 2; continue; }
						if( id >= NList ) { bOK = false; break; }
						// (the faces RemoveSmallStrips must meet before this one, for the list to come out in its order)
						foreach( int q in ListPred[id] ) if( !InTemp[q] ) { bOK = false; nQ0 = q; break; }
						if( !bOK && bKeep && m_bAim && AnnealOwed ) bKeep = _LaterWaits( p, InTemp, out nQ1, out nQ2 );
						if( !bOK && HiddenLearn && (m_bHidOwn ? _LearnOwn( p, Ord, InTemp ) || _LearnOther( x, p, Ord, InTemp ) || _LearnLater( p, Ord, InTemp ) : _LearnHidden( Sim.Faces( p ), Ord, InTemp )) ) {
							// (the ties read again with a hidden face: the experiment from the start)
							foreach( int a in _Added ) InTemp[a] = false;
							m_bConsLearnt = true;
							m_nConsDeep++;
							try { return _Cons( x, Ord, InTemp, bApply ); } finally { m_nConsDeep--; }
						}
						if( bOK ) { InTemp[id] = true; _Added.Add( id ); }
					}
					if( bOK && m_Owed != null ) _OwedKept( p );
				} else {
					int j = _TargetOf( p );
					if( j < 0 ) bOK = false;
					else if( StripPred != null ) {
						// (the strips that must be committed before this one, for the strips to come out in their order)
						foreach( int q in StripPred[j] ) if( !InTemp[N + q] ) { bOK = false; nQ0 = N + q; break; }
						if( bOK ) { InTemp[N + j] = true; _Added.Add( N + j ); }
					}
				}
				if( !bOK ) break;
			}
			if( !bOK || !bApply ) foreach( int id in _Added ) InTemp[id] = false;
			if( bKeep && !m_bConsLearnt && x.Fake != 2 ) {
				if( x.Fake == 0 ) { x.Fake = 1; foreach( SPiece p in Sim.Pieces( x ) ) if( p.Count < StripSim.MinStrip ) foreach( int g in p.G ) if( g < 0 ) x.Fake = 2; }
				if( x.Fake == 1 ) { x.AskRun = s_nConsRun; x.AskPred = PredIn; x.Ask = (sbyte)(bOK ? 1 : 2); x.Q0 = nQ0; x.Q1 = nQ1; x.Q2 = nQ2; }
			}
			return bOK;
		}

		// RemoveSmallStrips takes, each time, the first face of the most vertex-cache hits: so the compiled list's order says,
		// of each of its faces, which others must have come before it among the small strips' faces (those it tied with when
		// they were taken)...
		Dictionary<ulong, int> TIdx = new Dictionary<ulong, int>();
		List<int>[] StripPred;
		// The strips' order: from a run whose every round was right but whose strips came out in another order than the compiled
		// one, which of them must be committed before which (StripSim.OrderConstraints).  False when no order of commits can do it...
		bool _StripOrder( int[] Ord, int[] Rot ) {
			Sim.Init( _FV( Ord, Rot ), N, MaxVS, Ord );
			while( Sim.Round() ) { }
			Sim.Finish();
			if( Sim.BigPieces.Count != TStrips.Count ) return false;
			int[] anAt = Enumerable.Repeat( -1, TStrips.Count ).ToArray();		// (a compiled strip's place in BigPieces)
			int[] anIs = new int[TStrips.Count];
			for( int i = 0; i < Sim.BigPieces.Count; i++ ) {
				int j;
				if( !TIdx.TryGetValue( _Hash( StripSim.Indices( Sim.BigPieces[i] ) ), out j ) || anAt[j] >= 0 ) return false;
				anAt[j] = i;
				anIs[i] = j;
			}
			List<int[]> Pairs = Sim.OrderConstraints( anAt );
			if( Pairs == null ) return false;
			List<int>[] P = new List<int>[TStrips.Count];
			for( int j = 0; j < P.Length; j++ ) P[j] = new List<int>();
			bool bNew = false;
			foreach( int[] pr in Pairs ) {
				P[anIs[pr[1]]].Add( anIs[pr[0]] );
				if( pr[0] > pr[1] ) bNew = true;		// (this run had them the other way round)
			}
			StripPred = P;
#if LMTOOLS
			if( Diag ) Console.WriteLine( "    inv: strips' order: committed as compiled strips {0}; to come before: {1}", string.Join( " ", anIs ), string.Join( " ", Pairs.Select( pr => anIs[pr[0]] + "<" + anIs[pr[1]] ) ) );
			if( Diag ) Console.WriteLine( "    inv: strips' order: out as compiled strips {0}; list out as {1}", string.Join( " ", Sim.OutStrips.Select( o => { int j; return TIdx.TryGetValue( _Hash( o ), out j ) ? j.ToString() : "?"; } ) ), string.Join( " ", Sim.OutList.Select( q => Ord[q] ) ) );
#endif
			return bNew;
		}
		int[][] ListPred;
		int ListOdd, ListHidden;
		// A swap's "fake" degenerate face (nv0, nv1, nv0) in a small strip goes through RemoveSmallStrips like any other: it is
		// taken, its vertices go into the cache, and GenerateStrips leaves it out of the list.  So a compiled list can take a face
		// of fewer hits than a later one.  With HiddenSwap, such lists get the fewest hidden (a, b, a) faces, on edges of nearby
		// list faces, that make the order right, and the faces' ties are read with them in the cache...
		public static bool HiddenSwap = true;
		public static int HiddenMax = 6, HiddenWin = 16;
		// (from the cache before face nStart (Start, or empty), with aHid[i]: hidden (a, b) taken before face i: of faces nFrom to
		// nTo, the later faces, up to nGTo, of more hits than the one taken (or than a hidden one); P: the ties.  Snap: the cache
		// before each face, kept)...
		int _ListCheck( List<int[]>[] aHid, int nFrom, int nTo, int nGTo, List<int>[] P, int[] Start, int nStart, int[][] Snap ) {
			int nC = StripSim.CacheSize;
			int[] Cache = Start != null ? (int[])Start.Clone() : Enumerable.Repeat( -1, nC ).ToArray();
			nGTo = Math.Min( nGTo, NList - 1 );
			int nOdd = 0;
			for( int i = nStart; i < NList && i <= nTo; i++ ) {
				if( Snap != null ) Snap[i] = (int[])Cache.Clone();
				if( aHid != null && aHid[i] != null ) {
					foreach( int[] e in aHid[i] ) {
						if( i >= nFrom ) {
							int hh = (Array.IndexOf( Cache, e[0] ) >= 0 ? 2 : 0) + (Array.IndexOf( Cache, e[1] ) >= 0 ? 1 : 0);
							for( int g = i; g <= nGTo; g++ ) if( _Hits( Cache, FS[g] ) > hh ) { nOdd++; break; }
						}
						_CacheAdd( Cache, e[0] ); _CacheAdd( Cache, e[1] );
					}
				}
				if( i >= nFrom ) {
					int h = _Hits( Cache, FS[i] );
					for( int g = i + 1; g <= nGTo; g++ ) {
						int hg = _Hits( Cache, FS[g] );
						if( hg == h ) { if( P != null ) P[g].Add( i ); }
						else if( hg > h ) nOdd++;
					}
				}
				foreach( int v in FS[i] ) _CacheAdd( Cache, v );
			}
			return nOdd;
		}
		static int _Hits( int[] Cache, int[] f ) {
			int n = 0;
			foreach( int v in f ) if( Array.IndexOf( Cache, v ) >= 0 ) n++;
			return n;
		}
		static void _CacheAdd( int[] Cache, int v ) {
			if( Array.IndexOf( Cache, v ) >= 0 ) return;
			for( int k = Cache.Length - 2; k >= 0; k-- ) Cache[k + 1] = Cache[k];
			Cache[0] = v;
		}
		void _ListOrder() {
			ListPred = new int[NList][];
			List<int>[] P = new List<int>[NList];
			for( int i = 0; i < NList; i++ ) P[i] = new List<int>();
			List<int[]>[] aHid = null;
			int[][] Snap = new int[NList][];
			ListOdd = _ListCheck( null, 0, NList, NList, null, null, 0, null );
			if( HiddenSwap && ListOdd > 0 ) {
				aHid = new List<int[]>[NList];
				int nFrom = 0;
				List<List<int[]>> Alts = new List<List<int[]>>();		// (by hidden face taken: every (k, a, b) as good as it)
				for( int nTry = 0; nTry < HiddenMax; nTry++ ) {
					// (the first face taken while a later one had more hits; the cache before each face, as things stand)
					_ListCheck( aHid, NList, NList, NList, null, null, 0, Snap );
					int nBad = -1;
					for( int i = nFrom; i < NList && nBad < 0; i++ ) if( _ListCheck( aHid, i, i, NList, null, Snap[i], i, null ) > 0 ) nBad = i;
					if( nBad < 0 ) break;
					int nBestOdd = int.MaxValue, nBestK = -1;
					int[] BestE = null;
					List<int[]> Alt = new List<int[]>();
					int nLoK = Math.Max( nFrom, nBad - HiddenWin );
					int nTo = Math.Min( NList - 1, nBad + HiddenWin * 2 ), nGTo = nTo + HiddenWin * 2;
					for( int k = nBad; k >= nLoK; k-- ) {
						HashSet<long> Tried = new HashSet<long>();
						if( aHid[k] == null ) aHid[k] = new List<int[]>();
						for( int j = Math.Max( 0, k - HiddenWin ); j < NList && j <= k + HiddenWin; j++ ) {
							for( int c = 0; c < 3; c++ ) {
								for( int d = 0; d < 2; d++ ) {
									int a = FS[j][c], b = FS[j][(c + 1) % 3];
									if( d == 1 ) { int t = a; a = b; b = t; }
									if( !Tried.Add( ((long)a << 32) | (uint)b ) ) continue;
									aHid[k].Add( new[] { a, b } );
									int nOdd = _ListCheck( aHid, k, nTo, nGTo, null, Snap[k], k, null );
									aHid[k].RemoveAt( aHid[k].Count - 1 );
									if( nOdd < nBestOdd ) { nBestOdd = nOdd; nBestK = k; BestE = new[] { a, b }; Alt.Clear(); }
									if( nOdd == nBestOdd ) Alt.Add( new[] { k, a, b } );
								}
							}
						}
					}
					if( BestE == null ) break;
					// (taken only if it puts the first wrong face right)
					aHid[nBestK].Add( BestE );
					_ListCheck( aHid, NList, NList, NList, null, null, 0, Snap );
					if( _ListCheck( aHid, nBad, nBad, NList, null, Snap[nBad], nBad, null ) > 0 ) { aHid[nBestK].RemoveAt( aHid[nBestK].Count - 1 ); break; }
					ListHidden++;
					Alts.Add( Alt );
					nFrom = nBestK;
				}
				if( _ListCheck( aHid, 0, NList, NList, null, null, 0, null ) >= ListOdd ) { aHid = null; ListHidden = 0; }
				else {
					// (where a hidden face went, and which edge, is not known for sure: only the ties every placement as good as the
					// one taken agrees on are kept)
					_ListCheck( aHid, 0, NList, NList, P, null, 0, null );
					HashSet<long> Keep = new HashSet<long>();
					for( int g = 0; g < NList; g++ ) foreach( int q in P[g] ) Keep.Add( ((long)g << 32) | (uint)q );
					int nAt = 0;
					for( int k = 0; k < NList; k++ ) {
						if( aHid[k] == null ) continue;
						for( int x = 0; x < aHid[k].Count; x++, nAt++ ) {
							int[] Was = aHid[k][x];
							aHid[k].RemoveAt( x );
							foreach( int[] alt in Alts[nAt] ) {
								if( aHid[alt[0]] == null ) aHid[alt[0]] = new List<int[]>();
								int nIns = alt[0] == k ? x : aHid[alt[0]].Count;
								aHid[alt[0]].Insert( nIns, new[] { alt[1], alt[2] } );
								List<int>[] Q = new List<int>[NList];
								for( int i = 0; i < NList; i++ ) Q[i] = new List<int>();
								if( _ListCheck( aHid, 0, NList, NList, Q, null, 0, null ) == 0 ) {
									HashSet<long> Has = new HashSet<long>();
									for( int g = 0; g < NList; g++ ) foreach( int q in Q[g] ) Has.Add( ((long)g << 32) | (uint)q );
									Keep.IntersectWith( Has );
								}
								aHid[alt[0]].RemoveAt( nIns );
							}
							aHid[k].Insert( x, Was );
						}
					}
					for( int g = 0; g < NList; g++ ) P[g].RemoveAll( q => !Keep.Contains( ((long)g << 32) | (uint)q ) );
					for( int i = 0; i < NList; i++ ) ListPred[i] = P[i].ToArray();
					m_aHid = aHid;
					return;
				}
			}
			_ListCheck( aHid, 0, NList, NList, P, null, 0, null );
			for( int i = 0; i < NList; i++ ) ListPred[i] = P[i].ToArray();
			m_aHid = aHid;
		}

		// A list whose order has no face of fewer hits than a later one can still have had a swap's hidden face taken in it: one
		// that, its first corner counted twice, outdid the visible faces and put a vertex in the cache early (godt_stacdc: after
		// 143, the strip [145 144 (282,287,282) 146] gives 144 145 146, where the ties read without it want 144 before 145).  So
		// when an experiment's small strip holds a swap's face and its faces break the list's ties, that face is tried in the list
		// at each place among the strip's faces, and kept, with the ties read again, where it makes no face odd and the strip's
		// faces then keep the ties...
		public static bool HiddenLearn = true;
		public static int HiddenLearnMax = 16, HiddenLearnFull = 24, HiddenLearned;
		List<int[]>[] m_aHid;
		int m_nLearned, m_nFullTries;
		HashSet<long> m_LearnTried = new HashSet<long>();
		int[] _KeepAdd = new int[256];
		bool _PieceKeeps( IntBuf p, int[] Ord, bool[] InTemp ) {
			int[] Added = _KeepAdd.Length >= p.Count ? _KeepAdd : (_KeepAdd = new int[p.Count * 2]);
			int nAdded = 0;
			bool bOK = true;
			for( int i = 0; i < p.Count && bOK; i += 4 ) {
				if( p[i] < 0 ) continue;
				int id = Ord[p[i]];
				if( id >= NList ) { bOK = false; break; }
				foreach( int q in ListPred[id] ) if( !InTemp[q] ) { bOK = false; break; }
				if( bOK && !InTemp[id] ) { InTemp[id] = true; Added[nAdded++] = id; }
			}
			for( int i = 0; i < nAdded; i++ ) InTemp[Added[i]] = false;
			return bOK;
		}
		bool _LearnHidden( IntBuf p, int[] Ord, bool[] InTemp ) {
			if( m_nLearned >= HiddenLearnMax ) return false;
			int nLo = int.MaxValue, nHi = -1;
			List<int[]> Fakes = new List<int[]>();
			for( int i = 0; i < p.Count; i += 4 ) {
				if( p[i] < 0 ) { Fakes.Add( new[] { p[i + 1], p[i + 2] } ); continue; }
				int id = Ord[p[i]];
				if( id >= NList ) return false;
				nLo = Math.Min( nLo, id ); nHi = Math.Max( nHi, id );
			}
			if( Fakes.Count == 0 || nHi < 0 ) return false;
			// (only where every tie broken is with a face of the same strip: a hidden face there can't put the others right)
			{
				HashSet<int> InPiece = new HashSet<int>();
				for( int i = 0; i < p.Count; i += 4 ) if( p[i] >= 0 ) InPiece.Add( Ord[p[i]] );
				for( int i = 0; i < p.Count; i += 4 ) {
					if( p[i] < 0 ) continue;
					foreach( int q in ListPred[Ord[p[i]]] ) if( !InTemp[q] && !InPiece.Contains( q ) ) return false;
				}
			}
			if( m_nFullTries >= HiddenLearnFull ) return false;
			// (each place first by the ties near it, from the cache as it stands there; the whole list only where that holds)
			int[][] Snap = new int[NList][];
			_ListCheck( m_aHid, NList, NList, NList, null, null, 0, Snap );
			int nBase = -1;
			int[][] Was = ListPred;
			foreach( int[] e in Fakes ) {
				for( int k = nLo; k <= nHi && k < NList; k++ ) {
					long key = ((long)k << 40) ^ ((long)e[0] << 20) ^ (long)e[1];
					if( !m_LearnTried.Add( key ) ) continue;
					int nTo = Math.Min( NList - 1, nHi + HiddenWin ), nGTo = nHi + HiddenWin * 2;
					int nLocal0 = _ListCheck( m_aHid, k, nTo, nGTo, null, Snap[k], k, null );
					if( m_aHid == null ) m_aHid = new List<int[]>[NList];
					if( m_aHid[k] == null ) m_aHid[k] = new List<int[]>();
					m_aHid[k].Add( e );
					if( _ListCheck( m_aHid, k, nTo, nGTo, null, Snap[k], k, null ) > nLocal0 || m_nFullTries >= HiddenLearnFull ) { m_aHid[k].RemoveAt( m_aHid[k].Count - 1 ); continue; }
					m_nFullTries++;
					if( nBase < 0 ) {
						m_aHid[k].RemoveAt( m_aHid[k].Count - 1 );
						nBase = _ListCheck( m_aHid, 0, NList, NList, null, null, 0, null );
						m_aHid[k].Add( e );
					}
					List<int>[] Q = new List<int>[NList];
					for( int i = 0; i < NList; i++ ) Q[i] = new List<int>();
					int nOddK = _ListCheck( m_aHid, 0, NList, NList, Q, null, 0, null );
#if LMTOOLS
					if( Diag ) Console.WriteLine( "    learn: ({0},{1}) before {2}: odd {3} (was {4}){5}", e[0], e[1], k, nOddK, nBase, nOddK <= nBase ? "" : " no" );
#endif
					if( nOddK <= nBase ) {
						ListPred = Q.Select( L => L.ToArray() ).ToArray();
						if( _PieceKeeps( p, Ord, InTemp ) ) { m_nLearned++; HiddenLearned++; return true; }
#if LMTOOLS
						if( Diag ) Console.WriteLine( "    learn:   the strip's faces still break ties: {0}", string.Join( " ", Enumerable.Range( 0, p.Count / 4 ).Where( i => p[i * 4] >= 0 ).Select( i => Ord[p[i * 4]] + "<" + string.Join( ",", ListPred[Ord[p[i * 4]]].Where( q => !InTemp[q] ) ) ) ) );
#endif
						ListPred = Was;
					}
					m_aHid[k].RemoveAt( m_aHid[k].Count - 1 );
				}
			}
			return false;
		}

		// One order run: the first round that commits something the compiled list hasn't (Bad), or, every round right, how
		// far the output agrees (Bad = rounds + 1, Sub = places right), or Solved...
		class Res {
			public bool Solved;
			public int Bad, Sub, Rounds;
			public int Off = -1;				// (WideSearch: at the wrong round, the experiments in the way of the best right one, as _Winner counts them; 1000 more: none right)
			public int[] StrRound;				// (by face: the round that put it in a strip)
			public List<int[]> Samples = new List<int[]>();		// (by round: the reset faces, in order)
			public List<int> WinFace = new List<int>(), WinExp = new List<int>();
			public bool Better( Res o ) { return Solved && !o.Solved || (!o.Solved && (Bad > o.Bad || (Bad == o.Bad && Sub > o.Sub))); }
		}
		Res _Eval( int[] Ord, int[] Rot, bool bRecord ) {
			Res R = new Res();
			if( m_bHidOwn ) _HidBase();
			int[] anFV = _FV( Ord, Rot );
			Sim.Init( anFV, N, MaxVS, Ord );
			if( bRecord ) R.StrRound = Enumerable.Repeat( int.MaxValue, N ).ToArray();
			bool[] InTemp = new bool[N + TStrips.Count];
			s_nConsRun++;
			int nRound = 0;
			while( true ) {
				bool bMore = Sim.Round();
				if( Sim.RoundBest >= 0 ) {
					SExp W = Sim.RoundWon;
					if( bRecord ) {
						R.Samples.Add( Sim.RoundFaces.Where( f => f >= 0 ).Select( f => Ord[f] ).ToArray() );
						int k = Sim.RoundBest / 6;
						R.WinFace.Add( R.Samples[nRound][k] );
						R.WinExp.Add( Sim.RoundBest % 6 );
						foreach( ushort id in W.F ) if( id != 0xffff ) R.StrRound[id] = nRound;
					}
					if( !_Cons( W, Ord, InTemp, true ) ) {
						if( m_bDrift ) {
							// (Drift's slope: the experiments that stand in the way of the round's best right one, or none right at all)
							float fCons = -1;
							int nAt = -1, nOff = 0;
							List<SExp> E = Sim.RoundOf;
							bool[] ab = new bool[E.Count];
							for( int i = 0; i < E.Count; i++ ) { ab[i] = E[i] != W && _Cons( E[i], Ord, InTemp, false ); if( ab[i] && E[i].Val > fCons ) { fCons = E[i].Val; nAt = i; } }
							for( int i = 0; i < E.Count; i++ ) if( !ab[i] && (E[i].Val > fCons || (E[i].Val == fCons && i < nAt)) ) nOff++;
							R.Off = nAt < 0 ? 1000 : nOff;
						}
						R.Bad = nRound; R.Rounds = nRound + 1;
						if( m_bOff ) {
							// (each reset face's best experiment, the first of the most: right or not)
							int nSmp = Sim.RoundExps.Count / 6;
							float fCons = -1;
							float[] afBest = new float[nSmp];
							bool[] abCons = new bool[nSmp];
							for( int k = 0; k < nSmp; k++ ) {
								int nB = k * 6;
								for( int j = 1; j < 6; j++ ) if( Sim.RoundValues[k * 6 + j] > Sim.RoundValues[nB] ) nB = k * 6 + j;
								afBest[k] = Sim.RoundValues[nB];
								abCons[k] = _Cons( Sim.RoundExps[nB], Ord, InTemp, false );
								if( abCons[k] && afBest[k] > fCons ) fCons = afBest[k];
							}
							bool bPast = false;
							R.Off = fCons < 0 ? 1000 : 0;
							for( int k = 0; k < nSmp; k++ ) {
								if( abCons[k] && afBest[k] == fCons ) bPast = true;
								if( !abCons[k] && (afBest[k] > fCons || (afBest[k] == fCons && !bPast)) ) R.Off++;
							}
						}
						return R;
					}
					nRound++;
				}
				if( !bMore ) break;
			}
			R.Rounds = nRound;
			Sim.Finish();
			// (the output against the compiled list: strips in order, then the list's faces in order)
			int nRight = 0;
			bool bAll = Sim.OutStrips.Count == TStrips.Count && Sim.OutList.Count == NList;
			for( int i = 0; i < Sim.OutStrips.Count && i < TStrips.Count; i++ ) {
				if( Sim.OutStrips[i].SequenceEqual( TStrips[i] ) ) nRight++; else bAll = false;
			}
			for( int i = 0; i < Sim.OutList.Count && i < NList; i++ ) {
				int p = Sim.OutList[i];
				if( anFV[p * 3] == FS[i][0] && anFV[p * 3 + 1] == FS[i][1] && anFV[p * 3 + 2] == FS[i][2] ) nRight++; else bAll = false;
			}
			R.Solved = bAll;
			R.Bad = nRound + 1;
			R.Sub = nRight;
			return R;
		}

		// What every face not yet in a strip would give as a reset point, at each round up to nUpTo...
		class Tab {
			public int[] Starts;
			public float[] BestVal;			// (by face; -1 for one in a strip)
			public bool[] BestCons;
			public int[] BestExp;
		}
		List<Tab> _Tables( int[] Ord, int[] Rot, int nUpTo ) {
			List<Tab> T = new List<Tab>();
			if( m_bHidOwn ) _HidBase();
			int[] anFV = _FV( Ord, Rot );
			Sim.Init( anFV, N, MaxVS, Ord );
			bool[] InTemp = new bool[N + TStrips.Count];
			s_nConsRun++;
			for( int nRound = 0; nRound <= nUpTo; nRound++ ) {
				Tab t = new Tab { Starts = Sim.PeekStarts(), BestVal = new float[N], BestCons = new bool[N], BestExp = new int[N] };
				for( int p = 0; p < N; p++ ) {
					int id = Ord[p];
					if( Sim.StripId[p] >= 0 ) { t.BestVal[id] = -1; continue; }
					int nBest;
					SExp x = Sim.BestExperiment( p, out nBest );
					t.BestVal[id] = x.Val;
					t.BestExp[id] = nBest;
					t.BestCons[id] = _Cons( x, Ord, InTemp, false );
				}
				T.Add( t );
				bool bMore = Sim.Round();
				if( Sim.RoundBest >= 0 ) _Cons( Sim.RoundWon, Ord, InTemp, true );
				if( !bMore && nRound < nUpTo ) break;
			}
			return T;
		}

		// The reset faces a round would get from an order, by the rounds its faces went into strips in...
		List<int> _Smp = new List<int>();
		List<int> _SamplesOf( int[] Ord, int[] StrRound, int nRound, int[] Starts ) {
			_Smp.Clear();
			for( int k = 0; k < Starts.Length; k++ ) {
				int nStart = Starts[k];
				if( nRound == 0 && k == 0 ) {
					// (FindStartPoint: the first face of the most open edges)
					int nBestCtr = -1, nBest = -1;
					for( int i = 0; i < N; i++ ) if( Bnd[Ord[i]] > nBestCtr ) { nBestCtr = Bnd[Ord[i]]; nBest = i; }
					Sim.Scan += N;
					nStart = nBestCtr == 0 ? 0 : nBest;
				}
				int n = nStart, nFound = -1;
				do {
					Sim.Scan++;
					if( StrRound[Ord[n]] >= nRound ) { nFound = Ord[n]; break; }
					if( ++n >= N ) n = 0;
				} while( n != nStart );
				if( nFound < 0 ) break;
				if( !_Smp.Contains( nFound ) ) _Smp.Add( nFound );
			}
			return _Smp;
		}

		// (the winner of a round's reset faces by a table: its face, and how many faces stand in a right one's way)
		int _Winner( List<int> Smp, Tab t, out bool bCons, out int nOff ) {
			double fBest = 0;
			int nWin = -1;
			float fCons = -1;
			foreach( int id in Smp ) {
				if( t.BestVal[id] > fBest ) { fBest = t.BestVal[id]; nWin = id; }
				if( t.BestCons[id] && t.BestVal[id] > fCons ) fCons = t.BestVal[id];
			}
			bCons = nWin >= 0 && t.BestCons[nWin];
			nOff = 0;
			if( !bCons ) {
				// (in the way of the best right one: wrong ones worth more, or as much and tried before it)
				bool bPast = false;
				foreach( int id in Smp ) {
					if( t.BestCons[id] && t.BestVal[id] == fCons ) bPast = true;
					if( !t.BestCons[id] && (t.BestVal[id] > fCons || (t.BestVal[id] == fCons && !bPast)) ) nOff++;
				}
				if( fCons < 0 ) nOff += 1000;
			}
			return nWin;
		}

		List<int[]> _Out( int[] Ord, int[] Rot ) {
			int[] a = _FV( Ord, Rot );
			List<int[]> L = new List<int[]>();
			for( int i = 0; i < N; i++ ) L.Add( new[] { a[i * 3], a[i * 3 + 1], a[i * 3 + 2] } );
			return L;
		}

		static int[] _Move( int[] Ord, int a, int b ) {
			int[] New = (int[])Ord.Clone();
			int x = Ord[a];
			if( a < b ) Array.Copy( Ord, a + 1, New, a, b - a ); else Array.Copy( Ord, b, New, b + 1, a - b );
			New[b] = x;
			return New;
		}

		void _Dump( int[] Ord, int[] Rot, Res R ) {
			Console.WriteLine( "    inv: order: {0}", string.Join( " ", Ord.Select( id => id + "r" + Rot[id] ) ) );
			for( int q = 0; q < R.Samples.Count; q++ ) Console.WriteLine( "    inv:   round {0}: reset faces {1}, committed from {2} exp {3}: {4}{5}", q, string.Join( ",", R.Samples[q] ), R.WinFace[q], R.WinExp[q], string.Join( ",", Enumerable.Range( 0, N ).Where( id => R.StrRound[id] == q ) ), q == R.Bad ? "  WRONG" : "" );
		}

#if LMTOOLS
		// (lab: an order's rounds, each committed experiment's strips as compiled ids, a swap's fake face as *a.b; and the
		// faces left after the first round that is wrong, by place)...
		void _DumpLast( int[] Ord, int[] Rot ) {
			Res R = _Eval( Ord, Rot, true );
			Console.WriteLine( "    invlast: order: {0}", string.Join( " ", Ord.Select( id => id.ToString() ) ) );
			Sim.Init( _FV( Ord, Rot ), N, MaxVS );
			for( int q = 0; q <= R.Bad && q < R.Rounds; q++ ) {
				Sim.KeepAll = true;
				bool bMore = Sim.Round();
				Sim.KeepAll = false;
				if( Sim.RoundBest < 0 ) break;
				List<string> L = new List<string>();
				foreach( SStrip s in Sim.Strips( Sim.RoundWon ) ) {
					List<string> F = new List<string>();
					for( int i = 0; i < s.F.Count; i += 4 ) F.Add( s.F[i] >= 0 ? Ord[s.F[i]].ToString() : "*" + s.F[i + 1] + "." + s.F[i + 2] );
					L.Add( "[" + string.Join( " ", F ) + "]" );
				}
				Console.WriteLine( "    invlast: round {0}{1}: reset {2}: {3}", q, q == R.Bad ? " WRONG" : "", string.Join( ",", R.Samples[q] ), string.Join( " ", L ) );
				if( q == R.Bad ) {
					for( int e = 0; e < Sim.RoundExps.Count; e++ ) {
						List<string> L2 = new List<string>();
						foreach( SStrip s in Sim.Strips( Sim.RoundExps[e] ) ) {
							List<string> F = new List<string>();
							for( int i = 0; i < s.F.Count; i += 4 ) F.Add( s.F[i] >= 0 ? Ord[s.F[i]].ToString() : "*" + s.F[i + 1] + "." + s.F[i + 2] );
							L2.Add( "[" + string.Join( " ", F ) + "]" );
						}
						Console.WriteLine( "    invlast:   exp {0} ({1:0.###}): {2}", e, Sim.RoundValues.Count > e ? Sim.RoundValues[e] : -1, string.Join( " ", L2 ) );
					}
				}
				if( !bMore ) break;
			}
		}
#endif

#if LMTOOLS
		// (lab, UNPASM_INVSTARTFILE: from an order towards the art's, by the search's own moves: each round, the first single move
		// (a face put after or before its neighbour in the art's order, or at its place there, alone, dragged or rebuilt; or turned
		// as in the art) that gets the order further; where none does, the first face not at its art place put there)...
		int[] m_ArtOrd, m_ArtRot;
		int _ArtOff( int[] anPos, int[] R ) {
			int n = 0;
			for( int i = 1; i < N; i++ ) if( anPos[m_ArtOrd[i]] != anPos[m_ArtOrd[i - 1]] + 1 ) n++;
			for( int f = 0; f < N; f++ ) if( R[f] != m_ArtRot[f] ) n++;
			return n;
		}
		bool _ArtReplay( int[] Ord0, int[] Rot0, List<int[]> Ops, bool bPrint ) {
			int[] O = (int[])Ord0.Clone(), R = (int[])Rot0.Clone();
			if( !_Valid( O, R ) ) return false;
			m_bOff = true;
			Res Cur = bPrint ? _Eval( O, R, true ) : null;
			foreach( int[] op in Ops ) {
				int f = op[0], nKind = op[1], i = op[2];
				int[] anPos = new int[N];
				for( int q = 0; q < N; q++ ) anPos[O[q]] = q;
				_Intro( O );
				int[] anIntroWas = (int[])_IntroN.Clone();
				int[] New, NewRot = (int[])R.Clone();
				string sKind;
				int a = anPos[f], b = a;
				if( nKind == 3 ) {
					New = O; NewRot[f] = m_ArtRot[f];
					if( !_Valid( New, NewRot ) ) return false;
					sKind = "turned";
				} else {
					if( nKind == 0 ) { if( i == 0 ) b = 0; else { int p = anPos[m_ArtOrd[i - 1]]; b = p < a ? p + 1 : p; } }
					else if( nKind == 1 ) { if( i == N - 1 ) b = N - 1; else { int q = anPos[m_ArtOrd[i + 1]]; b = q > a ? q - 1 : q; } }
					else b = i;
					if( a == b ) continue;
					New = _Move( O, a, b );
					if( _Valid( New, NewRot ) ) sKind = "alone";
					else {
						NewRot = new int[N];
						New = _Shift( O, a, b, R, NewRot );
						if( New != null ) sKind = "dragged";
						else { New = _IntroMove( O, a, b, R, NewRot ); sKind = "rebuilt"; }
					}
					if( New == null ) return false;
				}
				if( bPrint ) {
					Res Rn = _Eval( New, NewRot, true );
					_Intro( New );
					List<Tab> T = Cur.Bad <= Cur.Rounds ? _Tables( O, R, Cur.Bad ) : null;
					string sNear = "";
					if( T != null && T.Count > Cur.Bad ) {
						// (how far its new place is from the nearest reset start of the wrong round, and from the nearest reset face)
						int nS = T[Cur.Bad].Starts.Min( st => Math.Abs( st - b ) );
						int nF = _SamplesOf( O, Cur.StrRound, Cur.Bad, T[Cur.Bad].Starts ).Min( id => Math.Abs( anPos[id] - b ) );
						sNear = string.Format( "; {0} from a reset start, {1} from a reset face; the tables: {2}", nS, nF, T[Cur.Bad].BestCons[f] ? "it would do" : "it would not do" );
					}
					Console.WriteLine( "    artwalk:   needed: face {0} ({1}brings {2} in, then {3}) {4} -> {5} of {6} {7}: round {8} -> {9}{10}{11}", f, Info[f] == null ? "no collision triangle, " : "", anIntroWas[f], _IntroN[f], a, Array.IndexOf( New, f ), N, sKind, Cur.Bad, Rn.Bad, Rn.Solved ? " SOLVED" : "", sNear + "; in the way " + Cur.Off + " -> " + Rn.Off );
					Cur = Rn;
				}
				O = New; R = NewRot;
			}
			return _Eval( O, R, false ).Solved;
		}
		void _ArtWalk( int[] Ord0, int[] Rot0, string sFrom ) {
			int[] O = (int[])Ord0.Clone(), R = (int[])Rot0.Clone();
			if( !_Valid( O, R ) ) return;
			Res Cur = _Eval( O, R, true );
			int nSteps = 0, nRaise = 0, nWalk = 0, nEv = 0, nSame = 0;
			List<int[]> Ops = new List<int[]>();
			{
				int[] anP = new int[N];
				for( int i = 0; i < N; i++ ) anP[O[i]] = i;
				Console.WriteLine( "    artwalk: from {0}: round {1} of {2}; {3} faces at another turn than the art's, {4} not after their art neighbour, {5} not at their art place", sFrom, Cur.Bad, Cur.Rounds,
					Enumerable.Range( 0, N ).Count( f => R[f] != m_ArtRot[f] ), Enumerable.Range( 1, N - 1 ).Count( i => anP[m_ArtOrd[i]] != anP[m_ArtOrd[i - 1]] + 1 ), Enumerable.Range( 0, N ).Count( i => O[i] != m_ArtOrd[i] ) );
			}
			while( !Cur.Solved && nSteps < 4 * N ) {
				int[] anPos = new int[N];
				for( int i = 0; i < N; i++ ) anPos[O[i]] = i;
				_Intro( O );
				int[] anIntroWas = (int[])_IntroN.Clone();
				bool bRaised = false;
				int[] PlO = null, PlR = null, PlOp = null;
				Res PlRes = null;
				string sPl = "";
				for( int i = 0; i < N && !bRaised; i++ ) {
					int f = m_ArtOrd[i];
					for( int nKind = 0; nKind < 4 && !bRaised; nKind++ ) {
						int[] New = null, NewRot = (int[])R.Clone();
						string sKind = "";
						int a = anPos[f], b = a;
						if( nKind == 3 ) {
							if( R[f] == m_ArtRot[f] ) continue;
							New = O; NewRot[f] = m_ArtRot[f];
							if( !_Valid( New, NewRot ) || NewRot[f] != m_ArtRot[f] ) continue;
							sKind = "turned";
						} else {
							if( nKind == 0 ) { if( i == 0 ) b = 0; else { int p = anPos[m_ArtOrd[i - 1]]; if( p == a - 1 ) continue; b = p < a ? p + 1 : p; } }
							else if( nKind == 1 ) { if( i == N - 1 ) b = N - 1; else { int q = anPos[m_ArtOrd[i + 1]]; if( q == a + 1 ) continue; b = q > a ? q - 1 : q; } }
							else b = i;
							if( a == b ) continue;
							New = _Move( O, a, b );
							if( _Valid( New, NewRot ) ) sKind = "alone";
							else {
								NewRot = new int[N];
								New = _Shift( O, a, b, R, NewRot );
								if( New != null ) sKind = "dragged";
								else { New = _IntroMove( O, a, b, R, NewRot ); sKind = "rebuilt"; }
							}
							if( New == null ) continue;
							sKind += nKind == 0 ? ", after its art neighbour" : nKind == 1 ? ", before its art neighbour" : ", to its art place";
						}
						Res Rn = _Eval( New, NewRot, true );
						nEv++;
						if( !Rn.Solved && Rn.Bad == Cur.Bad && PlO == null && nKind != 2 ) {
							// (as far, and nearer the art's: taken where no single move gets further)
							int[] anQ = new int[N];
							for( int q = 0; q < N; q++ ) anQ[New[q]] = q;
							if( _ArtOff( anQ, NewRot ) < _ArtOff( anPos, R ) ) { PlO = New; PlR = NewRot; PlRes = Rn; sPl = "face " + f + " " + a + " -> " + Array.IndexOf( New, f ) + " " + sKind; PlOp = new[] { f, nKind, i }; }
						}
						if( Rn.Solved || Rn.Bad > Cur.Bad ) {
							_Intro( New );
							Console.WriteLine( "    artwalk:   single: face {0} ({1}brings {2} in, then {3}; round it went in {4}) {5} -> {6} of {7} {8}: round {9} -> {10}{11}", f, Info[f] == null ? "no collision triangle, " : "", anIntroWas[f], _IntroN[f], Cur.StrRound[f] == int.MaxValue ? "-" : Cur.StrRound[f].ToString(), a, Array.IndexOf( New, f ), N, sKind, Cur.Bad, Rn.Bad, Rn.Solved ? " SOLVED" : "" );
							O = New; R = NewRot; Cur = Rn; bRaised = true; nRaise++;
							Ops.Add( new[] { f, nKind, i } );
						}
					}
				}
				nSteps++;
				if( bRaised ) continue;
				if( PlO != null ) { O = PlO; R = PlR; Cur = PlRes; nSame++; Ops.Add( PlOp ); continue; }
				int k = 0;
				while( k < N && O[k] == m_ArtOrd[k] ) k++;
				if( k == N ) {
					// (the art's order, other turns)
					int[] RA = (int[])m_ArtRot.Clone();
					Res Ra = _Eval( O, RA, true );
					Console.WriteLine( "    artwalk:   the art's order reached, turns not: round {0} of {1}; with the art's turns: {2}", Cur.Bad, Cur.Rounds, Ra.Solved ? "solved" : "round " + Ra.Bad );
					break;
				}
				int g = m_ArtOrd[k];
				int[] W = _Move( O, anPos[g], k ), WR = (int[])R.Clone();
				WR[g] = m_ArtRot[g];
				if( !_Valid( W, WR ) ) { Console.WriteLine( "    artwalk:   step not valid: face {0} to {1}", g, k ); break; }
				Res Rw = _Eval( W, WR, true );
				nEv++;
				Console.WriteLine( "    artwalk:   step: face {0} (brings {1} in) {2} -> {3}{4}: round {5} -> {6}{7}", g, anIntroWas[g], anPos[g], k, WR[g] != R[g] ? ", turned" : "", Cur.Bad, Rw.Bad, Rw.Solved ? " SOLVED" : "" );
				O = W; R = WR; Cur = Rw; nWalk++;
			}
			Console.WriteLine( "    artwalk: {0}: {1} single moves that got further, {4} that got as far and nearer the art's, {2} steps to the art's places; {3} runs", Cur.Solved ? "solved" : "not solved (round " + Cur.Bad + " of " + Cur.Rounds + ")", nRaise, nWalk, nEv, nSame );
			// (the moves made, played again from the start without each in turn: those the others solve the list without left out)
			if( Cur.Solved && nWalk == 0 && Ops.Count > 0 ) {
				for( int nDrop = Ops.Count - 1; nDrop >= 0; nDrop-- ) {
					List<int[]> Tr = Ops.Where( ( o, n ) => n != nDrop ).ToList();
					if( _ArtReplay( Ord0, Rot0, Tr, false ) ) Ops = Tr;
				}
				Console.WriteLine( "    artwalk: the moves needed, the others left out: {0}", Ops.Count );
				_ArtReplay( Ord0, Rot0, Ops, true );
			}
		}
#endif

		// A face moved to another place with the faces it can't pass: going earlier, those in between that must stay before
		// it (earlier in its packet, or bringing in a vertex it has, or bringing in a vertex before one it brings in), and
		// those the same holds for in turn; going later, those that must stay after it.  The order stays valid...
		int[] _IntroLo, _IntroN;		// (by face, for the order _Intro last saw: the first vertex it brings in, and how many)
		void _Intro( int[] Ord ) {
			if( _IntroLo == null ) { _IntroLo = new int[N]; _IntroN = new int[N]; }
			_nSeen++;
			for( int i = 0; i < N; i++ ) {
				int id = Ord[i];
				int nLow = int.MaxValue, n = 0;
				foreach( int v in F0[id] ) if( v >= Lo && _Seen[v] != _nSeen ) { _Seen[v] = _nSeen; n++; if( v < nLow ) nLow = v; }
				_IntroLo[id] = n > 0 ? nLow : -1;
				_IntroN[id] = n;
			}
		}
		// (off as built: on the 58 meshes wrong only in a sum, t13\sums.txt, 27 lists were gone through, 11 with one order that gives
		// the list and none that gives the sum too; lmtools meshes --exhaust <faces> turns it on)
		public static int ExhMaxFaces = 0, ExhMaxLeaves = 150000, ExhMaxMs = 6000, Exhausted;
		// Every order that keeps each packet's order and brings the vertices in in index order, each run through the stripper;
		// those that give the compiled strips and list go to SolO / SolR (64 at most).  bWhole: none left untried...
		void _Exhaust( List<int[]> SolO, List<int[]> SolR, out bool bWhole, out long nLeavesOut ) {
			List<List<int>> Chains = new List<List<int>>();
			int nFree = -1;
#if LMTOOLS
			if( !int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_EXHFREE" ), out nFree ) ) nFree = -1;
#endif
			foreach( var g in Enumerable.Range( 0, N ).GroupBy( id => Info[id] == null || id == nFree ? -1 - id : Info[id][0] ) ) Chains.Add( g.OrderBy( id => Info[id] == null ? 0 : Info[id][1] ).ToList() );
			int[] At = new int[Chains.Count], O = new int[N];
			bool[] abSeen = new bool[MaxV + 2];
			int[][] InfoKeep = Info;
			if( nFree >= 0 ) { Info = (int[][])Info.Clone(); Info[nFree] = null; }
			long nLeaves = 0, nNodes = 0;
			bool bCut = false;
			System.Diagnostics.Stopwatch W = System.Diagnostics.Stopwatch.StartNew();
			Action<int, int> Rec = null;
			Rec = ( n, nNext ) => {
				if( bCut ) return;
				if( n == N ) {
					nLeaves++;
					int[] R2 = RotFix.Select( r => Math.Max( r, 0 ) ).ToArray();
					if( !_Valid( O, R2 ) ) return;
					if( _Eval( O, R2, false ).Solved ) {
						SolO.Add( (int[])O.Clone() ); SolR.Add( R2 );
						if( nFree >= 0 ) Console.WriteLine( "    exhfree: {0}", string.Join( " ", O ) );
						if( SolO.Count >= (nFree >= 0 ? 100000 : 64) ) bCut = true;
					}
					if( nLeaves >= ExhMaxLeaves || (ClockCaps && W.ElapsedMilliseconds > ExhMaxMs) ) bCut = true;
					return;
				}
				if( ++nNodes > ExhMaxLeaves * 20L ) { bCut = true; return; }
				for( int c = 0; c < Chains.Count && !bCut; c++ ) {
					if( At[c] >= Chains[c].Count ) continue;
					int id = Chains[c][At[c]];
					int[] f = F0[id];
					// (the vertices it would bring in must be the next ones)
					int nNew = 0, nLow = int.MaxValue, nHigh = -1;
					for( int k = 0; k < 3; k++ ) if( f[k] >= Lo && !abSeen[f[k]] ) { nNew++; if( f[k] < nLow ) nLow = f[k]; if( f[k] > nHigh ) nHigh = f[k]; }
					if( nNew > 0 && (nLow != nNext || nHigh != nNext + nNew - 1) ) continue;
					for( int k = 0; k < 3; k++ ) if( f[k] >= Lo && !abSeen[f[k]] ) { abSeen[f[k]] = true; }
					O[n] = id;
					At[c]++;
					Rec( n + 1, nNext + nNew );
					At[c]--;
					for( int k = 0; k < 3; k++ ) if( f[k] >= nNext && f[k] >= Lo ) abSeen[f[k]] = false;
				}
			};
			Rec( 0, Lo );
			Info = InfoKeep;
			bWhole = !bCut;
			nLeavesOut = nLeaves;
		}

		// A face to another place: alone when the order stays valid so (two faces that bring vertices in may change places when
		// the later one has the earlier one's too), else with the faces it cannot pass.  RotOut gets the turns; null when neither does...
		int[] _Shift( int[] Ord, int a, int b, int[] Rot, int[] RotOut ) {
			int[] New = _Move( Ord, a, b );
			Array.Copy( Rot, RotOut, N );
			if( _ValidIn( Ord, Rot, New, RotOut, Math.Min( a, b ), Math.Max( a, b ) ) ) return New;
			New = _Drag( Ord, a, b );
			if( New == null ) return null;
			Array.Copy( Rot, RotOut, N );
			if( !_ValidIn( Ord, Rot, New, RotOut, Math.Min( a, b ), Math.Max( a, b ) ) ) { DragBad++; return null; }
			return New;
		}
		// _Shift on arrays of its own, where only the places from a to b are changed and only they are looked at: for the many moves whose
		// reset faces are only asked.  True: _ShO, _ShR hold what _Shift returns (put back by _ShiftBack before the next one); the
		// same answers, the same work counted...
		int[] _ShO, _ShR, _ShOrd, _ShRot;
		int[] _DgAt;
		int _nDgAt;
		bool _bShSimple;		// (the face alone was moved)
		bool _bShWhole;			// (the last check went past the places moved)
		bool _ShiftOpen( int[] Ord, int[] Rot ) {
			if( !ValidIn || N < 2 ) return false;
#if LMTOOLS
			if( s_bValidCheck ) return false;
#endif
			// (a move of nothing: the order's beginnings kept, _VcOk whether it is valid as it stands)
			long nScan = Sim.Scan;
			_ValidIn( Ord, Rot, Ord, (int[])Rot.Clone(), 0, 0 );
			Sim.Scan = nScan;
			if( !_VcOk ) return false;
			if( _ShO == null ) { _ShO = new int[N]; _ShR = new int[N]; }
			Array.Copy( Ord, _ShO, N );
			Array.Copy( Rot, _ShR, N );
			_ShOrd = Ord; _ShRot = Rot;
			_PkSetup();
			if( _DgAt == null || _DgAt.Length < _PkLast.Length ) { _DgAt = new int[_PkLast.Length]; _nDgAt = 0; }
			return true;
		}
		void _ShiftBack( int lo, int hi ) {
			int[] Ord = _ShOrd, Rot = _ShRot;
			if( _bShWhole ) { Array.Copy( Rot, _ShR, N ); _bShWhole = false; }
			for( int i = lo; i <= hi; i++ ) { int id = Ord[i]; _ShO[i] = id; _ShR[id] = Rot[id]; }
		}
		// (_ValidInRun on them)
		bool _ShiftValid( int lo, int hi ) {
			Sim.Scan += N;
			_nPkStamp++;
			int nNext = _VcNext[lo];
			if( !_ValidRun( _ShO, _ShR, lo, hi, ref nNext, null, lo ) ) return false;
			if( nNext != _VcNext[hi + 1] ) { Sim.Scan -= N; _bShWhole = true; return _Valid( _ShO, _ShR ); }
			return true;
		}
		bool _ShiftIn( int a, int b ) {
			int[] Ord = _ShOrd, O = _ShO;
			int lo = Math.Min( a, b ), hi = Math.Max( a, b );
			if( a < b ) Array.Copy( Ord, a + 1, O, a, b - a ); else Array.Copy( Ord, b, O, b + 1, a - b );
			int x = Ord[a];
			O[b] = x;
			_bShSimple = true;
			// (a face that brings nothing in goes later past any but its own packet's, earlier too where its vertices are all in there)
			int pkX = _PkIdx[x];
			if( _IntroN[x] == 0 && (b > a || (F0[x][0] < _VcNext[b] && F0[x][1] < _VcNext[b] && F0[x][2] < _VcNext[b])) ) {
				Sim.Scan += N;
				bool bPk = true;
				if( pkX >= 0 ) foreach( int g in _PkFaces[pkX] ) { int p = _VcPos[g]; if( p >= lo && p <= hi && g != x && (b > a ? Info[g][1] > Info[x][1] : Info[g][1] < Info[x][1]) ) { bPk = false; break; } }
				if( bPk ) return true;
			} else if( _ShiftValid( lo, hi ) ) return true;
			_bShSimple = false;
			for( int i = lo; i <= hi; i++ ) { int id = Ord[i]; _ShR[id] = _ShRot[id]; }
			if( _bShWhole ) { Array.Copy( _ShRot, _ShR, N ); _bShWhole = false; }
			// (as _Drag: with the faces it cannot pass)
			Sim.Scan += N;
			if( _DragIn == null ) _DragIn = new bool[N];
			_nSeen++;
			_nDgAt++;
			bool bIntro = false;
			int nIn = 0;
			for( int n = 0, i = a; n <= hi - lo; n++, i += b < a ? -1 : 1 ) {
				int id = Ord[i], pk = _PkIdx[id], nI = _IntroN[id];
				int[] f = F0[id];
				bool bIn = n == 0 || (pk >= 0 && _DgAt[pk] == _nDgAt) || (nI > 0 && bIntro);
				if( !bIn ) {
					if( b < a ) { for( int k = 0; k < nI; k++ ) if( _Seen[_IntroLo[id] + k] == _nSeen ) { bIn = true; break; } }
					else for( int k = 0; k < 3; k++ ) if( f[k] >= Lo && _Seen[f[k]] == _nSeen ) { bIn = true; break; }
				}
				_DragIn[i] = bIn;
				if( !bIn ) continue;
				nIn++;
				if( pk >= 0 ) _DgAt[pk] = _nDgAt;
				if( nI > 0 ) bIntro = true;
				if( b < a ) { for( int k = 0; k < 3; k++ ) if( f[k] >= Lo ) _Seen[f[k]] = _nSeen; }
				else for( int k = 0; k < nI; k++ ) _Seen[_IntroLo[id] + k] = _nSeen;
			}
			if( nIn == hi - lo + 1 ) { _ShiftBack( lo, hi ); return false; }		// (everything between goes with it: nothing changes)
			int m = lo;
			bool bFirst = b < a;
			for( int i = lo; i <= hi; i++ ) if( _DragIn[i] == bFirst ) O[m++] = Ord[i];
			for( int i = lo; i <= hi; i++ ) if( _DragIn[i] != bFirst ) O[m++] = Ord[i];
			if( _ShiftValid( lo, hi ) ) return true;
			DragBad++;
			_ShiftBack( lo, hi );
			return false;
		}

		// What the reset points of the rounds up to r look at in an order: a move that changes no place looked at in a round leaves its
		// reset faces as they are.  By round the faces, what the looking counts (Sim.Scan), the winner by the table; by place the
		// rounds that looked at it, a bit a round...
		int _nLookW;
		int[] _NextFree;		// (by round and place of _LookOrd: the first place from there on with a face not in a strip yet, or N)
		int[] _LookOrd, _LookStr;
		int _nLookR;
		// (_SamplesOf for New, _LookOrd with only places lo..hi changed; a, b where that is one face moved: the same faces, the same counted)
		List<int> _SamplesIn( int[] New, int nRound, int[] Starts, int lo, int hi, bool bSimple, int a, int b ) {
			int[] Nx = _NextFree, Ord = _LookOrd, Str = _LookStr;
			int nR = nRound * (N + 1);
			_Smp.Clear();
			for( int k = 0; k < Starts.Length; k++ ) {
				int n = Starts[k];
				if( nRound == 0 && k == 0 ) {
					Sim.Scan += N;
					n = _nLookStart0;
					if( _nLookCtr0 != 0 && n >= lo && n <= hi ) { n = lo; while( Bnd[New[n]] != _nLookCtr0 ) n++; }
				}
				if( Nx[nR] == N ) { Sim.Scan += N; break; }
				int nSeen = 0, nFound = -1;
				while( true ) {
					if( n < lo ) {
						int p = Nx[nR + n];
						if( p < lo ) { nFound = Ord[p]; nSeen += p - n + 1; break; }
						nSeen += lo - n; n = lo;
					}
					if( n <= hi ) {
						if( !bSimple ) {
							while( n <= hi && Str[New[n]] < nRound ) { n++; nSeen++; }
							if( n <= hi ) { nFound = New[n]; nSeen++; break; }
						} else if( a < b ) {
							int p = n < b ? Nx[nR + n + 1] : N;
							if( p <= b ) { nFound = Ord[p]; nSeen += p - n; break; }
							nSeen += b - n + 1;
							if( Str[Ord[a]] >= nRound ) { nFound = Ord[a]; break; }
							n = b + 1;
						} else {
							if( n == b ) { nSeen++; if( Str[Ord[a]] >= nRound ) { nFound = Ord[a]; break; } n++; }
							int p = Nx[nR + n - 1];
							if( p < a ) { nFound = Ord[p]; nSeen += p + 2 - n; break; }
							nSeen += a - n + 1;
							n = a + 1;
						}
					}
					if( n < N ) {
						int p = Nx[nR + n];
						if( p < N ) { nFound = Ord[p]; nSeen += p - n + 1; break; }
						nSeen += N - n;
					}
					n = 0;
				}
				Sim.Scan += nSeen;
				if( !_Smp.Contains( nFound ) ) _Smp.Add( nFound );
			}
			return _Smp;
		}
		int _nLookStart0, _nLookCtr0;
		static int[] s_anLow = _LowTable();
		static int[] _LowTable() { int[] a = new int[67]; ulong n = 1; for( int i = 0; i < 64; i++ ) { a[(int)(n % 67)] = i; n <<= 1; } return a; }
		static int _LowBit( ulong u ) { return s_anLow[(int)((u & (~u + 1)) % 67)]; }
		ulong[] _LookAt;
		long[] _LookScan;
		int[] _LookWin;
		bool[] _LookCons;
		void _Look( int[] Ord, int[] StrRound, List<Tab> T, int r ) {
			int W = _nLookW = (r >> 6) + 1;
			if( _LookAt == null || _LookAt.Length < N * W ) _LookAt = new ulong[N * W]; else Array.Clear( _LookAt, 0, N * W );
			_LookScan = new long[r + 1]; _LookWin = new int[r + 1]; _LookCons = new bool[r + 1];
			_LookOrd = Ord; _LookStr = StrRound; _nLookR = r;
			if( _NextFree == null || _NextFree.Length < (r + 1) * (N + 1) ) _NextFree = new int[(r + 1) * (N + 1)];
			for( int q = 0, i = 0; q <= r; q++ ) {
				i = q * (N + 1) + N;
				int nNx = _NextFree[i] = N;
				for( int p = N - 1; p >= 0; p-- ) { if( StrRound[Ord[p]] >= q ) nNx = p; _NextFree[--i] = nNx; }
			}
			long nScan0 = Sim.Scan;
			for( int q = 0; q <= r; q++ ) {
				long nScan = Sim.Scan;
				int[] Starts = T[q].Starts;
				ulong nBit = 1UL << (q & 63);
				int w = q >> 6;
				for( int k = 0; k < Starts.Length; k++ ) {
					int nStart = Starts[k];
					if( q == 0 && k == 0 ) {
						int nBestCtr = -1, nBest = -1;
						for( int i = 0; i < N; i++ ) if( Bnd[Ord[i]] > nBestCtr ) { nBestCtr = Bnd[Ord[i]]; nBest = i; }
						_nLookCtr0 = nBestCtr; _nLookStart0 = nBestCtr == 0 ? 0 : nBest;
						if( nBestCtr != 0 ) { nStart = nBest; _LookAt[nBest * W + w] |= nBit; } else nStart = 0;
					}
					int n = nStart;
					bool bFound = false;
					do {
						_LookAt[n * W + w] |= nBit;
						if( StrRound[Ord[n]] >= q ) { bFound = true; break; }
						if( ++n >= N ) n = 0;
					} while( n != nStart );
					if( !bFound ) break;
				}
				int nOff;
				_LookWin[q] = _Winner( _SamplesOf( Ord, StrRound, q, Starts ), T[q], out _LookCons[q], out nOff );
				_LookScan[q] = Sim.Scan - nScan;
			}
			Sim.Scan = nScan0;
		}

		HashSet<int> _DragPackets = new HashSet<int>();
		bool[] _DragIn;
		int[] _Drag( int[] Ord, int a, int b ) {
			Sim.Scan += N;
			if( _DragIn == null ) _DragIn = new bool[N];
			_DragPackets.Clear();
			_nSeen++;
			bool bIntro = false;
			int nLoAt = Math.Min( a, b ), nHiAt = Math.Max( a, b ), nIn = 0;
			for( int i = nLoAt; i <= nHiAt; i++ ) _DragIn[i] = false;
			Action<int> Take = i => {
				int id = Ord[i];
				_DragIn[i] = true;
				nIn++;
				if( Info[id] != null ) _DragPackets.Add( Info[id][0] );
				if( _IntroN[id] > 0 ) bIntro = true;
				if( b < a ) { foreach( int v in F0[id] ) if( v >= Lo ) _Seen[v] = _nSeen; }
				else { for( int k = 0; k < _IntroN[id]; k++ ) _Seen[_IntroLo[id] + k] = _nSeen; }
			};
			Take( a );
			if( b < a ) {
				for( int i = a - 1; i >= b; i-- ) {
					int id = Ord[i];
					bool bIn = (Info[id] != null && _DragPackets.Contains( Info[id][0] )) || (_IntroN[id] > 0 && bIntro);
					for( int k = 0; k < _IntroN[id] && !bIn; k++ ) if( _Seen[_IntroLo[id] + k] == _nSeen ) bIn = true;
					if( bIn ) Take( i );
				}
			} else {
				for( int i = a + 1; i <= b; i++ ) {
					int id = Ord[i];
					bool bIn = (Info[id] != null && _DragPackets.Contains( Info[id][0] )) || (_IntroN[id] > 0 && bIntro);
					if( !bIn ) foreach( int v in F0[id] ) if( v >= Lo && _Seen[v] == _nSeen ) { bIn = true; break; }
					if( bIn ) Take( i );
				}
			}
			if( nIn == nHiAt - nLoAt + 1 ) return null;		// (everything between goes with it: nothing changes)
			int[] New = (int[])Ord.Clone();
			int n = nLoAt;
			if( b < a ) {
				for( int i = nLoAt; i <= nHiAt; i++ ) if( _DragIn[i] ) New[n++] = Ord[i];
				for( int i = nLoAt; i <= nHiAt; i++ ) if( !_DragIn[i] ) New[n++] = Ord[i];
			} else {
				for( int i = nLoAt; i <= nHiAt; i++ ) if( !_DragIn[i] ) New[n++] = Ord[i];
				for( int i = nLoAt; i <= nHiAt; i++ ) if( _DragIn[i] ) New[n++] = Ord[i];
			}
			return New;
		}

		// A face to another place with the order built again around it (IntroSearch): which face brings each vertex in is chosen
		// anew.  The VB's numbering fixes only that the vertices come in in index order, not which of the faces on a vertex
		// brings it in; _Shift keeps every face that brings one in where it was (gomsshuttl1 cluster 18: a region's first face
		// has to sit at a reset place, and the faces it would need first in are pinned by the vertices they bring in).  Here the
		// order wanted (Pref) is followed face by face: the first face of it not yet placed goes next where it may (its packet's
		// faces before it placed, the vertices it brings in the next ones); where it may not, the vertex next in index order is
		// brought in by the face on it that comes first in Pref and may go now.  So a face moved later stops bringing its
		// vertices in (the next face on them does), and one moved earlier takes the faces that bring its vertices in along.
		// The order Pref is, where valid, comes out unchanged.  Bounded by counts only...
		public static bool IntroSearch = true;
		public static int IntroAim = 3, IntroFaces = 48, IntroMoves;
		int[] _PrevP, _RankI;
		bool[] _PlacedI;
		List<int>[] _ByVertI;
		bool _AllowI( int c, int nNext, int[] Rot, out int nTurn ) {
			nTurn = Rot[c];
			if( _PrevP[c] >= 0 && !_PlacedI[_PrevP[c]] ) return false;
			int[] f = F0[c];
			if( f[0] < nNext && f[1] < nNext && f[2] < nNext ) return true;
			for( int t = 0; t < 3; t++ ) {
				int r = RotFix[c] >= 0 ? RotFix[c] : (Rot[c] + t) % 3;
				int n = nNext;
				bool b = true;
				for( int k = 0; k < 3; k++ ) { int v = f[(r + k) % 3]; if( v >= nNext ) { if( v != n ) { b = false; break; } n++; } }
				if( b ) { nTurn = r; return true; }
				if( RotFix[c] >= 0 ) break;
			}
			return false;
		}
		// (the face to place next for x: x, or the first face of its packet not yet placed, or, where that may not go yet, the
		// face to bring the next vertex in; never nHold or a face that waits for it; -1: none)
		// (nSelf: the face being placed, which a hold does not stop; every other face held and not yet placed may not be taken)
		bool[] _HeldI;
		int _PickI( int x, int nNext, int[] RotOut, int nSelf, out int nPickTurn ) {
			int nTurn;
			nPickTurn = 0;
			while( _PrevP[x] >= 0 && !_PlacedI[_PrevP[x]] ) x = _PrevP[x];
			if( _HeldI[x] && x != nSelf ) return -1;
			if( _AllowI( x, nNext, RotOut, out nTurn ) ) { nPickTurn = nTurn; return x; }
			if( nNext > MaxV || _ByVertI[nNext] == null ) return -1;
			// (the vertex next in index order: brought in by the face on it first in Pref that may go now)
			int nBest = int.MaxValue, nPick = -1;
			foreach( int c in _ByVertI[nNext] ) {
				Sim.Scan++;
				if( _PlacedI[c] || (_HeldI[c] && c != nSelf) || _RankI[c] >= nBest ) continue;
				if( _AllowI( c, nNext, RotOut, out nTurn ) ) { nBest = _RankI[c]; nPick = c; nPickTurn = nTurn; }
			}
			if( nPick >= 0 ) return nPick;
			// (none may: the first of a packet before one of them, where it brings nothing in)
			foreach( int c0 in _ByVertI[nNext].Where( c => !_PlacedI[c] ).OrderBy( c => _RankI[c] ) ) {
				int c = c0;
				while( _PrevP[c] >= 0 && !_PlacedI[_PrevP[c]] ) c = _PrevP[c];
				int[] f = F0[c];
				if( c != c0 && !(_HeldI[c] && c != nSelf) && f[0] < nNext && f[1] < nNext && f[2] < nNext ) { nPickTurn = RotOut[c]; return c; }
			}
			return -1;
		}
		int[] _Rebuild( int[] Pref, int[] Rot, int[] RotOut, int nHold ) {
			return _Rebuild( Pref, Rot, RotOut, nHold < 0 ? new int[0] : new[] { nHold } );
		}
		// (Holds: the faces moved; each goes no sooner than its place in Pref)
		int[] _Rebuild( int[] Pref, int[] Rot, int[] RotOut, int[] Holds ) {
			if( _PrevP == null ) {
				_PrevP = Enumerable.Repeat( -1, N ).ToArray();
				foreach( var g in Enumerable.Range( 0, N ).Where( id => Info[id] != null ).GroupBy( id => Info[id][0] ) ) {
					List<int> S = g.OrderBy( id => Info[id][1] ).ToList();
					for( int i = 1; i < S.Count; i++ ) _PrevP[S[i]] = S[i - 1];
				}
				_ByVertI = new List<int>[MaxV + 1];
				for( int id = 0; id < N; id++ ) foreach( int v in F0[id] ) { if( _ByVertI[v] == null ) _ByVertI[v] = new List<int>(); _ByVertI[v].Add( id ); }
				_RankI = new int[N];
				_PlacedI = new bool[N];
				_HeldI = new bool[N];
			}
			Sim.Scan += N * 2;
			Array.Copy( Rot, RotOut, N );
			for( int i = 0; i < N; i++ ) { _RankI[Pref[i]] = i; _PlacedI[i] = false; _HeldI[i] = false; }
			foreach( int h in Holds ) _HeldI[h] = true;
			// (vertices under Lo are in from the start: below nNext means in)
			int[] Out = new int[N];
			int nOut = 0, iPref = 0, nNext = Lo;
			while( nOut < N ) {
				while( _PlacedI[Pref[iPref]] ) iPref++;
				int nPick = -1, nPickTurn = 0;
				bool bHeld = false;
				foreach( int h in Holds ) if( !_PlacedI[h] ) { bHeld = true; break; }
				if( !bHeld ) nPick = _PickI( Pref[iPref], nNext, RotOut, -1, out nPickTurn );
				else {
					// (a face moved goes no sooner than its place: a face that needs it first waits, the faces after it go on)
					for( int i = iPref; i < N && nPick < 0; i++ ) {
						int x = Pref[i];
						if( _PlacedI[x] ) continue;
						Sim.Scan++;
						nPick = _PickI( x, nNext, RotOut, x, out nPickTurn );
						if( _HeldI[x] && nPick < 0 ) break;
					}
				}
				if( nPick < 0 ) return null;
				int[] g = F0[nPick];
				int nNew = 0;
				for( int k = 0; k < 3; k++ ) if( g[k] >= nNext ) nNew++;
				RotOut[nPick] = nPickTurn;
				_PlacedI[nPick] = true;
				Out[nOut++] = nPick;
				nNext += nNew;
			}
			return Out;
		}
		// (face at place a wanted at place b: the order built again, aimed again where the faces it takes along push it past b)
		int[] _IntroMove( int[] Ord, int a, int b, int[] Rot, int[] RotOut ) {
			int id = Ord[a], nAim = b;
			int[] Best = null;
			int nBestOff = int.MaxValue;
			int[] RotT = new int[N];
			for( int nTry = 0; nTry < IntroAim; nTry++ ) {
				int[] New = _Rebuild( _Move( Ord, a, nAim ), Rot, RotT, id );
				if( New == null ) break;
				int p = Array.IndexOf( New, id );
				if( Math.Abs( p - b ) < nBestOff ) { nBestOff = Math.Abs( p - b ); Best = New; Array.Copy( RotT, RotOut, N ); }
				if( p == b ) break;
				int nAim2 = Math.Max( 0, Math.Min( N - 1, nAim - (p - b) ) );
				if( nAim2 == nAim ) break;
				nAim = nAim2;
			}
			if( Best == null || !_Valid( Best, RotOut ) ) return null;
			return Best;
		}

		// Two region starts moved at once (JointSearch): where no one move gets a round right, two of the faces that would do
		// there are put at two of its reset starts together, the order built again around both (grdzzobby00 cluster 1783: the
		// rings 79..98 and 220..239 and the list faces 37..40 move together or not at all).  Of the pairs whose places keep the
		// rounds before as they were and, by the tables, put the round right or fewer faces in the way, the nearest
		// (JointEvals at most) are run; the first that gets further is taken.  Tried once a wrong round and order, only after
		// the one-face moves (also rebuilt) find nothing.  Bounded by counts only...
		public static bool JointSearch = true;
		public static int JointFaces = 6, JointEvals = 24, JointAim = 6, JointShadow = 24, JointMoves;
		HashSet<ulong> JointDone = new HashSet<ulong>();
		int[] _JointMove( int[] Ord, int[] Rot, Res Cur, List<Tab> T, int r, int nOff0, ref int nEvals, int nBudget, HashSet<ulong> Seen, out int[] RotOut, out Res ROut ) {
			RotOut = null;
			ROut = null;
			Tab t = T[r];
			// (the moves of one face before this left what the order's reset points look at)
			bool bFast = FastMoves && _LookOrd == Ord && _LookStr == Cur.StrRound && _nLookR == r;
			int[] anPos = new int[N];
			for( int i = 0; i < N; i++ ) anPos[Ord[i]] = i;
			List<int> W = Enumerable.Range( 0, N ).Where( i => Cur.StrRound[Ord[i]] >= r && t.BestVal[Ord[i]] > 0 && t.BestCons[Ord[i]] ).OrderByDescending( i => t.BestVal[Ord[i]] ).ThenBy( i => i ).Take( JointFaces ).Select( i => Ord[i] ).ToList();
			int[] S = t.Starts.Where( p => p >= 0 && p < N ).Distinct().OrderBy( p => p ).ToArray();
			int[] RotT = new int[N];
			int nNull = 0, nFar = 0, nEarlier = 0, nWay = 0, nRun = 0, nPlaced = 0;
			for( int nPhase = 0; nPhase < (JointShadow > 0 ? 2 : 1); nPhase++ ) {
				// (phase 0: two faces that would do, each at a start; phase 1, where that gets nothing further: one that would do
				// just behind a start, and before it, at the start, a face committed in one of the last rounds, so that rounds
				// before sample that face and this round the one behind it: a region's first face shadowed until its round)
				List<int[]> Jobs = new List<int[]>();
				if( nPhase == 0 ) {
					for( int i1 = 0; i1 < W.Count; i1++ ) for( int i2 = i1 + 1; i2 < W.Count; i2++ ) foreach( int s1 in S ) foreach( int s2 in S ) {
						if( s1 != s2 && !(anPos[W[i1]] == s1 && anPos[W[i2]] == s2) ) Jobs.Add( new[] { W[i1], s1, W[i2], s2 } );
					}
				} else {
					List<int> G = Enumerable.Range( 0, N ).Where( i => Cur.StrRound[Ord[i]] < r && Cur.StrRound[Ord[i]] >= r - 3 ).OrderByDescending( i => Cur.StrRound[Ord[i]] ).ThenBy( i => i ).Take( JointShadow ).Select( i => Ord[i] ).ToList();
					foreach( int f in W ) foreach( int s0 in S ) foreach( int g in G ) {
						if( s0 + 1 < N && !(anPos[g] == s0 && anPos[f] == s0 + 1) ) Jobs.Add( new[] { g, s0, f, s0 + 1 } );
					}
				}
				List<KeyValuePair<long, int[][]>> Cands = new List<KeyValuePair<long, int[][]>>();
				foreach( int[] job in Jobs ) {
					int f1 = job[0], s1 = job[1], f2 = job[2], s2 = job[3];
					{
					// (the two put back at their places, the lower first; aimed again where the faces they take along push them off)
					int a1 = s1, a2 = s2, nBestOff = int.MaxValue;
					int[] Best = null, BestRot = null;
					for( int nTry = 0; nTry < JointAim; nTry++ ) {
						List<int> L = new List<int>( N );
						foreach( int id in Ord ) if( id != f1 && id != f2 ) L.Add( id );
						if( a1 < a2 ) { L.Insert( a1, f1 ); L.Insert( a2, f2 ); } else { L.Insert( a2, f2 ); L.Insert( a1, f1 ); }
						int[] New = _Rebuild( L.ToArray(), Rot, RotT, new[] { f1, f2 } );
						if( New == null ) break;
						int p1 = Array.IndexOf( New, f1 ), p2 = Array.IndexOf( New, f2 );
						int nOffP = Math.Abs( p1 - s1 ) + Math.Abs( p2 - s2 );
						if( nOffP < nBestOff ) { nBestOff = nOffP; Best = New; BestRot = (int[])RotT.Clone(); }
						if( nOffP == 0 ) break;
						int b1 = Math.Max( 0, Math.Min( N - 1, a1 - (p1 - s1) ) ), b2 = Math.Max( 0, Math.Min( N - 1, a2 - (p2 - s2) ) );
						if( b1 == b2 || (b1 == a1 && b2 == a2) ) break;
						a1 = b1; a2 = b2;
					}
					if( Best == null ) { nNull++; continue; }
					// (the rounds before as they were, and this one right or fewer in the way, by the tables; or a round before
					// changed to another right experiment, after those: a ring of a later round put at a start is taken sooner)
					bool bSame = true, bOther = false;
					int lo = 0, hi = N - 1;
					if( bFast ) { while( lo < N && Best[lo] == Ord[lo] ) lo++; while( hi > lo && Best[hi] == Ord[hi] ) hi--; }
					for( int q = 0; q < r && bSame; q++ ) {
						bool bC;
						int nO;
						if( _Winner( bFast ? _SamplesIn( Best, q, T[q].Starts, lo, hi, false, 0, 0 ) : _SamplesOf( Best, Cur.StrRound, q, T[q].Starts ), T[q], out bC, out nO ) != Cur.WinFace[q] ) { bSame = false; bOther = bC; }
					}
					long nKey;
					if( !bSame ) {
						if( !bOther ) { nEarlier++; continue; }
						nKey = 3000;
					} else {
						bool bCons;
						int nOff;
						_Winner( bFast ? _SamplesIn( Best, r, t.Starts, lo, hi, false, 0, 0 ) : _SamplesOf( Best, Cur.StrRound, r, t.Starts ), t, out bCons, out nOff );
						if( !bCons && nOff >= nOff0 ) { nWay++; continue; }
						nKey = bCons ? 0 : 1 + nOff;
					}
					Cands.Add( new KeyValuePair<long, int[][]>( nKey * 100000000L + nBestOff * 1000000L + Math.Abs( anPos[f1] - s1 ) + Math.Abs( anPos[f2] - s2 ), new[] { Best, BestRot } ) );
					}
				}
				nPlaced += Cands.Count;
				int nRunP = 0;
				foreach( var kv in Cands.OrderBy( c => c.Key ) ) {
				if( nRunP >= JointEvals || nEvals >= nBudget ) break;
				int[] New = kv.Value[0], NewRot = (int[])kv.Value[1].Clone();
				if( !_Valid( New, NewRot ) ) continue;
				if( !Seen.Add( _Hash( New ) ^ _Hash( NewRot ) ) ) continue;
				Res Rn = _Eval( New, NewRot, true );
				nEvals++;
				nRun++;
				nRunP++;
#if LMTOOLS
				if( Diag2 ) Console.WriteLine( "    inv:     joint {4} (key {0}): wrong round {1} of {2}{3}", kv.Key, Rn.Bad, Rn.Rounds, Rn.Solved ? " solved" : "", nPhase );
#endif
				if( Rn.Solved || Rn.Bad > Cur.Bad ) {
#if LMTOOLS
					if( Diag ) Console.WriteLine( "    inv:   joint {0}: round {1} -> {2}{3}", nPhase, r, Rn.Bad, Rn.Solved ? " solved" : "" );
#endif
					RotOut = NewRot; ROut = Rn; JointMoves++; return New;
				}
				}
			}
#if LMTOOLS
			if( Diag ) Console.WriteLine( "    inv:   joint: round {0}: {1} faces ({6}), {2} pairs placed, {3} run, none further (no order {4}, off the start {5}, a round before {7}, in the way {8})", r, W.Count, nPlaced, nRun, nNull, nFar, string.Join( ",", W ), nEarlier, nWay );
#endif
			return null;
		}

		public string Note = "", First = "";
		public static bool SweepStart = true;
		public static int SweepSolved;
		public static Func<int, Vec3?> PosOf;		// (a VB vertex's position, for _Partners)
		bool m_bSweepStart;

		// ListFaces, StripFaces: the compiled list (strip faces as drawn); TargetStrips: the compiled strips' indices; nLo: the
		// first vertex of the VB the list brought in; aInfo: each face's collision triangle or null (ListFaces, then StripFaces).
		// Good: a further check on a solved order (the average position), looked for among the orders that give the same
		// reset faces.  Returns the faces in order, each turned as it goes in, or null...
		// (a search that found none, and never came to ask for the sum, finds none whatever the sum is: kept while the list is the
		// one asked about, as the passes over a mesh ask again with other sums; --nolistmemo: not)
		class _None { public string Note; public int[] FOrd, FRot, Counts; }
		static Dictionary<ulong, _None> _Nones = new Dictionary<ulong, _None>();
		public static void NoneClear() { _Nones.Clear(); _SibKeep.Clear(); _Stages.Clear(); _Annealed.Clear(); }
		static ulong _HashOf( ulong h, int[] a ) { if( a == null ) return (h ^ 0x51) * 1099511628211UL; foreach( int v in a ) { h = (h ^ (uint)v) * 0x9E3779B97F4A7C15UL; h ^= h >> 31; } return (h ^ (uint)a.Length) * 1099511628211UL; }
		public static ulong HashList( ulong h, IEnumerable<int[]> L ) { foreach( int[] a in L ) h = _HashOf( h, a ); return h ^ (h >> 29); }
		public static List<int[]> Solve( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> TargetStrips, int nLo, int[][] aInfo, int nBudget, int nSeed, Func<List<int[]>, bool> Good, out bool bGood, out string sNote ) {
			if( !Decompile.ListMemo ) return _SolveAll( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood, out sNote );
			ulong h = HashList( HashList( HashList( 17, ListFaces ) * 31, StripFaces ) * 31, TargetStrips );
			h = _HashOf( h, new[] { nLo, aInfo == null ? 0 : 1, nBudget, nSeed, DupOwn ? 1 : 0, SweepStart ? 1 : 0, MaxMs, WideNow ? 1 : 0 } );
			if( aInfo != null ) h = HashList( h, aInfo );
			h = _HashOf( _HashOf( _HashOf( _HashOf( h, StartOrd ), StartRot ), StartPref ), StartPrefRot );
			if( PosOf != null ) foreach( int v in ListFaces.Concat( StripFaces ).SelectMany( f => f ).Distinct() ) { Vec3? p = PosOf( v ); if( p != null ) h = _HashOf( h, new[] { v, FBits.Of( p.Value.X ), FBits.Of( p.Value.Y ), FBits.Of( p.Value.Z ) } ); }
			_None x;
			if( _Nones.TryGetValue( h, out x ) ) {
				bGood = false;
				sNote = x.Note;
				FailOrd = x.FOrd; FailRot = x.FRot;
				Tried += x.Counts[0]; TwinLists += x.Counts[1]; NoOrder += x.Counts[2]; IntroMoves += x.Counts[3]; JointMoves += x.Counts[4]; TwinRelabels += x.Counts[5]; HiddenLearned += x.Counts[6]; DragBad += x.Counts[7];
				return null;
			}
			int[] an = { Tried, TwinLists, NoOrder, IntroMoves, JointMoves, TwinRelabels, HiddenLearned, DragBad };
			bool bAsked = false;
			Func<List<int[]>, bool> GoodC = Good == null ? Good : (O => { bAsked = true; return Good( O ); });
			ulong nAskWas = s_nAsk;
			List<int[]> R;
			s_nAsk = StageMemo ? h | 1 : 0;
			try { R = _SolveAll( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, GoodC, out bGood, out sNote ); } finally { s_nAsk = nAskWas; }
			if( R == null && !bAsked ) _Nones[h] = new _None { Note = sNote, FOrd = FailOrd, FRot = FailRot, Counts = new[] { Tried - an[0], TwinLists - an[1], NoOrder - an[2], IntroMoves - an[3], JointMoves - an[4], TwinRelabels - an[5], HiddenLearned - an[6], DragBad - an[7] } };
			return R;
		}
		// The same a stage at a time (--nostagememo).  The passes over a mesh ask for a list again with another sum, and the searches go to the sum only once
		// the list is solved: a stage that found nothing and never asked for the sum finds nothing again, and the order the annealing solves the list
		// with is the same, to look for the sum from.  _Nones knows only the lists every stage leaves (grdzzobby01 1783: the same five minutes three times)...
		public static bool StageMemo = true;
		public static int StagesKnown, AnnealsKnown;
		static ulong s_nAsk;		// (what is asked, Solve's hash; 0: not kept)
		ulong m_nStage;
		class _Stage { public string Note; public int[] FOrd, FRot, Counts; public List<int[]> Twins; }
		static Dictionary<ulong, _Stage> _Stages = new Dictionary<ulong, _Stage>();
		List<int[]> _SolveStage( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> TargetStrips, int nLo, int[][] aInfo, int nBudget, int nSeed, Func<List<int[]>, bool> Good, out bool bGood ) {
			if( s_nAsk == 0 ) return _Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood );
			int nMode = (m_bTwin ? 1 : 0) + (m_bWide ? 2 : 0) + (m_bSweepStart ? 4 : 0) + (m_bClimb ? 8 : 0) + (m_bAnneal ? 16 : 0) + (m_bHidOwn ? 32 : 0) + (m_bOld ? 64 : 0) + (m_bDrift ? 128 : 0);
			m_nStage = _HashOf( s_nAsk, new[] { nMode, nBudget, nSeed } );
			_Stage x;
			if( _Stages.TryGetValue( m_nStage, out x ) ) {
				bGood = false;
				StagesKnown++;
				Note = x.Note; _Twins = x.Twins;
				if( x.FOrd != null ) { FailOrd = x.FOrd; FailRot = x.FRot; }
				Tried += x.Counts[0]; TwinLists += x.Counts[1]; NoOrder += x.Counts[2]; IntroMoves += x.Counts[3]; JointMoves += x.Counts[4]; TwinRelabels += x.Counts[5]; HiddenLearned += x.Counts[6]; DragBad += x.Counts[7];
				return null;
			}
			int[] an = { Tried, TwinLists, NoOrder, IntroMoves, JointMoves, TwinRelabels, HiddenLearned, DragBad }, FOrd = FailOrd, FRot = FailRot;
			bool bAsked = false;
			Func<List<int[]>, bool> GoodC = Good == null ? Good : (O => { bAsked = true; return Good( O ); });
			FailOrd = null; FailRot = null;
			List<int[]> R = _Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, GoodC, out bGood );
			if( R == null && !bAsked ) _Stages[m_nStage] = new _Stage { Note = Note, Twins = _Twins, FOrd = FailOrd, FRot = FailRot, Counts = new[] { Tried - an[0], TwinLists - an[1], NoOrder - an[2], IntroMoves - an[3], JointMoves - an[4], TwinRelabels - an[5], HiddenLearned - an[6], DragBad - an[7] } };
			if( FailOrd == null ) { FailOrd = FOrd; FailRot = FRot; }
			return R;
		}
		// (what the annealing leaves behind where it solves the list: its order and the ties and hidden faces read on the way, which the search for the sum
		// goes by.  Copies: _LearnHidden puts faces into them where they stand)
		class _AnnealKept {
			public string Note; public int[] Ord, Rot; public Res Cur;
			public int[][] Pred, PredBase, Owed, Broken, OwedSnap, AimAdj; public List<int[]>[] Hid, HidBase; public List<int>[] StripPred;
			public ulong HidKey; public int HidDeep, Odd, Hidden, Learned, FullTries, ForceRuns; public bool Aim, Other, Drift, HidOwn;
		}
		static Dictionary<ulong, _AnnealKept> _Annealed = new Dictionary<ulong, _AnnealKept>();
		static List<int[]>[] _HidCopy( List<int[]>[] a ) { return a == null ? null : a.Select( L => L == null ? null : new List<int[]>( L ) ).ToArray(); }
		static int[][] _PredCopy( int[][] a ) { return a == null ? null : (int[][])a.Clone(); }
		static List<int>[] _StripPredCopy( List<int>[] a ) { return a == null ? null : a.Select( L => L == null ? null : new List<int>( L ) ).ToArray(); }
		string _AnnealOnce( ref int[] Ord, ref int[] Rot, ref Res Cur, int nSeed ) {
			if( m_nStage == 0 ) return _Anneal( ref Ord, ref Rot, ref Cur, nSeed );
			_AnnealKept k;
			if( _Annealed.TryGetValue( m_nStage, out k ) ) {
				AnnealsKnown++;
				Ord = (int[])k.Ord.Clone(); Rot = (int[])k.Rot.Clone();
				_AnnealBack( k );
				_Eval( Ord, Rot, true );		// (the stripper as that run left it)
				Cur = k.Cur;
				_AnnealBack( k );
				return k.Note;
			}
			string sNote = _Anneal( ref Ord, ref Rot, ref Cur, nSeed );
			if( Cur.Solved ) _Annealed[m_nStage] = new _AnnealKept {
				Note = sNote, Ord = (int[])Ord.Clone(), Rot = (int[])Rot.Clone(), Cur = Cur, Pred = _PredCopy( ListPred ), PredBase = _PredCopy( m_PredBase ), Owed = m_Owed, Broken = m_Broken, OwedSnap = m_OwedSnap, AimAdj = m_AimAdj,
				Hid = _HidCopy( m_aHid ), HidBase = _HidCopy( m_HidBase ), StripPred = _StripPredCopy( StripPred ), HidKey = m_nHidKey, HidDeep = m_nHidDeep, Odd = ListOdd, Hidden = ListHidden, Learned = m_nLearned, FullTries = m_nFullTries,
				ForceRuns = m_nForceRuns, Aim = m_bAim, Other = m_bOther, Drift = m_bDrift, HidOwn = m_bHidOwn };
			return sNote;
		}
		void _AnnealBack( _AnnealKept k ) {
			ListPred = _PredCopy( k.Pred ); m_PredBase = _PredCopy( k.PredBase ); m_Owed = k.Owed; m_Broken = k.Broken; m_OwedSnap = k.OwedSnap; m_AimAdj = k.AimAdj;
			m_aHid = _HidCopy( k.Hid ); m_HidBase = _HidCopy( k.HidBase ); StripPred = _StripPredCopy( k.StripPred ); m_nHidKey = k.HidKey; m_nHidDeep = k.HidDeep; ListOdd = k.Odd; ListHidden = k.Hidden; m_nLearned = k.Learned; m_nFullTries = k.FullTries;
			m_nForceRuns = k.ForceRuns; m_bAim = k.Aim; m_bOther = k.Other; m_bDrift = k.Drift; m_bHidOwn = k.HidOwn;
		}
		static List<int[]> _SolveAll( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> TargetStrips, int nLo, int[][] aInfo, int nBudget, int nSeed, Func<List<int[]>, bool> Good, out bool bGood, out string sNote ) {
			StripInvert s = new StripInvert();
			Tried++;
			FailOrd = null; FailRot = null;
			Prof.In( "inv" );
#if LMTOOLS
			// (lab: UNPASM_ANNEALONLY: the annealing alone)
			bool bOnlyA = s_bAnnealOnly && !AnnealOff && WideNow && StartPref == null && StartOrd == null && !DupOwn;
			if( bOnlyA ) nBudget = 1;
#endif
			List<int[]> R = s._SolveStage( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood );
#if LMTOOLS
			if( bOnlyA && R == null ) {
				s = new StripInvert();
				s.m_bAnneal = s.m_bHidOwn = true;
				R = s._SolveStage( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood );
				sNote = s.Note;
				return R;
			}
#endif
			Prof.Out( "inv" );
			sNote = s.Note;
			// (not solved, and the list has two same faces: once more with their collision triangles exchanged where a round is wrong)
			if( R == null && s._Twins != null && s._Twins.Count > 0 ) {
				int[] FOrd = FailOrd, FRot = FailRot;
				StripInvert s3 = new StripInvert();
				s3.m_bTwin = true;
				TwinLists++;
				bool bGood3;
				Prof.In( "invtwin" );
				List<int[]> R3 = s3._SolveStage( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood3 );
				Prof.Out( "invtwin" );
				if( R3 != null ) {
					s3._TwinUnname( ref LastOrd, ref LastRot );
					R = R3; bGood = bGood3; sNote += " [two same faces' collision triangles exchanged: " + s3.Note + "]"; TwinSolved++;
				} else { FailOrd = FOrd; FailRot = FRot; }
			}
			// (not solved: once more from the orders a sweep over the mesh gives, the order a modeller's mesh most likely had)
			if( R == null && SweepStart && PosOf != null && StartPref == null ) {
				StripInvert s2 = new StripInvert();
				s2.m_bSweepStart = true;
				bool bGood2;
				Prof.In( "invsweep" );
				List<int[]> R2 = s2._SolveStage( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood2 );
				Prof.Out( "invsweep" );
				if( R2 != null ) { R = R2; bGood = bGood2; sNote = s2.Note + " [from a sweep order]"; SweepSolved++; }
			}
			// (still not: once more with the wide moves, from the first orders and from the sweep's)
			if( R == null && WideSearch && WideNow && StartPref == null && StartOrd == null && !DupOwn && ListFaces.Count + StripFaces.Count <= WideMaxFaces ) {
				int[] FOrd = FailOrd, FRot = FailRot;
				WideLists++;
				for( int nW = 0; nW < (WideSweep && SweepStart && PosOf != null ? 2 : 1) && R == null; nW++ ) {
					StripInvert s4 = new StripInvert();
					s4.m_bWide = true;
					s4.m_bSweepStart = nW == 1;
					bool bGood4;
					List<int[]> R4 = s4._SolveStage( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood4 );
					if( R4 != null ) { R = R4; bGood = bGood4; sNote += " [wide" + (nW == 1 ? ", from a sweep order" : "") + ": " + s4.Note + "]"; WideSolved++; }
					else sNote += " [wide" + (nW == 1 ? ", from a sweep order" : "") + ": " + s4.Note + "]";
				}
				if( R == null ) { FailOrd = FOrd; FailRot = FRot; }
			}
			// (still not: the climb on forced runs, a pass of its own after both of those, so a list they solve keeps the order they give it:
			// inside the first of them it came before gf_emp02's list 0 and grmctank_00's at 1669 were solved, and gave them others)
			if( R == null && ForceClimb && WideSearch && WideNow && StartPref == null && StartOrd == null && !DupOwn && ListFaces.Count + StripFaces.Count <= WideMaxFaces ) {
				int[] FOrd = FailOrd, FRot = FailRot;
				for( int nW = 0; nW < (WideSweep && SweepStart && PosOf != null ? 2 : 1) && R == null; nW++ ) {
					StripInvert s6 = new StripInvert();
					s6.m_bWide = s6.m_bClimb = true;
					s6.m_bSweepStart = nW == 1;
					bool bGood6;
					List<int[]> R6 = s6._SolveStage( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood6 );
					if( R6 != null ) { R = R6; bGood = bGood6; }
					sNote += " [climb" + (nW == 1 ? ", from a sweep order" : "") + ": " + s6.Note + "]";
				}
				if( R == null ) { FailOrd = FOrd; FailRot = FRot; }
			}
			// (still not: OldFirst's orders, which take a few runs, before the annealing's hundred thousands: godt_statue 1864, 2.2 of that
			// mesh's 2.4 million runs.  The same search and the same kept order as SolveSib's, which came after all else: --nooldsoon)
			if( R == null && OldSoon && OldFirst && AnnealSearch && !AnnealOff && WideNow && StartPref == null && StartOrd == null && !DupOwn && ListFaces.Count + StripFaces.Count <= AnnealMaxFaces && ListFaces.Concat( StripFaces ).Any( f => f.Max() < nLo ) ) {
				int[] FOrd = FailOrd, FRot = FailRot;
				bool bGood7;
				string sOld;
				List<int[]> R7 = SolveSib( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood7, out sOld, true );
				if( R7 != null ) { R = R7; bGood = bGood7; sNote += " [before the annealing: " + sOld + "]"; }
				else { FailOrd = FOrd; FailRot = FRot; }
			}
			// (still not: every round's wrongness added up and annealed: StripAnneal.cs)
			if( R == null && AnnealSearch && !AnnealOff && WideNow && StartPref == null && StartOrd == null && !DupOwn && ListFaces.Count + StripFaces.Count <= AnnealMaxFaces ) {
				int[] FOrd = FailOrd, FRot = FailRot;
				StripInvert s5 = new StripInvert();
				s5.m_bAnneal = s5.m_bHidOwn = true;
				bool bGood5;
				Prof.In( "invanneal" );
				List<int[]> R5 = s5._SolveStage( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood5 );
				Prof.Out( "invanneal" );
				AnnealLists++;
				sNote += " [annealed: " + s5.Note + "]";
				if( R5 != null ) { R = R5; bGood = bGood5; AnnealSolved++; }
				else { FailOrd = FOrd; FailRot = FRot; }
			}
			if( R != null ) Found++;
			if( R != null && bGood && Good != null ) SumFound++;
			return R;
		}

		// The orders of lists that draw some of this list's faces too (SibStart, --nosibstart): a mesh's LODs are cut from one art mesh, and
		// the faces two of them share stand much in one order.  Each: by face, its place in the other list's solved order or -1, and the
		// corner it went in from there.  A list all else leaves is searched with the wide moves from them: its faces that bring no vertex in,
		// whose places nothing else tells, put where the other list has them, or all it shares put in that list's order...
		public static bool SibStart = true;
		public static List<int[][]> Sibs;
		public static int SibTried, SibSolved;
		int[][] m_aSib;
		// (what these searches found for a list, kept while the mesh is worked on, as the passes over a mesh ask again with other sums: the
		// order, gone on from the next time, or none)
		class _SibKept { public string Note; public int[] Ord, Rot; }
		static Dictionary<ulong, _SibKept> _SibKeep = new Dictionary<ulong, _SibKept>();
		public static List<int[]> SolveSib( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> TargetStrips, int nLo, int[][] aInfo, int nBudget, int nSeed, Func<List<int[]>, bool> Good, out bool bGood, out string sNote, bool bOldOnly = false ) {
			ulong h = HashList( HashList( HashList( 29, ListFaces ) * 31, StripFaces ) * 31, TargetStrips );
			h = _HashOf( h, new[] { nLo, aInfo == null ? 0 : 1, nBudget, nSeed, SibStart && Sibs != null ? Sibs.Count : 0 } );
			if( aInfo != null ) h = HashList( h, aInfo );
			_SibKept x;
			List<int[]> R;
			if( _SibKeep.TryGetValue( h, out x ) ) {
				bGood = false;
				sNote = x.Note;
				if( x.Ord == null ) return null;
				StripInvert s = new StripInvert();
				StartOrd = (int[])x.Ord.Clone(); StartRot = (int[])x.Rot.Clone();
				try { R = s._Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood ); } finally { StartOrd = null; StartRot = null; }
				sNote = "from the order kept: " + s.Note;
				return R;
			}
#if LMTOOLS
			// (UNPASM_ORDDIR=<folder>: an order found elsewhere, "v,v,v v,v,v ..." in the VB's numbers, in a file of its own (*.ord): the one
			// that has just this list's faces is started from, and judged as any other)
			if( Environment.GetEnvironmentVariable( "UNPASM_ORDDIR" ) != null ) foreach( string sF in System.IO.Directory.GetFiles( Environment.GetEnvironmentVariable( "UNPASM_ORDDIR" ), "*.ord" ).OrderBy( f => f, StringComparer.Ordinal ) ) {
				List<int[]> FA = ListFaces.Concat( StripFaces ).ToList(), OF = System.IO.File.ReadAllText( sF ).Split( new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries ).Select( q => q.Split( ',' ).Select( int.Parse ).ToArray() ).ToList();
				if( OF.Count != FA.Count ) continue;
				int[] OrdF = new int[FA.Count], RotF = new int[FA.Count];
				bool[] ab = new bool[FA.Count];
				bool bAll = true;
				for( int i = 0; i < OF.Count && bAll; i++ ) {
					int[] q = OF[i];
					int nId = -1;
					for( int id = 0; id < FA.Count && nId < 0; id++ ) for( int r = 0; r < 3; r++ ) if( !ab[id] && FA[id][r] == q[0] && FA[id][(r + 1) % 3] == q[1] && FA[id][(r + 2) % 3] == q[2] ) { nId = id; RotF[id] = r; break; }
					if( nId < 0 ) { bAll = false; break; }
					ab[nId] = true; OrdF[i] = nId;
				}
				if( !bAll ) continue;
				StripInvert s = new StripInvert();
				StartOrd = OrdF; StartRot = RotF;
				try { R = s._Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood ); } finally { StartOrd = null; StartRot = null; }
				Console.WriteLine( "  orddir: {0} ({1} faces, {2}): {3}: {4}", System.IO.Path.GetFileName( sF ), FA.Count, aInfo == null ? "without collision" : "with collision", R == null ? "NOT right" : "right", s.Note );
				if( R == null && Drift ) {
					// (not right as it stands: Drift from it)
					s = new StripInvert();
					s.m_bDrift = s.m_bHidOwn = true;
					StartOrd = (int[])OrdF.Clone(); StartRot = (int[])RotF.Clone();
					try { R = s._Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood ); } finally { StartOrd = null; StartRot = null; }
					Console.WriteLine( "  orddir: drift from it: {0}: {1}", R == null ? "NOT right" : "right", s.Note );
				}
				if( R == null ) continue;
				if( Environment.GetEnvironmentVariable( "UNPASM_ORDOUT" ) != null ) System.IO.File.WriteAllText( Environment.GetEnvironmentVariable( "UNPASM_ORDOUT" ), string.Join( " ", R.Select( f => f[0] + "," + f[1] + "," + f[2] ) ) );
				sNote = "from " + System.IO.Path.GetFileName( sF ) + ": " + s.Note;
				_SibKeep[h] = new _SibKept { Note = sNote, Ord = (int[])LastOrd.Clone(), Rot = (int[])LastRot.Clone() };
				return R;
			}
#endif
			R = _SolveSibAll( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood, out sNote, bOldOnly );
			if( R == null && bOldOnly ) return null;		// (the rest is asked for later)
			_SibKeep[h] = new _SibKept { Note = sNote, Ord = R == null ? null : (int[])LastOrd.Clone(), Rot = R == null ? null : (int[])LastRot.Clone() };
			return R;
		}
		static List<int[]> _SolveSibAll( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> TargetStrips, int nLo, int[][] aInfo, int nBudget, int nSeed, Func<List<int[]>, bool> Good, out bool bGood, out string sNote, bool bOldOnly ) {
			bGood = false;
			sNote = "";
			int[] FOrd = FailOrd, FRot = FailRot;
			if( OldFirst && ListFaces.Concat( StripFaces ).Any( f => f.Max() < nLo ) ) {
				StripInvert s = new StripInvert();
				s.m_bOld = true;
				s.m_bWide = true;
				OldTried++;
				List<int[]> R = s._Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood );
				sNote += " [old vertices' faces by number: " + s.Note + "]";
				if( R != null ) { OldSolved++; return R; }
			}
			if( bOldOnly ) return null;
			if( Drift && ListFaces.Count + StripFaces.Count <= WideMaxFaces ) {
				for( int nW = 0; nW < 2; nW++ ) {
					StripInvert s = new StripInvert();
					s.m_bDrift = s.m_bHidOwn = s.m_bDriftAlone = true;
					s.m_bOld = nW == 1;
					if( nW == 1 && !ListFaces.Concat( StripFaces ).Any( f => f.Max() < nLo ) ) break;
					DriftTried++;
					List<int[]> R = s._Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood );
					sNote += " [drift: " + s.Note + "]";
					if( R != null ) { DriftSolved++; return R; }
				}
			}
			if( SibStart && Sibs != null ) foreach( int[][] S in Sibs ) {
				StripInvert s = new StripInvert();
				s.m_aSib = S;
				s.m_bWide = true;
				SibTried++;
				List<int[]> R = s._Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfo, nBudget, nSeed, Good, out bGood );
				sNote += " [from a list with " + S[0].Count( r => r >= 0 ) + " of its faces: " + s.Note + "]";
				if( R != null ) { SibSolved++; return R; }
			}
			FailOrd = FOrd; FailRot = FRot;
			return null;
		}
		// The search by many cheap runs (Drift, --nodrift): what the other searches leave wants several moves none of which gets the order
		// further by itself, and they take only moves that do or that the tables like.  Here any move is run: a face, a stretch of the
		// order or all the faces that hang together put elsewhere, or a face with no collision corner turned; one that loses nothing is
		// always kept (so the order drifts between its equals), one that loses rounds now and then.  Counts only, its own seed...
		public static bool Drift = true, SeatMoves = true;
		public static long DriftFaces = 60000000;		// (faces run since the last gain at most: 900,000 runs of a list of 67 faces; DriftMore times that in all)
		public static long DriftNear = 20000000;		// (the same where it starts from an order the annealing has nearly right)
		public static int DriftMore = 6, DriftBack = 20000;
		static readonly double[] s_afDrift = { 2.0, 1.2, 0.7, 0.4 };		// (how readily a loss is kept: another each time it goes back to the furthest)
		public static int DriftTried, DriftSolved;
		bool m_bDrift, m_bDriftAlone;
		public static bool OldSoon = true;				// (--nooldsoon)
		public static long DriftAlone = 100000;			// (where all else has left the list: runs since the last gain at most; 0: by DriftFaces only.  grzazomba00's 24 faces: 2 x 2.5 million runs, none solved)
		static int _DriftScore( Res R ) { return R.Solved ? int.MaxValue : R.Bad > R.Rounds ? (R.Rounds + 1) * 4 + R.Sub : R.Bad * 4 + (R.Off < 0 || R.Off >= 1000 ? 0 : R.Off == 1 ? 3 : R.Off <= 3 ? 2 : 1); }
		bool _Drift( ref int[] Ord, ref int[] Rot, ref Res Cur, int nSeed, out int nRuns ) {
			Random Rnd = new Random( nSeed ^ 0x2f6e2b1 );
			long nMax = DriftFaces / N;
#if LMTOOLS
			long nX;
			if( long.TryParse( Environment.GetEnvironmentVariable( "UNPASM_DRIFTFACES" ), out nX ) ) nMax = nX / N;
#endif
			if( m_bDriftAlone && DriftAlone > 0 ) nMax = Math.Min( nMax, DriftAlone );
			// (the faces that hang together over shared vertices)
			int[] Up = Enumerable.Range( 0, N ).ToArray();
			Func<int, int> Top = i => { while( Up[i] != i ) i = Up[i] = Up[Up[i]]; return i; };
			Dictionary<int, int> By = new Dictionary<int, int>();
			for( int id = 0; id < N; id++ ) foreach( int v in F0[id] ) { int q; if( By.TryGetValue( v, out q ) ) Up[Top( id )] = Top( q ); else By[v] = id; }
			int[] Comp = Enumerable.Range( 0, N ).Select( id => Top( id ) ).ToArray();
			int[] Free = Enumerable.Range( NList, N - NList ).Where( id => RotFix[id] < 0 ).ToArray();
			int[] O = Ord, R = Rot, BestO = Ord, BestR = Rot, Ord0 = Ord, Rot0 = Rot;
			int s = _DriftScore( Cur ), nBest = s;
			Res BestRes = Cur;
			int[] New = new int[N], Pick = new int[N], Rest = new int[N];
			// (the paired move, SeatMoves: a face that brings nothing in, and so stands nowhere by the first uses, put to the faces it hangs
			// together with, or where the compiled list goes on after them; and, as every face it passes then stands one place off, another
			// such face put across the same stretch the other way in the same move, so the places the reset points start from meet the
			// faces they met.  grdggltchmp 5317: 83 to between the pairs 79 80 and 85 86, 57 behind 55; alone each loses more than it wins...)
			List<int>[] Group = new List<int>[N];
			for( int id = 0; id < N; id++ ) { if( Group[Comp[id]] == null ) Group[Comp[id]] = new List<int>(); Group[Comp[id]].Add( id ); }
			int[] anFree = new int[N];
			bool[] abIn = new bool[MaxVS + 1];
			List<Tuple<int[], int[], int>> Was = new List<Tuple<int[], int[], int>> { Tuple.Create( Ord, Rot, s ) };
			long nSince = 0;
			nRuns = 0;
			int nCycle = 0;
			for( long n = 0; n < nMax * DriftMore * 4 && nSince < nMax && nRuns < nMax * DriftMore; n++ ) {
				int[] RT = R;
				int nKind = Rnd.Next( 100 );
				if( SeatMoves && Rnd.Next( 16 ) == 0 ) {
					// (the faces that hang together back in the order and turns they started in, in the places they stand in now: which experiment
					// comes out of them is their own order's doing, and moves that cost nothing before their round came may have spoilt it)
					List<int> G = Group[Comp[Rnd.Next( N )]];
					if( G.Count < 2 ) continue;
					int c = Comp[G[0]], n0 = 0;
					RT = (int[])R.Clone();
					foreach( int id in Ord0 ) if( Comp[id] == c ) { Pick[n0++] = id; RT[id] = Rot0[id]; }
					n0 = 0;
					for( int i = 0; i < N; i++ ) New[i] = Comp[O[i]] == c ? Pick[n0++] : O[i];
				} else if( SeatMoves && Rnd.Next( 2 ) == 0 ) {
					Array.Clear( abIn, 0, abIn.Length );
					int nFree = 0;
					for( int i = 0; i < N; i++ ) { bool bNew = false; foreach( int v in F0[O[i]] ) if( v >= Lo && !abIn[v] ) { abIn[v] = true; bNew = true; } if( !bNew ) anFree[nFree++] = O[i]; }
					if( nFree < 2 ) continue;
					int f = anFree[Rnd.Next( nFree )], nTo;
					List<int> G = Group[Comp[f]], L = O.ToList();
					int a = L.IndexOf( f );
					L.RemoveAt( a );
					if( G.Count > 1 && Rnd.Next( 2 ) == 0 ) { int g; do g = G[Rnd.Next( G.Count )]; while( g == f ); nTo = L.IndexOf( g ) + Rnd.Next( 2 ); }
					else {
						int nLast = G.Where( id => id < NList ).DefaultIfEmpty( -1 ).Max(), nFirst = G.Where( id => id < NList ).DefaultIfEmpty( -1 ).Min();
						if( nLast < 0 ) nTo = Rnd.Next( N );
						else if( Rnd.Next( 2 ) == 0 ) nTo = nLast + 1 < NList ? L.IndexOf( nLast + 1 ) : N - 1;
						else nTo = nFirst > 0 ? L.IndexOf( nFirst - 1 ) + 1 : 0;
					}
					L.Insert( nTo, f );
					for( int nMore = Rnd.Next( 3 ); nMore > 0; nMore-- ) {
						int h = anFree[Rnd.Next( nFree )];
						if( h == f ) continue;
						int p = L.IndexOf( h ), lo = Math.Min( a, nTo ), hi = Math.Max( a, nTo );
						L.RemoveAt( p );
						// (across the stretch the other way where it stands on the side for it, else anywhere)
						if( a < nTo && p >= hi ) L.Insert( Rnd.Next( lo + 1 ), h );
						else if( a > nTo && p <= lo ) L.Insert( Math.Min( N - 1, hi + Rnd.Next( N - hi ) ), h );
						else L.Insert( Rnd.Next( N ), h );
					}
					L.CopyTo( New );
				} else if( Free.Length > 0 && nKind < 15 ) {
					RT = (int[])R.Clone();
					int id = Free[Rnd.Next( Free.Length )];
					RT[id] = (RT[id] + 1 + Rnd.Next( 2 )) % 3;
					Array.Copy( O, New, N );
				} else {
					int a = Rnd.Next( N ), nP = 0, nR = 0, nTo;
					if( nKind < 45 ) {
						int c = Comp[O[a]];
						for( int i = 0; i < N; i++ ) if( Comp[O[i]] == c ) Pick[nP++] = O[i]; else Rest[nR++] = O[i];
						if( nR == 0 ) continue;
					} else {
						int nLen = nKind < 75 ? 1 : 2 + Rnd.Next( 1 + Rnd.Next( Math.Max( 1, Math.Min( N / 3, 24 ) ) ) );
						if( a + nLen > N ) nLen = N - a;
						if( nLen == N ) continue;
						for( int i = 0; i < N; i++ ) if( i >= a && i < a + nLen ) Pick[nP++] = O[i]; else Rest[nR++] = O[i];
					}
					if( nP > 1 && Rnd.Next( 12 ) == 0 ) Array.Reverse( Pick, 0, nP );
					nTo = Rnd.Next( 3 ) == 0 ? Math.Max( 0, Math.Min( nR, a + Rnd.Next( -6, 7 ) ) ) : Rnd.Next( nR + 1 );
					Array.Copy( Rest, 0, New, 0, nTo ); Array.Copy( Pick, 0, New, nTo, nP ); Array.Copy( Rest, nTo, New, nTo + nP, nR - nTo );
				}
				int[] RotN = new int[N], OrdN = _Rebuild( New, RT, RotN, new int[0] );
				if( OrdN == null || (RT == R && OrdN.SequenceEqual( O )) || !_Valid( OrdN, RotN ) ) continue;
				Res Rn = _Eval( OrdN, RotN, false );
				nRuns++; nSince++;
				int sN = _DriftScore( Rn );
				if( sN >= s || Rnd.NextDouble() < FixedMath.Exp( (sN - s) / s_afDrift[nCycle & 3] ) * 0.5 ) { O = OrdN; R = RotN; s = sN; }
				if( sN > nBest ) { Was.Add( Tuple.Create( OrdN, RotN, sN ) ); nBest = sN; BestO = OrdN; BestR = RotN; BestRes = Rn; nSince = 0; }
				if( Rn.Solved ) break;
				// (long without a gain: back to the furthest)
				if( nSince > 0 && nSince % DriftBack == 0 ) {
					// (every third time to one of the orders that were the furthest before: a dead end may lie in what an earlier step chose)
					nCycle++;
					O = BestO; R = BestR; s = nBest;
					if( nCycle % 3 == 2 && Was.Count > 1 ) { var w = Was[Rnd.Next( Was.Count - 1 )]; O = w.Item1; R = w.Item2; s = w.Item3; }
				}
			}
#if LMTOOLS
			if( Diag ) Console.WriteLine( "    inv:   drift: {0} runs, to round {1} of {2}{3}", nRuns, BestRes.Bad, BestRes.Rounds, BestRes.Solved ? ": solved" : "" );
#endif
#if LMTOOLS
			{ string sOut = Environment.GetEnvironmentVariable( "UNPASM_DRIFTOUT" ); if( sOut != null ) System.IO.File.WriteAllText( sOut, string.Join( " ", BestO.Select( id => F0[id][BestR[id]] + "," + F0[id][(BestR[id] + 1) % 3] + "," + F0[id][(BestR[id] + 2) % 3] ) ) ); }
#endif
			if( nBest <= _DriftScore( Cur ) ) return false;
			Ord = BestO; Rot = BestR; Cur = _Eval( Ord, Rot, true );
			return true;
		}

		// First orders for a list that draws faces on vertices an earlier list brought in (OldFirst, --nooldfirst; a mesh's later LODs): such a
		// face brings nothing in, so the first uses do not place it.  In the art they stand first, by their vertices' numbers: godt_statue
		// 1864's quads come out of the stripper as 236-292, 941-1028 ... 214-234, the input from the first reset point's place on and
		// round, as in the mesh's first list.  Before (or behind) the rest in the runs' order or a sweep's...
		public static bool OldFirst = true;
		public static int OldTried, OldSolved;
		bool m_bOld;
#if LMTOOLS
		// (UNPASM_MANYORDS=<file>: orders by the compiled faces' places, "id:turn id:turn ..." a line: each made valid (_Rebuild) and run; the best is
		// started from)
		bool _ManyOrds( string sFile, ref int[] OrdB, ref int[] RotB, ref Res CurB ) {
			int nLine = 0, nRun = 0, nBest = -1;
			int[] anHist = new int[400];
			HashSet<ulong> Seen = new HashSet<ulong>();
			m_bDrift = true;
			foreach( string sL in System.IO.File.ReadLines( sFile ) ) {
				nLine++;
				string[] as2 = sL.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				if( as2.Length != N ) continue;
				int[] O = new int[N], R = new int[N], RO = new int[N];
				for( int i = 0; i < N; i++ ) { string[] q = as2[i].Split( ':' ); O[i] = int.Parse( q[0] ); R[O[i]] = RotFix[O[i]] >= 0 ? RotFix[O[i]] : int.Parse( q[1] ); }
				int[] New = _Rebuild( O, R, RO, new int[0] );
				if( New == null || !_Valid( New, RO ) || !Seen.Add( _Hash( New ) ^ _Hash( RO ) ) ) continue;
				Res x = _Eval( New, RO, false );
				nRun++;
				anHist[Math.Min( 399, x.Bad )]++;
				int s = _DriftScore( x );
				if( s > nBest ) { nBest = s; OrdB = New; RotB = RO; CurB = x; }
				if( x.Solved ) break;
			}
			m_bDrift = false;
			Console.WriteLine( "  manyords: {0} lines, {1} run; best {2}; by wrong round: {3}", nLine, nRun, CurB == null ? "-" : CurB.Solved ? "SOLVED" : CurB.Bad + "/" + CurB.Rounds, string.Join( " ", Enumerable.Range( 0, 400 ).Where( i => anHist[i] > 0 ).Select( i => i + ":" + anHist[i] ) ) );
			if( CurB == null ) return false;
			CurB = _Eval( OrdB, RotB, true );
			int[] RotX = RotB;
			Console.WriteLine( "  manyords: best order {0}", string.Join( " ", Array.ConvertAll( OrdB, id => id + ":" + RotX[id] ) ) );
			return true;
		}
#endif
		int[] _OldOrder( int[] RotOut, int nWay ) {
			int[] RotB = null, Base = null;
			if( nWay >= 2 ) { if( PosOf == null ) return null; int w = nWay / 2 - 1; Base = _SweepOrder( out RotB, (w & 1) == 0, (w & 2) != 0 ); }
			else for( int nPolicy = 0; nPolicy <= 4 && Base == null; nPolicy++ ) {
				RotB = RotFix.Select( r => Math.Max( r, 0 ) ).ToArray();
				Base = nPolicy == 4 ? _FirstOrder( RotB, true ) : _RunOrder( RotB, nPolicy );
				if( Base != null && !_Valid( Base, RotB ) ) Base = null;
			}
			if( Base == null ) return null;
			int[] Old = Base.Where( id => F0[id].Max() < Lo ).OrderBy( id => F0[id].Min() ).ToArray(), New = Base.Where( id => F0[id].Max() >= Lo ).ToArray();
			if( Old.Length == 0 || New.Length == 0 ) return null;
			return _Rebuild( ((nWay & 1) == 0 ? Old.Concat( New ) : New.Concat( Old )).ToArray(), RotB, RotOut, new int[0] );
		}
		int[] _SibOrder( int[] RotOut, bool bAll ) {
			int[] Rot0 = null, Base = null;
			for( int nPolicy = 0; nPolicy <= 4; nPolicy++ ) {
				Rot0 = RotFix.Select( r => Math.Max( r, 0 ) ).ToArray();
				Base = nPolicy == 4 ? _FirstOrder( Rot0, true ) : _RunOrder( Rot0, nPolicy );
				if( Base != null && _Valid( Base, Rot0 ) ) break;
				Base = null;
			}
			if( Base == null ) return null;
			_Intro( Base );
			bool[] abMove = new bool[N];
			for( int i = 0; i < N; i++ ) abMove[Base[i]] = m_aSib[0][Base[i]] >= 0 && (bAll || _IntroN[Base[i]] == 0);
			// (each shared face after the one before it in the other list's order; the others stay behind the face they stood behind)
			int[] Shared = Enumerable.Range( 0, N ).Where( id => m_aSib[0][id] >= 0 ).OrderBy( id => m_aSib[0][id] ).ToArray();
			List<int>[] After = new List<int>[N + 1];
			for( int i = 0; i <= N; i++ ) After[i] = new List<int>();
			int nWas = N;
			foreach( int id in Shared ) { if( abMove[id] ) After[nWas].Add( id ); nWas = id; }
			int nPrev = N;
			foreach( int id in Base ) if( !abMove[id] ) { After[nPrev].Add( id ); nPrev = id; }
			List<int> Pref = new List<int>();
			Stack<int> Todo = new Stack<int>();
			foreach( int id in Enumerable.Reverse( After[N] ) ) Todo.Push( id );
			// (a face's shared followers right behind it, then the rest of the base)
			while( Todo.Count > 0 ) {
				int id = Todo.Pop();
				Pref.Add( id );
				foreach( int q in After[id].Where( q => !abMove[q] ) ) Todo.Push( q );
				foreach( int q in After[id].Where( q => abMove[q] ) ) Todo.Push( q );
			}
			if( Pref.Count != N ) return null;
			int[] RotIn = new int[N];
			for( int id = 0; id < N; id++ ) RotIn[id] = RotFix[id] >= 0 ? RotFix[id] : m_aSib[1][id] >= 0 ? m_aSib[1][id] : Rot0[id];
			return _Rebuild( Pref.ToArray(), RotIn, RotOut, new int[0] );
		}

		// The strips' first faces turned (WideSearch): where every round is right and the strips come out in another order, and
		// nothing says from which corner a face went in.  SplitUpStripsAndOptimize takes the strip of the most vertex-cache hits
		// next, and UpdateCacheStrip puts a face's vertices in the cache in the order of its corners: of a strip's first face all
		// three, so its turn is in the cache's order and in every count after it, though the strip's indices are the same
		// (gocc_sky02 list 0: the art's order, each face from its compiled corner, has every round right and the strips out as
		// 0 1 2 6 4 5 3).  Each such face alone, then two, then (TurnFirstAll faces or fewer) all together...
		bool _TurnFirst( int[] Ord, ref int[] Rot, ref Res Cur ) {
			// (with the ids: without them what this run kept, by place, was taken for the faces of the runs after it, 12/22-12/23)
			Sim.Init( _FV( Ord, Rot ), N, MaxVS, StripSim.MemoIds ? Ord : null );
			while( Sim.Round() ) { }
			Sim.Finish();
			List<int> C = new List<int>();
			foreach( var p in Sim.BigPieces ) {
				for( int i = 0; i < p.Count; i += 4 ) {
					if( p[i] < 0 ) continue;
					int id = Ord[p[i]];
					if( RotFix[id] < 0 && !C.Contains( id ) ) C.Add( id );
					break;
				}
			}
			if( C.Count == 0 ) return false;
			int[] BestR = null;
			Res BestRes = Cur;
			int nRuns = 0;
			int[] anT = new int[C.Count];
			int[] Rot0 = Rot;
			Func<bool> Try = () => {
				int[] RotN = (int[])Rot0.Clone();
				for( int i = 0; i < C.Count; i++ ) RotN[C[i]] = (Rot0[C[i]] + anT[i]) % 3;
				int[] RotW = (int[])RotN.Clone();
				if( !_Valid( Ord, RotN ) ) return false;
				for( int i = 0; i < C.Count; i++ ) if( RotN[C[i]] != RotW[C[i]] ) return false;
				Res Rn = _Eval( Ord, RotN, true );
				nRuns++;
				if( Rn.Better( BestRes ) ) { BestRes = Rn; BestR = RotN; }
				return Rn.Solved;
			};
			bool bSolved = false;
			for( int i = 0; i < C.Count && !bSolved; i++ ) for( int t = 1; t < 3 && !bSolved; t++ ) { anT[i] = t; bSolved = Try(); anT[i] = 0; }
			for( int i = 0; i < C.Count && !bSolved; i++ ) for( int j = i + 1; j < C.Count && !bSolved && nRuns < TurnFirstRuns; j++ ) for( int t = 1; t < 9 && !bSolved; t++ ) {
				if( t % 3 == 0 || t / 3 == 0 ) continue;
				anT[i] = t % 3; anT[j] = t / 3;
				bSolved = Try();
				anT[i] = 0; anT[j] = 0;
			}
			if( !bSolved && C.Count <= TurnFirstAll ) {
				int nAll = 1;
				for( int i = 0; i < C.Count; i++ ) nAll *= 3;
				for( int n = 1; n < nAll && !bSolved && nRuns < TurnFirstRuns; n++ ) {
					int q = n, nSet = 0;
					for( int i = 0; i < C.Count; i++ ) { anT[i] = q % 3; q /= 3; if( anT[i] != 0 ) nSet++; }
					if( nSet < 3 ) continue;
					bSolved = Try();
				}
			}
#if LMTOOLS
			if( Diag ) Console.WriteLine( "    inv:   wide: the strips' first faces turned ({0} free: {1}), {2} runs: {3}", C.Count, string.Join( ",", C ), nRuns, bSolved ? "solved" : BestR != null ? "further: " + BestRes.Sub + " places (" + Cur.Sub + ")" : "nothing" );
#endif
			if( BestR == null ) return false;
			Rot = BestR; Cur = BestRes;
			WideTurns++;
			return true;
		}

		// The moves the tables like at an order's wrong round (WideSearch): as the search's own (a face to a reset start or a reset
		// face's place or next to one, alone, with the faces it cannot pass, or with the order built again around it), and to the
		// two ends of the order; the best by the tables first, then the nearest.  { from, to, kind }...
		List<int[]> _WideCands( int[] Ord, int[] Rot, Res Cur, List<Tab> T ) {
			int r = Cur.Bad;
			int[] anPos = new int[N];
			for( int i = 0; i < N; i++ ) anPos[Ord[i]] = i;
			List<int> Smp0 = _SamplesOf( Ord, Cur.StrRound, r, T[r].Starts ).ToList();
			bool bCons0;
			int nOff0;
			_Winner( Smp0, T[r], out bCons0, out nOff0 );
			HashSet<int> To = new HashSet<int>();
			for( int k = 0; k < T[r].Starts.Length; k++ ) for( int d = -WideNear; d <= WideNear; d++ ) To.Add( Math.Max( 0, Math.Min( N - 1, T[r].Starts[k] + d ) ) );
			foreach( int id in Smp0 ) for( int d = -WideNear; d <= WideNear; d++ ) To.Add( Math.Max( 0, Math.Min( N - 1, anPos[id] + d ) ) );
			{
				int nBestCtr = Bnd.Max();
				if( r == 0 && nBestCtr > 0 ) { int p = Enumerable.Range( 0, N ).First( i => Bnd[Ord[i]] == nBestCtr ); To.Add( p ); if( p > 0 ) To.Add( p - 1 ); }
			}
			To.Add( 0 ); To.Add( N - 1 );
			_Intro( Ord );
			bool[] abIntro = new bool[N];
			foreach( int i in Enumerable.Range( 0, N ).Where( i => Cur.StrRound[Ord[i]] >= r && T[r].BestVal[Ord[i]] > 0 && T[r].BestCons[Ord[i]] ).OrderByDescending( i => T[r].BestVal[Ord[i]] ).ThenBy( i => i ).Take( IntroFaces ) ) abIntro[i] = true;
			foreach( int id in Smp0 ) abIntro[anPos[id]] = true;
			List<KeyValuePair<long, int[]>> Cands = new List<KeyValuePair<long, int[]>>();
			int[] RotTry = new int[N], RotTry2 = new int[N];
			for( int a = 0; a < N; a++ ) {
				for( int nKind = 0; nKind < (abIntro[a] ? 2 : 1); nKind++ ) {
					foreach( int b in (WideShort > 0 ? To.Concat( Enumerable.Range( a - WideShort, 2 * WideShort + 1 ).Where( x => x >= 0 && x < N && !To.Contains( x ) ) ) : To) ) {
						if( a == b ) continue;
						int[] New = nKind == 0 ? _Shift( Ord, a, b, Rot, RotTry ) : _IntroMove( Ord, a, b, Rot, RotTry );
						if( New == null ) continue;
						if( nKind == 1 ) {
							int[] ShiftNew = _Shift( Ord, a, b, Rot, RotTry2 );
							if( ShiftNew != null && ShiftNew.SequenceEqual( New ) ) continue;
						}
						bool bSame = true, bOther = false;
						for( int q = 0; q < r && bSame; q++ ) {
							bool bC;
							int nO;
							if( _Winner( _SamplesOf( New, Cur.StrRound, q, T[q].Starts ), T[q], out bC, out nO ) != Cur.WinFace[q] ) { bSame = false; bOther = bC; }
						}
						long nKey;
						if( !bSame ) {
							if( !bOther ) continue;
							nKey = 3000;
						} else {
							bool bCons;
							int nOff;
							List<int> S = _SamplesOf( New, Cur.StrRound, r, T[r].Starts );
							_Winner( S, T[r], out bCons, out nOff );
							if( !bCons && nOff > nOff0 ) continue;
							if( !bCons && nOff == nOff0 ) { if( S.SequenceEqual( Smp0 ) ) continue; nKey = 2500; }
							else nKey = bCons ? 0 : 1 + nOff;
						}
						Cands.Add( new KeyValuePair<long, int[]>( nKey * 100000L + Math.Abs( a - b ), new[] { a, b, nKind } ) );
					}
				}
			}
			return Cands.OrderBy( c => c.Key ).Select( c => c.Value ).ToList();
		}

		// The furthest order first (WideSearch): the search above takes the first move that gets an order further and never goes
		// back on it; here every move of a batch that gets the order further is kept as an order of its own, and the search goes on
		// from the furthest of them all, an order losing a round's worth for each batch already run from it: so an order that
		// goes nowhere gives way to the ones passed by.  Bounded by runs (WideRuns)...
		public static int WideRuns = 6000, WideRunFaces = 720000, WideBatch = 40, WideStep = 1;
		public static int WideNear = 1, WideShort = 0;
#if LMTOOLS
		static StripInvert() {
			int n;
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_WIDERUNS" ), out n ) ) WideRuns = n;
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_WIDEBATCH" ), out n ) ) WideBatch = n;
			// (lab, agent 8: the wide search also from the sweep's first orders; a move's places up to WideNear from a reset start or
			// reset face; every face also up to WideShort places from where it stands)
			if( Environment.GetEnvironmentVariable( "UNPASM_WIDESWEEP" ) == "1" ) WideSweep = true;
			if( Environment.GetEnvironmentVariable( "UNPASM_WIDESWEEP" ) == "0" ) WideSweep = false;
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_WIDENEAR" ), out n ) ) WideNear = n;
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_WIDESHORT" ), out n ) ) WideShort = n;
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_SHORTCLIMB" ), out n ) ) ShortClimb = n;
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_SHORTCLIMBRUNS" ), out n ) ) ShortClimbRuns = n;
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_SHORTPAIRNEAR" ), out n ) ) ShortPairNear = n;
			double fAH;
			if( double.TryParse( Environment.GetEnvironmentVariable( "UNPASM_ANNEALHOT" ), out fAH ) ) { AnnealHot = fAH; AnnealCold = Math.Min( AnnealCold, fAH / 4 ); }
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_FORCERUNS" ), out n ) ) { ForceRuns = n; ForceRunFaces = int.MaxValue; }
			if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_FORCESIDE" ), out n ) ) ForceSide = n;
			if( Environment.GetEnvironmentVariable( "UNPASM_FORCECLIMB" ) == "0" ) ForceClimb = false;
		}
#endif
		class WState {
			public int[] Ord, Rot;
			public Res R;
			public List<int[]> Cands;
			public List<Tab> T;
			public int At, Batches, Seq, Kept, Lin;
		}
		// (an order by the tables of the order S it was made from: -1 a round before goes wrong, 3000 a round before goes to
		// another right experiment, 0 the wrong round comes right, 1 + n: n reset faces in the way of a right one)
		long _ProxyKey( int[] New, WState S ) {
			int r = S.R.Bad;
			bool bC;
			int nO;
			for( int q = 0; q < r; q++ ) {
				if( _Winner( _SamplesOf( New, S.R.StrRound, q, S.T[q].Starts ), S.T[q], out bC, out nO ) != S.R.WinFace[q] ) return bC ? 3000 : -1;
			}
			_Winner( _SamplesOf( New, S.R.StrRound, r, S.T[r].Starts ), S.T[r], out bC, out nO );
			return bC ? 0 : 1 + nO;
		}
		// Two moves at once (WideSearch): where no one move the tables like gets an order further.  A reset point's place is fixed,
		// so a face that stands early where the art had it late puts every reset face between one place off: the round then needs
		// that face put off AND the right face brought to its reset place, and neither alone shows in the round (gomkskiff00
		// list 0: face 82 from place 2 to the end and face 86 from 67 to 62; either alone leaves round 0 wrong).  First moves: every
		// face to the end and to the front, and the WidePairFirst moves the tables liked best; second moves: every face to the
		// reset starts and the ends.  The pairs the tables say put the round right are run, the nearest first, WidePairRuns at most...
		public static int WidePairFirst = 60, WidePairRuns = 160, WidePairKeep = 24, WidePairFaces = 320, WidePairStages = 8, WidePairs;
		int _WidePairs( WState S, bool bRoot, List<WState> Open, HashSet<ulong> Seen, List<int> LinRuns, ref int nRuns, ref int nSeq, ref int nLins, ref WState Best, ref bool bSolved ) {
			int r = S.R.Bad;
			List<int> To = new List<int>();
			for( int k = 0; k < S.T[r].Starts.Length; k++ ) for( int d = -1; d <= 1; d++ ) { int b = Math.Max( 0, Math.Min( N - 1, S.T[r].Starts[k] + d ) ); if( !To.Contains( b ) ) To.Add( b ); }
			if( !To.Contains( 0 ) ) To.Add( 0 );
			if( !To.Contains( N - 1 ) ) To.Add( N - 1 );
			List<int[]> M1 = new List<int[]>();
			for( int a = 0; a < N; a++ ) { if( a != N - 1 ) M1.Add( new[] { a, N - 1 } ); if( a != 0 ) M1.Add( new[] { a, 0 } ); }
			foreach( int[] c in S.Cands.Where( c => c[2] == 0 ).Take( WidePairFirst ) ) M1.Add( new[] { c[0], c[1] } );
			List<KeyValuePair<long, int[][]>> P = new List<KeyValuePair<long, int[][]>>();
			int[] Rot1 = new int[N], Rot2 = new int[N];
			HashSet<ulong> Had = new HashSet<ulong>();
			int nM1 = -1;
			foreach( int[] m1 in M1 ) {
				nM1++;
				int nRank = 0;
				_Intro( S.Ord );
				int[] O1 = _Shift( S.Ord, m1[0], m1[1], S.Rot, Rot1 );
				if( O1 == null || !Had.Add( _Hash( O1 ) ) ) continue;
				// (one that takes a round before wrong by itself is not gone on from)
				if( _ProxyKey( O1, S ) < 0 ) continue;
				int[] R1 = (int[])Rot1.Clone();
				_Intro( O1 );
				for( int a2 = 0; a2 < N; a2++ ) {
					foreach( int b2 in To ) {
						if( a2 == b2 ) continue;
						int[] O2 = _Shift( O1, a2, b2, R1, Rot2 );
						if( O2 == null ) continue;
						if( _ProxyKey( O2, S ) != 0 ) continue;
						// (each first move's pairs in turn: its nearest second move, then every first move's next)
						P.Add( new KeyValuePair<long, int[][]>( (long)Math.Abs( a2 - b2 ) * 100000L + nM1, new[] { O2, (int[])Rot2.Clone(), new[] { nM1 } } ) );
						nRank++;
					}
				}
			}
			int nTried = 0, nKept = 0;
			{
				// (ranked within their first move)
				Dictionary<int, int> Rank = new Dictionary<int, int>();
				List<KeyValuePair<long, int[][]>> P2 = new List<KeyValuePair<long, int[][]>>();
				foreach( var kv in P.OrderBy( c => c.Key ) ) {
					int n;
					Rank.TryGetValue( kv.Value[2][0], out n );
					Rank[kv.Value[2][0]] = n + 1;
					P2.Add( new KeyValuePair<long, int[][]>( n * 100000000L + kv.Value[2][0], kv.Value ) );
				}
				P = P2;
			}
			foreach( var kv in P.OrderBy( c => c.Key ) ) {
				if( nTried >= WidePairRuns || bSolved ) break;
				int[] New = kv.Value[0], NewRot = kv.Value[1];
				if( !Seen.Add( _Hash( New ) ^ _Hash( NewRot ) ) ) continue;
				Res Rn = _Eval( New, NewRot, true );
				nRuns++;
				nTried++;
				if( !Rn.Solved && Rn.Bad <= S.R.Bad ) continue;
				if( !Rn.Solved && nKept >= WidePairKeep ) continue;
				nKept++;
				WState Sn = new WState { Ord = New, Rot = NewRot, R = Rn, Seq = ++nSeq, Lin = S.Lin };
				if( bRoot ) { Sn.Lin = ++nLins; LinRuns.Add( 0 ); }
				Open.Add( Sn );
				if( Rn.Better( Best.R ) ) Best = Sn;
				if( Rn.Solved ) bSolved = true;
			}
			if( nKept > 0 ) WidePairs++;
#if LMTOOLS
			if( Diag ) Console.WriteLine( "    inv:   wide: two moves at once from round {0} of {1} (order {2}): {3} pairs the tables like, {4} run, {5} further", S.R.Bad, S.R.Rounds, S.Seq, P.Count, nTried, nKept );
#endif
			return nKept;
		}
		// Short moves judged by the stripper, not by the tables (agent 8, lab; ShortClimb = the places a face may go either way, 0 =
		// off): grmrrata_00 list 599's order in the reference .ape is 6 moves of 1-3 places from the sweep's first order, each but
		// one getting the order a round further, and of 3 of them the tables say the face would not do, of 2 the new place is 2 and
		// 3 from a reset start: no candidate of the searches.  Every face moved up to ShortClimb places, dragged and rebuilt; the
		// first move that gets the order further is taken and the pass begun again from the place before it; where none does,
		// the pass ends.  Bounded by runs (ShortClimbRuns)...
		// (on since agent 8's runs: 3 places, pairs within 4 of a reset face: grmrrata_00 list 599 solved in 2,860 runs, its strips the
		// art's index for index; --noshortmoves, --shortmoves <places> <pair places>)
		public static int ShortClimb = 3, ShortClimbRuns = 12000, ShortClimbFaces = 2000000, ShortPairRuns = 4000, ShortClimbs, ShortClimbSteps, ShortSolved;
		int m_nShortRuns, m_nShortSteps, m_nShortMax;
		bool _ShortClimbPass( ref int[] Ord, ref int[] Rot, ref Res Cur, HashSet<ulong> Seen ) {
			bool bAny = false;
			int nFrom = 0;
			while( !Cur.Solved && m_nShortRuns < m_nShortMax ) {
				bool bStep = false;
				_Intro( Ord );
				for( int i = 0; i < N && !bStep; i++ ) {
					int a = (nFrom + i) % N;
					for( int d = 1; d <= ShortClimb && !bStep; d++ ) {
						for( int nSign = -1; nSign <= 1 && !bStep; nSign += 2 ) {
							int b = a + nSign * d;
							if( b < 0 || b >= N ) continue;
							for( int nKind = 0; nKind < 2 && !bStep; nKind++ ) {
								int[] NewRot = new int[N];
								int[] New = nKind == 0 ? _Shift( Ord, a, b, Rot, NewRot ) : _IntroMove( Ord, a, b, Rot, NewRot );
								if( New == null || !Seen.Add( _Hash( New ) ^ _Hash( NewRot ) ) ) continue;
								Res Rn = _Eval( New, NewRot, true );
								m_nShortRuns++;
								if( m_nShortRuns >= m_nShortMax ) { i = N; d = ShortClimb + 1; nSign = 2; break; }
								if( !Rn.Solved && Rn.Bad <= Cur.Bad ) continue;
#if LMTOOLS
								if( Diag ) Console.WriteLine( "    inv:   short: face {0} {1} -> {2} {3}: round {4} -> {5}{6}; runs {7}", Ord[a], a, b, nKind == 0 ? "dragged" : "rebuilt", Cur.Bad, Rn.Bad, Rn.Solved ? " SOLVED" : "", m_nShortRuns );
#endif
								Ord = New; Rot = NewRot; Cur = Rn;
								bStep = true; bAny = true; m_nShortSteps++;
								nFrom = Math.Max( 0, Math.Min( a, b ) - 1 );
							}
						}
					}
				}
				// (no one short move: two at once, both by the wrong round's reset faces)
				if( !bStep && ShortPairNear > 0 && !Cur.Solved && m_nShortRuns < m_nShortMax && _ShortPair( ref Ord, ref Rot, ref Cur, Seen ) ) { bStep = true; bAny = true; m_nShortSteps++; nFrom = 0; }
				if( !bStep ) break;
			}
			return bAny;
		}
		// (two short moves at once: each of a face standing, or put, within ShortPairNear places of a reset face of the wrong round;
		// the first is one that leaves the wrong round where it is)
		public static int ShortPairNear = 4, ShortPairs;
		bool _ShortPair( ref int[] Ord, ref int[] Rot, ref Res Cur, HashSet<ulong> Seen ) {
			if( Cur.Samples.Count <= Cur.Bad ) return false;
			int[] anPos = new int[N];
			for( int i = 0; i < N; i++ ) anPos[Ord[i]] = i;
			bool[] abNear = new bool[N];
			foreach( int id in Cur.Samples[Cur.Bad] ) for( int d = -ShortPairNear; d <= ShortPairNear; d++ ) { int q = anPos[id] + d; if( q >= 0 && q < N ) abNear[q] = true; }
			List<int[]> M = new List<int[]>();
			for( int a = 0; a < N; a++ ) for( int d = 1; d <= ShortClimb; d++ ) for( int nSign = -1; nSign <= 1; nSign += 2 ) {
				int b = a + nSign * d;
				if( b < 0 || b >= N || (!abNear[a] && !abNear[b]) ) continue;
				M.Add( new[] { a, b, 0 } ); M.Add( new[] { a, b, 1 } );
			}
			int nBad = Cur.Bad, nRuns0 = m_nShortRuns;
			HashSet<ulong> Had = new HashSet<ulong>();
			foreach( int[] m1 in M ) {
				_Intro( Ord );
				int[] Rot1 = new int[N];
				int[] O1 = m1[2] == 0 ? _Shift( Ord, m1[0], m1[1], Rot, Rot1 ) : _IntroMove( Ord, m1[0], m1[1], Rot, Rot1 );
				if( O1 == null || !Had.Add( _Hash( O1 ) ^ _Hash( Rot1 ) ) ) continue;
				Res R1 = _Eval( O1, Rot1, true );
				m_nShortRuns++;
				if( R1.Solved || R1.Bad != nBad ) continue;
				_Intro( O1 );
				foreach( int[] m2 in M ) {
					if( m_nShortRuns >= m_nShortMax || m_nShortRuns - nRuns0 >= ShortPairRuns ) return false;
					int[] Rot2 = new int[N];
					int[] O2 = m2[2] == 0 ? _Shift( O1, m2[0], m2[1], Rot1, Rot2 ) : _IntroMove( O1, m2[0], m2[1], Rot1, Rot2 );
					if( O2 == null || !Seen.Add( _Hash( O2 ) ^ _Hash( Rot2 ) ) ) continue;
					Res R2 = _Eval( O2, Rot2, true );
					m_nShortRuns++;
					if( !R2.Solved && R2.Bad <= nBad ) continue;
#if LMTOOLS
					if( Diag ) Console.WriteLine( "    inv:   short pair: face {0} {1} -> {2} {3}, then face {4} {5} -> {6} {7}: round {8} -> {9}{10}; {11} moves, runs {12}", Ord[m1[0]], m1[0], m1[1], m1[2] == 0 ? "dragged" : "rebuilt", O1[m2[0]], m2[0], m2[1], m2[2] == 0 ? "dragged" : "rebuilt", nBad, R2.Bad, R2.Solved ? " SOLVED" : "", M.Count, m_nShortRuns - nRuns0 );
#endif
					Ord = O2; Rot = Rot2; Cur = R2; ShortPairs++;
					return true;
				}
			}
#if LMTOOLS
			if( Diag ) Console.WriteLine( "    inv:   short pair: none from round {0}; {1} moves, runs {2}", nBad, M.Count, m_nShortRuns - nRuns0 );
#endif
			return false;
		}
		// ForceClimb (agent 8m): an order judged by a FORCED run: at a round that commits something the compiled list has not, a right
		// experiment is committed in its place (a reset face's where one is right, else the best right one of any face) and the run
		// goes on, so every round of the order is judged, not only those before the first wrong one.  The count of wrong rounds is
		// what the moves bring down: a move that puts one late round right shows at once, where the first wrong round stays put
		// (the lists whose rounds need several moves together: no one of them gets the first wrong round further).
		// In the wide pass only, after the beam and the short moves, taken only where it solves the list; --noforceclimb...
		public static bool ForceClimb = true;
#if LMTOOLS
		static bool s_bForceFirst = Environment.GetEnvironmentVariable( "UNPASM_FORCEFIRST" ) == "1";		// (lab: the climb at once, without the beam and the short moves)
#else
		const bool s_bForceFirst = false;
#endif
		public static int ForceRuns = 8000, ForceRunFaces = 30000000, ForceRounds = 4, ForceSide = 12, ForcePairs = 24, ForcePairSlack = 1100, ForcePairMoves, ForceClimbs, ForceSolved, ForceSteps;
		int m_nForceRuns, m_nForceSteps;
		class FRes {
			public int Wrong, Dead, Off, Rounds;
			public List<int> Bad = new List<int>();				// (the wrong rounds)
			public List<int[]> BadSmp = new List<int[]>();		// (their reset faces, in order)
			public List<int[]> BadOff = new List<int[]>();		// (those of them in the way)
			public List<int[]> BadStarts = new List<int[]>();
			public List<int[]> BadWant = new List<int[]>();		// (the faces whose best experiment is right there)
			public List<int> BadPick = new List<int>();			// (the face whose experiment was committed)
			public ulong Sig;				// (of the wrong rounds and their reset faces)
			public long Cost { get { return (long)Dead * 1000000 + (long)Wrong * 1000 + Off; } }
		}
		int[] _FcStart;
		FRes _EvalF( int[] Ord, int[] Rot, bool bRecord ) {
			FRes R = new FRes();
			if( m_bHidOwn ) _HidBase();
			int[] anFV = _FV( Ord, Rot );
			Sim.Init( anFV, N, MaxVS, Ord );
			bool[] InTemp = new bool[N + TStrips.Count];
			s_nConsRun++;
			int nRound = 0;
			Sim.Hold = true;
			try {
				while( true ) {
					int[] Starts = bRecord ? Sim.PeekStarts() : null;
					bool bMore = Sim.Round();
					if( Sim.RoundBest >= 0 ) {
						SExp W = Sim.RoundWon;
						if( _Cons( W, Ord, InTemp, true ) ) Sim.CommitAt( Sim.RoundWonAt, W );
						else {
							// (the reset faces' best experiments: the right one worth most, the first of them; those in its way)
							int[] Smp = Sim.RoundFaces.Where( f => f >= 0 ).ToArray();
							SExp[] X = new SExp[Smp.Length];
							bool[] abCons = new bool[Smp.Length];
							float fCons = -1;
							int nPick = -1;
							for( int k = 0; k < Smp.Length; k++ ) {
								int j;
								X[k] = Sim.BestExperiment( Smp[k], out j );
								abCons[k] = _Cons( X[k], Ord, InTemp, false );
								if( abCons[k] && X[k].Val > fCons ) { fCons = X[k].Val; nPick = k; }
							}
							int nOff = 0;
							bool bPast = false;
							List<int> Offs = bRecord ? new List<int>() : null;
							for( int k = 0; k < Smp.Length; k++ ) {
								if( abCons[k] && X[k].Val == fCons ) bPast = true;
								if( !abCons[k] && (X[k].Val > fCons || (X[k].Val == fCons && !bPast)) ) { nOff++; if( bRecord ) Offs.Add( Ord[Smp[k]] ); }
							}
							int nPickAt = nPick >= 0 ? Smp[nPick] : -1;
							SExp XP = nPick >= 0 ? X[nPick] : null;
							List<int> Want = bRecord ? new List<int>() : null;
							if( nPick < 0 || bRecord ) {
								// (no reset face has a right one: the best right one of any face, the first of them)
								// (and how near a reset start the nearest right face is: the faces not in a strip a reset point meets before it)
								float fAny = -1;
								if( _FcStart == null || _FcStart.Length < N ) _FcStart = new int[N];
								int[] St = Sim.RoundStarts;
								for( int p = 0; p < N; p++ ) _FcStart[p] = 0;
								for( int k = 0; k < Sim.RoundStartCount; k++ ) _FcStart[St[k]] = 1;
								// (from the last start before the end, going round)
								int nSince = -1, nNear = int.MaxValue;
								for( int p = 0; p < N; p++ ) { if( _FcStart[p] != 0 ) nSince = 0; if( nSince >= 0 && Sim.StripId[p] < 0 ) nSince++; }
								for( int p = 0; p < N; p++ ) {
									if( _FcStart[p] != 0 ) nSince = 0;
									if( Sim.StripId[p] >= 0 ) continue;
									int j;
									SExp x = Sim.BestExperiment( p, out j );
									bool bC = _Cons( x, Ord, InTemp, false );
									if( bC ) {
										if( bRecord ) Want.Add( Ord[p] );
										if( nPick < 0 && x.Val > fAny ) { fAny = x.Val; nPickAt = p; XP = x; }
										if( nSince >= 0 && nSince < nNear ) nNear = nSince;
										// (or the places to the next start: a face put before it each)
										for( int k = 0; k < Sim.RoundStartCount; k++ ) if( St[k] >= p && St[k] - p < nNear ) nNear = St[k] - p;
									}
									if( nSince >= 0 ) nSince++;
								}
								if( nPick < 0 ) nOff = 20 + Math.Min( nNear, 400 );
							}
							R.Wrong++;
							R.Sig = (R.Sig ^ (ulong)(uint)nRound) * 0x9E3779B97F4A7C15UL;
							foreach( int q in Smp ) R.Sig = (R.Sig ^ (ulong)(uint)Ord[q]) * 0x9E3779B97F4A7C15UL;
							R.Off += nOff;
							if( bRecord ) {
								R.Bad.Add( nRound );
								R.BadSmp.Add( Smp.Select( q => Ord[q] ).ToArray() );
								R.BadOff.Add( Offs.ToArray() );
								R.BadStarts.Add( Starts );
								R.BadWant.Add( Want.ToArray() );
								R.BadPick.Add( nPickAt < 0 ? -1 : Ord[nPickAt] );
							}
							if( nPickAt < 0 ) {
								// (no face's best experiment is right: the run ends here, the faces left counted)
								for( int p = 0; p < N; p++ ) if( Sim.StripId[p] < 0 ) R.Dead++;
								break;
							}
							_Cons( XP, Ord, InTemp, true );
							Sim.CommitAt( nPickAt, XP );
						}
						nRound++;
					}
					if( !bMore ) break;
				}
			} finally { Sim.Hold = false; }
			R.Rounds = nRound;
			return R;
		}
#if LMTOOLS
		void _ForceDump( int[] Ord, FRes F, string sWhat ) {
			Console.WriteLine( "    inv:   forced{0}: {1} wrong rounds of {2}, {3} faces left dead, {4} in the way: rounds {5}", sWhat, F.Wrong, F.Rounds, F.Dead, F.Off, string.Join( " ", F.Bad ) );
			if( !Diag2 && F.Wrong > 5 ) return;
			int[] anPos = new int[N];
			for( int i = 0; i < N; i++ ) anPos[Ord[i]] = i;
			for( int k = 0; k < F.Bad.Count; k++ ) Console.WriteLine( "    inv:     forced round {0}: reset {1} (starts {2}); in the way {3}; right: {4}; committed from {5}", F.Bad[k], string.Join( ",", F.BadSmp[k].Select( id => id + "@" + anPos[id] ) ), string.Join( ",", F.BadStarts[k] ), string.Join( ",", F.BadOff[k] ), string.Join( ",", F.BadWant[k].Select( id => id + "@" + anPos[id] ) ), F.BadPick[k] );
		}
#endif
		// (the moves for the first wrong rounds of a forced run: a right face to a reset face's place or a reset start; a face in the
		// way to an end or a start; any face just before one in the way (it is met first) or to an end (every place between moves one))
		List<int[]> _ForceCands( int[] Ord, FRes F, bool bNear ) {
			List<int[]> C = new List<int[]>();
			HashSet<long> Had = new HashSet<long>();
			int[] anPos = new int[N];
			for( int i = 0; i < N; i++ ) anPos[Ord[i]] = i;
			Action<int, int> Add = ( a, b ) => {
				if( b < 0 || b >= N || a == b ) return;
				if( Had.Add( ((long)a << 32) | (uint)b ) ) { C.Add( new[] { a, b, 0 } ); C.Add( new[] { a, b, 1 } ); }
			};
			int nR = Math.Min( F.Bad.Count, ForceRounds );
			for( int k = 0; k < nR; k++ ) {
				List<int> Places = new List<int>();
				foreach( int id in F.BadSmp[k] ) { Places.Add( anPos[id] ); Places.Add( anPos[id] - 1 ); }
				foreach( int st in F.BadStarts[k] ) { Places.Add( st ); Places.Add( st - 1 ); }
				foreach( int id in F.BadWant[k] ) foreach( int b in Places ) Add( anPos[id], b );
				// (the faces a reset point meets before a right face: behind it, or before the start; and the right face to their places)
				foreach( int id in F.BadWant[k] ) {
					int w = anPos[id], nSt = -1;
					foreach( int st in F.BadStarts[k] ) if( st <= w && st > nSt ) nSt = st;
					if( nSt < 0 || w - nSt > 40 ) continue;
					for( int q = w - 1; q >= nSt; q-- ) { Add( q, w ); Add( q, nSt - 1 ); Add( w, q ); }
				}
				// (a right face that cannot go to a start: the start brought to it, a place a move: a face from before the start to
				// behind the right face, or one from behind it to before it; the two right faces nearest a start each way)
				if( F.BadOff[k].Length == F.BadSmp[k].Length ) {
					foreach( int id in F.BadWant[k].OrderBy( q => { int w = anPos[q], d = int.MaxValue; foreach( int st in F.BadStarts[k] ) if( st <= w && w - st < d ) d = w - st; return d; } ).Take( 2 ) ) {
						int w = anPos[id], nSt = -1;
						foreach( int st in F.BadStarts[k] ) if( st <= w && st > nSt ) nSt = st;
						for( int a = nSt - 1; a >= 0; a-- ) Add( a, w );
					}
					foreach( int id in F.BadWant[k].OrderBy( q => { int w = anPos[q], d = int.MaxValue; foreach( int st in F.BadStarts[k] ) if( st >= w && st - w < d ) d = st - w; return d; } ).Take( 2 ) ) {
						int w = anPos[id];
						for( int a = w + 1; a < N; a++ ) Add( a, w );
					}
				}
				foreach( int id in F.BadOff[k] ) {
					Add( anPos[id], 0 ); Add( anPos[id], N - 1 );
					foreach( int st in F.BadStarts[k] ) { Add( anPos[id], st - 1 ); Add( anPos[id], st ); }
				}
			}
			if( bNear ) {
				// (a pair's second move: only the moves above, and any face just before a face in the way of a right reset face, dragged)
				for( int k = 0; k < Math.Min( nR, 2 ); k++ ) {
					if( F.BadOff[k].Length == F.BadSmp[k].Length ) continue;
					foreach( int id in F.BadOff[k] ) for( int a = 0; a < N; a++ ) {
						int b = a < anPos[id] ? anPos[id] - 1 : anPos[id];
						if( a != b && Had.Add( ((long)a << 32) | (uint)b ) ) C.Add( new[] { a, b, 0 } );
					}
				}
				return C;
			}
			for( int k = 0; k < nR; k++ ) {
				foreach( int id in F.BadOff[k] ) for( int a = 0; a < N; a++ ) { Add( a, anPos[id] ); Add( a, anPos[id] - 1 ); }
			}
			for( int a = 0; a < N; a++ ) { Add( a, N - 1 ); Add( a, 0 ); }
			return C;
		}
		bool m_bClimb;		// (the pass of the climb alone)
		public static bool ForceHidOwn = true;		// (--noforcehidown)
		bool _ForceClimb( ref int[] Ord, ref int[] Rot, ref Res Cur ) {
			int nMax = Math.Min( ForceRuns, ForceRunFaces / Math.Max( N, 1 ) );
			HashSet<ulong> Seen = new HashSet<ulong>();
			int[] O = Ord, Rt = Rot;
			Seen.Add( _Hash( O ) ^ _Hash( Rt ) );
			FRes F = _EvalF( O, Rt, true );
			m_nForceRuns = 1; m_nForceSteps = 0;
			int nSide = 0;
#if LMTOOLS
			if( Diag ) _ForceDump( O, F, "" );
#endif
			while( m_nForceRuns < nMax ) {
				if( F.Wrong == 0 && F.Dead == 0 ) {
					// (every round right: the strips' first faces turned, then the commits their order needs asked for)
					Res Rn = _Eval( O, Rt, true );
					if( !Rn.Solved && Rn.Bad > Rn.Rounds ) { int[] RotT = Rt; if( _TurnFirst( O, ref RotT, ref Rn ) ) Rt = RotT; }
					if( Rn.Solved ) { Ord = O; Rot = Rt; Cur = Rn; return true; }
					if( Rn.Bad > Rn.Rounds && StripPred == null && _StripOrder( O, Rt ) ) {
						F = _EvalF( O, Rt, true );
						m_nForceRuns++;
						if( F.Wrong > 0 || F.Dead > 0 ) continue;
					}
					if( Rn.Bad > Rn.Rounds ) { Ord = O; Rot = Rt; Cur = Rn; return true; }
					break;
				}
				List<int[]> C = _ForceCands( O, F, false );
				_Intro( O );
				int[] BestO = null, BestR = null, SideO = null, SideR = null;
				string sBest = null, sSide = null;
				bool bSideSig = false;		// (the move kept for a step aside changes the wrong rounds)
				// (the moves that leave the count as it is, or a round worse, with other rounds wrong: the first moves of pairs)
				List<int[]> PairO = new List<int[]>(), PairR = new List<int[]>();
				List<long> PairCost = new List<long>();
				List<string> PairS = new List<string>();
				foreach( int[] c in C ) {
					if( m_nForceRuns >= nMax ) break;
					int[] NewRot = new int[N];
					int[] New = c[2] == 0 ? _Shift( O, c[0], c[1], Rt, NewRot ) : _IntroMove( O, c[0], c[1], Rt, NewRot );
					if( New == null || !Seen.Add( _Hash( New ) ^ _Hash( NewRot ) ) ) continue;
					FRes Fn = _EvalF( New, NewRot, false );
					m_nForceRuns++;
					string sMove = null;
#if LMTOOLS
					if( Diag ) sMove = string.Format( "face {0} {1} -> {2} {3}", O[c[0]], c[0], c[1], c[2] == 0 ? "dragged" : "rebuilt" );
#endif
					if( Fn.Cost < F.Cost ) { BestO = New; BestR = NewRot; sBest = sMove; break; }
					if( Fn.Sig == F.Sig ) { if( Fn.Cost == F.Cost && SideO == null ) { SideO = New; SideR = NewRot; sSide = sMove; } continue; }
					if( Fn.Cost == F.Cost && !bSideSig ) { SideO = New; SideR = NewRot; sSide = sMove; bSideSig = true; }
					if( Fn.Cost <= F.Cost + ForcePairSlack && Fn.Dead == 0 ) { PairO.Add( New ); PairR.Add( NewRot ); PairCost.Add( Fn.Cost ); PairS.Add( sMove ); }
				}
				if( BestO == null && PairO.Count > 0 ) {
					// (none brings it down: two at once, the second by the first's own wrong rounds)
					int[] anBy = Enumerable.Range( 0, PairO.Count ).OrderBy( i => PairCost[i] ).ThenBy( i => i ).Take( ForcePairs ).ToArray();
					foreach( int i in anBy ) {
						if( BestO != null || m_nForceRuns >= nMax ) break;
						FRes F1 = _EvalF( PairO[i], PairR[i], true );
						List<int[]> C2 = _ForceCands( PairO[i], F1, true );
						_Intro( PairO[i] );
						foreach( int[] c in C2 ) {
							if( m_nForceRuns >= nMax ) break;
							int[] NewRot = new int[N];
							int[] New = c[2] == 0 ? _Shift( PairO[i], c[0], c[1], PairR[i], NewRot ) : _IntroMove( PairO[i], c[0], c[1], PairR[i], NewRot );
							if( New == null || Seen.Contains( _Hash( New ) ^ _Hash( NewRot ) ) ) continue;
							FRes Fn = _EvalF( New, NewRot, false );
							m_nForceRuns++;
							if( Fn.Cost >= F.Cost ) continue;
							Seen.Add( _Hash( New ) ^ _Hash( NewRot ) );
							BestO = New; BestR = NewRot; ForcePairMoves++;
#if LMTOOLS
							if( Diag ) sBest = PairS[i] + ", then " + string.Format( "face {0} {1} -> {2} {3}", PairO[i][c[0]], c[0], c[1], c[2] == 0 ? "dragged" : "rebuilt" );
#endif
							break;
						}
					}
				}
				if( BestO == null ) {
					// (none brings it down: a move that leaves it as it is, a few times)
					if( SideO == null || nSide >= ForceSide ) break;
					nSide++;
					BestO = SideO; BestR = SideR; sBest = sSide;
				} else nSide = 0;
				FRes Fb = _EvalF( BestO, BestR, true );
#if LMTOOLS
				if( Diag ) { Console.WriteLine( "    inv:   forced: {0}: cost {1} -> {2}; runs {3}", sBest, F.Cost, Fb.Cost, m_nForceRuns ); _ForceDump( BestO, Fb, "" ); }
#endif
				O = BestO; Rt = BestR; F = Fb;
				m_nForceSteps++;
			}
			return false;
		}
		bool _WideBeam( ref int[] Ord, ref int[] Rot, ref Res Cur, HashSet<ulong> Seen ) {
			List<WState> Open = new List<WState>();
			WState Root = new WState { Ord = Ord, Rot = Rot, R = Cur };
			WState Best = Root;
			Open.Add( Root );
			int nRuns = 0, nSeq = 0, nLins = 0, nPairStages = 0;
			List<int> LinRuns = new List<int> { 0 };
			bool bSolved = false;
			// (fewer runs for a longer list: a run's work goes with the faces)
			int nMaxRuns = Math.Min( WideRuns, WideRunFaces / Math.Max( N, 1 ) );
			while( Open.Count > 0 && nRuns < nMaxRuns && !bSolved ) {
				// (the line served least, its furthest order, the oldest of those)
				WState S = Open[0];
				foreach( WState o in Open ) {
					if( LinRuns[o.Lin] < LinRuns[S.Lin] || (LinRuns[o.Lin] == LinRuns[S.Lin] && o.R.Bad - o.Batches * WideStep > S.R.Bad - S.Batches * WideStep) ) S = o;
				}
				int nRuns0 = nRuns, nBad0 = S.R.Bad, nSeq0 = S.Seq, nLin0 = S.Lin;
				// (on from it as long as a move gets it further, the first that does)
				while( S != null && nRuns < nMaxRuns && !bSolved ) {
					if( S.R.Bad > S.R.Rounds ) {
						// (every round right: the strips' first faces turned, or left to the search after this one)
						Open.Remove( S );
						int[] RotT = S.Rot;
						Res ResT = S.R;
						if( _TurnFirst( S.Ord, ref RotT, ref ResT ) ) { S.Rot = RotT; S.R = ResT; }
						if( S.R.Better( Best.R ) ) Best = S;
						if( S.R.Solved ) bSolved = true;
						break;
					}
					if( S.Cands == null ) {
						S.T = _Tables( S.Ord, S.Rot, S.R.Bad );
						if( S.T.Count <= S.R.Bad ) { Open.Remove( S ); break; }
						S.Cands = _WideCands( S.Ord, S.Rot, S.R, S.T );
					}
					_Intro( S.Ord );
					int nTried = 0;
					WState Child = null;
					while( S.At < S.Cands.Count && nTried < WideBatch && Child == null ) {
						int[] c = S.Cands[S.At++];
						int[] NewRot = new int[N];
						int[] New = c[2] == 0 ? _Shift( S.Ord, c[0], c[1], S.Rot, NewRot ) : _IntroMove( S.Ord, c[0], c[1], S.Rot, NewRot );
						if( New == null || !Seen.Add( _Hash( New ) ^ _Hash( NewRot ) ) ) continue;
						Res Rn = _Eval( New, NewRot, true );
						nRuns++;
						nTried++;
						if( !Rn.Solved && Rn.Bad <= S.R.Bad ) continue;
						Child = new WState { Ord = New, Rot = NewRot, R = Rn, Seq = ++nSeq, Lin = S.Lin };
						if( S == Root ) { Child.Lin = ++nLins; LinRuns.Add( 0 ); }
					}
					LinRuns[S.Lin] += nTried;
					if( Child == null ) S.Batches++; else S.Kept++;
					WState Was = S;
					S = Child;
					if( Child != null ) {
						Open.Add( Child );
						if( Child.R.Better( Best.R ) ) Best = Child;
						if( Child.R.Solved ) bSolved = true;
					}
					if( Was.At >= Was.Cands.Count ) {
						Open.Remove( Was );
						// (no one move got it further: two at once)
						if( Was.Kept == 0 && !bSolved && N <= WidePairFaces && nPairStages++ < WidePairStages ) {
							int nR0 = nRuns;
							_WidePairs( Was, Was == Root, Open, Seen, LinRuns, ref nRuns, ref nSeq, ref nLins, ref Best, ref bSolved );
							LinRuns[Was.Lin] += nRuns - nR0;
						}
						Was.T = null;
					}
				}
#if LMTOOLS
				if( Diag ) Console.WriteLine( "    inv:   wide: line {0}, from order {1} at round {2}: {3} runs, to round {4}; {5} orders open in {6} lines, furthest round {7}; runs {8}", nLin0, nSeq0, nBad0, nRuns - nRuns0, S != null ? S.R.Bad : -1, Open.Count, nLins + 1, Best.R.Bad, nRuns );
#endif
			}
			m_nWideRuns += nRuns;
			if( Best == Root && !bSolved ) return false;
			Ord = Best.Ord; Rot = Best.Rot; Cur = Best.R;
			return true;
		}
		int m_nWideRuns;

		// Twins by the output: where the order as it stands, run through the stripper whole, gives the compiled strips and the
		// compiled list's faces corner for corner, the faces of the list are named by the places the stripper wrote them at (each
		// keeps its collision triangle: the same faces in the same places); kept where the order is still valid and gets further...
		bool _TwinByOutput( ref int[] Ord, ref int[] Rot, ref Res Cur, ref int nEvals ) {
			int[] anFV = _FV( Ord, Rot );
			Sim.Init( anFV, N, MaxVS, Ord );
			while( Sim.Round() ) { }
			Sim.Finish();
			nEvals++;
			if( Sim.OutStrips.Count != TStrips.Count || Sim.OutList.Count != NList ) return false;
			for( int i = 0; i < TStrips.Count; i++ ) if( !Sim.OutStrips[i].SequenceEqual( TStrips[i] ) ) return false;
			int[] OrdN = (int[])Ord.Clone(), RotN = (int[])Rot.Clone(), NameN = (int[])_TwName.Clone();
			int[][] InfoN = (int[][])Info.Clone();
			bool bAny = false;
			for( int i = 0; i < NList; i++ ) {
				int p = Sim.OutList[i];
				if( anFV[p * 3] != FS[i][0] || anFV[p * 3 + 1] != FS[i][1] || anFV[p * 3 + 2] != FS[i][2] ) return false;
				int nWas = Ord[p];
				if( nWas >= NList ) return false;
				if( nWas == i ) continue;
				bAny = true;
				OrdN[p] = i;
				RotN[i] = 0;
				InfoN[i] = Info[nWas];
				NameN[i] = _TwName[nWas];
			}
			if( !bAny ) return false;
			int[][] InfoO = Info;
			Info = InfoN;
			Res Rn = _Valid( OrdN, RotN ) ? _Eval( OrdN, RotN, true ) : null;
			if( Rn != null ) nEvals++;
			if( Rn == null || !Rn.Better( Cur ) ) { Info = InfoO; return false; }
			Ord = OrdN; Rot = RotN; Cur = Rn; _TwName = NameN;
			TwinRelabels++;
			return true;
		}

		// Twins at a wrong round: each pair with a face not yet in a strip before it (those of the wrong round first, 48 at most) has
		// its collision triangles exchanged and changes places in the order; the first exchange that gets the order further is
		// kept and the pairs tried again.  Returns the exchanges kept...
		int _TwinTry( ref int[] Ord, ref int[] Rot, ref Res Cur, ref int nEvals ) {
			int nKept = 0;
			for( bool bAgain = true; bAgain && !Cur.Solved && Cur.Bad < Cur.Rounds && nKept < 2 * _Twins.Count; ) {
				bAgain = false;
				int r = Cur.Bad;
				int[] anRound = Cur.StrRound;
				List<int> Cand = Enumerable.Range( 0, _Twins.Count ).Where( k => anRound[_Twins[k][0]] >= r || anRound[_Twins[k][1]] >= r )
					.OrderBy( k => anRound[_Twins[k][0]] == r || anRound[_Twins[k][1]] == r ? 0 : 1 ).ThenBy( k => k ).Take( 48 ).ToList();
				int[] anPos = new int[N];
				for( int i = 0; i < N; i++ ) anPos[Ord[i]] = i;
				foreach( int k in Cand ) {
					int a = _Twins[k][0], b = _Twins[k][1];
					// (the face at a's place goes in from the corner it went in from, under b's name, and so the other)
					int nRb = Array.IndexOf( F0[b], F0[a][Rot[a]] ), nRa = Array.IndexOf( F0[a], F0[b][Rot[b]] );
					int[][] InfoN = (int[][])Info.Clone();
					InfoN[a] = Info[b]; InfoN[b] = Info[a];
					int[] FixN = (int[])RotFix.Clone();
					bool bFits = true;
					foreach( int x in new[] { a, b } ) {
						int nFix = InfoN[x] != null ? Array.IndexOf( F0[x], InfoN[x][2] ) : -1;
						if( x < NList ) nFix = 0;		// (a list face is written as it went in)
						FixN[x] = nFix;
						if( nFix >= 0 && (x == a ? nRa : nRb) != nFix ) bFits = false;
					}
					if( !bFits ) continue;
					int[] OrdN = (int[])Ord.Clone(), RotN = (int[])Rot.Clone();
					OrdN[anPos[a]] = b; OrdN[anPos[b]] = a;
					RotN[a] = nRa; RotN[b] = nRb;
					int[][] InfoO = Info;
					int[] FixO = RotFix;
					Info = InfoN; RotFix = FixN;
					Res Rn = null;
					if( _Valid( OrdN, RotN ) ) { Rn = _Eval( OrdN, RotN, true ); nEvals++; }
					if( Rn != null && Rn.Better( Cur ) ) {
						Ord = OrdN; Rot = RotN; Cur = Rn;
						{ int nT = _TwName[a]; _TwName[a] = _TwName[b]; _TwName[b] = nT; }
						nKept++;
						TwinRelabels++;
						bAgain = true;
						break;
					}
					Info = InfoO; RotFix = FixO;
				}
			}
			return nKept;
		}

		// (an order and its turns under the names the faces were given: what the callers keep of a search, LastOrd / FailOrd)
		void _TwinUnname( ref int[] Ord, ref int[] Rot ) {
			if( Ord == null || Rot == null || _TwName == null || Ord.Length != N ) return;
			bool bAny = false;
			for( int id = 0; id < N && !bAny; id++ ) if( _TwName[id] != id ) bAny = true;
			if( !bAny ) return;
			int[] O = new int[N], R = (int[])Rot.Clone();
			for( int i = 0; i < N; i++ ) {
				int id = Ord[i], nWas = _TwName[id];
				O[i] = nWas;
				R[nWas] = Array.IndexOf( F0[nWas], F0[id][Rot[id]] );
			}
			Ord = O; Rot = R;
		}

		List<int[]> _Solve( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> TargetStrips, int nLo, int[][] aInfo, int nBudget, int nSeed, Func<List<int[]>, bool> Good, out bool bGood ) {
			bGood = false;
			F0 = ListFaces.Concat( StripFaces ).ToArray();
			N = F0.Length;
			NList = ListFaces.Count;
			Lo = nLo;
			MaxV = F0.Max( f => f.Max() );
			FS = F0;
			MaxVS = MaxV;
			if( DupOwn ) {
				FS = (int[][])F0.Clone();
				HashSet<long> SeenF = new HashSet<long>();
				Func<int[], long> KeyF = f => { int[] q = (int[])f.Clone(); Array.Sort( q ); return ((long)q[0] << 42) | ((long)q[1] << 21) | (long)q[2]; };
				for( int id = NList; id < N; id++ ) SeenF.Add( KeyF( F0[id] ) );
				for( int id = 0; id < NList; id++ ) {
					if( SeenF.Add( KeyF( F0[id] ) ) ) continue;
					FS[id] = new[] { MaxVS + 1, MaxVS + 2, MaxVS + 3 };
					MaxVS += 3;
				}
			}
			// (the stripper's experiments are kept from search to search of one list; its clock starts anew with each)
			Sim = ListRun.Open( FS, NList, TargetStrips ).Sim;
			Sim.Work = Sim.Scan = 0;
			Info = aInfo ?? new int[N][];
			TStrips = TargetStrips;
			Rng = new Random( nSeed );
			for( int j = 0; j < TargetStrips.Count; j++ ) { TargetSet.Add( _Hash( TargetStrips[j] ) ); TIdx[_Hash( TargetStrips[j] )] = j; }
			_Seen = new int[MaxV + 1];
			RotFix = new int[N];
			int nCornerClash = 0;
			for( int id = 0; id < N; id++ ) {
				RotFix[id] = -1;
				if( Info[id] != null ) RotFix[id] = Array.IndexOf( F0[id], Info[id][2] );
				if( id < NList ) { if( RotFix[id] > 0 ) nCornerClash++; RotFix[id] = 0; }
			}
			int[] Rot = RotFix.Select( r => Math.Max( r, 0 ) ).ToArray();
			_Twins = new List<int[]>();
			if( TwinRelabel && !DupOwn ) {
				// (faces on the same corners the same way round, groups of up to 6: every pair)
				Dictionary<long, List<int>> ByKey = new Dictionary<long, List<int>>();
				for( int id = 0; id < N; id++ ) {
					int[] f = F0[id];
					int m = f[0] <= f[1] && f[0] <= f[2] ? 0 : f[1] <= f[2] ? 1 : 2;
					long nKey = ((long)f[m] << 42) | ((long)f[(m + 1) % 3] << 21) | (long)f[(m + 2) % 3];
					List<int> L;
					if( !ByKey.TryGetValue( nKey, out L ) ) ByKey[nKey] = L = new List<int>();
					L.Add( id );
				}
				foreach( List<int> L in ByKey.Values ) {
					if( L.Count < 2 || L.Count > 6 ) continue;
					for( int i = 0; i < L.Count; i++ ) for( int j = i + 1; j < L.Count; j++ ) _Twins.Add( new[] { L[i], L[j] } );
				}
			}
			_TwName = Enumerable.Range( 0, N ).ToArray();
			_ListOrder();
			// (the edges with one face: from a run in any order)
			if( !Sim.Init( _FV( Enumerable.Range( 0, N ).ToArray(), Rot ), N, MaxVS ) ) { Note = "a degenerate face"; return null; }
			Bnd = new int[N];
			{
				Dictionary<long, int> Count = new Dictionary<long, int>();
				Func<int, int, long> Key = ( a, b ) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
				foreach( int[] f in F0 ) for( int k = 0; k < 3; k++ ) { long key = Key( f[k], f[(k + 1) % 3] ); int n; Count.TryGetValue( key, out n ); Count[key] = n + 1; }
				for( int id = 0; id < N; id++ ) for( int k = 0; k < 3; k++ ) if( Count[Key( F0[id][k], F0[id][(k + 1) % 3] )] == 1 ) Bnd[id]++;
			}
			Prof.In( "i.first" );
			// The first orders: by runs of the collision packets, four ways, and the one that puts off every face that brings no
			// vertex in; the search goes on from the one that goes furthest...
			int[] Ord = null;
			Res Cur = null;
			string sFirst = "";
			for( int nPolicy = 0; nPolicy <= (m_bOld ? 9 : 4); nPolicy++ ) {
				int[] RotP = RotFix.Select( r => Math.Max( r, 0 ) ).ToArray();
				int[] OrdP;
				if( m_aSib != null && nPolicy < 2 ) {
					RotP = new int[N];
					OrdP = _SibOrder( RotP, nPolicy == 1 );
					if( OrdP == null || !_Valid( OrdP, RotP ) ) { sFirst += " -"; continue; }
				} else if( m_aSib != null ) break;
				else if( m_bOld ) {
					RotP = new int[N];
					OrdP = _OldOrder( RotP, nPolicy );
				}
				else if( m_bSweepStart ) {
					if( nPolicy == 4 ) break;
					OrdP = _SweepOrder( out RotP, (nPolicy & 1) == 0, (nPolicy & 2) != 0 );
				} else OrdP = nPolicy == 4 ? _FirstOrder( RotP, true ) : _RunOrder( RotP, nPolicy );
				if( OrdP == null || !_Valid( OrdP, RotP ) ) { sFirst += " -"; continue; }
				Res RP = _Eval( OrdP, RotP, true );
				sFirst += " " + (RP.Solved ? "ok" : RP.Bad + "/" + RP.Rounds);
				if( RP.Solved && Good != null && Good( _Out( OrdP, RotP ) ) ) { Cur = RP; Ord = OrdP; Rot = RotP; sFirst += "+"; break; }
				if( Cur == null || RP.Better( Cur ) ) { Cur = RP; Ord = OrdP; Rot = RotP; }
				if( aInfo == null && nPolicy == 0 && !m_bSweepStart && m_aSib == null && !m_bOld ) nPolicy = 3;		// (no packets: one way by runs, the compiled order's)
			}
			// A small list: every order that keeps the packets' orders and the first uses, run.  Few of them give the compiled
			// list (gorranibits' lists of 22 to 24: 1 or 2 of up to 735,471), so the one that does, and gives the sum where one is
			// asked, is the art's with little doubt...
			if( aInfo != null && N <= ExhMaxFaces && !(Cur != null && Cur.Solved && sFirst.EndsWith( "+" )) ) {
#if LMTOOLS
				{ int nX; if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_EXHLEAVES" ), out nX ) ) { ExhMaxLeaves = nX; ExhMaxMs = int.MaxValue; } }
#endif
				bool bWhole;
				long nLeaves;
				List<int[]> SolO = new List<int[]>(), SolR = new List<int[]>();
				_Exhaust( SolO, SolR, out bWhole, out nLeaves );
				int nPick = -1;
				if( Good != null ) { for( int k = 0; k < SolO.Count && nPick < 0; k++ ) if( Good( _Out( SolO[k], SolR[k] ) ) ) nPick = k; }
				else if( SolO.Count > 0 && (Cur == null || !Cur.Solved || (bWhole && SolO.Count == 1)) ) nPick = 0;
				sFirst += string.Format( " [all {0}{1} orders: {2} give the list{3}]", nLeaves, bWhole ? "" : "+", SolO.Count, nPick >= 0 ? (Good != null ? ", one the sum" : ", taken") : "" );
				if( nPick >= 0 ) {
					Ord = SolO[nPick]; Rot = SolR[nPick];
					Cur = _Eval( Ord, Rot, true );
					if( Good != null ) sFirst += "+";
					Exhausted++;
				}
			}
			First = sFirst;
			Prof.Out( "i.first" );
			if( Ord == null ) {
				NoOrder++;
				Note = string.Format( "no order keeps the first uses and the collision order ({0} list faces against their collision corner)", nCornerClash );
				return null;
			}
			if( Diag ) {
				Console.WriteLine( "    inv: {0} faces ({1} list), own vertices from {2}; compiled: {3}", N, NList, Lo, string.Join( " ", Enumerable.Range( 0, N ).Select( id => id + ":" + string.Join( ",", F0[id] ) + (Info[id] == null ? "" : "[" + (Info[id][0] & 0xffff).ToString( "x" ) + ":" + Info[id][1] + ":" + Info[id][2] + "]") ) ) );
				Console.WriteLine( "    inv: list faces to come before: {0}", string.Join( " ", Enumerable.Range( 0, NList ).Where( id => ListPred[id].Length > 0 ).Select( id => id + "<" + string.Join( ",", ListPred[id] ) ) ) );
				_Dump( Ord, Rot, Cur );
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_INVEXH" ) != null && aInfo != null && N <= 30 ) {
				// (every order that keeps the packets' orders and the first uses: how many give the compiled list)
				List<List<int>> Chains = new List<List<int>>();
				foreach( var g in Enumerable.Range( 0, N ).GroupBy( id => Info[id] == null ? -1 - id : Info[id][0] ) ) Chains.Add( g.OrderBy( id => Info[id] == null ? 0 : Info[id][1] ).ToList() );
				long nOrders = 0, nHits = 0, nBestBad = -1;
				int[] At = new int[Chains.Count], O = new int[N];
				int[] RotX = (int[])Rot.Clone();
				Action<int> Rec = null;
				Rec = n => {
					if( nOrders > 3000000 ) return;
					if( n == N ) {
						int[] R2 = (int[])RotX.Clone();
						if( !_Valid( O, R2 ) ) return;
						nOrders++;
						Res X = _Eval( O, R2, false );
						if( X.Solved ) { nHits++; if( nHits == 1 ) Console.WriteLine( "    inv: exh: first hit: {0}", string.Join( " ", O ) ); }
						else if( X.Bad > nBestBad ) nBestBad = X.Bad;
						return;
					}
					for( int c = 0; c < Chains.Count; c++ ) {
						if( At[c] >= Chains[c].Count ) continue;
						O[n] = Chains[c][At[c]];
						// (a quick cut: the face must not bring in a vertex past the next one)
						At[c]++;
						Rec( n + 1 );
						At[c]--;
					}
				};
				if( Chains.Count <= 4 ) Rec( 0 );
				Console.WriteLine( "    inv: exh: {0} packets ({1}), {2} valid orders, {3} give the compiled list, best wrong round {4}", Chains.Count, string.Join( "+", Chains.Select( c => c.Count ) ), nOrders, nHits, nBestBad );
			}
#endif
#if LMTOOLS
			// (UNPASM_INVSTARTFILE: a diagnostic: the order in that file, "a,b,c a,b,c ..." faces as corners, checked and judged)
			if( Environment.GetEnvironmentVariable( "UNPASM_INVSTARTFILE" ) != null ) {
				// (several files, ';' between them: the one of as many faces as the list)
				string[] asF = Environment.GetEnvironmentVariable( "UNPASM_INVSTARTFILE" ).Split( ';' ).Select( q => System.IO.File.ReadAllText( q ).Split( new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries ) ).OrderBy( q => q.Length == N ? 0 : 1 ).First();
				int[] OrdD = new int[N], RotD = new int[N];
				bool[] abU = new bool[N];
				bool bAll = asF.Length == N;
				for( int i = 0; bAll && i < N; i++ ) {
					int nId = -1, nR = 0;
					if( asF[i].Contains( ":" ) ) { nId = int.Parse( asF[i].Split( ':' )[0] ); nR = int.Parse( asF[i].Split( ':' )[1] ); if( nId >= N || abU[nId] ) { bAll = false; break; } abU[nId] = true; OrdD[i] = nId; RotD[nId] = nR; continue; }
					int[] q = asF[i].Split( ',' ).Select( int.Parse ).ToArray();
					for( int id = 0; id < N && nId < 0; id++ ) for( int r = 0; r < 3; r++ ) if( !abU[id] && F0[id][r] == q[0] && F0[id][(r + 1) % 3] == q[1] && F0[id][(r + 2) % 3] == q[2] ) { nId = id; nR = r; break; }
					if( nId < 0 ) { bAll = false; break; }
					abU[nId] = true; OrdD[i] = nId; RotD[nId] = nR;
				}
				Console.WriteLine( "    inv: start file: {0} ({1} of {2})", bAll ? "all faces found" : "faces not found", asF.Length, N );
				if( bAll ) {
					Console.WriteLine( "    inv: start file: valid {0}; turns against RotFix {1}", _Valid( OrdD, RotD ), Enumerable.Range( 0, N ).Count( id => RotFix[id] >= 0 && RotFix[id] != RotD[id] ) );
					Res RD = _Eval( OrdD, RotD, true );
					Console.WriteLine( "    inv: start file: solved {0}, wrong round {1} of {2}; order {3}", RD.Solved, RD.Bad, RD.Rounds, string.Join( " ", OrdD.Select( id => id + "r" + RotD[id] ) ) );
					if( Diag ) _Dump( OrdD, RotD, RD );
					if( _Valid( OrdD, RotD ) ) { m_ArtOrd = OrdD; m_ArtRot = RotD; }
					else if( Environment.GetEnvironmentVariable( "UNPASM_INVSTARTUSE" ) != null ) {
						// (another mesh's order for the same faces: built again as near it as this list's collision data allows)
						int[] RotI = new int[N], RotO = new int[N];
						for( int id = 0; id < N; id++ ) RotI[id] = RotFix[id] >= 0 ? RotFix[id] : RotD[id];
						int[] OrdR = _Rebuild( OrdD, RotI, RotO, new int[0] );
						bool bR = OrdR != null && _Valid( OrdR, RotO );
						Console.WriteLine( "    inv: start file: built again: valid {0}, {1} faces at another place", bR, bR ? Enumerable.Range( 0, N ).Count( i => OrdR[i] != OrdD[i] ) : -1 );
						if( bR ) { m_ArtOrd = OrdR; m_ArtRot = RotO; }
					}
					// (UNPASM_INVSTARTTAKE: solved, it is the search's order)
					if( RD.Solved && Environment.GetEnvironmentVariable( "UNPASM_INVSTARTTAKE" ) != null && _Valid( OrdD, RotD ) ) { Ord = OrdD; Rot = RotD; Cur = RD; First += " [start file taken]"; }
					{
						Sim.Init( _FV( OrdD, RotD ), N, MaxVS );
						while( Sim.Round() ) { }
						Sim.Finish();
						Console.WriteLine( "    inv: start file: committed as compiled strips {0}", string.Join( " ", Sim.BigPieces.Select( bp => { int j; return TIdx.TryGetValue( _Hash( StripSim.Indices( bp ) ), out j ) ? j.ToString() : "?"; } ) ) );
					}
				}
			}
#endif
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_INVSTARTONLY" ) != null ) { Note = "start file only"; return null; }
			if( s_bForceFirst && !m_bClimb && !m_bAnneal ) { Note = "lab: the wide pass only"; return null; }
			// (lab, UNPASM_INVSTARTUSE: the start file's order searched on from)
			if( m_ArtOrd != null && Environment.GetEnvironmentVariable( "UNPASM_INVSTARTUSE" ) != null ) { Ord = (int[])m_ArtOrd.Clone(); Rot = (int[])m_ArtRot.Clone(); Cur = _Eval( Ord, Rot, true ); First += " [start file: " + (Cur.Solved ? "ok" : Cur.Bad + "/" + Cur.Rounds) + "]"; m_ArtOrd = null; }
#endif
			if( StartOrd != null ) {
				int[] OrdS = (int[])StartOrd.Clone(), RotS = (int[])StartRot.Clone();
				if( OrdS.Length != N || !_Valid( OrdS, RotS ) ) { Note = "start order not valid"; return null; }
				Ord = OrdS; Rot = RotS;
				Cur = _Eval( Ord, Rot, true );
				First += " [start order given]";
			}
			if( StartPref != null ) {
				if( StartPref.Length != N ) { Note = "preferred start order not of the list"; return null; }
				int[] RotIn = new int[N], RotS = new int[N];
				for( int id = 0; id < N; id++ ) RotIn[id] = RotFix[id] >= 0 ? RotFix[id] : StartPrefRot[id];
				int[] OrdS = _Rebuild( StartPref, RotIn, RotS, new int[0] );
				if( OrdS == null || !_Valid( OrdS, RotS ) ) { Note = "no valid order from the preferred start"; return null; }
				Ord = OrdS; Rot = RotS;
				Cur = _Eval( Ord, Rot, true );
				First += " [start from the order without: " + (Cur.Solved ? "ok" : Cur.Bad + "/" + Cur.Rounds) + "]";
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_MANYORDS" ) != null && m_bOld ) { int[] OrdM = null, RotM = null; Res CurM = null; if( _ManyOrds( Environment.GetEnvironmentVariable( "UNPASM_MANYORDS" ), ref OrdM, ref RotM, ref CurM ) ) { Ord = OrdM; Rot = RotM; Cur = CurM; } }
#endif
			int nEvals = 1, nIter = 0, nStuck = 0, nPlateau = 0;
			HashSet<ulong> Seen = new HashSet<ulong>();
			Seen.Add( _Hash( Ord ) ^ _Hash( Rot ) );
			int[] OrdW0 = m_bWide ? (int[])Ord.Clone() : null, RotW0 = m_bWide ? (int[])Rot.Clone() : null;
			Res CurW0 = Cur;
			int[] OrdFc0 = m_bWide ? (int[])Ord.Clone() : null, RotFc0 = m_bWide ? (int[])Rot.Clone() : null;
			// (the list's own ties, before the searches learn hidden faces: the climb's runs start from them, as the annealing's)
			int[][] PredFc0 = ListPred;
			List<int[]>[] HidFc0 = m_aHid == null ? null : m_aHid.Select( L => L == null ? null : new List<int[]>( L ) ).ToArray();
			if( m_bAnneal && !Cur.Solved ) First += _AnnealOnce( ref Ord, ref Rot, ref Cur, nSeed );
			if( m_bWide && !Cur.Solved && !s_bForceFirst && !m_bClimb ) {
				if( _WideBeam( ref Ord, ref Rot, ref Cur, Seen ) ) First += " [furthest first, " + m_nWideRuns + " runs: " + (Cur.Solved ? "ok" : Cur.Bad + "/" + Cur.Rounds) + "]";
			}
			if( m_bDrift && !Cur.Solved ) {
				int nD;
				System.Diagnostics.Stopwatch WD = System.Diagnostics.Stopwatch.StartNew();
				_Drift( ref Ord, ref Rot, ref Cur, nSeed, out nD );
				First += " [drift, " + nD + " runs: " + (Cur.Solved ? "ok" : Cur.Bad + "/" + Cur.Rounds) + "]";
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_INVDIAG" ) != null ) Console.WriteLine( "  drift: {0} faces, {1} runs in {2} ms: {3}", N, nD, WD.ElapsedMilliseconds, Cur.Solved ? "solved" : Cur.Bad + "/" + Cur.Rounds );
#endif
				if( !Cur.Solved && !(Cur.Bad > Cur.Rounds) ) { Note = "left (first orders" + First + ")"; return null; }
			}
			// (agent 8, lab: where the beam does not solve it, the short moves from the same first order; taken only where they solve it,
			// so the searches after this one go on as they did)
			if( m_bWide && !Cur.Solved && ShortClimb > 0 && !s_bForceFirst && !m_bClimb ) {
				Res CurS = CurW0;
				ShortClimbs++;
				m_nShortMax = Math.Min( ShortClimbRuns, ShortClimbFaces / Math.Max( N, 1 ) );
				_ShortClimbPass( ref OrdW0, ref RotW0, ref CurS, new HashSet<ulong>() );
				ShortClimbSteps += m_nShortSteps;
				First += " [short moves, " + m_nShortRuns + " runs, " + m_nShortSteps + " steps: " + (CurS.Solved ? "ok" : CurS.Bad + "/" + CurS.Rounds) + "]";
				if( CurS.Solved ) { Ord = OrdW0; Rot = RotW0; Cur = CurS; ShortSolved++; }
			}
			// (agent 8m: where neither solves it, the climb on forced runs, from the pass's first order and then from the furthest one;
			// taken only where it solves the list, so the searches after this one go on as they did)
			if( (m_bClimb || (m_bWide && m_bOld)) && !Cur.Solved && ForceClimb ) {
				ForceClimbs++;
				for( int nFrom = 0; nFrom < 2 && !Cur.Solved; nFrom++ ) {
					int[] OrdFc = nFrom == 0 ? OrdFc0 : Ord, RotFc = nFrom == 0 ? RotFc0 : Rot;
					Res CurFc = nFrom == 0 ? CurW0 : Cur;
					if( nFrom == 1 && (Cur.Bad > Cur.Rounds || Ord.SequenceEqual( OrdFc0 )) ) break;
					// (hidden faces learnt a strip and a run at a time, StripAnneal.cs; put back where the climb does not solve it)
					int[][] PredWas = ListPred;
					List<int[]>[] HidWas = m_aHid;
					List<int>[] StripPredWas = StripPred;
					if( ForceHidOwn ) { m_bHidOwn = true; m_PredBase = PredFc0; m_HidBase = HidFc0; }
					bool bF = _ForceClimb( ref OrdFc, ref RotFc, ref CurFc );
					if( !bF || !CurFc.Solved ) { m_bHidOwn = false; ListPred = PredWas; m_aHid = HidWas; StripPred = StripPredWas; }
					ForceSteps += m_nForceSteps;
					First += " [forced runs" + (nFrom == 1 ? ", from the furthest order" : "") + ", " + m_nForceRuns + " runs, " + m_nForceSteps + " steps: " + (bF ? (CurFc.Solved ? "ok" : CurFc.Bad + "/" + CurFc.Rounds) : "no") + "]";
					if( bF && CurFc.Solved ) { Ord = OrdFc; Rot = RotFc; Cur = CurFc; ForceSolved++; }
				}
			}
			System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();
			long nWork0 = Sim.Work + Sim.Scan / ScanPerWork;
			List<Tab> T = null;
			// Twice from the first order: the strict way (a move is kept when the round comes right or fewer faces are in its
			// way), then the loose way (any move the tables like that loses no round).  Each solves lists the other does not...
			int[] Ord0 = Ord, Rot0 = Rot;
			Res Cur0 = Cur;
			if( m_bClimb ) nBudget = 0;		// (the climb alone)
			int nBudgetIn = nBudget;
			int nBudgetAll = m_bWide ? nBudget / 4 : nBudget;		// (after the wide search: a quarter of the runs)
			// ...and, still not solved, a third time (IntroSearch) from the further of the two, with the order also built again
			// around a moved face (_IntroMove): the lists the first two solve are solved as before...
			int[] OrdM0 = null, RotM0 = null;
			Res CurM0 = null;
			// (the twins' names as each of those orders has them: TwinRelabel)
			int[][] InfoS0 = Info, InfoM0 = null;
			int[] RotFixS0 = RotFix, RotFixM0 = null;
			int[] TwS0 = (int[])_TwName.Clone(), TwM0 = null;
			for( int nMode = 0; nMode < (IntroSearch ? 3 : 2) && !Cur.Solved; nMode++ ) {
			if( nMode == 1 ) {
				OrdM0 = Ord; RotM0 = Rot; CurM0 = Cur; Ord = Ord0; Rot = Rot0; Cur = Cur0; T = null; nStuck = 0; nPlateau = 0;
				InfoM0 = Info; RotFixM0 = RotFix; TwM0 = (int[])_TwName.Clone();
				Info = InfoS0; RotFix = RotFixS0; _TwName = (int[])TwS0.Clone();
			}
			if( nMode == 2 ) {
				if( CurM0.Better( Cur ) ) { Ord = OrdM0; Rot = RotM0; Cur = CurM0; Info = InfoM0; RotFix = RotFixM0; _TwName = (int[])TwM0.Clone(); }
				T = null; nStuck = 0; nPlateau = 0;
			}
			nBudget = nMode == 2 ? nEvals + nBudgetAll / 2 : nBudgetAll * (nMode + 1) / 2;
			long nMaxMs = nMode == 2 ? _VMs( Watch, nWork0 ) + MaxMs / 2 : (long)MaxMs * (nMode + 1) / 2;
			bool bIntroMode = nMode == 2;
#if LMTOOLS
			if( Diag ) Console.WriteLine( "    inv: mode {0}: from round {1} of {2}; evals {3}, budget {4}", nMode, Cur.Bad, Cur.Rounds, nEvals, nBudget );
#endif
			while( !Cur.Solved && nEvals < nBudget && _VMs( Watch, nWork0 ) < nMaxMs ) {
				nIter++;
				if( Cur.Bad > Cur.Rounds ) {
					// (every round right, the strips' order not: what order of commits would give it, and on from the round that breaks it)
					if( m_bWide && !m_bTurned ) {
						m_bTurned = true;
						if( _TurnFirst( Ord, ref Rot, ref Cur ) ) { T = null; Seen.Add( _Hash( Ord ) ^ _Hash( Rot ) ); if( Cur.Solved ) break; }
					}
					if( !_StripOrder( Ord, Rot ) ) break;
					Cur = _Eval( Ord, Rot, true );
					nEvals++;
					T = null;
					if( Cur.Solved || Cur.Bad > Cur.Rounds ) break;
				}
				if( m_bTwin && _Twins.Count > 0 && _TwTried != Cur ) {
					_TwTried = Cur;
					if( _TwinByOutput( ref Ord, ref Rot, ref Cur, ref nEvals ) ) {
						if( Diag ) Console.WriteLine( "    inv:   twins: named by the output: {0}", Cur.Solved ? "solved" : "round " + Cur.Bad + " of " + Cur.Rounds );
						T = null;
						Seen.Add( _Hash( Ord ) ^ _Hash( Rot ) );
						if( Cur.Solved ) break;
						continue;
					}
					int nTw = _TwinTry( ref Ord, ref Rot, ref Cur, ref nEvals );
					if( nTw > 0 ) {
						T = null;
						if( Diag ) Console.WriteLine( "    inv:   twins: {0} pairs' collision triangles exchanged: round {1} of {2}", nTw, Cur.Bad, Cur.Rounds );
						Seen.Add( _Hash( Ord ) ^ _Hash( Rot ) );
						if( Cur.Solved ) break;
						continue;
					}
				}
				int r = Cur.Bad;
				Prof.In( "i.tables" );
				if( T == null ) T = _Tables( Ord, Rot, r );
				Prof.Out(); Prof.In( "i.moves" );
				if( T.Count <= r ) { Prof.Out(); break; }
				bool bCons0;
				int nOff0;
				_Winner( _SamplesOf( Ord, Cur.StrRound, r, T[r].Starts ), T[r], out bCons0, out nOff0 );
				if( Diag ) Console.WriteLine( "    inv: iter {0}: round {1} of {2} wrong, {3} reset faces in the way{4}; evals {5}", nIter, r, Cur.Rounds, nOff0 % 1000, nOff0 >= 1000 ? ", none right" : "", nEvals );
				// (the places a move to or over changes that round's reset faces)
				int[] anPos = new int[N];
				for( int i = 0; i < N; i++ ) anPos[Ord[i]] = i;
				if( Diag2 ) {
					Console.WriteLine( "    inv:   starts {0}; reset faces {1}", string.Join( ",", T[r].Starts ), string.Join( " ", _SamplesOf( Ord, Cur.StrRound, r, T[r].Starts ).Select( id => id + "@" + anPos[id] + ":" + T[r].BestVal[id].ToString( "0.##" ) + (T[r].BestCons[id] ? "ok" : "x") ) ) );
					Console.WriteLine( "    inv:   faces that would do: {0}", string.Join( " ", Enumerable.Range( 0, N ).Where( i => T[r].BestVal[Ord[i]] > 0 && T[r].BestCons[Ord[i]] ).Select( i => Ord[i] + "@" + i + ":" + T[r].BestVal[Ord[i]].ToString( "0.##" ) ) ) );
					Console.WriteLine( "    inv:   by place: {0}", string.Join( " ", Enumerable.Range( 0, N ).Select( i => Ord[i] + (Cur.StrRound[Ord[i]] < r ? "-" : ":" + T[r].BestVal[Ord[i]].ToString( "0.##" ) + (T[r].BestCons[Ord[i]] ? "ok" : "")) ) ) );
				}
				HashSet<int> To = new HashSet<int>();
				for( int k = 0; k < T[r].Starts.Length; k++ ) {
					int p = T[r].Starts[k];
					for( int d = -1; d <= 1; d++ ) To.Add( Math.Max( 0, Math.Min( N - 1, p + d ) ) );
				}
				if( m_bWide ) { To.Add( 0 ); To.Add( N - 1 ); }
				List<int> Smp0 = _SamplesOf( Ord, Cur.StrRound, r, T[r].Starts ).ToList();
				foreach( int id in Smp0 ) for( int d = -1; d <= 1; d++ ) To.Add( Math.Max( 0, Math.Min( N - 1, anPos[id] + d ) ) );
				{
					int nBestCtr = Bnd.Max();
					if( r == 0 && nBestCtr > 0 ) { int p = Enumerable.Range( 0, N ).First( i => Bnd[Ord[i]] == nBestCtr ); To.Add( p ); if( p > 0 ) To.Add( p - 1 ); To.Add( 0 ); }
				}
				// Each move by what the tables say of it: 0 the round comes right; 1+n: n faces left in the way, fewer than now; then
				// the same number, but other reset faces; then those that change a round before to another right experiment...
				List<KeyValuePair<long, int[]>> Cands = new List<KeyValuePair<long, int[]>>();
				int[] RotTry = new int[N];
				_Intro( Ord );
				// (IntroSearch: the faces that would do that round, and the reset faces in their way, also moved with the order built
				// again around them, to the starts and the places by them)
				bool[] abIntro = null;
				if( bIntroMode ) {
					abIntro = new bool[N];
					foreach( int id in Enumerable.Range( 0, N ).Where( i => Cur.StrRound[Ord[i]] >= r && T[r].BestVal[Ord[i]] > 0 && T[r].BestCons[Ord[i]] ).OrderByDescending( i => T[r].BestVal[Ord[i]] ).ThenBy( i => i ).Take( IntroFaces ) ) abIntro[id] = true;
					foreach( int id in Smp0 ) abIntro[anPos[id]] = true;
				}
				// (the moves of one face alone, only what they change looked at)
				bool bFast = FastMoves && _ShiftOpen( Ord, Rot );
				int[] anTo = To.ToArray();
				ulong[][] aLooked = null;
				bool bCons00 = false, bAllRight = true;
				int nOff00 = 0;
				long[] anScanTo = new long[r + 1];
				if( bFast ) {
					_Look( Ord, Cur.StrRound, T, r );
					long nScan0 = Sim.Scan;
					_Winner( _SamplesOf( Ord, Cur.StrRound, r, T[r].Starts ), T[r], out bCons00, out nOff00 );
					Sim.Scan = nScan0;
					for( int q = 0; q < r; q++ ) { anScanTo[q + 1] = anScanTo[q] + _LookScan[q]; if( _LookWin[q] != Cur.WinFace[q] ) bAllRight = false; }
					// (by b, by a: the rounds that look at a place from a to b)
					aLooked = new ulong[anTo.Length][];
					int W = _nLookW;
					for( int nB = 0; nB < anTo.Length; nB++ ) {
						ulong[] L = aLooked[nB] = new ulong[N * W];
						int b = anTo[nB];
						for( int w = 0; w < W; w++ ) {
							ulong u = L[b * W + w] = _LookAt[b * W + w];
							for( int i = b - 1; i >= 0; i-- ) L[i * W + w] = u |= _LookAt[i * W + w];
							u = L[b * W + w];
							for( int i = b + 1; i < N; i++ ) L[i * W + w] = u |= _LookAt[i * W + w];
						}
					}
				}
				for( int a = 0; a < N; a++ ) {
					for( int nKind = 0; nKind < (abIntro != null && abIntro[a] ? 2 : 1); nKind++ ) {
					if( nKind == 1 ) Prof.In( "i.intro" );
					int[] ShiftNew = null;
					if( nKind == 0 && bFast ) {
						for( int nB = 0; nB < anTo.Length; nB++ ) {
							int b = anTo[nB];
							if( a == b || !_ShiftIn( a, b ) ) continue;
							int lo = Math.Min( a, b ), hi = Math.Max( a, b );
							int W = _nLookW;
							ulong[] L = aLooked[nB];
							bool bSameF = true, bOtherF = false;
							if( bAllRight ) {
								// (every round before comes out right where nothing it looks at moves: only the others gone through)
								int nDone = 0;
								for( int w = 0; w < W && bSameF; w++ ) {
									ulong u = L[a * W + w];
									if( w == (r >> 6) ) u &= (1UL << (r & 63)) - 1;
									for( ; u != 0 && bSameF; u &= u - 1 ) {
										int q = (w << 6) + _LowBit( u );
										Sim.Scan += anScanTo[q] - anScanTo[nDone];
										nDone = q + 1;
										bool bC;
										int nO;
										if( _Winner( _SamplesIn( _ShO, q, T[q].Starts, lo, hi, _bShSimple, a, b ), T[q], out bC, out nO ) != Cur.WinFace[q] ) { bSameF = false; bOtherF = bC; }
									}
								}
								if( bSameF ) Sim.Scan += anScanTo[r] - anScanTo[nDone];
							} else for( int q = 0; q < r && bSameF; q++ ) {
								if( (L[a * W + (q >> 6)] & (1UL << (q & 63))) == 0 ) {
									Sim.Scan += _LookScan[q];
									if( _LookWin[q] != Cur.WinFace[q] ) { bSameF = false; bOtherF = _LookCons[q]; }
									continue;
								}
								bool bC;
								int nO;
								if( _Winner( _SamplesIn( _ShO, q, T[q].Starts, lo, hi, _bShSimple, a, b ), T[q], out bC, out nO ) != Cur.WinFace[q] ) { bSameF = false; bOtherF = bC; }
							}
							long nKeyF = -1;
							if( !bSameF ) {
								if( bOtherF ) nKeyF = 3000;
							} else {
								bool bCons = bCons00, bSeq = true;
								int nOff = nOff00;
								if( (L[a * W + (r >> 6)] & (1UL << (r & 63))) == 0 ) Sim.Scan += _LookScan[r];
								else {
									List<int> S = _SamplesIn( _ShO, r, T[r].Starts, lo, hi, _bShSimple, a, b );
									_Winner( S, T[r], out bCons, out nOff );
									bSeq = S.SequenceEqual( Smp0 );
								}
								if( bCons ) nKeyF = 0;
								else if( nOff < nOff0 ) nKeyF = 1 + nOff;
								else if( nOff == nOff0 && !bSeq ) nKeyF = 2500;
							}
							_ShiftBack( lo, hi );
							if( nKeyF >= 0 ) Cands.Add( new KeyValuePair<long, int[]>( nKeyF * 100000L + Math.Abs( a - b ), new[] { a, b, 0 } ) );
						}
						continue;
					}
					foreach( int b in To ) {
						if( a == b ) continue;
						int[] New = nKind == 0 ? _Shift( Ord, a, b, Rot, RotTry ) : _IntroMove( Ord, a, b, Rot, RotTry );
#if LMTOOLS
						if( nKind == 1 && Diag2 && T[r].BestCons[Ord[a]] ) Console.WriteLine( "    intro: {0}@{1} to {2}: {3}", Ord[a], a, b, New == null ? "none" : "at " + Array.IndexOf( New, Ord[a] ) + ", samples " + string.Join( ",", _SamplesOf( New, Cur.StrRound, r, T[r].Starts ) ) + "; before: " + string.Join( " ", Enumerable.Range( Math.Max( 0, b - 8 ), 10 ).Select( i => New[i] + (Cur.StrRound[New[i]] < r ? "-" : "") ) ) );
#endif
						if( New == null ) continue;
						if( nKind == 1 ) {
							// (only where it is not what _Shift gives)
							ShiftNew = _Shift( Ord, a, b, Rot, new int[N] );
							if( ShiftNew != null && ShiftNew.SequenceEqual( New ) ) continue;
						}
						bool bSame = true, bOther = false;
						int loN = 0, hiN = N - 1;
						if( bFast ) { while( loN < N && New[loN] == Ord[loN] ) loN++; while( hiN > loN && New[hiN] == Ord[hiN] ) hiN--; }
						for( int q = 0; q < r && bSame; q++ ) {
							List<int> S = bFast ? _SamplesIn( New, q, T[q].Starts, loN, hiN, false, 0, 0 ) : _SamplesOf( New, Cur.StrRound, q, T[q].Starts );
							bool bC;
							int nO;
							if( _Winner( S, T[q], out bC, out nO ) != Cur.WinFace[q] ) { bSame = false; bOther = bC; }
						}
						long nKey;
						if( !bSame ) {
							if( !bOther ) continue;
							nKey = 3000;
						} else {
							bool bCons;
							int nOff;
							List<int> S = bFast ? _SamplesIn( New, r, T[r].Starts, loN, hiN, false, 0, 0 ) : _SamplesOf( New, Cur.StrRound, r, T[r].Starts );
							_Winner( S, T[r], out bCons, out nOff );
							if( !bCons && nOff > nOff0 ) continue;
							if( !bCons && nOff == nOff0 ) { if( S.SequenceEqual( Smp0 ) ) continue; nKey = 2500; }
							else nKey = bCons ? 0 : 1 + nOff;
						}
						Cands.Add( new KeyValuePair<long, int[]>( nKey * 100000L + Math.Abs( a - b ), new[] { a, b, nKind } ) );
					}
					if( nKind == 1 ) Prof.Out();
					}
				}
				Prof.Out( "i.moves" ); Prof.In( "i.try" );
				bool bMoved = false;
				int[] PlOrd = null, PlRot = null;
				Res PlRes = null;
				List<Tab> PlT = null;
				int nTried = 0;
				foreach( var kv in Cands.OrderBy( c => c.Key ) ) {
					if( nTried >= (nMode == 1 ? 40 : 60) || nEvals >= nBudget ) break;
					if( nMode == 1 && kv.Key >= 2500 * 100000L ) break;
					int[] NewRot = new int[N];
					int[] New = kv.Value[2] == 0 ? _Shift( Ord, kv.Value[0], kv.Value[1], Rot, NewRot ) : _IntroMove( Ord, kv.Value[0], kv.Value[1], Rot, NewRot );
					if( !Seen.Add( _Hash( New ) ^ _Hash( NewRot ) ) ) continue;
					Res Rn = _Eval( New, NewRot, true );
					nEvals++;
					nTried++;
					if( Diag2 && (nIter <= s_nDiagIters || bIntroMode) ) Console.WriteLine( "    inv:     move {0}@{1} to {2}{7} (key {3}): wrong round {4} of {5}{6}", Ord[kv.Value[0]], kv.Value[0], kv.Value[1], kv.Key / 100000, Rn.Bad, Rn.Rounds, Rn.Solved ? " solved" : "", kv.Value[2] == 1 ? " rebuilt" : "" );
					if( kv.Value[2] == 1 && (Rn.Solved || Rn.Bad > Cur.Bad) ) IntroMoves++;
					if( Rn.Solved || Rn.Bad > Cur.Bad ) {
						Ord = New; Rot = NewRot; Cur = Rn; T = null;
						bMoved = true;
						nPlateau = 0;
						break;
					}
					if( Rn.Bad < Cur.Bad ) continue;
					if( nMode == 1 ) {
						// (the loose way: the same round with fewer faces in the way as the tables said, not looked at again)
						if( kv.Key / 100000 < 1 + nOff0 ) {
							Ord = New; Rot = NewRot; Cur = Rn; T = null;
							bMoved = true;
							break;
						}
						continue;
					}
					// (the same round: fewer faces in the way by its own tables; or as many, kept in case nothing better turns up)
					List<Tab> Tn = _Tables( New, NewRot, r );
					if( Tn.Count <= r ) continue;
					bool bC;
					int nOffN;
					_Winner( _SamplesOf( New, Rn.StrRound, r, Tn[r].Starts ), Tn[r], out bC, out nOffN );
					if( nOffN < nOff0 ) {
						Ord = New; Rot = NewRot; Cur = Rn; T = Tn;
						bMoved = true;
						break;
					}
					if( nOffN == nOff0 && PlOrd == null ) { PlOrd = New; PlRot = NewRot; PlRes = Rn; PlT = Tn; }
				}
				Prof.Out( "i.try" ); Prof.In( "i.joint" );
				if( !bMoved && bIntroMode && JointSearch && JointDone.Add( _Hash( Ord ) ^ _Hash( Rot ) ^ (ulong)r ) ) {
					int[] NewRot;
					Res NewRes;
					int[] New = _JointMove( Ord, Rot, Cur, T, r, nOff0, ref nEvals, nBudget, Seen, out NewRot, out NewRes );
					if( New != null ) {
						Ord = New; Rot = NewRot; Cur = NewRes; T = null;
						bMoved = true;
						nPlateau = 0;
					}
				}
				Prof.Out( "i.joint" ); Prof.In( "i.rand" );
				if( !bMoved && PlOrd != null && nPlateau < 40 ) {
					Ord = PlOrd; Rot = PlRot; Cur = PlRes; T = PlT;
					nPlateau++;
					bMoved = true;
				}
				if( !bMoved ) {
					// (nothing the tables like holds: a random valid move that loses nothing)
					nStuck++;
					bool bAny = false;
					for( int nTry = 0; nTry < 200 && !bAny; nTry++ ) {
						int a = Rng.Next( N ), b = Rng.Next( N );
						if( a == b ) continue;
						int[] NewRot = new int[N];
						int[] New = _Shift( Ord, a, b, Rot, NewRot );
						if( New == null ) continue;
						if( !Seen.Add( _Hash( New ) ^ _Hash( NewRot ) ) ) continue;
						Res Rn = _Eval( New, NewRot, true );
						nEvals++;
						if( Rn.Solved || Rn.Bad >= Cur.Bad ) { Ord = New; Rot = NewRot; Cur = Rn; T = null; bAny = true; }
					}
					if( !bAny || nStuck > 60 ) break;
				}
				Prof.Out( "i.rand" );
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_CLOCKDIAG" ) != null ) Console.WriteLine( "    clock: mode {0}, {1} faces, {2} runs, {3} ms{4}, work {5}", nMode, N, nEvals, Watch.ElapsedMilliseconds, !Cur.Solved && nEvals < nBudget && _VMs( Watch, nWork0 ) >= nMaxMs ? " CLOCK" : "", Sim.Work + Sim.Scan / ScanPerWork - nWork0 );
#endif
			}
			Prof.Out( "i.rand" );
			nBudget = nBudgetIn;
			Note = string.Format( "{0} after {1} runs (first orders{3}): {2}", Cur.Solved ? "solved" : "left", nEvals, Cur.Solved ? "" : Cur.Bad > Cur.Rounds ? "every round right, " + Cur.Sub + " of the output's " + (TStrips.Count + NList) + " places" : "round " + Cur.Bad + " of " + Cur.Rounds + " wrong", First )
				+ (ListOdd > 0 ? " (" + ListOdd + " list faces of more cache hits than the one taken" + (ListHidden > 0 ? ", " + ListHidden + " hidden swap faces read" : "") + ")" : "") + (nCornerClash > 0 ? " (" + nCornerClash + " list faces not from their collision corner)" : "") + (m_nLearned > 0 ? " (" + m_nLearned + " hidden swap faces learnt)" : "");
#if LMTOOLS
			if( !Cur.Solved && Environment.GetEnvironmentVariable( "UNPASM_INVLAST" ) != null ) _DumpLast( Ord, Rot );
			if( !Cur.Solved && m_ArtOrd != null ) { _ArtWalk( Ord0, Rot0, "the first order" ); _ArtWalk( Ord, Rot, "the last order" ); }
#endif
			if( !Cur.Solved ) { FailOrd = Ord; FailRot = Rot; return null; }
			LastOrd = Ord; LastRot = Rot;
			List<int[]> Out = _Out( Ord, Rot );
			int[] OrdF = Ord, RotF = Rot;
			if( Good == null ) { bGood = true; return Out; }
			if( Good( Out ) ) { bGood = true; return Out; }
			// The average position too: on among the orders a move gives that run the same...
			Prof.In( "invwalk" );
			for( int nTry = 0; nTry < Math.Min( nBudget * 4, WalkTries ) && _VMs( Watch, nWork0 ) < MaxMs * 2; nTry++ ) {
				int a = Rng.Next( N ), b = Rng.Next( N );
				if( a == b ) continue;
				_Intro( Ord );
				int[] NewRot = new int[N];
				int[] New = _Shift( Ord, a, b, Rot, NewRot );
				if( New == null ) continue;
				if( !_Eval( New, NewRot, false ).Solved ) continue;
				Ord = New; Rot = NewRot;
				List<int[]> O2 = _Out( Ord, Rot );
				if( Good( O2 ) ) { bGood = true; return O2; }
			}
			// ...and nearer by: of the order that is right so far, each one move away (a face to another place, or turned where
			// nothing says from which corner it went in), tried on the sum first and only then run; a step on among the orders
			// that run the same, and again...
			// (the draws below are the sampler's own, from where the walk above left the generator: what the near search
			// draws must not change what the sampler finds.  godm_tank01's segment 0 was lost that way)
			Prof.In( "w.near" );
			Random RngSample = _CloneRng( Rng );
			if( QuickSum != null && NearTries > 0 ) {
				int nRuns = 0;
				for( int nStep = 0; nStep < NearSteps && nRuns < NearRuns && _VMs( Watch, nWork0 ) < MaxMs * 3; nStep++ ) {
					_Intro( Ord );
					for( int nTry = 0; nTry < NearTries && nRuns < NearRuns; nTry++ ) {
						int[] NewRot = new int[N];
						int[] New;
						int a = Rng.Next( N ), b = Rng.Next( N );
						if( (nTry & 3) == 3 ) {
							// (a turn: a strip face with no collision corner that brings no vertex in)
							int id = Ord[a];
							if( RotFix[id] >= 0 || id < NList ) continue;
							New = Ord; NewRot = (int[])Rot.Clone();
							NewRot[id] = (Rot[id] + 1 + (b & 1)) % 3;
							if( !_Valid( New, NewRot ) ) continue;
						} else {
							if( a == b ) continue;
							New = _Shift( Ord, a, b, Rot, NewRot );
							if( New == null ) continue;
						}
						if( _NotSum( New, NewRot ) ) continue;
						List<int[]> O2 = _Out( New, NewRot );
						if( !QuickSum( O2 ) ) continue;
						nRuns++;
						if( !_Eval( New, NewRot, false ).Solved ) continue;
						if( !Good( O2 ) ) continue;
						NearFound++;
						bGood = true;
						LastOrd = New; LastRot = NewRot;
						return O2;
					}
					// (a step on)
					for( int nTry = 0; nTry < 40; nTry++ ) {
						int a = Rng.Next( N ), b = Rng.Next( N );
						if( a == b ) continue;
						int[] NewRot = new int[N];
						int[] New = _Shift( Ord, a, b, Rot, NewRot );
						if( New == null || !_Eval( New, NewRot, false ).Solved ) continue;
						Ord = New; Rot = NewRot;
						break;
					}
				}
				LastOrd = Ord; LastRot = Rot;
			}
			// Still not: orders drawn at random among those that keep the packets' orders and the first uses, each tried on the
			// sum first (QuickSum: a few additions) and only one that gives it run through the stripper...
			Prof.Out( "w.near" ); Prof.In( "w.sample" );
			if( QuickSum != null && SampleTries > 0 ) {
				int[] OrdS, RotS;
				if( _SampleSum( RngSample, Good, out OrdS, out RotS ) ) {
					SampleFound++;
					bGood = true;
					LastOrd = OrdS; LastRot = RotS;
					return _Out( OrdS, RotS );
				}
			}
			// Still not: every order near the right ones at once (_BandSum)...
			Prof.Out( "w.sample" ); Prof.In( "w.band" );
			if( QuickSum != null && BandSum && Specs != null && Specs.Count > 0 ) {
				int[] OrdB, RotB;
				// (first the order a sweep over the mesh gives, polygon by polygon: _SweepOrder)
				List<int[]> SwO = new List<int[]>(), SwR = new List<int[]>();
				bool bBand = false;
				OrdB = RotB = null;
				if( BandSweep ) {
					// (four ways; each with the faces turned by class first, then the wider search from each)
					for( int nWay = 0; nWay < 4 && !bBand; nWay++ ) {
						int[] RotS;
						int[] OrdS = _SweepOrder( out RotS, (nWay & 1) == 0, (nWay & 2) != 0 );
						if( OrdS == null || SwO.Any( o => o.SequenceEqual( OrdS ) ) ) continue;
						SwO.Add( OrdS ); SwR.Add( RotS );
						int[] RotC;
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) == "2" ) Console.WriteLine( "    sweep: order {0}: {1}", nWay, string.Join( " ", OrdS.Select( id => string.Join( ",", Enumerable.Range( 0, 3 ).Select( k => F0[id][(RotS[id] + k) % 3] ) ) ) ) );
#endif
						if( _ClassTurns( OrdS, RotS, Good, out RotC ) ) { OrdB = OrdS; RotB = RotC; bBand = true; SweepFound++; }
					}
				}
				bBand = bBand || _BandSum( OrdF, RotF, Good, out OrdB, out RotB ) || (!Ord.SequenceEqual( OrdF ) && _BandSum( Ord, Rot, Good, out OrdB, out RotB ));
				if( !bBand && BandEarly ) {
					// (and near the order a modeller's mesh more likely had: each face as soon as its vertices are all in)
					int[] RotE;
					int[] OrdE = _Earliest( OrdF, RotF, out RotE );
					if( OrdE != null && !OrdE.SequenceEqual( OrdF ) && !OrdE.SequenceEqual( Ord ) ) bBand = _BandSum( OrdE, RotE, Good, out OrdB, out RotB );
					// (...but not before the other triangle of its polygon: a ring's last quad has its vertices in from the start)
					if( !bBand && BandPoly ) {
						int[] RotP;
						int[] OrdP = _Earliest( OrdF, RotF, out RotP, true );
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) == "2" ) {
							int[] anPt = _Partners();
							Console.WriteLine( "    band: polygon order {0}: {1}", OrdP == null ? "none" : OrdE != null && OrdP.SequenceEqual( OrdE ) ? "the earliest" : "", OrdP == null ? "" : string.Join( " ", OrdP.Select( id => string.Join( ",", Enumerable.Range( 0, 3 ).Select( k => F0[id][(RotP[id] + k) % 3] ) ) + (anPt != null && anPt[id] >= 0 ? "~" + F0[anPt[id]].Sum() : "") ) ) );
							if( OrdE != null ) Console.WriteLine( "    band: earliest order: {0}", string.Join( " ", OrdE.Select( id => string.Join( ",", Enumerable.Range( 0, 3 ).Select( k => F0[id][(RotE[id] + k) % 3] ) ) ) ) );
						}
#endif
						if( OrdP != null && !OrdP.SequenceEqual( OrdF ) && !OrdP.SequenceEqual( Ord ) && (OrdE == null || !OrdP.SequenceEqual( OrdE )) ) bBand = _BandSum( OrdP, RotP, Good, out OrdB, out RotB );
					}
				}
				// (the wider search from the sweep orders last: before the others it found gowratbal01's lists an order with the
				// material's sum that left the segment's wrong, r65s)
				for( int n = 0; n < SwO.Count && !bBand; n++ ) bBand = _BandSum( SwO[n], SwR[n], Good, out OrdB, out RotB );
				if( bBand ) {
					BandFound++;
					bGood = true;
					LastOrd = OrdB; LastRot = RotB;
					return _Out( OrdB, RotB );
				}
			}
			// ...and the order as it is with its free faces turned (_TurnSum)
			Prof.Out( "w.band" ); Prof.In( "w.turn" );
			if( QuickSum != null && TurnSum && Specs != null && Specs.Count > 0 ) {
				int[] RotT;
				if( _TurnSum( OrdF, RotF, Good, out RotT ) ) {
					TurnFound++;
					bGood = true;
					LastOrd = OrdF; LastRot = RotT;
					return _Out( OrdF, RotT );
				}
			}
			// (FirstOnFail: nothing gives the sum, and then the first order found stands, not the one the walks ended on)
			if( FirstOnFail ) { LastOrd = OrdF; LastRot = RotF; return _Out( OrdF, RotF ); }
			return _Out( Ord, Rot );
		}

		public static bool FirstOnFail;

		// A sum an order is held to, taken apart: what was summed before this list's corners, each vertex's position in it, what is
		// added after, and the product that must come out (a material's average position, a segment's sphere centre)...
		public class SumSpec {
			public Func<int, Vec3?> PosOf;
			public float SX, SY, SZ;
			public Vec3[] After;
			public float Mul;
			public Vec3 Want;
			public string What = "";
		}
		public static List<SumSpec> Specs;
		public static bool BandSum = true, BandEarly = true, BandPoly = true, BandSweep = true;
		public static int BandWideFaces = 160, BandRunsList = 6000;		// (96 and 3000 lost gowhrock02, 120 faces: r65s; 400 took gomp12_sky, 374 faces, over 40 minutes)
		int m_nBandRuns;
		public static int SweepFound;
		public static int BandWidth = 8, BandStates = 100000, BandRuns = 1200, BandMs = 1800000, BandFound, BandTried, BandNoSum, BandNoRun;
		public static long BandWork = 8000000;
		public static double BandOff = 5, BandDrift = 6.5;		// (--bandoff, --banddrift; 0: every order tried.  8 let the skies' lists of 96 and 48 faces through at just under 8: 18 and 15 tries in gowh_sky, none found)

		[System.Runtime.InteropServices.StructLayout( System.Runtime.InteropServices.LayoutKind.Explicit )]
		struct FloatBits {
			[System.Runtime.InteropServices.FieldOffset( 0 )] public float F;
			[System.Runtime.InteropServices.FieldOffset( 0 )] public uint U;
		}
		// (floats counted in their order: the next float up is one more)
		static long _Ordinal( float f ) {
			FloatBits b = new FloatBits();
			b.F = f;
			return (b.U & 0x80000000u) == 0 ? (long)b.U : -(long)(b.U & 0x7fffffffu);
		}
		static float _FromOrdinal( long o ) {
			FloatBits b = new FloatBits();
			b.U = o >= 0 ? (uint)o : (0x80000000u | (uint)(-o));
			return b.F;
		}
		// The sums right after this list's last corner that end at the wanted value: what comes after is added to any of them
		// alike, and of two sums the greater never ends lower, so they are one run of floats (or none)...
		static bool _SumRange( float[] afAfter, float fMul, float fWant, out float fLo, out float fHi ) {
			fLo = fHi = 0;
			Func<long, float> End = o => {
				float x = _FromOrdinal( o );
				for( int k = 0; k < afAfter.Length; k++ ) x = (float)(x + afAfter[k]);
				return (float)(x * fMul);
			};
			long nMin = _Ordinal( -float.MaxValue ), nMax = _Ordinal( float.MaxValue );
			// (the first that ends at it or over)
			long a = nMin, b = nMax;
			while( a < b ) {
				long m = a + (b - a) / 2;
				if( End( m ) >= fWant ) b = m; else a = m + 1;
			}
			if( End( a ) != fWant ) return false;
			long nLo = a;
			// (the last that ends at it)
			b = nMax;
			while( a < b ) {
				long m = a + (b - a + 1) / 2;
				if( End( m ) <= fWant ) a = m; else b = m - 1;
			}
			fLo = _FromOrdinal( nLo ); fHi = _FromOrdinal( a );
			return true;
		}

		// The order a modeller's mesh most likely had, from the vertices' first uses alone.  A mesh is written polygon by
		// polygon in a sweep: the two triangles of a quad one after the other, each polygon next to the one before, a new
		// row from where the last began.  So: the partner of the face just placed, if it can go now; else, of the faces that
		// can go now and whose partner could follow them, one across an edge of the face just placed before others, one that
		// brings no vertex in before one that brings the next in (bNextFirst; else these two the other way round), one that
		// brings fewer vertices in (bMoreFirst: more, a quad's (a,b,c) before its (a,c,d)), then the first as drawn.  (gomc_sky01's dome: the cap's fan, then the band's quads from where the fan began, the quad that closes the
		// ring last though its vertices are all in from the first quad on.)  A free face goes in as drawn...
		int[] _SweepOrder( out int[] RotOut, bool bNextFirst, bool bMoreFirst ) {
			int[] R = RotFix.Select( r => Math.Max( r, 0 ) ).ToArray();
			RotOut = R;
			int[] anPartner = _Partners();
			if( anPartner == null ) return null;
			Dictionary<long, List<int>> ByEdge = new Dictionary<long, List<int>>();
			Func<int, int, long> Key = ( a, b ) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
			for( int id = 0; id < N; id++ ) {
				for( int k = 0; k < 3; k++ ) {
					long key = Key( F0[id][k], F0[id][(k + 1) % 3] );
					List<int> L;
					if( !ByEdge.TryGetValue( key, out L ) ) ByEdge[key] = L = new List<int>();
					L.Add( id );
				}
			}
			Dictionary<int, List<int>> ByPacket = new Dictionary<int, List<int>>();
			for( int id = 0; id < N; id++ ) {
				if( Info[id] == null ) continue;
				List<int> L;
				if( !ByPacket.TryGetValue( Info[id][0], out L ) ) ByPacket[Info[id][0]] = L = new List<int>();
				L.Add( id );
			}
			bool[] abSeen = new bool[MaxV + 2], abPlaced = new bool[N];
			int nNext = Lo, nLast = -1, nTurn = 0, nNew = 0;
			// (0: can't go now; 1: brings no vertex in; 2: brings the next in, turned nTurn)
			Func<int, int> Kind = id => {
				if( Info[id] != null ) foreach( int id2 in ByPacket[Info[id][0]] ) if( !abPlaced[id2] && Info[id2][1] < Info[id][1] ) return 0;
				int[] f = F0[id];
				nNew = 0;
				for( int k = 0; k < 3; k++ ) if( f[k] >= Lo && !abSeen[f[k]] ) nNew++;
				nTurn = R[id];
				if( nNew == 0 ) return 1;
				for( int t = 0; t < 3; t++ ) {
					int r = RotFix[id] >= 0 ? RotFix[id] : t, n = nNext;
					bool b = true;
					for( int k = 0; k < 3; k++ ) { int v = f[(r + k) % 3]; if( v >= Lo && !abSeen[v] ) { if( v != n ) { b = false; break; } n++; } }
					if( b ) { nTurn = r; return 2; }
					if( RotFix[id] >= 0 ) break;
				}
				return 0;
			};
			Func<int, int, bool> Adjacent = ( a, b ) => {
				if( a < 0 || b < 0 ) return false;
				for( int k = 0; k < 3; k++ ) if( ByEdge[Key( F0[a][k], F0[a][(k + 1) % 3] )].Contains( b ) ) return true;
				return false;
			};
			List<int> Out = new List<int>();
			while( Out.Count < N ) {
				int nPick = -1, nPickTurn = 0, nPickNew = 0;
				if( nLast >= 0 && anPartner[nLast] >= 0 && !abPlaced[anPartner[nLast]] && Kind( anPartner[nLast] ) != 0 ) {
					nPick = anPartner[nLast]; nPickTurn = nTurn; nPickNew = nNew;
				} else {
					long nBest = long.MaxValue;
					for( int nPass = 0; nPass < 2 && nPick < 0; nPass++ ) {
						for( int id = 0; id < N; id++ ) {
							if( abPlaced[id] ) continue;
							int k = Kind( id );
							if( k == 0 ) continue;
							int nT = nTurn, nN = nNew;
							if( nPass == 0 && anPartner[id] >= 0 && !abPlaced[anPartner[id]] ) {
								// (could its partner follow it?)
								List<int> Marked = new List<int>();
								foreach( int v in F0[id] ) if( v >= Lo && !abSeen[v] ) { abSeen[v] = true; Marked.Add( v ); }
								nNext += nN;
								abPlaced[id] = true;
								bool bFollows = Kind( anPartner[id] ) != 0;
								abPlaced[id] = false;
								nNext -= nN;
								foreach( int v in Marked ) abSeen[v] = false;
								if( !bFollows ) continue;
							}
							long nAdj = Adjacent( nLast, id ) ? 0 : 1, nKind = k == 1 ? 0 : 1;
							long nKey = ((bNextFirst ? nAdj : nKind) << 40) | ((bNextFirst ? nKind : nAdj) << 36) | ((long)(bMoreFirst ? 3 - nN : nN) << 32) | (uint)id;
							if( nKey < nBest ) { nBest = nKey; nPick = id; nPickTurn = nT; nPickNew = nN; }
						}
					}
					if( nPick < 0 ) return null;
				}
				R[nPick] = nPickTurn;
				foreach( int v in F0[nPick] ) if( v >= Lo ) abSeen[v] = true;
				nNext += nPickNew;
				abPlaced[nPick] = true;
				Out.Add( nPick );
				nLast = nPick;
			}
			int[] anOut = Out.ToArray();
			return _Valid( anOut, R ) ? anOut : null;
		}

		// A strip's faces by their place in it, even and odd: a row of quads drawn as a strip has the first triangles of its
		// quads at the even places and the second at the odd, and the modeller's tool wrote each kind from the same corner.
		// So the faces of a class turned alike: every choice while they are few, else all strips alike and one class apart...
		bool _ClassTurns( int[] Ord, int[] Rot, Func<List<int[]>, bool> Good, out int[] RotOut ) {
			RotOut = null;
			int[] anClass = Enumerable.Repeat( -1, N ).ToArray();
			int nClasses = 0;
			{
				int id = NList;
				for( int st = 0; st < TStrips.Count; st++ ) {
					int[] a = TStrips[st];
					bool[] abUsed = new bool[2];
					for( int t = 0; t + 2 < a.Length; t++ ) {
						if( a[t] == a[t + 1] || a[t + 1] == a[t + 2] || a[t] == a[t + 2] ) continue;
						if( id >= N ) return false;
						if( RotFix[id] < 0 ) { anClass[id] = st * 2 + (t & 1); abUsed[t & 1] = true; }
						id++;
					}
				}
				if( id != N ) return false;
				Dictionary<int, int> Map = new Dictionary<int, int>();
				for( int i = 0; i < N; i++ ) {
					if( anClass[i] < 0 ) continue;
					int c;
					if( !Map.TryGetValue( anClass[i], out c ) ) Map[anClass[i]] = c = Map.Count;
					anClass[i] = c | ((anClass[i] & 1) << 16);
				}
				nClasses = Map.Count;
			}
			if( nClasses == 0 ) return false;
			List<int[]> Combos = new List<int[]>();
			double fAll = Math.Pow( 3, nClasses );
			if( fAll <= 20000 ) {
				for( int n = 0; n < (int)fAll; n++ ) {
					int[] c = new int[nClasses];
					for( int k = 0, m = n; k < nClasses; k++, m /= 3 ) c[k] = m % 3;
					Combos.Add( c );
				}
			} else {
				// (all strips alike, 9 ways by even and odd; then each with one class apart)
				for( int e = 0; e < 3; e++ ) {
					for( int o = 0; o < 3; o++ ) {
						int[] c = new int[nClasses];
						for( int i = 0; i < N; i++ ) if( anClass[i] >= 0 ) c[anClass[i] & 0xFFFF] = (anClass[i] >> 16) == 0 ? e : o;
						Combos.Add( c );
						for( int k = 0; k < nClasses; k++ ) for( int t = 1; t < 3; t++ ) { int[] c2 = (int[])c.Clone(); c2[k] = (c2[k] + t) % 3; Combos.Add( c2 ); }
					}
				}
			}
			int nRuns = 0;
			foreach( int[] c in Combos ) {
				int[] NewRot = (int[])Rot.Clone();
				for( int i = 0; i < N; i++ ) if( anClass[i] >= 0 ) NewRot[i] = c[anClass[i] & 0xFFFF];
				if( !_Valid( Ord, NewRot ) ) continue;
				if( _NotSum( Ord, NewRot ) ) continue;
				List<int[]> O2 = _Out( Ord, NewRot );
				if( !QuickSum( O2 ) ) continue;
				if( ++nRuns > 200 ) break;
				if( !_Eval( Ord, NewRot, false ).Solved ) continue;
				if( Good != null && !Good( O2 ) ) continue;
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) Console.WriteLine( "    sweep: {0} faces ({1} list), {2} classes of strip faces: found, turns {3}", N, NList, nClasses, string.Join( "", c ) );
#endif
				RotOut = NewRot;
				return true;
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) Console.WriteLine( "    sweep: {0} faces ({1} list), {2} classes of strip faces, {3} choices: none ({4} gave the sums)", N, NList, nClasses, Combos.Count, nRuns );
#endif
			return false;
		}

		// Each face's partner: the face across one of its edges whose plane is its own (normals within a degree and a half), the
		// nearest in plane where there are two; -1: none.  Positions from the first sum asked...
		int[] _Partners() {
			Func<int, Vec3?> Pos = PosOf != null ? PosOf : Specs != null && Specs.Count > 0 ? Specs[0].PosOf : null;
			if( Pos == null ) return null;
			double[][] Nrm = new double[N][];
			for( int id = 0; id < N; id++ ) {
				Vec3? a = Pos( F0[id][0] ), b = Pos( F0[id][1] ), c = Pos( F0[id][2] );
				if( a == null || b == null || c == null ) return null;
				double ux = (double)b.Value.X - a.Value.X, uy = (double)b.Value.Y - a.Value.Y, uz = (double)b.Value.Z - a.Value.Z;
				double vx = (double)c.Value.X - a.Value.X, vy = (double)c.Value.Y - a.Value.Y, vz = (double)c.Value.Z - a.Value.Z;
				double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
				double fLen = Math.Sqrt( nx * nx + ny * ny + nz * nz );
				Nrm[id] = fLen > 0 ? new[] { nx / fLen, ny / fLen, nz / fLen } : new[] { 0.0, 0.0, 0.0 };
			}
			Dictionary<long, List<int>> ByEdge = new Dictionary<long, List<int>>();
			Func<int, int, long> Key = ( a, b ) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
			for( int id = 0; id < N; id++ ) {
				for( int k = 0; k < 3; k++ ) {
					long key = Key( F0[id][k], F0[id][(k + 1) % 3] );
					List<int> L;
					if( !ByEdge.TryGetValue( key, out L ) ) ByEdge[key] = L = new List<int>();
					L.Add( id );
				}
			}
			int[] anPartner = new int[N];
			for( int id = 0; id < N; id++ ) {
				anPartner[id] = -1;
				double fBest = 0.9996;
				for( int k = 0; k < 3; k++ ) {
					foreach( int id2 in ByEdge[Key( F0[id][k], F0[id][(k + 1) % 3] )] ) {
						if( id2 == id ) continue;
						double fDot = Nrm[id][0] * Nrm[id2][0] + Nrm[id][1] * Nrm[id2][1] + Nrm[id][2] * Nrm[id2][2];
						if( fDot > fBest ) { fBest = fDot; anPartner[id] = id2; }
					}
				}
			}
			// (a pair is two faces that choose each other)
			for( int id = 0; id < N; id++ ) if( anPartner[id] >= 0 && anPartner[anPartner[id]] != id ) anPartner[id] = -1 - anPartner[id];
			for( int id = 0; id < N; id++ ) if( anPartner[id] < -1 ) anPartner[id] = -1;
			return anPartner;
		}

		// The sums by the faces' turns alone.  A strip face that no collision triangle holds to a corner went into the sum from
		// any of its three (two, where it brings two vertices in), and nothing compiled says which; the sampler and the searches
		// above leave it as drawn.  The order stays the right one; the turns of its first half are drawn at random many times
		// and the sums they leave at the middle kept; then turns of the second half are drawn, and for each the sums at the
		// middle that it would carry to the wanted values are worked back (a greater sum never ends lower, so they are a run
		// of floats an axis, found by bisection) and looked up among those kept.  Two million draws a half meet in a space of
		// millions of millions of sums...
		public static bool TurnSum = false;		// (off: it found 2 lists of gomc_sky01 and none of 26 on o17's DIFF meshes, the sweep order finds those, and it is bound by the clock; --turnsum)
		public static int TurnFirst = 2000000, TurnSecond = 3000000, TurnRuns = 400, TurnMs = 90000, TurnFound, TurnTried, TurnMet;
		static ulong _Mix( ulong x ) {
			x += 0x9E3779B97F4A7C15UL;
			x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
			x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
			return x ^ (x >> 31);
		}
		bool _TurnSum( int[] Ord, int[] Rot, Func<List<int[]>, bool> Good, out int[] RotOut ) {
			RotOut = null;
			List<SumSpec> Sp = Specs;
			if( Sp == null || Sp.Count == 0 || FS != F0 || N < 4 ) return false;
			System.Diagnostics.Stopwatch W = System.Diagnostics.Stopwatch.StartNew();
			int nA = Sp.Count * 3;
			// (the turns each place may take, the order as it is)
			int[][] aTurns = new int[N][];
			List<int> Free = new List<int>();
			{
				bool[] abSeen = new bool[MaxV + 2];
				int nNext = Lo;
				for( int q = 0; q < N; q++ ) {
					int id = Ord[q];
					int[] f = F0[id];
					int nNew = 0;
					for( int c = 0; c < 3; c++ ) if( f[c] >= Lo && !abSeen[f[c]] ) nNew++;
					if( RotFix[id] >= 0 ) {
						aTurns[q] = new[] { Rot[id] };
					} else {
						List<int> L = new List<int>();
						for( int t = 0; t < 3; t++ ) {
							int r = (Rot[id] + t) % 3, n = nNext;
							bool bOK = true;
							for( int c = 0; c < 3 && bOK; c++ ) {
								int v = f[(r + c) % 3];
								if( v >= Lo && !abSeen[v] ) { if( v != n ) bOK = false; n++; }
							}
							if( bOK ) L.Add( r );
						}
						if( L.Count == 0 ) return false;
						aTurns[q] = L.ToArray();
						if( L.Count > 1 ) Free.Add( q );
					}
					for( int c = 0; c < 3; c++ ) if( f[c] >= Lo ) abSeen[f[c]] = true;
					nNext += nNew;
				}
			}
			if( Free.Count < 6 ) return false;
			TurnTried++;
			float[][] P = new float[nA][];
			for( int a = 0; a < nA; a++ ) P[a] = new float[MaxV + 1];
			{
				bool[] abHave = new bool[MaxV + 1];
				for( int id = 0; id < N; id++ ) {
					foreach( int v in F0[id] ) {
						if( abHave[v] ) continue;
						abHave[v] = true;
						for( int si = 0; si < Sp.Count; si++ ) {
							Vec3? p = Sp[si].PosOf( v );
							if( p == null ) return false;
							P[si * 3][v] = p.Value.X; P[si * 3 + 1][v] = p.Value.Y; P[si * 3 + 2][v] = p.Value.Z;
						}
					}
				}
			}
			float[] afLo = new float[nA], afHi = new float[nA], afStart = new float[nA];
			for( int a = 0; a < nA; a++ ) {
				SumSpec x = Sp[a / 3];
				int j = a % 3;
				float[] afAfter = x.After == null ? new float[0] : x.After.Select( p => j == 0 ? p.X : j == 1 ? p.Y : p.Z ).ToArray();
				afStart[a] = j == 0 ? x.SX : j == 1 ? x.SY : x.SZ;
				if( !_SumRange( afAfter, x.Mul, j == 0 ? x.Want.X : j == 1 ? x.Want.Y : x.Want.Z, out afLo[a], out afHi[a] ) ) return false;
			}
			int h = Free[Free.Count / 2];
			// (how many ways each half has: no more draws than a few times that)
			double fWays1 = 1, fWays2 = 1;
			foreach( int q in Free ) { if( q < h ) fWays1 *= aTurns[q].Length; else fWays2 *= aTurns[q].Length; }
			int nM1 = (int)Math.Min( (double)TurnFirst, fWays1 * 3 ), nM2 = (int)Math.Min( (double)TurnSecond, fWays2 * 3 );
			// (the exact sum of the second half, and how large the sums get on the way, for where to look)
			double[] afRest = new double[nA], afStep = new double[nA];
			for( int a = 0; a < nA; a++ ) {
				float fS = afStart[a];
				double fMax = Math.Max( Math.Abs( fS ), Math.Max( Math.Abs( afLo[a] ), Math.Abs( afHi[a] ) ) );
				for( int q = 0; q < N; q++ ) {
					int[] f = F0[Ord[q]];
					for( int c = 0; c < 3; c++ ) {
						float fP = P[a][f[c]];
						fS = (float)(fS + fP);
						fMax = Math.Max( fMax, Math.Abs( fS ) );
						if( q >= h ) afRest[a] += fP;
					}
				}
				afStep[a] = (double)_FromOrdinal( _Ordinal( (float)(fMax * 4) ) + 1 ) - (double)(float)(fMax * 4);
			}
			FloatBits fb = new FloatBits();
			// (the first half)
			Dictionary<ulong, int> Met = new Dictionary<ulong, int>();
			float[] afS = new float[nA];
			for( int i = 0; i < nM1; i++ ) {
				for( int a = 0; a < nA; a++ ) afS[a] = afStart[a];
				for( int q = 0; q < h; q++ ) {
					int[] f = F0[Ord[q]];
					int[] T = aTurns[q];
					int r = T.Length == 1 ? T[0] : T[(int)(_Mix( (ulong)i * 1000003UL + (ulong)q ) % (ulong)T.Length)];
					int v0 = f[r], v1 = f[(r + 1) % 3], v2 = f[(r + 2) % 3];
					for( int a = 0; a < nA; a++ ) {
						float[] Pa = P[a];
						float x = afS[a];
						x = (float)(x + Pa[v0]); x = (float)(x + Pa[v1]); x = (float)(x + Pa[v2]);
						afS[a] = x;
					}
				}
				ulong hk = 1469598103934665603UL;
				for( int a = 0; a < nA; a++ ) { fb.F = afS[a]; hk = (hk ^ fb.U) * 1099511628211UL; hk ^= hk >> 29; }
				if( !Met.ContainsKey( hk ) ) Met[hk] = i;
				if( (i & 0xFFFF) == 0 && ClockCaps && W.ElapsedMilliseconds > TurnMs / 3 ) break;
			}
			// (the second half)
			int nLen = (N - h) * 3, nRuns = 0, nHits = 0, nNotRun = 0, nNotGood = 0, nDrawn = 0;
			int[] anSeq = new int[nLen];
			long[] anLo = new long[nA], anHi = new long[nA];
			HashSet<ulong> Tried = new HashSet<ulong>();
			for( int j = 0; j < nM2 && nRuns < TurnRuns; j++ ) {
				if( (j & 0xFFF) == 0 && ClockCaps && W.ElapsedMilliseconds > TurnMs ) break;
				nDrawn++;
				for( int q = h; q < N; q++ ) {
					int[] f = F0[Ord[q]];
					int[] T = aTurns[q];
					int r = T.Length == 1 ? T[0] : T[(int)(_Mix( (ulong)j * 1000003UL + (ulong)q + 0x5555555555UL ) % (ulong)T.Length)];
					int n = (q - h) * 3;
					anSeq[n] = f[r]; anSeq[n + 1] = f[(r + 1) % 3]; anSeq[n + 2] = f[(r + 2) % 3];
				}
				bool bAny = true;
				long nCombos = 1;
				for( int a = 0; a < nA && bAny; a++ ) {
					float[] Pa = P[a];
					double fC = (double)afLo[a] - afRest[a], fW = (6.0 * (N - h) + 8) * afStep[a] + ((double)afHi[a] - afLo[a]);
					long oA = _Ordinal( (float)(fC - fW) ), oB = _Ordinal( (float)(fC + fW) );
					// (the first sum that ends at the low value or over)
					long lo = oA, hi = oB;
					while( lo < hi ) {
						long m = lo + (hi - lo) / 2;
						float x = _FromOrdinal( m );
						for( int k = 0; k < nLen; k++ ) x = (float)(x + Pa[anSeq[k]]);
						if( x >= afLo[a] ) hi = m; else lo = m + 1;
					}
					{
						float x = _FromOrdinal( lo );
						for( int k = 0; k < nLen; k++ ) x = (float)(x + Pa[anSeq[k]]);
						if( x < afLo[a] || x > afHi[a] ) { bAny = false; break; }
					}
					anLo[a] = lo;
					// (the last that ends at the high value or under)
					hi = oB;
					while( lo < hi ) {
						long m = lo + (hi - lo + 1) / 2;
						float x = _FromOrdinal( m );
						for( int k = 0; k < nLen; k++ ) x = (float)(x + Pa[anSeq[k]]);
						if( x <= afHi[a] ) lo = m; else hi = m - 1;
					}
					anHi[a] = lo;
					nCombos *= anHi[a] - anLo[a] + 1;
					if( nCombos > 4096 ) bAny = false;
				}
				if( !bAny ) continue;
				// (each sum of those runs, an axis each: is it one the first half left?)
				long[] anAt = (long[])anLo.Clone();
				for( long c = 0; c < nCombos; c++ ) {
					ulong hk = 1469598103934665603UL;
					for( int a = 0; a < nA; a++ ) { fb.F = _FromOrdinal( anAt[a] ); hk = (hk ^ fb.U) * 1099511628211UL; hk ^= hk >> 29; }
					int i;
					if( Met.TryGetValue( hk, out i ) ) {
						nHits++;
						int[] NewRot = (int[])Rot.Clone();
						for( int q = 0; q < N; q++ ) {
							int[] T = aTurns[q];
							if( T.Length == 1 ) { NewRot[Ord[q]] = T[0]; continue; }
							NewRot[Ord[q]] = q < h ? T[(int)(_Mix( (ulong)i * 1000003UL + (ulong)q ) % (ulong)T.Length)] : T[(int)(_Mix( (ulong)j * 1000003UL + (ulong)q + 0x5555555555UL ) % (ulong)T.Length)];
						}
						int[] Chk = (int[])NewRot.Clone();
						if( _Valid( Ord, Chk ) && Chk.SequenceEqual( NewRot ) && Tried.Add( _Hash( NewRot ) ) ) {
							List<int[]> O2 = _Out( Ord, NewRot );
							if( QuickSum( O2 ) ) {
								nRuns++;
								if( !_Eval( Ord, NewRot, false ).Solved ) nNotRun++;
								else if( Good != null && !Good( O2 ) ) nNotGood++;
								else {
#if LMTOOLS
									if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) Console.WriteLine( "    turn: {0} faces, {1} free, {2} sums: found at run {3}; {4} sums of the first half, {5} draws of the second, {6} met; {7} ms", N, Free.Count, Sp.Count, nRuns, Met.Count, nDrawn, nHits, W.ElapsedMilliseconds );
#endif
									TurnMet += nHits;
									RotOut = NewRot;
									return true;
								}
							}
						}
					}
					for( int a = 0; a < nA; a++ ) { if( anAt[a] < anHi[a] ) { anAt[a]++; break; } anAt[a] = anLo[a]; }
				}
			}
			TurnMet += nHits;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) Console.WriteLine( "    turn: {0} faces, {1} free, {2} sums: not found; {3} sums of the first half, {4} draws of the second, {5} met, {6} run, not by the stripper {7}, not good {8}; {9} ms", N, Free.Count, Sp.Count, Met.Count, nDrawn, nHits, nRuns, nNotRun, nNotGood, W.ElapsedMilliseconds );
#endif
			return false;
		}

		// A valid order's faces that bring no vertex in, each moved up to where its vertices are all in (and its packet's faces
		// before it are placed)...
		int[] _Earliest( int[] Ord, int[] Rot, out int[] RotOut, bool bPoly = false ) {
			RotOut = (int[])Rot.Clone();
			// (bPoly: a modeller's mesh is polygons, each one's triangles one after the other.  A face's partner is the face
			// across an edge that lies in its plane; a face that brings no vertex in waits for its partner, or goes with it
			// when both are free; and a free strip face goes in as drawn, the turn a row of quads was most likely written with)
			int[] anPartner = null;
			if( bPoly ) {
				anPartner = _Partners();
				if( anPartner == null ) return null;
				for( int id = NList; id < N; id++ ) if( RotFix[id] < 0 ) RotOut[id] = 0;
			}
			bool[] abSeen = new bool[MaxV + 2], abPlaced = new bool[N], abChain = new bool[N];
			foreach( int id in Ord ) {
				foreach( int v in F0[id] ) if( v >= Lo && !abSeen[v] ) { abSeen[v] = true; abChain[id] = true; }
			}
			Array.Clear( abSeen, 0, abSeen.Length );
			Dictionary<int, List<int>> ByPacket = new Dictionary<int, List<int>>();
			foreach( int id in Ord ) {
				if( Info[id] == null ) continue;
				List<int> L;
				if( !ByPacket.TryGetValue( Info[id][0], out L ) ) ByPacket[Info[id][0]] = L = new List<int>();
				L.Add( id );
			}
			List<int> Float = Ord.Where( id => !abChain[id] ).ToList(), New = new List<int>();
			Func<int, bool> Free0 = id => {
				foreach( int v in F0[id] ) if( v >= Lo && !abSeen[v] ) return false;
				if( Info[id] != null ) foreach( int id2 in ByPacket[Info[id][0]] ) if( !abPlaced[id2] && Info[id2][1] < Info[id][1] ) return false;
				return true;
			};
			Func<int, bool> Free = id => {
				if( !Free0( id ) ) return false;
				if( anPartner == null || anPartner[id] < 0 || abPlaced[anPartner[id]] ) return true;
				return !abChain[anPartner[id]] && Free0( anPartner[id] );
			};
			Action Floaters = () => {
				for( bool bAny = true; bAny; ) {
					bAny = false;
					for( int n = 0; n < Float.Count; n++ ) {
						int id = Float[n];
						if( abPlaced[id] || !Free( id ) ) continue;
						abPlaced[id] = true;
						New.Add( id );
						bAny = true;
					}
				}
			};
			foreach( int id in Ord ) {
				if( !abChain[id] ) continue;
				abPlaced[id] = true;
				New.Add( id );
				foreach( int v in F0[id] ) if( v >= Lo ) abSeen[v] = true;
				Floaters();
			}
			if( New.Count != N ) return null;
			int[] a = New.ToArray();
			return _Valid( a, RotOut ) ? a : null;
		}

		// The sums by every order near one that is right in its strips: the faces no more than BandWidth places from where that
		// order has them, and a strip face that nothing holds to a corner turned each way.  Orders are gone through all at once,
		// face by face: what an order's start leaves behind is the faces placed and the sums so far, and two starts that leave
		// the same go on as one.  Of the many that leaves, those whose sums can no longer end at the wanted values are dropped
		// (what is left to add is known, and each addition rounds by half a step at most), then the furthest off down to
		// BandStates.  The orders that end on every sum are run through the stripper, those with the fewest changes first...
		bool _BandSum( int[] Ord, int[] Rot, Func<List<int[]>, bool> Good, out int[] OrdOut, out int[] RotOut ) {
			OrdOut = null; RotOut = null;
			System.Diagnostics.Stopwatch W = System.Diagnostics.Stopwatch.StartNew();
			// (the order given itself, where it was made here and never tried)
			{
				int[] Chk = (int[])Rot.Clone();
				if( _Valid( Ord, Chk ) && Chk.SequenceEqual( Rot ) ) {
					List<int[]> O0 = _Out( Ord, Rot );
					if( QuickSum( O0 ) && _Eval( Ord, Rot, false ).Solved && (Good == null || Good( O0 )) ) {
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) Console.WriteLine( "    band: {0} faces ({1} list): the order given", N, NList );
#endif
						OrdOut = Ord; RotOut = Rot;
						return true;
					}
				}
			}
			// (then wider, for a list of up to BandWideFaces faces: the first width of a longer one already fills the states
			// kept.  Not by the clock: a run on a busy machine must give what a run on an idle one gives; BandMs is only a
			// guard, the states kept and the orders run, BandRunsList for all the searches of one list, bound the work)
			int nWas = 0;
			foreach( int nWidth in new[] { BandWidth, BandWidth * 2, 31 } ) {
				int d = Math.Max( 1, Math.Min( Math.Min( nWidth, 31 ), N - 1 ) );
				if( d <= nWas ) break;
				if( nWas > 0 && (N > BandWideFaces || m_nBandRuns >= BandRunsList) ) break;
				nWas = d;
				bool bNone;
				if( _BandSumAt( d, Ord, Rot, Good, out OrdOut, out RotOut, out bNone ) ) return true;
				if( bNone ) break;
			}
			return false;
		}
		// How far the wanted sums are from where the orders near this one end, in those ends' own spread: 200 orders drawn with
		// each face up to d places from its own (the additions' rounding leans one way with the positions' own bits, so that the
		// sum without rounding tells less)...
		double _DriftOff( int d, int[] Ord, int[] Rot, float[][] P, float[] afStart, float[] afLo, float[] afHi, double[] afScale ) {
			const int nDraws = 200;
			int nA = P.Length;
			Random Rng = new Random( N * 31 + d );
			double[] af1 = new double[nA], af2 = new double[nA], afKey = new double[N];
			int[] an = new int[N];
			for( int n = 0; n < nDraws; n++ ) {
				for( int q = 0; q < N; q++ ) { an[q] = q; afKey[q] = q + Rng.NextDouble() * d; }
				Array.Sort( afKey, an );
				float[] afS = (float[])afStart.Clone();
				for( int i = 0; i < N; i++ ) {
					int id = Ord[an[i]], r = Rot[id];
					int[] f = F0[id];
					if( RotFix[id] < 0 && f[0] < Lo && f[1] < Lo && f[2] < Lo ) r = Rng.Next( 3 );
					for( int k = 0; k < 3; k++ ) { int v = f[(r + k) % 3]; for( int a = 0; a < nA; a++ ) afS[a] = (float)(afS[a] + P[a][v]); }
				}
				for( int a = 0; a < nA; a++ ) { double x = (double)afS[a] - afStart[a]; af1[a] += x; af2[a] += x * x; }
			}
			double fMost = 0;
			for( int a = 0; a < nA; a++ ) {
				if( afScale[a] <= 0 ) continue;
				double fMean = af1[a] / nDraws, fSd = Math.Sqrt( Math.Max( 0, af2[a] / nDraws - fMean * fMean ) );
				fMean += afStart[a];
				double fOff = Math.Max( 0, Math.Max( afLo[a] - fMean, fMean - afHi[a] ) );
				fMost = Math.Max( fMost, fOff / Math.Max( fSd, afScale[a] * 0.5 ) );
			}
			return fMost;
		}
		bool _BandSumAt( int d, int[] Ord, int[] Rot, Func<List<int[]>, bool> Good, out int[] OrdOut, out int[] RotOut, out bool bNone ) {
			OrdOut = null; RotOut = null;
			bNone = true;
			List<SumSpec> Sp = Specs;
			if( Sp == null || Sp.Count == 0 || FS != F0 || N < 2 ) return false;
			System.Diagnostics.Stopwatch W = System.Diagnostics.Stopwatch.StartNew();
			int nA = Sp.Count * 3;
			int K = (int)Math.Max( 2000L, Math.Min( (long)BandStates, BandWork / N ) ), HK = K * 4, EK = K * 6;
			BandTried++;
			float[][] P = new float[nA][];
			for( int a = 0; a < nA; a++ ) P[a] = new float[MaxV + 1];
			bool[] abHave = new bool[MaxV + 1];
			for( int id = 0; id < N; id++ ) {
				foreach( int v in F0[id] ) {
					if( abHave[v] ) continue;
					abHave[v] = true;
					for( int si = 0; si < Sp.Count; si++ ) {
						Vec3? p = Sp[si].PosOf( v );
						if( p == null ) return false;
						P[si * 3][v] = p.Value.X; P[si * 3 + 1][v] = p.Value.Y; P[si * 3 + 2][v] = p.Value.Z;
					}
				}
			}
			float[] afLo = new float[nA], afHi = new float[nA], afStart = new float[nA];
			for( int a = 0; a < nA; a++ ) {
				SumSpec x = Sp[a / 3];
				int j = a % 3;
				float[] afAfter = x.After == null ? new float[0] : x.After.Select( p => j == 0 ? p.X : j == 1 ? p.Y : p.Z ).ToArray();
				afStart[a] = j == 0 ? x.SX : j == 1 ? x.SY : x.SZ;
				if( !_SumRange( afAfter, x.Mul, j == 0 ? x.Want.X : j == 1 ? x.Want.Y : x.Want.Z, out afLo[a], out afHi[a] ) ) { BandNoSum++; return false; }
			}
			bNone = false;
			// (along the order given: the sums without rounding up to each place, and how large they get)
			double[][] ExRef = new double[nA][], ExFace = new double[nA][];
			double[] afScale = new double[nA], afCentre = new double[nA], afHalf = new double[nA];
			for( int a = 0; a < nA; a++ ) {
				ExRef[a] = new double[N + 1]; ExFace[a] = new double[N];
				float fS = afStart[a];
				double fMax = Math.Max( Math.Abs( fS ), Math.Max( Math.Abs( afLo[a] ), Math.Abs( afHi[a] ) ) );
				for( int q = 0; q < N; q++ ) {
					int[] f = F0[Ord[q]];
					int r = Rot[Ord[q]];
					for( int k = 0; k < 3; k++ ) {
						float fP = P[a][f[(r + k) % 3]];
						fS = (float)(fS + fP);
						fMax = Math.Max( fMax, Math.Abs( fS ) );
						ExFace[a][q] += fP;
					}
					ExRef[a][q + 1] = ExRef[a][q] + ExFace[a][q];
				}
				afScale[a] = (double)_FromOrdinal( _Ordinal( (float)fMax ) + 1 ) - (double)(float)fMax;
				afCentre[a] = ((double)afLo[a] + afHi[a]) * 0.5;
				afHalf[a] = ((double)afHi[a] - afLo[a]) * 0.5;
			}
			// (how far off the sum without rounding is, in the spread the additions' rounding has at most (0.29 of the largest sum's step each,
			// squares added), and how far off the orders near this one end (_DriftOff): where both are over BandOff, or the second over
			// BandDrift, the order is not gone through.  Of 110 lists found with o24's and o25's meshes none had more than 3.9 for the
			// lower of the two or 5.4 for the second)
			double fSpread = 0;
			for( int a = 0; a < nA; a++ ) if( afScale[a] > 0 ) fSpread = Math.Max( fSpread, Math.Max( 0, Math.Abs( (double)afStart[a] + ExRef[a][N] - afCentre[a] ) - afHalf[a] ) / (afScale[a] * 0.2887 * Math.Sqrt( 3.0 * N )) );
			double fDrift = _DriftOff( d, Ord, Rot, P, afStart, afLo, afHi, afScale );
			if( (BandOff > 0 && Math.Min( fSpread, fDrift ) > BandOff) || (BandDrift > 0 && fDrift > BandDrift) ) { BandNoRun++; return false; }
			string sOff = "";
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) {
				// (how far the sum without rounding is from the wanted one, in steps of the largest sum on the way; and with one or two faces more)
				for( int a = 0; a < nA; a++ ) sOff += (a % 3 == 0 ? " " + Sp[a / 3].What + ":" : ",") + (afScale[a] > 0 ? (((double)afStart[a] + ExRef[a][N] - afCentre[a]) / afScale[a]).ToString( "F1" ) : "-");
				sOff += "; drift " + fDrift.ToString( "F1" );
				sOff += "; spread " + fSpread.ToString( "F1" ) + "; sums over " + string.Join( " ", Enumerable.Range( 0, nA ).Select( a => (afStart[a] + ExRef[a][N]).ToString( "G6" ) ) );
			}
#endif
			int[] anAxisIn = new int[nA];
			long[] anNear = new long[nA], anMinOff = new long[nA], anMaxOff = new long[nA];
			for( int a = 0; a < nA; a++ ) { anNear[a] = long.MaxValue; anMinOff[a] = long.MaxValue; anMaxOff[a] = long.MinValue; }
			int nEndTried = 0;
			// (where the order given first uses each vertex, and how many it has brought in before each place)
			int[] anFirst = new int[MaxV + 1], anIntro = new int[N + 1];
			for( int v = 0; v <= MaxV; v++ ) anFirst[v] = int.MaxValue;
			for( int q = 0; q < N; q++ ) {
				anIntro[q + 1] = anIntro[q];
				foreach( int v in F0[Ord[q]] ) if( v >= Lo && anFirst[v] == int.MaxValue ) { anFirst[v] = q; anIntro[q + 1]++; }
			}
			// (the faces of its packet a face must come after: those of the highest place below its own)
			int[][] aPred = new int[N][];
			{
				Dictionary<int, List<int>> ByPacket = new Dictionary<int, List<int>>();
				for( int q = 0; q < N; q++ ) {
					int[] Inf = Info[Ord[q]];
					if( Inf == null ) continue;
					List<int> L;
					if( !ByPacket.TryGetValue( Inf[0], out L ) ) ByPacket[Inf[0]] = L = new List<int>();
					L.Add( q );
				}
				foreach( List<int> L in ByPacket.Values ) {
					foreach( int q in L ) {
						int nMine = Info[Ord[q]][1], nBest = int.MinValue;
						foreach( int q2 in L ) { int n2 = Info[Ord[q2]][1]; if( n2 < nMine && n2 > nBest ) nBest = n2; }
						if( nBest == int.MinValue ) continue;
						aPred[q] = L.Where( q2 => Info[Ord[q2]][1] == nBest ).ToArray();
					}
				}
			}
			int[] cP = new int[K], nP = new int[HK], cCost = new int[K], nCost = new int[HK], nPar = new int[HK], nMv = new int[HK];
			ulong[] cM = new ulong[K], nM = new ulong[HK];
			float[] cS = new float[K * nA], nS = new float[HK * nA];
			double[] nScore = new double[HK];
			// (every way found into a state kept, by state: the orders that end on the sums are many more than the sums they end on)
			int[][] EStart = new int[N + 1][], EPar = new int[N + 1][], EMv = new int[N + 1][], ECost = new int[N + 1][];
			ECost[0] = new int[1];
			int[] eChild = new int[EK], ePar = new int[EK], eMv = new int[EK];
			int[] anStamp = new int[MaxV + 1];
			int nStamp = 0, nCur = 1;
			for( int a = 0; a < nA; a++ ) cS[a] = afStart[a];
			Random RngSel = new Random( N * 17 + d );
			int nCutFaces = 0;
			long nCutAt = nBandCut;
			for( int k = 0; k < N; k++ ) {
				int nNext = 0, nRem = N - k - 1, nEdges = 0;
				double fSlack = 3.0 * nRem + 1;
				if( ClockCaps && W.ElapsedMilliseconds > BandMs ) return false;
				long nCutWas = nBandCut;
				Prof.In( "b.step" );
				_BandStep( k, d, nA, nCur, nRem, fSlack, HK, EK, Ord, Rot, aPred, anFirst, anIntro, P, afLo, afHi, ExRef, ExFace, afScale, afCentre, afHalf,
					cP, cM, cS, cCost, nP, nM, nS, nCost, nPar, nMv, nScore, eChild, ePar, eMv, anStamp, ref nStamp, ref nNext, ref nEdges, nRem == 0 ? anAxisIn : null, anNear, anMinOff, anMaxOff, ref nEndTried );
				Prof.Out(); Prof.In( "b.keep" );
				if( nBandCut > nCutWas ) nCutFaces++;
				if( nNext == 0 ) {
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) Console.WriteLine( "    band: {0} faces, {1} sums, width {2}: nothing left at face {3} ({4} states before); {7} ms; cut at {8} places, {9} children; off{5}{6}", N, Sp.Count, d, k, nCur, sOff, nRem == 0 ? "; of " + nEndTried + " ends right by axis " + string.Join( " ", anAxisIn ) + "; nearest, least, most floats off " + string.Join( " ", Enumerable.Range( 0, nA ).Select( a => anNear[a] + "/" + anMinOff[a] + "/" + anMaxOff[a] ) ) : "", W.ElapsedMilliseconds, nCutFaces, nBandCut - nCutAt );
#endif
					BandNoRun++;
					Prof.Out( "b.keep" );
					return false;
				}
				int nKeep = Math.Min( nNext, K );
				int[] anSel = Enumerable.Range( 0, nNext ).ToArray();
				if( nNext > K ) {
					// (half the nearest, half any of the rest: an order whose rounding all goes one way is far off until its end)
					double[] afKey = new double[nNext];
					Array.Copy( nScore, afKey, nNext );
					Array.Sort( afKey, anSel );
					// (...and a quarter those of the fewest changes from the order given)
					{
						int nFrom = K / 2, nLen = nNext - nFrom;
						int[] anRest = new int[nLen], anKeyC = new int[nLen];
						Array.Copy( anSel, nFrom, anRest, 0, nLen );
						for( int n = 0; n < nLen; n++ ) anKeyC[n] = nCost[anRest[n]];
						Array.Sort( anKeyC, anRest );
						Array.Copy( anRest, 0, anSel, nFrom, nLen );
					}
					for( int n = K / 2 + K / 4; n < K; n++ ) {
						int j = n + RngSel.Next( nNext - n );
						int t = anSel[n]; anSel[n] = anSel[j]; anSel[j] = t;
					}
				}
				int[] anNewAt = new int[nNext];
				for( int n = 0; n < nNext; n++ ) anNewAt[n] = -1;
				for( int n = 0; n < nKeep; n++ ) {
					int j = anSel[n];
					anNewAt[j] = n;
					cP[n] = nP[j]; cM[n] = nM[j]; cCost[n] = nCost[j];
					Array.Copy( nS, j * nA, cS, n * nA, nA );
				}
				// (the ways in, by the state they lead to; a state's first is the one it was found by, or the edges ran out and it is given it)
				int[] anCount = new int[nKeep + 1];
				bool[] abHasEdge = new bool[nKeep];
				for( int e = 0; e < nEdges; e++ ) { int c = anNewAt[eChild[e]]; if( c >= 0 ) { anCount[c + 1]++; abHasEdge[c] = true; } }
				for( int n = 0; n < nKeep; n++ ) if( !abHasEdge[n] ) anCount[n + 1]++;
				for( int n = 0; n < nKeep; n++ ) anCount[n + 1] += anCount[n];
				int[] aEP = new int[anCount[nKeep]], aEM = new int[anCount[nKeep]], anFill = new int[nKeep];
				for( int e = 0; e < nEdges; e++ ) {
					int c = anNewAt[eChild[e]];
					if( c < 0 ) continue;
					int at = anCount[c] + anFill[c]++;
					aEP[at] = ePar[e]; aEM[at] = eMv[e];
				}
				for( int n = 0; n < nKeep; n++ ) if( !abHasEdge[n] ) { aEP[anCount[n]] = nPar[anSel[n]]; aEM[anCount[n]] = nMv[anSel[n]]; }
				EStart[k + 1] = anCount; EPar[k + 1] = aEP; EMv[k + 1] = aEM;
				ECost[k + 1] = new int[nKeep];
				Array.Copy( cCost, ECost[k + 1], nKeep );
				nCur = nKeep;
				Prof.Out( "b.keep" );
			}
			// (the orders that end on every sum, the fewest changes first, through the stripper)
			int[] anEnd = Enumerable.Range( 0, nCur ).OrderBy( n => cCost[n] ).ToArray();
			int nRuns = 0, nBadValid = 0, nBadSum = 0, nNotRun = 0, nNotGood = 0, nTwice = 0;
			HashSet<ulong> Tried = new HashSet<ulong>();
			Random RngB = new Random( N * 31 + d );
			for( int nTry = 0; nTry < BandRuns * 20 && nCur > 0; nTry++ ) {
				if( nRuns >= BandRuns || m_nBandRuns >= BandRunsList || (ClockCaps && W.ElapsedMilliseconds > BandMs * 2) ) break;
				// (each end by the way back of the fewest changes from the order given, then by ways that leave it at random
				// places, more and more of them)
				int nEnd = anEnd[nTry % nCur];
				double fStray = nTry < nCur ? 0 : Math.Min( 0.5, (double)(nTry / nCur) / N );
				int[] New = new int[N], NewRot = (int[])Rot.Clone();
				int nIdx = nEnd;
				for( int k = N; k >= 1; k-- ) {
					int nFrom = EStart[k][nIdx], nWays = EStart[k][nIdx + 1] - nFrom;
					int e = nFrom;
					if( nWays > 1 ) {
						if( fStray > 0 && RngB.NextDouble() < fStray ) {
							e = nFrom + RngB.Next( nWays );
						} else {
							int nBest = int.MaxValue;
							for( int w = 0; w < nWays; w++ ) {
								int c = ECost[k - 1][EPar[k][nFrom + w]] + (EMv[k][nFrom + w] & 3);
								if( c < nBest ) { nBest = c; e = nFrom + w; }
							}
						}
					}
					int mv = EMv[k][e];
					New[k - 1] = Ord[mv >> 4];
					NewRot[Ord[mv >> 4]] = (mv >> 2) & 3;
					nIdx = EPar[k][e];
				}
				if( !Tried.Add( _Hash( New ) ^ (_Hash( NewRot ) * 31) ) ) { nTwice++; continue; }
				int[] Chk = (int[])NewRot.Clone();
				if( !_Valid( New, Chk ) || !Chk.SequenceEqual( NewRot ) ) { nBadValid++; continue; }
				List<int[]> O2 = _Out( New, NewRot );
				if( !QuickSum( O2 ) ) { nBadSum++; continue; }
				nRuns++; m_nBandRuns++;
				if( !_Eval( New, NewRot, false ).Solved ) { nNotRun++; continue; }
				if( Good != null && !Good( O2 ) ) { nNotGood++; continue; }
				OrdOut = New; RotOut = NewRot;
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) Console.WriteLine( "    band: {0} faces ({1} list), {2} sums, width {3}: found at run {4} of {5} ends; {6} ms; off{8}; changes: {7}", N, NList, Sp.Count, d, nRuns, nCur, W.ElapsedMilliseconds, string.Join( " ", Enumerable.Range( 0, N ).Where( q => New[q] != Ord[q] || NewRot[New[q]] != Rot[New[q]] ).Take( 40 ).Select( q => q + ":" + string.Join( ",", F0[Ord[q]] ) + "r" + Rot[Ord[q]] + ">" + string.Join( ",", F0[New[q]] ) + "r" + NewRot[New[q]] ) ), sOff );
#endif
				return true;
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_BANDDIAG" ) != null ) Console.WriteLine( "    band: {0} faces ({1} list), {2} sums, width {3}, {4} states: {5} sums' ends, {6} orders run, bad {7}, not valid {8}, not by the stripper {9}, not good {10}; {11} ms; cut at {12} places, {13} children{14}", N, NList, Sp.Count, d, K, nCur, nRuns, nBadSum, nBadValid, nNotRun, nNotGood, W.ElapsedMilliseconds, nCutFaces, nBandCut - nCutAt, sOff );
#endif
			return false;
		}
		// One place of _BandSumAt: every state gone on with by each face that may go there.  A state is known by the faces placed and the
		// sums' bits, hashed (_bsCell: a table of its own, two numbers a cell side by side, the hash and the stamp and state: one
		// reach into memory each; emptied by the stamp)...
		ulong[] _bsCell;
		uint _nBsStamp;
		long nBandCut;		// (the children dropped where HK is full: the diag)
		unsafe void _BandStep( int k, int d, int nA, int nCur, int nRem, double fSlack, int HK, int EK, int[] Ord, int[] Rot, int[][] aPred, int[] anFirst, int[] anIntro, float[][] P, float[] afLo, float[] afHi,
			double[][] ExRef, double[][] ExFace, double[] afScale, double[] afCentre, double[] afHalf, int[] cPa, ulong[] cMa, float[] cSa, int[] cCosta, int[] nPa, ulong[] nMa, float[] nSa, int[] nCosta, int[] nPara, int[] nMva, double[] nScorea,
			int[] eChilda, int[] ePara, int[] eMva, int[] anStampa, ref int nStampR, ref int nNextR, ref int nEdgesR, int[] anAxisIn, long[] anNear, long[] anMinOff, long[] anMaxOff, ref int nEndTried ) {
			int nBits = 12;
			while( (1 << nBits) < HK * 2 ) nBits++;
			if( _bsCell == null || _bsCell.Length != 2 << nBits ) { _bsCell = new ulong[2 << nBits]; _nBsStamp = 0; }
			ulong nBs = ++_nBsStamp;
			int nShift = 64 - nBits, nMask = (1 << nBits) - 1;
			int nNext = 0, nEdges = 0, nStamp = nStampR;
			// (the faces' corners, positions and what each place's face adds, side by side)
			int[] anF = new int[N * 3];
			float[] afP = new float[N * 3 * nA];
			double[] afFace = new double[N * nA], afLeft = new double[(N + 1) * nA];
			for( int q = 0; q < N; q++ ) {
				int[] f = F0[Ord[q]];
				for( int c = 0; c < 3; c++ ) { anF[q * 3 + c] = f[c]; for( int a = 0; a < nA; a++ ) afP[(q * 3 + c) * nA + a] = P[a][f[c]]; }
				for( int a = 0; a < nA; a++ ) afFace[q * nA + a] = ExFace[a][q];
			}
			for( int p = 0; p <= N; p++ ) for( int a = 0; a < nA; a++ ) afLeft[p * nA + a] = ExRef[a][N] - ExRef[a][p];
			double* afExtra = stackalloc double[nA];
			float* afNew = stackalloc float[nA];
			double* afMost = stackalloc double[nA];
			bool* abNew = stackalloc bool[3];
			for( int a = 0; a < nA; a++ ) afMost[a] = fSlack * afScale[a];
			fixed( int* cP = cPa, cCost = cCosta, nP = nPa, nCost = nCosta, nPar = nPara, nMv = nMva, eChild = eChilda, ePar = ePara, eMv = eMva, anStamp = anStampa, F = anF, pFirst = anFirst )
			fixed( ulong* cM = cMa, nM = nMa, bsCell = _bsCell )
			fixed( float* cS = cSa, nS = nSa, pP = afP )
			fixed( double* nScore = nScorea, pFace = afFace, pLeft = afLeft, pCentre = afCentre, pHalf = afHalf, pScale = afScale ) {
				for( int i = 0; i < nCur; i++ ) {
					int p = cP[i];
					ulong m = cM[i];
					nStamp++;
					int nSeenExtra = 0;
					for( int a = 0; a < nA; a++ ) afExtra[a] = 0;
					{
						ulong mm = m;
						for( int b = 0; mm != 0; mm >>= 1, b++ ) {
							if( (mm & 1) == 0 ) continue;
							int q = p + 1 + b;
							for( int c = q * 3; c < q * 3 + 3; c++ ) { int v = F[c]; if( v >= Lo && pFirst[v] >= p && anStamp[v] != nStamp ) { anStamp[v] = nStamp; nSeenExtra++; } }
							double* pf = pFace + q * nA;
							for( int a = 0; a < nA; a++ ) afExtra[a] += pf[a];
						}
					}
					int nNx = Lo + anIntro[p] + nSeenExtra;
					int nQMax = k - p >= d ? p : Math.Min( N - 1, Math.Min( k + d, p + 63 ) );
					float* pS = cS + i * nA;
					double* pL = pLeft + p * nA;
					for( int q = p; q <= nQMax; q++ ) {
						if( q > p && ((m >> (q - p - 1)) & 1) != 0 ) continue;
						int id = Ord[q];
						int* f = F + q * 3;
						int[] Pred = aPred[q];
						if( Pred != null ) {
							bool bAll = true;
							foreach( int q2 in Pred ) if( !(q2 < p || (q2 > p && q2 - p - 1 < 64 && ((m >> (q2 - p - 1)) & 1) != 0)) ) { bAll = false; break; }
							if( !bAll ) continue;
						}
						int nNewV = 0;
						for( int c = 0; c < 3; c++ ) { int v = f[c]; bool b = v >= Lo && pFirst[v] >= p && anStamp[v] != nStamp; abNew[c] = b; if( b ) nNewV++; }
						int p2 = p;
						ulong m2 = m;
						if( q == p ) {
							p2 = p + 1;
							while( (m2 & 1) != 0 ) { m2 >>= 1; p2++; }
							m2 >>= 1;
						} else {
							m2 |= 1UL << (q - p - 1);
						}
						int nTurns = RotFix[id] >= 0 ? 1 : 3, nRot = Rot[id];
						double* pf2 = pFace + q * nA;
						float* pQ = pP + q * 3 * nA;
						for( int t = 0; t < nTurns; t++ ) {
							int r = nRot + t; if( r >= 3 ) r -= 3;
							int r1 = r == 2 ? 0 : r + 1, r2 = r == 0 ? 2 : r - 1;
							if( nNewV > 0 ) {
								int n = nNx;
								if( abNew[r] ) { if( f[r] != n ) continue; n++; }
								if( abNew[r1] ) { if( f[r1] != n ) continue; n++; }
								if( abNew[r2] ) { if( f[r2] != n ) continue; }
							}
							float* p0 = pQ + r * nA;
							float* p1 = pQ + r1 * nA;
							float* pp2 = pQ + r2 * nA;
							double fScore = 0;
							bool bIn = true;
							ulong h = (ulong)(uint)p2 * 0x9E3779B97F4A7C15UL ^ m2 * 0xC2B2AE3D27D4EB4FUL;
							for( int a = 0; a < nA && (bIn || nRem == 0); a++ ) {
								float x = pS[a];
								x = (float)(x + p0[a]); x = (float)(x + p1[a]); x = (float)(x + pp2[a]);
								afNew[a] = x;
								if( nRem == 0 ) {
									if( x < afLo[a] || x > afHi[a] ) bIn = false; else anAxisIn[a]++;
									if( a == 0 ) nEndTried++;
									long nOff = x < afLo[a] ? _Ordinal( x ) - _Ordinal( afLo[a] ) : x > afHi[a] ? _Ordinal( x ) - _Ordinal( afHi[a] ) : 0;
									if( Math.Abs( nOff ) < Math.Abs( anNear[a] ) ) anNear[a] = nOff;
									if( nOff < anMinOff[a] ) anMinOff[a] = nOff;
									if( nOff > anMaxOff[a] ) anMaxOff[a] = nOff;
								} else {
									double fDev = Math.Abs( (double)x + (pL[a] - afExtra[a] - pf2[a]) - pCentre[a] ) - pHalf[a];
									if( fDev > afMost[a] ) { bIn = false; break; }
									if( fDev > 0 && pScale[a] > 0 ) { double g = fDev / pScale[a]; if( g > fScore ) fScore = g; }
								}
								h = (h ^ *(uint*)&x) * 1099511628211UL;
								h ^= h >> 29;
							}
							if( !bIn ) continue;
							int nEC = (q != p ? 1 : 0) + (t != 0 ? 1 : 0);
							int nCell = (int)((h * 0x9E3779B97F4A7C15UL) >> nShift);
							ulong* pc = bsCell + nCell * 2;
							while( (pc[1] >> 32) == nBs && pc[0] != h ) { nCell = (nCell + 1) & nMask; pc = bsCell + nCell * 2; }
							if( (pc[1] >> 32) == nBs ) {
								int nAt = (int)(uint)pc[1];
								if( nEdges < EK ) { eChild[nEdges] = nAt; ePar[nEdges] = i; eMv[nEdges] = (q << 4) | (r << 2) | nEC; nEdges++; }
								if( cCost[i] + nEC < nCost[nAt] ) nCost[nAt] = cCost[i] + nEC;
								continue;
							}
							if( nNext >= HK ) { nBandCut++; continue; }
							pc[0] = h; pc[1] = (nBs << 32) | (uint)nNext;
							if( nEdges < EK ) { eChild[nEdges] = nNext; ePar[nEdges] = i; eMv[nEdges] = (q << 4) | (r << 2) | nEC; nEdges++; }
							nP[nNext] = p2; nM[nNext] = m2;
							float* pN = nS + nNext * nA;
							for( int a = 0; a < nA; a++ ) pN[a] = afNew[a];
							nCost[nNext] = cCost[i] + nEC;
							nScore[nNext] = fScore + nCost[nNext] * 1e-6;
							nPar[nNext] = i; nMv[nNext] = (q << 4) | (r << 2) | nEC;
							nNext++;
						}
					}
				}
			}
			nStampR = nStamp; nNextR = nNext; nEdgesR = nEdges;
		}
		static Random _CloneRng( Random Rng ) {
			using( System.IO.MemoryStream Ms = new System.IO.MemoryStream() ) {
				System.Runtime.Serialization.Formatters.Binary.BinaryFormatter Fmt = new System.Runtime.Serialization.Formatters.Binary.BinaryFormatter();
				Fmt.Serialize( Ms, Rng );
				Ms.Position = 0;
				return (Random)Fmt.Deserialize( Ms );
			}
		}
		public static Func<List<int[]>, bool> QuickSum;
		// (QuickSum's sums on arrays, an axis at a time: true where one of them is not the one wanted, so that QuickSum need not be asked.
		// QuickExtra: whether the second sum's own no is of use to its caller, which then is to be asked)
		// (QuickExtraAt: which of Specs is its; -1: QuickSum is not Specs')
		public static Func<bool> QuickExtra;
		public static int QuickExtraAt = -1;
		float[][] _SpPos;
		float[] _SpStart, _SpLo, _SpHi;
		bool _bSpNone, _bSpSet;
		bool _NotSum( int[] Ord, int[] Rot ) {
			if( !_bSpSet ) {
				_bSpSet = true;
				List<SumSpec> Sp = Specs;
				_bSpNone = QuickExtraAt < 0 || Sp == null || Sp.Count == 0 || FS != F0;
				int nA = _bSpNone ? 0 : Sp.Count * 3;
				_SpPos = new float[nA][]; _SpStart = new float[nA]; _SpLo = new float[nA]; _SpHi = new float[nA];
				for( int a = 0; a < nA; a++ ) _SpPos[a] = new float[MaxV + 1];
				for( int si = 0; si < nA / 3 && !_bSpNone; si++ ) {
					foreach( int[] f in F0 ) foreach( int v in f ) {
						Vec3? p = Sp[si].PosOf( v );
						if( p == null ) { _bSpNone = true; break; }
						_SpPos[si * 3][v] = p.Value.X; _SpPos[si * 3 + 1][v] = p.Value.Y; _SpPos[si * 3 + 2][v] = p.Value.Z;
					}
				}
				for( int a = 0; a < nA && !_bSpNone; a++ ) {
					SumSpec x = Sp[a / 3];
					int j = a % 3;
					float[] afAfter = x.After == null ? new float[0] : x.After.Select( p => j == 0 ? p.X : j == 1 ? p.Y : p.Z ).ToArray();
					_SpStart[a] = j == 0 ? x.SX : j == 1 ? x.SY : x.SZ;
					// (the sums past the list that end at the one wanted: none, a run that is empty)
					if( !_SumRange( afAfter, x.Mul, j == 0 ? x.Want.X : j == 1 ? x.Want.Y : x.Want.Z, out _SpLo[a], out _SpHi[a] ) ) { _SpLo[a] = 1; _SpHi[a] = -1; }
				}
			}
			if( _bSpNone ) return false;
			int[] Q = _SpSeq ?? (_SpSeq = new int[N * 3]);
			for( int i = 0, n = 0; i < N; i++ ) { int[] f = F0[Ord[i]]; int r = Rot[Ord[i]]; Q[n++] = f[r]; Q[n++] = f[r == 2 ? 0 : r + 1]; Q[n++] = f[r == 0 ? 2 : r - 1]; }
			for( int a = 0; a < _SpPos.Length; a++ ) {
				if( a == QuickExtraAt * 3 && QuickExtra != null && QuickExtra() ) return false;
				float[] P = _SpPos[a];
				float x = _SpStart[a];
				for( int n = 0; n < Q.Length; n++ ) x = (float)(x + P[Q[n]]);
				if( !(x >= _SpLo[a] && x <= _SpHi[a]) ) return true;
			}
			return false;
		}
		int[] _SpSeq;
		public static int SampleTries = 60000, SampleRuns = 400, SampleFound;
		public static long SampleWork = 400000000;
		public static int NearTries = 3000, NearSteps = 30, NearRuns = 600, NearFound;
		bool _SampleSum( Random Rng, Func<List<int[]>, bool> Good, out int[] OrdOut, out int[] RotOut ) {
			OrdOut = null; RotOut = null;
			List<List<int>> Chains = new List<List<int>>();
			foreach( var g in Enumerable.Range( 0, N ).GroupBy( id => Info[id] == null ? -1 - id : Info[id][0] ) ) Chains.Add( g.OrderBy( id => Info[id] == null ? 0 : Info[id][1] ).ToList() );
			int nC = Chains.Count;
			int[][] aChains = Chains.Select( c => c.ToArray() ).ToArray();
			int[] At = new int[nC], O = new int[N], Allowed = new int[nC];
			int nRuns = 0;
			// (a draw costs the faces times the packets: no more than SampleWork of that in all.  gormpzzle, three lists of some
			// 1400 faces in a segment whose sum nothing gives, was still drawing after two hours in o16)
			long nPer = Math.Max( 1L, (long)N * Math.Max( 1, nC ) );
			int nMaxTries = (int)Math.Min( (long)SampleTries, Math.Max( 200L, SampleWork / nPer ) );
			for( int nTry = 0; nTry < nMaxTries && nRuns < SampleRuns; nTry++ ) {
				Array.Clear( At, 0, nC );
				int nNext = Lo, nLast = -1;
				// (how far it keeps to the chain it is on: all the ways from run after run to face by face)
				double fStay = (nTry % 5) * 0.24;
				bool bDead = false;
				// (the packets whose next face may go now, in order: looked at anew all where a vertex came in, else only the one gone on with)
				int nAllowed = 0;
				bool bAll = true;
				Func<int, bool> May = c => {
					if( At[c] >= aChains[c].Length ) return false;
					int[] f = F0[aChains[c][At[c]]];
					int nNew = 0, nLow = int.MaxValue, nHigh = -1;
					for( int k = 0; k < 3; k++ ) if( f[k] >= nNext ) { nNew++; if( f[k] < nLow ) nLow = f[k]; if( f[k] > nHigh ) nHigh = f[k]; }
					return nNew == 0 || (nLow == nNext && nHigh == nNext + nNew - 1);
				};
				for( int n = 0; n < N && !bDead; n++ ) {
					if( bAll ) { nAllowed = 0; for( int c = 0; c < nC; c++ ) if( May( c ) ) Allowed[nAllowed++] = c; }
					else if( !May( nLast ) ) { int p = Array.IndexOf( Allowed, nLast, 0, nAllowed ); nAllowed--; for( ; p < nAllowed; p++ ) Allowed[p] = Allowed[p + 1]; }
					if( nAllowed == 0 ) { bDead = true; break; }
					bool bLastOK = nLast >= 0 && Array.IndexOf( Allowed, nLast, 0, nAllowed ) >= 0;
					int nPick = bLastOK && Rng.NextDouble() < fStay ? nLast : Allowed[Rng.Next( nAllowed )];
					int id = aChains[nPick][At[nPick]++];
					O[n] = id;
					nLast = nPick;
					int nWas = nNext;
					for( int k = 0; k < 3; k++ ) if( F0[id][k] >= nNext ) nNext = F0[id][k] + 1;
					bAll = nNext != nWas;
				}
				if( bDead ) continue;
				int[] R2 = RotFix.Select( r => Math.Max( r, 0 ) ).ToArray();
				if( !_Valid( O, R2 ) ) continue;
				if( _NotSum( O, R2 ) ) continue;
				List<int[]> Out = _Out( O, R2 );
				if( !QuickSum( Out ) ) continue;
				nRuns++;
				if( !_Eval( O, R2, false ).Solved ) continue;
				if( Good != null && !Good( Out ) ) continue;
				OrdOut = (int[])O.Clone(); RotOut = R2;
				return true;
			}
			return false;
		}
	}
}
