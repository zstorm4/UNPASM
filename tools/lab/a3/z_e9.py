p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("static List<int[]> _UndrawnOrders( ApeSegment Ape, ApeMaterial m ) {","static List<int[]> _UndrawnOrders( XbMesh Mesh, _SegCtx x, ApeMaterial m ) {\n			ApeSegment Ape = x.Ape;")
r("_UndrawnOrders( X.Ape, m )","_UndrawnOrders( Mesh, X, m )")
r("""			long[] anPacket;
			if( !_NoDrawPackets.TryGetValue( m, out anPacket ) || anPacket.Length != N ) anPacket = null;
			List<int[]> Out = new List<int[]> { Enumerable.Range( 0, N ).ToArray() };
			if( anPacket == null ) return Out;		// (nothing known of their order: as it stands)
""","""			List<int[]> Out = new List<int[]> { Enumerable.Range( 0, N ).ToArray() };
			// (each triangle's packet and its place there, by its corners' places; none where pasm made no collision triangle of it)
			XbSeg Seg = Mesh.Segs[x.Seg];
			if( Seg.BoneMtxCount > 1 ) return Out;
			bool bBone = Mesh.Bones.Count > 0 && Seg.BoneMtxCount == 1 && Seg.BoneMtxIndex[0] < Mesh.Bones.Count;
			Func<Vec3, string> S1 = p => (p.X + 0f).ToString( "R" ) + "," + (p.Y + 0f).ToString( "R" ) + "," + (p.Z + 0f).ToString( "R" );
			Func<IEnumerable<Vec3>, string> Key = P => string.Join( ";", P.Select( S1 ).OrderBy( q => q, StringComparer.Ordinal ) );
			Dictionary<string, List<XbCollTri>> By = Mesh.CollTris.Where( t => t.Seg == x.Seg ).GroupBy( t => Key( t.Idx.Select( i => _VPos( Mesh, t.VB, i ) ) ) ).ToDictionary( g => g.Key, g => g.ToList() );
			long[] anPacket = new long[N];
			int[] anPlace = new int[N];
			for( int t = 0; t < N; t++ ) {
				List<XbCollTri> L;
				anPacket[t] = -1 - t;
				if( !By.TryGetValue( Key( Enumerable.Range( 0, 3 ).Select( k => Ape.Verts[(int)Ape.Indices[nFirst + t * 3 + k]].Pos ).Select( p => bBone ? _PasmToBone( Mesh.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p ) : p ) ), out L ) ) continue;
				if( L.Count > 1 ) return Out;		// (two at one place, a drawn one's among them: not told apart)
				anPacket[t] = ((long)L[0].Tree << 40) | ((long)L[0].Node << 16) | (uint)L[0].Packet;
				anPlace[t] = L[0].Order;
			}
			for( int t = 0; t < N; t++ ) for( int q = t + 1; q < N; q++ ) if( anPacket[q] == anPacket[t] && anPlace[q] < anPlace[t] ) return Out;
""")
open(p,'w',encoding='utf-8',newline='').write(s)
