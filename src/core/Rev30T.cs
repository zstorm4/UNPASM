// Rev30T: Rev30's translation keys (12/17/26 Duet; 12/17/26 unpasm: moved to core\)...
using System; using System.Collections.Generic; using System.Linq;
namespace Unpasm { static class Rev30T {
	static int Q( float f ) { return (short)(int)((double)f * 256.0 + 0.5); }
	static float Up( float f ) { return Rev30.Up( f ); }
	static float Dn( float f ) { return Rev30.Down( f ); }
	// The floats that quantize to n: [lo, hi]...
	static void Cell( int n, out float lo, out float hi ) {
		double l, h;
		if( n > 0 ) { l = (n - 0.5) / 256.0; h = (n + 0.5) / 256.0; }
		else if( n < 0 ) { l = (n - 1.5) / 256.0; h = (n - 0.5) / 256.0; }
		else { l = -1.5 / 256.0; h = 0.5 / 256.0; }
		lo = (float)l; hi = (float)h;
		while( Q( lo ) != n ) lo = Up( lo ); while( Q( Dn( lo ) ) == n ) lo = Dn( lo );
		while( Q( hi ) != n ) hi = Dn( hi ); while( Q( Up( hi ) ) == n ) hi = Up( hi );
	}
	static float Lerp1( float s, float a, float b ) { float f1 = (float)(1.0 - s); return (float)((double)(float)((double)a * f1) + (float)((double)b * s)); }
	static float Slider( float tK, float tL, float tN ) { return (float)(((double)tK - tL) / ((double)tN - tL)); }
	// The p (in [lo, hi]) with Lerp1( s, a, p ) quantizing to n, closest to want; NaN: none...
	static float Pick( float s, float a, int n, float lo, float hi, float want, bool bNot ) {
		// Lerp1 is monotone in p (s > 0): bisect the edges of the set where it quantizes to n...
		Func<float, int> f = p => Q( Lerp1( s, a, p ) );
		// Candidates: want clamped, then a scan of the interval...
		float best = float.NaN; double bestD = double.MaxValue;
		Action<float> Try = p => { if( p < lo || p > hi ) return; bool ok = bNot ? f( p ) != n : f( p ) == n; if( ok ) { double d = Math.Abs( (double)p - want ); if( d < bestD ) { bestD = d; best = p; } } };
		float w = Math.Max( lo, Math.Min( hi, want ) );
		Try( w );
		if( !float.IsNaN( best ) ) return best;
		// Where Lerp quantizes to n: invert at the cell's ends...
		float cl, ch; Cell( n, out cl, out ch );
		double f1 = (float)(1.0 - s);
		foreach( float target in new[] { cl, ch } ) {
			double p0 = (target - (double)a * f1) / s;
			float p = (float)p0;
			for( int d = -64; d <= 64; d++ ) {
				float pp = p; int k = Math.Abs( d ); for( int i = 0; i < k; i++ ) pp = d > 0 ? Up( pp ) : Dn( pp );
				Try( pp );
			}
			// beyond the edge too (bNot)...
			if( bNot ) for( int d = 1; d <= 400; d++ ) { Try( (float)(p0 + d * 1e-4 / s) ); Try( (float)(p0 - d * 1e-4 / s) ); }
		}
		for( int i = 0; i <= 200; i++ ) Try( (float)(lo + (hi - (double)lo) * i / 200.0) );
		return best;
	}

	// Translations for one bone: keys in their retail steps, frames between them so that pasm's test
	// (this frame against the lerp from the last key to the next frame) gives retail's keys...
	// The plain pass sets each frame near the curve through the keys.  A key whose test cannot fire then (it reads the key
	// before it, already set, and the frame after) is tried again with the key before moved to an edge of its own
	// compression step, one axis and one edge at a time: the same key, another value inside it...
	public static string Build( List<Rev30.Fr> F, XbAnimBone X ) {
		string s = _Build( F, X, -1, 0, false );
		if( s == null ) return null;
		var m = System.Text.RegularExpressions.Regex.Match( s, @"^T key \d+ \(frame (\d+)\): no frame after it fires" );
		if( !m.Success ) return s;
		int a = int.Parse( m.Groups[1].Value ), L = a - 1;
		while( L > 0 && !F[L].KT ) L--;
		for( int ax = 0; ax < 3; ax++ ) foreach( bool bHi in new[] { false, true } ) {
			if( _Build( F, X, L, ax, bHi ) == null ) return null;
		}
		return _Build( F, X, -1, 0, false );
	}
	static void _Edge( List<Rev30.Fr> F, int f, float[][] lo, float[][] hi, int nFrame, int nAx, bool bHi ) {
		if( f != nFrame || F[f].p == null ) return;
		float l, h;
		if( lo[f] != null ) { l = lo[f][nAx]; h = hi[f][nAx]; } else Cell( Q( F[f].p[nAx] ), out l, out h );
		F[f].p[nAx] = bHi ? h : l;
	}
	static string _Build( List<Rev30.Fr> F, XbAnimBone X, int nEdgeFrame, int nEdgeAx, bool bEdgeHi ) {
		int n = F.Count;
		List<int> keys = Enumerable.Range( 0, n ).Where( j => F[j].KT ).ToList();
		// The path wanted: Catmull-Rom through the keys' step centers...
		double[][] C = keys.Select( j => X.T.Fixed[F[j].iT].Select( v => (double)XbAnim.FixedCenter( v, 256.0f ) ).ToArray() ).ToArray();
		float[][] want = new float[n][];
		for( int i = 0; i + 1 < keys.Count; i++ ) {
			int a = keys[i], b = keys[i + 1];
			for( int j = a; j <= b; j++ ) {
				double u = ((double)F[j].t - F[a].t) / ((double)F[b].t - F[a].t);
				want[j] = new float[3];
				for( int ax = 0; ax < 3; ax++ ) {
					double p0 = C[i][ax], p1 = C[i + 1][ax];
					double ta = F[a].t, tb = F[b].t;
					double m0 = i > 0 ? (C[i + 1][ax] - C[i - 1][ax]) / (tb - F[keys[i - 1]].t) * (tb - ta) : p1 - p0;
					double m1 = i + 2 < keys.Count ? (C[i + 2][ax] - C[i][ax]) / (F[keys[i + 2]].t - ta) * (tb - ta) : p1 - p0;
					// keep flat keys flat...
					if( i > 0 && Math.Sign( C[i][ax] - C[i - 1][ax] ) != Math.Sign( p1 - p0 ) ) m0 = 0;
					if( i + 2 < keys.Count && Math.Sign( C[i + 2][ax] - p1 ) != Math.Sign( p1 - p0 ) ) m1 = 0;
					double u2 = u * u, u3 = u2 * u;
					want[j][ax] = (float)((2 * u3 - 3 * u2 + 1) * p0 + (u3 - 2 * u2 + u) * m0 + (-2 * u3 + 3 * u2) * p1 + (u3 - u2) * m1);
				}
			}
		}
		float[][] lo = new float[n][], hi = new float[n][];
		// Key 0 at its step's center...
		F[0].p = C[0].Select( v => (float)v ).ToArray();
		for( int i = 0; i + 1 < keys.Count; i++ ) {
			int a = keys[i], b = keys[i + 1];
			float[] Pa = F[a].p;
			// Backward: the p each frame may take so that some later choice keeps every test right...
			for( int ax = 0; ax < 3; ax++ ) {
				float l, h; Cell( X.T.Fixed[F[b].iT][ax], out l, out h );
				if( lo[b] == null ) { lo[b] = new float[3]; hi[b] = new float[3]; }
				lo[b][ax] = l; hi[b][ax] = h;
				for( int j = b - 1; j > a; j-- ) {
					if( lo[j] == null ) { lo[j] = new float[3]; hi[j] = new float[3]; }
					float s = Slider( F[j].t, F[a].t, F[j + 1].t );
					int q1 = Q( Lerp1( s, Pa[ax], lo[j + 1][ax] ) ), q2 = Q( Lerp1( s, Pa[ax], hi[j + 1][ax] ) );
					float l1, h1, l2, h2; Cell( Math.Min( q1, q2 ), out l1, out h1 ); Cell( Math.Max( q1, q2 ), out l2, out h2 );
					lo[j][ax] = l1; hi[j][ax] = h2;
				}
			}
			// Frame a+1: in its range, and (a a key, not the first frame) making pasm's test at a fire on some axis...
			int jn = a + 1;
			float[] pn = new float[3];
			if( a > 0 ) {
				int L = keys[i - 1];
				float s = Slider( F[a].t, F[L].t, F[jn].t );
				int bestAx = -1; float bestV = 0; double bestD = double.MaxValue;
				for( int ax = 0; ax < 3; ax++ ) {
					float v = Pick( s, F[L].p[ax], Q( Pa[ax] ), lo[jn][ax], hi[jn][ax], want[jn][ax], true );
					if( float.IsNaN( v ) ) continue;
					double d = Math.Abs( (double)v - want[jn][ax] );
					if( d < bestD ) { bestD = d; bestAx = ax; bestV = v; }
				}
				if( bestAx < 0 ) return "T key " + F[a].iT + " (frame " + a + "): no frame after it fires pasm's test";
				for( int ax = 0; ax < 3; ax++ ) pn[ax] = ax == bestAx ? bestV : Math.Max( lo[jn][ax], Math.Min( hi[jn][ax], want[jn][ax] ) );
			} else {
				for( int ax = 0; ax < 3; ax++ ) pn[ax] = Math.Max( lo[jn][ax], Math.Min( hi[jn][ax], want[jn][ax] ) );
			}
			F[jn].p = pn;
			_Edge( F, jn, lo, hi, nEdgeFrame, nEdgeAx, bEdgeHi );
			// Forward: each next frame where pasm's lerp keeps this frame's step...
			for( int j = a + 1; j < b; j++ ) {
				float s = Slider( F[j].t, F[a].t, F[j + 1].t );
				float[] p = new float[3];
				for( int ax = 0; ax < 3; ax++ ) {
					float v = Pick( s, Pa[ax], Q( F[j].p[ax] ), lo[j + 1][ax], hi[j + 1][ax], want[j + 1][ax], false );
					if( float.IsNaN( v ) ) return "T key " + F[b].iT + " (frame " + j + " axis " + ax + "): no next frame keeps the step";
					p[ax] = v;
				}
				F[j + 1].p = p;
				_Edge( F, j + 1, lo, hi, nEdgeFrame, nEdgeAx, bEdgeHi );
			}
		}
		return null;
	}

	// pasm's uncompressed translation test: a key unless within 0.01 of the lerp...
	static bool SigU( float[] p1, float[] p2 ) {
		float fX = (float)((double)p1[0] - p2[0]), fY = (float)((double)p1[1] - p2[1]), fZ = (float)((double)p1[2] - p2[2]);
		return !((float)((double)fX * fX + (double)fY * fY + (double)fZ * fZ) < 0.0001f);
	}
	static float[] L3( float s, float[] a, float[] b ) { return new[] { Lerp1( s, a[0], b[0] ), Lerp1( s, a[1], b[1] ), Lerp1( s, a[2], b[2] ) }; }
	// Uncompressed: keys exactly retail's floats, frames between on the straight line between keys (pasm
	// keeps no key while the path stays within 0.01 of that line); where retail keeps a key that the
	// line doesn't explain, the frame after it is pushed off the line just enough...
	public static string BuildU( List<Rev30.Fr> F, XbAnimBone X ) {
		int n = F.Count;
		List<int> keys = Enumerable.Range( 0, n ).Where( j => F[j].KT ).ToList();
		foreach( int j in keys ) F[j].p = (float[])X.T.Val[F[j].iT].Clone();
		for( int i = 0; i + 1 < keys.Count; i++ ) {
			int a = keys[i], b = keys[i + 1];
			for( int j = a + 1; j < b; j++ ) {
				float u = Slider( F[j].t, F[a].t, F[b].t );
				F[j].p = L3( u, F[a].p, F[b].p );
			}
		}
		// Check pasm's test at each frame, fix the frame after a key that doesn't fire...
		var rnd = new Random( 7 );
		int L = 0;
		for( int k = 1; k < n - 1; k++ ) {
			float s = Slider( F[k].t, F[L].t, F[k + 1].t );
			bool bKey = SigU( F[k].p, L3( s, F[L].p, F[k + 1].p ) );
			if( bKey != F[k].KT ) {
				if( F[k + 1].KT ) return "T key " + F[k + 1].iT + " (frame " + (k + 1) + "): test at the frame before is " + (bKey ? "a key" : "no key");
				float[] p0 = F[k + 1].p; bool bOk = false;
				for( int it = 0; it < 4000 && !bOk; it++ ) {
					double r = 0.001 * Math.Pow( 1.003, it );
					float[] pt = p0.Select( v => (float)(v + (rnd.NextDouble() * 2 - 1) * r) ).ToArray();
					if( SigU( F[k].p, L3( s, F[L].p, pt ) ) != F[k].KT ) continue;
					// frame k+1's own test (next frame k+2) must still come out right
					if( k + 2 < n ) {
						int L2 = F[k].KT ? k : L;
						float s2 = Slider( F[k + 1].t, F[L2].t, F[k + 2].t );
						if( SigU( pt, L3( s2, F[L2].p, F[k + 2].p ) ) != F[k + 1].KT ) continue;
					}
					F[k + 1].p = pt; bOk = true;
				}
				if( !bOk ) return "T frame " + (k + 1) + ": no position fits";
			}
			if( F[k].KT ) L = k;
		}
		return null;
	}
} }
