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
		// wldkinds -diff <a.wld> <b.wld>: two recovered worlds of one decompile, material by material: how many triangles are in another
		// place, start at another corner or lie on other corners, and which materials' settings differ...
		static int _Diff( string sA, string sB ) {
			ApeFile a = ApeFile.Read( File.ReadAllBytes( sA ) ), b = ApeFile.Read( File.ReadAllBytes( sB ) );
			Func<Vec3, string> P = v => v.X.ToString( "R" ) + "," + v.Y.ToString( "R" ) + "," + v.Z.ToString( "R" );
			for( int s = 0; s < a.Segments.Count; s++ ) {
				ApeSegment x = a.Segments[s], y = b.Segments[s];
				if( x.Materials.Count != y.Materials.Count || x.Verts.Count != y.Verts.Count ) Console.WriteLine( "{0}: materials {1} / {2}, vertices {3} / {4}", x.Name, x.Materials.Count, y.Materials.Count, x.Verts.Count, y.Verts.Count );
				int nVerts = Enumerable.Range( 0, Math.Min( x.Verts.Count, y.Verts.Count ) ).Count( i => { BinWriter W = new BinWriter(), W2 = new BinWriter(); x.Verts[i].Write( W ); y.Verts[i].Write( W2 ); return !W.ToArray().SequenceEqual( W2.ToArray() ); } );
				if( nVerts > 0 ) Console.WriteLine( "{0}: {1} vertices differ", x.Name, nVerts );
				for( int m = 0; m < Math.Min( x.Materials.Count, y.Materials.Count ); m++ ) {
					ApeMaterial p = x.Materials[m], q = y.Materials[m]; int nTurn = 0, nOther = 0, nSame = 0; string sAt = "";
					if( p.NumIndices != q.NumIndices ) { Console.WriteLine( "{0} material {1}: {2} / {3} indices", x.Name, m, p.NumIndices, q.NumIndices ); continue; }
					for( int t = 0; t < p.NumIndices / 3; t++ ) {
						string[] f = Enumerable.Range( 0, 3 ).Select( k => P( x.Verts[(int)x.Indices[(int)p.FirstIndex + t * 3 + k]].Pos ) ).ToArray(), g = Enumerable.Range( 0, 3 ).Select( k => P( y.Verts[(int)y.Indices[(int)q.FirstIndex + t * 3 + k]].Pos ) ).ToArray();
						if( f.SequenceEqual( g ) ) { nSame++; continue; }
						if( f.OrderBy( v => v ).SequenceEqual( g.OrderBy( v => v ) ) ) nTurn++; else nOther++;
						if( sAt.Length < 60 ) sAt += " " + t;
					}
					if( nTurn + nOther > 0 ) Console.WriteLine( "{0} material {1} ({2}, flags {3:x}, two-sided {4}): of {5} triangles {6} from another corner, {7} another triangle:{8}", x.Name, m, p.Layers[0].Texnames[0], p.Flags | p.Commands.Flags, p.Layers[0].TwoSided, p.NumIndices / 3, nTurn, nOther, sAt );
				}
			}
			return 0;
		}

		// wldkinds -twice <folder of .ape>: segments holding two or more materials pasm makes one of (KongMatProperties_t::Equals)...
		static int _Twice( string sDir ) {
			int nFiles = 0, nSegs = 0, nHit = 0;
			foreach( string sFile in Directory.GetFiles( sDir, "*.ape" ) ) {
				ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) ); nFiles++;
				foreach( ApeSegment sg in f.Segments ) {
					nSegs++;
					foreach( var g in sg.Materials.Select( ( m, i ) => Tuple.Create( m, i ) ).GroupBy( x => KindOrder.FullKey( x.Item1 ) ).Where( g => g.Count() > 1 ) ) {
						nHit++;
						Console.WriteLine( "{0} {1}: materials {2} ({3}, flags {4:x}, two-sided {5}, {6} triangles)", Path.GetFileNameWithoutExtension( sFile ), sg.Name, string.Join( " ", g.Select( x => x.Item2 ) ), g.First().Item1.Layers[0].Texnames[0], g.First().Item1.Flags | g.First().Item1.Commands.Flags, g.First().Item1.Layers[0].TwoSided, string.Join( "+", g.Select( x => x.Item1.NumIndices / 3 ) ) );
					}
				}
			}
			Console.WriteLine( "{0} files, {1} segments, {2} groups of materials pasm merges", nFiles, nSegs, nHit );
			return 0;
		}

		static void Leaves( string sWorld, XbWorld w ) {
			int nLeaves = 0, nPkUp = 0, nPkDown = 0, nInUp = 0, nInDown = 0;
			for( int v = 0; v < w.Meshes.Count; v++ ) {
				XbMesh m = w.Meshes[v]; var Of = new Dictionary<string, int>();
				for( int k = 0; k < m.Materials.Count; k++ ) for( int c = 0; c < m.Materials[k].Clusters.Count; c++ ) foreach( int[] t in m.Triangles( m.Materials[k].Clusters[c] ) ) { string q = m.Materials[k].Clusters[c].VB + "/" + Decompile._RotKey( t[0], t[1], t[2] ); if( !Of.ContainsKey( q ) ) Of[q] = k * 10 + c; else if( Of[q] != k * 10 + c ) Of[q] = -2; }
				Func<XbCollTri, int> M = t => { int n; return Of.TryGetValue( t.VB + "/" + Decompile._RotKey( t.Idx[0], t.Idx[2], t.Idx[1] ), out n ) ? n : -1; };
				foreach( var L in m.CollTris.GroupBy( t => new { t.Tree, t.Node } ) ) {
					nLeaves++; int nPrev = -1; string s = "";
					foreach( var P in L.GroupBy( t => t.Packet ).OrderBy( p => p.Key ) ) {
						var S = P.OrderBy( t => t.Order ).Select( M ).ToList();
						s += string.Format( " [{0:x}/{1:x} vb{2}:{3}]", P.First().Mask, P.First().Type, P.First().VB, string.Join( ",", S.Select( ( x, i ) => i > 0 && S[i - 1] == x ? "" : x.ToString() ).Where( x => x != "" ) ) );
						for( int i = 1; i < S.Count; i++ ) if( S[i] >= 0 && S[i - 1] >= 0 && S[i] != S[i - 1] ) { if( S[i] > S[i - 1] ) nInUp++; else nInDown++; }
						if( nPrev >= 0 && S[0] >= 0 && S[0] != nPrev ) { if( S[0] > nPrev ) nPkUp++; else nPkDown++; }
						nPrev = S[0];
					}
					if( KindOrder.s_bSay ) Console.WriteLine( "  {0} leaf {1}:{2}", v, L.Key.Node, s );
				}
			}
			Console.WriteLine( "{0}: {1} leaves; packets' first triangles by material: {2} up, {3} down; within packets {4} up, {5} down", sWorld, nLeaves, nPkUp, nPkDown, nInUp, nInDown );
		}

		public static int Run( string[] asArgs ) {
			if( asArgs.Length == 3 && asArgs[1] == "-twice" ) return _Twice( asArgs[2] );
			if( asArgs.Length == 4 && asArgs[1] == "-diff" ) return _Diff( asArgs[2], asArgs[3] );
			bool bAll = KindOrder.s_bSay = asArgs.Contains( "-v" );
			int nOut = Array.IndexOf( asArgs, "-out" );
			string sOut = nOut > 0 ? asArgs[nOut + 1] : null;
			if( nOut > 0 ) { asArgs = asArgs.Where( ( x, i ) => i != nOut && i != nOut + 1 ).ToArray(); Directory.CreateDirectory( sOut ); }
			bool bLeaf = asArgs.Contains( "-leaf" ); asArgs = asArgs.Where( x => x != "-leaf" ).ToArray();
			bool bUndrawn = asArgs.Contains( "-undrawn" ); asArgs = asArgs.Where( x => x != "-undrawn" ).ToArray();
			bool bCast = asArgs.Contains( "-forecast" );
			asArgs = asArgs.Where( x => x != "-forecast" ).ToArray();
			int nStrips = Array.IndexOf( asArgs, "-strips" );
			StreamWriter Tsv = nStrips > 0 ? new StreamWriter( asArgs[nStrips + 1] ) : null;
			if( nStrips > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nStrips && i != nStrips + 1 ).ToArray();
			bool bCorners = asArgs.Contains( "-corners" ); asArgs = asArgs.Where( x => x != "-corners" ).ToArray();
			bool bDirect = asArgs.Contains( "-direct" );
			asArgs = asArgs.Where( x => x != "-direct" ).ToArray();
			int nSearch = Array.IndexOf( asArgs, "-search" ), nMax = nSearch > 0 ? int.Parse( asArgs[nSearch + 1] ) : 0;
			if( nSearch > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nSearch && i != nSearch + 1 ).ToArray();
			// (-novols <n,n,...>: the volumes the search leaves alone, those where lmpack found a chart moved)
			int nNo = Array.IndexOf( asArgs, "-novols" );
			HashSet<int> No = nNo > 0 ? new HashSet<int>( asArgs[nNo + 1].Split( new[] { ',' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ) ) : null;
			if( nNo > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nNo && i != nNo + 1 ).ToArray();
			// (-lines <file>: with -search, a recovered world left as it is and its lists put right written as "#! listorder" lines, <world>\t<line>; -lists <key,...>: these alone)
			int nLines = Array.IndexOf( asArgs, "-lines" ); string sLines = nLines > 0 ? asArgs[nLines + 1] : null;
			if( nLines > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nLines && i != nLines + 1 ).ToArray();
			int nLists = Array.IndexOf( asArgs, "-lists" ); HashSet<string> OnlyLists = nLists > 0 ? new HashSet<string>( asArgs[nLists + 1].Split( ',' ) ) : null;
			if( nLists > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nLists && i != nLists + 1 ).ToArray();
			KindOrder.AskBoth = asArgs.Contains( "-both" ); asArgs = asArgs.Where( x => x != "-both" ).ToArray();
			bool bNoCharts = asArgs.Contains( "-nocharts" ); asArgs = asArgs.Where( x => x != "-nocharts" ).ToArray();
			var Want = new HashSet<string>( asArgs.Skip( 3 ).Where( x => x != "-v" ), StringComparer.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) ) {
				foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
					string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" );
					if( !File.Exists( sFile ) ) continue;
					XbWorld w = XbWorld.Read( M, e );
					ApeFile f = ApeFile.Read( File.ReadAllBytes( sFile ) );
					if( Tsv != null ) { Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Strips( f, w, Tsv, e.Base ) ); Tsv.Flush(); continue; }
					if( bLeaf ) { Leaves( e.Base, w ); continue; }
					if( bUndrawn ) { Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Undrawn( f, w ) ); continue; }
					if( bCast ) { Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Forecast( f, w ) ); continue; }
					if( sLines != null ) {
						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Search( f, w, nMax, No, bNoCharts ? null : LightPack.Scorer( f, Path.ChangeExtension( sFile, ".aid" ), M, w ), 12, L => File.AppendAllLines( sLines, L.Select( x => e.Base.ToLowerInvariant() + "\t" + x ) ), OnlyLists ) );
						continue;
					}
					if( sOut != null ) {
						if( bDirect ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Direct( f, w ) );
						if( bCorners ) { Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Corners( f, w ) ); Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Regroup( f, w ) ); Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Undrawn( f, w ) ); }
						Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Apply( f, w, bCorners ) );
						if( nMax > 0 ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Search( f, w, nMax, No, LightPack.Scorer( f, Path.ChangeExtension( sFile, ".aid" ), M, w ) ) );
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
