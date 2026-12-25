exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('core/KindOrder.cs',[
("		public static string PutLists( ApeFile f, XbWorld w, List<string> Lines ) {","""		static void _TurnOver( Mat a, int nTri ) {
			int nAt = (int)a.M.FirstIndex + nTri * 3; uint[] v = { a.Sg.Indices[nAt + 1], a.Sg.Indices[nAt], a.Sg.Indices[nAt + 2] };
			for( int c = 0; c < 3; c++ ) { BinWriter W = new BinWriter(); a.Sg.Verts[(int)v[c]].Write( W ); ApeVert x = ApeVert.Read( new ApeReader( W.ToArray() ) ); x.Norm = new Vec3( -x.Norm.X, -x.Norm.Y, -x.Norm.Z ); a.Sg.Verts.Add( x ); a.Sg.Indices[nAt + c] = (uint)(a.Sg.Verts.Count - 1); }
		}
		// Which face of a two-sided triangle the art has: pasm makes its backs after all the kind's fronts, and a triangle and its back lie in one collision packet
		// (one box, one leaf), which keeps its triangles in their order: so the one that stands first there is the front...
		public static string Fronts( ApeFile f, XbWorld w ) {
			int nAll = 0, nTurned = 0, nNo = 0; var Coll = new Dictionary<XbMesh, Dictionary<string, XbCollTri>>(); var Of = new Dictionary<Mat, Dictionary<int, XbCollTri[]>>();
			foreach( ListIn l in Lists( f, w ).Where( q => q.M.M.Layers[0].TwoSided != 0 ) ) {
				Dictionary<string, XbCollTri> C; if( !Coll.TryGetValue( l.Mesh, out C ) ) { Coll[l.Mesh] = C = new Dictionary<string, XbCollTri>(); foreach( XbCollTri t in l.Mesh.CollTris ) C[t.VB + "/" + Decompile._RotKey( t.Idx[0], t.Idx[2], t.Idx[1] )] = t; }
				for( int k = 0; k < l.In.Count; k++ ) { XbCollTri t; if( !C.TryGetValue( l.C.VB + "/" + Decompile._RotKey( l.In[k][0], l.In[k][1], l.In[k][2] ), out t ) ) continue; Dictionary<int, XbCollTri[]> h; if( !Of.TryGetValue( l.FromM[k], out h ) ) Of[l.FromM[k]] = h = new Dictionary<int, XbCollTri[]>(); XbCollTri[] q; if( !h.TryGetValue( l.From[k], out q ) ) h[l.From[k]] = q = new XbCollTri[2]; q[l.Back[k] ? 1 : 0] = t; }
			}
			foreach( var m in Of ) foreach( var kv in m.Value ) { XbCollTri a = kv.Value[0], b = kv.Value[1]; nAll++; if( a == null || b == null || a.Tree != b.Tree || a.Node != b.Node || a.Packet != b.Packet || a.Order == b.Order ) { nNo++; continue; } if( b.Order < a.Order ) { nTurned++; _TurnOver( m.Key, kv.Key ); } }
			return string.Format( "{0} two-sided triangles that collide, {1} turned over to the face that stands first in its collision packet, {2} not told", nAll, nTurned, nNo );
		}
		public static string PutLists( ApeFile f, XbWorld w, List<string> Lines ) {"""),
])
ed('lmtools/JointOrder.cs',[
("			if( asArgs.Length > 4 && asArgs[1] == \"-fronts\" )","			if( asArgs.Length > 5 && asArgs[1] == \"-putfronts\" ) { using( Mst M = new Mst( asArgs[2] ) ) foreach( string s in asArgs.Skip( 5 ) ) { ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[3], s + \".wld\" ) ) ); Console.WriteLine( \"{0}: {1}\", s, KindOrder.Fronts( f, XbWorld.Read( M, M.Find( s + \".wld\" ) ) ) ); File.WriteAllBytes( Path.Combine( asArgs[4], s + \".wld\" ), f.Write() ); } return 0; }\n			if( asArgs.Length > 4 && asArgs[1] == \"-fronts\" )"),
])
