exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("			int nE = Cost.Values.Sum(), nE0 = nE, nPairs0 = Cost.Values.Count( c => c > 0 ); long nAsked = 0, nTook = 0;\n			for( long n = 0; n < nMax && nE > 0; n++ ) {\n","""			int nE = Cost.Values.Sum(), nE0 = nE, nPairs0 = Cost.Values.Count( c => c > 0 ), nCirc = -1, nCirc0 = -1; long nAsked = 0, nTook = 0;
			// (two by two the volumes can agree and three of them not: then each is held against one order made from all of them, made anew each round)
			for( int nRound = 0; nRound < 40; nRound++ ) {
				if( nRound > 0 ) {
					nCirc = 0; Pairs.Clear(); Cost.Clear(); ByMat.Clear();
					foreach( var g in All.GroupBy( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) ) ) {
						var To = new Dictionary<long, HashSet<long>>(); var In = new Dictionary<long, int>(); var Fst = new Dictionary<long, int>();
						foreach( Mat m in g ) { long nLast = 0; bool b0 = true; foreach( int i in m.M ) { int p; long nd = Par.TryGetValue( m.First + i, out p ) ? -1L - p : m.First + i; if( !In.ContainsKey( nd ) ) { In[nd] = 0; To[nd] = new HashSet<long>(); Fst[nd] = Fst.Count; } if( !b0 && nd != nLast && To[nLast].Add( nd ) ) In[nd]++; nLast = nd; b0 = false; } }
						var Free = new SortedDictionary<int, long>(); foreach( var kv in In ) if( kv.Value == 0 ) Free[Fst[kv.Key]] = kv.Key; var Rank = new Dictionary<int, int>(); var Done = new HashSet<long>(); int nHere = 0;
						while( Done.Count < In.Count ) {
							long nd; if( Free.Count > 0 ) { var f = Free.First(); nd = f.Value; Free.Remove( f.Key ); }
							else { nHere++; var W = In.Where( q => !Done.Contains( q.Key ) ).ToList(); int nMin = W.Min( q => q.Value ); W = W.Where( q => q.Value == nMin ).ToList(); nd = W[Rng.Next( W.Count )].Key; }
							if( !Done.Add( nd ) ) continue; if( nd < 0 ) Rank[(int)(-1L - nd)] = Done.Count; foreach( long t in To[nd] ) if( --In[t] == 0 && !Done.Contains( t ) ) Free[Fst[t]] = t;
						}
						nCirc += nHere; if( nHere == 0 ) continue;
						Mat One = new Mat(); At[One] = Rank; foreach( Mat m in g ) if( Own[m].Count > 1 ) Pairs.Add( Tuple.Create( m, One, Own[m].Keys.ToList() ) );
					}
					if( nRound == 1 ) nCirc0 = nCirc;
					if( nCirc == 0 ) break;
					foreach( var t in Pairs ) { Cost[t] = Inv( t, null ); ByMat[t.Item1] = new List<Tuple<Mat, Mat, List<int>>> { t }; }
					nE = Cost.Values.Sum();
				}
			for( long n = 0; n < (nRound == 0 ? nMax : nMax / 20) && nE > 0; n++ ) {
"""),
("bool b1 = Rng.Next( 2 ) == 0; Mat m = b1","bool b1 = tp.Item2.x == null || Rng.Next( 2 ) == 0; Mat m = b1"),
("m.End = KeepE; m.Hot = KeepH; m.Prio = KeepP; Lk.Put( m ); }\n			}\n			Console.WriteLine( \"{0}: triangles cut between","m.End = KeepE; m.Hot = KeepH; m.Prio = KeepP; Lk.Put( m ); }\n			}\n				if( nRound == 0 ) { nPairs1 = Cost.Values.Count( c => c > 0 ); nE1 = nE; }\n			}\n			Console.WriteLine( \"{0}: triangles cut between"),
("({3} -> {4} pairs of materials; {5} orders asked, {6} changes taken)\", sWorld, nE0, nE, nPairs0, Cost.Values.Count( c => c > 0 ), nAsked, nTook );","({3} -> {4} pairs of materials; {5} orders asked, {6} changes taken); circles in the one order {7} -> {8}\", sWorld, nE0, nE1, nPairs0, nPairs1, nAsked, nTook, nCirc0, nCirc );"),
("nCirc = -1, nCirc0 = -1;","nCirc = -1, nCirc0 = -1, nPairs1 = 0, nE1 = 0;"),
("			if( bSay ) foreach( var t in Pairs.Where( t => Cost[t] > 0 )","			if( bSay ) foreach( var t in Pairs.Where( t => t.Item2.x != null && Cost[t] > 0 )"),
])
