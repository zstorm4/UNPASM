//////////////////////////////////////////////////////////////////////////////////////
// XbMesh.cs - a compiled Xbox mesh (.ape in the master file), read whole.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// The file is an FMesh_t (fmesh.h) with every pointer stored as an offset from the start
// of the file (0 = none), as Lib/Fang2/dx/fdx8load.cpp fixes them up: segments, bones,
// lights, the skeleton index array, materials (each with its shader registers and an
// FDX8MeshMaterial_t of clusters), the collision trees, texture layer IDs, and the
// FDX8Mesh_t, whose vertex buffers, lightmap UV streams and index buffers follow.
//
// Layouts (32-bit, as the Xbox and the 3DS build both lay them out):
//   FMesh_t 136, FMeshSeg_t 24, FMeshBone_t 320 (CFMtx43A are 64), FMeshLight_t 156,
//   FMeshMaterial_t 72, FMeshTexLayerID_t 24, FDX8Mesh_t 44, FDX8MeshCluster_t 24,
//   FDX8MeshStrip_t 8, FDX8VB_t 48, FShTexInst_t 28 (its name offset at +24).
// Up to the master header's .ape compiler version 0x42 (Mst.APE_VERSION_REVIEW) FMeshMaterial_t is 68 bytes: no
// nDrawKey, and nCompressedRadius is unset padding.  FDX8MeshCluster_t is 20 bytes there: no pPushBuffer, and where
// nFlags is now it has the material's index.  Everything else is the same.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 Claude      Created.
// 12/17/26 Claude      A collision triangle's leaf, packet and place (the order of the art's triangles: StripOrder.Refine).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;

namespace Unpasm {

	struct Vec3 {
		public float X, Y, Z;
		public Vec3( float x, float y, float z ) { X = x; Y = y; Z = z; }
		public static Vec3 Read( byte[] a, int n ) { return new Vec3( Bin.F32( a, n ), Bin.F32( a, n + 4 ), Bin.F32( a, n + 8 ) ); }
		public override string ToString() { return string.Format( "({0:G5}, {1:G5}, {2:G5})", X, Y, Z ); }
	}

	// A row-vector 4x3 matrix (right, up, front, position), as CFMtx43 / CFMtx43A...
	struct Mtx43 {
		public Vec3 Right, Up, Front, Pos;
		public static Mtx43 Read( byte[] a, int n, int nRowBytes ) {
			Mtx43 m;
			m.Right = Vec3.Read( a, n );
			m.Up = Vec3.Read( a, n + nRowBytes );
			m.Front = Vec3.Read( a, n + nRowBytes * 2 );
			m.Pos = Vec3.Read( a, n + nRowBytes * 3 );
			return m;
		}
	}

	struct Sphere {
		public float Radius;
		public Vec3 Pos;
		public static Sphere Read( byte[] a, int n ) { Sphere s; s.Radius = Bin.F32( a, n ); s.Pos = Vec3.Read( a, n + 4 ); return s; }
	}

	struct ColorRGBA {
		public float R, G, B, A;
		public uint Motif;
		public static ColorRGBA ReadMotif( byte[] a, int n ) {
			ColorRGBA c;
			c.R = Bin.F32( a, n ); c.G = Bin.F32( a, n + 4 ); c.B = Bin.F32( a, n + 8 ); c.A = Bin.F32( a, n + 12 );
			c.Motif = Bin.U32( a, n + 16 );
			return c;
		}
		public override string ToString() { return string.Format( "({0:F3} {1:F3} {2:F3} {3:F3} m{4})", R, G, B, A, Motif ); }
	}

	class XbBone {
		public string Name;
		public Mtx43 BoneToModel, ModelToBone, ParentToBone, BoneToParent;
		public Sphere SegmentedSphere;
		public int Parent, ChildCount, ChildStart, Flags, PartID;
		public List<int> Children = new List<int>();
	}

	class XbSeg {
		public Sphere Sphere;
		public int BoneMtxCount;
		public int[] BoneMtxIndex = new int[4];
	}

	class XbLight {
		public string Name, PerPixelTex, CoronaTex;
		public uint Flags;
		public int LightID, Type, ParentBone;
		public float Intensity, SpotInner, SpotOuter, CoronaScale;
		public ColorRGBA Motif;
		public Sphere Influence;
		public Mtx43 Orientation;
	}

	class XbTexRef {
		public string Name;
		public int LayerID;			// 255 = none
		public uint InstFlags;
		public float MipmapBias;
		public uint Offset;		// (where its FShTexInst_t is: mtlst)...
		public override string ToString() { return Name + (LayerID != 255 ? "#" + LayerID : ""); }
	}

	class XbLightMap {
		public XbTexRef Tex;
		public uint STIndex, MotifValue;
	}

	class XbStrip { public int TriCount, Start, Min, Range; }

	class XbCluster {
		public int StripCount, Flags, Seg, VB, IB, Part, LOD;
		public int ListTriCount, ListStart, ListMin, ListRange;
		public List<XbStrip> Strips = new List<XbStrip>();
		public uint PushBuffer;
	}

	class XbMaterial {
		public int LightShader, SpecShader, SurfaceShader;
		public uint PartIDMask, DrawKey, DLHashKey;
		public int LODMask, DepthBias, BaseSTSets, LightMapSTSets, AffectBone, CompressedRadius, MtlFlags;
		public int[] TexLayerIDIndex = new int[4];
		public float AffectAngle;
		public int[] AffectNormal = new int[3];
		public Vec3 Tint, AveragePos;

		// Surface registers, by type...
		public XbTexRef[] Layers = new XbTexRef[4];
		public int[] TC = { -1, -1, -1, -1 };
		public XbTexRef DetailMap;
		public float DetailTile;
		public bool HasEnvMotif;
		public ColorRGBA EnvMotif;

		// Light registers...
		public XbTexRef ZMask, EMask, SMask, BumpMap;
		public float BumpTile, SpecExp;
		public bool HasDMotif, HasEMotif, HasSMotif;
		public ColorRGBA DMotif, EMotif, SMotif;
		public uint LMCount;
		public List<XbLightMap> LightMaps = new List<XbLightMap>();

		public List<XbCluster> Clusters = new List<XbCluster>();
		public uint FirstAfterTexInsts;		// (the lowest register / motif address it points to, which pasm writes after every texture instance: mtlst)...
	}

	class XbTexLayerID {
		public int ID, Flags, FlipPageCount, FramesPerFlip;
		public uint FlipPalette;
		public float ScrollS, ScrollT, RotationPerSec;
		public int RotAnchorU, RotAnchorV;
		public List<string> FlipNames = new List<string>();
	}

	// One collision triangle (FkDOP_TriPacket_t's settings; its corners index the VB)...
	class XbCollTri {
		public int Tree, Seg, VB;
		public int Node, Packet, Order;	// (its leaf and packet, and its place among the mesh's collision triangles as stored)
		public int[] Idx = new int[3];
		public int Mask, Type;		// nCollMask; nCollType = (surface type << 3) + react type
		public Vec3 Normal;
	}

	class XbCollTree {
		public int Flags, Seg, MasterMask, FracBits, NodeCount, LeafCount, TriCount;
		public int Offset;		// (of its FkDOP_Tree_t: kDOP types at +5/+14, root vert count +15, bounding sphere +20, capsule +36)
	}

	class XbVB {
		public int VtxCount, BytesPerVertex, LMTCCount, InfoIndex;
		public uint Offset, LMOffset, BasisOffset;
		public uint Group;		// (GcMesh.cs: the GameCube buffer its vertices are from with the segment they are in, whose bone's space they are in, and the step its positions are rounded to)
		public float PosStep;
		public int BasisZeros;		// (vertices whose basis vectors are all zero: SecondCompile.cs)
		// The vertex format (FDX8VB_InfoTable[nInfoIndex])...
		public int OffsetPos, OffsetWeight = -1, OffsetNorm = -1, OffsetColor = -1, OffsetTC = -1, WeightCount, TCCount;
	}

	class XbMesh {
		public byte[] Data;
		public string Name;
		public Sphere BoundSphere;
		public Vec3 BoxMin, BoxMax;
		public int Flags, MeshCollMask, UsedBoneCount, RootBone, LODCount, ShadowLODBias, CollTreeCount;
		public float[] LODDistance = new float[8];
		public List<XbSeg> Segs = new List<XbSeg>();
		public List<XbBone> Bones = new List<XbBone>();
		public List<XbLight> Lights = new List<XbLight>();
		public List<XbMaterial> Materials = new List<XbMaterial>();
		public List<XbTexLayerID> TexLayerIDs = new List<XbTexLayerID>();
		public List<XbVB> VBs = new List<XbVB>();
		public List<ushort[]> IBs = new List<ushort[]>();
		public int DX8Flags;
		public uint DisposableOffset;
		public List<XbCollTree> CollTrees = new List<XbCollTree>();
		public List<XbCollTri> CollTris = new List<XbCollTri>();

		// Per FDX8VB_TYPE_*: bytes, weights, normal, color, TC count (offsets follow from the struct definitions)...
		static readonly int[,] _aVBTypes = {
			//  bytes  pos  weight norm color tc  wcount tccount
			{ 36, 0, -1, 12, 24, 28, 0, 1 },		// N1C1T1
			{ 44, 0, -1, 12, 24, 28, 0, 2 },		// N1C1T2
			{ 48, 0, 12, 24, 36, 40, 3, 1 },		// N1W3C1T1
			{ 56, 0, 12, 24, 36, 40, 3, 2 },		// N1W3C1T2
			{ 40, 0, -1, -1, 16, 24, 0, 2 },		// TL_C2T2 (post-transform; not a mesh format)
			{ 16, 0, -1, -1, 12, -1, 0, 0 },		// C1
			{ 24, 0, -1, -1, 12, 16, 0, 1 },		// C1T1
			{ 52, 0, -1, 12, 24, 28, 0, 3 },		// N1C1T3
		};

		// Every piece read, as (what, offset, bytes): `sections` compares them between two files...
		public List<Tuple<string, uint, int>> Sections = new List<Tuple<string, uint, int>>();

		// (a piece only named for secdump, never needed to read the mesh: named where it fits, else left out, never an error)...
		void _Name( uint nOffset, int nBytes, string sWhat ) {
			if( nOffset != 0 && nBytes > 0 && nOffset + nBytes <= Data.Length ) Sections.Add( Tuple.Create( sWhat, nOffset, nBytes ) );
		}

		void _Check( uint nOffset, int nBytes, string sWhat ) {
			if( nOffset == 0 || nOffset + nBytes > Data.Length ) {
				throw new FormatException( string.Format( "{0} at 0x{1:x} (+{2}) is outside the file ({3} bytes)", sWhat, nOffset, nBytes, Data.Length ) );
			}
			Sections.Add( Tuple.Create( sWhat, nOffset, nBytes ) );
		}

		// The texture instance at an address (one no register points to: pasm's legacy environment copy)...
		public XbTexRef TexRefAt( uint nOffset ) {
			return nOffset + 28 <= Data.Length ? _TexRef( nOffset ) : null;
		}

		XbTexRef _TexRef( uint nOffset ) {
			if( nOffset == 0 ) {
				return null;
			}
			_Check( nOffset, 28, "texture instance" );
			XbTexRef Ref = new XbTexRef();
			Ref.Offset = nOffset;
			int n = (int)nOffset;
			Ref.InstFlags = Bin.U32( Data, n + 16 );
			Ref.MipmapBias = Bin.F32( Data, n + 20 );
			int nNameOffset = Bin.U16( Data, n + 24 );
			Ref.LayerID = Data[n + 26];
			Ref.Name = nNameOffset != 0 && nNameOffset < Data.Length ? Bin.Str( Data, nNameOffset, 64 ) : "";
			return Ref;
		}

		// An FLightInit_t (156 bytes)...
		public static XbLight ReadLight( byte[] a, int n ) {
			XbLight Light = new XbLight();
			Light.Name = Bin.Str( a, n, 16 );
			Light.PerPixelTex = Bin.Str( a, n + 16, 16 );
			Light.CoronaTex = Bin.Str( a, n + 32, 16 );
			Light.Flags = Bin.U32( a, n + 48 );
			Light.LightID = Bin.U16( a, n + 52 );
			Light.Type = a[n + 54];
			Light.ParentBone = (sbyte)a[n + 55];
			Light.Intensity = Bin.F32( a, n + 56 );
			Light.Motif = ColorRGBA.ReadMotif( a, n + 60 );
			Light.Influence = Sphere.Read( a, n + 80 );
			Light.Orientation = Mtx43.Read( a, n + 96, 12 );
			Light.SpotInner = Bin.F32( a, n + 144 );
			Light.SpotOuter = Bin.F32( a, n + 148 );
			Light.CoronaScale = Bin.F32( a, n + 152 );
			return Light;
		}

		// nApeVersion: the .ape compiler version in the header of the master the mesh is from (Mst.ApeVersion)...
		public static XbMesh Read( byte[] aData, uint nApeVersion ) {
			XbMesh Mesh = new XbMesh();
			Mesh._bOldLayout = nApeVersion <= Mst.APE_VERSION_REVIEW;
			Mesh._Read( aData );
			return Mesh;
		}

		public static XbMesh Read( Mst Master, MstEntry Entry ) {
			XbMesh Mesh = Read( Master.Read( Entry ), Master.ApeVersion );
			Mesh.GameCube = Master.IsGameCube;
			Mesh.EntryName = Entry.Base;
			return Mesh;
		}

		public string EntryName;	// (the master entry's; the name in the mesh itself can be empty)
		public bool GameCube;	// from a GameCube master (GcMesh.cs): another stripper's strips, and buffers of unpasm's making
		// The number that tells one compiled buffer from another: a GameCube one's vertices are in several here, its collision's
		// in one of their own...
		public int BufferOf( int nVB ) { return GameCube ? (int)VBs[nVB].Group : nVB; }

		bool _bOldLayout;		// 68-byte materials, 20-byte clusters

		// Did pasm make lightmap UVs for this mesh?  Its entry's APE_ENTRY_FLAGS_LIGHTMAPUV, or in a file version without entry
		// flags the UVs themselves (every mesh of the masters that have the flag has it exactly when it has them)...
		public bool MadeLightmapUVs( Mst Master, MstEntry Entry ) {
			return Master.HasEntryFlags ? (Entry.Flags & 0x2) != 0 : VBs.Exists( v => v.LMOffset != 0 );
		}

		void _Read( byte[] a ) {
			Data = a;
			Name = Bin.Str( a, 0, 16 );
			BoundSphere = Sphere.Read( a, 16 );
			BoxMin = Vec3.Read( a, 32 );
			BoxMax = Vec3.Read( a, 44 );
			Flags = Bin.U16( a, 56 );
			MeshCollMask = Bin.U16( a, 58 );
			UsedBoneCount = a[60];
			RootBone = a[61];
			int nBoneCount = a[62], nSegCount = a[63], nTexLayerIDCount = a[64], nLightCount = a[67], nMaterialCount = a[68];
			CollTreeCount = a[69];
			LODCount = a[70];
			ShadowLODBias = a[71];
			for( int i = 0; i < 8; i++ ) {
				LODDistance[i] = Bin.F32( a, 72 + i * 4 );
			}
			uint nSegs = Bin.U32( a, 104 ), nBones = Bin.U32( a, 108 ), nLights = Bin.U32( a, 112 ), nSkel = Bin.U32( a, 116 );
			uint nMtls = Bin.U32( a, 120 ), nTexLayerIDs = Bin.U32( a, 128 ), nMeshIS = Bin.U32( a, 132 );

			for( int i = 0; i < nSegCount; i++ ) {
				int n = (int)nSegs + i * 24;
				_Check( (uint)n, 24, "segment" );
				XbSeg Seg = new XbSeg();
				Seg.Sphere = Sphere.Read( a, n );
				Seg.BoneMtxCount = a[n + 16];
				for( int j = 0; j < 4; j++ ) {
					Seg.BoneMtxIndex[j] = a[n + 17 + j];
				}
				Segs.Add( Seg );
			}

			for( int i = 0; i < nBoneCount; i++ ) {
				int n = (int)nBones + i * 320;
				_Check( (uint)n, 320, "bone" );
				XbBone Bone = new XbBone();
				Bone.Name = Bin.Str( a, n, 32 );
				Bone.BoneToModel = Mtx43.Read( a, n + 32, 16 );
				Bone.ModelToBone = Mtx43.Read( a, n + 96, 16 );
				Bone.ParentToBone = Mtx43.Read( a, n + 160, 16 );
				Bone.BoneToParent = Mtx43.Read( a, n + 224, 16 );
				Bone.SegmentedSphere = Sphere.Read( a, n + 288 );
				Bone.Parent = a[n + 304];
				Bone.ChildCount = a[n + 305];
				Bone.ChildStart = a[n + 306];
				Bone.Flags = a[n + 307];
				Bone.PartID = a[n + 308];
				if( Bone.Parent == 255 ) {
					Bone.Parent = -1;
				}
				for( int c = 0; c < Bone.ChildCount && nSkel != 0; c++ ) {
					Bone.Children.Add( a[nSkel + Bone.ChildStart + c] );
				}
				Bones.Add( Bone );
			}

			for( int i = 0; i < nLightCount; i++ ) {
				int n = (int)nLights + i * 156;
				_Check( (uint)n, 156, "light" );
				Lights.Add( ReadLight( a, n ) );
			}

			for( int i = 0; i < nTexLayerIDCount; i++ ) {
				int n = (int)nTexLayerIDs + i * 24;
				_Check( (uint)n, 24, "texture layer ID" );
				XbTexLayerID ID = new XbTexLayerID();
				ID.ID = a[n];
				ID.Flags = a[n + 1];
				ID.FlipPageCount = a[n + 2];
				ID.FramesPerFlip = a[n + 3];
				ID.FlipPalette = Bin.U32( a, n + 4 );
				ID.ScrollS = Bin.F32( a, n + 8 );
				ID.ScrollT = Bin.F32( a, n + 12 );
				ID.RotationPerSec = Bin.F32( a, n + 16 );
				ID.RotAnchorU = a[n + 20];
				ID.RotAnchorV = a[n + 21];
				// The flip palette: an array of CFTexInst pointers, each hiding a texture name offset...
				for( int p = 0; p < ID.FlipPageCount && ID.FlipPalette != 0; p++ ) {
					uint nName = Bin.U32( a, (int)ID.FlipPalette + p * 4 );
					ID.FlipNames.Add( nName != 0 && nName < a.Length ? Bin.Str( a, (int)nName, 64 ) : "" );
				}
				TexLayerIDs.Add( ID );
			}

			// The FDX8Mesh_t...
			_Check( nMeshIS, 44, "FDX8Mesh_t" );
			int nIS = (int)nMeshIS;
			DX8Flags = Bin.U16( a, nIS );
			int nVBCount = a[nIS + 2], nIBCount = a[nIS + 3];
			DisposableOffset = Bin.U32( a, nIS + 4 );
			uint nVBs = Bin.U32( a, nIS + 28 ), nIndicesCount = Bin.U32( a, nIS + 36 ), nIBs = Bin.U32( a, nIS + 40 );
			for( int i = 0; i < nVBCount; i++ ) {
				int n = (int)nVBs + i * 48;
				_Check( (uint)n, 48, "vertex buffer" );
				XbVB VB = new XbVB();
				VB.VtxCount = (int)Bin.U32( a, n + 8 );
				VB.BytesPerVertex = Bin.U16( a, n + 12 );
				VB.LMTCCount = Bin.U16( a, n + 14 );
				VB.LMOffset = Bin.U32( a, n + 16 );
				VB.BasisOffset = Bin.U32( a, n + 20 );
				VB.PosStep = Bin.F32( a, n );
				VB.Group = Bin.U32( a, n + 4 );
				VB.InfoIndex = (sbyte)a[n + 24];
				VB.Offset = Bin.U32( a, n + 44 );
				if( VB.InfoIndex < 0 || VB.InfoIndex >= _aVBTypes.GetLength( 0 ) ) {
					throw new FormatException( "vertex buffer " + i + " has format " + VB.InfoIndex );
				}
				if( _aVBTypes[VB.InfoIndex, 0] != VB.BytesPerVertex ) {
					throw new FormatException( string.Format( "vertex buffer {0}: format {1} is {2} bytes a vertex, the buffer says {3}", i, VB.InfoIndex, _aVBTypes[VB.InfoIndex, 0], VB.BytesPerVertex ) );
				}
				VB.OffsetPos = _aVBTypes[VB.InfoIndex, 1];
				VB.OffsetWeight = _aVBTypes[VB.InfoIndex, 2];
				VB.OffsetNorm = _aVBTypes[VB.InfoIndex, 3];
				VB.OffsetColor = _aVBTypes[VB.InfoIndex, 4];
				VB.OffsetTC = _aVBTypes[VB.InfoIndex, 5];
				VB.WeightCount = _aVBTypes[VB.InfoIndex, 6];
				VB.TCCount = _aVBTypes[VB.InfoIndex, 7];
				_Check( VB.Offset, VB.VtxCount * VB.BytesPerVertex, "vertices" );
				if( VB.LMOffset != 0 ) {
					_Check( VB.LMOffset, VB.VtxCount * VB.LMTCCount * 8, "lightmap UVs" );
				}
				// (the bump-mapped VB's tangent and binormal a vertex, FDX8BasisVectors_t: fdx8load.cpp)...
				if( VB.BasisOffset != 0 ) {
					_Name( VB.BasisOffset, VB.VtxCount * 24, "basis vectors" );
					for( int j = 0; j < VB.VtxCount && VB.BasisOffset + (j + 1) * 24 <= a.Length; j++ ) {
						int k = 0;
						while( k < 24 && a[VB.BasisOffset + j * 24 + k] == 0 ) k++;
						if( k == 24 ) VB.BasisZeros++;
					}
				}
				VBs.Add( VB );
			}
			// (FDX8Mesh_t's anIndicesCount and apDXIB arrays, one entry an index buffer)...
			if( nIBCount > 0 ) {
				_Name( nIndicesCount, nIBCount * 2, "index counts" );
				_Name( nIBs, nIBCount * 4, "index buffer pointers" );
			}
			for( int i = 0; i < nIBCount; i++ ) {
				int nCount = Bin.U16( a, (int)nIndicesCount + i * 2 );
				uint nIB = Bin.U32( a, (int)nIBs + i * 4 );
				ushort[] anIndices = new ushort[nCount];
				if( nCount > 0 ) {
					_Check( nIB, nCount * 2, "indices" );
					for( int j = 0; j < nCount; j++ ) {
						anIndices[j] = Bin.U16( a, (int)nIB + j * 2 );
					}
				}
				IBs.Add( anIndices );
			}

			int nMtlBytes = _bOldLayout ? 68 : 72;
			for( int i = 0; i < nMaterialCount; i++ ) {
				Materials.Add( _ReadMaterial( (int)nMtls + i * nMtlBytes, nMtlBytes ) );
			}

			_ReadCollision( Bin.U32( a, 124 ) );
		}

		// The kDOP trees (FkDOP_Tree_t 68 bytes, FkDOP_Node_t 16, FkDOP_TriPacket_t 8): each leaf's packets, its
		// tris as u16 VB indices (3 a tri, all packets in a row), then a CFVec3 normal a tri (4-byte aligned)...
		void _ReadCollision( uint nTrees ) {
			byte[] a = Data;
			for( int t = 0; t < CollTreeCount && nTrees != 0; t++ ) {
				int n = (int)nTrees + t * 68;
				_Check( (uint)n, 68, "collision tree" );
				XbCollTree Tree = new XbCollTree();
				Tree.Offset = n;
				Tree.Flags = a[n];
				Tree.Seg = a[n + 1];
				Tree.MasterMask = Bin.U16( a, n + 2 );
				Tree.FracBits = a[n + 4];
				Tree.NodeCount = Bin.U16( a, n + 6 );
				uint nNodes = Bin.U32( a, n + 8 );
				// (FkDOP_Tree_t's root kDOP vertices, CFVec3 each, and its intervals, a min and max on each axis of the tree's kDOP
				// type a node: fmesh_coll.h, FkDOP.h)...
				int nRootVerts = a[n + 15];
				uint nRootVertsAt = Bin.U32( a, n + 16 ), nIntervals = Bin.U32( a, n + 64 );
				int nTreeType = a[n + 5];
				if( nRootVerts > 0 && nRootVertsAt != 0 ) _Name( nRootVertsAt, nRootVerts * 12, "collision root vertices" );
				if( nIntervals != 0 && nTreeType < 4 ) _Name( nIntervals, new[] { 3, 7, 9, 13 }[nTreeType] * Tree.NodeCount * 8, "collision intervals" );
				for( int k = 0; k < Tree.NodeCount; k++ ) {
					int m = (int)nNodes + k * 16;
					_Check( (uint)m, 16, "collision node" );
					uint nPackets = Bin.U32( a, m ), nTriData = Bin.U32( a, m + 4 );
					int nPacketCount = a[m + 12], nNodeTris = Bin.U16( a, m + 14 );
					if( nPackets == 0 ) {
						continue;
					}
					Tree.LeafCount++;
					_Check( nTriData, nNodeTris * 6, "collision indices" );
					int nNormals = (int)nTriData + ((nNodeTris * 6 + 3) & ~3);
					_Check( (uint)nNormals, nNodeTris * 12, "collision normals" );
					int nNormal = 0;
					for( int p = 0; p < nPacketCount; p++ ) {
						int q = (int)nPackets + p * 8;
						_Check( (uint)q, 8, "collision packet" );
						int nMask = Bin.U16( a, q ), nType = Bin.U16( a, q + 2 ), nStart = Bin.U16( a, q + 4 ), nVB = a[q + 6], nTris = a[q + 7];
						if( nVB >= VBs.Count ) {
							throw new FormatException( "collision packet VB " + nVB );
						}
						for( int i = 0; i < nTris; i++, nNormal++ ) {
							XbCollTri Tri = new XbCollTri();
							Tri.Tree = t;
							Tri.Node = k;
							Tri.Packet = p;
							Tri.Order = CollTris.Count;
							Tri.Seg = Tree.Seg;
							Tri.VB = nVB;
							Tri.Mask = nMask;
							Tri.Type = nType;
							for( int c = 0; c < 3; c++ ) {
								int nIdx = nStart + i * 3 + c;
								if( nIdx >= nNodeTris * 3 ) {
									throw new FormatException( "collision packet runs past its node's indices" );
								}
								Tri.Idx[c] = Bin.U16( a, (int)nTriData + nIdx * 2 );
								if( Tri.Idx[c] >= VBs[nVB].VtxCount ) {
									throw new FormatException( "collision vertex index past its VB" );
								}
							}
							Tri.Normal = Vec3.Read( a, nNormals + nNormal * 12 );
							CollTris.Add( Tri );
							Tree.TriCount++;
						}
					}
				}
				CollTrees.Add( Tree );
			}
		}

		XbMaterial _ReadMaterial( int n, int nMtlBytes ) {
			byte[] a = Data;
			_Check( (uint)n, nMtlBytes, "material" );
			bool bOld = _bOldLayout;
			XbMaterial Mtl = new XbMaterial();
			uint nLightRegs = Bin.U32( a, n ), nSurfRegs = Bin.U32( a, n + 4 );
			Mtl.LightShader = a[n + 8];
			Mtl.SpecShader = a[n + 9];
			Mtl.SurfaceShader = Bin.U16( a, n + 10 );
			Mtl.PartIDMask = Bin.U32( a, n + 12 );
			uint nPlatform = Bin.U32( a, n + 16 );
			Mtl.LODMask = a[n + 20];
			Mtl.DepthBias = a[n + 21];
			Mtl.BaseSTSets = a[n + 22];
			Mtl.LightMapSTSets = a[n + 23];
			for( int j = 0; j < 4; j++ ) {
				Mtl.TexLayerIDIndex[j] = a[n + 24 + j];
			}
			Mtl.AffectAngle = Bin.F32( a, n + 28 );
			for( int j = 0; j < 3; j++ ) {
				Mtl.AffectNormal[j] = (sbyte)a[n + 32 + j];
			}
			Mtl.AffectBone = (sbyte)a[n + 35];
			Mtl.CompressedRadius = bOld ? 0 : a[n + 36];
			Mtl.MtlFlags = Bin.U16( a, n + 38 );
			Mtl.DrawKey = bOld ? 0 : Bin.U32( a, n + 40 );
			int nTint = bOld ? n + 40 : n + 44;
			Mtl.Tint = Vec3.Read( a, nTint );
			Mtl.AveragePos = Vec3.Read( a, nTint + 12 );
			Mtl.DLHashKey = Bin.U32( a, nTint + 24 );

			// Surface registers (FShaders_aShaderRegs)...
			if( Mtl.SurfaceShader >= Shaders.Surface.Length ) {
				throw new FormatException( "material surface shader " + Mtl.SurfaceShader );
			}
			ShaderRegs.SurfReg Surf = Shaders.Surface[Mtl.SurfaceShader];
			uint nEnvMotifAt = 0;
			_Check( nSurfRegs, Surf.Regs.Length * 4, "surface registers" );
			for( int r = 0; r < Surf.RegisterCount; r++ ) {
				uint nValue = Bin.U32( a, (int)nSurfRegs + r * 4 );
				switch( Surf.Regs[r] ) {
				case ShaderRegs.R.LAYER0: Mtl.Layers[0] = _TexRef( nValue ); break;
				case ShaderRegs.R.LAYER1: Mtl.Layers[1] = _TexRef( nValue ); break;
				case ShaderRegs.R.LAYER2: Mtl.Layers[2] = _TexRef( nValue ); break;
				case ShaderRegs.R.LAYER3: Mtl.Layers[3] = _TexRef( nValue ); break;
				case ShaderRegs.R.TC0: Mtl.TC[0] = (int)nValue; break;
				case ShaderRegs.R.TC1: Mtl.TC[1] = (int)nValue; break;
				case ShaderRegs.R.TC2: Mtl.TC[2] = (int)nValue; break;
				case ShaderRegs.R.TC3: Mtl.TC[3] = (int)nValue; break;
				case ShaderRegs.R.DETAILMAP: Mtl.DetailMap = _TexRef( nValue ); break;
				case ShaderRegs.R.DETAILMAP_TILE_FACTOR: Mtl.DetailTile = BitConverter.ToSingle( BitConverter.GetBytes( nValue ), 0 ); break;
				case ShaderRegs.R.ENV_MOTIF:
					nEnvMotifAt = nValue;
					if( nValue != 0 ) {
						_Check( nValue, 20, "environment motif" );
						Mtl.HasEnvMotif = true;
						Mtl.EnvMotif = ColorRGBA.ReadMotif( a, (int)nValue );
					}
					break;
				}
			}

			// Light registers (all light shaders share the one layout), then the lightmaps...
			_Check( nLightRegs, 44, "light registers" );
			int nL = (int)nLightRegs;
			Mtl.ZMask = _TexRef( Bin.U32( a, nL ) );
			Mtl.EMask = _TexRef( Bin.U32( a, nL + 4 ) );
			Mtl.SMask = _TexRef( Bin.U32( a, nL + 8 ) );
			Mtl.BumpMap = _TexRef( Bin.U32( a, nL + 12 ) );
			Mtl.BumpTile = Bin.F32( a, nL + 16 );
			uint nD = Bin.U32( a, nL + 20 ), nE = Bin.U32( a, nL + 24 ), nS = Bin.U32( a, nL + 28 );
			if( nD != 0 ) { _Check( nD, 20, "diffuse motif" ); Mtl.HasDMotif = true; Mtl.DMotif = ColorRGBA.ReadMotif( a, (int)nD ); }
			if( nE != 0 ) { _Check( nE, 20, "emissive motif" ); Mtl.HasEMotif = true; Mtl.EMotif = ColorRGBA.ReadMotif( a, (int)nE ); }
			if( nS != 0 ) { _Check( nS, 20, "specular motif" ); Mtl.HasSMotif = true; Mtl.SMotif = ColorRGBA.ReadMotif( a, (int)nS ); }
			Mtl.SpecExp = Bin.F32( a, nL + 32 );
			Mtl.FirstAfterTexInsts = 0xffffffff;
			foreach( uint o in new uint[] { nLightRegs, nSurfRegs, nD, nE, nS, nEnvMotifAt } ) if( o != 0 && o < Mtl.FirstAfterTexInsts ) Mtl.FirstAfterTexInsts = o;
			Mtl.LMCount = Bin.U32( a, nL + 36 );
			int nLM = nL + 40;
			while( nLM + 4 <= a.Length && Bin.U32( a, nLM ) != 0xffffffff ) {
				_Check( (uint)nLM, 12, "lightmap registers" );
				XbLightMap LM = new XbLightMap();
				LM.Tex = _TexRef( Bin.U32( a, nLM ) );
				LM.STIndex = Bin.U32( a, nLM + 4 );
				LM.MotifValue = Bin.U32( a, nLM + 8 );
				Mtl.LightMaps.Add( LM );
				nLM += 12;
				if( Mtl.LightMaps.Count > 16 ) {
					throw new FormatException( "more than 16 lightmaps on a material (no end marker?)" );
				}
			}

			// The clusters (FDX8MeshMaterial_t)...
			_Check( nPlatform, 8, "FDX8MeshMaterial_t" );
			uint nClusters = Bin.U32( a, (int)nPlatform ), nClusterCount = Bin.U32( a, (int)nPlatform + 4 );
			for( int c = 0; c < nClusterCount; c++ ) {
				int k = (int)nClusters + c * (bOld ? 20 : 24);
				_Check( (uint)k, bOld ? 20 : 24, "cluster" );
				XbCluster Cluster = new XbCluster();
				Cluster.StripCount = Bin.U16( a, k );
				Cluster.Flags = bOld ? 0 : a[k + 2];
				Cluster.Seg = a[k + 3];
				Cluster.VB = a[k + 4];
				Cluster.IB = a[k + 5];
				Cluster.Part = a[k + 6];
				Cluster.LOD = a[k + 7];
				Cluster.PushBuffer = bOld ? 0 : Bin.U32( a, k + 8 );
				int nList = bOld ? k + 8 : k + 12;
				Cluster.ListTriCount = Bin.U16( a, nList );
				Cluster.ListStart = Bin.U16( a, nList + 2 );
				Cluster.ListMin = Bin.U16( a, nList + 4 );
				Cluster.ListRange = Bin.U16( a, nList + 6 );
				uint nStrips = Bin.U32( a, nList + 8 );
				for( int s = 0; s < Cluster.StripCount; s++ ) {
					int m = (int)nStrips + s * 8;
					_Check( (uint)m, 8, "strip" );
					XbStrip Strip = new XbStrip();
					Strip.TriCount = a[m];
					Strip.Start = Bin.U16( a, m + 2 );
					Strip.Min = Bin.U16( a, m + 4 );
					Strip.Range = Bin.U16( a, m + 6 );
					Cluster.Strips.Add( Strip );
				}
				Mtl.Clusters.Add( Cluster );
			}
			return Mtl;
		}

		// One vertex of a VB...
		public class Vertex {
			public Vec3 Pos, Norm;
			public uint ARGB = 0xffffffff;
			public float[] U = new float[4], V = new float[4];
			public float[] Weights = new float[0];
			public float[] LMU = new float[0], LMV = new float[0];
		}

		public Vertex GetVertex( int nVB, int nIndex ) {
			XbVB VB = VBs[nVB];
			int n = (int)VB.Offset + nIndex * VB.BytesPerVertex;
			Vertex v = new Vertex();
			v.Pos = Vec3.Read( Data, n + VB.OffsetPos );
			if( VB.OffsetNorm >= 0 ) {
				v.Norm = Vec3.Read( Data, n + VB.OffsetNorm );
			}
			if( VB.OffsetColor >= 0 ) {
				v.ARGB = Bin.U32( Data, n + VB.OffsetColor );
			}
			for( int t = 0; t < VB.TCCount; t++ ) {
				v.U[t] = Bin.F32( Data, n + VB.OffsetTC + t * 8 );
				v.V[t] = Bin.F32( Data, n + VB.OffsetTC + t * 8 + 4 );
			}
			if( VB.WeightCount > 0 ) {
				v.Weights = new float[VB.WeightCount];
				for( int w = 0; w < VB.WeightCount; w++ ) {
					v.Weights[w] = Bin.F32( Data, n + VB.OffsetWeight + w * 4 );
				}
			}
			if( VB.LMOffset != 0 && VB.LMTCCount > 0 ) {
				v.LMU = new float[VB.LMTCCount];
				v.LMV = new float[VB.LMTCCount];
				for( int t = 0; t < VB.LMTCCount; t++ ) {
					int m = (int)VB.LMOffset + (nIndex * VB.LMTCCount + t) * 8;
					v.LMU[t] = Bin.F32( Data, m );
					v.LMV[t] = Bin.F32( Data, m + 4 );
				}
			}
			return v;
		}

		// A cluster's triangles as index triples into its VB (lists, then strips with alternating winding;
		// degenerate strip triangles left out)...
		public List<int[]> Triangles( XbCluster Cluster ) {
			List<int[]> Tris = new List<int[]>();
			ushort[] anIB = IBs[Cluster.IB];
			for( int t = 0; t < Cluster.ListTriCount; t++ ) {
				int n = Cluster.ListStart + t * 3;
				Tris.Add( new int[] { anIB[n], anIB[n + 1], anIB[n + 2] } );
			}
			foreach( XbStrip Strip in Cluster.Strips ) {
				for( int t = 0; t < Strip.TriCount; t++ ) {
					int n = Strip.Start + t;
					int i0 = anIB[n], i1 = anIB[n + 1], i2 = anIB[n + 2];
					if( i0 == i1 || i1 == i2 || i0 == i2 ) {
						continue;
					}
					Tris.Add( (t & 1) == 0 ? new int[] { i0, i1, i2 } : new int[] { i1, i0, i2 } );
				}
			}
			return Tris;
		}
	}
}
