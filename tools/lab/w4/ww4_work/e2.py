exec(open('../../work/e1.py').read().split("ed('core")[0])
part=open('../../work/joint_part.cs',encoding='utf-8').read()
ed('lmtools/JointOrder.cs',[("		public static int Run( string[] asArgs ) {",part+"\n		public static int Run( string[] asArgs ) {"),
("				int[][] E = LightPack.Neighbours( x.T );\n","""				if( Opt( "-solve" ) > 0 ) {
					_SolveAll( x, asArgs[Opt( "-solve" ) + 1], Opt( "-max" ) > 0 ? int.Parse( asArgs[Opt( "-max" ) + 1] ) : 300, Opt( "-min" ) > 0 ? int.Parse( asArgs[Opt( "-min" ) + 1] ) : 0, Opt( "-try" ) > 0 ? int.Parse( asArgs[Opt( "-try" ) + 1] ) : 0, Opt( "-vol" ) > 0 ? int.Parse( asArgs[Opt( "-vol" ) + 1] ) : -1, sWorld );
					return 0;
				}
				int[][] E = LightPack.Neighbours( x.T );
""")])
