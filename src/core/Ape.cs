//////////////////////////////////////////////////////////////////////////////////////
// Ape.cs - the .ape / .wld source format (App/pasm2/ape_file_def.h), read and written.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// What the Max exporter writes and pasm reads: ApeMesh_t, then the bones, lights,
// objects (each followed by its user data), fogs, shapes (each followed by its user
// data), vis volumes, vis portals, and the segments (each followed by its materials,
// vertices and indices).  Version 1.5.0 (FVERSION_APE_VERSION).  Every struct keeps its
// unused bytes so that a file read and written again comes out the same.
//
// Sizes: ApeMesh_t 130 (+2 padding, as the exporter wrote), ApeBone_t 176, ApeLight_t
// 228, ApeObject_t 112, ApeFog_t 44, ApeShape_t 88, ApeVisVolume_t 74792, ApeVisPortal_t
// 124, ApeSegment_t 48, ApeMaterial_t 1692 (ApeLayer_t 380, ApeCommands_t 128),
// ApeVert_t 188, ApeVertIndex_t 20.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	// A cursor over a byte array...
	class ApeReader {
		public byte[] A;
		public int N;
		public ApeReader( byte[] a ) { A = a; }
		public uint U32() { uint n = Bin.U32( A, N ); N += 4; return n; }
		public int S32() { return (int)U32(); }
		public ushort U16() { ushort n = Bin.U16( A, N ); N += 2; return n; }
		public byte U8() { return A[N++]; }
		public float F32() { float f = Bin.F32( A, N ); N += 4; return f; }
		public string Str( int nField ) { string s = Bin.Str( A, N, nField ); N += nField; return s; }
		public byte[] Bytes( int nCount ) { byte[] a = new byte[nCount]; Array.Copy( A, N, a, 0, nCount ); N += nCount; return a; }
		public Vec3 V3() { Vec3 v = Vec3.Read( A, N ); N += 12; return v; }
		public Mtx43 M43() { Mtx43 m = Mtx43.Read( A, N, 12 ); N += 48; return m; }
	}

	static class ApeIO {
		public static void V3( BinWriter W, Vec3 v ) { W.F32( v.X ); W.F32( v.Y ); W.F32( v.Z ); }
		public static void M43( BinWriter W, Mtx43 m ) { V3( W, m.Right ); V3( W, m.Up ); V3( W, m.Front ); V3( W, m.Pos ); }
		public static void Fixed( BinWriter W, byte[] a, int nCount ) {
			for( int i = 0; i < nCount; i++ ) {
				W.U8( a != null && i < a.Length ? a[i] : 0 );
			}
		}
	}

	class ApeBone {
		public string Name;
		public uint Flags, Index;
		public int Parent;
		public Mtx43 ModelToBone;
		public List<int> Children = new List<int>();
		public byte[] Unused = new byte[16];
		public const int BYTES = 176;

		public static ApeBone Read( ApeReader R ) {
			ApeBone b = new ApeBone();
			b.Name = R.Str( 32 ); b.Flags = R.U32(); b.Index = R.U32(); b.Parent = R.S32(); b.ModelToBone = R.M43();
			uint nChildren = R.U32();
			byte[] aChildren = R.Bytes( 64 );
			for( int i = 0; i < nChildren && i < 64; i++ ) {
				b.Children.Add( aChildren[i] );
			}
			b.Unused = R.Bytes( 16 );
			return b;
		}
		public void Write( BinWriter W ) {
			W.Str( Name, 32 ); W.U32( Flags ); W.U32( Index ); W.S32( Parent ); ApeIO.M43( W, ModelToBone );
			W.U32( (uint)Children.Count );
			for( int i = 0; i < 64; i++ ) {
				W.U8( i < Children.Count ? Children[i] : 0 );
			}
			ApeIO.Fixed( W, Unused, 16 );
		}
	}

	class ApeLight {
		public uint Type;
		public string Name, CoronaTex, PerPixelTex, ParentBone;
		public Sphere Sphere;
		public Vec3 Dir, Color;
		public float Intensity, SpotInner, SpotOuter, CoronaScale;
		public uint Flags, MotifID;
		public Mtx43 Orientation;
		public ushort LightID;
		public byte[] Unused = new byte[30];
		public const int BYTES = 228;

		public static ApeLight Read( ApeReader R ) {
			ApeLight l = new ApeLight();
			l.Type = R.U32(); l.Name = R.Str( 16 );
			l.Sphere.Radius = R.F32(); l.Sphere.Pos = R.V3();
			l.Dir = R.V3(); l.Color = R.V3(); l.Intensity = R.F32(); l.SpotInner = R.F32(); l.SpotOuter = R.F32();
			l.Flags = R.U32(); l.MotifID = R.U32(); l.CoronaScale = R.F32(); l.Orientation = R.M43();
			l.CoronaTex = R.Str( 16 ); l.PerPixelTex = R.Str( 16 ); l.LightID = R.U16(); l.ParentBone = R.Str( 32 );
			l.Unused = R.Bytes( 30 );
			return l;
		}
		public void Write( BinWriter W ) {
			W.U32( Type ); W.Str( Name, 16 );
			W.F32( Sphere.Radius ); ApeIO.V3( W, Sphere.Pos );
			ApeIO.V3( W, Dir ); ApeIO.V3( W, Color ); W.F32( Intensity ); W.F32( SpotInner ); W.F32( SpotOuter );
			W.U32( Flags ); W.U32( MotifID ); W.F32( CoronaScale ); ApeIO.M43( W, Orientation );
			W.Str( CoronaTex, 16 ); W.Str( PerPixelTex, 16 ); W.U16( LightID ); W.Str( ParentBone, 32 );
			ApeIO.Fixed( W, Unused, 30 );
		}
	}

	class ApeObject {
		public string Name;
		public uint Flags, ParentIndex;
		public Mtx43 Orientation;
		public float CullDistance;
		public Vec3 Tint;
		public byte[] Unused = new byte[20];
		public byte[] UserData = new byte[0];
		public const int BYTES = 112;

		public static ApeObject Read( ApeReader R ) {
			ApeObject o = new ApeObject();
			o.Name = R.Str( 16 ); o.Flags = R.U32(); o.Orientation = R.M43();
			uint nUser = R.U32();
			o.CullDistance = R.F32(); o.ParentIndex = R.U32(); o.Tint = R.V3(); o.Unused = R.Bytes( 20 );
			o.UserData = R.Bytes( (int)nUser );
			return o;
		}
		public void Write( BinWriter W ) {
			W.Str( Name, 16 ); W.U32( Flags ); ApeIO.M43( W, Orientation ); W.U32( (uint)UserData.Length );
			W.F32( CullDistance ); W.U32( ParentIndex ); ApeIO.V3( W, Tint ); ApeIO.Fixed( W, Unused, 20 );
			W.Bytes( UserData );
		}
	}

	class ApeFog {
		public float Start, End, Density;
		public Vec3 Color;
		public uint MotifID;
		public byte[] Unused = new byte[16];
		public const int BYTES = 44;

		public static ApeFog Read( ApeReader R ) {
			ApeFog f = new ApeFog();
			f.Start = R.F32(); f.End = R.F32(); f.Density = R.F32(); f.Color = R.V3(); f.MotifID = R.U32(); f.Unused = R.Bytes( 16 );
			return f;
		}
		public void Write( BinWriter W ) {
			W.F32( Start ); W.F32( End ); W.F32( Density ); ApeIO.V3( W, Color ); W.U32( MotifID ); ApeIO.Fixed( W, Unused, 16 );
		}
	}

	class ApeShape {
		public uint Type, ParentIndex;
		public byte[] TypeData = new byte[16];		// The union, by type (ApeBoxShape_t, ...)
		public Mtx43 Orientation;
		public byte[] Unused = new byte[12];
		public byte[] UserData = new byte[0];
		public const int BYTES = 88;

		public static ApeShape Read( ApeReader R ) {
			ApeShape s = new ApeShape();
			s.Type = R.U32(); s.TypeData = R.Bytes( 16 ); s.Orientation = R.M43();
			uint nUser = R.U32();
			s.ParentIndex = R.U32(); s.Unused = R.Bytes( 12 );
			s.UserData = R.Bytes( (int)nUser );
			return s;
		}
		public void Write( BinWriter W ) {
			W.U32( Type ); ApeIO.Fixed( W, TypeData, 16 ); ApeIO.M43( W, Orientation ); W.U32( (uint)UserData.Length );
			W.U32( ParentIndex ); ApeIO.Fixed( W, Unused, 12 );
			W.Bytes( UserData );
		}
	}

	// Vis volumes and portals are kept as their bytes (fixed size; nothing in them points elsewhere)...
	class ApeRaw {
		public byte[] Bytes;
		public const int VIS_VOLUME_BYTES = 74792;
		public const int VIS_PORTAL_BYTES = 124;
	}

	class ApeCommands {
		public uint Sort, OrderNum;
		public int ShaderNum = -1;
		public uint EmissiveMotifID, SpecularMotifID, DiffuseMotifID, UseEmissiveColor, UseSpecularColor, UseDiffuseColor;
		public uint NumTexFrames;
		public float FramesPerSec, DeltaUPerSec, DeltaVPerSec;
		public uint ZTugValue;
		public byte ID = 255, NoColl, CollID, Flags;
		public ushort CollMask = 0xffff, ReactType, SurfaceType;
		public Vec3 Tint;
		public float LightR, LightG, LightB, LightI;
		public float BumpTile, DetailTile, UVRotationPerSec;
		public float RotateU, RotateV;
		public byte[] Unused = new byte[12];
		public const int BYTES = 128;

		public static ApeCommands Read( ApeReader R ) {
			ApeCommands c = new ApeCommands();
			c.Sort = R.U32(); c.OrderNum = R.U32(); c.ShaderNum = R.S32();
			c.EmissiveMotifID = R.U32(); c.SpecularMotifID = R.U32(); c.DiffuseMotifID = R.U32();
			c.UseEmissiveColor = R.U32(); c.UseSpecularColor = R.U32(); c.UseDiffuseColor = R.U32();
			c.NumTexFrames = R.U32(); c.FramesPerSec = R.F32(); c.DeltaUPerSec = R.F32(); c.DeltaVPerSec = R.F32();
			c.ZTugValue = R.U32(); c.ID = R.U8(); c.NoColl = R.U8(); c.CollID = R.U8(); c.Flags = R.U8();
			c.CollMask = R.U16(); c.ReactType = R.U16(); c.SurfaceType = R.U16(); R.N += 2;
			c.Tint = R.V3(); c.LightR = R.F32(); c.LightG = R.F32(); c.LightB = R.F32(); c.LightI = R.F32();
			c.BumpTile = R.F32(); c.DetailTile = R.F32(); c.UVRotationPerSec = R.F32(); c.RotateU = R.F32(); c.RotateV = R.F32();
			c.Unused = R.Bytes( 12 );
			return c;
		}
		public void Write( BinWriter W ) {
			W.U32( Sort ); W.U32( OrderNum ); W.S32( ShaderNum );
			W.U32( EmissiveMotifID ); W.U32( SpecularMotifID ); W.U32( DiffuseMotifID );
			W.U32( UseEmissiveColor ); W.U32( UseSpecularColor ); W.U32( UseDiffuseColor );
			W.U32( NumTexFrames ); W.F32( FramesPerSec ); W.F32( DeltaUPerSec ); W.F32( DeltaVPerSec );
			W.U32( ZTugValue ); W.U8( ID ); W.U8( NoColl ); W.U8( CollID ); W.U8( Flags );
			W.U16( CollMask ); W.U16( ReactType ); W.U16( SurfaceType ); W.U16( 0 );
			ApeIO.V3( W, Tint ); W.F32( LightR ); W.F32( LightG ); W.F32( LightB ); W.F32( LightI );
			W.F32( BumpTile ); W.F32( DetailTile ); W.F32( UVRotationPerSec ); W.F32( RotateU ); W.F32( RotateV );
			ApeIO.Fixed( W, Unused, 12 );
		}
	}

	class ApeLayer {
		public const int TEXTURE_DIFFUSE = 0, TEXTURE_SPECULAR_MASK = 1, TEXTURE_EMISSIVE_MASK = 2, TEXTURE_ALPHA_MASK = 3,
			TEXTURE_BUMP = 4, TEXTURE_DETAIL = 5, TEXTURE_ENVIRONMENT = 6, TEXTURE_MAX = 10;

		public uint Textured;
		public string[] Texnames = new string[TEXTURE_MAX];
		public float UnitAlphaMultiplier = 1.0f;
		public byte DrawAsWire, TwoSided, TileU = 1, TileV = 1;
		public Vec3 SpecularRGB, SelfIllumRGB, DiffuseRGB = new Vec3( 1, 1, 1 );
		public float Shininess, ShinStr;
		public ApeCommands Commands = new ApeCommands();
		public byte[] Unused = new byte[36];
		public const int BYTES = 380;

		public ApeLayer() { for( int i = 0; i < TEXTURE_MAX; i++ ) { Texnames[i] = ""; } }

		public static ApeLayer Read( ApeReader R ) {
			ApeLayer l = new ApeLayer();
			l.Textured = R.U32();
			for( int i = 0; i < TEXTURE_MAX; i++ ) {
				l.Texnames[i] = R.Str( 16 );
			}
			l.UnitAlphaMultiplier = R.F32(); l.DrawAsWire = R.U8(); l.TwoSided = R.U8(); l.TileU = R.U8(); l.TileV = R.U8();
			l.SpecularRGB = R.V3(); l.SelfIllumRGB = R.V3(); l.DiffuseRGB = R.V3(); l.Shininess = R.F32(); l.ShinStr = R.F32();
			l.Commands = ApeCommands.Read( R );
			l.Unused = R.Bytes( 36 );
			return l;
		}
		public void Write( BinWriter W ) {
			W.U32( Textured );
			for( int i = 0; i < TEXTURE_MAX; i++ ) {
				W.Str( Texnames[i], 16 );
			}
			W.F32( UnitAlphaMultiplier ); W.U8( DrawAsWire ); W.U8( TwoSided ); W.U8( TileU ); W.U8( TileV );
			ApeIO.V3( W, SpecularRGB ); ApeIO.V3( W, SelfIllumRGB ); ApeIO.V3( W, DiffuseRGB ); W.F32( Shininess ); W.F32( ShinStr );
			Commands.Write( W );
			ApeIO.Fixed( W, Unused, 36 );
		}
	}

	class ApeMaterial {
		public List<ApeLayer> Layers = new List<ApeLayer>();	// Up to 4 written; LayersUsed is the count
		public uint LayersUsed, FirstIndex, NumIndices, Flags;
		public ApeCommands Commands = new ApeCommands();
		public ushort LODIndex, AffectAngle;
		public byte[] Unused = new byte[24];
		public const int BYTES = 1692;

		public static ApeMaterial Read( ApeReader R ) {
			ApeMaterial m = new ApeMaterial();
			m.LayersUsed = R.U32();
			for( int i = 0; i < 4; i++ ) {
				m.Layers.Add( ApeLayer.Read( R ) );
			}
			m.FirstIndex = R.U32(); m.NumIndices = R.U32();
			m.Commands = ApeCommands.Read( R );
			m.LODIndex = R.U16(); m.AffectAngle = R.U16(); m.Flags = R.U32();
			m.Unused = R.Bytes( 24 );
			return m;
		}
		public void Write( BinWriter W ) {
			W.U32( LayersUsed );
			for( int i = 0; i < 4; i++ ) {
				(i < Layers.Count ? Layers[i] : new ApeLayer()).Write( W );
			}
			W.U32( FirstIndex ); W.U32( NumIndices );
			Commands.Write( W );
			W.U16( LODIndex ); W.U16( AffectAngle ); W.U32( Flags );
			ApeIO.Fixed( W, Unused, 24 );
		}
	}

	class ApeVert {
		public Vec3 Pos, Norm;
		public float R = 1, G = 1, B = 1, A = 1;
		public float[] U = new float[4], V = new float[4];
		public float NumWeights;
		public float[] BoneIndex = new float[4], Weight = new float[4];
		public const int BYTES = 188;

		public static ApeVert Read( ApeReader Rd ) {
			ApeVert v = new ApeVert();
			v.Pos = Rd.V3(); v.Norm = Rd.V3(); v.R = Rd.F32(); v.G = Rd.F32(); v.B = Rd.F32(); v.A = Rd.F32();
			for( int i = 0; i < 4; i++ ) {
				v.U[i] = Rd.F32(); v.V[i] = Rd.F32();
			}
			v.NumWeights = Rd.F32();
			for( int i = 0; i < 4; i++ ) {
				v.BoneIndex[i] = Rd.F32(); v.Weight[i] = Rd.F32(); Rd.N += 16;
			}
			Rd.N += 16;
			return v;
		}
		public void Write( BinWriter W ) {
			ApeIO.V3( W, Pos ); ApeIO.V3( W, Norm ); W.F32( R ); W.F32( G ); W.F32( B ); W.F32( A );
			for( int i = 0; i < 4; i++ ) {
				W.F32( U[i] ); W.F32( V[i] );
			}
			W.F32( NumWeights );
			for( int i = 0; i < 4; i++ ) {
				W.F32( BoneIndex[i] ); W.F32( Weight[i] ); W.Zeros( 16 );
			}
			W.Zeros( 16 );
		}
	}

	class ApeSegment {
		public string Name;
		public uint Skinned;
		public List<ApeMaterial> Materials = new List<ApeMaterial>();
		public List<ApeVert> Verts = new List<ApeVert>();
		public List<uint> Indices = new List<uint>();
		public byte[] Unused = new byte[16];
		public const int BYTES = 48;
	}

	class ApeFile {
		public const uint SIGNATURE = 0x474e4146;	// "FANG"
		public const uint VERSION = 0x08010500;		// FVERSION_APE_VERSION (tools platform, 1.5.0)
		const int _HEADER_BYTES = 132;				// ApeMesh_t (130) as the exporter laid it out

		public string Name;
		public uint WorldFile;
		public byte[] HeaderUnused = new byte[64];
		public List<ApeBone> Bones = new List<ApeBone>();
		public List<ApeLight> Lights = new List<ApeLight>();
		public List<ApeObject> Objects = new List<ApeObject>();
		public List<ApeFog> Fogs = new List<ApeFog>();
		public List<ApeShape> Shapes = new List<ApeShape>();
		public List<ApeRaw> VisVolumes = new List<ApeRaw>();
		public List<ApeRaw> VisPortals = new List<ApeRaw>();
		public List<ApeSegment> Segments = new List<ApeSegment>();

		public static ApeFile Read( byte[] a ) {
			if( Bin.U32( a, 0 ) != SIGNATURE ) {
				throw new FormatException( "not an APE file (no FANG signature)" );
			}
			ApeFile f = new ApeFile();
			ApeReader R = new ApeReader( a );
			R.N = 8;
			uint nBytes = R.U32();
			f.Name = R.Str( 16 );
			f.WorldFile = R.U32();
			int nBones = R.U16(), nVisVolumes = R.U16(), nLights = R.U16(), nVisPortals = R.U16();
			int nObjects = R.U16(), nFogs = R.U16(), nSegments = R.U16(), nShapes = R.U16();
			int[] anSizes = new int[9];
			for( int i = 0; i < 9; i++ ) {
				anSizes[i] = R.U16();
			}
			int[] anExpected = { ApeBone.BYTES, ApeLight.BYTES, ApeObject.BYTES, ApeFog.BYTES, ApeSegment.BYTES, ApeMaterial.BYTES, ApeVert.BYTES, 20, ApeShape.BYTES };
			for( int i = 0; i < 9; i++ ) {
				if( anSizes[i] != anExpected[i] ) {
					throw new FormatException( string.Format( "struct size {0} is {1}, expected {2} (another APE version?)", i, anSizes[i], anExpected[i] ) );
				}
			}
			f.HeaderUnused = R.Bytes( 64 );
			R.N = _HEADER_BYTES;
			for( int i = 0; i < nBones; i++ ) f.Bones.Add( ApeBone.Read( R ) );
			for( int i = 0; i < nLights; i++ ) f.Lights.Add( ApeLight.Read( R ) );
			for( int i = 0; i < nObjects; i++ ) f.Objects.Add( ApeObject.Read( R ) );
			for( int i = 0; i < nFogs; i++ ) f.Fogs.Add( ApeFog.Read( R ) );
			for( int i = 0; i < nShapes; i++ ) f.Shapes.Add( ApeShape.Read( R ) );
			for( int i = 0; i < nVisVolumes; i++ ) { ApeRaw v = new ApeRaw(); v.Bytes = R.Bytes( ApeRaw.VIS_VOLUME_BYTES ); f.VisVolumes.Add( v ); }
			for( int i = 0; i < nVisPortals; i++ ) { ApeRaw v = new ApeRaw(); v.Bytes = R.Bytes( ApeRaw.VIS_PORTAL_BYTES ); f.VisPortals.Add( v ); }
			for( int i = 0; i < nSegments; i++ ) {
				ApeSegment s = new ApeSegment();
				s.Name = R.Str( 16 ); s.Skinned = R.U32();
				uint nMtls = R.U32(), nVerts = R.U32(), nIndices = R.U32();
				s.Unused = R.Bytes( 16 );
				for( int m = 0; m < nMtls; m++ ) s.Materials.Add( ApeMaterial.Read( R ) );
				for( int v = 0; v < nVerts; v++ ) s.Verts.Add( ApeVert.Read( R ) );
				for( int x = 0; x < nIndices; x++ ) { s.Indices.Add( R.U32() ); R.N += 16; }
				f.Segments.Add( s );
			}
			if( R.N != nBytes || nBytes != a.Length ) {
				throw new FormatException( string.Format( "read {0} bytes; the header says {1}, the file is {2}", R.N, nBytes, a.Length ) );
			}
			return f;
		}

		// pasm drops a triangle with an edge under 1e-4 as it loads a source (ApeToKongFormat.cpp IsZeroAreaTri()), but
		// makes its material all the same.  A world's material left with no triangle crashes it as it converts the volume
		// (the GameCube's we01multi01), and one written with none is refused ("Unable to retrieve material or index
		// data").  A GameCube master's rounded positions close slivers up, so some materials have nothing else: they
		// are left out.  Returns how many were...
		// (and first takes out triangles on one line, see _DropStraightTris())...
		public int DropFlatMaterials() {
			int nDropped = 0;
			foreach( ApeSegment s in Segments ) {
				_DropStraightTris( s );
				List<ApeMaterial> Flat = s.Materials.Where( m => {
					for( uint k = m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
						if( !_ZeroEdge( s, k ) ) return false;
					}
					return true;
				} ).ToList();
				if( Flat.Count == 0 || Flat.Count == s.Materials.Count ) {
					continue;			// (a segment of nothing else is left as it is: no master has one)
				}
				List<uint> Kept = new List<uint>();
				foreach( ApeMaterial m in s.Materials.Where( m => !Flat.Contains( m ) ) ) {
					uint nFirst = (uint)Kept.Count;
					Kept.AddRange( s.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ) );
					m.FirstIndex = nFirst;
				}
				s.Indices = Kept;
				s.Materials.RemoveAll( m => Flat.Contains( m ) );
				nDropped += Flat.Count;
			}
			return nDropped;
		}

		// takes out the triangles whose corners lie on one line. Their face normal is 0/0 in pasm, which then counts as both
		// facing the sun and facing away (MLSegment.cpp): one triangle too many goes in a buffer and pasm crashes...
		static void _DropStraightTris( ApeSegment s ) {
			List<uint> Kept = new List<uint>( s.Indices.Count );
			foreach( ApeMaterial m in s.Materials ) {
				uint nFirst = (uint)Kept.Count;
				for( uint k = m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
					if( _ZeroEdge( s, k ) || !_Straight( s, k ) ) Kept.AddRange( s.Indices.GetRange( (int)k, 3 ) );
				}
				m.FirstIndex = nFirst; m.NumIndices = (uint)Kept.Count - nFirst;
			}
			s.Indices = Kept;
		}

		static bool _Straight( ApeSegment s, uint nIndex ) {
			Vec3 a = s.Verts[(int)s.Indices[(int)nIndex]].Pos, b = s.Verts[(int)s.Indices[(int)nIndex + 1]].Pos, c = s.Verts[(int)s.Indices[(int)nIndex + 2]].Pos;
			double ux = (double)b.X - a.X, uy = (double)b.Y - a.Y, uz = (double)b.Z - a.Z, vx = (double)c.X - a.X, vy = (double)c.Y - a.Y, vz = (double)c.Z - a.Z;
			double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
			return x * x + y * y + z * z < 1e-12;
		}

		// pasm's test for a triangle it drops as it loads: any edge's squared length under 1e-8...
		static bool _ZeroEdge( ApeSegment s, uint nIndex ) {
			for( uint k = 0; k < 3; k++ ) {
				Vec3 p = s.Verts[(int)s.Indices[(int)(nIndex + k)]].Pos, q = s.Verts[(int)s.Indices[(int)(nIndex + (k + 1) % 3)]].Pos;
				float dx = p.X - q.X, dy = p.Y - q.Y, dz = p.Z - q.Z;
				if( dx * dx + dy * dy + dz * dz < 0.00000001f ) return true;
			}
			return false;
		}

		public byte[] Write() {
			BinWriter W = new BinWriter();
			W.U32( SIGNATURE ); W.U32( VERSION );
			int nSizePos = W.Pos;
			W.U32( 0 );
			W.Str( Name, 16 );
			W.U32( WorldFile );
			W.U16( Bones.Count ); W.U16( VisVolumes.Count ); W.U16( Lights.Count ); W.U16( VisPortals.Count );
			W.U16( Objects.Count ); W.U16( Fogs.Count ); W.U16( Segments.Count ); W.U16( Shapes.Count );
			W.U16( ApeBone.BYTES ); W.U16( ApeLight.BYTES ); W.U16( ApeObject.BYTES ); W.U16( ApeFog.BYTES ); W.U16( ApeSegment.BYTES );
			W.U16( ApeMaterial.BYTES ); W.U16( ApeVert.BYTES ); W.U16( 20 ); W.U16( ApeShape.BYTES );
			ApeIO.Fixed( W, HeaderUnused, 64 );
			W.Zeros( _HEADER_BYTES - W.Pos );
			foreach( ApeBone b in Bones ) b.Write( W );
			foreach( ApeLight l in Lights ) l.Write( W );
			foreach( ApeObject o in Objects ) o.Write( W );
			foreach( ApeFog fg in Fogs ) fg.Write( W );
			foreach( ApeShape s in Shapes ) s.Write( W );
			foreach( ApeRaw v in VisVolumes ) W.Bytes( v.Bytes );
			foreach( ApeRaw v in VisPortals ) W.Bytes( v.Bytes );
			foreach( ApeSegment s in Segments ) {
				W.Str( s.Name, 16 ); W.U32( s.Skinned );
				W.U32( (uint)s.Materials.Count ); W.U32( (uint)s.Verts.Count ); W.U32( (uint)s.Indices.Count );
				ApeIO.Fixed( W, s.Unused, 16 );
				foreach( ApeMaterial m in s.Materials ) m.Write( W );
				foreach( ApeVert v in s.Verts ) v.Write( W );
				foreach( uint x in s.Indices ) { W.U32( x ); W.Zeros( 16 ); }
			}
			W.PatchU32( nSizePos, (uint)W.Pos );
			return W.ToArray();
		}
	}
}
