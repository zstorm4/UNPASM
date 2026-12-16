using System; using System.Collections.Generic; using System.Linq;
namespace Unpasm { static class Rev30U {
	// An uncompressed key K (f32, exact bits): a true rotation, scaled by the row length pasm reads as the bone's
	// scale, whose quaternion through pasm's BuildQuatT is exactly K.  pasm's branch component c is 0.25 / fS,
	// fS = 0.5 rsqrt(1 + k(4qc^2 - 1)), k the row-length factor; the other three are an entry pair times fS.  So:
	// scan qc for the fS steps that give K[c], keep the qc where the other three, solved back through fS, make a
	// unit quaternion; build that rotation and fix each pair's free entry (and a diagonal) to the exact bits...
	public static double MaxDev = 1e-6;		// the original sources' own matrices reach 1.2e-6
	static float Nx( float f, int n ) { return Rev30.FromBits( Rev30.Bits( f ) + n ); }
	static readonly int[][] Free = { new[] { -1, 3, 6, 7 }, new[] { 3, -1, 7, 6 }, new[] { 6, 7, -1, 3 }, new[] { 7, 6, 3, -1 } };
	static readonly int[][] Other = { new[] { -1, 1, 2, 5 }, new[] { 1, -1, 5, 2 }, new[] { 2, 5, -1, 1 }, new[] { 5, 2, 1, -1 } };
	static bool Same( float[] r, float[] K ) { for( int i = 0; i < 4; i++ ) if( Rev30.Bits( r[i] ) != Rev30.Bits( K[i] ) ) return false; return true; }
	public static int Fails;
	static bool Dbg = Environment.GetEnvironmentVariable( "R30UDBG2" ) != null;
	[ThreadStatic] static Dictionary<string, Tuple<float[], string>> _Cache;
	public static float[] Solve( float[] K, out string sWhy ) {
		if( _Cache == null ) _Cache = new Dictionary<string, Tuple<float[], string>>();
		string key = string.Join( ",", K.Select( v => Rev30.Bits( v ) ) ) + "|" + Rev30.Scale.ToString( "R" ) + "|" + Rev30.ScaleLen.ToString( "R" );
		Tuple<float[], string> hit; if( _Cache.TryGetValue( key, out hit ) ) { sWhy = hit.Item2; return hit.Item1 == null ? null : (float[])hit.Item1.Clone(); }
		float[] m = _Solve( K, out sWhy );
		_Cache[key] = Tuple.Create( m == null ? null : (float[])m.Clone(), sWhy );
		return m;
	}
	static float[] _Solve( float[] K, out string sWhy ) {
		sWhy = null;
		double SK = 0; for( int i = 0; i < 4; i++ ) SK += (double)K[i] * K[i];
		// The row-length factors k = L * pasm's 1 / |row 0| that a scale key allows...
		var ks = new List<Tuple<double, float>>();		// (k, row 0 Mag2 to set)
		if( Rev30.Scale == 1.0f ) {
			for( int d = -24; d <= 24; d++ ) { float M2 = Nx( 1.0f, d ); double L = Math.Sqrt( (double)M2 ); ks.Add( Tuple.Create( L * PasmMath.Inv( PasmMath.Sqrt( M2 ) ), M2 ) ); }
		} else {
			foreach( double L in Rev30.ScaleLens.Concat( new[] { Rev30.ScaleLen } ) ) ks.Add( Tuple.Create( L * PasmMath.Inv( Rev30.Scale ), (float)(L * L) ) );
		}
		ks = ks.GroupBy( t => t.Item1 ).Select( g => g.First() ).ToList();
		var best = _Scan( K, SK, ks, 1e-7 );
		if( (best.Count == 0 || best[0].Item1 > 4 * MaxDev) && Rev30.Scale == 1.0f && Rev30Solve.WideScale ) {
			// a rotation with a uniform scale pasm reads as 1 (0.99..1.01), the smallest that works...
			var ws = new List<Tuple<double, float>>();
			for( int i = 1; i <= 950; i++ ) foreach( int sg in new[] { 1, -1 } ) { double Lw = 1.0 + sg * i * 1e-5; float M2 = (float)(Lw * Lw); ws.Add( Tuple.Create( Lw * PasmMath.Inv( PasmMath.Sqrt( M2 ) ), M2 ) ); }
			var b2 = _Scan( K, SK, ws, 1e-6 ).Where( t => t.Item1 < 2e-5 ).Take( 30 ).ToList();
			var fine = _Scan( K, SK, b2.Select( t => t.Item4 ).Distinct().ToList(), 1e-8, b2 );
			if( fine.Count > 0 && (best.Count == 0 || fine[0].Item1 < best[0].Item1) ) best = fine;
		}
		if( best.Count == 0 ) { sWhy = "no step of pasm's branch math gives that component"; return null; }
		if( best[0].Item1 > 4 * MaxDev ) { sWhy = "needs a matrix off a rotation by " + best[0].Item1.ToString( "G3" ); return null; }
		int nTry = 0;
		foreach( var b in best ) {
			if( ++nTry > 40 || b.Item1 > 4 * MaxDev ) break;
			int c = b.Item2; double qc = b.Item3, k = b.Item4.Item1; float M2 = b.Item4.Item2;
			float v = (float)(1.0 + k * (4.0 * qc * qc - 1.0));
			double fS = (float)(0.5 * PasmMath.InvSqrt( v ));
			double[] q = new double[4];
			for( int i = 0; i < 4; i++ ) q[i] = i == c ? qc : K[i] / (4.0 * k * qc * fS);
			q = Rev30.Norm( q );
			float[] m = Build( q, Math.Sqrt( (double)M2 ) );
			if( !SetRow0( m, M2 ) ) continue;
			Untie( m, c );
			if( Fix( m, K, c ) ) return m;
		}
		Fails++; sWhy = "no exact matrix near the best rotation (residual " + best[0].Item1.ToString( "G3" ) + ")";
		return null;
	}
	// pasm's branch tie rules: a later diagonal must not exceed c's (an equal one is fine), an earlier one must be below...
	static void Untie( float[] m, int c ) {
		if( c == 3 ) return;
		int[] di = { 0, 4, 8 };
		for( int j = 0; j < 3; j++ ) {
			if( j == c || j == 0 ) continue;
			if( j > c && m[di[j]] > m[di[c]] && m[di[j]] - m[di[c]] < 2e-6 ) m[di[j]] = m[di[c]];
			if( j < c && m[di[j]] >= m[di[c]] && m[di[j]] - m[di[c]] < 2e-6 ) m[di[j]] = Nx( m[di[c]], m[di[c]] > 0 ? -1 : 1 );
		}
	}
	static List<Tuple<double, int, double, Tuple<double, float>>> _Scan( float[] K, double SK, List<Tuple<double, float>> ks, double dq, List<Tuple<double, int, double, Tuple<double, float>>> around = null ) {
		var best = new List<Tuple<double, int, double, Tuple<double, float>>>();	// |residual|, c, qc, k
		for( int c = 0; c < 4; c++ ) {
			if( !(K[c] >= 0.45f) ) continue;
			foreach( var kk in ks ) {
				double k = kk.Item1;
				double from = Math.Max( 0.45, K[c] * (1 - 4e-3) ), to = Math.Min( 1.0, K[c] * (1 + 4e-3) );
				if( around != null ) {
					var A = around.Where( t => t.Item2 == c && t.Item4 == kk ).ToList();
					if( A.Count == 0 ) continue;
					from = A.Min( t => t.Item3 ) - 2e-6; to = A.Max( t => t.Item3 ) + 2e-6;
				}
				for( double qc = from; qc <= to; qc += dq ) {
					float v = (float)(1.0 + k * (4.0 * qc * qc - 1.0));
					float fS = (float)(0.5 * PasmMath.InvSqrt( v ));
					if( PasmMath.Div( 0.25f, fS ) != K[c] ) continue;
					double f = 1.0 / (4.0 * k * qc * fS);
					double so = (SK - (double)K[c] * K[c]) * f * f;
					// pasm must take branch c: trace > 0 for w, else c's diagonal the largest...
					if( c == 3 ) { if( !(qc * qc > 0.25 + 1e-9) ) continue; }
					else {
						double w = K[3] * f; if( !(w * w < 0.25 - 1e-9) ) continue;
						bool bOk = true;
						for( int j = 0; j < 3; j++ ) if( j != c && !(j > c && c != 0 ? qc >= Math.Abs( K[j] * f ) - 2e-7 : j > c ? qc >= Math.Abs( K[j] * f ) - 2e-7 : qc > Math.Abs( K[j] * f ) + 1e-9) ) bOk = false;
						if( !bOk ) continue;
					}
					double res = Math.Abs( qc * qc + so - 1.0 );
					best.Add( Tuple.Create( res, c, qc, kk ) );
				}
			}
		}
		return best.OrderBy( t => t.Item1 ).ToList();
	}
	static float[] Build( double[] q, double L ) {
		double x = q[0], y = q[1], z = q[2], w = q[3];
		double[] r = { 1 - 2 * (y * y + z * z), 2 * (x * y + w * z), 2 * (x * z - w * y), 2 * (x * y - w * z), 1 - 2 * (x * x + z * z), 2 * (y * z + w * x), 2 * (x * z + w * y), 2 * (y * z - w * x), 1 - 2 * (x * x + y * y) };
		float[] m = new float[12];
		for( int i = 0; i < 9; i++ ) m[i] = (float)(r[i] * L);
		return m;
	}
	// Row 0's length as pasm reads it: Scale exactly (scaled bone), else the Mag2 class picked...
	static bool SetRow0( float[] m, float M2 ) {
		Func<bool> ok = () => Rev30.Scale != 1.0f ? PasmMath.Mag( m, 0 ) == Rev30.Scale : PasmMath.Inv( PasmMath.Mag( m, 0 ) ) == PasmMath.Inv( PasmMath.Sqrt( M2 ) );
		if( ok() ) return true;
		int big = Enumerable.Range( 0, 3 ).OrderByDescending( i => Math.Abs( m[i] ) ).First();
		float f0 = m[big];
		for( int d = 1; d <= 64; d++ ) foreach( int sd in new[] { d, -d } ) { m[big] = Nx( f0, sd ); if( ok() ) return true; }
		m[big] = f0; return false;
	}
	// Entry e's value that makes component i come out as want (secant steps on pasm's own math)...
	static float Newton( float[] m, int e, int i, float want, float f0 ) {
		float fa = f0; m[e] = fa; double ra = PasmMath.BuildQuatT( m )[i];
		float fb = (float)(f0 + Math.Max( Math.Abs( f0 ) * 0.05, 1e-9 )); m[e] = fb; double rb = PasmMath.BuildQuatT( m )[i];
		for( int it = 0; it < 6; it++ ) {
			if( rb == ra ) break;
			float fc = (float)(fb + (want - rb) * ((double)fb - fa) / (rb - ra));
			if( fc == fb ) break;
			fa = fb; ra = rb; fb = fc; m[e] = fb; rb = PasmMath.BuildQuatT( m )[i];
			if( rb == want ) break;
		}
		m[e] = f0;
		return fb;
	}
	static bool Fix( float[] m, float[] K, int c ) {
		for( int it = 0; it < 8; it++ ) {
			float[] r = PasmMath.BuildQuatT( m );
			if( Dbg ) Console.WriteLine( "   fix it" + it + " c" + c + " r " + string.Join( ",", r.Select( v => v.ToString( "R" ) ) ) + " dev " + Rev30.RotDev( m ).ToString( "G3" ) );
			if( Same( r, K ) ) return Rev30.RotDev( m ) <= MaxDev;
			if( Rev30.Bits( r[c] ) != Rev30.Bits( K[c] ) ) {
				// a diagonal entry outside row 0 moves fS...
				bool bDone = false;
				foreach( int di in new[] { 4, 8 } ) {
					float f0 = m[di];
					for( int d = 1; d <= 96 && !bDone; d++ ) foreach( int sd in new[] { d, -d } ) {
						m[di] = Nx( f0, sd );
						if( PasmMath.BuildQuatT( m )[c] == K[c] ) { bDone = true; break; }
					}
					if( bDone ) break;
					m[di] = f0;
				}
				if( !bDone ) { if( Dbg ) Console.WriteLine( "   diag miss" ); return false; }
				continue;
			}
			for( int i = 0; i < 4; i++ ) {
				if( i == c ) continue;
				r = PasmMath.BuildQuatT( m );
				if( Rev30.Bits( r[i] ) == Rev30.Bits( K[i] ) ) continue;
				int e = Free[c][i];
				float f0 = m[e];
				// slope of component i in entry e, then a scan around the solved value...
				double slope = 0;
				float fT = Newton( m, e, i, K[i], f0 );
				bool bHit = false;
				int e2 = Other[c][i]; float g0 = m[e2], fMag0 = PasmMath.Mag( m, 0 );
				for( int a = 0; a <= 12 && !bHit; a++ ) foreach( int sa in a == 0 ? new[] { 0 } : new[] { a, -a } ) {
					m[e2] = Nx( g0, sa );
					if( e2 < 3 && PasmMath.Mag( m, 0 ) != fMag0 ) continue;
					for( int d = 0; d <= 64 && !bHit; d++ ) foreach( int sd in d == 0 ? new[] { 0 } : new[] { d, -d } ) {
						m[e] = Nx( fT, sd );
						if( Rev30.Bits( PasmMath.BuildQuatT( m )[i] ) == Rev30.Bits( K[i] ) ) { bHit = true; break; }
					}
					if( bHit ) break;
				}
				if( !bHit ) m[e2] = g0;
				// tiny pairs: the two entries' ulps too coarse for the bits; shrink the other entry (the rotation barely
				// changes at these sizes) so their difference resolves finer...
				if( !bHit && e2 >= 3 || !bHit && Rev30.Scale == 1.0f ) foreach( double sh in new[] { 0.5, 0.25, 0.1, 0.0, 0.75 } ) {
					float fMagS = PasmMath.Mag( m, 0 );
					m[e2] = (float)(g0 * sh);
					if( e2 < 3 && PasmMath.Mag( m, 0 ) != fMagS ) { m[e2] = g0; continue; }
					float fT2 = Newton( m, e, i, K[i], f0 );
					for( int d = 0; d <= 64 && !bHit; d++ ) foreach( int sd in d == 0 ? new[] { 0 } : new[] { d, -d } ) {
						m[e] = Nx( fT2, sd );
						if( Rev30.Bits( PasmMath.BuildQuatT( m )[i] ) == Rev30.Bits( K[i] ) && Rev30.RotDev( m ) <= MaxDev ) { bHit = true; break; }
					}
					if( Dbg ) { m[e] = fT2; Console.WriteLine( "    shrink " + sh + " e2 " + e2 + " " + m[e2].ToString( "R" ) + " fT2 " + fT2.ToString( "R" ) + " r " + PasmMath.BuildQuatT( m )[i].ToString( "R" ) + " want " + K[i].ToString( "R" ) + " dev " + Rev30.RotDev( m ).ToString( "G3" ) ); }
					if( bHit ) break;
					m[e2] = g0;
				}
				if( !bHit ) { if( Dbg ) Console.WriteLine( "   pair miss i" + i + " e" + e + " slope " + slope + " fT " + fT.ToString( "R" ) + " f0 " + f0.ToString( "R" ) ); m[e] = f0; return false; }
			}
		}
		return false;
	}
}}
