using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
namespace Unpasm {
	static class XCloud {
		static float[][] Pos( string f ) { return File.ReadAllLines( f ).Select( l => l.Split( ' ' ).Select( z => float.Parse( z, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray(); }
		static uint B( float f ) { return BitConverter.ToUInt32( BitConverter.GetBytes( f ), 0 ); }
		static string Avg( float[][] P, List<int> O ) { float x = 0, y = 0, z = 0; foreach( int i in O ) for( int c = 0; c < 9; c += 3 ) { x = (float)(x + P[i][c]); y = (float)(y + P[i][c + 1]); z = (float)(z + P[i][c + 2]); } float n = (float)(1f / (float)(O.Count * 3)); return B( (float)(x * n) ).ToString( "x8" ) + " " + B( (float)(y * n) ).ToString( "x8" ) + " " + B( (float)(z * n) ).ToString( "x8" ); }
		public static void Run( List<LList> L1, List<LList> L2, string f1, string f2, string w1, string w2, int seed, double sec, string sOut ) {
			var K1 = new XFit( L1, L1[0].Name, "" ); var K2 = new XFit( L2, L2[0].Name, "" ); var P1 = Pos( f1 ); var P2 = Pos( f2 ); var R = new Random( seed ); var O = Enumerable.Range( 0, P1.Length ).ToList(); Console.WriteLine( Avg( P1, O ) + " / " + Avg( P2, O ) + " cost " + K1.Total( O, true, "" ) + " " + K2.Total( O, true, "" ) );
			var W = System.Diagnostics.Stopwatch.StartNew(); long n = 0, ok = 0, h1 = 0; int best = 9999; long nMet = 0; var H = new Dictionary<string,int>();
			while( W.Elapsed.TotalSeconds < sec ) {
				var N = O.ToList(); int k = 1 + R.Next( 4 ); while( k-- > 0 ) { int len = R.Next( 3 ) == 0 ? 1 + R.Next( 24 ) : 1, a = R.Next( N.Count - len + 1 ); var g = N.GetRange( a, len ); N.RemoveRange( a, len ); N.InsertRange( R.Next( N.Count + 1 ), g ); } n++; bool bMet = Avg( P1, N ) == w1 && Avg( P2, N ) == w2; if( bMet ) nMet++; if( !bMet && n % 400 != 0 ) continue;
				if( K1.Total( N, false, "" ) > 0 || K2.Total( N, false, "" ) > 0 ) continue; if( Environment.GetEnvironmentVariable( "STAY" ) == null ) O = N; ok++; string s1 = Avg( P1, N ); int c; H.TryGetValue( s1, out c ); H[s1] = c + 1; if( s1 != w1 ) continue; h1++; if( Avg( P2, N ) != w2 ) continue;
				int run = Enumerable.Range( 1, N.Count - 1 ).Count( i => N[i] != N[i - 1] + 1 ); if( run < best ) { best = run; File.WriteAllLines( sOut, N.Select( z => z + "\t0" ) ); Console.WriteLine( "  FOUND after " + n + " (" + ok + " right): breaks " + run + ": " + string.Join( " ", N ) ); }
			}
			Console.WriteLine( n + " tries, " + ok + " right, both averages " + nMet + ", with lists " + h1 + ", averages met " + H.Count );
		}
	}
}
