p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
s=s.replace("		class _ChainAt { public int[] From = null, Var = null; }		// (_ChainPar a state: the state it came from, at Lo of the stretch, and which: 0 the triangle as it stands)\n","")
s=s.replace("			public int[][] From, Var;					// (by place)","			public int[][] From, Var;					// (by place, _ChainPar a state: the state it came from, at Lo of the stretch, and which: 0 the triangle as it stands)")
for a in "XYZABC": s=s.replace("FBits.Of( s.%s )"%a,"(uint)FBits.Of( s.%s )"%a)
s=s.replace("Q.Put( ref s, i, v + 1 ); }","Q.Put( ref s, i, p * ChainPerPlace + v + 1 ); }")
s=s.replace("""									// (which place it began at: found by its end)
									_Var V = K.ByEnd[p][v - 1];
""","""									_Var V = K.At[(v - 1) / ChainPerPlace][(v - 1) % ChainPerPlace];
""")
s=s.replace("an order of each list, or null.  bExact false: the nearest one's...","an order of each link's list (null: none legal whose steps\n		// off are Good).  nBest: the steps off of what is given, or of the nearest sum...")
tail="""			return null;
		}
	}
}
"""
assert s.endswith(tail)
s=s[:-len("	}\n}\n")]+"""		// What is still off: each segment (or material) by its lists' chain, from the nearest order of the round before where none has the sum.  True: something put right...
		static bool _ChainPass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs ) {
			bool bAny = false;
			List<KeyValuePair<_SegCtx, XbMaterial>> Do = Ctxs.Where( x => _SphereOff( Mesh, x ) ).Select( x => new KeyValuePair<_SegCtx, XbMaterial>( x, null ) ).ToList();
			Do.AddRange( Mesh.Materials.Where( m => m.Clusters.Count > 0 ).Select( m => new KeyValuePair<_SegCtx, XbMaterial>( null, m ) ) );
			foreach( var kv in Do ) {
				_SegCtx X = kv.Key;
				XbMaterial M = kv.Value;
				if( X != null ? !_SphereOff( Mesh, X ) : !_MtlOff( Mesh, M ) ) continue;
				string sName = X != null ? "seg " + X.Seg : "material " + Mesh.Materials.IndexOf( M );
				int w = X != null ? 0 : 1;
				uint[][] aIdx = Ctxs.Select( x => x.Ape.Indices.ToArray() ).ToArray();
				Vec3[][] Pos0 = f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
				Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>( _FinalOrder );
				Action PutPos = () => { for( int s = 0; s < Pos0.Length; s++ ) for( int i = 0; i < Pos0[s].Length; i++ ) f.Segments[s].Verts[i].Pos = Pos0[s][i]; };
				List<XbMaterial> Had = Mesh.Materials.Where( m => m.Clusters.Count > 0 && _MtlSumRight( Mesh, m, null, null ) == 1 ).ToList();
				List<_SegCtx> HadSeg = Ctxs.Where( x => _SegSumRight( Mesh, x.Seg, x.Ape ) ).ToList(), OnSeg = Ctxs.Where( x => !_SphereOff( Mesh, x ) ).ToList();
				bool bDone = false;
				long nWas = long.MaxValue;
				for( int nRound = 0; nRound < ChainRounds && !bDone; nRound++ ) {
					List<_Link> Chain = new List<_Link>();
					string sVars = "";
					float fMul; float[] afWant;
					List<_CList> Ls = Ctxs.Where( x => X == null || x == X ).SelectMany( x => x.Redos.Where( r => M == null || M.Clusters.Contains( r.Cluster ) ).Select( r => _MakeCList( Mesh, x, r ) ) ).Where( L => L != null ).ToList();
					if( Ls.Count == 0 ) break;
					if( X != null ) {
						fMul = Ls[0].Mul[0]; afWant = Ls[0].Want[0];
						foreach( ApeMaterial m in _KongMtls( X.Ape ) ) {
							_CList L = Ls.FirstOrDefault( l => l.R.Mtl == m );
							if( L == null ) { List<Vec3> Fix = new List<Vec3>(); _MtlCorners( X.Ape, m, Fix ); Chain.Add( new _Link { Fix = _Flat( Fix ) } ); continue; }
							int nM = _MtlSumRight( Mesh, L.M, null, null );
							Chain.Add( new _Link { L = L, Hold = nM == 1 || (nM == 0 && L.M.Clusters.Count == 1) } );
						}
					} else {
						fMul = Ls[0].Mul[1]; afWant = Ls[0].Want[1];
						if( fMul == 0 ) break;
						foreach( XbCluster c in M.Clusters ) {
							_CList L = Ls.FirstOrDefault( l => l.C == c );
							if( L == null ) { Chain.Add( new _Link { Fix = _Flat( _KnownOrder( Mesh, c ).SelectMany( t => t ).Select( i => _VPos( Mesh, c.VB, i ) ).ToList() ) } ); continue; }
							Chain.Add( new _Link { L = L, Hold = HadSeg.Contains( L.X ) } );
						}
					}
					foreach( _Link K in Chain ) if( K.L != null ) sVars += " " + _ChainVars( Mesh, K, nRound );
					long nBest;
					bool bPos = X != null && Mesh.Bones.Count > 0;
					List<int[]> O = _ChainRun( Mesh, Chain, w, fMul, afWant, n => n == 0, out nBest );
					long nNear = nBest;
					if( O == null && nBest < nWas && nBest != long.MaxValue ) O = _ChainRun( Mesh, Chain, w, fMul, afWant, n => n < nWas, out nBest );
					_ComboNote( "{0} {1}: chain round {2}, stretches' orders{3}: nearest sum {4} steps off, {5}", Mesh.Name, sName, nRound, sVars, nNear, O == null ? "none legal" : "taken " + nBest );
					if( O == null ) break;
					nWas = nBest;
					bool bWrote = true;
					for( int k = 0; k < O.Count && bWrote; k++ ) if( O[k] != null && !Enumerable.Range( 0, O[k].Length ).All( t => O[k][t] == t * 3 ) ) bWrote = _WriteCombo( Mesh, Chain[k].L, O[k] );
					if( !bWrote || Had.Any( m => _MtlSumRight( Mesh, m, null, null ) != 1 ) || HadSeg.Any( x => !_SegSumRight( Mesh, x.Seg, x.Ape ) ) ) { _ComboNote( "{0} {1}: {2}", Mesh.Name, sName, bWrote ? "another sum lost" : "not written" ); break; }
					bDone = X != null ? !_SphereOff( Mesh, X ) : !_MtlOff( Mesh, M );
					if( !bDone && bPos ) {
						SphereFit.Fit( Mesh, _FitSegs );
						bDone = !_SphereOff( Mesh, X ) && OnSeg.All( x => !_SphereOff( Mesh, x ) );
						if( bDone ) _ComboNote( "{0} {1}: right by positions from an order {2} steps off", Mesh.Name, sName, nBest ); else PutPos();
					}
				}
				if( bDone ) { bAny = true; ChainsFixed++; _ComboNote( "{0} {1}: put right by its chain", Mesh.Name, sName ); continue; }
				PutPos();
				for( int i = 0; i < Ctxs.Count; i++ ) for( int k = 0; k < aIdx[i].Length; k++ ) Ctxs[i].Ape.Indices[k] = aIdx[i][k];
				_FinalOrder = WasFinal;
			}
			return bAny;
		}
	}
}
"""
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/core/ComboOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
a="""				Fitted = BestPos; aIdx = BestIdx; WasFinal = BestFinal;
				Back();
				return;
			}
			ComboLeft++;
"""
assert s.count(a)==1
s=s.replace(a,"""				Fitted = BestPos; aIdx = BestIdx; WasFinal = BestFinal;
				Back();
			}
			// (what is left: by every combination of its lists' local changes, SumChain.cs)
			if( SumChain && nBest > 0 && _ChainPass( Mesh, f, Ctxs ) ) {
				_FitSpheresAndLightmapUVs( Mesh, f );
				if( BestPos == null ) ComboFixed++;
				return;
			}
			if( BestPos == null ) ComboLeft++;
""")
s=s.replace("""			foreach( int[] anPhases in new[] { new[] { 2 }, new[] { 0, 1 }, new[] { 1, 0, 1 } } ) {
""","""			foreach( int[] anPhases in new[] { new[] { 2 }, new[] { 0, 1 }, new[] { 1, 0, 1 } } ) {
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_CHAINONLY" ) != null ) break;
#endif
""")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='''				if( asArgs[i] == "--nouseorder" )'''
assert a in s
s=s.replace(a,'''				if( asArgs[i] == "--nosumchain" ) { Decompile.SumChain = false; continue; }		// (a sum still off not looked for among all the combinations of its lists' local changes: SumChain.cs)...
'''+a)
open(p,'w',encoding='utf-8',newline='').write(s)
