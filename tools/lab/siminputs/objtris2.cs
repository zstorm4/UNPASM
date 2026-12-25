// objtris2 <unpasm.exe> <mst> <world> <Local> <out.csv> [lods] : the placed objects' triangles pasm's lightmapper casts with that the master's
// compiled meshes lack: every APE_MAT_FLAGS_NO_DRAW (0x1) material of the object's .ape in pasm's Local (LightMapGen.cpp 333: an object
// (pMtx) keeps every material; the compiled mesh keeps NO_DRAW triangles only as collision), and with "lods" also drawn materials of LOD 1+.
// Same object numbering as objtris (LmScene.CasterName: shapes of type mesh with instance flag 0x8); pasm's zero-area test
// (|edge|^2 < 1e-8 on edges 0-1, 1-2, 2-0) applied; no masks (-1)...
using System; using System.IO; using System.Reflection; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Globalization;
class P {
	static BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
	static object F( object o, string n ) { Type t = o.GetType(); var f = t.GetField( n, BF ); if( f != null ) return f.GetValue( o ); return t.GetProperty( n, BF ).GetValue( o, null ); }
	static float FX( object v, string n ) { return (float)F( v, n ); }
	static int Main( string[] a ) {
		Assembly A = Assembly.LoadFrom( a[0] ); var IC = CultureInfo.InvariantCulture; bool bLods = a.Length > 5 && a[5] == "lods";
		Type tMst = A.GetType( "Unpasm.Mst" ), tW = A.GetType( "Unpasm.XbWorld" ), tS = A.GetType( "Unpasm.LmScene" ), tApe = A.GetType( "Unpasm.ApeFile" );
		object R = Activator.CreateInstance( tMst, new object[] { a[1] } );
		object ent = null; foreach( object e in (IEnumerable)F( R, "Entries" ) ) if( (string)F( e, "Ext" ) == "wld" && string.Equals( (string)F( e, "Base" ), a[2], StringComparison.OrdinalIgnoreCase ) ) { ent = e; break; }
		byte[] b = (byte[])tMst.GetMethod( "Read", BF, null, new[] { ent.GetType() }, null ).Invoke( R, new[] { ent } );
		object w = tW.GetMethod( "Read", BF, null, new[] { typeof( byte[] ) }, null ).Invoke( null, new object[] { b } );
		int SHAPE_MESH = (int)Convert.ChangeType( tW.GetField( "SHAPE_MESH", BF ).GetValue( null ), typeof( int ) );
		MethodInfo mName = tS.GetMethod( "CasterName", BF ), mXf = tS.GetMethod( "_Xf", BF ), mRead = tApe.GetMethod( "Read", BF, null, new[] { typeof( byte[] ) }, null );
		var apes = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		foreach( string f in Directory.GetFiles( a[3], "*.ape", SearchOption.AllDirectories ) ) { string k = Path.GetFileNameWithoutExtension( f ); if( !apes.ContainsKey( k ) ) apes[k] = f; }
		var cache = new Dictionary<string, object>( StringComparer.OrdinalIgnoreCase );
		int nObj = -1, nTri = 0, nZero = 0, nMiss = 0;
		using( var o = new StreamWriter( a[4] ) ) {
			o.WriteLine( "grp,name,x0,y0,z0,x1,y1,z1,x2,y2,z2,mR,mG,mB" );
			foreach( object s in (IEnumerable)F( w, "Shapes" ) ) {
				int ty = Convert.ToInt32( F( s, "Type" ) ); string mn = (string)F( s, "MeshName" ); uint fl = Convert.ToUInt32( F( s, "MeshInstFlags" ) );
				if( ty != SHAPE_MESH || string.IsNullOrEmpty( mn ) || (fl & 0x8) == 0 ) continue;
				nObj++; string cn = (string)mName.Invoke( null, new[] { s } ); if( cn == null ) continue;
				object ape; if( !cache.TryGetValue( cn, out ape ) ) { string p; ape = apes.TryGetValue( cn, out p ) ? mRead.Invoke( null, new object[] { File.ReadAllBytes( p ) } ) : null; cache[cn] = ape; if( ape == null ) { nMiss++; Console.WriteLine( "no .ape for " + cn ); } }
				if( ape == null ) continue;
				object M = F( s, "Mtx" ); string nm = string.Format( "obj{0:000} {1}", nObj, cn );
				foreach( object seg in (IEnumerable)F( ape, "Segments" ) ) {
					var V = (IList)F( seg, "Verts" ); var I = (List<uint>)F( seg, "Indices" );
					foreach( object mt in (IEnumerable)F( seg, "Materials" ) ) {
						uint mf = (uint)F( mt, "Flags" ); int lod = (ushort)F( mt, "LODIndex" );
						bool bTake = (mf & 1) != 0 || (bLods && lod > 0); if( !bTake ) continue;
						uint f0 = (uint)F( mt, "FirstIndex" ), nI = (uint)F( mt, "NumIndices" );
						for( uint k = f0; k + 2 < f0 + nI + 0 || k + 2 == f0 + nI - 1 + 0; k += 3 ) {
							if( k + 2 >= f0 + nI ) break;
							var P3 = new object[3]; var Q = new float[9];
							for( int c = 0; c < 3; c++ ) { object pos = F( V[(int)I[(int)(k + c)]], "Pos" ); P3[c] = pos; }
							bool zero = false;
							for( int c = 0; c < 3; c++ ) { object p0 = P3[c], p1 = P3[(c + 1) % 3]; float dx = FX( p0, "X" ) - FX( p1, "X" ), dy = FX( p0, "Y" ) - FX( p1, "Y" ), dz = FX( p0, "Z" ) - FX( p1, "Z" ); if( dx * dx + dy * dy + dz * dz < 0.00000001f ) zero = true; }
							if( zero ) { nZero++; continue; }
							o.Write( "-1," + nm );
							for( int c = 0; c < 3; c++ ) { object q = mXf.Invoke( null, new[] { M, P3[c] } ); o.Write( "," + FX( q, "X" ).ToString( "R", IC ) + "," + FX( q, "Y" ).ToString( "R", IC ) + "," + FX( q, "Z" ).ToString( "R", IC ) ); }
							o.WriteLine( ",-1,-1,-1" ); nTri++;
						}
					}
				}
			}
		}
		Console.WriteLine( "objects {0}, extra triangles {1} (zero-area left out {2}, meshes without .ape {3})", nObj + 1, nTri, nZero, nMiss );
		return 0;
	}
}
