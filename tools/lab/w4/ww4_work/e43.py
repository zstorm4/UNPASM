exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("for( int z = Math.Min( p, q ); z <= Math.Max( p, q ) && b; z++ ) if( z != p && U[O[z]].Par >= 0 ) b = false; if( !b ) continue; }\n						if( p < q ) Array.Copy( O, p + 1","for( int z = Math.Min( p, q ); z <= Math.Max( p, q ) && b; z++ ) if( z != p && U[O[z]].Par >= 0 && Both( a, U[t].Par, U[O[z]].Par ) ) b = false; if( !b ) continue; }\n						if( p < q ) Array.Copy( O, p + 1"),
("			foreach( var g in Ls.GroupBy( a => a.L.M.Vol + \".\" + a.L.M.Compiled ) ) {\n				LJ a0","""			// (two cut triangles that stand together in another list too keep their order: that list says it as well)
			var InLs = new Dictionary<int, HashSet<LJ>>(); foreach( LJ a in Ls ) foreach( int i in a.T ) { int p; if( i < 0 || !Par.TryGetValue( i, out p ) ) continue; HashSet<LJ> h; if( !InLs.TryGetValue( p, out h ) ) InLs[p] = h = new HashSet<LJ>(); h.Add( a ); }
			Func<LJ, int, int, bool> Both = ( a, p, q ) => { foreach( LJ b in InLs[p] ) if( b != a && InLs[q].Contains( b ) ) return true; return false; };
			foreach( var g in Ls.GroupBy( a => a.L.M.Vol + \".\" + a.L.M.Compiled ) ) {
				LJ a0"""),
("bool bGo = n % 300 == 0;","bool bGo = n % (nMax > 1000000 ? 500 : 100) == 0;"),
("					if( bDone ) foreach( Mat m in Ms ) if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) bDone = false;\n					if( !bDone ) foreach( var k in KeepM )","""					if( bDone ) foreach( Mat m in Ms ) if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) bDone = false;
					if( bDone ) { string sKind = KindOrder.FullKey( x.F.Segments[Ms[0].Seg].Materials[Ms[0].Mtl] ); int nC; _Rank( x, All.Where( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) == sKind ).SelectMany( m => m.Fronts().Select( L => L.Select( i => m.First + i ).ToList() ) ), Par, null, Rng, out nC ); if( nC > 0 ) bDone = false; }
					if( !bDone ) foreach( var k in KeepM )"""),
])
