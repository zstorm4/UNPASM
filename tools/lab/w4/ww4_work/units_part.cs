		// A list as the source had it: triangles whole and the pieces of cut ones, each cut one's pieces together and as the clipper files them from
		// one of its three corners...
		class Unit { public List<int[]> K = new List<int[]>(), R = new List<int[]>(); public int Par = -1; }
		static List<Unit> _Units( LJ a, Rule Ru, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu ) {
			var Out = new List<Unit>(); var Of = new Dictionary<int, int>(); for( int k = 0; k < a.T.Count; k++ ) if( a.T[k] >= 0 ) Of[a.T[k]] = k; var Done = new HashSet<int>();
			for( int k = 0; k < a.L.In.Count; k++ ) {
				if( Done.Contains( k ) ) continue; int p; Cut3 c; Unit u = new Unit();
				if( a.T[k] >= 0 && Par.TryGetValue( a.T[k], out p ) && Cu.TryGetValue( p, out c ) ) {
					u.Par = p; var All = new HashSet<string>();
					for( int r = 0; r < 3; r++ ) {
						var K = new List<int>(); var R = new List<int>(); for( int z = 0; z < c.I[r].Length; z++ ) { int q; if( Of.TryGetValue( c.I[r][z], out q ) ) { K.Add( q ); R.Add( c.R[r][z] ); } }
						if( K.Zip( R, ( q, t ) => Ru.Fix[q] < 0 || Ru.Fix[q] == t ).All( b => b ) && All.Add( string.Join( ",", K ) + "/" + string.Join( ",", R ) ) ) { u.K.Add( K.ToArray() ); u.R.Add( R.ToArray() ); }
					}
					if( u.K.Count > 0 && u.K.All( q => q.Contains( k ) ) ) { foreach( int q in u.K[0] ) Done.Add( q ); Out.Add( u ); continue; }
					u = new Unit();
				}
				Done.Add( k ); for( int r = 0; r < 3; r++ ) if( Ru.Fix[k] < 0 || Ru.Fix[k] == r ) { u.K.Add( new[] { k } ); u.R.Add( new[] { r } ); }
				Out.Add( u );
			}
			return Out;
		}
		static List<int[]> _SolveUnits( LJ a, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, long nMax, int nSeed, out string sSay ) {
			s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); List<Unit> U = _Units( a, Ru, Par, Cu ); int N = a.K.Count, nU = U.Count; var Rng = new Random( nSeed ); int[] Last = new int[Ru.Last.Length]; long nAsked = 0; int nTop = 0, nInvert = 0;
			// (does the unit come next as it is, nNext vertices in: what is in then, or -1; the packets' places kept in Last)
			Func<Unit, int, int, bool, int> Next = ( u, c, nNext, bPut ) => {
				int[] K = u.K[c], R = u.R[c]; var Mine = bPut ? null : new Dictionary<int, int>();
				for( int z = 0; z < K.Length; z++ ) {
					int k = K[z], pk = Ru.Pk[k];
					if( pk >= 0 ) { int nL = Last[pk], h; if( !bPut && Mine.TryGetValue( pk, out h ) ) nL = h; if( Ru.At[k] < nL ) return -1; if( bPut ) Last[pk] = Ru.At[k]; else Mine[pk] = Ru.At[k]; }
					for( int e = 0; e < 3; e++ ) { int v = Ru.V[k][(R[z] + e) % 3]; if( v > nNext ) return -1; if( v == nNext ) nNext++; }
				}
				return nNext;
			};
			// (each packet's triangles still to come: none may be passed over)
			var PkAll = new Dictionary<int, List<int>>(); for( int k = 0; k < N; k++ ) if( Ru.Pk[k] >= 0 ) { List<int> l; if( !PkAll.TryGetValue( Ru.Pk[k], out l ) ) PkAll[Ru.Pk[k]] = l = new List<int>(); l.Add( k ); } foreach( var l in PkAll.Values ) l.Sort( ( p, q ) => Ru.At[p].CompareTo( Ru.At[q] ) );
			Func<int[], int[], int[], bool> Lay = ( Rank, O, C ) => {
				for( int p = 0; p < Last.Length; p++ ) Last[p] = -1;
				var Left = Enumerable.Range( 0, nU ).OrderBy( u => Rank[u] ).ToList(); int nNext = 0, n = 0; bool[] abIn = new bool[N]; int[] anPk = new int[Last.Length];
				while( Left.Count > 0 ) {
					bool bGot = false;
					for( int z = 0; z < Left.Count && !bGot; z++ ) {
						Unit u = U[Left[z]];
						for( int c0 = 0; c0 < u.K.Count && !bGot; c0++ ) {
							int c = (C[Left[z]] + c0) % u.K.Count, nN = Next( u, c, nNext, false ); if( nN < 0 ) continue;
							// (the packets' next ones)
							bool b = true; var Mine = new HashSet<int>( u.K[c] ); foreach( int k in u.K[c] ) if( Ru.Pk[k] >= 0 ) { foreach( int q in PkAll[Ru.Pk[k]] ) { if( q == k ) break; if( !abIn[q] && !Mine.Contains( q ) ) { b = false; break; } } if( !b ) break; }
							if( !b ) continue;
							Next( u, c, nNext, true ); nNext = nN; foreach( int k in u.K[c] ) abIn[k] = true; O[n++] = Left[z]; C[Left[z]] = c; Left.RemoveAt( z ); bGot = true;
						}
					}
					if( !bGot ) return false;
				}
				return true;
			};
			Func<int[], int[], bool> Ok = ( O, C ) => { for( int p = 0; p < Last.Length; p++ ) Last[p] = -1; int nNext = 0; foreach( int u in O ) { nNext = Next( U[u], C[u], nNext, true ); if( nNext < 0 ) return false; } return true; };
			Func<int[], int[], List<int[]>> Make = ( O, C ) => { var P = new List<int[]>( N ); foreach( int u in O ) for( int z = 0; z < U[u].K[C[u]].Length; z++ ) { int[] t = a.L.In[U[u].K[C[u]][z]]; int r = U[u].R[C[u]][z]; P.Add( new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] } ); } return P; };
			int[] At = new int[N]; for( int p = 0; p < N; p++ ) At[a.K[p]] = p; int[] Base = U.Select( u => u.K[0].Min( k => At[k] ) * 16 ).ToArray();
			var WantAt = new Dictionary<string, int>(); for( int n = 0; n < N; n++ ) { int[] t = a.L.Want[n]; WantAt[Decompile._RotKey( t[0], t[1], t[2] )] = n; } int[] UnitOf = new int[N]; for( int u = 0; u < nU; u++ ) foreach( int k in U[u].K[0] ) { int[] t = a.L.In[k]; UnitOf[WantAt[Decompile._RotKey( t[0], t[1], t[2] )]] = u; }
			int[] Comp = U.Select( u => u.K[0].Min( k => { int[] t = a.L.In[k]; return WantAt[Decompile._RotKey( t[0], t[1], t[2] )]; } ) * 16 ).ToArray();
			sSay = nU + " units"; bool bBare = a.L.C.Strips.Count == 0; int nNoLay = 0;
			for( int nStart = 0; nStart < 200 && nAsked < nMax; nStart++ ) {
				int[] O = new int[nU], C = new int[nU], Rank = nStart % 2 == 0 ? (int[])Base.Clone() : (int[])Comp.Clone();
				if( nStart > 1 ) for( int u = 0; u < nU; u++ ) { if( Rng.Next( 4 ) == 0 ) Rank[u] += Rng.Next( 16 * 8 * nStart ) - 8 * 8 * nStart; C[u] = Rng.Next( U[u].K.Count ); }
				if( !Lay( Rank, O, C ) ) { nNoLay++; if( nNoLay > 60 ) break; continue; }
				List<int[]> P = Make( O, C ); nAsked++; if( _Wrong( a, P, true ) == 0 ) { sSay += ", start " + nStart; return P; }
				if( !bBare ) {
					// (the object meshes' search from this order)
					if( nInvert++ > 12 ) break;
					int[] Ids = P.Select( t => WantAt[Decompile._RotKey( t[0], t[1], t[2] )] ).ToArray(), Rot = new int[N]; for( int n = 0; n < N; n++ ) Rot[Ids[n]] = Array.IndexOf( a.L.Want[Ids[n]], P[n][0] );
					int[][] Info = a.L.Want.Select( t => { int[] h; return s_Info.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h ) ? h : null; } ).ToArray(); bool bGood; string sNote; List<int[]> R = null;
					StripInvert.StartPref = Ids; StripInvert.StartPrefRot = Rot;
					try { R = StripInvert.Solve( a.ListFaces, a.StripFaces, StripOrder.TargetStrips, StripOrder.LastLo, Info, 1500, nSeed + nStart, null, out bGood, out sNote ); } finally { StripInvert.StartPref = null; StripInvert.StartPrefRot = null; }
					s_Open = null; if( R != null && _Wrong( a, R, true ) == 0 ) { sSay += ", start " + nStart + " and the search"; return R; }
					sSay = nU + " units; " + sNote; continue;
				}
				long nCur = StripOrder.ScoreNow( P ), nBest = nCur; long nSince = 0; double fT = 1.0; long nWhole = (long)N * 100000 + N;
				for( long n = 0; nAsked < nMax && nSince < 6000 + 60 * nU && n < 40 * nMax; n++ ) {
					int[] O2 = (int[])O.Clone(), C2 = (int[])C.Clone(); int w = Math.Min( N - 1, (int)(nCur / 100000) + (Rng.Next( 3 ) == 0 ? Rng.Next( 6 ) : 0) ), nHot = Array.IndexOf( O, UnitOf[w] ), nKind = Rng.Next( 10 );
					int p0 = Rng.Next( 10 ) < 6 ? nHot : Rng.Next( nU ), q0 = nKind < 5 ? Math.Max( 0, Math.Min( nU - 1, p0 + Rng.Next( 17 ) - 8 ) ) : Rng.Next( nU );
					if( nKind < 8 ) { if( p0 == q0 ) continue; int t = O2[p0]; if( p0 < q0 ) Array.Copy( O, p0 + 1, O2, p0, q0 - p0 ); else Array.Copy( O, q0, O2, q0 + 1, p0 - q0 ); O2[q0] = t; } else if( nKind == 8 ) { O2[p0] = O[q0]; O2[q0] = O[p0]; } else { int u = O[p0]; if( U[u].K.Count < 2 ) continue; C2[u] = (C2[u] + 1 + Rng.Next( U[u].K.Count - 1 )) % U[u].K.Count; }
					if( Rng.Next( 4 ) == 0 ) { int u = O2[q0]; C2[u] = Rng.Next( U[u].K.Count ); }
					if( !Ok( O2, C2 ) ) continue;
					List<int[]> P2 = Make( O2, C2 ); long nNow = StripOrder.ScoreNow( P2 ); nAsked++; nSince++;
					double fD = (nNow - nCur) / 100000.0; if( fD >= 0 || Rng.NextDouble() < Math.Exp( fD / fT ) ) { O = O2; C = C2; nCur = nNow; if( nCur >= nWhole && _Wrong( a, P2, true ) == 0 ) { sSay += ", start " + nStart + ", " + nAsked + " runs"; return P2; } }
					if( nCur > nBest ) { nBest = nCur; nSince = 0; } fT = Math.Max( 0.12, fT * 0.9996 );
				}
				nTop = Math.Max( nTop, (int)(nBest / 100000) );
			}
			sSay += ", " + nAsked + " runs, " + nTop + " in place, " + nNoLay + " starts with no valid order"; return null;
		}
		static void _UnitsAll( World x, string sStore, string sFile, int nMaxT, long nRuns, string sWorld ) {
			var All = _Work( x ); var Par = _ParentOf( sFile, All ); var Cu = _Cuts( x, All, sFile, Par, sWorld, false );
			foreach( LJ a in All.Where( a => a.Strip ).OrderBy( a => a.K.Count ) ) {
				s_Open = null; if( _Wrong( a, a.P, true ) == 0 || a.K.Count > nMaxT ) continue;
				var W = System.Diagnostics.Stopwatch.StartNew(); string sSay; List<int[]> P = _SolveUnits( a, Par, Cu, nRuns, a.K.Count, out sSay );
				Console.WriteLine( "  {0} {1} {2}: {3} triangles, {4} strips: {5}, {6:0.0} s ({7})", sWorld, a.Key, a.L.M.Tex, a.K.Count, a.L.C.Strips.Count, P == null ? "left" : "SOLVED", W.Elapsed.TotalSeconds, sSay );
				if( P != null && _Take( a, P ) ) File.AppendAllText( sStore, _Line( a ) + "\n" );
			}
		}

