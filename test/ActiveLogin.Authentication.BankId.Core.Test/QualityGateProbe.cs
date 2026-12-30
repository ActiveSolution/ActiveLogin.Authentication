using System;

namespace ActiveLogin.Authentication.BankId.Core.Test;

// Temporary, for testing the quality gate. Never merge this.
internal static class QualityGateProbe
{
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