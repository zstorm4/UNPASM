p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:90])
    s=s.replace(a,b)
i=s.index("				if( (!bOnlyFree && _ChainOne("); j=s.index("{ bAny = true; ChainsFixed++; }",i)
print(s[i:j])
s=s[:i]+"""				// (one round with the materials as they stand, one in each of their other orders, which use the same orders of the lists' stretches; then the rounds left; then free)
				if( kv.Key == null ? _ChainOne( Mesh, f, Ctxs, null, kv.Value, false, 0, ChainRounds )
					: (!bOnlyFree && (_ChainOne( Mesh, f, Ctxs, kv.Key, null, false, 0, 1 ) || _ChainPlacePass( Mesh, f, Ctxs, kv.Key ) || _ChainOne( Mesh, f, Ctxs, kv.Key, null, false, 1, ChainRounds )))
					|| _ChainOne( Mesh, f, Ctxs, kv.Key, null, true, 0, ChainRounds ) ) """+s[j:]
r("_SegCtx X, XbMaterial M, bool bFree ) {","_SegCtx X, XbMaterial M, bool bFree, int nFrom, int nTo ) {")
r("|| _ChainOne( Mesh, f, Ctxs, X, null, false );","|| _ChainOne( Mesh, f, Ctxs, X, null, false, 0, 1 );")
r("!_ChainOne( Mesh, f, Ctxs, null, m, false )","!_ChainOne( Mesh, f, Ctxs, null, m, false, 0, ChainRounds )")
r("for( int nRound = 0; nRound < (bCanFree ? Math.Min( 2, ChainRounds ) : ChainRounds) && !bDone; nRound++ ) {","for( int nRound = nFrom; nRound < (bCanFree ? Math.Min( 2, nTo ) : nTo) && !bDone; nRound++ ) {")
r("if( Got == null && nRound < 2 ) continue;","if( Got == null && nRound < 2 && nRound + 1 < nTo ) continue;")
r("		public static long ChainWork = 0;","		public static long ChainWork = 40000000;")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/src/core/PrimOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
r("_ChainOne( Mesh, f, Ctxs, x, null, false );","_ChainOne( Mesh, f, Ctxs, x, null, false, 0, 1 );")
open(p,'w',encoding='utf-8',newline='').write(s)
