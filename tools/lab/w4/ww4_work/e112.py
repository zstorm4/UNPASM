p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
	global s
	assert s.count(a)==n,(s.count(a),a[:90]); s=s.replace(a,b)
r("Dictionary<string, List<Alt>> Alts, Dictionary<int, int> Par, Dictionary<int, int> OffOf, Random Rng, string sWorld, bool bSay ) {\n			var Kong","Dictionary<string, List<Alt>> Alts, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Dictionary<int, int> OffOf, Random Rng, string sWorld, bool bSay ) {\n			var Kong")
i=s.index("_Segs( x, All,"); j=s.index(")",i); print(s[i:j+1])
s=s[:i]+s[i:j+1].replace("Par,","Par, Cu,")+s[j+1:]
r("				for( int i = 0; i < Seq.Count; i++ ) if( AltsOf[i] != null && MatOf[i].Mine.Count > 1 && !MatOf[i].Two ) {","""				for( int i = 0; i < Seq.Count; i++ ) if( AltsOf[i] != null && AltsOf[i].Count == 1 && !MatOf[i].Two ) { var More = _Others( MatOf[i], AltsOf[i][0], Par, Cu, Lk, OffOf, 40, Rng ); AltsOf[i] = AltsOf[i].Concat( More ).ToList(); foreach( Alt q in More ) Seq[i].Add( _AltCorners( x, MatOf[i], q ) ); }
				for( int i = 0; i < Seq.Count; i++ ) if( AltsOf[i] != null && MatOf[i].Mine.Count > 1 && !MatOf[i].Two ) {""")
r("		static List<Alt> _Mixes(","""		// (a material whose own average tells nothing, pasm having kept its box's centre: other orders its lists may have, the cut triangles' own kept)
		static List<Alt> _Others( Mat m, Alt A0, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Links Lk, Dictionary<int, int> OffOf, int nMost, Random Rng ) {
			var Out = new List<Alt>(); var Free = m.Mine.Where( a => a.Strip && a.Right ).ToList(); if( Free.Count == 0 ) return Out; bool bBox; if( _SumOff( Free[0].L.Mesh, Free[0].L.Mesh.Materials[Free[0].L.M.Compiled], c => { LJ q = m.Mine.FirstOrDefault( l => l.L.C == c ); return q == null ? null : q.P; }, out bBox ) != 0 || !bBox ) return Out;
			int nF = m.Forced, nB = m.BackForced; Page E = m.End; var H = m.Hot; int[] Pr = m.Prio; var Had = new HashSet<string>(); Func<List<int>, List<int>> Cut = M => M.Where( n => Par.ContainsKey( m.First + n ) ).ToList(); List<int> C0 = Cut( A0.M[m] );
			for( int nTry = 0; nTry < nMost * 3 && Out.Count < nMost; nTry++ ) {
				foreach( var kv in A0.L ) if( m.Mine.Contains( kv.Key ) ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } m.M = A0.M[m]; bool b = true;
				foreach( LJ a in Free ) {
					if( Free.Count > 1 && Rng.Next( 3 ) == 0 ) continue; int[] At = new int[a.K.Count], Nr = new int[a.K.Count]; int nBy = 4 << Rng.Next( 6 ); for( int z = 0; z < a.K.Count; z++ ) { At[a.K[z]] = z; Nr[a.K[z]] = z * 4 + Rng.Next( nBy ); }
					string s2; s_Open = null; List<int[]> P = _SolveUnits( a, Par, Cu, 100, Rng.Next(), out s2, k => Nr[k], k => a.T[k] >= 0 && Par.ContainsKey( a.T[k] ) ? At[k] : -1 ); s_Open = null; if( P == null ) { b = false; break; } _Take( a, P );
				}
				if( !b ) continue; m.Prio = Pr; m.Forced = nF; m.BackForced = nB; if( !m.Run() || m.Forced + m.BackForced > nF + nB || !Cut( m.M ).SequenceEqual( C0 ) ) continue; Alt N = _AltOf( m.Mine, new List<Mat> { m } );
				if( !Had.Add( string.Join( ",", m.M ) + "/" + string.Join( ",", m.Mine.SelectMany( a => a.P ).Select( t => t[0] ) ) ) ) continue; Lk.Put( m ); if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) continue; Out.Add( N );
			}
			foreach( var kv in A0.L ) if( m.Mine.Contains( kv.Key ) ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } m.M = A0.M[m]; m.Forced = nF; m.BackForced = nB; m.End = E; m.Hot = H; m.Prio = Pr; Lk.Put( m ); return Out;
		}
		static List<Alt> _Mixes(""")
open(p,'w',encoding='utf-8',newline='').write(s)
