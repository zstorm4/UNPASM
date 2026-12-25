p='D:/unpasm-source/Output/meshwork/a3w/src/src/lmtools/LightPack.cs';s=open(p,newline='').read()
a="			int[][] E = Neighbours( T );";assert s.count(a)==1
s=s.replace(a,a+"""
			string sLink = Environment.GetEnvironmentVariable( "UNPASM_LINKDIAG" );		// (<volume>.<material>.<triangle>: its links and every triangle that could take one)
			if( sLink != null ) for( int i = 0; i < T.Count; i++ ) if( T[i].Vol + "." + T[i].Mtl + "." + T[i].Index == sLink ) {
				Console.WriteLine( "link: {0} back {1} at {2}: {3}", sLink, T[i].Back, i, string.Join( " | ", E[i].Select( j => j < 0 ? "-" : j + "=" + T[j].Vol + "." + T[j].Mtl + "." + T[j].Index + (T[j].Back ? "b" : "") ) ) );
				for( int j = 0; j < T.Count; j++ ) { int n = 0; for( int a = 0; a < 3; a++ ) for( int b = 0; b < 3; b++ ) if( Enumerable.Range( 0, 3 ).All( k => Math.Abs( T[i].P[3 * a + k] - T[j].P[3 * b + k] ) < 0.01 ) ) { n++; break; } if( n >= 2 && j != i ) Console.WriteLine( "   shares {0} corners: {1}={2}.{3}.{4}{5}", n, j, T[j].Vol, T[j].Mtl, T[j].Index, T[j].Back ? "b" : "" ); }
			}""");open(p,'w',newline='').write(s)
