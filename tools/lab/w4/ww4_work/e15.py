p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("				double fT = 1.5; long nSince","				// (the faces on an edge of each: where the compiled list and the order's part, the face wanted there and those about it are moved most)\n				if( Nb == null ) Nb = Enumerable.Range( 0, N ).Select( i => Enumerable.Range( 0, N ).Where( j => j != i && F[i].Count( v => F[j].Contains( v ) ) >= 2 ).Concat( new[] { i } ).ToArray() ).ToArray();\n				double fT = 1.5; long nSince")
rep("					int nKind = Rng.Next( 10 );\n","""					int nKind = Rng.Next( 10 ), nHot = -1;
					if( Rng.Next( 10 ) < 6 ) { int w = Math.Min( N - 1, (int)(nCur / 100000) + (Rng.Next( 3 ) == 0 ? Rng.Next( 4 ) : 0) ); nHot = Nb[w][Rng.Next( Nb[w].Length )]; if( Rng.Next( 3 ) == 0 ) nHot = Nb[nHot][Rng.Next( Nb[nHot].Length )]; nHot = Array.IndexOf( O, nHot ); }
""")
rep("int p = Rng.Next( N ), q = nKind < 3 ?","int p = nHot >= 0 ? nHot : Rng.Next( N ), q = nKind < 3 ?")
rep("else if( nKind < 8 ) { int p = Rng.Next( N ), q = Rng.Next( N );","else if( nKind < 8 ) { int p = nHot >= 0 ? nHot : Rng.Next( N ), q = Rng.Next( N );")
rep("var Rng = new Random( nSeed );\n			for( int nStart","var Rng = new Random( nSeed ); int[][] Nb = null;\n			for( int nStart")
open(p,'w',encoding='utf-8',newline='').write(s)
