		// The world's source as the art had it: one segment, each kind one material, its triangles whole and in the one order the volumes' orders are parts of...
		class Whole { public ApeMaterial M; public List<int> Node = new List<int>(); public List<ApeVert[]> V = new List<ApeVert[]>(); public List<int> Par = new List<int>(); }
		static ApeVert _Vert( ApeVert v ) { BinWriter W = new BinWriter(); v.Write( W ); return ApeVert.Read( new ApeReader( W.ToArray() ) ); }
		static ApeFile _MakeWhole( World x, string sFile, string sWorld, bool bSay, out int nCircles ) {
			var Ls = _Work( x ); var Par = _ParentOf( sFile, Ls ); nCircles = 0;
			var Key = new Dictionary<long, int>(); foreach( var kv in Par ) { LightPack.Tri t = x.T[kv.Key]; if( !t.Back ) Key[t.Seg * 1000000000L + t.Mtl * 1000000L + t.Index] = kv.Value; }
			var Corner = File.ReadAllLines( sFile ).Select( l => l.Split( '\t' )[0].Split( ' ' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray() ).ToList();
			// (the kinds as pasm first meets them; each segment's triangles of a kind a chain)
			var Kinds = new List<string>(); var MatOf = new Dictionary<string, ApeMaterial>(); var Ch = new Dictionary<string, List<List<long>>>();
			for( int s = 0; s < x.F.Segments.Count; s++ ) for( int m = 0; m < x.F.Segments[s].Materials.Count; m++ ) {
				ApeMaterial a = x.F.Segments[s].Materials[m]; string k = KindOrder.FullKey( a ); if( !MatOf.ContainsKey( k ) ) { MatOf[k] = a; Kinds.Add( k ); Ch[k] = new List<List<long>>(); }
				if( x.F.Segments[s].Name == "kinds" ) continue;
				var L = new List<long>(); for( int n = 0; n < a.NumIndices / 3; n++ ) L.Add( s * 1000000000L + m * 1000000L + n ); if( L.Count > 0 ) Ch[k].Add( L );
			}
			ApeSegment One = new ApeSegment { Name = "world", Skinned = x.F.Segments[0].Skinned, Unused = x.F.Segments[0].Unused }; ApeFile Out = ApeFile.Read( x.F.Write() ); Out.Segments.Clear(); Out.Segments.Add( One );
			int nWhole = 0, nPar = 0, nNoCorner = 0;
			foreach( string k in Kinds ) {
				// (each node with what must come before it; of those free the one of the volume gone on with, else the lowest volume's)
				Func<long, long> Node = i => { int p; return Key.TryGetValue( i, out p ) ? -1L - p : i; };
				var In = new Dictionary<long, int>(); var To = new Dictionary<long, HashSet<long>>(); var First = new Dictionary<long, int>(); var Pieces = new Dictionary<long, List<long>>(); int nAt = 0;
				foreach( var L in Ch[k] ) { long nLast = long.MinValue; foreach( long i in L ) { long n = Node( i ); if( !First.ContainsKey( n ) ) { First[n] = nAt++; In[n] = 0; To[n] = new HashSet<long>(); Pieces[n] = new List<long>(); } Pieces[n].Add( i ); if( nLast != long.MinValue && nLast != n && To[nLast].Add( n ) ) In[n]++; nLast = n; } }
				var Free = new SortedDictionary<int, long>(); foreach( var kv in In ) if( kv.Value == 0 ) Free[First[kv.Key]] = kv.Key;
				var Order = new List<long>(); var Done = new HashSet<long>();
				while( Order.Count < In.Count ) {
					long n;
					if( Free.Count == 0 ) { nCircles++; n = In.Where( q => !Done.Contains( q.Key ) ).OrderBy( q => q.Value ).ThenBy( q => First[q.Key] ).First().Key; } else { var f = Free.First(); n = f.Value; Free.Remove( f.Key ); }
					if( !Done.Add( n ) ) continue;
					Order.Add( n ); foreach( long t in To[n] ) if( --In[t] == 0 && !Done.Contains( t ) ) Free[First[t]] = t;
				}
				BinWriter Wm = new BinWriter(); MatOf[k].Write( Wm ); ApeMaterial M = ApeMaterial.Read( new ApeReader( Wm.ToArray() ) ); M.FirstIndex = (uint)One.Indices.Count; M.NumIndices = 0;
				foreach( long n in Order ) {
					ApeVert[] V = new ApeVert[3]; Func<long, int, ApeVert> Vx = ( i, c ) => { ApeSegment sg = x.F.Segments[(int)(i / 1000000000L)]; ApeMaterial a = sg.Materials[(int)(i / 1000000L % 1000)]; return sg.Verts[(int)sg.Indices[(int)a.FirstIndex + (int)(i % 1000000L) * 3 + c]]; };
					if( n >= 0 ) { for( int c = 0; c < 3; c++ ) V[c] = Vx( n, c ); nWhole++; }
					else {
						float[] q = Corner[(int)(-1L - n)]; nPar++;
						for( int c = 0; c < 3; c++ ) { double fBest = 0.01; foreach( long i in Pieces[n] ) for( int d = 0; d < 3; d++ ) { ApeVert v = Vx( i, d ); double f = Math.Abs( v.Pos.X - q[3 * c] ) + Math.Abs( v.Pos.Y - q[3 * c + 1] ) + Math.Abs( v.Pos.Z - q[3 * c + 2] ); if( f < fBest ) { fBest = f; V[c] = v; } } }
						if( V.Any( v => v == null ) ) { nNoCorner++; foreach( long i in Pieces[n] ) for( int c = 0; c < 3; c++ ) { One.Indices.Add( (uint)One.Verts.Count ); One.Verts.Add( _Vert( Vx( i, c ) ) ); M.NumIndices++; } continue; }
					}
					for( int c = 0; c < 3; c++ ) { One.Indices.Add( (uint)One.Verts.Count ); One.Verts.Add( _Vert( V[c] ) ); M.NumIndices++; }
				}
				One.Materials.Add( M );
			}
			Console.WriteLine( "{0}: {1} kinds, {2} triangles never cut, {3} whole again ({4} with a corner in no piece here left cut), {5} times no order all volumes share", sWorld, Kinds.Count, nWhole, nPar - nNoCorner, nNoCorner, nCircles );
			return Out;
		}

