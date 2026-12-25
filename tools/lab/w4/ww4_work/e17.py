def ed(p,reps):
    s=open(p,encoding='utf-8',newline='').read(); nl='\r\n' if '\r\n' in s else '\n'
    for a,b in reps:
        a=a.replace('\n',nl); b=b.replace('\n',nl)
        assert s.count(a)==1,(p,s.count(a),a[:80]); s=s.replace(a,b,1)
    open(p,'w',encoding='utf-8',newline='').write(s)
ed('core/Recovery.cs',[('R.ListOrder = asLines.Where( x => x.StartsWith( "#! listorder " ) ).Select( x => x.Substring( 13 ).Trim() ).ToList();',
 'R.ListOrder = asLines.Where( x => x.StartsWith( "#! listorder " ) ).Select( x => x.Substring( 13 ).Trim() ).ToList();\n			// ("#! listmix <volume>.<compiled material> <list>x<count> ...": how a material\'s compiled lists lay among each other in the source)\n			R.ListOrder.AddRange( asLines.Where( x => x.StartsWith( "#! listmix " ) ).Select( x => "mix " + x.Substring( 11 ).Trim() ) );')])
ed('core/KindOrder.cs',[
("			var Want = new Dictionary<string, List<string>>();\n			foreach( string s in Lines ) {\n","			var Want = new Dictionary<string, List<string>>(); var Mix = new Dictionary<string, List<string>>();\n			foreach( string s in Lines ) {\n				if( s.StartsWith( \"mix \" ) ) { string[] b = s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ); List<string> g; if( !Mix.TryGetValue( b[1], out g ) ) Mix[b[1]] = g = new List<string>(); g.AddRange( b.Skip( 2 ) ); continue; }\n"),
("			foreach( ListIn L in Lists( f, w ) ) {\n				string sKey = _ListKey( L ); List<string> h;\n				if( !Want","			List<ListIn> All = Lists( f, w );\n			foreach( ListIn L in All ) {\n				string sKey = _ListKey( L ); List<string> h;\n				if( !Want"),
("			Bad.AddRange( Want.Keys );\n","			Bad.AddRange( Want.Keys );\n			// (the lists of a material laid among each other as the line says, each in its own order)\n			int nMix = Mix.Count;\n			foreach( var g in All.GroupBy( l => { string k = _ListKey( l ); return k.Substring( 0, k.LastIndexOf( '.' ) ); } ).ToList() ) { List<string> t; if( Mix.TryGetValue( g.Key, out t ) ) { Mix.Remove( g.Key ); if( !_MixLists( g.ToList(), t ) ) Bad.Add( \"mix \" + g.Key ); } }\n			Bad.AddRange( Mix.Keys.Select( k => \"mix \" + k ) );\n"),
('return string.Format( "saved list orders: {0}, {1} put back ({2} the stripper draws as compiled){3}", nAsked, nPut, nDraw,','return string.Format( "saved list orders: {0}, {1} put back ({2} the stripper draws as compiled), {4} materials\' lists laid among each other{3}", nAsked, nPut, nDraw,'),
('"', '"') if False else ("		public static string PutLists(","""		// Which list each of a source material's triangles is in (its front, where it is two-sided), in the source's order; the source materials
		// a compiled one is drawn from one after the other.  Triangles of no list: -1...
		public static List<int> MixOf( List<ListIn> Ls ) {
			var Out = new List<int>();
			foreach( Mat a in Ls.SelectMany( l => l.FromM ).Distinct().OrderBy( a => a.Seg ).ThenBy( a => a.Idx ).ToList() ) {
				int[] an = Enumerable.Repeat( -1, (int)a.M.NumIndices / 3 ).ToArray();
				for( int c = 0; c < Ls.Count; c++ ) for( int k = 0; k < Ls[c].In.Count; k++ ) if( Ls[c].FromM[k] == a && !Ls[c].Back[k] ) an[Ls[c].From[k]] = c;
				Out.AddRange( an );
			}
			return Out;
		}
		static bool _MixLists( List<ListIn> Ls, List<string> Refs ) {
			var Want = new List<int>();
			foreach( string s in Refs ) { int n = s.IndexOf( 'x' ); int c = int.Parse( n < 0 ? s : s.Substring( 0, n ) ), nOf = n < 0 ? 1 : int.Parse( s.Substring( n + 1 ) ); for( int i = 0; i < nOf; i++ ) Want.Add( c ); }
			List<int> Now = MixOf( Ls );
			if( Want.Count != Now.Count || !Want.OrderBy( c => c ).SequenceEqual( Now.OrderBy( c => c ) ) ) return false;
			int nAt = 0;
			foreach( Mat a in Ls.SelectMany( l => l.FromM ).Distinct().OrderBy( a => a.Seg ).ThenBy( a => a.Idx ).ToList() ) {
				int nTris = (int)a.M.NumIndices / 3; var Of = new Dictionary<int, Queue<int>>();
				for( int n = 0; n < nTris; n++ ) { Queue<int> q; if( !Of.TryGetValue( Now[nAt + n], out q ) ) Of[Now[nAt + n]] = q = new Queue<int>(); q.Enqueue( n ); }
				uint[] Was = a.Sg.Indices.GetRange( (int)a.M.FirstIndex, nTris * 3 ).ToArray(); int[] anTo = new int[nTris];
				for( int n = 0; n < nTris; n++ ) { Queue<int> q; if( !Of.TryGetValue( Want[nAt + n], out q ) || q.Count == 0 ) return false; anTo[n] = q.Dequeue(); }
				for( int n = 0; n < nTris; n++ ) for( int c = 0; c < 3; c++ ) a.Sg.Indices[(int)a.M.FirstIndex + n * 3 + c] = Was[anTo[n] * 3 + c];
				nAt += nTris;
			}
			return true;
		}
		public static string PutLists("""),
('string.Join( " ", Bad ) : "" );\n		}\n\n		// The stripped','string.Join( " ", Bad ) : "", nMix );\n		}\n\n		// The stripped')])
ed('lmtools/JointOrder.cs',[("		public static int Run( string[] asArgs ) {\n","""		// The lines that give a base source (no "#! order" lines, "#! kinds direct") the order of a target one: a "#! listorder" for each list and
		// a "#! listmix" for each material that lie otherwise...
		static void _Lines( World a, World b, string sFile, string sWorld ) {
			var Out = new List<string>(); int nL = 0, nM = 0, nNot = 0; var Base = _Work( b ).ToDictionary( l => l.Key );
			Action<string, IEnumerable<string>> Add = ( sHead, Refs ) => { string s = sHead; foreach( string r in Refs ) { if( s.Length + r.Length > 4000 ) { Out.Add( s ); s = sHead; } s += " " + r; } Out.Add( s ); };
			foreach( var g in _Work( a ).GroupBy( l => l.Key.Substring( 0, l.Key.LastIndexOf( '.' ) ) ) ) {
				foreach( LJ l in g ) {
					LJ o; if( !Base.TryGetValue( l.Key, out o ) || o.P.Count != l.P.Count ) { nNot++; Console.WriteLine( "  {0} {1}: not in the base as it is here", sWorld, l.Key ); continue; }
					if( l.P.Zip( o.P, ( p, q ) => p.SequenceEqual( q ) ).All( z => z ) ) continue;
					if( l.L.M.M.Layers[0].TwoSided != 0 ) { nNot++; Console.WriteLine( "  {0} {1}: two-sided, in another order than the base's", sWorld, l.Key ); continue; }
					string[] s = _Line( l ).Split( new[] { ' ' }, 4 ); Add( "#! listorder " + l.Key, s[3].Split( ' ' ) ); nL++;
				}
				if( g.Count() < 2 || g.Any( l => !Base.ContainsKey( l.Key ) ) ) continue;
				var Now = KindOrder.MixOf( g.Select( l => l.L ).ToList() ); if( Now.SequenceEqual( KindOrder.MixOf( g.Select( l => Base[l.Key].L ).ToList() ) ) ) continue;
				var R = new List<string>(); for( int i = 0; i < Now.Count; ) { int j = i; while( j < Now.Count && Now[j] == Now[i] ) j++; R.Add( j - i == 1 ? Now[i].ToString() : Now[i] + "x" + (j - i) ); i = j; }
				Add( "#! listmix " + g.Key, R ); nM++;
			}
			File.WriteAllLines( sFile, Out );
			Console.WriteLine( "{0}: {1} lists and {2} materials' mixtures, {3} lines, {4} characters; {5} lists left out", sWorld, nL, nM, Out.Count, Out.Sum( s => s.Length + 1 ), nNot );
		}

		public static int Run( string[] asArgs ) {
"""),
('				if( Opt( "-solve" ) > 0 ) {\n','				if( Opt( "-lines" ) > 0 ) {\n					string sBase = Path.Combine( asArgs[Opt( "-lines" ) + 1], sWorld + ".wld" );\n					_Lines( x, _Open( ApeFile.Read( File.ReadAllBytes( sBase ) ), Path.ChangeExtension( sBase, ".aid" ), M, w ), asArgs[Opt( "-lines" ) + 2], sWorld );\n					return 0;\n				}\n				if( Opt( "-solve" ) > 0 ) {\n')])
