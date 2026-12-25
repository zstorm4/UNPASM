//////////////////////////////////////////////////////////////////////////////////////
// ParentFinder.cs - which pieces of a compiled world were one triangle before pasm cut it at the vis cells, told from the pieces alone
//////////////////////////////////////////////////////////////////////////////////////
// lmtools parents <mst> <out folder> [<world>...] [-truth <folder of whole-triangle .wld>] [-v]
// Writes <world>.tsv: a line a parent: its three corners, then its pieces as <volume>.<material>.<triangle> (the triangles as XbMesh.Triangles gives them over the
// material's clusters).  With -truth (the "#! walk" worlds): how many are triangles of that source, how many of its cut ones were found...
//
// What a cut leaves (KongTriClipper.cpp ClipAgainstClipVolumes): every vertex of a piece that is not a corner of the triangle lies on a cell's plane; the
// piece in one cell is a convex polygon written as a fan; a side of the triangle runs straight on through a cut point; position, UVs, normal and
// colour of a cut vertex lie between the corners'.  So: from an edge two pieces share on a plane, the sides through its two ends (or an end that is a
// corner) give the triangle's lines, the vertices along them its corners, and the pieces inside must cover it and hold to all of that...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class ParentFinder {
		class Tri { public int Vol, Mtl, At, Kind; public int[] V = new int[3]; public XbMesh.Vertex[] X = new XbMesh.Vertex[3]; public double[] N; public double Area; public int Par = -1; }
		class Parent { public int[] C; public XbMesh.Vertex[] X; public List<Tri> T; public double Area; public int Weak; }

		static double[] _D( Vec3 a, Vec3 b ) { return new[] { (double)a.X - b.X, (double)a.Y - b.Y, (double)a.Z - b.Z }; }
		static double _Dot( double[] a, double[] b ) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
		static double[] _X( double[] u, double[] v ) { return new[] { u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0] }; }
		static double _Len( double[] v ) { return Math.Sqrt( _Dot( v, v ) ); }
		static double[] _Unit( double[] v ) { double l = _Len( v ); return l > 0 ? new[] { v[0] / l, v[1] / l, v[2] / l } : v; }

		// Points given numbers, two within 0.004 the same...
		class Points {
			public List<Vec3> P = new List<Vec3>();
			Dictionary<long, List<int>> G = new Dictionary<long, List<int>>();
			static long _K( long x, long y, long z ) { return ((x & 0x1fffff) << 42) | ((y & 0x1fffff) << 21) | (z & 0x1fffff); }
			public int Find( Vec3 p, double fTol, bool bAdd ) {
				long x = (long)Math.Floor( p.X * 20.0 ), y = (long)Math.Floor( p.Y * 20.0 ), z = (long)Math.Floor( p.Z * 20.0 ); int nBest = -1; double fBest = fTol; List<int> L;
				for( int i = -1; i < 2; i++ ) for( int j = -1; j < 2; j++ ) for( int k = -1; k < 2; k++ ) if( G.TryGetValue( _K( x + i, y + j, z + k ), out L ) ) foreach( int n in L ) { double d = _Len( _D( P[n], p ) ); if( d < fBest ) { fBest = d; nBest = n; } }
				if( nBest >= 0 || !bAdd ) return nBest;
				P.Add( p ); if( !G.TryGetValue( _K( x, y, z ), out L ) ) G[_K( x, y, z )] = L = new List<int>(); L.Add( P.Count - 1 );
				return P.Count - 1;
			}
		}

		static string _Kind( XbMaterial m ) {
			return m.SurfaceShader + "|" + m.MtlFlags + "|" + m.DepthBias + "|" + m.BaseSTSets + "|" + string.Join( ",", m.Layers.Select( l => l == null ? "" : (l.Name ?? "").ToLowerInvariant() ) ) + "|" + m.Tint.X + "," + m.Tint.Y + "," + m.Tint.Z;
		}

		class Finder {
			public List<Tri> T = new List<Tri>(); public Points P = new Points(); public List<XbPlane> Planes = new List<XbPlane>();
			public List<HashSet<int>> On = new List<HashSet<int>>(); public Dictionary<int, List<Tri>> At = new Dictionary<int, List<Tri>>();
			public List<Parent> Found = new List<Parent>();

			// (the triangle C: do the pieces inside it cover it, each vertex but the corners on a cell plane, each value between the corners'?)
			public string s_sWhy = "";
			public Parent Test( int a, int b, int c, Tri t0 ) {
				if( a == b || b == c || a == c ) { s_sWhy = "same corner"; return null; }
				Vec3 A = P.P[a], B = P.P[b], C = P.P[c]; double[] n = _X( _D( B, A ), _D( C, A ) ); double l = _Len( n ), fArea = l / 2;
				if( fArea < 0.02 ) { s_sWhy = "area"; return null; }
				n = _Unit( n );
				if( _Dot( n, t0.N ) < 0 ) { int z = b; b = c; c = z; B = P.P[b]; C = P.P[c]; n = new[] { -n[0], -n[1], -n[2] }; }
				if( _Dot( n, t0.N ) < 0.99 && t0.Area > 0.05 ) { s_sWhy = "facing"; return null; }
				double[][] e = { _Unit( _D( B, A ) ), _Unit( _D( C, B ) ), _Unit( _D( A, C ) ) }; Vec3[] Q = { A, B, C };
				var In = new Dictionary<int, bool>();
				Func<int, bool> Inside = v => {
					bool r; if( In.TryGetValue( v, out r ) ) return r;
					double[] d = _D( P.P[v], A ); r = Math.Abs( _Dot( d, n ) ) < 0.03;
					for( int k = 0; k < 3 && r; k++ ) if( _Dot( _X( e[k], _D( P.P[v], Q[k] ) ), n ) < -0.02 ) r = false;
					// (a vertex that is no corner: on a cell's plane, or no cut made it)
					if( r && v != a && v != b && v != c && On[v].Count == 0 ) r = false;
					return In[v] = r;
				};
				var Got = new HashSet<Tri>(); var Todo = new Stack<Tri>(); Got.Add( t0 ); Todo.Push( t0 ); if( !t0.V.All( Inside ) ) { s_sWhy = "piece 0 outside"; return null; }
				double fSum = t0.Area;
				while( Todo.Count > 0 ) {
					Tri t = Todo.Pop();
					foreach( int v in t.V ) foreach( Tri u in At[v] ) {
						if( u.Kind != t0.Kind || Got.Contains( u ) || !u.V.All( Inside ) || (u.Area > 0.05 && _Dot( u.N, n ) < 0.9) ) continue;
						if( u.Area <= 0.05 && _Dot( u.N, n ) < -0.5 ) continue;
						Got.Add( u ); Todo.Push( u ); fSum += u.Area;
						if( fSum > fArea * 1.002 + 0.05 ) { s_sWhy = "too much area"; return null; }
					}
				}
				if( Got.Count < 2 || Math.Abs( fSum - fArea ) > fArea * 0.002 + 0.01 ) { s_sWhy = "area off"; return null; }
				// (the corners' values, from the pieces that hold them)...
				XbMesh.Vertex[] X = new XbMesh.Vertex[3]; int[] V = { a, b, c };
				foreach( Tri t in Got ) for( int k = 0; k < 3; k++ ) for( int j = 0; j < 3; j++ ) if( t.V[k] == V[j] ) {
					if( X[j] == null ) X[j] = t.X[k];
					else for( int s = 0; s < t.X[k].U.Length; s++ ) if( Math.Abs( X[j].U[s] - t.X[k].U[s] ) + Math.Abs( X[j].V[s] - t.X[k].V[s] ) > 0.004 ) { s_sWhy = "two charts"; return null; }		// (two charts meet there: two triangles)
				}
				if( X.Any( x => x == null ) ) { s_sWhy = "corner in no piece"; return null; }
				foreach( Tri t in Got ) for( int k = 0; k < 3; k++ ) {
					if( t.V[k] == a || t.V[k] == b || t.V[k] == c ) continue;
					Vec3 p = t.X[k].Pos; double wb = _Dot( _X( _D( p, A ), _D( C, A ) ), n ) / l, wc = _Dot( _X( _D( B, A ), _D( p, A ) ), n ) / l, wa = 1 - wb - wc;
					for( int s = 0; s < 4; s++ ) {
						double u = wa * X[0].U[s] + wb * X[1].U[s] + wc * X[2].U[s], v = wa * X[0].V[s] + wb * X[1].V[s] + wc * X[2].V[s], fT = 0.003 + 0.0005 * (Math.Abs( u ) + Math.Abs( v )) + 0.02 * _Span( X, s ) / Math.Max( 1, Math.Sqrt( fArea ) );
						if( Math.Abs( u - t.X[k].U[s] ) > fT || Math.Abs( v - t.X[k].V[s] ) > fT ) { s_sWhy = "uv"; return null; }
					}
					// (nothing is asked of the colours: pasm takes a cut vertex's from the wrong end of the edge half the time, 7e for fe a hundredth
					// along from ff to 7f, and leaves some under ff between corners that are all ff)
					double[] m = { wa * X[0].Norm.X + wb * X[1].Norm.X + wc * X[2].Norm.X, wa * X[0].Norm.Y + wb * X[1].Norm.Y + wc * X[2].Norm.Y, wa * X[0].Norm.Z + wb * X[1].Norm.Z + wc * X[2].Norm.Z };
					double lm = _Len( m ); Vec3 vn = t.X[k].Norm; double ln = Math.Sqrt( (double)vn.X * vn.X + (double)vn.Y * vn.Y + (double)vn.Z * vn.Z );
					if( lm > 0.1 && ln > 0.1 && (m[0] * vn.X + m[1] * vn.Y + m[2] * vn.Z) / lm / ln < 0.999 ) { s_sWhy = "normal"; return null; }
				}
				// (in one volume, triangles joined off the planes are one fan: a corner common to them all)
				var L = Got.ToList(); int[] g = Enumerable.Range( 0, L.Count ).ToArray(); Func<int, int> F = null; F = i => g[i] == i ? i : (g[i] = F( g[i] ));
				for( int i = 0; i < L.Count; i++ ) for( int j = i + 1; j < L.Count; j++ ) {
					var S = L[i].V.Where( v => L[j].V.Contains( v ) ).ToList(); if( S.Count != 2 ) continue;
					if( On[S[0]].Overlaps( On[S[1]] ) ) continue;
					if( L[i].Vol != L[j].Vol ) { s_sWhy = "two volumes off plane"; return null; }
					g[F( i )] = F( j );
				}
				foreach( var G in Enumerable.Range( 0, L.Count ).GroupBy( i => F( i ) ) ) if( G.Count() > 2 && !L[G.First()].V.Any( v => G.All( i => L[i].V.Contains( v ) ) ) ) { s_sWhy = "not a fan"; return null; }
				return new Parent { C = V, X = X, T = L, Area = fArea };
			}
			static double _Span( XbMesh.Vertex[] X, int s ) { return X.Max( x => x.U[s] ) - X.Min( x => x.U[s] ) + X.Max( x => x.V[s] ) - X.Min( x => x.V[s] ); }

			// the vertices along a line from v on, piece edge by piece edge...
			List<int> _Along( int v, double[] d, int nKind ) {
				var L = new List<int>(); int at = v;
				for( int i = 0; i < 40; i++ ) {
					int nNext = -1; double fNear = double.MaxValue, fHere = _Dot( _D( P.P[at], P.P[v] ), d );
					foreach( Tri t in At[at] ) if( t.Kind == nKind ) foreach( int u in t.V ) if( u != at ) {
						double[] e = _D( P.P[u], P.P[v] ); double f = _Dot( e, d ), fOff = _Len( _X( e, d ) );
						if( f <= fHere + 0.001 || fOff > 0.015 + 0.0002 * f || f >= fNear ) continue;
						fNear = f; nNext = u;
					}
					if( nNext < 0 ) break;
					L.Add( nNext ); at = nNext;
				}
				return L;
			}

			public void Run() {
				foreach( Tri t in T ) foreach( int v in t.V.Distinct() ) { List<Tri> L; if( !At.TryGetValue( v, out L ) ) At[v] = L = new List<Tri>(); L.Add( t ); }
				for( int i = 0; i < P.P.Count; i++ ) { var S = new HashSet<int>(); for( int k = 0; k < Planes.Count; k++ ) { XbPlane q = Planes[k]; if( Math.Abs( ((double)P.P[i].X - q.Point.X) * q.Normal.X + ((double)P.P[i].Y - q.Point.Y) * q.Normal.Y + ((double)P.P[i].Z - q.Point.Z) * q.Normal.Z ) < 0.006 ) S.Add( k ); } On.Add( S ); }
				var Seen = new HashSet<string>(); var All = new List<Parent>();
				foreach( Tri t in T ) for( int k = 0; k < 3; k++ ) {
					int p = t.V[k], r = t.V[(k + 1) % 3]; if( p == r || !On[p].Overlaps( On[r] ) ) continue;
					foreach( Tri u in At[p] ) {
						if( u == t || u.Kind != t.Kind || !u.V.Contains( r ) || (_Dot( u.N, t.N ) < 0.9 && u.Area > 0.05 && t.Area > 0.05) ) continue;
						int q = Array.IndexOf( u.V, r ); if( u.V[(q + 1) % 3] != p ) continue;		// (it runs the other way there)
						foreach( int[] c in _Candidates( p, r, t ) ) {
							string s = t.Kind + "|" + string.Join( ",", c.OrderBy( x => x ) ) + (_Dot( t.N, new double[] { 0.61, 0.53, 0.59 } ) > 0 ? "+" : "-");
							if( !Seen.Add( s ) ) continue;
							Parent z = Test( c[0], c[1], c[2], t ); if( z != null ) All.Add( z );
						}
					}
				}
				// (corners off every plane first, for no cut made those; then the largest first: a triangle of pieces inside one that is whole already is
				// only part of it.  A corner on a plane through which a side of other pieces runs straight on is a cut point, not a corner)
				foreach( Parent z in All ) z.Weak = z.C.Sum( c => On[c].Count == 0 ? 0 : _Through( c, z ) ? 100 : 1 );
				_Take( All );
				// (then what is left, patch by patch: any three corners off the planes; a triangle cut so that no cut has both its ends on sides)
				All.Clear(); var Done = new HashSet<Tri>();
				foreach( Tri t0 in T ) {
					if( t0.Par >= 0 || Done.Contains( t0 ) || t0.Area < 0.05 || t0.V.All( v => On[v].Count == 0 ) ) continue;
					var Patch = new HashSet<Tri>(); var Todo = new Stack<Tri>(); Patch.Add( t0 ); Todo.Push( t0 );
					while( Todo.Count > 0 && Patch.Count < 200 ) { Tri t = Todo.Pop(); foreach( int v in t.V ) foreach( Tri u in At[v] ) if( u.Par < 0 && u.Kind == t0.Kind && !Patch.Contains( u ) && (_Dot( u.N, t0.N ) > 0.99 || u.Area < 0.05) && u.V.All( z => Math.Abs( _Dot( _D( P.P[z], t0.X[0].Pos ), t0.N ) ) < 0.05 ) ) { Patch.Add( u ); Todo.Push( u ); } }
					foreach( Tri t in Patch ) Done.Add( t );
					var C = Patch.SelectMany( t => t.V ).Distinct().Where( v => On[v].Count == 0 ).ToList(); if( Patch.Count < 2 || C.Count < 3 || C.Count > 48 ) continue;
					for( int i = 0; i < C.Count; i++ ) for( int j = i + 1; j < C.Count; j++ ) for( int k = j + 1; k < C.Count; k++ ) {
						string s = t0.Kind + "|" + string.Join( ",", new[] { C[i], C[j], C[k] }.OrderBy( x => x ) ) + (_Dot( t0.N, new double[] { 0.61, 0.53, 0.59 } ) > 0 ? "+" : "-");
						if( !Seen.Add( s ) ) continue;
						foreach( Tri t in Patch.Where( x => x.V.Contains( C[i] ) ) ) { Parent z = Test( C[i], C[j], C[k], t ); if( z != null ) { All.Add( z ); break; } }
					}
				}
				foreach( Parent z in All ) z.Weak = 0;
				_Take( All );
				if( Clip != null ) _ByCut();
			}

			// Last, what pasm's own cut proves: a triangle between any three corners of the pieces left in a patch that it cuts into just such pieces, bit for bit
			// (one with a corner on a cell's plane, which the sides alone do not tell from a cut point)...
			public PasmClip Clip; public Dictionary<int, int> VolID = new Dictionary<int, int>(); public int nByCut;
			public static string _Key( int nVol, IEnumerable<Vec3> p ) { return nVol + "|" + string.Join( "", p.Select( v => FBits.Of( v.X + 0f ).ToString( "x8" ) + FBits.Of( v.Y + 0f ).ToString( "x8" ) + FBits.Of( v.Z + 0f ).ToString( "x8" ) ).OrderBy( z => z, StringComparer.Ordinal ) ); }
			void _ByCut() {
				var ByKey = new Dictionary<string, List<Tri>>();
				foreach( Tri t in T ) { string k = t.Kind + "|" + _Key( VolID[t.Vol], t.X.Select( x => x.Pos ) ); List<Tri> L; if( !ByKey.TryGetValue( k, out L ) ) ByKey[k] = L = new List<Tri>(); L.Add( t ); }
				var All = new List<Parent>(); var Seen = new HashSet<string>();
				foreach( Tri t0 in T ) {
					if( t0.Par >= 0 || t0.Area < 0.05 || t0.V.All( v => On[v].Count == 0 ) ) continue;
					// (pieces met across a cell's plane, a few steps round this one)
					var Patch = new HashSet<Tri> { t0 }; var Ring = new List<Tri> { t0 };
					for( int n = 0; n < 4 && Patch.Count < 40; n++ ) { var Next = new List<Tri>(); foreach( Tri t in Ring ) foreach( int v in t.V ) if( On[v].Count > 0 ) foreach( Tri u in At[v] ) if( u.Par < 0 && u.Kind == t0.Kind && (_Dot( u.N, t0.N ) > 0.999 || u.Area < 0.05) && Patch.Add( u ) ) Next.Add( u ); Ring = Next; }
					if( Patch.Count < 2 ) continue;
					var C = new Dictionary<int, XbMesh.Vertex>(); foreach( Tri t in Patch ) for( int k = 0; k < 3; k++ ) if( !C.ContainsKey( t.V[k] ) ) C[t.V[k]] = t.X[k];
					var K = C.Keys.ToList(); if( K.Count > 40 ) K = K.OrderBy( v => _Len( _D( P.P[v], t0.X[0].Pos ) ) ).Take( 40 ).ToList();
					Vec3 m = new Vec3( (t0.X[0].Pos.X + t0.X[1].Pos.X + t0.X[2].Pos.X) / 3, (t0.X[0].Pos.Y + t0.X[1].Pos.Y + t0.X[2].Pos.Y) / 3, (t0.X[0].Pos.Z + t0.X[1].Pos.Z + t0.X[2].Pos.Z) / 3 );
					for( int i = 0; i < K.Count; i++ ) for( int j = 0; j < K.Count; j++ ) for( int k = i + 1; k < K.Count; k++ ) {
						if( j <= i || j == k ) continue; int a = K[i], b = K[j], c = K[k];
						double[] nn = _X( _D( C[b].Pos, C[a].Pos ), _D( C[c].Pos, C[a].Pos ) ); double fA = _Len( nn ) / 2; if( fA < t0.Area * 1.001 ) continue;
						if( _Dot( nn, t0.N ) < 0 ) continue; nn = _Unit( nn ); if( _Dot( nn, t0.N ) < 0.999 ) continue;
						Vec3[] q = { C[a].Pos, C[b].Pos, C[c].Pos }; bool bIn = true; for( int s = 0; s < 3 && bIn; s++ ) if( _Dot( _X( _D( q[(s + 1) % 3], q[s] ), _D( m, q[s] ) ), nn ) < -1e-4 ) bIn = false; if( !bIn ) continue;
						if( !Seen.Add( t0.Kind + "|" + string.Join( ",", new[] { a, b, c }.OrderBy( x => x ) ) + (_Dot( t0.N, new double[] { 0.61, 0.53, 0.59 } ) > 0 ? "+" : "-") ) ) continue;
						var v3 = new[] { a, b, c }.Select( x => new PasmClip.Vert { P = C[x].Pos, A = new[] { C[x].Norm.X, C[x].Norm.Y, C[x].Norm.Z } } ).ToArray(); var Got = new List<Tri>(); bool bAll = true; int nCut = 0;
						foreach( PasmClip.Piece p in Clip.Clip( v3, PasmClip.FaceNormal( v3 ) ) ) {
							if( !p.Cut ) { bAll = false; break; }
							double[] np = _X( _D( p.V[1].P, p.V[0].P ), _D( p.V[2].P, p.V[0].P ) ); bool bThin = _Len( np ) < 0.02;
							List<Tri> L; if( !ByKey.TryGetValue( t0.Kind + "|" + _Key( p.Vol, p.V.Select( x => x.P ) ), out L ) ) { if( bThin ) continue; bAll = false; break; }
							nCut++; Tri t = L.FirstOrDefault( x => x.Par < 0 && !Got.Contains( x ) && (x.Area < 0.05 || _Dot( x.N, nn ) > 0.9) ); if( t == null ) { bAll = false; break; } Got.Add( t );
						}
						if( bAll && nCut > 1 ) All.Add( new Parent { C = new[] { a, b, c }, X = new[] { C[a], C[b], C[c] }, T = Got, Area = fA } );
					}
				}
				int nWas = Found.Count; _Take( All ); nByCut = Found.Count - nWas;
			}

			// (pasm's cut of it gives its pieces and no others; thin ones may be missing on either side)
			// (first those of which that holds; it is no condition, for a corner taken from another piece may be a last bit off)
			bool _Cuts( Parent z ) {
				if( Clip == null ) return true;
				var v3 = z.X.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray(); var S = new HashSet<string>( z.T.Select( t => _Key( VolID[t.Vol], t.X.Select( x => x.Pos ) ) ) ); int nOff = 0;
				double[] n = _X( _D( v3[1].P, v3[0].P ), _D( v3[2].P, v3[0].P ) ); if( _Dot( n, z.T[0].N ) < 0 && z.T[0].Area > 0.05 ) { var q = v3[1]; v3[1] = v3[2]; v3[2] = q; }
				foreach( PasmClip.Piece p in Clip.Clip( v3, PasmClip.FaceNormal( v3 ) ) ) { if( S.Remove( _Key( p.Vol, p.V.Select( x => x.P ) ) ) ) continue; double[] np = _X( _D( p.V[1].P, p.V[0].P ), _D( p.V[2].P, p.V[0].P ) ); if( _Len( np ) > 0.05 ) nOff++; }
				return nOff == 0;
			}
			void _Take( List<Parent> All ) {
				foreach( Parent z in All.Where( x => x.Weak < nMaxWeak ).OrderBy( x => _Cuts( x ) ? 0 : 1 ).ThenBy( x => x.Weak ).ThenByDescending( x => x.Area ) ) {
					if( z.T.Any( t => t.Par >= 0 ) ) continue;
					foreach( Tri t in z.T ) t.Par = Found.Count;
					Found.Add( z );
				}
			}
			public static int nMaxWeak = 100;
			// (an edge into v and one out of it in one line, from two volumes or two sides of a plane v lies on, both of pieces not all in z)
			public bool _Through( int v, Parent z ) {
				var L = new List<Tuple<double[], Tri>>(); int nKind = z.T[0].Kind;
				foreach( Tri t in At[v] ) if( t.Kind == nKind ) foreach( int u in t.V ) if( u != v ) L.Add( Tuple.Create( _Unit( _D( P.P[u], P.P[v] ) ), t ) );
				foreach( var a in L ) foreach( var b in L ) {
					if( a.Item2 == b.Item2 || _Dot( a.Item1, b.Item1 ) > -0.999998 ) continue;
					foreach( int k in On[v] ) { XbPlane q = Planes[k]; double[] n = { q.Normal.X, q.Normal.Y, q.Normal.Z }; if( _Dot( a.Item1, n ) * _Dot( b.Item1, n ) < -1e-6 ) return true; }
				}
				return false;
			}

			// (the sides straight on through v: an edge to one side of the cut, one to the other)
			List<double[]> _Lines( int v, int p, int r, Tri t ) {
				double[] ed = _Unit( _D( P.P[r], P.P[p] ) ), sd = _X( t.N, ed ); var R = new List<double[]>(); var Up = new List<double[]>(); var Dn = new List<double[]>();
				foreach( Tri x in At[v] ) if( x.Kind == t.Kind && (_Dot( x.N, t.N ) > 0.9 || x.Area < 0.05) ) foreach( int w in x.V ) if( w != v ) {
					double[] d = _D( P.P[w], P.P[v] ); if( Math.Abs( _Dot( d, t.N ) ) > 0.02 + 0.001 * _Len( d ) ) continue;
					double f = _Dot( d, sd ), len = _Len( d ); d = _Unit( d ); d = new[] { d[0], d[1], d[2], len }; if( f > 0.005 ) Up.Add( d ); else if( f < -0.005 ) Dn.Add( d );
				}
				foreach( double[] a in Up ) foreach( double[] b in Dn ) if( _Len( _X( a, b ) ) < Math.Max( 0.002, Math.Min( 0.03, 0.008 / Math.Min( a[3], b[3] ) ) ) && !R.Any( z => _Len( _X( z, a ) ) < 0.0005 ) ) R.Add( a[3] >= b[3] ? a : new[] { -b[0], -b[1], -b[2], b[3] } );
				return R;
			}
			IEnumerable<int[]> _Candidates( int p, int r, Tri t ) {
				var LP = _Lines( p, p, r, t ).Select( a => Tuple.Create( _Along( p, a, t.Kind ), _Along( p, new[] { -a[0], -a[1], -a[2] }, t.Kind ) ) ).ToList();
				var LR = _Lines( r, p, r, t ).Select( a => Tuple.Create( _Along( r, a, t.Kind ), _Along( r, new[] { -a[0], -a[1], -a[2] }, t.Kind ) ) ).ToList();
				foreach( var a in LP ) {
					// (r a corner of its own)
					foreach( int x in a.Item1 ) foreach( int y in a.Item2 ) yield return new[] { r, x, y };
					foreach( var b in LR ) {
						foreach( int x in a.Item1.Intersect( b.Item1 ) ) foreach( int y in a.Item2 ) foreach( int z in b.Item2 ) yield return new[] { x, y, z };
						foreach( int x in a.Item2.Intersect( b.Item2 ) ) foreach( int y in a.Item1 ) foreach( int z in b.Item1 ) yield return new[] { x, y, z };
					}
				}
				foreach( var b in LR ) foreach( int x in b.Item1 ) foreach( int y in b.Item2 ) yield return new[] { p, x, y };
			}
		}

		// The parents of a world, by texture and corners (as retail's pieces have them)...
		public static List<Tuple<string, Vec3[]>> Of( XbWorld w ) {
			List<string> Tex; Finder F = _Read( w, out Tex ); F.Run();
			return F.Found.Select( z => Tuple.Create( Tex[z.T[0].Kind], z.X.Select( x => x.Pos ).ToArray() ) ).ToList();
		}
		static Finder _Read( XbWorld w, out List<string> Tex ) {
			var F = new Finder(); var Kinds = new Dictionary<string, int>(); Tex = new List<string>();
			F.Planes = w.Cells.SelectMany( c => c.Planes ).ToList(); foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) F.VolID[v.WorldGeo] = (int)v.ID;
			for( int v = 0; v < w.Meshes.Count; v++ ) for( int m = 0; m < w.Meshes[v].Materials.Count; m++ ) {
				XbMaterial Mt = w.Meshes[v].Materials[m]; string sK = _Kind( Mt ); int nK; if( !Kinds.TryGetValue( sK, out nK ) ) { Kinds[sK] = nK = Kinds.Count; Tex.Add( Mt.Layers[0] == null ? "" : (Mt.Layers[0].Name ?? "").ToLowerInvariant() ); }
				int nAt = 0;
				foreach( XbCluster c in Mt.Clusters ) foreach( int[] ix in w.Meshes[v].Triangles( c ) ) {
					Tri t = new Tri { Vol = v, Mtl = m, At = nAt++, Kind = nK };
					for( int k = 0; k < 3; k++ ) { t.X[k] = w.Meshes[v].GetVertex( c.VB, ix[k] ); t.V[k] = F.P.Find( t.X[k].Pos, 0.004, true ); }
					double[] n = _X( _D( t.X[1].Pos, t.X[0].Pos ), _D( t.X[2].Pos, t.X[0].Pos ) ); t.Area = _Len( n ) / 2; t.N = _Unit( n ); F.T.Add( t );
				}
			}
			return F;
		}
		// The undrawn ones: collision triangles (wound the other way there) that no compiled list has at the same place, by what they collide with...
		static Finder _ReadUndrawn( XbWorld w, out List<string> Tex ) {
			var F = new Finder(); var Kinds = new Dictionary<string, int>(); Tex = new List<string>(); F.Planes = w.Cells.SelectMany( c => c.Planes ).ToList();
			foreach( XbVisVolume v in w.Volumes ) if( v.WorldGeo >= 0 ) {
				F.VolID[v.WorldGeo] = (int)v.ID; XbMesh X = w.Meshes[v.WorldGeo]; var Drawn = new HashSet<string>(); int nAt = 0;
				foreach( XbMaterial m in X.Materials ) foreach( XbCluster c in m.Clusters ) foreach( int[] t in X.Triangles( c ) ) Drawn.Add( Finder._Key( 0, t.Select( i => X.GetVertex( c.VB, i ).Pos ) ) );
				foreach( XbCollTri c in X.CollTris ) {
					var q = new[] { c.Idx[0], c.Idx[2], c.Idx[1] }.Select( i => X.GetVertex( c.VB, i ) ).ToArray(); if( Drawn.Contains( Finder._Key( 0, q.Select( x => x.Pos ) ) ) ) continue;
					string sK = c.Mask + "/" + c.Type; int nK; if( !Kinds.TryGetValue( sK, out nK ) ) { Kinds[sK] = nK = Kinds.Count; Tex.Add( "" ); }
					Tri t = new Tri { Vol = v.WorldGeo, Mtl = -1, At = nAt++, Kind = nK, X = q }; for( int k = 0; k < 3; k++ ) t.V[k] = F.P.Find( q[k].Pos, 0.004, true );
					double[] n = _X( _D( q[1].Pos, q[0].Pos ), _D( q[2].Pos, q[0].Pos ) ); t.Area = _Len( n ) / 2; t.N = _Unit( n ); F.T.Add( t );
				}
			}
			return F;
		}
		static string _Say( Vec3 p ) { return string.Join( " ", new[] { p.X, p.Y, p.Z }.Select( x => x.ToString( "R", CultureInfo.InvariantCulture ) ) ); }

		public static int Run( string[] asArgs ) {
			bool bSay = asArgs.Contains( "-v" ); int nTruth = Array.IndexOf( asArgs, "-truth" ); string sTruth = nTruth > 0 ? asArgs[nTruth + 1] : null;
			var Want = new HashSet<string>( asArgs.Skip( 3 ).Where( ( x, i ) => x[0] != '-' && (nTruth < 0 || (i + 3 != nTruth && i + 3 != nTruth + 1)) ), StringComparer.OrdinalIgnoreCase );
			Directory.CreateDirectory( asArgs[2] ); int[] Sum = new int[4];
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
				string sWorld = e.Base.ToLowerInvariant(); if( sTruth != null && !File.Exists( Path.Combine( sTruth, sWorld + ".wld" ) ) ) continue;
				XbWorld w = XbWorld.Read( M, e ); List<string> Tex; bool bUn = asArgs.Contains( "-undrawn" ); Finder F = bUn ? _ReadUndrawn( w, out Tex ) : _Read( w, out Tex );
				if( !asArgs.Contains( "-nocut" ) ) F.Clip = new PasmClip( M.Read( e ) );
				F.Run();
				File.WriteAllLines( Path.Combine( asArgs[2], sWorld + ".tsv" ), F.Found.Select( z => string.Join( " ", z.X.SelectMany( x => new[] { x.Pos.X, x.Pos.Y, x.Pos.Z } ).Select( x => x.ToString( "R", CultureInfo.InvariantCulture ) ) ) + "\t" + (bUn ? string.Join( "\t", z.T.Select( t => "undrawn " + t.Vol + " " + string.Join( " ", t.X.Select( x => _Say( x.Pos ) ) ) ) ) : string.Join( " ", z.T.Select( t => t.Vol + "." + t.Mtl + "." + t.At ) )) ) );
				string sSay = string.Format( "{0,-12} {1} compiled triangles, {2} parents of {3} pieces ({4} by the cut alone)", sWorld, F.T.Count, F.Found.Count, F.T.Count( t => t.Par >= 0 ), F.nByCut );
				if( sTruth != null ) {
					// (the source's triangles, both ways round where two-sided: right = a parent that is one of them; cut = theirs that no compiled triangle is)
					ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( sTruth, sWorld + ".wld" ) ) ); var Src = new HashSet<string>(); var Whole = new HashSet<string>( F.T.Select( t => Tex[t.Kind] + _Key( t.V ) ) ); var CutT = new HashSet<string>();
					foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) if( (((m.Flags | m.Commands.Flags) & 1) != 0) == bUn && (!bUn || m.Commands.NoColl == 0) ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
						int[] V = new int[3]; for( int k = 0; k < 3; k++ ) V[k] = F.P.Find( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]].Pos, 0.01, true );
						for( int b = 0; b <= (m.Layers[0].TwoSided != 0 ? 1 : 0); b++ ) { string s = (bUn ? "" : (m.Layers[0].Texnames[0] ?? "").ToLowerInvariant()) + _Key( b == 0 ? V : new[] { V[1], V[0], V[2] } ); Src.Add( s ); if( !Whole.Contains( s ) ) CutT.Add( s ); }
					}
					var Mine = F.Found.ToDictionary( z => z, z => Tex[z.T[0].Kind] + _Key( z.C ) ); var MineS = new HashSet<string>( Mine.Values ); int nRight = Mine.Count( x => Src.Contains( x.Value ) ), nOf = CutT.Count( s => MineS.Contains( s ) );
					sSay += string.Format( "; right {0}, wrong {1}; of the source's {2} cut ones found {3}", nRight, F.Found.Count - nRight, CutT.Count, nOf ); Sum[0] += nRight; Sum[1] += F.Found.Count - nRight; Sum[2] += CutT.Count; Sum[3] += nOf;
					if( bSay ) {
						foreach( var x in Mine.Where( x => !Src.Contains( x.Value ) ).Take( 12 ) ) Console.WriteLine( "  wrong: {0} area {1:F2} of {2} pieces in volumes {3}: {4}", Tex[x.Key.T[0].Kind], x.Key.Area, x.Key.T.Count, string.Join( ",", x.Key.T.Select( t => t.Vol ).Distinct() ), string.Join( " ", x.Key.C.Select( c => F.P.P[c].ToString() ) ) );
						var Why = new Dictionary<string, int>();
						foreach( string s in CutT.Where( x => !MineS.Contains( x ) ) ) {
							int[] c = s.Split( '|' ).Skip( 1 ).Select( int.Parse ).ToArray(); string y = "corner not in the master"; List<Tri> L = null;
							if( c.All( v => F.At.ContainsKey( v ) ) ) {
								y = "no piece at a corner"; double[] n = _Unit( _X( _D( F.P.P[c[1]], F.P.P[c[0]] ), _D( F.P.P[c[2]], F.P.P[c[0]] ) ) );
								foreach( Tri t0 in c.SelectMany( v => F.At[v] ).Distinct().Where( t => Tex[t.Kind] == s.Substring( 0, s.IndexOf( '|' ) ) && _Dot( t.N, n ) > 0.9 ) ) { F.s_sWhy = ""; Parent z = F.Test( c[0], c[1], c[2], t0 ); if( z != null ) { L = z.T; y = "holds, weak " + z.C.Sum( v => F.On[v].Count == 0 ? 0 : F._Through( v, z ) ? 100 : 1 ) + (z.T.Any( t => t.Par >= 0 ) ? ", pieces taken" : ""); break; } if( F.s_sWhy == "facing" ) continue; if( F.s_sWhy != "piece 0 outside" || y == "no piece at a corner" ) y = F.s_sWhy; }
							}
							int h; Why.TryGetValue( y, out h ); Why[y] = h + 1; if( h < 3 ) Console.WriteLine( "  missed ({0}): {1}", y, string.Join( " ", s.Split( '|' ).Select( ( z, q ) => q == 0 ? z : F.P.P[int.Parse( z )].ToString() ) ) );
						}
						Console.WriteLine( "  why: " + string.Join( "; ", Why.OrderByDescending( x => x.Value ).Select( x => x.Key + " " + x.Value ) ) );
						foreach( string s in CutT.Where( s => false ) ) Console.WriteLine( "  missed: {0}", string.Join( " ", s.Split( '|' ).Select( ( z, i ) => i == 0 ? z : F.P.P[int.Parse( z )].ToString() ) ) );
					}
				}
				Console.WriteLine( sSay );
			}
			if( sTruth != null ) Console.WriteLine( "all: right {0}, wrong {1}; cut ones {2}, found {3}", Sum[0], Sum[1], Sum[2], Sum[3] );
			return 0;
		}
		static string _Key( int[] v ) { int k = v[0] <= v[1] && v[0] <= v[2] ? 0 : v[1] <= v[2] ? 1 : 2; return "|" + v[k] + "|" + v[(k + 1) % 3] + "|" + v[(k + 2) % 3]; }
	}
}
