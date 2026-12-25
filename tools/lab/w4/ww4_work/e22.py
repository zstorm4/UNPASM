exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("Rank = int.MaxValue; public bool Whole = true; }","Rank = int.MaxValue; public bool Whole = true; public List<RChart> Under = new List<RChart>(); }		// (Under: those lower in its columns: begun after it they would lie buried)"),
("			public bool Fits( RChart c ) { int u, v; return _Place(","			public bool Fits( RChart c ) { int u, v; foreach( RChart d in c.Under ) if( !Begun.Contains( d ) ) return false; return _Place("),
("				var Of = new Dictionary<int, RChart>(); foreach( RChart c in C ) foreach","				foreach( RChart c in C ) foreach( RChart d in C ) if( d.V < c.V && d.U < c.U + c.W && c.U < d.U + d.W ) c.Under.Add( d );\n				var Of = new Dictionary<int, RChart>(); foreach( RChart c in C ) foreach"),
])
