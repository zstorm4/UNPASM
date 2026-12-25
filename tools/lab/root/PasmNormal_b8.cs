//////////////////////////////////////////////////////////////////////////////////////
// PasmNormal.cs - what pasm makes of a rigid segment's vertex normal, and the model-space normal it makes a given one from.
//
// Author: Claude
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
// 12/18/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;

namespace Unpasm {

	static class PasmNormal {

		public static int Exact, Missed;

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

		// MultDir of the transposed rows: each component a row's dot product with the normal...
		static Vec3 _Dir( float[][] aRows, Vec3 n ) {
			return new Vec3( (float)((double)aRows[0][0] * n.X + (double)aRows[0][1] * n.Y + (double)aRows[0][2] * n.Z),
							 (float)((double)aRows[1][0] * n.X + (double)aRows[1][1] * n.Y + (double)aRows[1][2] * n.Z),
							 (float)((double)aRows[2][0] * n.X + (double)aRows[2][1] * n.Y + (double)aRows[2][2] * n.Z) );
		}

		public static Vec3 Compile( float[][] aRows, Vec3 n ) {
			Vec3 v = _Dir( aRows, n );
			float fInv = IntelSse.Rsqrt( (float)((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z) );
			return new Vec3( v.X * fInv, v.Y * fInv, v.Z * fInv );
		}

		static bool _Same( Vec3 a, Vec3 b ) {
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
		public static Vec3 ModelNormal( float[][] aRows, Vec3 nBone, Vec3 nPlain, out bool bFound ) {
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
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_NORMDIAG" ) != null ) {
				Vec3 g = Compile( aRows, nPlain );
				Console.WriteLine( "  normdiag: want {0:R} {1:R} {2:R} (len2 {3:R}) plain gives {4:R} {5:R} {6:R}; rows {7:R} {8:R} {9:R} / {10:R} {11:R} {12:R} / {13:R} {14:R} {15:R}; row len2 {16:R} {17:R} {18:R}", nBone.X, nBone.Y, nBone.Z, fLen2, g.X, g.Y, g.Z,
					aRows[0][0], aRows[0][1], aRows[0][2], aRows[1][0], aRows[1][1], aRows[1][2], aRows[2][0], aRows[2][1], aRows[2][2], afLen2[0], afLen2[1], afLen2[2] );
			}
#endif
			Missed++;
			bFound = false;
			return nPlain;
		}
	}
}
