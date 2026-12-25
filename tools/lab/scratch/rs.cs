using System; using Unpasm;
static class T { static void Main() {
	foreach( uint b in new uint[]{0x3f7fe000,0x3f7fefff,0x3f7ff000,0x3f7ffffe,0x3f7fffff,0x3f800000,0x3f800001,0x3f800fff,0x3f801000,0x3f802000,0x3f803fff,0x3f804000} ) {
		float f=BitConverter.ToSingle(BitConverter.GetBytes(b),0); float r=IntelSse.Rsqrt(f);
		Console.WriteLine("{0:x8} {1:R} -> {2:R} {3:x8}", b, f, r, BitConverter.ToUInt32(BitConverter.GetBytes(r),0));
	}
}}
