exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("					if( Left.Count > 0 ) { bOk = false; if( bSay )","					// (pieces the other way across from this corner: the triangle did not begin with it)\n					if( Left.Count > 0 ) { if( bSay )"),
("					C.I[r] = I.ToArray(); C.R[r] = R.ToArray();\n				}\n				if( bOk )","					if( Left.Count > 0 ) continue;\n					C.I[r] = I.ToArray(); C.R[r] = R.ToArray();\n				}\n				if( C.I.All( z => z == null ) ) bOk = false;\n				if( bOk )"),
("					for( int r = 0; r < 3; r++ ) { var S = c.I[r]","					for( int r = 0; r < 3; r++ ) { if( c.I[r] == null ) continue; var S = c.I[r]"),
('string.Join( " | ", Enumerable.Range( 0, 3 ).Select( r => string','string.Join( " | ", Enumerable.Range( 0, 3 ).Where( r => c.I[r] != null ).Select( r => string'),
("						var K = new List<int>(); var R = new List<int>(); for( int z = 0; z < c.I[r].Length","						if( c.I[r] == null ) continue;\n						var K = new List<int>(); var R = new List<int>(); for( int z = 0; z < c.I[r].Length"),
])
