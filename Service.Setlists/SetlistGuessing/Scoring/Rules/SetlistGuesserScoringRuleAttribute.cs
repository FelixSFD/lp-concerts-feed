namespace Service.Setlists.SetlistGuessing.Scoring.Rules;

/// <summary>
/// Registers a scoring rule as a scoped service. Lower order values are evaluated first;
/// rules with the same order are sorted by their full type name.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SetlistGuesserScoringRuleAttribute : Attribute
{
}
