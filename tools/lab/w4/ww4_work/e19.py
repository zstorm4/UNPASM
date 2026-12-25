exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('core/Recovery.cs',[('.Select( x => "mix " + x.Substring( 11 ).Trim() ) );','.Select( x => "mix " + x.Substring( 11 ).Trim() ) );\n			// ("#! listflip <volume>.<compiled material>": a two-sided material whose fronts are the faces the source has as its backs)\n			R.ListOrder.AddRange( asLines.Where( x => x.StartsWith( "#! listflip " ) ).Select( x => "flip " + x.Substring( 12 ).Trim() ) );')])
ed('core/KindOrder.cs',[
('				if( s.StartsWith( "mix " ) ) {','				if( s.StartsWith( "flip " ) ) { Flips.Add( s.Substring( 5 ).Trim() ); continue; }\n				if( s.StartsWith( "mix " ) ) {'),
('var Mix = new Dictionary<string, List<string>>();\n','var Mix = new Dictionary<string, List<string>>(); var Flips = new List<string>();\n'),
('			List<ListIn> All = Lists( f, w );\n			foreach( ListIn L in All ) {\n				string sKey','			foreach( string s in Flips ) Flip( f, w, s );\n			List<ListIn> All = Lists( f, w );\n			foreach( ListIn L in All ) {\n				string sKey'),
("		public static string PutLists(","""		// A two-sided material turned over: pasm's back of the new front is the old front (corners v1, v0, v2, the normals the other way)...
		public static bool Flip( ApeFile f, XbWorld w, string sKey ) {
			var Ms = Lists( f, w ).Where( l => _ListKey( l ).StartsWith( sKey + "." ) ).SelectMany( l => l.FromM ).Distinct().Where( a => a.M.Layers[0].TwoSided != 0 ).ToList();
			foreach( Mat a in Ms ) for( int n = 0; n + 2 < a.M.NumIndices; n += 3 ) {
				int nAt = (int)a.M.FirstIndex + n; uint[] v = { a.Sg.Indices[nAt + 1], a.Sg.Indices[nAt], a.Sg.Indices[nAt + 2] };
				for( int c = 0; c < 3; c++ ) { BinWriter W = new BinWriter(); a.Sg.Verts[(int)v[c]].Write( W ); ApeVert x = ApeVert.Read( new ApeReader( W.ToArray() ) ); x.Norm = new Vec3( -x.Norm.X, -x.Norm.Y, -x.Norm.Z ); a.Sg.Verts.Add( x ); a.Sg.Indices[nAt + c] = (uint)(a.Sg.Verts.Count - 1); }
			}
			return Ms.Count > 0;
		}
		public static string PutLists("""),
])
ed('lmtools/JointOrder.cs',[
("		static void _Merge( World x, string sStore, string sOut, int nOnlyVol, string sWorld, bool bSay ) {\n","""		// The two-sided materials about what is out of place: one of them may be the other way round in retail's source (its fronts the source's
		// backs).  Each is turned over for a try, its volume alone, and stays so where fewer charts are off...
		static void _MergeAll( Func<World> Open, XbWorld w, string sStore, string sOut, int nOnlyVol, string sWorld, bool bSay, string sFlips ) {
			var Flips = new List<string>(); var Best = new Dictionary<int, int>(); var Try = new Dictionary<int, List<string>>();
			Func<List<string>, World> With = L => { World y = Open(); if( L.Count == 0 ) return y; foreach( string k in L ) KindOrder.Flip( y.F, w, k ); return _Open( y ); };
			var Con = Console.Out;
			_Merge( Open(), sStore, null, nOnlyVol, sWorld, bSay, Best, Try );
			foreach( int nVol in Best.Keys.Where( v => Best[v] > 0 && Try[v].Count > 0 ).OrderBy( v => v ).ToList() ) {
				int nNow = Best[nVol];
				foreach( string sKey in Try[nVol].Distinct().ToList() ) {
					if( nNow == 0 ) break;
					var L = Flips.Concat( new[] { sKey } ).ToList(); var B2 = new Dictionary<int, int>(); var T2 = new Dictionary<int, List<string>>();
					Console.SetOut( TextWriter.Null ); try { _Merge( With( L ), sStore, null, nVol, sWorld, false, B2, T2 ); } finally { Console.SetOut( Con ); }
					Console.WriteLine( "  {0} turned over: {1} -> {2}", sKey, nNow, B2[nVol] );
					if( B2[nVol] < nNow ) { Flips = L; nNow = B2[nVol]; }
				}
			}
			if( Flips.Count > 0 ) Console.WriteLine( "{0}: turned over: {1}", sWorld, string.Join( " ", Flips ) );
			File.WriteAllLines( sFlips, Flips.Select( k => "#! listflip " + k ) );
			_Merge( With( Flips ), sStore, sOut, nOnlyVol, sWorld, bSay, new Dictionary<int, int>(), new Dictionary<int, List<string>>() );
		}
		static void _Merge( World x, string sStore, string sOut, int nOnlyVol, string sWorld, bool bSay, Dictionary<int, int> Score, Dictionary<int, List<string>> Try ) {
"""),
("				foreach( Mat m in Ms ) { m.Write(); Y.Mats++;","""				var Off2 = new List<int>(); if( bRead ) Lk.Off( nVol, Of, Off2 );
				Score[nVol] = nOff + 1000 * Ms.Sum( m => m.Forced + m.BackForced );
				Try[nVol] = Ms.Where( m => m.Two && (m.Forced + m.BackForced > 0 || Off2.Any( i => i >= m.First && i < m.First + 2 * m.Tris )) ).Select( m => m.Mine.Count == 0 ? null : m.Mine[0].Key.Substring( 0, m.Mine[0].Key.LastIndexOf( '.' ) ) ).Where( k => k != null ).ToList();
				foreach( Mat m in Ms ) { m.Write(); Y.Mats++;"""),
('			File.WriteAllBytes( Path.Combine( sOut, sWorld + ".wld" ), x.F.Write() );\n		}\n\n		// The lines','			if( sOut != null ) File.WriteAllBytes( Path.Combine( sOut, sWorld + ".wld" ), x.F.Write() );\n		}\n\n		// The lines'),
('					_Merge( x, asArgs[Opt( "-merge" ) + 1], sOut,','					_MergeAll( () => _Open( ApeFile.Read( File.ReadAllBytes( sFile ) ), Path.ChangeExtension( sFile, ".aid" ), M, w ), w, asArgs[Opt( "-merge" ) + 1], sOut,'),
('sWorld, bAll );\n					File.Copy','sWorld, bAll, Path.Combine( sOut, sWorld + ".flips" ) );\n					File.Copy'),
("		static World _Open( ApeFile f, string sAid, Mst M, XbWorld w ) {\n			World x = new World { F = f, W = w, M = M, Lists = KindOrder.Lists( f, w ), T = LightPack.Triangles( f ) };\n			double fMB; if( !LightPack._Budget( sAid, out fMB ) ) return null;\n","		static World _Open( World y ) { return _Open( y.F, y.Aid, y.M, y.W ); }\n		static World _Open( ApeFile f, string sAid, Mst M, XbWorld w ) {\n			World x = new World { F = f, W = w, M = M, Aid = sAid, Lists = KindOrder.Lists( f, w ), T = LightPack.Triangles( f ) };\n			double fMB; if( !LightPack._Budget( sAid, out fMB ) ) return null;\n"),
("public double Lumel; public Mst M;","public double Lumel; public Mst M; public string Aid;"),
])
