p='src/core/Decompile.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("""			List<int> Left = null, Order = null, First = null;
			bool bLod = false;
""","""			// (every order that holds the same way, for SumChain.cs: of several that may come next the one that stood first is a choice)
			if( SumChain && Mesh.Segs[s].BoneMtxCount <= 1 ) {
				List<List<int>> All = new List<List<int>>();
				List<int> At = new List<int>();
				HashSet<long> InN = new HashSet<long>();
				int nSteps = 0;
				Action Go = null;
				Go = () => {
					if( ++nSteps > 20000 || All.Count >= ChainPlaces * 8 ) return;
					if( At.Count == nCount ) { All.Add( At.ToList() ); return; }
					Dictionary<int, long> Low = new Dictionary<int, long>();
					List<int> L = Enumerable.Range( 0, nCount ).Where( u => !At.Contains( u ) ).ToList();
					foreach( int u in L ) foreach( long v in Verts[u] ) { long nLow; if( !InN.Contains( v ) && (!Low.TryGetValue( (int)(v >> 32), out nLow ) || v < nLow) ) Low[(int)(v >> 32)] = v; }
					foreach( int u in L ) {
						List<long> Own = Verts[u].Where( v => !InN.Contains( v ) ).ToList();
						if( Own.Count > 0 && Own.Min() != Low[(int)(Own[0] >> 32)] ) continue;
						if( L.Any( o => o != u && (Before.Contains( ((long)o << 32) | (uint)u ) || (o < u && UnitMtl[U[o]] == UnitMtl[U[u]]) || (abNew[u] && abNew[o] && UnitMtl[U[o]] < UnitMtl[U[u]]) || (SegMtlLodMajor && LodBefore( o, u ))) ) ) continue;
						foreach( long v in Own ) InN.Add( v );
						At.Add( u );
						Go();
						At.RemoveAt( At.Count - 1 );
						foreach( long v in Own ) InN.Remove( v );
					}
				};
				Go();
				if( All.Count > 1 ) _MtlPlaces[Ape] = All.Select( o => o.Select( u => U[u] ).ToList() ).ToList();
			}
			List<int> Left = null, Order = null, First = null;
			bool bLod = false;
""")
r("			_NoDrawPackets.Clear();\n","			_NoDrawPackets.Clear(); _MtlPlaces.Clear();\n")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
r("		public static int ChainsFixed;","""		public static int ChainPlaces = 12;				// (other orders of a segment's materials asked, where vertices and collision data leave them open: --chainplaces n)
		static Dictionary<ApeSegment, List<List<ApeMaterial>>> _MtlPlaces = new Dictionary<ApeSegment, List<List<ApeMaterial>>>();		// (_SegMaterialOrder's)
		public static int ChainsFixed;""")
r("|| (kv.Key != null && _ChainOne( Mesh, f, Ctxs, kv.Key, null, true )) )","|| (kv.Key != null && (_ChainOne( Mesh, f, Ctxs, kv.Key, null, true ) || _ChainPlacePass( Mesh, f, Ctxs, kv.Key ))) )")
r("		// (one of them, X or M.  bFree","""		// (the segment's materials in the other orders that the vertices' numbers and the collision data allow, the segment asked again in each)
		static bool _ChainPlacePass( XbMesh Mesh, ApeFile f, List<_SegCtx> Ctxs, _SegCtx X ) {
			List<List<ApeMaterial>> Orders;
			if( !_MtlPlaces.TryGetValue( X.Ape, out Orders ) ) { _ComboNote( "{0} seg {1}: its materials have one order", Mesh.Name, X.Seg ); return false; }
			List<ApeMaterial> Was = X.Ape.Materials.ToList();
			Action<List<ApeMaterial>> Put = L => { X.Ape.Materials.Clear(); X.Ape.Materials.AddRange( L ); };
			Func<string> Key = () => string.Join( " ", _KongMtls( X.Ape ).Select( m => Was.IndexOf( m ) ) );
			HashSet<string> Known = new HashSet<string> { Key() };
			int nAsked = 0;
			foreach( List<ApeMaterial> O in Orders ) {
				if( nAsked >= ChainPlaces ) break;
				// (materials put in since stay where they are)
				Queue<ApeMaterial> Q = new Queue<ApeMaterial>( O.Where( m => Was.Contains( m ) ) );
				Put( Was.Select( m => O.Contains( m ) ? Q.Dequeue() : m ).ToList() );
				string sKey = Key();
				if( !Known.Add( sKey ) || !_CutsHold( Mesh, X ) ) { Put( Was ); continue; }
				nAsked++;
				bool bDone = !_SphereOff( Mesh, X ) || _ChainOne( Mesh, f, Ctxs, X, null, false );
				_ComboNote( "{0} seg {1}: its materials in the order {2}: {3}", Mesh.Name, X.Seg, sKey, bDone ? "right" : "not right" );
				if( bDone ) return true;
				Put( Was );
			}
			_ComboNote( "{0} seg {1}: {2} orders of its materials hold, {3} others asked", Mesh.Name, X.Seg, Orders.Count, nAsked );
			return false;
		}
		// (one of them, X or M.  bFree""")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='''				if( asArgs[i] == "--nosumchain" )'''
s=s.replace(a,'''				if( asArgs[i] == "--chainplaces" && i + 1 < asArgs.Length ) { Decompile.ChainPlaces = int.Parse( asArgs[++i] ); continue; }
'''+a)
open(p,'w',encoding='utf-8',newline='').write(s)
