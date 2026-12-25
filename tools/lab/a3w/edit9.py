p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
i=s.rindex("	}\n}")
s=s[:i]+'''
		// The orders the compiled lists show by themselves.  A list of fewer than 12 triangles, and any list of a two-sided material,
		// is not stripped: it is the source's order and corners as they are.  A two-sided one holds the fronts and then the backs that
		// pasm made of them (corners v1, v0, v2), and pasm parts a volume's list in two by which way a face lies to the sun, so each
		// list is its own fronts and then the backs of the other's: the one place to cut them where both agree tells the fronts.  How
		// the two lists' fronts lay among each other does not show: they keep the places they have here...
		public static string Direct( ApeFile f, XbWorld w ) {
			int nLists = 0, nRight = 0, nPut = 0, nTurned = 0, nLeft = 0;
			foreach( var g in Lists( f, w ).GroupBy( l => l.M ) ) {
				ListIn[] L = g.ToArray(); ApeMaterial m = g.Key.M; ApeSegment sg = g.Key.Sg;
				bool bTwo = m.Layers[0].TwoSided != 0;
				if( !bTwo && L.All( l => l.Want.Count >= 12 ) ) continue;
				nLists += L.Length;
				if( L.Length > 2 || L.Any( l => l.In.Count != l.Want.Count ) || L.Sum( l => l.Want.Count ) != (bTwo ? 2 : 1) * m.NumIndices / 3 ) { nLeft += L.Length; continue; }
				Func<ListIn, int[], bool> IsSame = ( l, x ) => true;
				if( L.All( l => l.Want.Count >= 12 && !bTwo || l.In.Zip( l.Want, ( a, b ) => a.SequenceEqual( b ) ).All( x => x ) ) ) { nRight += L.Length; continue; }
				Func<ListIn, int[], bool, string> At = ( l, t, bBack ) => { string[] q = t.Select( v => _P( l.Mesh.GetVertex( l.C.VB, v ).Pos ) ).ToArray(); return bBack ? q[1] + "|" + q[0] + "|" + q[2] : q[0] + "|" + q[1] + "|" + q[2]; };
				string[][] Face = L.Select( l => l.Want.Select( t => At( l, t, false ) ).ToArray() ).ToArray(), Turn = L.Select( l => l.Want.Select( t => At( l, t, true ) ).ToArray() ).ToArray();
				int nFronts = (int)m.NumIndices / 3; int[] anCut = null;
				if( !bTwo ) anCut = Face.Select( x => x.Length ).ToArray();
				else if( L.Length == 1 ) { if( Enumerable.Range( 0, nFronts ).All( k => Face[0][nFronts + k] == Turn[0][k] ) ) anCut = new[] { nFronts }; }
				else for( int s = 0; s <= nFronts && anCut == null; s++ ) {
					int t = nFronts - s;
					if( s > Face[0].Length || t > Face[1].Length || Face[0].Length - s != t || Face[1].Length - t != s ) continue;
					if( Enumerable.Range( 0, t ).All( k => Face[0][s + k] == Turn[1][k] ) && Enumerable.Range( 0, s ).All( k => Face[1][t + k] == Turn[0][k] ) ) anCut = new[] { s, t };
				}
				if( anCut == null ) { nLeft += L.Length; continue; }
				// (the source's triangles by their corners in turn, each with where it lies)
				var Src = new Dictionary<string, List<int>>();
				for( int n = 0; n < nFronts; n++ ) {
					string k = _Wound( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 1]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 2]].Pos );
					List<int> h; if( !Src.TryGetValue( k, out h ) ) Src[k] = h = new List<int>(); h.Add( n );
				}
				var New = new List<Tuple<int, uint[]>>[L.Length]; bool bOk = true;
				for( int j = 0; j < L.Length && bOk; j++ ) {
					New[j] = new List<Tuple<int, uint[]>>();
					// (a list of 12 or more of a one-sided material stays in the order it has)
					bool bStripped = !bTwo && L[j].Want.Count >= 12;
					for( int k = 0; k < anCut[j] && bOk; k++ ) {
						int[] t = bStripped ? L[j].In[k] : L[j].Want[k];
						Vec3[] p = t.Select( v => L[j].Mesh.GetVertex( L[j].C.VB, v ).Pos ).ToArray();
						List<int> h; bool bTurn = false;
						if( !Src.TryGetValue( _Wound( p[0], p[1], p[2] ), out h ) || h.Count == 0 ) { bTurn = true; if( !bTwo || !Src.TryGetValue( _Wound( p[1], p[0], p[2] ), out h ) || h.Count == 0 ) { bOk = false; break; } }
						int n = h[0];
						if( h.Count > 1 ) n = h.OrderBy( x => Enumerable.Range( 0, 3 ).Sum( c => { XbMesh.Vertex a = L[j].Mesh.GetVertex( L[j].C.VB, t[c] ); return Enumerable.Range( 0, 3 ).Select( e => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + x * 3 + e]] ).Where( e => _P( e.Pos ) == _P( p[c] ) ).Select( e => (double)Math.Abs( a.U[0] - e.U[0] ) + Math.Abs( a.V[0] - e.V[0] ) ).DefaultIfEmpty( 1e9 ).Min(); } ) ).First();
						h.Remove( n );
						uint[] i = new uint[3];
						for( int c = 0; c < 3; c++ ) {
							int e = Enumerable.Range( 0, 3 ).FirstOrDefault( x => _P( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + x]].Pos ) == _P( p[c] ) );
							i[c] = sg.Indices[(int)m.FirstIndex + n * 3 + e];
							if( bTurn ) {
								// (pasm's back was the art's front: its normals the other way)
								BinWriter W = new BinWriter(); sg.Verts[(int)i[c]].Write( W ); ApeVert v = ApeVert.Read( new ApeReader( W.ToArray() ) );
								v.Norm = new Vec3( -v.Norm.X, -v.Norm.Y, -v.Norm.Z ); sg.Verts.Add( v ); i[c] = (uint)(sg.Verts.Count - 1);
							}
						}
						if( bTurn ) nTurned++;
						New[j].Add( Tuple.Create( n, i ) );
					}
				}
				if( !bOk ) { nLeft += L.Length; continue; }
				var All = new List<uint>(); int[] anAt = new int[L.Length];
				while( All.Count < m.NumIndices ) {
					int b = -1;
					for( int j = 0; j < L.Length; j++ ) if( anAt[j] < New[j].Count && (b < 0 || New[j][anAt[j]].Item1 < New[b][anAt[b]].Item1) ) b = j;
					All.AddRange( New[b][anAt[b]++].Item2 );
				}
				for( int k = 0; k < All.Count; k++ ) sg.Indices[(int)m.FirstIndex + k] = All[k];
				nPut += L.Length;
			}
			return string.Format( "lists pasm does not strip: {0}, {1} in retail's order already, {2} put in it ({3} triangles were their backs), {4} left", nLists, nRight, nPut, nTurned, nLeft );
		}
'''+s[i:]
s=s.replace("				Func<ListIn, int[], bool> IsSame = ( l, x ) => true;\n","")
open(p,'w',encoding='utf-8').write(s)
p='lmtools/WorldKinds.cs';s=open(p).read()
s=s.replace('''						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Apply( f, w ) );''','''						if( bDirect ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Direct( f, w ) );
						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Apply( f, w ) );''').replace('''			var Want =''','''			bool bDirect = asArgs.Contains( "-direct" );
			asArgs = asArgs.Where( x => x != "-direct" ).ToArray();
			var Want =''',1)
open(p,'w').write(s)
