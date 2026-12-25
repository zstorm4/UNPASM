p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("			public void Cut( Func<_S6, double> Off ) {","			// (nOwn: the sum of the lists as they stand, which stays whatever its distance: a list far from its target else loses the one way that is known to be right)\n			public void Cut( Func<_S6, double> Off, ulong nOwn ) {")
r("				List<_S6> s0 = S;\n","				List<_S6> s0 = S;\n				int nAtOwn;\n")
r("				List<_S6> S2 = new List<_S6>( K.Count );","				if( At.TryGetValue( nOwn, out nAtOwn ) && !K.Contains( nAtOwn ) ) K[K.Count - 1] = nAtOwn;\n				List<_S6> S2 = new List<_S6>( K.Count );")
r("					Q.Cut( Off );\n","					Q.Cut( Off, _Key6( ref e ) );\n")
r("						_S6 b = B[p];\n","						_S6 b = B[p], own = b;\n						if( !K.Hold ) { own.A = p == 0 ? L.Start[1 - w][0] : 0; own.B = p == 0 ? L.Start[1 - w][1] : 0; own.C = p == 0 ? L.Start[1 - w][2] : 0; }\n")
i=s.index("						} );\n						T.From[p]"); s=s[:i]+"						}, _Key6( ref own ) );\n"+s[i+len("						} );\n"):]
r("					_S6 e = c + 1 < Base.Count ? Base[c + 1] : b0;\n","					_S6 e = c + 1 < Base.Count ? Base[c + 1] : b0;\n					e.A = e.B = e.C = 0;\n")
r("if( bDone || Got == null || nBest >= nWas || !Write( Got ) ) break;","if( bDone ) break;\n				if( Got == null && nRound < 2 ) continue;		// (none legal: once more, other ways drawn)\n				if( Got == null || nBest >= nWas || !Write( Got ) ) break;")
open(p,'w',encoding='utf-8',newline='').write(s)
