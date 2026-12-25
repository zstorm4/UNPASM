		// What pasm's clipper makes of a parent from each of its three corners: its pieces (by T) in the order they are filed, each with the corner it begins with...
		class Cut3 { public int[][] I = new int[3][], R = new int[3][]; }
		static Dictionary<int, Cut3> _Cuts( World x, List<LJ> All, string sFile, Dictionary<int, int> Par, string sWorld, bool bSay ) {
			var Clip = new PasmClip( x.M.Read( x.M.Find( sWorld + ".wld" ) ) ); var Out = new Dictionary<int, Cut3>();
			var Of = new Dictionary<int, Tuple<LJ, int>>(); foreach( LJ a in All ) for( int k = 0; k < a.T.Count; k++ ) if( a.T[k] >= 0 ) Of[a.T[k]] = Tuple.Create( a, k );
			var Pcs = Par.GroupBy( kv => kv.Value ).ToDictionary( g => g.Key, g => g.Select( kv => kv.Key ).ToList() ); string[] asL = File.ReadAllLines( sFile ); int nBad = 0;
			foreach( var kv in Pcs ) {
				float[] q = asL[kv.Key].Split( '\t' )[0].Split( ' ' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); var C = new Cut3(); bool bOk = true;
				for( int r = 0; r < 3 && bOk; r++ ) {
					var t = Enumerable.Range( 0, 3 ).Select( c => { int e = (r + c) % 3; return new PasmClip.Vert { P = new Vec3( q[3 * e], q[3 * e + 1], q[3 * e + 2] ), A = new float[3] }; } ).ToArray();
					List<PasmClip.Piece> Ps = Clip.Clip( t, PasmClip.FaceNormal( t ) ); var I = new List<int>(); var R = new List<int>(); var Left = new List<int>( kv.Value );
					foreach( PasmClip.Piece p in Ps ) {
						int nGot = -1, nTurn = 0;
						foreach( int i in Left ) {
							Tuple<LJ, int> h; if( !Of.TryGetValue( i, out h ) || h.Item1.Vol != p.Vol ) continue; int[] v = h.Item1.L.In[h.Item2];
							for( int z = 0; z < 3 && nGot < 0; z++ ) if( Enumerable.Range( 0, 3 ).All( c => { Vec3 a = h.Item1.L.Mesh.GetVertex( h.Item1.L.C.VB, v[(z + c) % 3] ).Pos, b = p.V[c].P; return Math.Abs( a.X - b.X ) + Math.Abs( a.Y - b.Y ) + Math.Abs( a.Z - b.Z ) < 0.003; } ) ) { nGot = i; nTurn = z; }
							if( nGot >= 0 ) break;
						}
						if( nGot < 0 ) continue; Left.Remove( nGot ); I.Add( nGot ); R.Add( nTurn );
					}
					if( Left.Count > 0 ) { bOk = false; if( bSay ) Console.WriteLine( "  parent {0}: from corner {1} the cut gives {2} pieces, {3} of its {4} not among them", kv.Key, r, Ps.Count, Left.Count, kv.Value.Count ); }
					C.I[r] = I.ToArray(); C.R[r] = R.ToArray();
				}
				if( bOk ) Out[kv.Key] = C; else nBad++;
			}
			Console.WriteLine( "{0}: {1} parents, {2} cut otherwise than the clipper would", sWorld, Pcs.Count, nBad );
			return Out;
		}
		static void _CutCheck( World x, string sFile, string sWorld, bool bSay ) {
			var All = _Work( x ); var Par = _ParentOf( sFile, All ); var Cu = _Cuts( x, All, sFile, Par, sWorld, bSay ); int[] anOk = new int[2], anAll = new int[2], anOrder = new int[2];
			var Fit = new Dictionary<int, int>();		// (parent -> the corners every list so far lets it begin with, by bits)
			foreach( LJ a in All ) {
				s_Open = null; if( a.Strip ? _Wrong( a, a.P, true ) != 0 : !a.P.Zip( a.L.Want, ( p, q ) => p.SequenceEqual( q ) ).All( b => b ) ) continue;
				var Seq = a.K.Select( ( k, z ) => new { i = a.T[k], r = Array.IndexOf( a.L.In[k], a.P[z][0] ) } ).Where( z => z.i >= 0 && Par.ContainsKey( z.i ) ).GroupBy( z => Par[z.i] );
				foreach( var g in Seq ) {
					Cut3 c; if( !Cu.TryGetValue( g.Key, out c ) ) continue; int w = a.Strip ? 1 : 0; anAll[w]++; int nBits = 0; bool bOrd = false; var Mine = new HashSet<int>( a.T );
					for( int r = 0; r < 3; r++ ) { var S = c.I[r].Zip( c.R[r], ( i, t ) => new { i, r = t } ).Where( z => Mine.Contains( z.i ) ).ToList(); if( S.Select( z => z.i ).SequenceEqual( g.Select( z => z.i ) ) ) { bOrd = true; if( S.Select( z => z.r ).SequenceEqual( g.Select( z => z.r ) ) ) nBits |= 1 << r; } }
					if( nBits != 0 ) anOk[w]++; else if( bSay && w == 0 ) Console.WriteLine( "  {0} parent {1}: as compiled {2}; the cut gives {3}", a.Key, g.Key, string.Join( " ", g.Select( z => z.i + "." + z.r ) ), string.Join( " | ", Enumerable.Range( 0, 3 ).Select( r => string.Join( " ", c.I[r].Zip( c.R[r], ( i, t ) => Mine.Contains( i ) ? i + "." + t : "-" ) ) ) ) );
					if( bOrd ) anOrder[w]++;
					int nWas; Fit[g.Key] = (Fit.TryGetValue( g.Key, out nWas ) ? nWas : 7) & nBits;
				}
			}
			Console.WriteLine( "{0}: parents in the clipper's order and corners: {1} of {2} in lists not stripped ({3} in order), {4} of {5} in stripped ones ({6} in order); {7} parents with a corner all their lists agree on, {8} without", sWorld, anOk[0], anAll[0], anOrder[0], anOk[1], anAll[1], anOrder[1], Fit.Values.Count( b => b != 0 ), Fit.Values.Count( b => b == 0 ) );
		}

