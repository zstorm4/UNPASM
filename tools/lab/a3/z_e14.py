p='src/src/core/Decompile.cs'
s=open(p,encoding='utf-8',newline='').read()
i=s.index("			// (every order that holds the same way, for SumChain.cs"); j=s.index("			List<int> Left = null, Order = null, First = null;\n			bool bLod = false;\n")
b=s[i:j]
b=b.replace("			if( SumChain && Mesh.Segs[s].BoneMtxCount <= 1 ) {\n","			if( SumChain && Mesh.Segs[s].BoneMtxCount <= 1 ) {\n				List<ApeMaterial> U0 = U.ToList();\n				int[] anUnit = U.Select( m => UnitMtl[m] ).ToArray();\n				_MtlPlaces[Ape] = () => {\n")
import re
k=b.index("				_MtlPlaces[Ape] = () => {\n")+len("				_MtlPlaces[Ape] = () => {\n")
body=b[k:]
body=body.replace("UnitMtl[U[u]]","anUnit[u]").replace("UnitMtl[U[o]]","anUnit[o]").replace("UnitMtl[U[At[i]]]","anUnit[At[i]]").replace("UnitMtl[U[At[j]]]","anUnit[At[j]]").replace("UnitMtl[U[At[k]]]","anUnit[At[k]]")
body=body.replace("LodBefore( o, u )","LodBefore0( o, u )").replace("U[","U0[").replace("bool bAlike = true;","bool bAlike = true;\n				Func<int, int, bool> LodBefore0 = ( o, u ) => U0[o].LODIndex < U0[u].LODIndex && U0[o].Commands.OrderNum == U0[u].Commands.OrderNum && s_TranslucentShaders.Contains( U0[o].Commands.ShaderNum ) == s_TranslucentShaders.Contains( U0[u].Commands.ShaderNum );")
body=body.replace("				if( All.Count > 1 ) _MtlPlaces[Ape] = All.Select( o => o.Select( u => U0[u] ).ToList() ).ToList();\n","				return All.Select( o => o.Select( u => U0[u] ).ToList() ).ToList();\n				};\n")
assert "return All" in body and "UnitMtl" not in body
s=s[:i]+b[:k]+body+s[j:]
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("static Dictionary<ApeSegment, List<List<ApeMaterial>>> _MtlPlaces = new Dictionary<ApeSegment, List<List<ApeMaterial>>>();","static Dictionary<ApeSegment, Func<List<List<ApeMaterial>>>> _MtlPlaces = new Dictionary<ApeSegment, Func<List<List<ApeMaterial>>>>();")
r("""			List<List<ApeMaterial>> Orders;
			if( !_MtlPlaces.TryGetValue( X.Ape, out Orders ) ) {""","""			Func<List<List<ApeMaterial>>> Make;
			List<List<ApeMaterial>> Orders = _MtlPlaces.TryGetValue( X.Ape, out Make ) ? Make() : null;
			if( Orders == null || Orders.Count < 2 ) {""")
open(p,'w',encoding='utf-8',newline='').write(s)
