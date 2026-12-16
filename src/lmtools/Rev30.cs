// Rev30: a retail animation back to a 30 fps source of proper rotations that pasm compiles back to retail's exact bytes
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class Rev30 {
		public static bool Verbose;
		static readonly System.Globalization.CultureInfo _Inv = System.Globalization.CultureInfo.InvariantCulture;

		// A float's bits and back (BitConverter has neither in the .NET Framework)...
		public static unsafe int Bits( float f ) { return *(int*)&f; }
		public static unsafe float FromBits( int n ) { return *(float*)&n; }
		// The next float up and down (MathF.BitIncrement / BitDecrement)...
		public static float Up( float f ) {
			if( float.IsNaN( f ) || float.IsPositiveInfinity( f ) ) return f;
			if( f == 0.0f ) return float.Epsilon;
			int n = Bits( f ); return FromBits( n >= 0 ? n + 1 : n - 1 );
		}
		public static float Down( float f ) {
			if( float.IsNaN( f ) || float.IsNegativeInfinity( f ) ) return f;
			if( f == 0.0f ) return -float.Epsilon;
			int n = Bits( f ); return FromBits( n >= 0 ? n - 1 : n + 1 );
		}
		// The table's entry for a quaternion, replaced...
		public static void Put( double[] q, float[] m ) { Exact.Remove( q ); Exact.Add( q, m ); }

		public static short CompT( float f ) { return (short)(int)((double)f * 256.0 + 0.5); }
		public static short CompO( float f ) { return (short)(int)((double)f * 16384.0 + 0.5); }
		static float GridSecs( int k ) { return (float)((double)(float)(k * 160) * (1.0f / 4800.0f)); }

		static float[] Lerp3( float f, float[] a, float[] b ) {
			float f1 = (float)(1.0 - f);
			return new float[] {
				(float)((double)(float)((double)a[0] * f1) + (float)((double)b[0] * f)),
				(float)((double)(float)((double)a[1] * f1) + (float)((double)b[1] * f)),
				(float)((double)(float)((double)a[2] * f1) + (float)((double)b[2] * f)) };
		}

		// Exact rotation matrix (f32) from a double unit quaternion (Fang convention)...
		// Rotations solved to the ulp (row 0 nudged), by the quaternion array they were solved for...
		public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<double[], float[]> Exact = new System.Runtime.CompilerServices.ConditionalWeakTable<double[], float[]>();
		public static double[] Neg( double[] q ) { double[] r = q.Select( v => -v ).ToArray(); float[] m; if( Exact.TryGetValue( q, out m ) ) Put( r, m ); return r; }
		public static float[] Mtx( double[] q, float[] p ) {
			float[] mx; if( Exact.TryGetValue( q, out mx ) ) { float[] mm = (float[])mx.Clone(); mm[9] = p[0]; mm[10] = p[1]; mm[11] = p[2]; return mm; }
			double n = Math.Sqrt( q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3] );
			double x = q[0] / n, y = q[1] / n, z = q[2] / n, w = q[3] / n;
			float[] m = new float[12];
			m[0] = (float)(1 - 2 * (y * y + z * z)); m[1] = (float)(2 * (x * y + w * z)); m[2] = (float)(2 * (x * z - w * y));
			m[3] = (float)(2 * (x * y - w * z)); m[4] = (float)(1 - 2 * (x * x + z * z)); m[5] = (float)(2 * (y * z + w * x));
			m[6] = (float)(2 * (x * z + w * y)); m[7] = (float)(2 * (y * z - w * x)); m[8] = (float)(1 - 2 * (x * x + y * y));
			m[9] = p[0]; m[10] = p[1]; m[11] = p[2];
			if( Scale != 1.0f ) { double L = ScaleLen; for( int i = 0; i < 9; i++ ) m[i] = (float)((double)m[i] * L); FixScale( m ); }
			return m;
		}
		// The bone's constant scale (pasm measures row 0's length); 1 = unscaled...
		static float _Scale = 1.0f;
		[ThreadStatic] static Dictionary<float, Tuple<double, List<double>>> _SCacheT;
		static Dictionary<float, Tuple<double, List<double>>> _SCache { get { return _SCacheT ?? (_SCacheT = new Dictionary<float, Tuple<double, List<double>>>()); } }
		static void UseS( float s ) { if( _Scale != s ) Scale = s; }
		public static double ScaleLen = 1.0;
		public static List<double> ScaleLens = new List<double>();		// the uniform row length pasm measures as Scale (its sqrt is approximate)
		public static float Scale {
			get { return _Scale; }
			set {
				_Scale = value; ScaleLen = value;
				if( value == 1.0f ) return;
				Tuple<double, List<double>> sc; if( _SCache.TryGetValue( value, out sc ) ) { ScaleLen = sc.Item1; ScaleLens = new List<double>( sc.Item2 ); return; }
				var hits = new List<double>();
				int b0 = Rev30.Bits( (float)((double)value * value * (1 - 3e-3)) ), b1 = Rev30.Bits( (float)((double)value * value * (1 + 3e-3)) );
				for( int b = b0; b <= b1; b++ ) {
					float x = Rev30.FromBits( b );
					if( PasmMath.Sqrt( x ) == value ) hits.Add( x );
				}
				ScaleLens.Clear();
				if( hits.Count > 0 ) {
					ScaleLen = Math.Sqrt( hits[hits.Count / 2] );
					for( int i = 0; i < 9; i++ ) ScaleLens.Add( Math.Sqrt( hits[(int)((hits.Count - 1) * (0.02 + 0.96 * i / 8.0))] ) );
				}
				_SCache[value] = Tuple.Create( ScaleLen, new List<double>( ScaleLens ) );
			}
		}
		// Nudge row 0 until pasm measures its length as Scale exactly...
		public static bool FixScale( float[] m ) {
			if( PasmMath.Mag( m, 0 ) == Scale ) return true;
			var order = Enumerable.Range( 0, 3 ).OrderByDescending( i => Math.Abs( m[i] ) ).ToArray();
			float[] f0 = { m[0], m[1], m[2] };
			foreach( int big in order ) {
				for( int d = 1; d <= 2048; d++ ) foreach( int sd in new[] { d, -d } ) {
					m[big] = Rev30.FromBits( Rev30.Bits( f0[big] ) + sd );
					if( PasmMath.Mag( m, 0 ) == Scale ) return true;
				}
				m[big] = f0[big];
			}
			return false;
		}

		public static double[] Norm( double[] q ) { double n = Math.Sqrt( q.Sum( v => v * v ) ); return q.Select( v => v / n ).ToArray(); }
		public static double DotD( double[] a, double[] b ) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]; }
		public static double[] SlerpD( double[] a, double[] b, double u ) {
			double c = DotD( a, b ); double[] bb = b;
			if( c < 0 ) { c = -c; bb = b.Select( v => -v ).ToArray(); }
			if( c > 0.9999999 ) return Norm( Enumerable.Range( 0, 4 ).Select( i => a[i] * (1 - u) + bb[i] * u ).ToArray() );
			double th = Math.Acos( Math.Min( 1, c ) ), s = Math.Sin( th );
			double k0 = Math.Sin( (1 - u) * th ) / s, k1 = Math.Sin( u * th ) / s;
			return Enumerable.Range( 0, 4 ).Select( i => a[i] * k0 + bb[i] * k1 ).ToArray();
		}
		public static double AngD( double[] a, double[] b ) { return 2 * Math.Acos( Math.Min( 1, Math.Abs( DotD( Norm( a ), Norm( b ) ) ) ) ) * 180 / Math.PI; }
		static double[] D( float[] f ) { return f.Select( v => (double)v ).ToArray(); }

		static float[] Signed( float[] r, int[] K ) {
			double d = 0; for( int i = 0; i < 4; i++ ) d += (double)r[i] * K[i];
			return d < 0 ? r.Select( v => -v ).ToArray() : r;
		}
		static int Miss( float[] r, int[] K ) { int n = 0; for( int i = 0; i < 4; i++ ) n += Math.Abs( CompO( r[i] ) - K[i] ); return n; }

		// A proper rotation whose pasm quaternion lands on the retail key K (1/16384 steps)...
		public static int KeyTries, KeySearches, KeyMisses;
		public static double[] MatchKey( int[] K, double[] qHint ) {
			double[] Kc = K.Select( n => (double)XbAnim.FixedCenter( n, 16384.0f ) ).ToArray();
			double[] q = Norm( qHint ?? Kc );
			if( DotD( q, Kc ) < 0 ) q = Neg( q );
			float[] zero = new float[3];
			for( int it = 0; it < 30; it++ ) {
				KeyTries++;
				float[] r = Signed( PasmMath.BuildQuatT( Mtx( q, zero ) ), K );
				if( Miss( r, K ) == 0 ) return q;
				double[] qn = new double[4];
				for( int i = 0; i < 4; i++ ) qn[i] = q[i] + (Kc[i] - (double)r[i]);
				q = Norm( qn );
			}
			{ float[] ms; double[] qs = Rev30Solve.Solve( K, null, out ms ); if( qs != null ) { Put( qs, ms ); return qs; } }
			// pasm's quaternion is the rotation with one component (the one from rsqrtss) shrunk by
			// rsqrtss's error and the other three grown by it: scan that error, for each component...
			KeySearches++;
			double[] Kn = Norm( Kc );
			for( int c = 0; c < 4; c++ ) {
				if( Math.Abs( Kn[c] ) < 0.2 ) continue;
				for( int st = 0; st <= 4000; st++ ) {
					double e = (st % 2 == 0 ? 1 : -1) * (st / 2) * 1e-6;
					double[] qn = Norm( Enumerable.Range( 0, 4 ).Select( i => i == c ? Kn[i] * (1 + e) : Kn[i] / (1 + e) ).ToArray() );
					KeyTries++;
					if( Miss( Signed( PasmMath.BuildQuatT( Mtx( qn, zero ) ), K ), K ) == 0 ) return qn;
				}
			}
			// Last, small random rotations...
			double[] q0 = q; var rnd = new Random( K[0] * 7919 + K[1] * 31 + K[2] * 7 + K[3] );
			for( int it = 0; it < 20000; it++ ) {
				double sc = (it < 10000 ? 1.0 : 3.0) / 16384.0;
				double[] qn = Norm( Enumerable.Range( 0, 4 ).Select( i => q0[i] + (rnd.NextDouble() * 2 - 1) * sc ).ToArray() );
				KeyTries++;
				if( Miss( Signed( PasmMath.BuildQuatT( Mtx( qn, zero ) ), K ), K ) == 0 ) return qn;
			}
			KeyMisses++;
			return null;
		}

		public class Fr {
			public float t;
			public bool KS, KT, KO;		// a retail key at this frame
			public int iS = -1, iT = -1, iO = -1;
			public double[] q;			// orientation (double unit)
			public float[] p;			// translation
			public float s = 1.0f;		// the frame's scale (pasm's measure of row 0)
		}

		public class Result { public MtxBone Bone; public string Fail; public int OFixes, Dropped, OffGrid; }

		static int FrameFor( int nUnit, bool bLast, List<float> grid, float fTotal, int nBits ) {
			if( bLast ) return grid.Count - 1;
			for( int k = 0; k < grid.Count - 1; k++ ) if( PasmAnim.Unit( grid[k], fTotal, nBits, false ) == nUnit ) return k;
			return -1;
		}

		public static Result BuildBone( XbAnim A, XbAnimBone X, List<float> grid ) {
			Result R = new Result();
			// Scale: only 1.0 supported here...
			if( X.S.Unit.Length != 2 || X.S.Val[1][0] != X.S.Val[0][0] ) {
				// Animated scale: build the rotations unscaled, then give each frame its scale
				// with the rotation's bits (as pasm reads them) unchanged...
				// Pasm's measure of a matrix's scale takes only a coarse set of values, so a frame between two
				// scale keys can rarely land on the exact value pasm would interpolate there.  The game's exporter
				// leaves such frames out (its sources skip frames), so on a miss, try again with this bone's
				// frames cut to the ones where some channel has a retail key...
				Result RF = _BuildScaled( A, X, grid, R );
				if( RF.Fail == null || !RF.Fail.StartsWith( "scale" ) ) return RF;
				var keep = new SortedSet<int> { 0, grid.Count - 1 };
				foreach( var C in new[] { X.S, X.O, X.T } ) for( int k = 0; k < C.Unit.Length; k++ ) {
					int f = FrameFor( C.Unit[k], k == C.Unit.Length - 1, grid, A.TotalSecs, A.TimeBits );
					if( f >= 0 ) keep.Add( f );
				}
				if( keep.Count == grid.Count ) return RF;
				var g2 = keep.Select( f => grid[f] ).ToList();
				Result R2 = _BuildScaled( A, X, g2, new Result() );
				if( R2.Fail != null ) R2.Fail = RF.Fail + "; with key frames only: " + R2.Fail;
				return R2;
			}
			Scale = X.S.Val[0][0];
			try { return _BuildBone( A, X, grid, R ); } finally { Scale = 1.0f; }
		}
		static Result _BuildScaled( XbAnim A, XbAnimBone X, List<float> grid, Result R ) {
			Scale = 1.0f;
			string sWhy; FrameS = FrameScales( A, X, grid, out sWhy );
			if( FrameS == null ) { R.Fail = sWhy; return R; }
			try {
				Result RA = _BuildBone( A, X, grid, R );
				if( RA.Fail != null ) return RA;
				XbAnimBone YS = PasmAnim.CompileBone( RA.Bone, UseCT, UseCO, Tol, A.TimeBits, A.TotalSecs );
				if( !ChanSame( YS.S, X.S ) ) RA.Fail = "scale keys come out " + YS.S.Unit.Length + " (" + string.Join( " ", YS.S.Val.Select( v => v[0] ) ) + ")";
				return RA;
			} finally { FrameS = null; Scale = 1.0f; }
		}
		[ThreadStatic] static float[] FrameS;
		// Each grid frame's scale: retail's key at a keyed frame, else the straight line between keys...
		static float[] FrameScales( XbAnim A, XbAnimBone X, List<float> grid, out string sWhy ) {
			sWhy = null; int n = grid.Count;
			float[] tgt = new float[n]; bool[] keyed = new bool[n];
			for( int k = 0; k < X.S.Unit.Length; k++ ) {
				int f = k == X.S.Unit.Length - 1 ? n - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == X.S.Unit[k] );
				if( f < 0 ) { sWhy = "scale key " + k + " off the grid"; return null; }
				tgt[f] = X.S.Val[k][0]; keyed[f] = true;
			}
			if( !keyed[0] || !keyed[n - 1] ) { sWhy = "scale: first or last frame has no key"; return null; }
			// Between keys a and b, pasm keeps no key at frame k when its scale is the interpolation from
			// its held value L (set at a: the interpolated value there, not the key) to frame k+1's scale.
			// So fill each run backward from b for an L, and iterate L to the value pasm holds at a...
			float fLastPrev = tgt[0], tLastPrev = grid[0];
			for( int a = 0; a < n - 1; ) {
				int b = a + 1; while( !keyed[b] ) b++;
				float L = tgt[a];
				for( int it = 0; it < 60; it++ ) {
					for( int k = b - 1; k > a; k-- ) {
						float sl = (float)(((double)grid[k] - grid[a]) / ((double)grid[k + 1] - grid[a]));
						tgt[k] = SClamp1( (float)((double)L * (1.0 - sl) + (double)tgt[k + 1] * sl) );
					}
					if( a == 0 ) break;
					float slA = (float)(((double)grid[a] - tLastPrev) / ((double)grid[a + 1] - tLastPrev));
					float L2 = SClamp1( (float)((double)fLastPrev * (1.0 - slA) + (double)tgt[a + 1] * slA) );
					if( L2 == L ) break;
					L = L2;
				}
				fLastPrev = L; tLastPrev = grid[a];
				a = b;
			}
			for( int f = 0; f < n; f++ ) {
				if( tgt[f] > 0.99f && tgt[f] < 1.01f ) tgt[f] = 1.0f;
				if( !(tgt[f] > 1e-3f) ) { sWhy = "scale " + tgt[f] + " at frame " + f + " (a flattened matrix, not a rotation)"; return null; }
			}
			return tgt;
		}
		static float SClamp1( float f ) { return (f > 0.99f && f < 1.01f) ? 1.0f : f; }
		static bool ChanSame( AnimChannel a, AnimChannel b ) {
			if( a.Unit.Length != b.Unit.Length || !a.Unit.SequenceEqual( b.Unit ) ) return false;
			for( int k = 0; k < a.Unit.Length; k++ ) {
				if( a.Fixed != null || b.Fixed != null ) { if( a.Fixed == null || b.Fixed == null || !a.Fixed[k].SequenceEqual( b.Fixed[k] ) ) return false; }
				else if( !a.Val[k].Select( Rev30.Bits ).SequenceEqual( b.Val[k].Select( Rev30.Bits ) ) ) return false;
			}
			return true;
		}
		static Result _BuildBone( XbAnim A, XbAnimBone X, List<float> grid, Result R ) {
			float fTotal = A.TotalSecs; int nBits = A.TimeBits;
			float sConst = Scale;
			List<Fr> F = grid.Select( (t, j) => new Fr { t = t, s = FrameS != null ? FrameS[j] : sConst } ).ToList();
			foreach( var ch in new[] { 'T', 'O' } ) {
				AnimChannel C = ch == 'T' ? X.T : X.O;
				for( int k = 0; k < C.Unit.Length; k++ ) {
					int f = FrameFor( C.Unit[k], k == C.Unit.Length - 1, grid, fTotal, nBits );
					if( f < 0 ) { R.Fail = ch + " key " + k + " unit " + C.Unit[k] + " off the grid"; R.OffGrid++; return R; }
					if( ch == 'T' ) { F[f].KT = true; F[f].iT = k; } else { F[f].KO = true; F[f].iO = k; }
				}
			}
			UseCO = A.CompO; UseCT = A.CompT;
			// Orientations: key by key, each a rotation inside its retail step chosen so pasm's key test
			// at the frame before it comes out as retail's; between keys, the slerp, moved where needed...
			string sOFail = BuildO( F, X, nBits, fTotal );
			if( sOFail != null ) { R.Fail = sOFail; return R; }
			{ string sT = UseCT ? Rev30T.Build( F, X ) : Rev30T.BuildU( F, X ); if( sT != null ) { R.Fail = sT; return R; } }
			float fTol = Tol;
			// Compile and fix the orientation path where pasm's keys come out elsewhere...
			for( int pass = 0; pass < 4 * F.Count + 10; pass++ ) {
				MtxBone Bone = ToBone( X.Name, F );
				XbAnimBone Y = PasmAnim.CompileBone( Bone, UseCT, UseCO, fTol, nBits, fTotal );
				R.Bone = Bone;
				string sT, sO; int fT = DiffFrame( Y.T, X.T, F, 'T', out sT ), fO = DiffFrame( Y.O, X.O, F, 'O', out sO );
				if( sT == null && sO == null ) { R.Fail = null; return R; }
				if( fT <= fO ) { R.Fail = "T " + sT + " at frame " + fT; return R; }
				int k = fO;
				if( k < 0 || k + 1 >= F.Count ) { R.Fail = "O " + sO + " (frame " + k + ")"; return R; }
				bool bWantKey = F[k].KO;
				if( F[k + 1].KO ) { R.Fail = "O " + sO + " (next frame is a key)"; return R; }
				if( k == 0 ) { R.Fail = "O " + sO + " (frame 0)"; return R; }
				int L = k - 1; while( L > 0 && !F[L].KO ) L--;		// pasm's last key (all before k agree)
				// Move frame k+1 along the arc from key L: out for a key, in for none...
				double[] qL = F[L].q, qN = F[k + 1].q;
				double ang = AngD( qL, qN );
				double[] dir = qN;
				if( ang < 1e-6 ) { int P = L - 1; while( P >= 0 && !F[P].KO ) P--; if( P < 0 ) { R.Fail = "O " + sO + " (no direction)"; return R; } dir = SlerpD( F[P].q, qL, 2.0 ); ang = AngD( qL, dir ); }
				bool bOk = false;
				for( int st = 1; st <= 400 && !bOk; st++ ) {
					double f = bWantKey ? 1.0 + st * 0.01 : 1.0 - st * 0.0025;
					if( f <= 0 ) break;
					double[] qTry = SlerpD( qL, dir, f * (dir == qN ? 1.0 : 1.0) );
					F[k + 1].q = qTry;
					XbAnimBone Y2 = PasmAnim.CompileBone( ToBone( X.Name, F ), UseCT, UseCO, fTol, nBits, fTotal );
					string s2; int f2 = DiffFrame( Y2.O, X.O, F, 'O', out s2 );
					if( f2 > k ) bOk = true;
				}
				if( !bOk ) { R.Fail = "O " + sO + " (frame " + (k + 1) + " can't be moved to fix it)"; return R; }
				R.OFixes++;
			}
			R.Fail = "too many fixes";
			return R;
		}

		public static float Thr = -1.0f, Tol = 0.9995f;
		public static bool UseCO = true, UseCT = true;
		// Uncompressed key: the matrix unpasm solves for retail's exact floats (a rotation to the last bits)...
		static List<double[]> UCands( float[] Kv, double[] hint ) {
			var L = new List<double[]>();
			foreach( float sg in new[] { 1.0f, -1.0f } ) {
				float[] Kt = Kv.Select( v => v * sg ).ToArray();
				bool bExact; float[] m = PasmAnim.OrientMatrix( Kt, null, Scale, out bExact );
				float[] mm = new float[12];
				if( m != null ) Array.Copy( m, mm, Math.Min( 12, m.Length ) );
				if( m == null || RotDev( mm ) > 3e-7 || !SameBits( PasmMath.BuildQuatT( mm ), Kt ) ) {
					string sWhyU; float[] mx = Rev30U.Solve( Kt, out sWhyU );
					if( mx == null ) continue;
					mm = mx;
				}
				float[] r = PasmMath.BuildQuatT( mm );
				if( !Enumerable.Range( 0, 4 ).All( i => r[i] == Kv[i] || r[i] == -Kv[i] ) ) continue;
				if( !(Enumerable.Range( 0, 4 ).All( i => r[i] == Kv[i] ) || Enumerable.Range( 0, 4 ).All( i => r[i] == -Kv[i] )) ) continue;
				double[] q = Norm( D( r ) );
				Put( q, mm );
				if( hint != null && DotD( q, hint ) < 0 ) q = Neg( q );
				L.Add( q );
				break;
			}
			return L;
		}
		// Matrix rotation error: row-length spread and normalized row dots...
		public static double RotDev( float[] m ) {
			double[] ln = new double[3];
			for( int r = 0; r < 3; r++ ) ln[r] = Math.Sqrt( (double)m[r * 3] * m[r * 3] + (double)m[r * 3 + 1] * m[r * 3 + 1] + (double)m[r * 3 + 2] * m[r * 3 + 2] );
			double s = (ln[0] + ln[1] + ln[2]) / 3, dev = ln.Max() / ln.Min() - 1;
			foreach( int[] pr in new[] { new[] { 0, 1 }, new[] { 0, 2 }, new[] { 1, 2 } } ) {
				double d = (double)m[pr[0] * 3] * m[pr[1] * 3] + (double)m[pr[0] * 3 + 1] * m[pr[1] * 3 + 1] + (double)m[pr[0] * 3 + 2] * m[pr[1] * 3 + 2];
				dev = Math.Max( dev, Math.Abs( d ) / (s * s) );
			}
			return dev;
		}
		static long UCost( float[] r, float[] K ) {
			long c = 0;
			for( int i = 0; i < 4; i++ ) {
				int a = Rev30.Bits( r[i] ), b = Rev30.Bits( K[i] );
				if( (a < 0) != (b < 0) && r[i] != K[i] ) c += 1L << 30; else c += Math.Abs( (long)(a & 0x7fffffff) - (b & 0x7fffffff) );
			}
			return c;
		}
		// A true rotation (with the bone's scale) whose quaternion, as pasm reads it, has exactly K's bits...
		public static int UTries = 400;
		static float[] UExactMtx( float[] K ) {
			double[] k = Norm( D( K ) );
			var rnd = new Random( K.Aggregate( 17, ( h, v ) => h * 31 + Rev30.Bits( v ) ) );
			int[] steps = { 1, -1, 2, -2, 3, -3, 5, -5 };
			for( int t = 0; t < UTries; t++ ) {
				double sc = t == 0 ? 0 : 3e-8 * (1 + t / 25.0);
				double[] q = Norm( k.Select( v => v + (rnd.NextDouble() * 2 - 1) * sc ).ToArray() );
				float[] m = MtxRaw( q );
				if( Scale != 1.0f && PasmMath.Mag( m, 0 ) != Scale ) continue;
				long c = UCost( PasmMath.BuildQuatT( m ), K );
				for( int it = 0; it < 300 && c > 0; it++ ) {
					long cBest = c; int iBest = -1, dBest = 0;
					for( int i = 0; i < 9; i++ ) foreach( int d in steps ) {
						float o = m[i];
						m[i] = Rev30.FromBits( Rev30.Bits( o ) + d );
						if( (i >= 3 || Scale == 1.0f || PasmMath.Mag( m, 0 ) == Scale) && RotDev( m ) <= 3e-7 ) {
							long cc = UCost( PasmMath.BuildQuatT( m ), K );
							if( cc < cBest || (cc == cBest && cc < c + 1 && iBest < 0 && rnd.Next( 6 ) == 0) ) { cBest = cc; iBest = i; dBest = d; }
						}
						m[i] = o;
					}
					if( iBest < 0 ) break;
					m[iBest] = Rev30.FromBits( Rev30.Bits( m[iBest] ) + dBest );
					c = cBest;
				}
				if( c == 0 ) return m;
			}
			return null;
		}
		static float[] MtxRaw( double[] q ) {
			double x = q[0], y = q[1], z = q[2], w = q[3];
			float[] m = new float[12];
			m[0] = (float)(1 - 2 * (y * y + z * z)); m[1] = (float)(2 * (x * y + w * z)); m[2] = (float)(2 * (x * z - w * y));
			m[3] = (float)(2 * (x * y - w * z)); m[4] = (float)(1 - 2 * (x * x + z * z)); m[5] = (float)(2 * (y * z + w * x));
			m[6] = (float)(2 * (x * z + w * y)); m[7] = (float)(2 * (y * z - w * x)); m[8] = (float)(1 - 2 * (x * x + y * y));
			if( Scale != 1.0f ) { double L = ScaleLen; for( int i = 0; i < 9; i++ ) m[i] = (float)((double)m[i] * L); FixScale( m ); }
			return m;
		}
		static bool SameBits( float[] a, float[] b ) { return Enumerable.Range( 0, 4 ).All( i => Rev30.Bits( a[i] ) == Rev30.Bits( b[i] ) ); }
		public static void SetThr( float t ) { Thr = t; Tol = PasmAnim.Tolerance( new PasmAnimOptions { Threshold = t } ); }
		public static int Backtracks;

		// pasm's orientation test at frame k: last stored qL (as pasm holds it), frame k+1's raw quaternion...
		static bool TestO( float[] qL, float tL, float tK, float tN, float[] rN ) {
			float s = (float)(((double)tK - tL) / ((double)tN - tL));
			return PasmAnim.SigO( qL, PasmMath.SlerpA( s, qL, rN ), UseCO, Tol );
		}
		static float[] Raw( double[] q ) { return PasmMath.BuildQuatT( Mtx( q, new float[3] ) ); }
		static float[] Flip( float[] r, float[] qPrev ) { return qPrev != null && PasmMath.Dot( r, qPrev ) < 0.0 ? r.Select( v => -v ).ToArray() : r; }

		// Rotations inside key K's step, the first the one MatchKey finds...
		static List<double[]> Cands( int[] K, double[] qHint, int nWant ) {
			List<double[]> L = new List<double[]>();
			double[] q0 = MatchKey( K, qHint );
			if( q0 == null ) {
				var T = Rev30Tie.Solve( K, Rev30Solve.NoFlip, nWant );
				if( qHint != null ) T = T.Select( q => DotD( q, qHint ) < 0 ? Neg( q ) : q ).ToList();
				return T;
			}
			L.Add( q0 );
			var rnd = new Random( K[0] * 7919 + K[1] * 31 + K[2] * 7 + K[3] );
			for( int it = 0; it < nWant * 3 && L.Count < nWant / 2; it++ ) {
				float[] ms; double[] qs = Rev30Solve.Solve( K, rnd, out ms );
				if( qs != null ) { Put( qs, ms ); if( DotD( qs, q0 ) < 0 ) qs = Neg( qs ); L.Add( qs ); }
			}
			for( int it = 0; it < nWant * 40 && L.Count < nWant; it++ ) {
				double sc = 0.7 / 16384.0;
				double[] qn = Norm( Enumerable.Range( 0, 4 ).Select( i => q0[i] + (rnd.NextDouble() * 2 - 1) * sc ).ToArray() );
				if( Miss( Signed( Raw( qn ), K ), K ) == 0 ) L.Add( qn );
			}
			return L;
		}

		static string BuildO( List<Fr> F, XbAnimBone X, int nBits, float fTotal ) {
			int n = F.Count;
			List<int> keys = Enumerable.Range( 0, n ).Where( j => F[j].KO ).ToList();
			var cand = new List<double[]>[keys.Count];
			int[] choice = new int[keys.Count];
			float[][] stored = new float[n][];		// pasm's stored quaternion at key frames
			int nBack = 0;
			int i = 0;
			UseS( F[0].s );
			if( !UseCO ) cand[0] = UCands( X.O.Val[0], null ).Where( q => SameBits( Raw( q ), X.O.Val[0] ) ).ToList();
			else {
			Rev30Solve.NoFlip = true;
			try {
				int[] K0 = X.O.Fixed[0];
				cand[0] = Cands( K0, null, 24 ).Where( q => Miss( Raw( q ), K0 ) == 0 ).ToList();
				var rnd0 = new Random( 99 );
				for( int it = 0; it < 200 && cand[0].Count < 12; it++ ) {
					float[] ms; double[] qs = Rev30Solve.Solve( K0, it == 0 ? null : rnd0, out ms );
					if( qs != null ) { Put( qs, ms ); if( Miss( Raw( qs ), K0 ) == 0 ) cand[0].Add( qs ); }
				}
			} finally { Rev30Solve.NoFlip = false; }
			}
			if( cand[0].Count == 0 ) return "O key 0 not reachable by a rotation";
			while( i < keys.Count ) {
				int b = keys[i];
				if( i == 0 ) {
					UseS( F[0].s );
					F[0].q = cand[0][choice[0]]; stored[0] = Raw( F[0].q );
					i++; continue;
				}
				int a = keys[i - 1];
				if( cand[i] == null ) {
					UseS( F[b].s );
					cand[i] = UseCO ? Cands( X.O.Fixed[F[b].iO], F[a].q, 24 ) : UCands( X.O.Val[F[b].iO], F[a].q );
					if( cand[i].Count == 0 ) return "O key " + F[b].iO + " not reachable by a rotation";
				}
				// The frames between a and b, each set so that the test at the frame before it is right...
				double[] qBc = UseCO ? Norm( X.O.Fixed[F[b].iO].Select( v => (double)XbAnim.FixedCenter( v, 16384.0f ) ).ToArray() ) : Norm( D( X.O.Val[F[b].iO] ) );
				if( DotD( qBc, F[a].q ) < 0 ) qBc = qBc.Select( v => -v ).ToArray();
				string sSegFail = null;
				for( int j = a + 1; j < b && sSegFail == null; j++ ) {
					double u = ((double)F[j].t - F[a].t) / ((double)F[b].t - F[a].t);
					double[] qNat = SlerpD( F[a].q, qBc, u );
					int k = j - 1;
					UseS( F[j].s );
					if( k == 0 ) { F[j].q = qNat; continue; }
					bool bNeed = k == a;		// the frame before j: a key only at a
					int Lk = k == a ? PrevKey( F, a ) : a;
					float[] qL = stored[Lk];
					double[] qLd = D( qL );
					double[] qPick = null;
					for( int st = 0; st <= 600 && qPick == null; st++ ) {
						double f = st == 0 ? 1.0 : bNeed ? 1.0 + st * 0.01 : 1.0 - st * 0.00166;
						double[] qTry = st == 0 ? qNat : SlerpD( qLd, qNat, f );
						if( AngD( qLd, qNat ) < 1e-7 && st > 0 ) break;
						if( TestO( qL, F[Lk].t, F[k].t, F[j].t, Raw( qTry ) ) == bNeed ) qPick = qTry;
					}
					if( qPick == null ) {
						// off the arc: nearby rotations, nearest first...
						var rr = new Random( j * 7919 + b );
						for( int it = 0; it < 3000 && qPick == null; it++ ) {
							double r = 2e-6 * Math.Pow( 1.004, it );
							double[] qTry = Norm( Enumerable.Range( 0, 4 ).Select( c => qNat[c] + (rr.NextDouble() * 2 - 1) * r ).ToArray() );
							if( TestO( qL, F[Lk].t, F[k].t, F[j].t, Raw( qTry ) ) == bNeed ) qPick = qTry;
						}
					}
					if( qPick == null ) sSegFail = "frame " + j;
					F[j].q = qPick ?? qNat;
				}
				// Key b: a candidate for which the test at b-1 is right...
				bool bFound = false;
				if( sSegFail == null ) {
					int k = b - 1;
					UseS( F[b].s );
					for( ; choice[i] < cand[i].Count; choice[i]++ ) {
						double[] q = cand[i][choice[i]];
						if( DotD( q, F[a].q ) < 0 ) q = Neg( q );
						if( k > 0 ) {
							bool bNeed = k == a;
							int Lk = k == a ? PrevKey( F, a ) : a;
							if( TestO( stored[Lk], F[Lk].t, F[k].t, F[b].t, Raw( q ) ) != bNeed ) continue;
						}
						F[b].q = q;
						stored[b] = Flip( Raw( q ), stored[a] );
						bFound = true;
						break;
					}
				}
				if( bFound ) { i++; continue; }
				// Back up a key...
				if( ++nBack > 4000 ) return "O key " + F[b].iO + " (frame " + b + "): no rotation fits (" + (sSegFail ?? "key") + ")";
				choice[i] = 0;
				i--;
				choice[i]++;
				Backtracks++;
				if( i == 0 && choice[0] >= cand[0].Count ) return "O key " + F[b].iO + " (frame " + b + "): no rotation fits, back to the start";
				while( i > 0 && choice[i] >= cand[i].Count ) { choice[i] = 0; i--; choice[i]++; }
				if( choice[i] >= cand[i].Count ) return "O key " + F[b].iO + " (frame " + b + "): no rotation fits, back to the start";
			}
			return null;
		}
		static int PrevKey( List<Fr> F, int a ) { int p = a - 1; while( p > 0 && !F[p].KO ) p--; return p; }

		static MtxBone ToBone( string sName, List<Fr> F ) {
			MtxBone B = new MtxBone { Name = sName };
			float s0 = Scale;
			foreach( Fr f in F ) { UseS( f.s ); B.Frames.Add( new MtxFrame { Secs = f.t, M = Mtx( f.q, f.p ) } ); }
			UseS( s0 );
			return B;
		}

		// The first frame where pasm's channel and retail's part (int.MaxValue: none)...
		static int DiffFrame( AnimChannel A, AnimChannel B, List<Fr> F, char ch, out string s ) {
			int n = Math.Min( A.Unit.Length, B.Unit.Length );
			for( int k = 0; k < n; k++ ) {
				int fa = F.FindIndex( fr => fr.t == A.Secs[k] ), fb = F.FindIndex( fr => (ch == 'T' ? fr.iT : fr.iO) == k );
				if( fa != fb ) { s = "key " + k + " at frame " + fa + "/" + fb; return Math.Min( fa, fb ); }
				for( int j = 0; j < A.Val[k].Length; j++ ) if( A.Fixed != null && B.Fixed != null ? A.Fixed[k][j] != B.Fixed[k][j] : Rev30.Bits( A.Val[k][j] ) != Rev30.Bits( B.Val[k][j] ) ) { s = "key " + k + " value"; return fa; }
			}
			if( A.Unit.Length != B.Unit.Length ) {
				s = "keys " + A.Unit.Length + "/" + B.Unit.Length;
				return A.Unit.Length > n ? F.FindIndex( fr => fr.t == A.Secs[n] ) : F.FindIndex( fr => (ch == 'T' ? fr.iT : fr.iO) == n );
			}
			s = null; return int.MaxValue;
		}

		public static List<float> Grid( float fTotal ) {
			List<float> g = new List<float>();
			for( int k = 0; GridSecs( k ) < fTotal; k++ ) g.Add( GridSecs( k ) );
			g.Add( fTotal );
			return g;
		}

		public static int Effort = 1;		// -effort <n>: n times the search rounds, drop sets and time caps
		static Result BuildFull( XbAnim A, XbAnimBone X, List<float> grid ) {
			// An O key that no frame path reaches: drop frames before it (the exporter skipped unchanged
			// frames the same way), segment by segment...
			var sw = System.Diagnostics.Stopwatch.StartNew();
			var Keep = new HashSet<int>();		// grid frames that hold a T or O key
			foreach( var C in new[] { X.T, X.O, X.S } ) for( int k = 0; k < C.Unit.Length; k++ ) {
				int f = k == C.Unit.Length - 1 ? grid.Count - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == C.Unit[k] );
				if( f >= 0 ) Keep.Add( f );
			}
			var Drop = new HashSet<int>();
			Func<HashSet<int>, Result> TryDrop = D => Try( A, X, grid.Where( (t, k) => !D.Contains( k ) ).ToList() );
			Func<Result, int> KeyOf = r => {
				var m = r.Fail == null ? null : System.Text.RegularExpressions.Regex.Match( r.Fail, @"^O key (\d+) \(frame" );
				return r.Fail == null ? int.MaxValue : m.Success ? int.Parse( m.Groups[1].Value ) : -1;
			};
			Result R = TryDrop( Drop );
			for( int round = 0; round < 40 * Effort && R.Fail != null && sw.ElapsedMilliseconds < 40000L * Effort; round++ ) {
				int nKey = KeyOf( R );
				if( nKey < 0 ) break;
				int b = X.O.Unit.Length - 1 == nKey ? grid.Count - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == X.O.Unit[nKey] );
				int a = nKey > 0 ? grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == X.O.Unit[nKey - 1] ) : 0;
				if( a < 0 || b < 0 ) break;
				var Free = Enumerable.Range( a + 1, Math.Max( 0, b - a - 1 ) ).Where( k => !Keep.Contains( k ) && !Drop.Contains( k ) ).ToList();
				if( Free.Count == 0 ) break;
				// candidate drop sets: all of them, then runs ending before b, then runs starting after a...
				// (a held pose: the first changed frame kept, the unchanged ones after it skipped)
				var Sets = new List<List<int>> { Free };
				for( int n = 1; n < Free.Count && Sets.Count < 24 * Effort; n++ ) { Sets.Add( Free.Skip( Free.Count - n ).ToList() ); Sets.Add( Free.Take( n ).ToList() ); }
				for( int m = 1; m <= 3 * Effort && m < Free.Count - 12; m++ ) { Sets.Add( Free.Skip( m ).ToList() ); Sets.Add( Free.Take( Free.Count - m ).ToList() ); }
				Result RBest = null; HashSet<int> DBest = null;
				foreach( var S in Sets ) {
					if( sw.ElapsedMilliseconds > 40000L * Effort ) break;
					var D = new HashSet<int>( Drop ); D.UnionWith( S );
					Result R2 = TryDrop( D );
					if( KeyOf( R2 ) > nKey && (RBest == null || KeyOf( R2 ) > KeyOf( RBest )) ) { RBest = R2; DBest = D; if( R2.Fail == null ) break; }
				}
				if( RBest == null ) break;
				R = RBest; Drop = DBest; R.Dropped = Drop.Count;
			}
			return R;
		}
		static readonly float[] _Thrs = { -1.0f, 0.0f, 0.5f, 0.25f, 1.0f, 1.5f, 2.0f, 3.0f, 5.0f };
		// All bones at the first threshold (.aid) for which every bone builds, else at the one that builds most...
		static Dictionary<XbAnimBone, Result> BuildAnim( XbAnim A, List<float> grid, out float fThr ) {
			Dictionary<XbAnimBone, Result> Best = null; float fBest = -1.0f; int nBest = -1;
			var sw = System.Diagnostics.Stopwatch.StartNew();
			var envT = Environment.GetEnvironmentVariable( "R30THR" );
			foreach( float t in envT != null ? new[] { float.Parse( envT, System.Globalization.CultureInfo.InvariantCulture ) } : _Thrs ) {
				SetThr( t );
				var Res = new Dictionary<XbAnimBone, Result>();
				if( Best != null ) {
					// the bones that failed at the best threshold so far, first: skip a threshold that doesn't fix them
					var Bad = A.Bones.Where( b => Best[b].Fail != null ).ToList();
					bool bAny = false;
					foreach( var X in Bad.Take( 3 ) ) { Res[X] = BuildFull( A, X, grid ); if( Res[X].Fail == null ) { bAny = true; break; } }
					if( !bAny ) continue;
				}
				foreach( var X in A.Bones ) if( !Res.ContainsKey( X ) ) Res[X] = BuildFull( A, X, grid );
				int n = Res.Values.Count( r => r.Fail == null );
				if( n > nBest ) { nBest = n; Best = Res; fBest = t; }
				if( n == A.Bones.Count || sw.ElapsedMilliseconds > 240000L * Effort ) break;
				// a failure a threshold can't change (translations, scale, uncompressed): stop
				if( Res.Values.Where( r => r.Fail != null ).All( r => !r.Fail.StartsWith( "O " ) ) ) break;
			}
			SetThr( -1.0f );
			fThr = fBest;
			return Best;
		}
		static Result Try( XbAnim A, XbAnimBone X, List<float> grid ) {
			try { return BuildBone( A, X, grid ); } catch( Exception ex ) { return new Result { Fail = "exception " + ex.StackTrace.Replace( "\n", " | " ) }; }
		}
		// mtx30 <mst> [names] [-out dir] [-v]
		public static int Run( string[] asArgs ) {
			Verbose = asArgs.Contains( "-v" );
			string sOut = null;
			int iOut = Array.IndexOf( asArgs, "-out" ); if( iOut > 0 ) sOut = asArgs[iOut + 1];
			int iEffort = Array.IndexOf( asArgs, "-effort" ); if( iEffort > 0 ) Effort = Math.Max( 1, int.Parse( asArgs[iEffort + 1] ) );
			List<string> Names = asArgs.Skip( 2 ).Where( (x, i) => !x.StartsWith( "-" ) && i + 2 != iOut + 1 && i + 2 != iEffort + 1 ).ToList();
			int nAnims = 0, nSame = 0, nBones = 0, nBonesOk = 0;
			var Why = new Dictionary<string, int>();
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry E in Master.Entries.Where( e => e.Ext == "mtx" ) ) {
					if( Names.Count > 0 && !Names.Any( n => string.Equals( n, E.Base, StringComparison.OrdinalIgnoreCase ) ) ) continue;
					XbAnim A = XbAnim.Read( Master.Read( E ) );
					nAnims++;
					List<float> grid = Grid( A.TotalSecs );
					MtxFile Mtx = new MtxFile();
					string sFirst = null; int nOk = 0;
					float fThr; var Res = BuildAnim( A, grid, out fThr );
					foreach( XbAnimBone X in A.Bones ) {
						Result R = Res[X];
						nBones++;
						if( R.Fail == null ) { nOk++; nBonesOk++; } else {
							string w = R.Fail.Split( ' ' )[0] + " " + System.Text.RegularExpressions.Regex.Replace( R.Fail, @"[-\d.]+", "#" ).Substring( Math.Min( 2, R.Fail.Length ) );
							int c; Why[w] = Why.TryGetValue( w, out c ) ? c + 1 : 1;
							if( sFirst == null ) sFirst = X.Name + ": " + R.Fail;
							if( Verbose ) Console.WriteLine( "   {0}: {1}", X.Name, R.Fail );
						}
						if( R.Bone != null ) Mtx.Bones.Add( R.Bone );
					}
					string sDiff = sFirst;
					if( sDiff == null ) {
						string sErr; XbAnim Y = PasmAnim.Compile( Mtx, new PasmAnimOptions { CompressAnim = A.CompO, CompressTime = A.TimeBits != 32, Threshold = fThr }, out sErr );
						sDiff = Y == null ? sErr : PasmAnim.Differs( Y, A );
						if( sDiff != null ) { string w = "anim " + System.Text.RegularExpressions.Regex.Replace( sDiff.Split( ':' ).Last(), @"[-\d.]+", "#" ); int c; Why[w] = Why.TryGetValue( w, out c ) ? c + 1 : 1; }
					}
					if( sDiff == null ) nSame++;
					if( Verbose || Names.Count > 0 ) Console.WriteLine( "{0}: {1} ({2}/{3} bones, total {4:R}, {5}-bit time{6})", E.Base, sDiff ?? "SAME", nOk, A.Bones.Count, A.TotalSecs, A.TimeBits, fThr >= 0 ? ", threshold " + fThr : "" );
					if( sOut != null && Mtx.Bones.Count > 0 ) {
						Directory.CreateDirectory( sOut ); File.WriteAllBytes( Path.Combine( sOut, E.Base + ".mtx" ), Mtx.Write() );
						var aid = new List<string>();
						if( !A.CompO ) aid.Add( "anim_compress=0" );
						if( A.TimeBits == 32 ) aid.Add( "time_compress=0" );
						if( fThr >= 0 ) aid.Add( "threshold=" + fThr.ToString( System.Globalization.CultureInfo.InvariantCulture ) );
						string sAid = Path.Combine( sOut, E.Base + ".aid" );
						if( aid.Count > 0 ) File.WriteAllText( sAid, string.Join( "\r\n", aid ) + "\r\n" ); else if( File.Exists( sAid ) ) File.Delete( sAid );
					}
				}
			}
			Console.WriteLine( "{0} of {1} animations compile back to retail; bones {2} of {3}; key searches {4}, misses {5}", nSame, nAnims, nBonesOk, nBones, KeySearches, KeyMisses );
			foreach( var kv in Why.OrderByDescending( kv => kv.Value ) ) Console.WriteLine( "  {0,5}  {1}", kv.Value, kv.Key );
			return 0;
		}
	}
}
