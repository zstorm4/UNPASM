p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
i=s.index("		static string _ChainVars( XbMesh Mesh, _Link K, int nSeed ) {"); j=s.index("{",i)+1
s=s[:j]+"""
			// (a list asked again in the same order, its segment's materials placed otherwise or its other sum let go: its stretches' orders are the same)
			ulong nKey = (_OrderHash( K.L.O0 ) * 1099511628211UL ^ (ulong)K.L.C.ListStart ^ ((ulong)K.L.C.IB << 32)) * 1099511628211UL + (ulong)nSeed;
			List<_Net> Kept;
			if( K.Ref == null && _NetsKept.TryGetValue( nKey, out Kept ) ) { K.Nets = Kept.Select( n => new _Net { Base = n.Base, At = n.At } ).ToList(); return "kept/" + K.Nets.Count; }"""+s[j:]
r("""			return string.Format( "{0}/{1}", nVars, K.Nets.Count );""","""			if( K.Ref == null ) _NetsKept[nKey] = K.Nets;
			return string.Format( "{0}/{1}", nVars, K.Nets.Count );""")
r("		static bool s_bOnlyNets;","		static Dictionary<ulong, List<_Net>> _NetsKept = new Dictionary<ulong, List<_Net>>();\n		static bool s_bOnlyNets;")
r("""		static bool _ChainPass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
			bool bAny = false;
""","""		static bool _ChainPass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
			bool bAny = false;
			_NetsKept.Clear();
""")
r("if( (!bOnlyFree && _ChainOne(","""#if LMTOOLS
				if( kv.Key != null && Environment.GetEnvironmentVariable( "UNPASM_CHAINPLACEFIRST" ) != null && _ChainPlacePass( Mesh, f, Ctxs, kv.Key ) ) { bAny = true; continue; }		// (lab)
#endif
				if( (!bOnlyFree && _ChainOne(""")
open(p,'w',encoding='utf-8',newline='').write(s)
