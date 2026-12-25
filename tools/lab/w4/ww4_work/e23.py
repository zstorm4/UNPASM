exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
(".Select( h => h.Key ).OrderBy( n => n ).ToList();",".Select( h => h.Key ).OrderBy( n => Prio == null ? n : Prio[n] ).ToList();"),
("			public List<int> M; public int Forced, BackForced;","			public int[] Prio;		// (which of the triangles free to come next goes first: null, as the source has them)\n			public List<int> M; public int Forced, BackForced;"),
("		static void _MergeAll(","""		// The lists say each its own order; how they lie among each other only the charts tell.  Other mixtures of a material's lists, drawn about
		// what is not retail's, kept where no more is off...
		static int _Mix( Mat m, Links Lk, int nVol, Dictionary<int, RChart> Of, int nMax, bool bSay ) {
			var Bad = new List<int>(); int nOff = Lk.Off( nVol, Of, Bad ), nOff0 = nOff, nTried = 0; var Rng = new Random( m.First * 17 + m.Tris );
			if( m.Mine.Count < 2 && !m.Two ) return nOff;
			Func<List<int>> Heat = () => Bad.Distinct().SelectMany( i => Lk.To[i].Concat( new[] { i } ) ).Distinct().Where( i => i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) ).Select( i => (i - m.First) % m.Tris ).Distinct().ToList();
			var Hot = Heat(); int[] Prio = Enumerable.Range( 0, m.Tris ).Select( n => n * 1000 ).ToArray();
			for( ; nTried < nMax && nOff > 0 && Hot.Count > 0; nTried++ ) {
				int[] P2 = (int[])Prio.Clone(); int nCh = 1 + Rng.Next( 4 );
				for( int k = 0; k < nCh; k++ ) { int n = Rng.Next( 5 ) > 0 ? Hot[Rng.Next( Hot.Count )] : Rng.Next( m.Tris ); P2[n] = Rng.Next( 4 ) == 0 ? -1 - Rng.Next( 1000 ) : Rng.Next( m.Tris * 1000 ); }
				var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End; var KeepH = m.Hot; int[] KeepP = m.Prio;
				m.Prio = P2;
				if( m.Run() && m.Forced + m.BackForced <= nF + nB ) {
					Lk.Put( m ); var B2 = new List<int>(); int nNow = Lk.Off( nVol, Of, B2 );
					if( nNow <= nOff ) { Prio = P2; if( nNow < nOff ) { nOff = nNow; } Bad = B2; Hot = Heat(); continue; }
				}
				m.Prio = KeepP; for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; m.Hot = KeepH; Lk.Put( m );
			}
			if( bSay ) Console.WriteLine( "    mixtures {0}.{1} {2}: triangles not in retail's {3} -> {4} ({5} tried)", nVol, m.Mtl, m.x.F.Segments[m.Seg].Materials[m.Mtl].Layers[0].Texnames[0], nOff0, nOff, nTried );
			return nOff;
		}

		static void _MergeAll("""),
("						foreach( Mat m in Ms.Where( m => Bd.Any( i => i >= m.First && i < m.First + m.Tris ) ).ToList() ) { if( nOff == 0 ) break;","						foreach( Mat m in Ms.Where( m => Bd.Any( i => i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) ) ).ToList() ) { if( nOff == 0 ) break; nOff = _Mix( m, Lk, nVol, Of, s_nWalk / 2, bSay ); if( nOff == 0 ) break;"),
])
