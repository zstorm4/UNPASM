//////////////////////////////////////////////////////////////////////////////////////
// PasmSphere.cs - pasm's segment and bone bounding spheres, bit for bit.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// ApeToKongFormat.cpp ComputeSegBoundingSphereFromKongTris: the smaller of the box's
// sphere (utils_GetBoundingSphereFromMinMax) and the sphere round the corners' average
// (every corner of every triangle of the segment in order, times rcpss( count ); the
// radius the square root of the greatest squared distance, times 1.001).
// KongToMLMesh.cpp (the bone array): a bone used by one rigid segment alone gets that
// sphere, the centre through its AtRestModelToBone (MultPoint), the radius times the
// length of the matrix's right row (fmath_Sqrt: rsqrtss, rcpss); the centre by the SSE
// MulPoint (floats throughout), not the x87 MultPoint of the vertices.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/19/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;

namespace Unpasm {

	static class PasmSphere {
		// (how the squared distance is summed and held: tried against pasm's output with `lmtools sphemu`)
		public static int Variant = _EnvInt( "UNPASM_SPHVARIANT", 0 );
		static int _EnvInt( string s, int nDefault ) { int n; return int.TryParse( Environment.GetEnvironmentVariable( s ), out n ) ? n : nDefault; }

		public const float FUDGE = 1.001f;
		public static bool UnroundedTie = true;

		// fmath_Sqrt: rsqrtss, then rcpss...
		public static float FastSqrt( float f ) { return IntelSse.Rcp( IntelSse.Rsqrt( f ) ); }

		// The squared distance of a corner from the centre (CFVec3 operator -, Mag2())...
		public static float Dist2( Vec3 c, Vec3 p ) {
			int v = Variant % 10;
			if( v == 1 ) {
				// (the differences not rounded to float)
				double x = (double)c.X - p.X, y = (double)c.Y - p.Y, z = (double)c.Z - p.Z;
				return (float)(x * x + y * y + z * z);
			}
			float dx = (float)(c.X - p.X), dy = (float)(c.Y - p.Y), dz = (float)(c.Z - p.Z);
			double a = (double)dx * dx, b = (double)dy * dy, d = (double)dz * dz;
			if( v == 2 ) return (float)(a + (b + d));
			if( v == 3 ) return (float)((a + d) + b);
			if( v == 4 ) return (float)((float)((float)a + (float)b) + (float)d);
			return (float)((a + b) + d);
		}

		public static void Box( List<Vec3> Corners, out Vec3 Centre, out float fRadius, out Vec3 Min, out Vec3 Max ) {
			Min = Corners[0]; Max = Corners[0];
			foreach( Vec3 p in Corners ) {
				Min.X = Math.Min( p.X, Min.X ); Min.Y = Math.Min( p.Y, Min.Y ); Min.Z = Math.Min( p.Z, Min.Z );
				Max.X = Math.Max( p.X, Max.X ); Max.Y = Math.Max( p.Y, Max.Y ); Max.Z = Math.Max( p.Z, Max.Z );
			}
			float dx = (float)((float)(Max.X - Min.X) * 0.5f), dy = (float)((float)(Max.Y - Min.Y) * 0.5f), dz = (float)((float)(Max.Z - Min.Z) * 0.5f);
			Centre = new Vec3( (float)(Min.X + dx), (float)(Min.Y + dy), (float)(Min.Z + dz) );
			fRadius = (float)((double)FastSqrt( (float)((double)dx * dx + (double)dy * dy + (double)dz * dz) ) * FUDGE);
		}

		public static Vec3 Average( List<Vec3> Corners ) {
			float x = 0, y = 0, z = 0;
			foreach( Vec3 p in Corners ) { x = (float)(x + p.X); y = (float)(y + p.Y); z = (float)(z + p.Z); }
			float fR = IntelSse.Rcp( (float)Corners.Count );
			return new Vec3( (float)(x * fR), (float)(y * fR), (float)(z * fR) );
		}

		public static float AverageRadius( List<Vec3> Corners, Vec3 c ) {
			float fMax = 0;
			foreach( Vec3 p in Corners ) { float f = Dist2( c, p ); if( f > fMax ) fMax = f; }
			return (float)((double)(float)Math.Sqrt( (double)fMax ) * FUDGE);
		}

		// The segment's sphere from its corners in pasm's order (bBox: the box's was the smaller)...
		public static void Segment( List<Vec3> Corners, out Vec3 Centre, out float fRadius, out bool bBox ) {
			Vec3 Min, Max, cBox;
			float fBox;
			Box( Corners, out cBox, out fBox, out Min, out Max );
			Centre = Average( Corners );
			fRadius = AverageRadius( Corners, Centre );
			// (pasm.exe 0x405A9D-0x405AB6: the box's radius against the average's still on the x87 stack, the square root
			// times 1.001 not yet rounded to a float; differs from the rounded one on an exact tie only.  --nospheretie)
			if( UnroundedTie ) {
				float fMax = 0;
				foreach( Vec3 p in Corners ) { float f = Dist2( Centre, p ); if( f > fMax ) fMax = f; }
				bBox = (double)fBox < (double)(float)Math.Sqrt( (double)fMax ) * FUDGE;
			} else bBox = fBox < fRadius;
			if( bBox ) { Centre = cBox; fRadius = fBox; }
		}

		// The mesh header's box and sphere (KongDef.cpp KongMesh_t::ComputeBoundingSphere): the centre ( Min + Max ) / 2 (a
		// multiply by rcpss( 2 )), the radius from the corner furthest from it...
		public static void Mesh( List<Vec3> Corners, out Vec3 Min, out Vec3 Max, out Vec3 Centre, out float fRadius ) {
			Min = Corners[0]; Max = Corners[0];
			foreach( Vec3 p in Corners ) {
				Min.X = Math.Min( p.X, Min.X ); Min.Y = Math.Min( p.Y, Min.Y ); Min.Z = Math.Min( p.Z, Min.Z );
				Max.X = Math.Max( p.X, Max.X ); Max.Y = Math.Max( p.Y, Max.Y ); Max.Z = Math.Max( p.Z, Max.Z );
			}
			float fR = IntelSse.Rcp( 2f );
			Centre = new Vec3( (float)((float)(Min.X + Max.X) * fR), (float)((float)(Min.Y + Max.Y) * fR), (float)((float)(Min.Z + Max.Z) * fR) );
			fRadius = AverageRadius( Corners, Centre );
		}

		// The bone's sphere from its one segment's...
		public static void Bone( Mtx43 ModelToBone, Vec3 Centre, float fRadius, out Vec3 cBone, out float fBone ) {
			Vec3 r = ModelToBone.Right;
			float fScale = FastSqrt( (float)((double)r.X * r.X + (double)r.Y * r.Y + (double)r.Z * r.Z) );
			if( Variant / 10 % 10 == 1 ) fScale = FastSqrt( (float)((float)((float)(r.X * r.X) + (float)(r.Y * r.Y)) + (float)(r.Z * r.Z)) );
			fBone = (float)((double)fRadius * fScale);
			// (CFMtx43A::MulPoint( CFVec3A &, const CFVec3A & ): SSE, every product and sum a float; ((x + pos) + y) + z)
			Mtx43 m = ModelToBone;
			cBone = new Vec3( (float)((float)((float)((float)(m.Right.X * Centre.X) + m.Pos.X) + (float)(m.Up.X * Centre.Y)) + (float)(m.Front.X * Centre.Z)),
							  (float)((float)((float)((float)(m.Right.Y * Centre.X) + m.Pos.Y) + (float)(m.Up.Y * Centre.Y)) + (float)(m.Front.Y * Centre.Z)),
							  (float)((float)((float)((float)(m.Right.Z * Centre.X) + m.Pos.Z) + (float)(m.Up.Z * Centre.Y)) + (float)(m.Front.Z * Centre.Z)) );
		}
	}
}
