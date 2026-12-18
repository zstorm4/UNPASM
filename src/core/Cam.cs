//////////////////////////////////////////////////////////////////////////////////////
// Cam.cs - camera paths: pasm's camera compiler ported, the game's playback, and
// camplay (how differently two builds' cameras play).
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Source (.cam, the Max exporter, App/pasm2/cam_file_def.h): CamInfo_t (104 bytes) then
// CamFrame_t[] (fSecsFromStart, fFOV, CFMtx43 = right, up, front, pos), one per Max
// frame.
//
// Compiled (ConvertCamFiles.cpp, Lib/Fang2/fcamanim.h): FCamAnim_t (64 bytes: name,
// total and 1/total seconds, flags, the F/T/O key counts, the key time count, then
// offsets to the key times, the three index arrays and the three key arrays), the f32
// key times, the u16 time indexes, f32 FOV keys, CFVec3 positions, CFQuatA orientations
// (16-byte aligned).  A frame keeps a channel's key when it isn't linear from the last
// kept key to the next frame: FOV off by more than 0.001, position by more than 0.001
// units, or the orientation's dot with the slerp under 0.9999 (unnormalized: pasm's
// quaternion comes from CFQuat::BuildQuat() with fmath_Sqrt, rcpss of rsqrtss, so how
// long it is depends on the CPU).  The first and last frames keep all three.
//
// Playback (fcamanim.cpp CFCamAnimInst::ComputeFrame()): FOV and position lerped,
// orientation slerped between the keys either side of the time (the same key twice:
// that key).
//
// The port (PasmCam.Compile, PasmMath's CFQuat::BuildQuat/ReceiveSlerpOf as pasm.exe's
// x87 code runs them) gives the user's AMD pasm builds byte for byte (40 of 40).  Sources
// (SteerOrientation): FOV and position as the game plays them; each frame's rotation
// chosen, through the port, so pasm keeps retail's orientation keys with retail's values
// (key frames: a matrix that makes retail's quaternion, MatrixFor; frames between: on
// the played path, a few reachable steps longer or shorter, or bent slightly off it,
// wherever that decides pasm's test; checked two frames ahead).
//
// Since 12/17 a camera is first rebuilt as true rotations (CamRev.cs) and SteerOrientation
// is what is left for one the port does not compile back, and for a PC whose CPU does not
// do Intel's rcpss / rsqrtss.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/06/26 3DS port    Created.
// 12/11/26 unpasm      One source for unpasm and lmtools: CamCommands, PasmCam.Compile and the trace / steer logs behind LMTOOLS.
// 12/17/26 unpasm      PasmCam.Compile in both programs: a rebuilt source (CamRev.cs) is kept when it compiles back.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	// A compiled camera path (FCamAnim_t)...
	class CamAnim {
		public string Name;
		public float Total;
		public float[] FSecs, F;
		public float[] TSecs;
		public float[][] T;
		public float[] OSecs;
		public float[][] O;

		public static CamAnim Read( byte[] a ) {
			CamAnim C = new CamAnim { Name = Bin.Str( a, 0, 16 ), Total = Bin.F32( a, 16 ) };
			int nF = Bin.U16( a, 26 ), nT = Bin.U16( a, 28 ), nO = Bin.U16( a, 30 ), nTimes = Bin.U16( a, 32 );
			int nTimesAt = (int)Bin.U32( a, 36 ), nFIdx = (int)Bin.U32( a, 40 ), nTIdx = (int)Bin.U32( a, 44 ), nOIdx = (int)Bin.U32( a, 48 );
			int nFAt = (int)Bin.U32( a, 52 ), nTAt = (int)Bin.U32( a, 56 ), nOAt = (int)Bin.U32( a, 60 );
			float[] Times = new float[nTimes];
			for( int i = 0; i < nTimes; i++ ) {
				Times[i] = Bin.F32( a, nTimesAt + i * 4 );
			}
			C.FSecs = new float[nF]; C.F = new float[nF];
			C.TSecs = new float[nT]; C.T = new float[nT][];
			C.OSecs = new float[nO]; C.O = new float[nO][];
			for( int k = 0; k < nF; k++ ) {
				C.FSecs[k] = Times[Bin.U16( a, nFIdx + k * 2 )];
				C.F[k] = Bin.F32( a, nFAt + k * 4 );
			}
			for( int k = 0; k < nT; k++ ) {
				C.TSecs[k] = Times[Bin.U16( a, nTIdx + k * 2 )];
				C.T[k] = new float[] { Bin.F32( a, nTAt + k * 12 ), Bin.F32( a, nTAt + k * 12 + 4 ), Bin.F32( a, nTAt + k * 12 + 8 ) };
			}
			for( int k = 0; k < nO; k++ ) {
				C.OSecs[k] = Times[Bin.U16( a, nOIdx + k * 2 )];
				C.O[k] = new float[] { Bin.F32( a, nOAt + k * 16 ), Bin.F32( a, nOAt + k * 16 + 4 ), Bin.F32( a, nOAt + k * 16 + 8 ), Bin.F32( a, nOAt + k * 16 + 12 ) };
			}
			return C;
		}

		// The keys either side of t, as ComputeFrame() picks them (the last key at or before t)...
		static int _Seg( float[] Secs, float t ) {
			int k = 0;
			while( k < Secs.Length - 1 && Secs[k + 1] < t ) {
				k++;
			}
			return k;
		}

		// ComputeFrame(), in exact maths: the full FOV (radians), the orientation as stored
		// (not normalized), the position...
		public void Pose( float t, out double fFov, out double[] q, out double[] p ) {
			if( t <= 0.0f || t >= Total ) {
				int kF = t <= 0.0f ? 0 : F.Length - 1, kT = t <= 0.0f ? 0 : T.Length - 1, kO = t <= 0.0f ? 0 : O.Length - 1;
				fFov = F[kF];
				p = T[kT].Select( v => (double)v ).ToArray();
				q = O[kO].Select( v => (double)v ).ToArray();
				return;
			}
			int f = _Seg( FSecs, t );
			fFov = F[f] == F[f + 1] ? F[f] : F[f] + (F[f + 1] - F[f]) * (t - FSecs[f]) / (FSecs[f + 1] - FSecs[f]);
			int n = _Seg( TSecs, t );
			double u = (t - TSecs[n]) / (TSecs[n + 1] - TSecs[n]);
			p = new double[3];
			for( int j = 0; j < 3; j++ ) {
				p[j] = T[n][j] * (1.0 - u) + T[n + 1][j] * u;
			}
			int o = _Seg( OSecs, t );
			if( O[o].SequenceEqual( O[o + 1] ) ) {
				q = O[o].Select( v => (double)v ).ToArray();
				return;
			}
			q = _Slerp( (t - OSecs[o]) / (OSecs[o + 1] - OSecs[o]), O[o], O[o + 1] );
		}

		static double[] _Slerp( double u, float[] a, float[] b ) {
			double c = a[0] * (double)b[0] + a[1] * (double)b[1] + a[2] * (double)b[2] + a[3] * (double)b[3];
			double s = c < 0.0 ? -1.0 : 1.0;
			c = Math.Min( 1.0, Math.Abs( c ) );
			double w0, w1;
			if( 1.0 - c * c > 1e-8 ) {
				double th = Math.Acos( c ), sn = Math.Sin( th );
				w0 = Math.Sin( (1.0 - u) * th ) / sn;
				w1 = Math.Sin( u * th ) / sn;
			} else {
				w0 = 1.0 - u;
				w1 = u;
			}
			double[] q = new double[4];
			for( int j = 0; j < 4; j++ ) {
				q[j] = w0 * a[j] + s * w1 * b[j];
			}
			return q;
		}
	}

	// pasm's camera compiler (ConvertCamFiles.cpp CompressCamFile() and ConvertFile()),
	// with pasm's maths (PasmMath: Intel's or this PC's rsqrtss/rcpss)...
	static class PasmCam {
		// One exporter frame...
		public class Frame {
			public float Secs, Fov;
			public float[] M = new float[12];		// right, up, front, pos
		}

#if LMTOOLS
		public static string NameOf( byte[] src ) { return Bin.Str( src, 12, 16 ); }

		// UNPASM_CAMTRACE=<camera name>,<from s>,<to s>: the orientation test at each frame there...
		static readonly Tuple<string, float, float> _sTrace = _ReadTrace();
		static Tuple<string, float, float> _ReadTrace() {
			string s = Environment.GetEnvironmentVariable( "UNPASM_CAMTRACE" );
			if( string.IsNullOrEmpty( s ) ) {
				return null;
			}
			string[] a = s.Split( ',' );
			return Tuple.Create( a[0], float.Parse( a[1], CultureInfo.InvariantCulture ), float.Parse( a[2], CultureInfo.InvariantCulture ) );
		}

		public static List<Frame> ReadSource( byte[] src ) {
			int nFrames = (int)Bin.U32( src, 28 );
			List<Frame> Frames = new List<Frame>();
			for( int i = 0; i < nFrames; i++ ) {
				int at = 104 + i * 56;
				Frame F = new Frame { Secs = Bin.F32( src, at ), Fov = Bin.F32( src, at + 4 ) };
				for( int j = 0; j < 12; j++ ) {
					F.M[j] = Bin.F32( src, at + 8 + j * 4 );
				}
				Frames.Add( F );
			}
			return Frames;
		}

#endif
		static float _Mag( float x, float y, float z ) {
			return PasmMath.Sqrt( (float)((double)x * x + (double)y * y + (double)z * z) );
		}

		// The orientation test: the frame at fTime (qCur) keeps a key unless the slerp from the
		// last key (qPrev at fPrevTime) toward the next frame (qNext at fNextTime) lands on it
		// (dot of the two, unnormalized, at least 0.9999; fDot as x87 holds it)...
		public static bool KeepOrient( float[] qPrev, float fPrevTime, float[] qCur, float fTime, float[] qNext, float fNextTime, out double fDot ) {
			float fSlider = (float)(((double)fTime - fPrevTime) / ((double)fNextTime - fPrevTime));
			float[] qInterp = PasmMath.Slerp( fSlider, qPrev, qNext );
			fDot = PasmMath.Dot( qInterp, qCur );
			return fDot < 0.9999f;
		}

		//==============================================================================
		// Sources that compile back to retail's orientation keys
		//==============================================================================

		// Which matrix entries make each quaternion component in CFQuat::BuildQuat(): for the
		// trace branch (w largest) and the branches where x, y or z is largest, the component,
		// the two entries and the sign it combines them with...
		static readonly int[][][] _PAIRS = {
			new[] { new[] { 1, 3, 1, 1 }, new[] { 2, 2, 6, 1 }, new[] { 3, 5, 7, -1 } },	// x largest
			new[] { new[] { 2, 7, 5, 1 }, new[] { 0, 3, 1, 1 }, new[] { 3, 6, 2, -1 } },	// y largest
			new[] { new[] { 0, 2, 6, 1 }, new[] { 1, 7, 5, 1 }, new[] { 3, 1, 3, -1 } },	// z largest
			new[] { new[] { 0, 5, 7, -1 }, new[] { 1, 6, 2, -1 }, new[] { 2, 1, 3, -1 } },	// w largest (trace)
		};
#if LMTOOLS

		// A rotation part (9 floats) pasm's BuildQuat() turns into a quaternion pointing exactly
		// along q.  The largest component picks the branch (q is negated to make it positive);
		// it comes from 0.5 x fmath_Sqrt( x ), which only reaches some values, so the reachable
		// ones near it are listed and nStep picks one (0 the nearest, +1 the next larger, -1
		// the next smaller...); the other components are scaled with it, so the direction
		// stays exact and only the length moves, in the smallest steps pasm allows.  Each of
		// those comes from an entry plus a small second one tuning it exactly.  The matrix
		// needn't be a rotation: pasm only reads it here...
		public static float[] MatrixFor( float[] qIn, int nStep ) {
			return _Build( _Prepare( qIn ), nStep );
		}
#endif

		// A quaternion's branch and the reachable values of its largest component...
		class Reach {
			public int J, Near;
			public float[] Q;
			public double C;
			public List<float> Comps;
			public List<float[]> Diags;
			public Dictionary<int, float[]> Built = new Dictionary<int, float[]>();
		}

		static Reach _Prepare( float[] qIn ) {
			int j = Enumerable.Range( 0, 4 ).OrderByDescending( k => Math.Abs( qIn[k] ) ).ThenByDescending( k => k ).First();
			float[] q = qIn[j] < 0.0f ? qIn.Select( v => -v ).ToArray() : (float[])qIn.Clone();
			// The diagonal, as a function of the square root's input, and what each gives...
			SortedDictionary<float, float[]> ByComp = new SortedDictionary<float, float[]>();
			double c = q[j], fD = 4.0 * c * c;
			for( int k = -96; k <= 96; k++ ) {
				float[] m = _Diagonal( (float)(fD * (1.0 + k / 16384.0)), j );
				if( m == null ) {
					continue;
				}
				float fX = j == 3 ? (float)((double)(float)((double)m[0] + m[4] + m[8]) + 1.0)
					: (float)((double)m[j * 4] - ((double)m[(j + 1) % 3 * 4] + m[(j + 2) % 3 * 4]) + 1.0);
				float fComp = (float)(0.5 * PasmMath.Sqrt( fX ));
				if( !ByComp.ContainsKey( fComp ) ) {
					ByComp[fComp] = m;
				}
			}
			if( ByComp.Count == 0 ) {
				return null;
			}
			Reach R = new Reach { J = j, Q = q, C = c, Comps = ByComp.Keys.ToList(), Diags = ByComp.Values.ToList() };
			for( int k = 1; k < R.Comps.Count; k++ ) {
				if( Math.Abs( R.Comps[k] - c ) < Math.Abs( R.Comps[R.Near] - c ) ) {
					R.Near = k;
				}
			}
			return R;
		}

		static float[] _Build( Reach R, int nStep ) {
			if( R == null ) {
				return null;
			}
			int nAt = Math.Max( 0, Math.Min( R.Comps.Count - 1, R.Near + nStep ) );
			float[] mCached;
			if( R.Built.TryGetValue( nAt, out mCached ) ) {
				return mCached;
			}
			int j = R.J;
			float[] q = R.Q;
			double c = R.C;
			float fC = R.Comps[nAt];
			float[] mOut = (float[])R.Diags[nAt].Clone();
			float fXo = j == 3 ? (float)((double)(float)((double)mOut[0] + mOut[4] + mOut[8]) + 1.0)
				: (float)((double)mOut[j * 4] - ((double)mOut[(j + 1) % 3 * 4] + mOut[(j + 2) % 3 * 4]) + 1.0);
			double fS = 0.5 / PasmMath.Sqrt( fXo );
			double fScale = fC / c;
			foreach( int[] P in _PAIRS[j] ) {
				float t = (float)(q[P[0]] * fScale);
				double fWant = t / fS;
				float a = (float)fWant;
				float b = (float)((fWant - a) * P[3]);
				Func<float, float, float> Got = ( fa, fb ) => (float)(((double)fa + P[3] * (double)fb) * fS);
				if( Got( a, b ) != t ) {
					// a few neighbours of the small entry...
					float fStep = Math.Max( Math.Abs( b ), 1e-30f ) * 1e-7f + float.Epsilon;
					for( int s = 1; s <= 64 && Got( a, b ) != t; s++ ) {
						float b1 = b + s * fStep * P[3], b2 = b - s * fStep * P[3];
						if( Got( a, b1 ) == t ) { b = b1; } else if( Got( a, b2 ) == t ) { b = b2; }
					}
				}
				mOut[P[1]] = a;
				mOut[P[2]] = b;
			}
			R.Built[nAt] = mOut;
			return mOut;
		}

		// The diagonal that sends BuildQuat() down branch j (3: the trace) with fX as the
		// square root's input, or null where that branch can't be had...
		static float[] _Diagonal( float fX, int j ) {
			float[] m = new float[12];
			if( j == 3 ) {
				if( fX < 1.0f ) {
					return null;			// the trace branch needs fT >= 0
				}
				m[0] = (float)((double)fX - 1.0);
				return m;
			}
			if( fX <= 1.0f + 1e-5f ) {
				return null;			// no room for the diagonal this branch needs
			}
			// The other two at -h and this one at e: fX = e + 2h + 1, with -h < e (this one the
			// largest) and e - 2h < 0 (the trace negative)...
			float h = (float)((fX - 1.0) * 0.5);
			int k1 = (j + 1) % 3, k2 = (j + 2) % 3;
			m[k1 * 4] = -h;
			m[k2 * 4] = -h;
			m[j * 4] = (float)((double)fX - 2.0 * h - 1.0);
			if( !(m[j * 4] > -h) || !((float)((double)m[0] + m[4] + m[8]) < 0.0f) ) {
				return null;
			}
			return m;
		}

		// Each frame's rotation chosen so pasm keeps an orientation key at the frames retail
		// has one (and nowhere else), with retail's values: key frames get the matrix that
		// makes retail's quaternion; the frames between point along the path the game plays
		// between those keys, each a step longer or shorter where that decides pasm's test
		// (only kept frames are stored, so their lengths go nowhere).  The test at a frame
		// depends on the next frame, which is chosen for it.  Frames hold their FOV, position
		// and time already.  Returns how many frames' tests still came out wrong...
		public static int SteerOrientation( List<Frame> Frames, CamAnim Retail, bool bCompress ) {
			int n = Frames.Count;
			HashSet<float> KeyTimes = new HashSet<float>( Retail.OSecs );
			bool[] abKey = Frames.Select( (f, i) => !bCompress || i == 0 || i == n - 1 || KeyTimes.Contains( f.Secs ) ).ToArray();
			Func<int, float[]> Target = i => {
				if( abKey[i] ) {
					int k = Array.IndexOf( Retail.OSecs, Frames[i].Secs );
					if( k >= 0 ) {
						return Retail.O[k];
					}
				}
				double f;
				double[] q, p;
				Retail.Pose( Frames[i].Secs, out f, out q, out p );
				return q.Select( v => (float)v ).ToArray();
			};
			// Each frame's plain version (on the path, its target's length) at a step, cached...
			Reach[] aPlain = new Reach[n];
			Dictionary<long, float[]> Quats = new Dictionary<long, float[]>();
			Func<int, int, float[]> PlainAt = ( i, nStep ) => {
				long nKey = (long)i << 16 | (ushort)(short)nStep;
				float[] q;
				if( !Quats.TryGetValue( nKey, out q ) ) {
					if( aPlain[i] == null ) {
						aPlain[i] = _Prepare( Target( i ) );
					}
					q = PasmMath.BuildQuat( _Build( aPlain[i], nStep ), 0 );
					Quats[nKey] = q;
				}
				return q;
			};
			// What each frame became: its reach (plain or bent), step and quaternion...
			Reach[] aR = new Reach[n];
			int[] aSteps = new int[n];
			float[][] aQ = new float[n][];
			Action<int> Plain = i => { aR[i] = aPlain[i] ?? (aPlain[i] = _Prepare( Target( i ) )); aSteps[i] = 0; aQ[i] = PlainAt( i, 0 ); };
			int[] aPass = Enumerable.Range( 0, 25 ).ToArray();
			int[] aKeep = Enumerable.Range( 0, 25 ).Select( k => -k ).ToArray();
			// A key is stored, so it moves a few steps at most (5 steps: about 0.1% of its length; the game builds its view from the quaternion as it is)...
			int[] aKeyNextKeep = { 0, -1, -2, -3, -4, -5, 1, 2, 3 }, aKeyNextPass = { 0, 1, 2, 3, 4, 5, -1, -2, -3 };
			int[] aAround = { 0, -1, 1, -2, 2, -3, 3, -4, 4, -6, 6, -8, 8, -12, 12 };
			double[] aBend = { 0.0, 0.002, 0.004, 0.006, 0.008, 0.010, 0.013, 0.016, 0.020, 0.025, 0.030 };
			Func<int, int[]> Tries = i => abKey[i + 1] ? (abKey[i] ? aKeyNextKeep : aKeyNextPass) : abKey[i] ? aKeep : aPass;
			// Whether the tests from frame i on (frame i at qI, the last key qP at fTP) can go
			// retail's way for nDepth frames, choosing the frames after plainly...
			Func<int, float[], float, float[], int, bool> Feasible = null;
			Feasible = ( i, qP, fTP, qI, nDepth ) => {
				if( nDepth <= 0 || i + 1 >= n ) {
					return true;
				}
				double fD;
				foreach( int s in Tries( i ) ) {
					float[] qN = PlainAt( i + 1, s );
					bool bK = KeepOrient( qP, fTP, qI, Frames[i].Secs, qN, Frames[i + 1].Secs, out fD );
					if( bK != abKey[i] ) {
						continue;
					}
					if( Feasible( i + 1, bK ? qI : qP, bK ? Frames[i].Secs : fTP, qN, nDepth - 1 ) ) {
						return true;
					}
				}
				return false;
			};
			Plain( 0 );
			float[] qPrev = aQ[0];
			float fPrevTime = Frames[0].Secs;
			// The test at the frame before: its last key, and what it decided...
			float[] qLastPrev = null;
			float fLastPrevTime = 0.0f;
			bool bLastKeep = false;
			int nWrong = 0;
			double fDot;
			for( int i = 0; i + 1 < n; i++ ) {
				if( i == 0 || !bCompress ) {
					Plain( i + 1 );
					if( i > 0 ) {
						qPrev = aQ[i];
						fPrevTime = Frames[i].Secs;
					}
					continue;
				}
				// The test at frame i depends on frame i+1: choose it so pasm decides as retail did,
				// and (looking two frames on) so the tests after can still go retail's way.  A
				// frame between keys may also bend off the path, away from frame i, where a key is
				// wanted at frame i and its length alone can't make pasm see the corner...
				bool bWant = abKey[i];
				Func<float[], Tuple<Reach, int, float[], bool>> Choose = qI => {
					List<Tuple<Reach, int[]>> Cands = new List<Tuple<Reach, int[]>>();
					if( abKey[i + 1] || !bWant ) {
						if( aPlain[i + 1] == null ) {
							aPlain[i + 1] = _Prepare( Target( i + 1 ) );
						}
						Cands.Add( Tuple.Create( aPlain[i + 1], Tries( i ) ) );
					} else {
						foreach( double fBend in aBend ) {
							float[] qBent = fBend == 0.0 ? Target( i + 1 ) : _Bend( Target( i + 1 ), fBend, qPrev, fPrevTime, qI, Frames[i].Secs, Frames[i + 1].Secs );
							Cands.Add( Tuple.Create( fBend == 0.0 ? (aPlain[i + 1] ?? (aPlain[i + 1] = _Prepare( qBent ))) : _Prepare( qBent ), fBend == 0.0 ? aKeep : aAround ) );
						}
					}
					foreach( bool bLook in new[] { true, false } ) {
						foreach( Tuple<Reach, int[]> C in Cands ) {
							foreach( int nStep in C.Item2 ) {
								float[] qN = C.Item1 == aPlain[i + 1] ? PlainAt( i + 1, nStep ) : PasmMath.BuildQuat( _Build( C.Item1, nStep ), 0 );
								double fD;
								bool bKeep = KeepOrient( qPrev, fPrevTime, qI, Frames[i].Secs, qN, Frames[i + 1].Secs, out fD );
								if( bKeep != bWant ) {
									continue;
								}
								if( bLook && !Feasible( i + 1, bKeep ? qI : qPrev, bKeep ? Frames[i].Secs : fPrevTime, qN, 2 ) ) {
									continue;
								}
								return Tuple.Create( C.Item1, nStep, qN, bKeep );
							}
						}
					}
					return null;
				};
				Tuple<Reach, int, float[], bool> Got = Choose( aQ[i] );
				if( Got == null && !bWant && qLastPrev != null && !abKey[i] ) {
					// Frame i becomes a key retail hasn't, so it's stored: give it the length nearest
					// 1 that keeps the test before it as it was, then choose again...
					if( aPlain[i] == null ) {
						aPlain[i] = _Prepare( Target( i ) );
					}
					foreach( int s in Enumerable.Range( -12, 25 ).OrderBy( s => Math.Abs( Math.Sqrt( PlainAt( i, s ).Sum( v => (double)v * v ) ) - 1.0 ) ) ) {
						float[] q = PlainAt( i, s );
						if( KeepOrient( qLastPrev, fLastPrevTime, aQ[i - 1], Frames[i - 1].Secs, q, Frames[i].Secs, out fDot ) == bLastKeep ) {
							aR[i] = aPlain[i];
							aSteps[i] = s;
							aQ[i] = q;
							break;
						}
					}
					Got = Choose( aQ[i] );
				}
				float[] qThis = aQ[i];
				bool bGot;
				if( Got != null ) {
					aR[i + 1] = Got.Item1;
					aSteps[i + 1] = Got.Item2;
					aQ[i + 1] = Got.Item3;
					bGot = Got.Item4;
				} else {
					Plain( i + 1 );
					bGot = KeepOrient( qPrev, fPrevTime, qThis, Frames[i].Secs, aQ[i + 1], Frames[i + 1].Secs, out fDot );
					nWrong++;
#if LMTOOLS
					if( _bSteerLog ) {
						Console.WriteLine( "  steer: {0} at {1:F4} s wanted {2}, got {3} (next {4}a key, last key {5:F4} s, dot {6:R})", Retail.Name, Frames[i].Secs, bWant ? "key" : "none", bGot ? "key" : "none", abKey[i + 1] ? "" : "not ", fPrevTime, fDot );
					}
#endif
				}
				qLastPrev = qPrev;
				fLastPrevTime = fPrevTime;
				bLastKeep = bGot;
				if( bGot ) {
					qPrev = qThis;
					fPrevTime = Frames[i].Secs;
				}
			}
			for( int i = 0; i < n; i++ ) {
				Array.Copy( _Build( aR[i], aSteps[i] ), 0, Frames[i].M, 0, 9 );
			}
			return nWrong;
		}

		// q (a frame between keys) moved off the path by fBend (quaternion units: 0.01 is about
		// 1.15 degrees of rotation), the way that moves pasm's slerp at frame i (from the last
		// key toward this frame) further from frame i...
		static float[] _Bend( float[] q, double fBend, float[] qPrev, float fPrevTime, float[] qI, float fTime, float fNextTime ) {
			double[] u = _Unit( q.Select( v => (double)v ).ToArray() );
			double s = ((double)fTime - fPrevTime) / ((double)fNextTime - fPrevTime);
			double[] p = _Unit( qPrev.Select( v => (double)v ).ToArray() ), c = _Unit( qI.Select( v => (double)v ).ToArray() );
			if( _Dot( p, u ) < 0.0 ) {
				p = p.Select( v => -v ).ToArray();
			}
			double[] sl = _Unit( p.Select( (v, k) => v * (1.0 - s) + u[k] * s ).ToArray() );
			if( _Dot( sl, c ) < 0.0 ) {
				c = c.Select( v => -v ).ToArray();
			}
			double[] d = sl.Select( (v, k) => v - c[k] ).ToArray();
			double fAlong = _Dot( d, u );
			double[] t = d.Select( (v, k) => v - fAlong * u[k] ).ToArray();
			double fLen = Math.Sqrt( _Dot( t, t ) );
			if( fLen < 1e-9 ) {
				// no corner at all: any way off the path will do, so long as it's off it...
				double[] w = { -u[1], u[0], -u[3], u[2] };
				t = w;
				fLen = 1.0;
			}
			double fScale = Math.Sqrt( q.Sum( v => (double)v * v ) );
			double[] b = _Unit( u.Select( (v, k) => v + fBend * t[k] / fLen ).ToArray() );
			return b.Select( v => (float)(v * fScale) ).ToArray();
		}

		static double _Dot( double[] a, double[] b ) {
			return a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
		}

		static double[] _Unit( double[] a ) {
			double f = Math.Sqrt( _Dot( a, a ) );
			return a.Select( v => v / f ).ToArray();
		}

#if LMTOOLS

		static readonly bool _bSteerLog = Environment.GetEnvironmentVariable( "UNPASM_CAMSTEER" ) != null;

#endif
		// An exporter .cam: CamInfo_t then the frames...
		public static byte[] WriteSource( string sName, List<Frame> Frames ) {
			BinWriter W = new BinWriter();
			W.U32( 0x474E4146 );		// "FANG"
			W.U32( 0x08010500 );		// FVERSION_APE_VERSION, as the exporter wrote it
			W.U32( (uint)(104 + Frames.Count * 56) );
			W.Str( sName, 16 );
			W.U32( (uint)Frames.Count );
			W.U32( (uint)(Frames.Count * 56) );			// nBytesOfUserData: the frames and no string
			W.U32( (uint)(Frames.Count * 56) );			// nOffsetToString
			W.Zeros( 64 );
			foreach( Frame F in Frames ) {
				W.F32( F.Secs );
				W.F32( F.Fov );
				for( int j = 0; j < 12; j++ ) {
					W.F32( F.M[j] );
				}
			}
			return W.ToArray();
		}

		// The source's frames compiled as pasm does (CompressCamFile() and ConvertFile())...
		public static byte[] Compile( string sName, List<Frame> Frames, bool bCompress ) {
			List<float> Times = new List<float>();
			List<int> FIdx = new List<int>(), TIdx = new List<int>(), OIdx = new List<int>();
			List<float> FKeys = new List<float>();
			List<float[]> TKeys = new List<float[]>(), OKeys = new List<float[]>();
			float fPrevFov = 0, fPrevFTime = 0, fPrevTTime = 0, fPrevOTime = 0;
			float[] vPrev = new float[3], qPrev = new float[4];
			int n = Frames.Count;
			for( int i = 0; i < n; i++ ) {
				bool bF = !bCompress, bT = !bCompress, bO = !bCompress;
				Frame Cur = Frames[i];
				float fTime = Cur.Secs;
				float[] vCur = { Cur.M[9], Cur.M[10], Cur.M[11] };
				float[] qCur = PasmMath.BuildQuat( Cur.M, 0 );
				if( i == 0 || i == n - 1 ) {
					bF = bT = bO = true;
				} else {
					Frame Next = Frames[i + 1];
					float fNextTime = Next.Secs;
					// FOV...
					float fInc = (float)(((double)Next.Fov - fPrevFov) / ((double)fNextTime - fPrevFTime));
					float fSince = (float)((double)fTime - fPrevFTime);
					float fInterp = (float)((double)fPrevFov + (double)fInc * fSince);
					if( Math.Abs( (double)fInterp - Cur.Fov ) > 0.001 ) {
						bF = true;
					}
					// position...
					float fSlider = (float)(((double)fTime - fPrevTTime) / ((double)fNextTime - fPrevTTime));
					float fOne = (float)(1.0 - fSlider);
					float[] vDiff = new float[3];
					for( int j = 0; j < 3; j++ ) {
						float fA = (float)((double)vPrev[j] * fOne), fB = (float)((double)Next.M[9 + j] * fSlider);
						float fLerp = (float)((double)fA + fB);
						vDiff[j] = (float)((double)fLerp - vCur[j]);
					}
					if( _Mag( vDiff[0], vDiff[1], vDiff[2] ) > 0.001f ) {
						bT = true;
					}
					// orientation...
					double fDot;
					if( KeepOrient( qPrev, fPrevOTime, qCur, fTime, PasmMath.BuildQuat( Next.M, 0 ), fNextTime, out fDot ) ) {
						bO = true;
					}
#if LMTOOLS
					if( _sTrace != null && sName == _sTrace.Item1 && fTime >= _sTrace.Item2 && fTime <= _sTrace.Item3 ) {
						Console.WriteLine( "    {0:F4} s  dot {1:R}  {2}   last key {3:F4} s, cos to the next frame {4:R}", fTime, fDot, bO ? "key" : "", fPrevOTime, PasmMath.Dot( qPrev, PasmMath.BuildQuat( Next.M, 0 ) ) );
					}
#endif
				}
				if( bF ) {
					FIdx.Add( Times.Count ); FKeys.Add( Cur.Fov );
					fPrevFTime = fTime; fPrevFov = Cur.Fov;
				}
				if( bT ) {
					TIdx.Add( Times.Count ); TKeys.Add( vCur );
					fPrevTTime = fTime; vPrev = vCur;
				}
				if( bO ) {
					OIdx.Add( Times.Count ); OKeys.Add( qCur );
					fPrevOTime = fTime; qPrev = qCur;
				}
				if( bF || bT || bO ) {
					Times.Add( fTime );
				}
			}

			// ConvertFile()'s layout...
			Func<int, int, int> Up = ( x, a ) => (x + a - 1) / a * a;
			int nAt = 64;
			int aTimes = Up( nAt, 4 ); nAt = aTimes + 4 * Times.Count;
			int aFIdx = Up( nAt, 4 ); nAt = aFIdx + 2 * FIdx.Count;
			int aTIdx = Up( nAt, 4 ); nAt = aTIdx + 2 * TIdx.Count;
			int aOIdx = Up( nAt, 4 ); nAt = aOIdx + 2 * OIdx.Count;
			int aF = Up( nAt, 4 ); nAt = aF + 4 * FKeys.Count;
			int aT = Up( nAt, 4 ); nAt = aT + 12 * TKeys.Count;
			int aO = Up( nAt, 16 ); nAt = aO + 16 * OKeys.Count;
			byte[] b = new byte[Up( nAt, 4 )];
			Action<int, float> F32 = ( at, f ) => Array.Copy( BitConverter.GetBytes( f ), 0, b, at, 4 );
			Action<int, int> U16 = ( at, v ) => { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); };
			Action<int, int> U32 = ( at, v ) => Array.Copy( BitConverter.GetBytes( v ), 0, b, at, 4 );
			for( int i = 0; i < sName.Length && i < 15; i++ ) {
				b[i] = (byte)sName[i];
			}
			float fTotal = Times[Times.Count - 1];
			F32( 16, fTotal );
			F32( 20, (float)(1.0 / fTotal) );
			U16( 26, FKeys.Count ); U16( 28, TKeys.Count ); U16( 30, OKeys.Count ); U16( 32, Times.Count );
			U32( 36, aTimes ); U32( 40, aFIdx ); U32( 44, aTIdx ); U32( 48, aOIdx ); U32( 52, aF ); U32( 56, aT ); U32( 60, aO );
			for( int i = 0; i < Times.Count; i++ ) { F32( aTimes + 4 * i, Times[i] ); }
			for( int i = 0; i < FIdx.Count; i++ ) { U16( aFIdx + 2 * i, FIdx[i] ); }
			for( int i = 0; i < TIdx.Count; i++ ) { U16( aTIdx + 2 * i, TIdx[i] ); }
			for( int i = 0; i < OIdx.Count; i++ ) { U16( aOIdx + 2 * i, OIdx[i] ); }
			for( int i = 0; i < FKeys.Count; i++ ) { F32( aF + 4 * i, FKeys[i] ); }
			for( int i = 0; i < TKeys.Count; i++ ) { for( int j = 0; j < 3; j++ ) { F32( aT + 12 * i + 4 * j, TKeys[i][j] ); } }
			for( int i = 0; i < OKeys.Count; i++ ) { for( int j = 0; j < 4; j++ ) { F32( aO + 16 * i + 4 * j, OKeys[i][j] ); } }
			return b;
		}

#if LMTOOLS
		// A .cam source (and the .aid beside it) compiled as pasm would...
		public static byte[] CompileFile( string sPath ) {
			byte[] src = File.ReadAllBytes( sPath );
			string sAid = Path.ChangeExtension( sPath, ".aid" );
			bool bCompress = !(File.Exists( sAid ) && File.ReadAllText( sAid ).Contains( "anim_compress=0" ));
			return Compile( NameOf( src ), ReadSource( src ), bCompress );
		}
	}

	static class CamCommands {
		static readonly CultureInfo _Inv = CultureInfo.InvariantCulture;

		// How differently two cameras play: each posed every 1/60 s and at every key time of
		// either, as ComputeFrame() does; the worst orientation (degrees between them,
		// normalized), position (units) and full FOV (degrees)...
		public static void Compare( CamAnim A, CamAnim B, out double fDeg, out double fDist, out double fFov, out double fLen, out float fAt ) {
			fDeg = fDist = fFov = fLen = 0.0;
			fAt = 0.0f;
			SortedSet<float> Ts = new SortedSet<float>();
			int nSteps = (int)Math.Ceiling( A.Total * 60.0 );
			for( int i = 0; i <= nSteps; i++ ) {
				Ts.Add( Math.Min( A.Total, i / 60.0f ) );
			}
			foreach( float[] S in new[] { A.FSecs, A.TSecs, A.OSecs, B.FSecs, B.TSecs, B.OSecs } ) {
				foreach( float t in S ) {
					Ts.Add( t );
				}
			}
			foreach( float t in Ts ) {
				double fa, fb;
				double[] qa, qb, pa, pb;
				A.Pose( t, out fa, out qa, out pa );
				B.Pose( t, out fb, out qb, out pb );
				double la = Math.Sqrt( qa.Sum( v => v * v ) ), lb = Math.Sqrt( qb.Sum( v => v * v ) );
				double d = Math.Abs( (qa[0] * qb[0] + qa[1] * qb[1] + qa[2] * qb[2] + qa[3] * qb[3]) / (la * lb) );
				double fDeg1 = 2.0 * Math.Acos( Math.Min( 1.0, d ) ) * 180.0 / Math.PI;
				if( fDeg1 > fDeg ) {
					fDeg = fDeg1;
					fAt = t;
				}
				fDist = Math.Max( fDist, Math.Sqrt( (pa[0] - pb[0]) * (pa[0] - pb[0]) + (pa[1] - pb[1]) * (pa[1] - pb[1]) + (pa[2] - pb[2]) * (pa[2] - pb[2]) ) );
				fFov = Math.Max( fFov, Math.Abs( fa - fb ) * 180.0 / Math.PI );
				fLen = Math.Max( fLen, Math.Abs( lb - la ) );
			}
		}

		// camcompile <folder of .cam> <out folder> [-amd]: each source compiled by the port, as
		// pasm would store it...
		public static int CompileFolder( string[] asArgs ) {
			bool bWas = PasmMath.Intel;
			PasmMath.Intel = !asArgs.Contains( "-amd" );
			try {
				Directory.CreateDirectory( asArgs[2] );
				foreach( string sSrc in Directory.GetFiles( asArgs[1], "*.cam" ) ) {
					File.WriteAllBytes( Path.Combine( asArgs[2], Path.GetFileName( sSrc ) ), PasmCam.CompileFile( sSrc ) );
				}
			} finally {
				PasmMath.Intel = bWas;
			}
			return 0;
		}

		// camplay <retail mst> <rebuilt mst | folder of .cam> [-amd] [-v]: every camera in
		// both, how differently it plays; a folder's sources are compiled by unpasm's port of
		// pasm, with Intel's rsqrtss/rcpss (the retail build machine's) or, -amd, this PC's...
		public static int Play( string[] asArgs ) {
			bool bAmd = asArgs.Contains( "-amd" ), bVerbose = asArgs.Contains( "-v" );
			string sOther = asArgs[2];
			bool bFolder = Directory.Exists( sOther );
			int nSame = 0, nCams = 0;
			List<Tuple<string, double, string>> Rows = new List<Tuple<string, double, string>>();
			Mst Other = bFolder ? null : new Mst( sOther );
			bool bWas = PasmMath.Intel;
			PasmMath.Intel = !bAmd;
			try {
				using( Mst Retail = new Mst( asArgs[1] ) ) {
					foreach( MstEntry E in Retail.Entries.Where( e => e.Ext == "cam" ) ) {
						byte[] a = Retail.Read( E ), b;
						if( bFolder ) {
							string sSrc = Path.Combine( sOther, E.Name );
							if( !File.Exists( sSrc ) ) {
								continue;
							}
							b = PasmCam.CompileFile( sSrc );
						} else {
							MstEntry EB = Other.Find( E.Name );
							if( EB == null ) {
								continue;
							}
							b = Other.Read( EB );
						}
						nCams++;
						bool bSame = a.SequenceEqual( b );
						if( bSame ) {
							nSame++;
						}
						CamAnim A = CamAnim.Read( a ), B = CamAnim.Read( b );
						int nList = Array.IndexOf( asArgs, "-list" );
						if( nList > 0 && nList + 1 < asArgs.Length && string.Equals( asArgs[nList + 1] + ".cam", E.Name, StringComparison.OrdinalIgnoreCase ) ) {
							// Both versions' orientation keys, by time, with their lengths...
							SortedSet<float> All = new SortedSet<float>( A.OSecs.Concat( B.OSecs ) );
							foreach( float t in All ) {
								int ka = Array.IndexOf( A.OSecs, t ), kb = Array.IndexOf( B.OSecs, t );
								Func<float[], string> Len = q => Math.Sqrt( q.Sum( v => (double)v * v ) ).ToString( "F5", _Inv );
								Console.WriteLine( "  {0,8:F4} s  retail {1,-8}  rebuilt {2,-8}", t, ka >= 0 ? Len( A.O[ka] ) : "-", kb >= 0 ? Len( B.O[kb] ) : "-" );
							}
						}
						if( asArgs.Contains( "-keys" ) && !bSame ) {
							// The first orientation keys that differ, bit for bit (checking the port against a real build)...
							int nShown = 0;
							for( int k = 0; k < Math.Min( A.O.Length, B.O.Length ) && nShown < 3; k++ ) {
								if( A.OSecs[k] != B.OSecs[k] || !A.O[k].SequenceEqual( B.O[k] ) ) {
									Console.WriteLine( "  {0} O key {1}: {2:F4} s {3}  vs  {4:F4} s {5}", E.Name, k, A.OSecs[k], string.Join( " ", A.O[k].Select( v => BitConverter.ToUInt32( BitConverter.GetBytes( v ), 0 ).ToString( "x8" ) ) ),
										B.OSecs[k], string.Join( " ", B.O[k].Select( v => BitConverter.ToUInt32( BitConverter.GetBytes( v ), 0 ).ToString( "x8" ) ) ) );
									nShown++;
								}
							}
						}
						double fDeg, fDist, fFov, fLen;
						float fAt;
						Compare( A, B, out fDeg, out fDist, out fFov, out fLen, out fAt );
						Rows.Add( Tuple.Create( E.Name, fDeg, string.Format( _Inv, "{0,-16} {1,7:F3} deg at {2,7:F3} s  {3,7:F4} units  FOV {4,6:F3} deg  |q| {5:F4}  orient keys {6}/{7}  pos {8}/{9}  FOV {10}/{11}{12}",
							E.Name, fDeg, fAt, fDist, fFov, fLen, A.O.Length, B.O.Length, A.T.Length, B.T.Length, A.F.Length, B.F.Length, bSame ? "  byte-identical" : "" ) ) );
					}
				}
			} finally {
				PasmMath.Intel = bWas;
				if( Other != null ) {
					Other.Dispose();
				}
			}
			Console.WriteLine( "{0} cameras; {1} byte-identical; worst orientation difference in each:", nCams, nSame );
			double[] aLimits = { 0.01, 0.1, 0.5, 1.0, 5.0 };
			double fLo = 0.0;
			foreach( double fHi in aLimits ) {
				Console.WriteLine( "  {0,5} - {1,4} deg: {2}", fLo, fHi, Rows.Count( r => r.Item2 >= fLo && r.Item2 < fHi ) );
				fLo = fHi;
			}
			Console.WriteLine( "  >= 5 deg: {0}", Rows.Count( r => r.Item2 >= 5.0 ) );
			foreach( var r in Rows.OrderByDescending( r => r.Item2 ).Take( bVerbose ? Rows.Count : 12 ) ) {
				Console.WriteLine( "  " + r.Item3 );
			}
			return 0;
		}
#endif
	}
}
