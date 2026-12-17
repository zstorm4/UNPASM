//////////////////////////////////////////////////////////////////////////////////////
// PasmAnim.cs - pasm's .mtx compiler (ConvertMtxFiles.cpp CompressAnimationData()) run
// in unpasm, and the .mtx sources built so that it gives back the retail animation.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Compile() follows the writing loop of CompressAnimationData() line for line, on
// PasmMath's Fang math (the same rsqrtss/rcpss pasm runs).  Build() makes a source for a
// retail animation, a bone at a time:
//   - frames only where the bone has a key (any channel), on the exporter's 160-tick
//     steps (the last at the animation's length);
//   - at a key, a matrix pasm turns into exactly the retail key: translations at the
//     middle of their 1/256 step; orientations found by running pasm's own quaternion
//     code and correcting the input until the result lands in the retail 1/16384 step
//     (pasm's rsqrtss leaves its quaternions ~0.02% short, so the input isn't the plain
//     rotation); scales whose length pasm measures to the retail f32;
//   - between keys, each channel on the line from its last key (translations as pasm's
//     own lerp, so they're never kept), orientations on the slerp;
//   - then the bone is compiled, and where a key comes out where retail has none, or
//     the other way, a frame is added or changed after it (pasm's orientation test looks
//     at the last key and the slerp toward the NEXT frame, so that frame decides), and
//     the bone is compiled again.
// Check() compiles a built source and compares it with retail, field for field.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
// 12/11/26 unpasm      _OrientBranch's search worked in place (no matrix rebuilt at each of its up to 60,000
//                      tries): the same matrices, the animations step about 4x faster.
// 12/11/26 unpasm      One source for unpasm and lmtools: OrientMatrix and the diagnostic prints (UNPASM_SIGDIAG,
//                      UNPASM_FIXDIAG, ...) behind LMTOOLS.
// 12/17/26 unpasm      OrientMatrix for unpasm too (Rev30.cs); the functional build leaves the Intel tables on where this CPU gives the same.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	class PasmAnimOptions {
		public bool CompressAnim = true, CompressTime = true;
		public float Threshold = -1.0f;			// .aid "threshold" (degrees); -1: none
		public bool Functional;				// Build(): sources that play like retail on any CPU (threshold 0, frames on the path), not bit for bit
	}

	static class PasmAnim {
		const float _DEFAULT_TOLERANCE = 0.9995f;	// CONVERT_MTX_FILES_ANIM_QUAT_COMPRESSION_THRESHHOLD

		static short _CompT( float f ) { return (short)(int)((double)f * 256.0 + 0.5); }
		static short _CompO( float f ) { return (short)(int)((double)f * 16384.0 + 0.5); }

		static float _Clamp1( float f ) { return (f > 0.99f && f < 1.01f) ? 1.0f : f; }

		public static float Tolerance( PasmAnimOptions O ) {
			return O.Threshold == -1.0f ? _DEFAULT_TOLERANCE : (float)Math.Cos( (double)O.Threshold * (2.0f * 3.1415926535897932384626433832795f / 360.0f) );
		}

		// fanim_SignificantTranslationDiff()...
		static bool _SigT( float[] p1, float[] p2, bool bComp ) {
			if( bComp ) {
				return !(_CompT( p1[0] ) == _CompT( p2[0] ) && _CompT( p1[1] ) == _CompT( p2[1] ) && _CompT( p1[2] ) == _CompT( p2[2] ));
			}
			float fX = (float)((double)p1[0] - p2[0]), fY = (float)((double)p1[1] - p2[1]), fZ = (float)((double)p1[2] - p2[2]);
			return !((float)((double)fX * fX + (double)fY * fY + (double)fZ * fZ) < 0.0001f);
		}

		// ConvertMtxFiles.cpp's own _SignificantOrientationDiff()...
		public static bool SigO( float[] q1, float[] q2, bool bComp, float fTol ) {
			if( bComp ) {
				float fX1 = _CompO( q1[0] ), fY1 = _CompO( q1[1] ), fZ1 = _CompO( q1[2] ), fW1 = _CompO( q1[3] );
				float fX2 = _CompO( q2[0] ), fY2 = _CompO( q2[1] ), fZ2 = _CompO( q2[2] ), fW2 = _CompO( q2[3] );
				if( fX1 == fX2 && fY1 == fY2 && fZ1 == fZ2 && fW1 == fW2 ) {
					return false;
				}
				// pasm.exe 0x418030: the int dot product is stored as a float, then fsqrt runs at double precision
				float fDot2 = (float)((double)fX1 * fX2 + (double)fY1 * fY2 + (double)fZ1 * fZ2 + (double)fW1 * fW2);
				return !(Math.Sqrt( fDot2 ) > (double)fTol * 16384.0);
			}
			double dX = (double)q1[0] - q2[0], dY = (double)q1[1] - q2[1], dZ = (double)q1[2] - q2[2], dW = (double)q1[3] - q2[3];
			return !((dW * dW + dZ * dZ + dY * dY + dX * dX) < (double)0.0000001f);
		}

		static float[] _Lerp3( float f, float[] a, float[] b ) {
			float f1 = (float)(1.0 - f);
			return new float[] {
				(float)((double)(float)((double)a[0] * f1) + (float)((double)b[0] * f)),
				(float)((double)(float)((double)a[1] * f1) + (float)((double)b[1] * f)),
				(float)((double)(float)((double)a[2] * f1) + (float)((double)b[2] * f)) };
		}

		public static int Unit( float t, float fTotal, int nTimeBits, bool bLast ) {
			if( nTimeBits == 8 ) {
				return bLast ? 128 : (byte)(int)((double)t * 128.0 / fTotal + 0.5);
			}
			if( nTimeBits == 16 ) {
				return bLast ? 32768 : (ushort)(int)((double)t * 32768.0 / fTotal + 0.5);
			}
			return BitConverter.ToInt32( BitConverter.GetBytes( bLast ? 1.0f : (float)((double)t / fTotal) ), 0 );
		}

		//==============================================================================
		// The compiler
		//==============================================================================

		public static XbAnim Compile( MtxFile Mtx, PasmAnimOptions O, out string sError ) {
			sError = null;
			bool bTComp = O.CompressAnim, bOComp = O.CompressAnim;
			float fTol = Tolerance( O );
			for( int b = 0; b < Mtx.Bones.Count; b++ ) {
				for( int b2 = b + 1; b2 < Mtx.Bones.Count; b2++ ) {
					if( string.Equals( Mtx.Bones[b].Name, Mtx.Bones[b2].Name, StringComparison.OrdinalIgnoreCase ) ) {
						sError = "Redundant bone names '" + Mtx.Bones[b].Name + "'";
						return null;
					}
				}
				List<MtxFrame> F = Mtx.Bones[b].Frames;
				for( int k = 0; k < F.Count - 1; k++ ) {
					float[] m = F[k].M;
					if( PasmMath.Mag2( m, 0 ) < 0.0001f || PasmMath.Mag2( m, 3 ) < 0.0001f || PasmMath.Mag2( m, 6 ) < 0.0001f ) {
						sError = "Invalid matrix at key " + k + " of bone " + Mtx.Bones[b].Name;
						return null;
					}
					if( bTComp ) {
						for( int j = 9; j < 12; j++ ) {
							if( m[j] < -128.0f || m[j] > 128.0f ) {
								bTComp = false;
							}
						}
					}
				}
			}
			float fTotal = -1.0f, fMin = float.MaxValue;
			int nUsed = 0;
			foreach( MtxBone Bone in Mtx.Bones ) {
				if( Bone.Frames.Count < 2 ) {
					continue;
				}
				for( int k = 0; k < Bone.Frames.Count - 1; k++ ) {
					float fDiff = (float)((double)Bone.Frames[k + 1].Secs - Bone.Frames[k].Secs);
					if( fDiff <= 0.0f ) {
						sError = "Bone " + Bone.Name + ": key " + k + " isn't before the next";
						return null;
					}
					fMin = Math.Min( fMin, fDiff );
				}
				float fLast = Bone.Frames[Bone.Frames.Count - 1].Secs;
				if( fTotal == -1.0f ) {
					fTotal = fLast;
				} else if( fTotal != fLast ) {
					sError = "Bone " + Bone.Name + ": last key time " + fLast.ToString( "R" ) + " isn't the others' " + fTotal.ToString( "R" );
					return null;
				}
				nUsed++;
			}
			if( nUsed == 0 || fTotal == 0.0f ) {
				sError = "No bones or no length";
				return null;
			}
			int nTimeBits = 32;
			if( O.CompressTime && fTotal < (float)(128.0 * fMin) ) {
				nTimeBits = 8;
			} else if( O.CompressTime && fTotal < (float)(32768.0 * fMin) ) {
				nTimeBits = 16;
			}

			XbAnim Anim = new XbAnim();
			Anim.TotalSecs = fTotal;
			Anim.Flags = (nTimeBits == 8 ? XbAnim.FLAG_8BIT_SECS : 0) | (nTimeBits == 16 ? XbAnim.FLAG_16BIT_SECS : 0) |
						 (bTComp ? XbAnim.FLAG_COMP_T : 0) | (bOComp ? XbAnim.FLAG_COMP_O : 0);
			int nMaxKeys = 0;
			foreach( MtxBone Bone in Mtx.Bones ) {
				if( Bone.Frames.Count < 2 ) {
					continue;
				}
				XbAnimBone X = CompileBone( Bone, bTComp, bOComp, fTol, nTimeBits, fTotal );
				nMaxKeys = Math.Max( nMaxKeys, Math.Max( X.S.Unit.Length, Math.Max( X.T.Unit.Length, X.O.Unit.Length ) ) );
				Anim.Bones.Add( X );
			}
			if( nMaxKeys < 256 ) {
				Anim.Flags |= XbAnim.FLAG_8BIT_FRAMECOUNT;
			}
			return Anim;
		}

		// The writing loop for one bone...
#if LMTOOLS
		static readonly int _SigDiagUnit = Environment.GetEnvironmentVariable( "UNPASM_SIGDIAG" ) != null ? int.Parse( Environment.GetEnvironmentVariable( "UNPASM_SIGDIAG" ) ) : -1;
#endif

		public static XbAnimBone CompileBone( MtxBone Bone, bool bTComp, bool bOComp, float fTol, int nTimeBits, float fTotal ) {
			List<MtxFrame> F = Bone.Frames;
			int n = F.Count;
			List<float> SSecs = new List<float>(), TSecs = new List<float>(), OSecs = new List<float>();
			List<float[]> SVal = new List<float[]>(), TVal = new List<float[]>(), OVal = new List<float[]>();

			float[] qNextOrient = PasmMath.BuildQuatT( F[0].M ), pNext = new float[] { F[0].M[9], F[0].M[10], F[0].M[11] };
			float[] qLastOrient = null, pLastTrans = null;
			float fLastScale = -1.0f, fLastScaleTime = 0, fLastTransTime = 0, fLastOrientTime = 0;
			float fNextScale = _Clamp1( PasmMath.Mag( F[0].M, 0 ) );
			for( int k = 0; k < n; k++ ) {
				bool bEnd = k == 0 || k == n - 1;
				float fTime = F[k].Secs;
				float fNextTime = k + 1 < n ? F[k + 1].Secs : fTime;

				float fCurScale = fNextScale;
				if( k != n - 1 ) {
					fNextScale = _Clamp1( PasmMath.Mag( F[k + 1].M, 0 ) );
				}
				if( bEnd ) {
					SSecs.Add( fTime ); SVal.Add( new[] { fCurScale } );
					fLastScale = fCurScale;
					fLastScaleTime = fTime;
				} else {
					float fSlider = (float)(((double)fTime - fLastScaleTime) / ((double)fNextTime - fLastScaleTime));
					float fInterp = _Clamp1( (float)((double)fLastScale * (1.0 - fSlider) + (double)fNextScale * fSlider) );
					if( fCurScale != fInterp ) {
						SSecs.Add( fTime ); SVal.Add( new[] { fCurScale } );
						fLastScale = fInterp;			// (pasm keeps the interpolated value here)
						fLastScaleTime = fTime;
					}
				}

				float[] qOrient = qNextOrient, pPos = pNext;
				if( k != n - 1 ) {
					qNextOrient = PasmMath.BuildQuatT( F[k + 1].M );
					pNext = new float[] { F[k + 1].M[9], F[k + 1].M[10], F[k + 1].M[11] };
				}
				if( k > 0 && PasmMath.Dot( qOrient, qLastOrient ) < 0.0 ) {
					qOrient = new[] { -qOrient[0], -qOrient[1], -qOrient[2], -qOrient[3] };
				}

				bool bStoreT = bEnd;
				if( !bEnd ) {
					float fSlider = (float)(((double)fTime - fLastTransTime) / ((double)fNextTime - fLastTransTime));
					bStoreT = _SigT( pPos, _Lerp3( fSlider, pLastTrans, pNext ), bTComp );
				}
				if( bStoreT ) {
					TSecs.Add( fTime ); TVal.Add( pPos );
					pLastTrans = pPos;
					fLastTransTime = fTime;
				}

				bool bStoreO = bEnd;
				if( !bEnd ) {
					float fSlider = (float)(((double)fTime - fLastOrientTime) / ((double)fNextTime - fLastOrientTime));
					bStoreO = SigO( qLastOrient, PasmMath.SlerpA( fSlider, qLastOrient, qNextOrient ), bOComp, fTol );
#if LMTOOLS
					if( _SigDiagUnit >= 0 && Unit( fTime, fTotal, nTimeBits, false ) == _SigDiagUnit ) {
						float[] qT = PasmMath.SlerpA( fSlider, qLastOrient, qNextOrient );
						double fDot = Enumerable.Range( 0, 4 ).Sum( j => (double)_CompO( qLastOrient[j] ) * _CompO( qT[j] ) );
						Console.WriteLine( "    sig at {0} ({1}): last [{2}] test [{3}] next [{4}] slider {5:R} sqrt(dot) {6:F3} vs {7:F3} -> {8}", _SigDiagUnit, Bone.Name,
							string.Join( " ", qLastOrient.Select( f => _CompO( f ) ) ), string.Join( " ", qT.Select( f => _CompO( f ) ) ),
							string.Join( " ", qNextOrient.Select( f => _CompO( f ) ) ), fSlider, Math.Sqrt( fDot ), fTol * 16384.0, bStoreO );
					}
#endif
				}
				if( bStoreO ) {
					OSecs.Add( fTime ); OVal.Add( qOrient );
					qLastOrient = qOrient;
					fLastOrientTime = fTime;
				}
			}
			XbAnimBone X = new XbAnimBone();
			X.Name = Bone.Name.Length > 31 ? Bone.Name.Substring( 0, 31 ) : Bone.Name;
			X.S = _Channel( SSecs, SVal, false, false, nTimeBits, fTotal );
			X.T = _Channel( TSecs, TVal, bTComp, false, nTimeBits, fTotal );
			X.O = _Channel( OSecs, OVal, bOComp, true, nTimeBits, fTotal );
			return X;
		}

		static AnimChannel _Channel( List<float> Secs, List<float[]> Val, bool bFixed, bool bOrient, int nTimeBits, float fTotal ) {
			int n = Secs.Count;
			AnimChannel C = new AnimChannel { Unit = new int[n], Secs = Secs.ToArray(), Val = new float[n][] };
			if( bFixed ) {
				C.Fixed = new int[n][];
			}
			for( int k = 0; k < n; k++ ) {
				C.Unit[k] = Unit( Secs[k], fTotal, nTimeBits, k == n - 1 );
				C.Val[k] = Val[k];
				if( bFixed ) {
					C.Fixed[k] = Val[k].Select( f => (int)(bOrient ? _CompO( f ) : _CompT( f )) ).ToArray();
				}
			}
			return C;
		}

		//==============================================================================
		// The same, field for field
		//==============================================================================

		public static string Differs( XbAnim A, XbAnim B ) {
			if( A.Flags != B.Flags ) {
				return string.Format( "flags 0x{0:X2} / 0x{1:X2}", A.Flags, B.Flags );
			}
			if( BitConverter.ToInt32( BitConverter.GetBytes( A.TotalSecs ), 0 ) != BitConverter.ToInt32( BitConverter.GetBytes( B.TotalSecs ), 0 ) ) {
				return string.Format( "length {0:R} / {1:R}", A.TotalSecs, B.TotalSecs );
			}
			if( A.Bones.Count != B.Bones.Count ) {
				return string.Format( "{0} / {1} bones", A.Bones.Count, B.Bones.Count );
			}
			for( int i = 0; i < A.Bones.Count; i++ ) {
				string s = BoneDiffers( A.Bones[i], B.Bones[i] );
				if( s != null ) {
					return A.Bones[i].Name + ": " + s;
				}
			}
			return null;
		}

		public static string BoneDiffers( XbAnimBone A, XbAnimBone B ) {
			if( A.Name != B.Name ) {
				return "name " + B.Name;
			}
			return _ChannelDiffers( "S", A.S, B.S ) ?? _ChannelDiffers( "T", A.T, B.T ) ?? _ChannelDiffers( "O", A.O, B.O );
		}

		static string _ChannelDiffers( string sWhat, AnimChannel A, AnimChannel B ) {
			int n = Math.Min( A.Unit.Length, B.Unit.Length );
			for( int k = 0; k < n; k++ ) {
				if( A.Unit[k] != B.Unit[k] ) {
					return string.Format( "{0} key {1} at {2} / {3}", sWhat, k, A.Unit[k], B.Unit[k] );
				}
				for( int j = 0; j < A.Val[k].Length; j++ ) {
					bool bSame = A.Fixed != null && B.Fixed != null ? A.Fixed[k][j] == B.Fixed[k][j]
						: BitConverter.ToInt32( BitConverter.GetBytes( A.Val[k][j] ), 0 ) == BitConverter.ToInt32( BitConverter.GetBytes( B.Val[k][j] ), 0 );
					if( !bSame ) {
						return string.Format( "{0} key {1} value {2}", sWhat, k, j );
					}
				}
			}
			if( A.Unit.Length != B.Unit.Length ) {
				return string.Format( "{0} {1} / {2} keys", sWhat, A.Unit.Length, B.Unit.Length );
			}
			return null;
		}

		//==============================================================================
		// Sources pasm compiles back to retail
		//==============================================================================

		// The exporter's frame time for frame k (SceneExport.cpp: ticks * (1/TIME_TICKSPERSEC))...
		static float _GridSecs( int k ) { return (float)((double)(float)(k * 160) * (1.0f / 4800.0f)); }

		// Each key's time: the grid frame whose stored unit is the key's (the last key is the
		// length itself)...
		static float _KeyTime( int nUnit, bool bLast, float fTotal, int nTimeBits ) {
			if( bLast ) {
				return fTotal;
			}
			double fApprox = nTimeBits == 8 ? nUnit * fTotal / 128.0 : nTimeBits == 16 ? nUnit * fTotal / 32768.0 : BitConverter.ToSingle( BitConverter.GetBytes( nUnit ), 0 ) * fTotal;
			int k0 = (int)Math.Round( fApprox * 30.0 );
			for( int d = 0; d <= 2; d++ ) {
				foreach( int k in new[] { k0 - d, k0 + d } ) {
					if( k >= 0 ) {
						float t = _GridSecs( k );
						if( t < fTotal && Unit( t, fTotal, nTimeBits, false ) == nUnit ) {
							return t;
						}
					}
				}
			}
			// Not on the grid: the time in the middle of the unit...
			float tMid = (float)fApprox;
			for( int i = 0; i < 64 && Unit( tMid, fTotal, nTimeBits, false ) != nUnit; i++ ) {
				tMid = Unit( tMid, fTotal, nTimeBits, false ) < nUnit ? _NextUp( tMid ) : _NextDown( tMid );
			}
			return tMid;
		}

		static float _NextUp( float f ) { int n = BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 ); return BitConverter.ToSingle( BitConverter.GetBytes( f >= 0 ? n + 1 : n - 1 ), 0 ); }
		static float _NextDown( float f ) { int n = BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 ); return BitConverter.ToSingle( BitConverter.GetBytes( f > 0 ? n - 1 : n + 1 ), 0 ); }

		// A matrix whose pasm quaternion (BuildQuatT) is the retail key.  pasm divides the
		// rotation by its right vector's length, then (CFQuatA::BuildQuat) takes one
		// component from rsqrtss of a diagonal sum (the trace, or one diagonal less the other
		// two) and the other three from off-diagonal sums/differences times that.  So: start
		// from the plain rotation, search one diagonal entry (not in row 0, so the length pasm
		// divides by stays) until the rsqrtss component is the key's, then solve each of the
		// other three from one off-diagonal entry of rows 1-2.  Keys are 1/16384 steps
		// (compressed) or exact f32s...
		static bool _Matches( float f, float fWant, int nFixed, bool bFixed ) {
			return bFixed ? _CompO( f ) == nFixed : f == fWant;
		}

		// [branch][component] -> the entry (in m[]) that sets it, and its sign in the sum...
		//   branch 0: trace > 0 (w from rsqrtss); 1-3: trace <= 0 with x/y/z the largest...
		static readonly int[] _DIAG_ENTRY = { 8, 4, 4, 8 };		// m22, m11, m11, m22
		static readonly int[][] _ADJ_ENTRY = {
			new[] { 7, 6, 3, -1 },		// x = u12-u21: m21 (-); y = u20-u02: m20 (+); z = u01-u10: m10 (-)
			new[] { -1, 3, 6, 7 },		// y = u10+u01: m10; z = u02+u20: m20; w = u12-u21: m21 (-)
			new[] { 3, -1, 7, 6 },		// x = u10+u01: m10; z = u21+u12: m21; w = u20-u02: m20
			new[] { 6, 7, -1, 3 },		// x = u02+u20: m20; y = u21+u12: m21; w = u01-u10: m10 (-)
		};

		static int _Branch( float[] m ) {
			float fInv = PasmMath.Inv( PasmMath.Mag( m, 0 ) );
			return _Branch( (float)((double)m[0] * fInv), (float)((double)m[4] * fInv), (float)((double)m[8] * fInv) );
		}

		// ...of the diagonal divided by row 0's length...
		static int _Branch( float u00, float u11, float u22 ) {
			if( (float)((double)u00 + u11 + u22) > 0.0f ) {
				return 0;
			}
			int i = 0;
			if( u11 > u00 ) { i = 1; }
			if( u22 > (i == 0 ? u00 : u11) ) { i = 2; }
			return i + 1;
		}

		static float[] _Signed( float[] r, float[] qTarget ) {
			return PasmMath.Dot( r, qTarget ) < 0.0 ? new[] { -r[0], -r[1], -r[2], -r[3] } : r;
		}

		public static float[] OrientMatrix( float[] qTarget, int[] nFixed, float fScale, out bool bExact ) { return _OrientMatrix( qTarget, nFixed, fScale, null, out bExact ); }

		// Solved key matrices, by target (they're asked for again on every fix of a bone), one
		// cache a thread (animations are built in parallel)...
		[ThreadStatic] static Dictionary<string, Tuple<float[], bool>> _OrientCache;

		static float[] _OrientMatrix( float[] qTarget, int[] nFixed, float fScale, float[] fOffSteps, out bool bExact ) {
			if( _OrientCache == null ) {
				_OrientCache = new Dictionary<string, Tuple<float[], bool>>();
			}
			string sKey = string.Join( ",", (nFixed != null ? nFixed.Select( n => n.ToString() ) : qTarget.Select( f => f.ToString( "R" ) )) )
				+ "|" + fScale.ToString( "R" ) + "|" + (fOffSteps != null ? string.Join( ",", fOffSteps ) : "") + (PasmMath.Intel ? "|i" : "|a");
			Tuple<float[], bool> Hit;
			if( _OrientCache.TryGetValue( sKey, out Hit ) ) {
				bExact = Hit.Item2;
				return (float[])Hit.Item1.Clone();
			}
			float[] m = _OrientMatrixSolve( qTarget, nFixed, fScale, fOffSteps, out bExact );
			if( _OrientCache.Count > 200000 ) {
				_OrientCache.Clear();
			}
			_OrientCache[sKey] = Tuple.Create( (float[])m.Clone(), bExact );
			return m;
		}

		static float[] _OrientMatrixSolve( float[] qTarget, int[] nFixed, float fScale, float[] fOffSteps, out bool bExact ) {
			bool bFixed = nFixed != null;
			float[] qWant = bFixed ? nFixed.Select( (n, c) => (float)(((double)XbAnim.FixedCenter( n, 1.0f ) + (fOffSteps != null ? fOffSteps[c] : 0.0f)) / 16384.0) ).ToArray() : qTarget;
			float[] m0 = new float[12];
			FQuat.ToMtx( FQuat.Normalized( qWant ), fScale, m0, 0 );
			m0 = _MatchScale( m0, fScale );
			float[] m = _OrientBranch( (float[])m0.Clone(), _Branch( m0 ), qWant, nFixed, out bExact );
			if( !bExact && Math.Abs( qWant[3] ) > 0.5f ) {
				// A matrix only pasm needs to read: row 0 = (scale, 0, 0), the other three
				// components each from one entry of its own (fine enough for exact f32 keys)...
				float[] mC = _CanonicalBranch0( qWant, fScale );
				bool bC;
				float[] mTry = _OrientBranch( mC, 0, qWant, nFixed, out bC );
				if( !bC && !bFixed ) {
					mTry = _RefineFloatBranch0( mTry, qWant, out bC );
				}
				if( bC ) {
					m = mTry;
					bExact = true;
				}
			}
			if( !bExact ) {
				// pasm's other branches (trace <= 0, one diagonal largest) take that component
				// from rsqrtss and w from the off-diagonals: set the diagonal up for one of them...
				for( int c = 0; c < 3 && !bExact; c++ ) {
					if( Math.Abs( qWant[c] ) < 0.4f ) {
						continue;
					}
					foreach( double fShift in new[] { 0.0, 0.002, -0.002, 0.005, -0.005, 0.01, -0.01, 0.02, -0.02 } ) {
						float[] mAlt = _AltBranchMatrix( m0, c, qWant[c], fShift );
						if( mAlt == null || _Branch( mAlt ) != c + 1 ) {
							continue;
						}
						bool bAlt;
						float[] mTry = _OrientBranch( mAlt, c + 1, qWant, nFixed, out bAlt );
						if( bAlt ) {
							m = mTry;
							bExact = true;
							break;
						}
					}
				}
#if LMTOOLS
			}
			if( !bExact && Environment.GetEnvironmentVariable( "UNPASM_ORIENTDIAG" ) != null ) {
				float[] r = _Signed( PasmMath.BuildQuatT( m ), qWant );
				Console.WriteLine( "  orient miss: branch {0}, want [{1}], got [{2}]", _Branch( m ),
					bFixed ? string.Join( " ", nFixed ) : string.Join( " ", qWant.Select( f => f.ToString( "R" ) ) ),
					bFixed ? string.Join( " ", r.Select( f => _CompO( f ) ) ) : string.Join( " ", r.Select( f => f.ToString( "R" ) ) ) );
#endif
			}
			return m;
		}

		// Exact f32 keys in branch 0: x/y/z = (u_a - u_b) * fS rounded, and with u_b = 0 the
		// product skips floats.  Set u_b to what's left of u_a - target/fS (tiny: in row 0
		// for y and z, too small to change its length), then its ulps...
		// [component] = { the entry added, the entry taken away, which of them takes the
		// residual }: x = u12 - u21, y = u20 - u02, z = u01 - u10; the residual goes on the
		// entry that's 0 in the canonical matrix (row 0's for y and z)...
		static readonly int[][] _FLOAT_PAIRS = { new[] { 5, 7, 7 }, new[] { 6, 2, 2 }, new[] { 1, 3, 1 } };

		static float[] _RefineFloatBranch0( float[] m, float[] qWant, out bool bExact ) {
			for( int c = 0; c < 3; c++ ) {
				int nPlus = _FLOAT_PAIRS[c][0], nMinus = _FLOAT_PAIRS[c][1], nResid = _FLOAT_PAIRS[c][2];
				for( int nTry = 0; nTry < 120; nTry++ ) {
					float[] r = _Signed( PasmMath.BuildQuatT( m ), qWant );
					if( r[c] == qWant[c] ) {
						break;
					}
					if( nTry == 0 ) {
						float fInv = PasmMath.Inv( PasmMath.Mag( m, 0 ) );
						float fT = (float)((double)(float)((double)m[0] * fInv) + (float)((double)m[4] * fInv) + (float)((double)m[8] * fInv));
						float fS = (float)(0.5 * PasmMath.InvSqrt( (float)((double)fT + 1.0) ));
						double fSign = PasmMath.Dot( PasmMath.BuildQuatT( m ), qWant ) < 0.0 ? -1.0 : 1.0;
						double fWantD = fSign * qWant[c] / fS;
						double uPlus = (float)((double)m[nPlus] * fInv), uMinus = (float)((double)m[nMinus] * fInv);
						double uResid = nResid == nMinus ? uPlus - fWantD : fWantD + uMinus;
						if( Math.Abs( uResid ) > 1e-3 ) {
							break;
						}
						m[nResid] = (float)(uResid / fInv);
					} else {
						// The residual's ulps, the way that moves the result toward the target...
						float fWas = m[nResid];
						m[nResid] = _Ulps( fWas, 1 );
						float fUp = _Signed( PasmMath.BuildQuatT( m ), qWant )[c];
						bool bUpHelps = Math.Abs( (double)fUp - qWant[c] ) < Math.Abs( (double)r[c] - qWant[c] );
						m[nResid] = _Ulps( fWas, bUpHelps ? 1 : -1 );
					}
				}
			}
			float[] rEnd = _Signed( PasmMath.BuildQuatT( m ), qWant );
			bExact = Enumerable.Range( 0, 4 ).All( c => rEnd[c] == qWant[c] );
			return m;
		}

		static float[] _CanonicalBranch0( float[] qWant, float fScale ) {
			float[] m = new float[12];
			m[0] = fScale;
			m = _MatchScale( m, fScale );
			float fInv = PasmMath.Inv( PasmMath.Mag( m, 0 ) );
			double u00 = (double)m[0] * fInv, w = Math.Abs( qWant[3] );
			double fTrace = 4.0 * w * w - 1.0;							// w ~ 0.5 sqrt(trace + 1)
			double uDiag = (fTrace - u00) / 2.0;
			m[4] = (float)(uDiag / fInv);
			m[8] = (float)(uDiag / fInv);
			double fS = 0.25 / w;										// pasm's fS ~ 1 / (4w)
			float[] q = qWant[3] < 0 ? qWant.Select( f => -f ).ToArray() : qWant;
			m[5] = (float)((q[0] / fS) / fInv);							// x = (u12 - u21) fS, u21 = 0
			m[6] = (float)((q[1] / fS) / fInv);							// y = (u20 - u02) fS, u02 = 0
			m[3] = (float)((-q[2] / fS) / fInv);						// z = (u01 - u10) fS, u01 = 0
			if( PasmMath.Mag2( m, 3 ) < 0.0004f || PasmMath.Mag2( m, 6 ) < 0.0004f ) {
				// pasm rejects a row shorter than 0.01: the same amount on u12 and u21 cancels
				// in x...
				m[5] += 0.02f;
				m[7] += 0.02f;
			}
			return m;
		}

		// Diagonal entries (rows 1-2; row 0 stays, so pasm's scale does) for branch c+1 with
		// v = 1 + u_cc - u_jj - u_kk near 4 q_c^2, the trace <= 0 and u_cc the largest...
		static float[] _AltBranchMatrix( float[] m0, int c, float fComp, double fShift00 ) {
			float[] m = (float[])m0.Clone();
			m[0] = (float)(m0[0] + fShift00);		// Moves pasm's scale by about as much; it clamps 0.99..1.01 to 1
			if( _Clamp1( PasmMath.Mag( m, 0 ) ) != 1.0f ) {
				return null;
			}
			float fInv = PasmMath.Inv( PasmMath.Mag( m, 0 ) );
			double u00 = m[0] * (double)fInv, v = 4.0 * fComp * fComp;
			const double fMargin = 1e-4;
			double u11, u22;
			if( c == 0 ) {
				u11 = u22 = (u00 + 1.0 - v) / 2.0;
				if( !(u11 < u00 - fMargin && u00 + u11 + u22 < -fMargin) ) {
					return null;
				}
			} else {
				double a = (u00 + (v - 1.0) / 2.0) / 2.0, b = a - u00 + 1.0 - v;
				if( !(a > u00 + fMargin && a < (v - 1.0) / 2.0 - fMargin && b < a - fMargin) ) {
					return null;
				}
				if( c == 1 ) { u11 = a; u22 = b; } else { u22 = a; u11 = b; }
			}
			m[4] = (float)(u11 / fInv);
			m[8] = (float)(u22 / fInv);
			return m;
		}

		static float[] _OrientBranch( float[] m, int nBranch, float[] qWant, int[] nFixed, out bool bExact ) {
			bool bFixed = nFixed != null;
			bExact = false;
			int nDiagComp = nBranch == 0 ? 3 : nBranch - 1;
			// The rsqrtss component, by its diagonal entry: walk out from the start both ways in
			// steps of 1e-6 (an rsqrtss output spans ~1e-3 of the sum; ulps would be far too small
			// for an entry near 0), up to 0.03...
			int nDiag = _DIAG_ENTRY[nBranch];
			// First straight to it (the component is ~0.5*sqrt(v), v the diagonal sum: trace + 1,
			// or one diagonal less the other two + 1), for keys that aren't unit quaternions...
			{
				float fNow = Math.Abs( _Signed( PasmMath.BuildQuatT( m ), qWant )[nDiagComp] ), fWant = Math.Abs( qWant[nDiagComp] );
				if( Math.Abs( fNow - fWant ) > 0.002f ) {
					double fDeltaV = 4.0 * ((double)fWant * fWant - (double)fNow * fNow);
					double fSign = nBranch == 1 ? -1.0 : 1.0;		// Branch 1's sum takes m22 away
					float fInv = PasmMath.Inv( PasmMath.Mag( m, 0 ) );
					m[nDiag] = (float)(m[nDiag] + fSign * fDeltaV / fInv);
				}
			}
			float fStart = m[nDiag];
			bool bFound = _Matches( _Signed( PasmMath.BuildQuatT( m ), qWant )[nDiagComp], qWant[nDiagComp], bFixed ? nFixed[nDiagComp] : 0, bFixed );
			// (_Branch( m ) and BuildQuatT( m ) as they'd be at each step, worked in place: the entry is in row 1 or 2, so
			// row 0's length, and every other entry over it, stay as they are.  Up to 60,000 tries a branch, most of an
			// animation's build; 12/11)...
			float fRowInv = PasmMath.Inv( PasmMath.Mag( m, 0 ) );
			float[] u = new float[9], qTry = new float[4];
			for( int i = 0; i < 9; i++ ) {
				u[i] = (float)((double)m[i] * fRowInv);
			}
			for( int nStep = 1; !bFound && nStep <= 30000; nStep++ ) {
				double fDelta = nStep * 1e-6;
				for( int nSign = 1; nSign >= -1; nSign -= 2 ) {
					m[nDiag] = (float)(fStart + nSign * fDelta);
					u[nDiag] = (float)((double)m[nDiag] * fRowInv);
					if( _Branch( u[0], u[4], u[8] ) != nBranch ) {
						continue;
					}
					PasmMath.BuildQuatA( u, 0, qTry );
					float fGot = PasmMath.Dot( qTry, qWant ) < 0.0 ? -qTry[nDiagComp] : qTry[nDiagComp];		// (_Signed)
					if( _Matches( fGot, qWant[nDiagComp], bFixed ? nFixed[nDiagComp] : 0, bFixed ) ) {
						bFound = true;
						break;
					}
				}
			}
			if( !bFound ) {
				m[nDiag] = fStart;
			}

			// The other three, each by its entry: Newton on the entry, then ulps...
			for( int c = 0; c < 4; c++ ) {
				int nAdj = _ADJ_ENTRY[nBranch][c];
				if( nAdj < 0 ) {
					continue;
				}
				for( int nTry = 0; nTry < 6; nTry++ ) {
					float fGot = _Signed( PasmMath.BuildQuatT( m ), qWant )[c];
					if( _Matches( fGot, qWant[c], bFixed ? nFixed[c] : 0, bFixed ) && (!bFixed || Math.Abs( (double)fGot * 16384.0 - (double)qWant[c] * 16384.0 ) < 0.4) ) {
						break;
					}
					// d(component)/d(entry), measured...
					float fWas = m[nAdj];
					float fH = Math.Max( Math.Abs( fWas ) * 1e-4f, 1e-4f );
					m[nAdj] = fWas + fH;
					float fGot2 = _Signed( PasmMath.BuildQuatT( m ), qWant )[c];
					m[nAdj] = fWas;
					double fSlope = ((double)fGot2 - fGot) / fH;
					if( fSlope == 0.0 ) {
						break;
					}
					m[nAdj] = (float)(fWas + ((double)qWant[c] - fGot) / fSlope);
				}
				// Last ulps (exact f32 keys, or a fixed step pasm's rounding just misses)...
				for( int nUlp = 0; nUlp < 400; nUlp++ ) {
					float fGot = _Signed( PasmMath.BuildQuatT( m ), qWant )[c];
					if( _Matches( fGot, qWant[c], bFixed ? nFixed[c] : 0, bFixed ) ) {
						break;
					}
					double fSlopeSign = _Signed( PasmMath.BuildQuatT( _With( m, nAdj, _Ulps( m[nAdj], 1 ) ) ), qWant )[c] - (double)fGot;
					int nDir = (fGot < qWant[c]) == (fSlopeSign >= 0) ? 1 : -1;
					m[nAdj] = _Ulps( m[nAdj], nDir );
				}
			}
			float[] r = _Signed( PasmMath.BuildQuatT( m ), qWant );
			bExact = Enumerable.Range( 0, 4 ).All( c => _Matches( r[c], qWant[c], bFixed ? nFixed[c] : 0, bFixed ) );
			return m;
		}

		static float[] _With( float[] m, int i, float f ) { float[] c = (float[])m.Clone(); c[i] = f; return c; }

		static float _Ulps( float f, int n ) {
			int b = BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 );
			if( f == 0.0f ) {
				return n >= 0 ? BitConverter.ToSingle( BitConverter.GetBytes( n ), 0 ) : -BitConverter.ToSingle( BitConverter.GetBytes( -n ), 0 );
			}
			return BitConverter.ToSingle( BitConverter.GetBytes( f > 0 ? b + n : b - n ), 0 );
		}

		// A row-0 length pasm measures (clamped) as fScale exactly...
		static float _ScaleFor( float fScale ) {
			if( fScale == 1.0f ) {
				return 1.0f;
			}
			float s = fScale;
			float[] row = new float[3];
			for( int i = 0; i < 4096; i++ ) {
				row[0] = s;
				float fGot = _Clamp1( PasmMath.Mag( row, 0 ) );
				if( fGot == fScale ) {
					return s;
				}
				s = fGot < fScale ? _NextUp( s ) : _NextDown( s );
			}
			return fScale;
		}

		class _Key {
			public float Secs;
			public float[] Val;
			public int[] Fixed;
		}

		static List<_Key> _Keys( AnimChannel C, float fTotal, int nTimeBits, float fScale ) {
			List<_Key> Keys = new List<_Key>();
			for( int k = 0; k < C.Unit.Length; k++ ) {
				_Key K = new _Key { Secs = _KeyTime( C.Unit[k], k == C.Unit.Length - 1, fTotal, nTimeBits ), Fixed = C.Fixed != null ? C.Fixed[k] : null };
				K.Val = C.Fixed != null ? C.Fixed[k].Select( n => XbAnim.FixedCenter( n, fScale ) ).ToArray() : (float[])C.Val[k].Clone();
				Keys.Add( K );
			}
			return Keys;
		}

		static int _Before( List<_Key> Keys, float t ) {
			int k = 0;
			while( k + 1 < Keys.Count && Keys[k + 1].Secs <= t ) {
				k++;
			}
			return k;
		}

		public class BuildResult {
			public MtxFile Mtx;
			public XbAnim Rebuilt;
			public string Difference;			// null: the same as retail
			public int BonesSame, BonesDiffer, FixesTried, MatricesInexact;
		}

		// One bone's source frames: the times, and each channel's value at each...
		const double _SHORT = 0.9996;		// Functional sources' quaternion length (retail's are ~0.99976)
		const double _SHORT_ENOUGH = 0.9998;	// ...and the longest pasm may get from them (its keep test is unnormalized)
		class _BoneSource {
			public List<float> Times = new List<float>();
			public bool OnPath;		// Free frames on the slerp between orientation keys, not holding the last
			public Dictionary<float, float[]> OAt = new Dictionary<float, float[]>();	// Orientation overrides (nudges)
			public Dictionary<float, int> Tries = new Dictionary<float, int>();		// How often each was changed
			public Dictionary<float, float[]> TOff = new Dictionary<float, float[]>();	// Translation nudges inside the 1/256 step (in steps)
			public Dictionary<float, float[]> OOff = new Dictionary<float, float[]>();	// Orientation-key nudges inside the 1/16384 step (in steps)
		}

		public static BuildResult Build( XbAnim Retail, PasmAnimOptions O ) {
			// Sources that only have to play like retail are made for the pasm that will compile
			// them, this PC's (its own rcpss/rsqrtss)...
			// (on a CPU whose own instructions give Intel's results the tables stay: the same numbers, and the switch is not
			// turned under the animations being built on other threads)
			bool bWasIntel = PasmMath.Intel;
			if( O.Functional && !PasmMath.NativeIntel ) {
				PasmMath.Intel = false;
			}
			try {
				return _Build( Retail, O );
			} finally {
				PasmMath.Intel = bWasIntel;
			}
		}

		static BuildResult _Build( XbAnim Retail, PasmAnimOptions O ) {
			BuildResult R = new BuildResult();
			if( O.Functional && Retail.CompO ) {
				O.Threshold = 0.0f;		// .aid threshold=0: pasm keeps every frame whose orientation steps change
			}
			float fTotal = Retail.TotalSecs, fTol = Tolerance( O );
			int nTimeBits = Retail.TimeBits;
			bool bTComp = Retail.CompT, bOComp = Retail.CompO;
			MtxFile Mtx = new MtxFile();
			foreach( XbAnimBone XB in Retail.Bones ) {
				List<_Key> S = _Keys( XB.S, fTotal, nTimeBits, 1.0f ), T = _Keys( XB.T, fTotal, nTimeBits, XbAnim.T_SCALE ), Q = _Keys( XB.O, fTotal, nTimeBits, XbAnim.O_SCALE );
				_BoneSource Src = new _BoneSource { OnPath = O.Functional };
				Src.Times = S.Concat( T ).Concat( Q ).Select( k => k.Secs ).Distinct().OrderBy( t => t ).ToList();
				if( O.Functional ) {
					// pasm judges a frame by the slerp from the last key toward the NEXT frame, so a
					// key followed by a far frame looks still and is dropped.  One frame on retail's
					// path an exporter step (1/30 s) after each orientation key shows its motion, as
					// the exporter's own frames did...
					foreach( _Key K in Q.Take( Q.Count - 1 ) ) {
						float tReveal = _GridSecs( (int)Math.Round( K.Secs * 30.0 ) + 1 );
						int i = Src.Times.IndexOf( K.Secs );
						if( i >= 0 && i + 1 < Src.Times.Count && !Src.Times.Contains( tReveal ) && _Between( K.Secs, tReveal, Src.Times[i + 1] ) ) {
							Src.Times.Insert( i + 1, tReveal );
						}
					}
				}
				MtxBone Bone = _Frames( XB.Name, Src, S, T, Q, bTComp, ref R.MatricesInexact );
				if( O.Functional && bOComp ) {
					Bone = _RevealKeys( XB.Name, Src, S, T, Q, bTComp, bOComp, fTol, nTimeBits, fTotal, Bone, ref R.MatricesInexact );
				}
				string sDiff = BoneDiffers( XB, CompileBone( Bone, bTComp, bOComp, fTol, nTimeBits, fTotal ) );
				for( int nFix = 0; sDiff != null && !O.Functional && nFix < 240; nFix++ ) {
					R.FixesTried++;
					if( !_Fix( XB, Src, S, T, Q, bTComp, bOComp, fTol, nTimeBits, fTotal, ref Bone, ref R.MatricesInexact ) ) {
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_FIXDIAG" ) != null ) {
							Console.WriteLine( "  gave up on {0}: {1}", XB.Name, sDiff );
						}
#endif
						break;
					}
					sDiff = BoneDiffers( XB, CompileBone( Bone, bTComp, bOComp, fTol, nTimeBits, fTotal ) );
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_FIXDIAG" ) != null ) {
						Console.WriteLine( "  fix {0} {1}: now {2}", nFix, XB.Name, sDiff ?? "same" );
					}
#endif
				}
				Mtx.Bones.Add( Bone );
				if( sDiff == null ) {
					R.BonesSame++;
				} else {
					R.BonesDiffer++;
				}
			}
			_KeepTimeFormat( Mtx, Retail );
			R.Mtx = Mtx;
			string sError;
			R.Rebuilt = Compile( Mtx, O, out sError );
			R.Difference = R.Rebuilt == null ? sError : Differs( Retail, R.Rebuilt );
			return R;
		}

		// pasm never looks at the frame it judges, only at the slerp from the last key toward the
		// next frame, so a pose the frames on either side share (a finger flicked straight and
		// back in one frame) is dropped.  Where the compile loses one of retail's orientation
		// keys, the frame after it is moved 1-4 steps (1/16384, ~0.007 deg a step) toward that
		// key, and kept when fewer keys go missing...
		static int _MissingOKeys( XbAnimBone Got, List<_Key> Q, float fTotal, int nTimeBits, HashSet<float> Skip, out _Key First ) {
			HashSet<float> GotO = new HashSet<float>( _Keys( Got.O, fTotal, nTimeBits, XbAnim.O_SCALE ).Select( k => k.Secs ) );
			List<_Key> Missing = Q.Where( k => !GotO.Contains( k.Secs ) ).ToList();
			First = Missing.FirstOrDefault( k => !Skip.Contains( k.Secs ) );
			return Missing.Count;
		}

		static MtxBone _RevealKeys( string sName, _BoneSource Src, List<_Key> S, List<_Key> T, List<_Key> Q, bool bTComp, bool bOComp, float fTol,
									int nTimeBits, float fTotal, MtxBone Bone, ref int nInexact ) {
			HashSet<float> Skip = new HashSet<float>();
			_Key K;
			int nMissing = _MissingOKeys( CompileBone( Bone, bTComp, bOComp, fTol, nTimeBits, fTotal ), Q, fTotal, nTimeBits, Skip, out K );
			while( K != null ) {
				Skip.Add( K.Secs );
				int kQ = Q.IndexOf( K ), i = Src.Times.IndexOf( K.Secs );
				if( kQ < 1 || i < 0 || i + 1 >= Src.Times.Count || Q[kQ].Fixed == null || Q[kQ - 1].Fixed == null ) {
					_MissingOKeys( CompileBone( Bone, bTComp, bOComp, fTol, nTimeBits, fTotal ), Q, fTotal, nTimeBits, Skip, out K );
					continue;
				}
				float tNext = Src.Times[i + 1];
				float[] fWas;
				Src.OOff.TryGetValue( tNext, out fWas );
				// The component moving most from the key before to this one, in its direction...
				int j = Enumerable.Range( 0, 4 ).OrderByDescending( c => Math.Abs( Q[kQ].Fixed[c] - Q[kQ - 1].Fixed[c] ) ).First();
				int nDir = Q[kQ].Fixed[j] >= Q[kQ - 1].Fixed[j] ? 1 : -1;
				bool bKept = false;
				for( int nSteps = 1; nSteps <= 4 && !bKept; nSteps++ ) {
					float[] fOff = fWas != null ? (float[])fWas.Clone() : new float[4];
					fOff[j] += nDir * nSteps;
					Src.OOff[tNext] = fOff;
					int nTried = 0;
					MtxBone Tried = _Frames( sName, Src, S, T, Q, bTComp, ref nTried );
					_Key KNext;
					int nNow = _MissingOKeys( CompileBone( Tried, bTComp, bOComp, fTol, nTimeBits, fTotal ), Q, fTotal, nTimeBits, Skip, out KNext );
					if( nNow < nMissing ) {
						Bone = Tried;
						nMissing = nNow;
						bKept = true;
					}
				}
				if( !bKept ) {
					if( fWas != null ) {
						Src.OOff[tNext] = fWas;
					} else {
						Src.OOff.Remove( tNext );
					}
				}
				_MissingOKeys( CompileBone( Bone, bTComp, bOComp, fTol, nTimeBits, fTotal ), Q, fTotal, nTimeBits, Skip, out K );
			}
			return Bone;
		}

		// pasm picks u8/u16/f32 key times from the shortest step between frames: frames only at
		// keys can leave none as short as retail's.  Add a frame 1/30 s in where a bone's first
		// two frames hold still (nothing changes, so nothing is kept)...
		static void _KeepTimeFormat( MtxFile Mtx, XbAnim Retail ) {
			float fTotal = Retail.TotalSecs, fMin = float.MaxValue;
			foreach( MtxBone B in Mtx.Bones ) {
				for( int k = 0; k + 1 < B.Frames.Count; k++ ) {
					fMin = Math.Min( fMin, (float)((double)B.Frames[k + 1].Secs - B.Frames[k].Secs) );
				}
			}
			int nWouldBe = fTotal < (float)(128.0 * fMin) ? 8 : fTotal < (float)(32768.0 * fMin) ? 16 : 32;
			if( nWouldBe <= Retail.TimeBits || Retail.TimeBits == 32 ) {
				return;
			}
			float t1 = _GridSecs( 1 );
			foreach( MtxBone B in Mtx.Bones ) {
				if( B.Frames.Count >= 2 && B.Frames[1].Secs > t1 && B.Frames[0].M.SequenceEqual( B.Frames[1].M ) ) {
					B.Frames.Insert( 1, new MtxFrame { Secs = t1, M = (float[])B.Frames[0].M.Clone() } );
					return;
				}
			}
		}

		static MtxBone _Frames( string sName, _BoneSource Src, List<_Key> S, List<_Key> T, List<_Key> Q, bool bTComp, ref int nInexact ) {
			MtxBone Bone = new MtxBone { Name = sName };
			int n = Src.Times.Count;
			// Translations: keys at their 1/256 step (anywhere inside it: pasm stores the step but
			// tests the next frames against the full value, so TOff can move it), between them
			// pasm's own lerp from the last key toward the next frame, worked from the next key
			// back so each is what pasm compares...
			float[][] Pos = new float[n][];
			Func<float, float[], float[]> Nudged = ( t, p ) => {
				float[] fOff;
				if( Src.TOff.TryGetValue( t, out fOff ) ) {
					// Fixed point: inside the 1/256 step; f32: units (only between keys, under pasm's 0.01)...
					return p.Select( (f, j) => (float)((double)f + (bTComp ? fOff[j] / XbAnim.T_SCALE : fOff[j])) ).ToArray();
				}
				return p;
			};
			for( int i = 0; i < n; i++ ) {
				int kT = _Before( T, Src.Times[i] );
				if( T[kT].Secs == Src.Times[i] ) {
					Pos[i] = bTComp ? Nudged( Src.Times[i], T[kT].Val ) : T[kT].Val;		// f32 keys are exact
				}
			}
			for( int i = n - 1; i >= 0; i-- ) {
				float t = Src.Times[i];
				int kT = _Before( T, t );
				if( T[kT].Secs != t ) {
					float[] pLast = Pos[Src.Times.IndexOf( T[kT].Secs )];
					float fSlider = (float)(((double)t - T[kT].Secs) / ((double)Src.Times[i + 1] - T[kT].Secs));
					float[] p = _Lerp3( fSlider, pLast, Pos[i + 1] );
					if( bTComp ) {
						p = p.Select( f => XbAnim.FixedCenter( _CompT( f ), XbAnim.T_SCALE ) ).ToArray();
					}
					Pos[i] = Nudged( t, p );
				}
			}
			float[] mLastKey = null;		// The last orientation key frame's matrix
			for( int i = 0; i < n; i++ ) {
				float t = Src.Times[i];
				int kS = _Before( S, t ), kQ = _Before( Q, t );
				float fScale = S[kS].Secs == t || kS + 1 >= S.Count ? S[kS].Val[0]
					: (float)((double)S[kS].Val[0] + ((double)S[kS + 1].Val[0] - S[kS].Val[0]) * ((double)t - S[kS].Secs) / ((double)S[kS + 1].Secs - S[kS].Secs));
				float fRow = _ScaleFor( fScale );
				float[] m;
				float[] qOver;
				if( Src.OnPath && Q[kQ].Fixed != null ) {
					// Sources that must play like retail: every orientation (keys, and the frames
					// between on retail's slerp) a matrix pasm turns into the right direction 0.04%
					// short of unit.  pasm's test only keeps a frame whose steps' dot product falls
					// under 16384^2 (threshold 0), which quaternions any longer than 1 can miss...
					float[] q = FQuat.Normalized( Q[kQ].Val );
					if( Q[kQ].Secs != t && kQ + 1 < Q.Count ) {
						float fU = (float)(((double)t - Q[kQ].Secs) / ((double)Q[kQ + 1].Secs - Q[kQ].Secs));
						q = FQuat.Normalized( FQuat.Slerp( fU, q, FQuat.Normalized( Q[kQ + 1].Val ) ) );
					}
					float[] fPathOff;
					if( Src.OOff.TryGetValue( t, out fPathOff ) ) {
						// A frame moved a few 1/16384 steps so pasm keeps the key before it (_RevealKeys)...
						q = q.Select( (f, j) => (float)((double)f + fPathOff[j] / XbAnim.O_SCALE) ).ToArray();
					}
					// The solver can miss w by several steps, mostly long: what pasm gets back must
					// stay clearly short of 16384, so shorter targets are tried until it does (the
					// game builds its matrices from unnormalized quaternions: 0.4% short bends a
					// bone's matrix by at most ~0.4% of its length)...
					bool bExact = false;
					m = null;
					foreach( double fShort in new[] { _SHORT, 0.999, 0.998, 0.996 } ) {
						float[] qShort = q.Select( f => (float)(f * fShort) ).ToArray();
						m = _OrientMatrix( qShort, qShort.Select( f => (int)_CompO( f ) ).ToArray(), fScale, null, out bExact );
						float[] qGot = PasmMath.BuildQuatT( _MatchScale( (float[])m.Clone(), fScale ) );
						double fLen = Math.Sqrt( qGot.Sum( f => (double)_CompO( f ) * _CompO( f ) ) );
						if( fLen < 16384.0 * _SHORT_ENOUGH ) {
							break;
						}
					}
					if( !bExact ) {
						nInexact++;
					}
				} else if( Src.OAt.TryGetValue( t, out qOver ) ) {
					m = new float[12];
					FQuat.ToMtx( qOver, fRow, m, 0 );
				} else if( Q[kQ].Secs == t ) {
					bool bExact;
					float[] fOOff;
					Src.OOff.TryGetValue( t, out fOOff );
					m = _OrientMatrix( Q[kQ].Fixed != null ? FQuat.Normalized( Q[kQ].Val ) : Q[kQ].Val, Q[kQ].Fixed, fScale, fOOff, out bExact );
					if( !bExact && fOOff != null ) {
						// The nudge was out of reach: the plain target...
						m = _OrientMatrix( Q[kQ].Fixed != null ? FQuat.Normalized( Q[kQ].Val ) : Q[kQ].Val, Q[kQ].Fixed, fScale, null, out bExact );
					}
					if( !bExact ) {
						nInexact++;
					}
				} else {
					// Between orientation keys: the last key held, with the key frame's own rotation
					// (pasm then works out the very same quaternion, so the test short-circuits on
					// equal steps).  pasm only ever tests the last key against the slerp toward the
					// next frame, so a held frame never adds a key...
					m = new float[12];
					if( Src.OnPath && kQ + 1 < Q.Count ) {
						// ...or, for sources that must play the same on any CPU, on retail's path
						// (the slerp between the keys, as the game plays it): a frame pasm keeps
						// there changes nothing...
						float fU = (float)(((double)t - Q[kQ].Secs) / ((double)Q[kQ + 1].Secs - Q[kQ].Secs));
						FQuat.ToMtx( FQuat.Normalized( FQuat.Slerp( fU, FQuat.Normalized( Q[kQ].Val ), FQuat.Normalized( Q[kQ + 1].Val ) ) ), fRow, m, 0 );
					} else if( mLastKey != null ) {
						Array.Copy( mLastKey, m, 9 );
					} else {
						FQuat.ToMtx( FQuat.Normalized( Q[kQ].Val ), fRow, m, 0 );
					}
				}
				if( Q[kQ].Secs == t && !Src.OAt.ContainsKey( t ) ) {
					mLastKey = (float[])m.Clone();
				}
				m = _MatchScale( m, fScale );
				m[9] = Pos[i][0]; m[10] = Pos[i][1]; m[11] = Pos[i][2];
				Bone.Frames.Add( new MtxFrame { Secs = t, M = m } );
			}
			return Bone;
		}

		// Where the compiled bone first parts from retail, change the frames around it...
		static bool _Fix( XbAnimBone XB, _BoneSource Src, List<_Key> S, List<_Key> T, List<_Key> Q, bool bTComp, bool bOComp, float fTol,
						  int nTimeBits, float fTotal, ref MtxBone Bone, ref int nInexact ) {
			XbAnimBone Got = CompileBone( Bone, bTComp, bOComp, fTol, nTimeBits, fTotal );
			// The first translation and orientation keys that differ in time; the earlier is
			// fixed first (a key in the wrong place moves every test after it)...
			int nT = Math.Min( Got.T.Unit.Length, XB.T.Unit.Length ), kT = 0;
			while( kT < nT && Got.T.Unit[kT] == XB.T.Unit[kT] ) {
				kT++;
			}
			int n = Math.Min( Got.O.Unit.Length, XB.O.Unit.Length );
			int k = 0;
			while( k < n && Got.O.Unit[k] == XB.O.Unit[k] ) {
				k++;
			}
			long nTAt = kT < nT ? Math.Min( (long)Got.T.Unit[kT], XB.T.Unit[kT] ) : kT < Math.Max( Got.T.Unit.Length, XB.T.Unit.Length ) ? long.MaxValue - 1 : long.MaxValue;
			long nOAt = k < n ? Math.Min( (long)Got.O.Unit[k], XB.O.Unit[k] ) : k < Math.Max( Got.O.Unit.Length, XB.O.Unit.Length ) ? long.MaxValue - 1 : long.MaxValue;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_FIXDIAG" ) != null ) {
				Console.WriteLine( "    first T mismatch at unit {0} (key {1}), O at unit {2} (key {3}: retail {4}, here {5})", nTAt, kT, nOAt, k,
					k < XB.O.Unit.Length ? XB.O.Unit[k].ToString() : "-", k < Got.O.Unit.Length ? Got.O.Unit[k].ToString() : "-" );
			}
#endif
			if( nTAt < nOAt && !bTComp && kT < XB.T.Unit.Length && (kT >= Got.T.Unit.Length || Got.T.Unit[kT] > XB.T.Unit[kT]) ) {
				// The same with f32 translations: pasm keeps a frame more than 0.01 off the lerp,
				// so the next frame (put in, if the next is a key) can be moved 0.0098 toward the
				// bend and still not be kept itself...
				float tKey = T[kT].Secs, tPrev = T[kT - 1].Secs;
				int i = Src.Times.IndexOf( tKey );
				if( i < 0 || i + 1 >= Src.Times.Count ) {
					return false;
				}
				float tNext = Src.Times[i + 1];
				if( T.Any( x => x.Secs == tNext ) ) {
					float tIns = _GridSecs( (int)Math.Round( tKey * 30.0 ) + 1 );
					if( !_Between( tKey, tIns, tNext ) ) {
						return false;
					}
					Src.Times.Insert( i + 1, tIns );
					Bone = _Frames( XB.Name, Src, S, T, Q, bTComp, ref nInexact );
					return true;
				}
				int nTry = _Tries( Src, -tKey - 8.0f );
				if( nTry > 6 ) {
					return false;
				}
				float[] pPrev = T[kT - 1].Val, pKey = T[kT].Val, pNext = Bone.Frames[i + 1].M.Skip( 9 ).Take( 3 ).ToArray();
				float[] fWas;
				if( Src.TOff.TryGetValue( tNext, out fWas ) ) {
					pNext = pNext.Select( (f, j) => f - fWas[j] ).ToArray();
				}
				double fS = ((double)tKey - tPrev) / ((double)tNext - tPrev);
				double[] fDev = Enumerable.Range( 0, 3 ).Select( j => pPrev[j] * (1.0 - fS) + pNext[j] * fS - pKey[j] ).ToArray();
				double fLen = Math.Sqrt( fDev.Sum( d => d * d ) );
				float[] fOff = new float[3];
				if( nTry == 0 && fLen > 1e-7 ) {
					for( int j = 0; j < 3; j++ ) { fOff[j] = (float)(0.0098 * fDev[j] / fLen); }
				} else {
					int nAxis = (nTry == 0 ? 0 : nTry - 1);
					fOff[nAxis / 2 % 3] = (nAxis & 1) != 0 ? -0.0098f : 0.0098f;
				}
#if LMTOOLS
if( Environment.GetEnvironmentVariable( "UNPASM_FIXDIAG" ) != null ) {					Console.WriteLine( "    f32 T nudge try {0} at {1}: next {2}, dev {3:G4} ({4})", nTry, tKey, tNext, fLen, string.Join( " ", fOff ) );				}
#endif
				Src.TOff[tNext] = fOff;
				Bone = _Frames( XB.Name, Src, S, T, Q, bTComp, ref nInexact );
				return true;
			}
			if( nTAt < nOAt && bTComp && kT < XB.T.Unit.Length && (kT >= Got.T.Unit.Length || Got.T.Unit[kT] > XB.T.Unit[kT]) ) {
				// Retail keeps a translation key pasm here doesn't: pasm compares it with the
				// lerp from the last key toward the next frame, so nudge that frame inside its
				// 1/256 step (it stays on its own line, so it isn't kept itself)...
				float tKey = T[kT].Secs;
				int i = Src.Times.IndexOf( tKey );
				if( i < 0 || i + 1 >= Src.Times.Count ) {
					return false;
				}
				// ...the next frame first, then the last key (both keep their own steps)...
				float tNext = Src.Times[i + 1], tLastKey = T[kT - 1].Secs;
				int nTry;
				Src.Tries.TryGetValue( -tKey - 1.0f, out nTry );
				Src.Tries[-tKey - 1.0f] = nTry + 1;
				if( nTry >= 28 ) {
					return false;
				}
				int nCombo = nTry % 14;
				float[] fOff = new float[3];
				if( nCombo < 6 ) {
					fOff[nCombo / 2] = (nCombo & 1) != 0 ? -0.45f : 0.45f;
				} else {
					for( int j = 0; j < 3; j++ ) {
						fOff[j] = ((nCombo - 6) >> j & 1) != 0 ? -0.45f : 0.45f;
					}
				}
				Src.TOff[nTry < 14 ? tNext : tLastKey] = fOff;
				Bone = _Frames( XB.Name, Src, S, T, Q, bTComp, ref nInexact );
				return true;
			}
			if( nTAt < nOAt ) {
				return false;
			}
			if( k < XB.O.Unit.Length && (k >= Got.O.Unit.Length || Got.O.Unit[k] > XB.O.Unit[k]) ) {
				// Retail keeps a key pasm here doesn't.  pasm tests the last key against the
				// slerp toward the next frame: first pull that frame past the key, then nudge the
				// two keys involved inside their steps...
				float tKey = Q[k].Secs, tLast = Q[k - 1].Secs;
				int i = Src.Times.IndexOf( tKey );
				if( i < 0 || i + 1 >= Src.Times.Count ) {
					return false;
				}
				float tNext = Src.Times[i + 1];
				bool bNextIsKey = Q.Any( x => x.Secs == tNext );
				int nPulls = _Peek( Src, -tKey - 5.0f );
				if( nPulls < 6 ) {
					if( bNextIsKey ) {
						int kGrid = (int)Math.Round( tKey * 30.0 ) + 1;
						float tIns = _GridSecs( kGrid );
						if( _Between( tKey, tIns, tNext ) ) {
							Src.Times.Insert( i + 1, tIns );
							tNext = tIns;
							bNextIsKey = false;
						}
					}
					if( !bNextIsKey ) {
						_Tries( Src, -tKey - 5.0f );
						float[] qLast = FQuat.Normalized( Q[k - 1].Val ), qKey = FQuat.Normalized( Q[k].Val );
						float fS = (float)(((double)tKey - tLast) / ((double)tNext - tLast));
						// The slerp at the key must end up past pasm's threshold (~3.6 degrees between
						// keys): aim it at 6 degrees and more each try, or 1.25x the keys' own angle...
						double fKeysAngle = 2.0 * Math.Acos( Math.Min( 1.0, Math.Abs( PasmMath.Dot( qLast, qKey ) ) ) );
						double fAim = Math.Max( fKeysAngle * 1.25, (6.0 + 2.0 * nPulls) * Math.PI / 180.0 ) / fS;
						Src.OAt[tNext] = FQuat.Normalized( _RotateAway( qLast, qKey, fAim ) );
						Bone = _Frames( XB.Name, Src, S, T, Q, bTComp, ref nInexact );
						return true;
					}
				}
				List<float> Keys = new List<float> { tLast };
				if( bNextIsKey ) {
					Keys.Add( tNext );
				}
				if( !_WiggleO( Src, Keys, -tKey - 6.0f ) ) {
					return false;
				}
				Bone = _Frames( XB.Name, Src, S, T, Q, bTComp, ref nInexact );
				return true;
			}
			if( k < Got.O.Unit.Length ) {
				// pasm keeps a key retail doesn't (free frames hold the last key, so it's the last
				// frame before the next key, right at pasm's threshold): nudge the next and the
				// last key inside their steps...
				float tExtra = Got.O.Secs[k];
				int kNext = Q.FindIndex( x => x.Secs > tExtra );
				if( kNext <= 0 ) {
					return false;
				}
				// A free frame tested against the next key from far before it: pasm's slerp lands
				// near the last key without its exact steps.  Hold the last key one step (1/30 s)
				// before the next key instead, as the exporter's frames would have...
				int iExtra = Src.Times.IndexOf( tExtra );
				bool bExtraIsKey = Q.Any( x => x.Secs == tExtra );
				if( !bExtraIsKey && iExtra >= 0 && iExtra + 1 < Src.Times.Count && Src.Times[iExtra + 1] == Q[kNext].Secs ) {
					float tHold = _GridSecs( (int)Math.Round( Q[kNext].Secs * 30.0 ) - 1 );
					if( _Between( tExtra, tHold, Q[kNext].Secs ) && !Src.Times.Contains( tHold ) ) {
						Src.Times.Insert( iExtra + 1, tHold );
						Bone = _Frames( XB.Name, Src, S, T, Q, bTComp, ref nInexact );
						return true;
					}
				}
				if( !_WiggleO( Src, new List<float> { Q[kNext].Secs, Q[kNext - 1].Secs }, -tExtra - 7.0f ) ) {
					return false;
				}
				Bone = _Frames( XB.Name, Src, S, T, Q, bTComp, ref nInexact );
				return true;
			}
			return false;
		}

		// The next of 24 nudges (0.4 of a step: one component either way, then all sixteen
		// sign patterns) for each of the keys in turn; false when they're used up...
		static bool _WiggleO( _BoneSource Src, List<float> Keys, float fId ) {
			int nTry = _Tries( Src, fId );
			if( nTry >= 24 * Keys.Count ) {
				return false;
			}
			int nCombo = nTry % 24;
			float[] fOff = new float[4];
			if( nCombo < 8 ) {
				fOff[nCombo / 2] = (nCombo & 1) != 0 ? -0.4f : 0.4f;
			} else {
				for( int j = 0; j < 4; j++ ) {
					fOff[j] = ((nCombo - 8) >> j & 1) != 0 ? -0.4f : 0.4f;
				}
			}
			Src.OOff[Keys[nTry / 24]] = fOff;
			return true;
		}

		static int _Peek( _BoneSource Src, float t ) {
			int n;
			Src.Tries.TryGetValue( t, out n );
			return n;
		}

		// The 3x3 scaled as a whole until pasm's scale (its approximate length of the right
		// vector, clamped to 1 within 1%) is fScale exactly; uniform, so the rotation pasm
		// works out is (nearly) the same...
		static float[] _MatchScale( float[] m, float fScale ) {
			for( int nTry = 0; nTry < 64; nTry++ ) {
				float fGot = _Clamp1( PasmMath.Mag( m, 0 ) );
				if( fGot == fScale ) {
					break;
				}
				double fFactor = (double)fScale / (fGot == 1.0f ? PasmMath.Mag( m, 0 ) : fGot);
				if( nTry > 8 ) {
					fFactor = fGot < fScale ? 1.0 + 1e-7 * (nTry - 8) : 1.0 - 1e-7 * (nTry - 8);
				}
				for( int j = 0; j < 9; j++ ) {
					m[j] = (float)(m[j] * fFactor);
				}
			}
			return m;
		}

		// A frame put in at tIns must be most of a 1/30 s step from both sides: pasm picks the
		// key times' format (u8/u16/f32) from the shortest step between frames...
		static bool _Between( float tA, float tIns, float tB ) {
			const float fGap = 0.9f / 30.0f;
			return tIns - tA >= fGap && tB - tIns >= fGap;
		}

		// How many times a frame's orientation was changed before (and count this one)...
		static int _Tries( _BoneSource Src, float t ) {
			int n;
			Src.Tries.TryGetValue( t, out n );
			Src.Tries[t] = n + 1;
			return n;
		}

		// q0 turned by fAngle (radians of rotation) toward q1, or about x when they're the same...
		static float[] _RotateAway( float[] q0, float[] q1, double fAngle ) {
			double fKeys = 2.0 * Math.Acos( Math.Min( 1.0, Math.Abs( PasmMath.Dot( q0, q1 ) ) ) );
			if( fKeys > 1e-5 ) {
				return _SlerpBeyond( q0, q1, (float)(fAngle / fKeys) );
			}
			double h = Math.Min( fAngle, Math.PI * 0.9 ) / 2.0, c = Math.Cos( h ), s = Math.Sin( h );
			// q0 * (s, 0, 0, c)...
			return new[] { (float)(q0[3] * s + q0[0] * c), (float)(q0[1] * c + q0[2] * s), (float)(q0[2] * c - q0[1] * s), (float)(q0[3] * c - q0[0] * s) };
		}

		// q0 -> q1 continued to fFactor (1 = q1)...
		static float[] _SlerpBeyond( float[] q0, float[] q1, float fFactor ) {
			double fDot = PasmMath.Dot( q0, q1 );
			float[] b = fDot < 0 ? new[] { -q1[0], -q1[1], -q1[2], -q1[3] } : q1;
			double fAngle = Math.Acos( Math.Min( 1.0, Math.Abs( fDot ) ) );
			if( fAngle < 1e-7 ) {
				return (float[])q1.Clone();
			}
			double fNew = Math.Min( fAngle * fFactor, Math.PI * 0.45 );
			double s0 = Math.Sin( fAngle - fNew ) / Math.Sin( fAngle ), s1 = Math.Sin( fNew ) / Math.Sin( fAngle );
			return new[] { (float)(s0 * q0[0] + s1 * b[0]), (float)(s0 * q0[1] + s1 * b[1]), (float)(s0 * q0[2] + s1 * b[2]), (float)(s0 * q0[3] + s1 * b[3]) };
		}
	}
}
