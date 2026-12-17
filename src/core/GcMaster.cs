//////////////////////////////////////////////////////////////////////////////////////
// GcMaster.cs - a GameCube master's files in the Xbox's layout.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm wrote the GameCube master from the same sources as the Xbox one, big-endian.  Mst.Read()
// hands every file of a GameCube master through here, and what comes out is what the rest of
// unpasm reads: little-endian, with the Xbox's records.  Which files are converted, and to what,
// follows from the master's signature and the file's extension alone.
//
//   .csv .sfb .fnt .fpr .cam .mtx   the same records: each number turned round in place (the
//                                   .mtx keeps its own alignment, which its pointers tell)
//   .gt                             a 40-byte header (48 on the Xbox) and 8-byte points of
//                                   interest (16): the file is laid out again
//   .tga                            a 32-byte header (128) and the GameCube's texel tiles:
//                                   turned into the Xbox's formats without loss (see _Tga)
//   .ape .wld                       GcMesh.cs
//   .sma                            the same bytes on both
//   .rdg and anything else          as it is
//
// A number is turned round once however many records point at it, and a pointer outside its file
// is an error, not a guess.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 unpasm      Created: GameCube masters.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;

namespace Unpasm {

	// A big-endian file being turned little-endian in place.  Each read turns its number round the first time and returns
	// its value; reading it again returns the same...
	class GcSwap {
		public byte[] A;
		bool[] _Done;

		// (bOnce false: a plain turn-round each time, for an array no record of which is read twice)
		public GcSwap( byte[] a, bool bOnce = true ) { A = a; if( bOnce ) _Done = new bool[a.Length]; }

		bool _Take( int n, int nBytes ) {
			if( n < 0 || n + nBytes > A.Length ) {
				throw new FormatException( string.Format( "a record at 0x{0:x} (+{1}) is outside the file ({2} bytes)", n, nBytes, A.Length ) );
			}
			if( _Done == null ) {
				return true;
			}
			if( _Done[n] ) {
				return false;
			}
			for( int i = 0; i < nBytes; i++ ) _Done[n + i] = true;
			return true;
		}

		public uint U32( int n ) {
			if( _Take( n, 4 ) ) Array.Reverse( A, n, 4 );
			return Bin.U32( A, n );
		}
		public int U16( int n ) {
			if( _Take( n, 2 ) ) Array.Reverse( A, n, 2 );
			return Bin.U16( A, n );
		}
		public float F32( int n ) { U32( n ); return Bin.F32( A, n ); }
		public int At( int n ) { return (int)U32( n ); }		// (a pointer, as the offset it is stored as)
		public void U32s( int n, int nCount ) { for( int i = 0; i < nCount; i++ ) U32( n + i * 4 ); }
		public void U16s( int n, int nCount ) { for( int i = 0; i < nCount; i++ ) U16( n + i * 2 ); }
	}

	static partial class GcMaster {

		// One file of a GameCube master, as the Xbox's would be...
		public static byte[] ToXbox( MstEntry Entry, byte[] a ) {
			switch( Entry.Ext ) {
			case "csv": { GcSwap S = new GcSwap( a ); GameData( S, 0 ); return a; }
			case "sfb": _Sfb( new GcSwap( a ) ); return a;
			case "fnt": _Fnt( new GcSwap( a ) ); return a;
			case "fpr": _Fpr( new GcSwap( a ) ); return a;
			case "cam": _Cam( new GcSwap( a ) ); return a;
			case "mtx": _Mtx( new GcSwap( a ) ); return a;
			case "gt":  return _Gt( new GcSwap( a ) );
			case "tga": return _Tga( a );
			case "ape": return GcMesh.Ape( a );
			case "wld": return GcMesh.World( a );
			default:    return a;
			}
		}

		// Game data (FDataGamFile_*: a .csv, or a world object's properties): header 16, tables of 16, fields of 12, offsets
		// from the header; a field is a string, a number or a wide string...
		public static void GameData( GcSwap S, int nBase ) {
			S.U32( nBase );
			int nTables = (int)S.U32( nBase + 4 ), nTableArray = nBase + S.At( nBase + 8 );
			S.U32( nBase + 12 );
			for( int t = 0; t < nTables; t++ ) {
				int n = nTableArray + t * 16;
				S.U32( n ); S.U32( n + 4 );
				int nFields = S.U16( n + 8 );
				S.U16( n + 10 );
				int nFieldArray = nBase + S.At( n + 12 );
				for( int f = 0; f < nFields; f++ ) {
					int m = nFieldArray + f * 12;
					uint nType = S.U32( m ), nValue = S.U32( m + 4 ), nLen = S.U32( m + 8 );
					if( nType == 2 ) {
						S.U16s( nBase + (int)nValue, (int)nLen );
					}
				}
			}
		}

		// A sound effect bank: {name, handle, effects, sequences, key}, sequences of 16, commands of 8, a play command of 20...
		static void _Sfb( GcSwap S ) {
			S.U32s( 0, 5 );
			int nFx = (int)Bin.U32( S.A, 8 ), nSeqs = (int)Bin.U32( S.A, 12 );
			for( int i = 0; i < nFx; i++ ) {
				int n = nSeqs + i * 16;
				S.U32s( n, 4 );
				int nCmds = (int)Bin.U32( S.A, n + 4 ), nCmdArray = (int)Bin.U32( S.A, n + 8 );
				for( int c = 0; c < nCmds; c++ ) {
					int nData = (int)S.U32( nCmdArray + c * 8 + 4 );
					S.U32( nCmdArray + c * 8 );
					if( nData != 0 ) {
						S.U32s( nData, 5 );
					}
				}
			}
		}

		// A font (FDataFntFile_Font_t): six measures, the bucket table, the letters of 52...
		static void _Fnt( GcSwap S ) {
			S.U32( 0 );
			S.U32s( 40, 6 );
			S.U16s( 64, 256 );
			int nBucketLetters = S.U16( 576 ), nLetters = S.U16( 578 ), nBuckets = S.A[580];
			S.U32s( 584, 5 );
			S.U16s( (int)Bin.U32( S.A, 584 ), nBuckets * 2 );
			S.U16s( (int)Bin.U32( S.A, 588 ), nBucketLetters * 2 );
			S.U32s( (int)Bin.U32( S.A, 592 ), nLetters * 13 );
		}

		// A particle definition: 32-bit numbers but for its three 16-character names...
		static void _Fpr( GcSwap S ) {
			for( int n = 0; n + 4 <= S.A.Length; n += 4 ) {
				if( Array.Exists( _FPR_NAMES, k => n >= k && n < k + 16 ) ) continue;
				S.U32( n );
			}
		}
		static readonly int[] _FPR_NAMES = { 720, 1080, 1104 };		// (the texture's, the corona texture's, the sound effect's: particle struct version 8)

		// A camera animation: its name, then counts (16-bit) and seven arrays...
		static void _Cam( GcSwap S ) {
			S.U32s( 16, 2 );
			S.U16s( 24, 5 );
			S.U32s( 36, 7 );
			int nF = Bin.U16( S.A, 26 ), nT = Bin.U16( S.A, 28 ), nO = Bin.U16( S.A, 30 ), nTimes = Bin.U16( S.A, 32 );
			Func<int, int> At = n => (int)Bin.U32( S.A, n );
			S.U32s( At( 36 ), nTimes );
			S.U16s( At( 40 ), nF ); S.U16s( At( 44 ), nT ); S.U16s( At( 48 ), nO );
			S.U32s( At( 52 ), nF ); S.U32s( At( 56 ), nT * 3 ); S.U32s( At( 60 ), nO * 4 );
		}

		// An animation (XbAnim): bones of 36, each with scale, translation and orientation keys, whose times are bytes, 16-bit or
		// floats and whose values 16-bit or floats, by the animation's flags...
		static void _Mtx( GcSwap S ) {
			int nFlags = S.U16( 16 ), nBones = S.U16( 18 );
			S.U32s( 20, 3 );
			int nBoneAt = (int)Bin.U32( S.A, 28 );
			for( int i = 0; i < nBones; i++ ) {
				int n = nBoneAt + i * 36;
				S.U32( n );
				S.U16s( n + 4, 3 );
				S.U32s( n + 12, 6 );
				int[] anDim = { 1, 3, 4 };
				for( int c = 0; c < 3; c++ ) {
					int nKeys = Bin.U16( S.A, n + 4 + c * 2 ), nTimes = (int)Bin.U32( S.A, n + 12 + c * 4 ), nData = (int)Bin.U32( S.A, n + 24 + c * 4 );
					if( (nFlags & XbAnim.FLAG_8BIT_SECS) != 0 ) {
						// (bytes)
					} else if( (nFlags & XbAnim.FLAG_16BIT_SECS) != 0 ) {
						S.U16s( nTimes, nKeys );
					} else {
						S.U32s( nTimes, nKeys );
					}
					if( (c == 1 && (nFlags & XbAnim.FLAG_COMP_T) != 0) || (c == 2 && (nFlags & XbAnim.FLAG_COMP_O) != 0) ) {
						S.U16s( nData, nKeys * anDim[c] );
					} else {
						S.U32s( nData, nKeys * anDim[c] );
					}
				}
			}
		}

		// An AI graph: 128-byte vertices as the Xbox's; its header is 8 bytes shorter and a point of interest 8 bytes, not 16...
		const int _GT_HEADER = 40, _GT_XB_HEADER = 48, _GT_VERT = 128, _GT_POI = 8, _GT_XB_POI = 16;
		static byte[] _Gt( GcSwap S ) {
			byte[] a = S.A;
			S.U16s( 0, 5 );
			int nVerts = Bin.U16( a, 0 ), nPoi = Bin.U16( a, 2 );
			for( int v = 0; v < nVerts; v++ ) {
				int n = _GT_HEADER + v * _GT_VERT;
				S.U32s( n, 6 );
				for( int e = 0; e < 5; e++ ) {
					S.U16s( n + 28 + e * 20, 2 );
					S.U32s( n + 28 + e * 20 + 4, 3 );
				}
			}
			int nPoiAt = _GT_HEADER + nVerts * _GT_VERT, nRest = nPoiAt + nPoi * _GT_POI;
			for( int p = 0; p < nPoi; p++ ) {
				S.U16s( nPoiAt + p * _GT_POI, 2 );
			}
			if( nRest > a.Length ) {
				throw new FormatException( "its size isn't what its counts give" );
			}
			byte[] o = new byte[a.Length + (_GT_XB_HEADER - _GT_HEADER) + nPoi * (_GT_XB_POI - _GT_POI)];
			Array.Copy( a, 0, o, 0, 10 );			// (the rest of the header is the game's own pointers)
			Array.Copy( a, _GT_HEADER, o, _GT_XB_HEADER, nVerts * _GT_VERT );
			int nTo = _GT_XB_HEADER + nVerts * _GT_VERT;
			for( int p = 0; p < nPoi; p++, nTo += _GT_XB_POI ) {
				Array.Copy( a, nPoiAt + p * _GT_POI, o, nTo, _GT_POI );
			}
			Array.Copy( a, nRest, o, nTo, a.Length - nRest );
			return o;
		}
	}
}
