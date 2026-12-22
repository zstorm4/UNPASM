//////////////////////////////////////////////////////////////////////////////////////
// DataDownload.cs - the recovered lightmap data (Worlds\, Tables\) fetched from its GitHub repository at runtime.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The world data files and the small tables are kept in one public repository, shared by several projects:
//   https://github.com/zstorm4/Metal-Arms-Light-Map-Recovery-Data-Files   (Worlds\<world>.txt, Tables\*.csv)
// On each run unpasm asks GitHub for the newest commit of its branch; when that is not the copy it already has, it
// downloads the repository's zip of that commit and puts Worlds\ and Tables\ into the "Recovered Data" folder beside
// unpasm.exe (Script Includes\ and README.txt there ship with unpasm and are left alone).  The commit it holds is kept
// in "Recovered Data\download.txt".  Offline, or when GitHub can't be reached, the copy it already has is used.
// --data <folder> (a folder of your own) and --offline skip all of this.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/11/26 unpasm      Created: the recovered data moved to its own repository.
// 12/17/26 unpasm      The Animations folder (the animations' saved search results) taken when the repository has one.
// 12/22/26 3DS port    The Meshes folder (the meshes' solved orders) the same.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace Unpasm {

	static class DataDownload {
		public const string REPOSITORY = "zstorm4/Metal-Arms-Light-Map-Recovery-Data-Files";
		public const string BRANCH = "main";
		const string STAMP = "download.txt";				// (in the data folder: the commit held, and when it was fetched)
		static readonly string[] PARTS = { "Worlds", "Tables" };	// (the repository's folders that unpasm reads)
		static readonly string[] OPTIONAL_PARTS = { "Animations", "Meshes" };	// (and those it reads when the repository has them: AnimHints.cs, MeshOrders.cs)

		// The newest data into DataFiles.Root, when it isn't there already. Returns a line for the screen and the log...
		public static string Update( bool bForce ) {
			string sRoot = DataFiles.Root;
			string sStamp = Path.Combine( sRoot, STAMP );
			string sHave = File.Exists( sStamp ) ? File.ReadAllLines( sStamp ).FirstOrDefault() ?? "" : "";
			bool bHaveData = DataFiles.Missing() == null;
			string sNewest;
			try {
				sNewest = _NewestCommit();
			} catch( Exception e ) {
				// (GitHub answers 404 for a private repository too: unpasm reads it without signing in)
				HttpWebResponse r = e is WebException ? ((WebException)e).Response as HttpWebResponse : null;
				string sWhy = r != null && r.StatusCode == HttpStatusCode.NotFound
					? "https://github.com/" + REPOSITORY + " not found, or not public"
					: "GitHub not reached: " + e.Message;
				return bHaveData
					? string.Format( "{0}; using the copy already here{1}.", sWhy, sHave == "" ? "" : " (commit " + _Short( sHave ) + ")" )
					: string.Format( "{0}, and there is no copy here yet.", sWhy );
			}
			if( !bForce && bHaveData && sHave.Equals( sNewest, StringComparison.OrdinalIgnoreCase ) ) {
				return string.Format( "up to date (commit {0}).", _Short( sNewest ) );
			}
			// The zip of that commit, unpacked beside the data folder, checked, then swapped in part by part...
			// (not in Windows' temp folder: Directory.Move can't cross drives)
			string sTemp = sRoot.TrimEnd( '\\', '/' ) + ".new";
			try {
				if( Directory.Exists( sTemp ) ) Directory.Delete( sTemp, true );
				Directory.CreateDirectory( sTemp );
				string sZip = Path.Combine( sTemp, "data.zip" );
				using( WebClient Web = _Client() ) {
					Web.DownloadFile( "https://codeload.github.com/" + REPOSITORY + "/zip/" + sNewest, sZip );
				}
				string sOut = Path.Combine( sTemp, "x" );
				ZipFile.ExtractToDirectory( sZip, sOut );
				// (the zip holds one folder, <repository>-<commit>)
				string sTop = Directory.GetDirectories( sOut ).FirstOrDefault() ?? sOut;
				string sWorlds = Path.Combine( sTop, "Worlds" );
				if( !Directory.Exists( sWorlds ) || !Directory.EnumerateFiles( sWorlds, "*.txt" ).Any() || !File.Exists( Path.Combine( sTop, "Tables", "pasmlayout.csv" ) ) ) {
					throw new InvalidDataException( "the download has no Worlds\\<world>.txt or Tables\\pasmlayout.csv" );
				}
				Directory.CreateDirectory( sRoot );
				foreach( string sPart in PARTS.Concat( OPTIONAL_PARTS ) ) {
					if( !Directory.Exists( Path.Combine( sTop, sPart ) ) ) continue;		// (an optional part the commit does not have: the copy here stays)
					string sDest = Path.Combine( sRoot, sPart ), sOld = sDest + ".old";
					if( Directory.Exists( sOld ) ) Directory.Delete( sOld, true );
					if( Directory.Exists( sDest ) ) Directory.Move( sDest, sOld );
					Directory.Move( Path.Combine( sTop, sPart ), sDest );
					if( Directory.Exists( sOld ) ) Directory.Delete( sOld, true );
				}
				File.WriteAllLines( sStamp, new[] { sNewest, "https://github.com/" + REPOSITORY + " (" + BRANCH + "), fetched " + DateTime.Now.ToString( "yyyy-MM-dd HH:mm" ) } );
				int nWorlds = Directory.EnumerateFiles( Path.Combine( sRoot, "Worlds" ), "*.txt" ).Count();
				return string.Format( "downloaded commit {0}: {1} world files and the tables.", _Short( sNewest ), nWorlds );
			} catch( Exception e ) {
				return bHaveData
					? string.Format( "download failed ({0}): using the copy already here.", e.Message )
					: string.Format( "download failed ({0}), and there is no copy here yet.", e.Message );
			} finally {
				try { if( Directory.Exists( sTemp ) ) Directory.Delete( sTemp, true ); } catch( Exception ) { }
			}
		}

		// The branch's newest commit (40 hex digits), from GitHub's API...
		static string _NewestCommit() {
			using( WebClient Web = _Client() ) {
				Web.Headers[HttpRequestHeader.Accept] = "application/vnd.github.sha";
				string s = Web.DownloadString( "https://api.github.com/repos/" + REPOSITORY + "/commits/" + BRANCH ).Trim();
				if( !Regex.IsMatch( s, "^[0-9a-fA-F]{40}$" ) ) {
					throw new InvalidDataException( "GitHub's answer is not a commit" );
				}
				return s;
			}
		}

		static WebClient _Client() {
			// (the .NET Framework leaves TLS 1.2, which GitHub requires, off by default)
			ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
			WebClient Web = new WebClient();
			Web.Headers[HttpRequestHeader.UserAgent] = "unpasm";
			return Web;
		}

		static string _Short( string sCommit ) { return sCommit.Length > 7 ? sCommit.Substring( 0, 7 ) : sCommit; }
	}
}
