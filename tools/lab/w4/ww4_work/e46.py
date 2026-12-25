p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def rep(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:90]); s=s.replace(a,b)
# alternatives
rep("		static void _Sums( World x, List<Mat> All,","""		class Alt { public Dictionary<LJ, Tuple<List<int[]>, List<int>>> L = new Dictionary<LJ, Tuple<List<int[]>, List<int>>>(); public Dictionary<Mat, List<int>> M = new Dictionary<Mat, List<int>>(); }
		static Alt _AltOf( IEnumerable<LJ> Ls, List<Mat> Ms ) { var A = new Alt(); foreach( LJ a in Ls ) A.L[a] = Tuple.Create( a.P, a.K ); foreach( Mat m in Ms ) A.M[m] = m.M; return A; }
		// A material's corners in the source's order under one of its alternatives, as the segment's average takes them...
		static float[] _AltCorners( World x, Mat m, Alt A ) {
			ApeSegment sg = x.F.Segments[m.Seg]; ApeMaterial Mt = sg.Materials[m.Mtl]; int[] anTurn = new int[m.Tris]; var Out = new List<float>();
			if( !m.Two ) foreach( LJ a in m.Mine ) { var q = A.L.ContainsKey( a ) ? A.L[a] : Tuple.Create( a.P, a.K ); for( int p = 0; p < q.Item2.Count; p++ ) { int n = a.T[q.Item2[p]] - m.First; if( n >= 0 && n < m.Tris ) anTurn[n] = Math.Max( 0, Array.IndexOf( a.L.In[q.Item2[p]], q.Item1[p][0] ) ); } }
			Action<int, int> Put = ( n, c ) => { Vec3 v = sg.Verts[(int)sg.Indices[(int)Mt.FirstIndex + n * 3 + (anTurn[n] + c) % 3]].Pos; Out.Add( v.X ); Out.Add( v.Y ); Out.Add( v.Z ); };
			foreach( int n in A.M[m] ) { Put( n, 0 ); Put( n, 1 ); Put( n, 2 ); }
			if( m.Two ) foreach( int n in A.M[m] ) { Put( n, 1 ); Put( n, 0 ); Put( n, 2 ); }
			return Out.ToArray();
		}
		static bool _Chain3( IEnumerable<float[]> Cs, int nCorners, Vec3 W, out float fOff ) {
			float fX = 0, fY = 0, fZ = 0, fR = IntelSse.Rcp( (float)nCorners ); foreach( float[] c in Cs ) for( int i = 0; i < c.Length; i += 3 ) { fX = (float)(fX + c[i]); fY = (float)(fY + c[i + 1]); fZ = (float)(fZ + c[i + 2]); }
			float a = (float)(fX * fR), b = (float)(fY * fR), d = (float)(fZ * fR); fOff = Math.Abs( a - W.X ) + Math.Abs( b - W.Y ) + Math.Abs( d - W.Z ); return a == W.X && b == W.Y && d == W.Z;
		}
		// The segments': of the orders each material may have, one of each taken together so that the segment's sum comes out too...
		static void _Segs( World x, List<Mat> All, List<LJ> Ls, Links Lk, Dictionary<string, List<Alt>> Alts, Dictionary<int, int> Par, Dictionary<int, int> OffOf, Random Rng, string sWorld, bool bSay ) {
			var Kong = KindOrder.KongOrder( x.F ); int nAll = 0, nBox = 0, nWas = 0, nPut = 0; float f;
			foreach( var g in All.GroupBy( m => m.Seg ) ) {
				if( g.All( m => m.Mine.Count == 0 ) ) continue; ApeSegment sg = x.F.Segments[g.Key]; Vec3 W = g.First( m => m.Mine.Count > 0 ).Mine[0].L.Mesh.Segs[0].Sphere.Pos; nAll++;
				var Seq = new List<List<float[]>>(); var AltsOf = new List<List<Alt>>(); var MatOf = new List<Mat>(); int nC = 0;
				foreach( ApeMaterial am in Kong[sg] ) {
					Mat m = g.FirstOrDefault( q => sg.Materials[q.Mtl] == am );
					if( m == null ) { var L = new List<float>(); foreach( float[] p in _SegCorners( sg, new List<ApeMaterial> { am }, z => sg.Indices.GetRange( (int)z.FirstIndex, (int)z.NumIndices ) ) ) L.AddRange( p ); Seq.Add( new List<float[]> { L.ToArray() } ); AltsOf.Add( null ); }
					else {
						List<Alt> A = null; if( m.Mine.Count > 0 ) Alts.TryGetValue( m.Mine[0].L.M.Vol + "." + m.Mine[0].L.M.Compiled, out A ); if( A == null || A.Count == 0 || !A.All( q => q.M.ContainsKey( m ) ) ) A = new List<Alt> { _AltOf( m.Mine, new List<Mat> { m } ) };
						Seq.Add( A.Select( q => _AltCorners( x, m, q ) ).ToList() ); AltsOf.Add( A );
					}
					MatOf.Add( m ); nC += Seq[Seq.Count - 1][0].Length / 3;
				}
				if( _Chain3( Seq.Select( q => q[0] ), nC, W, out f ) ) continue; if( f > 0.01f ) { nBox++; continue; }
				nWas++; bool bDone = false; int nTried = 0, nHits = 0; double fWays = 1; foreach( var q in Seq ) fWays *= q.Count;
				for( ; nTried < 150000 && fWays > 1 && !bDone; nTried++ ) {
					int[] an = Seq.Select( q => q.Count == 1 ? 0 : Rng.Next( q.Count ) ).ToArray(); if( !_Chain3( Seq.Select( ( q, i ) => q[an[i]] ), nC, W, out f ) ) continue;
					nHits++; var Was = _AltOf( g.SelectMany( m => m.Mine ).Distinct(), g.ToList() );
					for( int i = 0; i < an.Length; i++ ) if( AltsOf[i] != null ) { foreach( var kv in AltsOf[i][an[i]].L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } MatOf[i].M = AltsOf[i][an[i]].M[MatOf[i]]; Lk.Put( MatOf[i] ); }
					bDone = Lk.Off( g.First().Vol, g.First().Of, null ) <= OffOf[g.First().Vol];
					if( !bDone ) { foreach( var kv in Was.L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var kv in Was.M ) { kv.Key.M = kv.Value; Lk.Put( kv.Key ); } }
				}
				if( bDone ) nPut++; if( bSay ) Console.WriteLine( "    segment of volume {0}: {1} ({2:0} ways, {3} tried, {4} met the sum)", g.First().Vol, bDone ? "put right" : "left", fWays, nTried, nHits );
			}
			Console.WriteLine( "{0}: segments' average positions: {1} volumes ({2} with the box's centre), {3} not retail's, {4} put right", sWorld, nAll, nBox, nWas, nPut );
		}
		static int s_nAlts = 1;
		static void _Sums( World x, List<Mat> All,""")
rep("nAll++; if( bBox ) { nBox++; continue; } if( nOff == 0 ) continue;\n				nWrong++; var Free","nAll++; if( bBox ) nBox++; var Mine = new List<Alt>(); Alts[g.Key] = Mine; var Ms = All.Where( m => m.Mine.Any( a => g.Contains( a ) ) ).ToList(); if( nOff == 0 ) { Mine.Add( _AltOf( g, Ms ) ); if( s_nAlts < 2 || !SegWants( a0.Vol ) ) continue; } else nWrong++;\n				var Free")
rep("if( Free.Count == 0 ) { nFixed++; if( bSay )","if( Free.Count == 0 ) { if( nOff > 0 ) nFixed++; if( bSay && nOff > 0 )")
rep("				var Ms = All.Where( m => m.Mine.Any( a => g.Contains( a ) ) ).ToList(); var Keep = Free","				var Keep = Free")
rep("return (float)(fX * fInv) == Av.X && (float)(fY * fInv) == Av.Y && (float)(fZ * fInv) == Av.Z;\n				};\n				for( long n = 0;","return bBox || (float)(fX * fInv) == Av.X && (float)(fY * fInv) == Av.Y && (float)(fZ * fInv) == Av.Z;\n				};\n				for( long n = 0;")
rep("bool bGo = n % (nMax > 1000000 ? 500 : 100) == 0; if( !bGo && !SumIs","bool bGo = !bBox && n % (nMax > 1000000 ? 500 : 100) == 0; if( !bGo && !SumIs")
rep("if( _SumOff( Mesh, Mt, Now, out bBox ) > 0 ) continue;","if( !bBox && _SumOff( Mesh, Mt, Now, out bB2 ) > 0 ) continue;")
rep("nSumOk = 0; bool bDone = false;","nSumOk = 0; bool bDone = false, bB2;")
rep("					if( !bDone ) foreach( var k in KeepM ) { k.m.M = k.M; k.m.Forced = k.Forced; k.m.BackForced = k.BackForced; k.m.End = k.End; k.m.Hot = k.Hot; Lk.Put( k.m ); }\n				}\n				nTotal","					if( bDone ) Mine.Add( _AltOf( g, Ms ) );\n					// (the lights' links always from what stands; more of them where the segment's sum needs a choice)\n					bool bMore = bDone && Mine.Count < s_nAlts && SegWants( a0.Vol ); if( !bDone || bMore ) foreach( var k in KeepM ) { k.m.M = k.M; k.m.Forced = k.Forced; k.m.BackForced = k.BackForced; k.m.End = k.End; k.m.Hot = k.Hot; Lk.Put( k.m ); }\n					if( bMore ) bDone = false;\n				}\n				if( Mine.Count > 0 ) { foreach( var kv in Mine[0].L ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var kv in Mine[0].M ) { kv.Key.M = kv.Value; Lk.Put( kv.Key ); } bDone = true; if( nOff == 0 ) nPut--; }\n				nTotal")
rep("if( bSay ) Console.WriteLine( \"    sum {0} {1} ({2} triangles): off by {3}: {4}","if( bSay && (nOff > 0 || Mine.Count > 1) ) Console.WriteLine( \"    sum {0} {1} ({2} triangles): off by {3}: {4}, {9} orders for it")
rep("nHits, nSumOk );\n			}\n","nHits, nSumOk, Mine.Count );\n			}\n")
rep("nWrong, nPut, nFixed, nTotal );\n		}\n","nWrong, nPut, nFixed, nTotal );\n			_Segs( x, All, Ls, Lk, Alts, Par, OffOf, Rng, sWorld, bSay );\n		}\n")
rep("			// (two cut triangles that stand together in another list too keep","""			// (the volumes whose segment's average is a sum, and not retail's yet)
			var Alts = new Dictionary<string, List<Alt>>(); var SegSay = new Dictionary<int, bool>(); var KongA = KindOrder.KongOrder( x.F );
			Func<int, bool> SegWants = v => { bool b; if( SegSay.TryGetValue( v, out b ) ) return b; var L = new List<float[]>(); int nC = 0; float f; Mat m0 = All.First( m => m.Vol == v && m.Mine.Count > 0 ); ApeSegment sg = x.F.Segments[m0.Seg];
				foreach( ApeMaterial am in KongA[sg] ) { Mat m = All.FirstOrDefault( q => q.Seg == m0.Seg && sg.Materials[q.Mtl] == am ); float[] c = m != null ? _AltCorners( x, m, _AltOf( m.Mine, new List<Mat> { m } ) ) : _SegCorners( sg, new List<ApeMaterial> { am }, z => sg.Indices.GetRange( (int)z.FirstIndex, (int)z.NumIndices ) ).SelectMany( p => p ).ToArray(); L.Add( c ); nC += c.Length / 3; }
				bool bIs = _Chain3( L, nC, m0.Mine[0].L.Mesh.Segs[0].Sphere.Pos, out f ); return SegSay[v] = f <= 0.01f; };
			// (two cut triangles that stand together in another list too keep""")
rep('				if( Opt( "-sums" ) > 0 )','				if( Opt( "-alts" ) > 0 ) s_nAlts = int.Parse( asArgs[Opt( "-alts" ) + 1] );\n				if( Opt( "-sums" ) > 0 )')
open(p,'w',encoding='utf-8',newline='').write(s)
