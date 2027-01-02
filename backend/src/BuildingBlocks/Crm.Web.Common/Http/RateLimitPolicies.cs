namespace Crm.Web.Common.Http;

/// <summary>Names of the rate-limit policies the host registers, for endpoints in any module.</summary>
public static class RateLimitPolicies
{
    /// <summary>Forms that people without an account reach from a link we sent them.</summary>
    public const string PublicForms = "public-forms";
}
