		// A list of 12 or more triangles that kept no strip is what the stripper left over: its strips, all too short to keep, one after
		// the other as they were committed.  So the compiled list tells how far an order is right (the triangles that come out in their
		// places from the first on), and the order is looked for by moves that keep the first uses and the collision data right...
		static List<int[]> _SolveBare( LJ a, long nMax, int nSeed, out long nRuns, out int nBestPrefix ) {
			nRuns = 0; nBestPrefix = 0;
			_OpenList( a );
			int N = a.L.Want.Count, nLo = StripOrder.LastLo; int[][] F = a.L.Want.ToArray(); int[] anFix = new int[N], anPk = new int[N], anAt = new int[N];
			var Pk = new Dictionary<int, int>();
			for( int i = 0; i < N; i++ ) {
				int[] h; anFix[i] = -1; anPk[i] = -1;
				if( s_Info.TryGetValue( Decompile._RotKey( F[i][0], F[i][1], F[i][2] ), out h ) && h != null ) { anFix[i] = Array.IndexOf( F[i], h[2] ); int p; if( !Pk.TryGetValue( h[0], out p ) ) Pk[h[0]] = p = Pk.Count; anPk[i] = p; anAt[i] = h[1]; }
			}
			// (the list's own vertices in their order: the number each comes in as)
			int[] anOwn = F.SelectMany( f => f ).Where( v => v >= nLo ).Distinct().OrderBy( v => v ).ToArray(); var Nth = new Dictionary<int, int>(); for( int i = 0; i < anOwn.Length; i++ ) Nth[anOwn[i]] = i;
			int[][] V = F.Select( f => f.Select( v => { int n; return Nth.TryGetValue( v, out n ) ? n : -1; } ).ToArray() ).ToArray();
			int[] Last = new int[Math.Max( 1, Pk.Count )];
			// (does face i come next where nNext vertices are in; its turn)
			Func<int, int, int, int> Turn = ( i, nNext, r0 ) => {
				int nNew = 0; for( int k = 0; k < 3; k++ ) if( V[i][k] >= nNext ) nNew++;
				if( nNew == 0 ) return anFix[i] >= 0 ? anFix[i] : r0;
				for( int t = 0; t < 3; t++ ) {
					int r = anFix[i] >= 0 ? anFix[i] : (r0 + t) % 3, n = nNext; bool b = true;
					for( int k = 0; k < 3; k++ ) { int v = V[i][(r + k) % 3]; if( v >= nNext ) { if( v != n ) { b = false; break; } n++; } }
					if( b ) return r;
					if( anFix[i] >= 0 ) break;
				}
				return -1;
			};
			Func<int[], int[], bool> Valid = ( O, R ) => {
				for( int p = 0; p < Last.Length; p++ ) Last[p] = -1;
				int nNext = 0;
				for( int k = 0; k < N; k++ ) {
					int i = O[k];
					if( anPk[i] >= 0 ) { if( anAt[i] < Last[anPk[i]] ) return false; Last[anPk[i]] = anAt[i]; }
					int r = Turn( i, nNext, R[i] ); if( r < 0 ) return false; R[i] = r;
					for( int c = 0; c < 3; c++ ) if( V[i][c] >= nNext ) nNext = V[i][c] + 1;
				}
				return true;
			};
			Func<int[], int[], List<int[]>> Make = ( O, R ) => O.Select( i => new[] { F[i][R[i]], F[i][(R[i] + 1) % 3], F[i][(R[i] + 2) % 3] } ).ToList();
			long nWhole = (long)N * 100000 + N; var Rng = new Random( nSeed );
			for( int nStart = 0; nRuns < nMax && nStart < 400; nStart++ ) {
				// (a first valid order: those free to come next, drawn; from the compiled order the first time)
				int[] O = null, R = new int[N];
				for( int nTry = 0; nTry < 200 && O == null; nTry++ ) {
					var Left = Enumerable.Range( 0, N ).ToList(); var Out = new List<int>(); int nNext = 0; R = Enumerable.Range( 0, N ).Select( i => nStart == 0 ? 0 : Rng.Next( 3 ) ).ToArray();
					while( Left.Count > 0 ) {
						var Can = Left.Where( i => (anPk[i] < 0 || !Left.Any( j => j != i && anPk[j] == anPk[i] && anAt[j] < anAt[i] )) && Turn( i, nNext, R[i] ) >= 0 ).ToList();
						if( Can.Count == 0 ) break;
						int g = nStart == 0 && nTry == 0 ? Can[0] : Can[Rng.Next( Can.Count )]; R[g] = Turn( g, nNext, R[g] ); for( int c = 0; c < 3; c++ ) if( V[g][c] >= nNext ) nNext = V[g][c] + 1;
						Out.Add( g ); Left.Remove( g );
					}
					if( Left.Count == 0 ) O = Out.ToArray();
				}
				if( O == null ) return null;
				long nCur = StripOrder.ScoreNow( Make( O, R ) ); nRuns++;
				double fT = 1.5; long nSince = 0; long nTop = nCur; long nMiss = 0;
				for( long n = 0; nRuns < nMax && nCur < nWhole; n++ ) {
					int[] O2 = (int[])O.Clone(), R2 = (int[])R.Clone();
					int nKind = Rng.Next( 10 );
					if( nKind < 6 ) { int p = Rng.Next( N ), q = nKind < 3 ? Math.Max( 0, Math.Min( N - 1, p + Rng.Next( 13 ) - 6 ) ) : Rng.Next( N ); if( p == q ) continue; int t = O2[p]; if( p < q ) Array.Copy( O, p + 1, O2, p, q - p ); else Array.Copy( O, q, O2, q + 1, p - q ); O2[q] = t; }
					else if( nKind < 8 ) { int p = Rng.Next( N ), q = Rng.Next( N ); if( p == q ) continue; O2[p] = O[q]; O2[q] = O[p]; }
					else if( nKind == 8 ) { int nLen = 2 + Rng.Next( 6 ); if( nLen >= N ) continue; int p = Rng.Next( N - nLen + 1 ), q = Rng.Next( N - nLen + 1 ); var L = O.ToList(); var B = L.GetRange( p, nLen ); L.RemoveRange( p, nLen ); L.InsertRange( q, B ); O2 = L.ToArray(); }
					else { int i = Rng.Next( N ); if( anFix[i] >= 0 ) continue; R2[i] = (R2[i] + 1 + Rng.Next( 2 )) % 3; }
					if( ++nMiss > 200000 ) break;
					if( !Valid( O2, R2 ) ) continue;
					nMiss = 0;
					long nNow = StripOrder.ScoreNow( Make( O2, R2 ) ); nRuns++; nSince++;
					double fD = (nNow - nCur) / 100000.0;
					if( fD >= 0 || Rng.NextDouble() < Math.Exp( fD / fT ) ) { O = O2; R = R2; nCur = nNow; }
					if( nCur > nTop ) { nTop = nCur; nSince = 0; }
					fT = Math.Max( 0.15, fT * 0.9995 );
					if( nSince > 4000 + 200 * N ) break;
				}
				nBestPrefix = Math.Max( nBestPrefix, (int)(nTop / 100000) );
				if( nCur == nWhole ) return Make( O, R );
			}
			return null;
		}

