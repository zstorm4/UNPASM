p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("			foreach( var q in Ends ) {\n				if(","			foreach( var q in Ends.SelectMany( e => Enumerable.Range( 0, e.Key > 0 && e.Key <= ChainTol && Mesh.Bones.Count > 0 ? ChainWays : 1 ).Select( v => new { e.Key, e.Value, Way = v } ) ) ) {\n				if(")
r("Random Rng = new Random( nEnd * 31 + K.L.N );","Random Rng = new Random( nEnd * 31 + K.L.N + q.Way * 7919 );")
r("for( int nTry = 0; nTry < ChainPaths && anGot == null; nTry++ ) {","for( int nTry = q.Way; nTry < ChainPaths + q.Way && anGot == null; nTry++ ) {")
r("ChainFits = 8;","ChainFits = 8, ChainWays = 1;")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='''				if( asArgs[i] == "--nosumchain" )'''
s=s.replace(a,'''				if( asArgs[i] == "--chainfits" && i + 2 < asArgs.Length ) { Decompile.ChainFits = int.Parse( asArgs[++i] ); Decompile.ChainWays = int.Parse( asArgs[++i] ); Decompile.ChainHits = Math.Max( Decompile.ChainHits, Decompile.ChainFits ); continue; }
'''+a)
open(p,'w',encoding='utf-8',newline='').write(s)
