p='src/src/core/Decompile.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("""				List<List<int>> All = new List<List<int>>();
				List<int> At = new List<int>();
""","""				// (first those where the compiled materials come in one order in every LOD: the LODs' meshes are of one multi-material, and the exporter goes
				// through it for each.  grmttitan00 segment 18)
				List<List<int>> All = new List<List<int>>();
				List<int> At = new List<int>();
				bool bAlike = true;
				int nMost = ChainOrders;
				// (o before u here: does a LOD placed already have them the other way round?)
				Func<int, bool> Alike = u => {
					int nMu = UnitMtl[U[u]];
					for( int i = 0; i < At.Count; i++ ) {
						if( U[At[i]].LODIndex != U[u].LODIndex ) continue;
						int nMo = UnitMtl[U[At[i]]];
						for( int j = 0; j < At.Count; j++ ) for( int k = j + 1; k < At.Count; k++ ) if( U[At[j]].LODIndex == U[At[k]].LODIndex && U[At[j]].LODIndex != U[u].LODIndex && UnitMtl[U[At[j]]] == nMu && UnitMtl[U[At[k]]] == nMo ) return false;
					}
					return true;
				};
""")
r("if( ++nSteps > 20000 || All.Count >= ChainPlaces * 8 ) return;","if( ++nSteps > 200000 || All.Count >= nMost ) return;")
r("						foreach( long v in Own ) InN.Add( v );\n","						if( bAlike && !Alike( u ) ) continue;\n						foreach( long v in Own ) InN.Add( v );\n")
r("				Go();\n				if( All.Count > 1 )","				Go();\n				int nAlike = All.Count;\n				bAlike = false; nSteps = 0; nMost += ChainOrders / 4;\n				Go();\n				if( nAlike > 0 ) _MtlAlike[Ape] = nAlike;\n				if( All.Count > 1 )")
r("_MtlPlaces.Clear();\n","_MtlPlaces.Clear(); _MtlAlike.Clear();\n")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
r("		public static int ChainsFixed;","		public static int ChainOrders = 4000;			// (orders of the materials gone through, for the nearest of them)\n		static Dictionary<ApeSegment, int> _MtlAlike = new Dictionary<ApeSegment, int>();		// (how many of them, the first, are alike in every LOD)\n		public static int ChainsFixed;")
i=s.index("			int nAsked = 0;\n			foreach( List<ApeMaterial> O in Orders ) {"); j=s.index("				nAsked++;\n				bool bDone = !_SphereOff( Mesh, X )")
s=s[:i]+"""			int nAsked = 0, nAlike;
			_MtlAlike.TryGetValue( X.Ape, out nAlike );
			// (the sum each gives with the lists as they are: a list's own order moves it by a few of the running sum's steps, a material's place by more.  Half of
			// those asked from the orders alike in every LOD, the nearest first, then the nearest of the others)
			List<KeyValuePair<double, List<ApeMaterial>>>[] aBy = { new List<KeyValuePair<double, List<ApeMaterial>>>(), new List<KeyValuePair<double, List<ApeMaterial>>>() };
			for( int i = 0; i < Orders.Count; i++ ) {
				List<ApeMaterial> O = Orders[i];
				// (materials put in since stay where they are)
				Queue<ApeMaterial> Q = new Queue<ApeMaterial>( O.Where( m => Was.Contains( m ) ) );
				Put( Was.Select( m => O.Contains( m ) ? Q.Dequeue() : m ).ToList() );
				if( !Known.Add( Key() ) ) continue;
				aBy[i < nAlike ? 0 : 1].Add( new KeyValuePair<double, List<ApeMaterial>>( _SegSumSteps( Mesh, X.Seg, X.Ape ).Sum( v => Math.Log( 1 + Math.Abs( (double)v ), 2 ) ), X.Ape.Materials.ToList() ) );
			}
			Put( Was );
			foreach( var kvO in aBy[0].OrderBy( q => q.Key ).Take( aBy[1].Count > 0 ? ChainPlaces * 2 / 3 : ChainPlaces ).Concat( aBy[1].OrderBy( q => q.Key ) ).ToList() ) {
				if( nAsked >= ChainPlaces ) break;
				Put( kvO.Value );
				string sKey = Key() + string.Format( " ({0:F1} off)", kvO.Key );
				if( !_CutsHold( Mesh, X ) ) { Put( Was ); continue; }
"""+s[j:]
r("{2} orders of its materials hold, {3} others asked\", Mesh.Name, X.Seg, Orders.Count, nAsked","{2} orders of its materials hold ({3} alike in every LOD), {4} others asked\", Mesh.Name, X.Seg, Orders.Count, nAlike, nAsked")
open(p,'w',encoding='utf-8',newline='').write(s)
