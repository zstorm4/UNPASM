		// The average position pasm keeps of a material is a sum in floats over its lists' corners, list after list, triangle after triangle as they came: its last
		// bits hang on the order.  How far (in steps of a float) the lists' orders are from retail's...
		static int _SumOff( XbMesh Mesh, XbMaterial Mt, Func<XbCluster, List<int[]>> OrderOf, out bool bBox ) {
			float fX = 0, fY = 0, fZ = 0; int n = 0; Vec3 Min = new Vec3( float.MaxValue, float.MaxValue, float.MaxValue ), Max = new Vec3( float.MinValue, float.MinValue, float.MinValue ); bBox = false;
			foreach( XbCluster c in Mt.Clusters ) { List<int[]> P = OrderOf( c ); if( P == null ) return -1; foreach( int[] f in P ) foreach( int i in f ) { Vec3 p = Decompile._VPos( Mesh, c.VB, i ); fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); n++; Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z ); Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z ); } }
			Vec3 A = Mt.AveragePos; float fInv = (float)(1f / (float)n);
			bBox = A.X == (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)) && A.Y == (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)) && A.Z == (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f));
			if( bBox ) return 0;
			Func<float, float, int> D = ( a, b ) => { int p = FBits.Of( a ), q = FBits.Of( b ); if( p < 0 ) p = int.MinValue - p; if( q < 0 ) q = int.MinValue - q; return (int)Math.Min( 1000L, Math.Abs( (long)p - q ) ); };
			return D( (float)(fX * fInv), A.X ) + D( (float)(fY * fInv), A.Y ) + D( (float)(fZ * fInv), A.Z );
		}
		static void _Sums( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, int nMax, string sWorld, bool bSay ) {
			var Par = _ParentOf( sFile, Ls ); var Cu = _Cuts( x, Ls, sFile, Par, sWorld, false ); var Rng = new Random( 3 ); var ByC = Ls.ToDictionary( a => a.L.C ); int nAll = 0, nBox = 0, nWrong = 0, nPut = 0, nFixed = 0; long nTotal = 0;
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			foreach( var g in Ls.GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ) ) {
				LJ a0 = g.First(); XbMesh Mesh = a0.L.Mesh; XbMaterial Mt = Mesh.Materials[a0.L.M.Compiled]; if( Mt.Clusters.Any( c => !ByC.ContainsKey( c ) ) ) continue;
				bool bBox; Func<XbCluster, List<int[]>> Now = c => ByC[c].P; int nOff = _SumOff( Mesh, Mt, Now, out bBox ); nAll++; if( bBox ) { nBox++; continue; } if( nOff == 0 ) continue;
				nWrong++; var Free = g.Where( a => a.Strip && a.Right && a.K.Count > 1 ).ToList(); if( Free.Count == 0 ) { nFixed++; if( bSay ) Console.WriteLine( "    sum {0} {1}: off by {2}, no list of it free", g.Key, a0.L.M.Tex, nOff ); continue; }
				var Ms = All.Where( m => m.Mine.Any( a => g.Contains( a ) ) ).ToList(); var Keep = Free.ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); int nBest = nOff; long nAsked = 0, nRight = 0, nHits = 0; bool bDone = false;
				// (each list as units, its state walked among retail's orders; two cut triangles keep their order, which the other volumes share)
				var St = new Dictionary<LJ, Tuple<List<Unit>, int[], int[], Rule>>();
				foreach( LJ a in Free ) {
					s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); List<Unit> U = _Units( a, Ru, Par, Cu ); int[] At = new int[a.K.Count]; for( int p = 0; p < a.K.Count; p++ ) At[a.K[p]] = p; int[] C = new int[U.Count]; bool bOk = true;
					for( int u = 0; u < U.Count && bOk; u++ ) { int c = 0; for( ; c < U[u].K.Count; c++ ) { bool b = true; for( int z = 0; z < U[u].K[c].Length && b; z++ ) { int k = U[u].K[c][z]; if( At[k] != At[U[u].K[c][0]] + z || a.P[At[k]][0] != a.L.In[k][U[u].R[c][z]] ) b = false; } if( b ) break; } if( c == U[u].K.Count ) bOk = false; else C[u] = c; }
					if( bOk ) St[a] = Tuple.Create( U, Enumerable.Range( 0, U.Count ).OrderBy( u => At[U[u].K[C[u]][0]] ).ToArray(), C, Ru );
				}
				var Can = Free.Where( a => St.ContainsKey( a ) && St[a].Item1.Count > 1 ).ToList();
				for( long n = 0; Can.Count > 0 && n < nMax * 40L && nAsked < nMax && !bDone; n++ ) {
					LJ a = Can[Rng.Next( Can.Count )]; var S = St[a]; List<Unit> U = S.Item1; int nU = U.Count; int[] O = (int[])S.Item2.Clone(), C = (int[])S.Item3.Clone(); Rule Ru = S.Item4;
					if( Rng.Next( 5 ) == 0 ) { int u = Rng.Next( nU ); if( U[u].K.Count < 2 || U[u].Par >= 0 ) continue; C[u] = (C[u] + 1 + Rng.Next( U[u].K.Count - 1 )) % U[u].K.Count; }
					else {
						int p = Rng.Next( nU ), q = Rng.Next( 3 ) > 0 ? Math.Max( 0, Math.Min( nU - 1, p + Rng.Next( 13 ) - 6 ) ) : Rng.Next( nU ); if( p == q ) continue; int t = O[p];
						if( U[t].Par >= 0 ) { bool b = true; for( int z = Math.Min( p, q ); z <= Math.Max( p, q ) && b; z++ ) if( z != p && U[O[z]].Par >= 0 ) b = false; if( !b ) continue; }
						if( p < q ) Array.Copy( S.Item2, p + 1, O, p, q - p ); else Array.Copy( S.Item2, q, O, q + 1, p - q ); O[q] = t;
					}
					var Ko = new List<int>(); int[] R = new int[a.K.Count]; foreach( int u in O ) for( int z = 0; z < U[u].K[C[u]].Length; z++ ) { int k = U[u].K[C[u]][z]; Ko.Add( k ); R[k] = U[u].R[C[u]][z]; }
					int[] R2 = (int[])R.Clone(); if( !Ru.Valid( Ko.ToArray(), R2 ) || !R2.SequenceEqual( R ) ) continue;
					var P = Ko.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList(); nAsked++; if( _Wrong( a, P, true ) != 0 ) continue;
					nRight++; St[a] = Tuple.Create( U, O, C, Ru ); a.P = P; a.K = Ko; int nNow = _SumOff( Mesh, Mt, Now, out bBox ); if( nNow > 0 ) continue;
					// (the sum is retail's: so are the charts still?)
					nHits++; var KeepM = Ms.Select( m => new { m, m.M, m.Forced, m.BackForced, m.End, m.Hot } ).ToList(); bDone = true;
					foreach( Mat m in Ms ) { int nF = m.Forced + m.BackForced; if( !m.Run() || m.Forced + m.BackForced > nF ) bDone = false; Lk.Put( m ); }
					if( bDone ) foreach( Mat m in Ms ) if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) bDone = false;
					if( !bDone ) foreach( var k in KeepM ) { k.m.M = k.M; k.m.Forced = k.Forced; k.m.BackForced = k.BackForced; k.m.End = k.End; k.m.Hot = k.Hot; Lk.Put( k.m ); }
				}
				nTotal += nAsked; if( bDone ) nPut++; else foreach( LJ a in Free ) { a.P = Keep[a].Item1; a.K = Keep[a].Item2; }
				if( bSay ) Console.WriteLine( "    sum {0} {1} ({2} triangles): off by {3}: {4} ({5} orders asked, {6} right, {7} with the sum)", g.Key, a0.L.M.Tex, g.Sum( a => a.K.Count ), nOff, bDone ? "put right" : "left", nAsked, nRight, nHits );
			}
			Console.WriteLine( "{0}: materials' average positions: {1} materials ({2} with the box's centre), {3} not retail's, {4} put right, {5} with no list free; {6} orders asked", sWorld, nAll, nBox, nWrong, nPut, nFixed, nTotal );
		}

