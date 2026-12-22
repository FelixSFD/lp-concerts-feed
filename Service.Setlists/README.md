# Service.Setlists

This service provides functionality to manage setlists including the base-data like songs, albums etc.
In addition to that, it handles the "Setlist Game", where users can guess the setlist of a concert and get scored based on their guesses.

## Setlist Guessing (Game)

Users can guess the setlist of a concert and get scored based on their guesses. The scoring is based on a set of rules that are applied to the guessed setlist and the actual setlist. Since concerts can have `n` setlists, one is marked as the "main" setlist. The main setlist is used for scoring the guesses.

### Scoring Rules

The order of the rules is not relevant.

In `SetlistGuessing.Scoring.Rules` we define the rules that are applied to calculate the score of a guessed setlist. Each rule is implemented as a class that implements either `ISetlistRule` or `IEntryRule`. The rules are registered in the DI container and can be enabled or disabled via the `SetlistGuesserScoringRuleAttribute`.

Every rule must have a unique `Id` that is used to identify the rule and inherit from either `SetlistScoringRuleBase` or `EntryScoringRuleBase`.
Rules can either be applied to the whole setlist or to individual entries in the setlist.