//////////////////////////////////////////////////////////////////////////////////////
// ComboOrder.cs - lists' orders from many legal changes taken together, sums first.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// What is left once every pass has run: a segment whose sphere's centre, or a
// material whose average position, the orders found do not give.  Such an average is
// the float sum of the corners in the art's order, so the art's order differs from
// the one found by a few changes that the strips, the first uses and the collision
// data all allow (the user's Max export of grdggltch00 against o23: 1 to 11
// triangles a list out of place, by 1 to 16 places, none of them with a wrong
// position).  A legality test costs a run of the stripper; a sum costs a few
// thousand additions.  So the changes legal alone are listed once, those of
// separate stretches of the list are taken together at random, and only a
// combination whose sums are right is put to the stripper.
// Runs after SphereFit, and only on a mesh where an emulated sphere or a material's
// average is still off: a mesh that is right is never touched.
// Order only: no value of the source moves (SphereFit then runs again).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/22/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Unpasm {

	static partial class Decompile {
		public static bool ComboOrder = true;			// (--nocomboorder)
		public static int ComboAgain = 6;				// (rounds of new orders for a segment's lists together, once climbed near)
		public static int ComboRounds = 4;				// (orders a list's legal changes are listed from, one after the other)
		public static int ComboTries = 200000;			// (combinations summed a round)
		public static int ComboChecks = 1000;			// (combinations put to the stripper a round)
		public static int ComboKeep = 256;				// (orders of one list kept for a search over several lists)
		public static int ComboClimb = 1200000;			// (changes tried a climb, one after the other: --nocomboclimb)
		public static int ComboSweeps = 2;				// (times through the lists, each on another seed)
		public static int ComboClimbs = 16;				// (climbs a mesh at most, each way through the phases)
		static int s_nClimbs;
		public static int ComboTol = 6;					// (steps, over the three axes, a segment may be taken off for a material's sum where SphereFit then puts it right)
		public static int ComboNear = 8;				// (orders that bring a segment nearer without its sum, tried with SphereFit)
		public static int ComboStates = 20000;			// (running sums kept from list to list)
		public static int ComboFixed, ComboLeft;
		static List<int[]> _SolveInput;					// (the order a list's context is opened with, nothing searched: with StripOrder.OpenOnly)
#if LMTOOLS
		static bool _ComboDiag = Environment.GetEnvironmentVariable( "UNPASM_COMBODIAG" ) != null;
#endif
		static void _ComboNote( string s, params object[] a ) {
#if LMTOOLS
			if( _ComboDiag ) Console.WriteLine( "  combo: " + s, a );
#endif
		}

		// One change of an order: the triangle at A put at B (Kind 0: the two swapped, 1: moved, 2: turned B places)...
		class _Chg { public int Kind, A, B, Lo, Hi; }

		// A searched list with the sums that run over it: its segment's (0) and its material's (1), each the running sum before it, the
		// corners after it, the factor and the wanted average...
		class _CList {
			public int[] RunN, KeyOf, KeyN;		// (_PacketSeatPass: the packets' places met, each face's collision triangles and how many are met)
			public int[][][] KeyT;
			public int[][] Runs;
			public _SegCtx X; public _Redo R; public XbCluster C; public XbMaterial M;
			public List<int[]> O0;
			public int N;
			public float[][] Pos = new float[2][];			// (9 floats a triangle of O0)
			public float[][] Start = new float[2][], After = new float[2][], Want = new float[2][];
			public float[] Mul = new float[2];
			public int[][] Info;							// (each triangle's packet, place and first corner; null: not in collision)
			public bool Twice;								// (triangles on the same corners: the chain hands their collision triangles out in turn)
			public int[] VB, V, First;						// (its vertices in index order; O0's corners as places there; _QuickLegal's room)
			public int[][] Turned;							// (O0's triangles in their three turns, made as they are asked for)
			public List<int[]> TurnedP;
			public List<int[]> Found = new List<int[]>();	// (orders, coded triangle * 3 + turn)
			public int Tol;									// (steps the segment's sum may be off, for abHold)
			public List<KeyValuePair<long, int[]>> Near;		// (not null: wanted.  Orders with the segment's sum nearer on every axis, by their steps off)
		}
		static float[] _Flat( List<Vec3> L ) {
			float[] a = new float[L.Count * 3];
			for( int i = 0; i < L.Count; i++ ) { a[i * 3] = L[i].X; a[i * 3 + 1] = L[i].Y; a[i * 3 + 2] = L[i].Z; }
			return a;
		}
		static void _Add( float[] afS, float[] a ) {
			float x = afS[0], y = afS[1], z = afS[2];
			for( int i = 0; i < a.Length; i += 3 ) { x = (float)(x + a[i]); y = (float)(y + a[i + 1]); z = (float)(z + a[i + 2]); }
			afS[0] = x; afS[1] = y; afS[2] = z;
		}
		// (the running sum past the list in the coded order)
		static void _AddOrder( float[] afS, float[] p, int[] an ) { _AddRun( afS, p, an, 0, an.Length, null ); }
		// (places nFrom to nTo - 1; afPre: the sum before each place, and at nTo, put there)
		static unsafe void _AddRun( float[] afS, float[] p, int[] an, int nFrom, int nTo, float[] afPre ) {
			float x = afS[0], y = afS[1], z = afS[2];
			fixed( float* pP = p ) for( int t = nFrom; t < nTo; t++ ) {
				if( afPre != null ) { afPre[t * 3] = x; afPre[t * 3 + 1] = y; afPre[t * 3 + 2] = z; }
				int c = an[t], f = c / 3, r = c - f * 3;
				float* a = pP + f * 9, b, d;
				if( r == 0 ) { b = a + 3; d = a + 6; } else if( r == 1 ) { d = a; b = a + 6; a += 3; } else { b = a; d = a + 3; a += 6; }
				x = (float)(x + a[0]); y = (float)(y + a[1]); z = (float)(z + a[2]);
				x = (float)(x + b[0]); y = (float)(y + b[1]); z = (float)(z + b[2]);
				x = (float)(x + d[0]); y = (float)(y + d[1]); z = (float)(z + d[2]);
			}
			if( afPre != null ) { afPre[nTo * 3] = x; afPre[nTo * 3 + 1] = y; afPre[nTo * 3 + 2] = z; }
			afS[0] = x; afS[1] = y; afS[2] = z;
		}
		// (_SumIs for an order that is another's but for places nLo to nHi: afPre, that one's sums before each place.  Where the sum past them is that one's
		// again, so is the rest)
		static bool _SumIsFrom( _CList L, int w, int[] an, float[] afT, float[] afPre, int nLo, int nHi ) {
			int N = an.Length;
			afT[0] = afPre[nLo * 3]; afT[1] = afPre[nLo * 3 + 1]; afT[2] = afPre[nLo * 3 + 2];
			_AddRun( afT, L.Pos[w], an, nLo, nHi + 1, null );
			int n = (nHi + 1) * 3;
			if( FBits.Of( afT[0] ) == FBits.Of( afPre[n] ) && FBits.Of( afT[1] ) == FBits.Of( afPre[n + 1] ) && FBits.Of( afT[2] ) == FBits.Of( afPre[n + 2] ) ) { afT[0] = afPre[N * 3]; afT[1] = afPre[N * 3 + 1]; afT[2] = afPre[N * 3 + 2]; }
			else _AddRun( afT, L.Pos[w], an, nHi + 1, N, null );
			_Add( afT, L.After[w] );
			float m = L.Mul[w];
			return (float)(afT[0] * m) == L.Want[w][0] && (float)(afT[1] * m) == L.Want[w][1] && (float)(afT[2] * m) == L.Want[w][2];
		}
		static bool _SumIs( _CList L, int w, int[] an, float[] afT ) {
			afT[0] = L.Start[w][0]; afT[1] = L.Start[w][1]; afT[2] = L.Start[w][2];
			_AddOrder( afT, L.Pos[w], an );
			_Add( afT, L.After[w] );
			float m = L.Mul[w];
			return (float)(afT[0] * m) == L.Want[w][0] && (float)(afT[1] * m) == L.Want[w][1] && (float)(afT[2] * m) == L.Want[w][2];
		}
		static List<int[]> _Decode( _CList L, int[] an ) {
			List<int[]> O = new List<int[]>( an.Length );
			foreach( int c in an ) { int[] f = L.O0[c / 3]; int r = c % 3; O.Add( new[] { f[r], f[(r + 1) % 3], f[(r + 2) % 3] } ); }
			return O;
		}
		static void _Apply( int[] an, _Chg g ) {
			if( g.Kind == 0 ) { int t = an[g.A]; an[g.A] = an[g.B]; an[g.B] = t; }
			else if( g.Kind == 1 ) {
				int t = an[g.A];
				if( g.B > g.A ) for( int i = g.A; i < g.B; i++ ) an[i] = an[i + 1];
				else for( int i = g.A; i > g.B; i-- ) an[i] = an[i - 1];
				an[g.B] = t;
			} else an[g.A] = an[g.A] / 3 * 3 + (an[g.A] % 3 + g.B) % 3;
		}
		// (the collision packets' order and first corners, over the stretch changed)
		static bool _CodedCollOk( _CList L, int[] an, int nLo, int nHi ) {
			for( int i = nLo; i <= nHi; i++ ) {
				int[] a = L.Info[an[i] / 3];
				if( a == null ) continue;
				if( L.O0[an[i] / 3][an[i] % 3] != a[2] ) return false;
				for( int j = i + 1; j <= nHi; j++ ) { int[] b = L.Info[an[j] / 3]; if( b != null && b[0] == a[0] && b[1] < a[1] ) return false; }
			}
			return true;
		}
		// (the first uses and the strips of a coded order as StripOrder.Perfect has them, on numbers alone: for listing the legal changes; what is
		// taken is asked of StripOrder itself)
		static bool _QuickLegal( _CList L, int[] an ) {
			int N = L.N;
			int[] anFirst = L.First;
			for( int i = 0; i < anFirst.Length; i++ ) anFirst[i] = -1;
			int nNext = -1;
			for( int t = 0; t < N; t++ ) {
				int c = an[t] / 3 * 3, r = an[t] % 3;
				for( int k = 0; k < 3; k++ ) {
					int v = L.V[c + (r + k) % 3];
					if( anFirst[v] < 0 ) {
						anFirst[v] = t * 3 + k;
						if( L.VB[v] >= StripOrder.LastLo ) { if( v < nNext ) return false; nNext = v; }
					}
				}
			}
			// (the stripper on the faces as they are named in O0, its experiments kept from one change to the next)
			List<int[]> P = L.TurnedP;
			for( int t = 0; t < N; t++ ) { int c = an[t] / 3, r = an[t] % 3; if( L.Turned[c * 3 + r] == null ) { int[] f = L.O0[c]; L.Turned[c * 3 + r] = new[] { f[r], f[(r + 1) % 3], f[(r + 2) % 3] }; } P[t] = L.Turned[c * 3 + r]; }
			return StripOrder.Whole( P );
		}
		static bool _ComboLegal( XbMesh Mesh, _CList L, int[] an ) {
			List<int[]> O = _Decode( L, an );
			return StripOrder.FirstUseOk( O ) && _SegCollOrderOk( Mesh, L.C, O ) && StripOrder.Perfect( O );
		}
		// The changes legal alone from an order: every swap up to 8 places, every move up to 40, every turn...
		static Dictionary<ulong, List<_Chg>> _ChgKnown = new Dictionary<ulong, List<_Chg>>();		// (by the list and its order: a mesh's lists are asked again)
		static List<_Chg> _LegalChanges( XbMesh Mesh, _CList L, int[] an0 ) {
			List<_Chg> R;
			ulong nKey = _OrderHash( _Decode( L, an0 ) ) * 1099511628211UL ^ (ulong)L.C.ListStart ^ ((ulong)L.C.IB << 32);
			if( _ChgKnown.TryGetValue( nKey, out R ) ) return R;
			_ChgKnown[nKey] = R = new List<_Chg>();
			int N = L.N;
			int[] an = new int[N];
			for( int a = 0; a < N; a++ ) {
				for( int b = Math.Max( 0, a - 40 ); b <= Math.Min( N - 1, a + 40 ); b++ ) {
					for( int nKind = 0; nKind < 3; nKind++ ) {
						if( nKind == 2 ? (b != a + 1 && b != a + 2) : b == a ) continue;
						if( nKind == 0 && (b < a || b > a + 8) ) continue;
						if( nKind == 1 && b == a + 1 ) continue;		// (the swap of neighbours)
						if( nKind == 1 && b == a - 1 ) continue;
						_Chg g = nKind == 2 ? new _Chg { Kind = 2, A = a, B = b - a, Lo = a, Hi = a } : new _Chg { Kind = nKind, A = a, B = b, Lo = Math.Min( a, b ), Hi = Math.Max( a, b ) };
						Array.Copy( an0, an, N );
						_Apply( an, g );
						if( !L.Twice && !_CodedCollOk( L, an, g.Lo, g.Hi ) ) continue;
						if( L.Twice ? _ComboLegal( Mesh, L, an ) : _QuickLegal( L, an ) ) R.Add( g );
					}
				}
			}
			return R;
		}
		// The list's context opened (its stripper run, first uses and strips as compiled: what StripOrder.Perfect asks), Do called with it...
		static bool _WithList( XbMesh Mesh, _CList L, Action Do, bool bCollOff = false ) {
			bool bDone = false;
			List<int[]> WasOrder;
			_FinalOrder.TryGetValue( L.C, out WasOrder );
			_ExtraSum = Order => {
				if( bDone ) return true;
				if( !StripOrder.Perfect( L.O0 ) || (!bCollOff && !_SegCollOrderOk( Mesh, L.C, L.O0 )) ) { bDone = true; _ComboNote( "list at {0}: its order is not legal as it stands", L.C.ListStart ); return true; }
				bDone = true;
				Do();
				StripOrder.Perfect( L.O0 );
				return true;
			};
			_ExtraSpec = null;
			_SolveInput = L.O0;
			s_bCollectOnly = true; StripOrder.OpenOnly = true;
			List<uint[]> T2 = L.R.Orig.Select( t => (uint[])t.Clone() ).ToList();
			try { _ReorderForStripper( Mesh, L.C, T2, null, L.R.InColl ); }
			finally { _SolveInput = null; s_bCollectOnly = false; StripOrder.OpenOnly = false; _ExtraSum = null; ApartTris.Clear(); }
			if( WasOrder != null ) _FinalOrder[L.C] = WasOrder; else _FinalOrder.Remove( L.C );
			return bDone;
		}
		// A list's sums as the .ape and the known orders stand...
		static _CList _MakeCList( XbMesh Mesh, _SegCtx x, _Redo r ) {
			if( r.Mtl.Layers.Count > 0 && r.Mtl.Layers[0].TwoSided != 0 ) return null;
			_CList L = new _CList { X = x, R = r, C = r.Cluster };
			L.O0 = _KnownOrder( Mesh, L.C );
			L.M = Mesh.Materials.FirstOrDefault( m => m.Clusters.Contains( L.C ) );
			if( L.O0 == null || L.M == null || L.O0.Count * 3 != (int)r.Mtl.NumIndices ) return null;
			L.N = L.O0.Count;
			List<int[]> VBT = Mesh.Triangles( L.C );
			if( VBT.Count != r.Orig.Count ) return null;
			Dictionary<int, Vec3> Pos = new Dictionary<int, Vec3>();
			for( int t = 0; t < VBT.Count; t++ ) for( int k = 0; k < 3; k++ ) Pos[VBT[t][k]] = x.Ape.Verts[(int)r.Orig[t][k]].Pos;
			if( L.O0.Any( f => f.Any( i => !Pos.ContainsKey( i ) ) ) ) return null;
			L.VB = VBT.SelectMany( t => t ).Distinct().OrderBy( i => i ).ToArray();
			L.V = L.O0.SelectMany( t => t ).Select( i => Array.BinarySearch( L.VB, i ) ).ToArray();
			L.First = new int[L.VB.Length]; L.Turned = new int[L.N * 3][]; L.TurnedP = new List<int[]>( L.O0 );
			L.Pos[0] = _Flat( L.O0.SelectMany( f => f ).Select( i => Pos[i] ).ToList() );
			L.Pos[1] = _Flat( L.O0.SelectMany( f => f ).Select( i => _VPos( Mesh, L.C.VB, i ) ).ToList() );
			// (the segment's)
			List<ApeMaterial> KM = _KongMtls( x.Ape );
			int nAt = KM.IndexOf( r.Mtl );
			if( nAt < 0 ) return null;
			List<Vec3> Before = new List<Vec3>(), After = new List<Vec3>();
			for( int k = 0; k < nAt; k++ ) _MtlCorners( x.Ape, KM[k], Before );
			for( int k = nAt + 1; k < KM.Count; k++ ) _MtlCorners( x.Ape, KM[k], After );
			L.Start[0] = new float[3]; _Add( L.Start[0], _Flat( Before ) );
			L.After[0] = _Flat( After );
			L.Mul[0] = IntelSse.Rcp( (float)(Before.Count + After.Count + L.N * 3) );
			Vec3 W = Mesh.Segs[x.Seg].Sphere.Pos;
			L.Want[0] = new[] { W.X, W.Y, W.Z };
			// (the material's)
			Before.Clear(); After.Clear();
			bool bPast = false;
			foreach( XbCluster c in L.M.Clusters ) {
				if( c == L.C ) { bPast = true; continue; }
				List<int[]> K = _KnownOrder( Mesh, c );
				if( K == null ) { L.Mul[1] = 0; Before.Clear(); After.Clear(); break; }
				foreach( int[] t in K ) foreach( int i in t ) (bPast ? After : Before).Add( _VPos( Mesh, c.VB, i ) );
			}
			L.Start[1] = new float[3]; _Add( L.Start[1], _Flat( Before ) );
			L.After[1] = _Flat( After );
			L.Mul[1] = (float)(1f / (float)(Before.Count + After.Count + L.N * 3));
			L.Want[1] = new[] { L.M.AveragePos.X, L.M.AveragePos.Y, L.M.AveragePos.Z };
			// (the collision data)
			Dictionary<string, List<XbCollTri>> ByFace = _CollByFace( Mesh, L.C.VB );
			HashSet<string> Seen = new HashSet<string>();
			L.Info = new int[L.N][];
			for( int t = 0; t < L.N; t++ ) {
				string sKey = _RotKey( L.O0[t][0], L.O0[t][1], L.O0[t][2] );
				if( !Seen.Add( sKey ) ) L.Twice = true;
				List<XbCollTri> T;
				if( !ByFace.TryGetValue( sKey, out T ) ) continue;
				if( SegColl && T.Any( q => q.Seg != L.C.Seg ) ) T = T.Where( q => q.Seg == L.C.Seg ).ToList();
				if( T.Count > 1 ) L.Twice = true;
				if( T.Count > 0 ) L.Info[t] = new[] { (T[0].Tree << 24) | (T[0].Node << 8) | T[0].Packet, T[0].Order, T[0].Idx[0] };
			}
			return L;
		}
		public static int ComboWhole = 24;				// (a list of up to so many triangles: every legal order gone through, ComboWholeSteps at most)
		public static int ComboWholeSteps = 3000000, ComboWholeAsks = 60000;
		// Every legal order of a small list: triangle after triangle, each bringing its new vertices in index order, each collision packet
		// in its order from its first corners, the strips asked of the whole order.  Where the last lists of a material allow no single
		// change, a legal order further off is met no other way (grdccolos01 material 3).  An order taken when Take says so; true: all
		// gone through...
		static bool _WholeOrders( _CList L, Func<int[], bool> Take, out int nAsked, out int nLegal ) {
			int N = L.N, nSteps = 0, nAsk = 0, nOK = 0;
			int[] an = new int[N];
			bool[] abUsed = new bool[N];
			int[] anSeen = new int[L.VB.Length];
			Dictionary<int, int> Last = new Dictionary<int, int>();
			int[] anNew = Enumerable.Range( 0, L.VB.Length ).Where( v => L.VB[v] >= StripOrder.LastLo ).ToArray();
			bool bStop = false;
			Action<int, int> Go = null;
			Go = ( n, nNext ) => {
				if( bStop || ++nSteps > ComboWholeSteps || nAsk > ComboWholeAsks ) { bStop = true; return; }
				if( n == N ) {
					nAsk++;
					if( _QuickLegal( L, an ) ) { nOK++; if( !Take( an ) ) bStop = true; }
					return;
				}
				for( int f = 0; f < N && !bStop; f++ ) {
					if( abUsed[f] ) continue;
					int[] a = L.Info[f];
					if( a != null ) {
						// (every earlier one of its packet in already)
						bool bWait = false;
						for( int g = 0; g < N && !bWait; g++ ) if( !abUsed[g] && g != f && L.Info[g] != null && L.Info[g][0] == a[0] && L.Info[g][1] < a[1] ) bWait = true;
						if( bWait ) continue;
					}
					for( int r = 0; r < 3 && !bStop; r++ ) {
						if( a != null && L.O0[f][r] != a[2] ) continue;
						int nTo = nNext;
						bool bOK = true;
						for( int k = 0; k < 3 && bOK; k++ ) {
							int v = L.V[f * 3 + (r + k) % 3];
							if( anSeen[v]++ > 0 || L.VB[v] < StripOrder.LastLo ) continue;
							if( nTo < anNew.Length && anNew[nTo] == v ) nTo++; else { bOK = false; for( int q = k + 1; q < 3; q++ ) anSeen[L.V[f * 3 + (r + q) % 3]]++; }
						}
						if( bOK ) { abUsed[f] = true; an[n] = f * 3 + r; Go( n + 1, nTo ); abUsed[f] = false; }
						for( int k = 0; k < 3; k++ ) anSeen[L.V[f * 3 + k]]--;
					}
				}
			};
			Go( 0, 0 );
			nAsked = nAsk; nLegal = nOK;
			return !bStop;
		}
		// The orders of a list, by combinations of legal changes, whose sums hold (abHold: the segment's, the material's), put in Found: the
		// first nWant, or where bDistinct one of each distinct running sum nRun after the list, from its start and from starts a few steps off (the
		// sums before it change with the lists before it)...
		static int s_nComboSeed;						// (0, or the rounds of a segment's lists together again)
		static string _Combos( XbMesh Mesh, _CList L, bool[] abHold, int nWant, int nRun, bool bDistinct ) {
			string sNote = "";
			if( s_bNatural ) return _NaturalOrders( Mesh, L, abHold, nWant, nRun, bDistinct );
			_WithList( Mesh, L, () => {
				Random Rng = new Random( L.C.ListStart * 7919 + L.N + s_nComboSeed * 104729 );
				int[] anBase = Enumerable.Range( 0, L.N ).Select( t => t * 3 ).ToArray(), an = new int[L.N];
				float[] afT = new float[3];
				HashSet<ulong> Orders = new HashSet<ulong>(), Keys = new HashSet<ulong>(), Own = new HashSet<ulong>();
				float[][] aStart = null;
				if( bDistinct ) {
					aStart = new float[5][];
					for( int k = 0; k < 5; k++ ) aStart[k] = new[] { _StepFloat( L.Start[nRun][0], k * 3 % 5 ), _StepFloat( L.Start[nRun][1], k * 2 % 5 ), _StepFloat( L.Start[nRun][2], k ) };
				}
				// (one of each sum from the list's own start; from the starts beside it, a quarter of the orders kept at most)
				int nOther = 0;
				Func<int[], bool> New = o => {
					if( !bDistinct ) return true;
					afT[0] = L.Start[nRun][0]; afT[1] = L.Start[nRun][1]; afT[2] = L.Start[nRun][2];
					_AddOrder( afT, L.Pos[nRun], o );
					if( Own.Add( _SumKey( afT[0], afT[1], afT[2] ) ) ) return true;
					if( nOther >= nWant / 4 ) return false;
					ulong h = 14695981039346656037UL;
					foreach( float[] s in aStart ) { afT[0] = s[0]; afT[1] = s[1]; afT[2] = s[2]; _AddOrder( afT, L.Pos[nRun], o ); h = (h ^ _SumKey( afT[0], afT[1], afT[2] )) * 1099511628211UL; }
					if( !Keys.Add( h ) ) return false;
					nOther++;
					return true;
				};
				if( bDistinct ) New( anBase );
				long[] anS0 = null;
				Func<long[]> Off = () => { float m = L.Mul[0]; return new[] { _FStepsL( (float)(afT[0] * m), L.Want[0][0] ), _FStepsL( (float)(afT[1] * m), L.Want[0][1] ), _FStepsL( (float)(afT[2] * m), L.Want[0][2] ) }; };
				HashSet<ulong> NearKeys = new HashSet<ulong>();
				if( L.Near != null ) { _SumIs( L, 0, anBase, afT ); anS0 = Off(); NearKeys.Add( _SumKey( afT[0], afT[1], afT[2] ) ); }
				if( ComboWhole > 0 && L.N <= ComboWhole && !L.Twice ) {
					int nAsk, nOK;
					bool bAll = _WholeOrders( L, o => {
						bool bS = !abHold[0] || _SumIs( L, 0, o, afT );
						if( !bS && L.Tol > 0 ) { long[] anS = Off(); bS = Math.Abs( anS[0] ) + Math.Abs( anS[1] ) + Math.Abs( anS[2] ) <= L.Tol; }
						if( bS && abHold[1] ) bS = _SumIs( L, 1, o, afT );
						if( bS && New( o ) && _ComboLegal( Mesh, L, o ) && StripOrder.IndicesRight( _Decode( L, o ) ) ) L.Found.Add( (int[])o.Clone() );
						return L.Found.Count < nWant;
					}, out nAsk, out nOK );
					sNote += string.Format( "{0} orders asked{1}, {2} legal, {3} kept; ", nAsk, bAll ? " (all)" : "", nOK, L.Found.Count );
					if( bAll && L.Near == null ) return;
				}
				for( int nRound = 0; nRound < ComboRounds && L.Found.Count < nWant; nRound++ ) {
					List<_Chg> G = _LegalChanges( Mesh, L, anBase );
					int nHit = 0, nChecked = 0, nLegal = 0;
					int[] anNext = null;
					bool[] abUsed = new bool[L.N];
					for( int nTry = 0; nTry < ComboTries && G.Count > 0 && nChecked < ComboChecks && L.Found.Count < nWant; nTry++ ) {
						Array.Copy( anBase, an, L.N );
						Array.Clear( abUsed, 0, L.N );
						// (every eighth with changes on one another's stretches too: legal alone is no promise of legal together there)
						bool bLoose = nTry % 8 == 7;
						int nTake = 1 + Rng.Next( Math.Min( 16, G.Count ) );
						for( int k = 0; k < nTake; k++ ) {
							_Chg g = G[Rng.Next( G.Count )];
							bool bFree = true;
							for( int i = g.Lo; i <= g.Hi && bFree && !bLoose; i++ ) if( abUsed[i] ) bFree = false;
							if( !bFree ) continue;
							for( int i = g.Lo; i <= g.Hi; i++ ) abUsed[i] = true;
							_Apply( an, g );
						}
						// (every so often one is taken as the next round's base whatever its sums)
						bool bBase = anNext == null && nTry % 50 == 49;
						bool bSums = !abHold[0] || _SumIs( L, 0, an, afT );
						if( !bSums && L.Tol > 0 ) { long[] anS = Off(); bSums = Math.Abs( anS[0] ) + Math.Abs( anS[1] ) + Math.Abs( anS[2] ) <= L.Tol; }
						long nOff = 0;
						bool bNear = false;
						if( !bSums && L.Near != null ) {
							long[] anS = Off();
							if( _NotFurther( anS, anS0 ) ) {
								nOff = Math.Abs( anS[0] ) + Math.Abs( anS[1] ) + Math.Abs( anS[2] );
								bNear = nOff < Math.Abs( anS0[0] ) + Math.Abs( anS0[1] ) + Math.Abs( anS0[2] ) && (L.Near.Count < ComboNear || nOff < L.Near[L.Near.Count - 1].Key) && !NearKeys.Contains( _SumKey( afT[0], afT[1], afT[2] ) );
							}
						}
						ulong nNearKey = bNear ? _SumKey( afT[0], afT[1], afT[2] ) : 0;
						if( (bSums || bNear) && abHold[1] && !_SumIs( L, 1, an, afT ) ) bSums = bNear = false;
						if( !bSums && !bBase && !bNear ) continue;
						ulong h = 14695981039346656037UL;
						foreach( int c in an ) h = (h ^ (ulong)c) * 1099511628211UL;
						if( !Orders.Add( h ) ) continue;
						if( bSums ) { nHit++; if( bDistinct && !New( an ) ) bSums = false; }
						if( !bSums && !bBase && !bNear ) continue;
						nChecked++;
						if( !_ComboLegal( Mesh, L, an ) || !StripOrder.IndicesRight( _Decode( L, an ) ) ) continue;
						nLegal++;
						if( bBase ) anNext = (int[])an.Clone();
						if( bSums ) L.Found.Add( (int[])an.Clone() );
						if( bNear && NearKeys.Add( nNearKey ) ) {
							int nAt = L.Near.FindIndex( q => q.Key > nOff );
							L.Near.Insert( nAt < 0 ? L.Near.Count : nAt, new KeyValuePair<long, int[]>( nOff, (int[])an.Clone() ) );
							if( L.Near.Count > ComboNear ) L.Near.RemoveAt( ComboNear );
						}
					}
					sNote += string.Format( "{0}{1} changes, {2} sums right, {3} of {4} legal, {5} kept", nRound > 0 ? "; " : "", G.Count, nHit, nLegal, nChecked, L.Found.Count );
					if( anNext == null || G.Count == 0 || G.Count > 5000 ) break;		// (a list this free has combinations enough from one order: gf_shield02, 40 minutes)
					anBase = anNext;
				}
			} );
			return sNote;
		}
		// A segment's sum far off (gomdgrunt01 12 steps, godm_bars 108: more than a handful of changes from one order): one legal change after
		// another from the list's order, each taken when it brings the sum no further off (its steps, by their logarithm, over the
		// axes), now and then one that does; abHold as in _Combos (a material's sum that the list has: kept at each change).
		// The nearest orders met are put in Near (by the segment's steps, the material's sum kept; nOf 1: the other way round), one with the sum in Found...
		static string _Climb( XbMesh Mesh, _CList L, bool[] abHold, int nSeed, int nOf = 0 ) {
			string sNote = "";
			if( ++s_nClimbs > ComboClimbs ) return "no more";
			_WithList( Mesh, L, () => {
				Random Rng = new Random( L.C.ListStart * 104729 + L.N + nSeed * 15485863 );
				float[] afT = new float[3], afM = new float[3];
				int[] an = Enumerable.Range( 0, L.N ).Select( t => t * 3 ).ToArray(), a2 = new int[L.N], anBest = (int[])an.Clone();
				bool bMtlNow = _SumIs( L, 1, an, afM );
				Func<int, float[], double> Off = ( w, s ) => {
					double f = 0;
					for( int j = 0; j < 3; j++ ) f += FixedMath.Log2( 1 + Math.Abs( (double)_FStepsL( (float)(s[j] * L.Mul[w]), L.Want[w][j] ) ) );
					return f;
				};
				// (the sums before each place of the order gone on from; a change is added from its first place on)
				float[][] aPre = { new float[(L.N + 1) * 3], new float[(L.N + 1) * 3] };
				Action PutPre = () => { for( int w = 0; w < 2; w++ ) if( abHold[w] ) { float[] af0 = { L.Start[w][0], L.Start[w][1], L.Start[w][2] }; _AddRun( af0, L.Pos[w], an, 0, L.N, aPre[w] ); } };
				Func<int[], int, int, double> Dist = ( o, nLo, nHi ) => {
					double f = 0;
					if( abHold[0] ) { _SumIsFrom( L, 0, o, afT, aPre[0], nLo, nHi ); f += Off( 0, afT ); }
					if( abHold[1] ) { bool b = _SumIsFrom( L, 1, o, afM, aPre[1], nLo, nHi ); if( bMtlNow && !b ) return 1e9; f += b ? 0 : Off( 1, afM ); }
					return f;
				};
				PutPre();
				double fCur = Dist( an, 0, L.N - 1 ), fStart = fCur, fBest = fCur;
				int nTaken = 0, nAsked = 0;
				HashSet<ulong> Keys = new HashSet<ulong>();
				for( int nTry = 0; nTry < ComboClimb && L.N > 1 && nAsked < ComboClimb / 20; nTry++ ) {
					// (every other run starts from the nearest order met, the others go on from where the last one ended)
					if( nTry % 200000 == 100000 ) { Array.Copy( anBest, an, L.N ); fCur = fBest; PutPre(); }
					int nKind = Rng.Next( 5 ), a = Rng.Next( L.N ), b;
					_Chg g;
					if( nKind == 0 ) { b = 1 + Rng.Next( 2 ); g = new _Chg { Kind = 2, A = a, B = b, Lo = a, Hi = a }; }
					else {
						b = a + (Rng.Next( 2 ) == 0 ? -1 : 1) * (1 + Rng.Next( nKind == 1 ? 8 : 40 ));
						if( b < 0 || b >= L.N ) continue;
						g = new _Chg { Kind = nKind == 1 ? 0 : 1, A = a, B = b, Lo = Math.Min( a, b ), Hi = Math.Max( a, b ) };
					}
					Array.Copy( an, a2, L.N );
					_Apply( a2, g );
					if( !L.Twice && !_CodedCollOk( L, a2, g.Lo, g.Hi ) ) continue;
					double f = Dist( a2, g.Lo, g.Hi );
					// (sums first: a change that takes it further is asked of the stripper by how much further, ever more seldom through
					// each hundred thousand tries)
					if( f > fCur && (f > 1e8 || Rng.NextDouble() >= FixedMath.Exp( (fCur - f) / (1.2 - nTry % 100000 / 100000.0) )) ) continue;
					nAsked++;
					if( L.Twice ? !_ComboLegal( Mesh, L, a2 ) : !_QuickLegal( L, a2 ) ) continue;
					nTaken++;
					int[] t2 = an; an = a2; a2 = t2;
					PutPre();
					fCur = f;
					if( f >= fBest && f > 0 ) continue;
					fBest = f;
					Array.Copy( an, anBest, L.N );
					if( !_ComboLegal( Mesh, L, an ) || !StripOrder.IndicesRight( _Decode( L, an ) ) ) continue;
					if( f == 0 ) { L.Found.Add( (int[])an.Clone() ); break; }
					if( L.Near != null && abHold[nOf] ) {
						_SumIs( L, nOf, an, afT );
						if( (abHold[1 - nOf] && !_SumIs( L, 1 - nOf, an, afM )) || !Keys.Add( _SumKey( afT[0], afT[1], afT[2] ) ) ) continue;
						long nOff = 0;
						for( int j = 0; j < 3; j++ ) nOff += Math.Abs( _FStepsL( (float)(afT[j] * L.Mul[nOf]), L.Want[nOf][j] ) );
						int nAt = L.Near.FindIndex( q => q.Key > nOff );
						L.Near.Insert( nAt < 0 ? L.Near.Count : nAt, new KeyValuePair<long, int[]>( nOff, (int[])an.Clone() ) );
						if( L.Near.Count > ComboNear ) L.Near.RemoveAt( ComboNear );
					}
				}
				sNote = string.Format( "{0:F1} -> {1:F1} in {2} changes taken of {3} asked{4}", fStart, fBest, nTaken, nAsked, L.Found.Count > 0 ? ": found" : "" );
			} );
			return sNote;
		}
		// The nodes of a segment's collision trees that its triangles' order as the .ape has it does not divide as the master's leaves are:
		// pasm cuts a node at its triangles' average centroid, a float sum in their order times rcpss of their count (MLMesh_Coll.cpp
		// GenerateNode; a6's audit of pasm.exe 0x45A560), so another order can take a triangle that lies on the cut to the other side
		// (grdhshady01 segment 36: one across the middle of the head, o24).  A node holds when on some axis every triangle of its first child is
		// below the cut and none of the second's is...
		public static bool ComboCuts = true;			// (--nocombocuts)
		static Dictionary<int, HashSet<long>> s_CutsOff = new Dictionary<int, HashSet<long>>();	// (by segment, as the pass found it: those are not asked)
		static HashSet<long> _CutsOff( XbMesh Mesh, _SegCtx x ) {
			HashSet<long> Off = new HashSet<long>();
			XbSeg Seg = Mesh.Segs[x.Seg];
			if( Seg.BoneMtxCount > 1 ) return Off;
			bool bBone = Mesh.Bones.Count > 0 && Seg.BoneMtxCount == 1 && Seg.BoneMtxIndex[0] < Mesh.Bones.Count;
			Func<Vec3, Vec3> Bone = p => bBone ? _PasmToBone( Mesh.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p ) : p;
			Func<Vec3, string> S1 = p => (p.X + 0f).ToString( "R" ) + "," + (p.Y + 0f).ToString( "R" ) + "," + (p.Z + 0f).ToString( "R" );
			Func<Vec3, Vec3, Vec3, string> Key = ( a, b, c ) => { string[] s = { S1( a ), S1( b ), S1( c ) }; Array.Sort( s, StringComparer.Ordinal ); return s[0] + ";" + s[1] + ";" + s[2]; };
			Dictionary<string, Queue<XbCollTri>> By = new Dictionary<string, Queue<XbCollTri>>();
			foreach( XbCollTri t in Mesh.CollTris ) {
				if( t.Seg != x.Seg ) continue;
				string k = Key( Mesh.GetVertex( t.VB, t.Idx[0] ).Pos, Mesh.GetVertex( t.VB, t.Idx[1] ).Pos, Mesh.GetVertex( t.VB, t.Idx[2] ).Pos );
				Queue<XbCollTri> Q;
				if( !By.TryGetValue( k, out Q ) ) By[k] = Q = new Queue<XbCollTri>();
				Q.Enqueue( t );
			}
			// (the triangles in the order pasm pools them, each with its leaf)
			Dictionary<int, List<KeyValuePair<int, float[]>>> Pool = new Dictionary<int, List<KeyValuePair<int, float[]>>>();
			foreach( ApeMaterial m in _KongMtls( x.Ape ) ) for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
				Vec3 a = Bone( x.Ape.Verts[(int)x.Ape.Indices[k]].Pos ), b = Bone( x.Ape.Verts[(int)x.Ape.Indices[k + 1]].Pos ), c = Bone( x.Ape.Verts[(int)x.Ape.Indices[k + 2]].Pos );
				Queue<XbCollTri> Q;
				if( !By.TryGetValue( Key( a, b, c ), out Q ) || Q.Count == 0 ) continue;
				XbCollTri t = Q.Dequeue();
				List<KeyValuePair<int, float[]>> L;
				if( !Pool.TryGetValue( t.Tree, out L ) ) Pool[t.Tree] = L = new List<KeyValuePair<int, float[]>>();
				L.Add( new KeyValuePair<int, float[]>( t.Node, new[] { (float)((float)((float)(a.X + c.X) + b.X) * 0.33333334f), (float)((float)((float)(a.Y + c.Y) + b.Y) * 0.33333334f), (float)((float)((float)(a.Z + c.Z) + b.Z) * 0.33333334f) } ) );
			}
			foreach( var kv in Pool ) {
				HashSet<int> Leaves = new HashSet<int>( kv.Value.Select( q => q.Key ) );
				int nNodes = Mesh.CollTrees[kv.Key].NodeCount, nNext = 1;
				// (the nodes as pasm numbers them: a node's two children together, the first's own before the second's.  Each node's leaves come back)
				Func<int, int, HashSet<int>> Walk = null;
				Walk = ( n, nDepth ) => {
					HashSet<int> In = new HashSet<int> { n };
					if( Leaves.Contains( n ) || nNext + 1 >= nNodes || nDepth > 64 ) return In;
					int c0 = nNext;
					nNext += 2;
					HashSet<int> A = Walk( c0, nDepth + 1 ), B = Walk( c0 + 1, nDepth + 1 );
					float[] af = new float[3];
					List<KeyValuePair<int, float[]>> T = kv.Value.Where( q => A.Contains( q.Key ) || B.Contains( q.Key ) ).ToList();
					foreach( var q in T ) for( int j = 0; j < 3; j++ ) af[j] = (float)(af[j] + q.Value[j]);
					float fR = IntelSse.Rcp( (float)T.Count );
					bool bOK = false;
					for( int j = 0; j < 3 && !bOK; j++ ) { float fCut = (float)(af[j] * fR); bOK = T.All( q => (q.Value[j] < fCut) == A.Contains( q.Key ) ); }
					if( !bOK ) Off.Add( ((long)kv.Key << 32) | (uint)n );
					In.UnionWith( A ); In.UnionWith( B );
					return In;
				};
				Walk( 0, 0 );
			}
			return Off;
		}
		static bool _CutsHold( XbMesh Mesh, _SegCtx x ) {
			HashSet<long> Was;
			if( !ComboCuts || !s_CutsOff.TryGetValue( x.Seg, out Was ) ) return true;
			return _CutsOff( Mesh, x ).IsSubsetOf( Was );
		}
		// The orders chosen written to the .ape, the way the other passes write them; false where the stripper's path does not take one...
		static bool _WriteCombo( XbMesh Mesh, _CList L, int[] an ) {
			List<uint[]> T2 = L.R.Orig.Select( t => (uint[])t.Clone() ).ToList();
			List<int[]> O = _Decode( L, an );
			_ForceOrder = O;
			bool bOK = _ReorderForStripper( Mesh, L.C, T2, null, L.R.InColl );
			_ForceOrder = null;
			ApartTris.Clear();
			if( !bOK || T2.Count * 3 != (int)L.R.Mtl.NumIndices ) return false;
			uint[] anWas = L.X.Ape.Indices.ToArray();
			_WriteRedo( L.X.Ape.Indices, L.R, T2 );
			if( !_CutsHold( Mesh, L.X ) ) {
				_ComboNote( "{0} seg {1} list at {2}: the order takes a triangle to another collision leaf: not written", Mesh.Name, L.X.Seg, L.C.ListStart );
				for( int k = 0; k < anWas.Length; k++ ) L.X.Ape.Indices[k] = anWas[k];
				return false;
			}
			_FinalOrder[L.C] = O;
			return true;
		}
		// Lists together: aChain is what one sum runs over, in order, each entry a list with its orders (Found; its own first) or fixed corners.  The
		// orders whose sums meet in the wanted average (up to ComboNear ways; bNear: else those nearest
		// to it), or null...
		static List<int[]> _ComboChain( List<KeyValuePair<_CList, float[]>> Chain, int w, float fMul, float[] afWant, bool bNear, out int nStates ) {
			List<float[]> States = new List<float[]> { new float[3] };
			List<List<int[]>> Back = new List<List<int[]>>();
			float[] afT = new float[3];
			foreach( KeyValuePair<_CList, float[]> kv in Chain ) {
				List<float[]> Next = new List<float[]>();
				List<int[]> NextBack = new List<int[]>();
				HashSet<ulong> At = new HashSet<ulong>();
				int nOrders = kv.Key == null ? 1 : 1 + kv.Key.Found.Count;
				int[] anOwn = kv.Key == null ? null : Enumerable.Range( 0, kv.Key.N ).Select( t => t * 3 ).ToArray();
				// (an order at a time over all the states, so a full table still holds every state with the lists' own orders)
				for( int o = 0; o < nOrders && Next.Count < ComboStates; o++ ) {
					for( int st = 0; st < States.Count && Next.Count < ComboStates; st++ ) {
						afT[0] = States[st][0]; afT[1] = States[st][1]; afT[2] = States[st][2];
						if( kv.Key == null ) _Add( afT, kv.Value );
						else _AddOrder( afT, kv.Key.Pos[w], o == 0 ? anOwn : kv.Key.Found[o - 1] );
						if( !At.Add( _SumKey( afT[0], afT[1], afT[2] ) ) ) continue;
						Next.Add( (float[])afT.Clone() );
						NextBack.Add( new[] { st, o } );
					}
				}
				Back.Add( NextBack );
				States = Next;
			}
			nStates = States.Count;
#if LMTOOLS
			if( _ComboDiag ) {
				// (the sums at the end, by their steps off: the nearest few)
				Func<float[], long[]> Off = s => new[] { _FStepsL( (float)(s[0] * fMul), afWant[0] ), _FStepsL( (float)(s[1] * fMul), afWant[1] ), _FStepsL( (float)(s[2] * fMul), afWant[2] ) };
				Console.WriteLine( "  combo: nearest sums: " + string.Join( "; ", States.Select( Off ).OrderBy( a => a.Sum( v => Math.Abs( v ) ) ).Select( a => string.Join( " ", a ) ).Distinct().Take( 12 ) ) );
			}
#endif
			List<int[]> Hits = new List<int[]>();
			Func<float[], long> Dist = s => Math.Abs( _FStepsL( (float)(s[0] * fMul), afWant[0] ) ) + Math.Abs( _FStepsL( (float)(s[1] * fMul), afWant[1] ) ) + Math.Abs( _FStepsL( (float)(s[2] * fMul), afWant[2] ) );
			List<int> Ends = Enumerable.Range( 0, States.Count ).Where( i => Dist( States[i] ) == 0 ).Take( ComboNear ).ToList();
			if( Ends.Count == 0 && bNear ) Ends = Enumerable.Range( 1, States.Count - 1 ).Where( i => Dist( States[i] ) < Math.Max( ComboTol, Dist( States[0] ) ) ).OrderBy( i => Dist( States[i] ) ).Take( ComboNear ).ToList();
			foreach( int st in Ends ) {
				int[] an = new int[Chain.Count];
				int cur = st;
				for( int k = Chain.Count - 1; k >= 0; k-- ) { an[k] = Back[k][cur][1]; cur = Back[k][cur][0]; }
				Hits.Add( an );
			}
			return Hits.Count > 0 ? Hits : null;
		}

		// (the average sphere of a segment still off, by pasm's arithmetic on the .ape as it stands)
		// (not a skinned segment's: its model-space positions are not the art's to the bit, gf_jump segment 2)
		static bool _SphereOff( XbMesh Mesh, _SegCtx x ) {
			if( Mesh.Segs[x.Seg].BoneMtxCount > 1 ) return false;
			List<Vec3> All = new List<Vec3>();
			foreach( ApeMaterial m in _KongMtls( x.Ape ) ) _MtlCorners( x.Ape, m, All );
			if( All.Count == 0 ) return false;
			Vec3 c; float fR; bool bBox;
			PasmSphere.Segment( All, out c, out fR, out bBox );
			Vec3 W = Mesh.Segs[x.Seg].Sphere.Pos;
			return !bBox && (c.X != W.X || c.Y != W.Y || c.Z != W.Z);
		}
		static bool _MtlOff( XbMesh Mesh, XbMaterial m ) { return m.Clusters.Count > 0 && _MtlSumRight( Mesh, m, null, null ) == 0; }

		// A material of several lists: orders of each that keep its segment's sum (nTol: or leave it so many steps off, for SphereFit), the lists
		// gone through together.  True: written, the material right and every segment and material that was right still so...
		static List<KeyValuePair<_CList, int[]>> s_NearChain;
		static XbMaterial s_NearOf;
		static bool _ComboMaterial( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, XbMaterial m, int nTol ) {
			Dictionary<XbCluster, _CList> Of = new Dictionary<XbCluster, _CList>();
			string sEach = "";
			foreach( _SegCtx x in Ctxs ) foreach( _Redo r in x.Redos ) {
				if( !m.Clusters.Contains( r.Cluster ) || Of.ContainsKey( r.Cluster ) ) continue;
				_CList L = _MakeCList( Mesh, x, r );
				if( L == null ) continue;
				bool bSegNow = _SegSumRight( Mesh, x.Seg, x.Ape );
				L.Tol = bSegNow && !_SegBoxLike( Mesh, x.Seg, x.Ape ) ? Math.Max( 0, nTol ) : 0;
				// (nTol -1: a small list's orders whatever its segment's sum, which the segment's other lists must then give again)
				bool bFree = nTol < 0 && L.N <= ComboWhole && x.Redos.Count > 1;
				string sNote = _Combos( Mesh, L, new[] { bSegNow && !bFree, false }, ComboKeep, 1, true );
				// (those that keep the segment's sum first)
				if( L.Tol > 0 ) { float[] afT = new float[3]; L.Found = L.Found.OrderBy( o => _SumIs( L, 0, o, afT ) ? 0 : 1 ).ToList(); }
				_ComboNote( "{0} material {1} seg {2} list at {3} ({4} faces{5}): {6}", Mesh.Name, Mesh.Materials.IndexOf( m ), x.Seg, L.C.ListStart, L.N, bSegNow ? ", segment right" : "", sNote );
				Of[r.Cluster] = L;
			}
			List<KeyValuePair<_CList, float[]>> Chain = new List<KeyValuePair<_CList, float[]>>();
			int nCorners = 0;
			foreach( XbCluster c in m.Clusters ) {
				List<int[]> K = _KnownOrder( Mesh, c );
				nCorners += K.Count * 3;
				_CList L;
				if( Of.TryGetValue( c, out L ) ) { Chain.Add( new KeyValuePair<_CList, float[]>( L, null ) ); sEach += " " + (L.Found.Count + 1); }
				else { Chain.Add( new KeyValuePair<_CList, float[]>( null, _Flat( K.SelectMany( t => t ).Select( i => _VPos( Mesh, c.VB, i ) ).ToList() ) ) ); sEach += " -"; }
			}
			int nStates;
			List<int[]> Hits = _ComboChain( Chain, 1, (float)(1f / (float)nCorners), new[] { m.AveragePos.X, m.AveragePos.Y, m.AveragePos.Z }, nTol == 0, out nStates );
			_ComboNote( "{0} material {1}: {2} lists (segments within {6} steps), orders each{3}, {4} sums: {5}", Mesh.Name, Mesh.Materials.IndexOf( m ), m.Clusters.Count, sEach, nStates, Hits == null ? "none right" : Hits.Count + " found (" + string.Join( " ", Hits[0] ) + ")", nTol );
			if( Hits == null ) return false;
			// (none right: the nearest kept, for _ClimbMaterial to start from.  grd1amb1_00 material 0: 1 step off in z in every sum,
			// where the lists' own orders are hundreds off)
			{
				float[] afS = new float[3];
				for( int k = 0; k < Chain.Count; k++ ) { if( Chain[k].Key == null ) _Add( afS, Chain[k].Value ); else _AddOrder( afS, Chain[k].Key.Pos[1], Hits[0][k] == 0 ? Enumerable.Range( 0, Chain[k].Key.N ).Select( t => t * 3 ).ToArray() : Chain[k].Key.Found[Hits[0][k] - 1] ); }
				float fM = (float)(1f / (float)nCorners);
				if( (float)(afS[0] * fM) != m.AveragePos.X || (float)(afS[1] * fM) != m.AveragePos.Y || (float)(afS[2] * fM) != m.AveragePos.Z ) {
					s_NearChain = Enumerable.Range( 0, Chain.Count ).Where( k => Hits[0][k] > 0 ).Select( k => new KeyValuePair<_CList, int[]>( Chain[k].Key, Chain[k].Key.Found[Hits[0][k] - 1] ) ).ToList();
					s_NearOf = m;
					return false;
				}
			}
			Dictionary<_SegCtx, uint[]> Was = Ctxs.ToDictionary( x => x, x => x.Ape.Indices.ToArray() );
			Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
			Dictionary<_SegCtx, bool> SumWas = Ctxs.ToDictionary( x => x, x => _SegSumRight( Mesh, x.Seg, x.Ape ) ), OffWas = Ctxs.ToDictionary( x => x, x => _SphereOff( Mesh, x ) );
			Vec3[][] Pos0 = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
			List<XbMaterial> Had = Mesh.Materials.Where( mm => mm.Clusters.Count > 0 && _MtlSumRight( Mesh, mm, null, null ) == 1 ).ToList();
			foreach( int[] anO in Hits ) {
				bool bDone = true;
				for( int k = 0; k < anO.Length && bDone; k++ ) if( anO[k] > 0 && !_WriteCombo( Mesh, Chain[k].Key, Chain[k].Key.Found[anO[k] - 1] ) ) bDone = false;
				if( bDone && (_MtlSumRight( Mesh, m, null, null ) != 1 || Had.Any( mm => _MtlSumRight( Mesh, mm, null, null ) != 1 )) ) bDone = false;
				if( bDone && nTol == 0 && Ctxs.Any( x => SumWas[x] && !_SegSumRight( Mesh, x.Seg, x.Ape ) ) ) bDone = false;
				if( bDone && nTol < 0 ) foreach( _SegCtx x in Ctxs ) {
					if( !SumWas[x] || _SegSumRight( Mesh, x.Seg, x.Ape ) ) continue;
					XbCluster Own = x.Redos.Select( r => r.Cluster ).FirstOrDefault( c => m.Clusters.Contains( c ) );
					bool bBack = _SphereOff( Mesh, x ) && _ComboSegments( Mesh, f, new List<_SegCtx> { x }, new HashSet<int> { x.Seg }, Own ) && !_SphereOff( Mesh, x );
					_ComboNote( "{0} material {1}: segment {2}'s sum given up for it: {3}", Mesh.Name, Mesh.Materials.IndexOf( m ), x.Seg, bBack ? "given again by its other lists" : "not given again" );
					if( !bBack ) { bDone = false; break; }
				}
				if( bDone && nTol != 0 ) {
					SphereFit.Fit( Mesh, _FitSegs );
					List<int> Lost = Ctxs.Where( x => !OffWas[x] && _SphereOff( Mesh, x ) ).Select( x => x.Seg ).ToList();
					_ComboNote( "{0} material {1}: one way written, segments the positions do not put right: {2}", Mesh.Name, Mesh.Materials.IndexOf( m ), Lost.Count == 0 ? "none" : string.Join( " ", Lost ) );
					if( Lost.Count > 0 ) bDone = false;
				}
				if( bDone ) return true;
				for( int s = 0; s < Pos0.Length; s++ ) for( int i = 0; i < Pos0[s].Length; i++ ) f.Segments[s].Verts[i].Pos = Pos0[s][i];
				foreach( var kv in Was ) for( int k = 0; k < kv.Value.Length; k++ ) kv.Key.Ape.Indices[k] = kv.Value[k];
				_FinalOrder = new Dictionary<XbCluster, List<int[]>>( WasFinal );
			}
			return false;
		}

		// How often of 300 near orders drawn, legal or not, a list brings the sum w (0 the segment's, 1 the material's) nearer...
		static int _Pull( _CList L, int w ) {
			Random Rng = new Random( L.C.ListStart * 7919 + L.N );
			float[] afT = new float[3];
			Func<double> Off = () => {
				double f = 0;
				for( int j = 0; j < 3; j++ ) f += FixedMath.Log2( 1 + Math.Abs( (double)_FStepsL( (float)(afT[j] * L.Mul[w]), L.Want[w][j] ) ) );
				return f;
			};
			int[] an0 = Enumerable.Range( 0, L.N ).Select( t => t * 3 ).ToArray(), an = new int[L.N];
			_SumIs( L, w, an0, afT );
			double f0 = Off();
			int n = 0;
			for( int nTry = 0; nTry < 300; nTry++ ) {
				Array.Copy( an0, an, L.N );
				for( int k = 1 + Rng.Next( 10 ); k > 0; k-- ) {
					int a = Rng.Next( L.N ), b = Math.Max( 0, Math.Min( L.N - 1, a + Rng.Next( 31 ) - 15 ) );
					if( a != b ) _Apply( an, new _Chg { Kind = 1, A = a, B = b } );
				}
				_SumIs( L, w, an, afT );
				if( Off() < f0 ) n++;
			}
			return n;
		}
		// (a material of several lists that no combination gives: climbed, a list at a time, each from where the ones before it have
		// brought the sum, its segment's sum kept)
		public static bool ComboInTurn = true;
		public static int ComboTurnFixed;
		public static int ComboClimbLists = 6, ComboFreeLists = 4;
		static HashSet<ulong> _ClimbedFrom = new HashSet<ulong>();
		static bool _ClimbMaterial( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, XbMaterial m ) {
			if( ComboClimb <= 0 ) return false;
			// (from the same orders once: it would come to the same end)
			ulong nKey = (ulong)Mesh.Materials.IndexOf( m );
			foreach( XbCluster c in m.Clusters ) nKey = (nKey ^ _OrderHash( _KnownOrder( Mesh, c ) )) * 1099511628211UL;
			foreach( _SegCtx x in Ctxs ) nKey = nKey * 31 + (_SegSumRight( Mesh, x.Seg, x.Ape ) ? 1UL : 0UL);
			if( !_ClimbedFrom.Add( nKey ) ) return false;
			var Rs = Ctxs.SelectMany( x => x.Redos.Where( r => m.Clusters.Contains( r.Cluster ) && r.Mtl.NumIndices >= 36 ).Select( r => new KeyValuePair<_SegCtx, _Redo>( x, r ) ) ).ToList();
			Dictionary<_SegCtx, uint[]> Was = Ctxs.ToDictionary( x => x, x => x.Ape.Indices.ToArray() );
			Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
			if( s_NearChain != null && s_NearOf == m ) foreach( var kv in s_NearChain ) _WriteCombo( Mesh, kv.Key, kv.Value );
			s_NearChain = null;
			// (which list: the one whose order, legal or not, brings the sum nearer the oftenest, by a few hundred drawn; most lists cannot
			// move the axis that is off at all: a sum inside one power of two takes each corner rounded to the same step in any order
			// (grd1amb1_00 material 0: 2 of its 16 lists).  From where the last climb left the sum, those climbed from there left out)
			Dictionary<XbCluster, int> Climbed = new Dictionary<XbCluster, int>();
			for( int nClimb = 0; nClimb < ComboClimbLists * ComboSweeps; nClimb++ ) {
				_CList L = null;
				int nMost = 0;
				string sPull = "";
				foreach( var kv in Rs ) {
					int nTimes;
					Climbed.TryGetValue( kv.Value.Cluster, out nTimes );
					if( nTimes >= ComboSweeps ) continue;
					_CList l = _MakeCList( Mesh, kv.Key, kv.Value );
					if( l == null ) continue;
					int nPull = _Pull( l, 1 );
					sPull += " s" + kv.Key.Seg + ":" + nPull;
					if( nTimes > 0 ) nPull /= 2;
					if( nPull > nMost ) { nMost = nPull; L = l; }
				}
				if( L == null ) break;
				int nSeed;
				Climbed.TryGetValue( L.C, out nSeed );
				bool bSegNow = _SegSumRight( Mesh, L.X.Seg, L.X.Ape );
				L.Near = new List<KeyValuePair<long, int[]>>();
				string sNote = _Climb( Mesh, L, new[] { bSegNow, true }, nSeed, 1 );
				_ComboNote( "{0} material {1} seg {2} list at {3}: climbed {4}; nearest {5} (lists' pull{6})", Mesh.Name, Mesh.Materials.IndexOf( m ), L.X.Seg, L.C.ListStart, sNote, L.Near.Count > 0 ? L.Near[0].Key.ToString() : "-", sPull );
				Climbed[L.C] = nSeed + 1;
				// (Near holds only orders nearer than any before)
				int[] anO = L.Found.Count > 0 ? L.Found[0] : L.Near.Count > 0 ? L.Near[0].Value : null;
				if( anO == null || !_WriteCombo( Mesh, L, anO ) ) continue;
				if( bSegNow && !_SegSumRight( Mesh, L.X.Seg, L.X.Ape ) ) break;
				if( _MtlSumRight( Mesh, m, null, null ) == 1 ) return true;
				Climbed.Clear();
			}
			// (none with the segments held: a list whose segment has others climbed without its segment's sum, which those must give again)
			if( _MtlSumRight( Mesh, m, null, null ) != 1 ) {
				Vec3[][] Pos0 = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
				var Free = Rs.Where( q => q.Key.Redos.Count > 1 ).Select( q => new KeyValuePair<_SegCtx, _CList>( q.Key, _MakeCList( Mesh, q.Key, q.Value ) ) ).Where( q => q.Value != null && _SegSumRight( Mesh, q.Key.Seg, q.Key.Ape ) )
					.Select( q => new KeyValuePair<int, _CList>( _Pull( q.Value, 1 ), q.Value ) ).Where( q => q.Key > 0 ).OrderByDescending( q => q.Key ).Take( ComboFreeLists ).ToList();
				foreach( var kv in Free ) for( int nSeed = 0; nSeed < ComboSweeps; nSeed++ ) {
					_CList L = kv.Value;
					L.Found.Clear();
					string sNote = _Climb( Mesh, L, new[] { false, true }, nSeed, 1 );
					bool bBack = false;
					if( L.Found.Count > 0 ) {
						uint[] anWas = L.X.Ape.Indices.ToArray();
						Dictionary<XbCluster, List<int[]>> Final0 = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
						if( _WriteCombo( Mesh, L, L.Found[0] ) && _MtlSumRight( Mesh, m, null, null ) == 1 ) {
							if( _SegSumRight( Mesh, L.X.Seg, L.X.Ape ) ) bBack = true;
							else {
								SphereFit.Fit( Mesh, _FitSegs );
								bBack = !_SphereOff( Mesh, L.X );
								if( !bBack ) {
									for( int s = 0; s < Pos0.Length; s++ ) for( int i = 0; i < Pos0[s].Length; i++ ) f.Segments[s].Verts[i].Pos = Pos0[s][i];
									bBack = _ComboSegments( Mesh, f, new List<_SegCtx> { L.X }, new HashSet<int> { L.X.Seg }, L.C ) && !_SphereOff( Mesh, L.X );
								}
							}
						}
						if( !bBack ) {
							for( int s = 0; s < Pos0.Length; s++ ) for( int i = 0; i < Pos0[s].Length; i++ ) f.Segments[s].Verts[i].Pos = Pos0[s][i];
							for( int k = 0; k < anWas.Length; k++ ) L.X.Ape.Indices[k] = anWas[k];
							_FinalOrder = Final0;
						}
					}
					_ComboNote( "{0} material {1} seg {2} list at {3} without its segment's sum: climbed {4}{5}", Mesh.Name, Mesh.Materials.IndexOf( m ), L.X.Seg, L.C.ListStart, sNote, L.Found.Count == 0 ? "" : bBack ? "; the segment given again" : "; the segment not given again" );
					if( bBack ) return true;
				}
			}
			Action Undo = () => {
				foreach( var kv in Was ) for( int k = 0; k < kv.Value.Length; k++ ) kv.Key.Ape.Indices[k] = kv.Value[k];
				_FinalOrder = new Dictionary<XbCluster, List<int[]>>( WasFinal );
			};
			Undo();
			// (none by the pull: from the lists' own orders, each list in turn, the biggest first, whatever its pull.  A list none of whose drawn
			// orders brings the sum nearer can still end it once the others have moved it: grzzboss_00 material 3, whose lists pull 3 0 0 0
			// and which the fourth puts right; --nocombointurn)
			if( ComboInTurn ) {
				var Rb = Rs.OrderByDescending( q => q.Value.Mtl.NumIndices ).Take( ComboClimbLists ).ToList();
				for( int nSweep = 0; nSweep < ComboSweeps; nSweep++ ) {
					foreach( var kv in Rb ) {
						_CList L = _MakeCList( Mesh, kv.Key, kv.Value );
						if( L == null ) continue;
						bool bSegNow = _SegSumRight( Mesh, L.X.Seg, L.X.Ape );
						L.Near = new List<KeyValuePair<long, int[]>>();
						string sNote = _Climb( Mesh, L, new[] { bSegNow, true }, nSweep, 1 );
						_ComboNote( "{0} material {1} seg {2} list at {3}, in turn: climbed {4}; nearest {5}", Mesh.Name, Mesh.Materials.IndexOf( m ), L.X.Seg, L.C.ListStart, sNote, L.Near.Count > 0 ? L.Near[0].Key.ToString() : "-" );
						int[] anO = L.Found.Count > 0 ? L.Found[0] : L.Near.Count > 0 ? L.Near[0].Value : null;
						if( anO == null ) continue;
						if( !_WriteCombo( Mesh, L, anO ) || (bSegNow && !_SegSumRight( Mesh, L.X.Seg, L.X.Ape )) ) { nSweep = ComboSweeps; break; }
						if( _MtlSumRight( Mesh, m, null, null ) == 1 ) { ComboTurnFixed++; return true; }
					}
				}
				Undo();
			}
			return false;
		}
		// The segments off, and the materials of one list (Keep: a list whose order stays, _ComboMaterial's)...
		static bool _ComboSegments( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, HashSet<int> SegOff, XbCluster Keep ) {
			bool bAny = false;
			Func<List<XbMaterial>> Rights = () => Mesh.Materials.Where( m => m.Clusters.Count > 0 && _MtlSumRight( Mesh, m, null, null ) == 1 ).ToList();
			foreach( _SegCtx x in Ctxs ) {
				bool bSeg = SegOff.Contains( x.Seg ) && _SphereOff( Mesh, x );
				List<_CList> Ls = x.Redos.Select( r => _MakeCList( Mesh, x, r ) ).Where( L => L != null && L.C != Keep ).ToList();
				bool bMtl = Ls.Any( L => L.M.Clusters.Count == 1 && _MtlOff( Mesh, L.M ) );
				if( !bSeg && !bMtl ) continue;
				bool bSegNow = _SegSumRight( Mesh, x.Seg, x.Ape );
				uint[] anWas = x.Ape.Indices.ToArray();
				Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
				List<XbMaterial> Had = Rights();
				bool bDone = false;
				Vec3[][] Pos0 = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
				Action Undo = () => {
					for( int s = 0; s < Pos0.Length; s++ ) for( int i = 0; i < Pos0[s].Length; i++ ) f.Segments[s].Verts[i].Pos = Pos0[s][i];
					for( int k = 0; k < anWas.Length; k++ ) x.Ape.Indices[k] = anWas[k];
					_FinalOrder = new Dictionary<XbCluster, List<int[]>>( WasFinal );
				};
				// (one list alone: the segment's sum, and its material's where it had it or is the material's only one)
				foreach( _CList L in Ls ) {
					int nM = _MtlSumRight( Mesh, L.M, null, null );
					bool bM = nM == 1 || (nM == 0 && L.M.Clusters.Count == 1);
					if( !bSeg && !(nM == 0 && L.M.Clusters.Count == 1) ) continue;
					if( bSeg && Mesh.Bones.Count > 0 ) L.Near = new List<KeyValuePair<long, int[]>>();
					string sNote = _Combos( Mesh, L, new[] { bSeg || bSegNow, bM }, 1, 0, false );
					if( L.Near != null ) sNote += "; nearer: " + string.Join( " ", L.Near.Select( q => q.Key ) );
					_ComboNote( "{0} seg {1} list at {2} ({3} faces; segment {4}, material {5}{6}): {7}", Mesh.Name, x.Seg, L.C.ListStart, L.N, bSeg ? "off" : bSegNow ? "right" : "not by its sum", nM == 1 ? "right" : nM == 0 ? "off" : "-", L.M.Clusters.Count == 1 ? " its only list" : "", sNote );
					if( L.Found.Count == 0 || !_WriteCombo( Mesh, L, L.Found[0] ) ) { L.Found.Clear(); continue; }
					bDone = true;
					if( bSeg ) break;
				}
				// (the lists together, each held to its own material's sum)
				bool bClimbed = false;
				Action Together = () => {
					if( !bSeg || bDone || Ls.Count < 2 ) return;
					uint[] an1 = x.Ape.Indices.ToArray();
					Vec3[][] Pos1 = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
					Dictionary<XbCluster, List<int[]>> Final1 = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
					Action Back1 = () => {
						for( int s = 0; s < Pos1.Length; s++ ) for( int k = 0; k < Pos1[s].Length; k++ ) f.Segments[s].Verts[k].Pos = Pos1[s][k];
						for( int k = 0; k < an1.Length; k++ ) x.Ape.Indices[k] = an1[k];
						_FinalOrder = new Dictionary<XbCluster, List<int[]>>( Final1 );
					};
					for( s_nComboSeed = 0; s_nComboSeed < (bClimbed ? ComboAgain : 1) && !bDone; s_nComboSeed++ ) {
					foreach( _CList L in Ls ) {
						int nM = _MtlSumRight( Mesh, L.M, null, null );
						_Combos( Mesh, L, new[] { false, nM == 1 || (nM == 0 && L.M.Clusters.Count == 1) }, ComboKeep, 0, true );
					}
					List<KeyValuePair<_CList, float[]>> Chain = new List<KeyValuePair<_CList, float[]>>();
					foreach( ApeMaterial m in _KongMtls( x.Ape ) ) {
						_CList L = Ls.FirstOrDefault( l => l.R.Mtl == m );
						List<Vec3> Fix = new List<Vec3>();
						if( L == null ) _MtlCorners( x.Ape, m, Fix );
						Chain.Add( new KeyValuePair<_CList, float[]>( L, _Flat( Fix ) ) );
					}
					int nStates;
					List<int[]> Hits = _ComboChain( Chain, 0, Ls[0].Mul[0], Ls[0].Want[0], Mesh.Bones.Count > 0, out nStates );
					_ComboNote( "{0} seg {1}: {2} lists together, orders each {3}, {4} sums: {5}", Mesh.Name, x.Seg, Ls.Count, string.Join( " ", Ls.Select( l => l.Found.Count + 1 ) ), nStates, Hits == null ? "none right" : Hits.Count + " to try" );
					if( Hits != null ) foreach( int[] anO in Hits ) {
						bDone = true;
						for( int k = 0; k < anO.Length && bDone; k++ ) if( anO[k] > 0 && !_WriteCombo( Mesh, Chain[k].Key, Chain[k].Key.Found[anO[k] - 1] ) ) bDone = false;
						if( bDone && !Had.All( m => _MtlSumRight( Mesh, m, null, null ) == 1 ) ) bDone = false;
						if( bDone && !_SegSumRight( Mesh, x.Seg, x.Ape ) ) {
							SphereFit.Fit( Mesh, _FitSegs );
							bDone = !_SphereOff( Mesh, x );
						}
						if( bDone ) break;
						Back1();
					}
					}
					s_nComboSeed = 0;
				};
				Together();
				// (still off: climbed, a list at a time, each from where the ones before it have brought the segment; a list whose material is
				// its alone and off first, then the biggest)
				if( ComboClimb > 0 && !bDone && !s_bNatural ) {
					Func<_CList, bool> OwnOff = l => l.M.Clusters.Count == 1 && _MtlSumRight( Mesh, l.M, null, null ) == 0;
					
					for( int nSweep = 0; nSweep < (bSeg ? ComboSweeps : 1) && !bDone; nSweep++ ) {
						bool bMoved = false;
								// (the lists that can bring the sum nearer, the oftenest first: _Pull; asked again as the sum moves)
								_Redo[] aRedo = Ls.Where( l => l.N >= 12 && (bSeg || OwnOff( l )) ).Select( l => _MakeCList( Mesh, x, l.R ) ).Where( l => l != null )
									.Select( l => new KeyValuePair<int, _CList>( OwnOff( l ) ? 1000 + l.N : _Pull( l, 0 ), l ) ).Where( q => q.Key > 0 ).OrderByDescending( q => q.Key ).Select( q => q.Value.R ).ToArray();
						foreach( _Redo r in aRedo ) {
							_CList L = _MakeCList( Mesh, x, r );
							if( L == null ) continue;
							int nM = _MtlSumRight( Mesh, L.M, null, null );
							bool bOwn = nM == 0 && L.M.Clusters.Count == 1;
							if( !bSeg && !bOwn ) continue;
							L.Near = new List<KeyValuePair<long, int[]>>();
							long nNow = _SegSumSteps( Mesh, x.Seg, x.Ape ).Sum( v => Math.Abs( v ) );
							string sNote = _Climb( Mesh, L, new[] { bSeg || bSegNow, nM == 1 || bOwn }, nSweep );
							_ComboNote( "{0} seg {1} list at {2}, {3} steps off: climbed {4}; nearest {5}", Mesh.Name, x.Seg, L.C.ListStart, nNow, sNote, L.Near.Count > 0 ? L.Near[0].Key.ToString() : "-" );
							int[] anO = L.Found.Count > 0 ? L.Found[0] : bSeg && L.Near.Count > 0 && (bOwn || L.Near[0].Key < nNow) ? L.Near[0].Value : null;
							if( anO == null ) continue;
							if( !_WriteCombo( Mesh, L, anO ) || !Had.All( m => _MtlSumRight( Mesh, m, null, null ) == 1 ) ) { Undo(); bMoved = false; break; }
							bMoved = true;
							if( L.Found.Count > 0 && bSeg ) break;
						}
						if( !bMoved ) continue;
						bDone = bSeg ? _SegSumRight( Mesh, x.Seg, x.Ape ) : true;
						if( bSeg && !bDone && Mesh.Bones.Count > 0 ) {
							Vec3[][] PosNow = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
							SphereFit.Fit( Mesh, _FitSegs );
							bDone = !_SphereOff( Mesh, x );
							if( !bDone ) for( int s = 0; s < PosNow.Length; s++ ) for( int i = 0; i < PosNow[s].Length; i++ ) f.Segments[s].Verts[i].Pos = PosNow[s][i];
						}
					}
					// (climbed near: the lists together once more, from the orders they were climbed to.  gomkskiff02: one step of y left)
					if( !bDone && bSeg ) {
						Ls = x.Redos.Select( r => _MakeCList( Mesh, x, r ) ).Where( L => L != null && L.C != Keep ).ToList();
						bClimbed = true;
						Together();
					}
					if( !bDone ) Undo();
				}
				// (an order that only comes nearer, the rest by positions: grdggltch00 segment 2, 2 steps off in x, which its
				// positions cannot give, and 1 in z, which no order gives with the positions chosen, but others do)
				if( bSeg && !bDone ) {
					foreach( var kv in Ls.Where( L => L.Near != null ).SelectMany( L => L.Near.Select( q => new KeyValuePair<_CList, KeyValuePair<long, int[]>>( L, q ) ) ).OrderBy( q => q.Value.Key ).Take( ComboNear ) ) {
						if( _WriteCombo( Mesh, kv.Key, kv.Value.Value ) && Had.All( m => _MtlSumRight( Mesh, m, null, null ) == 1 ) ) {
							SphereFit.Fit( Mesh, _FitSegs );
							bDone = !_SphereOff( Mesh, x );
						}
						if( bDone ) { _ComboNote( "{0} seg {1}: right by positions from an order {2} steps off", Mesh.Name, x.Seg, kv.Value.Key ); break; }
						Undo();
					}
				}
				if( bDone && ((bSeg && !_SegSumRight( Mesh, x.Seg, x.Ape )) || (bSegNow && !_SegSumRight( Mesh, x.Seg, x.Ape )) || Had.Any( m => _MtlSumRight( Mesh, m, null, null ) != 1 )) ) bDone = false;
				if( bDone ) { bAny = true; continue; }
				Undo();
			}
			return bAny;
		}

		// The mesh put right where it is still off (SegOff: the segments whose spheres are).  True: something written...
		// A list solved without the collision data only: strips, indices and first uses as compiled, and some faces off their collision
		// packets' order (grmggrunt00 list 7240: 10 of 153 leaves).  From that order, one legal change after another (a swap, a move, a
		// turn: strips and first uses held, as _Climb), taken when the faces come no further off the packets, uphill by temperature:
		// the measure is the pairs of one packet the wrong way round and the faces from another corner...
		public static bool PacketSeat = true;			// (--nopacketseat)
		public static int PacketSeatTries = 1000000, PacketSeatSeeds = 8;
		public static int PacketSeats, PacketSeatsLeft;
		static int _PacketsOff( _CList L, int[] an ) {
			int nOff = 0;
			for( int r = 0; r < L.Runs.Length; r++ ) L.RunN[r] = 0;
			for( int i = 0; i < L.KeyN.Length; i++ ) L.KeyN[i] = 0;
			for( int i = 0; i < an.Length; i++ ) {
				// (faces of one key take its collision triangles in turn)
				int f = an[i] / 3, q = L.KeyOf[f];
				if( q < 0 || L.KeyN[q] >= L.KeyT[q].Length ) continue;
				int[] a = L.KeyT[q][L.KeyN[q]++];
				if( L.O0[f][an[i] % 3] != a[2] ) nOff++;
				int n = L.RunN[a[0]]++;
				int[] R = L.Runs[a[0]];
				for( int j = 0; j < n; j++ ) if( R[j] > a[1] ) nOff++;
				R[n] = a[1];
			}
			return nOff;
		}
		static void _PacketSeatPass( XbMesh Mesh, List<_SegCtx> Ctxs ) {
			s_CutsOff.Clear();
			foreach( _SegCtx x in Ctxs ) foreach( _Redo r in x.Redos ) {
				if( r.Mtl.Layers.Count > 0 && r.Mtl.Layers[0].TwoSided != 0 ) continue;
				List<int[]> O = _KnownOrder( Mesh, r.Cluster );
				if( O == null || _SegCollOrderOk( Mesh, r.Cluster, O ) ) continue;
				_CList L = _MakeCList( Mesh, x, r );
				if( L == null ) { _ComboNote( "packetseat: {0} seg {1} list at {2}: off its packets, no list of it", Mesh.Name, x.Seg, r.Cluster.ListStart ); continue; }
				_CollFaces CF = _CollOf( Mesh, r.Cluster );
				Dictionary<_CollFace, int> KeyNo = new Dictionary<_CollFace, int>();
				L.KeyOf = L.O0.Select( t => { _CollFace F; int n; if( !CF.ByFace.TryGetValue( _RotKeyN( t[0], t[1], t[2] ), out F ) ) return -1; if( !KeyNo.TryGetValue( F, out n ) ) KeyNo[F] = n = KeyNo.Count; return n; } ).ToArray();
				L.KeyT = KeyNo.OrderBy( q => q.Value ).Select( q => q.Key.T ).ToArray();
				L.KeyN = new int[L.KeyT.Length];
				L.Runs = CF.Last.Select( q => new int[L.N] ).ToArray();
				L.RunN = new int[L.Runs.Length];
				int N = L.N;
				int[] an0 = Enumerable.Range( 0, N ).Select( t => t * 3 ).ToArray(), anBest = null;
				if( !s_CutsOff.ContainsKey( x.Seg ) ) s_CutsOff[x.Seg] = _CutsOff( Mesh, x );
				int nOff0 = _PacketsOff( L, an0 ), nBest = nOff0, nAsked = 0, nLegal = 0;
				bool bOpen = _WithList( Mesh, L, () => {
					int[] anFrom = (int[])an0.Clone();
					int nFrom = nOff0;
					// (each seed goes on from the best met so far)
					for( int nSeed = 0; nSeed < PacketSeatSeeds && nBest > 0; nSeed++ ) {
						Random Rnd = new Random( 7919 * N + nSeed );
						int[] an = (int[])anFrom.Clone(), anT = new int[N];
						int nNow = nFrom;
						for( int t = 0; t < PacketSeatTries && nBest > 0; t++ ) {
							double fT = 1.2 * (1 - (double)t / PacketSeatTries) + 0.1;
							int nPick = Rnd.Next( 10 ), a = Rnd.Next( N );
							Array.Copy( an, anT, N );
							if( nPick == 0 ) _Apply( anT, new _Chg { Kind = 2, A = a, B = 1 + Rnd.Next( 2 ) } );
							else {
								int nR = nPick < 6 ? 5 : nPick < 9 ? 25 : N, nLen = Rnd.Next( 3 ) == 0 ? 1 + Rnd.Next( 8 ) : 1;
								if( a + nLen > N ) continue;
								int b = Math.Max( 0, Math.Min( N - nLen, a + Rnd.Next( 2 * nR + 1 ) - nR ) );
								if( a == b ) continue;
								if( nLen == 1 && Rnd.Next( 4 ) == 0 ) _Apply( anT, new _Chg { Kind = 0, A = a, B = b } );
								else {
									// (a run of faces to another place)
									if( b > a ) Array.Copy( an, a + nLen, anT, a, b - a ); else Array.Copy( an, b, anT, b + nLen, a - b );
									Array.Copy( an, a, anT, b, nLen );
								}
							}
							int nOff = _PacketsOff( L, anT );
							if( nOff > nNow && Rnd.NextDouble() >= FixedMath.Exp( (nNow - nOff) / fT ) ) continue;
							nAsked++;
							if( L.Twice ? !StripOrder.Perfect( _Decode( L, anT ) ) : !_QuickLegal( L, anT ) ) continue;
							nLegal++;
							int[] z = an; an = anT; anT = z;
							nNow = nOff;
							if( nOff < nBest ) { nBest = nOff; anBest = (int[])an.Clone(); }
						}
						if( anBest != null ) { anFrom = (int[])anBest.Clone(); nFrom = nBest; }
						_ComboNote( "packetseat:   seed {0}: ends at {1}, best {2}", nSeed, nNow, nBest );
					}
					// (LMTOOLS: the faces still off)
#if LMTOOLS
					if( _ComboDiag && nBest > 0 ) {
						int[] an = anBest ?? an0;
						for( int i = 0; i < N; i++ ) {
							int[] F = L.O0[an[i] / 3]; int q = L.KeyOf[an[i] / 3], r0 = an[i] % 3;
							Console.WriteLine( "    seat {0}: {1},{2},{3} {4}", i, F[r0], F[(r0 + 1) % 3], F[(r0 + 2) % 3], q < 0 ? "-" : string.Join( " ", L.KeyT[q].Select( z => "p" + z[0] + "#" + z[1] + (z[2] != F[r0] ? "*" + z[2] : "") ) ) );
						}
					}
#endif
				}, true );
				bool bTaken = false;
				if( nBest == 0 && anBest != null ) bTaken = _WriteCombo( Mesh, L, anBest );
				if( bTaken ) PacketSeats++; else PacketSeatsLeft++;
				_ComboNote( "packetseat: {0} seg {1} list at {2}: {3} faces, off its packets {4} -> {5} ({6} legal of {7} asked){8}{9}", Mesh.Name, x.Seg, r.Cluster.ListStart, N, nOff0, nBest, nLegal, nAsked, bOpen ? "" : ", not opened", bTaken ? ", written" : "" );
			}
		}
		static bool _ComboPass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, HashSet<int> SegOff, int[] anPhases ) {
			bool bAny = false;
			s_nClimbs = 0;
			foreach( int nPhase in anPhases ) {
				// Phase 0: the segments still off, and the materials of one list; phase 1: the materials of several...
				// (phase 2: the lists that are Max's spheres, PrimOrder.cs)
				if( nPhase == 2 ) {
					if( _PrimPass( Mesh, Ctxs, SegOff ) ) bAny = true;
					// (then the lists by the orders their vertices' numbers tell, UseOrder.cs, in place of changes to the ones found)
					if( UseOrder.On ) {
						if( _NaturalAll( Mesh, f, Ctxs, SegOff ) ) bAny = true;
						s_bNatural = true;
						try {
							if( _ComboSegments( Mesh, f, Ctxs, SegOff, null ) ) bAny = true;
							foreach( XbMaterial m in Mesh.Materials ) if( m.Clusters.Count > 1 && _MtlOff( Mesh, m ) && (_ComboMaterial( Mesh, f, Ctxs, m, 0 ) || (ComboTol > 0 && Mesh.Bones.Count > 0 && _ComboMaterial( Mesh, f, Ctxs, m, ComboTol ))) ) bAny = true;
						} finally { s_bNatural = false; }
					}
				} else if( nPhase == 3 ) {
					if( _NoDrawPlacePass( Mesh, f, Ctxs, SegOff ) ) bAny = true;
				} else if( nPhase == 0 ) {
					if( _ComboSegments( Mesh, f, Ctxs, SegOff, null ) ) bAny = true;
				} else {
					foreach( XbMaterial m in Mesh.Materials ) {
						if( m.Clusters.Count < 2 || !_MtlOff( Mesh, m ) ) continue;
						if( _ComboMaterial( Mesh, f, Ctxs, m, 0 ) || (ComboTol > 0 && Mesh.Bones.Count > 0 && _ComboMaterial( Mesh, f, Ctxs, m, ComboTol )) || (ComboWhole > 0 && _ComboMaterial( Mesh, f, Ctxs, m, -1 )) || _ClimbMaterial( Mesh, f, Ctxs, m ) ) bAny = true;
					}
				}
			}
			return bAny;
		}
		// After SphereFit: the mesh's spheres and material averages as pasm will make them; where one is off, _ComboPass
		// (from the fitted positions: a segment put right by them is held as it is), and the fit again.  Kept only where more comes out right than before and no material is lost...
		static void _ComboFinish( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
			_ComboFinishAll( Mesh, f, Ctxs );
			// (what is left off, for _SiblingPass)
			_MtlOffLast.Clear(); _SegOffLast = 0;
			if( !ComboOrder || KeepLightMaps || Mesh.GameCube || Ctxs.Count == 0 ) return;
			// (by every combination of its lists' local changes, SumChain.cs)
			if( SumChain && _ChainPass( Mesh, f, Ctxs ) ) _FitSpheresAndLightmapUVs( Mesh, f );
			_SegOffLast = Ctxs.Count( x => _SphereOff( Mesh, x ) );
			_MtlOffLast.AddRange( Enumerable.Range( 0, Mesh.Materials.Count ).Where( m => _MtlOff( Mesh, Mesh.Materials[m] ) ) );
		}
		static void _ComboFinishAll( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
#if LMTOOLS
			_ComboRef( Mesh, Ctxs );
#endif
			if( !ComboOrder || KeepLightMaps || Mesh.GameCube || Ctxs.Count == 0 ) return;
			HashSet<int> SegOff = new HashSet<int>( Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => x.Seg ) );
			List<int> MtlOff = Enumerable.Range( 0, Mesh.Materials.Count ).Where( m => _MtlOff( Mesh, Mesh.Materials[m] ) ).ToList();
			if( SegOff.Count == 0 && MtlOff.Count == 0 ) return;
			_ComboNote( "{0}: segments off {1}; materials off {2}", Mesh.Name, string.Join( " ", SegOff ), string.Join( " ", MtlOff ) );
			_ChgKnown.Clear(); _ClimbedFrom.Clear();
			s_CutsOff = Ctxs.ToDictionary( x => x.Seg, x => _CutsOff( Mesh, x ) );
			if( s_CutsOff.Any( q => q.Value.Count > 0 ) ) _ComboNote( "{0}: collision nodes not divided as the master's before the pass: {1}", Mesh.Name, string.Join( " ", s_CutsOff.Where( q => q.Value.Count > 0 ).Select( q => "s" + q.Key + ":" + q.Value.Count ) ) );
			Vec3[][] Fitted = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
			uint[][] aIdx = f.Segments.Select( g => g.Indices.ToArray() ).ToArray();
			Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
			Action<Vec3[][]> Put = a => { for( int s = 0; s < a.Length; s++ ) for( int i = 0; i < a[s].Length; i++ ) f.Segments[s].Verts[i].Pos = a[s][i]; };
			List<int> MtlHad = Enumerable.Range( 0, Mesh.Materials.Count ).Where( m => Mesh.Materials[m].Clusters.Count > 0 && _MtlSumRight( Mesh, Mesh.Materials[m], null, null ) == 1 ).ToList();
			// (the segments first; where something is left, again from the start with the materials first: gormdrcirc's segment 9 put right
			// takes its material 0 where no combination gives it, while the material first leaves the segment to be put right with it held)
			int nBest = SegOff.Count + MtlOff.Count;
			Dictionary<ApeSegment, List<ApeMaterial>> WasMtls = Ctxs.ToDictionary( x => x.Ape, x => x.Ape.Materials.ToList() ), BestMtls = null;
			Action Back = () => {
				foreach( var kv in WasMtls ) { kv.Key.Materials.Clear(); kv.Key.Materials.AddRange( kv.Value ); }
				Put( Fitted );
				for( int s = 0; s < aIdx.Length; s++ ) for( int k = 0; k < aIdx[s].Length; k++ ) f.Segments[s].Indices[k] = aIdx[s][k];
				_FinalOrder = new Dictionary<XbCluster, List<int[]>>( WasFinal );
			};
			Vec3[][] BestPos = null;
			uint[][] BestIdx = null;
			Dictionary<XbCluster, List<int[]>> BestFinal = null;
			foreach( int[] anPhases in new[] { new[] { 2 }, new[] { 3 }, new[] { 0, 1 }, new[] { 1, 0, 1 } } ) {
				if( nBest == 0 ) break;
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_CHAINONLY" ) != null ) break;
#endif
				if( (anPhases[0] == 3 && (!NoDrawPlaces || SegOff.Count == 0)) || (anPhases[0] == 2 && !PrimOrder) || (anPhases[0] == 1 && (SegOff.Count == 0 || MtlOff.Count == 0)) ) continue;
				if( _ComboPass( Mesh, f, Ctxs, SegOff, anPhases ) ) {
					_FitSpheresAndLightmapUVs( Mesh, f );
					int nMtlLeft = MtlOff.Count( m => _MtlOff( Mesh, Mesh.Materials[m] ) );
					HashSet<int> Left = new HashSet<int>( Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => x.Seg ) );
					bool bKeep = Left.IsSubsetOf( SegOff ) && MtlHad.All( m => _MtlSumRight( Mesh, Mesh.Materials[m], null, null ) == 1 ) && Left.Count + nMtlLeft < nBest + (anPhases[0] == 2 ? 1 : 0);		// (Max's own order kept where it costs nothing)
					_ComboNote( "{0}: segments off {1} -> {2}, materials off {3} -> {4}: {5}", Mesh.Name, SegOff.Count, Left.Count, MtlOff.Count, nMtlLeft, bKeep ? "kept" : "not kept" );
					if( bKeep ) {
						nBest = Left.Count + nMtlLeft;
						BestPos = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
						BestIdx = f.Segments.Select( g => g.Indices.ToArray() ).ToArray();
						BestFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
						BestMtls = Ctxs.ToDictionary( x => x.Ape, x => x.Ape.Materials.ToList() );
					}
				} else _ComboNote( "{0}: nothing found", Mesh.Name );
				// (what the spheres' orders put right is kept to go on from)
				if( (anPhases[0] == 2 || anPhases[0] == 3) && BestPos != null ) {
					Fitted = BestPos; aIdx = BestIdx; WasFinal = BestFinal; WasMtls = BestMtls;
					Back();
					SegOff = new HashSet<int>( Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => x.Seg ) );
					MtlOff = MtlOff.Where( m => _MtlOff( Mesh, Mesh.Materials[m] ) ).ToList();
					MtlHad = Enumerable.Range( 0, Mesh.Materials.Count ).Where( m => Mesh.Materials[m].Clusters.Count > 0 && _MtlSumRight( Mesh, Mesh.Materials[m], null, null ) == 1 ).ToList();
					continue;
				}
				Back();
			}
			if( BestPos != null ) {
				ComboFixed++;
				Fitted = BestPos; aIdx = BestIdx; WasFinal = BestFinal; WasMtls = BestMtls;
				Back();
				return;
			}
			ComboLeft++;
		}

#if LMTOOLS
		// UNPASM_RESUMEAPE=<folder>: every list's order, and every other material's, taken from that folder's .ape of the mesh (an
		// earlier run's file) and no order searched: a late pass tried in seconds on what a full run left...
		static ApeFile _ResumeApe;
		static string _TriSet( IEnumerable<uint[]> T ) {
			return string.Join( ";", T.Select( t => t[0] < t[1] && t[0] < t[2] ? t[0] + "," + t[1] + "," + t[2] : t[1] < t[2] ? t[1] + "," + t[2] + "," + t[0] : t[2] + "," + t[0] + "," + t[1] ).OrderBy( s => s, StringComparer.Ordinal ) );
		}
		static List<uint[]> _ApeTris( ApeSegment g, ApeMaterial m ) {
			List<uint[]> L = new List<uint[]>();
			for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) L.Add( new[] { g.Indices[k], g.Indices[k + 1], g.Indices[k + 2] } );
			return L;
		}
		static void _ResumeOpen( XbMesh Mesh ) {
			_ResumeApe = null;
			string sDir = Environment.GetEnvironmentVariable( "UNPASM_RESUMEAPE" );
			if( sDir == null ) return;
			string sFile = System.IO.Path.Combine( sDir, Mesh.Name + ".ape" );
			if( System.IO.File.Exists( sFile ) ) _ResumeApe = ApeFile.Read( System.IO.File.ReadAllBytes( sFile ) );
		}
		static List<int[]> _ResumeOrder( XbMesh Mesh, XbCluster c, List<uint[]> Tris, List<int[]> VBTris ) {
			if( _ResumeApe == null || c.Seg >= _ResumeApe.Segments.Count || _ResumeApe.Segments.Count != Mesh.Segs.Count ) return null;
			ApeSegment g = _ResumeApe.Segments[c.Seg];
			string sSet = _TriSet( Tris );
			foreach( ApeMaterial m in g.Materials ) {
				if( m.NumIndices != Tris.Count * 3 ) continue;
				List<uint[]> T = _ApeTris( g, m );
				if( _TriSet( T ) != sSet ) continue;
				bool[] abUsed = new bool[Tris.Count];
				List<int[]> O = new List<int[]>();
				foreach( uint[] t in T ) {
					for( int k = 0; k < Tris.Count; k++ ) {
						if( abUsed[k] ) continue;
						int r = Array.IndexOf( Tris[k], t[0] );
						if( r < 0 || Tris[k][(r + 1) % 3] != t[1] || Tris[k][(r + 2) % 3] != t[2] ) continue;
						abUsed[k] = true;
						O.Add( new[] { VBTris[k][r], VBTris[k][(r + 1) % 3], VBTris[k][(r + 2) % 3] } );
						break;
					}
				}
				return O;
			}
			Console.WriteLine( "  resume: {0} seg {1} list at {2}: no material of these triangles in the earlier file", Mesh.Name, c.Seg, c.ListStart );
			return null;
		}
		// (the triangles out of line between ours and the other order, and the smallest sets of them that go to the other order's places
		// legally: which changes hang together)
		static void _ComboAtoms( XbMesh Mesh, _SegCtx x, _CList L, int[] anRef ) {
			int N = L.N;
			int[] anAt = new int[N], anTurn = new int[N];		// (each of our triangles' place in the other order)
			for( int i = 0; i < N; i++ ) { anAt[anRef[i] / 3] = i; anTurn[anRef[i] / 3] = anRef[i] % 3; }
			int[] anLen = new int[N], anPrev = new int[N];
			for( int i = 0; i < N; i++ ) { anLen[i] = 1; anPrev[i] = -1; for( int j = 0; j < i; j++ ) if( anAt[j] < anAt[i] && anLen[j] + 1 > anLen[i] ) { anLen[i] = anLen[j] + 1; anPrev[i] = j; } }
			HashSet<int> In = new HashSet<int>();
			for( int i = Array.IndexOf( anLen, anLen.Max() ); i >= 0; i = anPrev[i] ) In.Add( i );
			List<int> D = Enumerable.Range( 0, N ).Where( i => !In.Contains( i ) || anTurn[i] != 0 ).ToList();
			Func<List<int>, int[]> Make = S => {
				List<int> O = Enumerable.Range( 0, N ).Where( i => !S.Contains( i ) ).ToList();
				foreach( int s in S.OrderBy( q => anAt[q] ) ) {
					int nAfter = -1;
					for( int i = 0; i < O.Count; i++ ) if( (In.Contains( O[i] ) || S.Contains( O[i] )) && anAt[O[i]] < anAt[s] && (nAfter < 0 || anAt[O[i]] > anAt[O[nAfter]]) ) nAfter = i;
					O.Insert( nAfter + 1, s );
				}
				return O.Select( i => i * 3 + (S.Contains( i ) ? anTurn[i] : 0) ).ToArray();
			};
			List<List<int>> Atoms = new List<List<int>>();
			float[] afT = new float[3];
			List<string> Out = new List<string>();
			Action<List<int>> Try = S => {
				if( Atoms.Any( a => a.All( S.Contains ) ) ) return;
				int[] an = Make( S );
				if( !_ComboLegal( Mesh, L, an ) ) return;
				Atoms.Add( S );
				string s = "";
				for( int w = 0; w < 2; w++ ) {
					_SumIs( L, w, an, afT );
					s += string.Format( " {0} {1} {2} {3}", w == 0 ? "seg" : "mtl", _FStepsL( (float)(afT[0] * L.Mul[w]), L.Want[w][0] ), _FStepsL( (float)(afT[1] * L.Mul[w]), L.Want[w][1] ), _FStepsL( (float)(afT[2] * L.Mul[w]), L.Want[w][2] ) );
				}
				Out.Add( "{" + string.Join( ", ", S.Select( i => i + "->" + Array.FindIndex( an, c => c / 3 == i ) + (anTurn[i] != 0 ? "t" + anTurn[i] : "") ) ) + "}" + s );
			};
			for( int a = 0; a < D.Count; a++ ) Try( new List<int> { D[a] } );
			for( int a = 0; a < D.Count; a++ ) for( int b = a + 1; b < D.Count; b++ ) Try( new List<int> { D[a], D[b] } );
			if( D.Count <= 30 ) for( int a = 0; a < D.Count; a++ ) for( int b = a + 1; b < D.Count; b++ ) for( int c = b + 1; c < D.Count; c++ ) Try( new List<int> { D[a], D[b], D[c] } );
			if( D.Count <= 16 ) for( int a = 0; a < D.Count; a++ ) for( int b = a + 1; b < D.Count; b++ ) for( int c = b + 1; c < D.Count; c++ ) for( int d = c + 1; d < D.Count; d++ ) Try( new List<int> { D[a], D[b], D[c], D[d] } );
			Console.WriteLine( "  comboatom: {0} seg {1} list at {2} ({3} faces): {4} out of line, in no set found {5}; {6}", Mesh.Name, x.Seg, L.C.ListStart, N, D.Count, string.Join( " ", D.Where( i => !Atoms.Any( a => a.Contains( i ) ) ) ), string.Join( "; ", Out ) );
		}
		// UNPASM_COMBOREF=<folder>: every list's order beside that of another file of the mesh with the same vertices: is that one legal by our
		// rules, and which of its differences can be taken one after the other, each legal, from ours...
		static void _ComboRef( XbMesh Mesh, List<_SegCtx> Ctxs ) {
			string sDir = Environment.GetEnvironmentVariable( "UNPASM_COMBOREF" );
			if( sDir == null ) return;
			ApeFile Was = _ResumeApe;
			_ResumeApe = ApeFile.Read( System.IO.File.ReadAllBytes( System.IO.Path.Combine( sDir, Mesh.Name + ".ape" ) ) );
			foreach( _SegCtx x in Ctxs ) foreach( _Redo r in x.Redos ) {
				_CList L = _MakeCList( Mesh, x, r );
				if( L == null ) continue;
				List<int[]> Ref = _ResumeOrder( Mesh, L.C, r.Orig, Mesh.Triangles( L.C ) );
				if( Ref == null ) continue;
				int[] anRef = new int[L.N], an = Enumerable.Range( 0, L.N ).Select( t => t * 3 ).ToArray();
				bool[] abUsed = new bool[L.N];
				bool bAll = true;
				for( int t = 0; t < L.N; t++ ) {
					int k = Enumerable.Range( 0, L.N ).FirstOrDefault( q => !abUsed[q] && L.O0[q].Contains( Ref[t][0] ) && L.O0[q].Contains( Ref[t][1] ) && L.O0[q].Contains( Ref[t][2] ) );
					abUsed[k] = true;
					anRef[t] = k * 3 + Math.Max( 0, Array.IndexOf( L.O0[k], Ref[t][0] ) );
				}
				if( anRef.SequenceEqual( an ) ) continue;
				float[] afT = new float[3];
				bool bOpen = _WithList( Mesh, L, () => {
					List<int[]> O = _Decode( L, anRef );
					string sLegal = (StripOrder.FirstUseOk( O ) ? "" : " first uses") + (_SegCollOrderOk( Mesh, L.C, O ) ? "" : " collision") + (StripOrder.Perfect( O ) ? "" : " strips") + (StripOrder.IndicesRight( O ) ? "" : " indices");
					// (a face at a time from the front: the triangle the other order has at the first place that differs, moved there)
					int nSteps = 0, nBad = 0;
					List<string> Sums = new List<string>();
					string sSum = "";
					for( int i = 0; i < L.N; i++ ) {
						if( an[i] == anRef[i] ) continue;
						int j = Array.FindIndex( an, i, c => c / 3 == anRef[i] / 3 );
						int[] a2 = (int[])an.Clone();
						_Apply( a2, new _Chg { Kind = 1, A = j, B = i } );
						a2[i] = anRef[i];
						bool bOK = _ComboLegal( Mesh, L, a2 );
						nSteps++; if( !bOK ) nBad++;
						an = a2;
						string s = "";
						for( int w = 0; w < 2; w++ ) {
							_SumIs( L, w, an, afT );
							s += string.Format( " {0}{1} {2} {3}", w == 0 ? "seg " : " mtl ", _FStepsL( (float)(afT[0] * L.Mul[w]), L.Want[w][0] ), _FStepsL( (float)(afT[1] * L.Mul[w]), L.Want[w][1] ), _FStepsL( (float)(afT[2] * L.Mul[w]), L.Want[w][2] ) );
						}
						if( s != sSum || !bOK ) Sums.Add( string.Format( "{0}->{1}{2}{3}", j, i, bOK ? "" : " NOT LEGAL", s ) );
						sSum = s;
					}
					_ComboAtoms( Mesh, x, L, anRef );
					Console.WriteLine( "  comboref: {0} seg {1} list at {2} ({3} faces): the other order {4}; {5} steps, {6} not legal on the way: {7}", Mesh.Name, x.Seg, L.C.ListStart, L.N, sLegal == "" ? "legal" : "NOT legal:" + sLegal, nSteps, nBad, string.Join( "; ", Sums ) );
				} );
				if( !bOpen ) Console.WriteLine( "  comboref: {0} seg {1} list at {2}: not opened", Mesh.Name, x.Seg, L.C.ListStart );
			}
			_ResumeApe = Was;
		}
		static void _ResumeRest( XbMesh Mesh, ApeFile f ) {
			if( _ResumeApe == null || _ResumeApe.Segments.Count != f.Segments.Count ) return;
			int nDiff = 0;
			for( int s = 0; s < f.Segments.Count; s++ ) foreach( ApeMaterial m in f.Segments[s].Materials ) {
				string sSet = _TriSet( _ApeTris( f.Segments[s], m ) );
				ApeMaterial From = _ResumeApe.Segments[s].Materials.FirstOrDefault( q => q.NumIndices == m.NumIndices && _TriSet( _ApeTris( _ResumeApe.Segments[s], q ) ) == sSet );
				if( From == null ) { nDiff++; continue; }
				// (a list CopySeat put in order in this run keeps it)
				if( _CopySeated.Contains( s + ":" + string.Join( ",", _ApeTris( f.Segments[s], m ).First().OrderBy( i => i ) ) ) ) continue;
				for( int k = 0; k < m.NumIndices; k++ ) f.Segments[s].Indices[(int)m.FirstIndex + k] = _ResumeApe.Segments[s].Indices[(int)From.FirstIndex + k];
			}
			if( nDiff > 0 ) Console.WriteLine( "  resume: {0}: {1} materials not in the earlier file", Mesh.Name, nDiff );
			// (a list written on copies of its vertices was not found by its own when it was asked for, and was searched: its known order
			// is made the one the .ape has now, else a late pass works from an order that is not written.  grdhshady01 segment 36)
			foreach( _SegCtx x in _SegCtxs ) foreach( _Redo r in x.Redos ) {
				if( r.Written == null || !_FinalOrder.ContainsKey( r.Cluster ) ) continue;
				List<int[]> VBT = Mesh.Triangles( r.Cluster ), O = new List<int[]>();
				if( VBT.Count != r.Orig.Count || r.Tris.Count != r.Orig.Count ) continue;
				bool[] abW = new bool[r.Written.Count], abO = new bool[r.Orig.Count];
				foreach( uint[] t in _ApeTris( x.Ape, r.Mtl ) ) {
					int e = Enumerable.Range( 0, r.Written.Count ).FirstOrDefault( q => !abW[q] && r.Written[q].OrderBy( i => i ).SequenceEqual( t.OrderBy( i => i ) ) );
					uint[] a = t.Select( i => r.Tris[e][Math.Max( 0, Array.IndexOf( r.Written[e], i ) )] ).ToArray();
					int o = Enumerable.Range( 0, r.Orig.Count ).FirstOrDefault( q => !abO[q] && r.Orig[q].OrderBy( i => i ).SequenceEqual( a.OrderBy( i => i ) ) );
					abW[e] = abO[o] = true;
					O.Add( a.Select( i => VBT[o][Math.Max( 0, Array.IndexOf( r.Orig[o], i ) )] ).ToArray() );
				}
				if( abO.All( q => q ) ) _FinalOrder[r.Cluster] = O; else Console.WriteLine( "  resume: {0} seg {1} list at {2}: its written order not read back", Mesh.Name, x.Seg, r.Cluster.ListStart );
			}
		}
#endif
	}
}
