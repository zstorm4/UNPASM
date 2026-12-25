def e(p,L):
	s=open(p).read()
	for a,b in L:
		assert s.count(a)==1,(s.count(a),a[:60]);s=s.replace(a,b)
	open(p,'w',newline='\n').write(s)
R='D:/unpasm-source/Output/meshwork/a3w/src/src/'
e(R+'lmtools/WorldKinds.cs',[("			var Want = new HashSet<string>( asArgs.Skip( 3 )","""			// (-novols <n,n,...>: the volumes the search leaves alone, those where lmpack found a chart moved)
			int nNo = Array.IndexOf( asArgs, "-novols" );
			HashSet<int> No = nNo > 0 ? new HashSet<int>( asArgs[nNo + 1].Split( new[] { ',' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ) ) : null;
			if( nNo > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nNo && i != nNo + 1 ).ToArray();
			var Want = new HashSet<string>( asArgs.Skip( 3 )"""),("KindOrder.Search( f, w, nMax, null )","KindOrder.Search( f, w, nMax, No )")])
e(R+'core/KindOrder.cs',[("int nMax, HashSet<int> OnlyVols ) {","int nMax, HashSet<int> NotVols ) {"),("(OnlyVols != null && !OnlyVols.Contains( g.Key.Vol ))","(NotVols != null && NotVols.Contains( g.Key.Vol ))"),
("					XbMesh Mesh = L.Mesh; XbCluster C = L.C;\n					List<int[]> ListFaces","					XbMesh Mesh = L.Mesh; XbCluster C = L.C;\n					if( C.Strips.Count == 0 ) continue;		// (never stripped in retail: a two-sided material whose cut pieces Direct could not fold)\n					List<int[]> ListFaces")])
