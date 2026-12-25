exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("				Console.WriteLine( \"  {0} {1} {2}: {3} triangles, {4} strips{8}: {5}","""				if( P == null && bWrong ) {
					// (the order the right lists of its kind give the cut triangles they share with it; what stands between those goes with the one before it)
					string sK = KindOrder.FullKey( a.L.M.M ); int nC; var Rank = _Rank( x, All.Where( q => q != a && KindOrder.FullKey( q.L.M.M ) == sK && (q.Strip ? _WrongOf( q ) == 0 : true) ).Select( q => q.K.Select( k => q.T[k] ).Where( i => i >= 0 && !x.T[i].Back ).ToList() ), Par, null, new Random( 1 ), out nC );
					int[] Key = new int[a.K.Count]; int nLast = -1, nShared = 0; foreach( int k in a.K ) { int p, r; if( a.T[k] >= 0 && Par.TryGetValue( a.T[k], out p ) && Rank.TryGetValue( -1L - p, out r ) ) { nLast = r; nShared++; } Key[k] = nLast; }
					var Ord = Enumerable.Range( 0, a.K.Count ).OrderBy( z => Key[a.K[z]] ).ThenBy( z => z ).ToArray(); int[] At2 = new int[a.K.Count]; for( int z = 0; z < Ord.Length; z++ ) At2[a.K[Ord[z]]] = z;
					string s2; P = _SolveUnits( a, Par, Cu, nRuns, a.K.Count + 7, out s2, k => At2[k] ); sSay += "; by the " + nShared + " pieces other lists place: " + s2;
				}
				Console.WriteLine( "  {0} {1} {2}: {3} triangles, {4} strips{8}: {5}"""),
("		static void _UnitsAll( World x,","		static int _WrongOf( LJ a ) { if( a.IsWrong < 0 ) { s_Open = null; a.IsWrong = _Wrong( a, a.P, true ); s_Open = null; } return a.IsWrong; }\n		static void _UnitsAll( World x,"),
("public bool Strip, Right, Solved, Mended;","public int IsWrong = -1; public bool Strip, Right, Solved, Mended;"),
])
