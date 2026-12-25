using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
class M { public int[] V = new int[86*3]; public float[] P = new float[86*9]; public int[] Pk = new int[86], Pl = new int[86], Fc = new int[86]; public float[] W = new float[3]; public float Mul; public int NV; public int[] Seen; public List<int[]> Pairs = new List<int[]>(); }
static class J {
	static M[] Ms; const int N = 86;
	static unsafe int B( float f ) { return *(int*)&f; }
	static long St( float a, float b ) { long x = B( a ), y = B( b ); if( x < 0 ) x = int.MinValue - x; if( y < 0 ) y = int.MinValue - y; return x - y; }
	static int Viol( M m, int[] o, int[] at ) {
		int n = 0, last = -1; Array.Clear( m.Seen, 0, m.Seen.Length );
		for( int i = 0; i < N; i++ ) { int f = o[i]; for( int k = 0; k < 3; k++ ) { int v = m.V[f*3+(m.Fc[f]+k)%3]; if( m.Seen[v] != 0 ) continue; m.Seen[v] = 1; if( v < last ) n++; else last = v; } }
		foreach( var q in m.Pairs ) if( at[q[0]] > at[q[1]] ) n++;
		return n;
	}
	static double Sum( M m, int[] o, long[] off ) {
		float x = 0, y = 0, z = 0;
		for( int i = 0; i < N; i++ ) { int f = o[i]; for( int k = 0; k < 3; k++ ) { int j = f*9+(m.Fc[f]+k)%3*3; x = (float)(x + m.P[j]); y = (float)(y + m.P[j+1]); z = (float)(z + m.P[j+2]); } }
		off[0] = St( (float)(x*m.Mul), m.W[0] ); off[1] = St( (float)(y*m.Mul), m.W[1] ); off[2] = St( (float)(z*m.Mul), m.W[2] );
		double s = 0; for( int j = 0; j < 3; j++ ) s += Math.Log( 1 + Math.Abs( off[j] ), 2 ); return s;
	}
	static void Main( string[] a ) {
		CultureInfo ci = CultureInfo.InvariantCulture; Ms = a[0].Split( ',' ).Select( n => { M m = new M(); string[] L = File.ReadAllLines( n + ".txt" ); string[] w = L[0].Split( ' ' ); for( int i = 0; i < 3; i++ ) m.W[i] = float.Parse( w[i], ci ); m.Mul = float.Parse( w[3], ci );
			for( int f = 0; f < N; f++ ) { string[] t = L[1+f].Split( ' ' ); for( int k = 0; k < 3; k++ ) m.V[f*3+k] = int.Parse( t[k] ); for( int k = 0; k < 9; k++ ) m.P[f*9+k] = float.Parse( t[3+k], ci ); m.Pk[f] = int.Parse( t[12] ); m.Pl[f] = int.Parse( t[13] ); m.Fc[f] = int.Parse( t[14] ); }
			m.NV = m.V.Max() + 1; m.Seen = new int[m.NV]; foreach( var g in Enumerable.Range( 0, N ).GroupBy( f => m.Pk[f] ) ) { var s = g.OrderBy( f => m.Pl[f] ).ToArray(); for( int i = 0; i + 1 < s.Length; i++ ) m.Pairs.Add( new[] { s[i], s[i+1] } ); } return m; } ).ToArray();
		var Orders = File.ReadAllLines( "orders.txt" ).Where( l => l.Contains( "order " ) ).Select( l => l.Substring( l.IndexOf( "order " ) + 6 ).Trim().Split( ' ' ).Select( q => int.Parse( q ) / 3 ).ToArray() ).ToArray();
		long[] off = new long[3]; int[] at = new int[N]; Func<int[], int> V = o => { for( int i = 0; i < N; i++ ) at[o[i]] = i; return Ms.Sum( m => Viol( m, o, at ) ); };
		foreach( var o in Orders ) Console.WriteLine( "start viol " + string.Join( " ", Ms.Select( m => { V( o ); return Viol( m, o, at ); } ) ) + " sums " + string.Join( " | ", Ms.Select( m => { Sum( m, o, off ); return string.Join( " ", off ); } ) ) );
		int seeds = int.Parse( a[1] ); long steps = long.Parse( a[2] ); double wV = double.Parse( a[3], ci ); HashSet<string> Zero = new HashSet<string>(); double best = 1e9;
		for( int s = 0; s < seeds; s++ ) {
			Random R = new Random( s ); int[] o = (int[])Orders[s % Orders.Length].Clone(), p = new int[N]; bool sums = a[4] == "sum";
			Func<int[], int, double> C = ( q, v ) => wV * v + (sums ? Ms.Sum( m => Sum( m, q, off ) ) : 0);
			int v0 = V( o ); double c = C( o, v0 );
			for( long t = 0; t < steps; t++ ) {
				double T = 3.0 * (1 - (double)(t % (steps/4+1)) / (steps/4+1)) + 0.15; int len = R.Next( 3 ) == 0 ? 2 + R.Next( 10 ) : 1, x = R.Next( N - len + 1 ), y = Math.Max( 0, Math.Min( N - len, x + R.Next( 81 ) - 40 ) ); if( x == y ) continue;
				Array.Copy( o, p, N ); if( y > x ) Array.Copy( o, x + len, p, x, y - x ); else Array.Copy( o, y, p, y + len, x - y ); Array.Copy( o, x, p, y, len );
				int v = V( p ); if( wV * v > c + 12 * T ) continue; double d = C( p, v ); if( d > c && R.NextDouble() >= Math.Exp( (c - d) / T ) ) continue;
				var z = o; o = p; p = z; c = d; v0 = v; if( v == 0 && !sums ) Zero.Add( string.Join( " ", o ) );
				if( sums && c < best ) { best = c; Console.WriteLine( "seed {0} step {1}: {2:F1} viol {3} sums {4}", s, t, c, v, string.Join( " | ", Ms.Select( m => { Sum( m, o, off ); return string.Join( " ", off ); } ) ) ); Console.WriteLine( "  ORD " + string.Join( " ", o ) ); }
			}
			Console.WriteLine( "seed {0}: end cost {1:F1} viol {2}; {3} zero orders", s, c, v0, Zero.Count );
			if( !sums && v0 == 0 ) Console.WriteLine( "  " + string.Join( " ", o ) );
		}
	}
}
