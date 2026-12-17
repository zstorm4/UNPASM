//////////////////////////////////////////////////////////////////////////////////////
// AnimHints.cs - the animations' saved search results (Recovered Data\Animations\*.txt).
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Rev30 rebuilds an animation as a 30 fps source by searching for the frames the exporter left out.  For most
// animations that takes a second or two; for some it takes minutes, and for some it finds nothing.  A line here
// saves what a search found, so that unpasm can build the source without searching:
//
//   <animation> <SHA-256 of its compiled bytes in the master> <what the search found>
//   <animation> <SHA-256 of its compiled bytes in the master> none
//
// "What the search found" is Rev30's line (Rev30.cs, _Hint): the .aid's threshold (-1: pasm's own), then for each
// bone whose left-out frames are not just its held poses, "<bone index>:<frames left out>" ("-": none).  "none": a
// search was made and found no source that compiles back, so unpasm does not search again.  A line is used only
// for an animation with those bytes (the name is there for people), and a source built from it is kept only when
// unpasm's port of pasm compiles it back to the animation: a wrong line costs time, never a wrong file.
// Lines starting with # are comments.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 unpasm      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	class AnimHints {
		public const string NONE = "none";
		readonly Dictionary<string, string> _ByHash = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		public int Count { get { return _ByHash.Count; } }

		public static string Hash( byte[] a ) {
			using( var H = System.Security.Cryptography.SHA256.Create() ) return BitConverter.ToString( H.ComputeHash( a ) ).Replace( "-", "" );
		}

		// A file of lines, or every .txt of a folder; an empty set when there is neither...
		public static AnimHints Load( string sPath ) {
			AnimHints H = new AnimHints();
			string[] Files = Directory.Exists( sPath ) ? Directory.GetFiles( sPath, "*.txt" ).OrderBy( s => s, StringComparer.OrdinalIgnoreCase ).ToArray()
				: File.Exists( sPath ) ? new[] { sPath } : new string[0];
			foreach( string sFile in Files ) {
				foreach( string sLine in File.ReadAllLines( sFile ) ) {
					string[] a = sLine.Split( new[] { ' ', '\t' }, 3, StringSplitOptions.RemoveEmptyEntries );
					if( a.Length == 3 && !a[0].StartsWith( "#" ) && a[1].Length == 64 ) {
						H._ByHash[a[1]] = a[2].Trim();
					}
				}
			}
			return H;
		}

		// The saved line for these compiled bytes: Rev30's line, NONE, or null when there is none...
		public string Find( byte[] aCompiled ) {
			string s;
			return _ByHash.Count > 0 && _ByHash.TryGetValue( Hash( aCompiled ), out s ) ? s : null;
		}

		// The line to save for an animation (sHint null: nothing was found)...
		public static string Line( string sName, byte[] aCompiled, string sHint ) {
			return sName.ToLowerInvariant() + " " + Hash( aCompiled ) + " " + (sHint ?? NONE);
		}
	}
}
