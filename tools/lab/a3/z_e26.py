p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("			for( int nRound = 0; nRound < ChainRounds && !bDone; nRound++ ) {","""			// (a segment whose materials can be let go: two rounds with them held, then its materials' places, then free; free from half as many orders of each list again, and all rounds)
			bool bCanFree = X != null && !bFree && X.Redos.Any( q => Mesh.Materials.Any( m => m.Clusters.Contains( q.Cluster ) && m.Clusters.Any( c => c.Seg != X.Seg ) ) );
			int nNetsWas = ChainNets;
			for( int nRound = 0; nRound < (bCanFree ? Math.Min( 2, ChainRounds ) : ChainRounds) && !bDone; nRound++ ) {""")
r("				foreach( _Link K in Chain ) if( K.L != null ) sVars += \" \" + _ChainVars( Mesh, K, nRound );","				if( bFree ) ChainNets = nNetsWas * 3 / 2;\n				try { foreach( _Link K in Chain ) if( K.L != null ) sVars += \" \" + _ChainVars( Mesh, K, nRound + (bFree ? 8 : 0) ); } finally { ChainNets = nNetsWas; }")
open(p,'w',encoding='utf-8',newline='').write(s)
