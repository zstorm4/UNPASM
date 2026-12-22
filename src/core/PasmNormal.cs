//////////////////////////////////////////////////////////////////////////////////////
// PasmNormal.cs - what pasm makes of a rigid segment's vertex normal, and the model-space normal it makes a given one from.
//
// Author: unpasm
//////////////////////////////////////////////////////////////////////////////////////
// MLSegment.cpp (the segment's vertices into bone space) and MLSegment.h TransformVerts():
//   the bone's AtRestBoneToModelMtx with its three rows unitized (Right: CFVec3::Unitize, the sum of squares on the x87
//   stack, rounded to a float, rsqrtss, three multiplies; Up and Front: CFVec3A::Unitize, all in SSE floats, the sum as
//   (x*x + z*z) + y*y), transposed; each normal = MultDir of that (three dot products with the rows, on the x87 stack,
//   each rounded to a float once), then CFVec3::Unitize.
// rsqrtss is Intel's table (IntelSse.cs): a step function, 1.00024414 under 1 and 0.99975586 from 1 up.  A unit row
// comes out 0.99976 or 1.00024 long, so the normal's sum of squares lands on the edge of a table step (0.99951172 or
// 1.00048828) and a last-bit difference in the source normal changes the result by 0.024%: retail's normals are 1.00000
// long, those unpasm's rounded sources gave were 1.00024 for about half the vertices.
//
// ModelNormal() looks for the model-space normal that Compile() turns into exactly the compiled one: the compiled
// normal divided by each table value that can have made it, taken back through the rows, then float steps around it.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/18/26 unpasm      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Linq;

namespace Unpasm {

	static class PasmNormal {

		public static int Exact, Missed;
		public static bool FineTable = true;
		static bool s_bFine;
		public static int[] VarHits = new int[4];

		// The bone's rows as pasm unitizes them: [row][x, y, z]...
		public static float[][] Rows( Mtx43 BoneToModel ) {
			float[][] a = new float[3][];
			Vec3 r = BoneToModel.Right, u = BoneToModel.Up, f = BoneToModel.Front;
			float fInv = IntelSse.Rsqrt( (float)((double)r.X * r.X + (double)r.Y * r.Y + (double)r.Z * r.Z) );
			a[0] = new[] { r.X * fInv, r.Y * fInv, r.Z * fInv };
			a[1] = _UnitA( u );
			a[2] = _UnitA( f );
			return a;
		}

		static float[] _UnitA( Vec3 v ) {
			float x = v.X * v.X, y = v.Y * v.Y, z = v.Z * v.Z;
			float fSum = x + z;
			fSum = fSum + y;
			float fInv = IntelSse.Rsqrt( fSum );
			return new[] { v.X * fInv, v.Y * fInv, v.Z * fInv };
		}

		// (the x87's sums carried wider than a double: three exact products added without rounding between them, to the
		// nearest double once; what a 64-bit precision control gives but for a tie)
		// (on since b60: pasm's x87 runs at 64-bit precision.  With sums rounded to a double between the additions 25 normals
		// of gocf_gurn01, gom_fanbox1, gorm_ldcrt and godt_twheel had no source at all, normals along a bone's axis whose two
		// small components are what is left of products that cancel; with the wide sums every one of them has.
		// UNPASM_NORMNARROW=1 gives the old sums)
		public static bool Wide = Environment.GetEnvironmentVariable( "UNPASM_NORMWIDE" ) != null;
		// The order of each product's two additions, a digit a component (_Dot).  122 since b61: against what pasm made of
		// unpasm's own sources (`lmtools normemu t14\p21 raw_r59n`) 396,004 of 396,071 normals, where every component as
		// (a + b) + c gave 395,965 and the exact sum (Wide) 394,898.  It shows where two products cancel and the third is
		// what is left: a normal along a bone's axis (gom_fanbox1, godt_twheel, gocf_gurn01, gorm_ldcrt had 25 normals with
		// no source at all under (a + b) + c).  UNPASM_NORMORDER=<digits> for another, 0 for the old...
		public static int Order = _EnvInt( "UNPASM_NORMORDER", 122 );
		static int _EnvInt( string s, int nDefault ) { int n; return int.TryParse( Environment.GetEnvironmentVariable( s ), out n ) ? n : nDefault; }
		static double _Sum3( double a, double b, double c ) {
			if( !Wide ) return a + b + c;
			double s1 = a + b, t = s1 - a, e1 = (a - (s1 - t)) + (b - t);
			double s2 = s1 + c, u = s2 - s1, e2 = (s1 - (s2 - u)) + (c - u);
			return s2 + (e1 + e2);
		}

		// (a row's product by the order of its two additions: 0 (a + b) + c, 1 a + (b + c), 2 (a + c) + b)
		static float _Dot( float[] r, Vec3 n, int nOrder ) {
			double a = (double)r[0] * n.X, b = (double)r[1] * n.Y, c = (double)r[2] * n.Z;
			return nOrder == 1 ? (float)(a + (b + c)) : nOrder == 2 ? (float)((a + c) + b) : (float)((a + b) + c);
		}

		// MultDir of the transposed rows: each component a row's dot product with the normal...
		static Vec3 _Dir( float[][] aRows, Vec3 n ) {
			if( Wide ) return new Vec3( (float)_Sum3( (double)aRows[0][0] * n.X, (double)aRows[0][1] * n.Y, (double)aRows[0][2] * n.Z ),
							 (float)_Sum3( (double)aRows[1][0] * n.X, (double)aRows[1][1] * n.Y, (double)aRows[1][2] * n.Z ),
							 (float)_Sum3( (double)aRows[2][0] * n.X, (double)aRows[2][1] * n.Y, (double)aRows[2][2] * n.Z ) );
			if( Order != 0 ) return new Vec3( _Dot( aRows[0], n, Order / 100 ), _Dot( aRows[1], n, Order / 10 % 10 ), _Dot( aRows[2], n, Order % 10 ) );
			return new Vec3( (float)((double)aRows[0][0] * n.X + (double)aRows[0][1] * n.Y + (double)aRows[0][2] * n.Z),
							 (float)((double)aRows[1][0] * n.X + (double)aRows[1][1] * n.Y + (double)aRows[1][2] * n.Z),
							 (float)((double)aRows[2][0] * n.X + (double)aRows[2][1] * n.Y + (double)aRows[2][2] * n.Z) );
		}

		public static Vec3 Compile( float[][] aRows, Vec3 n ) {
			Vec3 v = _Dir( aRows, n );
			float fInv = IntelSse.Rsqrt( (float)((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z) );
			return new Vec3( v.X * fInv, v.Y * fInv, v.Z * fInv );
		}

		// The last search: every vector pasm can have had before the last multiply (each component a float that the table
		// value multiplies to the compiled one, the length one the table gives that value for), then the normals round the
		// rows' inverse of it whose three products are exactly that vector.  nBox float steps each way; a component far
		// smaller than the others is solved from each row instead...
		public static int WideBox = 20, WideFound, WideTinyFound;
		public static bool WideTiny = Environment.GetEnvironmentVariable( "UNPASM_NOWIDETINY" ) == null;
		public static bool WideSearch( float[][] aRows, Vec3 nBone, out Vec3 qOut, bool bDiag = false ) {
			qOut = nBone;
			double[,] R = new double[3, 3], Ri = new double[3, 3];
			for( int i = 0; i < 3; i++ ) for( int j = 0; j < 3; j++ ) R[i, j] = aRows[i][j];
			double fDet = R[0, 0] * (R[1, 1] * R[2, 2] - R[1, 2] * R[2, 1]) - R[0, 1] * (R[1, 0] * R[2, 2] - R[1, 2] * R[2, 0]) + R[0, 2] * (R[1, 0] * R[2, 1] - R[1, 1] * R[2, 0]);
			if( fDet == 0 ) return false;
			for( int i = 0; i < 3; i++ ) {
				for( int j = 0; j < 3; j++ ) {
					int a = (j + 1) % 3, b = (j + 2) % 3, c2 = (i + 1) % 3, d = (i + 2) % 3;
					Ri[i, j] = (R[a, c2] * R[b, d] - R[a, d] * R[b, c2]) / fDet;
				}
			}
			double fLen2 = (double)nBone.X * nBone.X + (double)nBone.Y * nBone.Y + (double)nBone.Z * nBone.Z;
			System.Collections.Generic.List<float> Table = new System.Collections.Generic.List<float>();
			for( double f = 0.997; f <= 1.003; f += 0.0001 ) { float t = IntelSse.Rsqrt( (float)(fLen2 * f) ); if( !Table.Contains( t ) ) Table.Add( t ); }
			float[] afW = { nBone.X, nBone.Y, nBone.Z };
			int nVecs = 0;
			foreach( float fInv in Table ) {
				System.Collections.Generic.List<float>[] Cand = new System.Collections.Generic.List<float>[3];
				for( int i = 0; i < 3; i++ ) {
					Cand[i] = new System.Collections.Generic.List<float>();
					float f0 = (float)((double)afW[i] / fInv);
					for( int d = -4; d <= 4; d++ ) { float f = _Step( f0, d ); if( (float)(f * fInv) == afW[i] && !Cand[i].Contains( f ) ) Cand[i].Add( f ); }
				}
				foreach( float vx in Cand[0] ) foreach( float vy in Cand[1] ) foreach( float vz in Cand[2] ) {
					if( IntelSse.Rsqrt( (float)((double)vx * vx + (double)vy * vy + (double)vz * vz) ) != fInv ) continue;
					nVecs++;
					double[] v = { vx, vy, vz };
					Vec3 vWant = new Vec3( vx, vy, vz );
					Vec3 c = new Vec3( (float)(Ri[0, 0] * v[0] + Ri[0, 1] * v[1] + Ri[0, 2] * v[2]), (float)(Ri[1, 0] * v[0] + Ri[1, 1] * v[1] + Ri[1, 2] * v[2]), (float)(Ri[2, 0] * v[0] + Ri[2, 1] * v[1] + Ri[2, 2] * v[2]) );
					for( int nRange = 0; nRange <= WideBox; nRange++ ) {
						for( int dx = -nRange; dx <= nRange; dx++ ) {
							for( int dy = -nRange; dy <= nRange; dy++ ) {
								for( int dz = -nRange; dz <= nRange; dz++ ) {
									if( Math.Max( Math.Abs( dx ), Math.Max( Math.Abs( dy ), Math.Abs( dz ) ) ) != nRange ) continue;
									Vec3 q = new Vec3( _Step( c.X, dx ), _Step( c.Y, dy ), _Step( c.Z, dz ) );
									if( _Same( _Dir( aRows, q ), vWant ) && _Same( Compile( aRows, q ), nBone ) ) { qOut = q; WideFound++; if( bDiag ) Console.WriteLine( "  wide: found at range {0}, table {1:R}, {2} vectors tried", nRange, fInv, nVecs ); return true; }
								}
							}
						}
					}
					// (two components stepped, the third from each row)
					float[] ac = { c.X, c.Y, c.Z };
					for( int j = 0; j < 3; j++ ) {
						int a = (j + 1) % 3, b = (j + 2) % 3;
						for( int i = 0; i < 3; i++ ) {
							if( Math.Abs( R[i, j] ) < 1e-3 ) continue;
							for( int da = -WideBox * 3; da <= WideBox * 3; da++ ) {
								for( int db = -WideBox * 3; db <= WideBox * 3; db++ ) {
									float[] q = { ac[0], ac[1], ac[2] };
									q[a] = _Step( q[a], da ); q[b] = _Step( q[b], db );
									float fJ = (float)((v[i] - R[i, a] * q[a] - R[i, b] * q[b]) / R[i, j]);
									for( int dj = -2; dj <= 2; dj++ ) {
										q[j] = _Step( fJ, dj );
										Vec3 qv = new Vec3( q[0], q[1], q[2] );
										if( _Same( _Dir( aRows, qv ), vWant ) && _Same( Compile( aRows, qv ), nBone ) ) { qOut = qv; WideFound++; if( bDiag ) Console.WriteLine( "  wide: found by a solved component, table {0:R}, {1} vectors tried", fInv, nVecs ); return true; }
									}
								}
							}
						}
					}
					// (two components far smaller than the third, a normal along a bone's axis: one stepped, the second from a
					// row with the third as it stands, the third from another row with both, the second once more)
					for( int j1 = 0; j1 < 3; j1++ ) {
						for( int nSwap = 0; nSwap < 2; nSwap++ ) {
							int j2 = (j1 + 1 + nSwap) % 3, j3 = (j1 + 2 - nSwap) % 3;
							for( int i2 = 0; i2 < 3; i2++ ) {
								if( Math.Abs( R[i2, j2] ) < 1e-3 ) continue;
								for( int i3 = 0; i3 < 3; i3++ ) {
									if( i3 == i2 || Math.Abs( R[i3, j3] ) < 1e-3 ) continue;
									for( int d1 = -WideBox; d1 <= WideBox; d1++ ) {
										float[] q = { ac[0], ac[1], ac[2] };
										q[j1] = _Step( q[j1], d1 );
										float f2 = (float)((v[i2] - R[i2, j1] * q[j1] - R[i2, j3] * q[j3]) / R[i2, j2]);
										for( int d2 = -2; d2 <= 2; d2++ ) {
											q[j2] = _Step( f2, d2 );
											float f3 = (float)((v[i3] - R[i3, j1] * q[j1] - R[i3, j2] * q[j2]) / R[i3, j3]);
											for( int d3 = -2; d3 <= 2; d3++ ) {
												q[j3] = _Step( f3, d3 );
												float fKeep = q[j2];
												float f2b = (float)((v[i2] - R[i2, j1] * q[j1] - R[i2, j3] * q[j3]) / R[i2, j2]);
												for( int d4 = -2; d4 <= 1; d4++ ) {
													q[j2] = d4 == -2 ? fKeep : _Step( f2b, d4 );
													Vec3 qv = new Vec3( q[0], q[1], q[2] );
													if( _Same( _Dir( aRows, qv ), vWant ) && _Same( Compile( aRows, qv ), nBone ) ) { qOut = qv; WideFound++; if( bDiag ) Console.WriteLine( "  wide: found by two solved components, table {0:R}, {1} vectors tried", fInv, nVecs ); return true; }
												}
												q[j2] = fKeep;
											}
										}
									}
								}
							}
						}
					}
				}
			}
			// (WideTiny, only when all of the above found none: a component solved from a row in which it has a tiny coefficient.
			// A normal along a bone's axis whose small component is what is left of products that cancel: with the third component
			// near 1 and the second's float steps coarser than the window the small result allows, only the first, with its tiny
			// coefficient in that row, can be tuned finely enough, and it has thousands of float steps of room in the other two
			// rows.  gorrlftplya: (-0.9496988, -8.849296E-11, 0.313163877) from (3.4823785E-07, -1.0299924E-07, 1) under every
			// order of additions; the search above skips rows of coefficient under 1e-3...)
			if( WideTiny ) {
				foreach( float fInv in Table ) {
					System.Collections.Generic.List<float>[] Cand = new System.Collections.Generic.List<float>[3];
					for( int i = 0; i < 3; i++ ) {
						Cand[i] = new System.Collections.Generic.List<float>();
						float f0 = (float)((double)afW[i] / fInv);
						for( int d = -4; d <= 4; d++ ) { float f = _Step( f0, d ); if( (float)(f * fInv) == afW[i] && !Cand[i].Contains( f ) ) Cand[i].Add( f ); }
					}
					foreach( float vx in Cand[0] ) foreach( float vy in Cand[1] ) foreach( float vz in Cand[2] ) {
						if( IntelSse.Rsqrt( (float)((double)vx * vx + (double)vy * vy + (double)vz * vz) ) != fInv ) continue;
						double[] v = { vx, vy, vz };
						Vec3 vWant = new Vec3( vx, vy, vz );
						float[] ac = { (float)(Ri[0, 0] * v[0] + Ri[0, 1] * v[1] + Ri[0, 2] * v[2]), (float)(Ri[1, 0] * v[0] + Ri[1, 1] * v[1] + Ri[1, 2] * v[2]), (float)(Ri[2, 0] * v[0] + Ri[2, 1] * v[1] + Ri[2, 2] * v[2]) };
						for( int j = 0; j < 3; j++ ) {
							int a = (j + 1) % 3, b = (j + 2) % 3;
							for( int i = 0; i < 3; i++ ) {
								if( R[i, j] == 0 || Math.Abs( R[i, j] ) >= 1e-3 ) continue;
								for( int da = -WideBox * 3; da <= WideBox * 3; da++ ) {
									for( int db = -WideBox * 3; db <= WideBox * 3; db++ ) {
										float[] q = { ac[0], ac[1], ac[2] };
										q[a] = _Step( q[a], da ); q[b] = _Step( q[b], db );
										float fJ = (float)((v[i] - R[i, a] * q[a] - R[i, b] * q[b]) / R[i, j]);
										for( int dj = -2; dj <= 2; dj++ ) {
											q[j] = _Step( fJ, dj );
											Vec3 qv = new Vec3( q[0], q[1], q[2] );
											if( _Same( _Dir( aRows, qv ), vWant ) && _Same( Compile( aRows, qv ), nBone ) ) { qOut = qv; WideFound++; WideTinyFound++; if( bDiag ) Console.WriteLine( "  wide: found by a component of tiny coefficient, table {0:R}", fInv ); return true; }
										}
									}
								}
							}
						}
					}
				}
			}
			if( bDiag ) Console.WriteLine( "  wide: none; {0} table values, {1} vectors", Table.Count, nVecs );
			return false;
		}

		// (ZeroSign: pasm welds a vertex to an earlier one by float compares (pasm.exe 0x45EFF0: +0 equals -0), so a normal
		// with a zero component whose signs of zero no source gives under these rows was an earlier segment's vertex of the
		// same shape, welded: gorm_gen's and gorranibits' (0, -0.99999994, -0) under identity rows, which give it from no
		// normal but are given (0, -0.99999994, 0) by (0, -1, 0).  Only for a vertex an earlier segment uses too (bWelded),
		// where the search to the bit finds none and the plain normal does not compile to it as floats either: then the same
		// search with zeros of either sign equal.  --nozerosign: left as missed, the plain normal)
		public static bool ZeroSign = true;
		public static int ZeroSignFound;
		static bool s_bLoose;
		static bool _Same( Vec3 a, Vec3 b ) {
			if( s_bLoose ) return a.X == b.X && a.Y == b.Y && a.Z == b.Z;
			return BitConverter.ToInt32( BitConverter.GetBytes( a.X ), 0 ) == BitConverter.ToInt32( BitConverter.GetBytes( b.X ), 0 )
				&& BitConverter.ToInt32( BitConverter.GetBytes( a.Y ), 0 ) == BitConverter.ToInt32( BitConverter.GetBytes( b.Y ), 0 )
				&& BitConverter.ToInt32( BitConverter.GetBytes( a.Z ), 0 ) == BitConverter.ToInt32( BitConverter.GetBytes( b.Z ), 0 );
		}

		static float _Step( float f, int n ) {
			if( n == 0 ) return f;
			int i = BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 );
			if( f == 0 ) i = 0;
			long o = i >= 0 ? i : (long)int.MinValue - i;
			o += n;
			int r = (int)(o >= 0 ? o : (long)int.MinValue - o);
			return BitConverter.ToSingle( BitConverter.GetBytes( r ), 0 );
		}

		// The model-space normal pasm compiles to nBone; bFound says whether one was found (else the nearest tried)...
		// A model-space normal that compiles to the same as q and is unit long, when q is not and there is one (q itself
		// otherwise).  The Max exporter unitized every normal, and pasm's tangent space (KongToVisFile.cpp BuildNBTs) keeps
		// the length where it rebuilds a basis from the normal (binormal = tangent x normal, not unitized): godmgeode02's
		// binormals came out 0.999756 long where retail's are 1, from sources 0.999756 long that compile the same...
		public static bool PreferUnit = true;
		public static int UnitFound, UnitMissed;
		public static Vec3 NearUnit( float[][] aRows, Vec3 nBone, Vec3 q ) {
			double fLen = Math.Sqrt( (double)q.X * q.X + (double)q.Y * q.Y + (double)q.Z * q.Z );
			if( fLen == 0 || Math.Abs( fLen - 1.0 ) <= 1e-5 ) return q;
			Vec3 c = new Vec3( (float)(q.X / fLen), (float)(q.Y / fLen), (float)(q.Z / fLen) );
			Vec3 Best = q;
			double fBest = Math.Abs( fLen - 1.0 );
			for( int dx = -3; dx <= 3; dx++ ) {
				for( int dy = -3; dy <= 3; dy++ ) {
					for( int dz = -3; dz <= 3; dz++ ) {
						Vec3 t = new Vec3( _Step( c.X, dx ), _Step( c.Y, dy ), _Step( c.Z, dz ) );
						double fOff = Math.Abs( Math.Sqrt( (double)t.X * t.X + (double)t.Y * t.Y + (double)t.Z * t.Z ) - 1.0 );
						if( fOff < fBest && _Same( Compile( aRows, t ), nBone ) ) { Best = t; fBest = fOff; }
					}
				}
			}
			if( fBest <= 1e-5 ) UnitFound++; else UnitMissed++;
			return Best;
		}

		public static Vec3 ModelNormal( float[][] aRows, Vec3 nBone, Vec3 nPlain, out bool bFound, bool bWelded = false ) {
			bFound = true;
			if( _Same( Compile( aRows, nPlain ), nBone ) ) {
				Exact++;
				return nPlain;
			}
			// The rows' inverse (they are near enough orthogonal: the transpose over each row's squared length)...
			double[] afLen2 = new double[3];
			for( int i = 0; i < 3; i++ ) afLen2[i] = (double)aRows[i][0] * aRows[i][0] + (double)aRows[i][1] * aRows[i][1] + (double)aRows[i][2] * aRows[i][2];
			double fLen2 = (double)nBone.X * nBone.X + (double)nBone.Y * nBone.Y + (double)nBone.Z * nBone.Z;
			// The table values that can have made it: the normal before the last multiply was 1 / value as long...
			double fGuess = 1.0 / Math.Sqrt( fLen2 );
			float[] afTable = { IntelSse.Rsqrt( (float)(fLen2 * 0.9995) ), IntelSse.Rsqrt( (float)(fLen2 * 1.0005) ), IntelSse.Rsqrt( (float)fLen2 ), IntelSse.Rsqrt( (float)(fLen2 * 0.999) ), IntelSse.Rsqrt( (float)(fLen2 * 1.001) ) };
			// (...and those between: the table's steps are 0.00049 wide under 1, and a normal of unit rows sits at a step's edge:
			// with the five above 1.00024414 was never tried for a compiled normal a little over 1 long, gom_gen_02, godm_grind)
			// (only after the whole search with the five has found none: what it finds stays as it was)
			if( s_bFine ) {
				float[] afOld = afTable;
				afTable = new[] { 0.9998, 0.9996, 0.99975, 0.9999, 1.0002, 1.0004, 0.9993, 0.9991, 1.0007, 0.9988, 1.0012 }.Select( f => IntelSse.Rsqrt( (float)(fLen2 * f) ) ).Where( f => !afOld.Contains( f ) ).ToArray();
			}
			for( int t = 0; t < afTable.Length; t++ ) {
				bool bDone = false;
				for( int k = 0; k < t; k++ ) if( afTable[k] == afTable[t] ) bDone = true;
				if( bDone ) continue;
				double fInv = afTable[t];
				// (v = nBone / value; n = rows' inverse of v)
				double vx = nBone.X / fInv, vy = nBone.Y / fInv, vz = nBone.Z / fInv;
				double nx = aRows[0][0] * vx / afLen2[0] + aRows[1][0] * vy / afLen2[1] + aRows[2][0] * vz / afLen2[2];
				double ny = aRows[0][1] * vx / afLen2[0] + aRows[1][1] * vy / afLen2[1] + aRows[2][1] * vz / afLen2[2];
				double nz = aRows[0][2] * vx / afLen2[0] + aRows[1][2] * vy / afLen2[1] + aRows[2][2] * vz / afLen2[2];
				Vec3 c = new Vec3( (float)nx, (float)ny, (float)nz );
				for( int nRange = 0; nRange <= 6; nRange++ ) {
					for( int dx = -nRange; dx <= nRange; dx++ ) {
						for( int dy = -nRange; dy <= nRange; dy++ ) {
							for( int dz = -nRange; dz <= nRange; dz++ ) {
								if( Math.Max( Math.Abs( dx ), Math.Max( Math.Abs( dy ), Math.Abs( dz ) ) ) != nRange ) continue;
								Vec3 q = new Vec3( _Step( c.X, dx ), _Step( c.Y, dy ), _Step( c.Z, dz ) );
								if( _Same( Compile( aRows, q ), nBone ) ) {
									Exact++;
									return q;
								}
							}
						}
					}
				}
			}
			// Then with the rows' true inverse (the transpose is off by the rows' skew, more than a small component's float
			// steps), corrected from what the candidate compiles to (the product before the last multiply against want / value),
			// and the float steps round each corrected candidate...
			double[,] R = new double[3, 3], Ri = new double[3, 3];
			int nBox = 3;
#if LMTOOLS
			if( !int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_NORMBOX" ), out nBox ) ) nBox = 3;
#endif
			for( int i = 0; i < 3; i++ ) for( int j = 0; j < 3; j++ ) R[i, j] = aRows[i][j];
			double fDet = R[0, 0] * (R[1, 1] * R[2, 2] - R[1, 2] * R[2, 1]) - R[0, 1] * (R[1, 0] * R[2, 2] - R[1, 2] * R[2, 0]) + R[0, 2] * (R[1, 0] * R[2, 1] - R[1, 1] * R[2, 0]);
			if( fDet != 0 ) {
				for( int i = 0; i < 3; i++ ) {
					for( int j = 0; j < 3; j++ ) {
						int a = (j + 1) % 3, b = (j + 2) % 3, c2 = (i + 1) % 3, d = (i + 2) % 3;
						Ri[i, j] = (R[a, c2] * R[b, d] - R[a, d] * R[b, c2]) / fDet;
					}
				}
				for( int t = 0; t < afTable.Length; t++ ) {
					bool bDone = false;
					for( int k = 0; k < t; k++ ) if( afTable[k] == afTable[t] ) bDone = true;
					if( bDone ) continue;
					double fInv = afTable[t];
					double[] v = { nBone.X / fInv, nBone.Y / fInv, nBone.Z / fInv };
					Vec3 c = new Vec3( (float)(Ri[0, 0] * v[0] + Ri[0, 1] * v[1] + Ri[0, 2] * v[2]), (float)(Ri[1, 0] * v[0] + Ri[1, 1] * v[1] + Ri[1, 2] * v[2]), (float)(Ri[2, 0] * v[0] + Ri[2, 1] * v[1] + Ri[2, 2] * v[2]) );
					for( int nRound = 0; nRound < 4; nRound++ ) {
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_NORMDIAG" ) == "2" ) { Vec3 g = Compile( aRows, c ); Console.WriteLine( "    table {0:R} round {1}: {2:R} {3:R} {4:R} gives {5:R} {6:R} {7:R}", fInv, nRound, c.X, c.Y, c.Z, g.X, g.Y, g.Z ); }
#endif
						for( int dx = -nBox; dx <= nBox; dx++ ) {
							for( int dy = -nBox; dy <= nBox; dy++ ) {
								for( int dz = -nBox; dz <= nBox; dz++ ) {
									Vec3 q = new Vec3( _Step( c.X, dx ), _Step( c.Y, dy ), _Step( c.Z, dz ) );
									if( _Same( Compile( aRows, q ), nBone ) ) {
										Exact++;
										return q;
									}
								}
							}
						}
						// (a component far smaller than the others has float steps far finer than what the others' steps move
						// it by: for each step of two components the third is solved from one row's product)
						for( int j = 0; j < 3; j++ ) {
							int a = (j + 1) % 3, b = (j + 2) % 3;
							for( int i = 0; i < 3; i++ ) {
								if( Math.Abs( R[i, j] ) < 0.1 ) continue;
								for( int da = -3; da <= 3; da++ ) {
									for( int db = -3; db <= 3; db++ ) {
										float[] q = { c.X, c.Y, c.Z };
										q[a] = _Step( q[a], da ); q[b] = _Step( q[b], db );
										float fJ = (float)((v[i] - R[i, a] * q[a] - R[i, b] * q[b]) / R[i, j]);
										for( int dj = -1; dj <= 1; dj++ ) {
											q[j] = _Step( fJ, dj );
											Vec3 qv = new Vec3( q[0], q[1], q[2] );
											if( _Same( Compile( aRows, qv ), nBone ) ) {
												Exact++;
												return qv;
											}
										}
									}
								}
							}
						}
						double[] r = { v[0] - (R[0, 0] * c.X + R[0, 1] * c.Y + R[0, 2] * c.Z), v[1] - (R[1, 0] * c.X + R[1, 1] * c.Y + R[1, 2] * c.Z), v[2] - (R[2, 0] * c.X + R[2, 1] * c.Y + R[2, 2] * c.Z) };
						Vec3 c1 = new Vec3( (float)(c.X + Ri[0, 0] * r[0] + Ri[0, 1] * r[1] + Ri[0, 2] * r[2]), (float)(c.Y + Ri[1, 0] * r[0] + Ri[1, 1] * r[1] + Ri[1, 2] * r[2]), (float)(c.Z + Ri[2, 0] * r[0] + Ri[2, 1] * r[1] + Ri[2, 2] * r[2]) );
						if( _Same( c1, c ) ) break;
						c = c1;
					}
				}
			}
			if( FineTable && !s_bFine ) {
				s_bFine = true;
				int nMissed = Missed;
				Vec3 qFine = ModelNormal( aRows, nBone, nPlain, out bFound );
				s_bFine = false;
				if( bFound ) return qFine;
				Missed = nMissed;
				bFound = true;
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_NORMVAR" ) != null && fDet != 0 ) {
				// (which other arithmetic would have a source normal for these bits: 0 float products and sums, 1 double dot and float length, 2 float dot and double length)
				for( int nVar = 0; nVar < 3; nVar++ ) {
					Func<Vec3, Vec3> Comp = n => {
						float[] o = new float[3];
						for( int i = 0; i < 3; i++ ) {
							if( nVar == 1 ) o[i] = (float)((double)aRows[i][0] * n.X + (double)aRows[i][1] * n.Y + (double)aRows[i][2] * n.Z);
							else { float p0 = (float)(aRows[i][0] * n.X), p1 = (float)(aRows[i][1] * n.Y), p2 = (float)(aRows[i][2] * n.Z); float q0 = (float)(p0 + p1); o[i] = (float)(q0 + p2); }
						}
						float fL;
						if( nVar == 2 ) fL = (float)((double)o[0] * o[0] + (double)o[1] * o[1] + (double)o[2] * o[2]);
						else { float x2 = (float)(o[0] * o[0]), y2 = (float)(o[1] * o[1]), z2 = (float)(o[2] * o[2]); float q = (float)(x2 + y2); fL = (float)(q + z2); }
						float fI = IntelSse.Rsqrt( fL );
						return new Vec3( (float)(o[0] * fI), (float)(o[1] * fI), (float)(o[2] * fI) );
					};
					bool bHit = false;
					for( int t = 0; t < afTable.Length && !bHit; t++ ) {
						double fInv = afTable[t];
						double[] v = { nBone.X / fInv, nBone.Y / fInv, nBone.Z / fInv };
						Vec3 c = new Vec3( (float)(Ri[0, 0] * v[0] + Ri[0, 1] * v[1] + Ri[0, 2] * v[2]), (float)(Ri[1, 0] * v[0] + Ri[1, 1] * v[1] + Ri[1, 2] * v[2]), (float)(Ri[2, 0] * v[0] + Ri[2, 1] * v[1] + Ri[2, 2] * v[2]) );
						for( int dx = -5; dx <= 5 && !bHit; dx++ ) for( int dy = -5; dy <= 5 && !bHit; dy++ ) for( int dz = -5; dz <= 5 && !bHit; dz++ )
							if( _Same( Comp( new Vec3( _Step( c.X, dx ), _Step( c.Y, dy ), _Step( c.Z, dz ) ) ), nBone ) ) bHit = true;
					}
					if( bHit ) VarHits[nVar]++;
				}
				VarHits[3]++;
			}
#endif
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_NORMDIAG" ) != null ) {
				Vec3 g = Compile( aRows, nPlain );
				Func<float, string> Hex = f => BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 ).ToString( "x8" );
				Console.WriteLine( "  normdiag bits: want {0} {1} {2} rows {3}", Hex( nBone.X ), Hex( nBone.Y ), Hex( nBone.Z ), string.Join( " / ", aRows.Select( r => Hex( r[0] ) + " " + Hex( r[1] ) + " " + Hex( r[2] ) ) ) );
				Console.WriteLine( "  normdiag: want {0:R} {1:R} {2:R} (len2 {3:R}) plain gives {4:R} {5:R} {6:R}; rows {7:R} {8:R} {9:R} / {10:R} {11:R} {12:R} / {13:R} {14:R} {15:R}; row len2 {16:R} {17:R} {18:R}", nBone.X, nBone.Y, nBone.Z, fLen2, g.X, g.Y, g.Z,
					aRows[0][0], aRows[0][1], aRows[0][2], aRows[1][0], aRows[1][1], aRows[1][2], aRows[2][0], aRows[2][1], aRows[2][2], afLen2[0], afLen2[1], afLen2[2] );
			}
#endif
			if( !s_bFine ) {
				Vec3 qWide;
				if( WideBox > 0 && WideSearch( aRows, nBone, out qWide, Environment.GetEnvironmentVariable( "UNPASM_NORMDIAG" ) != null ) ) { bFound = true; Exact++; return qWide; }
			}
			if( ZeroSign && bWelded && !s_bLoose && !s_bFine && (nBone.X == 0 || nBone.Y == 0 || nBone.Z == 0) ) {
				int nMissed = Missed, nExact = Exact;
				s_bLoose = true;
				Vec3 qLoose = ModelNormal( aRows, nBone, nPlain, out bFound );
				s_bLoose = false;
				Missed = nMissed; Exact = nExact;
				// (the plain normal itself, already equal but for a zero's sign: left as it was, counted missed)
				if( bFound && !(qLoose.X == nPlain.X && qLoose.Y == nPlain.Y && qLoose.Z == nPlain.Z) ) { ZeroSignFound++; return qLoose; }
			}
			Missed++;
			bFound = false;
			return nPlain;
		}
	}
}
