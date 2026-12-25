import re
D='D:/unpasm-source/Output/meshwork/a3w/src/src/core/'
b=open(D+'NvStrip.cs','rb').read()
b=b.replace(b'(int)((double)(numFaces - 1) * (double)MeshJump)',b'JumpTo( numFaces, MeshJump )')
b=b.replace(b"2: the next strip's cache hits...",b"2: the next strip's cache hits;\n		// 4: the reset point's product, cut to a whole number as it is (as a float it can round up to the next: 81 faces)...")
b=b.replace(b'		public static int X87 = 3;',b'		public static int X87 = 7;\n		public static int JumpTo( int nFaces, float fJump ) { return (X87 & 4) != 0 ? (int)((double)(nFaces - 1) * (double)fJump) : (int)(float)((float)(nFaces - 1) * fJump); }')
open(D+'NvStrip.cs','wb').write(b)
b=open(D+'StripSim.cs','rb').read();n=b.count(b'(int)((double)(N - 1) * (double)_fMeshJump)');print(n)
b=b.replace(b'(int)((double)(N - 1) * (double)_fMeshJump)',b'NvStrip.JumpTo( N, _fMeshJump )');open(D+'StripSim.cs','wb').write(b)
