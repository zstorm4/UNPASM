		// Which volumes a triangle's bounding sphere touches, as the clipper's walk over the cell tree finds them (KongTriClipper.cpp ClipTri; W5's WorldKeys)...
		class Touch {
			class Nd { public Vec3 Min, Max; public int A, B, Cell; }
			List<Nd> T = new List<Nd>(); int m_nRoot; XbWorld m_W;
			public Touch( XbWorld w, byte[] a ) { m_W = w; int v = (int)Bin.U32( a, 20 ), nNodes = Bin.U16( a, v + 10 ), p = v + (int)Bin.U32( a, v + 12 ); m_nRoot = Bin.U16( a, v + 8 ); for( int i = 0; i < nNodes; i++, p += 32 ) T.Add( new Nd { Min = Vec3.Read( a, p ), Max = Vec3.Read( a, p + 12 ), A = Bin.U16( a, p + 26 ), B = Bin.U16( a, p + 28 ), Cell = Bin.U16( a, p + 30 ) } ); }
			static double _M2( Vec3 a, Vec3 b ) { double x = (double)a.X - b.X, y = (double)a.Y - b.Y, z = (double)a.Z - b.Z; return x * x + y * y + z * z; }
			public HashSet<int> Of( Vec3 a, Vec3 b, Vec3 c ) {
				double d12 = _M2( a, b ), d13 = _M2( a, c ), d23 = _M2( b, c ), d = d12; Vec3 p = a, q = b, o = c;
				if( d13 > d ) { d = d13; p = a; q = c; o = b; } if( d23 > d ) { d = d23; p = b; q = c; o = a; }
				Vec3 C = new Vec3( (float)(q.X + (p.X - q.X) * 0.5), (float)(q.Y + (p.Y - q.Y) * 0.5), (float)(q.Z + (p.Z - q.Z) * 0.5) ); double r = Math.Sqrt( d ) * 0.5, r2 = _M2( C, o ); if( r2 > r * r ) r = Math.Sqrt( r2 );
				var Hit = new HashSet<int>(); _Walk( m_nRoot, C, (float)(r * 1.001), Hit ); return Hit;
			}
			bool _Walk( int n, Vec3 C, float R, HashSet<int> Hit ) {
				Nd o = T[n]; if( C.X + R < o.Min.X || C.X - R > o.Max.X || C.Y + R < o.Min.Y || C.Y - R > o.Max.Y || C.Z + R < o.Min.Z || C.Z - R > o.Max.Z ) return false; bool bIn = false;
				if( o.A != 0xffff ) { bIn = _Walk( o.A, C, R, Hit ); if( o.B != 0xffff ) bIn |= _Walk( o.B, C, R, Hit ); if( bIn ) return true; }
				if( o.Cell == 0xffff ) return bIn; XbVisCell c = m_W.Cells[o.Cell]; if( Hit.Contains( c.Volume ) ) return bIn; double fMin = double.MaxValue;
				foreach( XbPlane p in c.Planes ) { double f = ((double)C.X - p.Point.X) * p.Normal.X + ((double)C.Y - p.Point.Y) * p.Normal.Y + ((double)C.Z - p.Point.Z) * p.Normal.Z; if( f + R < 0 ) return bIn; if( f - R < fMin ) fMin = f - R; }
				Hit.Add( c.Volume ); return bIn || fMin >= 0;
			}
		}
		// The volumes' keys tell how far from the end the last triangle that touches each volume stands: the last kinds' triangles put so, from the end on, each
		// only where the volumes' orders let it.  Kinds: the materials as pasm links them; Orders: each one's triangles, changed here...
		static void _KeyOrder( World x, List<string> Linked, Dictionary<string, ApeMaterial> MatOf, Dictionary<string, List<long>> Orders, Dictionary<string, Dictionary<long, HashSet<long>>> Tos, Func<long, Vec3[]> At, string sWorld, bool bSay ) {
			var V = x.W.Volumes.Where( v => v.Key != 0 ).ToList(); if( V.Count == 0 ) return; long nTop = V.Max( v => (long)v.Key ); var Tch = new Touch( x.W, x.M.Read( x.M.Find( sWorld + ".wld" ) ) );
			var Far = V.ToDictionary( v => v.ID, v => nTop - (long)v.Key ); long nMax = Far.Values.Max(), p0 = 0; int nDone = 0;
			for( int kk = Linked.Count - 1; kk >= 0 && p0 <= nMax; kk-- ) {
				string k = Linked[kk]; List<long> O = Orders[k]; int N = O.Count; if( N == 0 ) continue; bool bTwo = MatOf[k].Layers[0].TwoSided != 0; int nNeed = (int)Math.Min( N, nMax - p0 + 1 ); var Hit = O.ToDictionary( n => n, n => { Vec3[] q = At( n ); return Tch.Of( q[0], q[1], q[2] ); } );
				var From = O.ToDictionary( n => n, n => new List<long>() ); var Out = O.ToDictionary( n => n, n => 0 ); foreach( var kv in Tos[k] ) foreach( long t in kv.Value ) { From[t].Add( kv.Key ); Out[kv.Key]++; }
				Func<long, int, bool> Fits = ( n, j ) => { foreach( long p in bTwo ? new[] { p0 + j, p0 + N + j } : new[] { p0 + j } ) { foreach( int v in Hit[n] ) { long f; if( Far.TryGetValue( v, out f ) && f > p ) return false; } foreach( var kv in Far ) if( kv.Value == p && !Hit[n].Contains( kv.Key ) ) return false; } return true; };
				var PosR = new Dictionary<long, int>(); for( int i = 0; i < N; i++ ) PosR[O[i]] = N - 1 - i;
				var Tail = new List<long>(); var Placed = new HashSet<long>(); var Stack = new Stack<IEnumerator<long>>(); long nSteps = 0; int nDeep = 0; var Free = new HashSet<long>( O.Where( n => Out[n] == 0 ) );
				Func<int, IEnumerator<long>> Cands = j => Free.Where( n => Fits( n, j ) ).OrderBy( n => Hit[n].Count( v => Far.ContainsKey( v ) && Far[v] >= p0 + j ) > 0 ? 0 : 1 ).ThenBy( n => PosR[n] ).ToList().GetEnumerator();
				Stack.Push( Cands( 0 ) );
				while( Stack.Count > 0 && Tail.Count < nNeed && nSteps++ < 400000 ) {
					var c = Stack.Peek();
					if( c.MoveNext() ) { long n = c.Current; Tail.Add( n ); Placed.Add( n ); Free.Remove( n ); foreach( long f in From[n] ) if( --Out[f] == 0 ) Free.Add( f ); nDeep = Math.Max( nDeep, Tail.Count ); if( Tail.Count < nNeed ) Stack.Push( Cands( Tail.Count ) ); continue; }
					Stack.Pop(); if( Tail.Count > 0 ) { long n = Tail[Tail.Count - 1]; Tail.RemoveAt( Tail.Count - 1 ); Placed.Remove( n ); foreach( long f in From[n] ) if( Out[f]++ == 0 ) Free.Remove( f ); Free.Add( n ); }
				}
				if( bSay || Tail.Count < nNeed ) Console.WriteLine( "    keys: {0} ({1} triangles{2}, from {3} before the end): {4}", MatOf[k].Layers[0].Texnames[0], N, bTwo ? " and backs" : "", p0, Tail.Count == nNeed ? "in the keys' order" : "no order found, " + nDeep + " of " + nNeed + " deep" );
				if( Tail.Count == nNeed ) { nDone++; var L = O.Where( n => !Placed.Contains( n ) ).ToList(); Tail.Reverse(); L.AddRange( Tail ); Orders[k] = L; } else { Console.WriteLine( "{0}: the volumes' keys: {1} kinds put in their order, then one not", sWorld, nDone ); return; }
				p0 += bTwo ? 2 * N : N;
			}
			Console.WriteLine( "{0}: the volumes' keys: the last {1} triangles in their order", sWorld, nMax + 1 );
		}

