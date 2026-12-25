p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("""		static bool _ChainPass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
			bool bAny = false;
""","""		static bool _ChainPass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
			bool bAny = false;
#if LMTOOLS
			// (lab, UNPASM_CHAINTO=1: every list only taken as near to UNPASM_CHAINREF's order as legal changes bring it, and written so)
			if( Environment.GetEnvironmentVariable( "UNPASM_CHAINTO" ) != null ) {
				foreach( _SegCtx x in Ctxs ) foreach( _Redo q in x.Redos ) {
					_CList L = _MakeCList( Mesh, x, q );
					if( L == null ) continue;
					_Link K = new _Link { L = L, Ref = _RefOf( Mesh, L ) };
					if( K.Ref == null ) continue;
					int nWas = ChainNets; bOnlyNets = true;
					_ChainVars( Mesh, K, 0 );
					bOnlyNets = false;
					int[] anAt = new int[L.N];
					for( int i = 0; i < L.N; i++ ) anAt[K.Ref[i] / 3] = i;
					Func<int[], int> Far = o => Enumerable.Range( 0, L.N ).Sum( i => Math.Abs( i - anAt[o[i] / 3] ) + (o[i] == K.Ref[anAt[o[i] / 3]] ? 0 : 2) );
					if( K.Nets.Count == 0 ) continue;
					int[] an = K.Nets.OrderBy( n => Far( n.Base ) ).First().Base;
					Console.WriteLine( "  chainto: {0} seg {1} list at {2}: {3} from it{4}", Mesh.Name, x.Seg, L.C.ListStart, Far( an ), _WriteCombo( Mesh, L, an ) ? "" : ", not written" );
				}
				return false;
			}
#endif
""")
r("			nAsked = 0;\n			for( int n = 0; n < K.Nets.Count","			nAsked = 0;\n			if( bOnlyNets ) return \"\";\n			for( int n = 0; n < K.Nets.Count")
r("		class _Var { public int Lo","		static bool bOnlyNets;\n		class _Var { public int Lo")
s=s.replace("					int nWas = ChainNets; bOnlyNets = true;","					bOnlyNets = true;").replace("bOnlyNets","s_bOnlyNets")
open(p,'w',encoding='utf-8',newline='').write(s)
