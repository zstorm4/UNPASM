exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("			Console.WriteLine( \"{0}: parents in the clipper's order and corners: {1} of {2}","""			// (a two-sided triangle's back is cut by itself, begun at the corner after its front's: what its pieces say of the front's first corner)
			if( File.Exists( sFile + ".backs" ) ) {
				var ParB = _ParentOf( sFile + ".backs", All ); var CuB = _Cuts( x, All, sFile + ".backs", ParB, sWorld, false ); int nAsked = 0, nTold = 0, nAgainst = 0;
				foreach( var kv in _Bits( All.Where( a => a.Two ).ToList(), ParB, CuB ) ) {
					int nF = 7; foreach( int b in kv.Value.Values ) { int m = 0; for( int r = 0; r < 3; r++ ) if( (b & (1 << ((3 - r) % 3))) != 0 ) m |= 1 << r; nF &= m; }
					int nWas; if( !Fit.TryGetValue( kv.Key, out nWas ) || nWas < 0 ) nWas = 7; nAsked++; if( (nWas & nF) == 0 ) { nAgainst++; if( bSay ) Console.WriteLine( "  parent {0}: its fronts' pieces ask for corner {1}, its backs' for {2}", kv.Key, nWas, nF ); } else { if( (nWas & nF) != nWas ) nTold++; Fit[kv.Key] = nWas & nF; }
				}
				Console.WriteLine( "{0}: first corners by the backs' pieces: {1} two-sided cut triangles, {2} narrowed, {3} against their fronts", sWorld, nAsked, nTold, nAgainst );
			}
			Console.WriteLine( \"{0}: parents in the clipper's order and corners: {1} of {2}"""),
])
