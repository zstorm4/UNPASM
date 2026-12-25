exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		// \"#! listorder\" lines (KindOrder.cs has them too)","""		// The pieces that were one triangle before pasm cut it at the cells (lmtools parents: <corners> TAB <mesh>.<compiled material>.<triangle> ...): the
		// clipper files a triangle's pieces in a volume one after the other, so in each list they stand together.  By list: the groups, by its triangles...
		static Dictionary<string, List<int[]>> _Parents( string sFile, List<LJ> All ) {
			var Out = new Dictionary<string, List<int[]>>(); var By = new Dictionary<string, List<LJ>>();
			foreach( LJ a in All ) { string k = a.L.M.Vol + "." + a.L.M.Compiled; List<LJ> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new List<LJ>(); h.Add( a ); }
			foreach( var h in By.Values ) h.Sort( ( p, q ) => int.Parse( p.Key.Substring( p.Key.LastIndexOf( '.' ) + 1 ) ).CompareTo( int.Parse( q.Key.Substring( q.Key.LastIndexOf( '.' ) + 1 ) ) ) );
			foreach( string l in File.ReadAllLines( sFile ) ) {
				var Of = new Dictionary<string, List<int>>();
				foreach( string s in l.Split( '\\t' )[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) {
					string[] p = s.Split( '.' ); int n = int.Parse( p[2] ); List<LJ> h; if( !By.TryGetValue( p[0] + "." + p[1], out h ) ) continue;
					foreach( LJ a in h ) { if( n < a.L.Want.Count ) { List<int> g; if( !Of.TryGetValue( a.Key, out g ) ) Of[a.Key] = g = new List<int>(); g.Add( n ); break; } n -= a.L.Want.Count; }
				}
				foreach( var kv in Of ) if( kv.Value.Count > 1 ) { List<int[]> L; if( !Out.TryGetValue( kv.Key, out L ) ) Out[kv.Key] = L = new List<int[]>(); L.Add( kv.Value.ToArray() ); }
			}
			return Out;
		}
		static void _ParentCheck( World x, string sFile, string sWorld, bool bSay ) {
			var All = _Work( x ); var Pa = _Parents( sFile, All ); int nFix = 0, nFixOk = 0, nStr = 0, nStrOk = 0, nLs = 0, nLsOk = 0;
			foreach( LJ a in All ) {
				List<int[]> G; if( !Pa.TryGetValue( a.Key, out G ) ) continue;
				s_Open = null; if( a.Strip && _Wrong( a, a.P, true ) != 0 ) continue;
				var At = new Dictionary<string, List<int>>(); for( int k = 0; k < a.P.Count; k++ ) { string q = Decompile._RotKey( a.P[k][0], a.P[k][1], a.P[k][2] ); List<int> h; if( !At.TryGetValue( q, out h ) ) At[q] = h = new List<int>(); h.Add( k ); }
				int nBad = 0;
				foreach( int[] g in G ) {
					var P = (a.Strip ? g.Select( n => { int[] t = a.L.Want[n]; return At[Decompile._RotKey( t[0], t[1], t[2] )][0]; } ) : g).OrderBy( n => n ).ToList(); bool b = P[P.Count - 1] - P[0] == P.Count - 1;
					if( a.Strip ) { nStr++; if( b ) nStrOk++; else nBad++; } else { nFix++; if( b ) nFixOk++; else if( bSay ) Console.WriteLine( "  {0} not together in a list as compiled: {1}", a.Key, string.Join( " ", P ) ); }
				}
				if( a.Strip ) { nLs++; if( nBad == 0 ) nLsOk++; else if( bSay ) Console.WriteLine( "  {0} ({1} triangles): {2} of {3} parents' pieces apart", a.Key, a.P.Count, nBad, G.Count ); }
			}
			Console.WriteLine( "{0}: parents' pieces together: {1} of {2} in lists not stripped, {3} of {4} in stripped ones ({5} of {6} such lists whole)", sWorld, nFixOk, nFix, nStrOk, nStr, nLsOk, nLs );
		}

		// \"#! listorder\" lines (KindOrder.cs has them too)"""),
('				if( Opt( "-lines" ) > 0 ) {\n','				if( Opt( "-parents" ) > 0 ) { _ParentCheck( x, asArgs[Opt( "-parents" ) + 1], sWorld, bAll ); return 0; }\n				if( Opt( "-lines" ) > 0 ) {\n'),
])
