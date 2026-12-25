exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("if( z != p && U[O[z]].Par >= 0 && Both( a, U[t].Par, U[O[z]].Par ) ) b = false;","if( z != p && U[O[z]].Par >= 0 && !bCross && Both( a, U[t].Par, U[O[z]].Par ) ) b = false;"),
("				for( long n = 0; Can.Count > 0 && n < nMax && !bDone; n++ ) {\n					LJ a = Can[Rng.Next( Can.Count )]; var S = St[a];","				for( long n = 0; Can.Count > 0 && n < nMax && !bDone; n++ ) {\n					// (in the second half cut triangles change places too: the lists that share them have to follow)\n					bool bCross = nOff > 0 && n > nMax / 2 && Mine.Count == 0;\n					LJ a = Can[Rng.Next( Can.Count )]; var S = St[a];"),
("SelectMany( m => m.Fronts().Select( L => L.Select( i => m.First + i ).ToList() ) ), Par, null, Rng, out nC ); if( nC > 0 ) bDone = false; }\n					if( bDone ) Mine.Add","SelectMany( m => m.Fronts().Select( L => L.Select( i => m.First + i ).ToList() ) ), Par, null, Rng, out nC ); if( nC > 0 ) bDone = bCross && _Follow( x, All.Where( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) == sKind ).ToList(), g.ToList(), Lk, Par, Cu, OffOf, Rng, ByC ); if( nC > 0 && bDone && bSay ) Console.WriteLine( \"      {0}: the lists that share its cut triangles followed\", g.Key ); }\n					if( bDone ) Mine.Add"),
("		static int s_nAlts = 1,","""		// The lists of a kind made to follow some of them, whose order stands: each that goes against it made anew by it, its own average and the charts kept.
		// False: they cannot, and all is as it was...
		static bool _Follow( World x, List<Mat> Ms, List<LJ> Fixed, Links Lk, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Dictionary<int, int> OffOf, Random Rng, Dictionary<XbCluster, LJ> ByC ) {
			var Lists = Ms.SelectMany( m => m.Mine ).Distinct().ToList(); var Was = Lists.ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); var MWas = Ms.Select( m => new { m, m.M, m.Forced, m.BackForced, m.End, m.Hot } ).ToList(); bool bOk = false; bool bB;
			for( int nRound = 0; nRound < 12 && !bOk; nRound++ ) {
				int nC; var Rank = _Rank( x, Fixed.Concat( Lists.Where( a => !Fixed.Contains( a ) ).OrderBy( a => Rng.Next() ) ).Select( a => a.K.Select( k => a.T[k] ).Where( i => i >= 0 && !x.T[i].Back ).ToList() ), Par, null, Rng, out nC ); if( nC == 0 ) { bOk = true; break; }
				// (the fixed ones' order first, the others' between)
				var RankF = _Rank( x, Fixed.Select( a => a.K.Select( k => a.T[k] ).Where( i => i >= 0 && !x.T[i].Back ).ToList() ), Par, null, Rng, out nC );
				foreach( LJ a in Lists.Where( q => !Fixed.Contains( q ) && q.Strip && q.Right ) ) {
					// (what the fixed lists share with it in their order, on the places those have here)
					var Sh = new List<int>(); foreach( int k in a.K ) { int p; if( a.T[k] >= 0 && Par.TryGetValue( a.T[k], out p ) && RankF.ContainsKey( -1L - p ) ) Sh.Add( k ); } bool bGoes = false; int nLast = -1; foreach( int k in Sh ) { int r = RankF[-1L - Par[a.T[k]]]; if( r < nLast ) bGoes = true; nLast = Math.Max( nLast, r ); } if( !bGoes ) continue;
					var To = Sh.Select( ( k, z ) => new { k, z } ).OrderBy( q => RankF[-1L - Par[a.T[q.k]]] ).ThenBy( q => q.z ).Select( q => q.k ).ToList(); var Set = new HashSet<int>( Sh ); int nS = 0; int[] At = new int[a.K.Count]; for( int z = 0; z < a.K.Count; z++ ) At[Set.Contains( a.K[z] ) ? To[nS++] : a.K[z]] = z;
					string sSay; List<int[]> P = _SolveUnits( a, Par, Cu, 200, Rng.Next( 100000 ), out sSay, k => At[k] ); if( P != null ) _Take( a, P );
				}
			}
			if( bOk ) foreach( var g in Lists.Where( a => !Fixed.Contains( a ) && !ReferenceEquals( a.P, Was[a].Item1 ) ).GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ) ) { LJ a0 = g.First(); if( _SumOff( a0.L.Mesh, a0.L.Mesh.Materials[a0.L.M.Compiled], c => ByC[c].P, out bB ) != 0 ) bOk = false; }
			if( bOk ) foreach( Mat m in Ms ) { int nF = m.Forced + m.BackForced; if( !m.Run() || m.Forced + m.BackForced > nF ) bOk = false; Lk.Put( m ); }
			if( bOk ) foreach( int v in Ms.Select( m => m.Vol ).Distinct() ) if( Lk.Off( v, Ms.First( m => m.Vol == v ).Of, null ) > OffOf[v] ) bOk = false;
			if( !bOk ) { foreach( var kv in Was ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var q in MWas ) { q.m.M = q.M; q.m.Forced = q.Forced; q.m.BackForced = q.BackForced; q.m.End = q.End; q.m.Hot = q.Hot; Lk.Put( q.m ); } }
			return bOk;
		}
		static int s_nAlts = 1,"""),
])
