p='lmtools/JointOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
# triangle-level for one kind as a function
a=s.index("		// The volumes' keys tell how far from the end the last triangle"); b=s.index("		// The world's source as the art had it: one segment")
s=s[:a]+'''		// The volumes' keys tell how far from the end the last triangle that touches each volume stands.  The last kinds and their triangles are put so, from
		// the end on: a kind only where the volumes that hold it and another let it, a triangle only where the volumes' orders do...
		class Tails {
			public World x; public Dictionary<string, ApeMaterial> MatOf; public Dictionary<string, List<long>> Orders; public Dictionary<string, Dictionary<long, HashSet<long>>> Tos; public Func<long, Vec3[]> At; public Dictionary<int, long> Far = new Dictionary<int, long>(); public long Max; public Touch Tch; public long Steps;
			Dictionary<string, Dictionary<long, HashSet<int>>> m_Hit = new Dictionary<string, Dictionary<long, HashSet<int>>>();
			// (the kind's order with its last ones as the keys ask, where it ends p0 before the end; null: none found)
			public List<long> Tail( string k, long p0, out int nDeep ) {
				List<long> O = Orders[k]; int N = O.Count; bool bTwo = MatOf[k].Layers[0].TwoSided != 0; int nNeed = (int)Math.Min( N, Max - p0 + 1 ); Dictionary<long, HashSet<int>> Hit; if( !m_Hit.TryGetValue( k, out Hit ) ) m_Hit[k] = Hit = O.ToDictionary( n => n, n => { Vec3[] q = At( n ); return Tch.Of( q[0], q[1], q[2] ); } );
				var From = O.ToDictionary( n => n, n => new List<long>() ); var Out = O.ToDictionary( n => n, n => 0 ); foreach( var kv in Tos[k] ) foreach( long t in kv.Value ) { From[t].Add( kv.Key ); Out[kv.Key]++; }
				Func<long, int, bool> Fits = ( n, j ) => { foreach( long p in bTwo ? new[] { p0 + j, p0 + N + j } : new[] { p0 + j } ) { foreach( int v in Hit[n] ) { long f; if( Far.TryGetValue( v, out f ) && f > p ) return false; } foreach( var kv in Far ) if( kv.Value == p && !Hit[n].Contains( kv.Key ) ) return false; } return true; };
				var PosR = new Dictionary<long, int>(); for( int i = 0; i < N; i++ ) PosR[O[i]] = N - 1 - i;
				var T = new List<long>(); var Placed = new HashSet<long>(); var Stack = new Stack<IEnumerator<long>>(); long nSteps = 0; nDeep = 0; var Free = new HashSet<long>( O.Where( n => Out[n] == 0 ) );
				Func<int, IEnumerator<long>> Cands = j => Free.Where( n => Fits( n, j ) ).OrderBy( n => Hit[n].Count( v => Far.ContainsKey( v ) && Far[v] >= p0 + j ) > 0 ? 0 : 1 ).ThenBy( n => PosR[n] ).ToList().GetEnumerator();
				Stack.Push( Cands( 0 ) );
				while( Stack.Count > 0 && T.Count < nNeed && nSteps++ < 60000 ) {
					var c = Stack.Peek();
					if( c.MoveNext() ) { long n = c.Current; T.Add( n ); Placed.Add( n ); Free.Remove( n ); foreach( long f in From[n] ) if( --Out[f] == 0 ) Free.Add( f ); nDeep = Math.Max( nDeep, T.Count ); if( T.Count < nNeed ) Stack.Push( Cands( T.Count ) ); continue; }
					Stack.Pop(); if( T.Count > 0 ) { long n = T[T.Count - 1]; T.RemoveAt( T.Count - 1 ); Placed.Remove( n ); foreach( long f in From[n] ) if( Out[f]++ == 0 ) Free.Remove( f ); Free.Add( n ); }
				}
				Steps += nSteps; if( T.Count < nNeed ) return null; var L = O.Where( n => !Placed.Contains( n ) ).ToList(); T.Reverse(); L.AddRange( T ); return L;
			}
			// (After: what must stand before each kind; Soft: what an undrawn kind's place is only guessed from)
			public Dictionary<string, HashSet<string>> After = new Dictionary<string, HashSet<string>>(), Soft = new Dictionary<string, HashSet<string>>();
			public int Deep; public List<string> DeepAt = new List<string>();
			public bool Find( List<string> Left, List<string> Got, Dictionary<string, List<long>> New, long p0, int nSoft ) {
				if( p0 > Max ) return true; if( Steps > 6000000 ) return false;
				foreach( string k in Left.AsEnumerable().Reverse().ToList() ) {
					if( Left.Any( q => q != k && After[q].Contains( k ) ) ) continue; int nBreak = Left.Count( q => q != k && Soft[q].Contains( k ) ); if( nBreak > nSoft ) continue;
					int nDeep; List<long> L = Orders[k].Count == 0 ? Orders[k] : Tail( k, p0, out nDeep ); if( L == null ) continue;
					var Left2 = Left.Where( q => q != k ).ToList(); Got.Insert( 0, k ); New[k] = L; if( Got.Count > Deep ) { Deep = Got.Count; DeepAt = Got.ToList(); }
					if( Find( Left2, Got, New, p0 + L.Count * (MatOf[k].Layers[0].TwoSided != 0 ? 2 : 1), nSoft - nBreak ) ) return true;
					Got.RemoveAt( 0 ); New.Remove( k );
				}
				return false;
			}
		}
'''+s[b:]
a=s.index("				var Was = Kinds.ToList(); bool bGood = false; var OWas"); b=s.index("				if( !bGood ) { Kinds = Was;")
b2=s.index("\n",b)+1
s=s[:a]+'''				var V = x.W.Volumes.Where( v => v.Key != 0 ).ToList();
				if( V.Count > 0 ) {
					var Tl = new Tails { x = x, MatOf = MatOf, Orders = Orders, Tos = Tos, At = At, Tch = new Touch( x.W, x.M.Read( x.M.Find( sWorld + ".wld" ) ) ) }; long nTop = V.Max( v => (long)v.Key ); foreach( var v in V ) Tl.Far[v.ID] = nTop - (long)v.Key; Tl.Max = Tl.Far.Values.Max();
					foreach( string k in Kinds ) { Tl.After[k] = new HashSet<string>(); Tl.Soft[k] = new HashSet<string>(); }
					// (pasm links opaque kinds before translucent ones, a higher order number first; in each group as they were made)
					Func<string, long> Grp = k => (KindOrder.IsTranslucent( MatOf[k] ) ? 1L << 40 : 0) - MatOf[k].Commands.OrderNum; Func<string, bool> Und = k => ((MatOf[k].Flags | MatOf[k].Commands.Flags) & 1u) != 0;
					foreach( string k in Kinds ) foreach( string q in Kinds ) if( Grp( q ) < Grp( k ) ) Tl.After[k].Add( q );
					var Kong = KindOrder.KongOrder( x.F ); foreach( ApeSegment sg in x.F.Segments ) { if( sg.Name == "kinds" ) continue; var L = Kong[sg].Select( m => KindOrder.FullKey( m ) ).ToList(); for( int i = 0; i < L.Count; i++ ) for( int j = 0; j < i; j++ ) if( L[i] != L[j] ) (Und( L[i] ) != Und( L[j] ) ? Tl.Soft : Tl.After)[L[i]].Add( L[j] ); }
					var Lk = new List<ApeMaterial>(); foreach( string k in Kinds ) KindOrder.LinkIn( Lk, MatOf[k] ); var NameOf = Kinds.ToDictionary( k => MatOf[k], k => k ); var Linked = Lk.Select( m => NameOf[m] ).ToList(); bool bGood = false;
					for( int nSoft = 0; nSoft <= 6 && !bGood; nSoft += 2 ) {
						var Got = new List<string>(); var New = new Dictionary<string, List<long>>(); Tl.Steps = 0; bGood = Tl.Find( Linked, Got, New, 0, nSoft ); if( !bGood ) continue;
						foreach( var kv in New ) Orders[kv.Key] = kv.Value; Kinds = Linked.Where( k => !Got.Contains( k ) ).Concat( Got ).ToList();
						Console.WriteLine( "{0}: the volumes' keys: the last {1} triangles in their order, over the last {2} kinds ({3} guesses at undrawn kinds' places given up)", sWorld, Tl.Max + 1, Got.Count, nSoft );
					}
					if( !bGood ) Console.WriteLine( "{0}: the volumes' keys: no order found for the last {1} triangles; {2} kinds deep", sWorld, Tl.Max + 1, Tl.Deep );
				}
'''+s[b2:]
open(p,'w',encoding='utf-8',newline='').write(s)
