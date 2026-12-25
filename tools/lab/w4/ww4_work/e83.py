exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
i=s.index("				if( M.LayersUsed > 1 ) for( int l = 1; l < 4; l++ ) { bool bAll0"); j=s.index("\n",i)+1
s=s[:i]+'''				// (only where the volume's buffer has no room for the set, marked before: where it has, 0,0 is what the art had)
				for( int l = 1; l < 4; l++ ) { bool bSome = false; int nFill = 0; for( int i = 0; i < M.NumIndices; i++ ) { ApeVert v = One.Verts[(int)One.Indices[(int)M.FirstIndex + i]]; if( !float.IsNaN( v.U[l] ) && (v.U[l] != 0 || v.V[l] != 0) ) bSome = true; } for( int i = 0; i < M.NumIndices; i++ ) { ApeVert v = One.Verts[(int)One.Indices[(int)M.FirstIndex + i]]; if( !float.IsNaN( v.U[l] ) ) continue; if( bSome && l < M.LayersUsed ) { v.U[l] = v.U[0]; v.V[l] = v.V[0]; nFill++; } else v.U[l] = v.V[l] = 0; } if( bSay && nFill > 0 ) Console.WriteLine( "    {0}: set {1} filled at {2} of {3} corners", M.Layers[0].Texnames[0], l, nFill, M.NumIndices ); }
'''+s[j:]
a="			foreach( string k in Kinds ) {\n				List<long> Order = Orders[k]; var Pieces = PiecesOf;\n"
assert s.count(a)==1
s=s.replace(a,'''			foreach( LJ q in Ls ) { int nTC = q.L.Mesh.VBs[q.L.C.VB].TCCount; for( int k = 0; k < q.T.Count; k++ ) { int i = q.T[k]; if( i < 0 ) continue; ApeSegment sg = x.F.Segments[x.T[i].Seg]; ApeMaterial a = sg.Materials[x.T[i].Mtl]; for( int c = 0; c < 3; c++ ) { ApeVert v = sg.Verts[(int)sg.Indices[(int)a.FirstIndex + x.T[i].Index * 3 + c]]; for( int l = Math.Max( 1, nTC ); l < 4; l++ ) if( v.U[l] == 0 && v.V[l] == 0 ) v.U[l] = v.V[l] = float.NaN; } } }
'''+a)
open(p,'w',encoding='utf-8',newline='').write(s)
