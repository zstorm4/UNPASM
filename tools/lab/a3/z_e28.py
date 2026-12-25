p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("			nAskedAll += nAsked; nLegalAll += nLegal;\n","			nAskedAll += nAsked; nLegalAll += nLegal;\n			s_nChainWork += (long)nAsked * N * 3;		// (an order put to the stripper: some three sums a triangle, by the clock on gomdgrunt01 and gowt_rat)\n")
r("			nAsked = 0;\n			if( s_bOnlyNets )","			s_nChainWork += (long)nAsked * N * 3;\n			nAsked = 0;\n			if( s_bOnlyNets )")
open(p,'w',encoding='utf-8',newline='').write(s)
