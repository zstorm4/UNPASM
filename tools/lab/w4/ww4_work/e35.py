exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
# pick by priority overall
("						foreach( int n in Free ) { RChart c = _Chart( n, false ); if( c == null || Now.Begun.Contains( c ) ) { nPick = n; break; } }\n						if( nPick < 0 ) foreach","						// (with an order wished for, the first in it that may come, whether it begins a chart or not)\n						if( Prio != null ) foreach( int n in Free ) { RChart c = _Chart( n, false ); if( c == null || Now.Begun.Contains( c ) ) { nPick = n; break; } if( _Begins( n, false, Now ) ) { nPick = n; Now.Lay( c ); break; } }\n						if( nPick < 0 ) foreach( int n in Free ) { RChart c = _Chart( n, false ); if( c == null || Now.Begun.Contains( c ) ) { nPick = n; break; } }\n						if( nPick < 0 ) foreach"),
# graph by lists or by M
("						foreach( Mat m in g ) { long nLast = 0; bool b0 = true; foreach( int i in m.M ) {","						foreach( Mat m in g ) foreach( List<int> Seq in bLists ? m.Fronts() : new List<List<int>> { m.M } ) { long nLast = 0; bool b0 = true; foreach( int i in Seq ) {"),
("						nCirc += nHere; if( nHere == 0 ) continue;\n","						nCirc += nHere;\n						if( bLists ) foreach( Mat m in g ) RankOf[m] = Rank2;\n						if( nHere == 0 ) continue;\n"),
("var Rank = new Dictionary<int, int>(); var Done = new HashSet<long>(); int nHere = 0;","var Rank = new Dictionary<int, int>(); var Rank2 = new Dictionary<long, int>(); var Done = new HashSet<long>(); int nHere = 0;"),
("if( !Done.Add( nd ) ) continue; if( nd < 0 ) Rank","if( !Done.Add( nd ) ) continue; Rank2[nd] = Done.Count; if( nd < 0 ) Rank"),
("				if( nRound > 0 ) {\n					nCirc = 0;","				// (odd rounds: the lists alone make the order, and where they all agree each material's lists are laid together by it as far as the charts\n				// let them; even ones: the volumes' orders as they are then)\n				bool bLists = nRound % 2 == 1; var RankOf = new Dictionary<Mat, Dictionary<long, int>>();\n				if( nRound > 0 ) {\n					nCirc = 0;"),
("					if( nRound == 1 ) nCirc0 = nCirc;\n					if( nCirc == 0 ) break;\n","""					if( bSay ) Console.WriteLine( "    round {0}: {1} circles by {2}", nRound, nCirc, bLists ? "the lists alone" : "the volumes' orders" );
					if( nRound == 2 ) nCirc0 = nCirc;
					if( nCirc == 0 && !bLists ) break;
					if( nCirc == 0 ) {
						foreach( Mat m in All ) {
							Dictionary<long, int> R; if( !RankOf.TryGetValue( m, out R ) || Own[m].Count == 0 ) continue;
							var KeepM = m.M; int nF = m.Forced, nB = m.BackForced; Page KeepE = m.End; var KeepH = m.Hot; int[] KeepP = m.Prio; var KeepW = m.Wish.ToList(); var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList();
							m.Prio = Enumerable.Range( 0, m.Tris ).Select( i => { int p; return R[Par.TryGetValue( m.First + i, out p ) ? -1L - p : m.First + i]; } ).ToArray(); m.Wish.Clear();
							bool b = m.Run() && m.Forced + m.BackForced <= nF + nB; if( b ) { Lk.Put( m ); b = Lk.Off( m.Vol, m.Of, null ) <= OffOf[m.Vol]; }
							if( !b ) { m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.End = KeepE; m.Hot = KeepH; m.Prio = KeepP; m.Wish = KeepW; for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } Lk.Put( m ); nKept++; } else OffOf[m.Vol] = Lk.Off( m.Vol, m.Of, null );
							Look( m );
						}
						if( bSay ) Console.WriteLine( "      laid together by it; {0} materials left as they were", nKept );
						nKept = 0; continue;
					}
"""),
("nPairs1 = 0, nE1 = 0;","nPairs1 = 0, nE1 = 0, nKept = 0;"),
("			// (false: the wishes contradict the lists)\n			public bool Run() {","			// (its lists' orders, each the fronts alone; what is in no list by itself)\n			public List<List<int>> Fronts() {\n				var Out = new List<List<int>>(); var In = new HashSet<int>();\n				foreach( LJ a in Mine ) { var L = a.K.Select( k => a.T[k] - First ).Where( n => n >= 0 && n < Tris ).ToList(); foreach( int n in L ) In.Add( n ); if( L.Count > 0 ) Out.Add( L ); }\n				for( int n = 0; n < Tris; n++ ) if( !In.Contains( n ) ) Out.Add( new List<int> { n } );\n				return Out;\n			}\n			// (false: the wishes contradict the lists)\n			public bool Run() {"),
])
