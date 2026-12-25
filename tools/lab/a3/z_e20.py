p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
a="			// (lab, UNPASM_CHAINTO=1:"
assert s.count(a)==1
s=s.replace(a,"""			// (lab, UNPASM_CHAINDUMP=<folder>: every list as a text: its faces as they stand by the VB's vertices, their places, packets, and the average wanted)
			if( Environment.GetEnvironmentVariable( "UNPASM_CHAINDUMP" ) != null ) {
				foreach( _SegCtx x in Ctxs ) foreach( _Redo q in x.Redos ) {
					_CList L = _MakeCList( Mesh, x, q );
					if( L == null ) continue;
					List<string> Out = new List<string>();
					_WithList( Mesh, L, () => Out.Add( "lo " + StripOrder.LastLo ) );
					Out.Add( "want " + string.Join( " ", L.Want[1].Select( v => v.ToString( "R" ) ) ) + " mul " + L.Mul[1].ToString( "R" ) );
					for( int t = 0; t < L.N; t++ ) Out.Add( string.Join( " ", L.O0[t] ) + " " + string.Join( " ", Enumerable.Range( t * 9, 9 ).Select( i => L.Pos[1][i].ToString( "R" ) ) ) + " " + (L.Info[t] == null ? "-1 -1 -1" : string.Join( " ", L.Info[t] )) );
					System.IO.File.WriteAllLines( System.IO.Path.Combine( Environment.GetEnvironmentVariable( "UNPASM_CHAINDUMP" ), Mesh.Name.Replace( ' ', '_' ) + "_" + L.C.ListStart + ".txt" ), Out );
				}
				return false;
			}
"""+a)
open(p,'w',encoding='utf-8',newline='').write(s)
