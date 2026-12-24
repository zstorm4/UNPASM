//////////////////////////////////////////////////////////////////////////////////////
// WalkMaker.cs - makes a data file's "#! walk" lines (core\Walk.cs) from the designers' source: which pieces were one triangle, and the order
//////////////////////////////////////////////////////////////////////////////////////
// lmtools worlds <mst> <out> <world> --recover --makewalk <folder of the designers' .wld> writes <out>\Walk\<world>.txt and the world made from it...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Unpasm {

	static class WalkMaker {
		class Tri { public int Seg, Mtl, At; public ApeMaterial M; public ApeVert[] V; public uint[] I; public bool Used; public double[] N; public double Area; public string Tex; }
		public static bool s_bSay;
		const double TOL = 0.02;

		static double[] _D( Vec3 a, Vec3 b ) { return new[] { (double)a.X - b.X, (double)a.Y - b.Y, (double)a.Z - b.Z }; }
		static double _Dot( double[] a, double[] b ) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
		static double[] _X( double[] u, double[] v ) { return new[] { u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0] }; }
		static double _Far( Vec3 a, Vec3 b ) { double[] d = _D( a, b ); return Math.Sqrt( _Dot( d, d ) ); }
		static bool _Two( ApeMaterial m ) { return m.Layers.Count > 0 && m.Layers[0].TwoSided != 0; }
		static uint _Flags( ApeMaterial m ) { return m.Flags | m.Commands.Flags; }

		static Tri _Tri( ApeSegment sg, ApeMaterial m, int nAt ) {
			Tri t = new Tri { M = m, At = nAt, I = new uint[3], V = new ApeVert[3], Tex = (m.Layers[0].Texnames[0] ?? "").ToLowerInvariant() };
			for( int k = 0; k < 3; k++ ) { t.I[k] = sg.Indices[(int)m.FirstIndex + nAt * 3 + k]; t.V[k] = sg.Verts[(int)t.I[k]]; }
			double[] c = _X( _D( t.V[1].Pos, t.V[0].Pos ), _D( t.V[2].Pos, t.V[0].Pos ) ); double l = Math.Sqrt( _Dot( c, c ) );
			t.Area = l / 2; t.N = l > 0 ? new[] { c[0] / l, c[1] / l, c[2] / l } : new double[3];
			return t;
		}
		static bool _Zero( Tri t ) { for( int k = 0; k < 3; k++ ) { double[] d = _D( t.V[k].Pos, t.V[(k + 1) % 3].Pos ); if( _Dot( d, d ) < 0.00000001 ) return true; } return false; }

		const double CELL = 40;
		static long _Cell( int x, int y, int z ) { return ((long)(x & 0x1fffff) << 42) | ((long)(y & 0x1fffff) << 21) | (long)(z & 0x1fffff); }
		static int _G( double f ) { return (int)Math.Floor( f / CELL ); }

		static double _UV( ApeVert a, ApeVert b, int nLayers ) { double d = 0; for( int i = 0; i < nLayers; i++ ) d += Math.Abs( a.U[i] - b.U[i] ) + Math.Abs( a.V[i] - b.V[i] ); return d; }

		public static List<string> Make( ApeFile f, ApeFile Des, StringBuilder Say, bool bFirst, out int nOwnTris ) {
			// the pieces, by the grid cell of their middle...
			var P = new List<Tri>(); var Grid = new Dictionary<long, List<Tri>>();
			for( int s = 0; s < f.Segments.Count; s++ ) for( int m = 0; m < f.Segments[s].Materials.Count; m++ ) {
				ApeMaterial Mt = f.Segments[s].Materials[m];
				for( int t = 0; t * 3 + 2 < Mt.NumIndices; t++ ) {
					Tri x = _Tri( f.Segments[s], Mt, t ); x.Seg = s; x.Mtl = m; P.Add( x );
					long g = _Cell( _G( (x.V[0].Pos.X + x.V[1].Pos.X + x.V[2].Pos.X) / 3 ), _G( (x.V[0].Pos.Y + x.V[1].Pos.Y + x.V[2].Pos.Y) / 3 ), _G( (x.V[0].Pos.Z + x.V[1].Pos.Z + x.V[2].Pos.Z) / 3 ) );
					List<Tri> L; if( !Grid.TryGetValue( g, out L ) ) Grid[g] = L = new List<Tri>(); L.Add( x );
				}
			}
			// the designers' triangles, kind after kind as pasm makes the kinds...
			var First = new Dictionary<string, ApeMaterial>(); var Made = new List<ApeMaterial>(); var In = new Dictionary<ApeMaterial, List<Tri>>();
			foreach( ApeSegment sg in Des.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string k = KindOrder.FullKey( m ) + "|" + _Flags( m ); ApeMaterial a;
				if( !First.TryGetValue( k, out a ) ) { First[k] = a = m; Made.Add( m ); In[m] = new List<Tri>(); }
				for( int t = 0; t * 3 + 2 < m.NumIndices; t++ ) { Tri x = _Tri( sg, m, t ); if( !_Zero( x ) ) In[a].Add( x ); }
			}
			var Item = new Dictionary<Tri, string>(); var From = new Dictionary<Tri, Tri>();
			Func<Tri, IEnumerable<Tri>> NearAll = d => {
				double[] lo = new double[3], hi = new double[3];
				for( int k = 0; k < 3; k++ ) { var c = d.V.Select( v => (double)(k == 0 ? v.Pos.X : k == 1 ? v.Pos.Y : v.Pos.Z) ); lo[k] = c.Min() - TOL; hi[k] = c.Max() + TOL; }
				var L = new List<Tri>();
				for( int x = _G( lo[0] ); x <= _G( hi[0] ); x++ ) for( int y = _G( lo[1] ); y <= _G( hi[1] ); y++ ) for( int z = _G( lo[2] ); z <= _G( hi[2] ); z++ ) { List<Tri> g; if( Grid.TryGetValue( _Cell( x, y, z ), out g ) ) L.AddRange( g ); }
				return L;
			};
			Func<Tri, IEnumerable<Tri>> Near = d => NearAll( d ).Where( x => !x.Used );
			// (the pieces whose middle lies up to a cell further off)
			Func<Tri, IEnumerable<Tri>> Around = d => {
				var L = new List<Tri>(); List<Tri> g;
				foreach( ApeVert v in d.V ) for( int x = -1; x < 2; x++ ) for( int y = -1; y < 2; y++ ) for( int z = -1; z < 2; z++ ) if( Grid.TryGetValue( _Cell( _G( v.Pos.X ) + x, _G( v.Pos.Y ) + y, _G( v.Pos.Z ) + z ), out g ) ) L.AddRange( g );
				return L;
			};
			// (the pieces with a corner at a place, a hundredth either way)
			var ByCorner = new Dictionary<long, List<Tri>>();
			Func<double, int> G2 = c => (int)Math.Floor( c * 50 );
			foreach( Tri x in P ) foreach( ApeVert v in x.V ) { long g = _Cell( G2( v.Pos.X ), G2( v.Pos.Y ), G2( v.Pos.Z ) ); List<Tri> L; if( !ByCorner.TryGetValue( g, out L ) ) ByCorner[g] = L = new List<Tri>(); L.Add( x ); }
			Func<Vec3, List<Tri>> AtPlace = p => {
				var L = new List<Tri>(); List<Tri> g;
				for( int x = -1; x < 2; x++ ) for( int y = -1; y < 2; y++ ) for( int z = -1; z < 2; z++ ) if( ByCorner.TryGetValue( _Cell( G2( p.X ) + x, G2( p.Y ) + y, G2( p.Z ) + z ), out g ) ) L.AddRange( g );
				return L;
			};
			int[] anPass = new int[6]; var Cut = new List<Tri>(); int nTurned = 0, nLiteral = 0;
			// (0: whole, the same material's texture; 1: cut; 2: whole, whatever its texture (an undrawn material's name is not in the master);
			// 3: cut, wider (pasm's cut moves a corner of a sliver, 0.1 at most seen); 4: cut and undrawn, whatever its texture;
			// 5: whatever the pieces cover, where each corner is found. pasm left some thin pieces out, and the volume keys say the designers'
			// sources are retail's own, triangle for triangle (every key right in all the campaign worlds but Journey 2))
			Func<Tri, Vec3, double, bool> In3 = ( d, p, tol ) => {
				if( Math.Abs( _Dot( _D( p, d.V[0].Pos ), d.N ) ) > tol ) return false;
				for( int k = 0; k < 3; k++ ) { double[] e = _D( d.V[(k + 1) % 3].Pos, d.V[k].Pos ); if( _Dot( _X( e, _D( p, d.V[k].Pos ) ), d.N ) / Math.Max( Math.Sqrt( _Dot( e, e ) ), 1e-9 ) < -tol ) return false; }
				return true;
			};
			int nOther = 0, nInside = 0;
			for( int nPass = 0; nPass < 6; nPass++ ) {
				// (before the last: a retail triangle on two corners of one of theirs and reaching out of it is another cut of the same quad,
				// as retail has it: Dry Town's dirt, turned after the designers' file was kept)
				if( nPass == 5 ) foreach( ApeMaterial m in Made ) foreach( Tri d in In[m] ) if( !Item.ContainsKey( d ) ) {
					// (the same triangle the other way round, against its own normals: retail has the object turned inside out since, Research 4's door
					// frame in volume 36; one turned that lies with its normals was turned by the stripper, and the designers' way round stands)
					Tri b = _Two( m ) ? null : AtPlace( d.V[0].Pos ).FirstOrDefault( x => !x.Used && x.Tex == d.Tex && _Dot( x.N, d.N ) < -0.9 && x.V.Average( v => v.Norm.X * x.N[0] + v.Norm.Y * x.N[1] + v.Norm.Z * x.N[2] ) < -0.5
						&& d.V.All( v => x.V.Any( z => _Far( v.Pos, z.Pos ) < 0.01 ) ) );
					if( b != null ) {
						int kb = Enumerable.Range( 0, 3 ).OrderBy( k => _Far( b.V[k].Pos, d.V[0].Pos ) ).First();
						b.Used = true; From[d] = b; Item[d] = b.Seg + "." + b.Mtl + "." + b.At + LmWalk.LETTERS[kb]; nInside++;
						continue;
					}
					Tri o = d.V.SelectMany( v => AtPlace( v.Pos ) ).Distinct().FirstOrDefault( x => !x.Used && x.Tex == d.Tex && _Dot( x.N, d.N ) > 0.9 && !_Zero( x ) && x.Area > 0.1 && x.Area > 0.2 * d.Area && x.Area < 5 * d.Area
						&& d.V.Count( v => x.V.Any( z => _Far( v.Pos, z.Pos ) < 0.01 ) ) == 2 && x.V.Count( z => !In3( d, new Vec3( (float)(z.Pos.X - d.N[0] * _Dot( _D( z.Pos, d.V[0].Pos ), d.N )), (float)(z.Pos.Y - d.N[1] * _Dot( _D( z.Pos, d.V[0].Pos ), d.N )), (float)(z.Pos.Z - d.N[2] * _Dot( _D( z.Pos, d.V[0].Pos ), d.N )) ), 0.1 ) ) == 1 );
					if( o == null ) continue;
					int k0 = Enumerable.Range( 0, 3 ).OrderBy( k => _Far( o.V[k].Pos, d.V[0].Pos ) ).First();
					o.Used = true; From[d] = o; Item[d] = o.Seg + "." + o.Mtl + "." + o.At + LmWalk.LETTERS[k0]; nOther++;
					if( s_bSay ) Say.AppendFormat( "  another cut: {0} area {1:F2}, retail's {2} area {3:F2}\n", d.Tex, d.Area, Item[d], o.Area );
				}
				foreach( ApeMaterial m in Made ) {
				if( nPass == 4 && (_Flags( m ) & 1) == 0 ) continue;
				double fTol = nPass == 5 ? 0.15 : nPass == 3 ? 0.1 : nPass == 4 ? 0.05 : TOL;
				bool bTwo = _Two( m ); int nLay = Math.Max( 1, Math.Min( 4, (int)m.LayersUsed ) );
				foreach( Tri d in In[m] ) {
					if( Item.ContainsKey( d ) ) continue;
					if( nPass == 0 || nPass == 2 ) {
						Tri Best = null; int nBest = 0; double fBest = double.MaxValue;
						foreach( Tri x in Near( d ) ) {
							if( (nPass == 0 && x.Tex != d.Tex) || _Zero( x ) ) continue;
							for( int k = 0; k < 6; k++ ) {
								int[] q = LmWalk.Turns[k];
								if( k > 2 && !bTwo ) break;
								if( _Far( x.V[q[0]].Pos, d.V[0].Pos ) > 0.01 || _Far( x.V[q[1]].Pos, d.V[1].Pos ) > 0.01 || _Far( x.V[q[2]].Pos, d.V[2].Pos ) > 0.01 ) continue;
								double e = 0; for( int c = 0; c < 3; c++ ) e += _UV( x.V[q[c]], d.V[c], nLay ) + 10 * _Far( x.V[q[c]].Pos, d.V[c].Pos );
								if( k > 2 ) e += 0.001;
								if( ((_Flags( x.M ) ^ _Flags( m )) & 1) != 0 ) e += 100;
								if( e < fBest ) { fBest = e; Best = x; nBest = k; }
							}
						}
						if( Best == null ) continue;
						Best.Used = true; if( nBest > 2 ) nTurned++;
						// (a two-sided one whose other side the decompile left as a triangle of its own takes that too)
						if( bTwo ) { Tri o = Near( d ).FirstOrDefault( x => x.Tex == Best.Tex && _Dot( x.N, Best.N ) < 0 && x.V.All( v => Best.V.Any( z => _Far( v.Pos, z.Pos ) < 0.001 ) ) && !_Two( x.M ) ); if( o != null ) o.Used = true; }
						Item[d] = Best.Seg + "." + Best.Mtl + "." + Best.At + LmWalk.LETTERS[nBest]; From[d] = Best; anPass[nPass]++;
						continue;
					}
					var Got = Near( d ).Where( x => (nPass == 4 ? (_Flags( x.M ) & 1) != 0 : x.Tex == d.Tex) && x.V.All( v => In3( d, v.Pos, fTol ) ) && (_Dot( x.N, d.N ) > 0.5 || (bTwo && _Dot( x.N, d.N ) < -0.5) || x.Area < 0.5 * fTol * Math.Max( _Far( x.V[0].Pos, x.V[1].Pos ), Math.Max( _Far( x.V[1].Pos, x.V[2].Pos ), _Far( x.V[0].Pos, x.V[2].Pos ) ) )) ).ToList();
					// (one piece a place, for the cover)
					var Cover = Got.GroupBy( x => string.Join( "|", x.V.Select( v => string.Format( "{0:F2} {1:F2} {2:F2}", v.Pos.X, v.Pos.Y, v.Pos.Z ) ).OrderBy( z => z, StringComparer.Ordinal ) ) )
						.Select( g => g.OrderBy( x => _Dot( x.N, d.N ) < 0 ? 1 : 0 ).First() ).ToList();
					if( nPass < 5 ) if( Cover.Count < (nPass == 3 ? 1 : 2) || Math.Abs( Cover.Sum( x => x.Area ) - d.Area ) > 0.02 * d.Area + (nPass == 3 ? 0.1 : 0.01) ) continue;
					string[] C = new string[3];
					for( int k = 0; k < 3; k++ ) {
						double fBest = double.MaxValue;
						foreach( Tri x in Cover ) for( int j = 0; j < 3; j++ ) {
							double e = _Far( x.V[j].Pos, d.V[k].Pos ); if( e > fTol ) continue;
							bool bBack = _Dot( x.N, d.N ) < 0; e = e * 10 + _UV( x.V[j], d.V[k], nLay ) + (bBack ? 0.001 : 0);
							if( e < fBest ) { fBest = e; C[k] = (bBack ? "-" : "") + x.Seg + ":" + x.I[j]; }
						}
					}
					// (a corner pasm cut off as a triangle too thin to keep: the same corner in a neighbour)
					if( nPass == 3 || nPass == 5 ) for( int k = 0; k < 3; k++ ) if( C[k] == null || Cover.Count < 2 || nPass == 5 ) {
						double fBest = double.MaxValue;
						foreach( Tri x in AtPlace( d.V[k].Pos ).Where( x => x.Tex == d.Tex ) ) for( int j = 0; j < 3; j++ ) {
							double e = _Far( x.V[j].Pos, d.V[k].Pos ), u = _UV( x.V[j], d.V[k], nLay ), n = _Dot( _D( x.V[j].Norm, d.V[k].Norm ), _D( x.V[j].Norm, d.V[k].Norm ) ); if( e > 0.005 || u > 0.005 || n > 0.01 ) continue;
							e = e * 10 + u + n; if( e < fBest ) { fBest = e; C[k] = x.Seg + ":" + x.I[j]; }
						}
					}
					if( nPass == 5 && (_Flags( m ) & 1) == 0 ) for( int k = 0; k < 3; k++ ) if( C[k] == null ) {
						Tri x = Around( d ).Where( z => z.Tex == d.Tex ).OrderBy( z => z.V.Min( v => _Far( v.Pos, d.V[k].Pos ) ) ).FirstOrDefault() ?? P.Where( z => z.Tex == d.Tex ).OrderBy( z => z.V.Min( v => _Far( v.Pos, d.V[k].Pos ) ) ).FirstOrDefault();
						if( x == null ) break;
						int j = Enumerable.Range( 0, 3 ).OrderBy( z => _Far( x.V[z].Pos, d.V[k].Pos ) ).First(); ApeVert o = d.V[k];
						C[k] = x.Seg + ":" + x.I[j] + "@" + string.Join( "/", new[] { o.Pos.X, o.Pos.Y, o.Pos.Z, o.Norm.X, o.Norm.Y, o.Norm.Z }.Concat( Enumerable.Range( 0, nLay ).SelectMany( z => new[] { o.U[z], o.V[z] } ) ).Select( z => z.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) ) );
						nLiteral++;
					}
					if( C.Any( x => x == null ) ) continue;
					// (two corners of a thin one put on one vertex: pasm would leave it out as it loads the source, and the keys count it)
					if( (_Flags( m ) & 1) == 0 ) {
						Vec3[] p = C.Select( x => { string[] r = x.TrimStart( '-' ).Split( ':', '@' ); return r.Length > 2 ? new Vec3( 1e9f, 0, 0 ) : f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )].Pos; } ).ToArray();
						bool bClosed = Enumerable.Range( 0, 3 ).Any( k => p[k].X < 1e8f && _Far( p[k], p[(k + 1) % 3] ) < 0.0001 );
						if( bClosed ) for( int k = 0; k < 3; k++ ) if( p[k].X < 1e8f ) {
							ApeVert o = d.V[k]; C[k] = C[k].TrimStart( '-' ) + "@" + string.Join( "/", new[] { o.Pos.X, o.Pos.Y, o.Pos.Z, o.Norm.X, o.Norm.Y, o.Norm.Z }.Concat( Enumerable.Range( 0, nLay ).SelectMany( z => new[] { o.U[z], o.V[z] } ) ).Select( z => z.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) ) );
							nLiteral++;
						}
					}
					foreach( Tri x in bTwo ? Got : Cover ) x.Used = true;
					if( nPass == 5 && s_bSay ) Say.AppendFormat( "  bycorners: {0} flags {1:x} area {2:F2} cover {3:F2} in {4}: {5}\n", d.Tex, _Flags( m ), d.Area, Cover.Sum( x => x.Area ), Cover.Count, string.Join( " ", d.V.Select( v => string.Format( "({0:F2} {1:F2} {2:F2})", v.Pos.X, v.Pos.Y, v.Pos.Z ) ) ) );
					Item[d] = "P" + string.Join( ",", C ); From[d] = Cover.OrderBy( x => x.Seg ).ThenBy( x => x.Mtl ).ThenBy( x => x.At ).FirstOrDefault() ?? Around( d ).Concat( P ).Where( x => x.Tex == d.Tex ).OrderBy( x => _Two( x.M ) == bTwo ? 0 : 1 ).First(); anPass[nPass]++; Cut.Add( d );
				}
			}
			}
			int nBare = 0;
			// the lines...
			// (a drawn piece on none of their triangles is retail's own, from a triangle the designers' file does not have, Research 4's door frame:
			// it goes to the end of the kind it compiles to, or with bFirst to its start; which one, retail's volume keys say)
			int nOwn = 0; var OwnKinds = new Dictionary<string, List<Tri>>(); var Own = new Dictionary<ApeMaterial, List<Tri>>(); var KindFrom = new Dictionary<string, ApeMaterial>();
			foreach( ApeMaterial m in Made ) foreach( Tri d in In[m] ) if( Item.ContainsKey( d ) && !KindFrom.ContainsKey( From[d].Seg + "." + From[d].Mtl ) ) KindFrom[From[d].Seg + "." + From[d].Mtl] = m;
			foreach( Tri x in P.Where( x => !x.Used && (_Flags( x.M ) & 1) == 0 && x.Area > 0.05 ).ToList() ) {
				Vec3 c = new Vec3( (x.V[0].Pos.X + x.V[1].Pos.X + x.V[2].Pos.X) / 3, (x.V[0].Pos.Y + x.V[1].Pos.Y + x.V[2].Pos.Y) / 3, (x.V[0].Pos.Z + x.V[1].Pos.Z + x.V[2].Pos.Z) / 3 );
				if( Made.Any( m => In[m].Any( d => d.Tex == x.Tex && (_Dot( d.N, x.N ) > 0.9 || (_Dot( d.N, x.N ) < -0.9 && (_Two( m ) || (Item.ContainsKey( d ) && Item[d][0] == 'P')))) && In3( d, c, 0.05 ) ) ) ) continue;
				ApeMaterial k; if( !KindFrom.TryGetValue( x.Seg + "." + x.Mtl, out k ) ) k = Made.FirstOrDefault( m => In[m].Any( d => d.Tex == x.Tex && Item.ContainsKey( d ) && KindOrder.FullKey( From[d].M ) == KindOrder.FullKey( x.M ) ) );
				if( k == null ) {
					// (a kind none of theirs compiles to)
					string sK = x.Seg + "." + x.Mtl; List<Tri> N; if( !OwnKinds.TryGetValue( sK, out N ) ) OwnKinds[sK] = N = new List<Tri>();
					N.Add( x ); x.Used = true; nOwn++;
					continue;
				}
				List<Tri> L; if( !Own.TryGetValue( k, out L ) ) Own[k] = L = new List<Tri>();
				L.Add( x ); x.Used = true; Item[x] = x.Seg + "." + x.Mtl + "." + x.At + "a"; From[x] = x; nOwn++;
				if( s_bSay ) Say.AppendFormat( "  retail's own: {0} {1} area {2:F2} at {3:F2} {4:F2} {5:F2}\n", Item[x], x.Tex, x.Area, c.X, c.Y, c.Z );
			}
			var Out = new List<string>(); int nMiss = 0, nEmpty = 0; var MissTex = new Dictionary<string, int>();
			// (an undrawn one with no collision left no trace in the master; pasm counted it all the same: by its place, no drawn data in it)
			foreach( ApeMaterial m in Made ) if( (_Flags( m ) & 1) != 0 ) {
				Tri Host = In[m].Where( d => Item.ContainsKey( d ) ).Select( d => From[d] ).FirstOrDefault() ?? P.FirstOrDefault( x => (_Flags( x.M ) & 1) != 0 );
				if( Host != null ) foreach( Tri d in In[m] ) if( !Item.ContainsKey( d ) ) {
					Item[d] = "N" + string.Join( ",", d.V.SelectMany( v => new[] { v.Pos.X, v.Pos.Y, v.Pos.Z } ).Select( c => c.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) ) ); From[d] = Host; nBare++;
				}
			}
			// (a sliver of a cut one that pasm bent out of its plane goes with it)
			int nSliver = 0;
			foreach( Tri d in Cut ) foreach( Tri x in Near( d ).Where( x => x.Tex == d.Tex && x.V.All( v => In3( d, v.Pos, 0.1 ) ) ).ToList() ) { x.Used = true; nSliver++; }
			foreach( ApeMaterial m in Made ) foreach( Tri d in In[m] ) if( Item.ContainsKey( d ) ) foreach( Tri x in Near( d ).Where( x => (x.Tex == d.Tex || (_Flags( x.M ) & 1) != 0) && x.V.All( v => In3( d, v.Pos, 0.15 ) ) ).ToList() ) { x.Used = true; nSliver++; }
			foreach( ApeMaterial m in Made ) {
				var L = In[m].Where( d => Item.ContainsKey( d ) ).ToList();
				if( Own.ContainsKey( m ) ) L = bFirst ? Own[m].Concat( L ).ToList() : L.Concat( Own[m] ).ToList();
				foreach( Tri d in In[m] ) if( !Item.ContainsKey( d ) ) { nMiss++; int n; string k = d.Tex + ((_Flags( m ) & 1) != 0 ? " (undrawn)" : ""); MissTex.TryGetValue( k, out n ); MissTex[k] = n + 1; if( s_bSay ) { var Nr = Near( d ).Where( x => x.V.Any( v => _Far( v.Pos, d.V[0].Pos ) < 0.05 || _Far( v.Pos, d.V[1].Pos ) < 0.05 || _Far( v.Pos, d.V[2].Pos ) < 0.05 ) ).ToList(); Say.AppendFormat( "  missing: {0} flags {1:x} two {2} area {3:F4} edges {4:F3} {5:F3} {6:F3} at {7:F2} {8:F2} {9:F2}, unused pieces at a corner {10}: {11}\n", d.Tex, _Flags( m ), _Two( m ), d.Area, _Far( d.V[0].Pos, d.V[1].Pos ), _Far( d.V[1].Pos, d.V[2].Pos ), _Far( d.V[2].Pos, d.V[0].Pos ), d.V[0].Pos.X, d.V[0].Pos.Y, d.V[0].Pos.Z, Nr.Count, string.Join( " ", Nr.Take( 4 ).Select( x => x.Seg + "." + x.Mtl + "." + x.At + "=" + x.Tex + ":" + x.Area.ToString( "F4" ) ) ) ); } }
				if( L.Count == 0 ) { nEmpty++; continue; }
				var Src = L.GroupBy( d => From[d].Seg + "." + From[d].Mtl ).OrderByDescending( g => g.Count() ).First().Key;
				Out.Add( string.Format( "#! walk kind {0} {1:x} {2} {3}", Src, _Flags( m ), _Two( m ) ? 1 : 0, m.Commands.OrderNum ) );
				var S = new StringBuilder( "#! walk tris" );
				for( int i = 0; i < L.Count; ) {
					string s = Item[L[i]]; int n = 1;
					if( s[0] != 'P' && s[0] != 'N' ) while( i + n < L.Count && Item[L[i + n]] == From[L[i]].Seg + "." + From[L[i]].Mtl + "." + (From[L[i]].At + n) + s[s.Length - 1] ) n++;
					S.Append( ' ' ).Append( s ); if( n > 1 ) S.Append( '+' ).Append( n );
					i += n;
				}
				Out.Add( S.ToString() );
			}
			// (the alphas: the commonest of the art's for each 255th the master holds, the vertices that had another on their own)
			var ByByte = new Dictionary<int, Dictionary<float, int>>(); var ByVert = new Dictionary<string, Tuple<int, float>>();
			foreach( var p in Item ) {
				if( p.Key == From[p.Key] || (_Flags( p.Key.M ) & 1) != 0 ) continue;
				Tri d = p.Key, x = From[d]; string[] c = null;
				if( p.Value[0] == 'P' ) c = p.Value.Substring( 1 ).Split( ',' ).Select( z => z.IndexOf( '@' ) >= 0 ? null : z.TrimStart( '-' ) ).ToArray();
				else if( p.Value[0] != 'N' ) { int[] q = LmWalk.Turns[LmWalk.LETTERS.IndexOf( p.Value[p.Value.Length - 1] )]; c = q.Select( k => x.Seg + ":" + x.I[k] ).ToArray(); }
				if( c == null ) continue;
				for( int k = 0; k < 3; k++ ) {
					if( c[k] == null || ByVert.ContainsKey( c[k] ) ) continue;
					string[] r = c[k].Split( ':' ); float fOur = f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )].A, fArt = d.V[k].A; int n = LmWalk.Byte( fOur );
					if( (int)((double)fArt * 255.0) != n ) continue;
					ByVert[c[k]] = Tuple.Create( n, fArt ); Dictionary<float, int> H; if( !ByByte.TryGetValue( n, out H ) ) ByByte[n] = H = new Dictionary<float, int>(); int h; H.TryGetValue( fArt, out h ); H[fArt] = h + 1;
				}
			}
			var Common = ByByte.ToDictionary( p => p.Key, p => p.Value.OrderByDescending( z => z.Value ).ThenBy( z => z.Key ).First().Key );
			Func<float, string> R9 = z => z.ToString( "R", System.Globalization.CultureInfo.InvariantCulture );
			var A1 = Common.Where( p => Math.Abs( p.Value - p.Key / 255f ) > 1e-7 ).OrderBy( p => p.Key ).Select( p => p.Key + "=" + R9( p.Value ) ).ToList();
			var A2 = ByVert.Where( p => p.Value.Item2 != Common[p.Value.Item1] ).Select( p => p.Key + "=" + R9( p.Value.Item2 ) ).ToList();
			var Theirs = new List<string>();
			foreach( var p in OwnKinds ) {
				Tri x0 = p.Value[0]; Theirs.Add( string.Format( "#! walk kind {0} {1:x} {2} {3}", p.Key, _Flags( x0.M ), _Two( x0.M ) ? 1 : 0, x0.M.Commands.OrderNum ) );
				Theirs.Add( "#! walk tris " + string.Join( " ", p.Value.Select( x => p.Key + "." + x.At + "a" ) ) );
				if( s_bSay ) Say.AppendFormat( "  retail's own kind: {0} {1} flags {2:x}, {3} triangles, area {4:F2}\n", p.Key, x0.Tex, _Flags( x0.M ), p.Value.Count, p.Value.Sum( x => x.Area ) );
			}
			if( bFirst ) Out.InsertRange( 0, Theirs ); else Out.AddRange( Theirs );
			if( A1.Count + A2.Count > 0 ) Out.Insert( 0, "#! walk alpha " + string.Join( " ", A1.Concat( A2 ) ) );
			// (what no designers' triangle took stands after them, in its own materials; where every one of theirs has its place it is left out:
			// thin pieces of cut ones lying just outside, and retail's volume keys count the source without them, Research 4 by 127 to the triangle)
			int nLeft = 0, nLeftDrawn = 0, nOut = nMiss == 0 ? P.Count( x => !x.Used ) : 0; double fOut = nMiss == 0 ? P.Where( x => !x.Used ).Sum( x => x.Area ) : 0;
			if( nMiss == 0 ) foreach( Tri x in P.Where( x => !x.Used ) ) { x.Used = true; if( s_bSay ) Say.AppendFormat( "  out: {0}.{1}.{2} {3} flags {4:x} area {5:F3} at {6:F2} {7:F2} {8:F2}\n", x.Seg, x.Mtl, x.At, x.Tex, _Flags( x.M ), x.Area, x.V[0].Pos.X, x.V[0].Pos.Y, x.V[0].Pos.Z ); }
			foreach( var g in P.Where( x => !x.Used ).GroupBy( x => x.Seg + "." + x.Mtl ) ) {
				Tri x0 = g.First(); Out.Add( string.Format( "#! walk kind {0} {1:x} {2}", g.Key, _Flags( x0.M ), _Two( x0.M ) ? 1 : 0 ) );
				Out.Add( "#! walk tris " + string.Join( " ", g.Select( x => g.Key + "." + x.At + "a" ) ) );
				nLeft += g.Count(); if( (_Flags( x0.M ) & 1) == 0 ) nLeftDrawn += g.Count();
				if( s_bSay ) Say.AppendLine( "  left: " + g.Key + " " + x0.Tex + " flags " + _Flags( x0.M ).ToString( "x" ) + " " + g.Count() + " triangles, area " + g.Sum( x => x.Area ).ToString( "F2" ) );
			}
			Say.AppendFormat( "walk made: {0} kinds; {1} triangles whole ({2} by the back), {3} cut, {4} whole by place alone; {5} of the designers' not found{6}, {7} kinds empty; {8} pieces left ({9} drawn), {10} slivers of cut ones, {11} undrawn ones by place, {12} by their corners alone ({13} corners not in the master); {14} pieces left out, area {15:F1}; {16} cut otherwise in retail, {17} retail's own, {18} the other way round; alphas {19} values, {20} vertices on their own", Made.Count, anPass[0], nTurned, anPass[1] + anPass[3] + anPass[4] + anPass[5], anPass[2], nMiss,
				nMiss > 0 ? " (" + string.Join( ", ", MissTex.OrderByDescending( x => x.Value ).Take( 6 ).Select( x => x.Key + " " + x.Value ) ) + ")" : "", nEmpty, nLeft, nLeftDrawn, nSliver, nBare, anPass[5], nLiteral, nOut, fOut, nOther, nOwn, nInside, A1.Count, A2.Count );
			nOwnTris = nOwn;
			return Out;
		}
	}
}
