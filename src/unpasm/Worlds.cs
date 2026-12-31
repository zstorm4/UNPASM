//////////////////////////////////////////////////////////////////////////////////////
// Worlds.cs - step 3: every world of the master as a .wld and .aid, with its recovery data put back.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/01/26 Claude      Created for the shipping build from the development unpasm's Program.cs (worlds --recover).
// 12/10/26 Claude      From the development unpasm (12/09): "#! orderwind", "#! u1tag", "#! backs", "#! uncut".
// 12/10/26 Claude      The data file's triangle edits made on one world in memory (ApeTris.Apply), not each through temp files.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class Worlds {
		// A scene's level: its name's first letters and digits (wecdsn for WECDsneak02.max)...
		const int _SCENE_FAMILY_CHARS = 6;
		static string _SceneFamily( string sName ) {
			string s = new string( sName.ToLowerInvariant().Where( ch => (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') ).ToArray() );
			return s.Length >= _SCENE_FAMILY_CHARS ? s.Substring( 0, _SCENE_FAMILY_CHARS ) : s;
		}

		// A .max scene's colors, read once (several worlds share a level's scenes); null if it can't be read...
		static MaxColors _LoadScene( string sPath, Dictionary<string, MaxColors> Loaded ) {
			MaxColors c;
			if( !Loaded.TryGetValue( sPath, out c ) ) {
				try {
					c = new MaxColors( sPath );
				} catch( Exception e ) {
					Console.Error.WriteLine( "unpasm: {0}: {1}", sPath, e.Message );
					c = null;
				}
				Loaded[sPath] = c;
			}
			return c;
		}

		// sArt: the art folder (--art), or null.  Its .max scenes give the art's vertex colours to a world whose data file
		// has none ("#! colors")...
		public static HashSet<string> Only;		// (these worlds alone, when set: GcAdd.cs)

		public static int Run( string sMst, string sOut, string sArt ) {
			Dictionary<string, string> MaxScenes = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			if( sArt != null ) {
				// The art's .max scenes: a world's is the one named as it is...
				foreach( string sFile in Directory.EnumerateFiles( sArt, "*.max", SearchOption.AllDirectories ) ) {
					MaxScenes[Path.GetFileNameWithoutExtension( sFile )] = sFile;
				}
			}
			int nWritten = 0, nFailed = 0;
			List<string> Twice = new List<string>();		// (the worlds that need a second compile: SecondCompile.cs)
			Dictionary<string, MaxColors> LoadedScenes = new Dictionary<string, MaxColors>( StringComparer.OrdinalIgnoreCase );
			List<string> NoData = new List<string>();
			using( Mst Master = new Mst( sMst ) ) {
				Dictionary<string, int[]> Sizes = LightMapSettings.LightMapSizes( Master );
				List<MstEntry> Entries = Master.Entries.Where( e => e.Ext == "wld" && (Only == null || Only.Contains( e.Base )) ).ToList();
				foreach( MstEntry Entry in Entries ) {
					try {
						string sWorld = Entry.Base.ToLowerInvariant();
						Program.Progress( nWritten + nFailed, Entries.Count, "{0} ({1} of {2})", sWorld, nWritten + nFailed + 1, Entries.Count );
						string sDir = Path.Combine( sOut, "Worlds", sWorld );
						Directory.CreateDirectory( sDir );
						// (the .wld and its .aid where the layout puts them, pasmlayout.csv by default: the top of pasm's local
						// folder; the reports beside them stay in Worlds\<world>\)
						string sWldDir = Path.Combine( sOut, OutLayout.Folder( sWorld + ".wld", Path.Combine( "Worlds", sWorld ) ) );
						Directory.CreateDirectory( sWldDir );
						XbWorld w = XbWorld.Read( Master, Entry );
						if( SecondCompile.Needs( w ) ) Twice.Add( sWorld );
						// (the world's data file: the lightmap-only lights, sky, ambient floor, non-blocking occluders, art colours,
						// triangle order.  None for these bytes: the world as the master alone gives it, and the user is told)
						LmRecovery Rec = LmRecovery.FromStore( w, Entry.Base, LmRecovery.KeyBytes( Master, Entry ) );
						if( Rec == null ) {
							NoData.Add( sWorld );
							Console.Error.WriteLine( "unpasm: {0}: no recovery data for this world's bytes in {1}: written from the mst alone (pasm's bake of it will lack its lightmap-only lights)", sWorld, DataFiles.Worlds );
						}
						DecompileWorld.Result r = LmRecovery.DecompileWith( w, sWorld, Rec );
						if( Decompile.TurnFoldTris > 0 ) r.Warnings.Insert( 0, string.Format( "turnfold: {0} two-sided triangles in {1} materials kept by their fronts", Decompile.TurnFoldTris, Decompile.TurnFoldCount ) );
						if( Rec != null ) Console.WriteLine( "{0,-14} recovered: {1}", sWorld, Rec.Report[0] );
						// (the materials the vertex radiosity tests split, by segment name and material index before any edit)
						var VrSplits = Decompile.VrSplits.Select( x => Tuple.Create( x.Seg.Name, x.Seg.Materials.IndexOf( x.Mtl ), x.Under, x.Floor ) ).Where( x => x.Item2 >= 0 ).ToList();
						Decompile.VrSplits.Clear();
						// Vertex radiosity colors: the shipped ones to a side file, the art's back from the .max scenes if
						// there are any: the one named as the world, and the level's other versions (scenes whose names,
						// letters and digits only, start as the world's does: WECDsneak03 for wecdsneak02, WESS_Stat01
						// for wessstatn01)...
						string sMax;
						MaxColors Max = MaxScenes.TryGetValue( sWorld, out sMax ) ? _LoadScene( sMax, LoadedScenes ) : null;
						string sFamily = _SceneFamily( sWorld );
						List<MaxColors> Candidates = sFamily.Length < _SCENE_FAMILY_CHARS ? new List<MaxColors>()
							: MaxScenes.Values.Distinct( StringComparer.OrdinalIgnoreCase ).Where( p => _SceneFamily( Path.GetFileNameWithoutExtension( p ) ) == sFamily && !p.Equals( sMax, StringComparison.OrdinalIgnoreCase ) )
								.OrderBy( p => p, StringComparer.OrdinalIgnoreCase ).Select( p => _LoadScene( p, LoadedScenes ) ).Where( c => c != null ).ToList();
						// (a stored answer with the art's colours in it answers for them: the scenes aren't asked)
						bool bStoredColors = Rec != null && Rec.ColorLines.Count > 0;
						DecompileWorld.ColorResult Colors = DecompileWorld.RestoreArtColors( r.Ape, bStoredColors ? null : Max, bStoredColors ? new List<MaxColors>() : Candidates );
						File.WriteAllText( Path.Combine( sDir, sWorld + "_vertrad.txt" ), Colors.Baked );
						if( Colors.Vertices > 0 ) {
							r.Warnings.Insert( 0, Colors.Primary == null ? string.Format( "{0} vertex radiosity vertices keep their baked colors (no .max)", Colors.Vertices )
								: string.Format( "vertex radiosity colors from {0}{1}: {2} by UV, {10} by triangle, {13} by fit, {3} from other scenes, {4} by neighbor, {5} by material, {6} unknown of {7}{8}{9}; {11} of {12} proposed colors brighter than shipped left out ({14} other-scene materials refused)",
									Path.GetFileName( Colors.Primary.Path ),
									Colors.ByOther.Count > 0 ? " (+ " + string.Join( ", ", Colors.ByOther.OrderByDescending( p => p.Value ).Select( p => p.Key + " " + p.Value ) ) + ")" : "",
									Colors.FromMax, Colors.FromOther, Colors.FromNeighbor, Colors.FromMaterial, Colors.Unknown, Colors.Vertices, Colors.FlipV ? " (V flipped)" : "", Colors.Ambiguous > 0 ? string.Format( "; {0} not placed have a UV the scene colors two ways", Colors.Ambiguous ) : "", Colors.FromTriangle, Colors.Brighter, Colors.Checked, Colors.FromFit, Colors.ScenesRejected ) );
						}
						// (colours from the art's scenes are an input of pasm's bake, light + art, that the data files did not have)
						if( !bStoredColors && Colors.Vertices > 0 && Colors.Primary != null ) {
							Program.ArtWarn( true, 1, string.Format( "world {0}.wld: {1} vertex radiosity vertices' art colours from the art's scene {2}; without --art they keep retail's baked colours. pasm bakes light + these colours into its vertex-lit surfaces.",
								sWorld, Colors.Vertices, Path.GetFileName( Colors.Primary.Path ) ) );
						}
						if( Colors.Primary == null ) Decompile.SetVrCorners( false );		// (Decompile.VrRule: vertex radiosity corners black)
						if( bStoredColors ) r.Warnings.Insert( 0, string.Format( "{0} vertex radiosity vertices' art colors from the stored answer", LmData.ApplyColors( r.Ape, Rec.ColorLines ) ) );
						Decompile.SetVrCorners( true );			// (Decompile.VrRule: painted corners as retail has them)
						// (a stored answer made by lmdata: flags of lights the compiled world keeps, then its triangle edits, each through
						// apetris as it was made by hand; its .aid lines over the measured ones)
						if( Rec != null ) LmData.ApplyLightFixes( r.Ape, Rec.LightFixes );
						double fMetricBefore = -1;
						if( Rec != null && Rec.Walk.Count > 0 ) {
							// (the budget stays the pieces' area metric, which is what pasm sums over its own cut triangles)
							int nTrisWalk;
							fMetricBefore = LmData.SourceAreaMetric( r.Ape, out nTrisWalk );
							VrSplits.Clear();
							r.Warnings.Insert( 0, LmWalk.Apply( r.Ape, Rec.Walk ) );
						}
						// (where an edit cuts triangles, the triangles there were before the edits: ApplyOrder tells the pieces by them)
						ApeTris.SteppedFrom.Clear();
						HashSet<string> BeforeEdits = Rec != null && Rec.TriEdits.Any( x => x.StartsWith( "-nolmblockcut " ) ) ? LmData.TriKeys( r.Ape ) : null;
						if( (Rec != null && Rec.TriEdits.Count > 0) || VrSplits.Count > 0 ) {
							// (all the edits on one copy of the world in memory: the world written and read back once, checked to rewrite
							// byte for byte; until 12/10 each edit went through two temp files, ten times slower with today's data)...
							string sEditName = sWorld + " edit";
							byte[] aBefore = r.Ape.Write();
							ApeFile fNow = ApeFile.Read( aBefore );
							if( !aBefore.SequenceEqual( fNow.Write() ) ) throw new Exception( sWorld + ": the decompiled world doesn't rewrite byte for byte; no triangle edits made" );
							foreach( string sEdit in Rec != null ? Rec.TriEdits : new List<string>() ) {
								try {
									ApeTris.Apply( fNow, new[] { "apetris", "", "" }.Concat( sEdit.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ).ToArray(), sEditName, true );
								} catch( Exception e ) { throw new Exception( "triangle edit failed: " + sEdit + " (" + e.Message + ")" ); }
							}
							// (then the vertex radiosity splits: each material's triangles that are not under the floor into a *vertrad copy)
							foreach( var Split in VrSplits ) {
								ApeSegment sgNow = fNow.Segments.First( x => x.Name == Split.Item1 );
								ApeMaterial mNow = sgNow.Materials[Split.Item2];
								var Lit = new List<int>();
								for( int t = 0; t * 3 + 2 < mNow.NumIndices; t++ ) {
									int n = (int)mNow.FirstIndex + t * 3;
									if( !Split.Item3.Contains( LmData.TriKey( sgNow.Verts[(int)sgNow.Indices[n]].Pos, sgNow.Verts[(int)sgNow.Indices[n + 1]].Pos, sgNow.Verts[(int)sgNow.Indices[n + 2]].Pos ) ) ) Lit.Add( t );
								}
								if( Lit.Count == 0 || Lit.Count * 3 == mNow.NumIndices ) continue;
								uint nTrisBefore = mNow.NumIndices / 3;
								try {
									ApeTris.Apply( fNow, new[] { "apetris", "", "", "-vertrad", Split.Item1, Split.Item2.ToString(), string.Join( ",", Lit ) }, sEditName, true );
								} catch( Exception e ) { throw new Exception( "vertex radiosity split failed: " + Split.Item1 + " " + Split.Item2 + " (" + e.Message + ")" ); }
								r.Warnings.Insert( 0, string.Format( "{0} material {1}: {2} triangles under the ambient floor {3}/{4}/{5} kept as art, {6} into a *vertrad copy", Split.Item1, Split.Item2, nTrisBefore - Lit.Count, Split.Item4[0], Split.Item4[1], Split.Item4[2], Lit.Count ) );
							}
							r.Ape = ApeFile.Read( fNow.Write() );
						}
						// (and the source's triangle order, after the triangle edits, which name triangles by their place in the
						// decompiled order: pasm seeds its lightmap charts in source order)
						// (and, where the data file has kind places ("#! mtlorder", from the designers' source), each segment's
						// materials in the order of their kinds' first places in the designers' walk, which is pasm's order inside every
						// volume)
						// ("#! orderwind": a face and its back each take the place whose compiled triangle winds as it does)
						LmData.OrderWind = Rec != null && Rec.OrderWind;
						if( Rec != null && Rec.Order.Count > 0 ) r.Warnings.Insert( 0, LmData.ApplyOrder( r.Ape, w, Rec.Order, false, Rec.MtlOrder, BeforeEdits ) );
						// (and, where the answer says so ("#! snapcells"), each vertex stepped back to its own side of the vis cell planes,
						// last of all; the budget below is the unsnapped source's, as worker 2's candidate had it)
						if( Rec != null && Rec.SnapCells != null ) {
							int nTrisBefore;
							fMetricBefore = LmData.SourceAreaMetric( r.Ape, out nTrisBefore );
							r.Warnings.Insert( 0, LmData.SnapCells( r.Ape, Rec.SnapCells ) );
						}
						// (and every material whose base layer has no name in LIGHTMAP_SLOT gets its segment's there: pasm's
						// KongMatProperties_t::Equals compares every texture slot, so our lightmapped materials, named by their volume's
						// lightmap, never merge across volumes, while unlit ones (DO_NOT_LM, vertex radiosity) merged world-wide and took
						// a place in each volume's material sequence ahead of its lit ones, which retail's atlas shows they did not have;
						// only where the data file says so ("#! u1tag"))...
						if( Rec != null && Rec.U1Tag && !Rec.Kinds ) {
							int nTagged = LmData.TagUnlitSlot( r.Ape );
							if( nTagged > 0 ) r.Warnings.Insert( 0, string.Format( "{0} materials without a lightmap name tagged with their segment's", nTagged ) );
						}
						// (and, only where the data file says so ("#! backs"), two-sided materials' backs written out in the order pasm cut
						// them from the designers' triangles, after the order lines; the budget below counts them as written)...
						if( Rec != null && Rec.Backs.Count > 0 ) r.Warnings.Insert( 0, LmData.WriteBacks( r.Ape, Rec.Backs ) );
						// (and, only where the data file says so ("#! uncut" [oneseg | topo]), the cut pieces put back together, last of all; the
						// budget stays the pieces' area metric, which is what pasm sums over its own cut triangles)...
						if( Rec != null && Rec.Uncut ) {
							if( fMetricBefore < 0 ) { int nTrisUncut; fMetricBefore = LmData.SourceAreaMetric( r.Ape, out nTrisUncut ); }
							r.Warnings.Insert( 0, LmUncut.ApplyFrom( r.Ape, w, Rec ) );
						}
						r.Ape.DropFlatMaterials();
						// (and, only where the data file says so ("#! kinds" [direct]), the materials as pasm's one kong segment had them,
						// last of all: KindOrder.cs.  The budget stays the one of the source before it: the same triangles in another order)...
						if( Rec != null && (Rec.Kinds || Rec.ListCorners || Rec.ListOrder.Count > 0) ) {
							if( fMetricBefore < 0 ) { int nTrisKinds; fMetricBefore = LmData.SourceAreaMetric( r.Ape, out nTrisKinds ); }
							foreach( string sKinds in KindOrder.Step( r.Ape, w, Rec.Kinds, Rec.KindsDirect, Rec.ListCorners, Rec.ListOrder ) ) r.Warnings.Insert( 0, sKinds );
						}
						File.WriteAllBytes( Path.Combine( sWldDir, sWorld + ".wld" ), Rec != null ? Rec.Finish( r.Ape.Write(), sWorld ) : r.Ape.Write() );
						// (the budget for retail's sample size, from this source's own area metric as pasm sums it: the compiled world's
						// corners are in another order, and its sum gave Rocket 1 13.1 units a lumel where retail has 13.3)
						LightMapSettings Lms = LightMapSettings.Measure( w, Sizes );
						Lms.Detail = LightMapSettings.DetailOf( Entry );
						if( Lms.HasLightMaps ) {
							int nSrcTris;
							Lms.AreaMetric = LmData.SourceAreaMetric( r.Ape, out nSrcTris );
							if( fMetricBefore >= 0 ) Lms.AreaMetric = fMetricBefore;
							LightMapSettings.BudgetRange( Lms.AreaMetric, Lms.BaseSampleSize, out Lms.MBMin, out Lms.MBMax );
							// (the middle of the range, not a round value at its edge: a budget at the edge moved a step between CPUs)
							Lms.MB = double.IsInfinity( Lms.MBMax ) ? LightMapSettings.RoundIn( Lms.MBMin, Lms.MBMax ) : Math.Round( (Lms.MBMin + Lms.MBMax) / 2, 3 );
						}
						File.WriteAllText( Path.Combine( sWldDir, sWorld + ".aid" ), LmData.ApplyAid( Lms.ToAid() + (Rec != null ? Rec.SkyAid() : ""), Rec != null ? Rec.AidLines : null ) );
						if( Rec != null ) {
							File.WriteAllLines( Path.Combine( sDir, sWorld + "_recover.txt" ), Rec.Report );
							// (the lightmap-only lights as a plain lights file)
							LightsFile.Write( Path.Combine( sDir, sWorld + "_lights.txt" ), sWorld, Rec.Floor, Rec.SkyH ?? new double[3], Rec.SkyZ ?? new double[3], Rec.Lights.Where( l => l.Type != 3 ).ToList() );
						}
						File.WriteAllText( Path.Combine( sDir, sWorld + "_instlight.txt" ), r.InstanceLighting );
						Console.WriteLine( "{0,-14} {1,3} segments, {2,4} objects, {3,4} shapes, {4,3} lights, {5,2} vis volumes ({6} cells, {10} split ones merged, {11} moved for pasm), portals {7} kept / {8} left to pasm{12}{9}",
							sWorld, r.Ape.Segments.Count, r.Ape.Objects.Count, r.Ape.Shapes.Count, r.Ape.Lights.Count, r.Ape.VisVolumes.Count, r.Cells, r.ManualPortals, r.AutoPortals,
							r.Warnings.Count > 0 ? "; " + r.Warnings.Count + " warnings: " + string.Join( "; ", r.Warnings.Take( 3 ) ) : "", r.CellsMerged, r.CellsMoved,
							(DecompileWorld.PortalOrder ? string.Format( " ({0} of them laid on their cell faces{1}{2})", r.PortalFaces, r.PortalFaceClashes > 0 ? ", " + r.PortalFaceClashes + " first edges asked both ways" : "", r.PortalRects > 0 ? ", " + r.PortalRects + " more on the faces they box" : "" ) : "")
								+ (r.CellsFit > 0 ? string.Format( "; cell corners: {0} of {1} cells give pasm's sphere and box ({2} after their corners were moved), {3} of {4} volumes' spheres", r.CellsFit - r.CellsFitLeft, r.CellsFit, r.CellsFitted, r.VolsFit - r.VolsFitLeft, r.VolsFit ) : "") + (r.CellsGiven > 0 ? string.Format( "; {0} cells as the data file has them", r.CellsGiven ) : "") );
						nWritten++;
					} catch( Exception e ) {
						Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
						nFailed++;
					}
				}
			}
			SecondCompile.Write( sOut, Twice );
			Console.WriteLine( "unpasm: {0} worlds written, {1} failed ({2}).", nWritten, nFailed, OutLayout.Describe() );
			Program.Summary = string.Format( "{0} worlds{1}{2}", nWritten, NoData.Count > 0 ? string.Format( "; {0} WITHOUT recovery data ({1})", NoData.Count, string.Join( " ", NoData ) ) : ", every one with its recovery data",
				nFailed > 0 ? ", " + nFailed + " failed" : "" );
			return nFailed > 0 ? 2 : 0;
		}
	}
}
