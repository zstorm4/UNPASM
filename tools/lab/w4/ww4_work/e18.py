p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def rep(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a); s=s.replace(a,b)
rep("			public List<Tuple<int, int>> Wish =","			public HashSet<int> BadSeed;		// (triangles that would begin their chart with another set than retail's: pasm asks each neighbour's normal against the first's)\n			bool _Begins( int n, bool b, Page Now ) { return Now.Fits( _Chart( n, b ) ) && !BadSeed.Contains( First + n + (b ? Tris : 0) ); }\n			public List<Tuple<int, int>> Wish =")
rep("if( nPick < 0 ) foreach( int n in Free ) if( Now.Fits( _Chart( n, false ) ) ) {","if( nPick < 0 ) foreach( int n in Free ) if( _Begins( n, false, Now ) ) {")
rep("var Fit = Enumerable.Range( 0, Tris ).Where( n => !abIn[n] ).GroupBy(","var Fit = Enumerable.Range( 0, Tris ).Where( n => !abIn[n] && _Chart( n, false ) != null && !BadSeed.Contains( First + n ) ).GroupBy(")
rep("if( Now.Fits( c ) ) { Now.Lay( c ); continue; }\n							var Fit = Mt.Skip( k + 1 ).GroupBy(","if( _Begins( Mt[k], true, Now ) ) { Now.Lay( c ); continue; }\n							var Fit = Mt.Skip( k + 1 ).Where( n => !BadSeed.Contains( First + n + Tris ) ).GroupBy(")
rep("			// (lab: a triangle's sharers,","""			// The triangles of a chart that would not begin it as retail has it: with the links as they stand (bLinks), or by the normals alone...
			public IEnumerable<int> BadSeeds( RChart c, int nVol, Dictionary<int, RChart> Of, bool bLinks ) {
				var T = x.T; var Bad = new List<int>(); var FirstAt = new Dictionary<RChart, int>();
				Func<RChart, int> At = d => { int n; if( !FirstAt.TryGetValue( d, out n ) ) FirstAt[d] = n = d.Tris.Min( i => Pos[i] ); return n; };
				foreach( int i in c.Tris ) {
					float[] n0 = T[i].N; int nAxis = LightPack._Axis( n0 );
					Func<int, bool> Near = j => { float[] m = T[j].N; return n0[0] * m[0] + n0[1] * m[1] + n0[2] * m[2] > 0.9f && LightPack._Axis( m ) == nAxis; };
					bool bBad = c.Tris.Any( j => j != i && !Near( j ) );
					if( !bBad && bLinks ) {
						var Set = new HashSet<int> { i }; var Todo = new Stack<int>(); Todo.Push( i );
						while( Todo.Count > 0 && !bBad ) { int k = Todo.Pop(); for( int e = 0; e < 3; e++ ) { int j = E[k][e]; RChart d; if( j < 0 || T[j].Unlit || T[j].Vol != nVol || Set.Contains( j ) || !Near( j ) ) continue; if( !Of.TryGetValue( j, out d ) || d != c ) { if( d != null && At( d ) < At( c ) ) continue; bBad = true; break; } Set.Add( j ); Todo.Push( j ); } }
						if( Set.Count != c.Tris.Count ) bBad = true;
					}
					if( bBad ) Bad.Add( i );
				}
				return Bad.Count == c.Tris.Count ? new List<int>() : Bad;
			}
			// (lab: a triangle's sharers,""")
rep("				var Ms = new List<Mat>();\n","				var Ms = new List<Mat>(); var BadSeed = new HashSet<int>(); foreach( RChart c in C ) foreach( int i in Lk.BadSeeds( c, nVol, Of, false ) ) BadSeed.Add( i );\n")
rep("Of = Of, Begin = Pg,","Of = Of, BadSeed = BadSeed, Begin = Pg,")
rep("				int nOff = !bRead ? 0 : _Link(","""				// (the charts still not retail's: those of their triangles that the links as they stand would not make them from)
				if( bRead && nOff0 > 0 ) {
					var Bd = new List<int>(); Lk.Off( nVol, Of, Bd ); var Again = new HashSet<Mat>();
					foreach( RChart c in Bd.Where( i => Of.ContainsKey( i ) ).Select( i => Of[i] ).Distinct().ToList() ) foreach( int i in Lk.BadSeeds( c, nVol, Of, true ) ) if( BadSeed.Add( i ) ) foreach( Mat m in Ms ) if( i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) ) Again.Add( m );
					foreach( Mat m in Ms ) if( Again.Contains( m ) ) {
						var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced; Page KeepE = m.End; int nWas = Lk.Off( nVol, Of, null );
						m.Run(); Lk.Put( m );
						if( m.Forced + m.BackForced > nF + nB || Lk.Off( nVol, Of, null ) > nWas ) { for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.End = KeepE; Lk.Put( m ); }
					}
				}
				int nOff = !bRead ? 0 : _Link(""")
open(p,'w',encoding='utf-8',newline='').write(s)
