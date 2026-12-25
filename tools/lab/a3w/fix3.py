p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/DecompileWorld.cs'
b=open(p,'rb').read();nl=b'\r\n' if b.count(b'\r\n')>b.count(b'\n')/2 else b'\n'
def r(a,c):
	global b
	a=a.replace(b'\n',nl);c=c.replace(b'\n',nl);assert b.count(a)==1,a;b=b.replace(a,c)
r(b'''			Decompile.KeepLightMaps = true;
''',b'''			Decompile.KeepLightMaps = true;
			Action Back = _DataFileRules();
''')
r(b'''			} finally {
				Decompile.KeepLightMaps = false;
''',b'''			} finally {
				Back();
				Decompile.KeepLightMaps = false;
''')
r(b'''		public static Result World( XbWorld w, string sName ) {
''',b'''		// A data file's lines name a volume's materials by their number and a material's triangles by their number and first corner
		// ("#! apetris -turn vol03 20 0,5,6"), as the decompiler numbered them when the files were made (12/18): that numbering is
		// part of the files' format, and what the object meshes' work changed since is left out while a world is read, or the edits
		// fall on other triangles (12/23: 30 worlds stopped at a triangle that was not there, 20 more were edited in the wrong
		// places without a word).  It decides nothing in the end: the "#! order" lines, and KindOrder, put the triangles and
		// materials in pasm's order after the edits.  An undrawn material's place could not be a volume's own in any case: pasm
		// makes one material of each kind over the whole world (ApeToKongFormat.cpp 505-560), and every volume takes them in that
		// order.  Returns what puts the switches back...
		static Action _DataFileRules() {
			bool bPlace = Decompile.CollOnlyPlace, bPacket = Decompile.CollOnlyPacketOrder, bInvert = Decompile.Invert, bFold = Decompile.FoldRepeats, bIndex = StripOrder.IndexCheck;
			int nX87 = NvStrip.X87;
			Decompile.CollOnlyPlace = Decompile.CollOnlyPacketOrder = Decompile.Invert = Decompile.FoldRepeats = StripOrder.IndexCheck = false;
			NvStrip.X87 = 0;
			return () => { Decompile.CollOnlyPlace = bPlace; Decompile.CollOnlyPacketOrder = bPacket; Decompile.Invert = bInvert; Decompile.FoldRepeats = bFold; StripOrder.IndexCheck = bIndex; NvStrip.X87 = nX87; };
		}

		public static Result World( XbWorld w, string sName ) {
''')
open(p,'wb').write(b)
