p='D:/unpasm-source/Output/meshwork/w4n/src/src/lmtools/JointOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read()
a='				// (lab: -listof <out>'; assert s.count(a)==1
s=s.replace(a,'''				if( Opt( "-interleave" ) > 0 ) { _Interleave( x, asArgs[Opt( "-interleave" ) + 1], asArgs[Opt( "-interleave" ) + 2].Split( ',' ).Select( int.Parse ).ToArray(), asArgs[Opt( "-interleave" ) + 3], Opt( "-runs" ) > 0 ? long.Parse( asArgs[Opt( "-runs" ) + 1] ) : 2000000 ); return 0; }
'''+a,1)
a='		static void _SegCheck( World x, string sWorld ) {'; assert s.count(a)==1
s=s.replace(a,'''		// lmjoint -interleave <segment's name> <its materials,...> <out>: the segment's average put right by how a material's lists lie into each other alone, each
		// list's own order as it is (so lists and materials' averages stay): <out>, a line a changed material: its number, then its triangles in the new order...
		static void _Interleave( World x, string sSeg, int[] anM, string sOut, long nRuns ) {
			ApeSegment sg = x.F.Segments.First( q => q.Name == sSeg ); int nSeg = x.F.Segments.IndexOf( sg ); var Kong = KindOrder.KongOrder( x.F )[sg]; XbMesh Mesh = x.W.Meshes[KindOrder.Materials( x.F, x.W ).First( a => a.Sg == sg ).Vol]; Vec3 W = Mesh.Segs[0].Sphere.Pos;
			var ListOf = new Dictionary<Tuple<int, int>, string>(); foreach( LJ a in _Work( x ) ) foreach( int i in a.T ) if( i >= 0 && x.T[i].Seg == nSeg && !x.T[i].Back ) ListOf[Tuple.Create( x.T[i].Mtl, x.T[i].Index )] = a.Key;
			var Rng = new Random( 7 ); var Ord = anM.ToDictionary( m => m, m => Enumerable.Range( 0, (int)sg.Materials[m].NumIndices / 3 ).ToArray() ); var Best = anM.ToDictionary( m => m, m => (int[])Ord[m].Clone() );
			var C = new List<Tuple<int, float[][]>>(); int nCorners = 0; foreach( ApeMaterial m in Kong ) { float[][] c = _SegCorners( sg, new List<ApeMaterial> { m }, z => sg.Indices.GetRange( (int)z.FirstIndex, (int)z.NumIndices ) ); C.Add( Tuple.Create( sg.Materials.IndexOf( m ), c ) ); nCorners += c.Length; }
			float fR = IntelSse.Rcp( (float)nCorners ); int nFirst = C.FindIndex( c => Ord.ContainsKey( c.Item1 ) ); float hX = 0, hY = 0, hZ = 0; foreach( var c in C.Take( nFirst ) ) foreach( float[] p in c.Item2 ) { hX = (float)(hX + p[0]); hY = (float)(hY + p[1]); hZ = (float)(hZ + p[2]); }
			var Seen = new HashSet<string>(); long n = 0; bool bDone = false; var Free = anM.Where( m => Enumerable.Range( 0, Ord[m].Length ).Select( i => { string l; ListOf.TryGetValue( Tuple.Create( m, i ), out l ); return l; } ).Distinct().Count() > 1 ).ToArray(); Console.WriteLine( "  materials with more than one list: {0}", string.Join( ",", Free ) );
			for( ; n < nRuns && !bDone && Free.Length > 0; n++ ) {
				float fX = hX, fY = hY, fZ = hZ; foreach( var c in C.Skip( nFirst ) ) { int[] O; if( !Ord.TryGetValue( c.Item1, out O ) ) { foreach( float[] p in c.Item2 ) { fX = (float)(fX + p[0]); fY = (float)(fY + p[1]); fZ = (float)(fZ + p[2]); } } else foreach( int t in O ) for( int k = 0; k < 3; k++ ) { float[] p = c.Item2[t * 3 + k]; fX = (float)(fX + p[0]); fY = (float)(fY + p[1]); fZ = (float)(fZ + p[2]); } }
				if( (float)(fX * fR) == W.X && (float)(fY * fR) == W.Y && (float)(fZ * fR) == W.Z ) { bDone = true; break; }
				if( Seen.Count < 100000 ) Seen.Add( fX.ToString( "R" ) + " " + fY.ToString( "R" ) + " " + fZ.ToString( "R" ) );
				// (two neighbours of different lists change places; now and then back to where it began)
				if( n % 400 == 399 ) foreach( int m in anM ) Ord[m] = (int[])Best[m].Clone();
				for( int nMv = 1 + Rng.Next( 4 ); nMv > 0; nMv-- ) { int m = Free[Rng.Next( Free.Length )]; int[] O = Ord[m]; int i = Rng.Next( O.Length - 1 ), nLen = 1 + Rng.Next( 6 ); for( int z = i; z < Math.Min( O.Length - 1, i + nLen ); z++ ) { string a, b; ListOf.TryGetValue( Tuple.Create( m, O[z] ), out a ); ListOf.TryGetValue( Tuple.Create( m, O[z + 1] ), out b ); if( a == b ) break; int t = O[z]; O[z] = O[z + 1]; O[z + 1] = t; } }
			}
			Console.WriteLine( "  {0}: {1} after {2} orders, {3} different sums", sSeg, bDone ? "RIGHT" : "left", n, Seen.Count ); if( bDone ) File.WriteAllLines( sOut, anM.Where( m => !Ord[m].SequenceEqual( Best[m] ) ).Select( m => m + " " + string.Join( " ", Ord[m] ) ) );
		}
'''+a,1); open(p,'w',encoding='utf-8-sig',newline='').write(s)
