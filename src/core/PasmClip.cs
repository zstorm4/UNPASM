//////////////////////////////////////////////////////////////////////////////////////
// PasmClip.cs - pasm's cut of a world triangle at the vis cells (KongTriClipper.cpp ClipTri, ClipAgainstClipVolumes, ClipToPlane, AddPoly): one source triangle in,
// its pieces out in the order pasm files them, each with its volume and its corners in pasm's order
//////////////////////////////////////////////////////////////////////////////////////
// Ported from the source, and from L4's port in Python (clip9.py, 12/08-12/23), corrected on the roundings.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	class PasmClip {
		public class Vert { public Vec3 P; public float[] A; public bool Orig; }			// (A: normal 3, then what else goes with it: UVs, colours)
		public class Piece { public int Vol; public Vert[] V; public bool Cut; }

		class Node { public Vec3 Min, Max; public int A, B, Cell; }
		class Cell { public int Vol; public Vec3 C; public float R; public Vec3[] N, Q; }
		class Vol { public float R; public int First, Count; }
		class Poly { public List<int> V = new List<int>(); public int Cell = -1; public bool Inside = true; }

		List<Node> m_T = new List<Node>(); int m_nRoot; List<Cell> m_C = new List<Cell>(); List<Vol> m_V = new List<Vol>();
		List<Vert> m_Pool = new List<Vert>(); Vec3 m_FN; bool m_bContain; Dictionary<int, int> m_In = new Dictionary<int, int>();
		const float BIG = float.MaxValue;

		// (aWorld: the world's entry as the master holds it, whose vis data the cells and their tree are read from)
		public PasmClip( byte[] aWorld ) {
			int v = (int)Bin.U32( aWorld, 20 ), nV = Bin.U16( aWorld, v + 4 ), nC = Bin.U16( aWorld, v + 2 ), nN = Bin.U16( aWorld, v + 10 );
			int pN = v + (int)Bin.U32( aWorld, v + 12 ), pV = v + (int)Bin.U32( aWorld, v + 64 ), pC = v + (int)Bin.U32( aWorld, v + 68 );
			m_nRoot = Bin.U16( aWorld, v + 8 );
			for( int i = 0; i < nN; i++ ) { int p = pN + i * 32; m_T.Add( new Node { Min = Vec3.Read( aWorld, p ), Max = Vec3.Read( aWorld, p + 12 ), A = Bin.U16( aWorld, p + 26 ), B = Bin.U16( aWorld, p + 28 ), Cell = Bin.U16( aWorld, p + 30 ) } ); }
			for( int i = 0; i < nC; i++ ) {
				int p = pC + i * 24, n = aWorld[p + 18], q = v + (int)Bin.U32( aWorld, p + 20 );
				var c = new Cell { C = Sphere.Read( aWorld, p ).Pos, R = Sphere.Read( aWorld, p ).Radius, Vol = Bin.U16( aWorld, p + 16 ), N = new Vec3[n], Q = new Vec3[n] };
				for( int k = 0; k < n; k++ ) { c.N[k] = Vec3.Read( aWorld, q + k * 32 ); c.Q[k] = Vec3.Read( aWorld, q + k * 32 + 16 ); }
				m_C.Add( c );
			}
			for( int i = 0; i < nV; i++ ) { int p = pV + i * 124; m_V.Add( new Vol { R = Sphere.Read( aWorld, p + 16 ).Radius, Count = aWorld[p + 33], First = Bin.U16( aWorld, p + 34 ) } ); }
		}

		static Vec3 _Sub( Vec3 a, Vec3 b ) { return new Vec3( a.X - b.X, a.Y - b.Y, a.Z - b.Z ); }
		static float _Dot( Vec3 a, Vec3 b ) { float x = a.X * b.X, y = a.Y * b.Y, z = a.Z * b.Z, s = x + y; return s + z; }
		// (the distance to a plane in ClipToPlane: the differences floats, the sum on the x87)
		static float _Far( Vec3 p, Vec3 q, Vec3 n ) { float dx = p.X - q.X, dy = p.Y - q.Y, dz = p.Z - q.Z; return (float)((double)dx * n.X + (double)dy * n.Y + (double)dz * n.Z); }
		// (each difference of products on the x87, stored a float)
		static Vec3 _Cross( Vec3 a, Vec3 b ) { return new Vec3( (float)((double)a.Y * b.Z - (double)a.Z * b.Y), (float)((double)a.Z * b.X - (double)a.X * b.Z), (float)((double)a.X * b.Y - (double)a.Y * b.X) ); }
		static double _Mag2D( Vec3 a, Vec3 b ) { double x = (double)a.X - b.X, y = (double)a.Y - b.Y, z = (double)a.Z - b.Z; return x * x + y * y + z * z; }

		float _CellPoint( Cell c, Vec3 p ) {
			if( _Mag2D( p, c.C ) > (double)c.R * c.R ) return -BIG;
			float f = BIG;
			for( int i = 0; i < c.N.Length; i++ ) { float t = _Dot( _Sub( p, c.Q[i] ), c.N[i] ); if( t < 0 ) return -BIG; if( t < f ) f = t; }
			return f;
		}
		float _VolPoint( int v, Vec3 p ) {
			float f = BIG;
			for( int i = m_V[v].First; i < m_V[v].First + m_V[v].Count; i++ ) { float d = _CellPoint( m_C[i], p ); if( d != -BIG && d < f ) f = d; }
			return f == BIG ? -BIG : f;
		}
		float _At( int n, Vec3 p, out int nCell ) {
			Node o = m_T[n]; nCell = -1;
			if( p.X <= o.Min.X || p.X >= o.Max.X || p.Y <= o.Min.Y || p.Y >= o.Max.Y || p.Z <= o.Min.Z || p.Z >= o.Max.Z ) return -BIG;
			if( o.A != 0xffff ) {
				int a, b = -1; float fa = _At( o.A, p, out a ), fb = 0; if( o.B != 0xffff ) fb = _At( o.B, p, out b );
				if( a >= 0 && b >= 0 ) { if( fa < fb || (fa == fb && m_C[a].R < m_C[b].R) ) { nCell = a; return fa; } nCell = b; return fb; }
				if( a >= 0 ) { nCell = a; return fa; }
				if( b >= 0 ) { nCell = b; return fb; }
			}
			if( o.Cell == 0xffff ) return -BIG;
			float f = _CellPoint( m_C[o.Cell], p ); if( f < 0 ) return -BIG;
			nCell = o.Cell; return f;
		}
		bool _Sphere( int n, Vec3 c, float r, List<int> Hit ) {
			Node o = m_T[n];
			if( c.X + r < o.Min.X || c.X - r > o.Max.X || c.Y + r < o.Min.Y || c.Y - r > o.Max.Y || c.Z + r < o.Min.Z || c.Z - r > o.Max.Z ) return false;
			bool bIn = false;
			if( o.A != 0xffff ) { bIn = _Sphere( o.A, c, r, Hit ); if( o.B != 0xffff ) bIn |= _Sphere( o.B, c, r, Hit ); if( bIn ) return true; }
			if( o.Cell == 0xffff ) return bIn;
			Cell e = m_C[o.Cell]; if( Hit.Contains( e.Vol ) ) return bIn;
			float f = BIG;
			for( int i = 0; i < e.N.Length; i++ ) { float t = _Dot( _Sub( c, e.Q[i] ), e.N[i] ); if( t + r < 0 ) return bIn; if( t - r < f ) f = t - r; }
			Hit.Add( e.Vol );
			return bIn || f >= 0;
		}

		// utils_ComputeTriBound...
		internal static void _Bound( Vec3 a, Vec3 b, Vec3 c, out Vec3 C, out float R ) {
			Vec3 v12 = _Sub( a, b ), v13 = _Sub( a, c ), v23 = _Sub( b, c ); float d12 = _Dot( v12, v12 ), d13 = _Dot( v13, v13 ), d23 = _Dot( v23, v23 ), d = d12; Vec3 l = v12, o = c, m = b;
			if( d13 > d ) { d = d13; l = v13; o = b; m = c; }
			if( d23 > d ) { d = d23; l = v23; o = a; m = c; }
			R = PasmMath.Sqrt( d ) * 0.5f; C = new Vec3( m.X + l.X * 0.5f, m.Y + l.Y * 0.5f, m.Z + l.Z * 0.5f );
			Vec3 e = _Sub( C, o ); float r2 = _Dot( e, e ); if( r2 > R * R ) R = PasmMath.Sqrt( r2 );
			R *= 1.001f;
		}

		// utils_ComputeFaceNormal: the unit normal, on the vertex normals' side...
		public static Vec3 FaceNormal( Vert[] v ) {
			Vec3 a = _Sub( v[1].P, v[0].P ), b = _Sub( v[2].P, v[0].P ), n = _Cross( a, b ); double l = Math.Sqrt( (double)n.X * n.X + (double)n.Y * n.Y + (double)n.Z * n.Z );
			if( l == 0 ) return new Vec3( 0, 1, 0 );
			n = new Vec3( (float)(-n.X / l), (float)(-n.Y / l), (float)(-n.Z / l) );
			double s = 0; for( int k = 0; k < 3; k++ ) s += (double)v[k].A[0] * n.X + (double)v[k].A[1] * n.Y + (double)v[k].A[2] * n.Z;
			return s < 0 ? new Vec3( -n.X, -n.Y, -n.Z ) : n;
		}

		int _Add( Vert v ) {
			float fTol = v.Orig ? 0f : 0.00000001f;
			for( int i = 0; i < m_Pool.Count; i++ ) { Vec3 d = _Sub( m_Pool[i].P, v.P ); if( _Dot( d, d ) <= fTol ) return i; }
			m_Pool.Add( new Vert { P = v.P, A = v.A, Orig = v.Orig } ); return m_Pool.Count - 1;
		}
		public static int AlphaAt = -1;			// (the first of a vertex's values that are alphas, to the end)
		// (d0 / (d0 - d1) on the x87, rounded once as it is stored; from there every product and sum a float.  So checked: Zombiebot's 15,981 triangles and
		// Corrosion's 23,646 but one, bit for bit; the difference rounded first gave one piece in twelve another last bit)
		static Vert _Lerp( float d0, float d1, Vert a, Vert b ) {
			float f = (float)((double)d0 / ((double)d0 - d1)), g = 1f - f; var r = new Vert { A = new float[a.A.Length] };
			float x0 = a.P.X * g, x1 = b.P.X * f, y0 = a.P.Y * g, y1 = b.P.Y * f, z0 = a.P.Z * g, z1 = b.P.Z * f; r.P = new Vec3( x0 + x1, y0 + y1, z0 + z1 );
			for( int i = 0; i < r.A.Length; i++ ) r.A[i] = a.A[i] * g + b.A[i] * f;
			float l = (float)((double)r.A[0] * r.A[0] + (double)r.A[1] * r.A[1] + (double)r.A[2] * r.A[2]), h = 1f / (float)Math.Sqrt( l );
			if( l > 0 ) for( int i = 0; i < 3; i++ ) r.A[i] = r.A[i] * h; else { r.A[0] = 0; r.A[1] = 1; r.A[2] = 0; }
			// (pasm multiplies a colour's red, green and blue only: the alpha of a cut vertex is the SUM of its two ends', and of theirs in turn; as a byte it runs
			// over: 255 + 255 is 254.  Every cut of a face with alpha 1 shows it)
			if( AlphaAt >= 0 ) for( int i = AlphaAt; i < r.A.Length; i++ ) r.A[i] = a.A[i] + b.A[i];
			return r;
		}
		static List<int> _NoTwice( List<int> v ) { var L = new List<int>(); if( v.Count == 0 ) return L; int p = v[v.Count - 1]; foreach( int x in v ) { if( x != p ) L.Add( x ); p = x; } return L; }

		List<Poly> _Plane( List<Poly> In, Vec3 N, Vec3 Q ) {
			var Out = new List<Poly>();
			foreach( Poly o in In ) {
				int n = o.V.Count; if( n < 3 ) { o.Inside = false; Out.Insert( 0, o ); continue; }
				float[] d = o.V.Select( x => _Far( m_Pool[x].P, Q, N ) ).ToArray(); int nPos = d.Count( x => x > 0.001f ), nNeg = d.Count( x => x < -0.001f );
				if( nNeg == 0 ) { Out.Insert( 0, o ); continue; }
				if( nPos == 0 ) { o.Inside = false; Out.Insert( 0, o ); continue; }
				if( Say != null ) Say.AppendFormat( "    split by plane n ({0:R} {1:R} {2:R}) q ({3:R} {4:R} {5:R}): d {6}\n", N.X, N.Y, N.Z, Q.X, Q.Y, Q.Z, string.Join( " ", d.Select( x => x.ToString( "R" ) ) ) );
				Vert[] S = o.V.Select( x => m_Pool[x] ).ToArray(); var A = new List<int>(); var B = new List<int>(); int p = n - 1;
				for( int i = 0; i < n; i++ ) {
					if( d[i] >= 0 ) {
						if( d[p] < 0 ) { int v = _Add( _Lerp( d[i], d[p], S[i], S[p] ) ); A.Add( v ); B.Add( v ); }
						A.Add( _Add( S[i] ) );
					} else {
						if( d[p] >= 0 ) { int v = _Add( _Lerp( d[p], d[i], S[p], S[i] ) ); A.Add( v ); B.Add( v ); }
						B.Add( _Add( S[i] ) );
					}
					p = i;
				}
				if( A.Count > 0 ) { o.V = _NoTwice( A ); Out.Insert( 0, o ); }
				if( B.Count > 0 ) Out.Insert( 0, new Poly { V = _NoTwice( B ), Cell = o.Cell, Inside = false } );
			}
			return Out;
		}

		// (a true square root here, not rsqrtss: its eleven bits would leave straight edges bent)
		static bool _Straight( Vec3 a, Vec3 b, Vec3 c, float fTol ) {
			Vec3 u = _Sub( b, a ), v = _Sub( c, b ); float m = _Dot( u, u ), n = _Dot( v, v ); if( m <= 0.0001f || n <= 0.0001f ) return false;
			float s = (float)(1.0 / Math.Sqrt( m )), t = (float)(1.0 / Math.Sqrt( n )); u = new Vec3( u.X * s, u.Y * s, u.Z * s ); v = new Vec3( v.X * t, v.Y * t, v.Z * t );
			return (double)v.X * u.X + (double)v.Y * u.Y + (double)v.Z * u.Z > fTol;
		}
		bool _Removable( int v, Vec3 p, List<int> Vols ) {
			int nCells = 0, nMost = 0;
			for( int i = m_V[v].First; i < m_V[v].First + m_V[v].Count; i++ ) { Cell c = m_C[i]; int n = Enumerable.Range( 0, c.N.Length ).Count( k => Math.Abs( _Dot( _Sub( p, c.Q[k] ), c.N[k] ) ) < 0.001f ); if( n > 0 ) { nCells++; nMost = Math.Max( nMost, n ); } }
			if( nMost == 1 ) return nCells == 2;
			if( nMost != 0 ) return false;
			int nIn; bool bIn = m_In.TryGetValue( v, out nIn );
			foreach( int o in Vols ) {
				if( o == v || (bIn && nIn == o) ) continue;
				for( int i = m_V[o].First; i < m_V[o].First + m_V[o].Count; i++ ) {
					Cell c = m_C[i]; bool bOn = false; int k = 0;
					for( ; k < c.N.Length; k++ ) { float d = _Dot( _Sub( p, c.Q[k] ), c.N[k] ); if( Math.Abs( d ) < 0.001f ) { bOn = true; continue; } if( d < -0.001f ) break; }
					if( k == c.N.Length && bOn ) return false;
				}
			}
			return true;
		}

		float _Value( int a, int b, int c ) {
			Vec3 A = m_Pool[a].P, B = m_Pool[b].P, C = m_Pool[c].P, d01 = _Sub( A, B ), d02 = _Sub( A, C ), n = _Cross( d02, d01 );
			if( _Dot( n, m_FN ) < 0.001f ) return -BIG;
			Vec3 d12 = _Sub( B, C ); float x = PasmMath.Sqrt( _Dot( d01, d01 ) ), y = PasmMath.Sqrt( _Dot( d12, d12 ) ), z = PasmMath.Sqrt( _Dot( d02, d02 ) );
			if( x > y && x > z ) return (y + z) / x;
			if( z > y && z > x ) return (y + x) / z;
			return (x + z) / y;
		}
		// (BIG: no triangulation from there)
		float _Tris( List<int> V, int s, List<int> Sol ) {
			int n = V.Count, nLeft = n, nGood = 0; var Out = new bool[n]; float fMin = BIG; if( Sol != null ) Sol.Clear();
			while( true ) {
				int nLoop = s, a, b, c;
				while( true ) { if( !Out[s] ) { a = s; break; } s = (s + 1) % n; if( s == nLoop || s == nGood ) return BIG; }
				int x = s; nLoop = x;
				while( true ) { if( x != a && !Out[x] ) { b = x; break; } x = (x + 1) % n; if( x == nLoop ) return BIG; }
				nLoop = x;
				while( true ) { if( x != b && x != a && !Out[x] ) { c = x; break; } x = (x + 1) % n; if( x == nLoop ) return BIG; }
				float f = _Value( V[a], V[b], V[c] );
				if( f == -BIG ) { s = (s + 1) % n; if( s == nGood ) return BIG; continue; }
				if( f < fMin ) fMin = f;
				if( Sol != null ) { Sol.Add( V[a] ); Sol.Add( V[b] ); Sol.Add( V[c] ); }
				if( --nLeft < 3 ) break;
				Out[b] = true; nGood = s;
			}
			return fMin;
		}

		List<int> _Merge( List<int> A, List<int> B ) {
			for( int i = 0; i < A.Count; i++ ) for( int j = 0; j < B.Count; j++ ) {
				if( B[j] != A[i] ) continue;
				int b = j, f = -1; var M = new List<int>();
				do {
					M.Add( B[b] ); int a = i;
					while( true ) { a = a == 0 ? A.Count - 1 : a - 1; if( a == i ) break; if( B[b] == A[a] ) { f = a; break; } }
					b = (b + 1) % B.Count;
				} while( b != j && f < 0 );
				if( M.Count < 3 || f < 0 ) continue;
				int nAdd = 0, k = f; while( true ) { k = (k + 1) % A.Count; if( k == i ) break; M.Add( A[k] ); nAdd++; }
				if( nAdd > 0 ) return M;
			}
			return null;
		}
		List<int> _Straighten( List<int> V, int v, List<int> Vols, float fTol ) {
			int n = V.Count, p = n - 2, c = n - 1; var Out = new bool[n]; if( n < 2 ) return V;
			for( int i = 0; i < n; i++ ) { if( _Straight( m_Pool[V[p]].P, m_Pool[V[c]].P, m_Pool[V[i]].P, fTol ) && _Removable( v, m_Pool[V[c]].P, Vols ) ) Out[c] = true; p = c; c = i; }
			return V.Where( ( x, i ) => !Out[i] ).ToList();
		}

		static Piece _Whole( int v, Vert[] t ) { return new Piece { Vol = v, V = t }; }

		public List<int> Order; public int VolCount;
		public System.Text.StringBuilder Say;
		public List<Piece> Clip( Vert[] t, Vec3 FaceN ) {
			m_FN = FaceN; m_Pool.Clear(); m_In.Clear(); m_bContain = false; var R = new List<Piece>();
			int[] ap = new int[3]; for( int i = 0; i < 3; i++ ) { _At( m_nRoot, t[i].P, out ap[i] ); if( ap[i] >= 0 && m_C[ap[i]].Vol == 0 ) ap[i] = -1; }
			Vec3 C; float r; _Bound( t[0].P, t[1].P, t[2].P, out C, out r );
			var L = new List<int>(); _Sphere( m_nRoot, C, r, L );
			if( L.Count == 0 ) { R.Add( _Whole( 0, t ) ); return R; }
			if( L.Count == 1 && ap.Any( x => x >= 0 ) ) { R.Add( _Whole( L[0], t ) ); return R; }
			if( ap[0] >= 0 && ap[0] == ap[1] && ap[0] == ap[2] ) {
				foreach( int v in L ) for( int i = m_V[v].First; i < m_V[v].First + m_V[v].Count && !m_bContain; i++ ) if( i != ap[0] && m_C[i].Q.Any( q => _CellPoint( m_C[ap[0]], q ) > 0.01f ) ) m_bContain = true;
				if( !m_bContain ) { R.Add( _Whole( m_C[ap[0]].Vol, t ) ); return R; }
			}
			// (smallest first, the first met of equals; then those with a cell wholly in another volume before the rest)
			var S = new List<int>(); while( L.Count > 0 ) { int m = 0; for( int i = 1; i < L.Count; i++ ) if( m_V[L[i]].R < m_V[L[m]].R ) m = i; S.Add( L[m] ); L.RemoveAt( m ); }
			foreach( int o in S ) {
				bool bFound = false;
				foreach( int n in S ) {
					if( n == o || bFound ) continue;
					bool bAlready = m_bContain;
					for( int i = m_V[o].First; i < m_V[o].First + m_V[o].Count && !bAlready; i++ ) if( m_C[i].Q.All( q => !(_VolPoint( n, q ) < 0.001f) ) ) { m_bContain = true; bFound = true; m_In[o] = n; break; }
				}
			}
			if( Say != null ) Say.AppendFormat( "    vols by radius {0}; inside {1}; ap {2}\n", string.Join( " ", S.Select( v => v + "(" + m_V[v].R.ToString( "R" ) + " cells " + m_V[v].First + "+" + m_V[v].Count + ")" ) ), string.Join( " ", m_In.Select( x => x.Key + " in " + x.Value ) ), string.Join( ",", ap ) );
			var Vols = S.Where( v => m_In.ContainsKey( v ) ).Concat( S.Where( v => !m_In.ContainsKey( v ) ) ).ToList();

			if( Order != null && Order.Count == Vols.Count ) Vols = Order.Select( i => Vols[i] ).ToList();
			VolCount = Vols.Count;
			var P = new List<Poly> { new Poly() }; foreach( Vert v in t ) P[0].V.Add( _Add( new Vert { P = v.P, A = v.A, Orig = true } ) );
			var Kept = new List<KeyValuePair<int, List<int>>>();
			foreach( int v in Vols ) {
				if( P.Count == 0 ) continue;
				var Cells = new List<int>();
				for( int i = m_V[v].First; i < m_V[v].First + m_V[v].Count; i++ ) {
					Cell c = m_C[i]; Vec3 d = _Sub( C, c.C ); float rr = r + c.R; if( !(_Dot( d, d ) < rr * rr) ) continue;
					bool bOut = false; for( int k = 0; k < c.N.Length && !bOut; k++ ) bOut = t.All( x => !(_Dot( _Sub( x.P, c.Q[k] ), c.N[k] ) > -0.001f) );
					if( bOut ) continue;
					foreach( Poly p in P ) p.Inside = true;
					for( int k = 0; k < c.N.Length; k++ ) P = _Plane( P, c.N[k], c.Q[k] );
					bool bGot = false; var New = new List<Poly>();
					foreach( Poly p in P ) { if( p.V.Count < 3 ) continue; if( p.Inside && p.Cell < 0 ) { bGot = true; p.Cell = i; } New.Insert( 0, p ); }
					P = New; if( bGot ) Cells.Add( i );
				}
				if( Cells.Count > 0 ) Kept.Add( new KeyValuePair<int, List<int>>( v, Cells ) );
			}
			var By = new Dictionary<int, List<Poly>>(); foreach( Poly p in P ) if( p.Cell >= 0 ) { List<Poly> l; if( !By.TryGetValue( p.Cell, out l ) ) By[p.Cell] = l = new List<Poly>(); l.Insert( 0, p ); }
			if( Kept.Count == 0 ) { R.Add( _Whole( 0, t ) ); return R; }
			if( Kept.Count == 1 ) { R.Add( _Whole( Kept[0].Key, t ) ); return R; }
			var KV = Kept.Select( x => x.Key ).ToList(); var PV = Kept.Select( x => x.Value.SelectMany( c => By.ContainsKey( c ) ? By[c] : new List<Poly>() ).ToList() ).ToList();
			if( Say != null ) for( int q = 0; q < KV.Count; q++ ) foreach( Poly p in PV[q] ) Say.AppendFormat( "    vol {0} cell {1}: {2}\n", KV[q], p.Cell, string.Join( " ", p.V.Select( x => x + "(" + m_Pool[x].P.X.ToString( "F3" ) + " " + m_Pool[x].P.Y.ToString( "F3" ) + " " + m_Pool[x].P.Z.ToString( "F3" ) + ")" ) ) );
			for( int q = 0; q < KV.Count; q++ ) foreach( Poly p in PV[q] ) if( p.V.Count > 0 ) p.V = _Straighten( p.V, KV[q], KV, 0.999999f );
			if( Say != null ) for( int q = 0; q < KV.Count; q++ ) foreach( Poly p in PV[q] ) Say.AppendFormat( "    straight: vol {0} {1}\n", KV[q], string.Join( " ", p.V ) );
			for( int q = 0; q < KV.Count; q++ ) foreach( Poly A in PV[q] ) {
				if( A.V.Count < 3 || _Tris( A.V, 0, null ) == BIG ) { A.V = new List<int>(); continue; }
				bool bAgain = true;
				while( bAgain ) {
					bAgain = false;
					foreach( Poly B in PV[q] ) {
						if( B == A || B.V.Count + A.V.Count > 64 || B.V.Count <= 2 || _Tris( B.V, 0, null ) == BIG ) continue;
						List<int> M = _Merge( A.V, B.V ); if( M == null ) continue;
						if( Say != null ) Say.AppendFormat( "    merge {0} + {1} = {2}", string.Join( " ", A.V ), string.Join( " ", B.V ), string.Join( " ", M ) );
						M = _Straighten( M, KV[q], KV, 0.99995f );
						if( Say != null ) Say.AppendFormat( " -> {0}: {1}\n", string.Join( " ", M ), string.Join( " ", Enumerable.Range( 0, M.Count ).Select( i => _Tris( M, i, null ) == BIG ? "-" : "ok" ) ) );
						for( int i = 0; i < M.Count; i++ ) { float f = _Tris( M, i, null ); if( f == BIG || f <= -BIG ) continue; B.V = new List<int>(); A.V = M; bAgain = true; break; }
						if( bAgain ) break;
					}
				}
			}
			for( int q = 0; q < KV.Count; q++ ) foreach( Poly p in PV[q] ) {
				if( p.V.Count < 3 ) continue;
				float fBest = -BIG; int nBest = -1; for( int i = 0; i < p.V.Count; i++ ) { float f = _Tris( p.V, i, null ); if( f != BIG && f > fBest ) { fBest = f; nBest = i; } }
				if( nBest < 0 ) continue;
				var Sol = new List<int>(); _Tris( p.V, nBest, Sol );
				for( int i = 0; i + 2 < Sol.Count; i += 3 ) {
					Vert a = m_Pool[Sol[i]], b = m_Pool[Sol[i + 1]], c = m_Pool[Sol[i + 2]]; Vec3 u = _Sub( a.P, b.P ), w = _Sub( c.P, b.P ), x = _Cross( u, w );
					if( _Dot( u, u ) < 0.00000001f || _Dot( w, w ) < 0.00000001f || _Dot( x, x ) < 0.00000001f ) continue;
					R.Add( new Piece { Vol = KV[q], V = new[] { a, b, c }, Cut = true } );
				}
			}
			return R;
		}
	}
}
