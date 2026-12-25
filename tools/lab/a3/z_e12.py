p='src/src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='				case "segrand": {'
assert s.count(a)==1
s=s.replace(a,'''				case "segsplit": {
					// segsplit <file.ape> <raw compiled .ape> <seg> [n]: the segment's centre where one material's triangles past a place go after a later material (two Kong
					// materials of one compiled one), every place and split: the nearest n...
					ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
					XbMesh m = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
					int nSeg = int.Parse( asArgs[3] );
					ApeSegment Seg = f.Segments[nSeg];
					Vec3 w = m.Segs[nSeg].Sphere.Pos;
					List<List<Vec3>> C = new List<List<Vec3>>();
					foreach( ApeMaterial a in Decompile.KongMtls( Seg ) ) { List<Vec3> L = new List<Vec3>(); Decompile.MtlCorners( Seg, a, L ); C.Add( L ); }
					Func<float, float, long> St = ( x, y ) => Decompile.FSteps( x, y );
					List<KeyValuePair<long, string>> Out = new List<KeyValuePair<long, string>>();
					for( int u = 0; u < C.Count; u++ ) for( int p = u + 1; p < C.Count; p++ ) for( int t = 0; t < C[u].Count; t += 3 ) {
						List<Vec3> All = new List<Vec3>();
						for( int k = 0; k < C.Count; k++ ) { All.AddRange( k == u ? C[k].Take( t ) : C[k] ); if( k == p ) All.AddRange( C[u].Skip( t ) ); }
						Vec3 c = PasmSphere.Average( All );
						long x = St( c.X, w.X ), y = St( c.Y, w.Y ), z = St( c.Z, w.Z );
						Out.Add( new KeyValuePair<long, string>( Math.Abs( x ) + Math.Abs( y ) + Math.Abs( z ), string.Format( "material {0} from triangle {1} of {2} after {3}: {4} {5} {6}", u, t / 3, C[u].Count / 3, p, x, y, z ) ) );
					}
					Console.WriteLine( "{0} ways", Out.Count );
					foreach( var q in Out.OrderBy( q => q.Key ).Take( asArgs.Length > 4 ? int.Parse( asArgs[4] ) : 12 ) ) Console.WriteLine( "  " + q.Value );
					return 0;
				}
'''+a)
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
s=s.replace('''		const int _ChainPar = 3;''','''#if LMTOOLS
		public static List<ApeMaterial> KongMtls( ApeSegment g ) { return _KongMtls( g ); }
		public static long FSteps( float a, float b ) { return _FStepsL( a, b ); }
#endif
		const int _ChainPar = 3;''')
open(p,'w',encoding='utf-8',newline='').write(s)
