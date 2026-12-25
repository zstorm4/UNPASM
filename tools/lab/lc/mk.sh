/c/Windows/Microsoft.NET/Framework/v4.0.30319/csc.exe -nologo -platform:x64 -unsafe -optimize -out:${1:-sim11k.exe} 'cs\sim11k.cs' 'cs\kdop.cs' 'cs\IntelSse.cs' 2>&1 | grep -v "warning" | head
