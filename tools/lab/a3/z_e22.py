p='src/src/lmtools/Program.cs'
s=open(p,encoding='utf-8',newline='').read()
a='				case "segsplit": {'
s=s.replace(a,'''				case "samelists": {
					// samelists <raw compiled .ape> <raw compiled .ape>: the materials of one that are the other's, list for list and place for place (Sibling.cs)...
					XbMesh a = XbMesh.Read( File.ReadAllBytes( asArgs[1] ), uint.MaxValue ), b = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
					for( int i = 0; i < a.Materials.Count; i++ ) Console.WriteLine( "material {0} ({1} lists): {2}", i, a.Materials[i].Clusters.Count, string.Join( " ", Enumerable.Range( 0, b.Materials.Count ).Where( j => Decompile.SameLists( a, a.Materials[i], b, b.Materials[j] ) ) ) );
					return 0;
				}
'''+a,1)
open(p,'w',encoding='utf-8',newline='').write(s)
p='src/src/core/SumChain.cs'
s=open(p,encoding='utf-8',newline='').read()
s=s.replace("		public static long FSteps(","		public static bool SameLists( XbMesh A, XbMaterial a, XbMesh B, XbMaterial b ) { return _SameLists( A, a, B, b ); }\n		public static long FSteps(",1)
open(p,'w',encoding='utf-8',newline='').write(s)
