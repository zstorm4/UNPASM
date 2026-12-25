p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
def r(a,b):
	global s
	assert s.count(a)==1,(s.count(a),a);s=s.replace(a,b)
r("public int Id, No; public ApeSegment Sg; }","public int Id, No; public ApeSegment Sg; public bool Later; }")
r("			var Seq = Vol.Where( a => a.Compiled >= 0 ).OrderBy( a => a.Compiled ).ToList();\n","""			var Seq = Vol.Where( a => a.Compiled >= 0 ).OrderBy( a => a.Compiled ).ThenBy( a => a.Idx ).ToList();
			// (several kinds can compile to one material, one that differs in its collision setting or lightmap flags alone: it stands where
			// the first of them was made, and says of the others only that they came later: Journey 1 volume 46, tile05 with another between)
			for( int i = 1; i < Seq.Count; i++ ) Seq[i].Later = Seq[i].Compiled == Seq[i - 1].Compiled;
""")
r("var Drawn = Seqs.Select( q => q.Where( a => a.Compiled >= 0 ).ToList() ).ToList();","var Drawn = Seqs.Select( q => q.Where( a => a.Compiled >= 0 && !a.Later ).ToList() ).ToList();")
r("				if( q[i].Compiled >= 0 ) continue;\n","				if( q[i].Compiled >= 0 && !q[i].Later ) continue;\n")
r("""				Mat Before = q.Take( i ).LastOrDefault( x => x.Compiled >= 0 ), After = q.Skip( i + 1 ).FirstOrDefault( x => x.Compiled >= 0 );
				for( int c = 0; ; c++ ) {""","""				Mat Before = q.Take( i ).LastOrDefault( x => x.Compiled >= 0 && !x.Later ), After = q.Skip( i + 1 ).FirstOrDefault( x => x.Compiled >= 0 && !x.Later );
				if( q[i].Later ) {
					// (a later one: where the source's own order has it, if the world's order lets it, else anywhere after the first)
					Mat First1 = Before, Prev = q.Where( x => x.Compiled >= First1.Compiled && !x.Later && x.Idx < q[i].Idx ).OrderBy( x => x.Idx ).LastOrDefault(), Next = q.Where( x => x.Compiled > First1.Compiled && !x.Later && x.Idx > q[i].Idx ).OrderBy( x => x.Idx ).FirstOrDefault();
					if( Next != null && Prev != null && Next.Compiled > Prev.Compiled ) {
						Nums.Add( new[] { First1.No, k } ); if( Prev != First1 ) Nums.Add( new[] { Prev.No, k } ); Nums.Add( new[] { k, Next.No } );
						if( _Circles( Nums, Base.Count, null ) == 0 ) { q[i].No = k; continue; }
						Nums.RemoveRange( Nums.Count - (Prev != First1 ? 3 : 2), Prev != First1 ? 3 : 2 );
					}
					After = null;
				}
				for( int c = 0; ; c++ ) {""")
r("In[m].Where( a => a.Compiled >= 0 ).Select( a => a.Compiled ).Distinct() ).ToList();","In[m].Where( a => a.Compiled >= 0 ).Select( a => a.Compiled ) ).Distinct().ToList();")
open(p,'w',newline='\n').write(s)
