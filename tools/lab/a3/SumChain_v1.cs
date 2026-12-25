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
		public static int ChainRounds = 4;				// (each from the nearest order of the one before)
		public static int ChainHits = 24, ChainPaths = 60;	// (ends gone back from; ways back asked of the stripper a list)
		public static int ChainsFixed;
		const int _ChainPar = 3;						// (ways a sum was come to, kept)

		class _Var { public int Lo, Hi; public int[] An; }

		// One entry of the chain: a list, or fixed corners...
		class _Link {
			public _CList L; public float[] Fix;
			public bool Hold;							// (its other sum must be right)
			public List<_Var>[] At;						// (by the place they begin)
			public int[][] From, Var;					// (by place, _ChainPar a state: the state it came from, at Lo of the stretch, and which: 0 the triangle as it stands)
			public int[] EndOf;							// (after the list: each kept sum's state at the last place)
		}

		// The other legal orders of a list's stretches: short walks of legal changes from its order; where the triangles before a place are the same ones as in the
		// list's own order, the order falls apart there...
		static string _ChainVars( XbMesh Mesh, _Link K, int nSeed ) {
			_CList L = K.L;
			int N = L.N, nAsked = 0, nLegal = 0, nVars = 0;
			K.At = new List<_Var>[N];
			for( int i = 0; i < N; i++ ) K.At[i] = new List<_Var>();
			HashSet<ulong> Seen = new HashSet<ulong>();
			_WithList( Mesh, L, () => {
				Random Rng = new Random( L.C.ListStart * 7919 + N * 31 + nSeed * 15485863 );
				int[] an = Enumerable.Range( 0, N ).Select( t => t * 3 ).ToArray(), a2 = new int[N];
				Action<int, int> Take = ( nLo, nHi ) => {
					// (from nLo on, piece by piece: the pieces are closed where as many of the base's triangles are in as out)
					int nFrom = nLo, nMax = -1;
					for( int i = nLo; i <= nHi; i++ ) {
						nMax = Math.Max( nMax, an[i] / 3 );
						if( nMax != i ) continue;
						bool bSame = true;
						for( int j = nFrom; j <= i && bSame; j++ ) bSame = an[j] == j * 3;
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
					for( int i = 0; i < N; i++ ) an[i] = i * 3;
					_Apply( an, g );
					Take( g.Lo, g.Hi );
				}
				for( int i = 0; i < N; i++ ) an[i] = i * 3;
				int nSince = 0, nLo0 = N, nHi0 = -1;
				for( int nTry = 0; nTry < ChainWalk * 20 && nAsked < ChainWalk; nTry++ ) {
					if( nSince >= 12 ) { for( int i = 0; i < N; i++ ) an[i] = i * 3; nSince = 0; nLo0 = N; nHi0 = -1; }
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
			return string.Format( "{0} ({1} of {2})", nVars, nLegal, nAsked );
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
		// (states at one place, distinct)
		class _Place {
			public List<_S6> S = new List<_S6>(); public List<int> From = new List<int>(), Var = new List<int>(); public Dictionary<ulong, int> At = new Dictionary<ulong, int>();
			public void Put( ref _S6 s, int nFrom, int nVar ) {
				ulong k = _Key6( ref s );
				int i;
				if( !At.TryGetValue( k, out i ) ) {
					if( S.Count >= ChainStates * 12 ) return;
					At[k] = S.Count; S.Add( s ); From.Add( nFrom ); Var.Add( nVar );
					for( int j = 1; j < _ChainPar; j++ ) { From.Add( -1 ); Var.Add( 0 ); }
					return;
				}
				for( int j = 1; j < _ChainPar; j++ ) if( From[i * _ChainPar + j] < 0 ) { From[i * _ChainPar + j] = nFrom; Var[i * _ChainPar + j] = nVar; return; }
			}
			// (the nearest half and a drawn half where they are too many)
			public void Cut( Func<_S6, double> Off ) {
				if( S.Count <= ChainStates ) return;
				double[] af = new double[S.Count];
				for( int i = 0; i < af.Length; i++ ) af[i] = Off( S[i] );
				int[] anBy = Enumerable.Range( 0, S.Count ).OrderBy( i => af[i] ).ToArray();
				List<int> K = anBy.Take( ChainStates / 2 ).ToList();
				List<_S6> s0 = S;
				K.AddRange( anBy.Skip( ChainStates / 2 ).OrderBy( i => { _S6 q = s0[i]; return _Key6( ref q ) * 11400714819323198485UL; } ).Take( ChainStates / 2 ) );
				List<_S6> S2 = new List<_S6>( K.Count ); List<int> F2 = new List<int>(), V2 = new List<int>();
				foreach( int i in K ) { S2.Add( S[i] ); for( int j = 0; j < _ChainPar; j++ ) { F2.Add( From[i * _ChainPar + j] ); V2.Add( Var[i * _ChainPar + j] ); } }
				S = S2; From = F2; Var = V2;
			}
		}

		// The chain gone through.  w: the sum it is for (0 the segment's, 1 the material's); an order of each link's list (null: none legal whose steps
		// off are Good).  nBest: the steps off of what is given, or of the nearest sum...
		static List<int[]> _ChainRun( XbMesh Mesh, List<_Link> Chain, int w, float fMul, float[] afWant, Func<long, bool> Good, out long nBest ) {
			// (the sums with the lists as they stand: a state's distance is how far its sum has moved against them, compared with how far it must)
			_S6 b0 = new _S6();
			List<_S6[]> Base = new List<_S6[]>();
			foreach( _Link K in Chain ) {
				if( K.L == null ) { _S6 t = b0; for( int i = 0; i < K.Fix.Length; i += 3 ) { t.X = (float)(t.X + K.Fix[i]); t.Y = (float)(t.Y + K.Fix[i + 1]); t.Z = (float)(t.Z + K.Fix[i + 2]); } b0 = t; Base.Add( null ); continue; }
				_S6[] a = new _S6[K.L.N + 1];
				b0.A = K.L.Start[1 - w][0]; b0.B = K.L.Start[1 - w][1]; b0.C = K.L.Start[1 - w][2];
				a[0] = b0;
				for( int t = 0; t < K.L.N; t++ ) { _Add6( ref b0, K.L.Pos[w], K.L.Pos[1 - w], t * 3 ); a[t + 1] = b0; }
				Base.Add( a );
			}
			Func<double, double> Ulp = v => { v = Math.Abs( v ); return v < 1e-30 ? 1e-37 : Math.Pow( 2, Math.Floor( Math.Log( v, 2 ) ) - 23 ); };
			double[] afD = { afWant[0] / (double)fMul - b0.X, afWant[1] / (double)fMul - b0.Y, afWant[2] / (double)fMul - b0.Z };
			double[] afU = { Ulp( afWant[0] / (double)fMul ), Ulp( afWant[1] / (double)fMul ), Ulp( afWant[2] / (double)fMul ) };
			Func<float, float, float, long[]> OffEnd = ( x, y, z ) => new[] { Math.Abs( _FStepsL( (float)(x * fMul), afWant[0] ) ), Math.Abs( _FStepsL( (float)(y * fMul), afWant[1] ) ), Math.Abs( _FStepsL( (float)(z * fMul), afWant[2] ) ) };
			_Place P0 = new _Place();
			{ _S6 s = new _S6(); P0.Put( ref s, -1, 0 ); }
			for( int c = 0; c < Chain.Count; c++ ) {
				_Link K = Chain[c];
				if( K.L == null ) {
					_Place Q = new _Place();
					for( int i = 0; i < P0.S.Count; i++ ) {
						_S6 s = P0.S[i];
						for( int k = 0; k < K.Fix.Length; k += 3 ) { s.X = (float)(s.X + K.Fix[k]); s.Y = (float)(s.Y + K.Fix[k + 1]); s.Z = (float)(s.Z + K.Fix[k + 2]); }
						Q.Put( ref s, i, 0 );
					}
					K.EndOf = Q.From.ToArray();
					P0 = Q;
					continue;
				}
				_CList L = K.L;
				int N = L.N;
				float[] m = L.Pos[w], l = L.Pos[1 - w];
				_Place[] aP = new _Place[N + 1];
				K.From = new int[N + 1][]; K.Var = new int[N + 1][];
				aP[0] = new _Place();
				for( int i = 0; i < P0.S.Count; i++ ) { _S6 s = P0.S[i]; s.A = L.Start[1 - w][0]; s.B = L.Start[1 - w][1]; s.C = L.Start[1 - w][2]; aP[0].Put( ref s, i, 0 ); }
				// (how far the list's other sum must move)
				float[] afT = new float[3];
				_S6 e = Base[c][N];
				double[] afL = new double[3], afLU = { 1, 1, 1 };
				if( K.Hold ) {
					_SumIs( L, 1 - w, Enumerable.Range( 0, N ).Select( t => t * 3 ).ToArray(), afT );
					for( int j = 0; j < 3; j++ ) { double f = L.Want[1 - w][j] / (double)L.Mul[1 - w]; afL[j] = (float)(afT[j] * L.Mul[1 - w]) == L.Want[1 - w][j] ? 0 : f - afT[j]; afLU[j] = Ulp( f ); }
				}
				for( int p = 0; p <= N; p++ ) {
					_Place A = aP[p] ?? (aP[p] = new _Place());
					_S6 b = Base[c][p];
					A.Cut( s => {
						double f = Math.Abs( (double)s.X - b.X - afD[0] ) / afU[0] + Math.Abs( (double)s.Y - b.Y - afD[1] ) / afU[1] + Math.Abs( (double)s.Z - b.Z - afD[2] ) / afU[2];
						if( K.Hold ) f += Math.Abs( (double)s.A - b.A - afL[0] ) / afLU[0] + Math.Abs( (double)s.B - b.B - afL[1] ) / afLU[1] + Math.Abs( (double)s.C - b.C - afL[2] ) / afLU[2];
						return f;
					} );
					K.From[p] = A.From.ToArray(); K.Var[p] = A.Var.ToArray();
					if( p == N ) break;
					if( aP[p + 1] == null ) aP[p + 1] = new _Place();
					for( int i = 0; i < A.S.Count; i++ ) { _S6 s = A.S[i]; _Add6( ref s, m, l, p * 3 ); if( !K.Hold ) s.A = s.B = s.C = 0; aP[p + 1].Put( ref s, i, 0 ); }
					for( int v = 0; v < K.At[p].Count; v++ ) {
						_Var V = K.At[p][v];
						_Place Q = aP[V.Hi + 1] ?? (aP[V.Hi + 1] = new _Place());
						for( int i = 0; i < A.S.Count; i++ ) { _S6 s = A.S[i]; for( int t = 0; t < V.An.Length; t++ ) _Add6( ref s, m, l, V.An[t] ); if( !K.Hold ) s.A = s.B = s.C = 0; Q.Put( ref s, i, p * ChainPerPlace + v + 1 ); }
					}
					aP[p] = null;
				}
				// (at its end: those with the other sum right, and of them the sum that goes on alone)
				_Place End = aP[N], R = new _Place();
				Dictionary<ulong, bool> Right = new Dictionary<ulong, bool>();
				for( int i = 0; i < End.S.Count; i++ ) {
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
					R.Put( ref s, i, 0 );
				}
				_ComboNote( "  chain: list at {0}: {1} sums at its end, {2} go on", L.C.ListStart, End.S.Count, R.S.Count );
				K.EndOf = R.From.ToArray();
				P0 = R;
				nBest = long.MaxValue;
				if( P0.S.Count == 0 ) return null;
			}
			List<KeyValuePair<long, int>> Ends = Enumerable.Range( 0, P0.S.Count ).Select( i => new KeyValuePair<long, int>( OffEnd( P0.S[i].X, P0.S[i].Y, P0.S[i].Z ).Sum(), i ) ).OrderBy( q => q.Key ).ThenBy( q => q.Value ).ToList();
			nBest = Ends[0].Key;
#if LMTOOLS
			if( _ComboDiag ) Console.WriteLine( "  combo:   chain: {0} sums, nearest: {1}", Ends.Count, string.Join( "; ", Ends.Take( 10 ).Select( q => string.Join( " ", OffEnd( P0.S[q.Value].X, P0.S[q.Value].Y, P0.S[q.Value].Z ) ) ) ) );
#endif
			// (back from the ends, a list at a time: of the ways a sum was come to, one that is legal whole)
			int nEnds = 0;
			foreach( var q in Ends ) {
				if( !Good( q.Key ) || nEnds++ >= ChainHits ) break;
				List<int[]> R = new List<int[]>();
				int nAt = q.Value;
				bool bOK = true;
				for( int c = Chain.Count - 1; c >= 0 && bOK; c-- ) {
					_Link K = Chain[c];
					if( K.L == null ) { R.Add( null ); nAt = K.EndOf[nAt * _ChainPar]; continue; }
					int[] anGot = null;
					int nNext = -1, nEnd = nAt, nAsk = 0, nOK = 0;
					_WithList( Mesh, K.L, () => {
						Random Rng = new Random( nEnd * 31 + K.L.N );
						HashSet<ulong> Asked = new HashSet<ulong>();
						for( int nTry = 0; nTry < ChainPaths && anGot == null; nTry++ ) {
							int[] an = new int[K.L.N];
							int nPar = 0;
							if( nTry > 0 ) { nPar = Rng.Next( _ChainPar ); if( K.EndOf[nEnd * _ChainPar + nPar] < 0 ) nPar = 0; }
							int s = K.EndOf[nEnd * _ChainPar + nPar], p = K.L.N;
							while( p > 0 ) {
								// (the places' states were cut after they were come to: From and Var are of those kept)
								int j = 0;
								if( nTry > 0 && Rng.Next( 3 ) > 0 ) { j = Rng.Next( _ChainPar ); if( K.From[p][s * _ChainPar + j] < 0 ) j = 0; }
								int v = K.Var[p][s * _ChainPar + j], nFrom = K.From[p][s * _ChainPar + j];
								if( v == 0 ) { p--; an[p] = p * 3; }
								else {
									_Var V = K.At[(v - 1) / ChainPerPlace][(v - 1) % ChainPerPlace];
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
							anGot = an; nNext = K.From[0][s * _ChainPar];
						}
					} );
					if( anGot == null ) { _ComboNote( "  chain: end {0} steps off, list at {1}: none of {2} ways legal", q.Key, K.L.C.ListStart, nAsk ); bOK = false; break; }
					R.Add( anGot ); nAt = nNext;
				}
				if( !bOK ) continue;
				R.Reverse();
				nBest = q.Key;
				return R;
			}
			return null;
		}
		// What is still off: each segment (or material) by its lists' chain, from the nearest order of the round before where none has the sum.  True: something put right...
		static bool _ChainPass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
			bool bAny = false;
			List<KeyValuePair<_SegCtx, XbMaterial>> Do = Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => new KeyValuePair<_SegCtx, XbMaterial>( x, null ) ).ToList();
			Do.AddRange( Mesh.Materials.Where( m => m.Clusters.Count > 0 ).Select( m => new KeyValuePair<_SegCtx, XbMaterial>( null, m ) ) );
			foreach( var kv in Do ) {
				_SegCtx X = kv.Key;
				XbMaterial M = kv.Value;
				if( X != null ? !_SphereOff( Mesh, X ) : !_MtlOff( Mesh, M ) ) continue;
				string sName = X != null ? "seg " + X.Seg : "material " + Mesh.Materials.IndexOf( M );
				int w = X != null ? 0 : 1;
				uint[][] aIdx = Ctxs.Select( x => x.Ape.Indices.ToArray() ).ToArray();
				Vec3[][] Pos0 = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
				Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
				Action PutPos = () => { for( int s = 0; s < Pos0.Length; s++ ) for( int i = 0; i < Pos0[s].Length; i++ ) f.Segments[s].Verts[i].Pos = Pos0[s][i]; };
				List<XbMaterial> Had = Mesh.Materials.Where( m => m.Clusters.Count > 0 && _MtlSumRight( Mesh, m, null, null ) == 1 ).ToList();
				List<_SegCtx> HadSeg = Ctxs.Where( x => _SegSumRight( Mesh, x.Seg, x.Ape ) ).ToList(), OnSeg = Ctxs.Where( x => !_SphereOff( Mesh, x ) ).ToList();
				bool bDone = false;
				long nWas = long.MaxValue;
				for( int nRound = 0; nRound < ChainRounds && !bDone; nRound++ ) {
					List<_Link> Chain = new List<_Link>();
					string sVars = "";
					float fMul; float[] afWant;
					List<_CList> Ls = Ctxs.Where( x => X == null || x == X ).SelectMany( x => x.Redos.Where( r => M == null || M.Clusters.Contains( r.Cluster ) ).Select( r => _MakeCList( Mesh, x, r ) ) ).Where( L => L != null ).ToList();
					if( Ls.Count == 0 ) break;
					if( X != null ) {
						fMul = Ls[0].Mul[0]; afWant = Ls[0].Want[0];
						foreach( ApeMaterial m in _KongMtls( X.Ape ) ) {
							_CList L = Ls.FirstOrDefault( l => l.R.Mtl == m );
							if( L == null ) { List<Vec3> Fix = new List<Vec3>(); _MtlCorners( X.Ape, m, Fix ); Chain.Add( new _Link { Fix = _Flat( Fix ) } ); continue; }
							int nM = _MtlSumRight( Mesh, L.M, null, null );
							Chain.Add( new _Link { L = L, Hold = nM == 1 || (nM == 0 && L.M.Clusters.Count == 1) } );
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
					foreach( _Link K in Chain ) if( K.L != null ) sVars += " " + _ChainVars( Mesh, K, nRound );
					long nBest;
					bool bPos = X != null && Mesh.Bones.Count > 0;
					List<int[]> O = _ChainRun( Mesh, Chain, w, fMul, afWant, n => n == 0, out nBest );
					long nNear = nBest;
					if( O == null && nBest < nWas && nBest != long.MaxValue ) O = _ChainRun( Mesh, Chain, w, fMul, afWant, n => n < nWas, out nBest );
					_ComboNote( "{0} {1}: chain round {2}, stretches' orders{3}: nearest sum {4} steps off, {5}", Mesh.Name, sName, nRound, sVars, nNear, O == null ? "none legal" : "taken " + nBest );
					if( O == null ) break;
					nWas = nBest;
					bool bWrote = true;
					for( int k = 0; k < O.Count && bWrote; k++ ) if( O[k] != null && !Enumerable.Range( 0, O[k].Length ).All( t => O[k][t] == t * 3 ) ) bWrote = _WriteCombo( Mesh, Chain[k].L, O[k] );
					if( !bWrote || Had.Any( m => _MtlSumRight( Mesh, m, null, null ) != 1 ) || HadSeg.Any( x => !_SegSumRight( Mesh, x.Seg, x.Ape ) ) ) { _ComboNote( "{0} {1}: {2}", Mesh.Name, sName, bWrote ? "another sum lost" : "not written" ); break; }
					bDone = X != null ? !_SphereOff( Mesh, X ) : !_MtlOff( Mesh, M );
					if( !bDone && bPos ) {
						SphereFit.Fit( Mesh, _FitSegs );
						bDone = !_SphereOff( Mesh, X ) && OnSeg.All( x => !_SphereOff( Mesh, x ) );
						if( bDone ) _ComboNote( "{0} {1}: right by positions from an order {2} steps off", Mesh.Name, sName, nBest ); else PutPos();
					}
				}
				if( bDone ) { bAny = true; ChainsFixed++; _ComboNote( "{0} {1}: put right by its chain", Mesh.Name, sName ); continue; }
				PutPos();
				for( int i = 0; i < Ctxs.Count; i++ ) for( int k = 0; k < aIdx[i].Length; k++ ) Ctxs[i].Ape.Indices[k] = aIdx[i][k];
				_FinalOrder = WasFinal;
			}
			return bAny;
		}
	}
}
