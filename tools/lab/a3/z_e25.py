p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("public void Put( ref _S6 s, int nFrom, int nVar ) {","public void Put( ref _S6 s, int nFrom, int nVar, bool bStand = false ) {")
r("if( S.Count >= ChainStates * 12 ) return;","if( S.Count >= ChainStates * 12 && !bStand ) return;		// (bStand: the triangle as it stands, always let in)")
r("aP[p + 1].Put( ref s, i, 0 ); }","aP[p + 1].Put( ref s, i, 0, true ); }")
r("public void Cut( Func<_S6, double> Off, ulong nOwn ) {","public void Cut( Func<_S6, double> Off, ulong nOwn, Func<_S6, double> Other = null ) {")
r("				K.AddRange( anBy.Skip( ChainStates / 2 ).OrderBy(","""				// (Other: how far the list's own other sum is.  It must come out exact, and among thousands of sums near the target those that keep it would be crowded out:
				// a quarter of the places are theirs, of the nearest to the target)
				if( Other != null ) {
					K = anBy.Take( ChainStates / 4 ).ToList();
					HashSet<int> In = new HashSet<int>( K );
					K.AddRange( anBy.Where( i => !In.Contains( i ) ).OrderBy( i => Other( s0[i] ) ).ThenBy( i => af[i] ).Take( ChainStates / 4 ).ToList() );
				}
				HashSet<int> Has = new HashSet<int>( K );
				K.AddRange( anBy.Where( i => !Has.Contains( i ) ).OrderBy(""")
r("						}, _Key6( ref own ) );\n","""						}, _Key6( ref own ), K.Hold ? s => Math.Abs( (double)s.A - b.A - afL[0] ) / afLU[0] + Math.Abs( (double)s.B - b.B - afL[1] ) / afLU[1] + Math.Abs( (double)s.C - b.C - afL[2] ) / afLU[2] : (Func<_S6, double>)null );
""")
open(p,'w',encoding='utf-8',newline='').write(s)
