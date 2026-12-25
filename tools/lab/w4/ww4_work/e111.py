exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("				nWas++; var Seen = new[] {","""				// (and how a material's two lists lie among each other: no average of its own tells, only this one; the cut triangles keep their order, the charts their places)
				for( int i = 0; i < Seq.Count; i++ ) if( AltsOf[i] != null && MatOf[i].Mine.Count > 1 && !MatOf[i].Two ) { var More = _Mixes( MatOf[i], AltsOf[i], Par, Lk, OffOf, 60, Rng ); AltsOf[i] = AltsOf[i].Concat( More ).ToList(); foreach( Alt q in More ) Seq[i].Add( _AltCorners( x, MatOf[i], q ) ); }
				nWas++; var Seen = new[] {"""),
("		static List<int[]> _UnOrders(","""		static List<Alt> _Mixes( Mat m, List<Alt> From, Dictionary<int, int> Par, Links Lk, Dictionary<int, int> OffOf, int nMost, Random Rng ) {
			var Out = new List<Alt>(); var Was = _AltOf( m.Mine, new List<Mat> { m } ); int nF = m.Forced, nB = m.BackForced; Page E = m.End; var H = m.Hot; int[] Pr = m.Prio; var Had = new HashSet<string>(); Func<List<int>, List<int>> Cut = M => { var L = new List<int>(); foreach( int n in M ) { int p; if( Par.TryGetValue( m.First + n, out p ) ) L.Add( n ); } return L; };
			Action<Alt> Set = A => { foreach( var kv in A.L ) if( m.Mine.Contains( kv.Key ) ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } m.M = A.M[m]; };
			for( int nTry = 0; nTry < nMost * 3 && Out.Count < nMost; nTry++ ) {
				Alt A = From[Rng.Next( From.Count )]; Set( A ); List<int> M0 = m.M, C0 = Cut( M0 ); int[] At = new int[m.Tris]; for( int z = 0; z < M0.Count; z++ ) At[M0[z]] = z * 8; double fBy = 8 * (1 << Rng.Next( 7 ));
				// (whole triangles moved, each list's in its order: a push that runs on along the list)
				foreach( LJ a in m.Mine ) { double fPush = 0; foreach( int k in a.K ) { int n = a.T[k] - m.First; if( n < 0 || n >= m.Tris ) continue; if( Par.ContainsKey( m.First + n ) ) { fPush = 0; continue; } if( Rng.Next( 6 ) == 0 ) fPush = (Rng.NextDouble() - 0.5) * 2 * fBy; At[n] += (int)fPush; } }
				m.Prio = At; m.Forced = nF; m.BackForced = nB; if( !m.Run() || m.Forced + m.BackForced > nF + nB || !Cut( m.M ).SequenceEqual( C0 ) || !Had.Add( string.Join( ",", m.M ) ) ) continue;
				Lk.Put( m ); if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) continue; Out.Add( new Alt { L = A.L, M = new Dictionary<Mat, List<int>>( A.M ) } ); Out[Out.Count - 1].M[m] = m.M;
			}
			Set( Was ); m.Forced = nF; m.BackForced = nB; m.End = E; m.Hot = H; m.Prio = Pr; Lk.Put( m ); return Out;
		}
		static List<int[]> _UnOrders("""),
])
