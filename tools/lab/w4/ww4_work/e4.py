p='lmtools/JointOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
a=s.index('		static void _Material( World x'); b=s.index('		static void _Merge( World x')
s=s[:a]+open('../../work/mat_part.cs',encoding='utf-8').read()+s[b:]
i=s.index('\t\tstatic int _Place1( LJ a'); j=s.index('\t\tstatic bool _Try('); s=s[:i]+s[j:]
old='foreach( int i in Firsts ) _Material( x, nVol, x.T[i].Seg, x.T[i].Mtl, i, Lists, Of, Pg, Y, bSay );'
assert old in s
s=s.replace(old,'''var Ms = new List<Mat>();
				foreach( int i in Firsts ) {
					ApeMaterial am = x.F.Segments[x.T[i].Seg].Materials[x.T[i].Mtl]; int nTris = (int)am.NumIndices / 3; bool bTwo = am.Layers[0].TwoSided != 0;
					Mat m = new Mat { x = x, Vol = nVol, Seg = x.T[i].Seg, Mtl = x.T[i].Mtl, First = i, Tris = nTris, Two = bTwo, Say = bSay, Of = Of, Begin = Pg, Y = Y, Mine = Lists.Where( a => a.T.Any( t => t >= i && t < i + nTris * (bTwo ? 2 : 1) ) ).ToList() };
					m.Run(); m.Say = false; Pg = m.End; Ms.Add( m );
				}
				int nSteps = 0, nOff0; foreach( Mat m in Ms ) Lk.Put( m ); nOff0 = Lk.Off( nVol, Of, null );
				int nOff = _Link( x, nVol, Ms, Lk, Of, bSay, ref nSteps );
				foreach( Mat m in Ms ) { m.Write(); Y.Mats++; Y.Forced += m.Forced; Y.BackForced += m.BackForced; }
				if( nOff0 > 0 ) Console.WriteLine( "    triangles in charts not retail's: {0} -> {1} ({2} tried)", nOff0, nOff, nSteps );''')
k='			int[][] E = LightPack.Neighbours( x.T );\n			foreach('
assert k in s
s=s.replace(k,'			int[][] E = LightPack.Neighbours( x.T ); Links Lk = new Links( x );\n			foreach(')
open(p,'w',encoding='utf-8',newline='').write(s)
