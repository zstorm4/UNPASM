exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		// (lab: lmjoint -at <.wld> <x,y,z>","""		// (lab: lmjoint -fronts <mst> <dir> <world>: the collision triangles of each two-sided material, as its fronts here are wound and the other way)
		static int _Fronts( string sMst, string sDir, string sWorld ) {
			using( Mst M = new Mst( sMst ) ) {
				XbWorld w = XbWorld.Read( M, M.Find( sWorld + ".wld" ) ); ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( sDir, sWorld + ".wld" ) ) );
				foreach( var g in KindOrder.Lists( f, w ).Where( l => l.M.M.Layers[0].TwoSided != 0 ).GroupBy( l => l.M.Vol + "." + l.M.Compiled ) ) {
					XbMesh Mesh = g.First().Mesh; var Coll = new Dictionary<string, int>(); foreach( XbCollTri t in Mesh.CollTris ) { string k = t.VB + "/" + Decompile._RotKey( t.Idx[0], t.Idx[2], t.Idx[1] ); int n; Coll.TryGetValue( k, out n ); Coll[k] = n + 1; }
					int nF = 0, nB = 0, nFc = 0, nBc = 0; foreach( var l in g ) for( int k = 0; k < l.In.Count; k++ ) { bool b = Coll.ContainsKey( l.C.VB + "/" + Decompile._RotKey( l.In[k][0], l.In[k][1], l.In[k][2] ) ); if( l.Back[k] ) { nB++; if( b ) nBc++; } else { nF++; if( b ) nFc++; } }
					Console.WriteLine( "{0} {1} {2}: fronts {3}, collide {4}; backs {5}, collide {6}", sWorld, g.Key, g.First().M.M.Layers[0].Texnames[0], nF, nFc, nB, nBc );
				}
			}
			return 0;
		}
		// (lab: lmjoint -at <.wld> <x,y,z>"""),
("			if( asArgs.Length > 3 && asArgs[1] == \"-at\" )","			if( asArgs.Length > 4 && asArgs[1] == \"-fronts\" ) return _Fronts( asArgs[2], asArgs[3], asArgs[4] );\n			if( asArgs.Length > 3 && asArgs[1] == \"-at\" )"),
])
