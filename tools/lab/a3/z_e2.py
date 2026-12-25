p='src/core/ComboOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
a="""			if( !ComboOrder || KeepLightMaps || Mesh.GameCube || Ctxs.Count == 0 ) return;
			_SegOffLast ="""
assert s.count(a)==1
s=s.replace(a,"""			if( !ComboOrder || KeepLightMaps || Mesh.GameCube || Ctxs.Count == 0 ) return;
			// (by every combination of its lists' local changes, SumChain.cs)
			if( SumChain && _ChainPass( Mesh, f, Ctxs ) ) _FitSpheresAndLightmapUVs( Mesh, f );
			_SegOffLast =""")
a="""				if( nBest == 0 ) break;
				if( (anPhases[0] == 3"""
assert s.count(a)==1
s=s.replace(a,"""				if( nBest == 0 ) break;
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_CHAINONLY" ) != null ) break;
#endif
				if( (anPhases[0] == 3""")
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='''				if( asArgs[i] == "--nouseorder" )'''
assert a in s
s=s.replace(a,'''				if( asArgs[i] == "--nosumchain" ) { Decompile.SumChain = false; continue; }		// (a sum still off not looked for among all the combinations of its lists' local changes: SumChain.cs)...
'''+a)
open(p,'w',encoding='utf-8',newline='').write(s)
