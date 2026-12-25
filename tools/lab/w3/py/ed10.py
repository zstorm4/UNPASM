p='D:/unpasm-source/Output/meshwork/w3m/src/src/lmtools/JointOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read(); nl='\r\n' if '\r\n' in s else '\n'
a='				if( Opt( "-seg" ) > 0 )'
add='''				// (lab: -offs: each compiled material's average position against the source order's, no search; then the segments')
				if( Opt( "-offs" ) > 0 ) {
					var AllA = _Work( x ); var ByA = AllA.ToDictionary( a => a.L.C ); int nOf = 0, nBad = 0;
					foreach( var g in AllA.GroupBy( a => a.L.M.Vol + "." + a.L.M.Compiled ) ) {
						LJ a0 = g.First(); XbMaterial Mt = a0.L.Mesh.Materials[a0.L.M.Compiled]; if( Mt.Clusters.Any( c => !ByA.ContainsKey( c ) ) ) continue; bool bBox; int nOff = _SumOff( a0.L.Mesh, Mt, c => ByA[c].P, out bBox ); nOf++;
						if( nOff != 0 ) { nBad++; Console.WriteLine( "  off {0} {1} {2} by {3}", g.Key, a0.L.M.Tex, g.Sum( a => a.K.Count ), nOff ); }
					}
					Console.WriteLine( "{0}: averages retail's in {1} of {2} materials", sWorld, nOf - nBad, nOf ); _SegCheck( x, sWorld ); return 0;
				}
'''.replace('\n',nl)
assert a in s; s=s.replace(a,add+a,1); open(p,'w',encoding='utf-8-sig',newline='').write(s)
