p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("			public _CList L; public float[] Fix;\n","			public _CList L; public float[] Fix;\n			public ApeMaterial Undrawn; public List<int[]> Orders;		// (fixed corners of an undrawn material: its triangles' other orders, the first as it stands)\n")
r("		struct _S6 {","""		// Orders of an undrawn material's triangles that bring its vertices in as now, each collision packet's in the packet's order: drawn at random, the triangle that
		// comes next as it stands the likeliest (gomdgrunt01: three of its 32 bring in no vertex and may stand in many places)...
		static List<int[]> _UndrawnOrders( ApeSegment Ape, ApeMaterial m ) {
			int nFirst = (int)m.FirstIndex, N = (int)m.NumIndices / 3;
			HashSet<uint> Seen0 = new HashSet<uint>();
			foreach( ApeMaterial k in _KongMtls( Ape ) ) { if( k == m ) break; for( int i = 0; i < (int)k.NumIndices; i++ ) Seen0.Add( Ape.Indices[(int)k.FirstIndex + i] ); }
			Dictionary<uint, int> SeqAt = new Dictionary<uint, int>();
			for( int i = 0; i < N * 3; i++ ) { uint v = Ape.Indices[nFirst + i]; if( !Seen0.Contains( v ) && !SeqAt.ContainsKey( v ) ) SeqAt[v] = SeqAt.Count; }
			long[] anPacket;
			if( !_NoDrawPackets.TryGetValue( m, out anPacket ) || anPacket.Length != N ) anPacket = null;
			List<int[]> Out = new List<int[]> { Enumerable.Range( 0, N ).ToArray() };
			if( anPacket == null ) return Out;		// (nothing known of their order: as it stands)
			HashSet<ulong> Known = new HashSet<ulong>();
			Random Rng = new Random( N * 7919 + SeqAt.Count );
			for( int nTry = 0; nTry < ChainUndrawn * 4 && Out.Count < ChainUndrawn; nTry++ ) {
				bool[] abUsed = new bool[N];
				int[] an = new int[N];
				int nIn = 0, n = 0;
				double fStay = nTry % 4 == 0 ? 0.5 : nTry % 4 == 1 ? 0.8 : 0.93;
				for( ; n < N; n++ ) {
					List<int> Can = new List<int>();
					HashSet<long> Waits = new HashSet<long>();
					for( int t = 0; t < N; t++ ) {
						if( abUsed[t] || !Waits.Add( anPacket[t] ) ) continue;
						int nNew = nIn; bool bOK = true;
						for( int k = 0; k < 3 && bOK; k++ ) { int q; if( SeqAt.TryGetValue( Ape.Indices[nFirst + t * 3 + k], out q ) && q >= nNew ) { if( q == nNew ) nNew++; else bOK = false; } }
						if( bOK ) Can.Add( t );
					}
					if( Can.Count == 0 ) break;
					int c = Rng.NextDouble() < fStay ? Can[0] : Can[Rng.Next( Can.Count )];
					abUsed[c] = true; an[n] = c;
					for( int k = 0; k < 3; k++ ) { int q; if( SeqAt.TryGetValue( Ape.Indices[nFirst + c * 3 + k], out q ) && q == nIn ) nIn++; }
				}
				if( n < N ) continue;
				ulong h = 14695981039346656037UL;
				foreach( int t in an ) h = (h ^ (ulong)t) * 1099511628211UL;
				if( Known.Add( h ) && !an.SequenceEqual( Out[0] ) ) Out.Add( an );
			}
			return Out;
		}

		struct _S6 {""")
r("		public static int ChainsFixed;","		public static int ChainUndrawn = 2000;			// (orders of an undrawn material's triangles)\n		public static int ChainsFixed;")
r("""					for( int i = 0; i < P0.S.Count; i++ ) {
						_S6 s = P0.S[i];
						for( int k = 0; k < K.Fix.Length; k += 3 ) { s.X = (float)(s.X + K.Fix[k]); s.Y = (float)(s.Y + K.Fix[k + 1]); s.Z = (float)(s.Z + K.Fix[k + 2]); }
						Q.Put( ref s, i, 0 );
					}
					K.EndOf = Q.From.ToArray();
""","""					_S6 e = c + 1 < Base.Count ? Base[c + 1] : b0;
					Func<_S6, double> Off = s => Math.Abs( (double)s.X - e.X - afD[0] ) / afU[0] + Math.Abs( (double)s.Y - e.Y - afD[1] ) / afU[1] + Math.Abs( (double)s.Z - e.Z - afD[2] ) / afU[2];
					for( int o = 0; o < (K.Orders == null ? 1 : K.Orders.Count); o++ ) for( int i = 0; i < P0.S.Count; i++ ) {
						_S6 s = P0.S[i];
						if( K.Orders == null ) for( int k = 0; k < K.Fix.Length; k += 3 ) { s.X = (float)(s.X + K.Fix[k]); s.Y = (float)(s.Y + K.Fix[k + 1]); s.Z = (float)(s.Z + K.Fix[k + 2]); }
						else foreach( int t in K.Orders[o] ) for( int k = t * 9; k < t * 9 + 9; k += 3 ) { s.X = (float)(s.X + K.Fix[k]); s.Y = (float)(s.Y + K.Fix[k + 1]); s.Z = (float)(s.Z + K.Fix[k + 2]); }
						Q.Put( ref s, i, o );
					}
					if( K.Orders != null ) _ComboNote( "  chain: undrawn material of {0} triangles, {1} orders: {2} sums go on", K.Fix.Length / 9, K.Orders.Count, Q.S.Count );
					Q.Cut( Off );
					K.EndOf = Q.From.ToArray(); K.EndNet = Q.Var.ToArray();
""")
r("if( K.L == null ) { R.Add( null ); nAt","if( K.L == null ) { R.Add( K.Orders != null && K.EndNet[nAt * _ChainPar] > 0 ? K.Orders[K.EndNet[nAt * _ChainPar]] : null ); nAt")
i=s.index("						if( L == null ) { List<Vec3> Fix") if "						if( L == null ) { List<Vec3> Fix" in s else s.index("if( L == null ) { List<Vec3> Fix")
r("Chain.Add( new _Link { Fix = _Flat( Fix ) } ); continue; }","Chain.Add( new _Link { Fix = _Flat( Fix ), Undrawn = m, Orders = ChainUndrawn > 1 && (m.Flags & 0x01) != 0 && m.NumIndices >= 6 && !(m.Layers.Count > 0 && m.Layers[0].TwoSided != 0) ? _UndrawnOrders( X.Ape, m ) : null } ); continue; }")
r("for( int k = 0; k < O.Count && bWrote; k++ ) if( O[k] != null && !Enum","""for( int k = 0; k < O.Count; k++ ) if( O[k] != null && Chain[k].L == null ) {
							int nAt = (int)Chain[k].Undrawn.FirstIndex;
							List<uint> I = X.Ape.Indices.GetRange( nAt, O[k].Length * 3 );
							for( int t = 0; t < O[k].Length * 3; t++ ) X.Ape.Indices[nAt + t] = I[O[k][t / 3] * 3 + t % 3];
							bWrote = _CutsHold( Mesh, X );
						}
						for( int k = 0; k < O.Count && bWrote; k++ ) if( O[k] != null && Chain[k].L != null && !Enum""")
open(p,'w',encoding='utf-8',newline='').write(s)
