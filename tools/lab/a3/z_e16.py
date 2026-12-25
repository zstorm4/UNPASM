p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("""				NewNet();
				for( int nTry = 0, nMade = 1""","""				if( K.Ref != null ) {
					// (towards a known order of the same faces that is not legal here, another mesh's: legal changes, those that take the faces nearer to their places there.
					// The nets are the nearest orders met, from ChainNets walks)
					int[] anAt = new int[N], anTurn = new int[N];
					for( int i = 0; i < N; i++ ) { anAt[K.Ref[i] / 3] = i; anTurn[K.Ref[i] / 3] = K.Ref[i] % 3; }
					Func<int[], int, int, int> Far = ( o, nLo, nHi ) => { int d = 0; for( int i = nLo; i <= nHi; i++ ) d += Math.Abs( i - anAt[o[i] / 3] ) + (o[i] % 3 == anTurn[o[i] / 3] ? 0 : 2); return d; };
					int[] an0 = (int[])an.Clone();
					for( int nWalk = 0; nWalk < ChainNets; nWalk++ ) {
						Array.Copy( an0, an, N );
						int nNow = Far( an, 0, N - 1 ), nBest = nNow, nStart = nNow;
						int[] anBest = (int[])an.Clone();
						for( int nAsk = 0, nTry = 0; nAsk < ChainWalk && nTry < ChainWalk * 40; nTry++ ) {
							double fT = 6.0 * (1 - (double)nAsk / ChainWalk) + 0.3;
							int a = Rng.Next( N ), nKind = Rng.Next( 5 ), b = nKind == 0 ? a : a + (Rng.Next( 2 ) == 0 ? -1 : 1) * (1 + Rng.Next( nKind == 1 ? 8 : 40 ));
							if( b < 0 || b >= N ) continue;
							_Chg g = nKind == 0 ? new _Chg { Kind = 2, A = a, B = 1 + Rng.Next( 2 ), Lo = a, Hi = a } : new _Chg { Kind = nKind == 1 ? 0 : 1, A = a, B = b, Lo = Math.Min( a, b ), Hi = Math.Max( a, b ) };
							Array.Copy( an, a2, N );
							_Apply( a2, g );
							int nD = Far( a2, g.Lo, g.Hi ) - Far( an, g.Lo, g.Hi );
							if( nD > 0 && Rng.NextDouble() >= Math.Exp( -nD / fT ) ) continue;
							if( !L.Twice && !_CodedCollOk( L, a2, g.Lo, g.Hi ) ) continue;
							nAsk++;
							if( L.Twice ? !_ComboLegal( Mesh, L, a2 ) : !_QuickLegal( L, a2 ) ) continue;
							int[] z = an; an = a2; a2 = z;
							nNow += nD;
							if( nNow < nBest ) { nBest = nNow; Array.Copy( an, anBest, N ); }
						}
						Array.Copy( anBest, an, N );
						_ComboNote( "  chain: list at {0}: {1} places from the known order, {2} after legal changes towards it", L.C.ListStart, nStart, nBest );
						if( _ComboLegal( Mesh, L, an ) ) NewNet();
					}
					if( K.Nets.Count > 0 ) return;
					Array.Copy( an0, an, N );
				}
				NewNet();
				for( int nTry = 0, nMade = 1""")
r("			public _CList L; public float[] Fix;\n","			public _CList L; public float[] Fix;\n			public int[] Ref;							// (the list's faces in a known order of another mesh, legal here or not)\n")
r("					foreach( _Link K in Chain ) if( K.L != null ) sVars +=".replace("					","				",1),"""#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_CHAINREF" ) != null ) foreach( _Link K in Chain ) if( K.L != null ) K.Ref = _RefOf( Mesh, K.L );
#endif
				foreach( _Link K in Chain ) if( K.L != null ) sVars +=""") if False else None
import re
m=re.search(r"\n(\t+)foreach\( _Link K in Chain \) if\( K\.L != null \) sVars",s); t=m.group(1)
s=s[:m.start()+1]+"#if LMTOOLS\n"+t+'if( Environment.GetEnvironmentVariable( "UNPASM_CHAINREF" ) != null ) foreach( _Link K in Chain ) if( K.L != null ) K.Ref = _RefOf( Mesh, K.L );\n#endif\n'+s[m.start()+1:]
r("""		const int _ChainPar = 3;""","""#if LMTOOLS
		// (UNPASM_CHAINREF=<folder>: the list's order in that folder's file of the mesh)
		static int[] _RefOf( XbMesh Mesh, _CList L ) {
			ApeFile Was = _ResumeApe;
			_ResumeApe = ApeFile.Read( System.IO.File.ReadAllBytes( System.IO.Path.Combine( Environment.GetEnvironmentVariable( "UNPASM_CHAINREF" ), Mesh.Name + ".ape" ) ) );
			List<int[]> Ref = _ResumeOrder( Mesh, L.C, L.R.Orig, Mesh.Triangles( L.C ) );
			_ResumeApe = Was;
			if( Ref == null ) return null;
			int[] an = new int[L.N];
			bool[] abUsed = new bool[L.N];
			for( int t = 0; t < L.N; t++ ) {
				int k = Enumerable.Range( 0, L.N ).First( q => !abUsed[q] && L.O0[q].Contains( Ref[t][0] ) && L.O0[q].Contains( Ref[t][1] ) && L.O0[q].Contains( Ref[t][2] ) );
				abUsed[k] = true;
				an[t] = k * 3 + Array.IndexOf( L.O0[k], Ref[t][0] );
			}
			return an;
		}
#endif
		const int _ChainPar = 3;""")
open(p,'w',encoding='utf-8',newline='').write(s)
