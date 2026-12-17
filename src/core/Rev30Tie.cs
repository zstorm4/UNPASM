// Rev30Tie: Rev30's rotations for a compressed key where pasm's branch test ties (12/17/26 Duet; 12/17/26 unpasm: moved to core\, results given as they are found)...
using System;
using System.Linq;
namespace Unpasm {
	public static class Rev30Tie {
		// Rotations with two of x/y/z exactly tied in size (pasm's branch diagonals equal), the other two
		// in the ratio of their cell centres (perturbed), scanned along the tie size...
		// (One at a time, as the caller asks: the scan is millions of steps, and the search mostly wants only the first...)
		public static System.Collections.Generic.IEnumerable<double[]> Solve( int[] K, bool bNoFlip, int nWant ) {
			int nFound = 0;
			for( int i = 0; i < 3; i++ ) for( int j = i + 1; j < 3; j++ ) {
				if( Math.Abs( Math.Abs( K[i] ) - Math.Abs( K[j] ) ) > 12 ) continue;
				int[] o2 = Enumerable.Range( 0, 4 ).Where( k => k != i && k != j ).ToArray();
				double ca = XbAnim.FixedCenter( K[o2[0]], 16384f ), cb = XbAnim.FixedCenter( K[o2[1]], 16384f );
				double aMid = (Math.Abs( XbAnim.FixedCenter( K[i], 16384f ) ) + Math.Abs( XbAnim.FixedCenter( K[j], 16384f ) )) / 2;
				for( int rp = 0; rp < 5 && nFound < nWant; rp++ ) {
					double ang = Math.Atan2( cb, ca ) + (rp == 0 ? 0 : ((rp + 1) / 2) * (rp % 2 == 1 ? 1 : -1) * 0.3 / 16384.0 / Math.Max( 1e-3, Math.Sqrt( ca * ca + cb * cb ) ));
					for( double qa = aMid - 4e-4; qa < aMid + 4e-4 && nFound < nWant; qa += 2e-8 ) {
						Rev30.Did( 1 );
						double rest = 1 - 2 * qa * qa; if( rest <= 0 ) break;
						double b = Math.Sqrt( rest );
						double[] q = new double[4];
						q[i] = qa * Math.Sign( K[i] == 0 ? 1 : K[i] ); q[j] = qa * Math.Sign( K[j] == 0 ? 1 : K[j] );
						q[o2[0]] = b * Math.Cos( ang ); q[o2[1]] = b * Math.Sin( ang );
						foreach( double Lt in Rev30.Scale == 1.0f ? new System.Collections.Generic.List<double> { 1.0 } : Rev30.ScaleLens ) {
						double Lsave = Rev30.ScaleLen; Rev30.ScaleLen = Lt;
						float[] m = Rev30.Mtx( q, new float[3] );
						Rev30.ScaleLen = Lsave;
						bool bHit = false;
						for( int sc = 0; sc <= (Rev30.Scale == 1.0f ? 8 : 0); sc = sc <= 0 ? 1 - sc : -sc ) {
							float[] m2 = (float[])m.Clone();
							int jj = 0; for( int k = 1; k < 3; k++ ) if( Math.Abs( m[k] ) > Math.Abs( m[jj] ) ) jj = k;		// (row 0's largest entry, the first of equals)
							m2[jj] = Rev30.FromBits( Rev30.Bits( m[jj] ) + sc );
							float[] r = Rev30.BQ( m2 );
							double d = 0; for( int k = 0; k < 4; k++ ) d += (double)r[k] * K[k];
							if( d < 0 && !bNoFlip ) r = new[] { -r[0], -r[1], -r[2], -r[3] };
							if( Rev30.CompO( r[0] ) == K[0] && Rev30.CompO( r[1] ) == K[1] && Rev30.CompO( r[2] ) == K[2] && Rev30.CompO( r[3] ) == K[3] ) { Rev30.Put( q, m2 ); nFound++; yield return q; qa += 2e-6; bHit = true; break; }
						}
						if( bHit ) break;
						}
					}
				}
			}
		}

	}
}
