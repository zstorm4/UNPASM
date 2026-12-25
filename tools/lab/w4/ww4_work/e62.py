exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		public static int Run( string[] asArgs ) {\n			Func<string, int> Opt = s => Array.IndexOf( asArgs, s );\n","""		// (lab: lmjoint -at <.wld> <x,y,z>: the triangles of a source with a corner there)
		static int _At( string sFile, string sAt ) {
			float[] q = sAt.Split( ',' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) );
			for( int s = 0; s < f.Segments.Count; s++ ) for( int m = 0; m < f.Segments[s].Materials.Count; m++ ) { ApeSegment sg = f.Segments[s]; ApeMaterial a = sg.Materials[m]; for( int n = 0; n < a.NumIndices / 3; n++ ) { var P = Enumerable.Range( 0, 3 ).Select( c => sg.Verts[(int)sg.Indices[(int)a.FirstIndex + n * 3 + c]].Pos ).ToArray(); if( P.Any( p => Math.Abs( p.X - q[0] ) + Math.Abs( p.Y - q[1] ) + Math.Abs( p.Z - q[2] ) < 0.02 ) ) Console.WriteLine( "{0}.{1}:{2} {3} {4}", sg.Name, m, n, a.Layers[0].Texnames[0], string.Join( " ", P.Select( p => string.Format( "({0:0.###},{1:0.###},{2:0.###})", p.X, p.Y, p.Z ) ) ) ); } }
			return 0;
		}

		public static int Run( string[] asArgs ) {
			if( asArgs.Length > 3 && asArgs[1] == "-at" ) return _At( asArgs[2], asArgs[3] );
			Func<string, int> Opt = s => Array.IndexOf( asArgs, s );
"""),
])
