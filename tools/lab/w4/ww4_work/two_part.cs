		// A two-sided material's lists: each has its fronts and, after them, the backs of the other fronts, all in the one order the source has them in; pasm
		// strips (or leaves) both lists from that.  One order of the fronts, whole triangles and cut ones' pieces, for both lists at once...
		class Two2 { public LJ A; public Rule Ru; public object[] Open; public Dictionary<string, int[]> Info; public int[] Pred; public int Own; public bool Exact; }
		static bool _SolveTwo( World x, List<LJ> Mine, int nFirst, int nTris, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, long nMax, int nSeed, out string sSay ) {
			sSay = ""; var Rng = new Random( nSeed ); int nL = Mine.Count; var Q = new Two2[nL]; var FrontAt = new Tuple<int, int>[nTris]; var BackAt = new Tuple<int, int>[nTris];
			for( int l = 0; l < nL; l++ ) {
				LJ a = Mine[l]; s_Open = null; _OpenList( a ); Q[l] = new Two2 { A = a, Exact = !a.Strip }; Q[l].Ru = new Rule( a, a.L.In.ToArray() ); Q[l].Open = StripOrder.Snap(); Q[l].Info = s_Info;
				for( int k = 0; k < a.T.Count; k++ ) { int i = a.T[k] - nFirst; if( i < 0 || i >= 2 * nTris ) return false; if( i < nTris ) FrontAt[i] = Tuple.Create( l, k ); else BackAt[i - nTris] = Tuple.Create( l, k ); }
				// (what of a packet must stand before: the one right before it there, of the same side)
				int[] Pr = Enumerable.Repeat( -1, a.T.Count ).ToArray(); foreach( var g in Enumerable.Range( 0, a.T.Count ).Where( k => Q[l].Ru.Pk[k] >= 0 ).GroupBy( k => Q[l].Ru.Pk[k] * 2 + (a.T[k] - nFirst >= nTris ? 1 : 0) ) ) { int nLast = -1; foreach( int k in g.OrderBy( k => Q[l].Ru.At[k] ) ) { Pr[k] = nLast; nLast = k; } } Q[l].Pred = Pr;
				Q[l].Own = Enumerable.Range( 0, a.T.Count ).Where( k => a.T[k] - nFirst < nTris ).SelectMany( k => Q[l].Ru.V[k] ).DefaultIfEmpty( -1 ).Max() + 1;
			}
			s_Open = null; if( FrontAt.Any( t => t == null ) || BackAt.Any( t => t == null ) ) { sSay = "a side in no list"; return false; }
			// (a front begun at its corner r: the back begins at which of its own)
			Func<LJ, int, int, Vec3> Pos = ( a, k, c ) => a.L.Mesh.GetVertex( a.L.C.VB, a.L.In[k][c % 3] ).Pos; int[,] BackR = new int[nTris, 3];
			for( int i = 0; i < nTris; i++ ) for( int r = 0; r < 3; r++ ) { LJ a = Mine[FrontAt[i].Item1], b = Mine[BackAt[i].Item1]; Vec3 p = Pos( a, FrontAt[i].Item2, r + 1 ); BackR[i, r] = -1; for( int c = 0; c < 3; c++ ) { Vec3 q = Pos( b, BackAt[i].Item2, c ); if( Math.Abs( p.X - q.X ) + Math.Abs( p.Y - q.Y ) + Math.Abs( p.Z - q.Z ) < 0.001 ) BackR[i, r] = c; } if( BackR[i, r] < 0 ) { sSay = "a back not its front's"; return false; } }
			// (units: options of fronts one after another, each with its first corner)
			var U = new List<List<Tuple<int, int>[]>>(); var UPar = new List<int>(); var Done = new bool[nTris]; Func<int, int, bool> Fixed = ( i, r ) => { var f = FrontAt[i]; var b = BackAt[i]; int n = Q[f.Item1].Ru.Fix[f.Item2], m = Q[b.Item1].Ru.Fix[b.Item2]; if( Q[f.Item1].Exact || Q[b.Item1].Exact ) { } return (n < 0 || n == r) && (m < 0 || m == BackR[i, r]); };
			for( int i = 0; i < nTris; i++ ) {
				if( Done[i] ) continue; int p; Cut3 c; var O = new List<Tuple<int, int>[]>();
				if( Par.TryGetValue( nFirst + i, out p ) && Cu.TryGetValue( p, out c ) ) { for( int r = 0; r < 3; r++ ) { if( c.I[r] == null ) continue; var L = c.I[r].Zip( c.R[r], ( j, t ) => Tuple.Create( j - nFirst, t ) ).Where( t => t.Item1 >= 0 && t.Item1 < nTris ).ToArray(); if( L.All( t => Fixed( t.Item1, t.Item2 ) ) && !O.Any( q => q.SequenceEqual( L ) ) ) O.Add( L ); } if( O.Count > 0 && O.All( q => q.Any( t => t.Item1 == i ) ) ) { foreach( var t in O[0] ) Done[t.Item1] = true; U.Add( O ); UPar.Add( p ); continue; } O.Clear(); }
				for( int r = 0; r < 3; r++ ) if( Fixed( i, r ) ) O.Add( new[] { Tuple.Create( i, r ) } ); if( O.Count == 0 ) { sSay = "a triangle with no first corner for both sides"; return false; } Done[i] = true; U.Add( O ); UPar.Add( -1 );
			}
			int nU = U.Count; int[] NF = new int[nL], NB = new int[nL]; bool[][] In = Q.Select( q => new bool[q.A.T.Count] ).ToArray();
			Action Reset = () => { for( int l = 0; l < nL; l++ ) { NF[l] = 0; NB[l] = Q[l].Own; Array.Clear( In[l], 0, In[l].Length ); } };
			// (does the unit come next in both lists; bPut: and is put)
			Func<int, int, bool> Next = ( u, o ) => {
				var S = U[u][o]; int[] F2 = (int[])NF.Clone(), B2 = (int[])NB.Clone(); int nPut = 0; bool b = true;
				foreach( var t in S ) {
					var f = FrontAt[t.Item1]; Two2 q = Q[f.Item1]; int k = f.Item2; if( q.Pred[k] >= 0 && !In[f.Item1][q.Pred[k]] ) { b = false; break; } for( int e = 0; e < 3; e++ ) { int v = q.Ru.V[k][(t.Item2 + e) % 3]; if( v > F2[f.Item1] ) b = false; else if( v == F2[f.Item1] ) F2[f.Item1]++; } if( !b ) break;
					var g = BackAt[t.Item1]; q = Q[g.Item1]; int kb = g.Item2, rb = BackR[t.Item1, t.Item2]; if( q.Pred[kb] >= 0 && !In[g.Item1][q.Pred[kb]] ) { b = false; break; } for( int e = 0; e < 3; e++ ) { int v = q.Ru.V[kb][(rb + e) % 3]; if( v > B2[g.Item1] ) b = false; else if( v == B2[g.Item1] ) B2[g.Item1]++; } if( !b ) break;
					In[f.Item1][k] = true; In[g.Item1][kb] = true; nPut++;
				}
				if( !b ) { for( int z = 0; z < nPut; z++ ) { var f = FrontAt[S[z].Item1]; var g = BackAt[S[z].Item1]; In[f.Item1][f.Item2] = false; In[g.Item1][g.Item2] = false; } return false; }
				NF = F2; NB = B2; return true;
			};
			Func<int[], int[], bool> Ok = ( O, C ) => { Reset(); foreach( int u in O ) if( !Next( u, C[u] ) ) return false; return true; };
			Func<double[], int[], int[], bool> Lay = ( Rank, O, C ) => { Reset(); var Left = Enumerable.Range( 0, nU ).OrderBy( u => Rank[u] ).ToList(); int n = 0; while( Left.Count > 0 ) { bool bGot = false; for( int z = 0; z < Left.Count && !bGot; z++ ) for( int o = 0; o < U[Left[z]].Count && !bGot; o++ ) { int c = (C[Left[z]] + o) % U[Left[z]].Count; if( !Next( Left[z], c ) ) continue; C[Left[z]] = c; O[n++] = Left[z]; Left.RemoveAt( z ); bGot = true; } if( !bGot ) return false; } return true; };
			Func<int[], int[], int, bool, List<int[]>> Make = ( O, C, l, bK ) => { var P = new List<int[]>(); for( int s = 0; s < 2; s++ ) foreach( int u in O ) foreach( var t in U[u][C[u]] ) { var f = s == 0 ? FrontAt[t.Item1] : BackAt[t.Item1]; if( f.Item1 != l ) continue; int r = s == 0 ? t.Item2 : BackR[t.Item1, t.Item2]; int[] v = Q[l].A.L.In[f.Item2]; P.Add( bK ? new[] { f.Item2 } : new[] { v[r], v[(r + 1) % 3], v[(r + 2) % 3] } ); } return P; };
			long nWhole = 0; foreach( Two2 q in Q ) nWhole += (long)q.A.T.Count * 100001;
			Func<int[], int[], long[]> Score = ( O, C ) => { long[] an = new long[nL]; for( int l = 0; l < nL; l++ ) { var P = Make( O, C, l, false ); if( Q[l].Exact ) { int n = 0, m = 0; while( n < P.Count && P[n].SequenceEqual( Q[l].A.L.Want[n] ) ) n++; for( int z = 0; z < P.Count; z++ ) if( P[z].SequenceEqual( Q[l].A.L.Want[z] ) ) m++; an[l] = (long)n * 100000 + m; } else { StripOrder.Restore( Q[l].Open ); an[l] = StripOrder.ScoreNow( P ); } } s_Open = null; return an; };
			// (starts: as either list has its triangles compiled)
			var WantAt = Q.Select( q => { var d = new Dictionary<string, int>(); for( int n = 0; n < q.A.L.Want.Count; n++ ) d[Decompile._RotKey( q.A.L.Want[n][0], q.A.L.Want[n][1], q.A.L.Want[n][2] )] = n; return q.A.L.In.Select( t => d[Decompile._RotKey( t[0], t[1], t[2] )] ).ToArray(); } ).ToArray();
			long nAsked = 0, nTop = 0; int nNoLay = 0; int[] UnitOf = new int[nTris]; for( int u = 0; u < nU; u++ ) foreach( var t in U[u][0] ) UnitOf[t.Item1] = u;
			for( int nStart = 0; nStart < 400 && nAsked < nMax; nStart++ ) {
				int[] O = new int[nU], C = new int[nU]; double[] Rank = new double[nU]; for( int u = 0; u < nU; u++ ) { var t = U[u][0][0]; var f = FrontAt[t.Item1]; var g = BackAt[t.Item1]; double w = nStart % 3 == 0 ? WantAt[f.Item1][f.Item2] : nStart % 3 == 1 ? WantAt[g.Item1][g.Item2] : t.Item1; Rank[u] = w + (nStart > 2 ? (Rng.NextDouble() - 0.5) * (nStart % 12) : 0); if( nStart > 2 ) C[u] = Rng.Next( U[u].Count ); }
				if( !Lay( Rank, O, C ) ) { if( ++nNoLay > 80 ) break; continue; }
				long[] Cur = Score( O, C ); nAsked++; long nCur = Cur.Sum(), nBest = nCur; long nSince = 0; double fT = 1.0;
				for( long n = 0; nAsked < nMax && nSince < 3000 + 60 * nU && n < 40 * nMax; n++ ) {
					if( nCur >= nWhole ) {
						var Keep = Mine.Select( a => Tuple.Create( a.P, a.K ) ).ToList(); bool b = true; for( int l = 0; l < nL; l++ ) { var P = Make( O, C, l, false ); s_Open = null; if( Q[l].Exact ? !P.Zip( Mine[l].L.Want, ( p, q ) => p.SequenceEqual( q ) ).All( z => z ) : _Wrong( Mine[l], P, true ) != 0 ) b = false; Mine[l].K = Make( O, C, l, true ).Select( t => t[0] ).ToList(); Mine[l].P = P; } s_Open = null;
						if( b ) { sSay = string.Format( "{0} units, start {1}, {2} runs", nU, nStart, nAsked ); return true; } for( int l = 0; l < nL; l++ ) { Mine[l].P = Keep[l].Item1; Mine[l].K = Keep[l].Item2; }
					}
					int[] O2 = (int[])O.Clone(), C2 = (int[])C.Clone(); int lh = Rng.Next( nL ); if( Cur[lh] >= (long)Q[lh].A.T.Count * 100001 ) lh = (lh + 1) % nL; int w = Math.Min( Q[lh].A.T.Count - 1, (int)(Cur[lh] / 100000) + (Rng.Next( 3 ) == 0 ? Rng.Next( 6 ) : 0) ), kw = Array.IndexOf( WantAt[lh], w ), ih = Q[lh].A.T[kw] - nFirst; if( ih >= nTris ) ih -= nTris;
					int nHot = Array.IndexOf( O, UnitOf[ih] ), nKind = Rng.Next( 10 ), p0 = Rng.Next( 10 ) < 6 ? nHot : Rng.Next( nU ), q0 = nKind < 5 ? Math.Max( 0, Math.Min( nU - 1, p0 + Rng.Next( 17 ) - 8 ) ) : Rng.Next( nU );
					if( nKind < 8 ) { if( p0 == q0 ) continue; int t = O2[p0]; if( p0 < q0 ) Array.Copy( O, p0 + 1, O2, p0, q0 - p0 ); else Array.Copy( O, q0, O2, q0 + 1, p0 - q0 ); O2[q0] = t; } else if( nKind == 8 ) { O2[p0] = O[q0]; O2[q0] = O[p0]; } else { int u = O[p0]; if( U[u].Count < 2 ) continue; C2[u] = (C2[u] + 1 + Rng.Next( U[u].Count - 1 )) % U[u].Count; }
					if( Rng.Next( 4 ) == 0 ) { int u = O2[q0]; C2[u] = Rng.Next( U[u].Count ); }
					if( !Ok( O2, C2 ) ) continue; long[] Now = Score( O2, C2 ); long nNow = Now.Sum(); nAsked++; nSince++;
					double fD = (nNow - nCur) / 100000.0; if( fD >= 0 || Rng.NextDouble() < Math.Exp( fD / fT ) ) { O = O2; C = C2; Cur = Now; nCur = nNow; } if( nCur > nBest ) { nBest = nCur; nSince = 0; } fT = Math.Max( 0.12, fT * 0.9996 );
				}
				nTop = Math.Max( nTop, nBest / 100000 );
			}
			sSay = string.Format( "{0} units, {1} runs, {2} of {3} in place, {4} starts with no order for both", nU, nAsked, nTop, Mine.Sum( a => a.T.Count ), nNoLay ); return false;
		}
		static void _TwosAll( World x, string sStore, string sFile, long nRuns, string sWorld ) {
			var All = _Work( x ); var Par = _ParentOf( sFile, All ); var Cu = _Cuts( x, All, sFile, Par, sWorld, false );
			foreach( var g in All.Where( a => a.Two ).GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ) ) {
				var Mine = g.ToList(); if( Mine.All( a => !a.Strip ) ) continue; s_Open = null; var W = System.Diagnostics.Stopwatch.StartNew(); string sSay;
				int i0 = Mine.SelectMany( a => a.T ).Min(); if( i0 < 0 ) continue; int nTris = Mine.Sum( a => a.T.Count ) / 2; bool b = _SolveTwo( x, Mine, i0, nTris, Par, Cu, nRuns, nTris, out sSay );
				Console.WriteLine( "  {0} {1} {2}: two-sided, {3} triangles: {4}, {5:0.0} s ({6})", sWorld, g.Key, Mine[0].L.M.Tex, nTris, b ? "SOLVED" : "left,", W.Elapsed.TotalSeconds, sSay );
				if( b ) foreach( LJ a in Mine.Where( a => a.Strip ) ) File.AppendAllText( sStore, _Line( a ) + "\n" );
			}
		}
		// The parents' pieces of a two-sided material as its fronts (KindOrder.Fronts), the triangle's corners with them...
		static void _ParFronts( World x, string sFile, string sOut, string sWorld ) {
			var All = _Work( x ); var By = All.GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ).ToDictionary( g => g.Key, g => g.OrderBy( a => int.Parse( a.Key.Substring( a.Key.LastIndexOf( '.' ) + 1 ) ) ).ToList() ); var NameOf = new Dictionary<int, string>(); var IdxOf = new Dictionary<string, int>();
			foreach( var kv in By ) { int n0 = 0; foreach( LJ a in kv.Value ) { var Q = new Dictionary<string, Queue<int>>(); for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> z; if( !Q.TryGetValue( q, out z ) ) Q[q] = z = new Queue<int>(); z.Enqueue( k ); } for( int n = 0; n < a.L.Want.Count; n++ ) { int[] t = a.L.Want[n]; int i = a.T[Q[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue()]; if( i >= 0 ) { NameOf[i] = kv.Key + "." + (n0 + n); IdxOf[kv.Key + "." + (n0 + n)] = i; } } n0 += a.L.Want.Count; } }
			var Front = new Dictionary<int, int>(); var F = new Dictionary<string, int>(); for( int i = 0; i < x.T.Count; i++ ) if( !x.T[i].Back ) F[x.T[i].Seg + "/" + x.T[i].Mtl + "/" + x.T[i].Index] = i; for( int i = 0; i < x.T.Count; i++ ) if( x.T[i].Back ) Front[i] = F[x.T[i].Seg + "/" + x.T[i].Mtl + "/" + x.T[i].Index];
			var Out = new List<string>(); var Had = new HashSet<string>(); int nTurned = 0, nTwice = 0, nMixed = 0;
			foreach( string l in File.ReadAllLines( sFile ) ) {
				string[] p = l.Split( '\t' ); var I = p[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( s => { int i; return IdxOf.TryGetValue( s, out i ) ? i : -1; } ).ToList(); int nB = I.Count( i => i >= 0 && x.T[i].Back );
				string sL = l; if( nB > 0 && nB < I.Count ) nMixed++; else if( nB > 0 ) { nTurned++; string[] q = p[0].Split( ' ' ); I = I.Select( i => Front[i] ).ToList(); sL = string.Join( " ", new[] { q[3], q[4], q[5], q[0], q[1], q[2], q[6], q[7], q[8] } ) + "\t" + string.Join( " ", I.Select( i => NameOf[i] ) ); }
				if( !Had.Add( string.Join( " ", I.OrderBy( i => i ) ) + (I.Contains( -1 ) ? l : "") ) ) { nTwice++; continue; } Out.Add( sL );
			}
			File.WriteAllLines( sOut, Out ); Console.WriteLine( "{0}: {1} parents by their backs, turned to the fronts; {2} of both sides at once; {3} there twice then, left out; {4} parents", sWorld, nTurned, nMixed, nTwice, Out.Count );
		}
