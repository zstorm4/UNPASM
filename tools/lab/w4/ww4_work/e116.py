p='core/KindOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
	global s
	assert s.count(a)==n,(s.count(a),a[:90]); s=s.replace(a,b)
r("""						h.RemoveAt( nAt );
					}
				}
			}
			return Out;
		}
		// (copies of a triangle""","""						h.RemoveAt( nAt );
					}
				}
				// (a two-sided triangle cut at a cell: its back is cut by itself and can fall into another fan.  The backs still without a compiled triangle take
				// those still without a source one, the nearest first)
				if( g.Any( a => a.M.Layers[0].TwoSided != 0 ) && Of.Values.Any( h => h.Count > 0 ) ) {
					var In = new HashSet<string>(); foreach( ListIn l in Out.Where( l => l.Mesh == Mesh && g.Contains( l.M ) ) ) for( int k = 0; k < l.In.Count; k++ ) if( l.Back[k] ) In.Add( l.FromM[k].Seg + "/" + l.FromM[k].Idx + "/" + l.From[k] );
					foreach( Mat a in g.Where( a => a.M.Layers[0].TwoSided != 0 ) ) for( int n = 0; n < a.M.NumIndices / 3; n++ ) {
						if( In.Contains( a.Seg + "/" + a.Idx + "/" + n ) ) continue; var Free = Of.Values.SelectMany( h => h ).ToList(); if( Free.Count == 0 ) break;
						Vec3[] v = Enumerable.Range( 0, 3 ).Select( k => a.Sg.Verts[(int)a.Sg.Indices[(int)a.M.FirstIndex + n * 3 + k]].Pos ).ToArray(); Func<Vec3, Vec3, double> D = ( p, q ) => Math.Abs( (double)p.X - q.X ) + Math.Abs( (double)p.Y - q.Y ) + Math.Abs( (double)p.Z - q.Z );
						var b = Free.OrderBy( q => q.Item2.Sum( i => v.Min( p => D( p, Mesh.GetVertex( q.Item1.C.VB, i ).Pos ) ) ) ).First(); if( b.Item2.Count( i => v.Any( p => D( p, Mesh.GetVertex( b.Item1.C.VB, i ).Pos ) < 0.01 ) ) < 2 ) continue;
						b.Item1.In.Add( (int[])b.Item2.Clone() ); b.Item1.From.Add( n ); b.Item1.FromM.Add( a ); b.Item1.Back.Add( true ); foreach( var h in Of.Values ) h.Remove( b );
					}
				}
			}
			return Out;
		}
		// (copies of a triangle""")
r("			int nAll = 0, nTurned = 0, nMats = 0; var No = new List<string>(); var Many = new List<string>();\n","""			int nAll = 0, nTurned = 0, nMats = 0; var No = new List<string>(); var Many = new List<string>();
			// (a two-sided material the decompile took for one of one side, because a cut triangle's back lies in another fan: nearly every triangle has its back)
			foreach( var g in Lists( f, w ).Where( q => q.M.M.Layers[0].TwoSided == 0 ).GroupBy( q => q.M.Vol + "." + q.M.Compiled ).ToList() ) {
				var Ls = g.ToList(); int n2 = Ls.Sum( l => l.Want.Count ); if( n2 % 2 != 0 || n2 < 20 || Ls.Count > 2 || Ls.Any( l => l.C.Strips.Count > 0 || l.In.Count != l.Want.Count ) || Ls.SelectMany( l => l.FromM ).Distinct().Count() != 1 ) continue;
				Func<ListIn, int[], bool, string> Key = ( l, t, b ) => { Vec3[] q = t.Select( i => l.Mesh.GetVertex( l.C.VB, i ).Pos ).ToArray(); return b ? _Wound( q[1], q[0], q[2] ) : _Wound( q[0], q[1], q[2] ); }; var Has = new HashSet<string>( Ls.SelectMany( l => l.Want.Select( t => Key( l, t, false ) ) ) );
				if( Ls.Sum( l => l.Want.Count( t => Has.Contains( Key( l, t, true ) ) ) ) < 0.9 * n2 ) continue; int nT = n2 / 2, nBest = -1, nLeast = int.MaxValue;
				for( int s0 = 0; s0 <= Math.Min( nT, Ls[0].Want.Count ); s0++ ) { int s1 = nT - s0; if( s1 > (Ls.Count > 1 ? Ls[1].Want.Count : 0) ) continue; var F = new HashSet<string>( Ls[0].Want.Take( s0 ).Select( t => Key( Ls[0], t, false ) ) ); if( Ls.Count > 1 ) F.UnionWith( Ls[1].Want.Take( s1 ).Select( t => Key( Ls[1], t, false ) ) ); int nTwice = Ls[0].Want.Take( s0 ).Count( t => F.Contains( Key( Ls[0], t, true ) ) ) + (Ls.Count > 1 ? Ls[1].Want.Take( s1 ).Count( t => F.Contains( Key( Ls[1], t, true ) ) ) : 0); if( nTwice < nLeast || (nTwice == nLeast && Math.Abs( s0 - nT / 2 ) < Math.Abs( nBest - nT / 2 )) ) { nLeast = nTwice; nBest = s0; } }
				if( nLeast > 0 ) { No.Add( g.Key + " two-sided unseen, no cut" ); continue; }
				Mat a = Ls[0].FromM[0]; var Keep = new HashSet<int>(); for( int l = 0; l < Ls.Count; l++ ) { var At = new Dictionary<string, Queue<int>>(); for( int k = 0; k < Ls[l].In.Count; k++ ) { string q = Decompile._RotKey( Ls[l].In[k][0], Ls[l].In[k][1], Ls[l].In[k][2] ); Queue<int> z; if( !At.TryGetValue( q, out z ) ) At[q] = z = new Queue<int>(); z.Enqueue( Ls[l].From[k] ); } foreach( int[] t in Ls[l].Want.Take( l == 0 ? nBest : nT - nBest ) ) Keep.Add( At[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue() ); }
				uint[] Was = a.Sg.Indices.GetRange( (int)a.M.FirstIndex, (int)a.M.NumIndices ).ToArray(); int nAt = 0; for( int n = 0; n < Was.Length / 3; n++ ) if( Keep.Contains( n ) ) { for( int c = 0; c < 3; c++ ) a.Sg.Indices[(int)a.M.FirstIndex + nAt * 3 + c] = Was[n * 3 + c]; nAt++; } a.M.NumIndices = (uint)(nAt * 3); for( int l = 0; l < a.M.Layers.Count; l++ ) if( l < Math.Max( 1, (int)a.M.LayersUsed ) ) a.M.Layers[l].TwoSided = 1;
				string sK = FullKey( a.M ); Many.Add( string.Format( "{0} {1}: two-sided, unseen before ({2}+{3} fronts){4}", g.Key, a.M.Layers[0].Texnames[0], nBest, nT - nBest, f.Segments.Any( q => q.Materials.Any( m => m != a.M && FullKey( m ) == sK ) ) ? "" : ", of a kind of its own" ) );
			}
""")
open(p,'w',encoding='utf-8',newline='').write(s)
