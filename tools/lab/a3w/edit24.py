p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
def r(a,b):
	global s
	assert s.count(a)==1,(s.count(a),a[:70]);s=s.replace(a,b)
r("						if( P == null ) break;\n","						if( P == null ) break;\n						if( Score != null && nTry > 0 ) P = _Toward( P, L.In, x => StripOrder.Perfect( x ) && (!bFull || StripOrder.IndicesRight( x )) );\n")
r("		public static string Search( ApeFile f,","""		// The order P moved towards Q's (the source's, which the charts were found with): each face put behind the one before it in Q, and turned
		// to Q's first corner, wherever the strips stay retail's...
		static List<int[]> _Toward( List<int[]> P, List<int[]> Q, Func<List<int[]>, bool> Ok ) {
			if( !Ok( P ) ) return P;
			Func<int[], string> Key = t => Decompile._RotKey( t[0], t[1], t[2] );
			var Rank = new Dictionary<int[], int>(); var By = new Dictionary<string, Queue<int>>();
			for( int k = 0; k < Q.Count; k++ ) { Queue<int> h; string q = Key( Q[k] ); if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
			var Cur = P.Select( t => (int[])t.Clone() ).ToList();
			foreach( int[] t in Cur ) { Queue<int> h; if( !By.TryGetValue( Key( t ), out h ) || h.Count == 0 ) return P; Rank[t] = h.Dequeue(); }
			int[][] Of = new int[Q.Count][]; foreach( var kv in Rank ) Of[kv.Value] = kv.Key;
			for( int q = 0; q < Q.Count; q++ ) {		// (the turns first: they cost no place)
				int[] t = Of[q], Was = (int[])t.Clone();
				if( t[0] == Q[q][0] ) continue;
				Array.Copy( Q[q], t, 3 ); if( !Ok( Cur ) ) Array.Copy( Was, t, 3 );
			}
			for( int nPass = 0; nPass < 4; nPass++ ) {
				bool bAny = false;
				for( int q = 0; q < Q.Count; q++ ) {
					int[] t = Of[q]; int nAt = Cur.IndexOf( t ), nTo = nAt;
					while( nTo > 0 && Rank[Cur[nTo - 1]] > q ) nTo--;		// (ahead of the later ones right before it; then as far as the strips let it)
					for( ; nTo < nAt; nTo += Math.Max( 1, (nAt - nTo) / 2 ) ) {
						Cur.RemoveAt( nAt ); Cur.Insert( nTo, t );
						if( Ok( Cur ) ) { bAny = true; break; }
						Cur.RemoveAt( nTo ); Cur.Insert( nAt, t );
					}
				}
				if( !bAny ) break;
			}
			return Cur;
		}

		public static string Search( ApeFile f,""")
open(p,'w',newline='\n').write(s)
