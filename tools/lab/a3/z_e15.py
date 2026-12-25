p='src/src/core/Decompile.cs'
s=open(p,encoding='utf-8',newline='').read()
a="				int nAlike = All.Count;\n"
assert s.count(a)==1
s=s.replace(a,a+"""				_ComboNote( "{0} seg {1}: materials (compiled, LOD, new, order number, first vertices) {2}; collision before {3}", Mesh.Name, s, string.Join( " ", Enumerable.Range( 0, nCount ).Select( u => u + ":" + anUnit[u] + "/L" + U0[u].LODIndex + (abNew[u] ? "n" : "") + "/o" + U0[u].Commands.OrderNum + "/" + string.Join( "+", Verts[u].GroupBy( v => v >> 32 ).Select( g => g.Key + "." + (g.Min() & 0xffffffff) + ".." + (g.Max() & 0xffffffff) ) ) ) ), string.Join( " ", Before.Select( x => (x >> 32) + "<" + (x & 0xffffffff) ) ) );
""")
open(p,'w',encoding='utf-8',newline='').write(s)
