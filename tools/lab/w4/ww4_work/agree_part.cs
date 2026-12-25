		// A cut triangle has one first corner in the source, so all its lists' pieces must come of the same one: where they do not, the lists made anew from the
		// corners they could share, their orders kept.  From there on s_Only holds each parent to what its lists agree on...
		static Dictionary<int, int> s_Only;
		static Dictionary<int, Dictionary<LJ, int>> _Bits( List<LJ> Ls, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu ) {
			var Out = new Dictionary<int, Dictionary<LJ, int>>();
			foreach( LJ a in Ls ) {
				if( a.Strip && !a.Right ) continue; HashSet<int> Mine = null;
				foreach( var g in a.K.Select( ( k, z ) => new { i = a.T[k], r = Array.IndexOf( a.L.In[k], a.P[z][0] ) } ).Where( z => z.i >= 0 && Par.ContainsKey( z.i ) ).GroupBy( z => Par[z.i] ) ) {
					Cut3 c; if( !Cu.TryGetValue( g.Key, out c ) ) continue; if( Mine == null ) Mine = new HashSet<int>( a.T ); int nBits = 0;
					for( int r = 0; r < 3; r++ ) { if( c.I[r] == null ) continue; var S = c.I[r].Zip( c.R[r], ( i, t ) => new { i, r = t } ).Where( z => Mine.Contains( z.i ) ).ToList(); if( S.Select( z => z.i ).SequenceEqual( g.Select( z => z.i ) ) && S.Select( z => z.r ).SequenceEqual( g.Select( z => z.r ) ) ) nBits |= 1 << r; }
					Dictionary<LJ, int> h; if( !Out.TryGetValue( g.Key, out h ) ) Out[g.Key] = h = new Dictionary<LJ, int>(); h[a] = nBits;
				}
			}
			return Out;
		}
		static void _Agree( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, string sWorld, bool bSay ) {
			s_Only = null; var Par = _ParentOf( sFile, Ls ); var Cu = _Cuts( x, Ls, sFile, Par, sWorld, false ); var B = _Bits( Ls, Par, Cu ); var Rng = new Random( 23 ); int nBad = 0, nDone = 0;
			s_Only = new Dictionary<int, int>(); foreach( var kv in B ) { int f = 7; foreach( int b in kv.Value.Values ) f &= b; if( f != 0 ) s_Only[kv.Key] = f; }
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			foreach( int p in B.Keys.Where( p => !s_Only.ContainsKey( p ) ).ToList() ) {
				nBad++; bool bGot = false; var With = B[p].Keys.ToList();
				foreach( int r in Enumerable.Range( 0, 3 ).Where( r => Cu[p].I[r] != null && Cu[p].Exact[r] ).OrderByDescending( r => With.Count( a => (B[p][a] & (1 << r)) != 0 ) ) ) {
					s_Only[p] = 1 << r; var Was = With.ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); bool bOk = true;
					var Ms = All.Where( m => m.Mine.Any( a => Was.ContainsKey( a ) ) ).ToList(); var MWas = Ms.Select( m => new { m, m.M, m.Forced, m.BackForced, m.End, m.Hot } ).ToList();
					foreach( LJ a in With.Where( a => (B[p][a] & (1 << r)) == 0 ) ) {
						if( !a.Strip ) { bOk = false; break; }
						int[] At = new int[a.K.Count]; for( int z = 0; z < a.K.Count; z++ ) At[a.K[z]] = z; Func<int, int> Hard = k => { int q; return a.T[k] >= 0 && Par.TryGetValue( a.T[k], out q ) && Cu.ContainsKey( q ) ? At[k] : -1; };
						List<int[]> P = null; string sSay; for( int n = 0; n < 6 && P == null; n++ ) { s_Open = null; P = _SolveUnits( a, Par, Cu, 400, Rng.Next( 100000 ), out sSay, k => At[k], n < 4 ? Hard : null ); } s_Open = null;
						if( P == null || !_Take( a, P ) ) { bOk = false; break; }
					}
					if( bOk ) { foreach( Mat m in Ms ) { int nF = m.Forced + m.BackForced; if( !m.Run() || m.Forced + m.BackForced > nF ) bOk = false; Lk.Put( m ); } foreach( int v in Ms.Select( m => m.Vol ).Distinct() ) if( Lk.Off( v, Ms.First( m => m.Vol == v ).Of, null ) > OffOf[v] ) bOk = false; }
					if( bOk ) { bGot = true; nDone++; break; }
					foreach( var kv in Was ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var q in MWas ) { q.m.M = q.M; q.m.Forced = q.Forced; q.m.BackForced = q.BackForced; q.m.End = q.End; q.m.Hot = q.Hot; Lk.Put( q.m ); } s_Only.Remove( p );
				}
				if( !bGot && bSay ) Console.WriteLine( "    parent {0}: no first corner for all its lists: {1}", p, string.Join( " ", B[p].Select( q => q.Key.Key + ":" + q.Value ) ) );
			}
			Console.WriteLine( "{0}: {1} cut triangles with no first corner their lists share, {2} given one", sWorld, nBad, nDone );
		}
