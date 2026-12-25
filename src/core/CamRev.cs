//////////////////////////////////////////////////////////////////////////////////////
// CamRev.cs - a camera path rebuilt as a source of true rotations that pasm compiles
// back to the master's own bytes.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// The Max exporter wrote a camera's matrix at every frame (30 a second); pasm's camera
// compiler (Cam.cs, PasmCam.Compile) turned each into a quaternion and kept, as
// orientation keys, the frames its test did not find on the slerp from the last key to
// the frame after.  pasm's quaternion of a rotation is not quite a unit one: its largest
// part c is half of fmath_Sqrt (rcpss of rsqrtss, 12 bits good) and the other three are
// divided by that, so it stores c (1 + e) and o / (1 + e).  That gives the rotation back:
// with P = c^2 (the other three squared and summed), the true c^2 is the root of
// s^2 - s + P = 0 next to c^2, and the rotation of that quaternion, its entries moved
// by a few of their last bits, compiles to the key's own bits (KeyMatrix).
//
// The frames between two keys are not in the master.  They are put on the path the game
// plays between the keys, each as a true rotation; pasm's test at a frame reads the last
// key, the frame and the frame after, and the lengths pasm gives their quaternions
// (0.9997 to 1.0003, by where the square root's input falls in rsqrtss's table) decide
// it as much as the angles do.  So each frame has a list of rotations near its place on
// the path (first a few 0.0001 either way, which is every length there is; then further
// off, where retail's frame was plainly off the path) and the cheapest choice of one a
// frame that makes every test between the two keys come out as retail's did is found
// exactly, key to key (_Segment: the tests chain from one frame to the next, so the
// best way to each rotation of a frame is the best way to one of the frame before plus
// one test).
//
// The source is kept only when the port compiles it to the master's bytes
// (Assets.cs _Cam); Intel's rcpss / rsqrtss, as retail's build PC had.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static class CamRev {
		// What a rebuild did, for the report...
		public class Info {
			public int Keys, Between, Moved, Wide;	// orientation keys, frames between them, those not left on the path, those further off than _NEAR
			public double Worst;					// the furthest a frame was put from the path (quaternion units: 0.01 is about 1.15 degrees)
			public string Why;						// null, or why no source was built
		}

		const double _NEAR = 0.0005;				// offsets up to here only pick the length pasm gives the quaternion

		// Which matrix entries make each quaternion component in CFQuat::BuildQuat(): for the branches where x, y or z
		// is largest and the trace branch (w largest), the component, the two entries and the sign it combines them with...
		static readonly int[][][] _PAIRS = {
			new[] { new[] { 1, 3, 1, 1 }, new[] { 2, 2, 6, 1 }, new[] { 3, 5, 7, -1 } },	// x largest
			new[] { new[] { 2, 7, 5, 1 }, new[] { 0, 3, 1, 1 }, new[] { 3, 6, 2, -1 } },	// y largest
			new[] { new[] { 0, 2, 6, 1 }, new[] { 1, 7, 5, 1 }, new[] { 3, 1, 3, -1 } },	// z largest
			new[] { new[] { 0, 5, 7, -1 }, new[] { 1, 6, 2, -1 }, new[] { 2, 1, 3, -1 } },	// w largest (trace)
		};

		static unsafe int _Bits( float f ) { return *(int*)&f; }
		static bool _Same( float[] a, float[] b ) {
			return _Bits( a[0] ) == _Bits( b[0] ) && _Bits( a[1] ) == _Bits( b[1] ) && _Bits( a[2] ) == _Bits( b[2] ) && _Bits( a[3] ) == _Bits( b[3] );
		}

		// f moved n floats up (down: n < 0)...
		static unsafe float _Step( float f, int n ) {
			int b = *(int*)&f;
			long i = b < 0 ? (long)int.MinValue - b : b;		// (in order: negative floats below zero)
			i += n;
			b = i < 0 ? (int)((long)int.MinValue - i) : (int)i;
			return *(float*)&b;
		}

		// The rotation matrix (9 doubles, as CFMtx33: right, up, front) of a unit quaternion...
		static void _Rotation( double[] u, double[] m ) {
			double x = u[0], y = u[1], z = u[2], w = u[3];
			m[0] = 1.0 - 2.0 * (y * y + z * z); m[1] = 2.0 * (x * y + w * z); m[2] = 2.0 * (x * z - w * y);
			m[3] = 2.0 * (x * y - w * z); m[4] = 1.0 - 2.0 * (x * x + z * z); m[5] = 2.0 * (y * z + w * x);
			m[6] = 2.0 * (x * z + w * y); m[7] = 2.0 * (y * z - w * x); m[8] = 1.0 - 2.0 * (x * x + y * y);
		}

		// The square root's input in BuildQuat()'s branch j, as pasm's x87 code rounds it...
		static float _RootIn( float[] m, int j ) {
			if( j == 3 ) {
				return (float)((double)(float)((double)m[0] + m[4] + m[8]) + 1.0);
			}
			return (float)((double)m[j * 4] - ((double)m[(j + 1) % 3 * 4] + m[(j + 2) % 3 * 4]) + 1.0);
		}

		// The unit quaternion of the rotation pasm made q from, down branch j (q[j] is half the square root), or null...
		static double[] _TrueQuat( float[] q, int j ) {
			double c = q[j], fRest = 0.0;
			for( int k = 0; k < 4; k++ ) {
				if( k != j ) fRest += (double)q[k] * q[k];
			}
			double fP = c * c * fRest, fDisc = 1.0 - 4.0 * fP, s;
			if( fDisc <= 0.0 ) {
				s = 0.5;			// (the two roots meet: any true c near there gives a unit quaternion to a float's precision)
			} else {
				double fRoot = Math.Sqrt( fDisc ), s1 = 0.5 * (1.0 + fRoot), s2 = 0.5 * (1.0 - fRoot);
				s = Math.Abs( s1 - c * c ) < Math.Abs( s2 - c * c ) ? s1 : s2;
			}
			if( !(s > 0.0) ) {
				return null;
			}
			double ct = Math.Sqrt( s ), fLen = 0.0;
			double[] u = new double[4];
			for( int k = 0; k < 4; k++ ) {
				u[k] = k == j ? ct : q[k] * c / ct;
				fLen += u[k] * u[k];
			}
			fLen = Math.Sqrt( fLen );
			if( Math.Abs( fLen - 1.0 ) > 1e-3 ) {
				return null;		// (not a rotation's quaternion down this branch)
			}
			for( int k = 0; k < 4; k++ ) {
				u[k] /= fLen;
			}
			return u;
		}

		// A rotation matrix pasm's BuildQuat() turns into exactly q (a key of the master's), and its unit quaternion;
		// null when no rotation within a few bits gives it...
		public static float[] KeyMatrix( float[] q, out double[] uOut ) {
			uOut = null;
			// (the trace branch first, then the largest of x, y, z: BuildQuat() itself says which it was)
			foreach( int j in new[] { 3, 0, 1, 2 }.Where( k => q[k] > 0.0f ).OrderByDescending( k => k == 3 ? 2.0f : q[k] ) ) {
				double[] u = _TrueQuat( q, j );
				if( u == null ) {
					continue;
				}
				double[] md = new double[9];
				_Rotation( u, md );
				float[] m = md.Select( v => (float)v ).ToArray();
				// The diagonal: the square root must come out as 2 q[j]...
				if( !_Diagonal( m, j, q[j] ) ) {
					continue;
				}
				float fR = PasmMath.Sqrt( _RootIn( m, j ) );
				double fS = 0.5 / fR;
				bool bAll = true;
				foreach( int[] P in _PAIRS[j] ) {
					// a + sign b must give the component; a - sign b stays the rotation's...
					double fWant = q[P[0]] / fS, fOther = md[P[1]] - P[3] * md[P[2]];
					float a, b;
					bool bGot = _Pair( fWant, fOther, P[3], fS, q[P[0]], out a, out b );
					if( bGot ) {
						m[P[1]] = a;
						m[P[2]] = b;
					}
					if( !bGot ) {
						bAll = false;
						break;
					}
				}
				if( bAll && _Same( PasmMath.BuildQuat( m, 0 ), q ) ) {
					uOut = u;
					return m;
				}
			}
			return null;
		}

#if LMTOOLS
		// camkeys <mst>: every camera's orientation keys no rotation was found for, with what each branch gave...
		public static int KeysCommand( string[] asArgs ) {
			PasmMath.Intel = true;
			using( Mst M = new Mst( asArgs[1] ) ) {
				foreach( MstEntry E in M.Entries.Where( e => e.Ext == "cam" ) ) {
					CamAnim C = CamAnim.Read( M.Read( E ) );
					int nBad = 0;
					for( int k = 0; k < C.O.Length; k++ ) {
						double[] u;
						float[] q = C.O[k];
						if( KeyMatrix( q, out u ) != null ) {
							continue;
						}
						nBad++;
						if( nBad > 4 && !asArgs.Contains( "-all" ) ) {
							continue;
						}
						Console.WriteLine( "{0} key {1} at {2:F4} s: {3:R} {4:R} {5:R} {6:R}  length {7:F6}", E.Name, k, C.OSecs[k], q[0], q[1], q[2], q[3], Math.Sqrt( q.Sum( v => (double)v * v ) ) );
						foreach( int j in new[] { 3, 0, 1, 2 }.Where( i => q[i] > 0.0f ) ) {
							double[] ut = _TrueQuat( q, j );
							if( ut == null ) {
								Console.WriteLine( "    branch {0}: no unit quaternion", j );
								continue;
							}
							double[] md = new double[9];
							_Rotation( ut, md );
							float[] m = md.Select( v => (float)v ).ToArray();
							float[] g0 = PasmMath.BuildQuat( m, 0 );
							bool bD = _Diagonal( m, j, q[j] );
							float[] g = PasmMath.BuildQuat( m, 0 );
							Console.WriteLine( "    branch {0}: true {1:F7} {2:F7} {3:F7} {4:F7}  plain gives {5:R} {6:R} {7:R} {8:R}  diagonal {9}: {10:R} {11:R} {12:R} {13:R}", j, ut[0], ut[1], ut[2], ut[3],
								g0[0], g0[1], g0[2], g0[3], bD ? "hit" : "missed", g[0], g[1], g[2], g[3] );
						}
					}
					Console.WriteLine( "{0}: {1} of {2} keys without a rotation", E.Name, nBad, C.O.Length );
				}
			}
			return 0;
		}
#endif

		// Two matrix entries a and b with (a + nSign b) fS rounding to exactly fGoal, a - nSign b staying as near the
		// rotation's (fOther) as that allows.  Max's matrices carry noise of about 1e-7 an entry, whatever the entry's
		// size, and the component's last bits come from it: where one entry is small its own last bits are fine enough
		// to pick any float; where both are large and the component small, only some floats can be had and retail's is
		// one of them unless its entries were smaller than the rotation's, so a - nSign b then gives way, by at most _NOISE...
		const double _NOISE = 4e-7;
		static bool _Pair( double fWant, double fOther, int nSign, double fS, float fGoal, out float aOut, out float bOut ) {
			int nGoal = _Bits( fGoal );
			float a0 = (float)(0.5 * (fWant + fOther)), b0 = (float)(nSign * 0.5 * (fWant - fOther));
			// (the rotation's own entries, a few floats either way)
			for( int nSum = 0; nSum <= 16; nSum++ ) {
				for( int ia = -nSum; ia <= nSum; ia++ ) {
					int nB = nSum - Math.Abs( ia );
					for( int n = -1; n <= 1; n += 2 ) {
						if( nB == 0 && n > 0 ) {
							continue;
						}
						float a = _Step( a0, ia ), b = _Step( b0, n * nB );
						if( _Bits( (float)(((double)a + nSign * (double)b) * fS) ) == nGoal ) {
							aOut = a; bOut = b;
							return true;
						}
					}
				}
			}
			// (one entry near its place, the other whatever is left; then a - nSign b nearer zero, an eighth at a time)
			for( int nShrink = 0; nShrink <= 8; nShrink++ ) {
				double fO = fOther * (8 - nShrink) / 8.0;
				if( Math.Abs( fO - fOther ) * 0.5 > _NOISE ) {
					break;
				}
				for( int nFirst = 0; nFirst < 2; nFirst++ ) {
					float f1 = nFirst == 0 ? (float)(0.5 * (fWant + fO)) : (float)(nSign * 0.5 * (fWant - fO));
					for( int i1 = 0; i1 <= 16; i1++ ) {
						float fA = _Step( f1, (i1 + 1) / 2 * ((i1 & 1) != 0 ? 1 : -1) );
						// (nFirst 0: fA is a, b the rest; 1: fA is b, a the rest)
						float f2 = nFirst == 0 ? (float)(nSign * (fWant - fA)) : (float)(fWant - nSign * (double)fA);
						for( int i2 = 0; i2 <= 6; i2++ ) {
							float fB = _Step( f2, (i2 + 1) / 2 * ((i2 & 1) != 0 ? 1 : -1) );
							float a = nFirst == 0 ? fA : fB, b = nFirst == 0 ? fB : fA;
							if( _Bits( (float)(((double)a + nSign * (double)b) * fS) ) == nGoal && Math.Abs( (double)a - a0 ) <= _NOISE && Math.Abs( (double)b - b0 ) <= _NOISE ) {
								aOut = a; bOut = b;
								return true;
							}
						}
					}
				}
			}
			aOut = bOut = 0.0f;
			return false;
		}

		// The diagonal moved, by as few floats as it takes, until branch j's square root is 2 c...
		static bool _Diagonal( float[] m, int j, float c ) {
			Func<bool> Hit = () => _Bits( (float)(0.5 * PasmMath.Sqrt( _RootIn( m, j ) )) ) == _Bits( c );
			if( Hit() ) {
				return true;
			}
			int[] aAt = j == 3 ? new[] { 0, 4, 8 } : new[] { j * 4, (j + 1) % 3 * 4, (j + 2) % 3 * 4 };
			float[] aWas = { m[aAt[0]], m[aAt[1]], m[aAt[2]] };
			for( int n = 1; n <= 96; n++ ) {
				for( int nSign = -1; nSign <= 1; nSign += 2 ) {
					// (shared between the three, so none moves far)
					for( int k = 0; k < 3; k++ ) {
						int nUp = (n + 2 - k) / 3 * nSign;
						m[aAt[k]] = _Step( aWas[k], j == 3 || k == 0 ? nUp : -nUp );
					}
					if( Hit() ) {
						return true;
					}
				}
			}
			for( int k = 0; k < 3; k++ ) {
				m[aAt[k]] = aWas[k];
			}
			return false;
		}

		// One rotation a frame between keys may take...
		class Cand {
			public float[] M;			// the rotation, as floats
			public float[] Q;			// pasm's quaternion of it
			public double Cost;			// how far off the path
		}

		static double _Dot( double[] a, double[] b ) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]; }
		static void _Unit( double[] a ) {
			double f = Math.Sqrt( _Dot( a, a ) );
			a[0] /= f; a[1] /= f; a[2] /= f; a[3] /= f;
		}

		// The offsets (along the path, and the two ways across it) tried at each level: 0 the path and a few 0.0001
		// about it, 1 further along and across, 2 a ball of them...
		static readonly double[][][] _Offsets = _MakeOffsets();
		static double[][][] _MakeOffsets() {
			List<double[]> L0 = new List<double[]> { new double[3] };
			foreach( double f in new[] { 0.00005, 0.0001, 0.00015, 0.0002, 0.0003, 0.0004 } ) {
				for( int k = 0; k < 3; k++ ) {
					for( int s = -1; s <= 1; s += 2 ) {
						double[] o = new double[3];
						o[k] = s * f;
						L0.Add( o );
					}
				}
			}
			List<double[]> L1 = new List<double[]>( L0 );
			double fH = Math.Sqrt( 0.5 );
			double[][] aDirs = {
				new[] { 1.0, 0, 0 }, new[] { -1.0, 0, 0 }, new[] { 0, 1.0, 0 }, new[] { 0, -1.0, 0 }, new[] { 0, 0, 1.0 }, new[] { 0, 0, -1.0 },
				new[] { 0, fH, fH }, new[] { 0, fH, -fH }, new[] { 0, -fH, fH }, new[] { 0, -fH, -fH },
				new[] { fH, fH, 0 }, new[] { fH, -fH, 0 }, new[] { -fH, fH, 0 }, new[] { -fH, -fH, 0 },
				new[] { fH, 0, fH }, new[] { fH, 0, -fH }, new[] { -fH, 0, fH }, new[] { -fH, 0, -fH },
			};
			foreach( double f in new[] { 0.001, 0.002, 0.003, 0.004, 0.006, 0.008, 0.010, 0.012, 0.015, 0.018 } ) {
				foreach( double[] D in aDirs ) {
					foreach( double fFine in new[] { 0.0, 0.0001, -0.0001 } ) {
						L1.Add( new[] { D[0] * (f + fFine), D[1] * (f + fFine), D[2] * (f + fFine) } );
					}
				}
			}
			List<double[]> L2 = new List<double[]>( L1 );
			Random R = new Random( 20031 );
			while( L2.Count < L1.Count + 900 ) {
				double[] o = { R.NextDouble() * 2 - 1, R.NextDouble() * 2 - 1, R.NextDouble() * 2 - 1 };
				double f = Math.Sqrt( o[0] * o[0] + o[1] * o[1] + o[2] * o[2] );
				if( f > 1.0 || f < 0.02 ) {
					continue;
				}
				L2.Add( new[] { o[0] * 0.04, o[1] * 0.04, o[2] * 0.04 } );
			}
			return new[] { L0.ToArray(), L1.ToArray(), L2.ToArray() };
		}
		public const int LEVELS = 3;

		// The rotations frame at fAt (0 to 1 of the way from key ua to key ub) may take, nearest the path first...
		static Cand[] _Cands( double[] ua, double[] ub, double fAt, int nLevel ) {
			double fCos = Math.Max( -1.0, Math.Min( 1.0, _Dot( ua, ub ) ) ), fAngle = Math.Acos( fCos ), fSin = Math.Sin( fAngle );
			double[] p = new double[4], e1 = new double[4];
			double w0 = fSin > 1e-9 ? Math.Sin( (1.0 - fAt) * fAngle ) / fSin : 1.0 - fAt, w1 = fSin > 1e-9 ? Math.Sin( fAt * fAngle ) / fSin : fAt;
			for( int k = 0; k < 4; k++ ) {
				p[k] = w0 * ua[k] + w1 * ub[k];
				e1[k] = ub[k] - ua[k];
			}
			_Unit( p );
			// Along the path and two ways across it, all square to p...
			double[][] E = new double[3][];
			List<double[]> Basis = new List<double[]> { p };
			List<double[]> Tries = new List<double[]> { e1, new[] { 1.0, 0, 0, 0 }, new[] { 0, 1.0, 0, 0 }, new[] { 0, 0, 1.0, 0 }, new[] { 0, 0, 0, 1.0 } };
			int nE = 0;
			foreach( double[] T in Tries ) {
				if( nE == 3 ) {
					break;
				}
				double[] v = (double[])T.Clone();
				foreach( double[] B in Basis ) {
					double d = _Dot( v, B );
					for( int k = 0; k < 4; k++ ) v[k] -= d * B[k];
				}
				double f = Math.Sqrt( _Dot( v, v ) );
				if( f < 1e-4 ) {
					continue;
				}
				for( int k = 0; k < 4; k++ ) v[k] /= f;
				Basis.Add( v );
				E[nE++] = v;
			}
			double[][] aOff = _Offsets[nLevel];
			Cand[] C = new Cand[aOff.Length];
			double[] u = new double[4], md = new double[9];
			for( int i = 0; i < aOff.Length; i++ ) {
				double[] o = aOff[i];
				for( int k = 0; k < 4; k++ ) {
					u[k] = p[k] + o[0] * E[0][k] + o[1] * E[1][k] + o[2] * E[2][k];
				}
				_Unit( u );
				_Rotation( u, md );
				float[] m = new float[9];
				for( int k = 0; k < 9; k++ ) m[k] = (float)md[k];
				C[i] = new Cand { M = m, Q = PasmMath.BuildQuat( m, 0 ), Cost = Math.Sqrt( o[0] * o[0] + o[1] * o[1] + o[2] * o[2] ) };
			}
			return C;
		}

		// The frames after key frame a and before key frame b: one rotation each so that pasm keeps a key at a (when
		// a is not the first frame: its test reads the key before, qBefore at fBefore) and none from there to b.  The
		// cheapest such choice, or false when the rotations of this level have none...
		static bool _Segment( List<PasmCam.Frame> Frames, int a, int b, float[] qBefore, float fBefore, float[] qA, double[] uA, float[] qB, double[] uB, int nLevel, Info I ) {
			int n = b - a - 1;
			double fDot;
			if( n == 0 ) {
				return a == 0 || PasmCam.KeepOrient( qBefore, fBefore, qA, Frames[a].Secs, qB, Frames[b].Secs, out fDot );
			}
			double[] ub = _Dot( uA, uB ) < 0.0 ? new[] { -uB[0], -uB[1], -uB[2], -uB[3] } : uB;
			float fTA = Frames[a].Secs, fTB = Frames[b].Secs;
			Cand[][] C = new Cand[n][];
			double[][] aBest = new double[n][];
			int[][] aFrom = new int[n][];
			for( int i = 0; i < n; i++ ) {
				C[i] = _Cands( uA, ub, ((double)Frames[a + 1 + i].Secs - fTA) / ((double)fTB - fTA), nLevel );
				int nC = C[i].Length;
				aBest[i] = new double[nC];
				aFrom[i] = new int[nC];
				float fT = Frames[a + 1 + i].Secs;
				if( i == 0 ) {
					for( int k = 0; k < nC; k++ ) {
						bool bOk = a == 0 || PasmCam.KeepOrient( qBefore, fBefore, qA, fTA, C[0][k].Q, fT, out fDot );
						aBest[0][k] = bOk ? C[0][k].Cost : double.PositiveInfinity;
					}
				} else {
					// (the ways to the frame before, cheapest first: the first that passes the test is the best)
					float fTPrev = Frames[a + i].Secs;
					int[] aOrder = Enumerable.Range( 0, C[i - 1].Length ).Where( j => !double.IsPositiveInfinity( aBest[i - 1][j] ) ).OrderBy( j => aBest[i - 1][j] ).ToArray();
					if( aOrder.Length == 0 ) {
						return false;
					}
					for( int k = 0; k < nC; k++ ) {
						aBest[i][k] = double.PositiveInfinity;
						foreach( int j in aOrder ) {
							if( !PasmCam.KeepOrient( qA, fTA, C[i - 1][j].Q, fTPrev, C[i][k].Q, fT, out fDot ) ) {
								aBest[i][k] = aBest[i - 1][j] + C[i][k].Cost;
								aFrom[i][k] = j;
								break;
							}
						}
					}
				}
			}
			// The last frame's own test reads key b...
			int nAt = -1;
			float fTLast = Frames[b - 1].Secs;
			foreach( int j in Enumerable.Range( 0, C[n - 1].Length ).Where( j => !double.IsPositiveInfinity( aBest[n - 1][j] ) ).OrderBy( j => aBest[n - 1][j] ) ) {
				if( !PasmCam.KeepOrient( qA, fTA, C[n - 1][j].Q, fTLast, qB, fTB, out fDot ) ) {
					nAt = j;
					break;
				}
			}
			if( nAt < 0 ) {
				return false;
			}
			for( int i = n - 1; i >= 0; i-- ) {
				Cand Got = C[i][nAt];
				Array.Copy( Got.M, 0, Frames[a + 1 + i].M, 0, 9 );
				if( Got.Cost > 0.0 ) I.Moved++;
				if( Got.Cost > _NEAR ) I.Wide++;
				I.Worst = Math.Max( I.Worst, Got.Cost );
				nAt = aFrom[i][nAt];
			}
			return true;
		}

		// Frames (their times, FOV and positions set) given rotations that compile back to Retail's orientation keys.
		// False, and Info.Why, when a key or a stretch between two has none...
		public static bool Rebuild( List<PasmCam.Frame> Frames, CamAnim Retail, bool bCompress, Info I ) {
			int n = Frames.Count;
			Dictionary<int, int> KeyAt = new Dictionary<int, int>();		// (a key time's bits to its key)
			for( int k = 0; k < Retail.OSecs.Length; k++ ) {
				KeyAt[_Bits( Retail.OSecs[k] )] = k;
			}
			int[] aKey = Frames.Select( F => { int k; return KeyAt.TryGetValue( _Bits( F.Secs ), out k ) ? k : -1; } ).ToArray();
			if( aKey.Count( k => k >= 0 ) != Retail.O.Length || aKey[0] != 0 || aKey[n - 1] != Retail.O.Length - 1 || (!bCompress && aKey.Any( k => k < 0 )) ) {
				I.Why = "its orientation keys are not all on the frames";
				return false;
			}
			double[][] aU = new double[n][];
			for( int i = 0; i < n; i++ ) {
				if( aKey[i] < 0 ) {
					continue;
				}
				float[] m = KeyMatrix( Retail.O[aKey[i]], out aU[i] );
				if( m == null ) {
					I.Why = string.Format( System.Globalization.CultureInfo.InvariantCulture, "no rotation makes the orientation key at {0:F4} s", Frames[i].Secs );
					return false;
				}
				Array.Copy( m, 0, Frames[i].M, 0, 9 );
				I.Keys++;
			}
			if( !bCompress ) {
				return true;			// (anim_compress=0: every frame is a key, pasm tests nothing)
			}
			int nBefore = -1, a = 0;
			for( int b = 1; b < n; b++ ) {
				if( aKey[b] < 0 ) {
					continue;
				}
				bool bGot = false;
				for( int nLevel = 0; nLevel < LEVELS && !bGot; nLevel++ ) {
					bGot = _Segment( Frames, a, b, nBefore < 0 ? null : Retail.O[aKey[nBefore]], nBefore < 0 ? 0.0f : Frames[nBefore].Secs, Retail.O[aKey[a]], aU[a], Retail.O[aKey[b]], aU[b], nLevel, I );
					if( b == a + 1 ) {
						break;
					}
				}
				if( !bGot ) {
					I.Why = string.Format( System.Globalization.CultureInfo.InvariantCulture, "no frames between the orientation keys at {0:F4} s and {1:F4} s give pasm's tests there", Frames[a].Secs, Frames[b].Secs );
					return false;
				}
				I.Between += b - a - 1;
				nBefore = a;
				a = b;
			}
			return true;
		}
	}
}
