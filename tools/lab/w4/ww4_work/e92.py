p='core/KindOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
i=s.index("		// Which face of a two-sided triangle the art has: pasm makes its backs"); j=s.index("		public static string PutLists( ApeFile f, XbWorld w, List<string> Lines ) {")
new='''		// Which face of a two-sided triangle the art has: pasm makes a kind's backs after all its fronts, so each list of a two-sided material holds its fronts
		// first and then the backs of the others: the first parts together hold every triangle once.  Where several cuts do, the one whose parts stand in the same
		// order in both lists.  (Read from the lists as compiled: a list with strips has them in another order and is left as it is)...
		public static string Fronts( ApeFile f, XbWorld w ) {
			int nAll = 0, nTurned = 0, nMats = 0; var No = new List<string>(); var Many = new List<string>();
			foreach( var g in Lists( f, w ).Where( q => q.M.M.Layers[0].TwoSided != 0 ).GroupBy( q => q.M.Vol + "." + q.M.Compiled ) ) {
				var Ls = g.ToList(); int nTris = Ls.Sum( l => l.In.Count ) / 2; nAll += nTris; nMats++; string sN = g.Key + " " + Ls[0].M.M.Layers[0].Texnames[0] + " (" + nTris + ")"; if( Ls.Count > 2 || Ls.Any( l => l.C.Strips.Count > 0 || l.In.Count != l.Want.Count ) ) { No.Add( sN + " strips" ); continue; }
				// (each list's triangles as compiled: which one, by its material and number, and which side the source has as its back)
				var Seq = new List<List<Tuple<string, bool>>>(); var MatOf = new Dictionary<string, Tuple<Mat, int>>();
				foreach( ListIn l in Ls ) { var At = new Dictionary<string, Queue<int>>(); for( int k = 0; k < l.In.Count; k++ ) { string q = Decompile._RotKey( l.In[k][0], l.In[k][1], l.In[k][2] ); Queue<int> z; if( !At.TryGetValue( q, out z ) ) At[q] = z = new Queue<int>(); z.Enqueue( k ); } Seq.Add( l.Want.Select( t => { int k = At[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue(); string n = l.FromM[k].Seg + "/" + l.FromM[k].Idx + "/" + l.From[k]; MatOf[n] = Tuple.Create( l.FromM[k], l.From[k] ); return Tuple.Create( n, l.Back[k] ); } ).ToList() ); }
				if( Seq.Count == 1 ) Seq.Add( new List<Tuple<string, bool>>() ); int nBest = -1, nLeast = int.MaxValue, nOk = 0;
				for( int s0 = 0; s0 <= Math.Min( nTris, Seq[0].Count ); s0++ ) {
					int s1 = nTris - s0; if( s1 > Seq[1].Count ) continue; var In = new HashSet<string>(); if( !Seq[0].Take( s0 ).Concat( Seq[1].Take( s1 ) ).All( t => In.Add( t.Item1 ) ) ) continue;
					// (the pairs that stand the other way round among the backs)
					var F = new Dictionary<string, int>(); int n = 0; foreach( var t in Seq[0].Take( s0 ) ) F[t.Item1] = n++; n += 1000000; foreach( var t in Seq[1].Take( s1 ) ) F[t.Item1] = n++; int nInv = 0;
					for( int l = 0; l < 2; l++ ) { var B = Seq[l].Skip( l == 0 ? s0 : s1 ).Select( t => F[t.Item1] ).ToList(); for( int a = 0; a < B.Count; a++ ) for( int b = a + 1; b < B.Count; b++ ) if( B[b] < B[a] && (B[a] < 1000000) == (B[b] < 1000000) ) nInv++; }
					nOk++; if( nInv < nLeast ) { nLeast = nInv; nBest = s0; }
				}
				if( nBest < 0 ) { No.Add( sN + " no cut" ); continue; } if( nLeast > 0 ) Many.Add( sN + " " + nBest + "+" + (nTris - nBest) + ": " + nLeast + " pairs in another order" );
				foreach( var t in Seq[0].Take( nBest ).Concat( Seq[1].Take( nTris - nBest ) ) ) if( t.Item2 ) { _TurnOver( MatOf[t.Item1].Item1, MatOf[t.Item1].Item2 ); nTurned++; }
			}
			return string.Format( "{0} two-sided triangles in {1} materials, {2} turned over; not told: {3}; parts in another order: {4}", nAll, nMats, nTurned, No.Count == 0 ? "none" : string.Join( ", ", No ), Many.Count == 0 ? "none" : string.Join( ", ", Many ) );
		}
'''
s=s[:i]+new+s[j:]
open(p,'w',encoding='utf-8',newline='').write(s)
