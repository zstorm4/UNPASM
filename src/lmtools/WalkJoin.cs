//////////////////////////////////////////////////////////////////////////////////////
// WalkJoin.cs - lmtools walkjoin: where in a kind the triangles stand that retail has and the designers' file has not (Comm 3's terrain).  Such a triangle, cut
//   at the cells, stands in the lists of several volumes, and each list tells of its place; the lists are asked all together.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// walkjoin <mst> <folder of walk .wld> <folder of data files> <out folder> <world> <kind number> -fixed <folder of a .wld with the designers' triangles> [-all]
//   [-runs n] [-seed n]: the kind's items that are no triangle of the designers' are moved about (annealed) until every list the kind has pieces in
//   comes out as compiled; the others keep their order among each other (-all: any may move).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/24/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class WalkJoin {
		class One {
			public KindOrder.ListIn L; public Dictionary<int, List<int[]>> Of = new Dictionary<int, List<int[]>>(); public ListRun Run; public List<int[]> T; public int nList, nLo; public Dictionary<ulong, int> Face = new Dictionary<ulong, int>();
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

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = s => { int i = Array.IndexOf( asArgs, s ); return i > 0 ? asArgs[i + 1] : null; };
			bool bAll = asArgs.Contains( "-all" ); int nRuns = int.Parse( Opt( "-runs" ) ?? "0" ), nSeed = int.Parse( Opt( "-seed" ) ?? "1" ); string sWorld = asArgs[5].ToLowerInvariant(); int nKind = int.Parse( asArgs[6] ); Directory.CreateDirectory( asArgs[4] );
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && x.Base.ToLowerInvariant() == sWorld ); XbWorld w = XbWorld.Read( M, e );
				ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[2], sWorld + ".wld" ) ) ); var Whence = new Dictionary<ApeMaterial, List<int[]>>(); KindOrder.Both.Clear(); WalkLists.Tag( f );
				ApeFile p = WalkLists.Cut( f, M.Read( e ), KindOrder.Both, Whence ); ApeMaterial Mine = f.Segments.SelectMany( s => s.Materials ).ElementAt( nKind ); ApeSegment sg = f.Segments.First( s => s.Materials.Contains( Mine ) );
				// (the designers' triangles by place)
				var Theirs = new HashSet<string>(); Func<Vec3, string> At = v => Math.Round( v.X * 100 ) + "," + Math.Round( v.Y * 100 ) + "," + Math.Round( v.Z * 100 ); Func<IEnumerable<Vec3>, string> Key = v => string.Join( "|", v.Select( At ).OrderBy( x => x, StringComparer.Ordinal ) );
				if( Opt( "-fixed" ) != null ) foreach( ApeSegment s in ApeFile.Read( File.ReadAllBytes( Path.Combine( Opt( "-fixed" ), sWorld + ".wld" ) ) ).Segments ) for( int i = 0; i + 2 < s.Indices.Count; i += 3 ) Theirs.Add( Key( Enumerable.Range( 0, 3 ).Select( k => s.Verts[(int)s.Indices[i + k]].Pos ) ) );
				Func<int, bool> IsFree = i => bAll || !Theirs.Contains( Key( Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)Mine.FirstIndex + i * 3 + k]].Pos ) ) );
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
					var Clip = new PasmClip( aWorld ); int nTurned = 0;
					foreach( var kv in Want ) {
						int n0 = (int)Mine.FirstIndex + kv.Key * 3, nTop = -1, nR = 0; ApeVert[] v = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[n0 + k]] ).ToArray();
						for( int q = 0; q < 3; q++ ) {
							PasmClip.Vert[] t = Enumerable.Range( 0, 3 ).Select( k => v[(q + k) % 3] ).Select( y => new PasmClip.Vert { P = y.Pos, A = new[] { y.Norm.X, y.Norm.Y, y.Norm.Z, y.U[0], y.V[0], y.A } } ).ToArray(); int n = 0;
							foreach( PasmClip.Piece y in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) { string[] c = y.V.Select( z => Fine( z.P ) ).ToArray(); string sHas; if( kv.Value.TryGetValue( string.Join( "|", c.OrderBy( z => z, StringComparer.Ordinal ) ), out sHas ) ) n += sHas == c[0] ? 101 : 100; }
							if( n > nTop ) { nTop = n; nR = q; }
						}
						if( nTop != kv.Value.Count * 101 ) Console.WriteLine( "  item {0}: {1} of {2} pieces found, {3} from the right corner (first corner {4}): {5}", kv.Key, nTop / 100, kv.Value.Count, nTop % 100, nR, string.Join( " ", v.Select( y => y.Pos.ToString() ) ) );
						if( nR == 0 ) continue;
						uint[] i0 = { sg.Indices[n0], sg.Indices[n0 + 1], sg.Indices[n0 + 2] }; for( int k = 0; k < 3; k++ ) sg.Indices[n0 + k] = i0[(nR + k) % 3];
						Turn[kv.Key] = nR; nTurned++;
					}
					if( nTurned > 0 ) { Whence.Clear(); KindOrder.Both.Clear(); p = WalkLists.Cut( f, aWorld, KindOrder.Both, Whence ); }
					Console.WriteLine( "  {0} of {1} cut triangles turned to another first corner", nTurned, Want.Count );
				}
				foreach( KindOrder.ListIn L in KindOrder.Lists( p, w ) ) {
					if( L.In.Count != L.Want.Count || !Enumerable.Range( 0, L.In.Count ).All( k => Whence[L.FromM[k].M][L.From[k]][0] == nKind ) || KindOrder.Both.Contains( L.M.M ) ) { if( Enumerable.Range( 0, L.In.Count ).Any( k => Whence[L.FromM[k].M][L.From[k]][0] == nKind ) ) Console.WriteLine( "  {0}: of two kinds, two-sided or not whole: not asked", KindOrder.KeyOf( L ) ); continue; }
					var o = new One { L = L, nList = L.C.ListTriCount, nLo = KindOrder.LoOf( L ) }; ushort[] anIB = L.Mesh.IBs[L.C.IB]; List<int[]> In = KindOrder.CornersOf( L, L.In );
					o.T = L.C.Strips.Select( s => Enumerable.Range( s.Start, s.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList(); for( int k = 0; k < o.nList; k++ ) o.Face[_K( L.Want[k] )] = k;
					for( int k = 0; k < L.In.Count; k++ ) {
						int[] x = Whence[L.FromM[k].M][L.From[k]]; List<int[]> h; if( !o.Of.TryGetValue( x[1], out h ) ) { o.Of[x[1]] = h = new List<int[]>(); o.FromOf[x[1]] = new List<int>(); } o.FromOf[x[1]].Add( L.From[k] );
						if( x[3] == 1 ) { h.Add( In[k] ); Turn[x[1]] = Array.IndexOf( L.In[k], In[k][0] ); } else h.Add( L.In[k] );
					}
					o.Run = ListRun.Fresh( L.Want.ToArray(), o.nList, o.T ); Lists.Add( o );
				}
				int[] Slots = Lists.SelectMany( o => o.Of.Keys ).Distinct().OrderBy( x => x ).ToArray(); List<int> Free = Slots.Where( IsFree ).ToList(); var In0 = Slots.ToDictionary( x => x, x => Lists.Where( o => o.Of.ContainsKey( x ) ).ToList() );
				Func<One, List<int>, int> Ask = ( o, O ) => _Cost( o, O.Where( o.Of.ContainsKey ).SelectMany( x => o.Of[x] ).ToList() );
				var Cur = Slots.ToList(); foreach( One o in Lists ) o.Cost = Ask( o, Cur ); int nCur = Lists.Sum( o => o.Cost );
				Console.WriteLine( "{0} kind {1}: {2} lists, {3} items in them, {4} not the designers'; cost {5}: {6}", sWorld, nKind, Lists.Count, Slots.Length, Free.Count, nCur, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => KindOrder.KeyOf( o.L ) + ":" + o.Cost ) ) );
				int nWalk = int.Parse( Opt( "-sums" ) ?? "0" ); if( Free.Count == 0 || (nCur == 0 && nWalk == 0) ) return 0;
				// (-links: what the lists say for certain of one item before another: a face that alone can bring a vertex in stands before every face with a
				// later one, and a collision packet has its faces in their order.  The order now, moved no more than those ask)
				Dictionary<int, HashSet<int>> After = null, Before = null;
				if( asArgs.Contains( "-links" ) ) {
					After = Slots.ToDictionary( x => x, x => new HashSet<int>() ); int nHard = 0; Action<int, int, string> Link = ( a, b, sWhy ) => { if( a != b && After[a].Add( b ) ) nHard++; };
					foreach( One o in Lists ) {
						var Faces = o.Of.SelectMany( x => x.Value.Select( t => new { Item = x.Key, T = t } ) ).ToList();
						foreach( int u in Faces.SelectMany( x => x.T ).Where( i => i >= o.nLo ).Distinct().ToList() ) {
							// (the faces that can bring u in: every vertex they have over u is the next after it, in their own order)
							var Can = Faces.Where( x => x.T.Contains( u ) ).Where( x => { int nNext = u; for( int k = Array.IndexOf( x.T, u ) + 1; k < 3; k++ ) if( x.T[k] > u ) { if( x.T[k] != nNext + 1 ) return false; nNext++; } for( int k = 0; k < Array.IndexOf( x.T, u ); k++ ) if( x.T[k] > u ) return false; return true; } ).Select( x => x.Item ).Distinct().ToList();
							if( Can.Count != 1 ) continue;
							foreach( var g in Faces ) if( g.Item != Can[0] && (g.T.Max() > u || g.T.Contains( u )) ) Link( Can[0], g.Item, "vertex" );
						}
						// (a list under 12 is the order itself)
						if( o.L.Want.Count < 12 ) for( int k = 1; k < o.L.Want.Count; k++ ) Link( Faces.First( x => _K( x.T ) == _K( o.L.Want[k - 1] ) ).Item, Faces.First( x => _K( x.T ) == _K( o.L.Want[k] ) ).Item, "short" );
						foreach( var P in KindOrder.PacketsOf( o.L, Faces.Select( x => x.T ).ToList() ) ) for( int k = 1; k < P.Count; k++ ) Link( Faces[P[k - 1]].Item, Faces[P[k]].Item, "packet" );
					}
					var In = Slots.ToDictionary( x => x, x => 0 ); foreach( var kv in After ) foreach( int b in kv.Value ) In[b]++;
					var Left = Cur.ToList(); var O = new List<int>(); int nBroken = 0;
					while( Left.Count > 0 ) { int x = Left.FindIndex( y => In[y] == 0 ); if( x < 0 ) { nBroken++; x = Enumerable.Range( 0, Left.Count ).OrderBy( y => In[Left[y]] ).ThenBy( y => y ).First(); } int a = Left[x]; Left.RemoveAt( x ); O.Add( a ); foreach( int b in After[a] ) if( Left.Contains( b ) ) In[b]--; }
					int nWas = nCur; foreach( One o in Lists ) o.Cost = Ask( o, O ); int nThen = Lists.Sum( o => o.Cost );
					Console.WriteLine( "  {0} links, {1} against each other; the order they ask for: cost {2} (was {3}): {4}", nHard, nBroken, nThen, nWas, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => KindOrder.KeyOf( o.L ) + ":" + o.Cost ) ) );
					if( nWas > 0 ) { Cur = O; nCur = nThen; } else foreach( One o in Lists ) o.Cost = 0;		// (an order that is right already is left as it is)
					Before = Slots.ToDictionary( x => x, x => new HashSet<int>() ); foreach( var kv in After ) foreach( int b in kv.Value ) Before[b].Add( kv.Key );
				}
				// (where a run may stand among the others, by the links)
				Action<List<int>, int[], int[]> Bounds = ( Rest, Run, an ) => { an[0] = 0; an[1] = Rest.Count; if( After == null ) return; var A = new HashSet<int>( Run.SelectMany( x => Before[x] ) ); var B = new HashSet<int>( Run.SelectMany( x => After[x] ) ); for( int k = 0; k < Rest.Count; k++ ) { if( A.Contains( Rest[k] ) ) an[0] = k + 1; if( an[1] == Rest.Count && B.Contains( Rest[k] ) ) an[1] = k; } };
				Func<int[], bool> Turns = Run => { if( After == null ) return true; for( int a = 0; a < Run.Length; a++ ) for( int b = a + 1; b < Run.Length; b++ ) if( After[Run[a]].Contains( Run[b] ) ) return false; return true; };
				var Rnd = new Random( nSeed ); List<int> Best = new List<int>( Cur ); int nBest = nCur; var FreeSet = new HashSet<int>( Free );
				// (first each free item, and each run of them, at every place in turn, the best taken, until none helps; then again from a shaken order)
				Func<List<int>, int[], int> With = ( O, Items ) => { int n = nCur; foreach( One o in Items.SelectMany( x => In0[x] ).Distinct() ) n += Ask( o, O ) - o.Cost; return n; };
				Action<List<int>> Take = O => { Cur = O; foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = Lists.Sum( o => o.Cost ); if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); } };
				int nRounds = int.Parse( Opt( "-rounds" ) ?? "0" );
				for( int nRound = 0; nRound < nRounds && nBest > 0; nRound++ ) {
					if( nRound > 0 ) {
						var O = new List<int>( Best ); for( int k = 0; k < 2 + Rnd.Next( 8 ); k++ ) { int x = Free[Rnd.Next( Free.Count )]; O.Remove( x ); int[] anB = new int[2]; Bounds( O, new[] { x }, anB ); O.Insert( anB[0] + Rnd.Next( anB[1] - anB[0] + 1 ), x ); }
						Take( O );
					}
					for( bool bAny = true; bAny && nCur > 0; ) {
						bAny = false;
						foreach( int nItem in Free.OrderBy( x => Rnd.Next() ).ToList() ) for( int nLen = 1; nLen < 5; nLen++ ) {
							int a = Cur.IndexOf( nItem ); if( a + nLen > Cur.Count || !Cur.GetRange( a, nLen ).All( FreeSet.Contains ) ) break;
							int[] Run = Cur.GetRange( a, nLen ).ToArray(); var Near = new HashSet<int>( Run.SelectMany( x => In0[x] ).SelectMany( o => o.Of.Keys ) ); var Rest = new List<int>( Cur ); Rest.RemoveRange( a, nLen ); int nLow = nCur; List<int> Low = null;
							int[] anB = new int[2]; Bounds( Rest, Run, anB ); bool bTurns = nLen > 1 && Turns( Run );
							for( int b = anB[0]; b <= anB[1]; b++ ) {
								if( b == a || (b > 0 && !Near.Contains( Rest[b - 1] )) ) continue;		// (between two that share no list with it nothing changes)
								for( int nBack = 0; nBack < (bTurns ? 2 : 1); nBack++ ) { var O = new List<int>( Rest ); O.InsertRange( b, nBack == 0 ? Run : Run.Reverse() ); int n = With( O, Run ); if( n < nLow ) { nLow = n; Low = O; } }
							}
							if( Low != null ) { Take( Low ); bAny = true; }
						}
					}
					Console.WriteLine( "  round {0}: {1}, best {2}: {3}", nRound, nCur, nBest, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => KindOrder.KeyOf( o.L ) + ":" + o.Cost ) ) ); Console.Out.Flush();
				}
				for( int n = 0; n < nRuns && nBest > 0; n++ ) {
					int nQ = Math.Max( 1, nRuns / 4 ); double fHeat = double.Parse( Opt( "-heat" ) ?? "2.5", System.Globalization.CultureInfo.InvariantCulture ) * (1.0 - (double)(n % nQ) / nQ) + 0.15; if( n % nQ == 0 && n > 0 ) { Cur = new List<int>( Best ); foreach( One o in Lists ) o.Cost = Ask( o, Cur ); nCur = nBest; }
					int nItem = Free[Rnd.Next( Free.Count )], a = Cur.IndexOf( nItem ), nLen = 1; if( Rnd.Next( 3 ) == 0 ) while( nLen < 6 && a + nLen < Cur.Count && FreeSet.Contains( Cur[a + nLen] ) && Rnd.Next( 3 ) > 0 ) nLen++;
					List<int> Run = Cur.GetRange( a, nLen ); One Of = In0[nItem][Rnd.Next( In0[nItem].Count )]; List<int> K = Of.Of.Keys.Where( x => !Run.Contains( x ) ).ToList(); if( K.Count == 0 ) continue;
					var O = new List<int>( Cur ); O.RemoveRange( a, nLen ); int b = O.IndexOf( K[Rnd.Next( K.Count )] ) + Rnd.Next( 2 ); if( nLen > 1 && Rnd.Next( 4 ) == 0 ) Run.Reverse(); O.InsertRange( b, Run );
					var Hit = Run.SelectMany( x => In0[x] ).Distinct().ToList(); int[] an = Hit.Select( o => Ask( o, O ) ).ToArray(); int nNow = nCur + an.Sum() - Hit.Sum( o => o.Cost );
					if( nNow > nCur && Rnd.NextDouble() >= Math.Exp( (nCur - nNow) / fHeat ) ) continue;
					Cur = O; for( int k = 0; k < Hit.Count; k++ ) Hit[k].Cost = an[k]; nCur = nNow; if( nCur < nBest ) { nBest = nCur; Best = new List<int>( Cur ); }
				}
				// (-sums: the materials' average positions, every corner added in the source's order in single floats: among the orders all the lists allow)
				if( nWalk > 0 && nBest == 0 ) {
					var Mats = Lists.GroupBy( o => o.L.M ).Where( g => g.First().L.Mesh.Materials[g.Key.Compiled].Clusters.Count == g.Count() ).ToList(); Console.WriteLine( "  {0} compiled materials all in these lists", Mats.Count );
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
					long nHeld = 0; int nTry = 0;
					for( ; nTry < nWalk && nLow > 0; nTry++ ) {
						int nItem = Moves[Rnd.Next( Moves.Length )], a = Cur.IndexOf( nItem ), nLen = 1 + (Rnd.Next( 3 ) == 0 ? Rnd.Next( 4 ) : 0); if( a + nLen > Cur.Count ) continue;
						int[] Run = Cur.GetRange( a, nLen ).ToArray(); var O = new List<int>( Cur ); O.RemoveRange( a, nLen ); int[] anB = new int[2]; Bounds( O, Run, anB ); if( anB[1] < anB[0] ) continue; int b = anB[0] + Rnd.Next( anB[1] - anB[0] + 1 ); if( b == a ) continue; O.InsertRange( b, Run );
						if( Run.SelectMany( x => In0[x] ).Distinct().Any( o => Still.Contains( o ) ? !O.Where( o.Of.ContainsKey ).SequenceEqual( Seq0[o] ) : Ask( o, O ) != 0 ) ) continue;
						nHeld++; int n = Off( O ).Where( ( q, m ) => !Hold.Contains( m ) ).Sum(); if( n > nNowOff + (Rnd.Next( 20 ) == 0 ? 12 : 3) ) continue; Cur = O; nNowOff = n; if( n < nLow ) { nLow = n; Best = new List<int>( O ); }
					}
					Console.WriteLine( "  {0} orders tried, {1} right in every list; averages now off by {2} steps", nTry, nHeld, nLow );
				}
				foreach( One o in Lists ) o.Cost = Ask( o, Best );
				Console.WriteLine( "  cost {0}: {1}; right: {2} of {3} lists", nBest, string.Join( " ", Lists.Where( o => o.Cost > 0 ).Select( o => KindOrder.KeyOf( o.L ) + ":" + o.Cost ) ), Lists.Count( o => KindOrder.Right( o.L, Best.Where( o.Of.ContainsKey ).SelectMany( x => o.Of[x] ).ToList() ) ), Lists.Count );
				WalkLists.PutItems( Path.Combine( asArgs[3], sWorld + ".txt" ), Path.Combine( asArgs[4], sWorld + ".txt" ), f, nKind, Slots, Best.Select( x => { int r; Turn.TryGetValue( x, out r ); return new[] { x, r }; } ).ToList() );
			}
			return 0;
		}
	}
}
