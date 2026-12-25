p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("			public int At( int i ) { return Pos[i]; }\n","""			public int At( int i ) { return Pos[i]; }
			// (lab: the links as they stand against LightPack's own of the source as written)
			public void Check( int nVol, ApeFile f ) {
				Off( nVol, new Dictionary<int, RChart>(), null ); var T2 = LightPack.Triangles( f ); int[][] E2 = LightPack.Neighbours( T2 ); int nSay = 0;
				for( int p = 0; p < T2.Count; p++ ) {
					int i = Order[p]; if( x.T[i].Vol != nVol ) continue;
					for( int e = 0; e < 3; e++ ) { int a = E[i][(e + Turn[i]) % 3], b = E2[p][e]; if( b >= 0 ) b = Order[b]; if( a != b && nSay++ < 12 ) Console.WriteLine( "      link {0}:{1} needle {2} turn {3} edge {4}: {5} here, {6} written", x.T[i].Mtl, x.T[i].Index, Needle[i], Turn[i], e, a < 0 ? "none" : x.T[a].Vol + "." + x.T[a].Mtl + ":" + x.T[a].Index + " needle " + Needle[a] + " turn " + Turn[a], b < 0 ? "none" : x.T[b].Vol + "." + x.T[b].Mtl + ":" + x.T[b].Index + " needle " + Needle[b] ); }
				}
				if( nSay > 0 ) Console.WriteLine( "      {0} links other than the written source's", nSay );
			}
""")
rep("				if( nOff0 > 0 ) Console","				if( bSay ) Lk.Check( nVol, x.F );\n				if( nOff0 > 0 ) Console")
open(p,'w',encoding='utf-8',newline='').write(s)
