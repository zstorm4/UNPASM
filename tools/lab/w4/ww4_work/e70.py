exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
s=open('core/KindOrder.cs',encoding='utf-8',newline='').read(); nl='\r\n' if '\r\n' in s else '\n'
a=s.index("			foreach( var g in Materials( f, w ).GroupBy( a => a.Vol ) ) {",s.index("		public static string Undrawn( ApeFile f, XbWorld w ) {")); b=s.index("					// (first the order there is, then a search",a)
body=s[a:b].replace("nGroups++;","").replace("nUnfound++;","").replace("nLeft++;","")
new='''		// The undrawn materials' triangles with what their volumes ask of their order, for a search that has more to ask: V, each one's collision corners in the
		// source's turn; Known, the vertices that were in before; Own, those it brings in, in their order...
		public class UnList { public Mat A; public List<int> N = new List<int>(); public List<int[]> V = new List<int[]>(); public List<long> Packet = new List<long>(); public List<int> Order = new List<int>(); public HashSet<int> Known; public int[] Own; }
		public static List<UnList> UndrawnLists( ApeFile f, XbWorld w ) {
			var Out = new List<UnList>();
'''.replace('\n',nl)+body+'''					Out.Add( new UnList { A = a, N = U.Select( x => x.N ).ToList(), V = U.Select( x => x.V ).ToList(), Packet = U.Select( x => x.Packet ).ToList(), Order = U.Select( x => x.T.Order ).ToList(), Known = Known, Own = Own } );
				}
			}
			return Out;
		}
'''.replace('\n',nl)
i=s.index("		public static string Undrawn( ApeFile f, XbWorld w ) {")
s=s[:i]+new+s[i:]
open('core/KindOrder.cs','w',encoding='utf-8',newline='').write(s)
ed('lmtools/JointOrder.cs',[
("			public List<long> Tail( string k, long p0, out int nDeep ) {\n","""			// (an undrawn kind: no list or chart holds it, only its vertices' numbers and its collision packets in each volume; every triangle no later than the
			// keys of the volumes it touches allow, and at each key's own place one that touches all the volumes that have it)
			public Dictionary<string, List<KindOrder.UnList>> Un = new Dictionary<string, List<KindOrder.UnList>>(); public Func<KindOrder.UnList, int, long> NodeOf;
			List<long> _Undrawn( string k, long p0, out int nDeep ) {
				nDeep = 0; List<KindOrder.UnList> Us = Un[k]; List<long> O = Orders[k]; int N = O.Count; Dictionary<long, HashSet<int>> Hit = m_Hit[k]; var Rng = new Random( 9 );
				var Pcs = O.ToDictionary( n => n, n => new List<Tuple<int, int>>() ); for( int u = 0; u < Us.Count; u++ ) for( int z = 0; z < Us[u].N.Count; z++ ) { List<Tuple<int, int>> l; if( !Pcs.TryGetValue( NodeOf( Us[u], Us[u].N[z] ), out l ) ) return null; l.Add( Tuple.Create( u, z ) ); }
				var Pred = new Dictionary<Tuple<int, int>, List<int>>(); for( int u = 0; u < Us.Count; u++ ) for( int z = 0; z < Us[u].N.Count; z++ ) Pred[Tuple.Create( u, z )] = Enumerable.Range( 0, Us[u].N.Count ).Where( y => Us[u].Packet[y] == Us[u].Packet[z] && Us[u].Order[y] < Us[u].Order[z] ).ToList();
				// (the latest place of each, counted from the front)
				Func<long, long> Due = n => { long m = 0; foreach( int v in Hit[n] ) { long f; if( Far.TryGetValue( v, out f ) ) m = Math.Max( m, f ); } return N - 1 - Math.Max( 0, m - p0 ); }; var DueOf = O.ToDictionary( n => n, Due );
				var Must = new Dictionary<int, List<int>>(); foreach( var kv in Far ) if( kv.Value >= p0 && kv.Value < p0 + N ) { int nAt = (int)(N - 1 - (kv.Value - p0)); List<int> l; if( !Must.TryGetValue( nAt, out l ) ) Must[nAt] = l = new List<int>(); l.Add( kv.Key ); }
				var PosR = new Dictionary<long, int>(); for( int i = 0; i < N; i++ ) PosR[O[i]] = i;
				for( int nTry = 0; nTry < 400; nTry++ ) {
					int[] anNext = new int[Us.Count]; var In = Us.Select( u => new HashSet<int>() ).ToArray(); var Done = Us.Select( u => new bool[u.N.Count] ).ToArray(); var Left = O.OrderBy( n => DueOf[n] ).ThenBy( n => nTry == 0 ? PosR[n] : Rng.Next() ).ToList(); var Out = new List<long>();
					// (does it come next in every volume it is in; bPut: and is put)
					Func<long, bool, bool> Can = ( n, bPut ) => {
						foreach( var g in Pcs[n].GroupBy( q => q.Item1 ) ) {
							int u = g.Key, nN = anNext[u]; KindOrder.UnList U = Us[u]; var New = new HashSet<int>(); var Mine = new HashSet<int>();
							foreach( var q in g ) { foreach( int y in Pred[q] ) if( !Done[u][y] && !Mine.Contains( y ) ) return false; int[] v = U.V[q.Item2]; for( int c = 0; c < 3; c++ ) { int i = v[c]; if( U.Known.Contains( i ) || In[u].Contains( i ) || New.Contains( i ) ) continue; if( nN >= U.Own.Length || U.Own[nN] != i ) return false; nN++; New.Add( i ); } Mine.Add( q.Item2 ); }
							if( bPut ) { anNext[u] = nN; In[u].UnionWith( New ); foreach( int y in Mine ) Done[u][y] = true; }
						}
						return true;
					};
					while( Left.Count > 0 ) {
						int nAt = Out.Count, nPick = -1; List<int> M; bool bMust = Must.TryGetValue( nAt, out M );
						// (one that alone can stand at the next key's place is kept back for it)
						int nKey = Must.Keys.Where( q => q >= nAt ).DefaultIfEmpty( -1 ).Min(); long nKept = 0; bool bKept = false; if( !bMust && nKey >= 0 ) { var F = Left.Where( n => Must[nKey].All( v => Hit[n].Contains( v ) ) && DueOf[n] == nKey ).ToList(); if( F.Count == 1 ) { nKept = F[0]; bKept = true; } }
						for( int z = 0; z < Left.Count; z++ ) { long n = Left[z]; if( DueOf[n] < nAt || (bKept && n == nKept) || (bMust && !M.All( v => Hit[n].Contains( v ) )) ) { if( DueOf[n] < nAt ) break; continue; } if( Can( n, false ) ) { nPick = z; break; } }
						if( nPick < 0 || DueOf[Left[0]] < nAt ) break;
						Can( Left[nPick], true ); Out.Add( Left[nPick] ); Left.RemoveAt( nPick );
					}
					nDeep = Math.Max( nDeep, Out.Count ); Steps += 200; if( Left.Count == 0 ) return Out;
				}
				return null;
			}
			public List<long> Tail( string k, long p0, out int nDeep ) {
"""),
("				var From = O.ToDictionary( n => n, n => new List<long>() ); var Out = O.ToDictionary( n => n, n => 0 ); foreach( var kv in Tos[k] ) foreach( long t in kv.Value ) { From[t].Add( kv.Key ); Out[kv.Key]++; }\n				Func<long, int, bool> Fits","				if( Un.ContainsKey( k ) && !bTwo ) { int nU; List<long> Lu = _Undrawn( k, p0, out nU ); nDeep = nU; if( Lu != null ) return Lu; }\n				var From = O.ToDictionary( n => n, n => new List<long>() ); var Out = O.ToDictionary( n => n, n => 0 ); foreach( var kv in Tos[k] ) foreach( long t in kv.Value ) { From[t].Add( kv.Key ); Out[kv.Key]++; }\n				Func<long, int, bool> Fits"),
("					foreach( string k in Kinds ) { Tl.After[k] = new HashSet<string>();","					foreach( var g in KindOrder.UndrawnLists( x.F, x.W ).GroupBy( u => KindOrder.FullKey( u.A.M ) ) ) if( MatOf.ContainsKey( g.Key ) ) Tl.Un[g.Key] = g.ToList();\n					Tl.NodeOf = ( u, n ) => { long i = x.F.Segments.IndexOf( u.A.Sg ) * 1000000000L + u.A.Idx * 1000000L + n; int p; return Key.TryGetValue( i, out p ) ? -1L - p : i; };\n					foreach( string k in Kinds ) { Tl.After[k] = new HashSet<string>();"),
])
