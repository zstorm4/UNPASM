//////////////////////////////////////////////////////////////////////////////////////
// Assets.cs - unpasm's commands for the master file's other assets, each written back
// as the Max exporter or the developers' tool that made it wrote it, for pasm to compile:
//
//   .mtx  animations      the Max exporter's matrices every 1/30 s (Anim.cs)
//   .cam  camera paths    the Max exporter's CamInfo_t + CamFrame_t[] (cam_file_def.h),
//                         rotations chosen so this PC's pasm keeps retail's keys (Cam.cs)
//   .csv  game tables     text (Unicode only when a wide string needs it)
//   .fpr  particles       pasm copies them as they are, so the bytes are the source
//   .rdx  raw data        likewise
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
// 11/04/26 3DS port    Created.
// 12/11/26 unpasm      anims: the biggest animations first, one at a time to each core (no long one left to
//                      run alone at the end).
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

		public static readonly string[] TYPES = { "mtx", "cam", "csv", "fpr", "rdx", "wvb", "sfb", "gt", "fnt", "sma" };
		static readonly List<string> _ScriptReport = new List<string>();
		static SmallDecls _SmaDecls;
		static readonly Encoding _Latin1 = Encoding.GetEncoding( 28591 );	// One byte a character, as the compiler reads them

		// The step's animation kind (--anims): "auto" by the CPU check, "exact", "functional"...
		static string _sAnims = "auto";

		// asTypes of TYPES from the master into the output folder...
		public static int Run( string sMst, string sOut, string[] asTypes, string sAnims ) {
			_sAnims = sAnims;
			return _Assets( sMst, sOut, asTypes );
		}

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

		static int _Assets( string sMst, string sOutRoot, string[] asTypes ) {
			HashSet<string> Types = new HashSet<string>( asTypes );
			_sOutRoot = sOutRoot;
			int nFailedAll = 0;
			List<string> Counts = new List<string>();
			Console.WriteLine( "unpasm: assets to {0}, {1}", sOutRoot, OutLayout.Describe() );
			using( Mst Master = new Mst( sMst ) ) {
				foreach( string sType in TYPES ) {
					if( !Types.Contains( sType ) ) {
						continue;
					}
					string sOut = Path.Combine( sOutRoot, sType.ToUpperInvariant() );		// (the type's reports, and its files without a layout)
					Directory.CreateDirectory( sOut );
					int nDone = 0, nFailed = 0;
					List<MstEntry> Entries = Master.Entries.Where( e => e.Ext == sType ).ToList();
					if( sType == "mtx" ) {
						// Animations take minutes each to build: read them in turn (the master file is
						// one stream), build them on every core.  pasm's math is set once here, as
						// PasmAnim.Build() would set it (it saves and restores the switch)...
						List<Tuple<MstEntry, byte[]>> Read = Entries.Select( e => Tuple.Create( e, Master.Read( e ) ) ).ToList();
						bool bWasIntel = PasmMath.Intel;
						PasmMath.Intel = false;
						_bMtxIntelCpu = PasmMath.NativeIsIntel();
						Console.WriteLine( "unpasm: mtx  this CPU's rcpss / rsqrtss are {0}", _bMtxIntelCpu ? "Intel's (retail's): exact sources where they come back as retail" : "not Intel's: functional sources for this CPU" );
						try {
							// (the biggest first, one at a time to each core as it comes free: a long one started last ran
							// alone for a quarter of an hour; 12/11)...
							System.Threading.Tasks.Parallel.ForEach( System.Collections.Concurrent.Partitioner.Create( Read.OrderByDescending( r => r.Item2.Length )
									.ThenBy( r => r.Item1.Name, StringComparer.OrdinalIgnoreCase ).ToList(), System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering ), R => {
								try {
									_Write( Master, R.Item1, R.Item2, sOut );
									Program.Progress( "{0} of {1} animations", System.Threading.Interlocked.Increment( ref nDone ), Read.Count );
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
					} else {
						// The include library goes beside the scripts, in every folder the layout puts one: pasm compiles each in
						// its own folder (ConvertSmaFiles.cpp chdir()s there), and they include "small_include\<file>"...
						foreach( string sIncDir in sType != "sma" ? new string[0] : Entries.Select( e => Path.Combine( sOutRoot, OutLayout.Folder( e.Name, "SMA" ) ) ).Distinct( StringComparer.OrdinalIgnoreCase ).ToArray() ) {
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
								Program.Progress( "{0}: {1} of {2}", sType, nDone, Entries.Count );
							} catch( Exception e ) {
								Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
								nFailed++;
							}
						}
					}
					Console.WriteLine( "unpasm: {0,-4} {1,4} written to {2}{3}", sType, nDone, sOut, nFailed > 0 ? string.Format( ", {0} failed", nFailed ) : "" );
					nFailedAll += nFailed;
					Counts.Add( nDone + " " + sType );
					if( sType == "mtx" && AnimReport.Count > 0 ) {
						int nSame = AnimReport.Count( s => s.EndsWith( "same as retail" ) );
						AnimReport.Insert( 0, string.Format( "{0} of {1} sources compile back to retail in unpasm's port of pasm (Intel rcpss/rsqrtss)\r\n", nSame, AnimReport.Count ) );
						File.WriteAllLines( Path.Combine( sOut, "_anims.txt" ), AnimReport );
						Console.WriteLine( "unpasm: mtx  " + AnimReport[0].Trim() );
						Counts.Add( nSame + " of them retail's own keys in unpasm's port of pasm" );
						AnimReport.Clear();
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
			Program.Summary = string.Join( ", ", Counts ) + (nFailedAll > 0 ? ", " + nFailedAll + " failed" : "");
			return nFailedAll > 0 ? 2 : 0;
		}

		static bool _bMtxIntelCpu;					// assets mtx: this CPU runs rcpss / rsqrtss as Intel's did (PasmMath.NativeIsIntel())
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
				// Built against pasm's compressor (PasmAnim.cs) to play like retail whatever CPU pasm
				// runs on: frames at retail's key times, the rest on retail's path, and threshold=0 in
				// the .aid so pasm keeps every frame whose orientation steps change...
				// --anims exact: the other kind of source, made so that a pasm doing Intel's arithmetic stores retail's own
				// keys, at pasm's own threshold; _anims.txt says which come back whole in the port...
				// --anims auto: on a CPU that does Intel's arithmetic itself (_bMtxIntelCpu) the exact kind is tried first and
				// kept when the port brings it back as retail, key for key, or playing within _MTX_EXACT_ENOUGH degrees; else
				// whichever of the two plays closer to retail in the port.  --anims functional: only the first kind...
				bool bExactOnly = _sAnims == "exact";
				bool bTryExact = bExactOnly || (_bMtxIntelCpu && _sAnims != "functional");
				if( bExactOnly ) {
					PasmMath.Intel = true;
				}
				PasmAnim.BuildResult Built = null, Exact = null;
				bool bExact = false;
				string sKind = "";
				double fDeg, fDist, fScale, fExactDeg = 999, fExactDist = 999;
				string sWorst;
				if( bTryExact ) {
					Exact = PasmAnim.Build( Anim, new PasmAnimOptions { CompressAnim = Anim.CompO, CompressTime = Anim.TimeBits != 32, Functional = false } );
					if( Exact.Rebuilt != null ) {
						_Playback( Anim, Exact.Rebuilt, out fExactDeg, out fExactDist, out fScale, out sWorst );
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
				string sAid = AnimDecompile.AidText( Anim ) + (Anim.CompO && !bExact ? "threshold=0\r\n" : "");
				string sAidFile = Path.Combine( sOut, Entry.Base + ".aid" );
				if( sAid.Length > 0 ) {
					File.WriteAllText( sAidFile, sAid );
				} else if( File.Exists( sAidFile ) ) {
					File.Delete( sAidFile );		// (an exact source compiles at pasm's own settings: none left from a run before)
				}
				break;
			}
			case "cam":
				File.WriteAllBytes( sPath, _Cam( a ) );
				// Every channel keyed at every time only comes from anim_compress=0 (ConvertCamFiles.cpp)...
				int nTimes = Bin.U16( a, 32 );
				if( nTimes > 2 && Bin.U16( a, 26 ) == nTimes && Bin.U16( a, 28 ) == nTimes && Bin.U16( a, 30 ) == nTimes ) {
					File.WriteAllText( Path.Combine( sOut, Entry.Base + ".aid" ), "anim_compress=0\r\n" );
				}
				break;
			case "csv":	File.WriteAllBytes( sPath, _Csv( a ) ); break;
			case "fpr":
			case "rdx":	File.WriteAllBytes( sPath, a ); break;
			case "wvb":	File.WriteAllBytes( sPath, _Wvb( a ) ); break;
			case "sfb":	File.WriteAllBytes( sPath, _Sfb( a, Entry.Name ) ); break;
			case "gt":	File.WriteAllText( sPath, _Gt( a ), Encoding.ASCII ); break;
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

		static byte[] _Cam( byte[] a ) {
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
			PasmMath.Intel = false;			// (this PC's own rcpss / rsqrtss: the camera is steered for the pasm that runs here)
			try {
				PasmCam.SteerOrientation( Frames, CamAnim.Read( a ), bCompress );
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
		// .gt: CAIGraph's binary (48-byte CAIGraph, 128-byte GraphVert slots, 8-byte
		// CGraphPoi slots, hazard name pointers and names) back to MAI's text, written
		// as CAIGraph::SaveToAsciiFile() lays it out.
		//==============================================================================

		const int _GT_HEADER = 48, _GT_VERT = 128, _GT_EDGE = 20;

		static string _GtFloat( float f ) {
			string s = ((double)f).ToString( "F6", _Inv );
			return (float)double.Parse( s, _Inv ) == f ? s : f.ToString( "R", _Inv );
		}

		static string _Gt( byte[] a ) {
			int nVerts = Bin.U16( a, 0 ), nPoi = Bin.U16( a, 2 ), nHaz = Bin.U16( a, 8 );
			int nPoiBytes = _GtPoiSize( a, nVerts, nPoi, nHaz );
			StringBuilder sb = new StringBuilder();
			string sIn1 = "    ", sIn2 = "        ";
			for( int v = 0; v < nVerts; v++ ) {
				int n = _GT_HEADER + v * _GT_VERT;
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
			int nAt = _GT_HEADER + nVerts * _GT_VERT;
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

		// CGraphPoi is 8 bytes of data in a class declared 16-byte aligned: which it was in
		// the file shows in the size...
		static int _GtPoiSize( byte[] a, int nVerts, int nPoi, int nHaz ) {
			if( nPoi == 0 ) {
				return 8;
			}
			foreach( int nSize in new[] { 16, 8 } ) {
				int nAt = _GT_HEADER + nVerts * _GT_VERT + nPoi * nSize + nHaz * 4;
				bool bReadable = true;
				for( int h = 0; h < nHaz && nAt < a.Length; h++ ) {
					string s = Bin.Str( a, nAt, 64 );
					bReadable &= s.Length > 0 && s.All( c => c > ' ' && c < 127 );
					nAt += s.Length + 1;
				}
				if( bReadable && nAt == a.Length ) {
					return nSize;
				}
			}
			throw new InvalidDataException( "can't tell the POI size" );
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
					throw new InvalidDataException( "no page " + sFont + p + ".tga" );
				}
				XbTex Tex = XbTex.Decode( Master.Read( Page ) );
				PageW[p] = Tex.Width;
				PageH[p] = Tex.Height;
			}

			StringBuilder sb = new StringBuilder();
			sb.Append( "#################################################################\n" );
			sb.AppendFormat( "#  {0} (unpasm, from the master file)\n", sFont );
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

		static string _FntFloat( float f ) {
			return f == Math.Floor( f ) ? ((int)f).ToString( _Inv ) : f.ToString( "R", _Inv );
		}

		//==============================================================================
		// animdiff <retail mst> <rebuilt mst>: the animations and cameras two master files
		// hold, by what they are (bones, flags, length, key counts, and how far apart
		// their poses are at the keys of the first), not by their bytes...
		//==============================================================================

		//==============================================================================
		// mathcheck: this CPU's rcpss / rsqrtss against Intel's (IntelSse.cs, what retail's
		// pasm ran on), for every mantissa at four exponents (the results follow the mantissa,
		// and for rsqrtss whether the exponent is odd).  Where they are the same, pasm on this
		// PC makes of an animation or camera source what unpasm's port says with Intel's
		// tables; where they differ, sources have to be built for this CPU (as on the AMD)...
		//==============================================================================

		//==============================================================================
		// animplay <retail mst> <rebuilt mst | folder of .mtx> [-amd] [-v]: how differently
		// the game would play each animation.  Each bone is posed every 1/30 s from its keys,
		// as fanim does (keys decoded n/K, scale and translation lerped, orientation slerped),
		// in both, and the worst rotation (degrees), translation and scale differences kept.
		// A folder's sources are compiled in unpasm's port of pasm (with this PC's own
		// rcpss/rsqrtss under -amd, as pasm here would)...
		//==============================================================================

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
					fWorstDist = Math.Max( fWorstDist, fDist );
					fWorstScale = Math.Max( fWorstScale, fScale );
				}
			}
		}

		// animplay ... -detail <name>: every sampled frame over 1 deg or 0.01 units in that animation...

		//==============================================================================
		// Animations: a dump
		//==============================================================================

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
