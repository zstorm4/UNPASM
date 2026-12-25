import re
p='core/Decompile.cs';b=open(p,'rb').read()
for n in (b'_CollByFace(',b'_RotKey(',b'_NumberedBelow(',b'_VPos('):
	b=re.sub(rb'(\n\t\t)(static [^\n(]*'+re.escape(n)+rb')',rb'\1internal \2',b,count=1)
open(p,'wb').write(b)
p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
i=s.rindex("	}\n}")
s=s[:i]+'''
		// The stripped lists the source's order does not give: an order that gives the compiled strips' indices, the vertices' numbers and
		// the collision data's order, by the object meshes' search (StripOrder / StripInvert), put in the places the list's triangles have
		// now.  nMax: no list over so many triangles...
		public static string Search( ApeFile f, XbWorld w, int nMax, HashSet<int> OnlyVols ) {
			int nWrong = 0, nPut = 0, nFull = 0, nBig = 0, nLeft = 0;
			foreach( var g in Lists( f, w ).GroupBy( l => l.M ) ) {
				ApeMaterial m = g.Key.M; ApeSegment sg = g.Key.Sg;
				if( m.Layers[0].TwoSided != 0 || (OnlyVols != null && !OnlyVols.Contains( g.Key.Vol )) ) continue;
				uint[] Old = sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ).ToArray();
				foreach( ListIn L in g ) {
					if( L.Want.Count < 12 || L.In.Count != L.Want.Count || L.From.Count != L.Want.Count ) continue;
					XbMesh Mesh = L.Mesh; XbCluster C = L.C;
					List<int[]> ListFaces = L.Want.Take( C.ListTriCount ).ToList(), StripFaces = L.Want.Skip( C.ListTriCount ).ToList();
					if( StripOrder.DrawsAs( L.In, ListFaces, StripFaces ) ) continue;
					nWrong++;
					if( L.Want.Count > nMax ) { nBig++; continue; }
					ushort[] anIB = Mesh.IBs[C.IB];
					StripOrder.TargetStrips = C.Strips.Select( st => Enumerable.Range( st.Start, st.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList();
					int nTop = L.Want.Max( t => t.Max() ), nLo = -1;
					foreach( XbMaterial m2 in Mesh.Materials ) foreach( XbCluster c2 in m2.Clusters ) {
						if( c2 == C || c2.VB != C.VB ) continue;
						int nTop2 = Mesh.Triangles( c2 ).Max( t => t.Max() );
						if( nTop2 < nTop && nTop2 + 1 > nLo && (!Decompile.InvertLoCover || Decompile._NumberedBelow( Mesh, C, nTop2 )) ) nLo = nTop2 + 1;
					}
					StripOrder.LoOverride = Decompile.InvertLo ? nLo : -1;
					StripOrder.UseInvert = Decompile.Invert;
					StripOrder.FirstUseWanted = true;
					StripInvert.QuickSum = null; StripInvert.QuickExtraAt = -1; StripInvert.Specs = null;
					StripInvert.PosOf = v => v >= 0 && v < Mesh.VBs[C.VB].VtxCount ? (Vec3?)Decompile._VPos( Mesh, C.VB, v ) : null;
					Func<Func<int[], int[]>> MakeChain = () => {
						Dictionary<string, List<XbCollTri>> ByFace = Decompile._CollByFace( Mesh, C.VB ); var Next = new Dictionary<string, int>();
						return t => {
							string k = Decompile._RotKey( t[0], t[1], t[2] ); List<XbCollTri> h; int n;
							if( !ByFace.TryGetValue( k, out h ) ) return null;
							Next.TryGetValue( k, out n );
							if( n >= h.Count ) return null;
							Next[k] = n + 1;
							return new[] { (h[n].Tree << 24) | (h[n].Node << 8) | h[n].Packet, h[n].Order, h[n].Idx[0] };
						};
					};
					List<int[]> P = StripOrder.Solve( ListFaces, StripFaces, Math.Max( 100, Math.Min( 1500, 40000 / L.Want.Count ) ), L.Want.Count * 7919 + C.ListStart, null, Mesh.CollTris.Count > 0 ? MakeChain : null, null );
					bool bFull = P != null && StripOrder.Perfect( P ) && StripOrder.IndicesRight( P );
					StripOrder.TargetStrips = null; StripOrder.LoOverride = -1;
					if( s_bSay ) Console.WriteLine( "  {0}.{1} {2}: {3} triangles: {4}", g.Key.Vol, g.Key.Compiled, g.Key.Tex, L.Want.Count, P == null ? "left" : bFull ? "found" : "found, vertices in another order" );
					if( P == null ) { nLeft++; continue; }
					// (each face back to the source triangle on its corners; the list's places in the source, filled in P's order)
					var By = new Dictionary<string, Queue<int>>();
					for( int k = 0; k < L.In.Count; k++ ) { string q = Decompile._RotKey( L.In[k][0], L.In[k][1], L.In[k][2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
					int[] Slots = L.From.OrderBy( x => x ).ToArray(); var Put = new List<Tuple<int, uint[]>>(); bool bOk = true;
					for( int k = 0; k < P.Count && bOk; k++ ) {
						Queue<int> h;
						if( !By.TryGetValue( Decompile._RotKey( P[k][0], P[k][1], P[k][2] ), out h ) || h.Count == 0 ) { bOk = false; break; }
						int nIn = h.Dequeue(), nSrc = L.From[nIn]; uint[] i = new uint[3];
						for( int c = 0; c < 3; c++ ) i[c] = Old[nSrc * 3 + Array.IndexOf( L.In[nIn], P[k][c] )];
						Put.Add( Tuple.Create( Slots[k], i ) );
					}
					if( !bOk ) { nLeft++; continue; }
					foreach( var x in Put ) for( int c = 0; c < 3; c++ ) sg.Indices[(int)m.FirstIndex + x.Item1 * 3 + c] = x.Item2[c];
					nPut++; if( bFull ) nFull++;
				}
			}
			return string.Format( "stripped lists: {0} not as retail's; {1} solved ({2} with the vertices in retail's order), {3} left, {4} too big", nWrong, nPut, nFull, nLeft, nBig );
		}
'''+s[i:]
open(p,'w',encoding='utf-8').write(s)
p='lmtools/WorldKinds.cs';s=open(p).read()
s=s.replace('''						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Apply( f, w ) );''','''						if( nMax > 0 ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Search( f, w, nMax, null ) );
						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Apply( f, w ) );''').replace('''			var Want =''','''			int nSearch = Array.IndexOf( asArgs, "-search" ), nMax = nSearch > 0 ? int.Parse( asArgs[nSearch + 1] ) : 0;
			if( nSearch > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nSearch && i != nSearch + 1 ).ToArray();
			var Want =''',1)
open(p,'w').write(s)
