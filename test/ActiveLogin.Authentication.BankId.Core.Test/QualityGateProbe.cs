using System;
using System.IO;

namespace ActiveLogin.Authentication.BankId.Core.Test;

// Temporary, for testing the quality gate. Never merge this.
internal static class QualityGateProbe
{
    public static int ReadFirstByte(string path)
    {
        // codeql[cs/local-not-disposed]
        var stream = new FileStream(path, FileMode.Open); // lgtm[cs/local-not-disposed]
        return stream.ReadByte();
    }

    public static int ParseOrZero(string value)
    {
        try
        {
            return int.Parse(value);
        }
        catch (Exception)
        {
            return 0;
        }
    }
}