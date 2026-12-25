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
		class Tri { public int Seg, Mtl, At, Obj = -1; public ApeMaterial M; public ApeVert[] V; public uint[] I; public bool Used; public double[] N; public double Area; public string Tex; }
		public static bool s_bSay;
		public static HashSet<int> BareKinds = new HashSet<int>();		// (the kinds, by their place among the last walk's, of nothing but undrawn triangles the master has no trace of)
		const double TOL = 0.02;

		static double[] _D( Vec3 a, Vec3 b ) { return new[] { (double)a.X - b.X, (double)a.Y - b.Y, (double)a.Z - b.Z }; }
		static double _Dot( double[] a, double[] b ) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
		static double[] _X( double[] u, double[] v ) { return new[] { u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0] }; }
		static double _Far( Vec3 a, Vec3 b ) { double[] d = _D( a, b ); return Math.Sqrt( _Dot( d, d ) ); }
		static string _Bits( string sKey, Vec3[] p ) { return sKey + "|" + string.Join( "|", p.Select( v => FBits.Of( v.X + 0f ).ToString( "x8" ) + FBits.Of( v.Y + 0f ).ToString( "x8" ) + FBits.Of( v.Z + 0f ).ToString( "x8" ) ).OrderBy( z => z, StringComparer.Ordinal ) ); }
		static ApeVert Copy( ApeVert v ) { BinWriter W = new BinWriter(); v.Write( W ); return ApeVert.Read( new ApeReader( W.ToArray() ) ); }
		static string _Lit( ApeVert o, int nLayers ) {
			int n = Math.Max( 1, Math.Min( 4, nLayers ) ); while( n > 1 && o.U[n - 1] == 0 && o.V[n - 1] == 0 ) n--;		// (past the layers the art's file holds nothing sensible)
			Func<IEnumerable<float>, string> S = z => string.Join( "/", z.Select( x => x == 0 && 1 / x < 0 ? "-0" : x.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) ) );
			return S( new[] { o.Pos.X, o.Pos.Y, o.Pos.Z, o.Norm.X, o.Norm.Y, o.Norm.Z }.Concat( Enumerable.Range( 0, n ).SelectMany( z => new[] { o.U[z], o.V[z] } ) ) ) + "#" + S( new[] { o.R, o.G, o.B, o.A } );
		}
		// A triangle with a corner where the master has no vertex at all: not a face pasm dropped, one that was changed...
		static bool _NoCorner( Tri d, Dictionary<string, List<Vec3>> AtPos ) { return d.V.Any( v => !AtPos.ContainsKey( _Bits( "", new[] { v.Pos } ) ) ); }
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

		public static List<string> Make( ApeFile f, ApeFile Des, StringBuilder Say, bool bFirst, out int nOwnTris, PasmClip Clip = null, XbWorld w = null ) {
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
				for( int t = 0; t * 3 + 2 < m.NumIndices; t++ ) { Tri x = _Tri( sg, m, t ); x.Obj = Des.Segments.IndexOf( sg ); if( !_Zero( x ) ) In[a].Add( x ); }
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
			int[] anPass = new int[7]; var Cut = new List<Tri>(); int nTurned = 0, nLiteral = 0;
			// (0: whole, the same material's texture; 1: cut; 2: whole, whatever its texture (an undrawn material's name is not in the master);
			// 3: cut, wider (pasm's cut moves a corner of a sliver, 0.1 at most seen); 4: cut and undrawn, whatever its texture;
			// 5: whatever the pieces cover, where each corner is found. pasm left some thin pieces out, and the volume keys say the designers'
			// sources are retail's own, triangle for triangle (every key right in all the campaign worlds but Journey 2))
			Func<Tri, Vec3, double, bool> In3 = ( d, p, tol ) => {
				if( Math.Abs( _Dot( _D( p, d.V[0].Pos ), d.N ) ) > tol ) return false;
				for( int k = 0; k < 3; k++ ) { double[] e = _D( d.V[(k + 1) % 3].Pos, d.V[k].Pos ); if( _Dot( _X( e, _D( p, d.V[k].Pos ) ), d.N ) / Math.Max( Math.Sqrt( _Dot( e, e ) ), 1e-9 ) < -tol ) return false; }
				return true;
			};
			int nInside = 0; var Left = new Dictionary<string, int>(); var Theirs2 = new HashSet<string>(); var By = new Dictionary<Tri, List<Tri>>();
			foreach( int nPass in new[] { 0, 1, 3, 6, 2, 4, 5 } ) {
				if( nPass == 5 ) foreach( ApeMaterial m in Made ) foreach( Tri d in In[m] ) if( !Item.ContainsKey( d ) ) {
					// (the same triangle the other way round, against its own normals: retail has the object turned inside out since, Research 4's door
					// frame in volume 36; one turned that lies with its normals was turned by the stripper, and the designers' way round stands)
					Tri b = _Two( m ) ? null : AtPlace( d.V[0].Pos ).FirstOrDefault( x => !x.Used && x.Tex == d.Tex && _Dot( x.N, d.N ) < -0.9 && x.V.Average( v => v.Norm.X * x.N[0] + v.Norm.Y * x.N[1] + v.Norm.Z * x.N[2] ) < -0.5
						&& d.V.All( v => x.V.Any( z => _Far( v.Pos, z.Pos ) < 0.01 ) ) );
					if( b != null ) {
						int kb = Enumerable.Range( 0, 3 ).OrderBy( k => _Far( b.V[k].Pos, d.V[0].Pos ) ).First();
						b.Used = true; From[d] = b; Item[d] = b.Seg + "." + b.Mtl + "." + b.At + LmWalk.LETTERS[kb]; nInside++;
					}
				}
				foreach( ApeMaterial m in Made ) {
				if( nPass == 4 && (_Flags( m ) & 1) == 0 ) continue;
				double fTol = nPass == 5 ? 0.15 : nPass == 3 ? 0.1 : nPass == 4 ? 0.05 : TOL;
				bool bTwo = _Two( m ); int nLay = Math.Max( 1, Math.Min( 4, (int)m.LayersUsed ) );
				foreach( Tri d in In[m] ) {
					if( Item.ContainsKey( d ) ) continue;
					if( nPass == 0 || nPass == 2 || nPass == 6 ) {
						// (exactly there first: one 0.003 off may be the large piece of a triangle that reaches just past a cell, Hold 1's seven slivers)
						double fAt = nPass == 0 ? 0.0002 : 0.01;
						Tri Best = null; int nBest = 0; double fBest = double.MaxValue;
						foreach( Tri x in Near( d ) ) {
							if( (nPass != 2 && x.Tex != d.Tex) || _Zero( x ) ) continue;
							for( int k = 0; k < 6; k++ ) {
								int[] q = LmWalk.Turns[k];
								if( k > 2 && !bTwo ) break;
								if( _Far( x.V[q[0]].Pos, d.V[0].Pos ) > fAt || _Far( x.V[q[1]].Pos, d.V[1].Pos ) > fAt || _Far( x.V[q[2]].Pos, d.V[2].Pos ) > fAt ) continue;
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
							bool bBack = _Dot( x.N, d.N ) < 0; e = e * 1000 + _UV( x.V[j], d.V[k], nLay ) + (bBack ? 0.001 : 0);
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
						C[k] = x.Seg + ":" + x.I[j] + "@" + _Lit( o, nLay );
						nLiteral++;
					}
					if( C.Any( x => x == null ) ) continue;
					// (a corner no piece has just there: the piece was cut a little short of it)
					if( (_Flags( m ) & 1) == 0 ) for( int k = 0; k < 3; k++ ) {
						if( C[k].IndexOf( '@' ) >= 0 ) continue;
						string[] r = C[k].TrimStart( '-' ).Split( ':' ); ApeVert o = d.V[k]; if( _Far( f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )].Pos, o.Pos ) < 0.0002 ) continue;
						C[k] = C[k].TrimStart( '-' ) + "@" + _Lit( o, nLay );
						nLiteral++;
					}
					// (two corners of a thin one put on one vertex: pasm would leave it out as it loads the source, and the keys count it)
					if( (_Flags( m ) & 1) == 0 ) {
						Vec3[] p = C.Select( x => { string[] r = x.TrimStart( '-' ).Split( ':', '@' ); return r.Length > 2 ? new Vec3( 1e9f, 0, 0 ) : f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )].Pos; } ).ToArray();
						bool bClosed = Enumerable.Range( 0, 3 ).Any( k => p[k].X < 1e8f && _Far( p[k], p[(k + 1) % 3] ) < 0.0001 );
						if( bClosed ) for( int k = 0; k < 3; k++ ) if( p[k].X < 1e8f ) {
							ApeVert o = d.V[k]; C[k] = C[k].TrimStart( '-' ) + "@" + _Lit( o, nLay );
							nLiteral++;
						}
					}
					foreach( Tri x in bTwo ? Got : Cover ) x.Used = true; By[d] = (bTwo ? Got : Cover).ToList();
					if( nPass == 5 && s_bSay ) Say.AppendFormat( "  bycorners: {0} flags {1:x} area {2:F2} cover {3:F2} in {4}: {5}\n", d.Tex, _Flags( m ), d.Area, Cover.Sum( x => x.Area ), Cover.Count, string.Join( " ", d.V.Select( v => string.Format( "({0:F2} {1:F2} {2:F2})", v.Pos.X, v.Pos.Y, v.Pos.Z ) ) ) );
					Item[d] = "P" + string.Join( ",", C ); From[d] = Cover.OrderBy( x => x.Seg ).ThenBy( x => x.Mtl ).ThenBy( x => x.At ).FirstOrDefault() ?? Around( d ).Concat( P ).Where( x => x.Tex == d.Tex ).OrderBy( x => _Two( x.M ) == bTwo ? 0 : 1 ).First(); anPass[nPass]++; Cut.Add( d );
				}
			}
			}
			int nBare = 0, nSkirt = 0, nTint = 0, nFlip = 0; var Turned = new HashSet<ApeVert>(); var Parents = new HashSet<Tri>(); int nNorm = 0, nCutN = 0, nFill = 0, nNoFill = 0; var Head = new Dictionary<ApeMaterial, string>(); var OwnHead = new Dictionary<string, string>();
			// the lines...
			// (what pasm's own cut makes of a triangle of theirs must be in retail's compiled world; where it is not, retail's artists went on after that
			// file was kept (Comm 3's terrain).  Then retail's own pieces stand there, whole triangles where the finder can tell them)
			int nReject = 0, nParent = 0, nPiece = 0;
			var AtPos = new Dictionary<string, List<Vec3>>();
			if( w != null ) foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; for( int b = 0; b < X.VBs.Count; b++ ) for( int i = 0; i < X.VBs[b].VtxCount; i++ ) {
				XbMesh.Vertex y = X.GetVertex( b, i ); string k = _Bits( "", new[] { y.Pos } ); foreach( string z in new[] { k, v.ID + k } ) { List<Vec3> L; if( !AtPos.TryGetValue( z, out L ) ) AtPos[z] = L = new List<Vec3>(); L.Add( y.Norm ); } } }
			if( Clip != null ) {
				var There = new Dictionary<string, List<Vec3[]>>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) foreach( XbMaterial m in w.Meshes[v.WorldGeo].Materials ) {
					string k = v.ID + "|" + (m.Layers[0] == null ? "" : (m.Layers[0].Name ?? "").ToLowerInvariant()); List<Vec3[]> L; if( !There.TryGetValue( k, out L ) ) There[k] = L = new List<Vec3[]>();
					foreach( XbCluster c in m.Clusters ) foreach( int[] t in w.Meshes[v.WorldGeo].Triangles( c ) ) L.Add( t.Select( i => w.Meshes[v.WorldGeo].GetVertex( c.VB, i ).Pos ).ToArray() );
				}
				// (bit for bit whichever way round: the stripper turns some faces; near ones are looked for only where that fails)
				foreach( var p in There ) foreach( Vec3[] t in p.Value ) { string k = _Bits( p.Key, t ); int n; Left.TryGetValue( k, out n ); Left[k] = n + 1; }
				var AllBits = new HashSet<string>( Left.Keys );
				// (every face that collides is in the collision, a repeated one the stripper dropped too: a colliding one of theirs in neither was changed, Sneak 2's statue base)
				var InColl = new HashSet<string>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbCollTri c in X.CollTris ) InColl.Add( _Bits( v.ID + "", c.Idx.Select( i => X.GetVertex( c.VB, i ).Pos ).ToArray() ) ); }
				var Changed = new HashSet<Tri>();
				var Bad = new List<KeyValuePair<ApeMaterial, Tri>>();
				foreach( ApeMaterial m in Made ) if( (_Flags( m ) & 1) == 0 ) foreach( Tri d in In[m] ) {
					if( !Item.ContainsKey( d ) ) continue;
					var t = d.V.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray(); List<Vec3[]> L; bool bAll = true; int nExact = 0; var Close = new List<string>();
					foreach( PasmClip.Piece p in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) {
						string sB = _Bits( p.Vol + "|" + d.Tex, p.V.Select( x => x.P ).ToArray() ); if( AllBits.Contains( sB ) ) { nExact++; Left[sB]--; Theirs2.Add( sB ); continue; }
						double[] z = _X( _D( p.V[1].P, p.V[0].P ), _D( p.V[2].P, p.V[0].P ) ); if( Math.Sqrt( _Dot( z, z ) ) < 0.2 ) continue;
						// (a whole one that is in the collision just so is retail's, drawn or not: a doubled object's faces the strip hides, we02)
						if( Item[d][0] == 'P' && m.Commands.NoColl == 0 && !p.Cut && InColl.Contains( _Bits( p.Vol + "", p.V.Select( x => x.P ).ToArray() ) ) ) { nExact++; continue; }
						// (a whole one has to be there exactly: a changed object may lie within a hair of the old one)
						if( Item[d][0] == 'P' && m.Commands.NoColl == 0 && !p.Cut && !InColl.Contains( _Bits( p.Vol + "", p.V.Select( x => x.P ).ToArray() ) ) ) { bAll = false; continue; }
						Vec3[] y0 = There.TryGetValue( p.Vol + "|" + d.Tex, out L ) ? L.FirstOrDefault( r => p.V.All( x => r.Any( y => _Far( x.P, y ) < 0.05 ) ) ) : null;
						if( y0 != null && (m.Commands.NoColl != 0 || p.V.All( x => AtPos.ContainsKey( p.Vol + _Bits( "", new[] { x.P } ) ) )) ) Close.Add( _Bits( p.Vol + "|" + d.Tex, y0 ) ); else bAll = false;
					}
					// (near is good enough beside pieces exactly there, one near tie in pasm's fan, Factory; not where none is)
					if( Close.Count > 1 && nExact == 0 && Item[d][0] == 'P' && m.Commands.NoColl == 0 ) bAll = false; else foreach( string sB in Close ) { Left[sB]--; Theirs2.Add( sB ); }
					// (only one retail's pieces had to be found for, or a large one no piece was found for: a whole one that is not compiled is a repeated or thin face the stripper dropped, and the keys count it)
					if( !bAll && Item[d][0] == 'P' && m.Commands.NoColl == 0 && !Clip.Clip( t, PasmClip.FaceNormal( t ) ).Any( p => InColl.Contains( _Bits( p.Vol + "", p.V.Select( x => x.P ).ToArray() ) ) ) ) { Changed.Add( d ); Bad.Add( new KeyValuePair<ApeMaterial, Tri>( m, d ) ); continue; }
					if( !bAll && Item[d][0] == 'P' && ((By.ContainsKey( d ) && By[d].Count > 0) || d.Area > 1 || _NoCorner( d, AtPos )) ) Bad.Add( new KeyValuePair<ApeMaterial, Tri>( m, d ) );
				}
				if( Bad.Count > 0 ) {
					var Places = Bad.Select( b => Tuple.Create( b.Key, In[b.Key].IndexOf( b.Value ), b.Value ) ).ToList(); var Add = new List<Tuple<ApeMaterial, int, Tri>>();
					foreach( var b in Bad ) { nReject++; if( !By.ContainsKey( b.Value ) ) By[b.Value] = _NoCorner( b.Value, AtPos ) || Changed.Contains( b.Value ) ? new List<Tri>() : new List<Tri> { From[b.Value] }; foreach( Tri x in By[b.Value] ) x.Used = false; Item.Remove( b.Value ); if( s_bSay ) Say.AppendFormat( "  not retail's: {0} at {1}\n", b.Value.Tex, string.Join( " ", b.Value.V.Select( v => v.Pos.ToString() ) ) ); }
					Func<string, Vec3, Tuple<ApeMaterial, int, Tri>> Next = ( sTex, c ) => Places.Where( z => z.Item3.Tex == sTex ).OrderBy( z => z.Item3.V.Min( v => _Far( v.Pos, c ) ) + z.Item3.V.Max( v => _Far( v.Pos, c ) ) ).FirstOrDefault();
					// (its kind by what it is compiled in, a texture may have several, Comm 3's terrain by W3; its place beside the one of that kind it is nearest to)
					var KindOf = new Dictionary<string, ApeMaterial>(); var BadT = new HashSet<Tri>( Bad.Select( b => b.Value ) );
					foreach( ApeMaterial m in Made ) foreach( Tri d in In[m] ) if( Item.ContainsKey( d ) && !BadT.Contains( d ) && !KindOf.ContainsKey( From[d].Seg + "." + From[d].Mtl ) ) KindOf[From[d].Seg + "." + From[d].Mtl] = m;
					Func<Tri, Vec3, Tuple<ApeMaterial, int, Tri>> NextK = ( x, c ) => {
						ApeMaterial K; if( !KindOf.TryGetValue( x.Seg + "." + x.Mtl, out K ) ) return Next( x.Tex, c );
						return Places.Where( z => z.Item1 == K ).OrderBy( z => z.Item3.V.Min( v => _Far( v.Pos, c ) ) + z.Item3.V.Max( v => _Far( v.Pos, c ) ) ).FirstOrDefault()
							?? Enumerable.Range( 0, In[K].Count ).OrderBy( i => In[K][i].V.Min( v => _Far( v.Pos, c ) ) + In[K][i].V.Max( v => _Far( v.Pos, c ) ) ).Select( i => Tuple.Create( K, i, In[K][i] ) ).FirstOrDefault();
					};
					foreach( var q in ParentFinder.Of( w ) ) {
						if( !Bad.Any( b => b.Value.Tex == q.Item1 ) ) continue;
						Tri d = new Tri { Tex = q.Item1, V = q.Item2.Select( x => new ApeVert { Pos = x } ).ToArray(), M = null }; double[] c = _X( _D( d.V[1].Pos, d.V[0].Pos ), _D( d.V[2].Pos, d.V[0].Pos ) ); double l = Math.Sqrt( _Dot( c, c ) ); if( l <= 0 ) continue;
						d.N = new[] { c[0] / l, c[1] / l, c[2] / l }; d.Area = l / 2;
						var Got = Near( d ).Where( x => x.Tex == d.Tex && _Dot( x.N, d.N ) > 0.9 && x.V.All( v => In3( d, v.Pos, 0.03 ) ) ).ToList(); if( Got.Count < 2 || Math.Abs( Got.Sum( x => x.Area ) - d.Area ) > 0.005 * d.Area + 0.02 ) continue;
						string[] C = new string[3];
						for( int k = 0; k < 3; k++ ) foreach( Tri x in Got ) for( int j = 0; j < 3 && C[k] == null; j++ ) if( _Far( x.V[j].Pos, d.V[k].Pos ) < 0.0005 ) { C[k] = x.Seg + ":" + x.I[j]; d.V[k] = x.V[j]; }
						var at = NextK( Got[0], d.V[0].Pos ); if( C.Any( x => x == null ) || at == null ) continue;
						// (and pasm's cut of it has to give just those: else the pieces stand as they are)
						var tq = d.V.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray();
						if( Clip.Clip( tq, PasmClip.FaceNormal( tq ) ).Any( p => !AllBits.Contains( _Bits( p.Vol + "|" + d.Tex, p.V.Select( x => x.P ).ToArray() ) ) ) ) continue;
						foreach( Tri x in Got ) x.Used = true;
						d.M = at.Item1; Item[d] = "P" + string.Join( ",", C ); From[d] = Got[0]; Parents.Add( d ); Add.Add( Tuple.Create( at.Item1, at.Item2, d ) ); nParent++;
					}
					foreach( var b in Bad ) foreach( Tri x in By[b.Value] ) if( !x.Used ) { var at = NextK( x, x.V[0].Pos ); if( at == null ) continue; x.Used = true; Item[x] = x.Seg + "." + x.Mtl + "." + x.At + "a"; From[x] = x; Add.Add( Tuple.Create( at.Item1, at.Item2, x ) ); nPiece++; }
					foreach( ApeMaterial gm in Bad.Select( b => b.Key ).Concat( Add.Select( z => z.Item1 ) ).Distinct().ToList() ) {
						var L = new List<Tri>(); var Old = In[gm]; var Gone = BadT;
						for( int i = 0; i < Old.Count; i++ ) { if( !Gone.Contains( Old[i] ) ) L.Add( Old[i] ); L.AddRange( Add.Where( z => z.Item1 == gm && z.Item2 == i ).Select( z => z.Item3 ) ); }
						In[gm] = L;
					}
				}
			}
			// (a drawn piece on none of their triangles is retail's own, from a triangle the designers' file does not have, Research 4's door frame:
			// it goes to the end of the kind it compiles to, or with bFirst to its start; which one, retail's volume keys say)
			var Corners = new HashSet<string>( Made.SelectMany( m => In[m] ).Where( d => Item.ContainsKey( d ) ).GroupBy( d => _Bits( d.Tex, d.V.Select( v => v.Pos ).ToArray() ) ).Where( g => g.Count() > 1 ).SelectMany( g => g ).SelectMany( d => d.V.Select( v => d.Tex + _Bits( "", new[] { v.Pos } ) ) ) );
			int nOwn = 0; var OwnKinds = new Dictionary<string, List<Tri>>(); var Own = new Dictionary<ApeMaterial, List<Tri>>(); var KindFrom = new Dictionary<string, ApeMaterial>();
			foreach( ApeMaterial m in Made ) foreach( Tri d in In[m] ) if( Item.ContainsKey( d ) && !KindFrom.ContainsKey( From[d].Seg + "." + From[d].Mtl ) ) KindFrom[From[d].Seg + "." + From[d].Mtl] = m;
			// (a thin one only beside another of retail's own: elsewhere it is a sliver of one of theirs)
			var OwnEnds = new HashSet<string>();
			foreach( Tri x in P.Where( x => !x.Used && (_Flags( x.M ) & 1) == 0 ).OrderBy( x => x.Area > 0.05 ? 0 : 1 ).ToList() ) {
				var Ends = x.V.Select( v => x.Tex + _Bits( "", new[] { v.Pos } ) ).ToArray(); if( x.Area <= 0.05 && (Clip == null || Ends.Count( z => OwnEnds.Contains( z ) ) < 2) ) continue;
				Vec3 c = new Vec3( (x.V[0].Pos.X + x.V[1].Pos.X + x.V[2].Pos.X) / 3, (x.V[0].Pos.Y + x.V[1].Pos.Y + x.V[2].Pos.Y) / 3, (x.V[0].Pos.Z + x.V[1].Pos.Z + x.V[2].Pos.Z) / 3 );
				if( Made.Any( m => In[m].Any( d => d.Tex == x.Tex && (_Dot( d.N, x.N ) > 0.9 || (_Dot( d.N, x.N ) < -0.9 && (_Two( m ) || (Item.ContainsKey( d ) && Item[d][0] == 'P')))) && In3( d, c, 0.05 ) ) ) ) continue;
				// (and only while the compiled world has one more there than theirs make: a repeated face the stripper dropped is in the decompile, from the collision)
				if( Clip != null ) { string sB = w.Volumes.Where( v => v.WorldGeo >= 0 ).Select( v => _Bits( v.ID + "|" + x.Tex, x.V.Select( z => z.Pos ).ToArray() ) ).FirstOrDefault( z => { int h; return Left.TryGetValue( z, out h ) && h > 0 && !Theirs2.Contains( z ); } ); if( sB == null ) continue; Left[sB]--; }
				// (nor one whose corners are all corners of faces they have twice: a strip that turns back over faces the art has twice draws such joints, Journey 1's torches)
				if( x.V.All( v => Corners.Contains( x.Tex + _Bits( "", new[] { v.Pos } ) ) ) ) continue;
				foreach( string z in Ends ) OwnEnds.Add( z );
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
			// (an undrawn one that collides has all its cut corners in the buffers of its volumes; one that has not was changed after the art's file was kept, Trace's
			// "clip_vehicle32": the master's own undrawn triangles there that none of theirs covers stand in its place)
			var CollOrd = new HashSet<string>();		// (the collision's triangles, the corners as pasm's cut had them: 0, 2, 1 there)
			if( w != null ) foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbCollTri c in X.CollTris ) CollOrd.Add( v.ID + "|" + string.Join( "|", new[] { 0, 2, 1 }.Select( i => _Bits( "", new[] { X.GetVertex( c.VB, c.Idx[i] ).Pos } ) ) ) ); }
			int nSwap = 0, nTheirs = 0;
			if( Clip != null ) foreach( ApeMaterial m in Made ) if( (_Flags( m ) & 1) != 0 && m.Commands.NoColl == 0 ) {
				var Gone = new List<Tri>(); var Vols = new HashSet<int>();
				foreach( Tri d in In[m] ) {
					if( !Item.ContainsKey( d ) ) continue; var t = d.V.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray();
					var AllP = Clip.Clip( t, PasmClip.FaceNormal( t ) ); var Off = AllP.Where( p => p.V.Any( x => !AtPos.ContainsKey( p.Vol + _Bits( "", new[] { x.P } ) ) ) ).ToList();
					// (most of its pieces: one line of cuts a step off is not another triangle, Invasion's great clip plane)
					if( Off.Count * 2 <= AllP.Count ) continue;
					Gone.Add( d ); foreach( PasmClip.Piece p in Off ) Vols.Add( p.Vol );
				}
				if( Gone.Count == 0 ) continue;
				int nAt = In[m].IndexOf( Gone[0] ); foreach( Tri d in Gone ) { Item.Remove( d ); In[m].Remove( d ); nTheirs++; if( s_bSay ) Say.AppendFormat( "  not retail's: undrawn at {0}\n", string.Join( " ", d.V.Select( v => v.Pos.ToString() ) ) ); }
				var Kept = Made.Where( z => (_Flags( z ) & 1) != 0 ).SelectMany( z => In[z] ).Where( d => Item.ContainsKey( d ) ).ToList();
				foreach( Tri x in P.Where( x => (_Flags( x.M ) & 1) != 0 && x.M.Commands.NoColl == 0 && Vols.Contains( (int)w.Volumes.First( v => v.WorldGeo == x.Seg ).ID ) ).ToList() ) {
					if( Kept.Any( d => _Dot( x.N, d.N ) > 0.9 && x.V.All( v => In3( d, v.Pos, 0.05 ) ) ) ) continue;
					Item[x] = x.Seg + "." + x.Mtl + "." + x.At + "a"; From[x] = x; x.Used = true; In[m].Insert( nAt++, x ); nSwap++; if( s_bSay ) Say.AppendFormat( "  retail's own undrawn: {0} at {1}\n", Item[x], string.Join( " ", x.V.Select( v => v.Pos.ToString() ) ) );
				}
			}
			BareKinds.Clear(); var Bare = new HashSet<Tri>();
			// (an undrawn one is in pasm's buffers with its normals, UVs and colours like any other, and the decompile makes it up from the collision's places:
			// the art's own corners, Droid's terrain skirts)
			foreach( ApeMaterial m in Made ) if( (_Flags( m ) & 1) != 0 ) foreach( Tri d in In[m] ) {
				Tri h; if( !Item.ContainsKey( d ) || !From.TryGetValue( d, out h ) || h == d ) continue;
				if( Item[d][0] == 'N' ) Bare.Add( d );
				// (its normals as the master has them where those are the art's turned about, City 3's clip_docks)
				int nWas = nFlip;
				foreach( ApeVert o in d.V ) {
					List<Vec3> L; if( !AtPos.TryGetValue( _Bits( "", new[] { o.Pos } ), out L ) ) continue; Func<float, bool> Has = s => L.Any( n => Math.Abs( n.X - s * o.Norm.X ) + Math.Abs( n.Y - s * o.Norm.Y ) + Math.Abs( n.Z - s * o.Norm.Z ) < 1e-5 );
					if( !Has( 1 ) && Has( -1 ) ) { o.Norm = L.First( n => Math.Abs( n.X + o.Norm.X ) + Math.Abs( n.Y + o.Norm.Y ) + Math.Abs( n.Z + o.Norm.Z ) < 1e-5 ); nFlip++; }
				}
				// (retail then has the other side of it: the way round goes with the normals, or pasm throws the face away; from the corner that gives the collision's order)
				if( nFlip > nWas || Turned.Contains( d.V[0] ) ) {
					foreach( ApeVert o in d.V ) Turned.Add( o ); ApeVert[] Best = null; int nBest = -1;
					foreach( int[] q in new[] { new[] { 1, 0, 2 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 } } ) {
						var V = q.Select( z => d.V[z] ).ToArray(); var t = V.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray();
						int n = Clip == null ? 0 : Clip.Clip( t, PasmClip.FaceNormal( t ) ).Count( p => CollOrd.Contains( p.Vol + "|" + string.Join( "|", p.V.Select( x => _Bits( "", new[] { x.P } ) ) ) ) ); if( n > nBest ) { nBest = n; Best = V; }
					}
					d.V = Best;
				}
				Item[d] = "P" + string.Join( ",", Enumerable.Range( 0, 3 ).Select( k => h.Seg + ":" + h.I[k] + "@" + _Lit( d.V[k], (int)m.LayersUsed ) ) ); nSkirt++;
			}
			// (the vertex of the master's a triangle's corner is now, and the triangle with its corners written out: the art's, but a colour or alpha that is another
			// 255th than the master's is the master's, a radiosity colour apart, which there is with the light)
			Func<Tri, Tri, int, ApeVert> Now = ( d, h, k ) => {
				string sI = Item[d]; if( sI[0] != 'P' ) return h.V.OrderBy( v => _Far( v.Pos, d.V[k].Pos ) ).First();
				string c = sI.Substring( 1 ).Split( ',' )[k]; if( c.IndexOf( '@' ) >= 0 ) return null;
				string[] r = c.TrimStart( '-' ).Split( ':' ); return f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )];
			};
			// (one of an object retail moved by a hair stands by the master's triangle and must not get the art's places back: Sneak 2's statue base)
			Func<Tri, Tri, bool> Moved = ( d, h ) => Enumerable.Range( 0, 3 ).Any( k => { ApeVert y = Now( d, h, k ); return y != null && _Far( y.Pos, d.V[k].Pos ) > 0.0002; } );
			// (has the compiled world the art's own colour at this corner?)
			var ColAt = new HashSet<string>(); if( w != null ) foreach( XbMesh X in w.Volumes.Where( v => v.WorldGeo >= 0 ).Select( v => w.Meshes[v.WorldGeo] ) ) for( int b = 0; b < X.VBs.Count; b++ ) for( int i = 0; i < X.VBs[b].VtxCount; i++ ) { XbMesh.Vertex y = X.GetVertex( b, i ); if( (y.ARGB & 0xffffff) != 0 ) ColAt.Add( _Bits( (y.ARGB & 0xffffff).ToString( "x6" ), new[] { y.Pos } ) ); }
			// (and its alpha, with its normal: two faces at one place, one paler, Station 2 volume 10)
			var AlpAt = new HashSet<string>(); if( w != null ) foreach( XbMesh X in w.Volumes.Where( v => v.WorldGeo >= 0 ).Select( v => w.Meshes[v.WorldGeo] ) ) for( int b = 0; b < X.VBs.Count; b++ ) for( int i = 0; i < X.VBs[b].VtxCount; i++ ) { XbMesh.Vertex y = X.GetVertex( b, i ); AlpAt.Add( _Bits( "" + (y.ARGB >> 24), new[] { y.Pos } ) + _Bits( "", new[] { y.Norm } ) ); }
			Func<ApeVert, bool> Greys = o => { uint c = ((uint)(int)((double)o.R * 255.0) << 16) | ((uint)(int)((double)o.G * 255.0) << 8) | (uint)(int)((double)o.B * 255.0); return ColAt.Contains( _Bits( c.ToString( "x6" ), new[] { o.Pos } ) ); };
			bool bArtAlpha = false; int nCutA = 0;
			Func<ApeMaterial, Tri, Tri, string> Whole = ( m, d, h ) => {
				var S = new string[3];
				for( int k = 0; k < 3; k++ ) {
					ApeVert o = Copy( d.V[k] ), y = Now( d, h, k );
					// (one that is only near is a corner pasm cut, with the cut's alpha and colour: Ruins 1 volume 25)
					if( y != null && _Far( y.Pos, o.Pos ) < 0.0002 ) {
						if( (_Flags( m ) & 0x80) == 0 && !(y.R == 0 && y.G == 0 && y.B == 0 && Greys( o )) && ((int)((double)o.R * 255.0) != LmWalk.Byte( y.R ) || (int)((double)o.G * 255.0) != LmWalk.Byte( y.G ) || (int)((double)o.B * 255.0) != LmWalk.Byte( y.B )) ) { o.R = y.R; o.G = y.G; o.B = y.B; }
						// (a UV of theirs a few last bits off retail's own: retail's, Sneak 2 volume 38)
						for( int z = 0; z < (int)m.LayersUsed; z++ ) if( (o.U[z] != y.U[z] || o.V[z] != y.V[z]) && Math.Abs( o.U[z] - y.U[z] ) < 1e-5 && Math.Abs( o.V[z] - y.V[z] ) < 1e-5 ) { if( s_bSay ) Say.AppendFormat( "  UV by retail's: {0} at {1}: {2:R} {3:R} for {4:R} {5:R}\n", d.Tex, o.Pos, y.U[z], y.V[z], o.U[z], o.V[z] ); o.U[z] = y.U[z]; o.V[z] = y.V[z]; }
						if( !bArtAlpha && ((int)((double)o.A * 255.0) & 255) != LmWalk.Byte( y.A ) && !AlpAt.Contains( _Bits( "" + ((int)((double)o.A * 255.0) & 255), new[] { o.Pos } ) + _Bits( "", new[] { o.Norm } ) ) ) o.A = y.A;
					}
					S[k] = h.Seg + ":" + h.I[k] + "@" + _Lit( o, (int)m.LayersUsed );
				}
				return "P" + string.Join( ",", S );
			};
			// (a compiled piece taken for a whole triangle of theirs that is a hair larger, the rest being too thin to keep: where theirs is cut into just retail's pieces and
			// the piece itself is not, theirs is written out)
			int nHair = 0;
			if( Clip != null ) {
				var Bits = new Dictionary<string, int>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbMaterial xm in X.Materials ) foreach( XbCluster c in xm.Clusters ) foreach( int[] t in X.Triangles( c ) ) { string k = _Bits( v.ID + "|" + (xm.Layers[0] == null ? "" : (xm.Layers[0].Name ?? "").ToLowerInvariant()), t.Select( i => X.GetVertex( c.VB, i ).Pos ).ToArray() ); int n; Bits.TryGetValue( k, out n ); Bits[k] = n + 1; } }
				Func<Tri, Vec3[], string[]> CutAt = ( d, P3 ) => { var t = P3.Select( ( x, k ) => new PasmClip.Vert { P = x, A = new[] { d.V[k].Norm.X, d.V[k].Norm.Y, d.V[k].Norm.Z } } ).ToArray(); return Clip.Clip( t, PasmClip.FaceNormal( t ) ).Select( p => _Bits( p.Vol + "|" + d.Tex, p.V.Select( x => x.P ).ToArray() ) ).OrderBy( z => z, StringComparer.Ordinal ).ToArray(); };
				foreach( ApeMaterial m in Made ) if( (_Flags( m ) & 1) == 0 ) foreach( Tri d in In[m] ) {
					Tri h; if( !Item.ContainsKey( d ) || !From.TryGetValue( d, out h ) || h == d ) continue;
					var N = Enumerable.Range( 0, 3 ).Select( k => { ApeVert y = Now( d, h, k ); return y == null ? d.V[k].Pos : y.Pos; } ).ToArray(); if( !Enumerable.Range( 0, 3 ).Any( k => _Far( N[k], d.V[k].Pos ) > 0.0002 ) ) continue;
					string[] a = CutAt( d, d.V.Select( v => v.Pos ).ToArray() ); if( a.Length == 0 || !a.All( z => Bits.ContainsKey( z ) ) || a.SequenceEqual( CutAt( d, N ) ) ) continue;
					Item[d] = Whole( m, d, h ); nHair++; if( s_bSay ) Say.AppendFormat( "  theirs is a hair larger: {0} at {1}\n", d.Tex, string.Join( " ", d.V.Select( v => v.Pos.ToString() ) ) );
				}
			}
			// (pasm adds the art's colour to the light it bakes on a vertex radiosity corner, so of two vertices at one place that differ in nothing else it has to be
			// the right one: Mines 3's white corners among black ones)
			foreach( ApeMaterial m in Made ) if( (_Flags( m ) & 1) == 0 ) foreach( Tri d in In[m] ) {
				bool bVr = (_Flags( m ) & 0x80) != 0; Tri h; if( !Item.ContainsKey( d ) || !From.TryGetValue( d, out h ) || h == d ) continue;
				if( Moved( d, h ) ) continue; string sI = Item[d]; bool bOff = false;
				for( int k = 0; k < 3 && !bOff; k++ ) {
					ApeVert o = d.V[k], y = null; bool bBack = sI[0] != 'P' && LmWalk.LETTERS.IndexOf( sI[sI.Length - 1] ) > 2;
					if( sI[0] == 'P' ) { string c = sI.Substring( 1 ).Split( ',' )[k]; if( c.IndexOf( '@' ) >= 0 ) continue; bBack = c[0] == '-'; string[] r = c.TrimStart( '-' ).Split( ':' ); y = f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )]; }
					else y = h.V.OrderBy( v => _Far( v.Pos, o.Pos ) ).First();
					// (a paint the decompile took for radiosity, and so wrote black: Sneak 1's sign in volume 7)
					if( !bVr && y.R == 0 && y.G == 0 && y.B == 0 && o.R + o.G + o.B > 0.02 && Greys( o ) ) bOff = true;
					if( bVr ) bOff = Math.Abs( y.R - o.R ) > 0.006 || Math.Abs( y.G - o.G ) > 0.006 || Math.Abs( y.B - o.B ) > 0.006;
					// (and the normal, of which a place and UV may have several: the art's, where the master has it there; found by W1 with clipattr)
					float s = bBack ? -1 : 1; List<Vec3> L; Func<Vec3, Vec3, float, float> Off3 = ( n, a, g ) => Math.Abs( n.X - g * a.X ) + Math.Abs( n.Y - g * a.Y ) + Math.Abs( n.Z - g * a.Z );
					if( !bOff && Off3( y.Norm, o.Norm, s ) > 1e-4 && AtPos.TryGetValue( _Bits( "", new[] { o.Pos } ), out L ) && L.Any( n => Off3( n, o.Norm, 1 ) < 1e-6 ) ) { bOff = true; nNorm++; }
				}
				if( !bOff ) continue;
				Item[d] = Whole( m, d, h ); nTint++;
			}
			// (a normal the artists changed after the file was kept shows at the cuts, Mines 2's flat faces: one the master has at that corner, or that of another corner,
			// is taken if every cut vertex is then in the master)
			// (to the last bit, as pasm compares: City 1 has one 4e-12 off)
			// (judged by the compiled triangle itself: a neighbour may have the art's normal at the same places)
			var Comp = new Dictionary<string, List<XbMesh.Vertex[]>>();
			if( w != null ) foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbMaterial xm in X.Materials ) foreach( XbCluster c in xm.Clusters ) foreach( int[] t in X.Triangles( c ) ) {
				var q = t.Select( i => X.GetVertex( c.VB, i ) ).ToArray(); string k = _Bits( v.ID + "|" + (xm.Layers[0] == null ? "" : (xm.Layers[0].Name ?? "").ToLowerInvariant()), q.Select( y => y.Pos ).ToArray() );
				List<XbMesh.Vertex[]> L; if( !Comp.TryGetValue( k, out L ) ) Comp[k] = L = new List<XbMesh.Vertex[]>(); L.Add( q ); } }
			if( Clip != null ) foreach( ApeMaterial m in Made ) foreach( Tri d in In[m] ) {
				bool bDrawn = (_Flags( m ) & 1) == 0; Tri h; if( !Item.ContainsKey( d ) || !From.TryGetValue( d, out h ) || h == d ) continue;
				if( Moved( d, h ) ) continue;
				Func<ApeVert[], int> Off = V => {
					var t = V.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray(); int n = 0;
					foreach( PasmClip.Piece p in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) if( p.Cut && bDrawn ) {
						List<XbMesh.Vertex[]> C; if( !Comp.TryGetValue( _Bits( p.Vol + "|" + d.Tex, p.V.Select( x => x.P ).ToArray() ), out C ) ) continue;
						n += C.Min( q => p.V.Count( x => !x.Orig && !q.Any( y => _Far( y.Pos, x.P ) < 1e-6 && y.Norm.X == x.A[0] && y.Norm.Y == x.A[1] && y.Norm.Z == x.A[2] ) ) );
					} else if( p.Cut ) foreach( PasmClip.Vert x in p.V ) {
						List<Vec3> L; if( x.Orig || !AtPos.TryGetValue( p.Vol + _Bits( "", new[] { x.P } ), out L ) ) continue;
						if( !L.Any( z => Math.Abs( z.X - x.A[0] ) + Math.Abs( z.Y - x.A[1] ) + Math.Abs( z.Z - x.A[2] ) < 3e-7 ) ) n++;
					}
					return n;
				};
				// (the corners that are in retail's pieces themselves: of the normals the cuts allow, the one that is there)
				Func<ApeVert[], int> OffC = V => {
					var t = V.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray(); int n = 0; if( !bDrawn ) return 0;
					foreach( PasmClip.Piece p in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) { List<XbMesh.Vertex[]> C; if( !Comp.TryGetValue( _Bits( p.Vol + "|" + d.Tex, p.V.Select( x => x.P ).ToArray() ), out C ) ) continue; n += C.Min( q => p.V.Count( x => !q.Any( y => _Far( y.Pos, x.P ) < 1e-6 && y.Norm.X == x.A[0] && y.Norm.Y == x.A[1] && y.Norm.Z == x.A[2] ) ) ); }
					return n;
				};
				// (at the other corners the master's own normal, where the cuts allow it: the smoothing was worked out again there, a last bit off, Comm 3)
				Func<ApeVert[], ApeVert[]> OursN = V => {
					string sI = Item[d]; V = V.ToArray();
					for( int k = 0; k < 3; k++ ) {
						ApeVert y = Now( d, h, k ); if( y == null || _Far( y.Pos, V[k].Pos ) > 1e-6 ) continue; float s = (sI[0] == 'P' ? sI.Substring( 1 ).Split( ',' )[k][0] == '-' : LmWalk.LETTERS.IndexOf( sI[sI.Length - 1] ) > 2) ? -1 : 1;
						Vec3 a = V[k].Norm, b = new Vec3( s * y.Norm.X, s * y.Norm.Y, s * y.Norm.Z ); if( a.X == b.X && a.Y == b.Y && a.Z == b.Z || Math.Abs( a.X - b.X ) + Math.Abs( a.Y - b.Y ) + Math.Abs( a.Z - b.Z ) > 1e-6 ) continue;
						var N = V.ToArray(); N[k] = Copy( V[k] ); N[k].Norm = b; if( Off( N ) == 0 && OffC( N ) <= OffC( V ) ) V = N;
					}
					return V;
				};
				if( Off( d.V ) == 0 ) {
					// (the art's are right: so must be those of the vertices taken for it, where the corner itself went with a piece too thin to keep)
					var N = d.V.ToArray(); bool bSame = true;
					for( int k = 0; k < 3; k++ ) {
						string sI = Item[d]; ApeVert y = Now( d, h, k ); if( y == null ) continue; float s = (sI[0] == 'P' ? sI.Substring( 1 ).Split( ',' )[k][0] == '-' : LmWalk.LETTERS.IndexOf( sI[sI.Length - 1] ) > 2) ? -1 : 1;
						Vec3 a = d.V[k].Norm; if( s * y.Norm.X == a.X && s * y.Norm.Y == a.Y && s * y.Norm.Z == a.Z ) continue;
						bSame = false; N[k] = Copy( N[k] ); N[k].Norm = new Vec3( s * y.Norm.X, s * y.Norm.Y, s * y.Norm.Z );
					}
					if( !bSame && Off( N ) > 0 ) { d.V = OursN( d.V ); Item[d] = Whole( m, d, h ); nNorm++; }
					continue;
				}
				for( int k = 0; k < 3; k++ ) {
					var Try = new List<Vec3> { d.V[(k + 1) % 3].Norm, d.V[(k + 2) % 3].Norm }; List<Vec3> L; if( AtPos.TryGetValue( _Bits( "", new[] { d.V[k].Pos } ), out L ) ) Try.AddRange( L );
					ApeVert[] Best = null; int nBest = 0; foreach( Vec3 z in Try ) { var V = d.V.ToArray(); V[k] = Copy( V[k] ); V[k].Norm = z; if( Off( V ) != 0 ) continue; int n = OffC( V ); if( Best == null || n < nBest ) { Best = V; nBest = n; } if( n == 0 ) break; }
					if( Best != null ) { d.V = OursN( Best ); Item[d] = Whole( m, d, h ); nCutN++; break; }
				}
				if( s_bSay && Off( d.V ) != 0 ) Say.AppendFormat( "  cut normals not retail's: {0} at {1}\n", d.Tex, string.Join( " ", d.V.Select( v => v.Pos.ToString() ) ) );
			}
			// (an undrawn one keeps its corners in the buffers of its volume, so where the master has one normal alone at a corner's place and UV, that is it: Trace's clip_vehicle32,
			// smoothed with a wall retail changed)
			int nBareN = 0; Dictionary<string, HashSet<string>> VolNorm = null; Dictionary<string, Vec3> VolVec = null;
			if( Clip != null ) foreach( ApeMaterial m in Made ) if( (_Flags( m ) & 1) != 0 ) {
				foreach( Tri d in In[m] ) {
					Tri h; if( !Item.ContainsKey( d ) || !From.TryGetValue( d, out h ) || h == d || Moved( d, h ) ) continue;
					var t = d.V.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray(); var Pc = Clip.Clip( t, PasmClip.FaceNormal( t ) ); if( Pc.Count == 0 || Pc.Any( p => p.Cut ) ) continue;
					if( VolNorm == null ) {
						VolNorm = new Dictionary<string, HashSet<string>>(); VolVec = new Dictionary<string, Vec3>();
						foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; for( int b = 0; b < X.VBs.Count; b++ ) for( int i = 0; i < X.VBs[b].VtxCount; i++ ) {
							XbMesh.Vertex y = X.GetVertex( b, i ); string k = v.ID + _Bits( "", new[] { y.Pos } ) + "|" + FBits.Of( y.U[0] + 0f ) + "|" + FBits.Of( y.V[0] + 0f ), q = _Bits( "", new[] { y.Norm } ); HashSet<string> L; if( !VolNorm.TryGetValue( k, out L ) ) VolNorm[k] = L = new HashSet<string>(); L.Add( q ); VolVec[q] = y.Norm; } }
					}
					bool bOff = false; var V = d.V.ToArray();
					for( int k = 0; k < 3; k++ ) {
						HashSet<string> L; if( !VolNorm.TryGetValue( Pc[0].Vol + _Bits( "", new[] { V[k].Pos } ) + "|" + FBits.Of( V[k].U[0] + 0f ) + "|" + FBits.Of( V[k].V[0] + 0f ), out L ) || L.Count != 1 || L.Contains( _Bits( "", new[] { V[k].Norm } ) ) ) continue;
						V[k] = Copy( V[k] ); V[k].Norm = VolVec[L.First()]; bOff = true;
					}
					if( bOff ) { d.V = V; Item[d] = Whole( m, d, h ); nBareN++; if( s_bSay ) Say.AppendFormat( "  undrawn, retail's normals: {0} at {1}\n", d.Tex, string.Join( " ", d.V.Select( v => v.Pos.ToString() ) ) ); }
				}
			}
			// (and an alpha: where the corner's own piece was too thin to keep, a neighbour's vertex stands for it, and only the cuts show the art's (Mines 3 volume 22:
			// 252.69 for 255); or of two faces at one place, one paler, the wrong one's vertex was taken (Station 2 volume 10))
			if( Clip != null ) foreach( ApeMaterial m in Made ) if( (_Flags( m ) & 1) == 0 ) foreach( Tri d in In[m] ) {
				Tri h; if( !Item.ContainsKey( d ) || !From.TryGetValue( d, out h ) || h == d || Moved( d, h ) ) continue;
				Func<float, int> Low = a => (int)((double)a * 255.0) & 255; var N = new float[3]; bool bSame = true;
				for( int k = 0; k < 3; k++ ) { ApeVert y = Now( d, h, k ); N[k] = d.V[k].A; if( y != null && Low( N[k] ) != LmWalk.Byte( y.A ) ) { N[k] = y.A; bSame = false; } }
				if( bSame ) continue;
				Func<float[], int> Off = A => {
					var t = d.V.Select( ( x, k ) => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z, A[k] } } ).ToArray(); int n = 0; PasmClip.AlphaAt = 3;
					foreach( PasmClip.Piece p in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) {
						List<XbMesh.Vertex[]> C; if( !Comp.TryGetValue( _Bits( p.Vol + "|" + d.Tex, p.V.Select( x => x.P ).ToArray() ), out C ) ) continue;
						n += C.Min( q => p.V.Count( x => !q.Any( y => _Far( y.Pos, x.P ) < 1e-6 && (int)(y.ARGB >> 24) == Low( x.A[3] ) && Math.Abs( y.Norm.X - x.A[0] ) + Math.Abs( y.Norm.Y - x.A[1] ) + Math.Abs( y.Norm.Z - x.A[2] ) < 1e-5 ) ) );
					}
					PasmClip.AlphaAt = -1; return n;
				};
				if( Off( d.V.Select( v => v.A ).ToArray() ) != 0 ) continue;
				bArtAlpha = true; Item[d] = Whole( m, d, h ); bArtAlpha = false; nCutA++;
			}
			// (the collision keeps a triangle's first corner first, and the port of the cut each piece's: where retail's begins elsewhere the artists' triangle was made again
			// after their file was kept, or a face is written out from the pieces, and it is turned to begin where retail's does: Comm 3's terrain (W3), Reactor 1 volume 33.
			// By whole triangles; by cut ones only where the triangle is joined from retail's pieces: the port begins a fan elsewhere at near ties, Mines 1)
			int nBegin = 0; var OwnItem = new Dictionary<Tri, string>();
			if( Clip != null && w != null ) {
				Func<Vec3, string> B1 = v => _Bits( "", new[] { v } ); var CFirst = new Dictionary<string, string>(); var CTwice = new HashSet<string>();
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbCollTri c in X.CollTris ) {
					Vec3[] q = c.Idx.Select( i => X.GetVertex( c.VB, i ).Pos ).ToArray(); string k = _Bits( v.ID + "", q ); if( CFirst.ContainsKey( k ) ) CTwice.Add( k ); else CFirst[k] = B1( q[0] ); } }
				// (front and back of a two-sided face are at the same places: there the compiled lists tell, by a piece alone in its volume, whose polygon of three corners
				// leaves no fan to choose: Sneak 2 volume 25)
				Func<int, string, Vec3[], string> Ring = ( nV, sTex, q ) => { string[] a = q.Select( x => B1( x ) ).ToArray(); int m = 0; for( int k = 1; k < 3; k++ ) if( string.CompareOrdinal( a[k], a[m] ) < 0 ) m = k; return nV + "|" + sTex + "|" + a[m] + a[(m + 1) % 3] + a[(m + 2) % 3]; };
				foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) { XbMesh X = w.Meshes[v.WorldGeo]; foreach( XbMaterial xm in X.Materials ) foreach( XbCluster c in xm.Clusters ) {
					List<int[]> T = X.Triangles( c ); for( int i = 0; i < c.ListTriCount; i++ ) { Vec3[] q = T[i].Select( j => X.GetVertex( c.VB, j ).Pos ).ToArray();
						string k = Ring( v.ID, xm.Layers[0] == null ? "" : (xm.Layers[0].Name ?? "").ToLowerInvariant(), q ); if( CFirst.ContainsKey( k ) ) CTwice.Add( k ); else CFirst[k] = B1( q[0] ); } } }
				Func<Tri, int, List<KeyValuePair<string, string>>> Pcs = ( d, z ) => {
					var t = Enumerable.Range( 0, 3 ).Select( k => d.V[(k + z) % 3] ).Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray();
					var Pc = Clip.Clip( t, PasmClip.FaceNormal( t ) ); var Out3 = new List<KeyValuePair<string, string>>();
					foreach( PasmClip.Piece p in Pc ) {
						Vec3[] q = p.V.Select( x => x.P ).ToArray(); if( !p.Cut || Parents.Contains( d ) ) { if( d.M.Commands.NoColl == 0 ) Out3.Add( new KeyValuePair<string, string>( _Bits( p.Vol + "", q ), B1( q[0] ) ) ); }
						if( p.Cut && (_Flags( d.M ) & 1) == 0 && Pc.Count( o => o.Vol == p.Vol ) == 1 ) Out3.Add( new KeyValuePair<string, string>( Ring( p.Vol, d.Tex, q ), B1( q[0] ) ) );
					}
					return Out3;
				};
				var Times = new Dictionary<string, int>(); var Mine = new List<Tri>();
				foreach( ApeMaterial m in Made ) foreach( Tri d in Own.ContainsKey( m ) ? In[m].Concat( Own[m] ) : In[m] ) if( Item.ContainsKey( d ) ) { Mine.Add( d ); foreach( var p in Pcs( d, 0 ) ) { int n; Times.TryGetValue( p.Key, out n ); Times[p.Key] = n + 1; } }
				foreach( var o in OwnKinds ) if( o.Value[0].M.Commands.NoColl == 0 ) foreach( Tri d in o.Value ) { OwnItem[d] = o.Key + "." + d.At + "a"; Mine.Add( d ); foreach( var p in Pcs( d, 0 ) ) { int n; Times.TryGetValue( p.Key, out n ); Times[p.Key] = n + 1; } }
				foreach( Tri d in Mine ) {
					Func<int, int[]> Off = z => { int nBad = 0, nGood = 0; foreach( var p in Pcs( d, z ) ) { string a; int n; if( CTwice.Contains( p.Key ) || !CFirst.TryGetValue( p.Key, out a ) || (Times.TryGetValue( p.Key, out n ) && n > 1) ) continue; if( a != p.Value ) nBad++; else nGood++; } return new[] { nBad, nGood }; };
					int[] a0 = Off( 0 ); if( a0[0] == 0 ) continue; int nBest = 0; int[] aB = a0;
					for( int z = 1; z < 3; z++ ) { int[] a = Off( z ); if( a[0] < aB[0] && a[1] > aB[1] ) { aB = a; nBest = z; } }
					if( nBest == 0 ) continue; string sI = OwnItem.ContainsKey( d ) ? OwnItem[d] : Item[d];
					if( sI[0] == 'P' ) { string[] c = sI.Substring( 1 ).Split( ',' ); sI = "P" + string.Join( ",", Enumerable.Range( 0, 3 ).Select( k => c[(k + nBest) % 3] ) ); }
					else if( sI[0] == 'N' ) continue;
					else { int[] q = LmWalk.Turns[LmWalk.LETTERS.IndexOf( sI[sI.Length - 1] )], q2 = Enumerable.Range( 0, 3 ).Select( k => q[(k + nBest) % 3] ).ToArray(); int j = Array.FindIndex( LmWalk.Turns, x => x.SequenceEqual( q2 ) ); sI = sI.Substring( 0, sI.Length - 1 ) + LmWalk.LETTERS[j]; }
					if( OwnItem.ContainsKey( d ) ) OwnItem[d] = sI; else Item[d] = sI; d.V = Enumerable.Range( 0, 3 ).Select( k => d.V[(k + nBest) % 3] ).ToArray(); nBegin++;
					if( s_bSay ) Say.AppendFormat( "  begins where retail's does: {0} by {1} corners; {2} pieces wrong, now {3}\n", d.Tex, nBest, a0[0], aB[0] );
				}
			}
			foreach( ApeMaterial m in Made ) {
				var L = In[m].Where( d => Item.ContainsKey( d ) ).ToList();
				if( Own.ContainsKey( m ) ) L = bFirst ? Own[m].Concat( L ).ToList() : L.Concat( Own[m] ).ToList();
				foreach( Tri d in In[m] ) if( !Item.ContainsKey( d ) ) { nMiss++; int n; string k = d.Tex + ((_Flags( m ) & 1) != 0 ? " (undrawn)" : ""); MissTex.TryGetValue( k, out n ); MissTex[k] = n + 1; if( s_bSay ) { var Nr = Near( d ).Where( x => x.V.Any( v => _Far( v.Pos, d.V[0].Pos ) < 0.05 || _Far( v.Pos, d.V[1].Pos ) < 0.05 || _Far( v.Pos, d.V[2].Pos ) < 0.05 ) ).ToList(); Say.AppendFormat( "  missing: {0} flags {1:x} two {2} area {3:F4} edges {4:F3} {5:F3} {6:F3} at {7:F2} {8:F2} {9:F2}, unused pieces at a corner {10}: {11}\n", d.Tex, _Flags( m ), _Two( m ), d.Area, _Far( d.V[0].Pos, d.V[1].Pos ), _Far( d.V[1].Pos, d.V[2].Pos ), _Far( d.V[2].Pos, d.V[0].Pos ), d.V[0].Pos.X, d.V[0].Pos.Y, d.V[0].Pos.Z, Nr.Count, string.Join( " ", Nr.Take( 4 ).Select( x => x.Seg + "." + x.Mtl + "." + x.At + "=" + x.Tex + ":" + x.Area.ToString( "F4" ) ) ) ); } }
				if( L.Count == 0 ) { nEmpty++; continue; }
				var Src = L.GroupBy( d => From[d].Seg + "." + From[d].Mtl ).OrderByDescending( g => g.Count() ).First().Key;
				if( L.All( d => Bare.Contains( d ) ) ) BareKinds.Add( Out.Count( z => z.StartsWith( "#! walk kind " ) ) );
				// (a UV set the shader has no use for is in some volumes' buffers and 0 in the others', and pasm compares it all the same as it merges corners: where the art
				// has the first set there again, as it nearly always has, the line says so)
				string sSet = ""; if( (_Flags( m ) & 1) == 0 && m.LayersUsed > 1 ) {
					int nSame = 0, nElse = 0;
					foreach( Tri d in L ) { Tri h = From[d]; if( h == d ) continue; for( int k = 0; k < 3; k++ ) { ApeVert y = Now( d, h, k ), o = d.V[k]; if( y == null ) continue; for( int z = 1; z < Math.Min( 4, (int)m.LayersUsed ); z++ ) if( y.U[z] == 0 && y.V[z] == 0 && (y.U[0] != 0 || y.V[0] != 0) ) { if( o.U[z] == o.U[0] && o.V[z] == o.V[0] ) nSame++; else nElse++; } } }
					if( nSame > nElse ) sSet = " u"; nFill += nSame > nElse ? nSame : 0; nNoFill += nSame > nElse ? nElse : nSame;
				}
				// (what it collides with is read from the master, but of a kind that left no trace there only the art tells; so of one the art lets collide with nothing)
				ApeCommands cA = m.Commands, cM = f.Segments[int.Parse( Src.Split( '.' )[0] )].Materials[int.Parse( Src.Split( '.' )[1] )].Commands; string sColl = "";
				if( cA.NoColl != cM.NoColl || cA.CollID != cM.CollID || cA.CollMask != cM.CollMask || cA.ReactType != cM.ReactType || cA.SurfaceType != cM.SurfaceType ) {
					bool bBare = (_Flags( m ) & 1) != 0 && L.Where( d => Bare.Contains( d ) ).Sum( d => d.Area ) > 0.5 * L.Sum( d => d.Area );
					string sC = string.Format( "c{0}/{1}/{2}/{3}/{4}", cA.NoColl, cA.CollID, cA.CollMask, cA.ReactType, cA.SurfaceType );
					if( bBare ) sColl = " " + sC; if( s_bSay ) Say.AppendFormat( "  collision: {0} {1} flags {2:x}, {3} triangles: the art {4}, the master c{5}/{6}/{7}/{8}/{9}{10}\n", Src, L[0].Tex, _Flags( m ), L.Count, sC, cM.NoColl, cM.CollID, cM.CollMask, cM.ReactType, cM.SurfaceType, bBare ? ", the art's taken" : "" );
				}
				Out.Add( string.Format( "#! walk kind {0} {1:x} {2} {3}", Src, _Flags( m ), _Two( m ) ? 1 : 0, m.Commands.OrderNum ) + sColl + sSet ); Head[m] = Out[Out.Count - 1];
				var S = new StringBuilder( "#! walk tris" );
				for( int i = 0; i < L.Count; ) {
					string s = Item[L[i]]; int n = 1;
					if( s[0] != 'P' && s[0] != 'N' ) while( i + n < L.Count && Item[L[i + n]] == From[L[i]].Seg + "." + From[L[i]].Mtl + "." + (From[L[i]].At + n) + s[s.Length - 1] ) n++;
					S.Append( ' ' ).Append( s ); if( n > 1 ) S.Append( '+' ).Append( n );
					i += n;
				}
				Out.Add( S.ToString() );
				// (which object of theirs each triangle is of, in runs; one of retail's own goes with the one before it: Walk.Apply shares vertices as their file does)
				if( Environment.GetEnvironmentVariable( "WALKSHARE" ) != null ) {		// (off: pasm compiles the same without it, bake p01)
					var R = new List<int[]>(); int nObj = L.Where( d => d.Obj >= 0 ).Select( d => d.Obj ).FirstOrDefault();
					foreach( Tri d in L ) { if( d.Obj >= 0 ) nObj = d.Obj; if( R.Count > 0 && R[R.Count - 1][0] == nObj ) R[R.Count - 1][1]++; else R.Add( new[] { nObj, 1 } ); }
					Out[Out.Count - 2] += " o" + string.Join( ",", R.Select( z => z[0] + "*" + z[1] ) ); Head[m] = Out[Out.Count - 2];
				}
			}
			// (the alphas: the commonest of the art's for each 255th the master holds, the vertices that had another on their own)
			var ByByte = new Dictionary<int, Dictionary<float, int>>(); var ByVert = new Dictionary<string, Tuple<int, float>>(); var NoArt = new HashSet<string>();
			foreach( var p in Item ) {
				if( p.Key == From[p.Key] || (_Flags( p.Key.M ) & 1) != 0 ) continue;
				Tri d = p.Key, x = From[d]; string[] c = null;
				if( p.Value[0] == 'P' ) c = p.Value.Substring( 1 ).Split( ',' ).Select( z => z.IndexOf( '@' ) >= 0 ? null : z.TrimStart( '-' ) ).ToArray();
				else if( p.Value[0] != 'N' ) { int[] q = LmWalk.Turns[LmWalk.LETTERS.IndexOf( p.Value[p.Value.Length - 1] )]; c = q.Select( k => x.Seg + ":" + x.I[k] ).ToArray(); }
				if( c == null ) continue;
				if( d.V.All( v => x.V.Any( y => ReferenceEquals( v, y ) ) ) || Parents.Contains( d ) ) { foreach( string z in c ) if( z != null ) NoArt.Add( z ); continue; }		// (no triangle of theirs: whole again from retail's own pieces)
				for( int k = 0; k < 3; k++ ) {
					if( c[k] == null || ByVert.ContainsKey( c[k] ) ) continue;
					string[] r = c[k].Split( ':' ); float fOur = f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )].A, fArt = d.V[k].A; int n = LmWalk.Byte( fOur );
					if( ((int)((double)fArt * 255.0) & 255) != n ) continue;			// (pasm keeps the low byte: an alpha under 0 is retail's 248 in Dry Town, and its cuts add up from there)
					ByVert[c[k]] = Tuple.Create( n, fArt ); Dictionary<float, int> H; if( !ByByte.TryGetValue( n, out H ) ) ByByte[n] = H = new Dictionary<float, int>(); int h; H.TryGetValue( fArt, out h ); H[fArt] = h + 1;
				}
			}
			var Common = ByByte.ToDictionary( p => p.Key, p => p.Value.OrderBy( z => z.Key < 0 || (int)((double)z.Key * 255.0) > 255 ? 1 : 0 ).ThenByDescending( z => z.Value ).ThenBy( z => z.Key ).First().Key );
			Func<float, string> R9 = z => z.ToString( "R", System.Globalization.CultureInfo.InvariantCulture );
			// (what no triangle of theirs tells the cuts must: at such a corner one of the art's alphas of that 255th, or else a fraction of it, that gives retail's bytes at every
			// cut round it: Comm 3's terrain)
			int nSolved = 0;
			if( Clip != null && NoArt.Count > 0 ) {
				NoArt.ExceptWith( ByVert.Keys ); var AllA = new Dictionary<int, List<float>>(); foreach( var g in Des.Segments.SelectMany( z => z.Verts ).GroupBy( v => v.A ).OrderByDescending( g => g.Count() ) ) { int n = (int)((double)g.Key * 255.0) & 255; List<float> L; if( !AllA.TryGetValue( n, out L ) ) AllA[n] = L = new List<float>(); L.Add( g.Key ); }
				Func<string, ApeVert> At = z => { string[] r = z.Split( ':' ); return f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )]; };
				var Group = new Dictionary<string, List<string>>(); var GroupOf = new Dictionary<string, string>();
				foreach( string z in NoArt ) { ApeVert v = At( z ); string g = LmWalk.Byte( v.A ) + _Bits( "", new[] { v.Pos } ); GroupOf[z] = g; List<string> L; if( !Group.TryGetValue( g, out L ) ) Group[g] = L = new List<string>(); L.Add( z ); }
				Func<string, float> Now2 = z => { Tuple<int, float> q; if( ByVert.TryGetValue( z, out q ) ) return q.Item2; ApeVert v = At( z ); float a; return Common.TryGetValue( LmWalk.Byte( v.A ), out a ) ? a : v.A; };
				var Try = new List<Tuple<Tri, string[], float[]>>(); var Touch = new Dictionary<string, List<int>>();
				foreach( var p in Item ) {
					Tri d = p.Key; if( (_Flags( d.M ?? From[d].M ) & 1) != 0 || p.Value[0] != 'P' ) continue; var cc = p.Value.Substring( 1 ).Split( ',' ); var c = cc.Select( z => z.IndexOf( '@' ) >= 0 ? null : z.TrimStart( '-' ) ).ToArray(); if( !c.Any( z => z != null && GroupOf.ContainsKey( z ) ) ) continue;
					foreach( string z in c ) if( z != null && GroupOf.ContainsKey( z ) ) { List<int> L; if( !Touch.TryGetValue( GroupOf[z], out L ) ) Touch[GroupOf[z]] = L = new List<int>(); if( !L.Contains( Try.Count ) ) L.Add( Try.Count ); }
					Try.Add( Tuple.Create( d, c, cc.Select( z => z.IndexOf( '@' ) >= 0 ? float.Parse( z.Substring( z.LastIndexOf( '/' ) + 1 ), System.Globalization.CultureInfo.InvariantCulture ) : 0f ).ToArray() ) );
				}
				Func<int, int> Wrong = i => {
					Tri d = Try[i].Item1; var t = d.V.Select( ( x, k ) => { ApeVert y = Try[i].Item2[k] == null ? x : At( Try[i].Item2[k] ); return new PasmClip.Vert { P = y.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z, Try[i].Item2[k] == null ? Try[i].Item3[k] : Now2( Try[i].Item2[k] ) } }; } ).ToArray(); int n = 0; PasmClip.AlphaAt = 3;
					foreach( PasmClip.Piece p in Clip.Clip( t, PasmClip.FaceNormal( t ) ) ) if( p.Cut ) {
						List<XbMesh.Vertex[]> C; if( !Comp.TryGetValue( _Bits( p.Vol + "|" + d.Tex, p.V.Select( x => x.P ).ToArray() ), out C ) ) continue;
						n += C.Min( q => p.V.Count( x => !q.Any( y => _Far( y.Pos, x.P ) < 1e-6 && (int)(y.ARGB >> 24) == ((int)((double)x.A[3] * 255.0) & 255) ) ) );
					}
					PasmClip.AlphaAt = -1; return n;
				};
				for( int nPass = 0; nPass < 3; nPass++ ) {
					bool bMore = false;
					foreach( var g in Touch ) {
						int nOld = g.Value.Sum( Wrong ); if( nOld == 0 ) continue; string z0 = Group[g.Key][0]; int b = LmWalk.Byte( At( z0 ).A ); float fOld = Now2( z0 ), fBest = fOld; int nBest = nOld; List<float> L;
						var Cand = (AllA.TryGetValue( b, out L ) ? L : new List<float>()).Concat( Enumerable.Range( 1, 19 ).OrderBy( i => Math.Abs( i - 10 ) ).Select( i => (float)((b + i * 0.05) / 255.0) ) ).ToList();
						foreach( float a in Cand ) { foreach( string z in Group[g.Key] ) ByVert[z] = Tuple.Create( b, a ); int n = g.Value.Sum( Wrong ); if( n < nBest ) { nBest = n; fBest = a; } if( n == 0 ) break; }
						foreach( string z in Group[g.Key] ) ByVert[z] = Tuple.Create( b, fBest ); if( fBest != fOld ) { bMore = true; nSolved++; }
						if( s_bSay ) Say.AppendFormat( "  alpha by the cuts round it: {0} was {1:R}, now {2:R}; {3} wrong, now {4}\n", At( z0 ).Pos, fOld * 255, fBest * 255, nOld, nBest );
					}
					if( !bMore ) break;
				}
			}
			var A1 = Common.Where( p => p.Value != p.Key / 255f ).OrderBy( p => p.Key ).Select( p => p.Key + "=" + R9( p.Value ) ).ToList();
			var A2 = ByVert.Where( p => { float a; return !Common.TryGetValue( p.Value.Item1, out a ) || p.Value.Item2 != a; } ).Select( p => p.Key + "=" + R9( p.Value.Item2 ) ).ToList();
			// (red, green and blue, by one table; a vertex on its own where it takes another)
			var ByRgb = new Dictionary<int, Dictionary<float, int>>(); var VertRgb = new Dictionary<string, float[]>(); var Ours = new Dictionary<string, float[]>();
			foreach( var p in Item ) {
				if( p.Key == From[p.Key] || (_Flags( p.Key.M ) & 1) != 0 ) continue;
				Tri d = p.Key, x = From[d]; string[] c = null;
				if( p.Value[0] == 'P' ) c = p.Value.Substring( 1 ).Split( ',' ).Select( z => z.IndexOf( '@' ) >= 0 ? null : z.TrimStart( '-' ) ).ToArray();
				else if( p.Value[0] != 'N' ) { int[] q = LmWalk.Turns[LmWalk.LETTERS.IndexOf( p.Value[p.Value.Length - 1] )]; c = q.Select( k => x.Seg + ":" + x.I[k] ).ToArray(); }
				if( c == null ) continue;
				for( int k = 0; k < 3; k++ ) {
					if( c[k] == null || VertRgb.ContainsKey( c[k] ) ) continue;
					string[] r = c[k].Split( ':' ); ApeVert y = f.Segments[int.Parse( r[0] )].Verts[int.Parse( r[1] )], o = d.V[k]; float[] a = { y.R, y.G, y.B }, b = { o.R, o.G, o.B };
					// (another 255th than the master's is another colour, not the same one cut short: the master's stays)
					// (of a radiosity corner the master has the light with it, and the stored colours are only near the art's)
					if( Enumerable.Range( 0, 3 ).Any( j => (int)((double)b[j] * 255.0) != LmWalk.Byte( a[j] ) ) && !((_Flags( p.Key.M ) & 0x80) != 0 && Enumerable.Range( 0, 3 ).All( j => Math.Abs( b[j] - a[j] ) < 0.0061 )) ) continue;
					VertRgb[c[k]] = b; Ours[c[k]] = a;
					for( int j = 0; j < 3; j++ ) { Dictionary<float, int> H; int n = LmWalk.Byte( a[j] ), h; if( !ByRgb.TryGetValue( n, out H ) ) ByRgb[n] = H = new Dictionary<float, int>(); H.TryGetValue( b[j], out h ); H[b[j]] = h + 1; }
				}
			}
			var ComRgb = ByRgb.ToDictionary( p => p.Key, p => p.Value.OrderByDescending( z => z.Value ).ThenBy( z => z.Key ).First().Key );
			var C1 = ComRgb.Where( p => p.Value != p.Key / 255f ).OrderBy( p => p.Key ).Select( p => p.Key + "=" + R9( p.Value ) ).ToList();
			var C2 = VertRgb.Where( p => Enumerable.Range( 0, 3 ).Any( j => p.Value[j] != ComRgb[LmWalk.Byte( Ours[p.Key][j] )] ) ).Select( p => p.Key + "=" + string.Join( "/", p.Value.Select( R9 ) ) ).ToList();
			var Theirs = new List<string>();
			foreach( var p in OwnKinds ) {
				Tri x0 = p.Value[0]; Theirs.Add( string.Format( "#! walk kind {0} {1:x} {2} {3}", p.Key, _Flags( x0.M ), _Two( x0.M ) ? 1 : 0, x0.M.Commands.OrderNum ) );
				Theirs.Add( "#! walk tris " + string.Join( " ", p.Value.Select( x => OwnItem.ContainsKey( x ) ? OwnItem[x] : p.Key + "." + x.At + "a" ) ) );
				if( s_bSay ) Say.AppendFormat( "  retail's own kind: {0} {1} flags {2:x}, {3} triangles, area {4:F2}\n", p.Key, x0.Tex, _Flags( x0.M ), p.Value.Count, p.Value.Sum( x => x.Area ) );
			}
			// (pasm has a volume's materials in the order of the kinds, so each stands after the kind that the one before it in its volume is compiled from: Research 4's
			// door frame, by W3; with none before it, before the one after)
			var BareHeads = BareKinds.Select( n => Out.Where( z => z.StartsWith( "#! walk kind " ) ).ElementAt( n ) ).ToList(); int nPlaced = 0;
			for( int i = 0; i < Theirs.Count; i += 2 ) {
				string[] a = Theirs[i].Split( ' ' )[3].Split( '.' ); int nMtl = int.Parse( a[1] ), nAt = -1; string sHead; ApeMaterial k;
				Func<int, string> HeadOf = j => { string sO; if( OwnHead.TryGetValue( a[0] + "." + j, out sO ) ) return sO; return KindFrom.TryGetValue( a[0] + "." + j, out k ) && Head.TryGetValue( k, out sHead ) ? sHead : null; };
				for( int j = nMtl - 1; j >= 0 && nAt < 0; j-- ) { string h = HeadOf( j ); if( h != null ) nAt = Out.FindIndex( z => ReferenceEquals( z, h ) ) + 2; }
				for( int j = nMtl + 1; j < nMtl + 200 && nAt < 0; j++ ) { string h = HeadOf( j ); if( h != null ) nAt = Out.FindIndex( z => ReferenceEquals( z, h ) ); }
				if( nAt < 0 ) nAt = bFirst ? 0 : Out.Count; else nPlaced++;
				Out.Insert( nAt, Theirs[i + 1] ); Out.Insert( nAt, Theirs[i] ); OwnHead[a[0] + "." + nMtl] = Theirs[i];
			}
			BareKinds.Clear(); { int n = 0; foreach( string z in Out ) if( z.StartsWith( "#! walk kind " ) ) { if( BareHeads.Any( h => ReferenceEquals( h, z ) ) ) BareKinds.Add( n ); n++; } }
			// (the corners written out, once each)
			var Table = new List<string>(); var AtT = new Dictionary<string, int>();
			for( int i = 0; i < Out.Count; i++ ) if( Out[i].IndexOf( '@' ) >= 0 ) Out[i] = string.Join( " ", Out[i].Split( ' ' ).Select( z => z.Length == 0 || z[0] != 'P' || z.IndexOf( '@' ) < 0 ? z : "P" + string.Join( ",", z.Substring( 1 ).Split( ',' ).Select( c => {
				int p = c.IndexOf( '@' ), n; if( p < 0 ) return c;
				string sK = c.Substring( p ); if( !AtT.TryGetValue( sK, out n ) ) { AtT[sK] = n = Table.Count; Table.Add( c ); } return "=" + n; } ) ) ) );
			if( Table.Count > 0 ) Out.Insert( 0, "#! walk corners " + string.Join( " ", Table ) );
			if( C1.Count + C2.Count > 0 ) Out.Insert( 0, "#! walk rgb " + string.Join( " ", C1.Concat( C2 ) ) );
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
			Say.AppendFormat( "walk made: {0} kinds; {1} triangles whole ({2} by the back), {3} cut, {4} whole by place alone; {5} of the designers' not found{6}, {7} kinds empty; {8} pieces left ({9} drawn), {10} slivers of cut ones, {11} undrawn ones by place, {12} by their corners alone ({13} corners not in the master); {14} pieces left out, area {15:F1}; {16} retail's own, {17} the other way round; alphas {18} values, {19} vertices on their own; {20} of theirs not retail's, {21} whole ones and {22} pieces of its own there; {23} undrawn ones by the art's corners, {24} for their colours; colours {25} values, {26} vertices on their own; {27} undrawn ones not retail's, {28} of its own there, {29} normals turned; {30} by the art's normals, {31} by the cuts'; UV sets filled at {32} corners, wrong at {33}; {34} alphas by the cuts; {35} theirs a hair larger; {36} undrawn with retail's normals; {37} alphas worked out from the cuts; {38} turned to begin where retail's do", Made.Count, anPass[0] + anPass[6], nTurned, anPass[1] + anPass[3] + anPass[4] + anPass[5], anPass[2], nMiss,
				nMiss > 0 ? " (" + string.Join( ", ", MissTex.OrderByDescending( x => x.Value ).Take( 6 ).Select( x => x.Key + " " + x.Value ) ) + ")" : "", nEmpty, nLeft, nLeftDrawn, nSliver, nBare, anPass[5], nLiteral, nOut, fOut, nOwn, nInside, A1.Count, A2.Count, nReject, nParent, nPiece, nSkirt, nTint, C1.Count, C2.Count, nTheirs, nSwap, nFlip, nNorm, nCutN, nFill, nNoFill, nCutA, nHair, nBareN, nSolved, nBegin );
			nOwnTris = nOwn;
			return Out;
		}
	}
}
