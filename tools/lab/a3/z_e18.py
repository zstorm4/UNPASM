p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
a="if( _ChainOne( Mesh, f, Ctxs, kv.Key, kv.Value, false ) || "
assert s.count(a)==1
s=s.replace(a,"""bool bOnlyFree = false;
#if LMTOOLS
				bOnlyFree = kv.Key != null && Environment.GetEnvironmentVariable( "UNPASM_CHAINFREE" ) != null;		// (lab: a segment's materials free at once)
#endif
				if( (!bOnlyFree && _ChainOne( Mesh, f, Ctxs, kv.Key, kv.Value, false )) || """)
s=s.replace("(_ChainPlacePass( Mesh, f, Ctxs, kv.Key ) ||","((!bOnlyFree && _ChainPlacePass( Mesh, f, Ctxs, kv.Key )) ||")
open(p,'w',encoding='utf-8',newline='').write(s)
