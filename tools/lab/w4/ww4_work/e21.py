exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("return Now.Fits( _Chart( n, b ) ) && !BadSeed.Contains( First + n + (b ? Tris : 0) ); }","int i = First + n + (b ? Tris : 0); HashSet<RChart> r; return Now.Fits( _Chart( n, b ) ) && !BadSeed.Contains( i ) && (!Req.TryGetValue( i, out r ) || r.All( c => Now.Begun.Contains( c ) )); }\n			public Dictionary<int, HashSet<RChart>> Req;		// (and those that would take a neighbour of another chart's along, unless that chart is begun before)"),
("_Chart( n, false ) != null && !BadSeed.Contains( First + n ) ).GroupBy(","_Chart( n, false ) != null && !Now.Begun.Contains( _Chart( n, false ) ) && _Begins( n, false, Now ) ).GroupBy("),
("var Fit = Mt.Skip( k + 1 ).Where( n => !BadSeed.Contains( First + n + Tris ) ).GroupBy(","var Fit = Mt.Skip( k + 1 ).Where( n => _Chart( n, true ) != null && !Now.Begun.Contains( _Chart( n, true ) ) && _Begins( n, true, Now ) ).GroupBy("),
("			// (lab: a triangle's sharers,","""			// What must be begun before a triangle may begin its chart, with the links as they stand: the charts of the neighbours it would take along...
			public void Needs( RChart c, int nVol, Dictionary<int, RChart> Of, HashSet<int> BadSeed, Dictionary<int, HashSet<RChart>> Req ) {
				var T = x.T; var Now = new Dictionary<int, HashSet<RChart>>(); var Short = new List<int>();
				foreach( int i in c.Tris ) {
					float[] n0 = T[i].N; int nAxis = LightPack._Axis( n0 ); var Set = new HashSet<int> { i }; var Todo = new Stack<int>(); Todo.Push( i ); var R = new HashSet<RChart>(); bool bLone = false;
					while( Todo.Count > 0 ) {
						int k = Todo.Pop();
						for( int e = 0; e < 3; e++ ) {
							int j = E[k][e]; if( j < 0 || T[j].Unlit || T[j].Vol != nVol || Set.Contains( j ) ) continue;
							float[] m = T[j].N; if( !(n0[0] * m[0] + n0[1] * m[1] + n0[2] * m[2] > 0.9f) || LightPack._Axis( m ) != nAxis ) continue;
							RChart d; if( !Of.TryGetValue( j, out d ) ) { bLone = true; continue; }
							if( d != c ) { R.Add( d ); continue; }
							Set.Add( j ); Todo.Push( j );
						}
					}
					if( Set.Count != c.Tris.Count || bLone ) Short.Add( i );
					Now[i] = R;
				}
				if( Short.Count < c.Tris.Count ) foreach( int i in Short ) BadSeed.Add( i );
				foreach( var kv in Now ) if( kv.Value.Count > 0 ) Req[kv.Key] = kv.Value; else Req.Remove( kv.Key );
			}
			// (lab: a triangle's sharers,"""),
("var BadSeed = new HashSet<int>(); foreach","var BadSeed = new HashSet<int>(); var Req = new Dictionary<int, HashSet<RChart>>(); foreach"),
("BadSeed = BadSeed, Begin = Pg,","BadSeed = BadSeed, Req = Req, Begin = Pg,"),
("				if( bRead && nOff0 > 0 ) {\n","				for( int nPass = 0, nLast = int.MaxValue; bRead && nPass < 6; nPass++ ) {\n					int nHere = Lk.Off( nVol, Of, null ); if( nHere == 0 || nHere >= nLast ) break; nLast = nHere;\n"),
("foreach( int i in Lk.BadSeeds( c, nVol, Of, true ) ) if( BadSeed.Add( i ) ) foreach( Mat m in Ms ) if( i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) ) Again.Add( m );","{ Lk.Needs( c, nVol, Of, BadSeed, Req ); foreach( int i in c.Tris ) foreach( Mat m in Ms ) if( i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) ) Again.Add( m ); }"),
])
