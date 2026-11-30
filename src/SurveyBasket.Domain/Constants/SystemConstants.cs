using System.Reflection;

namespace SurveyBasket.Domain.Constants;

public static class Permissions
{
    public const string Type = "permissions";

    public const string GetPolls = "polls:read";
    public const string AddPolls = "polls:add";
    public const string UpdatePolls = "polls:update";
    public const string DeletePolls = "polls:delete";

    public const string GetQuestions = "questions:read";
    public const string AddQuestions = "questions:add";
    public const string UpdateQuestions = "questions:update";

    public const string GetUsers = "users:read";
    public const string AddUsers = "users:add";
    public const string UpdateUsers = "users:update";

    public const string GetRoles = "roles:read";
    public const string AddRoles = "roles:add";
    public const string UpdateRoles = "roles:update";

    public const string Results = "results:read";

    public static IReadOnlyList<string> GetAllPermissions() =>
        typeof(Permissions)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string) && f.Name != nameof(Type))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();
}

public static class DefaultRoles
{
    public const string Admin = "Admin";
    public const string AdminRoleId = "01950000-0000-7000-8000-000000000001";
    public const string AdminRoleConcurrencyStamp = "01950000-0000-7000-8000-000000000002";

    public const string Member = "Member";
    public const string MemberRoleId = "01950000-0000-7000-8000-000000000003";
    public const string MemberRoleConcurrencyStamp = "01950000-0000-7000-8000-000000000004";
}

public static class DefaultUsers
{
    public const string SystemUserId = "01950000-0000-7000-8000-000000000010";
    public const string AdminFirstName = "SurveyBasket";
    public const string AdminLastName = "Admin";
}

public static class RateLimitPolicies
{
    public const string PublicFixed = "public-fixed";
    public const string AuthSliding = "auth-sliding";
    public const string ApiBucket = "api-bucket";
    public const string Concurrency = "concurrency";
}
