exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("			var Kong = KindOrder.KongOrder( x.F ); int nAll = 0, nBox = 0, nWas = 0, nPut = 0; float f;\n","			var Kong = KindOrder.KongOrder( x.F ); int nAll = 0, nBox = 0, nWas = 0, nPut = 0; float f; var Un = new Dictionary<ApeMaterial, KindOrder.UnList>(); foreach( var u in KindOrder.UndrawnLists( x.F, x.W ) ) Un[u.A.M] = u;\n"),
("var AltsOf = new List<List<Alt>>(); var MatOf = new List<Mat>(); int nC = 0;\n				foreach( ApeMaterial am in Kong[sg] ) {","var AltsOf = new List<List<Alt>>(); var MatOf = new List<Mat>(); int nC = 0; var UnOf = new List<Tuple<ApeMaterial, List<int[]>>>();\n				foreach( ApeMaterial am in Kong[sg] ) {\n					UnOf.Add( null );"),
("L.AddRange( p ); Seq.Add( new List<float[]> { L.ToArray() } ); AltsOf.Add( null ); }\n					else {","""L.AddRange( p ); Seq.Add( new List<float[]> { L.ToArray() } ); AltsOf.Add( null );
						// (an undrawn one: the orders its vertices' numbers and its collision packets let it have)
						KindOrder.UnList u; if( am.Layers[0].TwoSided == 0 && Un.TryGetValue( am, out u ) && u.N.Count == am.NumIndices / 3 && L.Count == u.N.Count * 9 ) { var Os = _UnOrders( u, 400, Rng ); UnOf[UnOf.Count - 1] = Tuple.Create( am, new List<int[]> { Enumerable.Range( 0, u.N.Count ).ToArray() }.Concat( Os ).ToList() ); foreach( int[] o in Os ) Seq[Seq.Count - 1].Add( o.SelectMany( n => L.GetRange( n * 9, 9 ) ).ToArray() ); }
					}
					else {"""),
("					for( int i = 0; i < an.Length; i++ ) if( AltsOf[i] != null ) { foreach","					for( int i = 0; i < an.Length; i++ ) if( UnOf[i] != null && an[i] > 0 ) { ApeMaterial am = UnOf[i].Item1; uint[] v = sg.Indices.GetRange( (int)am.FirstIndex, (int)am.NumIndices ).ToArray(); int[] o = UnOf[i].Item2[an[i]]; for( int n = 0; n < o.Length; n++ ) for( int c = 0; c < 3; c++ ) sg.Indices[(int)am.FirstIndex + n * 3 + c] = v[o[n] * 3 + c]; }\n					for( int i = 0; i < an.Length; i++ ) if( AltsOf[i] != null ) { foreach"),
("		// The segments': of the orders each material may have,","""		static List<int[]> _UnOrders( KindOrder.UnList u, int nMost, Random Rng ) {
			var Out = new List<int[]>(); var Had = new HashSet<string>(); int N = u.N.Count; if( N < 2 ) return Out; int[] PosOf = new int[N];		// (by the triangle's number in the source)
			for( int z = 0; z < N; z++ ) PosOf[z] = u.N[z];
			for( int nTry = 0; nTry < nMost * 6 && Out.Count < nMost; nTry++ ) {
				var Left = Enumerable.Range( 0, N ).OrderBy( z => PosOf[z] + (Rng.NextDouble() - 0.5) * (1 << (nTry % 9)) ).ToList(); var In = new HashSet<int>(); var Done = new bool[N]; int nN = 0; var O = new List<int>();
				while( Left.Count > 0 ) {
					bool bGot = false;
					for( int q = 0; q < Left.Count && !bGot; q++ ) {
						int z = Left[q]; bool b = true; for( int y = 0; y < N && b; y++ ) if( !Done[y] && u.Packet[y] == u.Packet[z] && u.Order[y] < u.Order[z] ) b = false; if( !b ) continue;
						int n = nN; var New = new List<int>(); foreach( int v in u.V[z] ) { if( u.Known.Contains( v ) || In.Contains( v ) || New.Contains( v ) ) continue; if( n >= u.Own.Length || u.Own[n] != v ) { b = false; break; } n++; New.Add( v ); } if( !b ) continue;
						nN = n; In.UnionWith( New ); Done[z] = true; O.Add( u.N[z] ); Left.RemoveAt( q ); bGot = true;
					}
					if( !bGot ) break;
				}
				if( Left.Count == 0 && Had.Add( string.Join( ",", O ) ) ) Out.Add( O.ToArray() );
			}
			return Out;
		}
		// The segments': of the orders each material may have,"""),
])
