exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
p='lmtools/JointOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
print(s.count('.Apart('))
ed(p,[
("			public int Apart( List<int> Ks ) {\n				if( Kin == null","""			public List<Unit> Alts;		// (the cut triangles' pieces as the clipper files them, where it is known: then an order is held to that, corners and all)
			public int Apart( List<int> Ks, List<int[]> Ps = null ) {
				if( Alts != null ) {
					if( Alts.Count == 0 ) return 0; if( m_At == null ) m_At = new int[L.In.Count]; for( int q = 0; q < Ks.Count; q++ ) m_At[Ks[q]] = q; int nNot = 0;
					foreach( Unit u in Alts ) {
						bool b = false;
						for( int c = 0; c < u.K.Count && !b; c++ ) { b = true; int nAt = m_At[u.K[c][0]]; for( int z = 0; z < u.K[c].Length && b; z++ ) { int k = u.K[c][z]; if( m_At[k] != nAt + z || (Ps != null && Ps[nAt + z][0] != L.In[k][u.R[c][z]]) ) b = false; } }
						if( !b ) nNot++;
					}
					return nNot;
				}
				if( Kin == null"""),
("if( a.Kin != null && a.Apart( K ) > a.Apart( a.K ) ) return false;","if( (a.Kin != null || a.Alts != null) && a.Apart( K, P ) > a.Apart( a.K, a.P ) ) return false;"),
("					if( a.Apart( O ) > a.Apart( a.K ) ) continue;\n					var Pn = O.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList();\n","					var Pn = O.Select( k => { int[] t = a.L.In[k]; return new[] { t[R[k]], t[(R[k] + 1) % 3], t[(R[k] + 2) % 3] }; } ).ToList();\n					if( a.Apart( O, Pn ) > a.Apart( a.K, a.P ) ) continue;\n"),
("				int nWas = 0, nIs = 0; _Kin( All, s_sParents, 3000, bSay, ref nWas, ref nIs );","				int nWas = 0, nIs = 0; if( s_bKin ) _Kin( All, s_sParents, 3000, bSay, ref nWas, ref nIs );\n				var ParA = _ParentOf( s_sParents, All ); var CuA = _Cuts( x, All, s_sParents, ParA, sWorld, false );\n				foreach( LJ a in All.Where( a => a.Strip && a.Right ) ) { s_Open = null; a.Alts = _Units( a, new Rule( a, a.L.In.ToArray() ), ParA, CuA ).Where( u => u.Par >= 0 ).ToList(); nIs += a.Apart( a.K, a.P ); nWas += a.Alts.Count; } s_Open = null;\n				Console.WriteLine( \"{0}: cut triangles in the stripped lists not as the clipper files them: {1} of {2}\", sWorld, nIs, nWas ); nWas = nIs;"),
("		static string s_sParents; static long s_nTie;","		static string s_sParents; static long s_nTie; static bool s_bKin = false;"),
])
s=open(p,encoding='utf-8',newline='').read()
