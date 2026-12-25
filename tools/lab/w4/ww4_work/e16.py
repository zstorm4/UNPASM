p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("			// The volume's triangles in charts that are not retail's; Bad gets them...\n","""			// (lab: a triangle's sharers, each with its place, its retail chart and the edge it has in common, and the links as they stand)
			public void Tell( int i, Dictionary<int, RChart> Of ) {
				Func<int, string> Nm = j => { RChart c; Of.TryGetValue( j, out c ); return x.T[j].Vol + "." + x.T[j].Mtl + ":" + x.T[j].Index + (x.T[j].Back ? "b" : "") + "@" + Pos[j] + (c == null ? "" : "=" + c.U + "," + c.V); };
				Console.WriteLine( "        {0} n({1:0.##},{2:0.##},{3:0.##}): {4}; links {5}", Nm( i ), x.T[i].N[0], x.T[i].N[1], x.T[i].N[2], string.Join( " ", Enumerable.Range( 0, To[i].Length ).OrderBy( q => Ei[i][q] ).ThenBy( q => Pos[To[i][q]] ).Select( q => "e" + Ei[i][q] + " " + Nm( To[i][q] ) ) ), string.Join( " ", E[i].Select( z => z < 0 ? "-" : Nm( z ) ) ) );
			}
			// The volume's triangles in charts that are not retail's; Bad gets them...
""")
rep("				foreach( Mat m in Ms ) { m.Write();","				if( bSay && nOff > 0 ) { var Bd = new List<int>(); Lk.Off( nVol, Of, Bd ); Console.WriteLine( \"      left:\" ); foreach( int i in Bd.Distinct().Take( 24 ) ) Lk.Tell( i, Of ); }\n				foreach( Mat m in Ms ) { m.Write();")
open(p,'w',encoding='utf-8',newline='').write(s)
