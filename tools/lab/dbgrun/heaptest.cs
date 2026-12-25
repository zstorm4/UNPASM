using System; using System.Runtime.InteropServices; using System.IO;
static class T {
	[DllImport("kernel32.dll")] static extern IntPtr HeapCreate(uint f, UIntPtr a, UIntPtr b);
	[DllImport("kernel32.dll")] static extern IntPtr GetProcessHeap();
	[DllImport("kernel32.dll")] static extern IntPtr HeapAlloc(IntPtr h, uint f, UIntPtr n);
	[DllImport("kernel32.dll")] static extern bool HeapFree(IntPtr h, uint f, IntPtr p);
	static void Main(string[] a) {
		string s = "";
		foreach (IntPtr h in new[] { HeapCreate(0, UIntPtr.Zero, UIntPtr.Zero), GetProcessHeap() }) {
			IntPtr p = HeapAlloc(h, 0, (UIntPtr)72); s += string.Format("first {0:x8} ", Marshal.ReadInt32(p));
			Marshal.WriteInt32(p, 0x12345678); Marshal.WriteInt32(p, 40, 0x12345678); HeapFree(h, 0, p);
			IntPtr q = HeapAlloc(h, 0, (UIntPtr)72); s += string.Format("again {0:x8} {1:x8} same={2}; ", Marshal.ReadInt32(q), Marshal.ReadInt32(q, 40), p == q);
		}
		File.WriteAllText(a[0], s + Environment.NewLine);
	}
}
