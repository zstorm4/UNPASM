//////////////////////////////////////////////////////////////////////////////////////
// WorldKinds.cs - wldkinds: a world's materials as pasm's one kong segment had them.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm makes a world one kong segment, one material for each kind (KongMatProperties_t::Equals) in the order its
// walk over the source meets them; each volume clones that list and drops the kinds it has no triangles of.  So the
// compiled volumes' material sequences are all parts of one sequence, and an animated layer's automatic ID (128 up)
// numbers the kinds world-wide.  wldkinds <mst> <folder of recovered .wld> [<world>...] [-v] checks both; -out <folder>
// writes the worlds with their kinds so ordered...
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/23/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class WorldKinds {
		public static int Run( string[] asArgs ) {
			bool bAll = KindOrder.s_bSay = asArgs.Contains( "-v" );
			int nOut = Array.IndexOf( asArgs, "-out" );
			string sOut = nOut > 0 ? asArgs[nOut + 1] : null;
			if( nOut > 0 ) { asArgs = asArgs.Where( ( x, i ) => i != nOut && i != nOut + 1 ).ToArray(); Directory.CreateDirectory( sOut ); }
			bool bCast = asArgs.Contains( "-forecast" );
			asArgs = asArgs.Where( x => x != "-forecast" ).ToArray();
			int nStrips = Array.IndexOf( asArgs, "-strips" );
			StreamWriter Tsv = nStrips > 0 ? new StreamWriter( asArgs[nStrips + 1] ) : null;
			if( nStrips > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nStrips && i != nStrips + 1 ).ToArray();
			bool bDirect = asArgs.Contains( "-direct" );
			asArgs = asArgs.Where( x => x != "-direct" ).ToArray();
			int nSearch = Array.IndexOf( asArgs, "-search" ), nMax = nSearch > 0 ? int.Parse( asArgs[nSearch + 1] ) : 0;
			if( nSearch > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nSearch && i != nSearch + 1 ).ToArray();
			var Want = new HashSet<string>( asArgs.Skip( 3 ).Where( x => x != "-v" ), StringComparer.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) ) {
				foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
					string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" );
					if( !File.Exists( sFile ) ) continue;
					XbWorld w = XbWorld.Read( M, e );
					ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) );
					if( Tsv != null ) { Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Strips( f, w, Tsv, e.Base ) ); Tsv.Flush(); continue; }
					if( bCast ) { Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Forecast( f, w ) ); continue; }
					if( sOut != null ) {
						if( bDirect ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Direct( f, w ) );
						if( nMax > 0 ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Search( f, w, nMax, null ) );
						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Apply( f, w ) );
						File.WriteAllBytes( Path.Combine( sOut, e.Base.ToLowerInvariant() + ".wld" ), f.Write() );
						continue;
					}
					Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Check( f, w, bAll ) );
				}
			}
			return 0;
		}
	}
}
