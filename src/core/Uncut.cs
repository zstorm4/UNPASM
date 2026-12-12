//////////////////////////////////////////////////////////////////////////////////////
// Uncut.cs - "#! uncut" (opt-in, worker 1 prototype, 12/08): the designers' triangles pasm cut at the vis cells, put back together...
//
// pasm cuts each source triangle at the vis cells itself (KongTriClipper.cpp) and lists, links and charts the pieces in the order its
// cutting gives (Ruins 1, 12/08: the designers' uncut source places 100% of the lightmap charts where retail has them; our pieces 57%).
// The compiled world holds the pieces.  This puts back every triangle whose pieces can be told: pieces of one kind (the material record
// without its lightmap name), one plane, joined by shared edges, that exactly tile a triangle on their own corners (area and every
// corner inside), three pieces or more, over two volumes or more or one after another in their material.  Largest first; pieces no
// such triangle takes stay as they are.  The triangle goes into the first piece's segment and material at that piece's place, its
// corners copied from the pieces' vertices.  "#! uncut oneseg": also every segment's materials into one segment, one material per kind
// (the lightmap name in LIGHTMAP_SLOT cleared), in their first appearance's order, as pasm makes one kong segment of a source...
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/08/26 3DS port    Created (worker 1 prototype).
// 12/10/26 unpasm      The shipping build: the development tool's experiment switches (UNCUT_VALID3, UNCUT_CONSEC) left out,
//                      as unset; ApplyFrom takes the data file's lines (the development tool's worlds --recover set them inline).
// 12/11/26 unpasm      One source for unpasm and lmtools: UNCUT_VALID3 / UNCUT_CONSEC read by lmtools only (LMTOOLS);
//                      lmtools' worlds --recover calls ApplyFrom too.
//////////////////////////////////////////////////////////////////////////////////////
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Unpasm {
	static class LmUncut {
		class Tri {
			public int Seg, MtlIdx, Pos, Place;
			public ApeMaterial Mtl;
			public uint[] V;
			public double[][] P;
			public long[] K;
			public string Kind;
			public double[] N;
			public double Area;
		}

		static long _Key( Vec3 p ) {
			long x = (long)Math.Round( p.X * 1000.0 ), y = (long)Math.Round( p.Y * 1000.0 ), z = (long)Math.Round( p.Z * 1000.0 );
			return ((x & 0x1FFFFF) << 42) | ((y & 0x1FFFFF) << 21) | (z & 0x1FFFFF);
		}
		static double[] _Sub( double[] a, double[] b ) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
		static double[] _Cross( double[] u, double[] v ) { return new[] { u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0] }; }
		static double _Len( double[] v ) { return Math.Sqrt( v[0] * v[0] + v[1] * v[1] + v[2] * v[2] ); }
		static double _Area( double[] a, double[] b, double[] c ) { return 0.5 * _Len( _Cross( _Sub( b, a ), _Sub( c, a ) ) ); }

		// (q inside the triangle, seen along its main axis, with a little give)...
		static bool _Inside( double[] a, double[] b, double[] c, double[] q, double[] n ) {
			int ax = Math.Abs( n[0] ) >= Math.Abs( n[1] ) && Math.Abs( n[0] ) >= Math.Abs( n[2] ) ? 0 : (Math.Abs( n[1] ) >= Math.Abs( n[2] ) ? 1 : 2);
			int i = ax == 0 ? 1 : 0, j = ax == 2 ? 1 : 2;
			Func<double[], double[], double[], double> S = ( p1, p2, p3 ) => (p1[i] - p3[i]) * (p2[j] - p3[j]) - (p2[i] - p3[i]) * (p1[j] - p3[j]);
			double d1 = S( q, a, b ), d2 = S( q, b, c ), d3 = S( q, c, a ), tol = 1e-4 * Math.Max( 1.0, Math.Abs( S( a, b, c ) ) );
			bool neg = d1 < -tol || d2 < -tol || d3 < -tol, pos = d1 > tol || d2 > tol || d3 > tol;
			return !(neg && pos);
		}

		public static bool V2, V3;
		// (V2, "#! uncut v2": a candidate's inside edges must be cut edges (both ends on a vis cell plane) or fan diagonals (two pieces of one
		// segment holding the vertex all that segment's pieces share), as pasm's clipper leaves them; then two pieces are enough)...
		static bool _Valid( List<int> Inn, List<Tri> T, List<double[]> Planes ) {
			var Apex = new Dictionary<int, HashSet<long>>();
			foreach( int i in Inn ) {
				HashSet<long> h;
				if( !Apex.TryGetValue( T[i].Seg, out h ) ) Apex[T[i].Seg] = new HashSet<long>( T[i].K );
				else h.IntersectWith( T[i].K );
			}
			var Pos = new Dictionary<long, double[]>();
			var E = new Dictionary<string, List<int>>();
			foreach( int i in Inn ) for( int k = 0; k < 3; k++ ) {
				long a = T[i].K[k], b = T[i].K[(k + 1) % 3]; Pos[a] = T[i].P[k];
				string e = a < b ? a + "_" + b : b + "_" + a;
				List<int> L; if( !E.TryGetValue( e, out L ) ) E[e] = L = new List<int>(); L.Add( i );
			}
			Func<double[], bool> OnPlane = q => Planes.Any( pl => Math.Abs( (q[0] - pl[3]) * pl[0] + (q[1] - pl[4]) * pl[1] + (q[2] - pl[5]) * pl[2] ) < 0.002 );
			foreach( var kv in E ) {
				if( kv.Value.Count < 2 ) continue;
				string[] ab = kv.Key.Split( '_' ); long a = long.Parse( ab[0] ), b = long.Parse( ab[1] );
				if( OnPlane( Pos[a] ) && OnPlane( Pos[b] ) ) continue;
				int s0 = T[kv.Value[0]].Seg;
				if( kv.Value.All( i => T[i].Seg == s0 ) && (Apex[s0].Contains( a ) || Apex[s0].Contains( b )) ) continue;
				return false;
			}
			return true;
		}
		public static List<double[]> Planes = new List<double[]>();
		public static HashSet<string> Veto = new HashSet<string>();
		// ("#! uncut samevol": only parents whose pieces lie in one segment (volume) are put back, so every piece keeps its own volume's
		// material, lightmap name and kind order)...
		public static bool SameVol;
		// ("#! uncutkeep <a piece's 9 coords>": no parent is made from that piece; it stays as compiled, in the data file's order)...
		public static HashSet<string> Keep = new HashSet<string>();
		// ("#! uncutunits <seg>:<kind>=<rank> ...": topo mode's kinds split into units, a unit = the kind's items from those segments,
		// each its own material (named with the lightmap name its first segment's material had, so pasm keeps them apart), materials in
		// rank order; kinds numbered as this output numbers them without the line)...
		public static Dictionary<string, int> Units = new Dictionary<string, int>();
		// ("#! uncutset <parent's 9 coords> = <9 coords>[ ; <9 coords>...]": a rebuilt parent written as these triangles, corners in this
		// order (a start corner, or a split at a vertex of its pieces), each corner the pieces' vertex within 0.002)...
		public static Dictionary<string, List<double[][]>> Sets = new Dictionary<string, List<double[][]>>();
		public static string _Facing( double[] n ) {
			int a = Math.Abs( n[0] ) >= Math.Abs( n[1] ) && Math.Abs( n[0] ) >= Math.Abs( n[2] ) ? 0 : (Math.Abs( n[1] ) >= Math.Abs( n[2] ) ? 1 : 2);
			return "|" + a + (n[a] >= 0 ? "+" : "-");
		}
		public static string _VKey( double[] a, double[] b, double[] c ) {
			var L = new[] { a, b, c }.Select( p => string.Format( CultureInfo.InvariantCulture, "{0:F3} {1:F3} {2:F3}", p[0], p[1], p[2] ) ).OrderBy( x => x, StringComparer.Ordinal ).ToList();
			return string.Join( "|", L );
		}
		// A data file's "#! uncut..." lines put to work on the decompiled world: the switches, the keep / veto / set triangles (9 coords
		// each, as floats), the units, and the world's vis cell planes; then Apply...
		public static string ApplyFrom( ApeFile f, XbWorld w, LmRecovery Rec ) {
			Func<string, double[][]> P9 = z => {
				var a = z.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( v => (double)(float)double.Parse( v, CultureInfo.InvariantCulture ) ).ToArray();
				return new[] { new[] { a[0], a[1], a[2] }, new[] { a[3], a[4], a[5] }, new[] { a[6], a[7], a[8] } };
			};
			Func<string, string> K9 = z => { double[][] pp = P9( z ); return _VKey( pp[0], pp[1], pp[2] ); };
			V2 = Rec.UncutV2; V3 = Rec.UncutV3; SameVol = Rec.UncutSameVol;
			Keep = new HashSet<string>( Rec.UncutKeep.Select( K9 ) );
			Units = new Dictionary<string, int>();
			foreach( string tu in Rec.UncutUnits ) { string[] q = tu.Split( '=' ); Units[q[0]] = int.Parse( q[1] ); }
			Veto = new HashSet<string>( Rec.UncutVeto.Select( K9 ) );
			Sets = new Dictionary<string, List<double[][]>>();
			foreach( string sl in Rec.UncutSet ) {
				string[] h = sl.Split( '=' );
				double[][] pp = P9( h[0] );
				double[] u0 = _Sub( pp[1], pp[0] ), u1 = _Sub( pp[2], pp[0] );
				Sets[_VKey( pp[0], pp[1], pp[2] ) + _Facing( _Cross( u0, u1 ) )] = h[1].Split( ';' ).Select( P9 ).ToList();
			}
			Planes = w.Cells.SelectMany( c => c.Planes ).Select( pl => new double[] { pl.Normal.X, pl.Normal.Y, pl.Normal.Z, pl.Point.X, pl.Point.Y, pl.Point.Z } ).ToList();
			return Apply( f, Rec.UncutOneSeg, Rec.UncutTopo, Rec.UncutOrders );
		}

		public static string Apply( ApeFile f, bool bOneSeg, bool bTopo = false, Dictionary<int, List<int>> Orders = null ) {
			var OrigMtls = f.Segments.Select( sg => sg.Materials.ToList() ).ToList();
			var OrigNames = new Dictionary<ApeMaterial, string>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial mm in sg.Materials ) OrigNames[mm] = mm.Layers.Count > 0 ? (mm.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ?? "") : "";
			// every triangle, in the source's order...
			var T = new List<Tri>();
			int nPlace = 0;
			for( int s = 0; s < f.Segments.Count; s++ ) {
				ApeSegment sg = f.Segments[s];
				for( int mi = 0; mi < sg.Materials.Count; mi++ ) {
					ApeMaterial m = sg.Materials[mi];
					string sKind = LmData._KindKey( m );
					if( V3 ) { byte b0 = m.Layers.Count > 0 ? m.Layers[0].TwoSided : (byte)0; if( m.Layers.Count > 0 ) m.Layers[0].TwoSided = 0; sKind = LmData._KindKey( m ); if( m.Layers.Count > 0 ) m.Layers[0].TwoSided = b0; }
					for( int t = 0; t * 3 + 2 < m.NumIndices; t++ ) {
						int n = (int)m.FirstIndex + t * 3;
						var x = new Tri { Seg = s, MtlIdx = mi, Mtl = m, Pos = t, Place = nPlace++, Kind = sKind };
						x.V = new[] { sg.Indices[n], sg.Indices[n + 1], sg.Indices[n + 2] };
						x.P = x.V.Select( v => { Vec3 p = sg.Verts[(int)v].Pos; return new double[] { p.X, p.Y, p.Z }; } ).ToArray();
						x.K = x.V.Select( v => _Key( sg.Verts[(int)v].Pos ) ).ToArray();
						double[] c = _Cross( _Sub( x.P[1], x.P[0] ), _Sub( x.P[2], x.P[0] ) );
						double l = _Len( c );
						x.Area = 0.5 * l;
						x.N = l > 0 ? new[] { c[0] / l, c[1] / l, c[2] / l } : new double[] { 0, 0, 0 };
						T.Add( x );
					}
				}
			}
			// components: same kind and plane, joined by a shared edge...
			int[] par = Enumerable.Range( 0, T.Count ).ToArray();
			Func<int, int> Find = null;
			Find = a => { while( par[a] != a ) { par[a] = par[par[a]]; a = par[a]; } return a; };
			var Edges = new Dictionary<string, List<int>>();
			for( int i = 0; i < T.Count; i++ ) {
				for( int k = 0; k < 3; k++ ) {
					long a = T[i].K[k], b = T[i].K[(k + 1) % 3];
					string e = a < b ? a + "_" + b : b + "_" + a;
					List<int> L;
					if( !Edges.TryGetValue( e, out L ) ) Edges[e] = L = new List<int>();
					L.Add( i );
				}
			}
			Func<int, int, bool> Coplanar = ( a, b ) => {
				if( T[a].Kind != T[b].Kind ) return false;
				if( T[a].N[0] * T[b].N[0] + T[a].N[1] * T[b].N[1] + T[a].N[2] * T[b].N[2] < 0.99 ) return false;
				foreach( double[] q in T[b].P ) {
					double d = T[a].N[0] * (q[0] - T[a].P[0][0]) + T[a].N[1] * (q[1] - T[a].P[0][1]) + T[a].N[2] * (q[2] - T[a].P[0][2]);
					if( Math.Abs( d ) > 2e-2 ) return false;
				}
				return true;
			};
			foreach( var L in Edges.Values ) {
				for( int x = 0; x < L.Count; x++ ) for( int y = x + 1; y < L.Count; y++ ) {
					if( Coplanar( L[x], L[y] ) ) par[Find( L[x] )] = Find( L[y] );
				}
			}
			var Comps = new Dictionary<int, List<int>>();
			for( int i = 0; i < T.Count; i++ ) {
				int r = Find( i );
				List<int> L;
				if( !Comps.TryGetValue( r, out L ) ) Comps[r] = L = new List<int>();
				L.Add( i );
			}
			// parents in each component...
			var ParentOf = new Dictionary<int, int>();			// piece -> parent number
			var Parents = new List<Tuple<double[][], long[], List<int>>>();
			int nBig = 0;
			foreach( var ts in Comps.Values ) {
				if( ts.Count < (V2 ? 2 : 3) ) continue;
				var Verts = new Dictionary<long, double[]>();
				foreach( int i in ts ) for( int k = 0; k < 3; k++ ) Verts[T[i].K[k]] = T[i].P[k];
				if( Verts.Count > (V2 ? 90 : 60) ) { nBig++; continue; }
				var VK = Verts.Keys.OrderBy( v => v ).ToList();
				double[] n = T[ts[0]].N;
				var Cand = new List<Tuple<double, long[], List<int>>>();
				for( int a = 0; a < VK.Count; a++ ) for( int b = a + 1; b < VK.Count; b++ ) for( int c = b + 1; c < VK.Count; c++ ) {
					double[] pa = Verts[VK[a]], pb = Verts[VK[b]], pc = Verts[VK[c]];
					double A = _Area( pa, pb, pc );
					if( A < 1e-6 ) continue;
					var Inn = ts.Where( i => T[i].P.All( q => _Inside( pa, pb, pc, q, n ) ) ).ToList();
					if( Inn.Count < (V2 ? 2 : 3) ) continue;
					double S = Inn.Sum( i => T[i].Area );
					if( Math.Abs( S - A ) > (V2 ? 1e-3 : 2e-4) * A + 1e-5 ) continue;
					if( !new[] { VK[a], VK[b], VK[c] }.All( kk => Inn.Any( i => T[i].K.Contains( kk ) ) ) ) continue;
					bool bSegs = Inn.Select( i => T[i].Seg ).Distinct().Count() >= 2;
					if( SameVol && bSegs ) continue;
					bool bConsec = Inn.GroupBy( i => T[i].Seg * 100000 + T[i].MtlIdx ).All( g => g.Max( i => T[i].Pos ) - g.Min( i => T[i].Pos ) == g.Count() - 1 );
					if( V2 ) {
						if( Inn.Count == 2 && !(bSegs && _Valid( Inn, T, Planes )) ) continue;
						if( Inn.Count >= 3 && !bSegs && !bConsec ) continue;
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNCUT_VALID3" ) == "1" && Inn.Count >= 3 && !_Valid( Inn, T, Planes ) ) continue;
						if( Environment.GetEnvironmentVariable( "UNCUT_CONSEC" ) == "1" && !bConsec ) continue;
#endif
					}
					else if( !bSegs && !bConsec ) continue;
					if( Veto.Count > 0 && Veto.Contains( _VKey( pa, pb, pc ) ) ) continue;
					if( Keep.Count > 0 && Inn.Any( i => Keep.Contains( _VKey( T[i].P[0], T[i].P[1], T[i].P[2] ) ) ) ) continue;
					Cand.Add( Tuple.Create( A, new[] { VK[a], VK[b], VK[c] }, Inn ) );
				}
				var Used = new HashSet<int>();
				foreach( var cd in Cand.OrderByDescending( x => x.Item1 ) ) {
					if( cd.Item3.Any( i => Used.Contains( i ) ) ) continue;
					foreach( int i in cd.Item3 ) { Used.Add( i ); ParentOf[i] = Parents.Count; }
					Parents.Add( Tuple.Create( cd.Item2.Select( k => Verts[k] ).ToArray(), cd.Item2, cd.Item3 ) );
				}
			}
			var KeyTri = new Dictionary<long, int>();
			for( int i = T.Count - 1; i >= 0; i-- ) for( int k = 0; k < 3; k++ ) KeyTri[T[i].K[k]] = i;
			// rebuild: each parent at its first piece's place, the other pieces out...
			int nPieces = ParentOf.Count;
			// (V3: a parent whose pieces lie in a two-sided material and in a one-sided one holding the backs as triangles of their own goes
			// into the two-sided material, and those back copies go: pasm makes the back of a two-sided triangle itself)...
			Func<Tri, bool> IsTwo = x => x.Mtl.Layers.Count > 0 && x.Mtl.Layers[0].TwoSided != 0;
			var Host = Parents.Select( p => V3 && p.Item3.Any( i => IsTwo( T[i] ) ) ? p.Item3.Where( i => IsTwo( T[i] ) ).OrderBy( i => T[i].Place ).First() : p.Item3.OrderBy( i => T[i].Place ).First() ).ToArray();
			var Drop = new HashSet<int>();
			if( V3 ) {
				var ByKey = new Dictionary<string, List<int>>();
				for( int i = 0; i < T.Count; i++ ) { string k = T[i].Seg + "_" + T[i].MtlIdx + "_" + string.Join( ",", T[i].K.OrderBy( v => v ) ); List<int> L; if( !ByKey.TryGetValue( k, out L ) ) ByKey[k] = L = new List<int>(); L.Add( i ); }
				for( int np = 0; np < Parents.Count; np++ ) {
					if( !IsTwo( T[Host[np]] ) ) continue;
					foreach( int i in Parents[np].Item3 ) {
						if( IsTwo( T[i] ) ) continue;
						string k = T[i].Seg + "_" + T[i].MtlIdx + "_" + string.Join( ",", T[i].K.OrderBy( v => v ) );
						foreach( int j in ByKey[k] ) if( j != i && !ParentOf.ContainsKey( j ) && T[j].N[0] * T[i].N[0] + T[j].N[1] * T[i].N[1] + T[j].N[2] * T[i].N[2] < 0 ) { Drop.Add( j ); break; }
					}
				}
			}
			var NewIdx = f.Segments.Select( s => new List<uint>() ).ToList();
			var MtlTris = new Dictionary<ApeMaterial, List<uint[]>>();
			var MtlItems = new Dictionary<ApeMaterial, List<Tuple<long, uint[]>>>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) { MtlTris[m] = new List<uint[]>(); MtlItems[m] = new List<Tuple<long, uint[]>>(); }
			int nSet = 0, nSetMiss = 0; long nSetExtra = 0;
			foreach( Tri x in T ) {
				int np;
				if( Drop.Contains( x.Place ) ) continue;
				if( !ParentOf.TryGetValue( x.Place, out np ) ) { MtlTris[x.Mtl].Add( x.V ); MtlItems[x.Mtl].Add( Tuple.Create( (long)x.Place, x.V ) ); continue; }
				if( Host[np] != x.Place ) {
					if( !MtlItems[x.Mtl].Any( it => it.Item1 == -1 - np ) ) MtlItems[x.Mtl].Add( Tuple.Create( (long)(-1 - np), (uint[])null ) );
					continue;
				}
				// the parent's corners, wound as the pieces, from the pieces' vertices (copied into the host's segment), starting at the
				// host's first corner where that is a parent corner...
				var Pr = Parents[np];
				ApeSegment sg = f.Segments[x.Seg];
				uint[] V = new uint[3];
				for( int k = 0; k < 3; k++ ) {
					long key = Pr.Item2[k];
					int nFrom = Pr.Item3.Where( i => T[i].K.Contains( key ) ).Select( i => (int?)i ).FirstOrDefault() ?? KeyTri[key];
					Tri src = T[nFrom];
					ApeVert v = f.Segments[src.Seg].Verts[(int)src.V[Array.IndexOf( src.K, key )]];
					if( src.Seg == x.Seg ) V[k] = src.V[Array.IndexOf( src.K, key )];
					else {
						BinWriter Wv = new BinWriter();
						v.Write( Wv );
						sg.Verts.Add( ApeVert.Read( new ApeReader( Wv.ToArray() ) ) );
						V[k] = (uint)(sg.Verts.Count - 1);
					}
				}
				List<double[][]> Set;
				if( Sets.Count > 0 && Sets.TryGetValue( _VKey( Pr.Item1[0], Pr.Item1[1], Pr.Item1[2] ) + _Facing( x.N ), out Set ) ) {
					var Out = new List<uint[]>();
					foreach( double[][] q in Set ) {
						uint[] W = new uint[3];
						for( int k = 0; k < 3; k++ ) {
							int nFrom = -1, kk = -1;
							foreach( int i in Pr.Item3 ) { for( int j = 0; j < 3; j++ ) if( Math.Abs( T[i].P[j][0] - q[k][0] ) < 2e-3 && Math.Abs( T[i].P[j][1] - q[k][1] ) < 2e-3 && Math.Abs( T[i].P[j][2] - q[k][2] ) < 2e-3 ) { nFrom = i; kk = j; break; } if( nFrom >= 0 ) break; }
							if( nFrom < 0 ) { Out = null; break; }
							Tri src = T[nFrom];
							if( src.Seg == x.Seg ) W[k] = src.V[kk];
							else {
								BinWriter Wv = new BinWriter();
								f.Segments[src.Seg].Verts[(int)src.V[kk]].Write( Wv );
								sg.Verts.Add( ApeVert.Read( new ApeReader( Wv.ToArray() ) ) );
								W[k] = (uint)(sg.Verts.Count - 1);
							}
						}
						if( Out == null ) break;
						Out.Add( W );
					}
					if( Out != null ) {
						MtlItems[x.Mtl].RemoveAll( it => it.Item1 == -1 - np );
						for( int q = 0; q < Out.Count; q++ ) {
							MtlTris[x.Mtl].Add( Out[q] );
							MtlItems[x.Mtl].Add( Tuple.Create( q == 0 ? (long)(-1 - np) : -1000000000L - nSetExtra++, Out[q] ) );
						}
						nSet++;
						continue;
					}
					nSetMiss++;
				}
				double[] nn = _Cross( _Sub( Pr.Item1[1], Pr.Item1[0] ), _Sub( Pr.Item1[2], Pr.Item1[0] ) );
				if( nn[0] * x.N[0] + nn[1] * x.N[1] + nn[2] * x.N[2] < 0 ) { uint u = V[1]; V[1] = V[2]; V[2] = u; }
				int s0 = Array.IndexOf( V, x.V[0] );
				if( s0 > 0 ) V = new[] { V[s0], V[(s0 + 1) % 3], V[(s0 + 2) % 3] };
				MtlTris[x.Mtl].Add( V );
				MtlItems[x.Mtl].RemoveAll( it => it.Item1 == -1 - np );
				MtlItems[x.Mtl].Add( Tuple.Create( (long)(-1 - np), V ) );
			}
			// (the sequences the topological one-segment order merges: each segment's kinds, each segment's items per kind)...
			var SegKinds = new List<List<string>>();
			var SegItems = new List<Dictionary<string, List<long>>>();
			var ItemTri = new Dictionary<long, Tuple<int, uint[]>>();
			for( int s = 0; s < f.Segments.Count; s++ ) {
				var ks = new List<string>(); var its = new Dictionary<string, List<long>>();
				foreach( ApeMaterial m in f.Segments[s].Materials ) {
					if( MtlItems[m].Count == 0 ) continue;
					string k = LmData._KindKey( m );
					if( !its.ContainsKey( k ) ) { its[k] = new List<long>(); ks.Add( k ); }
					foreach( var it in MtlItems[m] ) { its[k].Add( it.Item1 ); if( it.Item2 != null ) ItemTri[it.Item1] = Tuple.Create( s, it.Item2 ); }
				}
				SegKinds.Add( ks ); SegItems.Add( its );
			}
			var KindMtl = new Dictionary<string, ApeMaterial>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) { string k = LmData._KindKey( m ); if( !KindMtl.ContainsKey( k ) ) KindMtl[k] = m; }
			var SegVerts = f.Segments.Select( sg => sg.Verts ).ToList();
			foreach( ApeSegment sg in f.Segments ) {
				var Idx = new List<uint>();
				foreach( ApeMaterial m in sg.Materials ) {
					m.FirstIndex = (uint)Idx.Count;
					foreach( uint[] t in MtlTris[m] ) Idx.AddRange( t );
					m.NumIndices = (uint)Idx.Count - m.FirstIndex;
				}
				sg.Indices = Idx;
				sg.Materials.RemoveAll( m => m.NumIndices == 0 );
			}
			f.Segments.RemoveAll( sg => sg.Materials.Count == 0 );
			string sOne = "";
			if( bOneSeg && bTopo ) {
				// one segment; kinds and, inside each kind, triangles in an order every segment's own order agrees with (Kahn's
				// algorithm, ties and cycles by the earliest segment and place an item has)...
				Func<List<List<string>>, List<string>> TopoS = Seqs => {
					var Pri = new Dictionary<string, long>(); var In = new Dictionary<string, int>(); var Out = new Dictionary<string, HashSet<string>>();
					for( int q = 0; q < Seqs.Count; q++ ) for( int p = 0; p < Seqs[q].Count; p++ ) {
						string a = Seqs[q][p];
						if( !Pri.ContainsKey( a ) ) { Pri[a] = (long)q * 1000000 + p; In[a] = 0; Out[a] = new HashSet<string>(); }
						if( p > 0 && Out[Seqs[q][p - 1]].Add( a ) ) In[a]++;
					}
					var Res = new List<string>(); var Done = new HashSet<string>();
					var Ready = new SortedSet<Tuple<long, string>>( Pri.Where( e => In[e.Key] == 0 ).Select( e => Tuple.Create( e.Value, e.Key ) ) );
					while( Res.Count < Pri.Count ) {
						Tuple<long, string> t;
						if( Ready.Count > 0 ) { t = Ready.Min; Ready.Remove( t ); }
						else { var r0 = Pri.Where( e => !Done.Contains( e.Key ) ).OrderBy( e => e.Value ).First(); t = Tuple.Create( r0.Value, r0.Key ); }
						if( Done.Contains( t.Item2 ) ) continue;
						Done.Add( t.Item2 ); Res.Add( t.Item2 );
						foreach( string b in Out[t.Item2] ) if( !Done.Contains( b ) && --In[b] == 0 ) Ready.Add( Tuple.Create( Pri[b], b ) );
					}
					return Res;
				};
				ApeSegment One = new ApeSegment { Name = f.Segments[0].Name, Skinned = f.Segments[0].Skinned, Unused = f.Segments[0].Unused };
				var Off = new List<uint>();
				foreach( var vs in SegVerts ) { Off.Add( (uint)One.Verts.Count ); One.Verts.AddRange( vs ); }
				var KindSeq = TopoS( SegKinds );
				if( Units.Count > 0 ) {
					// (the output numbering of the kinds: those that put triangles out, in this order)...
					var KIdx = new Dictionary<string, int>();
					foreach( string k in KindSeq ) {
						bool bAny = SegItems.Any( d => d.ContainsKey( k ) && d[k].Any( x => ItemTri.ContainsKey( x ) ) );
						if( bAny ) KIdx[k] = KIdx.Count;
					}
					// (units: rank -> kind and segments; a kind's segments without a line keep the kind's own unit, after the others)...
					var UnitSegs = new SortedDictionary<long, Tuple<string, List<int>>>();
					foreach( string k in KindSeq ) {
						if( !KIdx.ContainsKey( k ) ) continue;
						for( int s = 0; s < SegItems.Count; s++ ) {
							if( !SegItems[s].ContainsKey( k ) ) continue;
							int nRank;
							long nKey = Units.TryGetValue( s + ":" + KIdx[k], out nRank ) ? nRank : 1000000L + KIdx[k];
							Tuple<string, List<int>> u;
							if( !UnitSegs.TryGetValue( nKey, out u ) ) UnitSegs[nKey] = u = Tuple.Create( k, new List<int>() );
							u.Item2.Add( s );
						}
					}
					var UsedNames = new HashSet<string>();
					foreach( var kv in UnitSegs ) {
						string k = kv.Value.Item1;
						var Segs = kv.Value.Item2;
						// (a copy of the kind's material, named as the first segment's own material of that kind was)...
						string sName = "";
						foreach( ApeMaterial mm in OrigMtls[Segs[0]] ) if( LmData._KindKey( mm ) == k && mm.Layers.Count > 0 ) { sName = OrigNames[mm]; break; }
						BinWriter Wm = new BinWriter();
						KindMtl[k].Write( Wm );
						ApeMaterial m = ApeMaterial.Read( new ApeReader( Wm.ToArray() ) );
						foreach( ApeLayer l in m.Layers ) l.Texnames[Decompile.LIGHTMAP_SLOT] = "";
						if( m.Layers.Count > 0 && UsedNames.Add( k + "|" + sName ) ) m.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] = sName;
						var Seqs = Segs.Select( s => SegItems[s][k].Select( x => x.ToString() ).ToList() ).ToList();
						m.FirstIndex = (uint)One.Indices.Count;
						foreach( string it in TopoS( Seqs ) ) {
							Tuple<int, uint[]> e;
							if( !ItemTri.TryGetValue( long.Parse( it ), out e ) ) continue;
							foreach( uint v in e.Item2 ) One.Indices.Add( v + Off[e.Item1] );
						}
						m.NumIndices = (uint)One.Indices.Count - m.FirstIndex;
						if( m.NumIndices > 0 ) One.Materials.Add( m );
					}
				} else
				foreach( string k in KindSeq ) {
					var Seqs = SegItems.Where( d => d.ContainsKey( k ) ).Select( d => d[k].Select( x => x.ToString() ).ToList() ).ToList();
					ApeMaterial m = KindMtl[k];
					foreach( ApeLayer l in m.Layers ) l.Texnames[Decompile.LIGHTMAP_SLOT] = "";
					m.FirstIndex = (uint)One.Indices.Count;
					foreach( string it in TopoS( Seqs ) ) {
						Tuple<int, uint[]> e;
						if( !ItemTri.TryGetValue( long.Parse( it ), out e ) ) continue;
						foreach( uint v in e.Item2 ) One.Indices.Add( v + Off[e.Item1] );
					}
					m.NumIndices = (uint)One.Indices.Count - m.FirstIndex;
					if( m.NumIndices > 0 ) One.Materials.Add( m );
				}
				// ("#! uncutorder <material> <i,j,...>": that material's triangles in this order of their places (the parent-order search's
				// answer, in the numbering of this output), the rest after them in their own order)...
				int nReordered = 0;
				if( Orders != null ) {
					foreach( var kv in Orders ) {
						if( kv.Key < 0 || kv.Key >= One.Materials.Count ) continue;
						ApeMaterial m = One.Materials[kv.Key];
						int nTris = (int)m.NumIndices / 3;
						var Seq = kv.Value.Where( t => t >= 0 && t < nTris ).Distinct().ToList();
						Seq.AddRange( Enumerable.Range( 0, nTris ).Where( t => !Seq.Contains( t ) ) );
						var Old = One.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices );
						for( int t = 0; t < nTris; t++ ) for( int k = 0; k < 3; k++ ) One.Indices[(int)m.FirstIndex + t * 3 + k] = Old[Seq[t] * 3 + k];
						nReordered++;
					}
				}
				sOne = string.Format( "; one segment of {0} materials, kinds and triangles in the segments' merged order{1}", One.Materials.Count, nReordered > 0 ? string.Format( ", {0} materials reordered", nReordered ) : "" );
				f.Segments.Clear();
				f.Segments.Add( One );
			} else if( bOneSeg ) {
				// one segment, one material per kind in first-appearance order, the lightmap name cleared...
				ApeSegment One = new ApeSegment { Name = f.Segments[0].Name, Skinned = f.Segments[0].Skinned, Unused = f.Segments[0].Unused };
				var ByKind = new Dictionary<string, Tuple<ApeMaterial, List<uint>>>();
				var KindOrder = new List<string>();
				foreach( ApeSegment sg in f.Segments ) {
					uint nOff = (uint)One.Verts.Count;
					One.Verts.AddRange( sg.Verts );
					foreach( ApeMaterial m in sg.Materials ) {
						string k = LmData._KindKey( m );
						Tuple<ApeMaterial, List<uint>> e;
						if( !ByKind.TryGetValue( k, out e ) ) {
							foreach( ApeLayer l in m.Layers ) l.Texnames[Decompile.LIGHTMAP_SLOT] = "";
							ByKind[k] = e = Tuple.Create( m, new List<uint>() );
							KindOrder.Add( k );
						}
						for( uint i = m.FirstIndex; i < m.FirstIndex + m.NumIndices; i++ ) e.Item2.Add( sg.Indices[(int)i] + nOff );
					}
				}
				foreach( string k in KindOrder ) {
					var e = ByKind[k];
					e.Item1.FirstIndex = (uint)One.Indices.Count;
					One.Indices.AddRange( e.Item2 );
					e.Item1.NumIndices = (uint)e.Item2.Count;
					if( e.Item1.NumIndices > 0 ) One.Materials.Add( e.Item1 );
				}
				sOne = string.Format( "; one segment of {0} materials from {1} segments", One.Materials.Count, f.Segments.Count );
				f.Segments.Clear();
				f.Segments.Add( One );
			}
			return string.Format( CultureInfo.InvariantCulture, "uncut: {0} triangles put back together from {1} pieces ({2} components too big to try, {4} back copies dropped{5}){3}", Parents.Count, nPieces, nBig, sOne, Drop.Count, Sets.Count > 0 ? string.Format( ", {0} parents set by line, {1} lines not applied", nSet, Sets.Count - nSet ) : "" );
		}
	}
}
