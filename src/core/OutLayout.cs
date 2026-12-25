//////////////////////////////////////////////////////////////////////////////////////
// OutLayout.cs - where unpasm writes each source file: a layout CSV.
//
// A layout is lines of "<file name>,<folder>" (blenderlayout.csv's format: no header, the folder relative to the output
// folder with / or \, "." for the output folder itself).  A row for one file (tess_glas02.tga,TGA/Levels/Space Station)
// places that file; a row "*.<ext>,<folder>" places every file of that type no row names; "<lightmaps>,<folder>"
// places the lightmaps (<3 hex digits><level>.tga), which go to LightMaps otherwise.  An .aid always goes beside the
// file it belongs to (pasm reads it with that file); a layout's .aid rows only say where that is.
//
// unpasm: the layout is Recovered Data\Tables\pasmlayout.csv (pasm's local folder as the bakes settled it: the art's
// texture folders, a few masks on purpose where pasm's lightmapper does not look, every other type in its own folder,
// the worlds at the top), or Tables\blenderlayout.csv with --layout blender (Blender's texture tree; what it does not
// name goes where no layout puts it).  With --art, textures go to the art tree's folders instead (Textures.cs).
// lmtools: by default the layout is pasmlayout.csv beside lmtools.exe; --layoutcsv <file> takes another
// (blenderlayout.csv: an alternate tree to export to); --nolayout writes as unpasm did before 11/19 (TGA\, LightMaps\,
// APE\ or Worlds\<world>\, <TYPE>\).  textures' --layout <art tree> still places textures by the art's folders.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/19/26 Claude      Created.
// 12/01/26 Claude      The shipping build: one layout, no --layoutcsv / --nolayout.
// 12/11/26 Claude      One source for unpasm and lmtools: Init (--layoutcsv, --nolayout), Places and FoldersFor for lmtools
//                      (LMTOOLS); unpasm's Load takes Tables\pasmlayout.csv, or Tables\blenderlayout.csv with --layout blender.
// 12/17/26 Claude      MergeAids: one .aid for every asset of one name.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class OutLayout {
#if LMTOOLS
		public const string DEFAULT_FILE = "pasmlayout.csv";
#endif
		public const string LIGHTMAPS_KEY = "<lightmaps>";

		static Dictionary<string, string> _Names = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );		// file name -> folder
		static Dictionary<string, string> _Types = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );		// ".ext" -> folder
		static string _sLightMaps;
#if LMTOOLS
		static bool _bInitDone;
#endif

		public static string File { get; private set; }			// the layout in use, or null (the built-in folders)
		public static int Rows { get; private set; }

#if LMTOOLS
		// Takes --layoutcsv <file> and --nolayout out of the arguments and loads the layout: the one named, else
		// pasmlayout.csv beside lmtools.exe when it is there...
		public static string[] Init( string[] asArgs ) {
			List<string> Args = new List<string>( asArgs );
			string sFile = null;
			bool bNone = false;
			for( int i = 0; i < Args.Count; i++ ) {
				if( Args[i] == "--layoutcsv" && i + 1 < Args.Count ) {
					sFile = Args[i + 1];
					Args.RemoveRange( i, 2 );
					i--;
				} else if( Args[i] == "--nolayout" ) {
					bNone = true;
					Args.RemoveAt( i );
					i--;
				}
			}
			if( _bInitDone ) {
				return Args.ToArray();			// (Main again from inside a command: apetris for a world's triangle edits)
			}
			_bInitDone = true;
			if( !bNone ) {
				if( sFile == null ) {
					string sDefault = Path.Combine( AppDomain.CurrentDomain.BaseDirectory, DEFAULT_FILE );
					sFile = System.IO.File.Exists( sDefault ) ? sDefault : null;
				}
				if( sFile != null ) {
					_Load( sFile );
				}
			}
			return Args.ToArray();
		}
#else
		// Loads the layout (Recovered Data\Tables\pasmlayout.csv, or blenderlayout.csv: unpasm's --layout)...
		public static void Load( string sFile ) {
			_Load( sFile );
		}
#endif

		static void _Load( string sFile ) {
			int nLine = 0;
			foreach( string sRaw in System.IO.File.ReadAllLines( sFile ) ) {
				nLine++;
				string s = sRaw.Trim();
				if( s.Length == 0 ) {
					continue;
				}
				int nComma = s.LastIndexOf( ',' );
				if( nComma <= 0 ) {
					throw new FormatException( string.Format( "{0} line {1}: not \"<file name>,<folder>\"", sFile, nLine ) );
				}
				string sName = s.Substring( 0, nComma ).Trim(), sDir = _Folder( s.Substring( nComma + 1 ) );
				if( sName.Equals( LIGHTMAPS_KEY, StringComparison.OrdinalIgnoreCase ) ) {
					_sLightMaps = sDir;
				} else if( sName.StartsWith( "*." ) ) {
					_Types[sName.Substring( 1 )] = sDir;
				} else if( !sName.EndsWith( ".aid", StringComparison.OrdinalIgnoreCase ) ) {
					// (the first row for a name wins; .aid rows only document: an .aid goes beside its file)
					if( !_Names.ContainsKey( sName ) ) {
						_Names[sName] = sDir;
					}
				}
				Rows++;
			}
			File = Path.GetFullPath( sFile );
		}

		// A folder as written in a layout: / or \, "." or nothing for the output folder itself...
		static string _Folder( string s ) {
			s = s.Trim().Replace( '/', '\\' ).Trim( '\\' );
			return s == "." ? "" : s;
		}

		public static bool Active {
			get { return File != null; }
		}

		// The folder (relative to the output folder) a source file goes to: its own row, else its type's, else
		// sDefault.  A lightmap: the <lightmaps> row, else sDefault...
		public static string Folder( string sFileName, string sDefault, bool bLightMap = false ) {
			string s;
			if( !Active ) {
				return sDefault;
			}
			if( _Names.TryGetValue( sFileName, out s ) ) {
				return s;
			}
			if( bLightMap ) {
				return _sLightMaps ?? sDefault;
			}
			return _Types.TryGetValue( Path.GetExtension( sFileName ), out s ) ? s : sDefault;
		}

		// pasm finds an .aid by its name alone, in all its local folder, and keeps one of two with the same name
		// (siren.mtx's and siren.tga's in a GameCube master): their lines go into the first one, the others are
		// removed.  No line means anything to two asset types, so the one file serves them all...
		public static void MergeAids( string sRoot ) {
			if( !Active || !Directory.Exists( sRoot ) ) {
				return;			// (without the layout a world's meshes stay in its own folder: not pasm's local folder)
			}
			foreach( var Same in Directory.GetFiles( sRoot, "*.aid", SearchOption.AllDirectories ).GroupBy( f => Path.GetFileName( f ), StringComparer.OrdinalIgnoreCase ).Where( g => g.Count() > 1 ) ) {
				string[] asFiles = Same.OrderBy( f => f, StringComparer.OrdinalIgnoreCase ).ToArray();
				string[] asLines = asFiles.SelectMany( f => System.IO.File.ReadAllLines( f ) ).Where( l => l.Trim().Length > 0 ).Distinct().ToArray();
				System.IO.File.WriteAllLines( asFiles[0], asLines );
				foreach( string sFile in asFiles.Skip( 1 ) ) {
					System.IO.File.Delete( sFile );
				}
				Console.WriteLine( "unpasm: {0}: {1} assets of that name have settings, all in {2} (pasm reads one .aid a name)", Same.Key, asFiles.Length, asFiles[0] );
			}
		}

#if LMTOOLS
		// Does the layout say where this type goes (a row for the type or for any file of it)?
		public static bool Places( string sExt ) {
			return Active && (_Types.ContainsKey( sExt ) || _Names.Keys.Any( k => k.EndsWith( sExt, StringComparison.OrdinalIgnoreCase ) ));
		}

		// Every folder the layout names for a type (to clear a command's own earlier output there)...
		public static IEnumerable<string> FoldersFor( string sExt ) {
			if( !Active ) {
				return Enumerable.Empty<string>();
			}
			return _Names.Where( p => p.Key.EndsWith( sExt, StringComparison.OrdinalIgnoreCase ) ).Select( p => p.Value )
				.Concat( _Types.Where( p => p.Key.Equals( sExt, StringComparison.OrdinalIgnoreCase ) ).Select( p => p.Value ) )
				.Distinct( StringComparer.OrdinalIgnoreCase );
		}

#endif
		public static string Describe() {
			return Active ? string.Format( "layout {0} ({1} rows)", File, Rows ) : "no layout (the built-in folders)";
		}
	}
}
