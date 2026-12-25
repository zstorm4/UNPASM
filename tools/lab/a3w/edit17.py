p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
def r(a,b):
	global s
	assert s.count(a)==1,(s.count(a),a[:70]);s=s.replace(a,b)
r("		public static string Direct( ApeFile f, XbWorld w ) {","""		// The cut where pieces are in the way: pasm makes the backs before it cuts at the vis cells, and cuts a back on its own, so the pieces
		// of a triangle's back come out from other first corners and in another order than its front's.  The cut then holds by which faces
		// lie on either side of it, whatever their first corners; the fronts are in retail's order, the backs pasm will make of them
		// differ from retail's in the pieces (only the uncut triangles would give those)...
		static _Cut _CutPieces( string[][] Wound, string[][] Back, int nFronts, Func<int, int, bool> IsFront, Func<int, int, int> Aligned ) {
			_Cut Best = null; long nBest = -1;
			for( int nA = 0; nA < Wound.Length; nA++ ) {
				string[] A = Wound[nA], B = Wound.Length > 1 ? Wound[1 - nA] : new string[0], At = Back[nA], Bt = Wound.Length > 1 ? Back[1 - nA] : new string[0];
				for( int s = Math.Max( 0, nFronts - B.Length ); s <= Math.Min( nFronts, A.Length ); s++ ) {
					int t = nFronts - s;
					// (every face past the cut is the back of one before it, each used once)
					var Left = new Dictionary<string, int>(); int n; bool bOk = true;
					for( int k = 0; k < s; k++ ) { Left.TryGetValue( At[k], out n ); Left[At[k]] = n + 1; }
					for( int k = 0; k < t; k++ ) { Left.TryGetValue( Bt[k], out n ); Left[Bt[k]] = n + 1; }
					for( int k = s; k < A.Length && bOk; k++ ) if( Left.TryGetValue( A[k], out n ) && n > 0 ) Left[A[k]] = n - 1; else bOk = false;
					for( int k = t; k < B.Length && bOk; k++ ) if( Left.TryGetValue( B[k], out n ) && n > 0 ) Left[B[k]] = n - 1; else bOk = false;
					if( !bOk ) continue;
					// (of several: backs in their fronts' order first, then the source's own fronts)
					long nNow = 1000000L * Aligned( nA, s ) + Enumerable.Range( 0, s ).Count( k => IsFront( nA, k ) ) + Enumerable.Range( 0, t ).Count( k => IsFront( 1 - nA, k ) );
					if( nNow <= nBest ) continue;
					nBest = nNow; Best = new _Cut();
					for( int k = 0; k < s; k++ ) Best.Fronts.Add( new[] { nA, k } );
					for( int k = 0; k < t; k++ ) Best.Rest.Add( new[] { 1 - nA, k } );
				}
			}
			return Best;
		}

		public static string Direct( ApeFile f, XbWorld w ) {""")
a=s.index("					Cut = _CutLists( Face, Turn, bTwo");b=s.index("\n",a)
s=s[:a]+"""					Func<int, int, bool> IsFront = ( j, k ) => { int[] t = L[j].Want[k]; return Now.Contains( _Wound( L[j].Mesh.GetVertex( L[j].C.VB, t[0] ).Pos, L[j].Mesh.GetVertex( L[j].C.VB, t[1] ).Pos, L[j].Mesh.GetVertex( L[j].C.VB, t[2] ).Pos ) ); };
					int nF = bTwo ? nTris : nTris / 2;
					Cut = _CutLists( Face, Turn, nF, IsFront );
					if( Cut == null ) {
						Func<ListIn, int[], bool, string> Wnd = ( l, t, bBack ) => { Vec3[] p = t.Select( v => l.Mesh.GetVertex( l.C.VB, v ).Pos ).ToArray(); return bBack ? _Wound( p[1], p[0], p[2] ) : _Wound( p[0], p[1], p[2] ); };
						string[][] W = L.Select( l => l.Want.Select( t => Wnd( l, t, false ) ).ToArray() ).ToArray(), WB = L.Select( l => l.Want.Select( t => Wnd( l, t, true ) ).ToArray() ).ToArray();
						Cut = _CutPieces( W, WB, nF, IsFront, ( nA, c ) => {
							int nB = L.Length > 1 ? 1 - nA : nA, nHit = 0, nT = nF - c;
							for( int k = c; k < W[nA].Length; k++ ) if( k - c < W[nB].Length && W[nA][k] == WB[nB][k - c] ) nHit++;
							if( L.Length > 1 ) for( int k = nT; k < W[nB].Length; k++ ) if( k - nT < W[nA].Length && W[nB][k] == WB[nA][k - nT] ) nHit++;
							return nHit;
						} );
						if( Cut != null ) nPieces++;
					}"""+s[b:]
r("nLeft = 0, nFolded = 0;","nLeft = 0, nFolded = 0, nPieces = 0;")
r("{4} materials two-sided again), {5} left\", nLists, nRight, nPut, nTurned, nFolded, nLeft );","{4} materials two-sided again; {6} materials' backs are cut otherwise than their fronts), {5} left\", nLists, nRight, nPut, nTurned, nFolded, nLeft, nPieces );")
open(p,'w',newline='\n').write(s)
