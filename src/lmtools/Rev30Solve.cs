using System; using System.Collections.Generic; using System.Linq;
namespace Unpasm { static class Rev30Solve {
	// The cell of a compressed value n (fractions of 1), a hair inside...
	static void Cell( int n, out double lo, out double hi ) {
		const double h = 0.002;
		if( n > 0 ) { lo = n - 0.5 + h; hi = n + 0.5 - h; }
		else if( n < 0 ) { lo = n - 1.5 + h; hi = n - 0.5 - h; }
		else { lo = -1.5 + h; hi = 0.5 - h; }
		lo /= 16384.0; hi /= 16384.0;
	}
	// A rotation whose pasm quaternion is K, solved through pasm's own branch math; rnd: a random
	// solution among the many (null: the middle one)...
	static float _Next( float f, int n ) { int b = Rev30.Bits( f ); return Rev30.FromBits( b + n ); }
	public static float G( float fMag2 ) { return PasmMath.Inv( PasmMath.Sqrt( fMag2 ) ); }
	static readonly float[] _Mag2s = { _Next( 1.0f, -2 ), _Next( 1.0f, -1 ), 1.0f, _Next( 1.0f, 1 ), _Next( 1.0f, 2 ) };
	// The row-0 length class (pasm's 1 / |row 0|) of a matrix, set by nudging row 0's largest entry an ulp at a time...
	static bool _SetG( float[] m, float g ) {
		if( Rev30.Scale != 1.0f ) return Rev30.FixScale( m );
		int big = Enumerable.Range( 0, 3 ).OrderByDescending( i => Math.Abs( m[i] ) ).First();
		float f0 = m[big];
		for( int d = 0; d <= 4; d++ ) foreach( int sd in new[] { d, -d } ) {
			m[big] = _Next( f0, sd );
			if( PasmMath.Inv( PasmMath.Mag( m, 0 ) ) == g ) return true;
		}
		m[big] = f0; return false;
	}
	class _Scan { public List<double> qc = new List<double>(), S = new List<double>(); public float g; public int c; public double[] lo, hi; public double L = 1.0; public float M2 = 1.0f; }
	[ThreadStatic] static Dictionary<string, List<_Scan>> _Cache;
	static List<_Scan> _Scans( int[] K ) {
		if( _Cache == null ) _Cache = new Dictionary<string, List<_Scan>>();
		string key = string.Join( ",", K ) + "|" + Rev30.Scale.ToString( "R" );
		List<_Scan> hit; if( _Cache.TryGetValue( key, out hit ) ) return hit;
		var L = new List<_Scan>();
		var order = Enumerable.Range( 0, 4 ).OrderByDescending( i => Math.Abs( K[i] ) ).ToList();
		var gs = Rev30.Scale == 1.0f ? _Mag2s.Select( G ).Distinct().ToList() : Rev30.ScaleLens.Select( fLen => (float)(fLen * PasmMath.Inv( Rev30.Scale )) ).Distinct().ToList();
		_ScanAll( K, order, gs.Select( g => Tuple.Create( g, 1.0, 1.0f ) ).ToList(), L, 5e-7 );
		// None at row length 1: a rotation with a uniform scale pasm reads as 1 (its 0.99..1.01 window), smallest first...
		if( L.Count == 0 && Rev30.Scale == 1.0f && WideScale ) {
			var ws = new List<Tuple<float, double, float>>();
			for( int i = 1; i <= 950; i++ ) foreach( int sg in new[] { 1, -1 } ) {
				double Lw = 1.0 + sg * i * 1e-5; float M2 = (float)(Lw * Lw);
				ws.Add( Tuple.Create( (float)(Lw * PasmMath.Inv( PasmMath.Sqrt( M2 ) )), Lw, M2 ) );
			}
			_ScanAll( K, order, ws, L, 2e-6 );
		}
		if( _Cache.Count > 100000 ) _Cache.Clear();
		_Cache[key] = L;
		return L;
	}
	public static bool WideScale = Environment.GetEnvironmentVariable( "R30NOWIDE" ) == null;
	static void _ScanAll( int[] K, List<int> order, List<Tuple<float, double, float>> gs, List<_Scan> L, double dq ) {
		foreach( int c in order ) {
			if( Math.Abs( K[c] ) < 16384 * 0.25 ) continue;
			double sgn = K[c] > 0 ? 1 : -1;
			double[] lo = new double[4], hi = new double[4];
			for( int i = 0; i < 4; i++ ) {
				double l, h; Cell( K[i], out l, out h );
				if( sgn > 0 ) { lo[i] = l; hi[i] = h; } else { lo[i] = -h; hi[i] = -l; }
			}
			double Smin = 0, Smax = 0;
			for( int i = 0; i < 4; i++ ) {
				if( i == c ) continue;
				double a2 = lo[i] * lo[i], b2 = hi[i] * hi[i];
				Smax += Math.Max( a2, b2 );
				Smin += lo[i] <= 0 && hi[i] >= 0 ? 0 : Math.Min( a2, b2 );
			}
			foreach( var gt in gs ) {
				float g = gt.Item1;
				_Scan Sc = new _Scan { g = g, c = c, lo = lo, hi = hi, L = gt.Item2, M2 = gt.Item3 };
				double from = lo[c] * (1 - 2e-3), to = Math.Min( 1.0, hi[c] * (1 + 2e-3) );
				for( double qc = from; qc <= to; qc += dq ) {
					float v = (float)(1.0 + g * (4.0 * qc * qc - 1.0));
					float fS = (float)(0.5 * PasmMath.InvSqrt( v ));
					float oc = PasmMath.Div( 0.25f, fS );
					if( oc < lo[c] || oc > hi[c] ) continue;
					double gf = (double)g * fS;
					double S = (1 - qc * qc) * 16.0 * gf * gf * qc * qc;
					if( S < Smin || S > Smax ) continue;
					Sc.qc.Add( qc ); Sc.S.Add( S );
				}
				// ...and solved from S directly (near qc = 1 a step in qc skips S's whole window)...
				for( int si = 0; si < 64; si++ ) {
					double St = Smin + (Smax - Smin) * (si + 0.5) / 64.0;
					double qc = Math.Min( 1.0, (lo[c] + hi[c]) / 2 );
					for( int it = 0; it < 12; it++ ) {
						float v0 = (float)(1.0 + g * (4.0 * qc * qc - 1.0));
						double gf0 = (double)g * (float)(0.5 * PasmMath.InvSqrt( v0 ));
						double q2 = 1.0 - St / (16.0 * gf0 * gf0 * qc * qc);
						if( q2 <= 0 ) break;
						qc = Math.Sqrt( q2 );
					}
					float v = (float)(1.0 + g * (4.0 * qc * qc - 1.0));
					float fS = (float)(0.5 * PasmMath.InvSqrt( v ));
					float oc = PasmMath.Div( 0.25f, fS );
					if( oc < lo[c] || oc > hi[c] ) continue;
					double gf = (double)g * fS;
					double S = (1 - qc * qc) * 16.0 * gf * gf * qc * qc;
					if( S < Smin || S > Smax ) continue;
					Sc.qc.Add( qc ); Sc.S.Add( S );
				}
				if( Dbg ) Console.WriteLine( "  scan c {0} g {1:R}: {2} (S {3:E4}..{4:E4})", c, g, Sc.qc.Count, Smin, Smax );
				if( Sc.qc.Count > 0 ) L.Add( Sc );
			}
		}
	}
	public static bool Dbg = Environment.GetEnvironmentVariable( "R30DBG" ) != null;
	public static double[] Solve( int[] K, Random rnd ) { float[] m; return Solve( K, rnd, out m ); }
	public static bool NoFlip;		// key 0: pasm stores the raw quaternion, unflipped
	public static double[] Solve( int[] K, Random rnd, out float[] mOut ) {
		mOut = null;
		foreach( _Scan Sc in _Scans( K ) ) {
			if( NoFlip && K[Sc.c] < 0 ) continue;
			int c = Sc.c; float g = Sc.g; double[] lo = Sc.lo, hi = Sc.hi;
			var qcs = Sc.qc; var Ss = Sc.S;
			Random rr = rnd ?? new Random( K[0] * 131 + K[1] * 17 + K[2] * 3 + K[3] + c * 7 );
			for( int attempt = 0; attempt < (rnd == null ? 80 : 12); attempt++ ) {
				bool bMid = rnd == null && attempt == 0;
				int pick = bMid ? qcs.Count / 2 : rr.Next( qcs.Count );
				double qc = qcs[pick], S = Ss[pick];
				float fS = (float)(0.5 * PasmMath.InvSqrt( (float)(1.0 + g * (4.0 * qc * qc - 1.0)) ));
				// pasm's branch: for x/y/z, the component's diagonal the largest (y and z strictly over x, z over y)...
				double B = qc * 4.0 * qc * g * fS;
				double[] lo2 = (double[])lo.Clone(), hi2 = (double[])hi.Clone();
				bool bEmpty = false;
				if( c < 3 ) for( int i = 0; i < 3; i++ ) {
					if( i == c ) continue;
					bool bStrict = c > i || (c == 1 && i == 0);
					double Bi = bStrict ? B * (1 - 1e-9) : B;
					lo2[i] = Math.Max( lo2[i], -Bi ); hi2[i] = Math.Min( hi2[i], Bi );
					if( lo2[i] > hi2[i] ) bEmpty = true;
				}
				if( bEmpty ) continue;
				double[] T = new double[4];
				for( int i = 0; i < 4; i++ ) T[i] = bMid ? (lo2[i] + hi2[i]) / 2 : lo2[i] + rr.NextDouble() * (hi2[i] - lo2[i]);
				T[c] = 0;
				for( int it = 0; it < 50; it++ ) {
					double n2 = T.Sum( t => t * t );
					if( Math.Abs( n2 - S ) < 1e-14 ) break;
					double k = n2 > 0 ? Math.Sqrt( S / n2 ) : 1;
					for( int i = 0; i < 4; i++ ) if( i != c ) T[i] = Math.Max( lo2[i], Math.Min( hi2[i], T[i] * k ) );
				}
				double[] q = new double[4];
				for( int i = 0; i < 4; i++ ) q[i] = i == c ? qc : T[i] / (4.0 * qc * g * fS);
				if( c < 3 ) for( int i = 0; i < 3; i++ ) if( i != c && Math.Abs( q[i] ) > qc ) q[i] = Math.Sign( q[i] ) * qc;
				// An exact tie with a competitor that may equal the branch (pasm's diagonals then equal exactly)...
				int iTie = -1;
				if( c < 3 && (attempt & 1) == 1 ) for( int i = 0; i < 3; i++ ) {
					if( i == c || c > i || (c == 1 && i == 0) ) continue;
					if( hi[i] >= B * (1 - 1e-4) || lo[i] <= -B * (1 - 1e-4) ) { iTie = i; break; }
				}
				if( iTie >= 0 ) {
					q[iTie] = (lo[iTie] + hi[iTie] > 0 ? 1 : -1) * qc;
					double rest = 1 - 2 * qc * qc, have = 0;
					for( int j = 0; j < 4; j++ ) if( j != c && j != iTie ) have += q[j] * q[j];
					if( rest <= 0 || have <= 0 ) continue;
					double kk = Math.Sqrt( rest / have );
					for( int j = 0; j < 4; j++ ) if( j != c && j != iTie ) q[j] *= kk;
				} else q = Rev30.Norm( q );
				double Lsave = Rev30.ScaleLen;
				if( Rev30.Scale != 1.0f ) Rev30.ScaleLen = Rev30.ScaleLens.OrderBy( L => Math.Abs( (float)(L * PasmMath.Inv( Rev30.Scale )) - g ) ).First();
				float[] m = Rev30.Mtx( q, new float[3] );
				Rev30.ScaleLen = Lsave;
				if( Sc.L != 1.0 ) { for( int i = 0; i < 9; i++ ) m[i] = (float)((double)m[i] * Sc.L); if( !_SetG( m, PasmMath.Inv( PasmMath.Sqrt( Sc.M2 ) ) ) ) continue; }
				else if( !_SetG( m, g ) ) continue;
				float[] r = PasmMath.BuildQuatT( m );
				double d = 0; for( int i = 0; i < 4; i++ ) d += (double)r[i] * K[i];
				if( d < 0 && !NoFlip ) r = r.Select( x => -x ).ToArray();
				if( Enumerable.Range( 0, 4 ).All( i => Rev30.CompO( r[i] ) == K[i] ) ) { mOut = m; return q; }
				if( Dbg ) { float fI = PasmMath.Inv( PasmMath.Mag( m, 0 ) ); float[] u = m.Take( 9 ).Select( x => (float)((double)x * fI) ).ToArray(); float v1 = (float)((double)u[4] - ((double)u[8] + u[0]) + 1.0);
					Console.WriteLine( "    fInv {0:R} diag {1} {2} {3} v(y) {4:R} model v {5:R} q {6}", fI, u[0], u[4], u[8], v1, (float)(1.0 + g * (4.0 * qc * qc - 1.0)), string.Join( " ", q.Select( x => x.ToString( "F7" ) ) ) ); }
				if( Dbg ) Console.WriteLine( "  c {0} g {1:R} n {2} pick qc {3:F7}: got [{4}] want [{5}]", c, g, qcs.Count, qc, string.Join( " ", r.Select( x => Rev30.CompO( x ) ) ), string.Join( " ", K ) );
			}
		}
		return null;
	}
	public static double[] SolveOld( int[] K, Random rnd ) {
		var order = Enumerable.Range( 0, 4 ).OrderByDescending( i => Math.Abs( K[i] ) ).ToList();
		foreach( int c in order ) {
			if( Math.Abs( K[c] ) < 16384 * 0.25 ) continue;
			double sgn = K[c] > 0 ? 1 : -1;
			double[] lo = new double[4], hi = new double[4];
			for( int i = 0; i < 4; i++ ) {
				double l, h; Cell( K[i], out l, out h );
				if( sgn > 0 ) { lo[i] = l; hi[i] = h; } else { lo[i] = -h; hi[i] = -l; }
			}
			double Smin = 0, Smax = 0;
			for( int i = 0; i < 4; i++ ) {
				if( i == c ) continue;
				double a2 = lo[i] * lo[i], b2 = hi[i] * hi[i];
				Smax += Math.Max( a2, b2 );
				Smin += lo[i] <= 0 && hi[i] >= 0 ? 0 : Math.Min( a2, b2 );
			}
			// Scan the true component: pasm's fS and Div( 0.25, fS ) are piecewise constant...
			List<double> qcs = new List<double>(); List<double> Ss = new List<double>();
			double from = lo[c] * (1 - 2e-3), to = Math.Min( 1.0, hi[c] * (1 + 2e-3) );
			for( double qc = from; qc <= to; qc += 2e-7 ) {
				float v = (float)(4.0 * qc * qc);
				float fS = (float)(0.5 * PasmMath.InvSqrt( v ));
				float oc = PasmMath.Div( 0.25f, fS );
				if( oc < lo[c] || oc > hi[c] ) continue;
				double S = (1 - qc * qc) * 16.0 * fS * (double)fS * qc * qc;
				if( S < Smin || S > Smax ) continue;
				qcs.Add( qc ); Ss.Add( S );
			}
			if( qcs.Count == 0 ) continue;
			Random rr = rnd ?? new Random( K[0] * 131 + K[1] * 17 + K[2] * 3 + K[3] + c * 7 );
			for( int attempt = 0; attempt < (rnd == null ? 80 : 12); attempt++ ) {
				bool bMid = rnd == null && attempt == 0;
				int pick = bMid ? qcs.Count / 2 : rr.Next( qcs.Count );
				double qc = qcs[pick], S = Ss[pick];
				float fS = (float)(0.5 * PasmMath.InvSqrt( (float)(4.0 * qc * qc) ));
				// T in the box with |T|^2 = S...
				double[] T = new double[4];
				for( int i = 0; i < 4; i++ ) T[i] = bMid ? (lo[i] + hi[i]) / 2 : lo[i] + rr.NextDouble() * (hi[i] - lo[i]);
				T[c] = 0;
				for( int it = 0; it < 50; it++ ) {
					double n2 = T.Sum( t => t * t );
					if( Math.Abs( n2 - S ) < 1e-14 ) break;
					double k = n2 > 0 ? Math.Sqrt( S / n2 ) : 1;
					for( int i = 0; i < 4; i++ ) if( i != c ) T[i] = Math.Max( lo[i], Math.Min( hi[i], T[i] * k ) );
				}
				double[] q = new double[4];
				for( int i = 0; i < 4; i++ ) q[i] = i == c ? qc : T[i] / (4.0 * qc * fS);
				q = Rev30.Norm( q );
				float[] r = PasmMath.BuildQuatT( Rev30.Mtx( q, new float[3] ) );
				double d = 0; for( int i = 0; i < 4; i++ ) d += (double)r[i] * K[i];
				if( d < 0 && !NoFlip ) r = r.Select( x => -x ).ToArray();
				if( Enumerable.Range( 0, 4 ).All( i => Rev30.CompO( r[i] ) == K[i] ) ) return q;
			}
		}
		return null;
	}
} }
