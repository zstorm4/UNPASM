p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
s=s.replace('''				if( bGood ) nGood++;''','''				if( s_bSay ) Console.WriteLine( "  walk {0}: {1}", In.Values.First()[0].Sg.Name, string.Join( " ", Seq.Select( m => string.Join( "+", In[m].Select( a => a.Compiled + ((a.M.Flags & 0x84) != 0 ? "u" : "") ) ) + ":" + In[m][0].Tex ) ) );
				if( bGood ) nGood++;''')
open(p,'w',newline='\n').write(s)
