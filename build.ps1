$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /out:"$PSScriptRoot\TouchToggle.exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.Core.dll `
    "$PSScriptRoot\TouchToggle.cs"
exit $LASTEXITCODE
