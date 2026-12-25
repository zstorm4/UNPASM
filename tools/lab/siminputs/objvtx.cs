// objvtx <unpasm.exe> <mst> <world> <Local> <out.csv> : the placed objects' vertices as pasm's lightmapper adds them to its vertex list
// (LightMapGen.cpp AddVolumeKongMesh with pMtx: every material of the object's .ape in pasm's Local, each triangle's three corners in
// order; position = MultPoint, normal = MultDir(Norm) / |Front| (fmath_AcuInvSqrt of Front.Mag2), colour = the .ape vertex colour that
// RenderVertexColors adds after the ambient minimum). Objects and order as ApeToWorldFile.cpp 540-675: mesh shapes, not DONT_DRAW (0x2),
// STATIC (0x8), with a .ape in the Local; the object list is built by prepending each new mesh name (case-insensitive) and each new
// instance to its object, so pasm walks objects newest-first and each object's instances last-placed-first. objNNN = objtris' number
// (shapes of type mesh with instance flag 0x8, drawn or not)...
using System; using System.IO; using System.Reflection; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Globalization;
class P {
	static BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
	static object F( object o, string n ) { Type t = o.GetType(); var f = t.GetField( n, BF ); if( f != null ) return f.GetValue( o ); return t.GetProperty( n, BF ).GetValue( o, null ); }
	static float FX( object v, string n ) { return (float)F( v, n ); }
	static int Main( string[] a ) {
		Assembly A = Assembly.LoadFrom( a[0] ); var IC = CultureInfo.InvariantCulture;
		Type tMst = A.GetType( "Unpasm.Mst" ), tW = A.GetType( "Unpasm.XbWorld" ), tApe = A.GetType( "Unpasm.ApeFile" );
		object R = Activator.CreateInstance( tMst, new object[] { a[1] } );
		object ent = null; foreach( object e in (IEnumerable)F( R, "Entries" ) ) if( (string)F( e, "Ext" ) == "wld" && string.Equals( (string)F( e, "Base" ), a[2], StringComparison.OrdinalIgnoreCase ) ) { ent = e; break; }
		byte[] b = (byte[])tMst.GetMethod( "Read", BF, null, new[] { ent.GetType() }, null ).Invoke( R, new[] { ent } );
		object w = tW.GetMethod( "Read", BF, null, new[] { typeof( byte[] ) }, null ).Invoke( null, new object[] { b } );
		int SHAPE_MESH = (int)Convert.ChangeType( tW.GetField( "SHAPE_MESH", BF ).GetValue( null ), typeof( int ) );
		MethodInfo mRead = tApe.GetMethod( "Read", BF, null, new[] { typeof( byte[] ) }, null );
		var apes = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		foreach( string f in Directory.GetFiles( a[3], "*.ape", SearchOption.AllDirectories ) ) { string k = Path.GetFileNameWithoutExtension( f ); if( !apes.ContainsKey( k ) ) apes[k] = f; }
		// pasm's object list: (mesh name, instances newest first), objects newest first...
		var objs = new List<Tuple<string, List<Tuple<int, object>>>>(); int nObj = -1;
		foreach( object s in (IEnumerable)F( w, "Shapes" ) ) {
			int ty = Convert.ToInt32( F( s, "Type" ) ); string mn = (string)F( s, "MeshName" ); uint fl = Convert.ToUInt32( F( s, "MeshInstFlags" ) );
			if( ty != SHAPE_MESH || string.IsNullOrEmpty( mn ) ) continue;
			if( (fl & 0x8) != 0 ) nObj++;
			if( (fl & 0x2) != 0 || (fl & 0x8) == 0 || !apes.ContainsKey( mn ) ) continue;
			var o = objs.FirstOrDefault( q => string.Equals( q.Item1, mn, StringComparison.OrdinalIgnoreCase ) );
			if( o == null ) { o = Tuple.Create( mn, new List<Tuple<int, object>>() ); objs.Insert( 0, o ); }
			o.Item2.Insert( 0, Tuple.Create( nObj, s ) );
		}
		int nV = 0, nInst = 0;
		using( var o = new StreamWriter( a[4] ) ) {
			o.WriteLine( "obj,name,lod,mflags,x,y,z,nx,ny,nz,r,g,b" );
			foreach( var ob in objs ) {
				object ape = mRead.Invoke( null, new object[] { File.ReadAllBytes( apes[ob.Item1] ) } );
				foreach( var inst in ob.Item2 ) {
					nInst++; object M = F( inst.Item2, "Mtx" ); object Rt = F( M, "Right" ), Up = F( M, "Up" ), Fr = F( M, "Front" ), Ps = F( M, "Pos" );
					float[] r = { FX( Rt, "X" ), FX( Rt, "Y" ), FX( Rt, "Z" ) }, u = { FX( Up, "X" ), FX( Up, "Y" ), FX( Up, "Z" ) }, fr = { FX( Fr, "X" ), FX( Fr, "Y" ), FX( Fr, "Z" ) }, ps = { FX( Ps, "X" ), FX( Ps, "Y" ), FX( Ps, "Z" ) };
					float m2 = fr[0] * fr[0] + fr[1] * fr[1] + fr[2] * fr[2]; float inv = m2 > 0.000001f ? (float)(1.0 / Math.Sqrt( m2 )) : 1f;
					string nm = string.Format( "obj{0:000} {1}", inst.Item1, ob.Item1 );
					foreach( object seg in (IEnumerable)F( ape, "Segments" ) ) {
						var V = (IList)F( seg, "Verts" ); var I = (List<uint>)F( seg, "Indices" );
						foreach( object mt in (IEnumerable)F( seg, "Materials" ) ) {
							uint mf = (uint)F( mt, "Flags" ); int lod = (ushort)F( mt, "LODIndex" );
							uint f0 = (uint)F( mt, "FirstIndex" ), nI = (uint)F( mt, "NumIndices" );
							for( uint k = f0; k + 2 < f0 + nI; k += 3 ) for( int c = 0; c < 3; c++ ) {
								object v = V[(int)I[(int)(k + c)]]; object p = F( v, "Pos" ), n = F( v, "Norm" );
								float px = FX( p, "X" ), py = FX( p, "Y" ), pz = FX( p, "Z" ), nx = FX( n, "X" ), ny = FX( n, "Y" ), nz = FX( n, "Z" );
								float wx = r[0] * px + u[0] * py + fr[0] * pz + ps[0], wy = r[1] * px + u[1] * py + fr[1] * pz + ps[1], wz = r[2] * px + u[2] * py + fr[2] * pz + ps[2];
								float qx = (r[0] * nx + u[0] * ny + fr[0] * nz) * inv, qy = (r[1] * nx + u[1] * ny + fr[1] * nz) * inv, qz = (r[2] * nx + u[2] * ny + fr[2] * nz) * inv;
								o.WriteLine( string.Format( IC, "{0},{1},{2},0x{3:x},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R},{10:R},{11:R},{12:R}", inst.Item1, nm, lod, mf, wx, wy, wz, qx, qy, qz, (float)F( v, "R" ), (float)F( v, "G" ), (float)F( v, "B" ) ) );
								nV++;
							}
						}
					}
				}
			}
		}
		using( var o = new StreamWriter( Path.ChangeExtension( a[4], null ) + "_mtx.csv" ) ) {
			o.WriteLine( "obj,mesh,rx,ry,rz,ux,uy,uz,fx,fy,fz,px,py,pz" );
			foreach( var ob in objs ) foreach( var inst in ob.Item2 ) { object M = F( inst.Item2, "Mtx" ); o.Write( inst.Item1 + "," + ob.Item1 ); foreach( string k in new[] { "Right", "Up", "Front", "Pos" } ) { object v = F( M, k ); o.Write( "," + FX( v, "X" ).ToString( "R", IC ) + "," + FX( v, "Y" ).ToString( "R", IC ) + "," + FX( v, "Z" ).ToString( "R", IC ) ); } o.WriteLine(); }
		}
		Console.WriteLine( "objects {0} meshes, {1} instances, {2} vertices", objs.Count, nInst, nV );
		return 0;
	}
}
