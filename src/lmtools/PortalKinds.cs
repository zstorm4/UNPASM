// PortalKinds.cs : portalkinds <mst>: each world's portals, those pasm made (FVIS_PORTAL_FLAG_AUTOPORTAL 0x8000) and those placed in the source...
using System; using System.Linq;
namespace Unpasm { static class PortalKinds { public static int Run( string[] a ) {
	using( Mst M = new Mst( a[1] ) ) {
		int nAuto = 0, nHand = 0;
		foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" ) ) {
			XbWorld w = XbWorld.Read( M.Read( e ) );
			int na = w.Portals.Count( p => (p.Flags & 0x8000) != 0 ), nh = w.Portals.Count - na;
			nAuto += na; nHand += nh;
			Console.WriteLine( "{0,-14} portals {1,4}: pasm's {2,4}, placed {3,4}", e.Base, w.Portals.Count, na, nh );
		}
		Console.WriteLine( "all: pasm's {0}, placed {1}", nAuto, nHand );
	}
	return 0;
} } }
