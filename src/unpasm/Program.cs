//////////////////////////////////////////////////////////////////////////////////////
// Program.cs - unpasm: Metal Arms' Xbox master file (.mst) back into pasm's local folder.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// One job: drag a master file onto unpasm.exe (or start it and type the path), say where
// the output goes, and it writes the source files pasm compiles that master from, laid
// out as pasm's local folder:
//   1. textures   TGA\...\<name>.tga + .aid                                        (Textures.cs)
//   2. meshes     APE\<name>.ape + .aid                                            (Meshes.cs)
//   3. worlds     <world>.wld + .aid with the recovery data put back               (Worlds.cs)
//   4. assets     CAM CSV FPR RDX WVB SFB GT FNT SMA                               (Assets.cs)
//   5. animations MTX\<name>.mtx + .aid (about 5 min)                              (Assets.cs)
// What the master no longer holds comes from the folder "Recovered Data" beside the exe
// (DataFiles.cs; its README.txt says what each part is).
//
// unpasm [<master .mst>] [<output folder>] [--art <folder>] [--anims auto|search|keys|exact|functional]
//        [--steps <step,...>] [--layout pasm|blender] [--retail-lightmaps] [--data <folder>] [--offline]
//        [--update-data] [--yes]
// unpasm --cpucheck
// unpasm build --pasm <pasm.exe> [--out <output folder>]: has the user's pasm compile the output (core\PasmBuild.cs)
// unpasm verify <retail .mst> <rebuilt .mst>: the rebuilt mst against retail's, pasm's memory bytes left out (core\Verify.cs)
// unpasm intelpasm <pasm.exe> [<copy>]: a copy of pasm whose CPU-dependent math gives Intel's results (core\PasmPatch.cs)
//
// The same tree builds lmtools.exe (core\ + lmtools\, LMTOOLS defined): every command of the development
// unpasm, the simulator and fitter among them (build.ps1).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 Claude      Created.
// 12/01/26 Claude      The shipping build: one job, the five steps of fresh_unpasm.sh;
//                      the test commands and the lightmap simulator left out (CUTS.md).
// 12/10/26 Claude      --meshes-child: the meshes step's own processes (Meshes.cs).
// 12/11/26 Claude      textures: bump maps fitted through a model of pasm's compile (BumpHeight.FromMaster, Dxt1Enc.cs);
//                      four colour textures in bump slots written as textures (BumpHeight.IsNormalMap).
// 12/11/26 Claude      The world data files and tables are downloaded from their GitHub repository (DataDownload.cs);
//                      --offline, --update-data.
// 12/11/26 Claude      One tree with lmtools (core\, unpasm\, lmtools\); --layout blender: Tables\blenderlayout.csv's
//                      texture tree, with the development tool's --layoutcsv rules for files it does not name.
// 12/17/26 Claude      --anims search / keys: the 30 fps rebuild's full search, or none of it (Assets.cs, Rev30.cs).
// 12/17/26 Claude      A progress bar for each step and the whole run's share done, with the time left, in the window's title.
// 12/30/26 Claude      build (PasmBuild.cs).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class Program {
		static readonly string[] STEPS = { "textures", "meshes", "worlds", "assets", "anims" };
		const string LOG_FILE = "_unpasm_log.txt";
		public const string RETAIL_LIGHTMAPS_SUFFIX = "_retail_lightmaps";		// (beside the output folder, never inside it: Textures.cs)
		const string ART_WARNINGS_FILE = "_art_lightmap_warnings.txt";

		static TextWriter _Console;				// the console itself (the steps' own lines go to the log)
		static StreamWriter _Log;
		static bool _bPause;					// started by drag and drop or a double click: wait for Enter before the window closes

		static int Main( string[] asArgs ) {
			// (one of the meshes step's own processes, started by it: Meshes.Child)
			if( asArgs.Length == 6 && asArgs[0] == "--meshes-child" ) {
				return Meshes.Child( asArgs );
			}
			_Console = Console.Out;
			int nResult;
			try {
				nResult = asArgs.Length > 0 && asArgs[0] == "build" ? PasmBuild.Run( asArgs ) : asArgs.Length > 0 && asArgs[0] == "verify" ? MstVerify.Run( asArgs ) : asArgs.Length > 0 && asArgs[0] == "intelpasm" ? PasmPatch.Run( asArgs ) : _Run( asArgs );
			} catch( Exception e ) {
				Console.SetOut( _Console );
				_Say( "unpasm: " + e.Message );
				nResult = 3;
			}
			if( _Log != null ) {
				_Log.Dispose();
			}
			if( _bPause ) {
				_Console.WriteLine();
				_Console.Write( "Press Enter to close." );
				Console.ReadLine();
			}
			return nResult;
		}

		static void _Usage() {
			_Console.WriteLine( "unpasm: Metal Arms' mst file (Xbox or GameCube) back into the files pasm compiles it from." );
			_Console.WriteLine();
			_Console.WriteLine( "  Drag a .mst onto unpasm.exe, or:  unpasm [<.mst file>] [<output folder>] [options]" );
			_Console.WriteLine( "  Without an mst or an output folder it asks for them." );
			_Console.WriteLine();
			_Console.WriteLine( "  --art <folder>     the designers' art folder, when you have it: textures go to the art's folders, take the" );
			_Console.WriteLine( "                     art's top-left texel and the art's bump height maps; worlds without stored colours take" );
			_Console.WriteLine( "                     them from the art's .max scenes. Whatever that changes for pasm's lightmapper is listed," );
			_Console.WriteLine( "                     file by file, on screen and in " + ART_WARNINGS_FILE + "." );
			_Console.WriteLine( "  --anims <kind>     auto (default): checks this CPU and builds each animation for it, as 30 fps output where" );
			_Console.WriteLine( "                     that gives the mst's own bytes back; search: the same with the full search (hours) for" );
			_Console.WriteLine( "                     the animations without a saved result; keys: only output with frames at the key times;" );
			_Console.WriteLine( "                     exact: those for a CPU that does Intel's arithmetic; functional: those that play right" );
			_Console.WriteLine( "                     whatever the CPU." );
			_Console.WriteLine( "  --steps <list>     only these steps, e.g. textures,meshes,worlds,assets (leaves out the hour of animations)." );
			_Console.WriteLine( "                     Steps: " + string.Join( " ", STEPS ) + "." );
			_Console.WriteLine( "  --layout <name>    pasm (default): pasm's local folder, as Tables\\pasmlayout.csv lays it out; blender: the" );
			_Console.WriteLine( "                     textures in a Blender project's tree (Tables\\blenderlayout.csv), every other file where it" );
			_Console.WriteLine( "                     goes without a layout (TGA, APE, Worlds\\<world>, <TYPE>). Not for pasm." );
			_Console.WriteLine( "  --retail-lightmaps also decodes retail's own baked lightmaps, into <output folder>" + RETAIL_LIGHTMAPS_SUFFIX + " (to look at;" );
			_Console.WriteLine( "                     never into the output: pasm crashes on a whole build with them in LightMaps)." );
			_Console.WriteLine( "  --data <folder>    another \"" + DataFiles.FOLDER + "\" folder than the one beside unpasm.exe (nothing is downloaded)." );
			_Console.WriteLine( "  --offline          does not check GitHub for newer recovered data: uses the copy already downloaded." );
			_Console.WriteLine( "  --update-data      downloads the recovered data again even when the copy here is the newest." );
			_Console.WriteLine( "  --yes              no questions: the default output folder, an output folder that is not empty accepted." );
			_Console.WriteLine( "  --cpucheck         only says whether this CPU does the arithmetic retail's build PC did (see README)." );
			_Console.WriteLine( "  --gc <.mst>        a GameCube mst too: worlds only it has (we16multi16 on the EUR / GER / FR discs) are added to" );
			_Console.WriteLine( "                     the Xbox output, with the files they need, where the recovered data holds them." );
			_Console.WriteLine( "  --own-cpu          animations and cameras for the stock pasm on this PC's CPU (default: for Intel's arithmetic, retail's:" );
			_Console.WriteLine( "                     pasm on an Intel CPU, or pasm_intel.exe from unpasm intelpasm on any CPU)." );
			_Console.WriteLine();
			_Console.WriteLine( "  unpasm build --pasm <pasm.exe> [--out <output folder>]: your own pasm compiles the output into the whole mst." );
			_Console.WriteLine( "                     unpasm build --help says how." );
			_Console.WriteLine( "  unpasm verify <retail .mst> <rebuilt .mst>: the rebuilt mst against retail's, entry by entry, with only" );
			_Console.WriteLine( "                     pasm's memory bytes left out. unpasm verify --help says more." );
			_Console.WriteLine( "  unpasm intelpasm <pasm.exe>: a copy of pasm (pasm_intel.exe) that compiles on any CPU as on an Intel one." );
		}

		// A line on the console and in the log...
		static void _Say( string sFormat, params object[] aoArgs ) {
			string s = aoArgs.Length > 0 ? string.Format( sFormat, aoArgs ) : sFormat;
			_Console.WriteLine( s );
			if( _Log != null ) {
				_Log.WriteLine( s );
				_Log.Flush();
			}
		}

		// A step's progress, on one console line (the steps call it: a world, an asset type, an animation done)...
		static string _sProgressPrefix = "";
		static int _nProgressWidth;
		public static void Progress( string sFormat, params object[] aoArgs ) {
			_Draw( -1, "      " + _sProgressPrefix + string.Format( sFormat, aoArgs ) );
		}

		// The same with a bar: nDone of nTotal in this step, and the whole run's share done in the window's title...
		public static void Progress( int nDone, int nTotal, string sFormat, params object[] aoArgs ) {
			double fStep = nTotal > 0 ? Math.Max( 0.0, Math.Min( 1.0, (double)nDone / nTotal ) ) : 0.0;
			int nFill = (int)(fStep * 20.0 + 0.5);
			_Draw( fStep, string.Format( "      [{0}{1}] {2,3:0}%  ", new string( '#', nFill ), new string( '.', 20 - nFill ), fStep * 100.0 ) + _sProgressPrefix + string.Format( sFormat, aoArgs ) );
		}

		// Each step's usual share of a run (seconds on 12 cores, retail's master: 25, 502, 273, 4, 96)...
		static readonly double[] _afStepWeight = { 25, 502, 273, 4, 96 };
		static double _fWeightBefore, _fWeightAll, _fWeightStep;
		static DateTime _tRunStart;

		static void _Draw( double fStep, string s ) {
			if( _Console == null ) {
				return;
			}
			lock( _Console ) {
				if( fStep >= 0.0 && _fWeightAll > 0.0 ) {
					double fAll = (_fWeightBefore + fStep * _fWeightStep) / _fWeightAll;
					double fSecs = (DateTime.Now - _tRunStart).TotalSeconds;
					string sLeft = fAll > 0.03 ? string.Format( ", about {0:0} min left", Math.Max( 1.0, fSecs * (1.0 - fAll) / fAll / 60.0 ) ) : "";
					try {
						Console.Title = string.Format( "unpasm {0:0}%{1}", fAll * 100.0, sLeft );
					} catch( Exception ) {
					}
				}
				if( Console.IsOutputRedirected ) {
					return;
				}
				if( s.Length > 78 ) {
					s = s.Substring( 0, 78 );
				}
				_Console.Write( "\r" + s.PadRight( _nProgressWidth ) + "\r" );
				_nProgressWidth = s.Length;
			}
		}

		static string _Ask( string sQuestion ) {
			_Console.Write( sQuestion );
			string s = Console.ReadLine();
			return s == null ? "" : s.Trim().Trim( '"' ).Trim();
		}

		static int _Run( string[] asArgs ) {
			string sMst = null, sOut = null, sArt = null, sAnims = "auto", sLayout = "pasm", sGcMst = null;
			bool bYes = false, bRetailLightMaps = false, bOwnData = false, bOffline = false, bUpdateData = false;
			HashSet<string> Steps = new HashSet<string>( STEPS );
			for( int i = 0; i < asArgs.Length; i++ ) {
				string s = asArgs[i];
				bool bValue = i + 1 < asArgs.Length;
				if( s == "--help" || s == "-h" || s == "/?" ) {
					_Usage();
					return 0;
				} else if( s == "--cpucheck" ) {
					return _CpuCheck();
				} else if( s == "--own-cpu" ) {
					PasmMath.OwnCpu = true;
				} else if( s == "--yes" ) {
					bYes = true;
				} else if( s == "--retail-lightmaps" ) {
					bRetailLightMaps = true;
				} else if( s == "--art" && bValue ) {
					sArt = asArgs[++i];
				} else if( s == "--data" && bValue ) {
					DataFiles.Root = Path.GetFullPath( asArgs[++i] );
					bOwnData = true;
				} else if( s == "--gc" && bValue ) {
					sGcMst = Path.GetFullPath( asArgs[++i] );
				} else if( s == "--offline" ) {
					bOffline = true;
				} else if( s == "--update-data" ) {
					bUpdateData = true;
				} else if( s == "--anims" && bValue ) {
					sAnims = asArgs[++i].ToLowerInvariant();
				} else if( s == "--layout" && bValue ) {
					sLayout = asArgs[++i].ToLowerInvariant();
				} else if( s == "--steps" && bValue ) {
					Steps = new HashSet<string>( asArgs[++i].ToLowerInvariant().Split( ',' ).Select( x => x.Trim() ).Where( x => x != "" ) );
				} else if( s.StartsWith( "--" ) ) {
					_Usage();
					_Console.WriteLine();
					_Console.WriteLine( "unpasm: unknown option {0}", s );
					return 1;
				} else if( sMst == null ) {
					sMst = s;
				} else if( sOut == null ) {
					sOut = s;
				} else {
					_Usage();
					return 1;
				}
			}
			if( Steps.Count == 0 || Steps.Any( x => !STEPS.Contains( x ) ) || (sAnims != "auto" && sAnims != "search" && sAnims != "keys" && sAnims != "exact" && sAnims != "functional") || (sLayout != "pasm" && sLayout != "blender") ) {
				_Usage();
				return 1;
			}
			// (no output folder on the command line: a drag and drop or a double click, so the window waits at the end)
			bool bInteractive = !Console.IsInputRedirected;
			_bPause = sOut == null && !bYes && bInteractive;

			_Console.WriteLine( "unpasm: Metal Arms' mst file back into pasm's local folder." );
			_Console.WriteLine();
			// The master file: the argument (drag and drop passes it), else asked for...
			while( sMst == null || !File.Exists( sMst ) ) {
				if( sMst != null ) {
					_Console.WriteLine( "  No file {0}", sMst );
				}
				if( !bInteractive || bYes ) {
					if( sMst == null ) {
						_Usage();
					}
					return 1;
				}
				sMst = _Ask( "Mst file (.mst; drag it into this window and press Enter): " );
				if( sMst == "" ) {
					sMst = null;
				}
			}
			sMst = Path.GetFullPath( sMst );
			// Which build's it is (no master stops here)...
			string sBuild;
			int nAnims;
			using( Mst Master = new Mst( sMst ) ) {
				sBuild = Master.IsRetail ? "Xbox, retail's pasm build" : Master.IsE3 ? "Xbox, the E3 2003 build (the pasm build before retail's)"
					: Master.IsReview ? "Xbox, the E3 review build (April 2003)"
					: Master.IsGameCubeRetail ? "GameCube, the release discs' pasm build"
					: (Master.IsGameCube ? "GameCube" : "Xbox") + ", an unknown pasm build (compiler versions " + string.Join( " ", Master.CompilerVersions.Select( x => x.ToString( "x" ) ) ) + "): untested, check what comes out";
				nAnims = Master.Entries.Count( x => x.Ext == "mtx" );
			}
			// The output folder: asked for on every run that does not name one; Enter takes a folder beside the master...
			string sDefault = Path.Combine( Path.GetDirectoryName( sMst ), Path.GetFileNameWithoutExtension( sMst ) + "_local" );
			if( sOut == null ) {
				sOut = bYes || !bInteractive ? "" : _Ask( string.Format( "Output folder (Enter = {0}): ", sDefault ) );
				if( sOut == "" ) {
					sOut = sDefault;
				}
			}
			sOut = Path.GetFullPath( sOut );
			if( Directory.Exists( sOut ) && Directory.EnumerateFileSystemEntries( sOut ).Any() && !bYes ) {
				_Console.WriteLine( "  {0} is not empty. Files unpasm writes replace those of the same name; nothing else is deleted.", sOut );
				if( !bInteractive || !_Ask( "  Go on? (y/n): " ).StartsWith( "y", StringComparison.OrdinalIgnoreCase ) ) {
					_Console.WriteLine( "  Stopped; nothing written." );
					return 1;
				}
			}
			if( sArt != null && !Directory.Exists( sArt ) ) {
				_Console.WriteLine( "  No art folder {0}", sArt );
				return 1;
			}
			// The world data files and tables: the newest from their GitHub repository (DataDownload.cs), unless --data / --offline...
			string sDataNote = bOwnData ? "your own folder (--data): nothing downloaded." : bOffline ? "--offline: the copy already downloaded." : null;
			if( sDataNote == null ) {
				_Console.WriteLine( "  Checking GitHub for the recovered data..." );
				sDataNote = DataDownload.Update( bUpdateData );
				_Console.WriteLine( "  Recovered data: {0}", sDataNote );
			}
			string sMissing = DataFiles.Missing();
			if( sMissing != null ) {
				_Console.WriteLine( "  The folder \"{0}\" beside unpasm.exe is not complete: no {1}", DataFiles.FOLDER, sMissing );
				_Console.WriteLine( "  Its Worlds and Tables come from https://github.com/{0} (run once online), or name a folder with --data.", DataDownload.REPOSITORY );
				return 1;
			}
			// (--layout blender: Tables\blenderlayout.csv, which only that option needs)
			string sLayoutFile = sLayout == "blender" ? DataFiles.BlenderLayout : DataFiles.Layout;
			if( sLayout == "blender" && !File.Exists( sLayoutFile ) ) {
				_Console.WriteLine( "  --layout blender: no {0}", sLayoutFile );
				_Console.WriteLine( "  It comes with the recovered data's Tables (https://github.com/{0}); or name a folder that has it with --data.", DataDownload.REPOSITORY );
				return 1;
			}

			Directory.CreateDirectory( sOut );
			_Log = new StreamWriter( Path.Combine( sOut, LOG_FILE ), false );
			OutLayout.Load( sLayoutFile );
			_Say( "" );
			_Say( "Mst:            {0}", sMst );
			_Say( "                {0}", sBuild );
			_Say( "Output folder:  {0}", sOut );
			_Say( "Recovered data: {0} ({1})", DataFiles.Root, sDataNote );
			_Say( "Art folder:     {0}", sArt ?? "none (the mst and the recovered data alone)" );
			if( sLayout != "pasm" ) {
				_Say( "Layout:         {0} ({1} rows; files it does not name go where no layout puts them). For a Blender project, not for pasm.", sLayoutFile, OutLayout.Rows );
			}
			_Say( "Started {0:HH:mm:ss}. Each step's full report goes to {1} in the output folder.", DateTime.Now, LOG_FILE );
			_Say( "" );

			// The steps' own lines go to the log; errors to both...
			Console.SetOut( _Log );
			Console.SetError( new _Tee( _Console, _Log ) );
			string sArtTga = sArt == null ? null : (Directory.Exists( Path.Combine( sArt, "TGA" ) ) ? Path.Combine( sArt, "TGA" ) : sArt);
			int nWorst = 0, nStep = 0;
			_tRunStart = DateTime.Now;
			_fWeightAll = 0.0;
			for( int i = 0; i < STEPS.Length; i++ ) {
				if( Steps.Contains( STEPS[i] ) ) _fWeightAll += _afStepWeight[i];
			}
			_fWeightBefore = 0.0;
			foreach( string sStep in STEPS ) {
				nStep++;
				if( !Steps.Contains( sStep ) ) {
					_Say( "[{0}/5] {1}: left out (--steps)", nStep, sStep );
					continue;
				}
				DateTime tStart = DateTime.Now;
				_sProgressPrefix = "";
				_fWeightStep = _afStepWeight[nStep - 1];
				int n = 0;
				switch( sStep ) {
				case "textures":
					_Say( "[1/5] Textures..." );
					n = Textures.Run( sMst, sOut, sArtTga, bRetailLightMaps ? sOut.TrimEnd( Path.DirectorySeparatorChar, '/' ) + RETAIL_LIGHTMAPS_SUFFIX : null );
					break;
				case "meshes":
					_Say( "[2/5] Object meshes..." );
					n = Meshes.Run( sMst, sOut );
					break;
				case "worlds":
					_Say( "[3/5] Worlds, with their recovery data..." );
					n = Worlds.Run( sMst, sOut, sArt );
					break;
				case "assets":
					_Say( "[4/5] Cameras, tables, sounds, fonts, scripts..." );
					n = AssetCommands.Run( sMst, sOut, AssetCommands.TYPES.Where( t => t != "mtx" ).ToArray(), sAnims );
					break;
				case "anims":
					_Say( "[5/5] Animations ({0}; retail's 588 take about 3 min on 12 cores with their saved search results; every core is used)...", nAnims );
					_Say( "      " + _CpuLine( sAnims ) );
					n = AssetCommands.Run( sMst, sOut, new[] { "mtx" }, sAnims );
					break;
				}
				Console.Out.Flush();
				Progress( "" );
				_Say( "      {0}{1} ({2:0} s)", Summary ?? "done", n != 0 ? "; SOME FAILED: see the lines above and " + LOG_FILE : "", (DateTime.Now - tStart).TotalSeconds );
				Summary = null;
				nWorst = Math.Max( nWorst, n );
				_fWeightBefore += _fWeightStep;
			}
			// (worlds only a GameCube mst has, with recovery data for them: GcAdd.cs)...
			if( sGcMst != null ) {
				DateTime tStart = DateTime.Now;
				_Say( "[+] Worlds only the GameCube mst has (--gc {0})...", sGcMst );
				int n = GcAdd.Run( sGcMst, sMst, sOut );
				Console.Out.Flush();
				Progress( "" );
				_Say( "      {0}{1} ({2:0} s)", Summary ?? "done", n != 0 ? "; SOME FAILED: see the lines above and " + LOG_FILE : "", (DateTime.Now - tStart).TotalSeconds );
				Summary = null;
				nWorst = Math.Max( nWorst, n );
			}
			OutLayout.MergeAids( sOut );
			try {
				Console.Title = "unpasm: done";
			} catch( Exception ) {
			}
			Console.Out.Flush();
			Console.SetOut( _Console );

			// What the art changed for pasm's lightmapper, file by file...
			if( sArt != null ) {
				List<string> ArtWarnings = _ArtWarnings.OrderByDescending( t => t.Item1 ).ThenBy( t => t.Item2, StringComparer.OrdinalIgnoreCase ).Select( t => t.Item2 ).ToList();
				List<string> ArtNotes = _ArtNotes.OrderByDescending( t => t.Item1 ).ThenBy( t => t.Item2, StringComparer.OrdinalIgnoreCase ).Select( t => t.Item2 ).ToList();
				_Say( "" );
				if( ArtWarnings.Count == 0 ) {
					_Say( "Art folder: nothing taken from it changes what pasm's lightmapper reads from a transparency mask." );
				} else {
					_Say( "ART FOLDER: {0} files now differ from the mst-only output in what pasm's lightmapper reads.", ArtWarnings.Count );
					_Say( "The recovered lights were fitted to the mst-only files, so lightmaps baked from this output can differ" );
					_Say( "from retail's around these (largest change first):" );
					foreach( string s in ArtWarnings ) {
						_Say( "  " + s );
					}
				}
				if( ArtNotes.Count > 0 ) {
					_Say( "{0} more textures with opacity got another top-left texel from the art; no compiled material uses them as a", ArtNotes.Count );
					_Say( "transparency mask, so the bake most likely never reads it. They are listed in {0}.", ART_WARNINGS_FILE );
				}
				if( ArtWarnings.Count + ArtNotes.Count > 0 ) {
					File.WriteAllLines( Path.Combine( sOut, ART_WARNINGS_FILE ), new[] {
						"# Files where a value taken from the art folder (--art) changes what pasm's lightmapper reads, against unpasm's",
						"# output from the mst alone, which is what the recovered lights were fitted to. Lightmaps pasm bakes from this",
						"# output can differ from retail's around these. Run unpasm without --art for the mst-only files.",
						"#", "# WARNINGS (" + ArtWarnings.Count + "): transparency masks of compiled materials, texture folders, world colours" }.Concat( ArtWarnings )
						.Concat( new[] { "#", "# NOTES (" + ArtNotes.Count + "): textures with opacity that no compiled material uses as a mask (most likely never read by the bake)" } ).Concat( ArtNotes ) );
				}
			}
			_Say( "" );
			if( nWorst == 0 && sLayout != "pasm" ) {
				_Say( "Finished {0:HH:mm:ss}. The output in {1} is laid out for {2}, not for pasm.", DateTime.Now, sOut, sLayout == "blender" ? "a Blender project" : sLayout );
			} else {
				_Say( nWorst == 0 ? "Finished {0:HH:mm:ss}. Point pasm's local folder at {1} (README: \"What pasm needs\")." : "Finished {0:HH:mm:ss} WITH FAILURES: see {2} in {1}.", DateTime.Now, sOut, LOG_FILE );
			}
			return nWorst;
		}

		// A step's one-line result for the console (the step sets it)...
		public static string Summary;

		// Lines for the user about art-derived values that change what pasm's lightmapper reads (Textures.cs, Worlds.cs)...
		// (ArtNotes: the same for textures no compiled material uses as a mask, which the bake most likely never reads: in
		// the file only)
		static readonly List<Tuple<double, string>> _ArtWarnings = new List<Tuple<double, string>>(), _ArtNotes = new List<Tuple<double, string>>();
		// (fChange: how much the bake's input changes, 0-1, to list the largest first)
		public static void ArtWarn( bool bWarning, double fChange, string sText ) {
			(bWarning ? _ArtWarnings : _ArtNotes).Add( Tuple.Create( fChange, sText ) );
		}

		// The animation step's CPU check, in words.  pasm compresses animations with the CPU's rcpss / rsqrtss instructions,
		// whose results differ between CPU makes; retail was built on an Intel.  PasmMath.NativeIsIntel() runs both
		// instructions over every mantissa and compares with Intel's tables (IntelSse.cs)...
		static string _CpuLine( string sAnims ) {
			bool bIntel = PasmMath.NativeIntel;
			string sCpu = PasmMath.CpuIsIntel ? "This CPU does the arithmetic retail's build PC did (Intel's rcpss / rsqrtss)"
				: !PasmMath.OwnCpu ? "This CPU's rcpss / rsqrtss differ from Intel's; the output is written for Intel's arithmetic all the same: compile it with pasm_intel.exe (unpasm intelpasm)"
				: "This CPU's rcpss / rsqrtss differ from Intel's, which retail's build PC had; --own-cpu: written for the stock pasm on this PC";
			switch( sAnims ) {
			case "exact":		return sCpu + ". --anims exact: output that gives retail's own keys when pasm runs on an Intel CPU.";
			case "search":		return sCpu + (bIntel ? ". --anims search: the full search for every animation without a saved result."
									: ": no 30 fps rebuild on this CPU, so --anims search is as auto.");
			case "keys":		return sCpu + ". --anims keys: output with frames at retail's key times only (no 30 fps rebuild).";
			case "functional":	return sCpu + ". --anims functional: output that plays as retail on this PC's pasm, not retail's keys.";
			}
			return sCpu + (bIntel ? ": animations are written so a pasm doing Intel's arithmetic stores retail's own keys where it can, as 30 fps output where that works."
				: ": animations are written to play as retail when pasm runs on this PC (not byte for byte retail's).");
		}

		static int _CpuCheck() {
			_Console.WriteLine( "{0}", Environment.GetEnvironmentVariable( "PROCESSOR_IDENTIFIER" ) );
			_Console.WriteLine( _CpuLine( "auto" ) );
			_Console.WriteLine( PasmMath.CpuIsIntel ? "pasm on this PC does Intel's arithmetic: pasm.exe or pasm_intel.exe both compile retail's bytes."
				: "pasm on this PC needs pasm_intel.exe (unpasm intelpasm) for retail's bytes; --own-cpu writes for the stock pasm here instead." );
			return 0;
		}

		// A writer to two...
		sealed class _Tee : TextWriter {
			readonly TextWriter _A, _B;
			public _Tee( TextWriter A, TextWriter B ) { _A = A; _B = B; }
			public override System.Text.Encoding Encoding { get { return _A.Encoding; } }
			public override void Write( char c ) { lock( this ) { _A.Write( c ); _B.Write( c ); } }
			public override void Write( string s ) { lock( this ) { _A.Write( s ); _B.Write( s ); } }
			public override void WriteLine( string s ) { lock( this ) { _A.WriteLine( s ); _B.WriteLine( s ); _B.Flush(); } }
		}
	}
}
