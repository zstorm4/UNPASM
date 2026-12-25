		// T index -> its parent's number (the pieces of one triangle of the world's, in whatever volumes)...
		static Dictionary<int, int> _ParentOf( string sFile, List<LJ> All ) {
			var Of = new Dictionary<int, int>(); int nPar = 0;
			var By = new Dictionary<string, List<LJ>>(); foreach( LJ a in All ) { string k = a.L.M.Vol + "." + a.L.M.Compiled; List<LJ> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new List<LJ>(); h.Add( a ); }
			foreach( var h in By.Values ) h.Sort( ( p, q ) => int.Parse( p.Key.Substring( p.Key.LastIndexOf( '.' ) + 1 ) ).CompareTo( int.Parse( q.Key.Substring( q.Key.LastIndexOf( '.' ) + 1 ) ) ) );
			var InOf = new Dictionary<LJ, int[]>();
			foreach( LJ a in All ) { var Q = new Dictionary<string, Queue<int>>(); for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> z; if( !Q.TryGetValue( q, out z ) ) Q[q] = z = new Queue<int>(); z.Enqueue( k ); } InOf[a] = a.L.Want.Select( t => Q[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue() ).ToArray(); }
			foreach( string l in File.ReadAllLines( sFile ) ) {
				foreach( string s in l.Split( '\t' )[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) {
					string[] p = s.Split( '.' ); int n = int.Parse( p[2] ); List<LJ> h; if( !By.TryGetValue( p[0] + "." + p[1], out h ) ) continue;
					foreach( LJ a in h ) { if( n < a.L.Want.Count ) { int i = a.T[InOf[a][n]]; if( i >= 0 ) Of[i] = nPar; break; } n -= a.L.Want.Count; }
				}
				nPar++;
			}
			return Of;
		}

		// The volumes' orders are parts of one: a triangle cut between two volumes stands in both, so what comes first in one comes first in the other.
		// Triangles that do not are moved, in either volume, while every list stays retail's and no chart is lost...
		static void _Tie( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, long nMax, string sWorld, bool bSay ) {
			var Par = _ParentOf( sFile, Ls ); var Rng = new Random( 11 ); var Rl = new Dictionary<LJ, Rule>();
			var Own = All.ToDictionary( m => m, m => { var d = new Dictionary<int, List<int>>(); for( int n = 0; n < m.Tris; n++ ) { int p; if( Par.TryGetValue( m.First + n, out p ) ) { List<int> l; if( !d.TryGetValue( p, out l ) ) d[p] = l = new List<int>(); l.Add( n ); } } return d; } );
			var Pairs = new List<Tuple<Mat, Mat, List<int>>>();
			foreach( var g in All.GroupBy( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) ) ) { var L = g.ToList(); for( int i = 0; i < L.Count; i++ ) for( int j = 0; j < i; j++ ) { var S = Own[L[i]].Keys.Where( p => Own[L[j]].ContainsKey( p ) ).ToList(); if( S.Count > 1 ) Pairs.Add( Tuple.Create( L[i], L[j], S ) ); } }
			var At = new Dictionary<Mat, Dictionary<int, int>>();
			Action<Mat> Look = m => { int[] an = new int[m.Tris]; for( int k = 0; k < m.Tris; k++ ) an[m.M[k]] = k; At[m] = Own[m].ToDictionary( kv => kv.Key, kv => kv.Value.Min( n => an[n] ) ); };
			foreach( Mat m in All ) Look( m );
			Func<Tuple<Mat, Mat, List<int>>, List<int[]>, int> Inv = ( t, Out ) => { var a = At[t.Item1]; var b = At[t.Item2]; var S = t.Item3.OrderBy( p => a[p] ).ToList(); int n = 0; for( int i = 1; i < S.Count; i++ ) for( int j = 0; j < i; j++ ) if( b[S[j]] > b[S[i]] ) { n++; if( Out != null ) Out.Add( new[] { S[j], S[i] } ); } return n; };
			var Cost = Pairs.ToDictionary( t => t, t => Inv( t, null ) ); var ByMat = new Dictionary<Mat, List<Tuple<Mat, Mat, List<int>>>>();
			foreach( var t in Pairs ) foreach( Mat m in new[] { t.Item1, t.Item2 } ) { List<Tuple<Mat, Mat, List<int>>> l; if( !ByMat.TryGetValue( m, out l ) ) ByMat[m] = l = new List<Tuple<Mat, Mat, List<int>>>(); l.Add( t ); }
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			int nE = Cost.Values.Sum(), nE0 = nE, nPairs0 = Cost.Values.Count( c => c > 0 ); long nAsked = 0, nTook = 0;
			for( long n = 0; n < nMax && nE > 0; n++ ) {
				var Off = Pairs.Where( t => Cost[t] > 0 ).ToList(); var tp = Off[Rng.Next( Off.Count )]; var Bad = new List<int[]>(); Inv( tp, Bad ); int[] pq = Bad[Rng.Next( Bad.Count )];
				// (pq[0] is before pq[1] in Item1, after it in Item2)
				bool b1 = Rng.Next( 2 ) == 0; Mat m = b1 ? tp.Item1 : tp.Item2; int nEarly = b1 ? pq[0] : pq[1], nLate = b1 ? pq[1] : pq[0];		// (in m nEarly stands before nLate and should not)
				var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepW = m.Wish.ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End; var KeepH = m.Hot; int[] KeepP = m.Prio;
				int iE = m.First + Own[m][nEarly][0], iL = m.First + Own[m][nLate][0]; LJ a = m.Two ? null : m.Mine.FirstOrDefault( l => l.T.Contains( iE ) && l.T.Contains( iL ) ); bool bDone = false;
				if( a == null ) {
					if( Rng.Next( 3 ) > 0 ) { foreach( int q in Own[m][nEarly] ) foreach( int p in Own[m][nLate] ) m.Wish.Add( Tuple.Create( p, q ) ); }
					else { int[] P2 = m.Prio == null ? Enumerable.Range( 0, m.Tris ).Select( z => z * 1000 ).ToArray() : (int[])m.Prio.Clone(); int zE = Own[m][nEarly].Min( z => P2[z] ), zL = Own[m][nLate].Min( z => P2[z] ); foreach( int z in Own[m][nLate] ) P2[z] = zE - 1; if( Rng.Next( 2 ) == 0 ) foreach( int z in Own[m][nEarly] ) P2[z] = zL + 1; m.Prio = P2; }
					bDone = true;
				} else if( a.Strip ) {
					int N = a.K.Count; Rule Ru; if( !Rl.TryGetValue( a, out Ru ) ) { s_Open = null; Rl[a] = Ru = new Rule( a, a.L.In.ToArray() ); }
					var gE = a.K.Where( k => { int p; return Par.TryGetValue( a.T[k], out p ) && p == nEarly; } ).ToList(); var gL = a.K.Where( k => { int p; return Par.TryGetValue( a.T[k], out p ) && p == nLate; } ).ToList(); var O = a.K.ToList();
					int nKind = Rng.Next( 8 );
					if( nKind < 3 ) { O.RemoveAll( k => gE.Contains( k ) ); O.InsertRange( O.IndexOf( gL[gL.Count - 1] ) + 1 + (nKind == 2 ? Rng.Next( Math.Max( 1, O.Count - O.IndexOf( gL[gL.Count - 1] ) ) ) : 0), gE ); }
					else if( nKind < 6 ) { O.RemoveAll( k => gL.Contains( k ) ); int nTo = O.IndexOf( gE[0] ); O.InsertRange( nKind == 5 ? Rng.Next( nTo + 1 ) : nTo, gL ); }
					else {
						// (or what stands between them, or anything, moved a little, to come to it another way)
						int lo = Math.Min( O.IndexOf( gE[0] ), O.IndexOf( gL[0] ) ), hi = Math.Max( O.IndexOf( gE[0] ), O.IndexOf( gL[0] ) ); int p = nKind == 6 ? lo + Rng.Next( hi - lo + 1 ) : Rng.Next( N ); int k0 = O[p], pk; var gK = Par.TryGetValue( a.T[k0], out pk ) ? O.Where( k => { int z; return Par.TryGetValue( a.T[k], out z ) && z == pk; } ).ToList() : new List<int> { k0 };
						O.RemoveAll( k => gK.Contains( k ) ); O.InsertRange( Math.Max( 0, Math.Min( O.Count, p + Rng.Next( 15 ) - 7 ) ), gK );
					}
					int[] R = new int[N]; for( int z = 0; z < N; z++ ) R[a.K[z]] = Math.Max( 0, Array.IndexOf( a.L.In[a.K[z]], a.P[z][0] ) );
					if( a.Right && !Ru.Valid( O.ToArray(), R ) ) continue;
					if( a.Apart( O ) > a.Apart( a.K ) ) continue;
					var Pn = O.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList();
					nAsked++; if( a.Right && _Wrong( a, Pn, true ) != 0 ) continue;
					a.P = Pn; a.K = O; bDone = true;
				}
				if( !bDone ) continue;
				bool bTake = false;
				if( m.Run() && m.Forced + m.BackForced <= nF + nB ) {
					var AtWas = At[m]; Look( m ); int nNew = nE; var C2 = new Dictionary<Tuple<Mat, Mat, List<int>>, int>(); foreach( var t in ByMat[m] ) { int c = Inv( t, null ); C2[t] = c; nNew += c - Cost[t]; }
					if( nNew <= nE ) {
						Lk.Put( m ); int nOff = Lk.Off( m.Vol, m.Of, null );
						if( nOff <= OffOf[m.Vol] ) { OffOf[m.Vol] = nOff; bTake = true; nTook++; nE = nNew; foreach( var kv in C2 ) Cost[kv.Key] = kv.Value; }
					}
					if( !bTake ) At[m] = AtWas;
				}
				if( !bTake ) { for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } m.Wish = KeepW; m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; m.Hot = KeepH; m.Prio = KeepP; Lk.Put( m ); }
			}
			Console.WriteLine( "{0}: triangles cut between volumes, pairs in another order there: {1} -> {2} ({3} -> {4} pairs of materials; {5} orders asked, {6} changes taken)", sWorld, nE0, nE, nPairs0, Cost.Values.Count( c => c > 0 ), nAsked, nTook );
			if( bSay ) foreach( var t in Pairs.Where( t => Cost[t] > 0 ).OrderByDescending( t => Cost[t] ).Take( 20 ) ) Console.WriteLine( "    {0}.{1} and {2}.{3} {4}: {5} of {6} shared", t.Item1.Vol, t.Item1.Mtl, t.Item2.Vol, t.Item2.Mtl, x.F.Segments[t.Item1.Seg].Materials[t.Item1.Mtl].Layers[0].Texnames[0], Cost[t], t.Item3.Count );
		}

