p='src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
a="				if( _ChainOne( Mesh, f, Ctxs, kv.Key" 
i=s.index("				if( (!bOnlyFree && _ChainOne(")
s=s[:i]+"""				// (a mesh of one list that others were made from the same model with: Sisters.cs)
				if( kv.Value != null && kv.Value.Clusters.Count == 1 ) {
					_CList L = Ctxs.SelectMany( x => x.Redos.Where( r => r.Cluster == kv.Value.Clusters[0] ).Select( r => _MakeCList( Mesh, x, r ) ) ).FirstOrDefault();
					int[] an = L == null ? null : _SisterOrder( Mesh, L );
					if( an != null && _WriteCombo( Mesh, L, an ) ) { SistersUsed++; bAny = true; continue; }
				}
"""+s[i:]
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='''				if( asArgs[i] == "--nosumchain" )'''
s=s.replace(a,'''				if( asArgs[i] == "--nosisters" ) { Decompile.Sisters = false; continue; }		// (a list's order not asked of the meshes made from the same model: Sisters.cs)...
'''+a,1)
open(p,'w',encoding='utf-8',newline='').write(s)
