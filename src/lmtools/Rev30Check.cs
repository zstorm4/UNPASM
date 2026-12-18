// Rev30Check: mtxcheck, a folder of .mtx sources checked against a master: does unpasm's port of pasm compile each to the
// master's entry, are its frames on the exporter's 1/30 s grid, and is every matrix a rotation (or a mirrored one)...
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 lmtools     Created.
// 12/17/26 lmtools     -auto (the entry's own flags, each threshold); -bones (each shared bone alone, and its matrices' form).
//////////////////////////////////////////////////////////////////////////////////////
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class Rev30Check {
		static readonly System.Globalization.CultureInfo _Inv = System.Globalization.CultureInfo.InvariantCulture;

		// mtxcheck <mst> <folder of .mtx (+ .aid)> [-v] [-auto] [-bones [-thr t]]
		public static int Run( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" );
			int nFiles = 0, nSame = 0, nDiff = 0, nNoEntry = 0, nOffGrid = 0, nMirrorFiles = 0, nBadRot = 0, nFramesAll = 0;
			double fWorstAll = 0;
			PasmMath.Intel = true;
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( string sFile in Directory.GetFiles( asArgs[2], "*.mtx" ).OrderBy( s => s, StringComparer.OrdinalIgnoreCase ) ) {
					string sBase = Path.GetFileNameWithoutExtension( sFile ).ToLowerInvariant();
					MtxFile Src = MtxFile.Read( File.ReadAllBytes( sFile ) );
					string sAid = Path.ChangeExtension( sFile, ".aid" );
					string sAidText = File.Exists( sAid ) ? File.ReadAllText( sAid ) : "";
					PasmAnimOptions O = new PasmAnimOptions { CompressAnim = !sAidText.Contains( "anim_compress=0" ), CompressTime = !sAidText.Contains( "time_compress=0" ) };
					System.Text.RegularExpressions.Match mT = System.Text.RegularExpressions.Regex.Match( sAidText, @"threshold=([0-9.]+)" );
					if( mT.Success ) {
						O.Threshold = Math.Max( 0.0f, Math.Min( 45.0f, float.Parse( mT.Groups[1].Value, _Inv ) ) );
					}
					nFiles++;
					string sErr, sVerdict;
					XbAnim Y = PasmAnim.Compile( Src, O, out sErr );
					MstEntry E = Master.Find( sBase + ".mtx" );
					XbAnim A = E != null ? XbAnim.Read( Master.Read( E ) ) : null;
					if( A == null ) {
						sVerdict = "NOENTRY"; nNoEntry++;
					} else if( Y == null ) {
						sVerdict = "DIFF doesn't compile: " + sErr; nDiff++;
					} else {
						string sDiff = PasmAnim.Differs( Y, A );
						// -auto: the master's own compression flags, and each threshold the rebuild tries, until one gives the entry...
						if( sDiff != null && asArgs.Contains( "-auto" ) ) {
							foreach( float t in new[] { -1.0f, 0.0f, 0.5f, 0.25f, 1.0f, 1.5f, 2.0f, 3.0f, 5.0f } ) {
								XbAnim Y2 = PasmAnim.Compile( Src, new PasmAnimOptions { CompressAnim = A.CompO, CompressTime = A.TimeBits != 32, Threshold = t }, out sErr );
								string sD2 = Y2 == null ? sErr : PasmAnim.Differs( Y2, A );
								if( sD2 == null ) { sDiff = null; sBase += " (threshold " + t.ToString( _Inv ) + ")"; break; }
								if( t == -1.0f || t == 0.0f ) sDiff += " | at " + t.ToString( _Inv ) + ": " + sD2;
							}
						}
						if( sDiff == null ) { sVerdict = "SAME"; nSame++; } else { sVerdict = "DIFF " + sDiff; nDiff++; }
					}
					// The source itself: frame times, rotations, mirrors, scale...
					float fTotal = Src.Bones.Where( b => b.Frames.Count > 0 ).Select( b => b.Frames[b.Frames.Count - 1].Secs ).DefaultIfEmpty( 0 ).Max();
					HashSet<int> GridBits = new HashSet<int>( Rev30.Grid( fTotal ).Select( t => Rev30.Bits( t ) ) );
					int nOff = 0, nFrames = 0, nBad = 0;
					double fWorst = 0, fSMin = double.MaxValue, fSMax = 0;
					List<string> Mirrored = new List<string>();
					foreach( MtxBone B in Src.Bones ) {
						int nNeg = 0;
						foreach( MtxFrame F in B.Frames ) {
							nFrames++;
							if( !GridBits.Contains( Rev30.Bits( F.Secs ) ) ) nOff++;
							float[] m = F.M;
							double fDev = Rev30.RotDev( m );
							fWorst = Math.Max( fWorst, fDev );
							if( fDev > 1e-5 ) nBad++;
							double fDet = (double)m[0] * ((double)m[4] * m[8] - (double)m[5] * m[7]) - (double)m[1] * ((double)m[3] * m[8] - (double)m[5] * m[6]) + (double)m[2] * ((double)m[3] * m[7] - (double)m[4] * m[6]);
							if( fDet < 0 ) nNeg++;
							double fLen = Math.Sqrt( (double)m[0] * m[0] + (double)m[1] * m[1] + (double)m[2] * m[2] );
							fSMin = Math.Min( fSMin, fLen ); fSMax = Math.Max( fSMax, fLen );
						}
						if( nNeg > 0 ) {
							// (the master's own keys of the bone: a mirror's are far from unit length)
							string sLen = "";
							XbAnimBone X = A != null ? A.Bones.FirstOrDefault( b => b.Name == B.Name ) : null;
							if( X != null ) {
								var Lens = X.O.Val.Select( q => Math.Sqrt( (double)q[0] * q[0] + (double)q[1] * q[1] + (double)q[2] * q[2] + (double)q[3] * q[3] ) ).ToList();
								sLen = string.Format( _Inv, " |q| {0:F4}..{1:F4}", Lens.Min(), Lens.Max() );
							}
							Mirrored.Add( B.Name + "(" + nNeg + "/" + B.Frames.Count + sLen + ")" );
						}
					}
					// -bones: each bone the source and the entry share, compiled alone with the entry's settings, and its matrices' form...
					if( asArgs.Contains( "-bones" ) && A != null ) {
						float fThrB = -1.0f; int iT = Array.IndexOf( asArgs, "-thr" ); if( iT > 0 ) fThrB = float.Parse( asArgs[iT + 1], _Inv );
						float fTolB = PasmAnim.Tolerance( new PasmAnimOptions { Threshold = fThrB } );
						foreach( MtxBone B in Src.Bones ) {
							XbAnimBone X = A.Bones.FirstOrDefault( b => b.Name == B.Name );
							if( X == null ) { Console.WriteLine( "      {0}: not in the entry", B.Name ); continue; }
							XbAnimBone Yb = PasmAnim.CompileBone( B, A.CompT, A.CompO, fTolB, A.TimeBits, A.TotalSecs );
							Func<AnimChannel, AnimChannel, string> Cmp = ( c, d ) => {
								if( c.Unit.Length != d.Unit.Length ) return c.Unit.Length + "/" + d.Unit.Length + " keys";
								for( int k = 0; k < c.Unit.Length; k++ ) {
									if( c.Unit[k] != d.Unit[k] ) return "key " + k + " time";
									if( c.Fixed != null && d.Fixed != null ? !c.Fixed[k].SequenceEqual( d.Fixed[k] ) : !c.Val[k].Select( v => Rev30.Bits( v ) ).SequenceEqual( d.Val[k].Select( v => Rev30.Bits( v ) ) ) ) return "key " + k + " value";
								}
								return "same";
							};
							double[] lo = { 9e9, 9e9, 9e9 }, hi = { 0, 0, 0 }; double dDetLo = 9e9, dDetHi = -9e9, dSkew = 0;
							foreach( MtxFrame F in B.Frames ) {
								float[] m = F.M;
								for( int r = 0; r < 3; r++ ) { double l = Math.Sqrt( (double)m[3 * r] * m[3 * r] + (double)m[3 * r + 1] * m[3 * r + 1] + (double)m[3 * r + 2] * m[3 * r + 2] ); lo[r] = Math.Min( lo[r], l ); hi[r] = Math.Max( hi[r], l ); }
								double fDet = (double)m[0] * ((double)m[4] * m[8] - (double)m[5] * m[7]) - (double)m[1] * ((double)m[3] * m[8] - (double)m[5] * m[6]) + (double)m[2] * ((double)m[3] * m[7] - (double)m[4] * m[6]);
								dDetLo = Math.Min( dDetLo, fDet ); dDetHi = Math.Max( dDetHi, fDet );
								dSkew = Math.Max( dSkew, Math.Abs( (double)m[0] * m[3] + (double)m[1] * m[4] + (double)m[2] * m[5] ) ); dSkew = Math.Max( dSkew, Math.Abs( (double)m[0] * m[6] + (double)m[1] * m[7] + (double)m[2] * m[8] ) ); dSkew = Math.Max( dSkew, Math.Abs( (double)m[3] * m[6] + (double)m[4] * m[7] + (double)m[5] * m[8] ) );
							}
							Console.WriteLine( string.Format( _Inv, "      {0}: O {1}, T {2}, S {3} | {4} frames, row lengths {5:F5}..{6:F5} / {7:F5}..{8:F5} / {9:F5}..{10:F5}, det {11:E3}..{12:E3}, rows' dot products up to {13:E2}", B.Name, Cmp( Yb.O, X.O ), Cmp( Yb.T, X.T ), Cmp( Yb.S, X.S ), B.Frames.Count, lo[0], hi[0], lo[1], hi[1], lo[2], hi[2], dDetLo, dDetHi, dSkew ) );
						}
					}
					nOffGrid += nOff; nBadRot += nBad; nFramesAll += nFrames; fWorstAll = Math.Max( fWorstAll, fWorst );
					if( Mirrored.Count > 0 ) nMirrorFiles++;
					Console.WriteLine( string.Format( _Inv, "{0,-12} {1} | bones {2} frames {3} offgrid {4} badrot {5} worstdev {6:E2} scale {7:F6}..{8:F6}{9}", sBase, sVerdict, Src.Bones.Count, nFrames, nOff, nBad, fWorst, fSMin, fSMax,
						Mirrored.Count > 0 ? " mirrored: " + string.Join( ", ", Mirrored ) : "" ) );
					// (and the master's bones with keys far from unit length that the source does not mirror)
					if( bVerbose && A != null ) {
						foreach( XbAnimBone X in A.Bones ) {
							double fMin = X.O.Val.Min( q => Math.Sqrt( (double)q[0] * q[0] + (double)q[1] * q[1] + (double)q[2] * q[2] + (double)q[3] * q[3] ) );
							if( fMin < 0.99 && !Mirrored.Any( s => s.StartsWith( X.Name + "(" ) ) ) Console.WriteLine( string.Format( _Inv, "   {0}: master |q| down to {1:F4}, not mirrored in the source", X.Name, fMin ) );
						}
					}
				}
			}
			Console.WriteLine( string.Format( _Inv, "{0} sources: {1} SAME in the port, {2} DIFF, {3} without an entry; frames {4}, off the 1/30 grid {5}, not a rotation (dev > 1e-5) {6}, worst dev {7:E2}; files with a mirrored bone {8}",
				nFiles, nSame, nDiff, nNoEntry, nFramesAll, nOffGrid, nBadRot, fWorstAll, nMirrorFiles ) );
			return 0;
		}
	}
}
