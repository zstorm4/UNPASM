// StripSim.cs - NvStrip.cs's stripifier once more, on arrays and taken a round at a time, for StripOrder's search of
// the order pasm's NvTriStrip was given: the same strips and list from the same input (checked against NvStrip by
// lmtools stripsimcheck), but each round of FindAllStrips can be looked at before it is committed: which faces its
// reset points fell on, what each experiment was worth, and what any other face would have given there...
//
// Modification History:
// 12/18/26 unpasm      Created.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	// One strip: its faces as 4 ints each (the input face's place, or -1 for a degenerate put in, and three corners)...
	class SStrip {
		public int StartFace, StartEdge, StripId, ExpId, NumDeg;
		public bool ToV1, Visited;
		public List<int> F = new List<int>();
		public int Count { get { return F.Count >> 2; } }
	}

	class StripSim {
		public const int CacheSize = 18, MinStrip = 12, Samples = 10;		// (pasm: cache 24 - 6, strips of 12 and more)
		public int N;
		public int[] FV;				// (3 a face, as they go in)
		int[] _EV0, _EV1, _EF0, _EF1, _EN0, _EN1, _Head, _FE;
		int _nEdges;
		public int[] StripId;
		int[] _TestStripId, _ExpId, _Stamp;
		int _nStamp, _nNextStrip, _nNextExp;
		float _fMeshJump;
		bool _bFirstTime;
		public bool Done;
		public List<SStrip> All = new List<SStrip>();
		// (the last round: the faces its reset points gave, in order, -1 for one that gave a face again; each experiment's
		// worth, six a reset point in the same order; the one committed)
		public List<int> RoundFaces = new List<int>();
		public List<List<SStrip>> RoundExps = new List<List<SStrip>>();
		public List<float> RoundValues = new List<float>();
		public int RoundBest;
		// (the output)
		public List<int[]> OutStrips = new List<int[]>();
		public List<int> OutList = new List<int>();		// (faces' places in the input)

		public bool Init( int[] anFV, int nFaces, int nMaxV ) {
			N = nFaces;
			FV = anFV;
			if( _FE == null || _FE.Length < N * 3 ) {
				_FE = new int[N * 3];
				StripId = new int[N]; _TestStripId = new int[N]; _ExpId = new int[N];
				_EV0 = new int[N * 3]; _EV1 = new int[N * 3]; _EF0 = new int[N * 3]; _EF1 = new int[N * 3]; _EN0 = new int[N * 3]; _EN1 = new int[N * 3];
			}
			if( _Head == null || _Head.Length < nMaxV + 1 ) { _Head = new int[nMaxV + 1]; _Stamp = new int[nMaxV + 1]; _nStamp = 0; }
			for( int i = 0; i <= nMaxV; i++ ) _Head[i] = -1;
			_nEdges = 0;
			for( int i = 0; i < N; i++ ) {
				int v0 = FV[i * 3], v1 = FV[i * 3 + 1], v2 = FV[i * 3 + 2];
				if( v0 == v1 || v1 == v2 || v0 == v2 ) return false;		// (NvTriStrip drops a degenerate going in: not handled here)
				StripId[i] = -1; _TestStripId[i] = -1; _ExpId[i] = -1;
				for( int k = 0; k < 3; k++ ) {
					int a = FV[i * 3 + k], b = FV[i * 3 + (k + 1) % 3];
					int e = _FindEdge( a, b );
					if( e < 0 ) {
						e = _nEdges++;
						_EV0[e] = a; _EV1[e] = b;
						_EN0[e] = _Head[a]; _EN1[e] = _Head[b];
						_Head[a] = e; _Head[b] = e;
						_EF0[e] = i; _EF1[e] = -1;
					} else if( _EF1[e] < 0 ) {
						_EF1[e] = i;
					}
					_FE[i * 3 + k] = e;
				}
			}
			_nNextStrip = 0; _nNextExp = 0;
			Work += N;
			_fMeshJump = 0.0f;
			_bFirstTime = true;
			Done = false;
			All.Clear();
			return true;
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

		// (FindOtherFace: a and b are always two corners of f)
		int _Other( int f, int a, int b ) {
			int n = f * 3, e;
			int v0 = FV[n], v1 = FV[n + 1], v2 = FV[n + 2];
			if( (v0 == a && v1 == b) || (v0 == b && v1 == a) ) e = _FE[n];
			else if( (v1 == a && v2 == b) || (v1 == b && v2 == a) ) e = _FE[n + 1];
			else if( (v2 == a && v0 == b) || (v2 == b && v0 == a) ) e = _FE[n + 2];
			else {
				e = _FindEdge( a, b );
				if( e < 0 ) return -1;
			}
			return _EF0[e] == f ? _EF1[e] : _EF0[e];
		}

		bool _IsMarked( int f, SStrip s ) { return StripId[f] >= 0 || (s.ExpId >= 0 && _ExpId[f] == s.ExpId); }
		bool _InStrip( int f, SStrip s ) { return f >= 0 && (s.ExpId >= 0 ? _TestStripId[f] == s.StripId : StripId[f] == s.StripId); }
		void _Mark( int f, SStrip s ) {
			if( s.ExpId >= 0 ) { _ExpId[f] = s.ExpId; _TestStripId[f] = s.StripId; }
			else { _ExpId[f] = -1; StripId[f] = s.StripId; }
		}
		int _NextIndex( int a, int b, int f ) {
			int n = f * 3;
			if( FV[n] != a && FV[n] != b ) return FV[n];
			if( FV[n + 1] != a && FV[n + 1] != b ) return FV[n + 1];
			if( FV[n + 2] != a && FV[n + 2] != b ) return FV[n + 2];
			return -1;
		}
		public long Work, Scan;		// (faces put into strips and faces set up; faces looked at by StripInvert's checks: its clock, which a busy machine does not change)
		void _Add( List<int> L, int f ) {
			Work++;
			int n = f * 3;
			L.Add( f ); L.Add( FV[n] ); L.Add( FV[n + 1] ); L.Add( FV[n + 2] );
			_Stamp[FV[n]] = _nStamp; _Stamp[FV[n + 1]] = _nStamp; _Stamp[FV[n + 2]] = _nStamp;
		}

		List<int> _Fw = new List<int>(), _Bw = new List<int>();
		void _Build( SStrip s ) {
			_Fw.Clear(); _Bw.Clear();
			_nStamp++;
			_Add( _Fw, s.StartFace );
			_Mark( s.StartFace, s );
			int v0 = s.ToV1 ? _EV0[s.StartEdge] : _EV1[s.StartEdge];
			int v1 = s.ToV1 ? _EV1[s.StartEdge] : _EV0[s.StartEdge];
			int v2 = _NextIndex( v0, v1, s.StartFace );
			int sa = v1, sb = v2;		// (the last two of the indices so far)
			int nv0 = v1, nv1 = v2;
			int next = _Other( s.StartFace, nv0, nv1 ), cur = s.StartFace;
			while( next >= 0 && !_IsMarked( next, s ) ) {
				int testnv0 = nv1;
				int testnv1 = _NextIndex( sa, sb, next );
				int nn = _Other( next, testnv0, testnv1 );
				if( nn < 0 || _IsMarked( nn, s ) ) {
					int tn = _Other( next, nv0, testnv1 );
					if( tn >= 0 && !_IsMarked( tn, s ) ) {
						_Fw.Add( -1 ); _Fw.Add( nv0 ); _Fw.Add( nv1 ); _Fw.Add( nv0 );
						sa = sb; sb = nv0;
						testnv0 = nv0;
						s.NumDeg++;
					}
				}
				_Add( _Fw, next );
				_Mark( next, s );
				sa = sb; sb = testnv1;
				nv0 = testnv0;
				nv1 = testnv1;
				cur = next;
				next = _Other( cur, nv0, nv1 );
			}
			sa = v1; sb = v0;
			nv0 = v1; nv1 = v0;
			next = _Other( s.StartFace, nv0, nv1 );
			while( next >= 0 && !_IsMarked( next, s ) ) {
				int n = next * 3;
				if( _Stamp[FV[n]] == _nStamp && _Stamp[FV[n + 1]] == _nStamp && _Stamp[FV[n + 2]] == _nStamp ) break;		// (Unique)
				int testnv0 = nv1;
				int testnv1 = _NextIndex( sa, sb, next );
				int nn = _Other( next, testnv0, testnv1 );
				if( nn < 0 || _IsMarked( nn, s ) ) {
					int tn = _Other( next, nv0, testnv1 );
					if( tn >= 0 && !_IsMarked( tn, s ) ) {
						_Bw.Add( -1 ); _Bw.Add( nv0 ); _Bw.Add( nv1 ); _Bw.Add( nv0 );
						sa = sb; sb = nv0;
						testnv0 = nv0;
						s.NumDeg++;
					}
				}
				_Add( _Bw, next );
				_Mark( next, s );
				sa = sb; sb = testnv1;
				nv0 = testnv0;
				nv1 = testnv1;
				cur = next;
				next = _Other( cur, nv0, nv1 );
			}
			s.F.Clear();
			for( int i = _Bw.Count - 4; i >= 0; i -= 4 ) { s.F.Add( _Bw[i] ); s.F.Add( _Bw[i + 1] ); s.F.Add( _Bw[i + 2] ); s.F.Add( _Bw[i + 3] ); }
			s.F.AddRange( _Fw );
		}

		bool _SharesEdge( int f, SStrip s ) {
			for( int k = 0; k < 3; k++ ) {
				int e = _FE[f * 3 + k];
				if( _InStrip( _EF0[e], s ) || _InStrip( _EF1[e], s ) ) return true;
			}
			return false;
		}

		bool _FindTraversal( SStrip s, out int nFace, out int nEdge, out bool bToV1 ) {
			int v = s.ToV1 ? _EV1[s.StartEdge] : _EV0[s.StartEdge];
			int untouched = -1;
			int e = _Head[v];
			while( e >= 0 ) {
				int f0 = _EF0[e], f1 = _EF1[e];
				if( f0 >= 0 && !_InStrip( f0, s ) && f1 >= 0 && !_IsMarked( f1, s ) ) { untouched = f1; break; }
				if( f1 >= 0 && !_InStrip( f1, s ) && f0 >= 0 && !_IsMarked( f0, s ) ) { untouched = f0; break; }
				e = _EV0[e] == v ? _EN0[e] : _EN1[e];
			}
			nFace = untouched;
			nEdge = e;
			bToV1 = false;
			if( e >= 0 ) bToV1 = _SharesEdge( untouched, s ) ? _EV0[e] == v : _EV1[e] == v;
			return untouched >= 0;
		}

		int _FindStartPoint() {
			int bestCtr = -1, bestIndex = -1;
			for( int i = 0; i < N; i++ ) {
				int ctr = 0;
				for( int k = 0; k < 3; k++ ) { int e = _FE[i * 3 + k]; if( (_EF0[e] == i ? _EF1[e] : _EF0[e]) < 0 ) ctr++; }
				if( ctr > bestCtr ) { bestCtr = ctr; bestIndex = i; }
			}
			return bestCtr == 0 ? -1 : bestIndex;
		}

		// (where the next reset point starts looking: for the search, without taking it)
		public int PeekStart() {
			if( _bFirstTime ) { int n = _FindStartPoint(); if( n != -1 ) return n; }
			return (int)((double)(N - 1) * (double)_fMeshJump);
		}
		// (the places the coming round's reset points start looking from, were none of them to run out)
		public int[] PeekStarts() {
			int[] an = new int[Samples];
			float f = _fMeshJump;
			for( int i = 0; i < Samples; i++ ) {
				an[i] = (i == 0 && _bFirstTime) ? PeekStart() : (int)((double)(N - 1) * (double)f);
				f += 0.1f;
				if( f > 1.0f ) f = 0.05f;
			}
			return an;
		}

		int _ResetPoint() {
			int result = -1, startPoint;
			if( _bFirstTime ) {
				startPoint = _FindStartPoint();
				_bFirstTime = false;
			} else {
				startPoint = (int)((double)(N - 1) * (double)_fMeshJump);
			}
			if( startPoint == -1 ) startPoint = (int)((double)(N - 1) * (double)_fMeshJump);
			int i = startPoint;
			do {
				if( StripId[i] < 0 ) { result = i; break; }
				if( ++i >= N ) i = 0;
			} while( i != startPoint );
			_fMeshJump += 0.1f;
			if( _fMeshJump > 1.0f ) _fMeshJump = 0.05f;
			return result;
		}

		static float _Avg( List<SStrip> L ) {
			int n = 0;
			foreach( SStrip s in L ) n += s.Count - s.NumDeg;
			return (float)n / (float)L.Count;
		}

		// One experiment: a strip from nFace over its edge k (0: corners 0-1, 1: 1-2, 2: 2-0) towards the edge's second
		// vertex or its first, and the strips FindTraversal goes on to from it...
		public List<SStrip> Experiment( int nFace, int k, bool bToV1 ) {
			List<SStrip> L = new List<SStrip>();
			int nExp = _nNextExp++;
			SStrip s = new SStrip { StartFace = nFace, StartEdge = _FE[nFace * 3 + k], ToV1 = bToV1, StripId = _nNextStrip++, ExpId = nExp };
			_Build( s );
			L.Add( s );
			int sf, se;
			bool sv;
			while( _FindTraversal( s, out sf, out se, out sv ) ) {
				s = new SStrip { StartFace = sf, StartEdge = se, ToV1 = sv, StripId = _nNextStrip++, ExpId = nExp };
				_Build( s );
				L.Add( s );
			}
			return L;
		}

		// The six experiments of a face (as a reset point would try them) and what each is worth...
		public List<SStrip>[] FaceExperiments( int nFace, float[] afValue ) {
			List<SStrip>[] a = new List<SStrip>[6];
			for( int j = 0; j < 6; j++ ) {
				a[j] = Experiment( nFace, j >> 1, (j & 1) == 0 );
				afValue[j] = _Avg( a[j] );
			}
			return a;
		}

		// One round of FindAllStrips: ten reset points, six experiments each, the best committed.  False when it was the
		// last (a reset point found no face left)...
		public bool Round() {
			RoundFaces.Clear(); RoundExps.Clear(); RoundValues.Clear();
			RoundBest = -1;
			if( Done ) return false;
			for( int i = 0; i < Samples; i++ ) {
				int next = _ResetPoint();
				if( next < 0 ) { Done = true; break; }
				if( RoundFaces.Contains( next ) ) { RoundFaces.Add( -1 ); continue; }
				RoundFaces.Add( next );
			}
			foreach( int f in RoundFaces ) {
				if( f < 0 ) continue;
				for( int j = 0; j < 6; j++ ) RoundExps.Add( Experiment( f, j >> 1, (j & 1) == 0 ) );
			}
			int bestIndex = 0;
			double bestValue = 0;
			for( int i = 0; i < RoundExps.Count; i++ ) {
				float value = _Avg( RoundExps[i] );
				RoundValues.Add( value );
				if( value > bestValue ) { bestValue = value; bestIndex = i; }
			}
			if( RoundExps.Count > 0 ) {
				RoundBest = bestIndex;
				Commit( RoundExps[bestIndex] );
			}
			return !Done;
		}

		public void Commit( List<SStrip> L ) {
			foreach( SStrip st in L ) {
				st.ExpId = -1;
				All.Add( st );
				for( int i = 0; i < st.F.Count; i += 4 ) if( st.F[i] >= 0 ) { _ExpId[st.F[i]] = -1; StripId[st.F[i]] = st.StripId; }
			}
		}

		// SplitUpStripsAndOptimize's first half for one strip: the pieces a strip of more than the cache's faces is cut into...
		public static void Split( List<int> F, List<List<int>> Pieces ) {
			int threshold = CacheSize, nCount = F.Count >> 2;
			int actual = 0;
			for( int i = 0; i < F.Count; i += 4 ) if( F[i] >= 0 ) actual++;
			if( actual <= threshold ) { Pieces.Add( F ); return; }
			int numTimes = actual / threshold, numLeftover = actual % threshold;
			int degenerateCount = 0, j;
			for( j = 0; j < numTimes; j++ ) {
				List<int> cur = new List<int>();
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
				List<int> cur = new List<int>();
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
		static void _Copy( List<int> To, List<int> F, int n ) { To.Add( F[n * 4] ); To.Add( F[n * 4 + 1] ); To.Add( F[n * 4 + 2] ); To.Add( F[n * 4 + 3] ); }

		// NvStripifier::CreateStrips for one strip (no stitching): its indices...
		public static int[] Indices( List<int> F ) {
			int n = F.Count >> 2;
			List<int> I = new List<int>( n + 3 );
			int f0 = F[1], f1 = F[2], f2 = F[3], t;
			if( n > 1 ) {
				int nUnique = _UniqueInB( F, 1, f0, f1, f2 );
				if( nUnique == f1 ) { t = f0; f0 = f1; f1 = t; }
				else if( nUnique == f2 ) { t = f0; f0 = f2; f2 = t; }
				if( n > 2 ) {
					if( F[4] < 0 ) {
						int pivot = F[4 + 2];
						if( f1 == pivot ) { t = f1; f1 = f2; f2 = t; }
					} else {
						// (GetSharedVertices( faces[2], first ): first's corners found in faces[2], in first's order)
						int s0 = -1, s1 = -1;
						int a0 = F[8 + 1], a1 = F[8 + 2], a2 = F[8 + 3];
						foreach( int fv in new[] { f0, f1, f2 } ) {
							if( fv == a0 || fv == a1 || fv == a2 ) {
								if( s0 == -1 ) s0 = fv; else { s1 = fv; break; }
							}
						}
						if( s0 == f1 && s1 == -1 ) { t = f1; f1 = f2; f2 = t; }
					}
				}
			}
			// (IsCW( faces[0], first.V0, first.V1 ))
			bool bCW = F[1] == f0 ? F[2] == f1 : F[2] == f0 ? F[3] == f1 : F[1] == f1;
			if( !bCW ) I.Add( f0 );
			I.Add( f0 ); I.Add( f1 ); I.Add( f2 );
			int l0 = f0, l1 = f1, l2 = f2;
			for( int j = 1; j < n; j++ ) {
				int b0 = F[j * 4 + 1], b1 = F[j * 4 + 2], b2 = F[j * 4 + 3];
				int nUnique = (b0 != l0 && b0 != l1 && b0 != l2) ? b0 : (b1 != l0 && b1 != l1 && b1 != l2) ? b1 : (b2 != l0 && b2 != l1 && b2 != l2) ? b2 : -1;
				if( nUnique != -1 ) {
					I.Add( nUnique );
					l0 = l1; l1 = l2; l2 = nUnique;
				} else {
					I.Add( b2 );
					l0 = b0; l1 = b1; l2 = b2;
				}
			}
			return I.ToArray();
		}
		// (GetUniqueVertexInB( a = face j of F, b = (b0, b1, b2) ): b's first corner not in a)
		static int _UniqueInB( List<int> F, int j, int b0, int b1, int b2 ) {
			int a0 = F[j * 4 + 1], a1 = F[j * 4 + 2], a2 = F[j * 4 + 3];
			if( b0 != a0 && b0 != a1 && b0 != a2 ) return b0;
			if( b1 != a0 && b1 != a1 && b1 != a2 ) return b1;
			if( b2 != a0 && b2 != a1 && b2 != a2 ) return b2;
			return -1;
		}
		static bool _FirstCW( List<int> F ) {
			// (the strip-order tie rule's own copy of the first face's turn: no degenerate-pivot case there)
			int n = F.Count >> 2;
			int f0 = F[1], f1 = F[2], f2 = F[3], t;
			if( n > 1 ) {
				int nUnique = _UniqueInB( F, 1, f0, f1, f2 );
				if( nUnique == f1 ) { t = f0; f0 = f1; f1 = t; }
				else if( nUnique == f2 ) { t = f0; f0 = f2; f2 = t; }
				if( n > 2 ) {
					int s0 = -1, s1 = -1;
					int a0 = F[8 + 1], a1 = F[8 + 2], a2 = F[8 + 3];
					foreach( int fv in new[] { f0, f1, f2 } ) {
						if( fv == a0 || fv == a1 || fv == a2 ) {
							if( s0 == -1 ) s0 = fv; else { s1 = fv; break; }
						}
					}
					if( s0 == f1 && s1 == -1 ) { t = f1; f1 = f2; f2 = t; }
				}
			}
			return F[1] == f0 ? F[2] == f1 : F[2] == f0 ? F[3] == f1 : F[1] == f1;
		}

		int[] _Cache = new int[CacheSize];
		bool _InCache( int v ) { for( int i = 0; i < CacheSize; i++ ) if( _Cache[i] == v ) return true; return false; }
		void _CacheAdd( int v ) { for( int i = CacheSize - 2; i >= 0; i-- ) _Cache[i + 1] = _Cache[i]; _Cache[0] = v; }
		void _CacheClear() { for( int i = 0; i < CacheSize; i++ ) _Cache[i] = -1; }
		int _Neighbors( int f ) {
			int n = 0;
			for( int k = 0; k < 3; k++ ) { int e = _FE[f * 3 + k]; if( (_EF0[e] == f ? _EF1[e] : _EF0[e]) >= 0 ) n++; }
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
		public void Finish() {
			OutStrips.Clear(); OutList.Clear();
			List<List<int>> Pieces = new List<List<int>>();
			foreach( SStrip s in All ) Split( s.F, Pieces );
			List<List<int>> Big = BigPieces;
			Big.Clear();
			List<int> Temp = new List<int>();
			foreach( List<int> p in Pieces ) {
				if( (p.Count >> 2) < MinStrip ) Temp.AddRange( p ); else Big.Add( p );
			}
			// (RemoveSmallStrips: the small strips' faces by vertex-cache hits, the first of the best each time)
			int nTemp = Temp.Count >> 2;
			bool[] abVisited = new bool[nTemp];
			_CacheClear();
			while( true ) {
				int bestNumHits = -1, bestIndex = 0;
				for( int i = 0; i < nTemp; i++ ) {
					if( abVisited[i] ) continue;
					int hits = 0;
					if( _InCache( Temp[i * 4 + 1] ) ) hits++;
					if( _InCache( Temp[i * 4 + 2] ) ) hits++;
					if( _InCache( Temp[i * 4 + 3] ) ) hits++;
					if( hits > bestNumHits ) { bestNumHits = hits; bestIndex = i; }
				}
				if( bestNumHits == -1 ) break;
				abVisited[bestIndex] = true;
				for( int k = 1; k <= 3; k++ ) if( !_InCache( Temp[bestIndex * 4 + k] ) ) _CacheAdd( Temp[bestIndex * 4 + k] );
				if( Temp[bestIndex * 4] >= 0 ) OutList.Add( Temp[bestIndex * 4] );
			}
			if( Big.Count == 0 ) return;
			_CacheClear();
			int firstIndex = 0;
			float minCost = 10000.0f;
			for( int i = 0; i < Big.Count; i++ ) {
				int numNeighbors = 0;
				List<int> p = Big[i];
				for( int j = 0; j < p.Count; j += 4 ) numNeighbors += p[j] >= 0 ? _Neighbors( p[j] ) : _NeighborsOf( p[j + 1], p[j + 2], p[j + 3] );
				float currCost = (float)numNeighbors / (float)(p.Count >> 2);
				// (pasm compares the quotient at double precision with the float kept: NvStrip.X87)
				if( (NvStrip.X87 & 1) != 0 ? (double)numNeighbors / (double)(p.Count >> 2) < (double)minCost : currCost < minCost ) { minCost = currCost; firstIndex = i; }
			}
			bool[] abDone = new bool[Big.Count];
			Action<List<int>> Update = p => {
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
					List<int> p = Big[i];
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
		public List<List<int>> BigPieces = new List<List<int>>();

		// What the order of BigPieces must be for the strips to come out in the order anWant (places in BigPieces): pairs
		// ( x, y ), x to be committed before y.  The first strip out is the first of the fewest neighbours a face; each one
		// after is of the most vertex-cache hits a face, among equals the last whose first face turns the way wanted, else
		// the first.  (pasm's x87 compares, NvStrip.X87: where the cost is rounded up as a float the last of the equals is
		// the first strip out; where the hits are rounded down the last of the equals is taken, where up the first, the
		// way their first faces turn not looked at.)  Null when no order of commits gives anWant...
		public List<int[]> OrderConstraints( int[] anWant ) {
			List<List<int>> Big = BigPieces;
			List<int[]> Pairs = new List<int[]>();
			if( Big.Count == 0 ) return Pairs;
			float[] afCost = new float[Big.Count];
			int[] anCostUp = new int[Big.Count];
			for( int i = 0; i < Big.Count; i++ ) {
				int numNeighbors = 0;
				List<int> p = Big[i];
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
			Action<List<int>> Update = p => {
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
					List<int> p = Big[i];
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
		public bool Run( int[] anFV, int nFaces, int nMaxV ) {
			if( !Init( anFV, nFaces, nMaxV ) ) return false;
			if( N > 0 ) { while( Round() ) { } }
			Finish();
			return true;
		}
	}
}
