p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("		static void _Merge( World x",open('../../work/walk_part.cs',encoding='utf-8').read()+"		static void _Merge( World x")
rep("			public List<int> M; public int Forced, BackForced;\n","			public List<int> M; public int Forced, BackForced; public List<int> Hot = new List<int>();		// (Hot: the triangles about the charts out of place)\n")
rep("							nForced++;\n","							nForced++; HotNow.AddRange( Free ); foreach( var g in Fit ) HotNow.AddRange( g );\n")
rep("				_Make();\n				var Before","				_Make(); List<int> HotNow = new List<int>(), HotBest = HotNow;\n				var Before")
rep("nMoves = 0; bool bAgain = false;","nMoves = 0; bool bAgain = false; HotNow = new List<int>();")
rep("PgBest = Now; nBestF = nForced;","PgBest = Now; HotBest = HotNow; nBestF = nForced;")
rep("M = MBest; End = PgBest;","M = MBest; Hot = HotBest; End = PgBest;")
rep("				foreach( Mat m in Ms ) { m.Write();","""				if( s_nWalk > 0 ) {
					foreach( Mat m in Ms.Where( m => m.Forced > 0 ).ToList() ) nOff = _Walk( m, Lk, nVol, Of, s_nWalk, bSay );
					if( nOff > 0 ) {
						var Bd = new List<int>(); Lk.Off( nVol, Of, Bd );
						foreach( Mat m in Ms.Where( m => Bd.Any( i => i >= m.First && i < m.First + m.Tris ) ).ToList() ) { if( nOff == 0 ) break; int z = _Walk( m, Lk, nVol, Of, s_nWalk, bSay ); nOff = Lk.Off( nVol, Of, null ); }
					}
				}
				foreach( Mat m in Ms ) { m.Write();""")
rep("		static long s_nBare","		static int s_nWalk = 20000;\n		static long s_nBare")
rep('				if( Opt( "-bare" ) > 0 )','				if( Opt( "-walk" ) > 0 ) s_nWalk = int.Parse( asArgs[Opt( "-walk" ) + 1] );\n				if( Opt( "-bare" ) > 0 )')
open(p,'w',encoding='utf-8',newline='').write(s)
