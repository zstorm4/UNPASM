//////////////////////////////////////////////////////////////////////////////////////
// Assets.cs - unpasm's commands for the master file's other assets, each written back
// as the Max exporter or the developers' tool that made it wrote it, for pasm to compile:
//
//   .mtx  animations      the Max exporter's matrices every 1/30 s (Anim.cs)
//   .cam  camera paths    the Max exporter's CamInfo_t + CamFrame_t[] (cam_file_def.h),
//                         true rotations that compile back to the master's bytes (CamRev.cs),
//                         else rotations chosen so this PC's pasm keeps retail's keys (Cam.cs)
//   .csv  game tables     text (Unicode only when a wide string needs it)
//   .fpr  particles       pasm copies them as they are, so the bytes are the source (the E3
//                         build's, version 7, made version 8 as Spit made them)
//   .rdx  raw data        likewise
//   .rdg  raw data        likewise (the GameCube's); a level's load order as an .rdx too
//   .wvb  wave banks      WavBanker's bank of PCM .wav files (WavBank.h)
//   .sfb  sound effects   SndSeqBanker's bank (SeqBank.h)
//   .gt   AI graphs       MAI's text (AIGraph.cpp EmitAscii())
//   .fnt  fonts           Fontomatic's Unicode script (fontscript.cpp); the pages are
//                         the <font>$<n> TGAs that "textures" writes
//   .sma  scripts         Small source, decompiled from the AMX (SmallDecompile.cs), each
//                         statement on the line it began on in the original, with the
//                         include library beside it in SMA/small_include
//
// Worlds (.wld) are left out.
//
//   unpasm assets <mst> <out folder> [<ext> ...]
//       All of the above (or the given types) into <out>/MTX, CAM, CSV, FPR, RDX, WVB,
//       SFB, GT, FNT, SMA.
//   unpasm animinfo <mst or .mtx> [<name>] [-v]
//   unpasm smadis <mst or .amx> <name>; smadec <mst> [<name> ...] [-v];
//   unpasm smadiff <a mst> <b mst> [-v]
//       A script's disassembly; decompile scripts and report what didn't rebuild; two
//       master files' scripts compared (bytes, then code with line numbers left out).
//   unpasm camplay <retail mst> <rebuilt mst | folder of .cam> [-amd] [-v]
//       How differently each camera plays (Cam.cs); a folder is compiled by the port.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 Claude      Created.
// 12/11/26 Claude      mtx: the biggest animations first, one at a time to each core (no long one left to run
//                      alone at the end); UNPASM_MTXTIMES=<file>: each one's build time.
// 12/17/26 Claude      cam: each camera rebuilt as true rotations first (CamRev.cs), kept when the port compiles it back to the
//                      master's bytes; the steered source otherwise; CAM\_cams.txt.
// 12/17/26 Claude      mtx: each animation rebuilt as a 30 fps source of true rotations first (Rev30.cs: a saved search result,
//                      else a search within a limit), kept when the port compiles it back to the master's bytes; --anims search / keys.
// 12/11/26 Claude      One source for unpasm and lmtools: the commands (animinfo ... smadiff), UNPASM_ONLY, UNPASM_MTX_EXACT /
//                      UNPASM_MTX_FUNCTIONAL and UNPASM_MTXTIMES behind LMTOOLS; unpasm's step (--anims, progress) otherwise; the
//                      include library from DataFiles.ScriptIncludes in both.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Unpasm {

	static class AssetCommands {
		static readonly CultureInfo _Inv = CultureInfo.InvariantCulture;
		static readonly Encoding _Ansi = Encoding.GetEncoding( 1252 );
		static readonly List<string> AnimReport = new List<string>();
		const uint _FANG = 0x474e4146;		// FVERSION_FILE_SIGNATURE

		public static readonly string[] TYPES = { "mtx", "cam", "csv", "fpr", "rdx", "wvb", "rdg", "sfb", "gt", "fnt", "sma" };
		static readonly List<string> _ScriptReport = new List<string>();
		static SmallDecls _SmaDecls;
		static readonly Encoding _Latin1 = Encoding.GetEncoding( 28591 );	// One byte a character, as the compiler reads them

#if LMTOOLS
		public static int? Run( string[] asArgs ) {
			switch( asArgs[0].ToLowerInvariant() ) {
			case "assets": {
				int n = _Assets( asArgs );
				if( asArgs.Length > 2 ) OutLayout.MergeAids( asArgs[2] );
				return n;
			}
			case "animinfo":	return _AnimInfo( asArgs );
			case "animdiff":	return _AnimDiff( asArgs );
			case "animbuild":	return _AnimBuild( asArgs );
			case "animplay":	return _AnimPlay( asArgs );
			case "mathcheck":	return _MathCheck( asArgs );
			case "camplay":		return CamCommands.Play( asArgs );	// Cam.cs
			case "camcompile":	return CamCommands.CompileFolder( asArgs );
			case "camkeys":		return CamRev.KeysCommand( asArgs );
			case "smadis":		return _SmaDis( asArgs );
			case "smadec":		return _SmaDec( asArgs );
			case "smadiff":		return _SmaDiff( asArgs );
			}
			return null;
		}
#else
		// The step's animation kind (--anims): "auto" by the CPU check, "exact", "functional"...
		static string _sAnims = "auto";

		// asTypes of TYPES from the master into the output folder...
		public static int Run( string sMst, string sOut, string[] asTypes, string sAnims ) {
			_sAnims = sAnims;
			return _Assets( sMst, sOut, asTypes );
		}
#endif

		// The Small include library the scripts are decompiled against and compile with (DataFiles.ScriptIncludes: the
		// Metal Arms Script Editor's, the game's own being lost)...
		static SmallDecls _Decls() {
			if( _SmaDecls == null ) {
				_SmaDecls = SmallDecls.Load( DataFiles.ScriptIncludes );
			}
			return _SmaDecls;
		}

		static SmallDecompileResult _DecompileScript( byte[] a, string sName ) {
			System.Threading.Thread.CurrentThread.CurrentCulture = _Inv;
			return SmallDecompiler.Decompile( a, _Decls(), sName );
		}

#if LMTOOLS
		static int _SmaDis( string[] asArgs ) {
			byte[] a;
			if( asArgs[1].EndsWith( ".mst", StringComparison.OrdinalIgnoreCase ) ) {
				using( Mst Master = new Mst( asArgs[1] ) ) {
					MstEntry E = Master.Find( asArgs[2].EndsWith( ".sma", StringComparison.OrdinalIgnoreCase ) ? asArgs[2] : asArgs[2] + ".sma" );
					if( E == null ) {
						Console.Error.WriteLine( "No script " + asArgs[2] );
						return 1;
					}
					a = Master.Read( E );
				}
			} else {
				a = File.ReadAllBytes( asArgs[1] );
			}
			AmxImage I = AmxImage.Read( a );
			Console.WriteLine( "file version {0}, AMX {1}, flags 0x{2:x}, code {3} cells, data {4} cells, stack/heap {5} bytes", I.FileVersion, I.AmxVersion, I.Flags,
				I.Code.Length, I.Data.Length, I.Stp - I.Hea );
			Console.WriteLine( "publics: " + string.Join( ", ", I.Publics.Select( p => p.Name + "@" + p.Address.ToString( "x" ) ) ) );
			Console.WriteLine( "natives: " + string.Join( ", ", I.Natives.Select( p => p.Name ) ) );
			Console.Write( I.DisassemblyText() );
			return 0;
		}

		static int _SmaDec( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" );
			List<string> Names = asArgs.Skip( 2 ).Where( s => !s.StartsWith( "-" ) ).ToList();
			int nScripts = 0, nClean = 0, nFns = 0, nFailed = 0, nWarn = 0, nOffLine = 0;
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry E in Master.Entries.Where( e => e.Ext == "sma" ) ) {
					if( Names.Count > 0 && !Names.Any( n => string.Equals( n, E.Base, StringComparison.OrdinalIgnoreCase ) ) ) {
						continue;
					}
					nScripts++;
					SmallDecompileResult R;
					try {
						R = _DecompileScript( Master.Read( E ), E.Name );
					} catch( Exception e ) {
						Console.WriteLine( "{0}: decompile failed: {1}", E.Name, e.Message );
						continue;
					}
					nFns += R.Functions;
					nFailed += R.Failed;
					nWarn += R.Warnings.Count;
					if( R.Failed == 0 ) {
						nClean++;
					}
					foreach( string s in R.Errors ) {
						Console.WriteLine( "{0}: {1}", E.Name, s );
					}
					if( R.LinesPlaced < R.Lines ) {
						nOffLine++;
						Console.WriteLine( "{0}: {1} of {2} statement lines kept{3}", E.Name, R.LinesPlaced, R.Lines,
							bVerbose ? " (not: " + string.Join( ", ", R.LinesMissed ) + ")" : "" );
					}
					if( bVerbose ) {
						foreach( string s in R.Warnings ) {
							Console.WriteLine( "{0}: warning: {1}", E.Name, s );
						}
					}
					if( Names.Count == 1 ) {
						Console.Write( R.Source );
					}
				}
			}
			Console.WriteLine( "{0} of {1} scripts rebuilt whole; {2} of {3} functions failed; {4} warnings; {5} with every statement on its line", nClean, nScripts, nFailed, nFns, nWarn,
				nScripts - nOffLine );
			return 0;
		}

		// Two master files' scripts: the same bytes, the same code but for line numbers (the source's layout), or
		// where the code first differs...
		static int _SmaDiff( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" );
			int nSame = 0, nSameCode = 0, nDiffer = 0, nMissing = 0;
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				foreach( MstEntry Ea in A.Entries.Where( e => e.Ext == "sma" ) ) {
					MstEntry Eb = B.Find( Ea.Name );
					if( Eb == null ) {
						nMissing++;
						Console.WriteLine( "{0}: not in the second file", Ea.Name );
						continue;
					}
					byte[] a = A.Read( Ea ), b = B.Read( Eb );
					if( a.SequenceEqual( b ) ) {
						nSame++;
						continue;
					}
					string sWhy = _AmxDiffers( AmxImage.Read( a ), AmxImage.Read( b ) );
					if( sWhy == null ) {
						nSameCode++;
						if( bVerbose ) {
							Console.WriteLine( "{0}: the same code and data but for line numbers", Ea.Name );
						}
					} else {
						nDiffer++;
						Console.WriteLine( "{0}: {1}", Ea.Name, sWhy );
					}
				}
			}
			Console.WriteLine( "scripts: {0} identical, {1} the same but for line numbers, {2} differ, {3} missing", nSame, nSameCode, nDiffer, nMissing );
			return 0;
		}

		static string _AmxDiffers( AmxImage a, AmxImage b ) {
			Func<AmxImage, List<string>> Names = I => I.Natives.Select( n => n.Name ).ToList();
			if( !a.Publics.Select( p => p.Name + "@" + p.Address ).SequenceEqual( b.Publics.Select( p => p.Name + "@" + p.Address ) ) ) {
				return "publics differ: " + string.Join( ",", a.Publics.Select( p => p.Name ) ) + " vs " + string.Join( ",", b.Publics.Select( p => p.Name ) );
			}
			if( !a.Data.SequenceEqual( b.Data ) ) {
				int k = 0;
				while( k < a.Data.Length && k < b.Data.Length && a.Data[k] == b.Data[k] ) {
					k++;
				}
				return "data differs at cell " + k + " (" + a.Data.Length + " vs " + b.Data.Length + " cells)";
			}
			if( a.Stp - a.Hea != b.Stp - b.Hea ) {
				return "stack/heap " + (a.Stp - a.Hea) + " vs " + (b.Stp - b.Hea) + " bytes";
			}
			List<AmxIns> Ia = a.Disassemble(), Ib = b.Disassemble();
			List<string> Na = Names( a ), Nb = Names( b );
			for( int i = 0; i < Math.Max( Ia.Count, Ib.Count ); i++ ) {
				if( i >= Ia.Count || i >= Ib.Count ) {
					return "code length " + Ia.Count + " vs " + Ib.Count + " instructions";
				}
				AmxIns x = Ia[i], y = Ib[i];
				bool bSame = x.Op == y.Op && (x.Op == AmxOp.LINE ? x.P[1] == y.P[1] : x.Op == AmxOp.SYSREQ_C
					? Na.ElementAtOrDefault( x.P[0] ) == Nb.ElementAtOrDefault( y.P[0] ) : x.P.SequenceEqual( y.P ));
				if( !bSame ) {
					return "code differs at " + x.A.ToString( "x" ) + ": " + x.Name + " " + string.Join( " ", x.P ) + " vs " + y.Name + " " + string.Join( " ", y.P );
				}
			}
			return null;
		}

		static int _Assets( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				Console.Error.WriteLine( "lmtools assets <mst> <out folder> [<ext> ...]" );
				return 1;
			}
			HashSet<string> Types = new HashSet<string>( asArgs.Skip( 3 ).Select( s => s.TrimStart( '.' ).ToLowerInvariant() ) );
			if( Types.Count == 0 ) {
				Types.UnionWith( TYPES );
			}
			_sOutRoot = asArgs[2];
			Console.WriteLine( "unpasm: assets to {0}, {1}", asArgs[2], OutLayout.Describe() );
			using( Mst Master = new Mst( asArgs[1] ) ) {
#else
		static int _Assets( string sMst, string sOutRoot, string[] asTypes ) {
			HashSet<string> Types = new HashSet<string>( asTypes );
			_sOutRoot = sOutRoot;
			int nFailedAll = 0;
			List<string> Counts = new List<string>();
			Console.WriteLine( "unpasm: assets to {0}, {1}", sOutRoot, OutLayout.Describe() );
			using( Mst Master = new Mst( sMst ) ) {
#endif
				foreach( string sType in TYPES ) {
					if( !Types.Contains( sType ) ) {
						continue;
					}
					// (.rdx and .wvb are the Xbox's data, .rdg the GameCube's)
					if( Master.IsGameCube ? sType == "rdx" || sType == "wvb" : sType == "rdg" ) {
						continue;
					}
#if LMTOOLS
					string sOut = Path.Combine( asArgs[2], sType.ToUpperInvariant() );		// (the type's reports, and its files without a layout)
#else
					string sOut = Path.Combine( sOutRoot, sType.ToUpperInvariant() );		// (the type's reports, and its files without a layout)
#endif
					Directory.CreateDirectory( sOut );
					int nDone = 0, nFailed = 0;
#if LMTOOLS
					// UNPASM_ONLY=<name>[,<name>...]: only those entries (to try a change on a few)...
					string sOnly = Environment.GetEnvironmentVariable( "UNPASM_ONLY" );
					HashSet<string> Only = sOnly != null ? new HashSet<string>( sOnly.Split( ',' ).Select( s => s.Trim().ToLowerInvariant() ) ) : null;
					List<MstEntry> Entries = Master.Entries.Where( e => e.Ext == sType && (Only == null || Only.Contains( e.Base.ToLowerInvariant() )) ).ToList();
#else
					List<MstEntry> Entries = Master.Entries.Where( e => e.Ext == sType ).ToList();
#endif
					if( sType == "mtx" ) {
						// Animations take minutes each to build: read them in turn (the master file is
						// one stream), build them on every core.  pasm's math is set once here, as
						// PasmAnim.Build() would set it (it saves and restores the switch)...
						List<Tuple<MstEntry, byte[]>> Read = Entries.Select( e => Tuple.Create( e, Master.Read( e ) ) ).ToList();
						bool bWasIntel = PasmMath.Intel;
						_bMtxIntelCpu = PasmMath.NativeIntel;
						PasmMath.Intel = _bMtxIntelCpu;			// (Intel's tables where this CPU gives the same: the same numbers without the calls)
						_MtxRebuildSetup( Master );
						Console.WriteLine( "unpasm: mtx  {0}", _bMtxIntelCpu ? "for Intel's rcpss / rsqrtss (retail's): exact output where it comes back as retail" + (PasmMath.CpuIsIntel ? "" : " (this CPU's differ: compile with pasm_intel.exe)") : "--own-cpu, this CPU's rcpss / rsqrtss are not Intel's: functional output for the stock pasm here" );
						try {
							// (the biggest first, one at a time to each core as it comes free: a long one started last ran
							// alone for a quarter of an hour; 12/11)...
							System.Threading.Tasks.Parallel.ForEach( System.Collections.Concurrent.Partitioner.Create( Read.OrderByDescending( r => r.Item2.Length )
									.ThenBy( r => r.Item1.Name, StringComparer.OrdinalIgnoreCase ).ToList(), System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering ), R => {
#if LMTOOLS
								System.Diagnostics.Stopwatch Sw = System.Diagnostics.Stopwatch.StartNew();
#endif
								try {
									_Write( Master, R.Item1, R.Item2, sOut );
#if LMTOOLS
									if( _sMtxTimes != null ) {
										lock( _MtxTimes ) _MtxTimes.Add( string.Format( "{0} {1} {2}", R.Item1.Name, Sw.ElapsedMilliseconds, R.Item2.Length ) );
									}
									System.Threading.Interlocked.Increment( ref nDone );
#else
									int nNow = System.Threading.Interlocked.Increment( ref nDone );
									Program.Progress( nNow, Read.Count, "{0} of {1} animations", nNow, Read.Count );
#endif
								} catch( Exception e ) {
									lock( AnimReport ) {
										Console.Error.WriteLine( "unpasm: {0}: {1}", R.Item1.Name, e.Message );
									}
									System.Threading.Interlocked.Increment( ref nFailed );
								}
							} );
						} finally {
							PasmMath.Intel = bWasIntel;
						}
						AnimReport.Sort( StringComparer.OrdinalIgnoreCase );
#if LMTOOLS
						if( _sMtxTimes != null ) {
							_MtxTimes.Sort( StringComparer.OrdinalIgnoreCase );
							File.WriteAllLines( _sMtxTimes, _MtxTimes );
						}
#endif
					} else {
						// The include library goes beside the scripts, in every folder the layout puts one: pasm compiles each in
						// its own folder (ConvertSmaFiles.cpp chdir()s there), and they include "small_include\<file>"...
#if LMTOOLS
						foreach( string sIncDir in sType != "sma" ? new string[0] : Entries.Select( e => Path.Combine( asArgs[2], OutLayout.Folder( e.Name, "SMA" ) ) ).Distinct( StringComparer.OrdinalIgnoreCase ).ToArray() ) {
#else
						foreach( string sIncDir in sType != "sma" ? new string[0] : Entries.Select( e => Path.Combine( sOutRoot, OutLayout.Folder( e.Name, "SMA" ) ) ).Distinct( StringComparer.OrdinalIgnoreCase ).ToArray() ) {
#endif
							string sInc = Path.Combine( sIncDir, "small_include" );
							Directory.CreateDirectory( sInc );
							foreach( string sFile in Directory.GetFiles( _Decls().Folder, "*.inc" ) ) {
								if( !string.Equals( Path.GetFileName( sFile ), SmallPrinter.ALL_INCLUDE, StringComparison.OrdinalIgnoreCase ) ) {
									File.Copy( sFile, Path.Combine( sInc, Path.GetFileName( sFile ) ), true );
								}
							}
							// The whole library in one #include, for a script whose first statement was on a line too early
							// for an #include of each file above it...
							File.WriteAllText( Path.Combine( sInc, SmallPrinter.ALL_INCLUDE ), "// The whole include library in one #include (unpasm), in the order the scripts include it\r\n"
								+ string.Concat( _Decls().IncludeLines.Select( n => "#include \"small_include\\" + n + "\"\r\n" ) ), _Latin1 );
						}
						foreach( MstEntry Entry in Entries ) {
							try {
								_Write( Master, Entry, sOut );
								nDone++;
#if !LMTOOLS
								Program.Progress( nDone, Entries.Count, "{0}: {1} of {2}", sType, nDone, Entries.Count );
#endif
							} catch( Exception e ) {
								Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
								nFailed++;
							}
						}
					}
					Console.WriteLine( "unpasm: {0,-4} {1,4} written to {2}{3}", sType, nDone, sOut, nFailed > 0 ? string.Format( ", {0} failed", nFailed ) : "" );
#if !LMTOOLS
					nFailedAll += nFailed;
					Counts.Add( nDone + " " + sType );
#endif
					if( sType == "rdg" ) {
						Console.WriteLine( "unpasm: rdg  {0} of them the levels' load orders, written as the Xbox's .rdx too; {1} sound banks, written as .wvb too (their sounds decoded from MusyX's "
							+ "ADPCM, at the GameCube's rates); the rest MusyX's own data and the memory card's pictures.  The streamed music and speech are files of the disc's, not in an mst", Entries.Count( e => GcSound.IsLoadOrder( Master, e ) ), Entries.Count( e => GcSound.IsBank( Master, e ) ) );
						if( _Sounds != null && _Sounds.Missing.Count > 0 ) {
							Console.WriteLine( "unpasm: rdg  sounds whose samples the mst does not have, written as silence: " + string.Join( " ", _Sounds.Missing ) );
						}
					}
					if( sType == "mtx" && AnimReport.Count > 0 ) {
						int nSame = AnimReport.Count( s => s.EndsWith( "same as retail" ) );
						int nRebuilt = AnimReport.Count( s => s.Contains( " rebuilt at 30 fps" ) ), nSaved = AnimReport.Count( s => s.Contains( " rebuilt at 30 fps (saved result)" ) );
						AnimReport.Insert( 0, string.Format( "{0} of {1} compile back to retail in unpasm's port of pasm (Intel rcpss/rsqrtss){2}\r\n", nSame, AnimReport.Count,
							_bMtxRebuild ? string.Format( "; {0} of them rebuilt as 30 fps output of true rotations ({1} from saved search results, {2} searched now), {3} with frames at retail's key times only",
								nRebuilt, nSaved, nRebuilt - nSaved, nSame - nRebuilt ) : "" ) );
						File.WriteAllLines( Path.Combine( sOut, "_anims.txt" ), AnimReport );
						Console.WriteLine( "unpasm: mtx  " + AnimReport[0].Trim() );
#if !LMTOOLS
						Counts.Add( nSame + " of them retail's own keys in unpasm's port of pasm" + (_bMtxRebuild ? " (" + nRebuilt + " rebuilt as 30 fps output)" : "") );
#endif
						AnimReport.Clear();
					}
					if( sType == "cam" && CamReport.Count > 0 ) {
						int nSame = CamReport.Count( s => s.EndsWith( "same as retail" ) || s.Contains( ": same as retail (" ) );
						CamReport.Sort( StringComparer.OrdinalIgnoreCase );
						CamReport.Insert( 0, string.Format( "{0} of {1} compile back to retail in unpasm's port of pasm (Intel rcpss/rsqrtss); {2} of them rebuilt as output of true rotations\r\n", nSame, CamReport.Count,
							CamReport.Count( s => s.Contains( " rebuilt as true rotations" ) ) ) );
						File.WriteAllLines( Path.Combine( sOut, "_cams.txt" ), CamReport );
						Console.WriteLine( "unpasm: cam  " + CamReport[0].Trim() );
						CamReport.Clear();
					}
					if( sType == "sma" && _ScriptReport.Count > 0 ) {
						int nWhole = _ScriptReport.Count( s => s.Contains( " rebuilt;" ) );
						int nOnLines = _ScriptReport.Count( s => s.Contains( "; every statement on its line" ) );
						_ScriptReport.Insert( 0, string.Format( "{0} of {1} scripts decompiled whole (the rest keep a disassembly where a function could not be rebuilt); "
							+ "{2} with every statement on the line it began on in the original\r\n", nWhole, _ScriptReport.Count, nOnLines ) );
						File.WriteAllLines( Path.Combine( sOut, "_scripts.txt" ), _ScriptReport );
						Console.WriteLine( "unpasm: sma  " + _ScriptReport[0].Trim() );
						_ScriptReport.Clear();
					}
				}
			}
#if LMTOOLS
			return 0;
#else
			Program.Summary = string.Join( ", ", Counts ) + (nFailedAll > 0 ? ", " + nFailedAll + " failed" : "");
			return nFailedAll > 0 ? 2 : 0;
#endif
		}

#if LMTOOLS
		// UNPASM_MTXTIMES=<file>: each animation's build time (ms) and size written there...
		static readonly string _sMtxTimes = Environment.GetEnvironmentVariable( "UNPASM_MTXTIMES" );
		static readonly List<string> _MtxTimes = new List<string>();
#endif
		static bool _bMtxIntelCpu;					// assets mtx: this CPU runs rcpss / rsqrtss as Intel's did (PasmMath.NativeIsIntel())

		// The rebuild (Rev30.cs): each animation as a 30 fps source of true rotations, the frames the exporter left out
		// searched for, kept when unpasm's port of pasm compiles it back to the animation's own bytes; the sources at
		// retail's key times (below) for the rest.  Only on a CPU doing Intel's arithmetic (the port's answer is pasm's
		// only there), and not for a GameCube master (its animations stay as they were, for now)...
		static bool _bMtxRebuild, _bMtxFullSearch;
		static AnimHints _MtxHints;
		public const long MTX_SEARCH_WORK = 10000000;		// an animation's search in a normal run, in Rev30's steps
		public const int MTX_FULL_EFFORT = 2;				// the full search: Rev30's effort, and no limit an animation

		static void _MtxRebuildSetup( Mst Master ) {
#if LMTOOLS
			// UNPASM_MTX_KEYS: no rebuild (the sources at retail's key times only); UNPASM_MTX_SEARCH: the full search...
			bool bKinds = Environment.GetEnvironmentVariable( "UNPASM_MTX_EXACT" ) == null && Environment.GetEnvironmentVariable( "UNPASM_MTX_FUNCTIONAL" ) == null
				&& Environment.GetEnvironmentVariable( "UNPASM_MTX_KEYS" ) == null;
			_bMtxFullSearch = Environment.GetEnvironmentVariable( "UNPASM_MTX_SEARCH" ) != null;
#else
			bool bKinds = _sAnims == "auto" || _sAnims == "search";
			_bMtxFullSearch = _sAnims == "search";
#endif
			_bMtxRebuild = bKinds && _bMtxIntelCpu && !Master.IsGameCube;
			if( !_bMtxRebuild ) {
				return;
			}
			_MtxHints = AnimHints.Load( DataFiles.Animations );
			Rev30.Effort = _bMtxFullSearch ? MTX_FULL_EFFORT : 1;
			Rev30.MaxWork = _bMtxFullSearch ? 0 : MTX_SEARCH_WORK;
			Console.WriteLine( "unpasm: mtx  rebuilt as 30 fps output where that compiles back to the mst's bytes; {0} saved search results in {1}{2}", _MtxHints.Count, DataFiles.Animations,
				_bMtxFullSearch ? "; the full search for the rest" : "" );
		}
		const double _MTX_EXACT_ENOUGH = 0.1;		// An exact source this close to retail (degrees, the port's playback) is kept without building the other kind

		static void _Write( Mst Master, MstEntry Entry, string sOut ) {
			_Write( Master, Entry, Master.Read( Entry ), sOut );
		}

		static string _sOutRoot;					// assets' output folder (each file's own folder under it: OutLayout.Folder)

		static void _Write( Mst Master, MstEntry Entry, byte[] a, string sOut ) {
			// (the file's folder from the layout, pasmlayout.csv by default, else <TYPE>\ as before; its .aid beside it)
			string sName = _SourceName( Entry, a );
			sOut = Path.Combine( _sOutRoot, OutLayout.Folder( sName, Entry.Ext.ToUpperInvariant() ) );
			Directory.CreateDirectory( sOut );
			string sPath = Path.Combine( sOut, sName );
			switch( Entry.Ext ) {
			case "mtx": {
				XbAnim Anim = XbAnim.Read( a );
				if( _bMtxRebuild ) {
					// A saved result builds it without searching; "none" there: a search found nothing, so only the full
					// search tries again.  Kept only when the port compiles it back to these bytes...
					string sHint = _MtxHints.Find( a );
					Rev30.Rebuilt RB = sHint != AnimHints.NONE || _bMtxFullSearch ? Rev30.Rebuild( Anim, sHint == AnimHints.NONE ? null : sHint ) : null;
					if( RB != null && RB.Diff == null ) {
						File.WriteAllBytes( sPath, RB.Mtx.Write() );
						string sRbAid = Path.Combine( sOut, Entry.Base + ".aid" );
						if( RB.Aid.Length > 0 ) {
							File.WriteAllText( sRbAid, RB.Aid );
						} else if( File.Exists( sRbAid ) ) {
							File.Delete( sRbAid );
						}
						lock( AnimReport ) {
							AnimReport.Add( string.Format( "{0,-16} rebuilt at 30 fps{1}: same as retail", Entry.Name, RB.FromHint ? " (saved result)" : " (searched)" ) );
						}
						break;
					}
				}
				// pasm's default orientation threshold was 1 before it was 0.9995 (ConvertMtxFiles.h keeps the old line), and the
				// masters of .ape version 0x42 (the .mtx version didn't change) hold animations of both: an exact source is tried
				// at each there.  The .aid's threshold=0 asks pasm for the older one...
				float[] afThresholds = Master.ApeVersion <= Mst.APE_VERSION_REVIEW ? new float[] { 0.0f, -1.0f } : new float[] { -1.0f };
				float fExactThreshold = -1.0f;
				// Built against pasm's compressor (PasmAnim.cs) to play like retail whatever CPU pasm
				// runs on: frames at retail's key times, the rest on retail's path, and threshold=0 in
				// the .aid so pasm keeps every frame whose orientation steps change...
#if LMTOOLS
				// UNPASM_MTX_EXACT: the other kind of source, made so that a pasm doing Intel's arithmetic (mathcheck) stores
				// retail's own keys, at pasm's own threshold; _anims.txt says which come back whole in the port...
				// On a CPU that does Intel's arithmetic itself (_bMtxIntelCpu) the exact kind is tried first and kept when the
				// port brings it back as retail, key for key, or playing within _MTX_EXACT_ENOUGH degrees; else whichever
				// of the two plays closer to retail in the port.  UNPASM_MTX_FUNCTIONAL: only the first kind, as before...
				bool bExactOnly = Environment.GetEnvironmentVariable( "UNPASM_MTX_EXACT" ) != null;
				bool bTryExact = bExactOnly || (_bMtxIntelCpu && Environment.GetEnvironmentVariable( "UNPASM_MTX_FUNCTIONAL" ) == null);
#else
				// --anims exact: the other kind of source, made so that a pasm doing Intel's arithmetic stores retail's own
				// keys, at pasm's own threshold; _anims.txt says which come back whole in the port...
				// --anims auto: on a CPU that does Intel's arithmetic itself (_bMtxIntelCpu) the exact kind is tried first and
				// kept when the port brings it back as retail, key for key, or playing within _MTX_EXACT_ENOUGH degrees; else
				// whichever of the two plays closer to retail in the port.  --anims functional: only the first kind...
				bool bExactOnly = _sAnims == "exact";
				bool bTryExact = bExactOnly || (_bMtxIntelCpu && _sAnims != "functional");
#endif
				if( bExactOnly ) {
					PasmMath.Intel = true;
				}
				PasmAnim.BuildResult Built = null, Exact = null;
				bool bExact = false;
				string sKind = "";
				double fDeg, fDist, fScale, fExactDeg = 999, fExactDist = 999;
				string sWorst;
				if( bTryExact ) {
					foreach( float fThreshold in afThresholds ) {
						PasmAnim.BuildResult Try = PasmAnim.Build( Anim, new PasmAnimOptions { CompressAnim = Anim.CompO, CompressTime = Anim.TimeBits != 32, Functional = false, Threshold = fThreshold } );
						double fTryDeg = 999, fTryDist = 999;
						if( Try.Rebuilt != null ) {
							_Playback( Anim, Try.Rebuilt, out fTryDeg, out fTryDist, out fScale, out sWorst );
						}
						if( Exact == null || Try.Difference == null || fTryDeg < fExactDeg ) {
							Exact = Try;
							fExactDeg = fTryDeg;
							fExactDist = fTryDist;
							fExactThreshold = fThreshold;
						}
						if( Exact.Difference == null ) {
							break;
						}
					}
					if( bExactOnly || Exact.Difference == null || fExactDeg < _MTX_EXACT_ENOUGH ) {
						Built = Exact;
						bExact = true;
						sKind = Exact.Difference == null ? "" : string.Format( _Inv, "exact, within {0:F3} deg in the port: ", fExactDeg );
					}
				}
				if( Built == null ) {
					Built = PasmAnim.Build( Anim, new PasmAnimOptions { CompressAnim = Anim.CompO, CompressTime = Anim.TimeBits != 32, Functional = true } );
					fDeg = fDist = 999;
					if( Built.Rebuilt != null ) {
						_Playback( Anim, Built.Rebuilt, out fDeg, out fDist, out fScale, out sWorst );
					}
					if( Exact != null && (fExactDeg < fDeg - 0.0005 || (fExactDeg < fDeg + 0.0005 && fExactDist < fDist)) ) {
						sKind = string.Format( _Inv, "exact, within {0:F3} deg in the port (functional {1:F3}): ", fExactDeg, fDeg );
						Built = Exact;
						bExact = true;
					} else {
						sKind = string.Format( _Inv, "functional, within {0:F3} deg in the port{1}: ", fDeg, Exact != null ? string.Format( _Inv, " (exact {0:F3})", fExactDeg ) : "" );
					}
				}
				File.WriteAllBytes( sPath, Built.Mtx.Write() );
				lock( AnimReport ) {
					AnimReport.Add( string.Format( "{0,-16} {1}", Entry.Name, Built.Difference == null ? "same as retail" : sKind + Built.Difference ) );
				}
				string sAid = AnimDecompile.AidText( Anim ) + ((bExact ? fExactThreshold == 0.0f : Anim.CompO) ? "threshold=0\r\n" : "");
				string sAidFile = Path.Combine( sOut, Entry.Base + ".aid" );
				if( sAid.Length > 0 ) {
					File.WriteAllText( sAidFile, sAid );
				} else if( File.Exists( sAidFile ) ) {
					File.Delete( sAidFile );		// (an exact source compiles at pasm's own settings: none left from a run before)
				}
				break;
			}
			case "cam":
				File.WriteAllBytes( sPath, _Cam( a, _CamRebuild( Master ), Entry.Name ) );
				// Every channel keyed at every time only comes from anim_compress=0 (ConvertCamFiles.cpp)...
				int nTimes = Bin.U16( a, 32 );
				if( nTimes > 2 && Bin.U16( a, 26 ) == nTimes && Bin.U16( a, 28 ) == nTimes && Bin.U16( a, 30 ) == nTimes ) {
					File.WriteAllText( Path.Combine( sOut, Entry.Base + ".aid" ), "anim_compress=0\r\n" );
				}
				break;
			case "csv":	File.WriteAllBytes( sPath, _Csv( a ) ); break;
			case "fpr":	File.WriteAllBytes( sPath, Master.FprVersion < Mst.FPR_VERSION_RETAIL ? _Fpr7To8( a ) : a ); break;
			case "rdg":		// (a GameCube master's: the file as it was, pasm copies it in)
				File.WriteAllBytes( sPath, a );
				if( GcSound.IsLoadOrder( Master, Entry ) && a.Length % 4 == 0 ) {
					// (and as the Xbox's pasm takes it: the same numbers, the other way round)
					string sRdx = Entry.Base + ".rdx", sRdxDir = Path.Combine( _sOutRoot, OutLayout.Folder( sRdx, "RDX" ) );
					byte[] b = new byte[a.Length];
					for( int i = 0; i < a.Length; i++ ) b[i] = a[i ^ 3];
					Directory.CreateDirectory( sRdxDir );
					File.WriteAllBytes( Path.Combine( sRdxDir, sRdx ), b );
				} else if( GcSound.IsBank( Master, Entry ) ) {
					string sWvb = Entry.Base + ".wvb", sWvbDir = Path.Combine( _sOutRoot, OutLayout.Folder( sWvb, "WVB" ) );
					byte[] b = _WvbOfRdg( Master, a );
					Directory.CreateDirectory( sWvbDir );
					File.WriteAllBytes( Path.Combine( sWvbDir, sWvb ), b );
				}
				break;
			case "rdx":	File.WriteAllBytes( sPath, a ); break;
			case "wvb":	File.WriteAllBytes( sPath, _Wvb( a ) ); break;
			case "sfb":	File.WriteAllBytes( sPath, _Sfb( a, Entry.Name ) ); break;
			case "gt":	File.WriteAllText( sPath, _Gt( a, Master.GtVersion ), Encoding.ASCII ); break;
			case "fnt":	File.WriteAllBytes( sPath, _Fnt( a, Entry.Base, Master ) ); break;
			case "sma": {
				SmallDecompileResult R = _DecompileScript( a, Entry.Name );
				File.WriteAllText( sPath, R.Source.Replace( "\n", "\r\n" ), _Latin1 );
				_ScriptReport.Add( string.Format( "{0,-16} {1}; {2}{3}", Entry.Name, R.Failed == 0 ? "rebuilt"
					: R.Failed + " of " + R.Functions + " functions not rebuilt: " + string.Join( "; ", R.Errors ),
					R.LinesPlaced == R.Lines ? "every statement on its line (" + R.Lines + " lines)" : R.LinesPlaced + " of " + R.Lines + " statement lines kept",
					R.OneInclude ? "; the library in one #include (" + SmallPrinter.ALL_INCLUDE + ")" : "" ) );
				break;
			}
			}
		}

		// pasm stores a font's and a wave bank's file title in it (GetFileTitle()), so the
		// source file had that case (TFHarialW$.fnt); the master file's entry name is lower...
		static string _SourceName( MstEntry Entry, byte[] a ) {
			string sTitle = Entry.Ext == "fnt" ? Bin.Str( a, 5, 32 ) : Entry.Ext == "wvb" ? Bin.Str( a, 0, 12 ) : null;
			if( sTitle != null && string.Equals( sTitle, Entry.Base, StringComparison.OrdinalIgnoreCase ) ) {
				return sTitle + "." + Entry.Ext;
			}
			return Entry.Name;
		}

		//==============================================================================
		// .cam: FCamAnim_t back to the exporter's CamInfo_t (104 bytes) + CamFrame_t[]
		// (secs, fov, CFMtx43), one frame per Max frame.  The user property string the
		// exporter appended isn't compiled, so there is none.
		//==============================================================================

		const uint _CAM_VERSION = 0x08010500;		// FVERSION_APE_VERSION, as the exporter wrote it

		// Whether cameras are first rebuilt as true rotations (CamRev.cs): as the animations' rebuild, only on a CPU doing
		// Intel's arithmetic (the port's answer is pasm's only there), not for a GameCube master, and not when the
		// older kinds of source are asked for (--anims keys | exact | functional; lmtools: UNPASM_CAM_STEER)...
		static bool _CamRebuild( Mst Master ) {
#if LMTOOLS
			bool bKinds = Environment.GetEnvironmentVariable( "UNPASM_CAM_STEER" ) == null && Environment.GetEnvironmentVariable( "UNPASM_CAM_INTEL" ) == null;
#else
			bool bKinds = _sAnims == "auto" || _sAnims == "search";
#endif
			return bKinds && !Master.IsGameCube && PasmMath.NativeIntel;
		}

		static readonly List<string> CamReport = new List<string>();

		static byte[] _Cam( byte[] a, bool bRebuild, string sEntry ) {
			string sName = Bin.Str( a, 0, 16 );
			float fTotal = Bin.F32( a, 16 );
			int nF = Bin.U16( a, 26 ), nT = Bin.U16( a, 28 ), nO = Bin.U16( a, 30 ), nTimes = Bin.U16( a, 32 );
			int nTimesAt = (int)Bin.U32( a, 36 ), nFIdx = (int)Bin.U32( a, 40 ), nTIdx = (int)Bin.U32( a, 44 ), nOIdx = (int)Bin.U32( a, 48 );
			int nFAt = (int)Bin.U32( a, 52 ), nTAt = (int)Bin.U32( a, 56 ), nOAt = (int)Bin.U32( a, 60 );

			float[] Times = new float[nTimes];
			for( int i = 0; i < nTimes; i++ ) {
				Times[i] = Bin.F32( a, nTimesAt + i * 4 );
			}
			float[] FSecs = new float[nF], TSecs = new float[nT], OSecs = new float[nO];
			float[][] FVal = new float[nF][], TVal = new float[nT][], OVal = new float[nO][];
			for( int k = 0; k < nF; k++ ) {
				FSecs[k] = Times[Bin.U16( a, nFIdx + k * 2 )];
				FVal[k] = new float[] { Bin.F32( a, nFAt + k * 4 ) };
			}
			for( int k = 0; k < nT; k++ ) {
				TSecs[k] = Times[Bin.U16( a, nTIdx + k * 2 )];
				TVal[k] = new float[] { Bin.F32( a, nTAt + k * 12 ), Bin.F32( a, nTAt + k * 12 + 4 ), Bin.F32( a, nTAt + k * 12 + 8 ) };
			}
			for( int k = 0; k < nO; k++ ) {
				OSecs[k] = Times[Bin.U16( a, nOIdx + k * 2 )];
				OVal[k] = FQuat.Normalized( new float[] { Bin.F32( a, nOAt + k * 16 ), Bin.F32( a, nOAt + k * 16 + 4 ), Bin.F32( a, nOAt + k * 16 + 8 ), Bin.F32( a, nOAt + k * 16 + 12 ) } );
			}

			// FOV and position as the game plays them (pasm keeps their keys exactly); the
			// rotation chosen so pasm on this PC keeps retail's orientation keys (Cam.cs)...
			List<PasmCam.Frame> Frames = new List<PasmCam.Frame>();
			foreach( float t in _CamFrameTimes( Times, fTotal ) ) {
				PasmCam.Frame F = new PasmCam.Frame { Secs = t, Fov = _Lerp( FSecs, FVal, t )[0] };
				float[] p = _Lerp( TSecs, TVal, t );
				F.M[9] = p[0]; F.M[10] = p[1]; F.M[11] = p[2];
				Frames.Add( F );
			}
			bool bCompress = !(nTimes > 2 && nF == nTimes && nT == nTimes && nO == nTimes);
			bool bWasIntel = PasmMath.Intel;
			string sWhy = null;
			if( bRebuild ) {
				// True rotations that pasm compiles back to these bytes (CamRev.cs), kept only when the port does...
				PasmMath.Intel = true;
				try {
					CamRev.Info I = new CamRev.Info();
					if( CamRev.Rebuild( Frames, CamAnim.Read( a ), bCompress, I ) ) {
						if( PasmCam.Compile( sName, Frames, bCompress ).SequenceEqual( a ) ) {
							CamReport.Add( string.Format( CultureInfo.InvariantCulture, "{0,-16} rebuilt as true rotations: same as retail ({1} orientation keys; {2} frames between them, {3} moved off the played path to pick pasm's rounding, {4} of those by more than 0.0005, at most {5:F4})",
								sEntry, I.Keys, I.Between, I.Moved, I.Wide, I.Worst ) );
							return PasmCam.WriteSource( sName, Frames );
						}
						sWhy = "the port does not compile the rebuilt file back to the mst's bytes";
					} else {
						sWhy = I.Why;
					}
				} finally {
					PasmMath.Intel = bWasIntel;
				}
				foreach( PasmCam.Frame F in Frames ) {
					Array.Clear( F.M, 0, 9 );
				}
			}
#if LMTOOLS
			PasmMath.Intel = Environment.GetEnvironmentVariable( "UNPASM_CAM_INTEL" ) != null;
#else
			PasmMath.Intel = !PasmMath.OwnCpu;		// (--own-cpu: this PC's own rcpss / rsqrtss, the camera steered for the stock pasm that runs here)
#endif
			try {
				PasmCam.SteerOrientation( Frames, CamAnim.Read( a ), bCompress );
				// (what the port, with Intel's tables, makes of it)
				PasmMath.Intel = true;
				CamReport.Add( string.Format( "{0,-16} steered for this PC's pasm{1}: {2}", sEntry, sWhy != null ? " (" + sWhy + ")" : "",
					PasmCam.Compile( sName, Frames, bCompress ).SequenceEqual( a ) ? "same as retail" : "not retail's bytes" ) );
			} finally {
				PasmMath.Intel = bWasIntel;
			}
			return PasmCam.WriteSource( sName, Frames );
		}

		// The exporter wrote a frame at every Max frame; pasm kept the times where a key was.
		// The rate is the first of 30/25/60/24 fps every key time sits on, else the key times...
		static List<float> _CamFrameTimes( float[] Times, float fTotal ) {
			foreach( int nFps in new[] { 30, 25, 60, 24 } ) {
				int nTicks = 4800 / nFps;
				if( Times.All( t => Math.Abs( t * nFps - Math.Round( t * nFps ) ) < 0.002 ) ) {
					List<float> Frames = new List<float>();
					int nLast = (int)Math.Round( fTotal * nFps );
					for( int k = 0; k <= nLast; k++ ) {
						float t = (float)(k * nTicks) / 4800.0f;
						int nKey = Array.FindIndex( Times, x => Math.Abs( x - t ) < 0.0005f );
						Frames.Add( nKey >= 0 ? Times[nKey] : t );		// A key's own time where there is one
					}
					return Frames;
				}
			}
			return Times.ToList();
		}

		static float[] _Lerp( float[] Secs, float[][] Val, float t ) {
			int n = Secs.Length;
			if( t <= Secs[0] ) {
				return Val[0];
			}
			if( t >= Secs[n - 1] ) {
				return Val[n - 1];
			}
			int k = 0;
			while( k + 2 < n && Secs[k + 1] <= t ) {
				k++;
			}
			float f = (t - Secs[k]) / (Secs[k + 1] - Secs[k]);
			float[] v = new float[Val[k].Length];
			for( int j = 0; j < v.Length; j++ ) {
				v[j] = Val[k][j] * (1.0f - f) + Val[k + 1][j] * f;
			}
			return v;
		}

		static float[] _Slerp( float[] Secs, float[][] Val, float t ) {
			int n = Secs.Length;
			if( t <= Secs[0] ) {
				return Val[0];
			}
			if( t >= Secs[n - 1] ) {
				return Val[n - 1];
			}
			int k = 0;
			while( k + 2 < n && Secs[k + 1] <= t ) {
				k++;
			}
			if( t == Secs[k] ) {
				return Val[k];
			}
			return FQuat.Normalized( FQuat.Slerp( (t - Secs[k]) / (Secs[k + 1] - Secs[k]), Val[k], Val[k + 1] ) );
		}

		//==============================================================================
		// .csv: FDataGamFile_Header_t back to rows (ConvertCsvFiles.cpp, CSVFile.cpp).
		// A table is its key in column 0 and its fields after it; long tables go on over
		// rows with an empty column 0.  Numbers are written so wcstod gives the same f32
		// and with nothing but -+.0-9 (pasm's test for a number); wide strings as |text
		// with \n for newlines.  A row with a comma in a field is written "a","b",... (the
		// only quoting pasm's reader knows).  ANSI (code page 1252) unless a wide string
		// needs Unicode, then UTF-16 with pasm's 0xFEFF cookie and lines kept under its
		// 1024-character read.
		//==============================================================================

		const int _CSV_FIELDS_PER_ROW = 16;
		const int _CSV_MAX_LINE = 900;

		static byte[] _Csv( byte[] a ) {
			int nTables = (int)Bin.U32( a, 4 ), nTablesAt = (int)Bin.U32( a, 8 );
			List<List<string>> Rows = new List<List<string>>();
			bool bUnicode = false;
			for( int i = 0; i < nTables; i++ ) {
				int n = nTablesAt + i * 16;
				string sKey = _Ansi.GetString( a, (int)Bin.U32( a, n ), (int)Bin.U32( a, n + 4 ) );
				int nFields = Bin.U16( a, n + 8 ), nFieldsAt = (int)Bin.U32( a, n + 12 );
				List<string> Fields = new List<string>();
				for( int j = 0; j < nFields; j++ ) {
					int f = nFieldsAt + j * 12;
					uint nType = Bin.U32( a, f );
					if( nType == 1 ) {
						Fields.Add( _CsvNumber( Bin.F32( a, f + 4 ) ) );
					} else if( nType == 2 ) {
						int nAt = (int)Bin.U32( a, f + 4 ), nLen = (int)Bin.U32( a, f + 8 );
						string s = Encoding.Unicode.GetString( a, nAt, nLen * 2 );
						if( _Ansi.GetString( _Ansi.GetBytes( s ) ) != s ) {
							bUnicode = true;
						}
						Fields.Add( "|" + s.Replace( "\n", "\\n" ) );
					} else {
						Fields.Add( _Ansi.GetString( a, (int)Bin.U32( a, f + 4 ), (int)Bin.U32( a, f + 8 ) ) );
					}
				}
				// The key, then the fields a row at a time...
				List<string> Row = new List<string> { sKey };
				int nLine = sKey.Length;
				foreach( string s in Fields ) {
					if( Row.Count > 1 && (Row.Count > _CSV_FIELDS_PER_ROW || nLine + s.Length + 3 > _CSV_MAX_LINE) ) {
						Rows.Add( Row );
						Row = new List<string> { "" };
						nLine = 0;
					}
					Row.Add( s );
					nLine += s.Length + 3;
				}
				Rows.Add( Row );
			}
			StringBuilder sb = new StringBuilder();
			foreach( List<string> Row in Rows ) {
				if( Row.Any( s => s.Contains( "," ) ) ) {
					sb.Append( "\"" ).Append( string.Join( "\",\"", Row ) ).Append( "\"" );
				} else {
					sb.Append( string.Join( ",", Row ) );
				}
				sb.Append( "\r\n" );
			}
			if( Rows.Count < 2 ) {
				// CCSVFile counts columns from every row but the last (row 1 is read as its
				// header first), so pasm rejects a one-row file: a comment row after it...
				sb.Append( "# unpasm\r\n" );
			}
			if( !bUnicode ) {
				return _Ansi.GetBytes( sb.ToString() );
			}
			byte[] aText = Encoding.Unicode.GetBytes( sb.ToString() );
			byte[] aFile = new byte[aText.Length + 2];
			aFile[0] = 0xFF;
			aFile[1] = 0xFE;
			Array.Copy( aText, 0, aFile, 2, aText.Length );
			return aFile;
		}

		static string _CsvNumber( float f ) {
			if( f == 0.0f && BitConverter.GetBytes( f )[3] == 0x80 ) {
				return "-0";		// .NET writes negative zero as "0"; the tables have some
			}
			string s = f.ToString( "R", _Inv );
			if( s.IndexOfAny( new[] { 'E', 'e' } ) < 0 && (float)double.Parse( s, _Inv ) == f ) {
				return s;
			}
			double d = f;
			for( int nDigits = 1; nDigits <= 50; nDigits++ ) {
				s = d.ToString( "F" + nDigits, _Inv );
				if( (float)double.Parse( s, _Inv ) == f ) {
					return s;
				}
			}
			return d.ToString( "F50", _Inv );
		}

		//==============================================================================
		// .wvb: the Xbox ADPCM bank back to WavBanker's bank (WavBank_Header_t, 808 bytes;
		// WavBank_Entry_t, 40 bytes each; then each wave as a whole .wav file).  pasm
		// takes PCM only (WavToADPCM_Xbox.cpp), so each wave is decoded to 16-bit PCM and
		// cut to the length the bank recorded (fSecsOfAudio x rate).
		//==============================================================================

		const int _WAVBANK_HEADER = 808, _WAVBANK_ENTRY = 40, _STRING_LEN = 256;

		static byte[] _Wvb( byte[] a ) {
			int nWaves = (int)Bin.U32( a, 12 );
			int nFormatsAt = 32 + nWaves * 40, nSamplesAt = nFormatsAt + nWaves * 20;
			List<byte[]> Wavs = new List<byte[]>();
			List<string> Names = new List<string>();
			List<float> Secs = new List<float>();
			List<int> Channels = new List<int>(), Rates = new List<int>();
			for( int w = 0; w < nWaves; w++ ) {
				int n = 32 + w * 40;
				string sName = Bin.Str( a, n, 12 );
				int nLength = (int)Bin.U32( a, n + 12 ), nOffset = (int)Bin.U32( a, n + 16 ), nIndex = (int)Bin.U32( a, n + 24 );
				float fSecs = Bin.F32( a, n + 28 );
				int nFmt = nFormatsAt + nIndex * 20;
				int nTag = Bin.U16( a, nFmt ), nChannels = Bin.U16( a, nFmt + 2 ), nRate = (int)Bin.U32( a, nFmt + 4 );
				int nBlockAlign = Bin.U16( a, nFmt + 12 ), nSpb = Bin.U16( a, nFmt + 18 );
				if( nTag != 0x69 ) {
					throw new InvalidDataException( sName + ": not Xbox ADPCM (format " + nTag + ")" );
				}
				if( nBlockAlign == 0 ) {
					nBlockAlign = 36 * nChannels;
				}
				if( nSpb < 2 ) {
					nSpb = 64;
				}
				short[][] Pcm = XboxAdpcm.Decode( a, nSamplesAt + nOffset, nLength, nChannels, nBlockAlign, nSpb );
				int nSamples = Pcm[0].Length;
				int nWanted = (int)Math.Round( fSecs * nRate );
				if( nWanted > 0 && nWanted < nSamples ) {
					nSamples = nWanted;
				}
				Wavs.Add( Wav.Write( Pcm, nSamples, nRate ) );
				Names.Add( sName );
				Secs.Add( fSecs );
				Channels.Add( nChannels );
				Rates.Add( nRate );
			}
			return _WavBank( Names, Secs, Channels, Rates, Wavs );
		}

		// (a GameCube master's bank, GcSound.cs...)
		static GcSound _Sounds;
		static Mst _SoundsOf;
		static byte[] _WvbOfRdg( Mst Master, byte[] a ) {
			if( _SoundsOf != Master ) {
				_Sounds = new GcSound( Master );
				_SoundsOf = Master;
			}
			List<string> Names = new List<string>();
			List<float> Secs = new List<float>();
			List<int> Channels = new List<int>(), Rates = new List<int>();
			List<byte[]> Wavs = new List<byte[]>();
			_Sounds.Bank( a, Names, Secs, Channels, Rates, Wavs );
			return _WavBank( Names, Secs, Channels, Rates, Wavs );
		}

		static byte[] _WavBank( List<string> Names, List<float> Secs, List<int> Channels, List<int> Rates, List<byte[]> Wavs ) {
			int nWaves = Wavs.Count;
			BinWriter W = new BinWriter();
			int nTotal = _WAVBANK_HEADER + nWaves * _WAVBANK_ENTRY + Wavs.Sum( x => x.Length );
			W.U32( _FANG );
			W.U32( 2 );								// WAV_BANK_VERSION_NUM
			W.U32( (uint)nTotal );
			W.U32( (uint)nWaves );
			W.U32( 0 );								// nModifiedTime
			W.Str( "unpasm", _STRING_LEN );			// szCreatedBy
			W.Str( "unpasm", _STRING_LEN );			// szLastModifiedBy
			W.Zeros( _STRING_LEN + 5 * 4 );			// WavBank_ToolSettings_t
			int nAt = _WAVBANK_HEADER + nWaves * _WAVBANK_ENTRY;
			for( int w = 0; w < nWaves; w++ ) {
				W.U32( (uint)Wavs[w].Length );
				W.U32( (uint)nAt );
				W.U32( 0 );							// pData
				W.U32( 0 );							// nModifiedTime
				W.Str( Names[w], 12 );
				W.F32( Secs[w] );
				W.U32( (uint)Channels[w] );
				W.U32( (uint)Rates[w] );
				nAt += Wavs[w].Length;
			}
			foreach( byte[] aWav in Wavs ) {
				W.Bytes( aWav );
			}
			return W.ToArray();
		}

		//==============================================================================
		// .sfb: FData_SFxBank_Header_t back to SndSeqBanker's bank (SeqBank_Header_t, 812
		// bytes; SeqBank_Fx_t, 36 bytes each; SeqBank_Cmd_t, 72 bytes each).  The volume
		// was a percent; the pitch percent is the one pasm's formula turns into the same
		// f32 frequency factor.
		//==============================================================================

		const int _SEQBANK_HEADER = 812, _SEQBANK_FX = 36, _SEQBANK_CMD = 72;

		static byte[] _Sfb( byte[] a, string sFile ) {
			string sBank = Bin.Str( a, (int)Bin.U32( a, 0 ), 256 );
			int nFxs = (int)Bin.U32( a, 8 ), nSeqAt = (int)Bin.U32( a, 12 );
			List<string> FxNames = new List<string>();
			List<List<byte[]>> FxCmds = new List<List<byte[]>>();
			int nCmds = 0;
			for( int i = 0; i < nFxs; i++ ) {
				int n = nSeqAt + i * 16;
				FxNames.Add( Bin.Str( a, (int)Bin.U32( a, n ), 16 ) );
				int nNum = (int)Bin.U32( a, n + 4 ), nCmdAt = (int)Bin.U32( a, n + 8 );
				List<byte[]> Cmds = new List<byte[]>();
				for( int j = 0; j < nNum; j++ ) {
					int c = nCmdAt + j * 8;
					if( Bin.U32( a, c ) != 0 ) {
						throw new InvalidDataException( "unknown command type " + Bin.U32( a, c ) );
					}
					int p = (int)Bin.U32( a, c + 4 );
					BinWriter C = new BinWriter();
					C.U32( (uint)j );					// nCmdIndex
					C.U32( 1 );							// SEQ_BANK_CMD_TYPE_PLAY
					C.Str( Bin.Str( a, (int)Bin.U32( a, p ), 12 ), 12 );
					C.U32( Bin.U32( a, p + 8 ) );		// nNumLoops
					C.U32( (uint)Math.Round( Bin.F32( a, p + 12 ) * 100.0f ) );
					C.S32( _PitchPercent( Bin.F32( a, p + 16 ) ) );
					C.Zeros( _SEQBANK_CMD - C.Pos );
					Cmds.Add( C.ToArray() );
				}
				FxCmds.Add( Cmds );
				nCmds += nNum;
			}
			if( nCmds != nFxs ) {
				// SeqBank::Read() reads one command block per command count, so pasm only
				// reads a bank right when every effect has one command...
				Console.Error.WriteLine( "unpasm: {0}: {1} effects with {2} commands (SndSeqBanker's reader expects one each)", sFile, nFxs, nCmds );
			}

			BinWriter W = new BinWriter();
			W.U32( _FANG );
			W.U32( 2 );								// SEQ_BANK_VERSION_NUM
			W.U32( (uint)(_SEQBANK_HEADER + nFxs * _SEQBANK_FX + nCmds * _SEQBANK_CMD) );
			W.U32( (uint)nFxs );
			W.U32( (uint)nCmds );
			W.U32( 0 );								// nModifiedTime
			W.U32( 64 );							// nSizeOfEachCmd
			W.Str( "unpasm", _STRING_LEN );
			W.Str( "unpasm", _STRING_LEN );
			W.Str( sBank + ".wvb", _STRING_LEN );	// szBankFileUsed (pasm keeps the title)
			W.Zeros( 4 * 4 );
			int nAt = _SEQBANK_HEADER + nFxs * _SEQBANK_FX;
			for( int i = 0; i < nFxs; i++ ) {
				W.U32( (uint)FxCmds[i].Count );
				W.U32( (uint)(FxCmds[i].Count * _SEQBANK_CMD) );
				W.U32( (uint)nAt );
				W.U32( 0 );							// paCmds
				W.Str( FxNames[i], 16 );
				W.U32( 0 );							// nNumAllocatedCmds
				nAt += FxCmds[i].Count * _SEQBANK_CMD;
			}
			foreach( List<byte[]> Cmds in FxCmds ) {
				foreach( byte[] aCmd in Cmds ) {
					W.Bytes( aCmd );
				}
			}
			return W.ToArray();
		}

		// CConvertSfbFile's pitch percent -> frequency factor, as f32...
		static float _Factor( int nPitch ) {
			if( nPitch == 0 ) {
				return 1.0f;
			}
			if( nPitch > 0 ) {
				return ((float)(nPitch + 100)) * (1.0f / 100.0f);
			}
			if( nPitch < -99 ) {
				return 1.0f / (((float)nPitch) * (1.0f / -100.0f));
			}
			return 1.0f - (((float)nPitch) * (1.0f / -200.0f));
		}

		static int _PitchPercent( float fFactor ) {
			int nBest = 0;
			float fBestErr = float.MaxValue;
			for( int r = 0; r <= 10000; r++ ) {
				foreach( int nPitch in r == 0 ? new[] { 0 } : new[] { r, -r } ) {
					float fErr = Math.Abs( _Factor( nPitch ) - fFactor );
					if( fErr < fBestErr ) {
						fBestErr = fErr;
						nBest = nPitch;
						if( fErr == 0.0f ) {
							return nBest;
						}
					}
				}
			}
			return nBest;
		}

		//==============================================================================
		// .fpr: an FParticleDef_t, which pasm copies.  The E3 build's are version 7, which
		// retail's pasm refuses (ConvertFprFiles.cpp: not the struct's size): made version 8 by
		// the particle editor's own rule (Spit, DefFileIO.cpp): each keyframe's sound pitch
		// becomes a min / max pair, both the old value, followed by a sound radius of 100.
		//==============================================================================

		const int _FPR_7_BYTES = 1148, _FPR_7_CHUNK1 = 76, _FPR_7_CHUNK2 = 348;

		static byte[] _Fpr7To8( byte[] a ) {
			if( a.Length != _FPR_7_BYTES || Bin.U32( a, 0 ) != 7 ) {
				throw new InvalidDataException( "not a version 7 particle file, though the mst's header says so" );
			}
			BinWriter W = new BinWriter();
			W.U32( 8 );
			for( int i = 4; i < a.Length; i += 4 ) {
				if( i == _FPR_7_CHUNK1 || i == _FPR_7_CHUNK1 + _FPR_7_CHUNK2 ) {
					W.U32( Bin.U32( a, i - 4 ) );
					W.F32( 100 );
				}
				W.U32( Bin.U32( a, i ) );
			}
			return W.ToArray();
		}

		//==============================================================================
		// .gt: CAIGraph's binary (48-byte CAIGraph, 128-byte GraphVert slots (160 in the E3
		// build's, the same fields and then 32 bytes more), 8-byte
		// CGraphPoi in 16-byte slots, hazard name pointers and names) back to MAI's text, written
		// as CAIGraph::SaveToAsciiFile() lays it out.
		//==============================================================================

		const int _GT_HEADER = 48, _GT_EDGE = 20;

		static string _GtFloat( float f ) {
			string s = ((double)f).ToString( "F6", _Inv );
			return (float)double.Parse( s, _Inv ) == f ? s : f.ToString( "R", _Inv );
		}

		static string _Gt( byte[] a, uint nGtVersion ) {
			int nVerts = Bin.U16( a, 0 ), nPoi = Bin.U16( a, 2 ), nHaz = Bin.U16( a, 8 );
			int nVertBytes = nGtVersion >= Mst.GT_VERSION_RETAIL ? 128 : 160;
			const int nPoiBytes = 16;			// (8 bytes of data in a class declared 16-byte aligned)
			_GtCheck( a, _GT_HEADER + nVerts * nVertBytes + nPoi * nPoiBytes + nHaz * 4, nHaz );
			StringBuilder sb = new StringBuilder();
			string sIn1 = "    ", sIn2 = "        ";
			for( int v = 0; v < nVerts; v++ ) {
				int n = _GT_HEADER + v * nVertBytes;
				int nEdges = a[n + 24];
				if( nEdges == 0xFD ) {
					continue;			// VERT_SLOT_FREE
				}
				int nProps = a[n + 25];
				sb.Append( "BEGIN_VERT " ).Append( v ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "LOC_X " ).Append( _GtFloat( Bin.F32( a, n ) ) ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "LOC_Y " ).Append( _GtFloat( Bin.F32( a, n + 4 ) ) ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "LOC_Z " ).Append( _GtFloat( Bin.F32( a, n + 8 ) ) ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "SAFE_RADIUS " ).Append( _GtFloat( Bin.F32( a, n + 16 ) ) ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "HEIGHTCLEARANCE " ).Append( _GtFloat( Bin.F32( a, n + 20 ) ) ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "CUSTOM_VOL " ).Append( (nProps & 0x01) != 0 ? 1 : 0 ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "IS_3D " ).Append( (nProps & 0x02) != 0 ? 1 : 0 ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "HAZARD_ID " ).Append( a[n + 27] ).Append( "\r\n" );
				sb.Append( sIn1 ).Append( "\r\n" );
				for( int e = 0; e < nEdges && e < 5; e++ ) {
					int m = n + 28 + e * _GT_EDGE;
					int nEP = Bin.U16( a, m + 2 );
					sb.Append( sIn1 ).Append( "BEGIN_EDGE\r\n" );
					sb.Append( sIn2 ).Append( "NEXT_VERT_ID " ).Append( Bin.U16( a, m ) ).Append( "\r\n" );
					sb.Append( sIn2 ).Append( "LENGTH " ).Append( _GtFloat( Bin.F32( a, m + 4 ) ) ).Append( "\r\n" );
					sb.Append( sIn2 ).Append( "HEIGHTCLEARANCE " ).Append( _GtFloat( Bin.F32( a, m + 8 ) ) ).Append( "\r\n" );
					sb.Append( sIn2 ).Append( "MAXSAFEWIDTH " ).Append( _GtFloat( Bin.F32( a, m + 12 ) ) ).Append( "\r\n" );
					sb.Append( sIn2 ).Append( "UMAXPOSHEIGHTDELTA " ).Append( a[m + 18] ).Append( "\r\n" );
					sb.Append( sIn2 ).Append( "HAZARD_ID " ).Append( a[m + 16] ).Append( "\r\n" );
					sb.Append( sIn2 ).Append( "EDGE_GUID " ).Append( a[m + 17] ).Append( "\r\n" );
					if( (nEP & 0x0001) != 0 ) { sb.Append( sIn2 ).Append( "FAILEDEDGETEST 1\r\n" ); }
					if( (nEP & 0x0002) != 0 ) { sb.Append( sIn2 ).Append( "CUSTOM_VOL 1\r\n" ); }
					if( (nEP & 0x0004) != 0 ) { sb.Append( sIn2 ).Append( "IS_3D 1\r\n" ); }
					switch( nEP & 0x0038 ) {
					case 0x0008: sb.Append( sIn2 ).Append( "JUMPTYPE_OBSTACLE 1\r\n" ); break;
					case 0x0010: sb.Append( sIn2 ).Append( "JUMPTYPE_LEDGE 1\r\n" ); break;
					case 0x0018: sb.Append( sIn2 ).Append( "JUMPTYPE_V2V 1\r\n" ); break;
					case 0x0020: sb.Append( sIn2 ).Append( "JUMPTYPE_HOVER 1\r\n" ); break;
					}
					if( (nEP & 0x0040) != 0 ) { sb.Append( sIn2 ).Append( "DOWN_ONLY 1\r\n" ); }
					if( (nEP & 0x0080) != 0 ) { sb.Append( sIn2 ).Append( "UP_ONLY 1\r\n" ); }
					if( (nEP & 0x0100) != 0 ) { sb.Append( sIn2 ).Append( "HAZARD_DOOR 1\r\n" ); }
					if( (nEP & 0x0200) != 0 ) { sb.Append( sIn2 ).Append( "HAZARD_LIFT 1\r\n" ); }
					if( (nEP & 0x0400) != 0 ) { sb.Append( sIn2 ).Append( "HAZARD_SWITCH 1\r\n" ); }
					if( (nEP & 0x0800) != 0 ) { sb.Append( sIn2 ).Append( "HAZARD_DESTRUCT 1\r\n" ); }
					if( (nEP & 0x1000) != 0 ) { sb.Append( sIn2 ).Append( "HAZARD_BRIDGE 1\r\n" ); }
					sb.Append( sIn1 ).Append( "END_EDGE\r\n" );
					sb.Append( sIn1 ).Append( "\r\n" );
				}
				sb.Append( "END_VERT\r\n" );
				sb.Append( "\r\n\r\n" );
			}
			int nAt = _GT_HEADER + nVerts * nVertBytes;
			if( nPoi > 0 ) {
				sb.Append( "BEGIN_POI\r\n" );
				for( int i = 1; i < nPoi; i++ ) {			// Slot 0 is never written
					int p = nAt + i * nPoiBytes;
					if( a[p + 7] == 0x80 ) {
						continue;							// POI_SLOT_FREE
					}
					sb.AppendFormat( "{0} {1} {2} {3} {4} {5}\r\n", Bin.U16( a, p ), Bin.U16( a, p + 2 ), (sbyte)a[p + 4], (sbyte)a[p + 5], (sbyte)a[p + 6], a[p + 7] );
				}
				sb.Append( "END_POI\r\n" );
			}
			nAt += nPoi * nPoiBytes + nHaz * 4;
			for( int h = 0; h < nHaz; h++ ) {
				string sHaz = Bin.Str( a, nAt, 64 );
				sb.Append( "HAZNAME " ).Append( sHaz ).Append( "\r\n" );
				nAt += sHaz.Length + 1;
			}
			return sb.ToString();
		}

		// The sizes the master's version gives must end on the file's last hazard name...
		static void _GtCheck( byte[] a, int nAt, int nHaz ) {
			for( int h = 0; h < nHaz && nAt < a.Length; h++ ) {
				nAt += Bin.Str( a, nAt, 64 ).Length + 1;
			}
			if( nAt != a.Length ) {
				throw new InvalidDataException( "its size isn't what the mst's .gt version gives" );
			}
		}

		//==============================================================================
		// .fnt: FDataFntFile_Font_t back to Fontomatic's script (UTF-16, CRLF).  Each
		// letter's pixel rectangle comes from its UVs and its page's size (the page TGAs
		// are <font>$<n> in the master file); its vertical alignment is pasm's
		// (align - height) - top, written back as align (top is 0 when every letter's
		// align - height is 0 or more, which these then are).  TEXT holds each letter's
		// character in letter order.
		//==============================================================================

		static byte[] _Fnt( byte[] a, string sFont, Mst Master ) {
			float fLetterSpacing = Bin.F32( a, 40 ), fWordSpacing = Bin.F32( a, 44 ), fItalic = Bin.F32( a, 48 );
			float fRuler = Bin.F32( a, 52 ), fWidth = Bin.F32( a, 56 ), fHeight = Bin.F32( a, 60 );
			int nBucketLetters = Bin.U16( a, 576 ), nLetters = Bin.U16( a, 578 ), nPages = a[581];
			int nBucketLettersAt = (int)Bin.U32( a, 588 ), nLettersAt = (int)Bin.U32( a, 592 );

			// Each letter's character (A-Z/a-z copies pasm adds for a missing case lose to the
			// one listed first; either compiles the same)...
			char[] Chars = new char[nLetters];
			bool[] bHave = new bool[nLetters];
			for( int i = 0; i < nBucketLetters; i++ ) {
				int nCode = Bin.U16( a, nBucketLettersAt + i * 4 ), nLetter = Bin.U16( a, nBucketLettersAt + i * 4 + 2 );
				if( nLetter < nLetters && (!bHave[nLetter] || (char.IsUpper( (char)nCode ) && char.ToLowerInvariant( (char)nCode ) == Chars[nLetter])) ) {
					Chars[nLetter] = (char)nCode;
					bHave[nLetter] = true;
				}
			}

			int[] PageW = new int[nPages], PageH = new int[nPages];
			for( int p = 0; p < nPages; p++ ) {
				MstEntry Page = Master.Find( sFont + p + ".tga" );
				if( Page == null ) {
					// (a font whose page was taken out of the master: the E3 master has four.  The page's size is in its letters: pixels
					// over UVs, to the power of two a texture has)
					PageW[p] = _FntPageSize( a, nLettersAt, nLetters, p, 12, 28 );
					PageH[p] = _FntPageSize( a, nLettersAt, nLetters, p, 16, 32 );
					if( PageW[p] == 0 || PageH[p] == 0 ) {
						throw new InvalidDataException( "no page " + sFont + p + ".tga, and its letters don't give its size" );
					}
					Console.Error.WriteLine( "unpasm: {0}.fnt: its page {0}{1}.tga ({2}x{3}) is not in the mst: the font is written without it", sFont, p, PageW[p], PageH[p] );
					continue;
				}
				XbTex Tex = XbTex.Decode( Master.Read( Page ) );
				PageW[p] = Tex.Width;
				PageH[p] = Tex.Height;
				if( Master.IsGameCube ) {
					// (pasm halved the page for the GameCube, not the font: its pixels are of the page it was drawn on, whose size
					// is in its letters)
					int nW = _FntPageSize( a, nLettersAt, nLetters, p, 12, 28 ), nH = _FntPageSize( a, nLettersAt, nLetters, p, 16, 32 );
					if( nW > 0 && nH > 0 ) {
						PageW[p] = nW;
						PageH[p] = nH;
					}
				}
			}

			StringBuilder sb = new StringBuilder();
			sb.Append( "#################################################################\n" );
			sb.AppendFormat( "#  {0} (unpasm, from the mst)\n", sFont );
			sb.AppendFormat( "#  {0,3} LETTERS EXPORTED ON {1} TGA(S)\n", nLetters, nPages );
			sb.Append( "#################################################################\n\n" );
			sb.Append( "###################\n# USER DEFINED AREA\n###################\n\n" );
			sb.Append( "# TEXT STRING OF THE LETTERS CONTAINED IN THE ORIGINAL FONT FILE\n" );
			sb.AppendFormat( "TEXT \"{0}\" 0\n\n", new string( Chars ) );
			sb.Append( "# AMOUNT TO SPACE EACH LETTER\n" );
			sb.AppendFormat( _Inv, "COMMAND FONT_SET_LETTER_SPACING {0} 0\n\n", _FntFloat( fLetterSpacing ) );
			sb.Append( "# AMOUNT TO SPACE A WORD\n" );
			sb.AppendFormat( _Inv, "COMMAND FONT_SET_WORD_SPACING {0} 0\n\n", _FntFloat( fWordSpacing ) );
			sb.Append( "# AMOUNT TO SLANT A FONT WHEN ITALICIZED\n" );
			sb.AppendFormat( _Inv, "COMMAND FONT_SET_ITALIC_SLANT {0} 0\n\n", _FntFloat( fItalic ) );
			sb.Append( "###########################\n# FONTOMATIC GENERATED AREA\n#    DO NOT EDIT BELOW HERE\n###########################\n\n" );
			sb.AppendFormat( "COMMAND FONT_SET_NUM_TEXTURE_PAGES {0} 0\n\n", nPages );
			for( int p = 0; p < nPages; p++ ) {
				sb.AppendFormat( "LOAD \"{0}{1}\" {2} {3} {1}\n", sFont, p, PageW[p], PageH[p] );
			}
			sb.AppendFormat( "\nCOMMAND FONT_NUMBER_LETTERS {0} 0\n", nLetters );
			sb.AppendFormat( _Inv, "\nCOMMAND FONT_SET_SIZE {0} {1} 0\n", _FntFloat( fWidth ), _FntFloat( fHeight ) );
			sb.AppendFormat( _Inv, "\nCOMMAND FONT_SET_VERTICAL_RULER {0} 0\n\n", _FntFloat( fRuler ) );
			sb.Append( "# LETTER PLACEMENT DEFINITIONS\n" );
			sb.Append( "#   THE ORIGIN OF THE TEXTURE COORDINATES IS THE UPPER LEFT PIXEL\n" );
			sb.Append( "#   PARAMS:                    X   Y   X   Y   X   Y   X   Y WIDTH HEIGHT V_ALIGN TEX_PAGE ORIG_INDEX  ID\n" );
			for( int i = 0; i < nLetters; i++ ) {
				int n = nLettersAt + i * 52;
				int nPage = (int)Bin.U32( a, n );
				float fVert = Bin.F32( a, n + 4 );
				int nL = (int)Math.Round( Bin.F32( a, n + 12 ) * PageW[nPage] ), nT = (int)Math.Round( Bin.F32( a, n + 16 ) * PageH[nPage] );
				int nR = (int)Math.Round( Bin.F32( a, n + 20 ) * PageW[nPage] ), nB = (int)Math.Round( Bin.F32( a, n + 24 ) * PageH[nPage] );
				int nW = (int)Math.Round( Bin.F32( a, n + 28 ) ), nH = (int)Math.Round( Bin.F32( a, n + 32 ) );
				int nAlign = (int)Math.Round( fVert + nH );
				sb.AppendFormat( "COMMAND FONT_SET_LETTER_INFO {0,3} {1,3} {2,3} {3,3} {4,3} {5,3} {6,3} {7,3}   {8,3}    {9,3}     {10,3}      {11,3}        {12,3} {13,3}\n",
					nL, nB, nL, nT, nR, nT, nR, nB, nW, nH, nAlign, nPage, i, i );
			}
			byte[] aText = Encoding.Unicode.GetBytes( sb.ToString().Replace( "\n", "\r\n" ) );
			byte[] aFile = new byte[aText.Length + 2];
			aFile[0] = 0xFF;
			aFile[1] = 0xFE;
			Array.Copy( aText, 0, aFile, 2, aText.Length );
			return aFile;
		}

		// A font page's width (or height) from its letters: the power of two nearest the median of size in pixels over size in
		// UVs; 0 when no letter tells...
		static int _FntPageSize( byte[] a, int nLettersAt, int nLetters, int nPage, int nUV, int nPixels ) {
			List<double> Sizes = new List<double>();
			for( int i = 0; i < nLetters; i++ ) {
				int n = nLettersAt + i * 52;
				double fUV = Bin.F32( a, n + nUV + 8 ) - Bin.F32( a, n + nUV ), fPixels = Bin.F32( a, n + nPixels );
				if( Bin.U32( a, n ) == nPage && fUV > 0 && fPixels > 0 ) {
					Sizes.Add( fPixels / fUV );
				}
			}
			Sizes.Sort();
			return Sizes.Count == 0 ? 0 : 1 << (int)Math.Round( Math.Log( Sizes[Sizes.Count / 2], 2 ) );
		}

		static string _FntFloat( float f ) {
			return f == Math.Floor( f ) ? ((int)f).ToString( _Inv ) : f.ToString( "R", _Inv );
		}

		//==============================================================================
		// animdiff <retail mst> <rebuilt mst>: the animations and cameras two master files
		// hold, by what they are (bones, flags, length, key counts, and how far apart
		// their poses are at the keys of the first), not by their bytes...
		//==============================================================================

#if LMTOOLS
		// animbuild <mst> [<name> ...] [-v]: build each animation's source and compile it with
		// unpasm's port of pasm; how many come back as retail, field for field...
		static int _AnimBuild( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" );
			List<string> Names = asArgs.Skip( 2 ).Where( s => !s.StartsWith( "-" ) ).ToList();
			int nAnims = 0, nSame = 0, nBones = 0, nBonesSame = 0, nInexact = 0;
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry E in Master.Entries.Where( e => e.Ext == "mtx" ) ) {
					if( Names.Count > 0 && !Names.Any( n => string.Equals( n, E.Base, StringComparison.OrdinalIgnoreCase ) ) ) {
						continue;
					}
					XbAnim Retail = XbAnim.Read( Master.Read( E ) );
					PasmAnimOptions O = new PasmAnimOptions { CompressAnim = Retail.CompO, CompressTime = Retail.TimeBits != 32, Functional = asArgs.Contains( "-functional" ) };
					PasmAnim.BuildResult R = PasmAnim.Build( Retail, O );
					nAnims++;
					nBones += R.BonesSame + R.BonesDiffer;
					nBonesSame += R.BonesSame;
					nInexact += R.MatricesInexact;
					if( R.Difference == null ) {
						nSame++;
					} else if( bVerbose || Names.Count > 0 ) {
						Console.WriteLine( "{0}: {1} ({2} of {3} bones differ, {4} matrices off target)", E.Name, R.Difference, R.BonesDiffer, R.BonesSame + R.BonesDiffer, R.MatricesInexact );
					}
				}
			}
			Console.WriteLine( "mtx: {0} of {1} animations compile back to retail; bones {2} of {3}; {4} key matrices missed their target", nSame, nAnims, nBonesSame, nBones, nInexact );
			return 0;
		}

#endif
		//==============================================================================
		// mathcheck: this CPU's rcpss / rsqrtss against Intel's (IntelSse.cs, what retail's
		// pasm ran on), for every mantissa at four exponents (the results follow the mantissa,
		// and for rsqrtss whether the exponent is odd).  Where they are the same, pasm on this
		// PC makes of an animation or camera source what unpasm's port says with Intel's
		// tables; where they differ, sources have to be built for this CPU (as on the AMD)...
		//==============================================================================
#if LMTOOLS

		static unsafe int _MathCheck( string[] asArgs ) {
			long nTried = 0, nRcp = 0, nRsq = 0;
			string sFirst = null;
			for( uint e = 0x7E; e <= 0x81; e++ ) {
				for( uint m = 0; m < 0x800000; m++ ) {
					uint u = e << 23 | m;
					float f = *(float*)&u;
					float fA = PasmMath.NativeRcp( f ), fB = IntelSse.Rcp( f ), fC = PasmMath.NativeRsqrt( f ), fD = IntelSse.Rsqrt( f );
					nTried++;
					if( *(uint*)&fA != *(uint*)&fB ) {
						nRcp++;
						sFirst = sFirst ?? string.Format( "rcpss( {0:R} ): this CPU {1:R}, Intel {2:R}", f, fA, fB );
					}
					if( *(uint*)&fC != *(uint*)&fD ) {
						nRsq++;
						sFirst = sFirst ?? string.Format( "rsqrtss( {0:R} ): this CPU {1:R}, Intel {2:R}", f, fC, fD );
					}
				}
			}
			Console.WriteLine( "{0}", Environment.GetEnvironmentVariable( "PROCESSOR_IDENTIFIER" ) );
			Console.WriteLine( "{0} values tried: rcpss differs from Intel's table on {1}, rsqrtss on {2}{3}", nTried, nRcp, nRsq, sFirst != null ? "; the first: " + sFirst : "" );
			Console.WriteLine( nRcp + nRsq == 0 ? "this CPU's pasm does Intel's arithmetic, as retail's did" : "this CPU's pasm does not do Intel's arithmetic: build output for it (UNPASM_AMD)" );
			return 0;
		}
#endif

		//==============================================================================
		// animplay <retail mst> <rebuilt mst | folder of .mtx> [-amd] [-v]: how differently
		// the game would play each animation.  Each bone is posed every 1/30 s from its keys,
		// as fanim does (keys decoded n/K, scale and translation lerped, orientation slerped),
		// in both, and the worst rotation (degrees), translation and scale differences kept.
		// A folder's sources are compiled in unpasm's port of pasm (with this PC's own
		// rcpss/rsqrtss under -amd, as pasm here would)...
		//==============================================================================
#if LMTOOLS

		static int _AnimPlay( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" ), bAmd = asArgs.Contains( "-amd" );
			string sOther = asArgs[2];
			bool bFolder = Directory.Exists( sOther );
			Mst Other = bFolder ? null : new Mst( sOther );
			List<Tuple<string, double, double, double, string>> Rows = new List<Tuple<string, double, double, double, string>>();
			using( Mst Retail = new Mst( asArgs[1] ) ) {
				int nDetail = Array.IndexOf( asArgs, "-detail" );
				string sDetail = nDetail > 0 && nDetail + 1 < asArgs.Length ? asArgs[nDetail + 1].ToLowerInvariant() : null;
				_sPlayDetail = sDetail;
				int nBone = Array.IndexOf( asArgs, "-bone" );
				_sPlayBone = nBone > 0 && nBone + 1 < asArgs.Length ? asArgs[nBone + 1].ToLowerInvariant() : null;
				foreach( MstEntry E in Retail.Entries.Where( e => e.Ext == "mtx" && (sDetail == null || e.Base.ToLowerInvariant() == sDetail) ) ) {
					XbAnim A = XbAnim.Read( Retail.Read( E ) ), B = null;
					if( bFolder ) {
						string sSrc = Path.Combine( sOther, E.Name );
						if( !File.Exists( sSrc ) ) {
							continue;
						}
						string sAid = Path.Combine( sOther, E.Base + ".aid" );
						string sAidText = File.Exists( sAid ) ? File.ReadAllText( sAid ) : "";
						PasmAnimOptions O = new PasmAnimOptions { CompressAnim = !sAidText.Contains( "anim_compress=0" ), CompressTime = !sAidText.Contains( "time_compress=0" ) };
						System.Text.RegularExpressions.Match mT = System.Text.RegularExpressions.Regex.Match( sAidText, @"threshold=([0-9.]+)" );
						if( mT.Success ) {
							O.Threshold = Math.Max( 0.0f, Math.Min( 45.0f, float.Parse( mT.Groups[1].Value, _Inv ) ) );
						}
						bool bWas = PasmMath.Intel;
						PasmMath.Intel = !bAmd;
						string sErr;
						MtxFile Src = MtxFile.Read( File.ReadAllBytes( sSrc ) );
						foreach( MtxBone SB in Src.Bones.Where( sb => _sPlayBone != null && sb.Name.ToLowerInvariant() == _sPlayBone ) ) {
							Console.WriteLine( "  source frames of {0}:", SB.Name );
							foreach( MtxFrame SF in SB.Frames ) {
								float[] q = FQuat.Normalized( PasmMath.BuildQuatT( SF.M ) );
								Console.WriteLine( "    {0,7:F4} s ({1,5:F2} frames)  {2,8:F4} {3,8:F4} {4,8:F4} {5,8:F4}", SF.Secs, SF.Secs * 30.0f, q[0], q[1], q[2], q[3] );
							}
						}
						B = PasmAnim.Compile( Src, O, out sErr );
						PasmMath.Intel = bWas;
						if( B == null ) {
							Rows.Add( Tuple.Create( E.Name, 999.0, 999.0, 999.0, "doesn't compile: " + sErr ) );
							continue;
						}
					} else {
						MstEntry EB = Other.Find( E.Name );
						if( EB == null ) {
							continue;
						}
						B = XbAnim.Read( Other.Read( EB ) );
					}
					double fDeg, fDist, fScale;
					string sWorst;
					_Playback( A, B, out fDeg, out fDist, out fScale, out sWorst );
					Rows.Add( Tuple.Create( E.Name, fDeg, fDist, fScale, sWorst ) );
				}
			}
			if( Other != null ) {
				Other.Dispose();
			}
			double[] aLimits = { 0.01, 0.05, 0.1, 0.5, 1.0, 5.0 };
			Console.WriteLine( "{0} animations; worst rotation difference anywhere in each:", Rows.Count );
			double fLast = 0;
			foreach( double f in aLimits ) {
				Console.WriteLine( "  {0,5} - {1,4} deg: {2}", fLast, f, Rows.Count( r => r.Item2 >= fLast && r.Item2 < f ) );
				fLast = f;
			}
			Console.WriteLine( "  >= {0} deg: {1}", fLast, Rows.Count( r => r.Item2 >= fLast ) );
			Console.WriteLine( "worst translation difference: {0:F4} units; worst scale: {1:F5}", Rows.Max( r => r.Item2 < 999 ? r.Item3 : 0 ), Rows.Max( r => r.Item2 < 999 ? r.Item4 : 0 ) );
			foreach( var r in Rows.OrderByDescending( r => r.Item2 ).Take( bVerbose ? Rows.Count : 12 ) ) {
				Console.WriteLine( "  {0,-16} {1,8:F3} deg {2,8:F4} units {3,7:F5} scale  {4}", r.Item1, r.Item2, r.Item3, r.Item4, r.Item5 );
			}
			return 0;
		}
#endif

		static void _Playback( XbAnim A, XbAnim B, out double fWorstDeg, out double fWorstDist, out double fWorstScale, out string sWorst ) {
			fWorstDeg = fWorstDist = fWorstScale = 0;
			sWorst = "";
			if( A.Bones.Count != B.Bones.Count || A.TotalSecs != B.TotalSecs ) {
				fWorstDeg = 999;
				sWorst = string.Format( "{0}/{1} bones, {2}/{3} s", A.Bones.Count, B.Bones.Count, A.TotalSecs, B.TotalSecs );
				return;
			}
			int nFrames = (int)Math.Ceiling( A.TotalSecs * 30.0 );
			// Key times as the game has them: from the stored units, not the frame times...
			foreach( XbAnim X in new[] { A, B } ) {
				foreach( XbAnimBone Bone in X.Bones ) {
					foreach( AnimChannel C in new[] { Bone.S, Bone.T, Bone.O } ) {
						for( int k = 0; k < C.Unit.Length; k++ ) {
							C.Secs[k] = X.TimeBits == 8 ? C.Unit[k] * X.TotalSecs / 128.0f : X.TimeBits == 16 ? C.Unit[k] * X.TotalSecs / 32768.0f
								: BitConverter.ToSingle( BitConverter.GetBytes( C.Unit[k] ), 0 ) * X.TotalSecs;
						}
					}
				}
			}
			for( int i = 0; i < A.Bones.Count; i++ ) {
#if LMTOOLS
				if( _sPlayDetail != null && _sPlayBone != null && A.Bones[i].Name.ToLowerInvariant() == _sPlayBone ) {
					foreach( XbAnim X in new[] { A, B } ) {
						AnimChannel C = X.Bones[i].O;
						Console.WriteLine( "  {0} O keys of {1}:", X == A ? "retail" : "rebuilt", A.Bones[i].Name );
						for( int k = 0; k < C.Secs.Length; k++ ) {
							float[] q = FQuat.Normalized( C.Val[k] );
							Console.WriteLine( "    {0,7:F4} s ({1,5:F2} frames)  {2,8:F4} {3,8:F4} {4,8:F4} {5,8:F4}", C.Secs[k], C.Secs[k] * 30.0f, q[0], q[1], q[2], q[3] );
						}
					}
				}
#endif
				for( int f = 0; f <= nFrames; f++ ) {
					float t = Math.Min( A.TotalSecs, f / 30.0f );
					float[] qA = _Slerp( A.Bones[i].O.Secs, A.Bones[i].O.Val.Select( q => FQuat.Normalized( q ) ).ToArray(), t );
					float[] qB = _Slerp( B.Bones[i].O.Secs, B.Bones[i].O.Val.Select( q => FQuat.Normalized( q ) ).ToArray(), t );
					double fLenA = Math.Sqrt( PasmMath.Dot( qA, qA ) ), fLenB = Math.Sqrt( PasmMath.Dot( qB, qB ) );
					double fDeg = 2.0 * Math.Acos( Math.Min( 1.0, Math.Abs( PasmMath.Dot( qA, qB ) / (fLenA * fLenB) ) ) ) * 180.0 / Math.PI;
					float[] pA = _Lerp( A.Bones[i].T.Secs, A.Bones[i].T.Val, t ), pB = _Lerp( B.Bones[i].T.Secs, B.Bones[i].T.Val, t );
					double fDist = Math.Sqrt( Enumerable.Range( 0, 3 ).Sum( j => ((double)pA[j] - pB[j]) * ((double)pA[j] - pB[j]) ) );
					double fScale = Math.Abs( _Lerp( A.Bones[i].S.Secs, A.Bones[i].S.Val, t )[0] - (double)_Lerp( B.Bones[i].S.Secs, B.Bones[i].S.Val, t )[0] );
					if( fDeg > fWorstDeg ) {
						fWorstDeg = fDeg;
						sWorst = string.Format( "{0} at {1:F3} s", A.Bones[i].Name, t );
					}
#if LMTOOLS
					if( _sPlayDetail != null && (fDist > 0.01 || fDeg > 1.0) ) {
						Console.WriteLine( "    {0,-24} {1,6:F3} s {2,7:F3} deg {3,8:F4} units  A ({4:F3} {5:F3} {6:F3})  B ({7:F3} {8:F3} {9:F3})",
							A.Bones[i].Name, t, fDeg, fDist, pA[0], pA[1], pA[2], pB[0], pB[1], pB[2] );
					}
#endif
					fWorstDist = Math.Max( fWorstDist, fDist );
					fWorstScale = Math.Max( fWorstScale, fScale );
				}
			}
		}

		// animplay ... -detail <name>: every sampled frame over 1 deg or 0.01 units in that animation...
#if LMTOOLS
		static string _sPlayDetail, _sPlayBone;

		static int _AnimDiff( string[] asArgs ) {
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				int nAnims = 0, nSameShape = 0;
				long nKeysA = 0, nKeysB = 0;
				float fWorstDeg = 0, fWorstDist = 0;
				string sWorstDeg = "", sWorstDist = "";
				List<string> Problems = new List<string>();
				foreach( MstEntry EA in A.Entries.Where( e => e.Ext == "mtx" ) ) {
					MstEntry EB = B.Find( EA.Name );
					if( EB == null ) {
						continue;
					}
					XbAnim XA = XbAnim.Read( A.Read( EA ) ), XB = XbAnim.Read( B.Read( EB ) );
					nAnims++;
					bool bSame = XA.Flags == XB.Flags && XA.TotalSecs == XB.TotalSecs && XA.Bones.Count == XB.Bones.Count &&
						Enumerable.Range( 0, XA.Bones.Count ).All( i => XA.Bones[i].Name == XB.Bones[i].Name );
					if( !bSame ) {
						Problems.Add( string.Format( "{0}: flags 0x{1:X2}/0x{2:X2}, {3}/{4} s, {5}/{6} bones", EA.Name, XA.Flags, XB.Flags, XA.TotalSecs, XB.TotalSecs, XA.Bones.Count, XB.Bones.Count ) );
						continue;
					}
					nSameShape++;
					for( int i = 0; i < XA.Bones.Count; i++ ) {
						XbAnimBone BA = XA.Bones[i], BB = XB.Bones[i];
						nKeysA += BA.S.Unit.Length + BA.T.Unit.Length + BA.O.Unit.Length;
						nKeysB += BB.S.Unit.Length + BB.T.Unit.Length + BB.O.Unit.Length;
						for( int k = 0; k < BA.O.Secs.Length; k++ ) {
							float[] qA = FQuat.Normalized( BA.O.Val[k] ), qB = _Slerp( BB.O.Secs, BB.O.Val.Select( q => FQuat.Normalized( q ) ).ToArray(), BA.O.Secs[k] );
							float fDeg = (float)(2.0 * Math.Acos( Math.Min( 1.0, Math.Abs( FQuat.Dot( qA, qB ) ) ) ) * 180.0 / Math.PI);
							if( fDeg > fWorstDeg ) { fWorstDeg = fDeg; sWorstDeg = EA.Name + " " + BA.Name; }
						}
						for( int k = 0; k < BA.T.Secs.Length; k++ ) {
							float[] pA = BA.T.Val[k], pB = _Lerp( BB.T.Secs, BB.T.Val, BA.T.Secs[k] );
							float fD = (float)Math.Sqrt( (pA[0] - pB[0]) * (pA[0] - pB[0]) + (pA[1] - pB[1]) * (pA[1] - pB[1]) + (pA[2] - pB[2]) * (pA[2] - pB[2]) );
							if( fD > fWorstDist ) { fWorstDist = fD; sWorstDist = EA.Name + " " + BA.Name; }
						}
					}
				}
				Console.WriteLine( "mtx: {0} in both, {1} with the same flags, length and bones; keys {2} retail, {3} rebuilt", nAnims, nSameShape, nKeysA, nKeysB );
				Console.WriteLine( "     at the retail keys: orientation off by at most {0:F2} deg ({1}), position by {2:F4} ({3})", fWorstDeg, sWorstDeg, fWorstDist, sWorstDist );
				foreach( string s in Problems ) {
					Console.WriteLine( "     " + s );
				}

				foreach( MstEntry EA in A.Entries.Where( e => e.Ext == "cam" ) ) {
					MstEntry EB = B.Find( EA.Name );
					if( EB == null ) {
						continue;
					}
					byte[] a = A.Read( EA ), b = B.Read( EB );
					Console.WriteLine( "cam {0,-16} '{1}'/'{2}' {3:F3}/{4:F3} s, keys FOV {5}/{6} pos {7}/{8} orient {9}/{10}", EA.Name, Bin.Str( a, 0, 16 ), Bin.Str( b, 0, 16 ),
						Bin.F32( a, 16 ), Bin.F32( b, 16 ), Bin.U16( a, 26 ), Bin.U16( b, 26 ), Bin.U16( a, 28 ), Bin.U16( b, 28 ), Bin.U16( a, 30 ), Bin.U16( b, 30 ) );
				}
			}
			return 0;
		}
#endif

		//==============================================================================
		// Animations: a dump
		//==============================================================================

#if LMTOOLS
		static int _AnimInfo( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" );
			List<string> Names = asArgs.Skip( 2 ).Where( s => !s.StartsWith( "-" ) ).ToList();
			if( asArgs[1].EndsWith( ".mtx", StringComparison.OrdinalIgnoreCase ) ) {
				MtxFile Mtx = MtxFile.Read( File.ReadAllBytes( asArgs[1] ) );
				Console.WriteLine( "{0}: {1} bones", asArgs[1], Mtx.Bones.Count );
				foreach( MtxBone Bone in Mtx.Bones ) {
					Console.WriteLine( "  {0,-32} {1,5} frames, {2:R} .. {3:R} s", Bone.Name, Bone.Frames.Count,
						Bone.Frames.Count > 0 ? Bone.Frames[0].Secs : 0, Bone.Frames.Count > 0 ? Bone.Frames[Bone.Frames.Count - 1].Secs : 0 );
					if( bVerbose ) {
						foreach( MtxFrame F in Bone.Frames ) {
							Console.WriteLine( "      {0,9:R}  {1}", F.Secs, string.Join( " ", F.M.Select( f => f.ToString( "F5", _Inv ) ) ) );
						}
					}
				}
				return 0;
			}
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "mtx" ) ) {
					if( Names.Count > 0 && !Names.Any( n => string.Equals( n, Entry.Base, StringComparison.OrdinalIgnoreCase ) ) ) {
						continue;
					}
					XbAnim Anim = XbAnim.Read( Master.Read( Entry ) );
					Console.WriteLine( "{0}: {1:R} s, flags 0x{2:X2} (time {3}-bit{4}{5}), {6} bones", Entry.Name, Anim.TotalSecs, Anim.Flags, Anim.TimeBits,
						Anim.CompT ? ", fixed T" : "", Anim.CompO ? ", fixed O" : "", Anim.Bones.Count );
					foreach( XbAnimBone Bone in Anim.Bones ) {
						Console.WriteLine( "  {0,-32} S {1,4}  T {2,4}  O {3,4}", Bone.Name, Bone.S.Unit.Length, Bone.T.Unit.Length, Bone.O.Unit.Length );
						if( bVerbose ) {
							foreach( var C in new[] { Tuple.Create( "S", Bone.S ), Tuple.Create( "T", Bone.T ), Tuple.Create( "O", Bone.O ) } ) {
								for( int k = 0; k < C.Item2.Unit.Length; k++ ) {
									Console.WriteLine( "      {0} {1,6} {2,9:F5}  {3}", C.Item1, C.Item2.Unit[k], C.Item2.Secs[k], string.Join( " ", C.Item2.Val[k].Select( f => f.ToString( "F5", _Inv ) ) ) );
								}
							}
						}
					}
				}
			}
			return 0;
		}
#endif
	}

	//==================================================================================
	// Xbox ADPCM (IMA, 36-byte blocks a channel: a 4-byte header, then 8 groups of 4
	// bytes per channel), as App/ma/3ds/tools/audioconv.ps1 decodes it
	//==================================================================================

	static class XboxAdpcm {
		static readonly int[] _Steps = {
			7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118,
			130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060,
			1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484,
			7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767 };
		static readonly int[] _Index = { -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8 };

		public static short[][] Decode( byte[] data, int offset, int bytes, int channels, int blockAlign, int samplesPerBlock ) {
			int blocks = bytes / blockAlign, groups = (blockAlign / channels - 4) / 4;
			short[][] pcm = new short[channels][];
			for( int c = 0; c < channels; c++ ) {
				pcm[c] = new short[blocks * samplesPerBlock];
			}
			for( int b = 0; b < blocks; b++ ) {
				int block = offset + b * blockAlign;
				for( int c = 0; c < channels; c++ ) {
					int sample = (short)(data[block + c * 4] | (data[block + c * 4 + 1] << 8));
					int index = Math.Min( (int)data[block + c * 4 + 2], 88 );
					int outAt = b * samplesPerBlock, n = 1;
					pcm[c][outAt] = (short)sample;
					for( int g = 0; g < groups && n < samplesPerBlock; g++ ) {
						int group = block + 4 * channels + (g * channels + c) * 4;
						for( int by = 0; by < 4; by++ ) {
							for( int nib = 0; nib < 2 && n < samplesPerBlock; nib++ ) {
								int code = (data[group + by] >> (nib * 4)) & 0xf;
								int step = _Steps[index], diff = step >> 3;
								if( (code & 1) != 0 ) diff += step >> 2;
								if( (code & 2) != 0 ) diff += step >> 1;
								if( (code & 4) != 0 ) diff += step;
								sample += (code & 8) != 0 ? -diff : diff;
								if( sample < -32768 ) sample = -32768; else if( sample > 32767 ) sample = 32767;
								index += _Index[code];
								if( index < 0 ) index = 0; else if( index > 88 ) index = 88;
								pcm[c][outAt + n++] = (short)sample;
							}
						}
					}
				}
			}
			return pcm;
		}
	}

	static class Wav {
		// A 16-bit PCM .wav (RIFF, fmt, data)...
		public static byte[] Write( short[][] Pcm, int nSamples, int nRate ) {
			int nChannels = Pcm.Length;
			int nData = nSamples * nChannels * 2;
			BinWriter W = new BinWriter();
			W.Bytes( Encoding.ASCII.GetBytes( "RIFF" ) );
			W.U32( (uint)(36 + nData) );
			W.Bytes( Encoding.ASCII.GetBytes( "WAVEfmt " ) );
			W.U32( 16 );
			W.U16( 1 );
			W.U16( nChannels );
			W.U32( (uint)nRate );
			W.U32( (uint)(nRate * nChannels * 2) );
			W.U16( nChannels * 2 );
			W.U16( 16 );
			W.Bytes( Encoding.ASCII.GetBytes( "data" ) );
			W.U32( (uint)nData );
			for( int i = 0; i < nSamples; i++ ) {
				for( int c = 0; c < nChannels; c++ ) {
					W.U16( Pcm[c][i] );
				}
			}
			return W.ToArray();
		}
	}
}
