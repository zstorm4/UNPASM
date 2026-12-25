p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
s=s.replace('''			if( !_Part( Nums, Base ) ) return "kinds: no one''','''			// (the automatic IDs count the world's kinds as they are linked: in each group AddMatToSeg makes, a lower ID was made earlier)
			var Ids = new HashSet<int>();
			foreach( var g in Drawn.SelectMany( q => q ).Where( a => a.Id >= 0 ).GroupBy( a => (s_Translucent.Contains( a.M.Commands.ShaderNum ) ? 1000000L : 0L) + a.M.Commands.OrderNum ) ) {
				int[] C = g.GroupBy( a => a.Name ).OrderBy( x => x.First().Id ).Select( x => Num[x.Key] ).ToArray();
				foreach( int k in C ) Ids.Add( k );
				if( C.Length > 1 ) Nums.Add( C );
			}
			if( !_Part( Nums, Base, Ids ) ) return "kinds: no one''')
s=s.replace("static bool _Part( List<int[]> Seqs, List<int> Base ) {","static bool _Part( List<int[]> Seqs, List<int> Base, HashSet<int> Whole ) {").replace("if( !Stuck[k] ) continue;","if( !Stuck[k] || Whole.Contains( k ) ) continue;		// (Whole: told apart already, by their IDs)")
open(p,'w',encoding='utf-8').write(s)
