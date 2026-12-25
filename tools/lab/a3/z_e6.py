p='src/core/PrimOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a[:80])
    s=s.replace(a,b)
r("				if( !bKnown || Coll.Count == 0 ) continue;","				if( !bKnown || Coll.Count == 0 ) { _ComboNote( \"{0} seg {1}: {2}: its undrawn material's place not asked\", Mesh.Name, x.Seg, bKnown ? \"no collision data\" : \"lists without a material\" ); continue; }")
r("				if( UndrawnVB.Count == 0 ) continue;","				if( UndrawnVB.Count == 0 ) { _ComboNote( \"{0} seg {1}: no collision triangle of its undrawn material\", Mesh.Name, x.Seg ); continue; }")
r("VBOf.TryGetValue( Was[k], out vb ) && UndrawnVB.Contains( vb ); } ) ) continue;","VBOf.TryGetValue( Was[k], out vb ) && UndrawnVB.Contains( vb ); } ) ) { _ComboNote( \"{0} seg {1}: its undrawn material not to place {2}: a buffer shared\", Mesh.Name, x.Seg, p ); continue; }")
r("					if( !Holds() ) { Undo(); continue; }","					if( !Holds() ) { _ComboNote( \"{0} seg {1}: its undrawn material not to place {2}: the packets\", Mesh.Name, x.Seg, p ); Undo(); continue; }")
r("""					_ComboNote( "{0} seg {1}: its undrawn material at place""","""					if( !bDone && SumChain ) bDone = _ChainOne( Mesh, f, Ctxs, x, null, false );
					_ComboNote( "{0} seg {1}: its undrawn material at place""")
open(p,'w',encoding='utf-8',newline='').write(s)
