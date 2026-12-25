p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("""for( int nTry = 0, nTo = 0; nTry < ChainWalk * 20 && nAsked < ChainWalk && K.Nets.Count < ChainNets; nTry++ ) {
""","""for( int nTry = 0, nTo = 0, nMade = 1, nTook = 0; nTry < ChainWalk * 20 && nAsked < ChainWalk && nMade < ChainNets; nTry++ ) {
					// (a list with few legal changes: by what was asked)
					if( nTook >= N * 8 || (nAsked >= ChainWalk / ChainNets * nMade && nTo > nTook) ) { nMade++; if( nTook > 0 && _ComboLegal( Mesh, L, an ) ) NewNet(); nTook = 0; }
""")
r("""					if( ++nTo % (N * 8) == 0 && _ComboLegal( Mesh, L, an ) ) NewNet();
""","""					nTook++; nTo++;
""")
# refactor
i=s.index("			foreach( var kv in Do ) {\n"); j=s.index("				uint[][] aIdx = Ctxs.Select")
s=s[:i]+"""			foreach( var kv in Do ) {
				if( kv.Key != null ? !_SphereOff( Mesh, kv.Key ) : !_MtlOff( Mesh, kv.Value ) ) continue;
				if( _ChainOne( Mesh, f, Ctxs, kv.Key, kv.Value, false ) || (kv.Key != null && _ChainOne( Mesh, f, Ctxs, kv.Key, null, true )) ) { bAny = true; ChainsFixed++; }
			}
			return bAny;
		}
		// (one of them, X or M.  bFree: the materials of X's lists that have others elsewhere not held, but put right by those others after)
		static bool _ChainOne( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, _SegCtx X, XbMaterial M, bool bFree ) {
				string sName = (X != null ? "seg " + X.Seg : "material " + Mesh.Materials.IndexOf( M )) + (bFree ? " (its materials free)" : "");
				int w = X != null ? 0 : 1;
"""+s[j:]
r("				List<_SegCtx> HadSeg =","""				List<XbMaterial> Loose = new List<XbMaterial>();
				if( bFree ) {
					Loose = Had.Where( m => m.Clusters.Count > 1 && m.Clusters.Count( c => X.Redos.Any( q => q.Cluster == c ) ) > 0 && m.Clusters.Any( c => c.Seg != X.Seg ) ).ToList();
					if( Loose.Count == 0 ) return false;
					Had.RemoveAll( m => Loose.Contains( m ) );
				}
				List<_SegCtx> HadSeg =""")
r("Hold = nM == 1 || (nM == 0 && L.M.Clusters.Count == 1) } );","Hold = !Loose.Contains( L.M ) && (nM == 1 || (nM == 0 && L.M.Clusters.Count == 1)) } );")
r("				if( bDone ) { bAny = true; ChainsFixed++; _ComboNote( \"{0} {1}: put right by its chain\", Mesh.Name, sName ); continue; }\n","""				if( bDone && bFree ) foreach( XbMaterial m in Loose ) if( _MtlOff( Mesh, m ) && !_ChainOne( Mesh, f, Ctxs, null, m, false ) ) { bDone = false; break; }
				if( bDone && bFree && (Loose.Any( m => _MtlSumRight( Mesh, m, null, null ) != 1 ) || OnSeg.Any( x => _SphereOff( Mesh, x ) ) || _SphereOff( Mesh, X )) ) bDone = false;
				if( bDone ) { _ComboNote( "{0} {1}: put right by its chain", Mesh.Name, sName ); return true; }
""")
r("""				_FinalOrder = WasFinal;
			}
			return bAny;
""","""				_FinalOrder = WasFinal;
				return false;
""")
# dedent the body of _ChainOne by one tab
i=s.index("		static bool _ChainOne("); k=s.index("\n",i)+1; j=s.rindex("		}\n	}\n}")
s=s[:k]+"\n".join(l[1:] if l.startswith("				") else l for l in s[k:j].split("\n"))+s[j:]
open(p,'w',encoding='utf-8',newline='').write(s)
