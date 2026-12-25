//////////////////////////////////////////////////////////////////////////////////////
// SumChain.cs - a sum put right by every combination of its lists' local changes.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// What ComboOrder leaves: a segment's centre or a material's average a step or two off,
// with thousands of legal orders met and none that has the sum.  Its random combinations
// draw 200,000 of them; but changes on separate stretches of a list are free of each other,
// and past a stretch only the running sum is left of what was done in it.  So the lists are
// gone through once, triangle after triangle, with every distinct running sum met so far
// kept: at each place a stretch may be taken as it stands or in any of the other legal
// orders found for it.  A few thousand sums a place stand for all the combinations there
// are.  Each list also runs the other sum it is in (its material's in a segment, its
// segment's in a material), which must come out right at the list's end.
// Orders found so are asked of the stripper, the first uses and the collision data whole.
// Order only: no value of the source moves.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/23/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static partial class Decompile {
		public static bool SumChain = true;				// (--nosumchain)
		public static int ChainStates = 12000;			// (running sums kept a place)
		public static int ChainWalk = 60000;			// (changes asked of a list, for its stretches' other orders)
		public static int ChainMaxLen = 64;				// (triangles of a stretch at most)
		public static int ChainPerPlace = 40;			// (other orders of the stretches that begin at one place)
		public static int ChainNets = 4;				// (orders of a list so gone through, its own the first: --chainnets n)
		public static int ChainRounds = 4;				// (each from the nearest order of the one before)
		public static int ChainHits = 24, ChainPaths = 60;	// (ends gone back from; ways back asked of the stripper a list)
		public static int ChainTol = 12, ChainFits = 8, ChainWays = 1;	// (orders so many steps off at most tried with SphereFit, so many a round)
		public static int ChainUndrawn = 2000;			// (orders of an undrawn material's triangles)
		public static int ChainPlaces = 12;				// (other orders of a segment's materials asked, where vertices and collision data leave them open: --chainplaces n)
		static Dictionary<ApeSegment, Func<List<List<ApeMaterial>>>> _MtlPlaces = new Dictionary<ApeSegment, Func<List<List<ApeMaterial>>>>();		// (_SegMaterialOrder's)
		public static int ChainOrders = 4000;			// (orders of the materials gone through, for the nearest of them)
		static Dictionary<ApeSegment, int> _MtlAlike = new Dictionary<ApeSegment, int>();		// (how many of them, the first, are alike in every LOD)
		public static long ChainWork = 40000000;				// (triangles added to sums a mesh, in thousands; past it no round is begun: --chainwork n, 0 no limit)
		static long s_nChainWork;
		public static int ChainsFixed;
#if LMTOOLS
		public static bool SameLists( XbMesh A, XbMaterial a, XbMesh B, XbMaterial b ) { return _SameLists( A, a, B, b ); }
		public static long FSteps( float a, float b ) { return _FStepsL( a, b ); }
#endif
#if LMTOOLS
		// (UNPASM_CHAINREF=<folder>: the list's order in that folder's file of the mesh)
		static int[] _RefOf( XbMesh Mesh, _CList L ) {
			ApeFile Was = _ResumeApe;
			_ResumeApe = ApeFile.Read( System.IO.File.ReadAllBytes( System.IO.Path.Combine( Environment.GetEnvironmentVariable( "UNPASM_CHAINREF" ), Mesh.Name + ".ape" ) ) );
			List<int[]> Ref = _ResumeOrder( Mesh, L.C, L.R.Orig, Mesh.Triangles( L.C ) );
			_ResumeApe = Was;
			if( Ref == null ) return null;
			int[] an = new int[L.N];
			bool[] abUsed = new bool[L.N];
			for( int t = 0; t < L.N; t++ ) {
				int k = Enumerable.Range( 0, L.N ).First( q => !abUsed[q] && L.O0[q].Contains( Ref[t][0] ) && L.O0[q].Contains( Ref[t][1] ) && L.O0[q].Contains( Ref[t][2] ) );
				abUsed[k] = true;
				an[t] = k * 3 + Array.IndexOf( L.O0[k], Ref[t][0] );
			}
			return an;
		}
#endif
		const int _ChainPar = 3;						// (ways a sum was come to, kept)

		static Dictionary<ulong, List<_Net>> _NetsKept = new Dictionary<ulong, List<_Net>>();
		static bool s_bOnlyNets;
		public static int ChainRuns = 5;				// (of so many changes drawn one moves a run of faces, 2 to 12 of them; 0: none.  gowr_rockb: six faces of a run stand 19 places apart in its sisters' orders)
		// A change drawn at random made to an, into a2: a triangle turned, two swapped, one moved, or a run moved; false: none, else the stretch it touches...
		static bool _DrawChange( Random Rng, int[] an, int[] a2, out int nLo, out int nHi ) {
			int N = an.Length, a = Rng.Next( N );
			nLo = nHi = a;
			if( ChainRuns > 0 && Rng.Next( ChainRuns ) == 0 ) {
				int nLen = 2 + Rng.Next( 11 );
				if( a + nLen > N ) return false;
				int b2 = Math.Max( 0, Math.Min( N - nLen, a + Rng.Next( 101 ) - 50 ) );
				if( b2 == a ) return false;
				Array.Copy( an, a2, N );
				if( b2 > a ) Array.Copy( an, a + nLen, a2, a, b2 - a ); else Array.Copy( an, b2, a2, b2 + nLen, a - b2 );
				Array.Copy( an, a, a2, b2, nLen );
				nLo = Math.Min( a, b2 ); nHi = Math.Max( a, b2 ) + nLen - 1;
				return true;
			}
			int nKind = Rng.Next( 5 ), b = nKind == 0 ? a : a + (Rng.Next( 2 ) == 0 ? -1 : 1) * (1 + Rng.Next( nKind == 1 ? 8 : 40 ));
			if( b < 0 || b >= N ) return false;
			_Chg g = nKind == 0 ? new _Chg { Kind = 2, A = a, B = 1 + Rng.Next( 2 ) } : new _Chg { Kind = nKind == 1 ? 0 : 1, A = a, B = b };
			Array.Copy( an, a2, N );
			_Apply( a2, g );
			nLo = Math.Min( a, b ); nHi = Math.Max( a, b );
			return true;
		}
		class _Var { public int Lo, Hi; public int[] An; }

		// One entry of the chain: a list, or fixed corners...
		class _Link {
			public _CList L; public float[] Fix;
			public int[] Ref;							// (the list's faces in a known order of another mesh, legal here or not)
			public ApeMaterial Undrawn; public List<int[]> Orders;		// (fixed corners of an undrawn material: its triangles' other orders, the first as it stands)
			public bool Hold;							// (its other sum must be right)
			public List<_Net> Nets = new List<_Net>();
			public int[] EndOf, EndNet;					// (after the list: each kept sum's states at the last place, and in which net)
		}
		// One order of a list with the other orders of its stretches...
		class _Net {
			public int[] Base;
			public List<_Var>[] At;						// (by the place they begin)
			public int[][] From, Var;					// (by place, _ChainPar a state: the state it came from, at Lo of the stretch, and which: 0 the triangle as it stands)
		}

		// The other legal orders of a list's stretches: short walks of legal changes from its order; where the triangles before a place are the same ones as in the
		// list's own order, the order falls apart there...
		// From the list's order as it stands, and from ChainNets - 1 more met on a long walk of legal changes...
		static string _ChainVars( XbMesh Mesh, _Link K, int nSeed ) {
			// (a list asked again in the same order, its segment's materials placed otherwise or its other sum let go: its stretches' orders are the same)
			ulong nKey = (_OrderHash( K.L.O0 ) * 1099511628211UL ^ (ulong)K.L.C.ListStart ^ ((ulong)K.L.C.IB << 32)) * 1099511628211UL + (ulong)nSeed;
			List<_Net> Kept;
			if( K.Ref == null && _NetsKept.TryGetValue( nKey, out Kept ) ) { K.Nets = Kept.Select( n => new _Net { Base = n.Base, At = n.At } ).ToList(); return "kept/" + K.Nets.Count; }
			_CList L = K.L;
			int N = L.N, nAsked = 0, nLegal = 0, nVars = 0;
			_WithList( Mesh, L, () => {
				Random Rng = new Random( L.C.ListStart * 7919 + N * 31 + nSeed * 15485863 );
				int[] an = Enumerable.Range( 0, N ).Select( t => t * 3 ).ToArray(), a2 = new int[N];
				HashSet<ulong> Bases = new HashSet<ulong>();
				Action NewNet = () => {
					ulong h = 14695981039346656037UL;
					foreach( int c in an ) h = (h ^ (ulong)c) * 1099511628211UL;
					if( Bases.Add( h ) ) K.Nets.Add( new _Net { Base = (int[])an.Clone() } );
				};
				if( K.Ref != null ) {
					// (towards a known order of the same faces that is not legal here, another mesh's: legal changes, those that take the faces nearer to their places there.
					// The nets are the nearest orders met, from ChainNets walks)
					int[] anAt = new int[N], anTurn = new int[N];
					for( int i = 0; i < N; i++ ) { anAt[K.Ref[i] / 3] = i; anTurn[K.Ref[i] / 3] = K.Ref[i] % 3; }
					Func<int[], int, int, int> Far = ( o, nLo, nHi ) => { int d = 0; for( int i = nLo; i <= nHi; i++ ) d += Math.Abs( i - anAt[o[i] / 3] ) + (o[i] % 3 == anTurn[o[i] / 3] ? 0 : 2); return d; };
					int[] an0 = (int[])an.Clone();
					for( int nWalk = 0; nWalk < ChainNets; nWalk++ ) {
						Array.Copy( an0, an, N );
						int nNow = Far( an, 0, N - 1 ), nBest = nNow, nStart = nNow;
						int[] anBest = (int[])an.Clone();
						for( int nAsk = 0, nTry = 0; nAsk < ChainWalk && nTry < ChainWalk * 40; nTry++ ) {
							double fT = 6.0 * (1 - (double)nAsk / ChainWalk) + 0.3;
							int nLo, nHi;
							if( !_DrawChange( Rng, an, a2, out nLo, out nHi ) ) continue;
							int nD = Far( a2, nLo, nHi ) - Far( an, nLo, nHi );
							if( nD > 0 && Rng.NextDouble() >= FixedMath.Exp( -nD / fT ) ) continue;
							if( !L.Twice && !_CodedCollOk( L, a2, nLo, nHi ) ) continue;
							nAsk++;
							if( L.Twice ? !_ComboLegal( Mesh, L, a2 ) : !_QuickLegal( L, a2 ) ) continue;
							int[] z = an; an = a2; a2 = z;
							nNow += nD;
							if( nNow < nBest ) { nBest = nNow; Array.Copy( an, anBest, N ); }
						}
						Array.Copy( anBest, an, N );
						_ComboNote( "  chain: list at {0}: {1} places from the known order, {2} after legal changes towards it", L.C.ListStart, nStart, nBest );
						if( _ComboLegal( Mesh, L, an ) ) NewNet();
					}
					if( K.Nets.Count > 0 ) return;
					Array.Copy( an0, an, N );
				}
				NewNet();
				for( int nTry = 0, nMade = 1, nTook = 0; nTry < ChainWalk * 20 && nAsked < ChainWalk && nMade < ChainNets; nTry++ ) {
					// (a list with few legal changes: by what was asked)
					if( nTook >= N * 8 || nAsked >= ChainWalk / ChainNets * nMade ) { nMade++; if( nTook > 0 && _ComboLegal( Mesh, L, an ) ) NewNet(); nTook = 0; }
					int nLo, nHi;
					if( !_DrawChange( Rng, an, a2, out nLo, out nHi ) ) continue;
					if( !L.Twice && !_CodedCollOk( L, a2, nLo, nHi ) ) continue;
					nAsked++;
					if( L.Twice ? !_ComboLegal( Mesh, L, a2 ) : !_QuickLegal( L, a2 ) ) continue;
					int[] z = an; an = a2; a2 = z;
					nTook++;
				}
			} );
			s_nChainWork += (long)nAsked * N * 3;
			nAsked = 0;
			if( s_bOnlyNets ) return "";
			for( int n = 0; n < K.Nets.Count; n++ ) nVars += _NetVars( Mesh, L, K.Nets[n], nSeed * 16 + n, ref nAsked, ref nLegal );
			if( K.Ref == null ) _NetsKept[nKey] = K.Nets;
			return string.Format( "{0}/{1}", nVars, K.Nets.Count );
		}
		static int _NetVars( XbMesh Mesh, _CList L, _Net K, int nSeed, ref int nAskedAll, ref int nLegalAll ) {
			int N = L.N, nAsked = 0, nLegal = 0, nVars = 0;
			int[] B = K.Base, anPlace = new int[N];
			for( int i = 0; i < N; i++ ) anPlace[B[i] / 3] = i;
			K.At = new List<_Var>[N];
			for( int i = 0; i < N; i++ ) K.At[i] = new List<_Var>();
			HashSet<ulong> Seen = new HashSet<ulong>();
			_WithList( Mesh, L, () => {
				Random Rng = new Random( L.C.ListStart * 7919 + N * 31 + nSeed * 15485863 );
				int[] an = (int[])B.Clone(), a2 = new int[N];
				Action<int, int> Take = ( nLo, nHi ) => {
					// (from nLo on, piece by piece: the pieces are closed where as many of the base's triangles are in as out)
					int nFrom = nLo, nMax = -1;
					for( int i = nLo; i <= nHi; i++ ) {
						nMax = Math.Max( nMax, anPlace[an[i] / 3] );
						if( nMax != i ) continue;
						bool bSame = true;
						for( int j = nFrom; j <= i && bSame; j++ ) bSame = an[j] == B[j];
						if( !bSame && i - nFrom < ChainMaxLen && K.At[nFrom].Count < ChainPerPlace ) {
							ulong h = 14695981039346656037UL ^ (ulong)nFrom;
							for( int j = nFrom; j <= i; j++ ) h = (h ^ (ulong)an[j]) * 1099511628211UL;
							if( Seen.Add( h ) ) { _Var v = new _Var { Lo = nFrom, Hi = i, An = new int[i - nFrom + 1] }; Array.Copy( an, nFrom, v.An, 0, v.An.Length ); K.At[nFrom].Add( v ); nVars++; }
						}
						nFrom = i + 1;
					}
				};
				// (every single one first)
				foreach( _Chg g in _LegalChanges( Mesh, L, an ).OrderBy( g => g.Hi - g.Lo ) ) {
					Array.Copy( B, an, N );
					_Apply( an, g );
					Take( g.Lo, g.Hi );
				}
				Array.Copy( B, an, N );
				int nSince = 0, nLo0 = N, nHi0 = -1;
				for( int nTry = 0; nTry < ChainWalk * 20 && nAsked < ChainWalk; nTry++ ) {
					if( nSince >= 12 ) { Array.Copy( B, an, N ); nSince = 0; nLo0 = N; nHi0 = -1; }
					// (after the first change the next ones near it: else it is only two stretches at once)
					int a = nSince == 0 ? Rng.Next( N ) : Math.Max( 0, Math.Min( N - 1, nLo0 - 4 + Rng.Next( nHi0 - nLo0 + 9 ) ) ), nKind = Rng.Next( 6 );
					_Chg g;
					if( nKind == 0 ) g = new _Chg { Kind = 2, A = a, B = 1 + Rng.Next( 2 ), Lo = a, Hi = a };
					else {
						int b = a + (Rng.Next( 2 ) == 0 ? -1 : 1) * (1 + Rng.Next( nKind < 3 ? 4 : nKind < 5 ? 12 : 40 ));
						if( b < 0 || b >= N ) continue;
						g = new _Chg { Kind = nKind % 2, A = a, B = b, Lo = Math.Min( a, b ), Hi = Math.Max( a, b ) };
					}
					Array.Copy( an, a2, N );
					_Apply( a2, g );
					if( !L.Twice && !_CodedCollOk( L, a2, g.Lo, g.Hi ) ) continue;
					nAsked++;
					if( nSince > 0 && Rng.Next( 200 ) == 0 ) nSince = 12;
					if( L.Twice ? !_ComboLegal( Mesh, L, a2 ) : !_QuickLegal( L, a2 ) ) continue;
					nLegal++; nSince++;
					int[] z = an; an = a2; a2 = z;
					nLo0 = Math.Min( nLo0, g.Lo ); nHi0 = Math.Max( nHi0, g.Hi );
					Take( nLo0, nHi0 );
				}
			} );
			nAskedAll += nAsked; nLegalAll += nLegal;
			s_nChainWork += (long)nAsked * N * 3;		// (an order put to the stripper: some three sums a triangle, by the clock on gomdgrunt01 and gowt_rat)
			return nVars;
		}

		// Orders of an undrawn material's triangles that bring its vertices in as now, each collision packet's in the packet's order: drawn at random, the triangle that
		// comes next as it stands the likeliest (gomdgrunt01: three of its 32 bring in no vertex and may stand in many places)...
		static List<int[]> _UndrawnOrders( XbMesh Mesh, _SegCtx x, ApeMaterial m ) {
			ApeSegment Ape = x.Ape;
			int nFirst = (int)m.FirstIndex, N = (int)m.NumIndices / 3;
			HashSet<uint> Seen0 = new HashSet<uint>();
			foreach( ApeMaterial k in _KongMtls( Ape ) ) { if( k == m ) break; for( int i = 0; i < (int)k.NumIndices; i++ ) Seen0.Add( Ape.Indices[(int)k.FirstIndex + i] ); }
			Dictionary<uint, int> SeqAt = new Dictionary<uint, int>();
			for( int i = 0; i < N * 3; i++ ) { uint v = Ape.Indices[nFirst + i]; if( !Seen0.Contains( v ) && !SeqAt.ContainsKey( v ) ) SeqAt[v] = SeqAt.Count; }
			List<int[]> Out = new List<int[]> { Enumerable.Range( 0, N ).ToArray() };
			// (each triangle's packet and its place there, by its corners' places; none where pasm made no collision triangle of it)
			XbSeg Seg = Mesh.Segs[x.Seg];
			if( Seg.BoneMtxCount > 1 ) return Out;
			bool bBone = Mesh.Bones.Count > 0 && Seg.BoneMtxCount == 1 && Seg.BoneMtxIndex[0] < Mesh.Bones.Count;
			Func<Vec3, string> S1 = p => (p.X + 0f).ToString( "R" ) + "," + (p.Y + 0f).ToString( "R" ) + "," + (p.Z + 0f).ToString( "R" );
			Func<IEnumerable<Vec3>, string> Key = P => string.Join( ";", P.Select( S1 ).OrderBy( q => q, StringComparer.Ordinal ) );
			Dictionary<string, List<XbCollTri>> By = Mesh.CollTris.Where( t => t.Seg == x.Seg ).GroupBy( t => Key( t.Idx.Select( i => _VPos( Mesh, t.VB, i ) ) ) ).ToDictionary( g => g.Key, g => g.ToList() );
			long[] anPacket = new long[N];
			int[] anPlace = new int[N];
			for( int t = 0; t < N; t++ ) {
				List<XbCollTri> L;
				anPacket[t] = -1 - t;
				if( !By.TryGetValue( Key( Enumerable.Range( 0, 3 ).Select( k => Ape.Verts[(int)Ape.Indices[nFirst + t * 3 + k]].Pos ).Select( p => bBone ? _PasmToBone( Mesh.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p ) : p ) ), out L ) ) continue;
				if( L.Count > 1 ) return Out;		// (two at one place, a drawn one's among them: not told apart)
				anPacket[t] = ((long)L[0].Tree << 40) | ((long)L[0].Node << 16) | (uint)L[0].Packet;
				anPlace[t] = L[0].Order;
			}
			for( int t = 0; t < N; t++ ) for( int q = t + 1; q < N; q++ ) if( anPacket[q] == anPacket[t] && anPlace[q] < anPlace[t] ) return Out;
			HashSet<ulong> Known = new HashSet<ulong>();
			Random Rng = new Random( N * 7919 + SeqAt.Count );
			for( int nTry = 0; nTry < ChainUndrawn * 4 && Out.Count < ChainUndrawn; nTry++ ) {
				bool[] abUsed = new bool[N];
				int[] an = new int[N];
				int nIn = 0, n = 0;
				double fStay = nTry % 4 == 0 ? 0.5 : nTry % 4 == 1 ? 0.8 : 0.93;
				for( ; n < N; n++ ) {
					List<int> Can = new List<int>();
					HashSet<long> Waits = new HashSet<long>();
					for( int t = 0; t < N; t++ ) {
						if( abUsed[t] || !Waits.Add( anPacket[t] ) ) continue;
						int nNew = nIn; bool bOK = true;
						for( int k = 0; k < 3 && bOK; k++ ) { int q; if( SeqAt.TryGetValue( Ape.Indices[nFirst + t * 3 + k], out q ) && q >= nNew ) { if( q == nNew ) nNew++; else bOK = false; } }
						if( bOK ) Can.Add( t );
					}
					if( Can.Count == 0 ) break;
					int c = Rng.NextDouble() < fStay ? Can[0] : Can[Rng.Next( Can.Count )];
					abUsed[c] = true; an[n] = c;
					for( int k = 0; k < 3; k++ ) { int q; if( SeqAt.TryGetValue( Ape.Indices[nFirst + c * 3 + k], out q ) && q == nIn ) nIn++; }
				}
				if( n < N ) continue;
				ulong h = 14695981039346656037UL;
				foreach( int t in an ) h = (h ^ (ulong)t) * 1099511628211UL;
				if( Known.Add( h ) && !an.SequenceEqual( Out[0] ) ) Out.Add( an );
			}
			return Out;
		}

		struct _S6 { public float X, Y, Z, A, B, C; }
		static ulong _Key6( ref _S6 s ) {
			unchecked {
				ulong h = 14695981039346656037UL;
				h = (h ^ (uint)FBits.Of( s.X )) * 1099511628211UL; h = (h ^ (uint)FBits.Of( s.Y )) * 1099511628211UL; h = (h ^ (uint)FBits.Of( s.Z )) * 1099511628211UL;
				h = (h ^ (uint)FBits.Of( s.A )) * 1099511628211UL; h = (h ^ (uint)FBits.Of( s.B )) * 1099511628211UL; h = (h ^ (uint)FBits.Of( s.C )) * 1099511628211UL;
				return h ^ (h >> 29);
			}
		}
		static void _Add6( ref _S6 s, float[] m, float[] l, int c ) {
			int f = c / 3 * 9, r = c % 3;
			for( int k = 0; k < 3; k++ ) {
				int j = r + k; if( j >= 3 ) j -= 3;
				int i = f + j * 3;
				s.X = (float)(s.X + m[i]); s.Y = (float)(s.Y + m[i + 1]); s.Z = (float)(s.Z + m[i + 2]);
				s.A = (float)(s.A + l[i]); s.B = (float)(s.B + l[i + 1]); s.C = (float)(s.C + l[i + 2]);
			}
		}
		// (the corners of some triangles one after the other, the sum's three numbers and the other sum's of each: what _Add6 adds for them)
		static float[] _Corners6( float[] m, float[] l, int[] an, int nFrom, int nNum ) {
			float[] a = new float[nNum * 18];
			for( int t = 0, n = 0; t < nNum; t++ ) {
				int c = an[nFrom + t], f = c / 3 * 9, r = c % 3;
				for( int k = 0; k < 3; k++, n += 6 ) { int i = f + (r + k) % 3 * 3; a[n] = m[i]; a[n + 1] = m[i + 1]; a[n + 2] = m[i + 2]; a[n + 3] = l[i]; a[n + 4] = l[i + 1]; a[n + 5] = l[i + 2]; }
			}
			return a;
		}
		// Every state of A gone on with by those triangles, into Q (bHold: the other sum too, else it is left at none)...
		static unsafe void _GoOn( _Place A, _Place Q, float[] afC, bool bHold, int nVar, bool bStand ) {
			int nC = afC.Length;
			fixed( float* pC = afC ) {
			int nFour = 0;
			// (four states side by side: each one's additions wait for one another, four ones' do not)
			for( ; nFour + 4 <= A.Count; nFour += 4 ) {
				_S6 s0 = A.S[nFour], s1 = A.S[nFour + 1], s2 = A.S[nFour + 2], s3 = A.S[nFour + 3];
				float x0 = s0.X, y0 = s0.Y, z0 = s0.Z, x1 = s1.X, y1 = s1.Y, z1 = s1.Z, x2 = s2.X, y2 = s2.Y, z2 = s2.Z, x3 = s3.X, y3 = s3.Y, z3 = s3.Z;
				for( float* p = pC, pE = pC + nC; p < pE; p += 6 ) {
					float a = p[0], b = p[1], c = p[2];
					x0 = (float)(x0 + a); y0 = (float)(y0 + b); z0 = (float)(z0 + c); x1 = (float)(x1 + a); y1 = (float)(y1 + b); z1 = (float)(z1 + c);
					x2 = (float)(x2 + a); y2 = (float)(y2 + b); z2 = (float)(z2 + c); x3 = (float)(x3 + a); y3 = (float)(y3 + b); z3 = (float)(z3 + c);
				}
				s0.X = x0; s0.Y = y0; s0.Z = z0; s1.X = x1; s1.Y = y1; s1.Z = z1; s2.X = x2; s2.Y = y2; s2.Z = z2; s3.X = x3; s3.Y = y3; s3.Z = z3;
				if( bHold ) {
					x0 = s0.A; y0 = s0.B; z0 = s0.C; x1 = s1.A; y1 = s1.B; z1 = s1.C; x2 = s2.A; y2 = s2.B; z2 = s2.C; x3 = s3.A; y3 = s3.B; z3 = s3.C;
					for( float* p = pC, pE = pC + nC; p < pE; p += 6 ) {
						float a = p[3], b = p[4], c = p[5];
						x0 = (float)(x0 + a); y0 = (float)(y0 + b); z0 = (float)(z0 + c); x1 = (float)(x1 + a); y1 = (float)(y1 + b); z1 = (float)(z1 + c);
						x2 = (float)(x2 + a); y2 = (float)(y2 + b); z2 = (float)(z2 + c); x3 = (float)(x3 + a); y3 = (float)(y3 + b); z3 = (float)(z3 + c);
					}
					s0.A = x0; s0.B = y0; s0.C = z0; s1.A = x1; s1.B = y1; s1.C = z1; s2.A = x2; s2.B = y2; s2.C = z2; s3.A = x3; s3.B = y3; s3.C = z3;
				} else { s0.A = s0.B = s0.C = 0; s1.A = s1.B = s1.C = 0; s2.A = s2.B = s2.C = 0; s3.A = s3.B = s3.C = 0; }
				Q.Put( ref s0, nFour, nVar, bStand ); Q.Put( ref s1, nFour + 1, nVar, bStand ); Q.Put( ref s2, nFour + 2, nVar, bStand ); Q.Put( ref s3, nFour + 3, nVar, bStand );
			}
			for( int i = nFour; i < A.Count; i++ ) {
				_S6 s = A.S[i];
				float x = s.X, y = s.Y, z = s.Z;
				for( float* p = pC, pE = pC + nC; p < pE; p += 6 ) { x = (float)(x + p[0]); y = (float)(y + p[1]); z = (float)(z + p[2]); }
				s.X = x; s.Y = y; s.Z = z;
				if( bHold ) {
					x = s.A; y = s.B; z = s.C;
					for( float* p = pC, pE = pC + nC; p < pE; p += 6 ) { x = (float)(x + p[3]); y = (float)(y + p[4]); z = (float)(z + p[5]); }
					s.A = x; s.B = y; s.C = z;
				} else s.A = s.B = s.C = 0;
				Q.Put( ref s, i, nVar, bStand );
			}
			}
		}
		// (states at one place, distinct, in the order they were come to; the arrays are used again for other places: hundreds of places a list, each of up to
		// ChainStates * 12 states)
		class _Place {
			public _S6[] S = new _S6[4096]; public int Count;
			public int[] From = new int[4096 * _ChainPar], Var = new int[4096 * _ChainPar];
			ulong[] _anKey = new ulong[4096];
			struct _Cell { public ulong K; public int I; public uint At; }		// (a state's key and index; whose use of the table it is of)
			_Cell[] _aTab = new _Cell[1 << 14];
			uint _nAt = 1;
			int _nShift = 64 - 14;
			static Stack<_Place> _Pool = new Stack<_Place>();
			public static _Place New() { return _Pool.Count > 0 ? _Pool.Pop() : new _Place(); }
			public static void Free( ref _Place P ) {
				if( P == null ) return;
				P.Count = 0;
				if( ++P._nAt == 0 ) { Array.Clear( P._aTab, 0, P._aTab.Length ); P._nAt = 1; }
				if( _Pool.Count < 64 ) _Pool.Push( P );
				P = null;
			}
			int _Find( ulong k ) {
				_Cell[] T = _aTab;
				int n = (int)((k * 11400714819323198485UL) >> _nShift), nMask = T.Length - 1;
				while( T[n].At == _nAt && T[n].K != k ) n = (n + 1) & nMask;
				return n;
			}
			public void Put( ref _S6 s, int nFrom, int nVar, bool bStand = false ) {
				ulong k = _Key6( ref s );
				int n = _Find( k ), i = _aTab[n].At == _nAt ? _aTab[n].I : -1;
				if( i < 0 ) {
					if( Count >= ChainStates * 12 && !bStand ) return;		// (bStand: the triangle as it stands, always let in)
					if( Count == S.Length ) {
						int nNew = Count * 2;
						Array.Resize( ref S, nNew ); Array.Resize( ref _anKey, nNew ); Array.Resize( ref From, nNew * _ChainPar ); Array.Resize( ref Var, nNew * _ChainPar );
					}
					i = Count++;
					S[i] = s; _anKey[i] = k; _aTab[n].K = k; _aTab[n].I = i; _aTab[n].At = _nAt;
					From[i * _ChainPar] = nFrom; Var[i * _ChainPar] = nVar;
					for( int j = 1; j < _ChainPar; j++ ) { From[i * _ChainPar + j] = -1; Var[i * _ChainPar + j] = 0; }
					if( Count * 2 > _aTab.Length ) {
						_aTab = new _Cell[_aTab.Length * 4]; _nShift -= 2;
						for( int q = 0; q < Count; q++ ) { int m = _Find( _anKey[q] ); _aTab[m].K = _anKey[q]; _aTab[m].I = q; _aTab[m].At = _nAt; }
					}
					return;
				}
				for( int j = 1; j < _ChainPar; j++ ) if( From[i * _ChainPar + j] < 0 ) { From[i * _ChainPar + j] = nFrom; Var[i * _ChainPar + j] = nVar; return; }
			}
			public int[] FromCopy() { int[] a = new int[Count * _ChainPar]; Array.Copy( From, a, a.Length ); return a; }
			public int[] VarCopy() { int[] a = new int[Count * _ChainPar]; Array.Copy( Var, a, a.Length ); return a; }
			// (a distance as a number that sorts as OrderBy would: what is none first)
			static ulong _Sort( double f ) { return double.IsNaN( f ) ? 0 : (ulong)BitConverter.DoubleToInt64Bits( f + 0.0 ) + 1; }
			static ulong[] _k1 = new ulong[0], _k2 = new ulong[0];
			static bool _Less( int a, int b ) { return _k1[a] != _k1[b] ? _k1[a] < _k1[b] : _k2[a] != _k2[b] ? _k2[a] < _k2[b] : a < b; }
			// (the first m of an[0..n) by _k1, then _k2, then their number, put in that order at its front)
			static void _First( int[] an, int n, int m ) {
				if( m > n ) m = n;
				int lo = 0, hi = n - 1;
				while( lo < hi && m > 0 && m < n ) {
					int x = an[(lo + hi) >> 1], i = lo, j = hi;
					while( i <= j ) {
						while( _Less( an[i], x ) ) i++;
						while( _Less( x, an[j] ) ) j--;
						if( i <= j ) { int t = an[i]; an[i] = an[j]; an[j] = t; i++; j--; }
					}
					if( m - 1 <= j ) hi = j; else if( m - 1 >= i ) lo = i; else break;
				}
				_SortRun( an, 0, m - 1 );
			}
			static void _SortRun( int[] an, int lo, int hi ) {
				while( lo < hi ) {
					if( hi - lo < 16 ) {
						for( int a = lo + 1; a <= hi; a++ ) { int x0 = an[a], q = a - 1; while( q >= lo && _Less( x0, an[q] ) ) { an[q + 1] = an[q]; q--; } an[q + 1] = x0; }
						return;
					}
					int x = an[(lo + hi) >> 1], i = lo, j = hi;
					while( i <= j ) {
						while( _Less( an[i], x ) ) i++;
						while( _Less( x, an[j] ) ) j--;
						if( i <= j ) { int t = an[i]; an[i] = an[j]; an[j] = t; i++; j--; }
					}
					if( j - lo < hi - i ) { _SortRun( an, lo, j ); lo = i; } else { _SortRun( an, i, hi ); hi = j; }
				}
			}
			// (the nearest half and a drawn half where they are too many)
			// (nOwn: the sum of the lists as they stand, which stays whatever its distance: a list far from its target else loses the one way that is known to be right)
			public void Cut( Func<_S6, double> Off, ulong nOwn, Func<_S6, double> Other = null ) {
				if( Count <= ChainStates ) return;
				if( _k1.Length < Count ) { _k1 = new ulong[S.Length]; _k2 = new ulong[S.Length]; }
				int nCellOwn = _Find( nOwn ), nAtOwn = _aTab[nCellOwn].At == _nAt ? _aTab[nCellOwn].I : -1;
				int[] an = new int[Count], K = new int[ChainStates / 2 + ChainStates / 2];
				ulong[] anOff = new ulong[Count];
				for( int i = 0; i < Count; i++ ) { an[i] = i; _k1[i] = anOff[i] = _Sort( Off( S[i] ) ); _k2[i] = 0; }
				int nK = 0, nLeft = Count, nTake = Other != null ? ChainStates / 4 : ChainStates / 2;
				bool bOwn = false;
				for( int nWay = 0; nWay < 3; nWay++ ) {
					// (Other: how far the list's own other sum is.  It must come out exact, and among thousands of sums near the target those that keep it would be crowded out:
					// a quarter of the places are theirs, of the nearest to the target; then the drawn half)
					if( nWay == 1 ) { if( Other == null ) continue; for( int i = 0; i < nLeft; i++ ) { int q = an[i]; _k1[q] = _Sort( Other( S[q] ) ); _k2[q] = anOff[q]; } }
					if( nWay == 2 ) { nTake = ChainStates / 2; for( int i = 0; i < nLeft; i++ ) { int q = an[i]; _k1[q] = _anKey[q] * 11400714819323198485UL; _k2[q] = anOff[q]; } }
					int m = Math.Min( nTake, nLeft );
					_First( an, nLeft, m );
					for( int i = 0; i < m; i++ ) { K[nK++] = an[i]; if( an[i] == nAtOwn ) bOwn = true; }
					nLeft -= m;
					Array.Copy( an, m, an, 0, nLeft );
				}
				if( nAtOwn >= 0 && !bOwn ) K[nK - 1] = nAtOwn;
				_S6[] S2 = new _S6[nK]; int[] F2 = new int[nK * _ChainPar], V2 = new int[nK * _ChainPar];
				for( int i = 0; i < nK; i++ ) { S2[i] = S[K[i]]; for( int j = 0; j < _ChainPar; j++ ) { F2[i * _ChainPar + j] = From[K[i] * _ChainPar + j]; V2[i * _ChainPar + j] = Var[K[i] * _ChainPar + j]; } }
				Array.Copy( S2, S, nK ); Array.Copy( F2, From, F2.Length ); Array.Copy( V2, Var, V2.Length );
				Count = nK;		// (the table is of the states before: nothing is put in after a cut)
			}
		}


		// The chain gone through.  w: the sum it is for (0 the segment's, 1 the material's).  Its ends the nearest first, those under nWas steps off that have legal
		// orders: handed to Take (an order for each link's list) until it says true, and those given back; else the first of them, null where there is
		// none.  nBest: the steps off of what is given back, or of the nearest sum...
		static List<int[]> _ChainRun( XbMesh Mesh, List<_Link> Chain, int w, float fMul, float[] afWant, long nWas, Func<List<int[]>, long, bool> Take, out long nBest ) {
			// (the sums with the lists as they stand: a state's distance is how far its sum has moved against them, compared with how far it must)
			_S6 b0 = new _S6();
			double[] afMax = new double[3];
			List<_S6> Base = new List<_S6>();		// (each list's start)
			Func<_CList, int[], _S6, _S6[]> Path = ( L, an, s ) => {
				_S6[] a = new _S6[L.N + 1];
				s.A = L.Start[1 - w][0]; s.B = L.Start[1 - w][1]; s.C = L.Start[1 - w][2];
				a[0] = s;
				for( int t = 0; t < L.N; t++ ) { _Add6( ref s, L.Pos[w], L.Pos[1 - w], an[t] ); a[t + 1] = s; }
				return a;
			};
			foreach( _Link K in Chain ) {
				Base.Add( b0 );
				if( K.L == null ) { _S6 t = b0; for( int i = 0; i < K.Fix.Length; i += 3 ) { t.X = (float)(t.X + K.Fix[i]); t.Y = (float)(t.Y + K.Fix[i + 1]); t.Z = (float)(t.Z + K.Fix[i + 2]); } b0 = t; continue; }
				_S6[] a = Path( K.L, K.Nets[0].Base, b0 );
				foreach( _S6 q in a ) { afMax[0] = Math.Max( afMax[0], Math.Abs( q.X ) ); afMax[1] = Math.Max( afMax[1], Math.Abs( q.Y ) ); afMax[2] = Math.Max( afMax[2], Math.Abs( q.Z ) ); }
				b0 = a[K.L.N];
			}
			Func<double, double> Ulp = v => { v = Math.Abs( v ); return v < 1e-30 ? 1e-37 : FixedMath.Pow( 2, Math.Floor( FixedMath.Log2( v ) ) - 23 ); };
			double[] afD = { afWant[0] / (double)fMul - b0.X, afWant[1] / (double)fMul - b0.Y, afWant[2] / (double)fMul - b0.Z };
			double[] afU = { Ulp( afMax[0] ), Ulp( afMax[1] ), Ulp( afMax[2] ) };		// (about zero a step of the sum's own means nothing: the steps it was summed in)
			Func<float, float, float, long[]> OffEnd = ( x, y, z ) => new[] { Math.Abs( _FStepsL( (float)(x * fMul), afWant[0] ) ), Math.Abs( _FStepsL( (float)(y * fMul), afWant[1] ) ), Math.Abs( _FStepsL( (float)(z * fMul), afWant[2] ) ) };
			_Place P0 = _Place.New();
			{ _S6 s = new _S6(); P0.Put( ref s, -1, 0 ); }
			for( int c = 0; c < Chain.Count; c++ ) {
				_Link K = Chain[c];
				if( K.L == null ) {
					_Place Q = _Place.New();
					_S6 e = c + 1 < Base.Count ? Base[c + 1] : b0;
					e.A = e.B = e.C = 0;
					Func<_S6, double> Off = s => Math.Abs( (double)s.X - e.X - afD[0] ) / afU[0] + Math.Abs( (double)s.Y - e.Y - afD[1] ) / afU[1] + Math.Abs( (double)s.Z - e.Z - afD[2] ) / afU[2];
					for( int o = 0; o < (K.Orders == null ? 1 : K.Orders.Count); o++ ) for( int i = 0; i < P0.Count; i++ ) {
						_S6 s = P0.S[i];
						if( K.Orders == null ) for( int k = 0; k < K.Fix.Length; k += 3 ) { s.X = (float)(s.X + K.Fix[k]); s.Y = (float)(s.Y + K.Fix[k + 1]); s.Z = (float)(s.Z + K.Fix[k + 2]); }
						else foreach( int t in K.Orders[o] ) for( int k = t * 9; k < t * 9 + 9; k += 3 ) { s.X = (float)(s.X + K.Fix[k]); s.Y = (float)(s.Y + K.Fix[k + 1]); s.Z = (float)(s.Z + K.Fix[k + 2]); }
						Q.Put( ref s, i, o );
					}
					if( K.Orders != null ) _ComboNote( "  chain: undrawn material of {0} triangles, {1} orders: {2} sums go on", K.Fix.Length / 9, K.Orders.Count, Q.Count );
					Q.Cut( Off, _Key6( ref e ) );
					K.EndOf = Q.FromCopy(); K.EndNet = Q.VarCopy();
					_Place.Free( ref P0 );
					P0 = Q;
					continue;
				}
				_CList L = K.L;
				int N = L.N;
				float[] m = L.Pos[w], l = L.Pos[1 - w];
				float[] afT = new float[3];
				_Place R = _Place.New();
				List<int> RNet = new List<int>();
				Dictionary<ulong, bool> Right = new Dictionary<ulong, bool>();
				_S6 Own = Path( L, K.Nets[0].Base, Base[c] )[N];
				int nEndsHere = 0;
				for( int nNet = 0; nNet < K.Nets.Count; nNet++ ) {
					_Net T = K.Nets[nNet];
					_S6[] B = Path( L, T.Base, Base[c] );
					_Place[] aP = new _Place[N + 1];
					T.From = new int[N + 1][]; T.Var = new int[N + 1][];
					aP[0] = _Place.New();
					for( int i = 0; i < P0.Count; i++ ) { _S6 s = P0.S[i]; s.A = L.Start[1 - w][0]; s.B = L.Start[1 - w][1]; s.C = L.Start[1 - w][2]; aP[0].Put( ref s, i, 0 ); }
					// (how far the sum must move against this order's, and the list's other sum)
					double[] afM = { afD[0] + Own.X - B[N].X, afD[1] + Own.Y - B[N].Y, afD[2] + Own.Z - B[N].Z }, afL = new double[3], afLU = { 1, 1, 1 };
					if( K.Hold ) {
						_SumIs( L, 1 - w, T.Base, afT );
						for( int j = 0; j < 3; j++ ) {
							double f = L.Want[1 - w][j] / (double)L.Mul[1 - w];
							afL[j] = (float)(afT[j] * L.Mul[1 - w]) == L.Want[1 - w][j] ? 0 : f - afT[j];
							afLU[j] = Ulp( B.Max( q => Math.Abs( (double)(j == 0 ? q.A : j == 1 ? q.B : q.C) ) ) );
						}
					}
					for( int p = 0; p <= N; p++ ) {
						_Place A = aP[p] ?? (aP[p] = _Place.New());
						_S6 b = B[p], own = b;
						if( !K.Hold ) { own.A = p == 0 ? L.Start[1 - w][0] : 0; own.B = p == 0 ? L.Start[1 - w][1] : 0; own.C = p == 0 ? L.Start[1 - w][2] : 0; }
						A.Cut( s => {
							double f = Math.Abs( (double)s.X - b.X - afM[0] ) / afU[0] + Math.Abs( (double)s.Y - b.Y - afM[1] ) / afU[1] + Math.Abs( (double)s.Z - b.Z - afM[2] ) / afU[2];
							if( K.Hold ) f += Math.Abs( (double)s.A - b.A - afL[0] ) / afLU[0] + Math.Abs( (double)s.B - b.B - afL[1] ) / afLU[1] + Math.Abs( (double)s.C - b.C - afL[2] ) / afLU[2];
							return f;
						}, _Key6( ref own ), K.Hold ? s => Math.Abs( (double)s.A - b.A - afL[0] ) / afLU[0] + Math.Abs( (double)s.B - b.B - afL[1] ) / afLU[1] + Math.Abs( (double)s.C - b.C - afL[2] ) / afLU[2] : (Func<_S6, double>)null );
						T.From[p] = A.FromCopy(); T.Var[p] = A.VarCopy();
						if( p == N ) break;
						if( aP[p + 1] == null ) aP[p + 1] = _Place.New();
						s_nChainWork += A.Count;
						foreach( _Var V in T.At[p] ) s_nChainWork += (long)A.Count * V.An.Length;
						_GoOn( A, aP[p + 1], _Corners6( m, l, T.Base, p, 1 ), K.Hold, 0, true );
						for( int v = 0; v < T.At[p].Count; v++ ) {
							_Var V = T.At[p][v];
							_Place Q = aP[V.Hi + 1] ?? (aP[V.Hi + 1] = _Place.New());
							_GoOn( A, Q, _Corners6( m, l, V.An, 0, V.An.Length ), K.Hold, p * ChainPerPlace + v + 1, false );
						}
						_Place.Free( ref aP[p] );
					}
					// (at its end: those with the other sum right, and of them the sum that goes on alone)
					_Place End = aP[N];
					nEndsHere += End.Count;
					for( int i = 0; i < End.Count; i++ ) {
						_S6 s = End.S[i];
						if( K.Hold ) {
							ulong k = _SumKey( s.A, s.B, s.C );
							bool bOK;
							if( !Right.TryGetValue( k, out bOK ) ) {
								afT[0] = s.A; afT[1] = s.B; afT[2] = s.C;
								_Add( afT, L.After[1 - w] );
								Right[k] = bOK = (float)(afT[0] * L.Mul[1 - w]) == L.Want[1 - w][0] && (float)(afT[1] * L.Mul[1 - w]) == L.Want[1 - w][1] && (float)(afT[2] * L.Mul[1 - w]) == L.Want[1 - w][2];
							}
							if( !bOK ) continue;
						}
						s.A = s.B = s.C = 0;
						R.Put( ref s, i, nNet );
					}
					_Place.Free( ref aP[N] );
				}
				_ComboNote( "  chain: list at {0}: {1} sums at its end, {2} go on", L.C.ListStart, nEndsHere, R.Count );
				K.EndOf = R.FromCopy(); K.EndNet = R.VarCopy();
				_Place.Free( ref P0 );
				P0 = R;
				nBest = long.MaxValue;
				if( P0.Count == 0 ) return null;
			}
			List<KeyValuePair<long, int>> Ends = Enumerable.Range( 0, P0.Count ).Select( i => new KeyValuePair<long, int>( OffEnd( P0.S[i].X, P0.S[i].Y, P0.S[i].Z ).Sum(), i ) ).OrderBy( q => q.Key ).ThenBy( q => q.Value ).ToList();
			nBest = Ends[0].Key;
#if LMTOOLS
			if( _ComboDiag ) Console.WriteLine( "  combo:   chain: {0} sums, nearest: {1}", Ends.Count, string.Join( "; ", Ends.Take( 10 ).Select( q => string.Join( " ", OffEnd( P0.S[q.Value].X, P0.S[q.Value].Y, P0.S[q.Value].Z ) ) ) ) );
#endif
			// (back from the ends, a list at a time: of the ways a sum was come to, one that is legal whole)
			int nEnds = 0;
			List<int[]> First = null;
			long nFirst = nBest;
			foreach( var q in Ends.SelectMany( e => Enumerable.Range( 0, e.Key > 0 && e.Key <= ChainTol && Mesh.Bones.Count > 0 ? ChainWays : 1 ).Select( v => new { e.Key, e.Value, Way = v } ) ) ) {
				if( q.Key >= nWas || nEnds++ >= ChainHits ) break;
				List<int[]> R = new List<int[]>();
				int nAt = q.Value;
				bool bOK = true;
				for( int c = Chain.Count - 1; c >= 0 && bOK; c-- ) {
					_Link K = Chain[c];
					if( K.L == null ) { R.Add( K.Orders != null && K.EndNet[nAt * _ChainPar] > 0 ? K.Orders[K.EndNet[nAt * _ChainPar]] : null ); nAt = K.EndOf[nAt * _ChainPar]; continue; }
					int[] anGot = null;
					int nNext = -1, nEnd = nAt, nAsk = 0, nOK = 0;
					_WithList( Mesh, K.L, () => {
						Random Rng = new Random( nEnd * 31 + K.L.N + q.Way * 7919 );
						HashSet<ulong> Asked = new HashSet<ulong>();
						for( int nTry = q.Way; nTry < ChainPaths + q.Way && anGot == null; nTry++ ) {
							int[] an = new int[K.L.N];
							int nPar = 0;
							if( nTry > 0 ) { nPar = Rng.Next( _ChainPar ); if( K.EndOf[nEnd * _ChainPar + nPar] < 0 ) nPar = 0; }
							int s = K.EndOf[nEnd * _ChainPar + nPar], p = K.L.N;
							_Net T = K.Nets[K.EndNet[nEnd * _ChainPar + nPar]];
							while( p > 0 ) {
								// (the places' states were cut after they were come to: From and Var are of those kept)
								int j = 0;
								if( nTry > 0 && Rng.Next( 3 ) > 0 ) { j = Rng.Next( _ChainPar ); if( T.From[p][s * _ChainPar + j] < 0 ) j = 0; }
								int v = T.Var[p][s * _ChainPar + j], nFrom = T.From[p][s * _ChainPar + j];
								if( v == 0 ) { p--; an[p] = T.Base[p]; }
								else {
									_Var V = T.At[(v - 1) / ChainPerPlace][(v - 1) % ChainPerPlace];
									Array.Copy( V.An, 0, an, V.Lo, V.An.Length );
									p = V.Lo;
								}
								s = nFrom;
							}
							ulong h = 14695981039346656037UL;
							foreach( int t in an ) h = (h ^ (ulong)t) * 1099511628211UL;
							if( !Asked.Add( h ) ) continue;
							nAsk++;
							if( !_ComboLegal( Mesh, K.L, an ) || !StripOrder.IndicesRight( _Decode( K.L, an ) ) ) continue;
							nOK++;
							anGot = an; nNext = T.From[0][s * _ChainPar];
						}
					} );
					if( anGot == null ) { _ComboNote( "  chain: end {0} steps off, list at {1}: none of {2} ways legal", q.Key, K.L.C.ListStart, nAsk ); bOK = false; break; }
					R.Add( anGot ); nAt = nNext;
				}
				if( !bOK ) continue;
				R.Reverse();
				if( Take( R, q.Key ) ) { nBest = q.Key; return R; }
				if( First == null ) { First = R; nFirst = q.Key; }
			}
			nBest = nFirst;
			return First;
		}
		// What is still off: each segment (or material) by its lists' chain, from the nearest order of the round before where none has the sum.  True: something put right...
		static bool _ChainPass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
			bool bAny = false;
			_NetsKept.Clear(); s_nChainWork = 0;
#if LMTOOLS
			// (lab, UNPASM_CHAINDUMP=<folder>: every list as a text: its faces as they stand by the VB's vertices, their places, packets, and the average wanted)
			if( Environment.GetEnvironmentVariable( "UNPASM_CHAINDUMP" ) != null ) {
				foreach( _SegCtx x in Ctxs ) foreach( _Redo q in x.Redos ) {
					_CList L = _MakeCList( Mesh, x, q );
					if( L == null ) continue;
					List<string> Out = new List<string>();
					_WithList( Mesh, L, () => Out.Add( "lo " + StripOrder.LastLo ) );
					Out.Add( "want " + string.Join( " ", L.Want[1].Select( v => v.ToString( "R" ) ) ) + " mul " + L.Mul[1].ToString( "R" ) );
					for( int t = 0; t < L.N; t++ ) Out.Add( string.Join( " ", L.O0[t] ) + " " + string.Join( " ", Enumerable.Range( t * 9, 9 ).Select( i => L.Pos[1][i].ToString( "R" ) ) ) + " " + (L.Info[t] == null ? "-1 -1 -1" : string.Join( " ", L.Info[t] )) );
					System.IO.File.WriteAllLines( System.IO.Path.Combine( Environment.GetEnvironmentVariable( "UNPASM_CHAINDUMP" ), Mesh.Name.Replace( ' ', '_' ) + "_" + L.C.ListStart + ".txt" ), Out );
				}
				return false;
			}
			// (lab, UNPASM_CHAINTO=1: every list only taken as near to UNPASM_CHAINREF's order as legal changes bring it, and written so)
			if( Environment.GetEnvironmentVariable( "UNPASM_CHAINTO" ) != null ) {
				foreach( _SegCtx x in Ctxs ) foreach( _Redo q in x.Redos ) {
					_CList L = _MakeCList( Mesh, x, q );
					if( L == null ) continue;
					_Link K = new _Link { L = L, Ref = _RefOf( Mesh, L ) };
					if( K.Ref == null ) continue;
					s_bOnlyNets = true;
					_ChainVars( Mesh, K, 0 );
					s_bOnlyNets = false;
					int[] anAt = new int[L.N];
					for( int i = 0; i < L.N; i++ ) anAt[K.Ref[i] / 3] = i;
					Func<int[], int> Far = o => Enumerable.Range( 0, L.N ).Sum( i => Math.Abs( i - anAt[o[i] / 3] ) + (o[i] == K.Ref[anAt[o[i] / 3]] ? 0 : 2) );
					if( K.Nets.Count == 0 ) continue;
					int[] an = K.Nets.OrderBy( n => Far( n.Base ) ).First().Base;
					Console.WriteLine( "  chainto: {0} seg {1} list at {2}: {3} from it{4}", Mesh.Name, x.Seg, L.C.ListStart, Far( an ), _WriteCombo( Mesh, L, an ) ? "" : ", not written" );
				}
				return false;
			}
#endif
			List<KeyValuePair<_SegCtx, XbMaterial>> Do = Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => new KeyValuePair<_SegCtx, XbMaterial>( x, null ) ).ToList();
			Do.AddRange( Mesh.Materials.Where( m => m.Clusters.Count > 0 ).Select( m => new KeyValuePair<_SegCtx, XbMaterial>( null, m ) ) );
			foreach( var kv in Do ) {
				if( kv.Key != null ? !_SphereOff( Mesh, kv.Key ) : !_MtlOff( Mesh, kv.Value ) ) continue;
				bool bOnlyFree = false;
#if LMTOOLS
				bOnlyFree = kv.Key != null && Environment.GetEnvironmentVariable( "UNPASM_CHAINFREE" ) != null;		// (lab: a segment's materials free at once)
#endif
				// (a mesh of one list that others were made from the same model with: Sisters.cs)
				if( kv.Value != null && kv.Value.Clusters.Count == 1 ) {
					_CList L = Ctxs.SelectMany( x => x.Redos.Where( r => r.Cluster == kv.Value.Clusters[0] ).Select( r => _MakeCList( Mesh, x, r ) ) ).FirstOrDefault();
					int[] an = L == null ? null : _SisterOrder( Mesh, L );
					if( an != null && _WriteCombo( Mesh, L, an ) ) { SistersUsed++; bAny = true; continue; }
				}
				#if LMTOOLS
				if( kv.Key != null && Environment.GetEnvironmentVariable( "UNPASM_CHAINPLACEFIRST" ) != null && _ChainPlacePass( Mesh, f, Ctxs, kv.Key ) ) { bAny = true; continue; }		// (lab)
#endif
				// (one round with the materials as they stand, one in each of their other orders, which use the same orders of the lists' stretches; then the rounds left; then free)
				if( kv.Key == null ? _ChainOne( Mesh, f, Ctxs, null, kv.Value, false, 0, ChainRounds )
					: (!bOnlyFree && (_ChainOne( Mesh, f, Ctxs, kv.Key, null, false, 0, 1 ) || _ChainPlacePass( Mesh, f, Ctxs, kv.Key ) || _ChainOne( Mesh, f, Ctxs, kv.Key, null, false, 1, ChainRounds )))
					|| _ChainOne( Mesh, f, Ctxs, kv.Key, null, true, 0, ChainRounds ) ) { bAny = true; ChainsFixed++; }
			}
			return bAny;
		}
		// (the segment's materials in the other orders that the vertices' numbers and the collision data allow, the segment asked again in each)
		static bool _ChainPlacePass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, _SegCtx X ) {
			Func<List<List<ApeMaterial>>> Make;
			List<List<ApeMaterial>> Orders = _MtlPlaces.TryGetValue( X.Ape, out Make ) ? Make() : null;
			if( Orders == null || Orders.Count < 2 ) { _ComboNote( "{0} seg {1}: its materials have one order", Mesh.Name, X.Seg ); return false; }
			List<ApeMaterial> Was = X.Ape.Materials.ToList();
			Action<List<ApeMaterial>> Put = L => { X.Ape.Materials.Clear(); X.Ape.Materials.AddRange( L ); };
			Func<string> Key = () => string.Join( " ", _KongMtls( X.Ape ).Select( m => Was.IndexOf( m ) ) );
			HashSet<string> Known = new HashSet<string> { Key() };
			int nAsked = 0, nAlike;
			_MtlAlike.TryGetValue( X.Ape, out nAlike );
			// (the sum each gives with the lists as they are: a list's own order moves it by a few of the running sum's steps, a material's place by more.  Half of
			// those asked from the orders alike in every LOD, the nearest first, then the nearest of the others)
			List<KeyValuePair<double, List<ApeMaterial>>>[] aBy = { new List<KeyValuePair<double, List<ApeMaterial>>>(), new List<KeyValuePair<double, List<ApeMaterial>>>() };
			for( int i = 0; i < Orders.Count; i++ ) {
				List<ApeMaterial> O = Orders[i];
				// (materials put in since stay where they are)
				Queue<ApeMaterial> Q = new Queue<ApeMaterial>( O.Where( m => Was.Contains( m ) ) );
				Put( Was.Select( m => O.Contains( m ) ? Q.Dequeue() : m ).ToList() );
				if( !Known.Add( Key() ) ) continue;
				aBy[i < nAlike ? 0 : 1].Add( new KeyValuePair<double, List<ApeMaterial>>( _SegSumSteps( Mesh, X.Seg, X.Ape ).Sum( v => FixedMath.Log2( 1 + Math.Abs( (double)v ) ) ), X.Ape.Materials.ToList() ) );
			}
			Put( Was );
			foreach( var kvO in aBy[0].OrderBy( q => q.Key ).Take( aBy[1].Count > 0 ? ChainPlaces * 2 / 3 : ChainPlaces ).Concat( aBy[1].OrderBy( q => q.Key ) ).ToList() ) {
				if( nAsked >= ChainPlaces ) break;
				Put( kvO.Value );
				string sKey = Key() + string.Format( " ({0:F1} off)", kvO.Key );
				if( !_CutsHold( Mesh, X ) ) { Put( Was ); continue; }
				nAsked++;
				bool bDone = !_SphereOff( Mesh, X ) || _ChainOne( Mesh, f, Ctxs, X, null, false, 0, 1 );
				_ComboNote( "{0} seg {1}: its materials in the order {2}: {3}", Mesh.Name, X.Seg, sKey, bDone ? "right" : "not right" );
				if( bDone ) return true;
				Put( Was );
			}
			_ComboNote( "{0} seg {1}: {2} orders of its materials hold ({3} alike in every LOD), {4} others asked", Mesh.Name, X.Seg, Orders.Count, nAlike, nAsked );
			return false;
		}
		// (one of them, X or M.  bFree: the materials of X's lists that have others elsewhere not held, but put right by those others after)
		static bool _ChainOne( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, _SegCtx X, XbMaterial M, bool bFree, int nFrom, int nTo, bool bOwed = false ) {
			string sName = (X != null ? "seg " + X.Seg : "material " + Mesh.Materials.IndexOf( M )) + (bFree ? " (its materials free)" : "");
			int w = X != null ? 0 : 1;
			uint[][] aIdx = Ctxs.Select( x => x.Ape.Indices.ToArray() ).ToArray();
			Vec3[][] Pos0 = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
			Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
			Action PutPos = () => { for( int s = 0; s < Pos0.Length; s++ ) for( int i = 0; i < Pos0[s].Length; i++ ) f.Segments[s].Verts[i].Pos = Pos0[s][i]; };
			List<XbMaterial> Had = Mesh.Materials.Where( m => m.Clusters.Count > 0 && _MtlSumRight( Mesh, m, null, null ) == 1 ).ToList();
			List<XbMaterial> Loose = new List<XbMaterial>();
			if( bFree ) {
				Loose = Had.Where( m => m.Clusters.Count > 1 && m.Clusters.Count( c => X.Redos.Any( q => q.Cluster == c ) ) > 0 && m.Clusters.Any( c => c.Seg != X.Seg ) ).ToList();
				if( Loose.Count == 0 ) return false;
				Had.RemoveAll( m => Loose.Contains( m ) );
			}
			List<_SegCtx> HadSeg = Ctxs.Where( x => _SegSumRight( Mesh, x.Seg, x.Ape ) ).ToList(), OnSeg = Ctxs.Where( x => !_SphereOff( Mesh, x ) ).ToList();
			bool bDone = false;
			long nWas = long.MaxValue;
			// (a segment whose materials can be let go: two rounds with them held, then its materials' places, then free; free from half as many orders of each list again, and all rounds)
			bool bCanFree = X != null && !bFree && X.Redos.Any( q => Mesh.Materials.Any( m => m.Clusters.Contains( q.Cluster ) && m.Clusters.Any( c => c.Seg != X.Seg ) ) );
			int nNetsWas = ChainNets;
			for( int nRound = nFrom; nRound < (bCanFree ? Math.Min( 2, nTo ) : nTo) && !bDone; nRound++ ) {
				// (bOwed: a material let go for a segment that has come right, which is only kept if they all are given again: its first round is begun past the
				// limit too.  grdzzobby01 in a plain run: segment 23 right at 29 billion, material 0 at 41.9, and material 1, some 5 more, was not begun)
				if( ChainWork > 0 && s_nChainWork / 1000 > ChainWork && !(bOwed && nRound == 0) ) { _ComboNote( "{0} {1}: no more rounds, {2} million triangles summed", Mesh.Name, sName, s_nChainWork / 1000000 ); break; }
				uint[][] aNow = Ctxs.Select( x => x.Ape.Indices.ToArray() ).ToArray();
				Dictionary<XbCluster, List<int[]>> NowFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
				List<_Link> Chain = new List<_Link>();
				string sVars = "";
				float fMul; float[] afWant;
				List<_CList> Ls = Ctxs.Where( x => X == null || x == X ).SelectMany( x => x.Redos.Where( r => M == null || M.Clusters.Contains( r.Cluster ) ).Select( r => _MakeCList( Mesh, x, r ) ) ).Where( L => L != null ).ToList();
				if( Ls.Count == 0 ) break;
				if( X != null ) {
					fMul = Ls[0].Mul[0]; afWant = Ls[0].Want[0];
					foreach( ApeMaterial m in _KongMtls( X.Ape ) ) {
						_CList L = Ls.FirstOrDefault( l => l.R.Mtl == m );
						if( L == null ) { List<Vec3> Fix = new List<Vec3>(); _MtlCorners( X.Ape, m, Fix ); Chain.Add( new _Link { Fix = _Flat( Fix ), Undrawn = m, Orders = ChainUndrawn > 1 && (m.Flags & 0x01) != 0 && m.NumIndices >= 6 && !(m.Layers.Count > 0 && m.Layers[0].TwoSided != 0) ? _UndrawnOrders( Mesh, X, m ) : null } ); continue; }
						int nM = _MtlSumRight( Mesh, L.M, null, null );
						Chain.Add( new _Link { L = L, Hold = !Loose.Contains( L.M ) && (nM == 1 || (nM == 0 && L.M.Clusters.Count == 1)) } );
					}
				} else {
					fMul = Ls[0].Mul[1]; afWant = Ls[0].Want[1];
					if( fMul == 0 ) break;
					foreach( XbCluster c in M.Clusters ) {
						_CList L = Ls.FirstOrDefault( l => l.C == c );
						if( L == null ) { Chain.Add( new _Link { Fix = _Flat( _KnownOrder( Mesh, c ).SelectMany( t => t ).Select( i => _VPos( Mesh, c.VB, i ) ).ToList() ) } ); continue; }
						Chain.Add( new _Link { L = L, Hold = HadSeg.Contains( L.X ) } );
					}
				}
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_CHAINREF" ) != null ) foreach( _Link K in Chain ) if( K.L != null ) K.Ref = _RefOf( Mesh, K.L );
#endif
				if( bFree ) ChainNets = nNetsWas * 3 / 2;
				_Link None = null;
				try { foreach( _Link K in Chain ) if( K.L != null && None == null ) { sVars += " " + _ChainVars( Mesh, K, nRound + (bFree ? 8 : 0) ); if( K.Nets.Count == 0 ) None = K; } } finally { ChainNets = nNetsWas; }
				// (a list with no legal order as it stands, one left unsolved mostly: none to begin from; the sum is left as it is)
				if( None != null ) { _ComboNote( "{0} {1}: left, its list at {2} has no legal order as it stands", Mesh.Name, sName, None.L.C.ListStart ); break; }
				long nBest;
				bool bPos = X != null && Mesh.Bones.Count > 0;
				Action Back = () => {
					PutPos();
					for( int i = 0; i < Ctxs.Count; i++ ) for( int k = 0; k < aNow[i].Length; k++ ) Ctxs[i].Ape.Indices[k] = aNow[i][k];
					_FinalOrder = new Dictionary<XbCluster, List<int[]>>( NowFinal );
				};
				Func<List<int[]>, bool> Write = O => {
					bool bWrote = true;
					for( int k = 0; k < O.Count; k++ ) if( O[k] != null && Chain[k].L == null ) {
							int nAt = (int)Chain[k].Undrawn.FirstIndex;
							List<uint> I = X.Ape.Indices.GetRange( nAt, O[k].Length * 3 );
							for( int t = 0; t < O[k].Length * 3; t++ ) X.Ape.Indices[nAt + t] = I[O[k][t / 3] * 3 + t % 3];
							bWrote = _CutsHold( Mesh, X );
						}
						for( int k = 0; k < O.Count && bWrote; k++ ) if( O[k] != null && Chain[k].L != null && !Enumerable.Range( 0, O[k].Length ).All( t => O[k][t] == t * 3 ) ) bWrote = _WriteCombo( Mesh, Chain[k].L, O[k] );
					if( bWrote && Had.All( m => _MtlSumRight( Mesh, m, null, null ) == 1 ) && HadSeg.All( x => _SegSumRight( Mesh, x.Seg, x.Ape ) ) ) return true;
					_ComboNote( "{0} {1}: {2}", Mesh.Name, sName, bWrote ? "another sum lost" : "not written" );
					Back();
					return false;
				};
				int nFits = 0;
				List<int[]> Got = _ChainRun( Mesh, Chain, w, fMul, afWant, nWas == long.MaxValue ? nWas : Math.Max( nWas, bPos ? ChainTol + 1 : 0 ), ( O, nOff ) => {
					if( nOff > 0 && (!bPos || nOff > ChainTol || nFits >= ChainFits) ) return false;
					if( !Write( O ) ) return false;
					bDone = X != null ? !_SphereOff( Mesh, X ) : !_MtlOff( Mesh, M );
					if( !bDone && bPos ) {
						nFits++;
						SphereFit.Fit( Mesh, _FitSegs );
						bDone = !_SphereOff( Mesh, X ) && OnSeg.All( x => !_SphereOff( Mesh, x ) );
						if( bDone ) _ComboNote( "{0} {1}: right by positions from an order {2} steps off", Mesh.Name, sName, nOff );
					}
					if( !bDone ) Back();
					return bDone;
				}, out nBest );
				_ComboNote( "{0} {1}: chain round {2}, stretches' orders{3}: {4} steps off, {5}{6}; {7} million triangles summed so far", Mesh.Name, sName, nRound, sVars, nBest, bDone ? "right" : Got == null ? "none legal" : "taken", nFits > 0 ? ", " + nFits + " tried with positions" : "", s_nChainWork / 1000000 );
				if( bDone ) break;
				if( Got == null && nRound < 2 && nRound + 1 < nTo ) continue;		// (none legal: once more, other ways drawn)
				if( Got == null || nBest >= nWas || !Write( Got ) ) break;
				nWas = nBest;
			}
			if( bDone && bFree ) foreach( XbMaterial m in Loose ) if( _MtlOff( Mesh, m ) && !_ChainOne( Mesh, f, Ctxs, null, m, false, 0, ChainRounds, true ) ) { bDone = false; break; }
			if( bDone && bFree && (Loose.Any( m => _MtlSumRight( Mesh, m, null, null ) != 1 ) || OnSeg.Any( x => _SphereOff( Mesh, x ) ) || _SphereOff( Mesh, X )) ) bDone = false;
			if( bDone ) { _ComboNote( "{0} {1}: put right by its chain", Mesh.Name, sName ); return true; }
			PutPos();
			for( int i = 0; i < Ctxs.Count; i++ ) for( int k = 0; k < aIdx[i].Length; k++ ) Ctxs[i].Ape.Indices[k] = aIdx[i][k];
			_FinalOrder = WasFinal;
			return false;
		}
	}
}
