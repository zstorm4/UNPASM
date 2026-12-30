//////////////////////////////////////////////////////////////////////////////////////
// DecompileWorld.cs - a compiled Xbox world back to the .wld (APE) pasm compiled it from.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// What pasm did (App/pasm2: ApeToWorldFile.cpp, KongToVisFile.cpp, PortalData.cpp,
// KongToWorldInitFile.cpp, utils.cpp), undone:
//
// - Geometry: each volume's mesh through the mesh decompiler (collision included), as
//   segments named after the volume (the Max node names, and pasm's clipping of triangles
//   at volume boundaries, aren't recoverable).  The shipped lightmaps are kept as an
//   extension pasm doesn't read: the name in the base layer's texture slot 9, the UVs in
//   each vertex's UV set 3 (Decompile.LIGHTMAP_SLOT / LIGHTMAP_UV_SET).
// - Lights: the world lights, plus an ambient light from the world's ambient color.
//   Lightmap-only lights weren't exported, so they're gone.  Fog from the world's fog.
// - Objects: the init's mesh shapes (CFWorldShapeMesh), flags back through the inverse of
//   utils_ConvertToMeshInitFlags(), user data back to "key=field,field" lines.  Each
//   instance's baked lighting (lightmaps, vertex color streams) goes to a side file.
// - Shapes: the other shapes; type by shape (point, sphere, box, cylinder, spline), as
//   pasm merged APE's kinds (camera/spawn/start points, room/arena/particle boxes, ...);
//   points named start* become start points.
// - Vis: each volume but pasm's own "slop" volume 0, its cells rebuilt as convex
//   polyhedra (points, edges, faces) from their bounding planes, cells pasm cut in two put
//   back together, and each pair checked as pasm checks it on load.  Portals pasm made itself
//   (flag 0x8000) are left to it again; the rest are written.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 Claude      Created.
// 12/11/26 Claude      Sphere / cylinder / box sizes are divided by their matrix rows' lengths: pasm scaled them twice.
// 12/11/26 Claude      One source for unpasm and lmtools: UNPASM_COLORDIAG, UNPASM_CELLDIAG and _IsAutoPortalByPlace behind LMTOOLS.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Unpasm {

	static class DecompileWorld {
		// APE shape types (ApeShapeType_e)...
		const uint APE_SPHERE = 0, APE_CYLINDER = 1, APE_BOX = 2, APE_SPAWN_POINT = 5, APE_START_POINT = 6, APE_SPLINE = 12;
		// Vis struct limits (ape_file_def.h)...
		const int MAX_CELLS = 16, MAX_FACES = 26, MAX_DEGREE = 6, MAX_POINTS = 156, MAX_EDGES = 79;

		// Set by the caller (worlds --recover): what LightFit / LightBlock read back from the shipped lightmaps.
		// Shapes (indices into the compiled world's shapes) left out of the bake (*nolmuse), and the lightmap-only
		// lights fitted to the lightmaps (pasm strips them)...
		public static HashSet<int> NoLMUse;
		// Shapes lit but casting no shadow ("#! noblock objNNN": object flag 0x10000, which the compiled master drops)...
		public static HashSet<int> NoBlock;
		public static List<ApeLight> ExtraLights;
		public static bool ExtraLightsFirst;		// (before the game's own lights and the ambient: "#! lmlights first")

		public class Result {
			public ApeFile Ape;
			public string InstanceLighting;
			public List<string> Warnings = new List<string>();
			public int ManualPortals, AutoPortals, Cells, CellsMerged, CellsMoved, ShapesSolved, ShapesNotSolved, PortalFaces, PortalFaceClashes, PortalsAuto4, PortalRects, CellsFit, CellsFitted, CellsFitLeft, VolsFit, VolsFitLeft, CellsGiven;
		}

		// The exact extraction rules of 12/23, each with its switch (lmtools worlds --no...: as before)...
		// CullNone (--nocullnone): an object's FMATH_MAX_FLOAT (1e30, "no cull distance") written as none, a real one as the float pasm squares back to it.
		public static bool CullNone = true;
		// ShapePre (--noshapepre): a box / sphere / cylinder / point's matrix and sizes from before pasm unitized them (PasmShape.cs).
		public static bool ShapePre = true;
		// PortalOrder (--noportalorder): the corners and first edge of the cell faces pasm makes its own portals of, from the compiled portals (_PortalFaces).
		// FacePoints (--nofacepoints): a cell face's point (ApeVisFaces_t Centroid, which pasm keeps as the plane's point: PortalData.cpp 45) the compiled plane's.
		public static bool PortalOrder = true, FacePoints = true;
		// FaceNormals (--nofacenormals): a cell face's normal the floats pasm's own unitizing turns into the compiled plane's (_NormalBefore).
		public static bool FaceNormals = true;
		// CellFit (--nocellfit): a cell's corners moved by float steps until pasm's arithmetic gives the compiled cell sphere, the box of
		// its cell tree node and its volume's sphere (PasmVis.Fit); off, the corners stay where three planes meet.
		public static bool CellFit = true;
		// (volumes whose cells a data file gives, "#! viscell": written as they are)...
		public static Dictionary<int, List<CellGeom>> VisCells;

		// A "#! viscell" line's cell, from its word n on...
		public static CellGeom CellOf( string[] a, int n ) {
			CellGeom g = new CellGeom();
			Func<string, Vec3> V = s => {
				// ("-0" kept: the .NET Framework reads it as 0, and pasm writes a plane's normal negated)
				float[] f = s.Split( ',' ).Select( x => x == "-0" ? -0.0f : float.Parse( x, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
				return new Vec3( f[0], f[1], f[2] );
			};
			string sPart = "";
			for( ; n < a.Length; n++ ) {
				if( a[n] == "points" || a[n] == "edges" || a[n] == "faces" ) { sPart = a[n]; continue; }
				if( sPart == "points" ) g.Pts.Add( V( a[n] ) );
				else if( sPart == "edges" ) {
					int[] e = a[n].Split( '-' ).Select( int.Parse ).ToArray();
					g.Edges.Add( new[] { e[0], e[1], e.Length - 2, e.Length > 2 ? e[2] : 0, e.Length > 3 ? e[3] : 0 } );
				} else if( sPart == "faces" ) {
					string[] p = a[n].Split( ':' );
					int[] anEdges = p[0].Split( ',' ).Select( int.Parse ).ToArray();
					// (its corners round: each edge's end that the next edge has not yet named)
					List<int> Ring = new List<int> { g.Edges[anEdges[0]][0], g.Edges[anEdges[0]][1] };
					for( int nAt = Ring[1]; Ring.Count < anEdges.Length; Ring.Add( nAt ) ) {
						int k = Array.FindIndex( anEdges, x => (g.Edges[x][0] == nAt && !Ring.Contains( g.Edges[x][1] )) || (g.Edges[x][1] == nAt && !Ring.Contains( g.Edges[x][0] )) );
						if( k < 0 ) throw new FormatException( "#! viscell: a face's edges do not go round" );
						nAt = g.Edges[anEdges[k]][0] == nAt ? g.Edges[anEdges[k]][1] : g.Edges[anEdges[k]][0];
					}
					g.Faces.Add( Ring.ToArray() ); g.FaceEdges.Add( anEdges ); g.Normals.Add( V( p[1] ) ); g.Centroids.Add( V( p[2] ) );
				} else throw new FormatException( "#! viscell: " + a[n] );
			}
			return g;
		}
		// PortalRects (--noportalrects): the longest edge of a face that has not four corners, of which pasm made a portal, written
		// the way the compiled portal runs (_PortalFaces' second part).
		public static bool PortalRects = true;

		// pasm: m_fCullDist2 = fCullDistance * fCullDistance where the distance is 1 or more, else FMATH_MAX_FLOAT
		// (KongToWorldInitFile.cpp 543): the float whose square rounds to the compiled value, where there is one...
		static float _CullDistance( float fDist2 ) {
			float f0 = (float)Math.Sqrt( fDist2 );
			foreach( int d in new[] { 0, 1, -1, 2, -2 } ) {
				float f = FBits.To( FBits.Of( f0 ) + d );
				if( f >= 1.0f && (float)((double)f * f) == fDist2 ) {
					return f;
				}
			}
			return f0;
		}

		static double _Dot( Vec3 a, Vec3 b ) { return (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z; }
		static Vec3 _Sub( Vec3 a, Vec3 b ) { return new Vec3( a.X - b.X, a.Y - b.Y, a.Z - b.Z ); }
		static Vec3 _Cross( Vec3 a, Vec3 b ) { return new Vec3( a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X ); }
		static Vec3 _Scale( Vec3 a, double f ) { return new Vec3( (float)(a.X * f), (float)(a.Y * f), (float)(a.Z * f) ); }
		static double _Len( Vec3 a ) { return Math.Sqrt( _Dot( a, a ) ); }
		// A compiled shape size back to its source size: divided by its matrix row's length (see Shape.Orientation)...
		static float _Unscale( float fSize, Vec3 Row ) { double f = _Len( Row ); return f > 1e-6 ? (float)(fSize / f) : fSize; }

		// A data file's lines name a volume's materials by their number and a material's triangles by their number and first corner
		// ("#! apetris -turn vol03 20 0,5,6"), as the decompiler numbered them when the files were made (12/18): that numbering is
		// part of the files' format, and what the object meshes' work changed since is left out while a world is read, or the edits
		// fall on other triangles (12/23: 30 worlds stopped at a triangle that was not there, 20 more were edited in the wrong
		// places without a word).  It decides nothing in the end: the "#! order" lines, and KindOrder, put the triangles and
		// materials in pasm's order after the edits.  An undrawn material's place could not be a volume's own in any case: pasm
		// makes one material of each kind over the whole world (ApeToKongFormat.cpp 505-560), and every volume takes them in that
		// order.  Returns what puts the switches back...
		static Action _DataFileRules() {
			bool bPlace = Decompile.CollOnlyPlace, bPacket = Decompile.CollOnlyPacketOrder, bInvert = Decompile.Invert, bFold = Decompile.FoldRepeats, bIndex = StripOrder.IndexCheck, bCopy = Decompile.CopyPlace, bLo = Decompile.LoPlace,
				bUse = UseOrder.On, bClimb = Decompile.FirstUseClimbOn, bShape = Decompile.ShapeCarry, bSib = Decompile.SiblingColl;
			int nX87 = NvStrip.X87;
			Decompile.CollOnlyPlace = Decompile.CollOnlyPacketOrder = Decompile.Invert = Decompile.FoldRepeats = Decompile.CopyPlace = Decompile.LoPlace = StripOrder.IndexCheck = false;
			UseOrder.On = Decompile.FirstUseClimbOn = Decompile.ShapeCarry = Decompile.SiblingColl = false;		// (UseOrder gave lists the searches leave other first corners: Factory 7 lists, Ruins 2 1)
			NvStrip.X87 = 0;
			return () => { Decompile.CollOnlyPlace = bPlace; Decompile.CollOnlyPacketOrder = bPacket; Decompile.Invert = bInvert; Decompile.FoldRepeats = bFold; StripOrder.IndexCheck = bIndex; Decompile.CopyPlace = bCopy; Decompile.LoPlace = bLo;
				UseOrder.On = bUse; Decompile.FirstUseClimbOn = bClimb; Decompile.ShapeCarry = bShape; Decompile.SiblingColl = bSib; NvStrip.X87 = nX87; };
		}

		public static Result World( XbWorld w, string sName ) {
			Result r = new Result();
			ApeFile f = new ApeFile();
			r.Ape = f;
			f.Name = sName;
			f.WorldFile = 1;

			// Geometry, by volume...
			Decompile.KeepLightMaps = true;
			Action Back = _DataFileRules();
			Decompile.WorldLightMapped = w.Meshes.Any( m => m.Materials.Any( x => x.LightMaps.Count > 0 ) );
			Decompile.VrFloor = Decompile.VrTests || Decompile.VrRule ? Decompile.WorldVrFloor( w ) : null;
			try {
				for( int m = 0; m < w.Meshes.Count; m++ ) {
					int nVolume = w.Volumes.FindIndex( v => v.WorldGeo == m );
					string sBase = nVolume >= 0 ? string.Format( "vol{0:D2}", nVolume ) : string.Format( "mesh{0:D2}", m );
					int nFirst = f.Segments.Count;
					Decompile.DecompileSegments( w.Meshes[m], f );
					if( w.Meshes[m].GameCube && nVolume >= 0 ) {
						_SnapToVolume( w, w.Volumes[nVolume], w.Meshes[m], f.Segments.Skip( nFirst ) );
					}
					for( int s = nFirst; s < f.Segments.Count; s++ ) {
						f.Segments[s].Name = s == nFirst && f.Segments.Count == nFirst + 1 ? sBase : sBase + "_" + (s - nFirst);
						f.Segments[s].Skinned = 0;
					}
					foreach( XbLight x in w.Meshes[m].Lights ) {
						f.Lights.Add( Decompile.Light( x, "" ) );
					}
				}
			} finally {
				Back();
				Decompile.KeepLightMaps = false;
			}

			// Lights, ambient, fog...
			foreach( XbLight x in w.Lights ) {
				f.Lights.Add( Decompile.Light( x, "" ) );
			}
			ApeLight Ambient = new ApeLight();
			Ambient.Name = "ambient";
			Ambient.Type = 3;
			Ambient.Color = w.Ambient;
			Ambient.Intensity = w.AmbientIntensity;
			Ambient.LightID = 0xffff;
			Ambient.CoronaTex = Ambient.PerPixelTex = Ambient.ParentBone = "";
			Ambient.Orientation = _Identity( new Vec3( 0, 0, 0 ) );
			f.Lights.Add( Ambient );
			if( ExtraLights != null ) f.Lights.InsertRange( ExtraLightsFirst ? 0 : f.Lights.Count, ExtraLights );
			if( w.FogStart != 0 || w.FogEnd != 0 ) {
				ApeFog Fog = new ApeFog();
				Fog.Start = w.FogStart;
				Fog.End = w.FogEnd;
				Fog.Density = 1;
				Fog.Color = new Vec3( w.FogMotif.R, w.FogMotif.G, w.FogMotif.B );
				Fog.MotifID = w.FogMotif.Motif;
				f.Fogs.Add( Fog );
			}

			// Objects (mesh shapes) first, then the other shapes, as pasm ordered them; parents remapped to that order...
			List<int> Order = Enumerable.Range( 0, w.Shapes.Count ).Where( i => w.Shapes[i].Type == XbWorld.SHAPE_MESH )
				.Concat( Enumerable.Range( 0, w.Shapes.Count ).Where( i => w.Shapes[i].Type != XbWorld.SHAPE_MESH ) ).ToList();
			int[] anNewIndex = new int[w.Shapes.Count];
			for( int i = 0; i < Order.Count; i++ ) {
				anNewIndex[Order[i]] = i;
			}
			StringBuilder Lighting = new StringBuilder();
			Lighting.AppendLine( "; Each placed object's baked lighting from the shipped " + sName + ", by its index in the .wld's objects." );
			Lighting.AppendLine( "; object <index> <mesh>: lightmaps <name>/<motif> ...; colors <VB index> <count> <ARGB hex ...>" );
			if( w.Meshes.Any( m => m.GameCube ) ) {
				Lighting.AppendLine( "; (a GameCube master: one list of colors an object, in the order of its GameCube mesh's own color array, not of a vertex buffer)" );
			}
			foreach( int i in Order ) {
				XbShapeInit s = w.Shapes[i];
				uint nParent = s.Parent >= 0 && s.Parent < w.Shapes.Count ? (uint)(anNewIndex[s.Parent] + 1) : 0;
				byte[] aUser = s.Data != null ? Encoding.ASCII.GetBytes( s.Data.ToUserProps() ) : new byte[0];
				if( s.Type == XbWorld.SHAPE_MESH ) {
					ApeObject o = new ApeObject();
					o.Name = s.MeshName;
					o.Orientation = s.Mtx;
					o.ParentIndex = nParent;
					o.Flags = _ObjectFlags( s.MeshInstFlags );
					if( NoLMUse != null && NoLMUse.Contains( i ) ) o.Flags |= 0x8000;		// left out of the bake (LightBlock)
					if( NoBlock != null && NoBlock.Contains( i ) ) o.Flags |= 0x10000;		// lit, but its triangles never block (pasm bRayTest)
					o.CullDistance = s.CullDist2 >= (CullNone ? 1.0e30f : 3.0e38f) || s.CullDist2 <= 0 ? 0 : CullNone ? _CullDistance( s.CullDist2 ) : (float)Math.Sqrt( s.CullDist2 );
					o.Tint = (o.Flags & 0x4000) != 0 ? s.Tint : new Vec3( 0, 0, 0 );
					o.UserData = aUser;
					int nIndex = f.Objects.Count;
					f.Objects.Add( o );
					if( s.LightMaps.Any( l => l != null ) || s.ColorStreams.Count > 0 ) {
						StringBuilder Line = new StringBuilder( string.Format( "object {0} {1}:", nIndex, s.MeshName ) );
						if( s.LightMaps.Any( l => l != null ) ) {
							Line.Append( " lightmaps" );
							for( int l = 0; l < 4; l++ ) {
								if( s.LightMaps[l] != null ) {
									Line.Append( ' ' ).Append( s.LightMaps[l] ).Append( '/' ).Append( s.LightMapMotifs[l] );
								}
							}
							Line.Append( ';' );
						}
						foreach( KeyValuePair<int, uint[]> c in s.ColorStreams ) {
							Line.Append( " colors " ).Append( c.Key ).Append( ' ' ).Append( c.Value.Length ).Append( ' ' );
							Line.Append( string.Join( " ", c.Value.Select( x => x.ToString( "x8" ) ) ) ).Append( ';' );
						}
						Lighting.AppendLine( Line.ToString() );
					}
					continue;
				}

				ApeShape Shape = new ApeShape();
				// pasm multiplies a sphere / cylinder / box's sizes by its matrix rows' lengths and then divides the matrix by the right
				// row's (KongToWorldInitFile.cpp 600-735, UnitizeWithUniformScale), so the compiled matrix keeps the up and front rows'
				// scale against the right row: the sizes are written divided by those lengths (_Unscale), or pasm applies them twice...
				Shape.Orientation = s.Mtx;
				Shape.ParentIndex = nParent;
				Shape.UserData = aUser;
				// (ShapePre: the matrix and sizes that pasm's own arithmetic turns into the compiled floats, PasmShape.cs; a
				// compiled matrix written back is unitized a second time.  Where none is found, as before)...
				float[] afSizes = s.Type == XbWorld.SHAPE_SPHERE ? new[] { s.Radius } : s.Type == XbWorld.SHAPE_CYLINDER ? new[] { s.Radius, s.DimY }
					: s.Type == XbWorld.SHAPE_BOX ? new[] { s.DimX, s.DimY, s.DimZ } : new float[0];
				float[] afSource = null;
				if( ShapePre && s.Type != XbWorld.SHAPE_SPLINE && s.Type != XbWorld.SHAPE_LINE ) {
					float[] afMtx = { s.Mtx.Right.X, s.Mtx.Right.Y, s.Mtx.Right.Z, s.Mtx.Up.X, s.Mtx.Up.Y, s.Mtx.Up.Z, s.Mtx.Front.X, s.Mtx.Front.Y, s.Mtx.Front.Z }, afMtxOut = new float[9];
					afSource = new float[afSizes.Length];
					if( PasmShape.Solve( afMtx, afSizes, new[] { PasmShape.ROW_RIGHT, PasmShape.ROW_UP, PasmShape.ROW_FRONT }, afMtxOut, afSource ) ) {
						Shape.Orientation.Right = new Vec3( afMtxOut[0], afMtxOut[1], afMtxOut[2] );
						Shape.Orientation.Up = new Vec3( afMtxOut[3], afMtxOut[4], afMtxOut[5] );
						Shape.Orientation.Front = new Vec3( afMtxOut[6], afMtxOut[7], afMtxOut[8] );
						r.ShapesSolved++;
					} else {
						afSource = null;
						r.ShapesNotSolved++;
					}
				}
				switch( s.Type ) {
				case XbWorld.SHAPE_SPHERE:
					Shape.Type = APE_SPHERE;
					Array.Copy( BitConverter.GetBytes( afSource != null ? afSource[0] : _Unscale( s.Radius, s.Mtx.Right ) ), 0, Shape.TypeData, 0, 4 );
					break;
				case XbWorld.SHAPE_CYLINDER:
					Shape.Type = APE_CYLINDER;
					Array.Copy( BitConverter.GetBytes( afSource != null ? afSource[0] : _Unscale( s.Radius, s.Mtx.Right ) ), 0, Shape.TypeData, 0, 4 );
					Array.Copy( BitConverter.GetBytes( afSource != null ? afSource[1] : _Unscale( s.DimY, s.Mtx.Up ) ), 0, Shape.TypeData, 4, 4 );
					break;
				case XbWorld.SHAPE_BOX:
					// ApeBoxShape_t: 4 unused bytes, then length (z), width (x), height (y)...
					Shape.Type = APE_BOX;
					Array.Copy( BitConverter.GetBytes( afSource != null ? afSource[2] : _Unscale( s.DimZ, s.Mtx.Front ) ), 0, Shape.TypeData, 4, 4 );
					Array.Copy( BitConverter.GetBytes( afSource != null ? afSource[0] : _Unscale( s.DimX, s.Mtx.Right ) ), 0, Shape.TypeData, 8, 4 );
					Array.Copy( BitConverter.GetBytes( afSource != null ? afSource[1] : _Unscale( s.DimY, s.Mtx.Up ) ), 0, Shape.TypeData, 12, 4 );
					break;
				case XbWorld.SHAPE_SPLINE:
				case XbWorld.SHAPE_LINE:
					// The points (ApeSplinePt_t) lead the user data; a line is a 2 point spline...
					List<Vec3> Points = s.Points;
					bool bClosed = s.Closed;
					if( s.Type == XbWorld.SHAPE_LINE ) {
						Points = new List<Vec3> { s.Mtx.Pos, new Vec3( s.Mtx.Pos.X + s.Mtx.Front.X * s.Length, s.Mtx.Pos.Y + s.Mtx.Front.Y * s.Length, s.Mtx.Pos.Z + s.Mtx.Front.Z * s.Length ) };
						bClosed = false;
					}
					Shape.Type = APE_SPLINE;
					Array.Copy( BitConverter.GetBytes( (uint)Points.Count ), 0, Shape.TypeData, 0, 4 );
					Array.Copy( BitConverter.GetBytes( bClosed ? 1u : 0u ), 0, Shape.TypeData, 4, 4 );
					Array.Copy( BitConverter.GetBytes( (uint)(bClosed ? Points.Count : Math.Max( 0, Points.Count - 1 )) ), 0, Shape.TypeData, 8, 4 );
					BinWriter Pts = new BinWriter();
					foreach( Vec3 p in Points ) {
						ApeIO.V3( Pts, p );
					}
					Pts.Bytes( aUser );
					Shape.UserData = Pts.ToArray();
					Shape.Orientation = _Identity( Points.Count > 0 ? Points[0] : s.Mtx.Pos );
					break;
				default:
					// A point: a start point if it's named like one, else a spawn point (pasm made both points)...
					bool bStart = s.Data != null && s.Data.Tables.Any( t => t.Key.Equals( "name", StringComparison.OrdinalIgnoreCase ) && t.Value.Count > 0 && t.Value[0].IsString && t.Value[0].Text.StartsWith( "start", StringComparison.OrdinalIgnoreCase ) );
					Shape.Type = bStart ? APE_START_POINT : APE_SPAWN_POINT;
					break;
				}
				f.Shapes.Add( Shape );
			}
			r.InstanceLighting = Lighting.ToString();
			if( r.ShapesNotSolved > 0 ) {
				r.Warnings.Add( string.Format( "{0} of {1} shapes' matrices written as compiled (no source matrix found that pasm unitizes to it)", r.ShapesNotSolved, r.ShapesSolved + r.ShapesNotSolved ) );
			}

			// Vis volumes (not pasm's slop volume 0) and the portals pasm didn't make...
			List<XbVisCell>[] aCells = new List<XbVisCell>[w.Volumes.Count];
			List<CellGeom>[] aGeoms = new List<CellGeom>[w.Volumes.Count];
			bool[] abAsCompiled = new bool[w.Volumes.Count];		// (the volume's cells are the compiled ones, one for one)
			for( int v = 1; v < w.Volumes.Count; v++ ) {
				XbVisVolume Volume = w.Volumes[v];
				if( VisCells != null && VisCells.ContainsKey( v ) ) {
					continue;		// (its geometry stays null through the steps below, which leave such a volume alone)
				}
				// (cells pasm cut in two where they crossed another volume's cell, put back together: written as two,
				// pasm auto-portals the face between them and finds both sides in this volume.  _MergeSplitCells)
				int nMerged;
				List<XbVisCell> Others = w.Cells.Where( ( c, i ) => i < Volume.CellFirst || i >= Volume.CellFirst + Volume.CellCount ).ToList();
				List<XbVisCell> Cells = _MergeSplitCells( w.Cells.Skip( Volume.CellFirst ).Take( Volume.CellCount ).ToList(), Others, out nMerged );
				r.CellsMerged += nMerged;
				// (every pair as pasm tests them on load: one it refuses is moved a few thousandths, _SettleCells)...
				aCells[v] = Cells;
				int nMovedBefore = r.CellsMoved;
				aGeoms[v] = _SettleCells( Cells, v, r );
				abAsCompiled[v] = nMerged == 0 && r.CellsMoved == nMovedBefore && Cells.Count == Volume.CellCount;
			}
			// (the faces pasm makes its own portals of: their corners and edge order from the compiled portals, _PortalFaces)
			HashSet<long> Held = new HashSet<long>();
			if( PortalOrder ) {
				_PortalFaces( w, aGeoms, r, Held );
			}
			// (the corners that give pasm's spheres and cell tree boxes: _FitCells)
			if( CellFit && w.Nodes.Count > 0 ) {
				_FitCells( w, aGeoms, abAsCompiled, Held, r );
			}
			for( int v = 1; VisCells != null && v < w.Volumes.Count; v++ ) {
				if( aGeoms[v] != null ) continue;
				aGeoms[v] = VisCells[v]; r.CellsGiven += aGeoms[v].Count;
				aCells[v] = aGeoms[v].Select( g => { XbVisCell c = new XbVisCell(); c.Volume = v; bool bBox; c.Sphere = PasmVis.CellSphere( g.Pts, out bBox ); return c; } ).ToList();
			}
			for( int v = 1; v < w.Volumes.Count; v++ ) {
				XbVisVolume Volume = w.Volumes[v];
				BinWriter W = new BinWriter();
				List<XbVisCell> Cells = aCells[v];
				List<CellGeom> Geoms = aGeoms[v];
				int nCells = Math.Min( MAX_CELLS, Cells.Count );
				if( Cells.Count > MAX_CELLS ) {
					r.Warnings.Add( string.Format( "volume {0}: {1} cells, the APE holds {2}", v, Cells.Count, MAX_CELLS ) );
				}
				W.U32( (uint)nCells );
				for( int c = 0; c < MAX_CELLS; c++ ) {
					if( c < nCells ) {
						_WriteCell( W, Geoms[c], Cells[c].Sphere, string.Format( "vol{0:D2}_cell{1}", v, c ), r.Warnings );
						r.Cells++;
					} else {
						W.Zeros( 4672 );
					}
				}
				W.F32( Volume.Sphere.Radius ); ApeIO.V3( W, Volume.Sphere.Pos );
				W.U32( (uint)Volume.Flags );
				W.Zeros( 16 );
				ApeRaw Raw = new ApeRaw();
				Raw.Bytes = W.ToArray();
				f.VisVolumes.Add( Raw );
			}
			for( int p = 0; p < w.Portals.Count; p++ ) {
				XbVisPortal Portal = w.Portals[p];
				if( _IsAutoPortal( w, Portal ) ) {
					r.AutoPortals++;
					continue;
				}
				r.ManualPortals++;
				f.VisPortals.Add( _PortalBytes( Portal, string.Format( "portal{0:D2}", p ) ) );
			}
			return r;
		}

		public class ColorResult {
			public int Vertices, FromMax, FromTriangle, FromFit, FromOther, FromNeighbor, FromMaterial, Unknown, Ambiguous;
			public int Checked, Brighter, ScenesRejected;	// Colors scenes proposed, those brighter than shipped (not taken), materials' other scenes refused
			public bool FlipV;
			public MaxColors Primary;
			public Dictionary<string, int> ByOther = new Dictionary<string, int>();	// Vertices placed by each other scene
			public string Baked;		// The shipped (baked) colors of the vertex radiosity vertices, for the side file
		}

		// A sibling scene answers for a material only when it knows this share of its vertices' coordinates...
		const float _OTHER_SCENE_SHARE = 0.5f;
		// ... and isn't used for it at all when more than this share of what it proposes is brighter than shipped...
		const float _OTHER_SCENE_MISFITS = 0.05f;

		// Vertex radiosity materials' vertex colors: pasm replaced their RGB with baked lighting (ApeToWorldFile.cpp;
		// alpha it kept).  The shipped colors go to a side file (the 3DS build can use them); the art's RGB comes back
		// from the level's .max scenes (by texture coordinate: MaxColors):
		//   1. the primary scene (the one named as the world, else the candidate knowing most of its coordinates);
		//   2. for what it can't place, the other candidates (a level's other versions: a newer scene can hold
		//      geometry added after the primary was saved), best first, each only for a material it knows at least
		//      half of;
		//   3. a vertex none places takes a placed one's color across one of its material's triangles (pasm's
		//      volume clipping makes vertices at new coordinates; the art colors are flat per object);
		//   4. then the color most of its material's placed vertices have.
		// Without any scene the baked colors stay.
		public static ColorResult RestoreArtColors( ApeFile f, MaxColors Primary, List<MaxColors> Candidates ) {
			ColorResult r = new ColorResult();
			StringBuilder Baked = new StringBuilder();
			Baked.AppendLine( "; The shipped (vertex radiosity) colors of these vertices: segment, vertex index, ARGB." );

			// Which vertices are vertex radiosity lit, by material, with the material's triangles...
			List<ApeSegment> Segs = new List<ApeSegment>();
			List<List<int>> Verts = new List<List<int>>();
			List<ApeMaterial> Materials = new List<ApeMaterial>();
			foreach( ApeSegment s in f.Segments ) {
				HashSet<int> Done = new HashSet<int>();
				foreach( ApeMaterial m in s.Materials.Where( x => ((x.Flags | x.Commands.Flags) & Decompile.MAT_VERT_RADIOSITY) != 0 ) ) {
					List<int> List = new List<int>();
					for( uint i = m.FirstIndex; i < m.FirstIndex + m.NumIndices; i++ ) {
						int v = (int)s.Indices[(int)i];
						if( Done.Add( v ) ) {
							List.Add( v );
							ApeVert x = s.Verts[v];
							Baked.AppendLine( string.Format( "{0} {1} {2:x2}{3:x2}{4:x2}{5:x2}", s.Name, v, (int)Math.Round( x.A * 255 ), (int)Math.Round( x.R * 255 ), (int)Math.Round( x.G * 255 ), (int)Math.Round( x.B * 255 ) ) );
						}
					}
					Segs.Add( s );
					Verts.Add( List );
					Materials.Add( m );
				}
			}
			r.Baked = Baked.ToString();
			r.Vertices = Verts.Sum( l => l.Count );
			List<MaxColors> Scenes = new List<MaxColors>();
			if( Primary != null ) Scenes.Add( Primary );
			Scenes.AddRange( (Candidates ?? new List<MaxColors>()).Where( c => c != Primary ) );
			if( Scenes.Count == 0 || r.Vertices == 0 ) {
				return r;
			}

			// Whether the exporter flipped V: whichever way more vertices are found (in every scene)...
			int nStraight = 0, nFlipped = 0;
			for( int nMat = 0; nMat < Verts.Count; nMat++ ) {
				foreach( int v in Verts[nMat] ) {
					ApeVert x = Segs[nMat].Verts[v];
					if( Scenes.Any( c => c.Known( x.U[0], x.V[0], false ) ) ) nStraight++;
					if( Scenes.Any( c => c.Known( x.U[0], x.V[0], true ) ) ) nFlipped++;
				}
			}
			r.FlipV = nFlipped > nStraight;
			Func<MaxColors, int, int, bool> Knows = ( c, nMat, v ) => c.Known( Segs[nMat].Verts[v].U[0], Segs[nMat].Verts[v].V[0], r.FlipV );

			// No scene named as the world: the candidate knowing the most of its coordinates is the primary...
			if( Primary == null ) {
				Primary = Scenes.OrderByDescending( c => Enumerable.Range( 0, Verts.Count ).Sum( nMat => Verts[nMat].Count( v => Knows( c, nMat, v ) ) ) ).First();
			}
			r.Primary = Primary;

			for( int nMat = 0; nMat < Verts.Count; nMat++ ) {
				ApeSegment s = Segs[nMat];
				List<int> List = Verts[nMat];
				Dictionary<int, uint> Found = new Dictionary<int, uint>();
				ApeMaterial Mat = Materials[nMat];
				// A scene's proposals for the material's vertices still unplaced (color, and how: 0 its coordinate, 1 its
				// whole triangle, 2 the one color at its coordinate that fits under the shipped color)...
				Func<MaxColors, Dictionary<int, KeyValuePair<uint, int>>> Propose = c => {
					Dictionary<int, KeyValuePair<uint, int>> Out = new Dictionary<int, KeyValuePair<uint, int>>();
					foreach( int v in List ) {
						if( Found.ContainsKey( v ) ) continue;
						ApeVert x = s.Verts[v];
						long nRGB = c.Find( x.U[0], x.V[0], r.FlipV );
						if( nRGB >= 0 ) {
							Out[v] = new KeyValuePair<uint, int>( (uint)nRGB, 0 );
						}
					}
					// Then by whole triangles: a vertex every matching triangle colors the same way...
					Dictionary<int, uint> Votes = new Dictionary<int, uint>();
					HashSet<int> Split = new HashSet<int>();
					float[] afU = new float[3], afV = new float[3];
					for( uint i = Mat.FirstIndex; i + 2 < Mat.FirstIndex + Mat.NumIndices; i += 3 ) {
						int[] an = { (int)s.Indices[(int)i], (int)s.Indices[(int)i + 1], (int)s.Indices[(int)i + 2] };
						if( an.All( v => Found.ContainsKey( v ) || Out.ContainsKey( v ) ) ) continue;
						for( int k = 0; k < 3; k++ ) {
							afU[k] = s.Verts[an[k]].U[0];
							afV[k] = s.Verts[an[k]].V[0];
						}
						long[] anRGB = c.FindTriangle( afU, afV, r.FlipV );
						if( anRGB == null ) continue;
						for( int k = 0; k < 3; k++ ) {
							int v = an[k];
							if( Found.ContainsKey( v ) || Out.ContainsKey( v ) ) continue;
							uint nVote;
							if( anRGB[k] < 0 || (Votes.TryGetValue( v, out nVote ) && nVote != (uint)anRGB[k]) ) {
								Split.Add( v );
							} else {
								Votes[v] = (uint)anRGB[k];
							}
						}
					}
					foreach( KeyValuePair<int, uint> p in Votes ) {
						if( !Split.Contains( p.Key ) ) {
							Out[p.Key] = new KeyValuePair<uint, int>( p.Value, 1 );
						}
					}
					// Then a coordinate with several colors, of which only one fits under the shipped color...
					foreach( int v in List ) {
						if( Found.ContainsKey( v ) || Out.ContainsKey( v ) ) continue;
						ApeVert x = s.Verts[v];
						List<uint> Fits = c.Colors( x.U[0], x.V[0], r.FlipV ).Where( n => _FitsUnder( n, x ) ).ToList();
						if( Fits.Count == 1 ) {
							Out[v] = new KeyValuePair<uint, int>( Fits[0], 2 );
						}
					}
					return Out;
				};
				// A scene's proposals taken, but none brighter than shipped; another scene's not at all when more than a
				// few are (it isn't this geometry: wewrresrc1t.max's orange where Research 2 shipped near black)...
				Action<MaxColors> Place = c => {
					Dictionary<int, KeyValuePair<uint, int>> Proposed = Propose( c );
					int nMisfits = Proposed.Count( p => !_FitsUnder( p.Value.Key, s.Verts[p.Key] ) );
					r.Checked += Proposed.Count;
					r.Brighter += nMisfits;
					if( c != Primary && nMisfits > Proposed.Count * _OTHER_SCENE_MISFITS ) {
						r.ScenesRejected++;
						return;
					}
					string sName = System.IO.Path.GetFileName( c.Path );
					foreach( KeyValuePair<int, KeyValuePair<uint, int>> p in Proposed ) {
						if( !_FitsUnder( p.Value.Key, s.Verts[p.Key] ) ) {
							continue;
						}
						Found[p.Key] = p.Value.Key;
						if( c != Primary ) {
							r.FromOther++;
							int n;
							r.ByOther[sName] = (r.ByOther.TryGetValue( sName, out n ) ? n : 0) + 1;
						} else if( p.Value.Value == 1 ) {
							r.FromTriangle++;
						} else if( p.Value.Value == 2 ) {
							r.FromFit++;
						} else {
							r.FromMax++;
						}
					}
				};
				Place( Primary );
				if( Found.Count < List.Count ) {
					int nNeed = (int)Math.Ceiling( List.Count * _OTHER_SCENE_SHARE );
					foreach( var c in Scenes.Where( c => c != Primary ).Select( c => new { Scene = c, Known = List.Count( v => Knows( c, nMat, v ) ) } ).Where( k => k.Known >= nNeed ).OrderByDescending( k => k.Known ) ) {
						Place( c.Scene );
						if( Found.Count == List.Count ) break;
					}
				}
				// (What's left that the primary knows, but with corners that disagree...)
				r.Ambiguous += List.Count( v => !Found.ContainsKey( v ) && Knows( Primary, nMat, v ) );

				// Across the material's triangles from placed vertices, until nothing changes...
				if( Found.Count > 0 && Found.Count < List.Count ) {
					bool bChanged = true;
					while( bChanged ) {
						bChanged = false;
						ApeMaterial m = Materials[nMat];
						for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
							int[] an = { (int)s.Indices[(int)i], (int)s.Indices[(int)i + 1], (int)s.Indices[(int)i + 2] };
							if( !an.Any( v => Found.ContainsKey( v ) ) ) continue;
							foreach( int v in an ) {
								if( Found.ContainsKey( v ) ) continue;
								// A placed corner's color that fits under this one's shipped color...
								int nFrom = Array.FindIndex( an, k => Found.ContainsKey( k ) && _FitsUnder( Found[k], s.Verts[v] ) );
								if( nFrom >= 0 ) {
									Found[v] = Found[an[nFrom]];
									r.FromNeighbor++;
									bChanged = true;
								}
							}
						}
					}
				}

				// The material's most usual color that fits under the vertex's shipped color, for the rest...
				List<uint> Usual = Found.Values.GroupBy( c => c ).OrderByDescending( g => g.Count() ).Select( g => g.Key ).ToList();
#if LMTOOLS
				if( Found.Count == 0 && Environment.GetEnvironmentVariable( "UNPASM_COLORDIAG" ) != null ) {
					ApeVert x0 = s.Verts[List[0]];
					Console.WriteLine( "  diag: {0}: {1} verts unplaced; first UV {2:F4},{3:F4} pos {4:F1},{5:F1},{6:F1}", Materials[nMat].Layers[0].Texnames[0], List.Count, x0.U[0], x0.V[0], x0.Pos.X, x0.Pos.Y, x0.Pos.Z );
				}
#endif
				foreach( int v in List ) {
					uint nRGB;
					if( !Found.TryGetValue( v, out nRGB ) ) {
						int nUsual = Usual.FindIndex( c => _FitsUnder( c, s.Verts[v] ) );
						if( nUsual < 0 ) {
							r.Unknown++;
							continue;
						}
						nRGB = Usual[nUsual];
						r.FromMaterial++;
					}
					ApeVert x = s.Verts[v];
					x.R = ((nRGB >> 16) & 0xff) / 255.0f;
					x.G = ((nRGB >> 8) & 0xff) / 255.0f;
					x.B = (nRGB & 0xff) / 255.0f;
				}
			}
			return r;
		}

		// Whether an art color can be under a shipped vertex radiosity color: pasm wrote clamp(light + art)
		// (Radiosity.cpp RenderVertexColors()), so no channel of the art is brighter than the shipped one, unless
		// that channel clamped (a step of rounding allowed)...
		const int _FIT_SLACK = 2;
		static bool _FitsUnder( uint nArt, ApeVert Shipped ) {
			int[] anShipped = { (int)Math.Round( Shipped.R * 255 ), (int)Math.Round( Shipped.G * 255 ), (int)Math.Round( Shipped.B * 255 ) };
			int[] anArt = { (int)((nArt >> 16) & 0xff), (int)((nArt >> 8) & 0xff), (int)(nArt & 0xff) };
			for( int i = 0; i < 3; i++ ) {
				if( anShipped[i] < 255 - _FIT_SLACK && anArt[i] > anShipped[i] + _FIT_SLACK ) {
					return false;
				}
			}
			return true;
		}

		static Mtx43 _Identity( Vec3 Pos ) {
			Mtx43 m;
			m.Right = new Vec3( 1, 0, 0 ); m.Up = new Vec3( 0, 1, 0 ); m.Front = new Vec3( 0, 0, 1 ); m.Pos = Pos;
			return m;
		}

		// FMESHINST_FLAG_* back to APE_OB_FLAG_* (utils_ConvertToMeshInitFlags())...
		static uint _ObjectFlags( uint n ) {
			uint o = 0;
			if( (n & 0x00000008) != 0 ) o |= 0x0001;		// STATIC
			if( (n & 0x00000040) != 0 ) o |= 0x0200 | 0x0001;	// LM (static only)
			if( (n & 0x00000080) != 0 ) o |= 0x0800 | 0x0001;	// VERT_RADIOSITY (static only)
			if( (n & 0x00000004) != 0 ) o |= 0x0002;		// POSTER_Y
			if( (n & 0x00008000) != 0 ) o |= 0x0040;		// POSTER_X
			if( (n & 0x00010000) != 0 ) o |= 0x0080;		// POSTER_Z
			if( (n & 0x00000800) != 0 ) o |= 0x0004;		// NOCOLLIDE -> NO_COLL
			if( (n & 0x00000030) == 0x30 ) o |= 0x0010;	// NOLIGHT
			if( (n & 0x00000002) != 0 ) o |= 0x0100;		// DONT_DRAW -> NO_DRAW
			if( (n & 0x00000100) != 0 ) o |= 0x0400;		// LIGHT_PER_PIXEL -> PER_PIXEL
			if( (n & 0x00400000) != 0 ) o |= 0x1000;		// ACCEPT_SHADOWS
			if( (n & 0x00200000) != 0 ) o |= 0x2000;		// CAST_SHADOWS
			if( (n & 0x00800000) != 0 ) o |= 0x4000;		// TINT
			return o;
		}

		// A portal pasm made carries FVIS_PORTAL_FLAG_AUTOPORTAL (0x8000, fvis.h: "created by PASM"); every other one was
		// placed in the source and is written back.  (Until 11/19 this was judged by place, a portal on a plane of a cell
		// of each volume, which also took most placed portals, doorways on a shared face, for pasm's: Reactor 2 lost all
		// 29 and compiled 7 portals short.  Retail: 1800 pasm's, 377 placed.)  _IsAutoPortalByPlace is the old test...
		static bool _IsAutoPortal( XbWorld w, XbVisPortal Portal ) {
			return (Portal.Flags & 0x8000) != 0;
#if LMTOOLS
		}

		static bool _IsAutoPortalByPlace( XbWorld w, XbVisPortal Portal ) {
			if( Portal.Volume[0] >= w.Volumes.Count || Portal.Volume[1] >= w.Volumes.Count || (Portal.Flags & 0x002e) != 0 ) {
				return false;		// To nowhere, or a mirror / one-way / antiportal: placed by hand
			}
			for( int k = 0; k < 2; k++ ) {
				XbVisVolume Volume = w.Volumes[Portal.Volume[k]];
				bool bOnFace = false;
				for( int c = Volume.CellFirst; c < Volume.CellFirst + Volume.CellCount && !bOnFace; c++ ) {
					foreach( XbPlane Plane in w.Cells[c].Planes ) {
						double fScale = Math.Max( 1.0, w.Cells[c].Sphere.Radius );
						bool bAll = true;
						for( int i = 0; i < Portal.VertCount && bAll; i++ ) {
							bAll = Math.Abs( _Dot( _Sub( Portal.Verts[i], Plane.Point ), Plane.Normal ) ) < 0.01 * fScale;
						}
						if( bAll ) {
							bOnFace = true;
							break;
						}
					}
				}
				if( !bOnFace ) {
					return false;
				}
			}
			return true;
#endif
		}

		// The faces pasm makes its own portals of.  A portal pasm made between two volumes (FVIS_PORTAL_FLAG_AUTOPORTAL) is a
		// face of one of their cells (PortalData.cpp CPortalData_Portal::Create( face ), from ClipOverlappingVols): a face
		// of four corners gives them as its edges first name them (CPortalData_Face::GetPtList: the first edge's two points
		// in the edge's own order, then each later edge's new point; the last two exchanged where that order does not go
		// round), the normal from the first three.  1,796 of retail's 1,800 are that: their normals are the cross product
		// of their own corners, float for float.  So a compiled portal holds four of a cell's corners as the source had
		// them, and which edge of the face came first and which way it ran (3ds Max's MNMesh edge: the exporter wrote
		// v1, v2 as Max had them, ProcessNode.cpp 968).  Here each such portal is laid on the four-cornered faces of its
		// two volumes' cells that it covers: the face's corners take the portal's floats (the cell rebuilt from its planes
		// has them a few float steps off), its edges start at the portal's first two corners, in the portal's order...
		static void _PortalFaces( XbWorld w, List<CellGeom>[] aGeoms, Result r, HashSet<long> Set ) {
			const double EPS = 0.02;
			int nAuto = 0, nClash = 0;
			HashSet<XbVisPortal> Placed = new HashSet<XbVisPortal>();
			// (first on the faces of each portal's lower volume, whose face pasm takes where both volumes' cover it; then the
			// portals left, on the other volume's: the smaller face, which is not the whole of the lower one's)
			for( int nPass = 0; nPass < 2; nPass++ ) {
				foreach( XbVisPortal Portal in w.Portals ) {
					if( !_IsAutoPortal( w, Portal ) || Portal.VertCount != 4 || Placed.Contains( Portal ) ) {
						continue;			// (on a face of its lower volume: that is the face pasm makes it of, ClipOverlappingVols asks rVol1's first)
					}
					if( nPass == 0 ) nAuto++;
					bool bAny = false;
					int nLow = Math.Min( Portal.Volume[0], Portal.Volume[1] );
					foreach( int v in Portal.Volume.Distinct() ) {
						// (a volume the data file gives has its portals' corners already: only asked whether one of its faces is the portal's)
						bool bGiven = VisCells != null && VisCells.ContainsKey( v );
						if( v < 1 || v >= aGeoms.Length || (aGeoms[v] == null && !bGiven) || (v == nLow) != (nPass == 0) ) {
							continue;
						}
						List<CellGeom> Geoms = bGiven ? VisCells[v] : aGeoms[v];
						for( int c = 0; c < Geoms.Count; c++ ) {
							CellGeom g = Geoms[c];
							for( int f = 0; f < g.Faces.Count; f++ ) {
								int[] anFace = g.Faces[f];
								if( anFace.Length != 4 ) {
									continue;
								}
								// (each portal corner on its own corner of the face)
								int[] anAt = new int[4];
								bool bAll = true;
								for( int i = 0; i < 4 && bAll; i++ ) {
									anAt[i] = -1;
									for( int k = 0; k < 4; k++ ) {
										if( _Len( _Sub( g.Pts[anFace[k]], Portal.Verts[i] ) ) < EPS && !anAt.Take( i ).Contains( k ) ) {
											anAt[i] = k;
											break;
										}
									}
									bAll = anAt[i] >= 0;
								}
								// (and going round it, either way: the four in the face's order or against it)
								if( !bAll || !((anAt[1] - anAt[0] + 4) % 4 == 1 ? (anAt[2] - anAt[1] + 4) % 4 == 1 && (anAt[3] - anAt[2] + 4) % 4 == 1
										: (anAt[1] - anAt[0] + 4) % 4 == 3 && (anAt[2] - anAt[1] + 4) % 4 == 3 && (anAt[3] - anAt[2] + 4) % 4 == 3) ) {
									continue;
								}
								bAny = true;
								if( bGiven ) continue;
								long nCell = (long)v << 40 | (long)c << 20;
								for( int i = 0; i < 4; i++ ) {
									if( Set.Add( nCell | (uint)anFace[anAt[i]] ) ) {
										g.Pts[anFace[anAt[i]]] = Portal.Verts[i];
									}
								}
								// (the face's edges from the one between the portal's first two corners on, the way the face
								// goes round; that edge's own two points in the portal's order)
								bool bWith = (anAt[1] - anAt[0] + 4) % 4 == 1;
								int nFirst = bWith ? anAt[0] : anAt[1];
								int[] anEdges = g.FaceEdges[f], anNewFace = new int[4], anNewEdges = new int[4];
								for( int i = 0; i < 4; i++ ) {
									anNewFace[i] = anFace[(nFirst + i) % 4];
									anNewEdges[i] = anEdges[(nFirst + i) % 4];
								}
								g.Faces[f] = anNewFace;
								g.FaceEdges[f] = anNewEdges;
								int[] anEdge = g.Edges[anNewEdges[0]];
								int a = anFace[anAt[0]], b = anFace[anAt[1]];
								if( !Set.Add( nCell | 1L << 19 | (uint)anNewEdges[0] ) && (anEdge[0] != a || anEdge[1] != b) ) {
									nClash++;			// (already the first edge of another portal's face, the other way)
								} else {
									anEdge[0] = a; anEdge[1] = b;
								}
							}
						}
					}
					if( bAny ) Placed.Add( Portal );
				}
			}
			r.PortalFaces = Placed.Count; r.PortalFaceClashes = nClash; r.PortalsAuto4 = nAuto;
			// A portal pasm made of a face that has not four corners is the face's rectangle along its longest edge
			// (CPortalData_Portal::Create: up = the edge's first point less its second, corner 0 then corner 1 along up): which
			// way that edge runs says at which corner the portal starts.  The portals left (Comm 1's two on five-cornered faces,
			// City 1's and City 2's on a triangle) are laid on the faces they box, and the longest edge of each is written the way
			// the compiled portal runs.  Its floats still come out of pasm's own matrix arithmetic, a step or two off...
			if( !PortalRects ) {
				return;
			}
			foreach( XbVisPortal Portal in w.Portals ) {
				if( !_IsAutoPortal( w, Portal ) || Portal.VertCount != 4 || Placed.Contains( Portal ) ) {
					continue;
				}
				Vec3 Up = _Sub( Portal.Verts[1], Portal.Verts[0] ), Right = _Sub( Portal.Verts[3], Portal.Verts[0] );
				double fUp = _Len( Up ), fRight = _Len( Right );
				if( fUp < EPS || fRight < EPS ) {
					continue;
				}
				bool bAny = false;
				foreach( int v in Portal.Volume.Distinct() ) {
					if( v < 1 || v >= aGeoms.Length || aGeoms[v] == null ) {
						continue;
					}
					for( int c = 0; c < aGeoms[v].Count; c++ ) {
						CellGeom g = aGeoms[v][c];
						for( int f = 0; f < g.Faces.Count; f++ ) {
							int[] anFace = g.Faces[f];
							if( anFace.Length == 4 || Math.Abs( Math.Abs( _Dot( g.Normals[f], Portal.Normal ) ) - 1 ) > 1e-3 ) {
								continue;
							}
							// (the face's corners in the portal's plane, and their spans along up and right the portal's sides)
							double fLoU = double.MaxValue, fHiU = double.MinValue, fLoR = double.MaxValue, fHiR = double.MinValue, fOff = 0;
							foreach( int i in anFace ) {
								Vec3 d = _Sub( g.Pts[i], Portal.Verts[0] );
								double u = _Dot( d, Up ) / fUp, x = _Dot( d, Right ) / fRight;
								fLoU = Math.Min( fLoU, u ); fHiU = Math.Max( fHiU, u ); fLoR = Math.Min( fLoR, x ); fHiR = Math.Max( fHiR, x );
								fOff = Math.Max( fOff, Math.Abs( _Dot( d, Portal.Normal ) ) );
							}
							if( fOff > EPS || Math.Abs( fLoU ) > EPS || Math.Abs( fHiU - fUp ) > EPS || Math.Abs( fLoR ) > EPS || Math.Abs( fHiR - fRight ) > EPS ) {
								continue;
							}
							// (GetLongestEdge: the first of the longest)
							int nLongest = -1; double fLongest = 0;
							foreach( int e in g.FaceEdges[f] ) {
								double fLen = _Len( _Sub( g.Pts[g.Edges[e][0]], g.Pts[g.Edges[e][1]] ) );
								if( fLen > fLongest ) { fLongest = fLen; nLongest = e; }
							}
							if( nLongest < 0 ) {
								continue;
							}
							int[] anEdge = g.Edges[nLongest];
							double fAlong = _Dot( _Sub( g.Pts[anEdge[0]], g.Pts[anEdge[1]] ), Up ) / fUp;
							if( Math.Abs( Math.Abs( fAlong ) - fLongest ) > EPS ) {
								continue;			// (the longest edge is not the portal's up: not this face's rectangle)
							}
							bAny = true;
							if( fAlong < 0 ) {
								if( Set.Contains( (long)v << 40 | (long)c << 20 | 1L << 19 | (uint)nLongest ) ) {
									r.PortalFaceClashes++;		// (the first edge of a four-cornered portal face, which runs the other way)
								} else {
									int n = anEdge[0]; anEdge[0] = anEdge[1]; anEdge[1] = n;
								}
							}
						}
					}
				}
				if( bAny ) r.PortalRects++;
			}
		}

		// The cells' corners that pasm's arithmetic turns into the compiled spheres and boxes (PasmVis.cs).  pasm computes a
		// cell's sphere, its box in the cell tree and its volume's sphere from the corner points; rebuilt where three planes
		// meet they are a few float steps off, and so is everything made of them.  Each cell of a volume whose cells are the
		// compiled ones gets its target: the compiled cell sphere; the sides of its box that the cell tree tells (the node
		// that holds the cell has the box of the cell and of the node's children: a side the children do not reach is the
		// cell's own, the others it may not pass); and, for the cell with the volume's furthest corner, the volume's radius
		// (its centre is the cells' centres averaged, checked first).  Corners held by a portal (Held) stay...
		static void _FitCells( XbWorld w, List<CellGeom>[] aGeoms, bool[] abAsCompiled, HashSet<long> Held, Result r ) {
			XbVisNode[] aNodeOf = new XbVisNode[w.Cells.Count];
			foreach( XbVisNode n in w.Nodes ) {
				if( n.Cell < aNodeOf.Length ) aNodeOf[n.Cell] = n;
			}
			for( int v = 1; v < w.Volumes.Count; v++ ) {
				if( !abAsCompiled[v] || aGeoms[v] == null || aGeoms[v].Count == 0 ) {
					continue;
				}
				XbVisVolume Volume = w.Volumes[v];
				int nCells = aGeoms[v].Count;
				PasmVis.Target[] aT = new PasmVis.Target[nCells];
				bool[][] aabHeld = new bool[nCells][];
				bool[] abFit = new bool[nCells], abNear = new bool[nCells];
				for( int c = 0; c < nCells; c++ ) {
					XbVisCell Cell = w.Cells[Volume.CellFirst + c];
					PasmVis.Target t = aT[c] = new PasmVis.Target();
					t.Sphere = Cell.Sphere;
					XbVisNode n = aNodeOf[Volume.CellFirst + c];
					if( n != null ) {
						for( int a = 0; a < 3; a++ ) {
							// (a side of the node's box the children stop short of is this cell's)
							// (a side at zero has the sign of the last cell that reaches it, PasmVis.Box: where that is not the
							// children's, the side is this cell's as well)
							bool bLo = true, bHi = true;
							foreach( int nChild in new[] { n.Child1, n.Child2 } ) {
								if( nChild >= w.Nodes.Count ) continue;
								if( _Axis( w.Nodes[nChild].Lo, a ) <= _Axis( n.Lo, a ) ) bLo = false;
								if( _Axis( w.Nodes[nChild].Hi, a ) >= _Axis( n.Hi, a ) ) bHi = false;
							}
							if( !bLo && _Axis( n.Lo, a ) == 0 && _ZeroSide( w, aNodeOf, n, a, false, false ) != FBits.Of( _Axis( n.Lo, a ) ) ) bLo = true;
							if( !bHi && _Axis( n.Hi, a ) == 0 && _ZeroSide( w, aNodeOf, n, a, true, false ) != FBits.Of( _Axis( n.Hi, a ) ) ) bHi = true;
							// (and a side the rebuilt cell has within a few float steps of the node's: the cell's wall is the wall of
							// the cell that gives the node its side, the same plane in the source; City 2's vol07 and vol12 hold the
							// same box, and pasm files both on one side of a node only if their boxes' centres are equal)
							Vec3 lo, hi;
							PasmVis.Box( aGeoms[v][c].Pts, out lo, out hi );
							t.Lo[a] = _Axis( n.Lo, a ); t.Hi[a] = _Axis( n.Hi, a );
							t.BoundLo[a] = !bLo; t.BoundHi[a] = !bHi;
							if( !bLo && PasmVis.Steps( _Axis( lo, a ), _Axis( n.Lo, a ) ) <= NEAR_SIDE ) { bLo = true; abNear[c] = true; }
							if( !bHi && PasmVis.Steps( _Axis( hi, a ), _Axis( n.Hi, a ) ) <= NEAR_SIDE ) { bHi = true; abNear[c] = true; }
							t.HasLo[a] = bLo; t.HasHi[a] = bHi;
						}
					}
					aabHeld[c] = Enumerable.Range( 0, aGeoms[v][c].Pts.Count ).Select( i => Held.Contains( (long)v << 40 | (long)c << 20 | (uint)i ) ).ToArray();
				}
				// (the volume's sphere: with one cell it is that cell's centre and furthest corner, asked with the cell's own)
				Vec3 VolC = PasmVis.VolCentre( Enumerable.Range( 0, nCells ).Select( c => w.Cells[Volume.CellFirst + c].Sphere ) );
				bool bVol = _SameBits( VolC, Volume.Sphere.Pos );
				if( bVol && nCells == 1 ) {
					aT[0].HasVol = true; aT[0].VolC = VolC; aT[0].VolR = Volume.Sphere.Radius;
				}
				for( int c = 0; c < nCells; c++ ) {
					r.CellsFit++;
					long nBefore = PasmVis.Cost( aGeoms[v][c].Pts, aT[c] );
					abFit[c] = _FitCell( aGeoms[v], c, aabHeld[c], aT[c], v * 64 + c );
					if( !abFit[c] && abNear[c] ) {
						// (the near sides are then not the node's: only held under them)
						for( int a = 0; a < 3; a++ ) {
							if( aT[c].BoundLo[a] ) aT[c].HasLo[a] = false;
							if( aT[c].BoundHi[a] ) aT[c].HasHi[a] = false;
						}
						abFit[c] = _FitCell( aGeoms[v], c, aabHeld[c], aT[c], v * 64 + c );
					}
					if( !abFit[c] && aT[c].HasVol ) {
						// (without the volume's radius then: the cell's own sphere and box at least)
						aT[c].HasVol = false;
						abFit[c] = _FitCell( aGeoms[v], c, aabHeld[c], aT[c], v * 64 + c );
						bVol = false;
					}
					if( !abFit[c] ) r.CellsFitLeft++; else if( nBefore != 0 ) r.CellsFitted++;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_CELLDIAG" ) == "1" && !abFit[c] ) Console.Error.WriteLine( "cellfit: vol{0:D2}_cell{1} left ({2} corners, {3} held, {4} steps off)", v, c, aGeoms[v][c].Pts.Count, aabHeld[c].Count( b => b ), nBefore );
#endif
				}
				r.VolsFit++;
				if( bVol && nCells > 1 ) {
					// (the cell whose corner is furthest from the volume's centre gives the radius: where it is not the compiled
					// one, each cell in turn, furthest first, with the others' as they are)
					float[] afMag2 = Enumerable.Range( 0, nCells ).Select( c => PasmVis.Furthest2( aGeoms[v][c].Pts, VolC, 0 ) ).ToArray();
					bVol = FBits.Of( PasmVis.AcuSqrt( afMag2.Max() ) ) == FBits.Of( Volume.Sphere.Radius );
					foreach( int c in Enumerable.Range( 0, nCells ).OrderByDescending( c => afMag2[c] ).Take( 4 ) ) {
						if( bVol || !abFit[c] ) break;
						aT[c].HasVol = true; aT[c].VolC = VolC; aT[c].VolR = Volume.Sphere.Radius;
						aT[c].OtherMag2 = Enumerable.Range( 0, nCells ).Where( x => x != c ).Select( x => afMag2[x] ).DefaultIfEmpty( 0 ).Max();
						bVol = _FitCell( aGeoms[v], c, aabHeld[c], aT[c], v * 64 + c + 7919 );
						aT[c].HasVol = false;
					}
				}
				if( !bVol ) r.VolsFitLeft++;
			}
		}

		static float _Axis( Vec3 p, int a ) { return a == 0 ? p.X : a == 1 ? p.Y : p.Z; }
		const int NEAR_SIDE = 4;

		// The bits (0 or -0) of a node's box side at zero as its children alone give it: the side of the child whose last cell
		// reaching it comes later in the cell array (a node's box is taken over its cells in their order, the later of two equal
		// sides kept).  A cell held by a node reaches the side where no child does; bOwn: with the node's own cell counted
		// where the node's sign is not its children's.  _LastZero: that cell's index, -1 none...
		static int _LastZero( XbWorld w, XbVisNode n, int a, bool bHi, out int nBits ) {
			int nLast = -1;
			nBits = 0;
			foreach( int nChild in new[] { n.Child1, n.Child2 } ) {
				if( nChild >= w.Nodes.Count ) continue;
				XbVisNode c = w.Nodes[nChild];
				if( _Axis( bHi ? c.Hi : c.Lo, a ) != 0 ) continue;
				int nChildBits, nCell = _LastZero( w, c, a, bHi, out nChildBits );
				if( nCell > nLast ) { nLast = nCell; nBits = FBits.Of( _Axis( bHi ? c.Hi : c.Lo, a ) ); }
			}
			int nNode = FBits.Of( _Axis( bHi ? n.Hi : n.Lo, a ) );
			if( n.Cell < w.Cells.Count && (nLast < 0 || nBits != nNode) ) { nLast = Math.Max( nLast, n.Cell ); nBits = nNode; }
			return nLast;
		}
		static int _ZeroSide( XbWorld w, XbVisNode[] aNodeOf, XbVisNode n, int a, bool bHi, bool bOwn ) {
			int nLast = -1, nBits = 0;
			foreach( int nChild in new[] { n.Child1, n.Child2 } ) {
				if( nChild >= w.Nodes.Count ) continue;
				XbVisNode c = w.Nodes[nChild];
				if( _Axis( bHi ? c.Hi : c.Lo, a ) != 0 ) continue;
				int nChildBits, nCell = _LastZero( w, c, a, bHi, out nChildBits );
				if( nCell > nLast ) { nLast = nCell; nBits = FBits.Of( _Axis( bHi ? c.Hi : c.Lo, a ) ); }
			}
			return nBits;
		}

		// One cell's corners fitted; kept only if pasm still takes the cell with the volume's others (PasmCells.Intersect, as
		// _SettleCells left them)...
		static bool _FitCell( List<CellGeom> Geoms, int c, bool[] abHeld, PasmVis.Target t, int nSeed ) {
			CellGeom g = Geoms[c];
			List<Vec3> Was = new List<Vec3>( g.Pts );
			bool[] abWas = (bool[])abHeld.Clone();
			int[] anOrder = new int[g.Pts.Count];
			if( !PasmVis.Fit( g.Pts, abHeld, t, nSeed, anOrder ) ) {
				return false;
			}
			for( int x = 0; x < Geoms.Count; x++ ) {
				if( x != c && PasmCells.Intersect( Geoms[Math.Min( x, c )], Geoms[Math.Max( x, c )] ) < 0 ) {
					for( int i = 0; i < Was.Count; i++ ) { g.Pts[i] = Was[i]; abHeld[i] = abWas[i]; }
					return false;
				}
			}
			// (the corners in their new order: the edges and faces name them by their new places)
			int[] anNew = new int[anOrder.Length];
			for( int i = 0; i < anOrder.Length; i++ ) anNew[anOrder[i]] = i;
			foreach( int[] e in g.Edges ) { e[0] = anNew[e[0]]; e[1] = anNew[e[1]]; }
			foreach( int[] f in g.Faces ) for( int i = 0; i < f.Length; i++ ) f[i] = anNew[f[i]];
			return true;
		}

		// ApeVisPortal_t (124 bytes)...
		static ApeRaw _PortalBytes( XbVisPortal Portal, string sName ) {
			BinWriter W = new BinWriter();
			W.Str( sName, 32 );
			Vec3 Centroid = new Vec3( 0, 0, 0 );
			for( int i = 0; i < 4; i++ ) {
				Vec3 v = Portal.Verts[Math.Min( i, Math.Max( 0, Portal.VertCount - 1 ) )];
				ApeIO.V3( W, v );
			}
			for( int i = 0; i < Portal.VertCount; i++ ) {
				Centroid = new Vec3( Centroid.X + Portal.Verts[i].X / Portal.VertCount, Centroid.Y + Portal.Verts[i].Y / Portal.VertCount, Centroid.Z + Portal.Verts[i].Z / Portal.VertCount );
			}
			ApeIO.V3( W, Portal.Normal );
			ApeIO.V3( W, Centroid );
			uint nFlags = 0;
			if( (Portal.Flags & 0x0002) != 0 ) nFlags |= 0x1;							// MIRROR
			if( (Portal.Flags & 0x0010) != 0 && (Portal.Flags & 0x0040) == 0 ) nFlags |= 0x2;	// SOUND_ONLY
			if( (Portal.Flags & 0x0008) != 0 && (Portal.Flags & 0x0002) == 0 ) nFlags |= 0x4;	// ONE_WAY
			if( (Portal.Flags & 0x0020) != 0 ) nFlags |= 0x8;							// ANTI
			W.U32( nFlags );
			W.Zeros( 16 );
			ApeRaw Raw = new ApeRaw();
			Raw.Bytes = W.ToArray();
			return Raw;
		}

		// A volume's cells with every pair pasm split put back together.  pasm (PortalData.cpp ClipOverlappingVols) cuts a
		// cell that crosses another volume's cell along that cell's face and keeps the outside piece, and the inside piece
		// too when it is deep enough ("Clipped Cell", overlapping the other volume); the master holds the pieces.  Two
		// cells of one volume are pieces of one when each has a bounding plane the other has facing the other way, their
		// faces on it are the same polygon, and every corner of both lies inside all their other planes (their union is
		// convex), and one of them lies inside a cell of another volume that has that plane too (pasm's cut; the
		// designers' own multi-cell volumes stay as they are): the merged cell is bounded by the other planes of both...
		static List<XbVisCell> _MergeSplitCells( List<XbVisCell> Cells, List<XbVisCell> OtherVolumes, out int nMerged ) {
			nMerged = 0;
			List<XbVisCell> List = new List<XbVisCell>( Cells );
			// (the inside piece: on the inner side of that cell's plane, overlapping the cell; it may reach past it)...
			Func<XbVisCell, XbPlane, bool> CutBy = ( Piece, Plane ) => {
				List<Vec3> Pts = _CellCorners( Piece );
				Vec3 lo = new Vec3( Pts.Min( p => p.X ), Pts.Min( p => p.Y ), Pts.Min( p => p.Z ) ), hi = new Vec3( Pts.Max( p => p.X ), Pts.Max( p => p.Y ), Pts.Max( p => p.Z ) );
				// (and the cell it was cut against the larger: a small cell cut on that plane itself, City 3's guard box
				// across two designers' cells of the hall, is not what cut them)...
				double fPiece = _Len( _Sub( hi, lo ) );
				return OtherVolumes.Any( o => o.Planes.Any( q => _Dot( q.Normal, Plane.Normal ) > 0.9999 && Math.Abs( _Dot( _Sub( q.Point, Plane.Point ), q.Normal ) ) < 0.01 &&
						Pts.All( p => _Dot( _Sub( p, q.Point ), q.Normal ) > -0.01 ) ) &&
					_BoxDiag( _CellCorners( o ) ) > fPiece && _BoxesOverlap( lo, hi, _CellCorners( o ) ) );
			};
			bool bAgain = true;
			while( bAgain ) {
				bAgain = false;
				for( int i = 0; i < List.Count && !bAgain; i++ ) {
					for( int j = i + 1; j < List.Count && !bAgain; j++ ) {
						XbVisCell m = _MergeCells( List[i], List[j], CutBy );
						if( m != null ) {
							List[i] = m;
							List.RemoveAt( j );
							nMerged++;
							bAgain = true;
						}
					}
				}
			}
			return List;
		}

		static double _BoxDiag( List<Vec3> Pts ) {
			if( Pts.Count == 0 ) return 0;
			return _Len( new Vec3( Pts.Max( p => p.X ) - Pts.Min( p => p.X ), Pts.Max( p => p.Y ) - Pts.Min( p => p.Y ), Pts.Max( p => p.Z ) - Pts.Min( p => p.Z ) ) );
		}

		static bool _BoxesOverlap( Vec3 lo, Vec3 hi, List<Vec3> Pts ) {
			if( Pts.Count == 0 ) return false;
			return Pts.Min( p => p.X ) < hi.X - 0.01 && Pts.Max( p => p.X ) > lo.X + 0.01 && Pts.Min( p => p.Y ) < hi.Y - 0.01 && Pts.Max( p => p.Y ) > lo.Y + 0.01 &&
				Pts.Min( p => p.Z ) < hi.Z - 0.01 && Pts.Max( p => p.Z ) > lo.Z + 0.01;
		}

		static XbVisCell _MergeCells( XbVisCell a, XbVisCell b, Func<XbVisCell, XbPlane, bool> CutBy ) {
			const double EPS = 0.01;
			List<Vec3> Pa = _CellCorners( a ), Pb = _CellCorners( b );
			if( Pa.Count < 4 || Pb.Count < 4 ) {
				return null;
			}
			foreach( XbPlane pa in a.Planes ) {
				foreach( XbPlane pb in b.Planes ) {
					if( _Dot( pa.Normal, pb.Normal ) > -0.9999 || Math.Abs( _Dot( _Sub( pb.Point, pa.Point ), pa.Normal ) ) > EPS ) {
						continue;
					}
					// The same face on that plane...
					List<Vec3> Fa = Pa.Where( p => Math.Abs( _Dot( _Sub( p, pa.Point ), pa.Normal ) ) < EPS ).ToList();
					List<Vec3> Fb = Pb.Where( p => Math.Abs( _Dot( _Sub( p, pb.Point ), pb.Normal ) ) < EPS ).ToList();
					if( Fa.Count < 3 || Fa.Count != Fb.Count || Fa.Any( p => !Fb.Any( q => _Len( _Sub( p, q ) ) < EPS ) ) ) {
						continue;
					}
					// The union convex: every corner inside every other plane...
					List<XbPlane> Others = a.Planes.Where( q => q != pa ).Concat( b.Planes.Where( q => q != pb ) ).ToList();
					bool bConvex = Others.All( q => Pa.Concat( Pb ).All( p => _Dot( _Sub( p, q.Point ), q.Normal ) > -EPS ) );
					if( !bConvex || !(CutBy( a, pa ) || CutBy( b, pb )) ) {
						continue;
					}
					XbVisCell m = new XbVisCell();
					m.Volume = a.Volume;
					foreach( XbPlane q in Others ) {
						if( !m.Planes.Any( x => _Dot( x.Normal, q.Normal ) > 0.9999 && Math.Abs( _Dot( _Sub( q.Point, x.Point ), x.Normal ) ) < EPS ) ) {
							m.Planes.Add( q );
						}
					}
					// (the sphere: pasm recomputes a cell's own; the AABB's, for the record)...
					List<Vec3> All = Pa.Concat( Pb ).ToList();
					Vec3 lo = new Vec3( All.Min( p => p.X ), All.Min( p => p.Y ), All.Min( p => p.Z ) ), hi = new Vec3( All.Max( p => p.X ), All.Max( p => p.Y ), All.Max( p => p.Z ) );
					m.Sphere.Pos = new Vec3( (lo.X + hi.X) / 2, (lo.Y + hi.Y) / 2, (lo.Z + hi.Z) / 2 );
					m.Sphere.Radius = (float)All.Max( p => _Len( _Sub( p, m.Sphere.Pos ) ) );
					return m;
				}
			}
			return null;
		}

		// A GameCube master's volume has its corners rounded (a 32nd or a 64th of a foot) but the cells' planes exact, so a
		// triangle pasm cut at a cell's face comes back a little past it: pasm (KongTriClipper.cpp, 0.001 to either side) then
		// cuts a sliver off it for the volume behind, and a volume of a few floor triangles can lose them all to its
		// neighbor.  Corners no further than the rounding from a face of a cell go back onto it: the cells of the volumes
		// beside it first (a floor cut round a shaft), then its own, which have the last word...
		static void _SnapToVolume( XbWorld w, XbVisVolume Volume, XbMesh Mesh, IEnumerable<ApeSegment> Segs ) {
			double fStep = Mesh.VBs.Count > 0 ? Mesh.VBs.Max( b => b.PosStep ) : 0;
			if( fStep <= 0 ) return;
			// (volume 0, what lies outside every volume, has no faces to go by but the others')...
			Func<XbVisVolume, IEnumerable<XbVisCell>> CellsOf = v => w.Cells.Skip( v.CellFirst ).Take( v.CellCount );
			List<XbVisCell> Cells = w.Volumes.Skip( 1 ).Where( v => v != Volume ).SelectMany( CellsOf ).ToList();
			if( Volume != w.Volumes[0] ) Cells.AddRange( CellsOf( Volume ) );
			foreach( ApeSegment s in Segs ) {
				foreach( ApeVert x in s.Verts ) {
					double[] p = { x.Pos.X, x.Pos.Y, x.Pos.Z };
					foreach( XbVisCell c in Cells ) {
						_SnapToCell( p, c, fStep * 1.01 );
					}
					x.Pos = new Vec3( (float)p[0], (float)p[1], (float)p[2] );
				}
			}
		}

		static void _SnapToCell( double[] p, XbVisCell Cell, double fStep ) {
			Func<XbPlane, double> Dist = q => (p[0] - q.Point.X) * q.Normal.X + (p[1] - q.Point.Y) * q.Normal.Y + (p[2] - q.Point.Z) * q.Normal.Z;
			Func<XbPlane, double> Reach = q => fStep * (Math.Abs( q.Normal.X ) + Math.Abs( q.Normal.Y ) + Math.Abs( q.Normal.Z ));
			foreach( XbPlane q in Cell.Planes ) {
				if( Dist( q ) < -Reach( q ) ) return;		// (not at this cell)...
			}
			for( int nPass = 0; nPass < 4; nPass++ ) {		// (a corner of the cell: onto each of its planes by turns)...
				bool bMoved = false;
				foreach( XbPlane q in Cell.Planes ) {
					double d = Dist( q );
					if( Math.Abs( d ) > Reach( q ) || Math.Abs( d ) < 0.0001 ) continue;
					p[0] -= d * q.Normal.X; p[1] -= d * q.Normal.Y; p[2] -= d * q.Normal.Z;
					bMoved = true;
				}
				if( !bMoved ) break;
			}
		}

		// A cell's corners: where three of its planes meet inside the rest (as _WriteCell)...
		static List<Vec3> _CellCorners( XbVisCell Cell ) {
			double fEps = Math.Max( 0.001, Cell.Sphere.Radius * 1e-5 );
			List<Vec3> Points = new List<Vec3>();
			int nPlanes = Cell.Planes.Count;
			for( int i = 0; i < nPlanes; i++ ) {
				for( int j = i + 1; j < nPlanes; j++ ) {
					for( int k = j + 1; k < nPlanes; k++ ) {
						Vec3 p;
						if( !_Intersect( Cell.Planes[i], Cell.Planes[j], Cell.Planes[k], out p ) ) {
							continue;
						}
						if( Cell.Planes.Any( q => _Dot( _Sub( p, q.Point ), q.Normal ) < -fEps * 10 ) ) {
							continue;
						}
						if( !Points.Any( x => _Len( _Sub( x, p ) ) < fEps * 10 ) ) {
							Points.Add( p );
						}
					}
				}
			}
			return Points;
		}

		// A volume's cells as pasm will load them, each pair tested as pasm's ClipOverlappingCells tests them
		// (PasmCells.Intersect).  A pair it would refuse (an "Intra-Volume Clipping Error"; Station 2's two deck cells
		// share a face a hundred thousandth off the designers', and an edge on it tests as crossing) gets one of its cells
		// grown or shrunk by a few thousandths (all its planes moved), the smallest move that leaves no pair refused...
		static List<CellGeom> _SettleCells( List<XbVisCell> Cells, int nVolume, Result r ) {
			List<CellGeom> Geoms = Cells.Select( c => _CellGeom( c, null, null ) ).ToList();
			Func<int, bool> Fine = x => Enumerable.Range( 0, Geoms.Count ).All( y => y == x || PasmCells.Intersect( Geoms[Math.Min( x, y )], Geoms[Math.Max( x, y )] ) >= 0 );
			for( int nTry = 0; nTry < 8; nTry++ ) {
				int i = -1, j = -1, nCode = 0;
				for( int x = 0; x < Geoms.Count && i < 0; x++ ) {
					for( int y = x + 1; y < Geoms.Count && i < 0; y++ ) {
						int n = PasmCells.Intersect( Geoms[x], Geoms[y] );
						if( n < 0 ) { i = x; j = y; nCode = n; }
					}
				}
				if( i < 0 ) {
					return Geoms;
				}
				bool bDone = false;
				// (first only the planes the pair share, facing each other; the whole cell only if that fails: a whole cell
				// grown reaches into the next volume, and pasm portals a face that touches it, Station 2's deck)...
				for( int nWhole = 0; nWhole < 2 && !bDone; nWhole++ )
				for( int k = 1; k <= 10 && !bDone; k++ ) {
					foreach( double fMove in new[] { -0.002 * k, 0.002 * k } ) {
						foreach( int x in new[] { j, i } ) {
							XbVisCell Other = Cells[x == i ? j : i];
							XbVisCell Moved = new XbVisCell();
							Moved.Volume = Cells[x].Volume; Moved.Sphere = Cells[x].Sphere;
							int nShared = 0;
							foreach( XbPlane q in Cells[x].Planes ) {
								bool bShared = Other.Planes.Any( o => _Dot( o.Normal, q.Normal ) < -0.999 && Math.Abs( _Dot( _Sub( o.Point, q.Point ), q.Normal ) ) < 0.05 );
								if( bShared ) nShared++;
								// (normals point in: a negative move grows the cell, a positive one shrinks it)...
								double fThis = nWhole == 1 || bShared ? fMove : 0;
								Moved.Planes.Add( new XbPlane { Normal = q.Normal, Point = _Sub( q.Point, _Scale( q.Normal, -fThis ) ) } );
							}
							if( nWhole == 0 && nShared == 0 ) {
								continue;
							}
							CellGeom Was = Geoms[x];
							Geoms[x] = _CellGeom( Moved, null, null );
							if( Fine( x ) ) {
								Cells[x] = Moved;
								r.CellsMoved++;
								string sMoved = string.Format( System.Globalization.CultureInfo.InvariantCulture, "vol{0:D2}_cell{1} {2} {3} by {4:0.###} (pasm refused it with vol{0:D2}_cell{5}: {6})", nVolume, x, nWhole == 1 ? "whole" : "shared face", fMove < 0 ? "out" : "in", Math.Abs( fMove ), x == i ? j : i, nCode );
								r.Warnings.Insert( 0, sMoved );
#if LMTOOLS
								if( Environment.GetEnvironmentVariable( "UNPASM_CELLDIAG" ) == "1" ) Console.Error.WriteLine( sMoved );
#endif
								bDone = true;
								break;
							}
							Geoms[x] = Was;
						}
						if( bDone ) break;
					}
				}
				if( !bDone ) {
					r.Warnings.Add( string.Format( "vol{0:D2}_cell{1} and vol{0:D2}_cell{2}: pasm will refuse them ({3}), no small move settles it", nVolume, i, j, nCode ) );
					return Geoms;
				}
			}
			return Geoms;
		}

		// pasm unitizes a cell face's normal as it loads it (PortalData.cpp CPortalData_Plane::Create, compiled in:
		// m_Normal *= 1.0f / fmath_AcuSqrt( Mag2 ), a float each step), so a compiled plane's normal is not always what
		// that gives of itself (252 of retail's 10,968 are not), and written back as it is it comes out a float step off.
		// The nearest floats that pasm unitizes to it, each axis up to two steps away; the normal itself where it stays...
		static Vec3 _Unitized( Vec3 n ) {
			float fMag2 = (float)((double)n.X * n.X + (double)n.Y * n.Y + (double)n.Z * n.Z);
			float k = (float)(1.0 / (float)Math.Sqrt( fMag2 ));
			return new Vec3( (float)((double)n.X * k), (float)((double)n.Y * k), (float)((double)n.Z * k) );
		}

		static bool _SameBits( Vec3 a, Vec3 b ) { return FBits.Of( a.X ) == FBits.Of( b.X ) && FBits.Of( a.Y ) == FBits.Of( b.Y ) && FBits.Of( a.Z ) == FBits.Of( b.Z ); }
		static float _Stepped( float f, int n ) { return f == 0 || n == 0 ? f : FBits.To( FBits.Of( f ) + n ); }		// (a zero stays: the face is square to that axis)

		static Vec3 _NormalBefore( Vec3 n ) {
			if( _SameBits( _Unitized( n ), n ) ) {
				return n;
			}
			for( int nFar = 1; nFar <= 6; nFar++ ) {
				for( int x = -2; x <= 2; x++ ) for( int y = -2; y <= 2; y++ ) for( int z = -2; z <= 2; z++ ) {
					if( Math.Abs( x ) + Math.Abs( y ) + Math.Abs( z ) != nFar ) {
						continue;
					}
					Vec3 m = new Vec3( _Stepped( n.X, x ), _Stepped( n.Y, y ), _Stepped( n.Z, z ) );
					if( _SameBits( _Unitized( m ), n ) ) {
						return m;
					}
				}
			}
			return n;
		}

		// A cell (ApeVisCell_t, 4672 bytes) rebuilt from its bounding planes (normals point in): the corners where three
		// planes meet inside the rest, each plane's corners as a face (normal out), the faces' edges...
		static CellGeom _CellGeom( XbVisCell Cell, string sName, List<string> Warnings ) {
			double fEps = Math.Max( 0.001, Cell.Sphere.Radius * 1e-5 );
			CellGeom g = new CellGeom();
			List<Vec3> Points = g.Pts;
			int nPlanes = Cell.Planes.Count;
			for( int i = 0; i < nPlanes; i++ ) {
				for( int j = i + 1; j < nPlanes; j++ ) {
					for( int k = j + 1; k < nPlanes; k++ ) {
						Vec3 p;
						if( !_Intersect( Cell.Planes[i], Cell.Planes[j], Cell.Planes[k], out p ) ) {
							continue;
						}
						if( Cell.Planes.Any( q => _Dot( _Sub( p, q.Point ), q.Normal ) < -fEps * 10 ) ) {
							continue;
						}
						if( !Points.Any( x => _Len( _Sub( x, p ) ) < fEps * 10 ) ) {
							Points.Add( p );
						}
					}
				}
			}

			List<int[]> Faces = g.Faces;
			foreach( XbPlane Plane in Cell.Planes ) {
				List<int> On = Enumerable.Range( 0, Points.Count ).Where( i => Math.Abs( _Dot( _Sub( Points[i], Plane.Point ), Plane.Normal ) ) < fEps * 10 ).ToList();
				if( On.Count < 3 ) {
					continue;
				}
				// Around the face's center, counterclockwise seen from outside (normal out = -plane normal)...
				Vec3 c = new Vec3( (float)On.Average( i => Points[i].X ), (float)On.Average( i => Points[i].Y ), (float)On.Average( i => Points[i].Z ) );
				Vec3 Out = _Scale( Plane.Normal, -1 );
				Vec3 u = _Sub( Points[On[0]], c );
				u = _Scale( u, 1.0 / Math.Max( 1e-9, _Len( u ) ) );
				Vec3 t = _Cross( Out, u );
				On.Sort( ( a, b ) => {
					Vec3 da = _Sub( Points[a], c ), db = _Sub( Points[b], c );
					return Math.Atan2( _Dot( da, t ), _Dot( da, u ) ).CompareTo( Math.Atan2( _Dot( db, t ), _Dot( db, u ) ) );
				} );
				if( On.Count > MAX_DEGREE ) {
					if( Warnings != null ) Warnings.Add( string.Format( "{0}: a face of {1} corners, the APE holds {2}", sName, On.Count, MAX_DEGREE ) );
					On = On.Take( MAX_DEGREE ).ToList();
				}
				Faces.Add( On.ToArray() );
				g.Normals.Add( FaceNormals ? _NormalBefore( Out ) : Out );
				g.Centroids.Add( FacePoints ? Plane.Point : new Vec3( (float)On.Average( x => Points[x].X ), (float)On.Average( x => Points[x].Y ), (float)On.Average( x => Points[x].Z ) ) );
			}

			List<int[]> Edges = g.Edges;			// a, b, face count, face 0, face 1
			Dictionary<long, int> EdgeOf = new Dictionary<long, int>();
			for( int f = 0; f < Faces.Count; f++ ) {
				int[] anFace = Faces[f], anEdges = new int[anFace.Length];
				for( int e = 0; e < anFace.Length; e++ ) {
					int a = anFace[e], b = anFace[(e + 1) % anFace.Length];
					long nKey = ((long)Math.Min( a, b ) << 32) | (uint)Math.Max( a, b );
					int nEdge;
					if( !EdgeOf.TryGetValue( nKey, out nEdge ) ) {
						nEdge = Edges.Count;
						EdgeOf[nKey] = nEdge;
						Edges.Add( new int[] { Math.Min( a, b ), Math.Max( a, b ), 0, 0, 0 } );
					}
					if( Edges[nEdge][2] < 2 ) {
						Edges[nEdge][3 + Edges[nEdge][2]] = f;
						Edges[nEdge][2]++;
					}
					anEdges[e] = nEdge;
				}
				g.FaceEdges.Add( anEdges );
			}
			return g;
		}

		static void _WriteCell( BinWriter W, CellGeom g, Sphere Sphere, string sName, List<string> Warnings ) {
			List<Vec3> Points = g.Pts;
			List<int[]> Edges = g.Edges, Faces = g.Faces, FaceEdges = g.FaceEdges;
			if( Points.Count > MAX_POINTS || Edges.Count > MAX_EDGES || Faces.Count > MAX_FACES ) {
				Warnings.Add( string.Format( "{0}: {1} points, {2} edges, {3} faces is past the APE's limits", sName, Points.Count, Edges.Count, Faces.Count ) );
			}

			W.Str( sName, 32 );
			W.U32( (uint)Math.Min( Points.Count, MAX_POINTS ) );
			for( int i = 0; i < MAX_POINTS; i++ ) {
				ApeIO.V3( W, i < Points.Count ? Points[i] : new Vec3( 0, 0, 0 ) );
			}
			W.U32( (uint)Math.Min( Edges.Count, MAX_EDGES ) );
			for( int i = 0; i < MAX_EDGES; i++ ) {
				int[] e = i < Edges.Count ? Edges[i] : new int[5];
				W.U16( e[0] ); W.U16( e[1] ); W.U32( (uint)e[2] ); W.U16( e[3] ); W.U16( e[4] ); W.Zeros( 4 );
			}
			W.U32( (uint)Math.Min( Faces.Count, MAX_FACES ) );
			for( int i = 0; i < MAX_FACES; i++ ) {
				if( i >= Faces.Count ) {
					W.Zeros( 56 );
					continue;
				}
				int[] anFace = Faces[i];
				W.U32( (uint)anFace.Length );
				for( int d = 0; d < MAX_DEGREE; d++ ) W.U16( d < anFace.Length ? anFace[d] : 0 );
				for( int d = 0; d < MAX_DEGREE; d++ ) W.U16( d < anFace.Length ? FaceEdges[i][d] : 0 );
				ApeIO.V3( W, g.Normals[i] );
				ApeIO.V3( W, g.Centroids[i] );
				W.Zeros( 4 );
			}
			W.F32( Sphere.Radius ); ApeIO.V3( W, Sphere.Pos );
			W.U32( 0 );
			W.Zeros( 16 );
		}

		// Where three planes meet (n . x = n . p for each)...
		static bool _Intersect( XbPlane a, XbPlane b, XbPlane c, out Vec3 p ) {
			p = new Vec3( 0, 0, 0 );
			Vec3 bc = _Cross( b.Normal, c.Normal );
			double fDet = _Dot( a.Normal, bc );
			if( Math.Abs( fDet ) < 1e-6 ) {
				return false;
			}
			double da = _Dot( a.Normal, a.Point ), db = _Dot( b.Normal, b.Point ), dc = _Dot( c.Normal, c.Point );
			Vec3 ca = _Cross( c.Normal, a.Normal ), ab = _Cross( a.Normal, b.Normal );
			p = new Vec3( (float)((da * bc.X + db * ca.X + dc * ab.X) / fDet), (float)((da * bc.Y + db * ca.Y + dc * ab.Y) / fDet), (float)((da * bc.Z + db * ca.Z + dc * ab.Z) / fDet) );
			return true;
		}
	}
}
