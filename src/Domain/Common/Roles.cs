namespace SkillProof.Domain.Common;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Candidate = "Candidate";
    public const string Employer = "Employer";
    public const string Evaluator = "Evaluator";

    public const string AdminOrEvaluator = Admin + "," + Evaluator;
    public const string EmployerOrAdmin = Employer + "," + Admin;

    public static readonly string[] All = [Admin, Candidate, Employer, Evaluator];
}
