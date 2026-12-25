p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("		public static int ChainsFixed;","		public static long ChainWork = 0;				// (triangles added to sums a mesh, in thousands; past it no round is begun: --chainwork n, 0 no limit)\n		static long s_nChainWork;\n		public static int ChainsFixed;")
r("					if( aP[p + 1] == null ) aP[p + 1] = new _Place();\n","					if( aP[p + 1] == null ) aP[p + 1] = new _Place();\n						s_nChainWork += A.S.Count;\n						foreach( _Var V in T.At[p] ) s_nChainWork += (long)A.S.Count * V.An.Length;\n") if "					if( aP[p + 1] == null ) aP[p + 1] = new _Place();\n" in s else None
r("			_NetsKept.Clear();\n","			_NetsKept.Clear(); s_nChainWork = 0;\n")
r("				uint[][] aNow = Ctxs.Select","				if( ChainWork > 0 && s_nChainWork / 1000 > ChainWork ) { _ComboNote( \"{0} {1}: no more rounds, {2} million triangles summed\", Mesh.Name, sName, s_nChainWork / 1000000 ); break; }\n				uint[][] aNow = Ctxs.Select")
r("{4} steps off, {5}{6}\", Mesh.Name","{4} steps off, {5}{6}; {7} million triangles summed so far\", Mesh.Name")
r("nFits > 0 ? \", \" + nFits + \" tried with positions\" : \"\" );","nFits > 0 ? \", \" + nFits + \" tried with positions\" : \"\", s_nChainWork / 1000000 );")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='''				if( asArgs[i] == "--nosumchain" )'''
s=s.replace(a,'''				if( asArgs[i] == "--chainwork" && i + 1 < asArgs.Length ) { Decompile.ChainWork = long.Parse( asArgs[++i] ); continue; }
'''+a,1)
open(p,'w',encoding='utf-8',newline='').write(s)
