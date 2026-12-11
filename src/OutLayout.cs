//////////////////////////////////////////////////////////////////////////////////////
// OutLayout.cs - where unpasm writes each source file: a layout CSV.
//
// A layout is lines of "<file name>,<folder>" (blenderlayout.csv's format: no header, the folder relative to the output
// folder with / or \, "." for the output folder itself).  A row for one file (tess_glas02.tga,TGA/Levels/Space Station)
// places that file; a row "*.<ext>,<folder>" places every file of that type no row names; "<lightmaps>,<folder>"
// places the lightmaps (<3 hex digits><level>.tga), which go to LightMaps otherwise.  An .aid always goes beside the
// file it belongs to (pasm reads it with that file); a layout's .aid rows only say where that is.
//
// The layout is Recovered Data\Tables\pasmlayout.csv (pasm's local folder as the bakes settled it: the art's texture
// folders, a few masks on purpose where pasm's lightmapper does not look, every other type in its own folder, the
// worlds at the top).  With --art, textures go to the art tree's folders instead (Textures.cs).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/19/26 unpasm      Created.
// 12/01/26 unpasm      The shipping build: one layout, no --layoutcsv / --nolayout.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class OutLayout {
		public const string LIGHTMAPS_KEY = "<lightmaps>";

		static Dictionary<string, string> _Names = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );		// file name -> folder
		static Dictionary<string, string> _Types = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );		// ".ext" -> folder
		static string _sLightMaps;

		public static string File { get; private set; }			// the layout in use, or null (the built-in folders)
		public static int Rows { get; private set; }

		// Loads the layout (Recovered Data\Tables\pasmlayout.csv)...
		public static void Load( string sFile ) {
			_Load( sFile );
		}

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

		public static string Describe() {
			return Active ? string.Format( "layout {0} ({1} rows)", File, Rows ) : "no layout (the built-in folders)";
		}
	}
}
