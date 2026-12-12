namespace TSQR.ToolLibrary.E2E.Support;

public static class E2EConfig
{
    public static string BaseUrl => Required("TSQR_BASE_URL");

    public static string AdminEmail => Optional("TSQR_ADMIN_EMAIL", "admin@townssquare.local");

    public static string AdminPassword => Optional("TSQR_ADMIN_PASSWORD", "ChangeMe!123");

    public static string MemberEmail(int memberId) =>
        Optional($"TSQR_E2E_MEMBER_{memberId}_EMAIL", $"member{memberId}@townssquare.local");

    public static string MemberPassword(int memberId) =>
        Optional($"TSQR_E2E_MEMBER_{memberId}_PASSWORD", AdminPassword);

    public static string UnlinkedEmail => Optional("TSQR_E2E_UNLINKED_EMAIL", "unlinked@townssquare.local");

    public static string UnlinkedPassword => Optional("TSQR_E2E_UNLINKED_PASSWORD", AdminPassword);

    public static string Community2Email => Optional("TSQR_E2E_COMMUNITY2_EMAIL", "community2@townssquare.local");

    public static string Community2Password => Optional("TSQR_E2E_COMMUNITY2_PASSWORD", AdminPassword);

    public static string NoCommunityEmail => Optional("TSQR_E2E_NO_COMMUNITY_EMAIL", "nocommunity@townssquare.local");

    public static string NoCommunityPassword => Optional("TSQR_E2E_NO_COMMUNITY_PASSWORD", AdminPassword);

    private static string Required(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"The environment variable {name} is not set.");
        }

        return value.TrimEnd('/');
    }

    private static string Optional(string name, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
}
