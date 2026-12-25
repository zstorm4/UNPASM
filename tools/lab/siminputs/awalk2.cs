// awalk <unpasm.exe> <source .wld> <out.csv>: the source's triangle walk (segment, material, place) with corners and texture,
// through reflection on unpasm's ApeFile...
using System; using System.IO; using System.Reflection; using System.Collections; using System.Globalization;
class P {
	static object F( object o, string n ) { Type t = o.GetType(); FieldInfo f = t.GetField( n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance ); if( f != null ) return f.GetValue( o ); return t.GetProperty( n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance ).GetValue( o, null ); }
	static int Main( string[] a ) {
		Assembly A = Assembly.LoadFrom( a[0] );
		object f = A.GetType( "Unpasm.ApeFile" ).GetMethod( "Read", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof( byte[] ) }, null ).Invoke( null, new object[] { File.ReadAllBytes( a[1] ) } );
		var IC = CultureInfo.InvariantCulture; int nPlace = 0, nSeg = 0;
		using( StreamWriter o = new StreamWriter( a[2] ) ) {
			o.WriteLine( "place,seg,mtl,tex,flags,two,shader,x0,y0,z0,x1,y1,z1,x2,y2,z2,nx0,ny0,nz0,nx1,ny1,nz1,nx2,ny2,nz2" );
			foreach( object sg in (IEnumerable)F( f, "Segments" ) ) {
				IList V = (IList)F( sg, "Verts" ); IList I = (IList)F( sg, "Indices" ); int nMtl = 0;
				foreach( object m in (IEnumerable)F( sg, "Materials" ) ) {
					uint n0 = (uint)F( m, "FirstIndex" ), nn = (uint)F( m, "NumIndices" );
					IList L = (IList)F( m, "Layers" ); string sTex = "-"; int nTwo = 0;
					if( L.Count > 0 ) { object tn = F( L[0], "Texnames" ); string s = ((string[])tn)[0]; if( s != null ) sTex = s.ToLowerInvariant(); nTwo = Convert.ToInt32( F( L[0], "TwoSided" ) ); }
					for( uint i = n0; i + 2 < n0 + nn; i += 3 ) {
						o.Write( nPlace++ + "," + nSeg + "," + nMtl + "," + sTex + "," + F( m, "Flags" ) + "," + nTwo + "," + F( F( m, "Commands" ), "ShaderNum" ) );
						for( int k = 0; k < 3; k++ ) { object p = F( V[(int)(uint)I[(int)i + k]], "Pos" ); o.Write( string.Format( IC, ",{0:R},{1:R},{2:R}", F( p, "X" ), F( p, "Y" ), F( p, "Z" ) ) ); }
						for( int k = 0; k < 3; k++ ) { object p = F( V[(int)(uint)I[(int)i + k]], "Norm" ); o.Write( string.Format( IC, ",{0:R},{1:R},{2:R}", F( p, "X" ), F( p, "Y" ), F( p, "Z" ) ) ); }
						o.WriteLine();
					}
					nMtl++;
				}
				nSeg++;
			}
		}
		return 0;
	}
}
