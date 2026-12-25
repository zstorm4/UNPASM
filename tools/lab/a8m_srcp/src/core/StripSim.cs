// StripSim.cs - NvStrip.cs's stripifier once more, on arrays and taken a round at a time, for StripOrder's search of
// the order pasm's NvTriStrip was given: the same strips and list from the same input (checked against NvStrip by
// lmtools stripsimcheck), but each round of FindAllStrips can be looked at before it is committed: which faces its
// reset points fell on, what each experiment was worth, and what any other face would have given there...
//
// Modification History:
// 12/18/26 Claude      Created.
// 12/22/26 Claude      Experiments kept (Memo): the searches run the same faces in orders a move apart.  What a face's experiments
//                      give depends on the faces not yet in strips that hang together with it (over a shared vertex), and on
//                      the order only through the edges' order around the vertices FindTraversal looks at (and which two
//                      faces an edge of three has).  So they are kept by that set of faces, with those vertices' edge orders, and
//                      taken again where they are the same.  The same output and the same work counted.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	class IntBuf {
		public int[] A;
		public int Count;
		public IntBuf( int n = 64 ) { A = new int[n]; }
		public int this[int i] { get { return A[i]; } }
		public void Add( int v ) { if( Count == A.Length ) Array.Resize( ref A, Count * 2 ); A[Count++] = v; }
		public void Add4( int a, int b, int c, int d ) {
			if( Count + 4 > A.Length ) Array.Resize( ref A, A.Length * 2 + 4 );
			A[Count] = a; A[Count + 1] = b; A[Count + 2] = c; A[Count + 3] = d;
			Count += 4;
		}
	}

	// One strip: its faces as 4 ints each (the input face's place, or -1 for a degenerate put in, and three corners)...
	class SStrip {
		public int NumDeg;
		public IntBuf F = new IntBuf();
		public int Count { get { return F.Count >> 2; } }
	}

	// A strip's piece as SplitUpStripsAndOptimize cuts it: its faces by id, or -1 and the two corners of a degenerate...
	class SPiece {
		public int[] G;
		public int Count, NumReal;
		public int KindMask = -1;		// (ListRun's: 1 a list face in it, 2 a strip face)
		public int[] Target;			// (StripInvert's: the compiled strip its indices are, by the first face's corners' order; -2 not asked, -1 none)
		public sbyte[] Runs;			// (ListRun's: is it a run of the compiled strips, by the same: 1 yes, -1 no)
		public bool Sens;				// (its indices depend on the turns of more than its first face)
	}

	// One experiment, by the faces' ids (whatever order they are in)...
	class SExp {
		public float Val;				// (faces a strip)
		public ushort[] F;				// (its strips' faces in turn; 0xffff: a degenerate, its corners in Deg)
		public int[] Deg, End;			// (End: each strip's end in F)
		public SPiece[] P;
		public SComp[] After;			// (what committing it leaves of the faces it was run among)
		// (StripInvert._Cons's last answer: the run it was given in, the ties it went by; 1 it would do, 2 it would not while Q0 is not committed, nor Q1 and
		// Q2 (-1: nothing to wait for).  Fake: has it a swap's hidden face: 1 no, 2 yes)
		public int AskRun, Q0, Q1, Q2;
		public int[][] AskPred;
		public sbyte Ask, Fake;
	}
	// The six experiments of a face among the faces of its set...
	class SFace {
		public float[] Val = new float[6];		// (by _Slot)
		public int Work;
		public ushort[] Vis;			// (the vertices FindTraversal looked at in any of them, and their edges' order then)
		public ulong Sig;
		public int OkAt;				// (the Init the edge orders were last looked at in, and the same)
		public int Slot;				// (the one Best is)
		public SExp Best;
		public SFace Next;				// (with other edge orders)
	}
	// Faces not in strips that hang together over shared vertices...
	class SComp {
		public ushort[] Id;
		public SFace[] E;
	}

	class StripSim {
		public const int CacheSize = 18, MinStrip = 12, Samples = 10;		// (pasm: cache 24 - 6, strips of 12 and more)
		public static bool Memo = true;			// (--nostripmemo: every experiment run)
		public static int MemoMax = 80000000;		// (bytes kept / 4: some 300 MB; then all let go)
		public static bool MemoIds = true;		// (--nomemoids: what an Init without ids kept, by the faces' places, taken for the ids of the next one)
		public int N;
		public int[] FV;				// (3 a face, as they go in)
		int[] _EV0, _EV1, _EF0, _EF1, _EN0, _EN1, _Head, _FE, _NF;
		int _nEdges;
		public int[] StripId;
		int[] _TestStripId, _Mark, _Stamp;		// (_Mark: the last experiment that took the face; past every one once committed)
		int _nStamp, _nNextStrip, _nNextExp;
		float _fMeshJump;
		bool _bFirstTime;
		public bool Done;
		public List<SExp> All = new List<SExp>();
		// (the ids: a face's id is its three corners' whatever place it is in; the caller's word that they stay the same until ClearMemo)
		int[] _Id, _Pos, _IdentId;
		ulong[] _Sig;
		int[] _SigAt;
		int _nInit;
		public int Inits { get { return _nInit; } }
		ulong _nNM;
		// (by id: the set a face is in, null once in a strip, and its place there; the sets before any strip, and every set met, by its faces)
		SComp[] _Comp, _Comp0;
		int[] _At, _At0;
		int[] _VertAt, _VertF;			// (each vertex's faces' ids: _VertF from _VertAt[v] to _VertAt[v + 1])
		Dictionary<ulong, SComp> _Sets = new Dictionary<ulong, SComp>();
		long _nKept;
		bool _bKept, _bKeptPlaces;		// (_bKeptPlaces: kept with the places for ids, good for no other Init)
		public long Hits, Misses;
		// (the last round: the faces its reset points gave, in order, -1 for one that gave a face again; each experiment's
		// worth, six a reset point in the same order (KeepAll); the one committed, by its place among them)
		public List<int> RoundFaces = new List<int>();
		public SExp RoundWon;
		public List<SExp> RoundOf = new List<SExp>();		// (each reset face's best experiment, in their order)
		public bool KeepAll;			// (for the lab: every experiment of the round in RoundExps)
		public List<SExp> RoundExps = new List<SExp>();
		public List<float> RoundValues = new List<float>();
		public int RoundBest;
		// (the output)
		public List<int[]> OutStrips = new List<int[]>();
		public List<int> OutList = new List<int>();		// (faces' places in the input)

		public void ClearMemo() { _Sets.Clear(); _nKept = 0; _bKept = false; }

		static ulong _Mix( ulong x ) {
			x ^= x >> 30; x *= 0xbf58476d1ce4e5b9UL; x ^= x >> 27; x *= 0x94d049bb133111ebUL;
			return x ^ (x >> 31);
		}

		// anId: each place's face's id (0..nFaces - 1, each once), or null: nothing kept...
		public bool Init( int[] anFV, int nFaces, int nMaxV, int[] anId = null ) {
			N = nFaces;
			FV = anFV;
			if( _FE == null || _FE.Length < N * 3 ) {
				_FE = new int[N * 3]; _NF = new int[N * 3];
				StripId = new int[N]; _TestStripId = new int[N]; _Mark = new int[N]; _Pos = new int[N];
				_EV0 = new int[N * 3]; _EV1 = new int[N * 3]; _EF0 = new int[N * 3]; _EF1 = new int[N * 3]; _EN0 = new int[N * 3]; _EN1 = new int[N * 3];
				_IdentId = Enumerable.Range( 0, N ).ToArray();
				_BeC = new SComp[N]; _BeX = new SExp[N]; _BeN = new int[N]; _BeAt = new int[N]; _BeWork = new long[N]; _Nx = new int[N + 1];
			}
			if( _Head == null || _Head.Length < nMaxV + 1 ) { _Head = new int[nMaxV + 1]; _Stamp = new int[nMaxV + 1]; _nStamp = 0; _Sig = new ulong[nMaxV + 1]; _SigAt = new int[nMaxV + 1]; _nInit = 0; _VisAt = new int[nMaxV + 1]; _nVis = 0; ClearMemo(); }
			if( N >= 0xffff || nMaxV > 0xffff ) throw new ArgumentException( "a list of " + N + " faces, vertices to " + nMaxV );
			if( anId == null || !Memo || (MemoIds && _bKeptPlaces) || _nKept > MemoMax || (_bKept && _Comp0.Length != N) ) ClearMemo();
			_Id = anId ?? _IdentId;
			_bKeptPlaces = anId == null;
			_nInit++;
			_nNM = 0;
			int[] FE = _FE, EF0 = _EF0, EF1 = _EF1, Head = _Head;
			if( _nInit == 1 ) Array.Clear( _BeAt, 0, _BeAt.Length );		// (counted anew)
			for( int i = 0; i <= N; i++ ) _Nx[i] = i;
			int n3 = N * 3;
			for( int i = 0; i < n3; i++ ) Head[anFV[i]] = -1;
			_nEdges = 0;
			for( int i = 0; i < N; i++ ) {
				int v0 = anFV[i * 3], v1 = anFV[i * 3 + 1], v2 = anFV[i * 3 + 2];
				if( v0 == v1 || v1 == v2 || v0 == v2 ) return false;		// (NvTriStrip drops a degenerate going in: not handled here)
				StripId[i] = -1; _TestStripId[i] = -1; _Mark[i] = -1;
				_Pos[_Id[i]] = i;
				int a = v0;
				for( int k = 0; k < 3; k++ ) {
					int b = k == 0 ? v1 : k == 1 ? v2 : v0;
					int e = _FindEdge( a, b );
					if( e < 0 ) {
						e = _nEdges++;
						_EV0[e] = a; _EV1[e] = b;
						_EN0[e] = Head[a]; _EN1[e] = Head[b];
						Head[a] = e; Head[b] = e;
						EF0[e] = i; EF1[e] = -1;
					} else if( EF1[e] < 0 ) {
						EF1[e] = i;
					} else {
						// (a third face: which two the edge has is the order's doing)
						_nNM += _Mix( ((ulong)(uint)_Id[EF0[e]] << 40) ^ ((ulong)(uint)_Id[EF1[e]] << 20) ^ (ulong)(uint)Math.Min( a, b ) ^ ((ulong)(uint)Math.Max( a, b ) << 44) );
					}
					FE[i * 3 + k] = e;
					a = b;
				}
			}
			for( int i = 0; i < N; i++ ) for( int k = i * 3; k < i * 3 + 3; k++ ) { int e = FE[k]; _NF[k] = EF0[e] == i ? EF1[e] : EF0[e]; }
			if( !_bKept ) _FirstSets( nMaxV );
			Array.Copy( _Comp0, _Comp, N );
			Array.Copy( _At0, _At, N );
			_nNextStrip = 0; _nNextExp = 0;
			Work += N;
			_fMeshJump = 0.0f;
			_bFirstTime = true;
			Done = false;
			All.Clear();
			return true;
		}

		// (the list's faces by vertex, and in the sets that hang together)
		void _FirstSets( int nMaxV ) {
			_VertAt = new int[nMaxV + 2];
			for( int i = 0; i < N * 3; i++ ) _VertAt[FV[i] + 1]++;
			for( int v = 0; v <= nMaxV; v++ ) _VertAt[v + 1] += _VertAt[v];
			_VertF = new int[N * 3];
			int[] an = (int[])_VertAt.Clone();
			for( int id = 0; id < N; id++ ) for( int k = 0; k < 3; k++ ) _VertF[an[FV[_Pos[id] * 3 + k]]++] = id;
			_Comp = new SComp[N]; _Comp0 = new SComp[N]; _At = new int[N]; _At0 = new int[N];
			_Flag = new int[N]; _Work = new int[N];
			ushort[] All = new ushort[N];
			for( int i = 0; i < N; i++ ) All[i] = (ushort)i;
			foreach( SComp c in _SetsOf( All ) ) for( int i = 0; i < c.Id.Length; i++ ) { _Comp0[c.Id[i]] = c; _At0[c.Id[i]] = i; }
			_bKept = true;
		}
		int[] _Flag, _Work;
		int _nFlag;
		// (faces parted into sets that hang together, each the same one as before where it was met before)
		SComp[] _SetsOf( ushort[] Ids ) {
			int nIn = ++_nFlag;
			foreach( ushort id in Ids ) _Flag[id] = nIn;
			List<SComp> L = new List<SComp>();
			foreach( ushort id0 in Ids ) {
				if( _Flag[id0] != nIn ) continue;
				int n = 0;
				_Work[n++] = id0; _Flag[id0] = 0;
				for( int i = 0; i < n; i++ ) {
					int p = _Pos[_Work[i]] * 3;
					for( int k = 0; k < 3; k++ ) {
						int v = FV[p + k];
						for( int j = _VertAt[v]; j < _VertAt[v + 1]; j++ ) { int id = _VertF[j]; if( _Flag[id] == nIn ) { _Flag[id] = 0; _Work[n++] = id; } }
					}
				}
				ulong h = (ulong)n;
				for( int i = 0; i < n; i++ ) h += _Mix( (ulong)(_Work[i] + 1) * 0x9E3779B97F4A7C15UL );
				SComp c;
				if( !_Sets.TryGetValue( h, out c ) ) {
					c = new SComp { Id = new ushort[n], E = new SFace[n] };
					for( int i = 0; i < n; i++ ) c.Id[i] = (ushort)_Work[i];
					_Sets[h] = c;
					_nKept += 30 + n * 3;
				}
				L.Add( c );
			}
			return L.ToArray();
		}

		int _FindEdge( int v0, int v1 ) {
			int e = _Head[v0];
			while( e >= 0 ) {
				if( _EV0[e] == v0 ) {
					if( _EV1[e] == v1 ) return e;
					e = _EN0[e];
				} else {
					if( _EV0[e] == v1 ) return e;
					e = _EN1[e];
				}
			}
			return -1;
		}
		// (the edges around a vertex in the order FindTraversal looks at them, by their faces' ids)
		ulong _SigOf( int v ) {
			if( _SigAt[v] == _nInit ) return _Sig[v];
			ulong h = 0xcbf29ce484222325UL;
			int e = _Head[v];
			while( e >= 0 ) {
				bool b = _EV0[e] == v;
				int f1 = _EF1[e];
				h = (h ^ ((ulong)(uint)_Id[_EF0[e]] << 32) ^ ((ulong)(uint)((f1 < 0 ? -1 : _Id[f1]) + 1) << 8) ^ (b ? 1UL : 0UL)) * 0x9E3779B97F4A7C15UL;
				h ^= h >> 29;
				h += (ulong)(uint)(b ? _EV1[e] : _EV0[e]);
				e = b ? _EN0[e] : _EN1[e];
			}
			_SigAt[v] = _nInit;
			return _Sig[v] = _Mix( h );
		}

		// (FindOtherFace: a and b are always two corners of f)
		int _Other( int f, int a, int b ) {
			int n = f * 3;
			int v0 = FV[n], v1 = FV[n + 1], v2 = FV[n + 2];
			if( (v0 == a && v1 == b) || (v0 == b && v1 == a) ) return _NF[n];
			if( (v1 == a && v2 == b) || (v1 == b && v2 == a) ) return _NF[n + 1];
			if( (v2 == a && v0 == b) || (v2 == b && v0 == a) ) return _NF[n + 2];
			int e = _FindEdge( a, b );
			if( e < 0 ) return -1;
			return _EF0[e] == f ? _EF1[e] : _EF0[e];
		}
		int _NextIndex( int a, int b, int f ) {
			int n = f * 3;
			int v = FV[n];
			if( v != a && v != b ) return v;
			v = FV[n + 1];
			if( v != a && v != b ) return v;
			v = FV[n + 2];
			if( v != a && v != b ) return v;
			return -1;
		}
		public long Work, Scan;		// (faces put into strips and faces set up; faces looked at by StripInvert's checks: its clock, which a busy machine does not change)

		// (the experiment being run: its strips' faces' ids or ~i for degenerate i, its strips' ends, the vertices looked at)
		int[] _xF = new int[256], _xDeg = new int[64], _xEnd = new int[64], _xVis = new int[64], _Bw = new int[256];
		int _nxF, _nxDeg, _nxEnd, _nxVis, _nReal;
		void _Build( int nStart, int v0, int v1, int nStrip, int nExp ) {
			int[] FV = this.FV, Mark = _Mark, Test = _TestStripId, Stamp = _Stamp, Id = _Id;
			int nStamp = ++_nStamp;
			if( _xF.Length < _nxF + N * 2 + 8 ) Array.Resize( ref _xF, _nxF + N * 4 + 8 );
			if( _Bw.Length < N * 2 + 8 ) _Bw = new int[N * 2 + 8];
			if( _xDeg.Length < _nxDeg + N * 4 + 8 ) Array.Resize( ref _xDeg, _nxDeg + N * 8 + 8 );
			int nReal = 1;
			int n = nStart * 3;
			// (the forward faces go after the backward ones: kept past them, then moved)
			int nBase = _nxF, nF = nBase, nBw = 0;
			int[] xF = _xF, Bw = _Bw;
			xF[nF++] = Id[nStart];
			Stamp[FV[n]] = nStamp; Stamp[FV[n + 1]] = nStamp; Stamp[FV[n + 2]] = nStamp;
			Mark[nStart] = nExp; Test[nStart] = nStrip;
			int v2 = _NextIndex( v0, v1, nStart );
			int sa = v1, sb = v2;		// (the last two of the indices so far)
			int nv0 = v1, nv1 = v2;
			int next = _Other( nStart, nv0, nv1 );
			while( next >= 0 && Mark[next] < nExp ) {
				int testnv0 = nv1;
				int testnv1 = _NextIndex( sa, sb, next );
				int nn = _Other( next, testnv0, testnv1 );
				if( nn < 0 || Mark[nn] >= nExp ) {
					int tn = _Other( next, nv0, testnv1 );
					if( tn >= 0 && Mark[tn] < nExp ) {
						xF[nF++] = ~(_nxDeg >> 1); _xDeg[_nxDeg++] = nv0; _xDeg[_nxDeg++] = nv1;
						sa = sb; sb = nv0;
						testnv0 = nv0;
					}
				}
				nReal++;
				n = next * 3;
				xF[nF++] = Id[next];
				Stamp[FV[n]] = nStamp; Stamp[FV[n + 1]] = nStamp; Stamp[FV[n + 2]] = nStamp;
				Mark[next] = nExp; Test[next] = nStrip;
				sa = sb; sb = testnv1;
				nv0 = testnv0;
				nv1 = testnv1;
				next = _Other( next, nv0, nv1 );
			}
			sa = v1; sb = v0;
			nv0 = v1; nv1 = v0;
			next = _Other( nStart, nv0, nv1 );
			while( next >= 0 && Mark[next] < nExp ) {
				n = next * 3;
				if( Stamp[FV[n]] == nStamp && Stamp[FV[n + 1]] == nStamp && Stamp[FV[n + 2]] == nStamp ) break;		// (Unique)
				int testnv0 = nv1;
				int testnv1 = _NextIndex( sa, sb, next );
				int nn = _Other( next, testnv0, testnv1 );
				if( nn < 0 || Mark[nn] >= nExp ) {
					int tn = _Other( next, nv0, testnv1 );
					if( tn >= 0 && Mark[tn] < nExp ) {
						Bw[nBw++] = ~(_nxDeg >> 1); _xDeg[_nxDeg++] = nv0; _xDeg[_nxDeg++] = nv1;
						sa = sb; sb = nv0;
						testnv0 = nv0;
					}
				}
				nReal++;
				Bw[nBw++] = Id[next];
				Stamp[FV[n]] = nStamp; Stamp[FV[n + 1]] = nStamp; Stamp[FV[n + 2]] = nStamp;
				Mark[next] = nExp; Test[next] = nStrip;
				sa = sb; sb = testnv1;
				nv0 = testnv0;
				nv1 = testnv1;
				next = _Other( next, nv0, nv1 );
			}
			if( nBw > 0 ) {
				Array.Copy( xF, nBase, xF, nBase + nBw, nF - nBase );
				for( int i = 0; i < nBw; i++ ) xF[nBase + i] = Bw[nBw - 1 - i];
			}
			_nxF = nF + nBw;
			_nReal += nReal;
			if( _nxEnd == _xEnd.Length ) Array.Resize( ref _xEnd, _nxEnd * 2 );
			_xEnd[_nxEnd++] = _nxF;
		}

		bool _SharesEdge( int f, int nStrip ) {
			for( int k = 0; k < 3; k++ ) {
				int e = _FE[f * 3 + k];
				if( _TestStripId[_EF0[e]] == nStrip || (_EF1[e] >= 0 && _TestStripId[_EF1[e]] == nStrip) ) return true;
			}
			return false;
		}

		int _FindStartPoint() {
			int bestCtr = -1, bestIndex = -1;
			for( int i = 0; i < N; i++ ) {
				int ctr = 0;
				for( int k = 0; k < 3; k++ ) if( _NF[i * 3 + k] < 0 ) ctr++;
				if( ctr > bestCtr ) { bestCtr = ctr; bestIndex = i; }
			}
			return bestCtr == 0 ? -1 : bestIndex;
		}

		// (where the next reset point starts looking: for the search, without taking it)
		public int PeekStart() {
			if( _bFirstTime ) { int n = _FindStartPoint(); if( n != -1 ) return n; }
			return NvStrip.JumpTo( N, _fMeshJump );
		}
		// (the places the coming round's reset points start looking from, were none of them to run out)
		public int[] PeekStarts() {
			int[] an = new int[Samples];
			float f = _fMeshJump;
			for( int i = 0; i < Samples; i++ ) {
				an[i] = (i == 0 && _bFirstTime) ? PeekStart() : NvStrip.JumpTo( N, f );
				f += 0.1f;
				if( f > 1.0f ) f = 0.05f;
			}
			return an;
		}

		// (the first face from there on that is in no strip yet, or N: _Nx leads past those that are)
		int[] _Nx;
		int _NextLeft( int i ) {
			int[] Nx = _Nx;
			while( Nx[i] != i ) i = Nx[i] = Nx[Nx[i]];
			return i;
		}
		int _ResetPoint() {
			int result = -1, startPoint;
			if( _bFirstTime ) {
				startPoint = _FindStartPoint();
				_bFirstTime = false;
			} else {
				startPoint = NvStrip.JumpTo( N, _fMeshJump );
			}
			if( startPoint == -1 ) startPoint = NvStrip.JumpTo( N, _fMeshJump );
			_nLastStart = startPoint;
			int i = _NextLeft( startPoint );
			if( i == N ) i = _NextLeft( 0 );
			if( i < N ) result = i;
			_fMeshJump += 0.1f;
			if( _fMeshJump > 1.0f ) _fMeshJump = 0.05f;
			return result;
		}

		// One experiment, run into the _x arrays: a strip from nFace over its edge k (0: corners 0-1, 1: 1-2, 2: 2-0) towards the edge's
		// second vertex or its first, and the strips FindTraversal goes on to from it...
		float _Run( int nFace, int k, bool bToV1 ) {
			int e = _FE[nFace * 3 + k];
			int va = bToV1 ? _EV0[e] : _EV1[e], vb = bToV1 ? _EV1[e] : _EV0[e];
			int nExp = ++_nNextExp;
			_nxF = _nxDeg = _nxEnd = _nReal = 0;
			int nStrip = ++_nNextStrip;
			_Build( nFace, va, vb, nStrip, nExp );
			while( true ) {
				// (FindTraversal: from the strip's start edge's far vertex, the first edge with a face of the strip on one side only)
				if( _VisAt[vb] != _nVis ) { _VisAt[vb] = _nVis; if( _nxVis == _xVis.Length ) Array.Resize( ref _xVis, _nxVis * 2 ); _xVis[_nxVis++] = vb; }
				int untouched = -1;
				e = _Head[vb];
				while( e >= 0 ) {
					int f0 = _EF0[e], f1 = _EF1[e];
					if( f1 >= 0 ) {
						if( _TestStripId[f0] != nStrip && _Mark[f1] < nExp ) { untouched = f1; break; }
						if( _TestStripId[f1] != nStrip && _Mark[f0] < nExp ) { untouched = f0; break; }
					}
					e = _EV0[e] == vb ? _EN0[e] : _EN1[e];
				}
				if( untouched < 0 ) break;
				bool bV0 = _EV0[e] == vb;
				bool bOn = _SharesEdge( untouched, nStrip ) ? bV0 : !bV0;
				va = bOn ? _EV0[e] : _EV1[e]; vb = bOn ? _EV1[e] : _EV0[e];
				nStrip = ++_nNextStrip;
				_Build( untouched, va, vb, nStrip, nExp );
			}
			return (float)_nReal / (float)_nxEnd;
		}
		int[] _VisAt;
		int _nVis;
		SExp _Take( float fVal ) {
			SExp x = new SExp { Val = fVal, End = new int[_nxEnd], Deg = new int[_nxDeg], F = new ushort[_nxF] };
			Array.Copy( _xEnd, x.End, _nxEnd );
			// (the degenerates' corners in the order they stand in F)
			for( int i = 0, d = 0; i < _nxF; i++ ) {
				int f = _xF[i];
				if( f >= 0 ) x.F[i] = (ushort)f;
				else { x.F[i] = 0xffff; f = ~f * 2; x.Deg[d++] = _xDeg[f]; x.Deg[d++] = _xDeg[f + 1]; }
			}
			_nKept += 40 + _nxF / 2 + _nxEnd + _nxDeg;
			return x;
		}
		// (experiment j of a face at a place, 0..5: the edge by its place in the face, then the way over it: as a number that does not
		// change with the face's turn or the edge's first face)
		int _Slot( int nFace, int j ) {
			int n = nFace * 3, k = j >> 1;
			int a = FV[n + k], b = FV[n + (k == 2 ? 0 : k + 1)], c = FV[n + (k == 0 ? 2 : k - 1)];
			int e = _FE[n + k];
			bool bUp = (_EV0[e] < _EV1[e]) == ((j & 1) == 0);
			return ((c > a ? 2 : 0) + (c > b ? 2 : 0)) | (bUp ? 1 : 0);
		}

		// The six experiments of a face (as a reset point would try them): the one worth most (the first of equals: nBest)...
		// (kept by the face's place while the run has the same faces about it: _BeAt the Init, _BeC the faces it hangs together with)
		SComp[] _BeC;
		SExp[] _BeX;
		int[] _BeN, _BeAt;
		long[] _BeWork;
		public SExp BestExperiment( int nFace, out int nBest ) {
			SComp C = _Comp[_Id[nFace]];
			if( _BeAt[nFace] == _nInit && _BeC[nFace] == C ) { Hits++; Work += _BeWork[nFace]; nBest = _BeN[nFace]; return _BeX[nFace]; }
			long nWork = Work;
			SExp x = _BestOf( nFace, out nBest );
			_BeAt[nFace] = _nInit; _BeC[nFace] = C; _BeX[nFace] = x; _BeN[nFace] = nBest; _BeWork[nFace] = Work - nWork;
			return x;
		}
		SExp _BestOf( int nFace, out int nBest ) {
			int nId = _Id[nFace];
			SComp C = _Comp[nId];
			int nAt = _At[nId];
			SFace x = C.E[nAt];
			for( ; x != null; x = x.Next ) {
				if( x.OkAt == _nInit ) break;
				ulong h = _nNM;
				ushort[] V = x.Vis;
				for( int i = 0; i < V.Length; i++ ) h = (h ^ _SigOf( V[i] )) * 0x9E3779B97F4A7C15UL;
				if( h == x.Sig ) { x.OkAt = _nInit; break; }
			}
			double fBest = 0;
			nBest = 0;
			if( x != null ) {
				Hits++;
				Work += x.Work;
				for( int j = 0; j < 6; j++ ) { float f = x.Val[_Slot( nFace, j )]; if( f > fBest ) { fBest = f; nBest = j; } }
				int nSlot = _Slot( nFace, nBest );
				if( x.Slot != nSlot ) {
					// (worth as much, but kept without its strips)
					_nVis++; _nxVis = 0;
					x.Best = _Take( _Run( nFace, nBest >> 1, (nBest & 1) == 0 ) );
					x.Slot = nSlot;
				}
				return x.Best;
			}
			Misses++;
			x = new SFace { OkAt = _nInit };
			_nVis++;
			_nxVis = 0;
			for( int j = 0; j < 6; j++ ) {
				float f = _Run( nFace, j >> 1, (j & 1) == 0 );
				int nSlot = _Slot( nFace, j );
				x.Val[nSlot] = f;
				x.Work += _nReal;
				if( f > fBest ) { fBest = f; nBest = j; x.Best = _Take( f ); x.Slot = nSlot; }
			}
			Work += x.Work;
			x.Vis = new ushort[_nxVis];
			x.Sig = _nNM;
			for( int i = 0; i < _nxVis; i++ ) { x.Vis[i] = (ushort)_xVis[i]; x.Sig = (x.Sig ^ _SigOf( _xVis[i] )) * 0x9E3779B97F4A7C15UL; }
			x.Next = C.E[nAt];
			C.E[nAt] = x;
			_nKept += 40 + _nxVis / 2;
			return x.Best;
		}

		// One round of FindAllStrips: ten reset points, six experiments each, the best committed.  False when it was the
		// last (a reset point found no face left)...
		public bool Round() {
			RoundFaces.Clear();
			RoundOf.Clear();
			RoundBest = -1;
			RoundWon = null;
			if( KeepAll ) { RoundExps.Clear(); RoundValues.Clear(); }
			if( Done ) return false;
			RoundStartCount = 0;
			for( int i = 0; i < Samples; i++ ) {
				int next = _ResetPoint();
				RoundStarts[RoundStartCount++] = _nLastStart;
				if( next < 0 ) { Done = true; break; }
				if( RoundFaces.Contains( next ) ) { RoundFaces.Add( -1 ); continue; }
				RoundFaces.Add( next );
			}
			double bestValue = 0;
			int nAt = 0, nWonFace = -1;
			foreach( int f in RoundFaces ) {
				if( f < 0 ) continue;
				int j;
				if( KeepAll ) for( j = 0; j < 6; j++ ) { _nVis++; _nxVis = 0; SExp y = _Take( _Run( f, j >> 1, (j & 1) == 0 ) ); RoundExps.Add( y ); RoundValues.Add( y.Val ); }
				SExp x = BestExperiment( f, out j );
				RoundOf.Add( x );
				if( x.Val > bestValue ) { bestValue = x.Val; RoundBest = nAt + j; RoundWon = x; nWonFace = f; }
				nAt += 6;
			}
			m_nWonFace = nWonFace;
			if( RoundWon != null && !Hold ) _Commit( RoundWon, _Comp[_Id[nWonFace]] );
			return !Done;
		}
		// (Hold: Round leaves its winner uncommitted; the caller commits it, or another face's experiment in its place: StripInvert's
		// forced runs, which go on past a wrong round with a right experiment)
		public bool Hold;
		public int[] RoundStarts = new int[Samples];		// (the places the last round's reset points looked from)
		public int RoundStartCount;
		int _nLastStart;
		int m_nWonFace;
		public int RoundWonAt { get { return m_nWonFace; } }
		public void CommitAt( int nFace, SExp x ) { _Commit( x, _Comp[_Id[nFace]] ); }

		// (a round in two halves, for StripInvert's _Anneal: the reset faces, then the face whose best experiment is committed, whatever
		// the others are worth).  False when no face is left...
		public bool SampleRound() {
			RoundFaces.Clear();
			RoundStartCount = 0;
			for( int i = 0; i < Samples; i++ ) {
				int next = _ResetPoint();
				RoundStarts[RoundStartCount++] = _nLastStart;
				if( next < 0 ) { Done = true; break; }
				if( !RoundFaces.Contains( next ) ) RoundFaces.Add( next );
			}
			return RoundFaces.Count > 0;
		}
		public void CommitFace( int nFace ) { int n; SExp x = BestExperiment( nFace, out n ); _Commit( x, _Comp[_Id[nFace]] ); }

		void _Commit( SExp x, SComp C ) {
			All.Add( x );
			foreach( ushort id in x.F ) {
				if( id == 0xffff ) continue;
				int p = _Pos[id];
				_Mark[p] = int.MaxValue; StripId[p] = 0; _Nx[p] = p + 1;
				_Comp[id] = null;
			}
			if( x.After == null ) {
				int n = 0;
				foreach( ushort id in C.Id ) if( _Comp[id] != null ) n++;
				ushort[] Left = new ushort[n];
				n = 0;
				foreach( ushort id in C.Id ) if( _Comp[id] != null ) Left[n++] = id;
				x.After = _SetsOf( Left );
			}
			foreach( SComp c in x.After ) {
				ushort[] Id = c.Id;
				for( int i = 0; i < Id.Length; i++ ) { _Comp[Id[i]] = c; _At[Id[i]] = i; }
			}
		}

		// An experiment's strips as they stand in this order (4 ints a face), for the lab commands...
		public List<SStrip> Strips( SExp x ) {
			List<SStrip> L = new List<SStrip>();
			int i = 0, d = 0;
			foreach( int nEnd in x.End ) {
				SStrip s = new SStrip();
				for( ; i < nEnd; i++ ) {
					if( x.F[i] == 0xffff ) { s.F.Add4( -1, x.Deg[d], x.Deg[d + 1], x.Deg[d] ); d += 2; s.NumDeg++; }
					else { int p = _Pos[x.F[i]]; s.F.Add4( p, FV[p * 3], FV[p * 3 + 1], FV[p * 3 + 2] ); }
				}
				L.Add( s );
			}
			return L;
		}

		// An experiment's pieces: its strips cut as SplitUpStripsAndOptimize cuts them (Split), in order...
		public SPiece[] Pieces( SExp x ) {
			if( x.P != null ) return x.P;
			List<SPiece> L = new List<SPiece>( x.End.Length );
			List<IntBuf> Cut = new List<IntBuf>();
			int i = 0, d = 0;
			foreach( int nEnd in x.End ) {
				int nReal = 0;
				for( int j = i; j < nEnd; j++ ) if( x.F[j] != 0xffff ) nReal++;
				int nAll = nEnd - i;
				if( nReal <= CacheSize ) {
					SPiece p = new SPiece { Count = nAll, NumReal = nReal, G = new int[nReal + (nAll - nReal) * 3] };
					for( int g = 0; i < nEnd; i++ ) {
						if( x.F[i] == 0xffff ) { p.G[g++] = -1; p.G[g++] = x.Deg[d++]; p.G[g++] = x.Deg[d++]; } else p.G[g++] = x.F[i];
					}
					L.Add( p );
				} else {
					IntBuf B = new IntBuf( nAll * 4 );
					for( ; i < nEnd; i++ ) {
						if( x.F[i] == 0xffff ) { B.Add4( -1, x.Deg[d], x.Deg[d + 1], x.Deg[d] ); d += 2; } else B.Add4( x.F[i], 0, 0, 0 );
					}
					Cut.Clear();
					Split( B, Cut );
					foreach( IntBuf c in Cut ) {
						SPiece p = new SPiece { Count = c.Count >> 2 };
						for( int j = 0; j < c.Count; j += 4 ) if( c[j] >= 0 ) p.NumReal++;
						p.G = new int[p.NumReal + (p.Count - p.NumReal) * 3];
						for( int j = 0, g = 0; j < c.Count; j += 4 ) { p.G[g++] = c[j]; if( c[j] < 0 ) { p.G[g++] = c[j + 1]; p.G[g++] = c[j + 2]; } }
						L.Add( p );
					}
				}
			}
			x.P = L.ToArray();
			foreach( SPiece p in x.P ) _nKept += 20 + p.G.Length;
			return x.P;
		}
		// (a piece as it stands in this order: 4 ints a face, the face's place or -1 and three corners)
		public IntBuf Faces( SPiece p ) { IntBuf B = new IntBuf( p.Count * 4 ); Faces( p, B ); return B; }
		public void Faces( SPiece p, IntBuf B ) {
			int[] G = p.G;
			for( int g = 0; g < G.Length; g++ ) {
				int id = G[g];
				if( id < 0 ) { B.Add4( -1, G[g + 1], G[g + 2], G[g + 1] ); g += 2; }
				else { int n = _Pos[id]; B.Add4( n, FV[n * 3], FV[n * 3 + 1], FV[n * 3 + 2] ); }
			}
		}
		// (the order of the corners of a piece's first face, 0..7)
		public int FirstTurn( SPiece p ) {
			int n = _Pos[p.G[0]] * 3;
			return (FV[n] < FV[n + 1] ? 1 : 0) | (FV[n + 1] < FV[n + 2] ? 2 : 0) | (FV[n] < FV[n + 2] ? 4 : 0);
		}

		// SplitUpStripsAndOptimize's first half for one strip: the pieces a strip of more than the cache's faces is cut into...
		public static void Split( IntBuf F, List<IntBuf> Pieces ) {
			int threshold = CacheSize, nCount = F.Count >> 2;
			int actual = 0;
			for( int i = 0; i < F.Count; i += 4 ) if( F[i] >= 0 ) actual++;
			if( actual <= threshold ) { Pieces.Add( F ); return; }
			int numTimes = actual / threshold, numLeftover = actual % threshold;
			int degenerateCount = 0, j;
			for( j = 0; j < numTimes; j++ ) {
				IntBuf cur = new IntBuf( (threshold + 4) * 8 );
				int faceCtr = j * threshold + degenerateCount;
				bool bFirstTime = true;
				while( faceCtr < threshold + (j * threshold) + degenerateCount ) {
					if( F[faceCtr * 4] < 0 ) {
						degenerateCount++;
						if( (((faceCtr + 1) != threshold + (j * threshold) + degenerateCount) || ((j == numTimes - 1) && (numLeftover < 4) && (numLeftover > 0))) && !bFirstTime ) {
							_Copy( cur, F, faceCtr++ );
						} else {
							++faceCtr;
						}
					} else {
						_Copy( cur, F, faceCtr++ );
						bFirstTime = false;
					}
				}
				if( j == numTimes - 1 ) {
					if( numLeftover < 4 && numLeftover > 0 ) {
						int ctr = 0;
						while( ctr < numLeftover ) {
							if( F[faceCtr * 4] >= 0 ) {
								_Copy( cur, F, faceCtr++ );
								++ctr;
							} else {
								_Copy( cur, F, faceCtr++ );
								++degenerateCount;
							}
						}
						numLeftover = 0;
					}
				}
				Pieces.Add( cur );
			}
			int leftOff = j * threshold + degenerateCount;
			if( numLeftover != 0 ) {
				IntBuf cur = new IntBuf( (threshold + 4) * 8 );
				int ctr = 0;
				bool bFirstTime = true;
				while( ctr < numLeftover ) {
					if( F[leftOff * 4] >= 0 ) {
						ctr++;
						bFirstTime = false;
						_Copy( cur, F, leftOff++ );
					} else if( !bFirstTime ) {
						_Copy( cur, F, leftOff++ );
					} else {
						leftOff++;
					}
				}
				Pieces.Add( cur );
			}
		}
		static void _Copy( IntBuf To, IntBuf F, int n ) { To.Add4( F[n * 4], F[n * 4 + 1], F[n * 4 + 2], F[n * 4 + 3] ); }

		// NvStripifier::CreateStrips for one strip (no stitching): its indices...
		public static int[] Indices( IntBuf F ) {
			int[] I = new int[(F.Count >> 2) + 3];
			bool bSens;
			int n = IndicesTo( F, I, out bSens );
			if( n != I.Length ) Array.Resize( ref I, n );
			return I;
		}
		// (bSens: they depend on the turn of a face past the first)
		public static int IndicesTo( IntBuf B, int[] I, out bool bSens ) {
			int[] F = B.A;
			int n = B.Count >> 2, nI = 0;
			bSens = false;
			int f0 = F[1], f1 = F[2], f2 = F[3], t;
			if( n > 1 ) {
				int nUnique = _UniqueInB( F, 1, f0, f1, f2 );
				if( nUnique == f1 ) { t = f0; f0 = f1; f1 = t; }
				else if( nUnique == f2 ) { t = f0; f0 = f2; f2 = t; }
				if( n > 2 ) {
					if( F[4] < 0 ) {
						int pivot = F[4 + 2];
						if( f1 == pivot ) { t = f1; f1 = f2; f2 = t; }
					} else if( _SharesOnlyV1( F, f0, f1, f2 ) ) { t = f1; f1 = f2; f2 = t; }
				}
			}
			// (IsCW( faces[0], first.V0, first.V1 ))
			bool bCW = F[1] == f0 ? F[2] == f1 : F[2] == f0 ? F[3] == f1 : F[1] == f1;
			if( !bCW ) I[nI++] = f0;
			I[nI++] = f0; I[nI++] = f1; I[nI++] = f2;
			int l0 = f0, l1 = f1, l2 = f2;
			for( int j = 1; j < n; j++ ) {
				int b0 = F[j * 4 + 1], b1 = F[j * 4 + 2], b2 = F[j * 4 + 3];
				bool u0 = b0 != l0 && b0 != l1 && b0 != l2, u1 = b1 != l0 && b1 != l1 && b1 != l2, u2 = b2 != l0 && b2 != l1 && b2 != l2;
				if( F[j * 4] >= 0 && (u0 ? 1 : 0) + (u1 ? 1 : 0) + (u2 ? 1 : 0) != 1 ) bSens = true;
				int nUnique = u0 ? b0 : u1 ? b1 : u2 ? b2 : -1;
				if( nUnique != -1 ) {
					I[nI++] = nUnique;
					l0 = l1; l1 = l2; l2 = nUnique;
				} else {
					I[nI++] = b2;
					l0 = b0; l1 = b1; l2 = b2;
				}
			}
			return nI;
		}
		// (GetSharedVertices( faces[2], first ): first's corners found in faces[2], in first's order; is the one alone found its V1)
		static bool _SharesOnlyV1( int[] F, int f0, int f1, int f2 ) {
			int a0 = F[8 + 1], a1 = F[8 + 2], a2 = F[8 + 3];
			if( f0 == a0 || f0 == a1 || f0 == a2 ) return false;
			if( f1 != a0 && f1 != a1 && f1 != a2 ) return false;
			return f2 != a0 && f2 != a1 && f2 != a2;
		}
		// (GetUniqueVertexInB( a = face j of F, b = (b0, b1, b2) ): b's first corner not in a)
		static int _UniqueInB( int[] F, int j, int b0, int b1, int b2 ) {
			int a0 = F[j * 4 + 1], a1 = F[j * 4 + 2], a2 = F[j * 4 + 3];
			if( b0 != a0 && b0 != a1 && b0 != a2 ) return b0;
			if( b1 != a0 && b1 != a1 && b1 != a2 ) return b1;
			if( b2 != a0 && b2 != a1 && b2 != a2 ) return b2;
			return -1;
		}
		static bool _FirstCW( IntBuf B ) {
			// (the strip-order tie rule's own copy of the first face's turn: no degenerate-pivot case there)
			int[] F = B.A;
			int n = B.Count >> 2;
			int f0 = F[1], f1 = F[2], f2 = F[3], t;
			if( n > 1 ) {
				int nUnique = _UniqueInB( F, 1, f0, f1, f2 );
				if( nUnique == f1 ) { t = f0; f0 = f1; f1 = t; }
				else if( nUnique == f2 ) { t = f0; f0 = f2; f2 = t; }
				if( n > 2 && _SharesOnlyV1( F, f0, f1, f2 ) ) { t = f1; f1 = f2; f2 = t; }
			}
			return F[1] == f0 ? F[2] == f1 : F[2] == f0 ? F[3] == f1 : F[1] == f1;
		}

		// (the vertex cache: first in, first out, no vertex in it twice; _In: by vertex, the stamp of the cache it is in)
		int[] _Cache = new int[CacheSize], _In;
		int _nCacheAt, _nInStamp;
		bool _InCache( int v ) { return _In[v] == _nInStamp; }
		void _CacheAdd( int v ) {
			int nOld = _Cache[_nCacheAt];
			if( nOld >= 0 ) _In[nOld] = 0;
			_Cache[_nCacheAt] = v;
			_In[v] = _nInStamp;
			if( ++_nCacheAt == CacheSize ) _nCacheAt = 0;
		}
		void _CacheClear() {
			if( _In == null || _In.Length < _Head.Length ) { _In = new int[_Head.Length]; _nInStamp = 0; }
			for( int i = 0; i < CacheSize; i++ ) _Cache[i] = -1;
			_nCacheAt = 0;
			_nInStamp++;
		}
		int _Neighbors( int f ) {
			int n = 0;
			for( int k = 0; k < 3; k++ ) if( _NF[f * 3 + k] >= 0 ) n++;
			return n;
		}
		int _NeighborsOf( int v0, int v1, int v2 ) {
			// (a degenerate put in: FindOtherFace by its corners, itself never an edge's face)
			int n = 0;
			int[] a = { v0, v1, v1, v2, v2, v0 };
			for( int k = 0; k < 3; k++ ) {
				if( a[k * 2] == a[k * 2 + 1] ) continue;		// (no edge: FindOtherFace gives NULL)
				int e = _FindEdge( a[k * 2], a[k * 2 + 1] );
				if( e >= 0 && _EF0[e] >= 0 ) n++;
			}
			return n;
		}

		// The rest of Stripify once every round is done (SplitUpStripsAndOptimize, CreateStrips): OutStrips, OutList...
		// (the faces of the most hits, by their number of hits a bit a face, kept up as vertices come into the cache and go out)
		int[] _SmAt, _SmF = new int[0], _SmHits = new int[0];
		ulong[][] _SmBit = { new ulong[0], new ulong[0], new ulong[0], new ulong[0] };
		static int[] s_anLow = _LowTable();
		static int[] _LowTable() { int[] a = new int[67]; ulong n = 1; for( int i = 0; i < 64; i++ ) { a[(int)(n % 67)] = i; n <<= 1; } return a; }
		void _SmallOrder( int[] T, int nTemp ) {
			_CacheClear();
			if( nTemp == 0 ) return;
			int nV = _Head.Length;
			if( _SmAt == null || _SmAt.Length < nV + 1 ) _SmAt = new int[nV + 1];
			if( _SmHits.Length < nTemp ) { _SmHits = new int[nTemp * 2]; _SmF = new int[nTemp * 6]; for( int h = 0; h < 4; h++ ) _SmBit[h] = new ulong[(nTemp * 2 >> 6) + 1]; }
			// (each vertex's corners among them: a chain by corner)
			int[] At = _SmAt, F = _SmF, Hits = _SmHits;
			for( int i = 0; i < nTemp; i++ ) for( int k = 1; k <= 3; k++ ) At[T[i * 4 + k]] = -1;
			for( int i = 0; i < nTemp; i++ ) for( int k = 0; k < 3; k++ ) { int v = T[i * 4 + k + 1]; F[i * 3 + k] = At[v]; At[v] = i * 3 + k; }
			int nW = (nTemp >> 6) + 1;
			for( int h = 0; h < 4; h++ ) Array.Clear( _SmBit[h], 0, nW );
			ulong[] B0 = _SmBit[0];
			for( int i = 0; i < nTemp; i++ ) { Hits[i] = 0; B0[i >> 6] |= 1UL << (i & 63); }
			for( int nLeft = nTemp; nLeft > 0; nLeft-- ) {
				int nBest = -1;
				for( int h = 3; h >= 0 && nBest < 0; h-- ) {
					ulong[] B = _SmBit[h];
					for( int w = 0; w < nW; w++ ) if( B[w] != 0 ) { ulong u = B[w]; nBest = (w << 6) + s_anLow[(int)((u & (~u + 1)) % 67)]; break; }
				}
				_SmBit[Hits[nBest]][nBest >> 6] &= ~(1UL << (nBest & 63));
				Hits[nBest] = -1;
				for( int k = 1; k <= 3; k++ ) {
					int v = T[nBest * 4 + k];
					if( _In[v] == _nInStamp ) continue;
					int nOut = _Cache[_nCacheAt];
					_CacheAdd( v );
					if( nOut >= 0 ) for( int c = At[nOut]; c >= 0; c = F[c] ) _SmMove( c / 3, -1 );
					for( int c = At[v]; c >= 0; c = F[c] ) _SmMove( c / 3, 1 );
				}
				if( T[nBest * 4] >= 0 ) OutList.Add( T[nBest * 4] );
			}
		}
		void _SmMove( int i, int d ) {
			int h = _SmHits[i];
			if( h < 0 ) return;
			ulong u = 1UL << (i & 63);
			_SmBit[h][i >> 6] &= ~u;
			_SmHits[i] = h += d;
			_SmBit[h][i >> 6] |= u;
		}

		IntBuf _Temp = new IntBuf( 1024 );
		public void Finish() {
			OutStrips.Clear(); OutList.Clear();
			List<IntBuf> Big = BigPieces;
			Big.Clear();
			IntBuf Temp = _Temp;
			Temp.Count = 0;
			foreach( SExp x in All ) foreach( SPiece p in Pieces( x ) ) {
				if( p.Count < MinStrip ) Faces( p, Temp ); else Big.Add( Faces( p ) );
			}
			// (RemoveSmallStrips: the small strips' faces by vertex-cache hits, the first of the best each time)
			int nTemp = Temp.Count >> 2;
			_SmallOrder( Temp.A, nTemp );
			if( Big.Count == 0 ) return;
			_CacheClear();
			int firstIndex = 0;
			float minCost = 10000.0f;
			for( int i = 0; i < Big.Count; i++ ) {
				int numNeighbors = 0;
				IntBuf p = Big[i];
				for( int j = 0; j < p.Count; j += 4 ) numNeighbors += p[j] >= 0 ? _Neighbors( p[j] ) : _NeighborsOf( p[j + 1], p[j + 2], p[j + 3] );
				float currCost = (float)numNeighbors / (float)(p.Count >> 2);
				// (pasm compares the quotient at double precision with the float kept: NvStrip.X87)
				if( (NvStrip.X87 & 1) != 0 ? (double)numNeighbors / (double)(p.Count >> 2) < (double)minCost : currCost < minCost ) { minCost = currCost; firstIndex = i; }
			}
			bool[] abDone = new bool[Big.Count];
			Action<IntBuf> Update = p => {
				for( int j = 0; j < p.Count; j += 4 ) for( int k = 1; k <= 3; k++ ) if( !_InCache( p[j + k] ) ) _CacheAdd( p[j + k] );
			};
			Update( Big[firstIndex] );
			OutStrips.Add( Indices( Big[firstIndex] ) );
			abDone[firstIndex] = true;
			bool bWantsCW = ((Big[firstIndex].Count >> 2) % 2) == 0;
			while( true ) {
				float bestNumHits = -1.0f;
				int bestIndex = 0;
				for( int i = 0; i < Big.Count; i++ ) {
					if( abDone[i] ) continue;
					IntBuf p = Big[i];
					int hits = 0;
					for( int j = 0; j < p.Count; j += 4 ) for( int k = 1; k <= 3; k++ ) if( _InCache( p[j + k] ) ) hits++;
					float numHits = (float)hits / (float)(p.Count >> 2);
					double dHits = (NvStrip.X87 & 2) != 0 ? (double)hits / (double)(p.Count >> 2) : numHits;
					if( dHits > bestNumHits ) {
						bestNumHits = numHits;
						bestIndex = i;
					} else if( dHits >= bestNumHits ) {
						if( bWantsCW == _FirstCW( p ) ) bestIndex = i;
					}
				}
				if( bestNumHits == -1.0f ) break;
				abDone[bestIndex] = true;
				Update( Big[bestIndex] );
				OutStrips.Add( Indices( Big[bestIndex] ) );
				bWantsCW = ((Big[bestIndex].Count >> 2) % 2 == 0) ? bWantsCW : !bWantsCW;
			}
		}

		// Which way a / b is rounded when it's kept as a float: 1 up, -1 down, 0 neither (pasm's ties: NvStrip.X87)...
		static int _Rounded( int a, int b ) {
			double d = (double)a / (double)b;
			float f = (float)d;
			return (double)f > d ? 1 : (double)f < d ? -1 : 0;
		}

		// (the strips of 12 and more faces Finish last had, in the order they were committed in)
		public List<IntBuf> BigPieces = new List<IntBuf>();

		// What the order of BigPieces must be for the strips to come out in the order anWant (places in BigPieces): pairs
		// ( x, y ), x to be committed before y.  The first strip out is the first of the fewest neighbours a face; each one
		// after is of the most vertex-cache hits a face, among equals the last whose first face turns the way wanted, else
		// the first.  (pasm's x87 compares, NvStrip.X87: where the cost is rounded up as a float the last of the equals is
		// the first strip out; where the hits are rounded down the last of the equals is taken, where up the first, the
		// way their first faces turn not looked at.)  Null when no order of commits gives anWant...
		public List<int[]> OrderConstraints( int[] anWant ) {
			List<IntBuf> Big = BigPieces;
			List<int[]> Pairs = new List<int[]>();
			if( Big.Count == 0 ) return Pairs;
			float[] afCost = new float[Big.Count];
			int[] anCostUp = new int[Big.Count];
			for( int i = 0; i < Big.Count; i++ ) {
				int numNeighbors = 0;
				IntBuf p = Big[i];
				for( int j = 0; j < p.Count; j += 4 ) numNeighbors += p[j] >= 0 ? _Neighbors( p[j] ) : _NeighborsOf( p[j + 1], p[j + 2], p[j + 3] );
				afCost[i] = (float)numNeighbors / (float)(p.Count >> 2);
				anCostUp[i] = (NvStrip.X87 & 1) != 0 ? _Rounded( numNeighbors, p.Count >> 2 ) : 0;
			}
			int nT = anWant[0];
			for( int k = 0; k < Big.Count; k++ ) {
				if( k == nT ) continue;
				if( afCost[k] < afCost[nT] ) return null;
				if( afCost[k] == afCost[nT] ) Pairs.Add( anCostUp[nT] > 0 ? new[] { k, nT } : new[] { nT, k } );
			}
			bool[] abDone = new bool[Big.Count];
			_CacheClear();
			Action<IntBuf> Update = p => {
				for( int j = 0; j < p.Count; j += 4 ) for( int k = 1; k <= 3; k++ ) if( !_InCache( p[j + k] ) ) _CacheAdd( p[j + k] );
			};
			Update( Big[nT] );
			abDone[nT] = true;
			bool bWantsCW = ((Big[nT].Count >> 2) % 2) == 0;
			float[] afHits = new float[Big.Count];
			int[] anHitsUp = new int[Big.Count];
			for( int nStep = 1; nStep < anWant.Length; nStep++ ) {
				nT = anWant[nStep];
				float fMax = -1;
				for( int i = 0; i < Big.Count; i++ ) {
					if( abDone[i] ) continue;
					IntBuf p = Big[i];
					int hits = 0;
					for( int j = 0; j < p.Count; j += 4 ) for( int k = 1; k <= 3; k++ ) if( _InCache( p[j + k] ) ) hits++;
					afHits[i] = (float)hits / (float)(p.Count >> 2);
					anHitsUp[i] = (NvStrip.X87 & 2) != 0 ? _Rounded( hits, p.Count >> 2 ) : 0;
					if( afHits[i] > fMax ) fMax = afHits[i];
				}
				if( afHits[nT] < fMax ) return null;
				bool bCW = bWantsCW == _FirstCW( Big[nT] );
				for( int k = 0; k < Big.Count; k++ ) {
					if( abDone[k] || k == nT || afHits[k] != fMax ) continue;
					if( anHitsUp[nT] != 0 ) {
						Pairs.Add( anHitsUp[nT] < 0 ? new[] { k, nT } : new[] { nT, k } );
						continue;
					}
					bool bCWk = bWantsCW == _FirstCW( Big[k] );
					if( bCW ) { if( bCWk ) Pairs.Add( new[] { k, nT } ); }
					else { if( bCWk ) return null; Pairs.Add( new[] { nT, k } ); }
				}
				abDone[nT] = true;
				Update( Big[nT] );
				bWantsCW = ((Big[nT].Count >> 2) % 2 == 0) ? bWantsCW : !bWantsCW;
			}
			return Pairs;
		}

		// The whole of it...
		public bool Run( int[] anFV, int nFaces, int nMaxV, int[] anId = null ) {
			if( !Init( anFV, nFaces, nMaxV, anId ) ) return false;
			if( N > 0 ) { while( Round() ) { } }
			Finish();
			return true;
		}
	}
}
