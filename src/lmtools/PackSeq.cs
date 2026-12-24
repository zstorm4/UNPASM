//////////////////////////////////////////////////////////////////////////////////////
// PackSeq.cs - lmtools packseq <source .wld> <mst> <world> <volume>: in which order the charts a source makes must have been packed to lie where the
//   master has them.  pasm puts each chart at the lowest, then left-most place left, so a chart may come next only where that place is the master's...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class PackSeq {
		public static int Run( string[] asArgs ) {
			int nVol = int.Parse( asArgs[4] ); ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
			using( Mst M = new Mst( asArgs[2] ) ) {
				XbWorld w = XbWorld.Read( M, M.Entries.First( x => x.Ext == "wld" && x.Base.Equals( asArgs[3], StringComparison.OrdinalIgnoreCase ) ) );
				List<LightPack.Tri> T = LightPack.Triangles( f ); LightPack.Volume V; int[][] At = LightPack.Places( f, T, Path.ChangeExtension( asArgs[1], ".aid" ), M, w, nVol, out V );
				var Top = new int[V.PageW]; var Left = Enumerable.Range( 0, V.Charts.Count ).ToList(); var Order = new List<int>(); int nOff = 0;
				while( Left.Count > 0 ) {
					int nPick = -1;
					foreach( int c in Left ) {
						LightPack.Chart C = V.Charts[c]; int cw = Math.Min( Math.Max( C.W, 6 ), V.PageW ), ch = Math.Min( Math.Max( C.H, 6 ), V.PageH ), nBest = V.PageH, nX = -1;
						for( int x = 0; x + cw <= V.PageW; x++ ) { int nLow = 0; bool bOk = true; for( int k = 0; k < cw; k++ ) { if( Top[x + k] >= nBest ) { bOk = false; break; } if( Top[x + k] > nLow ) nLow = Top[x + k]; } if( bOk ) { nX = x; nBest = nLow; } }
						if( At[c] == null || nX != At[c][0] || nBest != At[c][1] ) continue;
						for( int k = 0; k < cw; k++ ) Top[nX + k] = nBest + ch;
						nPick = c; break;
					}
					if( nPick < 0 ) { Console.WriteLine( "stuck after {0} of {1} charts; left first: {2}", Order.Count, V.Charts.Count, string.Join( " ", Left.Take( 10 ) ) ); break; }
					if( nPick != Left[0] ) nOff++;
					Order.Add( nPick ); Left.Remove( nPick );
				}
				Console.WriteLine( "vol {0}: {1} charts in the master's order, {2} not the source's next", nVol, Order.Count, nOff );
				int nWas = -1; var sb = new System.Text.StringBuilder(); int nRun = -1;
				Func<int, string> Of = c => { LightPack.Tri t = T[V.Charts[c].Tris.Min()]; return t.Mtl + ":" + t.Index; };
				foreach( int c in Order ) { if( c != nWas + 1 ) { if( nRun >= 0 ) sb.AppendFormat( " {0}..{1} ({2}..{3})\n", nRun, nWas, Of( nRun ), Of( nWas ) ); nRun = c; } nWas = c; }
				if( nRun >= 0 ) sb.AppendFormat( " {0}..{1} ({2}..{3})\n", nRun, nWas, Of( nRun ), Of( nWas ) );
				Console.Write( sb );
			}
			return 0;
		}
	}
}
