p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("""			public List<_Var>[] At;						// (by the place they begin)
			public int[][] From, Var;					// (by place, _ChainPar a state: the state it came from, at Lo of the stretch, and which: 0 the triangle as it stands)
			public int[] EndOf;							// (after the list: each kept sum's state at the last place)
		}
""","""			public List<_Net> Nets = new List<_Net>();
			public int[] EndOf, EndNet;					// (after the list: each kept sum's states at the last place, and in which net)
		}
		// One order of a list with the other orders of its stretches...
		class _Net {
			public int[] Base;
			public List<_Var>[] At;						// (by the place they begin)
			public int[][] From, Var;					// (by place, _ChainPar a state: the state it came from, at Lo of the stretch, and which: 0 the triangle as it stands)
		}
""")
r("""		static string _ChainVars( XbMesh Mesh, _Link K, int nSeed ) {
			_CList L = K.L;
			int N = L.N, nAsked = 0, nLegal = 0, nVars = 0;
			K.At = new List<_Var>[N];
			for( int i = 0; i < N; i++ ) K.At[i] = new List<_Var>();
			HashSet<ulong> Seen = new HashSet<ulong>();
			_WithList( Mesh, L, () => {
				Random Rng = new Random( L.C.ListStart * 7919 + N * 31 + nSeed * 15485863 );
				int[] an = Enumerable.Range( 0, N ).Select( t => t * 3 ).ToArray(), a2 = new int[N];
""","""		// From the list's order as it stands, and from ChainNets - 1 more met on a long walk of legal changes...
		static string _ChainVars( XbMesh Mesh, _Link K, int nSeed ) {
			_CList L = K.L;
			int N = L.N, nAsked = 0, nLegal = 0, nVars = 0;
			_WithList( Mesh, L, () => {
				Random Rng = new Random( L.C.ListStart * 7919 + N * 31 + nSeed * 15485863 );
				int[] an = Enumerable.Range( 0, N ).Select( t => t * 3 ).ToArray(), a2 = new int[N];
				HashSet<ulong> Bases = new HashSet<ulong>();
				Action NewNet = () => {
					ulong h = 14695981039346656037UL;
					foreach( int c in an ) h = (h ^ (ulong)c) * 1099511628211UL;
					if( Bases.Add( h ) ) K.Nets.Add( new _Net { Base = (int[])an.Clone() } );
				};
				NewNet();
				for( int nTry = 0, nTo = 0; nTry < ChainWalk * 20 && nAsked < ChainWalk && K.Nets.Count < ChainNets; nTry++ ) {
					int a = Rng.Next( N ), nKind = Rng.Next( 5 ), b = nKind == 0 ? a : a + (Rng.Next( 2 ) == 0 ? -1 : 1) * (1 + Rng.Next( nKind == 1 ? 8 : 40 ));
					if( b < 0 || b >= N ) continue;
					_Chg g = nKind == 0 ? new _Chg { Kind = 2, A = a, B = 1 + Rng.Next( 2 ), Lo = a, Hi = a } : new _Chg { Kind = nKind == 1 ? 0 : 1, A = a, B = b, Lo = Math.Min( a, b ), Hi = Math.Max( a, b ) };
					Array.Copy( an, a2, N );
					_Apply( a2, g );
					if( !L.Twice && !_CodedCollOk( L, a2, g.Lo, g.Hi ) ) continue;
					nAsked++;
					if( L.Twice ? !_ComboLegal( Mesh, L, a2 ) : !_QuickLegal( L, a2 ) ) continue;
					int[] z = an; an = a2; a2 = z;
					if( ++nTo % (N * 8) == 0 && _ComboLegal( Mesh, L, an ) ) NewNet();
				}
			} );
			nAsked = 0;
			for( int n = 0; n < K.Nets.Count; n++ ) nVars += _NetVars( Mesh, L, K.Nets[n], nSeed * 16 + n, ref nAsked, ref nLegal );
			return string.Format( "{0}/{1}", nVars, K.Nets.Count );
		}
		static int _NetVars( XbMesh Mesh, _CList L, _Net K, int nSeed, ref int nAskedAll, ref int nLegalAll ) {
			int N = L.N, nAsked = 0, nLegal = 0, nVars = 0;
			int[] B = K.Base, anPlace = new int[N];
			for( int i = 0; i < N; i++ ) anPlace[B[i] / 3] = i;
			K.At = new List<_Var>[N];
			for( int i = 0; i < N; i++ ) K.At[i] = new List<_Var>();
			HashSet<ulong> Seen = new HashSet<ulong>();
			_WithList( Mesh, L, () => {
				Random Rng = new Random( L.C.ListStart * 7919 + N * 31 + nSeed * 15485863 );
				int[] an = (int[])B.Clone(), a2 = new int[N];
""")
r("nMax = Math.Max( nMax, an[i] / 3 );","nMax = Math.Max( nMax, anPlace[an[i] / 3] );")
r("bSame = an[j] == j * 3;","bSame = an[j] == B[j];")
r("					for( int i = 0; i < N; i++ ) an[i] = i * 3;\n","					Array.Copy( B, an, N );\n")
r("				for( int i = 0; i < N; i++ ) an[i] = i * 3;\n				int nSince","				Array.Copy( B, an, N );\n				int nSince")
r("if( nSince >= 12 ) { for( int i = 0; i < N; i++ ) an[i] = i * 3; nSince","if( nSince >= 12 ) { Array.Copy( B, an, N ); nSince")
r("""			} );
			return string.Format( "{0} ({1} of {2})", nVars, nLegal, nAsked );
""","""			} );
			nAskedAll += nAsked; nLegalAll += nLegal;
			return nVars;
""")
r("		public static int ChainRounds = 4;","		public static int ChainNets = 4;				// (orders of a list so gone through, its own the first: --chainnets n)\n		public static int ChainRounds = 4;")
# put with net
r("From = new List<int>(), Var = new List<int>(); public Dictionary","From = new List<int>(), Var = new List<int>(); public double[] Max; public Dictionary")
r("Var[i * _ChainPar + j] = nVar; return; }","Var[i * _ChainPar + j] = nVar; return; }")
s=s.replace(" public double[] Max;","")
# base sums
a=s.index("			List<_S6[]> Base = new List<_S6[]>();"); b=s.index("			Func<double, double> Ulp")
s=s[:a]+"""			double[] afMax = new double[3];
			List<_S6> Base = new List<_S6>();		// (each list's start)
			Func<_CList, int[], _S6, _S6[]> Path = ( L, an, s ) => {
				_S6[] a = new _S6[L.N + 1];
				s.A = L.Start[1 - w][0]; s.B = L.Start[1 - w][1]; s.C = L.Start[1 - w][2];
				a[0] = s;
				for( int t = 0; t < L.N; t++ ) { _Add6( ref s, L.Pos[w], L.Pos[1 - w], an[t] ); a[t + 1] = s; }
				return a;
			};
			foreach( _Link K in Chain ) {
				Base.Add( b0 );
				if( K.L == null ) { _S6 t = b0; for( int i = 0; i < K.Fix.Length; i += 3 ) { t.X = (float)(t.X + K.Fix[i]); t.Y = (float)(t.Y + K.Fix[i + 1]); t.Z = (float)(t.Z + K.Fix[i + 2]); } b0 = t; continue; }
				_S6[] a = Path( K.L, K.Nets[0].Base, b0 );
				foreach( _S6 q in a ) { afMax[0] = Math.Max( afMax[0], Math.Abs( q.X ) ); afMax[1] = Math.Max( afMax[1], Math.Abs( q.Y ) ); afMax[2] = Math.Max( afMax[2], Math.Abs( q.Z ) ); }
				b0 = a[K.L.N];
			}
"""+s[b:]
r("double[] afU = { Ulp( afWant[0] / (double)fMul ), Ulp( afWant[1] / (double)fMul ), Ulp( afWant[2] / (double)fMul ) };","double[] afU = { Ulp( afMax[0] ), Ulp( afMax[1] ), Ulp( afMax[2] ) };		// (about zero a step of the sum's own means nothing: the steps it was summed in)")
a=s.index("				float[] m = L.Pos[w], l = L.Pos[1 - w];"); b=s.index("				_ComboNote( \"  chain: list at {0}: {1} sums at its end")
s=s[:a]+"""				float[] m = L.Pos[w], l = L.Pos[1 - w];
				float[] afT = new float[3];
				_Place R = new _Place();
				List<int> RNet = new List<int>();
				Dictionary<ulong, bool> Right = new Dictionary<ulong, bool>();
				_S6 Own = Path( L, K.Nets[0].Base, Base[c] )[N];
				int nEndsHere = 0;
				for( int nNet = 0; nNet < K.Nets.Count; nNet++ ) {
					_Net T = K.Nets[nNet];
					_S6[] B = Path( L, T.Base, Base[c] );
					_Place[] aP = new _Place[N + 1];
					T.From = new int[N + 1][]; T.Var = new int[N + 1][];
					aP[0] = new _Place();
					for( int i = 0; i < P0.S.Count; i++ ) { _S6 s = P0.S[i]; s.A = L.Start[1 - w][0]; s.B = L.Start[1 - w][1]; s.C = L.Start[1 - w][2]; aP[0].Put( ref s, i, 0 ); }
					// (how far the sum must move against this order's, and the list's other sum)
					double[] afM = { afD[0] + Own.X - B[N].X, afD[1] + Own.Y - B[N].Y, afD[2] + Own.Z - B[N].Z }, afL = new double[3], afLU = { 1, 1, 1 };
					if( K.Hold ) {
						_SumIs( L, 1 - w, T.Base, afT );
						for( int j = 0; j < 3; j++ ) {
							double f = L.Want[1 - w][j] / (double)L.Mul[1 - w];
							afL[j] = (float)(afT[j] * L.Mul[1 - w]) == L.Want[1 - w][j] ? 0 : f - afT[j];
							afLU[j] = Ulp( B.Max( q => Math.Abs( (double)(j == 0 ? q.A : j == 1 ? q.B : q.C) ) ) );
						}
					}
					for( int p = 0; p <= N; p++ ) {
						_Place A = aP[p] ?? (aP[p] = new _Place());
						_S6 b = B[p];
						A.Cut( s => {
							double f = Math.Abs( (double)s.X - b.X - afM[0] ) / afU[0] + Math.Abs( (double)s.Y - b.Y - afM[1] ) / afU[1] + Math.Abs( (double)s.Z - b.Z - afM[2] ) / afU[2];
							if( K.Hold ) f += Math.Abs( (double)s.A - b.A - afL[0] ) / afLU[0] + Math.Abs( (double)s.B - b.B - afL[1] ) / afLU[1] + Math.Abs( (double)s.C - b.C - afL[2] ) / afLU[2];
							return f;
						} );
						T.From[p] = A.From.ToArray(); T.Var[p] = A.Var.ToArray();
						if( p == N ) break;
						if( aP[p + 1] == null ) aP[p + 1] = new _Place();
						for( int i = 0; i < A.S.Count; i++ ) { _S6 s = A.S[i]; _Add6( ref s, m, l, T.Base[p] ); if( !K.Hold ) s.A = s.B = s.C = 0; aP[p + 1].Put( ref s, i, 0 ); }
						for( int v = 0; v < T.At[p].Count; v++ ) {
							_Var V = T.At[p][v];
							_Place Q = aP[V.Hi + 1] ?? (aP[V.Hi + 1] = new _Place());
							for( int i = 0; i < A.S.Count; i++ ) { _S6 s = A.S[i]; for( int t = 0; t < V.An.Length; t++ ) _Add6( ref s, m, l, V.An[t] ); if( !K.Hold ) s.A = s.B = s.C = 0; Q.Put( ref s, i, p * ChainPerPlace + v + 1 ); }
						}
						aP[p] = null;
					}
					// (at its end: those with the other sum right, and of them the sum that goes on alone)
					_Place End = aP[N];
					nEndsHere += End.S.Count;
					for( int i = 0; i < End.S.Count; i++ ) {
						_S6 s = End.S[i];
						if( K.Hold ) {
							ulong k = _SumKey( s.A, s.B, s.C );
							bool bOK;
							if( !Right.TryGetValue( k, out bOK ) ) {
								afT[0] = s.A; afT[1] = s.B; afT[2] = s.C;
								_Add( afT, L.After[1 - w] );
								Right[k] = bOK = (float)(afT[0] * L.Mul[1 - w]) == L.Want[1 - w][0] && (float)(afT[1] * L.Mul[1 - w]) == L.Want[1 - w][1] && (float)(afT[2] * L.Mul[1 - w]) == L.Want[1 - w][2];
							}
							if( !bOK ) continue;
						}
						s.A = s.B = s.C = 0;
						R.Put( ref s, i, nNet );
					}
				}
"""+s[b:]
r("L.C.ListStart, End.S.Count, R.S.Count );","L.C.ListStart, nEndsHere, R.S.Count );")
r("				K.EndOf = R.From.ToArray();\n","				K.EndOf = R.From.ToArray(); K.EndNet = R.Var.ToArray();\n")
r("int s = K.EndOf[nEnd * _ChainPar + nPar], p = K.L.N;","int s = K.EndOf[nEnd * _ChainPar + nPar], p = K.L.N;\n							_Net T = K.Nets[K.EndNet[nEnd * _ChainPar + nPar]];")
s=s.replace("K.From[p]","T.From[p]").replace("K.Var[p]","T.Var[p]").replace("K.At[(v","T.At[(v").replace("an[p] = p * 3; }","an[p] = T.Base[p]; }").replace("nNext = K.From[0]","nNext = T.From[0]")
r("				if( K.L == null ) {\n					_Place Q","				if( K.L == null ) {\n					_Place Q")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='''				if( asArgs[i] == "--nosumchain" )'''
s=s.replace(a,'''				if( asArgs[i] == "--chainnets" && i + 1 < asArgs.Length ) { Decompile.ChainNets = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--chainrounds" && i + 1 < asArgs.Length ) { Decompile.ChainRounds = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--chainstates" && i + 1 < asArgs.Length ) { Decompile.ChainStates = int.Parse( asArgs[++i] ); continue; }
'''+a)
open(p,'w',encoding='utf-8',newline='').write(s)
