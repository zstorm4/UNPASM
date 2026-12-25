p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
def r(a,b):
	global s
	assert s.count(a)==1,(s.count(a),a[:70]);s=s.replace(a,b)
r("				var In0 = new HashSet<long>( S[0].Select( Id ) );","""				// (a material the source wrote one-sided has backs of its own, and where they lay among each other tells the fronts' order as
				// well: the item's place is its back's there.  Corrosion volume 2 material 9: the source's fronts alone lay as well either way)
				if( bFold ) {
					var BackAt = new Dictionary<string, Queue<int>>();
					for( int n = nTris / 2; n < nTris; n++ ) {
						string k = _Wound( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 1]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 2]].Pos );
						Queue<int> h; if( !BackAt.TryGetValue( k, out h ) ) BackAt[k] = h = new Queue<int>(); h.Enqueue( n );
					}
					bool bAll = true; var Place = new Dictionary<long, Tuple<int, uint[]>>();
					foreach( var kv in Item ) {
						int[] t = L[(int)(kv.Key >> 32)].Want[(int)(kv.Key & 0xffffffff)]; XbMesh Mesh = L[0].Mesh; int nVB = L[(int)(kv.Key >> 32)].C.VB; Queue<int> h;
						if( !BackAt.TryGetValue( _Wound( Mesh.GetVertex( nVB, t[1] ).Pos, Mesh.GetVertex( nVB, t[0] ).Pos, Mesh.GetVertex( nVB, t[2] ).Pos ), out h ) || h.Count == 0 ) { bAll = false; break; }
						Place[kv.Key] = Tuple.Create( h.Dequeue(), kv.Value.Item2 );
					}
					if( bAll ) Item = Place;
				}
				var In0 = new HashSet<long>( S[0].Select( Id ) );""")
open(p,'w',newline='\n').write(s)
