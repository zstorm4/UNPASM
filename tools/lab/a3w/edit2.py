p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
i=s.index('		public static string Check(')
s=s[:i]+'''		static readonly HashSet<int> s_Translucent = new HashSet<int> { 2, 5, 8, 16, 18, 20, 21, 22, 23, 29, 30, 31 };	// (KongDef.cpp _IsTranslucent)

		// KongMesh_t::AddMatToSeg: opaque before translucent, in each a higher order number first, equals as they come...
		static void _Link( List<ApeMaterial> Seq, ApeMaterial m ) {
			bool bT = s_Translucent.Contains( m.Commands.ShaderNum );
			int i = bT ? Seq.FindIndex( x => s_Translucent.Contains( x.Commands.ShaderNum ) && m.Commands.OrderNum > x.Commands.OrderNum )
				: Seq.FindIndex( x => s_Translucent.Contains( x.Commands.ShaderNum ) || m.Commands.OrderNum > x.Commands.OrderNum );
			if( i < 0 ) Seq.Add( m ); else Seq.Insert( i, m );
		}

		// What pasm will make of a source's materials, against the compiled world: each volume's sequence and each automatic layer ID...
		public static string Forecast( ApeFile f, XbWorld w ) {
			Func<ApeMaterial, string> Full = m => LmData._KindKey( m ) + m.LODIndex + "|" + string.Join( "|", m.Layers.Take( (int)m.LayersUsed ).Select( l => (l.Texnames[Decompile.LIGHTMAP_SLOT] ?? "").ToLowerInvariant() ) );
			var First = new Dictionary<string, ApeMaterial>(); var Made = new List<ApeMaterial>(); var KindOf = new Dictionary<ApeMaterial, ApeMaterial>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string k = Full( m ); ApeMaterial a;
				if( !First.TryGetValue( k, out a ) ) { First[k] = a = m; Made.Add( m ); }
				KindOf[m] = a;
			}
			var World = new List<ApeMaterial>();
			foreach( ApeMaterial m in Made ) _Link( World, m );
			var Id = new Dictionary<ApeMaterial, int>(); int nId = 128;
			foreach( ApeMaterial m in World ) for( int k = 0; k < m.LayersUsed; k++ ) if( m.Layers[k].Commands.ID != 255 && m.Layers[k].Commands.ID > 127 ) { if( !Id.ContainsKey( m ) ) Id[m] = nId; nId++; }
			int nVols = 0, nGood = 0, nIds = 0, nIdGood = 0;
			foreach( var g in Materials( f, w ).GroupBy( a => a.Vol ).OrderBy( g => g.Key ) ) {
				var In = g.GroupBy( a => KindOf[a.M] ).ToDictionary( x => x.Key, x => x.ToList() );
				var Seq = new List<ApeMaterial>();
				foreach( ApeMaterial m in Made ) if( In.ContainsKey( m ) ) _Link( Seq, m );
				var Got = Seq.SelectMany( m => In[m].Where( a => a.Compiled >= 0 ).Select( a => a.Compiled ).Distinct() ).ToList();
				nVols++;
				bool bGood = true;
				for( int i = 1; i < Got.Count; i++ ) if( Got[i] < Got[i - 1] ) bGood = false;
				if( bGood ) nGood++;
				else if( s_bSay ) Console.WriteLine( "  vol {0}: {1}", g.Key, string.Join( " ", Got ) );
				foreach( Mat a in g ) if( a.Id >= 0 ) { nIds++; int n; if( Id.TryGetValue( KindOf[a.M], out n ) && n == a.Id ) nIdGood++; }
			}
			return string.Format( "{0} kinds; materials as retail's in {1} of {2} volumes; {3} of {4} automatic layer IDs", Made.Count, nGood, nVols, nIdGood, nIds );
		}

'''+s[i:]
s=s.replace('''				int nVol = sg.Name.StartsWith( "vol" )''','''				if( sg.Name == "kinds" ) continue;
				int nVol = sg.Name.StartsWith( "vol" )''')
open(p,'w',encoding='utf-8').write(s)
p='lmtools/WorldKinds.cs';s=open(p).read()
s=s.replace('''					if( sOut != null ) {''','''					if( bCast ) { Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Forecast( f, w ) ); continue; }
					if( sOut != null ) {''').replace('''			var Want =''','''			bool bCast = asArgs.Contains( "-forecast" );
			asArgs = asArgs.Where( x => x != "-forecast" ).ToArray();
			var Want =''',1).replace('// writes the worlds with','// writes the worlds with')
open(p,'w').write(s)
