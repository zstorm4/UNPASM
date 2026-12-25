p='D:/unpasm-source/Output/meshwork/a3w/src/src/lmtools/WorldKinds.cs'
s=open(p).read()
s=s.replace('''		public static int Run( string[] asArgs ) {
''','''		// wldkinds -diff <a.wld> <b.wld>: two recovered worlds of one decompile, material by material: how many triangles are in another
		// place, start at another corner or lie on other corners, and which materials' settings differ...
		static int _Diff( string sA, string sB ) {
			ApeFile a = ApeFile.Read( File.ReadAllBytes( sA ) ), b = ApeFile.Read( File.ReadAllBytes( sB ) );
			Func<Vec3, string> P = v => v.X.ToString( "R" ) + "," + v.Y.ToString( "R" ) + "," + v.Z.ToString( "R" );
			for( int s = 0; s < a.Segments.Count; s++ ) {
				ApeSegment x = a.Segments[s], y = b.Segments[s];
				if( x.Materials.Count != y.Materials.Count || x.Verts.Count != y.Verts.Count ) Console.WriteLine( "{0}: materials {1} / {2}, vertices {3} / {4}", x.Name, x.Materials.Count, y.Materials.Count, x.Verts.Count, y.Verts.Count );
				int nVerts = Enumerable.Range( 0, Math.Min( x.Verts.Count, y.Verts.Count ) ).Count( i => { BinWriter W = new BinWriter(), W2 = new BinWriter(); x.Verts[i].Write( W ); y.Verts[i].Write( W2 ); return !W.ToArray().SequenceEqual( W2.ToArray() ); } );
				if( nVerts > 0 ) Console.WriteLine( "{0}: {1} vertices differ", x.Name, nVerts );
				for( int m = 0; m < Math.Min( x.Materials.Count, y.Materials.Count ); m++ ) {
					ApeMaterial p = x.Materials[m], q = y.Materials[m]; int nTurn = 0, nOther = 0, nSame = 0; string sAt = "";
					if( p.NumIndices != q.NumIndices ) { Console.WriteLine( "{0} material {1}: {2} / {3} indices", x.Name, m, p.NumIndices, q.NumIndices ); continue; }
					for( int t = 0; t < p.NumIndices / 3; t++ ) {
						string[] f = Enumerable.Range( 0, 3 ).Select( k => P( x.Verts[(int)x.Indices[(int)p.FirstIndex + t * 3 + k]].Pos ) ).ToArray(), g = Enumerable.Range( 0, 3 ).Select( k => P( y.Verts[(int)y.Indices[(int)q.FirstIndex + t * 3 + k]].Pos ) ).ToArray();
						if( f.SequenceEqual( g ) ) { nSame++; continue; }
						if( f.OrderBy( v => v ).SequenceEqual( g.OrderBy( v => v ) ) ) nTurn++; else nOther++;
						if( sAt.Length < 60 ) sAt += " " + t;
					}
					if( nTurn + nOther > 0 ) Console.WriteLine( "{0} material {1} ({2}, flags {3:x}, two-sided {4}): of {5} triangles {6} from another corner, {7} another triangle:{8}", x.Name, m, p.Layers[0].Texnames[0], p.Flags | p.Commands.Flags, p.Layers[0].TwoSided, p.NumIndices / 3, nTurn, nOther, sAt );
				}
			}
			return 0;
		}

		public static int Run( string[] asArgs ) {
			if( asArgs.Length == 4 && asArgs[1] == "-diff" ) return _Diff( asArgs[2], asArgs[3] );
''',1)
open(p,'w',newline='\n').write(s)
