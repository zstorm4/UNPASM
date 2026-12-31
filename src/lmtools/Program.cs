//////////////////////////////////////////////////////////////////////////////////////
// Program.cs - lmtools: the development unpasm's command switch (every command it has: the extraction steps, the
//   lightmap simulator and fitter, and the checks and comparisons).
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// pasm (App/pasm2) compiles the art department's files (Max exports as .ape/.wld, TGAs,
// CSVs, ...) into a master file.  unpasm goes the other way, from mettlearms_xb.mst, so
// that missing sources can be had again and a 3DS back end can compile from them.
// lmtools is built from the same sources (core\ with LMTOOLS defined, and lmtools\): the
// commands below are written "unpasm <command>" as they were; run them as "lmtools <command>".
// It reads its data as the development tool did, beside lmtools.exe: Recovered\, the tables,
// small_include\ (DataFiles.cs).
//
//   unpasm list <mst> [<ext>]
//       The entries, with their sizes (just one type with <ext>, e.g. tga).
//   unpasm texsheet <local TGA tree> <art TGA tree> <out folder>: thumbnail sheets of each texture beside the
//       art's (TexSheet.cs), for lightmap_tools	exview's page
//   unpasm textures <mst> <out folder> [--layout <tree>] [--bumpnormals] [<name> ...]
//       Every texture as a TGA (lightmaps, named <3 hex digits><level>, into LightMaps/).
//       --layout puts each file in the subfolder a file of the same name has in <tree>, and gives it the
//       top-left texel of the tree's own TGA when that is the same image (the one texel pasm's lightmapper reads
//       from a transparency mask, which a DXT decode does not keep), unless the tree's would block light the
//       master's lets through (temhsmoke01: City 1 and 2's smoke); _texel0.txt in <out folder> lists them
//       (e.g. the art tree), else in TGA/.
//   unpasm comparetga <our folder> <originals tree>
//       Each of our TGAs against the original of the same name, scaled down to ours
//       when larger: PSNR of color and of alpha.
//   unpasm raw <mst> <out folder> [<ext>]
//       Every entry's compiled bytes as they are.
//   unpasm meshes <mst> <out folder> [--flat] [--jobs <n>] [<name> ...]
//       (--flat: every mesh in APE/, no grouping by world and no meshes.txt)
//       Every object mesh (.ape) back to APE (+ .aid).  Grouped by the worlds that place
//       them (the meshes a level compiles and lightmaps with it): Worlds/<world>/ holds the
//       meshes only that world places, Worlds/_Shared/ those placed by two or more (pasm
//       flags duplicate file names in its library, so a mesh is never written twice), and
//       APE/ the rest.  Worlds/<world>/meshes.txt lists every mesh the world places.
//   unpasm meshinfo|worldinfo <mst> [<name> -v]; apeinfo <file> [-verts -objects];
//   unpasm apecompare <ours> <source>; aperoundtrip <file or folder>
//       Dumps and checks.
//   Where textures, meshes, assets and worlds write each file: the layout CSV (OutLayout.cs), pasmlayout.csv beside
//       unpasm.exe by default; --layoutcsv <file> takes another (blenderlayout.csv), --nolayout the built-in folders.
//   unpasm assets <mst> <out folder> [mtx cam csv fpr rdx wvb sfb gt fnt]
//       Animations, cameras, tables, particles, raw data, sound, fonts and scripts
//       (Assets.cs); animinfo, animdiff, animbuild and animplay check animations
//       (PasmAnim.cs); smadis, smadec and smadiff scripts (SmallDecompile.cs).
//   unpasm mtx30 <mst> [<anim> ...] [-v] [-out <folder>] [-effort <n>]
//       Each animation back to a 30 fps .mtx of proper rotations (and .aid where retail's settings need one) that
//       pasm compiles back to retail's exact bytes (Rev30.cs); -effort n gives the key-time search n times its rounds
//       and time.  The ones it can't rebuild are listed with the first bone that failed and why.
//
// The retail Xbox master file: E:\3ds\3dsAttempt\mettlearms_xb.mst.
//
// Build: build.ps1 (the .NET Framework's C# compiler; no SDK needed).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 Claude      Created.
// 12/10/26 Claude      worlds --recover: the data file's "#! apetris" edits made on one world in memory (ApeTris), not each through temp files.
// 12/10/26 Claude      meshes --jobs <n>: the meshes shared out among n processes (default one a core), the same files.
// 12/11/26 Claude      textures: bump maps' heights fitted through a model of pasm's compile (BumpHeight.FromMaster); a
//                      texture in a bump slot that is no normal map (four DXT3 colour textures) written as a texture.
// 12/11/26 Claude      The development unpasm as lmtools (lmtools.exe), built with the shipping unpasm from one tree:
//                      apetris' edit is ApeTris.Apply, the tables are read by DataFiles, the lights files by LightsFile
//                      (core\, shared with unpasm); the usage says lmtools.
// 12/16/26 Claude      mtx30: retail animations back to 30 fps sources of proper rotations that pasm compiles to the same bytes
// 12/25/26 Claude      walksums, kindcharts, walkjoinb, walkjoinc, walkjoind.
//                      (Rev30*.cs).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class Program {
		static int Main( string[] asArgs ) {
			if( asArgs.Length < 1 ) {
				_Usage();
				return 1;
			}
			try {
				// (where each source file is written: pasmlayout.csv beside the exe, --layoutcsv <file>, --nolayout; OutLayout.cs)...
				asArgs = OutLayout.Init( asArgs );
				int? nAssetResult = AssetCommands.Run( asArgs );		// Animations, cameras, tables, sound, ... (Assets.cs)
				if( nAssetResult.HasValue ) {
					return nAssetResult.Value;
				}
				// (-skycap f, any lm* command: how far past 1 a fitted sky's colours may go; LightFitter.SkyCap)...
				int nSkyCap = Array.IndexOf( asArgs, "-skycap" );
				if( nSkyCap > 0 && nSkyCap + 1 < asArgs.Length ) LightFitter.SkyCap = double.Parse( asArgs[nSkyCap + 1], System.Globalization.CultureInfo.InvariantCulture );
				// (-clearance f, any lm* command: how far a new light keeps from every texel; LightFitter.Clearance)...
				int nClearance = Array.IndexOf( asArgs, "-clearance" );
				if( nClearance > 0 && nClearance + 1 < asArgs.Length ) LightFitter.Clearance = double.Parse( asArgs[nClearance + 1], System.Globalization.CultureInfo.InvariantCulture );
				// (-skydetail n, any lm* command: 1 = the sky from 26 directions, 2 = from 91, as light_map_skylight_detail)...
				int nSkyDetail = Array.IndexOf( asArgs, "-skydetail" );
				if( nSkyDetail > 0 && nSkyDetail + 1 < asArgs.Length ) LmScene.SkyDetail = int.Parse( asArgs[nSkyDetail + 1] ) == 2 ? 2 : 1;
				LightFitter.FloorBound = asArgs.Contains( "-floorbound" );
				// (-tint t, any lm* command: how much of a fitted lamp's or spot's colour is kept about its grey, 0-1; LightFitter.Tint)...
				int nTint = Array.IndexOf( asArgs, "-tint" );
				if( nTint > 0 && nTint + 1 < asArgs.Length ) LightFitter.Tint = Math.Max( 0, Math.Min( 1, double.Parse( asArgs[nTint + 1], System.Globalization.CultureInfo.InvariantCulture ) ) );
				// (-satfloor q, any lm* command: no channel of a fitted lamp or spot under q x its brightest, 0-1; LightFitter.SatFloor)...
				int nSatFloor = Array.IndexOf( asArgs, "-satfloor" );
				if( nSatFloor > 0 && nSatFloor + 1 < asArgs.Length ) LightFitter.SatFloor = Math.Max( 0, Math.Min( 1, double.Parse( asArgs[nSatFloor + 1], System.Globalization.CultureInfo.InvariantCulture ) ) );
				// (-vertsamples k, any lm* command: the master's baked vertex colours as samples too, each counted k times; LmScene.VertSamples)...
				int nVertSamples = Array.IndexOf( asArgs, "-vertsamples" );
				if( nVertSamples > 0 && nVertSamples + 1 < asArgs.Length ) LmScene.VertSamples = Math.Max( 0, int.Parse( asArgs[nVertSamples + 1] ) );
				// (-smallsamples k, any lm* command: samples of triangles smaller than a texel counted k times; LmScene.SmallSamples)...
				int nSmall = Array.IndexOf( asArgs, "-smallsamples" );
				if( nSmall > 0 && nSmall + 1 < asArgs.Length ) LmScene.SmallSamples = Math.Max( 1, int.Parse( asArgs[nSmall + 1] ) );
				// (-forbid x0 y0 z0 x1 y1 z1, any lm* command: no new fitted light inside that box; LightFitter.Forbid)...
				int nForbid = Array.IndexOf( asArgs, "-forbid" );
				if( nForbid > 0 && nForbid + 6 < asArgs.Length ) LightFitter.Forbid = Enumerable.Range( 1, 6 ).Select( k => double.Parse( asArgs[nForbid + k], System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
				// (-allow x0 y0 z0 x1 y1 z1, any lm* command: new fitted lights only inside that box; LightFitter.Allow)...
				int nAllow = Array.IndexOf( asArgs, "-allow" );
				if( nAllow > 0 && nAllow + 6 < asArgs.Length ) LightFitter.Allow = Enumerable.Range( 1, 6 ).Select( k => double.Parse( asArgs[nAllow + k], System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
				switch( asArgs[0].ToLowerInvariant() ) {
				case "a6":			return A6Lab.Run( asArgs );
				case "build":		return PasmBuild.Run( asArgs );
				case "verify":		return MstVerify.Run( asArgs );
				case "intelpasm":	return PasmPatch.Run( asArgs );
				case "list":		return _List( asArgs );
				case "a2":			return A2Lab.Run( asArgs );
				case "mtx30":		return Rev30Cmd.Run( asArgs );
				case "mtxcheck":	return Rev30Check.Run( asArgs );
				case "mtxthr":		return Rev30Thr.Run( asArgs );
				case "textures": {
					int n = _Textures( asArgs );
					if( asArgs.Length > 2 ) OutLayout.MergeAids( asArgs[2] );
					return n;
				}
				case "comparetga":	return _CompareTga( asArgs );
				case "raw":			return _Raw( asArgs );
				case "meshinfo":	return _MeshInfo( asArgs );
				case "apeinfo":		return _ApeInfo( asArgs );
				case "aperoundtrip":return _ApeRoundTrip( asArgs );
				case "apegeo":		return _ApeGeo( asArgs );
				case "meshes": {
					int n = _Meshes( asArgs );
					if( asArgs.Length > 2 ) OutLayout.MergeAids( asArgs[2] );
					return n;
				}
				case "standin":		return _StandIn( asArgs );
				case "meshorders":	return MeshOrders.Run( asArgs );
				case "worldinfo":	return _WorldInfo( asArgs );
				case "wldkinds":	return WorldKinds.Run( asArgs );
				case "packseq":	return PackSeq.Run( asArgs );
				case "walksums":	return WalkJoin.Sums( asArgs );
				case "kindcharts":	return JointOrder.KindCharts( asArgs );
				case "seamorder2":	return SeamOrder2.Run( asArgs );
				case "walkjoin":	return WalkJoin.Run( asArgs );
				case "walkjoinb":	return WalkJoinB.Run( asArgs );
				case "walkjoinc":	return WalkJoinC.Run( asArgs );
				case "walkjoind":	return WalkJoinD.Run( asArgs );
				case "onelayer":	return OneLayer.Run( asArgs );
				case "vertdiff":	return VertDiff.Run( asArgs );
				case "matdump":	return MatDump.Run( asArgs );
				case "walkfix":	return WalkLists.Fix( asArgs );
				case "walklists":	return WalkLists.Run( asArgs );
				case "listtris":	return ListTris.Run( asArgs );
				case "wldkeys":	return WorldKeys.Run( asArgs );
				case "parents":	return ParentFinder.Run( asArgs );
				case "vertkinds":	return VertKinds.Run( asArgs );
				case "volkeys":	return VolKeys.Run( asArgs );
				case "volfile":	return VolKeys.VolFile( asArgs );
				case "clipcheck":	return ClipCheck.Run( asArgs );
				case "lmjoint":	return JointOrder.Run( asArgs );
				case "clipat":	return ClipAt.Run( asArgs );
				case "clipcoll":	return ClipColl.Run( asArgs );
				case "basissim":	return BasisSim.Run( asArgs );
				case "walkorder":	return WalkOrder.Run( asArgs );
				case "clipattr":	return ClipAttr.Run( asArgs );
				case "clipalpha":	return ClipAlpha.Run( asArgs );
				case "clipweld":	return ClipWeld.Run( asArgs );
				case "lmsettings":	return _LMSettings( asArgs );
				case "lmbudget":	return _LMBudget( asArgs );
				case "worlds":		return _Worlds( asArgs );
				case "vrguess":		return _VrGuess( asArgs );
				case "wldloss":		return WorldLoss.Run( asArgs );
				case "lmmodel":		return LightModelCmd.Run( asArgs );
				case "lmfit":		return LightFitCmd.Run( asArgs );
				case "lmblock":		return LightBlock.Run( asArgs );
				case "lmapply":		return LmApply.Run( asArgs );
				case "lmrefine":	return LightRefine.Run( asArgs );
				case "lmlampscan":	return LightLampScan.Run( asArgs );
				case "lmmap":		return LightMapView.Run( asArgs );
				case "lmpack":		return LightPack.Run( asArgs );
				case "texsheet":	return TexSheet.Run( asArgs );
				case "lmbake":		return LmBake.Run( asArgs );
				case "lmloop":		return LmBake.Loop( asArgs );
				case "lmstore":		return LmRecovery.Store( asArgs );
				case "lmdata":		return LmData.Run( asArgs );
				case "vrcolors":	return LmData.VrDiff( asArgs );
				case "normcmp":		return NormCmp.Run( asArgs );
				case "instkinds":	return LmData.InstKinds( asArgs );
				case "meshcolors":	return LmData.MeshColors( asArgs );
				case "lmlevels":	return LmData.LmLevels( asArgs );
				case "apemtlflags":	return LmData.MtlFlags( asArgs );
				case "apewinding":	return LmData.Winding( asArgs );
				case "apeorder":	return LmData.Order( asArgs );
				case "apematchorder":	return LmData.MatchOrder( asArgs );
				case "lmbudgetsrc":	return LmData.BudgetSrc( asArgs );
				case "apevborder":	return LmData.VBOrder( asArgs );
				case "orderdiag":	return LmData.OrderDiag( asArgs );
				case "triat":		return LmData.TriAt( asArgs );
				case "turnlines":	return LmData.TurnLinesCmd( asArgs );
				case "apevis":		return ApeVis.Run( asArgs );
				case "visportals":	return ApeVis.Portals( asArgs );
				case "posters":		return ApeVis.Posters( asArgs );
				case "maskuse":		return ApeVis.MaskUse( asArgs );
				case "portalkinds":	return PortalKinds.Run( asArgs );
				case "lmsunedge":	return LmSunEdge.Run( asArgs );
				case "lmsections":	return LightSections.Run( asArgs );
				case "geomatch":	return GeoMatch.Run( asArgs );
				case "lmseeds":	return LightSeeds.Run( asArgs );
				case "lmaudit":		return _LMAudit( asArgs );
				case "worldrgb": {
					// Every compiled world's vertex colors: RGB other than black, on materials pasm didn't vertex-radiosity
					// light (their colors are the art's) and on those it did...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" ) ) {
							XbWorld w = XbWorld.Read( Master, Entry );
							bool bLit = w.Meshes.Any( m => m.Materials.Any( x => x.LightMaps.Count > 0 ) );
							long nArt = 0, nArtRGB = 0, nRad = 0, nRadAlphaNot01 = 0;
							Dictionary<uint, int> ArtColors = new Dictionary<uint, int>();
							foreach( XbMesh m in w.Meshes ) {
								foreach( XbMaterial x in m.Materials ) {
									bool bRad = bLit && x.LightMaps.Count == 0 && !Shaders.Surface[x.SurfaceShader].Name.StartsWith( "ADD_" );
									HashSet<uint> Seen = new HashSet<uint>();
									bool bVaried = false;
									foreach( XbCluster c in x.Clusters ) {
										foreach( int[] t in m.Triangles( c ) ) {
											foreach( int i in t ) {
												uint argb = m.GetVertex( c.VB, i ).ARGB;
												Seen.Add( argb & 0xffffff );
												if( Seen.Count > 4 ) bVaried = true;
											}
										}
									}
									foreach( XbCluster c in x.Clusters ) {
										foreach( int[] t in m.Triangles( c ) ) {
											foreach( int i in t ) {
												uint argb = m.GetVertex( c.VB, i ).ARGB;
												if( bRad && bVaried ) {
													nRad++;
													uint a = argb >> 24;
													if( a != 0 && a != 255 ) nRadAlphaNot01++;
												} else {
													nArt++;
													if( (argb & 0xffffff) != 0 ) {
														nArtRGB++;
														int n;
														ArtColors[argb & 0xffffff] = (ArtColors.TryGetValue( argb & 0xffffff, out n ) ? n : 0) + 1;
													}
												}
											}
										}
									}
								}
							}
							Console.WriteLine( "{0,-14} art corners {1,7}, RGB not black {2,6} {3}; vertex radiosity corners {4,6} (alpha other than 0/1: {5})",
								Entry.Base, nArt, nArtRGB, string.Join( " ", ArtColors.OrderByDescending( p => p.Value ).Take( 3 ).Select( p => p.Key.ToString( "x6" ) + "x" + p.Value ) ), nRad, nRadAlphaNot01 );
						}
					}
					return 0;
				}
				case "lmrgb": {
					// Lightmapped world materials (pasm leaves their vertex colors as the art had them): any RGB not black?
					long nCorners = 0, nNotBlack = 0;
					Dictionary<string, long> ByWorld = new Dictionary<string, long>();
					Dictionary<string, string> Example = new Dictionary<string, string>();
					using( Mst Master = new Mst( asArgs[1] ) ) {
						foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" ) ) {
							XbWorld w = XbWorld.Read( Master, Entry );
							foreach( XbMesh m in w.Meshes ) {
								foreach( XbMaterial x in m.Materials.Where( x => x.LightMaps.Count > 0 ) ) {
									foreach( XbCluster c in x.Clusters ) {
										foreach( int[] t in m.Triangles( c ) ) {
											foreach( int i in t ) {
												uint argb = m.GetVertex( c.VB, i ).ARGB;
												nCorners++;
												if( (argb & 0xffffff) != 0 ) {
													nNotBlack++;
													long n;
													ByWorld[Entry.Base] = (ByWorld.TryGetValue( Entry.Base, out n ) ? n : 0) + 1;
													Example[Entry.Base] = (x.Layers[0] != null ? x.Layers[0].Name : "?") + " " + argb.ToString( "x8" );
												}
											}
										}
									}
								}
							}
						}
					}
					Console.WriteLine( "lightmapped world corners {0}, RGB not black {1}", nCorners, nNotBlack );
					foreach( var p in ByWorld.OrderByDescending( p => p.Value ).Take( 12 ) ) {
						Console.WriteLine( "  {0,-14} {1,6}  e.g. {2}", p.Key, p.Value, Example[p.Key] );
					}
					return 0;
				}
				case "apecolors": {
					// Vertex colors by the lightmapper's material flags...
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					foreach( var g in f.Segments.SelectMany( s => s.Materials.Select( m => new { s, m } ) ).GroupBy( x => ((x.m.Flags | x.m.Commands.Flags) & 0xa4) ) ) {
						Dictionary<string, int> Colors = new Dictionary<string, int>();
						int nCorners = 0;
						foreach( var x in g ) {
							for( uint i = x.m.FirstIndex; i < x.m.FirstIndex + x.m.NumIndices; i++ ) {
								ApeVert v = x.s.Verts[(int)x.s.Indices[(int)i]];
								string c = string.Format( "{0:F2},{1:F2},{2:F2},{3:F2}", v.R, v.G, v.B, v.A );
								int n;
								Colors[c] = (Colors.TryGetValue( c, out n ) ? n : 0) + 1;
								nCorners++;
							}
						}
						Console.WriteLine( "flags 0x{0:x2}: {1} corners, {2} distinct colors; most: {3}", g.Key, nCorners, Colors.Count,
							string.Join( "  ", Colors.OrderByDescending( p => p.Value ).Take( 5 ).Select( p => p.Key + " x" + p.Value ) ) );
					}
					return 0;
				}
				case "maxdump": {
					OleFile Ole = new OleFile( asArgs[1] );
					foreach( KeyValuePair<string, byte[]> p in Ole.Streams ) {
						Console.WriteLine( "stream '{0}': {1} bytes", p.Key, p.Value.Length );
					}
					// The class directory: each [2040] a class (2042 its name); a Scene object's chunk ID is its index...
					byte[] aClasses = Ole.Streams["ClassDirectory3"];
					List<string> Classes = MaxChunks.Parse( aClasses, 0, aClasses.Length ).Select( c => {
						MaxChunk n = c.Children.FirstOrDefault( x => x.ID == 0x2042 );
						return n != null ? System.Text.Encoding.Unicode.GetString( n.Data ).TrimEnd( '\0' ) : "?";
					} ).ToList();
					if( asArgs.Length > 3 && asArgs[2] == "-object" ) {
						// The first scene object of a class, its chunks in full...
						byte[] aScene = Ole.Streams["Scene"];
						List<MaxChunk> Scene = MaxChunks.Parse( aScene, 0, aScene.Length );
						int nClass = Classes.FindIndex( s => s.Equals( asArgs[3], StringComparison.OrdinalIgnoreCase ) );
						if( nClass < 0 ) {
							int.TryParse( asArgs[3], out nClass );		// A chunk ID (0x2032 = 8242: a derived object)...
						}
						int nSkip = asArgs.Length > 4 ? int.Parse( asArgs[4] ) : 0;
						MaxChunk Obj = Scene[0].Children.Where( c => c.ID == nClass ).Skip( nSkip ).FirstOrDefault();
						if( Obj == null ) {
							Console.WriteLine( "no " + asArgs[3] );
							return 1;
						}
						MaxChunks.Dump( Obj.IsContainer ? Obj.Children : new List<MaxChunk> { Obj }, 0, 6, 60, Console.Out );
						return 0;
					}
					if( asArgs.Length > 2 && asArgs[2] == "-meshes" ) {
						// Each Editable Mesh's [08fe]: vertices (0914), faces (0912), then map channels (0959 number, 2394
						// map vertices as float3, 2396 map faces)...
						byte[] aScene = Ole.Streams["Scene"];
						List<MaxChunk> Scene = MaxChunks.Parse( aScene, 0, aScene.Length );
						Dictionary<string, int> ByClass = new Dictionary<string, int>();
						foreach( MaxChunk Obj in Scene[0].Children ) {
							string sClass = Obj.ID < Classes.Count ? Classes[Obj.ID] : "?";
							int n;
							ByClass[sClass] = (ByClass.TryGetValue( sClass, out n ) ? n : 0) + 1;
							MaxChunk Mesh = Obj.Children.FirstOrDefault( c => c.ID == 0x08fe );
							if( Mesh == null ) {
								continue;
							}
							MaxChunk Verts = Mesh.Children.FirstOrDefault( c => c.ID == 0x0914 ), Faces = Mesh.Children.FirstOrDefault( c => c.ID == 0x0912 );
							System.Text.StringBuilder sb = new System.Text.StringBuilder( string.Format( "{0}: {1} verts, {2} faces", sClass, Verts != null ? Bin.U32( Verts.Data, 0 ) : 0, Faces != null ? Bin.U32( Faces.Data, 0 ) : 0 ) );
							int nChannel = int.MinValue;
							foreach( MaxChunk c in Mesh.Children ) {
								if( c.ID == 0x0959 ) {
									nChannel = Bin.S32( c.Data, 0 );
								} else if( c.ID == 0x2394 && nChannel != int.MinValue ) {
									int nCount = (int)Bin.U32( c.Data, 0 );
									HashSet<string> Distinct = new HashSet<string>();
									float fMin = float.MaxValue, fMax = float.MinValue;
									for( int i = 0; i < nCount && 4 + i * 12 + 12 <= c.Data.Length; i++ ) {
										float f0 = Bin.F32( c.Data, 4 + i * 12 ), f1 = Bin.F32( c.Data, 8 + i * 12 ), f2 = Bin.F32( c.Data, 12 + i * 12 );
										if( Distinct.Count < 50 ) Distinct.Add( string.Format( "{0:F2}/{1:F2}/{2:F2}", f0, f1, f2 ) );
										fMin = Math.Min( fMin, Math.Min( f0, Math.Min( f1, f2 ) ) ); fMax = Math.Max( fMax, Math.Max( f0, Math.Max( f1, f2 ) ) );
									}
									sb.Append( string.Format( "; channel {0}: {1} map verts, range {2:F2}..{3:F2}, {4}{5} distinct{6}", nChannel, nCount, fMin, fMax, Distinct.Count, Distinct.Count >= 50 ? "+" : "",
										nChannel <= 0 ? " e.g. " + string.Join( " ", Distinct.Take( 4 ) ) : "" ) );
								}
							}
							Console.WriteLine( "  " + sb );
						}
						Console.WriteLine( "  objects: " + string.Join( ", ", ByClass.Where( p => p.Key.Contains( "Mesh" ) || p.Key.Contains( "Poly" ) || p.Key == "Node" ).Select( p => p.Key + " " + p.Value ) ) );
						return 0;
					}
					if( asArgs.Length > 2 && asArgs[2] == "-modstats" ) {
						// Each derived object (0x2032): its references (modifiers, then the object they modify), how much
						// per-node data each modifier keeps ([2500] mod contexts' [2512]), and for a Vertex Colors modifier
						// its colored faces against the base mesh's faces...
						byte[] aScene = Ole.Streams["Scene"];
						List<MaxChunk> Scene = MaxChunks.Parse( aScene, 0, aScene.Length );
						Func<MaxChunk, long> Bytes = null;
						Bytes = c => c.IsContainer ? c.Children.Sum( k => Bytes( k ) ) : c.Data.Length;
						Func<int, string> ClassOf = n => n >= 0 && n < Scene[0].Children.Count ? (Scene[0].Children[n].ID < Classes.Count ? Classes[Scene[0].Children[n].ID] : Scene[0].Children[n].ID.ToString( "x4" )) : "-";
						int nShown = 0;
						for( int i = 0; i < Scene[0].Children.Count; i++ ) {
							MaxChunk Obj = Scene[0].Children[i];
							if( Obj.ID != 0x2032 ) continue;
							MaxChunk Refs = Obj.Children.FirstOrDefault( c => c.ID == 0x2034 );
							int[] anRefs = Refs != null ? Enumerable.Range( 0, Refs.Data.Length / 4 ).Select( k => Bin.S32( Refs.Data, k * 4 ) ).ToArray() : new int[0];
							List<long> LocalBytes = Obj.Children.Where( c => c.ID == 0x2500 ).Select( c => c.Children.Where( k => k.ID == 0x2512 ).Sum( k => Bytes( k ) ) ).ToList();
							System.Text.StringBuilder sb = new System.Text.StringBuilder( string.Format( "derived {0}: ", i ) );
							for( int k = 0; k < anRefs.Length; k++ ) {
								string sClass = ClassOf( anRefs[k] );
								sb.Append( sClass );
								if( k < LocalBytes.Count ) sb.Append( "(" + LocalBytes[k] + ")" );
								if( sClass == "Vertex Colors" ) sb.Append( "{" + Scene[0].Children[anRefs[k]].Children.Count( c => c.ID == 0x0120 ) + " faces}" );
								if( sClass == "Editable Mesh" ) {
									MaxChunk Mesh = Scene[0].Children[anRefs[k]].Children.FirstOrDefault( c => c.ID == 0x08fe );
									MaxChunk Faces = Mesh != null ? Mesh.Children.FirstOrDefault( c => c.ID == 0x0912 ) : null;
									if( Faces != null ) sb.Append( "{" + Bin.U32( Faces.Data, 0 ) + " faces}" );
								}
								sb.Append( ' ' );
							}
							if( nShown++ < 400 ) Console.WriteLine( "  " + sb );
						}
						return 0;
					}
					if( asArgs.Length > 3 && asArgs[2] == "-index" ) {
						// Scene objects by index (what a 2034 reference list points at): class, then its chunks...
						byte[] aScene = Ole.Streams["Scene"];
						List<MaxChunk> Scene = MaxChunks.Parse( aScene, 0, aScene.Length );
						bool bFull = asArgs.Length > 4 && asArgs[4] == "-full";
						foreach( string sIndex in asArgs[3].Split( ',' ) ) {
							MaxChunk Obj = Scene[0].Children[int.Parse( sIndex )];
							Console.WriteLine( "object {0}: {1}", sIndex, Obj.ID < Classes.Count ? Classes[Obj.ID] : Obj.ID.ToString( "x4" ) );
							if( bFull ) {
								MaxChunks.Dump( Obj.IsContainer ? Obj.Children : new List<MaxChunk> { Obj }, 1, 6, 60, Console.Out );
							}
						}
						return 0;
					}
					if( asArgs.Length > 4 && asArgs[2] == "-find" ) {
						// Where a pair of floats (a texture coordinate, say) is in the scene: each chunk holding it, by the
						// scene object's class and the path of chunk IDs down to it...
						float fA = float.Parse( asArgs[3], System.Globalization.CultureInfo.InvariantCulture ), fB = float.Parse( asArgs[4], System.Globalization.CultureInfo.InvariantCulture );
						float fTol = asArgs.Length > 5 ? float.Parse( asArgs[5], System.Globalization.CultureInfo.InvariantCulture ) : 0.0002f;
						byte[] aScene = Ole.Streams["Scene"];
						List<MaxChunk> Scene = MaxChunks.Parse( aScene, 0, aScene.Length );
						int nObj = 0, nHits = 0;
						Action<MaxChunk, string, string> Walk = null;
						Walk = ( c, sClass, sPath ) => {
							string sHere = sPath + "/" + c.ID.ToString( "x4" );
							if( c.IsContainer ) {
								foreach( MaxChunk k in c.Children ) Walk( k, sClass, sHere );
								return;
							}
							for( int i = 0; i + 8 <= c.Data.Length; i++ ) {
								float a0 = Bin.F32( c.Data, i ), a1 = Bin.F32( c.Data, i + 4 );
								if( Math.Abs( a0 - fA ) <= fTol && (Math.Abs( a1 - fB ) <= fTol || Math.Abs( a1 - (1 - fB) ) <= fTol) && nHits++ < 40 ) {
									Console.WriteLine( "  object {0} ({1}) {2} +{3} of {4}: {5} {6}", nObj, sClass, sHere, i, c.Data.Length, a0, a1 );
								}
							}
						};
						foreach( MaxChunk Obj in Scene[0].Children ) {
							Walk( Obj, Obj.ID < Classes.Count ? Classes[Obj.ID] : Obj.ID.ToString( "x4" ), "" );
							nObj++;
						}
						Console.WriteLine( "{0} hits", nHits );
						return 0;
					}
					if( asArgs.Length > 2 && asArgs[2] == "-classes" ) {
						byte[] aScene = Ole.Streams["Scene"];
						List<MaxChunk> Scene = MaxChunks.Parse( aScene, 0, aScene.Length );
						foreach( var g in Scene[0].Children.GroupBy( c => c.ID ).OrderByDescending( g => g.Count() ) ) {
							Console.WriteLine( "  class {0,4} {1,-32} x{2}", g.Key, g.Key < Classes.Count ? Classes[g.Key] : "?", g.Count() );
						}
						return 0;
					}
					string sStream = asArgs.Length > 2 ? asArgs[2] : "Scene";
					int nDepth = asArgs.Length > 3 ? int.Parse( asArgs[3] ) : 3, nKids = asArgs.Length > 4 ? int.Parse( asArgs[4] ) : 40;
					byte[] a = Ole.Streams[sStream];
					MaxChunks.Dump( MaxChunks.Parse( a, 0, a.Length ), 0, nDepth, nKids, Console.Out );
					return 0;
				}
				case "apecompare":	ApeCompare.Run( ApeFile.Read( File.ReadAllBytes( asArgs[1] ) ), ApeFile.Read( File.ReadAllBytes( asArgs[2] ) ) ); return 0;
				case "mstdiff":		return _MstDiff( asArgs );
				case "apecomparedir":	return _ApeCompareDir( asArgs );
				case "texdiff":		return _TexDiff( asArgs );
				case "meshdiff":	return _MeshDiff( asArgs );
				case "vbcompare": {
					// Every mesh two master files share, VB by VB, as multisets of vertices (position, normal, UVs to
					// 1e-4, color exact): meshes whose vertices all match, and the rest with their counts off...
					using( Mst A = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						Dictionary<string, MstEntry> ByName = B.Entries.Where( e => e.Ext == "ape" ).ToDictionary( e => e.Name, StringComparer.OrdinalIgnoreCase );
						Func<XbMesh, int, int, string> Key = ( m, v, i ) => {
							XbMesh.Vertex x = m.GetVertex( v, i );
							// (UNPASM_NONORMAL: normals left out; pasm's rsqrtss makes them differ by CPU.  UNPASM_BITS: every
							// value to the bit, both UV sets)
							if( Environment.GetEnvironmentVariable( "UNPASM_BITS" ) != null ) {
								bool bNoNormal = Environment.GetEnvironmentVariable( "UNPASM_NONORMAL" ) != null;
								return string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:R},{1:R},{2:R}|{3}|{4:x8}|{5:R},{6:R},{7:R},{8:R}", x.Pos.X, x.Pos.Y, x.Pos.Z,
									bNoNormal ? "" : string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:R},{1:R},{2:R}", x.Norm.X, x.Norm.Y, x.Norm.Z ), x.ARGB, x.U[0], x.V[0], x.U[1], x.V[1] );
							}
							if( Environment.GetEnvironmentVariable( "UNPASM_NONORMAL" ) != null ) {
								return string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4}|{3:x8}|{4:F4},{5:F4}", x.Pos.X, x.Pos.Y, x.Pos.Z, x.ARGB, x.U[0], x.V[0] );
							}
							return string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4}|{3:F4},{4:F4},{5:F4}|{6:x8}|{7:F4},{8:F4}", x.Pos.X, x.Pos.Y, x.Pos.Z, x.Norm.X, x.Norm.Y, x.Norm.Z, x.ARGB, x.U[0], x.V[0] );
						};
						int nAll = 0, nSame = 0;
						List<string> Off = new List<string>();
						foreach( MstEntry a in A.Entries.Where( e => e.Ext == "ape" && ByName.ContainsKey( e.Name ) ).OrderBy( e => e.Name ) ) {
							XbMesh ma = XbMesh.Read( A, a ), mb = XbMesh.Read( B, ByName[a.Name] );
							nAll++;
							int nOff = 0;
							for( int v = 0; v < Math.Max( ma.VBs.Count, mb.VBs.Count ); v++ ) {
								List<string> La = v < ma.VBs.Count ? Enumerable.Range( 0, ma.VBs[v].VtxCount ).Select( i => Key( ma, v, i ) ).ToList() : new List<string>();
								Dictionary<string, int> Lb = new Dictionary<string, int>();
								if( v < mb.VBs.Count ) {
									foreach( string s in Enumerable.Range( 0, mb.VBs[v].VtxCount ).Select( i => Key( mb, v, i ) ) ) { int n; Lb[s] = (Lb.TryGetValue( s, out n ) ? n : 0) + 1; }
								}
								foreach( string s in La ) { int n; if( Lb.TryGetValue( s, out n ) && n > 0 ) Lb[s] = n - 1; else nOff++; }
								nOff += Lb.Values.Sum();
							}
							if( nOff == 0 ) nSame++; else Off.Add( a.Base + " " + nOff );
						}
						Console.WriteLine( "{0} meshes: {1} with every vertex the same, {2} with some off", nAll, nSame, Off.Count );
						if( asArgs.Length > 3 ) File.WriteAllLines( asArgs[3], Off );
						Console.WriteLine( "  " + string.Join( ", ", Off.Take( 60 ) ) );
					}
					return 0;
				}
				case "posemu": {
					// Which float arithmetic pasm used to bring rigid segments' positions into bone space: posemu <ape> <mst>
					// <mesh>.  Each APE vertex through the compiled ModelToBone, (a) rounding to float after every
					// operation, (b) in double rounded once, (c) all in float without fused... counted as hits on the
					// compiled VB positions (exact bits)...
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					using( Mst Master = new Mst( asArgs[2] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[3] + ".ape" ) );
						HashSet<string> VB = new HashSet<string>();
						for( int v = 0; v < Mesh.VBs.Count; v++ ) for( int i = 0; i < Mesh.VBs[v].VtxCount; i++ ) { Vec3 p = Mesh.GetVertex( v, i ).Pos; VB.Add( _Bits( p.X ) + _Bits( p.Y ) + _Bits( p.Z ) ); }
						int nTried = 0, nA = 0, nB = 0, nNone = 0, nC = 0, nBC = 0;
						foreach( ApeSegment s in f.Segments ) {
							var Bone = Mesh.Bones.FirstOrDefault( b => b.Name.Equals( s.Name, StringComparison.OrdinalIgnoreCase ) );
							if( Bone == null ) continue;
							Mtx43 m = Bone.ModelToBone;
							foreach( ApeVert x in s.Verts ) {
								nTried++;
								float ax = (float)((float)((float)((float)(m.Right.X * x.Pos.X) + (float)(m.Up.X * x.Pos.Y)) + (float)(m.Front.X * x.Pos.Z)) + m.Pos.X);
								float ay = (float)((float)((float)((float)(m.Right.Y * x.Pos.X) + (float)(m.Up.Y * x.Pos.Y)) + (float)(m.Front.Y * x.Pos.Z)) + m.Pos.Y);
								float az = (float)((float)((float)((float)(m.Right.Z * x.Pos.X) + (float)(m.Up.Z * x.Pos.Y)) + (float)(m.Front.Z * x.Pos.Z)) + m.Pos.Z);
								float bx = (float)((double)m.Right.X * x.Pos.X + (double)m.Up.X * x.Pos.Y + (double)m.Front.X * x.Pos.Z + m.Pos.X);
								float by = (float)((double)m.Right.Y * x.Pos.X + (double)m.Up.Y * x.Pos.Y + (double)m.Front.Y * x.Pos.Z + m.Pos.Y);
								float bz = (float)((double)m.Right.Z * x.Pos.X + (double)m.Up.Z * x.Pos.Y + (double)m.Front.Z * x.Pos.Z + m.Pos.Z);
								bool bA = VB.Contains( _Bits( ax ) + _Bits( ay ) + _Bits( az ) ), bB = VB.Contains( _Bits( bx ) + _Bits( by ) + _Bits( bz ) );
								float cx = (float)((double)m.Pos.X + (double)m.Right.X * x.Pos.X + (double)m.Up.X * x.Pos.Y + (double)m.Front.X * x.Pos.Z);
								float cy = (float)((double)m.Pos.Y + (double)m.Right.Y * x.Pos.X + (double)m.Up.Y * x.Pos.Y + (double)m.Front.Y * x.Pos.Z);
								float cz = (float)((double)m.Pos.Z + (double)m.Right.Z * x.Pos.X + (double)m.Up.Z * x.Pos.Y + (double)m.Front.Z * x.Pos.Z);
								bool bC = VB.Contains( _Bits( cx ) + _Bits( cy ) + _Bits( cz ) );
								if( bC ) nC++;
								if( bB != bC ) nBC++;
								if( bA ) nA++;
								if( bB ) nB++;
								if( !bA && !bB ) {
									nNone++;
									if( Environment.GetEnvironmentVariable( "UNPASM_POSDIAG" ) != null ) {
										Console.WriteLine( "  neither: seg {0} (bones named so: {1}) model {2:R},{3:R},{4:R} -> {5:R},{6:R},{7:R}", s.Name, Mesh.Bones.Count( b => b.Name.Equals( s.Name, StringComparison.OrdinalIgnoreCase ) ), x.Pos.X, x.Pos.Y, x.Pos.Z, bx, by, bz );
									}
								}
							}
						}
						Console.WriteLine( "{0} rigid-segment vertices: float each step {1}, double rounded once {2}, neither {3}; translation first {4} ({5} where the orders disagree)", nTried, nA, nB, nNone, nC, nBC );
					}
					return 0;
				}
				case "posemu3": {
					// The order of MultPoint's three additions (MLSegment.h TransformVerts): each rigid .ape vertex through the compiled
					// ModelToBone in each of the 15 orders of adding four terms in doubles (and the exact sum), against the compiled
					// positions of the VBs without weights.  posemu3 <APE folder> <folder of raw compiled .ape> [mesh...]
					int nAll = 0, nHit = 0, nMiss = 0, nNoCombo = 0, n622 = 0;
					Dictionary<string, int> Combos = new Dictionary<string, int>();
					int[,] anComp = new int[3, 16];
					bool bDiag = Environment.GetEnvironmentVariable( "UNPASM_POSDIAG" ) != null;
					foreach( string sFile in Directory.GetFiles( asArgs[2], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 3 && !asArgs.Skip( 3 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						string sApe = Path.Combine( asArgs[1], sName + ".ape" );
						if( !File.Exists( sApe ) ) continue;
						XbMesh m;
						try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						if( m.Bones.Count == 0 ) continue;
						ApeFile f = ApeFile.Read( File.ReadAllBytes( sApe ) );
						Dictionary<string, XbBone> ByName = new Dictionary<string, XbBone>();
						foreach( XbBone b in m.Bones ) ByName[b.Name] = b;
						HashSet<long>[] Have = { new HashSet<long>(), new HashSet<long>(), new HashSet<long>() };
						HashSet<string> VB = new HashSet<string>();
						for( int nVB = 0; nVB < m.VBs.Count; nVB++ ) {
							if( m.VBs[nVB].WeightCount > 0 ) continue;
							for( int i = 0; i < m.VBs[nVB].VtxCount; i++ ) { Vec3 p = m.GetVertex( nVB, i ).Pos; VB.Add( _Bits( p.X ) + _Bits( p.Y ) + _Bits( p.Z ) ); }
						}
						foreach( ApeSegment Seg in f.Segments ) {
							if( Seg.Verts.Any( x => x.NumWeights > 1 ) ) continue;
							foreach( ApeVert v in Seg.Verts ) {
								int nBone = (int)v.BoneIndex[0];
								XbBone b;
								if( nBone < 0 || nBone >= f.Bones.Count || !ByName.TryGetValue( f.Bones[nBone].Name, out b ) ) continue;
								Mtx43 M = b.ModelToBone;
								float[][] R = { new[] { M.Right.X, M.Up.X, M.Front.X, M.Pos.X }, new[] { M.Right.Y, M.Up.Y, M.Front.Y, M.Pos.Y }, new[] { M.Right.Z, M.Up.Z, M.Front.Z, M.Pos.Z } };
								float[][] O = new float[3][];
								for( int j = 0; j < 3; j++ ) O[j] = _Sum4Orders( (double)R[j][0] * v.Pos.X, (double)R[j][1] * v.Pos.Y, (double)R[j][2] * v.Pos.Z, R[j][3] );
								nAll++;
								if( VB.Contains( _Bits( O[0][6] ) + _Bits( O[1][2] ) + _Bits( O[2][2] ) ) ) n622++; else if( bDiag ) Console.WriteLine( "  not by 6,2,2: {0} {1}: model {2:R} {3:R} {4:R}", sName, Seg.Name, v.Pos.X, v.Pos.Y, v.Pos.Z );
								if( VB.Contains( _Bits( O[0][0] ) + _Bits( O[1][0] ) + _Bits( O[2][0] ) ) ) { nHit++; continue; }
								nMiss++;
								bool bAny = false;
								bool[,] abC = new bool[3, 16];
								for( int x = 0; x < 16; x++ ) for( int y = 0; y < 16; y++ ) for( int z = 0; z < 16; z++ ) {
									if( !VB.Contains( _Bits( O[0][x] ) + _Bits( O[1][y] ) + _Bits( O[2][z] ) ) ) continue;
									bAny = true; abC[0, x] = abC[1, y] = abC[2, z] = true;
									string k = x + "," + y + "," + z; int c; Combos.TryGetValue( k, out c ); Combos[k] = c + 1;
								}
								if( !bAny ) nNoCombo++;
								for( int j = 0; j < 3; j++ ) for( int o = 0; o < 16; o++ ) if( abC[j, o] ) anComp[j, o]++;
								if( bDiag ) Console.WriteLine( "  {0} {1}: model {2:R} {3:R} {4:R} -> {5:R} {6:R} {7:R}; orders that hit: x {8} y {9} z {10}", sName, Seg.Name, v.Pos.X, v.Pos.Y, v.Pos.Z, O[0][0], O[1][0], O[2][0],
									string.Join( " ", Enumerable.Range( 0, 16 ).Where( o => abC[0, o] ) ), string.Join( " ", Enumerable.Range( 0, 16 ).Where( o => abC[1, o] ) ), string.Join( " ", Enumerable.Range( 0, 16 ).Where( o => abC[2, o] ) ) );
							}
						}
					}
					Console.WriteLine( "{0} rigid vertices: ((a+b)+c)+d hits {1}, misses {2} ({3} of them by no order); x ((b+c)+a)+d, y and z ((a+c)+b)+d hits {4}", nAll, nHit, nMiss, nNoCombo, n622 );
					Console.WriteLine( "orders: 0 ((a+b)+c)+d 1 ((a+b)+d)+c 2 ((a+c)+b)+d 3 ((a+c)+d)+b 4 ((a+d)+b)+c 5 ((a+d)+c)+b 6 ((b+c)+a)+d 7 ((b+c)+d)+a 8 ((b+d)+a)+c 9 ((b+d)+c)+a 10 ((c+d)+a)+b 11 ((c+d)+b)+a 12 (a+b)+(c+d) 13 (a+c)+(b+d) 14 (a+d)+(b+c) 15 exact" );
					for( int j = 0; j < 3; j++ ) Console.WriteLine( "  {0}: {1}", "xyz"[j], string.Join( " ", Enumerable.Range( 0, 16 ).Select( o => o + ":" + anComp[j, o] ) ) );
					Console.WriteLine( "  combos: " + string.Join( "  ", Combos.OrderByDescending( kv => kv.Value ).Take( 12 ).Select( kv => kv.Key + "=" + kv.Value ) ) );
					return 0;
				}
				case "lmuvemu":	return LmUvEmu.Run( asArgs );
				case "lmuvfit":	return LmUvEmu.Fit( asArgs );
				case "sphemu": {
					// Does PasmSphere give what pasm made?  Each segment's sphere from the source .ape's corners (pasm's order, two-sided
					// materials doubled) and each rigid bone's from it, against the compiled mesh.
					// sphemu <APE folder> <folder of raw compiled .ape> [mesh...]
					int nSegs = 0, nC = 0, nR = 0, nBones = 0, nBC = 0, nBR = 0, nMeshes = 0, nWhole = 0;
					int nHdr = 0, nHdrBox = 0, nHdrC = 0, nHdrR = 0;
					bool bDiag = Environment.GetEnvironmentVariable( "UNPASM_SPHDIAG" ) != null;
					Func<float, float, long> Steps = ( x, y ) => { long ix = BitConverter.ToInt32( BitConverter.GetBytes( x ), 0 ), iy = BitConverter.ToInt32( BitConverter.GetBytes( y ), 0 ); if( ix < 0 ) ix = int.MinValue - ix; if( iy < 0 ) iy = int.MinValue - iy; return ix - iy; };
					foreach( string sFile in Directory.GetFiles( asArgs[2], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 3 && !asArgs.Skip( 3 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						string sApe = Path.Combine( asArgs[1], sName + ".ape" );
						if( !File.Exists( sApe ) ) continue;
						XbMesh m;
						try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						ApeFile f = ApeFile.Read( File.ReadAllBytes( sApe ) );
						if( f.Segments.Count != m.Segs.Count ) { if( bDiag ) Console.WriteLine( "  {0}: {1} source segments, {2} compiled", sName, f.Segments.Count, m.Segs.Count ); continue; }
						bool bAll = true;
						for( int nSeg = 0; nSeg < m.Segs.Count; nSeg++ ) {
							ApeSegment Seg = f.Segments[nSeg];
							List<Vec3> Corners = new List<Vec3>();
							// (UNPASM_SPHKONG: the materials as pasm holds them, by order number, translucent ones last, two alike one after the other: for a
							// Max export, whose file has them in the exporter's order)
							foreach( ApeMaterial Mtl in Environment.GetEnvironmentVariable( "UNPASM_SPHKONG" ) != null ? PasmLmUV.KongFlat( Seg ) : Seg.Materials ) Decompile.MtlCorners( Seg, Mtl, Corners );
							if( Corners.Count == 0 ) continue;
							Vec3 c; float fR; bool bBox;
							PasmSphere.Segment( Corners, out c, out fR, out bBox );
							Sphere w = m.Segs[nSeg].Sphere;
							nSegs++;
							bool bC = c.X == w.Pos.X && c.Y == w.Pos.Y && c.Z == w.Pos.Z, bR = fR == w.Radius;
							if( bC ) nC++;
							if( bR ) nR++;
							if( !bC || !bR ) {
								bAll = false;
								if( bDiag ) Console.WriteLine( "  {0} seg {1} ({2} corners, {3}): centre steps {4} {5} {6} radius steps {7} (emulated {8:R} compiled {9:R}; compiled centre {10:R} {11:R} {12:R})", sName, nSeg, Corners.Count, bBox ? "box" : "average", Steps( c.X, w.Pos.X ), Steps( c.Y, w.Pos.Y ), Steps( c.Z, w.Pos.Z ), Steps( fR, w.Radius ), fR, w.Radius, w.Pos.X, w.Pos.Y, w.Pos.Z );
								if( bDiag && bBox ) {
									// (the box's sides on each axis off, and other ways to their middle: hi - d, (lo + hi) * 0.5 in floats, exact)
									Vec3 bc; float fBoxR; Vec3 Mn, Mx;
									PasmSphere.Box( Corners, out bc, out fBoxR, out Mn, out Mx );
									float[] lo = { Mn.X, Mn.Y, Mn.Z }, hi = { Mx.X, Mx.Y, Mx.Z }, cw = { w.Pos.X, w.Pos.Y, w.Pos.Z }, ce = { bc.X, bc.Y, bc.Z };
									for( int j = 0; j < 3; j++ ) {
										if( ce[j] == cw[j] ) continue;
										float d = (float)((float)(hi[j] - lo[j]) * 0.5f);
										float a1 = (float)(hi[j] - d), a2 = (float)((float)(lo[j] + hi[j]) * 0.5f), a3 = (float)(((double)lo[j] + hi[j]) * 0.5);
										Console.WriteLine( "    axis {0}: lo {1:R} hi {2:R}; centre {3:R} want {4:R}; hi-d {5}, (lo+hi)*0.5f {6}, exact {7}", j, lo[j], hi[j], ce[j], cw[j], Steps( a1, cw[j] ), Steps( a2, cw[j] ), Steps( a3, cw[j] ) );
									}
								}
							}
							XbSeg XS = m.Segs[nSeg];
							if( XS.BoneMtxCount != 1 || XS.BoneMtxIndex[0] >= m.Bones.Count ) continue;
							int nBone = XS.BoneMtxIndex[0];
							if( m.Segs.Count( x => Enumerable.Range( 0, x.BoneMtxCount ).Any( k => x.BoneMtxIndex[k] == nBone ) ) != 1 ) continue;
							Vec3 cB; float fB;
							// (from the compiled segment's sphere: the bone's own arithmetic alone)
							PasmSphere.Bone( m.Bones[nBone].ModelToBone, w.Pos, w.Radius, out cB, out fB );
							Sphere wb = m.Bones[nBone].SegmentedSphere;
							nBones++;
							bool bBC = cB.X == wb.Pos.X && cB.Y == wb.Pos.Y && cB.Z == wb.Pos.Z, bBR = fB == wb.Radius;
							if( bBC ) nBC++;
							if( bBR ) nBR++;
							if( !bBC || !bBR ) {
								bAll = false;
								if( bDiag ) Console.WriteLine( "  {0} seg {1} bone {2}: centre steps {3} {4} {5} radius steps {6}", sName, nSeg, nBone, Steps( cB.X, wb.Pos.X ), Steps( cB.Y, wb.Pos.Y ), Steps( cB.Z, wb.Pos.Z ), Steps( fB, wb.Radius ) );
							}
						}
						{
							// (the header: box, centre, radius, over every segment's corners)
							List<Vec3> All = new List<Vec3>();
							foreach( ApeSegment Seg in f.Segments ) foreach( ApeMaterial Mtl in Seg.Materials ) Decompile.MtlCorners( Seg, Mtl, All );
							if( All.Count > 0 ) {
								Vec3 Min, Max, c; float fR;
								PasmSphere.Mesh( All, out Min, out Max, out c, out fR );
								bool bBoxOK = Min.X == m.BoxMin.X && Min.Y == m.BoxMin.Y && Min.Z == m.BoxMin.Z && Max.X == m.BoxMax.X && Max.Y == m.BoxMax.Y && Max.Z == m.BoxMax.Z;
								bool bCOK = c.X == m.BoundSphere.Pos.X && c.Y == m.BoundSphere.Pos.Y && c.Z == m.BoundSphere.Pos.Z, bROK = fR == m.BoundSphere.Radius;
								nHdr++; if( bBoxOK ) nHdrBox++; if( bCOK ) nHdrC++; if( bROK ) nHdrR++;
								if( !bBoxOK || !bCOK || !bROK ) {
									bAll = false;
									if( bDiag ) Console.WriteLine( "  {0} header: box min steps {1} {2} {3} max {4} {5} {6}; centre {7} {8} {9}; radius {10}", sName, Steps( Min.X, m.BoxMin.X ), Steps( Min.Y, m.BoxMin.Y ), Steps( Min.Z, m.BoxMin.Z ), Steps( Max.X, m.BoxMax.X ), Steps( Max.Y, m.BoxMax.Y ), Steps( Max.Z, m.BoxMax.Z ), Steps( c.X, m.BoundSphere.Pos.X ), Steps( c.Y, m.BoundSphere.Pos.Y ), Steps( c.Z, m.BoundSphere.Pos.Z ), Steps( fR, m.BoundSphere.Radius ) );
								}
							}
						}
						nMeshes++;
						if( bAll ) nWhole++;
					}
					Console.WriteLine( "{0} headers: box as emulated {1}, centre {2}, radius {3}", nHdr, nHdrBox, nHdrC, nHdrR );
					Console.WriteLine( "{0} segments: centre as emulated {1}, radius {2}; {3} bones with one rigid segment: centre {4}, radius {5}; {6} of {7} meshes whole", nSegs, nC, nR, nBones, nBC, nBR, nWhole, nMeshes );
					return 0;
				}
				case "segperm": {
					// Which order of a segment's materials gives the compiled sphere centre: segperm <APE folder> <folder of raw compiled .ape> <mesh>...
					// (every order of up to 8 materials; two-sided materials' back faces after their own material, or all after the segment's last)
					foreach( string sName in asArgs.Skip( 3 ) ) {
						XbMesh m = XbMesh.Read( File.ReadAllBytes( Path.Combine( asArgs[2], sName + ".ape" ) ), uint.MaxValue );
						ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[1], sName + ".ape" ) ) );
						for( int nSeg = 0; nSeg < m.Segs.Count && nSeg < f.Segments.Count; nSeg++ ) {
							ApeSegment Seg = f.Segments[nSeg];
							int n = Seg.Materials.Count;
							if( n == 0 || n > 8 ) continue;
							List<Vec3>[] aC = new List<Vec3>[n];
							for( int i = 0; i < n; i++ ) { aC[i] = new List<Vec3>(); Decompile.MtlCorners( Seg, Seg.Materials[i], aC[i] ); }
							Sphere w = m.Segs[nSeg].Sphere;
							int[] P = Enumerable.Range( 0, n ).ToArray();
							int nHits = 0, nTried = 0;
							Action<int> Rec = null;
							Rec = k => {
								if( k == n ) {
									List<Vec3> All = new List<Vec3>();
									foreach( int i in P ) All.AddRange( aC[i] );
									Vec3 c; float fR; bool bBox;
									PasmSphere.Segment( All, out c, out fR, out bBox );
									nTried++;
									if( c.X == w.Pos.X && c.Y == w.Pos.Y && c.Z == w.Pos.Z ) { nHits++; if( nHits <= 6 ) Console.WriteLine( "  {0} seg {1}: order {2} gives the centre ({3}, radius {4})", sName, nSeg, string.Join( " ", P ), bBox ? "box" : "average", fR == w.Radius ? "right" : "off" ); }
									return;
								}
								for( int i = k; i < n; i++ ) { int t = P[k]; P[k] = P[i]; P[i] = t; Rec( k + 1 ); t = P[k]; P[k] = P[i]; P[i] = t; }
							};
							Rec( 0 );
							Console.WriteLine( "  {0} seg {1}: {2} materials ({3} corners), {4} orders, {5} give the centre", sName, nSeg, n, string.Join( " ", aC.Select( x => x.Count ) ), nTried, nHits );
						}
					}
					return 0;
				}
				case "apegraft": {
					// One source .ape's triangle order (its index arrays) on another's vertices, where the two have the same counts
					// (a sibling mesh of the same topology): apegraft <.ape with the order> <.ape with the vertices> <out .ape>
					ApeFile a = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) ), b = ApeFile.Read( File.ReadAllBytes( asArgs[2] ) );
					if( a.Segments.Count != b.Segments.Count ) { Console.WriteLine( "segment counts differ" ); return 1; }
					for( int i = 0; i < a.Segments.Count; i++ ) {
						ApeSegment x = a.Segments[i], y = b.Segments[i];
						if( x.Indices.Count != y.Indices.Count || x.Verts.Count != y.Verts.Count || x.Materials.Count != y.Materials.Count ) { Console.WriteLine( "segment {0}: counts differ", i ); return 1; }
						int nMoved = 0;
						for( int k = 0; k < x.Indices.Count; k++ ) { if( y.Indices[k] != x.Indices[k] ) nMoved++; y.Indices[k] = x.Indices[k]; }
						Console.WriteLine( "segment {0}: {1} of {2} indices changed", i, nMoved, x.Indices.Count );
					}
					File.WriteAllBytes( asArgs[3], b.Write() );
					return 0;
				}
				case "bonesfor": {
					// The rigid segments whose bone gives a VB vertex an exact model-space position: bonesfor <mst> <mesh> <vb> <index>...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						for( int k = 4; k < asArgs.Length; k++ ) {
							Vec3 t = Mesh.GetVertex( int.Parse( asArgs[3] ), int.Parse( asArgs[k] ) ).Pos;
							List<string> Hits = new List<string>();
							for( int s = 0; s < Mesh.Segs.Count; s++ ) {
								XbSeg Seg = Mesh.Segs[s];
								if( Seg.BoneMtxCount > 1 || Seg.BoneMtxIndex[0] >= Mesh.Bones.Count ) continue;
								XbBone b = Mesh.Bones[Seg.BoneMtxIndex[0]];
								int nBefore = Decompile.ExactMisses;
								Decompile.ExactModelPos( b.BoneToModel, b.ModelToBone, t );
								if( Decompile.ExactMisses == nBefore ) Hits.Add( s + " " + b.Name );
							}
							Console.WriteLine( "{0}: {1}", asArgs[k], string.Join( ", ", Hits ) );
						}
					}
					return 0;
				}
				case "posprobe": {
					// Which arithmetic reaches a compiled rigid-segment position from some model-space float near the plain
					// transform: posprobe <mst> <mesh> <vb> <index> <seg> [radius].  Counts hits within the radius (float steps
					// a axis) for double rounded once in two orders and exact (decimal) rounded once...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						Vec3 t = Mesh.GetVertex( int.Parse( asArgs[3] ), int.Parse( asArgs[4] ) ).Pos;
						XbSeg Seg = Mesh.Segs[int.Parse( asArgs[5] )];
						int nRadius = asArgs.Length > 6 ? int.Parse( asArgs[6] ) : 12;
						Mtx43 b2m = Mesh.Bones[Seg.BoneMtxIndex[0]].BoneToModel, m = Mesh.Bones[Seg.BoneMtxIndex[0]].ModelToBone;
						Vec3 p = new Vec3( (float)((double)b2m.Right.X * t.X + (double)b2m.Up.X * t.Y + (double)b2m.Front.X * t.Z + b2m.Pos.X),
										   (float)((double)b2m.Right.Y * t.X + (double)b2m.Up.Y * t.Y + (double)b2m.Front.Y * t.Z + b2m.Pos.Y),
										   (float)((double)b2m.Right.Z * t.X + (double)b2m.Up.Z * t.Y + (double)b2m.Front.Z * t.Z + b2m.Pos.Z) );
						float[,] M = { { m.Right.X, m.Up.X, m.Front.X, m.Pos.X }, { m.Right.Y, m.Up.Y, m.Front.Y, m.Pos.Y }, { m.Right.Z, m.Up.Z, m.Front.Z, m.Pos.Z } };
						float[] T = { t.X, t.Y, t.Z };
						Func<float[], int, float> D1 = ( q, r ) => (float)((double)M[r, 0] * q[0] + (double)M[r, 1] * q[1] + (double)M[r, 2] * q[2] + M[r, 3]);
						Func<float[], int, float> D2 = ( q, r ) => (float)((double)M[r, 3] + (double)M[r, 0] * q[0] + (double)M[r, 1] * q[1] + (double)M[r, 2] * q[2]);
						Func<float[], int, float> Ex = ( q, r ) => (float)(double)((decimal)(double)M[r, 0] * (decimal)(double)q[0] + (decimal)(double)M[r, 1] * (decimal)(double)q[1] + (decimal)(double)M[r, 2] * (decimal)(double)q[2] + (decimal)(double)M[r, 3]);
						var Models = new[] { new { Name = "double ((a+b)+c)+t", F = D1 }, new { Name = "double t+a+b+c", F = D2 }, new { Name = "exact rounded once", F = Ex } };
						Console.WriteLine( "target {0:R},{1:R},{2:R}; plain model {3:R},{4:R},{5:R}", t.X, t.Y, t.Z, p.X, p.Y, p.Z );
						foreach( var Mod in Models ) {
							int[] anAxis = new int[3];
							int nHits = 0;
							string sFirst = "";
							for( int dx = -nRadius; dx <= nRadius; dx++ ) for( int dy = -nRadius; dy <= nRadius; dy++ ) for( int dz = -nRadius; dz <= nRadius; dz++ ) {
								float[] q = { Decompile.StepFloat( p.X, dx ), Decompile.StepFloat( p.Y, dy ), Decompile.StepFloat( p.Z, dz ) };
								bool bAll = true;
								for( int r = 0; r < 3; r++ ) { if( Mod.F( q, r ) == T[r] ) anAxis[r]++; else bAll = false; }
								if( bAll ) { if( nHits == 0 ) sFirst = string.Format( " first at {0},{1},{2}", dx, dy, dz ); nHits++; }
							}
							Console.WriteLine( "  {0}: {1} hits{2}; per axis {3} {4} {5}", Mod.Name, nHits, sFirst, anAxis[0], anAxis[1], anAxis[2] );
						}
					}
					return 0;
				}
				case "idxdups": {
					// Compiled triangles that repeat another's three VB indices (any order), per mesh...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						foreach( string sName in asArgs.Skip( 2 ) ) {
							XbMesh Mesh = XbMesh.Read( Master, Master.Find( sName + ".ape" ) );
							Dictionary<string, int> Seen = new Dictionary<string, int>();
							int nTris = 0;
							foreach( XbMaterial m in Mesh.Materials ) foreach( XbCluster c in m.Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) {
								nTris++;
								string k = c.VB + ":" + string.Join( ",", t.OrderBy( i => i ) );
								int n; Seen[k] = (Seen.TryGetValue( k, out n ) ? n : 0) + 1;
							}
							Console.WriteLine( "{0}: {1} triangles, {2} index sets used more than once", sName, nTris, Seen.Count( p => p.Value > 1 ) );
						}
					}
					return 0;
				}
				case "sharedverts": {
					// VB vertices that clusters of two or more segments use (pasm welded identical bone-space vertices
					// across segments)...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						foreach( string sName in asArgs.Skip( 2 ) ) {
							XbMesh Mesh = XbMesh.Read( Master, Master.Find( sName + ".ape" ) );
							Dictionary<long, HashSet<int>> SegsOf = new Dictionary<long, HashSet<int>>();
							foreach( XbMaterial m in Mesh.Materials ) {
								foreach( XbCluster c in m.Clusters ) {
									foreach( int[] t in Mesh.Triangles( c ) ) foreach( int i in t ) {
										long k = ((long)c.VB << 32) | (uint)i;
										HashSet<int> h;
										if( !SegsOf.TryGetValue( k, out h ) ) SegsOf[k] = h = new HashSet<int>();
										h.Add( c.Seg );
									}
								}
							}
							Console.WriteLine( "{0}: {1} vertices used, {2} by two or more segments", sName, SegsOf.Count, SegsOf.Values.Count( h => h.Count > 1 ) );
						}
					}
					return 0;
				}
				case "normtry": {
					// What PasmNormal.Compile makes of a normal: normtry <the 9 unitized row values> <x> <y> <z> [steps]: and of every
					// normal within that many float steps of it that gives <wx> <wy> <wz> (three more arguments)...
					var Inv = System.Globalization.CultureInfo.InvariantCulture;
					float[] af = asArgs.Skip( 1 ).Take( 12 ).Select( x => float.Parse( x, Inv ) ).ToArray();
					float[][] aR = { new[] { af[0], af[1], af[2] }, new[] { af[3], af[4], af[5] }, new[] { af[6], af[7], af[8] } };
					Vec3 n = new Vec3( af[9], af[10], af[11] );
					Vec3 o = PasmNormal.Compile( aR, n );
					Console.WriteLine( string.Format( Inv, "{0:R} {1:R} {2:R} -> {3:R} {4:R} {5:R} (len2 {6:R})", n.X, n.Y, n.Z, o.X, o.Y, o.Z, (double)o.X * o.X + (double)o.Y * o.Y + (double)o.Z * o.Z ) );
					if( asArgs.Length >= 16 ) {
						float[] aw = asArgs.Skip( 13 ).Take( 3 ).Select( x => float.Parse( x, Inv ) ).ToArray();
						bool bFound;
						Vec3 q = PasmNormal.ModelNormal( aR, new Vec3( aw[0], aw[1], aw[2] ), n, out bFound );
						Console.WriteLine( string.Format( Inv, "ModelNormal: {0} {1:R} {2:R} {3:R}", bFound ? "found" : "MISSED", q.X, q.Y, q.Z ) );
					}
					return 0;
				}
				case "normlen": {
					// How long a mesh's VB normals are (rounded to 1e-5), as counts; with an .ape too, its normals...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						Dictionary<string, int> Lens = new Dictionary<string, int>();
						for( int v = 0; v < Mesh.VBs.Count; v++ ) {
							for( int i = 0; i < Mesh.VBs[v].VtxCount; i++ ) {
								Vec3 n = Mesh.GetVertex( v, i ).Norm;
								string s = Math.Sqrt( n.X * n.X + n.Y * n.Y + n.Z * n.Z ).ToString( "F5" );
								int k; Lens[s] = (Lens.TryGetValue( s, out k ) ? k : 0) + 1;
							}
						}
						Console.WriteLine( "VB normals: " + string.Join( ", ", Lens.OrderBy( p => p.Key ).Select( p => p.Key + " x" + p.Value ) ) );
					}
					if( asArgs.Length > 3 ) {
						ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[3] ) );
						Dictionary<string, int> Lens = new Dictionary<string, int>();
						foreach( ApeVert x in f.Segments.SelectMany( s => s.Verts ) ) {
							string s = Math.Sqrt( x.Norm.X * x.Norm.X + x.Norm.Y * x.Norm.Y + x.Norm.Z * x.Norm.Z ).ToString( "F5" );
							int k; Lens[s] = (Lens.TryGetValue( s, out k ) ? k : 0) + 1;
						}
						Console.WriteLine( "APE normals: " + string.Join( ", ", Lens.OrderBy( p => p.Key ).Select( p => p.Key + " x" + p.Value ) ) );
					}
					return 0;
				}
				case "bonemtx": {
					// A mesh's bones: each matrix's row lengths (scale) and the product of the two (identity if inverses)...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						Func<Vec3, string> Len = v => Math.Sqrt( v.X * v.X + v.Y * v.Y + v.Z * v.Z ).ToString( "R" );
						foreach( var b in Mesh.Bones.Take( 6 ) ) {
							Console.WriteLine( "{0}: B2M rows {1} {2} {3}; M2B rows {4} {5} {6}", b.Name, Len( b.BoneToModel.Right ), Len( b.BoneToModel.Up ), Len( b.BoneToModel.Front ),
								Len( b.ModelToBone.Right ), Len( b.ModelToBone.Up ), Len( b.ModelToBone.Front ) );
						}
					}
					return 0;
				}
				case "vtx": {
					// VB vertices at full precision, every UV set: vtx <mst> <mesh> <vb> <index>...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						for( int nArg = 4; nArg < asArgs.Length; nArg++ ) {
							XbMesh.Vertex x = Mesh.GetVertex( int.Parse( asArgs[3] ), int.Parse( asArgs[nArg] ) );
							double fLen = Math.Sqrt( x.Norm.X * x.Norm.X + x.Norm.Y * x.Norm.Y + x.Norm.Z * x.Norm.Z );
							Console.WriteLine( "{10}: pos {0:R} {1:R} {2:R}  norm {3:R} {4:R} {5:R} (length {6:R})  uv {7:R} {8:R}  color {9:x8}{11}",
								x.Pos.X, x.Pos.Y, x.Pos.Z, x.Norm.X, x.Norm.Y, x.Norm.Z, fLen, x.U[0], x.V[0], x.ARGB, asArgs[nArg],
								string.Concat( Enumerable.Range( 1, Mesh.VBs[int.Parse( asArgs[3] )].TCCount > 1 ? Mesh.VBs[int.Parse( asArgs[3] )].TCCount - 1 : 0 ).Select( k => "  uv" + k + " " + x.U[k].ToString( "R" ) + " " + x.V[k].ToString( "R" ) ) )
								+ string.Concat( Enumerable.Range( 0, x.LMU.Length ).Select( k => "  lm" + k + " " + x.LMU[k].ToString( "R" ) + " " + x.LMV[k].ToString( "R" ) ) ) );
						}
					}
					return 0;
				}
				case "vbbits": {
					// The VB vertices two compiled copies of a mesh differ in by index, at full precision, with the segment of the
					// first display list that uses each: vbbits <mst a> <mst b> <mesh>...
					using( Mst MA = new Mst( asArgs[1] ) ) using( Mst MB = new Mst( asArgs[2] ) ) {
						XbMesh A = XbMesh.Read( MA, MA.Find( asArgs[3] + ".ape" ) ), B = XbMesh.Read( MB, MB.Find( asArgs[3] + ".ape" ) );
						for( int nVB = 0; nVB < A.VBs.Count && nVB < B.VBs.Count; nVB++ ) {
							int nDiff = 0;
							for( int i = 0; i < A.VBs[nVB].VtxCount && i < B.VBs[nVB].VtxCount; i++ ) {
								XbMesh.Vertex x = A.GetVertex( nVB, i ), y = B.GetVertex( nVB, i );
								bool bPos = x.Pos.X != y.Pos.X || x.Pos.Y != y.Pos.Y || x.Pos.Z != y.Pos.Z, bNorm = x.Norm.X != y.Norm.X || x.Norm.Y != y.Norm.Y || x.Norm.Z != y.Norm.Z;
								if( !bPos && !bNorm ) continue;
								int nSeg = -1;
								foreach( XbMaterial m in A.Materials ) foreach( XbCluster c in m.Clusters ) if( nSeg < 0 && c.VB == nVB && A.Triangles( c ).Any( t => t.Contains( i ) ) ) nSeg = c.Seg;
								if( ++nDiff <= 40 ) Console.WriteLine( "vb {0} vtx {1} seg {2}:{3}{4}", nVB, i, nSeg,
									bPos ? string.Format( " pos {0:R} {1:R} {2:R} | {3:R} {4:R} {5:R}", x.Pos.X, x.Pos.Y, x.Pos.Z, y.Pos.X, y.Pos.Y, y.Pos.Z ) : "",
									bNorm ? string.Format( " norm {0:R} {1:R} {2:R} | {3:R} {4:R} {5:R}", x.Norm.X, x.Norm.Y, x.Norm.Z, y.Norm.X, y.Norm.Y, y.Norm.Z ) : "" );
							}
							Console.WriteLine( "vb {0}: {1} of {2} vertices differ", nVB, nDiff, A.VBs[nVB].VtxCount );
						}
					}
					return 0;
				}
				case "trisat": {
					// Every drawn triangle (and collision triangle) on the given corners, by position to 1e-3, with its winding
					// against the first's: trisat <mst> <mesh> x,y,z x,y,z x,y,z...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						Vec3[] P = asArgs.Skip( 3 ).Take( 3 ).Select( s => { float[] f = s.Split( ',' ).Select( x => float.Parse( x, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); return new Vec3( f[0], f[1], f[2] ); } ).ToArray();
						Func<Vec3, Vec3, bool> Eq = ( u, v ) => Math.Abs( u.X - v.X ) < 2e-3 && Math.Abs( u.Y - v.Y ) < 2e-3 && Math.Abs( u.Z - v.Z ) < 2e-3;
						Func<Vec3[], string> Wind = q => {
							// the order the corners come in, as positions of the given ones (0 1 2 = the given winding)
							int[] o = q.Select( v => Array.FindIndex( P, p => Eq( p, v ) ) ).ToArray();
							int r = Array.IndexOf( o, 0 );
							return r < 0 ? "?" : (o[(r + 1) % 3] == 1 ? "same" : "reversed");
						};
						for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
							for( int nCl = 0; nCl < Mesh.Materials[nMtl].Clusters.Count; nCl++ ) {
								XbCluster c = Mesh.Materials[nMtl].Clusters[nCl];
								List<int[]> T = Mesh.Triangles( c );
								for( int t = 0; t < T.Count; t++ ) {
									Vec3[] q = T[t].Select( i => Mesh.GetVertex( c.VB, i ).Pos ).ToArray();
									if( P.All( p => q.Any( v => Eq( p, v ) ) ) ) Console.WriteLine( "  mtl {0} cluster {1} tri {2} ({3}): {4} {5}", nMtl, nCl, t, t < c.ListTriCount ? "list" : "strip", Wind( q ), string.Join( " ", T[t] ) );
								}
							}
						}
						foreach( XbCollTri ct in Mesh.CollTris ) {
							Vec3[] q = ct.Idx.Select( i => Mesh.GetVertex( ct.VB, i ).Pos ).ToArray();
							if( P.All( p => q.Any( v => Eq( p, v ) ) ) ) Console.WriteLine( "  collision seg {0}: {1}, mask {2:x} type {3:x}: {4}", ct.Seg, Wind( q ), ct.Mask, ct.Type, string.Join( " ", ct.Idx ) );
						}
					}
					return 0;
				}
				case "orphanruns": {
					// Each mesh's orphan runs (VB vertices no drawn or collision triangle uses), by segment: orphanruns <mst>...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						foreach( MstEntry e in Master.Entries.Where( x => x.Ext == "ape" ).OrderBy( x => x.Name, StringComparer.OrdinalIgnoreCase ) ) {
							XbMesh Mesh;
							try { Mesh = XbMesh.Read( Master, e ); } catch( Exception ) { continue; }
							Dictionary<int, List<KeyValuePair<int, List<int>>>> Runs;
							try { Runs = Decompile.OrphanRunsOf( Mesh ); } catch( Exception ) { continue; }
							foreach( KeyValuePair<int, List<KeyValuePair<int, List<int>>>> kv in Runs ) {
								foreach( KeyValuePair<int, List<int>> r in kv.Value ) Console.WriteLine( "{0}\t{1}\t{2}\t{3}-{4}\t{5}", e.Name, kv.Key, r.Key, r.Value.Min(), r.Value.Max(), r.Value.Count );
							}
						}
					}
					return 0;
				}
				case "locoverscan": {
					// The display lists whose own vertices start elsewhere with InvertLoCover (a lower-ending list not taken as
					// numbered first unless the lists ending that low use every vertex up to it): locoverscan <mst>...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						foreach( MstEntry e in Master.Entries.Where( x => x.Ext == "ape" ).OrderBy( x => x.Name, StringComparer.OrdinalIgnoreCase ) ) {
							XbMesh Mesh;
							try { Mesh = XbMesh.Read( Master, e ); } catch( Exception ) { continue; }
							foreach( XbMaterial m in Mesh.Materials ) {
								foreach( XbCluster c in m.Clusters ) {
									List<int[]> T = Mesh.Triangles( c );
									if( T.Count == 0 ) continue;
									int nTop = T.Max( f => f.Max() ), nOld = -1, nNew = -1;
									foreach( XbMaterial m2 in Mesh.Materials ) {
										foreach( XbCluster c2 in m2.Clusters ) {
											if( c2 == c || c2.VB != c.VB ) continue;
											List<int[]> T2 = Mesh.Triangles( c2 );
											if( T2.Count == 0 ) continue;
											int nTop2 = T2.Max( f => f.Max() );
											if( nTop2 < nTop && nTop2 + 1 > nOld ) nOld = nTop2 + 1;
											if( nTop2 < nTop && nTop2 + 1 > nNew && Decompile._NumberedBelow( Mesh, c, nTop2 ) ) nNew = nTop2 + 1;
										}
									}
									if( nOld != nNew ) Console.WriteLine( "{0}\tlist at {1}\tVB {2}\tfrom {3} -> {4}", Mesh.Name, c.ListStart, c.VB, nOld, nNew );
								}
							}
						}
					}
					return 0;
				}
				case "apeverts": {
					// APE vertices near a point (all with -all), round-trip floats and |n|: apeverts <ape> <seg> [x y z r | -all]...
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					ApeSegment Seg = f.Segments[int.Parse( asArgs[2] )];
					for( int i = 0; i < Seg.Verts.Count; i++ ) {
						ApeVert v = Seg.Verts[i];
						if( asArgs.Length > 6 ) {
							double dx = v.Pos.X - double.Parse( asArgs[3] ), dy = v.Pos.Y - double.Parse( asArgs[4] ), dz = v.Pos.Z - double.Parse( asArgs[5] );
							if( dx * dx + dy * dy + dz * dz > Math.Pow( double.Parse( asArgs[6] ), 2 ) ) continue;
						}
						Console.WriteLine( "{0} p {1:R} {2:R} {3:R} n {4:R} {5:R} {6:R} |n| {7:R} uv {8:R} {9:R}", i, v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z, Math.Sqrt( (double)v.Norm.X * v.Norm.X + (double)v.Norm.Y * v.Norm.Y + (double)v.Norm.Z * v.Norm.Z ), v.U[0], v.V[0] );
					}
					return 0;
				}
				case "vbverts": {
					// VB vertices with position, normal and first UVs, round-trip floats: vbverts <mst> <mesh> <vb> <index>...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						int nVB = int.Parse( asArgs[3] );
						foreach( int i in asArgs.Skip( 4 ).Select( int.Parse ) ) {
							XbMesh.Vertex v = Mesh.GetVertex( nVB, i );
							Console.WriteLine( "{0} {1:R} {2:R} {3:R} {4:R} {5:R} {6:R} {7:R} {8:R}", i, v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z, v.U[0], v.V[0] );
						}
					}
					return 0;
				}
				case "tris": {
					// The drawn and collision triangles that use any of the given VB vertices: tris <mst> <mesh> <vb> <index>...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						int nVB = int.Parse( asArgs[3] );
						HashSet<int> Want = new HashSet<int>( asArgs.Skip( 4 ).Select( int.Parse ) );
						for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
							XbMaterial m = Mesh.Materials[nMtl];
							for( int nCl = 0; nCl < m.Clusters.Count; nCl++ ) {
								XbCluster c = m.Clusters[nCl];
								if( c.VB != nVB ) continue;
								foreach( int[] t in Mesh.Triangles( c ) ) {
									if( t.Any( Want.Contains ) ) Console.WriteLine( "mtl {0} cluster {1} seg {2}: {3}", nMtl, nCl, c.Seg, string.Join( " ", t ) );
								}
							}
						}
						foreach( XbCollTri t in Mesh.CollTris ) {
							if( t.VB == nVB && t.Idx.Any( Want.Contains ) ) Console.WriteLine( "coll seg {0}: {1}", t.Seg, string.Join( " ", t.Idx ) );
						}
					}
					return 0;
				}
				case "normdump": {
					// Every drawn corner of a compiled world within a radius: volume, material, texture, lightmapped, position,
					// vertex normal, colour and its triangle's winding normal (to match corners face by face across masters):
					// normdump <mst> <world> <x> <y> <z> <r>...
					var Inv = System.Globalization.CultureInfo.InvariantCulture;
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbWorld w = XbWorld.Read( Master, Master.Find( asArgs[2] + ".wld" ) );
						double cx = double.Parse( asArgs[3], Inv ), cy = double.Parse( asArgs[4], Inv ), cz = double.Parse( asArgs[5], Inv ), cr = double.Parse( asArgs[6], Inv );
						for( int nM = 0; nM < w.Meshes.Count; nM++ ) {
							XbMesh Mesh = w.Meshes[nM];
							for( int nT = 0; nT < Mesh.Materials.Count; nT++ ) {
								XbMaterial Mtl = Mesh.Materials[nT];
								foreach( XbCluster c in Mtl.Clusters ) {
									foreach( int[] t in Mesh.Triangles( c ) ) {
										XbMesh.Vertex[] v = t.Select( i => Mesh.GetVertex( c.VB, i ) ).ToArray();
										double ax = v[1].Pos.X - v[0].Pos.X, ay = v[1].Pos.Y - v[0].Pos.Y, az = v[1].Pos.Z - v[0].Pos.Z, bx = v[2].Pos.X - v[0].Pos.X, by = v[2].Pos.Y - v[0].Pos.Y, bz = v[2].Pos.Z - v[0].Pos.Z;
										double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, nl = Math.Sqrt( nx * nx + ny * ny + nz * nz );
										if( nl == 0 ) continue;
										foreach( XbMesh.Vertex p in v ) {
											double dx = p.Pos.X - cx, dy = p.Pos.Y - cy, dz = p.Pos.Z - cz;
											if( dx * dx + dy * dy + dz * dz > cr * cr ) continue;
											Console.WriteLine( string.Format( Inv, "{0}\t{1}\t{2}\t{3}\t{4:F3},{5:F3},{6:F3}\t{7:F4},{8:F4},{9:F4}\t{10:F3},{11:F3},{12:F3}\t{13:x8}", nM, nT,
												Mtl.Layers[0] != null ? Mtl.Layers[0].Name : "-", Mtl.LightMaps.Count > 0 ? "L" : "V", p.Pos.X, p.Pos.Y, p.Pos.Z, p.Norm.X, p.Norm.Y, p.Norm.Z,
												nx / nl, ny / nl, nz / nl, p.ARGB ) );
										}
									}
								}
							}
						}
					}
					return 0;
				}
				case "worldenv": {
					// What a compiled world gives the renderer besides its meshes: ambient, fog, streaming, each light (every
					// field), each placed shape (mesh, place, tint, instance flags, cull distance, lightmaps, colour streams)...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbWorld w = XbWorld.Read( Master, Master.Find( asArgs[2] + ".wld" ) );
						var Inv = System.Globalization.CultureInfo.InvariantCulture;
						Console.WriteLine( string.Format( Inv, "ambient {0} x{1}; fog {2}-{3} {4}; streaming {5}", w.Ambient, w.AmbientIntensity, w.FogStart, w.FogEnd, w.FogMotif, w.StreamingBytes ) );
						foreach( XbLight l in w.Lights ) {
							Console.WriteLine( string.Format( Inv, "light {0} type {1} id {2} flags 0x{3:x} I {4} colour {5} at ({6:F2} {7:F2} {8:F2}) r {9:F2} spot {10}/{11} corona {12} {13} ppx {14} bone {15} dir ({16:F2} {17:F2} {18:F2})",
								l.Name, l.Type, l.LightID, l.Flags, l.Intensity, l.Motif, l.Influence.Pos.X, l.Influence.Pos.Y, l.Influence.Pos.Z, l.Influence.Radius,
								l.SpotInner, l.SpotOuter, l.CoronaTex, l.CoronaScale, l.PerPixelTex, l.ParentBone, l.Orientation.Front.X, l.Orientation.Front.Y, l.Orientation.Front.Z ) );
						}
						foreach( XbShapeInit s in w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH ) ) {
							Console.WriteLine( string.Format( Inv, "mesh {0} at ({1:F2} {2:F2} {3:F2}) tint ({4:F3} {5:F3} {6:F3}) flags 0x{7:x} cull2 {8} lightmaps {9} colourstreams {10} mean {11}",
								s.MeshName, s.Mtx.Pos.X, s.Mtx.Pos.Y, s.Mtx.Pos.Z, s.Tint.X, s.Tint.Y, s.Tint.Z, s.MeshInstFlags, s.CullDist2,
								string.Join( ",", s.LightMaps.Where( x => !string.IsNullOrEmpty( x ) ) ), s.ColorStreams.Count,
								s.ColorStreams.Count == 0 ? "-" : string.Format( Inv, "{0:F1} {1:F1} {2:F1}", s.ColorStreams.SelectMany( c => c.Value ).Average( x => (double)((x >> 16) & 0xff) ),
									s.ColorStreams.SelectMany( c => c.Value ).Average( x => (double)((x >> 8) & 0xff) ), s.ColorStreams.SelectMany( c => c.Value ).Average( x => (double)(x & 0xff) ) ) ) );
						}
					}
					return 0;
				}
				case "texstats": {
					// Textures of two masters side by side, level by level: format, size, flags, levels, and each level's mean
					// A/R/G/B (the second's minus the first's): texstats <mst a> <mst b> <name>...
					using( Mst A = new Mst( asArgs[1] ), B = new Mst( asArgs[2] ) ) {
						foreach( string sName in asArgs.Skip( 3 ) ) {
							MstEntry ea = A.Find( sName + ".tga" ), eb = B.Find( sName + ".tga" );
							if( ea == null || eb == null ) {
								Console.WriteLine( "{0}: missing in {1}", sName, ea == null ? "a" : "b" );
								continue;
							}
							byte[] da = A.Read( ea ), db = B.Read( eb );
							XbTex ta = XbTex.Decode( da ), tb = XbTex.Decode( db );
							Console.WriteLine( "{0}: a {1}x{2} {3} flags 0x{4:x} {5} levels {6} bytes; b {7}x{8} {9} flags 0x{10:x} {11} levels {12} bytes{13}", sName,
								ta.Width, ta.Height, ta.Format, ta.Flags, ta.LodCount, da.Length, tb.Width, tb.Height, tb.Format, tb.Flags, tb.LodCount, db.Length,
								da.SequenceEqual( db ) ? " IDENTICAL" : "" );
							for( int l = 0; l < Math.Min( ta.LodCount, tb.LodCount ); l++ ) {
								int wa, ha, wb, hb;
								uint[] pa = XbTex.DecodeLevel( da, ta, l, out wa, out ha ), pb = XbTex.DecodeLevel( db, tb, l, out wb, out hb );
								Func<uint[], int, double> Mean = ( p, s ) => p.Average( x => (double)((x >> s) & 0xff) );
								double fDiff = wa == wb && ha == hb ? Enumerable.Range( 0, pa.Length ).Average( i => (Math.Abs( (int)((pa[i] >> 16) & 0xff) - (int)((pb[i] >> 16) & 0xff) )
									+ Math.Abs( (int)((pa[i] >> 8) & 0xff) - (int)((pb[i] >> 8) & 0xff) ) + Math.Abs( (int)(pa[i] & 0xff) - (int)(pb[i] & 0xff) )) / 3.0 ) : -1;
								Console.WriteLine( "  level {0} {1}x{2}: a ARGB {3:F1} {4:F1} {5:F1} {6:F1}  b {7:F1} {8:F1} {9:F1} {10:F1}  b-a RGB {11:+0.0;-0.0} {12:+0.0;-0.0} {13:+0.0;-0.0}  mean|d| {14:F2}",
									l, wa, ha, Mean( pa, 24 ), Mean( pa, 16 ), Mean( pa, 8 ), Mean( pa, 0 ), Mean( pb, 24 ), Mean( pb, 16 ), Mean( pb, 8 ), Mean( pb, 0 ),
									Mean( pb, 16 ) - Mean( pa, 16 ), Mean( pb, 8 ) - Mean( pa, 8 ), Mean( pb, 0 ) - Mean( pa, 0 ), fDiff );
							}
						}
					}
					return 0;
				}
				case "topng": {
					// Textures decoded (level 0, as the game reads them) to PNG, with their header: topng <mst> <out folder> <name>...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						Directory.CreateDirectory( asArgs[2] );
						foreach( string sName in asArgs.Skip( 3 ) ) {
							MstEntry e = Master.Find( sName + ".tga" );
							if( e == null ) {
								Console.WriteLine( "{0}: not in the master file", sName );
								continue;
							}
							byte[] aData = Master.Read( e );
							XbTex t = XbTex.Decode( aData );
							using( System.Drawing.Bitmap Bmp = new System.Drawing.Bitmap( t.Width, t.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb ) ) {
								for( int y = 0; y < t.Height; y++ ) {
									for( int x = 0; x < t.Width; x++ ) {
										Bmp.SetPixel( x, y, System.Drawing.Color.FromArgb( (int)(t.ARGB[y * t.Width + x] | 0xff000000) ) );
									}
								}
								Bmp.Save( Path.Combine( asArgs[2], sName + ".png" ), System.Drawing.Imaging.ImageFormat.Png );
							}
							Console.WriteLine( "{0}: {1}x{2} {3}, flags 0x{4:x}, {5} levels, {6} bytes", sName, t.Width, t.Height, t.Format, t.Flags, t.LodCount, aData.Length );
						}
					}
					return 0;
				}
				case "vrcompare": {
					// A world's vertex radiosity instances in two master files, matched by mesh name and position: instance
					// flags, the mesh's entry flags and VB sizes, each colour stream (VB, colours, mean RGB as ARGB)...
					// vrcompare <mst a> <mst b> <world>
					using( Mst A = new Mst( asArgs[1] ), B = new Mst( asArgs[2] ) ) {
						Func<Mst, List<XbShapeInit>> Shapes = m => XbWorld.Read( m, m.Find( asArgs[3] + ".wld" ) ).Shapes.Where( s => s.MeshName != null ).ToList();
						List<XbShapeInit> La = Shapes( A ), Lb = Shapes( B );
						Dictionary<string, string> MeshInfo = new Dictionary<string, string>();
						Func<Mst, string, string> Info = ( m, sMesh ) => {
							string sKey = (m == A ? "a:" : "b:") + sMesh.ToLowerInvariant();
							string s;
							if( MeshInfo.TryGetValue( sKey, out s ) ) {
								return s;
							}
							MstEntry e = m.Find( sMesh + ".ape" );
							if( e == null ) {
								s = "(no mesh)";
							} else {
								XbMesh Mesh = XbMesh.Read( m, e );
								double vr = 0, vg = 0, vb = 0;
								int vn = 0;
								for( int v = 0; v < Mesh.VBs.Count; v++ ) {
									for( int i = 0; i < Mesh.VBs[v].VtxCount; i++ ) {
										uint c = Mesh.GetVertex( v, i ).ARGB;
										vr += (c >> 16) & 0xff; vg += (c >> 8) & 0xff; vb += c & 0xff;
										vn++;
									}
								}
								vn = Math.Max( 1, vn );
								s = string.Format( "entry 0x{0:x}, VBs {1} (own colours {2:0}/{3:0}/{4:0})", e.Flags, string.Join( "/", Mesh.VBs.Select( v => v.VtxCount ) ), vr / vn, vg / vn, vb / vn );
							}
							return MeshInfo[sKey] = s;
						};
						Func<XbShapeInit, string> Streams = s => s.ColorStreams.Count == 0 ? "no streams" : string.Join( " ", s.ColorStreams.Select( cs => {
							double r = 0, g = 0, b = 0;
							foreach( uint c in cs.Value ) {
								r += (c >> 16) & 0xff; g += (c >> 8) & 0xff; b += c & 0xff;
							}
							int n = Math.Max( 1, cs.Value.Length );
							return string.Format( "VB{0}:{1} rgb {2:0}/{3:0}/{4:0} a {5:x2} black {6}", cs.Key, cs.Value.Length, r / n, g / n, b / n, cs.Value.Length > 0 ? cs.Value[0] >> 24 : 0,
								cs.Value.Count( c => (c & 0xffffff) == 0 ) );
						} ) );
						Func<XbShapeInit, XbShapeInit, bool> Same = ( p, q ) => p.MeshName.Equals( q.MeshName, StringComparison.OrdinalIgnoreCase )
							&& Math.Abs( p.Mtx.Pos.X - q.Mtx.Pos.X ) < 0.2 && Math.Abs( p.Mtx.Pos.Y - q.Mtx.Pos.Y ) < 0.2 && Math.Abs( p.Mtx.Pos.Z - q.Mtx.Pos.Z ) < 0.2;
						HashSet<XbShapeInit> UsedB = new HashSet<XbShapeInit>();
						int nBoth = 0, nOnlyA = 0, nLost = 0, nGained = 0;
						foreach( XbShapeInit sa in La.Where( s => (s.MeshInstFlags & 0x80) != 0 || s.ColorStreams.Count > 0 ) ) {
							XbShapeInit sb = Lb.FirstOrDefault( s => !UsedB.Contains( s ) && Same( sa, s ) );
							if( sb != null ) {
								UsedB.Add( sb );
							}
							bool bOk = sb != null && (sb.MeshInstFlags & 0x80) != 0 && sb.ColorStreams.Count > 0;
							if( sb == null ) {
								nOnlyA++;
							} else if( bOk ) {
								nBoth++;
							} else {
								nLost++;
							}
							Console.WriteLine( "{0} at {1}{2}", sa.MeshName, sa.Mtx.Pos, bOk ? "" : "   <<<" );
							Console.WriteLine( "  a: flags 0x{0:x} {1}; {2}", sa.MeshInstFlags, Info( A, sa.MeshName ), Streams( sa ) );
							Console.WriteLine( "  b: {0}", sb == null ? "(no placement here)" : string.Format( "flags 0x{0:x} {1}; {2}", sb.MeshInstFlags, Info( B, sb.MeshName ), Streams( sb ) ) );
							Func<XbShapeInit, string> GDv = s => s.Data == null ? "" : string.Join( "; ", s.Data.Tables.Select( t => t.Key + "=" + string.Join( ",", t.Value.Select( f => f.ToString() ) ) ) );
							Console.WriteLine( "  game data: a [{0}]{1}", GDv( sa ), sb == null ? "" : (GDv( sb ) == GDv( sa ) ? ", b the same" : "; b [" + GDv( sb ) + "]") );
							if( bOk ) {
								// Each vertex's colour, matched by position and normal: how far b's are from a's...
								Func<Mst, XbShapeInit, Dictionary<string, List<uint>>> ByPos = ( m, s ) => {
									XbMesh Mesh = XbMesh.Read( m, m.Find( s.MeshName + ".ape" ) );
									Dictionary<string, List<uint>> d = new Dictionary<string, List<uint>>();
									foreach( var cs in s.ColorStreams ) {
										for( int v = 0; v < cs.Value.Length && v < Mesh.VBs[cs.Key].VtxCount; v++ ) {
											XbMesh.Vertex x = Mesh.GetVertex( cs.Key, v );
											string k = string.Format( "{0:0.00},{1:0.00},{2:0.00}", x.Pos.X, x.Pos.Y, x.Pos.Z );
											List<uint> l;
											if( !d.TryGetValue( k, out l ) ) {
												d[k] = l = new List<uint>();
											}
											l.Add( cs.Value[v] );
										}
									}
									return d;
								};
								Dictionary<string, List<uint>> Pa = ByPos( A, sa ), Pb = ByPos( B, sb );
								Func<List<uint>, double[]> Mean = l => new double[] { l.Average( c => (double)((c >> 16) & 0xff) ), l.Average( c => (double)((c >> 8) & 0xff) ), l.Average( c => (double)(c & 0xff) ) };
								int nMatched = 0;
								double fErr = 0, fMax = 0;
								foreach( var kv in Pa ) {
									List<uint> lb;
									if( !Pb.TryGetValue( kv.Key, out lb ) ) {
										continue;
									}
									double[] ca = Mean( kv.Value ), cb = Mean( lb );
									double e = (Math.Abs( ca[0] - cb[0] ) + Math.Abs( ca[1] - cb[1] ) + Math.Abs( ca[2] - cb[2] )) / 3;
									fErr += e;
									fMax = Math.Max( fMax, e );
									nMatched++;
								}
								Console.WriteLine( "  positions: {0} in a, {1} in b, {2} matched; colour off by {3:0.0} on average (most {4:0.0})", Pa.Count, Pb.Count, nMatched, nMatched > 0 ? fErr / nMatched : 0, fMax );
							}
						}
						foreach( XbShapeInit sb in Lb.Where( s => !UsedB.Contains( s ) && ((s.MeshInstFlags & 0x80) != 0 || s.ColorStreams.Count > 0) ) ) {
							nGained++;
							Console.WriteLine( "{0} at {1}   (only in b)", sb.MeshName, sb.Mtx.Pos );
							Console.WriteLine( "  b: flags 0x{0:x} {1}; {2}", sb.MeshInstFlags, Info( B, sb.MeshName ), Streams( sb ) );
						}
						Console.WriteLine( "vertex radiosity instances: {0} lit in both, {1} not lit in b, {2} not placed in b, {3} only in b", nBoth, nLost, nOnlyA, nGained );

						// Every other placed mesh whose static lighting differs (instance flags, lightmaps)...
						Console.WriteLine();
						Console.WriteLine( "Other placements whose flags or lightmaps differ:" );
						UsedB.Clear();
						int nDiff = 0, nSame = 0;
						Func<XbShapeInit, string> LMs = s => string.Join( ",", s.LightMaps.Where( x => x != null ) );
						Func<XbShapeInit, string> GD = s => s.Data == null ? "" : string.Join( "; ", s.Data.Tables.Select( t => t.Key + "=" + string.Join( ",", t.Value.Select( f => f.ToString() ) ) ) );
						foreach( XbShapeInit sa in La ) {
							XbShapeInit sb = Lb.FirstOrDefault( s => !UsedB.Contains( s ) && Same( sa, s ) );
							if( sb == null ) {
								Console.WriteLine( "  {0} at {1}: flags 0x{2:x}, lightmaps [{3}]; not placed in b", sa.MeshName, sa.Mtx.Pos, sa.MeshInstFlags, LMs( sa ) );
								nDiff++;
								continue;
							}
							UsedB.Add( sb );
							bool bLMa = sa.LightMaps.Any( x => x != null ), bLMb = sb.LightMaps.Any( x => x != null );
							string sGDa = GD( sa ), sGDb = GD( sb );
							if( sGDa != sGDb ) {
								Console.WriteLine( "  {0} at {1}: game data differs: a [{2}]; b [{3}]", sa.MeshName, sa.Mtx.Pos, sGDa, sGDb );
								nDiff++;
								continue;
							}
							if( sa.MeshInstFlags != sb.MeshInstFlags || bLMa != bLMb ) {
								Console.WriteLine( "  {0} at {1}: a flags 0x{2:x} [{3}] {4}; b flags 0x{5:x} [{6}] {7}", sa.MeshName, sa.Mtx.Pos, sa.MeshInstFlags, LMs( sa ), Info( A, sa.MeshName ),
									sb.MeshInstFlags, LMs( sb ), Info( B, sb.MeshName ) );
								nDiff++;
							} else {
								nSame++;
							}
						}
						foreach( XbShapeInit sb in Lb.Where( s => !UsedB.Contains( s ) ) ) {
							Console.WriteLine( "  {0} at {1}: flags 0x{2:x}, lightmaps [{3}]; only in b", sb.MeshName, sb.Mtx.Pos, sb.MeshInstFlags, LMs( sb ) );
							nDiff++;
						}
						Console.WriteLine( "placed meshes: {0} the same, {1} differ", nSame, nDiff );

						// Lightmapped placements: the instance's first lightmap sampled at its mesh's lightmap UVs (mean RGB)...
						Console.WriteLine();
						Console.WriteLine( "Lightmapped placements (first lightmap at the mesh's lightmap UVs, mean RGB):" );
						Dictionary<string, XbTex> TexCache = new Dictionary<string, XbTex>( StringComparer.OrdinalIgnoreCase );
						Func<Mst, XbShapeInit, string> LMSample = ( m, s ) => {
							if( s.LightMaps[0] == null ) {
								return "no lightmap";
							}
							string sTexKey = (m == A ? "a:" : "b:") + s.LightMaps[0];
							XbTex T;
							if( !TexCache.TryGetValue( sTexKey, out T ) ) {
								MstEntry te = m.Find( s.LightMaps[0] + ".tga" );
								TexCache[sTexKey] = T = te == null ? null : XbTex.Decode( m.Read( te ) );
							}
							if( T == null ) {
								return s.LightMaps[0] + " (missing)";
							}
							XbMesh Mesh = XbMesh.Read( m, m.Find( s.MeshName + ".ape" ) );
							double r = 0, g = 0, b = 0;
							int n = 0;
							for( int v = 0; v < Mesh.VBs.Count; v++ ) {
								for( int i = 0; i < Mesh.VBs[v].VtxCount; i++ ) {
									XbMesh.Vertex x = Mesh.GetVertex( v, i );
									if( x.LMU.Length == 0 ) {
										continue;
									}
									int tx = Math.Max( 0, Math.Min( T.Width - 1, (int)(x.LMU[0] * T.Width) ) ), ty = Math.Max( 0, Math.Min( T.Height - 1, (int)(x.LMV[0] * T.Height) ) );
									uint c = T.ARGB[ty * T.Width + tx];
									r += (c >> 16) & 0xff; g += (c >> 8) & 0xff; b += c & 0xff;
									n++;
								}
							}
							return n == 0 ? s.LightMaps[0] + " (mesh has no lightmap UVs)" : string.Format( "{0} {1}x{2}: {3:0}/{4:0}/{5:0} over {6} vertices", s.LightMaps[0], T.Width, T.Height, r / n, g / n, b / n, n );
						};
						// Textures the placed meshes and the world's own meshes use that b doesn't have...
						Console.WriteLine();
						HashSet<string> Missing = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
						Action<XbMesh, string> CheckTex = ( Mesh, sOwner ) => {
							foreach( XbMaterial x in Mesh.Materials ) {
								foreach( XbTexRef r in x.Layers.Concat( new XbTexRef[] { x.DetailMap, x.ZMask, x.EMask, x.SMask, x.BumpMap } ) ) {
									if( r != null && !string.IsNullOrEmpty( r.Name ) && B.Find( r.Name + ".tga" ) == null && Missing.Add( r.Name ) ) {
										Console.WriteLine( "  {0} (used by {1}; in a: {2})", r.Name, sOwner, A.Find( r.Name + ".tga" ) != null );
									}
								}
							}
						};
						Console.WriteLine( "Textures missing from b:" );
						foreach( string sMesh in Lb.Select( s => s.MeshName ).Distinct( StringComparer.OrdinalIgnoreCase ) ) {
							MstEntry e = B.Find( sMesh + ".ape" );
							if( e == null ) {
								Console.WriteLine( "  mesh {0} missing from b", sMesh );
								continue;
							}
							CheckTex( XbMesh.Read( B, e ), sMesh );
						}
						foreach( XbMesh Mesh in XbWorld.Read( B, B.Find( asArgs[3] + ".wld" ) ).Meshes ) {
							CheckTex( Mesh, "the world" );
						}
						Console.WriteLine( "{0} missing", Missing.Count );

						UsedB.Clear();
						foreach( XbShapeInit sa in La.Where( s => (s.MeshInstFlags & 0x40) != 0 ) ) {
							XbShapeInit sb = Lb.FirstOrDefault( s => !UsedB.Contains( s ) && Same( sa, s ) );
							if( sb != null ) {
								UsedB.Add( sb );
							}
							Console.WriteLine( "  {0} at {1}: a {2}; b {3}", sa.MeshName, sa.Mtx.Pos, LMSample( A, sa ), sb == null ? "(no placement)" : LMSample( B, sb ) );
						}
					}
					return 0;
				}
				case "apelights": {
					// A source APE/.wld's lights (and, with a position, only those within r of it): apelights <ape> [x y z r]...
					var IC = System.Globalization.CultureInfo.InvariantCulture;
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[2 - 1] ) );
					bool bNear = asArgs.Length >= 6;
					double px = bNear ? double.Parse( asArgs[2], IC ) : 0, py = bNear ? double.Parse( asArgs[3], IC ) : 0, pz = bNear ? double.Parse( asArgs[4], IC ) : 0, pr = bNear ? double.Parse( asArgs[5], IC ) : 0;
					for( int i = 0; i < f.Lights.Count; i++ ) {
						ApeLight l = f.Lights[i];
						double dx = l.Sphere.Pos.X - px, dy = l.Sphere.Pos.Y - py, dz = l.Sphere.Pos.Z - pz, d = Math.Sqrt( dx * dx + dy * dy + dz * dz );
						if( bNear && d > pr ) continue;
						Console.WriteLine( string.Format( IC, "#{0,-4} {1,-16} type {2} flags 0x{3:x} motif {4} id {5} at ({6:0.##}, {7:0.##}, {8:0.##}) r {9:0.##} colour {10:0.##}/{11:0.##}/{12:0.##} x{13:0.##} spot {14:0.##}/{15:0.##} dir ({18:0.####}, {19:0.####}, {20:0.####}) parent '{16}'{17}",
							i, l.Name, l.Type, l.Flags, l.MotifID, l.LightID, l.Sphere.Pos.X, l.Sphere.Pos.Y, l.Sphere.Pos.Z, l.Sphere.Radius, l.Color.X, l.Color.Y, l.Color.Z, l.Intensity,
							l.SpotInner, l.SpotOuter, l.ParentBone, bNear ? string.Format( IC, " (d {0:0.#})", d ) : "", l.Dir.X, l.Dir.Y, l.Dir.Z ) );
					}
					return 0;
				}
				case "apereorder": {
					// apereorder <in .wld> <out .wld> <keys.csv>: each material's triangles stably sorted by a key ("seg,mtl,tri,key" lines;
					// triangles without one keep the key of the one before): an experiment tool (worker 1, 12/08)...
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					var Keys = new Dictionary<string, double>();
					foreach( string sLine in File.ReadAllLines( asArgs[3] ) ) {
						string[] a = sLine.Split( ',' );
						if( a.Length < 4 ) continue;
						Keys[a[0] + "," + a[1] + "," + a[2]] = double.Parse( a[3], System.Globalization.CultureInfo.InvariantCulture );
					}
					int nMoved = 0;
					for( int s = 0; s < f.Segments.Count; s++ ) {
						ApeSegment sg = f.Segments[s];
						var Idx = new List<uint>();
						for( int mi = 0; mi < sg.Materials.Count; mi++ ) {
							ApeMaterial m = sg.Materials[mi];
							var L = new List<Tuple<double, int, uint[]>>();
							double fLast = -1;
							for( int t = 0; t * 3 + 2 < m.NumIndices; t++ ) {
								int n = (int)m.FirstIndex + t * 3;
								double k;
								if( Keys.TryGetValue( s + "," + mi + "," + t, out k ) ) fLast = k;
								L.Add( Tuple.Create( fLast, t, new[] { sg.Indices[n], sg.Indices[n + 1], sg.Indices[n + 2] } ) );
							}
							var S = L.OrderBy( x => x.Item1 ).ThenBy( x => x.Item2 ).ToList();
							for( int i = 0; i < S.Count; i++ ) if( S[i].Item2 != i ) nMoved++;
							m.FirstIndex = (uint)Idx.Count;
							foreach( var x in S ) Idx.AddRange( x.Item3 );
						}
						sg.Indices = Idx;
					}
					File.WriteAllBytes( asArgs[2], f.Write() );
					Console.WriteLine( "{0}: {1} triangles in another place, written", Path.GetFileName( asArgs[2] ), nMoved );
					return 0;
				}
				case "apetris": {
					// Triangles of a source APE/.wld dropped or turned over: apetris <in> <out> (-drop | -flip) <segment> <material
					// index> <triangle index>[,<triangle index>...] (indices as apeinfo -tris lists them, from 0).  -flip swaps two
					// corners and negates the three corners' normals (corners another triangle shares get their own copies);
					// -normals negates the normals only and keeps the winding; -turn swaps corners 0 and 1 (and negates the normals), which
					// gives a two-sided face pasm wrote as a back (v1, v0, v2) its front again (11/28, Night Sneak 2: -flip's swap of
					// corners 1 and 2 is the same face but another first corner, and pasm's chart links go by corner order)...
					byte[] a = File.ReadAllBytes( asArgs[1] );
					ApeFile f = ApeFile.Read( a );
					if( !a.SequenceEqual( f.Write() ) ) { Console.WriteLine( "{0}: doesn't rewrite byte for byte; left alone", asArgs[1] ); return 1; }
					ApeTris.Apply( f, asArgs, Path.GetFileName( asArgs[2] ), false );
					File.WriteAllBytes( asArgs[2], f.Write() );
					return 0;
				}
				case "lmflags": {
					// Lightmapping flags in local sources:
					//   lmflags objects <wld> [<mesh,...> <clear hex> [-set] [-write]]  list objects with any of 0x8000 (NO_LM_USE) / 0x1
					//     (STATIC); with a mesh list, clear the given bits on those objects' flags, in place (4 bytes each)
					//   lmflags materials <ape> <set hex> [-mtl i,j] [-write]  OR the bits into every material's flags, or those (0x40 =
					//     DO_NOT_BLOCK_LM, *nolmblock), by rewriting the APE after checking it rewrites byte for byte
					bool bWrite = asArgs.Contains( "-write" );
					if( asArgs[1] == "objects" ) {
						byte[] a = File.ReadAllBytes( asArgs[2] );
						ApeReader R = new ApeReader( a );
						R.N = 32;		// (signature, version, bytes, name 16, world flag; then the counts)
						int nBones = R.U16(); R.U16(); int nLights = R.U16(); R.U16(); int nObjects = R.U16();
						HashSet<string> Names = asArgs.Length > 4 ? new HashSet<string>( asArgs[3].Split( ',' ), StringComparer.OrdinalIgnoreCase ) : null;
						uint nClear = asArgs.Length > 4 ? Convert.ToUInt32( asArgs[4], 16 ) : 0;
						R.N = 132 + nBones * ApeBone.BYTES + nLights * ApeLight.BYTES;
						int nChanged = 0;
						for( int i = 0; i < nObjects; i++ ) {
							int nAt = R.N;
							ApeObject o = ApeObject.Read( R );
							bool bMine = Names != null && Names.Contains( o.Name );
							// (-set: OR the bits in instead of clearing them, e.g. 8000 = *nolmuse, out of the bake)...
							bool bSet = asArgs.Contains( "-set" );
							uint nNew = bSet ? o.Flags | nClear : o.Flags & ~nClear;
							if( (o.Flags & 0x8000) != 0 || bMine ) {
								Console.WriteLine( "  #{0,-4} {1,-16} flags 0x{2:x}{3}", i, o.Name, o.Flags, bMine && nNew != o.Flags ? string.Format( " -> 0x{0:x}", nNew ) : "" );
							}
							if( bMine && nNew != o.Flags ) {
								uint n = Bin.U32( a, nAt + 16 );
								if( n != o.Flags ) throw new Exception( "flags not where expected" );
								n = nNew;
								a[nAt + 16] = (byte)n; a[nAt + 17] = (byte)(n >> 8); a[nAt + 18] = (byte)(n >> 16); a[nAt + 19] = (byte)(n >> 24);
								nChanged++;
							}
						}
						Console.WriteLine( "{0}: {1} objects, {2} changed{3}", Path.GetFileName( asArgs[2] ), nObjects, nChanged, bWrite && nChanged > 0 ? ", written" : "" );
						if( bWrite && nChanged > 0 ) File.WriteAllBytes( asArgs[2], a );
						return 0;
					}
					if( asArgs[1] == "materials" || asArgs[1] == "starmaterials" ) {
						// (starmaterials: the material's star-command flags byte, ApeCommands_t.nFlags, where the Max exporter
						// puts *nolmblock and the like, instead of the material's own flags word)
						bool bStar = asArgs[1] == "starmaterials";
						byte[] a = File.ReadAllBytes( asArgs[2] );
						ApeFile f = ApeFile.Read( a );
						byte[] b = f.Write();
						if( !a.SequenceEqual( b ) ) { Console.WriteLine( "{0}: doesn't rewrite byte for byte; left alone", asArgs[2] ); return 1; }
						uint nSet = Convert.ToUInt32( asArgs[3], 16 );
						int nMats = 0, nChanged = 0;
						// (-mtl i,j: only those materials, numbered over all segments as apeinfo lists them)...
						int nMtlArg = Array.IndexOf( asArgs, "-mtl" );
						HashSet<int> Only = nMtlArg > 0 ? new HashSet<int>( asArgs[nMtlArg + 1].Split( ',' ).Select( int.Parse ) ) : null;
						foreach( ApeSegment s in f.Segments ) foreach( ApeMaterial m in s.Materials ) {
							nMats++;
							if( Only != null && !Only.Contains( nMats - 1 ) ) continue;
							if( bStar ) { if( (m.Commands.Flags & nSet) != nSet ) { m.Commands.Flags |= (byte)nSet; nChanged++; } }
							else if( (m.Flags & nSet) != nSet ) { m.Flags |= nSet; nChanged++; }
						}
						Console.WriteLine( "{0}: {1} materials, {2} changed{3}", Path.GetFileName( asArgs[2] ), nMats, nChanged, bWrite && nChanged > 0 ? ", written" : "" );
						if( bWrite && nChanged > 0 ) File.WriteAllBytes( asArgs[2], f.Write() );
						return 0;
					}
					_Usage();
					return 1;
				}
				case "vrdiff": {
					// Placements' baked vertex colours, retail against rebuilt, vertex by vertex where the streams are the same
					// length: vrdiff <retail mst> <rebuilt mst> <out.txt> [world ...]. Per placement: mean retail and rebuilt
					// colour, RMS and mean of (rebuilt - retail) over the vertices, darker/brighter shares; then per mesh...
					// (The two files' VBs hold their vertices in different orders, so each colour is keyed by its vertex's position
					// and normal in that file's own mesh (-older <mst>: where retail lacks the mesh), colours averaged per key,
					// and keys both have are compared.)
					var IC = System.Globalization.CultureInfo.InvariantCulture;
					List<string> Rest = asArgs.Skip( 4 ).ToList();
					Mst Old = null;
					int nOld = Rest.IndexOf( "-older" );
					if( nOld >= 0 ) { Old = new Mst( Rest[nOld + 1] ); Rest.RemoveRange( nOld, 2 ); }
					// (-dump <csv>: every compared vertex in world space: world, mesh, placement's place, vertex place and normal, both colours)...
					StreamWriter Dump = null;
					int nDump = Rest.IndexOf( "-dump" );
					if( nDump >= 0 ) { Dump = new StreamWriter( Rest[nDump + 1] ); Rest.RemoveRange( nDump, 2 ); Dump.WriteLine( "world,mesh,px,py,pz,x,y,z,nx,ny,nz,aR,aG,aB,bR,bG,bB,aN,aSd,bN,bSd,rx,ry,rz,ux,uy,uz,fx,fy,fz" ); }
					// (a world as <world>=<copy>: retail's world against the rebuilt master's test copy of that name)...
					Dictionary<string, string> CopyOf = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
					foreach( string sW in Rest.Where( x => x.Contains( "=" ) ) ) CopyOf[sW.Split( '=' )[0]] = sW.Split( '=' )[1];
					HashSet<string> Want = new HashSet<string>( Rest.Select( x => x.Split( '=' )[0] ), StringComparer.OrdinalIgnoreCase );
					System.Text.StringBuilder Rep = new System.Text.StringBuilder();
					Dictionary<string, double[]> ByMesh = new Dictionary<string, double[]>( StringComparer.OrdinalIgnoreCase );	// placements, vertices, sum sq, sum d, darker
					Dictionary<string, XbMesh> MCache = new Dictionary<string, XbMesh>();
					Func<Mst, string, XbMesh> GetMesh = ( M, s ) => {
						if( M == null ) return null;
						string k = M.GetHashCode() + "|" + s.ToLowerInvariant();
						XbMesh m;
						if( !MCache.TryGetValue( k, out m ) ) { MstEntry me = M.Find( s + ".ape" ); try { m = me != null ? XbMesh.Read( M, me ) : null; } catch { m = null; } MCache[k] = m; }
						return m;
					};
					// key -> summed colour and count, from a placement's streams over its mesh's VBs...
					Func<XbMesh, XbShapeInit, Dictionary<string, double[]>> Keyed = ( m, s ) => {
						Dictionary<string, double[]> K = new Dictionary<string, double[]>();
						foreach( var cs in s.ColorStreams ) {
							if( cs.Key >= m.VBs.Count || m.VBs[cs.Key].VtxCount != cs.Value.Length ) return null;
							for( int i = 0; i < cs.Value.Length; i++ ) {
								XbMesh.Vertex v = m.GetVertex( cs.Key, i );
								string key = string.Format( IC, "{0:F2},{1:F2},{2:F2}|{3:F1},{4:F1},{5:F1}", v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z );
								double[] t;
								if( !K.TryGetValue( key, out t ) ) K[key] = t = new double[7];
								for( int c = 0; c < 3; c++ ) { double f = (cs.Value[i] >> (16 - 8 * c)) & 0xff; t[c] += f; t[4 + c] += f * f; }
								t[3]++;
							}
						}
						return K;
					};
					using( Mst R = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						foreach( MstEntry e in R.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
							MstEntry eb = B.Find( (CopyOf.ContainsKey( e.Base ) ? CopyOf[e.Base] : e.Base) + ".wld" );
							if( eb == null ) continue;
							List<XbShapeInit> Lr = XbWorld.Read( R, e ).Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && s.MeshName != null ).ToList();
							List<XbShapeInit> Lb = XbWorld.Read( B, eb ).Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && s.MeshName != null ).ToList();
							HashSet<XbShapeInit> Used = new HashSet<XbShapeInit>();
							foreach( XbShapeInit a in Lr.Where( s => s.ColorStreams.Count > 0 ) ) {
								XbShapeInit b = Lb.FirstOrDefault( s => !Used.Contains( s ) && s.MeshName.Equals( a.MeshName, StringComparison.OrdinalIgnoreCase ) &&
									Math.Abs( s.Mtx.Pos.X - a.Mtx.Pos.X ) < 0.01 && Math.Abs( s.Mtx.Pos.Y - a.Mtx.Pos.Y ) < 0.01 && Math.Abs( s.Mtx.Pos.Z - a.Mtx.Pos.Z ) < 0.01 );
								string sAt = string.Format( IC, "{0,-12} {1,-14} ({2:0.#}, {3:0.#}, {4:0.#})", e.Base, a.MeshName, a.Mtx.Pos.X, a.Mtx.Pos.Y, a.Mtx.Pos.Z );
								if( b == null ) { Rep.AppendLine( sAt + ": no rebuilt placement" ); continue; }
								Used.Add( b );
								if( b.ColorStreams.Count == 0 ) { Rep.AppendLine( sAt + ": rebuilt has no colours" ); continue; }
								XbMesh mR = GetMesh( R, a.MeshName ) ?? GetMesh( Old, a.MeshName ), mB = GetMesh( B, b.MeshName );
								Dictionary<string, double[]> Ka = mR != null ? Keyed( mR, a ) : null, Kb = mB != null ? Keyed( mB, b ) : null;
								if( Ka == null || Kb == null ) { Rep.AppendLine( sAt + ": " + (mR == null ? "no retail mesh" : Ka == null ? "retail streams don't fit its mesh" : mB == null ? "no rebuilt mesh" : "rebuilt streams don't fit its mesh") ); continue; }
								double n = 0, sq = 0, d = 0, dark = 0, bright = 0; double[] ma = new double[3], mb = new double[3];
								int nOnlyA = 0;
								foreach( var kv in Ka ) {
									double[] tb;
									if( !Kb.TryGetValue( kv.Key, out tb ) ) { nOnlyA++; continue; }
									double vd = 0;
									for( int c = 0; c < 3; c++ ) {
										double ca = kv.Value[c] / kv.Value[3], cb = tb[c] / tb[3];
										ma[c] += ca; mb[c] += cb; sq += (cb - ca) * (cb - ca) / 3.0; vd += (cb - ca) / 3.0;
									}
									d += vd; n++;
									if( Dump != null ) {
										string[] asK = kv.Key.Split( '|' );
										double[] p = asK[0].Split( ',' ).Select( x => double.Parse( x, IC ) ).ToArray(), q = asK[1].Split( ',' ).Select( x => double.Parse( x, IC ) ).ToArray();
										Mtx43 M = a.Mtx;
										Dump.WriteLine( string.Format( IC, "{0},{1},{2:0.#},{3:0.#},{4:0.#},{5:0.##},{6:0.##},{7:0.##},{8:0.##},{9:0.##},{10:0.##},{11:0},{12:0},{13:0},{14:0},{15:0},{16:0},{17},{18:0.#},{19},{20:0.#},{21:0.###},{22:0.###},{23:0.###},{24:0.###},{25:0.###},{26:0.###},{27:0.###},{28:0.###},{29:0.###}", e.Base, a.MeshName, M.Pos.X, M.Pos.Y, M.Pos.Z,
											M.Pos.X + M.Right.X * p[0] + M.Up.X * p[1] + M.Front.X * p[2], M.Pos.Y + M.Right.Y * p[0] + M.Up.Y * p[1] + M.Front.Y * p[2], M.Pos.Z + M.Right.Z * p[0] + M.Up.Z * p[1] + M.Front.Z * p[2],
											M.Right.X * q[0] + M.Up.X * q[1] + M.Front.X * q[2], M.Right.Y * q[0] + M.Up.Y * q[1] + M.Front.Y * q[2], M.Right.Z * q[0] + M.Up.Z * q[1] + M.Front.Z * q[2],
											kv.Value[0] / kv.Value[3], kv.Value[1] / kv.Value[3], kv.Value[2] / kv.Value[3], tb[0] / tb[3], tb[1] / tb[3], tb[2] / tb[3],
											kv.Value[3], Math.Sqrt( Math.Max( 0, Enumerable.Range( 0, 3 ).Sum( c => kv.Value[4 + c] / kv.Value[3] - (kv.Value[c] / kv.Value[3]) * (kv.Value[c] / kv.Value[3]) ) / 3 ) ),
											tb[3], Math.Sqrt( Math.Max( 0, Enumerable.Range( 0, 3 ).Sum( c => tb[4 + c] / tb[3] - (tb[c] / tb[3]) * (tb[c] / tb[3]) ) / 3 ) ),
											M.Right.X, M.Right.Y, M.Right.Z, M.Up.X, M.Up.Y, M.Up.Z, M.Front.X, M.Front.Y, M.Front.Z ) );
									}
									if( vd < -4 ) dark++; else if( vd > 4 ) bright++;
								}
								if( n == 0 ) { Rep.AppendLine( sAt + ": no vertex in common" ); continue; }
								Rep.AppendLine( string.Format( IC, "{0}: {1} verts ({12} unmatched), retail {2:0}/{3:0}/{4:0}, rebuilt {5:0}/{6:0}/{7:0}, RMS {8:0.0}, mean {9:+0.0;-0.0}, darker {10:0}% brighter {11:0}%",
									sAt, n, ma[0] / n, ma[1] / n, ma[2] / n, mb[0] / n, mb[1] / n, mb[2] / n, Math.Sqrt( sq / n ), d / n, 100 * dark / n, 100 * bright / n, nOnlyA ) );
								double[] t;
								if( !ByMesh.TryGetValue( a.MeshName, out t ) ) ByMesh[a.MeshName] = t = new double[6];
								t[0]++; t[1] += n; t[2] += sq; t[3] += d; t[4] += dark; t[5] += bright;
							}
						}
					}
					Rep.AppendLine();
					Rep.AppendLine( "== By mesh (placements compared, vertices, RMS, mean rebuilt - retail, darker / brighter by > 4)" );
					foreach( var kv in ByMesh.OrderByDescending( k => Math.Sqrt( k.Value[2] / k.Value[1] ) ) ) {
						double[] t = kv.Value;
						Rep.AppendLine( string.Format( IC, "{0,-14} {1,3} placements, {2,6} verts, RMS {3,5:0.0}, mean {4:+0.0;-0.0}, darker {5:0}% brighter {6:0}%", kv.Key, t[0], t[1], Math.Sqrt( t[2] / t[1] ), t[3] / t[1], 100 * t[4] / t[1], 100 * t[5] / t[1] ) );
					}
					File.WriteAllText( asArgs[3], Rep.ToString() );
					Console.WriteLine( "{0} meshes compared; report {1}", ByMesh.Count, asArgs[3] );
					if( Dump != null ) Dump.Close();
					if( Old != null ) Old.Dispose();
					return 0;
				}
				case "lmplaceaudit": {
					// The meshes placed in each world, as retail baked them against what we compile (Repair 1's door was 12x too
					// big): lmplaceaudit <retail mst> <rebuilt mst> <local folder> <report> [<older mst> ...]. For each placed mesh:
					// its VBs' vertex counts and bounding radius in retail, in the rebuilt file and in any older master file;
					// how many of retail's vertex positions the rebuilt mesh has (to 1e-3); the retail placements' baked colour
					// stream lengths (the mesh retail's bake had: vertex radiosity) against the rebuilt mesh's VBs; whether our
					// sources have the APE (pasm skips a static object without one); then each world's placements, retail
					// against rebuilt (by mesh and position): missing, extra, instance flags, colour streams, lightmaps...
					var IC = System.Globalization.CultureInfo.InvariantCulture;
					List<Mst> Older = asArgs.Skip( 5 ).Select( s => new Mst( s ) ).ToList();
					using( Mst R = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						string sApeDir = Path.Combine( asArgs[3], "APE" );
						HashSet<string> Local = new HashSet<string>( Directory.Exists( asArgs[3] ) ? Directory.GetFiles( asArgs[3], "*.ape", SearchOption.AllDirectories ).Select( f => Path.GetFileNameWithoutExtension( f ) ) : new string[0], StringComparer.OrdinalIgnoreCase );
						Dictionary<string, XbMesh> Cache = new Dictionary<string, XbMesh>( StringComparer.OrdinalIgnoreCase );
						Func<Mst, string, XbMesh> Get = ( M, s ) => {
							string k = M.GetHashCode() + "|" + s;
							XbMesh m;
							if( !Cache.TryGetValue( k, out m ) ) {
								MstEntry e = M.Find( s + ".ape" );
								try { m = e != null ? XbMesh.Read( M, e ) : null; } catch { m = null; }
								Cache[k] = m;
							}
							return m;
						};
						Func<XbMesh, string> Counts = m => m == null ? "-" : string.Join( "+", m.VBs.Select( v => v.VtxCount.ToString() ) );
						Func<XbMesh, HashSet<string>> Positions = m => {
							HashSet<string> P = new HashSet<string>();
							for( int v = 0; v < m.VBs.Count; v++ ) for( int i = 0; i < m.VBs[v].VtxCount; i++ ) {
								Vec3 p = m.GetVertex( v, i ).Pos;
								P.Add( string.Format( IC, "{0:F3},{1:F3},{2:F3}", p.X, p.Y, p.Z ) );
							}
							return P;
						};
						Func<XbShapeInit, string> GameMesh = s => {
							if( s.Data == null ) return null;
							foreach( var t in s.Data.Tables ) if( t.Key.Equals( "mesh", StringComparison.OrdinalIgnoreCase ) && t.Value.Count > 0 ) return t.Value[0].ToString();
							return null;
						};
						Func<XbShapeInit, string> Streams = s => s.ColorStreams.Count == 0 ? "-" : string.Join( "+", s.ColorStreams.Select( c => c.Value.Length.ToString() ) );
						System.Text.StringBuilder Rep = new System.Text.StringBuilder();
						List<string> Flags = new List<string>();

						// Every world's mesh placements, retail and rebuilt...
						var RW = new Dictionary<string, List<XbShapeInit>>( StringComparer.OrdinalIgnoreCase );
						var BW = new Dictionary<string, List<XbShapeInit>>( StringComparer.OrdinalIgnoreCase );
						foreach( MstEntry e in R.Entries.Where( x => x.Ext == "wld" ) ) {
							RW[e.Base] = XbWorld.Read( R, e ).Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) ).ToList();
							MstEntry eb = B.Find( e.Base + ".wld" );
							if( eb != null ) BW[e.Base] = XbWorld.Read( B, eb ).Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) ).ToList();
						}

						// 1. Each placed mesh...
						Rep.AppendLine( "== Placed meshes: mesh, worlds; VB vertex counts and bound radius in retail / rebuilt / older; retail positions found in rebuilt; retail's baked colour streams; local APE" );
						foreach( var g in RW.SelectMany( w => w.Value.Select( s => new { W = w.Key, S = s } ) ).GroupBy( x => x.S.MeshName, StringComparer.OrdinalIgnoreCase ).OrderBy( x => x.Key ) ) {
							string sMesh = g.Key;
							XbMesh mr = Get( R, sMesh ), mb = Get( B, sMesh );
							XbMesh mo = null; int nOld = -1;
							for( int k = 0; k < Older.Count && mo == null; k++ ) { mo = Get( Older[k], sMesh ); if( mo != null ) nOld = k; }
							XbMesh Ref = mr ?? mo;
							string sMatch = "-";
							double fRatio = 0;
							if( Ref != null && mb != null ) {
								HashSet<string> Pb = Positions( mb );
								HashSet<string> Pr = Positions( Ref );
								sMatch = string.Format( "{0}/{1}", Pr.Count( p => Pb.Contains( p ) ), Pr.Count );
								if( Ref.BoundSphere.Radius > 0 ) fRatio = mb.BoundSphere.Radius / Ref.BoundSphere.Radius;
							}
							var Baked = g.Where( x => x.S.ColorStreams.Count > 0 ).Select( x => Streams( x.S ) ).Distinct().ToList();
							string sBaked = Baked.Count == 0 ? "-" : string.Join( " / ", Baked );
							bool bLocal = Local.Contains( sMesh );
							var GameMeshes = g.Select( x => GameMesh( x.S ) ).Where( x => x != null && !x.Equals( sMesh, StringComparison.OrdinalIgnoreCase ) ).Distinct( StringComparer.OrdinalIgnoreCase ).ToList();
							List<string> Why = new List<string>();
							if( mr == null ) Why.Add( mo != null ? "not in retail (older file has it)" : "not in retail" );
							if( mb == null ) Why.Add( "not in rebuilt" );
							if( !bLocal ) Why.Add( "no local APE" );
							if( Ref != null && mb != null && Counts( Ref ) != Counts( mb ) ) Why.Add( "VB counts differ" );
							if( fRatio != 0 && Math.Abs( fRatio - 1 ) > 0.01 ) Why.Add( string.Format( IC, "radius x{0:0.###}", fRatio ) );
							if( Ref != null && mb != null && sMatch.Split( '/' )[0] != sMatch.Split( '/' )[1] ) Why.Add( "positions differ" );
							if( Baked.Count > 0 && mb != null && Baked.Any( b => b != Counts( mb ) ) ) Why.Add( "baked streams != rebuilt VBs" );
							if( GameMeshes.Count > 0 ) Why.Add( "game draws " + string.Join( ",", GameMeshes ) );
							string sLine = string.Format( IC, "{0,-14} {1,2} placed in {2}; retail {3} r{4:0.##}; rebuilt {5} r{6:0.##}; older {7}; positions {8}; baked {9}; local {10}{11}",
								sMesh, g.Count(), string.Join( ",", g.Select( x => x.W ).Distinct() ), Counts( mr ), mr != null ? mr.BoundSphere.Radius : 0, Counts( mb ), mb != null ? mb.BoundSphere.Radius : 0,
								mo != null ? Counts( mo ) + " (#" + nOld + ")" : "-", sMatch, sBaked, bLocal ? "yes" : "no", Why.Count > 0 ? "  <<< " + string.Join( "; ", Why ) : "" );
							Rep.AppendLine( sLine );
							if( Why.Count > 0 ) Flags.Add( sLine );
						}

						// 2. Each world's placements, retail against rebuilt...
						Rep.AppendLine();
						Rep.AppendLine( "== Placements, retail vs rebuilt (by mesh and position to 0.01): missing / extra / flags / colour streams / lightmaps" );
						foreach( string sW in RW.Keys.OrderBy( x => x ) ) {
							List<XbShapeInit> Lr = RW[sW], Lb;
							if( !BW.TryGetValue( sW, out Lb ) ) { Rep.AppendLine( sW + ": no rebuilt world" ); continue; }
							HashSet<XbShapeInit> Used = new HashSet<XbShapeInit>();
							int nSame = 0;
							List<string> Lines = new List<string>();
							foreach( XbShapeInit a in Lr ) {
								XbShapeInit b = Lb.FirstOrDefault( s => !Used.Contains( s ) && s.MeshName.Equals( a.MeshName, StringComparison.OrdinalIgnoreCase ) &&
									Math.Abs( s.Mtx.Pos.X - a.Mtx.Pos.X ) < 0.01 && Math.Abs( s.Mtx.Pos.Y - a.Mtx.Pos.Y ) < 0.01 && Math.Abs( s.Mtx.Pos.Z - a.Mtx.Pos.Z ) < 0.01 );
								string sAt = string.Format( IC, "{0} at ({1:0.##}, {2:0.##}, {3:0.##})", a.MeshName, a.Mtx.Pos.X, a.Mtx.Pos.Y, a.Mtx.Pos.Z );
								if( b == null ) { Lines.Add( "  missing in rebuilt: " + sAt + string.Format( " flags 0x{0:x}", a.MeshInstFlags ) ); continue; }
								Used.Add( b );
								List<string> D = new List<string>();
								if( a.MeshInstFlags != b.MeshInstFlags ) D.Add( string.Format( "flags 0x{0:x} -> 0x{1:x}", a.MeshInstFlags, b.MeshInstFlags ) );
								if( Streams( a ) != Streams( b ) ) D.Add( "colour streams " + Streams( a ) + " -> " + Streams( b ) );
								bool la = a.LightMaps.Any( x => !string.IsNullOrEmpty( x ) ), lb = b.LightMaps.Any( x => !string.IsNullOrEmpty( x ) );
								if( la != lb ) D.Add( "lightmaps " + (la ? "yes" : "no") + " -> " + (lb ? "yes" : "no") );
								if( D.Count == 0 ) nSame++; else Lines.Add( "  " + sAt + ": " + string.Join( "; ", D ) );
							}
							foreach( XbShapeInit b in Lb.Where( s => !Used.Contains( s ) ) ) Lines.Add( string.Format( IC, "  extra in rebuilt: {0} at ({1:0.##}, {2:0.##}, {3:0.##}) flags 0x{4:x}", b.MeshName, b.Mtx.Pos.X, b.Mtx.Pos.Y, b.Mtx.Pos.Z, b.MeshInstFlags ) );
							Rep.AppendLine( string.Format( "{0}: {1} placements, {2} the same, {3} differ", sW, Lr.Count, nSame, Lines.Count ) );
							foreach( string s in Lines ) Rep.AppendLine( s );
						}
						File.WriteAllText( asArgs[4], Rep.ToString() );
						Console.WriteLine( "{0} placed meshes flagged (of {1}); report {2}", Flags.Count, Rep.ToString().Split( '\n' ).Count( l => l.Contains( " placed in " ) ), asArgs[4] );
						foreach( string s in Flags ) Console.WriteLine( s );
					}
					foreach( Mst M in Older ) M.Dispose();
					return 0;
				}
				case "lmmasks": {
					// The transparency masks (Z masks) each world's meshes and placed meshes use, and whether pasm's lightmapper
					// would find each under <local>'s TGA\ (LightMapTex.cpp LoadFile's folders; TGA\Levels\* one level down),
					// with the other worlds using it.  lmmasks <mst> <local folder> [world ...]...
					string sTga = Path.Combine( asArgs[2], "TGA" );
					string[] asRel = { "", "Effects", "Layouts", "Levels", "Props", @"Props\MIL", "Robots", "texture anims", "Weapons" };
					List<string> Dirs = asRel.Select( r => Path.Combine( sTga, r ) ).ToList();
					if( Directory.Exists( Path.Combine( sTga, "Levels" ) ) ) {
						Dirs.AddRange( Directory.GetDirectories( Path.Combine( sTga, "Levels" ) ) );
					}
					Func<string, string> Where = sName => {
						foreach( string d in Dirs ) {
							if( File.Exists( Path.Combine( d, sName + ".tga" ) ) ) {
								return "found in TGA\\" + d.Substring( sTga.Length ).TrimStart( '\\' );
							}
						}
						string[] f = Directory.Exists( sTga ) ? Directory.GetFiles( sTga, sName + ".tga", SearchOption.AllDirectories ) : new string[0];
						return f.Length > 0 ? "not found (in TGA\\" + Path.GetDirectoryName( f[0] ).Substring( sTga.Length ).TrimStart( '\\' ) + ")" : "not found (nowhere)";
					};
					HashSet<string> WantedW = new HashSet<string>( asArgs.Skip( 3 ), StringComparer.OrdinalIgnoreCase );
					using( Mst Master = new Mst( asArgs[1] ) ) {
						Dictionary<string, XbMesh> MeshCache = new Dictionary<string, XbMesh>( StringComparer.OrdinalIgnoreCase );
						Dictionary<string, SortedSet<string>> ByWorld = new Dictionary<string, SortedSet<string>>( StringComparer.OrdinalIgnoreCase );
						Dictionary<string, SortedSet<string>> ByMask = new Dictionary<string, SortedSet<string>>( StringComparer.OrdinalIgnoreCase );
						foreach( MstEntry e in Master.Entries.Where( x => x.Ext == "wld" ) ) {
							XbWorld w = XbWorld.Read( Master, e );
							SortedSet<string> Masks = new SortedSet<string>( StringComparer.OrdinalIgnoreCase );
							Action<XbMesh> Add = m => {
								foreach( XbMaterial x in m.Materials ) {
									if( x.ZMask != null && !string.IsNullOrEmpty( x.ZMask.Name ) ) {
										Masks.Add( x.ZMask.Name );
									}
								}
							};
							foreach( XbMesh m in w.Meshes ) {
								Add( m );
							}
							foreach( string sMesh in w.Shapes.Where( s => s.MeshName != null ).Select( s => s.MeshName ).Distinct( StringComparer.OrdinalIgnoreCase ) ) {
								XbMesh m;
								if( !MeshCache.TryGetValue( sMesh, out m ) ) {
									MstEntry a = Master.Find( sMesh + ".ape" );
									MeshCache[sMesh] = m = a != null ? XbMesh.Read( Master, a ) : null;
								}
								if( m != null ) {
									Add( m );
								}
							}
							ByWorld[e.Base] = Masks;
							foreach( string s in Masks ) {
								SortedSet<string> W;
								if( !ByMask.TryGetValue( s, out W ) ) {
									ByMask[s] = W = new SortedSet<string>( StringComparer.OrdinalIgnoreCase );
								}
								W.Add( e.Base );
							}
						}
						foreach( var kv in ByWorld.Where( k => WantedW.Count == 0 || WantedW.Contains( k.Key ) ) ) {
							Console.WriteLine( "{0}: {1} masks", kv.Key, kv.Value.Count );
							foreach( string s in kv.Value ) {
								Console.WriteLine( "  {0,-16} {1}; also {2}", s, Where( s ), string.Join( " ", ByMask[s].Where( x => !x.Equals( kv.Key, StringComparison.OrdinalIgnoreCase ) ) ) );
							}
						}
					}
					return 0;
				}
				case "placements": {
					// Where a mesh is placed in a master file's worlds: each placement's instance flags (0x40 lightmapped,
					// 0x80 vertex radiosity) and colour streams (VB, colours, how many not black).  placements <mst> <mesh>...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						MstEntry Ape = Master.Find( asArgs[2] + ".ape" );
						Console.WriteLine( "{0}: master entry flags 0x{1:x}", asArgs[2], Ape != null ? Ape.Flags : 0 );
						foreach( MstEntry e in Master.Entries.Where( x => x.Ext == "wld" ) ) {
							XbWorld w = XbWorld.Read( Master, e );
							foreach( XbShapeInit s in w.Shapes.Where( x => x.MeshName != null && x.MeshName.Equals( asArgs[2], StringComparison.OrdinalIgnoreCase ) ) ) {
								Console.WriteLine( "  {0}: flags 0x{1:x}, colour streams {2}", e.Base, s.MeshInstFlags,
									string.Join( " ", s.ColorStreams.Select( cs => string.Format( "VB {0}: {1} ({2} not black)", cs.Key, cs.Value.Length, cs.Value.Count( c => (c & 0xffffff) != 0 ) ) ) ) );
							}
						}
					}
					return 0;
				}
				case "masklist": {
					// The textures a master's compiled materials use as transparency masks (what textures' clear-texel rule
					// looks at): masklist <mst>, one a line...
					using( Mst M = new Mst( asArgs[1] ) ) {
						foreach( string s in _MaskTextures( M ).OrderBy( x => x, StringComparer.OrdinalIgnoreCase ) ) Console.WriteLine( s );
					}
					return 0;
				}
				case "aperetex": {
					// An APE's materials pointed at another texture name: aperetex <in .ape> <out .ape> <old> <new>, every layer slot
					// that names <old> (case ignored). Used to give one placed mesh its own copy of a mask texture kept where pasm's
					// lightmapper doesn't search (TGA\root), so that mesh lets light through while every other user still blocks...
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					int nSet = 0;
					foreach( ApeSegment s in f.Segments ) foreach( ApeMaterial m in s.Materials ) foreach( ApeLayer l in m.Layers ) {
						for( int i = 0; i < l.Texnames.Length; i++ ) {
							if( l.Texnames[i] != null && string.Equals( l.Texnames[i], asArgs[3], StringComparison.OrdinalIgnoreCase ) ) { l.Texnames[i] = asArgs[4]; nSet++; }
						}
					}
					File.WriteAllBytes( asArgs[2], f.Write() );
					Console.WriteLine( "{0}: {1} texture slots {2} -> {3}", Path.GetFileName( asArgs[2] ), nSet, asArgs[3], asArgs[4] );
					return 0;
				}
				case "objlist": {
					// The placed objects a world's lightmap data numbers objNNN (static mesh shapes, as LightData's ShapeIdx):
					// objlist <mst> <world>... -> "<world> objNNN <mesh> <instance flags>" a line...
					using( Mst M = new Mst( asArgs[1] ) ) {
						foreach( string sWorld in asArgs.Skip( 2 ) ) {
							XbWorld w = XbWorld.Read( M, M.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, sWorld, StringComparison.OrdinalIgnoreCase ) ) );
							int n = 0;
							foreach( XbShapeInit s in w.Shapes ) {
								if( s.Type != XbWorld.SHAPE_MESH || string.IsNullOrEmpty( s.MeshName ) || (s.MeshInstFlags & 0x8) == 0 ) continue;
								Console.WriteLine( "{0} obj{1:000} {2} 0x{3:X} {4:0.##} {5:0.##} {6:0.##}", sWorld, n++, s.MeshName, s.MeshInstFlags, s.Mtx.Pos.X, s.Mtx.Pos.Y, s.Mtx.Pos.Z );
							}
						}
					}
					return 0;
				}
				case "dxtraw": {
					// dxtraw <mst> <name.tga> <out>: a texture entry's bytes as the master stores them (to read pasm's DXT3 blocks)
					using( Mst A = new Mst( asArgs[1] ) ) { MstEntry e = A.Find( asArgs[2] ); System.IO.File.WriteAllBytes( asArgs[3], A.Read( e ) ); }
					return 0;
				}
				case "lmcompare": {
					// Two master files' lightmapping of the same worlds, triangle by triangle: each lightmapped triangle of the
					// first found in the second by its corner positions, both lightmaps sampled (bilinear) at four points of
					// it through each one's own lightmap UVs, so the packing and lumel size needn't match.  Per world: mean
					// and RMS difference per channel (0-255), the mean of second minus first, the ratio of the means, and how
					// many samples are off by more than 4, 16, 64.  lmcompare <a> <b> [world...]...
					using( Mst A = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						// -dump <file>: every sample: world, the triangle's unit normal (from its winding) and position, both colours...
						int nDump = Array.IndexOf( asArgs, "-dump" );
						StreamWriter Dump = nDump > 0 && nDump + 1 < asArgs.Length ? new StreamWriter( asArgs[nDump + 1] ) : null;
						if( Dump != null ) { Dump.WriteLine( "world,nx,ny,nz,px,py,pz,aR,aG,aB,bR,bG,bB" ); }
						// -export <folder>: each world's matched triangles and both lightmaps, <world>.lmv, for a 3D viewer...
						int nExport = Array.IndexOf( asArgs, "-export" );
						string sExport = nExport > 0 && nExport + 1 < asArgs.Length ? asArgs[nExport + 1] : null;
						if( sExport != null ) { Directory.CreateDirectory( sExport ); }
						HashSet<string> Only = new HashSet<string>( asArgs.Skip( 3 ).Where( ( s, k ) => s != "-dump" && s != "-export" && (nDump < 0 || k + 3 != nDump + 1) && (nExport < 0 || k + 3 != nExport + 1) ), StringComparer.OrdinalIgnoreCase );
						Dictionary<string, MstEntry> ByName = B.Entries.Where( e => e.Ext == "wld" ).ToDictionary( e => e.Name, StringComparer.OrdinalIgnoreCase );
						// retail=rebuilt pairs: compare those (a test bake under another name), and only those...
						var Pairs = Only.Where( s => s.Contains( "=" ) ).Select( s => s.Split( '=' ) ).ToList();
						foreach( string[] p in Pairs ) {
							Only.Remove( p[0] + "=" + p[1] );
						}
						var Jobs = Pairs.Count > 0
							? Pairs.Select( p => Tuple.Create( A.Find( p[0] + ".wld" ), B.Find( p[1] + ".wld" ), p[0] + "=" + p[1] ) ).Where( t => t.Item1 != null && t.Item2 != null ).ToList()
							: A.Entries.Where( e => e.Ext == "wld" && ByName.ContainsKey( e.Name ) && (Only.Count == 0 || Only.Contains( e.Base )) ).Select( e => Tuple.Create( e, ByName[e.Name], e.Base ) ).ToList();
						var IC = System.Globalization.CultureInfo.InvariantCulture;
						foreach( var Job in Jobs ) {
							MstEntry a = Job.Item1;
							string sLabel = Job.Item3;
							XbWorld wa = XbWorld.Read( A, a ), wb = XbWorld.Read( B, Job.Item2 );
							Dictionary<string, XbTex> CacheA = new Dictionary<string, XbTex>( StringComparer.OrdinalIgnoreCase ), CacheB = new Dictionary<string, XbTex>( StringComparer.OrdinalIgnoreCase );
							Func<Mst, Dictionary<string, XbTex>, string, XbTex> Tex = ( m, c, s ) => {
								XbTex t;
								if( c.TryGetValue( s, out t ) ) return t;
								MstEntry e = m.Find( s + ".tga" );
								c[s] = t = e == null ? null : XbTex.Decode( m.Read( e ) );
								return t;
							};
							// Every lightmapped triangle: its corners' positions (key), lightmap UVs and lightmap...
							Func<XbWorld, Mst, Dictionary<string, XbTex>, Dictionary<string, Tuple<XbTex, double[], double[]>>> Lit = ( w, m, c ) => {
								Dictionary<string, Tuple<XbTex, double[], double[]>> D = new Dictionary<string, Tuple<XbTex, double[], double[]>>();
								foreach( XbMesh Mesh in w.Meshes ) {
									foreach( XbMaterial Mtl in Mesh.Materials ) {
										if( Mtl.LightMaps.Count == 0 || Mtl.LightMaps[0].Tex == null ) continue;
										XbTex T = Tex( m, c, Mtl.LightMaps[0].Tex.Name );
										if( T == null ) continue;
										foreach( XbCluster Cl in Mtl.Clusters ) {
											XbVB VB = Mesh.VBs[Cl.VB];
											if( VB.LMTCCount == 0 ) continue;
											int nSet = Math.Max( 0, Math.Min( VB.LMTCCount - 1, (int)Mtl.LightMaps[0].STIndex - VB.TCCount ) );
											foreach( int[] t in Mesh.Triangles( Cl ) ) {
												XbMesh.Vertex[] v = t.Select( i => Mesh.GetVertex( Cl.VB, i ) ).ToArray();
												string[] k = v.Select( x => string.Format( IC, "{0:F2},{1:F2},{2:F2}", x.Pos.X, x.Pos.Y, x.Pos.Z ) ).ToArray();
												// (corners sorted by key, their UVs with them)
												int[] o = Enumerable.Range( 0, 3 ).OrderBy( j => k[j], StringComparer.Ordinal ).ToArray();
												string sKey = k[o[0]] + "|" + k[o[1]] + "|" + k[o[2]] + LightRefine.Side( o );
												double[] uv = o.SelectMany( j => new double[] { v[j].LMU[nSet], v[j].LMV[nSet] } ).ToArray();
												// (the unit normal from the winding, then the corners in key order)
												double ax = v[1].Pos.X - v[0].Pos.X, ay = v[1].Pos.Y - v[0].Pos.Y, az = v[1].Pos.Z - v[0].Pos.Z, bx = v[2].Pos.X - v[0].Pos.X, by = v[2].Pos.Y - v[0].Pos.Y, bz = v[2].Pos.Z - v[0].Pos.Z;
												double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, nl = Math.Sqrt( nx * nx + ny * ny + nz * nz ) + 1e-30;
												double[] geo = new double[] { nx / nl, ny / nl, nz / nl }.Concat( o.SelectMany( j => new double[] { v[j].Pos.X, v[j].Pos.Y, v[j].Pos.Z } ) ).ToArray();
												if( !D.ContainsKey( sKey ) ) D[sKey] = Tuple.Create( T, uv, geo );
											}
										}
									}
								}
								return D;
							};
							Dictionary<string, Tuple<XbTex, double[], double[]>> La = Lit( wa, A, CacheA ), Lb = Lit( wb, B, CacheB );
							if( sExport != null ) {
								_LMExport( Path.Combine( sExport, sLabel.Replace( '=', '_' ) + ".lmv" ), La, Lb );
							}
							Func<XbTex, double, double, double[]> Sample = ( T, u, v ) => {
								double x = u * T.Width - 0.5, y = v * T.Height - 0.5;
								int x0 = (int)Math.Floor( x ), y0 = (int)Math.Floor( y );
								double fx = x - x0, fy = y - y0;
								double[] r = new double[3];
								for( int dy = 0; dy < 2; dy++ ) for( int dx = 0; dx < 2; dx++ ) {
									int px = Math.Max( 0, Math.Min( T.Width - 1, x0 + dx ) ), py = Math.Max( 0, Math.Min( T.Height - 1, y0 + dy ) );
									uint n = T.ARGB[py * T.Width + px];
									double w = (dx == 0 ? 1 - fx : fx) * (dy == 0 ? 1 - fy : fy);
									r[0] += w * ((n >> 16) & 0xff); r[1] += w * ((n >> 8) & 0xff); r[2] += w * (n & 0xff);
								}
								return r;
							};
							double[][] Bary = { new[] { 1 / 3.0, 1 / 3.0, 1 / 3.0 }, new[] { 2 / 3.0, 1 / 6.0, 1 / 6.0 }, new[] { 1 / 6.0, 2 / 3.0, 1 / 6.0 }, new[] { 1 / 6.0, 1 / 6.0, 2 / 3.0 } };
							// -charts: each matched triangle's lightmap chart in both, in texels: the same shape (corner-to-corner vectors
							// within 0.05 texel) and the same grid phase (its first corner's fraction of a texel within 0.05), the same shape
							// on a shifted grid, or another shape (projection, scale or mirroring); per kind the triangles and the samples'
							// RMS (mean of R/G/B), so it shows whether the noise against the other is the charts'...
							bool bCharts = Array.IndexOf( asArgs, "-charts" ) > 0;
							// -pieces <source .wld>: matched triangles whose three corners are a triangle of that source (whole) or not
							// (pieces pasm cut, or anything else), with the samples' RMS each, to see where the noise sits...
							int nPiecesArg = Array.IndexOf( asArgs, "-pieces" );
							HashSet<string> SrcWhole = null;
							long[] anPieceN = new long[2], anPieceS = new long[2]; double[] afPieceSq = new double[2];
							if( nPiecesArg > 0 ) {
								SrcWhole = new HashSet<string>();
								ApeFile Src = ApeFile.Read( File.ReadAllBytes( asArgs[nPiecesArg + 1] ) );
								foreach( ApeSegment s in Src.Segments ) foreach( ApeMaterial m in s.Materials ) for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
									string[] k = Enumerable.Range( 0, 3 ).Select( c => { var p = s.Verts[(int)s.Indices[(int)i + c]].Pos; return string.Format( IC, "{0:F2},{1:F2},{2:F2}", p.X, p.Y, p.Z ); } ).OrderBy( x => x, StringComparer.Ordinal ).ToArray();
									SrcWhole.Add( k[0] + "|" + k[1] + "|" + k[2] );
								}
							}
							long[] anChartN = new long[3]; double[] afChartSq = new double[3]; long[] anChartS = new long[3];
							long nTris = 0, nSamples = 0, nOver4 = 0, nOver16 = 0, nOver64 = 0;
							// (by the first's brightness, max of R, G, B: 0-7, 8-31, 32-63, 64-127, 128+: count, mean of second - first, mean of first)
							int[] anBinTop = { 8, 32, 64, 128, 256 };
							long[] anBinN = new long[5];
							double[] afBinDiff = new double[5], afBinA = new double[5];
							double[] SumAbs = new double[3], SumSq = new double[3], SumSigned = new double[3], SumA = new double[3], SumB = new double[3];
							foreach( var kv in La ) {
								Tuple<XbTex, double[], double[]> tb;
								if( !Lb.TryGetValue( kv.Key, out tb ) ) continue;
								nTris++;
								int nKind = 0;
								if( bCharts ) {
									double[] pa = kv.Value.Item2, pb = tb.Item2;
									double Wa = kv.Value.Item1.Width, Ha = kv.Value.Item1.Height, Wb = tb.Item1.Width, Hb = tb.Item1.Height;
									bool bShape = true;
									for( int j = 1; j < 3 && bShape; j++ ) {
										double dua = (pa[2 * j] - pa[0]) * Wa, dva = (pa[2 * j + 1] - pa[1]) * Ha, dub = (pb[2 * j] - pb[0]) * Wb, dvb = (pb[2 * j + 1] - pb[1]) * Hb;
										if( Math.Abs( dua - dub ) > 0.05 || Math.Abs( dva - dvb ) > 0.05 ) bShape = false;
									}
									Func<double, double> Frac = x => { double f = x - Math.Floor( x ); return f > 0.5 ? f - 1 : f; };
									double fpu = Frac( pa[0] * Wa - pb[0] * Wb ), fpv = Frac( pa[1] * Ha - pb[1] * Hb );
									nKind = !bShape ? 2 : (Math.Abs( fpu ) < 0.05 && Math.Abs( fpv ) < 0.05 ? 0 : 1);
									anChartN[nKind]++;
								}
								int nPiece = 0;
								if( SrcWhole != null ) {
									string[] kk = kv.Key.Split( '|' );	// (three corners, then the winding's side)...
									nPiece = SrcWhole.Contains( string.Join( "|", kk.Take( 3 ) ) ) ? 0 : 1;
									anPieceN[nPiece]++;
								}
								foreach( double[] w in Bary ) {
									double[] ua = kv.Value.Item2, ub = tb.Item2;
									double[] ca = Sample( kv.Value.Item1, w[0] * ua[0] + w[1] * ua[2] + w[2] * ua[4], w[0] * ua[1] + w[1] * ua[3] + w[2] * ua[5] );
									double[] cb = Sample( tb.Item1, w[0] * ub[0] + w[1] * ub[2] + w[2] * ub[4], w[0] * ub[1] + w[1] * ub[3] + w[2] * ub[5] );
									if( Dump != null ) {
										double[] g = kv.Value.Item3;
										Dump.WriteLine( string.Format( IC, "{0},{1:0.###},{2:0.###},{3:0.###},{4:0.##},{5:0.##},{6:0.##},{7:0.#},{8:0.#},{9:0.#},{10:0.#},{11:0.#},{12:0.#}", sLabel, g[0], g[1], g[2],
											w[0] * g[3] + w[1] * g[6] + w[2] * g[9], w[0] * g[4] + w[1] * g[7] + w[2] * g[10], w[0] * g[5] + w[1] * g[8] + w[2] * g[11], ca[0], ca[1], ca[2], cb[0], cb[1], cb[2] ) );
									}
									double fMax = 0;
									for( int ch = 0; ch < 3; ch++ ) {
										double d = cb[ch] - ca[ch];
										SumAbs[ch] += Math.Abs( d ); SumSq[ch] += d * d; SumSigned[ch] += d; SumA[ch] += ca[ch]; SumB[ch] += cb[ch];
										fMax = Math.Max( fMax, Math.Abs( d ) );
									}
									nSamples++;
									if( bCharts ) { for( int ch = 0; ch < 3; ch++ ) afChartSq[nKind] += (cb[ch] - ca[ch]) * (cb[ch] - ca[ch]) / 3; anChartS[nKind]++; }
									if( SrcWhole != null ) { for( int ch = 0; ch < 3; ch++ ) afPieceSq[nPiece] += (cb[ch] - ca[ch]) * (cb[ch] - ca[ch]) / 3; anPieceS[nPiece]++; }
									double fBright = Math.Max( ca[0], Math.Max( ca[1], ca[2] ) ), fDiff = (cb[0] + cb[1] + cb[2] - ca[0] - ca[1] - ca[2]) / 3;
									int nBin = 0;
									while( nBin < 4 && fBright >= anBinTop[nBin] ) nBin++;
									anBinN[nBin]++; afBinDiff[nBin] += fDiff; afBinA[nBin] += (ca[0] + ca[1] + ca[2]) / 3;
									if( fMax > 4 ) nOver4++;
									if( fMax > 16 ) nOver16++;
									if( fMax > 64 ) nOver64++;
								}
							}
							Console.WriteLine( "{0}: {1} lightmapped triangles in the first, {2} in the second, {3} in both ({4} samples)", sLabel, La.Count, Lb.Count, nTris, nSamples );
							if( nSamples == 0 ) continue;
							if( bCharts ) {
								string[] Kinds = { "same chart and grid", "same shape, grid shifted", "another shape" };
								for( int k = 0; k < 3; k++ ) Console.WriteLine( "  charts: {0,-26} {1,7} triangles ({2,5:0.0}%), RMS {3:0.0}", Kinds[k], anChartN[k], 100.0 * anChartN[k] / nTris, anChartS[k] > 0 ? Math.Sqrt( afChartSq[k] / anChartS[k] ) : 0 );
							}
							if( SrcWhole != null ) {
								string[] Kinds = { "a source triangle whole", "not (pieces, or other)" };
								for( int k = 0; k < 2; k++ ) Console.WriteLine( "  pieces: {0,-26} {1,7} triangles ({2,5:0.0}%), RMS {3:0.0}", Kinds[k], anPieceN[k], 100.0 * anPieceN[k] / nTris, anPieceS[k] > 0 ? Math.Sqrt( afPieceSq[k] / anPieceS[k] ) : 0 );
							}
							string[] Ch = { "R", "G", "B" };
							for( int ch = 0; ch < 3; ch++ ) {
								Console.WriteLine( "  {0}: mean |diff| {1:0.0}, RMS {2:0.0}, mean second - first {3:+0.0;-0.0}, means {4:0.0} -> {5:0.0} (ratio {6:0.000})", Ch[ch],
									SumAbs[ch] / nSamples, Math.Sqrt( SumSq[ch] / nSamples ), SumSigned[ch] / nSamples, SumA[ch] / nSamples, SumB[ch] / nSamples, SumA[ch] > 0 ? SumB[ch] / SumA[ch] : 0 );
							}
							Console.WriteLine( "  samples off by more than 4: {0:0.0}%, 16: {1:0.0}%, 64: {2:0.0}%", 100.0 * nOver4 / nSamples, 100.0 * nOver16 / nSamples, 100.0 * nOver64 / nSamples );
							string[] asBin = { "0-7", "8-31", "32-63", "64-127", "128+" };
							for( int k = 0; k < 5; k++ ) {
								if( anBinN[k] == 0 ) continue;
								Console.WriteLine( "  first's brightness {0,-6}: {1,5:0.0}% of samples, first {2,5:0.0}, second - first {3:+0.0;-0.0}", asBin[k], 100.0 * anBinN[k] / nSamples, afBinA[k] / anBinN[k], afBinDiff[k] / anBinN[k] );
							}
						}
						if( Dump != null ) { Dump.Close(); }
					}
					return 0;
				}
				case "funccheck": {
					// What changes how a mesh behaves, compared between two master files, mesh by mesh: LOD switch distances,
					// bones (names, parents, bind matrices), skin weights (each vertex's weights by bone name, through its
					// segment's palette), collision (each tree's segment, masks, kDOP types and root bounds; every collision
					// triangle's corners, mask, surface/reaction and normal).  With an APE folder, also whether the materials
					// the first file lightmapped are the ones those APEs leave open to the lightmapper.
					// funccheck <a> <b> [ape folder|-] [report]...
					using( Mst A = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						string sApeDir = asArgs.Length > 3 && asArgs[3] != "-" ? asArgs[3] : null;
						Dictionary<string, MstEntry> ByName = B.Entries.Where( e => e.Ext == "ape" ).ToDictionary( e => e.Name, StringComparer.OrdinalIgnoreCase );
						var IC = System.Globalization.CultureInfo.InvariantCulture;
						Func<float, float, double, bool> Near = ( x, y, t ) => Math.Abs( x - y ) <= t * Math.Max( 1.0, Math.Abs( x ) );
						Func<Mtx43, Mtx43, bool> MtxNear = ( m, n ) => {
							float[] p = { m.Right.X, m.Right.Y, m.Right.Z, m.Up.X, m.Up.Y, m.Up.Z, m.Front.X, m.Front.Y, m.Front.Z, m.Pos.X, m.Pos.Y, m.Pos.Z };
							float[] q = { n.Right.X, n.Right.Y, n.Right.Z, n.Up.X, n.Up.Y, n.Up.Z, n.Front.X, n.Front.Y, n.Front.Z, n.Pos.X, n.Pos.Y, n.Pos.Z };
							for( int i = 0; i < 12; i++ ) if( !Near( p[i], q[i], 1e-5 ) ) return false;
							return true;
						};
						// Multisets of strings: how many of a are missing from b plus the reverse...
						Func<IEnumerable<string>, IEnumerable<string>, int> Off = ( xa, xb ) => {
							Dictionary<string, int> D = new Dictionary<string, int>();
							foreach( string s in xa ) { int n; D[s] = (D.TryGetValue( s, out n ) ? n : 0) + 1; }
							int nOff = 0;
							foreach( string s in xb ) { int n; if( D.TryGetValue( s, out n ) && n > 0 ) D[s] = n - 1; else nOff++; }
							return nOff + D.Values.Sum();
						};
						// Each skinned vertex: position, then its weights by bone name (the last implied: 1 - the rest)...
						Func<XbMesh, List<string>> Weights = m => {
							List<string> L = new List<string>();
							HashSet<long> Done = new HashSet<long>();
							foreach( XbMaterial x in m.Materials ) {
								foreach( XbCluster c in x.Clusters ) {
									XbSeg Seg = m.Segs[c.Seg];
									if( m.VBs[c.VB].WeightCount == 0 || Seg.BoneMtxCount < 2 ) continue;
									foreach( int[] t in m.Triangles( c ) ) {
										foreach( int i in t ) {
											if( !Done.Add( ((long)c.VB << 32) | (uint)i ) ) continue;
											XbMesh.Vertex v = m.GetVertex( c.VB, i );
											SortedDictionary<string, double> W = new SortedDictionary<string, double>( StringComparer.Ordinal );
											double fSum = 0;
											for( int k = 0; k < Seg.BoneMtxCount; k++ ) {
												double w = k < v.Weights.Length ? v.Weights[k] : 1.0 - fSum;
												if( k < v.Weights.Length ) fSum += w;
												int nBone = Seg.BoneMtxIndex[k];
												string sBone = nBone < m.Bones.Count ? m.Bones[nBone].Name : "#" + nBone;
												double d;
												W[sBone] = (W.TryGetValue( sBone, out d ) ? d : 0) + w;
											}
											L.Add( string.Format( IC, "{0:F3},{1:F3},{2:F3}|", v.Pos.X, v.Pos.Y, v.Pos.Z ) + string.Join( ";", W.Where( kv => Math.Abs( kv.Value ) > 0.0005 ).Select( kv => string.Format( IC, "{0}={1:F3}", kv.Key, kv.Value ) ) ) );
										}
									}
								}
							}
							return L;
						};
						Func<XbMesh, XbCollTri, string> CollKey = ( m, t ) => {
							string[] c = t.Idx.Select( i => { Vec3 p = m.GetVertex( t.VB, i ).Pos; return string.Format( IC, "{0:F3},{1:F3},{2:F3}", p.X, p.Y, p.Z ); } ).OrderBy( s => s, StringComparer.Ordinal ).ToArray();
							return string.Format( IC, "{0}|{1}|{2}|{3:x}|{4:x}|{5:F2},{6:F2},{7:F2}", t.Seg, c[0], c[1] + "|" + c[2], t.Mask, t.Type, t.Normal.X, t.Normal.Y, t.Normal.Z );
						};
						Func<XbMesh, XbCollTree, float[]> TreeBounds = ( m, t ) => Enumerable.Range( 0, 12 ).Select( k => Bin.F32( m.Data, t.Offset + 20 + k * 4 ) ).ToArray();
						int nMeshes = 0;
						HashSet<string> EmissiveRuleWouldClose = new HashSet<string>();
						string[] asKinds = { "LOD distances", "bones", "skin weights", "collision trees", "collision triangles", "lightmapped materials", "drawn winding" };
						int[] anSame = new int[asKinds.Length], anChecked = new int[asKinds.Length];
						List<string> Lines = new List<string>();
						foreach( MstEntry a in A.Entries.Where( e => e.Ext == "ape" && ByName.ContainsKey( e.Name ) ).OrderBy( e => e.Name ) ) {
							XbMesh ma = XbMesh.Read( A, a ), mb = XbMesh.Read( B, ByName[a.Name] );
							nMeshes++;
							List<string> Why = new List<string>();
							Action<int, bool, string> Note = ( k, bSame, s ) => { anChecked[k]++; if( bSame ) anSame[k]++; else Why.Add( asKinds[k] + ": " + s ); };
							// LOD distances...
							{
								bool bSame = ma.LODCount == mb.LODCount;
								string s = "";
								for( int i = 0; bSame && i < ma.LODCount; i++ ) {
									if( !Near( ma.LODDistance[i], mb.LODDistance[i], 1e-4 ) ) { bSame = false; s = string.Format( IC, "LOD {0} {1:G6} -> {2:G6}", i, ma.LODDistance[i], mb.LODDistance[i] ); }
								}
								if( ma.LODCount != mb.LODCount ) s = ma.LODCount + " LODs -> " + mb.LODCount;
								if( ma.LODCount > 1 || mb.LODCount > 1 ) Note( 0, bSame, s );
							}
							// Bones...
							if( ma.Bones.Count > 0 || mb.Bones.Count > 0 ) {
								string s = "";
								bool bSame = ma.Bones.Count == mb.Bones.Count;
								if( !bSame ) s = ma.Bones.Count + " bones -> " + mb.Bones.Count;
								for( int i = 0; bSame && i < ma.Bones.Count; i++ ) {
									XbBone x = ma.Bones[i], y = mb.Bones[i];
									if( !x.Name.Equals( y.Name, StringComparison.OrdinalIgnoreCase ) || x.Parent != y.Parent ) { bSame = false; s = "bone " + i + " " + x.Name + " -> " + y.Name; }
									else if( !MtxNear( x.BoneToModel, y.BoneToModel ) ) { bSame = false; s = "bone " + x.Name + " matrix"; }
								}
								Note( 1, bSame, s );
							}
							// Skin weights...
							{
								List<string> wa = Weights( ma ), wb = Weights( mb );
								if( wa.Count > 0 || wb.Count > 0 ) {
									int n = Off( wa, wb );
									Note( 2, n == 0, n + " of " + wa.Count + " skinned vertices" );
								}
							}
							// Collision trees and triangles...
							if( ma.CollTrees.Count > 0 || mb.CollTrees.Count > 0 ) {
								string s = "";
								bool bSame = ma.CollTrees.Count == mb.CollTrees.Count;
								if( !bSame ) s = ma.CollTrees.Count + " trees -> " + mb.CollTrees.Count;
								for( int i = 0; bSame && i < ma.CollTrees.Count; i++ ) {
									XbCollTree x = ma.CollTrees[i], y = mb.CollTrees[i];
									if( x.Seg != y.Seg || x.MasterMask != y.MasterMask || x.Flags != y.Flags || x.FracBits != y.FracBits
										|| ma.Data[x.Offset + 5] != mb.Data[y.Offset + 5] || ma.Data[x.Offset + 14] != mb.Data[y.Offset + 14] || ma.Data[x.Offset + 15] != mb.Data[y.Offset + 15] ) {
										bSame = false;
										s = string.Format( "tree {0}: seg {1}/{2} mask {3:x}/{4:x} flags {5}/{6} root verts {7}/{8}", i, x.Seg, y.Seg, x.MasterMask, y.MasterMask, x.Flags, y.Flags, ma.Data[x.Offset + 15], mb.Data[y.Offset + 15] );
									} else {
										float[] ba = TreeBounds( ma, x ), bb = TreeBounds( mb, y );
										for( int k = 0; k < ba.Length; k++ ) {
											if( !Near( ba[k], bb[k], 1e-3 ) ) { bSame = false; s = string.Format( IC, "tree {0} bounds [{1}] {2:G6} -> {3:G6}", i, k, ba[k], bb[k] ); break; }
										}
									}
								}
								Note( 3, bSame, s );
								int n = Off( ma.CollTris.Select( t => CollKey( ma, t ) ), mb.CollTris.Select( t => CollKey( mb, t ) ) );
								Note( 4, n == 0, n + " of " + ma.CollTris.Count + " triangles" );
								if( n > 0 && Environment.GetEnvironmentVariable( "UNPASM_FUNCDIAG" ) != null ) {
									List<string> Ka = ma.CollTris.Select( t => CollKey( ma, t ) ).ToList(), Kb = mb.CollTris.Select( t => CollKey( mb, t ) ).ToList();
									List<string> OnlyA = Ka.ToList(), OnlyB = new List<string>();
									foreach( string k in Kb ) if( !OnlyA.Remove( k ) ) OnlyB.Add( k );
									foreach( string k in OnlyA.Take( 4 ) ) Console.WriteLine( "    {0} first only: {1}", a.Base, k );
									foreach( string k in OnlyB.Take( 4 ) ) Console.WriteLine( "    {0} second only: {1}", a.Base, k );
									// Render triangles on a differing collision triangle's corners, by winding (with the collision's
									// own face normal: + the same way, - the other), in each file...
									foreach( var w in new[] { new { M = ma, N = "first" }, new { M = mb, N = "second" } } ) {
										XbCollTri ct = ma.CollTris.First( t => OnlyA.Contains( CollKey( ma, t ) ) );
										Vec3[] cp = ct.Idx.Select( i => ma.GetVertex( ct.VB, i ).Pos ).ToArray();
										int nSame = 0, nOther = 0;
										foreach( XbMaterial x in w.M.Materials ) foreach( XbCluster c in x.Clusters ) foreach( int[] t in w.M.Triangles( c ) ) {
											Vec3[] p = t.Select( i => w.M.GetVertex( c.VB, i ).Pos ).ToArray();
											Func<Vec3, Vec3, bool> Eq = ( u, v ) => Math.Abs( u.X - v.X ) < 1e-3 && Math.Abs( u.Y - v.Y ) < 1e-3 && Math.Abs( u.Z - v.Z ) < 1e-3;
											if( !cp.All( q => p.Any( r => Eq( q, r ) ) ) ) continue;
											double ax = p[0].X - p[1].X, ay = p[0].Y - p[1].Y, az = p[0].Z - p[1].Z, bx = p[0].X - p[2].X, by = p[0].Y - p[2].Y, bz = p[0].Z - p[2].Z;
											double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx;
											if( nx * ct.Normal.X + ny * ct.Normal.Y + nz * ct.Normal.Z > 0 ) nSame++; else nOther++;
										}
										Console.WriteLine( "    {0} {1}: render triangles on the first's collision corners: {2} wound with its normal, {3} against", a.Base, w.N, nSame, nOther );
									}
								}
							}
							// Lightmapping: the first file's lightmapped materials (by base texture) against the APE's drawn
							// materials without DO_NOT_LM or NO_LM_USE...
							if( sApeDir != null && ma.Materials.Any( x => x.LightMaps.Count > 0 ) ) {
								string sApe = Path.Combine( sApeDir, a.Base + ".ape" );
								if( File.Exists( sApe ) ) {
									ApeFile f = ApeFile.Read( File.ReadAllBytes( sApe ) );
									Func<XbTexRef, string> TexName = r => r == null ? "" : r.Name.ToLowerInvariant();
									HashSet<string> Lit = new HashSet<string>( ma.Materials.Where( x => x.LightMaps.Count > 0 ).Select( x => TexName( x.Layers[0] ) ) );
									HashSet<string> Unlit = new HashSet<string>( ma.Materials.Where( x => x.LightMaps.Count == 0 ).Select( x => TexName( x.Layers[0] ) ) );
									HashSet<string> Open = new HashSet<string>(), Closed = new HashSet<string>();
									foreach( ApeMaterial m in f.Segments.SelectMany( sg => sg.Materials ) ) {
										if( (m.Flags & 0x01) != 0 ) continue;
										string sTex = m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE].ToLowerInvariant();
										// (pasm itself keeps a uniformly, highly emissive material from lightmaps: KongDef.cpp
										// SetShaderTypes(), no emissive mask and R, G, B each over 0.9)
										ApeLayer l0 = m.Layers[0];
										bool bPasmCloses = (m.Commands.UseEmissiveColor != 0 || l0.Commands.UseEmissiveColor != 0) && l0.Texnames[ApeLayer.TEXTURE_EMISSIVE_MASK] == ""
											&& l0.SelfIllumRGB.X > 0.9f && l0.SelfIllumRGB.Y > 0.9f && l0.SelfIllumRGB.Z > 0.9f;
										if( (m.Flags & (Decompile.MAT_DO_NOT_LM | Decompile.MAT_NO_LM_USE)) == 0 ) Open.Add( sTex ); else Closed.Add( sTex );
										if( bPasmCloses && (m.Flags & (Decompile.MAT_DO_NOT_LM | Decompile.MAT_NO_LM_USE)) == 0 && Lit.Contains( sTex ) ) EmissiveRuleWouldClose.Add( a.Base + ":" + sTex );
									}
									// (a texture both lit and unlit in the first file can't tell: left out)
									List<string> Bad = Lit.Where( t => !Unlit.Contains( t ) && !Open.Contains( t ) ).Select( t => t + " lit, closed in the APE" )
										.Concat( Unlit.Where( t => !Lit.Contains( t ) && !Closed.Contains( t ) ).Select( t => t + " unlit, open in the APE" ) ).ToList();
									Note( 5, Bad.Count == 0, string.Join( ", ", Bad.Take( 4 ) ) );
								}
							}
							// Drawn winding: every drawn triangle by its corners in drawing order (rotation aside), so a face
							// drawn the other way round (back-face culled the other way) shows...
							{
								Func<XbMesh, List<string>> Drawn = m => {
									List<string> L = new List<string>();
									foreach( XbMaterial x in m.Materials ) foreach( XbCluster c in x.Clusters ) foreach( int[] t in m.Triangles( c ) ) {
										string[] k = t.Select( i => { Vec3 p = m.GetVertex( c.VB, i ).Pos; return string.Format( IC, "{0:F3},{1:F3},{2:F3}", p.X, p.Y, p.Z ); } ).ToArray();
										int n0 = 0;
										for( int j = 1; j < 3; j++ ) if( string.CompareOrdinal( k[j], k[n0] ) < 0 ) n0 = j;
										L.Add( k[n0] + "|" + k[(n0 + 1) % 3] + "|" + k[(n0 + 2) % 3] );
									}
									return L;
								};
								List<string> da = Drawn( ma );
								int n = Off( da, Drawn( mb ) );
								Note( 6, n == 0, n + " of " + da.Count + " triangles" );
								if( n > 0 && Environment.GetEnvironmentVariable( "UNPASM_FUNCDIAG" ) != null ) {
									// Each differing triangle: where it is in each file (material, cluster, list or strip)...
									List<string> db = Drawn( mb );
									List<string> OnlyA = da.ToList(), OnlyB = new List<string>();
									foreach( string k in db ) if( !OnlyA.Remove( k ) ) OnlyB.Add( k );
									foreach( var w in new[] { new { M = ma, L = OnlyA, N = "first" }, new { M = mb, L = OnlyB, N = "second" } } ) {
										for( int nMtl = 0; nMtl < w.M.Materials.Count; nMtl++ ) {
											for( int nCl = 0; nCl < w.M.Materials[nMtl].Clusters.Count; nCl++ ) {
												XbCluster c = w.M.Materials[nMtl].Clusters[nCl];
												List<int[]> T = w.M.Triangles( c );
												for( int t = 0; t < T.Count; t++ ) {
													string[] k = T[t].Select( i => { Vec3 p = w.M.GetVertex( c.VB, i ).Pos; return string.Format( IC, "{0:F3},{1:F3},{2:F3}", p.X, p.Y, p.Z ); } ).ToArray();
													int n0 = 0;
													for( int j = 1; j < 3; j++ ) if( string.CompareOrdinal( k[j], k[n0] ) < 0 ) n0 = j;
													string sKey = k[n0] + "|" + k[(n0 + 1) % 3] + "|" + k[(n0 + 2) % 3];
													if( w.L.Contains( sKey ) ) Console.WriteLine( "    {0} {1} only: mtl {2} cluster {3} seg {4} tri {5} ({6} of {7} list) {8}", a.Base, w.N, nMtl, nCl, c.Seg, t, t < c.ListTriCount ? "list" : "strip", c.ListTriCount, sKey );
												}
											}
										}
									}
								}
							}
							if( Why.Count > 0 ) Lines.Add( a.Base + ": " + string.Join( "; ", Why ) );
						}
						Console.WriteLine( "{0} meshes:", nMeshes );
						for( int k = 0; k < asKinds.Length; k++ ) {
							if( anChecked[k] > 0 ) Console.WriteLine( "  {0,-22} the same in {1} of {2} meshes that have them", asKinds[k], anSame[k], anChecked[k] );
						}
						if( sApeDir != null ) {
							Console.WriteLine( "  (materials retail lightmapped that a pasm with KongDef.cpp's emissive rule (white, unmasked) would leave unlit: {0} in {1} meshes)",
								EmissiveRuleWouldClose.Count, EmissiveRuleWouldClose.Select( s => s.Split( ':' )[0] ).Distinct().Count() );
						}
						if( asArgs.Length > 4 ) File.WriteAllLines( asArgs[4], Lines );
						foreach( string s in Lines.Take( 40 ) ) Console.WriteLine( "  " + s );
					}
					return 0;
				}
				case "normemu": {
					// Does PasmNormal.Compile give what pasm made?  Each mesh's .ape normals (rigid vertices: one weight) through
					// it with the compiled mesh's bone matrices, against the compiled normals of its VBs without weights, as sets of bits.
					// normemu <APE folder> <folder of raw compiled .ape> [mesh...]
					int nAll = 0, nHit = 0, nMeshes = 0, nMeshesAll = 0;
					foreach( string sFile in Directory.GetFiles( asArgs[2], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 3 && !asArgs.Skip( 3 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						string sApe = Path.Combine( asArgs[1], sName + ".ape" );
						if( !File.Exists( sApe ) ) continue;
						XbMesh m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue );
						if( m.Bones.Count == 0 ) continue;
						ApeFile f = ApeFile.Read( File.ReadAllBytes( sApe ) );
						Dictionary<string, XbBone> ByName = new Dictionary<string, XbBone>();
						foreach( XbBone b in m.Bones ) ByName[b.Name] = b;
						HashSet<string> Made = new HashSet<string>();
						List<Tuple<Vec3, Vec3, float[][]>> MadeFrom = new List<Tuple<Vec3, Vec3, float[][]>>();
						Func<Vec3, string> Bits = v => BitConverter.ToInt32( BitConverter.GetBytes( v.X ), 0 ) + "," + BitConverter.ToInt32( BitConverter.GetBytes( v.Y ), 0 ) + "," + BitConverter.ToInt32( BitConverter.GetBytes( v.Z ), 0 );
						foreach( ApeSegment Seg in f.Segments ) {
							foreach( ApeVert v in Seg.Verts ) {
								int nBone = (int)v.BoneIndex[0];
								XbBone b;
								if( nBone < 0 || nBone >= f.Bones.Count || !ByName.TryGetValue( f.Bones[nBone].Name, out b ) ) continue;
								Made.Add( Bits( PasmNormal.Compile( PasmNormal.Rows( b.BoneToModel ), v.Norm ) ) );
								MadeFrom.Add( Tuple.Create( PasmNormal.Compile( PasmNormal.Rows( b.BoneToModel ), v.Norm ), v.Norm, PasmNormal.Rows( b.BoneToModel ) ) );
							}
						}
						int nM = 0, nH = 0;
						for( int nVB = 0; nVB < m.VBs.Count; nVB++ ) {
							if( m.VBs[nVB].WeightCount > 0 || m.VBs[nVB].OffsetNorm < 0 ) continue;
							for( int i = 0; i < m.VBs[nVB].VtxCount; i++ ) {
								nM++;
								Vec3 nC = m.GetVertex( nVB, i ).Norm;
								if( Made.Contains( Bits( nC ) ) ) { nH++; continue; }
								if( Environment.GetEnvironmentVariable( "UNPASM_NORMEMUDIAG" ) == null ) continue;
								// (the emulated normal nearest to it, its source and its rows)
								var Near = MadeFrom.OrderBy( t => Math.Abs( (double)t.Item1.X - nC.X ) + Math.Abs( (double)t.Item1.Y - nC.Y ) + Math.Abs( (double)t.Item1.Z - nC.Z ) ).First();
								Console.WriteLine( "    vtx {0}: pasm {1:R} {2:R} {3:R} emulated {4:R} {5:R} {6:R} from {7:R} {8:R} {9:R} rows {10}", i, nC.X, nC.Y, nC.Z, Near.Item1.X, Near.Item1.Y, Near.Item1.Z, Near.Item2.X, Near.Item2.Y, Near.Item2.Z,
									string.Join( " / ", Near.Item3.Select( r => string.Format( "{0:R} {1:R} {2:R}", r[0], r[1], r[2] ) ) ) );
							}
						}
						// (UNPASM_NORMEMUBACK: the other way round, the .ape's normals that compile to bits no compiled vertex has, with
						// those among them a compiled normal equals as floats, zeros of either sign: PasmNormal.ZeroSign's cases)
						if( Environment.GetEnvironmentVariable( "UNPASM_NORMEMUBACK" ) != null ) {
							HashSet<string> Have = new HashSet<string>(), HaveLoose = new HashSet<string>();
							Func<Vec3, string> Loose = v => (v.X == 0 ? 0 : v.X).ToString( "R" ) + "," + (v.Y == 0 ? 0 : v.Y).ToString( "R" ) + "," + (v.Z == 0 ? 0 : v.Z).ToString( "R" );
							for( int nVB = 0; nVB < m.VBs.Count; nVB++ ) {
								if( m.VBs[nVB].WeightCount > 0 || m.VBs[nVB].OffsetNorm < 0 ) continue;
								for( int i = 0; i < m.VBs[nVB].VtxCount; i++ ) { Vec3 nC = m.GetVertex( nVB, i ).Norm; Have.Add( Bits( nC ) ); HaveLoose.Add( Loose( nC ) ); }
							}
							int nBack = 0, nBackLoose = 0;
							if( Have.Count > 0 ) foreach( var t in MadeFrom ) { if( Have.Contains( Bits( t.Item1 ) ) ) continue; nBack++; if( HaveLoose.Contains( Loose( t.Item1 ) ) ) nBackLoose++; }
							if( nBack > 0 ) Console.WriteLine( "  back {0}: {1} of {2} .ape normals compile to no compiled vertex's bits, {3} of them equal one but for the sign of a zero", sName, nBack, MadeFrom.Count, nBackLoose );
						}
						nAll += nM; nHit += nH; nMeshesAll++;
						if( nM == nH ) nMeshes++; else if( asArgs.Length > 3 || nMeshesAll - nMeshes <= 12 ) Console.WriteLine( "  {0}: {1} of {2}", sName, nH, nM );
					}
					Console.WriteLine( "{0} of {1} compiled normals as emulated; {2} of {3} meshes whole", nHit, nAll, nMeshes, nMeshesAll );
					return 0;
				}
				case "stripsimcheck": {
					// StripSim against NvStrip: every display list of 12+ triangles of each compiled mesh, in its compiled order and in
					// shuffled, turned orders, through both.  stripsimcheck <folder of raw compiled .ape> [shuffles] [mesh...]
					int nShuffles = asArgs.Length > 2 ? int.Parse( asArgs[2] ) : 3;
					int nLists = 0, nRuns = 0, nBad = 0;
					StripSim Sim = new StripSim();
					Random Rng = new Random( 1 );
					foreach( string sFile in Directory.GetFiles( asArgs[1], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 3 && !asArgs.Skip( 3 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						XbMesh m;
						try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						foreach( XbMaterial Mtl in m.Materials ) {
							foreach( XbCluster c in Mtl.Clusters ) {
								List<int[]> T = m.Triangles( c );
								if( T.Count < 12 ) continue;
								nLists++;
								// (the faces' ids for the experiments kept; every third shuffle a few faces moved from the compiled order only, which finds them kept)
								Dictionary<string, int> IdOf = new Dictionary<string, int>();
								for( int t = 0; t < T.Count; t++ ) IdOf[T[t].Min() + "," + T[t].Sum() + "," + T[t].Max()] = t;
								Sim.ClearMemo();
								for( int nPass = 0; nPass <= nShuffles; nPass++ ) {
									List<int[]> P = T.Select( f => (int[])f.Clone() ).ToList();
									if( nPass % 3 != 0 ) {
										for( int n = Rng.Next( 4 ); n >= 0; n-- ) { int i = Rng.Next( P.Count ); int[] t = P[i]; P.RemoveAt( i ); int r = Rng.Next( 3 ); P.Insert( Rng.Next( P.Count + 1 ), new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] } ); }
									} else if( nPass > 0 ) {
										for( int i = P.Count - 1; i > 0; i-- ) { int j = Rng.Next( i + 1 ); int[] t = P[i]; P[i] = P[j]; P[j] = t; }
										for( int i = 0; i < P.Count; i++ ) { int r = Rng.Next( 3 ); P[i] = new[] { P[i][r], P[i][(r + 1) % 3], P[i][(r + 2) % 3] }; }
									}
									int[] anIn = P.SelectMany( f => f ).ToArray();
									List<List<int[]>> S;
									List<int[]> L;
									NvStrip.GenerateDrawn( anIn, 24, 12, out S, out L );
									string sWant = string.Join( "|", S.Select( s => string.Join( " ", s.Select( f => f[0] + "," + f[1] + "," + f[2] ) ) ) ) + "#" + string.Join( " ", L.Select( f => f[0] + "," + f[1] + "," + f[2] ) );
									int[] anId = P.Select( f => IdOf[f.Min() + "," + f.Sum() + "," + f.Max()] ).ToArray();
									if( !Sim.Run( anIn, P.Count, anIn.Max(), nPass < 1 || anId.Distinct().Count() != P.Count ? null : anId ) ) continue;
									nRuns++;
									List<string> GS = new List<string>();
									foreach( int[] I in Sim.OutStrips ) {
										List<string> D = new List<string>();
										for( int t = 0; t + 2 < I.Length; t++ ) {
											int i0 = I[t], i1 = I[t + 1], i2 = I[t + 2];
											if( i0 == i1 || i1 == i2 || i0 == i2 ) continue;
											D.Add( (t & 1) == 0 ? i0 + "," + i1 + "," + i2 : i1 + "," + i0 + "," + i2 );
										}
										GS.Add( string.Join( " ", D ) );
									}
									string sGot = string.Join( "|", GS ) + "#" + string.Join( " ", Sim.OutList.Select( f => anIn[f * 3] + "," + anIn[f * 3 + 1] + "," + anIn[f * 3 + 2] ) );
									if( sGot != sWant ) { nBad++; if( nBad <= 5 ) Console.WriteLine( "  differs: {0} list at {1} ({2} tris) pass {3}\n    NvStrip {4}\n    StripSim {5}", sName, c.ListStart, T.Count, nPass, sWant, sGot ); }
								}
							}
						}
					}
					Console.WriteLine( "{0} lists, {1} runs, {2} differ; experiments {3} run, {4} kept ones taken", nLists, nRuns, nBad, Sim.Misses, Sim.Hits );
					return 0;
				}
				case "listcmp": {
					// Two compiled copies of a mesh, display list by display list (paired by segment, LOD and the faces they hold, vertices by
					// position): the same faces in the same order as lists and strips, or not.  listcmp <raw .ape> <raw .ape> [-v]
					XbMesh ma = XbMesh.Read( File.ReadAllBytes( asArgs[1] ), uint.MaxValue ), mb = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
					int nSame = 0, nDiff = 0, nNone = 0;
					Func<XbMesh, XbCluster, List<string>> FaceKeys = ( m, c ) => m.Triangles( c ).Select( f => string.Join( "|", f.Select( v => { Vec3 p = m.GetVertex( c.VB, v ).Pos; return p.X.ToString( "R" ) + "," + p.Y.ToString( "R" ) + "," + p.Z.ToString( "R" ); } ) ) ).ToList();
					Func<string, string> Rot = k => { string[] a = k.Split( '|' ); int n = 0; for( int q = 1; q < 3; q++ ) if( string.CompareOrdinal( a[q], a[n] ) < 0 ) n = q; return a[n] + "|" + a[(n + 1) % 3] + "|" + a[(n + 2) % 3]; };
					List<Tuple<XbCluster, List<string>, string, int>> B = new List<Tuple<XbCluster, List<string>, string, int>>();
					for( int nMtl = 0; nMtl < mb.Materials.Count; nMtl++ ) foreach( XbCluster c in mb.Materials[nMtl].Clusters ) { List<string> K = FaceKeys( mb, c ); if( K.Count > 0 ) B.Add( Tuple.Create( c, K, c.Seg + "/" + c.LOD + "/" + string.Join( " ", K.Select( Rot ).OrderBy( x => x, StringComparer.Ordinal ) ), nMtl ) ); }
					HashSet<XbCluster> Used = new HashSet<XbCluster>();
					for( int nMtl = 0; nMtl < ma.Materials.Count; nMtl++ ) {
						foreach( XbCluster ca in ma.Materials[nMtl].Clusters ) {
							List<string> Ka = FaceKeys( ma, ca );
							if( Ka.Count == 0 ) continue;
							string sSig = ca.Seg + "/" + ca.LOD + "/" + string.Join( " ", Ka.Select( Rot ).OrderBy( x => x, StringComparer.Ordinal ) );
							var Hit = B.FirstOrDefault( t => !Used.Contains( t.Item1 ) && t.Item3 == sSig );
							if( Hit == null ) { nNone++; Console.WriteLine( "  mtl {0} seg {1} LOD {2} list at {3}: {4} tris ({5} list, {6} strips): NO LIST OF THE SAME FACES", nMtl, ca.Seg, ca.LOD, ca.ListStart, Ka.Count, ca.ListTriCount, ca.StripCount ); continue; }
							Used.Add( Hit.Item1 );
							XbCluster cb = Hit.Item1;
							bool bSame = ca.ListTriCount == cb.ListTriCount && ca.StripCount == cb.StripCount && Ka.Take( ca.ListTriCount ).SequenceEqual( Hit.Item2.Take( cb.ListTriCount ) ) && Ka.Skip( ca.ListTriCount ).Select( Rot ).SequenceEqual( Hit.Item2.Skip( cb.ListTriCount ).Select( Rot ) );
							bool bIdx = bSame && ma.Triangles( ca ).SelectMany( f => f ).SequenceEqual( mb.Triangles( cb ).SelectMany( f => f ) );
							if( bSame ) nSame++; else nDiff++;
							if( !bSame || !bIdx || asArgs.Contains( "-v" ) ) Console.WriteLine( "  mtl {0}/{12} seg {1} LOD {2} list at {3} / {4}: {5} tris ({6} list, {7} strips) / {8} ({9} list, {10} strips): {11}", nMtl, ca.Seg, ca.LOD, ca.ListStart, cb.ListStart, Ka.Count, ca.ListTriCount, ca.StripCount, Hit.Item2.Count, cb.ListTriCount, cb.StripCount, bSame ? (bIdx ? "same" : "same faces, other vertex numbers") : "DIFFER", Hit.Item4 );
						}
					}
					Console.WriteLine( "{0}: {1} lists the same, {2} differ, {3} with no list of the same faces ({4} lists of the second not paired)", Path.GetFileName( asArgs[1] ), nSame, nDiff, nNone, B.Count - Used.Count );
					return 0;
				}
				case "collcmp": {
					// Two compiled copies of a mesh: each collision tree's triangles in stored order, corners by position.  collcmp <raw .ape> <raw .ape>
					XbMesh ma = XbMesh.Read( File.ReadAllBytes( asArgs[1] ), uint.MaxValue ), mb = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
					Func<XbMesh, XbCollTri, string> K = ( m, t ) => t.Node + "." + t.Packet + ":" + string.Join( "|", t.Idx.Select( v => { Vec3 p = m.GetVertex( t.VB, v ).Pos; return p.X.ToString( "R" ) + "," + p.Y.ToString( "R" ) + "," + p.Z.ToString( "R" ); } ) );
					foreach( int nTree in ma.CollTris.Select( t => t.Tree ).Distinct() ) {
						List<XbCollTri> A = ma.CollTris.Where( t => t.Tree == nTree ).ToList(), B = mb.CollTris.Where( t => t.Tree == nTree ).ToList();
						int nDiff = 0, nFirst = -1;
						for( int i = 0; i < Math.Min( A.Count, B.Count ); i++ ) if( K( ma, A[i] ) != K( mb, B[i] ) ) { nDiff++; if( nFirst < 0 ) nFirst = i; }
						if( nDiff > 0 || A.Count != B.Count ) Console.WriteLine( "  tree {0} seg {1}: {2} / {3} triangles, {4} differ (first at {5}, order {6})", nTree, A.Count > 0 ? A[0].Seg : -1, A.Count, B.Count, nDiff, nFirst, nFirst >= 0 ? A[nFirst].Order : -1 );
					}
					Console.WriteLine( "{0}: {1} / {2} collision triangles", Path.GetFileName( asArgs[1] ), ma.CollTris.Count, mb.CollTris.Count );
					return 0;
				}
				case "listdump": {
					// A compiled display list's faces as stored (list, then strips as drawn), each with its collision triangle (node.packet.order:first corner)
					// and its corners' positions.  listdump <raw .ape> <list start> [<segment>] [-pos]
					XbMesh m = XbMesh.Read( File.ReadAllBytes( asArgs[1] ), uint.MaxValue );
					int nStart = int.Parse( asArgs[2] ), nSegWant = asArgs.Length > 3 && !asArgs[3].StartsWith( "-" ) ? int.Parse( asArgs[3] ) : -1;
					foreach( XbMaterial Mtl in m.Materials ) foreach( XbCluster c in Mtl.Clusters ) {
						if( c.ListStart != nStart || (nSegWant >= 0 && c.Seg != nSegWant) ) continue;
						List<int[]> T = m.Triangles( c );
						if( T.Count == 0 ) continue;
						Dictionary<string, List<XbCollTri>> By = new Dictionary<string, List<XbCollTri>>();
						Func<int, int, int, string> Key = ( x, y, z ) => (y < x && y < z) ? y + "," + z + "," + x : (z < x && z < y) ? z + "," + x + "," + y : x + "," + y + "," + z;
						foreach( XbCollTri t in m.CollTris.Where( t => t.VB == c.VB && t.Seg == c.Seg ) ) { string k = Key( t.Idx[0], t.Idx[2], t.Idx[1] ); if( !By.ContainsKey( k ) ) By[k] = new List<XbCollTri>(); By[k].Add( t ); }
						Console.WriteLine( "list seg {0} LOD {1} VB {2} at {3}: {4} tris, {5} list, {6} strips ({7})", c.Seg, c.LOD, c.VB, c.ListStart, T.Count, c.ListTriCount, c.StripCount, string.Join( " ", c.Strips.Select( st => st.TriCount ) ) );
						Dictionary<string, int> Next = new Dictionary<string, int>();
						for( int i = 0; i < T.Count; i++ ) {
							int[] f = T[i];
							string k = Key( f[0], f[1], f[2] ), sC = "-";
							List<XbCollTri> L;
							if( By.TryGetValue( k, out L ) ) { int n; Next.TryGetValue( k, out n ); if( n < L.Count ) { sC = L[n].Node + "." + L[n].Packet + "." + L[n].Order + ":" + L[n].Idx[0]; Next[k] = n + 1; } }
							Console.WriteLine( "{0} {1} {2},{3},{4} {5}{6}", i, i < c.ListTriCount ? "L" : "S", f[0], f[1], f[2], sC, asArgs.Contains( "-pos" ) ? " " + string.Join( " ", f.Select( v => { Vec3 p = m.GetVertex( c.VB, v ).Pos; return p.X.ToString( "R" ) + "," + p.Y.ToString( "R" ) + "," + p.Z.ToString( "R" ); } ) ) : "" );
						}
					}
					return 0;
				}
				case "twincensus": {
					// Every display list of 12+ triangles of every mesh in a folder of raw compiled meshes: a signature of its faces by local vertex
					// number (and one with its collision triangles' leaves, places and corners), and whether a second folder's copy of the mesh
					// has the same list.  twincensus <raw folder> <raw folder> > tsv
					foreach( string sFile in Directory.GetFiles( asArgs[1], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						XbMesh ma, mb = null;
						try { ma = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						try { mb = XbMesh.Read( File.ReadAllBytes( Path.Combine( asArgs[2], Path.GetFileName( sFile ) ) ), uint.MaxValue ); } catch( Exception ) { }
						Func<XbMesh, XbCluster, List<string>> FaceKeys = ( m, c ) => m.Triangles( c ).Select( f => string.Join( "|", f.Select( v => { Vec3 p = m.GetVertex( c.VB, v ).Pos; return p.X.ToString( "R" ) + "," + p.Y.ToString( "R" ) + "," + p.Z.ToString( "R" ); } ) ) ).ToList();
						Func<string, string> Rot = k => { string[] a = k.Split( '|' ); int n = 0; for( int q = 1; q < 3; q++ ) if( string.CompareOrdinal( a[q], a[n] ) < 0 ) n = q; return a[n] + "|" + a[(n + 1) % 3] + "|" + a[(n + 2) % 3]; };
						Dictionary<string, List<Tuple<XbCluster, List<string>>>> B = new Dictionary<string, List<Tuple<XbCluster, List<string>>>>();
						if( mb != null ) foreach( XbMaterial Mtl in mb.Materials ) foreach( XbCluster c in Mtl.Clusters ) {
							List<string> K = FaceKeys( mb, c );
							if( K.Count < 12 ) continue;
							string sSig = c.Seg + "/" + c.LOD + "/" + string.Join( " ", K.Select( Rot ).OrderBy( x => x, StringComparer.Ordinal ) );
							if( !B.ContainsKey( sSig ) ) B[sSig] = new List<Tuple<XbCluster, List<string>>>();
							B[sSig].Add( Tuple.Create( c, K ) );
						}
						Func<int, int, int, string> Key = ( x, y, z ) => (y < x && y < z) ? y + "," + z + "," + x : (z < x && z < y) ? z + "," + x + "," + y : x + "," + y + "," + z;
						for( int nMtl = 0; nMtl < ma.Materials.Count; nMtl++ ) foreach( XbCluster c in ma.Materials[nMtl].Clusters ) {
							List<int[]> T = ma.Triangles( c );
							if( T.Count < 12 ) continue;
							List<string> Ka = FaceKeys( ma, c );
							string sSig = c.Seg + "/" + c.LOD + "/" + string.Join( " ", Ka.Select( Rot ).OrderBy( x => x, StringComparer.Ordinal ) );
							string sStatus = "none";
							List<Tuple<XbCluster, List<string>>> H;
							if( B.TryGetValue( sSig, out H ) && H.Count > 0 ) {
								XbCluster cb = H[0].Item1;
								bool bSame = c.ListTriCount == cb.ListTriCount && c.StripCount == cb.StripCount && Ka.Take( c.ListTriCount ).SequenceEqual( H[0].Item2.Take( cb.ListTriCount ) ) && Ka.Skip( c.ListTriCount ).Select( Rot ).SequenceEqual( H[0].Item2.Skip( cb.ListTriCount ).Select( Rot ) );
								sStatus = bSame ? "same" : "differ";
								H.RemoveAt( 0 );
							}
							// (local vertex numbers: the list's vertices in index order)
							Dictionary<int, int> Loc = new Dictionary<int, int>();
							foreach( int v in T.SelectMany( f => f ).Distinct().OrderBy( v => v ) ) Loc[v] = Loc.Count;
							string sFaces = c.ListTriCount + ";" + string.Join( " ", T.Select( f => Loc[f[0]] + "," + Loc[f[1]] + "," + Loc[f[2]] ) );
							Dictionary<string, List<XbCollTri>> By = new Dictionary<string, List<XbCollTri>>();
							foreach( XbCollTri t in ma.CollTris.Where( t => t.VB == c.VB && t.Seg == c.Seg ) ) { string k = Key( t.Idx[0], t.Idx[2], t.Idx[1] ); if( !By.ContainsKey( k ) ) By[k] = new List<XbCollTri>(); By[k].Add( t ); }
							Dictionary<string, int> Next = new Dictionary<string, int>();
							List<int[]> Inf = new List<int[]>();
							int nColl = 0;
							foreach( int[] f in T ) {
								string k = Key( f[0], f[1], f[2] );
								List<XbCollTri> L;
								int n = 0;
								if( By.TryGetValue( k, out L ) ) { Next.TryGetValue( k, out n ); if( n < L.Count ) { Inf.Add( new[] { L[n].Node * 256 + L[n].Packet, L[n].Order, Loc[L[n].Idx[0]] } ); Next[k] = n + 1; nColl++; continue; } }
								Inf.Add( null );
							}
							Dictionary<int, int> PacketNo = new Dictionary<int, int>();
							foreach( int[] x in Inf ) if( x != null && !PacketNo.ContainsKey( x[0] ) ) PacketNo[x[0]] = PacketNo.Count;
							string sColl = string.Join( " ", Inf.Select( x => x == null ? "-" : PacketNo[x[0]] + "." + Inf.Count( y => y != null && y[0] == x[0] && y[1] < x[1] ) + ":" + x[2] ) );
							Func<string, string> Hash = t => { using( var md = System.Security.Cryptography.MD5.Create() ) return BitConverter.ToString( md.ComputeHash( System.Text.Encoding.ASCII.GetBytes( t ) ) ).Replace( "-", "" ).Substring( 0, 16 ); };
							Console.WriteLine( "{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}\t{9}\t{10}\t{11}", sName, c.Seg, c.LOD, c.ListStart, T.Count, c.ListTriCount, c.StripCount, nColl, sStatus, Hash( sFaces ), Hash( sFaces + "#" + sColl ), Hash( Decompile.ShapeKey( T, c ) ) );
						}
					}
					return 0;
				}
				case "clusterdump": {
					// A compiled mesh's display lists: material, segment, LOD, VB, triangles, the VB vertices used, how many of its faces
					// another list of the VB has too, and how many collision triangles lie on its faces.  clusterdump <raw .ape> [-v]
					XbMesh m = XbMesh.Read( File.ReadAllBytes( asArgs[1] ), uint.MaxValue );
					Dictionary<string, int> Coll = new Dictionary<string, int>();
					Func<int, int, int, int, string> Key = ( vb, a, b, c ) => vb + ":" + ((b < a && b < c) ? b + "," + c + "," + a : (c < a && c < b) ? c + "," + a + "," + b : a + "," + b + "," + c);
					foreach( XbCollTri t in m.CollTris ) { string k = Key( t.VB, t.Idx[0], t.Idx[2], t.Idx[1] ); int n; Coll.TryGetValue( k, out n ); Coll[k] = n + 1; }
					Dictionary<string, int> Faces = new Dictionary<string, int>();
					foreach( XbMaterial Mtl in m.Materials ) foreach( XbCluster c in Mtl.Clusters ) foreach( int[] f in m.Triangles( c ) ) { string k = Key( c.VB, f[0], f[1], f[2] ); int n; Faces.TryGetValue( k, out n ); Faces[k] = n + 1; }
					Console.WriteLine( "{0}: {1} collision triangles, {2} on no drawn face", Path.GetFileName( asArgs[1] ), m.CollTris.Count, m.CollTris.Count( t => !Faces.ContainsKey( Key( t.VB, t.Idx[0], t.Idx[2], t.Idx[1] ) ) ) );
					if( asArgs.Contains( "-v" ) ) foreach( XbCollTri t in m.CollTris.Where( t => !Faces.ContainsKey( Key( t.VB, t.Idx[0], t.Idx[2], t.Idx[1] ) ) ) ) Console.WriteLine( "    collision on no drawn face: VB {0} {1} seg {2} mask {3:x} type {4} {5}", t.VB, string.Join( ",", t.Idx ), t.Seg, t.Mask, t.Type, string.Join( " ", t.Idx.Select( x => m.GetVertex( t.VB, x ).Pos.X + "/" + m.GetVertex( t.VB, x ).Pos.Y + "/" + m.GetVertex( t.VB, x ).Pos.Z ) ) );
					for( int nMtl = 0; nMtl < m.Materials.Count; nMtl++ ) {
						foreach( XbCluster c in m.Materials[nMtl].Clusters ) {
							List<int[]> T = m.Triangles( c );
							if( T.Count == 0 ) continue;
							int nShared = T.Count( f => Faces[Key( c.VB, f[0], f[1], f[2] )] > 1 ), nColl = T.Count( f => Coll.ContainsKey( Key( c.VB, f[0], f[1], f[2] ) ) ), nMulti = T.Count( f => { int n; return Coll.TryGetValue( Key( c.VB, f[0], f[1], f[2] ), out n ) && n > 1; } );
							Console.WriteLine( "  mtl {0} seg {1} LOD {2} part {3} VB {4} list at {5}: {6} tris ({7} list, {8} strips), vertices {9}..{10}; {11} faces another list has too; {12} with collision, {13} with several", nMtl, c.Seg, c.LOD, c.Part, c.VB, c.ListStart, T.Count, c.ListTriCount, c.Strips.Count, T.Min( f => f.Min() ), T.Max( f => f.Max() ), nShared, nColl, nMulti );
							if( asArgs.Contains( "-v" ) ) foreach( int[] f in T.Where( f => !Coll.ContainsKey( Key( c.VB, f[0], f[1], f[2] ) ) ) ) Console.WriteLine( "    face with no collision: {0} {1}", string.Join( ",", f ), string.Join( " ", f.Select( i => m.GetVertex( c.VB, i ).Pos.X + "/" + m.GetVertex( c.VB, i ).Pos.Y + "/" + m.GetVertex( c.VB, i ).Pos.Z ) ) );
						}
					}
					return 0;
				}
				case "avgemu": {
					// Is a material's average position (MLMaterial::CalculateBoundingSphere) the float sum of its triangles' corners
					// in the compiled order?  Each material of each compiled mesh: its stored position against the box centre and
					// against the sum over its clusters' triangles as stored (lists, then strips), by whether it has strips.
					// avgemu <folder of raw compiled .ape> [mesh...]
					int[,] anTally = new int[2, 4];		// [strips?][box, sum, both, neither]
					foreach( string sFile in Directory.GetFiles( asArgs[1], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 2 && !asArgs.Skip( 2 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						XbMesh m;
						try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						for( int nMtl = 0; nMtl < m.Materials.Count; nMtl++ ) {
							XbMaterial Mtl = m.Materials[nMtl];
							float fX = 0, fY = 0, fZ = 0;
							int nVerts = 0;
							bool bStrips = false, bFirst = true;
							Vec3 Min = new Vec3(), Max = new Vec3();
							foreach( XbCluster c in Mtl.Clusters ) {
								if( c.StripCount > 0 ) bStrips = true;
								foreach( int[] t in m.Triangles( c ) ) {
									foreach( int i in t ) {
										Vec3 p = m.GetVertex( c.VB, i ).Pos;
										fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z);
										nVerts++;
										if( bFirst ) { Min = p; Max = p; bFirst = false; }
										Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z );
										Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z );
									}
								}
							}
							if( nVerts == 0 ) continue;
							float fInv = (float)(1f / (float)nVerts);
							float fAX = (float)(fX * fInv), fAY = (float)(fY * fInv), fAZ = (float)(fZ * fInv);
							float fBX = (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)), fBY = (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)), fBZ = (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f));
							Vec3 a = Mtl.AveragePos;
							bool bSum = a.X == fAX && a.Y == fAY && a.Z == fAZ, bBox = a.X == fBX && a.Y == fBY && a.Z == fBZ;
							int k = bSum && bBox ? 2 : bBox ? 0 : bSum ? 1 : 3;
							anTally[bStrips ? 1 : 0, k]++;
							if( asArgs.Length > 2 ) Console.WriteLine( "  {0} mtl {1}: {2} clusters, {3} corners, strips {4}: {5}  stored {6:R} {7:R} {8:R}  sum {9:R} {10:R} {11:R}  box {12:R} {13:R} {14:R}", sName, nMtl, Mtl.Clusters.Count, nVerts, bStrips, new[] { "box", "sum", "both", "neither" }[k], a.X, a.Y, a.Z, fAX, fAY, fAZ, fBX, fBY, fBZ );
						}
					}
					for( int s = 0; s < 2; s++ ) Console.WriteLine( "materials {0}: box centre {1}, sum in stored order {2}, both {3}, neither {4}", s == 0 ? "without strips" : "with strips", anTally[s, 0], anTally[s, 1], anTally[s, 2], anTally[s, 3] );
					return 0;
				}
				case "segemu": {
					// Is a segment's sphere centre (ApeToKongFormat.cpp ComputeSegBoundingSphereFromKongTris) the float sum of its
					// triangles' corners over its materials in the compiled order, divided by their count?  Meshes without bones
					// (model space = the VB's): each segment's stored centre against that sum (LOD 0 only / every LOD) and the box centre.
					// segemu <folder of raw compiled .ape> [mesh...]
					int[] anTally = new int[5];
					foreach( string sFile in Directory.GetFiles( asArgs[1], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 2 && !asArgs.Skip( 2 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						XbMesh m;
						try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						if( m.Bones.Count > 0 ) continue;
						for( int nSeg = 0; nSeg < m.Segs.Count; nSeg++ ) {
							bool[] abHit = new bool[2];
							bool bBox = false, bStrips = false;
							Vec3 a = m.Segs[nSeg].Sphere.Pos;
							string sShow = "";
							for( int nMode = 0; nMode < 2; nMode++ ) {
								float fX = 0, fY = 0, fZ = 0;
								int nVerts = 0;
								bool bFirst = true;
								Vec3 Min = new Vec3(), Max = new Vec3();
								foreach( XbMaterial Mtl in m.Materials ) {
									foreach( XbCluster c in Mtl.Clusters ) {
										if( c.Seg != nSeg || (nMode == 0 && c.LOD != 0) ) continue;
										if( c.StripCount > 0 || c.ListTriCount >= 12 ) bStrips = true;
										foreach( int[] t in m.Triangles( c ) ) {
											foreach( int i in t ) {
												Vec3 p = m.GetVertex( c.VB, i ).Pos;
												fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z);
												nVerts++;
												if( bFirst ) { Min = p; Max = p; bFirst = false; }
												Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z );
												Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z );
											}
										}
									}
								}
								if( nVerts == 0 ) continue;
								float fN = (float)nVerts;
								float fAX = (float)(fX / fN), fAY = (float)(fY / fN), fAZ = (float)(fZ / fN);
								abHit[nMode] = a.X == fAX && a.Y == fAY && a.Z == fAZ;
								float fBX = (float)((float)(Min.X + Max.X) * 0.5f), fBY = (float)((float)(Min.Y + Max.Y) * 0.5f), fBZ = (float)((float)(Min.Z + Max.Z) * 0.5f);
								float fCX = (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)), fCY = (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)), fCZ = (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f));
								if( (a.X == fBX && a.Y == fBY && a.Z == fBZ) || (a.X == fCX && a.Y == fCY && a.Z == fCZ) ) bBox = true;
								sShow += string.Format( "  {0} corners sum {1:R} {2:R} {3:R} box {4:R} {5:R} {6:R}", nVerts, fAX, fAY, fAZ, fBX, fBY, fBZ );
							}
							int k = bBox ? 0 : abHit[0] ? 1 : abHit[1] ? 2 : bStrips ? 3 : 4;
							anTally[k]++;
							if( asArgs.Length > 2 ) Console.WriteLine( "  {0} seg {1}: {2}  stored {3:R} {4:R} {5:R}{6}", sName, nSeg, new[] { "box", "sum of LOD 0", "sum of every LOD", "neither (reordered lists)", "neither (no list of 12+)" }[k], a.X, a.Y, a.Z, sShow );
						}
					}
					Console.WriteLine( "segments of meshes without bones: box centre {0}, sum of LOD 0 in stored order {1}, sum of every LOD {2}, neither with reordered lists {3}, neither without {4}", anTally[0], anTally[1], anTally[2], anTally[3], anTally[4] );
					return 0;
				}
				case "segemu2": {
					// The same from a source .ape (its segments' materials and triangles in its order, before pasm doubles two-sided ones)
					// against the compiled mesh's segment spheres; meshes without bones.
					// segemu2 <APE folder> <folder of raw compiled .ape> [mesh...]
					int[] anTally = new int[3];
					int nMeshes = 0, nMeshesHit = 0;
					foreach( string sFile in Directory.GetFiles( asArgs[2], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 3 && !asArgs.Skip( 3 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						string sApe = Path.Combine( asArgs[1], sName + ".ape" );
						if( !File.Exists( sApe ) ) continue;
						XbMesh m;
						try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						if( m.Bones.Count > 0 ) continue;
						ApeFile f = ApeFile.Read( File.ReadAllBytes( sApe ) );
						if( f.Segments.Count != m.Segs.Count ) continue;
						bool bAll = true;
						for( int nSeg = 0; nSeg < m.Segs.Count; nSeg++ ) {
							ApeSegment Seg = f.Segments[nSeg];
							float fX = 0, fY = 0, fZ = 0;
							int nVerts = 0;
							Vec3 Min = new Vec3(), Max = new Vec3();
							foreach( ApeMaterial Mtl in Seg.Materials ) {
								for( int i = 0; i < Mtl.NumIndices; i++ ) {
									Vec3 p = Seg.Verts[(int)Seg.Indices[(int)Mtl.FirstIndex + i]].Pos;
									fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z);
									if( nVerts++ == 0 ) { Min = p; Max = p; }
									Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z );
									Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z );
								}
							}
							if( nVerts == 0 ) continue;
							// (CFVec3 /=: times fmath_Inv, the rcpss table)
							float fR = IntelSse.Rcp( (float)nVerts );
							float fAX = (float)(fX * fR), fAY = (float)(fY * fR), fAZ = (float)(fZ * fR);
							Vec3 a = m.Segs[nSeg].Sphere.Pos;
							float fBX = (float)((float)(Min.X + Max.X) * 0.5f), fBY = (float)((float)(Min.Y + Max.Y) * 0.5f), fBZ = (float)((float)(Min.Z + Max.Z) * 0.5f);
							float fCX = (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)), fCY = (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)), fCZ = (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f));
							bool bBox = (a.X == fBX && a.Y == fBY && a.Z == fBZ) || (a.X == fCX && a.Y == fCY && a.Z == fCZ);
							bool bSum = a.X == fAX && a.Y == fAY && a.Z == fAZ;
							int k = bBox ? 0 : bSum ? 1 : 2;
							anTally[k]++;
							if( k == 2 ) bAll = false;
							if( asArgs.Length > 3 ) Console.WriteLine( "  {0} seg {1}: {2}  stored {3:R} {4:R} {5:R}  {6} corners sum {7:R} {8:R} {9:R} box {10:R} {11:R} {12:R}", sName, nSeg, new[] { "box", "sum", "neither" }[k], a.X, a.Y, a.Z, nVerts, fAX, fAY, fAZ, fBX, fBY, fBZ );
						}
						nMeshes++;
						if( bAll ) nMeshesHit++; else if( asArgs.Length <= 3 ) Console.WriteLine( "  off: {0}", sName );
					}
					Console.WriteLine( "segments of meshes without bones: box centre {0}, the source's sum {1}, neither {2}; {3} of {4} meshes whole", anTally[0], anTally[1], anTally[2], nMeshesHit, nMeshes );
					return 0;
				}
				case "secdump": {
					// Every piece of every compiled mesh in a folder of raw .ape entries, as lines "mesh kind offset bytes" (and the file's size as kind "file")...
					// secdump <folder> <out.tsv>
					using( StreamWriter W = new StreamWriter( asArgs[2] ) ) {
						foreach( string sFile in Directory.GetFiles( asArgs[1], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
							byte[] d = File.ReadAllBytes( sFile );
							string sName = Path.GetFileNameWithoutExtension( sFile );
							W.WriteLine( "{0}\tfile\t0\t{1}", sName, d.Length );
							try {
								XbMesh m = XbMesh.Read( d, uint.MaxValue );
								foreach( var t in m.Sections ) W.WriteLine( "{0}\t{1}\t{2}\t{3}", sName, t.Item1, t.Item2, t.Item3 );
							} catch( Exception e ) {
								W.WriteLine( "{0}\terror {1}\t0\t0", sName, e.Message );
							}
						}
					}
					return 0;
				}
				case "sections": {
					// Each mesh's pieces by kind (distinct offsets: shared pieces count once), compared between two master
					// files: for each kind, in how many meshes its count or bytes differ, and the sum of the differences.
					// sections <a> <b> [mesh...] (named meshes: their table)...
					using( Mst A = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						Dictionary<string, MstEntry> ByName = B.Entries.Where( e => e.Ext == "ape" ).ToDictionary( e => e.Name, StringComparer.OrdinalIgnoreCase );
						HashSet<string> Only = new HashSet<string>( asArgs.Skip( 3 ), StringComparer.OrdinalIgnoreCase );
						Func<XbMesh, Dictionary<string, int[]>> Kinds = m => {
							Dictionary<string, int[]> D = new Dictionary<string, int[]>();
							foreach( var g in m.Sections.GroupBy( t => t.Item1 ) ) {
								var Distinct = g.GroupBy( t => t.Item2 ).Select( x => x.First() ).ToList();
								D[g.Key] = new[] { Distinct.Count, Distinct.Sum( t => t.Item3 ) };
							}
							return D;
						};
						Dictionary<string, int[]> Tally = new Dictionary<string, int[]>();		// meshes differing, count diff sum, bytes diff sum
						int nSize = 0, nMotifExplains = 0;
						int[] nMotifMore = new int[2];
						foreach( MstEntry a in A.Entries.Where( e => e.Ext == "ape" && ByName.ContainsKey( e.Name ) && (Only.Count == 0 || Only.Contains( e.Base )) ).OrderBy( e => e.Name ) ) {
							byte[] da = A.Read( a ), db = B.Read( ByName[a.Name] );
							XbMesh ma = XbMesh.Read( da, A.ApeVersion ), mb = XbMesh.Read( db, B.ApeVersion );
							if( da.Length != db.Length ) nSize++;
							// The motif area's slots (from the first motif to the first register) against the motifs used...
							int[] anSpare = new int[2];
							for( int w = 0; w < 2; w++ ) {
								XbMesh m = w == 0 ? ma : mb;
								var Motifs = m.Sections.Where( t => t.Item1.EndsWith( "motif" ) ).GroupBy( t => t.Item2 ).Select( g => g.First() ).ToList();
								var Regs = m.Sections.Where( t => t.Item1 == "surface registers" || t.Item1 == "light registers" ).ToList();
								if( Motifs.Count == 0 || Regs.Count == 0 ) continue;
								uint nStart = Motifs.Min( t => t.Item2 ), nEnd = Regs.Min( t => t.Item2 );
								anSpare[w] = (int)(nEnd - nStart) / 20 - Motifs.Count;
								if( anSpare[w] > 0 ) nMotifMore[w]++;
							}
							if( da.Length != db.Length && db.Length - da.Length == (anSpare[1] - anSpare[0]) * 20 ) nMotifExplains++;
							Dictionary<string, int[]> ka = Kinds( ma ), kb = Kinds( mb );
							foreach( string k in ka.Keys.Union( kb.Keys ) ) {
								int[] x, y;
								if( !ka.TryGetValue( k, out x ) ) x = new int[2];
								if( !kb.TryGetValue( k, out y ) ) y = new int[2];
								if( Only.Count > 0 ) Console.WriteLine( "  {0} {1,-26} {2,5} x / {3,7} bytes  ->  {4,5} x / {5,7} bytes", a.Base, k, x[0], x[1], y[0], y[1] );
								if( x[0] != y[0] || x[1] != y[1] ) {
									int[] t;
									if( !Tally.TryGetValue( k, out t ) ) Tally[k] = t = new int[3];
									t[0]++; t[1] += y[0] - x[0]; t[2] += y[1] - x[1];
								}
							}
							if( Only.Count > 0 ) {
								Console.WriteLine( "  {0}: {1} -> {2} bytes", a.Base, da.Length, db.Length );
								// The bytes no piece covers (the header aside), in each...
								foreach( var x in new[] { new { M = ma, D = da, N = "first" }, new { M = mb, D = db, N = "second" } } ) {
									bool[] abCovered = new bool[x.D.Length];
									for( int i = 0; i < Math.Min( 128, x.D.Length ); i++ ) abCovered[i] = true;
									foreach( var t in x.M.Sections ) for( int i = (int)t.Item2; i < t.Item2 + t.Item3 && i < x.D.Length; i++ ) abCovered[i] = true;
									List<string> Gaps = new List<string>();
									for( int i = 0; i < x.D.Length; ) {
										if( abCovered[i] ) { i++; continue; }
										int j = i;
										while( j < x.D.Length && !abCovered[j] ) j++;
										string sText = new string( x.D.Skip( i ).Take( Math.Min( 48, j - i ) ).Select( c => c >= 32 && c < 127 ? (char)c : '.' ).ToArray() );
										Gaps.Add( string.Format( "0x{0:x}+{1} \"{2}\"", i, j - i, sText ) );
										i = j;
									}
									Console.WriteLine( "  {0}: not covered: {1}", x.N, string.Join( "; ", Gaps ) );
								}
							}
						}
						Console.WriteLine( "{0} meshes of other sizes; pieces that differ (meshes, count change, bytes change):", nSize );
						Console.WriteLine( "  (motif area: {0} meshes with more slots than motifs used, in the first file {1}; size differences it accounts for: {2} of {3})", nMotifMore[1], nMotifMore[0], nMotifExplains, nSize );
						foreach( var kv in Tally.OrderByDescending( kv => kv.Value[0] ) ) Console.WriteLine( "  {0,-26} {1,5} meshes, {2,7} pieces, {3,9} bytes", kv.Key, kv.Value[0], kv.Value[1], kv.Value[2] );
					}
					return 0;
				}
				case "stripinvert": {
					// Experiment: for clusters of 12+ triangles (up to a size), search for an input order whose NvTriStrip output
					// is the compiled one, by hill climbing from the compiled order (moves and corner rotations; score = output
					// positions that match).  stripinvert <mst> <max tris> <tries> [mesh...]...
					using( Mst A = new Mst( asArgs[1] ) ) {
						int nMaxTris = int.Parse( asArgs[2] ), nTries = int.Parse( asArgs[3] );
						HashSet<string> Only = new HashSet<string>( asArgs.Skip( 4 ), StringComparer.OrdinalIgnoreCase );
						int nClusters = 0, nAlready = 0, nSolved = 0;
						Random Rng = new Random( 1 );
						foreach( MstEntry a in A.Entries.Where( e => e.Ext == "ape" && (Only.Count == 0 || Only.Contains( e.Base )) ).OrderBy( e => e.Name ) ) {
							XbMesh ma = XbMesh.Read( A, a );
							foreach( XbMaterial m in ma.Materials ) {
								foreach( XbCluster c in m.Clusters ) {
									ushort[] anIB = ma.IBs[c.IB];
									// The target: the compiled list's faces (corners as stored) and strips' faces (as sets)...
									List<int[]> TList = new List<int[]>(), TStrip = new List<int[]>();
									for( int t = 0; t < c.ListTriCount; t++ ) { int n = c.ListStart + t * 3; TList.Add( new int[] { anIB[n], anIB[n + 1], anIB[n + 2] } ); }
									foreach( XbStrip St in c.Strips ) {
										for( int t = 0; t < St.TriCount; t++ ) {
											int n = St.Start + t, i0 = anIB[n], i1 = anIB[n + 1], i2 = anIB[n + 2];
											if( i0 == i1 || i1 == i2 || i0 == i2 ) continue;
											TStrip.Add( (t & 1) == 0 ? new int[] { i0, i1, i2 } : new int[] { i1, i0, i2 } );
										}
									}
									int nTris = TList.Count + TStrip.Count;
									if( nTris < 12 || nTris > nMaxTris ) continue;
									nClusters++;
									if( Environment.GetEnvironmentVariable( "UNPASM_OLDSEARCH" ) == null ) {
										if( StripOrder.Solve( TList, TStrip, nTries, nClusters ) != null ) nSolved++;
										continue;
									}
									Func<int[], string> Set = f => string.Join( ",", f.OrderBy( i => i ) );
									Func<int[], string> Exact = f => f[0] + "," + f[1] + "," + f[2];
									List<string> WantList = TList.Select( Exact ).ToList(), WantStrip = TStrip.Select( Set ).ToList();
									Func<List<int[]>, int> Score = P => {
										Dictionary<int, int> First = new Dictionary<int, int>();
										int[] anIn = new int[P.Count * 3];
										for( int t = 0; t < P.Count; t++ ) for( int k = 0; k < 3; k++ ) { int n; if( !First.TryGetValue( P[t][k], out n ) ) { n = t * 3 + k; First[P[t][k]] = n; } anIn[t * 3 + k] = n; }
										Dictionary<int, int> ToVB = First.ToDictionary( kv => kv.Value, kv => kv.Key );
										List<List<int[]>> S;
										List<int[]> L;
										NvStrip.Generate( anIn, 24, 12, out S, out L );
										List<string> GotList = L.Select( f => Exact( f.Select( i => ToVB[i] ).ToArray() ) ).ToList();
										List<string> GotStrip = S.SelectMany( s => s ).Select( f => Set( f.Select( i => ToVB[i] ).ToArray() ) ).ToList();
										int nScore = 0;
										for( int i = 0; i < Math.Min( GotList.Count, WantList.Count ); i++ ) if( GotList[i] == WantList[i] ) nScore++;
										for( int i = 0; i < Math.Min( GotStrip.Count, WantStrip.Count ); i++ ) if( GotStrip[i] == WantStrip[i] ) nScore++;
										return nScore;
									};
									List<int[]> Cur = TStrip.Concat( TList ).Select( f => (int[])f.Clone() ).ToList();
									int nCur = Score( Cur );
									if( nCur == nTris ) { nAlready++; nSolved++; continue; }
									for( int nTry = 0; nTry < nTries && nCur < nTris; nTry++ ) {
										List<int[]> Next = Cur.Select( f => (int[])f.Clone() ).ToList();
										int nMove = Rng.Next( 3 );
										if( nMove == 0 ) {
											int i = Rng.Next( Next.Count ), j = Rng.Next( Next.Count );
											int[] f = Next[i]; Next.RemoveAt( i ); Next.Insert( j, f );
										} else if( nMove == 1 ) {
											int i = Rng.Next( Next.Count ), j = Rng.Next( Next.Count );
											int[] f = Next[i]; Next[i] = Next[j]; Next[j] = f;
										} else {
											int i = Rng.Next( Next.Count );
											// (a list face's corners are known; only strip faces get rotated)
											if( i < TStrip.Count || true ) { int[] f = Next[i]; Next[i] = new[] { f[1], f[2], f[0] }; }
										}
										int nNext = Score( Next );
										if( nNext >= nCur ) { Cur = Next; nCur = nNext; }
									}
									if( nCur == nTris ) nSolved++;
								}
							}
						}
						Console.WriteLine( "{0} clusters of 12-{1} triangles: {2} solved ({3} already the compiled order's own output, {4} by the VB's order alone)", nClusters, nMaxTris, nSolved, nAlready + StripOrder.Already, StripOrder.FromVB );
					}
					return 0;
				}
				case "apestrip": {
					// What the NvTriStrip port makes of a source .ape's materials as written (vertices that are equal in everything
					// as one), beside the lists and strips of the mesh pasm compiled from it: apestrip <.ape file> <raw compiled .ape>
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					XbMesh m = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
					string nl2 = Environment.NewLine;
					for( int nSeg = 0; nSeg < f.Segments.Count; nSeg++ ) {
						ApeSegment Seg = f.Segments[nSeg];
						Dictionary<string, int> Ident = new Dictionary<string, int>();
						Func<ApeVert, int> Id = v => {
							string k = string.Join( " ", new[] { v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z, v.R, v.G, v.B, v.A, v.U[0], v.V[0], v.U[1], v.V[1], v.U[2], v.V[2], v.NumWeights, v.BoneIndex[0], v.BoneIndex[1], v.Weight[0], v.Weight[1] }.Select( x => BitConverter.ToUInt32( BitConverter.GetBytes( x ), 0 ).ToString( "x" ) ) );
							int n;
							if( !Ident.TryGetValue( k, out n ) ) Ident[k] = n = Ident.Count;
							return n;
						};
						for( int k = 0; k < Seg.Materials.Count; k++ ) {
							ApeMaterial Mtl = Seg.Materials[k];
							int nTris = (int)Mtl.NumIndices / 3;
							bool bTwo = Mtl.Layers.Count > 0 && Mtl.Layers[0].TwoSided != 0;
							string sOut = "as a list";
							if( nTris >= 12 && !bTwo ) {
								Dictionary<int, int> First = new Dictionary<int, int>();
								int[] anIn = new int[nTris * 3];
								for( int i = 0; i < nTris * 3; i++ ) { int v = Id( Seg.Verts[(int)Seg.Indices[(int)Mtl.FirstIndex + i]] ), n; if( !First.TryGetValue( v, out n ) ) First[v] = n = i; anIn[i] = n; }
								List<List<int[]>> S;
								List<int[]> L;
								NvStrip.Generate( anIn, 24, 12, out S, out L );
								sOut = string.Format( "{0} list, strips {1}", L.Count, string.Join( ",", S.Select( x => x.Count ) ) );
								if( asArgs.Length > 3 ) {
									Func<int, string> P = i => { Vec3 q = Seg.Verts[(int)Seg.Indices[(int)Mtl.FirstIndex + i]].Pos; return string.Format( "({0:F2} {1:F2} {2:F2})", q.X, q.Y, q.Z ); };
									sOut += nl2 + "    in: " + string.Join( " ", Enumerable.Range( 0, nTris ).Select( t => t + ":" + anIn[t * 3] + "," + anIn[t * 3 + 1] + "," + anIn[t * 3 + 2] ) );
									sOut += nl2 + "    list: " + string.Join( " ", L.Select( x => string.Join( ",", x ) ) );
									foreach( List<int[]> St in S ) sOut += nl2 + "    strip: " + string.Join( " ", St.Select( x => string.Join( ",", x ) ) );
									sOut += nl2 + "    first corners: " + string.Join( " ", Enumerable.Range( 0, nTris ).Select( t => t * 3 + P( t * 3 ) ) );
								}
							}
							Console.WriteLine( "  source seg {0} material {1}: {2} tris{3}, flags {4:x}: {5}", nSeg, k, nTris, bTwo ? " two-sided" : "", Mtl.Flags, sOut );
						}
					}
					for( int nMtl = 0; nMtl < m.Materials.Count; nMtl++ ) foreach( XbCluster c in m.Materials[nMtl].Clusters )
{
						Console.WriteLine( "  compiled seg {0} material {1} LOD {2}: {3} list, strips {4}", c.Seg, nMtl, c.LOD, c.ListTriCount, string.Join( ",", c.Strips.Select( x => x.TriCount ) ) );
						if( asArgs.Length > 3 ) {
							ushort[] anIB = m.IBs[c.IB];
							Console.WriteLine( "    list: {0}", string.Join( " ", Enumerable.Range( 0, c.ListTriCount ).Select( t => anIB[c.ListStart + t * 3] + "," + anIB[c.ListStart + t * 3 + 1] + "," + anIB[c.ListStart + t * 3 + 2] ) ) );
							foreach( XbStrip St in c.Strips ) Console.WriteLine( "    strip: {0}", string.Join( ",", Enumerable.Range( 0, St.TriCount + 2 ).Select( t => anIB[St.Start + t] ) ) );
							HashSet<int> Used = new HashSet<int>( m.Triangles( c ).SelectMany( x => x ) );
							Console.WriteLine( "    vertices: {0}", string.Join( " ", Used.OrderBy( i => i ).Select( i => { Vec3 q = m.GetVertex( c.VB, i ).Pos; return string.Format( "{0}({1:F2} {2:F2} {3:F2})", i, q.X, q.Y, q.Z ); } ) ) );
						}
					}
					return 0;
				}
				case "collcorner": {
					// Each compiled mesh's unstripped list faces against the collision triangles on the same corners: the same first
					// corner (the art's triangle went into both as it was), turned, or wound the other way.  collcorner <raw folder> [mesh...]
					foreach( string sFile in Directory.GetFiles( asArgs[1], "*.ape" ).OrderBy( x => x, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 2 && !asArgs.Skip( 2 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						XbMesh m;
						try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						Dictionary<string, List<XbCollTri>> Coll = new Dictionary<string, List<XbCollTri>>();
						foreach( XbCollTri t in m.CollTris ) { string k = t.Seg + ":" + t.VB + ":" + string.Join( ",", t.Idx.OrderBy( i => i ) ); if( !Coll.ContainsKey( k ) ) Coll[k] = new List<XbCollTri>(); Coll[k].Add( t ); }
						int nSame = 0, nTurned = 0, nFlip = 0, nNone = 0;
						List<string> Per = new List<string>();
						for( int nMtl = 0; nMtl < m.Materials.Count; nMtl++ ) foreach( XbCluster c in m.Materials[nMtl].Clusters ) {
							ushort[] anIB = m.IBs[c.IB];
							int s0 = 0, s1 = 0, s2 = 0;
							for( int t = 0; t < c.ListTriCount; t++ ) {
								int n = c.ListStart + t * 3;
								int[] f = { anIB[n], anIB[n + 1], anIB[n + 2] };
								List<XbCollTri> L;
								if( !Coll.TryGetValue( c.Seg + ":" + c.VB + ":" + string.Join( ",", f.OrderBy( i => i ) ), out L ) ) { nNone++; continue; }
								if( L.Any( x => x.Idx[0] == f[0] && x.Idx[2] == f[1] && x.Idx[1] == f[2] ) ) { nSame++; s0++; }
								else if( L.Any( x => (x.Idx[0] == f[1] && x.Idx[2] == f[2]) || (x.Idx[0] == f[2] && x.Idx[2] == f[0]) ) ) { nTurned++; s1++; }
								else { nFlip++; s2++; }
							}
							if( s1 + s2 > 0 ) Per.Add( string.Format( "mtl {0} seg {1}: {2}/{3}/{4} of {5}+{6}s", nMtl, c.Seg, s0, s1, s2, c.ListTriCount, c.Strips.Count ) );
						}
						Console.WriteLine( "{0}\t{1}\t{2}\t{3}\t{4}\t{5}", sName, nSame, nTurned, nFlip, nNone, string.Join( "; ", Per ) );
					}
					return 0;
				}
				case "striprounds": {
					// Faces in an order through StripSim a round at a time: each round's reset faces (input places), the experiments'
					// worths and the strips committed, as input places.  striprounds a,b,c a,b,c ...  (vertices as given, no renumbering)...
					List<int[]> P = asArgs.Skip( 1 ).Select( x => x.Split( ',' ).Select( int.Parse ).ToArray() ).ToList();
					int[] anFV = P.SelectMany( f => f ).ToArray();
					StripSim Sim = new StripSim { KeepAll = true };
					if( !Sim.Init( anFV, P.Count, anFV.Max() ) ) { Console.WriteLine( "degenerate face" ); return 1; }
					for( int q = 0; ; q++ ) {
						bool bMore = Sim.Round();
						if( Sim.RoundBest < 0 ) break;
						Console.WriteLine( "round {0}: reset {1}; worths {2}; best exp {3}: {4}", q, string.Join( ",", Sim.RoundFaces ), string.Join( " ", Sim.RoundValues.Select( v => v.ToString( "0.##" ) ) ), Sim.RoundBest,
							string.Join( " ", Sim.Strips( Sim.RoundWon ).Select( st => "[" + string.Join( " ", Enumerable.Range( 0, st.Count ).Select( i => st.F[i * 4] >= 0 ? st.F[i * 4].ToString() : "*" ) ) + "]" ) ) );
						if( !bMore ) break;
					}
					return 0;
				}
				case "striptry": {
					// Faces in an order through the NvTriStrip port, as pasm feeds it (each vertex the place of its first corner):
					// striptry a,b,c a,b,c ...  Prints the list and the strips it makes...
					List<int[]> P = asArgs.Skip( 1 ).Select( x => x.Split( ',' ).Select( int.Parse ).ToArray() ).ToList();
					Dictionary<int, int> First = new Dictionary<int, int>();
					int[] anIn = new int[P.Count * 3];
					for( int t = 0; t < P.Count; t++ ) for( int k = 0; k < 3; k++ ) { int n; if( !First.TryGetValue( P[t][k], out n ) ) { n = t * 3 + k; First[P[t][k]] = n; } anIn[t * 3 + k] = n; }
					Dictionary<int, int> ToVB = First.ToDictionary( kv => kv.Value, kv => kv.Key );
					List<List<int[]>> S;
					List<int[]> L;
					NvStrip.Generate( anIn, 24, 12, out S, out L );
					Console.WriteLine( "list: {0}", string.Join( " ", L.Select( f => string.Join( ",", f.Select( i => ToVB[i] ) ) ) ) );
					foreach( List<int[]> St in S ) Console.WriteLine( "strip: {0}", string.Join( " ", St.Select( f => string.Join( ",", f.Select( i => ToVB[i] ) ) ) ) );
					return 0;
				}
				case "stripcheck": {
					// The NvTriStrip port checked against pasm: each cluster of 12+ triangles in the first master file, its
					// triangles in the order unpasm writes them (the compiled order), through the port, against the second
					// file's cluster (list and strips, triangles as corner sets in order).  stripcheck <a> <b> [mesh...]...
					using( Mst A = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						Dictionary<string, MstEntry> ByName = B.Entries.Where( e => e.Ext == "ape" ).ToDictionary( e => e.Name, StringComparer.OrdinalIgnoreCase );
						HashSet<string> Only = new HashSet<string>( asArgs.Skip( 3 ), StringComparer.OrdinalIgnoreCase );
						Func<XbMesh, int, int, string> Corner = ( m, vb, i ) => { XbMesh.Vertex v = m.GetVertex( vb, i ); return string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4},{3:x8},{4:F4},{5:F4}", v.Pos.X, v.Pos.Y, v.Pos.Z, v.ARGB, v.U[0], v.V[0] ); };
						Func<string[], string> SetKey = k => string.Join( "|", k.OrderBy( s => s, StringComparer.Ordinal ) );
						int nClusters = 0, nListOk = 0, nStripOk = 0, nBothOk = 0, nSkipped = 0;
						int nShown = 0;
						foreach( MstEntry a in A.Entries.Where( e => e.Ext == "ape" && ByName.ContainsKey( e.Name ) && (Only.Count == 0 || Only.Contains( e.Base )) ).OrderBy( e => e.Name ) ) {
							XbMesh ma = XbMesh.Read( A, a ), mb = XbMesh.Read( B, ByName[a.Name] );
							if( ma.Materials.Count != mb.Materials.Count ) continue;
							for( int nMtl = 0; nMtl < ma.Materials.Count; nMtl++ ) {
								if( ma.Materials[nMtl].Clusters.Count != mb.Materials[nMtl].Clusters.Count ) { nSkipped++; continue; }
								for( int nCl = 0; nCl < ma.Materials[nMtl].Clusters.Count; nCl++ ) {
									XbCluster ca = ma.Materials[nMtl].Clusters[nCl], cb = mb.Materials[nMtl].Clusters[nCl];
									List<int[]> Ta = ma.Triangles( ca );
									if( Ta.Count < 12 ) continue;
									nClusters++;
									// pasm's abstraction indices: each corner numbered by the first corner with its VB vertex...
									Dictionary<int, int> First = new Dictionary<int, int>();
									List<int> Back = new List<int>();
									int[] anIn = new int[Ta.Count * 3];
									for( int t = 0; t < Ta.Count; t++ ) {
										for( int k = 0; k < 3; k++ ) {
											int n;
											if( !First.TryGetValue( Ta[t][k], out n ) ) { n = t * 3 + k; First[Ta[t][k]] = n; }
											anIn[t * 3 + k] = n;
										}
									}
									Dictionary<int, int> ToVB = First.ToDictionary( kv => kv.Value, kv => kv.Key );
									List<List<int[]>> Strips;
									List<int[]> ListFaces;
									NvStrip.Generate( anIn, 24, 12, out Strips, out ListFaces );
									Func<int[], string> KeyA = f => SetKey( f.Select( i => Corner( ma, ca.VB, ToVB[i] ) ).ToArray() );
									List<string> PList = ListFaces.Select( KeyA ).ToList();
									List<string> PStrips = Strips.SelectMany( s => s ).Select( KeyA ).ToList();
									// The second file's cluster: its list, then its strips' triangles...
									ushort[] anIB = mb.IBs[cb.IB];
									List<string> BList = new List<string>(), BStrips = new List<string>();
									for( int t = 0; t < cb.ListTriCount; t++ ) { int n = cb.ListStart + t * 3; BList.Add( SetKey( new[] { Corner( mb, cb.VB, anIB[n] ), Corner( mb, cb.VB, anIB[n + 1] ), Corner( mb, cb.VB, anIB[n + 2] ) } ) ); }
									foreach( XbStrip St in cb.Strips ) {
										for( int t = 0; t < St.TriCount; t++ ) {
											int n = St.Start + t, i0 = anIB[n], i1 = anIB[n + 1], i2 = anIB[n + 2];
											if( i0 == i1 || i1 == i2 || i0 == i2 ) continue;
											BStrips.Add( SetKey( new[] { Corner( mb, cb.VB, i0 ), Corner( mb, cb.VB, i1 ), Corner( mb, cb.VB, i2 ) } ) );
										}
									}
									bool bList = PList.SequenceEqual( BList ), bStrip = PStrips.SequenceEqual( BStrips );
									if( bList ) nListOk++;
									if( bStrip ) nStripOk++;
									if( bList && bStrip ) nBothOk++;
									else if( nShown++ < 12 ) Console.WriteLine( "  {0} mtl {1} cluster {2}: {3} tris; port list {4} strips {5} ({6}); pasm list {7} strips {8} ({9}); list {10}, strips {11}",
										a.Base, nMtl, nCl, Ta.Count, PList.Count, Strips.Count, PStrips.Count, BList.Count, cb.Strips.Count, BStrips.Count, bList ? "same" : "differs", bStrip ? "same" : "differ" );
								}
							}
						}
						Console.WriteLine( "{0} clusters of 12+ triangles: port and pasm the same {1} (lists {2}, strips {3}); {4} materials skipped (cluster counts differ)", nClusters, nBothOk, nListOk, nStripOk, nSkipped );
					}
					return 0;
				}
				case "tricompare": {
					// Each mesh's drawn triangles, material by material (corners as position, color and UV to 1e-4, normals
					// left out, each triangle rotated to start at its least corner, winding kept), in two master files:
					// the same in order, the same as sets, or not.  tricompare <a> <b> [report] [mesh...]...
					using( Mst A = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						Dictionary<string, MstEntry> ByName = B.Entries.Where( e => e.Ext == "ape" ).ToDictionary( e => e.Name, StringComparer.OrdinalIgnoreCase );
						HashSet<string> Only = new HashSet<string>( asArgs.Skip( 4 ), StringComparer.OrdinalIgnoreCase );
						Func<XbMesh, List<List<string>>> Tris = m => {
							List<List<string>> L = new List<List<string>>();
							foreach( XbMaterial x in m.Materials ) {
								List<string> T = new List<string>();
								foreach( XbCluster c in x.Clusters ) {
									foreach( int[] t in m.Triangles( c ) ) {
										string[] k = t.Select( i => { XbMesh.Vertex v = m.GetVertex( c.VB, i ); return string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4},{3:x8},{4:F4},{5:F4}", v.Pos.X, v.Pos.Y, v.Pos.Z, v.ARGB, v.U[0], v.V[0] ); } ).ToArray();
										int n0 = 0;
										for( int j = 1; j < 3; j++ ) if( string.CompareOrdinal( k[j], k[n0] ) < 0 ) n0 = j;
										T.Add( k[n0] + "|" + k[(n0 + 1) % 3] + "|" + k[(n0 + 2) % 3] );
									}
								}
								L.Add( T );
							}
							return L;
						};
						int nOrder = 0, nSet = 0, nDiffer = 0, nVBOrder = 0;
						int[,] anMtl = new int[2, 3];		// [strips in retail, list only][in order, as a set, differ]...
						// (VB order: every VB's vertices the same in sequence, positions/colour/UVs to 1e-4, normals left out)
						Func<XbMesh, string> VBSeq = m => string.Join( ";", Enumerable.Range( 0, m.VBs.Count ).Select( v => string.Join( "|", Enumerable.Range( 0, m.VBs[v].VtxCount ).Select( i => {
							XbMesh.Vertex x = m.GetVertex( v, i );
							return string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4},{3:x8},{4:F4},{5:F4}", x.Pos.X, x.Pos.Y, x.Pos.Z, x.ARGB, x.U[0], x.V[0] );
						} ) ) ) );
						List<string> Lines = new List<string>();
						foreach( MstEntry a in A.Entries.Where( e => e.Ext == "ape" && ByName.ContainsKey( e.Name ) && (Only.Count == 0 || Only.Contains( e.Base )) ).OrderBy( e => e.Name ) ) {
							XbMesh xa = XbMesh.Read( A, a ), xb = XbMesh.Read( B, ByName[a.Name] );
							List<List<string>> ta = Tris( xa ), tb = Tris( xb );
							if( VBSeq( xa ) == VBSeq( xb ) ) nVBOrder++;
							for( int i = 0; i < Math.Min( ta.Count, tb.Count ); i++ ) {
								int nStrips = xa.Materials[i].Clusters.Any( c => c.StripCount > 0 ) ? 0 : 1;
								// (UNPASM_ORDERDIAG: each material out of order, with where each retail triangle is in the rebuilt list)
								if( Environment.GetEnvironmentVariable( "UNPASM_ORDERDIAG" ) != null && !ta[i].SequenceEqual( tb[i] ) && ta[i].Count == tb[i].Count ) {
									List<string> Rest = tb[i].ToList();
									List<int> Where = new List<int>();
									foreach( string s in ta[i] ) { int n = Rest.IndexOf( s ); Where.Add( n ); if( n >= 0 ) Rest[n] = null; }
									Console.WriteLine( "ORDER {0} mtl {1}: {2} tris, {3}, {4} clusters; rebuilt positions: {5}", a.Base, i, ta[i].Count, nStrips == 0 ? "strips" : "lists", xa.Materials[i].Clusters.Count, string.Join( " ", Where.Take( 40 ) ) );
								}
								if( ta[i].SequenceEqual( tb[i] ) ) anMtl[nStrips, 0]++;
								else if( ta[i].OrderBy( s => s, StringComparer.Ordinal ).SequenceEqual( tb[i].OrderBy( s => s, StringComparer.Ordinal ) ) ) anMtl[nStrips, 1]++;
								else anMtl[nStrips, 2]++;
							}
							bool bOrder = ta.Count == tb.Count && Enumerable.Range( 0, ta.Count ).All( i => ta[i].SequenceEqual( tb[i] ) );
							bool bSet = ta.Count == tb.Count && Enumerable.Range( 0, ta.Count ).All( i => ta[i].OrderBy( s => s, StringComparer.Ordinal ).SequenceEqual( tb[i].OrderBy( s => s, StringComparer.Ordinal ) ) );
							if( Only.Count > 0 && !bOrder ) {
								// Named meshes: each material's first difference, and the triangles from there...
								for( int i = 0; i < Math.Min( ta.Count, tb.Count ); i++ ) {
									int j = 0;
									while( j < ta[i].Count && j < tb[i].Count && ta[i][j] == tb[i][j] ) j++;
									if( j == ta[i].Count && j == tb[i].Count ) continue;
									Console.WriteLine( "{0} mtl {1}: {2} vs {3} triangles, first difference at {4}", a.Base, i, ta[i].Count, tb[i].Count, j );
									for( int k = j; k < j + 6; k++ ) {
										Console.WriteLine( "  {0}: {1}\n     {2}", k, k < ta[i].Count ? ta[i][k] : "-", k < tb[i].Count ? tb[i][k] : "-" );
									}
								}
							}
							if( bOrder ) nOrder++;
							else if( bSet ) { nSet++; Lines.Add( a.Base + " set" ); }
							else { nDiffer++; Lines.Add( a.Base + " differ" ); }
						}
						Console.WriteLine( "{0} meshes: {1} triangles the same in order, {2} the same as sets, {3} differ", nOrder + nSet + nDiffer, nOrder, nSet, nDiffer );
						Console.WriteLine( "  materials with strips: {0} in order, {1} as sets, {2} differ; lists only: {3} in order, {4} as sets, {5} differ", anMtl[0, 0], anMtl[0, 1], anMtl[0, 2], anMtl[1, 0], anMtl[1, 1], anMtl[1, 2] );
						Console.WriteLine( "  VB order: {0} meshes with every VB's vertices in the same sequence (normals left out)", nVBOrder );
						if( asArgs.Length > 3 && asArgs[3] != "-" ) File.WriteAllLines( asArgs[3], Lines );
						Console.WriteLine( "  " + string.Join( ", ", Lines.Take( 60 ) ) );
					}
					return 0;
				}
				case "tridups": {
					// An .ape's triangles that share their corner positions (to 0.1 mm) with another in the same
					// segment: same way round or reversed, same material or not...
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					foreach( ApeSegment s in f.Segments ) {
						Dictionary<string, List<string>> By = new Dictionary<string, List<string>>();
						for( int m = 0; m < s.Materials.Count; m++ ) {
							ApeMaterial Mtl = s.Materials[m];
							for( uint i = Mtl.FirstIndex; i + 2 < Mtl.FirstIndex + Mtl.NumIndices; i += 3 ) {
								string[] c = Enumerable.Range( 0, 3 ).Select( k => { Vec3 p = s.Verts[(int)s.Indices[(int)i + k]].Pos; return string.Format( "{0:F4},{1:F4},{2:F4}", p.X, p.Y, p.Z ); } ).ToArray();
								string sKey = string.Join( "|", c.OrderBy( x => x, StringComparer.Ordinal ) );
								// Winding: the rotation starting at the smallest corner...
								int n0 = Array.IndexOf( c, c.OrderBy( x => x, StringComparer.Ordinal ).First() );
								string sWind = string.CompareOrdinal( c[(n0 + 1) % 3], c[(n0 + 2) % 3] ) < 0 ? "a" : "b";
								List<string> L;
								if( !By.TryGetValue( sKey, out L ) ) By[sKey] = L = new List<string>();
								L.Add( "m" + m + sWind );
							}
						}
						foreach( var p in By.Where( p => p.Value.Count > 1 ).Take( 20 ) ) Console.WriteLine( "seg {0}: {1} : {2}", s.Name, string.Join( " ", p.Value ), p.Key );
						Console.WriteLine( "seg {0}: {1} position sets shared", s.Name, By.Count( p => p.Value.Count > 1 ) );
					}
					return 0;
				}
				case "vbdiff": {
					// A mesh's VB vertices in two master files as multisets (position, normal, color, UVs): the ones
					// only one has...
					using( Mst A = new Mst( asArgs[1] ) )
					using( Mst B = new Mst( asArgs[2] ) ) {
						XbMesh ma = XbMesh.Read( A, A.Find( asArgs[3] + ".ape" ) ), mb = XbMesh.Read( B, B.Find( asArgs[3] + ".ape" ) );
						Func<XbMesh, int, int, string> Key = ( m, v, i ) => {
							XbMesh.Vertex x = m.GetVertex( v, i );
							// (UNPASM_NONORMAL: normals left out, positions to the bit, as vbcompare...)
							if( Environment.GetEnvironmentVariable( "UNPASM_NONORMAL" ) != null ) {
								return string.Format( System.Globalization.CultureInfo.InvariantCulture, "pos {0:R},{1:R},{2:R} c {3:x8} uv {4:R},{5:R} uv1 {6:R},{7:R}", x.Pos.X, x.Pos.Y, x.Pos.Z, x.ARGB, x.U[0], x.V[0], x.U[1], x.V[1] );
							}
							return string.Format( "pos {0:F4},{1:F4},{2:F4} n {3:F3},{4:F3},{5:F3} c {6:x8} uv {7:F4},{8:F4}", x.Pos.X, x.Pos.Y, x.Pos.Z, x.Norm.X, x.Norm.Y, x.Norm.Z, x.ARGB, x.U[0], x.V[0] );
						};
						for( int v = 0; v < Math.Min( ma.VBs.Count, mb.VBs.Count ); v++ ) {
							List<string> La = Enumerable.Range( 0, ma.VBs[v].VtxCount ).Select( i => Key( ma, v, i ) ).ToList();
							List<string> Lb = Enumerable.Range( 0, mb.VBs[v].VtxCount ).Select( i => Key( mb, v, i ) ).ToList();
							List<string> OnlyA = La.ToList();
							List<string> OnlyB = new List<string>();
							foreach( string s in Lb ) if( !OnlyA.Remove( s ) ) OnlyB.Add( s );
							Console.WriteLine( "VB {0}: {1} vs {2}; only in the first {3}, only in the second {4}", v, La.Count, Lb.Count, OnlyA.Count, OnlyB.Count );
							foreach( string s in OnlyA.Take( 16 ) ) Console.WriteLine( "  first #{0}: {1}", La.IndexOf( s ), s );
							foreach( string s in OnlyB.Take( 16 ) ) Console.WriteLine( "  second #{0}: {1}", Lb.IndexOf( s ), s );
						}
					}
					return 0;
				}
				case "vbdups": {
					// Vertices of one VB that are the same in everything pasm welds on (position, normal, color, UVs)...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						foreach( string sName in asArgs.Skip( 2 ) ) {
							XbMesh Mesh = XbMesh.Read( Master, Master.Find( sName + ".ape" ) );
							for( int v = 0; v < Mesh.VBs.Count; v++ ) {
								Dictionary<string, List<int>> Seen = new Dictionary<string, List<int>>();
								for( int i = 0; i < Mesh.VBs[v].VtxCount; i++ ) {
									XbMesh.Vertex x = Mesh.GetVertex( v, i );
									string sKey = string.Format( "{0:R},{1:R},{2:R}|{3:R},{4:R},{5:R}|{6:x8}|{7:R},{8:R}|{9:R},{10:R}", x.Pos.X, x.Pos.Y, x.Pos.Z, x.Norm.X, x.Norm.Y, x.Norm.Z, x.ARGB, x.U[0], x.V[0], x.U[1], x.V[1] );
									List<int> L;
									if( !Seen.TryGetValue( sKey, out L ) ) Seen[sKey] = L = new List<int>();
									L.Add( i );
								}
								var Dups = Seen.Values.Where( l => l.Count > 1 ).ToList();
								Console.WriteLine( "{0} VB {1}: {2} verts, {3} sets of duplicates ({4} extra){5}", sName, v, Mesh.VBs[v].VtxCount, Dups.Count, Dups.Sum( l => l.Count - 1 ),
									Dups.Count > 0 ? ": " + string.Join( " ", Dups.Take( 6 ).Select( l => "[" + string.Join( ",", l ) + "]" ) ) : "" );
							}
						}
					}
					return 0;
				}
				case "apeext": {
					// The corners of an .ape's triangles nearest one side of its box: apeext <ape> <axis 0-2> <min|max> [count]:
					// value (R), float steps from the extreme, segment, material, flags, collision, triangle, zero area or not...
					ApeFile F = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					int nAx = int.Parse( asArgs[2] );
					bool bMin = asArgs[3] == "min";
					int nShow = asArgs.Length > 4 ? int.Parse( asArgs[4] ) : 12;
					List<Tuple<float, string>> All = new List<Tuple<float, string>>();
					Func<Vec3, float> Ax = p => nAx == 0 ? p.X : nAx == 1 ? p.Y : p.Z;
					for( int s = 0; s < F.Segments.Count; s++ ) {
						ApeSegment Seg = F.Segments[s];
						for( int i = 0; i < Seg.Materials.Count; i++ ) {
							ApeMaterial m = Seg.Materials[i];
							for( uint k = m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
								Vec3 a = Seg.Verts[(int)Seg.Indices[(int)k]].Pos, b = Seg.Verts[(int)Seg.Indices[(int)k + 1]].Pos, c = Seg.Verts[(int)Seg.Indices[(int)k + 2]].Pos;
								double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
								double cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
								double fArea = Math.Sqrt( cx * cx + cy * cy + cz * cz ) * 0.5;
								for( int j = 0; j < 3; j++ ) {
									int nV = (int)Seg.Indices[(int)k + j];
									All.Add( Tuple.Create( Ax( Seg.Verts[nV].Pos ), string.Format( "seg {0} mtl {1} (flags 0x{2:x} coll 0x{3:x}) tri {4} corner {5} vert {6} area {7:R}", s, i, m.Flags, m.Commands.CollMask, (k - m.FirstIndex) / 3, j, nV, fArea ) ) );
								}
							}
						}
					}
					All = (bMin ? All.OrderBy( t => t.Item1 ) : All.OrderByDescending( t => t.Item1 )).ToList();
					float fEnd = All[0].Item1;
					foreach( var t in All.Take( nShow ) ) {
						int nSteps = BitConverter.ToInt32( BitConverter.GetBytes( t.Item1 ), 0 ) - BitConverter.ToInt32( BitConverter.GetBytes( fEnd ), 0 );
						Console.WriteLine( "{0:R}\t{1}\t{2}", t.Item1, nSteps, t.Item2 );
					}
					return 0;
				}
				case "mtlemu": {
					// A material's average position as pasm sums it from the source (MLMaterial::CalculateBoundingSphere over the tri
					// container's Kong corners: each triangle's three in the .ape's order, x87 float adds, times fl(1/n)), per .ape
					// material, beside the compiled materials' stored averages: mtlemu <ape> <raw compiled .ape>...
					ApeFile F = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					XbMesh Raw = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
					for( int nM = 0; nM < Raw.Materials.Count; nM++ ) {
						Vec3 a = Raw.Materials[nM].AveragePos;
						Console.WriteLine( "compiled mtl {0}: {1} clusters, stored {2:R} {3:R} {4:R}  ({5:X8} {6:X8} {7:X8})", nM, Raw.Materials[nM].Clusters.Count, a.X, a.Y, a.Z,
							BitConverter.ToUInt32( BitConverter.GetBytes( a.X ), 0 ), BitConverter.ToUInt32( BitConverter.GetBytes( a.Y ), 0 ), BitConverter.ToUInt32( BitConverter.GetBytes( a.Z ), 0 ) );
					}
					for( int nS = 0; nS < F.Segments.Count; nS++ ) {
						ApeSegment Seg = F.Segments[nS];
						for( int nM = 0; nM < Seg.Materials.Count; nM++ ) {
							ApeMaterial m = Seg.Materials[nM];
							bool bTwo = m.Layers.Count > 0 && m.Layers[0].TwoSided != 0;
							float fX = 0, fY = 0, fZ = 0;
							int n = 0;
							for( int k = (int)m.FirstIndex; k < m.FirstIndex + m.NumIndices; k++ ) { Vec3 p = Seg.Verts[(int)Seg.Indices[k]].Pos; fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); n++; }
							float fBX = fX, fBY = fY, fBZ = fZ;
							int nB = n;
							if( bTwo ) for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) foreach( int j in new[] { 1, 0, 2 } ) { Vec3 p = Seg.Verts[(int)Seg.Indices[k + j]].Pos; fBX = (float)(fBX + p.X); fBY = (float)(fBY + p.Y); fBZ = (float)(fBZ + p.Z); nB++; }
							if( n == 0 ) continue;
							float fI = (float)(1f / (float)n), fIB = (float)(1f / (float)nB);
							Console.WriteLine( "ape seg {0} mtl {1} lod {2}{3}: {4} corners, sum {5:R} {6:R} {7:R}{8}", nS, nM, m.LODIndex, bTwo ? " two-sided" : "", n, (float)(fX * fI), (float)(fY * fI), (float)(fZ * fI),
								bTwo ? string.Format( "; with back faces {0}: {1:R} {2:R} {3:R}", nB, (float)(fBX * fIB), (float)(fBY * fIB), (float)(fBZ * fIB) ) : "" );
						}
					}
					return 0;
				}
				case "segtrace": {
					// The running sum of a segment's corners (Kong order, as ComputeSegBoundingSphereFromKongTris), per material: the sum
					// at its start and end and the smallest and largest magnitude it passes per axis, with the float step of those, in
					// steps of the final sum and of the centre: a reorder inside a material moves the sum by multiples of the step the
					// running sum has there (its rounding), so where every material's step is coarse the centre's fine offset is fixed
					// by the positions.  segtrace <ape> <seg> [<want x> <want y> <want z>]...
					ApeFile F = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					ApeSegment Seg = F.Segments[int.Parse( asArgs[2] )];
					Func<float, double> Ulp = v => { float a = Math.Abs( v ); if( a == 0 ) return Math.Pow( 2, -149 ); int e = (int)Math.Floor( Math.Log( a, 2 ) ); if( Math.Pow( 2, e ) > a ) e--; if( Math.Pow( 2, e + 1 ) <= a ) e++; return Math.Pow( 2, e - 23 ); };
					List<List<Vec3>> Per = new List<List<Vec3>>();
					foreach( ApeMaterial m in Seg.Materials ) { List<Vec3> L = new List<Vec3>(); Decompile.MtlCorners( Seg, m, L ); Per.Add( L ); }
					int nAll = Per.Sum( L => L.Count );
					float fR = IntelSse.Rcp( (float)nAll );
					float[] P = new float[3];
					double[] E = new double[3];
					List<string> Lines = new List<string>();
					for( int k = 0; k < Per.Count; k++ ) {
						float[] P0 = (float[])P.Clone(), Mn = { float.MaxValue, float.MaxValue, float.MaxValue }, Mx = new float[3];
						foreach( Vec3 p in Per[k] ) {
							float[] q = { p.X, p.Y, p.Z };
							for( int j = 0; j < 3; j++ ) { P[j] = (float)(P[j] + q[j]); E[j] += q[j]; float a = Math.Abs( P[j] ); Mn[j] = Math.Min( Mn[j], a ); Mx[j] = Math.Max( Mx[j], a ); }
						}
						Lines.Add( string.Format( "  mtl {0} ({1} corners): " + string.Join( "; ", Enumerable.Range( 0, 3 ).Select( j => string.Format( "{0} {1:G6} -> {2:G6}, |run| {3:G4}..{4:G4}, step {5:G3}", "xyz"[j], P0[j], P[j], Mn[j], Mx[j], Ulp( Mx[j] ) ) ) ), k, Per[k].Count ) );
					}
					Console.WriteLine( "{0} seg {1}: {2} materials, {3} corners; final sum {4:R} {5:R} {6:R}, exact {7:R} {8:R} {9:R}; centre {10:R} {11:R} {12:R}", Path.GetFileName( asArgs[1] ), asArgs[2], Per.Count, nAll, P[0], P[1], P[2], E[0], E[1], E[2], (float)(P[0] * fR), (float)(P[1] * fR), (float)(P[2] * fR) );
					for( int j = 0; j < 3; j++ ) Console.WriteLine( "  {0}: final sum's step {1:G3} (centre step {2:G3}); float sum - exact = {3:G4} = {4:F1} final-sum steps", "xyz"[j], Ulp( P[j] ), Ulp( (float)(P[j] * fR) ), P[j] - E[j], (P[j] - E[j]) / Ulp( P[j] ) );
					if( asArgs.Length > 5 ) {
						float[] W = { float.Parse( asArgs[3], System.Globalization.CultureInfo.InvariantCulture ), float.Parse( asArgs[4], System.Globalization.CultureInfo.InvariantCulture ), float.Parse( asArgs[5], System.Globalization.CultureInfo.InvariantCulture ) };
						for( int j = 0; j < 3; j++ ) {
							// (the sums that give the wanted centre)
							List<float> Ok = new List<float>();
							float s0 = (float)(W[j] / fR);
							for( int d = -40; d <= 40; d++ ) { float s = Decompile.StepFloat( s0, d ); if( (float)(s * fR) == W[j] ) Ok.Add( s ); }
							Console.WriteLine( "  {0}: sums giving the wanted centre {1}; from the float sum now {2} steps, from the exact {3:F1}", "xyz"[j], Ok.Count == 0 ? "none" : Ok.Min().ToString( "R" ) + ".." + Ok.Max().ToString( "R" ),
								Ok.Count == 0 ? "-" : ((Ok.Min() - P[j]) / Ulp( P[j] )).ToString( "F0" ) + ".." + ((Ok.Max() - P[j]) / Ulp( P[j] )).ToString( "F0" ), Ok.Count == 0 ? 0 : (Ok.Min() - E[j]) / Ulp( P[j] ) );
						}
					}
					foreach( string s in Lines ) Console.WriteLine( s );
					return 0;
				}
				case "segmtlperm": {
					// Which orders of a segment's materials give the compiled segment centre (average spheres only): every order of the
					// .ape segment's materials, put through AddMatToSeg's sort (opaque before translucent, then by order number), each
					// distinct Kong order summed as pasm sums it; "keeps" = the meshes' materials still met first in the same order
					// (AllocateMLMaterial walks segments and their Kong materials in turn, so the compiled material order holds)...
					// segmtlperm <APE folder> <folder of raw compiled .ape> [mesh...]
					HashSet<int> Transl = new HashSet<int> { 2, 5, 8, 16, 18, 20, 21, 22, 23, 29, 30, 31 };
					Func<float, float, long> St = ( x, y ) => { long ix = BitConverter.ToInt32( BitConverter.GetBytes( x ), 0 ), iy = BitConverter.ToInt32( BitConverter.GetBytes( y ), 0 ); if( ix < 0 ) ix = int.MinValue - ix; if( iy < 0 ) iy = int.MinValue - iy; return ix - iy; };
					Func<List<ApeMaterial>, List<ApeMaterial>> KongSort = Ms => {
						List<ApeMaterial> L = new List<ApeMaterial>();
						foreach( ApeMaterial m in Ms ) {
							bool bT = Transl.Contains( m.Commands.ShaderNum );
							int nAt = L.Count;
							for( int j = 0; j < L.Count; j++ ) {
								bool bTT = Transl.Contains( L[j].Commands.ShaderNum );
								if( bT ? (bTT && m.Commands.OrderNum > L[j].Commands.OrderNum) : (bTT || m.Commands.OrderNum > L[j].Commands.OrderNum) ) { nAt = j; break; }
							}
							L.Insert( nAt, m );
						}
						return L;
					};
					foreach( string sFile in Directory.GetFiles( asArgs[2], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
						string sName = Path.GetFileNameWithoutExtension( sFile );
						if( asArgs.Length > 3 && !asArgs.Skip( 3 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
						string sApe = Path.Combine( asArgs[1], sName + ".ape" );
						if( !File.Exists( sApe ) ) continue;
						XbMesh m;
						try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
						ApeFile f = ApeFile.Read( File.ReadAllBytes( sApe ) );
						if( f.Segments.Count != m.Segs.Count ) continue;
						// (the meshes' materials in the order first met, by kind)
						Func<int, List<ApeMaterial>, List<string>> FirstMet = ( nSegAt, KOrder ) => {
							List<string> Seen = new List<string>();
							for( int s = 0; s < f.Segments.Count; s++ ) foreach( ApeMaterial a in (s == nSegAt ? KOrder : KongSort( f.Segments[s].Materials )) ) { string k = LmData._KindKey( a ); if( !Seen.Contains( k ) ) Seen.Add( k ); }
							return Seen;
						};
						for( int nSeg = 0; nSeg < m.Segs.Count; nSeg++ ) {
							ApeSegment Seg = f.Segments[nSeg];
							int n = Seg.Materials.Count;
							if( n < 2 || n > 8 ) continue;
							List<Vec3> C0 = new List<Vec3>();
							List<ApeMaterial> K0 = KongSort( Seg.Materials );
							foreach( ApeMaterial a in K0 ) Decompile.MtlCorners( Seg, a, C0 );
							if( C0.Count == 0 ) continue;
							Vec3 c; float fR; bool bBox;
							PasmSphere.Segment( C0, out c, out fR, out bBox );
							if( bBox ) continue;
							Vec3 w = m.Segs[nSeg].Sphere.Pos;
							if( c.X == w.X && c.Y == w.Y && c.Z == w.Z ) continue;
							string sFirst0 = string.Join( "\n", FirstMet( -1, null ) );
							HashSet<string> Done = new HashSet<string>();
							int nOrders = 0, nHit = 0, nHitKeep = 0, nKeep = 0;
							List<string> Ex = new List<string>();
							int[] P = Enumerable.Range( 0, n ).ToArray();
							Func<bool> Next = () => { int i = n - 2; while( i >= 0 && P[i] >= P[i + 1] ) i--; if( i < 0 ) return false; int j = n - 1; while( P[j] <= P[i] ) j--; int t = P[i]; P[i] = P[j]; P[j] = t; Array.Reverse( P, i + 1, n - i - 1 ); return true; };
							do {
								List<ApeMaterial> K = KongSort( P.Select( i => Seg.Materials[i] ).ToList() );
								string sKey = string.Join( ",", K.Select( a => Seg.Materials.IndexOf( a ) ) );
								if( !Done.Add( sKey ) ) continue;
								nOrders++;
								bool bKeep = string.Join( "\n", FirstMet( nSeg, K ) ) == sFirst0;
								if( bKeep ) nKeep++;
								List<Vec3> C = new List<Vec3>();
								foreach( ApeMaterial a in K ) Decompile.MtlCorners( Seg, a, C );
								Vec3 cc = PasmSphere.Average( C );
								if( cc.X == w.X && cc.Y == w.Y && cc.Z == w.Z ) { nHit++; if( bKeep ) { nHitKeep++; if( Ex.Count < 6 ) Ex.Add( sKey ); } }
							} while( Next() );
							Console.WriteLine( "{0} seg {1}: {2} materials, now {3} steps {4} {5} {6}; Kong orders {7}, keeping the material order {8}; giving the centre {9}, of them keeping {10}{11}",
								sName, nSeg, n, string.Join( ",", K0.Select( a => Seg.Materials.IndexOf( a ) ) ), St( c.X, w.X ), St( c.Y, w.Y ), St( c.Z, w.Z ), nOrders, nKeep, nHit, nHitKeep, Ex.Count > 0 ? ": " + string.Join( " ", Ex ) : "" );
						}
					}
					return 0;
				}
				case "samelists": {
					// samelists <raw compiled .ape> <raw compiled .ape>: the materials of one that are the other's, list for list and place for place (Sibling.cs)...
					XbMesh a = XbMesh.Read( File.ReadAllBytes( asArgs[1] ), uint.MaxValue ), b = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
					for( int i = 0; i < a.Materials.Count; i++ ) Console.WriteLine( "material {0} ({1} lists): {2}", i, a.Materials[i].Clusters.Count, string.Join( " ", Enumerable.Range( 0, b.Materials.Count ).Where( j => Decompile.SameLists( a, a.Materials[i], b, b.Materials[j] ) ) ) );
					for( int i = 0; i < Math.Min( a.Materials.Count, b.Materials.Count ); i++ ) {
						XbMaterial p = a.Materials[i], q = b.Materials[i];
						Console.WriteLine( "material {0} averages {1:R} {2:R} {3:R} / {4:R} {5:R} {6:R}", i, p.AveragePos.X, p.AveragePos.Y, p.AveragePos.Z, q.AveragePos.X, q.AveragePos.Y, q.AveragePos.Z );
						for( int c = 0; c < Math.Min( p.Clusters.Count, q.Clusters.Count ); c++ ) {
							List<int[]> P = a.Triangles( p.Clusters[c] ), Q = b.Triangles( q.Clusters[c] );
							Func<XbMesh, int, int[], string> Key = ( m, vb, t ) => string.Join( ";", t.Select( v => { Vec3 u = m.GetVertex( vb, v ).Pos; return u.X.ToString( "R" ) + "," + u.Y.ToString( "R" ) + "," + u.Z.ToString( "R" ); } ).OrderBy( z => z, StringComparer.Ordinal ) );
							List<string> KP = P.Select( t => Key( a, p.Clusters[c].VB, t ) ).ToList(), KQ = Q.Select( t => Key( b, q.Clusters[c].VB, t ) ).ToList();
							Console.WriteLine( "  list {0} seg {1}/{2}: {3}L {4}S / {5}L {6}S, faces {7} / {8}, of one's in the other {9}, at the same place {10}", c, p.Clusters[c].Seg, q.Clusters[c].Seg, p.Clusters[c].ListTriCount, p.Clusters[c].StripCount, q.Clusters[c].ListTriCount, q.Clusters[c].StripCount, P.Count, Q.Count, KP.Count( z => KQ.Contains( z ) ), Enumerable.Range( 0, Math.Min( KP.Count, KQ.Count ) ).Count( z => KP[z] == KQ[z] ) );
						}
					}
					return 0;
				}
				case "segsplit": {
					// segsplit <file.ape> <raw compiled .ape> <seg> [n]: the segment's centre where one material's triangles past a place go after a later material (two Kong
					// materials of one compiled one), every place and split: the nearest n...
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					XbMesh m = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
					int nSeg = int.Parse( asArgs[3] );
					ApeSegment Seg = f.Segments[nSeg];
					Vec3 w = m.Segs[nSeg].Sphere.Pos;
					List<List<Vec3>> C = new List<List<Vec3>>();
					foreach( ApeMaterial a in Decompile.KongMtls( Seg ) ) { List<Vec3> L = new List<Vec3>(); Decompile.MtlCorners( Seg, a, L ); C.Add( L ); }
					Func<float, float, long> St = ( x, y ) => Decompile.FSteps( x, y );
					List<KeyValuePair<long, string>> Out = new List<KeyValuePair<long, string>>();
					for( int u = 0; u < C.Count; u++ ) for( int p = u + 1; p < C.Count; p++ ) for( int t = 0; t < C[u].Count; t += 3 ) {
						List<Vec3> All = new List<Vec3>();
						for( int k = 0; k < C.Count; k++ ) { All.AddRange( k == u ? C[k].Take( t ) : C[k] ); if( k == p ) All.AddRange( C[u].Skip( t ) ); }
						Vec3 c = PasmSphere.Average( All );
						long x = St( c.X, w.X ), y = St( c.Y, w.Y ), z = St( c.Z, w.Z );
						Out.Add( new KeyValuePair<long, string>( Math.Abs( x ) + Math.Abs( y ) + Math.Abs( z ), string.Format( "material {0} from triangle {1} of {2} after {3}: {4} {5} {6}", u, t / 3, C[u].Count / 3, p, x, y, z ) ) );
					}
					Console.WriteLine( "{0} ways", Out.Count );
					foreach( var q in Out.OrderBy( q => q.Key ).Take( asArgs.Length > 4 ? int.Parse( asArgs[4] ) : 12 ) ) Console.WriteLine( "  " + q.Value );
					return 0;
				}
				case "segrand": {
					// A segment's sphere centre as pasm sums it (ApeToKongFormat.cpp ComputeSegBoundingSphereFromKongTris: every corner
					// in Kong order, materials in turn, a two-sided material's turned copies after its own, times rcp of the count),
					// and which orders give a wanted centre: segrand <ape> <seg> <x> <y> <z> [draws]: per material, random shuffles of
					// its triangles / turns / both, and every single swap, move and turn of its triangles; then all materials at once...
					ApeFile F = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					int nSeg = int.Parse( asArgs[2] );
					Func<string, float> Fl = s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture );
					float fWX = Fl( asArgs[3] ), fWY = Fl( asArgs[4] ), fWZ = Fl( asArgs[5] );
					int nDraws = asArgs.Length > 6 ? int.Parse( asArgs[6] ) : 20000;
					ApeSegment Seg = F.Segments[nSeg];
					int nMtls = Seg.Materials.Count;
					// (each material's triangles as corner index triples...)
					List<List<int[]>> Tris = new List<List<int[]>>();
					List<bool> Two = new List<bool>();
					foreach( ApeMaterial m in Seg.Materials ) {
						List<int[]> L = new List<int[]>();
						for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) L.Add( new int[] { (int)Seg.Indices[k], (int)Seg.Indices[k + 1], (int)Seg.Indices[k + 2] } );
						Tris.Add( L );
						Two.Add( m.Layers.Count > 0 && m.Layers[0].TwoSided != 0 );
					}
					int nCorners = 0;
					for( int i = 0; i < nMtls; i++ ) nCorners += Tris[i].Count * (Two[i] ? 6 : 3);
					float fR = IntelSse.Rcp( (float)nCorners );
					// (the sum: a running float per axis...)
					int[] anLo = new int[3], anHi = new int[3];
					Func<float, float, int> Steps = ( a, b ) => BitConverter.ToInt32( BitConverter.GetBytes( a ), 0 ) - BitConverter.ToInt32( BitConverter.GetBytes( b ), 0 );
					Func<List<List<int[]>>, int> Hit = T => {
						float fX = 0, fY = 0, fZ = 0;
						for( int i = 0; i < T.Count; i++ ) {
							foreach( int[] t in T[i] ) foreach( int v in t ) { Vec3 p = Seg.Verts[v].Pos; fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
							if( Two[i] ) foreach( int[] t in T[i] ) foreach( int v in new int[] { t[1], t[0], t[2] } ) { Vec3 p = Seg.Verts[v].Pos; fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
						}
						int[] anS = { Steps( (float)(fX * fR), fWX ), Steps( (float)(fY * fR), fWY ), Steps( (float)(fZ * fR), fWZ ) };
						for( int j = 0; j < 3; j++ ) { anLo[j] = Math.Min( anLo[j], anS[j] ); anHi[j] = Math.Max( anHi[j], anS[j] ); }
						return ((float)(fX * fR) == fWX ? 1 : 0) | ((float)(fY * fR) == fWY ? 2 : 0) | ((float)(fZ * fR) == fWZ ? 4 : 0);
					};
					Func<List<List<int[]>>, List<List<int[]>>> Copy = T => T.Select( L => L.Select( t => (int[])t.Clone() ).ToList() ).ToList();
					for( int j = 0; j < 3; j++ ) { anLo[j] = int.MaxValue; anHi[j] = int.MinValue; }
					int nBase = Hit( Tris );
					Console.WriteLine( "{0} seg {1}: {2} materials, {3} corners; axes right now: {4}{5}{6} (steps {7} {8} {9})", Path.GetFileName( asArgs[1] ), nSeg, nMtls, nCorners, (nBase & 1) != 0 ? "x" : "-", (nBase & 2) != 0 ? "y" : "-", (nBase & 4) != 0 ? "z" : "-", anLo[0], anLo[1], anLo[2] );
					Random Rnd = new Random( 12345 );
					Action<List<int[]>> Shuffle = L => { for( int k = L.Count - 1; k > 0; k-- ) { int j = Rnd.Next( k + 1 ); int[] t = L[k]; L[k] = L[j]; L[j] = t; } };
					Action<List<int[]>> Turn = L => { for( int k = 0; k < L.Count; k++ ) { int r = Rnd.Next( 3 ); int[] t = L[k]; L[k] = new int[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] }; } };
					Func<string, Action<List<List<int[]>>>, string> Draw = ( sWhat, Change ) => {
						int[] anAx = new int[8];
						for( int j = 0; j < 3; j++ ) { anLo[j] = int.MaxValue; anHi[j] = int.MinValue; }
						for( int d = 0; d < nDraws; d++ ) { List<List<int[]>> T = Copy( Tris ); Change( T ); anAx[Hit( T )]++; }
						int nX = 0, nY = 0, nZ = 0;
						for( int b = 0; b < 8; b++ ) { if( (b & 1) != 0 ) nX += anAx[b]; if( (b & 2) != 0 ) nY += anAx[b]; if( (b & 4) != 0 ) nZ += anAx[b]; }
						return string.Format( "{0}: all {1}, x {2} y {3} z {4} (steps from the centre {5}..{6} {7}..{8} {9}..{10})", sWhat, anAx[7], nX, nY, nZ, anLo[0], anHi[0], anLo[1], anHi[1], anLo[2], anHi[2] );
					};
					for( int i = 0; i < nMtls; i++ ) {
						int ii = i;
						ApeMaterial m = Seg.Materials[i];
						Console.WriteLine( "  mtl {0}: {1} triangles, flags 0x{2:x}, two-sided {3}, coll 0x{4:x}", i, Tris[i].Count, m.Flags, Two[i] ? 1 : 0, m.Commands.CollMask );
						if( Tris[i].Count < 2 ) continue;
						Console.WriteLine( "    {0}; {1}; {2}", Draw( "shuffled", T => Shuffle( T[ii] ) ), Draw( "turned", T => Turn( T[ii] ) ), Draw( "both", T => { Shuffle( T[ii] ); Turn( T[ii] ); } ) );
						// (single changes: swaps, moves, turns...)
						int nSw = 0, nSwAll = 0, nMv = 0, nMvAll = 0, nTu = 0;
						List<string> Ex = new List<string>();
						int n = Tris[i].Count;
						if( n <= 400 ) {
							for( int a = 0; a < n; a++ ) for( int b = a + 1; b < n; b++ ) {
								List<List<int[]>> T = Copy( Tris ); int[] t = T[i][a]; T[i][a] = T[i][b]; T[i][b] = t; nSwAll++;
								if( Hit( T ) == 7 ) { nSw++; if( Ex.Count < 6 ) Ex.Add( "swap " + a + "," + b ); }
							}
							for( int a = 0; a < n; a++ ) for( int b = 0; b < n; b++ ) {
								if( a == b || b == a + 1 ) continue;
								List<List<int[]>> T = Copy( Tris ); int[] t = T[i][a]; T[i].RemoveAt( a ); T[i].Insert( b, t ); nMvAll++;
								if( Hit( T ) == 7 ) { nMv++; if( Ex.Count < 12 ) Ex.Add( "move " + a + "->" + b ); }
							}
						}
						for( int a = 0; a < n; a++ ) for( int r = 1; r < 3; r++ ) {
							List<List<int[]>> T = Copy( Tris ); int[] t = T[i][a]; T[i][a] = new int[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] };
							if( Hit( T ) == 7 ) { nTu++; if( Ex.Count < 18 ) Ex.Add( "turn " + a + "/" + r ); }
						}
						Console.WriteLine( "    single changes giving the centre: swaps {0} of {1}, moves {2} of {3}, turns {4} of {5}{6}", nSw, nSwAll, nMv, nMvAll, nTu, n * 2, Ex.Count > 0 ? ": " + string.Join( " ", Ex ) : "" );
					}
					Console.WriteLine( "  {0}", Draw( "every material shuffled", T => { foreach( var L in T ) Shuffle( L ); } ) );
					Console.WriteLine( "  {0}", Draw( "every material shuffled and turned", T => { foreach( var L in T ) { Shuffle( L ); Turn( L ); } } ) );
					if( nMtls > 1 && nMtls <= 8 ) {
						// (the materials' order: every permutation...)
						int nPerm = 0, nPermHit = 0;
						List<string> PEx = new List<string>();
						Action<int[], int> Perm = null;
						Perm = ( P, k ) => {
							if( k == P.Length ) {
								nPerm++;
								List<List<int[]>> T = P.Select( x => Tris[x] ).ToList();
								List<bool> TwoWas = new List<bool>( Two );
								for( int x = 0; x < P.Length; x++ ) Two[x] = TwoWas[P[x]];
								if( Hit( T ) == 7 ) { nPermHit++; if( PEx.Count < 8 ) PEx.Add( string.Join( ",", P ) ); }
								for( int x = 0; x < P.Length; x++ ) Two[x] = TwoWas[x];
								return;
							}
							for( int j = k; j < P.Length; j++ ) { int t = P[k]; P[k] = P[j]; P[j] = t; Perm( P, k + 1 ); t = P[k]; P[k] = P[j]; P[j] = t; }
						};
						Perm( Enumerable.Range( 0, nMtls ).ToArray(), 0 );
						Console.WriteLine( "  material orders giving the centre: {0} of {1}{2}", nPermHit, nPerm, PEx.Count > 0 ? ": " + string.Join( " ", PEx ) : "" );
					}
					return 0;
				}
				case "mtlbox": {
					// The materials of a decompiled .wld / .ape with triangles in a box (x0 y0 z0 x1 y1 z1): segment, index,
					// shader, layers used, textures, triangles inside...
					ApeFile F = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					float[] b = asArgs.Skip( 2 ).Take( 6 ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
					for( int s = 0; s < F.Segments.Count; s++ ) {
						ApeSegment Seg = F.Segments[s];
						for( int i = 0; i < Seg.Materials.Count; i++ ) {
							ApeMaterial m = Seg.Materials[i];
							int nIn = 0;
							for( uint k = m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
								float fX = 0, fY = 0, fZ = 0;
								for( int j = 0; j < 3; j++ ) { Vec3 p = Seg.Verts[(int)Seg.Indices[(int)(k + j)]].Pos; fX += p.X / 3; fY += p.Y / 3; fZ += p.Z / 3; }
								if( fX >= b[0] && fY >= b[1] && fZ >= b[2] && fX <= b[3] && fY <= b[4] && fZ <= b[5] ) nIn++;
							}
							if( nIn > 0 ) {
								Console.WriteLine( "seg {0} mtl {1}\tshader {2}\tlayers {3}\t{4}\t{5}\tenv '{6}'\tdetail '{7}'\t{8} tris in box", s, i, m.Commands.ShaderNum, m.LayersUsed,
									m.Layers[0].Texnames[0], m.Layers[1].Texnames[0], m.Layers[0].Texnames[ApeLayer.TEXTURE_ENVIRONMENT], m.Layers[0].Texnames[ApeLayer.TEXTURE_DETAIL], nIn );
							}
						}
					}
					return 0;
				}
				case "envdiff": {
					// Two folders of decompiled .wld / .ape (before and after the base + environment fix): every material that
					// differs, whether it is the fix's change (two layers -> one with the environment map in the base layer's
					// slot; or the slot filled beside two layers), and whether the files are otherwise byte for byte the same...
					int nFiles = 0, nSame = 0, nOnlyEnv = 0, nOther = 0, nCollapse = 0, nSlot = 0, nOdd = 0;
					Dictionary<string, int> ByShader = new Dictionary<string, int>();
					foreach( string sA in Directory.EnumerateFiles( asArgs[1], "*.*", SearchOption.TopDirectoryOnly ).Where( s => s.EndsWith( ".wld", StringComparison.OrdinalIgnoreCase ) || s.EndsWith( ".ape", StringComparison.OrdinalIgnoreCase ) ).OrderBy( s => s ) ) {
						string sB = Path.Combine( asArgs[2], Path.GetFileName( sA ) );
						if( !File.Exists( sB ) ) { Console.WriteLine( "{0}: missing in {1}", Path.GetFileName( sA ), asArgs[2] ); continue; }
						nFiles++;
						byte[] a = File.ReadAllBytes( sA ), b = File.ReadAllBytes( sB );
						if( a.SequenceEqual( b ) ) { nSame++; continue; }
						ApeFile A = ApeFile.Read( a ), B = ApeFile.Read( b );
						Func<ApeMaterial, byte[]> Bytes = m => { BinWriter W = new BinWriter(); m.Write( W ); return W.ToArray(); };
						int nC = 0, nS = 0, nO = 0;
						List<string> Lines = new List<string>();
						for( int s = 0; s < A.Segments.Count && s < B.Segments.Count; s++ ) {
							for( int i = 0; i < A.Segments[s].Materials.Count && i < B.Segments[s].Materials.Count; i++ ) {
								ApeMaterial ma = A.Segments[s].Materials[i], mb = B.Segments[s].Materials[i];
								byte[] xa = Bytes( ma ), xb = Bytes( mb );
								if( xa.SequenceEqual( xb ) ) continue;
								// The collapse: A with one layer, layer 1's diffuse in layer 0's environment slot, layer 1 empty...
								ApeMaterial mc = ApeMaterial.Read( new ApeReader( xa ) );
								mc.Layers[0].Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = ma.Layers[1].Texnames[ApeLayer.TEXTURE_DIFFUSE];
								mc.Layers[1] = new ApeLayer();
								mc.LayersUsed = 1;
								// The slot: A with layer 0's environment slot filled (what B has there)...
								ApeMaterial ms = ApeMaterial.Read( new ApeReader( xa ) );
								ms.Layers[0].Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = mb.Layers[0].Texnames[ApeLayer.TEXTURE_ENVIRONMENT];
								string sKind = Bytes( mc ).SequenceEqual( xb ) ? "collapse" : Bytes( ms ).SequenceEqual( xb ) ? "slot" : "OTHER";
								// (Decompiled materials alike are kept apart by a collision ID of 3+: the collapse can make or end such
								// a likeness, which changes only that ID)...
								if( sKind == "OTHER" ) {
									byte nWas = ma.Commands.CollID;
									mc.Commands.CollID = mb.Commands.CollID;
									ma.Commands.CollID = mb.Commands.CollID;
									sKind = Bytes( mc ).SequenceEqual( xb ) ? "collapse+collid" : Bytes( ma ).SequenceEqual( xb ) ? "collid only" : "OTHER";
									ma.Commands.CollID = nWas;
								}
								if( sKind.StartsWith( "collapse" ) ) nC++; else if( sKind == "slot" || sKind == "collid only" ) nS++; else nO++;
								string sSh = ma.Commands.ShaderNum + " " + ma.Layers[0].Texnames[0] + "/" + ma.Layers[1].Texnames[0];
								if( sKind == "OTHER" ) {
									byte[] xc = Bytes( mb.LayersUsed == 1 ? mc : ma );
									List<int> Off = Enumerable.Range( 0, Math.Min( xc.Length, xb.Length ) ).Where( o => xc[o] != xb[o] ).ToList();
									Lines.Add( string.Format( "  seg {0} mtl {1}: {2} shader {3} {4}/{5} layers {6}->{7} env slot '{8}'; ids {9},{10} -> {11},{12}; bytes off {13}", s, i, sKind, ma.Commands.ShaderNum,
										ma.Layers[0].Texnames[0], ma.Layers[1].Texnames[0], ma.LayersUsed, mb.LayersUsed, mb.Layers[0].Texnames[ApeLayer.TEXTURE_ENVIRONMENT],
										ma.Layers[0].Commands.ID, ma.Layers[1].Commands.ID, mb.Layers[0].Commands.ID, mb.Layers[1].Commands.ID, string.Join( ",", Off.Take( 12 ) ) ) );
								}
								int k;
								string sKey = "shader " + ma.Commands.ShaderNum + " " + sKind;
								ByShader[sKey] = (ByShader.TryGetValue( sKey, out k ) ? k : 0) + 1;
								A.Segments[s].Materials[i] = mb;
							}
						}
						// With B's materials put in, A must be B byte for byte...
						bool bRest = A.Write().SequenceEqual( b );
						if( bRest && nO == 0 ) nOnlyEnv++; else nOther++;
						nCollapse += nC; nSlot += nS; nOdd += nO;
						Console.WriteLine( "{0}: {1} materials collapsed, {2} slot or collision ID only, {3} other; rest of the file {4}", Path.GetFileName( sA ), nC, nS, nO, bRest ? "identical" : "DIFFERS" );
						foreach( string sLine in Lines ) Console.WriteLine( sLine );
					}
					Console.WriteLine( "{0} files: {1} identical, {2} differ only by the fix's materials, {3} otherwise; materials: {4} collapsed, {5} slot, {6} other",
						nFiles, nSame, nOnlyEnv, nOther, nCollapse, nSlot, nOdd );
					foreach( var p in ByShader.OrderBy( p => p.Key ) ) Console.WriteLine( "  {0}: {1}", p.Key, p.Value );
					return 0;
				}
				case "mtlst": {
					// Every compiled material of every mesh and world (or those named): its surface shader, textures, texture
					// coordinate registers, UV set counts and lightmap ST indices, one tab-separated line each...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						HashSet<string> Only = new HashSet<string>( asArgs.Skip( 2 ), StringComparer.OrdinalIgnoreCase );
						Console.WriteLine( "entry\tmesh\tmtl\tsurface\tlayers\ttc\tbaseST\tlmST\tlmIdx\tlmCount\ttris\tblock\trel\tunref\tlflags\tvbs\tparams\tvcol" );
						foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "ape" || e.Ext == "wld" ) ) {
							if( Only.Count > 0 && !Only.Contains( Entry.Base ) ) continue;
							List<XbMesh> Meshes;
							try {
								Meshes = Entry.Ext == "wld" ? XbWorld.Read( Master, Entry ).Meshes : new List<XbMesh> { XbMesh.Read( Master, Entry ) };
							} catch( Exception e ) {
								Console.Error.WriteLine( "mtlst: {0}: {1}", Entry.Name, e.Message );
								continue;
							}
							for( int k = 0; k < Meshes.Count; k++ ) {
								XbMesh Mesh = Meshes[k];
								// pasm writes each material's texture instances (m_nTexturesUsed, then its lightmaps) as one block
								// (MLMaterial::CopyTextureData()), so a block's size is the distance to the next material's first...
								List<uint> Starts = Mesh.Materials.Where( x => x.Layers[0] != null ).Select( x => x.Layers[0].Offset ).Distinct().OrderBy( o => o ).ToList();
								if( Mesh.Materials.Count > 0 ) Starts.Add( Mesh.Materials.Min( x => x.FirstAfterTexInsts ) );
								for( int i = 0; i < Mesh.Materials.Count; i++ ) {
									XbMaterial m = Mesh.Materials[i];
									int nTris = 0;
									foreach( XbCluster c in m.Clusters ) nTris += Mesh.Triangles( c ).Count();
									uint nBase = m.Layers[0] != null ? m.Layers[0].Offset : 0;
									int nNext = Starts.FindIndex( o => o > nBase );
									string sBlock = nBase != 0 && nNext >= 0 ? ((Starts[nNext] - nBase) / 28.0).ToString( "0.##" ) : "?";
									string sRel = string.Join( ",", m.Layers.Select( r => r == null ? "-" : (((long)r.Offset - nBase) / 28.0).ToString( "0.##" ) ) )
										+ (m.DetailMap != null ? " d" + (((long)m.DetailMap.Offset - nBase) / 28.0).ToString( "0.##" ) : "")
										+ string.Concat( m.LightMaps.Select( l => " lm" + (((long)l.Tex.Offset - nBase) / 28.0).ToString( "0.##" ) ) );
									// Texture instances in its block that no register points to (pasm's legacy environment copy)...
									HashSet<uint> Refd = new HashSet<uint>();
									foreach( XbTexRef r in m.Layers.Concat( new[] { m.DetailMap, m.ZMask, m.EMask, m.SMask, m.BumpMap } ) ) if( r != null ) Refd.Add( r.Offset );
									string sUnref = sBlock == "?" ? "?" : ((int)Math.Round( double.Parse( sBlock ) ) - m.LightMaps.Count - Refd.Count).ToString();
									if( sBlock != "?" ) {
										foreach( XbLightMap l in m.LightMaps ) if( l.Tex != null ) Refd.Add( l.Tex.Offset );
										for( uint o = nBase; o < Starts[nNext]; o += 28 ) {
											if( !Refd.Contains( o ) ) {
												XbTexRef r = Mesh.TexRefAt( o );
												sUnref += " " + ((o - nBase) / 28) + ":" + (r == null ? "?" : r.ToString());
											}
										}
									}
									Console.WriteLine( "{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}\t{9}\t{10}\t{11}\t{12}\t{13}\t{14}\t{15}\t{16}\t{17}", Entry.Name, k, i, Shaders.Surface[m.SurfaceShader].Name,
										string.Join( ",", m.Layers.Select( r => r == null ? "-" : r.ToString() ) ), string.Join( ",", m.TC ),
										m.BaseSTSets, m.LightMapSTSets, string.Join( ",", m.LightMaps.Select( l => l.STIndex ) ), m.LMCount, nTris, sBlock, sRel, sUnref,
										string.Join( ",", m.Layers.Select( r => r == null ? "-" : r.InstFlags.ToString( "x" ) + "/" + r.MipmapBias ) ),
										string.Join( ",", m.Clusters.Select( c => Mesh.VBs[c.VB].TCCount + "+" + Mesh.VBs[c.VB].LMTCCount ).Distinct() ),
										// (what the renderer reads besides textures: light / specular shader, colours, tiles, flags)...
										string.Format( System.Globalization.CultureInfo.InvariantCulture, "L {0} S {1} tint {2:F3},{3:F3},{4:F3} D {5} E {6} Sp {7} exp {8} env {9} dtile {10} btile {11} mflags 0x{12:x} bias {13} part 0x{14:x} lod 0x{15:x} key 0x{16:x} z {17} e {18} s {19} b {20}",
											Shaders.LightName( m.LightShader ), Shaders.SpecularName( m.SpecShader ), m.Tint.X, m.Tint.Y, m.Tint.Z,
											m.HasDMotif ? m.DMotif.ToString() : "-", m.HasEMotif ? m.EMotif.ToString() : "-", m.HasSMotif ? m.SMotif.ToString() : "-", m.SpecExp,
											m.HasEnvMotif ? m.EnvMotif.ToString() : "-", m.DetailTile, m.BumpTile, m.MtlFlags, m.DepthBias, m.PartIDMask, m.LODMask, m.DrawKey,
											m.ZMask == null ? "-" : m.ZMask.Name, m.EMask == null ? "-" : m.EMask.Name, m.SMask == null ? "-" : m.SMask.Name, m.BumpMap == null ? "-" : m.BumpMap.Name ),
										_MeanCornerColor( Mesh, m ) + " lm " + string.Join( ",", m.LightMaps.Select( l => l.Tex == null ? "-" : l.Tex.Name ) ) );
								}
							}
						}
					}
					return 0;
				}
				case "mtldump": {
					// Every field of a mesh's compiled materials (reflection), and each one's triangles' collision...
					using( Mst Master = new Mst( asArgs[1] ) ) {
						XbMesh Mesh = XbMesh.Read( Master, Master.Find( asArgs[2] + ".ape" ) );
						Dictionary<string, long> CollByTri = new Dictionary<string, long>();
						foreach( XbCollTri t in Mesh.CollTris ) {
							CollByTri[t.VB + ":" + string.Join( ",", t.Idx.OrderBy( i => i ) )] = ((long)t.Mask << 16) | (long)t.Type;
						}
						foreach( string sIdx in asArgs.Skip( 3 ) ) {
							XbMaterial m = Mesh.Materials[int.Parse( sIdx )];
							Console.WriteLine( "mtl " + sIdx + ":" );
							foreach( System.Reflection.FieldInfo fi in typeof( XbMaterial ).GetFields() ) {
								object o = fi.GetValue( m );
								string s = o is System.Collections.IEnumerable && !(o is string) ? "[" + string.Join( ",", ((System.Collections.IEnumerable)o).Cast<object>().Take( 8 ) ) + "]" : Convert.ToString( o );
								Console.WriteLine( "  {0} = {1}", fi.Name, s );
							}
							Dictionary<string, int> Colls = new Dictionary<string, int>();
							foreach( XbCluster c in m.Clusters ) {
								foreach( int[] t in Mesh.Triangles( c ) ) {
									long n;
									string sKey = CollByTri.TryGetValue( c.VB + ":" + string.Join( ",", t.OrderBy( i => i ) ), out n ) ? n.ToString( "x" ) : "none";
									int k;
									Colls[sKey] = (Colls.TryGetValue( sKey, out k ) ? k : 0) + 1;
								}
							}
							Console.WriteLine( "  collision: " + string.Join( " ", Colls.Select( p => p.Key + " x" + p.Value ) ) );
						}
					}
					return 0;
				}
				case "orphans": {
					// Vertices no drawn triangle uses (pasm's NO_DRAW geometry without collision): where they are...
					int nMeshes = 0;
					using( Mst Master = new Mst( asArgs[1] ) ) {
						foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "ape" ) ) {
							XbMesh Mesh = XbMesh.Read( Master, Entry );
							Dictionary<int, HashSet<int>> Used = new Dictionary<int, HashSet<int>>();
							HashSet<int> SegsUsed = new HashSet<int>();
							foreach( XbMaterial m in Mesh.Materials ) {
								foreach( XbCluster c in m.Clusters ) {
									SegsUsed.Add( c.Seg );
									if( !Used.ContainsKey( c.VB ) ) Used[c.VB] = new HashSet<int>();
									foreach( int[] t in Mesh.Triangles( c ) ) foreach( int i in t ) Used[c.VB].Add( i );
								}
							}
							foreach( XbCollTri t in Mesh.CollTris ) {
								SegsUsed.Add( t.Seg );
								if( !Used.ContainsKey( t.VB ) ) Used[t.VB] = new HashSet<int>();
								foreach( int i in t.Idx ) Used[t.VB].Add( i );
							}
							List<string> Parts = new List<string>();
							for( int v = 0; v < Mesh.VBs.Count; v++ ) {
								HashSet<int> u;
								Used.TryGetValue( v, out u );
								List<int> Orphans = Enumerable.Range( 0, Mesh.VBs[v].VtxCount ).Where( i => u == null || !u.Contains( i ) ).ToList();
								if( Orphans.Count > 0 ) {
									bool bRun = Orphans.Last() - Orphans.First() + 1 == Orphans.Count;
									Parts.Add( string.Format( "VB {0}: {1} of {2} unused ({3} {4}-{5})", v, Orphans.Count, Mesh.VBs[v].VtxCount, bRun ? "one run" : "scattered", Orphans.First(), Orphans.Last() ) );
								}
							}
							if( Parts.Count > 0 ) {
								nMeshes++;
								List<int> EmptySegs = Enumerable.Range( 0, Mesh.Segs.Count ).Where( s => !SegsUsed.Contains( s ) ).ToList();
								Console.WriteLine( "{0}: {1}; segs {2}, without triangles: {3}", Entry.Base, string.Join( "; ", Parts ), Mesh.Segs.Count, EmptySegs.Count > 0 ? string.Join( ",", EmptySegs ) : "none" );
							}
						}
					}
					Console.WriteLine( "{0} meshes with unused vertices", nMeshes );
					return 0;
				}
				}
			} catch( Exception e ) {
				Console.Error.WriteLine( "unpasm: " + (Environment.GetEnvironmentVariable( "UNPASM_TRACE" ) != null ? e.ToString() : e.Message) );
				return 2;
			}
			_Usage();
			return 1;
		}

		static void _Usage() {
			Console.Error.WriteLine( "lmtools list <mst> [<ext>]" );
			Console.Error.WriteLine( "lmtools textures <mst> <out folder> [--layout <tree>] [<name> ...]" );
			Console.Error.WriteLine( "lmtools comparetga <our folder> <originals tree>" );
			Console.Error.WriteLine( "lmtools build --pasm <pasm.exe> [--out <output folder>]  (build --help)" );
			Console.Error.WriteLine( "lmtools verify <retail .mst> <rebuilt .mst> [--all]  (verify --help)" );
			Console.Error.WriteLine( "lmtools intelpasm <pasm.exe> [<copy .exe>]  (intelpasm --help)" );
			Console.Error.WriteLine( "lmtools raw <mst> <out folder> [<ext>]" );
			Console.Error.WriteLine( "lmtools meshes <mst> <out folder> [--flat] [--jobs <n>] [<name> ...]" );
			Console.Error.WriteLine( "lmtools assets <mst> <out folder> [mtx cam csv fpr rdx wvb sfb gt fnt]" );
			Console.Error.WriteLine( "  (textures, meshes, assets and worlds write where pasmlayout.csv beside lmtools.exe puts each file;" );
			Console.Error.WriteLine( "   --layoutcsv <file> another layout, e.g. blenderlayout.csv; --nolayout the built-in folders)" );
		}

		static int _List( string[] asArgs ) {
			string sExt = asArgs.Length > 2 ? asArgs[2].TrimStart( '.' ).ToLowerInvariant() : null;
			using( Mst Master = new Mst( asArgs[1] ) ) {
				Dictionary<string, int> Counts = new Dictionary<string, int>();
				Dictionary<string, long> Bytes = new Dictionary<string, long>();
				foreach( MstEntry Entry in Master.Entries ) {
					if( sExt != null && Entry.Ext != sExt ) {
						continue;
					}
					if( sExt != null ) {
						Console.WriteLine( "{0,-16} {1,10}", Entry.Name, Entry.Bytes );
					}
					int n; long b;
					Counts[Entry.Ext] = (Counts.TryGetValue( Entry.Ext, out n ) ? n : 0) + 1;
					Bytes[Entry.Ext] = (Bytes.TryGetValue( Entry.Ext, out b ) ? b : 0) + Entry.Bytes;
				}
				Console.WriteLine( "{0} entries, version 0x{1:x8}:", Master.Entries.Count, Master.Version );
				foreach( string s in Counts.Keys.OrderByDescending( k => Counts[k] ) ) {
					Console.WriteLine( "  .{0,-5} {1,6} files, {2,8:F1} MB", s, Counts[s], Bytes[s] / 1048576.0 );
				}
			}
			return 0;
		}

		// Each file name (no extension, lowercase) to the folder it's in under the tree, relative...
		static Dictionary<string, string> _LayoutOf( string sTree ) {
			Dictionary<string, string> Layout = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			string sRoot = Path.GetFullPath( sTree ).TrimEnd( '\\', '/' );
			foreach( string sFile in Directory.EnumerateFiles( sRoot, "*", SearchOption.AllDirectories ) ) {
				string sBase = Path.GetFileNameWithoutExtension( sFile );
				string sDir = Path.GetDirectoryName( sFile );
				string sRel = sDir.Length > sRoot.Length ? sDir.Substring( sRoot.Length + 1 ) : "";
				// Prefer a .tga's folder over a .png/.jpg/.aid of the same name...
				if( !Layout.ContainsKey( sBase ) || Path.GetExtension( sFile ).Equals( ".tga", StringComparison.OrdinalIgnoreCase ) ) {
					Layout[sBase] = sRel;
				}
			}
			return Layout;
		}

		static int _Textures( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				_Usage();
				return 1;
			}
			string sOut = asArgs[2];
			Dictionary<string, string> Layout = null;
			string sArtRoot = null;
			bool bBumpNormals = false;		// (bump maps as their compiled normal maps, as before 11/18)
			HashSet<string> Wanted = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			for( int i = 3; i < asArgs.Length; i++ ) {
				if( asArgs[i] == "--layout" && i + 1 < asArgs.Length ) {
					sArtRoot = Path.GetFullPath( asArgs[++i] ).TrimEnd( '\\', '/' );
					Layout = _LayoutOf( sArtRoot );
				} else if( asArgs[i] == "--bumpnormals" ) {
					bBumpNormals = true;
				} else {
					Wanted.Add( asArgs[i] );
				}
			}

			int nWritten = 0, nLightMaps = 0, nFailed = 0, nPlaced = 0, nAids = 0;
			// (textures a material uses as its detail map that pasm did not halve; what became of each texture's
			// top-left texel against the art's)
			List<string> NotHalved = new List<string>(), TexelLines = new List<string>(), ArtBumps = new List<string>(), HeightBumps = new List<string>(), NotNormalMaps = new List<string>();
			int[] anTexel = new int[5];
			int nArtBlocks = 0, nMaskCleared = 0;
			Dictionary<string, int> Formats = new Dictionary<string, int>(), AidKeys = new Dictionary<string, int>();
			using( Mst Master = new Mst( asArgs[1] ) ) {
				// How materials use each texture (detail maps were halved by pasm; bump maps are its normal maps)...
				Dictionary<string, TextureAid.Usage> Usages = TextureAid.Usages( Master );
				// The textures compiled materials use as transparency masks (Z masks: pasm's lightmapper passes a ray through
				// them by their top-left texel)...
				HashSet<string> MaskTex = _MaskTextures( Master );
				foreach( MstEntry Entry in Master.Entries ) {
					if( Entry.Ext != "tga" || (Wanted.Count > 0 && !Wanted.Contains( Entry.Base )) ) {
						continue;
					}
					XbTex Tex;
					string sAid, sArtFile = null;
					bool bBump = false;
					byte[] aData;
					try {
						aData = Master.Read( Entry );
						Tex = XbTex.Decode( aData );
						Tex.GcFormat = Master.GcFormat( Entry );
						TextureAid.Usage nUsage;
						if( !Usages.TryGetValue( Entry.Base, out nUsage ) ) {
							nUsage = TextureAid.Usage.Normal;
						}
						if( GcMaster.IsSteps( Tex ) ) {
							nUsage = TextureAid.Usage.Bump;		// (whether or not a material uses it)
						}
						if( nUsage == TextureAid.Usage.Detail && !TextureAid.WasHalved( Tex ) ) {
							nUsage = TextureAid.Usage.Normal;
							NotHalved.Add( Entry.Base );
						}
						// (a colour texture some material has in its bump slot: tewj_met07, tewj_tile02, tewt_tile02 and tewz_scrws
						// are DXT3 pictures, compiled as textures in the art, no normal map pasm made; a height map worked out of
						// them was 70-98 levels off)...
						if( nUsage == TextureAid.Usage.Bump && !(Tex.GcFormat.HasValue ? GcMaster.IsSteps( Tex ) : BumpHeight.IsNormalMap( Tex )) ) {
							nUsage = TextureAid.Usage.Normal;
							NotNormalMaps.Add( Entry.Base );
						}
						// (the art's own top-left texel, where the art tree has the same image: _ArtTexel)
						string sArt = null, sArtRel;
						if( sArtRoot != null && !Master.IsLightMap( Entry.Base ) && Layout.TryGetValue( Entry.Base, out sArtRel ) ) {
							sArt = Path.Combine( sArtRoot, sArtRel, Entry.Base + ".tga" );
						}
						sArtFile = sArt;
						bBump = nUsage == TextureAid.Usage.Bump;
						string sName = Entry.Base;
						sAid = TextureAid.Make( aData, Tex, nUsage, Master.IsLightMap( Entry.Base ), sArtRoot == null || Master.IsLightMap( Entry.Base ) ? (Action<XbTex>)null : T => {
							uint nWas = T.ARGB.Length > 0 ? T.ARGB[0] : 0;
							int r = _ArtTexel( T, sArt );
							// (an art texel that lets less light through pasm's lightmapper than the master's is not taken: the
							// master's is what retail's bake shows; temhsmoke01's art texel 1/0/1 at alpha 0 made City 1 and 2's
							// smoke black to light, 11/19)
							if( r == 0 && _TexelBlocksMore( T.ARGB[0], nWas ) ) {
								TexelLines.Add( string.Format( "kept      {0,-16} A R G B {1}, the art's {2} would block light", sName, _Argb( nWas ), _Argb( T.ARGB[0] ) ) );
								T.ARGB[0] = nWas;
								nArtBlocks++;
								r = 1;
							}
							anTexel[r]++;
							if( r == 0 ) {
								TexelLines.Add( string.Format( "taken     {0,-16} A R G B {1} -> {2}", sName, _Argb( nWas ), _Argb( T.ARGB[0] ) ) );
							} else if( r >= 3 && T.HasAlpha ) {
								TexelLines.Add( string.Format( "{0} {1,-16} A R G B {2} kept", r == 3 ? "unread   " : "other art", sName, _Argb( nWas ) ) );
							}
						} );
					} catch( FormatException e ) {
						Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
						nFailed++;
						continue;
					}
					// A mask's fully clear top-left texel goes out with no colour.  pasm's ray keeps 1 - alpha and then multiplies
					// by the texel's colour whenever it has any (Radiosity.cpp ~3288), so a clear but coloured corner darkens the
					// light: City 1 and 2's smoke (1/0/1) went black, Station 2's rail glow cards (165/162/165) cast shadows,
					// where retail's lightmaps show the light passing.  (The master's DXT3 keeps a clear texel's colour; the art's
					// is mostly the same.)  _texel0.txt lists them as "cleared"...
					// (11/20: a nearly clear corner, DXT3's lowest alpha step 17 or less, the same: Ruins 1's lamp posts and the
					// wall06 rubble shaded the sun at 0.93 x their brown corner where retail let 0.8 through; 7 masks, 13 worlds
					// tested; the alpha is kept)...
					if( !bBump && MaskTex.Contains( Entry.Base ) && Tex.HasAlpha && Tex.ARGB.Length > 0 && (Tex.ARGB[0] >> 24) <= MASK_CLEAR_ALPHA && (Tex.ARGB[0] & 0xffffff) != 0 ) {
						uint nA = Tex.ARGB[0] >> 24;
						TexelLines.Add( string.Format( "cleared   {0,-16} A R G B {1} -> ({2}, 0, 0, 0): a {3} mask corner, so light passes", Entry.Base, _Argb( Tex.ARGB[0] ), nA, nA == 0 ? "clear" : "nearly clear" ) );
						Tex.ARGB[0] = nA << 24;
						nMaskCleared++;
					}
					// (lmtexel.csv: a mask whose top-left texel retail's bake read in another colour, the alpha kept, or in another alpha,
					// which MaskTexel.cs checks)...
					MaskTexelRow Row;
					int nSetAlpha = MaskTexel.Alpha( Entry.Base, aData, Tex, bBump, Master.IsGameCube, ref sAid );
					if( !bBump && !Master.IsGameCube && Tex.HasAlpha && Tex.ARGB.Length > 0 && DataFiles.LmTexel().TryGetValue( Entry.Base, out Row ) && (Row.HasColor || nSetAlpha >= 0) ) {
						uint nNew = (nSetAlpha >= 0 ? (uint)nSetAlpha << 24 : Tex.ARGB[0] & 0xff000000) | (Row.HasColor ? Row.Color : Tex.ARGB[0] & 0xffffff);
						TexelLines.Add( string.Format( "set       {0,-16} A R G B {1} -> {2}: lmtexel.csv", Entry.Base, _Argb( Tex.ARGB[0] ), _Argb( nNew ) ) );
						Tex.ARGB[0] = nNew;
					}
					bool bLightMap = Master.IsLightMap( Entry.Base );
					// (the layout's folder: pasmlayout.csv by default, OutLayout.cs; the art tree's when --layout names one)
					string sDir = OutLayout.Folder( Entry.Base + ".tga", bLightMap ? "LightMaps" : "TGA", bLightMap ), sRel;
					if( !bLightMap && OutLayout.Active && Layout == null ) {
						nPlaced++;
					}
					if( !bLightMap && Layout != null && Layout.TryGetValue( Entry.Base, out sRel ) ) {
						// Under TGA\ as in pasm's own local folder: its lightmapper finds transparency masks only
						// there (LightMapTex.cpp LoadFile: TGA\, TGA\Levels\<level>\, TGA\Props\, ...)...
						bool bUnderTga = sRel.Equals( "TGA", StringComparison.OrdinalIgnoreCase ) || sRel.StartsWith( "TGA\\", StringComparison.OrdinalIgnoreCase );
						sDir = bUnderTga ? sRel : Path.Combine( "TGA", sRel );
						nPlaced++;
					}
					// A bump map's source is the art's height map: pasm made the game's normal map from its alpha (NVIDIA's 3x3
					// kernel, Lib\nv_norm_lib) and compiled that as DXT1, so the height is not in the master at all.  With the
					// art at hand, its TGA and .aid go out as they are: all 19 of retail's compile back bit for bit from them...
					if( bBump && _ArtBump( sArtFile, Tex ) ) {
						Directory.CreateDirectory( Path.Combine( sOut, sDir ) );
						File.Copy( sArtFile, Path.Combine( sOut, sDir, Entry.Base + ".tga" ), true );
						sAid = File.ReadAllText( Path.ChangeExtension( sArtFile, ".aid" ) );
						ArtBumps.Add( Entry.Base );
					} else if( bBump && Tex.GcFormat.HasValue ) {
						// (a GameCube master's: the steps between heights, not a normal map; GcTex.cs)...
						double fFit;
						uint[] anHeight = GcMaster.Heights( Tex, out fFit );
						Tga.Write( Path.Combine( sOut, sDir, Entry.Base + ".tga" ), Tex.Width, Tex.Height, anHeight, true );
						sAid += string.Format( System.Globalization.CultureInfo.InvariantCulture, "# height map worked back out of the GameCube's bump map (the opacity is the height); pasm's steps of it are {0:0.0} levels from the game's on average\r\n", fFit );
						HeightBumps.Add( string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0} ({1:0.0})", Entry.Base, fFit ) );
					} else if( bBump && !bBumpNormals ) {
						// Without the art: the height map worked back out of the normal map (BumpHeight.cs), in the alpha as the
						// art had it, with the bump_scale that makes pasm's conversion give the same slopes back; fitted through
						// a model of pasm's compile (its normals, mips and DXT1) to the master's texels...
						double fScale, fFit;
						uint[] anHeight = BumpHeight.FromMaster( aData, Tex, out fScale, out fFit );
						Tga.Write( Path.Combine( sOut, sDir, Entry.Base + ".tga" ), Tex.Width, Tex.Height, anHeight, true );
						sAid = string.Format( System.Globalization.CultureInfo.InvariantCulture,
							"texture_usage=bump\r\n" + (fScale > 0 ? "bump_scale={0:0.####}\r\n" : "") + (BumpHeight.Feedback > 0 ? "# height map worked back out of the game's normal map (the opacity is the height); pasm's compile of it, modelled, is {1:0.0} levels from the game's on average\r\n" : "# height map worked back out of the game's normal map (the opacity is the height); pasm's conversion of it is {1:0.0} levels from that normal map on average\r\n"), fScale, fFit );
						HeightBumps.Add( string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0} ({1:0.0})", Entry.Base, fFit ) );
					} else {
						Tga.Write( Path.Combine( sOut, sDir, Entry.Base + ".tga" ), Tex.Width, Tex.Height, Tex.ARGB, Tex.HasAlpha );
					}
					// (lmpass.csv: the copy a mesh is pointed at, the same image, where the layout puts it: TGA\root)...
					foreach( string[] p in Tex.GcFormat.HasValue ? new string[0][] : DataFiles.LmPass().Where( p => p[1].Equals( Entry.Base, StringComparison.OrdinalIgnoreCase ) ) ) {
						string sCopyDir = OutLayout.Folder( p[2] + ".tga", Path.Combine( "TGA", "root" ) );
						Directory.CreateDirectory( Path.Combine( sOut, sCopyDir ) );
						File.Copy( Path.Combine( sOut, sDir, Entry.Base + ".tga" ), Path.Combine( sOut, sCopyDir, p[2] + ".tga" ), true );
						if( sAid != "" ) File.WriteAllText( Path.Combine( sOut, sCopyDir, p[2] + ".aid" ), sAid );
						Console.WriteLine( "unpasm: {0}.tga written as {1}\\{2}.tga too (lmpass.csv)", Entry.Base, sCopyDir, p[2] );
					}
					string sAidPath = Path.Combine( sOut, sDir, Entry.Base + ".aid" );
					if( sAid != "" ) {
						File.WriteAllText( sAidPath, sAid );
						nAids++;
						foreach( string sLine in sAid.Split( '\n' ).Where( l => l.Contains( "=" ) && !l.Contains( "#" ) ) ) {
							string sKey = sLine.Trim();
							int k;
							AidKeys[sKey] = (AidKeys.TryGetValue( sKey, out k ) ? k : 0) + 1;
						}
					} else if( File.Exists( sAidPath ) ) {
						File.Delete( sAidPath );
					}
					string sFmt = Tex.GcFormat.HasValue ? Tex.GcFormat.Value.ToString() : Tex.Format.ToString();
					int n;
					Formats[sFmt] = (Formats.TryGetValue( sFmt, out n ) ? n : 0) + 1;
					nWritten++;
					if( bLightMap ) {
						nLightMaps++;
					}
				}
			}
			Console.WriteLine( "unpasm: {0} textures written ({1} lightmaps), {2} placed by the layout, {3} failed; {4} with an .aid ({5}{6}).", nWritten, nLightMaps, nPlaced, nFailed, nAids,
				Layout != null ? "the art tree's folders" : OutLayout.Describe(), Layout != null && OutLayout.Active ? "; the art tree's folders over " + Path.GetFileName( OutLayout.File ) : "" );
			if( NotHalved.Count > 0 ) {
				Console.WriteLine( "  {0} used as detail maps but not halved by pasm (written as they are, no texture_usage=detail): {1}", NotHalved.Count, string.Join( " ", NotHalved ) );
			}
			if( ArtBumps.Count > 0 ) {
				Console.WriteLine( "  {0} bump maps written as the art's height map with the art's .aid: {1}", ArtBumps.Count, string.Join( " ", ArtBumps ) );
			}
			if( HeightBumps.Count > 0 ) {
				Console.WriteLine( "  {0} bump maps written as height maps worked out of their normal maps (how far pasm's {1} of each is from {2}, levels): {3}", HeightBumps.Count,
					BumpHeight.Feedback > 0 ? "compile, modelled," : "conversion", BumpHeight.Feedback > 0 ? "the game's" : "its normal map", string.Join( " ", HeightBumps ) );
			}
			if( NotNormalMaps.Count > 0 ) {
				Console.WriteLine( "  {0} used in bump slots but no normal maps (written as textures, no texture_usage=bump): {1}", NotNormalMaps.Count, string.Join( " ", NotNormalMaps ) );
			}
			Console.WriteLine( "  {0} transparency masks' clear top-left texels written with no colour (light passes, as in retail's lightmaps)", nMaskCleared );
			if( sArtRoot == null && TexelLines.Count > 0 ) {
				TexelLines.Sort( StringComparer.Ordinal );
				File.WriteAllLines( Path.Combine( sOut, "_texel0.txt" ), TexelLines );
			}
			if( sArtRoot != null ) {
				Console.WriteLine( "  top-left texels against the art: {0} taken from it, {1} already the same or kept, {2} with no art, {3} art unread or another size, {4} another image; {5} kept from the master because the art's would block light", anTexel[0], anTexel[1], anTexel[2], anTexel[3], anTexel[4], nArtBlocks );
				TexelLines.Sort( StringComparer.Ordinal );
				TexelLines.Insert( 0, "# The top-left texel of each texture against the art's own TGA (pasm's lightmapper reads only that texel of a transparency mask)." );
				TexelLines.Insert( 1, "# taken: the art's texel written; unread: the art's file is another size or kind; other art: the art's image is not this one. Only textures with alpha are listed for the last two." );
				File.WriteAllLines( Path.Combine( sOut, "_texel0.txt" ), TexelLines );
			}
			foreach( string s in Formats.Keys.OrderByDescending( k => Formats[k] ) ) {
				Console.WriteLine( "  {0,-10} {1}", s, Formats[s] );
			}
			foreach( string s in AidKeys.Keys.OrderByDescending( k => AidKeys[k] ) ) {
				Console.WriteLine( "  .aid {0,-24} {1}", s, AidKeys[s] );
			}
			return nFailed > 0 ? 2 : 0;
		}

		// Does the art hold this bump map's height map?  Its TGA, the size of the compiled normal map, with an .aid beside
		// it that says texture_usage = bump...
		static bool _ArtBump( string sArt, XbTex Tex ) {
			if( sArt == null || !File.Exists( sArt ) ) {
				return false;
			}
			string sAid = Path.ChangeExtension( sArt, ".aid" );
			if( !File.Exists( sAid ) || !File.ReadAllText( sAid ).Replace( " ", "" ).Replace( "\t", "" ).ToLowerInvariant().Contains( "texture_usage=bump" ) ) {
				return false;
			}
			byte[] a = new byte[18];
			using( FileStream f = File.OpenRead( sArt ) ) {
				if( f.Read( a, 0, 18 ) != 18 ) {
					return false;
				}
			}
			return Bin.U16( a, 12 ) == Tex.Width && Bin.U16( a, 14 ) == Tex.Height;
		}

		// The highest corner alpha textures' clear-texel rule writes with no colour (DXT3's lowest step above 0 is 17)...
		const uint MASK_CLEAR_ALPHA = 17;

		// Every texture a compiled material of the master uses as its transparency mask (Z mask), worlds and meshes alike...
		static HashSet<string> _MaskTextures( Mst Master ) {
			HashSet<string> Set = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			Action<XbMesh> Add = m => {
				foreach( XbMaterial x in m.Materials ) {
					if( x.ZMask != null && !string.IsNullOrEmpty( x.ZMask.Name ) ) Set.Add( x.ZMask.Name );
				}
			};
			foreach( MstEntry e in Master.Entries ) {
				try {
					if( e.Ext == "wld" ) {
						foreach( XbMesh m in XbWorld.Read( Master, e ).Meshes ) Add( m );
					} else if( e.Ext == "ape" ) {
						Add( XbMesh.Read( Master, e ) );
					}
				} catch( Exception ) {
					// (an entry that doesn't parse names no masks)
				}
			}
			return Set;
		}

		// Does texel a block light that texel b lets through, in any colour (under half of b's, and 0.1 less)?  A ray
		// through a transparency mask keeps 1 - alpha (none at 255) and, when the texel has any colour, that times the
		// colour (Radiosity.cpp RayTrace, near line 3288; LightMapTex.cpp GetColor reads only the top-left texel).  DXT
		// rounding (a few levels) is not blocking...
		static bool _TexelBlocksMore( uint a, uint b ) {
			for( int s = 0; s < 24; s += 8 ) {
				double fA = _TexelPass( a, s ), fB = _TexelPass( b, s );
				if( fA < 0.5 * fB && fB - fA > 0.1 ) {
					return true;
				}
			}
			return false;
		}

		static double _TexelPass( uint c, int nShift ) {
			uint nAlpha = c >> 24;
			if( nAlpha == 255 ) {
				return 0;
			}
			double fPass = 1 - nAlpha / 255.0;
			if( (c & 0xffffff) != 0 ) {
				fPass *= ((c >> nShift) & 0xff) / 255.0;
			}
			return fPass;
		}

		static string _Argb( uint c ) { return string.Format( "({0}, {1}, {2}, {3})", c >> 24, (c >> 16) & 0xff, (c >> 8) & 0xff, c & 0xff ); }

		// The art's own top-left texel for a texture decoded from the master, when the art's TGA is the same image: pasm's
		// lightmapper reads only that texel of a transparency mask (LightMapTex.cpp GetColor), and a DXT decode does not
		// keep it (a clear DXT1 texel loses its colour; DXT3 turns an exact black into (2, 1, 2) or the reverse).  The
		// same image = same size, colours within 16 levels on average where ours shows, alpha within 16 (DXT noise is
		// 4-9).  0 = taken, 1 = already the same, 2 = no art, 3 = art unread or another size, 4 = another image...
		static int _ArtTexel( XbTex Tex, string sArt ) {
			if( sArt == null || !File.Exists( sArt ) || Tex.ARGB.Length == 0 ) {
				return 2;
			}
			int nW, nH;
			uint[] an;
			try {
				an = Tga.Read( sArt, out nW, out nH );
			} catch( Exception ) {
				return 3;
			}
			if( nW != Tex.Width || nH != Tex.Height || an.Length != Tex.ARGB.Length ) {
				return 3;
			}
			double fColour = 0, fAlpha = 0;
			long nColour = 0;
			for( int i = 0; i < an.Length; i++ ) {
				uint a = an[i], b = Tex.ARGB[i];
				fAlpha += Math.Abs( (int)(a >> 24) - (int)(b >> 24) );
				if( (b >> 24) == 0 ) {
					continue;
				}
				for( int s = 0; s < 24; s += 8 ) {
					fColour += Math.Abs( (int)((a >> s) & 0xff) - (int)((b >> s) & 0xff) );
				}
				nColour += 3;
			}
			if( fAlpha / an.Length > 16 || (nColour > 0 && fColour / nColour > 16) ) {
				return 4;
			}
			// (a texture without alpha stays without: its TGA is written 24-bit and pasm's format choice hangs on that)
			uint nTexel = Tex.HasAlpha ? an[0] : (an[0] & 0xffffff) | 0xff000000;
			// (and a cutout stays a cutout: with alpha of only 0 and 255 pasm picks DXT1 and thresholds the mips' alpha
			// itself; one in-between texel would end that, so there only the colour is taken.  tegc_grat01)
			uint nAlpha = nTexel >> 24;
			if( Tex.HasAlpha && nAlpha != 0 && nAlpha != 255 && Tex.ARGB.All( c => (c >> 24) == 0 || (c >> 24) == 255 ) ) {
				nTexel = (nTexel & 0xffffff) | (Tex.ARGB[0] & 0xff000000);
			}
			if( nTexel == Tex.ARGB[0] ) {
				return 1;
			}
			Tex.ARGB[0] = nTexel;
			return 0;
		}

		static string _TexName( XbTexRef Ref ) { return Ref == null ? "-" : Ref.ToString(); }

		// Every compiled mesh read (all .ape, or the names given); one line each with -v, the rest a summary...
		// A compiled mesh's outline (counts, buffers, bound) and each material's (shaders, textures and masks, flags,
		// LOD and parts, motifs, triangle and lightmap counts) for comparing two builds...
		static string _MeshOutline( XbMesh Mesh ) {
			// Each VB's vertices that a drawn triangle uses...
			HashSet<long> Used = new HashSet<long>();
			foreach( XbMaterial m in Mesh.Materials ) {
				foreach( XbCluster c in m.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) {
						foreach( int i in t ) Used.Add( ((long)c.VB << 32) | (uint)i );
					}
				}
			}
			return string.Format( "r {0:F2}, {1} segs, {2} bones, {3} lights, {4} LODs, VBs {5}, {6} tex layer IDs",
				Mesh.BoundSphere.Radius, Mesh.Segs.Count, Mesh.Bones.Count, Mesh.Lights.Count, Mesh.LODCount,
				string.Join( " ", Mesh.VBs.Select( ( v, n ) => string.Format( "{0}x{1}/{2}(used {3})", v.VtxCount, v.InfoIndex, v.LMTCCount, Used.Count( k => (k >> 32) == n ) ) ) ), Mesh.TexLayerIDs.Count );
		}
		static string _MaterialOutline( XbMesh Mesh, XbMaterial Mtl ) {
			return string.Format( "{0}/{1}/{2} {3} {4} {5} {6} TC {7} d{8} z{9} e{10} s{11} b{12} LOD 0x{13:x} parts 0x{14:x} flags 0x{15:x} {16} tris {17} LMs; D {18} E {19} S {20} exp {21:G4}",
				Shaders.Surface[Mtl.SurfaceShader].Name, Shaders.LightName( Mtl.LightShader ), Shaders.SpecularName( Mtl.SpecShader ),
				_TexName( Mtl.Layers[0] ), _TexName( Mtl.Layers[1] ), _TexName( Mtl.Layers[2] ), _TexName( Mtl.Layers[3] ), string.Join( ",", Mtl.TC ),
				_TexName( Mtl.DetailMap ), _TexName( Mtl.ZMask ), _TexName( Mtl.EMask ), _TexName( Mtl.SMask ), _TexName( Mtl.BumpMap ),
				Mtl.LODMask, Mtl.PartIDMask, Mtl.MtlFlags, Mtl.Clusters.Sum( c => Mesh.Triangles( c ).Count ), Mtl.LightMaps.Count,
				Mtl.HasDMotif ? Mtl.DMotif.ToString() : "-", Mtl.HasEMotif ? Mtl.EMotif.ToString() : "-", Mtl.HasSMotif ? Mtl.SMotif.ToString() : "-", Mtl.SpecExp );
		}

		// Every mesh two master files share, compiled form against compiled form: the outline, and the materials as a
		// set (and whether in the same order).  Lines a mesh to <report>, totals out...
		static int _MeshDiff( string[] asArgs ) {
			if( asArgs.Length < 4 ) {
				_Usage();
				return 1;
			}
			System.Text.StringBuilder Report = new System.Text.StringBuilder();
			int nSame = 0, nOrderOnly = 0, nDiffer = 0, nFailed = 0;
			Dictionary<string, int> Kinds = new Dictionary<string, int>();
			Action<string> Count = s => { int n; Kinds[s] = (Kinds.TryGetValue( s, out n ) ? n : 0) + 1; };
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				Dictionary<string, MstEntry> ByName = B.Entries.Where( e => e.Ext == "ape" ).ToDictionary( e => e.Name, StringComparer.OrdinalIgnoreCase );
				foreach( MstEntry a in A.Entries.Where( e => e.Ext == "ape" && ByName.ContainsKey( e.Name ) ).OrderBy( e => e.Name ) ) {
					XbMesh ma, mb;
					try {
						ma = XbMesh.Read( A, a );
						mb = XbMesh.Read( B, ByName[a.Name] );
					} catch( Exception e ) {
						Report.AppendLine( a.Base + ": couldn't read: " + e.Message );
						nFailed++;
						continue;
					}
					List<string> Diff = new List<string>();
					string sOa = _MeshOutline( ma ), sOb = _MeshOutline( mb );
					if( sOa != sOb ) {
						Diff.Add( "outline: " + sOa + "  ->  " + sOb );
						Count( "outline" );
					}
					List<string> La = ma.Materials.Select( m => _MaterialOutline( ma, m ) ).ToList(), Lb = mb.Materials.Select( m => _MaterialOutline( mb, m ) ).ToList();
					List<string> OnlyA = La.ToList(), OnlyB = new List<string>();
					foreach( string s in Lb ) {
						if( !OnlyA.Remove( s ) ) OnlyB.Add( s );
					}
					foreach( string s in OnlyA ) Diff.Add( "  retail only: " + s );
					foreach( string s in OnlyB ) Diff.Add( "  rebuilt only: " + s );
					if( OnlyA.Count + OnlyB.Count > 0 ) Count( "materials" );
					bool bOrder = Diff.Count == 0 && !La.SequenceEqual( Lb );
					if( Diff.Count == 0 && !bOrder ) {
						nSame++;
					} else if( Diff.Count == 0 ) {
						nOrderOnly++;
						Report.AppendLine( a.Base + ": the same materials in another order" );
					} else {
						nDiffer++;
						Report.AppendLine( a.Base + ":" );
						foreach( string s in Diff ) Report.AppendLine( "  " + s );
					}
				}
			}
			File.WriteAllText( asArgs[3], Report.ToString() );
			Console.WriteLine( "{0} meshes: {1} the same, {2} the same but material order, {3} differ, {4} unreadable", nSame + nOrderOnly + nDiffer + nFailed, nSame, nOrderOnly, nDiffer, nFailed );
			foreach( KeyValuePair<string, int> p in Kinds ) Console.WriteLine( "  {0,5} meshes: {1} differ", p.Value, p.Key );
			return 0;
		}

		static int _MeshInfo( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" );
			HashSet<string> Wanted = new HashSet<string>( asArgs.Skip( 2 ).Where( s => s != "-v" ), StringComparer.OrdinalIgnoreCase );
			int nRead = 0, nFailed = 0;
			long nTris = 0, nVerts = 0, nClusters = 0, nStripTris = 0, nMaterials = 0;
			long nCollTris = 0, nCollOnRender = 0, nCollSameWinding = 0, nCollOnly = 0, nRenderNoColl = 0, nTreeSegMismatch = 0;
			Dictionary<string, int> SurfUse = new Dictionary<string, int>();
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry Entry in Master.Entries ) {
					if( Entry.Ext != "ape" || (Wanted.Count > 0 && !Wanted.Contains( Entry.Base )) ) {
						continue;
					}
					XbMesh Mesh;
					try {
						Mesh = XbMesh.Read( Master, Entry );
					} catch( Exception e ) {
						Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
						nFailed++;
						continue;
					}
					nRead++;
					nMaterials += Mesh.Materials.Count;

					// Collision triangles against the render triangles (same VB, same corners)...
					Dictionary<string, int[]> RenderTris = new Dictionary<string, int[]>();
					Dictionary<string, int> RenderSeg = new Dictionary<string, int>();
					foreach( XbMaterial Mtl in Mesh.Materials ) {
						foreach( XbCluster Cluster in Mtl.Clusters ) {
							foreach( int[] Tri in Mesh.Triangles( Cluster ) ) {
								string sKey = Cluster.VB + ":" + string.Join( ",", Tri.OrderBy( x => x ) );
								RenderTris[sKey] = Tri;
								RenderSeg[sKey] = Cluster.Seg;
							}
						}
					}
					HashSet<string> Collided = new HashSet<string>();
					foreach( XbCollTri Tri in Mesh.CollTris ) {
						nCollTris++;
						string sKey = Tri.VB + ":" + string.Join( ",", Tri.Idx.OrderBy( x => x ) );
						int[] Render;
						if( RenderTris.TryGetValue( sKey, out Render ) ) {
							nCollOnRender++;
							Collided.Add( sKey );
							int nAt = Array.IndexOf( Render, Tri.Idx[0] );
							if( Render[(nAt + 1) % 3] == Tri.Idx[1] ) {
								nCollSameWinding++;
							}
							if( RenderSeg[sKey] != Tri.Seg ) {
								nTreeSegMismatch++;
							}
						} else {
							nCollOnly++;
						}
					}
					nRenderNoColl += RenderTris.Count - Collided.Count;
					foreach( XbVB VB in Mesh.VBs ) {
						nVerts += VB.VtxCount;
					}
					foreach( XbMaterial Mtl in Mesh.Materials ) {
						string sSurf = Shaders.Surface[Mtl.SurfaceShader].Name;
						int n;
						SurfUse[sSurf] = (SurfUse.TryGetValue( sSurf, out n ) ? n : 0) + 1;
						foreach( XbCluster Cluster in Mtl.Clusters ) {
							nClusters++;
							nTris += Mesh.Triangles( Cluster ).Count;
							foreach( XbStrip Strip in Cluster.Strips ) {
								nStripTris += Strip.TriCount;
							}
						}
					}
					if( !bVerbose ) {
						continue;
					}
					foreach( var g in Mesh.CollTris.GroupBy( t => string.Format( "tree {0} seg {1} mask 0x{2:x4} type 0x{3:x4}", t.Tree, t.Seg, t.Mask, t.Type ) ).Take( 12 ) ) {
						Console.WriteLine( "  coll {0}: {1} tris", g.Key, g.Count() );
					}
					foreach( XbCollTree Tree in Mesh.CollTrees ) {
						Console.WriteLine( "  coll tree: seg {0}, flags 0x{1:x}, master mask 0x{2:x4}, frac {3}, {4} nodes, {5} leaves, {6} tris", Tree.Seg, Tree.Flags, Tree.MasterMask, Tree.FracBits, Tree.NodeCount, Tree.LeafCount, Tree.TriCount );
					}
					Console.WriteLine( "{0}: r {1:G4}, {2} segs, {3} bones ({4} used, root {5}), {6} lights, {7} materials, {8} LODs, {9} VBs, {10} IBs, {11} tex layer IDs",
						Mesh.Name, Mesh.BoundSphere.Radius, Mesh.Segs.Count, Mesh.Bones.Count, Mesh.UsedBoneCount, Mesh.RootBone, Mesh.Lights.Count,
						Mesh.Materials.Count, Mesh.LODCount, Mesh.VBs.Count, Mesh.IBs.Count, Mesh.TexLayerIDs.Count );
					foreach( XbVB VB in Mesh.VBs ) {
						Console.WriteLine( "  VB: {0} verts, format {1} ({2} bytes), {3} lightmap UV sets", VB.VtxCount, VB.InfoIndex, VB.BytesPerVertex, VB.LMTCCount );
					}
					for( int m = 0; m < Mesh.Materials.Count; m++ ) {
						XbMaterial Mtl = Mesh.Materials[m];
						int nMtlTris = Mtl.Clusters.Sum( c => Mesh.Triangles( c ).Count );
						Console.WriteLine( "  mtl {0}: {1} / {2} / {3}, layers {4} {5} {6} {7}, TC {8}, detail {9}, masks z{10} e{11} s{12} bump {13}, LOD mask 0x{14:x}, parts 0x{15:x}, flags 0x{16:x}, {17} clusters, {18} tris, {19} lightmaps",
							m, Shaders.Surface[Mtl.SurfaceShader].Name, Shaders.LightName( Mtl.LightShader ), Shaders.SpecularName( Mtl.SpecShader ),
							_TexName( Mtl.Layers[0] ), _TexName( Mtl.Layers[1] ), _TexName( Mtl.Layers[2] ), _TexName( Mtl.Layers[3] ), string.Join( ",", Mtl.TC ),
							_TexName( Mtl.DetailMap ), _TexName( Mtl.ZMask ), _TexName( Mtl.EMask ), _TexName( Mtl.SMask ), _TexName( Mtl.BumpMap ),
							Mtl.LODMask, Mtl.PartIDMask, Mtl.MtlFlags, Mtl.Clusters.Count, nMtlTris, Mtl.LightMaps.Count );
						if( asArgs.Contains( "-segs" ) ) {
							Console.WriteLine( "      segs: " + string.Join( " ", Mtl.Clusters.GroupBy( c => c.Seg ).Select( g => g.Key + "(" + g.Sum( c => Mesh.Triangles( c ).Count ) + ")" ) ) );
						}
						if( Mtl.HasDMotif || Mtl.HasEMotif || Mtl.HasSMotif ) {
							Console.WriteLine( "      motifs D {0} E {1} S {2}, spec exp {3:G4}", Mtl.HasDMotif ? Mtl.DMotif.ToString() : "-", Mtl.HasEMotif ? Mtl.EMotif.ToString() : "-", Mtl.HasSMotif ? Mtl.SMotif.ToString() : "-", Mtl.SpecExp );
						}
						foreach( XbLightMap LM in Mtl.LightMaps ) {
							Console.WriteLine( "      lightmap {0}, ST {1}, motif 0x{2:x}", _TexName( LM.Tex ), LM.STIndex, LM.MotifValue );
						}
						if( asArgs.Contains( "-verts" ) ) {
							foreach( XbCluster Cluster in Mtl.Clusters.Take( 2 ) ) {
								List<int[]> Tris = Mesh.Triangles( Cluster );
								Console.WriteLine( "      cluster: seg {0}, VB {1}, part {2}, LOD {3}, flags 0x{4:x}, {5} list tris + {6} strips -> {7} tris", Cluster.Seg, Cluster.VB, Cluster.Part, Cluster.LOD, Cluster.Flags, Cluster.ListTriCount, Cluster.StripCount, Tris.Count );
								foreach( int nIdx in Tris.Take( 2 ).SelectMany( t => t ) ) {
									XbMesh.Vertex v = Mesh.GetVertex( Cluster.VB, nIdx );
									Console.WriteLine( "        v{0}: pos {1} n {2} c {3:x8} uv0 ({4:G4},{5:G4}) uv1 ({6:G4},{7:G4}) w [{8}] lm [{9}]", nIdx, v.Pos, v.Norm, v.ARGB, v.U[0], v.V[0], v.U[1], v.V[1],
										string.Join( ",", v.Weights.Select( f => f.ToString( "F2" ) ) ), string.Join( ",", v.LMU.Select( (f, i) => f.ToString( "G4" ) + "/" + v.LMV[i].ToString( "G4" ) ) ) );
								}
							}
						}
					}
					for( int b = 0; b < Mesh.Bones.Count; b++ ) {
						XbBone Bone = Mesh.Bones[b];
						Console.WriteLine( "  bone {0}: {1}, parent {2}, {3} children, flags 0x{4:x}, part {5}, pos {6}", b, Bone.Name, Bone.Parent, Bone.ChildCount, Bone.Flags, Bone.PartID, Bone.BoneToModel.Pos );
					}
					for( int s = 0; s < Mesh.Segs.Count; s++ ) {
						XbSeg Seg = Mesh.Segs[s];
						Console.WriteLine( "  seg {0}: {1} bone mtx [{2}], r {3:G4}", s, Seg.BoneMtxCount, string.Join( ",", Seg.BoneMtxIndex ), Seg.Sphere.Radius );
					}
				}
			}
			Console.WriteLine( "unpasm: {0} meshes read, {1} failed; {2} materials, {3} clusters, {4} triangles ({5} strip triangles before degenerates), {6} vertices.",
				nRead, nFailed, nMaterials, nClusters, nTris, nStripTris, nVerts );
			Console.WriteLine( "collision: {0} triangles; {1} on a render triangle ({2} wound the same, {3} in another segment), {4} collision-only; {5} render triangles not in collision.",
				nCollTris, nCollOnRender, nCollSameWinding, nTreeSegMismatch, nCollOnly, nRenderNoColl );
			if( !bVerbose ) {
				foreach( string s in SurfUse.Keys.OrderByDescending( k => SurfUse[k] ) ) {
					Console.WriteLine( "  {0,-40} {1}", s, SurfUse[s] );
				}
			}
			return nFailed > 0 ? 2 : 0;
		}

		static string _Layer( ApeLayer l ) {
			List<string> Names = new List<string>();
			string[] asSlots = { "diff", "spec", "emis", "alpha", "bump", "detail", "env", "u3", "u2", "u1" };
			for( int i = 0; i < ApeLayer.TEXTURE_MAX; i++ ) {
				if( l.Texnames[i] != "" ) {
					Names.Add( asSlots[i] + "=" + l.Texnames[i] );
				}
			}
			return string.Format( "[{0}{1} shin {2:G3}/{3:G3} illum {4} diff {5} tile {6}{7} scroll {8:G3},{9:G3} frames {10} id {11}]",
				string.Join( " ", Names ), l.TwoSided != 0 ? " 2-sided" : "", l.Shininess, l.ShinStr, l.SelfIllumRGB, l.DiffuseRGB, l.TileU, l.TileV,
				l.Commands.DeltaUPerSec, l.Commands.DeltaVPerSec, l.Commands.NumTexFrames, l.Commands.ID );
		}

		// A source APE's contents...
		static int _ApeInfo( string[] asArgs ) {
			ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
			bool bVerts = asArgs.Contains( "-verts" );
			// -tris <segment> <material index>: that material's triangles, each corner's position and normal...
			int nTris = Array.IndexOf( asArgs, "-tris" );
			if( nTris > 0 && nTris + 2 < asArgs.Length ) {
				ApeSegment Seg = f.Segments.First( s => s.Name.Equals( asArgs[nTris + 1], StringComparison.OrdinalIgnoreCase ) );
				ApeMaterial Mtl = Seg.Materials[int.Parse( asArgs[nTris + 2] )];
				Console.WriteLine( "{0} material {1} ({2}): {3} triangles", Seg.Name, asArgs[nTris + 2], Mtl.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE], Mtl.NumIndices / 3 );
				for( uint i = 0; i + 2 < Mtl.NumIndices; i += 3 ) {
					ApeVert a = Seg.Verts[(int)Seg.Indices[(int)(Mtl.FirstIndex + i)]], b = Seg.Verts[(int)Seg.Indices[(int)(Mtl.FirstIndex + i + 1)]], c = Seg.Verts[(int)Seg.Indices[(int)(Mtl.FirstIndex + i + 2)]];
					if( asArgs.Contains( "-idx" ) ) { Console.WriteLine( "  {0},{1},{2}", Seg.Indices[(int)(Mtl.FirstIndex + i)], Seg.Indices[(int)(Mtl.FirstIndex + i + 1)], Seg.Indices[(int)(Mtl.FirstIndex + i + 2)] ); continue; }
					Console.WriteLine( "  {0} {1} {2} n {3}{4}", a.Pos, b.Pos, c.Pos, a.Norm, asArgs.Contains( "-colours" ) ? string.Format( System.Globalization.CultureInfo.InvariantCulture, " rgb {0:0.00}/{1:0.00}/{2:0.00} {3:0.00}/{4:0.00}/{5:0.00} {6:0.00}/{7:0.00}/{8:0.00}", a.R, a.G, a.B, b.R, b.G, b.B, c.R, c.G, c.B ) : "" );
				}
				return 0;
			}
			Console.WriteLine( "{0}: world {1}, {2} bones, {3} lights, {4} objects, {5} fogs, {6} shapes, {7} vis volumes, {8} portals, {9} segments",
				f.Name, f.WorldFile, f.Bones.Count, f.Lights.Count, f.Objects.Count, f.Fogs.Count, f.Shapes.Count, f.VisVolumes.Count, f.VisPortals.Count, f.Segments.Count );
			foreach( ApeSegment s in f.Segments ) {
				Console.WriteLine( "  seg '{0}': skinned {1}, {2} materials, {3} verts, {4} indices", s.Name, s.Skinned, s.Materials.Count, s.Verts.Count, s.Indices.Count );
				foreach( ApeMaterial m in s.Materials ) {
					Console.WriteLine( "    mtl: shader {0}, LOD {1}, flags 0x{2:x}/star 0x{11:x}, indices {3}+{4}, {5} layers, coll 0x{6:x} surf {7} react {8} order {9} ztug {10}, affect {12}, alpha x{13:G3}{14}",
						m.Commands.ShaderNum, m.LODIndex, m.Flags, m.FirstIndex, m.NumIndices, m.LayersUsed, m.Commands.CollMask, m.Commands.SurfaceType, m.Commands.ReactType, m.Commands.OrderNum, m.Commands.ZTugValue,
						m.Commands.Flags, m.AffectAngle, m.Layers[0].UnitAlphaMultiplier, (m.Commands.CollID != 0 ? ", collid " + m.Commands.CollID : "") + ", tint " + m.Commands.Tint );
					for( int i = 0; i < m.LayersUsed && i < 4; i++ ) {
						Console.WriteLine( "      layer {0}: {1}", i, _Layer( m.Layers[i] ) );
					}
				}
				if( bVerts ) {
					for( int v = 0; v < Math.Min( 6, s.Verts.Count ); v++ ) {
						ApeVert x = s.Verts[v];
						Console.WriteLine( "    v{0}: pos {1} n {2} c ({3:F2} {4:F2} {5:F2} {6:F2}) uv0 ({7:G4},{8:G4}) uv1 ({9:G4},{10:G4}) w {11}: {12}:{13:F2} {14}:{15:F2}",
							v, x.Pos, x.Norm, x.R, x.G, x.B, x.A, x.U[0], x.V[0], x.U[1], x.V[1], x.NumWeights, x.BoneIndex[0], x.Weight[0], x.BoneIndex[1], x.Weight[1] );
					}
				}
			}
			for( int b = 0; b < f.Bones.Count; b++ ) {
				ApeBone Bone = f.Bones[b];
				Console.WriteLine( "  bone {0}: {1}, index {2}, parent {3}, {4} children, flags 0x{5:x}, M2B pos {6}", b, Bone.Name, Bone.Index, Bone.Parent, Bone.Children.Count, Bone.Flags, Bone.ModelToBone.Pos );
			}
			if( asArgs.Contains( "-objects" ) ) {
				Func<byte[], string> Text = a => System.Text.Encoding.ASCII.GetString( a ).Replace( "\0", "\\0" ).Replace( "\r\n", " | " ).Replace( "\n", " | " );
				foreach( ApeObject o in f.Objects ) {
					Console.WriteLine( "  object '{0}': flags 0x{1:x}, parent {2}, cull {3:G4}, tint {4}, at {5}; {6} bytes: {7}", o.Name, o.Flags, o.ParentIndex, o.CullDistance, o.Tint, o.Orientation.Pos, o.UserData.Length, Text( o.UserData ) );
				}
				foreach( ApeShape s in f.Shapes ) {
					Console.WriteLine( "  shape: type {0}, parent {1}, at {2}, data {3}; {4} bytes: {5}", s.Type, s.ParentIndex, s.Orientation.Pos, BitConverter.ToString( s.TypeData ), s.UserData.Length, Text( s.UserData ) );
				}
				foreach( ApeFog fg in f.Fogs ) {
					Console.WriteLine( "  fog: {0:G4}-{1:G4} density {2:G4} color {3} motif {4}", fg.Start, fg.End, fg.Density, fg.Color, fg.MotifID );
				}
			}
			foreach( ApeLight l in f.Lights ) {
				Console.WriteLine( "  light '{0}': type {1}, r {2:G4} at {3}, color {4} x{5:G3}, flags 0x{6:x}, id {7}, parent '{8}'", l.Name, l.Type, l.Sphere.Radius, l.Sphere.Pos, l.Color, l.Intensity, l.Flags, l.LightID, l.ParentBone );
			}
			return 0;
		}

		// Every APE under a folder read and written again, compared byte for byte...
		// apegeo <ape> <out .json> [<lod>] : an APE's drawn geometry at one LOD (0 by default) for a viewer: each segment's
		// name, its vertices' model-space positions (3 decimals) and its triangles, the NO_DRAW (collision-only)
		// materials' triangles apart...
		static int _ApeGeo( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				Console.Error.WriteLine( "lmtools apegeo <ape> <out .json> [<lod>]" );
				return 1;
			}
			int nLod = asArgs.Length > 3 ? int.Parse( asArgs[3] ) : 0;
			ApeFile Ape = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
			System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
			System.Text.StringBuilder s = new System.Text.StringBuilder();
			s.Append( "{\"name\":\"" ).Append( Ape.Name ).Append( "\",\"segments\":[" );
			int nTris = 0;
			for( int i = 0; i < Ape.Segments.Count; i++ ) {
				ApeSegment Seg = Ape.Segments[i];
				s.Append( i > 0 ? "," : "" ).Append( "{\"name\":\"" ).Append( Seg.Name.Replace( "\"", "" ) ).Append( "\",\"v\":[" );
				s.Append( string.Join( ",", Seg.Verts.Select( v => string.Format( Inv, "{0:0.###},{1:0.###},{2:0.###}", v.Pos.X, v.Pos.Y, v.Pos.Z ) ) ) );
				// (tm: each drawn triangle's material, an index into mt: "<texture>|<self-illum max>" per material)...
				List<int> TriMtl = new List<int>();
				foreach( bool bNoDraw in new[] { false, true } ) {
					s.Append( bNoDraw ? "],\"c\":[" : "],\"t\":[" );
					List<uint> Tris = new List<uint>();
					for( int k = 0; k < Seg.Materials.Count; k++ ) {
						ApeMaterial m = Seg.Materials[k];
						if( ((m.Flags & 0x01) != 0) != bNoDraw || m.LODIndex != nLod ) continue;
						Tris.AddRange( Seg.Indices.Skip( (int)m.FirstIndex ).Take( (int)m.NumIndices ) );
						if( !bNoDraw ) TriMtl.AddRange( Enumerable.Repeat( k, (int)m.NumIndices / 3 ) );
					}
					nTris += bNoDraw ? 0 : Tris.Count / 3;
					s.Append( string.Join( ",", Tris ) );
				}
				s.Append( "],\"tm\":[" ).Append( string.Join( ",", TriMtl ) ).Append( "],\"mt\":[" );
				s.Append( string.Join( ",", Seg.Materials.Select( m => "\"" + ((m.Layers.Count > 0 ? m.Layers[0].Texnames[0] : "") ?? "").Replace( "\"", "" ) + "|" +
					(m.Layers.Count > 0 ? Math.Max( m.Layers[0].SelfIllumRGB.X, Math.Max( m.Layers[0].SelfIllumRGB.Y, m.Layers[0].SelfIllumRGB.Z ) ) : 0).ToString( "0.###", Inv ) + "\"" ) ) );
				s.Append( "]}" );
			}
			s.Append( "]}" );
			File.WriteAllText( asArgs[2], s.ToString() );
			Console.WriteLine( "{0}: {1} segments, {2} drawn triangles -> {3}", Ape.Name, Ape.Segments.Count, nTris, asArgs[2] );
			return 0;
		}

		static int _ApeRoundTrip( string[] asArgs ) {
			int nSame = 0, nDiffer = 0, nFailed = 0;
			IEnumerable<string> Files = Directory.Exists( asArgs[1] )
				? Directory.EnumerateFiles( asArgs[1], "*.*", SearchOption.AllDirectories ).Where( s => s.EndsWith( ".ape", StringComparison.OrdinalIgnoreCase ) || s.EndsWith( ".wld", StringComparison.OrdinalIgnoreCase ) )
				: new string[] { asArgs[1] };
			foreach( string sFile in Files ) {
				byte[] a = File.ReadAllBytes( sFile );
				try {
					byte[] b = ApeFile.Read( a ).Write();
					int nFirst = -1;
					for( int i = 0; i < Math.Min( a.Length, b.Length ); i++ ) {
						if( a[i] != b[i] ) { nFirst = i; break; }
					}
					if( nFirst < 0 && a.Length == b.Length ) {
						nSame++;
					} else {
						nDiffer++;
						Console.WriteLine( "  {0}: differs at 0x{1:x} ({2} vs {3} bytes)", sFile, nFirst, a.Length, b.Length );
					}
				} catch( Exception e ) {
					nFailed++;
					Console.WriteLine( "  {0}: {1}", sFile, e.Message );
				}
			}
			Console.WriteLine( "unpasm: {0} the same, {1} differ, {2} failed.", nSame, nDiffer, nFailed );
			return 0;
		}

		// Every world decompiled into Worlds/<world>/: <world>.wld, its lightmapper settings (<world>.aid) and each
		// placed object's baked lighting (<world>_instlight.txt)...
		// Two master files entry by entry (a rebuild against retail): what only one has, and by type how many are
		// byte-identical, the same size but different, or a different size...
		// A float's bits as hex (exact comparisons)...
		// (the 15 ways of adding four terms two at a time in doubles, each rounded to float once, and the exact sum)
		static float[] _Sum4Orders( double a, double b, double c, double d ) {
			double[] t = { a, b, c, d };
			int[][] P = { new[] { 0, 1, 2, 3 }, new[] { 0, 1, 3, 2 }, new[] { 0, 2, 1, 3 }, new[] { 0, 2, 3, 1 }, new[] { 0, 3, 1, 2 }, new[] { 0, 3, 2, 1 }, new[] { 1, 2, 0, 3 }, new[] { 1, 2, 3, 0 }, new[] { 1, 3, 0, 2 }, new[] { 1, 3, 2, 0 }, new[] { 2, 3, 0, 1 }, new[] { 2, 3, 1, 0 } };
			float[] r = new float[16];
			for( int i = 0; i < 12; i++ ) r[i] = (float)(((t[P[i][0]] + t[P[i][1]]) + t[P[i][2]]) + t[P[i][3]]);
			r[12] = (float)((a + b) + (c + d)); r[13] = (float)((a + c) + (b + d)); r[14] = (float)((a + d) + (b + c));
			// (exact but for the last rounding: the errors of each addition added back)
			double s = 0, e = 0;
			foreach( double x in t ) { double n = s + x, u = n - s; e += (s - (n - u)) + (x - u); s = n; }
			r[15] = (float)(s + e);
			return r;
		}
		static string _Bits( float f ) { return BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 ).ToString( "x8" ); }

		static int _MstDiff( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				_Usage();
				return 1;
			}
			bool bList = asArgs.Length > 3 && asArgs[3] == "-v";
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				Dictionary<string, MstEntry> ByName = new Dictionary<string, MstEntry>( StringComparer.OrdinalIgnoreCase );
				foreach( MstEntry e in B.Entries ) ByName[e.Name] = e;
				HashSet<string> InA = new HashSet<string>( A.Entries.Select( e => e.Name ), StringComparer.OrdinalIgnoreCase );
				Console.WriteLine( "{0}: {1} entries; {2}: {3} entries", asArgs[1], A.Entries.Count, asArgs[2], B.Entries.Count );
				var OnlyA = A.Entries.Where( e => !ByName.ContainsKey( e.Name ) ).ToList();
				var OnlyB = B.Entries.Where( e => !InA.Contains( e.Name ) ).ToList();
				foreach( var g in OnlyA.GroupBy( e => e.Ext ).OrderBy( g => g.Key ) ) {
					Console.WriteLine( "  only in the first: {0} .{1}: {2}", g.Count(), g.Key, string.Join( " ", g.Select( e => e.Base ).Take( bList ? 1000 : 12 ) ) + (g.Count() > 12 && !bList ? " ..." : "") );
				}
				foreach( var g in OnlyB.GroupBy( e => e.Ext ).OrderBy( g => g.Key ) ) {
					Console.WriteLine( "  only in the second: {0} .{1}: {2}", g.Count(), g.Key, string.Join( " ", g.Select( e => e.Base ).Take( bList ? 1000 : 12 ) ) + (g.Count() > 12 && !bList ? " ..." : "") );
				}
				foreach( var g in A.Entries.Where( e => ByName.ContainsKey( e.Name ) ).GroupBy( e => e.Ext ).OrderBy( g => g.Key ) ) {
					int nSame = 0, nSameSize = 0, nOtherSize = 0;
					List<string> Differ = new List<string>();
					foreach( MstEntry a in g ) {
						MstEntry b = ByName[a.Name];
						if( a.Bytes != b.Bytes ) {
							nOtherSize++;
							Differ.Add( string.Format( "{0}({1:+#;-#})", a.Base, (long)b.Bytes - a.Bytes ) );
						} else if( A.Read( a ).SequenceEqual( B.Read( b ) ) ) {
							nSame++;
						} else {
							nSameSize++;
							Differ.Add( a.Base + "(=)" );
						}
					}
					Console.WriteLine( "  .{0,-4} {1,5} in both: {2} identical, {3} same size, {4} other size{5}", g.Key, g.Count(), nSame, nSameSize, nOtherSize,
						Differ.Count > 0 ? "; " + string.Join( " ", Differ.Take( bList ? 100000 : 10 ) ) + (Differ.Count > 10 && !bList ? " ..." : "") : "" );
				}
			}
			return 0;
		}

		// The textures two master files share: header (format, size, levels, flags) and level 0's texels (mean and
		// largest channel difference: DXT re-encoding shows as a small mean).  Lightmaps are counted apart...
		static int _TexDiff( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				_Usage();
				return 1;
			}
			string sReport = asArgs.Length > 3 ? asArgs[3] : null;
			System.Text.StringBuilder Report = new System.Text.StringBuilder();
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				Dictionary<string, MstEntry> ByName = B.Entries.Where( e => e.Ext == "tga" ).ToDictionary( e => e.Name, StringComparer.OrdinalIgnoreCase );
				Dictionary<string, int> Kinds = new Dictionary<string, int>();
				Action<string> Count = s => { int n; Kinds[s] = (Kinds.TryGetValue( s, out n ) ? n : 0) + 1; };
				List<KeyValuePair<string, double>> Worst = new List<KeyValuePair<string, double>>();
				foreach( MstEntry a in A.Entries.Where( e => e.Ext == "tga" && ByName.ContainsKey( e.Name ) ) ) {
					bool bLM = A.IsLightMap( a.Base );
					string sKind = bLM ? "lightmap" : "texture";
					XbTex ta, tb;
					try {
						ta = XbTex.Decode( A.Read( a ) );
						tb = XbTex.Decode( B.Read( ByName[a.Name] ) );
					} catch( Exception e ) {
						Count( sKind + ": couldn't decode (" + e.Message + ")" );
						continue;
					}
					List<string> Diff = new List<string>();
					if( ta.Format != tb.Format ) Diff.Add( "format " + ta.Format + " -> " + tb.Format );
					if( ta.Width != tb.Width || ta.Height != tb.Height ) Diff.Add( string.Format( "size {0}x{1} -> {2}x{3}", ta.Width, ta.Height, tb.Width, tb.Height ) );
					if( ta.LodCount != tb.LodCount ) Diff.Add( string.Format( "levels {0} -> {1}", ta.LodCount, tb.LodCount ) );
					if( ta.Flags != tb.Flags ) Diff.Add( string.Format( "flags 0x{0:x2} -> 0x{1:x2}", ta.Flags, tb.Flags ) );
					foreach( string s in Diff ) Count( sKind + ": " + System.Text.RegularExpressions.Regex.Replace( s, @"\d+x\d+ -> \d+x\d+", "(size)" ) );
					double fMean = -1; int nMax = 0;
					if( ta.Width == tb.Width && ta.Height == tb.Height ) {
						long nSum = 0;
						for( int i = 0; i < ta.ARGB.Length; i++ ) {
							for( int c = 0; c < 32; c += 8 ) {
								int d = Math.Abs( (int)((ta.ARGB[i] >> c) & 0xff) - (int)((tb.ARGB[i] >> c) & 0xff) );
								nSum += d;
								nMax = Math.Max( nMax, d );
							}
						}
						fMean = nSum / (ta.ARGB.Length * 4.0);
						Count( sKind + ": texels " + (fMean == 0 ? "identical" : fMean < 2 ? "mean < 2" : fMean < 8 ? "mean 2-8" : "mean 8+") );
						if( !bLM ) Worst.Add( new KeyValuePair<string, double>( a.Base, fMean ) );
					}
					if( Diff.Count > 0 || fMean >= 8 ) {
						Report.AppendLine( string.Format( "{0}: {1}{2}", a.Base, string.Join( ", ", Diff ), fMean >= 0 ? string.Format( "{0}texels mean {1:F2}, max {2}", Diff.Count > 0 ? "; " : "", fMean, nMax ) : "" ) );
					}
				}
				foreach( KeyValuePair<string, int> p in Kinds.OrderBy( p => p.Key ) ) Console.WriteLine( "  {0,5}  {1}", p.Value, p.Key );
				Console.WriteLine( "  most different textures: " + string.Join( ", ", Worst.OrderByDescending( p => p.Value ).Take( 12 ).Select( p => string.Format( "{0} {1:F1}", p.Key, p.Value ) ) ) );
			}
			if( sReport != null ) File.WriteAllText( sReport, Report.ToString() );
			return 0;
		}

		// Every .ape in two trees (by file name) through apecompare: a line a mesh in <report>, every comparison that
		// isn't exact in full in <report>_details.txt, and totals.  The first tree is the reference ("source"), the
		// second "ours"...
		static int _ApeCompareDir( string[] asArgs ) {
			if( asArgs.Length < 4 ) {
				_Usage();
				return 1;
			}
			Func<string, Dictionary<string, string>> Index = sDir => {
				Dictionary<string, string> d = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
				foreach( string s in Directory.EnumerateFiles( sDir, "*.ape", SearchOption.AllDirectories ) ) d[Path.GetFileName( s )] = s;
				return d;
			};
			Dictionary<string, string> Ref = Index( asArgs[1] ), Ours = Index( asArgs[2] );
			System.Text.StringBuilder Report = new System.Text.StringBuilder(), Details = new System.Text.StringBuilder();
			int nPairs = 0, nExact = 0, nFailed = 0;
			Dictionary<string, int> Problems = new Dictionary<string, int>();
			Action<string> Count = s => { int n; Problems[s] = (Problems.TryGetValue( s, out n ) ? n : 0) + 1; };
			TextWriter Out = Console.Out;
			foreach( KeyValuePair<string, string> p in Ref.OrderBy( p => p.Key, StringComparer.OrdinalIgnoreCase ) ) {
				string sOurs;
				if( !Ours.TryGetValue( p.Key, out sOurs ) ) {
					Report.AppendLine( string.Format( "{0}: not in the second tree", p.Key ) );
					continue;
				}
				nPairs++;
				StringWriter W = new StringWriter();
				try {
					Console.SetOut( W );
					ApeCompare.Run( ApeFile.Read( File.ReadAllBytes( sOurs ) ), ApeFile.Read( File.ReadAllBytes( p.Value ) ) );
				} catch( Exception e ) {
					Console.SetOut( Out );
					Report.AppendLine( string.Format( "{0}: compare failed: {1}", p.Key, e.Message ) );
					nFailed++;
					continue;
				} finally {
					Console.SetOut( Out );
				}
				string s = W.ToString();
				List<string> Issues = new List<string>();
				System.Text.RegularExpressions.Match m;
				m = System.Text.RegularExpressions.Regex.Match( s, @"triangles: source (\d+), ours (\d+); matched (\d+) \(([\d.]+)%\), matched reversed (\d+), missing (\d+), extra in ours (\d+)" );
				if( m.Success ) {
					if( m.Groups[6].Value != "0" ) Issues.Add( "missing " + m.Groups[6].Value + " of " + m.Groups[1].Value + " tris" );
					if( m.Groups[7].Value != "0" ) Issues.Add( "extra " + m.Groups[7].Value + " tris" );
					if( m.Groups[5].Value != "0" ) Issues.Add( "reversed " + m.Groups[5].Value + " tris" );
				}
				m = System.Text.RegularExpressions.Regex.Match( s, @"matched corners off: UV0 (\d+), color (\d+), normal (\d+)" );
				if( m.Success ) {
					if( m.Groups[1].Value != "0" ) Issues.Add( "UV0 off " + m.Groups[1].Value );
					if( m.Groups[2].Value != "0" ) Issues.Add( "color off " + m.Groups[2].Value );
					if( m.Groups[3].Value != "0" ) Issues.Add( "normal off " + m.Groups[3].Value );
				}
				m = System.Text.RegularExpressions.Regex.Match( s, @"other collision settings: (\d+); drawn/not drawn differs: (\d+)" );
				if( m.Success ) {
					if( m.Groups[1].Value != "0" ) Issues.Add( "collision off " + m.Groups[1].Value );
					if( m.Groups[2].Value != "0" ) Issues.Add( "drawn/not drawn off " + m.Groups[2].Value );
				}
				m = System.Text.RegularExpressions.Regex.Match( s, @"same lightmap flags[^:]*: (\d+) of (\d+)" );
				if( m.Success && m.Groups[1].Value != m.Groups[2].Value ) Issues.Add( "lightmap flags off " + (int.Parse( m.Groups[2].Value ) - int.Parse( m.Groups[1].Value )) );
				m = System.Text.RegularExpressions.Regex.Match( s, @"bones: (\d+) by name, (\d+) of ours not in the source, matrices off (\d+), parents off (\d+)" );
				if( m.Success ) {
					if( m.Groups[2].Value != "0" ) Issues.Add( "bones not in source " + m.Groups[2].Value );
					if( m.Groups[3].Value != "0" ) Issues.Add( "bone matrices off " + m.Groups[3].Value );
					if( m.Groups[4].Value != "0" ) Issues.Add( "bone parents off " + m.Groups[4].Value );
				}
				m = System.Text.RegularExpressions.Regex.Match( s, @"materials: (\d+) kinds in the source, (\d+) in ours, (\d+) the same" );
				if( m.Success && !(m.Groups[1].Value == m.Groups[3].Value && m.Groups[2].Value == m.Groups[3].Value) ) Issues.Add( string.Format( "materials {0}/{1} same of {2}", m.Groups[3].Value, m.Groups[2].Value, m.Groups[1].Value ) );
				foreach( string sIssue in Issues ) Count( System.Text.RegularExpressions.Regex.Replace( sIssue, @"[\d/ ]+(tris|same of \d+)?$", "" ).Trim() );
				if( Issues.Count == 0 ) {
					nExact++;
					Report.AppendLine( p.Key + ": same" );
				} else {
					Report.AppendLine( p.Key + ": " + string.Join( ", ", Issues ) );
					Details.AppendLine( "==== " + p.Key + " (" + p.Value + " vs " + sOurs + ")" );
					Details.Append( s );
				}
			}
			foreach( string s in Ours.Keys.Where( k => !Ref.ContainsKey( k ) ).OrderBy( k => k ) ) Report.AppendLine( s + ": not in the first tree" );
			File.WriteAllText( asArgs[3], Report.ToString() );
			File.WriteAllText( Path.ChangeExtension( asArgs[3], null ) + "_details.txt", Details.ToString() );
			Console.WriteLine( "{0} meshes in both: {1} the same, {2} not, {3} failed; {4} only in the first, {5} only in the second", nPairs, nExact, nPairs - nExact - nFailed, nFailed,
				Ref.Keys.Count( k => !Ours.ContainsKey( k ) ), Ours.Keys.Count( k => !Ref.ContainsKey( k ) ) );
			foreach( KeyValuePair<string, int> p in Problems.OrderByDescending( p => p.Value ) ) Console.WriteLine( "  {0,5} meshes: {1}", p.Value, p.Key );
			return 0;
		}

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

		static int _Worlds( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				_Usage();
				return 1;
			}
			HashSet<string> Wanted = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			Dictionary<string, string> MaxScenes = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			for( int i = 3; i < asArgs.Length; i++ ) {
				if( asArgs[i] == "--max" && i + 1 < asArgs.Length ) {
					// The art's .max scenes (optional): a world's is the one named as it is...
					foreach( string sFile in Directory.EnumerateFiles( asArgs[++i], "*.max", SearchOption.AllDirectories ) ) {
						MaxScenes[Path.GetFileNameWithoutExtension( sFile )] = sFile;
					}
				} else {
					Wanted.Add( asArgs[i] );
				}
			}
			int nWritten = 0, nFailed = 0;
			List<string> Twice = new List<string>();		// (the worlds that need a second compile: SecondCompile.cs)
			Dictionary<string, MaxColors> LoadedScenes = new Dictionary<string, MaxColors>( StringComparer.OrdinalIgnoreCase );
			bool bRecover = Wanted.Remove( "--recover" );
			// (--refit: fit even where a stored answer matches, Recovered\<world>.txt beside unpasm.exe)
			bool bRefit = Wanted.Remove( "--refit" );
			// (--makewalk <folder>: "#! walk" lines from the designers' source there, and the world made with them: WalkMaker.cs)
			int nMakeWalk = Array.IndexOf( asArgs, "--makewalk" );
			string sMakeWalk = nMakeWalk > 0 ? asArgs[nMakeWalk + 1] : null;
			if( sMakeWalk != null ) { Wanted.Remove( "--makewalk" ); Wanted.Remove( sMakeWalk ); WalkMaker.s_bSay = Wanted.Remove( "-v" ); }
			if( Wanted.Remove( "--nostepkey" ) ) ApeTris.StepKey = false;				// (a triangle "#! apetris -step" moved keyed for "#! order" by its corners as moved, as before 12/23)
			// (--kinds, --kindsdirect: every world as its data file's "#! kinds" / "#! kinds direct" would have it)
			bool bKinds = Wanted.Remove( "--kinds" ), bKindsDirect = Wanted.Remove( "--kindsdirect" );
			// (the exact extraction rules of 12/23, each as before with its switch: DecompileWorld.cs)
			if( Wanted.Remove( "--novrrule" ) ) Decompile.VrRule = false;				// (vertex radiosity or painted by the count of colours, as before 12/24)
			if( Wanted.Remove( "--nocullnone" ) ) DecompileWorld.CullNone = false;			// (an object's cull distance of 1e30 written as its square root)
			if( Wanted.Remove( "--noshapepre" ) ) DecompileWorld.ShapePre = false;			// (a shape's compiled matrix written back as it is, its sizes over the rows' lengths)
			if( Wanted.Remove( "--noportalorder" ) ) DecompileWorld.PortalOrder = false;	// (a cell's faces and edges in unpasm's own order, whichever way pasm's portals then face)
			if( Wanted.Remove( "--nofacenormals" ) ) DecompileWorld.FaceNormals = false;	// (a cell face's normal the compiled plane's as it is: pasm unitizes it once more)
			if( Wanted.Remove( "--nofacepoints" ) ) DecompileWorld.FacePoints = false;		// (a cell face's point the average of its rebuilt corners, not the compiled plane's)
			if( Wanted.Remove( "--nocellfit" ) ) DecompileWorld.CellFit = false;			// (a cell's corners where three planes meet, not moved to give pasm's spheres and boxes)
			if( Wanted.Remove( "--noportalrects" ) ) DecompileWorld.PortalRects = false;	// (the longest edge of a face pasm boxes into a portal as unpasm's own order has it)
			using( Mst Master = new Mst( asArgs[1] ) ) {
				Dictionary<string, int[]> Sizes = LightMapSettings.LightMapSizes( Master );
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" && (Wanted.Count == 0 || Wanted.Contains( e.Base )) ) ) {
					try {
						string sWorld = Entry.Base.ToLowerInvariant();
						string sDir = Path.Combine( asArgs[2], "Worlds", sWorld );
						Directory.CreateDirectory( sDir );
						// (the .wld and its .aid where the layout puts them, pasmlayout.csv by default: the top of pasm's local
						// folder; the reports beside them stay in Worlds\<world>\)
						string sWldDir = Path.Combine( asArgs[2], OutLayout.Folder( sWorld + ".wld", Path.Combine( "Worlds", sWorld ) ) );
						Directory.CreateDirectory( sWldDir );
						XbWorld w = XbWorld.Read( Master, Entry );
						if( SecondCompile.Needs( w ) ) Twice.Add( sWorld );
						// (--recover: the lightmap-only lights, sky, ambient floor and non-blocking occluders, from the lightmaps)
						LmRecovery Rec = !bRecover ? null : (bRefit ? null : LmRecovery.FromStore( w, Entry.Base, LmRecovery.KeyBytes( Master, Entry ) )) ?? LmRecovery.Run( Master, w, 300000 );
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
						if( Colors.Primary == null ) Decompile.SetVrCorners( false );		// (Decompile.VrRule: vertex radiosity corners black)
						if( bStoredColors ) r.Warnings.Insert( 0, string.Format( "{0} vertex radiosity vertices' art colors from the stored answer", LmData.ApplyColors( r.Ape, Rec.ColorLines ) ) );
						Decompile.SetVrCorners( true );			// (Decompile.VrRule: painted corners as retail has them)
						// (a stored answer made by lmdata: flags of lights the compiled world keeps, then its triangle edits, each through
						// apetris as it was made by hand; its .aid lines over the measured ones)
						if( Rec != null ) LmData.ApplyLightFixes( r.Ape, Rec.LightFixes );
						if( sMakeWalk != null && Rec != null ) {
							string sDes = Path.Combine( sMakeWalk, sWorld + ".wld" );
							if( !File.Exists( sDes ) ) throw new Exception( "no source of the designers' to make the walk from: " + sDes );
							var Say = new System.Text.StringBuilder();
							int nOwn; ApeFile fDes = ApeFile.Read( File.ReadAllBytes( sDes ) );
							Rec.Walk = WalkMaker.Make( r.Ape, fDes, Say, false, out nOwn, new PasmClip( Master.Read( Entry ) ), w );
							Func<List<string>, int> KeysOf = z => { ApeFile c = ApeFile.Read( r.Ape.Write() ); LmWalk.Apply( c, z.Select( x => x.Substring( 8 ) ).ToList() ); return WorldKeys.Right( c, w, Master.Read( Entry ) ); };
							if( nOwn > 0 ) {
								var Say2 = new System.Text.StringBuilder(); var Front = WalkMaker.Make( r.Ape, fDes, Say2, true, out nOwn, new PasmClip( Master.Read( Entry ) ), w );
								int nEnd = KeysOf( Rec.Walk ), nFront = KeysOf( Front );
								Say.AppendFormat( " (at their kinds' end {0} volume keys right, at the start {1})", nEnd, nFront );
								if( nFront > nEnd || (nFront == nEnd && Environment.GetEnvironmentVariable( "WALKFRONT" ) != null) ) Rec.Walk = Front;
							}
							// (a kind of nothing but undrawn triangles with no collision has only the designers' word: left out where retail's volume keys
							// agree better without it, Journey 2's "startstop")
							for( int nK = Rec.Walk.Count - 2; nK >= 0; nK-- ) {
								if( !Rec.Walk[nK].StartsWith( "#! walk kind " ) || !Rec.Walk[nK + 1].StartsWith( "#! walk tris " ) ) continue;
								if( !WalkMaker.BareKinds.Contains( Rec.Walk.Take( nK ).Count( x => x.StartsWith( "#! walk kind " ) ) ) ) continue;
								var Less = Rec.Walk.Take( nK ).Concat( Rec.Walk.Skip( nK + 2 ) ).ToList();
								if( KeysOf( Less ) > KeysOf( Rec.Walk ) ) { Rec.Walk = Less; Say.AppendFormat( "; a kind of {0} undrawn ones left out by the keys", "bare" ); }
							}
							Directory.CreateDirectory( Path.Combine( asArgs[2], "Walk" ) );
							File.WriteAllLines( Path.Combine( asArgs[2], "Walk", sWorld + ".txt" ), Rec.Walk );
							Rec.Walk = Rec.Walk.Select( x => x.Substring( 8 ) ).ToList(); Rec.OnlyWalk();
							Console.WriteLine( "{0,-14} {1}", sWorld, Say );
						}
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
							// (all the edits on one copy of the world in memory, as apetris makes each: the world written and read back once,
							// checked to rewrite byte for byte, as the command checks its file; until 12/10 each edit went through two temp
							// files, which made this step ten times slower with the 10,000 edit lines the data files hold now)...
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
						// (and, where the answer has lmdata's kind places ("#! mtlorder", from the designers' source), each segment's
						// materials in the order of their kinds' first places in the designers' walk, which is pasm's order inside every
						// volume; UNPASM_KINDORDER=0 leaves them out, =own sorts by kinds told from our own materials instead, any world)
						string sKindOrder = Environment.GetEnvironmentVariable( "UNPASM_KINDORDER" );
						bool bOwnKinds = sKindOrder == "own";
						LmData.OrderWind = Rec != null && Rec.OrderWind;
						if( Rec != null && Rec.Order.Count > 0 ) r.Warnings.Insert( 0, LmData.ApplyOrder( r.Ape, w, Rec.Order, bOwnKinds, bOwnKinds || sKindOrder == "0" ? null : Rec.MtlOrder, BeforeEdits ) );
						// (and no triangle at exactly 45 degrees between x and y, which pasm's chart layout projects edge-on)
						// (only with UNPASM_BREAKTIES=1: pasm3.exe's fault; the 2003 pasm lays those charts out properly)
						string sTies = Environment.GetEnvironmentVariable( "UNPASM_BREAKTIES" ) == "1" ? LmData.BreakChartTies( r.Ape ) : null;
						if( sTies != null ) r.Warnings.Insert( 0, sTies );
						// (and, where the answer says so ("#! snapcells"), each vertex stepped back to its own side of the vis cell planes,
						// last of all; the budget below is the unsnapped source's, as worker 2's candidate had it)
						if( Rec != null && Rec.SnapCells != null ) {
							int nTrisBefore;
							fMetricBefore = LmData.SourceAreaMetric( r.Ape, out nTrisBefore );
							r.Warnings.Insert( 0, LmData.SnapCells( r.Ape, Rec.SnapCells ) );
						}
						// (and every material whose base layer has no name in LIGHTMAP_SLOT gets its segment's there, last of all: pasm's
						// KongMatProperties_t::Equals compares every texture slot, so our lightmapped materials, named by their volume's
						// lightmap, never merge across volumes, while unlit ones (DO_NOT_LM, vertex radiosity) merged world-wide and took
						// a place in each volume's material sequence (GetIdenticalMaterial, AddMatToSeg) ahead of its lit ones, which
						// retail's atlas shows they did not have (Work5 notes 12/03); only where the answer says so ("#! u1tag"), since the tag
						// lost in pasm on City 2 and Research 2; UNPASM_U1TAG=0 leaves them as they were even then)...
						if( Rec != null && Rec.U1Tag && !(bKinds || bKindsDirect || Rec.Kinds) && Environment.GetEnvironmentVariable( "UNPASM_U1TAG" ) != "0" ) {
							int nTagged = LmData.TagUnlitSlot( r.Ape );
							if( nTagged > 0 ) r.Warnings.Insert( 0, string.Format( "{0} materials without a lightmap name tagged with their segment's", nTagged ) );
						}
						// (and, only where the answer says so ("#! backs"), two-sided materials' backs written out in the order pasm cut
						// them from the designers' triangles, after the order lines; the budget below counts them as written: worker 4 12/08)...
						if( Rec != null && Rec.Backs.Count > 0 ) r.Warnings.Insert( 0, LmData.WriteBacks( r.Ape, Rec.Backs ) );
						// (and, only where the answer says so ("#! uncut" [oneseg]), the cut pieces put back together, last of all; the budget
						// stays the pieces' area metric, which is what pasm sums over its own cut triangles: worker 1 prototype 12/08)...
						if( Rec != null && Rec.Uncut ) {
							if( fMetricBefore < 0 ) { int nTrisUncut; fMetricBefore = LmData.SourceAreaMetric( r.Ape, out nTrisUncut ); }
							r.Warnings.Insert( 0, LmUncut.ApplyFrom( r.Ape, w, Rec ) );		// (the data file's "#! uncut..." lines: Uncut.cs)
						}
						r.Ape.DropFlatMaterials();
						// (and, only where the data file says so ("#! kinds" [direct]), the materials as pasm's one kong segment had them,
						// last of all: KindOrder.cs.  The budget stays the one of the source before it: the same triangles in another order)...
						if( bKinds || bKindsDirect || (Rec != null && (Rec.Kinds || Rec.ListCorners || Rec.ListOrder.Count > 0)) ) {
							if( fMetricBefore < 0 ) { int nTrisKinds; fMetricBefore = LmData.SourceAreaMetric( r.Ape, out nTrisKinds ); }
							foreach( string sKinds in KindOrder.Step( r.Ape, w, bKinds || bKindsDirect || (Rec != null && Rec.Kinds), bKindsDirect || (Rec != null && Rec.KindsDirect), Rec != null && Rec.ListCorners, Rec != null ? Rec.ListOrder : null ) ) r.Warnings.Insert( 0, sKinds );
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
							// (the fitted lights as lmapply / lmrefine read them, for refining against pasm's bake)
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
			// (a run of named worlds would leave the others out of the list)
			if( Wanted.Count == 0 ) SecondCompile.Write( asArgs[2], Twice );
			Console.WriteLine( "unpasm: {0} worlds written, {1} failed ({2}).", nWritten, nFailed, OutLayout.Describe() );
			return nFailed > 0 ? 2 : 0;
		}

		// vrguess <mst> [<world>...] [-v]: the decompiler's vertex radiosity guess (more than 4 colours) and its two tests
		// (Decompile.VrVerdict) on every unlit world material, against the stored answer's "#! vertrad" / "#! novertrad"
		// lines (the designers' flags for a campaign world), compiled material by compiled material...
		static int _VrGuess( string[] asArgs ) {
			List<string> Wanted = asArgs.Skip( 2 ).Where( s => !s.StartsWith( "-" ) ).Select( s => s.ToLowerInvariant() ).ToList();
			bool bAll = asArgs.Contains( "-v" );
			int[] anSum = new int[8];
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" && (Wanted.Count == 0 || Wanted.Contains( e.Base.ToLowerInvariant() )) ) ) {
					byte[] aWorld = Master.Read( Entry );
					XbWorld w = XbWorld.Read( aWorld, Master.ApeVersion );
					LmRecovery Rec = LmRecovery.FromStore( w, Entry.Base, aWorld );
					Decompile.VrFloors Floors = Decompile.WorldVrFloor( w );
					int[] anFloor = Floors.For( null );
					// (designers' not / the guess says yes; of those caught by grey, by all under, by a split; designers' yes / guess
					// yes; of those called not by grey, by all under, split)
					int[] an = new int[8];
					var Lines = new List<string>();
					bool bLit = w.Meshes.Any( m => m.Materials.Any( x => x.LightMaps.Count > 0 ) );
					for( int nVol = 0; bLit && nVol < w.Meshes.Count; nVol++ ) {
						XbMesh Mesh = w.Meshes[nVol];
						for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
							XbMaterial x = Mesh.Materials[nMtl];
							bool bGuess, bGrey; int nUnder, nTris;
							if( !Decompile.VrGuessOf( Mesh, x, out bGuess ) || !bGuess ) continue;
							Decompile.VrVerdict( Mesh, x, Floors.For( x ), out bGrey, out nUnder, out nTris );
							// (a line is stored only where the guess is not the source's flag: no line = the guess is right, or unknown)
							bool bHave = Rec != null && Rec.VertRad.ContainsKey( x );
							bool bTruth = !bHave || Rec.VertRad[x];
							int nKind = bGrey ? 1 : nUnder == nTris ? 2 : nUnder > 0 ? 3 : 0;
							{ int nBase = bTruth ? 4 : 0; an[nBase]++; if( nKind > 0 ) an[nBase + nKind]++; }
							if( nKind > 0 || (bHave && !bTruth) || bAll ) {
								Lines.Add( string.Format( "  vol{0:00}:{1:000} {2,-14} stored {3,-9} tests: {4} ({5} of {6} triangles under the floor)", nVol, nMtl, x.Layers[0] != null ? x.Layers[0].Name : "-",
									!bHave ? "-" : bTruth ? "vertrad" : "novertrad", nKind == 0 ? "vertrad" : nKind == 1 ? "NOT (grey, none at the floor)" : nKind == 2 ? "NOT (all under the floor)" : "SPLIT", nUnder, nTris ) );
							}
						}
					}
					Console.WriteLine( "{0,-12} floor {1}/{2}/{3} (stored answer {4}); guessed vertex radiosity: stored novertrad {5} (tests catch {6} grey, {7} all under, {8} split), no line {9} (tests flag {10} grey, {11} all under, {12} split)",
						Entry.Base.ToLowerInvariant(), anFloor[0], anFloor[1], anFloor[2], Rec == null ? "none" : Rec.Floor[0] + "/" + Rec.Floor[1] + "/" + Rec.Floor[2], an[0], an[1], an[2], an[3], an[4], an[5], an[6], an[7] );
					foreach( string s in Lines ) Console.WriteLine( s );
					for( int k = 0; k < 8; k++ ) anSum[k] += an[k];
				}
			}
			Console.WriteLine( "total: stored novertrad the guess calls vertex radiosity {0} (tests catch {1} grey, {2} all under, {3} split); no line (the guess stands) {4} (tests flag {5} grey, {6} all under, {7} split)",
				anSum[0], anSum[1], anSum[2], anSum[3], anSum[4], anSum[5], anSum[6], anSum[7] );
			return 0;
		}

		// What the compiled data says about the lightmapper's per-material and per-light settings...
		static int _LMAudit( string[] asArgs ) {
			using( Mst Master = new Mst( asArgs[1] ) ) {
				int nWLit = 0, nWUnlitFlat = 0, nWUnlitVaried = 0, nWSkipped = 0, nMulti = 0, nMultiSameUV = 0;
				Dictionary<string, int> LMCounts = new Dictionary<string, int>(), Motifs = new Dictionary<string, int>();
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" ) ) {
					XbWorld w = XbWorld.Read( Master, Entry );
					foreach( XbMesh m in w.Meshes ) {
						foreach( XbMaterial x in m.Materials ) {
							string sSurf = Shaders.Surface[x.SurfaceShader].Name;
							int n;
							LMCounts[x.LightMaps.Count.ToString()] = (LMCounts.TryGetValue( x.LightMaps.Count.ToString(), out n ) ? n : 0) + 1;
							foreach( XbLightMap l in x.LightMaps ) {
								string sKey = l.MotifValue == 0 ? "0" : ((l.MotifValue & 0xffff0000) != 0 ? "light ID" : "motif index");
								Motifs[sKey] = (Motifs.TryGetValue( sKey, out n ) ? n : 0) + 1;
							}
							if( sSurf.StartsWith( "ADD_" ) ) {
								nWSkipped++;
								continue;
							}
							if( x.LightMaps.Count > 0 ) {
								nWLit++;
								if( x.LightMaps.Count > 1 ) {
									nMulti++;
									// Same UVs in every lightmap set?
									bool bSame = true;
									foreach( XbCluster c in x.Clusters ) {
										XbVB vb = m.VBs[c.VB];
										if( vb.LMTCCount < 2 ) { bSame = false; break; }
										foreach( int[] t in m.Triangles( c ).Take( 20 ) ) {
											foreach( int i in t ) {
												XbMesh.Vertex v = m.GetVertex( c.VB, i );
												for( int s = 1; s < v.LMU.Length; s++ ) {
													if( v.LMU[s] != v.LMU[0] || v.LMV[s] != v.LMV[0] ) bSame = false;
												}
											}
										}
									}
									if( bSame ) nMultiSameUV++;
								}
								continue;
							}
							// Unlit: are its vertex colors all one color (as exported) or varied (baked vertex radiosity)?
							HashSet<uint> Colors = new HashSet<uint>();
							foreach( XbCluster c in x.Clusters ) {
								foreach( int[] t in m.Triangles( c ) ) {
									foreach( int i in t ) {
										Colors.Add( m.GetVertex( c.VB, i ).ARGB );
									}
								}
								if( Colors.Count > 4 ) break;
							}
							if( Colors.Count > 4 ) nWUnlitVaried++; else nWUnlitFlat++;
						}
					}
				}
				Console.WriteLine( "world materials: {0} lightmapped, {1} unlit with flat colors, {2} unlit with varied colors, {3} additive (never lit)", nWLit, nWUnlitFlat, nWUnlitVaried, nWSkipped );
				Console.WriteLine( "  lightmaps a material: {0}", string.Join( ", ", LMCounts.OrderBy( p => p.Key ).Select( p => p.Key + ": " + p.Value ) ) );
				Console.WriteLine( "  lightmap motif values: {0}", string.Join( ", ", Motifs.Select( p => p.Key + ": " + p.Value ) ) );
				Console.WriteLine( "  materials with 2+ lightmaps: {0} ({1} with the same UVs in each set)", nMulti, nMultiSameUV );

				// Object meshes made with lightmap UVs: which materials got (placeholder) lightmap registers...
				int nMeshes = 0, nWith = 0, nWithout = 0;
				Dictionary<string, int> Names = new Dictionary<string, int>();
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "ape" && (e.Flags & 0x2) != 0 ) ) {
					XbMesh m = XbMesh.Read( Master, Entry );
					nMeshes++;
					foreach( XbMaterial x in m.Materials ) {
						if( x.LightMaps.Count > 0 ) {
							nWith++;
							string s = x.LightMaps[0].Tex != null ? x.LightMaps[0].Tex.Name : "(none)";
							int n;
							Names[s] = (Names.TryGetValue( s, out n ) ? n : 0) + 1;
						} else {
							nWithout++;
						}
					}
				}
				Console.WriteLine( "meshes with lightmap UVs: {0}; materials with lightmap registers {1} (names: {2}), without {3}", nMeshes, nWith,
					string.Join( ", ", Names.OrderByDescending( p => p.Value ).Take( 4 ).Select( p => p.Key + " " + p.Value ) ), nWithout );
				Dictionary<string, int> Flags = new Dictionary<string, int>();
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "ape" ) ) {
					string s = "0x" + Entry.Flags.ToString( "x" );
					int n;
					Flags[s] = (Flags.TryGetValue( s, out n ) ? n : 0) + 1;
				}
				Console.WriteLine( "  .ape entry flags: {0}", string.Join( ", ", Flags.Select( p => p.Key + ": " + p.Value ) ) );
			}
			return 0;
		}

		// Each world's lightmapper settings, measured...
		static int _LMSettings( string[] asArgs ) {
			HashSet<string> Wanted = new HashSet<string>( asArgs.Skip( 2 ), StringComparer.OrdinalIgnoreCase );
			using( Mst Master = new Mst( asArgs[1] ) ) {
				Dictionary<string, int[]> Sizes = LightMapSettings.LightMapSizes( Master );
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" && (Wanted.Count == 0 || Wanted.Contains( e.Base )) ) ) {
					LightMapSettings s = LightMapSettings.Measure( XbWorld.Read( Master, Entry ), Sizes );
					if( !s.HasLightMaps ) {
						Console.WriteLine( "{0,-14} no lightmaps", Entry.Base );
						continue;
					}
					List<double> v = s.VolumeSampleSizes.OrderBy( x => x ).ToList();
					Console.WriteLine( "{0,-14} {1,5} lit tris in {2,2} volumes, {3,3} maps; sample size {4:0.00} (volumes {5:0.00}..{6:0.00}, median {7:0.00}); budget {8:0.00}-{9} MB -> {10}",
						Entry.Base, s.LitTris, s.LitVolumes, s.LightMaps, s.BaseSampleSize, v[0], v[v.Count - 1], v[v.Count / 2], s.MBMin,
						double.IsInfinity( s.MBMax ) ? "any" : s.MBMax.ToString( "0.00" ), s.MB );
				}
			}
			return 0;
		}

		// One world's lightmapped triangles that both files have (lmcompare's key: corners to 0.01), with both
		// lightmaps, for a 3D viewer, gzipped: "LMV1", texture counts (first, second), triangle count; each texture
		// (first's, then second's) as u16 width, u16 height and RGB rows top first; then each triangle, by texture
		// pair, as u16 first's texture, u16 second's, 3 floats of the normal from its winding, 9 floats of corners
		// (sorted, so the winding is only in the normal) and 6 + 6 floats of lightmap UVs...
		static void _LMExport( string sFile, Dictionary<string, Tuple<XbTex, double[], double[]>> La, Dictionary<string, Tuple<XbTex, double[], double[]>> Lb ) {
			List<XbTex> TexA = new List<XbTex>(), TexB = new List<XbTex>();
			Dictionary<XbTex, int> IdxA = new Dictionary<XbTex, int>(), IdxB = new Dictionary<XbTex, int>();
			var Tris = new List<Tuple<int, int, double[], double[], double[]>>();
			foreach( var kv in La ) {
				Tuple<XbTex, double[], double[]> tb;
				if( !Lb.TryGetValue( kv.Key, out tb ) ) continue;
				int a, b;
				if( !IdxA.TryGetValue( kv.Value.Item1, out a ) ) { IdxA[kv.Value.Item1] = a = TexA.Count; TexA.Add( kv.Value.Item1 ); }
				if( !IdxB.TryGetValue( tb.Item1, out b ) ) { IdxB[tb.Item1] = b = TexB.Count; TexB.Add( tb.Item1 ); }
				Tris.Add( Tuple.Create( a, b, kv.Value.Item3, kv.Value.Item2, tb.Item2 ) );
			}
			Tris.Sort( ( x, y ) => x.Item1 != y.Item1 ? x.Item1.CompareTo( y.Item1 ) : x.Item2.CompareTo( y.Item2 ) );
			using( FileStream fs = File.Create( sFile ) )
			using( System.IO.Compression.GZipStream gz = new System.IO.Compression.GZipStream( fs, System.IO.Compression.CompressionLevel.Optimal ) )
			using( BinaryWriter W = new BinaryWriter( gz ) ) {
				W.Write( 0x31564d4cu );
				W.Write( TexA.Count ); W.Write( TexB.Count ); W.Write( Tris.Count );
				foreach( XbTex T in TexA.Concat( TexB ) ) {
					W.Write( (ushort)T.Width ); W.Write( (ushort)T.Height );
					byte[] aRGB = new byte[T.Width * T.Height * 3];
					for( int i = 0; i < T.Width * T.Height; i++ ) {
						uint n = T.ARGB[i];
						aRGB[i * 3] = (byte)(n >> 16); aRGB[i * 3 + 1] = (byte)(n >> 8); aRGB[i * 3 + 2] = (byte)n;
					}
					W.Write( aRGB );
				}
				foreach( var t in Tris ) {
					W.Write( (ushort)t.Item1 ); W.Write( (ushort)t.Item2 );
					for( int k = 0; k < 12; k++ ) W.Write( (float)t.Item3[k] );
					for( int k = 0; k < 6; k++ ) W.Write( (float)t.Item4[k] );
					for( int k = 0; k < 6; k++ ) W.Write( (float)t.Item5[k] );
				}
			}
		}

		// lmbudget <retail mst> <rebuilt mst> [retail=rebuilt ...]: for each world retail lightmapped, the light_map_mbs that gives
		// retail's lumel size: from retail's own geometry, and, where the rebuilt world is lightmapped too, from
		// its geometry (the lit area metric pasm divides by the budget), and a value both ranges share...
		static int _LMBudget( string[] asArgs ) {
			var IC = System.Globalization.CultureInfo.InvariantCulture;
			// retail=rebuilt pairs for worlds the rebuild has under another name...
			Dictionary<string, string> Pairs = asArgs.Skip( 3 ).Where( s => s.Contains( "=" ) ).ToDictionary( s => s.Split( '=' )[0], s => s.Split( '=' )[1], StringComparer.OrdinalIgnoreCase );
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				Dictionary<string, int[]> SizesA = LightMapSettings.LightMapSizes( A ), SizesB = LightMapSettings.LightMapSizes( B );
				foreach( MstEntry Ea in A.Entries.Where( e => e.Ext == "wld" ).OrderBy( e => e.Base ) ) {
					LightMapSettings a = LightMapSettings.Measure( XbWorld.Read( A, Ea ), SizesA );
					if( !a.HasLightMaps ) {
						continue;
					}
					MstEntry Eb = B.Find( Pairs.ContainsKey( Ea.Base ) ? Pairs[Ea.Base] + ".wld" : Ea.Name );
					LightMapSettings b = Eb != null ? LightMapSettings.Measure( XbWorld.Read( B, Eb ), SizesB ) : null;
					double fMin = a.MBMin, fMax = a.MBMax;
					string sB = Eb == null ? "not in the rebuilt file" : !b.HasLightMaps ? "rebuilt unlit" : "";
					if( b != null && b.HasLightMaps ) {
						double bMin, bMax;
						LightMapSettings.BudgetRange( b.AreaMetric, a.BaseSampleSize, out bMin, out bMax );
						sB = string.Format( IC, "rebuilt area {0:0.###} ({1:+0.00;-0.00}%), {2:0.00}-{3} MB", b.AreaMetric, 100 * (b.AreaMetric / a.AreaMetric - 1),
							bMin, double.IsInfinity( bMax ) ? "any" : bMax.ToString( "0.00", IC ) );
						fMin = Math.Max( fMin, bMin );
						fMax = Math.Min( fMax, bMax );
						if( fMin >= fMax ) {
							fMin = bMin;		// the rebuilt geometry decides what pasm will do with it
							fMax = bMax;
						}
					}
					Console.WriteLine( string.Format( IC, "{0,-14} lumel {1:0.0#}  retail area {2:0.###}, {3:0.00}-{4} MB; {5}  -> light_map_mbs={6}",
						Ea.Base, a.BaseSampleSize, a.AreaMetric, a.MBMin, double.IsInfinity( a.MBMax ) ? "any" : a.MBMax.ToString( "0.00", IC ), sB,
						LightMapSettings.RoundIn( fMin, fMax ).ToString( "0.###", IC ) ) );
				}
			}
			return 0;
		}

		// Every compiled world read (or the names given); a line each, more with -v...
		static int _WorldInfo( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" ) || asArgs.Contains( "-vv" ), bAll = asArgs.Contains( "-vv" );	// (-vv: every mesh and material)
			HashSet<string> Wanted = new HashSet<string>( asArgs.Skip( 2 ).Where( s => s != "-v" && s != "-vv" ), StringComparer.OrdinalIgnoreCase );
			int nRead = 0, nFailed = 0;
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry Entry in Master.Entries ) {
					if( Entry.Ext != "wld" || (Wanted.Count > 0 && !Wanted.Contains( Entry.Base )) ) {
						continue;
					}
					XbWorld w;
					try {
						w = XbWorld.Read( Master, Entry );
					} catch( Exception e ) {
						Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
						nFailed++;
						continue;
					}
					nRead++;
					int nTris = w.Meshes.Sum( m => m.Materials.Sum( x => x.Clusters.Sum( c => m.Triangles( c ).Count ) ) );
					int nLMs = w.Meshes.Sum( m => m.Materials.Count( x => x.LightMaps.Count > 0 ) );
					var Kinds = w.Shapes.GroupBy( s => s.Type ).OrderBy( g => g.Key ).Select( g => new[] { "point", "line", "spline", "box", "sphere", "cyl", "mesh" }[g.Key] + " " + g.Count() );
					Console.WriteLine( "{0,-14} {1,3} meshes ({2} tris, {3} lightmapped materials), {4} volumes, {5} cells, {6} portals, {7} lights, ambient {8} x{9:G3}, fog {10:G4}-{11:G4}, shapes: {12}",
						Entry.Base, w.Meshes.Count, nTris, nLMs, w.Volumes.Count, w.Cells.Count, w.Portals.Count, w.Lights.Count, w.Ambient, w.AmbientIntensity, w.FogStart, w.FogEnd, string.Join( ", ", Kinds ) );
					if( !bVerbose ) {
						continue;
					}
					foreach( XbMesh m in w.Meshes.Take( bAll ? int.MaxValue : 2 ) ) {
						Console.WriteLine( "  mesh {0}: VBs {1}", m.Name, string.Join( " ", m.VBs.Select( vb => vb.VtxCount + "v/fmt" + vb.InfoIndex + "/lm" + vb.LMTCCount + (vb.LMOffset != 0 ? "@" : "-") ) ) );
						foreach( XbMaterial x in m.Materials.Take( bAll ? int.MaxValue : 4 ) ) {
							Console.WriteLine( "    mtl {0} {1}: LMCount {2}, lightmaps [{3}], clusters' VBs [{4}]", Shaders.Surface[x.SurfaceShader].Name, _TexName( x.Layers[0] ), x.LMCount,
								string.Join( ", ", x.LightMaps.Select( l => _TexName( l.Tex ) + " st" + l.STIndex + " motif 0x" + l.MotifValue.ToString( "x" ) ) ), string.Join( ",", x.Clusters.Select( c => c.VB ).Distinct() ) );
						}
					}
					for( int v = 0; v < w.Volumes.Count; v++ ) {
						XbVisVolume x = w.Volumes[v];
						Console.WriteLine( "  volume {0}: id {1}, flags 0x{2:x}, r {3:G4} at {4}, cells {5}+{6}, portals [{7}], geo {8}, steps {9}/{10}", v, x.ID, x.Flags, x.Sphere.Radius, x.Sphere.Pos, x.CellFirst, x.CellCount, string.Join( ",", x.Portals ), x.WorldGeo, x.ActiveSteps, x.StepDecrement );
					}
					foreach( XbVisCell c in w.Cells.Take( 4 ) ) {
						Console.WriteLine( "  cell: volume {0}, r {1:G4} at {2}, {3} planes: {4}", c.Volume, c.Sphere.Radius, c.Sphere.Pos, c.Planes.Count, string.Join( " ", c.Planes.Take( 3 ).Select( p => "n" + p.Normal + " p" + p.Point ) ) );
					}
					foreach( XbVisPortal p in w.Portals.Take( 4 ) ) {
						Console.WriteLine( "  portal {0}: flags 0x{1:x}, volumes {2}/{3}, {4} verts {5}", p.ID, p.Flags, p.Volume[0], p.Volume[1], p.VertCount, string.Join( " ", p.Verts.Take( p.VertCount ) ) );
					}
					foreach( XbShapeInit s in w.Shapes.Take( 12 ) ) {
						Console.WriteLine( "  shape {0} at {1} parent {2}: {3}{4}{5}", s.Type, s.Mtx.Pos, s.Parent, s.MeshName ?? "", s.LightMaps.Any( l => l != null ) ? " LM " + string.Join( ",", s.LightMaps.Where( l => l != null ) ) : "",
							(s.ColorStreams.Count > 0 ? " colors " + s.ColorStreams.Count : "") + (s.Data != null ? " | " + s.Data.ToUserProps().Replace( "\r\n", "; " ) : "") );
					}
				}
			}
			Console.WriteLine( "unpasm: {0} worlds read, {1} failed.", nRead, nFailed );
			return nFailed > 0 ? 2 : 0;
		}

		// Every object mesh (.ape) decompiled to <out>/APE/<name>.ape, with its .aid when it has settings...
		// A compiled material's drawn corners' mean vertex colour (A R G B) and how many have a colour stream (mtlst)...
		static string _MeanCornerColor( XbMesh Mesh, XbMaterial m ) {
			double a = 0, r = 0, g = 0, b = 0;
			int n = 0;
			foreach( XbCluster c in m.Clusters ) {
				foreach( int[] t in Mesh.Triangles( c ) ) {
					foreach( int i in t ) {
						uint x = Mesh.GetVertex( c.VB, i ).ARGB;
						a += x >> 24; r += (x >> 16) & 0xff; g += (x >> 8) & 0xff; b += x & 0xff;
						n++;
					}
				}
			}
			return n == 0 ? "-" : string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:F1} {1:F1} {2:F1} {3:F1}", a / n, r / n, g / n, b / n );
		}

		// The decompiler's counts the meshes summary prints, in one order (a --child writes them, the parent adds them up)...
		static int[] _MeshCounts() {
			return new[] { Decompile.ExactMisses, Decompile.ExactWide, Decompile.ColorNudges, Decompile.OrphansUncovered, StripOrder.Solved, StripOrder.Already,
				StripOrder.Unsolved, StripOrder.FromVB, StripOrder.FUSolved, StripOrder.FULeft, Decompile.FlipsWritten, Decompile.FlipsLeft,
				StripOrder.WindingFixed, StripOrder.WindingLeft, Decompile.FacesKeptApart, Decompile.CopiesWritten,
				StripOrder.SumSolved, StripOrder.SumLeft, StripOrder.FromVBSearch, StripOrder.FromVBSearchColl, StripOrder.VBSearchLeft, StripOrder.VBSkeletonNone,
				Decompile.SegSumSolved, Decompile.SegSumLeft,
				Decompile.SumNudged, Decompile.SumNudgeLeft, Decompile.SegBoxFixed, Decompile.CollOnlyPlaced, Decompile.CollOnlySorted, Decompile.BoxSnapped, StripInvert.SampleFound, StripOrder.DupSolved, StripInvert.NearFound, Decompile.MultiSumSolved, Decompile.MultiSumLeft, StripInvert.BandFound, StripInvert.BandTried, StripInvert.BandNoSum, StripInvert.BandNoRun, StripInvert.TurnFound, StripInvert.TurnTried, StripInvert.SweepFound, StripInvert.SweepSolved,
				SphereFit.Fitted, SphereFit.Left, SphereFit.MeshFitted, SphereFit.MeshLeft, SphereFit.BoxFitted, SphereFit.BoxLeft,
				MeshOrders.Used, MeshOrders.NotUsed, Decompile.ListAsked, Decompile.ListKept, Decompile.ListKeptRight };
		}
		static void _AddMeshCounts( int[] a ) {
			Decompile.ExactMisses += a[0]; Decompile.ExactWide += a[1]; Decompile.ColorNudges += a[2]; Decompile.OrphansUncovered += a[3];
			StripOrder.Solved += a[4]; StripOrder.Already += a[5]; StripOrder.Unsolved += a[6]; StripOrder.FromVB += a[7];
			StripOrder.FUSolved += a[8]; StripOrder.FULeft += a[9]; Decompile.FlipsWritten += a[10]; Decompile.FlipsLeft += a[11];
			StripOrder.WindingFixed += a[12]; StripOrder.WindingLeft += a[13]; Decompile.FacesKeptApart += a[14]; Decompile.CopiesWritten += a[15];
			if( a.Length > 21 ) { StripOrder.SumSolved += a[16]; StripOrder.SumLeft += a[17]; StripOrder.FromVBSearch += a[18]; StripOrder.FromVBSearchColl += a[19]; StripOrder.VBSearchLeft += a[20]; StripOrder.VBSkeletonNone += a[21]; }
			if( a.Length > 23 ) { Decompile.SegSumSolved += a[22]; Decompile.SegSumLeft += a[23]; }
			if( a.Length > 31 ) { Decompile.SumNudged += a[24]; Decompile.SumNudgeLeft += a[25]; Decompile.SegBoxFixed += a[26]; Decompile.CollOnlyPlaced += a[27]; Decompile.CollOnlySorted += a[28]; Decompile.BoxSnapped += a[29]; StripInvert.SampleFound += a[30]; StripOrder.DupSolved += a[31]; }
			if( a.Length > 32 ) StripInvert.NearFound += a[32];
			if( a.Length > 34 ) { Decompile.MultiSumSolved += a[33]; Decompile.MultiSumLeft += a[34]; }
			if( a.Length > 38 ) { StripInvert.BandFound += a[35]; StripInvert.BandTried += a[36]; StripInvert.BandNoSum += a[37]; StripInvert.BandNoRun += a[38]; }
			if( a.Length > 40 ) { StripInvert.TurnFound += a[39]; StripInvert.TurnTried += a[40]; }
			if( a.Length > 41 ) StripInvert.SweepFound += a[41];
			if( a.Length > 42 ) StripInvert.SweepSolved += a[42];
			if( a.Length > 46 ) { SphereFit.Fitted += a[43]; SphereFit.Left += a[44]; SphereFit.MeshFitted += a[45]; SphereFit.MeshLeft += a[46]; }
			if( a.Length > 48 ) { SphereFit.BoxFitted += a[47]; SphereFit.BoxLeft += a[48]; }
			if( a.Length > 50 ) { MeshOrders.Used += a[49]; MeshOrders.NotUsed += a[50]; }
			if( a.Length > 53 ) { Decompile.ListAsked += a[51]; Decompile.ListKept += a[52]; Decompile.ListKeptRight += a[53]; }
		}

		// A mesh taken by this --child, when no other process has it yet...
		static bool _ClaimMesh( string sDir, string sName ) {
			try {
				using( new FileStream( Path.Combine( sDir, sName + ".claim" ), FileMode.CreateNew ) ) { }
				return true;
			} catch( IOException ) {
				return false;
			}
		}

		// An argument as the C runtime splits a command line back into them...
		static string _QuoteArg( string s ) {
			if( s.Length > 0 && s.IndexOfAny( new[] { ' ', '\t', '"' } ) < 0 ) return s;
			string t = s.Replace( "\"", "\\\"" );
			int nBs = 0;
			while( nBs < t.Length && t[t.Length - 1 - nBs] == '\\' ) nBs++;
			return "\"" + t + new string( '\\', nBs ) + "\"";
		}

		// standin <mst> <out folder> <mesh>... [-from <folder of .ape>]: the meshes of standins.csv written by themselves, those too
		// that the master holds (gormpmain1: Reactor 1 was baked with an older one; its stand-in is for that bake only, the mesh the
		// master gets is `meshes`').  -from: the meshes they are built from read there, not decompiled again...
		static int _StandIn( string[] asArgs ) {
			int nFrom = Array.IndexOf( asArgs, "-from" );
			string sFrom = nFrom > 0 ? asArgs[nFrom + 1] : null;
			Dictionary<string, StandInRecipe> All = DataFiles.StandIns();
			Directory.CreateDirectory( asArgs[2] );
			int nFailed = 0;
			using( Mst Master = new Mst( asArgs[1] ) ) {
				List<XbWorld> Worlds = null;
				foreach( string sMesh in asArgs.Skip( 3 ).Take( (nFrom > 0 ? nFrom : asArgs.Length) - 3 ) ) {
					StandInRecipe r;
					if( !All.TryGetValue( sMesh, out r ) ) {
						Console.WriteLine( "unpasm: {0}: no row in standins.csv", sMesh );
						nFailed++;
						continue;
					}
					Func<string, ApeFile> Decompiled = sName => {
						if( sFrom != null ) {
							return ApeFile.Read( File.ReadAllBytes( Directory.GetFiles( sFrom, sName + ".ape", SearchOption.AllDirectories ).First() ) );
						}
						string sNoAid;
						return Decompile.Mesh( XbMesh.Read( Master, Master.Find( sName + ".ape" ) ), out sNoAid );
					};
					ApeFile Ape = StandIn.Build( r, Decompiled, () => (Worlds = Worlds ?? Master.Entries.Where( e => e.Ext == "wld" ).Select( e => XbWorld.Read( Master, e ) ).ToList())
						.Where( w => w.Shapes.Any( s => sMesh.Equals( s.MeshName, StringComparison.OrdinalIgnoreCase ) ) ), sName => XbMesh.Read( Master, Master.Find( sName + ".ape" ) ) );
					File.WriteAllBytes( Path.Combine( asArgs[2], sMesh.ToLowerInvariant() + ".ape" ), Ape.Write() );
					Console.WriteLine( "unpasm: {0} = {1}", sMesh, r );
				}
			}
			return nFailed;
		}

		// meshes --jobs: n processes of this exe (meshes ... --child <folder> <k>) share out the jobs; their reports printed in
		// turn and their counts added to this process's; returns how many failed (a mesh no process finished counts)...
		static int _MeshChildren( string[] asArgs, List<KeyValuePair<string, MstEntry>> Jobs, int n, ref int nWritten, ref int nAids, ref int nStandIns, ref int nInWorld, ref int nShared ) {
			string sClaim = Path.Combine( Path.GetTempPath(), "unpasm_meshes_" + System.Diagnostics.Process.GetCurrentProcess().Id );
			if( Directory.Exists( sClaim ) ) Directory.Delete( sClaim, true );
			Directory.CreateDirectory( sClaim );
			List<string> Args = new List<string>();
			for( int i = 0; i < asArgs.Length; i++ ) {
				if( asArgs[i] == "--jobs" ) { i++; continue; }
				Args.Add( asArgs[i] );
			}
			string sExe = System.Reflection.Assembly.GetExecutingAssembly().Location;
			// (on Linux the assembly is a .dll, which cannot be started: start the app host beside it, or the process that runs it; Windows unchanged)
			if( Path.DirectorySeparatorChar == '/' && sExe.EndsWith( ".dll", StringComparison.OrdinalIgnoreCase ) ) { string sHost = sExe.Substring( 0, sExe.Length - 4 ); sExe = File.Exists( sHost ) ? sHost : System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName; }
			List<System.Diagnostics.Process> Kids = new List<System.Diagnostics.Process>();
			for( int k = 0; k < n; k++ ) {
				System.Diagnostics.ProcessStartInfo Psi = new System.Diagnostics.ProcessStartInfo( sExe, string.Join( " ", Args.Concat( new[] { "--child", sClaim, k.ToString() } ).Select( _QuoteArg ) ) );
				Psi.UseShellExecute = false;
				Psi.CreateNoWindow = true;
				Kids.Add( System.Diagnostics.Process.Start( Psi ) );
			}
			foreach( System.Diagnostics.Process p in Kids ) p.WaitForExit();
			int nFailed = 0;
			for( int k = 0; k < n; k++ ) {
				string sOut = Path.Combine( sClaim, "out_" + k + ".txt" ), sErr = Path.Combine( sClaim, "err_" + k + ".txt" ), sStats = Path.Combine( sClaim, "stats_" + k + ".txt" );
				if( File.Exists( sOut ) ) Console.Write( File.ReadAllText( sOut ) );
				if( File.Exists( sErr ) ) Console.Error.Write( File.ReadAllText( sErr ) );
				if( !File.Exists( sStats ) ) {
					Console.Error.WriteLine( "unpasm: meshes process {0} stopped before it finished (exit {1})", k, Kids[k].ExitCode );
					continue;
				}
				string[] asStats = File.ReadAllLines( sStats );
				int[] a = asStats[0].Split( ' ' ).Select( int.Parse ).ToArray();
				nWritten += a[0]; nAids += a[1]; nFailed += a[2]; nStandIns += a[3]; nInWorld += a[4]; nShared += a[5];
				_AddMeshCounts( asStats[1].Split( ' ' ).Select( int.Parse ).ToArray() );
			}
			foreach( KeyValuePair<string, MstEntry> j in Jobs ) {
				string sC = Path.Combine( sClaim, j.Key + ".claim" );
				if( !File.Exists( sC ) || File.ReadAllText( sC ) != "done" ) {
					Console.Error.WriteLine( "unpasm: {0}: no meshes process finished it", j.Key );
					nFailed++;
				}
			}
			// (what each mesh took, the longest first: --slowfirst)
			Directory.CreateDirectory( asArgs[2] );
			File.WriteAllLines( Path.Combine( asArgs[2], "times.tsv" ), Directory.GetFiles( sClaim, "times_*.txt" ).SelectMany( f => File.ReadAllLines( f ) )
				.OrderByDescending( l => double.Parse( l.Split( '\t' )[1], System.Globalization.CultureInfo.InvariantCulture ) ) );
			Directory.Delete( sClaim, true );
			return nFailed;
		}

		static int _Meshes( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				_Usage();
				return 1;
			}
			// --flat: every mesh in APE/, not grouped by the worlds that place it...
			bool bFlat = asArgs.Skip( 3 ).Contains( "--flat" );
			// --jobs <n>: the meshes shared out among n processes of this exe, one a core by default (--jobs 1: all in this one);
			// each mesh is decompiled as it is alone, so the files are the same whatever n (12/10: 48 min -> some 5 on 12 cores)...
			// (--child <folder> <k>: one of those processes: it takes each mesh no other has claimed in <folder>, biggest first,
			// writes its report there and its counts, and leaves the earlier output, the world lists and the summary to the parent)
			int nJobs = Environment.ProcessorCount;
			string sClaimDir = null, sChildNo = null, sSlowFirst = null;
			HashSet<string> Wanted = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			for( int i = 3; i < asArgs.Length; i++ ) {
				if( asArgs[i] == "--orders" && i + 1 < asArgs.Length ) { MeshOrders.Folder = asArgs[++i]; continue; }		// (a folder "meshorders" wrote: each mesh with a file there put back, not searched: MeshOrders.cs)
				if( asArgs[i] == "--nocollorder" ) { Decompile.CollOrder = false; continue; }		// (the triangle order without the collision data's: StripOrder.Refine)
				if( asArgs[i] == "--noinvert" ) { Decompile.Invert = false; continue; }		// (the triangle order without StripInvert)
				if( asArgs[i] == "--nobonedsegsum" ) { Decompile.BonedSegSum = false; continue; }		// (the segment's sphere sum for meshes without bones only)
				if( asArgs[i] == "--nolatestart" ) { StripOrder.LateStart = false; continue; }		// (StripInvert: a strip's first face after its second in their packet not tried at a later reset point)
				if( asArgs[i] == "--nolatestartall" ) { StripOrder.LateStartAll = false; continue; }		// (StripInvert: the first late start found kept, though it misses the sum it is held to)
				if( asArgs[i] == "--nohintstart" ) { StripOrder.HintStart = false; continue; }		// (StripInvert: a list solved without the collision data only not searched with it again from that order)
				if( asArgs[i] == "--twincoll" ) { StripOrder.TwinColl = true; continue; }		// (a list left with the collision data searched again, whole, with two same faces' collision triangles exchanged)
				if( asArgs[i] == "--nowidesweep" ) { StripInvert.WideSweep = false; continue; }		// (StripInvert: the wide search not also from the sweep's first orders)
				if( asArgs[i] == "--noshortmoves" ) { StripInvert.ShortClimb = 0; StripInvert.ShortPairNear = 0; continue; }		// (StripInvert: the wide search without the short moves judged by the stripper)
				if( asArgs[i] == "--shortmoves" && i + 2 < asArgs.Length ) { StripInvert.ShortClimb = int.Parse( asArgs[++i] ); StripInvert.ShortPairNear = int.Parse( asArgs[++i] ); continue; }		// (StripInvert: the places a short move may go, and how near a reset face a pair's moves must be)
				if( asArgs[i] == "--noforceclimb" ) { StripInvert.ForceClimb = false; continue; }		// (StripInvert: the wide search without the climb on forced runs)
				if( asArgs[i] == "--noforcehidown" ) { StripInvert.ForceHidOwn = false; continue; }		// (StripInvert: the climb with the hidden faces the searches before it learnt)
				if( asArgs[i] == "--noannealfirstuse" ) { StripInvert.AnnealFirstUse = false; continue; }		// (StripAnneal: every start from the search's own first order)
				if( asArgs[i] == "--nohiddenother" ) { StripInvert.HiddenOther = false; continue; }		// (StripAnneal: a piece's own hidden faces only)
				if( asArgs[i] == "--nodeadgoon" ) { StripInvert.DeadGoOn = false; continue; }		// (StripAnneal: a forced run ends where nothing left would do)
				if( asArgs[i] == "--annealaimhot" && i + 1 < asArgs.Length ) { StripInvert.AnnealAimHot = double.Parse( asArgs[++i], System.Globalization.CultureInfo.InvariantCulture ); continue; }
				if( asArgs[i] == "--noannealowed" ) { StripInvert.AnnealOwed = false; continue; }		// (those starts: no hidden face of a strip committed later taken for given)
				if( asArgs[i] == "--noannealaim" ) { StripInvert.AnnealAim = false; continue; }		// (StripAnneal: what the starts leave not annealed on with the moves for a face waited for)
				if( asArgs[i] == "--annealaim" && i + 2 < asArgs.Length ) { StripInvert.AnnealAimRuns = int.Parse( asArgs[++i] ); StripInvert.AnnealAimStarts = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--annealstill" && i + 1 < asArgs.Length ) { StripInvert.AnnealStill = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--annealpolish" && i + 1 < asArgs.Length ) { StripInvert.AnnealPolish = int.Parse( asArgs[++i] ); continue; }		// (StripAnneal: ForceClimb's runs on a start's best order; 0: none)
				if( asArgs[i] == "--forceruns" && i + 1 < asArgs.Length ) { StripInvert.ForceRuns = int.Parse( asArgs[++i] ); continue; }		// (StripInvert: the most forced runs a list)
				if( asArgs[i] == "--widemaxfaces" && i + 1 < asArgs.Length ) { StripInvert.WideMaxFaces = int.Parse( asArgs[++i] ); continue; }		// (StripInvert: the longest list the wide search takes; 1000, was 600)
				if( asArgs[i] == "--nowidesearch" ) { StripInvert.WideSearch = false; continue; }		// (StripInvert: a list the searches leave not searched once more furthest order first, with the ends of the order among a move's places and the strips' first faces turned)
				if( asArgs[i] == "--notwinrelabel" ) { StripInvert.TwinRelabel = false; continue; }		// (StripInvert: two same faces' collision triangles not exchanged where a round is wrong)
				if( asArgs[i] == "--latering" ) { StripOrder.LateRing = true; continue; }		// (StripInvert: a ring strip's first face tried at a reset point near it, from the order a search left)
				if( asArgs[i] == "--noseatmoves" ) { StripInvert.SeatMoves = false; continue; }		// (Drift without the paired move: a face put to its group and another put across the same stretch the other way)
				if( asArgs[i] == "--nodrift" ) { StripInvert.Drift = false; continue; }		// (a list left by the search not searched by many cheap runs)
				if( asArgs[i] == "--nooldfirst" ) { StripInvert.OldFirst = false; continue; }		// (a list left by the search not searched with its faces on an earlier list's vertices first, by number)
				if( asArgs[i] == "--nosibstart" ) { StripInvert.SibStart = false; continue; }		// (a list left by the search not searched from the order of a solved list that has some of its faces)
				if( asArgs[i] == "--noshapecarry" ) { Decompile.ShapeCarry = false; continue; }		// (a list left by the search not given the order a list of the same shape was solved with)
				if( asArgs[i] == "--notwincarry" ) { Decompile.TwinCarry = false; continue; }		// (a list left by the search not given the order its twin list of the mesh was solved with)
				if( asArgs[i] == "--nocombointurn" ) { Decompile.ComboInTurn = false; continue; }		// (ComboOrder: a material's lists climbed by their pull only)
				if( asArgs[i] == "--nosegmtlcolllod" ) { Decompile.SegMtlCollLod = false; continue; }		// (a collision triangle several LODs draw stands for no material)
				if( asArgs[i] == "--nousesrule" ) { StripOrder.UsesRule = false; continue; }		// (StripInvert's order not taken over one with the strips or first uses wrong that gives the sum)
				if( asArgs[i] == "--noloplace" ) { Decompile.LoPlace = false; continue; }		// (a list that ends lower taken as numbered first wherever its material stands)
				if( asArgs[i] == "--nocollrule" ) { StripOrder.CollRule = false; continue; }		// (StripInvert's order not taken over one that only breaks the collision data's order)
				if( asArgs[i] == "--exhaust" && i + 1 < asArgs.Length ) { StripInvert.ExhMaxFaces = int.Parse( asArgs[++i] ); continue; }		// (StripInvert: every valid order of a list of up to that many faces)
				if( asArgs[i] == "--nonocollrule" ) { StripOrder.NoCollRule = false; continue; }		// (a list with no collision data: the other searches' order kept where it is right)
				if( asArgs[i] == "--invertbudget" && i + 1 < asArgs.Length ) { StripOrder.InvertBudget = int.Parse( asArgs[++i] ); continue; }		// (StripInvert: stripper runs a list, 1500 as built)
				if( asArgs[i] == "--invertms" && i + 1 < asArgs.Length ) { StripInvert.MaxMs = int.Parse( asArgs[++i] ); continue; }		// (...and its time a list, 20000 as built, counted in work: --workperms)
				if( asArgs[i] == "--clockcaps" ) { StripInvert.ClockCaps = true; continue; }		// (StripInvert's time limits read off the clock, as before: the output depends on the machine's load)
				if( asArgs[i] == "--workperms" && i + 1 < asArgs.Length ) { StripInvert.WorkPerMs = double.Parse( asArgs[++i], System.Globalization.CultureInfo.InvariantCulture ); continue; }		// (StripInvert: stripper work counted as one millisecond)
				if( asArgs[i] == "--nohiddenswap" ) { StripInvert.HiddenSwap = false; continue; }		// (StripInvert reads list ties without the swaps' hidden degenerate faces, as o18)
				if( asArgs[i] == "--noindexcheck" ) { StripOrder.IndexCheck = false; continue; }		// (an order of the other searches right by its drawn faces is kept though its strips' indices differ, as o21)
				if( asArgs[i] == "--nointrosearch" ) { StripInvert.IntroSearch = false; continue; }		// (StripInvert: no third search with the order built again around a moved face, as o21)
				if( asArgs[i] == "--nojointsearch" ) { StripInvert.JointSearch = false; continue; }		// (StripInvert: no joint move of two region starts, as before)
				if( asArgs[i] == "--nohiddenlearn" ) { StripInvert.HiddenLearn = false; continue; }		// (no hidden swap face learnt from an experiment's small strip where no list face is odd, as o20)...
				if( asArgs[i] == "--norefinefaceorder" ) { StripOrder.RefineFaceOrder = false; continue; }		// (Refine: a packet whose order does not hold whole is left as it is, as before)
				if( asArgs[i] == "--noflipinvert" ) { Decompile.FlipInvert = false; continue; }		// (faces to flip: no StripInvert order with them turned back the art's way, as before)
				if( asArgs[i] == "--nosegmtlorder" ) { Decompile.SegMtlOrder = false; continue; }		// (a later segment's materials in the compiled order, as before)
				if( asArgs[i] == "--nocopyplace" ) { Decompile.CopyPlace = false; continue; }		// (the copies the stripper dropped after the rest, as before)
				if( asArgs[i] == "--nocopyseat" ) { Decompile.CopySeat = false; continue; }		// (a list with a dropped copy left as the order search and CopyPlace wrote it)
				if( asArgs[i] == "--nopacketseat" ) { Decompile.PacketSeat = false; continue; }		// (a list solved without its collision data left off its packets' order, as before)
				if( asArgs[i] == "--norepeatblock" ) { FirstUseClimb.RepeatBlock = false; continue; }		// (a list's repeated faces are not tried as one block)
				if( asArgs[i] == "--nofirstuseclimb" ) { Decompile.FirstUseClimbOn = false; continue; }		// (a list the searches leave is left, as before)
				if( asArgs[i] == "--noorphanplace" ) { Decompile.OrphanPlace = false; continue; }		// (NO_DRAW runs at the segment's end, as before)
				if( asArgs[i] == "--nosegmtllodmajor" ) { Decompile.SegMtlLodMajor = false; continue; }		// (a later LOD's part of a material stands where the vertices put it, as before)
				if( asArgs[i] == "--nosegmtlorderlod" ) { Decompile.SegMtlOrderLOD = false; continue; }		// (segment 0 and later LOD parts in the compiled order, as before)
				if( asArgs[i] == "--nocollonlyplace" ) { Decompile.CollOnlyPlace = false; continue; }		// (undrawn collision materials after the drawn ones, as before)
				if( asArgs[i] == "--nocollonlypackets" ) { Decompile.CollOnlyPacketOrder = false; continue; }		// (undrawn collision materials by collision setting only, not by their packets' order)
				if( asArgs[i] == "--nocollonlyshared" ) { Decompile.CollOnlySharedIn = false; continue; }		// (an undrawn group's order: vertices of the undrawn groups written before not taken as in)
				if( asArgs[i] == "--nolmcopyorder" ) { PasmLmUV.CopyOrder = false; continue; }		// (copies of a triangle left where the decompile put them, not placed by the lightmap UVs)
				if( asArgs[i] == "--noorphanquads" ) { Decompile.OrphanQuads = false; continue; }		// (the vertices pasm kept without triangles as a strip of slivers, as before)
				if( asArgs[i] == "--nocollonlyfirst" ) { Decompile.CollOnlyFirst = false; continue; }		// (a drawn material's first vertex for an undrawn group's place counted with the vertices the group shares, as before)
				if( asArgs[i] == "--noboxsnap" ) { Decompile.BoxSnap = false; continue; }		// (model-space positions not put on the mesh's box)
				if( asArgs[i] == "--nofoldrepeats" ) { Decompile.FoldRepeats = false; continue; }
				if( asArgs[i] == "--x87" && i + 1 < asArgs.Length ) { NvStrip.X87 = int.Parse( asArgs[++i] ); continue; }		// (the stripper's ties and reset point: 0 as before, 7 pasm's)
				if( asArgs[i] == "--noonelayerworlds" ) { Decompile.OneLayerWorlds = false; continue; }
				if( asArgs[i] == "--noonelayerlerp" ) { Decompile.OneLayerLerp = false; continue; }		// (a lerp shader on one layer written as two layers, as before)
				if( asArgs[i] == "--noenvslotunused" ) { Decompile.EnvSlotUnused = false; continue; }	// (no environment slot for a shader that draws none)
				if( asArgs[i] == "--noworldloose" ) { Decompile.LooseInWorlds = false; continue; }
				if( asArgs[i] == "--nodupown" ) { StripOrder.DupOwn = false; continue; }
				if( asArgs[i] == "--nosumnudge" ) { Decompile.SumNudge = false; continue; }
				if( asArgs[i] == "--nospherefit" ) { SphereFit.On = false; continue; }
				if( asArgs[i] == "--nolmuvfit" ) { PasmLmUV.Fit = false; continue; }		// (no model-space positions chosen for the lightmap UVs pasm makes from them: PasmLmUV.cs)
				if( asArgs[i] == "--nowidecands" ) { SphereFit.WideMax = 0; continue; }		// (a segment SphereFit leaves not tried again with wide candidates)...
				if( asArgs[i] == "--noboxinward" ) { SphereFit.BoxInward = 0; continue; }		// (header box: a vertex beyond a side moved a few steps only, as o20)...
				if( asArgs[i] == "--nopairmoves" ) { SphereFit.PairMoves = false; continue; }
				if( asArgs[i] == "--nooldsoon" ) { StripInvert.OldSoon = false; continue; }		// (a list on earlier vertices annealed before its old faces are tried by number)...
				if( asArgs[i] == "--driftalone" && i + 1 < asArgs.Length ) { StripInvert.DriftAlone = long.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--nostagememo" ) { StripInvert.StageMemo = false; continue; }		// (a list asked for again with another sum searched from the start)...
				if( asArgs[i] == "--noconskeep" ) { StripInvert.ConsKeep = false; continue; }
				if( asArgs[i] == "--nofitmemo" ) { SphereFit.FitMemo = false; continue; }		// (a segment SphereFit has left is tried again from the same positions)...
				if( asArgs[i] == "--noboxfar" ) { SphereFit.BoxSideMax = 4; continue; }		// (a segment box's sides 4 steps at most, as o20)...
				if( asArgs[i] == "--nobigboxfar" ) { SphereFit.BigBoxFar = false; continue; }		// (a big box segment's sides not tried with the wide candidates)...
				if( asArgs[i] == "--nofinalrestore" ) { Decompile.FinalRestore = false; continue; }		// (a list's known order left as a segment search not kept found it, as before 12/20)...
				if( asArgs[i] == "--nomtlsumsegkeep" ) { Decompile.MtlSumSegKeep = false; continue; }		// (a material sum pass order kept even where it loses its segment's sum)...
				if( asArgs[i] == "--nomtlsegjoint" ) { Decompile.MtlSegJoint = false; continue; }		// (a material's order that loses its segment's sum not tried with the segment walked again)...
				if( asArgs[i] == "--nospheretie" ) { PasmSphere.UnroundedTie = false; continue; }		// (a segment's box radius compared with the average's rounded to a float, as before)...
				if( asArgs[i] == "--nocellcands" ) { SphereFit.CellSteps = 0; continue; }		// (a segment SphereFit leaves not tried with the positions along its bone's axes: _CellCands)...
				if( asArgs[i] == "--nomeshradwide" ) { SphereFit.MeshRadiusWide = false; continue; }		// (the header radius not tried with the wide candidates)...
				if( asArgs[i] == "--noposorder" ) { Decompile.PosOrder = false; continue; }
				if( asArgs[i] == "--nocollalready" ) { StripOrder.CollAlready = false; continue; }
				if( asArgs[i] == "--nonearsum" ) { StripInvert.NearTries = 0; continue; }
				if( asArgs[i] == "--nobandsum" ) { StripInvert.BandSum = false; continue; }
				if( asArgs[i] == "--noturnsum" ) { StripInvert.TurnSum = false; continue; }
				if( asArgs[i] == "--turnsum" ) { StripInvert.TurnSum = true; continue; }
				if( asArgs[i] == "--bandoff" && i + 1 < asArgs.Length ) { StripInvert.BandOff = double.Parse( asArgs[++i], System.Globalization.CultureInfo.InvariantCulture ); continue; }		// (_BandSum not tried from an order whose sum without rounding and whose near orders' ends are both further off than this many times their spread; 5 as built, 0: always tried)...
				if( asArgs[i] == "--banddrift" && i + 1 < asArgs.Length ) { StripInvert.BandDrift = double.Parse( asArgs[++i], System.Globalization.CultureInfo.InvariantCulture ); continue; }		// (...or whose near orders' ends alone are further off than this; 6.5 as built, 0: always tried)...
				if( asArgs[i] == "--nobandearly" ) { StripInvert.BandEarly = false; continue; }
				if( asArgs[i] == "--nobandpoly" ) { StripInvert.BandPoly = false; continue; }
				if( asArgs[i] == "--nobandsweep" ) { StripInvert.BandSweep = false; continue; }
				if( asArgs[i] == "--nosweepstart" ) { StripInvert.SweepStart = false; continue; }
				if( asArgs[i] == "--bandwidth" && i + 1 < asArgs.Length ) { StripInvert.BandWidth = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--bandstates" && i + 1 < asArgs.Length ) { StripInvert.BandStates = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--bandwidefaces" && i + 1 < asArgs.Length ) { StripInvert.BandWideFaces = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--nomultisum" ) { Decompile.MultiSum = false; continue; }
				if( asArgs[i] == "--nosegwalk" ) { Decompile.SegWalk = false; continue; }		// (no walk of a left segment's lists' legal orders, as o21)...
				if( asArgs[i] == "--segwalk" ) { Decompile.SegWalk = true; continue; }		// (a left segment's lists' legal orders walked, all together: _SegWalkJoint)...
				if( asArgs[i] == "--notargetwalk" ) { Decompile.TargetWalk = false; continue; }		// (no walk toward a sum of one list's legal orders)...
				if( asArgs[i] == "--comboclimb" && i + 1 < asArgs.Length ) { Decompile.ComboClimb = int.Parse( asArgs[++i] ); continue; }		// (changes tried a climb)...
				if( asArgs[i] == "--combosweeps" && i + 1 < asArgs.Length ) { Decompile.ComboSweeps = int.Parse( asArgs[++i] ); Decompile.ComboClimbs = 8 * Decompile.ComboSweeps; continue; }		// (times through the lists, each on another seed)...
				if( asArgs[i] == "--nocombowhole" ) { Decompile.ComboWhole = 0; continue; }		// (a small list's legal orders not gone through one and all)...
				if( asArgs[i] == "--nocombocuts" ) { Decompile.ComboCuts = false; continue; }		// (an order that takes a triangle to another collision leaf not refused)...
				if( asArgs[i] == "--nocomboclimb" ) { Decompile.ComboClimb = 0; continue; }		// (a segment's or a material's far sum not climbed to, change after change)...
				if( asArgs[i] == "--listcache" && i + 1 < asArgs.Length ) { Decompile.ListCacheDir = asArgs[++i]; continue; }		// (what the lists' searches found, kept there from run to run: ListCache.cs)...
				if( asArgs[i] == "--listcacheright" ) { Decompile.ListCacheRight = true; continue; }		// (...and the orders right in everything kept by other versions of the searches taken: only the lists left searched)...
				if( asArgs[i] == "--nolistmemo" ) { Decompile.ListMemo = false; continue; }		// (no search's answer kept, in memory neither)...
				if( asArgs[i] == "--slowfirst" && i + 1 < asArgs.Length ) { sSlowFirst = asArgs[++i]; continue; }		// (a times.tsv of an earlier run: the meshes in the order of the time they took, the longest first)...
				if( asArgs[i] == "--nofastmoves" ) { StripInvert.FastMoves = false; continue; }		// (StripInvert: each move looked at whole: the same answers, slower)...
				if( asArgs[i] == "--nofastrun" ) { StripOrder.FastRun = false; continue; }		// (every order judged through NvStrip, not by StripSim with its experiments kept: the same answers, slower)...
				if( asArgs[i] == "--nowalkindices" ) { Decompile.WalkIndices = false; continue; }		// (the sums' walks may give an order whose strips are written with other indices)...
				if( asArgs[i] == "--nosiblingcoll" ) { Decompile.SiblingColl = false; continue; }		// (a list with no collision data not searched with a sibling mesh's: SiblingColl.cs)...
				if( asArgs[i] == "--noanneal" ) { StripInvert.AnnealSearch = false; continue; }		// (a list every search leaves not annealed: StripAnneal.cs)...
				if( asArgs[i] == "--anneal" && i + 2 < asArgs.Length ) { StripInvert.AnnealRuns = int.Parse( asArgs[++i] ); StripInvert.AnnealStarts = int.Parse( asArgs[++i] ); continue; }		// (runs a start, starts)...
				if( asArgs[i] == "--nomemoids" ) { StripSim.MemoIds = false; continue; }		// (StripSim: what a run without the faces' ids kept is not let go)...
				if( asArgs[i] == "--nostripmemo" ) { StripSim.Memo = false; continue; }		// (StripSim: no experiment kept from order to order)...
				if( asArgs[i] == "--nocomboorder" ) { Decompile.ComboOrder = false; continue; }		// (what is still off after SphereFit not tried by many legal changes at once: ComboOrder.cs)...
				if( asArgs[i] == "--chainnets" && i + 1 < asArgs.Length ) { Decompile.ChainNets = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--chainrounds" && i + 1 < asArgs.Length ) { Decompile.ChainRounds = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--chainstates" && i + 1 < asArgs.Length ) { Decompile.ChainStates = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--chainplaces" && i + 1 < asArgs.Length ) { Decompile.ChainPlaces = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--chainfits" && i + 2 < asArgs.Length ) { Decompile.ChainFits = int.Parse( asArgs[++i] ); Decompile.ChainWays = int.Parse( asArgs[++i] ); Decompile.ChainHits = Math.Max( Decompile.ChainHits, Decompile.ChainFits ); continue; }
				if( asArgs[i] == "--chainhits" && i + 1 < asArgs.Length ) { Decompile.ChainHits = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--chainwalk" && i + 1 < asArgs.Length ) { Decompile.ChainWalk = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--chainruns" && i + 1 < asArgs.Length ) { Decompile.ChainRuns = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--nosisters" ) { Decompile.Sisters = false; continue; }		// (a list's order not asked of the meshes made from the same model: Sisters.cs)...
				if( asArgs[i] == "--chainwork" && i + 1 < asArgs.Length ) { Decompile.ChainWork = long.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--nosumchain" ) { Decompile.SumChain = false; continue; }		// (a sum still off not looked for among all the combinations of its lists' local changes: SumChain.cs)...
				if( asArgs[i] == "--nouseorder" ) { UseOrder.On = false; continue; }		// (a list no search solves not tried by the order its vertices' numbers tell: UseOrder.cs)
				if( asArgs[i] == "--nonodrawplaces" ) { Decompile.NoDrawPlaces = false; continue; }		// (a segment's undrawn material not tried at the other places its leaves' packets allow: PrimOrder.cs)
				if( asArgs[i] == "--nosiblings" ) { Decompile.Siblings = false; continue; }		// (a material left off not put in the order of its double in another mesh: Sibling.cs)
				if( asArgs[i] == "--noprimorder" ) { Decompile.PrimOrder = false; continue; }		// (lists that are Max spheres and domes not put in the order Max makes them in: PrimOrder.cs)
				if( asArgs[i] == "--nomtljointlegs" ) { Decompile.MtlJointLegs = 0; continue; }		// (the joint search's lists not walked again, longer, where their orders give no sum)...
				if( asArgs[i] == "--mtljointlegs" && i + 1 < asArgs.Length ) { Decompile.MtlJointLegs = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--mtljointlegmul" && i + 1 < asArgs.Length ) { Decompile.MtlJointLegMul = int.Parse( asArgs[++i] ); continue; }
				if( asArgs[i] == "--nomtljoint" ) { Decompile.MtlJoint = false; continue; }		// (no joint search of a material's lists for its sum, as o21)...
				if( asArgs[i] == "--walksteps" && i + 1 < asArgs.Length ) { Decompile.WalkSteps = int.Parse( asArgs[++i] ); continue; }		// (the legal-order walk's steps a list)...
				if( asArgs[i] == "--nosamplesum" ) { Decompile.SampleSum = false; continue; }		// (StripInvert: no orders drawn at random for the sums)
				if( asArgs[i] == "--noinvertlo" ) { Decompile.InvertLo = false; continue; }		// (a list's own vertices from its own top run only)
				if( asArgs[i] == "--nounitnormals" ) { PasmNormal.PreferUnit = false; continue; }		// (the first model normal found that compiles the same, whatever its length)
				if( asArgs[i] == "--noexactsolve" ) { Decompile.ExactSolve = false; continue; }
				if( asArgs[i] == "--noskelcorner" ) { StripOrder.SkelCorner = false; continue; }
				if( asArgs[i] == "--skelcorner" ) { StripOrder.SkelCorner = true; continue; }
				if( asArgs[i] == "--nofuindexcheck" ) { StripOrder.FUIndexCheck = false; continue; }
				if( asArgs[i] == "--nokongsegorder" ) { Decompile.KongSegOrder = false; continue; }
				if( asArgs[i] == "--noorphanpartners" ) { Decompile.OrphanPartners = false; continue; }
				if( asArgs[i] == "--noorphanascend" ) { Decompile.OrphanAscend = false; continue; }
				if( asArgs[i] == "--noorphansplice" ) { Decompile.OrphanSplice = false; continue; }
				if( asArgs[i] == "--noinvertlocover" ) { Decompile.InvertLoCover = false; continue; }		// (any list ending lower taken as numbered first)
				if( asArgs[i] == "--invertrule" && i + 1 < asArgs.Length ) { StripOrder.InvertRule = int.Parse( asArgs[++i] ); continue; }		// (0: StripInvert only where the other searches find no order; 1: also where it gives the sum and they do not; 2: wherever theirs is not right in everything)
				if( asArgs[i] == "--nosumorder" ) { Decompile.SumOrder = false; continue; }		// (the triangle order without the search for the material's average position)
				if( asArgs[i] == "--nonormals" ) { Decompile.ExactNormals = false; continue; }		// (the normals as the plain rotation: PasmNormal.cs)
				if( asArgs[i] == "--nozerosign" ) { PasmNormal.ZeroSign = false; continue; }		// (a normal no source gives to the bit is left missed, not looked for with zeros of either sign equal)
				if( asArgs[i] == "--nowidetiny" ) { PasmNormal.WideTiny = false; continue; }		// (no component solved from a row of tiny coefficient: PasmNormal.WideSearch)
				if( asArgs[i] == "--jobs" && i + 1 < asArgs.Length ) { nJobs = Math.Max( 1, int.Parse( asArgs[++i] ) ); continue; }
				if( asArgs[i] == "--child" && i + 2 < asArgs.Length ) { sClaimDir = asArgs[++i]; sChildNo = asArgs[++i]; continue; }
				if( !asArgs[i].StartsWith( "--" ) ) Wanted.Add( asArgs[i] );
			}
			{
				string sHash = Path.Combine( Path.GetDirectoryName( System.Reflection.Assembly.GetExecutingAssembly().Location ), "searchhash.txt" );
				if( !File.Exists( sHash ) && Decompile.ListCacheDir != null ) { Console.WriteLine( "unpasm: no searchhash.txt beside lmtools.exe (build.ps1 writes it): the lists' answers not kept from run to run" ); Decompile.ListCacheDir = null; }
				Decompile.ListCacheOpen( File.Exists( sHash ) ? File.ReadAllText( sHash ).Trim() : "" );
			}
			if( sClaimDir != null ) {
				Console.SetOut( new StreamWriter( Path.Combine( sClaimDir, "out_" + sChildNo + ".txt" ) ) { AutoFlush = true } );
				Console.SetError( new StreamWriter( Path.Combine( sClaimDir, "err_" + sChildNo + ".txt" ) ) { AutoFlush = true } );
			}
			string sApeDir = Path.Combine( asArgs[2], "APE" ), sWorldsDir = Path.Combine( asArgs[2], "Worlds" ), sSharedDir = Path.Combine( sWorldsDir, "_Shared" );
			int nWritten = 0, nFailed = 0, nAids = 0, nInWorld = 0, nShared = 0, nStandIns = 0;
			bool bGameCube = false;
			using( Mst Master = new Mst( asArgs[1] ) ) {
				bGameCube = Master.IsGameCube;
				Decompile.SiblingMaster = bGameCube ? null : Master;
				// Which worlds place each mesh (their mesh shapes: the objects compiled and lightmapped with the level)...
				Dictionary<string, SortedSet<string>> PlacedBy = new Dictionary<string, SortedSet<string>>( StringComparer.OrdinalIgnoreCase );
				Dictionary<string, SortedSet<string>> WorldMeshes = new Dictionary<string, SortedSet<string>>();
				// (each placed mesh's "mesh" game data: the mesh the game draws in its place, a door's mesh=gosr_door1)
				Dictionary<string, string> DrawnAs = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
				HashSet<string> BakedInRetail = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" ) ) {
					XbWorld w = XbWorld.Read( Master, Entry );
					string sWorld = Entry.Base.ToLowerInvariant();
					WorldMeshes[sWorld] = new SortedSet<string>( StringComparer.OrdinalIgnoreCase );
					foreach( XbShapeInit s in w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) ) ) {
						var Mesh = s.Data == null ? default( KeyValuePair<string, List<GameField>> ) : s.Data.Tables.FirstOrDefault( t => t.Key.Equals( "mesh", StringComparison.OrdinalIgnoreCase ) && t.Value.Count > 0 && t.Value[0].IsString );
						if( Mesh.Key != null && !DrawnAs.ContainsKey( s.MeshName ) ) {
							DrawnAs[s.MeshName] = Mesh.Value[0].Text;
						}
						// (a placement retail's bake lit: its own colour streams or lightmaps, so pasm had its .ape then)
						if( s.ColorStreams.Count > 0 || s.LightMaps.Any( l => !string.IsNullOrEmpty( l ) ) ) {
							BakedInRetail.Add( s.MeshName );
						}
						SortedSet<string> Worlds;
						if( !PlacedBy.TryGetValue( s.MeshName, out Worlds ) ) {
							PlacedBy[s.MeshName] = Worlds = new SortedSet<string>();
						}
						Worlds.Add( sWorld );
						WorldMeshes[sWorld].Add( s.MeshName.ToLowerInvariant() );
					}
				}
				Func<string, string> DirOf = sBase => {
					SortedSet<string> Worlds;
					// (the layout's folder when it places .ape files: pasmlayout.csv by default, OutLayout.cs)
					if( OutLayout.Places( ".ape" ) ) {
						return Path.Combine( asArgs[2], OutLayout.Folder( sBase + ".ape", "APE" ) );
					}
					if( bFlat || !PlacedBy.TryGetValue( sBase, out Worlds ) ) {
						return sApeDir;
					}
					return Worlds.Count == 1 ? Path.Combine( sWorldsDir, Worlds.Min ) : sSharedDir;
				};

				// The tool's own earlier output of these meshes goes first (so a mesh is never in two folders)...
				// (a layout folder that is the output folder itself isn't swept: that would reach every subfolder; a --child leaves
				// it to its parent)
				foreach( string sDir in new[] { sApeDir, sWorldsDir }.Concat( OutLayout.FoldersFor( ".ape" ).Where( d => d != "" ).Select( d => Path.Combine( asArgs[2], d ) ) ).Distinct( StringComparer.OrdinalIgnoreCase ) ) {
					if( sClaimDir != null || !Directory.Exists( sDir ) ) {
						continue;
					}
					foreach( string sFile in Directory.EnumerateFiles( sDir, "*.*", SearchOption.AllDirectories ).ToList() ) {
						string sExt = Path.GetExtension( sFile ).ToLowerInvariant();
						string sBase = Path.GetFileNameWithoutExtension( sFile );
						if( (sExt == ".ape" || sExt == ".aid") && (Wanted.Count == 0 || Wanted.Contains( sBase )) && Master.Find( sBase + ".ape" ) != null ) {
							File.Delete( sFile );
						}
					}
				}

				// Placed meshes the master lacks, written as a copy of the mesh the game draws in their place, so pasm's lightmapper
				// bakes the placement (it skips one whose .ape it can't find; retail's bakes had them: Repair 1's four gosr_door2
				// carry 427 baked colours each).  The mesh from standins.csv beside unpasm.exe (a swap in the game's code: a
				// vehiclerat placement is drawn as GRMRRata_00, vehiclerat.cpp), else the placement's mesh= game data (Door.cpp)...
				// (a recipe from standins.csv: the drawn mesh, others attached at its bones, its lights left out: StandIn.cs)
				Dictionary<string, StandInRecipe> StandIns = DataFiles.StandIns();
				List<string[]> LmPass = Master.IsGameCube ? new List<string[]>() : DataFiles.LmPass();
				List<StandInRecipe> Recipes = new List<StandInRecipe>();
				List<KeyValuePair<string, MstEntry>> Copies = new List<KeyValuePair<string, MstEntry>>();
				foreach( string sPlaced in PlacedBy.Keys.Where( k => Master.Find( k + ".ape" ) == null && (Wanted.Count == 0 || Wanted.Contains( k )) ).OrderBy( k => k, StringComparer.OrdinalIgnoreCase ) ) {
					StandInRecipe Recipe;
					string sDrawn;
					if( !StandIns.TryGetValue( sPlaced, out Recipe ) ) {
						if( !DrawnAs.TryGetValue( sPlaced, out sDrawn ) ) {
							continue;
						}
						Recipe = new StandInRecipe { Placed = sPlaced, Base = sDrawn };
					}
					// (only where the master shows the bake had the mesh: a placeholder pasm skipped stays skipped)
					if( !BakedInRetail.Contains( sPlaced ) && !Recipe.Cast ) {
						if( sClaimDir == null ) Console.WriteLine( "unpasm: {0} (placed, not in the master, drawn as {1}) has no baked lighting in any placement: no stand-in", sPlaced, Recipe );
						continue;
					}
					string sMissing = Recipe.Meshes.FirstOrDefault( m => Master.Find( m + ".ape" ) == null );
					if( sMissing != null ) {
						if( sClaimDir == null ) Console.WriteLine( "unpasm: {0} (placed, not in the master) is drawn as {1}, but {2} isn't in the master either: no stand-in", sPlaced, Recipe, sMissing );
						continue;
					}
					Copies.Add( new KeyValuePair<string, MstEntry>( sPlaced, Master.Find( Recipe.Base + ".ape" ) ) );
					if( !Recipe.Plain ) {
						Recipes.Add( Recipe );
					}
				}
				Func<string, ApeFile> Decompiled = sName => {
					string sNoAid;
					return Decompile.Mesh( XbMesh.Read( Master, Master.Find( sName + ".ape" ) ), out sNoAid );
				};

				List<KeyValuePair<string, MstEntry>> Jobs = Master.Entries.Where( e => e.Ext == "ape" && (Wanted.Count == 0 || Wanted.Contains( e.Base )) )
						.Select( e => new KeyValuePair<string, MstEntry>( e.Base, e ) ).Concat( Copies ).ToList();
				// (--jobs: the meshes by the child processes, here only their reports and counts; a child takes the biggest first)
				bool bParent = sClaimDir == null && nJobs > 1 && Jobs.Count > 1;
				if( bParent ) {
					nFailed += _MeshChildren( asArgs, Jobs, Math.Min( nJobs, Jobs.Count ), ref nWritten, ref nAids, ref nStandIns, ref nInWorld, ref nShared );
				}
				if( sClaimDir != null ) {
					// (--slowfirst: by the time each took before; one not in the file first, one put back from its orders last, and a stand-in, whose parts are kept by then)
					Dictionary<string, double> Took = new Dictionary<string, double>( StringComparer.OrdinalIgnoreCase );
					if( sSlowFirst != null && File.Exists( sSlowFirst ) ) foreach( string[] t in File.ReadAllLines( sSlowFirst ).Select( l => l.Split( '\t' ) ).Where( t => t.Length > 1 ) ) Took[t[0]] = double.Parse( t[1], System.Globalization.CultureInfo.InvariantCulture );
					Func<string, double> Time = n => { double f; return MeshOrders.Has( n ) || (Decompile.ListCacheDir != null && Copies.Any( c => c.Key == n )) ? 0 : Took.TryGetValue( n, out f ) ? f : sSlowFirst != null ? 1e9 : 0; };
					Jobs = Jobs.OrderByDescending( j => Time( j.Key ) ).ThenByDescending( j => j.Value.Bytes ).ThenBy( j => j.Key, StringComparer.Ordinal ).ToList();
				}
				foreach( KeyValuePair<string, MstEntry> Job in bParent ? new List<KeyValuePair<string, MstEntry>>() : Jobs ) {
					if( sClaimDir != null && !_ClaimMesh( sClaimDir, Job.Key ) ) {
						continue;
					}
					System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();
					MstEntry Entry = Job.Value;
					bool bStandIn = !Job.Key.Equals( Entry.Base, StringComparison.OrdinalIgnoreCase );
					try {
						string sAid;
						XbMesh Compiled = XbMesh.Read( Master, Entry );
						bool bLmUvs = Compiled.MadeLightmapUVs( Master, Entry );
						ApeFile Ape = Decompile.Mesh( Compiled, out sAid );
						StandInRecipe Recipe = bStandIn ? Recipes.FirstOrDefault( r => r.Placed.Equals( Job.Key, StringComparison.OrdinalIgnoreCase ) ) : null;
						if( Recipe != null ) {
							Ape = StandIn.Build( Recipe, Decompiled, () => PlacedBy[Recipe.Placed].Select( sW => XbWorld.Read( Master, Master.Find( sW + ".wld" ) ) ), sName => XbMesh.Read( Master, Master.Find( sName + ".ape" ) ) );
						}
						// (lmpass.csv: this mesh's mask texture as its own copy, which pasm's lightmapper doesn't find)...
						foreach( string[] p in LmPass.Where( p => p[0].Equals( Job.Key, StringComparison.OrdinalIgnoreCase ) ) ) {
							int nSet = 0;
							foreach( ApeSegment s in Ape.Segments ) foreach( ApeMaterial m in s.Materials ) foreach( ApeLayer l in m.Layers ) {
								for( int i = 0; i < l.Texnames.Length; i++ ) {
									if( l.Texnames[i] != null && l.Texnames[i].Equals( p[1], StringComparison.OrdinalIgnoreCase ) ) { l.Texnames[i] = p[2]; nSet++; }
								}
							}
							sAid += "# texture " + p[1] + " named " + p[2] + " (lmpass.csv: retail's bake let light through this mesh; the copy sits where pasm's lightmapper doesn't look)\r\n";
							Console.WriteLine( "unpasm: {0}.ape: {1} texture slots {2} -> {3} (lmpass.csv)", Job.Key, nSet, p[1], p[2] );
						}
						if( bStandIn ) {
							sAid += "# stand-in for the bake: " + Job.Key + " is placed but not in the mst; the game draws " + (Recipe != null ? Recipe.ToString() : Entry.Base) + " in its place (unpasm, standins.csv / mesh= game data)\r\n";
						}
						// Lightmap UVs pasm made for this mesh (the master file entry's APE_ENTRY_FLAGS_LIGHTMAPUV): the
						// .aid asks for them again, so a level can lightmap its instances...
						if( bLmUvs ) {
							sAid += "generate_lightmap_uvs=1\r\n";
						}
						// Vertex radiosity (APE_ENTRY_FLAGS_VERTRAD): pasm has no setting and no .aid key for it.  It sets the flag in the
						// mesh's directory entry when it compiles a world that places the mesh vertex-lit (ApeToWorldFile.cpp 719,
						// CompileDlg.cpp 1476-1482) and keeps it from then on, so a note...
						if( (Entry.Flags & 0x1) != 0 ) {
							sAid += "# vertex radiosity: the mst's entry has this flag (APE_ENTRY_FLAGS_VERTRAD); pasm sets it itself when it compiles a world that places this mesh vertex-lit\r\n";
							// (pasm refuses an .aid of only comments; this line is its default)
							if( !bLmUvs && sAid.Split( '\n' ).All( l => l.Trim() == "" || l.Contains( "#" ) ) ) {
								sAid += "generate_lightmap_uvs=0\r\n";
							}
						}
						// (a stand-in's .aid has its note; pasm refuses an .aid of only comments, so then its default too)
						if( bStandIn && sAid.Split( '\n' ).All( l => l.Trim() == "" || l.Contains( "#" ) ) ) {
							sAid += "generate_lightmap_uvs=0\r\n";
						}
						string sDir = DirOf( Job.Key );
						Directory.CreateDirectory( sDir );
						Ape.DropFlatMaterials();
						File.WriteAllBytes( Path.Combine( sDir, Job.Key + ".ape" ), Ape.Write() );
						if( sAid != "" ) {
							File.WriteAllText( Path.Combine( sDir, Job.Key + ".aid" ), sAid );
							nAids++;
						}
						nWritten++;
						if( bStandIn ) {
							nStandIns++;
							Console.WriteLine( "unpasm: {0}.ape written as {1} (placed by {2}, not in the master; the game draws that)", Job.Key, Recipe != null ? Recipe.ToString() : "a copy of " + Entry.Base, string.Join( ", ", PlacedBy[Job.Key] ) );
						}
						if( sDir == sSharedDir ) {
							nShared++;
						} else if( sDir != sApeDir ) {
							nInWorld++;
						}
					} catch( Exception e ) {
						Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
						nFailed++;
					}
					if( sClaimDir != null ) {
						File.WriteAllText( Path.Combine( sClaimDir, Job.Key + ".claim" ), "done" );
						File.AppendAllText( Path.Combine( sClaimDir, "times_" + sChildNo + ".txt" ), Job.Key + "\t" + Watch.Elapsed.TotalSeconds.ToString( "F1", System.Globalization.CultureInfo.InvariantCulture ) + "\r\n" );
					}
				}
				// (a child: its counts for the parent, which writes the rest)
				if( sClaimDir != null ) {
					File.WriteAllLines( Path.Combine( sClaimDir, "stats_" + sChildNo + ".txt" ), new[] {
						string.Join( " ", new[] { nWritten, nAids, nFailed, nStandIns, nInWorld, nShared } ),
						string.Join( " ", _MeshCounts() ) } );
					return nFailed > 0 ? 2 : 0;
				}

				if( Wanted.Count == 0 ) {
					StandIn.WriteBakeOnly( Master, asArgs[2], StandIns, PlacedBy, Decompiled );
				}

				// Each world's list of the meshes it places, and where each is...
				int nMissing = 0;
				foreach( KeyValuePair<string, SortedSet<string>> p in bFlat || OutLayout.Places( ".ape" ) ? new Dictionary<string, SortedSet<string>>() : WorldMeshes ) {
					string sDir = Path.Combine( sWorldsDir, p.Key );
					Directory.CreateDirectory( sDir );
					List<string> Lines = new List<string>();
					Lines.Add( "; Meshes " + p.Key + " places (its .wld's objects), and where each one's APE is." );
					foreach( string sMesh in p.Value ) {
						string sWhere;
						if( Master.Find( sMesh + ".ape" ) == null ) {
							sWhere = "(not in the master file)";
							nMissing++;
						} else {
							string sMeshDir = DirOf( sMesh );
							sWhere = sMeshDir == sDir ? "here" : (sMeshDir == sSharedDir ? "_Shared" : "APE");
						}
						Lines.Add( sMesh + "\t" + sWhere );
					}
					File.WriteAllLines( Path.Combine( sDir, "meshes.txt" ), Lines );
				}
				Console.WriteLine( "unpasm: {0} worlds place {1} distinct meshes ({2} placed but not in the master file).", WorldMeshes.Count, PlacedBy.Count, nMissing );
			}
			Console.WriteLine( "unpasm: {0} stand-ins for placed meshes the master lacks (standins.csv, mesh= game data)", nStandIns );
			if( OutLayout.Places( ".ape" ) ) {
				Console.WriteLine( "unpasm: {0} meshes written ({1} with an .aid) where {2} puts them; {3} failed.", nWritten, nAids, OutLayout.Describe(), nFailed );
			} else {
				Console.WriteLine( "unpasm: {0} meshes written ({1} with an .aid): {2} in their world's folder, {3} shared by worlds, {4} in APE/; {5} failed.",
					nWritten, nAids, nInWorld, nShared, nWritten - nInWorld - nShared, nFailed );
			}
			if( bGameCube ) {
				Console.WriteLine( "unpasm: a GameCube master keeps positions, normals and texture coordinates rounded (a position to 1/2 down to 1/4096 as the mesh's size needs, a UV to 1/256, a normal to about a degree), and not the order of a mesh's triangles: the meshes are as near the art as that allows" );
			} else {
				Console.WriteLine( "unpasm: {0} rigid-segment vertices without an exact model-space position ({1} found by the wider search)", Decompile.ExactMisses, Decompile.ExactWide );
			}
			Console.WriteLine( "unpasm: {0} vertex copies pasm kept apart given a fraction of a colour step", Decompile.ColorNudges );
			Console.WriteLine( "unpasm: {0} unused vertices in no triangle pasm keeps", Decompile.OrphansUncovered );
			if( !bGameCube ) {
				Console.WriteLine( "unpasm: triangle order for NvTriStrip: {0} display lists solved ({1} already right), {2} not", StripOrder.Solved, StripOrder.Already, StripOrder.Unsolved );
				if( StripOrder.SumSolved + StripOrder.SumLeft > 0 ) Console.WriteLine( "unpasm: triangle order by the average position: {0} display lists give it, {1} not; first-use searches {2} solved ({3} in the collision order), {4} not, {5} with no first-use order", StripOrder.SumSolved, StripOrder.SumLeft, StripOrder.FromVBSearch, StripOrder.FromVBSearchColl, StripOrder.VBSearchLeft, StripOrder.VBSkeletonNone );
				if( PasmNormal.VarHits[3] > 0 ) Console.WriteLine( "normvar: {0} missed; float products {1}, double dot + float length {2}, float dot + double length {3}", PasmNormal.VarHits[3], PasmNormal.VarHits[0], PasmNormal.VarHits[1], PasmNormal.VarHits[2] );
				if( Decompile.SegSumSolved + Decompile.SegSumLeft > 0 ) Console.WriteLine( "unpasm: segments whose sphere centre the triangle order did not give: {0} put right by a display list searched again, {1} not", Decompile.SegSumSolved, Decompile.SegSumLeft );
			}
			Console.WriteLine( "unpasm: strip triangles drawn flipped from the art's winding: {0} written the art's way, {1} left out of collision", Decompile.FlipsWritten, Decompile.FlipsLeft );
			Console.WriteLine( "unpasm: rigid segments' sphere centres by positions moved a float step: {0} put right, {1} not; boxes: {2} segments' sides put right", Decompile.SumNudged, Decompile.SumNudgeLeft, Decompile.SegBoxFixed );
			Console.WriteLine( "unpasm: rigid segments' spheres by positions chosen for pasm's arithmetic: {0} put right, {1} not; mesh headers' radius: {2} put right, {3} not; box sides: {4} put right, {5} not", SphereFit.Fitted, SphereFit.Left, SphereFit.MeshFitted, SphereFit.MeshLeft, SphereFit.BoxFitted, SphereFit.BoxLeft );
			Console.WriteLine( "unpasm: materials of several display lists whose sum the orders did not give: {0} put right by a list searched again, {1} not", Decompile.MultiSumSolved, Decompile.MultiSumLeft );
			Console.WriteLine( "unpasm: undrawn collision materials: {0} placed by their vertices, {1} put in order; {2} vertices put on a box's side; sums by orders drawn at random: {3}, by one move: {5}; lists solved with repeats apart: {4}", Decompile.CollOnlyPlaced, Decompile.CollOnlySorted, Decompile.BoxSnapped, StripInvert.SampleFound, StripOrder.DupSolved, StripInvert.NearFound );
			Console.WriteLine( "unpasm: sums by every order near a right one: {0} lists found of {1} tried ({2} where no sum of the list can end at the value, {3} where no order stays near enough)", StripInvert.BandFound, StripInvert.BandTried, StripInvert.BandNoSum, StripInvert.BandNoRun );
			Console.WriteLine( "unpasm: sums by the faces' turns alone: {0} lists found of {1} tried; by the order of a sweep: {2}; unsolved lists solved from a sweep order: {3}", StripInvert.TurnFound, StripInvert.TurnTried, StripInvert.SweepFound, StripInvert.SweepSolved );
			if( Environment.GetEnvironmentVariable( "UNPASM_VALIDCHECK" ) != null ) Console.WriteLine( "unpasm: windowed validity checks: {0}, against the whole check {1} differ (this process)", StripInvert.ValidInChecked, StripInvert.ValidInBad );
			Console.WriteLine( "unpasm: lists solved without the collision data only, searched with it again from that order: {0} solved of {1}", StripOrder.HintSolved, StripOrder.HintTried );
			Console.WriteLine( "unpasm: lists left with the collision data, searched again with two same faces' collision triangles exchanged: {0} solved in {1} searches", StripOrder.TwinCollSolved, StripOrder.TwinCollTried );
			Console.WriteLine( "unpasm: lists still left, annealed: {0} solved of {1}; {2} solved with a sibling mesh's collision data", StripInvert.AnnealSolved, StripInvert.AnnealLists, Decompile.SiblingSolved );
			Console.WriteLine( "unpasm: lists left by the searches, searched again furthest order first: {0} solved of {1} ({2} by the strips' first faces turned)", StripInvert.WideSolved, StripInvert.WideLists, StripInvert.WideTurns );
			Console.WriteLine( "unpasm: climb on forced runs: {0} lists solved of {1} tried ({2} steps)", StripInvert.ForceSolved, StripInvert.ForceClimbs, StripInvert.ForceSteps );
			Console.WriteLine( "unpasm: StripInvert's order taken over one that gives the sum with the strips or first uses wrong: {0} lists", StripOrder.UsesRuled );
			Console.WriteLine( "unpasm: short moves judged by the stripper: {0} lists solved of {1} tried ({2} steps, {3} pairs)", StripInvert.ShortSolved, StripInvert.ShortClimbs, StripInvert.ShortClimbSteps, StripInvert.ShortPairs );
			Console.WriteLine( "unpasm: lists with two same faces left by the search, searched again with their collision triangles exchanged where a round is wrong: {0} solved of {1} ({2} exchanges kept)", StripInvert.TwinSolved, StripInvert.TwinLists, StripInvert.TwinRelabels );
			Console.WriteLine( "unpasm: unsolved display lists NvTriStrip would draw a face of the other way round: {0} put right, {1} not ({2} faces given a material of their own)", StripOrder.WindingFixed, StripOrder.WindingLeft, Decompile.FacesKeptApart );
			Console.WriteLine( "unpasm: {0} copies of triangles the stripper dropped written for their collision", Decompile.CopiesWritten );
			MeshOrders.PrintCounts();
			return nFailed > 0 ? 2 : 0;
		}

		static int _Raw( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				_Usage();
				return 1;
			}
			string sExt = asArgs.Length > 3 ? asArgs[3].TrimStart( '.' ).ToLowerInvariant() : null;
			int nWritten = 0;
			Directory.CreateDirectory( asArgs[2] );
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry Entry in Master.Entries ) {
					if( sExt != null && Entry.Ext != sExt ) {
						continue;
					}
					File.WriteAllBytes( Path.Combine( asArgs[2], Entry.Name ), Master.Read( Entry ) );
					nWritten++;
				}
			}
			Console.WriteLine( "unpasm: {0} entries written.", nWritten );
			return 0;
		}

		// A power-of-two box filter down to (nW, nH), or null if it isn't a power-of-two reduction...
		static uint[] _Reduce( uint[] anSrc, int nSrcW, int nSrcH, int nW, int nH ) {
			if( nSrcW % nW != 0 || nSrcH % nH != 0 ) {
				return null;
			}
			int nFX = nSrcW / nW, nFY = nSrcH / nH;
			uint[] anOut = new uint[nW * nH];
			for( int nY = 0; nY < nH; nY++ ) {
				for( int nX = 0; nX < nW; nX++ ) {
					long nA = 0, nR = 0, nG = 0, nB = 0;
					for( int y = 0; y < nFY; y++ ) {
						for( int x = 0; x < nFX; x++ ) {
							uint c = anSrc[(nY * nFY + y) * nSrcW + nX * nFX + x];
							nA += c >> 24; nR += (c >> 16) & 0xff; nG += (c >> 8) & 0xff; nB += c & 0xff;
						}
					}
					long nN = nFX * nFY;
					anOut[nY * nW + nX] = (uint)(((nA + nN / 2) / nN) << 24 | ((nR + nN / 2) / nN) << 16 | ((nG + nN / 2) / nN) << 8 | ((nB + nN / 2) / nN));
				}
			}
			return anOut;
		}

		static double _Psnr( double fMse ) { return fMse <= 0 ? 99.0 : 10.0 * Math.Log10( 255.0 * 255.0 / fMse ); }

		static int _CompareTga( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				_Usage();
				return 1;
			}
			Dictionary<string, string> Originals = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			foreach( string sFile in Directory.EnumerateFiles( asArgs[2], "*.tga", SearchOption.AllDirectories ) ) {
				Originals[Path.GetFileNameWithoutExtension( sFile )] = sFile;
			}

			List<Tuple<double, string>> Results = new List<Tuple<double, string>>();
			int nCompared = 0, nNoOriginal = 0, nOddSize = 0, nAlphaMismatch = 0, nBigger = 0;
			foreach( string sOurs in Directory.EnumerateFiles( asArgs[1], "*.tga", SearchOption.AllDirectories ) ) {
				string sBase = Path.GetFileNameWithoutExtension( sOurs ), sOrig;
				if( !Originals.TryGetValue( sBase, out sOrig ) ) {
					nNoOriginal++;
					continue;
				}
				int nW, nH, nOW, nOH;
				uint[] anOurs, anOrig;
				try {
					anOurs = Tga.Read( sOurs, out nW, out nH );
					anOrig = Tga.Read( sOrig, out nOW, out nOH );
				} catch( Exception e ) {
					Console.Error.WriteLine( "unpasm: " + e.Message );
					continue;
				}
				if( nOW != nW || nOH != nH ) {
					anOrig = (nOW >= nW && nOH >= nH) ? _Reduce( anOrig, nOW, nOH, nW, nH ) : null;
					if( anOrig == null ) {
						nOddSize++;
						continue;
					}
					nBigger++;
				}
				double fColor = 0, fAlpha = 0;
				bool bOrigAlpha = false;
				for( int i = 0; i < anOurs.Length; i++ ) {
					uint a = anOurs[i], b = anOrig[i];
					for( int s = 0; s < 24; s += 8 ) {
						double d = (double)((a >> s) & 0xff) - ((b >> s) & 0xff);
						fColor += d * d;
					}
					double dA = (double)(a >> 24) - (b >> 24);
					fAlpha += dA * dA;
					if( (b >> 24) != 0xff ) {
						bOrigAlpha = true;
					}
				}
				double fColorPsnr = _Psnr( fColor / (anOurs.Length * 3.0) ), fAlphaPsnr = _Psnr( fAlpha / anOurs.Length );
				if( bOrigAlpha && fAlphaPsnr < 20.0 ) {
					nAlphaMismatch++;
				}
				Results.Add( Tuple.Create( fColorPsnr, string.Format( "{0,-16} {1,4}x{2,-4} (orig {3}x{4})  color {5,5:F1} dB  alpha {6,5:F1} dB", sBase, nW, nH, nOW, nOH, fColorPsnr, fAlphaPsnr ) ) );
				nCompared++;
			}

			Results.Sort( ( x, y ) => x.Item1.CompareTo( y.Item1 ) );
			Console.WriteLine( "unpasm: {0} compared ({1} originals larger, scaled down), {2} with no original, {3} not a power-of-two reduction, {4} with alpha under 20 dB.",
				nCompared, nBigger, nNoOriginal, nOddSize, nAlphaMismatch );
			if( Results.Count > 0 ) {
				double[] af = Results.Select( r => r.Item1 ).ToArray();
				Console.WriteLine( "  color PSNR: worst {0:F1}, 10th percentile {1:F1}, median {2:F1} dB", af[0], af[af.Length / 10], af[af.Length / 2] );
				Console.WriteLine( "  worst:" );
				foreach( Tuple<double, string> r in Results.Take( 15 ) ) {
					Console.WriteLine( "    " + r.Item2 );
				}
			}
			return 0;
		}
	}
}
