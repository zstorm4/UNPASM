//////////////////////////////////////////////////////////////////////////////////////
// JointOrder.cs - lmjoint: one source order for a world's strips and its lightmap charts.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/24/26 Claude      Created.
// 12/25/26 Claude      The chart rules walkjoin asks (ChartVol: Rings, May, Cost), kindcharts; W4's last -sums work merged (96c7cc4).
// 12/25/26 Claude      ChartsOf: five rings of triangles about a volume, not two.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class JointOrder {
		// One of retail's charts, read from the lightmap coordinates: the triangles whose corners lie at one offset on the page...
		internal class RChart { public List<int> Tris = new List<int>(); public int U, V, W, H, Rank = int.MaxValue; public bool Whole = true, Squeezed; public List<RChart> Under = new List<RChart>(); }		// (Under: those lower in its columns: begun after it they would lie buried)

		// The place pasm's packing gives a box now (the lowest, of several the left-most); Top is each column's height...
		static bool _Place( int[] Top, int W, int H, int w, int h, out int nAt, out int nLow ) {
			nAt = -1; nLow = H;
			for( int x = 0; x + w <= W; x++ ) {
				int n = 0; bool bOk = true;
				for( int k = 0; k < w; k++ ) { if( Top[x + k] >= nLow ) { bOk = false; x += k; break; } if( Top[x + k] > n ) n = Top[x + k]; }
				if( bOk ) { nAt = x; nLow = n; }
			}
			return nAt >= 0 && nLow + h <= H;
		}

		class World {
			public ApeFile F; public XbWorld W; public List<KindOrder.ListIn> Lists; public List<LightPack.Tri> T; public double Lumel; public Mst M; public string Aid;
			public Dictionary<Tuple<int, int, int, bool>, Tuple<KindOrder.ListIn, int>> Of = new Dictionary<Tuple<int, int, int, bool>, Tuple<KindOrder.ListIn, int>>();
			public Dictionary<string, XbTex> Tex = new Dictionary<string, XbTex>( StringComparer.OrdinalIgnoreCase );
		}

		// The charts one kind of whole triangles begins, volume by volume, for walkjoin: retail's charts, what each needs begun before it (without it the packing
		// never gives the other its place), and which of its triangles may begin it...
		public class ChartVol {
			public int Vol; public Dictionary<int, List<int>> Of = new Dictionary<int, List<int>>(); public List<int[]> Links = new List<int[]>(); public int Charts, Stuck;
			// (the volume laid out in full, neighbours' links and all, with the kind's triangles in this order: how many are not where retail has them.  The links
			// are found over the volumes' triangles in order, three to a triangle, so those of other volumes about this one are in it)
			internal List<LightPack.Tri> Tn; internal List<int> No; internal Dictionary<int, RChart> OfAll; internal double Lumel; internal int First0, First1, N0, N1;
			internal int PgW, PgH; internal Dictionary<int, List<int[]>> m_Pairs; internal Dictionary<int, HashSet<int>> Req = new Dictionary<int, HashSet<int>>(); internal void Rings() { if( m_Pairs == null ) _Pair(); } public bool bFull;
			void _Pair() {
				var G = new Dictionary<Tuple<int, int, int>, List<int>>(); const double EPS = 0.01; Func<float, int> Cell = x => (int)Math.Floor( x / 0.05 ); m_Pairs = No.ToDictionary( i => i, i => new List<int[]>() );
				foreach( int i in No ) for( int c = 0; c < 3; c++ ) { var k = Tuple.Create( Cell( All[i].P[3 * c] ), Cell( All[i].P[3 * c + 1] ), Cell( All[i].P[3 * c + 2] ) ); List<int> L; if( !G.TryGetValue( k, out L ) ) G[k] = L = new List<int>(); if( !L.Contains( i ) ) L.Add( i ); }
				Func<int, int, int> EdgeOf = ( c0, c1 ) => (c0 == 0 && c1 == 1) || (c0 == 1 && c1 == 0) ? 0 : (c0 + c1 == 3 ? 1 : 2);
				foreach( int i in No ) {
					var Near = new HashSet<int>(); for( int c = 0; c < 3; c++ ) for( int dx = -1; dx <= 1; dx++ ) for( int dy = -1; dy <= 1; dy++ ) for( int dz = -1; dz <= 1; dz++ ) { List<int> L; if( G.TryGetValue( Tuple.Create( Cell( All[i].P[3 * c] ) + dx, Cell( All[i].P[3 * c + 1] ) + dy, Cell( All[i].P[3 * c + 2] ) + dz ), out L ) ) foreach( int j in L ) if( j != i ) Near.Add( j ); }
					foreach( int j in Near ) {
						int[] ci = new int[2], cj = new int[2]; int n = 0; float[] p = All[i].P, q = All[j].P;
						for( int a = 0; a < 3 && n < 2; a++ ) for( int b = 0; b < 3; b++ ) if( Math.Abs( (double)p[3 * a] - q[3 * b] ) < EPS && Math.Abs( (double)p[3 * a + 1] - q[3 * b + 1] ) < EPS && Math.Abs( (double)p[3 * a + 2] - q[3 * b + 2] ) < EPS ) { ci[n] = a; cj[n] = b; n++; break; }
						if( n == 2 && !LightPack.Apart( All[i], All[j] ) ) m_Pairs[i].Add( new[] { j, EdgeOf( ci[0], ci[1] ), EdgeOf( cj[0], cj[1] ) } );
					}
				}
			}
			// (walkjoind: a chart of other triangles than retail's counts first; until those are gone the places after them say nothing)
			public static bool ShapesFirst;
			public int Exact( List<int> O, HashSet<int> Hot = null ) {
				var P0 = new List<int>(); var P1 = new List<int>(); foreach( int i in O ) { List<int> L; if( Mine.TryGetValue( i, out L ) ) foreach( int t in L ) (Side[t] == 0 ? P0 : P1).Add( t ); }
				var Perm = No.ToList(); for( int k = 0; k < P0.Count; k++ ) Perm[Slot0[k]] = P0[k]; for( int k = 0; k < P1.Count; k++ ) Perm[Slot1[k]] = P1[k];
				if( bFull ) {
				var T = Perm.Select( i => All[i] ).ToList(); LightPack.Volume V = LightPack.Layout( T, LightPack.Neighbours( T ), Vol, Lumel ); int nBadF = 0;
				foreach( LightPack.Chart c in V.Charts ) { RChart r; bool bOk = OfAll.TryGetValue( Perm[c.Tris[0]], out r ) && r.U == c.U && r.V == c.V && r.Tris.Count == c.Tris.Count && c.Tris.All( t => { RChart q; return OfAll.TryGetValue( Perm[t], out q ) && q == r; } ); if( !bOk ) { if( nBadF == 0 && Environment.GetEnvironmentVariable( "W3_SAY" ) != null ) Console.WriteLine( "    vol {0} chart {1} of {2}: {3} tris at {4},{5}; retail {6}; page {7}x{8} lumel {9}", Vol, V.Charts.IndexOf( c ), V.Charts.Count, c.Tris.Count, c.U, c.V, r == null ? "-" : r.U + "," + r.V + " of " + r.Tris.Count, V.PageW, V.PageH, V.Lumel ); nBadF += c.Tris.Count; if( Hot != null ) foreach( int t in c.Tris ) { int h; if( ItemAt.TryGetValue( Perm[t], out h ) ) Hot.Add( h ); } } }
					return nBadF;
				}
				// (the same by hand: the pairs that share an edge are found once, each triangle takes its first three by the order; the charts then, and their places)
				if( m_Pairs == null ) _Pair();
				int nT = Perm.Count; var Rk = new Dictionary<int, int>( nT ); for( int k = 0; k < nT; k++ ) Rk[Perm[k]] = k; var E = new int[nT * 3]; for( int k = 0; k < E.Length; k++ ) E[k] = -1; var nFd = new int[nT]; var Nx = new List<int[]>();
				for( int k = 0; k < nT; k++ ) {
					if( nFd[k] >= 3 ) continue; Nx.Clear(); foreach( int[] q in m_Pairs[Perm[k]] ) { int r = Rk[q[0]]; if( r > k ) Nx.Add( new[] { r, q[1], q[2] } ); } if( Nx.Count > 1 ) Nx.Sort( ( a, b ) => a[0].CompareTo( b[0] ) );
					foreach( int[] q in Nx ) { if( nFd[k] >= 3 ) break; E[3 * k + q[1]] = q[0]; nFd[k]++; E[3 * q[0] + q[2]] = k; nFd[q[0]]++; }
				}
				var Unlike = new HashSet<int>(); var Taken = new bool[nT]; int[] Top = new int[PgW]; int nBad = 0; var Todo = new Stack<int>(); var Ct = new List<int>();
				for( int k0 = 0; k0 < nT; k0++ ) {
					LightPack.Tri t0 = All[Perm[k0]]; if( Taken[k0] || t0.Vol != Vol || t0.Unlit ) continue; float[] n0 = t0.N; int nAxis = LightPack._Axis( n0 ); Taken[k0] = true; Ct.Clear(); Ct.Add( Perm[k0] ); Todo.Push( k0 );
					while( Todo.Count > 0 ) { int k = Todo.Pop(); for( int e = 0; e < 3; e++ ) { int z = E[3 * k + e]; if( z < 0 || Taken[z] ) continue; LightPack.Tri tz = All[Perm[z]]; if( tz.Unlit || tz.Vol != Vol ) continue; float[] m = tz.N; float fDot = n0[0] * m[0] + n0[1] * m[1] + n0[2] * m[2]; if( !(fDot > 0.9f) || LightPack._Axis( m ) != nAxis ) continue; Taken[z] = true; Ct.Add( Perm[z] ); Todo.Push( z ); } }
					RChart r; bool bSame = OfAll.TryGetValue( Perm[k0], out r ) && r.Tris.Count == Ct.Count; if( bSame ) foreach( int t in Ct ) { RChart q; if( !OfAll.TryGetValue( t, out q ) || q != r ) { bSame = false; break; } }
					int w, h; if( bSame ) { w = r.W; h = r.H; } else { var c = new LightPack.Chart(); c.Tris = Ct.ToList(); LightPack._Boxes( All, new List<LightPack.Chart> { c }, (float)Lumel ); w = Math.Min( Math.Max( c.W, 6 ), PgW ); h = Math.Min( Math.Max( c.H, 6 ), PgH ); }
					int nAt, nLow; bool bFit = _Place( Top, PgW, PgH, w, h, out nAt, out nLow ); if( !bFit ) { nBad += 1000; break; } for( int k = 0; k < w; k++ ) Top[nAt + k] = nLow + h;
					if( !bSame || r.U != nAt || r.V != nLow ) { nBad += Ct.Count + (ShapesFirst && !bSame ? 5000 : 0); if( Hot != null ) foreach( int t in Ct ) { int hh; if( ItemAt.TryGetValue( t, out hh ) ) (ShapesFirst && !bSame ? Unlike : Hot).Add( hh ); } }
				}
				if( Hot != null && Unlike.Count > 0 ) { Hot.Clear(); Hot.UnionWith( Unlike ); }
				return nBad;
			}
			internal List<LightPack.Tri> All; internal Dictionary<int, List<int>> Mine = new Dictionary<int, List<int>>(); internal Dictionary<int, int> Side = new Dictionary<int, int>(), ItemAt = new Dictionary<int, int>(); internal List<int> Slot0 = new List<int>(), Slot1 = new List<int>();
			public bool HasItem( int i ) { return Mine.ContainsKey( i ); }
			// (the items with a corner at one of these items' corners)
			public HashSet<int> Round( HashSet<int> Hot ) { Func<int, IEnumerable<string>> C3 = t => Enumerable.Range( 0, 3 ).Select( c => Math.Round( All[t].P[3 * c] * 20 ) + "," + Math.Round( All[t].P[3 * c + 1] * 20 ) + "," + Math.Round( All[t].P[3 * c + 2] * 20 ) ); var S = new HashSet<string>( Hot.SelectMany( i => Mine[i] ).SelectMany( C3 ) ); return new HashSet<int>( Mine.Where( q => q.Value.SelectMany( C3 ).Any( S.Contains ) ).Select( q => q.Key ) ); }
			internal List<RChart> C; internal Page Begin; internal Dictionary<int, int[]> At = new Dictionary<int, int[]>(); internal HashSet<int> Bad = new HashSet<int>(); internal Dictionary<int, int> ChartOf = new Dictionary<int, int>();
			// (an order made item by item: whether this one may come next, its charts fitting now, and what it lays)
			Page m_Now; bool[] m_Seen; public void Start() { m_Now = Begin.Copy(); m_Seen = new bool[C.Count]; }
			public bool May( int nItem ) { List<int> L; if( !Of.TryGetValue( nItem, out L ) ) return true; HashSet<int> rq; foreach( int t in L ) if( At[t][1] == 0 && !m_Seen[ChartOf[t]] && (Bad.Contains( t ) || (Req.TryGetValue( t, out rq ) && rq.Any( z => !m_Seen[z] )) || !_Low( m_Now, C[ChartOf[t]] ) || !m_Now.Fits( C[ChartOf[t]] )) ) return false; return true; }
			public void Do( int nItem ) { List<int> L; if( Of.TryGetValue( nItem, out L ) ) foreach( int t in L ) if( At[t][1] == 0 && !m_Seen[ChartOf[t]] ) { m_Seen[ChartOf[t]] = true; m_Now.Lay( C[ChartOf[t]] ); } }
			// (the charts begun in this order of the items: how many do not fit where retail has them, or begin with a triangle that cannot)
			public int Cost( List<int> O, List<int> OffAt = null ) {
				Page g = Begin.Copy(); int n = 0; var Seen = new bool[C.Count];
				for( int nSide = 0; nSide < 2; nSide++ ) foreach( int i in O ) {
					List<int> L; if( !Of.TryGetValue( i, out L ) ) continue;
					foreach( int t in L ) { if( At[t][1] != nSide ) continue; int c = ChartOf[t]; if( Seen[c] ) continue; Seen[c] = true; int nWas = n; if( Bad.Contains( t ) ) n += 2; HashSet<int> rq; if( Req.TryGetValue( t, out rq ) && rq.Any( z => !Seen[z] ) ) n++; if( !g.Fits( C[c] ) ) n++; if( n > nWas && OffAt != null ) OffAt.Add( i ); g.Lay( C[c] ); }
				}
				return n;
			}
		}
		static bool _Low( Page g, RChart c ) { int n = 0; for( int k = 0; k < c.W; k++ ) if( g.Top[c.U + k] > n ) n = g.Top[c.U + k]; return n == c.V; }
		// The volumes' keys as the kind's own triangles must answer them: the last triangle to touch each volume, counted from the source's end...
		public class KeyRun {
			public int N, From; public List<int[]> Want = new List<int[]>(); public List<string> No = new List<string>(); public Dictionary<int, HashSet<int>> Tch = new Dictionary<int, HashSet<int>>();		// (Want: volume, how many of the kind stand after its last toucher)
			public int Cost( List<int> Full, List<int> Pick = null ) {
				int n = 0; foreach( int[] v in Want ) { int e = 0; while( e < N && !Tch[Full[N - 1 - e]].Contains( v[0] ) ) e++; n += Math.Abs( e - v[1] ); if( Pick == null || e == v[1] ) continue; if( e > v[1] ) for( int k = 0; k < e; k++ ) Pick.Add( Full[N - 1 - k] ); else for( int k = e; k <= v[1]; k++ ) Pick.Add( Full[N - 1 - k] ); }
				return n;
			}
		}
		public static KeyRun KeysOf( ApeFile f, XbWorld w, byte[] aWorld, int nKind ) {
			var K = new KeyRun(); List<ApeMaterial> Src = f.Segments.SelectMany( s => s.Materials ).ToList(), Seq = KindOrder.Linked( Src ); Func<ApeMaterial, int> Count = m => (int)m.NumIndices / 3 * (m.Layers[0].TwoSided != 0 ? 2 : 1); ApeMaterial Mine = Src[nKind]; K.N = (int)Mine.NumIndices / 3; K.From = Seq.Skip( Seq.IndexOf( Mine ) + 1 ).Sum( Count );
			ApeSegment sg = f.Segments.First( s => s.Materials.Contains( Mine ) ); Touch T = new Touch( w, aWorld ); for( int i = 0; i < K.N; i++ ) { Vec3[] q = Enumerable.Range( 0, 3 ).Select( c => sg.Verts[(int)sg.Indices[(int)Mine.FirstIndex + 3 * i + c]].Pos ).ToArray(); K.Tch[i] = T.Of( q[0], q[1], q[2] ); }
			var V = w.Volumes.Where( v => v.Key != 0 ).ToList(); if( V.Count == 0 ) return K; long nTop = V.Max( v => (long)v.Key );
			foreach( var v in V ) { long d = nTop - (long)v.Key; if( d < K.From ) continue; if( d < K.From + K.N ) { K.Want.Add( new[] { (int)v.ID, (int)(d - K.From) } ); continue; } int n = K.Tch.Count( q => q.Value.Contains( (int)v.ID ) ); if( n > 0 && d >= K.From + Count( Mine ) ) K.No.Add( v.ID + ": " + n + " touch it, its key before them all" ); }
			return K;
		}
		// (the pieces as lmpack takes them while the triangles are read, as WalkLists.ForPack: the backs are there already; a surface that glows evenly over 0.9 takes no lightmap)
		static Action _Packed( ApeFile f ) {
			var Undo = new List<Action>();
			foreach( ApeMaterial m0 in f.Segments.SelectMany( s => s.Materials ) ) {
				ApeMaterial m = m0; foreach( ApeLayer l0 in m.Layers ) { ApeLayer l = l0; var n = l.TwoSided; Undo.Add( () => l.TwoSided = n ); l.TwoSided = 0; }
				ApeLayer b = m.Layers[0]; if( b.Commands.UseEmissiveColor != 0 && b.SelfIllumRGB.X > 0.9f && b.SelfIllumRGB.Y > 0.9f && b.SelfIllumRGB.Z > 0.9f && string.IsNullOrEmpty( b.Texnames[2] ) && m.Commands.ShaderNum != 4 ) { var fl = m.Flags; var fc = m.Commands.Flags; Undo.Add( () => { m.Flags = fl; m.Commands.Flags = fc; } ); m.Flags |= 4; m.Commands.Flags |= 4; }
			}
			return () => { foreach( Action a in Undo ) a(); };
		}
		public static List<ChartVol> ChartsOf( ApeFile f, string sAid, Mst M, XbWorld w, Dictionary<ApeMaterial, List<int[]>> Whence, int nKind, List<ApeMaterial> Src ) {
			List<ApeMaterial> Seq = KindOrder.Linked( Src );
			var Out = new List<ChartVol>(); var Was = _Packed( f ); World x = _Open( f, sAid, M, w ); Was(); if( x == null ) return Out; int[][] E = LightPack.Neighbours( x.T ); Links Lk = new Links( x );
			foreach( int nVol in x.T.Select( t => t.Vol ).Distinct().OrderBy( v => v ).ToList() ) {
				var Mine = new HashSet<int>(); for( int i = 0; i < x.T.Count; i++ ) if( x.T[i].Vol == nVol ) { int[] q = Whence[x.F.Segments[x.T[i].Seg].Materials[x.T[i].Mtl]][x.T[i].Index]; if( q[0] == nKind ) Mine.Add( i ); }
				if( Mine.Count == 0 ) continue;
				LightPack.Volume Vo = LightPack.Layout( x.T, E, nVol, x.Lumel ); var Say = new List<string>(); int W, H; var Off = new Dictionary<RChart, double[]>();
				List<RChart> C = _Parted( x, _Charts( x, nVol, Vo.Lumel, out W, out H, Say, Off ), Vo.Lumel, W, H, Off ); if( W == 0 ) continue; if( !C.All( c => c.Whole ) ) { Console.WriteLine( "  vol {0}: retail's charts not read ({1} of {2} off the grid)", nVol, C.Count( c => !c.Whole ), C.Count ); continue; }
				foreach( RChart c in C ) foreach( RChart d in C ) if( d.V < c.V && d.U < c.U + c.W && c.U < d.U + d.W ) c.Under.Add( d );
				var Of = new Dictionary<int, RChart>(); foreach( RChart c in C ) foreach( int i in c.Tris ) Of[i] = c;
				// (the charts of the kinds before go in first, as far as they fit)
				var PlaceOf = new Dictionary<int, int>(); foreach( var t in x.T.Where( q => q.Vol == nVol ) ) { ApeMaterial q = x.F.Segments[t.Seg].Materials[t.Mtl]; PlaceOf[t.Seg * 1000 + t.Mtl] = Seq.IndexOf( Src[Whence[q][t.Index][0]] ); }
				Page Pg = new Page { Top = new int[W], W = W, H = H }; int nFirst = Mine.Min(); var Ours = C.Where( c => c.Tris.Min( i => PlaceOf[x.T[i].Seg * 1000 + x.T[i].Mtl] ) == PlaceOf[x.T[nFirst].Seg * 1000 + x.T[nFirst].Mtl] ).ToList(); if( Ours.Count == 0 ) continue;
				var Of1 = C.Where( c => !Ours.Contains( c ) ).GroupBy( c => c.Tris.Min( i => PlaceOf[x.T[i].Seg * 1000 + x.T[i].Mtl] ) ).OrderBy( g => g.Key ).ToList(); int nMine = PlaceOf[x.T[nFirst].Seg * 1000 + x.T[nFirst].Mtl], nStuck = 0;
				foreach( var g in Of1.Where( g => g.Key < nMine ) ) { var Left = g.ToList(); while( Left.Count > 0 ) { RChart c = Left.FirstOrDefault( y => _Low( Pg, y ) && Pg.Fits( y ) ); if( c == null ) { nStuck++; if( nStuck == 1 && Environment.GetEnvironmentVariable( "W3_SAY" ) != null ) Console.WriteLine( "    vol {0}: stuck at kind {1} of {2} (ours {3}) {4}, {5} of its {6} charts left", nVol, g.Key, Src.Count, nMine, x.F.Segments[x.T[Left[0].Tris[0]].Seg].Materials[x.T[Left[0].Tris[0]].Mtl].Layers[0].Texnames[0], Left.Count, g.Count() ); c = Left[0]; } Pg.Lay( c ); Left.Remove( c ); } }
				ChartVol V = new ChartVol { PgW = W, PgH = H, Vol = nVol, C = Ours, Begin = Pg, Charts = Ours.Count, Stuck = nStuck };
				foreach( int i in Mine.Where( i => Of.ContainsKey( i ) && Ours.Contains( Of[i] ) ) ) { int[] q = Whence[x.F.Segments[x.T[i].Seg].Materials[x.T[i].Mtl]][x.T[i].Index]; List<int> L; if( !V.Of.TryGetValue( q[1], out L ) ) V.Of[q[1]] = L = new List<int>(); L.Add( i ); V.At[i] = new[] { q[1], x.T[i].Back || q[2] == 1 ? 1 : 0 }; V.ChartOf[i] = Ours.IndexOf( Of[i] ); }
				foreach( RChart c in Ours ) foreach( int i in Lk.BadSeeds( c, nVol, Of, false ) ) V.Bad.Add( i );
				// (for Exact: the volume's triangles and five rings about it, in pasm's order: a triangle keeps three links at most, and those farther out use some up; with two rings 5 links of we02's volume 10 came out otherwise, with four none)
				{
					Func<int, int> Rank = i => { ApeMaterial q = x.F.Segments[x.T[i].Seg].Materials[x.T[i].Mtl]; return Seq.IndexOf( Src[Whence[q][x.T[i].Index][0]] ); }; Func<int, IEnumerable<Tuple<int, int, int>>> C3 = t => Enumerable.Range( 0, 3 ).Select( c => Tuple.Create( (int)Math.Round( x.T[t].P[3 * c] ), (int)Math.Round( x.T[t].P[3 * c + 1] ), (int)Math.Round( x.T[t].P[3 * c + 2] ) ) );
					var In = new HashSet<int>( Enumerable.Range( 0, x.T.Count ).Where( i => x.T[i].Vol == nVol ) ); for( int nRing = 0; nRing < 5; nRing++ ) { var S = new HashSet<Tuple<int, int, int>>( In.SelectMany( C3 ) ); for( int i = 0; i < x.T.Count; i++ ) if( !In.Contains( i ) && C3( i ).Any( S.Contains ) ) In.Add( i ); }
					var Rk = In.ToDictionary( i => i, Rank ); V.No = In.OrderBy( i => x.T[i].Vol ).ThenBy( i => Rk[i] ).ThenBy( i => i ).ToList(); V.All = x.T; V.OfAll = Of; V.Lumel = Vo.Lumel;
					for( int k = 0; k < V.No.Count; k++ ) { int i = V.No[k]; if( !Mine.Contains( i ) ) continue; int[] q = Whence[x.F.Segments[x.T[i].Seg].Materials[x.T[i].Mtl]][x.T[i].Index]; int nSd = x.T[i].Back || q[2] == 1 ? 1 : 0; V.Side[i] = nSd; V.ItemAt[i] = q[1]; List<int> L; if( !V.Mine.TryGetValue( q[1], out L ) ) V.Mine[q[1]] = L = new List<int>(); L.Add( i ); (nSd == 0 ? V.Slot0 : V.Slot1).Add( k ); }
				}
				// (a triangle that would take a neighbour of another chart's along, over an edge only those two share, may begin its chart only when that one is begun)
				V.Rings(); {
					var Sole = new Dictionary<int, List<int>>(); foreach( var kv in V.m_Pairs ) foreach( var g in kv.Value.GroupBy( q => q[1] ) ) if( g.Count() == 1 ) { int j = g.First()[0], ej = g.First()[2]; if( V.m_Pairs[j].Count( q => q[1] == ej ) != 1 ) continue; List<int> L; if( !Sole.TryGetValue( kv.Key, out L ) ) Sole[kv.Key] = L = new List<int>(); L.Add( j ); }
					foreach( RChart c in Ours ) foreach( int i in c.Tris.Where( V.At.ContainsKey ) ) {
						float[] n0 = x.T[i].N; int nAxis = LightPack._Axis( n0 ); var Set = new HashSet<int> { i }; var Todo = new Stack<int>(); Todo.Push( i ); var R = new HashSet<RChart>();
						while( Todo.Count > 0 ) { List<int> L; if( !Sole.TryGetValue( Todo.Pop(), out L ) ) continue; foreach( int j in L ) { if( Set.Contains( j ) || x.T[j].Unlit || x.T[j].Vol != nVol ) continue; float[] m = x.T[j].N; if( !(n0[0] * m[0] + n0[1] * m[1] + n0[2] * m[2] > 0.9f) || LightPack._Axis( m ) != nAxis ) continue; RChart d; if( !Of.TryGetValue( j, out d ) ) continue; if( d != c ) { R.Add( d ); continue; } Set.Add( j ); Todo.Push( j ); } }
						foreach( RChart d in R ) { int k = Ours.IndexOf( d ); if( k >= 0 ) { HashSet<int> h; if( !V.Req.TryGetValue( i, out h ) ) V.Req[i] = h = new HashSet<int>(); h.Add( k ); } else if( d.Tris.Min( t => PlaceOf[x.T[t].Seg * 1000 + x.T[t].Mtl] ) > PlaceOf[x.T[nFirst].Seg * 1000 + x.T[nFirst].Mtl] ) V.Bad.Add( i ); }
					}
					// (where that leaves a chart no triangle to begin with, it is not so)
					foreach( RChart c in Ours ) { var Mn = c.Tris.Where( V.At.ContainsKey ).ToList(); if( Mn.Count > 0 && Mn.All( V.Bad.Contains ) ) foreach( int i in Mn ) V.Bad.Remove( i ); }
				}
				Action<int, int> Link = ( a, b ) => { if( V.At[a][0] != V.At[b][0] && V.At[a][1] == V.At[b][1] ) V.Links.Add( new[] { V.At[a][0], V.At[b][0] } ); };
				for( int a = 0; a < Ours.Count; a++ ) {
					List<int> Can = Ours[a].Tris.Where( i => V.At.ContainsKey( i ) && !V.Bad.Contains( i ) ).ToList(); if( Can.Select( i => V.At[i][0] * 2 + V.At[i][1] ).Distinct().Count() != 1 ) continue;
					foreach( int i in Ours[a].Tris.Where( V.At.ContainsKey ) ) Link( Can[0], i );
					// (without it: what is never laid needs it)
					Page g = Pg.Copy(); var Left = Ours.Where( c => c != Ours[a] ).ToList(); for( bool bAny = true; bAny; ) { bAny = false; for( int k = 0; k < Left.Count; k++ ) if( _Low( g, Left[k] ) && g.Fits( Left[k] ) ) { g.Lay( Left[k] ); Left.RemoveAt( k-- ); bAny = true; } }
					g = Pg.Copy(); foreach( RChart c in Left ) foreach( int i in c.Tris.Where( V.At.ContainsKey ) ) Link( Can[0], i );
				}
				// (all of them laid once: none may be left)
				{ Page g = Pg.Copy(); var Left = Ours.ToList(); for( bool bAny = true; bAny; ) { bAny = false; for( int k = 0; k < Left.Count; k++ ) if( _Low( g, Left[k] ) && g.Fits( Left[k] ) ) { g.Lay( Left[k] ); Left.RemoveAt( k-- ); bAny = true; } } V.Stuck += Left.Count; if( Left.Count > 0 ) V.Links.Clear(); }
				Out.Add( V );
			}
			return Out;
		}

		// lmtools kindcharts <mst> <folder of a whole .wld> <out> <world>: which kinds' charts must be laid before which, volume by volume ("vol TAB before TAB after")...
		public static int KindCharts( string[] asArgs ) {
			using( Mst M = new Mst( asArgs[1] ) ) {
				string sWorld = asArgs[4]; MstEntry e = M.Entries.First( q => q.Ext == "wld" && q.Base.ToLowerInvariant() == sWorld ); XbWorld w = XbWorld.Read( M, e ); ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[2], sWorld + ".wld" ) ) );
				var Whence = new Dictionary<ApeMaterial, List<int[]>>(); KindOrder.Both.Clear(); WalkLists.Tag( f ); ApeFile p = WalkLists.Cut( f, M.Read( e ), KindOrder.Both, Whence ); _Packed( p ); World x = _Open( p, Path.Combine( asArgs[2], sWorld + ".aid" ), M, w ); int[][] E = LightPack.Neighbours( x.T ); var Lines = new List<string>();
				foreach( int nVol in x.T.Select( t => t.Vol ).Distinct().OrderBy( v => v ).ToList() ) {
					LightPack.Volume Vo = LightPack.Layout( x.T, E, nVol, x.Lumel ); var Say = new List<string>(); int W, H; var Off = new Dictionary<RChart, double[]>();
					List<RChart> C = _Parted( x, _Charts( x, nVol, Vo.Lumel, out W, out H, Say, Off ), Vo.Lumel, W, H, Off ); if( W == 0 ) continue; if( !C.All( c => c.Whole ) ) { Console.WriteLine( "  vol {0}: not read", nVol ); continue; }
					foreach( RChart c in C ) foreach( RChart d in C ) if( d.V < c.V && d.U < c.U + c.W && c.U < d.U + d.W ) c.Under.Add( d );
					Func<RChart, int> KindOf = c => c.Tris.Min( i => Whence[x.F.Segments[x.T[i].Seg].Materials[x.T[i].Mtl]][x.T[i].Index][0] ); var By = C.GroupBy( KindOf ).ToDictionary( g => g.Key, g => g.ToList() );
					foreach( int a in By.Keys.Concat( new[] { -1 } ).OrderBy( k => k ).ToList() ) {
						Page g = new Page { Top = new int[W], W = W, H = H }; var Left = C.Where( c => KindOf( c ) != a ).ToList(); for( bool bAny = true; bAny; ) { bAny = false; for( int k = 0; k < Left.Count; k++ ) if( _Low( g, Left[k] ) && g.Fits( Left[k] ) ) { g.Lay( Left[k] ); Left.RemoveAt( k-- ); bAny = true; } }
						if( a < 0 ) { Console.WriteLine( "  vol {0}: {1} charts of {2} kinds, {3} not to be laid in any order", nVol, C.Count, By.Count, Left.Count ); if( Left.Count > 0 ) break; continue; }
						// (kinds with charts it leaves out, and whether all of the kind's wait)
						foreach( var q in Left.GroupBy( KindOf ) ) Lines.Add( string.Format( "{0}\t{1}\t{2}\t{3}\t{4}", nVol, a, q.Key, q.Count(), By[q.Key].Count ) );
					}
				}
				File.WriteAllLines( asArgs[3], Lines ); return 0;
			}
		}

		static World _Open( World y ) { return _Open( y.F, y.Aid, y.M, y.W ); }
		static World _Open( ApeFile f, string sAid, Mst M, XbWorld w ) {
			World x = new World { F = f, W = w, M = M, Aid = sAid, Lists = KindOrder.Lists( f, w ), T = LightPack.Triangles( f ) };
			double fMB; if( !LightPack._Budget( sAid, out fMB ) ) return null;
			x.Lumel = LightPack.SampleSize( x.T, fMB );
			foreach( var L in x.Lists ) for( int k = 0; k < L.In.Count; k++ ) x.Of[Tuple.Create( f.Segments.IndexOf( L.FromM[k].Sg ), L.FromM[k].Idx, L.From[k], L.Back[k] )] = Tuple.Create( L, k );
			return x;
		}

		// Retail's charts of one volume...
		static List<RChart> _Charts( World x, int nVol, double fLumel, out int W, out int H, List<string> Say, Dictionary<RChart, double[]> Off = null ) {
			W = H = 0;
			var Out = new List<RChart>(); var By = new Dictionary<string, List<Tuple<double, double, RChart>>>();
			int nNone = 0;
			// (a chart larger than its page is squeezed to it: its scale and offset, from the triangles large enough to show them; a first pass finds them)
			var Sq = new List<Tuple<string, double[], RChart>>();
			for( int nPass = 0; nPass < 2; nPass++ )
			for( int i = 0; i < x.T.Count; i++ ) {
				LightPack.Tri t = x.T[i];
				if( t.Vol != nVol || t.Unlit ) continue;
				Tuple<KindOrder.ListIn, int> h;
				if( !x.Of.TryGetValue( Tuple.Create( t.Seg, t.Mtl, t.Index, t.Back ), out h ) ) { nNone++; continue; }
				XbMaterial m = h.Item1.Mesh.Materials[h.Item1.M.Compiled]; XbVB VB = h.Item1.Mesh.VBs[h.Item1.C.VB];
				if( m.LightMaps.Count == 0 || m.LightMaps[0].Tex == null || VB.LMTCCount == 0 ) { nNone++; continue; }
				int nSet = Math.Max( 0, Math.Min( VB.LMTCCount - 1, (int)m.LightMaps[0].STIndex - VB.TCCount ) );
				XbTex Tx; string sTex = m.LightMaps[0].Tex.Name;
				if( !x.Tex.TryGetValue( sTex, out Tx ) ) { MstEntry e = x.M.Find( sTex + ".tga" ); x.Tex[sTex] = Tx = e == null ? null : XbTex.Decode( x.M.Read( e ) ); }
				if( Tx == null ) { nNone++; continue; }
				if( W == 0 ) { W = Tx.Width; H = Tx.Height; }
				int nAxis = LightPack._Axis( t.N ), nU = nAxis == 0 ? 1 : 0, nV = nAxis == 2 ? 1 : 2;
				double u = 0, v = 0;
				for( int c = 0; c < 3; c++ ) {
					var q = h.Item1.Mesh.GetVertex( h.Item1.C.VB, h.Item1.In[h.Item2][c] );
					u += q.LMU[nSet] * Tx.Width - t.P[3 * c + nU] / fLumel; v += q.LMV[nSet] * Tx.Height - t.P[3 * c + nV] / fLumel;
				}
				u /= 3; v /= 3;
				string sKey = nAxis + (t.N[nAxis] < 0 ? "-" : "+") + sTex;
				double[] afT = new double[6], afP = new double[6]; double fSpread = 0;
				for( int c = 0; c < 3; c++ ) { var q = h.Item1.Mesh.GetVertex( h.Item1.C.VB, h.Item1.In[h.Item2][c] ); afT[2 * c] = q.LMU[nSet] * Tx.Width; afT[2 * c + 1] = q.LMV[nSet] * Tx.Height; afP[2 * c] = t.P[3 * c + nU] / fLumel; afP[2 * c + 1] = t.P[3 * c + nV] / fLumel; fSpread = Math.Max( fSpread, Math.Max( Math.Abs( afT[2 * c] - afP[2 * c] - u ), Math.Abs( afT[2 * c + 1] - afP[2 * c + 1] - v ) ) ); }
				if( nPass == 0 ) {
					double[] s = { 1, 1 }; bool bSq = false;
					for( int e = 0; e < 2; e++ ) { int lo = 0, hi = 0; for( int c = 1; c < 3; c++ ) { if( afP[2 * c + e] < afP[2 * lo + e] ) lo = c; if( afP[2 * c + e] > afP[2 * hi + e] ) hi = c; } double fD = afP[2 * hi + e] - afP[2 * lo + e]; if( fD < 6 ) continue; s[e] = (afT[2 * hi + e] - afT[2 * lo + e]) / fD; if( s[e] < 0.985 ) bSq = true; else s[e] = 1; }
					if( !bSq ) continue;
					double[] o = { s[0], s[1], (afT[0] + afT[2] + afT[4] - s[0] * (afP[0] + afP[2] + afP[4])) / 3, (afT[1] + afT[3] + afT[5] - s[1] * (afP[1] + afP[3] + afP[5])) / 3 };
					if( !Sq.Any( q => q.Item1 == sKey && Math.Abs( q.Item2[0] - o[0] ) < 0.01 && Math.Abs( q.Item2[1] - o[1] ) < 0.01 ) ) Sq.Add( Tuple.Create( sKey, o, new RChart { Squeezed = true } ) );
					continue;
				}
				var sq = Sq.Where( q => q.Item1 == sKey ).Select( q => new { q, f = Enumerable.Range( 0, 6 ).Max( c => Math.Abs( afT[c] - q.Item2[c % 2] * afP[c] - q.Item2[2 + c % 2] ) ) } ).OrderBy( q => q.f ).FirstOrDefault();
				if( sq != null && sq.f < 0.3 && sq.f <= fSpread + 0.02 ) { if( sq.q.Item3.Tris.Count == 0 ) Out.Add( sq.q.Item3 ); sq.q.Item3.Tris.Add( i ); continue; }
				List<Tuple<double, double, RChart>> L; if( !By.TryGetValue( sKey, out L ) ) By[sKey] = L = new List<Tuple<double, double, RChart>>();
				var at = L.FirstOrDefault( q => Math.Abs( q.Item1 - u ) < 0.2 && Math.Abs( q.Item2 - v ) < 0.2 );
				if( at == null ) { L.Add( at = Tuple.Create( u, v, new RChart() ) ); Out.Add( at.Item3 ); }
				at.Item3.Tris.Add( i );
			}
			foreach( var L in By.Values ) foreach( var q in L ) {
				_Box( x, q.Item3, q.Item1, q.Item2, fLumel, W, H );
				if( Off != null ) Off[q.Item3] = new[] { q.Item1, q.Item2 };
			}
			foreach( var q in Sq ) if( q.Item3.Tris.Count > 0 ) {
				var b = new LightPack.Chart(); b.Tris = q.Item3.Tris; LightPack._Boxes( x.T, new List<LightPack.Chart> { b }, (float)fLumel ); RChart c = q.Item3;
				double fU = q.Item2[2] + q.Item2[0] * b.Min[b.AxU] / fLumel - 0.5, fV = q.Item2[3] + q.Item2[1] * b.Min[b.AxV] / fLumel - 0.5;
				c.U = (int)Math.Round( fU ); c.V = (int)Math.Round( fV ); c.W = Math.Min( W, Math.Max( 6, b.W ) ); c.H = Math.Min( H, Math.Max( 6, b.H ) ); c.Whole = Math.Abs( fU - c.U ) <= 0.35 && Math.Abs( fV - c.V ) <= 0.35; if( Off != null ) Off[c] = new[] { q.Item2[2], q.Item2[3] };
			}
			if( nNone > 0 ) Say.Add( nNone + " triangles without retail's lightmap" );
			return Out;
		}

		// A compiled list under work: its triangles in the source's order as the list's own vertices, each with its place in the source...
		class LJ {
			public KindOrder.ListIn L; public string Key; public int Vol; public int IsWrong = -1; public bool Two, Strip, Right, Solved, Mended; public List<int[]> P; public List<int> K, T;
			// (the parents' pieces in this list, by L.In; how many parents have theirs apart in an order)
			public List<int[]> Kin; int[] m_At; public int[] KinOf;
			public List<Unit> Alts;		// (the cut triangles' pieces as the clipper files them, where it is known: then an order is held to that, corners and all)
			public int Apart( List<int> Ks, List<int[]> Ps = null ) {
				if( Alts != null ) {
					if( Alts.Count == 0 ) return 0; if( m_At == null ) m_At = new int[L.In.Count]; for( int q = 0; q < Ks.Count; q++ ) m_At[Ks[q]] = q; int nNot = 0;
					foreach( Unit u in Alts ) {
						bool b = false;
						for( int c = 0; c < u.K.Count && !b; c++ ) { b = true; int nAt = m_At[u.K[c][0]]; for( int z = 0; z < u.K[c].Length && b; z++ ) { int k = u.K[c][z]; if( m_At[k] != nAt + z || (Ps != null && Ps[nAt + z][0] != L.In[k][u.R[c][z]]) ) b = false; } }
						if( !b ) nNot++;
					}
					return nNot;
				}
				if( Kin == null || Kin.Count == 0 ) return 0;
				if( m_At == null ) m_At = new int[L.In.Count];
				for( int p = 0; p < Ks.Count; p++ ) m_At[Ks[p]] = p;
				int n = 0; foreach( int[] g in Kin ) { int lo = int.MaxValue, hi = -1; foreach( int k in g ) { int p = m_At[k]; if( p < lo ) lo = p; if( p > hi ) hi = p; } if( hi - lo != g.Length - 1 ) n++; }
				return n;
			}
			public List<int[]> ListFaces { get { return L.Want.Take( L.C.ListTriCount ).ToList(); } }
			public List<int[]> StripFaces { get { return L.Want.Skip( L.C.ListTriCount ).ToList(); } }
		}
		static bool s_bSay, s_bAnneal = false;
		static int s_nWalk = 20000;
		static long s_nBare = 4000;
		static LJ s_Open; static Dictionary<string, int[]> s_Info;

		static Func<Func<int[], int[]>> _Chain( XbMesh Mesh, XbCluster C ) {
			return () => {
				Dictionary<string, List<XbCollTri>> ByFace = Decompile._CollByFace( Mesh, C.VB ); var Next = new Dictionary<string, int>();
				return t => {
					string k = Decompile._RotKey( t[0], t[1], t[2] ); List<XbCollTri> h; int n;
					if( !ByFace.TryGetValue( k, out h ) ) return null;
					Next.TryGetValue( k, out n );
					if( n >= h.Count ) return null;
					Next[k] = n + 1;
					return new[] { (h[n].Tree << 24) | (h[n].Node << 8) | h[n].Packet, h[n].Order, h[n].Idx[0] };
				};
			};
		}
		static void _Setup( LJ a ) {
			XbMesh Mesh = a.L.Mesh; XbCluster C = a.L.C; ushort[] anIB = Mesh.IBs[C.IB];
			StripOrder.TargetStrips = C.Strips.Select( st => Enumerable.Range( st.Start, st.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList();
			int nTop = a.L.Want.Max( t => t.Max() ), nLo = -1;
			foreach( XbMaterial m2 in Mesh.Materials ) foreach( XbCluster c2 in m2.Clusters ) {
				if( c2 == C || c2.VB != C.VB ) continue;
				int nTop2 = Mesh.Triangles( c2 ).Max( t => t.Max() );
				if( nTop2 < nTop && nTop2 + 1 > nLo && !Decompile._ComesAfter( Mesh, C, c2, nTop2 ) && (!Decompile.InvertLoCover || Decompile._NumberedBelow( Mesh, C, nTop2 )) ) nLo = nTop2 + 1;
			}
			StripOrder.LoOverride = Decompile.InvertLo ? nLo : -1;
			StripOrder.UseInvert = Decompile.Invert; StripOrder.FirstUseWanted = true;
			StripInvert.QuickSum = null; StripInvert.QuickExtraAt = -1; StripInvert.Specs = null;
			StripInvert.PosOf = v => v >= 0 && v < Mesh.VBs[C.VB].VtxCount ? (Vec3?)Decompile._VPos( Mesh, C.VB, v ) : null;
			StripInvert.FirstUseStart = () => Decompile._FirstUseBest( Mesh, C );
		}
		// (the measures of a list made ready: its strips, first uses and collision packets)
		static Dictionary<LJ, Tuple<object[], Dictionary<string, int[]>>> s_Kept = new Dictionary<LJ, Tuple<object[], Dictionary<string, int[]>>>();
		static void _OpenList( LJ a ) {
			if( s_Open == a ) return; Tuple<object[], Dictionary<string, int[]>> Kept; if( s_Kept.TryGetValue( a, out Kept ) ) { StripOrder.Restore( Kept.Item1 ); s_Info = Kept.Item2; s_Open = a; return; }		// (opened before: its measures as they were)
			_Setup( a );
			StripOrder.OpenOnly = true;
			StripOrder.Solve( a.ListFaces, a.StripFaces, 100, 1, a.P, a.L.Mesh.CollTris.Count > 0 ? _Chain( a.L.Mesh, a.L.C ) : null, null );
			StripOrder.OpenOnly = false;
			s_Info = new Dictionary<string, int[]>(); var Twice = new HashSet<string>();
			if( a.L.Mesh.CollTris.Count > 0 ) { var Ch = _Chain( a.L.Mesh, a.L.C )(); foreach( int[] t in a.L.Want ) { string k = Decompile._RotKey( t[0], t[1], t[2] ); if( s_Info.ContainsKey( k ) ) Twice.Add( k ); else s_Info[k] = Ch( t ); } }
			foreach( string k in Twice ) s_Info[k] = null;
			s_Open = a;
			if( s_Kept.Count > 600 ) s_Kept.Clear(); s_Kept[a] = Tuple.Create( StripOrder.Snap(), s_Info );
		}
		// Does this order give retail's strips, indices, vertex numbers and collision data (bit by bit: 1 strips, 2 indices, 4 first uses, 8 collision)...
		static int _Wrong( LJ a, List<int[]> P, bool bQuick ) {
			_OpenList( a );
			int n = 0;
			if( !StripOrder.FirstUseOk( P ) ) { n |= 4; if( bQuick ) return n; }
			var Last = new Dictionary<int, int>();
			foreach( int[] t in P ) {
				int[] h; if( !s_Info.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h ) || h == null ) continue;
				int nLast; if( t[0] != h[2] || (Last.TryGetValue( h[0], out nLast ) && h[1] < nLast) ) { n |= 8; if( bQuick ) return n; break; }
				Last[h[0]] = h[1];
			}
			if( !StripOrder.Whole( P ) ) { n |= 1; if( bQuick ) return n; }
			if( !StripOrder.IndicesRight( P ) ) n |= 2;
			return n;
		}
		static bool _Take( LJ a, List<int[]> P ) {
			var By = new Dictionary<string, Queue<int>>();
			for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
			var K = new List<int>();
			foreach( int[] t in P ) { Queue<int> h; if( !By.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h ) || h.Count == 0 ) return false; K.Add( h.Dequeue() ); }
			a.P = P.Select( t => (int[])t.Clone() ).ToList(); a.K = K;
			return true;
		}
		static List<LJ> _Work( World x ) {
			var Out = new List<LJ>();
			var At = new Dictionary<Tuple<KindOrder.ListIn, int>, int>();
			for( int i = 0; i < x.T.Count; i++ ) { Tuple<KindOrder.ListIn, int> h; LightPack.Tri t = x.T[i]; if( x.Of.TryGetValue( Tuple.Create( t.Seg, t.Mtl, t.Index, t.Back ), out h ) ) At[h] = i; }
			foreach( var L in x.Lists ) {
				int nVol; string sSeg = L.M.Sg.Name;
				if( !sSeg.StartsWith( "vol" ) || !int.TryParse( sSeg.Substring( 3 ).Split( '_' )[0], out nVol ) ) continue;
				if( L.In.Count != L.Want.Count ) { Console.WriteLine( "  list {0}.{1}: {2} of {3} triangles in the source: left out", nVol, L.M.Compiled, L.In.Count, L.Want.Count ); continue; }
				LJ a = new LJ { L = L, Vol = nVol, Key = nVol + "." + L.M.Compiled + "." + L.Mesh.Materials[L.M.Compiled].Clusters.IndexOf( L.C ), Strip = L.Want.Count >= 12 && L.M.M.Layers[0].TwoSided == 0, Two = L.M.M.Layers[0].TwoSided != 0 };
				a.P = L.In.Select( t => (int[])t.Clone() ).ToList(); a.K = Enumerable.Range( 0, L.In.Count ).ToList();
				a.T = Enumerable.Range( 0, L.In.Count ).Select( k => { int i; return At.TryGetValue( Tuple.Create( L, k ), out i ) ? i : -1; } ).ToList();
				// (a two-sided material's lists are not stripped: they are as compiled)
				if( a.Two ) _Take( a, L.Want );
				Out.Add( a );
			}
			return Out;
		}
		// (the fronts whose backs pasm cuts by themselves, and files in another order than theirs: x.T's numbers)
		static HashSet<int> s_CutTris;

		// The pieces that were one triangle before pasm cut it at the cells (lmtools parents: <corners> TAB <mesh>.<compiled material>.<triangle> ...): the
		// clipper files a triangle's pieces in a volume one after the other, so in each list they stand together.  By list: the groups, by its triangles...
		static Dictionary<string, List<int[]>> _Parents( string sFile, List<LJ> All ) {
			var Out = new Dictionary<string, List<int[]>>(); var By = new Dictionary<string, List<LJ>>();
			foreach( LJ a in All ) { string k = a.L.M.Vol + "." + a.L.M.Compiled; List<LJ> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new List<LJ>(); h.Add( a ); }
			foreach( var h in By.Values ) h.Sort( ( p, q ) => int.Parse( p.Key.Substring( p.Key.LastIndexOf( '.' ) + 1 ) ).CompareTo( int.Parse( q.Key.Substring( q.Key.LastIndexOf( '.' ) + 1 ) ) ) );
			foreach( string l in File.ReadAllLines( sFile ) ) {
				var Of = new Dictionary<string, List<int>>();
				foreach( string s in l.Split( '\t' )[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) {
					string[] p = s.Split( '.' ); int n = int.Parse( p[2] ); List<LJ> h; if( !By.TryGetValue( p[0] + "." + p[1], out h ) ) continue;
					foreach( LJ a in h ) { if( n < a.L.Want.Count ) { List<int> g; if( !Of.TryGetValue( a.Key, out g ) ) Of[a.Key] = g = new List<int>(); g.Add( n ); break; } n -= a.L.Want.Count; }
				}
				foreach( var kv in Of ) if( kv.Value.Count > 1 ) { List<int[]> L; if( !Out.TryGetValue( kv.Key, out L ) ) Out[kv.Key] = L = new List<int[]>(); L.Add( kv.Value.ToArray() ); }
			}
			return Out;
		}
		static string s_sParents; static long s_nTie; static int s_nSums, s_nKeys; static bool s_bKin = false;
		// Each list's parents given to it by its own triangles, and a list that has a parent's pieces apart mended: they are brought together while the
		// list stays as retail has it, first a parent at a time, then by a walk...
		static void _Kin( List<LJ> All, string sFile, long nMax, bool bSay, ref int nWas, ref int nIs ) {
			var Pa = _Parents( sFile, All ); var Rng = new Random( 7 );
			foreach( LJ a in All ) {
				List<int[]> G; if( !Pa.TryGetValue( a.Key, out G ) ) continue;
				var By = new Dictionary<string, Queue<int>>(); for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
				int[] InOf = a.L.Want.Select( t => By[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue() ).ToArray();
				a.Kin = G.Select( g => g.Select( n => InOf[n] ).ToArray() ).ToList();
				if( !a.Strip || !a.Right ) continue;
				int nA = a.Apart( a.K ), nA0 = nA; nWas += nA; if( nA == 0 ) continue;
				s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); int N = a.K.Count; long nAsked = 0;
				Func<List<int>, bool> Take = O => {
					int n = a.Apart( O ); if( n > nA ) return false;
					int[] R = new int[N]; for( int z = 0; z < N; z++ ) R[a.K[z]] = Array.IndexOf( a.L.In[a.K[z]], a.P[z][0] );
					if( !Ru.Valid( O.ToArray(), R ) ) return false;
					var P = O.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList();
					nAsked++; if( _Wrong( a, P, true ) != 0 ) return false;
					a.P = P; a.K = O; nA = n; return true;
				};
				Func<int[], int[], List<int>> Joined = ( g, Seq ) => { int nAnchor = a.K.IndexOf( g[0] ); var S = new HashSet<int>( Seq ); var O = new List<int>(); for( int p = 0; p < N; p++ ) { if( p == nAnchor ) O.AddRange( Seq ); else if( !S.Contains( a.K[p] ) ) O.Add( a.K[p] ); } return O; };
				for( int nPass = 0; nPass < 3 && nA > 0; nPass++ ) foreach( int[] g in a.Kin ) {
					int[] at = g.Select( k => a.K.IndexOf( k ) ).ToArray(); if( at.Max() - at.Min() == g.Length - 1 ) continue;
					int nB = nA; var Now = g.OrderBy( k => a.K.IndexOf( k ) ).ToArray();
					foreach( int nAnchor in g ) { foreach( int[] Seq in new[] { Now, g, g.Reverse().ToArray() } ) { var g2 = new[] { nAnchor }; if( Take( Joined( g2, Seq ) ) && nA < nB ) break; } if( nA < nB ) break; }
				}
				// (the walk: a face or a parent's pieces moved, never more apart than before)
				for( long n = 0; n < nMax * 30 && nAsked < nMax && nA > 0; n++ ) {
					var O = a.K.ToList(); int nKind = Rng.Next( 6 );
					int[] g = a.Kin[Rng.Next( a.Kin.Count )]; if( Rng.Next( 4 ) > 0 ) { var Ap = a.Kin.Where( q => { int[] at = q.Select( k => a.K.IndexOf( k ) ).ToArray(); return at.Max() - at.Min() != q.Length - 1; } ).ToList(); if( Ap.Count > 0 ) g = Ap[Rng.Next( Ap.Count )]; }
					if( nKind < 2 ) O = Joined( new[] { g[Rng.Next( g.Length )] }, g.OrderBy( k => Rng.Next() ).ToArray() );
					else if( nKind < 4 ) { int p = Rng.Next( N ), q = nKind == 2 ? Rng.Next( N ) : Math.Max( 0, Math.Min( N - 1, p + Rng.Next( 9 ) - 4 ) ); int k = O[p]; O.RemoveAt( p ); O.Insert( q, k ); }
					else if( nKind == 4 ) { int nAt = O.IndexOf( g[0] ), nTo = Math.Max( 0, Math.Min( N - g.Length, nAt + Rng.Next( 21 ) - 10 ) ); var S = O.Where( k => g.Contains( k ) ).ToList(); O.RemoveAll( k => g.Contains( k ) ); O.InsertRange( nTo, S ); }
					else { int k = g[Rng.Next( g.Length )], p = O.IndexOf( k ), q = Math.Max( 0, Math.Min( N - 1, p + Rng.Next( 21 ) - 10 ) ); O.RemoveAt( p ); O.Insert( q, k ); }
					Take( O );
				}
				nIs += nA; a.Mended = nA < nA0;
				if( bSay ) Console.WriteLine( "  {0} ({1} triangles): parents apart {2} -> {3}, {4} orders asked", a.Key, N, nA0, nA, nAsked );
			}
			s_Open = null;
		}
		// Whether the volumes' orders are parts of one order of the world's whole triangles, kind by kind: a parent cut between volumes ties them.  Circles: parents
		// that cannot all be so.  By the lists alone (each list's own order), and with the mixtures of the lists too...
		static void _WorldCheck( World x, string sFile, string sWorld, bool bSay ) {
			var All = _Work( x ); var Of = new Dictionary<int, int>(); int nPar = 0, nTied = 0;		// (T index -> parent)
			var By = new Dictionary<string, List<LJ>>(); foreach( LJ a in All ) { string k = a.L.M.Vol + "." + a.L.M.Compiled; List<LJ> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new List<LJ>(); h.Add( a ); }
			foreach( var h in By.Values ) h.Sort( ( p, q ) => int.Parse( p.Key.Substring( p.Key.LastIndexOf( '.' ) + 1 ) ).CompareTo( int.Parse( q.Key.Substring( q.Key.LastIndexOf( '.' ) + 1 ) ) ) );
			var InOf = new Dictionary<LJ, int[]>();
			foreach( LJ a in All ) { var Q = new Dictionary<string, Queue<int>>(); for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> z; if( !Q.TryGetValue( q, out z ) ) Q[q] = z = new Queue<int>(); z.Enqueue( k ); } InOf[a] = a.L.Want.Select( t => Q[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue() ).ToArray(); }
			foreach( string l in File.ReadAllLines( sFile ) ) {
				var Vols = new HashSet<int>();
				foreach( string s in l.Split( '\t' )[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) {
					string[] p = s.Split( '.' ); int n = int.Parse( p[2] ); List<LJ> h; if( !By.TryGetValue( p[0] + "." + p[1], out h ) ) continue;
					foreach( LJ a in h ) { if( n < a.L.Want.Count ) { int i = a.T[InOf[a][n]]; if( i >= 0 ) { Of[i] = nPar; Vols.Add( a.Vol ); } break; } n -= a.L.Want.Count; }
				}
				nPar++; if( Vols.Count > 1 ) nTied++;
			}
			var Kong = KindOrder.KongOrder( x.F ); var KindOf = new Dictionary<int, string>();
			Func<int, long> Node = i => { int p; return Of.TryGetValue( i, out p ) ? 1000000000L + p : i; };
			for( int nWay = 0; nWay < 2; nWay++ ) {
				var To = new Dictionary<long, HashSet<long>>();
				Action<List<int>> Chain = L => { for( int k = 1; k < L.Count; k++ ) { long a = Node( L[k - 1] ), b = Node( L[k] ); if( a == b ) continue; HashSet<long> h; if( !To.TryGetValue( a, out h ) ) To[a] = h = new HashSet<long>(); h.Add( b ); } };
				if( nWay == 0 ) foreach( LJ a in All ) { var L = a.K.Select( k => a.T[k] ).Where( i => i >= 0 ).ToList(); foreach( var g in L.GroupBy( i => x.T[i].Seg * 100000L + x.T[i].Mtl * 2 + (x.T[i].Back ? 1 : 0) ) ) if( !g.First().Equals( -1 ) && !x.T[g.First()].Back ) Chain( g.ToList() ); }
				else foreach( var g in Enumerable.Range( 0, x.T.Count ).Where( i => !x.T[i].Back ).GroupBy( i => x.T[i].Seg * 100000L + x.T[i].Mtl ) ) Chain( g.ToList() );
				// (Tarjan)
				var Num = new Dictionary<long, int>(); var Low = new Dictionary<long, int>(); var On = new HashSet<long>(); var Path = new Stack<long>(); int nNum = 0, nStuck = 0, nGroups = 0, nMax = 0;
				foreach( long r in To.Keys.ToList() ) {
					if( Num.ContainsKey( r ) ) continue;
					var Call = new Stack<KeyValuePair<long, IEnumerator<long>>>(); Action<long> In = v => { Num[v] = Low[v] = ++nNum; Path.Push( v ); On.Add( v ); HashSet<long> h; Call.Push( new KeyValuePair<long, IEnumerator<long>>( v, (To.TryGetValue( v, out h ) ? h : new HashSet<long>()).ToList().GetEnumerator() ) ); };
					In( r );
					while( Call.Count > 0 ) {
						var c = Call.Peek(); long v = c.Key;
						if( c.Value.MoveNext() ) { long t = c.Value.Current; if( !Num.ContainsKey( t ) ) In( t ); else if( On.Contains( t ) ) Low[v] = Math.Min( Low[v], Num[t] ); continue; }
						Call.Pop(); if( Call.Count > 0 ) Low[Call.Peek().Key] = Math.Min( Low[Call.Peek().Key], Low[v] );
						if( Low[v] == Num[v] ) { int n = 0; long q; do { q = Path.Pop(); On.Remove( q ); n++; } while( q != v ); if( n > 1 ) { nStuck += n; nGroups++; nMax = Math.Max( nMax, n ); } }
					}
				}
				Console.WriteLine( "{0}: {1}: {2} parents, {3} between volumes; {4} triangles on {5} circles (largest {6})", sWorld, nWay == 0 ? "each list's order" : "with the mixtures", nPar, nTied, nStuck, nGroups, nMax );
			}
		}
		static void _ParentCheck( World x, string sFile, string sWorld, bool bSay ) {
			var All = _Work( x ); var Pa = _Parents( sFile, All ); int nFix = 0, nFixOk = 0, nStr = 0, nStrOk = 0, nLs = 0, nLsOk = 0;
			foreach( LJ a in All ) {
				List<int[]> G; if( !Pa.TryGetValue( a.Key, out G ) ) continue;
				s_Open = null; if( a.Strip && _Wrong( a, a.P, true ) != 0 ) continue;
				var At = new Dictionary<string, List<int>>(); for( int k = 0; k < a.P.Count; k++ ) { string q = Decompile._RotKey( a.P[k][0], a.P[k][1], a.P[k][2] ); List<int> h; if( !At.TryGetValue( q, out h ) ) At[q] = h = new List<int>(); h.Add( k ); }
				int nBad = 0;
				foreach( int[] g in G ) {
					var P = (a.Strip ? g.Select( n => { int[] t = a.L.Want[n]; return At[Decompile._RotKey( t[0], t[1], t[2] )][0]; } ) : g).OrderBy( n => n ).ToList(); bool b = P[P.Count - 1] - P[0] == P.Count - 1;
					if( a.Strip ) { nStr++; if( b ) nStrOk++; else nBad++; } else { nFix++; if( b ) nFixOk++; else if( bSay ) Console.WriteLine( "  {0} not together in a list as compiled: {1}", a.Key, string.Join( " ", P ) ); }
				}
				if( a.Strip ) { nLs++; if( nBad == 0 ) nLsOk++; else if( bSay ) Console.WriteLine( "  {0} ({1} triangles): {2} of {3} parents' pieces apart", a.Key, a.P.Count, nBad, G.Count ); }
			}
			Console.WriteLine( "{0}: parents' pieces together: {1} of {2} in lists not stripped, {3} of {4} in stripped ones ({5} of {6} such lists whole)", sWorld, nFixOk, nFix, nStrOk, nStr, nLsOk, nLs );
		}

		// "#! listorder" lines (KindOrder.cs has them too): the compiled list's triangles in the source's order, "n", "n-m", ".c" from corner c...
		static string _Line( LJ a ) {
			var By = new Dictionary<string, Queue<int>>();
			for( int k = 0; k < a.L.Want.Count; k++ ) { int[] t = a.L.Want[k]; string q = Decompile._RotKey( t[0], t[1], t[2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
			var Refs = a.P.Select( t => { int n = By[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue(); return Tuple.Create( n, Array.IndexOf( a.L.Want[n], t[0] ) ); } ).ToList();
			var Out = new List<string>();
			for( int i = 0; i < Refs.Count; ) {
				int j = i + 1;
				if( Refs[i].Item2 == 0 && j < Refs.Count && Refs[j].Item2 == 0 && Math.Abs( Refs[j].Item1 - Refs[i].Item1 ) == 1 ) {
					int d = Refs[j].Item1 - Refs[i].Item1;
					while( j < Refs.Count && Refs[j].Item2 == 0 && Refs[j].Item1 - Refs[j - 1].Item1 == d ) j++;
					Out.Add( Refs[i].Item1 + "-" + Refs[j - 1].Item1 );
				} else Out.Add( Refs[i].Item1 + (Refs[i].Item2 != 0 ? "." + Refs[i].Item2 : "") );
				i = j;
			}
			return "#! listorder " + a.Key + " " + string.Join( " ", Out );
		}
		static List<int[]> _FromLine( LJ a, string sRefs ) {
			var Out = new List<int[]>();
			foreach( string s in sRefs.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) {
				int nDash = s.IndexOf( '-' );
				if( nDash > 0 ) { int p = int.Parse( s.Substring( 0, nDash ) ), q = int.Parse( s.Substring( nDash + 1 ) ); for( int n = p; ; n += q > p ? 1 : -1 ) { Out.Add( (int[])a.L.Want[n].Clone() ); if( n == q ) break; } continue; }
				string[] as2 = s.Split( '.' ); int[] t = a.L.Want[int.Parse( as2[0] )]; int c = as2.Length > 1 ? int.Parse( as2[1] ) : 0;
				Out.Add( new[] { t[c], t[(c + 1) % 3], t[(c + 2) % 3] } );
			}
			return Out;
		}
		static Dictionary<string, string> _ReadStore( string sFile ) {
			var Out = new Dictionary<string, string>();
			if( File.Exists( sFile ) ) foreach( string l in File.ReadAllLines( sFile ) ) { if( !l.StartsWith( "#! listorder " ) ) continue; string[] a = l.Split( new[] { ' ' }, 4 ); string s; Out.TryGetValue( a[2], out s ); Out[a[2]] = a[3]; }
			return Out;
		}

		// A list of 12 or more triangles that kept no strip is what the stripper left over: its strips, all too short to keep, one after
		// the other as they were committed.  So the compiled list tells how far an order is right (the triangles that come out in their
		// places from the first on), and the order is looked for by moves that keep the first uses and the collision data right...
		static List<int[]> _SolveBare( LJ a, long nMax, int nSeed, out long nRuns, out int nBestPrefix ) {
			nRuns = 0; nBestPrefix = 0;
			_OpenList( a );
			int N = a.L.Want.Count, nLo = StripOrder.LastLo; int[][] F = a.L.Want.ToArray(); int[] anFix = new int[N], anPk = new int[N], anAt = new int[N];
			var Pk = new Dictionary<int, int>();
			for( int i = 0; i < N; i++ ) {
				int[] h; anFix[i] = -1; anPk[i] = -1;
				if( s_Info.TryGetValue( Decompile._RotKey( F[i][0], F[i][1], F[i][2] ), out h ) && h != null ) { anFix[i] = Array.IndexOf( F[i], h[2] ); int p; if( !Pk.TryGetValue( h[0], out p ) ) Pk[h[0]] = p = Pk.Count; anPk[i] = p; anAt[i] = h[1]; }
			}
			// (the list's own vertices in their order: the number each comes in as)
			int[] anOwn = F.SelectMany( f => f ).Where( v => v >= nLo ).Distinct().OrderBy( v => v ).ToArray(); var Nth = new Dictionary<int, int>(); for( int i = 0; i < anOwn.Length; i++ ) Nth[anOwn[i]] = i;
			int[][] V = F.Select( f => f.Select( v => { int n; return Nth.TryGetValue( v, out n ) ? n : -1; } ).ToArray() ).ToArray();
			int[] Last = new int[Math.Max( 1, Pk.Count )];
			// (does face i come next where nNext vertices are in; its turn)
			Func<int, int, int, int> Turn = ( i, nNext, r0 ) => {
				int nNew = 0; for( int k = 0; k < 3; k++ ) if( V[i][k] >= nNext ) nNew++;
				if( nNew == 0 ) return anFix[i] >= 0 ? anFix[i] : r0;
				for( int t = 0; t < 3; t++ ) {
					int r = anFix[i] >= 0 ? anFix[i] : (r0 + t) % 3, n = nNext; bool b = true;
					for( int k = 0; k < 3; k++ ) { int v = V[i][(r + k) % 3]; if( v >= nNext ) { if( v != n ) { b = false; break; } n++; } }
					if( b ) return r;
					if( anFix[i] >= 0 ) break;
				}
				return -1;
			};
			Func<int[], int[], bool> Valid = ( O, R ) => {
				for( int p = 0; p < Last.Length; p++ ) Last[p] = -1;
				int nNext = 0;
				for( int k = 0; k < N; k++ ) {
					int i = O[k];
					if( anPk[i] >= 0 ) { if( anAt[i] < Last[anPk[i]] ) return false; Last[anPk[i]] = anAt[i]; }
					int r = Turn( i, nNext, R[i] ); if( r < 0 ) return false; R[i] = r;
					for( int c = 0; c < 3; c++ ) if( V[i][c] >= nNext ) nNext = V[i][c] + 1;
				}
				return true;
			};
			Func<int[], int[], List<int[]>> Make = ( O, R ) => O.Select( i => new[] { F[i][R[i]], F[i][(R[i] + 1) % 3], F[i][(R[i] + 2) % 3] } ).ToList();
			long nWhole = (long)N * 100000 + N; var Rng = new Random( nSeed ); int[][] Nb = null; int[] Rank = new int[N];
			{ var By = new Dictionary<string, int>(); for( int k = 0; k < a.P.Count; k++ ) By[Decompile._RotKey( a.P[k][0], a.P[k][1], a.P[k][2] )] = k; for( int i = 0; i < N; i++ ) { int k; Rank[i] = By.TryGetValue( Decompile._RotKey( F[i][0], F[i][1], F[i][2] ), out k ) ? k : N; } }
			for( int nStart = 0; nRuns < nMax && nStart < 400; nStart++ ) {
				// (a first valid order: those free to come next, drawn; from the compiled order the first time)
				int[] O = null, R = new int[N];
				for( int nTry = 0; nTry < 200 && O == null; nTry++ ) {
					var Left = Enumerable.Range( 0, N ).ToList(); var Out = new List<int>(); int nNext = 0; R = Enumerable.Range( 0, N ).Select( i => nStart == 0 ? 0 : Rng.Next( 3 ) ).ToArray();
					while( Left.Count > 0 ) {
						var Can = Left.Where( i => (anPk[i] < 0 || !Left.Any( j => j != i && anPk[j] == anPk[i] && anAt[j] < anAt[i] )) && Turn( i, nNext, R[i] ) >= 0 ).ToList();
						if( Can.Count == 0 ) break;
						int g = nStart == 0 && nTry == 0 ? Can[0] : nStart == 1 && nTry == 0 ? Can.OrderBy( i => Rank[i] ).First() : Can[Rng.Next( Can.Count )]; R[g] = Turn( g, nNext, R[g] ); for( int c = 0; c < 3; c++ ) if( V[g][c] >= nNext ) nNext = V[g][c] + 1;
						Out.Add( g ); Left.Remove( g );
					}
					if( Left.Count == 0 ) O = Out.ToArray();
				}
				if( O == null ) return null;
				long nCur = StripOrder.ScoreNow( Make( O, R ) ); nRuns++;
				// (the faces on an edge of each: where the compiled list and the order's part, the face wanted there and those about it are moved most)
				if( Nb == null ) Nb = Enumerable.Range( 0, N ).Select( i => Enumerable.Range( 0, N ).Where( j => j != i && F[i].Count( v => F[j].Contains( v ) ) >= 2 ).Concat( new[] { i } ).ToArray() ).ToArray();
				double fT = 1.5; long nSince = 0; long nTop = nCur; long nMiss = 0;
				for( long n = 0; nRuns < nMax && nCur < nWhole; n++ ) {
					int[] O2 = (int[])O.Clone(), R2 = (int[])R.Clone();
					int nKind = Rng.Next( 10 ), nHot = -1;
					if( Rng.Next( 10 ) < 6 ) { int w = Math.Min( N - 1, (int)(nCur / 100000) + (Rng.Next( 3 ) == 0 ? Rng.Next( 4 ) : 0) ); nHot = Nb[w][Rng.Next( Nb[w].Length )]; if( Rng.Next( 3 ) == 0 ) nHot = Nb[nHot][Rng.Next( Nb[nHot].Length )]; nHot = Array.IndexOf( O, nHot ); }
					if( nKind < 6 ) { int p = nHot >= 0 ? nHot : Rng.Next( N ), q = nKind < 3 ? Math.Max( 0, Math.Min( N - 1, p + Rng.Next( 13 ) - 6 ) ) : Rng.Next( N ); if( p == q ) continue; int t = O2[p]; if( p < q ) Array.Copy( O, p + 1, O2, p, q - p ); else Array.Copy( O, q, O2, q + 1, p - q ); O2[q] = t; }
					else if( nKind < 8 ) { int p = nHot >= 0 ? nHot : Rng.Next( N ), q = Rng.Next( N ); if( p == q ) continue; O2[p] = O[q]; O2[q] = O[p]; }
					else if( nKind == 8 ) { int nLen = 2 + Rng.Next( 6 ); if( nLen >= N ) continue; int p = Rng.Next( N - nLen + 1 ), q = Rng.Next( N - nLen + 1 ); var L = O.ToList(); var B = L.GetRange( p, nLen ); L.RemoveRange( p, nLen ); L.InsertRange( q, B ); O2 = L.ToArray(); }
					else { int i = Rng.Next( N ); if( anFix[i] >= 0 ) continue; R2[i] = (R2[i] + 1 + Rng.Next( 2 )) % 3; }
					if( ++nMiss > 200000 ) break;
					if( !Valid( O2, R2 ) ) continue;
					nMiss = 0;
					long nNow = StripOrder.ScoreNow( Make( O2, R2 ) ); nRuns++; nSince++;
					double fD = (nNow - nCur) / 100000.0;
					if( fD >= 0 || Rng.NextDouble() < Math.Exp( fD / fT ) ) { O = O2; R = R2; nCur = nNow; }
					if( nCur > nTop ) { nTop = nCur; nSince = 0; }
					fT = Math.Max( 0.15, fT * 0.9995 );
					if( nSince > (nTop < 200000 ? 3000 : 4000 + 200 * N) ) break;
				}
				nBestPrefix = Math.Max( nBestPrefix, (int)(nTop / 100000) );
				if( nBestPrefix < 2 && nRuns > 2000 ) return null;		// (no order begins as the compiled list does: it was not the stripper's)
				if( nCur == nWhole ) return Make( O, R );
			}
			return null;
		}

		// The stripped lists the source does not give, solved for the strips, the first uses and the collision data alone; each answer to the store as it is found...
		static void _SolveAll( World x, string sStore, int nMax, int nMin, int nTry, int nOnlyVol, string sWorld ) {
			var Have = _ReadStore( sStore ); int nWrong = 0, nGot = 0, nBig = 0, nPart = 0;
			var Tried = new HashSet<string>( File.Exists( sStore + ".left" ) ? File.ReadAllLines( sStore + ".left" ).Select( l => l.Split( ' ' )[0] ) : new string[0] );
			foreach( LJ a in _Work( x ).Where( a => a.Strip && !a.Two && (nOnlyVol < 0 || a.Vol == nOnlyVol) ).OrderBy( a => a.L.Want.Count ) ) {
				s_Open = null;
				int nBad = _Wrong( a, a.P, false );
				if( nBad == 0 ) continue;
				nWrong++;
				if( Have.ContainsKey( a.Key ) ) { nGot++; continue; }
				if( a.L.Want.Count > nMax || a.L.Want.Count < nMin ) { nBig++; continue; }
				if( Tried.Contains( a.Key ) ) continue;
				s_Open = null; _Setup( a );
				var W = System.Diagnostics.Stopwatch.StartNew();
				List<int[]> P = null; long nRuns = 0; int nPre = 0;
				int nSeed = a.L.Want.Count * 7919 + a.L.C.ListStart + nTry * 104729;
				if( a.L.C.Strips.Count == 0 ) { P = _SolveBare( a, s_nBare, nSeed, out nRuns, out nPre ); s_Open = null; }
				if( P == null && (a.L.C.Strips.Count > 0 || nPre >= 2) ) {
					bool bAnneal = StripInvert.AnnealSearch, bClimb = StripInvert.ForceClimb; StripInvert.AnnealSearch = s_bAnneal; StripInvert.ForceClimb = s_bAnneal;
					try { _Setup( a ); P = StripOrder.Solve( a.ListFaces, a.StripFaces, Math.Max( 100, Math.Min( 1500, 40000 / a.L.Want.Count ) ), nSeed, null, a.L.Mesh.CollTris.Count > 0 ? _Chain( a.L.Mesh, a.L.C ) : null, null ); } catch( Exception e ) { Console.WriteLine( "  {0}: {1}", a.Key, e.Message ); }
					StripInvert.AnnealSearch = bAnneal; StripInvert.ForceClimb = bClimb;
				}
				s_Open = null;
				if( P == null && a.L.C.Strips.Count == 0 && nPre >= 2 ) { long n2; P = _SolveBare( a, s_nBare * 15, nSeed + 1, out n2, out nPre ); nRuns += n2; s_Open = null; }
				int nNow = P == null ? 15 : _Wrong( a, P, false );
				Console.WriteLine( "  {0} {1} {2}: {3} triangles, wrong {4} -> {5}, {6:0.0} s{7}", sWorld, a.Key, a.L.M.Tex, a.L.Want.Count, nBad, P == null ? "left" : nNow.ToString(), W.Elapsed.TotalSeconds, nRuns > 0 ? " (no strips: " + nRuns + " runs, " + nPre + " in place)" : "" );
				if( P != null && nNow == 0 && _Take( a, P ) ) { nGot++; File.AppendAllText( sStore, _Line( a ) + "\n" ); }
				else { if( P != null ) nPart++; File.AppendAllText( sStore + ".left", a.Key + " " + a.L.Want.Count + " " + (P == null ? "left" : nNow.ToString()) + "\n" ); }
			}
			Console.WriteLine( "{0}: {1} stripped lists wrong, {2} solved, {3} outside the size, {4} in part", sWorld, nWrong, nGot, nBig, nPart );
		}

		// Triangles at one offset that hang together by no edge are charts of their own that landed alike...
		static List<RChart> _Parted( World x, List<RChart> C, double fLumel, int W, int H, Dictionary<RChart, double[]> Off ) {
			var Out = new List<RChart>();
			foreach( RChart c in C ) {
				if( c.Squeezed ) { Out.Add( c ); continue; }
				int n = c.Tris.Count; int[] anUp = Enumerable.Range( 0, n ).ToArray();
				Func<int, int> Root = null; Root = i => anUp[i] == i ? i : (anUp[i] = Root( anUp[i] ));
				for( int i = 0; i < n; i++ ) for( int j = 0; j < i; j++ ) {
					if( Root( i ) == Root( j ) ) continue;
					float[] p = x.T[c.Tris[i]].P, q = x.T[c.Tris[j]].P; int nSame = 0;
					for( int a = 0; a < 3; a++ ) for( int b = 0; b < 3; b++ ) if( Math.Abs( p[3 * a] - q[3 * b] ) < 0.01 && Math.Abs( p[3 * a + 1] - q[3 * b + 1] ) < 0.01 && Math.Abs( p[3 * a + 2] - q[3 * b + 2] ) < 0.01 ) { nSame++; break; }
					if( nSame >= 2 ) anUp[Root( i )] = Root( j );
				}
				var Gs = Enumerable.Range( 0, n ).GroupBy( i => Root( i ) ).ToList();
				if( Gs.Count == 1 ) { Out.Add( c ); continue; }
				double[] o = Off[c];
				// (boxes that lie over each other are one chart: a needle's edge can match none within the hundredth and be linked all the same)
				var Bs = Gs.Select( g => { RChart d = new RChart { Tris = g.Select( i => c.Tris[i] ).ToList() }; _Box( x, d, o[0], o[1], fLumel, W, H ); return d; } ).ToList();
				for( bool bAny = true; bAny; ) {
					bAny = false;
					for( int i = 0; i < Bs.Count && !bAny; i++ ) for( int j = 0; j < i && !bAny; j++ ) if( Bs[i].U < Bs[j].U + Bs[j].W && Bs[j].U < Bs[i].U + Bs[i].W && Bs[i].V < Bs[j].V + Bs[j].H && Bs[j].V < Bs[i].V + Bs[i].H ) { Bs[j].Tris.AddRange( Bs[i].Tris ); _Box( x, Bs[j], o[0], o[1], fLumel, W, H ); Bs.RemoveAt( i ); bAny = true; }
				}
				if( Bs.Count == 1 ) { Out.Add( c ); continue; }
				if( s_bSay ) Console.WriteLine( "    parted: chart at {0},{1} {2}x{3}: {4}", c.U, c.V, c.W, c.H, string.Join( " | ", Gs.Select( g => { RChart d = new RChart { Tris = g.Select( i => c.Tris[i] ).ToList() }; _Box( x, d, o[0], o[1], fLumel, W, H ); return d.U + "," + d.V + " " + d.W + "x" + d.H + ": " + string.Join( " ", d.Tris.Take( 8 ).Select( i => x.T[i].Mtl + ":" + x.T[i].Index + (d.Tris.Count < 3 ? "(" + string.Join( ",", x.T[i].P.Select( v => v.ToString( "0.###" ) ) ) + ")" : "") ) ); } ) ) );
				foreach( RChart d in Bs ) { d.Tris.Sort(); Off[d] = o; Out.Add( d ); }
			}
			return Out;
		}
		static void _Box( World x, RChart c, double u, double v, double fLumel, int W, int H ) {
			var b = new LightPack.Chart(); b.Tris = c.Tris;
			LightPack._Boxes( x.T, new List<LightPack.Chart> { b }, (float)fLumel );
			double fU = u + b.Min[b.AxU] / fLumel - 0.5, fV = v + b.Min[b.AxV] / fLumel - 0.5;
			c.U = (int)Math.Round( fU ); c.V = (int)Math.Round( fV ); c.W = Math.Min( W, Math.Max( 6, b.W ) ); c.H = Math.Min( H, Math.Max( 6, b.H ) );
			c.Whole = Math.Abs( fU - c.U ) <= 0.3 && Math.Abs( fV - c.V ) <= 0.3;
		}

		// One volume's materials gone through in pasm's order, each one's triangles merged from its lists so that every chart begins where
		// the packing gives it retail's place; where no list's next triangle does, one that would is moved up in its list as far as the list
		// stays retail's...
		internal class Page {
			public int[] Top; public int W, H; public HashSet<RChart> Begun = new HashSet<RChart>();
			public Page Copy() { return new Page { Top = (int[])Top.Clone(), W = W, H = H, Begun = new HashSet<RChart>( Begun ) }; }
			public bool Fits( RChart c ) { int u, v; foreach( RChart d in c.Under ) if( !Begun.Contains( d ) ) return false; return _Place( Top, W, H, c.W, c.H, out u, out v ) && u == c.U && v == c.V; }
			public void Lay( RChart c ) { for( int k = 0; k < c.W; k++ ) Top[c.U + k] = Math.Max( Top[c.U + k], c.V + c.H ); Begun.Add( c ); }
		}
		class Tally { public int Forced, Moved, Mats, BackForced, Mixed; }

		static long s_nTries, s_nStuck;
		static bool _Try( LJ a, List<int> PNew, int nTurnAt = -1, int nTurn = 0 ) {
			s_nTries++;
			var P = PNew.Select( p => (int[])a.P[p].Clone() ).ToList(); var K = PNew.Select( p => a.K[p] ).ToList();
			if( nTurnAt >= 0 && nTurn > 0 ) { int[] t = P[nTurnAt]; P[nTurnAt] = new[] { t[nTurn], t[(nTurn + 1) % 3], t[(nTurn + 2) % 3] }; }
			if( !a.Strip && a.Right ) return false;
			if( (a.Kin != null || a.Alts != null) && a.Apart( K, P ) > a.Apart( a.K, a.P ) ) return false;
			if( a.Right && _Wrong( a, P, true ) != 0 ) return false;
			a.P = P; a.K = K; return true;
		}

		// One material of a volume: its lists' orders merged into one (see above).  Run again from the page it began with when a list or a wish changes...
		class Mat {
			public World x; public int Vol, Seg, Mtl, First, Tris; public bool Two, Say; public List<LJ> Mine; public Dictionary<int, RChart> Of; public Page Begin, End; public Tally Y;
			public int[] Prio;		// (which of the triangles free to come next goes first: null, as the source has them)
			public List<int> M; public int Forced, BackForced; public List<int> Hot = new List<int>();		// (Hot: the triangles about the charts out of place)
			public HashSet<int> BadSeed;		// (triangles that would begin their chart with another set than retail's: pasm asks each neighbour's normal against the first's)
			bool _Begins( int n, bool b, Page Now ) { int i = First + n + (b ? Tris : 0); HashSet<RChart> r; return Now.Fits( _Chart( n, b ) ) && !BadSeed.Contains( i ) && (!Req.TryGetValue( i, out r ) || r.All( c => Now.Begun.Contains( c ) )); }
			public Dictionary<int, HashSet<RChart>> Req;		// (and those that would take a neighbour of another chart's along, unless that chart is begun before)
			public List<Tuple<int, int>> Wish = new List<Tuple<int, int>>();		// (first before second: the edges' links ask for it)
			List<List<int>> Chains = new List<List<int>>();
			RChart _Chart( int n, bool b ) { RChart c; return Of.TryGetValue( First + n + (b ? Tris : 0), out c ) ? c : null; }
			void _Make() {
				Chains.Clear(); var In = new HashSet<int>();
				foreach( LJ a in Mine ) for( int nPass = 0; nPass < (Two ? 2 : 1); nPass++ ) {
					var Ch = a.K.Select( k => a.T[k] - First - nPass * Tris ).Where( n => n >= 0 && n < Tris && (nPass == 0 || s_CutTris == null || !s_CutTris.Contains( First + n )) ).ToList();
					if( Ch.Count > 0 ) { Chains.Add( Ch ); if( nPass == 0 ) foreach( int n in Ch ) In.Add( n ); }
				}
				var Rest = Enumerable.Range( 0, Tris ).Where( n => !In.Contains( n ) ).ToList();
				if( Rest.Count > 0 ) Chains.Add( Rest );
			}
			// (its lists' orders, each the fronts alone; what is in no list by itself)
			public List<List<int>> Fronts() {
				var Out = new List<List<int>>(); var In = new HashSet<int>();
				foreach( LJ a in Mine ) { var L = a.K.Select( k => a.T[k] - First ).Where( n => n >= 0 && n < Tris ).ToList(); foreach( int n in L ) In.Add( n ); if( L.Count > 0 ) Out.Add( L ); }
				for( int n = 0; n < Tris; n++ ) if( !In.Contains( n ) ) Out.Add( new List<int> { n } );
				return Out;
			}
			// (false: the wishes contradict the lists)
			public bool Run() {
				_Make(); List<int> HotNow = new List<int>(), HotBest = HotNow;
				var Before = new List<Tuple<int, int>>();		// (first before second, asked for by the backs)
				int nBest = int.MaxValue; List<int> MBest = null; Page PgBest = null; int nBestF = 0, nBestB = 0; bool bWish = true;
				for( int nRound = 0; nRound < 400; nRound++ ) {
					Page Now = Begin.Copy(); var Mt = new List<int>(); int nForced = 0, nBackForced = 0, nMoves = 0, nAtLast = -1, nHere = 0; bool bAgain = false; HotNow = new List<int>();
					int[] anAt = new int[Chains.Count]; bool[] abIn = new bool[Tris];
					var InN = new int[Tris]; foreach( var Ch in Chains ) foreach( int n in Ch ) InN[n]++;
					var Need = new Dictionary<int, List<int>>(); foreach( var b in Before.Concat( Wish ) ) { List<int> l; if( !Need.TryGetValue( b.Item2, out l ) ) Need[b.Item2] = l = new List<int>(); l.Add( b.Item1 ); }
					while( Mt.Count < Tris && !bAgain ) {
						// (the triangles next in every list that has them)
						var Heads = new Dictionary<int, int>();
						for( int c = 0; c < Chains.Count; c++ ) { while( anAt[c] < Chains[c].Count && abIn[Chains[c][anAt[c]]] ) anAt[c]++; if( anAt[c] < Chains[c].Count ) { int h; Heads.TryGetValue( Chains[c][anAt[c]], out h ); Heads[Chains[c][anAt[c]]] = h + 1; } }
						List<int> nd;
						var Free = Heads.Where( h => h.Value == InN[h.Key] && (!Need.TryGetValue( h.Key, out nd ) || nd.All( b => abIn[b] )) ).Select( h => h.Key ).OrderBy( n => Prio == null ? n : Prio[n] ).ToList();
						if( Free.Count == 0 ) {
							if( Before.Count > 0 ) { Before.Clear(); nRound = Math.Max( nRound, 398 ); bAgain = true; break; }
							bWish = false;
							Free = Heads.Keys.OrderBy( n => n ).Take( 1 ).ToList();		// (lists that contradict each other)
						}
						int nPick = -1;
						// (with an order wished for, the first in it that may come, whether it begins a chart or not)
						if( Prio != null ) foreach( int n in Free ) { RChart c = _Chart( n, false ); if( c == null || Now.Begun.Contains( c ) ) { nPick = n; break; } if( _Begins( n, false, Now ) ) { nPick = n; Now.Lay( c ); break; } }
						if( nPick < 0 ) foreach( int n in Free ) { RChart c = _Chart( n, false ); if( c == null || Now.Begun.Contains( c ) ) { nPick = n; break; } }
						if( nPick < 0 ) foreach( int n in Free ) if( _Begins( n, false, Now ) ) { nPick = n; Now.Lay( _Chart( n, false ) ); break; }
						if( nPick < 0 ) {
							// (none begins a chart that fits: which would, of this material's)
							var Fit = Enumerable.Range( 0, Tris ).Where( n => !abIn[n] && _Chart( n, false ) != null && !Now.Begun.Contains( _Chart( n, false ) ) && _Begins( n, false, Now ) ).GroupBy( n => _Chart( n, false ) ).Where( g => g.Key != null && !Now.Begun.Contains( g.Key ) && Now.Fits( g.Key ) ).ToList();
							if( nAtLast != Mt.Count ) { nAtLast = Mt.Count; nHere = 0; }
							if( !Two && ++nMoves <= 4 * Tris && ++nHere <= 6 && _MoveUp( Fit, Now, abIn, Need ) ) { Y.Moved++; _Make(); InN = new int[Tris]; foreach( var Ch in Chains ) foreach( int n in Ch ) InN[n]++; anAt = new int[Chains.Count]; continue; }
							// (left: the chart laid as retail has it, its triangle out of place)
							if( Say && nForced < 2 ) foreach( int n in Free ) { RChart c = _Chart( n, false ); int u, v; _Place( Now.Top, Now.W, Now.H, c.W, c.H, out u, out v ); Console.WriteLine( "      {0}: its chart {1},{2} {3}x{4} of {5}, the packing now gives {6},{7}; under it {8}", n, c.U, c.V, c.W, c.H, string.Join( " ", c.Tris.Take( 12 ).Select( i => x.T[i].Mtl + ":" + x.T[i].Index ) ), u, v, string.Join( " ", Enumerable.Range( c.U, c.W ).Select( z => Now.Top[z] ).Distinct() ) ); }
							nForced++; HotNow.AddRange( Free ); foreach( var g in Fit ) HotNow.AddRange( g );
							if( Say ) Console.WriteLine( "    {0}.{1} {2}: triangle {3} of {4}: next {5} begin charts that do not fit; {6}", Vol, Mtl, x.F.Segments[Seg].Materials[Mtl].Layers[0].Texnames[0], Mt.Count, Tris, string.Join( ",", Free ), Fit.Count == 0 ? "none of this material's does" : "wanted " + string.Join( " or ", Fit.Take( 4 ).Select( g => string.Join( ",", g.Take( 4 ) ) ) ) );
							if( Fit.Count > 0 ) Now.Lay( Fit[0].Key ); else { nPick = Free[0]; Now.Lay( _Chart( nPick, false ) ); }
							if( nPick < 0 ) continue;
						}
						abIn[nPick] = true; Mt.Add( nPick );
					}
					if( bAgain ) continue;
					if( Two ) {
						for( int k = 0; k < Tris; k++ ) {
							RChart c = _Chart( Mt[k], true ); if( c == null || Now.Begun.Contains( c ) ) continue;
							if( _Begins( Mt[k], true, Now ) ) { Now.Lay( c ); continue; }
							var Fit = Mt.Skip( k + 1 ).Where( n => _Chart( n, true ) != null && !Now.Begun.Contains( _Chart( n, true ) ) && _Begins( n, true, Now ) ).GroupBy( n => _Chart( n, true ) ).Where( g => g.Key != null && !Now.Begun.Contains( g.Key ) && Now.Fits( g.Key ) ).ToList();
							nBackForced++;
							if( nBackForced == 1 && nForced == 0 && nRound < 397 ) foreach( var g in Fit ) foreach( int n in g ) {
								var b = Tuple.Create( n, Mt[k] );
								if( bAgain || Before.Contains( b ) || Before.Contains( Tuple.Create( Mt[k], n ) ) || Chains.Any( Ch => { int p = Ch.IndexOf( Mt[k] ), q = Ch.IndexOf( n ); return p >= 0 && q > p; } ) ) continue;
								Before.Add( b ); bAgain = true;
							}
							if( Fit.Count > 0 ) { Now.Lay( Fit[0].Key ); k--; } else Now.Lay( c );
						}
					}
					if( nForced + nBackForced < nBest ) { nBest = nForced + nBackForced; MBest = Mt; PgBest = Now; HotBest = HotNow; nBestF = nForced; nBestB = nBackForced; }
					if( nBest == 0 || !bAgain ) break;
				}
				M = MBest; Hot = HotBest; End = PgBest; Forced = nBestF; BackForced = nBestB;
				return bWish && M != null;
			}
			bool _MoveUp( List<IGrouping<RChart, int>> Fit, Page Now, bool[] abIn, Dictionary<int, List<int>> Need ) {
				foreach( var g in Fit ) foreach( int n in g ) foreach( LJ a in Mine ) {
					var Idx = a.K.Select( k => a.T[k] - First ).ToList(); int p = Idx.IndexOf( n ), q = 0; if( p < 0 ) continue;
					while( q < p && !(Idx[q] >= 0 && Idx[q] < Tris && !abIn[Idx[q]]) ) q++;
					if( q >= p ) continue;
					// (up to the list's next place; or what begins charts that do not fit, behind it)
					var Up = Enumerable.Range( 0, a.K.Count ).ToList(); Up.RemoveAt( p ); Up.Insert( q, p );
					for( int r = 0; r < 3; r++ ) if( _Try( a, Up, q, r ) ) return true;
					var Bad = new List<int>(); var Ok = new List<int>();
					for( int z = q; z < p; z++ ) { RChart c = _Chart( Idx[z], false ); List<int> nd; if( (c != null && !Now.Begun.Contains( c ) && c != g.Key) || (Need.TryGetValue( Idx[z], out nd ) && nd.Any( w => !abIn[w] )) ) Bad.Add( z ); else Ok.Add( z ); }
					if( _Try( a, Enumerable.Range( 0, q ).Concat( Ok ).Concat( new[] { p } ).Concat( Bad ).Concat( Enumerable.Range( p + 1, a.K.Count - p - 1 ) ).ToList() ) ) return true;
				}
				return false;
			}
			// (written into the source: the triangles in the merged order, a stripped list's from the corners its order has)
			public void Write() {
				ApeSegment sg = x.F.Segments[Seg]; ApeMaterial m = sg.Materials[Mtl];
				uint[] Was = sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ).ToArray(); int[] anTurn = new int[Tris];
				if( !Two ) foreach( LJ a in Mine ) for( int p = 0; p < a.K.Count; p++ ) { int n = a.T[a.K[p]] - First; if( n >= 0 && n < Tris ) anTurn[n] = Math.Max( 0, Array.IndexOf( a.L.In[a.K[p]], a.P[p][0] ) ); }
				for( int k = 0; k < Tris; k++ ) for( int c = 0; c < 3; c++ ) sg.Indices[(int)m.FirstIndex + k * 3 + c] = Was[M[k] * 3 + (anTurn[M[k]] + c) % 3];
			}
		}

		// The edge links for any order of the world's triangles (LightPack.Neighbours), from the pairs that share an edge found once...
		class Links {
			World x; public int[][] To; int[][] Ei, Ej;		// (each triangle's sharers either way; its own edge and theirs, as the scan from it names them)
			int[] Pos, Order, Found; int[][] E;
			// (a needle has two corners within the hundredth of each other: which edge a sharer finds, and whether it finds one, hangs on the corner
			// each of the two begins with)
			bool[] Needle; public int[] Turn;
			bool _Match( int i, int j, out int nEi, out int nEj ) {
				const double EPS = 0.01; float[] p = x.T[i].P, r = x.T[j].P; int m = 0, a0 = 0, a1 = 0, b0 = 0, b1 = 0; nEi = nEj = 0;
				for( int c = 0; c < 3 && m < 2; c++ ) for( int d = 0; d < 3; d++ ) {
					int a = (Turn[i] + c) % 3, b = (Turn[j] + d) % 3;
					if( Math.Abs( (double)p[3 * a] - r[3 * b] ) < EPS && Math.Abs( (double)p[3 * a + 1] - r[3 * b + 1] ) < EPS && Math.Abs( (double)p[3 * a + 2] - r[3 * b + 2] ) < EPS ) { if( m == 0 ) { a0 = c; b0 = d; } else { a1 = c; b1 = d; } m++; break; }
				}
				if( m != 2 ) return false;
				// (pasm's names, two times one corner the third edge, put back on the corners as the source has them)
				Func<int, int, int, int> Edge = ( u, v, t ) => { int e = u + v == 1 ? 0 : u + v == 3 ? 1 : 2; return (e + t) % 3; };
				nEi = Edge( a0, a1, Turn[i] ); nEj = Edge( b0, b1, Turn[j] ); return true;
			}
			public Links( World w ) {
				x = w; var T = x.T; int n = T.Count; const double EPS = 0.01;
				Func<float, long> Cell = v => (long)Math.Floor( v / EPS );
				var Grid = new Dictionary<Tuple<long, long, long>, List<int>>();
				for( int i = 0; i < n; i++ ) for( int c = 0; c < 3; c++ ) { var k = Tuple.Create( Cell( T[i].P[3 * c] ), Cell( T[i].P[3 * c + 1] ), Cell( T[i].P[3 * c + 2] ) ); List<int> L; if( !Grid.TryGetValue( k, out L ) ) Grid[k] = L = new List<int>(); if( L.Count == 0 || L[L.Count - 1] != i ) L.Add( i ); }
				float[] Cen = new float[n * 3], Rad = new float[n];
				for( int i = 0; i < n; i++ ) {
					float[] o = new float[3];
					for( int k = 0; k < 3; k++ ) {
						float lo = Math.Min( T[i].P[k], Math.Min( T[i].P[3 + k], T[i].P[6 + k] ) ), hi = Math.Max( T[i].P[k], Math.Max( T[i].P[3 + k], T[i].P[6 + k] ) );
						Cen[3 * i + k] = (float)(((double)lo + hi) * 0.5); o[k] = hi - Cen[3 * i + k];
					}
					Rad[i] = IntelSse.Rcp( IntelSse.Rsqrt( (float)((double)o[0] * o[0] + (double)o[1] * o[1] + (double)o[2] * o[2]) ) );
				}
				Turn = new int[n]; Needle = new bool[n];
				for( int i = 0; i < n; i++ ) for( int a = 0; a < 3; a++ ) { int b = (a + 1) % 3; if( Enumerable.Range( 0, 3 ).All( k => Math.Abs( T[i].P[3 * a + k] - T[i].P[3 * b + k] ) < 0.021 ) ) Needle[i] = true; }
				To = new int[n][]; Ei = new int[n][]; Ej = new int[n][];
				Func<int, int, int> EdgeOf = ( a, b ) => a + b == 1 ? 0 : a + b == 3 ? 1 : 2;
				for( int i = 0; i < n; i++ ) {
					var Near = new SortedSet<int>(); var t = new List<int>(); var ei = new List<int>(); var ej = new List<int>();
					for( int c = 0; c < 3; c++ ) {
						long gx = Cell( T[i].P[3 * c] ), gy = Cell( T[i].P[3 * c + 1] ), gz = Cell( T[i].P[3 * c + 2] );
						for( long dx = -1; dx <= 1; dx++ ) for( long dy = -1; dy <= 1; dy++ ) for( long dz = -1; dz <= 1; dz++ ) { List<int> L; if( Grid.TryGetValue( Tuple.Create( gx + dx, gy + dy, gz + dz ), out L ) ) foreach( int j in L ) if( j != i ) Near.Add( j ); }
					}
					foreach( int j in Near ) {
						float fD = Rad[i] + Rad[j]; bool bApart = false;
						for( int k = 0; k < 3; k++ ) if( Math.Abs( Cen[3 * i + k] - Cen[3 * j + k] ) > fD ) bApart = true;
						if( bApart ) continue;
						int[] ci = new int[2], cj = new int[2]; int m = 0;
						for( int a = 0; a < 3 && m < 2; a++ ) for( int b = 0; b < 3; b++ ) if( Math.Abs( (double)T[i].P[3 * a] - T[j].P[3 * b] ) < EPS && Math.Abs( (double)T[i].P[3 * a + 1] - T[j].P[3 * b + 1] ) < EPS && Math.Abs( (double)T[i].P[3 * a + 2] - T[j].P[3 * b + 2] ) < EPS ) { ci[m] = a; cj[m] = b; m++; break; }
						if( m != 2 && !((Needle[i] || Needle[j]) && m > 0) ) continue;
						t.Add( j ); ei.Add( EdgeOf( ci[0], ci[1] ) ); ej.Add( EdgeOf( cj[0], cj[1] ) );
					}
					To[i] = t.ToArray(); Ei[i] = ei.ToArray(); Ej[i] = ej.ToArray();
				}
				Pos = Enumerable.Range( 0, n ).ToArray(); Order = Enumerable.Range( 0, n ).ToArray(); Found = new int[n]; E = Enumerable.Range( 0, n ).Select( i => new int[3] ).ToArray();
			}
			public void Put( Mat m ) {
				for( int k = 0; k < m.Tris; k++ ) for( int b = 0; b < (m.Two ? 2 : 1); b++ ) { int i = m.First + m.M[k] + b * m.Tris, p = m.First + k + b * m.Tris; Pos[i] = p; Order[p] = i; }
				if( !m.Two ) foreach( LJ a in m.Mine ) for( int p = 0; p < a.K.Count; p++ ) { int i = a.T[a.K[p]]; if( i >= m.First && i < m.First + m.Tris ) Turn[i] = Math.Max( 0, Array.IndexOf( a.L.In[a.K[p]], a.P[p][0] ) ); }
			}
			public int At( int i ) { return Pos[i]; }
			// (lab: the links as they stand against LightPack's own of the source as written)
			public void Check( int nVol, ApeFile f ) {
				Off( nVol, new Dictionary<int, RChart>(), null ); var T2 = LightPack.Triangles( f ); int[][] E2 = LightPack.Neighbours( T2 ); int nSay = 0;
				for( int p = 0; p < T2.Count; p++ ) {
					int i = Order[p]; if( x.T[i].Vol != nVol ) continue;
					for( int e = 0; e < 3; e++ ) { int a = E[i][(e + Turn[i]) % 3], b = E2[p][e]; if( b >= 0 ) b = Order[b]; if( a != b && nSay++ < 12 ) Console.WriteLine( "      link {0}:{1} needle {2} turn {3} edge {4}: {5} here, {6} written", x.T[i].Mtl, x.T[i].Index, Needle[i], Turn[i], e, a < 0 ? "none" : x.T[a].Vol + "." + x.T[a].Mtl + ":" + x.T[a].Index + " needle " + Needle[a] + " turn " + Turn[a], b < 0 ? "none" : x.T[b].Vol + "." + x.T[b].Mtl + ":" + x.T[b].Index + " needle " + Needle[b] + " known " + To[i].Contains( b ) + " found " + Found[i] + "," + Found[b] + " places " + p + "," + Pos[b] + " mine " + string.Join( " ", E[i].Select( z => z < 0 ? "-" : x.T[z].Vol + "." + x.T[z].Mtl + ":" + x.T[z].Index ) ) + " theirs " + string.Join( " ", E2[p].Select( z => z < 0 ? "-" : x.T[Order[z]].Vol + "." + x.T[Order[z]].Mtl + ":" + x.T[Order[z]].Index ) ) ); }
				}
				if( nSay > 0 ) Console.WriteLine( "      {0} links other than the written source's", nSay );
			}
			// (a material's triangles in another order, tried before its lists are asked)
			public void PutAs( Mat m, List<int> M ) { var Was = m.M; m.M = M; Put( m ); m.M = Was; }
			// (the triangles whose links can touch the volume's: its own, their sharers and those one further, in the world's order)
			int m_nVol = -1; List<int> m_Places; int[] m_Mark;
			void _Near( int nVol ) {
				if( m_nVol == nVol ) return;
				m_nVol = nVol; m_Mark = new int[x.T.Count]; var S = new List<int>();
				for( int i = 0; i < x.T.Count; i++ ) if( x.T[i].Vol == nVol ) { m_Mark[i] = 1; S.Add( i ); }
				for( int r = 0; r < 3; r++ ) foreach( int i in S.ToList() ) foreach( int j in To[i] ) if( m_Mark[j] == 0 ) { m_Mark[j] = 1; S.Add( j ); }
				// (whole materials change places only among themselves: the places marked are those of the volume's materials and the others' own)
				m_Places = S.Select( i => Pos[i] ).OrderBy( p => p ).ToList();
			}
			// The triangles of a chart that would not begin it as retail has it: with the links as they stand (bLinks), or by the normals alone...
			public IEnumerable<int> BadSeeds( RChart c, int nVol, Dictionary<int, RChart> Of, bool bLinks ) {
				var T = x.T; var Bad = new List<int>(); var FirstAt = new Dictionary<RChart, int>();
				Func<RChart, int> At = d => { int n; if( !FirstAt.TryGetValue( d, out n ) ) FirstAt[d] = n = d.Tris.Min( i => Pos[i] ); return n; };
				foreach( int i in c.Tris ) {
					float[] n0 = T[i].N; int nAxis = LightPack._Axis( n0 );
					Func<int, bool> Near = j => { float[] m = T[j].N; return n0[0] * m[0] + n0[1] * m[1] + n0[2] * m[2] > 0.9f && LightPack._Axis( m ) == nAxis; };
					bool bBad = c.Tris.Any( j => j != i && !Near( j ) );
					if( !bBad && bLinks ) {
						var Set = new HashSet<int> { i }; var Todo = new Stack<int>(); Todo.Push( i );
						while( Todo.Count > 0 && !bBad ) { int k = Todo.Pop(); for( int e = 0; e < 3; e++ ) { int j = E[k][e]; RChart d; if( j < 0 || T[j].Unlit || T[j].Vol != nVol || Set.Contains( j ) || !Near( j ) ) continue; if( !Of.TryGetValue( j, out d ) || d != c ) { if( d != null && At( d ) < At( c ) ) continue; bBad = true; break; } Set.Add( j ); Todo.Push( j ); } }
						if( Set.Count != c.Tris.Count ) bBad = true;
					}
					if( bBad ) Bad.Add( i );
				}
				return Bad.Count == c.Tris.Count ? new List<int>() : Bad;
			}
			// What must be begun before a triangle may begin its chart, with the links as they stand: the charts of the neighbours it would take along...
			public void Needs( RChart c, int nVol, Dictionary<int, RChart> Of, HashSet<int> BadSeed, Dictionary<int, HashSet<RChart>> Req ) {
				var T = x.T; var Now = new Dictionary<int, HashSet<RChart>>(); var Short = new List<int>();
				foreach( int i in c.Tris ) {
					float[] n0 = T[i].N; int nAxis = LightPack._Axis( n0 ); var Set = new HashSet<int> { i }; var Todo = new Stack<int>(); Todo.Push( i ); var R = new HashSet<RChart>(); bool bLone = false;
					while( Todo.Count > 0 ) {
						int k = Todo.Pop();
						for( int e = 0; e < 3; e++ ) {
							int j = E[k][e]; if( j < 0 || T[j].Unlit || T[j].Vol != nVol || Set.Contains( j ) ) continue;
							float[] m = T[j].N; if( !(n0[0] * m[0] + n0[1] * m[1] + n0[2] * m[2] > 0.9f) || LightPack._Axis( m ) != nAxis ) continue;
							RChart d; if( !Of.TryGetValue( j, out d ) ) { bLone = true; continue; }
							if( d != c ) { R.Add( d ); continue; }
							Set.Add( j ); Todo.Push( j );
						}
					}
					if( Set.Count != c.Tris.Count || bLone ) Short.Add( i );
					Now[i] = R;
				}
				if( Short.Count < c.Tris.Count ) foreach( int i in Short ) BadSeed.Add( i );
				foreach( var kv in Now ) if( kv.Value.Count > 0 ) Req[kv.Key] = kv.Value; else Req.Remove( kv.Key );
			}
			// (lab: a triangle's sharers, each with its place, its retail chart and the edge it has in common, and the links as they stand)
			public void Tell( int i, Dictionary<int, RChart> Of ) {
				Func<int, string> Nm = j => { RChart c; Of.TryGetValue( j, out c ); return x.T[j].Vol + "." + x.T[j].Mtl + ":" + x.T[j].Index + (x.T[j].Back ? "b" : "") + "@" + Pos[j] + (c == null ? "" : "=" + c.U + "," + c.V); };
				Console.WriteLine( "        {0} n({1:0.##},{2:0.##},{3:0.##}): {4}; links {5}", Nm( i ), x.T[i].N[0], x.T[i].N[1], x.T[i].N[2], string.Join( " ", Enumerable.Range( 0, To[i].Length ).OrderBy( q => Ei[i][q] ).ThenBy( q => Pos[To[i][q]] ).Select( q => "e" + Ei[i][q] + " " + Nm( To[i][q] ) ) ), string.Join( " ", E[i].Select( z => z < 0 ? "-" : Nm( z ) ) ) );
			}
			// The volume's triangles in charts that are not retail's; Bad gets them...
			public int Off( int nVol, Dictionary<int, RChart> Of, List<int> Bad ) {
				var T = x.T; _Near( nVol );
				foreach( int i in m_Places ) { Found[Order[i]] = 0; E[Order[i]][0] = E[Order[i]][1] = E[Order[i]][2] = -1; }
				var L = new List<int>();
				foreach( int p in m_Places ) {
					int i = Order[p]; if( Found[i] >= 3 ) continue;
					int[] to = To[i]; L.Clear();
					for( int q = 0; q < to.Length; q++ ) if( Pos[to[q]] > p && m_Mark[to[q]] != 0 ) { int z = L.Count; L.Add( q ); while( z > 0 && Pos[to[L[z - 1]]] > Pos[to[q]] ) { L[z] = L[z - 1]; z--; } L[z] = q; }
					foreach( int q in L ) { if( Found[i] >= 3 ) break; int ei = Ei[i][q], ej = Ej[i][q]; if( (Needle[i] || Needle[to[q]]) && !_Match( i, to[q], out ei, out ej ) ) continue; E[i][ei] = to[q]; Found[i]++; E[to[q]][ej] = i; Found[to[q]]++; }
				}
				int nOff = 0; var Taken = new HashSet<int>(); var Todo = new Stack<int>(); var Set = new List<int>();
				foreach( int p in m_Places ) {
					int i = Order[p]; if( T[i].Vol != nVol || T[i].Unlit || !Taken.Add( i ) ) continue;
					float[] n0 = T[i].N; int nAxis = LightPack._Axis( n0 ); Set.Clear(); Set.Add( i ); Todo.Push( i );
					while( Todo.Count > 0 ) {
						int k = Todo.Pop();
						for( int e = 0; e < 3; e++ ) {
							int j = E[k][e]; if( j < 0 || T[j].Unlit || T[j].Vol != nVol || Taken.Contains( j ) ) continue;
							float[] m = T[j].N; if( !(n0[0] * m[0] + n0[1] * m[1] + n0[2] * m[2] > 0.9f) || LightPack._Axis( m ) != nAxis ) continue;
							Taken.Add( j ); Set.Add( j ); Todo.Push( j );
						}
					}
					RChart c; Of.TryGetValue( i, out c );
					if( c != null && c.Tris.Count == Set.Count && Set.All( j => { RChart d; return Of.TryGetValue( j, out d ) && d == c; } ) ) continue;
					nOff += Set.Count; if( Bad != null ) { Bad.AddRange( Set ); if( c != null ) Bad.AddRange( c.Tris ); }
				}
				return nOff;
			}
		}

		// Where a chart is not retail's, triangles about its edges change places, in a list as far as it stays retail's, between lists by a wish...
		static int _Link( World x, int nVol, List<Mat> Ms, Links Lk, Dictionary<int, RChart> Of, bool bSay, ref int nSteps ) {
			foreach( Mat m in Ms ) Lk.Put( m );
			Func<int, Mat> MatOf = i => Ms.FirstOrDefault( m => i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) );
			var Bad = new List<int>(); int nOff = Lk.Off( nVol, Of, Bad );
			for( bool bAny = true; bAny && nOff > 0; ) {
				bAny = false;
				var Pairs = new List<Tuple<int, int>>(); var Seen = new HashSet<Tuple<int, int>>();
				foreach( int i in Bad.Distinct() ) {
					var Round = Lk.To[i].Concat( new[] { i } ).ToList();
					foreach( int a in Round ) foreach( int b in Lk.To[a] ) { var p = Lk.At( a ) < Lk.At( b ) ? Tuple.Create( a, b ) : Tuple.Create( b, a ); if( Seen.Add( p ) ) Pairs.Add( p ); }
				}
				foreach( var pr in Pairs ) {
					// (a comes before b now: b before a)
					int a = pr.Item1, b = pr.Item2; Mat m = MatOf( a ); if( m == null || m != MatOf( b ) || Lk.At( a ) > Lk.At( b ) ) continue;
					int na = (a - m.First) % m.Tris, nb = (b - m.First) % m.Tris; if( na == nb ) continue;
					bool bSame = !m.Two && m.Mine.Any( l => l.T.Contains( a ) && l.T.Contains( b ) ), bGot = false;
					for( int nWay = 0; nWay < 3 && !bGot; nWay++ ) {
						// (what the change would do to the links alone: b to a's place, a to b's, the two exchanged)
						var M2 = m.M.ToList(); int pa = M2.IndexOf( na ), pb = M2.IndexOf( nb ); if( pa > pb ) break;
						if( nWay == 0 ) { M2.RemoveAt( pb ); M2.Insert( pa, nb ); } else if( nWay == 1 ) { M2.RemoveAt( pa ); M2.Insert( pb, na ); } else { M2[pa] = nb; M2[pb] = na; }
						Lk.PutAs( m, M2 ); int nCast = Lk.Off( nVol, Of, null ); Lk.Put( m );
						if( nCast >= nOff ) continue;
						var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepW = m.Wish.ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End;
						for( int nTurn = 0; nTurn < (bSame && nWay < 2 ? 3 : 1) && !bGot; nTurn++ ) {
							bool bDone = true;
							if( !bSame ) m.Wish.Add( Tuple.Create( nb, na ) );
							else {
								LJ L = m.Mine.First( l => l.T.Contains( a ) && l.T.Contains( b ) );
								int p = L.K.FindIndex( k => L.T[k] == a ), q = L.K.FindIndex( k => L.T[k] == b ); if( p < 0 || q < 0 || p > q ) break;
								var New = Enumerable.Range( 0, L.K.Count ).ToList(); int nAt = -1;
								if( nWay == 0 ) { New.RemoveAt( q ); New.Insert( p, q ); nAt = p; } else if( nWay == 1 ) { New.RemoveAt( p ); New.Insert( q, p ); nAt = q; } else { New[p] = q; New[q] = p; }
								bDone = _Try( L, New, nAt, nTurn );
							}
							if( !bDone ) continue;
							nSteps++;
							if( m.Run() && m.Forced + m.BackForced <= nF + nB ) {
								Lk.Put( m ); int nNow = Lk.Off( nVol, Of, null );
								if( nNow < nOff ) { nOff = nNow; bAny = bGot = true; break; }
							}
							for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; }
							m.Wish = KeepW.ToList(); m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; Lk.Put( m );
						}
						if( !bSame ) break;
					}
					if( nOff == 0 ) break;
				}
				Bad.Clear(); Lk.Off( nVol, Of, Bad );
			}
			if( bSay && nOff > 0 ) foreach( var g in Bad.Distinct().GroupBy( i => { RChart c; return Of.TryGetValue( i, out c ) ? c : null; } ).Take( 12 ) ) Console.WriteLine( "    chart off: {0}", string.Join( " ", g.Take( 30 ).Select( i => x.T[i].Mtl + ":" + x.T[i].Index + (x.T[i].Back ? "b" : "") ) ) );
			return nOff;
		}

		// What a list's order has to keep whatever the stripper makes of it: its own vertices first used in their order, each collision
		// packet's triangles in the packet's order and from the packet's corners...
		class Rule {
			public int N; public int[] Fix, Pk, At; public int[][] V; public int[] Last;
			public Rule( LJ a, int[][] F ) {
				_OpenList( a ); int nLo = StripOrder.LastLo; N = F.Length; Fix = new int[N]; Pk = new int[N]; At = new int[N]; var PkNo = new Dictionary<int, int>();
				for( int i = 0; i < N; i++ ) {
					int[] h; Fix[i] = -1; Pk[i] = -1;
					if( s_Info.TryGetValue( Decompile._RotKey( F[i][0], F[i][1], F[i][2] ), out h ) && h != null ) { Fix[i] = Array.IndexOf( F[i], h[2] ); int p; if( !PkNo.TryGetValue( h[0], out p ) ) PkNo[h[0]] = p = PkNo.Count; Pk[i] = p; At[i] = h[1]; }
				}
				int[] anOwn = F.SelectMany( f => f ).Where( v => v >= nLo ).Distinct().OrderBy( v => v ).ToArray(); var Nth = new Dictionary<int, int>(); for( int i = 0; i < anOwn.Length; i++ ) Nth[anOwn[i]] = i;
				V = F.Select( f => f.Select( v => { int n; return Nth.TryGetValue( v, out n ) ? n : -1; } ).ToArray() ).ToArray(); Last = new int[Math.Max( 1, PkNo.Count )];
			}
			public int Turn( int i, int nNext, int r0 ) {
				int nNew = 0; for( int k = 0; k < 3; k++ ) if( V[i][k] >= nNext ) nNew++;
				if( nNew == 0 ) return Fix[i] >= 0 ? Fix[i] : r0;
				for( int t = 0; t < 3; t++ ) {
					int r = Fix[i] >= 0 ? Fix[i] : (r0 + t) % 3, n = nNext; bool b = true;
					for( int k = 0; k < 3; k++ ) { int v = V[i][(r + k) % 3]; if( v >= nNext ) { if( v != n ) { b = false; break; } n++; } }
					if( b ) return r;
					if( Fix[i] >= 0 ) break;
				}
				return -1;
			}
			public bool Valid( int[] O, int[] R ) {
				for( int p = 0; p < Last.Length; p++ ) Last[p] = -1;
				int nNext = 0;
				for( int k = 0; k < N; k++ ) {
					int i = O[k];
					if( Pk[i] >= 0 ) { if( At[i] < Last[Pk[i]] ) return false; Last[Pk[i]] = At[i]; }
					int r = Turn( i, nNext, R[i] ); if( r < 0 ) return false; R[i] = r;
					for( int c = 0; c < 3; c++ ) if( V[i][c] >= nNext ) nNext = V[i][c] + 1;
				}
				return true;
			}
		}

		// Many orders give a list as retail has it, and the charts take one of them: from the one found, triangles moved while every list
		// of the material stays retail's, never to more charts out of place or not retail's...
		static int _Walk( Mat m, Links Lk, int nVol, Dictionary<int, RChart> Of, int nMax, bool bSay ) {
			var Ls = m.Mine.Where( a => a.Strip && a.Right ).ToList(); if( Ls.Count == 0 || m.Two ) return 0;
			var Rl = new Dictionary<LJ, Rule>(); var Bad = new List<int>(); var Rng = new Random( m.First * 31 + m.Tris );
			Lk.Put( m ); int nOff = Lk.Off( nVol, Of, Bad ), nF = m.Forced, nF0 = nF, nOff0 = nOff; long nAsked = 0; int nRight = 0, nTried = 0;
			var Hot = new List<int>(); Action Heat = () => {
				Hot.Clear(); foreach( int n in m.Hot ) Hot.Add( n + m.First );
				if( m.Forced == 0 ) foreach( int i in Bad.Distinct() ) { Hot.Add( i ); Hot.AddRange( Lk.To[i] ); }
				Hot = Hot.Where( i => i >= m.First && i < m.First + m.Tris ).Distinct().ToList();
			};
			Heat();
			while( nAsked < nMax && nTried < nMax * 40 && (nF > 0 || nOff > 0) && Hot.Count > 0 ) {
				nTried++;
				LJ a = Ls[Rng.Next( Ls.Count )]; int N = a.K.Count; Rule Ru; if( !Rl.TryGetValue( a, out Ru ) ) Rl[a] = Ru = new Rule( a, a.L.In.ToArray() );
				var New = Enumerable.Range( 0, N ).ToList(); int p = Rng.Next( N ), q = Rng.Next( N );
				if( Rng.Next( 4 ) > 0 ) { int t = Hot[Rng.Next( Hot.Count )]; int z = a.K.FindIndex( k => a.T[k] == t ); if( z < 0 ) continue; if( Rng.Next( 2 ) == 0 ) p = z; else q = z; }
				if( Rng.Next( 3 ) == 0 ) q = Math.Max( 0, Math.Min( N - 1, p + Rng.Next( 9 ) - 4 ) );
				int nKind = Rng.Next( 8 ), nTurnAt = -1, nTurn = 0;
				if( nKind < 5 ) { if( p == q ) continue; New.RemoveAt( p ); New.Insert( q, p ); if( Rng.Next( 3 ) == 0 ) { nTurnAt = q; nTurn = 1 + Rng.Next( 2 ); } }
				else if( nKind == 5 ) { if( p == q ) continue; New[p] = q; New[q] = p; }
				else if( nKind == 6 ) { int nLen = 2 + Rng.Next( 5 ); if( p + nLen > N ) continue; var B = New.GetRange( p, nLen ); New.RemoveRange( p, nLen ); New.InsertRange( Math.Min( q, New.Count ), B ); }
				else { nTurnAt = p; nTurn = 1 + Rng.Next( 2 ); }
				// (the first uses and the packets, before the stripper is asked)
				int[] O = New.Select( z => a.K[z] ).ToArray(), R = new int[N]; for( int z = 0; z < N; z++ ) R[a.K[z]] = Array.IndexOf( a.L.In[a.K[z]], a.P[z][0] );
				if( nTurnAt >= 0 ) { int k = O[nTurnAt]; if( Ru.Fix[k] >= 0 ) { if( nKind == 7 ) continue; } else R[k] = (R[k] + nTurn) % 3; }
				if( !Ru.Valid( O, R ) ) continue;
				var P = O.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList();
				nAsked++;
				if( _Wrong( a, P, true ) != 0 ) continue;
				nRight++;
				var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepM = m.M; int nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End; var KeepH = m.Hot;
				a.P = P; a.K = O.ToList();
				if( m.Run() && m.Forced <= nF ) {
					Lk.Put( m ); var Bad2 = new List<int>(); int nNow = Lk.Off( nVol, Of, Bad2 );
					if( m.Forced < nF || nNow <= nOff ) { if( m.Forced < nF || nNow < nOff ) { nF = m.Forced; nOff = nNow; } Bad = Bad2; Heat(); continue; }
				}
				for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; }
				m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; m.Hot = KeepH; Lk.Put( m );
			}
			if( bSay ) Console.WriteLine( "    walk {0}.{1} {2}: charts out of place {3} -> {4}, triangles not in retail's {5} -> {6}: {7} orders asked, {8} right", nVol, m.Mtl, m.x.F.Segments[m.Seg].Materials[m.Mtl].Layers[0].Texnames[0], nF0, nF, nOff0, nOff, nAsked, nRight );
			return nOff;
		}

		// The two-sided materials about what is out of place: one of them may be the other way round in retail's source (its fronts the source's
		// backs).  Each is turned over for a try, its volume alone, and stays so where fewer charts are off...
		// The lists say each its own order; how they lie among each other only the charts tell.  Other mixtures of a material's lists, drawn about
		// what is not retail's, kept where no more is off...
		static int _Mix( Mat m, Links Lk, int nVol, Dictionary<int, RChart> Of, int nMax, bool bSay ) {
			var Bad = new List<int>(); int nOff = Lk.Off( nVol, Of, Bad ), nOff0 = nOff, nTried = 0; var Rng = new Random( m.First * 17 + m.Tris );
			if( m.Mine.Count < 2 && !m.Two ) return nOff;
			Func<List<int>> Heat = () => Bad.Distinct().SelectMany( i => Lk.To[i].Concat( new[] { i } ) ).Distinct().Where( i => i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) ).Select( i => (i - m.First) % m.Tris ).Distinct().ToList();
			var Hot = Heat(); int[] Prio = Enumerable.Range( 0, m.Tris ).Select( n => n * 1000 ).ToArray();
			for( ; nTried < nMax && nOff > 0 && Hot.Count > 0; nTried++ ) {
				int[] P2 = (int[])Prio.Clone(); int nCh = 1 + Rng.Next( 4 );
				for( int k = 0; k < nCh; k++ ) { int n = Rng.Next( 5 ) > 0 ? Hot[Rng.Next( Hot.Count )] : Rng.Next( m.Tris ); P2[n] = Rng.Next( 4 ) == 0 ? -1 - Rng.Next( 1000 ) : Rng.Next( m.Tris * 1000 ); }
				var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End; var KeepH = m.Hot; int[] KeepP = m.Prio;
				m.Prio = P2;
				if( m.Run() && m.Forced + m.BackForced <= nF + nB ) {
					Lk.Put( m ); var B2 = new List<int>(); int nNow = Lk.Off( nVol, Of, B2 );
					if( nNow <= nOff ) { Prio = P2; if( nNow < nOff ) { nOff = nNow; } Bad = B2; Hot = Heat(); continue; }
				}
				m.Prio = KeepP; for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; m.Hot = KeepH; Lk.Put( m );
			}
			if( bSay ) Console.WriteLine( "    mixtures {0}.{1} {2}: triangles not in retail's {3} -> {4} ({5} tried)", nVol, m.Mtl, m.x.F.Segments[m.Seg].Materials[m.Mtl].Layers[0].Texnames[0], nOff0, nOff, nTried );
			return nOff;
		}

		static HashSet<int> s_NoNeeds = new HashSet<int>();
		// T index -> its parent's number (the pieces of one triangle of the world's, in whatever volumes)...
		static Dictionary<int, int> _ParentOf( string sFile, List<LJ> All ) {
			var Of = new Dictionary<int, int>(); int nPar = 0;
			var By = new Dictionary<string, List<LJ>>(); foreach( LJ a in All ) { string k = a.L.M.Vol + "." + a.L.M.Compiled; List<LJ> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new List<LJ>(); h.Add( a ); }
			foreach( var h in By.Values ) h.Sort( ( p, q ) => int.Parse( p.Key.Substring( p.Key.LastIndexOf( '.' ) + 1 ) ).CompareTo( int.Parse( q.Key.Substring( q.Key.LastIndexOf( '.' ) + 1 ) ) ) );
			var InOf = new Dictionary<LJ, int[]>();
			foreach( LJ a in All ) { var Q = new Dictionary<string, Queue<int>>(); for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> z; if( !Q.TryGetValue( q, out z ) ) Q[q] = z = new Queue<int>(); z.Enqueue( k ); } InOf[a] = a.L.Want.Select( t => Q[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue() ).ToArray(); }
			foreach( string l in File.ReadAllLines( sFile ) ) {
				foreach( string s in l.Split( '\t' )[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) {
					string[] p = s.Split( '.' ); int n = int.Parse( p[2] ); List<LJ> h; if( !By.TryGetValue( p[0] + "." + p[1], out h ) ) continue;
					foreach( LJ a in h ) { if( n < a.L.Want.Count ) { int i = a.T[InOf[a][n]]; if( i >= 0 ) Of[i] = nPar; break; } n -= a.L.Want.Count; }
				}
				nPar++;
			}
			return Of;
		}

		// The volumes' orders are parts of one: a triangle cut between two volumes stands in both, so what comes first in one comes first in the other.
		// Triangles that do not are moved, in either volume, while every list stays retail's and no chart is lost...
		static void _Tie( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, long nMax, string sWorld, bool bSay ) {
			var Par = _ParentOf( sFile, Ls ); var Rng = new Random( 11 ); var Rl = new Dictionary<LJ, Rule>();
			var Own = All.ToDictionary( m => m, m => { var d = new Dictionary<int, List<int>>(); for( int n = 0; n < m.Tris; n++ ) { int p; if( Par.TryGetValue( m.First + n, out p ) ) { List<int> l; if( !d.TryGetValue( p, out l ) ) d[p] = l = new List<int>(); l.Add( n ); } } return d; } );
			var Pairs = new List<Tuple<Mat, Mat, List<int>>>();
			foreach( var g in All.GroupBy( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) ) ) { var L = g.ToList(); for( int i = 0; i < L.Count; i++ ) for( int j = 0; j < i; j++ ) { var S = Own[L[i]].Keys.Where( p => Own[L[j]].ContainsKey( p ) ).ToList(); if( S.Count > 1 ) Pairs.Add( Tuple.Create( L[i], L[j], S ) ); } }
			var At = new Dictionary<Mat, Dictionary<int, int>>();
			Action<Mat> Look = m => { int[] an = new int[m.Tris]; for( int k = 0; k < m.Tris; k++ ) an[m.M[k]] = k; At[m] = Own[m].ToDictionary( kv => kv.Key, kv => kv.Value.Min( n => an[n] ) ); };
			foreach( Mat m in All ) Look( m );
			Func<Tuple<Mat, Mat, List<int>>, List<int[]>, int> Inv = ( t, Out ) => { var a = At[t.Item1]; var b = At[t.Item2]; var S = t.Item3.OrderBy( p => a[p] ).ToList(); int n = 0; for( int i = 1; i < S.Count; i++ ) for( int j = 0; j < i; j++ ) if( b[S[j]] > b[S[i]] ) { n++; if( Out != null ) Out.Add( new[] { S[j], S[i] } ); } return n; };
			var Cost = Pairs.ToDictionary( t => t, t => Inv( t, null ) ); var ByMat = new Dictionary<Mat, List<Tuple<Mat, Mat, List<int>>>>();
			foreach( var t in Pairs ) foreach( Mat m in new[] { t.Item1, t.Item2 } ) { List<Tuple<Mat, Mat, List<int>>> l; if( !ByMat.TryGetValue( m, out l ) ) ByMat[m] = l = new List<Tuple<Mat, Mat, List<int>>>(); l.Add( t ); }
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			int nE = Cost.Values.Sum(), nE0 = nE, nPairs0 = Cost.Values.Count( c => c > 0 ), nCirc = -1, nCirc0 = -1, nPairs1 = 0, nE1 = 0, nKept = 0; long nAsked = 0, nTook = 0;
			// (two by two the volumes can agree and three of them not: then each is held against one order made from all of them, made anew each round)
			for( int nRound = 0; nRound < 40; nRound++ ) {
				// (odd rounds: the lists alone make the order, and where they all agree each material's lists are laid together by it as far as the charts
				// let them; even ones: the volumes' orders as they are then)
				bool bLists = nRound % 2 == 1; var RankOf = new Dictionary<Mat, Dictionary<long, int>>();
				if( nRound > 0 ) {
					nCirc = 0; Pairs.Clear(); Cost.Clear(); ByMat.Clear();
					foreach( var g in All.GroupBy( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) ) ) {
						var To = new Dictionary<long, HashSet<long>>(); var In = new Dictionary<long, int>(); var Fst = new Dictionary<long, int>();
						foreach( Mat m in g ) foreach( List<int> Seq in bLists ? m.Fronts() : new List<List<int>> { m.M } ) { long nLast = 0; bool b0 = true; foreach( int i in Seq ) { int p; long nd = Par.TryGetValue( m.First + i, out p ) ? -1L - p : m.First + i; if( !In.ContainsKey( nd ) ) { In[nd] = 0; To[nd] = new HashSet<long>(); Fst[nd] = Fst.Count; } if( !b0 && nd != nLast && To[nLast].Add( nd ) ) In[nd]++; nLast = nd; b0 = false; } }
						var Free = new SortedDictionary<int, long>(); foreach( var kv in In ) if( kv.Value == 0 ) Free[Fst[kv.Key]] = kv.Key; var Rank = new Dictionary<int, int>(); var Rank2 = new Dictionary<long, int>(); var Done = new HashSet<long>(); int nHere = 0;
						while( Done.Count < In.Count ) {
							long nd; if( Free.Count > 0 ) { var f = Free.First(); nd = f.Value; Free.Remove( f.Key ); }
							else { nHere++; var W = In.Where( q => !Done.Contains( q.Key ) ).ToList(); int nMin = W.Min( q => q.Value ); W = W.Where( q => q.Value == nMin ).ToList(); nd = W[Rng.Next( W.Count )].Key; }
							if( !Done.Add( nd ) ) continue; Rank2[nd] = Done.Count; if( nd < 0 ) Rank[(int)(-1L - nd)] = Done.Count; foreach( long t in To[nd] ) if( --In[t] == 0 && !Done.Contains( t ) ) Free[Fst[t]] = t;
						}
						nCirc += nHere;
						if( bLists ) foreach( Mat m in g ) RankOf[m] = Rank2;
						if( nHere == 0 ) continue;
						Mat One = new Mat(); At[One] = Rank; foreach( Mat m in g ) if( Own[m].Count > 1 ) Pairs.Add( Tuple.Create( m, One, Own[m].Keys.ToList() ) );
					}
					if( bSay ) Console.WriteLine( "    round {0}: {1} circles by {2}", nRound, nCirc, bLists ? "the lists alone" : "the volumes' orders" );
					if( nRound == 2 ) nCirc0 = nCirc;
					if( nCirc == 0 && !bLists ) break;
					if( nCirc == 0 ) {
						foreach( Mat m in All ) {
							Dictionary<long, int> R; if( !RankOf.TryGetValue( m, out R ) || Own[m].Count == 0 ) continue;
							var KeepM = m.M; int nF = m.Forced, nB = m.BackForced; Page KeepE = m.End; var KeepH = m.Hot; int[] KeepP = m.Prio; var KeepW = m.Wish.ToList(); var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList();
							m.Prio = Enumerable.Range( 0, m.Tris ).Select( i => { int p; return R[Par.TryGetValue( m.First + i, out p ) ? -1L - p : m.First + i]; } ).ToArray(); m.Wish.Clear();
							bool b = m.Run() && m.Forced + m.BackForced <= nF + nB; if( b ) { Lk.Put( m ); b = Lk.Off( m.Vol, m.Of, null ) <= OffOf[m.Vol]; }
							if( !b ) { m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.End = KeepE; m.Hot = KeepH; m.Prio = KeepP; m.Wish = KeepW; for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } Lk.Put( m ); nKept++; } else OffOf[m.Vol] = Lk.Off( m.Vol, m.Of, null );
							Look( m );
						}
						if( bSay ) Console.WriteLine( "      laid together by it; {0} materials left as they were", nKept );
						nKept = 0; continue;
					}
					foreach( var t in Pairs ) { Cost[t] = Inv( t, null ); ByMat[t.Item1] = new List<Tuple<Mat, Mat, List<int>>> { t }; }
					nE = Cost.Values.Sum();
				}
			for( long n = 0; n < (nRound == 0 ? nMax : nMax / 20) && nE > 0; n++ ) {
				var Off = Pairs.Where( t => Cost[t] > 0 ).ToList(); var tp = Off[Rng.Next( Off.Count )]; var Bad = new List<int[]>(); Inv( tp, Bad ); int[] pq = Bad[Rng.Next( Bad.Count )];
				// (pq[0] is before pq[1] in Item1, after it in Item2)
				bool b1 = tp.Item2.x == null || Rng.Next( 2 ) == 0; Mat m = b1 ? tp.Item1 : tp.Item2; int nEarly = b1 ? pq[0] : pq[1], nLate = b1 ? pq[1] : pq[0];		// (in m nEarly stands before nLate and should not)
				var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepW = m.Wish.ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End; var KeepH = m.Hot; int[] KeepP = m.Prio;
				int iE = m.First + Own[m][nEarly][0], iL = m.First + Own[m][nLate][0]; LJ a = m.Two ? null : m.Mine.FirstOrDefault( l => l.T.Contains( iE ) && l.T.Contains( iL ) ); bool bDone = false;
				if( a == null ) {
					if( Rng.Next( 3 ) > 0 ) { foreach( int q in Own[m][nEarly] ) foreach( int p in Own[m][nLate] ) m.Wish.Add( Tuple.Create( p, q ) ); }
					else { int[] P2 = m.Prio == null ? Enumerable.Range( 0, m.Tris ).Select( z => z * 1000 ).ToArray() : (int[])m.Prio.Clone(); int zE = Own[m][nEarly].Min( z => P2[z] ), zL = Own[m][nLate].Min( z => P2[z] ); foreach( int z in Own[m][nLate] ) P2[z] = zE - 1; if( Rng.Next( 2 ) == 0 ) foreach( int z in Own[m][nEarly] ) P2[z] = zL + 1; m.Prio = P2; }
					bDone = true;
				} else if( a.Strip ) {
					int N = a.K.Count; Rule Ru; if( !Rl.TryGetValue( a, out Ru ) ) { s_Open = null; Rl[a] = Ru = new Rule( a, a.L.In.ToArray() ); }
					var gE = a.K.Where( k => { int p; return Par.TryGetValue( a.T[k], out p ) && p == nEarly; } ).ToList(); var gL = a.K.Where( k => { int p; return Par.TryGetValue( a.T[k], out p ) && p == nLate; } ).ToList(); var O = a.K.ToList();
					int nKind = Rng.Next( 8 );
					if( nKind < 3 ) { O.RemoveAll( k => gE.Contains( k ) ); O.InsertRange( O.IndexOf( gL[gL.Count - 1] ) + 1 + (nKind == 2 ? Rng.Next( Math.Max( 1, O.Count - O.IndexOf( gL[gL.Count - 1] ) ) ) : 0), gE ); }
					else if( nKind < 6 ) { O.RemoveAll( k => gL.Contains( k ) ); int nTo = O.IndexOf( gE[0] ); O.InsertRange( nKind == 5 ? Rng.Next( nTo + 1 ) : nTo, gL ); }
					else {
						// (or what stands between them, or anything, moved a little, to come to it another way)
						int lo = Math.Min( O.IndexOf( gE[0] ), O.IndexOf( gL[0] ) ), hi = Math.Max( O.IndexOf( gE[0] ), O.IndexOf( gL[0] ) ); int p = nKind == 6 ? lo + Rng.Next( hi - lo + 1 ) : Rng.Next( N ); int k0 = O[p], pk; var gK = Par.TryGetValue( a.T[k0], out pk ) ? O.Where( k => { int z; return Par.TryGetValue( a.T[k], out z ) && z == pk; } ).ToList() : new List<int> { k0 };
						O.RemoveAll( k => gK.Contains( k ) ); O.InsertRange( Math.Max( 0, Math.Min( O.Count, p + Rng.Next( 15 ) - 7 ) ), gK );
					}
					int[] R = new int[N]; for( int z = 0; z < N; z++ ) R[a.K[z]] = Math.Max( 0, Array.IndexOf( a.L.In[a.K[z]], a.P[z][0] ) );
					if( a.Right && !Ru.Valid( O.ToArray(), R ) ) continue;
					var Pn = O.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList();
					if( a.Apart( O, Pn ) > a.Apart( a.K, a.P ) ) continue;
					nAsked++; if( a.Right && _Wrong( a, Pn, true ) != 0 ) continue;
					a.P = Pn; a.K = O; bDone = true;
				}
				if( !bDone ) continue;
				bool bTake = false;
				if( m.Run() && m.Forced + m.BackForced <= nF + nB ) {
					var AtWas = At[m]; Look( m ); int nNew = nE; var C2 = new Dictionary<Tuple<Mat, Mat, List<int>>, int>(); foreach( var t in ByMat[m] ) { int c = Inv( t, null ); C2[t] = c; nNew += c - Cost[t]; }
					if( nNew <= nE ) {
						Lk.Put( m ); int nOff = Lk.Off( m.Vol, m.Of, null );
						if( nOff <= OffOf[m.Vol] ) { OffOf[m.Vol] = nOff; bTake = true; nTook++; nE = nNew; foreach( var kv in C2 ) Cost[kv.Key] = kv.Value; }
					}
					if( !bTake ) At[m] = AtWas;
				}
				if( !bTake ) { for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } m.Wish = KeepW; m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; m.Hot = KeepH; m.Prio = KeepP; Lk.Put( m ); }
			}
				if( nRound == 0 ) { nPairs1 = Cost.Values.Count( c => c > 0 ); nE1 = nE; }
			}
			Console.WriteLine( "{0}: triangles cut between volumes, pairs in another order there: {1} -> {2} ({3} -> {4} pairs of materials; {5} orders asked, {6} changes taken); circles in the one order {7} -> {8}", sWorld, nE0, nE1, nPairs0, nPairs1, nAsked, nTook, nCirc0, nCirc );
			if( bSay ) foreach( var t in Pairs.Where( t => t.Item2.x != null && Cost[t] > 0 ).OrderByDescending( t => Cost[t] ).Take( 20 ) ) Console.WriteLine( "    {0}.{1} and {2}.{3} {4}: {5} of {6} shared", t.Item1.Vol, t.Item1.Mtl, t.Item2.Vol, t.Item2.Mtl, x.F.Segments[t.Item1.Seg].Materials[t.Item1.Mtl].Layers[0].Texnames[0], Cost[t], t.Item3.Count );
		}

		// Which volumes a triangle's bounding sphere touches, as the clipper's walk over the cell tree finds them (KongTriClipper.cpp ClipTri; W5's WorldKeys)...
		class Touch {
			class Nd { public Vec3 Min, Max; public int A, B, Cell; }
			List<Nd> T = new List<Nd>(); int m_nRoot; XbWorld m_W;
			public Touch( XbWorld w, byte[] a ) { m_W = w; int v = (int)Bin.U32( a, 20 ), nNodes = Bin.U16( a, v + 10 ), p = v + (int)Bin.U32( a, v + 12 ); m_nRoot = Bin.U16( a, v + 8 ); for( int i = 0; i < nNodes; i++, p += 32 ) T.Add( new Nd { Min = Vec3.Read( a, p ), Max = Vec3.Read( a, p + 12 ), A = Bin.U16( a, p + 26 ), B = Bin.U16( a, p + 28 ), Cell = Bin.U16( a, p + 30 ) } ); }
			static double _M2( Vec3 a, Vec3 b ) { double x = (double)a.X - b.X, y = (double)a.Y - b.Y, z = (double)a.Z - b.Z; return x * x + y * y + z * z; }
			public HashSet<int> Of( Vec3 a, Vec3 b, Vec3 c ) {
				double d12 = _M2( a, b ), d13 = _M2( a, c ), d23 = _M2( b, c ), d = d12; Vec3 p = a, q = b, o = c;
				if( d13 > d ) { d = d13; p = a; q = c; o = b; } if( d23 > d ) { d = d23; p = b; q = c; o = a; }
				Vec3 C = new Vec3( (float)(q.X + (p.X - q.X) * 0.5), (float)(q.Y + (p.Y - q.Y) * 0.5), (float)(q.Z + (p.Z - q.Z) * 0.5) ); double r = Math.Sqrt( d ) * 0.5, r2 = _M2( C, o ); if( r2 > r * r ) r = Math.Sqrt( r2 );
				var Hit = new HashSet<int>(); _Walk( m_nRoot, C, (float)(r * 1.001), Hit ); return Hit;
			}
			bool _Walk( int n, Vec3 C, float R, HashSet<int> Hit ) {
				Nd o = T[n]; if( C.X + R < o.Min.X || C.X - R > o.Max.X || C.Y + R < o.Min.Y || C.Y - R > o.Max.Y || C.Z + R < o.Min.Z || C.Z - R > o.Max.Z ) return false; bool bIn = false;
				if( o.A != 0xffff ) { bIn = _Walk( o.A, C, R, Hit ); if( o.B != 0xffff ) bIn |= _Walk( o.B, C, R, Hit ); if( bIn ) return true; }
				if( o.Cell == 0xffff ) return bIn; XbVisCell c = m_W.Cells[o.Cell]; if( Hit.Contains( c.Volume ) ) return bIn; double fMin = double.MaxValue;
				foreach( XbPlane p in c.Planes ) { double f = ((double)C.X - p.Point.X) * p.Normal.X + ((double)C.Y - p.Point.Y) * p.Normal.Y + ((double)C.Z - p.Point.Z) * p.Normal.Z; if( f + R < 0 ) return bIn; if( f - R < fMin ) fMin = f - R; }
				Hit.Add( c.Volume ); return bIn || fMin >= 0;
			}
		}
		// The volumes' keys tell how far from the end the last triangle that touches each volume stands.  The last kinds and their triangles are put so, from
		// the end on: a kind only where the volumes that hold it and another let it, a triangle only where the volumes' orders do...
		class Tails {
			public World x; public Dictionary<string, ApeMaterial> MatOf; public Dictionary<string, List<long>> Orders; public Dictionary<string, Dictionary<long, HashSet<long>>> Tos; public Func<long, Vec3[]> At; public Dictionary<int, long> Far = new Dictionary<int, long>(); public long Max; public Touch Tch; public long Steps;
			Dictionary<string, Dictionary<long, HashSet<int>>> m_Hit = new Dictionary<string, Dictionary<long, HashSet<int>>>();
			// (the kind's order with its last ones as the keys ask, where it ends p0 before the end; null: none found)
			// (an undrawn kind: no list or chart holds it, only its vertices' numbers and its collision packets in each volume; every triangle no later than the
			// keys of the volumes it touches allow, and at each key's own place one that touches all the volumes that have it)
			public bool Say; public Dictionary<string, List<KindOrder.UnList>> Un = new Dictionary<string, List<KindOrder.UnList>>(); public Func<KindOrder.UnList, int, long> NodeOf;
			public List<long> Undrawn( string k, long p0, out int nDeep ) { if( !m_Hit.ContainsKey( k ) ) m_Hit[k] = Orders[k].ToDictionary( n => n, n => { Vec3[] q = At( n ); return Tch.Of( q[0], q[1], q[2] ); } ); return _Undrawn( k, p0, out nDeep ); }
			int m_nInUn;
			List<long> _Undrawn( string k, long p0, out int nDeep ) {
				nDeep = 0; List<KindOrder.UnList> Us = Un[k]; List<long> O = Orders[k]; int N = O.Count; Dictionary<long, HashSet<int>> Hit = m_Hit[k]; var Rng = new Random( 9 );
				var Pcs = O.ToDictionary( n => n, n => new List<Tuple<int, int>>() ); for( int u = 0; u < Us.Count; u++ ) for( int z = 0; z < Us[u].N.Count; z++ ) { List<Tuple<int, int>> l; if( !Pcs.TryGetValue( NodeOf( Us[u], Us[u].N[z] ), out l ) ) return null; l.Add( Tuple.Create( u, z ) ); }
				var Pred = new Dictionary<Tuple<int, int>, List<int>>(); for( int u = 0; u < Us.Count; u++ ) for( int z = 0; z < Us[u].N.Count; z++ ) Pred[Tuple.Create( u, z )] = Enumerable.Range( 0, Us[u].N.Count ).Where( y => Us[u].Packet[y] == Us[u].Packet[z] && Us[u].Order[y] < Us[u].Order[z] ).ToList();
				// (the latest place of each, counted from the front)
				Func<long, long> Due = n => { long m = 0; foreach( int v in Hit[n] ) { long f; if( Far.TryGetValue( v, out f ) ) m = Math.Max( m, f ); } return N - 1 - Math.Max( 0, m - p0 ); }; var DueOf = O.ToDictionary( n => n, Due );
				var Must = new Dictionary<int, List<int>>(); foreach( var kv in Far ) if( kv.Value >= p0 && kv.Value < p0 + N ) { int nAt = (int)(N - 1 - (kv.Value - p0)); List<int> l; if( !Must.TryGetValue( nAt, out l ) ) Must[nAt] = l = new List<int>(); l.Add( kv.Key ); }
				var PosR = new Dictionary<long, int>(); for( int i = 0; i < N; i++ ) PosR[O[i]] = i;
				if( Say ) { Console.WriteLine( "      undrawn {0}, {1} triangles in {2} volumes; by their latest places (place: how many up to it): {3}; places a key names: {4}", MatOf[k].Layers[0].Texnames[0], N, Us.Count, string.Join( " ", DueOf.Values.Distinct().OrderBy( q => q ).Select( q => q + ":" + DueOf.Values.Count( z => z <= q ) ) ), string.Join( " ", Must.OrderBy( q => q.Key ).Select( q => q.Key + "(" + string.Join( ",", q.Value ) + ")" ) ) ); Say = false; }
				for( int nTry = 0; nTry < 3000; nTry++ ) {
					int[] anNext = new int[Us.Count]; var In = Us.Select( u => new HashSet<int>() ).ToArray(); var Done = Us.Select( u => new bool[u.N.Count] ).ToArray(); double fBy = N * Math.Pow( 2, -Rng.Next( 7 ) ), fDue = Rng.Next( 3 ) * 0.5; var Left = nTry % 2 == 0 ? O.OrderBy( n => DueOf[n] ).ThenBy( n => nTry == 0 ? PosR[n] : Rng.Next() ).ToList() : O.Select( n => new { n, f = PosR[n] * (1 - fDue / 2) + DueOf[n] * fDue + (Rng.NextDouble() - 0.5) * fBy } ).OrderBy( q => q.f ).Select( q => q.n ).ToList(); var Out = new List<long>();
					// (does it come next in every volume it is in; bPut: and is put)
					Func<long, bool, bool> Can = ( n, bPut ) => {
						foreach( var g in Pcs[n].GroupBy( q => q.Item1 ) ) {
							int u = g.Key, nN = anNext[u]; KindOrder.UnList U = Us[u]; var New = new HashSet<int>(); var Mine = new HashSet<int>();
							foreach( var q in g ) { foreach( int y in Pred[q] ) if( !Done[u][y] && !Mine.Contains( y ) ) return false; int[] v = U.V[q.Item2]; for( int c = 0; c < 3; c++ ) { int i = v[c]; if( U.Known.Contains( i ) || In[u].Contains( i ) || New.Contains( i ) ) continue; if( nN >= U.Own.Length || U.Own[nN] != i ) return false; nN++; New.Add( i ); } Mine.Add( q.Item2 ); }
							if( bPut ) { anNext[u] = nN; In[u].UnionWith( New ); foreach( int y in Mine ) Done[u][y] = true; }
						}
						return true;
					};
					while( Left.Count > 0 ) {
						int nAt = Out.Count, nPick = -1; List<int> M; bool bMust = Must.TryGetValue( nAt, out M );
						// (one that alone can stand at the next key's place is kept back for it)
						int nKey = Must.Keys.Where( q => q >= nAt ).DefaultIfEmpty( -1 ).Min(); long nKept = 0; bool bKept = false; if( !bMust && nKey >= 0 ) { var F = Left.Where( n => Must[nKey].All( v => Hit[n].Contains( v ) ) && DueOf[n] == nKey ).ToList(); if( F.Count == 1 ) { nKept = F[0]; bKept = true; } }
						for( int z = 0; z < Left.Count; z++ ) { long n = Left[z]; if( DueOf[n] < nAt || (bKept && n == nKept) || (bMust && !M.All( v => Hit[n].Contains( v ) )) ) { if( DueOf[n] < nAt ) { nPick = -2; break; } continue; } if( Can( n, false ) ) { nPick = z; break; } }
						if( nPick < 0 ) break;
						Can( Left[nPick], true ); Out.Add( Left[nPick] ); Left.RemoveAt( nPick );
					}
					nDeep = Math.Max( nDeep, Out.Count ); Steps += 200; if( Left.Count == 0 ) return Out;
				}
				// (from an order the volumes take, moved about till the keys take it too)
				{
					var DueN = new Dictionary<long, long>( DueOf ); long nFar = Max - p0 + 1; int[] anNext = new int[Us.Count]; var In = Us.Select( u => new HashSet<int>() ).ToArray(); var Done = Us.Select( u => new bool[u.N.Count] ).ToArray();
					Func<List<long>, bool> Valid = Q => {
						for( int u = 0; u < Us.Count; u++ ) { anNext[u] = 0; In[u].Clear(); Array.Clear( Done[u], 0, Done[u].Length ); }
						foreach( long n in Q ) foreach( var q in Pcs[n] ) { int u = q.Item1; KindOrder.UnList U = Us[u]; foreach( int y in Pred[q] ) if( !Done[u][y] ) return false; foreach( int i in U.V[q.Item2] ) { if( U.Known.Contains( i ) || In[u].Contains( i ) ) continue; if( anNext[u] >= U.Own.Length || U.Own[anNext[u]] != i ) return false; anNext[u]++; In[u].Add( i ); } Done[u][q.Item2] = true; }
						return true;
					};
					var MustHit = Must.ToDictionary( m => m.Key, m => new HashSet<long>( O.Where( n => m.Value.All( v => Hit[n].Contains( v ) ) ) ) );
					Func<List<long>, long> Cost = Q => { long f = 0; for( int i = 0; i < Q.Count; i++ ) f += Math.Max( 0, i - DueN[Q[i]] ); foreach( var m in Must ) { int nNear = -1; for( int d = 0; d < N && nNear < 0; d++ ) if( (m.Key - d >= 0 && MustHit[m.Key].Contains( Q[m.Key - d] )) || (m.Key + d < N && MustHit[m.Key].Contains( Q[m.Key + d] )) ) nNear = d; f += nNear < 0 ? 50 : nNear == 0 ? 0 : 2 + nNear; } return f; };
					var FarWas = Far; int nD2; Far = new Dictionary<int, long>(); bool bSayWas = Say; Say = false; List<long> C = null; m_nInUn++; if( m_nInUn == 1 ) C = _Undrawn( k, 0, out nD2 ); m_nInUn--; Far = FarWas; Say = bSayWas;
					if( C != null && Valid( C ) ) {
						long nCur = Cost( C ), nBest = nCur; double fT = 3; var CBest = C;
						for( int n = 0; n < 400000 && nCur > 0; n++ ) { int a = Rng.Next( N ), b = Rng.Next( 3 ) == 0 ? Rng.Next( N ) : Math.Max( 0, Math.Min( N - 1, a + Rng.Next( 21 ) - 10 ) ), nLen = Rng.Next( 4 ) == 0 ? 1 + Rng.Next( 6 ) : 1; if( a == b || a + nLen > N ) continue; var Q = new List<long>( C ); var R = Q.GetRange( a, nLen ); Q.RemoveRange( a, nLen ); Q.InsertRange( Math.Min( b, Q.Count ), R ); long nNew = Cost( Q ); if( nNew > nCur && Rng.NextDouble() >= Math.Exp( (nCur - nNew) / fT ) ) continue; if( !Valid( Q ) ) continue; C = Q; nCur = nNew; if( nCur < nBest ) { nBest = nCur; CBest = C; } fT = Math.Max( 0.3, fT * 0.99998 ); }
						if( nCur == 0 ) return C; C = CBest; nCur = nBest; if( Environment.GetEnvironmentVariable( "W4_KEYS2" ) != null && nCur < 20 ) {
							// (what holds each of the last ones back)
							foreach( long n in new long[] { -643, -644, -659, -660, -665, -666, -667, -683, -684, -687, -690 } ) if( Pcs.ContainsKey( n ) ) foreach( var q in Pcs[n] ) Console.WriteLine( "        {0} in {1}: vertices {2} (known {3}), packet {4:x} place {5}", n, Us[q.Item1].A.Sg.Name, string.Join( ",", Us[q.Item1].V[q.Item2] ), string.Join( ",", Us[q.Item1].V[q.Item2].Where( v => Us[q.Item1].Known.Contains( v ) ) ), Us[q.Item1].Packet[q.Item2], Us[q.Item1].Order[q.Item2] );
							for( int i = N - 14; i < N; i++ ) { long n = C[i]; int nLo = i; var Q = new List<long>( C ); for( int j = i - 1; j >= 0; j-- ) { Q.RemoveAt( j + 1 ); Q.Insert( j, n ); if( !Valid( Q ) ) break; nLo = j; } Console.WriteLine( "        place {0}: {1} (due {2}, {3} pieces, touches {4}) can go up to {5}, held by {6}", i, n, DueN[n], Pcs[n].Count, string.Join( ",", Hit[n].OrderBy( v => v ) ), nLo, nLo > 0 ? C[nLo - 1] + "" : "none" ); }
						}
						if( Environment.GetEnvironmentVariable( "W4_KEYS2" ) != null ) { Console.WriteLine( "      undrawn {0}: moved about, still {1} off", MatOf[k].Layers[0].Texnames[0], nBest ); Console.WriteLine( "        from {0}: {1}", p0, string.Join( "; ", Must.Where( m => !m.Value.All( v => Hit[C[m.Key]].Contains( v ) ) ).Select( m => "at " + m.Key + " none that touches " + string.Join( ",", m.Value ) + ": those that do stand at " + string.Join( " ", Enumerable.Range( 0, N ).Where( i => m.Value.All( v => Hit[C[i]].Contains( v ) ) ).Select( i => i + "(" + C[i] + ")" ) ) ) ) ); for( int i = 0; i < N; i++ ) if( i > DueN[C[i]] ) Console.WriteLine( "        {0} at {1}, due {2}, touches {3}", C[i], i, DueN[C[i]], string.Join( ",", Hit[C[i]].OrderBy( v => v ) ) ); }
					}
				}
				if( nDeep >= 0 ) Console.WriteLine( "      undrawn {0}: {1} of {2} laid at most", MatOf[k].Layers[0].Texnames[0], nDeep, N ); return null;
			}
			public List<long> Tail( string k, long p0, out int nDeep ) {
				List<long> O = Orders[k]; int N = O.Count; bool bTwo = MatOf[k].Layers[0].TwoSided != 0; int nNeed = (int)Math.Min( N, Max - p0 + 1 ); Dictionary<long, HashSet<int>> Hit; if( !m_Hit.TryGetValue( k, out Hit ) ) m_Hit[k] = Hit = O.ToDictionary( n => n, n => { Vec3[] q = At( n ); return Tch.Of( q[0], q[1], q[2] ); } );
				if( Un.ContainsKey( k ) && !bTwo ) { int nU; List<long> Lu = _Undrawn( k, p0, out nU ); nDeep = nU; if( Lu != null ) return Lu; }
				var From = O.ToDictionary( n => n, n => new List<long>() ); var Out = O.ToDictionary( n => n, n => 0 ); foreach( var kv in Tos[k] ) foreach( long t in kv.Value ) { From[t].Add( kv.Key ); Out[kv.Key]++; }
				Func<long, int, bool> Fits = ( n, j ) => { foreach( long p in bTwo ? new[] { p0 + j, p0 + N + j } : new[] { p0 + j } ) { foreach( int v in Hit[n] ) { long f; if( Far.TryGetValue( v, out f ) && f > p ) return false; } foreach( var kv in Far ) if( kv.Value == p && !Hit[n].Contains( kv.Key ) ) return false; } return true; };
				var PosR = new Dictionary<long, int>(); for( int i = 0; i < N; i++ ) PosR[O[i]] = N - 1 - i;
				var T = new List<long>(); var Placed = new HashSet<long>(); var Stack = new Stack<IEnumerator<long>>(); long nSteps = 0; nDeep = 0; var Free = new HashSet<long>( O.Where( n => Out[n] == 0 ) );
				Func<int, IEnumerator<long>> Cands = j => Free.Where( n => Fits( n, j ) ).OrderBy( n => Hit[n].Count( v => Far.ContainsKey( v ) && Far[v] >= p0 + j ) > 0 ? 0 : 1 ).ThenBy( n => PosR[n] ).ToList().GetEnumerator();
				Stack.Push( Cands( 0 ) );
				while( Stack.Count > 0 && T.Count < nNeed && nSteps++ < 60000 ) {
					var c = Stack.Peek();
					if( c.MoveNext() ) { long n = c.Current; T.Add( n ); Placed.Add( n ); Free.Remove( n ); foreach( long f in From[n] ) if( --Out[f] == 0 ) Free.Add( f ); nDeep = Math.Max( nDeep, T.Count ); if( T.Count < nNeed ) Stack.Push( Cands( T.Count ) ); continue; }
					Stack.Pop(); if( T.Count > 0 ) { long n = T[T.Count - 1]; T.RemoveAt( T.Count - 1 ); Placed.Remove( n ); foreach( long f in From[n] ) if( Out[f]++ == 0 ) Free.Remove( f ); Free.Add( n ); }
				}
				Steps += nSteps; if( T.Count < nNeed ) return null; var L = O.Where( n => !Placed.Contains( n ) ).ToList(); T.Reverse(); L.AddRange( T ); return L;
			}
			// (After: what must stand before each kind; Soft: what an undrawn kind's place is only guessed from)
			public Dictionary<string, HashSet<string>> After = new Dictionary<string, HashSet<string>>(), Soft = new Dictionary<string, HashSet<string>>();
			public int Deep; public List<string> DeepAt = new List<string>();
			public bool Find( List<string> Left, List<string> Got, Dictionary<string, List<long>> New, long p0, int nSoft ) {
				if( p0 > Max ) return true; if( Steps > 6000000 ) return false;
				foreach( string k in Left.AsEnumerable().Reverse().ToList() ) {
					if( Left.Any( q => q != k && After[q].Contains( k ) ) ) continue; int nBreak = Left.Count( q => q != k && Soft[q].Contains( k ) ); if( nBreak > nSoft ) continue;
					int nDeep; List<long> L = Orders[k].Count == 0 ? Orders[k] : Tail( k, p0, out nDeep ); if( L == null ) continue;
					var Left2 = Left.Where( q => q != k ).ToList(); Got.Insert( 0, k ); New[k] = L; if( Got.Count > Deep ) { Deep = Got.Count; DeepAt = Got.ToList(); }
					if( Find( Left2, Got, New, p0 + L.Count * (MatOf[k].Layers[0].TwoSided != 0 ? 2 : 1), nSoft - nBreak ) ) return true;
					Got.RemoveAt( 0 ); New.Remove( k );
				}
				return false;
			}
		}
		static double _Area( float[] q ) { double a = (double)q[3] - q[0], b = (double)q[4] - q[1], c = (double)q[5] - q[2], d = (double)q[6] - q[0], e = (double)q[7] - q[1], f = (double)q[8] - q[2], x = b * f - c * e, y = c * d - a * f, z = a * e - b * d; return Math.Sqrt( x * x + y * y + z * z ) / 2; }
		static string DeepOf( Tails Tl, string k ) {
			int n; Tl.Tail( k, 0, out n ); var O = Tl.Orders[k]; var Ends = O.Where( q => Tl.Tos[k][q].Count == 0 ).ToList(); string s = n + " of them, " + Ends.Count + " that nothing follows:";
			foreach( long q in Ends.Take( 14 ) ) { Vec3[] v = Tl.At( q ); s += " " + (q < 0 ? "cut" + (-1L - q) : q.ToString()) + "(" + string.Join( ",", Tl.Tch.Of( v[0], v[1], v[2] ).OrderBy( z => z ) ) + ")"; }
			return s;
		}
		// The world's source as the art had it: one segment, each kind one material, its triangles whole and in the one order the volumes' orders are parts of...
		class Whole { public ApeMaterial M; public List<int> Node = new List<int>(); public List<ApeVert[]> V = new List<ApeVert[]>(); public List<int> Par = new List<int>(); }
		static ApeVert _Vert( ApeVert v ) { BinWriter W = new BinWriter(); v.Write( W ); return ApeVert.Read( new ApeReader( W.ToArray() ) ); }
		static ApeFile _MakeWhole( World x, string sFile, string sWorld, bool bSay, out int nCircles ) {
			var Ls = _Work( x ); var Par = _ParentOf( sFile, Ls ); nCircles = 0; var Fit = _CutCheck( x, sFile, sWorld, false ); s_Open = null;
			foreach( int i in Par.Keys.ToList() ) { int f; if( Fit.TryGetValue( Par[i], out f ) && f < 0 ) Par.Remove( i ); }
			var Key = new Dictionary<long, int>(); foreach( var kv in Par ) { LightPack.Tri t = x.T[kv.Key]; if( !t.Back ) Key[t.Seg * 1000000000L + t.Mtl * 1000000L + t.Index] = kv.Value; }
			var Corner = File.ReadAllLines( sFile ).Select( l => l.Split( '\t' )[0].Split( ' ' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray() ).ToList();
			// (the undrawn triangles' parents, <parents>u\<world>.tsv beside: their pieces by place; the corner each begins with from the pieces' order and corners here)
			string sU = Path.Combine( Path.GetDirectoryName( sFile ) + "u", Path.GetFileName( sFile ) );
			if( File.Exists( sU ) ) {
				var At = new Dictionary<string, List<long>>(); Func<Vec3[], string> Rot3 = v => { string[] q = v.Select( p => Math.Round( p.X * 200 ) + "," + Math.Round( p.Y * 200 ) + "," + Math.Round( p.Z * 200 ) ).ToArray(); int n = 0; for( int c = 1; c < 3; c++ ) if( string.CompareOrdinal( q[c], q[n] ) < 0 ) n = c; return q[n] + "|" + q[(n + 1) % 3] + "|" + q[(n + 2) % 3]; };
				Func<long, Vec3[]> P3 = i => { ApeSegment sg = x.F.Segments[(int)(i / 1000000000L)]; ApeMaterial a = sg.Materials[(int)(i / 1000000L % 1000)]; return Enumerable.Range( 0, 3 ).Select( c => sg.Verts[(int)sg.Indices[(int)a.FirstIndex + (int)(i % 1000000L) * 3 + c]].Pos ).ToArray(); };
				for( int s = 0; s < x.F.Segments.Count; s++ ) { if( x.F.Segments[s].Name == "kinds" ) continue; for( int m = 0; m < x.F.Segments[s].Materials.Count; m++ ) { ApeMaterial a = x.F.Segments[s].Materials[m]; if( ((a.Flags | a.Commands.Flags) & 1u) == 0 ) continue; for( int n = 0; n < a.NumIndices / 3; n++ ) { long i = s * 1000000000L + m * 1000000L + n; string k = Rot3( P3( i ) ); List<long> h; if( !At.TryGetValue( k, out h ) ) At[k] = h = new List<long>(); h.Add( i ); } } }
				var Clip = new PasmClip( x.M.Read( x.M.Find( sWorld + ".wld" ) ) ); int nGot = 0, nMiss = 0, nExact = 0;
				foreach( string l in File.ReadAllLines( sU ) ) {
					string[] f = l.Split( '\t' ); float[] q = f[0].Split( ' ' ).Select( z => float.Parse( z, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); var Mine = new List<long>(); bool bOk = true;
					foreach( string z in f.Skip( 1 ) ) { string[] a = z.Split( ' ' ); if( a.Length < 11 ) continue; float[] v = a.Skip( 2 ).Take( 9 ).Select( w => float.Parse( w, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); List<long> h; if( !At.TryGetValue( Rot3( new[] { new Vec3( v[0], v[1], v[2] ), new Vec3( v[3], v[4], v[5] ), new Vec3( v[6], v[7], v[8] ) } ), out h ) || h.Count == 0 ) { bOk = false; break; } Mine.Add( h[0] ); }
					if( !bOk || Mine.Count < 2 || Mine.Select( i => KindOrder.FullKey( x.F.Segments[(int)(i / 1000000000L)].Materials[(int)(i / 1000000L % 1000)] ) ).Distinct().Count() > 1 ) { nMiss++; continue; }
					foreach( long i in Mine ) At[Rot3( P3( i ) )].Remove( i );
					int nBest = -1, nBestR = 0; var ByVol = Mine.OrderBy( i => i ).GroupBy( i => i / 1000000000L ).ToDictionary( g => x.F.Segments[(int)g.Key].Name, g => g.ToList() );
					for( int r = 0; r < 3; r++ ) {
						var t = Enumerable.Range( 0, 3 ).Select( c => { int e = (r + c) % 3; return new PasmClip.Vert { P = new Vec3( q[3 * e], q[3 * e + 1], q[3 * e + 2] ), A = new float[3] }; } ).ToArray(); int nRight = 0;
						foreach( var g in Clip.Clip( t, PasmClip.FaceNormal( t ) ).GroupBy( p => p.Vol ) ) { List<long> H; if( !ByVol.TryGetValue( string.Format( "vol{0:00}", g.Key ), out H ) ) continue; int z = 0; foreach( var p in g ) { if( z >= H.Count ) break; Vec3[] v = P3( H[z++] ); if( Enumerable.Range( 0, 3 ).All( c => Math.Abs( v[c].X - p.V[c].P.X ) + Math.Abs( v[c].Y - p.V[c].P.Y ) + Math.Abs( v[c].Z - p.V[c].P.Z ) < 0.01 ) ) nRight++; } }
						if( nRight > nBest ) { nBest = nRight; nBestR = r; }
					}
					if( bSay && nBest < Mine.Count ) Console.WriteLine( "  undrawn cut triangle {0}: {1} of {2} pieces as the clipper files them, from corner {3}: {4}", -1 - Corner.Count, nBest, Mine.Count, nBestR, f[0] );
					if( nBest == Mine.Count ) nExact++; int nNo = Corner.Count; Corner.Add( Enumerable.Range( 0, 9 ).Select( c => q[(nBestR * 3 + c) % 9] ).ToArray() ); Fit[nNo] = 1; foreach( long i in Mine ) Key[i] = nNo; nGot++;
				}
				Console.WriteLine( "{0}: undrawn triangles whole again: {1} ({2} with every piece as the clipper files it), {3} whose pieces are not here", sWorld, nGot, nExact, nMiss );
			}
			// (the kinds as pasm first meets them; each segment's triangles of a kind a chain)
			var Kinds = new List<string>(); var MatOf = new Dictionary<string, ApeMaterial>(); var Ch = new Dictionary<string, List<List<long>>>();
			for( int s = 0; s < x.F.Segments.Count; s++ ) for( int m = 0; m < x.F.Segments[s].Materials.Count; m++ ) {
				ApeMaterial a = x.F.Segments[s].Materials[m]; string k = KindOrder.FullKey( a ); if( !MatOf.ContainsKey( k ) ) { MatOf[k] = a; Kinds.Add( k ); Ch[k] = new List<List<long>>(); }
				if( x.F.Segments[s].Name == "kinds" ) continue;
				var L = new List<long>(); for( int n = 0; n < a.NumIndices / 3; n++ ) L.Add( s * 1000000000L + m * 1000000L + n ); if( L.Count > 0 ) Ch[k].Add( L );
			}
			ApeSegment One = new ApeSegment { Name = "world", Skinned = x.F.Segments[0].Skinned, Unused = x.F.Segments[0].Unused }; ApeFile Out = ApeFile.Read( x.F.Write() ); Out.Segments.Clear(); Out.Segments.Add( One );
			int nWhole = 0, nPar = 0, nNoCorner = 0, nCarried = 0; var Orders = new Dictionary<string, List<long>>(); var Tos = new Dictionary<string, Dictionary<long, HashSet<long>>>(); var PiecesOf = new Dictionary<long, List<long>>();
			foreach( string k in Kinds ) {
				// (each node with what must come before it; of those free the one of the volume gone on with, else the lowest volume's)
				Func<long, long> Node = i => { int p; return Key.TryGetValue( i, out p ) ? -1L - p : i; };
				var In = new Dictionary<long, int>(); var To = new Dictionary<long, HashSet<long>>(); var First = new Dictionary<long, int>(); var Pieces = new Dictionary<long, List<long>>(); int nAt = 0;
				foreach( var L in Ch[k] ) { long nLast = long.MinValue; foreach( long i in L ) { long n = Node( i ); if( !First.ContainsKey( n ) ) { First[n] = nAt++; In[n] = 0; To[n] = new HashSet<long>(); Pieces[n] = new List<long>(); } Pieces[n].Add( i ); if( nLast != long.MinValue && nLast != n && To[nLast].Add( n ) ) In[n]++; nLast = n; } }
				var Free = new SortedDictionary<int, long>(); foreach( var kv in In ) if( kv.Value == 0 ) Free[First[kv.Key]] = kv.Key;
				var Order = new List<long>(); var Done = new HashSet<long>();
				while( Order.Count < In.Count ) {
					long n;
					if( Free.Count == 0 ) { nCircles++; n = In.Where( q => !Done.Contains( q.Key ) ).OrderBy( q => q.Value ).ThenBy( q => First[q.Key] ).First().Key; } else { var f = Free.First(); n = f.Value; Free.Remove( f.Key ); }
					if( !Done.Add( n ) ) continue;
					Order.Add( n ); foreach( long t in To[n] ) if( --In[t] == 0 && !Done.Contains( t ) ) Free[First[t]] = t;
				}
				Orders[k] = Order; Tos[k] = To; foreach( var kv in Pieces ) PiecesOf[kv.Key] = kv.Value;
			}
			{
				Func<long, Vec3[]> At = n => { if( n < 0 ) { float[] q = Corner[(int)(-1L - n)]; return new[] { new Vec3( q[0], q[1], q[2] ), new Vec3( q[3], q[4], q[5] ), new Vec3( q[6], q[7], q[8] ) }; } ApeSegment sg = x.F.Segments[(int)(n / 1000000000L)]; ApeMaterial a = sg.Materials[(int)(n / 1000000L % 1000)]; return Enumerable.Range( 0, 3 ).Select( c => sg.Verts[(int)sg.Indices[(int)a.FirstIndex + (int)(n % 1000000L) * 3 + c]].Pos ).ToArray(); };
				var V = x.W.Volumes.Where( v => v.Key != 0 ).ToList();
				if( V.Count > 0 ) {
					var Tl = new Tails { x = x, Say = bSay, MatOf = MatOf, Orders = Orders, Tos = Tos, At = At, Tch = new Touch( x.W, x.M.Read( x.M.Find( sWorld + ".wld" ) ) ) }; long nTop = V.Max( v => (long)v.Key ); foreach( var v in V ) Tl.Far[v.ID] = nTop - (long)v.Key; Tl.Max = Tl.Far.Values.Max();
					foreach( var g in KindOrder.UndrawnLists( x.F, x.W ).GroupBy( u => KindOrder.FullKey( u.A.M ) ) ) if( MatOf.ContainsKey( g.Key ) ) Tl.Un[g.Key] = g.ToList();
					// (what the lists alone say, where the volumes' whole orders leave the keys no way: how a material's two lists lie among each other is the charts' to say)
					var TosL = new Dictionary<string, Dictionary<long, HashSet<long>>>(); foreach( string k in Kinds ) TosL[k] = Orders[k].ToDictionary( n => n, n => new HashSet<long>() );
					{
						var InList = new HashSet<long>(); Action<string, List<long>> Chain = ( k, L ) => { for( int i = 1; i < L.Count; i++ ) if( L[i] != L[i - 1] ) TosL[k][L[i - 1]].Add( L[i] ); }; Func<long, long> Nd = i => { int p; return Key.TryGetValue( i, out p ) ? -1L - p : i; };
						foreach( LJ a in Ls ) foreach( var g in a.K.Select( q => a.T[q] ).Where( i => i >= 0 && !x.T[i].Back ).GroupBy( i => x.T[i].Seg * 1000L + x.T[i].Mtl ) ) { var L = g.Select( i => x.T[i].Seg * 1000000000L + x.T[i].Mtl * 1000000L + x.T[i].Index ).ToList(); foreach( long i in L ) InList.Add( i ); string k = KindOrder.FullKey( x.F.Segments[(int)(L[0] / 1000000000L)].Materials[(int)(L[0] / 1000000L % 1000)] ); Chain( k, L.Select( Nd ).ToList() ); }
						foreach( string k in Kinds ) foreach( var L in Ch[k] ) { var L2 = L.Where( i => !InList.Contains( i ) ).Select( Nd ).ToList(); Chain( k, L2 ); }
					}
					Tl.NodeOf = ( u, n ) => { long i = x.F.Segments.IndexOf( u.A.Sg ) * 1000000000L + u.A.Idx * 1000000L + n; int p; return Key.TryGetValue( i, out p ) ? -1L - p : i; };
					foreach( string k in Kinds ) { Tl.After[k] = new HashSet<string>(); Tl.Soft[k] = new HashSet<string>(); }
					// (pasm links opaque kinds before translucent ones, in each group a higher order number first; but the master keeps the number only as the kinds'
					// places in the volumes, so between two that never meet it is not known: the volumes alone say here, and all go in with the number 0 in that order)
					// (but where the number is all that keeps two kinds apart it is the art's, and stays, with what it says of their order)
					// (the compiled material keeps the number too: they stay as the decompile has them: we12)
					const bool bNums = true;
					Func<string, long> Grp = k => (KindOrder.IsTranslucent( MatOf[k] ) ? 1L << 40 : 0) - (bNums ? MatOf[k].Commands.OrderNum : 0); Func<string, bool> Und = k => ((MatOf[k].Flags | MatOf[k].Commands.Flags) & 1u) != 0;
					foreach( string k in Kinds ) foreach( string q in Kinds ) if( Grp( q ) < Grp( k ) ) (Und( q ) != Und( k ) ? Tl.Soft : Tl.After)[k].Add( q );
					var Lk = new List<ApeMaterial>(); foreach( string k in Kinds ) KindOrder.LinkIn( Lk, MatOf[k] ); var NameOf = Kinds.ToDictionary( k => MatOf[k], k => k ); var Linked = Lk.Select( m => NameOf[m] ).ToList(); bool bGood = false;
					if( bSay ) foreach( string k in Linked.Where( k => Linked.IndexOf( k ) >= Linked.Count - 25 ) ) { var Hs = Orders[k].Select( n => { Vec3[] q = At( n ); return string.Join( ",", Tl.Tch.Of( q[0], q[1], q[2] ).Where( v => Tl.Far.ContainsKey( v ) ).OrderBy( v => v ) ); } ).GroupBy( h => h ).OrderByDescending( g => g.Key.Length == 0 ? 0 : g.Key.Split( ',' ).Max( v => Tl.Far[int.Parse( v )] ) ); Console.WriteLine( "      kind {2} {3} shader {4} two {5} flags {6:x} touches: {1}", k, string.Join( " ", Hs.Select( g => "[" + g.Key + "]x" + g.Count() ) ), Linked.IndexOf( k ), MatOf[k].Layers[0].Texnames[0] + " (" + Orders[k].Count + ")", MatOf[k].Commands.ShaderNum, MatOf[k].Layers[0].TwoSided, MatOf[k].Flags | MatOf[k].Commands.Flags ); }
					if( bSay ) foreach( string k in Kinds.Where( Und ) ) Console.WriteLine( "      undrawn kind {0}: shader {1}, order {2}, place {3} of {4}, {5} triangles, {6} translucent drawn kinds", MatOf[k].Layers[0].Texnames[0], MatOf[k].Commands.ShaderNum, MatOf[k].Commands.OrderNum, Kinds.IndexOf( k ), Kinds.Count, Orders[k].Count, Kinds.Count( q => KindOrder.IsTranslucent( MatOf[q] ) && !Und( q ) ) );
					var Kong = KindOrder.KongOrder( x.F ); foreach( ApeSegment sg in x.F.Segments ) { if( sg.Name == "kinds" ) continue; var L = Kong[sg].Select( m => KindOrder.FullKey( m ) ).ToList(); for( int i = 0; i < L.Count; i++ ) for( int j = 0; j < i; j++ ) if( L[i] != L[j] ) (Und( L[i] ) != Und( L[j] ) ? Tl.Soft : Tl.After)[L[i]].Add( L[j] ); }
					if( bSay ) Console.WriteLine( "    volumes by their keys: {0}", string.Join( " ", Tl.Far.OrderBy( q => q.Value ).Select( q => q.Key + ":" + q.Value ) ) ); if( Environment.GetEnvironmentVariable( "W4_KEYS" ) != null ) return x.F;
					for( int nWay = 0; nWay < 2 && !bGood && Environment.GetEnvironmentVariable( "W3_NOKEYS" ) == null; nWay++ )
					foreach( int nSoft in new[] { 0, 2, 4, 6, 20, 200 } ) {
						if( bGood ) break; Tl.Tos = nWay == 0 ? Tos : TosL;
						var Got = new List<string>(); var New = new Dictionary<string, List<long>>(); Tl.Steps = 0; bGood = Tl.Find( Linked, Got, New, 0, nSoft ); if( !bGood ) continue;
						if( MatOf.Count < 0 && MatOf.Values.Any( m => m.Commands.OrderNum != 0 ) ) { Console.WriteLine( "{0}: {1} kinds' order numbers left out", sWorld, MatOf.Values.Count( m => m.Commands.OrderNum != 0 ) ); foreach( ApeMaterial m in MatOf.Values ) { m.Commands.OrderNum = 0; foreach( var l in m.Layers ) l.Commands.OrderNum = 0; } }
						foreach( var kv in New ) Orders[kv.Key] = kv.Value; Kinds = Linked.Where( k => !Got.Contains( k ) ).Concat( Got ).ToList();
						Console.WriteLine( "{0}: the volumes' keys: the last {1} triangles in their order, over the last {2} kinds ({3} guesses at undrawn kinds' places given up{4})", sWorld, Tl.Max + 1, Got.Count, nSoft, nWay == 0 ? "" : "; by the lists alone, the charts to be asked" );
					}
					if( !bGood && bSay ) {
						Console.WriteLine( "    volumes by their keys: {0}", string.Join( " ", Tl.Far.OrderBy( q => q.Value ).Select( q => q.Key + ":" + q.Value ) ) ); var Z = Tl.Far.Where( q => q.Value == 0 ).Select( q => q.Key ).ToList(); int nSaid = 0;
						foreach( string k in Linked.AsEnumerable().Reverse() ) { var By = Kinds.Where( q => q != k && Tl.After[q].Contains( k ) ).ToList(); if( By.Count > 0 ) continue; int nDp; var T0 = Orders[k].Count == 0 ? null : Tl.Tail( k, 0, out nDp ); Console.WriteLine( "      could be last: {0} flags {1:x}, {2} triangles: {3}", MatOf[k].Layers[0].Texnames[0], MatOf[k].Flags | MatOf[k].Commands.Flags, Orders[k].Count, T0 == null ? "its triangles in no order the keys take, " + (Orders[k].Count == 0 ? "0" : DeepOf( Tl, k )) + " deep" : "yes" ); }
						foreach( string k in Kinds ) { var H = Orders[k].Select( n => { Vec3[] q = At( n ); return Tl.Tch.Of( q[0], q[1], q[2] ); } ).ToList(); int nAllZ = H.Count( h => Z.All( v => h.Contains( v ) ) ), nOnly = H.Count( h => Z.All( v => h.Contains( v ) ) && h.All( v => !Tl.Far.ContainsKey( v ) || Tl.Far[v] == 0 ) ); if( nAllZ > 0 && nSaid++ < 30 ) Console.WriteLine( "      kind {0} {1} flags {2:x}: {3} triangles, {4} touch all of the last volumes, {5} of them no other", Kinds.IndexOf( k ), MatOf[k].Layers[0].Texnames[0], MatOf[k].Flags | MatOf[k].Commands.Flags, H.Count, nAllZ, nOnly ); }
					}
					if( !bGood ) Console.WriteLine( "{0}: the volumes' keys: no order found for the last {1} triangles; {2} kinds deep", sWorld, Tl.Max + 1, Tl.Deep );
					// (undrawn kinds the keys did not lay: by their vertices' numbers and collision packets alone)
					if( !bGood ) { var FarWas = Tl.Far; Tl.Far = new Dictionary<int, long>(); foreach( string k in Kinds.Where( q => Und( q ) && Tl.Un.ContainsKey( q ) && Orders[q].Count > 0 ).ToList() ) { int nDp; List<long> L = Tl.Undrawn( k, 0, out nDp ); Console.WriteLine( "{0}: undrawn {1}, {2} triangles: {3}", sWorld, MatOf[k].Layers[0].Texnames[0], Orders[k].Count, L == null ? "no order gives their vertices' numbers, " + nDp + " laid" : "in an order that gives their vertices' numbers" ); if( L != null ) Orders[k] = L; } Tl.Far = FarWas; }
				}
			}
			{ int nOut = 0; foreach( string k in Kinds ) { var Pos = new Dictionary<long, int>(); for( int i = 0; i < Orders[k].Count; i++ ) Pos[Orders[k][i]] = i; foreach( var L in Ch[k] ) { int nLast = -1; foreach( long i in L ) { int p; int q = Pos[Key.TryGetValue( i, out p ) ? -1L - p : i]; if( q < nLast ) nOut++; nLast = Math.Max( nLast, q ); } } } Console.WriteLine( "{0}: {1} triangles of the volumes' orders out of it in the one order", sWorld, nOut ); }
			foreach( LJ q in Ls ) { int nTC = q.L.Mesh.VBs[q.L.C.VB].TCCount; for( int k = 0; k < q.T.Count; k++ ) { int i = q.T[k]; if( i < 0 ) continue; ApeSegment sg = x.F.Segments[x.T[i].Seg]; ApeMaterial a = sg.Materials[x.T[i].Mtl]; for( int c = 0; c < 3; c++ ) { ApeVert v = sg.Verts[(int)sg.Indices[(int)a.FirstIndex + x.T[i].Index * 3 + c]]; for( int l = Math.Max( 1, nTC ); l < 4; l++ ) if( v.U[l] == 0 && v.V[l] == 0 ) v.U[l] = v.V[l] = float.NaN; } } }
			foreach( string k in Kinds ) {
				List<long> Order = Orders[k]; var Pieces = PiecesOf;
				BinWriter Wm = new BinWriter(); MatOf[k].Write( Wm ); ApeMaterial M = ApeMaterial.Read( new ApeReader( Wm.ToArray() ) ); M.FirstIndex = (uint)One.Indices.Count; M.NumIndices = 0;
				foreach( long n in Order ) {
					ApeVert[] V = new ApeVert[3]; Func<long, int, ApeVert> Vx = ( i, c ) => { ApeSegment sg = x.F.Segments[(int)(i / 1000000000L)]; ApeMaterial a = sg.Materials[(int)(i / 1000000L % 1000)]; return sg.Verts[(int)sg.Indices[(int)a.FirstIndex + (int)(i % 1000000L) * 3 + c]]; };
					if( n >= 0 ) { for( int c = 0; c < 3; c++ ) V[c] = Vx( n, c ); nWhole++; }
					else {
						float[] q0 = Corner[(int)(-1L - n)], q = new float[9]; nPar++; int nR, nBits; if( !Fit.TryGetValue( (int)(-1L - n), out nBits ) || nBits <= 0 ) nBits = 7; nR = (nBits & 1) != 0 ? 0 : (nBits & 2) != 0 ? 1 : 2;
						for( int c = 0; c < 9; c++ ) q[c] = q0[(nR * 3 + c) % 9];
						for( int c = 0; c < 3; c++ ) { double fBest = 0.01; foreach( long i in Pieces[n] ) for( int d = 0; d < 3; d++ ) { ApeVert v = Vx( i, d ); double f = Math.Abs( v.Pos.X - q[3 * c] ) + Math.Abs( v.Pos.Y - q[3 * c + 1] ) + Math.Abs( v.Pos.Z - q[3 * c + 2] ); if( f < fBest ) { fBest = f; V[c] = v; } } }
						if( V.Any( v => v == null ) && Environment.GetEnvironmentVariable( "W4_NOCARRY" ) == null ) {
							// (a corner whose piece pasm dropped as too thin: what the triangle's largest piece says of it, carried on to there in a straight line)
							double fBig = 0; ApeVert[] B = null; double[] e1 = null, e2 = null; foreach( long i in Pieces[n] ) { ApeVert[] t = { Vx( i, 0 ), Vx( i, 1 ), Vx( i, 2 ) }; double[] a = { (double)t[1].Pos.X - t[0].Pos.X, (double)t[1].Pos.Y - t[0].Pos.Y, (double)t[1].Pos.Z - t[0].Pos.Z }, b = { (double)t[2].Pos.X - t[0].Pos.X, (double)t[2].Pos.Y - t[0].Pos.Y, (double)t[2].Pos.Z - t[0].Pos.Z }; double x1 = a[1] * b[2] - a[2] * b[1], y1 = a[2] * b[0] - a[0] * b[2], z1 = a[0] * b[1] - a[1] * b[0], f = x1 * x1 + y1 * y1 + z1 * z1; if( f > fBig ) { fBig = f; B = t; e1 = a; e2 = b; } }
							for( int c = 0; c < 3 && B != null; c++ ) if( V[c] == null ) {
								double[] d = { (double)q[3 * c] - B[0].Pos.X, (double)q[3 * c + 1] - B[0].Pos.Y, (double)q[3 * c + 2] - B[0].Pos.Z }; double aa = e1.Zip( e1, ( g, h ) => g * h ).Sum(), bb = e2.Zip( e2, ( g, h ) => g * h ).Sum(), ab = e1.Zip( e2, ( g, h ) => g * h ).Sum(), da = d.Zip( e1, ( g, h ) => g * h ).Sum(), db = d.Zip( e2, ( g, h ) => g * h ).Sum(), D = aa * bb - ab * ab, s = (da * bb - db * ab) / D, r = (db * aa - da * ab) / D;
								Func<float, float, float, float> On = ( g0, g1, g2 ) => (float)(g0 + s * ((double)g1 - g0) + r * ((double)g2 - g0)); ApeVert v = _Vert( B[0] ); v.Pos = new Vec3( q[3 * c], q[3 * c + 1], q[3 * c + 2] ); v.Norm = new Vec3( On( B[0].Norm.X, B[1].Norm.X, B[2].Norm.X ), On( B[0].Norm.Y, B[1].Norm.Y, B[2].Norm.Y ), On( B[0].Norm.Z, B[1].Norm.Z, B[2].Norm.Z ) );
								for( int l = 0; l < 4; l++ ) { v.U[l] = On( B[0].U[l], B[1].U[l], B[2].U[l] ); v.V[l] = On( B[0].V[l], B[1].V[l], B[2].V[l] ); } v.R = Math.Max( 0, Math.Min( 1, On( B[0].R, B[1].R, B[2].R ) ) ); v.G = Math.Max( 0, Math.Min( 1, On( B[0].G, B[1].G, B[2].G ) ) ); v.B = Math.Max( 0, Math.Min( 1, On( B[0].B, B[1].B, B[2].B ) ) ); v.A = V.Any( z => z != null ) ? V.First( z => z != null ).A : B[0].A; V[c] = v; nCarried++; if( bSay ) Console.WriteLine( "    carried: {0} corner {1} ({2:0.###},{3:0.###},{4:0.###}) of a triangle of area {5:0.###}, its pieces {6:0.###}", MatOf[k].Layers[0].Texnames[0], c, v.Pos.X, v.Pos.Y, v.Pos.Z, _Area( q ), Pieces[n].Sum( i => _Area( Enumerable.Range( 0, 9 ).Select( z => z % 3 == 0 ? Vx( i, z / 3 ).Pos.X : z % 3 == 1 ? Vx( i, z / 3 ).Pos.Y : Vx( i, z / 3 ).Pos.Z ).ToArray() ) ) );		// (alpha not carried on: pasm adds the ends' at a cut, so a piece's tells nothing of a line)
							}
						}
						if( V.Any( v => v == null ) ) { nNoCorner++; foreach( long i in Pieces[n] ) for( int c = 0; c < 3; c++ ) { One.Indices.Add( (uint)One.Verts.Count ); One.Verts.Add( _Vert( Vx( i, c ) ) ); M.NumIndices++; } continue; }
					}
					for( int c = 0; c < 3; c++ ) { One.Indices.Add( (uint)One.Verts.Count ); One.Verts.Add( _Vert( V[c] ) ); M.NumIndices++; }
				}
				// (a second set of texture coordinates that nothing reads is 0,0 in some volumes and the first set again in others; pasm compares all of them when it
				// merges corners, and the art's was the first set: W5)
				// (only where the volume's buffer has no room for the set, marked before: where it has, 0,0 is what the art had)
				for( int l = 1; l < 4; l++ ) { bool bSome = false; int nFill = 0; for( int i = 0; i < M.NumIndices; i++ ) { ApeVert v = One.Verts[(int)One.Indices[(int)M.FirstIndex + i]]; if( !float.IsNaN( v.U[l] ) && (v.U[l] != 0 || v.V[l] != 0) ) bSome = true; } for( int i = 0; i < M.NumIndices; i++ ) { ApeVert v = One.Verts[(int)One.Indices[(int)M.FirstIndex + i]]; if( !float.IsNaN( v.U[l] ) ) continue; if( bSome && l < M.LayersUsed ) { v.U[l] = v.U[0]; v.V[l] = v.V[0]; nFill++; } else v.U[l] = v.V[l] = 0; } if( bSay && nFill > 0 ) Console.WriteLine( "    {0}: set {1} filled at {2} of {3} corners", M.Layers[0].Texnames[0], l, nFill, M.NumIndices ); }
				One.Materials.Add( M );
			}
			Console.WriteLine( "{0}: {1} kinds, {2} triangles never cut, {3} whole again ({4} with a corner in no piece here left cut; {6} corners carried on from a piece), {5} times no order all volumes share", sWorld, Kinds.Count, nWhole, nPar - nNoCorner, nNoCorner, nCircles, nCarried );
			return Out;
		}

		// What pasm's clipper makes of a parent from each of its three corners: its pieces (by T) in the order they are filed, each with the corner it begins with...
		class Cut3 { public int[][] I = new int[3][], R = new int[3][]; public bool[] Exact = new bool[3]; }		// (Exact: every corner of the pieces to the bit)
		static Dictionary<int, Cut3> _Cuts( World x, List<LJ> All, string sFile, Dictionary<int, int> Par, string sWorld, bool bSay ) {
			var Clip = new PasmClip( x.M.Read( x.M.Find( sWorld + ".wld" ) ) ); var Out = new Dictionary<int, Cut3>();
			var Of = new Dictionary<int, Tuple<LJ, int>>(); foreach( LJ a in All ) for( int k = 0; k < a.T.Count; k++ ) if( a.T[k] >= 0 ) Of[a.T[k]] = Tuple.Create( a, k );
			var Pcs = Par.GroupBy( kv => kv.Value ).ToDictionary( g => g.Key, g => g.Select( kv => kv.Key ).ToList() ); string[] asL = File.ReadAllLines( sFile ); int nBad = 0;
			foreach( var kv in Pcs ) {
				float[] q = asL[kv.Key].Split( '\t' )[0].Split( ' ' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); var C = new Cut3(); bool bOk = true;
				for( int r = 0; r < 3 && bOk; r++ ) {
					var t = Enumerable.Range( 0, 3 ).Select( c => { int e = (r + c) % 3; return new PasmClip.Vert { P = new Vec3( q[3 * e], q[3 * e + 1], q[3 * e + 2] ), A = new float[3] }; } ).ToArray();
					List<PasmClip.Piece> Ps = Clip.Clip( t, PasmClip.FaceNormal( t ) ); var I = new List<int>(); var R = new List<int>(); var Left = new List<int>( kv.Value ); int nOffBit = 0;
					foreach( PasmClip.Piece p in Ps ) {
						int nGot = -1, nTurn = 0;
						foreach( int i in Left ) {
							Tuple<LJ, int> h; if( !Of.TryGetValue( i, out h ) || h.Item1.Vol != p.Vol ) continue; int[] v = h.Item1.L.In[h.Item2];
							for( int z = 0; z < 3 && nGot < 0; z++ ) if( Enumerable.Range( 0, 3 ).All( c => { Vec3 a = h.Item1.L.Mesh.GetVertex( h.Item1.L.C.VB, v[(z + c) % 3] ).Pos, b = p.V[c].P; return Math.Abs( a.X - b.X ) + Math.Abs( a.Y - b.Y ) + Math.Abs( a.Z - b.Z ) < 0.003; } ) ) { nGot = i; nTurn = z; }
							if( nGot >= 0 ) break;
						}
						if( nGot < 0 ) continue; { var h = Of[nGot]; for( int c = 0; c < 3; c++ ) { Vec3 a = h.Item1.L.Mesh.GetVertex( h.Item1.L.C.VB, h.Item1.L.In[h.Item2][(nTurn + c) % 3] ).Pos, b = p.V[c].P; if( a.X != b.X || a.Y != b.Y || a.Z != b.Z ) nOffBit++; } }
						Left.Remove( nGot ); I.Add( nGot ); R.Add( nTurn );
					}
					// (pieces the other way across from this corner: the triangle did not begin with it)
					if( Left.Count > 0 ) { if( bSay ) Console.WriteLine( "  parent {0}: from corner {1} the cut gives {2} pieces, {3} of its {4} not among them", kv.Key, r, Ps.Count, Left.Count, kv.Value.Count ); }
					if( Left.Count > 0 ) continue;
					C.Exact[r] = nOffBit == 0;
					C.I[r] = I.ToArray(); C.R[r] = R.ToArray();
				}
				if( C.I.All( z => z == null ) ) bOk = false;
				if( bOk ) Out[kv.Key] = C; else nBad++;
			}
			Console.WriteLine( "{0}: {1} parents, {2} cut otherwise than the clipper would", sWorld, Pcs.Count, nBad );
			return Out;
		}
		static Dictionary<int, int> _CutCheck( World x, string sFile, string sWorld, bool bSay ) {
			var All = _Work( x ); var Par = _ParentOf( sFile, All ); var Cu = _Cuts( x, All, sFile, Par, sWorld, bSay ); int[] anOk = new int[2], anAll = new int[2], anOrder = new int[2];
			var Fit = new Dictionary<int, int>();		// (parent -> the corners every list so far lets it begin with, by bits)
			foreach( LJ a in All ) {
				s_Open = null; if( a.Strip ? _Wrong( a, a.P, true ) != 0 : !a.P.Zip( a.L.Want, ( p, q ) => p.SequenceEqual( q ) ).All( b => b ) ) continue;
				var Seq = a.K.Select( ( k, z ) => new { i = a.T[k], r = Array.IndexOf( a.L.In[k], a.P[z][0] ) } ).Where( z => z.i >= 0 && Par.ContainsKey( z.i ) ).GroupBy( z => Par[z.i] );
				foreach( var g in Seq ) {
					Cut3 c; if( !Cu.TryGetValue( g.Key, out c ) ) continue; int w = a.Strip ? 1 : 0; anAll[w]++; int nBits = 0; bool bOrd = false; var Mine = new HashSet<int>( a.T );
					for( int r = 0; r < 3; r++ ) { if( c.I[r] == null ) continue; var S = c.I[r].Zip( c.R[r], ( i, t ) => new { i, r = t } ).Where( z => Mine.Contains( z.i ) ).ToList(); if( S.Select( z => z.i ).SequenceEqual( g.Select( z => z.i ) ) ) { bOrd = true; if( S.Select( z => z.r ).SequenceEqual( g.Select( z => z.r ) ) ) nBits |= 1 << r; } }
					if( nBits != 0 ) anOk[w]++; else if( bSay && w == 0 ) Console.WriteLine( "  {0} parent {1}: as compiled {2}; the cut gives {3}", a.Key, g.Key, string.Join( " ", g.Select( z => z.i + "." + z.r ) ), string.Join( " | ", Enumerable.Range( 0, 3 ).Where( r => c.I[r] != null ).Select( r => string.Join( " ", c.I[r].Zip( c.R[r], ( i, t ) => Mine.Contains( i ) ? i + "." + t : "-" ) ) ) ) );
					if( bOrd ) anOrder[w]++;
					// (a list whose pieces come of no corner says nothing: pasm's own cut of a quad may fall otherwise where two starts measure all but the same)
					int nWas; if( nBits == 0 ) { if( !Fit.ContainsKey( g.Key ) ) Fit[g.Key] = 7; } else Fit[g.Key] = (Fit.TryGetValue( g.Key, out nWas ) ? nWas : 7) & nBits;
				}
			}
			foreach( LJ a in All ) { s_Open = null; a.Right = !a.Strip || _Wrong( a, a.P, true ) == 0; } s_Open = null;
			if( bSay ) { foreach( var kv in _Bits( All, Par, Cu ) ) { int f = 7; foreach( int b in kv.Value.Values ) f &= b; if( f == 0 ) foreach( LJ a in kv.Value.Keys ) { s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); Console.WriteLine( "    {0}: {1}", a.Key, string.Join( " ", Enumerable.Range( 0, a.K.Count ).Where( z => { int q; return a.T[a.K[z]] >= 0 && Par.TryGetValue( a.T[a.K[z]], out q ) && q == kv.Key; } ).Select( z => "place " + z + " tri " + a.T[a.K[z]] + " corner " + Array.IndexOf( a.L.In[a.K[z]], a.P[z][0] ) + " collision's " + Ru.Fix[a.K[z]] ) ) ); s_Open = null; }
				if( f == 0 ) Console.WriteLine( "  parent {0}: no first corner for all its lists: {1}; given by the cut {2}", kv.Key, string.Join( " ", kv.Value.Select( q => q.Key.Key + ":" + q.Value ) ), string.Join( " | ", Enumerable.Range( 0, 3 ).Where( r => Cu[kv.Key].I[r] != null ).Select( r => r + " " + string.Join( " ", Cu[kv.Key].I[r].Zip( Cu[kv.Key].R[r], ( i, t ) => i + "." + t ) ) ) ) ); } }
			// (a two-sided triangle's back is cut by itself, begun at the corner after its front's: what its pieces say of the front's first corner)
			if( File.Exists( sFile + ".backs" ) ) {
				var ParB = _ParentOf( sFile + ".backs", All ); var CuB = _Cuts( x, All, sFile + ".backs", ParB, sWorld, false ); int nAsked = 0, nTold = 0, nAgainst = 0;
				foreach( var kv in _Bits( All.Where( a => a.Two ).ToList(), ParB, CuB ) ) {
					int nF = 7; foreach( int b in kv.Value.Values ) { int m = 0; for( int r = 0; r < 3; r++ ) if( (b & (1 << ((3 - r) % 3))) != 0 ) m |= 1 << r; nF &= m; }
					int nWas; if( !Fit.TryGetValue( kv.Key, out nWas ) || nWas < 0 ) nWas = 7; nAsked++; if( (nWas & nF) == 0 ) { nAgainst++; if( bSay ) Console.WriteLine( "  parent {0}: its fronts' pieces ask for corner {1}, its backs' for {2}", kv.Key, nWas, nF ); } else { if( (nWas & nF) != nWas ) nTold++; Fit[kv.Key] = nWas & nF; }
				}
				Console.WriteLine( "{0}: first corners by the backs' pieces: {1} two-sided cut triangles, {2} narrowed, {3} against their fronts", sWorld, nAsked, nTold, nAgainst );
			}
			Console.WriteLine( "{0}: parents in the clipper's order and corners: {1} of {2} in lists not stripped ({3} in order), {4} of {5} in stripped ones ({6} in order); {7} parents with a corner all their lists agree on, {8} without", sWorld, anOk[0], anAll[0], anOrder[0], anOk[1], anAll[1], anOrder[1], Fit.Values.Count( b => b != 0 ), Fit.Values.Count( b => b == 0 ) );
			{ int nEx = 0, nSome = 0; foreach( var kv in Cu ) { int f; if( !Fit.TryGetValue( kv.Key, out f ) || f <= 0 ) f = 7; int e = 0; for( int r = 0; r < 3; r++ ) if( (f & (1 << r)) != 0 && kv.Value.I[r] != null && kv.Value.Exact[r] ) e |= 1 << r; if( e != 0 ) { nEx++; Fit[kv.Key] = e; } else { bool bAny = kv.Value.Exact.Any( z => z ); if( bAny ) nSome++; if( bSay ) Console.WriteLine( "  parent {0}: no corner gives its pieces to the bit{1}: {2}", kv.Key, bAny ? " but one its lists rule out" : "", File.ReadLines( sFile ).Skip( kv.Key ).First() ); } } Console.WriteLine( "{0}: {1} of {2} parents give their pieces to the bit from a corner their lists allow ({3} from another only)", sWorld, nEx, Cu.Count, nSome ); }
			foreach( int p in Par.Values.Distinct() ) if( !Cu.ContainsKey( p ) ) Fit[p] = -1;		// (not what the clipper makes: left cut)
			return Fit;
		}

		// A list as the source had it: triangles whole and the pieces of cut ones, each cut one's pieces together and as the clipper files them from
		// one of its three corners...
		class Unit { public List<int[]> K = new List<int[]>(), R = new List<int[]>(); public int Par = -1; }
		static List<Unit> _Units( LJ a, Rule Ru, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu ) {
			var Out = new List<Unit>(); var Of = new Dictionary<int, int>(); for( int k = 0; k < a.T.Count; k++ ) if( a.T[k] >= 0 ) Of[a.T[k]] = k; var Done = new HashSet<int>();
			for( int k = 0; k < a.L.In.Count; k++ ) {
				if( Done.Contains( k ) ) continue; int p; Cut3 c; Unit u = new Unit();
				if( a.T[k] >= 0 && Par.TryGetValue( a.T[k], out p ) && Cu.TryGetValue( p, out c ) ) {
					u.Par = p; var All = new HashSet<string>();
					for( int r = 0; r < 3; r++ ) {
						int nOnly; if( c.I[r] == null || (s_Only != null && s_Only.TryGetValue( p, out nOnly ) && (nOnly & (1 << r)) == 0) ) continue;
						var K = new List<int>(); var R = new List<int>(); for( int z = 0; z < c.I[r].Length; z++ ) { int q; if( Of.TryGetValue( c.I[r][z], out q ) ) { K.Add( q ); R.Add( c.R[r][z] ); } }
						if( K.Zip( R, ( q, t ) => Ru.Fix[q] < 0 || Ru.Fix[q] == t ).All( b => b ) && All.Add( string.Join( ",", K ) + "/" + string.Join( ",", R ) ) ) { u.K.Add( K.ToArray() ); u.R.Add( R.ToArray() ); }
					}
					if( u.K.Count > 0 && u.K.All( q => q.Contains( k ) ) ) { foreach( int q in u.K[0] ) Done.Add( q ); Out.Add( u ); continue; }
					u = new Unit();
				}
				Done.Add( k ); for( int r = 0; r < 3; r++ ) if( Ru.Fix[k] < 0 || Ru.Fix[k] == r ) { u.K.Add( new[] { k } ); u.R.Add( new[] { r } ); }
				Out.Add( u );
			}
			return Out;
		}
		static bool s_bShake;
		static List<int[]> _SolveUnits( LJ a, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, long nMax, int nSeed, out string sSay, Func<int, int> RankOf = null, Func<int, int> HardOf = null ) {
			s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); List<Unit> U = _Units( a, Ru, Par, Cu ); int N = a.K.Count, nU = U.Count; var Rng = new Random( nSeed ); int[] Last = new int[Ru.Last.Length]; long nAsked = 0; int nTop = 0, nInvert = 0;
			// (does the unit come next as it is, nNext vertices in: what is in then, or -1; the packets' places kept in Last)
			Func<Unit, int, int, bool, int> Next = ( u, c, nNext, bPut ) => {
				int[] K = u.K[c], R = u.R[c]; var Mine = bPut ? null : new Dictionary<int, int>();
				for( int z = 0; z < K.Length; z++ ) {
					int k = K[z], pk = Ru.Pk[k];
					if( pk >= 0 ) { int nL = Last[pk], h; if( !bPut && Mine.TryGetValue( pk, out h ) ) nL = h; if( Ru.At[k] < nL ) return -1; if( bPut ) Last[pk] = Ru.At[k]; else Mine[pk] = Ru.At[k]; }
					for( int e = 0; e < 3; e++ ) { int v = Ru.V[k][(R[z] + e) % 3]; if( v > nNext ) return -1; if( v == nNext ) nNext++; }
				}
				return nNext;
			};
			// (HardOf: cut triangles that must keep an order among themselves, -1 the others: each one's place in it)
			int[] Hard = Enumerable.Repeat( -1, nU ).ToArray(); if( HardOf != null ) { int nH = 0; foreach( int u in Enumerable.Range( 0, nU ).Where( u => U[u].Par >= 0 && HardOf( U[u].K[0][0] ) >= 0 ).OrderBy( u => HardOf( U[u].K[0][0] ) ).ToList() ) Hard[u] = nH++; }
			// (each packet's triangles still to come: none may be passed over)
			var PkAll = new Dictionary<int, List<int>>(); for( int k = 0; k < N; k++ ) if( Ru.Pk[k] >= 0 ) { List<int> l; if( !PkAll.TryGetValue( Ru.Pk[k], out l ) ) PkAll[Ru.Pk[k]] = l = new List<int>(); l.Add( k ); } foreach( var l in PkAll.Values ) l.Sort( ( p, q ) => Ru.At[p].CompareTo( Ru.At[q] ) );
			Func<int[], int[], int[], bool> Lay = ( Rank, O, C ) => {
				for( int p = 0; p < Last.Length; p++ ) Last[p] = -1;
				var Left = Enumerable.Range( 0, nU ).OrderBy( u => Rank[u] ).ToList(); int nNext = 0, n = 0, nHard = 0; bool[] abIn = new bool[N]; int[] anPk = new int[Last.Length];
				while( Left.Count > 0 ) {
					bool bGot = false;
					for( int z = 0; z < Left.Count && !bGot; z++ ) {
						Unit u = U[Left[z]]; if( Hard[Left[z]] > nHard ) continue;
						for( int c0 = 0; c0 < u.K.Count && !bGot; c0++ ) {
							int c = (C[Left[z]] + c0) % u.K.Count, nN = Next( u, c, nNext, false ); if( nN < 0 ) continue;
							// (the packets' next ones)
							bool b = true; var Mine = new HashSet<int>( u.K[c] ); foreach( int k in u.K[c] ) if( Ru.Pk[k] >= 0 ) { foreach( int q in PkAll[Ru.Pk[k]] ) { if( q == k ) break; if( !abIn[q] && !Mine.Contains( q ) ) { b = false; break; } } if( !b ) break; }
							if( !b ) continue;
							Next( u, c, nNext, true ); nNext = nN; foreach( int k in u.K[c] ) abIn[k] = true; if( Hard[Left[z]] >= 0 ) nHard++; O[n++] = Left[z]; C[Left[z]] = c; Left.RemoveAt( z ); bGot = true;
						}
					}
					if( !bGot ) return false;
				}
				return true;
			};
			Func<int[], int[], bool> Ok = ( O, C ) => { for( int p = 0; p < Last.Length; p++ ) Last[p] = -1; int nNext = 0, nHard = 0; foreach( int u in O ) { if( Hard[u] >= 0 && Hard[u] != nHard++ ) return false; nNext = Next( U[u], C[u], nNext, true ); if( nNext < 0 ) return false; } return true; };
			Func<int[], int[], List<int[]>> Make = ( O, C ) => { var P = new List<int[]>( N ); foreach( int u in O ) for( int z = 0; z < U[u].K[C[u]].Length; z++ ) { int[] t = a.L.In[U[u].K[C[u]][z]]; int r = U[u].R[C[u]][z]; P.Add( new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] } ); } return P; };
			int[] At = new int[N]; for( int p = 0; p < N; p++ ) At[a.K[p]] = p; int[] Base = U.Select( u => u.K[0].Min( k => RankOf != null ? RankOf( k ) : At[k] ) * 16 ).ToArray();
			var WantAt = new Dictionary<string, int>(); for( int n = 0; n < N; n++ ) { int[] t = a.L.Want[n]; WantAt[Decompile._RotKey( t[0], t[1], t[2] )] = n; } int[] UnitOf = new int[N]; for( int u = 0; u < nU; u++ ) foreach( int k in U[u].K[0] ) { int[] t = a.L.In[k]; UnitOf[WantAt[Decompile._RotKey( t[0], t[1], t[2] )]] = u; }
			int[] Comp = U.Select( u => u.K[0].Min( k => { int[] t = a.L.In[k]; return WantAt[Decompile._RotKey( t[0], t[1], t[2] )]; } ) * 16 ).ToArray();
			sSay = nU + " units"; bool bBare = a.L.C.Strips.Count == 0; int nNoLay = 0;
			for( int nStart = 0; nStart < 200 && nAsked < nMax; nStart++ ) {
				int[] O = new int[nU], C = new int[nU], Rank = nStart % 2 == 0 || RankOf != null ? (int[])Base.Clone() : (int[])Comp.Clone();
				// (triangles that collide with nothing keep no first corner anywhere: any that the vertices' numbers let them have)
				if( s_bShake && nStart < 2 ) for( int u = 0; u < nU; u++ ) if( U[u].K.Count > 1 && Rng.Next( 2 ) == 0 ) C[u] = Rng.Next( U[u].K.Count );
				if( nStart > 1 ) for( int u = 0; u < nU; u++ ) { if( Rng.Next( 4 ) == 0 ) Rank[u] += Rng.Next( 16 * 8 * nStart ) - 8 * 8 * nStart; C[u] = Rng.Next( U[u].K.Count ); }
				if( !Lay( Rank, O, C ) ) { nNoLay++; if( nNoLay > 60 ) break; continue; }
				List<int[]> P = Make( O, C ); nAsked++; if( _Wrong( a, P, true ) == 0 ) { sSay += ", start " + nStart; return P; }
				if( !bBare && nInvert < (RankOf != null ? 12 : 4) ) {
					// (the object meshes' search from this order)
					nInvert++;
					int[] Ids = P.Select( t => WantAt[Decompile._RotKey( t[0], t[1], t[2] )] ).ToArray(), Rot = new int[N]; for( int n = 0; n < N; n++ ) Rot[Ids[n]] = Array.IndexOf( a.L.Want[Ids[n]], P[n][0] );
					int[][] Info = a.L.Want.Select( t => { int[] h; return s_Info.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h ) ? h : null; } ).ToArray(); bool bGood; string sNote; List<int[]> R = null;
					StripInvert.StartPref = Ids; StripInvert.StartPrefRot = Rot;
					try { R = StripInvert.Solve( a.ListFaces, a.StripFaces, StripOrder.TargetStrips, StripOrder.LastLo, Info, 1500, nSeed + nStart, null, out bGood, out sNote ); } finally { StripInvert.StartPref = null; StripInvert.StartPrefRot = null; }
					s_Open = null; if( R != null && _Wrong( a, R, true ) == 0 ) { sSay += ", start " + nStart + " and the search"; return R; }
					sSay = nU + " units; " + sNote; if( RankOf != null || nInvert < 4 ) continue;
				}
				long nCur = StripOrder.ScoreNow( P ), nBest = nCur; long nSince = 0; double fT = 1.0; long nWhole = (long)N * 100000 + N;
				for( long n = 0; nAsked < nMax && nSince < 6000 + 60 * nU && n < 40 * nMax; n++ ) {
					int[] O2 = (int[])O.Clone(), C2 = (int[])C.Clone(); int w = Math.Min( N - 1, (int)(nCur / 100000) + (Rng.Next( 3 ) == 0 ? Rng.Next( 6 ) : 0) ), nHot = Array.IndexOf( O, UnitOf[w] ), nKind = Rng.Next( 10 );
					int p0 = Rng.Next( 10 ) < 6 ? nHot : Rng.Next( nU ), q0 = nKind < 5 ? Math.Max( 0, Math.Min( nU - 1, p0 + Rng.Next( 17 ) - 8 ) ) : Rng.Next( nU );
					if( nKind < 8 ) { if( p0 == q0 ) continue; int t = O2[p0]; if( p0 < q0 ) Array.Copy( O, p0 + 1, O2, p0, q0 - p0 ); else Array.Copy( O, q0, O2, q0 + 1, p0 - q0 ); O2[q0] = t; } else if( nKind == 8 ) { O2[p0] = O[q0]; O2[q0] = O[p0]; } else { int u = O[p0]; if( U[u].K.Count < 2 ) continue; C2[u] = (C2[u] + 1 + Rng.Next( U[u].K.Count - 1 )) % U[u].K.Count; }
					if( Rng.Next( 4 ) == 0 ) { int u = O2[q0]; C2[u] = Rng.Next( U[u].K.Count ); }
					if( !Ok( O2, C2 ) ) continue;
					List<int[]> P2 = Make( O2, C2 ); long nNow = StripOrder.ScoreNow( P2 ); nAsked++; nSince++;
					double fD = (nNow - nCur) / 100000.0; if( fD >= 0 || Rng.NextDouble() < Math.Exp( fD / fT ) ) { O = O2; C = C2; nCur = nNow; if( nCur >= nWhole && _Wrong( a, P2, true ) == 0 ) { sSay += ", start " + nStart + ", " + nAsked + " runs"; return P2; } }
					if( nCur > nBest ) { nBest = nCur; nSince = 0; } fT = Math.Max( 0.12, fT * 0.9996 );
				}
				nTop = Math.Max( nTop, (int)(nBest / 100000) );
			}
			sSay += ", " + nAsked + " runs, " + nTop + " in place, " + nNoLay + " starts with no valid order"; return null;
		}
		// How many cut triangles' pieces do not lie in the list as the clipper files them...
		static int _NotHeld( LJ a, List<Unit> U ) {
			int[] At = new int[a.K.Count]; for( int p = 0; p < a.K.Count; p++ ) At[a.K[p]] = p; int n = 0;
			foreach( Unit u in U ) {
				if( u.Par < 0 ) continue; bool b = false;
				for( int c = 0; c < u.K.Count && !b; c++ ) { b = true; for( int z = 0; z < u.K[c].Length && b; z++ ) { int k = u.K[c][z]; if( At[k] != At[u.K[c][0]] + z || a.P[At[k]][0] != a.L.In[k][u.R[c][z]] ) b = false; } }
				if( !b ) n++;
			}
			return n;
		}
		static int _WrongOf( LJ a ) { if( a.IsWrong < 0 ) { s_Open = null; a.IsWrong = _Wrong( a, a.P, true ); s_Open = null; } return a.IsWrong; }
		// A two-sided material's lists: each has its fronts and, after them, the backs of the other fronts, all in the one order the source has them in; pasm
		// strips (or leaves) both lists from that.  One order of the fronts, whole triangles and cut ones' pieces, for both lists at once...
		class Two2 { public LJ A; public Rule Ru; public object[] Open; public Dictionary<string, int[]> Info; public int[] Pred; public int Own; public bool Exact; }
		static bool _SolveTwo( World x, List<LJ> Mine, int nFirst, int nTris, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Dictionary<int, Cut3> CuB, long nMax, int nSeed, out string sSay ) {
			sSay = ""; var Rng = new Random( nSeed ); int nL = Mine.Count; var Q = new Two2[nL]; var FrontAt = new Tuple<int, int>[nTris]; var BackAt = new Tuple<int, int>[nTris];
			for( int l = 0; l < nL; l++ ) {
				LJ a = Mine[l]; s_Open = null; _OpenList( a ); Q[l] = new Two2 { A = a, Exact = !a.Strip }; Q[l].Ru = new Rule( a, a.L.In.ToArray() ); Q[l].Open = StripOrder.Snap(); Q[l].Info = s_Info;
				for( int k = 0; k < a.T.Count; k++ ) { int i = a.T[k] - nFirst; if( i < 0 || i >= 2 * nTris ) return false; if( i < nTris ) FrontAt[i] = Tuple.Create( l, k ); else BackAt[i - nTris] = Tuple.Create( l, k ); }
				// (what of a packet must stand before: the one right before it there, of the same side)
				int[] Pr = Enumerable.Repeat( -1, a.T.Count ).ToArray(); foreach( var g in Enumerable.Range( 0, a.T.Count ).Where( k => Q[l].Ru.Pk[k] >= 0 ).GroupBy( k => Q[l].Ru.Pk[k] * 2 + (a.T[k] - nFirst >= nTris ? 1 : 0) ) ) { int nLast = -1; foreach( int k in g.OrderBy( k => Q[l].Ru.At[k] ) ) { Pr[k] = nLast; nLast = k; } } Q[l].Pred = Pr;
				Q[l].Own = Enumerable.Range( 0, a.T.Count ).Where( k => a.T[k] - nFirst < nTris ).SelectMany( k => Q[l].Ru.V[k] ).DefaultIfEmpty( -1 ).Max() + 1;
			}
			s_Open = null; if( FrontAt.Any( t => t == null ) || BackAt.Any( t => t == null ) ) { sSay = "a side in no list"; return false; }
			// (a front begun at its corner r: the back begins at which of its own)
			Func<LJ, int, int, Vec3> Pos = ( a, k, c ) => a.L.Mesh.GetVertex( a.L.C.VB, a.L.In[k][c % 3] ).Pos; int[,] BackR = new int[nTris, 3];
			for( int i = 0; i < nTris; i++ ) for( int r = 0; r < 3; r++ ) { LJ a = Mine[FrontAt[i].Item1], b = Mine[BackAt[i].Item1]; Vec3 p = Pos( a, FrontAt[i].Item2, r + 1 ); BackR[i, r] = -1; for( int c = 0; c < 3; c++ ) { Vec3 q = Pos( b, BackAt[i].Item2, c ); if( Math.Abs( p.X - q.X ) + Math.Abs( p.Y - q.Y ) + Math.Abs( p.Z - q.Z ) < 0.001 ) BackR[i, r] = c; } if( BackR[i, r] < 0 ) { sSay = "a back not its front's"; return false; } }
			if( Environment.GetEnvironmentVariable( "W4_TWO" ) != null ) for( int i = 0; i < nTris; i++ ) { var f = FrontAt[i]; var g = BackAt[i]; Console.WriteLine( "    {0}: front list {1} k {2} fix {3} v {4} pred {5}; back list {6} k {7} fix {8} v {9} pred {10}; backs' corners {11},{12},{13}; own {14}", i, f.Item1, f.Item2, Q[f.Item1].Ru.Fix[f.Item2], string.Join( ",", Q[f.Item1].Ru.V[f.Item2] ), Q[f.Item1].Pred[f.Item2], g.Item1, g.Item2, Q[g.Item1].Ru.Fix[g.Item2], string.Join( ",", Q[g.Item1].Ru.V[g.Item2] ), Q[g.Item1].Pred[g.Item2], BackR[i, 0], BackR[i, 1], BackR[i, 2], Q[f.Item1].Own ); }
			// (units: options of fronts one after another, each with its first corner)
			var U = new List<List<Tuple<int, int>[][]>>(); var UPar = new List<int>(); var Done = new bool[nTris]; Func<int, int, bool> Fixed = ( i, r ) => { var f = FrontAt[i]; var b = BackAt[i]; int n = Q[f.Item1].Ru.Fix[f.Item2], m = Q[b.Item1].Ru.Fix[b.Item2]; if( Q[f.Item1].Exact || Q[b.Item1].Exact ) { } return (n < 0 || n == r) && (m < 0 || m == BackR[i, r]); };
			Func<Tuple<int, int>, bool, bool> Held = ( t, bB ) => { var f = bB ? BackAt[t.Item1] : FrontAt[t.Item1]; int n = Q[f.Item1].Ru.Fix[f.Item2]; return n < 0 || n == t.Item2; };
			for( int i = 0; i < nTris; i++ ) {
				if( Done[i] ) continue; int p; Cut3 c, cb; var O = new List<Tuple<int, int>[][]>(); string sWhy = "";
				if( Par.TryGetValue( nFirst + i, out p ) && Cu.TryGetValue( p, out c ) && CuB.TryGetValue( p, out cb ) ) {
					// (a cut one: pasm cuts its back by itself, begun at the corner after)
					for( int r = 0; r < 3; r++ ) { int rb = (3 - r) % 3; if( c.I[r] == null || cb.I[rb] == null ) continue; var L = c.I[r].Zip( c.R[r], ( j, t ) => Tuple.Create( j - nFirst, t ) ).Where( t => t.Item1 >= 0 && t.Item1 < nTris ).ToArray(); var B = cb.I[rb].Zip( cb.R[rb], ( j, t ) => Tuple.Create( j - nFirst - nTris, t ) ).Where( t => t.Item1 >= 0 && t.Item1 < nTris ).ToArray(); if( L.All( t => Held( t, false ) ) && B.All( t => Held( t, true ) ) ) O.Add( new[] { L, B } ); }
					if( O.Count > 0 && O.All( q => q[0].Any( t => t.Item1 == i ) && q[0].Select( t => t.Item1 ).OrderBy( t => t ).SequenceEqual( q[1].Select( t => t.Item1 ).OrderBy( t => t ) ) ) ) { foreach( var t in O[0][0] ) Done[t.Item1] = true; U.Add( O ); UPar.Add( p ); continue; } sWhy = " (of parent " + p + ")"; O.Clear();
				}
				for( int r = 0; r < 3; r++ ) if( Fixed( i, r ) ) O.Add( new[] { new[] { Tuple.Create( i, r ) }, new[] { Tuple.Create( i, BackR[i, r] ) } } ); if( O.Count == 0 ) { sSay = "a triangle with no first corner for both sides: " + i + sWhy; return false; } Done[i] = true; U.Add( O ); UPar.Add( -1 );
			}
			int nU = U.Count; int[] NF = new int[nL], NB = new int[nL]; bool[][] In = Q.Select( q => new bool[q.A.T.Count] ).ToArray();
			Action Reset = () => { for( int l = 0; l < nL; l++ ) { NF[l] = 0; NB[l] = Q[l].Own; Array.Clear( In[l], 0, In[l].Length ); } };
			// (does the unit come next in both lists; bPut: and is put)
			Func<int, int, bool> Next = ( u, o ) => {
				int[] F2 = (int[])NF.Clone(), B2 = (int[])NB.Clone(); bool b = true; var Put = new List<Tuple<int, int>>();
				for( int s = 0; s < 2 && b; s++ ) foreach( var t in U[u][o][s] ) {
					var f = s == 0 ? FrontAt[t.Item1] : BackAt[t.Item1]; Two2 q = Q[f.Item1]; int k = f.Item2; int[] N2 = s == 0 ? F2 : B2; if( q.Pred[k] >= 0 && !In[f.Item1][q.Pred[k]] ) { b = false; break; }
					for( int e = 0; e < 3; e++ ) { int v = q.Ru.V[k][(t.Item2 + e) % 3]; if( v > N2[f.Item1] ) b = false; else if( v == N2[f.Item1] ) N2[f.Item1]++; } if( !b ) break; In[f.Item1][k] = true; Put.Add( f );
				}
				if( !b ) { foreach( var f in Put ) In[f.Item1][f.Item2] = false; return false; }
				NF = F2; NB = B2; return true;
			};
			Func<int[], int[], bool> Ok = ( O, C ) => { Reset(); foreach( int u in O ) if( !Next( u, C[u] ) ) return false; return true; };
			Func<double[], int[], int[], bool> Lay = ( Rank, O, C ) => { Reset(); var Left = Enumerable.Range( 0, nU ).OrderBy( u => Rank[u] ).ToList(); int n = 0; while( Left.Count > 0 ) { bool bGot = false; for( int z = 0; z < Left.Count && !bGot; z++ ) for( int o = 0; !bGot && o < U[Left[z]].Count; o++ ) { int c = (C[Left[z]] + o) % U[Left[z]].Count; if( !Next( Left[z], c ) ) continue; C[Left[z]] = c; O[n++] = Left[z]; Left.RemoveAt( z ); bGot = true; } if( !bGot ) return false; } return true; };
			Func<int[], int[], int, bool, List<int[]>> Make = ( O, C, l, bK ) => { var P = new List<int[]>(); for( int s = 0; s < 2; s++ ) foreach( int u in O ) foreach( var t in U[u][C[u]][s] ) { var f = s == 0 ? FrontAt[t.Item1] : BackAt[t.Item1]; if( f.Item1 != l ) continue; int r = t.Item2; int[] v = Q[l].A.L.In[f.Item2]; P.Add( bK ? new[] { f.Item2 } : new[] { v[r], v[(r + 1) % 3], v[(r + 2) % 3] } ); } return P; };
			long nWhole = 0; foreach( Two2 q in Q ) nWhole += (long)q.A.T.Count * 100001;
			Func<int[], int[], long[]> Score = ( O, C ) => { long[] an = new long[nL]; for( int l = 0; l < nL; l++ ) { var P = Make( O, C, l, false ); if( Q[l].Exact ) { int n = 0, m = 0; while( n < P.Count && P[n].SequenceEqual( Q[l].A.L.Want[n] ) ) n++; for( int z = 0; z < P.Count; z++ ) if( P[z].SequenceEqual( Q[l].A.L.Want[z] ) ) m++; an[l] = (long)n * 100000 + m; } else { StripOrder.Restore( Q[l].Open ); an[l] = StripOrder.ScoreNow( P ); } } s_Open = null; return an; };
			// (starts: as either list has its triangles compiled)
			var WantAt = Q.Select( q => { var d = new Dictionary<string, int>(); for( int n = 0; n < q.A.L.Want.Count; n++ ) d[Decompile._RotKey( q.A.L.Want[n][0], q.A.L.Want[n][1], q.A.L.Want[n][2] )] = n; return q.A.L.In.Select( t => d[Decompile._RotKey( t[0], t[1], t[2] )] ).ToArray(); } ).ToArray();
			long nAsked = 0, nTop = 0; int nNoLay = 0; int[] UnitOf = new int[nTris]; for( int u = 0; u < nU; u++ ) foreach( var t in U[u][0][0] ) UnitOf[t.Item1] = u;
			for( int nStart = 0; nStart < 400 && nAsked < nMax; nStart++ ) {
				int[] O = new int[nU], C = new int[nU]; double[] Rank = new double[nU]; for( int u = 0; u < nU; u++ ) { var t = U[u][0][0][0]; var f = FrontAt[t.Item1]; var g = BackAt[t.Item1]; double w = nStart % 3 == 0 ? WantAt[f.Item1][f.Item2] : nStart % 3 == 1 ? WantAt[g.Item1][g.Item2] : t.Item1; Rank[u] = w + (nStart > 2 ? (Rng.NextDouble() - 0.5) * (nStart % 12) : 0); if( nStart > 2 ) C[u] = Rng.Next( U[u].Count ); }
				if( !Lay( Rank, O, C ) ) { if( ++nNoLay > 80 ) break; continue; }
				long[] Cur = Score( O, C ); nAsked++; long nCur = Cur.Sum(), nBest = nCur; long nSince = 0; double fT = 1.0;
				for( long n = 0; nAsked < nMax && nSince < 3000 + 60 * nU && n < 40 * nMax; n++ ) {
					if( nCur >= nWhole ) {
						var Keep = Mine.Select( a => Tuple.Create( a.P, a.K ) ).ToList(); bool b = true; for( int l = 0; l < nL; l++ ) { var P = Make( O, C, l, false ); s_Open = null; if( Q[l].Exact ? !P.Zip( Mine[l].L.Want, ( p, q ) => p.SequenceEqual( q ) ).All( z => z ) : _Wrong( Mine[l], P, true ) != 0 ) b = false; Mine[l].K = Make( O, C, l, true ).Select( t => t[0] ).ToList(); Mine[l].P = P; } s_Open = null;
						if( b ) { sSay = string.Format( "{0} units, start {1}, {2} runs", nU, nStart, nAsked ); return true; } for( int l = 0; l < nL; l++ ) { Mine[l].P = Keep[l].Item1; Mine[l].K = Keep[l].Item2; }
					}
					int[] O2 = (int[])O.Clone(), C2 = (int[])C.Clone(); int lh = Rng.Next( nL ); if( Cur[lh] >= (long)Q[lh].A.T.Count * 100001 ) lh = (lh + 1) % nL; int w = Math.Min( Q[lh].A.T.Count - 1, (int)(Cur[lh] / 100000) + (Rng.Next( 3 ) == 0 ? Rng.Next( 6 ) : 0) ), kw = Array.IndexOf( WantAt[lh], w ), ih = Q[lh].A.T[kw] - nFirst; if( ih >= nTris ) ih -= nTris;
					int nHot = Array.IndexOf( O, UnitOf[ih] ), nKind = Rng.Next( 10 ), p0 = Rng.Next( 10 ) < 6 ? nHot : Rng.Next( nU ), q0 = nKind < 5 ? Math.Max( 0, Math.Min( nU - 1, p0 + Rng.Next( 17 ) - 8 ) ) : Rng.Next( nU );
					if( nKind < 8 ) { if( p0 == q0 ) continue; int t = O2[p0]; if( p0 < q0 ) Array.Copy( O, p0 + 1, O2, p0, q0 - p0 ); else Array.Copy( O, q0, O2, q0 + 1, p0 - q0 ); O2[q0] = t; } else if( nKind == 8 ) { O2[p0] = O[q0]; O2[q0] = O[p0]; } else { int u = O[p0]; if( U[u].Count < 2 ) continue; C2[u] = (C2[u] + 1 + Rng.Next( U[u].Count - 1 )) % U[u].Count; }
					if( Rng.Next( 4 ) == 0 ) { int u = O2[q0]; C2[u] = Rng.Next( U[u].Count ); }
					if( !Ok( O2, C2 ) ) continue; long[] Now = Score( O2, C2 ); long nNow = Now.Sum(); nAsked++; nSince++;
					double fD = (nNow - nCur) / 100000.0; if( fD >= 0 || Rng.NextDouble() < Math.Exp( fD / fT ) ) { O = O2; C = C2; Cur = Now; nCur = nNow; } if( nCur > nBest ) { nBest = nCur; nSince = 0; } fT = Math.Max( 0.12, fT * 0.9996 );
				}
				nTop = Math.Max( nTop, nBest / 100000 );
			}
			sSay = string.Format( "{0} units, {1} runs, {2} of {3} in place, {4} starts with no order for both", nU, nAsked, nTop, Mine.Sum( a => a.T.Count ), nNoLay ); return false;
		}
		static void _TwosAll( World x, string sStore, string sFile, long nRuns, string sWorld ) {
			var All = _Work( x ); var Par = _ParentOf( sFile, All ); var Cu = _Cuts( x, All, sFile, Par, sWorld, false ); var ParB = _ParentOf( sFile + ".backs", All ); var CuB = _Cuts( x, All, sFile + ".backs", ParB, sWorld, false );
			foreach( var g in All.Where( a => a.Two ).GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ) ) {
				var Mine = g.ToList(); if( Mine.All( a => !a.Strip ) ) continue; s_Open = null; var W = System.Diagnostics.Stopwatch.StartNew(); string sSay;
				int i0 = Mine.SelectMany( a => a.T ).Min(); if( i0 < 0 ) continue; int nTris = Mine.Sum( a => a.T.Count ) / 2; bool b = _SolveTwo( x, Mine, i0, nTris, Par, Cu, CuB, nRuns, nTris, out sSay );
				Console.WriteLine( "  {0} {1} {2}: two-sided, {3} triangles: {4}, {5:0.0} s ({6})", sWorld, g.Key, Mine[0].L.M.Tex, nTris, b ? "SOLVED" : "left,", W.Elapsed.TotalSeconds, sSay );
				if( b ) foreach( LJ a in Mine.Where( a => a.Strip ) ) File.AppendAllText( sStore, _Line( a ) + "\n" );
				if( !b && Environment.GetEnvironmentVariable( "W4_TWO" ) != null ) foreach( LJ a in Mine ) { string s2; List<int[]> P = _SolveUnits( a, new Dictionary<int, int>(), Cu, 20000, 5, out s2 ); s_Open = null; Console.WriteLine( "    list {0} alone: {1}; compiled {2}; {3}", a.Key, s2, string.Join( " ", a.K.Select( k => a.T[k] - i0 ).Select( i => i < nTris ? i + "" : (i - nTris) + "b" ) ), P == null ? "" : "solved " + string.Join( " ", P.Select( t => { int k = a.L.In.FindIndex( q => Decompile._RotKey( q[0], q[1], q[2] ) == Decompile._RotKey( t[0], t[1], t[2] ) ); int i = a.T[k] - i0; return (i < nTris ? i + "" : (i - nTris) + "b") + "." + Array.IndexOf( a.L.In[k], t[0] ); } ) ) ); }
			}
		}
		// The parents' pieces of a two-sided material as its fronts (KindOrder.Fronts), the triangle's corners with them...
		static void _ParFronts( World x, string sFile, string sOut, string sWorld ) {
			var All = _Work( x ); var By = All.GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ).ToDictionary( g => g.Key, g => g.OrderBy( a => int.Parse( a.Key.Substring( a.Key.LastIndexOf( '.' ) + 1 ) ) ).ToList() ); var NameOf = new Dictionary<int, string>(); var IdxOf = new Dictionary<string, int>();
			foreach( var kv in By ) { int n0 = 0; foreach( LJ a in kv.Value ) { var Q = new Dictionary<string, Queue<int>>(); for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> z; if( !Q.TryGetValue( q, out z ) ) Q[q] = z = new Queue<int>(); z.Enqueue( k ); } for( int n = 0; n < a.L.Want.Count; n++ ) { int[] t = a.L.Want[n]; int i = a.T[Q[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue()]; if( i >= 0 ) { NameOf[i] = kv.Key + "." + (n0 + n); IdxOf[kv.Key + "." + (n0 + n)] = i; } } n0 += a.L.Want.Count; } }
			var Front = new Dictionary<int, int>(); var F = new Dictionary<string, int>(); for( int i = 0; i < x.T.Count; i++ ) if( !x.T[i].Back ) F[x.T[i].Seg + "/" + x.T[i].Mtl + "/" + x.T[i].Index] = i; for( int i = 0; i < x.T.Count; i++ ) if( x.T[i].Back ) Front[i] = F[x.T[i].Seg + "/" + x.T[i].Mtl + "/" + x.T[i].Index];
			var BackOf = Front.ToDictionary( kv => kv.Value, kv => kv.Key ); Func<string, string> Mir = c => { string[] q = c.Split( ' ' ); return string.Join( " ", new[] { q[3], q[4], q[5], q[0], q[1], q[2], q[6], q[7], q[8] } ); }; var OutB = new List<string>();
			var Out = new List<string>(); var Had = new HashSet<string>(); int nTurned = 0, nTwice = 0, nMixed = 0;
			foreach( string l in File.ReadAllLines( sFile ) ) {
				string[] p = l.Split( '\t' ); var I = p[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( s => { int i; return IdxOf.TryGetValue( s, out i ) ? i : -1; } ).ToList(); int nB = I.Count( i => i >= 0 && x.T[i].Back );
				string sL = l; if( nB > 0 && nB < I.Count ) nMixed++; else if( nB > 0 ) { nTurned++; string[] q = p[0].Split( ' ' ); I = I.Select( i => Front[i] ).ToList(); sL = string.Join( " ", new[] { q[3], q[4], q[5], q[0], q[1], q[2], q[6], q[7], q[8] } ) + "\t" + string.Join( " ", I.Select( i => NameOf[i] ) ); }
				if( !Had.Add( string.Join( " ", I.OrderBy( i => i ) ) + (I.Contains( -1 ) ? l : "") ) ) { nTwice++; continue; } Out.Add( sL ); OutB.Add( Mir( sL.Split( '\t' )[0] ) + "\t" + (I.All( i => i >= 0 && BackOf.ContainsKey( i ) && NameOf.ContainsKey( BackOf[i] ) ) ? string.Join( " ", I.Select( i => NameOf[BackOf[i]] ) ) : "") );
			}
			File.WriteAllLines( sOut + ".backs", OutB ); File.WriteAllLines( sOut, Out ); Console.WriteLine( "{0}: {1} parents by their backs, turned to the fronts; {2} of both sides at once; {3} there twice then, left out; {4} parents", sWorld, nTurned, nMixed, nTwice, Out.Count );
		}
		static void _UnitsAll( World x, string sStore, string sFile, int nMaxT, long nRuns, string sWorld ) {
			var All = _Work( x ); var Par = _ParentOf( sFile, All ); var Cu = _Cuts( x, All, sFile, Par, sWorld, false );
			foreach( LJ a in All.Where( a => a.Strip && !a.Two ).OrderBy( a => a.K.Count ) ) {
				s_Open = null; if( a.K.Count > nMaxT ) continue; bool bWrong = _Wrong( a, a.P, true ) != 0; int nHeld = 0;
				if( !bWrong ) { nHeld = _NotHeld( a, _Units( a, new Rule( a, a.L.In.ToArray() ), Par, Cu ) ); if( nHeld == 0 ) continue; }
				var W = System.Diagnostics.Stopwatch.StartNew(); string sSay; List<int[]> P = _SolveUnits( a, Par, Cu, nRuns, a.K.Count, out sSay );
				if( P == null && bWrong ) {
					// (the order the right lists of its kind give the cut triangles they share with it; what stands between those goes with the one before it)
					string sK = KindOrder.FullKey( a.L.M.M ); int nC; var Rank = _Rank( x, All.Where( q => q != a && KindOrder.FullKey( q.L.M.M ) == sK && (q.Strip ? _WrongOf( q ) == 0 : true) ).Select( q => q.K.Select( k => q.T[k] ).Where( i => i >= 0 && !x.T[i].Back ).ToList() ), Par, null, new Random( 1 ), out nC );
					int[] Key = new int[a.K.Count]; int nLast = -1, nShared = 0; foreach( int k in a.K ) { int p, r; if( a.T[k] >= 0 && Par.TryGetValue( a.T[k], out p ) && Rank.TryGetValue( -1L - p, out r ) ) { nLast = r; nShared++; } Key[k] = nLast; }
					var Ord = Enumerable.Range( 0, a.K.Count ).OrderBy( z => Key[a.K[z]] ).ThenBy( z => z ).ToArray(); int[] At2 = new int[a.K.Count]; for( int z = 0; z < Ord.Length; z++ ) At2[a.K[Ord[z]]] = z;
					string s2; P = _SolveUnits( a, Par, Cu, nRuns, a.K.Count + 7, out s2, k => At2[k] ); sSay += "; by the " + nShared + " pieces other lists place: " + s2;
				}
				Console.WriteLine( "  {0} {1} {2}: {3} triangles, {4} strips{8}: {5}, {6:0.0} s ({7})", sWorld, a.Key, a.L.M.Tex, a.K.Count, a.L.C.Strips.Count, P == null ? "left" : "SOLVED", W.Elapsed.TotalSeconds, sSay, bWrong ? "" : ", right but for " + nHeld + " cut triangles" );
				if( P != null && _Take( a, P ) ) File.AppendAllText( sStore, _Line( a ) + "\n" );
			}
		}

		// One order of the world's triangles a kind, made from the lists' (or the volumes') own; a list that goes against it is made anew by it, its units
		// taken in that order wherever the list lets them; until none does...
		static Dictionary<long, int> _Rank( World x, IEnumerable<List<int>> Chains, Dictionary<int, int> Par, Dictionary<long, int> Was, Random Rng, out int nCircles ) {
			var To = new Dictionary<long, HashSet<long>>(); var In = new Dictionary<long, int>(); var Fst = new Dictionary<long, int>(); nCircles = 0;
			foreach( List<int> Seq in Chains ) { long nLast = 0; bool b0 = true; foreach( int i in Seq ) { int p; long nd = Par.TryGetValue( i, out p ) ? -1L - p : i; if( !In.ContainsKey( nd ) ) { In[nd] = 0; To[nd] = new HashSet<long>(); int f; Fst[nd] = Was != null && Was.TryGetValue( nd, out f ) ? f : 1000000 + Fst.Count; } if( !b0 && nd != nLast && To[nLast].Add( nd ) ) In[nd]++; nLast = nd; b0 = false; } }
			var Free = new SortedSet<Tuple<int, long>>(); foreach( var kv in In ) if( kv.Value == 0 ) Free.Add( Tuple.Create( Fst[kv.Key], kv.Key ) ); var Rank = new Dictionary<long, int>();
			while( Rank.Count < In.Count ) {
				long nd; if( Free.Count > 0 ) { var f = Free.Min; Free.Remove( f ); nd = f.Item2; }
				else {
					// (a circle: the one that fewest hold back; of several one drawn)
					nCircles++; int nMin = int.MaxValue; var W = new List<long>(); foreach( var kv in In ) if( !Rank.ContainsKey( kv.Key ) ) { if( kv.Value < nMin ) { nMin = kv.Value; W.Clear(); } if( kv.Value == nMin ) W.Add( kv.Key ); } nd = W[Rng.Next( W.Count )];
				}
				if( Rank.ContainsKey( nd ) ) continue; Rank[nd] = Rank.Count; foreach( long t in To[nd] ) if( --In[t] == 0 && !Rank.ContainsKey( t ) ) Free.Add( Tuple.Create( Fst[t], t ) );
			}
			return Rank;
		}
		static void _Globe( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, int nRounds, string sWorld, bool bSay ) {
			var Par = _ParentOf( sFile, Ls ); var Cu = _Cuts( x, Ls, sFile, Par, sWorld, false ); var Rng = new Random( 5 );
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			foreach( var g in All.GroupBy( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) ) ) {
				var Ms = g.ToList(); if( Ms.Count < 2 ) continue; string sTex = x.F.Segments[Ms[0].Seg].Materials[Ms[0].Mtl].Layers[0].Texnames[0];
				Func<IEnumerable<List<int>>> ByLists = () => Ms.SelectMany( m => m.Fronts().Select( L => L.Select( n => m.First + n ).ToList() ) ), ByVols = () => Ms.Select( m => m.M.Select( n => m.First + n ).ToList() );
				Dictionary<long, int> Rank = null; int nC = 0, nC0 = -1, nBest = int.MaxValue, nRemade = 0; var Lists = Ms.SelectMany( m => m.Mine ).Where( a => a.Strip && !a.Two && a.Right ).Distinct().ToList(); var BestP = new Dictionary<LJ, Tuple<List<int[]>, List<int>>>();
				int nSince = 0; var Clock = System.Diagnostics.Stopwatch.StartNew();
				for( int nRound = 0; nRound < nRounds && nSince < 60; nRound++ ) {
					Rank = _Rank( x, ByLists(), Par, nRound % 5 == 4 ? null : Rank, Rng, out nC ); if( nC0 < 0 ) nC0 = nC;
					nSince++; if( nC < nBest ) { nBest = nC; nSince = 0; foreach( LJ a in Lists ) BestP[a] = Tuple.Create( a.P, a.K ); }
					if( nC == 0 ) break; if( bSay && nRound % 20 == 19 ) Console.WriteLine( "      {0}: round {1}, {2} circles, best {3}, {4} lists made anew, {5:0} s", sTex, nRound + 1, nC, nBest, nRemade, Clock.Elapsed.TotalSeconds );
					Func<int, int> RankOf = i => { int p; return Rank[Par.TryGetValue( i, out p ) ? -1L - p : i]; };
					foreach( LJ a in Lists.OrderBy( q => Rng.Next() ) ) {
						bool bGoes = false; int nLast = -1; foreach( int k in a.K ) { int r = RankOf( a.T[k] ); if( r < nLast ) { bGoes = true; break; } nLast = r; } if( !bGoes ) continue;
						// (first with the cut triangles held to the order, then with it as a wish)
						string sSay; List<int[]> P = _SolveUnits( a, Par, Cu, 60, Rng.Next( 100000 ), out sSay, k => RankOf( a.T[k] ), k => a.T[k] >= 0 && Par.ContainsKey( a.T[k] ) ? RankOf( a.T[k] ) : -1 ); if( P == null && nRound % 2 == 1 ) P = _SolveUnits( a, Par, Cu, 400, Rng.Next( 100000 ), out sSay, k => RankOf( a.T[k] ) ); if( P == null ) continue;
						nRemade++; _Take( a, P );
					}
				}
				foreach( LJ a in Lists ) { a.P = BestP[a].Item1; a.K = BestP[a].Item2; }
				// (the lists of a material laid together by the order, as far as the charts let them)
				{ int nNow; _Rank( x, ByVols(), Par, null, Rng, out nNow ); if( nNow == 0 && nC0 == 0 ) continue; }		// (they agree already)
				int nV0 = -1, nV = 0, nVBest = int.MaxValue; var BestM = new Dictionary<Mat, int[]>(); int nLeft = 0; Rank = _Rank( x, ByLists(), Par, null, Rng, out nC );
				for( int nRound = 0; nRound < nRounds; nRound++ ) {
					nLeft = 0;
					foreach( Mat m in Ms ) {
						var KeepM = m.M; int nF = m.Forced, nB = m.BackForced; Page KeepE = m.End; var KeepH = m.Hot; int[] KeepP = m.Prio; var KeepW = m.Wish.ToList(); var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList();
						m.Prio = Enumerable.Range( 0, m.Tris ).Select( i => { int p, r; return Rank.TryGetValue( Par.TryGetValue( m.First + i, out p ) ? -1L - p : m.First + i, out r ) ? r : i; } ).ToArray(); m.Wish.Clear();
						bool b = m.Run() && m.Forced + m.BackForced <= nF + nB; if( b ) { Lk.Put( m ); b = Lk.Off( m.Vol, m.Of, null ) <= OffOf[m.Vol]; }
						if( !b ) { nLeft++; m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.End = KeepE; m.Hot = KeepH; m.Prio = KeepP; m.Wish = KeepW; for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } Lk.Put( m ); } else OffOf[m.Vol] = Lk.Off( m.Vol, m.Of, null );
					}
					Rank = _Rank( x, ByVols(), Par, Rank, Rng, out nV ); if( nV0 < 0 ) nV0 = nV; if( nV == 0 ) break;
				}
				if( bSay || nC > 0 || nV > 0 ) Console.WriteLine( "    {0}: {1} volumes; circles by the lists {2} -> {3} ({4} lists made anew), by the volumes {5} -> {6} ({7} materials not laid by it)", sTex, Ms.Count, nC0, nC, nRemade, nV0, nV, nLeft );
				m_nCirc[0] += nC; m_nCirc[1] += nV;
			}
			Console.WriteLine( "{0}: one order of the world's triangles: {1} circles by the lists, {2} by the volumes", sWorld, m_nCirc[0], m_nCirc[1] ); m_nCirc = new int[2];
		}
		static int[] m_nCirc = new int[2];

		// The average position pasm keeps of a material is a sum in floats over its lists' corners, list after list, triangle after triangle as they came: its last
		// bits hang on the order.  How far (in steps of a float) the lists' orders are from retail's...
		static int _SumOff( XbMesh Mesh, XbMaterial Mt, Func<XbCluster, List<int[]>> OrderOf, out bool bBox ) {
			float fX = 0, fY = 0, fZ = 0; int n = 0; Vec3 Min = new Vec3( float.MaxValue, float.MaxValue, float.MaxValue ), Max = new Vec3( float.MinValue, float.MinValue, float.MinValue ); bBox = false;
			foreach( XbCluster c in Mt.Clusters ) { List<int[]> P = OrderOf( c ); if( P == null ) return -1; foreach( int[] f in P ) foreach( int i in f ) { Vec3 p = Decompile._VPos( Mesh, c.VB, i ); fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); n++; Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z ); Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z ); } }
			Vec3 A = Mt.AveragePos; float fInv = (float)(1f / (float)n);
			bBox = A.X == (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)) && A.Y == (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)) && A.Z == (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f));
			if( bBox ) return 0;
			Func<float, float, int> D = ( a, b ) => { int p = FBits.Of( a ), q = FBits.Of( b ); if( p < 0 ) p = int.MinValue - p; if( q < 0 ) q = int.MinValue - q; return (int)Math.Min( 1000L, Math.Abs( (long)p - q ) ); };
			return D( (float)(fX * fInv), A.X ) + D( (float)(fY * fInv), A.Y ) + D( (float)(fZ * fInv), A.Z );
		}
		class Alt { public Dictionary<LJ, Tuple<List<int[]>, List<int>>> L = new Dictionary<LJ, Tuple<List<int[]>, List<int>>>(); public Dictionary<Mat, List<int>> M = new Dictionary<Mat, List<int>>(); }
		static Alt _AltOf( IEnumerable<LJ> Ls, List<Mat> Ms ) { var A = new Alt(); foreach( LJ a in Ls ) A.L[a] = Tuple.Create( a.P, a.K ); foreach( Mat m in Ms ) A.M[m] = m.M; return A; }
		// A material's corners in the source's order under one of its alternatives, as the segment's average takes them...
		static float[] _AltCorners( World x, Mat m, Alt A ) {
			ApeSegment sg = x.F.Segments[m.Seg]; ApeMaterial Mt = sg.Materials[m.Mtl]; int[] anTurn = new int[m.Tris]; var Out = new List<float>();
			if( !m.Two ) foreach( LJ a in m.Mine ) { var q = A.L.ContainsKey( a ) ? A.L[a] : Tuple.Create( a.P, a.K ); for( int p = 0; p < q.Item2.Count; p++ ) { int n = a.T[q.Item2[p]] - m.First; if( n >= 0 && n < m.Tris ) anTurn[n] = Math.Max( 0, Array.IndexOf( a.L.In[q.Item2[p]], q.Item1[p][0] ) ); } }
			Action<int, int> Put = ( n, c ) => { Vec3 v = sg.Verts[(int)sg.Indices[(int)Mt.FirstIndex + n * 3 + (anTurn[n] + c) % 3]].Pos; Out.Add( v.X ); Out.Add( v.Y ); Out.Add( v.Z ); };
			foreach( int n in A.M[m] ) { Put( n, 0 ); Put( n, 1 ); Put( n, 2 ); }
			if( m.Two ) foreach( int n in A.M[m] ) { Put( n, 1 ); Put( n, 0 ); Put( n, 2 ); }
			return Out.ToArray();
		}
		static Vec3 s_vLast;
		static bool _Chain3( IEnumerable<float[]> Cs, int nCorners, Vec3 W, out float fOff ) {
			float fX = 0, fY = 0, fZ = 0, fR = IntelSse.Rcp( (float)nCorners ); foreach( float[] c in Cs ) for( int i = 0; i < c.Length; i += 3 ) { fX = (float)(fX + c[i]); fY = (float)(fY + c[i + 1]); fZ = (float)(fZ + c[i + 2]); }
			float a = (float)(fX * fR), b = (float)(fY * fR), d = (float)(fZ * fR); s_vLast = new Vec3( a, b, d ); fOff = Math.Abs( a - W.X ) + Math.Abs( b - W.Y ) + Math.Abs( d - W.Z ); return a == W.X && b == W.Y && d == W.Z;
		}
		// (a material whose own average tells nothing, pasm having kept its box's centre: other orders its lists may have, the cut triangles' own kept)
		static List<Alt> _Others( Mat m, Alt A0, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Links Lk, Dictionary<int, int> OffOf, int nMost, Random Rng ) {
			var Out = new List<Alt>(); var Free = m.Mine.Where( a => a.Strip && a.Right ).ToList(); if( Free.Count == 0 ) return Out; bool bBox; if( _SumOff( Free[0].L.Mesh, Free[0].L.Mesh.Materials[Free[0].L.M.Compiled], c => { LJ q = m.Mine.FirstOrDefault( l => l.L.C == c ); return q == null ? null : q.P; }, out bBox ) != 0 || !bBox ) return Out;
			int nF = m.Forced, nB = m.BackForced; Page E = m.End; var H = m.Hot; int[] Pr = m.Prio; var Had = new HashSet<string>(); Func<List<int>, List<int>> Cut = M => M.Where( n => Par.ContainsKey( m.First + n ) ).ToList(); List<int> C0 = Cut( A0.M[m] );
			for( int nTry = 0; nTry < nMost * 3 && Out.Count < nMost; nTry++ ) {
				foreach( var kv in A0.L ) if( m.Mine.Contains( kv.Key ) ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } m.M = A0.M[m]; bool b = true;
				foreach( LJ a in Free ) {
					if( Free.Count > 1 && Rng.Next( 3 ) == 0 ) continue; int[] At = new int[a.K.Count], Nr = new int[a.K.Count]; int nBy = 4 << Rng.Next( 6 ); for( int z = 0; z < a.K.Count; z++ ) { At[a.K[z]] = z; Nr[a.K[z]] = z * 4 + Rng.Next( nBy ); }
					string s2; s_Open = null; s_bShake = Rng.Next( 4 ) > 0; List<int[]> P = _SolveUnits( a, Par, Cu, 100, Rng.Next(), out s2, k => Nr[k], k => a.T[k] >= 0 && Par.ContainsKey( a.T[k] ) ? At[k] : -1 ); s_bShake = false; s_Open = null; if( P == null ) { b = false; break; } _Take( a, P );
				}
				if( !b ) continue; m.Prio = Pr; m.Forced = nF; m.BackForced = nB; if( !m.Run() || m.Forced + m.BackForced > nF + nB || !Cut( m.M ).SequenceEqual( C0 ) || !_Whole( m, Par ) ) continue; Alt N = _AltOf( m.Mine, new List<Mat> { m } );
				if( !Had.Add( string.Join( ",", m.M ) + "/" + string.Join( ",", m.Mine.SelectMany( a => a.P ).Select( t => t[0] ) ) ) ) continue; Lk.Put( m ); if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) continue; Out.Add( N );
			}
			foreach( var kv in A0.L ) if( m.Mine.Contains( kv.Key ) ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } m.M = A0.M[m]; m.Forced = nF; m.BackForced = nB; m.End = E; m.Hot = H; m.Prio = Pr; Lk.Put( m ); return Out;
		}
		// (each cut triangle's pieces one after the other, nothing between them)
		static bool _Whole( Mat m, Dictionary<int, int> Par ) { var Had = new HashSet<int>(); int nLast = -1; foreach( int n in m.M ) { int p; if( !Par.TryGetValue( m.First + n, out p ) ) { nLast = -1; continue; } if( p != nLast && !Had.Add( p ) ) return false; nLast = p; } return true; }
		static List<Alt> _Mixes( Mat m, List<Alt> From, Dictionary<int, int> Par, Links Lk, Dictionary<int, int> OffOf, int nMost, Random Rng ) {
			var Out = new List<Alt>(); var Was = _AltOf( m.Mine, new List<Mat> { m } ); int nF = m.Forced, nB = m.BackForced; Page E = m.End; var H = m.Hot; int[] Pr = m.Prio; var Had = new HashSet<string>(); Func<List<int>, List<int>> Cut = M => { var L = new List<int>(); foreach( int n in M ) { int p; if( Par.TryGetValue( m.First + n, out p ) ) L.Add( n ); } return L; };
			Action<Alt> Set = A => { foreach( var kv in A.L ) if( m.Mine.Contains( kv.Key ) ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } m.M = A.M[m]; };
			for( int nTry = 0; nTry < nMost * 3 && Out.Count < nMost; nTry++ ) {
				Alt A = From[Rng.Next( From.Count )]; Set( A ); List<int> M0 = m.M, C0 = Cut( M0 ); int[] At = new int[m.Tris]; for( int z = 0; z < M0.Count; z++ ) At[M0[z]] = z * 8; double fBy = 8 * (1 << Rng.Next( 7 ));
				// (whole triangles moved, each list's in its order: a push that runs on along the list)
				foreach( LJ a in m.Mine ) { double fPush = 0; foreach( int k in a.K ) { int n = a.T[k] - m.First; if( n < 0 || n >= m.Tris ) continue; if( Par.ContainsKey( m.First + n ) ) { fPush = 0; continue; } if( Rng.Next( 6 ) == 0 ) fPush = (Rng.NextDouble() - 0.5) * 2 * fBy; At[n] += (int)fPush; } }
				m.Prio = At; m.Forced = nF; m.BackForced = nB; if( !m.Run() || m.Forced + m.BackForced > nF + nB || !Cut( m.M ).SequenceEqual( C0 ) || !_Whole( m, Par ) || !Had.Add( string.Join( ",", m.M ) ) ) continue;
				Lk.Put( m ); if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) continue; Out.Add( new Alt { L = A.L, M = new Dictionary<Mat, List<int>>( A.M ) } ); Out[Out.Count - 1].M[m] = m.M;
			}
			Set( Was ); m.Forced = nF; m.BackForced = nB; m.End = E; m.Hot = H; m.Prio = Pr; Lk.Put( m ); return Out;
		}
		static List<int[]> _UnOrders( KindOrder.UnList u, int nMost, Random Rng ) {
			var Out = new List<int[]>(); var Had = new HashSet<string>(); int N = u.N.Count; if( N < 2 ) return Out; int[] PosOf = new int[N];		// (by the triangle's number in the source)
			for( int z = 0; z < N; z++ ) PosOf[z] = u.N[z];
			for( int nTry = 0; nTry < nMost * 6 && Out.Count < nMost; nTry++ ) {
				var Left = Enumerable.Range( 0, N ).OrderBy( z => PosOf[z] + (Rng.NextDouble() - 0.5) * (1 << (nTry % 9)) ).ToList(); var In = new HashSet<int>(); var Done = new bool[N]; int nN = 0; var O = new List<int>();
				while( Left.Count > 0 ) {
					bool bGot = false;
					for( int q = 0; q < Left.Count && !bGot; q++ ) {
						int z = Left[q]; bool b = true; for( int y = 0; y < N && b; y++ ) if( !Done[y] && u.Packet[y] == u.Packet[z] && u.Order[y] < u.Order[z] ) b = false; if( !b ) continue;
						int n = nN; var New = new List<int>(); foreach( int v in u.V[z] ) { if( u.Known.Contains( v ) || In.Contains( v ) || New.Contains( v ) ) continue; if( n >= u.Own.Length || u.Own[n] != v ) { b = false; break; } n++; New.Add( v ); } if( !b ) continue;
						nN = n; In.UnionWith( New ); Done[z] = true; O.Add( u.N[z] ); Left.RemoveAt( q ); bGot = true;
					}
					if( !bGot ) break;
				}
				if( Left.Count == 0 && Had.Add( string.Join( ",", O ) ) ) Out.Add( O.ToArray() );
			}
			return Out;
		}
		// The segments': of the orders each material may have, one of each taken together so that the segment's sum comes out too...
		static void _Segs( World x, List<Mat> All, List<LJ> Ls, Links Lk, Dictionary<string, List<Alt>> Alts, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Dictionary<int, int> OffOf, Random Rng, string sWorld, bool bSay ) {
			var Kong = KindOrder.KongOrder( x.F ); int nAll = 0, nBox = 0, nWas = 0, nPut = 0, nHopeless = 0; float f; var Un = new Dictionary<ApeMaterial, KindOrder.UnList>(); foreach( var u in KindOrder.UndrawnLists( x.F, x.W ) ) Un[u.A.M] = u;
			// (one segment: 0 right or its box's centre, 1 put right, 2 left)
			var fWaysOf = new Dictionary<int, double>(); double fLeast = 0; Func<float, double> UlpOf = v => Math.Pow( 2, Math.Floor( Math.Log( Math.Max( 1e-3, Math.Abs( v ) ), 2 ) ) - 23 );
			Func<IGrouping<int, Mat>, int, bool, int> One = ( g, nMost, bTell ) => {
				fLeast = 0;
				if( g.All( m => m.Mine.Count == 0 ) ) return 0; ApeSegment sg = x.F.Segments[g.Key]; Vec3 W = g.First( m => m.Mine.Count > 0 ).Mine[0].L.Mesh.Segs[0].Sphere.Pos; nAll++;
				var Seq = new List<List<float[]>>(); var AltsOf = new List<List<Alt>>(); var MatOf = new List<Mat>(); int nC = 0; var UnOf = new List<Tuple<ApeMaterial, List<int[]>>>();
				foreach( ApeMaterial am in Kong[sg] ) {
					UnOf.Add( null );
					Mat m = g.FirstOrDefault( q => sg.Materials[q.Mtl] == am );
					if( m == null ) { var L = new List<float>(); foreach( float[] p in _SegCorners( sg, new List<ApeMaterial> { am }, z => sg.Indices.GetRange( (int)z.FirstIndex, (int)z.NumIndices ) ) ) L.AddRange( p ); Seq.Add( new List<float[]> { L.ToArray() } ); AltsOf.Add( null );
						// (an undrawn one: the orders its vertices' numbers and its collision packets let it have)
						KindOrder.UnList u; if( am.Layers[0].TwoSided == 0 && Un.TryGetValue( am, out u ) && u.N.Count == am.NumIndices / 3 && L.Count == u.N.Count * 9 ) { var Os = _UnOrders( u, 400, Rng ); UnOf[UnOf.Count - 1] = Tuple.Create( am, new List<int[]> { Enumerable.Range( 0, u.N.Count ).ToArray() }.Concat( Os ).ToList() ); foreach( int[] o in Os ) Seq[Seq.Count - 1].Add( o.SelectMany( n => L.GetRange( n * 9, 9 ) ).ToArray() ); }
					}
					else {
						List<Alt> A = null; if( m.Mine.Count > 0 ) Alts.TryGetValue( m.Mine[0].L.M.Vol + "." + m.Mine[0].L.M.Compiled, out A ); { Func<List<int>, List<int>> Cut = M => M.Where( n => Par.ContainsKey( m.First + n ) ).ToList(); List<int> C0 = Cut( m.M ); var Now = _AltOf( m.Mine, new List<Mat> { m } );
							// (only those with the cut triangles in the order they have now: another goes with other volumes' orders)
							Func<Alt, bool> Fits = q => { var Kp = m.M; m.M = q.M[m]; bool bW = _Whole( m, Par ); m.M = Kp; return bW; }; A = new List<Alt> { Now }.Concat( A == null ? new List<Alt>() : A.Where( q => q.M.ContainsKey( m ) && Cut( q.M[m] ).SequenceEqual( C0 ) && Fits( q ) ) ).ToList(); }
						Seq.Add( A.Select( q => _AltCorners( x, m, q ) ).ToList() ); AltsOf.Add( A );
					}
					MatOf.Add( m ); nC += Seq[Seq.Count - 1][0].Length / 3;
				}
				if( _Chain3( Seq.Select( q => q[0] ), nC, W, out f ) ) return 0; if( f > 0.01f ) { nBox++; return 0; }
				// (and how a material's two lists lie among each other: no average of its own tells, only this one; the cut triangles keep their order, the charts their places)
				for( int i = 0; i < Seq.Count; i++ ) if( AltsOf[i] != null && AltsOf[i].Count == 1 && !MatOf[i].Two ) { var More = _Others( MatOf[i], AltsOf[i][0], Par, Cu, Lk, OffOf, bTell || nMost > 100000 ? 40 : 6, Rng ); AltsOf[i] = AltsOf[i].Concat( More ).ToList(); foreach( Alt q in More ) Seq[i].Add( _AltCorners( x, MatOf[i], q ) ); }
				for( int i = 0; i < Seq.Count; i++ ) if( AltsOf[i] != null && MatOf[i].Mine.Count > 1 && !MatOf[i].Two ) { var More = _Mixes( MatOf[i], AltsOf[i], Par, Lk, OffOf, bTell || nMost > 100000 ? 60 : 20, Rng ); AltsOf[i] = AltsOf[i].Concat( More ).ToList(); foreach( Alt q in More ) Seq[i].Add( _AltCorners( x, MatOf[i], q ) ); }
				nWas++; var Seen = new[] { new SortedDictionary<long, int>(), new SortedDictionary<long, int>(), new SortedDictionary<long, int>() }; bool bDone = false; int nTried = 0, nHits = 0; double fWays = 1; foreach( var q in Seq ) fWays *= q.Count;
				fLeast = double.MaxValue; fWaysOf[g.Key] = fWays;
				if( fWays <= 1 ) { Vec3 V1; _Chain3( Seq.Select( q => q[0] ), nC, W, out f ); V1 = s_vLast; fLeast = Math.Abs( (double)V1.X - W.X ) / UlpOf( W.X ) + Math.Abs( (double)V1.Y - W.Y ) / UlpOf( W.Y ) + Math.Abs( (double)V1.Z - W.Z ) / UlpOf( W.Z ); } nMost = (int)Math.Min( nMost, 4 * fWays + 10 );
				int[] anCur = null; double fDCur = 0; int[] Many = Enumerable.Range( 0, Seq.Count ).Where( i => Seq[i].Count > 1 ).ToArray(); Func<float, double> Ulp = v => Math.Pow( 2, Math.Floor( Math.Log( Math.Max( 1e-3, Math.Abs( v ) ), 2 ) ) - 23 );
				for( ; nTried < nMost && fWays > 1 && !bDone; nTried++ ) {
					// (one or two of the materials' orders changed at a time, and near retail's sum kept)
					int[] an = anCur == null || nTried % 5000 == 0 ? Seq.Select( q => q.Count == 1 ? 0 : Rng.Next( q.Count ) ).ToArray() : (int[])anCur.Clone(); if( anCur != null && nTried % 5000 != 0 ) for( int c = 1 + Rng.Next( 3 ); c > 0; c-- ) { int i = Many[Rng.Next( Many.Length )]; an[i] = Rng.Next( Seq[i].Count ); }
					bool bHit = _Chain3( Seq.Select( ( q, i ) => q[an[i]] ), nC, W, out f ); { double fD = Math.Abs( (double)s_vLast.X - W.X ) / Ulp( W.X ) + Math.Abs( (double)s_vLast.Y - W.Y ) / Ulp( W.Y ) + Math.Abs( (double)s_vLast.Z - W.Z ) / Ulp( W.Z ); if( anCur == null || nTried % 5000 == 0 || fD < fDCur - (1 + nTried / 5000 % 4 * 3) * Math.Log( Math.Max( 1e-9, Rng.NextDouble() ) ) ) { anCur = an; fDCur = fD; } if( fD < fLeast ) fLeast = fD; } if( bTell && nTried < 100000 ) for( int e = 0; e < 3; e++ ) { float v = e == 0 ? s_vLast.X : e == 1 ? s_vLast.Y : s_vLast.Z, t = e == 0 ? W.X : e == 1 ? W.Y : W.Z; long n = (long)FBits.Of( v ) - FBits.Of( t ); int h; Seen[e].TryGetValue( n, out h ); Seen[e][n] = h + 1; } if( !bHit ) continue;
					nHits++; var Was = _AltOf( g.SelectMany( m => m.Mine ).Distinct(), g.ToList() );
					for( int i = 0; i < an.Length; i++ ) if( UnOf[i] != null && an[i] > 0 ) { ApeMaterial am = UnOf[i].Item1; uint[] v = sg.Indices.GetRange( (int)am.FirstIndex, (int)am.NumIndices ).ToArray(); int[] o = UnOf[i].Item2[an[i]]; for( int n = 0; n < o.Length; n++ ) for( int c = 0; c < 3; c++ ) sg.Indices[(int)am.FirstIndex + n * 3 + c] = v[o[n] * 3 + c]; }
					for( int i = 0; i < an.Length; i++ ) if( AltsOf[i] != null ) { foreach( var kv in AltsOf[i][an[i]].L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } MatOf[i].M = AltsOf[i][an[i]].M[MatOf[i]]; Lk.Put( MatOf[i] ); }
					bDone = Lk.Off( g.First().Vol, g.First().Of, null ) <= OffOf[g.First().Vol];
					if( !bDone ) { foreach( var kv in Was.L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var kv in Was.M ) { kv.Key.M = kv.Value; Lk.Put( kv.Key ); } }
				}
				if( bTell && !bDone && Seq.Count < 40 ) {
					// (is it the materials' order? each one tried at every place)
					Console.WriteLine( "      materials: {0}", string.Join( " ", Kong[sg].Select( ( am, i ) => i + ":" + am.Layers[0].Texnames[0] + "(" + am.NumIndices / 3 + (MatOf[i] == null ? "u" : "") + (am.Layers[0].TwoSided != 0 ? "2" : "") + ")x" + Seq[i].Count ) ) );
					var Hits = new Dictionary<string, int>(); for( int n = 0; n < 60000; n++ ) { var O = Enumerable.Range( 0, Seq.Count ).ToList(); int a = Rng.Next( O.Count ), b = Rng.Next( O.Count ); int t = O[a]; O.RemoveAt( a ); O.Insert( b, t ); if( _Chain3( O.Select( i => Seq[i][Rng.Next( Seq[i].Count )] ), nC, W, out f ) ) { string k = t + " to place " + b; int h; Hits.TryGetValue( k, out h ); Hits[k] = h + 1; } } Console.WriteLine( "      one material elsewhere: {0}", Hits.Count == 0 ? "never right" : string.Join( ", ", Hits.OrderByDescending( h => h.Value ).Take( 8 ).Select( h => h.Key + " x" + h.Value ) ) );
				}
				if( bTell && !bDone ) for( int e = 0; e < 3; e++ ) Console.WriteLine( "      {0}: steps from retail's: {1}", "xyz"[e], string.Join( " ", Seen[e].Take( 14 ).Select( q => q.Key + ":" + q.Value ) ) );
				if( bDone ) nPut++; if( bTell ) Console.WriteLine( "    segment of volume {0}: {1} ({2:0} ways, {3} tried, {4} met the sum)", g.First().Vol, bDone ? "put right" : "left", fWays, nTried, nHits );
				if( bDone ) fLeast = 0; return bDone ? 1 : 2;
			};
			var DOf = new Dictionary<int, double>(); var Gs = All.GroupBy( m => m.Seg ).ToList(); var Bad = new List<IGrouping<int, Mat>>(); foreach( var g in Gs ) { if( One( g, s_nSegTries, bSay ) == 2 ) Bad.Add( g ); DOf[g.Key] = fLeast; } int nAll1 = nAll, nBox1 = nBox, nWas1 = nWas;
			// (where the cut triangles' own order must be another: a list of the segment made anew without it, the lists of the other volumes made to follow, and
			// every segment the kind lies in right again)
			var Clock = System.Diagnostics.Stopwatch.StartNew(); var Dist = new Dictionary<string, int>(); int nAsked = 0, nFollowed = 0, nHit = 0, nShown = int.MaxValue; bool bBigs = false; var ByC = Ls.ToDictionary( a => a.L.C, a => a );
			while( Bad.Count > 0 && Clock.Elapsed.TotalSeconds < s_nSegSecs ) {
				// (those with ways enough come right by themselves at the end: the others first)
				double fW; Func<IGrouping<int, Mat>, bool> Big = h => fWaysOf.TryGetValue( h.Key, out fW ) && fW > 1e9; var Small = Bad.Where( h => !Big( h ) ).ToList();
				if( Small.Count == 0 && !bBigs ) { bBigs = true; foreach( var h in Gs.Where( h => Big( h ) ) ) { One( h, s_nSegTries, false ); DOf[h.Key] = fLeast; } Bad = Gs.Where( h => DOf[h.Key] > 0 ).ToList(); if( bSay ) Console.WriteLine( "      the small ones right, {0} left of the others, {1:0} s", Bad.Count, Clock.Elapsed.TotalSeconds ); continue; }
				if( Small.Count > 0 ) bBigs = false;
				var g = Small.Count > 0 ? Small[Rng.Next( Small.Count )] : Bad[Rng.Next( Bad.Count )]; var Cand = g.Where( q => !q.Two && q.Mine.Any( a => a.Strip && a.Right && a.T.Any( i => Par.ContainsKey( i ) ) ) ).ToList(); if( Cand.Count == 0 ) { Bad.Remove( g ); nHopeless++; continue; }
				Mat m = Cand[Rng.Next( Cand.Count )]; string sKind = KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ); var Ms = All.Where( q => KindOrder.FullKey( x.F.Segments[q.Seg].Materials[q.Mtl] ) == sKind ).ToList(); var Segs = Ms.Select( q => q.Seg ).Distinct().ToList(); var Touch = All.Where( q => Segs.Contains( q.Seg ) ).ToList();
				var WasL = Touch.SelectMany( q => q.Mine ).Distinct().ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); var WasM = Touch.Select( q => new { q, q.M, q.Forced, q.BackForced, q.End, q.Hot, q.Prio } ).ToList(); var WasI = Segs.ToDictionary( q => q, q => x.F.Segments[q].Indices.ToList() ); var WasA = Alts.ToDictionary( kv => kv.Key, kv => kv.Value );
				bool b = true; bool bB; var Fixed = m.Mine.Where( a => a.Strip && a.Right ).ToList(); nAsked++;
				foreach( LJ a in Fixed ) { int[] Nr = new int[a.K.Count]; int nBy = 4 << Rng.Next( 7 ); for( int z = 0; z < a.K.Count; z++ ) Nr[a.K[z]] = z * 4 + Rng.Next( nBy ); string s2; s_Open = null; s_bShake = Rng.Next( 4 ) > 0; List<int[]> P = _SolveUnits( a, Par, Cu, 100, Rng.Next(), out s2, k => Nr[k] ); s_bShake = false; s_Open = null; if( P == null ) { b = false; break; } _Take( a, P ); }
				if( b ) b = _SumOff( Fixed[0].L.Mesh, Fixed[0].L.Mesh.Materials[Fixed[0].L.M.Compiled], c => ByC[c].P, out bB ) == 0;
				string sWhy = b ? "" : "list"; if( b == false && sWhy == "" ) sWhy = "average";
				if( b ) { int nF = m.Forced + m.BackForced; b = m.Run() && m.Forced + m.BackForced <= nF; Lk.Put( m ); if( b ) b = Lk.Off( m.Vol, m.Of, null ) <= OffOf[m.Vol]; }
				if( !b && sWhy == "" ) sWhy = "charts";
				if( b ) b = _Follow( x, Ms, Fixed, Lk, Par, Cu, OffOf, Rng, ByC ) && Ms.Where( q => q.Mine.Count > 0 && !q.Two ).All( q => { bool b2; LJ a0 = q.Mine[0]; return _SumOff( a0.L.Mesh, a0.L.Mesh.Materials[a0.L.M.Compiled], c => ByC[c].P, out b2 ) == 0; } );
				if( !b && sWhy == "" ) sWhy = "followers";
				if( b ) {
					// (all the volumes laid by one order that has every list's in it, else as chance has it: how a volume's two lists lie among each other is free but for the charts)
					int nC; var Chains = Ms.SelectMany( q => q.Mine ).Distinct().Select( a => a.K.Select( k => a.T[k] ).Where( i => i >= 0 && !x.T[i].Back ).ToList() ).ToList(); int nC1; var R0 = _Rank( x, WasM.Where( q => Ms.Contains( q.q ) ).Select( q => q.M.Select( n => q.q.First + n ).ToList() ), Par, null, Rng, out nC1 ); _Rank( x, Chains, Par, null, Rng, out nC ); var Was0 = new Dictionary<long, int>(); int nBy = 1 << Rng.Next( 11 );
					// (as they lie now but for this volume's triangles: what need not move elsewhere stays)
					var Own = new HashSet<long>( m.Mine.SelectMany( a => a.T ).Where( i => i >= 0 ).Select( i => { int p; return Par.TryGetValue( i, out p ) ? -1L - p : (long)i; } ) ); foreach( var kv in R0 ) Was0[kv.Key] = kv.Value * 4 + (Own.Contains( kv.Key ) ? Rng.Next( nBy * 4 ) - nBy * 2 : 0); if( Rng.Next( 3 ) == 0 ) { int nPush = Rng.Next( 4 * R0.Count + 1 ); var L0 = new HashSet<long>( Fixed[0].K.Select( k => { int i = Fixed[0].T[k], p; return Par.TryGetValue( i, out p ) ? -1L - p : (long)i; } ) ); foreach( long k in Was0.Keys.ToList() ) if( L0.Contains( k ) ) Was0[k] += nPush - 2 * R0.Count; }
					for( int nR = 0; nR < 4 && nC == 0; nR++ ) {
						var Rank = _Rank( x, Chains.Concat( nR == 0 ? new List<List<int>>() : new List<List<int>> { m.M.Select( n => m.First + n ).ToList() } ), Par, Was0, Rng, out nC ); if( nC > 0 ) break;
						foreach( Mat q in Ms.Where( q => !q.Two ) ) { int nF = q.Forced + q.BackForced; q.Prio = Enumerable.Range( 0, q.Tris ).Select( i => { int p, r; return Rank.TryGetValue( Par.TryGetValue( q.First + i, out p ) ? -1L - p : q.First + i, out r ) ? r : i; } ).ToArray(); if( !q.Run() || q.Forced + q.BackForced > nF ) b = false; Lk.Put( q ); if( b && Lk.Off( q.Vol, q.Of, null ) > OffOf[q.Vol] ) b = false; if( !b ) break; }
						if( !b ) break; _Rank( x, Ms.Select( q => q.M.Select( n => q.First + n ).ToList() ), Par, null, Rng, out nC ); if( nC == 0 ) break; nC = 0;
					}
					_Rank( x, Ms.Select( q => q.M.Select( n => q.First + n ).ToList() ), Par, null, Rng, out nC ); b = b && nC == 0;
				}
				if( !b && sWhy == "" ) sWhy = "volumes"; if( !b ) { string sD = m.Vol + ": " + m.Mtl + " no: " + sWhy; int h; Dist.TryGetValue( sD, out h ); Dist[sD] = h + 1; }
				if( !b ) { string sD = m.Vol + ": " + m.Mtl + " no: " + sWhy; int h; Dist.TryGetValue( sD, out h ); Dist[sD] = h + 1; }
				if( b ) {
					// (all the segments the kind lies in measured again, the small ones first: kept where together they come nearer)
					nFollowed++; foreach( var q in Ms.Where( q => q.Mine.Count > 0 ) ) Alts.Remove( q.Mine[0].L.M.Vol + "." + q.Mine[0].L.M.Compiled ); var Moved = new HashSet<int>( WasM.Where( q => !q.M.SequenceEqual( q.q.M ) || q.q.Mine.Any( a => !ReferenceEquals( WasL[a].Item1, a.P ) && !WasL[a].Item1.Zip( a.P, ( t, u ) => t.SequenceEqual( u ) ).All( z => z ) ) ).Select( q => q.q.Seg ) ); var Look = Gs.Where( h => Moved.Contains( h.Key ) && (h.Key == g.Key || !Big( h )) ).OrderBy( h => h.Count() ).ToList(); double fOld = Look.Sum( h => DOf[h.Key] ), fNew = 0, fMay = fOld - 1.5 * Math.Log( Math.Max( 1e-9, Rng.NextDouble() ) ); var New = new Dictionary<int, double>();
					foreach( var h in Look ) { One( h, h.Count() > 5 ? 20000 : 3000, false ); New[h.Key] = fLeast; fNew += fLeast; if( fNew > fMay ) { b = false; break; } }
					if( b ) { foreach( var kv in New ) DOf[kv.Key] = kv.Value; foreach( var h in Gs.Where( h => Moved.Contains( h.Key ) && !Look.Contains( h ) ) ) DOf[h.Key] = 1; Bad = Gs.Where( h => DOf[h.Key] > 0 ).ToList(); if( fNew < fOld ) nHit++; if( bSay && fNew < fOld && Bad.Count( h => !Big( h ) ) < nShown ) { nShown = Bad.Count( h => !Big( h ) ); Console.WriteLine( "      {0} segments left ({1}), {2:0} s", Bad.Count, string.Join( " ", Bad.Where( h => !Big( h ) ).Select( h => h.First().Vol + ":" + DOf[h.Key].ToString( "0" ) ) ), Clock.Elapsed.TotalSeconds ); } continue; }
				}
				foreach( var kv in WasL ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var q in WasM ) { q.q.M = q.M; q.q.Forced = q.Forced; q.q.BackForced = q.BackForced; q.q.End = q.End; q.q.Hot = q.Hot; q.q.Prio = q.Prio; Lk.Put( q.q ); } foreach( var kv in WasI ) { x.F.Segments[kv.Key].Indices.Clear(); x.F.Segments[kv.Key].Indices.AddRange( kv.Value ); } Alts.Clear(); foreach( var kv in WasA ) Alts[kv.Key] = kv.Value;
			}
			if( bSay ) foreach( var q in Dist.OrderBy( q => q.Key ) ) Console.WriteLine( "      volume {0} x{1}", q.Key, q.Value );
			if( nAsked > 0 ) Console.WriteLine( "{0}: segments with another order of the cut triangles: {1} asked, {2} followed by the other volumes, {3} came nearer; {4} segments left", sWorld, nAsked, nFollowed, nHit, Bad.Count + nHopeless );
			nAll = nAll1; nBox = nBox1; nWas = nWas1; nPut = nWas1 - Bad.Count - nHopeless;
			Console.WriteLine( "{0}: segments' average positions: {1} volumes ({2} with the box's centre), {3} not retail's, {4} put right", sWorld, nAll, nBox, nWas, nPut );
		}
		// The lists of a kind made to follow some of them, whose order stands: each that goes against it made anew by it, its own average and the charts kept.
		// False: they cannot, and all is as it was...
		static Dictionary<string, int> WhyF = new Dictionary<string, int>();
		static bool _Follow( World x, List<Mat> Ms, List<LJ> Fixed, Links Lk, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Dictionary<int, int> OffOf, Random Rng, Dictionary<XbCluster, LJ> ByC ) {
			var Lists = Ms.SelectMany( m => m.Mine ).Distinct().ToList(); var Was = Lists.ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); var MWas = Ms.Select( m => new { m, m.M, m.Forced, m.BackForced, m.End, m.Hot } ).ToList(); bool bOk = false; bool bB;
			for( int nRound = 0; nRound < 12 && !bOk; nRound++ ) {
				int nC; var Rank = _Rank( x, Fixed.Concat( Lists.Where( a => !Fixed.Contains( a ) ).OrderBy( a => Rng.Next() ) ).Select( a => a.K.Select( k => a.T[k] ).Where( i => i >= 0 && !x.T[i].Back ).ToList() ), Par, null, Rng, out nC ); if( nC == 0 ) { bOk = true; break; }
				// (the fixed ones' order first, the others' between)
				var RankF = _Rank( x, Fixed.Select( a => a.K.Select( k => a.T[k] ).Where( i => i >= 0 && !x.T[i].Back ).ToList() ), Par, null, Rng, out nC );
				foreach( LJ a in Lists.Where( q => !Fixed.Contains( q ) && q.Strip && !q.Two && q.Right ) ) {
					// (what the fixed lists share with it in their order, on the places those have here)
					var Sh = new List<int>(); foreach( int k in a.K ) { int p; if( a.T[k] >= 0 && Par.TryGetValue( a.T[k], out p ) && RankF.ContainsKey( -1L - p ) ) Sh.Add( k ); } bool bGoes = false; int nLast = -1; foreach( int k in Sh ) { int r = RankF[-1L - Par[a.T[k]]]; if( r < nLast ) bGoes = true; nLast = Math.Max( nLast, r ); } if( !bGoes ) continue;
					var To = Sh.Select( ( k, z ) => new { k, z } ).OrderBy( q => RankF[-1L - Par[a.T[q.k]]] ).ThenBy( q => q.z ).Select( q => q.k ).ToList(); var Set = new HashSet<int>( Sh ); int nS = 0; int[] At = new int[a.K.Count]; for( int z = 0; z < a.K.Count; z++ ) At[Set.Contains( a.K[z] ) ? To[nS++] : a.K[z]] = z;
					string sSay; var HardAt = new Dictionary<int, int>(); foreach( int k in To ) if( !HardAt.ContainsKey( k ) ) HardAt[k] = RankF[-1L - Par[a.T[k]]];
					List<int[]> P = _SolveUnits( a, Par, Cu, a.L.C.Strips.Count == 0 ? 2000 : 200, Rng.Next( 100000 ), out sSay, k => At[k], k => { int h; return HardAt.TryGetValue( k, out h ) ? h : -1; } ); if( P != null ) _Take( a, P );
				}
			}
			string sF = bOk ? "" : "circles";
			// (one of them may lose its own average for it: that is looked for again when its turn comes)
			int nBroke = 0;
			if( bOk ) foreach( var g in Lists.Where( a => !Fixed.Contains( a ) && !ReferenceEquals( a.P, Was[a].Item1 ) ).GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ) ) { LJ a0 = g.First(); if( _SumOff( a0.L.Mesh, a0.L.Mesh.Materials[a0.L.M.Compiled], c => ByC[c].P, out bB ) != 0 && ++nBroke > 1 ) bOk = false; if( !bOk && sF == "" ) sF = "averages"; }
			if( bOk ) foreach( Mat m in Ms ) { int nF = m.Forced + m.BackForced; if( !m.Run() || m.Forced + m.BackForced > nF ) bOk = false; Lk.Put( m ); }
			if( bOk ) foreach( int v in Ms.Select( m => m.Vol ).Distinct() ) if( Lk.Off( v, Ms.First( m => m.Vol == v ).Of, null ) > OffOf[v] ) bOk = false;
			if( !bOk ) { if( sF == "" ) sF = "charts"; if( sF == "circles" ) { int nC; var Rk = _Rank( x, Fixed.Concat( Lists.Where( a => !Fixed.Contains( a ) ) ).Select( a => a.K.Select( k => a.T[k] ).Where( i => i >= 0 && !x.T[i].Back ).ToList() ), Par, null, Rng, out nC ); foreach( LJ a in Lists.Where( q => !Fixed.Contains( q ) ) ) { int nL = -1, nB = 0; foreach( int k in a.K ) { int p, r; if( a.T[k] < 0 || !Rk.TryGetValue( Par.TryGetValue( a.T[k], out p ) ? -1L - p : a.T[k], out r ) ) continue; if( r < nL ) nB++; else nL = r; } if( nB > 0 ) sF += " " + a.Key + (a.Strip ? "" : " (fixed)"); } } int h; WhyF.TryGetValue( sF, out h ); WhyF[sF] = h + 1; }
			if( !bOk ) { foreach( var kv in Was ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var q in MWas ) { q.m.M = q.M; q.m.Forced = q.Forced; q.m.BackForced = q.BackForced; q.m.End = q.End; q.m.Hot = q.Hot; Lk.Put( q.m ); } }
			return bOk;
		}
		static bool s_bAsIs;		// (-asis: a material's two lists lie into each other as they do now, where the charts let them)
		static HashSet<string> s_AltsOf;		// (-altsof <vol.material,...>: only these may take another order for a segment's average)
		static int s_nAlts = 1, s_nSegTries = 1500000, s_nSegSecs = 60;
		static void _Sums( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, int nMax, string sWorld, bool bSay ) {
			var Par = _ParentOf( sFile, Ls ); var Cu = _Cuts( x, Ls, sFile, Par, sWorld, false ); var Rng = new Random( 3 + s_nSums % 1009 ); var ByC = Ls.ToDictionary( a => a.L.C ); int nAll = 0, nBox = 0, nWrong = 0, nPut = 0, nFixed = 0; long nTotal = 0;
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			// (the volumes whose segment's average is a sum, and not retail's yet)
			var Alts = new Dictionary<string, List<Alt>>(); var SegSay = new Dictionary<int, bool>(); var KongA = KindOrder.KongOrder( x.F );
			Func<int, bool> SegWants = v => { bool b; if( SegSay.TryGetValue( v, out b ) ) return b; var L = new List<float[]>(); int nC = 0; float f; Mat m0 = All.First( m => m.Vol == v && m.Mine.Count > 0 ); ApeSegment sg = x.F.Segments[m0.Seg];
				foreach( ApeMaterial am in KongA[sg] ) { Mat m = All.FirstOrDefault( q => q.Seg == m0.Seg && sg.Materials[q.Mtl] == am ); float[] c = m != null ? _AltCorners( x, m, _AltOf( m.Mine, new List<Mat> { m } ) ) : _SegCorners( sg, new List<ApeMaterial> { am }, z => sg.Indices.GetRange( (int)z.FirstIndex, (int)z.NumIndices ) ).SelectMany( p => p ).ToArray(); L.Add( c ); nC += c.Length / 3; }
				bool bIs = _Chain3( L, nC, m0.Mine[0].L.Mesh.Segs[0].Sphere.Pos, out f ); return SegSay[v] = f <= 0.01f; };
			// (two cut triangles that stand together in another list too keep their order: that list says it as well)
			var InLs = new Dictionary<int, HashSet<LJ>>(); foreach( LJ a in Ls ) foreach( int i in a.T ) { int p; if( i < 0 || !Par.TryGetValue( i, out p ) ) continue; HashSet<LJ> h; if( !InLs.TryGetValue( p, out h ) ) InLs[p] = h = new HashSet<LJ>(); h.Add( a ); }
			Func<LJ, int, int, bool> Both = ( a, p, q ) => { foreach( LJ b in InLs[p] ) if( b != a && InLs[q].Contains( b ) ) return true; return false; };
			foreach( var g in Ls.GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ) ) {
				LJ a0 = g.First(); XbMesh Mesh = a0.L.Mesh; XbMaterial Mt = Mesh.Materials[a0.L.M.Compiled]; if( Mt.Clusters.Any( c => !ByC.ContainsKey( c ) ) ) continue;
				bool bBox; Func<XbCluster, List<int[]>> Now = c => ByC[c].P; int nOff = _SumOff( Mesh, Mt, Now, out bBox ); nAll++; if( bBox ) nBox++; var Mine = new List<Alt>(); Alts[g.Key] = Mine; var Ms = All.Where( m => m.Mine.Any( a => g.Contains( a ) ) ).ToList(); if( nOff == 0 ) { Mine.Add( _AltOf( g, Ms ) ); if( s_nAlts < 2 || !SegWants( a0.Vol ) || (s_AltsOf != null && !s_AltsOf.Contains( g.Key )) ) continue; } else nWrong++;
				var Free = g.Where( a => a.Strip && !a.Two && a.Right && a.K.Count > 1 ).ToList(); if( Free.Count == 0 ) { if( nOff > 0 ) nFixed++; if( bSay && nOff > 0 ) Console.WriteLine( "    sum {0} {1}: off by {2}, no list of it free", g.Key, a0.L.M.Tex, nOff ); continue; }
				var Keep = Free.ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); int nBest = nOff; long nAsked = 0, nRight = 0, nHits = 0, nSumOk = 0; int[] nLost = new int[2]; int nSteps = 0, nShook = 0; bool bDone = false, bB2;
				// (each list as units, its state walked among retail's orders; two cut triangles keep their order, which the other volumes share)
				var St = new Dictionary<LJ, Tuple<List<Unit>, int[], int[], Rule>>();
				foreach( LJ a in Free ) {
					s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); List<Unit> U = _Units( a, Ru, Par, Cu ); int[] At = new int[a.K.Count]; for( int p = 0; p < a.K.Count; p++ ) At[a.K[p]] = p; int[] C = new int[U.Count]; bool bOk = true;
					for( int u = 0; u < U.Count && bOk; u++ ) { int c = 0; for( ; c < U[u].K.Count; c++ ) { bool b = true; for( int z = 0; z < U[u].K[c].Length && b; z++ ) { int k = U[u].K[c][z]; if( At[k] != At[U[u].K[c][0]] + z || a.P[At[k]][0] != a.L.In[k][U[u].R[c][z]] ) b = false; } if( b ) break; } if( c == U[u].K.Count ) bOk = false; else C[u] = c; }
					if( bOk ) St[a] = Tuple.Create( U, Enumerable.Range( 0, U.Count ).OrderBy( u => At[U[u].K[C[u]][0]] ).ToArray(), C, Ru );
				}
				var Can = Free.Where( a => St.ContainsKey( a ) && St[a].Item1.Count > 1 ).ToList();
				// (the sum first, which is cheap: only an order that gives it is put to the stripper; and now and then another right order is gone on from)
				var Cl = Mt.Clusters.Select( c => ByC[c] ).ToList(); var Xyz = Cl.ToDictionary( a => a, a => a.L.In.Select( t => t.SelectMany( i => { Vec3 v = Decompile._VPos( Mesh, a.L.C.VB, i ); return new[] { v.X, v.Y, v.Z }; } ).ToArray() ).ToArray() );
				var KoOf = Cl.ToDictionary( a => a, a => a.K.ToArray() ); var RoOf = Cl.ToDictionary( a => a, a => a.K.Select( ( k, z ) => Math.Max( 0, Array.IndexOf( a.L.In[k], a.P[z][0] ) ) ).ToArray() ); int nCorners = Cl.Sum( a => a.K.Count ) * 3; float fInv = (float)(1f / (float)nCorners); Vec3 Av = Mt.AveragePos;
				long[] anHit = new long[7]; int[] anLo = { int.MaxValue, int.MaxValue, int.MaxValue }, anHi = { int.MinValue, int.MinValue, int.MinValue };
				double fDist = 0, fCur = double.MaxValue; double[] afUnit = new[] { Av.X, Av.Y, Av.Z }.Select( v => Math.Max( 1e-7, Math.Pow( 2, Math.Floor( Math.Log( Math.Max( 1e-3, Math.Abs( (double)v * nCorners ) ), 2 ) ) - 23 ) ) ).ToArray();
				Func<LJ, int[], int[], bool> SumIs = ( aNew, Ko2, Ro2 ) => {
					float fX = 0, fY = 0, fZ = 0;
					foreach( LJ q in Cl ) { int[] Ks = q == aNew ? Ko2 : KoOf[q], Rs = q == aNew ? Ro2 : RoOf[q]; float[][] X = Xyz[q]; for( int z = 0; z < Ks.Length; z++ ) { float[] v = X[Ks[z]]; int e = Rs[z] * 3; for( int c = 0; c < 3; c++ ) { fX = (float)(fX + v[e]); fY = (float)(fY + v[e + 1]); fZ = (float)(fZ + v[e + 2]); e += 3; if( e == 9 ) e = 0; } } }
					fDist = Math.Abs( fX - (double)Av.X * nCorners ) / afUnit[0] + Math.Abs( fY - (double)Av.Y * nCorners ) / afUnit[1] + Math.Abs( fZ - (double)Av.Z * nCorners ) / afUnit[2];
					if( bSay && !bBox ) { int nX = FBits.Of( (float)(fX * fInv) ) - FBits.Of( Av.X ), nY = FBits.Of( (float)(fY * fInv) ) - FBits.Of( Av.Y ), nZ = FBits.Of( (float)(fZ * fInv) ) - FBits.Of( Av.Z ); anHit[0]++; if( nX == 0 ) anHit[1]++; if( nY == 0 ) anHit[2]++; if( nZ == 0 ) anHit[3]++; if( nX == 0 && nY == 0 ) anHit[4]++; if( nY == 0 && nZ == 0 ) anHit[5]++; if( nX == 0 && nZ == 0 ) anHit[6]++; anLo[0] = Math.Min( anLo[0], nX ); anLo[1] = Math.Min( anLo[1], nY ); anLo[2] = Math.Min( anLo[2], nZ ); anHi[0] = Math.Max( anHi[0], nX ); anHi[1] = Math.Max( anHi[1], nY ); anHi[2] = Math.Max( anHi[2], nZ ); }
					return bBox || (float)(fX * fInv) == Av.X && (float)(fY * fInv) == Av.Y && (float)(fZ * fInv) == Av.Z;
				};
				double fTemp = 20;
				for( long n = 0; Can.Count > 0 && n < nMax && !bDone; n++ ) {
					// (in the second half cut triangles change places too: the lists that share them have to follow)
					bool bCross = nOff > 0 && n > nMax / 2 && Mine.Count == 0;
					// (nothing near this order: another of retail's orders for one of the lists, found from a start well shaken, and on from there)
					if( nOff > 0 && Mine.Count == 0 && n > nMax / 8 && n % (nMax / 40 + 1) == 0 ) {
						LJ b = Can[Rng.Next( Can.Count )]; int nBy = 4 << Rng.Next( 6 ); int[] AtB = new int[b.K.Count]; for( int z = 0; z < b.K.Count; z++ ) AtB[b.K[z]] = z * 4 + Rng.Next( nBy ); string sS; s_Open = null;
						List<int[]> Pb = _SolveUnits( b, Par, Cu, 300, Rng.Next( 1000000 ), out sS, k => AtB[k] ); s_Open = null;
						if( Pb != null && _Take( b, Pb ) ) { var S0 = St[b]; List<Unit> Ub = S0.Item1; int[] Ab = new int[b.K.Count]; for( int z = 0; z < b.K.Count; z++ ) Ab[b.K[z]] = z; int[] Cb = new int[Ub.Count]; bool bAll = true; for( int u = 0; u < Ub.Count && bAll; u++ ) { int c = 0; for( ; c < Ub[u].K.Count; c++ ) { bool h = true; for( int z = 0; z < Ub[u].K[c].Length && h; z++ ) { int k = Ub[u].K[c][z]; if( Ab[k] != Ab[Ub[u].K[c][0]] + z || b.P[Ab[k]][0] != b.L.In[k][Ub[u].R[c][z]] ) h = false; } if( h ) break; } if( c == Ub[u].K.Count ) bAll = false; else Cb[u] = c; }
							if( bAll ) { St[b] = Tuple.Create( Ub, Enumerable.Range( 0, Ub.Count ).OrderBy( u => Ab[Ub[u].K[Cb[u]][0]] ).ToArray(), Cb, S0.Item4 ); KoOf[b] = b.K.ToArray(); RoOf[b] = b.K.Select( ( k, z ) => Math.Max( 0, Array.IndexOf( b.L.In[k], b.P[z][0] ) ) ).ToArray(); nShook++; } }
					}
					LJ a = Can[Rng.Next( Can.Count )]; var S = St[a]; List<Unit> U = S.Item1; int nU = U.Count; int[] O = (int[])S.Item2.Clone(), C = (int[])S.Item3.Clone(); Rule Ru = S.Item4; bool bMoved = false;
					// (mostly walks that keep the vertices' numbers and the packets as they are: a triangle passes its neighbour where the two may change places)
					if( n % 8 != 0 ) {
						int[] By = new int[Ru.V.Length * 3 + 1]; for( int i = 0; i < By.Length; i++ ) By[i] = -1; bool[] abNew = new bool[nU]; int nTop = 0;
						foreach( int u in O ) foreach( int k in U[u].K[C[u]] ) for( int e = 0; e < 3; e++ ) { int v = Ru.V[k][e]; if( v >= 0 && By[v] < 0 ) { By[v] = u; abNew[u] = true; nTop++; } }
						Func<int, int, bool> Swap = ( u, w ) => {		// (u right before w: w may go first)
							if( abNew[u] && abNew[w] ) return false; if( U[u].Par >= 0 && U[w].Par >= 0 && !bCross && Both( a, U[u].Par, U[w].Par ) ) return false;
							foreach( int k in U[w].K[C[w]] ) { if( abNew[u] ) for( int e = 0; e < 3; e++ ) { int v = Ru.V[k][e]; if( v >= 0 && By[v] == u ) return false; } if( Ru.Pk[k] >= 0 ) foreach( int j in U[u].K[C[u]] ) if( Ru.Pk[j] == Ru.Pk[k] ) return false; }
							return true;
						};
						for( int nMv = 1 + Rng.Next( 6 ); nMv > 0; nMv-- ) { int p = Rng.Next( nU ), nDir = Rng.Next( 2 ) * 2 - 1, nGo = 1 + Rng.Next( Rng.Next( 3 ) == 0 ? nU : 12 ); for( int g0 = 0; g0 < nGo; g0++ ) { int q = p + nDir; if( q < 0 || q >= nU ) break; if( nDir > 0 ? !Swap( O[p], O[q] ) : !Swap( O[q], O[p] ) ) break; int t = O[p]; O[p] = O[q]; O[q] = t; p = q; bMoved = true; } }
					}
					else for( int nMv = 1 + Rng.Next( 3 ); nMv > 0; nMv-- ) {
						if( Rng.Next( 5 ) == 0 ) { int u = Rng.Next( nU ); if( U[u].K.Count < 2 || U[u].Par >= 0 ) continue; C[u] = (C[u] + 1 + Rng.Next( U[u].K.Count - 1 )) % U[u].K.Count; bMoved = true; continue; }
						int p = Rng.Next( nU ), q = Rng.Next( 3 ) > 0 ? Math.Max( 0, Math.Min( nU - 1, p + Rng.Next( 13 ) - 6 ) ) : Rng.Next( nU ); if( p == q ) continue; int t = O[p];
						if( U[t].Par >= 0 ) { bool b = true; for( int z = Math.Min( p, q ); z <= Math.Max( p, q ) && b; z++ ) if( z != p && U[O[z]].Par >= 0 && !bCross && Both( a, U[t].Par, U[O[z]].Par ) ) b = false; if( !b ) continue; }
						if( p < q ) Array.Copy( O, p + 1, O, p, q - p ); else Array.Copy( O, q, O, q + 1, p - q ); O[q] = t; bMoved = true;
					}
					if( !bMoved ) continue;
					int N = a.K.Count; int[] Ko = new int[N], R = new int[N], Ro = new int[N]; int nK = 0; foreach( int u in O ) for( int z = 0; z < U[u].K[C[u]].Length; z++ ) { int k = U[u].K[C[u]][z]; Ko[nK] = k; Ro[nK++] = R[k] = U[u].R[C[u]][z]; }
					bool bIs = SumIs( a, Ko, Ro ), bGo = !bIs && !bBox && (fDist < fCur && Rng.Next( 3 ) == 0 || (n % 16 == 0 && fDist < fCur - fTemp * Math.Log( Math.Max( 1e-9, Rng.NextDouble() ) )) || n % 4000 == 0); if( !bGo && !bIs ) continue; double fThis = fDist;		// (it keeps near retail's sum, where the chance to meet it is better)
					if( n % 200000 == 1999 ) fTemp = 1 << Rng.Next( 8 );
					int[] R2 = (int[])R.Clone(); if( !Ru.Valid( Ko, R2 ) || !R2.SequenceEqual( R ) ) continue;
					if( !bGo ) nHits++;
					var P = Ko.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList(); nAsked++; if( _Wrong( a, P, true ) != 0 ) continue;
					nRight++; fCur = fThis; St[a] = Tuple.Create( U, O, C, Ru ); a.P = P; a.K = Ko.ToList(); KoOf[a] = Ko; RoOf[a] = Ro; if( !bBox && _SumOff( Mesh, Mt, Now, out bB2 ) > 0 ) continue;
					// (for the segment's sake orders well apart: a number of right ones gone through between two that are kept)
					if( Mine.Count > 0 && ++nSteps < 30 ) continue; nSteps = 0;
					// (the sum is retail's: so are the charts still?)
					nSumOk++; var KeepM = Ms.Select( m => new { m, m.M, m.Forced, m.BackForced, m.End, m.Hot } ).ToList(); bDone = true;
					foreach( Mat m in Ms ) { int nF = m.Forced + m.BackForced; if( !m.Run() || m.Forced + m.BackForced > nF ) bDone = false; Lk.Put( m ); }
					if( bDone ) foreach( Mat m in Ms ) if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) bDone = false;
					int nC2 = 0; if( bDone ) { string sKind = KindOrder.FullKey( x.F.Segments[Ms[0].Seg].Materials[Ms[0].Mtl] ); int nC; _Rank( x, All.Where( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) == sKind ).SelectMany( m => m.Fronts().Select( L => L.Select( i => m.First + i ).ToList() ) ), Par, null, Rng, out nC ); nC2 = nC; if( nC > 0 ) bDone = nOff > 0 && Mine.Count == 0 && _Follow( x, All.Where( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) == sKind ).ToList(), g.ToList(), Lk, Par, Cu, OffOf, Rng, ByC ); if( nC > 0 && bDone && bSay ) Console.WriteLine( "      {0}: the lists that share its cut triangles followed", g.Key ); }
					if( bDone ) Mine.Add( _AltOf( g, Ms ) );
					// (the lights' links always from what stands; more of them where the segment's sum needs a choice)
					if( !bDone ) nLost[nC2 > 0 ? 1 : 0]++;
					bool bMore = bDone && Mine.Count < s_nAlts && SegWants( a0.Vol ); if( !bDone || bMore ) foreach( var k in KeepM ) { k.m.M = k.M; k.m.Forced = k.Forced; k.m.BackForced = k.BackForced; k.m.End = k.End; k.m.Hot = k.Hot; Lk.Put( k.m ); }
					if( bMore ) bDone = false;
				}
				if( Mine.Count > 0 ) { foreach( var kv in Mine[0].L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var kv in Mine[0].M ) { kv.Key.M = kv.Value; Lk.Put( kv.Key ); } bDone = true; if( nOff == 0 ) nPut--; }
				nTotal += nAsked; if( bDone ) nPut++; else foreach( LJ a in Free ) { a.P = Keep[a].Item1; a.K = Keep[a].Item2; }
				if( bSay && nOff > 0 && anHit[0] > 0 ) Console.WriteLine( "      sums {0}: x right {1}, y {2}, z {3}, x and y {4}, y and z {5}, x and z {6}; steps x {7}..{8}, y {9}..{10}, z {11}..{12}", anHit[0], anHit[1], anHit[2], anHit[3], anHit[4], anHit[5], anHit[6], anLo[0], anHi[0], anLo[1], anHi[1], anLo[2], anHi[2] );
				if( bSay && (nOff > 0 || Mine.Count > 1) ) Console.WriteLine( "    sum {0} {1} ({2} triangles): off by {3}: {4}, {9} orders for it ({5} orders asked, {6} right, {7} met the sum, {8} of them right, {10} other starts; lost by charts {11}, by the other volumes {12})", g.Key, a0.L.M.Tex, g.Sum( a => a.K.Count ), nOff, bDone ? "put right" : "left", nAsked, nRight, nHits, nSumOk, Mine.Count, nShook, nLost[0], nLost[1] );
			}
			if( bSay ) foreach( var q in WhyF.OrderByDescending( q => q.Value ).Take( 12 ) ) Console.WriteLine( "      not followed: {0} x{1}", q.Key, q.Value ); WhyF.Clear();
			Console.WriteLine( "{0}: materials' average positions: {1} materials ({2} with the box's centre), {3} not retail's, {4} put right, {5} with no list free; {6} orders asked", sWorld, nAll, nBox, nWrong, nPut, nFixed, nTotal );
			{ int nBad = 0; foreach( var g in All.GroupBy( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) ) ) { int nC; _Rank( x, g.Select( m => m.M.Select( n => m.First + n ).ToList() ), Par, null, new Random( 1 ), out nC ); nBad += nC; } if( nBad > 0 ) Console.WriteLine( "{0}: after the materials' averages {1} circles by the volumes", sWorld, nBad ); }
			// (and other mixtures of a material's lists, which its own average does not feel but the segment's does)
			if( s_nAlts > 1 ) foreach( Mat m in All ) {
				if( m.Mine.Count < 2 || !SegWants( m.Vol ) ) continue; string sKey = m.Mine[0].L.M.Vol + "." + m.Mine[0].L.M.Compiled; List<Alt> A; if( !Alts.TryGetValue( sKey, out A ) || A.Count == 0 ) continue; var Mix = new List<Alt>(); string sKind = KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ); var Kin = All.Where( q => KindOrder.FullKey( x.F.Segments[q.Seg].Materials[q.Mtl] ) == sKind ).ToList();
				var KeepM = new { m.M, m.Forced, m.BackForced, m.End, m.Hot, m.Prio }; int[] anAt = new int[m.Tris]; for( int k = 0; k < m.Tris; k++ ) anAt[m.M[k]] = k * 16;
				foreach( Alt a0 in A.ToList() ) for( int nTry = 0; nTry < 24 && Mix.Count < s_nAlts * 4; nTry++ ) {
					foreach( var kv in a0.L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } int[] Pr = (int[])anAt.Clone(); int nW = 1 + Rng.Next( 60 ); for( int k = 0; k < Pr.Length; k++ ) if( Rng.Next( 3 ) == 0 ) Pr[k] += Rng.Next( 16 * nW ) - 8 * nW;
						// (or one list as a whole earlier or later than the other, by stretches)
						if( nTry % 3 != 0 ) foreach( List<int> Lf in m.Fronts() ) { int nBy = 0, nRun = 0; foreach( int k in Lf ) { if( --nRun <= 0 ) { nRun = 1 + Rng.Next( nTry % 3 == 1 ? Lf.Count * 2 : 40 ); nBy = Rng.Next( 32 * m.Tris ) - 16 * m.Tris; } Pr[k] += nBy; } }
						m.Prio = Pr;
					bool b = m.Run() && m.Forced + m.BackForced <= KeepM.Forced + KeepM.BackForced; if( b ) { Lk.Put( m ); b = Lk.Off( m.Vol, m.Of, null ) <= OffOf[m.Vol]; }
					if( b ) { int nC; _Rank( x, Kin.Select( q => q.M.Select( i => q.First + i ).ToList() ), Par, null, Rng, out nC ); b = nC == 0; }
					if( b && !A.Concat( Mix ).Any( q => q.M.ContainsKey( m ) && q.M[m].SequenceEqual( m.M ) && q.L.All( l => a0.L[l.Key].Item2.SequenceEqual( l.Value.Item2 ) ) ) ) Mix.Add( _AltOf( a0.L.Keys, new List<Mat> { m } ) );
				}
				foreach( var kv in A[0].L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } m.M = KeepM.M; m.Forced = KeepM.Forced; m.BackForced = KeepM.BackForced; m.End = KeepM.End; m.Hot = KeepM.Hot; m.Prio = KeepM.Prio; Lk.Put( m );
				if( A.All( q => q.M.Count == 1 ) ) A.AddRange( Mix );
			}
			_Segs( x, All, Ls, Lk, Alts, Par, Cu, OffOf, Rng, sWorld, bSay );
		}

		// The volume's segment has an average of its own: every material's corners in pasm's order, each material's triangles as the source has them (not list by
		// list), a two-sided one's backs after its fronts, the undrawn ones too; the count's inverse as the processor's rcpss gives it...
		internal static float[][] _SegCorners( ApeSegment sg, List<ApeMaterial> Kong, Func<ApeMaterial, IEnumerable<uint>> IdxOf ) {
			var Out = new List<float[]>();
			foreach( ApeMaterial m in Kong ) {
				uint[] I = IdxOf( m ).ToArray(); foreach( uint i in I ) { Vec3 p = sg.Verts[(int)i].Pos; Out.Add( new[] { p.X, p.Y, p.Z } ); }
				if( m.Layers.Count > 0 && m.Layers[0].TwoSided != 0 ) for( int k = 0; k + 2 < I.Length; k += 3 ) foreach( int c in new[] { 1, 0, 2 } ) { Vec3 p = sg.Verts[(int)I[k + c]].Pos; Out.Add( new[] { p.X, p.Y, p.Z } ); }
			}
			return Out.ToArray();
		}
		// lmjoint -interleave <segment's name> <its materials,...> <out>: the segment's average put right by how a material's lists lie into each other alone, each
		// list's own order as it is (so lists and materials' averages stay): <out>, a line a changed material: its number, then its triangles in the new order...
		static HashSet<int> s_FixI = new HashSet<int>(); static int s_nSeedI = 7, s_nBackI = 400, s_nFromI = 0;
		static void _Interleave( World x, string sSeg, int[] anM, string sOut, long nRuns ) {
			ApeSegment sg = x.F.Segments.First( q => q.Name == sSeg ); int nSeg = x.F.Segments.IndexOf( sg ); var Kong = KindOrder.KongOrder( x.F )[sg]; XbMesh Mesh = x.W.Meshes[KindOrder.Materials( x.F, x.W ).First( a => a.Sg == sg ).Vol]; Vec3 W = Mesh.Segs[0].Sphere.Pos;
			var ListOf = new Dictionary<Tuple<int, int>, string>(); foreach( LJ a in _Work( x ) ) foreach( int i in a.T ) if( i >= 0 && x.T[i].Seg == nSeg && !x.T[i].Back ) ListOf[Tuple.Create( x.T[i].Mtl, x.T[i].Index )] = a.Key;
			var Rng = new Random( s_nSeedI ); var Ord = anM.ToDictionary( m => m, m => Enumerable.Range( 0, (int)sg.Materials[m].NumIndices / 3 ).ToArray() ); var Best = anM.ToDictionary( m => m, m => (int[])Ord[m].Clone() );
			var C = new List<Tuple<int, float[][]>>(); int nCorners = 0; foreach( ApeMaterial m in Kong ) { float[][] c = _SegCorners( sg, new List<ApeMaterial> { m }, z => sg.Indices.GetRange( (int)z.FirstIndex, (int)z.NumIndices ) ); C.Add( Tuple.Create( sg.Materials.IndexOf( m ), c ) ); nCorners += c.Length; }
			float fR = IntelSse.Rcp( (float)nCorners ); int nFirst = C.FindIndex( c => Ord.ContainsKey( c.Item1 ) ); float hX = 0, hY = 0, hZ = 0; foreach( var c in C.Take( nFirst ) ) foreach( float[] p in c.Item2 ) { hX = (float)(hX + p[0]); hY = (float)(hY + p[1]); hZ = (float)(hZ + p[2]); }
			var Seen = new HashSet<string>(); long n = 0; bool bDone = false; var Free = anM.Where( m => Enumerable.Range( 0, Ord[m].Length ).Select( i => { string l; ListOf.TryGetValue( Tuple.Create( m, i ), out l ); return l; } ).Distinct().Count() > 1 ).ToArray(); Console.WriteLine( "  materials with more than one list: {0}", string.Join( ",", Free ) );
			for( ; n < nRuns && !bDone && Free.Length > 0; n++ ) {
				float fX = hX, fY = hY, fZ = hZ; foreach( var c in C.Skip( nFirst ) ) { int[] O; if( !Ord.TryGetValue( c.Item1, out O ) ) { foreach( float[] p in c.Item2 ) { fX = (float)(fX + p[0]); fY = (float)(fY + p[1]); fZ = (float)(fZ + p[2]); } } else foreach( int t in O ) for( int k = 0; k < 3; k++ ) { float[] p = c.Item2[t * 3 + k]; fX = (float)(fX + p[0]); fY = (float)(fY + p[1]); fZ = (float)(fZ + p[2]); } }
				if( (float)(fX * fR) == W.X && (float)(fY * fR) == W.Y && (float)(fZ * fR) == W.Z ) { bDone = true; break; }
				if( Seen.Count < 100000 ) Seen.Add( fX.ToString( "R" ) + " " + fY.ToString( "R" ) + " " + fZ.ToString( "R" ) );
				// (two neighbours of different lists change places; now and then back to where it began)
				if( n % s_nBackI == s_nBackI - 1 ) foreach( int m in anM ) Ord[m] = (int[])Best[m].Clone();
				for( int nMv = 1 + Rng.Next( 4 ); nMv > 0; nMv-- ) { int m = Free[Rng.Next( Free.Length )]; int[] O = Ord[m]; int i = Math.Min( O.Length - 2, s_nFromI + Rng.Next( Math.Max( 1, O.Length - 1 - s_nFromI ) ) ), nLen = 1 + Rng.Next( 6 ); for( int z = i; z < Math.Min( O.Length - 1, i + nLen ); z++ ) { string a, b; ListOf.TryGetValue( Tuple.Create( m, O[z] ), out a ); ListOf.TryGetValue( Tuple.Create( m, O[z + 1] ), out b ); if( a == b || (s_FixI.Contains( m * 10000 + O[z] ) && s_FixI.Contains( m * 10000 + O[z + 1] )) ) break; int t = O[z]; O[z] = O[z + 1]; O[z + 1] = t; } }
			}
			Console.WriteLine( "  {0}: {1} after {2} orders, {3} different sums", sSeg, bDone ? "RIGHT" : "left", n, Seen.Count ); if( bDone ) File.WriteAllLines( sOut, anM.Where( m => !Ord[m].SequenceEqual( Best[m] ) ).Select( m => m + " " + string.Join( " ", Ord[m] ) ) );
		}
		static void _SegCheck( World x, string sWorld ) {
			var Kong = KindOrder.KongOrder( x.F ); int nOk = 0, nAll = 0; string sNot = "";
			foreach( var g in KindOrder.Materials( x.F, x.W ).GroupBy( a => a.Sg ) ) {
				XbMesh Mesh = x.W.Meshes[g.First().Vol]; ApeSegment sg = g.Key; nAll++; float[][] C = _SegCorners( sg, Kong[sg], m => sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ) );
				float fX = 0, fY = 0, fZ = 0, fR = IntelSse.Rcp( (float)C.Length ); foreach( float[] p in C ) { fX = (float)(fX + p[0]); fY = (float)(fY + p[1]); fZ = (float)(fZ + p[2]); }
				Vec3 W = Mesh.Segs[0].Sphere.Pos;
				if( (float)(fX * fR) == W.X && (float)(fY * fR) == W.Y && (float)(fZ * fR) == W.Z ) nOk++; else sNot += string.Format( " mesh {0} ({1:R} {2:R} {3:R} for {4:R} {5:R} {6:R})", g.First().Vol, (float)(fX * fR), (float)(fY * fR), (float)(fZ * fR), W.X, W.Y, W.Z );
			}
			Console.WriteLine( "{0}: segments' averages retail's in {1} of {2} volumes{3}", sWorld, nOk, nAll, sNot );
		}

		// The volumes' keys asked of the lists themselves: a kind that ends p0 triangles before the world's end laid out triangle by triangle, each in every list it is
		// in as that list's vertices and packets let it come next, none later than the keys of the volumes it touches allow, and at a key's own place one that
		// touches all its volumes; then the lists put to the stripper and the charts.  True: done, the lists and the volumes' orders are so...
		// A cut triangle has one first corner in the source, so all its lists' pieces must come of the same one: where they do not, the lists made anew from the
		// corners they could share, their orders kept.  From there on s_Only holds each parent to what its lists agree on...
		static Dictionary<int, int> s_Only;
		static Dictionary<int, Dictionary<LJ, int>> _Bits( List<LJ> Ls, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu ) {
			var Out = new Dictionary<int, Dictionary<LJ, int>>();
			foreach( LJ a in Ls ) {
				if( a.Strip && !a.Right ) continue; HashSet<int> Mine = null;
				foreach( var g in a.K.Select( ( k, z ) => new { i = a.T[k], r = Array.IndexOf( a.L.In[k], a.P[z][0] ) } ).Where( z => z.i >= 0 && Par.ContainsKey( z.i ) ).GroupBy( z => Par[z.i] ) ) {
					Cut3 c; if( !Cu.TryGetValue( g.Key, out c ) ) continue; if( Mine == null ) Mine = new HashSet<int>( a.T ); int nBits = 0;
					for( int r = 0; r < 3; r++ ) { if( c.I[r] == null ) continue; var S = c.I[r].Zip( c.R[r], ( i, t ) => new { i, r = t } ).Where( z => Mine.Contains( z.i ) ).ToList(); if( S.Select( z => z.i ).SequenceEqual( g.Select( z => z.i ) ) && S.Select( z => z.r ).SequenceEqual( g.Select( z => z.r ) ) ) nBits |= 1 << r; }
					Dictionary<LJ, int> h; if( !Out.TryGetValue( g.Key, out h ) ) Out[g.Key] = h = new Dictionary<LJ, int>(); h[a] = nBits;
				}
			}
			return Out;
		}
		static void _Agree( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, string sWorld, bool bSay ) {
			s_Only = null; var Par = _ParentOf( sFile, Ls ); var Cu = _Cuts( x, Ls, sFile, Par, sWorld, false ); var B = _Bits( Ls, Par, Cu ); var Rng = new Random( 23 ); int nBad = 0, nDone = 0;
			s_Only = new Dictionary<int, int>(); foreach( var kv in B ) { int f = 7; foreach( int b in kv.Value.Values ) f &= b; if( f != 0 ) s_Only[kv.Key] = f; }
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			foreach( int p in B.Keys.Where( p => !s_Only.ContainsKey( p ) ).ToList() ) {
				nBad++; bool bGot = false; var With = B[p].Keys.ToList();
				foreach( int r in Enumerable.Range( 0, 3 ).Where( r => Cu[p].I[r] != null && Cu[p].Exact[r] ).OrderByDescending( r => With.Count( a => (B[p][a] & (1 << r)) != 0 ) ) ) {
					s_Only[p] = 1 << r; var Was = With.ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); bool bOk = true;
					var Ms = All.Where( m => m.Mine.Any( a => Was.ContainsKey( a ) ) ).ToList(); var MWas = Ms.Select( m => new { m, m.M, m.Forced, m.BackForced, m.End, m.Hot } ).ToList();
					foreach( LJ a in With.Where( a => (B[p][a] & (1 << r)) == 0 ) ) {
						if( !a.Strip || a.Two ) { bOk = false; break; }
						int[] At = new int[a.K.Count]; for( int z = 0; z < a.K.Count; z++ ) At[a.K[z]] = z; Func<int, int> Hard = k => { int q; return a.T[k] >= 0 && Par.TryGetValue( a.T[k], out q ) && Cu.ContainsKey( q ) ? At[k] : -1; };
						List<int[]> P = null; string sSay; for( int n = 0; n < 6 && P == null; n++ ) { s_Open = null; P = _SolveUnits( a, Par, Cu, 400, Rng.Next( 100000 ), out sSay, k => At[k], n < 4 ? Hard : null ); } s_Open = null;
						if( P == null || !_Take( a, P ) ) { bOk = false; break; }
						{ bool bR = a.Right; a.Right = true; Dictionary<LJ, int> q; int m; bool bIs = _Bits( new List<LJ> { a }, Par, Cu ).TryGetValue( p, out q ) && q.TryGetValue( a, out m ) && (m & (1 << r)) != 0; a.Right = bR; if( !bIs ) { bOk = false; break; } }
					}
					if( bOk ) { foreach( Mat m in Ms ) { int nF = m.Forced + m.BackForced; if( !m.Run() || m.Forced + m.BackForced > nF ) bOk = false; Lk.Put( m ); } foreach( int v in Ms.Select( m => m.Vol ).Distinct() ) if( Lk.Off( v, Ms.First( m => m.Vol == v ).Of, null ) > OffOf[v] ) bOk = false; }
					if( bOk ) { bGot = true; nDone++; break; }
					foreach( var kv in Was ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var q in MWas ) { q.m.M = q.M; q.m.Forced = q.Forced; q.m.BackForced = q.BackForced; q.m.End = q.End; q.m.Hot = q.Hot; Lk.Put( q.m ); } s_Only.Remove( p );
				}
				if( !bGot && bSay ) Console.WriteLine( "    parent {0}: no first corner for all its lists: {1}", p, string.Join( " ", B[p].Select( q => q.Key.Key + ":" + q.Value ) ) );
			}
			Console.WriteLine( "{0}: {1} cut triangles with no first corner their lists share, {2} given one", sWorld, nBad, nDone );
			{ s_Open = null; int nStill = 0; foreach( var kv in _Bits( Ls, Par, Cu ) ) { int f = 7; foreach( int b in kv.Value.Values ) f &= b; if( f == 0 ) { nStill++; if( bSay ) Console.WriteLine( "    still: parent {0}: {1}", kv.Key, string.Join( " ", kv.Value.Select( q => q.Key.Key + ":" + q.Value + (q.Key.Strip && _Wrong( q.Key, q.Key.P, true ) != 0 ? " WRONG" : "") ) ) ); } } if( nStill > 0 ) Console.WriteLine( "{0}: {1} of them without one after all", sWorld, nStill ); s_Open = null; }
		}
		static bool _Schedule( World x, List<Mat> Ms, List<LJ> Ls, Links Lk, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Dictionary<int, long> Far, Touch Tch, long p0, Dictionary<int, int> OffOf, Dictionary<int, float[]> Corner, int nTries, string sWorld, bool bSay ) {
			var Mine = Ms.SelectMany( m => m.Mine ).Distinct().ToList(); if( Mine.Any( a => a.Strip && !a.Right ) ) return false; bool bTwo = Ms[0].Two; if( bTwo ) return false;
			// (nodes: whole triangles by T index, cut ones by -1 - parent; what each is in each list from each corner)
			var Nodes = new List<long>(); var IdxOf = new Dictionary<long, int>(); var Rl = new Dictionary<LJ, Rule>(); var ListAt = Mine.Select( ( a, i ) => new { a, i } ).ToDictionary( q => q.a, q => q.i ); s_Open = null; foreach( LJ a in Mine ) { s_Open = null; Rl[a] = new Rule( a, a.L.In.ToArray() ); }
			var Opt = new List<List<List<Tuple<int, int, int>>>>(); var Hit = new List<HashSet<int>>(); var Was = new List<int>();		// (node: options: pieces (list, k, turn))
			var KOf = new Dictionary<int, Tuple<LJ, int>>(); foreach( LJ a in Mine ) for( int k = 0; k < a.T.Count; k++ ) if( a.T[k] >= 0 ) KOf[a.T[k]] = Tuple.Create( a, k ); var AtOf = Mine.ToDictionary( a => a, a => { int[] an = new int[a.K.Count]; for( int z = 0; z < a.K.Count; z++ ) an[a.K[z]] = z; return an; } );
			foreach( int i in KOf.Keys.OrderBy( i => i ) ) {
				int p; Cut3 c = null; bool bCut = Par.TryGetValue( i, out p ) && Cu.TryGetValue( p, out c ); long nd = bCut ? -1L - p : i; if( IdxOf.ContainsKey( nd ) ) continue; IdxOf[nd] = Nodes.Count; Nodes.Add( nd ); var O = new List<List<Tuple<int, int, int>>>(); var h = KOf[i];
				if( bCut ) { for( int r = 0; r < 3; r++ ) { if( c.I[r] == null ) continue; var L = new List<Tuple<int, int, int>>(); bool bOk = true; for( int z = 0; z < c.I[r].Length; z++ ) { Tuple<LJ, int> q; if( !KOf.TryGetValue( c.I[r][z], out q ) ) { bOk = false; break; } int nFix = q.Item1.Strip ? Rl[q.Item1].Fix[q.Item2] : -1; if( nFix >= 0 && nFix != c.R[r][z] ) { bOk = false; break; } L.Add( Tuple.Create( ListAt[q.Item1], q.Item2, c.R[r][z] ) ); } if( bOk ) O.Add( L ); } float[] v = Corner[p]; Hit.Add( Tch.Of( new Vec3( v[0], v[1], v[2] ), new Vec3( v[3], v[4], v[5] ), new Vec3( v[6], v[7], v[8] ) ) ); }
				else { for( int r = 0; r < 3; r++ ) if( !h.Item1.Strip ? r == 0 : (Rl[h.Item1].Fix[h.Item2] < 0 || Rl[h.Item1].Fix[h.Item2] == r) ) O.Add( new List<Tuple<int, int, int>> { Tuple.Create( ListAt[h.Item1], h.Item2, r ) } ); float[] v = x.T[i].P; Hit.Add( Tch.Of( new Vec3( v[0], v[1], v[2] ), new Vec3( v[3], v[4], v[5] ), new Vec3( v[6], v[7], v[8] ) ) ); }
				if( O.Count == 0 ) return false; Opt.Add( O ); Was.Add( AtOf[h.Item1][h.Item2] );
			}
			int N = Nodes.Count; long[] Due = Hit.Select( h => { long m = 0; foreach( int v in h ) { long f; if( Far.TryGetValue( v, out f ) ) m = Math.Max( m, f ); } return N - 1 - Math.Max( 0, m - p0 ); } ).ToArray();
			var Must = new Dictionary<int, List<int>>(); foreach( var kv in Far ) if( kv.Value >= p0 && kv.Value < p0 + N ) { int nAt = (int)(N - 1 - (kv.Value - p0)); List<int> l; if( !Must.TryGetValue( nAt, out l ) ) Must[nAt] = l = new List<int>(); l.Add( kv.Key ); }
			foreach( var kv in Must ) if( Due.Count( d => d <= kv.Key ) > kv.Key + 1 ) { if( bSay ) Console.WriteLine( "      by the keys: {0} triangles would have to lie in the first {1} places", Due.Count( d => d <= kv.Key ), kv.Key + 1 ); return false; }
			var Rng = new Random( 17 ); int nDeep = 0, nLaid = 0, nRight = 0; var PkOf = Mine.Select( a => { var d = new Dictionary<int, List<int>>(); if( a.Strip ) for( int k = 0; k < a.K.Count; k++ ) if( Rl[a].Pk[k] >= 0 ) { List<int> l; if( !d.TryGetValue( Rl[a].Pk[k], out l ) ) d[Rl[a].Pk[k]] = l = new List<int>(); l.Add( k ); } foreach( var l in d.Values ) l.Sort( ( q, r ) => Rl[Mine[ListAt[a]]].At[q].CompareTo( Rl[a].At[r] ) ); return d; } ).ToList();
			for( int nTry = 0; nTry < nTries; nTry++ ) {
				int[] anNext = new int[Mine.Count]; var Done = Mine.Select( a => new bool[a.K.Count] ).ToArray(); var OutK = Mine.Select( a => new List<int>() ).ToArray(); var OutR = Mine.Select( a => new List<int>() ).ToArray(); double fN = nTry == 0 ? 0 : Math.Pow( 2, Rng.Next( 8 ) );
				double[] Key = Enumerable.Range( 0, N ).Select( n => Was[n] + fN * Rng.NextDouble() ).ToArray(); var Left = Enumerable.Range( 0, N ).OrderBy( n => Due[n] ).ThenBy( n => Key[n] ).ToList(); var Out = new List<int>();
				Func<int, int, bool, bool> Can = ( n, o, bPut ) => {
					foreach( var g in Opt[n][o].GroupBy( q => q.Item1 ) ) {
						LJ a = Mine[g.Key]; int nN = anNext[g.Key]; var In = new HashSet<int>();
						foreach( var q in g ) {
							int k = q.Item2;
							if( !a.Strip ) { int nPos = OutK[g.Key].Count + In.Count; if( nPos >= a.K.Count || a.K[nPos] != k || Array.IndexOf( a.L.In[k], a.P[nPos][0] ) != q.Item3 ) return false; In.Add( k ); continue; }
							Rule Ru = Rl[a]; if( Ru.Pk[k] >= 0 ) foreach( int y in PkOf[g.Key][Ru.Pk[k]] ) { if( y == k ) break; if( !Done[g.Key][y] && !In.Contains( y ) ) return false; }
							for( int e = 0; e < 3; e++ ) { int v = Ru.V[k][(q.Item3 + e) % 3]; if( v > nN ) return false; if( v == nN ) nN++; } In.Add( k );
						}
						if( bPut ) { anNext[g.Key] = nN; foreach( var q in g ) { Done[g.Key][q.Item2] = true; OutK[g.Key].Add( q.Item2 ); OutR[g.Key].Add( q.Item3 ); } }
					}
					return true;
				};
				while( Left.Count > 0 ) {
					int nAt = Out.Count, nPick = -1, nO = 0; List<int> M; bool bMust = Must.TryGetValue( nAt, out M ); if( Due[Left[0]] < nAt ) break;
					int nKey = Must.Keys.Where( q => q >= nAt ).DefaultIfEmpty( -1 ).Min(); int nKept = -1; if( !bMust && nKey >= 0 ) { var F = Left.Where( n => Due[n] == nKey && Must[nKey].All( v => Hit[n].Contains( v ) ) ).ToList(); if( F.Count == 1 ) nKept = F[0]; }
					for( int z = 0; z < Left.Count && nPick < 0; z++ ) { int n = Left[z]; if( n == nKept || (bMust && !M.All( v => Hit[n].Contains( v ) )) ) continue; int o0 = Rng.Next( Opt[n].Count ); for( int o = 0; o < Opt[n].Count && nPick < 0; o++ ) if( Can( n, (o0 + o) % Opt[n].Count, false ) ) { nPick = z; nO = (o0 + o) % Opt[n].Count; } }
					if( nPick < 0 ) break; Can( Left[nPick], nO, true ); Out.Add( Left[nPick] ); Left.RemoveAt( nPick );
				}
				nDeep = Math.Max( nDeep, Out.Count ); if( Left.Count > 0 ) continue; nLaid++;
				var Keep = Mine.ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); var KeepM = Ms.Select( m => new { m, m.M, m.Forced, m.BackForced, m.End, m.Hot, m.Prio } ).ToList(); bool bGood = true;
				for( int l = 0; l < Mine.Count && bGood; l++ ) { LJ a = Mine[l]; if( !a.Strip ) continue; var P = OutK[l].Select( ( k, z ) => { int[] t = a.L.In[k]; int r = OutR[l][z]; return new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] }; } ).ToList(); if( _Wrong( a, P, true ) != 0 ) bGood = false; else { a.P = P; a.K = OutK[l]; } }
				if( bGood ) {
					nRight++; var RankN = new Dictionary<long, int>(); for( int z = 0; z < Out.Count; z++ ) RankN[Nodes[Out[z]]] = z;
					foreach( Mat m in Ms ) { int nF = m.Forced + m.BackForced; m.Prio = Enumerable.Range( 0, m.Tris ).Select( i => { int p, r; return RankN.TryGetValue( Par.TryGetValue( m.First + i, out p ) && Cu.ContainsKey( p ) ? -1L - p : m.First + i, out r ) ? r : N + i; } ).ToArray(); if( !m.Run() || m.Forced + m.BackForced > nF ) bGood = false; Lk.Put( m ); for( int k = 1; k < m.Tris && bGood; k++ ) if( m.Prio[m.M[k]] < m.Prio[m.M[k - 1]] ) bGood = false; }
					if( bGood ) foreach( Mat m in Ms ) if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) bGood = false;
				}
				if( bGood ) { if( bSay ) Console.WriteLine( "      by the keys: {0} triangles laid, try {1}", N, nTry ); return true; }
				foreach( var kv in Keep ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var q in KeepM ) { q.m.M = q.M; q.m.Forced = q.Forced; q.m.BackForced = q.BackForced; q.m.End = q.End; q.m.Hot = q.Hot; q.m.Prio = q.Prio; Lk.Put( q.m ); }
			}
			if( bSay ) Console.WriteLine( "      by the keys: {0} of {1} triangles laid at most; {2} whole orders, {3} with every list right", nDeep, N, nLaid, nRight ); return false;
		}
		static void _KeyKinds( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, int nTries, string sWorld, bool bSay ) {
			var V = x.W.Volumes.Where( v => v.Key != 0 ).ToList(); if( V.Count == 0 ) return; long nTop = V.Max( v => (long)v.Key ); var Far = V.ToDictionary( v => v.ID, v => nTop - (long)v.Key ); long nMax = Far.Values.Max(); var Tch = new Touch( x.W, x.M.Read( x.M.Find( sWorld + ".wld" ) ) );
			var Par = _ParentOf( sFile, Ls ); var Cu = _Cuts( x, Ls, sFile, Par, sWorld, false ); var Corner = new Dictionary<int, float[]>(); int nL = 0; foreach( string l in File.ReadLines( sFile ) ) Corner[nL++] = l.Split( '\t' )[0].Split( ' ' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			var Kong = KindOrder.KongOrder( x.F ); var After = new Dictionary<string, HashSet<string>>(); var MatOf = new Dictionary<string, ApeMaterial>(); Func<string, bool> Tr = k => KindOrder.IsTranslucent( MatOf[k] );
			foreach( ApeSegment sg in x.F.Segments ) { if( sg.Name == "kinds" ) continue; var L = Kong[sg]; for( int i = 0; i < L.Count; i++ ) { string k = KindOrder.FullKey( L[i] ); MatOf[k] = L[i]; HashSet<string> h; if( !After.TryGetValue( k, out h ) ) After[k] = h = new HashSet<string>(); if( ((L[i].Flags | L[i].Commands.Flags) & 1u) == 0 ) for( int j = 0; j < i; j++ ) if( ((L[j].Flags | L[j].Commands.Flags) & 1u) == 0 ) h.Add( KindOrder.FullKey( L[j] ) ); } }
			// (a kind that nothing left stands after; the first whose triangles go so)
			var Left = MatOf.Keys.ToList(); long p0 = 0; int nDone = 0;
			while( p0 <= nMax ) {
				bool bGot = false;
				foreach( string k in Left.Where( k => !Left.Any( q => q != k && (After[q].Contains( k ) || (Tr( q ) && !Tr( k ))) ) ).ToList() ) {
					var Ms = All.Where( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) == k ).ToList(); if( Ms.Count == 0 ) continue;
					if( bSay ) Console.WriteLine( "    keys: {0} flags {1:x}, {2} before the end", MatOf[k].Layers[0].Texnames[0], MatOf[k].Flags | MatOf[k].Commands.Flags, p0 );
					if( !_Schedule( x, Ms, Ls, Lk, Par, Cu, Far, Tch, p0, OffOf, Corner, nTries, sWorld, bSay ) ) continue;
					var Seen = new HashSet<long>(); foreach( Mat m in Ms ) for( int i = 0; i < m.Tris; i++ ) { int p; Seen.Add( Par.TryGetValue( m.First + i, out p ) ? -1L - p : m.First + i ); }
					p0 += Seen.Count; Left.Remove( k ); bGot = true; nDone++; break;
				}
				if( !bGot ) break;
			}
			Console.WriteLine( "{0}: the last triangles by the volumes' keys: {1} of {2} laid, {3} kinds", sWorld, Math.Min( p0, nMax + 1 ), nMax + 1, nDone );
		}

		static void _MergeAll( Func<World> Open, XbWorld w, string sStore, string sOut, int nOnlyVol, string sWorld, bool bSay, string sFlips ) {
			var Flips = new List<string>(); var Best = new Dictionary<int, int>(); var Try = new Dictionary<int, List<string>>();
			Func<List<string>, World> With = L => { World y = Open(); if( L.Count == 0 ) return y; foreach( string k in L ) KindOrder.Flip( y.F, w, k ); return _Open( y ); };
			var Con = Console.Out;
			_Merge( Open(), sStore, null, nOnlyVol, sWorld, bSay, Best, Try );
			foreach( int nVol in Best.Keys.Where( v => Best[v] > 0 && Try[v].Count > 0 ).OrderBy( v => v ).ToList() ) {
				int nNow = Best[nVol];
				foreach( string sKey in Try[nVol].Distinct().ToList() ) {
					if( nNow == 0 ) break;
					var L = Flips.Concat( new[] { sKey } ).ToList(); var B2 = new Dictionary<int, int>(); var T2 = new Dictionary<int, List<string>>();
					Console.SetOut( TextWriter.Null ); try { _Merge( With( L ), sStore, null, nVol, sWorld, false, B2, T2 ); } finally { Console.SetOut( Con ); }
					Console.WriteLine( "  {0} turned over: {1} -> {2}", sKey, nNow, B2[nVol] );
					if( B2[nVol] < nNow ) { Flips = L; nNow = B2[nVol]; }
				}
			}
			// (and a volume done without asking what must be begun before what, which can lead the merge astray)
			foreach( int nVol in Best.Keys.Where( v => Best[v] > 0 ).OrderBy( v => v ).ToList() ) {
				var B2 = new Dictionary<int, int>(); var T2 = new Dictionary<int, List<string>>(); var B3 = new Dictionary<int, int>();
				Console.SetOut( TextWriter.Null );
				try { _Merge( With( Flips ), sStore, null, nVol, sWorld, false, B3, T2 ); s_NoNeeds.Add( nVol ); _Merge( With( Flips ), sStore, null, nVol, sWorld, false, B2, T2 ); } finally { Console.SetOut( Con ); }
				Console.WriteLine( "  volume {0} without the needs: {1} -> {2}", nVol, B3[nVol], B2[nVol] );
				if( B2[nVol] >= B3[nVol] ) s_NoNeeds.Remove( nVol );
			}
			if( Flips.Count > 0 ) Console.WriteLine( "{0}: turned over: {1}", sWorld, string.Join( " ", Flips ) );
			File.WriteAllLines( sFlips, Flips.Select( k => "#! listflip " + k ) );
			_Merge( With( Flips ), sStore, sOut, nOnlyVol, sWorld, bSay, new Dictionary<int, int>(), new Dictionary<int, List<string>>() );
		}
		static void _Merge( World x, string sStore, string sOut, int nOnlyVol, string sWorld, bool bSay, Dictionary<int, int> Score, Dictionary<int, List<string>> Try ) {
			var Have = _ReadStore( sStore ); int nPut = 0, nBadLine = 0;
			List<LJ> All = _Work( x );
			foreach( LJ a in All ) {
				s_Open = null; string s;
				if( a.Strip && Have.TryGetValue( a.Key, out s ) ) { if( _Take( a, _FromLine( a, s ) ) ) nPut++; else nBadLine++; }
				a.Right = a.Strip ? _Wrong( a, a.P, true ) == 0 : a.P.Zip( a.L.Want, ( p, q ) => p[0] == q[0] && p[1] == q[1] && p[2] == q[2] ).All( b => b );
			}
			s_Open = null; s_CutTris = s_sParents != null ? new HashSet<int>( _ParentOf( s_sParents, All ).Keys ) : null;
			if( s_sParents != null ) {
				int nWas = 0, nIs = 0; if( s_bKin ) _Kin( All, s_sParents, 3000, bSay, ref nWas, ref nIs );
				var ParA = _ParentOf( s_sParents, All ); var CuA = _Cuts( x, All, s_sParents, ParA, sWorld, false );
				foreach( LJ a in All.Where( a => a.Strip && a.Right ) ) { s_Open = null; a.Alts = _Units( a, new Rule( a, a.L.In.ToArray() ), ParA, CuA ).Where( u => u.Par >= 0 ).ToList(); nIs += a.Apart( a.K, a.P ); nWas += a.Alts.Count; } s_Open = null;
				Console.WriteLine( "{0}: cut triangles in the stripped lists not as the clipper files them: {1} of {2}", sWorld, nIs, nWas ); nWas = nIs; Console.WriteLine( "{0}: parents' pieces apart in the lists: {1} -> {2}", sWorld, nWas, nIs );
				// (kept for the next time)
				if( All.Any( a => a.Mended ) ) { foreach( LJ a in All.Where( a => a.Mended ) ) { string l = _Line( a ); Have[a.Key] = l.Split( new[] { ' ' }, 4 )[3]; } File.WriteAllLines( sStore, Have.OrderBy( h => h.Key, StringComparer.Ordinal ).Select( h => "#! listorder " + h.Key + " " + h.Value ) ); }
			}
			Console.WriteLine( "{0}: {1} lists, {2} from the store ({3} do not fit); not right: {4} stripped, {5} others", sWorld, All.Count, nPut, nBadLine, All.Count( a => a.Strip && !a.Right ), All.Count( a => !a.Strip && !a.Right ) );
			var AllMs = new List<Mat>(); bool bTie = s_nTie > 0 && s_sParents != null && sOut != null && (nOnlyVol < 0 || s_nSums > 0);
			int[][] E = LightPack.Neighbours( x.T ); Links Lk = new Links( x );
			foreach( int nVol in x.T.Select( t => t.Vol ).Distinct().OrderBy( v => v ).ToList() ) {
				if( nOnlyVol >= 0 && nVol != nOnlyVol ) continue;
				LightPack.Volume Vo = LightPack.Layout( x.T, E, nVol, x.Lumel );
				var Say = new List<string>(); int W, H; var Off = new Dictionary<RChart, double[]>();
				List<RChart> C = _Charts( x, nVol, Vo.Lumel, out W, out H, Say, Off );
				C = _Parted( x, C, Vo.Lumel, W, H, Off );
				// (a chart larger than its page is squeezed by pasm, and its offset not read: the volume's lists put right, its charts not asked)
				bool bRead = W > 0 && C.All( c => c.Whole );
				if( !bRead ) { Console.WriteLine( "{0} vol {1:00}: retail's charts not read ({2} of {3} off the grid)", sWorld, nVol, C.Count( c => !c.Whole ), C.Count ); C.Clear(); W = Math.Max( W, 16 ); H = Math.Max( H, 16 ); }
				foreach( RChart c in C ) foreach( RChart d in C ) if( d.V < c.V && d.U < c.U + c.W && c.U < d.U + d.W ) c.Under.Add( d );
				var Of = new Dictionary<int, RChart>(); foreach( RChart c in C ) foreach( int i in c.Tris ) Of[i] = c;
				Page Pg = new Page { Top = new int[W], W = W, H = H }; Tally Y = new Tally(); var Lists = All.Where( a => a.Vol == nVol ).ToList();
				var Firsts = new List<int>(); for( int i = 0; i < x.T.Count; i++ ) if( x.T[i].Vol == nVol && x.T[i].Index == 0 && !x.T[i].Back ) Firsts.Add( i );
				foreach( LJ a in Lists ) { int nLast = -1; foreach( int k in a.K ) { int nAt = Firsts.FindLastIndex( q => q <= a.T[k] ); if( nAt < nLast ) { Y.Mixed++; break; } nLast = nAt; } }
				var Ms = new List<Mat>(); var BadSeed = new HashSet<int>(); var Req = new Dictionary<int, HashSet<RChart>>(); foreach( RChart c in C ) foreach( int i in Lk.BadSeeds( c, nVol, Of, false ) ) BadSeed.Add( i );
				foreach( int i in Firsts ) {
					ApeMaterial am = x.F.Segments[x.T[i].Seg].Materials[x.T[i].Mtl]; int nTris = (int)am.NumIndices / 3; bool bTwo = am.Layers[0].TwoSided != 0;
					Mat m = new Mat { x = x, Vol = nVol, Seg = x.T[i].Seg, Mtl = x.T[i].Mtl, First = i, Tris = nTris, Two = bTwo, Say = bSay, Of = Of, BadSeed = BadSeed, Req = Req, Begin = Pg, Prio = s_bAsIs ? Enumerable.Range( 0, nTris ).ToArray() : null, Y = Y, Mine = Lists.Where( a => a.T.Any( t => t >= i && t < i + nTris * (bTwo ? 2 : 1) ) ).ToList() };
					var Wt = System.Diagnostics.Stopwatch.StartNew(); long nT0 = s_nTries; int nMv0 = Y.Moved; m.Run(); if( bSay && Wt.ElapsedMilliseconds > 500 ) Console.WriteLine( "    {0}.{1} {2}: {3} triangles, {4:0.0} s, {5} orders asked, {6} moves, {7} forced", nVol, m.Mtl, am.Layers[0].Texnames[0], nTris, Wt.Elapsed.TotalSeconds, s_nTries - nT0, Y.Moved - nMv0, m.Forced ); m.Say = false; Pg = m.End; Ms.Add( m );
				}
				int nSteps = 0, nOff0; foreach( Mat m in Ms ) Lk.Put( m ); nOff0 = Lk.Off( nVol, Of, null );
				if( !bRead ) nOff0 = 0;
				// (the charts still not retail's: those of their triangles that the links as they stand would not make them from)
				for( int nPass = 0, nLast = int.MaxValue; bRead && nPass < 6 && !s_NoNeeds.Contains( nVol ); nPass++ ) {
					int nHere = Lk.Off( nVol, Of, null ); if( nHere == 0 || nHere >= nLast ) break; nLast = nHere;
					var Bd = new List<int>(); Lk.Off( nVol, Of, Bd ); var Again = new HashSet<Mat>();
					foreach( RChart c in Bd.Where( i => Of.ContainsKey( i ) ).Select( i => Of[i] ).Distinct().ToList() ) { Lk.Needs( c, nVol, Of, BadSeed, Req ); foreach( int i in c.Tris ) foreach( Mat m in Ms ) if( i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) ) Again.Add( m ); }
					foreach( Mat m in Ms ) if( Again.Contains( m ) ) {
						var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced; Page KeepE = m.End; int nWas = Lk.Off( nVol, Of, null );
						m.Run(); Lk.Put( m );
						if( m.Forced + m.BackForced > nF + nB || Lk.Off( nVol, Of, null ) > nWas ) { for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.End = KeepE; Lk.Put( m ); }
					}
				}
				int nOff = !bRead ? 0 : _Link( x, nVol, Ms, Lk, Of, bSay, ref nSteps );
				if( s_nWalk > 0 ) {
					foreach( Mat m in Ms.Where( m => m.Forced > 0 ).ToList() ) nOff = _Walk( m, Lk, nVol, Of, s_nWalk, bSay );
					if( nOff > 0 ) {
						var Bd = new List<int>(); Lk.Off( nVol, Of, Bd );
						foreach( Mat m in Ms.Where( m => Bd.Any( i => i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) ) ).ToList() ) { if( nOff == 0 ) break; nOff = _Mix( m, Lk, nVol, Of, s_nWalk / 2, bSay ); if( nOff == 0 ) break; int z = _Walk( m, Lk, nVol, Of, s_nWalk, bSay ); nOff = Lk.Off( nVol, Of, null ); }
					}
				}
				if( bSay && nOff > 0 ) { var Bd = new List<int>(); Lk.Off( nVol, Of, Bd ); Console.WriteLine( "      left:" ); foreach( int i in Bd.Distinct().Take( 24 ) ) Lk.Tell( i, Of ); }
				var Off2 = new List<int>(); if( bRead ) Lk.Off( nVol, Of, Off2 );
				Score[nVol] = nOff + 1000 * Ms.Sum( m => m.Forced + m.BackForced );
				Try[nVol] = Ms.Where( m => m.Two && (m.Forced + m.BackForced > 0 || Off2.Any( i => i >= m.First && i < m.First + 2 * m.Tris )) ).Select( m => m.Mine.Count == 0 ? null : m.Mine[0].Key.Substring( 0, m.Mine[0].Key.LastIndexOf( '.' ) ) ).Where( k => k != null ).ToList();
				AllMs.AddRange( Ms );
				foreach( Mat m in Ms ) { if( !bTie ) m.Write(); Y.Mats++; Y.Forced += m.Forced; Y.BackForced += m.BackForced; }
				if( bSay && !bTie ) Lk.Check( nVol, x.F );
				if( nOff0 > 0 ) Console.WriteLine( "    triangles in charts not retail's: {0} -> {1} ({2} tried)", nOff0, nOff, nSteps );
				Console.WriteLine( "{0} vol {1:00}: {2} charts, {3} materials: {4} charts out of place ({5} by backs), {6} moves inside lists, {7} lists over two materials out of order", sWorld, nVol, C.Count, Y.Mats, Y.Forced + Y.BackForced, Y.BackForced, Y.Moved, Y.Mixed );
			}
			if( bTie ) {
				if( s_nTie > 200 ) _Tie( x, AllMs, All, Lk, s_sParents, s_nTie, sWorld, bSay ); else _Globe( x, AllMs, All, Lk, s_sParents, (int)s_nTie, sWorld, bSay );
				if( s_sParents != null ) _Agree( x, AllMs, All, Lk, s_sParents, sWorld, bSay );
				if( s_nKeys > 0 ) _KeyKinds( x, AllMs, All, Lk, s_sParents, s_nKeys, sWorld, bSay );
				if( s_nSums > 0 ) _Sums( x, AllMs, All, Lk, s_sParents, s_nSums, sWorld, bSay ); { int nBad = 0; foreach( var g in AllMs.GroupBy( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) ) ) { int nC; _Rank( x, g.Select( m => m.M.Select( n => m.First + n ).ToList() ), _ParentOf( s_sParents, All ), null, new Random( 1 ), out nC ); nBad += nC; } Console.WriteLine( "{0}: after the averages {1} circles by the volumes", sWorld, nBad ); }
				if( s_sParents != null && s_nSums > 0 ) _Agree( x, AllMs, All, Lk, s_sParents, sWorld, bSay ); foreach( Mat m in AllMs ) m.Write(); s_Only = null;
				// (the lists' orders kept for the next time)
				foreach( LJ a in All.Where( a => a.Strip && a.Right ) ) Have[a.Key] = _Line( a ).Split( new[] { ' ' }, 4 )[3];
				File.WriteAllLines( sStore, Have.OrderBy( h => h.Key, StringComparer.Ordinal ).Select( h => "#! listorder " + h.Key + " " + h.Value ) );
			}
			if( sOut != null ) File.WriteAllBytes( Path.Combine( sOut, sWorld + ".wld" ), x.F.Write() );
		}

		// The lines that give a base source (no "#! order" lines, "#! kinds direct") the order of a target one: a "#! listorder" for each list and
		// a "#! listmix" for each material that lie otherwise...
		static void _Lines( World a, World b, string sFile, string sWorld ) {
			var Out = new List<string>(); int nL = 0, nM = 0, nNot = 0; var Base = _Work( b ).ToDictionary( l => l.Key );
			Action<string, IEnumerable<string>> Add = ( sHead, Refs ) => { string s = sHead; foreach( string r in Refs ) { if( s.Length + r.Length > 4000 ) { Out.Add( s ); s = sHead; } s += " " + r; } Out.Add( s ); };
			foreach( var g in _Work( a ).GroupBy( l => l.Key.Substring( 0, l.Key.LastIndexOf( '.' ) ) ) ) {
				foreach( LJ l in g ) {
					LJ o; if( !Base.TryGetValue( l.Key, out o ) || o.P.Count != l.P.Count ) { nNot++; Console.WriteLine( "  {0} {1}: not in the base as it is here", sWorld, l.Key ); continue; }
					if( l.P.Zip( o.P, ( p, q ) => p.SequenceEqual( q ) ).All( z => z ) ) continue;
					if( l.L.M.M.Layers[0].TwoSided != 0 ) { nNot++; Console.WriteLine( "  {0} {1}: two-sided, in another order than the base's", sWorld, l.Key ); continue; }
					string[] s = _Line( l ).Split( new[] { ' ' }, 4 ); Add( "#! listorder " + l.Key, s[3].Split( ' ' ) ); nL++;
				}
				if( g.Count() < 2 || g.Any( l => !Base.ContainsKey( l.Key ) ) ) continue;
				var Now = KindOrder.MixOf( g.Select( l => l.L ).ToList() ); if( Now.SequenceEqual( KindOrder.MixOf( g.Select( l => Base[l.Key].L ).ToList() ) ) ) continue;
				var R = new List<string>(); for( int i = 0; i < Now.Count; ) { int j = i; while( j < Now.Count && Now[j] == Now[i] ) j++; R.Add( j - i == 1 ? Now[i].ToString() : Now[i] + "x" + (j - i) ); i = j; }
				Add( "#! listmix " + g.Key, R ); nM++;
			}
			File.WriteAllLines( sFile, Out );
			Console.WriteLine( "{0}: {1} lists and {2} materials' mixtures, {3} lines, {4} characters; {5} lists left out", sWorld, nL, nM, Out.Count, Out.Sum( s => s.Length + 1 ), nNot );
		}

		// (lab: lmjoint -hidden <mst> <dir> <world>...: materials of one side here whose triangles all have another the other way round on their corners, or whose lists
		// have it on nearly all: a two-sided one the decompile did not see, cut triangles falling into other fans on the back)
		static int _Hidden( string sMst, string sDir, IEnumerable<string> Ws ) {
			using( Mst M = new Mst( sMst ) ) foreach( string sWorld in Ws ) {
				XbWorld w = XbWorld.Read( M, M.Find( sWorld + ".wld" ) ); ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( sDir, sWorld + ".wld" ) ) );
				foreach( var g in KindOrder.Lists( f, w ).Where( l => l.M.M.Layers[0].TwoSided == 0 ).GroupBy( l => l.M.Vol + "." + l.M.Compiled ) ) {
					Func<Vec3, string> S = p => Math.Round( p.X * 100 ) + "," + Math.Round( p.Y * 100 ) + "," + Math.Round( p.Z * 100 ); Func<string, string, string, string> Rot = ( a, b, c ) => { var q = new[] { a + "|" + b + "|" + c, b + "|" + c + "|" + a, c + "|" + a + "|" + b }; Array.Sort( q, StringComparer.Ordinal ); return q[0]; };
					var Has = new HashSet<string>(); var T = new List<string[]>(); foreach( var l in g ) foreach( int[] t in l.Want ) { var p = t.Select( i => S( l.Mesh.GetVertex( l.C.VB, i ).Pos ) ).ToArray(); T.Add( p ); Has.Add( Rot( p[0], p[1], p[2] ) ); }
					int n = T.Count( p => Has.Contains( Rot( p[1], p[0], p[2] ) ) ); if( n > 0 ) Console.WriteLine( "{0} {1} {2}: {3} triangles in lists of {4}, {5} strips, {6} have their back", sWorld, g.Key, g.First().M.M.Layers[0].Texnames[0], T.Count, string.Join( "+", g.Select( l => l.Want.Count ) ), g.Sum( l => l.C.Strips.Count ), n );
				}
			}
			return 0;
		}
		// (lab: lmjoint -fronts <mst> <dir> <world>: the collision triangles of each two-sided material, as its fronts here are wound and the other way)
		static int _Fronts( string sMst, string sDir, string sWorld ) {
			using( Mst M = new Mst( sMst ) ) {
				XbWorld w = XbWorld.Read( M, M.Find( sWorld + ".wld" ) ); ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( sDir, sWorld + ".wld" ) ) );
				foreach( var g in KindOrder.Lists( f, w ).Where( l => l.M.M.Layers[0].TwoSided != 0 ).GroupBy( l => l.M.Vol + "." + l.M.Compiled ) ) {
					XbMesh Mesh = g.First().Mesh; var Coll = new Dictionary<string, XbCollTri>(); foreach( XbCollTri t in Mesh.CollTris ) Coll[t.VB + "/" + Decompile._RotKey( t.Idx[0], t.Idx[2], t.Idx[1] )] = t;
					var Fc = new Dictionary<string, List<XbCollTri>>(); int nFirst = 0, nLater = 0, nApart = 0;
					foreach( var l in g ) for( int k = 0; k < l.In.Count; k++ ) { XbCollTri t; if( !Coll.TryGetValue( l.C.VB + "/" + Decompile._RotKey( l.In[k][0], l.In[k][1], l.In[k][2] ), out t ) ) continue; string q = l.FromM[k].Idx + "/" + l.From[k]; List<XbCollTri> h; if( !Fc.TryGetValue( q, out h ) ) Fc[q] = h = new List<XbCollTri> { null, null }; h[l.Back[k] ? 1 : 0] = t; }
					var Bad = new List<string>(); foreach( var kv in Fc ) { XbCollTri a = kv.Value[0], b = kv.Value[1]; if( a == null || b == null || a.Tree != b.Tree || a.Node != b.Node || a.Packet != b.Packet ) nApart++; else if( a.Order < b.Order ) nFirst++; else { nLater++; Bad.Add( kv.Key ); } }
					int nF = 0, nB = 0, nFc = 0, nBc = 0; foreach( var l in g ) for( int k = 0; k < l.In.Count; k++ ) { bool b = Coll.ContainsKey( l.C.VB + "/" + Decompile._RotKey( l.In[k][0], l.In[k][1], l.In[k][2] ) ); if( l.Back[k] ) { nB++; if( b ) nBc++; } else { nF++; if( b ) nFc++; } }
					Console.WriteLine( "{0} {1} {2}: fronts {3}, collide {4}; backs {5}, collide {6}; front first in the packet {7}, back first {8}, in two packets {9} {10}", sWorld, g.Key, g.First().M.M.Layers[0].Texnames[0], nF, nFc, nB, nBc, nFirst, nLater, nApart, string.Join( " ", Bad.Take( 12 ) ) );
				}
			}
			return 0;
		}
		// (lab: lmjoint -at <.wld> <x,y,z>: the triangles of a source with a corner there)
		static int _At( string sFile, string sAt ) {
			float[] q = sAt.Split( ',' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) );
			for( int s = 0; s < f.Segments.Count; s++ ) for( int m = 0; m < f.Segments[s].Materials.Count; m++ ) { ApeSegment sg = f.Segments[s]; ApeMaterial a = sg.Materials[m]; for( int n = 0; n < a.NumIndices / 3; n++ ) { var P = Enumerable.Range( 0, 3 ).Select( c => sg.Verts[(int)sg.Indices[(int)a.FirstIndex + n * 3 + c]].Pos ).ToArray(); if( P.Any( p => Math.Abs( p.X - q[0] ) + Math.Abs( p.Y - q[1] ) + Math.Abs( p.Z - q[2] ) < 0.02 ) ) Console.WriteLine( "{0}.{1}:{2} {3} {4}", sg.Name, m, n, a.Layers[0].Texnames[0], string.Join( " ", P.Select( p => string.Format( "({0:0.###},{1:0.###},{2:0.###})", p.X, p.Y, p.Z ) ) ) + "  n " + string.Join( " ", Enumerable.Range( 0, 3 ).Select( c => { Vec3 w = sg.Verts[(int)sg.Indices[(int)a.FirstIndex + n * 3 + c]].Norm; return string.Format( "({0:0.##},{1:0.##},{2:0.##})", w.X, w.Y, w.Z ); } ) ) ); } }
			return 0;
		}

		// lmjoint -objs <labels> <parents> <out>: a list numbers its vertices as the source first uses them, so the objects of the source lie in it in the order of
		// their lowest own vertices.  A line a list: its key, texture, then <object>:<lowest>-<highest>:<triangles> ... by the lowest; "?" what has no label...
		static void _Objs( World x, string sLabels, string sParents, string sOut, string sWorld ) {
			var IC = System.Globalization.CultureInfo.InvariantCulture; Func<float[], string> Key = p => string.Join( "|", Enumerable.Range( 0, 3 ).Select( c => p[c * 3].ToString( "R", IC ) + "," + p[c * 3 + 1].ToString( "R", IC ) + "," + p[c * 3 + 2].ToString( "R", IC ) ).OrderBy( q => q, StringComparer.Ordinal ) );
			var Lab = new Dictionary<string, List<string[]>>(); foreach( string l in File.ReadAllLines( sLabels ) ) { string[] q = l.Split( '\t' ); string k = q[1] + "|" + Key( q[5].Split( ' ' ).Select( v => float.Parse( v, IC ) ).ToArray() ); List<string[]> h; if( !Lab.TryGetValue( k, out h ) ) Lab[k] = h = new List<string[]>(); h.Add( q ); }
			var All = _Work( x ); var Par = _ParentOf( sParents, All ); var PLines = File.ReadAllLines( sParents ).Select( l => l.Split( '\t' )[0].Split( ' ' ).Select( v => float.Parse( v, IC ) ).ToArray() ).ToArray(); int nNone = 0, nAll = 0;
			using( var W = new StreamWriter( sOut ) ) foreach( LJ a in All ) {
				s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); string sTex = a.L.M.M.Layers[0].Texnames[0].ToLowerInvariant(); var Lo = new Dictionary<string, int[]>();
				for( int k = 0; k < a.L.In.Count; k++ ) {
					nAll++; int p; float[] P = a.T[k] >= 0 && Par.TryGetValue( a.T[k], out p ) ? PLines[p] : a.L.In[k].SelectMany( i => { Vec3 v = Decompile._VPos( a.L.Mesh, a.L.C.VB, i ); return new[] { v.X, v.Y, v.Z }; } ).ToArray();
					List<string[]> h; string o = "?"; if( Lab.TryGetValue( sTex + "|" + Key( P ), out h ) ) o = h[0][3]; else nNone++;
					int[] e; if( !Lo.TryGetValue( o, out e ) ) Lo[o] = e = new[] { int.MaxValue, -1, 0 }; e[2]++; foreach( int v in Ru.V[k] ) if( v >= 0 ) { e[0] = Math.Min( e[0], v ); e[1] = Math.Max( e[1], v ); }
				}
				W.WriteLine( a.Key + "\t" + sTex + "\t" + (a.Two ? 2 : a.Strip ? 1 : 0) + "\t" + string.Join( " ", Lo.OrderBy( q => q.Value[0] ).Select( q => q.Key + ":" + q.Value[0] + "-" + q.Value[1] + ":" + q.Value[2] ) ) );
			}
			Console.WriteLine( "{0}: {1} of {2} triangles without a label", sWorld, nNone, nAll );
		}

		public static int Run( string[] asArgs ) {
			// (lab: lmjoint -texels <mst> <texture> <x> <y>: 8 by 8 texels about a place)
			if( asArgs.Length > 5 && asArgs[1] == "-texels" ) { using( Mst M = new Mst( asArgs[2] ) ) { MstEntry e = M.Find( asArgs[3] + ".tga" ); XbTex T = XbTex.Decode( M.Read( e ) ); int x0 = int.Parse( asArgs[4] ) / 4 * 4 - 4, y0 = int.Parse( asArgs[5] ) / 4 * 4 - 4; for( int y = Math.Max( 0, y0 ); y < Math.Min( T.Height, y0 + 12 ); y++ ) Console.WriteLine( "{0,4}: {1}", y, string.Join( " ", Enumerable.Range( Math.Max( 0, x0 ), 12 ).Select( q => { uint n = T.ARGB[y * T.Width + q]; return string.Format( "{0,3}/{1,3}/{2,3}", (n >> 16) & 255, (n >> 8) & 255, n & 255 ); } ) ) ); } return 0; }
			// (lab: lmjoint -unalpha <.wld> <file with a "#! walk alpha" line>: the art's alphas put on the undrawn materials' corners as well, by their 255ths)
			if( asArgs.Length > 3 && asArgs[1] == "-unalpha" ) {
				var Tab = new Dictionary<int, float>(); foreach( string l in File.ReadAllLines( asArgs[3] ).Where( l => l.StartsWith( "#! walk alpha " ) ) ) foreach( string q in l.Substring( 14 ).Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) { string[] b = q.Split( '=' ); int n; float v; if( b.Length == 2 && int.TryParse( b[0], out n ) && float.TryParse( b[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v ) ) Tab[n] = v; }
				ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[2] ) ); int nPut = 0; foreach( ApeSegment sg in f.Segments ) { var Done = new HashSet<uint>(); foreach( ApeMaterial m in sg.Materials.Where( m => ((m.Flags | m.Commands.Flags) & 1u) != 0 ) ) for( int i = 0; i < m.NumIndices; i++ ) { uint k = sg.Indices[(int)m.FirstIndex + i]; float v; ApeVert x = sg.Verts[(int)k]; if( Done.Add( k ) && Tab.TryGetValue( (int)Math.Round( x.A * 255 ), out v ) && x.A != v ) { x.A = v; nPut++; } } }
				File.WriteAllBytes( asArgs[2], f.Write() ); Console.WriteLine( "{0}: {1} undrawn corners given the art's alpha, {2} alphas told", asArgs[2], nPut, Tab.Count ); return 0;
			}
			// (lab: lmjoint -near <mst> <world> <nine coordinates>: how far the triangle's bounding sphere is from touching each volume's cells: below 0 it touches)
			if( asArgs.Length > 12 && asArgs[1] == "-near" ) { using( Mst M = new Mst( asArgs[2] ) ) { XbWorld w = XbWorld.Read( M, M.Find( asArgs[3] + ".wld" ) ); double[] q = asArgs.Skip( 4 ).Take( 9 ).Select( z => double.Parse( z, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); double B = 0; int e0 = 0; for( int e = 0; e < 3; e++ ) { double d = 0; for( int c = 0; c < 3; c++ ) d += Math.Pow( q[e * 3 + c] - q[(e + 1) % 3 * 3 + c], 2 ); if( d > B ) { B = d; e0 = e; } } double[] C = Enumerable.Range( 0, 3 ).Select( c => (q[e0 * 3 + c] + q[(e0 + 1) % 3 * 3 + c]) / 2 ).ToArray(); double r = Math.Sqrt( B ) / 2, r3 = Math.Sqrt( Enumerable.Range( 0, 3 ).Sum( c => Math.Pow( C[c] - q[(e0 + 2) % 3 * 3 + c], 2 ) ) ); if( r3 > r ) r = r3; r *= 1.001; Console.WriteLine( "centre {0} radius {1}", string.Join( " ", C ), r );
				foreach( var g in w.Cells.GroupBy( c => c.Volume ) ) Console.WriteLine( "  volume {0}: {1:0.####}", g.Key, -g.Max( c => c.Planes.Min( p => (C[0] - p.Point.X) * p.Normal.X + (C[1] - p.Point.Y) * p.Normal.Y + (C[2] - p.Point.Z) * p.Normal.Z + r ) ) ); } return 0; }
			// (lab: lmjoint -edges <mst> <whole .wld> <world> <volume> <length>: triangles of the source with an edge that long on a side of the volume's cells, within it)
			if( asArgs.Length > 6 && asArgs[1] == "-edges" ) { using( Mst M = new Mst( asArgs[2] ) ) {
				XbWorld w = XbWorld.Read( M, M.Find( asArgs[4] + ".wld" ) ); ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[3] ) ); int nVol = int.Parse( asArgs[5] ); double fLen = double.Parse( asArgs[6], System.Globalization.CultureInfo.InvariantCulture ), fTol = asArgs.Length > 7 ? double.Parse( asArgs[7], System.Globalization.CultureInfo.InvariantCulture ) : 0.02; Func<XbPlane, Vec3, double> D = ( pl, v ) => ((double)v.X - pl.Point.X) * pl.Normal.X + ((double)v.Y - pl.Point.Y) * pl.Normal.Y + ((double)v.Z - pl.Point.Z) * pl.Normal.Z;
				foreach( var c in w.Cells.Where( c => c.Volume == nVol ) ) foreach( XbPlane pl in c.Planes ) foreach( ApeSegment sg in f.Segments ) for( int m = 0; m < sg.Materials.Count; m++ ) { ApeMaterial a = sg.Materials[m]; for( int n = 0; n < a.NumIndices / 3; n++ ) { Vec3[] v = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)a.FirstIndex + n * 3 + k]].Pos ).ToArray(); for( int e = 0; e < 3; e++ ) { Vec3 p = v[e], q = v[(e + 1) % 3], o = v[(e + 2) % 3]; double d0 = D( pl, p ), d1 = D( pl, q ), l = Math.Sqrt( Math.Pow( (double)p.X - q.X, 2 ) + Math.Pow( (double)p.Y - q.Y, 2 ) + Math.Pow( (double)p.Z - q.Z, 2 ) ); if( Math.Abs( d0 ) > fTol || Math.Abs( d1 ) > fTol || l < fLen ) continue; Vec3 mid = new Vec3( (p.X + q.X) / 2, (p.Y + q.Y) / 2, (p.Z + q.Z) / 2 ); if( !c.Planes.All( z => D( z, mid ) > -fTol - 0.05 ) && !c.Planes.All( z => D( z, mid ) < fTol + 0.05 ) ) continue; Console.WriteLine( "{0} {1}:{2} {3} flags {4:x}: edge {5:0.#} long, off the plane {6:0.######} {7:0.######}, third corner {8:0.###}: {9}", sg.Name, m, n, a.Layers[0].Texnames[0], a.Flags | a.Commands.Flags, l, d0, d1, D( pl, o ), string.Join( " ", v.Select( z => string.Format( "({0:0.###},{1:0.###},{2:0.###})", z.X, z.Y, z.Z ) ) ) ); } } }
			} return 0; }
			if( asArgs.Length > 5 && asArgs[1] == "-putfronts" ) { using( Mst M = new Mst( asArgs[2] ) ) foreach( string s in asArgs.Skip( 5 ) ) { ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[3], s + ".wld" ) ) ); Console.WriteLine( "{0}: {1}", s, KindOrder.Fronts( f, XbWorld.Read( M, M.Find( s + ".wld" ) ) ) ); File.WriteAllBytes( Path.Combine( asArgs[4], s + ".wld" ), f.Write() ); } return 0; }
			if( asArgs.Length > 4 && asArgs[1] == "-hidden" ) return _Hidden( asArgs[2], asArgs[3], asArgs.Skip( 4 ) );
			if( asArgs.Length > 4 && asArgs[1] == "-fronts" ) return _Fronts( asArgs[2], asArgs[3], asArgs[4] );
			if( asArgs.Length > 3 && asArgs[1] == "-at" ) return _At( asArgs[2], asArgs[3] );
			Func<string, int> Opt = s => Array.IndexOf( asArgs, s );
			bool bAll = Opt( "-v" ) > 0;
			using( Mst M = new Mst( asArgs[1] ) ) {
				string sWorld = asArgs[3]; XbWorld w = XbWorld.Read( M, M.Find( sWorld + ".wld" ) );
				string sFile = Path.Combine( asArgs[2], sWorld + ".wld" );
				World x = _Open( ApeFile.Read( File.ReadAllBytes( sFile ) ), Path.ChangeExtension( sFile, ".aid" ), M, w );
				s_bSay = bAll; s_bAnneal = Opt( "-anneal" ) > 0; if( Opt( "-ms" ) > 0 ) StripInvert.MaxMs = int.Parse( asArgs[Opt( "-ms" ) + 1] );
				if( Opt( "-twins" ) > 0 ) {
					// (lab: a compiled list's triangles and where each one's reverse lies)
					string[] asK = asArgs[Opt( "-twins" ) + 1].Split( '.' ); var Two = _Work( x ).Where( l => l.Key.StartsWith( asK[0] + "." + asK[1] + "." ) ).ToList();
					foreach( LJ l in Two ) for( int k = 0; k < l.L.Want.Count; k++ ) {
						Vec3[] p = l.L.Want[k].Select( i => l.L.Mesh.GetVertex( l.L.C.VB, i ).Pos ).ToArray(); string sAt = "";
						foreach( LJ l2 in Two ) for( int k2 = 0; k2 < l2.L.Want.Count; k2++ ) {
							Vec3[] q = l2.L.Want[k2].Select( i => l2.L.Mesh.GetVertex( l2.L.C.VB, i ).Pos ).ToArray();
							for( int r = 0; r < 3; r++ ) if( Enumerable.Range( 0, 3 ).All( c => { Vec3 d = q[(r + 3 - c) % 3]; return Math.Abs( d.X - p[c].X ) + Math.Abs( d.Y - p[c].Y ) + Math.Abs( d.Z - p[c].Z ) < 0.002; } ) ) sAt += " " + l2.Key + "[" + k2 + "] r" + r;
						}
						Console.WriteLine( "{0}[{1}] {2} v{3}: reverse{4}", l.Key, k, string.Join( " ", p.Select( v => string.Format( "({0:0.##},{1:0.##},{2:0.##})", v.X, v.Y, v.Z ) ) ), string.Join( ",", l.L.Want[k] ), sAt );
					}
					return 0;
				}
				if( Opt( "-walk" ) > 0 ) s_nWalk = int.Parse( asArgs[Opt( "-walk" ) + 1] );
				if( Opt( "-bare" ) > 0 ) s_nBare = long.Parse( asArgs[Opt( "-bare" ) + 1] );
				s_bAsIs = Opt( "-asis" ) > 0;
				if( Opt( "-altsof" ) > 0 ) s_AltsOf = new HashSet<string>( asArgs[Opt( "-altsof" ) + 1].Split( ',' ) );
				if( Opt( "-alts" ) > 0 ) s_nAlts = int.Parse( asArgs[Opt( "-alts" ) + 1] );
				if( Opt( "-sums" ) > 0 ) s_nSums = int.Parse( asArgs[Opt( "-sums" ) + 1] );
				if( Opt( "-segsecs" ) > 0 ) s_nSegSecs = int.Parse( asArgs[Opt( "-segsecs" ) + 1] );
				if( Opt( "-keys" ) > 0 ) s_nKeys = int.Parse( asArgs[Opt( "-keys" ) + 1] );
				if( Opt( "-tie" ) > 0 ) s_nTie = long.Parse( asArgs[Opt( "-tie" ) + 1] );
				if( Opt( "-kin" ) > 0 ) s_sParents = asArgs[Opt( "-kin" ) + 1];
				if( Opt( "-whole" ) > 0 ) { int nC; ApeFile Wh = _MakeWhole( x, asArgs[Opt( "-whole" ) + 1], sWorld, bAll, out nC ); string sO = asArgs[Opt( "-whole" ) + 2]; Directory.CreateDirectory( sO ); File.WriteAllBytes( Path.Combine( sO, sWorld + ".wld" ), Wh.Write() ); File.Copy( Path.ChangeExtension( sFile, ".aid" ), Path.Combine( sO, sWorld + ".aid" ), true ); return 0; }
				// (lab: -orders <parents> <list> <a,b,c>: in which orders retail's list lets these compiled triangles stand, with one order for each)
				if( Opt( "-orders" ) > 0 ) {
					var AllO = _Work( x ); string sPar = asArgs[Opt( "-orders" ) + 1]; var ParO = _ParentOf( sPar, AllO ); var CuO = _Cuts( x, AllO, sPar, ParO, sWorld, false ); LJ a = AllO.First( q => q.Key == asArgs[Opt( "-orders" ) + 2] ); int[] an = asArgs[Opt( "-orders" ) + 3].Split( ',' ).Select( int.Parse ).ToArray();
					int[] ak = an.Select( n => a.L.In.FindIndex( t => Decompile._RotKey( t[0], t[1], t[2] ) == Decompile._RotKey( a.L.Want[n][0], a.L.Want[n][1], a.L.Want[n][2] ) ) ).ToArray(); int[] At = new int[a.K.Count]; for( int z = 0; z < a.K.Count; z++ ) At[a.K[z]] = z; var Rng = new Random( 3 ); var Had = new Dictionary<string, int>(); int nRight = 0;
					for( int n = 0; n < (Opt( "-runs" ) > 0 ? int.Parse( asArgs[Opt( "-runs" ) + 1] ) : 300); n++ ) {
						int nBy = 1 << Rng.Next( 6 ); int[] Nr = At.Select( z => z * 4 + Rng.Next( 4 * nBy ) ).ToArray(); if( n % 2 == 1 ) { int nLo = ak.Min( k => Nr[k] ); foreach( int k in ak.OrderBy( k => Rng.Next() ) ) Nr[k] = nLo++; }
						string s2; List<int[]> P = _SolveUnits( a, ParO, CuO, 400, Rng.Next(), out s2, k => Nr[k] ); s_Open = null; if( P == null ) continue; nRight++; LJ b = new LJ { L = a.L, K = a.K, P = a.P }; _Take( b, P ); string sO = string.Join( " ", ak.Select( ( k, z ) => new { z, i = b.K.IndexOf( k ) } ).OrderBy( q => q.i ).Select( q => an[q.z] ) ); int c; Had.TryGetValue( sO, out c ); Had[sO] = c + 1; if( c == 0 ) { b.Key = a.Key; Console.WriteLine( "  {0}: {1}", sO, _Line( b ) ); }
					}
					Console.WriteLine( "{0} {1}: {2} orders right; {3}", sWorld, a.Key, nRight, string.Join( ", ", Had.Select( q => q.Key + " x" + q.Value ) ) ); return 0;
				}
				if( Opt( "-parfronts" ) > 0 ) { _ParFronts( x, asArgs[Opt( "-parfronts" ) + 1], asArgs[Opt( "-parfronts" ) + 2], sWorld ); return 0; }
				if( Opt( "-twos" ) > 0 ) { _TwosAll( x, asArgs[Opt( "-twos" ) + 1], asArgs[Opt( "-twos" ) + 2], Opt( "-runs" ) > 0 ? long.Parse( asArgs[Opt( "-runs" ) + 1] ) : 60000, sWorld ); return 0; }
				if( Opt( "-units" ) > 0 ) { _UnitsAll( x, asArgs[Opt( "-units" ) + 1], asArgs[Opt( "-units" ) + 2], Opt( "-max" ) > 0 ? int.Parse( asArgs[Opt( "-max" ) + 1] ) : 300, Opt( "-runs" ) > 0 ? long.Parse( asArgs[Opt( "-runs" ) + 1] ) : 60000, sWorld ); return 0; }
				if( Opt( "-interleave" ) > 0 ) { if( Opt( "-fix" ) > 0 ) s_FixI = new HashSet<int>( asArgs[Opt( "-fix" ) + 1].Split( ',' ).Select( int.Parse ) ); if( Opt( "-back" ) > 0 ) s_nBackI = int.Parse( asArgs[Opt( "-back" ) + 1] ); if( Opt( "-from" ) > 0 ) s_nFromI = int.Parse( asArgs[Opt( "-from" ) + 1] ); if( Opt( "-seed" ) > 0 ) s_nSeedI = int.Parse( asArgs[Opt( "-seed" ) + 1] ); _Interleave( x, asArgs[Opt( "-interleave" ) + 1], asArgs[Opt( "-interleave" ) + 2].Split( ',' ).Select( int.Parse ).ToArray(), asArgs[Opt( "-interleave" ) + 3], Opt( "-runs" ) > 0 ? long.Parse( asArgs[Opt( "-runs" ) + 1] ) : 2000000 ); return 0; }
				// (lab: -listof <out>: each source triangle's compiled list: segment, material, triangle, list)
				if( Opt( "-listof" ) > 0 ) { File.WriteAllLines( asArgs[Opt( "-listof" ) + 1], _Work( x ).SelectMany( a => a.T.Where( i => i >= 0 ).Select( i => string.Format( "{0} {1} {2} {3}", x.T[i].Seg, x.T[i].Mtl, x.T[i].Index, a.Key ) ) ) ); return 0; }
				if( Opt( "-objs" ) > 0 ) { _Objs( x, asArgs[Opt( "-objs" ) + 1], asArgs[Opt( "-objs" ) + 2], asArgs[Opt( "-objs" ) + 3], sWorld ); return 0; }
				// (lab: -offs: each compiled material's average position against the source order's, no search; then the segments')
				if( Opt( "-offs" ) > 0 ) {
					var AllA = _Work( x ); var ByA = AllA.ToDictionary( a => a.L.C ); int nOf = 0, nBad = 0;
					foreach( var g in AllA.GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ) ) {
						LJ a0 = g.First(); XbMaterial Mt = a0.L.Mesh.Materials[a0.L.M.Compiled]; if( Mt.Clusters.Any( c => !ByA.ContainsKey( c ) ) ) continue; bool bBox; int nOff = _SumOff( a0.L.Mesh, Mt, c => ByA[c].P, out bBox ); nOf++;
						if( nOff != 0 ) { nBad++; Console.WriteLine( "  off {0} {1} {2} by {3}", g.Key, a0.L.M.Tex, g.Sum( a => a.K.Count ), nOff ); }
					}
					Console.WriteLine( "{0}: averages retail's in {1} of {2} materials", sWorld, nOf - nBad, nOf ); _SegCheck( x, sWorld ); return 0;
				}
				if( Opt( "-seg" ) > 0 ) { _SegCheck( x, sWorld ); return 0; }
				if( Opt( "-cuts" ) > 0 ) { _CutCheck( x, asArgs[Opt( "-cuts" ) + 1], sWorld, bAll ); return 0; }
				if( Opt( "-world" ) > 0 ) { _WorldCheck( x, asArgs[Opt( "-world" ) + 1], sWorld, bAll ); return 0; }
				if( Opt( "-parents" ) > 0 ) { _ParentCheck( x, asArgs[Opt( "-parents" ) + 1], sWorld, bAll ); return 0; }
				if( Opt( "-lines" ) > 0 ) {
					string sBase = Path.Combine( asArgs[Opt( "-lines" ) + 1], sWorld + ".wld" );
					_Lines( x, _Open( ApeFile.Read( File.ReadAllBytes( sBase ) ), Path.ChangeExtension( sBase, ".aid" ), M, w ), asArgs[Opt( "-lines" ) + 2], sWorld );
					return 0;
				}
				if( Opt( "-solve" ) > 0 ) {
					_SolveAll( x, asArgs[Opt( "-solve" ) + 1], Opt( "-max" ) > 0 ? int.Parse( asArgs[Opt( "-max" ) + 1] ) : 300, Opt( "-min" ) > 0 ? int.Parse( asArgs[Opt( "-min" ) + 1] ) : 0, Opt( "-try" ) > 0 ? int.Parse( asArgs[Opt( "-try" ) + 1] ) : 0, Opt( "-vol" ) > 0 ? int.Parse( asArgs[Opt( "-vol" ) + 1] ) : -1, sWorld );
					return 0;
				}
				if( Opt( "-merge" ) > 0 ) {
					string sOut = asArgs[Opt( "-out" ) + 1]; Directory.CreateDirectory( sOut );
					_MergeAll( () => _Open( ApeFile.Read( File.ReadAllBytes( sFile ) ), Path.ChangeExtension( sFile, ".aid" ), M, w ), w, asArgs[Opt( "-merge" ) + 1], sOut, Opt( "-vol" ) > 0 ? int.Parse( asArgs[Opt( "-vol" ) + 1] ) : -1, sWorld, bAll, Path.Combine( sOut, sWorld + ".flips" ) );
					File.Copy( Path.ChangeExtension( sFile, ".aid" ), Path.Combine( sOut, sWorld + ".aid" ), true );
					return 0;
				}
				int[][] E = LightPack.Neighbours( x.T );
				int nOk = 0, nVols = 0;
				foreach( int nVol in x.T.Select( t => t.Vol ).Distinct().OrderBy( v => v ).ToList() ) {
					if( Opt( "-vol" ) > 0 && int.Parse( asArgs[Opt( "-vol" ) + 1] ) != nVol ) continue;
					LightPack.Volume Vo = LightPack.Layout( x.T, E, nVol, x.Lumel ); if( Vo.Charts.Count == 0 ) continue;
					var Say = new List<string>(); int W, H;
					List<RChart> C = _Charts( x, nVol, Vo.Lumel, out W, out H, Say );
					nVols++;
					// (each chart's rank: the first of the volume's materials that has a triangle of it)
					var Rank = new Dictionary<int, int>(); foreach( var t in x.T ) if( t.Vol == nVol && !t.Unlit ) { int k = t.Seg * 10000 + t.Mtl; if( !Rank.ContainsKey( k ) ) Rank[k] = Rank.Count; }
					foreach( RChart c in C ) c.Rank = c.Tris.Min( i => Rank[x.T[i].Seg * 10000 + x.T[i].Mtl] );
					int nOver = 0; for( int a = 0; a < C.Count; a++ ) for( int b = 0; b < a; b++ ) if( C[a].U < C[b].U + C[b].W && C[b].U < C[a].U + C[a].W && C[a].V < C[b].V + C[b].H && C[b].V < C[a].V + C[a].H ) nOver++;
					// (retail's charts laid again: of those whose place the packing gives now, the lowest rank first)
					int[] Top = new int[Math.Max( 1, W )]; var Left = new List<RChart>( C ); int nBack = 0, nRank = 0; var Order = new List<RChart>();
					while( Left.Count > 0 ) {
						RChart Got = null;
						foreach( RChart c in Left.OrderBy( c => c.Rank ).ThenBy( c => c.Tris[0] ) ) { int u, v; if( _Place( Top, W, H, c.W, c.H, out u, out v ) && u == c.U && v == c.V ) { Got = c; break; } }
						if( Got == null ) break;
						if( Got.Rank < nRank ) { nBack++; if( bAll ) Console.WriteLine( "    chart at {0},{1} of material {2} after one of {3}", Got.U, Got.V, Got.Rank, nRank ); } else nRank = Got.Rank;
						for( int k = 0; k < Got.W; k++ ) Top[Got.U + k] = Got.V + Got.H;
						Left.Remove( Got ); Order.Add( Got );
					}
					// (ours: how many charts are retail's sets)
					var Sets = new HashSet<string>( C.Select( c => string.Join( ",", c.Tris.OrderBy( i => i ) ) ) );
					int nSets = Vo.Charts.Count( c => Sets.Contains( string.Join( ",", c.Tris.OrderBy( i => i ) ) ) );
					if( Left.Count == 0 && nBack == 0 ) nOk++;
					Console.WriteLine( "{0} vol {1:00}: {2} triangles, retail {3} charts on {4}x{5}{6}, {7} overlap, laid again {8}, {9} out of the materials' order; ours {10} charts, {11} of them retail's{12}", sWorld, nVol, x.T.Count( t => t.Vol == nVol && !t.Unlit ), C.Count, W, H, C.Any( c => !c.Whole ) ? " (" + C.Count( c => !c.Whole ) + " off the grid)" : "", nOver, Order.Count, nBack, Vo.Charts.Count, nSets, Say.Count > 0 ? "; " + string.Join( "; ", Say ) : "" );
				}
				Console.WriteLine( "{0}: {1} of {2} volumes' charts laid again whole in the materials' order", sWorld, nOk, nVols );
			}
			return 0;
		}
	}
}
