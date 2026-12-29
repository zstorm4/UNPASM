//////////////////////////////////////////////////////////////////////////////////////
// WalkJoinC.cs - walkjoin as W4 left it (we03, we10, we11, we15): grown apart from WalkJoin.cs after 12/24 12:20; kept whole beside it
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/24/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class WalkJoinC {
		class One {
			public KindOrder.ListIn L; public Dictionary<int, List<int[]>> Of = new Dictionary<int, List<int[]>>(); public ListRun Run; public List<int[]> T; public int nList, nLo; public Dictionary<ulong, int> Face = new Dictionary<ulong, int>();
			public JointOrder.ChartVol Ch; public string Name { get { return Ch != null ? "charts" + Ch.Vol : KindOrder.KeyOf( L ); } }
			public int Cost; public Dictionary<int, List<int>> FromOf = new Dictionary<int, List<int>>();
		}
		static ulong _K( int[] f ) { int k = f[0] <= f[1] && f[0] <= f[2] ? 0 : f[1] <= f[2] ? 1 : 2; return ((ulong)(uint)f[k] << 42) | ((ulong)(uint)f[(k + 1) % 3] << 21) | (uint)f[(k + 2) % 3]; }

		// How far an order is from the compiled list: neighbours in the list that are none, strips that are not there or not next to the one before,
		// vertices first used too late, collision packets out of order...
		static int _Cost( One o, List<int[]> P ) {
			int n = 0, nLast = -1, nNew = -1;
			// (under 12: never stripped, the order itself)
			if( P.Count < 12 ) { foreach( int[] t in P ) { int id = o.L.Want.FindIndex( x => _K( x ) == _K( t ) ); if( id != nLast + 1 ) n++; if( id >= 0 && o.L.Want[id][0] != t[0] ) n++; nLast = id; } return n; }
			if( !o.Run.Do( P, false ) ) return 1000;
			foreach( int i in o.Run.Sim.OutList ) { int id; if( !o.Face.TryGetValue( _K( P[i] ), out id ) ) id = -9; if( id != nLast + 1 ) n++; nLast = id; }
			n += Math.Abs( o.Run.Sim.OutList.Count - o.nList );
			int nAt = -1;
			foreach( int[] s in o.Run.Sim.OutStrips ) { int k = o.T.FindIndex( t => t.SequenceEqual( s ) ); if( k < 0 ) n += 3; else if( k != nAt + 1 ) n++; if( k >= 0 ) nAt = k; }
			n += 3 * Math.Abs( o.Run.Sim.OutStrips.Count - o.T.Count );
			var Seen = new HashSet<int>();
			foreach( int[] t in P ) foreach( int i in t ) if( i >= o.nLo && Seen.Add( i ) ) { if( i < nNew ) n++; nNew = i; }
			if( !Decompile._SegCollOrderOk( o.L.Mesh, o.L.C, P ) ) n++;
			return n;
		}

		// One kind made ready for another to work on (walksums): its items, the lists and charts that ask for their order, the links...
		public class Ctx { public Func<List<int>, string> Say; public Func<List<int>, int> Cost; public Dictionary<int, HashSet<int>> After; public Tied Tie; public int Kind; public int[] Slots; public List<int> Cur; public Action<List<int>, int[], int[]> Bounds; public Func<List<int>, int[], bool> Right; public string Off; public bool Turned; public Dictionary<Tuple<int, int>, string> Why; }
		// A kind made of copies of the same objects (x\cls: py\cls.py): one order a class, every copy in it, the copies one after the other...
		public class Tied {
			public class Cls { public int[][] Copy; public bool[,] Lk; public List<int> Pi; public int N; }
			public List<Cls> C = new List<Cls>(); public List<int[]> Block = new List<int[]>(); public HashSet<int> Slots;
			public List<int> Build() { var O = new List<int>(); foreach( int[] b in Block ) foreach( int i in C[b[0]].Pi ) { int z = C[b[0]].Copy[b[1]][i]; if( Slots.Contains( z ) ) O.Add( z ); } return O; }
			// (a run of the class's own order to another place its links let it have; null where there is none)
			public List<int> Move( Cls c, Random Rnd, int nFar ) {
				int a = Rnd.Next( c.N ), nLen = Rnd.Next( 3 ) == 0 ? 1 + Rnd.Next( 6 ) : 1; if( a + nLen > c.N ) return null; var P = new List<int>( c.Pi ); List<int> Run = P.GetRange( a, nLen ); P.RemoveRange( a, nLen ); int lo = a, hi = a;
				while( lo > 0 && a - lo < nFar && !Run.Any( r => c.Lk[P[lo - 1], r] ) ) lo--; while( hi < P.Count && hi - a < nFar && !Run.Any( r => c.Lk[r, P[hi]] ) ) hi++; if( hi == lo ) return null; int b = lo + Rnd.Next( hi - lo + 1 ); if( b == a ) return null; P.InsertRange( b, Run ); return P;
			}
			public static Tied Of( Ctx x, List<int[][]> Rows, Action<string> Tell ) {
				var T = new Tied { Slots = new HashSet<int>( x.Slots ) }; var At = new Dictionary<int, int>(); for( int k = 0; k < x.Cur.Count; k++ ) At[x.Cur[k]] = k; Func<int, int> Pos = z => { int k; return At.TryGetValue( z, out k ) ? k : 0; };
				foreach( int[][] R in Rows ) {
					var c = new Cls { Copy = R, N = R[0].Length }; c.Lk = new bool[c.N, c.N]; int nBoth = 0;
					foreach( int[] m in R ) { var Ix = new Dictionary<int, int>(); for( int i = 0; i < c.N; i++ ) Ix[m[i]] = i; foreach( int z in m ) { HashSet<int> h; if( x.After == null || !x.After.TryGetValue( z, out h ) ) continue; foreach( int q in h ) { int j; if( Ix.TryGetValue( q, out j ) ) c.Lk[Ix[z], j] = true; } } }
					for( int i = 0; i < c.N; i++ ) for( int j = 0; j < i; j++ ) if( c.Lk[i, j] && c.Lk[j, i] ) { nBoth++; c.Lk[i, j] = c.Lk[j, i] = false; }
					double[] Me = Enumerable.Range( 0, c.N ).Select( i => R.Average( m => { int n0 = m.Min( z => Pos( z ) ); return (double)(Pos( m[i] ) - n0); } ) ).ToArray(); if( R.Length > 1 ) { var Lead = R[0]; Me = Enumerable.Range( 0, c.N ).Select( i => (double)Pos( Lead[i] ) ).ToArray(); }
					c.Pi = new List<int>(); var Left = Enumerable.Range( 0, c.N ).OrderBy( i => Me[i] ).ToList(); while( Left.Count > 0 ) { int k = Left.FindIndex( i => !Left.Any( j => j != i && c.Lk[j, i] ) ); if( k < 0 ) k = 0; c.Pi.Add( Left[k] ); Left.RemoveAt( k ); }
					for( int m = 0; m < R.Length; m++ ) T.Block.Add( new[] { T.C.Count, m } ); T.C.Add( c ); if( nBoth > 0 ) Tell( "    " + nBoth + " links both ways in a class of " + c.N );
				}
				T.Block = T.Block.OrderBy( b => T.C[b[0]].Copy[b[1]].Average( z => (double)Pos( z ) ) ).ToList(); return T;
			}
		}
		public class Kept { public XbWorld W; public ApeFile F, P; public Dictionary<ApeMaterial, List<int[]>> Whence; }
		static Dictionary<Tuple<int, int>, string> LastWhy; public static Kept s_Kept; static Action<Ctx> Hook;
		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = s => { int i = Array.IndexOf( asArgs, s ); return i > 0 ? asArgs[i + 1] : null; };
			bool bAll = asArgs.Contains( "-all" ); int nRuns = int.Parse( Opt( "-runs" ) ?? "0" ), nSeed = int.Parse( Opt( "-seed" ) ?? "1" ); string sWorld = asArgs[5].ToLowerInvariant(); int nKind = int.Parse( asArgs[6] ); Directory.CreateDirectory( asArgs[4] );
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && x.Base.ToLowerInvariant() == sWorld ); XbWorld w; ApeFile f, p; Dictionary<ApeMaterial, List<int[]>> Whence;
				if( Hook != null && s_Kept != null ) { w = s_Kept.W; f = s_Kept.F; p = s_Kept.P; Whence = s_Kept.Whence; }
				else { w = XbWorld.Read( M, e ); f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[2], sWorld + ".wld" ) ) ); Whence = new Dictionary<ApeMaterial, List<int[]>>(); KindOrder.Both.Clear(); WalkLists.Tag( f ); p = WalkLists.Cut( f, M.Read( e ), KindOrder.Both, Whence ); if( Hook != null ) s_Kept = new Kept { W = w, F = f, P = p, Whence = Whence }; }
				ApeMaterial Mine = f.Segments.SelectMany( s => s.Materials ).ElementAt( nKind ); ApeSegment sg = f.Segments.First( s => s.Materials.Contains( Mine ) );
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
						List<int[]> In = KindOrder.CornersOf( L, L.In );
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
				var Two = new List<KindOrder.ListIn>();
				foreach( KindOrder.ListIn L in KindOrder.Lists( p, w ) ) {
					if( L.In.Count != L.Want.Count || !Enumerable.Range( 0, L.In.Count ).All( k => Whence[L.FromM[k].M][L.From[k]][0] == nKind ) || KindOrder.Both.Contains( L.M.M ) ) { if( L.In.Count == L.Want.Count && KindOrder.Both.Contains( L.M.M ) && Enumerable.Range( 0, L.In.Count ).All( k => Whence[L.FromM[k].M][L.From[k]][0] == nKind ) ) Two.Add( L ); else if( Enumerable.Range( 0, L.In.Count ).Any( k => Whence[L.FromM[k].M][L.From[k]][0] == nKind ) ) Console.WriteLine( "  {0}: of two kinds, two-sided or not whole: not asked", KindOrder.KeyOf( L ) ); continue; }
					var o = new One { L = L, nList = L.C.ListTriCount, nLo = KindOrder.LoOf( L ) }; ushort[] anIB = L.Mesh.IBs[L.C.IB]; List<int[]> In = KindOrder.CornersOf( L, L.In );
					o.T = L.C.Strips.Select( s => Enumerable.Range( s.Start, s.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList(); for( int k = 0; k < o.nList; k++ ) o.Face[_K( L.Want[k] )] = k;
					for( int k = 0; k < L.In.Count; k++ ) {
						int[] x = Whence[L.FromM[k].M][L.From[k]]; List<int[]> h; if( !o.Of.TryGetValue( x[1], out h ) ) { o.Of[x[1]] = h = new List<int[]>(); o.FromOf[x[1]] = new List<int>(); } o.FromOf[x[1]].Add( L.From[k] );
						if( x[3] == 1 ) { h.Add( In[k] ); Turn[x[1]] = Array.IndexOf( L.In[k], In[k][0] ); } else h.Add( L.In[k] );
					}
					o.Run = ListRun.Fresh( L.Want.ToArray(), o.nList, o.T ); Lists.Add( o );
				}
				// (a two-sided material is never stripped: each list is its fronts and then its backs, each in the source's order)
				var TwoLinks = new List<int[]>(); var TwoItems = new HashSet<int>();
				if( asArgs.Contains( "-charts" ) ) foreach( KindOrder.ListIn L in Two ) {
					var At2 = new Dictionary<ulong, Queue<int>>(); for( int k = 0; k < L.In.Count; k++ ) { Queue<int> q; if( !At2.TryGetValue( _K( L.In[k] ), out q ) ) At2[_K( L.In[k] )] = q = new Queue<int>(); q.Enqueue( k ); }
					int[] anLast = { -1, -1 }; int nBad = 0;
					foreach( int[] t in L.Want ) { Queue<int> q; if( !At2.TryGetValue( _K( t ), out q ) || q.Count == 0 ) { nBad++; continue; } int k = q.Dequeue(); int[] h = Whence[L.FromM[k].M][L.From[k]]; int b = L.Back[k] || h[2] == 1 ? 1 : 0; TwoItems.Add( h[1] ); if( anLast[b] >= 0 && anLast[b] != h[1] ) TwoLinks.Add( new[] { anLast[b], h[1] } ); anLast[b] = h[1]; }
					if( Environment.GetEnvironmentVariable( "W3_TWO" ) == KindOrder.KeyOf( L ) ) foreach( int[] t in L.Want ) { int k = Enumerable.Range( 0, L.In.Count ).First( z => _K( L.In[z] ) == _K( t ) ); int[] h = Whence[L.FromM[k].M][L.From[k]]; Console.WriteLine( "    item {0} {1} retail {2} ours {3}", h[1], L.Back[k] || h[2] == 1 ? "back" : "front", string.Join( ",", t.Select( i => { Vec3 v = L.Mesh.GetVertex( L.C.VB, i ).Pos; return i + "=" + v.X.ToString( "F1" ) + " " + v.Y.ToString( "F1" ) + " " + v.Z.ToString( "F1" ); } ) ), string.Join( ",", L.In[k] ) ); }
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
				int nWalk = int.Parse( Opt( "-sums" ) ?? "0" ); if( Hook == null ) if( Free.Count == 0 || (nCur == 0 && nWalk == 0 && TwoLinks.Count == 0 && Opt( "-exact" ) == null && Opt( "-dump" ) == null && Opt( "-chain" ) == null) ) return 0;
				// (-glue <file>: pairs, "first second known": quads, whose two triangles the art has one after the other)
				var Glue = new Dictionary<int, int>(); var Flip = new List<int[]>(); if( Opt( "-glue" ) != null ) foreach( string sP in File.ReadAllLines( Opt( "-glue" ) ) ) { int[] q = sP.Split( ' ' ).Select( int.Parse ).ToArray(); Glue[q[0]] = q[1]; Glue[q[1]] = q[0]; if( q[2] == 0 ) Flip.Add( q ); }
				// (-links: what the lists say for certain of one item before another: a face that alone can bring a vertex in stands before every face with a
				// later one, and a collision packet has its faces in their order.  The order now, moved no more than those ask)
				Dictionary<int, HashSet<int>> After = null, Before = null; int nWas = nCur;
				if( asArgs.Contains( "-links" ) ) {
					After = Slots.ToDictionary( x => x, x => new HashSet<int>() ); int nHard = 0; var Why = LastWhy = new Dictionary<Tuple<int, int>, string>(); Action<int, int, string> Link = ( a, b, sWhy ) => { if( a != b && After[a].Add( b ) ) { nHard++; Why[Tuple.Create( a, b )] = sWhy; } };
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
						foreach( var P in KindOrder.PacketsOf( o.L, Faces.Select( x => x.T ).ToList() ) ) for( int k = 1; k < P.Count; k++ ) Link( Faces[P[k - 1]].Item, Faces[P[k]].Item, "packet " + o.Name );
					}
					if( Opt( "-dump" ) != null ) File.WriteAllLines( Opt( "-dump" ), After.SelectMany( kv => kv.Value.Select( b => kv.Key + " " + b ) ) );
					// (-chain <file>: rows of items known to stand in this order, the sibling's)
					if( Opt( "-chain" ) != null ) { int nOdd = 0; foreach( string sRow in File.ReadAllLines( Opt( "-chain" ) ) ) { int[] q = sRow.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ).Where( After.ContainsKey ).ToArray(); for( int k = 1; k < q.Length; k++ ) if( After[q[k]].Contains( q[k - 1] ) ) nOdd++; else Link( q[k - 1], q[k], "chain" ); } Console.WriteLine( "  chains: {0} pairs the lists say otherwise", nOdd ); }
					// (-lord <file>: a list's items in an order found otherwise: what it costs, and the links it goes against)
					if( Opt( "-lord" ) != null ) {
						int[] L0 = File.ReadAllText( Opt( "-lord" ) ).Split( new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ).Distinct().ToArray(); var Put = Cur.ToList(); int[] P0 = L0.Select( x => Cur.IndexOf( x ) ).OrderBy( x => x ).ToArray(); for( int k = 0; k < P0.Length; k++ ) Put[P0[k]] = L0[k];
						Console.WriteLine( "  as told: {0}", string.Join( " ", Lists.Select( o => new { o.Name, C = Ask( o, Put ) } ).Where( o => o.C > 0 ).Select( o => o.Name + ":" + o.C ) ) ); int nAgain = 0;
						for( int i = 0; i < L0.Length; i++ ) for( int j = i + 1; j < L0.Length; j++ ) if( After[L0[j]].Contains( L0[i] ) && nAgain++ < 2000 ) Console.WriteLine( "    against {0} before {1} ({2})", L0[j], L0[i], Why[Tuple.Create( L0[j], L0[i] )] ); Console.WriteLine( "  {0} links against it", nAgain ); if( Environment.GetEnvironmentVariable( "W3_START" ) == null ) return 0; Cur = Put; foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nWas = nCur = Lists.Sum( o => o.Cost );
					}
					var In = Slots.ToDictionary( x => x, x => 0 ); foreach( var kv in After ) foreach( int b in kv.Value ) In[b]++;
					var Left = Cur.ToList(); var O = new List<int>(); int nBroken = 0, nAnyway = 0; var Vols = Lists.Where( z => z.Ch != null ).Select( z => z.Ch ).ToList(); foreach( var v in Vols ) v.Start();
					// (and no list's vertices first used out of their numbers' order)
					var Next = Real.ToDictionary( o => o, o => o.nLo ); Func<int, bool, bool> NewOk = ( y, bDo ) => { bool bOk = true; foreach( One o in In0[y] ) { if( o.Ch != null ) continue; int n = Next[o]; foreach( int[] t in o.Of[y] ) foreach( int i in t ) { if( i == n ) n++; else if( i > n ) { bOk = false; if( bDo ) n = i + 1; } } if( bDo ) Next[o] = n; } return bOk; };
					while( Left.Count > 0 ) { int x = -1, nMate; if( O.Count > 0 && Glue.TryGetValue( O[O.Count - 1], out nMate ) ) { x = Left.IndexOf( nMate ); if( x >= 0 && In[nMate] != 0 ) x = -1; } if( x < 0 ) x = Left.FindIndex( y => In[y] == 0 && Vols.All( v => v.May( y ) ) && NewOk( y, false ) ); if( x < 0 ) { x = Left.FindIndex( y => In[y] == 0 ); nAnyway++; } if( x < 0 ) { nBroken++; x = Enumerable.Range( 0, Left.Count ).OrderBy( y => In[Left[y]] ).ThenBy( y => y ).First(); } int a = Left[x]; Left.RemoveAt( x ); O.Add( a ); foreach( var v in Vols ) v.Do( a ); NewOk( a, true ); foreach( int b in After[a] ) if( Left.Contains( b ) ) In[b]--; }
					nWas = nCur; foreach( One o in Lists ) o.Cost = Ask( o, O ); int nThen = Lists.Sum( o => o.Cost );
					Console.WriteLine( "  {0} items laid where their chart or their vertices do not fit", nAnyway ); Console.WriteLine( "  {0} links, {1} against each other; the order they ask for: cost {2} (was {3}): {4}", nHard, nBroken, nThen, nWas, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ) ) );
					bool bHeld = true; { var PosOf = new Dictionary<int, int>(); for( int k = 0; k < Cur.Count; k++ ) PosOf[Cur[k]] = k; foreach( var kv in After ) foreach( int b in kv.Value ) if( PosOf[kv.Key] > PosOf[b] ) { bHeld = false; break; } }
					if( !asArgs.Contains( "-take" ) && nWas > 0 && (nThen > nWas || Environment.GetEnvironmentVariable( "W3_START" ) != null) && bHeld ) { foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nThen = nWas; Console.WriteLine( "  (the order it had holds them all, and is the better)" ); } else if( nWas > 0 || TwoLinks.Count > 0 || asArgs.Contains( "-take" ) ) { Cur = O; nCur = nThen; } else foreach( One o in Lists ) o.Cost = 0;
					Before = Slots.ToDictionary( x => x, x => new HashSet<int>() ); foreach( var kv in After ) foreach( int b in kv.Value ) Before[b].Add( kv.Key );
				}
				// (where a run may stand among the others, by the links)
				Action<List<int>, int[], int[]> Bounds = ( Rest, Run, an ) => { an[0] = 0; an[1] = Rest.Count; if( After == null ) return; var A = new HashSet<int>( Run.SelectMany( x => Before[x] ) ); var B = new HashSet<int>( Run.SelectMany( x => After[x] ) ); for( int k = 0; k < Rest.Count; k++ ) { if( A.Contains( Rest[k] ) ) an[0] = k + 1; if( an[1] == Rest.Count && B.Contains( Rest[k] ) ) an[1] = k; } };
				Func<int[], bool> Turns = Run => { if( After == null ) return true; for( int a = 0; a < Run.Length; a++ ) for( int b = a + 1; b < Run.Length; b++ ) if( After[Run[a]].Contains( Run[b] ) ) return false; return true; };
				if( Hook != null ) {
					foreach( One o in Lists ) o.Cost = Ask( o, Cur ); var Ex = Lists.Where( o => o.Ch != null ).Select( o => o.Ch ).ToList();
					JointOrder.KeyRun Kh = JointOrder.KeysOf( f, w, aWorld, nKind ); int[] anAll0 = Enumerable.Range( 0, (int)Mine.NumIndices / 3 ).ToArray(); Func<List<int>, List<int>> FullOf = O => { var F = anAll0.ToList(); for( int k = 0; k < Slots.Length; k++ ) F[Slots[k]] = O[k]; return F; }; bool bKr = Kh.Want.Count > 0 && Kh.Cost( FullOf( Cur ) ) == 0;
					// (an order may stand when every list its moved items are in comes out right and every volume's charts lie where retail has them)
					Hook( new Ctx { Kind = nKind, Slots = Slots, Cur = Cur, Bounds = Bounds, Turned = Turn.Values.Any( r => r > 0 ), Off = (Kh.Cost( FullOf( Cur ) ) != 0 ? "keys " : "") + string.Join( " ", Kh.No ) + string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => o.Name + ":" + o.Cost ).Concat( Ex.Where( v => v.Exact( Cur ) > 0 ).Select( v => "page" + v.Vol + ":" + v.Exact( Cur ) ) ) ),
						After = After, Say = O => string.Join( " ", Lists.Select( o => new { o.Name, C = o.Ch != null ? o.Ch.Exact( O ) : Ask( o, O ) } ).Where( o => o.C > 0 ).Select( o => o.Name + ":" + o.C ) ), Cost = O => Lists.Sum( o => o.Ch != null ? Math.Min( 20, o.Ch.Exact( O ) ) : Ask( o, O ) ) + (Kh.Want.Count > 0 ? Math.Min( 40, Kh.Cost( FullOf( O ) ) ) : 0),
						Right = ( O, Items ) => { if( bKr && Kh.Cost( FullOf( O ) ) != 0 ) return false; foreach( One o in Items.SelectMany( z => In0[z] ).Distinct().OrderBy( o => o.Ch == null ? 0 : 1 ) ) if( o.Ch == null ? Ask( o, O ) != 0 : o.Ch.Exact( O ) != 0 ) return false; return true; } } ); return 0;
				}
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
				var Rnd = new Random( nSeed ); List<int> Best = new List<int>( Cur ); int nBest = nCur; var FreeSet = new HashSet<int>( Free );
				// (first each free item, and each run of them, at every place in turn, the best taken, until none helps; then again from a shaken order)
				int nHope = int.MaxValue; Func<List<int>, int[], int> With = ( O, Items ) => { int n = nCur; foreach( One o in Items.SelectMany( x => In0[x] ).Distinct().OrderByDescending( o => o.Cost ) ) { if( o.Cost == 0 && n >= nHope ) return n; n += Ask( o, O ) - o.Cost; } return n; };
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
					for( int n = 0; n < nRuns && nBest > 0; n++ ) {
						double fHeat = fTop * (1.0 - (double)(n % nQ) / nQ) + 0.15; if( n % nQ == 0 && n > 0 ) { Cur = new List<int>( Best ); foreach( var kv in AltBest ) SetAlt( kv.Key, kv.Value ); foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = nBest; Wrong = Lists.Where( o => o.Cost > 0 ).ToList(); }
						if( n % 200 == 0 ) { Wrong = Lists.Where( o => o.Cost > 0 ).ToList(); if( Wrong.Count == 0 ) break; }
						if( Alts.Count > 0 && Rnd.Next( 6 ) == 0 ) {
							int[] Zs = Alts.Keys.Where( z => In0.ContainsKey( z ) && In0[z].Any( o => o.Cost > 0 ) ).ToArray(); if( Zs.Length == 0 ) continue; int z0 = Zs[Rnd.Next( Zs.Length )], kW = AltAt[z0]; SetAlt( z0, (kW + 1 + Rnd.Next( Alts[z0].Count - 1 )) % Alts[z0].Count ); int[] anZ = In0[z0].Select( o => Ask( o, Cur ) ).ToArray(); int nZ = nCur + anZ.Sum() - In0[z0].Sum( o => o.Cost );
							if( nZ > nCur - fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) { SetAlt( z0, kW ); continue; } for( int k = 0; k < anZ.Length; k++ ) In0[z0][k].Cost = anZ[k]; nCur = nZ; nTook++; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); } continue;
						}
						One Of = Wrong[Rnd.Next( Wrong.Count )]; int nItem = Of.Of.Keys.ElementAt( Rnd.Next( Of.Of.Count ) ), a = Cur.IndexOf( nItem ), nLen = 1; if( Rnd.Next( 2 ) == 0 ) nLen = 1 + Rnd.Next( Rnd.Next( 4 ) == 0 ? 30 : 5 ); if( a + nLen > Cur.Count ) continue;
						if( Flip.Count > 0 && Rnd.Next( 12 ) == 0 ) {
							int[] f2 = Flip[Rnd.Next( Flip.Count )]; int pa = Cur.IndexOf( f2[0] ), pb = Cur.IndexOf( f2[1] ); if( pa < 0 || pb < 0 || Math.Abs( pa - pb ) != 1 ) continue; var Of2 = new List<int>( Cur ); Of2[pa] = f2[1]; Of2[pb] = f2[0]; var Ht = In0[f2[0]].Concat( In0[f2[1]] ).Distinct().ToArray(); int[] aq = Ht.Select( o => Ask( o, Of2 ) ).ToArray(); int nF = nCur + aq.Sum() - Ht.Sum( o => o.Cost ); if( nF > nCur - fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) continue;
							nTook++; Cur = Of2; for( int k = 0; k < Ht.Length; k++ ) Ht[k].Cost = aq[k]; nCur = nF; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); } continue;
						}
						if( Glue.Count > 0 ) { int gm; if( Glue.TryGetValue( Cur[a], out gm ) && a > 0 && Cur[a - 1] == gm ) { a--; nLen++; } if( Glue.TryGetValue( Cur[a + nLen - 1], out gm ) && a + nLen < Cur.Count && Cur[a + nLen] == gm ) nLen++; }
						int[] Run = Cur.GetRange( a, nLen ).ToArray(); if( FreeSet.Count < Slots.Length && !Run.All( FreeSet.Contains ) ) continue; var O = new List<int>( Cur ); O.RemoveRange( a, nLen ); int[] anB = new int[2]; Bounds( O, Run, anB ); if( anB[1] <= anB[0] ) { nFar++; continue; }
						// (beside one of the same list)
						int b = anB[0] + Rnd.Next( anB[1] - anB[0] + 1 ); while( b < anB[1] && !Of.Of.ContainsKey( O[b] ) ) b++; { int gm; if( Glue.Count > 0 && b > 0 && b < O.Count && Glue.TryGetValue( O[b - 1], out gm ) && O[b] == gm ) b = b < anB[1] ? b + 1 : b - 1; if( b < anB[0] ) continue; } if( b == a ) continue; O.InsertRange( b, Run );
						int nNow = nCur; double fMost = nCur - fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ); var Hit = Run.SelectMany( x => In0[x] ).Distinct().OrderByDescending( o => o.Cost ).ToList(); var an = new Dictionary<One, int>(); bool bOut = false;
						foreach( One o in Hit ) { if( o.Cost == 0 && nNow > fMost ) { bOut = true; break; } int q = Ask( o, O ); an[o] = q; nNow += q - o.Cost; } if( bOut || nNow > fMost ) continue;
						nTook++; Cur = O; foreach( var kv in an ) kv.Key.Cost = kv.Value; nCur = nNow; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); AltBest = new Dictionary<int, int>( AltAt ); }
					}
					foreach( var kv in AltBest ) SetAlt( kv.Key, kv.Value );
					if( nRuns > 0 ) Console.WriteLine( "  annealed: {0} taken, {1} with no room; best {2}", nTook, nFar, nBest );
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
						if( nK2 < nKey && nL2 == 0 && anX2.Sum() <= anX.Sum() ) { Cur = Back; nKey = nK2; anX = anX2; Pick.Clear(); Kr.Cost( Full( Cur ), Pick ); }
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
				// (-sums: the materials' average positions, every corner added in the source's order in single floats: among the orders all the lists allow)
				if( nWalk > 0 && nBest == 0 ) {
					var Mats = Real.GroupBy( o => o.L.M ).Where( g => g.First().L.Mesh.Materials[g.Key.Compiled].Clusters.Count == g.Count() ).ToList(); Console.WriteLine( "  {0} compiled materials all in these lists", Mats.Count );
					var Faces = Mats.Select( g => g.SelectMany( o => o.Of.SelectMany( x => x.Value.Select( ( t, n ) => new { Item = x.Key, At = o.FromOf[x.Key][n], P = t.Select( i => o.L.Mesh.GetVertex( o.L.C.VB, i ).Pos ).ToArray() } ) ) ).GroupBy( x => x.Item ).ToDictionary( x => x.Key, x => x.OrderBy( y => y.At ).SelectMany( y => y.P ).ToArray() ) ).ToList();
					Func<float, float, int> Steps = ( a, b ) => Math.Abs( BitConverter.ToInt32( BitConverter.GetBytes( a ), 0 ) - BitConverter.ToInt32( BitConverter.GetBytes( b ), 0 ) );
					Func<int, List<int>, int> OffOf = ( m, O ) => { float x = 0, y = 0, z = 0; int n = 0; foreach( int i in O ) { Vec3[] v; if( !Faces[m].TryGetValue( i, out v ) ) continue; foreach( Vec3 q in v ) { x = (float)(x + q.X); y = (float)(y + q.Y); z = (float)(z + q.Z); n++; } } float fN = (float)(1f / (float)n); Vec3 w3 = Mats[m].First().L.Mesh.Materials[Mats[m].Key.Compiled].AveragePos; return Steps( (float)(x * fN), w3.X ) + Steps( (float)(y * fN), w3.Y ) + Steps( (float)(z * fN), w3.Z ); };
					Func<List<int>, int[]> Off = O => Enumerable.Range( 0, Mats.Count ).Select( m => OffOf( m, O ) ).ToArray();
					Cur = new List<int>( Best ); int[] anOff = Off( Cur ); int nLow = anOff.Sum(), nNowOff = nLow; Console.WriteLine( "  averages off by {0} steps: {1}", nLow, string.Join( " ", Enumerable.Range( 0, Mats.Count ).Select( m => KindOrder.KeyOf( Mats[m].First().L ) + ":" + anOff[m] ) ) );
					for( int m = 0; m < Mats.Count; m++ ) { var Seq = Cur.Where( Faces[m].ContainsKey ).SelectMany( i => Faces[m][i] ).ToList(); Vec3 w3 = Mats[m].First().L.Mesh.Materials[Mats[m].Key.Compiled].AveragePos; XbMaterial Xm = Mats[m].First().L.Mesh.Materials[Mats[m].Key.Compiled]; Console.WriteLine( "    {0}: {1} corners of {2}, about {3:F3} {4:F3} {5:F3}, stored {6}; seg {7}", KindOrder.KeyOf( Mats[m].First().L ), Seq.Count, 3 * Mats[m].Sum( o => o.L.Want.Count ), Seq.Average( v => v.X ), Seq.Average( v => v.Y ), Seq.Average( v => v.Z ), w3, string.Join( ",", Xm.Clusters.Select( c => c.ListTriCount + "+" + c.Strips.Count ) ) ); }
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
				if( Opt( "-order" ) != null ) File.WriteAllLines( Opt( "-order" ), Best.Select( x => { int r; Turn.TryGetValue( x, out r ); return x + "\t" + r; } ) );
				else WalkLists.PutItems( Path.Combine( asArgs[3], sWorld + ".txt" ), Path.Combine( asArgs[4], sWorld + ".txt" ), f, nKind, Slots, Best.Select( x => { int r; Turn.TryGetValue( x, out r ); return new[] { x, r }; } ).ToList() );
			}
			return 0;
		}

		// lmtools walksums <mst> <folder of a whole .wld> <out folder> <world> <seconds> [-seed n]: every compiled material's average and every volume's own, each a sum of corners in
		// single floats in the source's order: orders are changed, one item or a few at a time, as the lists, the charts and the links allow, until the sums come out to the bit...
		class Sum { public List<int> Ls; public int Vol, Kind; public Vec3 Want; public string Name; public List<int> Ks = new List<int>(); public double Cost; public int[] Off; }
		public static int _Steps( float a, float b ) { int x = BitConverter.ToInt32( BitConverter.GetBytes( a ), 0 ), y = BitConverter.ToInt32( BitConverter.GetBytes( b ), 0 ); return (x < 0) != (y < 0) ? 1 << 24 : Math.Min( 1 << 24, Math.Abs( x - y ) ); }
		// (every kind asked for, ready to work on: SeamOrder2)
		public static Dictionary<int, Ctx> Contexts( string sMst, string sFolder, string sOut, string sWorld, IEnumerable<int> Kinds ) {
			var C = new Dictionary<int, Ctx>(); TextWriter Was = Console.Out; foreach( int k in Kinds ) { Ctx Got = null; Hook = c => Got = c; Console.SetOut( TextWriter.Null ); try { Run( new[] { "walkjoin", sMst, sFolder, "data", sOut, sWorld, k.ToString(), "-all", "-links", "-charts" } ); } catch( Exception x ) { Console.SetOut( Was ); Console.WriteLine( "kind {0}: {1}", k, x.Message ); } Console.SetOut( Was ); if( Got != null ) { C[k] = Got; Got.Why = LastWhy; if( Got.Off.Length > 0 || Got.Turned ) Console.WriteLine( "kind {0} is not right yet: {1}{2}", k, Got.Off, Got.Turned ? " corners" : "" ); } }
			return C;
		}
		public static int Sums( string[] asArgs ) {
			string sWorld = asArgs[4].ToLowerInvariant(); int nSecs = int.Parse( asArgs[5] ), nSd = Array.IndexOf( asArgs, "-seed" ); var Rnd = new Random( nSd > 0 ? int.Parse( asArgs[nSd + 1] ) : 1 ); var C = new Dictionary<int, Ctx>(); Hook = c => { C[c.Kind] = c; if( c.Off.Length > 0 || c.Turned ) Console.WriteLine( "  kind {0} is not right yet: {1}{2}", c.Kind, c.Off, c.Turned ? " corners" : "" ); };
			TextWriter Was = Console.Out; ApeFile f0 = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[2], sWorld + ".wld" ) ) ); int nK = f0.Segments.Sum( q => q.Materials.Count );
			int nOne = Array.IndexOf( asArgs, "-kind" ) > 0 ? int.Parse( asArgs[Array.IndexOf( asArgs, "-kind" ) + 1] ) : -1; for( int k = 0; k < nK; k++ ) { if( nOne >= 0 && k != nOne ) continue; var Old = new Dictionary<int, Ctx>( C ); Console.SetOut( TextWriter.Null ); Action<Ctx> H = Hook; Ctx Got = null; Hook = c => Got = c; try { Run( new[] { "walkjoin", asArgs[1], asArgs[2], "data", asArgs[3], sWorld, k.ToString(), "-all", "-links", "-charts" } ); } catch( Exception x ) { Console.SetOut( Was ); Console.WriteLine( "  kind {0}: {1}", k, x.Message ); } Console.SetOut( Was ); Hook = H; if( Got != null ) Hook( Got ); }
			ApeFile f = s_Kept.F, p = s_Kept.P; XbWorld w = s_Kept.W; List<ApeMaterial> Src = f.Segments.SelectMany( q => q.Materials ).ToList(), Seq = KindOrder.Linked( Src ); int[] anRank = Src.Select( m => Seq.IndexOf( m ) ).ToArray();
			// (the pieces of each volume, kind by kind, fronts and backs, by item)
			var Pc = new Dictionary<long, Dictionary<int, List<Vec3>>[]>(); var KindsOf = new Dictionary<int, List<int>>(); var Mt = KindOrder.Materials( p, w ); var Ms = new Dictionary<string, Sum>(); var Vs = new List<Sum>();
			foreach( var a in Mt ) {
				var W = s_Kept.Whence[a.M]; if( W.Count == 0 ) continue; int k = W[0][0]; long n = a.Vol * 1000L + k; Dictionary<int, List<Vec3>>[] D; if( !Pc.TryGetValue( n, out D ) ) Pc[n] = D = new[] { new Dictionary<int, List<Vec3>>(), new Dictionary<int, List<Vec3>>() }; List<int> Kv; if( !KindsOf.TryGetValue( a.Vol, out Kv ) ) KindsOf[a.Vol] = Kv = new List<int>(); if( !Kv.Contains( k ) ) Kv.Add( k );
				bool bBoth = KindOrder.Both.Contains( a.M ), bTwo = a.M.Layers.Count > 0 && a.M.Layers[0].TwoSided != 0;
				for( int t = 0; t < W.Count; t++ ) { Vec3[] v = Enumerable.Range( 0, 3 ).Select( c => a.Sg.Verts[(int)a.Sg.Indices[(int)a.M.FirstIndex + 3 * t + c]].Pos ).ToArray(); Action<int, Vec3[]> Add = ( side, q ) => { List<Vec3> L; if( !D[side].TryGetValue( W[t][1], out L ) ) D[side][W[t][1]] = L = new List<Vec3>(); L.AddRange( q ); }; Add( W[t][2] == 1 ? 1 : 0, v ); if( bTwo && !bBoth && !W.Any( q => q[2] == 1 ) ) Add( 1, new[] { v[1], v[0], v[2] } ); }
			}
			// (a material's own is summed over its lists one after the other, each in its order, with the compiled places and corners)
			var Li = new List<KeyValuePair<KindOrder.ListIn, Dictionary<int, Dictionary<int, List<Vec3>>[]>>>();
			foreach( KindOrder.ListIn L in KindOrder.Lists( p, w ) ) {
				List<int[]> In = KindOrder.Both.Contains( L.M.M ) || L.M.M.Layers[0].TwoSided != 0 ? L.In : KindOrder.CornersOf( L, L.In ); var D = new Dictionary<int, Dictionary<int, List<Vec3>>[]>();
				for( int t = 0; t < In.Count; t++ ) { int[] q = s_Kept.Whence[L.FromM[t].M][L.From[t]]; Dictionary<int, List<Vec3>>[] d; if( !D.TryGetValue( q[0], out d ) ) D[q[0]] = d = new[] { new Dictionary<int, List<Vec3>>(), new Dictionary<int, List<Vec3>>() }; List<Vec3> v; int side = L.Back[t] || q[2] == 1 ? 1 : 0; if( !d[side].TryGetValue( q[1], out v ) ) d[side][q[1]] = v = new List<Vec3>(); foreach( int z in In[t] ) v.Add( Decompile._VPos( L.Mesh, L.C.VB, z ) ); }
				Li.Add( new KeyValuePair<KindOrder.ListIn, Dictionary<int, Dictionary<int, List<Vec3>>[]>>( L, D ) ); string sN = L.M.Vol + "." + L.M.Compiled; XbMaterial Xm = L.Mesh.Materials[L.M.Compiled]; if( Xm.Clusters.IndexOf( L.C ) < 0 ) continue; Sum S; if( !Ms.TryGetValue( sN, out S ) ) Ms[sN] = S = new Sum { Vol = L.M.Vol, Kind = -1, Name = sN + " " + L.M.Tex, Want = Xm.AveragePos, Ls = new List<int>() }; S.Ls.Add( Li.Count - 1 ); foreach( int k in D.Keys ) if( !S.Ks.Contains( k ) ) S.Ks.Add( k );
			}
			foreach( Sum S in Ms.Values.ToList() ) {
				S.Ls.Sort( ( x, y ) => { var Cs = Li[x].Key.Mesh.Materials[Li[x].Key.M.Compiled].Clusters; return Cs.IndexOf( Li[x].Key.C ).CompareTo( Cs.IndexOf( Li[y].Key.C ) ); } ); var V = S.Ls.SelectMany( l => Li[l].Value.Values ).SelectMany( d => d ).SelectMany( d => d.Values ).SelectMany( v => v ).ToList();
				Func<Func<Vec3, float>, float> Mid = g => { float lo = V.Min( g ), hi = V.Max( g ); return (float)(lo + (float)((float)(hi - lo) * 0.5f)); }; if( Mid( v => v.X ) == S.Want.X && Mid( v => v.Y ) == S.Want.Y && Mid( v => v.Z ) == S.Want.Z ) { Ms.Remove( Ms.First( q => q.Value == S ).Key ); continue; }		// (the middle of its box)
			}
			foreach( var kv in KindsOf ) { kv.Value.Sort( ( x, y ) => anRank[x].CompareTo( anRank[y] ) ); Vs.Add( new Sum { Vol = kv.Key, Kind = -2, Name = "volume " + kv.Key, Want = w.Meshes[kv.Key].Segs[0].Sphere.Pos, Ks = kv.Value } ); } foreach( Sum S in Ms.Values ) S.Ks.Sort( ( x, y ) => anRank[x].CompareTo( anRank[y] ) );
			var Ord = Enumerable.Range( 0, nK ).ToDictionary( k => k, k => Enumerable.Range( 0, (int)Src[k].NumIndices / 3 ).ToList() ); foreach( Ctx c in C.Values ) for( int z = 0; z < c.Slots.Length; z++ ) Ord[c.Kind][c.Slots[z]] = c.Cur[z];
			var Flat = new Dictionary<long, float[]>(); Func<long, List<int>, float[]> Lay = ( n, O ) => { var R = new List<float>(); for( int side = 0; side < 2; side++ ) foreach( int i in O ) { List<Vec3> L; if( Pc[n][side].TryGetValue( i, out L ) ) foreach( Vec3 v in L ) { R.Add( v.X ); R.Add( v.Y ); R.Add( v.Z ); } } return R.ToArray(); }; foreach( long n in Pc.Keys ) Flat[n] = Lay( n, Ord[(int)(n % 1000)] );
			var FlatL = new Dictionary<long, float[]>(); Func<int, int, List<int>, float[]> LayL = ( l, k, O ) => { var R = new List<float>(); var D = Li[l].Value[k]; for( int side = 0; side < 2; side++ ) if( D[side].Count > 0 ) foreach( int i in O ) { List<Vec3> L; if( D[side].TryGetValue( i, out L ) ) foreach( Vec3 v in L ) { R.Add( v.X ); R.Add( v.Y ); R.Add( v.Z ); } } return R.ToArray(); }; for( int l = 0; l < Li.Count; l++ ) foreach( int k in Li[l].Value.Keys ) FlatL[l * 1000L + k] = LayL( l, k, Ord[k] );
			Dictionary<long, float[]> NewL = null;
			Func<Sum, int, float[], double> Eval = ( S, kNew, New ) => {
				float x = 0, y = 0, z = 0; int nC = 0; var Parts = new List<float[]>(); if( S.Ls == null ) foreach( int k in S.Ks ) Parts.Add( k == kNew ? New : Flat[S.Vol * 1000L + k] ); else foreach( int l in S.Ls ) foreach( int k in S.Ks ) { float[] A; if( (NewL != null && NewL.TryGetValue( l * 1000L + k, out A )) || FlatL.TryGetValue( l * 1000L + k, out A ) ) Parts.Add( A ); }
				foreach( float[] A in Parts ) { nC += A.Length / 3; for( int i = 0; i < A.Length; i += 3 ) { x = (float)(x + A[i]); y = (float)(y + A[i + 1]); z = (float)(z + A[i + 2]); } }
				float fI = S.Kind == -2 ? IntelSse.Rcp( (float)nC ) : (float)(1f / (float)nC); S.Off = new[] { _Steps( (float)(x * fI), S.Want.X ), _Steps( (float)(y * fI), S.Want.Y ), _Steps( (float)(z * fI), S.Want.Z ) }; return S.Off.Sum( q => Math.Log( 1 + q, 2 ) );
			};
			var All = Ms.Values.Concat( Vs ).ToList(); foreach( Sum S in All ) S.Cost = Eval( S, -1, null ); double fCur = All.Sum( S => S.Cost ); Action<string> Tell = q => { foreach( Sum S in All ) Eval( S, -1, null ); Console.WriteLine( "{0}: {1}: averages right in {2} of {3} materials, {4} of {5} volumes; {6}", sWorld, q, Ms.Values.Count( S => S.Cost == 0 ), Ms.Count, Vs.Count( S => S.Cost == 0 ), Vs.Count, string.Join( "; ", All.Where( S => S.Cost > 0 ).Select( S => S.Name + " " + string.Join( ",", S.Off ) ) ) ); };
			// (a stored average not every count of corners can give: whether ours can)
			foreach( Sum S in Vs.Where( q => q.Cost > 0 ) ) {
				int nC = S.Ks.Sum( k => Flat[S.Vol * 1000L + k].Length / 3 ); Func<int, string> Can = n => { float fI = IntelSse.Rcp( (float)n ); string r = ""; foreach( float w1 in new[] { S.Want.X, S.Want.Y, S.Want.Z } ) { int b0 = BitConverter.ToInt32( BitConverter.GetBytes( (float)(w1 / fI) ), 0 ); bool bAny = false; for( int d = -6; d < 7 && !bAny; d++ ) bAny = (float)(BitConverter.ToSingle( BitConverter.GetBytes( b0 + d ), 0 ) * fI) == w1; r += bAny ? "y" : "n"; } return r; };
				Console.WriteLine( "  {0}: {1} corners, reached {2}; {3}", S.Name, nC, Can( nC ), string.Join( " ", Enumerable.Range( -6, 13 ).Where( d => d != 0 && nC + 3 * d > 0 && Can( nC + 3 * d ) == "yyy" ).Select( d => d.ToString( "+0;-0" ) ) ) );
			}
			Tell( "at first" ); var By = new Dictionary<int, List<Sum>>(); foreach( int k in Enumerable.Range( 0, nK ) ) By[k] = All.Where( S => S.Ks.Contains( k ) ).ToList();
			// (materials given up as the forecast's fault, far off: not asked)
			foreach( Sum S in All.Where( S => S.Off.Any( q => q > 20000 ) ).ToList() ) { Console.WriteLine( "  left out: {0}", S.Name ); foreach( var L in By.Values ) L.Remove( S ); fCur -= S.Cost; S.Cost = 0; S.Kind = -3; All.Remove( S ); }
			if( Array.IndexOf( asArgs, "-ties" ) > 0 ) {
				foreach( var g in File.ReadAllLines( asArgs[Array.IndexOf( asArgs, "-ties" ) + 1] ).Where( l => l.Length > 0 ).Select( l => l.Split( '\t' ) ).GroupBy( q => int.Parse( q[0] ) ) ) {
					Ctx c; if( !C.TryGetValue( g.Key, out c ) ) continue; Tied T = Tied.Of( c, g.GroupBy( q => q[1] ).Select( q => q.Select( r => r[2].Split( ' ' ).Select( int.Parse ).ToArray() ).ToArray() ).ToList(), Console.WriteLine ); List<int> O = T.Build(); if( O.Count != c.Slots.Length ) { Console.WriteLine( "  kind {0}: {1} of {2} items in classes", g.Key, O.Count, c.Slots.Length ); continue; }
					// (first the one order for all the copies that every list takes)
					int nCost = c.Cost( O ), nFirst = nCost, nLow = nCost; var Ck = System.Diagnostics.Stopwatch.StartNew(); int nEnd = 1000 * int.Parse( asArgs[Array.IndexOf( asArgs, "-ties" ) + 2] ), nT = 0; var Low = T.C.Select( q => new List<int>( q.Pi ) ).ToList(); var LowB = T.Block.ToList();
					while( nCost > 0 && Ck.ElapsedMilliseconds < nEnd ) {
						nT++; double fH = 0.2 + 2.0 * (1 - (Ck.ElapsedMilliseconds % 15000) / 15000.0);
						if( T.Block.Count > 1 && Rnd.Next( 25 ) == 0 ) { var B0 = T.Block.ToList(); int a = Rnd.Next( B0.Count ); int[] bl = B0[a]; T.Block.RemoveAt( a ); T.Block.Insert( Rnd.Next( T.Block.Count + 1 ), bl ); int n = c.Cost( T.Build() ); if( n > nCost - fH * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) T.Block = B0; else nCost = n; }
						else { var q = T.C[Rnd.Next( T.C.Count )]; var P = T.Move( q, Rnd, 200 ); if( P == null ) continue; var P0 = q.Pi; q.Pi = P; int n = c.Cost( T.Build() ); if( n > nCost - fH * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) q.Pi = P0; else nCost = n; }
						if( nCost < nLow ) { nLow = nCost; Low = T.C.Select( q => new List<int>( q.Pi ) ).ToList(); LowB = T.Block.ToList(); }
					}
					for( int k = 0; k < T.C.Count; k++ ) T.C[k].Pi = Low[k]; T.Block = LowB; O = T.Build(); Console.WriteLine( "  kind {0} by its copies: cost {1} -> {2} in {3} tries, {4} s {5}", g.Key, nFirst, nLow, nT, Ck.ElapsedMilliseconds / 1000, c.Say( O ) ); Console.Out.Flush(); if( nLow > 0 ) continue;
					c.Tie = T; c.Cur = O; for( int z = 0; z < c.Slots.Length; z++ ) Ord[c.Kind][c.Slots[z]] = O[z]; foreach( int v in KindsOf.Keys ) if( Pc.ContainsKey( v * 1000L + c.Kind ) ) Flat[v * 1000L + c.Kind] = Lay( v * 1000L + c.Kind, Ord[c.Kind] ); for( int l = 0; l < Li.Count; l++ ) if( Li[l].Value.ContainsKey( c.Kind ) ) FlatL[l * 1000L + c.Kind] = LayL( l, c.Kind, Ord[c.Kind] );
				}
				NewL = null; foreach( Sum S in All ) S.Cost = Eval( S, -1, null ); fCur = All.Sum( S => S.Cost ); Tell( "by copies" );
			}
			if( Array.IndexOf( asArgs, "-each" ) > 0 ) {
				// (the materials one by one: what their own lists allow, walked till the sum comes out; then the volumes: triangles of one kind that share no list change places freely, no list
				// and no material's average feels it, the volume's own does)
				int nOnlyK = Array.IndexOf( asArgs, "-kind" ) > 0 ? int.Parse( asArgs[Array.IndexOf( asArgs, "-kind" ) + 1] ) : -1; int nEach = 1000 * int.Parse( asArgs[Array.IndexOf( asArgs, "-each" ) + 1] ); var Heads = new Dictionary<long, HashSet<int>>();		// (kind, item: the lists it is in, by side)
				for( int l = 0; l < Li.Count; l++ ) foreach( var kv in Li[l].Value ) for( int side = 0; side < 2; side++ ) foreach( int i in kv.Value[side].Keys ) { HashSet<int> h; if( !Heads.TryGetValue( kv.Key * 1000000L + i, out h ) ) Heads[kv.Key * 1000000L + i] = h = new HashSet<int>(); h.Add( l * 2 + side ); }
				Action<Ctx, List<int>> Put = ( c, O ) => { c.Cur = O; var Fu = new List<int>( Ord[c.Kind] ); for( int z = 0; z < c.Slots.Length; z++ ) Fu[c.Slots[z]] = O[z]; Ord[c.Kind] = Fu; foreach( int v in KindsOf.Keys ) if( Pc.ContainsKey( v * 1000L + c.Kind ) ) Flat[v * 1000L + c.Kind] = Lay( v * 1000L + c.Kind, Fu ); for( int l = 0; l < Li.Count; l++ ) if( Li[l].Value.ContainsKey( c.Kind ) ) FlatL[l * 1000L + c.Kind] = LayL( l, c.Kind, Fu ); };
				Func<Sum, int, int, bool> Mend = ( S, nMost, nShake ) => {
					var Ck = System.Diagnostics.Stopwatch.StartNew(); long nT = 0, nR = 0; double fNow = S.Cost, fLow = fNow; var Ks = S.Ks.Where( C.ContainsKey ).ToArray(); if( Ks.Length == 0 ) return false; var Start = Ks.ToDictionary( k => k, k => new List<int>( C[k].Cur ) );
					while( (fNow > 0 || nR < nShake) && Ck.ElapsedMilliseconds < nMost ) {
						nT++; int kk = Ks[Rnd.Next( Ks.Length )]; Ctx c = C[kk]; int[] Its = S.Ls.Where( l => Li[l].Value.ContainsKey( kk ) ).SelectMany( l => Li[l].Value[kk] ).SelectMany( q => q.Keys ).Distinct().ToArray(); int nIt = Its[Rnd.Next( Its.Length )], a = c.Cur.IndexOf( nIt ); if( a < 0 ) continue; int nLen = Rnd.Next( 3 ) == 0 ? 1 + Rnd.Next( 4 ) : 1; if( a + nLen > c.Cur.Count ) continue;
						int[] R1 = c.Cur.GetRange( a, nLen ).ToArray(); var O = new List<int>( c.Cur ); O.RemoveRange( a, nLen ); int[] anB = new int[2]; c.Bounds( O, R1, anB ); if( anB[1] <= anB[0] ) continue; int nLo = Math.Max( anB[0], a - 30 ), nHi = Math.Min( anB[1], a + 30 ), b = nLo + Rnd.Next( nHi - nLo + 1 ); if( b == a ) continue; O.InsertRange( b, R1 );
						// (the kind's other materials that are right stay so)
						var Fu = new List<int>( Ord[kk] ); for( int z = 0; z < c.Slots.Length; z++ ) Fu[c.Slots[z]] = O[z]; NewL = new Dictionary<long, float[]>(); for( int l = 0; l < Li.Count; l++ ) if( Li[l].Value.ContainsKey( kk ) && R1.Any( i => Li[l].Value[kk].Any( q => q.ContainsKey( i ) ) ) ) NewL[l * 1000L + kk] = LayL( l, kk, Fu ); if( NewL.Count == 0 ) continue;
						double fNew = Eval( S, -1, null ); bool bOk = fNew == 0 || nR < nShake || nT % 4000 < 2500 || fNew <= fNow + 3 * Rnd.NextDouble() || Rnd.Next( 6 ) == 0; if( bOk ) foreach( Sum Q in Ms.Values ) if( Q != S && Q.Cost == 0 && Q.Ks.Contains( kk ) && Q.Ls.Any( l => NewL.ContainsKey( l * 1000L + kk ) ) && Eval( Q, -1, null ) != 0 ) { bOk = false; break; } NewL = null;
						if( !bOk || !c.Right( O, R1 ) ) continue; nR++; Put( c, O ); fNow = fNew; if( fNow < fLow ) fLow = fNow;
					}
					if( fNow > 0 ) foreach( int k in Ks ) Put( C[k], Start[k] ); foreach( Sum Q in Ms.Values ) Q.Cost = Eval( Q, -1, null ); if( nShake == 0 ) { Console.WriteLine( "  {0}: {1} ({2} tries, {3} right, {4} s)", S.Name, fNow == 0 ? "right" : "not found, lowest " + fLow.ToString( "0.0" ), nT, nR, Ck.ElapsedMilliseconds / 1000 ); Console.Out.Flush(); } return fNow == 0;
				};
				foreach( Sum S in Ms.Values.Where( q => q.Kind == -1 && q.Cost > 0 ).OrderBy( q => q.Ls.Sum( l => Li[l].Key.In.Count ) ).ToList() ) Mend( S, nEach, 0 );
				foreach( Sum S in Vs.Where( q => q.Kind == -2 && q.Cost > 0 ).OrderBy( q => q.Ks.Sum( k => Flat[q.Vol * 1000L + k].Length ) ).ToList() ) {
					var Ck = System.Diagnostics.Stopwatch.StartNew(); long nT = 0, nHit = 0, nShook = 0; S.Cost = Eval( S, -1, null ); int nV = S.Vol; double fLow = S.Cost;
					// (kinds with triangles that lie in this volume alone, in more than one list, the last ones first)
					var In1 = new Dictionary<int, HashSet<int>>(); foreach( int k in S.Ks ) { if( !C.ContainsKey( k ) ) continue; var H = new HashSet<int>( Pc[nV * 1000L + k].SelectMany( q => q.Keys ) ); foreach( int v in KindsOf.Keys ) if( v != nV && Pc.ContainsKey( v * 1000L + k ) ) H.ExceptWith( Pc[v * 1000L + k].SelectMany( q => q.Keys ) ); H.IntersectWith( C[k].Slots ); if( H.Count > 5 && H.SelectMany( i => Heads.ContainsKey( k * 1000000L + i ) ? Heads[k * 1000000L + i].AsEnumerable() : new int[0] ).Distinct().Count() > 1 ) In1[k] = H; }
					var Kc = In1.Keys.Where( k => nOnlyK < 0 || k == nOnlyK ).OrderBy( k => S.Ks.IndexOf( k ) ).ToArray(); if( Kc.Length == 0 ) { Console.WriteLine( "  {0}: nothing free in it", S.Name ); continue; } var Tmp = Kc.ToDictionary( k => k, k => new List<int>( C[k].Cur ) ); var FlatT = S.Ks.ToDictionary( k => k, k => Flat[nV * 1000L + k] );
					// (the sum before every triangle kept, so an order is added up only from its first change on)
					// (undrawn kinds: a volume has the triangles towards the sun first, then those away from it, where 4 or more are away (MLSegment AddMaterialTris): how the two lie among each other in the
					// source no list tells, the volume's average does.  Only those of this volume alone are moved)
					var UnO = new Dictionary<int, List<int>>(); var UnUp = new Dictionary<int, HashSet<int>>(); var UnH = new Dictionary<int, HashSet<int>>(); ApeLight Sun = f0.Lights.FirstOrDefault( q => q.Type == 2 && (q.Flags & 0x30) == 0 ) ?? f0.Lights.FirstOrDefault( q => q.Type == 2 );
					if( Sun != null ) foreach( int k in S.Ks.Where( k => ((Src[k].Flags | Src[k].Commands.Flags) & 1) != 0 ) ) {
						var D = Pc[nV * 1000L + k]; var Up = new HashSet<int>(); int nTo = 0, nAw = 0;
						foreach( var e in D[0] ) { Vec3 p0 = e.Value[0], p1 = e.Value[1], p2 = e.Value[2]; double ax = (double)p1.X - p0.X, ay = (double)p1.Y - p0.Y, az = (double)p1.Z - p0.Z, bx = (double)p2.X - p0.X, by = (double)p2.Y - p0.Y, bz = (double)p2.Z - p0.Z; double fDot = (ay * bz - az * by) * Sun.Dir.X + (az * bx - ax * bz) * Sun.Dir.Y + (ax * by - ay * bx) * Sun.Dir.Z; if( fDot > 0 ) { Up.Add( e.Key ); nAw += e.Value.Count / 3; } else nTo += e.Value.Count / 3; }
						if( nAw < 4 || nTo < 4 ) continue; var Hu = new HashSet<int>( D[0].Keys ); foreach( int v in KindsOf.Keys ) if( v != nV && Pc.ContainsKey( v * 1000L + k ) ) Hu.ExceptWith( Pc[v * 1000L + k][0].Keys ); if( Hu.Count < 5 ) continue; UnO[k] = new List<int>( Ord[k] ); UnUp[k] = Up; UnH[k] = Hu; Console.WriteLine( "  {0}: undrawn kind {1}: {2} pieces one way, {3} the other, {4} triangles in this volume alone", S.Name, k, nTo, nAw, Hu.Count );
					}
					int nKs = S.Ks.Count; var ArF = new Dictionary<int, float[]>[nKs]; var ArB = new Dictionary<int, float[]>[nKs]; var Seqs = new float[nKs][][]; var Chk = new float[nKs][]; int nCorn = 0; Func<List<Vec3>, float[]> Fl = L => L.SelectMany( q => new[] { q.X, q.Y, q.Z } ).ToArray();
					for( int q = 0; q < nKs; q++ ) { var D = Pc[nV * 1000L + S.Ks[q]]; ArF[q] = D[0].ToDictionary( e => e.Key, e => Fl( e.Value ) ); ArB[q] = D[1].ToDictionary( e => e.Key, e => Fl( e.Value ) ); nCorn += D.Sum( d => d.Values.Sum( e => e.Count ) ); }
					Func<int, List<int>, float[][]> SeqOf = ( q, Or ) => { var R = new List<float[]>(); float[] v; foreach( int i in Or ) if( ArF[q].TryGetValue( i, out v ) ) R.Add( v ); if( ArB[q].Count > 0 ) foreach( int i in Or ) if( ArB[q].TryGetValue( i, out v ) ) R.Add( v ); return R.ToArray(); };
					bool bSafe = Array.IndexOf( asArgs, "-safe" ) > 0; var Own1 = new Dictionary<int, int[]>(); long nAny = 0, nAnyCh = 0, nAnyNo = 0, nAnyIn = 0;
					if( bSafe ) foreach( int k in S.Ks.Where( C.ContainsKey ) ) { var Ho = new HashSet<int>( Pc[nV * 1000L + k].SelectMany( q => q.Keys ) ); foreach( int v in KindsOf.Keys ) if( v != nV && Pc.ContainsKey( v * 1000L + k ) ) Ho.ExceptWith( Pc[v * 1000L + k].SelectMany( q => q.Keys ) ); Ho.IntersectWith( C[k].Slots ); if( Ho.Count < 4 ) continue; Own1[k] = Ho.ToArray(); if( !Tmp.ContainsKey( k ) ) Tmp[k] = new List<int>( C[k].Cur ); }
					int[] Ka = Own1.Keys.OrderBy( k => S.Ks.IndexOf( k ) ).ToArray(); var OwnS = Own1.ToDictionary( e => e.Key, e => new HashSet<int>( e.Value ) );
					var Told = new Dictionary<int, int[]>(); foreach( int k in Kc ) Told[k] = new int[5]; Console.WriteLine( "  {0}: free triangles by kind: {1}", S.Name, string.Join( " ", Kc.Select( k => k + ":" + In1[k].Count + "/" + Pc[nV * 1000L + k].SelectMany( q => q.Keys ).Distinct().Count() ) ) ); float fInv = IntelSse.Rcp( (float)nCorn ); float[][] ChkT = new float[nKs][];
					// (adds up from triangle nFrom of kind q0, its sequence Sq; what it passes is written to ChkT; stops where it falls in with the order there was)
					Func<int, int, float[][], double> Sum3 = ( q0, nFrom, Sq ) => {
						float x = 0, y = 0, z = 0; if( Chk[q0] != null ) { x = Chk[q0][nFrom * 3]; y = Chk[q0][nFrom * 3 + 1]; z = Chk[q0][nFrom * 3 + 2]; }
						for( int q = q0; q < nKs; q++ ) {
							float[][] Q = q == q0 ? Sq : Seqs[q]; float[] T = ChkT[q]; if( T == null || T.Length != Q.Length * 3 + 3 ) ChkT[q] = T = new float[Q.Length * 3 + 3]; int n0 = q == q0 ? nFrom : 0; if( n0 > 0 ) Array.Copy( Chk[q], T, n0 * 3 );
							for( int n = n0; n < Q.Length; n++ ) { T[n * 3] = x; T[n * 3 + 1] = y; T[n * 3 + 2] = z; float[] v = Q[n]; for( int i = 0; i < v.Length; i += 3 ) { x = (float)(x + v[i]); y = (float)(y + v[i + 1]); z = (float)(z + v[i + 2]); } } T[Q.Length * 3] = x; T[Q.Length * 3 + 1] = y; T[Q.Length * 3 + 2] = z;
						}
						return Math.Log( 1 + _Steps( (float)(x * fInv), S.Want.X ), 2 ) + Math.Log( 1 + _Steps( (float)(y * fInv), S.Want.Y ), 2 ) + Math.Log( 1 + _Steps( (float)(z * fInv), S.Want.Z ), 2 );
					};
					Action<int> TakeOver = q0 => { for( int q = q0; q < nKs; q++ ) { float[] t = Chk[q]; Chk[q] = ChkT[q]; ChkT[q] = t; } };
					Func<double> Afresh = () => { for( int q = 0; q < nKs; q++ ) { int k = S.Ks[q]; var Fu0 = new List<int>( Ord[k] ); List<int> Ot; if( UnO.ContainsKey( k ) ) Fu0 = UnO[k]; else if( Tmp.TryGetValue( k, out Ot ) ) for( int z = 0; z < C[k].Slots.Length; z++ ) Fu0[C[k].Slots[z]] = Ot[z]; Seqs[q] = SeqOf( q, Fu0 ); Chk[q] = null; } double fS = Sum3( 0, 0, Seqs[0] ); TakeOver( 0 ); return fS; };
					{ double fA = Afresh(); if( Math.Abs( fA - S.Cost ) > 1e-6 ) Console.WriteLine( "  {0}: the short sum gives {1} for {2}", S.Name, fA, S.Cost ); } long nNear = 0;
					while( S.Cost > 0 && Ck.ElapsedMilliseconds < nEach * 3 ) {
						if( Ka.Length > 0 && Rnd.Next( 12 ) > 0 ) {
							// (any material, one to four triangles moved as far as the links let them: the sum first, it is cheap; lists, charts and averages only where it is to be kept)
							int ka = Ka[Math.Max( Rnd.Next( Ka.Length ), Rnd.Next( Ka.Length ) )]; Ctx ca = C[ka]; var Cu = Tmp[ka]; int a = Cu.IndexOf( Own1[ka][Rnd.Next( Own1[ka].Length )] ); if( a < 0 ) continue; int nLen = Rnd.Next( 3 ) == 0 ? 1 + Rnd.Next( 4 ) : 1; if( a + nLen > Cu.Count ) continue; int[] R1 = Cu.GetRange( a, nLen ).ToArray(); if( R1.Any( x0 => !OwnS[ka].Contains( x0 ) ) ) continue;
							var Oa = new List<int>( Cu ); Oa.RemoveRange( a, nLen ); int[] anB = new int[2]; ca.Bounds( Oa, R1, anB ); if( anB[1] <= anB[0] ) continue; int nLo = Math.Max( anB[0], a - 40 ), nHi = Math.Min( anB[1], a + 40 ); if( nHi < nLo ) continue; int b = nLo + Rnd.Next( nHi - nLo + 1 ); if( b == a ) continue; Oa.InsertRange( b, R1 );
							var Fa = new List<int>( Ord[ka] ); for( int z = 0; z < ca.Slots.Length; z++ ) Fa[ca.Slots[z]] = Oa[z]; int qa = S.Ks.IndexOf( ka ); float[][] Sqa = SeqOf( qa, Fa ); int nFa = 0; while( nFa < Sqa.Length && ReferenceEquals( Sqa[nFa], Seqs[qa][nFa] ) ) nFa++; if( nFa == Sqa.Length ) continue; nT++; nAny++;
							double fNa = Sum3( qa, nFa, Sqa ); if( fNa != S.Cost ) nAnyCh++; else if( Rnd.Next( 4 ) > 0 ) continue; if( fNa > 0 && fNa > S.Cost - (0.3 + 1.5 * (1 - (nT % 20000) / 20000.0)) * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) continue;
							if( !ca.Right( Oa, R1 ) ) { nAnyNo++; continue; }
							NewL = new Dictionary<long, float[]>(); for( int l = 0; l < Li.Count; l++ ) if( Li[l].Value.ContainsKey( ka ) && R1.Any( i => Li[l].Value[ka].Any( q => q.ContainsKey( i ) ) ) ) NewL[l * 1000L + ka] = LayL( l, ka, Fa ); bool bOkA = true; foreach( Sum Q in Ms.Values ) if( Q.Cost == 0 && Q.Ks.Contains( ka ) && Q.Ls.Any( l => NewL.ContainsKey( l * 1000L + ka ) ) && Eval( Q, -1, null ) != 0 ) { bOkA = false; break; }
							var NwL = NewL; NewL = null; if( !bOkA ) { nAnyNo++; continue; } foreach( var e in NwL ) FlatL[e.Key] = e.Value; nAnyIn++; if( fNa < fLow ) fLow = fNa; if( fNa < 1.5 ) nNear++; TakeOver( qa ); Seqs[qa] = Sqa; Tmp[ka] = Oa; S.Cost = fNa; if( fNa > 0 ) continue; nHit++;
							foreach( int k in Tmp.Keys.ToList() ) if( !C[k].Right( Tmp[k], Tmp[k].ToArray() ) ) { S.Cost = 30; Tmp[k] = new List<int>( C[k].Cur ); if( nHit < 40 ) Console.WriteLine( "    a hit, but kind {0} is not right", k ); } if( S.Cost > 0 ) S.Cost = Afresh(); continue;
						}
						if( UnO.Count > 0 && (Array.IndexOf( asArgs, "-undrawn" ) > 0 || Rnd.Next( 2 ) == 0) ) {
							int ku = UnO.Keys.ElementAt( Rnd.Next( UnO.Count ) ); var Ou = new List<int>( UnO[ku] ); bool bMv = false;
							for( int m = Rnd.Next( 2 ) == 0 ? 60 : 1 + Rnd.Next( 3 ); m > 0; m-- ) { int a = Rnd.Next( Ou.Count ), x0 = Ou[a]; if( !UnH[ku].Contains( x0 ) ) continue; int nDir = Rnd.Next( 2 ) * 2 - 1, nGo = 1 + Rnd.Next( 24 ), b = a; while( nGo-- > 0 && b + nDir >= 0 && b + nDir < Ou.Count && UnH[ku].Contains( Ou[b + nDir] ) && UnUp[ku].Contains( Ou[b + nDir] ) != UnUp[ku].Contains( x0 ) ) { Ou[b] = Ou[b + nDir]; b += nDir; } if( b != a ) { Ou[b] = x0; bMv = true; } }
							if( !bMv ) continue; int qu = S.Ks.IndexOf( ku ); float[][] Squ = SeqOf( qu, Ou ); int nFu = 0; while( nFu < Squ.Length && ReferenceEquals( Squ[nFu], Seqs[qu][nFu] ) ) nFu++; if( nFu == Squ.Length ) continue; nT++; double fNu = Sum3( qu, nFu, Squ ); if( fNu < fLow ) fLow = fNu; if( fNu < 1.5 ) nNear++;
							if( fNu > 0 && fNu > S.Cost - (0.3 + 1.5 * (1 - (nT % 20000) / 20000.0)) * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) continue;
							TakeOver( qu ); Seqs[qu] = Squ; UnO[ku] = Ou; S.Cost = fNu; if( fNu > 0 ) continue; nHit++; foreach( int k in Tmp.Keys.ToList() ) if( !C[k].Right( Tmp[k], Tmp[k].ToArray() ) ) { S.Cost = 30; Tmp[k] = new List<int>( C[k].Cur ); if( nHit < 40 ) Console.WriteLine( "    a hit, but kind {0} is not right", k ); } if( S.Cost > 0 ) S.Cost = Afresh(); continue;
						}
						int kk = Kc[Math.Max( Rnd.Next( Kc.Length ), Rnd.Next( Kc.Length ) )]; Ctx c = C[kk]; var O = Tmp[kk]; var H = In1[kk]; bool bSm = Rnd.Next( 4 ) > 0; bool bBig = Rnd.Next( 3 ) == 0; if( bBig ) bSm = false; int nMv = bBig ? 20 + Rnd.Next( 400 ) : bSm ? 1 : 1 + Rnd.Next( 6 ); bool bAny = false;		// (a small move seldom changes the sum: many corners lie on round numbers; so whole stretches too)
						 var Old = new List<int>( O );
						for( int m = 0; m < nMv; m++ ) {
							int a = Rnd.Next( O.Count ); int x0 = O[a]; if( !H.Contains( x0 ) ) continue; HashSet<int> hx; if( !Heads.TryGetValue( kk * 1000000L + x0, out hx ) ) continue; int nDir = Rnd.Next( 2 ) * 2 - 1, nGo = 1 + Rnd.Next( bSm ? 3 : bBig ? 120 : 40 ), b = a;
							while( nGo-- > 0 && b + nDir >= 0 && b + nDir < O.Count ) { HashSet<int> hy; int y0 = O[b + nDir]; if( Heads.TryGetValue( kk * 1000000L + y0, out hy ) && hy.Overlaps( hx ) ) break; if( c.After[x0].Contains( y0 ) && nDir > 0 || c.After[y0].Contains( x0 ) && nDir < 0 ) break; O[b] = y0; b += nDir; } if( b != a ) { O[b] = x0; bAny = true; }
						}
						if( nT > 0 && nT % (bSafe ? 2000000000 : nOnlyK < 0 ? 200000 : 15000) == 0 && nT != nShook ) {
							// (no order of these: one of the volume's materials walked to another of its own, its average right again)
							nShook = nT; var Mv = Ms.Values.Where( q => q.Kind == -1 && q.Vol == nV && q.Cost == 0 && (nOnlyK < 0 || q.Ks.Contains( nOnlyK )) && q.Ks.All( k => C.ContainsKey( k ) ) && q.Ls.Sum( l => Li[l].Key.In.Count ) > 20 ).ToArray(); if( Mv.Length > 0 ) { Mv = Mv.OrderBy( q => S.Ks.IndexOf( q.Ks[0] ) ).ToArray(); Mend( Mv[bSafe ? Math.Max( Rnd.Next( Mv.Length ), Rnd.Next( Mv.Length ) ) : Rnd.Next( Mv.Length )], bSafe ? 4000 : 20000, bSafe ? 1 + Rnd.Next( 40 ) : 40 );		// (the late ones first: the sum is coarse before them)
							 foreach( int k in Kc ) Tmp[k] = new List<int>( C[k].Cur ); foreach( int k in S.Ks ) FlatT[k] = Flat[nV * 1000L + k]; S.Cost = Afresh(); nT++; if( S.Cost < fLow ) fLow = S.Cost; if( S.Cost < 1.5 ) nNear++; }
							continue;
						}
						if( !bAny ) continue; nT++; var Fu = new List<int>( Ord[kk] ); for( int z = 0; z < c.Slots.Length; z++ ) Fu[c.Slots[z]] = O[z]; int qk = S.Ks.IndexOf( kk ); float[][] Sq0 = SeqOf( qk, Fu ); int nF = 0; while( nF < Sq0.Length && ReferenceEquals( Sq0[nF], Seqs[qk][nF] ) ) nF++;
						Told[kk][0]++; if( nF == Sq0.Length ) { Told[kk][1]++; continue; } double fNew = Sum3( qk, nF, Sq0 ); if( fNew != S.Cost ) Told[kk][2]++; if( fNew < fLow ) fLow = fNew; if( fNew < 1.5 ) nNear++;
						// (near retail's sum kept, hotter and cooler by turns: a plain walk meets it once in tens of millions)
						if( fNew > 0 && fNew > S.Cost - (0.3 + 1.5 * (1 - (nT % 20000) / 20000.0)) * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) { Tmp[kk] = Old; continue; }
						if( bSafe && (Told[kk][3] > 0 || Told[kk][4] < 300) && !c.Right( O, O.Where( ( x0, n0 ) => x0 != Old[n0] ).ToArray() ) ) { Tmp[kk] = Old; Told[kk][3]++; continue; }		// (a kind never refused in 300 moves has no charts: only checked at a hit; -safe: every order on the way keeps its lists and charts)
						Told[kk][4]++; TakeOver( qk ); Seqs[qk] = Sq0; S.Cost = fNew;
						if( S.Cost == 0 ) { nHit++; foreach( int k in Tmp.Keys.ToList() ) if( !C[k].Right( Tmp[k], Tmp[k].ToArray() ) ) { S.Cost = 30; Tmp[k] = new List<int>( C[k].Cur ); if( nHit < 40 ) Console.WriteLine( "    a hit, but kind {0} is not right", k ); } if( S.Cost > 0 ) S.Cost = Afresh(); }
					}
					if( S.Cost == 0 ) { foreach( int k in Tmp.Keys.ToList() ) Put( C[k], Tmp[k] ); foreach( int k in UnO.Keys ) { Ord[k] = UnO[k]; foreach( int v in KindsOf.Keys ) if( Pc.ContainsKey( v * 1000L + k ) ) Flat[v * 1000L + k] = Lay( v * 1000L + k, Ord[k] ); } } else S.Cost = Eval( S, -1, null ); if( S.Cost != 0 && bSafe ) foreach( int k in Ka ) Put( C[k], C[k].Cur ); if( bSafe ) Console.WriteLine( "    any material: {0} moves, {1} changed the sum, {2} refused, {3} taken", nAny, nAnyCh, nAnyNo, nAnyIn );
					foreach( int k in Kc ) Console.WriteLine( "    kind {0}: {1} moves, {2} with no change of the sequence, {3} changed the sum, {4} refused by lists or charts, {5} taken", k, Told[k][0], Told[k][1], Told[k][2], Told[k][3], Told[k][4] );
					Console.WriteLine( "  {0}: {1} ({2} orders, {3} hits, {4} s; kinds {5})", S.Name, S.Cost == 0 ? "right" : "not found, lowest " + fLow.ToString( "0.0" ) + " near " + nNear, nT, nHit, Ck.ElapsedMilliseconds / 1000, string.Join( " ", Kc ) ); Console.Out.Flush();
				}
				foreach( Sum S in All ) S.Cost = Eval( S, -1, null ); fCur = All.Sum( S => S.Cost ); Tell( "each" );
			}
			var Best = Ord.ToDictionary( q => q.Key, q => new List<int>( q.Value ) ); double fBest = fCur; var Clock = System.Diagnostics.Stopwatch.StartNew(); long nTry = 0, nAsk = 0, nTook = 0; long nTold = 60000;
			while( fCur > 0 && Clock.ElapsedMilliseconds < nSecs * 1000L ) {
				double fHeat = 0.15 + 1.2 * (1 - (Clock.ElapsedMilliseconds % 30000) / 30000.0); nTry++; if( Clock.ElapsedMilliseconds > nTold ) { nTold += 60000; Console.WriteLine( "  {0} s: {1} tries, {2} asked, {3} taken; off {4:0.0}, best {5:0.0}", Clock.ElapsedMilliseconds / 1000, nTry, nAsk, nTook, fCur, fBest ); Console.Out.Flush(); }
				Sum Bad = null; { var Bd = All.Where( S => S.Cost > 0 ).ToList(); if( Bd.Count == 0 ) break; Bad = Bd[Rnd.Next( Bd.Count )]; } int kk = Bad.Ks[Rnd.Next( Bad.Ks.Count )]; Ctx c; if( !C.TryGetValue( kk, out c ) || c.Slots.Length < 2 ) continue;
				int[] Run1; List<int> O; Tied.Cls Tc = null; List<int> Tp = null;
				if( c.Tie != null ) { Tc = c.Tie.C[Rnd.Next( c.Tie.C.Count )]; Tp = c.Tie.Move( Tc, Rnd, 40 ); if( Tp == null ) continue; var P0 = Tc.Pi; Tc.Pi = Tp; O = c.Tie.Build(); Tc.Pi = P0; int f0a = 0, f1a = Tp.Count - 1; while( P0[f0a] == Tp[f0a] ) f0a++; while( P0[f1a] == Tp[f1a] ) f1a--; Run1 = Tc.Copy.SelectMany( m => Enumerable.Range( f0a, f1a - f0a + 1 ).Select( i => m[Tp[i]] ) ).Where( c.Tie.Slots.Contains ).ToArray(); if( Run1.Length == 0 ) continue; }
				else {
				int[] Its = Pc[Bad.Vol * 1000L + kk].SelectMany( q => q.Keys ).Distinct().ToArray(); int nIt = Its[Rnd.Next( Its.Length )], a = c.Cur.IndexOf( nIt ); if( a < 0 ) continue; int nLen = Rnd.Next( 3 ) == 0 ? 1 + Rnd.Next( 4 ) : 1; if( a + nLen > c.Cur.Count ) continue;
				Run1 = c.Cur.GetRange( a, nLen ).ToArray(); O = new List<int>( c.Cur ); O.RemoveRange( a, nLen ); int[] anB = new int[2]; c.Bounds( O, Run1, anB ); if( anB[1] <= anB[0] ) continue; int nLo = Math.Max( anB[0], a - 40 ), nHi = Math.Min( anB[1], a + 40 ), b = nLo + Rnd.Next( nHi - nLo + 1 ); if( b == a ) continue; O.InsertRange( b, Run1 );
				}
				var Fu = new List<int>( Ord[kk] ); for( int z = 0; z < c.Slots.Length; z++ ) Fu[c.Slots[z]] = O[z];
				var Vn = KindsOf.Keys.Where( v => Pc.ContainsKey( v * 1000L + kk ) && Run1.Any( i => Pc[v * 1000L + kk].Any( q => q.ContainsKey( i ) ) ) ).ToList(); var Nw = Vn.ToDictionary( v => v, v => Lay( v * 1000L + kk, Fu ) ); NewL = new Dictionary<long, float[]>(); for( int l = 0; l < Li.Count; l++ ) if( Li[l].Value.ContainsKey( kk ) && Run1.Any( i => Li[l].Value[kk].Any( q => q.ContainsKey( i ) ) ) ) NewL[l * 1000L + kk] = LayL( l, kk, Fu ); double fNew = fCur; var Cs = new List<KeyValuePair<Sum, double>>();
				foreach( Sum S in By[kk] ) { float[] A; if( !Nw.TryGetValue( S.Vol, out A ) ) continue; double q = Eval( S, kk, A ); Cs.Add( new KeyValuePair<Sum, double>( S, q ) ); fNew += q - S.Cost; }
				if( fNew > fCur - fHeat * Math.Log( Math.Max( 1e-9, Rnd.NextDouble() ) ) ) continue; nAsk++; if( !c.Right( O, Run1 ) ) continue;
				nTook++; if( Tc != null ) Tc.Pi = Tp; c.Cur = O; Ord[kk] = Fu; foreach( var q in Nw ) Flat[q.Key * 1000L + kk] = q.Value; foreach( var q in NewL ) FlatL[q.Key] = q.Value; foreach( var q in Cs ) q.Key.Cost = q.Value; fCur = fNew; if( fCur < fBest - 1e-9 ) { fBest = fCur; Best = Ord.ToDictionary( q => q.Key, q => q.Value ); }
			}
			NewL = null; for( int l = 0; l < Li.Count; l++ ) foreach( int k in Li[l].Value.Keys ) FlatL[l * 1000L + k] = LayL( l, k, Best[k] );
			foreach( long n in Pc.Keys.ToList() ) Flat[n] = Lay( n, Best[(int)(n % 1000)] ); foreach( Sum S in All ) S.Cost = Eval( S, -1, null ); Tell( nTry + " tries, " + nAsk + " asked, " + nTook + " taken" );
			// (written: the best order, kind by kind)
			Directory.CreateDirectory( asArgs[3] ); var Mo = f0.Segments.SelectMany( q => q.Materials.Select( m => new { q, m } ) ).ToList(); for( int k = 0; k < nK; k++ ) { var I = Mo[k].q.Indices; int n0 = (int)Mo[k].m.FirstIndex; uint[] Old = I.GetRange( n0, (int)Mo[k].m.NumIndices ).ToArray(); for( int z = 0; z < Best[k].Count; z++ ) for( int c = 0; c < 3; c++ ) I[n0 + 3 * z + c] = Old[3 * Best[k][z] + c]; }
			File.WriteAllBytes( Path.Combine( asArgs[3], sWorld + ".wld" ), f0.Write() ); File.Copy( Path.Combine( asArgs[2], sWorld + ".aid" ), Path.Combine( asArgs[3], sWorld + ".aid" ), true ); return 0;
		}
	}
}
