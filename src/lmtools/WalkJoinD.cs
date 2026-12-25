//////////////////////////////////////////////////////////////////////////////////////
// WalkJoinD.cs - walkjoin as W5 left it (we02), kept whole beside the others. In use: -exactstrips, -fragsay, -mend with -goals and -full, W3_START=2;
// -first -worth -lead -sum -sum2 -roomy -sweep -tight -jit -late -paths -why and W3_AIM / W3_VERT / W3_ROOM / W3_ALONE were experiments.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/25/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class WalkJoinD {
		class One {
			public KindOrder.ListIn L; public Dictionary<int, List<int[]>> Of = new Dictionary<int, List<int[]>>(); public ListRun Run; public List<int[]> T; public int nList, nLo; public Dictionary<ulong, int> Face = new Dictionary<ulong, int>();
			public JointOrder.ChartVol Ch; public string Name { get { return Ch != null ? "charts" + Ch.Vol : KindOrder.KeyOf( L ); } }
			public int Cost; public Dictionary<int, List<int>> FromOf = new Dictionary<int, List<int>>();
		}
		static ulong _K( int[] f ) { int k = f[0] <= f[1] && f[0] <= f[2] ? 0 : f[1] <= f[2] ? 1 : 2; return ((ulong)(uint)f[k] << 42) | ((ulong)(uint)f[(k + 1) % 3] << 21) | (uint)f[(k + 2) % 3]; }

		// The corner each face starts at: by the collision data; a face it has none of (a needle) by the compiled list, where that is no strip's...
		static List<int[]> _Corners( KindOrder.ListIn L ) {
			List<int[]> In = KindOrder.CornersOf( L, L.In ); Dictionary<string, List<XbCollTri>> Coll = Decompile._CollByFace( L.Mesh, L.C.VB ); int nList = L.Want.Count < 12 || L.C.StripCount == 0 ? L.Want.Count : L.C.ListTriCount;
			var Of = new Dictionary<ulong, int[]>(); for( int k = 0; k < nList; k++ ) Of[_K( L.Want[k] )] = L.Want[k];
			return In.Select( t => { int[] h; return !Coll.ContainsKey( Decompile._RotKey( t[0], t[1], t[2] ) ) && Of.TryGetValue( _K( t ), out h ) ? (int[])h.Clone() : t; } ).ToList();
		}

		// How far an order is from the compiled list: neighbours in the list that are none, strips that are not there or not next to the one before,
		// vertices first used too late, collision packets out of order...
		// (what a list draws that our source has not: is it all in strips and without a collision triangle?  Then it is no triangle, but the strip's own: after a step onto an exact twin a corner stands twice, and the next faces come out turned over)
		static bool _StripOnly( KindOrder.ListIn L ) {
			if( L.In.Count == 0 || L.In.Count > L.Want.Count ) return false; var Bf = Decompile._CollByFace( L.Mesh, L.C.VB ); var Left = new Dictionary<string, int>(); foreach( int[] t in L.In ) { string k = Decompile._RotKey( t[0], t[1], t[2] ); int n; Left.TryGetValue( k, out n ); Left[k] = n + 1; }
			for( int i = 0; i < L.Want.Count; i++ ) { string k = Decompile._RotKey( L.Want[i][0], L.Want[i][1], L.Want[i][2] ); int n; if( Left.TryGetValue( k, out n ) && n > 0 ) { Left[k] = n - 1; continue; } if( i < L.C.ListTriCount || Bf.ContainsKey( k ) ) return false; }
			return true;
		}
		static bool s_bFirst; static int s_nLate = 1;		// (what a vertex brought in too late costs)
		// (-byround: with it, the faces not yet in a strip when the first round goes wrong, a few to the point)
		static bool s_bRound, s_bLead, s_bWorth, s_bSum; static List<int> s_G = new List<int>(), s_S = new List<int>(), s_F = new List<int>();
		static int[] _WantAt( One o, List<int[]> P ) {
			var At = new Dictionary<ulong, int>(); int[] anNext = new int[P.Count]; for( int i = P.Count - 1; i >= 0; i-- ) { ulong u = _K( P[i] ); int h; anNext[i] = At.TryGetValue( u, out h ) ? h : -1; At[u] = i; }
			int[] anW = new int[o.nList]; for( int i = 0; i < anW.Length; i++ ) { ulong u = _K( o.L.Want[i] ); int h; if( !At.TryGetValue( u, out h ) || h < 0 ) return null; anW[i] = h; At[u] = anNext[h]; } return anW;
		}
		static int _Cost( One o, List<int[]> P ) {
			int n = _Cost0( o, P ); if( !s_bRound || n == 0 || n >= 1000 || P.Count < 12 || o.Ch != null ) return n;
			int[] anW = _WantAt( o, P ); bool[] ab; o.Run.SumUp = s_bSum; try { if( anW == null || !o.Run.FirstOdd( P, anW, s_G, s_S, s_F, out ab, false ) ) return n; } finally { o.Run.SumUp = false; } if( s_bLead ) { int nLateV = 0, nT = -1; var Sv = new HashSet<int>(); foreach( int[] t in P ) foreach( int i in t ) if( i >= o.nLo && Sv.Add( i ) ) { if( i < nT ) nLateV++; else nT = i; } return 1 + n / 10 + 2 * s_nLate * nLateV + (s_bSum ? (int)(2 * o.Run.OddSum) : s_bWorth ? Math.Max( 1, 6 * P.Count - (int)o.Run.OddGain ) : P.Count - o.Run.OddDone) + (s_bSum ? 0 : o.Run.OddDo < 0 ? 6 : Math.Min( 5, o.Run.Rivals.Count )); } return n + 1 + (P.Count - o.Run.OddDone) / 2 + (o.Run.OddDo < 0 ? 5 : Math.Min( 4, o.Run.Rivals.Count ));
		}
		static int _Cost0( One o, List<int[]> P ) {
			int n = 0, nLast = -1, nNew = -1;
			// (under 12: never stripped, the order itself)
			if( P.Count < 12 ) { foreach( int[] t in P ) { int id = nLast + 1 < o.L.Want.Count && _K( o.L.Want[nLast + 1] ) == _K( t ) ? nLast + 1 : o.L.Want.FindIndex( x => _K( x ) == _K( t ) ); if( id != nLast + 1 ) n++; if( id >= 0 && o.L.Want[id][0] != t[0] ) n++; nLast = id; } return n; }
			if( !o.Run.Do( P, false ) ) return 1000;
			foreach( int i in o.Run.Sim.OutList ) { ulong u = _K( P[i] ); int id; if( nLast + 1 >= 0 && nLast + 1 < o.nList && _K( o.L.Want[nLast + 1] ) == u ) id = nLast + 1; else if( !o.Face.TryGetValue( u, out id ) ) id = -9; if( id != nLast + 1 ) n++; nLast = id; }		// (a face can stand in a list twice)
			n += Math.Abs( o.Run.Sim.OutList.Count - o.nList );
			int nAt = -1;
			foreach( int[] s in o.Run.Sim.OutStrips ) { int k = o.T.FindIndex( t => t.SequenceEqual( s ) ); if( k < 0 ) n += 3; else if( k != nAt + 1 ) n++; if( k >= 0 ) nAt = k; }
			n += 3 * Math.Abs( o.Run.Sim.OutStrips.Count - o.T.Count );
			var Seen = new HashSet<int>();
			foreach( int[] t in P ) foreach( int i in t ) if( i >= o.nLo && Seen.Add( i ) ) { if( i < nNew ) n += s_nLate; nNew = i; }
			if( !Decompile._SegCollOrderOk( o.L.Mesh, o.L.C, P ) ) n += s_nLate;
			// (-first: a long list told by its first strip that is wrong, the ones after it hang on that; its faces that are not the compiled one's)
			if( s_bFirst && n > 0 && o.T.Count > 5 ) {
				var Os = o.Run.Sim.OutStrips; int w = 0; while( w < o.T.Count && w < Os.Count && Os[w].SequenceEqual( o.T[w] ) ) w++;
				if( w < o.T.Count ) { Func<int[], HashSet<ulong>> Fs = z => new HashSet<ulong>( Enumerable.Range( 0, z.Length - 2 ).Select( q => _K( (q & 1) == 0 ? new[] { z[q], z[q + 1], z[q + 2] } : new[] { z[q + 1], z[q], z[q + 2] } ) ) ); HashSet<ulong> W = Fs( o.T[w] ), G = w < Os.Count ? Fs( Os[w] ) : new HashSet<ulong>(); int d = W.Count( x => !G.Contains( x ) ) + G.Count( x => !W.Contains( x ) ); int nV = 0, nN9 = -1; var S9 = new HashSet<int>(); foreach( int[] t in P ) foreach( int i in t ) if( i >= o.nLo && S9.Add( i ) ) { if( i < nN9 ) nV++; nN9 = i; } if( !Decompile._SegCollOrderOk( o.L.Mesh, o.L.C, P ) ) nV++; return 40 * (o.T.Count - w) + Math.Min( 36, d ) + (d == 0 ? 1 : 0) + 25 * nV; }
			}
			return n;
		}

		public static int Run( string[] asArgs ) {
			JointOrder.ChartVol.ShapesFirst = true;
			Func<string, string> Opt = s => { int i = Array.IndexOf( asArgs, s ); return i > 0 ? asArgs[i + 1] : null; };
			s_bFirst = asArgs.Contains( "-first" ); bool bAll = asArgs.Contains( "-all" ); int nRuns = int.Parse( Opt( "-runs" ) ?? "0" ), nSeed = int.Parse( Opt( "-seed" ) ?? "1" ); string sWorld = asArgs[5].ToLowerInvariant(); int nKind = int.Parse( asArgs[6] ); Directory.CreateDirectory( asArgs[4] );
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && x.Base.ToLowerInvariant() == sWorld ); XbWorld w = XbWorld.Read( M, e );
				ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[2], sWorld + ".wld" ) ) ); var Whence = new Dictionary<ApeMaterial, List<int[]>>(); KindOrder.Both.Clear(); WalkLists.Tag( f );
				ApeFile p = WalkLists.Cut( f, M.Read( e ), KindOrder.Both, Whence ); ApeMaterial Mine = f.Segments.SelectMany( s => s.Materials ).ElementAt( nKind ); ApeSegment sg = f.Segments.First( s => s.Materials.Contains( Mine ) );
				// (the designers' triangles by place)
				var Theirs = new HashSet<string>(); Func<Vec3, string> At = v => Math.Round( v.X * 100 ) + "," + Math.Round( v.Y * 100 ) + "," + Math.Round( v.Z * 100 ); Func<IEnumerable<Vec3>, string> Key = v => string.Join( "|", v.Select( At ).OrderBy( x => x, StringComparer.Ordinal ) );
				if( Opt( "-fixed" ) != null ) foreach( ApeSegment s in ApeFile.Read( File.ReadAllBytes( Path.Combine( Opt( "-fixed" ), sWorld + ".wld" ) ) ).Segments ) for( int i = 0; i + 2 < s.Indices.Count; i += 3 ) Theirs.Add( Key( Enumerable.Range( 0, 3 ).Select( k => s.Verts[(int)s.Indices[i + k]].Pos ) ) );
				HashSet<int> FreeOf = Opt( "-free" ) == null ? null : new HashSet<int>( File.ReadAllLines( Opt( "-free" ) ).Select( x => x.Split( '\t' ) ).Where( x => int.Parse( x[0] ) == nKind ).Select( x => int.Parse( x[1] ) ) );
				Func<int, bool> IsFree = i => bAll || (FreeOf != null && FreeOf.Contains( i )) || FreeOf == null && !Theirs.Contains( Key( Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)Mine.FirstIndex + i * 3 + k]].Pos ) ) );
				var Alts = new Dictionary<int, List<Tuple<int, List<string>>>>();		// (a cut triangle's first corners that begin every piece rightly, each with its pieces in the order they are filed)
				var Turn = new Dictionary<int, int>(); var Lists = new List<One>(); byte[] aWorld = M.Read( e );
				// (the corner a cut triangle starts at: the one from which its pieces start where the collision data has them start; pasm's fan begins by it)
				{
					var Want = new Dictionary<int, Dictionary<string, string>>(); Func<Vec3, string> Fine = v => Math.Round( v.X * 1000 ) + "," + Math.Round( v.Y * 1000 ) + "," + Math.Round( v.Z * 1000 );
					foreach( KindOrder.ListIn L in KindOrder.Lists( p, w ) ) {
						List<int[]> In = _Corners( L );
						for( int k = 0; k < L.In.Count; k++ ) {
							int[] x = Whence[L.FromM[k].M][L.From[k]]; if( x[0] != nKind || x[3] < 2 || x[2] == 1 ) continue;
							Dictionary<string, string> h; if( !Want.TryGetValue( x[1], out h ) ) Want[x[1]] = h = new Dictionary<string, string>();
							string[] q = In[k].Select( i => Fine( L.Mesh.GetVertex( L.C.VB, i ).Pos ) ).ToArray(); h[string.Join( "|", q.OrderBy( y => y, StringComparer.Ordinal ) )] = q[0];
						}
					}
					var Clip = new PasmClip( aWorld ); int nTurned = 0; var Tie = new Dictionary<int, List<Tuple<int, List<string>>>>();
					foreach( var kv in Want ) {
						int n0 = (int)Mine.FirstIndex + kv.Key * 3, nTop = -1, nR = 0; ApeVert[] v = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[n0 + k]] ).ToArray();
						for( int q = 0; q < 3; q++ ) {
							PasmClip.Vert[] t = Enumerable.Range( 0, 3 ).Select( k => v[(q + k) % 3] ).Select( y => new PasmClip.Vert { P = y.Pos, A = new[] { y.Norm.X, y.Norm.Y, y.Norm.Z, y.U[0], y.V[0], y.A } } ).ToArray(); int n = 0; var Sq = new List<string>();
							foreach( PasmClip.Piece y in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) { string[] c = y.V.Select( z => Fine( z.P ) ).ToArray(); Sq.Add( string.Join( "|", c.OrderBy( z => z, StringComparer.Ordinal ) ) + "#" + c[0] ); string sHas; if( kv.Value.TryGetValue( string.Join( "|", c.OrderBy( z => z, StringComparer.Ordinal ) ), out sHas ) ) n += sHas == c[0] ? 101 : 100; }
							if( Environment.GetEnvironmentVariable( "W3_ITEM" ) == kv.Key.ToString() ) { Console.WriteLine( "  item {0} from corner {1}: {2} of {3} pieces, {4} begin rightly", kv.Key, q, n / 100, kv.Value.Count, n % 100 ); foreach( PasmClip.Piece y in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) { string[] c = y.V.Select( z => Fine( z.P ) ).ToArray(); string sHas; bool bHas = kv.Value.TryGetValue( string.Join( "|", c.OrderBy( z => z, StringComparer.Ordinal ) ), out sHas ); Console.WriteLine( "      vol {0}: {1} {2}", y.Vol, string.Join( " ", c ), !bHas ? "not there" : sHas == c[0] ? "" : "begins at " + sHas ); } }
							if( Environment.GetEnvironmentVariable( "W3_ALLALT" ) != null && n / 100 == kv.Value.Count ) { List<Tuple<int, List<string>>> t9; if( !Tie.TryGetValue( kv.Key, out t9 ) ) Tie[kv.Key] = t9 = new List<Tuple<int, List<string>>>(); if( n > nTop ) t9.Insert( 0, Tuple.Create( q, Sq ) ); else t9.Add( Tuple.Create( q, Sq ) ); }
							else if( n >= nTop ) { if( n > nTop ) Tie[kv.Key] = new List<Tuple<int, List<string>>>(); Tie[kv.Key].Add( Tuple.Create( q, Sq ) ); }
							if( n > nTop ) { nTop = n; nR = q; }
						}
						if( nTop != kv.Value.Count * 101 ) Console.WriteLine( "  item {0}: {1} of {2} pieces found, {3} from the right corner (first corner {4}): {5}", kv.Key, nTop / 100, kv.Value.Count, nTop % 100, nR, string.Join( " ", v.Select( y => y.Pos.ToString() ) ) );
						if( nR == 0 ) continue;
						uint[] i0 = { sg.Indices[n0], sg.Indices[n0 + 1], sg.Indices[n0 + 2] }; for( int k = 0; k < 3; k++ ) sg.Indices[n0 + k] = i0[(nR + k) % 3];
						Turn[kv.Key] = nR; nTurned++;
					}
					if( nTurned > 0 ) { Whence.Clear(); KindOrder.Both.Clear(); p = WalkLists.Cut( f, aWorld, KindOrder.Both, Whence ); }
					foreach( var kv in Tie ) { var L = new List<Tuple<int, List<string>>>(); foreach( var t in kv.Value ) if( !L.Any( u => u.Item2.SequenceEqual( t.Item2 ) ) ) L.Add( t ); if( L.Count > 1 ) Alts[kv.Key] = L; } if( Alts.Count > 0 ) Console.WriteLine( "  {0} cut triangles may begin at another corner and be filed otherwise", Alts.Count );
					Console.WriteLine( "  {0} of {1} cut triangles turned to another first corner", nTurned, Want.Count );
				}
				if( Environment.GetEnvironmentVariable( "W3_COLL" ) != null ) foreach( string sQ in Environment.GetEnvironmentVariable( "W3_COLL" ).Split( ';' ) ) {
					// (vol:vb:i,j,k: how many collision triangles stand on the three vertices, each way round)
					string[] q = sQ.Split( ':' ); int[] t = q[2].Split( ',' ).Select( int.Parse ).ToArray(); XbMesh Me = w.Meshes[int.Parse( q[0] )]; var Bf = Decompile._CollByFace( Me, int.Parse( q[1] ) ); List<XbCollTri> h1, h2; Bf.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h1 ); Bf.TryGetValue( Decompile._RotKey( t[0], t[2], t[1] ), out h2 );
					Console.WriteLine( "  collision {0}: this way {1}, turned over {2}", sQ, h1 == null ? 0 : h1.Count, h2 == null ? 0 : h2.Count ); foreach( XbCollTri c9 in (h1 ?? new List<XbCollTri>()).Concat( h2 ?? new List<XbCollTri>() ) ) Console.WriteLine( "      ({0}) tree {1} node {2} packet {3} place {4}", string.Join( ",", c9.Idx ), c9.Tree, c9.Node, c9.Packet, c9.Order );
				}
				if( Environment.GetEnvironmentVariable( "W3_COLLALL" ) != null ) foreach( KindOrder.ListIn L in KindOrder.Lists( p, w ) ) {
					// (every list of the kind against the collision triangles on its vertices: count, what is drawn, and what our source has there)
					if( L.In.Count == 0 || Whence[L.FromM[0].M][L.From[0]][0] != nKind ) continue; var Bf = Decompile._CollByFace( L.Mesh, L.C.VB ); var Dr = L.Want.GroupBy( t => Decompile._RotKey( t[0], t[1], t[2] ) ).ToDictionary( g => g.Key, g => g.ToList() ); var Vs = new HashSet<int>( L.Want.SelectMany( t => t ) );
					foreach( var kv in Dr ) { List<XbCollTri> h; int nC = Bf.TryGetValue( kv.Key, out h ) ? h.Count : 0; if( nC != kv.Value.Count ) Console.WriteLine( "  vol {0} ({1}): drawn {2}, collision {3}", L.M.Vol, string.Join( ",", kv.Value[0] ), kv.Value.Count, nC ); }
					foreach( var kv in Bf ) { int[] t = kv.Value[0].Idx.Select( z => (int)z ).ToArray(); if( t.All( Vs.Contains ) && !Dr.ContainsKey( kv.Key ) ) Console.WriteLine( "  vol {0} ({1}): not drawn, collision {2}", L.M.Vol, string.Join( ",", t ), kv.Value.Count ); }
				}
				var Two = new List<KindOrder.ListIn>();
				foreach( KindOrder.ListIn L in KindOrder.Lists( p, w ) ) {
					if( L.In.Count != L.Want.Count && !_StripOnly( L ) || !Enumerable.Range( 0, L.In.Count ).All( k => Whence[L.FromM[k].M][L.From[k]][0] == nKind ) || KindOrder.Both.Contains( L.M.M ) ) { if( L.In.Count == L.Want.Count && KindOrder.Both.Contains( L.M.M ) && Enumerable.Range( 0, L.In.Count ).All( k => Whence[L.FromM[k].M][L.From[k]][0] == nKind ) ) Two.Add( L ); else if( Enumerable.Range( 0, L.In.Count ).Any( k => Whence[L.FromM[k].M][L.From[k]][0] == nKind ) ) Console.WriteLine( "  {0}: of two kinds, two-sided or not whole: not asked", KindOrder.KeyOf( L ) ); continue; }
					var o = new One { L = L, nList = L.C.ListTriCount, nLo = KindOrder.LoOf( L ) }; ushort[] anIB = L.Mesh.IBs[L.C.IB]; List<int[]> In = _Corners( L );
					o.T = L.C.Strips.Select( s => Enumerable.Range( s.Start, s.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList(); for( int k = 0; k < o.nList; k++ ) o.Face[_K( L.Want[k] )] = k;
					for( int k = 0; k < L.In.Count; k++ ) {
						int[] x = Whence[L.FromM[k].M][L.From[k]]; List<int[]> h; if( !o.Of.TryGetValue( x[1], out h ) ) { o.Of[x[1]] = h = new List<int[]>(); o.FromOf[x[1]] = new List<int>(); } o.FromOf[x[1]].Add( L.From[k] );
						if( x[3] == 1 ) { h.Add( In[k] ); Turn[x[1]] = Array.IndexOf( L.In[k], In[k][0] ); } else h.Add( L.In[k] );
					}
					o.Run = ListRun.Fresh( L.Want.ToArray(), o.nList, o.T ); Lists.Add( o );
				}
				// (the triangles retail does not draw: where the strip builder steps from a face onto an exact twin of it, it writes a corner twice, so of a doubled object's triangles one can be missing from what is drawn;
				// it stands in the source and in the strip search all the same.  Each piece of the kind no list has, on the corners of one a list has, goes into that list)
				{
					var UsedP = new HashSet<string>(); var AtP = new Dictionary<string, KeyValuePair<One, int[]>>(); Func<Vec3, string> Fp = z => z.X.ToString( "R" ) + "," + z.Y.ToString( "R" ) + "," + z.Z.ToString( "R" ); int nTwin = 0; var Id = new Dictionary<object, int>(); Func<object, int> IdOf = z => { int q; if( !Id.TryGetValue( z, out q ) ) Id[z] = q = Id.Count; return q; };
					var SgOf = new Dictionary<ApeMaterial, ApeSegment>(); foreach( ApeSegment sgT in p.Segments ) foreach( ApeMaterial m in sgT.Materials ) SgOf[m] = sgT;
					Func<ApeMaterial, int, int, Vec3> PosOf = ( m, t9, k ) => { ApeSegment sgT = SgOf[m]; return sgT.Verts[(int)sgT.Indices[(int)m.FirstIndex + 3 * t9 + k]].Pos; };
					foreach( KindOrder.ListIn L in KindOrder.Lists( p, w ) ) for( int k = 0; k < L.From.Count; k++ ) UsedP.Add( IdOf( L.FromM[k].M ) + ":" + L.From[k] );
					foreach( One o in Lists ) for( int k = 0; k < o.L.In.Count; k++ ) for( int r = 0; r < 3; r++ ) {
						// (which of the piece's corners each index is: L.In[k] stands as the piece does)
						ApeMaterial m = o.L.FromM[k].M; string u = IdOf( m ) + "|" + Fp( PosOf( m, o.L.From[k], r ) ) + "|" + Fp( PosOf( m, o.L.From[k], (r + 1) % 3 ) ) + "|" + Fp( PosOf( m, o.L.From[k], (r + 2) % 3 ) ); AtP[u] = new KeyValuePair<One, int[]>( o, new[] { o.L.In[k][r], o.L.In[k][(r + 1) % 3], o.L.In[k][(r + 2) % 3] } );
					}
					var MoreOf = new Dictionary<One, List<int[]>>(); Func<One, ApeVert, int> VertOf = ( o, z ) => { foreach( int i9 in o.L.Want.SelectMany( q => q ).Distinct() ) { var x = o.L.Mesh.GetVertex( o.L.C.VB, i9 ); if( x.Pos.X == z.Pos.X && x.Pos.Y == z.Pos.Y && x.Pos.Z == z.Pos.Z && Math.Abs( x.U[0] - z.U[0] ) + Math.Abs( x.V[0] - z.V[0] ) < 0.0005 && Math.Abs( x.Norm.X - z.Norm.X ) + Math.Abs( x.Norm.Y - z.Norm.Y ) + Math.Abs( x.Norm.Z - z.Norm.Z ) < 0.02 ) return i9; } return -1; };
					foreach( KindOrder.Mat a9 in KindOrder.Materials( p, w ).Where( z => z.Compiled >= 0 ) ) { ApeMaterial m = a9.M; List<int[]> W9; if( !Whence.TryGetValue( m, out W9 ) ) continue; for( int t9 = 0; t9 < W9.Count; t9++ ) {
						if( W9[t9][0] != nKind || UsedP.Contains( IdOf( m ) + ":" + t9 ) ) continue; string u = IdOf( m ) + "|" + Fp( PosOf( m, t9, 0 ) ) + "|" + Fp( PosOf( m, t9, 1 ) ) + "|" + Fp( PosOf( m, t9, 2 ) ); KeyValuePair<One, int[]> h9;
						if( !AtP.TryGetValue( u, out h9 ) ) {
							// (drawn nowhere: on three vertices of one of the volume's lists)
							foreach( One o in Lists.Where( z => z.L.M.Vol == a9.Vol && z.L.M.Compiled == a9.Compiled ) ) { int[] v9 = Enumerable.Range( 0, 3 ).Select( k => VertOf( o, SgOf[m].Verts[(int)SgOf[m].Indices[(int)m.FirstIndex + 3 * t9 + k]] ) ).ToArray(); if( v9.All( z => z >= 0 ) ) { h9 = new KeyValuePair<One, int[]>( o, v9 ); break; } }
							if( h9.Key == null ) { if( asArgs.Contains( "-twinsay" ) ) Console.WriteLine( "  item {0}: a piece no list has, on no list's corners", W9[t9][1] ); continue; }
						}
						One o9 = h9.Key; List<int[]> h; if( !o9.Of.TryGetValue( W9[t9][1], out h ) ) { o9.Of[W9[t9][1]] = h = new List<int[]>(); o9.FromOf[W9[t9][1]] = new List<int>(); } h.Add( h9.Value ); List<int[]> M9; if( !MoreOf.TryGetValue( o9, out M9 ) ) MoreOf[o9] = M9 = new List<int[]>(); M9.Add( h9.Value ); nTwin++; if( asArgs.Contains( "-twinsay" ) ) Console.WriteLine( "  item {0}: not drawn, in {1} on ({2})", W9[t9][1], o9.Name, string.Join( ",", h9.Value ) );
					} }
					foreach( One o in Lists.Where( z => MoreOf.ContainsKey( z ) || z.L.In.Count != z.L.Want.Count ) ) {
						// (what goes in: the list's faces, then all the others the source has there)
						var F9 = o.L.Want.Take( o.nList ).ToList(); var Lf = F9.GroupBy( _K ).ToDictionary( g => g.Key, g => g.Count() ); foreach( int[] t in o.Of.Values.SelectMany( z => z ) ) { int n; if( Lf.TryGetValue( _K( t ), out n ) && n > 0 ) { Lf[_K( t )] = n - 1; continue; } F9.Add( t ); }
						o.Run = ListRun.Fresh( F9.ToArray(), o.nList, o.T );
					}
					// (-cornersay: faces that do not begin at the corner a collision triangle of theirs begins at)
					if( asArgs.Contains( "-cornersay" ) ) foreach( One o in Lists ) { var Bf = Decompile._CollByFace( o.L.Mesh, o.L.C.VB ); foreach( var kv in o.Of ) foreach( int[] t in kv.Value ) { List<XbCollTri> h; if( !Bf.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h ) || h.Count == 0 ) continue; if( !h.Any( c => c.Idx[0] == t[0] ) ) Console.WriteLine( "  item {0} in {1}: ({2}) begins at {3}, the collision triangle at {4} (turn {5})", kv.Key, o.Name, string.Join( ",", t ), t[0], string.Join( "/", h.Select( c => (int)c.Idx[0] ) ), Array.IndexOf( t, (int)h[0].Idx[0] ) ); } }
					// (-fragsay: items that hold only some of the pieces another item is cut into: a parent never joined, where its twin is whole)
					if( asArgs.Contains( "-fragsay" ) ) {
						var KeyOf = new Dictionary<int, List<string>>(); foreach( One o in Lists.Where( z => z.Ch == null ) ) foreach( var kv in o.Of ) { List<string> h; if( !KeyOf.TryGetValue( kv.Key, out h ) ) KeyOf[kv.Key] = h = new List<string>(); h.AddRange( kv.Value.Select( t => o.Name.Substring( 0, o.Name.LastIndexOf( '.' ) ) + ":" + Decompile._RotKey( t[0], t[1], t[2] ) ) ); }
						var By = new Dictionary<string, List<int>>(); foreach( var kv in KeyOf ) foreach( string k in kv.Value ) { List<int> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new List<int>(); h.Add( kv.Key ); }
						foreach( var kv in KeyOf.Where( z => z.Value.Count > 1 ) ) { var Fr = kv.Value.SelectMany( k => By[k] ).Where( x => x != kv.Key ).Distinct().Where( x => KeyOf[x].Count < kv.Value.Count && KeyOf[x].All( kv.Value.Contains ) ).ToList(); if( Fr.Count > 0 ) Console.WriteLine( "  whole item {0} ({1} pieces): fragments {2}", kv.Key, kv.Value.Count, string.Join( " ", Fr.Select( x => x + "(" + KeyOf[x].Count + ")" ) ) ); if( Fr.Count > 0 && Fr.Sum( x => KeyOf[x].Count ) != kv.Value.Count ) foreach( string k in kv.Value ) { int nC = 0, nD = 0; foreach( One o in Lists.Where( z => z.Ch == null && k.StartsWith( z.Name.Substring( 0, z.Name.LastIndexOf( '.' ) ) + ":" ) ) ) { string kr = k.Substring( k.IndexOf( ':' ) + 1 ); var Bf = Decompile._CollByFace( o.L.Mesh, o.L.C.VB ); List<XbCollTri> h; if( Bf.TryGetValue( kr, out h ) ) nC = Math.Max( nC, h.Count ); nD += o.L.Want.Count( t => Decompile._RotKey( t[0], t[1], t[2] ) == kr ); } Console.WriteLine( "      piece {0}: ours {1}, drawn {2}, collision {3}; items {4}", k, By[k].Count, nD, nC, string.Join( " ", By[k].Select( x => x + "(" + KeyOf[x].Count + ")" ) ) ); } }
					}
					if( nTwin > 0 ) Console.WriteLine( "  {0} twins retail does not draw put into {1} lists", nTwin, MoreOf.Count );
				}
				// (a two-sided material is never stripped: each list is its fronts and then its backs, each in the source's order)
				var TwoLinks = new List<int[]>(); var TwoItems = new HashSet<int>();
				if( asArgs.Contains( "-charts" ) ) foreach( KindOrder.ListIn L in Two ) {
					var At2 = new Dictionary<ulong, Queue<int>>(); for( int k = 0; k < L.In.Count; k++ ) { Queue<int> q; if( !At2.TryGetValue( _K( L.In[k] ), out q ) ) At2[_K( L.In[k] )] = q = new Queue<int>(); q.Enqueue( k ); }
					int[] anLast = { -1, -1 }; int nBad = 0;
					foreach( int[] t in L.Want ) { Queue<int> q; if( !At2.TryGetValue( _K( t ), out q ) || q.Count == 0 ) { nBad++; continue; } int k = q.Dequeue(); int[] h = Whence[L.FromM[k].M][L.From[k]]; int b = L.Back[k] || h[2] == 1 ? 1 : 0; TwoItems.Add( h[1] ); if( anLast[b] >= 0 && anLast[b] != h[1] ) TwoLinks.Add( new[] { anLast[b], h[1] } ); anLast[b] = h[1]; }
					Console.WriteLine( "  {0}: two-sided, {1} triangles, {2} not found", KindOrder.KeyOf( L ), L.Want.Count, nBad );
				}
				if( Environment.GetEnvironmentVariable( "W3_SWAP" ) != null ) foreach( string z in Environment.GetEnvironmentVariable( "W3_SWAP" ).Split( ',' ) ) foreach( One o in Lists ) { List<int[]> h; if( o.Of.TryGetValue( int.Parse( z ), out h ) ) h.Reverse(); }		// (lab: a cut triangle's pieces the other way round)
				// (-charts: the lightmap charts the kind begins, by volume, asked beside the lists)
				List<One> Real = Lists; if( asArgs.Contains( "-charts" ) ) { Lists = Real.ToList(); foreach( var v in JointOrder.ChartsOf( p, Path.Combine( asArgs[2], sWorld + ".aid" ), M, w, Whence, nKind, f.Segments.SelectMany( q => q.Materials ).ToList() ) ) { Console.WriteLine( "  vol {0}: {1} charts of this kind, {2} not to be laid, {3} links", v.Vol, v.Charts, v.Stuck, v.Links.Count ); if( v.Stuck == 0 ) Lists.Add( new One { Ch = v, Of = v.Of.ToDictionary( q => q.Key, q => new List<int[]>() ) } ); } }
				int[] Slots = Lists.SelectMany( o => o.Of.Keys ).Concat( TwoItems ).Distinct().OrderBy( x => x ).ToArray(); List<int> Free = Slots.Where( IsFree ).ToList(); var In0 = Slots.ToDictionary( x => x, x => Lists.Where( o => o.Of.ContainsKey( x ) ).ToList() );
				Func<One, List<int>, int> Ask = ( o, O ) => o.Ch != null ? o.Ch.Cost( O ) : _Cost( o, O.Where( o.Of.ContainsKey ).SelectMany( x => o.Of[x] ).ToList() );
				var Cur = Slots.ToList(); foreach( One o in Lists ) o.Cost = Ask( o, Cur ); int nCur = Lists.Sum( o => o.Cost );
				Console.WriteLine( "{0} kind {1}: {2} lists, {3} items in them, {4} not the designers'; cost {5}: {6}", sWorld, nKind, Lists.Count, Slots.Length, Free.Count, nCur, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) );
				if( Opt( "-show" ) != null ) using( var T = new StreamWriter( Opt( "-show" ) ) ) foreach( One o in Real ) {
					// (each list: its items in the order now, then the compiled strips and leftover list and those this order gives, by item)
					var ItemOf = new Dictionary<ulong, int>(); foreach( var kv in o.Of ) foreach( int[] t in kv.Value ) ItemOf[_K( t )] = kv.Key;
					Func<int[], IEnumerable<int>> Strip = a => Enumerable.Range( 0, a.Length - 2 ).Select( k => k % 2 == 0 ? new[] { a[k], a[k + 1], a[k + 2] } : new[] { a[k + 1], a[k], a[k + 2] } ).Select( t => { int x; return ItemOf.TryGetValue( _K( t ), out x ) ? x : -1; } );
					List<int[]> P = Cur.Where( o.Of.ContainsKey ).SelectMany( x => o.Of[x] ).ToList();
					T.WriteLine( "L\t{0}\t{1}\t{2}", KindOrder.KeyOf( o.L ), o.L.Want.Count, o.Cost ); 
					if( Environment.GetEnvironmentVariable( "W3_IDX" ) != null ) { T.WriteLine( "ix\tlo " + o.nLo + " vb " + o.L.C.VB + " tops " + string.Join( " ", o.L.Mesh.Materials.SelectMany( m => m.Clusters ).Where( c => c.VB == o.L.C.VB ).Select( c => o.L.Mesh.Triangles( c ).Min( t => t.Min() ) + "-" + o.L.Mesh.Triangles( c ).Max( t => t.Max() ) + (c == o.L.C ? "*" : "") ) ) ); T.WriteLine( "ix\t" + string.Join( " ", P.Select( t => ItemOf[_K( t )] + ":" + string.Join( ",", t ) ) ) );
						T.WriteLine( "wx\t" + string.Join( " ", o.L.Want.Select( t => ItemOf[_K( t )] + ":" + string.Join( ",", t ) ) ) );
						T.WriteLine( "pk\t" + string.Join( " | ", KindOrder.PacketsOf( o.L, P ).Select( q => string.Join( " ", q.Select( z => ItemOf[_K( P[z] )] ) ) ) ) ); }
					T.WriteLine( "in\t" + string.Join( " ", P.Select( t => ItemOf[_K( t )] ) ) );
					foreach( int[] a in o.T ) T.WriteLine( "rs\t" + string.Join( " ", Strip( a ) ) ); T.WriteLine( "rl\t" + string.Join( " ", o.L.Want.Take( o.nList ).Select( t => ItemOf[_K( t )] ) ) );
					if( P.Count >= 12 && o.Run.Do( P, false ) ) { foreach( int[] a in o.Run.Sim.OutStrips ) T.WriteLine( "os\t" + string.Join( " ", Strip( a ) ) ); T.WriteLine( "ol\t" + string.Join( " ", o.Run.Sim.OutList.Select( i => ItemOf[_K( P[i] )] ) ) ); }
				}
				int nWalk = int.Parse( Opt( "-sums" ) ?? "0" ); if( Free.Count == 0 || (nCur == 0 && nWalk == 0 && !Turn.Values.Any( r => r > 0 ) && !asArgs.Contains( "-diag" ) && Opt( "-mend" ) == null && Opt( "-closure" ) == null && TwoLinks.Count == 0 && Opt( "-exact" ) == null) ) return 0;
				// (-put <file>: "#! listorder" lines, lists solved each alone, for those wrong here: their items take the places they have now in the line's order)
				if( Opt( "-put" ) != null ) {
					foreach( string sLine in File.ReadAllLines( Opt( "-put" ) ) ) {
						string[] a = sLine.Split( ' ' ); One o = a.Length < 4 || a[1] != "listorder" ? null : Real.FirstOrDefault( x => KindOrder.KeyOf( x.L ) == a[2] ); if( o == null || o.Cost == 0 ) continue;
						var ItemOf = new Dictionary<ulong, Queue<int>>(); foreach( int i in Cur.Where( o.Of.ContainsKey ) ) foreach( int[] t in o.Of[i] ) { Queue<int> h; if( !ItemOf.TryGetValue( _K( t ), out h ) ) ItemOf[_K( t )] = h = new Queue<int>(); h.Enqueue( i ); }
						var Seq = new List<int>(); bool bOk = true;
						foreach( string q in a.Skip( 3 ) ) { string[] r = q.Split( '.' )[0].Split( '-' ); int n0 = int.Parse( r[0] ), n1 = int.Parse( r[r.Length - 1] ); for( int n = n0; ; n += n1 < n0 ? -1 : 1 ) { Queue<int> h; if( n >= o.L.Want.Count || !ItemOf.TryGetValue( _K( o.L.Want[n] ), out h ) || h.Count == 0 ) bOk = false; else { int i = h.Dequeue(); if( !Seq.Contains( i ) ) Seq.Add( i ); } if( n == n1 ) break; } }
						if( !bOk || Seq.Count != o.Of.Count ) { Console.WriteLine( "  {0}: the line does not fit the list", a[2] ); continue; }
						int[] anAt = Enumerable.Range( 0, Cur.Count ).Where( x => o.Of.ContainsKey( Cur[x] ) ).ToArray(); for( int x = 0; x < anAt.Length; x++ ) Cur[anAt[x]] = Seq[x];
					}
					foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = Lists.Sum( o => o.Cost ); Console.WriteLine( "  with the solved lists: cost {0}: {1}", nCur, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) );
				}
				// (-links: what the lists say for certain of one item before another: a face that alone can bring a vertex in stands before every face with a
				// later one, and a collision packet has its faces in their order.  The order now, moved no more than those ask)
				Dictionary<int, HashSet<int>> After = null, Before = null; int nWas = nCur;
				var Twins = new List<List<int[]>>();
				if( asArgs.Contains( "-links" ) ) {
					var LinkWhy = new Dictionary<long, string>();
					After = Slots.ToDictionary( x => x, x => new HashSet<int>() ); int nHard = 0; var Why = new Dictionary<Tuple<int, int>, string>(); Action<int, int, string> Link = ( a, b, sWhy ) => { LinkWhy[((long)a << 32) | (uint)b] = sWhy; if( a != b && After[a].Add( b ) ) { nHard++; Why[Tuple.Create( a, b )] = sWhy; } };
					var AtCur = new Dictionary<int, int>(); for( int k = 0; k < Cur.Count; k++ ) AtCur[Cur[k]] = k;
					foreach( int[] z in TwoLinks ) Link( z[0], z[1], "two" );
					if( !asArgs.Contains( "-exsum" ) ) foreach( One o in Lists.Where( z => z.Ch != null ) ) foreach( int[] z in o.Ch.Links ) Link( z[0], z[1], o.Name );
					foreach( One o in Real ) {
						var Faces = o.Of.SelectMany( x => x.Value.Select( t => new { Item = x.Key, T = t } ) ).ToList();
						foreach( int u in Faces.SelectMany( x => x.T ).Where( i => i >= o.nLo ).Distinct().ToList() ) {
							// (the faces that can bring u in: every vertex they have over u is the next after it, in their own order)
							var Can = Faces.Where( x => x.T.Contains( u ) ).Where( x => { int nNext = u; for( int k = Array.IndexOf( x.T, u ) + 1; k < 3; k++ ) if( x.T[k] > u ) { if( x.T[k] != nNext + 1 ) return false; nNext++; } for( int k = 0; k < Array.IndexOf( x.T, u ); k++ ) if( x.T[k] > u ) return false; return true; } ).Select( x => x.Item ).Distinct().ToList();
							if( Can.Count != 1 ) continue;
							foreach( var g in Faces ) if( g.Item != Can[0] && (g.T.Max() > u || g.T.Contains( u )) ) Link( Can[0], g.Item, "vertex " + u + " " + o.Name );
						}
						// (a list under 12 is the order itself)
						if( o.L.Want.Count < 12 ) for( int k = 1; k < o.L.Want.Count; k++ ) Link( Faces.First( x => _K( x.T ) == _K( o.L.Want[k - 1] ) ).Item, Faces.First( x => _K( x.T ) == _K( o.L.Want[k] ) ).Item, "short " + o.Name );
						// (a doubled object's faces: which of two stands first is told by the order as it is, for every list alike: told list by list the links go round in rings)
						var FacesC = Faces.Select( ( x, i9 ) => new { x.Item, x.T, i9 } ).OrderBy( x => AtCur[x.Item] ).ThenBy( x => x.i9 ).ToList();
						foreach( var P in KindOrder.PacketsOf( o.L, FacesC.Select( x => x.T ).ToList() ) ) for( int k = 1; k < P.Count; k++ ) Link( FacesC[P[k - 1]].Item, FacesC[P[k]].Item, "packet " + o.Name );
					}
					if( Environment.GetEnvironmentVariable( "W3_VERT" ) != null ) foreach( One o in Real ) {
						// (list:vertex: every collision triangle on it in the packets' order, with our items on it)
						string[] q = Environment.GetEnvironmentVariable( "W3_VERT" ).Split( ':' ); if( o.Name != q[0] ) continue; var Bf = Decompile._CollByFace( o.L.Mesh, o.L.C.VB ); var Kt = q[1][0] == 'i' ? new HashSet<string>( q[1].Substring( 1 ).Split( ',' ).Select( int.Parse ).Where( o.Of.ContainsKey ).SelectMany( z => o.Of[z] ).Select( t => Decompile._RotKey( t[0], t[1], t[2] ) ) ) : null; int u = Kt == null ? int.Parse( q[1] ) : -1; var Pk = Bf.Where( z => Kt == null || Kt.Contains( z.Key ) ).SelectMany( z => z.Value ).Where( z => u < 0 || z.Idx.Contains( (ushort)u ) ).Select( z => ((long)z.Tree << 40) | ((long)z.Node << 16) | (uint)z.Packet ).Distinct().ToList();
						foreach( var c in Bf.Values.SelectMany( z => z ).Where( z => Pk.Contains( ((long)z.Tree << 40) | ((long)z.Node << 16) | (uint)z.Packet ) ).OrderBy( z => z.Node ).ThenBy( z => z.Order ) ) { string k = Decompile._RotKey( c.Idx[0], c.Idx[1], c.Idx[2] ), k2 = Decompile._RotKey( c.Idx[0], c.Idx[2], c.Idx[1] ); Console.WriteLine( "  node {0} place {1}: ({2}) items {3}", c.Node, c.Order, string.Join( ",", c.Idx ), string.Join( " ", o.Of.Where( z => z.Value.Any( t => { string kt = Decompile._RotKey( t[0], t[1], t[2] ); return kt == k || kt == k2; } ) ).Select( z => z.Key ) ) ); }
					}
					// (-lord <file>: a list's items in an order found otherwise: what it costs, and the links it goes against)
					if( Opt( "-lord" ) != null ) {
						int[] L0 = File.ReadAllText( Opt( "-lord" ) ).Split( new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ).Distinct().ToArray(); var Put = Cur.ToList(); int[] P0 = L0.Select( x => Cur.IndexOf( x ) ).OrderBy( x => x ).ToArray(); for( int k = 0; k < P0.Length; k++ ) Put[P0[k]] = L0[k];
						Console.WriteLine( "  as told: {0}", string.Join( " ", Lists.Select( o => new { o.Name, C = Ask( o, Put ) } ).Where( o => o.C > 0 ).Select( o => o.Name + ":" + o.C ) ) ); int nAgain = 0;
						for( int i = 0; i < L0.Length; i++ ) for( int j = i + 1; j < L0.Length; j++ ) if( After[L0[j]].Contains( L0[i] ) && nAgain++ < 25 ) Console.WriteLine( "    against {0} before {1} ({2})", L0[j], L0[i], Why[Tuple.Create( L0[j], L0[i] )] ); Console.WriteLine( "  {0} links against it", nAgain ); if( Environment.GetEnvironmentVariable( "W3_START" ) == null ) return 0; Cur = Put; foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nWas = nCur = Lists.Sum( o => o.Cost );
					}
					// (-twins <file>: copies of one object, a row a triangle, the item it is in each copy, an empty line after a group: what one copy's lists say of two of its triangles holds in every copy)
					if( Opt( "-twins" ) != null ) {
						var Rows = new List<int[]>(); int nAdd = 0, nNot = 0;
						foreach( string sRow in File.ReadAllLines( Opt( "-twins" ) ).Concat( new[] { "" } ) ) {
							if( sRow.Trim().Length > 0 ) { Rows.Add( sRow.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ).ToArray() ); continue; }
							for( int a = 0; a < Rows.Count; a++ ) for( int b = 0; b < Rows.Count; b++ ) if( a != b ) {
								bool bA = Enumerable.Range( 0, Rows[a].Length ).Any( c => After.ContainsKey( Rows[a][c] ) && After[Rows[a][c]].Contains( Rows[b][c] ) ), bB = Enumerable.Range( 0, Rows[a].Length ).Any( c => After.ContainsKey( Rows[b][c] ) && After[Rows[b][c]].Contains( Rows[a][c] ) );
								if( bA && bB ) { if( a < b ) nNot++; continue; }
								if( bA ) for( int c = 0; c < Rows[a].Length; c++ ) if( After.ContainsKey( Rows[a][c] ) && After.ContainsKey( Rows[b][c] ) && !After[Rows[a][c]].Contains( Rows[b][c] ) ) { Link( Rows[a][c], Rows[b][c], "twin" ); nAdd++; }
							}
							// (-alike <copy>: every copy put in the order that one has; the search then moves them together)
							if( Opt( "-alike" ) != null && Rows.Count > 0 ) {
								int nRef = int.Parse( Opt( "-alike" ) ) % Rows[0].Length; var AtT = new Dictionary<int, int>(); for( int k = 0; k < Cur.Count; k++ ) AtT[Cur[k]] = k;
								if( Rows.All( r => r.All( AtT.ContainsKey ) ) ) {
									Rows = Rows.OrderBy( r => AtT[r[nRef]] ).ToList(); Twins.Add( new List<int[]>( Rows ) );
									for( int c = 0; c < Rows[0].Length; c++ ) { int[] anPl = Rows.Select( r => AtT[r[c]] ).OrderBy( z => z ).ToArray(); for( int k = 0; k < anPl.Length; k++ ) Cur[anPl[k]] = Rows[k][c]; }
								}
							}
							Rows.Clear();
						}
						Console.WriteLine( "  twins: {0} links carried over to other copies, {1} pairs the copies tell two ways", nAdd, nNot );
					}
					// (-chain <file>: a row an object, its items in the designers' order; what the lists say of any two of them against it is counted; -chainuse: rows with nothing against them become links)
					if( Opt( "-chain" ) != null ) {
						int nRow9 = 0, nIn9 = 0; foreach( string sRow in File.ReadAllLines( Opt( "-chain" ) ) ) {
							int[] q = sRow.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ).Where( After.ContainsKey ).ToArray(); int nWith = 0, nAnti = 0; var Anti = new List<string>(); for( int i = 0; i < q.Length; i++ ) for( int j = i + 1; j < q.Length; j++ ) { if( After[q[i]].Contains( q[j] ) ) nWith++; if( After[q[j]].Contains( q[i] ) ) { nAnti++; if( Anti.Count < 6 ) Anti.Add( q[i] + ">" + q[j] ); } }
							if( q.Length > 5 ) Console.WriteLine( "  chain {0}: {1} items, the lists say {2} pairs so, {3} against {4}", nRow9, q.Length, nWith, nAnti, string.Join( " ", Anti ) ); nRow9++;
							// (the items most pairs are against taken out until none is; what was taken out tried again as a chain of its own)
							if( asArgs.Contains( "-chainuse" ) ) { var Rest9 = q.ToList(); while( Rest9.Count > 1 ) {
								var Now9 = Rest9; var Out9 = new List<int>(); for( ;; ) { int[] an = new int[Now9.Count]; for( int x = 0; x < Now9.Count; x++ ) for( int y = x + 1; y < Now9.Count; y++ ) if( After[Now9[y]].Contains( Now9[x] ) ) { an[x]++; an[y]++; } int m = Array.IndexOf( an, an.Max() ); if( an[m] == 0 ) break; Out9.Add( Now9[m] ); Now9 = Now9.Where( ( z, x ) => x != m ).ToList(); }
								if( Now9.Count < 2 ) break; for( int x = 1; x < Now9.Count; x++ ) if( !After[Now9[x - 1]].Contains( Now9[x] ) ) { Link( Now9[x - 1], Now9[x], "chain" ); nIn9++; }
								if( q.Length > 5 ) Console.WriteLine( "    a chain of {0}, {1} left", Now9.Count, Out9.Count ); Rest9 = q.Where( Out9.Contains ).ToList();
							} }
						}
						Console.WriteLine( "  chains: {0} links", nIn9 );
					}
					// (-last <file of items>: these stand after all the others: a source material of their own that pasm joins to the kind)
					if( Opt( "-last" ) != null ) { var S = new HashSet<int>( File.ReadAllText( Opt( "-last" ) ).Split( new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ) ); foreach( int a in Slots ) if( !S.Contains( a ) ) foreach( int b in Slots ) if( S.Contains( b ) ) Link( a, b, "last" ); }
					var In = Slots.ToDictionary( x => x, x => 0 ); foreach( var kv in After ) foreach( int b in kv.Value ) In[b]++;
					var Left = Cur.ToList(); var O = new List<int>(); int nBroken = 0, nAnyway = 0; var Vols = Lists.Where( z => z.Ch != null ).Select( z => z.Ch ).ToList(); foreach( var v in Vols ) v.Start();
					// (and no list's vertices first used out of their numbers' order)
					var Next = Real.ToDictionary( o => o, o => o.nLo ); Func<int, bool, bool> NewOk = ( y, bDo ) => { bool bOk = true; foreach( One o in In0[y] ) { if( o.Ch != null ) continue; int n = Next[o]; foreach( int[] t in o.Of[y] ) foreach( int i in t ) { if( i == n ) n++; else if( i > n ) { bOk = false; if( bDo ) n = i + 1; } } if( bDo ) Next[o] = n; } return bOk; };
					// (-tight <seed>: of what may come next the one that hangs on the latest laid, so that an object's triangles stand together: the strip search looks at ten places a round, and what stands between two of them it does not see)
					bool bTight = Opt( "-tight" ) != null; var RndT = new Random( bTight ? int.Parse( Opt( "-tight" ) ) : 0 ); double fJit = Opt( "-jit" ) != null ? double.Parse( Opt( "-jit" ), System.Globalization.CultureInfo.InvariantCulture ) : 0; var SeenAt = new Dictionary<long, int>(); int nStep = 0; var LNo = Real.Select( ( o, i ) => new { o, i } ).ToDictionary( z => z.o, z => (long)z.i << 32 );
					Func<int, double> Hang = y => { double fB = -1e9; foreach( One o in In0[y] ) { if( o.Ch != null ) continue; int nIn = 0, nAll = 0, nLt = -1; foreach( int[] t in o.Of[y] ) foreach( int i in t ) { nAll++; int st; if( SeenAt.TryGetValue( LNo[o] + i, out st ) ) { nIn++; nLt = Math.Max( nLt, st ); } } double fH = nLt < 0 ? -1e6 : nLt * 3 + (nIn == nAll ? 4 : 0); fB = Math.Max( fB, fH ); } return fB + (fJit > 0 ? RndT.NextDouble() * fJit : 0); };
					if( bTight ) while( Left.Count > 0 ) {
						int xB = -1; double fT = double.MinValue; for( int pass = 0; pass < 3 && xB < 0; pass++ ) for( int k = 0; k < Left.Count; k++ ) { int y = Left[k]; if( In[y] != 0 || pass < 2 && !NewOk( y, false ) || pass < 1 && !Vols.All( v => v.May( y ) ) ) continue; double fG = Hang( y ); if( fG > fT ) { fT = fG; xB = k; } }
						if( xB < 0 ) { nBroken++; xB = Enumerable.Range( 0, Left.Count ).OrderBy( y => In[Left[y]] ).ThenBy( y => y ).First(); }
						int a9 = Left[xB]; Left.RemoveAt( xB ); O.Add( a9 ); foreach( var v in Vols ) v.Do( a9 ); NewOk( a9, true ); foreach( int b in After[a9] ) if( Left.Contains( b ) ) In[b]--; nStep++; foreach( One o in In0[a9] ) if( o.Ch == null ) foreach( int[] t9 in o.Of[a9] ) foreach( int i in t9 ) SeenAt[LNo[o] + i] = nStep;
					}
					while( Left.Count > 0 ) { int x = Left.FindIndex( y => In[y] == 0 && Vols.All( v => v.May( y ) ) && NewOk( y, false ) ); if( x < 0 ) { x = Left.FindIndex( y => In[y] == 0 ); nAnyway++; } if( x < 0 ) { nBroken++; x = Enumerable.Range( 0, Left.Count ).OrderBy( y => In[Left[y]] ).ThenBy( y => y ).First(); } int a = Left[x]; Left.RemoveAt( x ); O.Add( a ); foreach( var v in Vols ) v.Do( a ); NewOk( a, true ); foreach( int b in After[a] ) if( Left.Contains( b ) ) In[b]--; }
					// (links that go round in a ring: the shortest one said)
					if( nBroken > 0 ) {
						List<int> Ring = null; foreach( int x0 in Slots ) { var From9 = new Dictionary<int, int>(); var Q9 = new Queue<int>(); Q9.Enqueue( x0 ); bool bGot = false; while( Q9.Count > 0 && !bGot ) { int x = Q9.Dequeue(); foreach( int y in After[x] ) { if( y == x0 ) { var R9 = new List<int> { x }; for( int z = x; z != x0; ) { z = From9[z]; R9.Add( z ); } R9.Reverse(); if( Ring == null || R9.Count < Ring.Count ) Ring = R9; bGot = true; break; } if( !From9.ContainsKey( y ) && y != x0 ) { From9[y] = x; Q9.Enqueue( y ); } } } if( Ring != null && Ring.Count == 2 ) break; }
						if( Ring != null ) Console.WriteLine( "  a ring of links: {0}", string.Join( " > ", Ring.Concat( new[] { Ring[0] } ).Select( ( z, i ) => { string sW; return z + (i < Ring.Count && LinkWhy.TryGetValue( ((long)z << 32) | (uint)Ring[(i + 1) % Ring.Count], out sW ) ? "[" + sW + "]" : ""); } ) ) );
					}
					nWas = nCur; foreach( One o in Lists ) o.Cost = Ask( o, O ); int nThen = Lists.Sum( o => o.Cost );
					Console.WriteLine( "  {0} items laid where their chart or their vertices do not fit", nAnyway ); Console.WriteLine( "  {0} links, {1} against each other; the order they ask for: cost {2} (was {3}): {4}", nHard, nBroken, nThen, nWas, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) );
					bool bHeld = true; { var PosOf = new Dictionary<int, int>(); for( int k = 0; k < Cur.Count; k++ ) PosOf[Cur[k]] = k; foreach( var kv in After ) foreach( int b in kv.Value ) if( PosOf[kv.Key] > PosOf[b] ) { bHeld = false; break; } }
					if( nWas > 0 && (nThen > nWas || asArgs.Contains( "-keyhold" ) || Environment.GetEnvironmentVariable( "W3_START" ) != null) && (bHeld || Environment.GetEnvironmentVariable( "W3_START" ) == "2") && !bTight ) { foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nThen = nWas; Console.WriteLine( "  (the order it had holds them all, and is the better)" ); } else if( nWas > 0 || TwoLinks.Count > 0 || bTight ) { Cur = O; nCur = nThen; } else foreach( One o in Lists ) o.Cost = 0;		// (an order that is right already is left as it is)
					Before = Slots.ToDictionary( x => x, x => new HashSet<int>() ); foreach( var kv in After ) foreach( int b in kv.Value ) Before[b].Add( kv.Key );
				}
				// (-hot: only items of the lists wrong now are moved)
				if( asArgs.Contains( "-hot" ) ) { Free = Free.Where( i => In0[i].Any( o => o.Cost > 0 ) ).ToList(); if( Free.Count == 0 ) Free = Slots.ToList(); }
				// (-closure <file of items>: what must stand after them, and before them, for certain: the least run at the kind's end or start that holds them all)
				if( Opt( "-closure" ) != null && After != null ) {
					int[] C0 = File.ReadAllText( Opt( "-closure" ) ).Split( new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ).Where( After.ContainsKey ).ToArray();
					foreach( bool bEnd in new[] { true, false } ) { var S = new HashSet<int>( C0 ); var Todo = new Stack<int>( C0 ); while( Todo.Count > 0 ) foreach( int q in (bEnd ? After : Before)[Todo.Pop()] ) if( S.Add( q ) ) Todo.Push( q ); Console.WriteLine( "  closure {0}: {1} of {2}: {3}", bEnd ? "end" : "start", S.Count, Slots.Length, string.Join( " ", S.OrderBy( x => x ) ) ); }
				}
				// (where a run may stand among the others, by the links)
				Action<List<int>, int[], int[]> Bounds = ( Rest, Run, an ) => { an[0] = 0; an[1] = Rest.Count; if( After == null ) return; var A = new HashSet<int>( Run.SelectMany( x => Before[x] ) ); var B = new HashSet<int>( Run.SelectMany( x => After[x] ) ); for( int k = 0; k < Rest.Count; k++ ) { if( A.Contains( Rest[k] ) ) an[0] = k + 1; if( an[1] == Rest.Count && B.Contains( Rest[k] ) ) an[1] = k; } };
				Func<int[], bool> Turns = Run => { if( After == null ) return true; for( int a = 0; a < Run.Length; a++ ) for( int b = a + 1; b < Run.Length; b++ ) if( After[Run[a]].Contains( Run[b] ) ) return false; return true; };
				// (-only <list>: that one alone asked, with the links of them all)
				if( Opt( "-only" ) != null ) { Lists = Lists.Where( o => o.Name == Opt( "-only" ) ).ToList(); foreach( int x in Slots ) In0[x] = In0[x].Where( o => Lists.Contains( o ) ).ToList(); foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = Lists.Sum( o => o.Cost ); }
				Func<int[], One, string> PlaceOf = ( t, o ) => string.Join( "|", t.Select( i => { Vec3 v = o.L.Mesh.GetVertex( o.L.C.VB, i ).Pos; return Math.Round( v.X * 1000 ) + "," + Math.Round( v.Y * 1000 ) + "," + Math.Round( v.Z * 1000 ); } ).OrderBy( z => z, StringComparer.Ordinal ) );
				var AltAt = Alts.Keys.ToDictionary( z => z, z => 0 ); var AltBest = new Dictionary<int, int>( AltAt ); var AltFaces = new Dictionary<Tuple<int, int, One>, List<int[]>>(); foreach( var kv in Alts ) foreach( One o in Real ) if( o.Of.ContainsKey( kv.Key ) ) for( int k = 0; k < kv.Value.Count; k++ ) { var Sq = kv.Value[k].Item2; var Key9 = Sq.Select( z => z.Split( '#' )[0] ).ToList(); AltFaces[Tuple.Create( kv.Key, k, o )] = o.Of[kv.Key].OrderBy( t => Key9.IndexOf( PlaceOf( t, o ) ) ).Select( t => { if( k == 0 ) return t; string sAt = Sq[Key9.IndexOf( PlaceOf( t, o ) )].Split( '#' )[1]; for( int r = 0; r < 3; r++ ) { Vec3 v = o.L.Mesh.GetVertex( o.L.C.VB, t[r] ).Pos; if( Math.Round( v.X * 1000 ) + "," + Math.Round( v.Y * 1000 ) + "," + Math.Round( v.Z * 1000 ) == sAt ) return new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] }; } return t; } ).ToList(); }
				Action<int, int> SetAlt = ( z, k ) => { if( AltAt[z] == k ) return; AltAt[z] = k; foreach( One o in Real ) { List<int[]> h; if( AltFaces.TryGetValue( Tuple.Create( z, k, o ), out h ) ) o.Of[z] = h; } };
				Action TryAlts = () => {
					for( bool bAny = true; bAny && Lists.Any( o => o.Cost > 0 ); ) { bAny = false; foreach( int z in Alts.Keys.Where( z => In0.ContainsKey( z ) && In0[z].Any( o => o.Cost > 0 ) ).ToList() ) { int kWas = AltAt[z], nWasC = In0[z].Sum( o => o.Cost ), kLow = kWas; for( int k = 0; k < Alts[z].Count; k++ ) { if( k == kWas ) continue; SetAlt( z, k ); int n = In0[z].Sum( o => Ask( o, Cur ) ); if( n < nWasC ) { nWasC = n; kLow = k; } } SetAlt( z, kLow ); if( kLow != kWas ) { foreach( One o in In0[z] ) o.Cost = Ask( o, Cur ); bAny = true; Console.WriteLine( "  item {0} turned: {1}", z, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) ); } } }
					nCur = Lists.Sum( o => o.Cost );
				};
				TryAlts(); AltBest = new Dictionary<int, int>( AltAt );
				if( Environment.GetEnvironmentVariable( "W3_ROOM" ) != null && After != null ) foreach( One o in Lists ) {
					// (lab: each of the list's items, how far it may go up and down past the others of the list; with the links' closure through the items of other lists)
					List<int> K = Cur.Where( o.Of.ContainsKey ).ToList(); Func<int, HashSet<int>> Reach = z => { var S = new HashSet<int>(); var Td = new Stack<int>(); Td.Push( z ); while( Td.Count > 0 ) foreach( int q in After[Td.Pop()] ) if( S.Add( q ) ) Td.Push( q ); return S; }; var R = K.ToDictionary( z => z, Reach );
					Console.WriteLine( "  room in {0}: {1}", o.Name, string.Join( " ", K.Select( ( z, i ) => { int u = i, d = i; while( u > 0 && !R[K[u - 1]].Contains( z ) ) u--; while( d < K.Count - 1 && !R[z].Contains( K[d + 1] ) ) d++; return z + (u < i || d > i ? "(" + (u - i) + "+" + (d - i) + ")" : ""); } ) ) );
				}
				if( asArgs.Contains( "-sum2" ) ) foreach( One o in Lists ) if( o.Run != null ) o.Run.Sum2 = true;
				if( asArgs.Contains( "-exactstrips" ) ) foreach( One o in Lists ) if( o.Run != null ) o.Run.ExactStrips = true;		// (a strip must be written as retail's, index by index, not only hold its triangles)
				// (-rules: the strips' sequence told from the start: the rules read off the order as it is, where it has all of a list's strips; kept in the folder x/rules for later)
				if( asArgs.Contains( "-rules" ) ) foreach( One o in Lists ) if( o.Ch == null && o.T.Count > 1 && o.L.Want.Count >= 12 ) {
					string sRf = Path.Combine( "x", "rules", w + "_" + o.Name + ".txt" ).ToString(); sRf = Path.Combine( "x", "rules", sWorld + "_" + o.Name + ".txt" ); var P7 = Cur.Where( o.Of.ContainsKey ).SelectMany( x => o.Of[x] ).ToList(); List<int[]> Rl = null;
					if( o.Run.Do( P7, false ) ) {
						var Bg = o.Run.Sim.BigPieces.Select( b => { bool bS; int[] I = new int[(b.Count >> 2) * 3 + 8]; int nI = StripSim.IndicesTo( b, I, out bS ); return I.Take( nI ).ToArray(); } ).ToList(); Func<int[], string> Fk = x => string.Join( ",", x.Distinct().OrderBy( z => z ) ); int[] anT = o.T.Select( x => Bg.FindIndex( y => Fk( y ) == Fk( x ) ) ).ToArray();
						if( !anT.Contains( -1 ) && anT.Distinct().Count() == anT.Length ) { List<int[]> Pr = o.Run.Sim.OrderConstraints( anT ); if( Pr != null ) { Rl = Pr.Select( q => new[] { Array.IndexOf( anT, q[0] ), Array.IndexOf( anT, q[1] ) } ).ToList(); Directory.CreateDirectory( Path.GetDirectoryName( sRf ) ); File.WriteAllLines( sRf, Rl.Select( q => q[0] + " " + q[1] ) ); } }
					}
					if( Rl == null && File.Exists( sRf ) ) Rl = File.ReadAllLines( sRf ).Select( z => z.Split( ' ' ).Select( int.Parse ).ToArray() ).ToList();
					if( Rl != null ) { o.Run.SetStripRules( Rl ); Console.WriteLine( "  rules {0}: {1}", o.Name, Rl.Count ); } o.Cost = Ask( o, Cur );
				}
				if( asArgs.Contains( "-rules" ) ) nCur = Lists.Sum( o => o.Cost );
				if( asArgs.Contains( "-probesay" ) ) foreach( One o in Lists ) if( o.Ch == null && o.L.Want.Count >= 12 ) {
					var P7 = Cur.Where( o.Of.ContainsKey ).SelectMany( x => o.Of[x] ).ToList(); var At7 = new Dictionary<ulong, List<int>>(); for( int i = P7.Count - 1; i >= 0; i-- ) { ulong u = _K( P7[i] ); List<int> h; if( !At7.TryGetValue( u, out h ) ) At7[u] = h = new List<int>(); h.Add( i ); }
					int[] anW = Enumerable.Range( 0, o.nList ).Select( i => { List<int> h; if( !At7.TryGetValue( _K( o.L.Want[i] ), out h ) || h.Count == 0 ) return -1; int z = h[h.Count - 1]; h.RemoveAt( h.Count - 1 ); return z; } ).ToArray();
					var G7 = new List<int>(); var S7 = new List<int>(); var F7 = new List<int>(); bool[] ab; if( Opt( "-why" ) != null ) { o.Run.SayWhy = float.Parse( Opt( "-why" ), System.Globalization.CultureInfo.InvariantCulture ); o.Run.WhySay.Clear(); } bool bO = o.Run.FirstOdd( P7, anW, G7, S7, F7, out ab ); if( Opt( "-paths" ) != null && (Environment.GetEnvironmentVariable( "W3_ONLY" ) == null || Environment.GetEnvironmentVariable( "W3_ONLY" ).Split( ',' ).Contains( o.Name )) ) { o.Run.Paths = int.Parse( Opt( "-paths" ) ); bool[] ab8; o.Run.FirstOdd( P7, anW, new List<int>(), new List<int>(), new List<int>(), out ab8, false ); o.Run.Paths = 0; Console.WriteLine( "  paths {0}: whole in {1}, least left {2}; {3}", o.Name, o.Run.PathWhole, o.Run.PathLeft, o.Run.PathStops ); } if( asArgs.Contains( "-turns" ) && o.T.Count > 1 && o.Run.Do( P7, false ) ) {
						// (which strip has to be committed before which for retail's sequence, and how they stand)
						var Bg = o.Run.Sim.BigPieces.Select( b => { bool bS; int[] I = new int[(b.Count >> 2) * 3 + 8]; int nI = StripSim.IndicesTo( b, I, out bS ); return I.Take( nI ).ToArray(); } ).ToList(); Func<int[], string> Fk = x => string.Join( ",", x.Where( ( z, i ) => i == 0 || z != x[i - 1] ).Distinct().OrderBy( z => z ) );
						int[] anT = o.T.Select( x => Bg.FindIndex( y => Fk( y ) == Fk( x ) ) ).ToArray(); if( anT.Contains( -1 ) || anT.Distinct().Count() != anT.Length ) Console.WriteLine( "  turns {0}: strips not matched: {1}", o.Name, string.Join( " ", anT ) );
						else { List<int[]> Pr = o.Run.Sim.OrderConstraints( anT ); Console.WriteLine( "  turns {0}: {1}", o.Name, Pr == null ? "no order of commits gives retail's sequence" : Pr.Count + " rules, broken: " + string.Join( " ", Pr.Where( q => q[0] > q[1] ).Select( q => "strip " + Array.IndexOf( anT, q[0] ) + " before " + Array.IndexOf( anT, q[1] ) + " (committed " + q[0] + ", " + q[1] + ")" ).Distinct() ) ); Console.WriteLine( "    retail's strips as committed here: {0}", string.Join( " ", anT ) ); }
					}
					if( asArgs.Contains( "-dead" ) ) { o.Run.SumUp = o.Run.SayDead = true; o.Run.Dead.Clear(); var G8 = new List<int>(); bool[] ab8; bool bD = o.Run.FirstOdd( P7, anW, G8, new List<int>(), new List<int>(), out ab8, false ); Console.WriteLine( "  dead {0}: {1} rounds off, {2} of {3} never in {4}", o.Name, bD ? o.Run.OddRounds : 0, bD ? o.Run.DeadOut : 0, P7.Count, string.Join( " | ", o.Run.Dead ) ); o.Run.SumUp = o.Run.SayDead = false; } foreach( string q9 in o.Run.WhySay ) Console.WriteLine( "  why {0}: {1}", o.Name, q9 ); o.Run.SayWhy = 0f;
					Console.WriteLine( "  rounds {0}: cost {1}, {2} faces, {3} listed, {4}{5}", o.Name, o.Cost, P7.Count, o.nList, bO ? "worth: the right start " + (G7.Count > 0 ? G7.Max( z => o.Run.Worth[z] ) : -1f) + ", left by worth " + string.Join( " ", Enumerable.Range( 0, P7.Count ).Where( z => !ab[z] ).GroupBy( z => Math.Round( o.Run.Worth[z], 2 ) ).OrderBy( z => z.Key ).Select( z => z.Key + ":" + z.Count() ) ) + "; round " + o.Run.OddAt + " odd, " + o.Run.OddDone + " faces in before it" + ", would do: " + string.Join( " ", G7.Take( 12 ) ) + " looked at " + string.Join( " ", S7 ) + " found " + string.Join( " ", F7 ) : "none odd", bO ? " gave " + o.Run.OddSay : "" );
				}
				// (W3_ALONE=<lists>: the search asks these lists only; the links of all of them hold as ever)
				if( Environment.GetEnvironmentVariable( "W3_ALONE" ) != null ) { var Al = new HashSet<string>( Environment.GetEnvironmentVariable( "W3_ALONE" ).Split( ',' ) ); foreach( int x in In0.Keys.ToList() ) In0[x] = In0[x].Where( o => Al.Contains( o.Name ) ).ToList(); Lists.RemoveAll( o => !Al.Contains( o.Name ) ); foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = Lists.Sum( o => o.Cost ); }
				var Rnd = new Random( nSeed ); List<int> Best = new List<int>( Cur ); int nBest = nCur; var FreeSet = new HashSet<int>( Free );
				// (first each free item, and each run of them, at every place in turn, the best taken, until none helps; then again from a shaken order)
				int nHope = int.MaxValue; JointOrder.KeyRun KrH = asArgs.Contains( "-keyhold" ) ? JointOrder.KeysOf( f, w, aWorld, nKind ) : null; Func<List<int>, List<int>> FullH = O => { var F = Enumerable.Range( 0, (int)Mine.NumIndices / 3 ).ToList(); for( int k = 0; k < Slots.Length; k++ ) F[Slots[k]] = O[k]; return F; };		// (-keyhold: no move that puts the volumes' keys off)
				Func<List<int>, int[], int> With = ( O, Items ) => { int n = nCur; if( KrH != null && KrH.Cost( FullH( O ) ) > 0 ) return 1000000; foreach( One o in Items.SelectMany( x => In0[x] ).Distinct().OrderByDescending( o => o.Cost ) ) { if( o.Cost == 0 && n >= nHope ) return n; n += Ask( o, O ) - o.Cost; } return n; };
				Action<List<int>> Take = O => { Cur = O; foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = Lists.Sum( o => o.Cost ); if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); } };
				int nRounds = int.Parse( Opt( "-rounds" ) ?? "0" );
				for( int nRound = 0; nRound < nRounds && nBest > 0; nRound++ ) {
					if( nRound > 0 ) {
						var O = new List<int>( Best ); for( int k = 0; k < 2 + Rnd.Next( 8 ); k++ ) { int x = Free[Rnd.Next( Free.Count )]; O.Remove( x ); int[] anB = new int[2]; Bounds( O, new[] { x }, anB ); O.Insert( anB[0] + Rnd.Next( anB[1] - anB[0] + 1 ), x ); }
						Take( O );
					}
					for( bool bAny = true; bAny && nCur > 0; ) {
						bAny = false;
						foreach( int nItem in Free.Where( x => In0[x].Any( o => o.Cost > 0 ) ).OrderBy( x => Rnd.Next() ).ToList() ) if( nCur > 0 && In0[nItem].Any( o => o.Cost > 0 ) ) for( int nLen = 1; nLen < 5; nLen++ ) {
							int a = Cur.IndexOf( nItem ); if( a + nLen > Cur.Count || !Cur.GetRange( a, nLen ).All( FreeSet.Contains ) ) break;
							int[] Run = Cur.GetRange( a, nLen ).ToArray(); var Near = new HashSet<int>( Run.SelectMany( x => In0[x] ).Where( o => o.Cost > 0 ).SelectMany( o => o.Of.Keys ) ); var Rest = new List<int>( Cur ); Rest.RemoveRange( a, nLen ); int nLow = nCur; List<int> Low = null;
							int[] anB = new int[2]; Bounds( Rest, Run, anB ); bool bTurns = nLen > 1 && Turns( Run );
							for( int b = anB[0]; b <= anB[1]; b++ ) {
								if( b == a || (b > 0 && !Near.Contains( Rest[b - 1] )) ) continue;		// (between two that share no list with it nothing changes)
								for( int nBack = 0; nBack < (bTurns ? 2 : 1); nBack++ ) { var O = new List<int>( Rest ); O.InsertRange( b, nBack == 0 ? Run : Run.Reverse() ); nHope = nLow; int n = With( O, Run ); if( n < nLow ) { nLow = n; Low = O; } }
							}
							if( Low != null ) { Take( Low ); bAny = true; }
						}
					}
					Console.WriteLine( "  round {0}: {1}, best {2}: {3}", nRound, nCur, nBest, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) ); Console.Out.Flush();
				}
				{
					// (annealed within what the links allow, about the lists that are not right; a move that spoils a list that is right costs as much as it spoils)
					var Wrong = Lists.Where( o => o.Cost > 0 ).ToList(); int nQ = Math.Max( 1, nRuns / 4 ); double fTop = double.Parse( Opt( "-heat" ) ?? "2.5", System.Globalization.CultureInfo.InvariantCulture ); int nTook = 0, nFar = 0;
					int nLate = int.Parse( Opt( "-late" ) ?? "0" ); if( nLate > 0 ) { s_nLate = nLate; foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = nBest = Lists.Sum( o => o.Cost ); } if( asArgs.Contains( "-byround" ) ) { s_bRound = true; s_bLead = asArgs.Contains( "-lead" ); s_bWorth = asArgs.Contains( "-worth" ); s_bSum = asArgs.Contains( "-sum" ); foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = nBest = Lists.Sum( o => o.Cost ); } bool bFocus = asArgs.Contains( "-focus" ); bool bRoomy = asArgs.Contains( "-roomy" ); int nRoomAt = 0; One RoomOf = null; var Roomy = new List<int>(); bool bProbe = asArgs.Contains( "-probe" ); One ProbeOf = null; List<int> ProbeCur = null, ProbeK = null, ProbeGood = new List<int>(), ProbeAt = new List<int>(), ProbeFound = new List<int>(); bool[] ProbeTaken = null; int nProbed = 0; HashSet<int> TwinSet = Twins.Count > 0 ? new HashSet<int>( Twins.SelectMany( g9 => g9.SelectMany( r9 => r9 ) ) ) : null; int nFocusAt = 0; One FocusOf = null; var Focus = new List<int>();
					// (W3_AIM=<list>:<face>><place>:<tries>: that face brought to that place of the list, by as many free items as it takes sent from one side of it to the other; the best of the tries, then on from it)
					if( Environment.GetEnvironmentVariable( "W3_AIM" ) != null ) {
						string[] q3 = Environment.GetEnvironmentVariable( "W3_AIM" ).Split( ':' ); One oA = Lists.First( o => o.Name == q3[0] ); int gA = int.Parse( q3[1].Split( '>' )[0] ), pA = int.Parse( q3[1].Split( '>' )[1] ), nTr = int.Parse( q3[2] ), nTop = int.MaxValue, nMade = 0; List<int> OTop = null; var KA = Cur.Where( oA.Of.ContainsKey ).SelectMany( x => oA.Of[x].Select( t => x ) ).ToList(); int xA = KA[gA], nOff = KA.IndexOf( xA ); var Pos = new Dictionary<int, int>(); for( int i = 0; i < Cur.Count; i++ ) Pos[Cur[i]] = i; int[] an0 = new int[2]; bool bFwd = pA > gA;
						// (who can go over: from after it to before it, or from before it to after it)
						var Can = new List<int>(); foreach( int x in KA.Distinct() ) { if( x == xA || !FreeSet.Contains( x ) || (Pos[x] > Pos[xA]) != bFwd ) continue; if( q3.Length > 3 && (bFwd ? KA.IndexOf( x ) >= int.Parse( q3[3] ) : KA.IndexOf( x ) <= int.Parse( q3[3] )) ) continue; var Rs = new List<int>( Cur ); Rs.Remove( x ); Bounds( Rs, new[] { x }, an0 ); int nX = Rs.IndexOf( xA ); if( bFwd ? an0[0] <= nX : an0[1] > nX ) Can.Add( x ); }
						Console.WriteLine( "  aim: face {0} of item {1} to {2}: {3} items can go over", gA, xA, pA, Can.Count ); Console.WriteLine( "    " + string.Join( " ", Can.Select( x => x + "@" + KA.IndexOf( x ) + "x" + oA.Of[x].Count ) ) );
						for( int n = 0; n < nTr && Can.Count > 0; n++ ) {
							var O = new List<int>( Cur ); var Used = new HashSet<int>(); int nNeed = Math.Abs( pA - gA ); 
							foreach( int x in Can.OrderBy( z => Rnd.Next() ) ) { int nF = oA.Of[x].Count; if( nF > nNeed ) continue; int w3 = O.IndexOf( x ); O.RemoveAt( w3 ); Bounds( O, new[] { x }, an0 ); int nX = O.IndexOf( xA ), lo = bFwd ? an0[0] : Math.Max( an0[0], nX + 1 ), hi = bFwd ? Math.Min( an0[1], nX ) : an0[1]; if( q3.Length > 5 ) { int nF9 = O.IndexOf( KA[int.Parse( q3[5] )] ); if( bFwd ) lo = Math.Max( lo, nF9 + 1 ); else hi = Math.Min( hi, nF9 ); } if( hi < lo ) { O.Insert( w3, x ); continue; } O.Insert( Rnd.Next( 3 ) == 0 ? (bFwd ? hi : lo) : lo + Rnd.Next( hi - lo + 1 ), x ); nNeed -= nF; Used.Add( x ); if( nNeed == 0 ) break; }
							if( nNeed != 0 ) continue; nMade++;
							// (some more sent about at will, elsewhere)
							for( int k = q3.Length > 4 ? int.Parse( q3[4] ) : Rnd.Next( 6 ); k > 0; k-- ) { int x = KA[Rnd.Next( KA.Count )]; if( x == xA || Used.Contains( x ) || !FreeSet.Contains( x ) ) continue; int w3 = O.IndexOf( x ), nX0 = O.IndexOf( xA ); O.RemoveAt( w3 ); Bounds( O, new[] { x }, an0 ); int nX = O.IndexOf( xA ), lo = w3 < nX0 ? an0[0] : Math.Max( an0[0], nX + 1 ), hi = w3 < nX0 ? Math.Min( an0[1], nX ) : an0[1]; if( hi < lo ) { O.Insert( w3, x ); continue; } O.Insert( lo + Rnd.Next( hi - lo + 1 ), x ); }
							int nC = 0; foreach( One o in Lists ) { nC += Ask( o, O ); if( nC >= nTop ) break; } if( nC < nTop ) { nTop = nC; OTop = O; Console.WriteLine( "  aim {0}: {1}", n, nTop ); }
						}
						if( OTop != null ) { Cur = OTop; foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = nBest = Lists.Sum( o => o.Cost ); Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); Wrong = Lists.Where( o => o.Cost > 0 ).ToList(); Console.WriteLine( "  aim: {0} made, best {1}: {2}", nMade, nBest, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) ); }
					}
					// (-sweep <seconds>: every item, and every run of 2 to 4, at every place it may stand in, one after the other, a better one taken at once, an equal one now and then; until a whole pass finds none)
					if( Opt( "-sweep" ) != null ) {
						var Sw = System.Diagnostics.Stopwatch.StartNew(); long nMs = 1000L * int.Parse( Opt( "-sweep" ) ); int nTry = 0, nGot = 0; bool bGot = true; int[] anS = new int[2];
						for( int nPass = 0; bGot && nBest > 0 && Sw.ElapsedMilliseconds < nMs; nPass++ ) {
							bGot = false; Wrong = Lists.Where( o => o.Cost > 0 && o.Ch == null ).ToList(); var Its = Wrong.SelectMany( o => o.Of.Keys ).Distinct().Where( FreeSet.Contains ).OrderBy( x => Rnd.Next() ).ToList();
							for( int nLen = 1; nLen <= 4 && !bGot; nLen++ ) foreach( int x in Its ) {
								if( Sw.ElapsedMilliseconds > nMs || nBest == 0 ) break; int a = Cur.IndexOf( x ); if( a + nLen > Cur.Count ) continue; int[] Rn = Cur.GetRange( a, nLen ).ToArray(); if( !Rn.All( FreeSet.Contains ) ) continue; var Rs = new List<int>( Cur ); Rs.RemoveRange( a, nLen ); Bounds( Rs, Rn, anS ); if( anS[1] <= anS[0] ) continue; var Hit = Rn.SelectMany( z => In0[z] ).Distinct().ToList(); if( Hit.Count == 0 ) continue; var Near = new HashSet<int>( Hit.SelectMany( o => o.Of.Keys ) );
								int nLow = nCur, bLow = -1, nTie = 0; Dictionary<One, int> anLow = null;
								for( int b = anS[0]; b <= anS[1]; b++ ) {
									if( b == a || b > anS[0] && !Near.Contains( Rs[b - 1] ) ) continue; var O = new List<int>( Rs ); O.InsertRange( b, Rn ); int n = nCur; var an = new Dictionary<One, int>(); foreach( One o in Hit ) { int q = Ask( o, O ); an[o] = q; n += q - o.Cost; if( n > nCur + 200 ) break; } nTry++; if( an.Count < Hit.Count ) continue;
									if( n < nLow || n == nCur && bLow < 0 && Rnd.Next( ++nTie ) == 0 && Rnd.Next( 3 ) == 0 || n == nLow && n < nCur && Rnd.Next( ++nTie ) == 0 ) { nLow = n; bLow = b; anLow = an; }
								}
								if( bLow < 0 ) continue; var Ow = new List<int>( Rs ); Ow.InsertRange( bLow, Rn ); bool bBetter = nLow < nCur; Cur = Ow; foreach( var kv in anLow ) kv.Key.Cost = kv.Value; nCur = nLow; if( bBetter ) { nGot++; bGot = true; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); } }
							}
						}
						Console.WriteLine( "  sweep: {0} tried, {1} better taken, best {2}: {3}", nTry, nGot, nBest, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) );
					}
					// (-homes <n>: the items with far to go sent each to the first place it may stand in, the last, or left, many at once; the best of n kept: the places the strip search looks at ask for several of them together)
					if( Opt( "-homes" ) != null ) {
						int nH = int.Parse( Opt( "-homes" ) ), nKept = 0; int[] an3 = new int[2];
						for( int n = 0; n < nH && nBest > 0; n++ ) {
							if( Wrong.Count == 0 ) break; One o3 = Wrong[Rnd.Next( Wrong.Count )]; if( o3.Ch != null ) continue; var At3 = new Dictionary<int, int>(); for( int i = 0; i < Cur.Count; i++ ) At3[Cur[i]] = i; var Far = new List<int>();
							foreach( int z in o3.Of.Keys ) { if( TwinSet != null && TwinSet.Contains( z ) || !FreeSet.Contains( z ) ) continue; int lo3 = -1, hi3 = Cur.Count; foreach( int q in Before[z] ) lo3 = Math.Max( lo3, At3[q] ); foreach( int q in After[z] ) hi3 = Math.Min( hi3, At3[q] ); if( hi3 - lo3 > 12 ) Far.Add( z ); }
							if( n == 0 ) Console.WriteLine( "  homes: {0} items with far to go in {1}", Far.Count, o3.Name ); if( Far.Count == 0 ) continue;
							var O3 = new List<int>( Cur ); double fP = 0.05 + Rnd.NextDouble() * 0.5; int nM = 0; foreach( int z in Far.OrderBy( q => Rnd.Next() ) ) { if( Rnd.NextDouble() > fP ) continue; int w3 = O3.IndexOf( z ); O3.RemoveAt( w3 ); Bounds( O3, new[] { z }, an3 ); int r3 = Rnd.Next( 8 ); int b3 = r3 < 4 ? an3[0] + (r3 == 0 ? Rnd.Next( Math.Min( 12, an3[1] - an3[0] + 1 ) ) : 0) : r3 < 6 ? an3[1] : an3[0] + Rnd.Next( an3[1] - an3[0] + 1 ); O3.Insert( Math.Min( b3, an3[1] ), z ); nM++; }
							if( nM == 0 ) continue; var an2 = new Dictionary<One, int>(); int n3 = 0; foreach( One o in Lists ) { int q = Ask( o, O3 ); an2[o] = q; n3 += q; if( n3 > nCur + 12 ) break; } if( n3 > nCur + (Rnd.Next( 12 ) == 0 ? 3 : 0) || an2.Count < Lists.Count ) continue;
							Cur = O3; foreach( var kv in an2 ) kv.Key.Cost = kv.Value; nCur = n3; nKept++; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); Console.WriteLine( "  homes {0}: best {1}: {2}", n, nBest, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) ); } if( n % 50 == 0 ) Wrong = Lists.Where( o => o.Cost > 0 ).ToList();
						}
						Console.WriteLine( "  homes: {0} kept, best {1}", nKept, nBest );
					}
					for( int n = 0; n < nRuns && nBest > 0; n++ ) {
						double fHeat = fTop * (1.0 - (double)(n % nQ) / nQ) + 0.15; if( n % nQ == 0 && n > 0 ) { Cur = new List<int>( Best ); foreach( var kv in AltBest ) SetAlt( kv.Key, kv.Value ); foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = nBest; Wrong = Lists.Where( o => o.Cost > 0 ).ToList(); }
						if( n % 200 == 0 ) { Wrong = Lists.Where( o => o.Cost > 0 ).ToList(); if( Wrong.Count == 0 ) break; }
						if( Alts.Count > 0 && Rnd.Next( 6 ) == 0 ) {
							int[] Zs = Alts.Keys.Where( z => In0.ContainsKey( z ) && In0[z].Any( o => o.Cost > 0 ) ).ToArray(); if( Zs.Length == 0 ) continue; int z0 = Zs[Rnd.Next( Zs.Length )], kW = AltAt[z0]; SetAlt( z0, (kW + 1 + Rnd.Next( Alts[z0].Count - 1 )) % Alts[z0].Count ); int[] anZ = In0[z0].Select( o => Ask( o, Cur ) ).ToArray(); int nZ = nCur + anZ.Sum() - In0[z0].Sum( o => o.Cost );
							if( nZ > nCur - fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) { SetAlt( z0, kW ); continue; } for( int k = 0; k < anZ.Length; k++ ) In0[z0][k].Cost = anZ[k]; nCur = nZ; nTook++; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); } continue;
						}
						One Of = Wrong[Rnd.Next( Wrong.Count )]; int nItem = Of.Of.Keys.ElementAt( Rnd.Next( Of.Of.Count ) );
						// (-focus: mostly the items of the strips one side has and the other has not, looked up again every 300 tries)
						if( bFocus && Of.Ch == null && Of.L.Want.Count >= 12 ) {
							if( n >= nFocusAt || FocusOf != Of ) {
								nFocusAt = n + 300; FocusOf = Of; Focus.Clear(); var P9 = Cur.Where( Of.Of.ContainsKey ).SelectMany( x => Of.Of[x] ).ToList(); var It9 = new Dictionary<ulong, int>(); foreach( var kv in Of.Of ) foreach( int[] t in kv.Value ) It9[_K( t )] = kv.Key;
								if( Of.Run.Do( P9, false ) ) { var Os = Of.Run.Sim.OutStrips.ToList(); var Odd = Of.T.Where( z => !Os.Any( y => y.SequenceEqual( z ) ) ).Concat( Os.Where( z => !Of.T.Any( y => y.SequenceEqual( z ) ) ) ); if( s_bFirst ) { int w9 = 0; while( w9 < Of.T.Count && w9 < Os.Count && Os[w9].SequenceEqual( Of.T[w9] ) ) w9++; Odd = new[] { w9 < Of.T.Count ? Of.T[w9] : null, w9 < Os.Count ? Os[w9] : null }.Where( z => z != null ).ToList(); } foreach( int[] z in Odd ) for( int q = 0; q + 2 < z.Length; q++ ) { int x; if( It9.TryGetValue( _K( (q & 1) == 0 ? new[] { z[q], z[q + 1], z[q + 2] } : new[] { z[q + 1], z[q], z[q + 2] } ), out x ) ) Focus.Add( x ); } }
							}
							if( Focus.Count > 0 && Rnd.Next( 10 ) < 8 ) nItem = Focus[Rnd.Next( Focus.Count )];
						}
						// (-alike: a triangle of an object that stands there more than once, moved beside another of it in every copy)
						if( Twins.Count > 0 && Rnd.Next( 4 ) > 0 ) {
							List<int[]> G = Twins[Rnd.Next( Twins.Count )]; int i9 = Rnd.Next( G.Count ), j9 = Rnd.Next( 3 ) == 0 ? Rnd.Next( G.Count ) : Math.Max( 0, Math.Min( G.Count - 1, i9 + Rnd.Next( 25 ) - 12 ) ); if( i9 == j9 ) continue; bool bAfter = Rnd.Next( 2 ) == 0, bNo = false; var O9 = new List<int>( Cur ); int[] an9 = new int[2];
							for( int k = 0; k < G[i9].Length && !bNo; k++ ) { O9.Remove( G[i9][k] ); Bounds( O9, new[] { G[i9][k] }, an9 ); int b9 = O9.IndexOf( G[j9][k] ) + (bAfter ? 1 : 0); if( b9 < an9[0] || b9 > an9[1] ) bNo = true; else O9.Insert( b9, G[i9][k] ); }
							if( bNo ) { nFar++; continue; }
							double fMost9 = nCur - fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ); int n9 = nCur; var an8 = new Dictionary<One, int>(); foreach( One o in G[i9].SelectMany( x => In0[x] ).Distinct() ) { int q = Ask( o, O9 ); an8[o] = q; n9 += q - o.Cost; } if( n9 > fMost9 ) continue;
							nTook++; Cur = O9; foreach( var kv in an8 ) kv.Key.Cost = kv.Value; nCur = n9; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); } continue;
						}
						// (-probe: the first round of the strip search that goes wrong: a triangle that would start it right moved to where the round looks, or as many others past it as it is away)
						if( bProbe && Of.Ch == null && Of.L.Want.Count >= 12 && Rnd.Next( 3 ) == 0 ) {
							if( ProbeOf != Of || ProbeCur != Cur ) {
								ProbeOf = Of; ProbeCur = Cur; ProbeK = Cur.Where( Of.Of.ContainsKey ).SelectMany( x => Of.Of[x].Select( t => x ) ).ToList(); var P7 = Cur.Where( Of.Of.ContainsKey ).SelectMany( x => Of.Of[x] ).ToList();
								var At7 = new Dictionary<ulong, List<int>>(); for( int i = P7.Count - 1; i >= 0; i-- ) { ulong u = _K( P7[i] ); List<int> h; if( !At7.TryGetValue( u, out h ) ) At7[u] = h = new List<int>(); h.Add( i ); }
								int[] anW = new int[Of.nList]; bool bAll7 = true; for( int i = 0; i < anW.Length; i++ ) { List<int> h; if( At7.TryGetValue( _K( Of.L.Want[i] ), out h ) && h.Count > 0 ) { anW[i] = h[h.Count - 1]; h.RemoveAt( h.Count - 1 ); } else { bAll7 = false; anW[i] = -1; } }
								if( !bAll7 || !Of.Run.FirstOdd( P7, anW, ProbeGood, ProbeAt, ProbeFound, out ProbeTaken ) ) ProbeGood.Clear();
							}
							if( ProbeGood.Count > 0 && ProbeAt.Count > 0 ) {
								int g = ProbeGood[Rnd.Next( ProbeGood.Count )], q0 = g - 1; while( q0 >= 0 && ProbeTaken[q0] ) q0--; int nRoom = g - q0 - 1; var O7 = new List<int>( Cur ); int[] an7 = new int[2]; var Mv = new List<int>(); int nSide = 0;
								// (the place it is moved to: one of the nearer ones mostly)
								int[] By7 = ProbeAt.OrderBy( z => Math.Abs( z - g ) ).ToArray(); int s7 = By7[Math.Min( By7.Length - 1, Rnd.Next( 1 + Rnd.Next( By7.Length ) ) )]; int nHow = Rnd.Next( 3 );
								// (one place the round looks at shifted alone: a few free faces from between it and the place before put between it and the next, or back)
								if( Rnd.Next( 3 ) > 0 ) {
									int[] Srt = ProbeAt.Distinct().OrderBy( z => z ).ToArray(); int iS = Rnd.Next( Srt.Length ); if( Of.Run.Rivals.Count > 0 && Rnd.Next( 4 ) > 0 ) { int rv = Of.Run.Rivals[Rnd.Next( Of.Run.Rivals.Count )]; int z9 = Array.FindLastIndex( Srt, z => z <= rv ); if( z9 >= 0 ) iS = z9; }
									int sM = Srt[iS], sL = iS > 0 ? Srt[iS - 1] + 1 : 0, sH = iS + 1 < Srt.Length ? Srt[iS + 1] - 1 : ProbeK.Count - 1, k7 = 1 + Rnd.Next( 1 + Rnd.Next( 10 ) ); bool bUp = Rnd.Next( 2 ) == 0; sM = Math.Min( sM, ProbeK.Count - 1 ); sH = Math.Min( sH, ProbeK.Count - 1 ); int kMid = ProbeK[sM], kLo = ProbeK[sL], kHi = ProbeK[Math.Max( sH, 0 )]; if( sM <= sL || sH <= sM ) continue; int nGot = 0;
									for( int q7 = 0; q7 < 60 && nGot < k7; q7++ ) {
										int y7 = ProbeK[bUp ? sL + Rnd.Next( sM - sL ) : sM + 1 + Rnd.Next( sH - sM )]; if( y7 == kMid || y7 == kLo || y7 == kHi || Mv.Contains( y7 ) || TwinSet != null && TwinSet.Contains( y7 ) ) continue;
										int nWas7 = O7.IndexOf( y7 ); O7.RemoveAt( nWas7 ); Bounds( O7, new[] { y7 }, an7 ); int lo7 = Math.Max( an7[0], bUp ? O7.IndexOf( kMid ) + 1 : O7.IndexOf( kLo ) + 1 ), hi7 = Math.Min( an7[1], bUp ? O7.IndexOf( kHi ) : O7.IndexOf( kMid ) );
										if( hi7 < lo7 ) { O7.Insert( nWas7, y7 ); continue; } O7.Insert( lo7 + Rnd.Next( hi7 - lo7 + 1 ), y7 ); Mv.Add( y7 ); nGot++;
									}
									if( nGot == 0 ) { nFar++; continue; } nSide = 9;
								}
								else
								// (a face worth less put where a rival is found; the first of the good ones where none is)
								if( Of.Run.Rivals.Count > 0 && Rnd.Next( 3 ) > 0 ) {
									float[] Wo = Of.Run.Worth; float fDo = ProbeGood.Max( z => Wo[z] ); int rv = Of.Run.Rivals[Rnd.Next( Of.Run.Rivals.Count )]; if( rv >= ProbeK.Count ) continue; var Low7 = Enumerable.Range( 0, Wo.Length ).Where( z => !ProbeTaken[z] && z != rv && (Wo[z] < fDo || ProbeGood.Contains( z )) && !ProbeFound.Contains( z ) ).ToList(); if( Low7.Count == 0 ) continue;
									int y7 = Low7[Rnd.Next( Low7.Count )]; int[] Bf = ProbeAt.Where( z => z <= rv ).ToArray(); if( Bf.Length == 0 ) continue; s7 = Bf.Max(); if( TwinSet != null && TwinSet.Contains( ProbeK[y7] ) || ProbeK[y7] == ProbeK[rv] ) continue;
									O7.Remove( ProbeK[y7] ); Bounds( O7, new[] { ProbeK[y7] }, an7 ); int b7 = O7.IndexOf( ProbeK[rv] ); if( b7 < an7[0] || b7 > an7[1] ) { nFar++; continue; } O7.Insert( b7, ProbeK[y7] );
									// (the count before it kept: when it came from behind, one of the taken ones before goes back in its stead)
									Mv.Add( ProbeK[y7] ); nSide = 9;
								}
								else if( ProbeFound.Contains( g ) ) { int[] Rv = ProbeFound.Where( z => z != g && !ProbeGood.Contains( z ) ).ToArray(); if( Rv.Length == 0 ) continue; Mv.Add( ProbeK[Rv[Rnd.Next( Rv.Length )]] ); nSide = 2; }		// (found already: another's was worth more, that one goes)
								else if( nHow == 0 ) { Mv.Add( ProbeK[g] ); nSide = 3; }
								else { int nNew = s7 + Rnd.Next( nRoom + 1 ), d7 = g - nNew; if( d7 == 0 || Math.Abs( d7 ) > 60 ) continue; if( d7 > 0 ) { int hi = Math.Min( s7, g ) - d7; if( hi < 0 ) continue; int b7 = Rnd.Next( hi + 1 ); for( int i = b7; i < b7 + d7; i++ ) Mv.Add( ProbeK[i] ); nSide = 1; } else { int lo = g + 1, n7 = ProbeK.Count - lo + d7; if( n7 < 0 ) continue; int b7 = lo + Rnd.Next( n7 + 1 ); for( int i = b7; i < b7 - d7; i++ ) Mv.Add( ProbeK[i] ); nSide = -1; } }
								Mv = Mv.Distinct().ToList(); if( TwinSet != null && Mv.Any( TwinSet.Contains ) ) continue; int gi = ProbeK[g]; if( nSide != 3 && nSide != 9 && Mv.Contains( gi ) ) continue; bool bNo7 = false;
								if( nSide != 9 ) foreach( int x in Mv ) O7.Remove( x );
								if( nSide != 9 ) for( int i = 0; i < Mv.Count && !bNo7; i++ ) {
									Bounds( O7, new[] { Mv[i] }, an7 ); int b7; if( nSide == 1 ) b7 = i == 0 ? O7.IndexOf( gi ) + 1 + (Rnd.Next( 2 ) == 0 ? 0 : Rnd.Next( 40 )) : O7.IndexOf( Mv[i - 1] ) + 1; else if( nSide == -1 ) b7 = i == 0 ? Math.Max( 0, O7.IndexOf( gi ) - (Rnd.Next( 2 ) == 0 ? 0 : Rnd.Next( 40 )) ) : O7.IndexOf( Mv[i - 1] ) + 1; else if( nSide == 2 ) b7 = an7[0] + Rnd.Next( an7[1] - an7[0] + 1 ); else b7 = O7.IndexOf( ProbeK[Math.Min( s7, ProbeK.Count - 1 )] ) + 1;
									if( b7 < an7[0] || b7 > an7[1] || b7 > O7.Count ) bNo7 = true; else O7.Insert( b7, Mv[i] );
								}
								if( bNo7 ) { nFar++; continue; }
								double fMost7 = nCur - 1.5 * fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ); int n7b = nCur; var an6 = new Dictionary<One, int>(); foreach( One o in Mv.SelectMany( x => In0[x] ).Distinct() ) { int q = Ask( o, O7 ); an6[o] = q; n7b += q - o.Cost; } if( n7b > fMost7 ) continue;
								nTook++; nProbed++; Cur = O7; foreach( var kv in an6 ) kv.Key.Cost = kv.Value; nCur = n7b; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); } continue;
							}
						}
						// (-late: one of the triangles that use a vertex the list brings in too late, put before the one that brings a later vertex in)
						int nBefore = -1;
						if( nLate > 0 && Of.Ch == null && Rnd.Next( 3 ) == 0 ) {
							var SeenV = new HashSet<int>(); var Bring = new List<KeyValuePair<int, int>>(); var LateV = new List<int>(); int nTop = -1;
							foreach( int x in Cur ) { List<int[]> Tz; if( !Of.Of.TryGetValue( x, out Tz ) ) continue; foreach( int[] t in Tz ) foreach( int v in t ) if( v >= Of.nLo && SeenV.Add( v ) ) { if( v < nTop ) LateV.Add( v ); else nTop = v; Bring.Add( new KeyValuePair<int, int>( v, x ) ); } }
							if( LateV.Count > 0 ) {
								int v9 = LateV[Rnd.Next( LateV.Count )]; int[] By = Of.Of.Where( kv => kv.Value.Any( t => t.Contains( v9 ) ) ).Select( kv => kv.Key ).ToArray(); int nTo = Bring.First( kv => kv.Key > v9 ).Value, u9 = By[Rnd.Next( By.Length )];
								if( u9 != nTo ) { nItem = u9; nBefore = nTo; }
							}
						}
						// (-roomy: only the items that have somewhere to go, one or two at a time, anywhere they may stand: a list's new vertices pin most of the others)
						if( bRoomy && Of.Ch == null ) {
							if( n >= nRoomAt || RoomOf != Of ) { nRoomAt = n + 3000; RoomOf = Of; Roomy.Clear(); var K5 = Cur.Where( Of.Of.ContainsKey ).ToList(); var At5 = new Dictionary<int, int>(); for( int i = 0; i < Cur.Count; i++ ) At5[Cur[i]] = i; foreach( int z in K5 ) { if( TwinSet != null && TwinSet.Contains( z ) || !FreeSet.Contains( z ) ) continue; int lo5 = -1, hi5 = Cur.Count; foreach( int q in Before[z] ) lo5 = Math.Max( lo5, At5[q] ); foreach( int q in After[z] ) hi5 = Math.Min( hi5, At5[q] ); int nR = 0; for( int i = lo5 + 1; i < hi5; i++ ) if( Of.Of.ContainsKey( Cur[i] ) ) nR++; if( nR > 2 ) { Roomy.Add( z ); if( nR > 8 ) { Roomy.Add( z ); Roomy.Add( z ); } } } if( n == 0 ) Console.WriteLine( "  roomy in {0}: {1} of {2}", Of.Name, Roomy.Distinct().Count(), K5.Count ); }
							if( Roomy.Count > 0 && Rnd.Next( 8 ) > 0 ) {
								var O5 = new List<int>( Cur ); var Mv5 = new List<int>(); int[] an5 = new int[2]; int k5 = 1 + Rnd.Next( 1 + Rnd.Next( 4 ) );
								for( int i = 0; i < k5; i++ ) { int y = Roomy[Rnd.Next( Roomy.Count )]; int w5 = O5.IndexOf( y ); O5.RemoveAt( w5 ); Bounds( O5, new[] { y }, an5 ); int b5 = Rnd.Next( 3 ) == 0 ? Math.Max( an5[0], Math.Min( an5[1], w5 + Rnd.Next( 31 ) - 15 ) ) : an5[0] + Rnd.Next( an5[1] - an5[0] + 1 ); O5.Insert( b5, y ); Mv5.Add( y ); }
								double fMost5 = nCur - fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ); int n5 = nCur; var an4 = new Dictionary<One, int>(); foreach( One o in Mv5.SelectMany( x => In0[x] ).Distinct() ) { int q = Ask( o, O5 ); an4[o] = q; n5 += q - o.Cost; } if( n5 > fMost5 ) continue;
								nTook++; Cur = O5; foreach( var kv in an4 ) kv.Key.Cost = kv.Value; nCur = n5; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); } continue;
							}
						}
						int a = Cur.IndexOf( nItem ), nLen = 1; if( nBefore < 0 && Rnd.Next( 2 ) == 0 ) nLen = 1 + Rnd.Next( Rnd.Next( 4 ) == 0 ? 30 : 5 ); if( a + nLen > Cur.Count ) continue;
						int[] Run = Cur.GetRange( a, nLen ).ToArray(); if( FreeSet.Count < Slots.Length && !Run.All( FreeSet.Contains ) ) continue; if( TwinSet != null && Run.Any( TwinSet.Contains ) ) continue; var O = new List<int>( Cur ); O.RemoveRange( a, nLen ); int[] anB = new int[2]; Bounds( O, Run, anB ); if( anB[1] <= anB[0] ) { nFar++; continue; }
						// (beside one of the same list)
						int b = anB[0] + Rnd.Next( anB[1] - anB[0] + 1 ); while( b < anB[1] && !Of.Of.ContainsKey( O[b] ) ) b++; if( nBefore >= 0 ) { b = O.IndexOf( nBefore ) - (Rnd.Next( 3 ) == 0 ? Rnd.Next( 4 ) : 0); if( b < anB[0] || b > anB[1] ) { nFar++; continue; } } if( b == a ) continue; O.InsertRange( b, Run );
						int nNow = nCur; double fMost = nCur - fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ); var Hit = Run.SelectMany( x => In0[x] ).Distinct().OrderByDescending( o => o.Cost ).ToList(); var an = new Dictionary<One, int>(); bool bOut = false;
						foreach( One o in Hit ) { if( o.Cost == 0 && nNow > fMost ) { bOut = true; break; } int q = Ask( o, O ); an[o] = q; nNow += q - o.Cost; } if( bOut || nNow > fMost ) continue;
						nTook++; Cur = O; foreach( var kv in an ) kv.Key.Cost = kv.Value; nCur = nNow; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); }
					}
					foreach( var kv in AltBest ) SetAlt( kv.Key, kv.Value );
					if( nRuns > 0 ) Console.WriteLine( "  annealed: {0} taken, {1} with no room; best {2}; {3} by the rounds", nTook, nFar, nBest, nProbed );
				}
				// (-exact: the volumes laid out in full, the links between triangles with them; what is about the charts not retail's moved within what the links allow)
				if( Opt( "-exact" ) != null && nBest == 0 ) {
					var Vs = Lists.Where( o => o.Ch != null ).Select( o => o.Ch ).ToList(); Cur = new List<int>( Best ); int[] anX = Vs.Select( v => v.Exact( Cur ) ).ToArray(); if( Environment.GetEnvironmentVariable( "W3_SAY" ) != null ) foreach( var v in Vs ) { v.bFull = true; int q1 = v.Exact( Cur ); v.bFull = false; Console.WriteLine( "  vol {0}: in full {1}, by hand {2}", v.Vol, q1, v.Exact( Cur ) ); }
					Console.WriteLine( "  laid out in full: {0}", string.Join( " ", Enumerable.Range( 0, Vs.Count ).Select( k => Vs[k].Vol + ":" + anX[k] ) ) );
					JointOrder.KeyRun Kr = asArgs.Contains( "-keys" ) ? JointOrder.KeysOf( f, w, aWorld, nKind ) : null; int[] anAll = Enumerable.Range( 0, (int)Mine.NumIndices / 3 ).ToArray(); Func<List<int>, List<int>> Full = O => { var F = anAll.ToList(); for( int k = 0; k < Slots.Length; k++ ) F[Slots[k]] = O[k]; return F; };
					int nKey = Kr == null ? 0 : Kr.Cost( Full( Cur ) ); if( Kr != null ) Console.WriteLine( "  keys: from {0}, {1} triangles, wanted {2}; off by {3} {4}", Kr.From, Kr.N, string.Join( " ", Kr.Want.Select( v => v[0] + ":" + v[1] ) ), nKey, string.Join( "; ", Kr.No ) ); var Pick = new List<int>(); if( nKey > 0 ) Kr.Cost( Full( Cur ), Pick );
					// (the order laid from its end by the links: an item no sooner than the keys of the volumes it touches let it, and where a key asks for one, one that touches that volume)
					if( nKey > 0 && After != null ) {
						var Rel = Slots.ToDictionary( z => z, z => Kr.Want.Where( v => Kr.Tch[z].Contains( v[0] ) ).Select( v => v[1] ).DefaultIfEmpty( 0 ).Max() ); var Left = Cur.ToList(); var Back = new List<int>(); var Out = Slots.ToDictionary( z => z, z => After[z].Count ); int nSkip = 0; string sStop = null;
						Func<int, HashSet<int>> Closure = z => { var S = new HashSet<int>(); var Todo = new Stack<int>(); Todo.Push( z ); while( Todo.Count > 0 ) foreach( int q in After[Todo.Pop()] ) if( Out.ContainsKey( q ) && S.Add( q ) ) Todo.Push( q ); return S; };
						while( Left.Count > 0 ) {
							int nEnd = Back.Count; int nPick = -1; int[] Here = Kr.Want.Where( v => v[1] == nEnd ).Select( v => v[0] ).ToArray();
							if( Here.Length > 0 ) { nPick = Left.FindLastIndex( z => Out[z] == 0 && Rel[z] <= nEnd && Here.All( v => Kr.Tch[z].Contains( v ) ) ); if( nPick < 0 && sStop == null ) sStop = "none to stand " + nEnd + " from the end for " + string.Join( ",", Here ) + ": " + string.Join( " ", Left.Where( z => Here.All( v => Kr.Tch[z].Contains( v ) ) ).Select( z => z + "(" + Rel[z] + "," + Closure( z ).Count + ")" ).Take( 12 ) ); }
							else {
								int nNext = Kr.Want.Where( v => v[1] > nEnd ).Select( v => v[1] ).DefaultIfEmpty( -1 ).Min(); HashSet<int> Must = null;
								if( nNext > 0 ) { int[] Then = Kr.Want.Where( v => v[1] == nNext ).Select( v => v[0] ).ToArray(); Must = Left.Where( z => Rel[z] <= nNext && Then.All( v => Kr.Tch[z].Contains( v ) ) ).Select( Closure ).Where( S => S.All( q => Rel[q] < nNext ) ).OrderBy( S => S.Count ).FirstOrDefault(); if( Must != null && Must.Count < nNext - nEnd ) Must = null; }
								nPick = Left.FindLastIndex( z => Out[z] == 0 && Rel[z] <= nEnd && (Must == null || Must.Contains( z )) );
							}
							if( nPick < 0 ) { nSkip++; if( sStop == null ) sStop = "none free " + nEnd + " from the end: " + string.Join( " ", Left.Where( z => Out[z] == 0 ).Select( z => z + "(" + Rel[z] + ")" ).Take( 12 ) ); nPick = Left.FindLastIndex( z => Out[z] == 0 ); }
							int x = Left[nPick]; Left.RemoveAt( nPick ); Out.Remove( x ); Back.Add( x ); foreach( int q in Before[x] ) if( Out.ContainsKey( q ) ) Out[q]--;
						}
						Back.Reverse(); int nK2 = Kr.Cost( Full( Back ) ), nL2 = Lists.Sum( o => Ask( o, Back ) ); int[] anX2 = Vs.Select( v => v.Exact( Back ) ).ToArray(); Console.WriteLine( "  laid from its end by the keys: {0} against them, keys off by {1}, lists {2}, charts {3} {4}", nSkip, nK2, nL2, anX2.Sum(), sStop );
						if( nK2 < nKey && (asArgs.Contains( "-keysfirst" ) || (nL2 == 0 && anX2.Sum() <= anX.Sum())) ) { Cur = Back; nKey = nK2; anX = anX2; Pick.Clear(); Kr.Cost( Full( Cur ), Pick ); }
					}
					var Clock = System.Diagnostics.Stopwatch.StartNew(); int nTry = 0, nTook = 0; HashSet<int> Hot = null; int nLimit = int.Parse( Opt( "-exact" ) ) * 1000; int[] anW = Slots;
					while( anX.Sum() + nKey > 0 && Clock.ElapsedMilliseconds < nLimit ) {
						if( Hot == null ) { Hot = new HashSet<int>(); for( int k = 0; k < Vs.Count; k++ ) if( anX[k] > 0 ) { var h = new HashSet<int>(); Vs[k].Exact( Cur, h ); Hot.UnionWith( Vs[k].Round( Vs[k].Round( h ) ) ); } anW = Hot.ToArray(); if( anW.Length == 0 && nKey == 0 ) break; }
						bool bKey = nKey > 0 && Pick.Count > 0 && (anW.Length == 0 || Rnd.Next( 2 ) == 0);
						int nItem = bKey ? Pick[Rnd.Next( Pick.Count )] : anW[Rnd.Next( anW.Length )], a = Cur.IndexOf( nItem ), nLen = 1 + (nKey > 0 && Rnd.Next( 3 ) == 0 ? Rnd.Next( Math.Max( 1, Cur.Count / 2 ) ) : Rnd.Next( 3 ) == 0 ? Rnd.Next( 5 ) : 0); nTry++; if( a < 0 ) continue; if( a + nLen > Cur.Count ) continue; int[] Run = Cur.GetRange( a, nLen ).ToArray(); var O = new List<int>( Cur ); O.RemoveRange( a, nLen ); int[] anB = new int[2]; Bounds( O, Run, anB ); if( anB[1] <= anB[0] ) continue;
						int b = anB[0] + Rnd.Next( anB[1] - anB[0] + 1 ); if( b == a ) continue; O.InsertRange( b, Run ); int nKeyN = nKey; if( Kr != null ) { nKeyN = Kr.Cost( Full( O ) ); if( nKeyN > nKey ) continue; } if( Run.SelectMany( z => In0[z] ).Distinct().Any( o => Ask( o, O ) != 0 ) ) continue;
						int[] anN = Vs.Select( ( v, k ) => Run.Any( v.HasItem ) ? v.Exact( O ) : anX[k] ).ToArray(); int d = anN.Sum() - anX.Sum(); if( d > 0 ) continue; if( d < 0 ) Hot = null; Cur = O; if( Kr != null && (nKeyN > 0 || nKey > 0) ) { nKey = nKeyN; Pick.Clear(); Kr.Cost( Full( Cur ), Pick ); } anX = anN; nTook++;
					}
					Best = new List<int>( Cur ); Console.WriteLine( "  laid out in full, {0} tries, {1} taken, keys off by {3}: {2}", nTry, nTook, string.Join( " ", Enumerable.Range( 0, Vs.Count ).Select( k => Vs[k].Vol + ":" + anX[k] ) ), nKey );
				}
				// (-mend <seconds>: the materials' averages and the volumes' (every corner of a volume added in pasm's order), one after another: what is retail's
				// already stays so to the last bit, the lists and charts too, and the order goes where it likes till another falls right; an average off by far
				// has something in it the lists do not show, and is left out)
				if( Opt( "-mend" ) != null && nBest == 0 ) {
					Func<float, float, int> Steps = ( a, b ) => { long q = Math.Abs( (long)BitConverter.ToInt32( BitConverter.GetBytes( a ), 0 ) - BitConverter.ToInt32( BitConverter.GetBytes( b ), 0 ) ); return (int)Math.Min( q, 1000000 ); };
					var Kong = KindOrder.KongOrder( p );
					// (-wl <folder>: the volumes' materials in the sequence walklists -wld leaves them in, retail's; the cut here has them as the kinds come)
					if( Opt( "-wl" ) != null ) {
						ApeFile fw = ApeFile.Read( File.ReadAllBytes( Path.Combine( Opt( "-wl" ), sWorld + ".wld" ) ) ); var Kw = KindOrder.KongOrder( fw ); Func<ApeMaterial, string> Nm = m => m.Layers[0].Texnames[0].ToLowerInvariant() + ":" + m.NumIndices + ":" + ((m.Flags | m.Commands.Flags) & 1);
						foreach( ApeSegment a in p.Segments ) { ApeSegment b = fw.Segments.FirstOrDefault( z => z.Name == a.Name ); if( b == null || !Kong.ContainsKey( a ) ) continue; var Left = Kong[a].ToList(); var New = new List<ApeMaterial>(); foreach( ApeMaterial m in Kw[b] ) { ApeMaterial q = Left.FirstOrDefault( z => Nm( z ) == Nm( m ) ); if( q == null ) { New = null; Console.WriteLine( "  {0}: {1} is not here", a.Name, Nm( m ) ); break; } Left.Remove( q ); New.Add( q ); } if( New != null ) { New.AddRange( Left ); Kong[a] = New; } }
					}
					var Goals = new List<Tuple<string, HashSet<int>, Func<List<int>, int>>>();
					foreach( var g in KindOrder.Materials( p, w ).GroupBy( a => a.Sg ) ) {
						ApeSegment cs = g.Key; XbMesh Mesh = w.Meshes[g.First().Vol]; var Parts = new List<Tuple<bool, float[][], Dictionary<int, float[][]>, Dictionary<int, float[][]>>>(); var Has = new HashSet<int>();
						foreach( ApeMaterial am in Kong[cs] ) {
							bool bTwo = am.Layers.Count > 0 && am.Layers[0].TwoSided != 0; int nT = (int)am.NumIndices / 3; List<int[]> Wh; bool bMine = Whence.TryGetValue( am, out Wh ) && nT > 0 && Enumerable.Range( 0, nT ).All( k => Wh[k][0] == nKind );
							Func<int, int[], float[][]> Cs = ( k, c3 ) => c3.Select( c => { Vec3 v = cs.Verts[(int)cs.Indices[(int)am.FirstIndex + k * 3 + c]].Pos; return new[] { v.X, v.Y, v.Z }; } ).ToArray(); int[] F3 = { 0, 1, 2 }, B3 = { 1, 0, 2 };
							if( !bMine ) { var L = Enumerable.Range( 0, nT ).SelectMany( k => Cs( k, F3 ) ).ToList(); if( bTwo ) L.AddRange( Enumerable.Range( 0, nT ).SelectMany( k => Cs( k, B3 ) ) ); Parts.Add( Tuple.Create( false, L.ToArray(), (Dictionary<int, float[][]>)null, (Dictionary<int, float[][]>)null ) ); continue; }
							var Fr = Enumerable.Range( 0, nT ).GroupBy( k => Wh[k][1] ).ToDictionary( q => q.Key, q => q.SelectMany( k => Cs( k, F3 ) ).ToArray() ); var Bk = bTwo ? Enumerable.Range( 0, nT ).GroupBy( k => Wh[k][1] ).ToDictionary( q => q.Key, q => q.SelectMany( k => Cs( k, B3 ) ).ToArray() ) : null;
							foreach( int i in Fr.Keys ) Has.Add( i ); Parts.Add( Tuple.Create( true, (float[][])null, Fr, Bk ) );
						}
						if( Has.Count == 0 ) continue; Vec3 vW = Mesh.Segs[0].Sphere.Pos; int nC = Parts.Sum( q => q.Item1 ? q.Item3.Values.Sum( v => v.Length ) + (q.Item4 == null ? 0 : q.Item4.Values.Sum( v => v.Length )) : q.Item2.Length ); float fR = IntelSse.Rcp( (float)nC );
						if( Environment.GetEnvironmentVariable( "W5_SEG" ) != null ) {
							float[][] C9 = JointOrder._SegCorners( cs, Kong[cs], m => cs.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ) ); float gx = 0, gy = 0, gz = 0; foreach( float[] q in C9 ) { gx = (float)(gx + q[0]); gy = (float)(gy + q[1]); gz = (float)(gz + q[2]); } float gR = IntelSse.Rcp( (float)C9.Length );
							Console.WriteLine( "  vol {0}: {1} corners, here {2}; {3:R} {4:R} {5:R} for {6:R} {7:R} {8:R}; materials {9}", g.First().Vol, C9.Length, nC, (float)(gx * gR), (float)(gy * gR), (float)(gz * gR), vW.X, vW.Y, vW.Z, string.Join( " ", Kong[cs].Select( m => m.Layers[0].Texnames[0] + ":" + m.NumIndices / 3 + (m.Layers[0].TwoSided != 0 ? "t" : "") + (((m.Flags | m.Commands.Flags) & 1) != 0 ? "u" : "") ) ) );
						}
						Goals.Add( Tuple.Create( "volume" + g.First().Vol, Has, (Func<List<int>, int>)(O0 => { var O = Enumerable.Range( 0, (int)Mine.NumIndices / 3 ).ToList(); for( int z1 = 0; z1 < Slots.Length; z1++ ) O[Slots[z1]] = O0[z1];		// (those in no list too: too thin to be drawn, they are in the sum)
							
							float x = 0, y = 0, z = 0; Action<float[][]> Add = v => { foreach( float[] q in v ) { x = (float)(x + q[0]); y = (float)(y + q[1]); z = (float)(z + q[2]); } };
							foreach( var q in Parts ) { if( !q.Item1 ) { Add( q.Item2 ); continue; } float[][] v; foreach( int i in O ) if( q.Item3.TryGetValue( i, out v ) ) Add( v ); if( q.Item4 != null ) foreach( int i in O ) if( q.Item4.TryGetValue( i, out v ) ) Add( v ); }
							return Math.Min( 1000000, Steps( (float)(x * fR), vW.X ) + Steps( (float)(y * fR), vW.Y ) + Steps( (float)(z * fR), vW.Z ) ); }) ) );
					}
					foreach( var g in Real.GroupBy( o => o.L.M ).Where( g => g.First().L.Mesh.Materials[g.Key.Compiled].Clusters.Count == g.Count() ) ) {
						// (a material's: its first list's faces, then its second's, each in the source's order; some have the middle of their box instead)
						One o0 = g.First(); XbMaterial Xm = o0.L.Mesh.Materials[g.Key.Compiled]; Vec3 vW = Xm.AveragePos; var Fc = g.OrderBy( o => Xm.Clusters.IndexOf( o.L.C ) ).Select( o => o.Of.ToDictionary( x => x.Key, x => x.Value.SelectMany( t => t ).Select( i => o.L.Mesh.GetVertex( o.L.C.VB, i ).Pos ).ToArray() ) ).ToList(); var AllV = Fc.SelectMany( h => h.Values ).SelectMany( v => v ).ToList();
						Func<float, float, float> Mid = ( lo, hi ) => (float)(lo + (float)((float)(hi - lo) * 0.5f)); if( vW.X == Mid( AllV.Min( v => v.X ), AllV.Max( v => v.X ) ) && vW.Y == Mid( AllV.Min( v => v.Y ), AllV.Max( v => v.Y ) ) && vW.Z == Mid( AllV.Min( v => v.Z ), AllV.Max( v => v.Z ) ) ) continue;
						Goals.Add( Tuple.Create( g.Key.Vol + "." + g.Key.Compiled, new HashSet<int>( Fc.SelectMany( h => h.Keys ) ), (Func<List<int>, int>)(O => { float x = 0, y = 0, z = 0; Vec3[] v; foreach( var h in Fc ) foreach( int i in O ) if( h.TryGetValue( i, out v ) ) foreach( Vec3 q in v ) { x = (float)(x + q.X); y = (float)(y + q.Y); z = (float)(z + q.Z); } float fN = (float)(1f / (float)AllV.Count); return Math.Min( 1000000, Steps( (float)(x * fN), vW.X ) + Steps( (float)(y * fN), vW.Y ) + Steps( (float)(z * fN), vW.Z ) ); }) ) );
					}
					Cur = new List<int>( Best ); var Off0 = Goals.Select( g => g.Item3( Cur ) ).ToList(); int nFarAway = int.Parse( Opt( "-far" ) ?? "3000" ); var Keep = Enumerable.Range( 0, Goals.Count ).Where( k => Off0[k] <= nFarAway && (Opt( "-goals" ) == null || Off0[k] == 0 || Opt( "-goals" ).Split( ',' ).Contains( Goals[k].Item1 )) ).ToList(); Goals = Keep.Select( k => Goals[k] ).ToList(); int[] anO = Keep.Select( k => Off0[k] ).ToArray();
					Console.WriteLine( "  goals: {0}", string.Join( " ", Goals.Select( ( g, k ) => g.Item1 + ":" + anO[k] ) ) ); if( asArgs.Contains( "-full" ) ) foreach( One o in Lists ) if( o.Ch != null ) o.Ch.bFull = true; var ExB = Lists.Where( o => o.Ch != null ).ToDictionary( o => o, o => o.Ch.Exact( Cur ) );		// (each volume's charts stay at least as right as they were)
					Console.WriteLine( "  charts off at first: {0}", string.Join( " ", ExB.Where( q => q.Value > 0 ).Select( q => q.Key.Name + ":" + q.Value ) ) ); int nSec = int.Parse( Opt( "-mend" ) ), nTry2 = 0, nWent = 0; var Hist = new Dictionary<string, int>(); var Clk = System.Diagnostics.Stopwatch.StartNew(); int nLeft = anO.Count( q => q > 0 );
					Func<int[]> Movable = () => Slots.Where( i => Goals.Where( ( g, k ) => anO[k] > 0 ).Any( g => g.Item2.Contains( i ) ) ).ToArray(); int[] anMv = Movable(); string sOnly = Opt( "-goals" ); JointOrder.KeyRun KrM = asArgs.Contains( "-keys" ) ? JointOrder.KeysOf( f, w, aWorld, nKind ) : null; Func<List<int>, List<int>> FullM = O => { var F = Enumerable.Range( 0, (int)Mine.NumIndices / 3 ).ToList(); for( int k = 0; k < Slots.Length; k++ ) F[Slots[k]] = O[k]; return F; }; int nKey0 = KrM == null ? 0 : KrM.Cost( FullM( Cur ) );
					while( nLeft > 0 && anMv.Length > 1 && Clk.ElapsedMilliseconds < nSec * 1000L ) {
						nTry2++; int nItem = anMv[Rnd.Next( anMv.Length )], a = Cur.IndexOf( nItem ), nLen = 1 + (Rnd.Next( 4 ) == 0 ? Rnd.Next( Math.Min( 60, Cur.Count / 2 ) ) : Rnd.Next( 3 ) == 0 ? Rnd.Next( 4 ) : 0); if( a + nLen > Cur.Count ) continue; int[] Run = Cur.GetRange( a, nLen ).ToArray(); var O = new List<int>( Cur ); O.RemoveRange( a, nLen ); int[] anB = new int[2]; Bounds( O, Run, anB ); if( anB[1] <= anB[0] ) continue;
						int b = anB[0] + Rnd.Next( anB[1] - anB[0] + 1 ); if( Rnd.Next( 2 ) == 0 ) b = Math.Max( anB[0], Math.Min( anB[1], a + Rnd.Next( 9 ) - 4 ) ); if( b == a ) continue; O.InsertRange( b, Run ); int nA = Math.Min( a, b ), nZ = Math.Max( a, b ) + nLen; int[] anN = null; bool bNo = false;
						for( int k = 0; k < Goals.Count && !bNo; k++ ) { if( anO[k] != 0 || !Run.Any( Goals[k].Item2.Contains ) ) continue; if( Goals[k].Item3( O ) != 0 ) bNo = true; }
						if( bNo ) continue; anN = (int[])anO.Clone(); for( int k = 0; k < Goals.Count; k++ ) if( anO[k] != 0 && Run.Any( Goals[k].Item2.Contains ) ) anN[k] = Goals[k].Item3( O );
						{ double f0 = anO.Sum( q => Math.Log( 1 + q, 2 ) ), f1 = anN.Sum( q => Math.Log( 1 + q, 2 ) ), fHeat = 0.15 + 0.7 * (1 - (Clk.ElapsedMilliseconds % 20000) / 20000.0); bool bCold = Clk.ElapsedMilliseconds % 20000 > 10000; if( bCold ? f1 > f0 || (f1 == f0 && Rnd.Next( 60 ) > 0) : f1 > f0 && Rnd.NextDouble() > Math.Exp( (f0 - f1) / fHeat ) ) continue; }		// (towards retail's sums, by turns hotter and cooler; the lists and charts asked last, they are slow)
						if( Run.SelectMany( x => In0[x] ).Distinct().OrderBy( o => o.Ch == null ? 0 : 1 ).Any( o => o.Ch != null ? o.Ch.Exact( O ) > ExB[o] : Ask( o, O ) != 0 ) || (KrM != null && KrM.Cost( FullM( O ) ) > nKey0) ) continue;
						
						Cur = O; anO = anN; nWent++; for( int k = 0; k < Goals.Count; k++ ) if( anO[k] != 0 ) { string q9 = Goals[k].Item1 + ":" + anO[k]; int n9; Hist.TryGetValue( q9, out n9 ); Hist[q9] = n9 + 1; } int nNow = anO.Count( q => q > 0 ); if( nNow < nLeft ) { nLeft = nNow; Best = new List<int>( Cur ); anMv = Movable(); Console.WriteLine( "  {0} s: {1} left: {2}", Clk.ElapsedMilliseconds / 1000, nLeft, string.Join( " ", Goals.Select( ( g, k ) => anO[k] > 0 ? g.Item1 : null ).Where( q => q != null ) ) ); Console.Out.Flush(); }
					}
					if( asArgs.Contains( "-drift" ) && nWent > 0 ) Best = new List<int>( Cur );		// (another order as good, for the next kind to start from)
					Console.WriteLine( "  steps off met on the way: {0}", string.Join( " ", Hist.OrderByDescending( q => q.Value ).Take( 14 ).Select( q => q.Key + "x" + q.Value ) ) ); Console.WriteLine( "  mended: {0} tries, {1} taken, {2} of {3} goals left", nTry2, nWent, nLeft, Goals.Count );
				}
				// (-sums: the materials' average positions, every corner added in the source's order in single floats: among the orders all the lists allow)
				if( nWalk > 0 && nBest == 0 ) {
					var Mats = Real.GroupBy( o => o.L.M ).Where( g => g.First().L.Mesh.Materials[g.Key.Compiled].Clusters.Count == g.Count() ).ToList(); Console.WriteLine( "  {0} compiled materials all in these lists", Mats.Count );
					var Faces = Mats.Select( g => g.SelectMany( o => o.Of.SelectMany( x => x.Value.Select( ( t, n ) => new { Item = x.Key, At = o.FromOf[x.Key][n], P = t.Select( i => o.L.Mesh.GetVertex( o.L.C.VB, i ).Pos ).ToArray() } ) ) ).GroupBy( x => x.Item ).ToDictionary( x => x.Key, x => x.OrderBy( y => y.At ).SelectMany( y => y.P ).ToArray() ) ).ToList();
					Func<float, float, int> Steps = ( a, b ) => Math.Abs( BitConverter.ToInt32( BitConverter.GetBytes( a ), 0 ) - BitConverter.ToInt32( BitConverter.GetBytes( b ), 0 ) );
					Func<int, List<int>, int> OffOf = ( m, O ) => { float x = 0, y = 0, z = 0; int n = 0; foreach( int i in O ) { Vec3[] v; if( !Faces[m].TryGetValue( i, out v ) ) continue; foreach( Vec3 q in v ) { x = (float)(x + q.X); y = (float)(y + q.Y); z = (float)(z + q.Z); n++; } } float fN = (float)(1f / (float)n); Vec3 w3 = Mats[m].First().L.Mesh.Materials[Mats[m].Key.Compiled].AveragePos; return Steps( (float)(x * fN), w3.X ) + Steps( (float)(y * fN), w3.Y ) + Steps( (float)(z * fN), w3.Z ); };
					Func<List<int>, int[]> Off = O => Enumerable.Range( 0, Mats.Count ).Select( m => OffOf( m, O ) ).ToArray();
					Cur = new List<int>( Best ); int[] anOff = Off( Cur ); int nLow = anOff.Sum(), nNowOff = nLow; Console.WriteLine( "  averages off by {0} steps: {1}", nLow, string.Join( " ", Enumerable.Range( 0, Mats.Count ).Select( m => KindOrder.KeyOf( Mats[m].First().L ) + ":" + anOff[m] ) ) );
					for( int m = 0; m < Mats.Count; m++ ) { var Seq = Cur.Where( Faces[m].ContainsKey ).SelectMany( i => Faces[m][i] ).ToList(); Vec3 w3 = Mats[m].First().L.Mesh.Materials[Mats[m].Key.Compiled].AveragePos; XbMaterial Xm = Mats[m].First().L.Mesh.Materials[Mats[m].Key.Compiled]; Console.WriteLine( "    {0}: {1} corners of {2}, about {3:F3} {4:F3} {5:F3}, stored {6:R}; seg {7}", KindOrder.KeyOf( Mats[m].First().L ), Seq.Count, 3 * Mats[m].Sum( o => o.L.Want.Count ), Seq.Average( v => v.X ), Seq.Average( v => v.Y ), Seq.Average( v => v.Z ), w3.X.ToString( "R" ) + " " + w3.Y.ToString( "R" ) + " " + w3.Z.ToString( "R" ), string.Join( ",", Xm.Clusters.Select( c => c.ListTriCount + "+" + c.Strips.Count ) ) ); }
					// (a sum off by far has pieces in it that no list shows, too thin to be drawn: its volume keeps the order it has, as every one right now does)
					var Hold = Enumerable.Range( 0, Mats.Count ).Where( m => anOff[m] == 0 || anOff[m] > 1000 ).ToList(); foreach( int m in Hold ) anOff[m] = 0; nLow = nNowOff = anOff.Sum();
					var Still = Lists.Where( o => !Mats.Where( ( g, m ) => !Hold.Contains( m ) ).Any( g => g.Contains( o ) ) ).ToList(); var Moves = Slots.Where( i => In0[i].Any( o => !Still.Contains( o ) ) ).ToArray();
					var Seq0 = Still.ToDictionary( o => o, o => Cur.Where( o.Of.ContainsKey ).ToList() ); Console.WriteLine( "  {0} averages to mend, off by {1} steps, {2} items in them", Mats.Count - Hold.Count, nLow, Moves.Length );
					long nHeld = 0; int nTry = 0; bool bExactSum = asArgs.Contains( "-exsum" ) && Lists.Where( o => o.Ch != null ).All( o => o.Ch.Exact( Cur ) == 0 );
					for( ; nTry < nWalk && nLow > 0; nTry++ ) {
						int nItem = Moves[Rnd.Next( Moves.Length )], a = Cur.IndexOf( nItem ), nLen = 1 + (Rnd.Next( 3 ) == 0 ? Rnd.Next( 4 ) : 0); if( a + nLen > Cur.Count ) continue;
						int[] Run = Cur.GetRange( a, nLen ).ToArray(); var O = new List<int>( Cur ); O.RemoveRange( a, nLen ); int[] anB = new int[2]; Bounds( O, Run, anB ); if( anB[1] < anB[0] ) continue; int b = anB[0] + Rnd.Next( anB[1] - anB[0] + 1 ); if( b == a ) continue; O.InsertRange( b, Run );
						int n = Off( O ).Where( ( q, m ) => !Hold.Contains( m ) ).Sum(); if( n > nNowOff + (nTry % 1500 < 200 ? 1000000 : Rnd.Next( 20 ) == 0 ? 12 : 3) ) continue;
						if( Run.SelectMany( x => In0[x] ).Distinct().OrderBy( o => o.Ch == null ? 0 : 1 ).Any( o => o.Ch == null && Still.Contains( o ) ? !O.Where( o.Of.ContainsKey ).SequenceEqual( Seq0[o] ) : o.Ch != null && bExactSum ? o.Ch.Exact( O ) != 0 : Ask( o, O ) != 0 ) ) continue;
						nHeld++; Cur = O; nNowOff = n; if( n < nLow ) { nLow = n; Best = new List<int>( O ); }
					}
					Console.WriteLine( "  {0} orders tried, {1} right in every list; averages now off by {2} steps", nTry, nHeld, nLow );
				}
				foreach( var kv in AltAt ) if( kv.Value != 0 ) { int r; Turn.TryGetValue( kv.Key, out r ); Turn[kv.Key] = (r + Alts[kv.Key][kv.Value].Item1 - Alts[kv.Key][0].Item1 + 3) % 3; }
				foreach( One o in Lists ) o.Cost = Ask( o, Best );
				Console.WriteLine( "  cost {0}: {1}; right: {2} of {3} lists", nBest, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ), Real.Count( o => KindOrder.Right( o.L, Best.Where( o.Of.ContainsKey ).SelectMany( x => o.Of[x] ).ToList() ) ), Real.Count );
				// (-diag: a list that is not right: what the stripper makes of the order against the compiled one, by item)
				if( asArgs.Contains( "-diag" ) ) foreach( One o in Real ) {
					var It = new List<int>(); var P = new List<int[]>(); foreach( int i in Best.Where( o.Of.ContainsKey ) ) foreach( int[] t in o.Of[i] ) { It.Add( i ); P.Add( t ); } if( KindOrder.Right( o.L, P ) ) continue;
					Console.WriteLine( "  diag {0}: {1} triangles, list {2}, strips {3}", KindOrder.KeyOf( o.L ), P.Count, o.nList, o.T.Count ); { var Bn = Decompile._CollByFace( o.L.Mesh, o.L.C.VB ); var Hl = new HashSet<ulong>( o.L.Want.Take( o.nList ).Select( _K ) ); Console.WriteLine( "    no collision, in strips: {0}", string.Join( " ", Enumerable.Range( 0, P.Count ).Where( q => !Bn.ContainsKey( Decompile._RotKey( P[q][0], P[q][1], P[q][2] ) ) && !Hl.Contains( _K( P[q] ) ) ).Select( q => It[q] + "/" + q ) ) ); Console.WriteLine( "    more than one collision triangle: {0}", string.Join( " ", Enumerable.Range( 0, P.Count ).Where( q => { List<XbCollTri> h9; return Bn.TryGetValue( Decompile._RotKey( P[q][0], P[q][1], P[q][2] ), out h9 ) && h9.Count > 1; } ).Select( q => It[q] + "/" + q ) ) ); } Func<int[], string> Nm = t => { int k = P.FindIndex( x => _K( x ) == _K( t ) ); return k < 0 ? "?" : It[k] + "/" + k + (P[k][0] == t[0] ? "" : "r"); }; if( !Decompile._SegCollOrderOk( o.L.Mesh, o.L.C, P ) ) Console.WriteLine( "    collision order wrong" ); if( o.T.Count >= 0 && asArgs.Contains( "-packets" ) ) { var Bq = Decompile._CollByFace( o.L.Mesh, o.L.C.VB ); var Pk9 = new SortedDictionary<long, SortedDictionary<int, string>>(); var Used9 = new Dictionary<string, int>(); for( int q = 0; q < P.Count; q++ ) { string k9 = Decompile._RotKey( P[q][0], P[q][1], P[q][2] ); List<XbCollTri> h9; int u9; if( !Bq.TryGetValue( k9, out h9 ) ) continue; Used9.TryGetValue( k9, out u9 ); Used9[k9] = u9 + 1; if( u9 >= h9.Count ) continue; long pk9 = ((long)h9[u9].Tree << 40) | ((long)h9[u9].Node << 16) | (uint)h9[u9].Packet; SortedDictionary<int, string> d9; if( !Pk9.TryGetValue( pk9, out d9 ) ) Pk9[pk9] = d9 = new SortedDictionary<int, string>(); d9[h9[u9].Order] = It[q] + "/" + q + (h9.Count > 1 ? "*" : "") + (h9[u9].Idx[0] == P[q][0] ? "" : "r"); } foreach( var kv in Pk9 ) Console.WriteLine( "    packet {0:x}: {1}", kv.Key, string.Join( " ", kv.Value.Values ) ); }
					{ int nNew = -1; var Seen = new HashSet<int>(); for( int q = 0; q < P.Count; q++ ) foreach( int i in P[q] ) if( i >= o.nLo && Seen.Add( i ) ) { if( i < nNew ) Console.WriteLine( "    vertex {0} after {1} at {2}/{3} ({4}){5} {6}", i, nNew, It[q], q, string.Join( ",", P[q] ), Decompile._CollByFace( o.L.Mesh, o.L.C.VB ).ContainsKey( Decompile._RotKey( P[q][0], P[q][1], P[q][2] ) ) ? "" : " no collision", string.Join( " ", P[q].Select( z => o.L.Mesh.GetVertex( o.L.C.VB, z ).Pos.ToString() ) ) ); nNew = i; } }
					if( P.Count < 12 ) { Console.WriteLine( "    want {0}", string.Join( " ", o.L.Want.Select( Nm ) ) ); continue; }
					o.Run.Do( P, false ); int[] Ol = o.Run.Sim.OutList.ToArray(); if( !Enumerable.Range( 0, Math.Min( Ol.Length, o.nList ) ).All( q => P[Ol[q]].SequenceEqual( o.L.Want[q] ) ) || Ol.Length != o.nList ) { Console.WriteLine( "    list want {0}", string.Join( " ", o.L.Want.Take( o.nList ).Select( Nm ) ) ); Console.WriteLine( "    list ours {0}", string.Join( " ", Ol.Select( q => It[q] + "/" + q ) ) ); }
					foreach( int[] t in o.L.Want.Take( o.nList ) ) { int k = P.FindIndex( x => _K( x ) == _K( t ) ); if( k < 0 || P[k][0] == t[0] ) continue; Dictionary<string, List<XbCollTri>> Bf = Decompile._CollByFace( o.L.Mesh, o.L.C.VB ); List<XbCollTri> h; Bf.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h );
						Console.WriteLine( "    {0}/{1}: list {2}; ours {3}; collision {4}; {5}", It[k], k, string.Join( ",", t ), string.Join( ",", P[k] ), h == null ? "none" : string.Join( " ", h.Select( c => string.Join( ",", c.Idx ) ) ), string.Join( " ", t.Select( i => o.L.Mesh.GetVertex( o.L.C.VB, i ).Pos.ToString() ) ) ); }
					Func<int[], string> St = z => string.Join( ",", Enumerable.Range( 0, z.Length - 2 ).Select( q => (q & 1) == 0 ? new[] { z[q], z[q + 1], z[q + 2] } : new[] { z[q + 1], z[q], z[q + 2] } ).Select( Nm ) );
					var Os = o.Run.Sim.OutStrips.ToList(); for( int q = 0; q < Math.Max( Os.Count, o.T.Count ); q++ ) if( q >= Os.Count || q >= o.T.Count || !Os[q].SequenceEqual( o.T[q] ) ) Console.WriteLine( "    strip {0} want {1} | ours {2}", q, q < o.T.Count ? St( o.T[q] ) : "-", q < Os.Count ? St( Os[q] ) : "-" );
				}
				if( Opt( "-order" ) != null ) File.WriteAllLines( Opt( "-order" ), Best.Select( x => { int r; Turn.TryGetValue( x, out r ); return x + "\t" + r; } ) );
				else WalkLists.PutItems( Path.Combine( asArgs[3], sWorld + ".txt" ), Path.Combine( asArgs[4], sWorld + ".txt" ), f, nKind, Slots, Best.Select( x => { int r; Turn.TryGetValue( x, out r ); return new[] { x, r }; } ).ToList() );
			}
			return 0;
		}
	}
}
