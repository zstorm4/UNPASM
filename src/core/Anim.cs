//////////////////////////////////////////////////////////////////////////////////////
// Anim.cs - bone animations: the Max exporter's .mtx, pasm's compiled FAnim_t, and the
// way from one to the other and back.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Source (.mtx, Plug/max/ape_export SceneExport.cpp, fdata.h): FData_MtxFileHeader_t
// (nNumBones, nDataType 0), nNumBones FData_MtxFileBone_t (32-char name, nNumFrames,
// nFrameArrayOffset), then each bone's FData_MtxFileMatrix_t (fStartingSecs, CFMtx43 =
// right, up, front, pos).  The exporter samples every 1/30 s (160 ticks of 4800) from the
// animation range's start to its end (a partial last frame when the range doesn't end on
// a 1/30 s step), leaving out frames that didn't change (it repeats the last kept one
// before motion starts again).  A matrix holds rotation, translation and uniform scale.
//
// Compiled (ConvertMtxFiles.cpp CompressAnimationData(), fanim.h): FAnim_t, FAnimBone_t[],
// the names, then all scale keys (f32), translation keys (s16 x3 at 1/256 when every
// position fits in +-128, else f32 x3), orientation keys (s16 x4 at 1/16384 unless
// anim_compress=0, else f32 x4 on 16 bytes), then the key times as u8 (x128 of the whole
// animation), u16 (x32768) or f32 (unit).  A key is kept where the channel isn't linear
// from the last kept key to the next frame (translation: their 1/256 values differ;
// orientation: the last key and the slerp to the next frame differ by more than the
// threshold; scale: exact).  Bones with fewer than 2 frames are left out.
//
// Back (Decompile()): frames every 1/30 s, each channel interpolated from its keys
// (lerp, slerp), the fixed-point keys put back at the middle of the range that rounds to
// them (pasm's (s16)(v*K + 0.5) truncates toward zero, so a negative n came from
// (n-1.5, n-0.5]), each orientation normalized (pasm's approximate rsqrtss leaves them
// ~0.02% short).  The result is an exporter-style .mtx for pasm to compile again.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
// 12/11/26 unpasm      One source for unpasm and lmtools: AnimDecompile.Decompile and MtxFile.Read (lmtools' commands) behind LMTOOLS.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Unpasm {

	//==================================================================================
	// The Max exporter's .mtx
	//==================================================================================

	class MtxFrame {
		public float Secs;
		public float[] M = new float[12];		// right, up, front, pos
	}

	class MtxBone {
		public string Name;
		public List<MtxFrame> Frames = new List<MtxFrame>();
	}

	class MtxFile {
		public const int BONENAME_LEN = 32;		// FDATA_BONENAME_LEN + 1
		public const int BONE_BYTES = BONENAME_LEN + 8;
		public const int FRAME_BYTES = 52;

		public List<MtxBone> Bones = new List<MtxBone>();
#if LMTOOLS

		public static MtxFile Read( byte[] a ) {
			MtxFile Mtx = new MtxFile();
			uint nBones = Bin.U32( a, 0 );
			if( Bin.U32( a, 4 ) != 0 ) {
				throw new InvalidDataException( "Not a matrix .mtx file." );
			}
			for( int i = 0; i < nBones; i++ ) {
				int n = 8 + i * BONE_BYTES;
				MtxBone Bone = new MtxBone();
				Bone.Name = Bin.Str( a, n, BONENAME_LEN );
				uint nFrames = Bin.U32( a, n + BONENAME_LEN );
				int nAt = (int)Bin.U32( a, n + BONENAME_LEN + 4 );
				for( int k = 0; k < nFrames; k++, nAt += FRAME_BYTES ) {
					MtxFrame Frame = new MtxFrame();
					Frame.Secs = Bin.F32( a, nAt );
					for( int j = 0; j < 12; j++ ) {
						Frame.M[j] = Bin.F32( a, nAt + 4 + j * 4 );
					}
					Bone.Frames.Add( Frame );
				}
				Mtx.Bones.Add( Bone );
			}
			return Mtx;
		}
#endif

		// As the exporter lays it out: header, bones, then each bone's frames in order...
		public byte[] Write() {
			BinWriter W = new BinWriter();
			W.U32( (uint)Bones.Count );
			W.U32( 0 );
			int nAt = 8 + Bones.Count * BONE_BYTES;
			foreach( MtxBone Bone in Bones ) {
				W.Str( Bone.Name, BONENAME_LEN );
				W.U32( (uint)Bone.Frames.Count );
				W.U32( (uint)nAt );
				nAt += Bone.Frames.Count * FRAME_BYTES;
			}
			foreach( MtxBone Bone in Bones ) {
				foreach( MtxFrame Frame in Bone.Frames ) {
					W.F32( Frame.Secs );
					for( int j = 0; j < 12; j++ ) {
						W.F32( Frame.M[j] );
					}
				}
			}
			return W.ToArray();
		}
	}

	//==================================================================================
	// pasm's compiled animation
	//==================================================================================

	class AnimChannel {
		public int[] Unit;			// As stored: u8/u16 units, or the f32's bits
		public float[] Secs;		// Decoded
		public int[][] Fixed;		// s16 values when compressed (else null)
		public float[][] Val;		// Decoded (n / K), or the floats
	}

	class XbAnimBone {
		public string Name;
		public AnimChannel S, T, O;
	}

	class XbAnim {
		public const int FLAG_COMP_T = 0x01, FLAG_COMP_O = 0x02, FLAG_8BIT_SECS = 0x10, FLAG_16BIT_SECS = 0x20, FLAG_8BIT_FRAMECOUNT = 0x40;
		public const float T_SCALE = 256.0f, O_SCALE = 16384.0f;

		public string Name;
		public int Flags;
		public float TotalSecs;
		public List<XbAnimBone> Bones = new List<XbAnimBone>();

		public int TimeBits { get { return (Flags & FLAG_8BIT_SECS) != 0 ? 8 : (Flags & FLAG_16BIT_SECS) != 0 ? 16 : 32; } }
		public bool CompT { get { return (Flags & FLAG_COMP_T) != 0; } }
		public bool CompO { get { return (Flags & FLAG_COMP_O) != 0; } }

		public static XbAnim Read( byte[] a ) {
			XbAnim Anim = new XbAnim();
			Anim.Name = Bin.Str( a, 0, 16 );
			Anim.Flags = Bin.U16( a, 16 );
			int nBones = Bin.U16( a, 18 );
			Anim.TotalSecs = Bin.F32( a, 20 );
			int nBoneAt = (int)Bin.U32( a, 28 );
			for( int i = 0; i < nBones; i++ ) {
				int n = nBoneAt + i * 36;
				XbAnimBone Bone = new XbAnimBone();
				Bone.Name = Bin.Str( a, (int)Bin.U32( a, n ), 64 );
				int nS = Bin.U16( a, n + 4 ), nT = Bin.U16( a, n + 6 ), nO = Bin.U16( a, n + 8 );
				Bone.S = Anim._Channel( a, nS, (int)Bin.U32( a, n + 12 ), (int)Bin.U32( a, n + 24 ), 1, false, 1.0f );
				Bone.T = Anim._Channel( a, nT, (int)Bin.U32( a, n + 16 ), (int)Bin.U32( a, n + 28 ), 3, Anim.CompT, T_SCALE );
				Bone.O = Anim._Channel( a, nO, (int)Bin.U32( a, n + 20 ), (int)Bin.U32( a, n + 32 ), 4, Anim.CompO, O_SCALE );
				Anim.Bones.Add( Bone );
			}
			return Anim;
		}

		AnimChannel _Channel( byte[] a, int nCount, int nTimeAt, int nDataAt, int nDim, bool bFixed, float fScale ) {
			AnimChannel C = new AnimChannel();
			C.Unit = new int[nCount];
			C.Secs = new float[nCount];
			C.Val = new float[nCount][];
			if( bFixed ) {
				C.Fixed = new int[nCount][];
			}
			int nTimeBits = TimeBits;
			for( int k = 0; k < nCount; k++ ) {
				if( nTimeBits == 8 ) {
					C.Unit[k] = a[nTimeAt + k];
					C.Secs[k] = C.Unit[k] * TotalSecs / 128.0f;
				} else if( nTimeBits == 16 ) {
					C.Unit[k] = Bin.U16( a, nTimeAt + k * 2 );
					C.Secs[k] = C.Unit[k] * TotalSecs / 32768.0f;
				} else {
					C.Unit[k] = Bin.S32( a, nTimeAt + k * 4 );
					C.Secs[k] = Bin.F32( a, nTimeAt + k * 4 ) * TotalSecs;
				}
				C.Val[k] = new float[nDim];
				if( bFixed ) {
					C.Fixed[k] = new int[nDim];
					for( int j = 0; j < nDim; j++ ) {
						C.Fixed[k][j] = Bin.S16( a, nDataAt + (k * nDim + j) * 2 );
						C.Val[k][j] = C.Fixed[k][j] / fScale;
					}
				} else {
					// Uncompressed orientation keys are CFQuatA's (16 bytes); the rest packed...
					int nStride = nDim * 4;
					for( int j = 0; j < nDim; j++ ) {
						C.Val[k][j] = Bin.F32( a, nDataAt + k * nStride + j * 4 );
					}
				}
			}
			return C;
		}

		// The middle of the values that (s16)(v*K + 0.5) turns into n (0 stays 0: it's
		// nearly always an exact zero, e.g. a rotation about one axis)...
		public static float FixedCenter( int n, float fScale ) {
			return (n > 0 ? n : n < 0 ? n - 1.0f : 0.0f) / fScale;
		}
	}

	//==================================================================================
	// Quaternions, as fmath_quat (x, y, z, w; Fang's row-vector matrices)
	//==================================================================================

	static class FQuat {
		public static void ToMtx( float[] q, float fScale, float[] m, int nAt ) {
			float x = q[0], y = q[1], z = q[2], w = q[3];
			float f2 = 2.0f * fScale;
			float f2X = f2 * x, f2Y = f2 * y, f2Z = f2 * z;
			float f2WX = f2X * w, f2WY = f2Y * w, f2WZ = f2Z * w;
			float f2XX = f2X * x, f2XY = f2Y * x, f2XZ = f2Z * x;
			float f2YY = f2Y * y, f2YZ = f2Z * y, f2ZZ = f2Z * z;
			m[nAt + 0] = fScale - (f2YY + f2ZZ); m[nAt + 1] = f2XY + f2WZ; m[nAt + 2] = f2XZ - f2WY;
			m[nAt + 3] = f2XY - f2WZ; m[nAt + 4] = fScale - (f2XX + f2ZZ); m[nAt + 5] = f2YZ + f2WX;
			m[nAt + 6] = f2XZ + f2WY; m[nAt + 7] = f2YZ - f2WX; m[nAt + 8] = fScale - (f2XX + f2YY);
		}

		public static float Dot( float[] a, float[] b ) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]; }

		public static float[] Normalized( float[] q ) {
			float f = (float)Math.Sqrt( Dot( q, q ) );
			return new float[] { q[0] / f, q[1] / f, q[2] / f, q[3] / f };
		}

		// CFQuatA::ReceiveSlerpOf() with exact math...
		public static float[] Slerp( float fUnit, float[] q0, float[] q1 ) {
			float fCos = Dot( q0, q1 );
			if( fCos > 1.0f ) { fCos = 1.0f; } else if( fCos < -1.0f ) { fCos = -1.0f; }
			float fTemp = 1.0f - fCos * fCos;
			float fScale0, fScale1;
			if( fTemp > 0.0001f ) {
				float fSin = (float)Math.Sqrt( fTemp );
				float fRadians = (float)Math.Atan2( fSin, Math.Abs( fCos ) );
				float fScaled = fRadians * fUnit;
				fScale0 = (float)Math.Sin( fRadians - fScaled ) / fSin;
				fScale1 = (float)Math.Sin( fScaled ) / fSin;
			} else {
				fScale0 = 1.0f - fUnit;
				fScale1 = fUnit;
			}
			if( fCos < 0.0f ) {
				fScale1 = -fScale1;
			}
			return new float[] { fScale0 * q0[0] + fScale1 * q1[0], fScale0 * q0[1] + fScale1 * q1[1], fScale0 * q0[2] + fScale1 * q1[2], fScale0 * q0[3] + fScale1 * q1[3] };
		}
	}

	//==================================================================================
	// Compiled -> source
	//==================================================================================

	static class AnimDecompile {
		public const float FRAME_SECS = 160.0f * (1.0f / 4800.0f);	// The exporter's step: 160 ticks

#if LMTOOLS
		// The exporter's frame times for an animation of fTotal seconds...
		public static List<float> FrameTimes( float fTotal ) {
			List<float> Times = new List<float>();
			int nSteps = (int)Math.Floor( fTotal * 30.0f + 0.001f );
			for( int k = 0; k <= nSteps; k++ ) {
				Times.Add( (float)(k * 160) * (1.0f / 4800.0f) );
			}
			float fLast = Times[Times.Count - 1];
			if( fLast != fTotal ) {
				if( Math.Abs( fLast - fTotal ) < 0.0005f ) {
					Times[Times.Count - 1] = fTotal;		// The same frame, rounded another way
				} else {
					Times.Add( fTotal );					// A partial last frame
				}
			}
			return Times;
		}

		static int _Find( float[] Secs, float t ) {
			int k = 0;
			while( k + 2 < Secs.Length && Secs[k + 1] <= t ) {
				k++;
			}
			return k;
		}

		// The key values as the source most likely had them (fixed point at the middle of its range)...
		static float[] _KeyVal( AnimChannel C, int k, float fScale ) {
			if( C.Fixed == null ) {
				return C.Val[k];
			}
			float[] v = new float[C.Fixed[k].Length];
			for( int j = 0; j < v.Length; j++ ) {
				v[j] = XbAnim.FixedCenter( C.Fixed[k][j], fScale );
			}
			return v;
		}

		// Key times as frame times: each key's time is the frame time it was compiled from...
		static float[] _KeySecs( XbAnim Anim, AnimChannel C, List<float> Times ) {
			float[] Secs = new float[C.Unit.Length];
			for( int k = 0; k < Secs.Length; k++ ) {
				float fBest = C.Secs[k], fBestErr = float.MaxValue;
				foreach( float t in Times ) {
					float fErr = Math.Abs( t - C.Secs[k] );
					if( fErr < fBestErr ) {
						fBestErr = fErr;
						fBest = t;
					}
				}
				Secs[k] = fBest;
			}
			return Secs;
		}

		public static MtxFile Decompile( XbAnim Anim ) {
			List<float> Times = FrameTimes( Anim.TotalSecs );
			MtxFile Mtx = new MtxFile();
			foreach( XbAnimBone XBone in Anim.Bones ) {
				MtxBone Bone = new MtxBone();
				Bone.Name = XBone.Name;
				float[] SSecs = _KeySecs( Anim, XBone.S, Times ), TSecs = _KeySecs( Anim, XBone.T, Times ), OSecs = _KeySecs( Anim, XBone.O, Times );
				float[][] SVal = new float[SSecs.Length][], TVal = new float[TSecs.Length][], OVal = new float[OSecs.Length][];
				for( int k = 0; k < SSecs.Length; k++ ) { SVal[k] = _KeyVal( XBone.S, k, 1.0f ); }
				for( int k = 0; k < TSecs.Length; k++ ) { TVal[k] = _KeyVal( XBone.T, k, XbAnim.T_SCALE ); }
				for( int k = 0; k < OSecs.Length; k++ ) { OVal[k] = FQuat.Normalized( _KeyVal( XBone.O, k, XbAnim.O_SCALE ) ); }

				foreach( float t in Times ) {
					MtxFrame Frame = new MtxFrame();
					Frame.Secs = t;
					float fScale = _Interp( SSecs, SVal, t )[0];
					float[] p = _Interp( TSecs, TVal, t );
					float[] q;
					int k = _Find( OSecs, t );
					if( t <= OSecs[0] ) {
						q = OVal[0];
					} else if( t >= OSecs[OSecs.Length - 1] ) {
						q = OVal[OSecs.Length - 1];
					} else if( t == OSecs[k] ) {
						q = OVal[k];
					} else {
						q = FQuat.Normalized( FQuat.Slerp( (t - OSecs[k]) / (OSecs[k + 1] - OSecs[k]), OVal[k], OVal[k + 1] ) );
					}
					FQuat.ToMtx( q, fScale, Frame.M, 0 );
					Frame.M[9] = p[0]; Frame.M[10] = p[1]; Frame.M[11] = p[2];
					Bone.Frames.Add( Frame );
				}
				Mtx.Bones.Add( Bone );
			}
			return Mtx;
		}


		static float[] _Interp( float[] Secs, float[][] Val, float t ) {
			int n = Secs.Length;
			if( t <= Secs[0] ) {
				return Val[0];
			}
			if( t >= Secs[n - 1] ) {
				return Val[n - 1];
			}
			int k = _Find( Secs, t );
			if( t == Secs[k] ) {
				return Val[k];
			}
			float f = (t - Secs[k]) / (Secs[k + 1] - Secs[k]);
			float[] v = new float[Val[k].Length];
			for( int j = 0; j < v.Length; j++ ) {
				v[j] = Val[k][j] * (1.0f - f) + Val[k + 1][j] * f;
			}
			return v;
		}


#endif
		// The .aid: pasm's anim_compress / time_compress, where the compiled flags show them
		// off (f32 orientation keys only come from anim_compress=0; f32 key times from
		// time_compress=0, as 1/30 s steps always fit 16 bits).  A threshold isn't kept...
		public static string AidText( XbAnim Anim ) {
			StringBuilder sb = new StringBuilder();
			if( !Anim.CompO ) {
				sb.Append( "anim_compress=0\r\n" );
			}
			if( Anim.TimeBits == 32 ) {
				sb.Append( "time_compress=0\r\n" );
			}
			return sb.ToString();
		}
	}
}
