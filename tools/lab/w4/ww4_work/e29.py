exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		static void _ParentCheck(","""		// Whether the volumes' orders are parts of one order of the world's whole triangles, kind by kind: a parent cut between volumes ties them.  Circles: parents
		// that cannot all be so.  By the lists alone (each list's own order), and with the mixtures of the lists too...
		static void _WorldCheck( World x, string sFile, string sWorld, bool bSay ) {
			var All = _Work( x ); var Of = new Dictionary<int, int>(); int nPar = 0, nTied = 0;		// (T index -> parent)
			var By = new Dictionary<string, List<LJ>>(); foreach( LJ a in All ) { string k = a.L.M.Vol + "." + a.L.M.Compiled; List<LJ> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new List<LJ>(); h.Add( a ); }
			foreach( var h in By.Values ) h.Sort( ( p, q ) => int.Parse( p.Key.Substring( p.Key.LastIndexOf( '.' ) + 1 ) ).CompareTo( int.Parse( q.Key.Substring( q.Key.LastIndexOf( '.' ) + 1 ) ) ) );
			var InOf = new Dictionary<LJ, int[]>();
			foreach( LJ a in All ) { var Q = new Dictionary<string, Queue<int>>(); for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> z; if( !Q.TryGetValue( q, out z ) ) Q[q] = z = new Queue<int>(); z.Enqueue( k ); } InOf[a] = a.L.Want.Select( t => Q[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue() ).ToArray(); }
			foreach( string l in File.ReadAllLines( sFile ) ) {
				var Vols = new HashSet<int>();
				foreach( string s in l.Split( '\\t' )[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) {
					string[] p = s.Split( '.' ); int n = int.Parse( p[2] ); List<LJ> h; if( !By.TryGetValue( p[0] + "." + p[1], out h ) ) continue;
					foreach( LJ a in h ) { if( n < a.L.Want.Count ) { int i = a.T[InOf[a][n]]; if( i >= 0 ) { Of[i] = nPar; Vols.Add( a.Vol ); } break; } n -= a.L.Want.Count; }
				}
				nPar++; if( Vols.Count > 1 ) nTied++;
			}
			var Kong = KindOrder.KongOrder( x.F ); var KindOf = new Dictionary<int, string>();
			Func<int, long> Node = i => { int p; return Of.TryGetValue( i, out p ) ? 1000000000L + p : i; };
			for( int nWay = 0; nWay < 2; nWay++ ) {
				var To = new Dictionary<long, HashSet<long>>();
				Action<List<int>> Chain = L => { for( int k = 1; k < L.Count; k++ ) { long a = Node( L[k - 1] ), b = Node( L[k] ); if( a == b ) continue; HashSet<long> h; if( !To.TryGetValue( a, out h ) ) To[a] = h = new HashSet<long>(); h.Add( b ); } };
				if( nWay == 0 ) foreach( LJ a in All ) { var L = a.K.Select( k => a.T[k] ).Where( i => i >= 0 ).ToList(); foreach( var g in L.GroupBy( i => x.T[i].Seg * 100000L + x.T[i].Mtl * 2 + (x.T[i].Back ? 1 : 0) ) ) if( !g.First().Equals( -1 ) && !x.T[g.First()].Back ) Chain( g.ToList() ); }
				else foreach( var g in Enumerable.Range( 0, x.T.Count ).Where( i => !x.T[i].Back ).GroupBy( i => x.T[i].Seg * 100000L + x.T[i].Mtl ) ) Chain( g.ToList() );
				// (Tarjan)
				var Num = new Dictionary<long, int>(); var Low = new Dictionary<long, int>(); var On = new HashSet<long>(); var Path = new Stack<long>(); int nNum = 0, nStuck = 0, nGroups = 0, nMax = 0;
				foreach( long r in To.Keys.ToList() ) {
					if( Num.ContainsKey( r ) ) continue;
					var Call = new Stack<KeyValuePair<long, IEnumerator<long>>>(); Action<long> In = v => { Num[v] = Low[v] = ++nNum; Path.Push( v ); On.Add( v ); HashSet<long> h; Call.Push( new KeyValuePair<long, IEnumerator<long>>( v, (To.TryGetValue( v, out h ) ? h : new HashSet<long>()).ToList().GetEnumerator() ) ); };
					In( r );
					while( Call.Count > 0 ) {
						var c = Call.Peek(); long v = c.Key;
						if( c.Value.MoveNext() ) { long t = c.Value.Current; if( !Num.ContainsKey( t ) ) In( t ); else if( On.Contains( t ) ) Low[v] = Math.Min( Low[v], Num[t] ); continue; }
						Call.Pop(); if( Call.Count > 0 ) Low[Call.Peek().Key] = Math.Min( Low[Call.Peek().Key], Low[v] );
						if( Low[v] == Num[v] ) { int n = 0; long q; do { q = Path.Pop(); On.Remove( q ); n++; } while( q != v ); if( n > 1 ) { nStuck += n; nGroups++; nMax = Math.Max( nMax, n ); } }
					}
				}
				Console.WriteLine( "{0}: {1}: {2} parents, {3} between volumes; {4} triangles on {5} circles (largest {6})", sWorld, nWay == 0 ? "each list's order" : "with the mixtures", nPar, nTied, nStuck, nGroups, nMax );
			}
		}
		static void _ParentCheck("""),
('				if( Opt( "-parents" ) > 0 ) {','				if( Opt( "-world" ) > 0 ) { _WorldCheck( x, asArgs[Opt( "-world" ) + 1], sWorld, bAll ); return 0; }\n				if( Opt( "-parents" ) > 0 ) {'),
])
