using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {
	// lmtools vertdiff <mst> <other mst> <world> <volume>: by vertex buffer, the vertices one has and the other has not (all attributes, times it stands there)...
	static class VertDiff {
		static string _Of( object v ) { return string.Join( " ", v.GetType().GetFields().OrderBy( f => f.Name ).Where( f => !f.Name.ToLowerInvariant().Contains( "basis" ) && !f.Name.ToLowerInvariant().Contains( "tangent" ) ).Select( f => { object o = f.GetValue( v ); Array a = o as Array; return f.Name + "=" + (a == null ? Convert.ToString( o ) : string.Join( "/", a.Cast<object>().Select( x => Convert.ToString( x ) ) )); } ) ); }
		public static int Run( string[] asArgs ) {
			var Ms = new List<XbMesh>();
			foreach( string s in new[] { asArgs[1], asArgs[2] } ) using( Mst M = new Mst( s ) ) Ms.Add( XbWorld.Read( M, M.Entries.First( x => x.Ext == "wld" && x.Base.ToLowerInvariant() == asArgs[3] ) ).Meshes[int.Parse( asArgs[4] )] );
			for( int b = 0; b < Math.Min( Ms[0].VBs.Count, Ms[1].VBs.Count ); b++ ) {
				var H = Ms.Select( m => Enumerable.Range( 0, m.VBs[b].VtxCount ).Select( i => _Of( (object)m.GetVertex( b, i ) ) ).GroupBy( x => x ).ToDictionary( g => g.Key, g => g.Count() ) ).ToArray();
				Console.WriteLine( "VB {0}: {1} / {2}", b, H[0].Values.Sum(), H[1].Values.Sum() );
				for( int k = 0; k < 2; k++ ) foreach( var kv in H[k].OrderBy( x => x.Key ) ) { int n; H[1 - k].TryGetValue( kv.Key, out n ); if( kv.Value > n ) Console.WriteLine( "  {0} {1}x {2}", k == 0 ? "first " : "second", kv.Value - n, kv.Key ); }
			}
			return 0;
		}
	}
}
