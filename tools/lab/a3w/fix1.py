p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/Decompile.cs'
b=open(p,'rb').read();nl=b'\r\n' if b.count(b'\r\n')>b.count(b'\n')/2 else b'\n'
def r(a,c,n=1):
	global b
	a=a.replace(b'\n',nl);c=c.replace(b'\n',nl);assert b.count(a)==n,(a,b.count(a));b=b.replace(a,c)
r(b'''				Dictionary<int, long> ApeToVB = new Dictionary<int, long>();
				foreach( KeyValuePair<long, int> kv in VertMap ) ApeToVB''',b'''				// (object meshes only: in a world a volume's sequence is not its own.  pasm makes one material of each kind over all the
				// volumes, where its walk over the source first meets it (ApeToKongFormat.cpp 505-560), and every volume takes them in
				// that order, so an undrawn material's place is the world's to settle (KindOrder.cs), not the volume's; and a data file's
				// "#! apetris" lines name a volume's materials by their number here, the drawn ones first)
				bool bPlace = CollOnlyPlace && !KeepLightMaps;
				Dictionary<int, long> ApeToVB = new Dictionary<int, long>();
				foreach( KeyValuePair<long, int> kv in VertMap ) ApeToVB''')
r(b'if( nLow != int.MaxValue && CollOnlyPlace ) {',b'if( nLow != int.MaxValue && bPlace ) {')
r(b'''						if( CollOnlyPlace ) {
							nPartPlace''',b'''						if( bPlace ) {
							nPartPlace''')
r(b'if( CollOnlyPacketOrder && anPlace.All(',b'if( CollOnlyPacketOrder && !KeepLightMaps && anPlace.All(')
r(b'foreach( var Group in _CollOnlyGroupOrder( Mesh, s, CollOnly.OrderBy( g => g.Key.Coll ).ThenBy( g => g.Key.TwoUV ).ToList() ) ) {',b'var Groups = CollOnly.OrderBy( g => g.Key.Coll ).ThenBy( g => g.Key.TwoUV ).ToList();\n				foreach( var Group in KeepLightMaps ? Groups : _CollOnlyGroupOrder( Mesh, s, Groups ) ) {')
open(p,'wb').write(b)
