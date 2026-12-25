p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
# 1. a drawn change, runs too
s=s.replace("""		static bool s_bOnlyNets;
""","""		static bool s_bOnlyNets;
		public static int ChainRuns = 5;				// (of so many changes drawn one moves a run of faces, 2 to 12 of them; 0: none.  gowr_rockb: six faces of a run stand 19 places apart in its sisters' orders)
		// A change drawn at random made to an, into a2: a triangle turned, two swapped, one moved, or a run moved; false: none, else the stretch it touches...
		static bool _DrawChange( Random Rng, int[] an, int[] a2, out int nLo, out int nHi ) {
			int N = an.Length, a = Rng.Next( N );
			nLo = nHi = a;
			if( ChainRuns > 0 && Rng.Next( ChainRuns ) == 0 ) {
				int nLen = 2 + Rng.Next( 11 );
				if( a + nLen > N ) return false;
				int b2 = Math.Max( 0, Math.Min( N - nLen, a + Rng.Next( 101 ) - 50 ) );
				if( b2 == a ) return false;
				Array.Copy( an, a2, N );
				if( b2 > a ) Array.Copy( an, a + nLen, a2, a, b2 - a ); else Array.Copy( an, b2, a2, b2 + nLen, a - b2 );
				Array.Copy( an, a, a2, b2, nLen );
				nLo = Math.Min( a, b2 ); nHi = Math.Max( a, b2 ) + nLen - 1;
				return true;
			}
			int nKind = Rng.Next( 5 ), b = nKind == 0 ? a : a + (Rng.Next( 2 ) == 0 ? -1 : 1) * (1 + Rng.Next( nKind == 1 ? 8 : 40 ));
			if( b < 0 || b >= N ) return false;
			_Chg g = nKind == 0 ? new _Chg { Kind = 2, A = a, B = 1 + Rng.Next( 2 ) } : new _Chg { Kind = nKind == 1 ? 0 : 1, A = a, B = b };
			Array.Copy( an, a2, N );
			_Apply( a2, g );
			nLo = Math.Min( a, b ); nHi = Math.Max( a, b );
			return true;
		}
""",1)
import re
lines=s.split("\n"); out=[]; i=0; n=0
while i<len(lines):
	L=lines[i]
	if "int a = Rng.Next( N ), nKind = Rng.Next( 5 ), b = nKind == 0 ? a : a +" in L and "static" not in L:
		t=L[:len(L)-len(L.lstrip())]
		assert "_Apply( a2, g );" in lines[i+4],lines[i+4]
		out+= [t+"int nLo, nHi;",t+"if( !_DrawChange( Rng, an, a2, out nLo, out nHi ) ) continue;"]; i+=5; n+=1
		while i<len(lines) and "NewNet" not in lines[i] and "nBest = nNow; Array.Copy" not in lines[i] and "nTook++" not in lines[i]:
			out.append(lines[i].replace("g.Lo","nLo").replace("g.Hi","nHi")); i+=1
		continue
	out.append(L); i+=1
s="\n".join(out); print(n)
open(p,'w',encoding='utf-8',newline='').write(s)
