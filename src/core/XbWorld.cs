//////////////////////////////////////////////////////////////////////////////////////
// XbWorld.cs - a compiled Xbox world (.wld in the master file), read whole.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// Lib/Fang2/fdata.h's portal-system layout, as fresload.cpp loads it:
//   FData_WorldFileHeader_t (44 bytes), the meshes' file offsets and sizes, the meshes (one
//   compiled FMesh_t per vis volume, each with offsets from its own start), the vis data
//   (FVisData_t, offsets from its start: fvis.cpp fvis_FixupPortalData), streaming data,
//   and the init block (FData_WorldInitHeader_t, then CFWorldShapeInit[] with offsets
//   from the array's start: App/pasm2/KongToWorldInitFile.cpp).
//
// Layouts: FVisData_t 76, FVisPortal_t 92, FVisVolume_t 124, FVisCell_t 24, FVisPlane_t
//   32, FVisCellTreeNode_t 32, FLightInit_t 156, CFWorldShapeInit 64, CFWorldShapeMesh 56,
//   ColorStream_t 8, game data (FDataGamFile_*: header 16, table 16, field 12; offsets
//   from the game data header).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Unpasm {

	class XbPlane { public Vec3 Normal, Point; }

	class XbVisCell {
		public Sphere Sphere;
		public int Volume;
		public List<XbPlane> Planes = new List<XbPlane>();
	}

	// FVisCellTreeNode_t: the box of the cells under it, the cell it holds itself (0xffff: none)...
	class XbVisNode { public Vec3 Lo, Hi; public int Parent, Child1, Child2, Cell; }

	class XbVisVolume {
		public uint Key;		// (CFWorldKey: pasm's count of the source triangles, over everything compiled in that run, when one last touched the volume)
		public int ID, Flags, PortalCount, CellCount, CellFirst, ActiveSteps, StepDecrement;
		public Sphere Sphere;
		public int WorldGeo = -1;			// Index into the world's meshes
		public List<int> Portals = new List<int>();
	}

	class XbVisPortal {
		public int Flags, ID, VertCount;
		public int[] Volume = new int[2], IdxInVolume = new int[2];
		public Vec3[] Verts = new Vec3[4];
		public Vec3 Normal;
		public Sphere Sphere;
	}

	// One game data value (FDataGamFile_Field_t): a string or a number...
	class GameField {
		public bool IsString;
		public string Text;
		public float Value;
		public override string ToString() {
			return IsString ? Text : Value.ToString( "R", CultureInfo.InvariantCulture );
		}
	}

	// Game data (a compiled .csv, or a Max object's user properties): tables of a key and fields...
	class GameData {
		public List<KeyValuePair<string, List<GameField>>> Tables = new List<KeyValuePair<string, List<GameField>>>();

		public static GameData Read( byte[] a, int nBase ) {
			GameData g = new GameData();
			int nTables = (int)Bin.U32( a, nBase + 4 ), nTableArray = nBase + (int)Bin.U32( a, nBase + 8 );
			for( int t = 0; t < nTables; t++ ) {
				int n = nTableArray + t * 16;
				string sKey = Bin.Str( a, nBase + (int)Bin.U32( a, n ), 1024 );
				int nFields = Bin.U16( a, n + 8 ), nFieldArray = nBase + (int)Bin.U32( a, n + 12 );
				List<GameField> Fields = new List<GameField>();
				for( int f = 0; f < nFields; f++ ) {
					int m = nFieldArray + f * 12;
					GameField Field = new GameField();
					uint nType = Bin.U32( a, m );
					if( nType == 1 ) {
						Field.Value = Bin.F32( a, m + 4 );
					} else if( nType == 0 ) {
						Field.IsString = true;
						Field.Text = Bin.Str( a, nBase + (int)Bin.U32( a, m + 4 ), 4096 );
					} else {
						// A wide string (UTF-16)...
						Field.IsString = true;
						int s = nBase + (int)Bin.U32( a, m + 4 ), nLen = 0;
						while( s + nLen * 2 + 1 < a.Length && Bin.U16( a, s + nLen * 2 ) != 0 ) {
							nLen++;
						}
						Field.Text = Encoding.Unicode.GetString( a, s, nLen * 2 );
					}
					Fields.Add( Field );
				}
				g.Tables.Add( new KeyValuePair<string, List<GameField>>( sKey, Fields ) );
			}
			return g;
		}

		// As the Max user properties text it came from: one "key=field,field" line a table...
		public string ToUserProps() {
			StringBuilder s = new StringBuilder();
			foreach( var t in Tables ) {
				s.Append( t.Key ).Append( '=' ).Append( string.Join( ",", t.Value.Select( f => f.ToString() ) ) ).Append( "\r\n" );
			}
			return s.ToString();
		}
	}

	class XbShapeInit {
		public int Type;					// FWorldShapeType_e: POINT, LINE, SPLINE, BOX, SPHERE, CYLINDER, MESH
		public Mtx43 Mtx;
		public int Parent;
		public GameData Data;
		// By type...
		public float Radius, DimX, DimY, DimZ, Length;
		public bool Closed;
		public List<Vec3> Points = new List<Vec3>();
		public string MeshName;
		public string[] LightMaps = new string[4];
		public int[] LightMapMotifs = new int[4];
		public uint MeshInstFlags;
		public float CullDist2;
		public Vec3 Tint;
		public List<KeyValuePair<int, uint[]>> ColorStreams = new List<KeyValuePair<int, uint[]>>();	// VB index, colors
	}

	class XbWorld {
		public const int SHAPE_POINT = 0, SHAPE_LINE = 1, SHAPE_SPLINE = 2, SHAPE_BOX = 3, SHAPE_SPHERE = 4, SHAPE_CYLINDER = 5, SHAPE_MESH = 6;

		public string Name;		// (its entry's in the master; null when read from bytes)
		public List<XbMesh> Meshes = new List<XbMesh>();
		public List<XbVisPortal> Portals = new List<XbVisPortal>();
		public List<XbVisVolume> Volumes = new List<XbVisVolume>();
		public List<XbVisCell> Cells = new List<XbVisCell>();
		public List<XbVisNode> Nodes = new List<XbVisNode>();
		public List<XbLight> Lights = new List<XbLight>();
		public Vec3 Ambient;
		public float AmbientIntensity, FogStart, FogEnd;
		public ColorRGBA FogMotif;
		public List<XbShapeInit> Shapes = new List<XbShapeInit>();
		public uint StreamingBytes;

		static void _Check( byte[] a, int n, int nBytes, string sWhat ) {
			if( n < 0 || n + nBytes > a.Length ) {
				throw new FormatException( string.Format( "{0} at 0x{1:x} (+{2}) is outside its block ({3} bytes)", sWhat, n, nBytes, a.Length ) );
			}
		}

		static byte[] _Slice( byte[] a, uint nOffset, uint nBytes ) {
			byte[] b = new byte[nBytes];
			Array.Copy( a, nOffset, b, 0, nBytes );
			return b;
		}

		public static XbWorld Read( Mst Master, MstEntry Entry ) {
			XbWorld w = Read( Master.Read( Entry ), Master.ApeVersion );
			foreach( XbMesh m in w.Meshes ) m.GameCube = Master.IsGameCube;
			w.Name = Entry.Base;
			return w;
		}

		// nApeVersion: the .ape compiler version in the master's header (it covers .wld files too)...
		public static XbWorld Read( byte[] a, uint nApeVersion ) {
			XbWorld w = new XbWorld();
			if( Bin.U32( a, 0 ) != a.Length ) {
				throw new FormatException( "the world header's size isn't the file's" );
			}
			uint nMeshes = Bin.U32( a, 4 ), nMeshOffsets = Bin.U32( a, 8 ), nMeshSizes = Bin.U32( a, 12 );
			uint nWorldOffset = Bin.U32( a, 20 ), nWorldBytes = Bin.U32( a, 24 );
			w.StreamingBytes = Bin.U32( a, 32 );
			uint nInitOffset = Bin.U32( a, 36 ), nInitBytes = Bin.U32( a, 40 );
			for( int i = 0; i < nMeshes; i++ ) {
				uint nOffset = Bin.U32( a, (int)nMeshOffsets + i * 4 ), nSize = Bin.U32( a, (int)nMeshSizes + i * 4 );
				try {
					w.Meshes.Add( XbMesh.Read( _Slice( a, nOffset, nSize ), nApeVersion ) );
				} catch( FormatException e ) {
					throw new FormatException( "volume mesh " + i + ": " + e.Message );
				}
			}
			w._ReadVis( _Slice( a, nWorldOffset, nWorldBytes ) );
			if( nInitBytes > 0 ) {
				w._ReadInit( _Slice( a, nInitOffset, nInitBytes ) );
			}
			return w;
		}

		void _ReadVis( byte[] a ) {
			int nPortals = Bin.U16( a, 0 ), nCells = Bin.U16( a, 2 ), nVolumes = Bin.U16( a, 4 ), nLights = Bin.U16( a, 6 );
			Ambient = Vec3.Read( a, 16 );
			AmbientIntensity = Bin.F32( a, 28 );
			FogStart = Bin.F32( a, 32 );
			FogEnd = Bin.F32( a, 36 );
			FogMotif = ColorRGBA.ReadMotif( a, 40 );
			int nPortalArray = (int)Bin.U32( a, 60 ), nVolumeArray = (int)Bin.U32( a, 64 ), nCellArray = (int)Bin.U32( a, 68 ), nLightArray = (int)Bin.U32( a, 72 );

			for( int i = 0; i < nPortals; i++ ) {
				int n = nPortalArray + i * 92;
				_Check( a, n, 92, "portal" );
				XbVisPortal p = new XbVisPortal();
				p.Flags = Bin.U16( a, n );
				p.ID = Bin.U16( a, n + 2 );
				p.Volume[0] = Bin.U16( a, n + 4 );
				p.Volume[1] = Bin.U16( a, n + 6 );
				p.IdxInVolume[0] = a[n + 8];
				p.IdxInVolume[1] = a[n + 9];
				p.VertCount = Bin.U16( a, n + 10 );
				for( int v = 0; v < 4; v++ ) {
					p.Verts[v] = Vec3.Read( a, n + 12 + v * 12 );
				}
				p.Normal = Vec3.Read( a, n + 60 );
				p.Sphere = Sphere.Read( a, n + 72 );
				// (A volume of 0xffff: the portal leads nowhere, e.g. a mirror or the edge of the world)
				if( p.VertCount > 4 || (p.Volume[0] >= nVolumes && p.Volume[0] != 0xffff) || (p.Volume[1] >= nVolumes && p.Volume[1] != 0xffff) ) {
					throw new FormatException( string.Format( "portal {0}: {1} verts, volumes {2}/{3} of {4}", i, p.VertCount, p.Volume[0], p.Volume[1], nVolumes ) );
				}
				Portals.Add( p );
			}

			for( int i = 0; i < nVolumes; i++ ) {
				int n = nVolumeArray + i * 124;
				_Check( a, n, 124, "volume" );
				XbVisVolume v = new XbVisVolume();
				v.ID = Bin.U16( a, n );
				v.Key = Bin.U32( a, n + 4 );
				v.Flags = a[n + 2];
				v.Sphere = Sphere.Read( a, n + 16 );
				v.PortalCount = a[n + 32];
				v.CellCount = a[n + 33];
				v.CellFirst = Bin.U16( a, n + 34 );
				v.ActiveSteps = a[n + 37];
				v.StepDecrement = (sbyte)a[n + 38];
				int nPortalIdx = (int)Bin.U32( a, n + 112 );
				for( int p = 0; p < v.PortalCount; p++ ) {
					v.Portals.Add( Bin.U16( a, nPortalIdx + p * 2 ) );
				}
				uint nGeo = Bin.U32( a, n + 116 );
				v.WorldGeo = nGeo == 0xffffffff ? -1 : (int)nGeo;
				if( v.CellFirst + v.CellCount > nCells || v.Portals.Any( p => p >= nPortals ) ) {
					throw new FormatException( string.Format( "volume {0}: cells {1}+{2} of {3}", i, v.CellFirst, v.CellCount, nCells ) );
				}
				Volumes.Add( v );
			}

			for( int i = 0; i < nCells; i++ ) {
				int n = nCellArray + i * 24;
				_Check( a, n, 24, "cell" );
				XbVisCell c = new XbVisCell();
				c.Sphere = Sphere.Read( a, n );
				c.Volume = Bin.U16( a, n + 16 );
				int nPlanes = a[n + 18], nPlaneArray = (int)Bin.U32( a, n + 20 );
				for( int p = 0; p < nPlanes; p++ ) {
					int m = nPlaneArray + p * 32;
					_Check( a, m, 32, "cell plane" );
					XbPlane Plane = new XbPlane();
					Plane.Normal = Vec3.Read( a, m );
					Plane.Point = Vec3.Read( a, m + 16 );
					c.Planes.Add( Plane );
				}
				Cells.Add( c );
			}

			int nNodes = Bin.U16( a, 10 ), nNodeArray = (int)Bin.U32( a, 12 );
			for( int i = 0; i < nNodes; i++ ) {
				int n = nNodeArray + i * 32;
				_Check( a, n, 32, "cell tree node" );
				Nodes.Add( new XbVisNode { Lo = Vec3.Read( a, n ), Hi = Vec3.Read( a, n + 12 ), Parent = Bin.U16( a, n + 24 ), Child1 = Bin.U16( a, n + 26 ), Child2 = Bin.U16( a, n + 28 ), Cell = Bin.U16( a, n + 30 ) } );
			}

			for( int i = 0; i < nLights; i++ ) {
				int n = nLightArray + i * 156;
				_Check( a, n, 156, "light" );
				Lights.Add( XbMesh.ReadLight( a, n ) );
			}
		}

		void _ReadInit( byte[] a ) {
			int nShapes = (int)Bin.U32( a, 0 );
			const int nBase = 16;		// Offsets are from the shape array
			for( int i = 0; i < nShapes; i++ ) {
				int n = nBase + i * 64;
				_Check( a, n, 64, "shape init" );
				XbShapeInit s = new XbShapeInit();
				s.Type = (int)Bin.U32( a, n );
				uint nShape = Bin.U32( a, n + 4 );
				s.Mtx = Mtx43.Read( a, n + 8, 12 );
				s.Parent = Bin.S32( a, n + 56 );
				uint nGameData = Bin.U32( a, n + 60 );
				if( nGameData != 0 ) {
					s.Data = GameData.Read( a, nBase + (int)nGameData );
				}
				int k = nBase + (int)nShape;
				switch( s.Type ) {
				case SHAPE_LINE:
					s.Length = Bin.F32( a, k );
					break;
				case SHAPE_SPLINE:
					int nPoints = (int)Bin.U32( a, k );
					s.Closed = Bin.U32( a, k + 4 ) != 0;
					int nPointArray = nBase + (int)Bin.U32( a, k + 8 );
					for( int p = 0; p < nPoints; p++ ) {
						s.Points.Add( Vec3.Read( a, nPointArray + p * 12 ) );
					}
					break;
				case SHAPE_BOX:
					s.DimX = Bin.F32( a, k ); s.DimY = Bin.F32( a, k + 4 ); s.DimZ = Bin.F32( a, k + 8 );
					break;
				case SHAPE_SPHERE:
					s.Radius = Bin.F32( a, k );
					break;
				case SHAPE_CYLINDER:
					s.Radius = Bin.F32( a, k ); s.DimY = Bin.F32( a, k + 4 );
					break;
				case SHAPE_MESH:
					_Check( a, k, 56, "mesh shape" );
					s.MeshName = Bin.Str( a, nBase + (int)Bin.U32( a, k ), 64 );
					for( int l = 0; l < 4; l++ ) {
						uint nName = Bin.U32( a, k + 4 + l * 4 );
						s.LightMaps[l] = nName != 0 ? Bin.Str( a, nBase + (int)nName, 64 ) : null;
						s.LightMapMotifs[l] = Bin.U16( a, k + 20 + l * 2 );
					}
					s.MeshInstFlags = Bin.U32( a, k + 28 );
					s.CullDist2 = Bin.F32( a, k + 32 );
					s.Tint = Vec3.Read( a, k + 36 );
					int nStreams = a[k + 48];
					int nStreamArray = nBase + (int)Bin.U32( a, k + 52 );
					for( int c = 0; c < nStreams; c++ ) {
						int m = nStreamArray + c * 8;
						int nVB = Bin.U16( a, m ), nColors = Bin.U16( a, m + 2 );
						int nColorArray = nBase + (int)Bin.U32( a, m + 4 );
						uint[] anColors = new uint[nColors];
						for( int x = 0; x < nColors; x++ ) {
							anColors[x] = Bin.U32( a, nColorArray + x * 4 );
						}
						s.ColorStreams.Add( new KeyValuePair<int, uint[]>( nVB, anColors ) );
					}
					break;
				}
				Shapes.Add( s );
			}
		}
	}
}
