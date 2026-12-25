// objtris <unpasm.exe> <mst> <world> <out.csv> : the placed objects' casting triangles in world space as unpasm's light model
// builds them (LmScene.Build: shapes of type mesh with instance flag 0x8, every material), through reflection...
using System; using System.IO; using System.Reflection; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Globalization;
class P {
	static BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
	static object F( object o, string n ) { Type t = o.GetType(); var f = t.GetField( n, BF ); if( f != null ) return f.GetValue( o ); return t.GetProperty( n, BF ).GetValue( o, null ); }
	static int Main( string[] a ) {
		Assembly A = Assembly.LoadFrom( a[0] ); var IC = CultureInfo.InvariantCulture;
		Type tMst = A.GetType( "Unpasm.Mst" ), tW = A.GetType( "Unpasm.XbWorld" ), tS = A.GetType( "Unpasm.LmScene" );
		object R = Activator.CreateInstance( tMst, new object[] { a[1] } );
		IEnumerable ents = (IEnumerable)F( R, "Entries" ); object ent = null;
		foreach( object e in ents ) if( (string)F( e, "Ext" ) == "wld" && string.Equals( (string)F( e, "Base" ), a[2], StringComparison.OrdinalIgnoreCase ) ) { ent = e; break; }
		byte[] b = (byte[])tMst.GetMethod( "Read", BF, null, new[] { ent.GetType() }, null ).Invoke( R, new[] { ent } );
		object w = tW.GetMethod( "Read", BF, null, new[] { typeof( byte[] ) }, null ).Invoke( null, new object[] { b } );
		int SHAPE_MESH = (int)Convert.ChangeType( tW.GetField( "SHAPE_MESH", BF ).GetValue( null ), typeof( int ) );
		var tTup = typeof( Tuple<,> ).MakeGenericType( typeof( string ), A.GetType( "Unpasm.Mtx43" ) );
		var lst = (IList)Activator.CreateInstance( typeof( List<> ).MakeGenericType( tTup ) );
		MethodInfo mName = tS.GetMethod( "CasterName", BF );
		foreach( object s in (IEnumerable)F( w, "Shapes" ) ) {
			int ty = Convert.ToInt32( F( s, "Type" ) ); string mn = (string)F( s, "MeshName" ); uint fl = Convert.ToUInt32( F( s, "MeshInstFlags" ) );
			if( ty != SHAPE_MESH || string.IsNullOrEmpty( mn ) || (fl & 0x8) == 0 ) continue;
			lst.Add( Activator.CreateInstance( tTup, mName.Invoke( null, new[] { s } ), F( s, "Mtx" ) ) );
		}
		MethodInfo mB = tS.GetMethod( "Build", BF );
		object S = mB.Invoke( null, new object[] { R, w, lst, 1000 } );
		object bvh = F( S, "Bvh" ); float[] T = (float[])F( bvh, "T" ); int[] G = (int[])F( bvh, "Grp" ); int n = (int)F( bvh, "Count" );
		var GW = (IList)F( S, "GroupWorld" ); var GN = (IList)F( S, "GroupNames" ); int no = 0;
		int[] MO = (int[])F( bvh, "MaskOf" ); var MRGB = (List<double>)F( bvh, "MaskRGB" );
		Func<int, string> mk = i => MO[i] < 0 ? ",-1,-1,-1" : string.Format( IC, ",{0:R},{1:R},{2:R}", MRGB[3 * MO[i]], MRGB[3 * MO[i] + 1], MRGB[3 * MO[i] + 2] );
		var gm = new Dictionary<int, string>();
		for( int i = 0; i < n; i++ ) if( MO[i] >= 0 && !gm.ContainsKey( G[i] ) ) gm[G[i]] = mk( i );
		using( var o2 = new StreamWriter( a[3] + ".masks.csv" ) ) { o2.WriteLine( "grp,name,mR,mG,mB" ); foreach( var kv in gm ) o2.WriteLine( kv.Key + "," + ((string)GN[kv.Key]).Replace( ',', '_' ) + kv.Value ); }
		using( var o = new StreamWriter( a[3] ) ) {
			o.WriteLine( "grp,name,x0,y0,z0,x1,y1,z1,x2,y2,z2,mR,mG,mB" );
			for( int i = 0; i < n; i++ ) {
				int g = G[i]; object gw = GW[g]; if( (int)F( gw, "Item1" ) != -1 ) continue;
				o.Write( g + "," + ((string)GN[g]).Replace( ',', '_' ) ); for( int k = 0; k < 9; k++ ) o.Write( "," + T[9 * i + k].ToString( "R", IC ) ); o.WriteLine( mk( i ) ); no++;
			}
		}
		Console.WriteLine( "objects {0}, object triangles {1} (of {2} casters)", lst.Count, no, n );
		return 0;
	}
}
