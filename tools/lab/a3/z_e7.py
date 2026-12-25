p='src/core/PrimOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("					if( !MtlOf.TryGetValue( c, out am ) ) { bKnown = false; continue; }","					if( !MtlOf.TryGetValue( c, out am ) && (am = _MtlByFaces( Mesh, x, c, Was, MtlOf )) == null ) { bKnown = false; continue; }\n					MtlOf[c] = am;")
r("		static IEnumerable<int[]> _PrimPerms( int n ) {","""		// (the .ape's material of a list too short to be searched, which the segment's lists for that do not name: by its triangles' places)
		static ApeMaterial _MtlByFaces( XbMesh Mesh, _SegCtx x, XbCluster c, List<ApeMaterial> Mtls, Dictionary<XbCluster, ApeMaterial> Taken ) {
			XbSeg Seg = Mesh.Segs[x.Seg];
			if( Seg.BoneMtxCount > 1 ) return null;
			bool bBone = Mesh.Bones.Count > 0 && Seg.BoneMtxCount == 1 && Seg.BoneMtxIndex[0] < Mesh.Bones.Count;
			Func<Vec3, string> S1 = p => (p.X + 0f).ToString( "R" ) + "," + (p.Y + 0f).ToString( "R" ) + "," + (p.Z + 0f).ToString( "R" );
			Func<IEnumerable<Vec3>, string> Key = P => string.Join( ";", P.Select( S1 ).OrderBy( s => s, StringComparer.Ordinal ) );
			List<int[]> T = Mesh.Triangles( c );
			string sWant = Key( T.SelectMany( t => t ).Select( i => _VPos( Mesh, c.VB, i ) ) );
			foreach( ApeMaterial m in Mtls ) {
				if( (m.Flags & 0x01) != 0 || (int)m.NumIndices != T.Count * 3 || Taken.ContainsValue( m ) ) continue;
				if( Key( Enumerable.Range( (int)m.FirstIndex, (int)m.NumIndices ).Select( k => x.Ape.Verts[(int)x.Ape.Indices[k]].Pos ).Select( p => bBone ? _PasmToBone( Mesh.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p ) : p ) ) == sWant ) return m;
			}
			return null;
		}
		static IEnumerable<int[]> _PrimPerms( int n ) {""")
open(p,'w',encoding='utf-8',newline='').write(s)
