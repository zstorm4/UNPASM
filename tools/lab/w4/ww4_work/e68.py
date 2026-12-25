exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("			// (the kinds as pasm first meets them; each segment's triangles of a kind a chain)\n","""			// (the undrawn triangles' parents, <parents>u\\<world>.tsv beside: their pieces by place; the corner each begins with from the pieces' order and corners here)
			string sU = Path.Combine( Path.GetDirectoryName( sFile ) + "u", Path.GetFileName( sFile ) );
			if( File.Exists( sU ) ) {
				var At = new Dictionary<string, List<long>>(); Func<Vec3[], string> Rot3 = v => { string[] q = v.Select( p => Math.Round( p.X * 200 ) + "," + Math.Round( p.Y * 200 ) + "," + Math.Round( p.Z * 200 ) ).ToArray(); int n = 0; for( int c = 1; c < 3; c++ ) if( string.CompareOrdinal( q[c], q[n] ) < 0 ) n = c; return q[n] + "|" + q[(n + 1) % 3] + "|" + q[(n + 2) % 3]; };
				Func<long, Vec3[]> P3 = i => { ApeSegment sg = x.F.Segments[(int)(i / 1000000000L)]; ApeMaterial a = sg.Materials[(int)(i / 1000000L % 1000)]; return Enumerable.Range( 0, 3 ).Select( c => sg.Verts[(int)sg.Indices[(int)a.FirstIndex + (int)(i % 1000000L) * 3 + c]].Pos ).ToArray(); };
				for( int s = 0; s < x.F.Segments.Count; s++ ) { if( x.F.Segments[s].Name == "kinds" ) continue; for( int m = 0; m < x.F.Segments[s].Materials.Count; m++ ) { ApeMaterial a = x.F.Segments[s].Materials[m]; if( ((a.Flags | a.Commands.Flags) & 1u) == 0 ) continue; for( int n = 0; n < a.NumIndices / 3; n++ ) { long i = s * 1000000000L + m * 1000000L + n; string k = Rot3( P3( i ) ); List<long> h; if( !At.TryGetValue( k, out h ) ) At[k] = h = new List<long>(); h.Add( i ); } } }
				var Clip = new PasmClip( x.M.Read( x.M.Find( sWorld + ".wld" ) ) ); int nGot = 0, nMiss = 0, nExact = 0;
				foreach( string l in File.ReadAllLines( sU ) ) {
					string[] f = l.Split( '\\t' ); float[] q = f[0].Split( ' ' ).Select( z => float.Parse( z, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); var Mine = new List<long>(); bool bOk = true;
					foreach( string z in f.Skip( 1 ) ) { string[] a = z.Split( ' ' ); if( a.Length < 11 ) continue; float[] v = a.Skip( 2 ).Take( 9 ).Select( w => float.Parse( w, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); List<long> h; if( !At.TryGetValue( Rot3( new[] { new Vec3( v[0], v[1], v[2] ), new Vec3( v[3], v[4], v[5] ), new Vec3( v[6], v[7], v[8] ) } ), out h ) || h.Count == 0 ) { bOk = false; break; } Mine.Add( h[0] ); }
					if( !bOk || Mine.Count < 2 || Mine.Select( i => KindOrder.FullKey( x.F.Segments[(int)(i / 1000000000L)].Materials[(int)(i / 1000000L % 1000)] ) ).Distinct().Count() > 1 ) { nMiss++; continue; }
					foreach( long i in Mine ) At[Rot3( P3( i ) )].Remove( i );
					int nBest = -1, nBestR = 0; var ByVol = Mine.OrderBy( i => i ).GroupBy( i => i / 1000000000L ).ToDictionary( g => x.F.Segments[(int)g.Key].Name, g => g.ToList() );
					for( int r = 0; r < 3; r++ ) {
						var t = Enumerable.Range( 0, 3 ).Select( c => { int e = (r + c) % 3; return new PasmClip.Vert { P = new Vec3( q[3 * e], q[3 * e + 1], q[3 * e + 2] ), A = new float[3] }; } ).ToArray(); int nRight = 0;
						foreach( var g in Clip.Clip( t, PasmClip.FaceNormal( t ) ).GroupBy( p => p.Vol ) ) { List<long> H; if( !ByVol.TryGetValue( string.Format( "vol{0:00}", g.Key ), out H ) ) continue; int z = 0; foreach( var p in g ) { if( z >= H.Count ) break; Vec3[] v = P3( H[z++] ); if( Enumerable.Range( 0, 3 ).All( c => Math.Abs( v[c].X - p.V[c].P.X ) + Math.Abs( v[c].Y - p.V[c].P.Y ) + Math.Abs( v[c].Z - p.V[c].P.Z ) < 0.01 ) ) nRight++; } }
						if( nRight > nBest ) { nBest = nRight; nBestR = r; }
					}
					if( nBest == Mine.Count ) nExact++; int nNo = Corner.Count; Corner.Add( Enumerable.Range( 0, 9 ).Select( c => q[(nBestR * 3 + c) % 9] ).ToArray() ); Fit[nNo] = 1; foreach( long i in Mine ) Key[i] = nNo; nGot++;
				}
				Console.WriteLine( "{0}: undrawn triangles whole again: {1} ({2} with every piece as the clipper files it), {3} whose pieces are not here", sWorld, nGot, nExact, nMiss );
			}
			// (the kinds as pasm first meets them; each segment's triangles of a kind a chain)
"""),
("				One.Materials.Add( M );\n","""				// (a second set of texture coordinates that nothing reads is 0,0 in some volumes and the first set again in others; pasm compares all of them when it
				// merges corners, and the art's was the first set: W5)
				if( M.LayersUsed > 1 ) for( int l = 1; l < 4; l++ ) { bool bAll0 = false, bSome = false; for( int i = 0; i < M.NumIndices; i++ ) { ApeVert v = One.Verts[(int)One.Indices[(int)M.FirstIndex + i]]; if( v.U[l] == 0 && v.V[l] == 0 ) bAll0 = true; else bSome = true; } if( !bAll0 ) continue; int nFill = 0; for( int i = 0; i < M.NumIndices; i++ ) { ApeVert v = One.Verts[(int)One.Indices[(int)M.FirstIndex + i]]; if( v.U[l] == 0 && v.V[l] == 0 && l < M.LayersUsed ) { v.U[l] = v.U[0]; v.V[l] = v.V[0]; nFill++; } } if( bSay && nFill > 0 ) Console.WriteLine( "    {0}: set {1} filled at {2} of {3} corners", M.Layers[0].Texnames[0], l, nFill, M.NumIndices ); }
				One.Materials.Add( M );
"""),
])
