exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		// (lab: lmjoint -fronts <mst> <dir> <world>:","""		// (lab: lmjoint -hidden <mst> <dir> <world>...: materials of one side here whose triangles all have another the other way round on their corners, or whose lists
		// have it on nearly all: a two-sided one the decompile did not see, cut triangles falling into other fans on the back)
		static int _Hidden( string sMst, string sDir, IEnumerable<string> Ws ) {
			using( Mst M = new Mst( sMst ) ) foreach( string sWorld in Ws ) {
				XbWorld w = XbWorld.Read( M, M.Find( sWorld + ".wld" ) ); ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( sDir, sWorld + ".wld" ) ) );
				foreach( var g in KindOrder.Lists( f, w ).Where( l => l.M.M.Layers[0].TwoSided == 0 ).GroupBy( l => l.M.Vol + "." + l.M.Compiled ) ) {
					Func<Vec3, string> S = p => Math.Round( p.X * 100 ) + "," + Math.Round( p.Y * 100 ) + "," + Math.Round( p.Z * 100 ); Func<string, string, string, string> Rot = ( a, b, c ) => { var q = new[] { a + "|" + b + "|" + c, b + "|" + c + "|" + a, c + "|" + a + "|" + b }; Array.Sort( q, StringComparer.Ordinal ); return q[0]; };
					var Has = new HashSet<string>(); var T = new List<string[]>(); foreach( var l in g ) foreach( int[] t in l.Want ) { var p = t.Select( i => S( l.Mesh.GetVertex( l.C.VB, i ).Pos ) ).ToArray(); T.Add( p ); Has.Add( Rot( p[0], p[1], p[2] ) ); }
					int n = T.Count( p => Has.Contains( Rot( p[1], p[0], p[2] ) ) ); if( n > 0 ) Console.WriteLine( "{0} {1} {2}: {3} triangles in lists of {4}, {5} strips, {6} have their back", sWorld, g.Key, g.First().M.M.Layers[0].Texnames[0], T.Count, string.Join( "+", g.Select( l => l.Want.Count ) ), g.Sum( l => l.C.Strips.Count ), n );
				}
			}
			return 0;
		}
		// (lab: lmjoint -fronts <mst> <dir> <world>:"""),
("			if( asArgs.Length > 4 && asArgs[1] == \"-fronts\" )","			if( asArgs.Length > 4 && asArgs[1] == \"-hidden\" ) return _Hidden( asArgs[2], asArgs[3], asArgs.Skip( 4 ) );\n			if( asArgs.Length > 4 && asArgs[1] == \"-fronts\" )"),
])
