def e(p,L):
	s=open(p).read()
	for a,b in L:
		assert s.count(a)==1,(s.count(a),a[:70]);s=s.replace(a,b)
	open(p,'w',newline='\n').write(s)
R='D:/unpasm-source/Output/meshwork/a3w/src/src/'
s=open(R+'core/KindOrder.cs').read()
i=s.index("					List<int[]> P = StripOrder.Solve( ListFaces");j=s.index("					nPut++; if( bFull ) nFull++;",i);body=s[i:j]
b=body.replace("L.Want.Count * 7919 + C.ListStart,","L.Want.Count * 7919 + C.ListStart + nTry * 104729,")
b=b.replace("					StripOrder.TargetStrips = null; StripOrder.LoOverride = -1;\n","")
b=b.replace("if( P == null ) { nLeft++; continue; }","if( P == null ) break;")
b=b.replace("if( !bOk ) { nLeft++; continue; }","if( !bOk ) break;")
b=''.join('\t'+l+'\n' if l else '\n' for l in b.rstrip('\n').split('\n'))
new="""					// (several source orders strip alike, and the lightmap's charts follow the source's order: the answer is kept where no chart of the
					// volume moves from its place in retail, else the next one is asked for)
					bool bDone = false, bFull = false; uint[] Was = sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ).ToArray(); int nBase = Score == null ? 0 : Score( g.Key.Vol );
					for( int nTry = 0; nTry < (Score == null ? 1 : nTries) && !bDone; nTry++ ) {
"""+b.replace("bool bFull = P","bFull = P")+"""						int nNow = Score == null ? 0 : Score( g.Key.Vol );
						if( s_bSay && Score != null ) Console.WriteLine( "      answer {0}: {1} triangles at retail's texels, {2} before", nTry, nNow, nBase );
						if( nNow >= nBase ) { bDone = true; nGain += nNow - nBase; break; }
						for( int k = 0; k < Was.Length; k++ ) sg.Indices[(int)m.FirstIndex + k] = Was[k];
					}
					StripOrder.TargetStrips = null; StripOrder.LoOverride = -1;
					if( !bDone ) { nLeft++; continue; }
"""
s=s[:i]+new+s[j:]
s=s.replace("HashSet<int> NotVols ) {","HashSet<int> NotVols, Func<int, int> Score = null, int nTries = 12 ) {",1).replace("nBig = 0, nLeft = 0;","nBig = 0, nLeft = 0, nGain = 0;",1)
s=s.replace('{3} left, {4} too big", nWrong, nPut, nFull, nLeft, nBig );','{3} left, {4} too big; {5} more triangles at retail\'s texels", nWrong, nPut, nFull, nLeft, nBig, nGain );',1)
s=s.replace("uint[] Old = sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ).ToArray();\n				foreach( ListIn L in g ) {\n					if( L.Want.Count < 12","uint[] Old = sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ).ToArray();		// (both lists' From count in it: their places are apart)\n				foreach( ListIn L in g ) {\n					if( L.Want.Count < 12",1)
open(R+'core/KindOrder.cs','w',newline='\n').write(s)
# lmpack: a volume's count for a source in memory
p=R+'lmtools/LightPack.cs';s=open(p).read()
s=s.replace("		public static int Run( string[] asArgs ) {","""		// How many of a volume's triangles the packer puts at retail's texels, for a source in memory (KindOrder.Search)...
		public static Func<int, int> Scorer( ApeFile f, string sAid, Mst M, XbWorld w ) {
			var Lit = _Lit( M, w ); double fMB; if( !_Budget( sAid, out fMB ) ) return null;
			double fLumel = SampleSize( Triangles( f ), fMB );
			return nVol => {
				List<Tri> T = Triangles( f ); Volume V = Layout( T, Neighbours( T ), nVol, fLumel ); int nSame = 0;
				foreach( Chart C in V.Charts ) foreach( int i in C.Tris ) {
					double[] uv = Texels( T[i], C, V.Lumel ); int[] o; List<Tuple<XbTex, double[]>> Ms;
					if( !Lit.TryGetValue( _Key( T[i], out o ), out Ms ) ) continue;
					if( Ms.Any( x => Enumerable.Range( 0, 3 ).All( k => Math.Abs( x.Item2[2 * k] * x.Item1.Width - uv[2 * o[k]] ) < 0.6 && Math.Abs( x.Item2[2 * k + 1] * x.Item1.Height - uv[2 * o[k] + 1] ) < 0.6 ) ) ) nSame++;
				}
				return nSame;
			};
		}

		public static int Run( string[] asArgs ) {""",1);open(p,'w',newline='\n').write(s)
e(R+'lmtools/WorldKinds.cs',[("""						if( nMax > 0 ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Search( f, w, nMax, No ) );
						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Apply( f, w ) );
""","""						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Apply( f, w ) );
						if( nMax > 0 ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Search( f, w, nMax, No, LightPack.Scorer( f, Path.ChangeExtension( sFile, ".aid" ), M, w ) ) );
""")])
