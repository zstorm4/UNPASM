// alights <unpasm.exe> <source .wld> : the world's lights as `unpasm apelights` prints them, but every number at full f32 precision ("R"),
// so the texel simulator does not take the 2-decimal colours and 4-decimal directions of the printed list...
using System; using System.IO; using System.Reflection; using System.Collections; using System.Globalization;
class P {
	static object F( object o, string n ) { Type t = o.GetType(); FieldInfo f = t.GetField( n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance ); if( f != null ) return f.GetValue( o ); return t.GetProperty( n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance ).GetValue( o, null ); }
	static string R( object v ) { return ((float)v).ToString( "R", CultureInfo.InvariantCulture ); }
	static string V( object v ) { return R( F( v, "X" ) ) + ", " + R( F( v, "Y" ) ) + ", " + R( F( v, "Z" ) ); }
	static int Main( string[] a ) {
		Assembly A = Assembly.LoadFrom( a[0] );
		object f = A.GetType( "Unpasm.ApeFile" ).GetMethod( "Read", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof( byte[] ) }, null ).Invoke( null, new object[] { File.ReadAllBytes( a[1] ) } );
		int i = 0;
		foreach( object l in (IEnumerable)F( f, "Lights" ) ) {
			object sp = F( l, "Sphere" ), c = F( l, "Color" );
			string nm = ((string)F( l, "Name" )).Replace( ' ', '_' ); if( nm == "" ) nm = "_";
			Console.WriteLine( "#{0,-4} {1,-16} type {2} flags 0x{3:x} motif {4} id {5} at ({6}) r {7} colour {8}/{9}/{10} x{11} spot {12}/{13} dir ({14}) parent ''",
				i++, nm, F( l, "Type" ), F( l, "Flags" ), F( l, "MotifID" ), F( l, "LightID" ), V( F( sp, "Pos" ) ), R( F( sp, "Radius" ) ),
				R( F( c, "X" ) ), R( F( c, "Y" ) ), R( F( c, "Z" ) ), R( F( l, "Intensity" ) ), R( F( l, "SpotInner" ) ), R( F( l, "SpotOuter" ) ), V( F( l, "Dir" ) ) );
		}
		return 0;
	}
}
