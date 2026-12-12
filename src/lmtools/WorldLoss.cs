//////////////////////////////////////////////////////////////////////////////////////
// WorldLoss.cs - what pasm leaves out of a compiled world: a Max-exported .wld against
//   the same world in a master file.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// wldloss <mst> <report> <wld folder> [<older wld folder> ...]
//   For each .wld in the first folder (each name taken from the last folder that has it,
//   so backups of edited sources can be listed after), against the master file's world:
//   - lights: the source's by kind (*onlylm 0x10, *lm 0x20 without 0x10, engine-only),
//     which of them the compiled world keeps (by type and position);
//   - objects: NO_LM_USE (0x8000), not STATIC (0x1), and what the compiled placement
//     carries for each (lightmaps, colour streams);
//   - materials: star commands pasm drops (DO_NOT_BLOCK_LM 0x40, NO_LM_USE 0x20,
//     DO_NOT_LM 0x04, VERT_RADIOSITY 0x80, area lights LightRGBI), in either flags word.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/13/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Unpasm {

	static class WorldLoss {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		static double _Dist( Vec3 a, Vec3 b ) {
			double dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
			return Math.Sqrt( dx * dx + dy * dy + dz * dz );
		}

		static string _Kind( uint nFlags ) {
			if( (nFlags & 0x10) != 0 ) return "onlylm";
			if( (nFlags & 0x20) != 0 ) return "lm";
			return "engine";
		}

		public static int Run( string[] asArgs ) {
			string sReport = asArgs[2];
			List<string> Folders = asArgs.Skip( 3 ).ToList();
			StringBuilder S = new StringBuilder();
			var Totals = new Dictionary<string, int>();
			Action<string, int> Add = ( k, n ) => { int v; Totals.TryGetValue( k, out v ); Totals[k] = v + n; };

			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( string sFile in Directory.GetFiles( Folders[0], "*.wld" ).OrderBy( x => x, StringComparer.OrdinalIgnoreCase ) ) {
					string sName = Path.GetFileName( sFile );
					string sSource = sFile;
					for( int i = Folders.Count - 1; i > 0; i-- ) {
						string s = Path.Combine( Folders[i], sName );
						if( File.Exists( s ) ) { sSource = s; break; }
					}
					string sBase = Path.GetFileNameWithoutExtension( sName );
					MstEntry e = Master.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sBase, StringComparison.OrdinalIgnoreCase ) );
					if( e == null ) { S.AppendLine( sName + ": not in the master file" ); continue; }
					ApeFile f = ApeFile.Read( File.ReadAllBytes( sSource ) );
					XbWorld w = XbWorld.Read( Master.Read( e ) );
					List<XbLight> Kept = w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).ToList();

					S.AppendFormat( "== {0} ({1})\r\n", sBase, sSource == sFile ? "current" : Path.GetFileName( Path.GetDirectoryName( sSource ) ) );

					// Lights...
					var Counts = new Dictionary<string, int[]>();		// kind/type -> source, kept
					bool[] abUsed = new bool[Kept.Count];
					foreach( ApeLight l in f.Lights ) {
						int nBest = -1; double fBest = 0.05;
						for( int i = 0; i < Kept.Count; i++ ) {
							if( abUsed[i] || Kept[i].Type != l.Type ) continue;
							double d = _Dist( Kept[i].Influence.Pos, l.Sphere.Pos );
							if( d < fBest ) { fBest = d; nBest = i; }
						}
						if( nBest >= 0 ) abUsed[nBest] = true;
						string sKey = _Kind( l.Flags ) + " type " + l.Type;
						int[] c; if( !Counts.TryGetValue( sKey, out c ) ) Counts[sKey] = c = new int[2];
						c[0]++; if( nBest >= 0 ) c[1]++;
						Add( "lights " + sKey + " source", 1 ); if( nBest >= 0 ) Add( "lights " + sKey + " kept", 1 );
					}
					S.AppendFormat( "  lights: source {0}, compiled {1} ({2} unmatched)\r\n", f.Lights.Count, Kept.Count, abUsed.Count( b => !b ) );
					foreach( var kv in Counts.OrderBy( k => k.Key ) ) S.AppendFormat( "    {0,-20} {1,4} in source, {2,4} kept\r\n", kv.Key, kv.Value[0], kv.Value[1] );
					foreach( ApeLight l in f.Lights.Where( l => (l.Flags & 0x10) != 0 ) ) {
						S.AppendFormat( IC, "    stripped {0,-16} type {1} flags 0x{2:x} ({3:0.#}, {4:0.#}, {5:0.#}) r {6:0.#} rgb {7:0.##}/{8:0.##}/{9:0.##} x{10:0.##} spot {11:0.#}/{12:0.#}\r\n",
							l.Name, l.Type, l.Flags, l.Sphere.Pos.X, l.Sphere.Pos.Y, l.Sphere.Pos.Z, l.Sphere.Radius, l.Color.X, l.Color.Y, l.Color.Z, l.Intensity, l.SpotInner, l.SpotOuter );
					}

					// Objects...
					List<XbShapeInit> Placed = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && s.MeshName != null ).ToList();
					bool[] abPlaced = new bool[Placed.Count];
					int nObj = 0, nNoLM = 0, nDyn = 0, nNoLMMatched = 0, nNoLMLit = 0, nNoLMStream = 0, nStaticLMs = 0, nStaticStreams = 0, nStaticNone = 0, nStaticMatched = 0;
					var NoLMFlags = new Dictionary<uint, int>();
					foreach( ApeObject o in f.Objects ) {
						nObj++;
						int nBest = -1; double fBest = 0.05;
						for( int i = 0; i < Placed.Count; i++ ) {
							if( abPlaced[i] || !string.Equals( Placed[i].MeshName, o.Name, StringComparison.OrdinalIgnoreCase ) ) continue;
							double d = _Dist( Placed[i].Mtx.Pos, o.Orientation.Pos );
							if( d < fBest ) { fBest = d; nBest = i; }
						}
						if( nBest >= 0 ) abPlaced[nBest] = true;
						XbShapeInit p = nBest >= 0 ? Placed[nBest] : null;
						bool bLMs = p != null && p.LightMaps.Any( x => !string.IsNullOrEmpty( x ) ), bStreams = p != null && p.ColorStreams.Count > 0;
						if( (o.Flags & 0x1) == 0 ) nDyn++;
						if( (o.Flags & 0x8000) != 0 ) {
							nNoLM++;
							if( p != null ) {
								nNoLMMatched++; if( bLMs ) nNoLMLit++; if( bStreams ) nNoLMStream++;
								int v; NoLMFlags.TryGetValue( p.MeshInstFlags, out v ); NoLMFlags[p.MeshInstFlags] = v + 1;
							}
						} else if( (o.Flags & 0x1) != 0 && p != null ) {
							nStaticMatched++;
							if( bLMs ) nStaticLMs++; else if( bStreams ) nStaticStreams++; else nStaticNone++;
						}
					}
					S.AppendFormat( "  objects: {0} (placed meshes compiled {1}); not STATIC {2}; NO_LM_USE {3} ({4} matched: {5} with lightmaps, {6} with colour streams; inst flags {7})\r\n",
						nObj, Placed.Count, nDyn, nNoLM, nNoLMMatched, nNoLMLit, nNoLMStream,
						string.Join( " ", NoLMFlags.Select( kv => string.Format( "0x{0:x}x{1}", kv.Key, kv.Value ) ) ) );
					S.AppendFormat( "    static, in the bake: {0} matched: {1} lightmapped, {2} colour streams, {3} neither\r\n", nStaticMatched, nStaticLMs, nStaticStreams, nStaticNone );
					Add( "objects", nObj ); Add( "objects NO_LM_USE", nNoLM ); Add( "objects NO_LM_USE with colour streams", nNoLMStream );
					Add( "objects NO_LM_USE with lightmaps", nNoLMLit ); Add( "objects static none", nStaticNone ); Add( "objects static matched", nStaticMatched );

					// Materials...
					int nMats = 0, nBlock = 0, nNoUse = 0, nNotIn = 0, nVR = 0, nArea = 0, nNoDraw = 0;
					var BlockNames = new List<string>();
					foreach( ApeSegment s in f.Segments ) foreach( ApeMaterial m in s.Materials ) {
						nMats++;
						uint n = m.Flags | m.Commands.Flags;
						if( (n & 0x40) != 0 ) { nBlock++; if( BlockNames.Count < 12 ) BlockNames.Add( s.Name + ":" + (m.Layers.Count > 0 ? m.Layers[0].Texnames[0] : "") ); }
						if( (n & 0x20) != 0 ) nNoUse++;
						if( (n & 0x04) != 0 ) nNotIn++;
						if( (n & 0x80) != 0 ) nVR++;
						if( (n & 0x01) != 0 ) nNoDraw++;
						if( m.Commands.LightI != 0 && (m.Commands.LightR + m.Commands.LightG + m.Commands.LightB) != 0 ) {
							nArea++;
							S.AppendFormat( IC, "    area light: {0} {1} rgbi {2}/{3}/{4}/{5}\r\n", s.Name, m.Layers.Count > 0 ? m.Layers[0].Texnames[0] : "", m.Commands.LightR, m.Commands.LightG, m.Commands.LightB, m.Commands.LightI );
						}
					}
					S.AppendFormat( "  materials {0}: nolmblock {1}, nolmuse {2}, notinlm {3}, vertrad {4}, area lights {5}, no-draw {6}\r\n", nMats, nBlock, nNoUse, nNotIn, nVR, nArea, nNoDraw );
					if( BlockNames.Count > 0 ) S.AppendFormat( "    nolmblock e.g. {0}\r\n", string.Join( ", ", BlockNames ) );
					Add( "materials", nMats ); Add( "materials nolmblock", nBlock ); Add( "materials nolmuse", nNoUse ); Add( "materials notinlm", nNotIn );
					Add( "materials vertrad", nVR ); Add( "materials area lights", nArea );
					Console.WriteLine( "{0}: lights {1} -> {2}, objects {3} (nolmuse {4}), materials {5} (nolmblock {6}, area {7})", sBase, f.Lights.Count, Kept.Count, nObj, nNoLM, nMats, nBlock, nArea );
				}
			}
			S.AppendLine( "== totals" );
			foreach( var kv in Totals.OrderBy( k => k.Key ) ) S.AppendFormat( "  {0,-45} {1}\r\n", kv.Key, kv.Value );
			File.WriteAllText( sReport, S.ToString() );
			return 0;
		}
	}
}
