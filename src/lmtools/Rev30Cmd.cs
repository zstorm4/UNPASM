// Rev30Cmd: lmtools mtx30, the animations of a master rebuilt as 30 fps sources (Rev30.cs), side by side on every core...
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 lmtools     Split from Rev30.cs (now in core\, for unpasm's animation step); -jobs, -maxwork, -hints, -usehints.
// 12/17/26 lmtools     -bonework (a step limit a bone), -thr (the thresholds tried), -bone (one bone, each start's result).
//////////////////////////////////////////////////////////////////////////////////////
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class Rev30Cmd {
		static readonly System.Globalization.CultureInfo _Inv = System.Globalization.CultureInfo.InvariantCulture;

		// mtx30 <mst> [names] [-out dir] [-v] [-effort n] [-jobs n] [-maxwork millions] [-hints file] [-usehints file or folder] [-fromsources dir]
		//   [-bonework millions] [-thr t,t,...] [-bone name]
		//   -maxwork m    an animation's search is given up after m million steps (default: no limit)
		//   -bonework m   a bone's search is given up after m million steps of its own (default: no limit)
		//   -hints f      what each search found written to f, a line an animation (AnimHints' format: Recovered Data\Animations)
		//   -usehints f   animations with a line in f (a file, or a folder of them) are built from it without searching; "none"
		//                 lines are searched all the same
		//   -fromsources d  animations with a 30 fps source in d (.mtx, and its .aid) are built with that source's left-out
		//                 frames and threshold, without searching (to turn sources this search found before into lines)
		public static int Run( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" );
			string[] asValued = { "-out", "-effort", "-jobs", "-maxwork", "-hints", "-usehints", "-fromsources", "-bonework", "-thr", "-bone", "-cands" };
			Func<string, string> Arg = s => { int i = Array.IndexOf( asArgs, s ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			string sOut = Arg( "-out" ), sHintsOut = Arg( "-hints" ), sHintsIn = Arg( "-usehints" ), sSources = Arg( "-fromsources" );
			if( Arg( "-effort" ) != null ) Rev30.Effort = Math.Max( 1, int.Parse( Arg( "-effort" ) ) );
			if( Arg( "-thr" ) != null ) Rev30._Thrs = Arg( "-thr" ).Split( ',' ).Select( t => float.Parse( t, _Inv ) ).ToArray();		// (the thresholds tried, in order)
			Rev30.DbgBone = Arg( "-bone" );
			if( Arg( "-cands" ) != null ) Rev30.CandCount = int.Parse( Arg( "-cands" ) );
			if( asArgs.Contains( "-nolen" ) ) Rev30.LenAllOn = false;		// (without the search for the scaled bones' one row length)
			Rev30.DbgLen = bVerbose;
			if( asArgs.Contains( "-noaxis" ) ) Rev30.AxisScale = false;		// (without the uneven-scale bones)
			Rev30.BoneWork = Arg( "-bonework" ) != null ? long.Parse( Arg( "-bonework" ) ) * 1000000 : 0;
			Rev30.MaxWork = Arg( "-maxwork" ) != null ? long.Parse( Arg( "-maxwork" ) ) * 1000000 : 0;
			int nJobs = Arg( "-jobs" ) != null ? Math.Max( 1, int.Parse( Arg( "-jobs" ) ) ) : Environment.ProcessorCount;
			List<string> Names = new List<string>();
			for( int i = 2; i < asArgs.Length; i++ ) {
				if( asValued.Contains( asArgs[i] ) ) i++; else if( !asArgs[i].StartsWith( "-" ) ) Names.Add( asArgs[i] );
			}
			AnimHints Hints = sHintsIn != null ? AnimHints.Load( sHintsIn ) : null;
			int nAnims = 0, nSame = 0, nBones = 0, nBonesOk = 0, nSearches = 0, nMisses = 0, nHinted = 0;
			var Why = new Dictionary<string, int>();
			var Lines = new SortedDictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			var HintLines = new SortedDictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			PasmMath.Intel = true;
			using( Mst Master = new Mst( asArgs[1] ) ) {
				// (read in turn: the master file is one stream; the biggest first, one to each core as it comes free)
				var Read = Master.Entries.Where( e => e.Ext == "mtx" && (Names.Count == 0 || Names.Any( n => string.Equals( n, e.Base, StringComparison.OrdinalIgnoreCase ) )) )
					.Select( e => Tuple.Create( e, Master.Read( e ) ) ).OrderByDescending( r => r.Item2.Length ).ThenBy( r => r.Item1.Name, StringComparer.OrdinalIgnoreCase ).ToList();
				if( sOut != null ) Directory.CreateDirectory( sOut );
				System.Threading.Tasks.Parallel.ForEach( System.Collections.Concurrent.Partitioner.Create( Read, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering ),
						new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = nJobs }, Rd => {
					MstEntry E = Rd.Item1;
					var sw = System.Diagnostics.Stopwatch.StartNew();
					XbAnim A = XbAnim.Read( Rd.Item2 );
					string sHint = Hints != null ? Hints.Find( Rd.Item2 ) : null;
					if( sSources != null && File.Exists( Path.Combine( sSources, E.Base + ".mtx" ) ) ) {
						string sAidIn = Path.Combine( sSources, E.Base + ".aid" );
						string sThr = File.Exists( sAidIn ) ? File.ReadAllLines( sAidIn ).Where( l => l.StartsWith( "threshold=" ) ).Select( l => l.Substring( 10 ).Trim() ).FirstOrDefault() : null;
						sHint = Rev30.HintOf( A, MtxFile.Read( File.ReadAllBytes( Path.Combine( sSources, E.Base + ".mtx" ) ) ), sThr != null ? float.Parse( sThr, _Inv ) : -1.0f );
					}
					Rev30.Rebuilt B = Rev30.Rebuild( A, sHint == AnimHints.NONE ? null : sHint );
					if( sOut != null && B.Mtx != null && B.Mtx.Bones.Count > 0 ) {
						File.WriteAllBytes( Path.Combine( sOut, E.Base + ".mtx" ), B.Mtx.Write() );
						string sAid = Path.Combine( sOut, E.Base + ".aid" );
						if( B.Aid.Length > 0 ) File.WriteAllText( sAid, B.Aid ); else if( File.Exists( sAid ) ) File.Delete( sAid );
					}
					lock( Why ) {
						nAnims++; nBones += B.Bones; nBonesOk += B.BonesOk; nSearches += B.KeySearches; nMisses += B.KeyMisses;
						if( B.Diff == null ) nSame++;
						if( B.FromHint ) nHinted++;
						HintLines[E.Base] = AnimHints.Line( E.Base, Rd.Item2, B.Hint );
						foreach( string sF in B.BoneFails ) {
							string f = sF.Substring( sF.IndexOf( ": " ) + 2 );
							string w = f.Split( ' ' )[0] + " " + System.Text.RegularExpressions.Regex.Replace( f, @"[-\d.]+", "#" ).Substring( Math.Min( 2, f.Length ) );
							int c; Why[w] = Why.TryGetValue( w, out c ) ? c + 1 : 1;
						}
						if( B.Diff != null && B.BoneFails.Count == 0 ) { string w = "anim " + System.Text.RegularExpressions.Regex.Replace( B.Diff.Split( ':' ).Last(), @"[-\d.]+", "#" ); int c; Why[w] = Why.TryGetValue( w, out c ) ? c + 1 : 1; }
						string sLine = string.Format( "{0}: {1} ({2}/{3} bones, total {4:R}, {5}-bit time{6}) {7} ms {8} steps{9}", E.Base, B.Diff ?? "SAME", B.BonesOk, B.Bones, A.TotalSecs, A.TimeBits,
							B.Threshold >= 0 ? ", threshold " + B.Threshold.ToString( _Inv ) : "", sw.ElapsedMilliseconds, B.Work, B.FromHint ? " (from its saved line)" : "" );
						if( bVerbose ) sLine += string.Concat( B.BoneFails.Select( f => "\r\n   " + f ) );
						Lines[E.Base] = sLine;
						if( bVerbose || Names.Count > 0 ) Console.Error.WriteLine( sLine.Split( '\r' )[0] );
					}
				} );
			}
			if( bVerbose || Names.Count > 0 ) foreach( string sLine in Lines.Values ) Console.WriteLine( sLine );
			if( sHintsOut != null ) File.WriteAllLines( sHintsOut, HintLines.Values );
			Console.WriteLine( "{0} of {1} animations compile back to retail{2}; bones {3} of {4}; key searches {5}, misses {6}", nSame, nAnims, nHinted > 0 ? " (" + nHinted + " from saved lines)" : "", nBonesOk, nBones, nSearches, nMisses );
			foreach( var kv in Why.OrderByDescending( kv => kv.Value ).ThenBy( kv => kv.Key, StringComparer.Ordinal ) ) Console.WriteLine( "  {0,5}  {1}", kv.Value, kv.Key );
			return 0;
		}
	}
}
