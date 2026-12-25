p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
	global s
	assert s.count(a)==n,(s.count(a),a[:90]); s=s.replace(a,b)
r("Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, long nMax, int nSeed, out string sSay ) {\n			sSay = \"\"; var Rng","Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Dictionary<int, Cut3> CuB, long nMax, int nSeed, out string sSay ) {\n			sSay = \"\"; var Rng")
r("var U = new List<List<Tuple<int, int>[]>>();","var U = new List<List<Tuple<int, int>[][]>>();")
a=s.index("			for( int i = 0; i < nTris; i++ ) {\n				if( Done[i] ) continue; int p; Cut3 c; var O"); b=s.index("			int nU = U.Count; int[] NF",a)
s=s[:a]+'''			Func<Tuple<int, int>, bool, bool> Held = ( t, bB ) => { var f = bB ? BackAt[t.Item1] : FrontAt[t.Item1]; int n = Q[f.Item1].Ru.Fix[f.Item2]; return n < 0 || n == t.Item2; };
			for( int i = 0; i < nTris; i++ ) {
				if( Done[i] ) continue; int p; Cut3 c, cb; var O = new List<Tuple<int, int>[][]>(); string sWhy = "";
				if( Par.TryGetValue( nFirst + i, out p ) && Cu.TryGetValue( p, out c ) && CuB.TryGetValue( p, out cb ) ) {
					// (a cut one: pasm cuts its back by itself, begun at the corner after)
					for( int r = 0; r < 3; r++ ) { int rb = (3 - r) % 3; if( c.I[r] == null || cb.I[rb] == null ) continue; var L = c.I[r].Zip( c.R[r], ( j, t ) => Tuple.Create( j - nFirst, t ) ).Where( t => t.Item1 >= 0 && t.Item1 < nTris ).ToArray(); var B = cb.I[rb].Zip( cb.R[rb], ( j, t ) => Tuple.Create( j - nFirst - nTris, t ) ).Where( t => t.Item1 >= 0 && t.Item1 < nTris ).ToArray(); if( L.All( t => Held( t, false ) ) && B.All( t => Held( t, true ) ) ) O.Add( new[] { L, B } ); }
					if( O.Count > 0 && O.All( q => q[0].Any( t => t.Item1 == i ) && q[0].Select( t => t.Item1 ).OrderBy( t => t ).SequenceEqual( q[1].Select( t => t.Item1 ).OrderBy( t => t ) ) ) ) { foreach( var t in O[0][0] ) Done[t.Item1] = true; U.Add( O ); UPar.Add( p ); continue; } sWhy = " (of parent " + p + ")"; O.Clear();
				}
				for( int r = 0; r < 3; r++ ) if( Fixed( i, r ) ) O.Add( new[] { new[] { Tuple.Create( i, r ) }, new[] { Tuple.Create( i, BackR[i, r] ) } } ); if( O.Count == 0 ) { sSay = "a triangle with no first corner for both sides: " + i + sWhy; return false; } Done[i] = true; U.Add( O ); UPar.Add( -1 );
			}
'''+s[b:]
a=s.index("				var S = U[u][o]; int[] F2 = (int[])NF.Clone()"); b=s.index("				NF = F2; NB = B2; return true;",a)
s=s[:a]+'''				int[] F2 = (int[])NF.Clone(), B2 = (int[])NB.Clone(); bool b = true; var Put = new List<Tuple<int, int>>();
				for( int s = 0; s < 2 && b; s++ ) foreach( var t in U[u][o][s] ) {
					var f = s == 0 ? FrontAt[t.Item1] : BackAt[t.Item1]; Two2 q = Q[f.Item1]; int k = f.Item2; int[] N2 = s == 0 ? F2 : B2; if( q.Pred[k] >= 0 && !In[f.Item1][q.Pred[k]] ) { b = false; break; }
					for( int e = 0; e < 3; e++ ) { int v = q.Ru.V[k][(t.Item2 + e) % 3]; if( v > N2[f.Item1] ) b = false; else if( v == N2[f.Item1] ) N2[f.Item1]++; } if( !b ) break; In[f.Item1][k] = true; Put.Add( f );
				}
				if( !b ) { foreach( var f in Put ) In[f.Item1][f.Item2] = false; return false; }
'''+s[b:]
r("foreach( int u in O ) foreach( var t in U[u][C[u]] ) { var f = s == 0 ? FrontAt[t.Item1] : BackAt[t.Item1]; if( f.Item1 != l ) continue; int r = s == 0 ? t.Item2 : BackR[t.Item1, t.Item2];","foreach( int u in O ) foreach( var t in U[u][C[u]][s] ) { var f = s == 0 ? FrontAt[t.Item1] : BackAt[t.Item1]; if( f.Item1 != l ) continue; int r = t.Item2;")
r("foreach( var t in U[u][0] ) UnitOf[t.Item1] = u;","foreach( var t in U[u][0][0] ) UnitOf[t.Item1] = u;")
r("var t = U[u][0][0]; var f = FrontAt[t.Item1]; var g","var t = U[u][0][0][0]; var f = FrontAt[t.Item1]; var g")
r("var Cu = _Cuts( x, All, sFile, Par, sWorld, false );\n			foreach( var g in All.Where( a => a.Two )","var Cu = _Cuts( x, All, sFile, Par, sWorld, false ); var ParB = _ParentOf( sFile + \".backs\", All ); var CuB = _Cuts( x, All, sFile + \".backs\", ParB, sWorld, false );\n			foreach( var g in All.Where( a => a.Two )")
r("_SolveTwo( x, Mine, i0, nTris, Par, Cu, nRuns, nTris, out sSay );","_SolveTwo( x, Mine, i0, nTris, Par, Cu, CuB, nRuns, nTris, out sSay );")
r("			var Out = new List<string>(); var Had = new HashSet<string>(); int nTurned = 0","			var BackOf = Front.ToDictionary( kv => kv.Value, kv => kv.Key ); Func<string, string> Mir = c => { string[] q = c.Split( ' ' ); return string.Join( \" \", new[] { q[3], q[4], q[5], q[0], q[1], q[2], q[6], q[7], q[8] } ); }; var OutB = new List<string>();\n			var Out = new List<string>(); var Had = new HashSet<string>(); int nTurned = 0")
r("{ nTwice++; continue; } Out.Add( sL );","{ nTwice++; continue; } Out.Add( sL ); OutB.Add( Mir( sL.Split( '\\t' )[0] ) + \"\\t\" + (I.All( i => i >= 0 && BackOf.ContainsKey( i ) && NameOf.ContainsKey( BackOf[i] ) ) ? string.Join( \" \", I.Select( i => NameOf[BackOf[i]] ) ) : \"\") );")
r("			File.WriteAllLines( sOut, Out ); Console.WriteLine( \"{0}: {1} parents by","			File.WriteAllLines( sOut + \".backs\", OutB ); File.WriteAllLines( sOut, Out ); Console.WriteLine( \"{0}: {1} parents by")
open(p,'w',encoding='utf-8',newline='').write(s)
