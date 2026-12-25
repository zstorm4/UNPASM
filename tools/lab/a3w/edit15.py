p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
a=s.index("		// The orders the compiled lists show by themselves.");b=s.index("		// The stripped lists the source's order does not give")
new='''		// The orders the compiled lists show by themselves.  A list of fewer than 12 triangles, and any list of a two-sided material,
		// is not stripped: it is the source's order and corners as they are.  A two-sided one holds the fronts and then the backs that
		// pasm made of them (corners v1, v0, v2), and pasm parts a volume's list in two by which way a face lies to the sun, so each
		// list is its own fronts and then the backs of the other's (and, in the away list, of its own fronts edge-on to the sun, whose
		// backs are away too): the one place to cut them where both agree tells the fronts.  A material the source writes one-sided
		// ("#! nofold") whose lists have no strips and part so was two-sided: it is folded again, or pasm strips it.  Where the two
		// lists' fronts lay among each other shows only by the edge-on ones; the others keep the places they have here...
		class _Cut { public List<int[]> Fronts = new List<int[]>(), Rest = new List<int[]>(); }		// (items: list, index; Fronts in the order of the backs that show it, Rest the away list's fronts in order; an edge-on one is in both)
		static _Cut _CutLists( string[][] Face, string[][] Turn, int nFronts ) {
			var C = new _Cut();
			if( Face.Length == 1 ) {
				for( int k = 0; k < nFronts; k++ ) { if( Face[0][nFronts + k] != Turn[0][k] ) return null; C.Fronts.Add( new[] { 0, k } ); }
				return C;
			}
			for( int nA = 0; nA < 2; nA++ ) {
				string[] A = Face[nA], At = Turn[nA], B = Face[1 - nA], Bt = Turn[1 - nA];
				for( int s = Math.Max( 0, nFronts - B.Length ); s <= Math.Min( nFronts, A.Length ); s++ ) {
					int t = nFronts - s;
					C = new _Cut();
					var Edge = new List<int>();
					int i = s;
					for( int k = 0; k < t; k++ ) { C.Rest.Add( new[] { 1 - nA, k } ); if( i < A.Length && A[i] == Bt[k] ) i++; else Edge.Add( k ); }
					if( i != A.Length || B.Length - t != s + Edge.Count ) continue;
					int a = 0, e = 0; bool bOk = true;
					for( int k = t; k < B.Length && bOk; k++ ) {
						if( a < s && B[k] == At[a] ) C.Fronts.Add( new[] { nA, a++ } );
						else if( e < Edge.Count && B[k] == Bt[Edge[e]] ) C.Fronts.Add( new[] { 1 - nA, Edge[e++] } );
						else bOk = false;
					}
					if( bOk ) return C;
				}
			}
			return null;
		}

		public static string Direct( ApeFile f, XbWorld w ) {
			int nLists = 0, nRight = 0, nPut = 0, nTurned = 0, nLeft = 0, nFolded = 0;
			var Touched = new HashSet<ApeSegment>();
			foreach( var g in Lists( f, w ).GroupBy( l => l.M ) ) {
				ListIn[] L = g.ToArray(); ApeMaterial m = g.Key.M; ApeSegment sg = g.Key.Sg;
				int nTris = (int)m.NumIndices / 3;
				bool bTwo = m.Layers[0].TwoSided != 0, bWhole = L.Length <= 2 && L.All( l => l.In.Count == l.Want.Count );
				Func<ListIn, int[], bool, string> At = ( l, t, bBack ) => { string[] q = t.Select( v => _P( l.Mesh.GetVertex( l.C.VB, v ).Pos ) ).ToArray(); return bBack ? q[1] + "|" + q[0] + "|" + q[2] : q[0] + "|" + q[1] + "|" + q[2]; };
				string[][] Face = null, Turn = null; _Cut Cut = null; bool bFold = false;
				if( bWhole && L.All( l => l.C.StripCount == 0 ) && (bTwo || nTris % 2 == 0) && L.Sum( l => l.Want.Count ) == (bTwo ? 2 : 1) * nTris ) {
					Face = L.Select( l => l.Want.Select( t => At( l, t, false ) ).ToArray() ).ToArray(); Turn = L.Select( l => l.Want.Select( t => At( l, t, true ) ).ToArray() ).ToArray();
					Cut = _CutLists( Face, Turn, bTwo ? nTris : nTris / 2 );
					bFold = !bTwo && Cut != null;
				}
				if( !bTwo && !bFold && L.All( l => l.Want.Count >= 12 ) ) continue;
				nLists += L.Length;
				if( !bWhole || (bTwo && Cut == null) || L.Sum( l => l.Want.Count ) != (bTwo ? 2 : 1) * nTris ) { nLeft += L.Length; if( s_bSay ) Console.WriteLine( "  direct: left: {0}.{1} {2}, {3}, lists {4}", g.Key.Vol, g.Key.Compiled, g.Key.Tex, bTwo ? "two-sided" : "one-sided", string.Join( " ", L.Select( l => l.In.Count + "/" + l.Want.Count + (l.C.StripCount > 0 ? " stripped" : "") ) ) ); continue; }
				if( !bFold && L.All( l => l.Want.Count >= 12 && !bTwo || l.In.Zip( l.Want, ( a, b ) => a.SequenceEqual( b ) ).All( x => x ) ) ) { nRight += L.Length; continue; }
				// (the source's triangles by their corners in turn, each with where it lies)
				var Src = new Dictionary<string, List<int>>();
				for( int n = 0; n < nTris; n++ ) {
					string k = _Wound( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 1]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 2]].Pos );
					List<int> h; if( !Src.TryGetValue( k, out h ) ) Src[k] = h = new List<int>(); h.Add( n );
				}
				bool bOk = true;
				Func<int, int, Tuple<int, uint[]>> Take = ( j, k ) => {
					// (a list of 12 or more of a one-sided material stays in the order it has)
					int[] t = Cut == null && L[j].Want.Count >= 12 ? L[j].In[k] : L[j].Want[k];
					Vec3[] p = t.Select( v => L[j].Mesh.GetVertex( L[j].C.VB, v ).Pos ).ToArray();
					List<int> h; bool bTurn = false;
					if( !Src.TryGetValue( _Wound( p[0], p[1], p[2] ), out h ) || h.Count == 0 ) { bTurn = true; if( !bTwo || !Src.TryGetValue( _Wound( p[1], p[0], p[2] ), out h ) || h.Count == 0 ) { bOk = false; return null; } }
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
					return Tuple.Create( n, i );
				};
				// (two sequences to merge: the lists, or the two the cut gives; what is in both holds them together)
				var S = new List<int[]>[2];
				if( Cut != null ) { S[0] = Cut.Fronts; S[1] = Cut.Rest; }
				else { S[0] = Enumerable.Range( 0, L[0].Want.Count ).Select( k => new[] { 0, k } ).ToList(); S[1] = L.Length < 2 ? new List<int[]>() : Enumerable.Range( 0, L[1].Want.Count ).Select( k => new[] { 1, k } ).ToList(); }
				var Item = new Dictionary<long, Tuple<int, uint[]>>();
				Func<int[], long> Id = x => ((long)x[0] << 32) | (uint)x[1];
				foreach( var q in S ) foreach( int[] x in q ) if( bOk && !Item.ContainsKey( Id( x ) ) ) Item[Id( x )] = Take( x[0], x[1] );
				if( !bOk || Item.Count != (bFold ? nTris / 2 : nTris) ) { nLeft += L.Length; continue; }
				var In0 = new HashSet<long>( S[0].Select( Id ) ); var In1 = new HashSet<long>( S[1].Select( Id ) );
				var All = new List<uint>(); int n0 = 0, n1 = 0;
				while( n0 < S[0].Count || n1 < S[1].Count ) {
					bool b0 = n0 < S[0].Count, b1 = n1 < S[1].Count;
					long k0 = b0 ? Id( S[0][n0] ) : -1, k1 = b1 ? Id( S[1][n1] ) : -1;
					if( b0 && b1 && k0 == k1 ) { All.AddRange( Item[k0].Item2 ); n0++; n1++; continue; }
					if( b0 && b1 && In1.Contains( k0 ) ) b0 = false;		// (one of both waits for the other sequence to come to it)
					else if( b0 && b1 && In0.Contains( k1 ) ) b1 = false;
					if( b0 && (!b1 || Item[k0].Item1 < Item[k1].Item1) ) { All.AddRange( Item[k0].Item2 ); n0++; } else { All.AddRange( Item[k1].Item2 ); n1++; }
				}
				for( int k = 0; k < All.Count; k++ ) sg.Indices[(int)m.FirstIndex + k] = All[k];
				if( bFold ) { m.NumIndices = (uint)All.Count; for( int k = 0; k < m.LayersUsed; k++ ) m.Layers[k].TwoSided = 1; Touched.Add( sg ); nFolded++; }
				nPut += L.Length;
			}
			// (the folded materials' second halves out of the index list)
			foreach( ApeSegment sg in Touched ) {
				var Idx = new List<uint>();
				foreach( ApeMaterial m in sg.Materials ) { uint nFirst = (uint)Idx.Count; Idx.AddRange( sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ) ); m.FirstIndex = nFirst; }
				sg.Indices = Idx;
			}
			return string.Format( "lists pasm does not strip: {0}, {1} in retail's order already, {2} put in it ({3} triangles were their backs; {4} materials two-sided again), {5} left", nLists, nRight, nPut, nTurned, nFolded, nLeft );
		}

'''
s=s[:a]+new+s[b:];open(p,'w',newline='\n').write(s)
