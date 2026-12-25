exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("public List<int[]> P; public List<int> K, T;\n","""public List<int[]> P; public List<int> K, T;
			// (the parents' pieces in this list, by L.In; how many parents have theirs apart in an order)
			public List<int[]> Kin; int[] m_At; public int[] KinOf;
			public int Apart( List<int> Ks ) {
				if( Kin == null || Kin.Count == 0 ) return 0;
				if( m_At == null ) m_At = new int[L.In.Count];
				for( int p = 0; p < Ks.Count; p++ ) m_At[Ks[p]] = p;
				int n = 0; foreach( int[] g in Kin ) { int lo = int.MaxValue, hi = -1; foreach( int k in g ) { int p = m_At[k]; if( p < lo ) lo = p; if( p > hi ) hi = p; } if( hi - lo != g.Length - 1 ) n++; }
				return n;
			}
"""),
("			if( !a.Strip && a.Right ) return false;\n","			if( !a.Strip && a.Right ) return false;\n			if( a.Kin != null && a.Apart( K ) > a.Apart( a.K ) ) return false;\n"),
("		static void _ParentCheck(","""		static string s_sParents;
		// Each list's parents given to it by its own triangles, and a list that has a parent's pieces apart mended: they are brought together while the
		// list stays as retail has it, first a parent at a time, then by a walk...
		static void _Kin( List<LJ> All, string sFile, long nMax, bool bSay, ref int nWas, ref int nIs ) {
			var Pa = _Parents( sFile, All ); var Rng = new Random( 7 );
			foreach( LJ a in All ) {
				List<int[]> G; if( !Pa.TryGetValue( a.Key, out G ) ) continue;
				var By = new Dictionary<string, Queue<int>>(); for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
				int[] InOf = a.L.Want.Select( t => By[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue() ).ToArray();
				a.Kin = G.Select( g => g.Select( n => InOf[n] ).ToArray() ).ToList();
				if( !a.Strip || !a.Right ) continue;
				int nA = a.Apart( a.K ), nA0 = nA; nWas += nA; if( nA == 0 ) continue;
				s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); int N = a.K.Count; long nAsked = 0;
				Func<List<int>, bool> Take = O => {
					int n = a.Apart( O ); if( n > nA ) return false;
					int[] R = new int[N]; for( int z = 0; z < N; z++ ) R[a.K[z]] = Array.IndexOf( a.L.In[a.K[z]], a.P[z][0] );
					if( !Ru.Valid( O.ToArray(), R ) ) return false;
					var P = O.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList();
					nAsked++; if( _Wrong( a, P, true ) != 0 ) return false;
					a.P = P; a.K = O; nA = n; return true;
				};
				Func<int[], int[], List<int>> Joined = ( g, Seq ) => { int nAnchor = a.K.IndexOf( g[0] ); var S = new HashSet<int>( Seq ); var O = new List<int>(); for( int p = 0; p < N; p++ ) { if( p == nAnchor ) O.AddRange( Seq ); else if( !S.Contains( a.K[p] ) ) O.Add( a.K[p] ); } return O; };
				for( int nPass = 0; nPass < 3 && nA > 0; nPass++ ) foreach( int[] g in a.Kin ) {
					int[] at = g.Select( k => a.K.IndexOf( k ) ).ToArray(); if( at.Max() - at.Min() == g.Length - 1 ) continue;
					int nB = nA; var Now = g.OrderBy( k => a.K.IndexOf( k ) ).ToArray();
					foreach( int nAnchor in g ) { foreach( int[] Seq in new[] { Now, g, g.Reverse().ToArray() } ) { var g2 = new[] { nAnchor }; if( Take( Joined( g2, Seq ) ) && nA < nB ) break; } if( nA < nB ) break; }
				}
				// (the walk: a face or a parent's pieces moved, never more apart than before)
				for( long n = 0; n < nMax * 30 && nAsked < nMax && nA > 0; n++ ) {
					var O = a.K.ToList(); int nKind = Rng.Next( 6 );
					int[] g = a.Kin[Rng.Next( a.Kin.Count )]; if( Rng.Next( 4 ) > 0 ) { var Ap = a.Kin.Where( q => { int[] at = q.Select( k => a.K.IndexOf( k ) ).ToArray(); return at.Max() - at.Min() != q.Length - 1; } ).ToList(); if( Ap.Count > 0 ) g = Ap[Rng.Next( Ap.Count )]; }
					if( nKind < 2 ) O = Joined( new[] { g[Rng.Next( g.Length )] }, g.OrderBy( k => Rng.Next() ).ToArray() );
					else if( nKind < 4 ) { int p = Rng.Next( N ), q = nKind == 2 ? Rng.Next( N ) : Math.Max( 0, Math.Min( N - 1, p + Rng.Next( 9 ) - 4 ) ); int k = O[p]; O.RemoveAt( p ); O.Insert( q, k ); }
					else if( nKind == 4 ) { int nAt = O.IndexOf( g[0] ), nTo = Math.Max( 0, Math.Min( N - g.Length, nAt + Rng.Next( 21 ) - 10 ) ); var S = O.Where( k => g.Contains( k ) ).ToList(); O.RemoveAll( k => g.Contains( k ) ); O.InsertRange( nTo, S ); }
					else { int k = g[Rng.Next( g.Length )], p = O.IndexOf( k ), q = Math.Max( 0, Math.Min( N - 1, p + Rng.Next( 21 ) - 10 ) ); O.RemoveAt( p ); O.Insert( q, k ); }
					Take( O );
				}
				nIs += nA; a.Mended = nA < nA0;
				if( bSay ) Console.WriteLine( "  {0} ({1} triangles): parents apart {2} -> {3}, {4} orders asked", a.Key, N, nA0, nA, nAsked );
			}
			s_Open = null;
		}
		static void _ParentCheck("""),
("public bool Strip, Right, Solved;","public bool Strip, Right, Solved, Mended;"),
('				if( Opt( "-parents" ) > 0 ) {','				if( Opt( "-kin" ) > 0 ) s_sParents = asArgs[Opt( "-kin" ) + 1];\n				if( Opt( "-parents" ) > 0 ) {'),
("			s_Open = null;\n			Console.WriteLine( \"{0}: {1} lists, {2} from the store","			s_Open = null;\n			if( s_sParents != null ) {\n				int nWas = 0, nIs = 0; _Kin( All, s_sParents, 3000, bSay, ref nWas, ref nIs ); Console.WriteLine( \"{0}: parents' pieces apart in the lists: {1} -> {2}\", sWorld, nWas, nIs );\n				// (kept for the next time)\n				if( All.Any( a => a.Mended ) ) { foreach( LJ a in All.Where( a => a.Mended ) ) { string l = _Line( a ); Have[a.Key] = l.Split( new[] { ' ' }, 4 )[3]; } File.WriteAllLines( sStore, Have.OrderBy( h => h.Key, StringComparer.Ordinal ).Select( h => \"#! listorder \" + h.Key + \" \" + h.Value ) ); }\n			}\n			Console.WriteLine( \"{0}: {1} lists, {2} from the store"),
])
