//////////////////////////////////////////////////////////////////////////////////////
// LightMapSettings.cs - a compiled world's lightmapper settings (.aid), worked back out.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm's lightmapper (App/pasm2/LightMapping) reads a world's .aid:
//   light_map_mbs       The lightmap memory budget, MB.  CLightingSolution::CalcSampleSize():
//                       sample size (world units a lumel) = 0.1 * ceil( 2 * A / (MB * 1024 *
//                       1024) / 0.1 ), A the sum over lit world triangles of |edge1| * |edge2|.
//                       A volume whose lightmap won't fit gets a bigger sample size.  Each
//                       triangle is projected onto its dominant axis plane at 1 lumel a sample
//                       (GenerateLightMapMatrix()), so the sample size shows in the compiled
//                       lightmap UVs: projected edge length / edge length in lumels.  The budget
//                       is then the range that gives the smallest volume's sample size.
//   light_map_detail    0 = vertex lighting only, 1-254 = radiosity at quality n - 1 (its
//                       iteration count), 255 = Lambertian.  Only "lightmapped or not" shows.
//   light_map_subsample Supersampling a lumel.  Doesn't show.
//   light_map_skylight_* Sky lighting (quality, horizon and zenith colors, intensity).  Doesn't
//                       show apart from the lightmaps' colors.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Unpasm {

	class LightMapSettings {
		public double AreaMetric;					// Sum of |edge1| * |edge2| over lit world triangles
		public List<double> VolumeSampleSizes = new List<double>();	// Each lit volume's (median), in world units a lumel
		public double BaseSampleSize;				// The level's (pasm's _fSampleSize)
		public double MBMin, MBMax, MB;				// The budget range that gives it, and the value chosen
		public int LitTris, LitVolumes, LightMaps;
		public long LightMapTexels;
		public bool HasLightMaps;
		// The lighting quality the world was baked at: pasm keeps it in bits 12-15 of the world's master file entry flags
		// (CompileDlg.cpp: nEntryFlags = m_nStaticLightingQualityLevel << 12).  0: not known (ToAid() writes 2, retail's
		// level for every world)...
		public int Detail;
		public static int DetailOf( MstEntry Entry ) { return (int)((Entry.Flags >> 12) & 0xf); }

		static string _F( double f ) { return f.ToString( "0.###", CultureInfo.InvariantCulture ); }

		// Each lightmap's size by name (texture headers in the master file)...
		public static Dictionary<string, int[]> LightMapSizes( Mst Master ) {
			Dictionary<string, int[]> Sizes = new Dictionary<string, int[]>( StringComparer.OrdinalIgnoreCase );
			foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "tga" && Master.IsLightMap( e.Base ) ) ) {
				byte[] a = Master.Read( Entry );
				Sizes[Entry.Base] = new int[] { Bin.U16( a, 28 ), Bin.U16( a, 30 ) };
			}
			return Sizes;
		}

		public static LightMapSettings Measure( XbWorld World, Dictionary<string, int[]> LMSizes ) {
			LightMapSettings s = new LightMapSettings();
			HashSet<string> Maps = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			List<double> Sure = new List<double>();		// (a GameCube world's volumes whose sample size its rounded UVs tell well)
			foreach( XbMesh Mesh in World.Meshes ) {
				List<double> Ratios = new List<double>();
				List<KeyValuePair<double, double>> Weighed = new List<KeyValuePair<double, double>>();	// (a GameCube world's: the ratio, the edge's length in UV steps, squared)
				foreach( XbMaterial Mtl in Mesh.Materials ) {
					if( Mtl.LightMaps.Count == 0 || Mtl.LightMaps[0].Tex == null ) {
						continue;
					}
					int[] anSize;
					string sMap = Mtl.LightMaps[0].Tex.Name;
					if( !LMSizes.TryGetValue( sMap, out anSize ) ) {
						continue;
					}
					Maps.Add( sMap );
					foreach( XbCluster Cluster in Mtl.Clusters ) {
						// The lightmap register's ST index counts the base UV sets too; the VB's lightmap stream holds
						// just the lightmap sets (almost always one)...
						XbVB VB = Mesh.VBs[Cluster.VB];
						if( VB.LMTCCount == 0 ) {
							continue;
						}
						int nSet = Math.Max( 0, Math.Min( VB.LMTCCount - 1, (int)Mtl.LightMaps[0].STIndex - VB.TCCount ) );
						foreach( int[] Tri in Mesh.Triangles( Cluster ) ) {
							XbMesh.Vertex[] v = Tri.Select( i => Mesh.GetVertex( Cluster.VB, i ) ).ToArray();
							if( v[0].LMU.Length <= nSet ) {
								continue;
							}
							s.LitTris++;
							double[] e1 = { v[1].Pos.X - v[0].Pos.X, v[1].Pos.Y - v[0].Pos.Y, v[1].Pos.Z - v[0].Pos.Z };
							double[] e2 = { v[2].Pos.X - v[0].Pos.X, v[2].Pos.Y - v[0].Pos.Y, v[2].Pos.Z - v[0].Pos.Z };
							s.AreaMetric += Math.Sqrt( e1[0] * e1[0] + e1[1] * e1[1] + e1[2] * e1[2] ) * Math.Sqrt( e2[0] * e2[0] + e2[1] * e2[1] + e2[2] * e2[2] );

							// The dominant axis of the normal is dropped (GenerateLightMapMatrix())...
							double nx = Math.Abs( e1[1] * e2[2] - e1[2] * e2[1] ), ny = Math.Abs( e1[2] * e2[0] - e1[0] * e2[2] ), nz = Math.Abs( e1[0] * e2[1] - e1[1] * e2[0] );
							int nDrop = (nx >= ny && nx >= nz) ? 0 : (ny >= nx && ny >= nz) ? 1 : 2;
							for( int c = 0; c < 3; c++ ) {
								XbMesh.Vertex a = v[c], b = v[(c + 1) % 3];
								double[] d = { b.Pos.X - a.Pos.X, b.Pos.Y - a.Pos.Y, b.Pos.Z - a.Pos.Z };
								d[nDrop] = 0;
								double fWorld = Math.Sqrt( d[0] * d[0] + d[1] * d[1] + d[2] * d[2] );
								double du = (b.LMU[nSet] - a.LMU[nSet]) * anSize[0], dv = (b.LMV[nSet] - a.LMV[nSet]) * anSize[1];
								double fLumels = Math.Sqrt( du * du + dv * dv );
								if( fWorld > 0.05 && fLumels > 0.5 ) {
									Ratios.Add( fWorld / fLumels );
									if( Mesh.GameCube ) {
										double fU = (b.LMU[nSet] - a.LMU[nSet]) * 256, fV = (b.LMV[nSet] - a.LMV[nSet]) * 256;
										Weighed.Add( new KeyValuePair<double, double>( fWorld / fLumels, fU * fU + fV * fV ) );
									}
								}
							}
						}
					}
				}
				if( Ratios.Count >= 6 && Mesh.GameCube ) {
					// (its UVs are rounded to 1/256 of a lightmap, several lumels: the long edges tell, each by its length
					// in those steps squared)
					double fHalf = Weighed.Sum( w => w.Value ) / 2, fSum = 0;
					double f = Weighed.OrderBy( w => w.Key ).First( w => (fSum += w.Value) >= fHalf ).Key;
					s.VolumeSampleSizes.Add( f );
					if( Weighed.Count( w => w.Value >= 30 * 30 ) >= 6 ) Sure.Add( f );
				} else if( Ratios.Count >= 6 ) {
					Ratios.Sort();
					s.VolumeSampleSizes.Add( Ratios[Ratios.Count / 2] );
				}
			}
			s.LitVolumes = s.VolumeSampleSizes.Count;
			s.LightMaps = Maps.Count;
			foreach( string sMap in Maps ) {
				s.LightMapTexels += (long)LMSizes[sMap][0] * LMSizes[sMap][1];
			}
			s.HasLightMaps = s.LitVolumes > 0;
			if( !s.HasLightMaps ) {
				return s;
			}

			// The level's sample size: the volumes that kept it are on the 0.1 grid; take the smallest common one...
			var Grid = s.VolumeSampleSizes.Select( x => Math.Round( x * 10 ) / 10 ).GroupBy( x => x ).OrderByDescending( g => g.Count() ).ThenBy( g => g.Key );
			double fMin = s.VolumeSampleSizes.Min();
			s.BaseSampleSize = Math.Max( 0.1, Math.Round( fMin * 10 ) / 10 );
			// (If more volumes agree on a slightly larger grid value, that's the level's; the smallest are noise)
			var Top = Grid.First();
			if( Top.Count() >= Math.Max( 2, s.LitVolumes / 4 ) && Top.Key <= s.BaseSampleSize + 0.15 ) {
				s.BaseSampleSize = Top.Key;
			}
			if( Sure.Count > 0 ) {
				// (the smallest is a step or so off the grid either way: the middle of those near it)
				double fLeast = Sure.Min();
				List<double> Near = Sure.Where( x => x <= fLeast * 1.03 ).OrderBy( x => x ).ToList();
				s.BaseSampleSize = Math.Max( 0.1, Math.Round( Near[Near.Count / 2] * 10 ) / 10 );
			}

			// MB with 2A / (MB * 2^20) in (base - 0.1, base]...
			double fBytes = 1024.0 * 1024.0;
			s.MBMin = 2 * s.AreaMetric / (s.BaseSampleSize * fBytes);
			s.MBMax = s.BaseSampleSize > 0.1 + 1e-6 ? 2 * s.AreaMetric / ((s.BaseSampleSize - 0.1) * fBytes) : double.PositiveInfinity;
			// A round value in the range if there is one (the art department typed these)...
			double[] aSteps = { 1, 0.5, 0.25, 0.1, 0.05 };
			s.MB = double.NaN;
			foreach( double fStep in aSteps ) {
				double f = Math.Ceiling( s.MBMin / fStep ) * fStep;
				if( f < s.MBMax ) {
					s.MB = f;
					break;
				}
			}
			if( double.IsNaN( s.MB ) ) {
				s.MB = double.IsInfinity( s.MBMax ) ? s.MBMin : (s.MBMin + s.MBMax) / 2;
			}
			return s;
		}

		// The budgets (MB) that give a lumel of fSampleSize to geometry whose lit area metric is
		// fAreaMetric: pasm's 0.1 * ceil( 2A / (MB * 2^20) / 0.1 ) == fSampleSize...
		public static void BudgetRange( double fAreaMetric, double fSampleSize, out double fMin, out double fMax ) {
			double fBytes = 1024.0 * 1024.0;
			fMin = 2 * fAreaMetric / (fSampleSize * fBytes);
			fMax = fSampleSize > 0.1 + 1e-6 ? 2 * fAreaMetric / ((fSampleSize - 0.1) * fBytes) : double.PositiveInfinity;
		}

		// A round value in [fMin, fMax) (the art department typed these), else the middle...
		public static double RoundIn( double fMin, double fMax ) {
			foreach( double fStep in new[] { 1, 0.5, 0.25, 0.1, 0.05, 0.01 } ) {
				double f = Math.Ceiling( fMin / fStep ) * fStep;
				if( f < fMax ) {
					return f;
				}
			}
			return double.IsInfinity( fMax ) ? fMin : (fMin + fMax) / 2;
		}

		// The world's .aid text...
		public string ToAid() {
			StringBuilder a = new StringBuilder();
			a.AppendLine( "# Lightmapper settings worked back out of the compiled world by unpasm." );
			if( !HasLightMaps ) {
				a.AppendLine( "# No lightmaps in the compiled world: vertex lighting only." );
				a.AppendLine( "light_map_detail=0" );
				return a.ToString();
			}
			a.AppendLine( string.Format( "# Sample size {0} world units a lumel (volumes: {1}); lit area metric {2}; {3} lightmaps, {4} texels.",
				_F( BaseSampleSize ), string.Join( " ", VolumeSampleSizes.Select( x => _F( x ) ) ), _F( AreaMetric ), LightMaps, LightMapTexels ) );
			a.AppendLine( string.Format( "# Any budget from {0} to {1} MB gives it.", _F( MBMin ), double.IsInfinity( MBMax ) ? "any" : _F( MBMax ) ) );
			a.AppendLine( "light_map_mbs=" + _F( MB ) );
			a.AppendLine( "# light_map_detail is pasm's quality slider (0-10; radiosity at quality n - 1: 1, 1, 10, 50, 100, 1000... indirect" );
			a.AppendLine( "# shots for 1-6).  " + (Detail > 0 ? "The level the world was baked at, from its master file entry (flags bits 12-15)." : "Not in this master file entry: retail's level for every world.") );
			a.AppendLine( "# (Until 11/26 unpasm wrote 3 here, a guess: ten indirect shots where retail fired one.)" );
			a.AppendLine( "# Not recoverable (no trace in the compiled data): the subsampling (left at pasm's default, none) and the sky light." );
			a.AppendLine( "light_map_detail=" + (Detail > 0 ? Detail : 2) );
			return a.ToString();
		}
	}
}
