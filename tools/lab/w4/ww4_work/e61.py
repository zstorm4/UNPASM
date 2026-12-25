exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("			foreach( string k in Kinds ) {\n				List<long> Order = Orders[k]; var Pieces = PiecesOf;\n","			{ int nOut = 0; foreach( string k in Kinds ) { var Pos = new Dictionary<long, int>(); for( int i = 0; i < Orders[k].Count; i++ ) Pos[Orders[k][i]] = i; foreach( var L in Ch[k] ) { int nLast = -1; foreach( long i in L ) { int p; int q = Pos[Key.TryGetValue( i, out p ) ? -1L - p : i]; if( q < nLast ) nOut++; nLast = Math.Max( nLast, q ); } } } Console.WriteLine( \"{0}: {1} triangles of the volumes' orders out of it in the one order\", sWorld, nOut ); }\n			foreach( string k in Kinds ) {\n				List<long> Order = Orders[k]; var Pieces = PiecesOf;\n"),
])
