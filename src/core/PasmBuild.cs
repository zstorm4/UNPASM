//////////////////////////////////////////////////////////////////////////////////////
// PasmBuild.cs - "unpasm build": drives the user's own pasm so that unpasm's output becomes the whole master, by the steps in
//   README.md ("Compiling the whole mst"): everything, the second compile of some worlds, the older mesh's bake, the rest.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// pasm has no command line, but it takes a request from the studio's Ape App Launcher (InterProcessData.h): a window with
// pasm's property gets WM_USER + 301, and does what its Local Rescan & Compile button does (pasmDlg.cpp 2947,
// OnExternalAppRequestingRescanAndCompile).  When it is done it posts WM_USER + 302 to every top-level window with the
// launcher's property, and minimizes itself.  _Pasm below is such a launcher.
//
// Nothing of pasm's is changed or kept here: its settings are only read (pasm.ini and its config file, Settings.cpp and
// ConfigFile.cpp), and where one is not as the README asks, the command says so and stops before it does anything.
// The property names and the settings file's name are read from the exe, so that a copy with other names works too.
//
// While pasm works nothing here opens the output folder: only pasm's process and windows are looked at.  After each step
// pasm is closed, and what it baked (the times of VIS\*.vis) and compiled (the times in the master's directory) is checked.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/30/26 Claude      Created.
// 12/30/26 Claude      pasm's local folder may be another than unpasm's output folder: the output is copied into it first, and
//                      only into one that holds no files (the user moves theirs out).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Unpasm {

	static class PasmBuild {
		const string WORK_SUFFIX = "_build";			// (beside pasm's local folder: the log, pasm's own messages, the shipped mesh while the older one is in)
		const string MASTER_NAME = "mettlearms";
		static readonly string[] FROM = { "everything", "second", "bakeonly" };

		// What ends the run, in words for the user...
		class _Stop : Exception { public _Stop( string s ) : base( s ) { } }

		static StreamWriter _Log;
		static volatile bool _bInterrupted;

		static void _Say( string sFormat, params object[] aoArgs ) {
			string s = aoArgs.Length > 0 ? string.Format( sFormat, aoArgs ) : sFormat;
			_Line( "" );
			Console.WriteLine( s );
			_Note( s );
		}

		// The log alone...
		static void _Note( string s ) {
			if( _Log != null ) {
				_Log.WriteLine( "{0:MM/dd HH:mm:ss}  {1}", DateTime.Now, s );
				_Log.Flush();
			}
		}

		// The one console line that shows what pasm is on...
		static int _nLineWidth;
		static void _Line( string s ) {
			if( Console.IsOutputRedirected || (s == "" && _nLineWidth == 0) ) {
				return;
			}
			if( s.Length > 78 ) {
				s = s.Substring( 0, 78 );
			}
			Console.Write( "\r" + s.PadRight( _nLineWidth ) + "\r" );
			_nLineWidth = s.Length;
		}

		static string _Time( TimeSpan t ) {
			return string.Format( "{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds );
		}

		public static void Usage() {
			Console.WriteLine( "unpasm build --pasm <pasm.exe> [--out <unpasm's output folder>] [--from <step>] [--check] [--yes]" );
			Console.WriteLine();
			Console.WriteLine( "  Has your own pasm compile unpasm's output into the whole mst (about 3.5 hours): everything, then the second" );
			Console.WriteLine( "  compile of the worlds in " + SecondCompile.FILE + ", then the bake with the older mesh in <output folder>" + StandIn.BAKE_ONLY_SUFFIX + "." );
			Console.WriteLine( "  pasm must be closed, set up as the README's \"pasm's settings\" says, and its master folder empty. Settings that are" );
			Console.WriteLine( "  not so are listed and nothing is started; unpasm never changes them." );
			Console.WriteLine();
			Console.WriteLine( "  --pasm <file>      the 2003 pasm.exe." );
			Console.WriteLine( "  --out <folder>     unpasm's output folder; by default pasm's local folder. If it is another folder, unpasm copies it" );
			Console.WriteLine( "                     into pasm's local folder first, which must then hold no files." );
			Console.WriteLine( "  --from <step>      goes on with the mst that is there, after a run that stopped: second (the second compile) or" );
			Console.WriteLine( "                     bakeonly (the older mesh's bake). Default: everything." );
			Console.WriteLine( "  --check            only checks pasm's settings and the folders, and says what would be done." );
			Console.WriteLine( "  --yes              does not ask before it empties LightMaps\\ and VIS\\ of an earlier bake." );
			Console.WriteLine();
			Console.WriteLine( "  Leave pasm's local folder alone while pasm works. The log is in <pasm's local folder>" + WORK_SUFFIX + "." );
		}

		// 0: the master is made; 1: nothing was started (usage, settings); 2: stopped on the way...
		public static int Run( string[] asArgs ) {
			string sExe = null, sOut = null, sFrom = FROM[0];
			bool bYes = false, bCheck = false;
			for( int i = 1; i < asArgs.Length; i++ ) {
				string s = asArgs[i];
				bool bValue = i + 1 < asArgs.Length;
				if( s == "--pasm" && bValue ) {
					sExe = asArgs[++i];
				} else if( s == "--out" && bValue ) {
					sOut = asArgs[++i];
				} else if( s == "--from" && bValue ) {
					sFrom = asArgs[++i].ToLowerInvariant();
				} else if( s == "--yes" ) {
					bYes = true;
				} else if( s == "--check" ) {
					bCheck = true;
				} else {
					Usage();
					if( s == "--help" || s == "-h" || s == "/?" ) {
						return 0;
					}
					Console.WriteLine();
					Console.WriteLine( "unpasm build: {0} {1}", s, s == "--pasm" || s == "--out" || s == "--from" ? "needs a value" : "is not an option" );
					return 1;
				}
			}
			if( sExe == null || !FROM.Contains( sFrom ) ) {
				Usage();
				return 1;
			}
			bool bStarted = false;
			Console.CancelKeyPress += ( o, e ) => { e.Cancel = true; _bInterrupted = true; };
			try {
				_Setup Setup = _Setup.Read( Path.GetFullPath( sExe ), sOut == null ? null : Path.GetFullPath( sOut ) );
				bool bCopy = Setup.Copy && sFrom == FROM[0];
				_Plan Plan = _Plan.Read( bCopy ? Setup.InSource() : Setup, sFrom );
				Plan.Describe( Setup, sFrom );
				if( bCopy && !_LocalEmpty( Setup, bCheck ) ) {
					Console.WriteLine( "Stopped; nothing copied, nothing started." );
					return 1;
				}
				if( bCheck ) {
					Console.WriteLine( "Checked only (--check): nothing was started." );
					return 0;
				}
				if( bCopy ) {
					_CopyIn( Setup );
					_Plan Copied = _Plan.Read( Setup, sFrom );
					Copied.StepsFrom( Plan );
					Plan = Copied;
				}
				if( sFrom == FROM[0] && !_EmptyBakes( Setup, bYes ) ) {
					Console.WriteLine( "Stopped; nothing deleted, nothing started." );
					return 1;
				}
				bStarted = true;
				Directory.CreateDirectory( Setup.Work );
				_Log = new StreamWriter( Path.Combine( Setup.Work, "build_log.txt" ), sFrom != FROM[0] );
				_Note( string.Format( "unpasm build: pasm {0}, output folder {1}, mst {2}, from {3}", Setup.Exe, Setup.Out, Setup.Master, sFrom ) );
				SetThreadExecutionState( ES_CONTINUOUS | ES_SYSTEM_REQUIRED );		// (the PC does not go to sleep while this runs)
				return Plan.Run( Setup, sFrom );
			} catch( _Stop e ) {
				_Say( "" );
				_Say( "STOPPED: " + e.Message );
				return bStarted ? 2 : 1;
			} finally {
				SetThreadExecutionState( ES_CONTINUOUS );
				if( _Log != null ) {
					_Log.Dispose();
					_Log = null;
				}
			}
		}

		[DllImport( "kernel32.dll" )] static extern uint SetThreadExecutionState( uint n );

		// True when pasm's local folder holds no files (empty folders are fine).  Files of the user's are never moved or
		// deleted here: the user is asked to back them up and move them out, and the folder is looked at again...
		static bool _LocalEmpty( _Setup Setup, bool bCheck ) {
			for( ;; ) {
				List<string> Files = Directory.Exists( Setup.Out ) ? Directory.EnumerateFiles( Setup.Out, "*", SearchOption.AllDirectories ).ToList() : new List<string>();
				if( Files.Count == 0 ) {
					Console.WriteLine( "unpasm's output is copied into pasm's local folder {0} first ({1}).", Setup.Out, Directory.Exists( Setup.Out ) ? "it holds no files" : "made new" );
					return true;
				}
				Console.WriteLine( "pasm's local folder {0} holds {1} files ({2}).", Setup.Out, Files.Count, string.Join( ", ", Files.GroupBy( f => Path.GetExtension( f ).ToLowerInvariant() )
					.OrderByDescending( g => g.Count() ).Take( 6 ).Select( g => g.Count() + " " + (g.Key == "" ? "without a type" : g.Key) ) ) );
				Console.WriteLine( "unpasm copies its output there and deletes nothing of yours: back those files up and move them out of that folder first." );
				if( bCheck || Console.IsInputRedirected ) {
					return false;
				}
				Console.Write( "Press Enter when the folder holds no files, or type q to stop: " );
				string s = Console.ReadLine();
				if( s == null || s.Trim().StartsWith( "q", StringComparison.OrdinalIgnoreCase ) ) {
					return false;
				}
			}
		}

		// unpasm's output into pasm's local folder, every file with its own time (pasm compiles by the times)...
		static void _CopyIn( _Setup Setup ) {
			List<string> Files = Directory.EnumerateFiles( Setup.Source, "*", SearchOption.AllDirectories ).ToList();
			Console.WriteLine( "Copying {0} files ({1:0} MB) from {2} into {3}...", Files.Count, Files.Sum( f => new FileInfo( f ).Length ) / 1048576.0, Setup.Source, Setup.Out );
			Directory.CreateDirectory( Setup.Out );
			foreach( string d in Directory.EnumerateDirectories( Setup.Source, "*", SearchOption.AllDirectories ) ) {
				Directory.CreateDirectory( Path.Combine( Setup.Out, d.Substring( Setup.Source.Length + 1 ) ) );
			}
			foreach( string f in Files ) {
				string sTo = Path.Combine( Setup.Out, f.Substring( Setup.Source.Length + 1 ) );
				File.Copy( f, sTo, false );
				File.SetLastWriteTimeUtc( sTo, File.GetLastWriteTimeUtc( f ) );
			}
			Console.WriteLine( "Copied." );
		}
		const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 1;

		// Empties LightMaps and VIS, having said what is in them; false when the user would rather not...
		static bool _EmptyBakes( _Setup Setup, bool bYes ) {
			string[] Folders = { Path.Combine( Setup.Out, "LightMaps" ), Path.Combine( Setup.Out, "VIS" ) };
			bool bAny = false;
			foreach( string sDir in Folders.Where( Directory.Exists ) ) {
				List<string> Files = Directory.EnumerateFiles( sDir, "*", SearchOption.AllDirectories ).ToList();
				if( Files.Count > 0 || Directory.EnumerateDirectories( sDir ).Any() ) {
					Console.WriteLine( "{0} holds an earlier bake: {1}", sDir, Files.Count == 0 ? "empty folders" : string.Join( ", ", Files.GroupBy( f => Path.GetExtension( f ).ToLowerInvariant() )
						.OrderByDescending( g => g.Count() ).Select( g => g.Count() + " " + g.Key ) ) );
					bAny = true;
				}
			}
			if( bAny ) {
				Console.WriteLine( "A whole mst needs both folders empty. Everything in them is deleted, for good." );
				if( !bYes ) {
					if( Console.IsInputRedirected ) {
						Console.WriteLine( "(add --yes to agree to that)" );
						return false;
					}
					Console.Write( "Go on? (y/n): " );
					string s = Console.ReadLine();
					if( s == null || !s.Trim().StartsWith( "y", StringComparison.OrdinalIgnoreCase ) ) {
						return false;
					}
				}
			}
			foreach( string sDir in Folders ) {
				if( Directory.Exists( sDir ) ) {
					foreach( string s in Directory.GetFiles( sDir ) ) File.Delete( s );
					foreach( string s in Directory.GetDirectories( sDir ) ) Directory.Delete( s, true );
				} else {
					Directory.CreateDirectory( sDir );
				}
			}
			return true;
		}

		//////////////////////////////////////////////////////////////////////////////////
		// pasm and its settings, as they are now...
		class _Setup {
			public string Exe, Out, Master, LogFile, Work, BakeOnly;
			public string Source;					// (unpasm's output folder; Out is pasm's local folder, the one pasm compiles)
			public bool Copy;						// (they differ: the output is copied into Out first)

			// The same, with the output folder as the one to read the plan from (before the copy)...
			public _Setup InSource() {
				_Setup S = (_Setup)MemberwiseClone();
				S.Out = Source;
				return S;
			}
			public string Kept { get { return Path.Combine( Work, Path.GetFileName( Master ) ); } }		// (the master as it was before the step that runs)
			public string PropPasm, PropLauncher;
			public HashSet<string> Ignored;			// (file types pasm's scan skips)

			static string _Norm( string s ) {
				return Path.GetFullPath( s ).TrimEnd( '\\', '/' );
			}
			static bool _Same( string a, string b ) {
				return string.Equals( _Norm( a ), _Norm( b ), StringComparison.OrdinalIgnoreCase );
			}
			static bool _Inside( string s, string sDir ) {
				return (_Norm( s ) + "\\").StartsWith( _Norm( sDir ) + "\\", StringComparison.OrdinalIgnoreCase );
			}

			// The text from sStart to the terminator, in the exe...
			static string _InExe( string sBytes, string sStart ) {
				int n = sBytes.IndexOf( sStart, StringComparison.Ordinal );
				return n < 0 ? null : sBytes.Substring( n, sBytes.IndexOf( '\0', n ) - n );
			}

			public static _Setup Read( string sExe, string sOut ) {
				_Setup S = new _Setup { Exe = sExe };
				if( !File.Exists( sExe ) ) {
					throw new _Stop( "no file " + sExe );
				}
				byte[] a = File.ReadAllBytes( sExe );
				string sBytes = Encoding.GetEncoding( 28591 ).GetString( a );
				S.PropPasm = _InExe( sBytes, "8AD1D504-9117-457e-A01A-4B0767CD0265 " );
				S.PropLauncher = _InExe( sBytes, "D11761D2-DD3B-422a-A123-019B86995B97 " );
				Match mIni = Regex.Match( sBytes, "\0(pas[^\0\\\\/:]{1,8}\\.ini)\0" );
				if( S.PropPasm == null || S.PropLauncher == null || !mIni.Success ) {
					throw new _Stop( sExe + " is not pasm (or not one that takes the App Launcher's requests)" );
				}
				// (the linker's date, in the PE header: pasm3.exe, built later, lays out some lightmap charts wrongly)
				DateTime tBuilt = new DateTime( 1970, 1, 1 ).AddSeconds( Bin.U32( a, (int)Bin.U32( a, 0x3C ) + 8 ) );
				if( tBuilt.Year != 2003 ) {
					throw new _Stop( string.Format( "{0} was built in {1}. The mst needs the 2003 pasm.exe: the later pasm3.exe lays out some lightmaps differently.", sExe, tBuilt.Year ) );
				}
				Mutex M;
				if( Mutex.TryOpenExisting( S.PropPasm, out M ) ) {
					M.Dispose();
					throw new _Stop( "pasm is already running. Close it first: unpasm starts its own, and two cannot run together." );
				}

				// pasm.ini: pasm names it with no folder, so it is the Windows folder's; without admin rights Windows gives an old
				// program its own copy of that folder's files, under VirtualStore...
				bool bAdmin = new WindowsPrincipal( WindowsIdentity.GetCurrent() ).IsInRole( WindowsBuiltInRole.Administrator );
				string sIni = mIni.Groups[1].Value, sWindows = Environment.GetFolderPath( Environment.SpecialFolder.Windows );
				string sOwn = Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.LocalApplicationData ), "VirtualStore", sWindows.Substring( Path.GetPathRoot( sWindows ).Length ), sIni );
				string sIniFile = !bAdmin && File.Exists( sOwn ) ? sOwn : Path.Combine( sWindows, sIni );
				if( !File.Exists( sIniFile ) ) {
					throw new _Stop( "pasm has no settings yet (no " + sIniFile + ")." + (bAdmin && File.Exists( sOwn ) ? " There are some at " + sOwn + ", which pasm reads only without admin rights: run unpasm without them." : "")
						+ " Start pasm once, fill in its Settings as the README's \"pasm's settings\" says, and close it." );
				}
				Dictionary<string, string> Ini = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
				string sSection = "";
				foreach( string sLine in File.ReadAllLines( sIniFile, Encoding.Default ) ) {
					string s = sLine.Trim();
					int n = s.IndexOf( '=' );
					if( s.StartsWith( "[" ) ) {
						sSection = s.Trim( '[', ']' ) + "\\";
					} else if( n > 0 && !Ini.ContainsKey( sSection + s.Substring( 0, n ).Trim() ) ) {
						Ini[sSection + s.Substring( 0, n ).Trim()] = s.Substring( n + 1 ).Trim();
					}
				}
				Func<string, string, string> Get = ( sKey, sDefault ) => { string s; return Ini.TryGetValue( sKey, out s ) && s != "" ? s : sDefault; };

				// What is not as the README asks (all of it, not the first)...
				List<string> Bad = new List<string>();
				Action<bool, string, string, string> Need = ( bGood, sWhat, sIs, sMust ) => { if( !bGood ) Bad.Add( string.Format( "  {0}: is {1}; must be {2}", sWhat, sIs == "" ? "not set" : sIs, sMust ) ); };
				string sConfig = Get( "PASM2\\CONFIG FILE DIR", "" ), sConfigName = Get( "PASM2\\CONFIG FILE NAME", "default.cfg" );
				string sMasterDir = Get( "PASM2\\XB MASTER FILE DIR", Get( "PASM2\\MASTER FILE DIR", "" ) ), sLogDir = Get( "PASM2\\LOG FILE DIR", "" );
				string sIgnore = Get( "PASM2\\IGNORE FILE EXT", "*.mst;*.max;*.mb;*.ma;*.psd;*.xls;*.txt;*.doc;" );
				Need( Get( "PASM2\\RUN CONFIG", "1" ) == "0", "Settings", "not finished", "filled in once (pasm would open its Settings window)" );
				Need( Get( "PASM2\\DISABLE LIBRARY SUPPORT", "0" ) != "0", "Edit menu, Disable Library Support", "not ticked", "ticked" );
				Need( Get( "PASM2\\HOLD COMPILE STATS", "0" ) == "0", "View menu, Hold Compile Stats", "ticked", "not ticked" );
				Need( Get( "CONFIG\\XBOX FORMAT ON", "1" ) != "0" && Get( "CONFIG\\GC FORMAT ON", "0" ) == "0" && Get( "CONFIG\\PC FORMAT ON", "0" ) == "0" && Get( "CONFIG\\PS2 FORMAT ON", "0" ) == "0", "Platform menu", "not Xbox alone", "Xbox" );
				S.Ignored = new HashSet<string>( sIgnore.ToLowerInvariant().Split( ';', ',', ':' ).Select( x => x.Trim().TrimStart( '*' ) ).Where( x => x != "" ) );
				Need( S.Ignored.Contains( ".txt" ), "Settings, Do not compile these file extensions", sIgnore, "with *.txt in it" );
				// (pasmDlg.cpp FixIgnoreExtString adds these itself)
				S.Ignored.UnionWith( new[] { ".inc", ".scc", ".mat", ".kng", ".vis", ".rmp", ".bat", ".zip" } );

				// The config file: "FANG", 0x01234569, then the master's name and the library, local and lock folders, 256 bytes each...
				string sCfg = sConfig == "" ? "" : Path.Combine( sConfig, sConfigName );
				byte[] c = sCfg != "" && File.Exists( sCfg ) ? File.ReadAllBytes( sCfg ) : new byte[0];
				string sLocal = "";
				if( c.Length < 8 + 4 * 256 || Bin.U32( c, 0 ) != 0x474e4146 || Bin.U32( c, 4 ) != 0x01234569 ) {
					Bad.Add( string.Format( "  Settings, Config file: {0}; must be one saved by pasm's Settings window", sCfg == "" ? "not set" : sCfg + (c.Length == 0 ? " is not there" : " is not a config file of this pasm") ) );
				} else {
					Func<int, string> Field = i => { string s = Encoding.Default.GetString( c, 8 + i * 256, 256 ); int n = s.IndexOf( '\0' ); return n < 0 ? s : s.Substring( 0, n ); };
					sLocal = Field( 2 );
					Need( Field( 0 ).Equals( MASTER_NAME, StringComparison.OrdinalIgnoreCase ), "Settings, Master file", Field( 0 ), MASTER_NAME );
					string[] asNames = { "Library dir", "Local dir", "Library lock dir" };
					for( int i = 0; i < 3; i++ ) {
						string s = Field( i + 1 );
						Need( s != "" && sLocal != "" && _Same( s, sLocal ), "Settings, " + asNames[i], s, i == 1 ? "a folder: unpasm's output folder, or one it copies the output into" : sLocal == "" ? "the Local dir" : sLocal + " (the Local dir)" );
					}
				}
				S.Out = sLocal == "" ? null : _Norm( sLocal );
				S.Source = sOut != null ? _Norm( sOut ) : S.Out;
				Need( sMasterDir != "" && Directory.Exists( sMasterDir ), "Settings, Xbox master file dir", sMasterDir + (sMasterDir == "" ? "" : ", which is not there"), "a folder for the new mst" );
				Need( sLogDir != "" && Directory.Exists( sLogDir ), "Settings, Log file dir", sLogDir + (sLogDir == "" ? "" : ", which is not there"), "a folder" );
				foreach( string sDir in new[] { S.Out, S.Source }.Where( x => x != null ).Distinct( StringComparer.OrdinalIgnoreCase ) ) {
					foreach( string[] p in new[] { new[] { "Xbox master file dir", sMasterDir }, new[] { "Log file dir", sLogDir }, new[] { "Config file dir", sConfig }, new[] { "File extraction dir", Get( "PASM2\\EXTRACT FILE DIR", "" ) } } ) {
						Need( p[1] == "" || !_Inside( p[1], sDir ), "Settings, " + p[0], p[1], "outside " + (sDir == S.Out ? "pasm's local folder" : "unpasm's output folder") );
					}
				}
				if( Bad.Count > 0 ) {
					throw new _Stop( "pasm is not set up for this (README, \"pasm's settings\"). unpasm does not change its settings: set these in pasm, close it, and run this again.\r\n"
						+ string.Join( "\r\n", Bad ) + "\r\n  (read from " + sIniFile + (sCfg == "" ? "" : " and " + sCfg) + ")" );
				}
				S.Copy = !_Same( S.Source, S.Out );
				if( !Directory.Exists( S.Source ) ) {
					throw new _Stop( "no output folder " + S.Source );
				}
				if( S.Copy && (_Inside( S.Out, S.Source ) || _Inside( S.Source, S.Out )) ) {
					throw new _Stop( "pasm's local folder " + S.Out + " and unpasm's output folder " + S.Source + " are one inside the other: set pasm's Local dir to the output folder itself, or to a folder of its own" );
				}
				S.Work = S.Out + WORK_SUFFIX;
				S.BakeOnly = S.Source + StandIn.BAKE_ONLY_SUFFIX;
				S.Master = Path.Combine( _Norm( sMasterDir ), MASTER_NAME + "_xb.mst" );
				S.LogFile = Path.Combine( _Norm( sLogDir ), "pasm.txt" );
				return S;
			}
		}

		//////////////////////////////////////////////////////////////////////////////////
		// The master's directory: each file's time (an .aid's from the support entries)...
		static Dictionary<string, uint> _Directory( string sMaster ) {
			Dictionary<string, uint> D = new Dictionary<string, uint>( StringComparer.OrdinalIgnoreCase );
			if( !File.Exists( sMaster ) ) {
				return D;
			}
			using( FileStream f = new FileStream( sMaster, FileMode.Open, FileAccess.Read, FileShare.ReadWrite ) ) {
				BinaryReader r = new BinaryReader( f );
				byte[] h = r.ReadBytes( 0x6C );
				if( h.Length < 0x6C || Bin.U32( h, 0 ) != 0x474e4146 ) {
					throw new _Stop( sMaster + " is not a whole mst" );
				}
				int nEntries = (int)Bin.U32( h, 12 ), nFree = (int)Bin.U32( h, 16 ), nSupport = (int)Bin.U32( h, 20 );
				byte[] e = r.ReadBytes( (nEntries + nFree) * 36 ), s = r.ReadBytes( nSupport * 20 );
				for( int i = 0; i < nEntries; i++ ) D[Bin.Str( e, i * 36, 16 )] = Bin.U32( e, i * 36 + 28 );
				for( int i = 0; i < nSupport; i++ ) D[Bin.Str( s, i * 20, 16 )] = Bin.U32( s, i * 20 + 16 );
			}
			return D;
		}

		// A file's time as pasm has it: CTime( FILETIME ) takes today's offset from UTC, then the date's own...
		static long _PasmTime( string sFile ) {
			DateTime tUtc = File.GetLastWriteTimeUtc( sFile );
			DateTime tLocal = DateTime.SpecifyKind( tUtc + TimeZoneInfo.Local.GetUtcOffset( DateTime.UtcNow ), DateTimeKind.Unspecified );
			return (long)Math.Floor( (tLocal - TimeZoneInfo.Local.GetUtcOffset( tLocal ) - new DateTime( 1970, 1, 1 )).TotalSeconds );
		}

		// The files pasm would compile now: not in the master, or newer than there (pasmDlg.cpp SelectNewAndNewer)...
		static List<string> _Pending( _Setup Setup ) {
			Dictionary<string, uint> D = _Directory( Setup.Master );
			HashSet<string> Seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			List<string> P = new List<string>();
			foreach( string s in Directory.EnumerateFiles( Setup.Out, "*", SearchOption.AllDirectories ) ) {
				string sName = Path.GetFileName( s );
				uint nTime;
				if( !Setup.Ignored.Contains( Path.GetExtension( s ).ToLowerInvariant() ) && Seen.Add( sName ) && (!D.TryGetValue( sName, out nTime ) || _PasmTime( s ) > nTime + 2L) ) {
					P.Add( s );
				}
			}
			return P;
		}

		//////////////////////////////////////////////////////////////////////////////////
		// What there is to do, from the files unpasm wrote...
		class _Plan {
			class _Older { public string Ape, Local, Kept; public List<string> Worlds; }

			Dictionary<string, string> _Worlds = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );		// (each world's .wld)
			List<string> _Twice = new List<string>();
			List<_Older> _Meshes = new List<_Older>();
			List<string> _Times = new List<string>();
			int _nStep, _nSteps;

			public static _Plan Read( _Setup Setup, string sFrom ) {
				_Plan P = new _Plan();
				foreach( string s in Directory.EnumerateFiles( Setup.Out, "*.wld", SearchOption.AllDirectories ) ) {
					P._Worlds[Path.GetFileNameWithoutExtension( s )] = s;
				}
				if( P._Worlds.Count == 0 ) {
					throw new _Stop( "no worlds (.wld) in " + Setup.Out + ": it is not unpasm's output, or not all of it" );
				}
				string sLog = Path.Combine( Setup.Out, "_unpasm_log.txt" ), sText = File.Exists( sLog ) ? File.ReadAllText( sLog ) : "";

				// The worlds of _second_compile.txt: the .wld files its PowerShell line names (SecondCompile.Write)...
				string sList = Path.Combine( Setup.Out, SecondCompile.FILE );
				if( File.Exists( sList ) ) {
					P._Twice = Regex.Matches( File.ReadAllText( sList ), "'([^'\r\n]+)\\.wld'" ).Cast<Match>().Select( m => Path.GetFileName( m.Groups[1].Value ) ).Distinct( StringComparer.OrdinalIgnoreCase ).ToList();
					P._Known( P._Twice, sList );
				} else if( sText.Contains( SecondCompile.FILE ) ) {
					throw new _Stop( sList + " is gone; unpasm wrote it. Run unpasm again (--steps worlds)." );
				}

				// The older meshes beside the output, each with its .txt, which names the mesh's place and the worlds (StandIn.WriteBakeOnly)...
				foreach( string sApe in Directory.Exists( Setup.BakeOnly ) ? Directory.GetFiles( Setup.BakeOnly, "*.ape" ) : new string[0] ) {
					string sTxt = Path.ChangeExtension( sApe, ".txt" ), s = File.Exists( sTxt ) ? File.ReadAllText( sTxt ) : "";
					Match mApe = Regex.Match( s, "'([^'\r\n]+\\.ape)'" );
					_Older o = new _Older { Ape = sApe, Kept = Path.Combine( Setup.Work, Path.GetFileName( sApe ) ),
						Worlds = Regex.Matches( s, "'VIS\\\\([^'\r\n]+)\\.vis'" ).Cast<Match>().Select( m => m.Groups[1].Value ).Distinct( StringComparer.OrdinalIgnoreCase ).ToList() };
					if( !mApe.Success || o.Worlds.Count == 0 || !File.Exists( o.Local = Path.Combine( Setup.Out, mApe.Groups[1].Value ) ) ) {
						throw new _Stop( sTxt + " does not say which mesh of the output it replaces, or for which world" );
					}
					P._Known( o.Worlds, sTxt );
					P._Meshes.Add( o );
				}
				if( P._Meshes.Count == 0 && sText.Contains( StandIn.BAKE_ONLY_SUFFIX ) ) {
					throw new _Stop( "no mesh in " + Setup.BakeOnly + ", which unpasm wrote beside the output folder. Put that folder back beside it, or run unpasm again." );
				}

				// The master folder: a whole new master starts from none; a later step needs the one of the steps before...
				bool bMaster = File.Exists( Setup.Master );
				if( sFrom == FROM[0] && bMaster ) {
					throw new _Stop( Setup.Master + " is there already. The whole mst is built from none: move that file away (or give pasm another master folder), or go on with it with --from." );
				}
				if( sFrom != FROM[0] ) {
					if( !bMaster ) {
						throw new _Stop( "--from " + sFrom + " goes on with an mst, and there is none at " + Setup.Master );
					}
					List<string> NoVis = P._Worlds.Keys.Where( w => !File.Exists( _Vis( Setup, w ) ) && !P._BakeWorlds.Contains( w, StringComparer.OrdinalIgnoreCase ) ).ToList();
					if( NoVis.Count > 0 ) {
						throw new _Stop( "--from " + sFrom + " needs pasm's own bakes in VIS\\ and LightMaps\\, and VIS\\ has none for " + _Names( NoVis ) );
					}
				}
				return P;
			}

			void _Known( List<string> Names, string sFile ) {
				List<string> No = Names.Where( w => !_Worlds.ContainsKey( w ) ).ToList();
				if( Names.Count == 0 || No.Count > 0 ) {
					throw new _Stop( sFile + (Names.Count == 0 ? " names no world" : " names worlds the output does not have: " + string.Join( " ", No )) );
				}
			}

			static string _Vis( _Setup Setup, string sWorld ) {
				return Path.Combine( Setup.Out, "VIS", sWorld + ".vis" );
			}

			public void StepsFrom( _Plan P ) {
				_nSteps = P._nSteps;
			}

			IEnumerable<string> _BakeWorlds { get { return _Meshes.SelectMany( o => o.Worlds ).Distinct( StringComparer.OrdinalIgnoreCase ); } }

			public void Describe( _Setup Setup, string sFrom ) {
				Console.WriteLine( "pasm:           {0}", Setup.Exe );
				Console.WriteLine( "Output folder:  {0} ({1} worlds)", Setup.Source, _Worlds.Count );
				if( Setup.Copy ) {
					Console.WriteLine( "pasm's local:   {0} (the output is copied there first)", Setup.Out );
				}
				Console.WriteLine( "Mst:            {0}{1}", Setup.Master, sFrom == FROM[0] ? " (a new one)" : " (the one there)" );
				Console.WriteLine( "Log:            {0}", Setup.Work );
				Console.WriteLine( "pasm's settings are as the README asks." );
				Console.WriteLine();
				Console.WriteLine( "Steps:" );
				if( sFrom == FROM[0] ) {
					Console.WriteLine( "  {0}. Everything, from no mst (3 to 3.5 hours on a fast PC)", ++_nSteps );
				}
				if( sFrom != FROM[2] && _Twice.Count > 0 ) {
					Console.WriteLine( "  {0}. The second compile of {1}: {2}", ++_nSteps, _Twice.Count == 1 ? "1 world" : _Twice.Count + " worlds", string.Join( " ", _Twice ) );
				}
				if( _Meshes.Count > 0 ) {
					Console.WriteLine( "  {0}. {1} baked again with the older {2}", ++_nSteps, string.Join( " ", _BakeWorlds ), string.Join( " ", _Meshes.Select( o => Path.GetFileName( o.Ape ) ) ) );
					Console.WriteLine( "  {0}. The shipped {1} put back", ++_nSteps, string.Join( " ", _Meshes.Select( o => Path.GetFileName( o.Ape ) ) ) );
				}
				Console.WriteLine( "  Then one more compile if pasm still lists anything, and a check of the mst." );
				Console.WriteLine();
			}

			public int Run( _Setup Setup, string sFrom ) {
				DateTime tStart = DateTime.Now;
				_PutBackLeftovers();
				if( sFrom == FROM[0] ) {
					File.Delete( Setup.Kept );
				} else {
					_MasterBack( Setup );
				}
				if( sFrom == FROM[0] ) {
					_Compile( Setup, "everything", "everything", new string[0], _Worlds.Keys, _Worlds.Keys );
				}
				if( sFrom != FROM[2] && _Twice.Count > 0 ) {
					List<string> Files = _Twice.Select( w => _Worlds[w] ).ToList();
					_NewTimes( Files );
					_Compile( Setup, "second", "the second compile of " + _Twice.Count + (_Twice.Count == 1 ? " world" : " worlds"), Files, _Twice, new string[0] );
				}
				if( _Meshes.Count > 0 ) {
					// (looked at before anything is changed: the step before may not have been finished)
					List<string> Early = _Pending( Setup ).Where( f => _IsWorld( f ) && !_BakeWorlds.Contains( Path.GetFileNameWithoutExtension( f ), StringComparer.OrdinalIgnoreCase ) ).Select( Path.GetFileNameWithoutExtension ).ToList();
					if( Early.Count > 0 ) {
						throw new _Stop( "before the bake with the older mesh: pasm still has the worlds " + _List( Early ) + " to compile. Go on with --from second instead." );
					}
					bool bSwapped = false;
					Dictionary<string, DateTime> Times = _BakeWorlds.ToDictionary( w => _Worlds[w], w => File.GetLastWriteTimeUtc( _Worlds[w] ) );
					try {
						foreach( _Older o in _Meshes ) {
							File.Copy( o.Local, o.Kept, true );
							if( !_SameBytes( o.Local, o.Kept ) ) {
								throw new _Stop( "could not keep a copy of " + o.Local );
							}
						}
						bSwapped = true;
						foreach( _Older o in _Meshes ) {
							_Say( "The older {0} goes in; the shipped one is kept in {1}.", Path.GetFileName( o.Ape ), Setup.Work );
							File.Copy( o.Ape, o.Local, true );
						}
						foreach( string w in _BakeWorlds ) {
							string sMaps = Path.Combine( Setup.Out, "LightMaps", w );
							_Say( "Deleting VIS\\{0}.vis{1}, so that pasm bakes {0} again.", w, Directory.Exists( sMaps ) ? string.Format( " and LightMaps\\{0} ({1} files)", w, Directory.EnumerateFiles( sMaps, "*", SearchOption.AllDirectories ).Count() ) : "" );
							File.Delete( _Vis( Setup, w ) );
							if( Directory.Exists( sMaps ) ) Directory.Delete( sMaps, true );
						}
						List<string> Files = _Meshes.Select( o => o.Local ).Concat( _BakeWorlds.Select( w => _Worlds[w] ) ).ToList();
						_NewTimes( Files );
						_Compile( Setup, "bakeonly", "the bake with the older mesh", Files, _BakeWorlds, _BakeWorlds );
						_PutBack( true );
						bSwapped = false;
						_Compile( Setup, "meshback", "the shipped mesh back", _Meshes.Select( o => o.Local ), new string[0], new string[0] );
					} finally {
						if( bSwapped ) {
							if( _Pasm.Running( Setup ) ) {
								_Say( "The older mesh is still in the output folder, since pasm is running. Close pasm, then --from bakeonly puts the shipped one back first." );
							} else {
								// (with the files' old times, as the master that is back has them: nothing then waits for pasm)
								_PutBack( false );
								foreach( var t in Times ) File.SetLastWriteTimeUtc( t.Key, t.Value );
							}
						}
					}
					foreach( _Older o in _Meshes ) File.Delete( o.Kept );
				}
				// What pasm still lists: lightmaps it wrote for placed objects after it had passed them (all of them, where there was no second compile)...
				List<string> Left = _Pending( Setup );
				if( Left.Count > 0 ) {
					_nSteps++;
					_Compile( Setup, "rest", "the " + Left.Count + " files pasm still lists", new string[0], new string[0], new string[0] );
					Left = _Pending( Setup );
				}
				int nResult = _CheckMaster( Setup, Left ) ? 0 : 2;
				_Say( "" );
				_Say( "{0,-46} {1,10}  {2}", "Step", "Time", "Worlds baked" );
				foreach( string s in _Times ) _Say( s );
				_Say( "{0,-46} {1,10}", "All", _Time( DateTime.Now - tStart ) );
				_Say( "" );
				_Say( nResult == 0 ? "Done. The mst: {0} ({1:0} MB)" : "Done, but not as it should be (above). The mst: {0} ({1:0} MB)", Setup.Master, new FileInfo( Setup.Master ).Length / 1048576.0 );
				return nResult;
			}

			// The finished master against what unpasm's files say: every file in it, and zero basis vectors in the listed worlds alone...
			bool _CheckMaster( _Setup Setup, List<string> Left ) {
				bool bGood = true;
				if( Left.Count > 0 ) {
					_Say( "pasm still lists {0} files it did not compile: {1}", Left.Count, _Names( Left ) );
					bGood = false;
				}
				using( Mst Master = new Mst( Setup.Master ) ) {
					List<string> Zero = new List<string>();
					foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" ) ) {
						if( SecondCompile.Needs( XbWorld.Read( Master, Entry ) ) ) Zero.Add( Entry.Base );
					}
					List<string> Lack = _Twice.Except( Zero, StringComparer.OrdinalIgnoreCase ).ToList(), Extra = Zero.Except( _Twice, StringComparer.OrdinalIgnoreCase ).ToList();
					if( Lack.Count + Extra.Count == 0 ) {
						_Say( "Checked: {0} files, {1} worlds; zero basis vectors in {2} of them, exactly those compiled twice.", Master.Entries.Count, Master.Entries.Count( e => e.Ext == "wld" ), Zero.Count );
					} else {
						_Say( "Basis vectors: {0}{1}", Lack.Count > 0 ? "none is zero in " + string.Join( " ", Lack ) + ", which should have some. " : "", Extra.Count > 0 ? "some are zero in " + string.Join( " ", Extra ) + ", which should have none: compiled twice." : "" );
						bGood = false;
					}
				}
				return bGood;
			}

			static string _Names( IEnumerable<string> Files ) {
				List<string> L = Files.Select( Path.GetFileName ).ToList();
				return string.Join( " ", L.Take( 12 ) ) + (L.Count > 12 ? " ..." : "");
			}

			static bool _SameBytes( string a, string b ) {
				return File.Exists( a ) && File.Exists( b ) && File.ReadAllBytes( a ).SequenceEqual( File.ReadAllBytes( b ) );
			}

			static void _NewTimes( IEnumerable<string> Files ) {
				foreach( string s in Files ) File.SetLastWriteTime( s, DateTime.Now );
			}

			void _PutBack( bool bNewTime ) {
				foreach( _Older o in _Meshes ) {
					File.Copy( o.Kept, o.Local, true );
					if( bNewTime ) _NewTimes( new[] { o.Local } );
					_Say( "The shipped {0} is back in the output folder.", Path.GetFileName( o.Local ) );
				}
			}

			// A run that was cut off while the older mesh was in...
			void _PutBackLeftovers() {
				foreach( _Older o in _Meshes.Where( x => _SameBytes( x.Ape, x.Local ) ) ) {
					if( !File.Exists( o.Kept ) || _SameBytes( o.Ape, o.Kept ) ) {
						throw new _Stop( o.Local + " is the older mesh of " + o.Ape + ", and the shipped one is not kept in " + Path.GetDirectoryName( o.Kept ) + ". Write it again with unpasm (--steps meshes)." );
					}
					File.Copy( o.Kept, o.Local, true );
					_Say( "A run that was cut off left the older {0} in the output folder: the shipped one is put back.", Path.GetFileName( o.Local ) );
				}
			}

			// A step that did not end well: the master as it was before it.  (pasm writes into the master as it goes, and cannot open
			// one whose compile was cut off)...
			static void _MasterBack( _Setup Setup ) {
				if( File.Exists( Setup.Kept ) ) {
					File.Copy( Setup.Kept, Setup.Master, true );
					File.Delete( Setup.Kept );
					_Say( "The mst is put back as it was before the step that did not finish." );
				}
			}

			// One Local Rescan & Compile by a freshly started pasm, closed after it.  Touched: files that have to be compiled;
			// Compiled: the worlds that do; Baked: the worlds pasm lights...
			void _Compile( _Setup Setup, string sTag, string sWhat, IEnumerable<string> Touched, IEnumerable<string> Compiled, IEnumerable<string> Baked ) {
				List<string> Want = Compiled.OrderBy( s => s, StringComparer.Ordinal ).ToList(), WantBaked = Baked.OrderBy( s => s, StringComparer.Ordinal ).ToList();
				List<string> Pending = _Pending( Setup );
				List<string> Listed = Pending.Where( _IsWorld ).Select( Path.GetFileNameWithoutExtension ).ToList();
				if( !new HashSet<string>( Listed, StringComparer.OrdinalIgnoreCase ).SetEquals( Want ) ) {
					throw new _Stop( string.Format( "before {0}: pasm would compile the worlds {1}, not {2}. Not started.", sWhat, _List( Listed ), _List( Want ) ) );
				}
				_nStep++;
				_Say( "[{0}/{1}] {2:HH:mm}  {3}: {4} files for pasm...", _nStep, _nSteps, DateTime.Now, char.ToUpperInvariant( sWhat[0] ) + sWhat.Substring( 1 ), Pending.Count );
				Dictionary<string, uint> Before = _Directory( Setup.Master );
				if( File.Exists( Setup.Master ) ) {
					// (under another name until it is whole)
					File.Copy( Setup.Master, Setup.Kept + ".tmp", true );
					File.Move( Setup.Kept + ".tmp", Setup.Kept );
				}
				try {
					_Work( Setup, sTag, sWhat, Touched, Want, WantBaked, Before );
				} catch {
					if( !_Pasm.Running( Setup ) ) _MasterBack( Setup );
					throw;
				}
				File.Delete( Setup.Kept );
			}

			void _Work( _Setup Setup, string sTag, string sWhat, IEnumerable<string> Touched, List<string> Want, List<string> WantBaked, Dictionary<string, uint> Before ) {
				DateTime tStart = DateTime.Now;
				long nLog = File.Exists( Setup.LogFile ) ? new FileInfo( Setup.LogFile ).Length : 0;
				string sErrors, sPasmLog = null;
				int nNotes = 0;
				try {
					using( _Pasm Pasm = new _Pasm( Setup ) ) {
						sErrors = Pasm.RescanAndCompile();
					}
				} finally {
					// (what pasm wrote to its log in this step, kept apart)
					string sNew = _LogFrom( Setup.LogFile, nLog );
					nNotes = Regex.Matches( sNew, "^Occurred - ", RegexOptions.Multiline ).Count;
					if( sNew != "" ) {
						File.WriteAllText( sPasmLog = Path.Combine( Setup.Work, "pasm_" + sTag + ".txt" ), sNew, Encoding.Default );
					}
				}
				TimeSpan t = DateTime.Now - tStart;
				Dictionary<string, uint> After = _Directory( Setup.Master );
				if( After.Count == 0 ) {
					throw new _Stop( "pasm says it is done, but there is no mst at " + Setup.Master );
				}
				string sVis = Path.Combine( Setup.Out, "VIS" );
				List<string> Did = !Directory.Exists( sVis ) ? new List<string>() : Directory.GetFiles( sVis, "*.vis" ).Where( s => File.GetLastWriteTime( s ) >= tStart ).Select( Path.GetFileNameWithoutExtension ).OrderBy( s => s, StringComparer.Ordinal ).ToList();
				List<string> New = After.Keys.Where( k => _IsWorld( k ) && (!Before.ContainsKey( k ) || Before[k] != After[k]) ).Select( Path.GetFileNameWithoutExtension ).ToList();
				List<string> Left = _Pending( Setup );
				_Say( "      {0}; worlds compiled: {1}; baked: {2}; {3} files in the mst, {4} left to compile", _Time( t ), New.Count, Did.Count <= 5 ? _List( Did ) : Did.Count.ToString(), After.Count( k => !k.Key.EndsWith( ".aid", StringComparison.OrdinalIgnoreCase ) ), Left.Count );
				if( nNotes > 0 ) {
					_Say( "      pasm's log has {0} new messages, kept in {1} (retail's worlds name textures its mst does not have, and its scripts give warnings)", nNotes, sPasmLog );
				}
				_Note( "baked: " + _List( Did ) );
				_Times.Add( string.Format( "{0,-46} {1,10}  {2}", _nStep + ". " + sWhat, _Time( t ), Did.Count <= 5 ? _List( Did ) : Did.Count.ToString() ) );
				if( sErrors != null ) {
					throw new _Stop( string.Format( "pasm said \"{0}\" after {1}. Not compiled: {2}. pasm's log is {3}. Mend those files, or move them out of the output folder, then go on with --from.", sErrors, sWhat, _Names( Left.Where( s => !_IsLightMap( Setup, s ) ) ), sPasmLog ?? Setup.LogFile ) );
				}
				if( !new HashSet<string>( Did, StringComparer.OrdinalIgnoreCase ).SetEquals( WantBaked ) ) {
					throw new _Stop( string.Format( "{0}: pasm baked {1}, and should have baked {2}", sWhat, _List( Did ), _List( WantBaked ) ) );
				}
				if( !new HashSet<string>( New, StringComparer.OrdinalIgnoreCase ).SetEquals( Want ) ) {
					throw new _Stop( string.Format( "{0}: pasm compiled the worlds {1}, and should have compiled {2}", sWhat, _List( New ), _List( Want ) ) );
				}
				List<string> Missed = Touched.Intersect( Left, StringComparer.OrdinalIgnoreCase ).ToList();
				if( Missed.Count > 0 ) {
					throw new _Stop( string.Format( "{0}: pasm did not compile {1}", sWhat, _Names( Missed ) ) );
				}
			}

			static bool _IsWorld( string s ) {
				return s.EndsWith( ".wld", StringComparison.OrdinalIgnoreCase );
			}

			static bool _IsLightMap( _Setup Setup, string s ) {
				return s.StartsWith( Path.Combine( Setup.Out, "LightMaps" ) + "\\", StringComparison.OrdinalIgnoreCase );
			}

			static string _List( List<string> L ) {
				return L.Count == 0 ? "none" : string.Join( " ", L );
			}

			static string _LogFrom( string sFile, long nFrom ) {
				if( !File.Exists( sFile ) ) {
					return "";
				}
				using( FileStream f = new FileStream( sFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete ) ) {
					f.Position = f.Length < nFrom ? 0 : nFrom;		// (shorter than before: pasm began a new one)
					return new StreamReader( f, Encoding.Default ).ReadToEnd();
				}
			}
		}

		//////////////////////////////////////////////////////////////////////////////////
		// A running pasm, started here: asked over the App Launcher's messages, its message boxes answered or shown...
		class _Pasm : IDisposable {
			const int WM_USER = 0x400, MSG_RESCAN_AND_COMPILE = WM_USER + 301, MSG_PASM_DONE = WM_USER + 302;
			const int WM_NULL = 0, WM_CLOSE = 0x10, BM_CLICK = 0xF5, SMTO_ABORTIFHUNG = 2;
			const int START_SECS = 120, SCAN_SECS = 900, READY_SECS = 5, IDLE_SECS = 90, STALL_MINUTES = 15;

			delegate bool _EnumProc( IntPtr hWnd, IntPtr lParam );
			[DllImport( "user32.dll" )] static extern bool EnumWindows( _EnumProc f, IntPtr l );
			[DllImport( "user32.dll" )] static extern bool EnumChildWindows( IntPtr h, _EnumProc f, IntPtr l );
			[DllImport( "user32.dll", CharSet = CharSet.Ansi )] static extern IntPtr GetPropA( IntPtr h, string s );
			[DllImport( "user32.dll", CharSet = CharSet.Ansi )] static extern bool SetPropA( IntPtr h, string s, IntPtr v );
			[DllImport( "user32.dll", CharSet = CharSet.Ansi )] static extern IntPtr RemovePropA( IntPtr h, string s );
			[DllImport( "user32.dll", SetLastError = true )] static extern bool PostMessage( IntPtr h, int m, IntPtr w, IntPtr l );
			[DllImport( "user32.dll" )] static extern IntPtr SendMessageTimeout( IntPtr h, int m, IntPtr w, IntPtr l, int nFlags, int nTimeout, out IntPtr r );
			[DllImport( "user32.dll" )] static extern uint GetWindowThreadProcessId( IntPtr h, out uint pid );
			[DllImport( "user32.dll" )] static extern bool IsWindowVisible( IntPtr h );
			[DllImport( "user32.dll" )] static extern bool IsWindowEnabled( IntPtr h );
			[DllImport( "user32.dll", CharSet = CharSet.Auto )] static extern int GetClassName( IntPtr h, StringBuilder s, int n );
			[DllImport( "user32.dll", CharSet = CharSet.Auto )] static extern int GetWindowText( IntPtr h, StringBuilder s, int n );
			static string _Text( IntPtr h ) { StringBuilder s = new StringBuilder( 1024 ); GetWindowText( h, s, s.Capacity ); return s.ToString(); }
			static string _Class( IntPtr h ) { StringBuilder s = new StringBuilder( 64 ); GetClassName( h, s, s.Capacity ); return s.ToString(); }

			// The hidden top-level window pasm tells when it is done...
			class _Listener : NativeWindow {
				public bool Done;
				public _Listener() { CreateHandle( new CreateParams { Caption = "unpasm build" } ); }
				protected override void WndProc( ref Message m ) { if( m.Msg == MSG_PASM_DONE ) Done = true; base.WndProc( ref m ); }
			}

			readonly _Setup _S;
			readonly Process _P;
			readonly HashSet<IntPtr> _Shown = new HashSet<IntPtr>();
			readonly DateTime _tStart = DateTime.Now;
			IntPtr _hMain;
			string _sErrors, _sOn = "";
			bool _bBox;				// (a message box is open)

			public static bool Running( _Setup Setup ) {
				Mutex M;
				if( !Mutex.TryOpenExisting( Setup.PropPasm, out M ) ) {
					return false;
				}
				M.Dispose();
				return true;
			}

			// Starts pasm and waits until its window is up and its first scan is over...
			public _Pasm( _Setup Setup ) {
				_S = Setup;
				if( Running( Setup ) ) {
					throw new _Stop( "pasm is already running: close it first" );
				}
				try {
					_P = Process.Start( new ProcessStartInfo( Setup.Exe ) { WorkingDirectory = Path.GetDirectoryName( Setup.Exe ), UseShellExecute = true } );
				} catch( Win32Exception e ) {
					throw new _Stop( "pasm did not start: " + e.Message );
				}
				try {
					DateTime tReady = DateTime.MinValue;
					while( tReady == DateTime.MinValue || (DateTime.Now - tReady).TotalSeconds < READY_SECS ) {
						_Wait( 500 );
						if( _hMain == IntPtr.Zero ) {
							EnumWindows( ( h, l ) => { if( GetPropA( h, _S.PropPasm ) != IntPtr.Zero && _Mine( h ) ) { _hMain = h; return false; } return true; }, IntPtr.Zero );
						}
						if( _Idle() ) {
							if( tReady == DateTime.MinValue ) tReady = DateTime.Now;
						} else {
							tReady = DateTime.MinValue;
							if( !_bBox && (DateTime.Now - _tStart).TotalSeconds > (_hMain == IntPtr.Zero ? START_SECS : SCAN_SECS) ) {
								throw new _Stop( _hMain == IntPtr.Zero ? "pasm's window did not open" : "pasm's first scan of the folder does not end" );
							}
						}
					}
				} catch {
					Dispose();
					throw;
				}
			}

			bool _Mine( IntPtr h ) {
				uint nPid;
				GetWindowThreadProcessId( h, out nPid );
				return nPid == _P.Id;
			}

			// Its main window waits for the user: a scan, a compile and a message box all disable it or keep it from answering...
			bool _Idle() {
				IntPtr r;
				return _hMain != IntPtr.Zero && !_bBox && IsWindowVisible( _hMain ) && IsWindowEnabled( _hMain ) && SendMessageTimeout( _hMain, WM_NULL, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 1000, out r ) != IntPtr.Zero;
			}

			// A short wait with this thread's messages taken, pasm's boxes looked at, and its death or the user's Ctrl+C noticed...
			void _Wait( int nMs ) {
				Application.DoEvents();
				Thread.Sleep( nMs );
				Application.DoEvents();
				if( _P.HasExited ) {
					// (a moment for Windows to let go of its mutex and files)
					for( int i = 0; i < 20 && Running( _S ); i++ ) Thread.Sleep( 250 );
					throw new _Stop( string.Format( "pasm closed or crashed after {0}{1} (exit code 0x{2:x})", _Time( DateTime.Now - _tStart ), _sOn == "" ? "" : ", on " + _sOn, _P.ExitCode ) );
				}
				if( _bInterrupted ) {
					throw new _Stop( "Ctrl+C. pasm works on by itself if it was compiling: let it finish or abort it there, close it, then go on with --from (a first compile that was aborted has to start again)" );
				}
				_LookAtWindows();
			}

			// pasm's windows.  A message box is a dialog with nothing but texts and buttons in it; "Open the error log file?" gets a
			// No (after the scan: a duplicate, empty or too long file name; after a compile: files with errors), any other box is
			// shown once and left for the user.  The compile window's text says which file pasm is on...
			void _LookAtWindows() {
				_bBox = false;
				EnumWindows( ( h, l ) => {
					if( !_Mine( h ) || !IsWindowVisible( h ) || h == _hMain || _Class( h ) != "#32770" ) {
						return true;
					}
					List<string> Texts = new List<string>();
					Dictionary<string, IntPtr> Buttons = new Dictionary<string, IntPtr>();
					bool bOther = false;
					EnumChildWindows( h, ( c, l2 ) => {
						string sClass = _Class( c ), sText = _Text( c );
						if( sClass == "Static" ) {
							if( sText.Trim() != "" ) Texts.Add( sText.Trim() );
						} else if( sClass == "Button" ) {
							Buttons[sText.Replace( "&", "" ).ToLowerInvariant()] = c;
						} else {
							bOther = true;
						}
						return true;
					}, IntPtr.Zero );
					if( bOther || Buttons.Count == 0 || Texts.Count == 0 ) {
						string sOn = Texts.FirstOrDefault( s => s.StartsWith( "Processing " ) );
						if( sOn != null ) {
							sOn = sOn.Substring( 11 ).TrimEnd( '.' );
							if( sOn != _sOn && sOn.EndsWith( ".wld", StringComparison.OrdinalIgnoreCase ) ) _Note( "pasm is on " + sOn );
							_sOn = sOn;
						}
						return true;
					}
					string sBody = Regex.Replace( string.Join( " ", Texts ), "\\s+", " " );
					IntPtr hButton, r;
					bool bErrorLog = sBody.IndexOf( "open the error log file", StringComparison.OrdinalIgnoreCase ) >= 0;
					if( (bErrorLog && Buttons.TryGetValue( "no", out hButton )) || (sBody.IndexOf( "duplicate file", StringComparison.OrdinalIgnoreCase ) >= 0 && Buttons.TryGetValue( "ok", out hButton )) ) {
						if( _Shown.Add( h ) ) {
							_Say( "      pasm said \"{0}\": pressed {1}", sBody, bErrorLog ? "No" : "OK" );
						}
						if( sBody.IndexOf( "error compiling", StringComparison.OrdinalIgnoreCase ) >= 0 ) {
							_sErrors = sBody;
						}
						SendMessageTimeout( hButton, BM_CLICK, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 2000, out r );
					} else if( _Shown.Add( h ) ) {
						_Say( "      {0:HH:mm} PASM IS WAITING FOR YOU: \"{1}\" ({2}). Answer it in pasm's window.", DateTime.Now, sBody, _Text( h ) );
					}
					_bBox = true;
					return true;
				}, IntPtr.Zero );
			}

			// Local Rescan & Compile; what pasm said about files with errors, or null...
			public string RescanAndCompile() {
				_Listener L = new _Listener();
				SetPropA( L.Handle, _S.PropLauncher, (IntPtr)1 );
				try {
					if( !PostMessage( _hMain, MSG_RESCAN_AND_COMPILE, IntPtr.Zero, IntPtr.Zero ) ) {
						throw new _Stop( "Windows does not let unpasm talk to pasm: " + new Win32Exception( Marshal.GetLastWin32Error() ).Message + ". If pasm is set to run as administrator, run unpasm as administrator too." );
					}
					DateTime tIdle = DateTime.MinValue, tWork = DateTime.Now;
					TimeSpan CpuSeen = TimeSpan.Zero;
					while( !L.Done ) {
						_Wait( 500 );
						_Line( string.Format( "      {0}  {1}", _Time( DateTime.Now - _tStart ), _sOn ) );
						// (back to waiting without a word: a compile that was refused or aborted)
						if( !_Idle() ) {
							tIdle = DateTime.MinValue;
						} else if( tIdle == DateTime.MinValue ) {
							tIdle = DateTime.Now;
						} else if( !L.Done && (DateTime.Now - tIdle).TotalSeconds > IDLE_SECS ) {
							throw new _Stop( "pasm has not compiled, or not told unpasm that it is done: it waits in its window" );
						}
						_P.Refresh();
						if( (_P.TotalProcessorTime - CpuSeen).TotalSeconds > 5.0 ) {
							CpuSeen = _P.TotalProcessorTime;
							tWork = DateTime.Now;
						} else if( !_bBox && (DateTime.Now - tWork).TotalMinutes > STALL_MINUTES ) {
							_Say( "      {0:HH:mm} pasm has done nothing for {1} minutes{2}. Look at its window.", DateTime.Now, STALL_MINUTES, _sOn == "" ? "" : " (on " + _sOn + ")" );
							tWork = DateTime.Now;
						}
					}
				} finally {
					RemovePropA( L.Handle, _S.PropLauncher );
					L.DestroyHandle();
				}
				_Line( "" );
				Dispose();
				if( Running( _S ) ) {
					throw new _Stop( "pasm finished, but does not close: close it, then go on with --from" );
				}
				return _sErrors;
			}

			// Closes it, if it is waiting for the user; a pasm that is still at work is left alone...
			bool _bClosed;
			public void Dispose() {
				if( _bClosed || _P == null ) {
					return;
				}
				_bClosed = true;
				if( !_P.HasExited && _hMain != IntPtr.Zero && IsWindowEnabled( _hMain ) ) {
					PostMessage( _hMain, WM_CLOSE, IntPtr.Zero, IntPtr.Zero );
					_P.WaitForExit( 60000 );
				}
				if( !_P.HasExited ) {
					_Say( "pasm is still running (process {0}).", _P.Id );
				}
				_P.Dispose();
			}
		}
	}
}
