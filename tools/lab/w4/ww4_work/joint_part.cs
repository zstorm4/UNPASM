		// A compiled list under work: its triangles in the source's order as the list's own vertices, each with its place in the source...
		class LJ {
			public KindOrder.ListIn L; public string Key; public int Vol; public bool Strip, Right, Solved; public List<int[]> P; public List<int> K, T;
			public List<int[]> ListFaces { get { return L.Want.Take( L.C.ListTriCount ).ToList(); } }
			public List<int[]> StripFaces { get { return L.Want.Skip( L.C.ListTriCount ).ToList(); } }
		}
		static LJ s_Open; static Dictionary<string, int[]> s_Info;

		static Func<Func<int[], int[]>> _Chain( XbMesh Mesh, XbCluster C ) {
			return () => {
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
		}
		static void _Setup( LJ a ) {
			XbMesh Mesh = a.L.Mesh; XbCluster C = a.L.C; ushort[] anIB = Mesh.IBs[C.IB];
			StripOrder.TargetStrips = C.Strips.Select( st => Enumerable.Range( st.Start, st.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList();
			int nTop = a.L.Want.Max( t => t.Max() ), nLo = -1;
			foreach( XbMaterial m2 in Mesh.Materials ) foreach( XbCluster c2 in m2.Clusters ) {
				if( c2 == C || c2.VB != C.VB ) continue;
				int nTop2 = Mesh.Triangles( c2 ).Max( t => t.Max() );
				if( nTop2 < nTop && nTop2 + 1 > nLo && !Decompile._ComesAfter( Mesh, C, c2, nTop2 ) && (!Decompile.InvertLoCover || Decompile._NumberedBelow( Mesh, C, nTop2 )) ) nLo = nTop2 + 1;
			}
			StripOrder.LoOverride = Decompile.InvertLo ? nLo : -1;
			StripOrder.UseInvert = Decompile.Invert; StripOrder.FirstUseWanted = true;
			StripInvert.QuickSum = null; StripInvert.QuickExtraAt = -1; StripInvert.Specs = null;
			StripInvert.PosOf = v => v >= 0 && v < Mesh.VBs[C.VB].VtxCount ? (Vec3?)Decompile._VPos( Mesh, C.VB, v ) : null;
			StripInvert.FirstUseStart = () => Decompile._FirstUseBest( Mesh, C );
		}
		// (the measures of a list made ready: its strips, first uses and collision packets)
		static void _OpenList( LJ a ) {
			if( s_Open == a ) return;
			_Setup( a );
			StripOrder.OpenOnly = true;
			StripOrder.Solve( a.ListFaces, a.StripFaces, 100, 1, a.P, a.L.Mesh.CollTris.Count > 0 ? _Chain( a.L.Mesh, a.L.C ) : null, null );
			StripOrder.OpenOnly = false;
			s_Info = new Dictionary<string, int[]>(); var Twice = new HashSet<string>();
			if( a.L.Mesh.CollTris.Count > 0 ) { var Ch = _Chain( a.L.Mesh, a.L.C )(); foreach( int[] t in a.L.Want ) { string k = Decompile._RotKey( t[0], t[1], t[2] ); if( s_Info.ContainsKey( k ) ) Twice.Add( k ); else s_Info[k] = Ch( t ); } }
			foreach( string k in Twice ) s_Info[k] = null;
			s_Open = a;
		}
		// Does this order give retail's strips, indices, vertex numbers and collision data (bit by bit: 1 strips, 2 indices, 4 first uses, 8 collision)...
		static int _Wrong( LJ a, List<int[]> P, bool bQuick ) {
			_OpenList( a );
			int n = 0;
			if( !StripOrder.FirstUseOk( P ) ) { n |= 4; if( bQuick ) return n; }
			var Last = new Dictionary<int, int>();
			foreach( int[] t in P ) {
				int[] h; if( !s_Info.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h ) || h == null ) continue;
				int nLast; if( t[0] != h[2] || (Last.TryGetValue( h[0], out nLast ) && h[1] < nLast) ) { n |= 8; if( bQuick ) return n; break; }
				Last[h[0]] = h[1];
			}
			if( !StripOrder.Whole( P ) ) { n |= 1; if( bQuick ) return n; }
			if( !StripOrder.IndicesRight( P ) ) n |= 2;
			return n;
		}
		static bool _Take( LJ a, List<int[]> P ) {
			var By = new Dictionary<string, Queue<int>>();
			for( int k = 0; k < a.L.In.Count; k++ ) { string q = Decompile._RotKey( a.L.In[k][0], a.L.In[k][1], a.L.In[k][2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
			var K = new List<int>();
			foreach( int[] t in P ) { Queue<int> h; if( !By.TryGetValue( Decompile._RotKey( t[0], t[1], t[2] ), out h ) || h.Count == 0 ) return false; K.Add( h.Dequeue() ); }
			a.P = P.Select( t => (int[])t.Clone() ).ToList(); a.K = K;
			return true;
		}
		static List<LJ> _Work( World x ) {
			var Out = new List<LJ>();
			var At = new Dictionary<Tuple<KindOrder.ListIn, int>, int>();
			for( int i = 0; i < x.T.Count; i++ ) { Tuple<KindOrder.ListIn, int> h; LightPack.Tri t = x.T[i]; if( x.Of.TryGetValue( Tuple.Create( t.Seg, t.Mtl, t.Index, t.Back ), out h ) ) At[h] = i; }
			foreach( var L in x.Lists ) {
				int nVol; string sSeg = L.M.Sg.Name;
				if( !sSeg.StartsWith( "vol" ) || !int.TryParse( sSeg.Substring( 3 ).Split( '_' )[0], out nVol ) ) continue;
				if( L.In.Count != L.Want.Count ) { Console.WriteLine( "  list {0}.{1}: {2} of {3} triangles in the source: left out", nVol, L.M.Compiled, L.In.Count, L.Want.Count ); continue; }
				LJ a = new LJ { L = L, Vol = nVol, Key = nVol + "." + L.M.Compiled + "." + L.Mesh.Materials[L.M.Compiled].Clusters.IndexOf( L.C ), Strip = L.C.Strips.Count > 0 };
				a.P = L.In.Select( t => (int[])t.Clone() ).ToList(); a.K = Enumerable.Range( 0, L.In.Count ).ToList();
				a.T = Enumerable.Range( 0, L.In.Count ).Select( k => { int i; return At.TryGetValue( Tuple.Create( L, k ), out i ) ? i : -1; } ).ToList();
				Out.Add( a );
			}
			return Out;
		}

		// "#! listorder" lines (KindOrder.cs has them too): the compiled list's triangles in the source's order, "n", "n-m", ".c" from corner c...
		static string _Line( LJ a ) {
			var By = new Dictionary<string, Queue<int>>();
			for( int k = 0; k < a.L.Want.Count; k++ ) { int[] t = a.L.Want[k]; string q = Decompile._RotKey( t[0], t[1], t[2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
			var Refs = a.P.Select( t => { int n = By[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue(); return Tuple.Create( n, Array.IndexOf( a.L.Want[n], t[0] ) ); } ).ToList();
			var Out = new List<string>();
			for( int i = 0; i < Refs.Count; ) {
				int j = i + 1;
				if( Refs[i].Item2 == 0 && j < Refs.Count && Refs[j].Item2 == 0 && Math.Abs( Refs[j].Item1 - Refs[i].Item1 ) == 1 ) {
					int d = Refs[j].Item1 - Refs[i].Item1;
					while( j < Refs.Count && Refs[j].Item2 == 0 && Refs[j].Item1 - Refs[j - 1].Item1 == d ) j++;
					Out.Add( Refs[i].Item1 + "-" + Refs[j - 1].Item1 );
				} else Out.Add( Refs[i].Item1 + (Refs[i].Item2 != 0 ? "." + Refs[i].Item2 : "") );
				i = j;
			}
			return "#! listorder " + a.Key + " " + string.Join( " ", Out );
		}
		static List<int[]> _FromLine( LJ a, string sRefs ) {
			var Out = new List<int[]>();
			foreach( string s in sRefs.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) {
				int nDash = s.IndexOf( '-' );
				if( nDash > 0 ) { int p = int.Parse( s.Substring( 0, nDash ) ), q = int.Parse( s.Substring( nDash + 1 ) ); for( int n = p; ; n += q > p ? 1 : -1 ) { Out.Add( (int[])a.L.Want[n].Clone() ); if( n == q ) break; } continue; }
				string[] as2 = s.Split( '.' ); int[] t = a.L.Want[int.Parse( as2[0] )]; int c = as2.Length > 1 ? int.Parse( as2[1] ) : 0;
				Out.Add( new[] { t[c], t[(c + 1) % 3], t[(c + 2) % 3] } );
			}
			return Out;
		}
		static Dictionary<string, string> _ReadStore( string sFile ) {
			var Out = new Dictionary<string, string>();
			if( File.Exists( sFile ) ) foreach( string l in File.ReadAllLines( sFile ) ) { if( !l.StartsWith( "#! listorder " ) ) continue; string[] a = l.Split( new[] { ' ' }, 4 ); string s; Out.TryGetValue( a[2], out s ); Out[a[2]] = s == null ? a[3] : s + " " + a[3]; }
			return Out;
		}

		// The stripped lists the source does not give, solved for the strips, the first uses and the collision data alone; each answer to the store as it is found...
		static void _SolveAll( World x, string sStore, int nMax, int nMin, int nTry, int nOnlyVol, string sWorld ) {
			var Have = _ReadStore( sStore ); int nWrong = 0, nGot = 0, nBig = 0, nPart = 0;
			var Tried = new HashSet<string>( File.Exists( sStore + ".left" ) ? File.ReadAllLines( sStore + ".left" ).Select( l => l.Split( ' ' )[0] ) : new string[0] );
			foreach( LJ a in _Work( x ).Where( a => a.Strip && (nOnlyVol < 0 || a.Vol == nOnlyVol) ).OrderBy( a => a.L.Want.Count ) ) {
				s_Open = null;
				int nBad = _Wrong( a, a.P, false );
				if( nBad == 0 ) continue;
				nWrong++;
				if( Have.ContainsKey( a.Key ) ) { nGot++; continue; }
				if( a.L.Want.Count > nMax || a.L.Want.Count < nMin ) { nBig++; continue; }
				if( Tried.Contains( a.Key ) ) continue;
				s_Open = null; _Setup( a );
				var W = System.Diagnostics.Stopwatch.StartNew();
				List<int[]> P = null;
				try { P = StripOrder.Solve( a.ListFaces, a.StripFaces, Math.Max( 100, Math.Min( 1500, 40000 / a.L.Want.Count ) ), a.L.Want.Count * 7919 + a.L.C.ListStart + nTry * 104729, null, a.L.Mesh.CollTris.Count > 0 ? _Chain( a.L.Mesh, a.L.C ) : null, null ); } catch( Exception e ) { Console.WriteLine( "  {0}: {1}", a.Key, e.Message ); }
				int nNow = P == null ? 15 : _Wrong( a, P, false );
				Console.WriteLine( "  {0} {1} {2}: {3} triangles, wrong {4} -> {5}, {6:0.0} s", sWorld, a.Key, a.L.M.Tex, a.L.Want.Count, nBad, P == null ? "left" : nNow.ToString(), W.Elapsed.TotalSeconds );
				if( P != null && nNow == 0 && _Take( a, P ) ) { nGot++; File.AppendAllText( sStore, _Line( a ) + "\n" ); }
				else { if( P != null ) nPart++; File.AppendAllText( sStore + ".left", a.Key + " " + a.L.Want.Count + " " + (P == null ? "left" : nNow.ToString()) + "\n" ); }
			}
			Console.WriteLine( "{0}: {1} stripped lists wrong, {2} solved, {3} outside the size, {4} in part", sWorld, nWrong, nGot, nBig, nPart );
		}
