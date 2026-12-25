// NvStrip.cs - NVIDIA's NvTriStrip as pasm links it (Lib/NvTriStrip: Swingin' Ape's copy of the library), ported line
// for line so the order it hands triangles back in can be reproduced: pasm's Xbox meshes run every display list of
// 12 or more triangles through GenerateStrips( indices, cache 24, min strip 12, no stitching ) (MLMaterial.cpp
// BuildPrimitiveGroups(), MLMesh_PC.cpp).  Only the face order matters here, so strips come back as their faces (in
// strip order, degenerates left out) and the list as its faces...
//
// Modification History:
// 12/11/26 Claude      One source for unpasm and lmtools: UNPASM_NOFIRSTUSE, UNPASM_FUBUDGET, UNPASM_NOVBSEED, the
//                      diagnostic prints (UNPASM_WINDINGDIAG, UNPASM_FUDIAG) and Generate behind LMTOOLS.
// 12/17/26 Claude      StripOrder.Refine: a solved order's faces put in the collision data's order and first corners.
// 12/18/26 Claude      StripOrder.Solve: a search among the orders whose first uses are in the VB's index order (_VBSkeleton),
//                      in the collision data's order, and for one that gives the material's average position.
// 12/25/26 Claude      A list's order against the compiled one, round by round (FirstOdd), strips told apart index by index and rules on which strip
//                      comes first: for lmtools' walkjoind.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	// An input order for a display list that NvTriStrip turns into the compiled one: the compiled list's faces (corners
	// as stored) and strips' faces (corners as sets; a strip doesn't keep the art's rotation), searched for from the
	// compiled order by moving and rotating the faces at the first place the output differs...
	static class StripOrder {
		public static int Solved, Unsolved, Already, FromVB, FromInvert, WindingFixed, WindingLeft, FUSolved, FULeft, FromVBSearch, FromVBSearchColl, VBSearchLeft, VBSkeletonNone;
		// (set by the decompiler: the first-use order is wanted for meshes, not for world volumes, whose data files number
		// triangles in the decompiled order and set the lightmapped order with their own lines)
		public static bool FirstUseWanted = true;
		public static string LastPrefix = "";
		// (set by the decompiler for StripInvert: the compiled strips' indices, and the first vertex the list brought into its VB
		// where the other lists of the VB tell it: -1 for the top run of the list's own indices)
		public static List<int[]> TargetStrips;
		public static bool DupOwn = true, CollAlready = true;
		public static int DupSolved;
		static bool s_bInvertDup;
		public static int LoOverride = -1;
		public static bool UseInvert = true;
		public static bool SkelCorner = false;		// (off by default since o22: it lost gowrtablet1 and gwdmwpnp101, a valid order that is not the art's; --skelcorner turns it on) (the first-use skeleton takes a face that can go from its collision corner over an earlier one that can't; --noskelcorner)...
		public static int InvertBudget = 1500;
		// A list left with the collision data where a strip's first face comes after its second in their collision packet: the
		// stripper started that strip on the first face, so it stood at a reset point, but the packet puts the second before it,
		// and the search keeps the first face at the reset point it found it on.  The first face's place in the packet left out
		// gives an order; there the second face (and any of its packet that must) is put before it and the first face on at each
		// later reset point of the first round, and the search goes on from that order, the packets kept (grmmmortr00 597, 951,
		// 1305, 1659: strip face 97 at reset point 68 commits the strip 97..114, 79..96, 61..78; with 98 put before it, at 79 or
		// 91 it still does).  --nolatestart: off...
		public static bool LateStart = true;
		// (LateStartAll: where an order is held to a sum and the first late start found misses it, every other reset point and first
		// face is tried for one that gives it, the first found kept otherwise: grmmmortr00 seg 7.  --nolatestartall: the first found...)
		public static bool LateStartAll = true;
		// (HintStart: a list solved without the collision data only is searched with it once more, from the order found without it
		// (StripInvert.StartPref): that order's strips are right, its packets' orders and first corners not; --nohintstart: off...)
		public static bool HintStart = true;
		public static int HintTried, HintSolved;
		// (TwinColl: a list not solved with the collision data that holds two faces on the same corners the same way round is searched
		// again with the two's collision triangles exchanged (at most two such pairs: three more searches); off: StripInvert.TwinRelabel does it inside the search; --twincoll...)
		public static bool TwinColl = false;
		public static int TwinCollTried, TwinCollSolved;
		// (LateRing: a ring strip's first face put at a reset point's start near it; off: grdzzobby00 1783 not solved by it, 19 searches; --latering...)
		public static bool LateRing = false;
		public static int LateRingFound;
		// (an order keeps the collision packets' orders and brings the list's own vertices in in index order, each face turned
		// as given or, without a collision corner, any way that does: as StripInvert._Valid)
		static bool _OrderValid( List<int> Ord, int[] Rot, List<int[]> FA, int[][] aInfo, int nLo ) {
			Dictionary<int, int> Last = new Dictionary<int, int>();
			HashSet<int> Seen = new HashSet<int>();
			int nNext = nLo;
			foreach( int id in Ord ) {
				int[] f = FA[id];
				int[] Inf = aInfo[id];
				if( Inf != null ) {
					int nLast;
					if( Last.TryGetValue( Inf[0], out nLast ) && Inf[1] < nLast ) return false;
					Last[Inf[0]] = Inf[1];
				}
				int nNew = f.Count( v => v >= nLo && !Seen.Contains( v ) );
				if( nNew == 0 ) continue;
				bool bOK = false;
				for( int nTurn = 0; nTurn < 3 && !bOK; nTurn++ ) {
					if( nTurn > 0 && Inf != null ) break;
					int r = (Rot[id] + nTurn) % 3, n = nNext;
					bOK = true;
					HashSet<int> S2 = new HashSet<int>();
					for( int k = 0; k < 3; k++ ) {
						int v = f[(r + k) % 3];
						if( v >= nLo && !Seen.Contains( v ) && S2.Add( v ) ) { if( v != n ) { bOK = false; break; } n++; }
					}
				}
				if( !bOK ) return false;
				foreach( int v in f ) if( v >= nLo ) Seen.Add( v );
				nNext += nNew;
			}
			return true;
		}
		public static int LateStartTried, LateStartFound;
		public static string InvertNote = "";

		// How many drawn triangles (strips and list, corners in drawn order, rotation aside) the input's NvTriStrip
		// output has that the compiled faces don't, plus the reverse: 0 when every face is drawn the way it should be,
		// whatever the order...
		static int _WindingOff( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> P ) {
			Dictionary<string, int> Want = new Dictionary<string, int>();
			foreach( int[] f in ListFaces.Concat( StripFaces ) ) { string k = _Rot( f[0], f[1], f[2] ); int n; Want[k] = (Want.TryGetValue( k, out n ) ? n : 0) + 1; }
			List<string> GS, GL;
			_RunDrawnRot( P, out GS, out GL );
			int nOff = 0;
			foreach( string k in GS.Concat( GL ) ) { int n; if( Want.TryGetValue( k, out n ) && n > 0 ) Want[k] = n - 1; else nOff++; }
			return nOff + Want.Values.Sum();
		}

		static void _RunDrawnRot( List<int[]> P, out List<string> GotStrip, out List<string> GotList ) {
			Dictionary<int, int> First = new Dictionary<int, int>();
			int[] anIn = new int[P.Count * 3];
			for( int t = 0; t < P.Count; t++ ) {
				for( int k = 0; k < 3; k++ ) {
					int n;
					if( !First.TryGetValue( P[t][k], out n ) ) { n = t * 3 + k; First[P[t][k]] = n; }
					anIn[t * 3 + k] = n;
				}
			}
			int[] ToVB = new int[P.Count * 3];
			foreach( var kv in First ) ToVB[kv.Value] = kv.Key;
			List<List<int[]>> S;
			List<int[]> L;
			NvStrip.GenerateDrawn( anIn, 24, 12, out S, out L );
			GotList = L.Select( f => _Rot( ToVB[f[0]], ToVB[f[1]], ToVB[f[2]] ) ).ToList();
			GotStrip = S.SelectMany( s => s ).Select( f => _Rot( ToVB[f[0]], ToVB[f[1]], ToVB[f[2]] ) ).ToList();
		}

		// For an input whose order isn't the compiled one: the faces NvTriStrip would draw the other way round (a strip
		// flips a face wound against its neighbours: grmppreda00) are reversed going in, one at a time and kept where that
		// leaves fewer faces drawn wrong, so they come out drawn as compiled.  abFree: the faces that may be reversed
		// (those without collision, which pasm makes from the input's winding).  Returns the input changed, or null when
		// nothing was drawn wrong or it couldn't be put right...
		public static List<int[]> FixWinding( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> Input, bool[] abFree ) {
			int nOff = _WindingOff( ListFaces, StripFaces, Input );
			if( nOff == 0 ) return null;
			List<int[]> Cur = Input.Select( f => (int[])f.Clone() ).ToList();
			HashSet<string> Want = new HashSet<string>( ListFaces.Concat( StripFaces ).Select( f => _Rot( f[0], f[1], f[2] ) ) );
			for( int nPass = 0; nPass < 4 && nOff > 0; nPass++ ) {
				bool bChanged = false;
				// (the faces to try: those drawn compiled that this input's output doesn't draw, as they go in now, and
				// those whose reverse is compiled: a back-to-back pair)
				List<string> GS, GL;
				_RunDrawnRot( Cur, out GS, out GL );
				List<string> Missing = ListFaces.Concat( StripFaces ).Select( g => _Rot( g[0], g[1], g[2] ) ).ToList();
				foreach( string k in GS.Concat( GL ) ) Missing.Remove( k );
				HashSet<string> MissingSet = new HashSet<string>( Missing );
				for( int i = 0; i < Cur.Count && nOff > 0; i++ ) {
					if( !abFree[i] ) continue;
					int[] f = Cur[i];
					if( !MissingSet.Contains( _Rot( f[0], f[1], f[2] ) ) && !Want.Contains( _Rot( f[0], f[2], f[1] ) ) ) continue;
					Cur[i] = new[] { f[0], f[2], f[1] };
					int nNew = _WindingOff( ListFaces, StripFaces, Cur );
					if( nNew < nOff ) {
						nOff = nNew;
						bChanged = true;
					} else {
						Cur[i] = f;
					}
				}
				if( !bChanged ) break;
#if LMTOOLS
			}
			if( Environment.GetEnvironmentVariable( "UNPASM_WINDINGDIAG" ) != null ) {
				int nCand = Enumerable.Range( 0, Input.Count ).Count( i => abFree[i] && Want.Contains( _Rot( Input[i][0], Input[i][2], Input[i][1] ) ) );
				int nCandAll = Enumerable.Range( 0, Input.Count ).Count( i => Want.Contains( _Rot( Input[i][0], Input[i][2], Input[i][1] ) ) );
				Console.WriteLine( "  winding: {0} tris: {1} drawn wrong at first, {2} after; faces whose reverse is compiled {3}, of them out of collision {4}", Input.Count, _WindingOff( ListFaces, StripFaces, Input ), nOff, nCandAll, nCand );
				List<string> GS, GL;
				_RunDrawnRot( Input, out GS, out GL );
				List<string> W = ListFaces.Concat( StripFaces ).Select( f => _Rot( f[0], f[1], f[2] ) ).ToList(), G = GS.Concat( GL ).ToList();
				List<string> OnlyW = W.ToList(), OnlyG = new List<string>();
				foreach( string k in G ) if( !OnlyW.Remove( k ) ) OnlyG.Add( k );
				Console.WriteLine( "    compiled only: {0}; drawn only: {1}; candidates: {2}", string.Join( " ", OnlyW ), string.Join( " ", OnlyG ),
					string.Join( " ", Enumerable.Range( 0, Input.Count ).Where( i => Want.Contains( _Rot( Input[i][0], Input[i][2], Input[i][1] ) ) ).Select( i => i + ":" + string.Join( ",", Input[i] ) + (abFree[i] ? "" : "(coll)") ) ) );
#endif
			}
			if( nOff == 0 ) {
				WindingFixed++;
				return Cur;
			}
			WindingLeft++;
			return null;
		}

		// The faces (indices into Input) to take out of a display list so that what's left, through NvTriStrip, draws
		// every face as compiled: those it draws the other way round, taken out until none is (a list of fewer than 12
		// triangles isn't stripped, so the faces taken out draw as they go in).  Null when none can be found...
		public static List<int> FacesApart( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> Input ) {
			List<int> Apart = new List<int>();
			for( int nPass = 0; nPass < 4; nPass++ ) {
				List<int> Keep = Enumerable.Range( 0, Input.Count ).Where( i => !Apart.Contains( i ) ).ToList();
				List<int[]> P = Keep.Select( i => Input[i] ).ToList();
				// (the compiled faces left: as the input's faces are, but drawn as compiled)
				List<string> Want = ListFaces.Concat( StripFaces ).Select( g => _Rot( g[0], g[1], g[2] ) ).ToList();
				foreach( int i in Apart ) Want.Remove( _Rot( Input[i][0], Input[i][1], Input[i][2] ) );
				List<string> GS, GL;
				_RunDrawnRot( P, out GS, out GL );
				List<string> Missing = Want.ToList();
				foreach( string k in GS.Concat( GL ) ) Missing.Remove( k );
				if( Missing.Count == 0 ) return Apart.Count > 0 && Apart.Count < 12 ? Apart : null;
				// The input faces drawn wrong: compiled as they go in, but not drawn so...
				HashSet<string> MissingSet = new HashSet<string>( Missing );
				List<int> Wrong = Keep.Where( i => MissingSet.Contains( _Rot( Input[i][0], Input[i][1], Input[i][2] ) ) ).ToList();
				if( Wrong.Count == 0 ) return null;
				Apart.AddRange( Wrong );
			}
			return null;
		}

		static List<int[]> _VBSeed( List<int[]> Faces ) {
			// Sorted by corners, newest first; rotated so the corners new to the list so far come in index order, and
			// otherwise as they were...
			List<int[]> Sorted = Faces.OrderBy( f => f.Max() ).ThenBy( f => f[0] + f[1] + f[2] - f.Max() - f.Min() ).ThenBy( f => f.Min() ).ToList();
			HashSet<int> Seen = new HashSet<int>();
			List<int[]> Out = new List<int[]>();
			foreach( int[] f in Sorted ) {
				int[] best = f;
				for( int r = 0; r < 3; r++ ) {
					int[] g = { f[r], f[(r + 1) % 3], f[(r + 2) % 3] };
					List<int> New = g.Where( i => !Seen.Contains( i ) ).ToList();
					bool bAscending = true;
					for( int k = 1; k < New.Count; k++ ) if( New[k] < New[k - 1] ) bAscending = false;
					if( bAscending ) { best = g; break; }
				}
				Out.Add( best );
				foreach( int i in best ) Seen.Add( i );
			}
			return Out;
		}

		// An order whose first uses are in index order from the start: pasm numbered the VB's vertices as the art's triangles
		// first used them, so the triangle that brings in the lowest vertex not yet in comes next, its new corners in index
		// order; the triangles that bring in none (free: Free gets their places) go last, to be moved by the search.  null
		// when no triangle can bring the next vertex in (the VB's numbering is not this list's first use)...
		static List<int[]> _VBSkeleton( List<int[]> Faces, int nLo, int[][] aInfo, out List<int> Ids ) {
			// (Ids: each face's place in Faces; aInfo: a face's collision triangle, whose first corner it gets where the first uses allow)
			List<int[]> Out = new List<int[]>();
			List<int> Left = Enumerable.Range( 0, Faces.Count ).ToList();
			Ids = new List<int>();
			HashSet<int> Seen = new HashSet<int>();
			List<int> Own = Faces.SelectMany( f => f ).Where( v => v >= nLo ).Distinct().OrderBy( v => v ).ToList();
			foreach( int v in Own ) {
				if( Seen.Contains( v ) ) continue;
				int[] Pick = null;
				int nPick = -1, nPickScore = -1;
				for( int t = 0; t < Left.Count; t++ ) {
					int[] f = Faces[Left[t]];
					if( Array.IndexOf( f, v ) < 0 ) continue;
					// (of several that can, the first as compiled; with collision data, one that none of the others goes before in its packet.
					// SkelCorner: before that, one that no face left with a vertex still to come goes before in its packet, then one that can go from its collision
					// triangle's first corner)...
					int[] Inf = aInfo != null ? aInfo[Left[t]] : null;
					int[] g = null;
					bool bCorner = false;
					for( int r = 0; r < 3; r++ ) {
						int[] h = { f[r], f[(r + 1) % 3], f[(r + 2) % 3] };
						List<int> New = h.Where( i => i >= nLo && !Seen.Contains( i ) ).Distinct().ToList();
						bool bOK = New.Count > 0 && New[0] == v;
						for( int k = 1; k < New.Count; k++ ) if( New[k] != New[k - 1] + 1 ) bOK = false;
						if( !bOK ) continue;
						if( g == null ) g = h;
						if( Inf != null && h[0] == Inf[2] ) { g = h; bCorner = true; }
					}
					if( g == null ) continue;
					int nScore = 0;
					if( SkelCorner && Inf != null ) {
						bool bBlocked = false;
						foreach( int u in Left ) if( u != Left[t] && aInfo[u] != null && aInfo[u][0] == Inf[0] && aInfo[u][1] < Inf[1] && Faces[u].Any( i => i >= nLo && !Seen.Contains( i ) ) ) { bBlocked = true; break; }
						nScore = (bBlocked ? 0 : 2) + (bCorner ? 1 : 0);
					}
					bool bEarlier = Pick != null && Inf != null && aInfo[Left[nPick]] != null && Inf[0] == aInfo[Left[nPick]][0] && Inf[1] < aInfo[Left[nPick]][1];
					if( Pick == null || nScore > nPickScore || (nScore == nPickScore && bEarlier) ) { Pick = g; nPick = t; nPickScore = nScore; }
				}
				if( Pick == null ) return null;
				Ids.Add( Left[nPick] );
				Left.RemoveAt( nPick );
				Out.Add( Pick );
				foreach( int i in Pick ) Seen.Add( i );
			}
			foreach( int t in Left ) {
				int[] f = Faces[t];
				if( aInfo != null && aInfo[t] != null && f[0] != aInfo[t][2] ) f = f[1] == aInfo[t][2] ? new[] { f[1], f[2], f[0] } : new[] { f[2], f[0], f[1] };
				Out.Add( (int[])f.Clone() );
				Ids.Add( t );
			}
			return Out;
		}

		// (the faces as compiled, where those given are the art's and some of them drawn the other way round: what the
		// stripper's output is held to; null: the faces given)
		public static List<int[]> DrawnList, DrawnStrip;
		// (does the stripper, given P, draw these list faces and strip faces, as compiled)
		public static bool DrawsAs( List<int[]> P, List<int[]> ListFaces, List<int[]> StripFaces ) {
			List<string> GS, GL;
			_Run( P, out GS, out GL );
			if( GS.Count != StripFaces.Count || GL.Count != ListFaces.Count ) return false;
			for( int i = 0; i < StripFaces.Count; i++ ) if( GS[i] != _Rot( StripFaces[i][0], StripFaces[i][1], StripFaces[i][2] ) ) return false;
			for( int i = 0; i < ListFaces.Count; i++ ) if( GL[i] != _Exact( ListFaces[i][0], ListFaces[i][1], ListFaces[i][2] ) ) return false;
			return true;
		}
		static void _Run( List<int[]> P, out List<string> GotStrip, out List<string> GotList ) {
			Dictionary<int, int> First = new Dictionary<int, int>();
			int[] anIn = new int[P.Count * 3];
			for( int t = 0; t < P.Count; t++ ) {
				for( int k = 0; k < 3; k++ ) {
					int n;
					if( !First.TryGetValue( P[t][k], out n ) ) { n = t * 3 + k; First[P[t][k]] = n; }
					anIn[t * 3 + k] = n;
				}
			}
			int[] ToVB = new int[P.Count * 3];
			foreach( var kv in First ) ToVB[kv.Value] = kv.Key;
			List<List<int[]>> S;
			List<int[]> L;
			NvStrip.GenerateDrawn( anIn, 24, 12, out S, out L );
			GotList = L.Select( f => _Exact( ToVB[f[0]], ToVB[f[1]], ToVB[f[2]] ) ).ToList();
			GotStrip = S.SelectMany( s => s ).Select( f => _Rot( ToVB[f[0]], ToVB[f[1]], ToVB[f[2]] ) ).ToList();
		}
		// (do P's strips come out as the compiled strips' indices, the doubled first index and the swaps' degenerates too: faces
		// drawn alike in the same order can still be written otherwise, grzzboss_00 material 1 segment 13, where the other
		// searches' order put the swap after the first face's partner instead of before it: 2 indices short; true with no
		// compiled strips given or IndexCheck off)...
		public static bool IndexCheck = true;
		public static bool FUIndexCheck = true;		// (the first-use search's orders held to the compiled indices too: --nofuindexcheck)...
		public static bool IndicesRight( List<int[]> P ) { return _IndicesRight( P ); }
		static bool _IndicesRight( List<int[]> P ) {
			if( !IndexCheck || TargetStrips == null || P == null ) return true;
			ListRun Run = FastRun ? ListRun.Last : null;
			if( Run != null && Run.Do( P, false ) ) {
				List<int[]> Got = Run.Sim.OutStrips;
				if( Got.Count != TargetStrips.Count ) return false;
				for( int i = 0; i < Got.Count; i++ ) {
					if( Got[i].Length != TargetStrips[i].Length ) return false;
					for( int j = 0; j < Got[i].Length; j++ ) if( Got[i][j] != TargetStrips[i][j] ) return false;
				}
				return true;
			}
			Dictionary<int, int> First = new Dictionary<int, int>();
			int[] anIn = new int[P.Count * 3];
			for( int t = 0; t < P.Count; t++ ) {
				for( int k = 0; k < 3; k++ ) {
					int n;
					if( !First.TryGetValue( P[t][k], out n ) ) { n = t * 3 + k; First[P[t][k]] = n; }
					anIn[t * 3 + k] = n;
				}
			}
			int[] ToVB = new int[P.Count * 3];
			foreach( var kv in First ) ToVB[kv.Value] = kv.Key;
			List<List<int>> Idx;
			List<int[]> L;
			NvStrip.GenerateIndices( anIn, 24, 12, out Idx, out L );
			if( Idx.Count != TargetStrips.Count ) return false;
			for( int i = 0; i < Idx.Count; i++ ) {
				if( Idx[i].Count != TargetStrips[i].Length ) return false;
				for( int j = 0; j < Idx[i].Count; j++ ) if( ToVB[Idx[i][j]] != TargetStrips[i][j] ) return false;
			}
			return true;
		}
		static string _Exact( int a, int b, int c ) { return a + "," + b + "," + c; }
		// (a drawn triangle: corners in order from the least, so the same for each rotation but not the reverse)
		static string _Rot( int a, int b, int c ) {
			if( b < a && b < c ) return _Exact( b, c, a );
			if( c < a && c < b ) return _Exact( c, a, b );
			return _Exact( a, b, c );
		}
		static string _Set( int a, int b, int c ) {
			int t;
			if( a > b ) { t = a; a = b; b = t; }
			if( b > c ) { t = b; b = c; c = t; }
			if( a > b ) { t = a; a = b; b = t; }
			return a + "," + b + "," + c;
		}

		// The input faces (VB indices, each some rotation of a compiled face) in their order, or null when not found
		// within the budget (evaluations)...
		// (the last Solve's measures, for Refine)
		static Func<List<int[]>, long> _LastScore, _LastFirstUse;
		static long _nLastPerfect;
		public static int Refined, RefineKept, RefineRotLeft, RefineOrderLeft;
		public static bool RefineFaceOrder = true;		// (a packet whose order does not hold whole: its faces put right a neighbour pair at a time; --norefinefaceorder)...
		public static bool RefineDiag = Environment.GetEnvironmentVariable( "UNPASM_REFINEDIAG" ) != null;		// (every Refine that leaves a packet out of order: noisy, as Refine runs inside the searches)

		// After Solve found an order P: the same faces put the way pasm's collision data shows the art had them, where the
		// strips still come out as compiled and the first uses no worse.  pasm made the collision triangles from the art's
		// triangles in their order, each from its first corner (MLMesh_Coll.cpp: corners 0, 2, 1), and split them into
		// leaves, and a leaf's into packets, without changing their order: so the triangles of one packet are in the art's
		// order, and each shows its triangle's first corner.  Chain( face ) gives a face's packet (any number that tells
		// packets apart), its place in the packet's run and its first corner, or null for a face not in collision.
		// Returns P itself when nothing was changed...
		// (s_bRefineAsk: only whether all of it can be put so is asked (Good, in Solve): no further than the first face or packet that cannot)
		static bool s_bRefineAsk;
		public static List<int[]> Refine( List<int[]> P, Func<int[], int[]> Chain ) {
			if( P == null || _LastScore == null ) return P;
			int[][] aInfo = new int[P.Count][];
			bool bAny = false;
			for( int t = 0; t < P.Count; t++ ) {
				aInfo[t] = Chain( P[t] );
				if( aInfo[t] != null ) bAny = true;
			}
			if( !bAny ) return P;
			long nFU0 = _LastFirstUse != null ? _LastFirstUse( P ) : 0;
			bool bSum0 = _Sum != null && _Sum( P );		// (an order that gives the material's average position keeps giving it)
			Func<List<int[]>, bool> Holds = N => (_LastFirstUse == null || _LastFirstUse( N ) >= nFU0) && _LastWhole( N ) && (!bSum0 || _Sum( N ));
			List<int[]> Cur = P;
			// The first corners: all at once, else one face at a time...
			bool bRot = false;
			List<int[]> Rot = P.Select( f => (int[])f.Clone() ).ToList();
			for( int t = 0; t < Rot.Count; t++ ) {
				if( aInfo[t] == null || Rot[t][0] == aInfo[t][2] ) continue;
				int[] f = Rot[t];
				Rot[t] = f[1] == aInfo[t][2] ? new[] { f[1], f[2], f[0] } : new[] { f[2], f[0], f[1] };
				bRot = true;
			}
			if( bRot ) {
				if( Holds( Rot ) ) {
					Cur = Rot;
				} else if( P.Count <= 400 ) {
					for( int t = 0; t < P.Count; t++ ) {
						if( Rot[t][0] == Cur[t][0] ) continue;
						List<int[]> One = Cur.Select( f => f ).ToList();
						One[t] = Rot[t];
						if( Holds( One ) ) Cur = One; else { RefineRotLeft++; if( s_bRefineAsk ) return Cur; }
					}
				} else {
					RefineRotLeft++;
					if( s_bRefineAsk ) return Cur;
				}
			}
			// The order within each packet: its faces, in the places they have, in the packet's order...
			Dictionary<int, List<int>> ByPacket = new Dictionary<int, List<int>>();
			for( int t = 0; t < Cur.Count; t++ ) {
				if( aInfo[t] == null ) continue;
				List<int> L;
				if( !ByPacket.TryGetValue( aInfo[t][0], out L ) ) ByPacket[aInfo[t][0]] = L = new List<int>();
				L.Add( t );
			}
			List<int[]> All = Cur.Select( f => f ).ToList();
			int[][] aAllInfo = (int[][])aInfo.Clone();
			bool bMoved = false;
			foreach( List<int> L in ByPacket.Values ) {
				List<int> Sorted = L.OrderBy( t => aInfo[t][1] ).ToList();
				for( int i = 0; i < L.Count; i++ ) {
					if( Sorted[i] != L[i] ) bMoved = true;
					All[L[i]] = Cur[Sorted[i]];
					aAllInfo[L[i]] = aInfo[Sorted[i]];
				}
			}
			if( bMoved ) {
				if( Holds( All ) ) {
					Cur = All;
				} else {
					// (packet by packet)
					foreach( List<int> L in ByPacket.Values ) {
						List<int> Sorted = L.OrderBy( t => aInfo[t][1] ).ToList();
						bool bOff = false;
						for( int i = 0; i < L.Count; i++ ) if( Sorted[i] != L[i] ) bOff = true;
						if( !bOff ) continue;
						List<int[]> One = Cur.Select( f => f ).ToList();
						for( int i = 0; i < L.Count; i++ ) One[L[i]] = Cur[Sorted[i]];
						if( Holds( One ) ) {
							// (the faces changed places: so do their notes)
							int[][] aNew = (int[][])aInfo.Clone();
							for( int i = 0; i < L.Count; i++ ) aNew[L[i]] = aInfo[Sorted[i]];
							aInfo = aNew;
							Cur = One;
						} else if( RefineFaceOrder && L.Count <= 400 ) {
							// (else neighbours swapped, a pair at a time, where the packet's order wants them the other way and the
							// order still holds; left when some pair could not be)...
							bool bSwapped = true;
							for( int nPass = 0; bSwapped && nPass < L.Count; nPass++ ) {
								bSwapped = false;
								for( int i = 0; i + 1 < L.Count; i++ ) {
									int ta = L[i], tb = L[i + 1];
									if( aInfo[ta][1] <= aInfo[tb][1] ) continue;
									List<int[]> Two = Cur.Select( f => f ).ToList();
									Two[ta] = Cur[tb]; Two[tb] = Cur[ta];
									if( !Holds( Two ) ) continue;
									int[][] aNew = (int[][])aInfo.Clone();
									aNew[ta] = aInfo[tb]; aNew[tb] = aInfo[ta];
									aInfo = aNew;
									Cur = Two;
									bSwapped = true;
								}
							}
							int nOff = 0;
							for( int i = 0; i + 1 < L.Count; i++ ) if( aInfo[L[i]][1] > aInfo[L[i + 1]][1] ) nOff++;
							if( nOff > 0 ) {
								RefineOrderLeft++;
								if( s_bRefineAsk ) return Cur;
								if( RefineDiag ) Console.WriteLine( "    refine: packet {0:x}: {1} faces, {2} neighbours still out of order", aInfo[L[0]][0], L.Count, nOff );
							}
						} else {
							RefineOrderLeft++;
							if( s_bRefineAsk ) return Cur;
							if( RefineDiag ) Console.WriteLine( "    refine: packet {0:x}: {1} faces left out of order", aInfo[L[0]][0], L.Count );
						}
					}
				}
			}
			if( Cur != P ) Refined++; else RefineKept++;
			return Cur;
		}

		// (MakeChain: a new Chain, as Refine wants it, for each pass over the faces; Sum: whether an order gives the material's
		// stored average position, the float sum of its corners in order (MLMaterial::CalculateBoundingSphere): of the orders
		// that give the strips and the first uses, one that also gives the sum once put in the collision data's order is
		// taken where one is found.  The order comes back already through Refine...)
		public static bool UsesRule = true;
		public static int UsesRuled;
		static Func<List<int[]>, bool> _Sum;
		static List<int[]> _SumMiss;
		static long _nLastFUPerfect;
		// Whether an order gives the strips and the first uses of the list being solved (for a Sum called from Solve)...
		// (LateStart, above: the strips' first faces that come after their second in the packet, each tried so...)
		static List<int[]> _LateStart( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> TargetStrips, int nLo, int[][] aInfoAll, int nSeed, Func<List<int[]>, bool> Good, out bool bGood, out string sNote ) {
			bGood = false;
			sNote = "";
			if( aInfoAll == null || TargetStrips == null ) return null;
			int NL = ListFaces.Count, N = NL + StripFaces.Count;
			// (each compiled strip's first and second faces: the strips' faces are StripFaces in turn, degenerates out)
			List<int> Starts = new List<int>();
			int nAt = NL;
			foreach( int[] St in TargetStrips ) {
				int nFaces = 0;
				for( int k = 0; k + 2 < St.Length; k++ ) if( St[k] != St[k + 1] && St[k + 1] != St[k + 2] && St[k] != St[k + 2] ) nFaces++;
				if( nFaces >= 2 ) Starts.Add( nAt );
				nAt += nFaces;
			}
			if( nAt != N ) return null;
#if LMTOOLS
			bool bLateDiag2 = Environment.GetEnvironmentVariable( "UNPASM_LATEDIAG" ) != null;
#endif
			int[] FOrd0 = StripInvert.FailOrd, FRot0 = StripInvert.FailRot;		// (the caller's search, before the ones below)
			List<int[]> RMiss = null;
			int[] OrdMiss = null, RotMiss = null;
			string sMiss = "";
			// (the first round's reset points: FindGoodResetPoint's tenths of the way, meshJump counted in float)
			List<int> Resets = new List<int>();
			float fJump = 0f;
			for( int k = 0; k < 9; k++ ) {
				fJump = (float)(fJump + 0.1f);
				int p = (int)((double)(N - 1) * fJump);
				if( !Resets.Contains( p ) ) Resets.Add( p );
			}
			foreach( int t in Starts ) {
				int u = t + 1;
				int[] It = aInfoAll[t], Iu = aInfoAll[u];
				if( It == null || Iu == null || It[0] != Iu[0] || Iu[1] > It[1] ) continue;
				LateStartTried++;
				int[][] aP = (int[][])aInfoAll.Clone();
				aP[t] = new[] { -0x7000000 - t, 0, It[2] };
				bool bG;
				string sN;
				List<int[]> RF = StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, aP, InvertBudget, nSeed, null, out bG, out sN );
#if LMTOOLS
				bool bLateDiag = Environment.GetEnvironmentVariable( "UNPASM_LATEDIAG" ) != null;
				if( bLateDiag ) Console.WriteLine( "  latediag: face {0} (packet place {1}) after {2} ({3}): its place freed: {4}", t, It[1], u, Iu[1], sN );
#endif
				if( RF == null ) continue;
				List<int> L = StripInvert.LastOrd.ToList();
				int[] aRot = (int[])StripInvert.LastRot.Clone();
				// (its packet's faces put where the packet has them: those before it in the packet just before it, those after just after)
				foreach( int v in L.Where( v => aInfoAll[v] != null && aInfoAll[v][0] == It[0] && aInfoAll[v][1] < It[1] && L.IndexOf( v ) > L.IndexOf( t ) ).ToList() ) {
					L.Remove( v );
					L.Insert( L.IndexOf( t ), v );
				}
				foreach( int v in L.Where( v => aInfoAll[v] != null && aInfoAll[v][0] == It[0] && aInfoAll[v][1] > It[1] && L.IndexOf( v ) < L.IndexOf( t ) ).Reverse().ToList() ) {
					L.Remove( v );
					L.Insert( L.IndexOf( t ) + 1, v );
				}
				int nFrom = L.IndexOf( t );
				bool bSweep = StripInvert.SweepStart;
				StripInvert.SweepStart = false;
				try {
					foreach( int p in Resets.Where( p => p > nFrom ) ) {
						List<int> L2 = L.ToList();
						L2.Remove( t );
						L2.Insert( p, t );
						StripInvert.StartOrd = L2.ToArray();
						StripInvert.StartRot = (int[])aRot.Clone();
						List<int[]> R = StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfoAll, InvertBudget, nSeed, Good, out bGood, out sN );
						StripInvert.StartOrd = null;
#if LMTOOLS
						if( bLateDiag ) Console.WriteLine( "  latediag:   at reset point {0} (freed order has it at {1}): {2}{3}", p, nFrom, sN, R != null ? (Good == null ? "" : bGood ? " [sum]" : " [no sum]") : "" );
#endif
						if( R == null ) continue;
						if( Good == null || bGood || !LateStartAll ) {
							LateStartFound++;
							sNote = "late start: face " + t + " at reset point " + p + ", after " + u;
							return R;
						}
						// (found without the sum: kept, and the other reset points and first faces tried for one with it)
						if( RMiss == null ) {
							RMiss = R; OrdMiss = StripInvert.LastOrd; RotMiss = StripInvert.LastRot;
							sMiss = "late start: face " + t + " at reset point " + p + ", after " + u + " (no other with the sum)";
						}
					}
				} finally {
					StripInvert.StartOrd = null;
					StripInvert.SweepStart = bSweep;
				}
			}
			// Rings (LateRing): a compiled strip that closes on itself begins at the face its experiment started from (the walk
			// comes round to it; nothing goes backward), so its first face was the reset face of the round that committed it:
			// from the order the search ended on, that face put at each reset point's start near it, by moving the faces that
			// lie between to just after it (earlier start) or it on (later), the order kept valid; the search goes on from
			// there (grdzzobby00 1783: rings 79..98 and 220..239 broken at 95 and 224)...
			if( RMiss == null && LateRing && FOrd0 != null && FOrd0.Length == N ) {
				int[] FOrd = (int[])FOrd0.Clone(), FRot = (int[])FRot0.Clone();
				List<int[]> FA = ListFaces.Concat( StripFaces ).ToList();
				List<int> Rings = new List<int>();
				int nAt2 = NL;
				foreach( int[] St in TargetStrips ) {
					int nFaces = 0;
					for( int k = 0; k + 2 < St.Length; k++ ) if( St[k] != St[k + 1] && St[k + 1] != St[k + 2] && St[k] != St[k + 2] ) nFaces++;
					if( nFaces >= 4 && FA[nAt2].Intersect( FA[nAt2 + nFaces - 1] ).Count() == 2 ) Rings.Add( nAt2 );
					nAt2 += nFaces;
				}
				// (every reset point's start: the first round's and the later rounds', meshJump going on)
				List<int> AllStarts = new List<int>();
				{
					float f = 0f;
					for( int k = 0; k < 30; k++ ) {
						int p = (int)((double)(N - 1) * f);
						if( k > 0 && !AllStarts.Contains( p ) ) AllStarts.Add( p );
						f = (float)(f + 0.1f);
						if( f > 1.0f ) f = 0.05f;
					}
					AllStarts.Sort();
				}
				bool bSweepR = StripInvert.SweepStart;
				StripInvert.SweepStart = false;
				try {
					foreach( int t in Rings ) {
						int q = Array.IndexOf( FOrd, t );
						if( q < 0 ) continue;
						// (the nearest start at or before it, and the next after it)
						List<int> Ps = new List<int>();
						int pLo = AllStarts.Where( p => p <= q ).DefaultIfEmpty( -1 ).Max(), pHi = AllStarts.Where( p => p > q ).DefaultIfEmpty( -1 ).Min();
						if( pLo >= 0 && pLo < q ) Ps.Add( pLo );
						if( pHi >= 0 ) Ps.Add( pHi );
						foreach( int p in Ps ) {
							List<int> L2 = FOrd.ToList();
							if( p < q ) {
								// (faces before it moved to just after it, nearest first, each only where the order stays valid)
								for( int i = q - 1; i >= 0 && L2.IndexOf( t ) > p; i-- ) {
									int id = L2[i];
									List<int> L3 = L2.ToList();
									L3.RemoveAt( i );
									L3.Insert( L3.IndexOf( t ) + 1, id );
									if( _OrderValid( L3, FRot, FA, aInfoAll, nLo ) ) L2 = L3;
								}
							} else {
								// (faces after it moved to just before it, nearest first, the same way)
								for( int i = q + 1; i < N && L2.IndexOf( t ) < p; i++ ) {
									int id = L2[i];
									List<int> L3 = L2.ToList();
									L3.RemoveAt( i );
									L3.Insert( L3.IndexOf( t ), id );
									if( _OrderValid( L3, FRot, FA, aInfoAll, nLo ) ) L2 = L3;
								}
							}
							LateStartTried++;
							if( L2.IndexOf( t ) != p || !_OrderValid( L2, FRot, FA, aInfoAll, nLo ) ) {
#if LMTOOLS
								if( bLateDiag2 ) Console.WriteLine( "  latediag: ring from face {0} (at {1}): no valid order with it at {2}", t, q, p );
#endif
								continue;
							}
							StripInvert.StartOrd = L2.ToArray();
							StripInvert.StartRot = (int[])FRot.Clone();
							string sN;
							List<int[]> R = StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfoAll, InvertBudget, nSeed, Good, out bGood, out sN );
							StripInvert.StartOrd = null;
#if LMTOOLS
							if( bLateDiag2 ) Console.WriteLine( "  latediag: ring from face {0} (at {1}) put at {2}: {3}", t, q, p, sN );
#endif
							if( R != null ) {
								LateStartFound++; LateRingFound++;
								sNote = "ring start: face " + t + " at " + p;
								return R;
							}
						}
					}
				} finally {
					StripInvert.StartOrd = null;
					StripInvert.SweepStart = bSweepR;
				}
			}
			if( RMiss != null ) {
				LateStartFound++;
				StripInvert.LastOrd = OrdMiss; StripInvert.LastRot = RotMiss;
				bGood = false;
				sNote = sMiss;
			}
			return RMiss;
		}

		public static bool Perfect( List<int[]> R ) { return R != null && _LastScore != null && (_LastFirstUse == null || _LastFirstUse( R ) == _nLastFUPerfect) && _LastWhole( R ); }
		// (the measures of an open list kept, and set again: two lists asked in turn)
		public static object[] Snap() { return new object[] { _LastScore, _LastWhole, _LastFirstUse, _nLastPerfect, _nLastFUPerfect, TargetStrips, LastLo }; }
		public static void Restore( object[] a ) { _LastScore = (Func<List<int[]>, long>)a[0]; _LastWhole = (Func<List<int[]>, bool>)a[1]; _LastFirstUse = (Func<List<int[]>, long>)a[2]; _nLastPerfect = (long)a[3]; _nLastFUPerfect = (long)a[4]; TargetStrips = (List<int[]>)a[5]; LastLo = (int)a[6]; }
		public static long ScoreNow( List<int[]> R ) { return _LastScore( R ); }		// (triangles drawn in place from the first on, times 100,000, and those in place)
		public static bool Whole( List<int[]> R ) { return _LastWhole( R ); }		// (the strips and the list alone)
		static Func<List<int[]>, bool> _LastWhole;
#if LMTOOLS
		static bool s_bRunCheck = Environment.GetEnvironmentVariable( "UNPASM_RUNCHECK" ) != null;		// (each order through NvStrip too, any difference written)
		public static long RunChecked;
#else
		const bool s_bRunCheck = false;
#endif
		public static bool FastRun = true;		// (--nofastrun: every order judged through NvStrip)
		public static int LastLo;			// (the first vertex the last list brought into its VB, as FirstUse has it)
		public static bool OpenOnly;		// (the measures set for a list and its input order asked, nothing searched: Decompile._WithList...)
		public static bool FirstUseOk( List<int[]> R ) { return _LastFirstUse == null || _LastFirstUse( R ) == _nLastFUPerfect; }
		public static int SumSolved, SumLeft;
		public static List<int[]> Solve( List<int[]> ListFaces, List<int[]> StripFaces, int nBudget, int nSeed, List<int[]> Input = null, Func<Func<int[], int[]>> MakeChain = null, Func<List<int[]>, bool> Sum = null ) {
			_Sum = null;
			_SumMiss = null;
			s_bRefineAsk = false;
			InvertNote = "";
			bool bLeft = false;		// (the last Final could not put every face the collision data's way)
			Func<List<int[]>, List<int[]>> Final = x => {
				bLeft = false;
				if( x == null || MakeChain == null ) return x;
				_Sum = Sum;
				int nLeft0 = RefineRotLeft + RefineOrderLeft;
				List<int[]> y = Refine( x, MakeChain() );
				bLeft = RefineRotLeft + RefineOrderLeft > nLeft0;
				_Sum = null;
				return y;
			};
			Func<List<int[]>, bool> Good = null;
			// (an order that gives the sum but not the collision data's order or first corners gives it by chance: wewk_bigtor)
			if( Sum != null ) Good = x => { s_bRefineAsk = true; List<int[]> y = Final( x ); s_bRefineAsk = false; return !bLeft && Sum( y ); };
			int nUnsolved0 = Unsolved, nFULeft0 = FULeft;
			s_MakeChain = MakeChain;
			List<int[]> R = _Solve( ListFaces, StripFaces, nBudget, nSeed, Input, MakeChain != null ? MakeChain() : null, Good );
			if( Sum != null ) {
				bool bGood = R != null && (_LastFirstUse == null || _LastFirstUse( R ) == _nLastFUPerfect) && Good( R );
				if( !bGood && _SumMiss != null ) {
					// (none gives the sum: the first found with the strips and the first uses right)
					if( Unsolved > nUnsolved0 ) { Unsolved--; Solved++; FUSolved++; }
					else if( FULeft > nFULeft0 ) { FULeft--; FUSolved++; }
					R = _SumMiss;
				}
				if( R != null ) { if( bGood ) SumSolved++; else SumLeft++; }
			}
			return Final( R );
		}
		// (the searches before StripInvert's; where they never came to ask for the sum, what they found stands for any sum: as StripInvert.Solve)
		class _Old { public List<int[]> R; public int[] Counts; public string Prefix; }
		static Dictionary<ulong, _Old> _Olds = new Dictionary<ulong, _Old>();
		public static void OldClear() { _Olds.Clear(); }
		static int[] _OldCounts() { return new[] { Solved, Unsolved, Already, FromVB, WindingFixed, WindingLeft, FUSolved, FULeft, FromVBSearch, FromVBSearchColl, VBSearchLeft, VBSkeletonNone }; }
		static void _OldCountsPut( int[] an, int[] anAdd ) {
			int[] a = (int[])an.Clone();
			if( anAdd != null ) for( int i = 0; i < a.Length; i++ ) a[i] += anAdd[i];
			Solved = a[0]; Unsolved = a[1]; Already = a[2]; FromVB = a[3]; WindingFixed = a[4]; WindingLeft = a[5]; FUSolved = a[6]; FULeft = a[7]; FromVBSearch = a[8]; FromVBSearchColl = a[9]; VBSearchLeft = a[10]; VBSkeletonNone = a[11];
		}
		static List<int[]> _SolveOld( List<int[]> ListFaces, List<int[]> StripFaces, int nBudget, int nSeed, Func<int[], int[]> Chain, Func<List<int[]>, bool> Good ) {
			if( !Decompile.ListMemo || OpenOnly || DrawnList != null || DrawnStrip != null ) return _Solve( ListFaces, StripFaces, nBudget, nSeed, null, Chain, Good );
			ulong h = StripInvert.HashList( StripInvert.HashList( StripInvert.HashList( 23, ListFaces ) * 31, StripFaces ) * 31, TargetStrips );
			h = StripInvert.HashList( h, new[] { new[] { nBudget, nSeed, LoOverride, FirstUseWanted ? 1 : 0, s_MakeChain == null ? 0 : 1 } } );
			if( s_MakeChain != null ) { Func<int[], int[]> Ch = s_MakeChain(); h = StripInvert.HashList( h, ListFaces.Concat( StripFaces ).Select( f => Ch( f ) ).ToArray() ); }
			int[] an = _OldCounts();
			_Old x;
			if( _Olds.TryGetValue( h, out x ) ) {
				// (the list's measures set)
				OpenOnly = true;
				_Solve( ListFaces, StripFaces, nBudget, nSeed, ListFaces.Concat( StripFaces ).ToList(), Chain, null );
				OpenOnly = false;
				_SumMiss = null;
				InvertNote = "";
				_OldCountsPut( an, x.Counts );
				LastPrefix = x.Prefix;
				return x.R == null ? null : x.R.Select( f => (int[])f.Clone() ).ToList();
			}
			bool bAsked = false;
			Func<List<int[]>, bool> GoodC = Good == null ? Good : (O => { bAsked = true; return Good( O ); });
			List<int[]> R = _Solve( ListFaces, StripFaces, nBudget, nSeed, null, Chain, GoodC );
			if( Good == null ? R == null : !bAsked && _SumMiss == null ) _Olds[h] = new _Old { R = R == null ? null : R.Select( f => (int[])f.Clone() ).ToList(), Prefix = LastPrefix, Counts = _OldCounts().Select( ( n, i ) => n - an[i] ).ToArray() };
			return R;
		}
		// (each face's collision triangle in a sibling mesh, for the list being solved: Decompile._SiblingInfo; null: none looked for)
		public static Func<int[][]> SiblingInfo;
		static bool s_bInvertOnly, s_bInvertReached, s_bInvertGood, s_bInvertColl;
		public static bool CollRule = true, NoCollRule = true;
		static Func<Func<int[], int[]>> s_MakeChain;
		public static int InvertRule = 1;
		static List<int[]> _Solve( List<int[]> ListFaces, List<int[]> StripFaces, int nBudget, int nSeed, List<int[]> Input, Func<int[], int[]> Chain, Func<List<int[]>, bool> Good ) {
			if( UseInvert && TargetStrips != null && Input == null && !s_bInvertOnly ) {
				// First the searches as they were before StripInvert, whole.  An order of theirs that is right in everything
				// measured here stays.  Else StripInvert (this function again, to its stage only), and its order where the others
				// found none, or (InvertRule) where it gives the sum and theirs does not...
				UseInvert = false;
				Prof.In( "old" );
				List<int[]> ROld = _SolveOld( ListFaces, StripFaces, nBudget, nSeed, Chain, Good );
				Prof.Out();
				UseInvert = true;
				bool bPerfect = ROld != null && _LastScore( ROld ) == _nLastPerfect && (_LastFirstUse == null || _LastFirstUse( ROld ) == _nLastFUPerfect);
				// (...and the strips' indices as compiled: the faces can be drawn alike with the swaps elsewhere, _IndicesRight)
				bool bOldIdx = ROld == null || _IndicesRight( ROld );
				bPerfect = bPerfect && bOldIdx;
				// (does theirs keep the collision data's order: each packet's triangles in the packet's order, each from its first corner)
				bool bOldColl = true, bAnyInfo = false;
				if( ROld != null && s_MakeChain != null && InvertRule != 0 && CollRule ) {
					Func<int[], int[]> Ch = s_MakeChain();
					Dictionary<int, int> Last = new Dictionary<int, int>();
					foreach( int[] f in ROld ) {
						int[] Inf = Ch( f );
						if( Inf == null ) continue;
						bAnyInfo = true;
						int nLast;
						if( f[0] != Inf[2] || (Last.TryGetValue( Inf[0], out nLast ) && Inf[1] < nLast) ) { bOldColl = false; break; }
						Last[Inf[0]] = Inf[1];
					}
				}
				// (a list with no collision data at all: StripInvert's first order is asked too, see below)
				bool bNoInfo = NoCollRule && InvertRule != 0 && CollRule && ROld != null && !bAnyInfo;
				if( bPerfect && bOldColl && !bNoInfo && (Good == null || Good( ROld )) ) return ROld;
				List<int[]> SumMissOld = _SumMiss;
				if( InvertRule == 0 && (ROld != null || SumMissOld != null) ) return ROld;
				int[] anKeep = { Solved, Unsolved, Already, FromVB, WindingFixed, WindingLeft, FUSolved, FULeft, FromVBSearch, FromVBSearchColl, VBSearchLeft, VBSkeletonNone };
				string sPrefix = LastPrefix;
				s_bInvertOnly = true;
				s_bInvertReached = false;
				// (the chain made anew: it hands each collision triangle out once)
				Prof.In( "invert" );
				List<int[]> RI = _Solve( ListFaces, StripFaces, nBudget, nSeed, Input, s_MakeChain != null ? s_MakeChain() : null, Good );
				Prof.Out();
				s_bInvertOnly = false;
				Solved = anKeep[0]; Unsolved = anKeep[1]; Already = anKeep[2]; FromVB = anKeep[3]; WindingFixed = anKeep[4]; WindingLeft = anKeep[5];
				FUSolved = anKeep[6]; FULeft = anKeep[7]; FromVBSearch = anKeep[8]; FromVBSearchColl = anKeep[9]; VBSearchLeft = anKeep[10]; VBSkeletonNone = anKeep[11];
				LastPrefix = sPrefix;
				bool bTake = s_bInvertReached && RI != null;
				// (theirs with the strips or the first uses not all right: this one has both; theirs right in both: this one only for the sum)
				// (...or theirs does not keep the collision data's order and this one, found with it, does: o12 against o10, 16 meshes
				// with the collision triangles and the vertices in another order than retail's)
				if( bTake && (ROld != null || SumMissOld != null) ) bTake = InvertRule == 2 || (InvertRule >= 1 && s_bInvertGood && Good != null) || (InvertRule == 3 && !bPerfect && SumMissOld == null && (s_bInvertGood || Good == null))
					|| (InvertRule >= 1 && !bOldColl && s_bInvertColl && (s_bInvertGood || Good == null || ROld == null || !Good( ROld )))
					|| (InvertRule >= 1 && !bOldIdx && (s_bInvertGood || Good == null || !Good( ROld )));		// (...or theirs writes other strip indices: grzzboss_00)		// (...also where neither gives the sum: gocc_gate00)
				// (...or the list has no collision data: the other searches' order there is one of many their random walk could end
				// on, with any corner first; StripInvert's first is the compiled order's runs.  gwdmgrenade's material 5: theirs
				// right by every measure here and pasm strips it otherwise; in o10, with StripInvert first everywhere, none of
				// the meshes lost had such a list)
				// (...or theirs has the strips or the first uses wrong, sum or no sum: pasm numbers the vertices by the first uses, so an order
				// without them moves the vertices and indices of the whole list, where a sum missed is a sphere, which ComboOrder can still
				// put right.  grdggltchmp's list at 480: theirs gave the sum, vertices 330-480 in another order in pasm; --nousesrule)
				if( !bTake && UsesRule && s_bInvertReached && RI != null && InvertRule >= 1 && !bPerfect && ROld != null ) { bTake = true; UsesRuled++; }
				if( !bTake && s_bInvertReached && RI != null && bNoInfo && (s_bInvertGood || Good == null || !Good( ROld )) ) bTake = true;
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_INVDIAG" ) != null ) InvertNote += string.Format( " [the other searches: {0}{1}; StripInvert's order {2}]", ROld == null ? "none" : !bOldColl ? "not in the collision order" : bPerfect ? "right" : !bOldIdx ? "strip indices not right" : "strips or first uses not all right", SumMissOld != null ? ", one without the sum" : "", bTake ? "taken" : "not taken" );
#endif
				if( !bTake ) { _SumMiss = SumMissOld; return ROld; }
				if( ROld == null ) { Unsolved--; Solved++; FUSolved++; }
				FromInvert++;
				_SumMiss = s_bInvertGood ? null : RI;
				return RI;
			}
			List<string> WantList = (DrawnList ?? ListFaces).Select( f => _Exact( f[0], f[1], f[2] ) ).ToList();
			List<string> WantStrip = (DrawnStrip ?? StripFaces).Select( f => _Rot( f[0], f[1], f[2] ) ).ToList();
			List<string> WantStripSet = (DrawnStrip ?? StripFaces).Select( f => _Set( f[0], f[1], f[2] ) ).ToList();
			int nTotal = WantList.Count + WantStrip.Count;
			// Score: where the output first differs (strips, then list), then how many places match...
			// (the same by StripSim, on numbers, its experiments kept from one order to the next; and whether an order gives it all,
			// left at the first round that commits a list face in a strip or the other way round)
			ListRun Run = NvStrip.X87 >= 0 && FastRun ? ListRun.Open( ListFaces, StripFaces, TargetStrips ) : null;
			int[][] aWantList = (DrawnList ?? ListFaces).ToArray(), aWantStrip = (DrawnStrip ?? StripFaces).Select( f => ListRun.Turned( f[0], f[1], f[2] ) ).ToArray();
			Func<List<int[]>, long> Score = P => {
				long nRun = Run != null && Run.Do( P, false ) ? Run.Score( P, aWantList, aWantStrip ) : -1;
				if( nRun >= 0 && !s_bRunCheck ) return nRun;
				List<string> GS, GL;
				_Run( P, out GS, out GL );
				int nPrefix = 0, nMatch = 0;
				bool bBroken = false;
				for( int i = 0; i < WantStrip.Count; i++ ) {
					bool b = i < GS.Count && GS[i] == WantStrip[i];
					if( b ) nMatch++;
					if( !b ) bBroken = true;
					if( !bBroken ) nPrefix++;
				}
				if( GS.Count != WantStrip.Count ) bBroken = true;
				for( int i = 0; i < WantList.Count; i++ ) {
					bool b = i < GL.Count && GL[i] == WantList[i];
					if( b ) nMatch++;
					if( !b ) bBroken = true;
					if( !bBroken ) nPrefix++;
				}
#if LMTOOLS
				if( nRun >= 0 && nRun != (long)nPrefix * 100000 + nMatch ) Console.WriteLine( "  runcheck: MISMATCH {0} faces: {1} for {2}", P.Count, nRun, (long)nPrefix * 100000 + nMatch );
				if( nRun >= 0 ) RunChecked++;
#endif
				return (long)nPrefix * 100000 + nMatch;
			};
			long nPerfect = (long)nTotal * 100000 + nTotal;
			_LastScore = Score;
			_LastWhole = P => {
				if( Run != null && Run.Do( P, true ) ) {
					bool bWhole = !Run.Cut && Run.Score( P, aWantList, aWantStrip ) == nPerfect;
#if LMTOOLS
					if( s_bRunCheck && bWhole != (Score( P ) == nPerfect) ) Console.WriteLine( "  runcheck: MISMATCH {0} faces: whole {1}, cut {2}", P.Count, bWhole, Run.Cut );
#endif
					return bWhole;
				}
				return Score( P ) == nPerfect;
			};
			_nLastPerfect = nPerfect;
			_LastFirstUse = null;
			// The order must also first use the VB's vertices in index order, as pasm numbered them (the
			// compiled VB's order is the art's first use): the strips alone leave it open, and pasm's vertex lighting takes
			// each merged vertex element's place from the first corner it meets (ElementMap.cpp AddVertex: goss_nozz's rim
			// band lit from its lower edge instead of its upper).  Measured as how many first uses are at their index (a
			// vertex at retail's place in the VB), then how far they run in order; never below the order the strips alone
			// gave, since a change is kept only when this doesn't drop...
#if LMTOOLS
			bool bFU = FirstUseWanted && Environment.GetEnvironmentVariable( "UNPASM_NOFIRSTUSE" ) == null;		// (UNPASM_NOFIRSTUSE=1: the strips alone, as before 12/09)
#else
			bool bFU = FirstUseWanted;
#endif
			// (only the vertices this list brought into its VB: the top run of indices it uses with none missing; those
			// below it came in with a list pasm put in the VB before this one, and may be used anywhere here)
			HashSet<int> AllV = new HashSet<int>( ListFaces.Concat( StripFaces ).SelectMany( f => f ) );
			int nLo = AllV.Count > 0 ? AllV.Max() : 0;
			while( AllV.Contains( nLo - 1 ) ) nLo--;
			if( LoOverride > nLo ) nLo = LoOverride;
			LastLo = nLo;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_FUDIAG" ) != null ) {
				List<int> S0 = new List<int>(); HashSet<int> Seen0 = new HashSet<int>();
				foreach( int[] f in ListFaces.Concat( StripFaces ) ) foreach( int v in f ) if( Seen0.Add( v ) ) S0.Add( v );
				Console.WriteLine( "  fudiag: {0} vertices {1}..{2}, own run from {3}; compiled first uses: {4}", AllV.Count, AllV.Min(), AllV.Max(), nLo, string.Join( " ", S0 ) );
			}		// (UNPASM_NOFIRSTUSE=1: the strips alone, as before 12/09)
#endif
			int[] anOwn = AllV.Where( v => v >= nLo ).OrderBy( v => v ).ToArray(), anUsed = new int[AllV.Count > 0 ? AllV.Max() + 1 : 0];
			bool[] abOwn = new bool[anUsed.Length];
			foreach( int v in anOwn ) abOwn[v] = true;
			int nUsed = 0;
			Func<List<int[]>, long> FirstUse = P => {
				{
					// (the own vertices as they come in against them in index order; an order without them all, or with others, by the way below)
					int nAt = 0, nPre = 0, nHit = 0;
					bool bBreak = false, bAll = true;
					nUsed++;
					for( int t = 0; t < P.Count && bAll; t++ ) {
						int[] f = P[t];
						for( int k = 0; k < 3; k++ ) {
							int v = f[k];
							if( v < nLo ) continue;
							if( v >= anUsed.Length ) { bAll = false; break; }
							if( anUsed[v] == nUsed ) continue;
							anUsed[v] = nUsed;
							if( nAt == anOwn.Length || !abOwn[v] ) { bAll = false; break; }
							if( anOwn[nAt] == v ) nHit++; else bBreak = true;
							if( !bBreak ) nPre++;
							nAt++;
						}
					}
					if( bAll && nAt == anOwn.Length ) return (long)nHit * 1000000 + nPre;
				}
				List<int> S = new List<int>();
				HashSet<int> Seen = new HashSet<int>();
				foreach( int[] f in P ) foreach( int v in f ) if( Seen.Add( v ) && v >= nLo ) S.Add( v );
				List<int> Sorted = S.OrderBy( v => v ).ToList();
				int nFUPrefix = 0, nFUMatch = 0;
				bool bOff = false;
				for( int i = 0; i < S.Count; i++ ) {
					if( S[i] == Sorted[i] ) nFUMatch++; else bOff = true;
					if( !bOff ) nFUPrefix++;
				}
				return (long)nFUMatch * 1000000 + nFUPrefix;
			};
			if( bFU ) _LastFirstUse = FirstUse;
			Func<List<int[]>, int> FirstOff = P => {
				// (the face that should first use the vertex at the first place the first uses go out of index order)
				List<int> S = new List<int>();
				List<int> At = new List<int>();
				HashSet<int> Seen = new HashSet<int>();
				for( int t = 0; t < P.Count; t++ ) foreach( int v in P[t] ) if( Seen.Add( v ) && v >= nLo ) { S.Add( v ); At.Add( t ); }
				List<int> Sorted = S.OrderBy( v => v ).ToList();
				for( int i = 0; i < S.Count; i++ ) {
					if( S[i] != Sorted[i] ) return At[S.IndexOf( Sorted[i] )];
				}
				return -1;
			};
			// (from the order unpasm writes when nothing's searched: the list, then the strips; or the input given, which
			// can have faces the other way round from how they're drawn: the art's, which the stripper flips)
			List<int[]> Cur = (Input ?? ListFaces.Concat( StripFaces ).ToList()).Select( f => (int[])f.Clone() ).ToList();
			long nCur = Score( Cur );
			long nFUPerfect = 0;
			if( bFU ) {
				int nVerts = AllV.Count( v => v >= nLo );
				nFUPerfect = (long)nVerts * 1000000 + nVerts;
			}
			_nLastFUPerfect = nFUPerfect;
			// (CollAlready: asked again for StripInvert's order with the collision data, an order that is right as it stands or
			// from the VB is not the answer: gocrceildr1's list of 28, its own input, was not in the collision data's order)
			bool bPast = CollAlready && s_bInvertOnly && Chain != null && bFU;
			if( nCur == nPerfect && (!bFU || FirstUse( Cur ) == nFUPerfect) && !bPast && _IndicesRight( Cur ) ) {
				if( Good == null || Good( Cur ) ) {
					Already++;
					Solved++;
					return Cur;
				}
				if( _SumMiss == null ) _SumMiss = Cur;
			}
			if( OpenOnly ) return null;
			// Then the order the VB's indices tell: pasm numbered the VB's vertices as the art's triangles first used them,
			// so sorted by their newest vertex (then the next), each rotated so its corners that are new come in index
			// order, the faces are likely in the art's order...
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_NOVBSEED" ) == null ) {
#else
			{
#endif
				List<int[]> Seed = _VBSeed( Cur );
				long nSeed2 = Score( Seed );
				if( nSeed2 == nPerfect && (!bFU || FirstUse( Seed ) == nFUPerfect) && !bPast ) {
					if( Good == null || Good( Seed ) ) {
						FromVB++;
						Solved++;
						return Seed;
					}
					if( _SumMiss == null ) _SumMiss = Seed;
				}
				if( nSeed2 > nCur || (bFU && nSeed2 == nCur && FirstUse( Seed ) > FirstUse( Cur )) ) {
					Cur = Seed;
					nCur = nSeed2;
				}
			}
			// (each face's collision triangle, once: Chain counts the faces on the same corners as it goes)
			int[][] aInfoAll = null;
			if( Chain != null ) {
				List<int[]> FA = ListFaces.Concat( StripFaces ).ToList();
				aInfoAll = new int[FA.Count][];
				bool bAnyInfo = false;
				for( int t = 0; t < FA.Count; t++ ) { aInfoAll[t] = Chain( FA[t] ); if( aInfoAll[t] != null ) bAnyInfo = true; }
				if( !bAnyInfo ) aInfoAll = null;
			}
#if LMTOOLS
			if( s_bInvertOnly && Environment.GetEnvironmentVariable( "UNPASM_LISTDUMP" ) != null ) {
				// (the compiled list's faces in its order, each with its collision triangle's packet, place and first corner; then the strips)
				Console.WriteLine( "  listdump: {0} list faces, {1} strips: {2} || {3}", ListFaces.Count, TargetStrips.Count,
					string.Join( " ", ListFaces.Select( ( f, t ) => f[0] + "," + f[1] + "," + f[2] + (aInfoAll != null && aInfoAll[t] != null ? "[" + aInfoAll[t][0] + "." + aInfoAll[t][1] + ":" + aInfoAll[t][2] + "]" : "") ) ),
					string.Join( " | ", TargetStrips.Select( st => string.Join( ",", st ) ) ) );
			}
#endif
			// The order worked back from the stripper's rounds (StripInvert.cs), with the collision data, then without: the
			// second call of the two at the top of this function...
			InvertNote = "";
			if( s_bInvertOnly ) {
				s_bInvertReached = true;
				if( !bFU ) return null;
				// (...and then with the list's repeated faces on vertices of their own, as the stripper had them)
				bool bDups = false;
				if( DupOwn ) {
					HashSet<string> SeenF = new HashSet<string>();
					foreach( int[] f in StripFaces.Concat( ListFaces ) ) if( !SeenF.Add( string.Join( ",", f.OrderBy( i => i ) ) ) ) bDups = true;
				}
				int[][] aSib = aInfoAll == null && SiblingInfo != null ? SiblingInfo() : null;
				// (...and last, for a list all of those leave, OldFirst, Drift and SibStart, with the collision data, then without: a list
				// solved before is solved as before)
				int nMain = bDups ? 4 : 2;
				bool bMore = StripInvert.OldFirst || StripInvert.Drift || (StripInvert.SibStart && StripInvert.Sibs != null);
				for( int nPassD = 0; nPassD < nMain + (bMore ? 2 : 0); nPassD++ ) {
					int nPass = nPassD & 1;
					bool bExtra = nPassD >= nMain;
					if( nPass == 0 && aInfoAll == null ) continue;
					StripInvert.DupOwn = nPassD >= 2 && !bExtra;
					bool bGoodI;
					string sNote;
					StripInvert.WideNow = true;
					StripInvert.AnnealOff = aSib != null;
					List<int[]> RI;
					try {
#if LMTOOLS
						// (lab, UNPASM_INVONCE=<faces>: the list of that many faces searched this once, no sum asked, its order written to UNPASM_INVOUT, and out)
						int nOnce;
						if( int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_INVONCE" ), out nOnce ) && nOnce == ListFaces.Count + StripFaces.Count ) {
							RI = StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, nPass == 0 ? aInfoAll : null, InvertBudget, nSeed, null, out bGoodI, out sNote );
							Console.WriteLine( "once: {0} faces, {1}, {2}: {3}", nOnce, nPass == 0 ? "with collision" : "without", RI != null ? "SOLVED" : "left", sNote );
							string sOnce = Environment.GetEnvironmentVariable( "UNPASM_INVOUT" );
							if( RI != null && sOnce != null ) System.IO.File.WriteAllText( sOnce, string.Join( " ", RI.Select( f => f[0] + "," + f[1] + "," + f[2] ) ) );
							Environment.Exit( 0 );
						}
#endif
						RI = bExtra ? StripInvert.SolveSib( ListFaces, StripFaces, TargetStrips, nLo, nPass == 0 ? aInfoAll : null, InvertBudget, nSeed, Good, out bGoodI, out sNote )
							: StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, nPass == 0 ? aInfoAll : null, InvertBudget, nSeed, Good, out bGoodI, out sNote );
					} finally {
						StripInvert.WideNow = false;
						StripInvert.AnnealOff = false;
					}
					if( RI == null && nPassD == 1 && aSib != null ) {
						// (no collision data of its own: a sibling mesh's for the same list (SiblingColl.cs))
						string sSib;
						StripInvert.WideNow = true;
						try {
							RI = StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, aSib, InvertBudget, nSeed, Good, out bGoodI, out sSib );
						} finally {
							StripInvert.WideNow = false;
						}
						sNote += "; with a sibling's collision: " + sSib;
						if( RI != null ) Decompile.SiblingSolved++;
					}
					StripInvert.DupOwn = false;
					InvertNote += (InvertNote.Length > 0 ? "; " : "") + (bExtra ? "all else left it, " : nPassD >= 2 ? "repeats apart, " : "") + (nPass == 0 ? "with collision: " : "without: ") + sNote;
					if( RI == null && nPassD == 0 && LateStart ) {
						string sLate;
						Prof.In( "latestart" );
						RI = _LateStart( ListFaces, StripFaces, TargetStrips, nLo, aInfoAll, nSeed, Good, out bGoodI, out sLate );
						Prof.Out();
						if( sLate != "" ) InvertNote += " [" + sLate + "]";
					}
					if( RI == null && nPassD == 0 && TwinColl ) {
						// (two faces on the same corners, the same way round: which of them the compiled list writes first the stripper decides,
						// which has the earlier collision triangle the input's order; the collision triangles were dealt in the compiled
						// order (Chain), so they are tried the other way round too: the faces are the same, only their names change)...
						List<int[]> FA = ListFaces.Concat( StripFaces ).ToList();
						Dictionary<string, List<int>> ByKey = new Dictionary<string, List<int>>();
						for( int t = 0; t < FA.Count; t++ ) {
							if( aInfoAll[t] == null ) continue;
							int[] f = FA[t];
							int m = f[0] <= f[1] && f[0] <= f[2] ? 0 : f[1] <= f[2] ? 1 : 2;
							string sKey = f[m] + "," + f[(m + 1) % 3] + "," + f[(m + 2) % 3];
							List<int> L;
							if( !ByKey.TryGetValue( sKey, out L ) ) ByKey[sKey] = L = new List<int>();
							L.Add( t );
						}
						List<List<int>> Pairs = ByKey.Values.Where( L => L.Count == 2 ).Take( 2 ).ToList();
						for( int nMask = 1; RI == null && nMask < (1 << Pairs.Count); nMask++ ) {
							int[][] aI = (int[][])aInfoAll.Clone();
							for( int k = 0; k < Pairs.Count; k++ ) {
								if( (nMask & (1 << k)) == 0 ) continue;
								aI[Pairs[k][0]] = aInfoAll[Pairs[k][1]];
								aI[Pairs[k][1]] = aInfoAll[Pairs[k][0]];
							}
							string sTw;
							TwinCollTried++;
							RI = StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, aI, InvertBudget, nSeed, Good, out bGoodI, out sTw );
							InvertNote += " [twins' collision triangles exchanged (" + nMask + "): " + sTw + "]";
							if( RI != null ) TwinCollSolved++;
						}
					}
#if LMTOOLS
					if( RI == null && nPassD == 0 && Environment.GetEnvironmentVariable( "UNPASM_FREEFACE" ) != null ) {
						// (which single face, or which packet, taken out of the collision data lets an order be found)
						List<int[]> FA = ListFaces.Concat( StripFaces ).ToList();
						List<string> Hits = new List<string>();
						for( int t = 0; t < FA.Count; t++ ) {
							if( aInfoAll[t] == null ) continue;
							int[][] aI = (int[][])aInfoAll.Clone();
							aI[t] = null;
							bool bG; string sN;
							if( StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, aI, InvertBudget, nSeed, null, out bG, out sN ) != null ) Hits.Add( t + ":" + string.Join( ",", FA[t] ) + "[" + ((aInfoAll[t][0] >> 8) & 0xffff).ToString( "x" ) + "." + aInfoAll[t][1] + "]" );
						}
						Console.WriteLine( "  freeface: single faces whose collision triangle left out gives an order: {0}", string.Join( " ", Hits ) );
						Hits.Clear();
						foreach( int nP in aInfoAll.Where( x => x != null ).Select( x => x[0] ).Distinct() ) {
							int[][] aI = aInfoAll.Select( x => x != null && x[0] == nP ? null : x ).ToArray();
							bool bG; string sN;
							if( StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, aI, InvertBudget, nSeed, null, out bG, out sN ) != null ) Hits.Add( ((nP >> 8) & 0xffff).ToString( "x" ) );
						}
						Console.WriteLine( "  freeface: packets left out that give an order: {0}", string.Join( " ", Hits ) );
					}
#endif
					if( RI == null ) continue;
					if( nPassD >= 2 && !bExtra ) {
						// (this file's stripper has the repeats on the same vertices: not asked)
						if( FirstUse( RI ) != nFUPerfect ) { InvertNote += " (first uses not right)"; continue; }
						DupSolved++;
						s_bInvertGood = bGoodI;
						s_bInvertColl = nPass == 0;
						s_bInvertDup = true;
						return RI;
					}
#if LMTOOLS
					if( nPass == 1 && aInfoAll != null && Environment.GetEnvironmentVariable( "UNPASM_INVDIAG" ) != null ) {
						// (how the order found without the collision data stands to it: each packet's faces' places, and the faces not from their corner)
						List<int[]> FA = ListFaces.Concat( StripFaces ).ToList();
						int nRotOff = 0;
						Dictionary<int, List<int>> Seq = new Dictionary<int, List<int>>();
						for( int i = 0; i < StripInvert.LastOrd.Length; i++ ) {
							int id = StripInvert.LastOrd[i];
							if( aInfoAll[id] == null ) continue;
							if( RI[i][0] != aInfoAll[id][2] ) nRotOff++;
							List<int> L;
							if( !Seq.TryGetValue( aInfoAll[id][0], out L ) ) Seq[aInfoAll[id][0]] = L = new List<int>();
							L.Add( aInfoAll[id][1] );
						}
						InvertNote += string.Format( " [{0} faces not from their collision corner; packets: {1}]", nRotOff, string.Join( " | ", Seq.Values.Select( L => string.Join( ",", L ) ) ) );
						if( Environment.GetEnvironmentVariable( "UNPASM_INVDIAG" ) == "2" ) Console.WriteLine( "  invert: order without the collision data: {0}", string.Join( " ", Enumerable.Range( 0, RI.Count ).Select( i => string.Join( ",", RI[i] ) + (aInfoAll[StripInvert.LastOrd[i]] == null ? "[-]" : "[" + ((aInfoAll[StripInvert.LastOrd[i]][0] >> 8) & 0xffff).ToString( "x" ) + "." + aInfoAll[StripInvert.LastOrd[i]][1] + ":" + aInfoAll[StripInvert.LastOrd[i]][2] + "]") ) ) );
					}
#endif
					if( Score( RI ) != nPerfect || FirstUse( RI ) != nFUPerfect ) { InvertNote += " (NvStrip disagrees)"; continue; }
					if( nPass == 1 && aInfoAll != null && HintStart ) {
						// (found without the collision data only: the search with it again, from the order just found)...
						int[] OrdW = StripInvert.LastOrd, RotW = StripInvert.LastRot;
						StripInvert.StartPref = (int[])OrdW.Clone();
						StripInvert.StartPrefRot = (int[])RotW.Clone();
						bool bGoodH;
						string sNH;
						List<int[]> RH;
						try {
							RH = StripInvert.Solve( ListFaces, StripFaces, TargetStrips, nLo, aInfoAll, InvertBudget, nSeed, Good, out bGoodH, out sNH );
						} finally {
							StripInvert.StartPref = null;
							StripInvert.StartPrefRot = null;
						}
						HintTried++;
						InvertNote += "; with collision from it: " + sNH;
						if( RH != null && Score( RH ) == nPerfect && FirstUse( RH ) == nFUPerfect && (Good == null || bGoodH || !bGoodI) ) {
							HintSolved++;
							s_bInvertGood = bGoodH;
							s_bInvertColl = true;
							return RH;
						}
						StripInvert.LastOrd = OrdW; StripInvert.LastRot = RotW;
					}
					s_bInvertGood = bGoodI;
					s_bInvertColl = nPass == 0;
					return RI;
				}
				return null;
			}
			Random Rng = new Random( nSeed );
			// ...and, where that isn't it, a search among the orders whose first uses are all in index order: a face taken out
			// and put back at another place or turned, kept when the first uses stay right and the strips come no worse.  With
			// the collision data (Chain, as for Refine) the order must also keep each collision packet's triangles in the
			// packet's order, each from its collision triangle's first corner: first tried so, then without...
			// (FUIndexCheck's fallback: the first order right by faces and first uses alone, and whether it gives the sum, taken
			// after both passes found none the stripper writes as compiled: a target the port cannot reach, grzazomba00 mtl 5 seg 11's
			// art duplicate that pasm folded into strip 2's end)...
			List<int[]> FaceOnly = null;
			bool bFaceOnlyGood = false;
			int nFaceOnlyPass = 0;
#if LMTOOLS
			for( int nPass = Chain != null ? 0 : 1; nPass < 2 && bFU && Input == null && Environment.GetEnvironmentVariable( "UNPASM_NOVBSEARCH" ) == null; nPass++ ) {
#else
			for( int nPass = Chain != null ? 0 : 1; nPass < 2 && bFU && Input == null; nPass++ ) {
#endif
				Random RngV = new Random( nSeed ^ 0x5bd1e995 );		// (its own, so the search below goes as it did before this one)
				List<int[]> F0 = ListFaces.Concat( StripFaces ).ToList();
				int[][] aInfo0 = null;
				if( nPass == 0 ) {
					aInfo0 = aInfoAll;
					if( aInfo0 == null ) continue;
				}
				List<int> Id;
				List<int[]> V = _VBSkeleton( F0, nLo, aInfo0, out Id );
				if( V == null || FirstUse( V ) != nFUPerfect ) {
					if( nPass == 1 ) VBSkeletonNone++;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_FUDIAG" ) != null ) Console.WriteLine( "  fudiag: no first-use order ({0})", V == null ? "no face brings the next vertex in" : "skeleton off" );
#endif
					break;
				}
				// (how far an order is from the collision data's: faces not from their first corner, faces before one of their packet that goes earlier)
				Func<List<int[]>, List<int>, int> Off = ( N, NI ) => {
					if( aInfo0 == null ) return 0;
					int n = 0;
					Dictionary<int, int> Last = new Dictionary<int, int>();
					for( int t = 0; t < N.Count; t++ ) {
						int[] Inf = aInfo0[NI[t]];
						if( Inf == null ) continue;
						if( N[t][0] != Inf[2] ) n++;
						int nLast;
						if( Last.TryGetValue( Inf[0], out nLast ) && Inf[1] < nLast ) n++; else Last[Inf[0]] = Inf[1];
					}
					return n;
				};
				int nOff = Off( V, Id );
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_FUDIAG2" ) != null && aInfo0 != null ) {
					Console.WriteLine( "  fudiag2: compiled: {0}", string.Join( " ", Enumerable.Range( 0, F0.Count ).Select( t => string.Join( ",", F0[t] ) + (aInfo0[t] == null ? "[-]" : "[" + (aInfo0[t][0] & 0xffffff).ToString( "x" ) + ":" + aInfo0[t][1] + ":" + aInfo0[t][2] + "]") ) ) );
					Console.WriteLine( "  fudiag2: skeleton: {0}", string.Join( " ", Enumerable.Range( 0, V.Count ).Select( t => string.Join( ",", V[t] ) ) ) );
				}
#endif
				long nV = nOff == 0 ? Score( V ) : -1;
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_FUEXH" ) != null && aInfo0 != null ) {
					// (every place of the faces that bring no vertex in, the others as the skeleton has them: is the compiled list among them?)
					HashSet<int> SeenX = new HashSet<int>();
					List<int> FreeAt = new List<int>();
					for( int t = 0; t < V.Count; t++ ) { bool bNew = false; foreach( int v in V[t] ) if( v >= nLo && SeenX.Add( v ) ) bNew = true; if( !bNew ) FreeAt.Add( t ); }
					List<int[]> Fixed = Enumerable.Range( 0, V.Count ).Where( t => !FreeAt.Contains( t ) ).Select( t => V[t] ).ToList();
					List<int> FixedId = Enumerable.Range( 0, V.Count ).Where( t => !FreeAt.Contains( t ) ).Select( t => Id[t] ).ToList();
					long nTried = 0, nValid = 0, nBestX = -1; int nHits = 0;
					int nMinOff = 99;
					Action<int, List<int[]>, List<int>> Rec = null;
					Rec = ( k, N, NI ) => {
						if( k == FreeAt.Count ) {
							nTried++;
							if( FirstUse( N ) != nFUPerfect ) return;
							int nO = Off( N, NI );
							if( nO != 0 ) {
								if( nO <= 3 && Score( N ) == nPerfect && nO < nMinOff ) { nMinOff = nO; Console.WriteLine( "  fuexh: gives the list with {0} off: {1}", nO, string.Join( " ", N.Select( f => string.Join( ",", f ) ) ) ); }
								return;
							}
							nValid++;
							long x = Score( N );
							if( x > nBestX ) nBestX = x;
							if( x == nPerfect ) nHits++;
							return;
						}
						for( int at = 0; at <= N.Count; at++ ) {
							List<int[]> N2 = N.ToList(); List<int> NI2 = NI.ToList();
							N2.Insert( at, V[FreeAt[k]] ); NI2.Insert( at, Id[FreeAt[k]] );
							Rec( k + 1, N2, NI2 );
						}
					};
					if( FreeAt.Count <= 4 && V.Count <= 40 ) Rec( 0, Fixed, FixedId );
					Console.WriteLine( "  fuexh: {0} free faces, {1} orders, {2} keep first uses and collision order, best {3} of {4}, {5} give the compiled list", FreeAt.Count, nTried, nValid, nBestX / 100000, nTotal, nHits );
				}
#endif
				int nEvals = 0, nEvalBudget = Math.Max( 300, Math.Min( 3000, 120000 / Math.Max( 1, V.Count ) ) );
				// (FUIndexCheck: an order counts as right only where the stripper writes the compiled strips' indices too, as for the
				// other searches (_IndicesRight): grzazomba00 mtl 12 seg 22, faces right and 2 indices too many)...
				Func<List<int[]>, bool> IdxOK = P => !FUIndexCheck || _IndicesRight( P );
				bool bGoodV = nV == nPerfect && IdxOK( V ) && (Good == null || Good( V ));
				List<int[]> FirstPerfect = nV == nPerfect && IdxOK( V ) ? V : null;
				Action<List<int[]>> NoteFaceOnly = P => {
					if( !FUIndexCheck || bFaceOnlyGood ) return;
					bool bG = Good == null || Good( P );
					if( FaceOnly == null || bG ) { FaceOnly = P; bFaceOnlyGood = bG; nFaceOnlyPass = nPass; }
				};
				if( nV == nPerfect ) NoteFaceOnly( V );
				Prof.In( "vbsearch" );
				for( int nTry = 0; nTry < nEvalBudget * 40 && nEvals < nEvalBudget && !bGoodV; nTry++ ) {
					int a = RngV.Next( V.Count );
					if( nOff == 0 && RngV.Next( 2 ) == 0 ) {
						// (the face wanted at the first difference)
						int nPrefix = (int)(nV / 100000);
						string sWant = nPrefix < WantStrip.Count ? WantStripSet[nPrefix] : (nPrefix - WantStrip.Count < WantList.Count ? WantList[nPrefix - WantStrip.Count] : null);
						for( int i = 0; i < V.Count && sWant != null; i++ ) {
							int[] f = V[i];
							if( nPrefix < WantStrip.Count ? _Set( f[0], f[1], f[2] ) == sWant : (_Exact( f[0], f[1], f[2] ) == sWant || _Exact( f[1], f[2], f[0] ) == sWant || _Exact( f[2], f[0], f[1] ) == sWant) ) { a = i; break; }
						}
					}
					List<int[]> N = V.Select( f => f ).ToList();
					List<int> NI = Id.ToList();
					int[] f0 = N[a];
					int nId = NI[a];
					int[] Inf0 = aInfo0 != null ? aInfo0[nId] : null;
					int r = Inf0 != null ? Array.IndexOf( f0, Inf0[2] ) : RngV.Next( 3 );
					int[] g = { f0[r], f0[(r + 1) % 3], f0[(r + 2) % 3] };
					if( Inf0 == null && RngV.Next( 3 ) == 0 ) {
						if( r == 0 ) continue;
						N[a] = g;
					} else {
						N.RemoveAt( a );
						NI.RemoveAt( a );
						int nLoAt = 0, nHiAt = N.Count;
						if( Inf0 != null ) {
							// (between its packet's faces that go before it and those that go after, where there is such a place)
							int nA = 0, nB = N.Count;
							for( int t = 0; t < N.Count; t++ ) {
								int[] Inf = aInfo0[NI[t]];
								if( Inf == null || Inf[0] != Inf0[0] ) continue;
								if( Inf[1] < Inf0[1] ) nA = t + 1; else if( nB == N.Count ) nB = t;
							}
							if( nA <= nB ) { nLoAt = nA; nHiAt = nB; }
						}
						int nAt = nLoAt + RngV.Next( nHiAt - nLoAt + 1 );
						N.Insert( nAt, g );
						NI.Insert( nAt, nId );
					}
					if( FirstUse( N ) != nFUPerfect ) continue;
					int nNOff = Off( N, NI );
					if( nNOff > nOff ) continue;
					if( nNOff > 0 ) { V = N; Id = NI; nOff = nNOff; continue; }
					nEvals++;
					long nN = Score( N );
					if( nOff > 0 || nN >= nV ) {
						V = N; Id = NI; nV = nN; nOff = 0;
						if( nV == nPerfect ) {
							// (the strips and first uses right: on among such orders for one that gives the sum too)
							NoteFaceOnly( V );
							if( IdxOK( V ) ) {
								if( FirstPerfect == null ) FirstPerfect = V;
								bGoodV = Good == null || Good( V );
							}
						}
					}
				}
				Prof.Out();
				if( FirstPerfect != null && !bGoodV ) {
					if( _SumMiss == null ) _SumMiss = FirstPerfect;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_FUDIAG" ) != null ) Console.WriteLine( "  fudiag: first-use search solved{1}, no order giving the average position after {0} runs", nEvals, nPass == 0 ? " in the collision data's order" : "" );
#endif
					continue;
				}
				if( nV == nPerfect && IdxOK( V ) ) {
					FromVBSearch++;
					if( nPass == 0 ) FromVBSearchColl++;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_FUDIAG" ) != null ) Console.WriteLine( "  fudiag: first-use search solved after {0} runs{1}", nEvals, nPass == 0 ? ", in the collision data's order" : "" );
#endif
					Solved++;
					FUSolved++;
					return V;
				}
				if( nPass == 1 ) VBSearchLeft++;
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_FUDIAG" ) != null ) Console.WriteLine( "  fudiag: first-use search{3} left at {0} of {1} after {2} runs{4}", nV / 100000, nTotal, nEvals, nPass == 0 ? " in the collision data's order" : "", nOff > 0 ? " (" + nOff + " faces off the collision order)" : "" );
#endif
			}
			if( FaceOnly != null ) {
				if( bFaceOnlyGood ) {
					FromVBSearch++;
					if( nFaceOnlyPass == 0 ) FromVBSearchColl++;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_FUDIAG" ) != null ) Console.WriteLine( "  fudiag: first-use search solved by faces only, no order with the compiled indices{0}", nFaceOnlyPass == 0 ? ", in the collision data's order" : "" );
#endif
					Solved++;
					FUSolved++;
					return FaceOnly;
				}
				if( _SumMiss == null ) _SumMiss = FaceOnly;
			}
			long nFUCur = bFU ? FirstUse( Cur ) : 0;
			long nRepairAt = -1;
			Func<List<int[]>, List<int[]>> Repair = P => {
				List<int> S = new List<int>(), At = new List<int>();
				HashSet<int> Seen = new HashSet<int>();
				for( int t = 0; t < P.Count; t++ ) foreach( int v in P[t] ) if( Seen.Add( v ) && v >= nLo ) { S.Add( v ); At.Add( t ); }
				List<int> Sorted = S.OrderBy( v => v ).ToList();
				int i0 = -1;
				for( int i = 0; i < S.Count; i++ ) if( S[i] != Sorted[i] ) { i0 = i; break; }
				if( i0 < 0 ) return null;
				int m = Sorted[i0], p = At[i0];
				long nFU0 = FirstUse( P );
				List<int[]> Best = null;
				long nBest = nFU0;
				for( int q = 0; q < P.Count; q++ ) {
					if( Array.IndexOf( P[q], m ) < 0 ) continue;
					for( int nPos = p; nPos >= Math.Max( 0, p - 3 ); nPos-- ) {
						for( int r = 0; r < 3; r++ ) {
							List<int[]> N = P.Select( f => (int[])f.Clone() ).ToList();
							int[] f0 = N[q]; N.RemoveAt( q );
							int[] g = { f0[r], f0[(r + 1) % 3], f0[(r + 2) % 3] };
							N.Insert( nPos <= q ? nPos : nPos - 1, g );
							long nFUN = FirstUse( N );
							if( nFUN <= nBest ) continue;
							if( Score( N ) != nPerfect ) continue;
							Best = N; nBest = nFUN;
						}
					}
				}
				return Best;
			};
#if LMTOOLS
			int nFUBudget;
			if( !int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_FUBUDGET" ), out nFUBudget ) ) nFUBudget = Math.Max( 1000, Math.Min( 8000, 1000000 / Math.Max( 1, Cur.Count ) ) );
#else
			int nFUBudget = Math.Max( 1000, Math.Min( 8000, 1000000 / Math.Max( 1, Cur.Count ) ) );
#endif
			int nStripDoneAt = nCur == nPerfect ? 0 : -1;
			for( int nTry = 0; nTry < nBudget || (bFU && nStripDoneAt >= 0 && nTry < nStripDoneAt + nFUBudget); nTry++ ) {
				// The face wanted at the first difference, and where it is in the input...
				int nPrefix = (int)(nCur / 100000);
				string sWant = nPrefix < WantStrip.Count ? WantStripSet[nPrefix] : (nPrefix - WantStrip.Count < WantList.Count ? WantList[nPrefix - WantStrip.Count] : null);
				int nWant = -1;
				if( sWant != null ) {
					for( int i = 0; i < Cur.Count; i++ ) {
						string s = nPrefix < WantStrip.Count ? _Set( Cur[i][0], Cur[i][1], Cur[i][2] ) : null;
						if( s == null ) {
							// (a list face: any rotation of it)
							int[] f = Cur[i];
							if( _Exact( f[0], f[1], f[2] ) == sWant || _Exact( f[1], f[2], f[0] ) == sWant || _Exact( f[2], f[0], f[1] ) == sWant ) { nWant = i; break; }
						} else if( s == sWant ) { nWant = i; break; }
					}
				}
				if( bFU && nCur == nPerfect ) {
					// (first a direct repair: the face that should bring in the next vertex in index order, moved to where the
					// wrong one comes in, rotated so its new corners come in order; kept if the strips stay right)
					if( nRepairAt != nFUCur ) {
						nRepairAt = nFUCur;
						List<int[]> R = Repair( Cur );
						if( R != null ) { Cur = R; nFUCur = FirstUse( Cur ); if( nFUCur == nFUPerfect ) { Solved++; FUSolved++; return Cur; } continue; }
					}
					nWant = FirstOff( Cur );
				}
				List<int[]> Next = Cur.Select( f => (int[])f.Clone() ).ToList();
				int nMove = Rng.Next( 6 );
				int a = (nWant >= 0 && nMove < 4) ? nWant : Rng.Next( Next.Count );
				if( nMove == 0 || nMove == 4 ) {
					int j = Rng.Next( Next.Count );
					int[] f = Next[a]; Next.RemoveAt( a ); Next.Insert( j, f );
				} else if( nMove == 1 ) {
					int j = Rng.Next( Math.Max( 1, a + 1 ) );
					int[] f = Next[a]; Next.RemoveAt( a ); Next.Insert( j, f );
				} else if( nMove == 2 || nMove == 5 ) {
					int[] f = Next[a]; Next[a] = new[] { f[1], f[2], f[0] };
				} else {
					int j = Rng.Next( Next.Count );
					int[] f = Next[a]; Next[a] = Next[j]; Next[j] = f;
				}
				long nNext = Score( Next );
				if( bFU ) {
					if( nNext > nCur || (nNext == nCur && nCur == nPerfect && FirstUse( Next ) >= nFUCur) || (nNext == nCur && nCur != nPerfect) ) {
						Cur = Next;
						nCur = nNext;
						nFUCur = FirstUse( Cur );
						if( nCur == nPerfect && nStripDoneAt < 0 ) nStripDoneAt = nTry;
						if( nCur == nPerfect && nFUCur == nFUPerfect ) {
							Solved++;
							FUSolved++;
							return Cur;
						}
					}
					continue;
				}
				if( nNext >= nCur ) {
					Cur = Next;
					nCur = nNext;
					if( nCur == nPerfect ) {
						Solved++;
						return Cur;
					}
				}
			}
			if( bFU && nCur == nPerfect ) {
				// (the strips right, the first uses as near index order as found)
				Solved++;
				FULeft++;
				LastPrefix = string.Format( "first uses {0} at their place, {1} in order, of {2}", nFUCur / 1000000, nFUCur % 1000000, nFUPerfect % 1000000 );
				return Cur;
			}
			Unsolved++;
			LastPrefix = string.Format( "{0} of {1}", nCur / 100000, nTotal );
			return null;
		}
	}

	// The stripper run on orders of one display list's faces (StripSim), the faces known by their place in the compiled list so that the
	// experiments are kept from one order to the next, whichever search asks...
	class ListRun {
		public StripSim Sim = new StripSim();
		public bool Cut;							// (the last run was left at a round that cannot come out as compiled)
		int[][] _F;									// (the compiled faces: list, then strips)
		List<int[]> _T;
		int _nList, _nMaxV;
		Dictionary<ulong, int> _First = new Dictionary<ulong, int>();		// (by corners: the first face on them)
		int[] _Twin;								// (the next face on the same corners, or -1)
		byte[] _Kind;								// (1 a list face, 2 a strip face, 3 on corners both have)
		int[] _Was, _Id, _UsedAt;
		int _nUsed;
		bool _bWhole;								// (_Was run to its end, and nothing run since Sim's start _nInits: OutStrips, OutList stand)
		int _nInits;
		public static ListRun Last;
		static List<ListRun> _Open = new List<ListRun>();		// (the newest first)
		static bool _Same( IList<int[]> a, IList<int[]> b ) {
			if( a == null || b == null ) return a == b;
			if( a.Count != b.Count ) return false;
			for( int i = 0; i < a.Count; i++ ) {
				int[] p = a[i], q = b[i];
				if( p == q ) continue;
				if( p.Length != q.Length ) return false;
				for( int k = 0; k < p.Length; k++ ) if( p[k] != q[k] ) return false;
			}
			return true;
		}
		public static ListRun Open( List<int[]> ListFaces, List<int[]> StripFaces, List<int[]> T ) { return Open( ListFaces.Concat( StripFaces ).ToArray(), ListFaces.Count, T ); }
		public static ListRun Fresh( int[][] F, int nList, List<int[]> T ) { ListRun n = new ListRun(); n._Set( F, nList, T ); return n; }		// (one the caller keeps)
		public static ListRun Open( int[][] F, int nList, List<int[]> T ) {
			for( int i = 0; i < _Open.Count; i++ ) {
				ListRun r = _Open[i];
				if( r._nList != nList || !_Same( r._F, F ) || !_Same( r._T, T ) ) continue;
				_Open.RemoveAt( i );
				_Open.Insert( 0, r );
				return Last = r;
			}
			// (two lists at most are kept: the segment and material passes go from one to another)
			ListRun n = new ListRun();
			if( _Open.Count == 2 ) _Open.RemoveAt( 1 );
			_Open.Insert( 0, n );
			n._Set( F, nList, T );
			return Last = n;
		}
		static ulong _Key( int[] f ) {
			int a = f[0], b = f[1], c = f[2], t;
			if( a > b ) { t = a; a = b; b = t; }
			if( b > c ) { t = b; b = c; c = t; }
			if( a > b ) { t = a; a = b; b = t; }
			return ((ulong)(uint)a << 42) | ((ulong)(uint)b << 21) | (ulong)(uint)c;
		}
		void _Set( int[][] F, int nList, List<int[]> T ) {
			_F = F.Select( f => (int[])f.Clone() ).ToArray();
			_T = T == null ? null : T.Select( f => (int[])f.Clone() ).ToList();
			_nList = nList;
			int N = F.Length;
			_Twin = new int[N]; _Kind = new byte[N]; _UsedAt = new int[N]; _Id = new int[N];
			_nUsed = 0;
			_nMaxV = 0;
			for( int id = N - 1; id >= 0; id-- ) {
				ulong nKey = _Key( F[id] );
				int n;
				_Twin[id] = _First.TryGetValue( nKey, out n ) ? n : -1;
				_First[nKey] = id;
				foreach( int v in F[id] ) if( v > _nMaxV ) _nMaxV = v;
			}
			foreach( int id0 in _First.Values ) {
				int nKind = 0;
				for( int id = id0; id >= 0; id = _Twin[id] ) nKind |= id < nList ? 1 : 2;
				for( int id = id0; id >= 0; id = _Twin[id] ) _Kind[id] = (byte)nKind;
			}
		}
		public static int[] Turned( int a, int b, int c ) {
			if( b < a && b < c ) return new[] { b, c, a };
			if( c < a && c < b ) return new[] { c, a, b };
			return new[] { a, b, c };
		}
#if LMTOOLS
		// (walkjoin -probe: the first round that does not give the compiled list's next faces.  anWant: the list's faces' places in P.  Out: the faces that
		// would give them if the round started from them, the places the round looked from, the faces it found there; false when no round is wrong)
		// (which of the compiled strips must be committed before which for them to come out in their sequence: StripSim.OrderConstraints, by their places in it)
		public bool ExactStrips; Dictionary<SPiece, int> _ExactNo = new Dictionary<SPiece, int>(); Dictionary<string, int> _ExactBy; public List<int>[] StripFirst; Dictionary<SPiece, int> _StripNo = new Dictionary<SPiece, int>(); Dictionary<string, int> _StripBy;
		static string _VertsOf( IEnumerable<int> v ) { return string.Join( ",", v.Distinct().OrderBy( z => z ) ); }
		public void SetStripRules( List<int[]> Pairs ) { StripFirst = null; if( Pairs == null || Pairs.Count == 0 ) return; _StripNo.Clear(); _StripBy = new Dictionary<string, int>(); for( int i = 0; i < _T.Count; i++ ) _StripBy[_VertsOf( _T[i] )] = i; StripFirst = new List<int>[_T.Count]; for( int i = 0; i < _T.Count; i++ ) StripFirst[i] = new List<int>(); foreach( int[] q in Pairs ) StripFirst[q[1]].Add( q[0] ); }
		public int OddAt, OddDone; public float OddDo, OddGain, SayWhy, OddSum; public bool SumUp, SayDead, Sum2; HashSet<int> SeenRiv = new HashSet<int>(); public int Paths, PathLeft, PathWhole; public string PathSay, PathStops; public int DeadOut; public List<string> Dead = new List<string>(); public int OddRounds; public List<int> Rivals = new List<int>(); public float[] Worth; public System.Text.StringBuilder Why; public List<string> WhySay = new List<string>(); public string OddSay; List<int>[] _Before; ulong[][] _BeforeM; List<int> LastFit;
		public bool FirstOdd( List<int[]> P, int[] anWant, List<int> Good, List<int> Starts, List<int> Found, out bool[] abTaken, bool bGood = true ) {
			OddAt = -1; SeenRiv.Clear(); DeadOut = 0; OddSum = 0f; OddRounds = 0; OddDone = 0; OddGain = 0f; OddSay = "";
			Good.Clear(); Starts.Clear(); Found.Clear(); abTaken = null; int N = P.Count, nAt = 0;
			if( !Do( P, false ) ) return false;
			int[] anPos = new int[N]; for( int i = 0; i < N; i++ ) anPos[_Id[i]] = i;
			_bWhole = false; if( !Sim.Init( _Was, N, _nMaxV, _Id ) ) return false;
			// (RemoveSmallStrips takes the face of the most hits, of equals the one committed first: each face of the list was committed before every one after it that was as good then)
			var No = new int[N]; for( int i = 0; i < N; i++ ) No[i] = -1; for( int i = 0; i < anWant.Length; i++ ) No[anWant[i]] = i;
			if( _Before == null || _Before.Length != anWant.Length ) {
				int n = anWant.Length; _Before = new List<int>[n]; for( int i = 0; i < n; i++ ) _Before[i] = new List<int>(); var Ca = new Queue<int>(); var In = new HashSet<int>();
				for( int a = 0; a < n; a++ ) {
					Func<int, int> H = b => { int h = 0; for( int k = 0; k < 3; k++ ) if( In.Contains( P[anWant[b]][k] ) ) h++; return h; }; int ha = H( a );
					for( int b = a + 1; b < n; b++ ) if( H( b ) == ha ) _Before[b].Add( a );
					for( int k = 0; k < 3; k++ ) { int v = P[anWant[a]][k]; if( In.Contains( v ) ) continue; if( Ca.Count == StripSim.CacheSize ) In.Remove( Ca.Dequeue() ); Ca.Enqueue( v ); In.Add( v ); }
				}
			}
			// (faces on the same corners, a doubled object's: the first committed is the first in the list)
			var Same = new Dictionary<ulong, List<int>>(); for( int i = 0; i < anWant.Length; i++ ) { ulong u = _Key( P[anWant[i]] ); List<int> h; if( !Same.TryGetValue( u, out h ) ) Same[u] = h = new List<int>(); h.Add( i ); }
			if( _BeforeM == null || _BeforeM.Length != anWant.Length ) { _BeforeM = new ulong[anWant.Length][]; for( int i = 0; i < anWant.Length; i++ ) { _BeforeM[i] = new ulong[(anWant.Length >> 6) + 1]; foreach( int b in _Before[i] ) _BeforeM[i][b >> 6] |= 1UL << (b & 63); } }
			var HaveM = new ulong[(anWant.Length >> 6) + 1]; var HaveS = new bool[_T == null ? 0 : _T.Count]; List<int> LastS = new List<int>(); var Have = new bool[anWant.Length]; int nDone = 0;
			Func<SExp, int> Fits = x => {
				var Now = new List<int>(); bool bOK = true; var NowS = new List<int>();
				foreach( SPiece q in Sim.Pieces( x ) ) {
					if( q.Count >= StripSim.MinStrip ) { if( ExactStrips ) { int nX; if( !_ExactNo.TryGetValue( q, out nX ) ) { if( _ExactBy == null ) { _ExactBy = new Dictionary<string, int>(); for( int i = 0; i < _T.Count; i++ ) _ExactBy[string.Join( ",", _T[i] )] = i; } bool bSe; IntBuf Bq = Sim.Faces( q ); int[] Iq = new int[(Bq.Count >> 2) * 2 + 8]; int nIq = StripSim.IndicesTo( Bq, Iq, out bSe ); if( !_ExactBy.TryGetValue( string.Join( ",", Iq.Take( nIq ) ), out nX ) ) nX = -1; if( _ExactNo.Count > 200000 ) _ExactNo.Clear(); _ExactNo[q] = nX; } if( nX < 0 ) { bOK = false; if( Why != null ) Why.Append( " strip of " + q.Count + " not retail's as written" ); break; } }
					else if( !_InStrips( q ) ) { bOK = false; if( Why != null ) Why.Append( " strip of " + q.Count + " not retail's" ); break; } if( StripFirst != null ) { int nS; if( !_StripNo.TryGetValue( q, out nS ) ) { var Vq = new List<int>(); for( int g = 0; g < q.G.Length; g++ ) { if( q.G[g] < 0 ) { g += 2; continue; } Vq.AddRange( P[anPos[q.G[g]]] ); } if( !_StripBy.TryGetValue( _VertsOf( Vq ), out nS ) ) nS = -1; _StripNo[q] = nS; } if( nS >= 0 ) { if( StripFirst[nS].Any( z => !HaveS[z] ) ) { bOK = false; if( Why != null ) Why.Append( " strip " + nS + " after " + string.Join( "/", StripFirst[nS].Where( z => !HaveS[z] ) ) ); break; } if( !HaveS[nS] ) { HaveS[nS] = true; NowS.Add( nS ); } } } continue; }
					for( int g = 0; g < q.G.Length && bOK; g++ ) { if( q.G[g] < 0 ) { g += 2; continue; } List<int> h9; int w9 = -1; if( Same.TryGetValue( _Key( P[anPos[q.G[g]]] ), out h9 ) ) foreach( int z9 in h9 ) if( !Have[z9] ) { w9 = z9; break; } if( w9 < 0 ) { bOK = false; if( Why != null ) Why.Append( " face " + anPos[q.G[g]] + " not in the list" ); break; } if( Why == null ) { ulong[] bm = _BeforeM[w9]; for( int z = 0; z < bm.Length; z++ ) if( (bm[z] & ~HaveM[z]) != 0 ) { bOK = false; break; } } else foreach( int b in _Before[w9] ) if( !Have[b] ) { bOK = false; Why.Append( " L" + w9 + " needs L" + b + "(" + anWant[b] + ")" ); } if( bOK ) { Have[w9] = true; HaveM[w9 >> 6] |= 1UL << (w9 & 63); Now.Add( w9 ); } }
					if( !bOK ) break;
				}
				foreach( int b in Now ) { Have[b] = false; HaveM[b >> 6] &= ~(1UL << (b & 63)); } foreach( int b in NowS ) HaveS[b] = false; if( !bOK ) return -1; LastS = NowS; LastFit = Now; return nAt + 1;
			};
			// (walkjoin -paths <n>: can this order be made whole at all, the ten places left out: at each step any face whose best experiment is right, picked at random; the path that leaves the fewest kept in PathLeft / PathSay)
			if( Paths > 0 ) {
				PathLeft = int.MaxValue; PathWhole = 0; var Rp = new Random( 1 ); var Stops = new Dictionary<string, int>();
				for( int t9 = 0; t9 < Paths; t9++ ) {
					_bWhole = false; if( !Sim.Init( _Was, N, _nMaxV, _Id ) ) break; Array.Clear( Have, 0, Have.Length ); Array.Clear( HaveS, 0, HaveS.Length ); Array.Clear( HaveM, 0, HaveM.Length ); var Said = new List<string>(); int nIn = 0;
					for( ;; ) {
						var Can = new List<int>(); var Xs = new List<SExp>(); var SeenX = new HashSet<SExp>(); int i0 = Rp.Next( N ); for( int i1 = 0; i1 < N && Can.Count == 0; i1++ ) { int i = (i0 + i1 * 97) % N; if( N % 97 == 0 ) i = (i0 + i1) % N; if( Sim.StripId[i] < 0 ) { int j; SExp x = Sim.BestExperiment( i, out j ); if( x == null || !SeenX.Add( x ) || Fits( x ) < 0 ) continue; Can.Add( i ); Xs.Add( x ); } }
						if( Can.Count == 0 ) break; int c = Rp.Next( Can.Count ); Fits( Xs[c] ); foreach( int b in LastS ) HaveS[b] = true; foreach( int b in LastFit ) { Have[b] = true; HaveM[b >> 6] |= 1UL << (b & 63); } foreach( ushort u in Xs[c].F ) if( u != 0xffff ) nIn++; Said.Add( Can[c] + ":" + Xs[c].F.Count( u => u != 0xffff ) ); Sim.CommitAt( Can[c], Xs[c] );
					}
					int nOut = N - nIn; if( nOut == 0 ) PathWhole++; int nNx = 0; while( nNx < Have.Length && Have[nNx] ) nNx++; string sS = nOut + " left, next L" + nNx; int q; Stops.TryGetValue( sS, out q ); Stops[sS] = q + 1; if( nOut < PathLeft ) { PathLeft = nOut; PathSay = string.Join( " ", Said ); }
				}
				PathStops = string.Join( "; ", Stops.OrderByDescending( z => z.Value ).Take( 6 ).Select( z => z.Value + "x " + z.Key ) ); Sim.Hold = false; return false;
			}
			Sim.Hold = true; bool bOdd = false;
			for( ;; ) {
				bool bMore = Sim.Round(); SExp w = Sim.RoundWon; if( w == null ) break;
				int nTo = Fits( w );
				if( nTo < 0 && SumUp ) {
					// (what is wrong with this round counted, the group retail's list has next put in, and on: every round's places tell at once)
					float fDo = -1f; int k9 = 0, nRiv = 0; foreach( int f in Sim.RoundFaces ) { if( f < 0 ) continue; SExp x = Sim.RoundOf[k9++]; if( Fits( x ) >= 0 ) fDo = Math.Max( fDo, x.Val ); }
					int nBest = -1, nLow = int.MaxValue; SExp xBest = null; var LowAt = new List<int>(); var FitOf = new Dictionary<SExp, int>();
					for( int i = 0; i < N; i++ ) if( Sim.StripId[i] < 0 ) {
						int j; SExp x = Sim.BestExperiment( i, out j ); if( x == null ) continue; int lo; if( !FitOf.TryGetValue( x, out lo ) ) FitOf[x] = lo = Fits( x ) < 0 ? int.MaxValue : LastFit.Count > 0 ? LastFit.Min() : int.MaxValue - 1; if( lo == int.MaxValue ) continue;
						if( lo < nLow ) { nLow = lo; nBest = i; xBest = x; LowAt.Clear(); } if( lo == nLow ) LowAt.Add( i );
					}
					// (Sum2: a right one found by the round's own places is the one put in, the worthiest as the round would take it; and a rival is charged once, however many rounds it stands there)
					if( Sum2 && fDo >= 0 ) { int k7 = 0; foreach( int f in Sim.RoundFaces ) { if( f < 0 ) continue; SExp x = Sim.RoundOf[k7++]; if( x.Val == fDo && Fits( x ) >= 0 ) { nBest = f; xBest = x; break; } } }
					else if( Sum2 && nBest >= 0 ) { float fV = -1f; int nDi = 0; for( int i = 0; i < N; i++ ) if( Sim.StripId[i] < 0 ) { int j; SExp x = Sim.BestExperiment( i, out j ); int lo; if( x == null || !FitOf.TryGetValue( x, out lo ) || lo == int.MaxValue ) continue; int nD = int.MaxValue; for( int c = 0; c < Sim.RoundStartCount; c++ ) nD = Math.Min( nD, Math.Abs( i - Sim.RoundStarts[c] ) ); if( x.Val > fV || x.Val == fV && nD < nDi ) { fV = x.Val; nDi = nD; nBest = i; xBest = x; } } LowAt.Clear(); LowAt.Add( nBest ); }
					OddRounds++; if( nBest < 0 ) { int nOut = 0; for( int i = 0; i < N; i++ ) if( Sim.StripId[i] < 0 ) nOut++; OddSum += 6f + nOut; bOdd = true; DeadOut = nOut;
						if( SayDead ) { int nNx = 0; while( nNx < Have.Length && Have[nNx] ) nNx++; Dead.Add( "next L" + nNx + (nNx < Have.Length ? "(" + anWant[nNx] + ")" : "") + ", list faces left " + Have.Count( h => !h ) ); if( nNx < Have.Length ) for( int i = 0; i < N; i++ ) if( Sim.StripId[i] < 0 ) { int j; SExp x = Sim.BestExperiment( i, out j ); if( x == null || !Sim.Pieces( x ).Any( q => { for( int g = 0; g < q.G.Length; g++ ) { if( q.G[g] < 0 ) { g += 2; continue; } if( _Key( P[anPos[q.G[g]]] ) == _Key( P[anWant[nNx]] ) ) return true; } return false; } ) ) continue; Why = new System.Text.StringBuilder(); Fits( x ); string sW = Why.ToString(); Why = null; Dead.Add( " @" + i + " v" + x.Val + " {" + string.Join( " / ", Sim.Pieces( x ).Select( q => { var B = new List<string>(); for( int g = 0; g < q.G.Length; g++ ) { if( q.G[g] < 0 ) { B.Add( "-" ); g += 2; continue; } List<int> h9; B.Add( Same.TryGetValue( _Key( P[anPos[q.G[g]]] ), out h9 ) ? "L" + string.Join( "=", h9 ) + (h9.All( z => Have[z] ) ? "!" : "") : "s" + anPos[q.G[g]] + "(" + string.Join( ",", P[anPos[q.G[g]]] ) + ")" ); } return (q.Count >= StripSim.MinStrip ? (_InStrips( q ) ? "STRIP ok " : "STRIP bad ") : "") + string.Join( " ", B ); } ) ) + "}" + (sW.Length > 60 ? sW.Substring( 0, 60 ) : sW) ); }
						var SeenW = new HashSet<string>(); for( int i = 0; i < N; i++ ) if( Sim.StripId[i] < 0 ) { int j; SExp x = Sim.BestExperiment( i, out j ); if( x == null ) continue; Why = new System.Text.StringBuilder(); Fits( x ); string sW = Why.ToString(); Why = null; if( sW.Length > 90 ) sW = sW.Substring( 0, 90 ); if( SeenW.Add( sW ) && SeenW.Count < 9 ) Dead.Add( "  " + i + " worth " + x.Val + ":" + sW ); } }
						break; }
					float fNeed = fDo >= 0 ? fDo : xBest.Val; k9 = 0; foreach( int f in Sim.RoundFaces ) { if( f < 0 ) continue; SExp x = Sim.RoundOf[k9++]; if( Fits( x ) < 0 && x.Val >= fNeed && (!Sum2 || SeenRiv.Add( _Id[f] )) ) nRiv++; }
					// (none of the right ones found: how far the nearest place is before one of them)
					float fFar = 0f; if( fDo < 0 ) { int nD = 999; foreach( int i in LowAt ) for( int c = 0; c < Sim.RoundStartCount; c++ ) nD = Math.Min( nD, Math.Abs( i - Sim.RoundStarts[c] ) ); fFar = 1f + Math.Min( 3f, nD / 4f ); }
					if( SayDead ) { var Rv = new List<string>(); int k8 = 0, c8 = 0; foreach( int f in Sim.RoundFaces ) { int nPl = Sim.RoundStarts[c8++]; if( f < 0 ) continue; SExp x = Sim.RoundOf[k8++]; bool bF = Fits( x ) >= 0; Rv.Add( nPl + ">" + f + (bF ? "ok" : "") + ":" + x.Val ); } var Gd = new List<string>(); for( int i = 0; i < N; i++ ) if( Sim.StripId[i] < 0 ) { int j; SExp x = Sim.BestExperiment( i, out j ); if( x != null && Fits( x ) >= 0 ) Gd.Add( i + ":" + x.Val ); } Dead.Add( "odd after " + nDone + ": needs worth " + fNeed + "; finds " + string.Join( " ", Rv ) + "; would do " + string.Join( " ", Gd.Take( 14 ) ) + "\n" ); }
					OddSum += Sum2 ? 0.25f + 2f * nRiv + (fDo < 0 ? 1f + fFar : 0f) : 1f + Math.Min( 3, nRiv ) + fFar; bOdd = true; Fits( xBest ); foreach( int b in LastS ) HaveS[b] = true; foreach( int b in LastFit ) { Have[b] = true; HaveM[b >> 6] |= 1UL << (b & 63); } nAt++; Sim.CommitAt( nBest, xBest ); if( !bMore ) break; continue;
				}
				if( nTo < 0 ) {
					// (the faces found that are worth more than the best that would do: each has to go from where the round looks)
					{ float fDo = -1f; int k9 = 0; var Fv = new List<KeyValuePair<int, float>>(); foreach( int f in Sim.RoundFaces ) { if( f < 0 ) continue; SExp x = Sim.RoundOf[k9++]; if( Fits( x ) >= 0 ) fDo = Math.Max( fDo, x.Val ); else Fv.Add( new KeyValuePair<int, float>( f, x.Val ) ); } OddDo = fDo; Rivals.Clear(); foreach( var kv in Fv ) if( fDo < 0 || kv.Value >= fDo ) Rivals.Add( kv.Key ); }
					bOdd = true; OddAt = nAt; { var S9 = new List<string>(); int n0 = 0; foreach( int e9 in w.End ) { var F9 = new List<string>(); for( int k = n0; k < e9; k++ ) F9.Add( w.F[k] == 0xffff ? "-" : anPos[w.F[k]] + (Array.IndexOf( anWant, anPos[w.F[k]] ) >= 0 ? "L" + Array.IndexOf( anWant, anPos[w.F[k]] ) : "") ); S9.Add( string.Join( " ", F9 ) ); n0 = e9; } OddSay = string.Join( " | ", S9 ) + " ; want " + string.Join( " ", anWant.Skip( nAt ).Take( 8 ) ); } abTaken = new bool[N]; for( int i = 0; i < N; i++ ) abTaken[i] = Sim.StripId[i] >= 0;
					for( int i = 0; i < Sim.RoundStartCount; i++ ) Starts.Add( Sim.RoundStarts[i] ); Found.AddRange( Sim.RoundFaces.Where( f => f >= 0 ) );
					if( bGood ) Worth = new float[N]; if( bGood ) for( int i = 0; i < N; i++ ) if( !abTaken[i] ) { int j; SExp x = Sim.BestExperiment( i, out j ); if( x != null ) Worth[i] = x.Val; if( x != null && SayWhy > 0f && x.Val >= SayWhy ) { Why = new System.Text.StringBuilder(); Fits( x ); WhySay.Add( i + " worth " + x.Val + ":" + Why ); Why = null; } if( x != null && Fits( x ) > nAt ) Good.Add( i ); }
					break;
				}
				nTo = Fits( w ); foreach( int b in LastS ) HaveS[b] = true; foreach( int b in LastFit ) { Have[b] = true; HaveM[b >> 6] |= 1UL << (b & 63); } foreach( ushort u in w.F ) if( u != 0xffff ) { nDone++; OddGain += 1f + w.Val / 4f; } OddDone = nDone; nAt = nTo; Sim.CommitAt( Sim.RoundWonAt, w ); if( !bMore ) break;
			}
			Sim.Hold = false; return bOdd;
		}
#endif

		// P run; false where it is not this list's faces, or one of them has a corner twice (NvStrip then).  bCut: left (Cut) at a round
		// that commits a list face in a strip of 12 and more or a strip face in a small one...
		public bool Do( List<int[]> P, bool bCut ) {
			int N = _F.Length;
			Cut = false;
			if( P.Count != N || N == 0 ) return false;
			bool bSame = _bWhole && Sim.Inits == _nInits;
			for( int t = 0; t < N && bSame; t++ ) { int[] f = P[t]; if( _Was[t * 3] != f[0] || _Was[t * 3 + 1] != f[1] || _Was[t * 3 + 2] != f[2] ) bSame = false; }
			if( bSame ) return true;
			_bWhole = false;
			Prof.In( "r.map" );
			_nUsed++;
			if( _Was == null || _Was.Length != N * 3 ) _Was = new int[N * 3];
			for( int t = 0; t < N; t++ ) {
				int[] f = P[t];
				int id;
				if( !_First.TryGetValue( _Key( f ), out id ) ) { Prof.Out(); return false; }
				while( id >= 0 && _UsedAt[id] == _nUsed ) id = _Twin[id];
				if( id < 0 ) { Prof.Out(); return false; }
				_UsedAt[id] = _nUsed;
				_Id[t] = id;
				_Was[t * 3] = f[0]; _Was[t * 3 + 1] = f[1]; _Was[t * 3 + 2] = f[2];
			}
			// (the work counted is StripInvert's own runs' only: its clock)
			long nWork = Sim.Work;
			Prof.Out(); Prof.In( "r.init" );
			bool bOK = Sim.Init( _Was, N, _nMaxV, _Id );
			Prof.Out();
			if( bOK ) {
				bool bMore = true;
				Prof.In( "r.rounds" );
				while( bMore ) {
					bMore = Sim.Round();
					if( bCut && Sim.RoundWon != null ) {
						foreach( SPiece p in Sim.Pieces( Sim.RoundWon ) ) {
							if( p.KindMask < 0 ) { p.KindMask = 0; for( int g = 0; g < p.G.Length; g++ ) { if( p.G[g] < 0 ) g += 2; else p.KindMask |= _Kind[p.G[g]] == 1 ? 1 : _Kind[p.G[g]] == 2 ? 2 : 0; } }
							if( (p.KindMask & (p.Count < StripSim.MinStrip ? 2 : 1)) != 0 || (p.Count >= StripSim.MinStrip && !_InStrips( p )) ) { Cut = true; break; }
						}
						if( Cut ) break;
					}
				}
				Prof.Out(); Prof.In( Cut ? "r.cut" : "r.finish" );
				if( !Cut ) { Sim.Finish(); _bWhole = true; _nInits = Sim.Inits; }
				Prof.Out();
			}
			Sim.Work = nWork;
			return bOK;
		}
		// (are a strip's triangles as drawn a run of the compiled strips' triangles, wherever: kept with it by its first face's turn)
		Dictionary<ulong, int> _DrawnAt;		// (by the triangle turned to its least corner: its place, -1 where there are two)
		List<ulong> _Drawn;
		IntBuf _Pf = new IntBuf();
		int[] _Pi = new int[256];
		bool _InStrips( SPiece p ) {
			if( _T == null ) return true;
			if( _Drawn == null ) {
				_Drawn = new List<ulong>(); _DrawnAt = new Dictionary<ulong, int>();
				foreach( int[] st in _T ) _AddDrawn( st, st.Length, _Drawn );
				for( int i = 0; i < _Drawn.Count; i++ ) _DrawnAt[_Drawn[i]] = _DrawnAt.ContainsKey( _Drawn[i] ) ? -1 : i;
			}
			int nTurn = p.Sens ? 0 : Sim.FirstTurn( p );
			if( !p.Sens && p.Runs != null && p.Runs[nTurn] != 0 ) return p.Runs[nTurn] == 1;
			_Pf.Count = 0;
			Sim.Faces( p, _Pf );
			if( _Pi.Length < p.Count + 3 ) _Pi = new int[p.Count * 2 + 3];
			bool bSens;
			int n = StripSim.IndicesTo( _Pf, _Pi, out bSens ), nAt;
			_Got.Clear();
			_AddDrawn( _Pi, n, _Got );
			bool bOK = true;
			if( _Got.Count > 0 ) {
				if( !_DrawnAt.TryGetValue( _Got[0], out nAt ) ) bOK = false;
				else if( nAt >= 0 ) {
					if( nAt + _Got.Count > _Drawn.Count ) bOK = false;
					for( int i = 1; i < _Got.Count && bOK; i++ ) if( _Drawn[nAt + i] != _Got[i] ) bOK = false;
				}
			}
			if( bSens ) p.Sens = true;
			else { if( p.Runs == null ) p.Runs = new sbyte[8]; p.Runs[nTurn] = (sbyte)(bOK ? 1 : -1); }
			return bOK;
		}
		List<ulong> _Got = new List<ulong>();
		static void _AddDrawn( int[] I, int n, List<ulong> To ) {
			for( int t = 0; t + 2 < n; t++ ) {
				int a = I[t], b = I[t + 1], c = I[t + 2];
				if( a == b || b == c || a == c ) continue;
				int[] f = (t & 1) == 0 ? Turned( a, b, c ) : Turned( b, a, c );
				To.Add( ((ulong)(uint)f[0] << 42) | ((ulong)(uint)f[1] << 21) | (ulong)(uint)f[2] );
			}
		}
		// (StripOrder's score of the last run: strips, then list, against the faces wanted, the strips' turned to their least corner)
		public long Score( List<int[]> P, int[][] WantList, int[][] WantStrip ) {
			int nPrefix = 0, nMatch = 0, i = 0;
			bool bBroken = false;
			foreach( int[] I in Sim.OutStrips ) {
				for( int t = 0; t + 2 < I.Length; t++ ) {
					int a = I[t], b = I[t + 1], c = I[t + 2], x;
					if( a == b || b == c || a == c ) continue;
					if( (t & 1) != 0 ) { x = a; a = b; b = x; }
					if( b < a && b < c ) { x = a; a = b; b = c; c = x; }
					else if( c < a && c < b ) { x = c; c = b; b = a; a = x; }
					if( i < WantStrip.Length && WantStrip[i][0] == a && WantStrip[i][1] == b && WantStrip[i][2] == c ) { nMatch++; if( !bBroken ) nPrefix++; } else if( i < WantStrip.Length ) bBroken = true;
					i++;
				}
			}
			if( i != WantStrip.Length ) bBroken = true;
			List<int> L = Sim.OutList;
			for( i = 0; i < WantList.Length; i++ ) {
				bool bIs = false;
				if( i < L.Count ) { int[] f = P[L[i]], w = WantList[i]; bIs = f[0] == w[0] && f[1] == w[1] && f[2] == w[2]; }
				if( bIs ) nMatch++; else bBroken = true;
				if( !bBroken ) nPrefix++;
			}
			return (long)nPrefix * 100000 + nMatch;
		}
	}

	class NvStrip {
		class Face {
			public bool Degenerate;
			public int V0, V1, V2;
			public int StripId = -1, TestStripId = -1, ExperimentId = -1;
			public Face( int v0, int v1, int v2, bool bDegenerate ) { V0 = v0; V1 = v1; V2 = v2; Degenerate = bDegenerate; }
		}

		class Edge {
			public Face Face0, Face1;
			public int V0, V1;
			public Edge NextV0, NextV1;
			public Edge( int v0, int v1 ) { V0 = v0; V1 = v1; }
		}

		class StripInfo {
			public Face StartFace;
			public Edge StartEdge;
			public bool ToV1;
			public List<Face> Faces = new List<Face>();
			public int StripId, ExperimentId;
			public bool Visited;
			public int NumDegenerates;
			public StripInfo( Face f, Edge e, bool toV1, int nStripId, int nExperimentId ) { StartFace = f; StartEdge = e; ToV1 = toV1; StripId = nStripId; ExperimentId = nExperimentId; }

			public bool IsExperiment { get { return ExperimentId >= 0; } }
			public bool IsInStrip( Face f ) {
				if( f == null ) return false;
				return ExperimentId >= 0 ? f.TestStripId == StripId : f.StripId == StripId;
			}
			public bool IsMarked( Face f ) { return f.StripId >= 0 || (IsExperiment && f.ExperimentId == ExperimentId); }
			public void MarkTriangle( Face f ) {
				if( IsExperiment ) {
					f.ExperimentId = ExperimentId;
					f.TestStripId = StripId;
				} else {
					f.ExperimentId = -1;
					f.StripId = StripId;
				}
			}
			public bool SharesEdge( Face f, Edge[] edges ) {
				Edge e = FindEdgeInfo( edges, f.V0, f.V1 );
				if( IsInStrip( e.Face0 ) || IsInStrip( e.Face1 ) ) return true;
				e = FindEdgeInfo( edges, f.V1, f.V2 );
				if( IsInStrip( e.Face0 ) || IsInStrip( e.Face1 ) ) return true;
				e = FindEdgeInfo( edges, f.V2, f.V0 );
				if( IsInStrip( e.Face0 ) || IsInStrip( e.Face1 ) ) return true;
				return false;
			}
			static bool Unique( List<Face> faces, Face f ) {
				bool b0 = false, b1 = false, b2 = false;
				for( int i = 0; i < faces.Count; i++ ) {
					if( !b0 && (faces[i].V0 == f.V0 || faces[i].V1 == f.V0 || faces[i].V2 == f.V0) ) b0 = true;
					if( !b1 && (faces[i].V0 == f.V1 || faces[i].V1 == f.V1 || faces[i].V2 == f.V1) ) b1 = true;
					if( !b2 && (faces[i].V0 == f.V2 || faces[i].V1 == f.V2 || faces[i].V2 == f.V2) ) b2 = true;
					if( b0 && b1 && b2 ) return false;
				}
				return true;
			}
			public void Build( Edge[] edges ) {
				List<int> scratch = new List<int>();
				List<Face> forward = new List<Face>(), backward = new List<Face>();
				forward.Add( StartFace );
				MarkTriangle( StartFace );
				int v0 = ToV1 ? StartEdge.V0 : StartEdge.V1;
				int v1 = ToV1 ? StartEdge.V1 : StartEdge.V0;
				scratch.Add( v0 );
				scratch.Add( v1 );
				int v2 = GetNextIndex( scratch, StartFace );
				scratch.Add( v2 );
				int nv0 = v1, nv1 = v2;
				Face next = FindOtherFace( edges, nv0, nv1, StartFace );
				while( next != null && !IsMarked( next ) ) {
					int testnv0 = nv1;
					int testnv1 = GetNextIndex( scratch, next );
					Face nextNext = FindOtherFace( edges, testnv0, testnv1, next );
					if( nextNext == null || IsMarked( nextNext ) ) {
						Face testNext = FindOtherFace( edges, nv0, testnv1, next );
						if( testNext != null && !IsMarked( testNext ) ) {
							Face temp = new Face( nv0, nv1, nv0, true );
							forward.Add( temp );
							MarkTriangle( temp );
							scratch.Add( nv0 );
							testnv0 = nv0;
							++NumDegenerates;
						}
					}
					forward.Add( next );
					MarkTriangle( next );
					scratch.Add( testnv1 );
					nv0 = testnv0;
					nv1 = testnv1;
					next = FindOtherFace( edges, nv0, nv1, next );
				}
				List<Face> tempAll = new List<Face>( forward );
				scratch.Clear();
				scratch.Add( v2 );
				scratch.Add( v1 );
				scratch.Add( v0 );
				nv0 = v1;
				nv1 = v0;
				next = FindOtherFace( edges, nv0, nv1, StartFace );
				while( next != null && !IsMarked( next ) ) {
					if( !Unique( tempAll, next ) ) break;
					int testnv0 = nv1;
					int testnv1 = GetNextIndex( scratch, next );
					Face nextNext = FindOtherFace( edges, testnv0, testnv1, next );
					if( nextNext == null || IsMarked( nextNext ) ) {
						Face testNext = FindOtherFace( edges, nv0, testnv1, next );
						if( testNext != null && !IsMarked( testNext ) ) {
							Face temp = new Face( nv0, nv1, nv0, true );
							backward.Add( temp );
							MarkTriangle( temp );
							scratch.Add( nv0 );
							testnv0 = nv0;
							++NumDegenerates;
						}
					}
					backward.Add( next );
					tempAll.Add( next );
					MarkTriangle( next );
					scratch.Add( testnv1 );
					nv0 = testnv0;
					nv1 = testnv1;
					next = FindOtherFace( edges, nv0, nv1, next );
				}
				for( int i = backward.Count - 1; i >= 0; i-- ) Faces.Add( backward[i] );
				Faces.AddRange( forward );
			}
		}

		class Cache {
			int[] Entries;
			public Cache( int n ) { Entries = Enumerable.Repeat( -1, n ).ToArray(); }
			public bool InCache( int e ) { for( int i = 0; i < Entries.Length; i++ ) if( Entries[i] == e ) return true; return false; }
			public void AddEntry( int e ) { for( int i = Entries.Length - 2; i >= 0; i-- ) Entries[i + 1] = Entries[i]; Entries[0] = e; }
#if LMTOOLS
		}

		// The faces of each strip (in order, degenerates out) and of the list, as GenerateStrips() would hand them back...
		public static void Generate( int[] anIndices, int nCacheSize, int nMinStrip, out List<List<int[]>> Strips, out List<int[]> ListFaces ) {
			NvStrip s = new NvStrip();
			s.Stripify( anIndices, nCacheSize, nMinStrip );
			Strips = s.OutStrips.Select( st => st.Faces.Where( f => !f.Degenerate && !IsDegenerate( f ) ).Select( f => new[] { f.V0, f.V1, f.V2 } ).ToList() ).ToList();
			ListFaces = s.OutFaces.Where( f => !f.Degenerate ).Select( f => new[] { f.V0, f.V1, f.V2 } ).ToList();
#endif
		}

		// The same, but each strip's triangles as they're drawn: CreateStrips() (no stitching) turns a strip's faces into
		// indices (a first index tapped twice when the first face's winding needs it), and a strip draws its triangle t
		// with corners 1 and 0 swapped for odd t; a face whose winding disagrees with its neighbours comes out flipped...
		public static void GenerateDrawn( int[] anIndices, int nCacheSize, int nMinStrip, out List<List<int[]>> DrawnStrips, out List<int[]> ListFaces ) {
			NvStrip s = new NvStrip();
			s.Stripify( anIndices, nCacheSize, nMinStrip );
			ListFaces = s.OutFaces.Where( f => !f.Degenerate ).Select( f => new[] { f.V0, f.V1, f.V2 } ).ToList();
			DrawnStrips = new List<List<int[]>>();
			foreach( StripInfo st in s.OutStrips ) {
				List<int> I = CreateStrip( st );
				List<int[]> D = new List<int[]>();
				for( int t = 0; t + 2 < I.Count; t++ ) {
					int i0 = I[t], i1 = I[t + 1], i2 = I[t + 2];
					if( i0 == i1 || i1 == i2 || i0 == i2 ) continue;
					D.Add( (t & 1) == 0 ? new[] { i0, i1, i2 } : new[] { i1, i0, i2 } );
				}
				DrawnStrips.Add( D );
			}
		}

		// The same, each strip as the indices CreateStrips() writes (the doubled first index and the swaps kept)...
		public static void GenerateIndices( int[] anIndices, int nCacheSize, int nMinStrip, out List<List<int>> IndexStrips, out List<int[]> ListFaces ) {
			NvStrip s = new NvStrip();
			s.Stripify( anIndices, nCacheSize, nMinStrip );
			ListFaces = s.OutFaces.Where( f => !f.Degenerate ).Select( f => new[] { f.V0, f.V1, f.V2 } ).ToList();
			IndexStrips = s.OutStrips.Select( st => CreateStrip( st ) ).ToList();
		}

		// One strip's indices (NvStripifier::CreateStrips(), bStitchStrips false)...
		static List<int> CreateStrip( StripInfo strip ) {
			List<int> I = new List<int>();
			int n = strip.Faces.Count;
			Face first = new Face( strip.Faces[0].V0, strip.Faces[0].V1, strip.Faces[0].V2, false );
			if( n > 1 ) {
				int nUnique = GetUniqueVertexInB( strip.Faces[1], first );
				if( nUnique == first.V1 ) { int t = first.V0; first.V0 = first.V1; first.V1 = t; }
				else if( nUnique == first.V2 ) { int t = first.V0; first.V0 = first.V2; first.V2 = t; }
				if( n > 2 ) {
					if( IsDegenerate( strip.Faces[1] ) ) {
						int pivot = strip.Faces[1].V1;
						if( first.V1 == pivot ) { int t = first.V1; first.V1 = first.V2; first.V2 = t; }
					} else {
						int s0, s1;
						GetSharedVertices( strip.Faces[2], first, out s0, out s1 );
						if( s0 == first.V1 && s1 == -1 ) { int t = first.V1; first.V1 = first.V2; first.V2 = t; }
					}
				}
			}
			if( !IsCW( strip.Faces[0], first.V0, first.V1 ) ) I.Add( first.V0 );
			I.Add( first.V0 );
			I.Add( first.V1 );
			I.Add( first.V2 );
			Face last = first;
			for( int j = 1; j < n; j++ ) {
				int nUnique = GetUniqueVertexInB( last, strip.Faces[j] );
				if( nUnique != -1 ) {
					I.Add( nUnique );
					last = new Face( last.V1, last.V2, nUnique, false );
				} else {
					I.Add( strip.Faces[j].V2 );
					last = new Face( strip.Faces[j].V0, strip.Faces[j].V1, strip.Faces[j].V2, false );
				}
			}
			return I;
		}

		int CacheSize, MinStripLength;
		float MeshJump;
		bool FirstTimeResetPoint;
		List<StripInfo> OutStrips = new List<StripInfo>();
		List<Face> OutFaces = new List<Face>();

		void Stripify( int[] anIndices, int nCacheSize, int nMinStrip ) {
			MeshJump = 0.0f;
			FirstTimeResetPoint = true;
			int numSamples = 10;
			CacheSize = Math.Max( 1, nCacheSize - 6 );
			MinStripLength = nMinStrip;
			int nMax = anIndices.Length > 0 ? anIndices.Max() : 0;
			List<Face> faces;
			Edge[] edges;
			BuildStripifyInfo( anIndices, nMax, out faces, out edges );
			if( faces.Count != 0 ) {
				List<StripInfo> allStrips = new List<StripInfo>();
				FindAllStrips( allStrips, faces, edges, numSamples );
				SplitUpStripsAndOptimize( allStrips, edges );
			}
		}

		static Edge FindEdgeInfo( Edge[] edges, int v0, int v1 ) {
			Edge e = edges[v0];
			while( e != null ) {
				if( e.V0 == v0 ) {
					if( e.V1 == v1 ) return e;
					e = e.NextV0;
				} else {
					if( e.V0 == v1 ) return e;
					e = e.NextV1;
				}
			}
			return null;
		}

		static Face FindOtherFace( Edge[] edges, int v0, int v1, Face f ) {
			Edge e = FindEdgeInfo( edges, v0, v1 );
			if( e == null && v0 == v1 ) return null;
			if( e == null ) return null;
			return e.Face0 == f ? e.Face1 : e.Face0;
		}

		static bool IsDegenerate( Face f ) { return f.V0 == f.V1 || f.V0 == f.V2 || f.V1 == f.V2; }
		static bool IsDegenerate( int v0, int v1, int v2 ) { return v0 == v1 || v0 == v2 || v1 == v2; }

		static void BuildStripifyInfo( int[] anIndices, int nMax, out List<Face> faces, out Edge[] edges ) {
			faces = new List<Face>();
			edges = new Edge[nMax + 1];
			int numTris = anIndices.Length / 3, index = 0;
			for( int i = 0; i < numTris; i++ ) {
				int v0 = anIndices[index++], v1 = anIndices[index++], v2 = anIndices[index++];
				if( IsDegenerate( v0, v1, v2 ) ) continue;
				Face f = new Face( v0, v1, v2, false );
				int[,] E = { { v0, v1 }, { v1, v2 }, { v2, v0 } };
				for( int k = 0; k < 3; k++ ) {
					int a = E[k, 0], b = E[k, 1];
					Edge e = FindEdgeInfo( edges, a, b );
					if( e == null ) {
						e = new Edge( a, b );
						e.NextV0 = edges[a];
						e.NextV1 = edges[b];
						edges[a] = e;
						edges[b] = e;
						e.Face0 = f;
					} else if( e.Face1 == null ) {
						e.Face1 = f;
					}
				}
				faces.Add( f );
			}
		}

		static int FindStartPoint( List<Face> faces, Edge[] edges ) {
			int bestCtr = -1, bestIndex = -1;
			for( int i = 0; i < faces.Count; i++ ) {
				int ctr = 0;
				if( FindOtherFace( edges, faces[i].V0, faces[i].V1, faces[i] ) == null ) ctr++;
				if( FindOtherFace( edges, faces[i].V1, faces[i].V2, faces[i] ) == null ) ctr++;
				if( FindOtherFace( edges, faces[i].V2, faces[i].V0, faces[i] ) == null ) ctr++;
				if( ctr > bestCtr ) {
					bestCtr = ctr;
					bestIndex = i;
				}
			}
			return bestCtr == 0 ? -1 : bestIndex;
		}

		Face FindGoodResetPoint( List<Face> faces, Edge[] edges ) {
			Face result = null;
			int numFaces = faces.Count, startPoint;
			if( FirstTimeResetPoint ) {
				startPoint = FindStartPoint( faces, edges );
				FirstTimeResetPoint = false;
			} else {
				startPoint = JumpTo( numFaces, MeshJump );
			}
			if( startPoint == -1 ) startPoint = JumpTo( numFaces, MeshJump );
			int i = startPoint;
			do {
				if( faces[i].StripId < 0 ) {
					result = faces[i];
					break;
				}
				if( ++i >= numFaces ) i = 0;
			} while( i != startPoint );
			MeshJump += 0.1f;
			if( MeshJump > 1.0f ) MeshJump = 0.05f;
			return result;
		}

		static int GetUniqueVertexInB( Face a, Face b ) {
			if( b.V0 != a.V0 && b.V0 != a.V1 && b.V0 != a.V2 ) return b.V0;
			if( b.V1 != a.V0 && b.V1 != a.V1 && b.V1 != a.V2 ) return b.V1;
			if( b.V2 != a.V0 && b.V2 != a.V1 && b.V2 != a.V2 ) return b.V2;
			return -1;
		}

		static int GetNextIndex( List<int> indices, Face f ) {
			int n = indices.Count;
			int v0 = indices[n - 2], v1 = indices[n - 1];
			if( f.V0 != v0 && f.V0 != v1 ) return f.V0;
			if( f.V1 != v0 && f.V1 != v1 ) return f.V1;
			if( f.V2 != v0 && f.V2 != v1 ) return f.V2;
			if( f.V0 == f.V1 || f.V0 == f.V2 ) return f.V0;
			else if( f.V1 == f.V0 || f.V1 == f.V2 ) return f.V1;
			else if( f.V2 == f.V0 || f.V2 == f.V1 ) return f.V2;
			return -1;
		}

		static bool FindTraversal( Edge[] edges, StripInfo strip, out Face startFace, out Edge startEdge, out bool toV1 ) {
			int v = strip.ToV1 ? strip.StartEdge.V1 : strip.StartEdge.V0;
			Face untouched = null;
			Edge e = edges[v];
			while( e != null ) {
				Face f0 = e.Face0, f1 = e.Face1;
				if( (f0 != null && !strip.IsInStrip( f0 )) && f1 != null && !strip.IsMarked( f1 ) ) {
					untouched = f1;
					break;
				}
				if( (f1 != null && !strip.IsInStrip( f1 )) && f0 != null && !strip.IsMarked( f0 ) ) {
					untouched = f0;
					break;
				}
				e = (e.V0 == v ? e.NextV0 : e.NextV1);
			}
			startFace = untouched;
			startEdge = e;
			toV1 = false;
			if( e != null ) {
				if( strip.SharesEdge( startFace, edges ) ) toV1 = (e.V0 == v);
				else toV1 = (e.V1 == v);
			}
			return startFace != null;
		}

		// pasm's x87 code leaves a quotient on the FPU stack (double precision) and compares it with the best so far, kept
		// in memory as a float: with equal quotients a later strip wins "<" when the float was rounded up, ">" when it was
		// rounded down (pasm.exe at file offsets 0xdeaa5 and 0xdebb0; the experiments' average at 0xdf580 is compared and
		// kept at double, so the first of equals wins there).  Bit 1: the first strip's cost; 2: the next strip's cache hits;
		// 4: the reset point's product, cut to a whole number as it is (as a float it can round up to the next: 81 faces)...
		public static int X87 = 7;
		public static int JumpTo( int nFaces, float fJump ) { return (X87 & 4) != 0 ? (int)((double)(nFaces - 1) * (double)fJump) : (int)(float)((float)(nFaces - 1) * fJump); }
		static float AvgStripSize( List<StripInfo> strips ) {
			int sizeAccum = 0;
			foreach( StripInfo s in strips ) {
				sizeAccum += s.Faces.Count;
				sizeAccum -= s.NumDegenerates;
			}
			return (float)sizeAccum / (float)strips.Count;
		}

		void FindAllStrips( List<StripInfo> allStrips, List<Face> faces, Edge[] edges, int numSamples ) {
			int experimentId = 0, stripId = 0;
			bool done = false;
			while( !done ) {
				List<StripInfo>[] experiments = new List<StripInfo>[numSamples * 6];
				for( int k = 0; k < experiments.Length; k++ ) experiments[k] = new List<StripInfo>();
				int experimentIndex = 0;
				HashSet<Face> resetPoints = new HashSet<Face>();
				for( int i = 0; i < numSamples; i++ ) {
					Face next = FindGoodResetPoint( faces, edges );
					if( next == null ) {
						done = true;
						break;
					} else if( resetPoints.Contains( next ) ) {
						continue;
					}
					resetPoints.Add( next );
					Edge e01 = FindEdgeInfo( edges, next.V0, next.V1 );
					experiments[experimentIndex++].Add( new StripInfo( next, e01, true, stripId++, experimentId++ ) );
					experiments[experimentIndex++].Add( new StripInfo( next, e01, false, stripId++, experimentId++ ) );
					Edge e12 = FindEdgeInfo( edges, next.V1, next.V2 );
					experiments[experimentIndex++].Add( new StripInfo( next, e12, true, stripId++, experimentId++ ) );
					experiments[experimentIndex++].Add( new StripInfo( next, e12, false, stripId++, experimentId++ ) );
					Edge e20 = FindEdgeInfo( edges, next.V2, next.V0 );
					experiments[experimentIndex++].Add( new StripInfo( next, e20, true, stripId++, experimentId++ ) );
					experiments[experimentIndex++].Add( new StripInfo( next, e20, false, stripId++, experimentId++ ) );
				}
				int numExperiments = experimentIndex;
				for( int i = 0; i < numExperiments; i++ ) {
					experiments[i][0].Build( edges );
					int expId = experiments[i][0].ExperimentId;
					StripInfo iter = experiments[i][0];
					Face sf;
					Edge se;
					bool sv;
					while( FindTraversal( edges, iter, out sf, out se, out sv ) ) {
						iter = new StripInfo( sf, se, sv, stripId++, expId );
						iter.Build( edges );
						experiments[i].Add( iter );
					}
				}
				int bestIndex = 0;
				double bestValue = 0;
				for( int i = 0; i < numExperiments; i++ ) {
					float value = AvgStripSize( experiments[i] ) * 1.0f + ((float)experiments[i].Count * 0.0f);
					if( value > bestValue ) {
						bestValue = value;
						bestIndex = i;
					}
				}
				if( numExperiments > 0 ) {
					foreach( StripInfo st in experiments[bestIndex] ) {
						st.ExperimentId = -1;
						allStrips.Add( st );
						foreach( Face f in st.Faces ) st.MarkTriangle( f );
					}
				}
			}
		}

		static int NumNeighbors( Face f, Edge[] edges ) {
			int n = 0;
			if( FindOtherFace( edges, f.V0, f.V1, f ) != null ) n++;
			if( FindOtherFace( edges, f.V1, f.V2, f ) != null ) n++;
			if( FindOtherFace( edges, f.V2, f.V0, f ) != null ) n++;
			return n;
		}

		static void UpdateCacheStrip( Cache c, StripInfo s ) {
			foreach( Face f in s.Faces ) {
				if( !c.InCache( f.V0 ) ) c.AddEntry( f.V0 );
				if( !c.InCache( f.V1 ) ) c.AddEntry( f.V1 );
				if( !c.InCache( f.V2 ) ) c.AddEntry( f.V2 );
			}
		}

		static double CalcNumHitsStripD( Cache c, StripInfo s ) {
			int hits = 0, n = 0;
			foreach( Face f in s.Faces ) {
				if( c.InCache( f.V0 ) ) ++hits;
				if( c.InCache( f.V1 ) ) ++hits;
				if( c.InCache( f.V2 ) ) ++hits;
				n++;
			}
			return (double)hits / (double)n;
		}

		static float CalcNumHitsStrip( Cache c, StripInfo s ) {
			int hits = 0, n = 0;
			foreach( Face f in s.Faces ) {
				if( c.InCache( f.V0 ) ) ++hits;
				if( c.InCache( f.V1 ) ) ++hits;
				if( c.InCache( f.V2 ) ) ++hits;
				n++;
			}
			return (float)hits / (float)n;
		}

		static int CalcNumHitsFace( Cache c, Face f ) {
			int hits = 0;
			if( c.InCache( f.V0 ) ) hits++;
			if( c.InCache( f.V1 ) ) hits++;
			if( c.InCache( f.V2 ) ) hits++;
			return hits;
		}

		static bool IsCW( Face f, int v0, int v1 ) {
			if( f.V0 == v0 ) return f.V1 == v1;
			else if( f.V1 == v0 ) return f.V2 == v1;
			else return f.V0 == v1;
		}

		static void GetSharedVertices( Face a, Face b, out int vertex0, out int vertex1 ) {
			vertex0 = -1;
			vertex1 = -1;
			foreach( int fv in new[] { b.V0, b.V1, b.V2 } ) {
				if( fv == a.V0 || fv == a.V1 || fv == a.V2 ) {
					if( vertex0 == -1 ) vertex0 = fv;
					else {
						vertex1 = fv;
						return;
					}
				}
			}
		}

		void RemoveSmallStrips( List<StripInfo> allStrips, List<StripInfo> bigStrips, List<Face> faceList ) {
			faceList.Clear();
			bigStrips.Clear();
			List<Face> temp = new List<Face>();
			foreach( StripInfo s in allStrips ) {
				if( s.Faces.Count < MinStripLength ) temp.AddRange( s.Faces );
				else bigStrips.Add( s );
			}
			bool[] visited = new bool[temp.Count];
			Cache c = new Cache( CacheSize );
			while( true ) {
				int bestNumHits = -1, bestIndex = 0;
				for( int i = 0; i < temp.Count; i++ ) {
					if( visited[i] ) continue;
					int hits = CalcNumHitsFace( c, temp[i] );
					if( hits > bestNumHits ) {
						bestNumHits = hits;
						bestIndex = i;
					}
				}
				if( bestNumHits == -1 ) break;
				visited[bestIndex] = true;
				Face f = temp[bestIndex];
				if( !c.InCache( f.V0 ) ) c.AddEntry( f.V0 );
				if( !c.InCache( f.V1 ) ) c.AddEntry( f.V1 );
				if( !c.InCache( f.V2 ) ) c.AddEntry( f.V2 );
				faceList.Add( f );
			}
		}

		void SplitUpStripsAndOptimize( List<StripInfo> allStrips, Edge[] edges ) {
			int threshold = CacheSize;
			List<StripInfo> tempStrips = new List<StripInfo>();
			for( int i = 0; i < allStrips.Count; i++ ) {
				List<Face> F = allStrips[i].Faces;
				int actual = F.Count( f => !IsDegenerate( f ) );
				if( actual > threshold ) {
					int numTimes = actual / threshold, numLeftover = actual % threshold;
					int degenerateCount = 0, j;
					for( j = 0; j < numTimes; j++ ) {
						StripInfo cur = new StripInfo( null, null, false, 0, -1 );
						int faceCtr = j * threshold + degenerateCount;
						bool bFirstTime = true;
						while( faceCtr < threshold + (j * threshold) + degenerateCount ) {
							if( IsDegenerate( F[faceCtr] ) ) {
								degenerateCount++;
								if( (((faceCtr + 1) != threshold + (j * threshold) + degenerateCount) || ((j == numTimes - 1) && (numLeftover < 4) && (numLeftover > 0))) && !bFirstTime ) {
									cur.Faces.Add( F[faceCtr++] );
								} else {
									++faceCtr;
								}
							} else {
								cur.Faces.Add( F[faceCtr++] );
								bFirstTime = false;
							}
						}
						if( j == numTimes - 1 ) {
							if( numLeftover < 4 && numLeftover > 0 ) {
								int ctr = 0;
								while( ctr < numLeftover ) {
									if( !IsDegenerate( F[faceCtr] ) ) {
										cur.Faces.Add( F[faceCtr++] );
										++ctr;
									} else {
										cur.Faces.Add( F[faceCtr++] );
										++degenerateCount;
									}
								}
								numLeftover = 0;
							}
						}
						tempStrips.Add( cur );
					}
					int leftOff = j * threshold + degenerateCount;
					if( numLeftover != 0 ) {
						StripInfo cur = new StripInfo( null, null, false, 0, -1 );
						int ctr = 0;
						bool bFirstTime = true;
						while( ctr < numLeftover ) {
							if( !IsDegenerate( F[leftOff] ) ) {
								ctr++;
								bFirstTime = false;
								cur.Faces.Add( F[leftOff++] );
							} else if( !bFirstTime ) {
								cur.Faces.Add( F[leftOff++] );
							} else {
								leftOff++;
							}
						}
						tempStrips.Add( cur );
					}
				} else {
					StripInfo cur = new StripInfo( null, null, false, 0, -1 );
					cur.Faces.AddRange( F );
					tempStrips.Add( cur );
				}
			}
			List<StripInfo> tempStrips2 = new List<StripInfo>();
			RemoveSmallStrips( tempStrips, tempStrips2, OutFaces );
			OutStrips.Clear();
			if( tempStrips2.Count != 0 ) {
				Cache c = new Cache( CacheSize );
				int firstIndex = 0;
				float minCost = 10000.0f;
				for( int i = 0; i < tempStrips2.Count; i++ ) {
					int numNeighbors = 0;
					foreach( Face f in tempStrips2[i].Faces ) numNeighbors += NumNeighbors( f, edges );
					float currCost = (float)numNeighbors / (float)tempStrips2[i].Faces.Count;
					if( (X87 & 1) != 0 ? (double)numNeighbors / (double)tempStrips2[i].Faces.Count < (double)minCost : currCost < minCost ) {
						minCost = currCost;
						firstIndex = i;
					}
				}
				UpdateCacheStrip( c, tempStrips2[firstIndex] );
				OutStrips.Add( tempStrips2[firstIndex] );
				tempStrips2[firstIndex].Visited = true;
				bool bWantsCW = (tempStrips2[firstIndex].Faces.Count % 2) == 0;
				while( true ) {
					float bestNumHits = -1.0f;
					int bestIndex = 0;
					for( int i = 0; i < tempStrips2.Count; i++ ) {
						if( tempStrips2[i].Visited ) continue;
						float numHits = CalcNumHitsStrip( c, tempStrips2[i] );
						double dHits = (X87 & 2) != 0 ? CalcNumHitsStripD( c, tempStrips2[i] ) : numHits;
						if( dHits > bestNumHits ) {
							bestNumHits = numHits;
							bestIndex = i;
						} else if( dHits >= bestNumHits ) {
							StripInfo strip = tempStrips2[i];
							int n = strip.Faces.Count;
							Face first = new Face( strip.Faces[0].V0, strip.Faces[0].V1, strip.Faces[0].V2, false );
							if( n > 1 ) {
								int nUnique = GetUniqueVertexInB( strip.Faces[1], first );
								if( nUnique == first.V1 ) { int t = first.V0; first.V0 = first.V1; first.V1 = t; }
								else if( nUnique == first.V2 ) { int t = first.V0; first.V0 = first.V2; first.V2 = t; }
								if( n > 2 ) {
									int s0, s1;
									GetSharedVertices( strip.Faces[2], first, out s0, out s1 );
									if( s0 == first.V1 && s1 == -1 ) { int t = first.V1; first.V1 = first.V2; first.V2 = t; }
								}
							}
							if( bWantsCW == IsCW( strip.Faces[0], first.V0, first.V1 ) ) bestIndex = i;
						}
					}
					if( bestNumHits == -1.0f ) break;
					tempStrips2[bestIndex].Visited = true;
					UpdateCacheStrip( c, tempStrips2[bestIndex] );
					OutStrips.Add( tempStrips2[bestIndex] );
					bWantsCW = (tempStrips2[bestIndex].Faces.Count % 2 == 0) ? bWantsCW : !bWantsCW;
				}
			}
		}
	}
}
