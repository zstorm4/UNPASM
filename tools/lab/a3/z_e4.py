p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("float[] afWant, Func<long, bool> Good, out long nBest ) {","float[] afWant, long nWas, Func<List<int[]>, long, bool> Take, out long nBest ) {")
i=s.index("		// The chain gone through."); j=s.index("		static List<int[]> _ChainRun")
s=s[:i]+"""		// The chain gone through.  w: the sum it is for (0 the segment's, 1 the material's).  Its ends the nearest first, those under nWas steps off that have legal
		// orders: handed to Take (an order for each link's list) until it says true, and those given back; else the first of them, null where there is
		// none.  nBest: the steps off of what is given back, or of the nearest sum...
"""+s[j:]
r("			int nEnds = 0;\n","			int nEnds = 0;\n			List<int[]> First = null;\n			long nFirst = nBest;\n")
r("if( !Good( q.Key ) || nEnds++ >= ChainHits ) break;","if( q.Key >= nWas || nEnds++ >= ChainHits ) break;")
r("""				nBest = q.Key;
				return R;
			}
			return null;
""","""				if( Take( R, q.Key ) ) { nBest = q.Key; return R; }
				if( First == null ) { First = R; nFirst = q.Key; }
			}
			nBest = nFirst;
			return First;
""")
i=s.index("					long nBest;\n					bool bPos"); j=s.index("				if( bDone ) { bAny = true; ChainsFixed++;")
s=s[:i]+"""					long nBest;
					bool bPos = X != null && Mesh.Bones.Count > 0;
					Action Back = () => {
						PutPos();
						for( int i = 0; i < Ctxs.Count; i++ ) for( int k = 0; k < aNow[i].Length; k++ ) Ctxs[i].Ape.Indices[k] = aNow[i][k];
						_FinalOrder = new Dictionary<XbCluster, List<int[]>>( NowFinal );
					};
					Func<List<int[]>, bool> Write = O => {
						bool bWrote = true;
						for( int k = 0; k < O.Count && bWrote; k++ ) if( O[k] != null && !Enumerable.Range( 0, O[k].Length ).All( t => O[k][t] == t * 3 ) ) bWrote = _WriteCombo( Mesh, Chain[k].L, O[k] );
						if( bWrote && Had.All( m => _MtlSumRight( Mesh, m, null, null ) == 1 ) && HadSeg.All( x => _SegSumRight( Mesh, x.Seg, x.Ape ) ) ) return true;
						_ComboNote( "{0} {1}: {2}", Mesh.Name, sName, bWrote ? "another sum lost" : "not written" );
						Back();
						return false;
					};
					int nFits = 0;
					List<int[]> Got = _ChainRun( Mesh, Chain, w, fMul, afWant, nWas == long.MaxValue ? nWas : Math.Max( nWas, bPos ? ChainTol + 1 : 0 ), ( O, nOff ) => {
						if( nOff > 0 && (!bPos || nOff > ChainTol || nFits >= ChainFits) ) return false;
						if( !Write( O ) ) return false;
						bDone = X != null ? !_SphereOff( Mesh, X ) : !_MtlOff( Mesh, M );
						if( !bDone && bPos ) {
							nFits++;
							SphereFit.Fit( Mesh, _FitSegs );
							bDone = !_SphereOff( Mesh, X ) && OnSeg.All( x => !_SphereOff( Mesh, x ) );
							if( bDone ) _ComboNote( "{0} {1}: right by positions from an order {2} steps off", Mesh.Name, sName, nOff );
						}
						if( !bDone ) Back();
						return bDone;
					}, out nBest );
					_ComboNote( "{0} {1}: chain round {2}, stretches' orders{3}: {4} steps off, {5}{6}", Mesh.Name, sName, nRound, sVars, nBest, bDone ? "right" : Got == null ? "none legal" : "taken", nFits > 0 ? ", " + nFits + " tried with positions" : "" );
					if( bDone || Got == null || nBest >= nWas || !Write( Got ) ) break;
					nWas = nBest;
				}
"""+s[j:]
r("				for( int nRound = 0; nRound < ChainRounds && !bDone; nRound++ ) {\n","				for( int nRound = 0; nRound < ChainRounds && !bDone; nRound++ ) {\n					uint[][] aNow = Ctxs.Select( x => x.Ape.Indices.ToArray() ).ToArray();\n					Dictionary<XbCluster, List<int[]>> NowFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );\n")
r("		public static int ChainsFixed;","		public static int ChainTol = 12, ChainFits = 8;	// (orders so many steps off at most tried with SphereFit, so many a round)\n		public static int ChainsFixed;")
r("					List<int[]> R = new List<int[]>();","					List<int[]> R = new List<int[]>();") if False else None
open(p,'w',encoding='utf-8',newline='').write(s)
