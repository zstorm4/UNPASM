p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
s=s.replace("		static string _Full( ApeMaterial m )","		public static string FullKey( ApeMaterial m ) { return _Full( m ); }\n		static string _Full( ApeMaterial m )",1);open(p,'w',newline='\n').write(s)
p='D:/unpasm-source/Output/meshwork/a3w/src/src/lmtools/WorldKinds.cs';s=open(p).read()
s=s.replace("		public static int Run( string[] asArgs ) {\n","""		// wldkinds -twice <folder of .ape>: segments holding two or more materials pasm makes one of (KongMatProperties_t::Equals)...
		static int _Twice( string sDir ) {
			int nFiles = 0, nSegs = 0, nHit = 0;
			foreach( string sFile in Directory.GetFiles( sDir, "*.ape" ) ) {
				ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) ); nFiles++;
				foreach( ApeSegment sg in f.Segments ) {
					nSegs++;
					foreach( var g in sg.Materials.Select( ( m, i ) => Tuple.Create( m, i ) ).GroupBy( x => KindOrder.FullKey( x.Item1 ) ).Where( g => g.Count() > 1 ) ) {
						nHit++;
						Console.WriteLine( "{0} {1}: materials {2} ({3}, flags {4:x}, two-sided {5}, {6} triangles)", Path.GetFileNameWithoutExtension( sFile ), sg.Name, string.Join( " ", g.Select( x => x.Item2 ) ), g.First().Item1.Layers[0].Texnames[0], g.First().Item1.Flags | g.First().Item1.Commands.Flags, g.First().Item1.Layers[0].TwoSided, string.Join( "+", g.Select( x => x.Item1.NumIndices / 3 ) ) );
					}
				}
			}
			Console.WriteLine( "{0} files, {1} segments, {2} groups of materials pasm merges", nFiles, nSegs, nHit );
			return 0;
		}

		public static int Run( string[] asArgs ) {
			if( asArgs.Length == 3 && asArgs[1] == "-twice" ) return _Twice( asArgs[2] );
""",1);open(p,'w',newline='\n').write(s)
