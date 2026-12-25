p='D:/unpasm-source/Output/meshwork/w4n/srcw/src/core/KindOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read()
a="					bool bRight = true;"
assert s.count(a)==1
s=s.replace(a,"""					if( Environment.GetEnvironmentVariable( "UNDUMP" ) != null ) foreach( _Un x in U ) Console.WriteLine( "UN\\t{0}\\t{1}\\t{2}\\t{3}\\t{4}\\t{5}\\t{6}\\t{7}", a.Sg.Name, a.Idx, a.M.Layers[0].Texnames[0], x.N, x.Packet, x.T.Order, string.Join( " ", x.V.Select( i => Known.Contains( i ) ? -1 : Array.IndexOf( Own, i ) ) ), string.Join( " ", x.I.Select( i => { Vec3 v = a.Sg.Verts[(int)i].Pos; return string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:R} {1:R} {2:R}", v.X, v.Y, v.Z ); } ) ) );
"""+a,1); open(p,'w',encoding='utf-8-sig',newline='').write(s)
