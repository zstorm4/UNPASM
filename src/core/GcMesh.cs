//////////////////////////////////////////////////////////////////////////////////////
// GcMesh.cs - a GameCube master's mesh (.ape) and world (.wld) in the Xbox's layout.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// An FMesh_t is the same on both but for its byte order, its bones (312 bytes a bone, the
// Xbox's 320: no padding at the end) and its collision normals (16-bit, 1/16384; floats on the
// Xbox): those are turned round where they lie.  What it draws is another thing (App/pasm2/
// Mesh Converter/MLMesh_GC.cpp, MLMaterial_GC.cpp; Lib/Fang2/gc/fgcmesh.h, fgcvb.h):
//
//   FGCMesh_t 32 (at FMesh_t's pMeshIS): +20 flags, +21 buffer count, +24 the FGCVB_t array,
//     +28 the skin
//   FGCVB_t 28: +0 flags (1 skinned, 0x10 normals with binormals and tangents), +2 positions,
//     +4 their type (GX: 1 s8, 3 s16, 4 f32), +5 their indices' (2 u8, 3 u16), +7 fractional bits,
//     +8 colours, +10 their indices' type, +12 positions, +16 colours (RGBA), +20 texture
//     coordinates (s16, 8 fractional bits), +24 normals with binormals and tangents (9 x s8, 1/64)
//   FGCMeshSkin_t: +0 transforms, +8 them (FGCTransDesc_t 8: matrix count, vertex count, 4 bones),
//     +12 vertices, +16 them (s16: position 1/64, normal 1/16384), +20 weights (4 x u8) of the
//     vertices with more than one matrix
//   a material's FGCMeshMaterial_t: its display list containers (FGC_DLCont_t 24: +0 flags (1
//     skinned, 2 one colour, 4 bump mapped, 0x80 in the world's streaming data), +1 the bone, +2
//     LOD, +3 part, +6 list triangles, +8 strips, +10 lists, +11 buffer, +12 bytes, +16 the list,
//     +20 the colour)
//   a display list: primitives to its end or a zero, each a command (0x98 strip, 0x90 triangles; the low
//     bits a vertex format), a 16-bit vertex count, and a vertex's indices: position, normal
//     (16-bit), in a world's bump-mapped one binormal and tangent (16-bit), colour unless the
//     container has one, a 16-bit one for each base and lightmap texture coordinate
//   a normal's index is into pasm's unit sphere (_Sphere), but a bump-mapped object's is into its
//     buffer's and a skinned one's is the position's
//
// Each distinct set of indices becomes a vertex of an Xbox vertex buffer, and each container a
// cluster with the same triangles in the same order.  The collision triangles index positions, so they
// get buffers of positions of their own.  The skinned containers do not say which segment they are of:
// the one whose bones hold all its vertices' is taken, triangle by triangle where none holds them all.
//
// What the GameCube does not have: positions are 8- or 16-bit but where pasm found that too
// coarse, normals are one of 32774 directions, texture coordinates steps of 1/256, weights of
// 1/255.  Those are the master's values, and the middle of the step where pasm cut the rest off.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 unpasm      Created: GameCube masters.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	class GcMesh {
		const int _GX_S8 = 1, _GX_S16 = 3, _GX_F32 = 4, _GX_INDEX8 = 2;
		const int _DL_CONSTANT_COLOR = 0x02, _DL_BUMP = 0x04, _DL_STREAMING = 0x80;
		const int _VB_SKINNED = 0x01, _VB_NBT = 0x10;
		const int _MAX_VERTS = 65535;

		//==============================================================================
		// pasm's unit sphere of normals
		//==============================================================================

		// For each degree down from the pole, that many directions across an octant, as 64ths cut off to whole numbers; the
		// other octants the same with signs turned, 4096 on; then the six axes.  (fmesh.cpp)...
		const int _OCTANT = 4096, _AXES = 32768;
		static Vec3[] _aSphere;
		static Vec3 _Sphere( int nIndex ) {
			if( _aSphere == null ) {
				Vec3[] a = new Vec3[_AXES + 6];
				int[,] anSign = { { 1, 1, 1 }, { -1, 1, 1 }, { -1, 1, -1 }, { 1, 1, -1 }, { 1, -1, 1 }, { -1, -1, 1 }, { -1, -1, -1 }, { 1, -1, -1 } };
				int n = 1;
				for( int nDeg = 1; nDeg <= 90; nDeg++ ) {
					double fY = (float)Math.Cos( nDeg * Math.PI / 180 ), fR = (float)Math.Sin( nDeg * Math.PI / 180 );
					for( int i = nDeg; i > 0; i--, n++ ) {
						double f = 90.0 / nDeg * i * Math.PI / 180;
						// (the middle of the step each 64th stands for)
						Vec3 v = _Unit( _Mid( (int)(fR * Math.Sin( f ) * 64) ), _Mid( (int)(fY * 64) ), _Mid( (int)(fR * Math.Cos( f ) * 64) ) );
						for( int o = 0; o < 8; o++ ) {
							a[n + o * _OCTANT] = new Vec3( v.X * anSign[o, 0], v.Y * anSign[o, 1], v.Z * anSign[o, 2] );
						}
					}
				}
				a[_AXES] = new Vec3( 0, 1, 0 ); a[_AXES + 1] = new Vec3( 0, -1, 0 );
				a[_AXES + 2] = new Vec3( 1, 0, 0 ); a[_AXES + 3] = new Vec3( -1, 0, 0 );
				a[_AXES + 4] = new Vec3( 0, 0, 1 ); a[_AXES + 5] = new Vec3( 0, 0, -1 );
				_aSphere = a;
			}
			if( nIndex >= _aSphere.Length ) {
				throw new FormatException( "a normal past the unit sphere's last" );
			}
			return _aSphere[nIndex];
		}

		static double _Mid( int n ) { return n > 0 ? n + 0.5 : n < 0 ? n - 0.5 : 0; }
		static Vec3 _Unit( double x, double y, double z ) {
			double f = Math.Sqrt( x * x + y * y + z * z );
			return f > 0 ? new Vec3( (float)(x / f), (float)(y / f), (float)(z / f) ) : new Vec3( 0, 1, 0 );
		}

		//==============================================================================
		// The two files
		//==============================================================================

		public static byte[] Ape( byte[] a ) { return new GcMesh( a, null, 0 )._Convert(); }

		// A world: each volume's mesh converted and the file laid out again, without the streaming data (the display lists)...
		public static byte[] World( byte[] a ) {
			GcSwap S = new GcSwap( a );
			S.U32s( 0, 11 );
			if( Bin.U32( a, 0 ) != a.Length ) {
				throw new FormatException( "the world header's size isn't the file's" );
			}
			int nMeshes = (int)Bin.U32( a, 4 ), nOffsets = (int)Bin.U32( a, 8 ), nSizes = (int)Bin.U32( a, 12 );
			int nWorld = (int)Bin.U32( a, 20 ), nWorldBytes = (int)Bin.U32( a, 24 ), nStream = (int)Bin.U32( a, 28 ), nInit = (int)Bin.U32( a, 36 ), nInitBytes = (int)Bin.U32( a, 40 );
			BinWriter W = new BinWriter();
			W.Zeros( 44 + nMeshes * 8 );
			for( int i = 0; i < nMeshes; i++ ) {
				byte[] m;
				try {
					m = new GcMesh( _Slice( a, (int)S.U32( nOffsets + i * 4 ), (int)S.U32( nSizes + i * 4 ) ), a, nStream )._Convert();
				} catch( FormatException e ) {
					throw new FormatException( "volume mesh " + i + ": " + e.Message );
				}
				W.Zeros( -W.Pos & 15 );
				W.PatchU32( 44 + i * 4, (uint)W.Pos );
				W.PatchU32( 44 + (nMeshes + i) * 4, (uint)m.Length );
				W.Bytes( m );
			}
			W.Zeros( -W.Pos & 15 );
			int nVisAt = W.Pos;
			byte[] aVis = _Slice( a, nWorld, nWorldBytes );
			_Vis( new GcSwap( aVis ) );
			W.Bytes( aVis );
			W.Zeros( -W.Pos & 15 );
			int nInitAt = W.Pos;
			if( nInitBytes > 0 ) {
				byte[] aInit = _Slice( a, nInit, nInitBytes );
				_Init( new GcSwap( aInit ) );
				W.Bytes( aInit );
			}
			W.PatchU32( 4, (uint)nMeshes );
			W.PatchU32( 8, 44 ); W.PatchU32( 12, (uint)(44 + nMeshes * 4) );
			W.PatchU32( 20, (uint)nVisAt ); W.PatchU32( 24, (uint)nWorldBytes );
			W.PatchU32( 36, (uint)nInitAt ); W.PatchU32( 40, (uint)nInitBytes );
			W.PatchU32( 0, (uint)W.Pos );
			return W.ToArray();
		}

		static byte[] _Slice( byte[] a, int nOffset, int nBytes ) {
			if( nOffset < 0 || nBytes < 0 || nOffset + nBytes > a.Length ) {
				throw new FormatException( string.Format( "a block at 0x{0:x} (+{1}) is outside the file ({2} bytes)", nOffset, nBytes, a.Length ) );
			}
			byte[] b = new byte[nBytes];
			Array.Copy( a, nOffset, b, 0, nBytes );
			return b;
		}

		static void _Light( GcSwap S, int n ) {
			S.U32( n + 48 );
			S.U16( n + 52 );
			S.U32s( n + 56, 25 );
		}

		// The vis data (XbWorld._ReadVis: the same records)...
		static void _Vis( GcSwap S ) {
			S.U16s( 0, 4 );
			S.U32s( 8, 17 );
			int nPortals = S.U16( 0 ), nCells = S.U16( 2 ), nVolumes = S.U16( 4 ), nLights = S.U16( 6 );
			int nPortalArray = S.At( 60 ), nVolumeArray = S.At( 64 ), nCellArray = S.At( 68 ), nLightArray = S.At( 72 );
			for( int i = 0; i < nPortals; i++ ) {
				int n = nPortalArray + i * 92;
				S.U16s( n, 4 );
				S.U16( n + 10 );
				S.U32s( n + 12, 20 );
			}
			for( int i = 0; i < nVolumes; i++ ) {
				int n = nVolumeArray + i * 124;
				S.U16( n );
				S.U32s( n + 16, 4 );
				S.U16( n + 34 );
				S.U16s( S.At( n + 112 ), S.A[n + 32] );
				S.U32( n + 116 );
			}
			for( int i = 0; i < nCells; i++ ) {
				int n = nCellArray + i * 24;
				S.U32s( n, 4 );
				S.U16( n + 16 );
				int nPlanes = S.A[n + 18];
				S.U32s( S.At( n + 20 ), nPlanes * 8 );
			}
			for( int i = 0; i < nLights; i++ ) _Light( S, nLightArray + i * 156 );
		}

		// The init block (XbWorld._ReadInit: the same records; offsets from the shape array at 16)...
		static void _Init( GcSwap S ) {
			const int nBase = 16;
			int nShapes = (int)S.U32( 0 );
			for( int i = 0; i < nShapes; i++ ) {
				int n = nBase + i * 64;
				S.U32s( n, 16 );
				int nType = (int)Bin.U32( S.A, n ), k = nBase + (int)Bin.U32( S.A, n + 4 ), nData = (int)Bin.U32( S.A, n + 60 );
				if( nData != 0 ) {
					GcMaster.GameData( S, nBase + nData );
				}
				switch( nType ) {
				case XbWorld.SHAPE_LINE: S.U32( k ); break;
				case XbWorld.SHAPE_SPLINE: { int nPoints = (int)S.U32( k ); S.U32( k + 4 ); S.U32s( nBase + S.At( k + 8 ), nPoints * 3 ); break; }
				case XbWorld.SHAPE_BOX: S.U32s( k, 3 ); break;
				case XbWorld.SHAPE_SPHERE: S.U32( k ); break;
				case XbWorld.SHAPE_CYLINDER: S.U32s( k, 2 ); break;
				case XbWorld.SHAPE_MESH:
					S.U32s( k, 5 );
					S.U16s( k + 20, 4 );
					S.U32s( k + 28, 5 );
					// (baked colours: one array for the whole mesh, for its colours' indices; RGBA to the Xbox's ARGB)
					int nStreamArray = nBase + S.At( k + 52 );
					for( int c = 0; c < S.A[k + 48]; c++ ) {
						int m = nStreamArray + c * 8;
						S.U16( m );
						int nColors = S.U16( m + 2 ), nAt = nBase + S.At( m + 4 );
						for( int x = 0; x < nColors; x++ ) {
							uint v = S.U32( nAt + x * 4 );
							byte[] o = BitConverter.GetBytes( (v >> 8) | (v << 24) );
							Array.Copy( o, 0, S.A, nAt + x * 4, 4 );
						}
					}
					break;
				}
			}
		}

		//==============================================================================
		// A mesh
		//==============================================================================

		byte[] _A;				// The mesh's own bytes
		GcSwap _S;
		byte[] _aList;			// Where the display lists are: the mesh, or the world file from _nListBase
		int _nListBase;
		BinWriter _W = new BinWriter();		// What goes after the mesh's bytes
		int _nBase;				// Their length

		GcMesh( byte[] a, byte[] aStream, int nStream ) {
			_A = a;
			_S = new GcSwap( a );
			_aList = aStream ?? a;
			_nListBase = nStream;
			_nBase = (a.Length + 15) & ~15;
		}

		uint _Here { get { return (uint)(_nBase + _W.Pos); } }
		void _Align( int n ) { _W.Zeros( (n - _W.Pos % n) % n ); }
		void _Put( int n, uint nValue ) { Array.Copy( BitConverter.GetBytes( nValue ), 0, _A, n, 4 ); }
		static short _BE16( byte[] a, int n ) { return (short)((a[n] << 8) | a[n + 1]); }
		static float _BEF32( byte[] a, int n ) { return BitConverter.ToSingle( new byte[] { a[n + 3], a[n + 2], a[n + 1], a[n] }, 0 ); }

		class Gvb {
			public int Flags, PosCount, PosType, PosIdxType, PosFrac, ColorCount, ColorIdxType, Pos, Color, ST, NBT;
			public bool Skinned { get { return (Flags & _VB_SKINNED) != 0; } }
		}
		List<Gvb> _Gvbs = new List<Gvb>();
		int[] _anSkinBones;			// Per skinned vertex: 4 bones (255 none)
		float[] _afSkinWeights;
		int _nSkinVerts, _nSkinVertAt;

		// A vertex buffer being made, and its vertices by the GameCube indices they came from...
		class Xvb {
			public int Info, STs, LMs, Count, Gvb, Seg;
			public bool Skinned, Coll;
			public BinWriter Verts = new BinWriter(), LMVerts = new BinWriter();
			public Dictionary<Key, int> Map = new Dictionary<Key, int>();
		}
		List<Xvb> _Xvbs = new List<Xvb>();
		struct Key : IEquatable<Key> {
			public int Vb, Seg;
			public uint Color;
			public long PosNorm, ST01, ST23;
			public bool Equals( Key k ) { return Vb == k.Vb && Seg == k.Seg && Color == k.Color && PosNorm == k.PosNorm && ST01 == k.ST01 && ST23 == k.ST23; }
			public override bool Equals( object o ) { return o is Key && Equals( (Key)o ); }
			public override int GetHashCode() {
				long n = ((Vb * 31 + Seg) * 31L + Color) * 1000003 + PosNorm * 31 + (PosNorm >> 32) * 7919 + ST01 * 17 + (ST01 >> 32) * 104729 + ST23 * 13;
				return (int)(n ^ (n >> 32));
			}
		}

		class Corner { public int Pos, Norm, Color = -1; public int[] ST = new int[4]; }
		class Prim { public bool Strip; public List<Corner> Corners = new List<Corner>(); }

		byte[] _Convert() {
			GcSwap S = _S;
			byte[] a = _A;
			S.U32s( 16, 10 );
			S.U16s( 56, 2 );
			S.U32s( 72, 8 );
			S.U32s( 104, 8 );
			int nBones = a[62], nSegs = a[63], nTexIDs = a[64], nLights = a[67], nMtls = a[68], nTrees = a[69];
			int nSegAt = (int)Bin.U32( a, 104 ), nBoneAt = (int)Bin.U32( a, 108 ), nLightAt = (int)Bin.U32( a, 112 ), nMtlAt = (int)Bin.U32( a, 120 );
			int nTreeAt = (int)Bin.U32( a, 124 ), nTexIDAt = (int)Bin.U32( a, 128 ), nIS = (int)Bin.U32( a, 132 );
			for( int i = 0; i < nSegs; i++ ) S.U32s( nSegAt + i * 24, 4 );
			if( nBones > 0 ) {
				_Align( 16 );
				_Put( 108, _Here );
				for( int i = 0; i < nBones; i++ ) {
					int n = nBoneAt + i * 312;
					S.U32s( n + 32, 68 );
					_W.Bytes( _Slice( a, n, 312 ) );
					_W.Zeros( 8 );
				}
			}
			for( int i = 0; i < nLights; i++ ) _Light( S, nLightAt + i * 156 );
			for( int i = 0; i < nTexIDs; i++ ) {
				int n = nTexIDAt + i * 24;
				S.U32s( n + 4, 4 );
				int nPalette = (int)Bin.U32( a, n + 4 );
				if( nPalette != 0 ) S.U32s( nPalette, a[n + 2] );
			}

			// The buffers and the skin...
			S.U32s( nIS, 5 );
			int nVBs = a[nIS + 21], nVBAt = S.At( nIS + 24 ), nSkin = S.At( nIS + 28 );
			for( int i = 0; i < nVBs; i++ ) {
				int n = nVBAt + i * 28;
				S.U16s( n, 2 ); S.U16( n + 8 ); S.U32s( n + 12, 4 );
				_Gvbs.Add( new Gvb { Flags = Bin.U16( a, n ), PosCount = Bin.U16( a, n + 2 ), PosType = a[n + 4], PosIdxType = a[n + 5], PosFrac = a[n + 7], ColorCount = Bin.U16( a, n + 8 ), ColorIdxType = a[n + 10],
					Pos = (int)Bin.U32( a, n + 12 ), Color = (int)Bin.U32( a, n + 16 ), ST = (int)Bin.U32( a, n + 20 ), NBT = (int)Bin.U32( a, n + 24 ) } );
			}
			if( nSkin != 0 ) _ReadSkin( nSkin );

			// What is drawn, then the collision...
			for( int i = 0; i < nMtls; i++ ) _Material( nMtlAt + i * 72 );
			_LooseTexInsts();
			for( int t = 0; t < nTrees && nTreeAt != 0; t++ ) _Tree( nTreeAt + t * 68 );
			_Orphans();
			_WriteBuffers();

			byte[] w = _W.ToArray(), o = new byte[_nBase + w.Length];
			Array.Copy( _A, o, _A.Length );
			Array.Copy( w, 0, o, _nBase, w.Length );
			return o;
		}

		// The skinned vertices' bones and weights, transform by transform: the vertices lie in the transforms' order, and the
		// weights start with the first that has two bones...
		void _ReadSkin( int n ) {
			_S.U16s( n, 4 );
			int nDescs = Bin.U16( _A, n ), nDescAt = _S.At( n + 8 ), nWeightAt = _S.At( n + 20 );
			_nSkinVerts = (int)_S.U32( n + 12 );
			_nSkinVertAt = _S.At( n + 16 );
			_anSkinBones = new int[_nSkinVerts * 4];
			_afSkinWeights = new float[_nSkinVerts * 4];
			int v = 0, nWeight = 0;
			for( int d = 0; d < nDescs; d++ ) {
				int m = nDescAt + d * 8, nMatrices = _A[m], nCount = _S.U16( m + 2 );
				if( v + nCount > _nSkinVerts || nMatrices < 1 || nMatrices > 4 ) {
					throw new FormatException( "a skin transform's vertices run past the skin's" );
				}
				for( int i = 0; i < nCount; i++, v++ ) {
					// (a weight's byte was cut off from weight x 255: the middle of what it stands for, and the sum 1)
					double fSum = 0;
					double[] af = new double[4];
					for( int k = 0; k < 4; k++ ) {
						_anSkinBones[v * 4 + k] = k < nMatrices ? _A[m + 4 + k] : 255;
						af[k] = k >= nMatrices ? 0 : nMatrices == 1 ? 1 : _A[nWeightAt + nWeight * 4 + k] + 0.5;
						fSum += af[k];
					}
					for( int k = 0; k < 4; k++ ) _afSkinWeights[v * 4 + k] = (float)(af[k] / fSum);
					if( nMatrices > 1 ) nWeight++;
				}
			}
			if( v != _nSkinVerts ) {
				throw new FormatException( string.Format( "the skin's transforms have {0} vertices, the skin {1}", v, _nSkinVerts ) );
			}
		}

		Vec3 _Position( Gvb VB, int i ) {
			if( VB.Skinned ) {
				// (cut off toward 0, not rounded: the middle of the step)
				int n = _nSkinVertAt + i * 12;
				return new Vec3( (float)_Mid( _BE16( _A, n ) ) / 64, (float)_Mid( _BE16( _A, n + 2 ) ) / 64, (float)_Mid( _BE16( _A, n + 4 ) ) / 64 );
			}
			float f = 1f / (1 << VB.PosFrac);
			switch( VB.PosType ) {
			case _GX_S8: { int n = VB.Pos + i * 3; return new Vec3( (sbyte)_A[n] * f, (sbyte)_A[n + 1] * f, (sbyte)_A[n + 2] * f ); }
			case _GX_S16: { int n = VB.Pos + i * 6; return new Vec3( _BE16( _A, n ) * f, _BE16( _A, n + 2 ) * f, _BE16( _A, n + 4 ) * f ); }
			case _GX_F32: { int n = VB.Pos + i * 12; return new Vec3( _BEF32( _A, n ), _BEF32( _A, n + 4 ), _BEF32( _A, n + 8 ) ); }
			default: throw new FormatException( "vertex positions of GX type " + VB.PosType );
			}
		}

		//==============================================================================
		// Collision: as XbMesh._ReadCollision reads it
		//==============================================================================

		Dictionary<int, Xvb> _CollVBs = new Dictionary<int, Xvb>();

		void _Tree( int n ) {
			GcSwap S = _S;
			byte[] a = _A;
			S.U16( n + 2 ); S.U16( n + 6 ); S.U32( n + 8 ); S.U32s( n + 16, 13 );
			int nNodes = Bin.U16( a, n + 6 ), nNodeAt = (int)Bin.U32( a, n + 8 );
			for( int k = 0; k < nNodes; k++ ) {
				int m = nNodeAt + k * 16;
				S.U32s( m, 2 );
				S.U16( m + 14 );
				int nPackets = (int)Bin.U32( a, m ), nTriData = (int)Bin.U32( a, m + 4 ), nPacketCount = a[m + 12], nTris = Bin.U16( a, m + 14 );
				if( nPackets == 0 ) {
					continue;
				}
				S.U16s( nTriData, nTris * 3 );
				// (the indices with each packet's positions given vertices, then the normals as floats)
				byte[] aIdx = new byte[(nTris * 6 + 3) & ~3];
				Array.Copy( a, nTriData, aIdx, 0, nTris * 6 );
				for( int p = 0; p < nPacketCount; p++ ) {
					int q = nPackets + p * 8;
					S.U16s( q, 3 );
					int nStart = Bin.U16( a, q + 4 ), nVB = a[q + 6], nPacketTris = a[q + 7];
					if( nVB >= _Gvbs.Count || _Gvbs[nVB].Skinned || nStart + nPacketTris * 3 > nTris * 3 ) {
						throw new FormatException( "a collision packet past its node's triangles or the mesh's buffers" );
					}
					Xvb X;
					if( !_CollVBs.TryGetValue( nVB | a[n + 1] << 8, out X ) ) {
						_CollVBs[nVB | a[n + 1] << 8] = X = _NewVB( nVB, false, 1, 0 );
						X.Seg = a[n + 1];
						X.Coll = true;
					}
					for( int i = nStart; i < nStart + nPacketTris * 3; i++ ) {
						int v = _PosVertex( X, nVB, Bin.U16( a, nTriData + i * 2 ) );
						aIdx[i * 2] = (byte)v; aIdx[i * 2 + 1] = (byte)(v >> 8);
					}
					a[q + 6] = (byte)_Xvbs.IndexOf( X );
				}
				int nNormAt = nTriData + ((nTris * 6 + 3) & ~3);
				_Align( 4 );
				_Put( m + 4, _Here );
				_W.Bytes( aIdx );
				for( int i = 0; i < nTris * 3; i++ ) _W.F32( (float)_Mid( _BE16( a, nNormAt + i * 2 ) ) / 16384 );
			}
		}

		// A vertex with a position alone (nothing that is drawn has it: the normal up, white)...
		int _PosVertex( Xvb X, int nVB, int nPos ) {
			Key k = new Key { Vb = nVB, PosNorm = nPos };
			int v;
			if( !X.Map.TryGetValue( k, out v ) ) {
				if( nPos >= _Gvbs[nVB].PosCount ) {
					throw new FormatException( "a position past its buffer's last" );
				}
				X.Map[k] = v = X.Count++;
				Vec3 p = _Position( _Gvbs[nVB], nPos );
				_Use( nVB, nPos );
				X.Verts.F32( p.X ); X.Verts.F32( p.Y ); X.Verts.F32( p.Z );
				X.Verts.F32( 0 ); X.Verts.F32( 1 ); X.Verts.F32( 0 );
				X.Verts.U32( 0xffffffff );
				X.Verts.Zeros( 8 * X.STs );
			}
			return v;
		}

		// The positions used so far: pasm put a NO_DRAW material's vertices without collision in a buffer too, where nothing
		// uses them.  They go out as the Xbox's do, as vertices no triangle has...
		// (A mesh's buffers share one array of positions, each a stretch of it with its own fractional bits: which buffer used
		// each is kept by the array, and an unused one is taken for the buffer of the used ones before it...)
		Dictionary<int, SortedDictionary<int, int>> _Used = new Dictionary<int, SortedDictionary<int, int>>();
		void _Use( int nVB, int nPos ) {
			SortedDictionary<int, int> h;
			if( !_Used.TryGetValue( _Gvbs[nVB].Pos, out h ) ) _Used[_Gvbs[nVB].Pos] = h = new SortedDictionary<int, int>();
			h[nPos] = nVB;
		}
		void _Orphans() {
			foreach( var Array in Enumerable.Range( 0, _Gvbs.Count ).Where( i => !_Gvbs[i].Skinned ).GroupBy( i => _Gvbs[i].Pos ).ToList() ) {
				SortedDictionary<int, int> h;
				if( !_Used.TryGetValue( Array.Key, out h ) ) h = new SortedDictionary<int, int>();
				int nVB = h.Count > 0 ? h.First().Value : Array.First(), nCount = Array.Max( i => _Gvbs[i].PosCount );
				Dictionary<int, Xvb> Made = new Dictionary<int, Xvb>();
				List<KeyValuePair<int, int>> Left = new List<KeyValuePair<int, int>>();
				for( int p = 0; p < nCount; p++ ) {
					int v;
					if( h.TryGetValue( p, out v ) ) nVB = v; else Left.Add( new KeyValuePair<int, int>( p, nVB ) );
				}
				foreach( KeyValuePair<int, int> p in Left ) {
					Xvb X;
					if( !Made.TryGetValue( p.Value, out X ) ) Made[p.Value] = X = _NewVB( p.Value, false, 1, 0 );
					_PosVertex( X, p.Value, p.Key );
				}
			}
		}

		Xvb _NewVB( int nVB, bool bSkinned, int nSTs, int nLMs ) {
			// (FDX8VB_TYPE_*: N1C1T1, N1C1T2, N1W3C1T1, N1W3C1T2, N1C1T3)
			int nInfo = bSkinned ? (nSTs == 1 ? 2 : nSTs == 2 ? 3 : -1) : nSTs == 1 ? 0 : nSTs == 2 ? 1 : nSTs == 3 ? 7 : -1;
			if( nInfo < 0 ) {
				throw new FormatException( string.Format( "a {0}material with {1} sets of texture coordinates", bSkinned ? "skinned " : "", nSTs ) );
			}
			if( _Xvbs.Count == 255 ) {
				throw new FormatException( "more than 255 vertex buffers" );
			}
			Xvb X = new Xvb { Gvb = nVB, Info = nInfo, Skinned = bSkinned, STs = nSTs, LMs = nLMs };
			_Xvbs.Add( X );
			return X;
		}

		//==============================================================================
		// Materials
		//==============================================================================

		void _TexInst( uint n ) {
			if( n == 0 ) return;
			_S.U32s( (int)n, 6 );
			_S.U16( (int)n + 24 );
		}

		// Texture instances no register points to (the copy of an environment map, _EnvKind in Decompile.cs): pasm writes a
		// material's in one block, up to the next material's or the first of what it writes after them all (the registers and
		// motifs)...
		List<uint> _TexBlocks = new List<uint>();
		uint _nAfterTexInsts = uint.MaxValue;
		void _LooseTexInsts() {
			_TexBlocks.Sort();
			for( int i = 0; i < _TexBlocks.Count; i++ ) {
				uint nEnd = i + 1 < _TexBlocks.Count ? _TexBlocks[i + 1] : _nAfterTexInsts;
				if( nEnd == uint.MaxValue || nEnd <= _TexBlocks[i] || (nEnd - _TexBlocks[i]) % 28 != 0 ) continue;
				for( uint n = _TexBlocks[i]; n < nEnd; n += 28 ) _TexInst( n );
			}
		}
		void _After( uint n ) { if( n != 0 && n < _nAfterTexInsts ) _nAfterTexInsts = n; }

		void _Motif( uint n ) { _After( n ); if( n != 0 ) _S.U32s( (int)n, 5 ); }

		void _Material( int n ) {
			GcSwap S = _S;
			byte[] a = _A;
			S.U32s( n, 2 );
			S.U16( n + 10 );
			S.U32s( n + 12, 2 );
			S.U32( n + 28 );
			S.U16( n + 38 );
			S.U32s( n + 40, 8 );
			int nLightRegs = (int)Bin.U32( a, n ), nSurfRegs = (int)Bin.U32( a, n + 4 ), nShader = Bin.U16( a, n + 10 ), nPlatform = (int)Bin.U32( a, n + 16 );
			if( nShader >= Shaders.Surface.Length ) {
				throw new FormatException( "material surface shader " + nShader );
			}
			ShaderRegs.SurfReg Surf = Shaders.Surface[nShader];
			_After( (uint)nLightRegs );
			_After( (uint)nSurfRegs );
			for( int r = 0; r < Surf.RegisterCount; r++ ) {
				uint v = S.U32( nSurfRegs + r * 4 );
				switch( Surf.Regs[r] ) {
				case ShaderRegs.R.LAYER0: _TexInst( v ); if( v != 0 ) _TexBlocks.Add( v ); break;
				case ShaderRegs.R.LAYER1: case ShaderRegs.R.LAYER2: case ShaderRegs.R.LAYER3: case ShaderRegs.R.DETAILMAP: _TexInst( v ); break;
				case ShaderRegs.R.ENV_MOTIF: _Motif( v ); break;
				}
			}
			S.U32s( nLightRegs, 10 );
			for( int i = 0; i < 4; i++ ) _TexInst( Bin.U32( a, nLightRegs + i * 4 ) );
			for( int i = 5; i < 8; i++ ) _Motif( Bin.U32( a, nLightRegs + i * 4 ) );
			for( int m = nLightRegs + 40; S.U32( m ) != 0xffffffff; m += 12 ) {
				S.U32s( m + 4, 2 );
				_TexInst( Bin.U32( a, m ) );
			}

			// Its display lists as clusters...
			int nSTs = a[n + 22], nLMs = a[n + 23], nConts = S.At( nPlatform ), nContCount = S.U16( nPlatform + 4 );
			List<XbCluster> Clusters = new List<XbCluster>();
			for( int c = 0; c < nContCount; c++ ) {
				_Container( nConts + c * 24, nSTs, nLMs, Clusters );
			}
			// (the strips, the clusters, the FDX8MeshMaterial_t)
			uint[] anStrips = new uint[Clusters.Count];
			for( int c = 0; c < Clusters.Count; c++ ) {
				_Align( 4 );
				anStrips[c] = _Here;
				foreach( XbStrip s in Clusters[c].Strips ) {
					_W.U8( s.TriCount ); _W.U8( 0 ); _W.U16( s.Start ); _W.U16( s.Min ); _W.U16( s.Range );
				}
			}
			_Align( 4 );
			uint nClusterAt = _Here;
			for( int c = 0; c < Clusters.Count; c++ ) {
				XbCluster C = Clusters[c];
				_W.U16( C.StripCount ); _W.U8( C.Flags ); _W.U8( C.Seg );
				_W.U8( C.VB ); _W.U8( C.IB ); _W.U8( C.Part ); _W.U8( C.LOD );
				_W.U32( 0 );
				_W.U16( C.ListTriCount ); _W.U16( C.ListStart ); _W.U16( C.ListMin ); _W.U16( C.ListRange );
				_W.U32( C.StripCount > 0 ? anStrips[c] : 0 );
			}
			_Put( n + 16, _Here );
			_W.U32( nClusterAt );
			_W.U32( (uint)Clusters.Count );
		}

		List<List<ushort>> _IBs = new List<List<ushort>>();

		// A container's data that its clusters share...
		class Cont { public int VB, Flags, Part, LOD, STs, LMs; public uint Color; }

		// One display list container: its primitives read, its triangles shared out by segment (all to one but for a skinned one
		// no segment holds whole), and a cluster made of each...
		void _Container( int n, int nSTs, int nLMs, List<XbCluster> Clusters ) {
			byte[] a = _A;
			_S.U16s( n + 4, 3 );
			_S.U32s( n + 12, 2 );
			int nBone = a[n + 1], nListTris = Bin.U16( a, n + 6 ), nStrips = Bin.U16( a, n + 8 );
			int nBytes = (int)Bin.U32( a, n + 12 ), nAt = (int)Bin.U32( a, n + 16 );
			Cont D = new Cont { VB = a[n + 11], Flags = a[n], Part = a[n + 3], LOD = a[n + 2], STs = nSTs, LMs = nLMs };
			D.Color = ((uint)a[n + 23] << 24) | ((uint)a[n + 20] << 16) | ((uint)a[n + 21] << 8) | a[n + 22];
			if( D.VB >= _Gvbs.Count ) {
				throw new FormatException( "a display list of vertex buffer " + D.VB );
			}
			Gvb VB = _Gvbs[D.VB];
			bool bStreaming = (D.Flags & _DL_STREAMING) != 0;
			List<Prim> Prims = _ReadList( bStreaming ? _aList : _A, (bStreaming ? _nListBase : 0) + nAt, nBytes, VB, D.Flags, nSTs + nLMs );
			int nHasTris = Prims.Where( p => !p.Strip ).Sum( p => p.Corners.Count / 3 ), nHasStrips = Prims.Count( p => p.Strip );
			if( nHasTris != nListTris || nHasStrips != nStrips ) {
				throw new FormatException( string.Format( "a display list of {0} strips and {1} list triangles, its container says {2} and {3}", nHasStrips, nHasTris, nStrips, nListTris ) );
			}

			int nSeg = VB.Skinned ? _SkinSeg( Prims.SelectMany( p => p.Corners ) ) : _RigidSeg( nBone );
			if( nSeg >= 0 ) {
				_Cluster( Prims, nSeg, D, Clusters );
				return;
			}
			// (a primitive a segment holds whole stays as it is; another's triangles become a list)
			SortedDictionary<int, List<Prim>> BySeg = new SortedDictionary<int, List<Prim>>();
			Action<int, Prim> Add = ( s, p ) => {
				List<Prim> L;
				if( !BySeg.TryGetValue( s, out L ) ) BySeg[s] = L = new List<Prim>();
				L.Add( p );
			};
			foreach( Prim p in Prims ) {
				nSeg = p.Strip ? _SkinSeg( p.Corners ) : -1;
				if( nSeg >= 0 ) {
					Add( nSeg, p );
					continue;
				}
				foreach( Corner[] t in _Triangles( p ) ) {
					nSeg = _SkinSeg( t );
					if( nSeg < 0 ) {
						throw new FormatException( "a skinned triangle whose bones are in no one segment" );
					}
					Prim q = new Prim();
					q.Corners.AddRange( t );
					Add( nSeg, q );
				}
			}
			foreach( KeyValuePair<int, List<Prim>> p in BySeg ) _Cluster( p.Value, p.Key, D, Clusters );
		}

		static IEnumerable<Corner[]> _Triangles( Prim p ) {
			int nStep = p.Strip ? 1 : 3;
			for( int i = 0; i + 2 < p.Corners.Count; i += nStep ) {
				int nFlip = p.Strip ? i & 1 : 0;
				yield return new[] { p.Corners[i + nFlip], p.Corners[i + 1 - nFlip], p.Corners[i + 2] };
			}
		}

		List<Prim> _ReadList( byte[] d, int nAt, int nBytes, Gvb VB, int nFlags, int nSTs ) {
			List<Prim> Prims = new List<Prim>();
			int nEnd = nAt + nBytes;
			if( nAt < 0 || nEnd > d.Length ) {
				throw new FormatException( "a display list outside its file" );
			}
			bool bTangents = (nFlags & _DL_BUMP) != 0 && (nFlags & _DL_STREAMING) != 0, bColour = (nFlags & _DL_CONSTANT_COLOR) == 0;
			int nPosBytes = VB.PosIdxType == _GX_INDEX8 ? 1 : 2, nColourBytes = VB.ColorIdxType == _GX_INDEX8 ? 1 : 2;
			int nVert = nPosBytes + 2 + (bTangents ? 4 : 0) + (bColour ? nColourBytes : 0) + nSTs * 2;
			while( nAt < nEnd && d[nAt] != 0 ) {
				int nCommand = d[nAt] & 0xf8, nCount = nAt + 3 <= nEnd ? (ushort)_BE16( d, nAt + 1 ) : 0;
				if( (nCommand != 0x98 && nCommand != 0x90) || nAt + 3 + nCount * nVert > nEnd ) {
					throw new FormatException( string.Format( "display list command 0x{0:x2} of {1} vertices", d[nAt], nCount ) );
				}
				nAt += 3;
				Prim p = new Prim { Strip = nCommand == 0x98 };
				for( int i = 0; i < nCount; i++ ) {
					Corner c = new Corner();
					c.Pos = nPosBytes == 1 ? d[nAt] : (ushort)_BE16( d, nAt );
					nAt += nPosBytes;
					c.Norm = (ushort)_BE16( d, nAt );
					nAt += bTangents ? 6 : 2;
					if( bColour ) {
						c.Color = nColourBytes == 1 ? d[nAt] : (ushort)_BE16( d, nAt );
						nAt += nColourBytes;
						if( c.Color >= VB.ColorCount ) throw new FormatException( "a colour past its buffer's last" );
					}
					for( int t = 0; t < nSTs; t++, nAt += 2 ) {
						if( t < 4 ) c.ST[t] = (ushort)_BE16( d, nAt );
					}
					if( c.Pos >= (VB.Skinned ? _nSkinVerts : VB.PosCount) ) throw new FormatException( "a position past its buffer's last" );
					p.Corners.Add( c );
				}
				Prims.Add( p );
			}
			return Prims;
		}

		// The segment a rigid container is of: the first with one bone and that one; a mesh without bones has one segment...
		int _RigidSeg( int nBone ) {
			int nSegs = _A[63], nSegAt = (int)Bin.U32( _A, 104 );
			for( int s = 0; s < nSegs; s++ ) {
				if( _A[nSegAt + s * 24 + 16] <= 1 && _A[nSegAt + s * 24 + 17] == nBone ) return s;
			}
			if( nSegs == 1 ) return 0;
			throw new FormatException( "a display list of bone " + nBone + ", which has no segment" );
		}

		// The first skinned segment with every bone of these corners, -1 if none has...
		int _SkinSeg( IEnumerable<Corner> Corners ) {
			HashSet<int> Bones = new HashSet<int>();
			foreach( Corner c in Corners ) {
				for( int k = 0; k < 4; k++ ) if( _anSkinBones[c.Pos * 4 + k] != 255 ) Bones.Add( _anSkinBones[c.Pos * 4 + k] );
			}
			int nSegs = _A[63], nSegAt = (int)Bin.U32( _A, 104 );
			for( int s = 0; s < nSegs; s++ ) {
				int n = nSegAt + s * 24, nCount = _A[n + 16];
				if( nCount > 1 && Bones.All( b => Enumerable.Range( 0, nCount ).Any( j => _A[n + 17 + j] == b ) ) ) return s;
			}
			return -1;
		}

		void _Cluster( List<Prim> Prims, int nSeg, Cont D, List<XbCluster> Clusters ) {
			bool bSkinned = _Gvbs[D.VB].Skinned;
			int nSets = Math.Max( 1, D.STs ), nCorners = Prims.Sum( p => p.Corners.Count );
			if( nCorners > _MAX_VERTS ) {
				throw new FormatException( "a display list of " + nCorners + " vertices" );
			}
			// (the last one made of this buffer in this format, with room for all of it)
			Xvb X = _Xvbs.LastOrDefault( x => !x.Coll && x.Gvb == D.VB && x.Seg == nSeg && x.STs == nSets && x.LMs == D.LMs );
			if( X == null || X.Count + nCorners > _MAX_VERTS ) {
				X = _NewVB( D.VB, bSkinned, nSets, D.LMs );
				X.Seg = nSeg;
			}
			// (an index buffer with room: the lists first, then each strip, in runs of at most 254 triangles, an even number so
			// that each starts the way round the strip does)
			int nNeed = nCorners + Prims.Sum( p => p.Strip ? p.Corners.Count / 254 * 2 + 2 : 0 );
			List<ushort> IB = _IBs.LastOrDefault();
			if( IB == null || IB.Count + nNeed > _MAX_VERTS ) _IBs.Add( IB = new List<ushort>() );
			if( _IBs.Count > 255 ) {
				throw new FormatException( "more than 255 index buffers" );
			}
			XbCluster C = new XbCluster { Seg = nSeg, VB = _Xvbs.IndexOf( X ), IB = _IBs.Count - 1, Part = D.Part, LOD = D.LOD, Flags = (D.Flags & 8) != 0 ? 1 : 0 };
			Func<IEnumerable<Corner>, int[]> Write = L => {
				int nMin = int.MaxValue, nMax = 0;
				foreach( Corner c in L ) {
					int v = _Vertex( X, D, nSeg, c );
					IB.Add( (ushort)v );
					nMin = Math.Min( nMin, v );
					nMax = Math.Max( nMax, v );
				}
				return new[] { nMin, nMax - nMin + 1 };
			};
			List<Corner> List = Prims.Where( p => !p.Strip ).SelectMany( p => p.Corners ).ToList();
			C.ListStart = IB.Count;
			C.ListTriCount = List.Count / 3;
			if( List.Count > 0 ) {
				int[] an = Write( List );
				C.ListMin = an[0]; C.ListRange = an[1];
			}
			foreach( Prim p in Prims.Where( p => p.Strip ) ) {
				for( int i = 0; i + 2 < p.Corners.Count; i += 254 ) {
					int nTris = Math.Min( 254, p.Corners.Count - 2 - i );
					XbStrip s = new XbStrip { TriCount = nTris, Start = IB.Count };
					int[] an = Write( p.Corners.Skip( i ).Take( nTris + 2 ) );
					s.Min = an[0]; s.Range = an[1];
					C.Strips.Add( s );
				}
			}
			C.StripCount = C.Strips.Count;
			Clusters.Add( C );
		}

		int _Vertex( Xvb X, Cont D, int nSeg, Corner c ) {
			Gvb VB = _Gvbs[D.VB];
			uint nARGB = D.Color;
			if( c.Color >= 0 ) {
				int m = VB.Color + c.Color * 4;
				nARGB = ((uint)_A[m + 3] << 24) | ((uint)_A[m] << 16) | ((uint)_A[m + 1] << 8) | _A[m + 2];
			}
			Key k = new Key { Vb = D.VB, Seg = VB.Skinned ? nSeg : 0, Color = nARGB, PosNorm = ((long)c.Pos << 32) | (uint)c.Norm, ST01 = ((long)c.ST[0] << 32) | (uint)c.ST[1], ST23 = ((long)c.ST[2] << 32) | (uint)c.ST[3] };
			int v;
			if( X.Map.TryGetValue( k, out v ) ) {
				return v;
			}
			X.Map[k] = v = X.Count++;
			Vec3 p = _Position( VB, c.Pos ), q;
			if( VB.Skinned ) {
				int m = _nSkinVertAt + c.Pos * 12;
				q = _Unit( _Mid( _BE16( _A, m + 6 ) ), _Mid( _BE16( _A, m + 8 ) ), _Mid( _BE16( _A, m + 10 ) ) );
			} else {
				_Use( D.VB, c.Pos );
				if( (VB.Flags & _VB_NBT) != 0 && VB.NBT != 0 ) {
					int m = VB.NBT + c.Norm * 9;
					q = _Unit( _Mid( (sbyte)_A[m] ), _Mid( (sbyte)_A[m + 1] ), _Mid( (sbyte)_A[m + 2] ) );
				} else {
					q = _Sphere( c.Norm );
				}
			}
			BinWriter W = X.Verts;
			W.F32( p.X ); W.F32( p.Y ); W.F32( p.Z );
			if( VB.Skinned ) {
				// (the first three of the segment's bones; the fourth is what is left)
				int nSegAt = (int)Bin.U32( _A, 104 ) + nSeg * 24;
				for( int w = 0; w < 3; w++ ) {
					float f = 0;
					for( int j = 0; j < 4; j++ ) {
						if( w < _A[nSegAt + 16] && _anSkinBones[c.Pos * 4 + j] == _A[nSegAt + 17 + w] ) f = _afSkinWeights[c.Pos * 4 + j];
					}
					W.F32( f );
				}
			}
			W.F32( q.X ); W.F32( q.Y ); W.F32( q.Z );
			W.U32( nARGB );
			for( int t = 0; t < X.STs; t++ ) _ST( W, VB, t < D.STs ? c.ST[t] : -1 );
			for( int t = 0; t < D.LMs; t++ ) _ST( X.LMVerts, VB, c.ST[D.STs + t] );
			return v;
		}

		void _ST( BinWriter W, Gvb VB, int i ) {
			int n = VB.ST + i * 4;
			if( n + 4 > _A.Length ) {
				throw new FormatException( "a texture coordinate outside the file" );
			}
			W.F32( i < 0 ? 0 : _BE16( _A, n ) / 256f );
			W.F32( i < 0 ? 0 : _BE16( _A, n + 2 ) / 256f );
		}

		// The buffers and the FDX8Mesh_t, in place of the FGCMesh_t...
		void _WriteBuffers() {
			uint[] anVerts = new uint[_Xvbs.Count], anLMs = new uint[_Xvbs.Count], anIBs = new uint[_IBs.Count];
			for( int i = 0; i < _Xvbs.Count; i++ ) {
				_Align( 16 );
				anVerts[i] = _Here;
				_W.Bytes( _Xvbs[i].Verts.ToArray() );
				if( _Xvbs[i].LMs > 0 ) {
					_Align( 16 );
					anLMs[i] = _Here;
					_W.Bytes( _Xvbs[i].LMVerts.ToArray() );
				}
			}
			for( int i = 0; i < _IBs.Count; i++ ) {
				_Align( 4 );
				anIBs[i] = _Here;
				foreach( ushort v in _IBs[i] ) _W.U16( v );
			}
			_Align( 4 );
			uint nVBAt = _Here;
			for( int i = 0; i < _Xvbs.Count; i++ ) {
				Xvb X = _Xvbs[i];
				_W.F32( _Gvbs[X.Gvb].PosType == _GX_F32 ? 0 : 1f / (1 << _Gvbs[X.Gvb].PosFrac) ); _W.U32( (uint)(X.Gvb | X.Seg << 8) );
				_W.U32( (uint)X.Count );
				_W.U16( X.Count > 0 ? X.Verts.Pos / X.Count : 0 ); _W.U16( X.LMs );
				_W.U32( anLMs[i] );
				_W.U32( 0 );
				_W.U8( X.Info ); _W.Zeros( 19 );
				_W.U32( anVerts[i] );
			}
			uint nCountAt = _Here;
			foreach( List<ushort> IB in _IBs ) _W.U16( IB.Count );
			_Align( 4 );
			uint nIBAt = _Here;
			foreach( uint v in anIBs ) _W.U32( v );
			_Put( 132, _Here );
			_W.U16( 0 ); _W.U8( _Xvbs.Count ); _W.U8( _IBs.Count );
			_W.Zeros( 24 );
			_W.U32( nVBAt );
			_W.U32( 0 );
			_W.U32( nCountAt );
			_W.U32( nIBAt );
		}
	}
}
