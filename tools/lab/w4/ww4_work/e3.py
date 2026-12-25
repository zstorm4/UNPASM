exec(open('../../work/e1.py').read().split("ed('core")[0])
part=open('../../work/merge_part.cs',encoding='utf-8').read()
ed('lmtools/JointOrder.cs',[("		public static int Run( string[] asArgs ) {",part+"\n		public static int Run( string[] asArgs ) {"),
("int[][] E = LightPack.Neighbours( x.T );\n				int nOk","""if( Opt( "-merge" ) > 0 ) {
					string sOut = asArgs[Opt( "-out" ) + 1]; Directory.CreateDirectory( sOut );
					_Merge( x, asArgs[Opt( "-merge" ) + 1], sOut, Opt( "-vol" ) > 0 ? int.Parse( asArgs[Opt( "-vol" ) + 1] ) : -1, sWorld, bAll );
					File.Copy( Path.ChangeExtension( sFile, ".aid" ), Path.Combine( sOut, sWorld + ".aid" ), true );
					return 0;
				}
				int[][] E = LightPack.Neighbours( x.T );
				int nOk"""),
("out int W, out int H, List<string> Say ) {","out int W, out int H, List<string> Say, Dictionary<RChart, double[]> Off = null ) {"),
("""				RChart c = q.Item3; var b = new LightPack.Chart(); b.Tris = c.Tris;
				LightPack._Boxes( x.T, new List<LightPack.Chart> { b }, (float)fLumel );
				double fU = q.Item1 + b.Min[b.AxU] / fLumel - 0.5, fV = q.Item2 + b.Min[b.AxV] / fLumel - 0.5;
				c.U = (int)Math.Round( fU ); c.V = (int)Math.Round( fV ); c.W = Math.Min( W, Math.Max( 6, b.W ) ); c.H = Math.Min( H, Math.Max( 6, b.H ) );
				if( Math.Abs( fU - c.U ) > 0.3 || Math.Abs( fV - c.V ) > 0.3 ) c.Whole = false;
""","""				_Box( x, q.Item3, q.Item1, q.Item2, fLumel, W, H );
				if( Off != null ) Off[q.Item3] = new[] { q.Item1, q.Item2 };
""")])
