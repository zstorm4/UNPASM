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
			ListPred = m_PredBase; m_aHid = m_HidBase; m_nHidKey = 0; m_nHidDeep = 0;
		}
		bool _ConsOwn( SExp x, int[] Ord, bool[] InTemp, bool bApply ) {
			int[][] Pred = ListPred;
			List<int[]>[] Hid = m_aHid;
			ulong nKey = m_nHidKey;
			int nDeep = m_nHidDeep;
			m_bInCons = true;
			m_bOther = false;
			bool bOK = _Cons( x, Ord, InTemp, bApply );
			m_bInCons = false;
			if( !bOK || !bApply ) { ListPred = Pred; m_aHid = Hid; m_nHidKey = nKey; m_nHidDeep = nDeep; }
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
				if( m_HidKept.Count > HidOwnMax ) m_HidKept.Clear();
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

		// (a wrong round: its reset faces, those in the way first; the faces that would do, the best first)
		class AWrong {
			public int Round;
			public int[] Smp, Good, Starts;
			public bool Any;			// (one of its reset faces would do)
		}
		class ARes {
			public double E;
			public int Rounds, Bad;
			public List<AWrong> Wrong = new List<AWrong>();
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

		// An order's rounds gone through to the end, the wrong ones put right by hand and counted.  bRecord: what each wrong round
		// had and wanted, for the moves...
		ARes _Forced( int[] Ord, int[] Rot, bool bRecord, double fStop ) {
			ARes R = new ARes();
			_HidBase();
			Sim.Init( _FV( Ord, Rot ), N, MaxVS, Ord );
			bool[] InTemp = new bool[N + TStrips.Count];
			int nLeft = N;
			while( nLeft > 0 ) {
				int[] Starts = bRecord ? Sim.PeekStarts() : null;
				if( !Sim.SampleRound() ) break;
				float fBest = 0, fGood = 0;
				int nWin = -1, nGood = -1, nOff = 0;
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
					} else R.E += 2;
					AWrong W = null;
					if( bRecord ) {
						W = new AWrong { Round = R.Rounds, Starts = Starts, Any = nGood >= 0 };
						W.Smp = Smp.Select( ( p, i ) => new { p, i } ).OrderBy( q => { int nB; float f = Sim.BestExperiment( q.p, out nB ).Val; return q.i == nGood ? 1 : (f > fGood || (f == fGood && q.i < nGood)) ? 0 : 2; } ).ThenBy( q => q.i ).Select( q => Ord[q.p] ).ToArray();
						R.Wrong.Add( W );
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
		string _Anneal( ref int[] OrdIO, ref int[] RotIO, ref Res CurIO, int nSeed ) {
			Random R = new Random( 7919 * (nSeed + 1) );
			int[] Ord0 = OrdIO, Rot0 = RotIO;
			int nRunsAll = 0, nMoves = 0;
			string sNote = "";
			int[] FreeTurn = Enumerable.Range( 0, N ).Where( id => RotFix[id] < 0 ).ToArray();
			int[] OrdU = new int[N], RotU = new int[N];
			bool bUses = AnnealFirstUse && FirstUseStart != null && _FromFaces( FirstUseStart(), OrdU, RotU );
			for( int nStart = 0; nStart < AnnealStarts; nStart++ ) {
				bool bU = bUses && (nStart & 1) == 0;
				if( bU ) sNote += " (from the first uses)";
				int[] Ord = (int[])(bU ? OrdU : Ord0).Clone(), Rot = (int[])(bU ? RotU : Rot0).Clone();
				ARes Cur = _Forced( Ord, Rot, true, 1e9 );
				double fFirst = Cur.E, fLeast = Cur.E;
				int[] BOrd = Ord, BRot = Rot;
				if( Cur.E == 0 ) {
					Res Rs = _Eval( Ord, Rot, true );
					if( !Rs.Solved && Rs.Bad > Rs.Rounds ) { int[] RotT = Rot; if( _TurnFirst( Ord, ref RotT, ref Rs ) ) Rot = RotT; }
					if( Rs.Solved ) { OrdIO = Ord; RotIO = Rot; CurIO = Rs; return sNote + " [annealed: right as it starts]"; }
				}
				int nTry = 0;
				bool bIntro = true;
				for( int nRun = 0; nRun < AnnealRuns && nTry < AnnealRuns * 4; nTry++ ) {
					double fT = AnnealHot * Math.Pow( AnnealCold / AnnealHot, (double)nRun / AnnealRuns );
					if( bIntro ) { _Intro( Ord ); bIntro = false; }
					int[] New = null, NewRot = new int[N];
					double q = R.NextDouble();
					int a, b;
					if( q < 0.5 && Cur.Wrong.Count > 0 ) {
						// (aimed at a wrong round: a face that would do to where one of its reset faces is met, or a face in the way
						// out of there)
						AWrong W = Cur.Wrong[R.Next( Cur.Wrong.Count )];
						if( W.Good != null && W.Good.Length > 0 && R.NextDouble() < 0.7 ) {
							int nG = (int)(W.Good.Length * Math.Pow( R.NextDouble(), 2 ));
							a = Array.IndexOf( Ord, W.Good[nG] );
							int k = R.Next( W.Smp.Length );
							int nAt = Array.IndexOf( Ord, W.Smp[k] ), nS = W.Starts[R.Next( W.Starts.Length )];
							b = R.Next( 3 ) == 0 ? nS : nAt;
							if( R.Next( 4 ) == 0 ) b += R.Next( -2, 3 );
						} else {
							a = Array.IndexOf( Ord, W.Smp[(int)(W.Smp.Length * Math.Pow( R.NextDouble(), 2 ))] );
							b = R.Next( 2 ) == 0 ? R.Next( N ) : a + R.Next( -12, 13 );
						}
					} else {
						a = R.Next( N );
						b = R.Next( 3 ) == 0 ? R.Next( N ) : a + R.Next( -15, 16 );
					}
					b = Math.Max( 0, Math.Min( N - 1, b ) );
					double fKind = R.NextDouble();
					if( fKind < 0.08 && FreeTurn.Length > 0 ) {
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
						int n = Math.Min( N - a, 2 + (int)(20 * Math.Pow( R.NextDouble(), 2 )) );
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
					double fMax = Cur.E - fT * Math.Log( 1.0 - R.NextDouble() );
					ARes Rn = _Forced( New, NewRot, false, fMax );
					nRun++; nRunsAll++;
					if( Rn.E > fMax ) continue;
					nMoves++;
					Ord = New; Rot = NewRot;
					Cur = Rn.E == 0 ? Rn : _Forced( Ord, Rot, true, 1e9 );
					bIntro = true;
					if( Cur.E < fLeast ) { fLeast = Cur.E; BOrd = Ord; BRot = Rot; }
					if( Rn.E == 0 ) {
						Res Rs = _Eval( Ord, Rot, true );
						if( !Rs.Solved && Rs.Bad > Rs.Rounds ) { int[] RotT = Rot; if( _TurnFirst( Ord, ref RotT, ref Rs ) ) Rot = RotT; }
						if( Rs.Better( CurIO ) ) { OrdIO = Ord; RotIO = Rot; CurIO = Rs; }
#if LMTOOLS
						if( Diag && Rs.Solved ) Console.WriteLine( "    annealed order: {0}", string.Join( " ", Ord.Select( id => id + ":" + Rot[id] ) ) );
#endif
						if( Rs.Solved ) return sNote + string.Format( " [annealed, {0} runs, start {1}: ok]", nRunsAll, nStart );
						// (every round right, the strips in another order: the commits that order needs asked for from here on)
						if( Rs.Bad > Rs.Rounds && StripPred == null && _StripOrder( Ord, Rot ) ) { sNote += " (strips' order asked)"; Cur = _Forced( Ord, Rot, true, 1e9 ); fLeast = Cur.E; BOrd = Ord; BRot = Rot; }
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
				Res Rb = _Eval( BOrd, BRot, true );
				if( Rb.Better( CurIO ) ) { OrdIO = BOrd; RotIO = BRot; CurIO = Rb; }
#if LMTOOLS
				m_bADump = Diag;
#endif
				ARes Ab = _Forced( BOrd, BRot, true, 1e9 );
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
