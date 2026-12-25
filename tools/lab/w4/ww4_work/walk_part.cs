		// What a list's order has to keep whatever the stripper makes of it: its own vertices first used in their order, each collision
		// packet's triangles in the packet's order and from the packet's corners...
		class Rule {
			public int N; public int[] Fix, Pk, At; public int[][] V; int[] Last;
			public Rule( LJ a, int[][] F ) {
				_OpenList( a ); int nLo = StripOrder.LastLo; N = F.Length; Fix = new int[N]; Pk = new int[N]; At = new int[N]; var PkNo = new Dictionary<int, int>();
				for( int i = 0; i < N; i++ ) {
					int[] h; Fix[i] = -1; Pk[i] = -1;
					if( s_Info.TryGetValue( Decompile._RotKey( F[i][0], F[i][1], F[i][2] ), out h ) && h != null ) { Fix[i] = Array.IndexOf( F[i], h[2] ); int p; if( !PkNo.TryGetValue( h[0], out p ) ) PkNo[h[0]] = p = PkNo.Count; Pk[i] = p; At[i] = h[1]; }
				}
				int[] anOwn = F.SelectMany( f => f ).Where( v => v >= nLo ).Distinct().OrderBy( v => v ).ToArray(); var Nth = new Dictionary<int, int>(); for( int i = 0; i < anOwn.Length; i++ ) Nth[anOwn[i]] = i;
				V = F.Select( f => f.Select( v => { int n; return Nth.TryGetValue( v, out n ) ? n : -1; } ).ToArray() ).ToArray(); Last = new int[Math.Max( 1, PkNo.Count )];
			}
			public int Turn( int i, int nNext, int r0 ) {
				int nNew = 0; for( int k = 0; k < 3; k++ ) if( V[i][k] >= nNext ) nNew++;
				if( nNew == 0 ) return Fix[i] >= 0 ? Fix[i] : r0;
				for( int t = 0; t < 3; t++ ) {
					int r = Fix[i] >= 0 ? Fix[i] : (r0 + t) % 3, n = nNext; bool b = true;
					for( int k = 0; k < 3; k++ ) { int v = V[i][(r + k) % 3]; if( v >= nNext ) { if( v != n ) { b = false; break; } n++; } }
					if( b ) return r;
					if( Fix[i] >= 0 ) break;
				}
				return -1;
			}
			public bool Valid( int[] O, int[] R ) {
				for( int p = 0; p < Last.Length; p++ ) Last[p] = -1;
				int nNext = 0;
				for( int k = 0; k < N; k++ ) {
					int i = O[k];
					if( Pk[i] >= 0 ) { if( At[i] < Last[Pk[i]] ) return false; Last[Pk[i]] = At[i]; }
					int r = Turn( i, nNext, R[i] ); if( r < 0 ) return false; R[i] = r;
					for( int c = 0; c < 3; c++ ) if( V[i][c] >= nNext ) nNext = V[i][c] + 1;
				}
				return true;
			}
		}

		// Many orders give a list as retail has it, and the charts take one of them: from the one found, triangles moved while every list
		// of the material stays retail's, never to more charts out of place or not retail's...
		static int _Walk( Mat m, Links Lk, int nVol, Dictionary<int, RChart> Of, int nMax, bool bSay ) {
			var Ls = m.Mine.Where( a => a.Strip && a.Right ).ToList(); if( Ls.Count == 0 || m.Two ) return 0;
			var Rl = new Dictionary<LJ, Rule>(); var Bad = new List<int>(); var Rng = new Random( m.First * 31 + m.Tris );
			Lk.Put( m ); int nOff = Lk.Off( nVol, Of, Bad ), nF = m.Forced, nF0 = nF, nOff0 = nOff; long nAsked = 0; int nRight = 0, nTried = 0;
			var Hot = new List<int>(); Action Heat = () => {
				Hot.Clear(); foreach( int n in m.Hot ) Hot.Add( n + m.First );
				if( m.Forced == 0 ) foreach( int i in Bad.Distinct() ) { Hot.Add( i ); Hot.AddRange( Lk.To[i] ); }
				Hot = Hot.Where( i => i >= m.First && i < m.First + m.Tris ).Distinct().ToList();
			};
			Heat();
			while( nAsked < nMax && nTried < nMax * 40 && (nF > 0 || nOff > 0) && Hot.Count > 0 ) {
				nTried++;
				LJ a = Ls[Rng.Next( Ls.Count )]; int N = a.K.Count; Rule Ru; if( !Rl.TryGetValue( a, out Ru ) ) Rl[a] = Ru = new Rule( a, a.L.In.ToArray() );
				var New = Enumerable.Range( 0, N ).ToList(); int p = Rng.Next( N ), q = Rng.Next( N );
				if( Rng.Next( 4 ) > 0 ) { int t = Hot[Rng.Next( Hot.Count )]; int z = a.K.FindIndex( k => a.T[k] == t ); if( z < 0 ) continue; if( Rng.Next( 2 ) == 0 ) p = z; else q = z; }
				if( Rng.Next( 3 ) == 0 ) q = Math.Max( 0, Math.Min( N - 1, p + Rng.Next( 9 ) - 4 ) );
				int nKind = Rng.Next( 8 ), nTurnAt = -1, nTurn = 0;
				if( nKind < 5 ) { if( p == q ) continue; New.RemoveAt( p ); New.Insert( q, p ); if( Rng.Next( 3 ) == 0 ) { nTurnAt = q; nTurn = 1 + Rng.Next( 2 ); } }
				else if( nKind == 5 ) { if( p == q ) continue; New[p] = q; New[q] = p; }
				else if( nKind == 6 ) { int nLen = 2 + Rng.Next( 5 ); if( p + nLen > N ) continue; var B = New.GetRange( p, nLen ); New.RemoveRange( p, nLen ); New.InsertRange( Math.Min( q, New.Count ), B ); }
				else { nTurnAt = p; nTurn = 1 + Rng.Next( 2 ); }
				// (the first uses and the packets, before the stripper is asked)
				int[] O = New.Select( z => a.K[z] ).ToArray(), R = new int[N]; for( int z = 0; z < N; z++ ) R[a.K[z]] = Array.IndexOf( a.L.In[a.K[z]], a.P[z][0] );
				if( nTurnAt >= 0 ) { int k = O[nTurnAt]; if( Ru.Fix[k] >= 0 ) { if( nKind == 7 ) continue; } else R[k] = (R[k] + nTurn) % 3; }
				if( !Ru.Valid( O, R ) ) continue;
				var P = O.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList();
				nAsked++;
				if( _Wrong( a, P, true ) != 0 ) continue;
				nRight++;
				var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepM = m.M; int nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End; var KeepH = m.Hot;
				a.P = P; a.K = O.ToList();
				if( m.Run() && m.Forced <= nF ) {
					Lk.Put( m ); var Bad2 = new List<int>(); int nNow = Lk.Off( nVol, Of, Bad2 );
					if( m.Forced < nF || nNow <= nOff ) { if( m.Forced < nF || nNow < nOff ) { nF = m.Forced; nOff = nNow; } Bad = Bad2; Heat(); continue; }
				}
				for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; }
				m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; m.Hot = KeepH; Lk.Put( m );
			}
			if( bSay ) Console.WriteLine( "    walk {0}.{1} {2}: charts out of place {3} -> {4}, triangles not in retail's {5} -> {6}: {7} orders asked, {8} right", nVol, m.Mtl, m.x.F.Segments[m.Seg].Materials[m.Mtl].Layers[0].Texnames[0], nF0, nF, nOff0, nOff, nAsked, nRight );
			return nOff;
		}

