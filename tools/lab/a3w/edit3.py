p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
a=s.index("			var Num = new Dictionary<string, int>(); var Names = new List<string>();");b=s.index("			var Order = _Order( Nums, Names.Count )")
s=s[:a]+'''			var Num = new Dictionary<string, int>(); var Names = new List<string>();
			foreach( var q in Seqs ) foreach( Mat a in q ) if( !Num.ContainsKey( a.Name ) ) { Num[a.Name] = Names.Count; Names.Add( a.Name ); }
			// (the drawn ones first: their order is retail's own.  An undrawn one's place is read from the vertex buffers, which bound it;
			// it is put between its neighbours in each volume, and where that fits no order it is another kind there)
			var Drawn = Seqs.Select( q => q.Where( a => a.Compiled >= 0 ).ToList() ).ToList();
			var Nums = Drawn.Select( q => q.Select( a => Num[a.Name] ).ToArray() ).ToList();
			var Base = Enumerable.Range( 0, Names.Count ).ToList();
			if( !_Part( Nums, Base ) ) return "kinds: no one order of the materials found; left as they were";
			for( int v = 0; v < Drawn.Count; v++ ) for( int i = 0; i < Drawn[v].Count; i++ ) Drawn[v][i].No = Nums[v][i];
			int nParted = Base.Count - Names.Count, nUndrawn = 0;
			var Copies = new Dictionary<int, List<int>>();
			foreach( var q in Seqs ) for( int i = 0; i < q.Count; i++ ) {
				if( q[i].Compiled >= 0 ) continue;
				int k = Num[q[i].Name]; List<int> C; if( !Copies.TryGetValue( k, out C ) ) Copies[k] = C = new List<int> { k };
				Mat Before = q.Take( i ).LastOrDefault( x => x.Compiled >= 0 ), After = q.Skip( i + 1 ).FirstOrDefault( x => x.Compiled >= 0 );
				for( int c = 0; ; c++ ) {
					bool bNew = c == C.Count;
					if( bNew ) { C.Add( Base.Count ); Base.Add( k ); nUndrawn++; }
					var Pair = new List<int>(); if( Before != null ) Pair.Add( Before.No ); Pair.Add( C[c] ); if( After != null ) Pair.Add( After.No );
					Nums.Add( Pair.ToArray() );
					if( bNew || _Circles( Nums, Base.Count, null ) == 0 ) { q[i].No = C[c]; break; }
					Nums.RemoveAt( Nums.Count - 1 );
				}
			}
			int nWhole = Names.Count;
			for( int k = nWhole; k < Base.Count; k++ ) {
				Names.Add( Names[Base[k]] + "~s" + k );
				if( s_bSay && k < nWhole + nParted ) { Mat a = L.First( x => x.Name == Names[Base[k]] ); Console.WriteLine( "  parted: {0}/{1}", a.Tex, a.M.Commands.ShaderNum ); }
			}
			foreach( var q in Seqs ) foreach( Mat a in q ) a.Name = Names[a.No];
'''+s[b:]
s=s.replace("public string Tex, Name; public int Id;","public string Tex, Name; public int Id, No;")
s=s.replace('''({3} kept apart by name; {4} undrawn materials with no place)", L.Count, Seqs.Count, Order.Count, nSplit, L.Count - Seqs.Sum( q => q.Count ) );''','''({3} kept apart by name, {5} undrawn ones; {4} undrawn materials with no place)", L.Count, Seqs.Count, Order.Count, nSplit + nParted, L.Count - Seqs.Sum( q => q.Count ), nUndrawn );''')
open(p,'w',encoding='utf-8').write(s)
