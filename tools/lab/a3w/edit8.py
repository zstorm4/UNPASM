p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
s=s.replace('''				bool bDraw = bWhole && StripOrder.DrawsAs( L.In, L.Want.Take( L.C.ListTriCount ).ToList(), L.Want.Skip( L.C.ListTriCount ).ToList() );''','''				// (fewer than 12 triangles are never stripped: the list as it comes)
				bool bSame = bWhole && L.C.StripCount == 0 && L.In.Zip( L.Want, ( a, b ) => a[0] == b[0] && a[1] == b[1] && a[2] == b[2] ).All( x => x );
				bool bDraw = bWhole && (L.Want.Count < 12 ? bSame : StripOrder.DrawsAs( L.In, L.Want.Take( L.C.ListTriCount ).ToList(), L.Want.Skip( L.C.ListTriCount ).ToList() ));
				if( s_bSay && !bDraw && bWhole && L.C.StripCount == 0 ) Console.WriteLine( "  {0} {1}.{2} {3} two-sided {4}: source order of the compiled list {5}", sWorld, L.M.Vol, L.M.Compiled, L.M.Tex, L.M.M.Layers[0].TwoSided, string.Join( " ", L.Want.Select( t => { int k = L.In.FindIndex( x => x.OrderBy( i => i ).SequenceEqual( t.OrderBy( i => i ) ) ); return k + (k >= 0 && L.In[k][0] == t[0] ? "" : "r"); } ) ) );''')
open(p,'w',encoding='utf-8').write(s)
