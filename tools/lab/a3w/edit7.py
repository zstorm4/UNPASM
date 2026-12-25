p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
i=s.rindex("	}\n}")
s=s[:i]+'''
		// A compiled list and what the source gives pasm for it: the source's triangles in their order and corners, as the list's
		// own vertices (a two-sided material's backs after its fronts, corners v1, v0, v2)...
		public class ListIn { public Mat M; public XbMesh Mesh; public XbCluster C; public List<int[]> Want, In = new List<int[]>(); public List<int> From = new List<int>(); }

		public static List<ListIn> Lists( ApeFile f, XbWorld w ) {
			var Out = new List<ListIn>();
			foreach( var g in Materials( f, w ).Where( a => a.Compiled >= 0 ).GroupBy( a => Tuple.Create( a.Vol, a.Compiled ) ) ) {
				XbMesh Mesh = w.Meshes[g.Key.Item1];
				var Of = new Dictionary<string, List<Tuple<ListIn, int[]>>>();
				foreach( XbCluster c in Mesh.Materials[g.Key.Item2].Clusters ) {
					var L = new ListIn { M = g.First(), Mesh = Mesh, C = c, Want = Mesh.Triangles( c ) };
					Out.Add( L );
					foreach( int[] t in L.Want ) {
						string k = _Wound( Mesh.GetVertex( c.VB, t[0] ).Pos, Mesh.GetVertex( c.VB, t[1] ).Pos, Mesh.GetVertex( c.VB, t[2] ).Pos );
						List<Tuple<ListIn, int[]>> h; if( !Of.TryGetValue( k, out h ) ) Of[k] = h = new List<Tuple<ListIn, int[]>>();
						h.Add( Tuple.Create( L, t ) );
					}
				}
				foreach( Mat a in g ) for( int nPass = 0; nPass < (a.M.Layers[0].TwoSided != 0 ? 2 : 1); nPass++ ) {
					for( uint n = 0; n + 2 < a.M.NumIndices; n += 3 ) {
						ApeVert[] v = Enumerable.Range( 0, 3 ).Select( k => a.Sg.Verts[(int)a.Sg.Indices[(int)(a.M.FirstIndex + n) + k]] ).ToArray();
						if( nPass == 1 ) v = new[] { v[1], v[0], v[2] };
						List<Tuple<ListIn, int[]>> h;
						if( !Of.TryGetValue( _Wound( v[0].Pos, v[1].Pos, v[2].Pos ), out h ) || h.Count == 0 ) continue;
						// (of several on these corners the one with the source's texture coordinates)
						int nAt = 0;
						if( h.Count > 1 ) nAt = Enumerable.Range( 0, h.Count ).OrderBy( j => { var q = _Turned( h[j], v ); return Enumerable.Range( 0, 3 ).Sum( k => { var x = Mesh.GetVertex( h[j].Item1.C.VB, q[k] ); return (double)Math.Abs( x.U[0] - v[k].U[0] ) + Math.Abs( x.V[0] - v[k].V[0] ); } ); } ).First();
						h[nAt].Item1.In.Add( _Turned( h[nAt], v ) );
						h[nAt].Item1.From.Add( (int)(n / 3) );
						h.RemoveAt( nAt );
					}
				}
			}
			return Out;
		}
		static string _P( Vec3 p ) { return Math.Round( p.X * 1000.0 ) + "," + Math.Round( p.Y * 1000.0 ) + "," + Math.Round( p.Z * 1000.0 ); }
		static string _Wound( Vec3 a, Vec3 b, Vec3 c ) {
			string[] s = { _P( a ), _P( b ), _P( c ) }; int k = 0;
			for( int i = 1; i < 3; i++ ) if( string.CompareOrdinal( s[i], s[k] ) < 0 ) k = i;
			return s[k] + "|" + s[(k + 1) % 3] + "|" + s[(k + 2) % 3];
		}
		static int[] _Turned( Tuple<ListIn, int[]> h, ApeVert[] v ) {
			int[] t = h.Item2; string s = _P( v[0].Pos );
			for( int k = 0; k < 3; k++ ) if( _P( h.Item1.Mesh.GetVertex( h.Item1.C.VB, t[k] ).Pos ) == s ) return new[] { t[k], t[(k + 1) % 3], t[(k + 2) % 3] };
			return t;
		}

		// Whether the stripper gives the compiled list for the source's order, and whether the list's new vertices are numbered as the
		// source first uses them (one count of vertices a buffer, list after list): every volume, by list...
		public static string Strips( ApeFile f, XbWorld w, System.IO.TextWriter Tsv, string sWorld ) {
			int nAll = 0, nDraw = 0, nBoth = 0, nShort = 0;
			foreach( ListIn L in Lists( f, w ) ) {
				nAll++;
				bool bWhole = L.In.Count == L.Want.Count;
				bool bDraw = bWhole && StripOrder.DrawsAs( L.In, L.Want.Take( L.C.ListTriCount ).ToList(), L.Want.Skip( L.C.ListTriCount ).ToList() );
				int nLo = 0;
				foreach( XbMaterial m in L.Mesh.Materials ) foreach( XbCluster c in m.Clusters ) {
					if( c == L.C || c.VB != L.C.VB ) continue;
					int nTop = L.Mesh.Triangles( c ).Max( t => t.Max() ), nOwn = L.Want.Max( t => t.Max() );
					if( nTop < nOwn && nTop + 1 > nLo ) nLo = nTop + 1;
				}
				int nLast = -1; bool bFirst = bWhole; var Seen = new HashSet<int>();
				foreach( int[] t in L.In ) foreach( int i in t ) if( i >= nLo && Seen.Add( i ) ) { if( i < nLast ) bFirst = false; nLast = i; }
				if( !bWhole ) nShort++;
				if( bDraw ) nDraw++;
				if( bDraw && bFirst ) nBoth++;
				if( Tsv != null ) Tsv.WriteLine( "{0}\\t{1}\\t{2}.{3}\\t{4}\\t{5}\\t{6}\\t{7}\\t{8}", sWorld, L.M.Vol, L.M.Compiled, L.Mesh.Materials[L.M.Compiled].Clusters.IndexOf( L.C ), L.M.Tex, L.Want.Count, L.In.Count, bDraw ? 1 : 0, bFirst ? 1 : 0 );
			}
			return string.Format( "{0} lists: {1} drawn as retail's, {2} of them with the vertices in retail's order; {3} with other triangles", nAll, nDraw, nBoth, nShort );
		}
'''+s[i:]
open(p,'w',encoding='utf-8').write(s)
p='lmtools/WorldKinds.cs';s=open(p).read()
s=s.replace('''					if( bCast )''','''					if( Tsv != null ) { Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Strips( f, w, Tsv, e.Base ) ); Tsv.Flush(); continue; }
					if( bCast )''').replace('''			var Want =''','''			int nStrips = Array.IndexOf( asArgs, "-strips" );
			StreamWriter Tsv = nStrips > 0 ? new StreamWriter( asArgs[nStrips + 1] ) : null;
			if( nStrips > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nStrips && i != nStrips + 1 ).ToArray();
			var Want =''',1)
open(p,'w').write(s)
