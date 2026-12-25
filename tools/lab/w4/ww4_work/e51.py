exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("			_Segs( x, All, Ls, Lk, Alts, Par, OffOf, Rng, sWorld, bSay );\n","""			// (and other mixtures of a material's lists, which its own average does not feel but the segment's does)
			if( s_nAlts > 1 ) foreach( Mat m in All ) {
				if( m.Mine.Count < 2 || !SegWants( m.Vol ) ) continue; string sKey = m.Mine[0].L.M.Vol + "." + m.Mine[0].L.M.Compiled; List<Alt> A; if( !Alts.TryGetValue( sKey, out A ) || A.Count == 0 ) continue; var Mix = new List<Alt>(); string sKind = KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ); var Kin = All.Where( q => KindOrder.FullKey( x.F.Segments[q.Seg].Materials[q.Mtl] ) == sKind ).ToList();
				var KeepM = new { m.M, m.Forced, m.BackForced, m.End, m.Hot, m.Prio }; int[] anAt = new int[m.Tris]; for( int k = 0; k < m.Tris; k++ ) anAt[m.M[k]] = k * 16;
				foreach( Alt a0 in A.ToList() ) for( int nTry = 0; nTry < 12 && Mix.Count < s_nAlts * 3; nTry++ ) {
					foreach( var kv in a0.L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } int[] Pr = (int[])anAt.Clone(); int nW = 1 + Rng.Next( 60 ); for( int k = 0; k < Pr.Length; k++ ) if( Rng.Next( 3 ) == 0 ) Pr[k] += Rng.Next( 16 * nW ) - 8 * nW; m.Prio = Pr;
					bool b = m.Run() && m.Forced + m.BackForced <= KeepM.Forced + KeepM.BackForced; if( b ) { Lk.Put( m ); b = Lk.Off( m.Vol, m.Of, null ) <= OffOf[m.Vol]; }
					if( b ) { int nC; _Rank( x, Kin.Select( q => q.M.Select( i => q.First + i ).ToList() ), Par, null, Rng, out nC ); b = nC == 0; }
					if( b && !A.Concat( Mix ).Any( q => q.M.ContainsKey( m ) && q.M[m].SequenceEqual( m.M ) && q.L.All( l => a0.L[l.Key].Item2.SequenceEqual( l.Value.Item2 ) ) ) ) Mix.Add( _AltOf( a0.L.Keys, new List<Mat> { m } ) );
				}
				foreach( var kv in A[0].L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } m.M = KeepM.M; m.Forced = KeepM.Forced; m.BackForced = KeepM.BackForced; m.End = KeepM.End; m.Hot = KeepM.Hot; m.Prio = KeepM.Prio; Lk.Put( m );
				if( A.All( q => q.M.Count == 1 ) ) A.AddRange( Mix );
			}
			_Segs( x, All, Ls, Lk, Alts, Par, OffOf, Rng, sWorld, bSay );
"""),
("static int s_nAlts = 1, s_nSegTries = 4000000;","static int s_nAlts = 1, s_nSegTries = 1000000;"),
])
