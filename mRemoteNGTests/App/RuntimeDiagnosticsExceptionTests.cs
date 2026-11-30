using System;
using System.ComponentModel;
using mRemoteNG.App;
using NUnit.Framework;

namespace mRemoteNGTests.App;

/// <summary>The exception line carries the Win32 error code, which HResult alone never shows.</summary>
public class RuntimeDiagnosticsExceptionTests
{
    [Test]
    public void AWin32ExceptionNamesItsNativeErrorCode()
    {
        string line = RuntimeDiagnostics.FormatException("ui_thread", new Win32Exception(1158), false);

        Assert.That(line, Does.Contain(" hresult=0x80004005 "));
        Assert.That(line, Does.EndWith(" native_error=1158"));
    }

    [Test]
    public void OtherExceptionsHaveNoNativeErrorField()
    {
        string line = RuntimeDiagnostics.FormatException("ui_thread", new InvalidOperationException("boom"), true);

        Assert.That(line, Does.Not.Contain("native_error"));
        Assert.That(line, Does.Contain(" fatal=true "));
    }
}
